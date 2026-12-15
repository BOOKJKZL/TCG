using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Gacha.Application;
using Gacha.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Gacha.Tests.PlayMode
{
    public class ContentManagementPlayModeTests
    {
        private const string SuccessId = "en.success";
        private const string RetryId = "zh.retry";
        private const string HashA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        private const string HashB = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

        private sealed class CatalogProvider : IContentPackageCatalogProvider
        {
            public ContentPackageCatalog Catalog { get; set; }
            public string Failure { get; set; }
            private readonly bool cached;

            public CatalogProvider(ContentPackageCatalog catalog, bool cached = false)
            {
                Catalog = catalog;
                this.cached = cached;
            }

            public async Task<ContentPackageCatalogLoadResult> LoadAsync(CancellationToken cancellationToken)
            {
                return await Task.Run(() =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (Failure != null)
                        return ContentPackageCatalogLoadResult.Failure(Failure);
                    return ContentPackageCatalogLoadResult.Success(
                        Catalog,
                        cached ? "fixture network offline" : null,
                        cached);
                }, cancellationToken);
            }
        }

        private sealed class UnreadableQueueStateStore : IContentPackageQueueStateStore
        {
            public ContentPackageQueueResumeState Load() => throw new InvalidOperationException("fixture-queue-detail");
            public void Save(ContentPackageQueueResumeState state) { }
            public void Clear() { }
        }

        private sealed class Lifecycle : IInstalledContentPackageRegistry, IContentPackageLifecycleService
        {
            private readonly Dictionary<string, InstalledContentPackage> installed =
                new Dictionary<string, InstalledContentPackage>(StringComparer.Ordinal);
            public int RemoveCalls { get; private set; }
            public TaskCompletionSource<bool> RemovalGate { get; set; }

            public InstalledContentPackage Find(string packageId)
            {
                installed.TryGetValue(packageId, out InstalledContentPackage package);
                return package;
            }

            public InstalledContentPackage FindInstalled(string packageId) => Find(packageId);

            public void Install(InstalledContentPackage package)
            {
                installed[package.PackageId] = package;
            }

            public async Task<ContentPackageRemovalResult> RemoveAsync(
                string packageId,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                RemoveCalls++;
                if (RemovalGate != null && !await RemovalGate.Task)
                    return ContentPackageRemovalResult.Failure(ContentPackageRemovalStatus.Failed, "fixture removal failure");
                if (!installed.TryGetValue(packageId, out InstalledContentPackage package))
                    return ContentPackageRemovalResult.NotInstalled();
                installed.Remove(packageId);
                return ContentPackageRemovalResult.Removed(package);
            }
        }

        private sealed class Storage : IContentStorageProbe
        {
            public long GetAvailableBytes() => 1024 * 1024;
        }

        private sealed class Network : IContentNetworkProbe
        {
            public ContentNetworkType Type = ContentNetworkType.WifiOrEthernet;
            public ContentNetworkType GetNetworkType() => Type;
        }

        private sealed class DownloadPreferenceStore : IContentDownloadPreferenceStore
        {
            public DownloadPreferenceStore(bool wifiOnly)
            {
                Current = new ContentDownloadPreferences(wifiOnly);
            }

            public ContentDownloadPreferences Current { get; private set; }
            public ContentDownloadPreferences Load() => Current;
            public void Save(ContentDownloadPreferences preferences) => Current = preferences;
        }

        private sealed class QueueStateStore : IContentPackageQueueStateStore
        {
            private readonly object gate = new object();
            private ContentPackageQueueResumeState state;

            public ContentPackageQueueResumeState Load()
            {
                lock (gate) return state;
            }

            public void Save(ContentPackageQueueResumeState value)
            {
                lock (gate) state = value;
            }

            public void Clear()
            {
                lock (gate) state = null;
            }
        }

        private sealed class Transfer : IContentPackageTransfer
        {
            private long bytes;
            public bool FailNext { get; set; }
            public int DownloadCalls { get; private set; }

            public long GetDownloadedBytes(ContentPackageDescriptor package) => bytes;

            public async Task DownloadAsync(
                ContentPackageDescriptor package,
                long offset,
                IProgress<long> persistedBytesProgress,
                CancellationToken cancellationToken)
            {
                DownloadCalls++;
                await Task.Run(async () =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (FailNext)
                    {
                        FailNext = false;
                        throw new InvalidOperationException("fixture transfer failed");
                    }

                    bytes = Math.Max(offset, package.DownloadBytes / 2);
                    persistedBytesProgress?.Report(bytes);
                    await Task.Delay(300, cancellationToken);
                    bytes = package.DownloadBytes;
                    persistedBytesProgress?.Report(bytes);
                }, cancellationToken);
            }

            public void DeletePartial(ContentPackageDescriptor package)
            {
                bytes = 0;
            }

            public string GetArchivePath(ContentPackageDescriptor package)
            {
                return bytes == package.DownloadBytes ? "fixture-package.zip" : null;
            }
        }

        private sealed class Installer : IContentPackageInstaller
        {
            private readonly Lifecycle lifecycle;

            public Installer(Lifecycle lifecycle)
            {
                this.lifecycle = lifecycle;
            }

            public Task<ContentPackageInstallResult> InstallAsync(
                ContentInstallPlan plan,
                string archivePath,
                CancellationToken cancellationToken = default)
            {
                var installed = new InstalledContentPackage(
                    plan.Package.PackageId,
                    plan.Package.InstallRelativePath,
                    plan.Package.Revision,
                    plan.Package.Version,
                    plan.Package.InstalledBytes,
                    plan.Package.Sha256);
                lifecycle.Install(installed);
                return Task.FromResult(ContentPackageInstallResult.Success(installed));
            }
        }

        private sealed class OperationFactory : IContentPackageInstallCoordinatorFactory
        {
            private readonly Dictionary<string, Transfer> transfers =
                new Dictionary<string, Transfer>(StringComparer.Ordinal);
            private readonly Lifecycle lifecycle;

            public OperationFactory(Lifecycle lifecycle, bool failRetry = true)
            {
                this.lifecycle = lifecycle;
                transfers[SuccessId] = new Transfer();
                transfers[RetryId] = new Transfer { FailNext = failRetry };
            }

            public int CreateCalls { get; private set; }
            public int DownloadCalls(string packageId) => transfers[packageId].DownloadCalls;

            public ContentPackageInstallCoordinator Create(ContentPackageCatalog catalog, string packageId)
            {
                CreateCalls++;
                ContentPackageCatalogEntry entry = catalog.Find(packageId) ??
                    throw new InvalidOperationException("Fixture package was not found.");
                if (!transfers.TryGetValue(packageId, out Transfer transfer))
                {
                    transfer = new Transfer();
                    transfers.Add(packageId, transfer);
                }
                return new ContentPackageInstallCoordinator(
                    entry.Package,
                    new ContentPackagePlanner(lifecycle, new Storage(), 0),
                    transfer,
                    new Installer(lifecycle));
            }
        }

        private sealed class HapticSink : IHapticFeedbackSink
        {
            public int Pulses { get; private set; }
            public void Pulse() => Pulses++;
        }

        [UnityTest]
        public IEnumerator ContentScene_LoadsLocalizedPackagesAndSurvivesFailureRetry()
        {
            int originalScreenWidth = Screen.width;
            int originalScreenHeight = Screen.height;
            FullScreenMode originalMode = Screen.fullScreenMode;
            int mainThreadId = Environment.CurrentManagedThreadId;
            var lifecycle = new Lifecycle();
            var factory = new OperationFactory(lifecycle);
            var network = new Network();
            ContentManagementController.CatalogProviderOverride = new CatalogProvider(CreateCatalog(), true);
            ContentManagementController.OperationFactoryOverride = factory;
            ContentManagementController.LifecycleOverride = lifecycle;
            ContentManagementController.DownloadPolicyOverride = Policy(network);
            ContentManagementController.QueueStateStoreOverride = new QueueStateStore();
            var cues = new List<FeedbackCue>();
            var haptic = new HapticSink();
            UIFeedbackService.FeedbackPlayed += cues.Add;
            UIFeedbackService.RegisterHapticSink(haptic);

            ExperienceSettings originalExperience = null;
            string originalLanguage = null;
            CoreNeutralSceneCapture visualCapture = null;
            try
            {
                Screen.SetResolution(720, 1600, false);
                yield return null;
                if (ApplicationServices.Languages != null)
                {
                    originalLanguage = ApplicationServices.Languages.UiLanguageId;
                    ApplicationServices.Languages.SelectUiLanguage("en");
                    yield return null;
                }
                ContentLaunchRequest.Recommend(SuccessId);
                LogAssert.Expect(LogType.Warning, "Content package catalog warning: fixture network offline");
                AsyncOperation load = SceneManager.LoadSceneAsync("006_ContentScene", LoadSceneMode.Single);
                yield return load;
                yield return null;

                ContentManagementController controller = UnityEngine.Object.FindFirstObjectByType<ContentManagementController>();
                Assert.That(controller, Is.Not.Null);
                float deadline = Time.realtimeSinceStartup + 5f;
                while (!controller.IsReady && Time.realtimeSinceStartup < deadline)
                    yield return null;
                yield return null;

                Assert.That(controller.IsReady, Is.True, controller.InitializationError);
                Assert.That(controller.PackageCount, Is.EqualTo(2));
                Assert.That(controller.LastAppliedThreadId, Is.EqualTo(mainThreadId));
                Assert.That(controller.GetPackageState(SuccessId), Is.EqualTo(ContentPackageOperationState.Idle));
                Assert.That(ContentLaunchRequest.ConsumeRecommendation(), Is.Null,
                    "The one-shot recommendation intent must be consumed by Content.");

                UIDocument document = controller.GetComponent<UIDocument>();
                Assert.That(document, Is.Not.Null);
                Assert.That(document.visualTreeAsset, Is.Not.Null);
                VisualElement safeAreaRoot = document.rootVisualElement.Q<VisualElement>("safe-area");
                Assert.That(safeAreaRoot.ClassListContains("safe-area-bound"), Is.True);
                var viewport = new VisualElement { name = "content-contract-viewport" };
                viewport.style.position = Position.Relative;
                viewport.style.width = 720f;
                viewport.style.height = 1600f;
                VisualElement pageRoot = document.rootVisualElement.Q<VisualElement>("content-management");
                document.rootVisualElement.Clear();
                document.rootVisualElement.Add(viewport);
                viewport.Add(pageRoot);
                MobilePageShell mobilePageShell = GetPrivateField<MobilePageShell>(controller, "mobilePageShell");
                UiToolkitSafeAreaBinding pageSafeArea = GetPrivateField<UiToolkitSafeAreaBinding>(
                    mobilePageShell,
                    "safeAreaBinding");
                pageSafeArea.Suspend();
                safeAreaRoot.AddToClassList("mobile-layout--compact");
                safeAreaRoot.style.paddingLeft = 48f;
                safeAreaRoot.style.paddingTop = 60f;
                safeAreaRoot.style.paddingRight = 12f;
                safeAreaRoot.style.paddingBottom = 84f;
                visualCapture = CoreNeutralSceneCapture.BeginForFixedViewport(document, viewport,
                    "Content scene with an in-memory two-package cached/offline catalog, fake transfer/install " +
                    "services and an empty in-memory installed registry; no catalog download or user inventory.");
                yield return null;
                yield return null;
                Rect safeContent = InsetRect(safeAreaRoot.worldBound, safeAreaRoot.resolvedStyle);
                Assert.That((Color32)pageRoot.resolvedStyle.backgroundColor,
                    Is.EqualTo(new Color32(242, 247, 248, 255)));
                AssertContained(safeContent,
                    document.rootVisualElement.Q<VisualElement>("mobile-top-bar").worldBound,
                    "content top bar");
                AssertContained(safeContent,
                    document.rootVisualElement.Q<VisualElement>("mobile-bottom-navigation").worldBound,
                    "content bottom navigation");
                VisualElement launchBanner = document.rootVisualElement.Q<VisualElement>("content-launch-banner");
                Assert.That(launchBanner.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(document.rootVisualElement.Q<Label>("content-launch-body").text,
                    Does.Contain(SuccessId));
                foreach (string destination in new[] { "home", "gacha", "collection", "content", "settings" })
                {
                    VisualElement nav = document.rootVisualElement.Q<VisualElement>("nav-" + destination);
                    Assert.That(nav, Is.Not.Null, destination);
                    Assert.That(nav.worldBound.height, Is.GreaterThanOrEqualTo(48f), destination);
                    AssertContained(safeContent, nav.worldBound, destination);
                }
                float initialSafePaddingLeft = safeAreaRoot.resolvedStyle.paddingLeft;
                float initialSafePaddingTop = safeAreaRoot.resolvedStyle.paddingTop;
                float initialSafePaddingRight = safeAreaRoot.resolvedStyle.paddingRight;
                float initialSafePaddingBottom = safeAreaRoot.resolvedStyle.paddingBottom;
                VisualElement contentShell = document.rootVisualElement.Q<VisualElement>("content-shell");
                AssertNoInlineVisibilityTransform(contentShell);
                Assert.That(contentShell.resolvedStyle.opacity,
                    Is.EqualTo(1f).Within(0.01f),
                    "Entrance motion must never make the content controls unreadable.");
                yield return new WaitForSecondsRealtime(0.4f);
                Assert.That(contentShell.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(contentShell.resolvedStyle.visibility, Is.EqualTo(Visibility.Visible));
                Assert.That(contentShell.layout.width, Is.GreaterThan(0f));
                Assert.That(contentShell.layout.height, Is.GreaterThan(0f));
                Assert.That(contentShell.resolvedStyle.opacity,
                    Is.EqualTo(1f).Within(0.01f),
                    "The attached content shell must repaint visible without a resize or app resume.");
                Assert.That(safeAreaRoot.resolvedStyle.paddingLeft, Is.EqualTo(initialSafePaddingLeft).Within(0.01f));
                Assert.That(safeAreaRoot.resolvedStyle.paddingTop, Is.EqualTo(initialSafePaddingTop).Within(0.01f));
                Assert.That(safeAreaRoot.resolvedStyle.paddingRight, Is.EqualTo(initialSafePaddingRight).Within(0.01f));
                Assert.That(safeAreaRoot.resolvedStyle.paddingBottom, Is.EqualTo(initialSafePaddingBottom).Within(0.01f),
                    "Repeated Safe Area refreshes must not accumulate padding.");
                AssertNoInlineVisibilityTransform(contentShell);
                Assert.That(document.rootVisualElement.Q<VisualElement>("package-" + SuccessId), Is.Not.Null);
                Assert.That(document.rootVisualElement.Q<VisualElement>("package-" + RetryId), Is.Not.Null);
                document.rootVisualElement.Q<ListView>("package-list").ScrollToItem(0);
                yield return null;
                Label catalogStatus = document.rootVisualElement.Q<Label>("catalog-status");
                Assert.That(catalogStatus.text, Does.StartWith("Offline"));
                Assert.That(catalogStatus.ClassListContains("is-warning"), Is.True);
                VisualElement initialView = document.visualTreeAsset.CloneTree();
                initialView.style.position = Position.Absolute;
                initialView.style.visibility = Visibility.Hidden;
                document.rootVisualElement.Add(initialView);
                yield return null;
                DisplayStyle initialErrorDisplay = initialView.Q("content-error-panel").resolvedStyle.display;
                initialView.RemoveFromHierarchy();
                Assert.That(initialErrorDisplay, Is.EqualTo(DisplayStyle.None),
                    "The scene template must hide an empty catalog error before startup localization completes.");
                VisualElement filters = document.rootVisualElement.Q("content-filters");
                VisualElement filterToggle = document.rootVisualElement.Q("content-filter-toggle");
                Assert.That(filters.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Assert.That(ActionText(filterToggle), Is.EqualTo("Filters"));
                SendPointerDown(filterToggle);
                SendPointerUp(filterToggle);
                yield return null;
                Assert.That(filters.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(ActionText(filterToggle), Is.EqualTo("Hide filters"));
                Assert.That(filters.resolvedStyle.flexWrap, Is.EqualTo(Wrap.NoWrap),
                    "Compact filters must not flow into a second, clipped column.");
                VisualElement generationFilter = filters.Q("content-generation-filter");
                VisualElement statusFilter = filters.Q("content-install-filter");
                Assert.That(statusFilter.worldBound.yMin, Is.GreaterThanOrEqualTo(generationFilter.worldBound.yMax));
                Assert.That(statusFilter.worldBound.xMax, Is.LessThanOrEqualTo(filters.worldBound.xMax));
                var languageFilter = document.rootVisualElement.Q<DropdownField>("content-language-filter");
                VisualElement languageInput = languageFilter.Q<VisualElement>(className: "unity-base-popup-field__input");
                Assert.That(languageFilter.value, Is.Not.Empty);
                Assert.That(languageInput.worldBound.height, Is.GreaterThanOrEqualTo(48f));
                AssertLanguageChoicesFit(languageFilter, languageInput);
                if (visualCapture != null)
                    yield return visualCapture.Capture("content-ready", "ready-offline-cached-catalog", pageRoot);
                viewport.style.width = 1080f;
                safeAreaRoot.RemoveFromClassList("mobile-layout--compact");
                yield return null;
                yield return null;
                AssertLanguageChoicesFit(languageFilter, languageInput);
                viewport.style.width = 720f;
                safeAreaRoot.AddToClassList("mobile-layout--compact");
                yield return null;
                yield return null;
                SendPointerDown(filterToggle);
                SendPointerUp(filterToggle);
                yield return null;
                Assert.That(filters.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Assert.That(document.rootVisualElement.Query<Button>().ToList(), Is.Empty,
                    "The content page must not enter UI Toolkit's unstable native Button render path on Android.");
                AssertStableActionControl(document.rootVisualElement.Q<VisualElement>("refresh-button"));
                AssertStableActionControl(document.rootVisualElement.Q<VisualElement>("back-button"));
                VisualElement successRow = document.rootVisualElement.Q<VisualElement>("package-" + SuccessId);
                VisualElement download = successRow.Q<VisualElement>("download-button");
                VisualElement pause = successRow.Q<VisualElement>("pause-button");
                VisualElement remove = successRow.Q<VisualElement>("remove-button");
                VisualElement cancel = successRow.Q<VisualElement>("cancel-button");
                VisualElement actions = download.parent;
                AssertPersistentActionBar(actions, download, pause, remove, cancel);
                Assert.That(download.enabledSelf, Is.True);
                Assert.That(pause.enabledSelf, Is.True);
                Assert.That(remove.enabledSelf, Is.True);
                Assert.That(cancel.enabledSelf, Is.True);
                Label unavailableRemoveLabel = remove.Q<Label>();
                Assert.That(unavailableRemoveLabel.ClassListContains("is-disabled"), Is.True);
                remove.Focus();
                yield return null;
                Color unavailableColor = unavailableRemoveLabel.resolvedStyle.color;
                Assert.That(unavailableColor.r, Is.EqualTo(85f / 255f).Within(0.02f));
                Assert.That(unavailableColor.g, Is.EqualTo(97f / 255f).Within(0.02f));
                Assert.That(unavailableColor.b, Is.EqualTo(112f / 255f).Within(0.02f));
                Assert.That(unavailableColor.a, Is.EqualTo(1f).Within(0.02f),
                    "Focused unavailable actions must retain disabled visual semantics.");
                Assert.That(unavailableRemoveLabel.resolvedStyle.unityFontStyleAndWeight, Is.EqualTo(FontStyle.Normal));
                Assert.That(unavailableRemoveLabel.resolvedStyle.borderBottomColor.a, Is.Zero);
                Assert.That(remove.resolvedStyle.backgroundColor.r, Is.EqualTo(218f / 255f).Within(0.02f));
                ScrollView packageScroll = document.rootVisualElement.Q<ListView>("package-list").Q<ScrollView>();
                Assert.That(packageScroll, Is.Not.Null);
                packageScroll.ScrollTo(pause);
                yield return null;
                successRow = document.rootVisualElement.Q<VisualElement>("package-" + SuccessId);
                download = successRow.Q<VisualElement>("download-button");
                pause = successRow.Q<VisualElement>("pause-button");
                remove = successRow.Q<VisualElement>("remove-button");
                cancel = successRow.Q<VisualElement>("cancel-button");
                actions = download.parent;
                int initialCueCount = cues.Count;
                Assert.That(pause.panel, Is.Not.Null, "The compact dynamic row action must remain attached before input.");
                VisualElement pickedPause = pause.panel.Pick(pause.worldBound.center);
                Assert.That(pickedPause == pause || pause.Contains(pickedPause), Is.True,
                    $"The compact pause action is covered by {pickedPause?.name ?? "nothing"}.");
                SendPointerDown(pause);
                Assert.That(pause.ClassListContains("is-pressed"), Is.False,
                    "The Android background render node must remain immutable while pressed.");
                Assert.That(ActionLabel(pause).ClassListContains("is-pressed"), Is.True,
                    "Manual pointer feedback should be isolated to the label without native :active state.");
                SendPointerUp(pause);
                Assert.That(ActionLabel(pause).ClassListContains("is-pressed"), Is.False);
                yield return null;
                Assert.That(controller.CancelPackage(SuccessId), Is.False);
                Assert.That(controller.RequestRemovePackage(SuccessId), Is.False);
                Assert.That(controller.GetPackageState(SuccessId), Is.EqualTo(ContentPackageOperationState.Idle));
                Assert.That(cues.Count, Is.EqualTo(initialCueCount), "Unavailable actions must have no feedback side effects.");

                originalExperience = ApplicationServices.ExperienceSettings?.Current;
                if (ApplicationServices.ExperienceSettings != null)
                {
                    ApplicationServices.ExperienceSettings.SetReduceMotion(true);
                    yield return null;
                    Assert.That(document.rootVisualElement.Q<VisualElement>("content-management")
                        .ClassListContains("reduce-motion"), Is.True);
                    Assert.That(document.rootVisualElement.Q<VisualElement>("content-shell").resolvedStyle.opacity,
                        Is.EqualTo(1f).Within(0.01f));
                }
                yield return new WaitForSecondsRealtime(0.35f);
                AssertPersistentActionBar(actions, download, pause, remove, cancel);
                Rect[] persistentGeometry = CaptureActionGeometry(actions, download, pause, remove, cancel);

                SendPointerDown(download);
                Assert.That(download.ClassListContains("is-pressed"), Is.False);
                Assert.That(ActionLabel(download).ClassListContains("is-pressed"), Is.True);
                SendPointerUp(download);
                Assert.That(ActionLabel(download).ClassListContains("is-pressed"), Is.False);
                yield return null;
                Assert.That(controller.GetPackageState(SuccessId), Is.EqualTo(ContentPackageOperationState.Idle),
                    "A package download must not start before the shared confirmation is accepted.");
                VisualElement cancelDownload = document.rootVisualElement.Q<VisualElement>("confirmation-cancel");
                Assert.That(cancelDownload, Is.Not.Null);
                SendPointerDown(cancelDownload);
                SendPointerUp(cancelDownload);
                yield return null;
                Assert.That(controller.GetPackageState(SuccessId), Is.EqualTo(ContentPackageOperationState.Idle),
                    "Cancelling the confirmation must create or start no download.");
                SendPointerDown(download);
                SendPointerUp(download);
                yield return null;
                VisualElement confirmDownload = document.rootVisualElement.Q<VisualElement>("confirmation-confirm");
                Assert.That(confirmDownload, Is.Not.Null);
                MobileConfirmationPresenter confirmationPresenter =
                    GetPrivateField<MobileConfirmationPresenter>(controller, "confirmationPresenter");
                UiToolkitSafeAreaBinding sheetSafeArea = GetPrivateField<UiToolkitSafeAreaBinding>(
                    confirmationPresenter.Sheet,
                    "safeAreaBinding");
                sheetSafeArea.Suspend();
                confirmationPresenter.Sheet.SafeArea.style.paddingLeft = 48f;
                confirmationPresenter.Sheet.SafeArea.style.paddingTop = 60f;
                confirmationPresenter.Sheet.SafeArea.style.paddingRight = 12f;
                confirmationPresenter.Sheet.SafeArea.style.paddingBottom = 84f;
                yield return null;
                yield return null;
                AssertContained(
                    InsetRect(confirmationPresenter.Sheet.SafeArea.worldBound,
                        confirmationPresenter.Sheet.SafeArea.resolvedStyle),
                    confirmationPresenter.Sheet.Panel.worldBound,
                    "download confirmation sheet");
                VisualElement downloadDetails = confirmationPresenter.Root.Q("download-confirmation-details");
                Assert.That(downloadDetails.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(DownloadConfirmationText(downloadDetails, "pack"), Is.EqualTo("Content packs · " + SuccessId));
                Assert.That(downloadDetails.Q("download-confirmation-language").resolvedStyle.display,
                    Is.EqualTo(DisplayStyle.None), "Legacy packs have no declared card language.");
                Assert.That(DownloadConfirmationText(downloadDetails, "size"), Is.EqualTo("Download size · 100 B"));
                Assert.That(DownloadConfirmationText(downloadDetails, "installed"), Is.EqualTo("Size after installation · 200 B"));
                Assert.That(DownloadConfirmationText(downloadDetails, "available"), Is.EqualTo("Available space · 1.0 MiB"));
                Assert.That(DownloadConfirmationText(downloadDetails, "required"), Is.EqualTo("Required space · 300 B"));
                Assert.That(DownloadConfirmationText(downloadDetails, "network"), Is.EqualTo("Current network · Wi-Fi"));
                VisualElement packDetails = downloadDetails.Q("download-confirmation-pack");
                Assert.That(packDetails.Q<Label>("caption").worldBound.xMax,
                    Is.LessThanOrEqualTo(packDetails.Q<Label>("value").worldBound.xMin + 1f));
                Assert.That(confirmationPresenter.Sheet.Actions.resolvedStyle.flexDirection,
                    Is.EqualTo(FlexDirection.ColumnReverse));
                if (visualCapture != null)
                    yield return visualCapture.Capture("content-download-confirmation", "single-package", pageRoot);
                network.Type = ContentNetworkType.Offline;
                SendPointerDown(confirmDownload);
                SendPointerUp(confirmDownload);
                yield return null;
                Assert.That(controller.GetPackageState(SuccessId), Is.EqualTo(ContentPackageOperationState.Idle),
                    "Confirm must re-run preflight and refuse a download after the network becomes offline.");
                Assert.That(factory.DownloadCalls(SuccessId), Is.Zero);
                network.Type = ContentNetworkType.WifiOrEthernet;
                SendPointerDown(download);
                SendPointerUp(download);
                yield return null;
                confirmDownload = document.rootVisualElement.Q<VisualElement>("confirmation-confirm");
                SendPointerDown(confirmDownload);
                SendPointerUp(confirmDownload);
                SendPointerDown(confirmDownload);
                SendPointerUp(confirmDownload);
                deadline = Time.realtimeSinceStartup + 5f;
                while (controller.GetPackageState(SuccessId) != ContentPackageOperationState.Downloading &&
                       controller.GetPackageState(SuccessId) != ContentPackageOperationState.Succeeded &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(controller.GetPackageState(SuccessId), Is.EqualTo(ContentPackageOperationState.Downloading));
                while (factory.DownloadCalls(SuccessId) == 0 && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(factory.DownloadCalls(SuccessId), Is.EqualTo(1),
                    "Repeated confirmation input must start one transfer.");
                Assert.That(cancel.enabledSelf, Is.True);
                Assert.That(download.enabledSelf, Is.True);
                Assert.That(remove.enabledSelf, Is.True);
                AssertPersistentActionBar(actions, download, pause, remove, cancel,
                    expectedGeometry: persistentGeometry);
                Assert.That(controller.StartOrRetryPackage(SuccessId), Is.False);
                Assert.That(controller.RequestRemovePackage(SuccessId), Is.False);
                controller.gameObject.SendMessage("OnApplicationPause", true);
                while (controller.GetPackageState(SuccessId) != ContentPackageOperationState.Paused &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(controller.GetPackageState(SuccessId), Is.EqualTo(ContentPackageOperationState.Paused));
                yield return null;
                yield return null;
                Assert.That(document.rootVisualElement.Q("package-" + SuccessId), Is.SameAs(successRow),
                    "The paused package row must keep its attached action controls.");
                Assert.That(download.enabledSelf, Is.True);
                Assert.That(pause.enabledSelf, Is.True);
                Assert.That(cancel.enabledSelf, Is.True);
                AssertPersistentActionBar(actions, download, pause, remove, cancel,
                    expectedGeometry: persistentGeometry);
                Assert.That(controller.StartOrRetryPackage(SuccessId), Is.True);
                while (controller.GetPackageState(SuccessId) != ContentPackageOperationState.Succeeded &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(controller.GetPackageState(SuccessId), Is.EqualTo(ContentPackageOperationState.Succeeded));
                Assert.That(cues, Does.Contain(FeedbackCue.DownloadStart));
                Assert.That(cues, Does.Contain(FeedbackCue.DownloadComplete));
                Assert.That(haptic.Pulses, Is.EqualTo(1));

                LogAssert.Expect(
                    LogType.Warning,
                    "Content package operation failed for 'zh.retry' at Download: fixture transfer failed");
                int errorsBeforeRetry = cues.Count(cue => cue == FeedbackCue.Error);
                Assert.That(controller.StartOrRetryPackage(RetryId), Is.True);
                deadline = Time.realtimeSinceStartup + 5f;
                while (controller.GetPackageState(RetryId) != ContentPackageOperationState.Failed &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(controller.GetPackageState(RetryId), Is.EqualTo(ContentPackageOperationState.Failed));
                Assert.That(cues.Count(cue => cue == FeedbackCue.Error), Is.EqualTo(errorsBeforeRetry + 1));

                Assert.That(controller.StartOrRetryPackage(RetryId), Is.True);
                deadline = Time.realtimeSinceStartup + 5f;
                while (controller.GetPackageState(RetryId) != ContentPackageOperationState.Succeeded &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(controller.GetPackageState(RetryId), Is.EqualTo(ContentPackageOperationState.Succeeded));
                Assert.That(cues.Count(cue => cue == FeedbackCue.Error), Is.EqualTo(errorsBeforeRetry + 1));
                Assert.That(controller.LastAppliedThreadId, Is.EqualTo(mainThreadId));

                Assert.That(controller.IsPackageInstalled(SuccessId), Is.True);
                Assert.That(remove, Is.Not.Null);
                Assert.That(ActionText(remove), Is.EqualTo("Remove"));
                Assert.That(download.enabledSelf, Is.True);
                Assert.That(pause.enabledSelf, Is.True);
                Assert.That(remove.enabledSelf, Is.True);
                Assert.That(cancel.enabledSelf, Is.True);
                Assert.That(actions.ClassListContains("content-package-row__actions"), Is.True);
                AssertPersistentActionBar(actions, download, pause, remove, cancel,
                    expectedGeometry: persistentGeometry);
                Assert.That(controller.StartOrRetryPackage(SuccessId), Is.False);
                Assert.That(controller.PausePackage(SuccessId), Is.False);
                Assert.That(controller.CancelPackage(SuccessId), Is.False);
                Assert.That(controller.RequestRemovePackage(SuccessId), Is.True);
                yield return null;
                Assert.That(ActionText(remove), Is.EqualTo("Remove"));
                Assert.That(remove.enabledSelf, Is.True);
                Assert.That(cancel.enabledSelf, Is.True);
                AssertPersistentActionBar(actions, download, pause, remove, cancel,
                    expectedGeometry: persistentGeometry);
                VisualElement cancelRemoval = document.rootVisualElement.Q<VisualElement>("confirmation-cancel");
                Assert.That(cancelRemoval, Is.Not.Null);
                SendPointerDown(cancelRemoval);
                SendPointerUp(cancelRemoval);
                yield return null;
                Assert.That(remove.enabledSelf, Is.True);
                Assert.That(cancel.enabledSelf, Is.True);
                AssertPersistentActionBar(actions, download, pause, remove, cancel,
                    expectedGeometry: persistentGeometry);
                Assert.That(controller.RequestRemovePackage(SuccessId), Is.True);
                yield return null;
                VisualElement confirmRemoval = document.rootVisualElement.Q<VisualElement>("confirmation-danger-confirm");
                Assert.That(confirmRemoval, Is.Not.Null);
                SendPointerDown(confirmRemoval);
                SendPointerUp(confirmRemoval);
                SendPointerDown(confirmRemoval);
                SendPointerUp(confirmRemoval);
                deadline = Time.realtimeSinceStartup + 5f;
                while ((controller.IsPackageInstalled(SuccessId) ||
                        controller.GetPackageState(SuccessId) != ContentPackageOperationState.Idle) &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(controller.IsPackageInstalled(SuccessId), Is.False);
                Assert.That(controller.GetPackageState(SuccessId), Is.EqualTo(ContentPackageOperationState.Idle));
                Assert.That(lifecycle.RemoveCalls, Is.EqualTo(1),
                    "Repeated destructive confirmation input must remove once.");
                Assert.That(cues.Count(cue => cue == FeedbackCue.Confirm), Is.GreaterThanOrEqualTo(2));

                Assert.That(controller.StartOrRetryPackage(SuccessId), Is.True);
                deadline = Time.realtimeSinceStartup + 5f;
                while (controller.GetPackageState(SuccessId) != ContentPackageOperationState.Succeeded &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(controller.IsPackageInstalled(SuccessId), Is.True);
                Assert.That(haptic.Pulses, Is.GreaterThanOrEqualTo(4));

                if (ApplicationServices.Languages != null)
                {
                    ApplicationServices.Languages.SelectUiLanguage("zh");
                    Label title = document.rootVisualElement.Q<Label>("content-title");
                    deadline = Time.realtimeSinceStartup + 5f;
                    while (title.text != "内容库" && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    Assert.That(title.text, Is.EqualTo("内容库"));
                    Assert.That(catalogStatus.text, Does.StartWith("离线模式"));
                    yield return null;
                    successRow = document.rootVisualElement.Q<VisualElement>("package-" + SuccessId);
                    download = successRow.Q<VisualElement>("download-button");
                    pause = successRow.Q<VisualElement>("pause-button");
                    remove = successRow.Q<VisualElement>("remove-button");
                    cancel = successRow.Q<VisualElement>("cancel-button");
                    actions = download.parent;
                    Assert.That(ActionText(download), Is.EqualTo("下载"));
                    AssertPersistentActionBar(actions, download, pause, remove, cancel, false);

                    ApplicationServices.Languages.SelectUiLanguage("ja");
                    deadline = Time.realtimeSinceStartup + 5f;
                    while (title.text != "コンテンツライブラリ" && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    Assert.That(title.text, Is.EqualTo("コンテンツライブラリ"));
                    Assert.That(controller.RequestRemovePackage(SuccessId), Is.True);
                    deadline = Time.realtimeSinceStartup + 5f;
                    while (confirmationPresenter.Sheet.Title.text != "ダウンロード済みコンテンツを削除しますか？" &&
                           Time.realtimeSinceStartup < deadline)
                        yield return null;
                    Assert.That(confirmationPresenter.Sheet.Title.text,
                        Is.EqualTo("ダウンロード済みコンテンツを削除しますか？"));
                    yield return null;
                    yield return null;
                    Assert.That(confirmationPresenter.Sheet.Body.resolvedStyle.whiteSpace,
                        Is.EqualTo(WhiteSpace.Normal));
                    Assert.That(downloadDetails.resolvedStyle.display, Is.EqualTo(DisplayStyle.None),
                        "Removal must not inherit details from the preceding download confirmation.");
                    AssertContained(
                        InsetRect(confirmationPresenter.Sheet.SafeArea.worldBound,
                            confirmationPresenter.Sheet.SafeArea.resolvedStyle),
                        confirmationPresenter.Sheet.Panel.worldBound,
                        "Japanese destructive confirmation sheet");
                    VisualElement japaneseDangerConfirm =
                        document.rootVisualElement.Q<VisualElement>("confirmation-danger-confirm");
                    Assert.That(japaneseDangerConfirm.worldBound.height, Is.GreaterThanOrEqualTo(48f));
                    AssertContained(confirmationPresenter.Sheet.Panel.worldBound,
                        japaneseDangerConfirm.worldBound,
                        "Japanese destructive confirmation action");
                    VisualElement japaneseCancel =
                        document.rootVisualElement.Q<VisualElement>("confirmation-cancel");
                    SendPointerDown(japaneseCancel);
                    SendPointerUp(japaneseCancel);
                }

                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                visualCapture?.Dispose();
                Screen.SetResolution(originalScreenWidth, originalScreenHeight, originalMode);
                if (originalLanguage != null && ApplicationServices.Languages != null)
                    ApplicationServices.Languages.SelectUiLanguage(originalLanguage);
                if (originalExperience != null && ApplicationServices.ExperienceSettings != null)
                {
                    ApplicationServices.ExperienceSettings.SetSoundEnabled(originalExperience.SoundEnabled);
                    ApplicationServices.ExperienceSettings.SetReduceMotion(originalExperience.ReduceMotion);
                    ApplicationServices.ExperienceSettings.SetHapticsEnabled(originalExperience.HapticsEnabled);
                    ApplicationServices.ExperienceSettings.SetAnimationSpeed(originalExperience.AnimationSpeed);
                }
                UIFeedbackService.FeedbackPlayed -= cues.Add;
                UIFeedbackService.RegisterHapticSink(null);
                ContentManagementController.CatalogProviderOverride = null;
                ContentManagementController.OperationFactoryOverride = null;
                ContentManagementController.LifecycleOverride = null;
                ContentManagementController.DispatcherOverride = null;
                ContentManagementController.DownloadPolicyOverride = null;
                ContentManagementController.QueueStateStoreOverride = null;
            }
        }

        [UnityTest]
        public IEnumerator ContentScene_RescalesDownloadDetailsAndHeaderBack()
        {
            const string longPackageName = "Genetic Apex archive with complete reference card artwork and historical rule data";
            var fontScale = new TestFontScaleSource();
            using IDisposable fontScaleOverride = MobileTypography.OverrideSourceForTests(fontScale);
            var lifecycle = new Lifecycle();
            var factory = new OperationFactory(lifecycle);
            var network = new Network();
            ContentManagementController.CatalogProviderOverride = new CatalogProvider(
                CreateCatalog(successDisplayName: longPackageName, singlePackage: true));
            ContentManagementController.OperationFactoryOverride = factory;
            ContentManagementController.LifecycleOverride = lifecycle;
            ContentManagementController.DownloadPolicyOverride = Policy(network);
            ContentManagementController.QueueStateStoreOverride = new QueueStateStore();
            string originalLanguage = ApplicationServices.Languages?.UiLanguageId;
            try
            {
                ApplicationServices.Languages?.SelectUiLanguage("en");
                yield return SceneManager.LoadSceneAsync("006_ContentScene", LoadSceneMode.Single);
                var controller = UnityEngine.Object.FindFirstObjectByType<ContentManagementController>();
                Assert.That(controller, Is.Not.Null);
                float deadline = Time.realtimeSinceStartup + 5f;
                while (!controller.IsReady && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(controller.IsReady, Is.True, controller.InitializationError);

                UIDocument document = controller.GetComponent<UIDocument>();
                VisualElement page = document.rootVisualElement.Q("content-management");
                var viewport = new VisualElement();
                viewport.style.width = 720f;
                viewport.style.height = 1600f;
                document.rootVisualElement.Clear();
                document.rootVisualElement.Add(viewport);
                viewport.Add(page);
                using CoreNeutralSceneCapture capture = CoreNeutralSceneCapture.BeginForFixedViewport(document, viewport,
                    "Content download confirmation with long synthetic pack metadata and changing system font scale.");

                VisualElement packageRow = page.Q("package-" + SuccessId);
                while (packageRow == null && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    packageRow = page.Q("package-" + SuccessId);
                }
                Assert.That(page.Q<Label>("catalog-status").text, Is.EqualTo("1 content pack available."));
                Assert.That(packageRow, Is.Not.Null);
                Assert.That(page.Q("package-list").worldBound.yMin,
                    Is.LessThan(page.Q("content-selection").worldBound.yMin));
                Assert.That(page.Q("content-queue-actions").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                VisualElement libraryCover = packageRow.Q("package-cover");
                Assert.That(libraryCover.resolvedStyle.backgroundImage.texture, Is.Not.Null);
                Assert.That(packageRow.Q("download-button").ClassListContains("content-button--primary"), Is.True);
                Assert.That(packageRow.Q("remove-button").ClassListContains("content-button--quiet"), Is.True);
                if (capture != null)
                    yield return capture.Capture("content-library-scale-100", "system-font-100", page);

                controller.SelectAllFilteredPackages();
                var session = (MobileAccessibilitySession)typeof(MobileAccessibility)
                    .GetField("session", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
                while (!session.Model.Contains("content/download-selected") && Time.realtimeSinceStartup < deadline)
                {
                    session.Refresh();
                    yield return null;
                }
                Assert.That(session.TryActivate("content/download-selected"), Is.True);
                var confirmation = GetPrivateField<MobileConfirmationPresenter>(controller, "confirmationPresenter");
                Assert.That(confirmation.IsVisible, Is.True);
                VisualElement pack = confirmation.Root.Q("download-confirmation-pack");
                Label caption = pack.Q<Label>("caption");
                Label value = pack.Q<Label>("value");
                Label back = page.Q<Label>("back-button-label");
                VisualElement preview = page.Q("download-series-preview");
                Label previewName = preview.Q<Label>(className: "content-download-preview__name");
                yield return null;
                Assert.That(preview.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(previewName.text, Is.EqualTo(longPackageName));
                Assert.That(previewName.resolvedStyle.fontSize, Is.EqualTo(17f));
                Assert.That(preview.Q("package-cover").resolvedStyle.width,
                    Is.GreaterThan(libraryCover.resolvedStyle.width * 2f));
                Assert.That(value.text, Does.Contain(longPackageName));
                Assert.That(caption.resolvedStyle.fontSize, Is.EqualTo(17f));
                Assert.That(value.resolvedStyle.fontSize, Is.EqualTo(17f));
                Assert.That(back.resolvedStyle.fontSize, Is.EqualTo(16f));
                if (capture != null)
                    yield return capture.Capture("content-download-scale-100", "system-font-100", page);

                fontScale.Set(2f);
                yield return null;
                yield return null;
                Assert.That(caption.resolvedStyle.fontSize, Is.EqualTo(34f));
                Assert.That(value.resolvedStyle.fontSize, Is.EqualTo(34f));
                Assert.That(back.resolvedStyle.fontSize, Is.EqualTo(32f));
                Assert.That(previewName.resolvedStyle.fontSize, Is.EqualTo(34f));
                Assert.That(value.resolvedStyle.whiteSpace, Is.EqualTo(WhiteSpace.Normal));
                Vector2 textSize = value.MeasureTextSize(value.text, value.contentRect.width,
                    VisualElement.MeasureMode.AtMost, 0f, VisualElement.MeasureMode.Undefined);
                Assert.That(textSize.y, Is.GreaterThan(34f * 1.5f));
                Assert.That(value.contentRect.height, Is.GreaterThanOrEqualTo(textSize.y - 1f));
                if (capture != null)
                    yield return capture.Capture("content-download-scale-200", "system-font-200", page);

                session.Refresh();
                Assert.That(session.TryActivate("content/confirmation/cancel"), Is.True);
                Assert.That(confirmation.IsVisible, Is.False);
                Assert.That(preview.ClassListContains("is-visible"), Is.False);
                if (capture != null)
                    yield return capture.Capture("content-library-scale-200", "system-font-200", page);
                session.Refresh();
                Assert.That(session.TryActivate("content/download-selected"), Is.True);

                viewport.style.height = 1024f;
                yield return null;
                VisualElement confirm = confirmation.Confirm.Root;
                confirmation.Sheet.Scroll.ScrollTo(confirm);
                yield return null;
                AssertContained(confirmation.Sheet.Scroll.contentViewport.worldBound, confirm.worldBound,
                    "large-type download button");
                network.Type = ContentNetworkType.Offline;
                Assert.That(session.TryActivate("content/confirmation/confirm"), Is.True);
                Assert.That(confirmation.IsVisible, Is.False);
                Assert.That(preview.ClassListContains("is-visible"), Is.False);
                Assert.That(factory.DownloadCalls(SuccessId) + factory.DownloadCalls(RetryId), Is.Zero);
            }
            finally
            {
                if (originalLanguage != null)
                    ApplicationServices.Languages?.SelectUiLanguage(originalLanguage);
                ContentManagementController.CatalogProviderOverride = null;
                ContentManagementController.OperationFactoryOverride = null;
                ContentManagementController.LifecycleOverride = null;
                ContentManagementController.DownloadPolicyOverride = null;
                ContentManagementController.QueueStateStoreOverride = null;
            }
        }

        [UnityTest]
        public IEnumerator Content_SettingsReturnKeepsOriginalCallerAndFourPrimaryDestinations()
        {
            var lifecycle = new Lifecycle();
            ContentManagementController.CatalogProviderOverride = new CatalogProvider(CreateCatalog());
            ContentManagementController.OperationFactoryOverride = new OperationFactory(lifecycle);
            ContentManagementController.LifecycleOverride = lifecycle;
            ContentManagementController.DownloadPolicyOverride = Policy(new Network());
            ContentManagementController.QueueStateStoreOverride = new QueueStateStore();
            try
            {
                ContentReturnNavigation.RememberCurrentScene("003_GachaScene");
                yield return SceneManager.LoadSceneAsync("006_ContentScene", LoadSceneMode.Single);
                yield return null;
                ContentManagementController content = UnityEngine.Object.FindFirstObjectByType<ContentManagementController>();
                float deadline = Time.realtimeSinceStartup + 5f;
                while (!content.IsReady && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(content.IsReady, Is.True, content.InitializationError);
                VisualElement root = content.GetComponent<UIDocument>().rootVisualElement;
                Assert.That(root.Q<VisualElement>("mobile-bottom-navigation").childCount, Is.EqualTo(4));
                VisualElement settings = root.Q<VisualElement>("mobile-top-bar").Q<VisualElement>("nav-settings");
                Assert.That(settings, Is.Not.Null);
                SendPointerDown(settings);
                SendPointerUp(settings);
                deadline = Time.realtimeSinceStartup + 5f;
                while (SceneManager.GetActiveScene().name != "005_SettingScene" && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("005_SettingScene"));
                yield return null;
                yield return null;
                Assert.That(SettingsReturnNavigation.PeekOrDefault(), Is.EqualTo(MobileDestination.Content));
                MonoBehaviour controller = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                        FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Single(component => component.GetType().Name == "MainMenuBackController");
                var page = (MobileSettingsPresenter)controller.GetType().GetProperty("SettingsPresenter")
                    .GetValue(controller);
                SendPointerDown(page.BackAction.Root);
                SendPointerUp(page.BackAction.Root);
                deadline = Time.realtimeSinceStartup + 8f;
                while (SceneManager.GetActiveScene().name != "006_ContentScene" && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("006_ContentScene"));
                yield return null;
                Assert.That(ContentReturnNavigation.PeekOrDefault("002_MainMenuScene"), Is.EqualTo("003_GachaScene"));
                Assert.That(SettingsReturnNavigation.PeekOrDefault(), Is.EqualTo(MobileDestination.Home));
            }
            finally
            {
                ContentManagementController.CatalogProviderOverride = null;
                ContentManagementController.OperationFactoryOverride = null;
                ContentManagementController.LifecycleOverride = null;
                ContentManagementController.DownloadPolicyOverride = null;
                ContentManagementController.QueueStateStoreOverride = null;
                SettingsReturnNavigation.Clear();
                ContentReturnNavigation.Clear();
            }
        }

        private static T GetPrivateField<T>(object owner, string fieldName) where T : class
        {
            FieldInfo field = owner.GetType().GetField(fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName);
            var value = field.GetValue(owner) as T;
            Assert.That(value, Is.Not.Null, fieldName);
            return value;
        }

        private static Rect InsetRect(Rect outer, IResolvedStyle style)
        {
            return new Rect(
                outer.xMin + style.paddingLeft,
                outer.yMin + style.paddingTop,
                outer.width - style.paddingLeft - style.paddingRight,
                outer.height - style.paddingTop - style.paddingBottom);
        }

        private static void AssertContained(Rect outer, Rect inner, string label)
        {
            Assert.That(inner.xMin, Is.GreaterThanOrEqualTo(outer.xMin - 1f), label + " left");
            Assert.That(inner.yMin, Is.GreaterThanOrEqualTo(outer.yMin - 1f), label + " top");
            Assert.That(inner.xMax, Is.LessThanOrEqualTo(outer.xMax + 1f), label + " right");
            Assert.That(inner.yMax, Is.LessThanOrEqualTo(outer.yMax + 1f), label + " bottom");
        }

        [UnityTest]
        public IEnumerator ContentScene_BatchSelectionDownloadsAllPackagesAndUpdatesCapacity()
        {
            var fontScale = new TestFontScaleSource();
            using IDisposable fontScaleOverride = MobileTypography.OverrideSourceForTests(fontScale);
            var lifecycle = new Lifecycle();
            var factory = new OperationFactory(lifecycle, false);
            var network = new Network();
            var policy = Policy(network, true, 100);
            var queueState = new QueueStateStore();
            ContentManagementController.CatalogProviderOverride = new CatalogProvider(CreateCatalog(includeCardLanguages: true));
            ContentManagementController.OperationFactoryOverride = factory;
            ContentManagementController.LifecycleOverride = lifecycle;
            ContentManagementController.DownloadPolicyOverride = policy;
            ContentManagementController.QueueStateStoreOverride = queueState;
            string originalLanguage = null;
            try
            {
                if (ApplicationServices.Languages != null)
                {
                    originalLanguage = ApplicationServices.Languages.UiLanguageId;
                    ApplicationServices.Languages.SelectUiLanguage("en");
                    yield return null;
                }
                AsyncOperation load = SceneManager.LoadSceneAsync("006_ContentScene", LoadSceneMode.Single);
                yield return load;
                yield return null;

                ContentManagementController controller =
                    UnityEngine.Object.FindFirstObjectByType<ContentManagementController>();
                Assert.That(controller, Is.Not.Null);
                float deadline = Time.realtimeSinceStartup + 5f;
                while (!controller.IsReady && Time.realtimeSinceStartup < deadline)
                    yield return null;

                Assert.That(controller.IsReady, Is.True, controller.InitializationError);
                UIDocument document = controller.GetComponent<UIDocument>();
                VisualElement initialRoot = document.rootVisualElement;
                VisualElement page = initialRoot.Q("content-management");
                var viewport = new VisualElement();
                viewport.style.width = 720f;
                viewport.style.height = 1600f;
                initialRoot.Clear();
                initialRoot.Add(viewport);
                viewport.Add(page);
                using CoreNeutralSceneCapture capture = CoreNeutralSceneCapture.BeginForFixedViewport(document, viewport,
                    "Two independent content packages and the library's two scroll boundaries.");
                ScrollView shell = page.Q<ScrollView>("content-shell");
                ListView packages = page.Q<ListView>("package-list");
                ScrollView packageScroll = packages.Q<ScrollView>();
                yield return null;
                yield return null;
                Assert.That(shell.touchScrollBehavior, Is.EqualTo(ScrollView.TouchScrollBehavior.Clamped));
                Assert.That(packageScroll.touchScrollBehavior, Is.EqualTo(ScrollView.TouchScrollBehavior.Clamped));
                Assert.That(packageScroll.nestedInteractionKind,
                    Is.EqualTo(ScrollView.NestedInteractionKind.ForwardScrolling));
                Assert.That(shell.verticalScroller.highValue, Is.GreaterThanOrEqualTo(-1f));
                Assert.That(packageScroll.verticalScroller.highValue, Is.GreaterThanOrEqualTo(-1f));
                shell.scrollOffset = new Vector2(0f, -200f);
                packageScroll.scrollOffset = new Vector2(0f, -200f);
                Assert.That(shell.scrollOffset.y, Is.EqualTo(0f).Within(1f));
                Assert.That(packageScroll.scrollOffset.y, Is.EqualTo(0f).Within(1f));
                foreach (string packageId in new[] { SuccessId, RetryId })
                {
                    VisualElement row = packages.Q("package-" + packageId);
                    Assert.That(row, Is.Not.Null, packageId);
                    AssertContained(packageScroll.contentViewport.worldBound, row.worldBound, packageId);
                }
                yield return capture.Capture("content-library-two-packs", "both-rows-visible", page);

                float tallListHeight = packages.layout.height;
                viewport.style.height = 840f;
                fontScale.Set(2f);
                yield return null;
                yield return null;
                Assert.That(packages.layout.height, Is.LessThan(tallListHeight));
                Assert.That(shell.verticalScroller.highValue, Is.GreaterThan(0f),
                    "The outer page must still scroll to batch actions on a short screen at 200% text.");
                viewport.style.height = 1600f;
                fontScale.Set(1f);
                yield return null;
                yield return null;
                controller.SelectAllFilteredPackages();
                Assert.That(controller.SelectedPackageCount, Is.EqualTo(2));
                Assert.That(controller.SelectionSummary.DownloadBytes, Is.EqualTo(200));
                Assert.That(controller.SelectionSummary.InstalledBytes, Is.EqualTo(400));
                Assert.That(controller.DownloadPreflight.Status,
                    Is.EqualTo(ContentDownloadPreflightStatus.Ready));
                var session = (MobileAccessibilitySession)typeof(MobileAccessibility)
                    .GetField("session", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
                const string downloadSelected = "content/download-selected";
                while (!session.Model.Contains(downloadSelected) && Time.realtimeSinceStartup < deadline)
                {
                    session.Refresh();
                    yield return null;
                }
                Assert.That(session.TryActivate(downloadSelected), Is.True);
                var sheet = GetPrivateField<MobileConfirmationPresenter>(controller, "confirmationPresenter");
                Assert.That(sheet.IsVisible, Is.True, "The selected packs action must open the confirmation.");
                yield return null;
                yield return null;
                VisualElement details = initialRoot.Q("download-confirmation-details");
                Assert.That(details.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(DownloadConfirmationText(details, "pack"),
                    Is.EqualTo("Content packs · " + SuccessId + " / " + RetryId));
                Assert.That(DownloadConfirmationText(details, "language"),
                    Is.EqualTo("Card language · English cards, Simplified Chinese cards"));
                Assert.That(DownloadConfirmationText(details, "size"), Is.EqualTo("Download size · 200 B"));
                Assert.That(factory.DownloadCalls(SuccessId) + factory.DownloadCalls(RetryId), Is.Zero);
                Assert.That(session.TryActivate("content/confirmation/confirm"), Is.True);
                Assert.That(sheet.IsVisible, Is.False, "Accepting confirmation must dismiss the sheet.");
                deadline = Time.realtimeSinceStartup + 5f;
                while ((controller.QueueSnapshot == null || controller.QueueSnapshot.RunningCount == 0) &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(controller.QueueSnapshot?.RunningCount, Is.EqualTo(1));
                Assert.That(initialRoot.Q("content-queue-actions").ClassListContains("has-actions"), Is.True);
                Assert.That(initialRoot.Q("queue-pause-button").parent.ClassListContains("is-visible"), Is.True);
                Assert.That(initialRoot.Q("queue-resume-button").parent.ClassListContains("is-visible"), Is.False);
                Assert.That(initialRoot.Q("queue-retry-button").parent.ClassListContains("is-visible"), Is.False);
                ContentPackageQueueItemSnapshot waiting = controller.QueueSnapshot.Items.Single(
                    item => item.State == ContentPackageQueueItemState.Queued);
                VisualElement waitingRow = initialRoot.Q("package-" + waiting.PackageId);
                Assert.That(waitingRow, Is.Not.Null, "The next package must remain visible in the player queue.");
                Assert.That(waitingRow.Q<Label>(className: "content-package-row__status").text,
                    Is.EqualTo("Queued for download"));
                Assert.That(waitingRow.Q<ProgressBar>().style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(waitingRow.Q<Label>(className: "content-package-row__progress-value").text,
                    Does.StartWith("0%"));
                network.Type = ContentNetworkType.MobileData;
                Assert.That(controller.RefreshDownloadNetworkState(), Is.True,
                    "A Wi-Fi batch must pause before continuing on unconfirmed mobile data.");
                while ((controller.QueueSnapshot == null || !controller.QueueSnapshot.Paused) &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(controller.QueueSnapshot.Paused, Is.True);
                AsyncOperation reload = SceneManager.LoadSceneAsync("006_ContentScene", LoadSceneMode.Single);
                yield return reload;
                yield return null;
                controller = UnityEngine.Object.FindFirstObjectByType<ContentManagementController>();
                Assert.That(controller, Is.Not.Null);
                deadline = Time.realtimeSinceStartup + 5f;
                while (!controller.IsReady && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(controller.IsReady, Is.True, controller.InitializationError);
                Assert.That(controller.SelectedPackageCount, Is.EqualTo(2));
                Assert.That(controller.QueueSnapshot.Paused, Is.True,
                    "A restarted content scene must restore the batch paused for player review.");
                Assert.That(controller.DownloadPreflight.Status,
                    Is.EqualTo(ContentDownloadPreflightStatus.WaitingForWifi));
                policy.SetWifiOnlyForLargeDownloads(false);
                Assert.That(controller.DownloadPreflight.Status,
                    Is.EqualTo(ContentDownloadPreflightStatus.CellularConfirmationRequired));
                Assert.That(controller.ResumeInstallQueue(), Is.False,
                    "The first mobile action must arm an explicit size confirmation.");
                VisualElement mobileDownloadAction = controller.GetComponent<UIDocument>()
                    .rootVisualElement.Q<VisualElement>("download-selected-button");
                Assert.That(mobileDownloadAction, Is.Not.Null);
                Assert.That(ActionText(mobileDownloadAction), Is.EqualTo("Confirm mobile download"));
                Assert.That(controller.ResumeInstallQueue(), Is.True);
                float resumedAt = Time.realtimeSinceStartup;
                deadline = resumedAt + 30f;
                while ((controller.QueueSnapshot == null || !controller.QueueSnapshot.IsComplete) &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                yield return null;

                Assert.That(controller.QueueSnapshot, Is.Not.Null);
                Assert.That(controller.QueueSnapshot.IsComplete, Is.True,
                    $"After {Time.realtimeSinceStartup - resumedAt:F1}s: " +
                    string.Join(", ", controller.QueueSnapshot.Items.Select(item => $"{item.PackageId}={item.State}")));
                Assert.That(controller.QueueSnapshot.SucceededCount, Is.EqualTo(2));
                Assert.That(controller.QueueSnapshot.FailedCount, Is.Zero);
                Assert.That(controller.IsPackageInstalled(SuccessId), Is.True);
                Assert.That(controller.IsPackageInstalled(RetryId), Is.True);
                Assert.That(controller.SelectionSummary.DownloadBytes, Is.Zero);
                Assert.That(controller.SelectionSummary.InstalledBytes, Is.Zero);

                VisualElement root = controller.GetComponent<UIDocument>().rootVisualElement;
                Assert.That(root.Q<Label>("content-selection-summary").text, Does.Contain("2 selected"));
                Assert.That(root.Q("content-queue-actions").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                foreach (string name in new[]
                         {
                             "select-filtered-button", "clear-selection-button", "download-selected-button",
                             "queue-pause-button", "queue-resume-button", "queue-retry-button",
                             "queue-cancel-button"
                         })
                    AssertStableActionControl(root.Q<VisualElement>(name));
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (originalLanguage != null && ApplicationServices.Languages != null)
                    ApplicationServices.Languages.SelectUiLanguage(originalLanguage);
                ContentManagementController.CatalogProviderOverride = null;
                ContentManagementController.OperationFactoryOverride = null;
                ContentManagementController.LifecycleOverride = null;
                ContentManagementController.DispatcherOverride = null;
                ContentManagementController.DownloadPolicyOverride = null;
                ContentManagementController.QueueStateStoreOverride = null;
            }
        }

        [UnityTest]
        public IEnumerator ContentScene_FailedQueueRetryUsesItsOwnPackagesAfterSelectionIsCleared()
        {
            var fontScale = new TestFontScaleSource();
            using IDisposable fontScaleOverride = MobileTypography.OverrideSourceForTests(fontScale);
            var lifecycle = new Lifecycle();
            var factory = new OperationFactory(lifecycle);
            var network = new Network();
            ContentManagementController.CatalogProviderOverride = new CatalogProvider(CreateCatalog(includeCardLanguages: true));
            ContentManagementController.OperationFactoryOverride = factory;
            ContentManagementController.LifecycleOverride = lifecycle;
            ContentManagementController.DownloadPolicyOverride = Policy(network);
            ContentManagementController.QueueStateStoreOverride = new QueueStateStore();
            UiToolkitSafeAreaBinding failureInsets = null;
            VisualElement safeArea = null;
            StyleLength originalTop = default;
            StyleLength originalBottom = default;
            try
            {
                yield return SceneManager.LoadSceneAsync("006_ContentScene", LoadSceneMode.Single);
                ContentManagementController controller =
                    UnityEngine.Object.FindFirstObjectByType<ContentManagementController>();
                yield return WaitFor(() => controller.IsReady, "catalog loaded");
                controller.SelectAllFilteredPackages();
                Assert.That(controller.StartSelectedPackages(), Is.True);
                yield return WaitFor(() => controller.QueueSnapshot?.IsComplete == true, "first batch completed", 30f);
                Assert.That(controller.QueueSnapshot.SucceededCount, Is.EqualTo(1));
                Assert.That(controller.QueueSnapshot.FailedCount, Is.EqualTo(1));
                Assert.That(controller.IsPackageInstalled(SuccessId), Is.True);
                Assert.That(controller.IsPackageInstalled(RetryId), Is.False);
                VisualElement root = controller.GetComponent<UIDocument>().rootVisualElement;
                VisualElement retry = root.Q("queue-retry-button");
                Assert.That(retry.parent.ClassListContains("is-visible"), Is.True);

                controller.ClearPackageSelection();
                Assert.That(controller.SelectedPackageCount, Is.Zero);
                Assert.That(retry.parent.ClassListContains("is-visible"), Is.True,
                    "Clearing the selection must not hide the failed batch's Retry action.");
                Toggle installedSelection = root.Q("package-" + SuccessId)
                    .Q<Toggle>(className: "content-package-row__selection");
                installedSelection.value = true;
                Assert.That(controller.SelectionSummary.DownloadBytes, Is.Zero);
                Assert.That(retry.parent.ClassListContains("is-visible"), Is.True,
                    "Selecting an installed package must not hide the failed batch's Retry action.");
                controller.ClearPackageSelection();
                network.Type = ContentNetworkType.Offline;
                controller.RefreshDownloadNetworkState();
                Assert.That(controller.RetryFailedQueueItems(), Is.False);
                Assert.That(factory.DownloadCalls(RetryId), Is.EqualTo(1));
                UIDocument document = controller.GetComponent<UIDocument>();
                VisualElement page = root.Q("content-management");
                var viewport = new VisualElement();
                viewport.style.width = 720f;
                viewport.style.height = 1600f;
                root.Clear();
                root.Add(viewport);
                viewport.Add(page);
                using CoreNeutralSceneCapture capture = CoreNeutralSceneCapture.BeginForFixedViewport(document, viewport,
                    "Retained download failure artwork and actions on long and short viewports.");
                Assert.That(controller.ShowDownloadFailure(RetryId), Is.True,
                    "Failure details must remain reachable while downloads are offline.");
                VisualElement failure = root.Q("content-download-failure");
                Assert.That(failure.style.display.value, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(failure.Q<Label>("content-failure-package").text, Is.EqualTo(RetryId));
                Label reason = failure.Q<Label>("content-failure-reason");
                Assert.That(reason.text, Does.Not.Contain("fixture transfer failed"));
                Label retained = failure.Q<Label>("content-failure-retained");
                Label conditions = failure.Q<Label>("content-failure-conditions");
                Assert.That(conditions.text, Is.Not.Empty);
                VisualElement retryDownload = failure.Q("content-failure-retry");
                VisualElement tryLater = failure.Q("content-failure-later");
                Assert.That(retryDownload.ClassListContains("is-disabled"), Is.True);
                safeArea = failure.Q("sheet-safe-area");
                failureInsets = UiToolkitSafeArea.Attach(safeArea);
                failureInsets.Suspend();
                originalTop = safeArea.style.paddingTop;
                originalBottom = safeArea.style.paddingBottom;
                safeArea.style.paddingTop = 48f;
                safeArea.style.paddingBottom = 72f;
                ScrollView failureScroll = failure.Q<ScrollView>("sheet-scroll");
                VisualElement artwork = failure.Q("content-failure-artwork");
                VisualElement cover = artwork.Q("package-cover");
                yield return WaitFor(() => cover.layout.height > 0f, "failure artwork laid out");
                Assert.That(failure.ClassListContains("is-short-viewport"), Is.False);
                float normalCoverHeight = cover.layout.height;
                Assert.That(normalCoverHeight, Is.GreaterThanOrEqualTo(300f), "The package artwork is the tall-screen focal point.");
                Assert.That(cover.resolvedStyle.backgroundImage.texture, Is.Not.Null,
                    "The original package fallback remains usable when no installed artwork is available.");
                Assert.That(artwork.worldBound.yMax, Is.LessThan(retained.worldBound.yMin),
                    "Retained progress follows the package artwork.");
                float baseSize = conditions.resolvedStyle.fontSize;
                Assert.That(baseSize, Is.GreaterThan(0f));
                var offlineRetryBackground = new Color32(229, 238, 242, 255);
                var offlineRetryText = new Color32(83, 108, 124, 255);
                Assert.That((Color32)retryDownload.resolvedStyle.backgroundColor, Is.EqualTo(offlineRetryBackground),
                    "An offline retry must not keep the enabled turquoise fill.");
                Assert.That((Color32)retryDownload.Q<Label>("action-label").resolvedStyle.color, Is.EqualTo(offlineRetryText));
                yield return capture.Capture("download-failure-artwork", "720x1600-offline", failure);
                viewport.style.height = 840f;
                fontScale.Set(2f);
                yield return WaitFor(() => failure.ClassListContains("is-short-viewport") &&
                    cover.layout.height < normalCoverHeight * 0.6f &&
                    conditions.resolvedStyle.fontSize > baseSize * 1.8f, "short failure artwork and 200% text laid out");
                foreach (VisualElement detail in new VisualElement[] { cover, retained, reason, conditions, retryDownload, tryLater })
                {
                    failureScroll.ScrollTo(detail);
                    yield return null;
                    AssertContained(failureScroll.contentViewport.worldBound, detail.worldBound, detail.name);
                }
                Assert.That(retryDownload.layout.height, Is.GreaterThanOrEqualTo(48f));
                Assert.That(tryLater.layout.height, Is.GreaterThanOrEqualTo(48f));
                Assert.That((Color32)retryDownload.resolvedStyle.backgroundColor, Is.EqualTo(offlineRetryBackground));
                Assert.That((Color32)retryDownload.Q<Label>("action-label").resolvedStyle.color, Is.EqualTo(offlineRetryText));
                Assert.That(factory.DownloadCalls(RetryId), Is.EqualTo(1));
                viewport.style.height = 1600f;
                fontScale.Set(1f);
                Assert.That(controller.TryHandleBack(), Is.True);
                Assert.That(failure.style.display.value, Is.EqualTo(DisplayStyle.None));
                Assert.That(controller.QueueSnapshot.FailedCount, Is.EqualTo(1));
                network.Type = ContentNetworkType.MobileData;
                controller.RefreshDownloadNetworkState();
                Assert.That(controller.RetryFailedQueueItems(), Is.False);
                var confirmation = GetPrivateField<MobileConfirmationPresenter>(controller, "confirmationPresenter");
                Assert.That(confirmation.IsVisible, Is.True);
                VisualElement details = root.Q("download-confirmation-details");
                Assert.That(DownloadConfirmationText(details, "pack"), Does.EndWith(RetryId).And.Not.Contain(SuccessId));
                Assert.That(factory.DownloadCalls(RetryId), Is.EqualTo(1));
                Assert.That(confirmation.TryCancel(), Is.True);
                yield return new WaitForSecondsRealtime(0.35f);
                network.Type = ContentNetworkType.WifiOrEthernet;
                controller.RefreshDownloadNetworkState();
                Assert.That(retry.parent.ClassListContains("is-visible"), Is.True);
                Assert.That(controller.RetryFailedQueueItems(), Is.True);
                yield return WaitFor(() => controller.QueueSnapshot?.SucceededCount == 2, "failed package retried", 30f);
                Assert.That(controller.IsPackageInstalled(RetryId), Is.True);
                Assert.That(controller.SelectedPackageCount, Is.Zero);
                Assert.That(factory.DownloadCalls(SuccessId), Is.EqualTo(1));
                Assert.That(factory.DownloadCalls(RetryId), Is.EqualTo(2));
            }
            finally
            {
                if (failureInsets != null)
                {
                    safeArea.style.paddingTop = originalTop;
                    safeArea.style.paddingBottom = originalBottom;
                    failureInsets.Resume();
                }
                ContentManagementController.CatalogProviderOverride = null;
                ContentManagementController.OperationFactoryOverride = null;
                ContentManagementController.LifecycleOverride = null;
                ContentManagementController.DownloadPolicyOverride = null;
                ContentManagementController.QueueStateStoreOverride = null;
            }
        }

        [UnityTest]
        public IEnumerator ContentScene_NetworkChangesDuringPlanningPauseBeforeTransferAndPreserveQueue()
        {
            var lifecycle = new Lifecycle();
            var factory = new OperationFactory(lifecycle);
            var network = new Network();
            ContentManagementController.CatalogProviderOverride = new CatalogProvider(CreateCatalog());
            ContentManagementController.OperationFactoryOverride = factory;
            ContentManagementController.LifecycleOverride = lifecycle;
            ContentManagementController.DownloadPolicyOverride = Policy(network);
            ContentManagementController.QueueStateStoreOverride = new QueueStateStore();
            try
            {
                yield return SceneManager.LoadSceneAsync("006_ContentScene", LoadSceneMode.Single);
                var controller = UnityEngine.Object.FindFirstObjectByType<ContentManagementController>();
                yield return WaitFor(() => controller.IsReady, "catalog loaded");

                Assert.That(controller.StartOrRetryPackage(SuccessId), Is.True);
                network.Type = ContentNetworkType.Offline;
                Assert.That(controller.RefreshDownloadNetworkState(), Is.True);
                yield return WaitFor(() => controller.GetPackageState(SuccessId) ==
                    ContentPackageOperationState.Paused, "single paused before sending");
                Assert.That(factory.DownloadCalls(SuccessId), Is.Zero);

                network.Type = ContentNetworkType.WifiOrEthernet;
                controller.RefreshDownloadNetworkState();
                controller.SelectAllFilteredPackages();
                Assert.That(controller.StartSelectedPackages(), Is.True);
                yield return WaitFor(() => controller.QueueSnapshot?.IsComplete == true, "batch finished", 30f);
                Assert.That(controller.QueueSnapshot.FailedCount, Is.EqualTo(1));
                controller.ClearPackageSelection();
                Assert.That(controller.RetryFailedQueueItems(), Is.True);
                network.Type = ContentNetworkType.MobileData;
                // Do not call RefreshDownloadNetworkState. The transfer must check for itself.
                yield return WaitFor(() => controller.QueueSnapshot?.Paused == true &&
                    controller.QueueSnapshot.RunningCount == 0, "retry paused before sending");
                Assert.That(factory.DownloadCalls(RetryId), Is.EqualTo(1));

                network.Type = ContentNetworkType.WifiOrEthernet;
                controller.RefreshDownloadNetworkState();
                yield return null;
                Assert.That(factory.DownloadCalls(RetryId), Is.EqualTo(1));
                Assert.That(controller.ResumeInstallQueue(), Is.True);
                yield return WaitFor(() => controller.QueueSnapshot?.SucceededCount == 2, "retry resumed", 30f);
                Assert.That(controller.SelectedPackageCount, Is.Zero);
                Assert.That(factory.DownloadCalls(SuccessId), Is.EqualTo(1));
                Assert.That(factory.DownloadCalls(RetryId), Is.EqualTo(2));
            }
            finally
            {
                ContentManagementController.CatalogProviderOverride = null;
                ContentManagementController.OperationFactoryOverride = null;
                ContentManagementController.LifecycleOverride = null;
                ContentManagementController.DownloadPolicyOverride = null;
                ContentManagementController.QueueStateStoreOverride = null;
            }
        }

        [UnityTest]
        public IEnumerator ContentScene_VirtualizesTwoThousandPackagesAndCreatesOnlyVisibleOperations()
        {
            const int packageCount = 2000;
            var lifecycle = new Lifecycle();
            var factory = new OperationFactory(lifecycle);
            ContentManagementController.CatalogProviderOverride = new CatalogProvider(CreateLargeCatalog(packageCount));
            ContentManagementController.OperationFactoryOverride = factory;
            ContentManagementController.LifecycleOverride = lifecycle;
            ContentManagementController.DownloadPolicyOverride = Policy();
            ContentManagementController.QueueStateStoreOverride = new QueueStateStore();
            try
            {
                AsyncOperation load = SceneManager.LoadSceneAsync("006_ContentScene", LoadSceneMode.Single);
                yield return load;
                yield return null;

                ContentManagementController controller = UnityEngine.Object.FindFirstObjectByType<ContentManagementController>();
                Assert.That(controller, Is.Not.Null);
                float deadline = Time.realtimeSinceStartup + 5f;
                while (!controller.IsReady && Time.realtimeSinceStartup < deadline)
                    yield return null;
                yield return null;

                Assert.That(controller.IsReady, Is.True, controller.InitializationError);
                Assert.That(controller.PackageCount, Is.EqualTo(packageCount));
                Assert.That(controller.FilteredPackageCount, Is.EqualTo(packageCount));
                Assert.That(controller.VisibleRowCount, Is.InRange(1, 24));
                Assert.That(factory.CreateCalls, Is.InRange(1, 24));
                controller.SelectAllFilteredPackages();
                Assert.That(controller.SelectedPackageCount, Is.EqualTo(packageCount));
                Assert.That(controller.SelectionSummary.SelectedCount, Is.EqualTo(packageCount));
                Assert.That(controller.SelectionSummary.DependencyCount, Is.Zero);
                Assert.That(controller.SelectionSummary.DownloadBytes, Is.EqualTo(packageCount * 100L));
                Assert.That(controller.SelectionSummary.InstalledBytes, Is.EqualTo(packageCount * 200L));
                Assert.That(factory.CreateCalls, Is.InRange(1, 24),
                    "Selecting 2,000 packages must not create offscreen install coordinators.");
                UIDocument document = controller.GetComponent<UIDocument>();
                Assert.That(document.rootVisualElement.Q<ListView>("package-list"), Is.Not.Null);
                Assert.That(document.rootVisualElement.Query<VisualElement>(className: "content-package-row").ToList(),
                    Has.Count.InRange(1, 24));
                controller.ClearPackageSelection();
                Assert.That(controller.SelectedPackageCount, Is.Zero);
                Assert.That(controller.SelectionSummary, Is.Null);
                TextField search = document.rootVisualElement.Q<TextField>("content-search");
                search.value = "large-1999";
                yield return null;
                Assert.That(controller.FilteredPackageCount, Is.EqualTo(1));
                Assert.That(document.rootVisualElement.Query<VisualElement>(className: "content-package-row").ToList(),
                    Has.Count.EqualTo(1));
            }
            finally
            {
                ContentManagementController.CatalogProviderOverride = null;
                ContentManagementController.OperationFactoryOverride = null;
                ContentManagementController.LifecycleOverride = null;
                ContentManagementController.DispatcherOverride = null;
                ContentManagementController.DownloadPolicyOverride = null;
                ContentManagementController.QueueStateStoreOverride = null;
            }
        }

        [UnityTest]
        public IEnumerator ContentScene_RecycledRowIgnoresOtherPackageRemovalSuccess() =>
            RecycleDuringRemoval(true);

        [UnityTest]
        public IEnumerator ContentScene_RecycledRowIgnoresOtherPackageRemovalFailure() =>
            RecycleDuringRemoval(false);

        private static IEnumerator RecycleDuringRemoval(bool succeed)
        {
            const string removingId = "en.large-000";
            var catalog = CreateLargeCatalog(100);
            ContentPackageDescriptor package = catalog.Find(removingId).Package;
            var gate = new TaskCompletionSource<bool>();
            var lifecycle = new Lifecycle { RemovalGate = gate };
            lifecycle.Install(new InstalledContentPackage(package.PackageId, package.InstallRelativePath,
                package.Revision, package.Version, package.InstalledBytes, package.Sha256));
            ConfigureContentFixture(new CatalogProvider(catalog), lifecycle);
            try
            {
                yield return SceneManager.LoadSceneAsync("006_ContentScene", LoadSceneMode.Single);
                var page = UnityEngine.Object.FindFirstObjectByType<ContentManagementController>();
                yield return WaitFor(() => page.IsReady && page.VisibleRowCount > 0, "initial package rows");
                VisualElement root = page.GetComponent<UIDocument>().rootVisualElement;
                var list = root.Q<ListView>("package-list");
                VisualElement row = root.Q("package-" + removingId);
                Assert.That(row, Is.Not.Null);
                Assert.That(page.RequestRemovePackage(removingId), Is.True);
                yield return null;
                VisualElement confirm = root.Q("confirmation-danger-confirm");
                SendPointerDown(confirm);
                SendPointerUp(confirm);
                yield return WaitFor(() => lifecycle.RemoveCalls == 1, "first removal request");
                list.ScrollToItem(85);
                yield return WaitFor(() => row.panel != null && row.name.StartsWith("package-en.large-") &&
                    row.name != "package-" + removingId, "reuse of the original visual row");
                string replacementName = row.name;
                var status = row.Q<Label>(className: "content-package-row__status");
                string priorStatus = status.text;
                bool navigated = false;
                typeof(ContentManagementController).GetField("sceneLoaderOverrideForTests",
                    BindingFlags.NonPublic | BindingFlags.Instance).SetValue(page, (Action<string>)(_ => navigated = true));
                page.TryHandleBack();
                yield return null;
                gate.SetResult(succeed);
                yield return null;
                yield return null;
                Assert.That(row.name, Is.EqualTo(replacementName));
                Assert.That(status.text, Is.EqualTo(priorStatus), "An unrelated row received the removal result.");
                Assert.That(page.IsPackageInstalled(removingId), Is.EqualTo(!succeed));
                Assert.That(lifecycle.RemoveCalls, Is.EqualTo(1));
                Assert.That(navigated, Is.False, "Navigation must remain blocked by the offscreen removal.");
            }
            finally
            {
                gate.TrySetResult(false);
                ClearContentFixture();
            }
        }

        private sealed class DeferredDispatcher : IUiThreadDispatcher
        {
            private readonly IUiThreadDispatcher inner =
                new SynchronizationContextUiThreadDispatcher(SynchronizationContext.Current);
            private readonly List<Action> held = new List<Action>();
            public bool Holding { get; set; }
            public int HeldCount => held.Count;
            public bool IsDispatchThread => inner.IsDispatchThread;
            public void Post(Action action)
            {
                if (Holding) held.Add(action);
                else inner.Post(action);
            }
            public void DeliverHeld()
            {
                foreach (Action action in held) inner.Post(action);
                held.Clear();
            }
        }

        [UnityTest]
        public IEnumerator ContentScene_QueuedNotificationFromOldCatalogCannotChangeNewQueue()
        {
            var provider = new CatalogProvider(CreateCatalog());
            var dispatcher = new DeferredDispatcher();
            ConfigureContentFixture(provider, new Lifecycle());
            ContentManagementController.DispatcherOverride = dispatcher;
            try
            {
                yield return SceneManager.LoadSceneAsync("006_ContentScene", LoadSceneMode.Single);
                var page = UnityEngine.Object.FindFirstObjectByType<ContentManagementController>();
                yield return WaitFor(() => page.IsReady, "first catalog");
                var queue = GetPrivateField<ContentPackageInstallQueue>(page, "installQueue");
                dispatcher.Holding = true;
                queue.EnqueueSelection(new[] { SuccessId });
                dispatcher.Holding = false;
                Assert.That(dispatcher.HeldCount, Is.Positive);
                provider.Catalog = CreateLargeCatalog(3);
                Assert.That(page.RetryCatalog(), Is.True);
                yield return WaitFor(() => page.IsReady && page.PackageCount == 3, "replacement catalog");
                Assert.That(page.QueueSnapshot.Items, Is.Empty);
                dispatcher.DeliverHeld();
                Assert.That(page.QueueSnapshot.Items, Is.Empty, "A delayed old-package notification reached the new queue.");
            }
            finally
            {
                ClearContentFixture();
            }
        }

        private static IEnumerator WaitFor(Func<bool> ready, string operation, float timeoutSeconds = 8f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!ready() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(ready(), Is.True, operation);
        }

        [UnityTest]
        public IEnumerator ContentScene_LocalizesQueueWarningAndKeepsCatalogErrorThroughLanguageChange()
        {
            yield return SceneManager.LoadSceneAsync("005_SettingScene", LoadSceneMode.Single);
            yield return LocalizationSettings.InitializationOperation;
            LanguageSelectionService languages = ApplicationServices.Languages;
            string originalLanguage = languages.UiLanguageId;
            var provider = new CatalogProvider(CreateCatalog());
            ConfigureContentFixture(provider, new Lifecycle());
            ContentManagementController.QueueStateStoreOverride = new UnreadableQueueStateStore();
            try
            {
                languages.SelectUiLanguage("en");
                yield return SceneManager.LoadSceneAsync("006_ContentScene", LoadSceneMode.Single);
                var controller = UnityEngine.Object.FindFirstObjectByType<ContentManagementController>();
                yield return WaitFor(() => controller.IsReady, "catalog loaded into the mobile content shell");
                var root = controller.GetComponent<UIDocument>().rootVisualElement;
                var selection = root.Q<Label>("content-selection-summary");
                var title = root.Q<Label>("content-title");
                var status = root.Q<Label>("catalog-status");
                var empty = root.Q<Label>("content-empty");
                var errorPanel = root.Q("content-error-panel");
                var errorBody = errorPanel.Q<Label>("content-error-body");
                const string englishQueue = "The saved download queue may have changed.";
                const string chineseQueue = "已保存的下载队列可能有变动。";
                yield return WaitFor(() => selection.text.Contains(englishQueue),
                    "English saved download warning");
                Assert.That(selection.text, Does.Not.Contain("fixture-queue-detail"));

                languages.SelectUiLanguage("zh");
                yield return WaitFor(() => title.text == "内容库", "Chinese content title");
                Assert.That(selection.text, Does.Contain(chineseQueue));
                Assert.That(selection.text, Does.Not.Contain("could not be restored"));

                provider.Failure = "fixture-catalog-detail";
                Assert.That(controller.RetryCatalog(), Is.True);
                yield return WaitFor(() => controller.InitializationError == provider.Failure &&
                    status.text == "暂时无法继续",
                    "catalog failure");
                yield return null;
                Assert.That(errorPanel.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(errorPanel.Q("content-error-retry").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(errorBody.text, Is.Not.Empty);
                Assert.That(empty.text, Is.EqualTo(errorBody.text));

                languages.SelectUiLanguage("ja");
                yield return WaitFor(() => title.text == "コンテンツライブラリ" &&
                    status.text == "続行できませんでした" &&
                    empty.text == "再試行するか、メインメニューに戻ってください。",
                    "Japanese catalog failure after switching language");
                Assert.That(empty.text, Is.EqualTo(errorBody.text));
                Assert.That(empty.text, Does.Not.Contain(provider.Failure));
                Assert.That(errorPanel.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));

                provider.Failure = null;
                Assert.That(controller.RetryCatalog(), Is.True);
                yield return WaitFor(() => controller.IsReady &&
                    errorPanel.resolvedStyle.display == DisplayStyle.None, "successful catalog retry hides the error");
            }
            finally
            {
                languages.SelectUiLanguage(originalLanguage);
                ClearContentFixture();
            }
        }

        private static void ConfigureContentFixture(CatalogProvider catalog, Lifecycle lifecycle)
        {
            ContentManagementController.CatalogProviderOverride = catalog;
            ContentManagementController.LifecycleOverride = lifecycle;
            ContentManagementController.OperationFactoryOverride = new OperationFactory(lifecycle);
            ContentManagementController.DownloadPolicyOverride = Policy();
            ContentManagementController.QueueStateStoreOverride = new QueueStateStore();
        }

        private static void ClearContentFixture()
        {
            ContentManagementController.CatalogProviderOverride = null;
            ContentManagementController.LifecycleOverride = null;
            ContentManagementController.OperationFactoryOverride = null;
            ContentManagementController.DownloadPolicyOverride = null;
            ContentManagementController.QueueStateStoreOverride = null;
            ContentManagementController.DispatcherOverride = null;
        }

        private static void AssertPersistentActionBar(
            VisualElement actions,
            VisualElement download,
            VisualElement pause,
            VisualElement remove,
            VisualElement cancel,
            bool assertEnglishLabels = true,
            Rect[] expectedGeometry = null)
        {
            Assert.That(actions.childCount, Is.EqualTo(4),
                "The Android action bar must keep exactly four permanent render nodes.");
            VisualElement[] controls = { download, pause, remove, cancel };
            foreach (VisualElement control in controls)
            {
                AssertStableActionControl(control);
            }
            if (assertEnglishLabels)
            {
                Assert.That(ActionText(download), Is.EqualTo("Download"));
                Assert.That(ActionText(pause), Is.EqualTo("Pause"));
                Assert.That(ActionText(remove), Is.EqualTo("Remove"));
                Assert.That(ActionText(cancel), Is.EqualTo("Cancel"));
            }
            bool compact = HasAncestorClass(actions, "mobile-layout--compact");
            AssertStableActionGeometry(actions, cancel, compact);
            AssertStableActionGeometry(actions, remove, compact);
            AssertStableActionGeometry(actions, pause, compact);
            AssertStableActionGeometry(actions, download, compact);
            if (compact)
            {
                AssertControlsDoNotOverlap(controls);
            }
            else
            {
                Assert.That(cancel.worldBound.xMax, Is.LessThanOrEqualTo(remove.worldBound.xMin + 2f));
                Assert.That(remove.worldBound.xMax, Is.LessThanOrEqualTo(pause.worldBound.xMin + 2f));
                Assert.That(pause.worldBound.xMax, Is.LessThanOrEqualTo(download.worldBound.xMin + 2f));
            }

            if (expectedGeometry != null)
            {
                Rect[] actual = CaptureActionGeometry(actions, download, pause, remove, cancel);
                Assert.That(actual.Length, Is.EqualTo(expectedGeometry.Length));
                for (int index = 0; index < actual.Length; index++)
                {
                    Assert.That(actual[index].x, Is.EqualTo(expectedGeometry[index].x).Within(2f), controls[index].name);
                    Assert.That(actual[index].y, Is.EqualTo(expectedGeometry[index].y).Within(2f), controls[index].name);
                    Assert.That(actual[index].width, Is.EqualTo(expectedGeometry[index].width).Within(2f), controls[index].name);
                    Assert.That(actual[index].height, Is.EqualTo(expectedGeometry[index].height).Within(2f), controls[index].name);
                }
            }
        }

        private static void AssertLanguageChoicesFit(DropdownField field, VisualElement input)
        {
            var value = input.Q<TextElement>(className: "unity-base-popup-field__text");
            Assert.That(value, Is.Not.Null);
            foreach (string choice in field.choices)
            {
                float width = value.MeasureTextSize(choice, 0f, VisualElement.MeasureMode.Undefined,
                    0f, VisualElement.MeasureMode.Undefined).x;
                Assert.That(width, Is.LessThanOrEqualTo(value.contentRect.width + 1f), choice);
                Assert.That(width + 28f, Is.LessThanOrEqualTo(input.contentRect.width), choice);
            }
        }

        private static void AssertStableActionControl(VisualElement control)
        {
            Assert.That(control, Is.Not.Null);
            Assert.That(control, Is.Not.TypeOf<Button>(),
                control?.name + " must be a plain VisualElement, not a native Button.");
            Assert.That(control.enabledSelf, Is.True,
                control.name + " must never enter the Android disabled-state render path.");
            Assert.That(control.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex), control.name);
            Assert.That(control.resolvedStyle.visibility, Is.EqualTo(Visibility.Visible), control.name);
            Assert.That(control.resolvedStyle.opacity, Is.EqualTo(1f).Within(0.01f), control.name);
            Assert.That(control.pickingMode, Is.EqualTo(PickingMode.Position), control.name);
            Label label = control.Q<Label>();
            Assert.That(label, Is.Not.Null, control.name);
            Assert.That(label.pickingMode, Is.EqualTo(PickingMode.Ignore), control.name);
        }

        private static string ActionText(VisualElement control)
        {
            return ActionLabel(control)?.text;
        }

        private static Label ActionLabel(VisualElement control)
        {
            return control?.Q<Label>();
        }

        private static void SendPointerDown(VisualElement control)
        {
            using (PointerDownEvent evt = PointerDownEvent.GetPooled(new Event
                   {
                       type = EventType.MouseDown,
                       button = 0,
                       mousePosition = control.worldBound.center
                   }))
            {
                control.SendEvent(evt);
            }
        }

        private static void SendPointerUp(VisualElement control)
        {
            using (PointerUpEvent evt = PointerUpEvent.GetPooled(new Event
                   {
                       type = EventType.MouseUp,
                       button = 0,
                       mousePosition = control.worldBound.center
                   }))
            {
                control.SendEvent(evt);
            }
        }

        private static void AssertNoInlineVisibilityTransform(VisualElement shell)
        {
            Assert.That(
                shell.style.opacity.keyword,
                Is.EqualTo(StyleKeyword.Null).Or.EqualTo(StyleKeyword.Undefined),
                "Page entrance feedback must not write opacity on the Android shell.");
            Assert.That(
                shell.style.scale.keyword,
                Is.EqualTo(StyleKeyword.Null).Or.EqualTo(StyleKeyword.Undefined),
                "Page entrance feedback must not write a render transform on the Android shell.");
        }

        private static Rect[] CaptureActionGeometry(
            VisualElement actions,
            VisualElement download,
            VisualElement pause,
            VisualElement remove,
            VisualElement cancel)
        {
            VisualElement[] controls = { download, pause, remove, cancel };
            return controls.Select(control => new Rect(
                control.worldBound.xMin - actions.worldBound.xMin,
                control.worldBound.yMin - actions.worldBound.yMin,
                control.worldBound.width,
                control.worldBound.height)).ToArray();
        }

        private static void AssertStableActionGeometry(
            VisualElement actions,
            VisualElement control,
            bool compact)
        {
            Assert.That(control.resolvedStyle.position,
                Is.EqualTo(compact ? Position.Relative : Position.Absolute));
            if (!compact)
                Assert.That(control.resolvedStyle.top, Is.EqualTo(0f).Within(2f));
            Assert.That(control.worldBound.width, Is.GreaterThanOrEqualTo(80f));
            Assert.That(control.worldBound.height, Is.GreaterThanOrEqualTo(48f));
            Assert.That(control.worldBound.xMin, Is.GreaterThanOrEqualTo(actions.worldBound.xMin - 2f));
            Assert.That(
                control.worldBound.xMax,
                Is.LessThanOrEqualTo(actions.worldBound.xMax + 2f),
                $"{control.name}: actions={actions.worldBound} layout={control.layout} " +
                $"world={control.worldBound} local={control.localBound} resolvedWidth={control.resolvedStyle.width} " +
                $"padding={control.resolvedStyle.paddingLeft}/{control.resolvedStyle.paddingRight}");
            if (compact)
                Assert.That(control.worldBound.yMin, Is.GreaterThanOrEqualTo(actions.worldBound.yMin - 2f));
            else
                Assert.That(control.worldBound.yMin, Is.EqualTo(actions.worldBound.yMin).Within(2f));
            Assert.That(control.worldBound.yMax, Is.LessThanOrEqualTo(actions.worldBound.yMax + 2f));
        }

        private static bool HasAncestorClass(VisualElement element, string className)
        {
            for (VisualElement current = element; current != null; current = current.parent)
            {
                if (current.ClassListContains(className))
                    return true;
            }
            return false;
        }

        private static void AssertControlsDoNotOverlap(IReadOnlyList<VisualElement> controls)
        {
            for (int left = 0; left < controls.Count; left++)
            {
                for (int right = left + 1; right < controls.Count; right++)
                {
                    Rect overlap = Intersect(controls[left].worldBound, controls[right].worldBound);
                    Assert.That(overlap.width * overlap.height, Is.LessThanOrEqualTo(2f),
                        $"{controls[left].name} overlaps {controls[right].name} in compact layout.");
                }
            }
        }

        private static Rect Intersect(Rect left, Rect right)
        {
            float xMin = Mathf.Max(left.xMin, right.xMin);
            float yMin = Mathf.Max(left.yMin, right.yMin);
            float xMax = Mathf.Min(left.xMax, right.xMax);
            float yMax = Mathf.Min(left.yMax, right.yMax);
            return Rect.MinMaxRect(xMin, yMin, Mathf.Max(xMin, xMax), Mathf.Max(yMin, yMax));
        }

        private static ContentPackageCatalog CreateCatalog(bool includeCardLanguages = false, string successDisplayName = null,
            bool singlePackage = false)
        {
            ContentPackageDescriptor first = Package(SuccessId, "en/success", HashA);
            ContentPackageDescriptor second = Package(RetryId, "zh/retry", HashB);
            ContentPackageMetadata firstMetadata = includeCardLanguages || successDisplayName != null
                ? new ContentPackageMetadata(includeCardLanguages ? "cards" : "legacy",
                    new Dictionary<string, string> { ["en"] = successDisplayName ?? SuccessId },
                    contentLanguageId: includeCardLanguages ? "en" : null)
                : null;
            var firstEntry = new ContentPackageCatalogEntry(first, new Uri("https://fixture.example/" + HashA + ".zip"),
                firstMetadata);
            return new ContentPackageCatalog(
                ContentPackageCatalog.SupportedSchemaVersion,
                1,
                singlePackage ? new[] { firstEntry } : new[]
                {
                    firstEntry,
                    new ContentPackageCatalogEntry(second, new Uri("https://fixture.example/" + HashB + ".zip"),
                        includeCardLanguages ? new ContentPackageMetadata("cards",
                            new Dictionary<string, string> { ["en"] = RetryId }, contentLanguageId: "zh-cn",
                            dependencies: new[] { SuccessId }) : null)
                });
        }

        private static string DownloadConfirmationText(VisualElement details, string field)
        {
            VisualElement row = details.Q("download-confirmation-" + field);
            return row.Q<Label>("caption").text + " · " + row.Q<Label>("value").text;
        }

        private static ContentDownloadPolicyService Policy(
            Network network = null,
            bool wifiOnly = true,
            long threshold = ContentDownloadPolicyService.DefaultLargeDownloadThresholdBytes) =>
            new ContentDownloadPolicyService(
                new Storage(),
                network ?? new Network(),
                new DownloadPreferenceStore(wifiOnly),
                threshold,
                0);

        private static ContentPackageCatalog CreateLargeCatalog(int count)
        {
            var entries = new List<ContentPackageCatalogEntry>(count);
            for (int index = 0; index < count; index++)
            {
                string id = $"en.large-{index:D3}";
                string hash = index.ToString("x64");
                ContentPackageDescriptor descriptor = Package(id, $"en/large-{index:D3}", hash);
                entries.Add(new ContentPackageCatalogEntry(
                    descriptor,
                    new Uri("https://fixture.example/" + hash + ".zip")));
            }
            return new ContentPackageCatalog(ContentPackageCatalog.SupportedSchemaVersion, 1, entries);
        }

        private static ContentPackageDescriptor Package(string id, string path, string hash)
        {
            return new ContentPackageDescriptor(id, path, 1, "1.0.0", 100, 200, hash);
        }
    }
}
