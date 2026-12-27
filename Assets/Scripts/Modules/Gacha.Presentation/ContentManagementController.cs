using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Gacha.Application;
using Gacha.Domain;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Gacha.Presentation
{
    public sealed class ContentManagementController : MonoBehaviour
    {
        private const string StringTable = "Card_UI";

        private static readonly string[] DownloadConfirmationFields =
        {
            "pack", "language", "dependencies", "size", "installed", "available", "required", "network"
        };

        private static readonly IReadOnlyDictionary<string, string> EnglishFallbacks =
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["content.title"] = "Content Library",
                ["content.subtitle"] = "Install, update, repair, or remove content packs without losing collection progress",
                ["content.action.back"] = "Main menu",
                ["content.action.refresh"] = "Refresh catalog",
                ["content.action.install"] = "Install",
                ["content.action.update"] = "Update",
                ["content.action.repair"] = "Repair",
                ["content.action.resume"] = "Resume",
                ["content.action.retry"] = "Retry",
                ["content.action.pause"] = "Pause",
                ["content.action.cancel"] = "Cancel",
                ["content.action.download"] = "Download",
                ["content.action.remove"] = "Remove",
                ["content.action.confirm_remove"] = "Confirm remove",
                ["content.filter.search"] = "Search name or set number",
                ["content.filter.show"] = "Filters",
                ["content.filter.hide"] = "Hide filters",
                ["content.filter.language"] = "Card language",
                ["content.filter.generation"] = "Generation",
                ["content.filter.install"] = "Status",
                ["content.filter.all"] = "All",
                ["content.filter.language.en"] = "English cards",
                ["content.filter.language.ja"] = "Japanese cards",
                ["content.filter.language.zh-cn"] = "Simplified Chinese cards",
                ["content.filter.installed"] = "Installed",
                ["content.filter.not_installed"] = "Not installed",
                ["content.filter.update"] = "Update available",
                ["content.action.select_filtered"] = "Select shown",
                ["content.action.clear_selection"] = "Clear selection",
                ["content.action.download_selected"] = "Download selected",
                ["content.selection.none"] = "Select packs to calculate download and storage size.",
                ["content.selection.summary"] = "{0} selected + {1} dependencies · {2} download · {3} installed",
                ["content.queue.summary"] = "{0} queued · {1} running · {2} complete · {3} failed",
                ["content.queue.restore_warning"] = "The saved download queue may have changed. Review your selected packs.",
                ["content.policy.wifi_only"] = "Wi-Fi only for downloads of 100 MB or more",
                ["content.action.confirm_cellular"] = "Confirm mobile download",
                ["content.preflight.ready"] = "{0} free · {1} required · {2}",
                ["content.preflight.current"] = "Selected content is already installed.",
                ["content.preflight.offline"] = "Offline · connect to continue.",
                ["content.preflight.waiting_wifi"] = "{0} download is waiting for Wi-Fi.",
                ["content.preflight.cellular_confirmation"] = "Mobile data · confirm the {0} download.",
                ["content.preflight.insufficient_space"] = "Not enough storage · {0} free · {1} required.",
                ["content.preflight.storage_unavailable"] = "Available storage could not be read.",
                ["content.preflight.network_unavailable"] = "Network type could not be confirmed.",
                ["content.network.wifi"] = "Wi-Fi",
                ["content.network.mobile"] = "Mobile data",
                ["content.network.offline"] = "Offline",
                ["content.network.unknown"] = "Unknown network",
                ["content.catalog.loading"] = "Checking available content...",
                ["content.catalog.loaded"] = "{0} content packs available.",
                ["content.catalog.loaded_one"] = "{0} content pack available.",
                ["content.catalog.empty"] = "No downloadable content is listed in this catalog.",
                ["content.filter.empty"] = "No content packs match the current filters.",
                ["content.catalog.unavailable"] = "The content catalog is unavailable: {0}",
                ["content.catalog.not_configured"] = "Remote content is not configured yet.",
                ["content.catalog.cached"] = "Offline · showing {0} packs from the last verified catalog.",
                ["content.catalog.cached_one"] = "Offline · showing {0} pack from the last verified catalog.",
                ["content.catalog.cache_warning"] = "{0} packs available, but the offline catalog cache could not be updated.",
                ["content.catalog.cache_warning_one"] = "{0} pack available, but the offline catalog cache could not be updated.",
                ["content.package.metadata"] = "Version {0} · {1}",
                ["content.status.ready"] = "Ready to install",
                ["content.status.checking"] = "Checking storage and installed version...",
                ["content.status.blocked"] = "Cannot start",
                ["content.status.insufficient_space"] = "Not enough storage",
                ["content.status.invalid_package"] = "Package metadata is invalid",
                ["content.status.storage_unavailable"] = "Storage is unavailable",
                ["content.status.downloading"] = "Downloading",
                ["content.status.paused"] = "Download paused",
                ["content.status.installing"] = "Verifying and installing...",
                ["content.status.installed"] = "Installed",
                ["content.status.current"] = "Already up to date",
                ["content.status.cancelled"] = "Cancelled",
                ["content.status.failed"] = "Operation failed",
                ["content.status.warning"] = "Installed with cleanup warning: {0}",
                ["content.status.update_available"] = "Update available",
                ["content.status.remove_confirm"] = "Remove downloaded cards? Collection progress stays saved.",
                ["content.status.removing"] = "Removing downloaded content...",
                ["content.status.removed"] = "Content removed. Collection progress is still saved.",
                ["content.status.remove_failed"] = "Content removal failed: {0}",
                ["content.status.remove_warning"] = "Content removed with cleanup warning: {0}",
                ["content.progress"] = "{0}% · {1} / {2}",
                ["content.recommended.title"] = "Recommended first pack selected",
                ["content.recommended.body"] = "{0} is ready for review. Check storage and network details, then confirm the download.",
                ["content.action.choose_another"] = "Choose another",
                ["content.confirm.download.title"] = "Confirm content download",
                ["content.confirm.download.body"] = "{0} selected · {1} required packages\nDownload {2} · Install {3}\n{4}",
                ["content.confirm.download.package_body"] = "{0}\n{1} required packages · Download {2} · Install {3}\n{4}",
                ["content.confirm.download.field.pack"] = "Content packs",
                ["content.confirm.download.selected"] = "Selected series",
                ["content.confirm.download.field.dependencies"] = "Required packs",
                ["content.confirm.download.field.size"] = "Download size",
                ["content.confirm.download.field.installed"] = "Size after installation",
                ["content.confirm.download.field.available"] = "Available space",
                ["content.confirm.download.field.required"] = "Required space",
                ["content.confirm.download.field.network"] = "Current network",
                ["content.confirm.remove.title"] = "Remove downloaded content?",
                ["content.confirm.remove.body"] = "Remove {0} from this device? Your collection progress stays saved.",
                ["content.action.confirm_download"] = "Download",
                ["content.action.cancel_confirmation"] = "Cancel",
                ["content.status.queued"] = "Queued for download",
                ["content.failure.review"] = "Download details",
                ["content.failure.title"] = "Download incomplete",
                ["content.failure.transfer"] = "The transfer stopped before this pack finished. Installed packs are unchanged.",
                ["content.failure.dependency"] = "A required pack did not finish. Check the download conditions and try again.",
                ["content.failure.retained"] = "{0} kept of {1}",
                ["content.failure.restart"] = "This pack will download again from the beginning.",
                ["content.failure.later"] = "Try later"
            };

        private sealed class PackageCover : IDisposable
        {
            private AsyncCardImageView image;

            public VisualElement Root { get; } = new VisualElement { name = "package-cover", pickingMode = PickingMode.Ignore };

            public PackageCover() => Root.AddToClassList("content-package-cover");

            public void Bind(ICardTextureCache cache, PrintingDefinition printing)
            {
                if (printing == null || cache == null)
                {
                    image?.Unbind();
                    return;
                }

                if (image == null)
                {
                    image = new AsyncCardImageView(cache, decorative: true);
                    Root.Add(image.Element);
                }
                if (!ReferenceEquals(image.Printing, printing))
                    image.Bind(printing);
            }

            public void Unbind() => image?.Unbind();
            public void Dispose() => image?.Dispose();
        }

        private sealed class PackageRow
        {
            public PackageRow(
                Action<string> primary,
                Action<string> pause,
                Action<string> cancel,
                Action<string> remove,
                Action<string> reviewFailure,
                Action<string, bool> selectionChanged)
            {
                Root = new VisualElement();
                Root.AddToClassList("content-package-row");

                var copy = new VisualElement();
                copy.AddToClassList("content-package-row__copy");
                Selection = new Toggle();
                Selection.AddToClassList("content-package-row__selection");
                Selection.RegisterValueChangedCallback(evt =>
                {
                    if (!bindingSelection && Entry != null)
                        selectionChanged(Entry.Package.PackageId, evt.newValue);
                });
                Name = new Label();
                Name.AddToClassList("content-package-row__name");
                Metadata = new Label();
                Metadata.AddToClassList("content-package-row__metadata");
                Status = new Label();
                Status.AddToClassList("content-package-row__status");
                copy.Add(Name);
                copy.Add(Metadata);
                copy.Add(Status);
                var identity = new VisualElement();
                identity.AddToClassList("content-package-row__identity");
                identity.Add(Cover.Root);
                identity.Add(copy);

                var controls = new VisualElement();
                controls.AddToClassList("content-package-row__controls");
                Progress = new ProgressBar { lowValue = 0f, highValue = 100f };
                Progress.AddToClassList("content-package-row__progress");
                ProgressLabel = new Label();
                ProgressLabel.AddToClassList("content-package-row__progress-value");
                FailureDetails = ActionControl("failure-details", () => reviewFailure(Entry?.Package.PackageId));
                FailureDetails.Root.AddToClassList("content-button--quiet");
                FailureDetails.Root.AddToClassList("content-package-row__failure-details");
                var actions = new VisualElement();
                actions.AddToClassList("content-package-row__actions");
                Actions = actions;
                Download = ActionControl("download", () => primary(Entry?.Package.PackageId));
                Pause = ActionControl("pause", () => pause(Entry?.Package.PackageId));
                Remove = ActionControl("remove", () => remove(Entry?.Package.PackageId));
                Cancel = ActionControl("cancel", () => cancel(Entry?.Package.PackageId));
                Download.Root.AddToClassList("content-button--primary");
                Pause.Root.AddToClassList("content-button--quiet");
                Remove.Root.AddToClassList("content-button--quiet");
                Cancel.Root.AddToClassList("content-button--quiet");
                Download.Root.AddToClassList("content-package-row__download-action");
                Pause.Root.AddToClassList("content-package-row__pause-action");
                Remove.Root.AddToClassList("content-package-row__remove-action");
                Cancel.Root.AddToClassList("content-package-row__cancel-action");
                actions.Add(Cancel.Root);
                actions.Add(Remove.Root);
                actions.Add(Pause.Root);
                actions.Add(Download.Root);
                controls.Add(Progress);
                controls.Add(ProgressLabel);
                controls.Add(FailureDetails.Root);
                controls.Add(actions);
                Root.Add(Selection);
                Root.Add(identity);
                Root.Add(controls);
                Accessibility = new[]
                {
                    MobileAccessibility.RegisterToggle(Selection, "packages/select", () => Name.text, PackageId, PackageState),
                    MobileAccessibility.RegisterItem(Download, "packages/download", PackageId, () => ActionLabel(Download)),
                    MobileAccessibility.RegisterItem(Pause, "packages/pause", PackageId, () => ActionLabel(Pause)),
                    MobileAccessibility.RegisterItem(Remove, "packages/remove", PackageId, () => ActionLabel(Remove)),
                    MobileAccessibility.RegisterItem(Cancel, "packages/cancel", PackageId, () => ActionLabel(Cancel)),
                    MobileAccessibility.RegisterItem(FailureDetails, "packages/failure-details", PackageId,
                        () => ActionLabel(FailureDetails))
                };
            }

            private string PackageId() => Entry?.Package.PackageId;
            private string PackageState() => string.Join(", ", new[] { Metadata.text, Status.text, ProgressLabel.text }
                .Where(text => !string.IsNullOrWhiteSpace(text)));
            private string ActionLabel(MobileActionControl action) => string.IsNullOrWhiteSpace(action.Label.text)
                ? null : $"{action.Label.text}, {Name.text}";

            public IDisposable[] Accessibility { get; }
            public ContentPackageCatalogEntry Entry { get; private set; }
            public VisualElement Root { get; }
            public PackageCover Cover { get; } = new PackageCover();
            public Label Name { get; }
            public Toggle Selection { get; }
            public Label Metadata { get; }
            public Label Status { get; }
            public ProgressBar Progress { get; }
            public Label ProgressLabel { get; }
            public VisualElement Actions { get; }
            public MobileActionControl Download { get; }
            public MobileActionControl Pause { get; }
            public MobileActionControl Remove { get; }
            public MobileActionControl Cancel { get; }
            public MobileActionControl FailureDetails { get; }
            public InstalledContentPackage Installed { get; set; }
            public string LifecycleError { get; set; }
            public ContentPackageOperationState? LastState { get; set; }
            public IVisualElementScheduledItem Animation { get; set; }
            public bool DownloadAllowed { get => Download.Allowed; set => Download.Allowed = value; }
            public bool PauseAllowed { get => Pause.Allowed; set => Pause.Allowed = value; }
            public bool RemoveAllowed { get => Remove.Allowed; set => Remove.Allowed = value; }
            public bool CancelAllowed { get => Cancel.Allowed; set => Cancel.Allowed = value; }
            private bool bindingSelection;

            public void Bind(ContentPackageCatalogEntry entry, string displayName, bool selected)
            {
                Animation?.Pause();
                Entry = entry ?? throw new ArgumentNullException(nameof(entry));
                Root.name = "package-" + entry.Package.PackageId;
                Name.text = string.IsNullOrWhiteSpace(displayName)
                    ? entry.Package.PackageId
                    : displayName;
                bindingSelection = true;
                Selection.SetValueWithoutNotify(selected);
                bindingSelection = false;
                Root.EnableInClassList("is-selected", selected);
                Metadata.text = string.Empty;
                Status.text = string.Empty;
                ProgressLabel.text = string.Empty;
                SetFailureDetails(false);
                Installed = null;
                LifecycleError = null;
                LastState = null;
                Animation = null;
                Root.style.opacity = 1f;
                Root.style.translate = new Translate(0f, 0f, 0f);
            }

            public void Unbind()
            {
                Animation?.Pause();
                Entry = null;
                Cover.Unbind();
                SetFailureDetails(false);
                Installed = null;
                LifecycleError = null;
                LastState = null;
                Animation = null;
            }

            public void SetFailureDetails(bool visible)
            {
                FailureDetails.Allowed = visible;
                FailureDetails.Root.EnableInClassList("is-visible", visible);
            }

            private static MobileActionControl ActionControl(string name, Action clicked)
            {
                var root = new VisualElement { name = name + "-button" };
                root.AddToClassList("content-button");
                var label = new Label { name = name + "-button-label" };
                label.AddToClassList("content-button__label");
                root.Add(label);
                return new MobileActionControl(root, clicked, fallbackLabelClass: "content-button__label");
            }
        }

        private sealed class DownloadFailureView : IDisposable
        {
            private const float ShortViewportAspect = 1.35f;

            public DownloadFailureView(Action retry, Action dismiss)
            {
                Sheet.Root.AddToClassList("content-download-failure");
                var artwork = new VisualElement { name = "content-failure-artwork", pickingMode = PickingMode.Ignore };
                artwork.AddToClassList("content-download-failure__artwork");
                var backdrop = new VisualElement { pickingMode = PickingMode.Ignore };
                backdrop.AddToClassList("content-download-failure__artwork-backdrop");
                artwork.Add(backdrop);
                artwork.Add(Cover.Root);
                Sheet.Content.Add(PackageName);
                Sheet.Content.Add(Language);
                Sheet.Content.Add(artwork);
                Progress.AddToClassList("content-package-row__progress");
                Sheet.Content.Add(Progress);
                Sheet.Content.Add(Retained);
                Sheet.Content.Add(Reason);
                Sheet.Content.Add(Conditions);
                Retry = new MobileActionControl("content-failure-retry", string.Empty, retry, MobileActionTone.Primary);
                Later = new MobileActionControl("content-failure-later", string.Empty, dismiss, MobileActionTone.Quiet);
                Sheet.Actions.Add(Retry.Root);
                Sheet.Actions.Add(Later.Root);
                Sheet.DismissRequested += dismiss;
                Sheet.SafeArea.RegisterCallback<GeometryChangedEvent>(OnViewportGeometryChanged);
                MobileTypography.Bind(Sheet.Root, MobileTypographyProfiles.Shared);
            }

            public MobileSheetPresenter Sheet { get; } = new MobileSheetPresenter("content-download-failure");
            public PackageCover Cover { get; } = new PackageCover();
            public Label PackageName { get; } = DetailLabel("package");
            public Label Language { get; } = DetailLabel("language");
            public ProgressBar Progress { get; } = new ProgressBar { lowValue = 0f, highValue = 100f };
            public Label Retained { get; } = DetailLabel("retained");
            public Label Reason { get; } = DetailLabel("reason");
            public Label Conditions { get; } = DetailLabel("conditions");
            public MobileActionControl Retry { get; }
            public MobileActionControl Later { get; }

            public void Dispose()
            {
                Sheet.SafeArea.UnregisterCallback<GeometryChangedEvent>(OnViewportGeometryChanged);
                Retry.Dispose();
                Later.Dispose();
                Cover.Dispose();
                Sheet.Dispose();
            }

            private void OnViewportGeometryChanged(GeometryChangedEvent change)
            {
                Rect viewport = change.newRect;
                Sheet.Root.EnableInClassList("is-short-viewport",
                    viewport.width > 0f && viewport.height > 0f &&
                    viewport.height < viewport.width * ShortViewportAspect);
            }

            private static Label DetailLabel(string name)
            {
                var label = new Label { name = "content-failure-" + name };
                label.AddToClassList("mobile-sheet__body");
                label.AddToClassList("content-download-failure__" + name);
                return label;
            }
        }

        [SerializeField] private UIDocument uiDocument;
        [SerializeField] private VisualTreeAsset viewAsset;

        private readonly Dictionary<string, PackageRow> rows =
            new Dictionary<string, PackageRow>(StringComparer.Ordinal);
        private readonly Dictionary<string, ContentPackageInstallCoordinator> operations =
            new Dictionary<string, ContentPackageInstallCoordinator>(StringComparer.Ordinal);
        private readonly Dictionary<string, ContentPackageOperationUiBridge> bridges =
            new Dictionary<string, ContentPackageOperationUiBridge>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> localized =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly HashSet<string> notifiedFailures = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<string> removingPackageIds = new HashSet<string>(StringComparer.Ordinal);
        // A completed removal has a null error. Keep its result with the package across row rebinding.
        private readonly Dictionary<string, PlayerUiError> removalResults =
            new Dictionary<string, PlayerUiError>(StringComparer.Ordinal);

        private IContentPackageCatalogProvider catalogProvider;
        private IContentPackageInstallCoordinatorFactory operationFactory;
        private IContentPackageLifecycleService lifecycleService;
        private IUiThreadDispatcher dispatcher;
        private ExperienceSettingsService experienceSettings;
        private VisualElement pageRoot;
        private ScrollView shell;
        private MobilePageShell mobilePageShell;
        private MobileTypographyBinding typography;
        private MobileTopBar mobileTopBar;
        private MobileConfirmationPresenter confirmationPresenter;
        private CardTextureCache packageCoverCache;
        private VisualElement downloadPreview;
        private Label downloadPreviewCaption;
        private Label downloadPreviewName;
        private PackageCover downloadPreviewCover;
        private VisualElement downloadConfirmationDetails;
        private readonly Dictionary<string, (VisualElement Root, Label Caption, Label Value)> downloadConfirmationFields =
            new Dictionary<string, (VisualElement, Label, Label)>(StringComparer.Ordinal);
        private ListView packageList;
        private MobileAccessibilityPageBindings accessibility;
        private VisualElement filterPanel;
        private VisualElement queueActions;
        private TextField searchFilter;
        private DropdownField languageFilter;
        private DropdownField generationFilter;
        private DropdownField installFilter;
        private Toggle wifiOnlyToggle;
        private Label selectionSummaryLabel;
        private Label title;
        private Label subtitle;
        private Label catalogStatus;
        private Label emptyState;
        private VisualElement launchBanner;
        private Label launchTitle;
        private Label launchBody;
        private MobileActionControl backAction;
        private MobileActionControl refreshAction;
        private MobileActionControl filterAction;
        private MobileActionControl selectFilteredAction;
        private MobileActionControl clearSelectionAction;
        private MobileActionControl downloadSelectedAction;
        private MobileActionControl queuePauseAction;
        private MobileActionControl queueResumeAction;
        private MobileActionControl queueRetryAction;
        private MobileActionControl queueCancelAction;
        private MobileActionControl errorRetryAction;
        private DownloadFailureView downloadFailure;
        private string downloadFailurePackageId;
        private MobileActionControl errorHomeAction;
        private MobileActionControl clearLaunchAction;
        private MobilePrimaryNavigation primaryNavigation;
        private PlayerUiErrorPresenter errorPresenter;
        private ContentPackageCatalog catalog;
        private ContentPackageLibrarySnapshot library;
        private readonly List<ContentPackageLibraryItem> displayedItems =
            new List<ContentPackageLibraryItem>();
        private readonly HashSet<string> selectedPackageIds =
            new HashSet<string>(StringComparer.Ordinal);
        private ContentPackageSelectionSummary selectionSummary;
        private ContentDownloadPolicyService downloadPolicy;
        private ContentDownloadPreflightResult downloadPreflight;
        private IContentPackageQueueStateStore queueStateStore;
        private ContentPackageInstallQueue installQueue;
        private Action<ContentPackageQueueSnapshot> queueChanged;
        private ContentPackageQueueSnapshot queueSnapshot;
        private bool queueCompletionNotified;
        private bool bindingWifiOnly;
        private bool cellularConfirmationArmed;
        private ContentPackageSelectionSummary mobileBatchConsent;
        private readonly HashSet<string> mobileAuthorizedPackages =
            new HashSet<string>(StringComparer.Ordinal);
        private string pendingCellularPackageId;
        private ContentNetworkType lastNetworkType = ContentNetworkType.Unknown;
        private float nextNetworkPollTime;
        private CancellationTokenSource loadCancellation;
        private Coroutine localizationRoutine;
        private Coroutine entranceAnimation;
        private int loadGeneration;
        private bool destroyed;
        private bool catalogUsedCache;
        private bool catalogHasCacheWarning;
        private bool catalogQueryAllowed;
        private bool initialCatalogLoadPending;
        private bool navigationRequested;
        private SystemBackNavigation systemBack;
        private Func<Task> suspendOperationsOverrideForTests;
        private Action<string> sceneLoaderOverrideForTests;
        private string launchedRecommendationId;

        public static IContentPackageCatalogProvider CatalogProviderOverride { private get; set; }
        public static IContentPackageInstallCoordinatorFactory OperationFactoryOverride { private get; set; }
        public static IContentPackageLifecycleService LifecycleOverride { private get; set; }
        public static IUiThreadDispatcher DispatcherOverride { private get; set; }
        public static ContentDownloadPolicyService DownloadPolicyOverride { private get; set; }
        public static IContentPackageQueueStateStore QueueStateStoreOverride { private get; set; }

        public bool IsReady { get; private set; }
        public string InitializationError { get; private set; }
        public int PackageCount => catalog?.Packages.Count ?? 0;
        public int FilteredPackageCount => library?.FilteredCount ?? 0;
        public int VisibleRowCount => rows.Count;
        public int SelectedPackageCount => selectedPackageIds.Count;
        public ContentPackageSelectionSummary SelectionSummary => selectionSummary;
        public ContentDownloadPreflightResult DownloadPreflight => downloadPreflight;
        public ContentPackageQueueSnapshot QueueSnapshot => queueSnapshot;
        public int LastAppliedThreadId { get; private set; }

        public ContentPackageOperationState? GetPackageState(string packageId)
        {
            if (packageId == null || catalog?.Find(packageId) == null)
                return null;
            return operations.TryGetValue(packageId, out ContentPackageInstallCoordinator operation)
                ? operation.Current.State
                : ContentPackageOperationState.Idle;
        }

        public bool StartOrRetryPackage(string packageId)
        {
            if (!IsReady || !catalogQueryAllowed || packageId == null || catalog?.Find(packageId) == null)
                return false;
            ContentPackageInstallCoordinator operation = EnsureOperation(packageId);
            ContentPackageOperationState state = operation.Current.State;
            if (state == ContentPackageOperationState.Planning ||
                state == ContentPackageOperationState.Downloading ||
                state == ContentPackageOperationState.Installing ||
                state == ContentPackageOperationState.Succeeded ||
                state == ContentPackageOperationState.AlreadyCurrent ||
                ContentPackageLibrary.IsCurrent(
                    LookupInstalled(packageId), catalog.Find(packageId).Package))
                return false;
            if (!PreparePackageDownload(packageId))
                return false;
            StartPreparedPackage(packageId);
            return true;
        }

        public bool PausePackage(string packageId)
        {
            if (packageId == null ||
                !operations.TryGetValue(packageId, out ContentPackageInstallCoordinator operation) ||
                !operation.Current.CanPause)
                return false;
            PauseClicked(packageId);
            return true;
        }

        public bool CancelPackage(string packageId)
        {
            if (packageId == null ||
                !operations.TryGetValue(packageId, out ContentPackageInstallCoordinator operation) ||
                !CanShowCancel(operation.Current.State))
                return false;
            CancelClicked(packageId);
            return true;
        }

        public bool RequestRemovePackage(string packageId)
        {
            if (packageId == null ||
                !rows.TryGetValue(packageId, out PackageRow row) ||
                !row.RemoveAllowed)
                return false;
            RemoveClicked(packageId);
            return true;
        }

        public bool IsPackageInstalled(string packageId)
        {
            return packageId != null && LookupInstalled(packageId) != null;
        }

        public void SelectAllFilteredPackages()
        {
            foreach (ContentPackageLibraryItem item in displayedItems)
                selectedPackageIds.Add(item.Package.PackageId);
            cellularConfirmationArmed = false;
            RefreshSelectionUi();
        }

        public void ClearPackageSelection()
        {
            selectedPackageIds.Clear();
            cellularConfirmationArmed = false;
            RefreshSelectionUi();
        }

        public bool StartSelectedPackages()
        {
            if (installQueue == null || selectedPackageIds.Count == 0 ||
                !PrepareBatchDownload())
                return false;
            if (queueSnapshot?.IsComplete == true)
            {
                installQueue.Changed -= queueChanged;
                CreateInstallQueue();
            }
            queueCompletionNotified = false;
            mobileBatchConsent = downloadPreflight?.NetworkType == ContentNetworkType.MobileData
                ? selectionSummary : null;
            installQueue.EnqueueSelection(selectedPackageIds);
            UIFeedbackService.Play(FeedbackCue.DownloadStart);
            if (queueSnapshot?.Paused == true)
                _ = installQueue.ResumeAsync();
            else
                _ = installQueue.StartAsync();
            cellularConfirmationArmed = false;
            return true;
        }

        public bool PauseInstallQueue()
        {
            if (installQueue == null || queueSnapshot?.RunningCount <= 0)
                return false;
            _ = installQueue.PauseAsync();
            return true;
        }

        public bool ResumeInstallQueue()
        {
            ContentPackageInstallQueue queue = installQueue;
            ContentPackageSelectionSummary pending = PendingQueueSelection(queue?.Current);
            if (pending == null || downloadPolicy == null)
                return false;
            if (selectionSummary != null && pending.PackageIds.SequenceEqual(selectionSummary.PackageIds))
                return PrepareBatchDownload() && ResumePendingQueue(queue, pending, downloadPreflight);

            // The player may have cleared or changed the selection after the queue paused.
            ContentDownloadPreflightResult result = downloadPolicy.Evaluate(pending);
            if (result.Status != ContentDownloadPreflightStatus.CellularConfirmationRequired)
                return ResumePendingQueue(queue, pending, result);
            if (confirmationPresenter == null || confirmationPresenter.IsVisible)
                return false;
            ShowDownloadConfirmation(pending, result, pending.PackageIds, () =>
            {
                if (!ReferenceEquals(queue, installQueue))
                    return;
                ContentPackageSelectionSummary current = PendingQueueSelection(queue.Current);
                if (current != null && current.PackageIds.SequenceEqual(pending.PackageIds))
                    ResumePendingQueue(queue, current, downloadPolicy.Evaluate(current, true));
            });
            return false;
        }

        private ContentPackageSelectionSummary PendingQueueSelection(ContentPackageQueueSnapshot snapshot)
        {
            if (snapshot?.Paused != true || snapshot.RunningCount != 0)
                return null;
            return SummarizeQueueRetry(snapshot.Items
                .Where(item => item.State == ContentPackageQueueItemState.Paused ||
                               item.State == ContentPackageQueueItemState.Queued)
                .Select(item => item.PackageId).ToArray());
        }

        private bool ResumePendingQueue(ContentPackageInstallQueue queue,
            ContentPackageSelectionSummary pending, ContentDownloadPreflightResult result)
        {
            if (!result.CanStart)
                return false;
            mobileBatchConsent = result.NetworkType == ContentNetworkType.MobileData ? pending : null;
            cellularConfirmationArmed = false;
            queueCompletionNotified = false;
            UIFeedbackService.Play(FeedbackCue.DownloadStart);
            _ = queue.ResumeAsync();
            return true;
        }

        public bool RetryFailedQueueItems() => RetryQueuePackages(FailedQueuePackageIds());

        private bool RetryQueuePackages(string[] failedIds)
        {
            ContentPackageInstallQueue queue = installQueue;
            ContentPackageSelectionSummary summary = SummarizeQueueRetry(failedIds);
            if (queue == null || summary == null || downloadPolicy == null)
                return false;

            ContentDownloadPreflightResult result = downloadPolicy.Evaluate(summary);
            if (result.Status != ContentDownloadPreflightStatus.CellularConfirmationRequired)
                return StartFailedQueueRetry(queue, failedIds, result);
            if (confirmationPresenter == null || confirmationPresenter.IsVisible)
                return false;

            ShowDownloadConfirmation(summary, result, failedIds, () =>
            {
                if (!ReferenceEquals(installQueue, queue))
                    return;
                string[] remainingFailedIds = FailedQueuePackageIds().Where(failedIds.Contains).ToArray();
                ContentPackageSelectionSummary current = SummarizeQueueRetry(remainingFailedIds);
                if (current != null && StartFailedQueueRetry(queue, remainingFailedIds, downloadPolicy.Evaluate(current, true)))
                    UIFeedbackService.Play(FeedbackCue.ButtonClick);
            });
            UIFeedbackService.Play(FeedbackCue.Confirm);
            return false;
        }

        private bool StartFailedQueueRetry(
            ContentPackageInstallQueue queue,
            string[] failedIds,
            ContentDownloadPreflightResult result)
        {
            if (!result.CanStart)
                return false;
            queueCompletionNotified = false;
            mobileBatchConsent = result.NetworkType == ContentNetworkType.MobileData
                ? SummarizeQueueRetry(failedIds) : null;
            _ = queue.RetryFailedAsync(failedIds);
            return true;
        }

        public bool RefreshDownloadNetworkState()
        {
            if (destroyed || downloadPolicy == null)
                return false;
            ContentNetworkType current = downloadPolicy.GetNetworkType();
            if (current != lastNetworkType)
            {
                if (current == ContentNetworkType.WifiOrEthernet)
                {
                    mobileBatchConsent = null;
                    mobileAuthorizedPackages.Clear();
                }
                lastNetworkType = current;
                cellularConfirmationArmed = false;
                pendingCellularPackageId = null;
                RefreshSelectionUi();
            }

            ContentPackageQueueSnapshot liveQueue = installQueue?.Current;
            bool pauseQueue = liveQueue?.RunningCount > 0 && ShouldPauseBatchForNetwork(current);
            if (pauseQueue)
                _ = installQueue.PauseAsync();

            var queuedRunning = new HashSet<string>(
                liveQueue?.Items
                    .Where(value => value.State == ContentPackageQueueItemState.Running)
                    .Select(value => value.PackageId) ?? Array.Empty<string>(),
                StringComparer.Ordinal);
            bool pausedSingle = false;
            foreach (KeyValuePair<string, ContentPackageInstallCoordinator> pair in operations)
            {
                ContentPackageOperationState state = pair.Value.Current.State;
                if (queuedRunning.Contains(pair.Key) ||
                    (state != ContentPackageOperationState.Planning && state != ContentPackageOperationState.Downloading) ||
                    !ShouldPausePackageForNetwork(pair.Key, current))
                    continue;
                _ = pair.Value.PauseAsync();
                pausedSingle = true;
            }
            if (pauseQueue || pausedSingle)
                UIFeedbackService.Play(FeedbackCue.Confirm);
            return pauseQueue || pausedSingle;
        }

        public bool RetryCatalog()
        {
            if (destroyed || errorPresenter == null ||
                errorPresenter.Current?.Supports(PlayerUiErrorAction.Retry) == false)
                return false;
            UIFeedbackService.Play(FeedbackCue.ButtonClick);
            _ = ReloadAfterSuspendAsync();
            return true;
        }

        public bool CancelInstallQueue()
        {
            if (installQueue == null || queueSnapshot == null ||
                queueSnapshot.Items.Count == 0 || queueSnapshot.IsComplete)
                return false;
            _ = installQueue.CancelAsync();
            return true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOverrides()
        {
            CatalogProviderOverride = null;
            OperationFactoryOverride = null;
            LifecycleOverride = null;
            DispatcherOverride = null;
            DownloadPolicyOverride = null;
            QueueStateStoreOverride = null;
        }

        private void Awake()
        {
            if (uiDocument == null)
                uiDocument = GetComponent<UIDocument>();
            if (uiDocument != null && uiDocument.visualTreeAsset == null && viewAsset != null)
                uiDocument.visualTreeAsset = viewAsset;
            dispatcher = DispatcherOverride ?? new SynchronizationContextUiThreadDispatcher(
                SynchronizationContext.Current ?? throw new InvalidOperationException("Unity UI synchronization context is unavailable."));
        }

        private void Start()
        {
            try
            {
                BuildView();
                systemBack = gameObject.AddComponent<SystemBackNavigation>();
                systemBack.Bind(uiDocument.rootVisualElement, TryHandleBack);
                catalogProvider = CatalogProviderOverride ?? ApplicationServices.ContentPackageCatalogs;
                operationFactory = OperationFactoryOverride ?? ApplicationServices.ContentPackageOperations;
                lifecycleService = LifecycleOverride ?? ApplicationServices.ContentPackageLifecycle;
                downloadPolicy = DownloadPolicyOverride ?? ApplicationServices.ContentDownloadPolicy;
                queueStateStore = QueueStateStoreOverride ?? ApplicationServices.ContentPackageQueueState;
                if (downloadPolicy != null)
                {
                    downloadPolicy.Changed += OnDownloadPreferencesChanged;
                    lastNetworkType = downloadPolicy.GetNetworkType();
                    ApplyDownloadPreferences(downloadPolicy.Current);
                }
                experienceSettings = ApplicationServices.ExperienceSettings;
                if (experienceSettings != null)
                    experienceSettings.Changed += OnExperienceSettingsChanged;
                LocalizationSettings.SelectedLocaleChanged += OnSelectedLocaleChanged;
                CardUiText.TextChanged += OnCardUiTextChanged;
                initialCatalogLoadPending = true;
                RefreshLocalization();
                ApplyMotionPreference();
                PlayEntrance();
            }
            catch (Exception exception)
            {
                ShowInitializationFailure(exception.Message);
            }
        }

        private void OnDestroy()
        {
            destroyed = true;
            shell?.contentViewport.UnregisterCallback<GeometryChangedEvent>(OnLibraryViewportChanged);
            accessibility?.Dispose();
            accessibility = null;
            systemBack?.DisposeBinding();
            confirmationPresenter?.Dispose();
            confirmationPresenter = null;
            downloadFailure?.Dispose();
            downloadFailure = null;
            mobilePageShell?.Dispose();
            typography?.Dispose();
            mobilePageShell = null;
            errorPresenter?.Dispose();
            errorPresenter = null;
            DisposeGlobalActions();
            _ = SuspendForShutdownAsync();
            loadGeneration++;
            loadCancellation?.Cancel();
            loadCancellation?.Dispose();
            loadCancellation = null;
            if (localizationRoutine != null)
                StopCoroutine(localizationRoutine);
            localizationRoutine = null;
            StopEntranceAnimation();
            LocalizationSettings.SelectedLocaleChanged -= OnSelectedLocaleChanged;
            CardUiText.TextChanged -= OnCardUiTextChanged;
            if (experienceSettings != null)
                experienceSettings.Changed -= OnExperienceSettingsChanged;
            experienceSettings = null;
            if (downloadPolicy != null)
                downloadPolicy.Changed -= OnDownloadPreferencesChanged;
            downloadPolicy = null;
            if (installQueue != null)
            {
                installQueue.Changed -= queueChanged;
            }
            installQueue = null;
            queueStateStore = null;
            ClearOperations();
            foreach (PackageRow row in rows.Values)
                row.Cover.Unbind();
            downloadPreviewCover?.Dispose();
            packageCoverCache?.Dispose();
        }

        private void DisposeGlobalActions()
        {
            backAction?.Dispose();
            refreshAction?.Dispose();
            filterAction?.Dispose();
            selectFilteredAction?.Dispose();
            clearSelectionAction?.Dispose();
            downloadSelectedAction?.Dispose();
            queuePauseAction?.Dispose();
            queueResumeAction?.Dispose();
            queueRetryAction?.Dispose();
            queueCancelAction?.Dispose();
            errorRetryAction?.Dispose();
            errorHomeAction?.Dispose();
            clearLaunchAction?.Dispose();
            primaryNavigation?.Dispose();
            backAction = null;
            refreshAction = null;
            filterAction = null;
            selectFilteredAction = null;
            clearSelectionAction = null;
            downloadSelectedAction = null;
            queuePauseAction = null;
            queueResumeAction = null;
            queueRetryAction = null;
            queueCancelAction = null;
            errorRetryAction = null;
            errorHomeAction = null;
            clearLaunchAction = null;
            primaryNavigation = null;
        }

        private void BuildView()
        {
            if (uiDocument == null)
                throw new InvalidOperationException("Content management scene has no UIDocument.");
            VisualElement legacyRoot = uiDocument.rootVisualElement.Q<VisualElement>("content-management");
            if (legacyRoot == null)
                throw new InvalidOperationException("ContentManagementView.uxml is not attached to the UIDocument.");
            shell = legacyRoot.Q<ScrollView>("content-shell");
            packageList = legacyRoot.Q<ListView>("package-list");
            filterPanel = legacyRoot.Q<VisualElement>("content-filters");
            queueActions = legacyRoot.Q<VisualElement>("content-queue-actions");
            searchFilter = legacyRoot.Q<TextField>("content-search");
            languageFilter = legacyRoot.Q<DropdownField>("content-language-filter");
            generationFilter = legacyRoot.Q<DropdownField>("content-generation-filter");
            installFilter = legacyRoot.Q<DropdownField>("content-install-filter");
            wifiOnlyToggle = legacyRoot.Q<Toggle>("content-wifi-only");
            selectionSummaryLabel = legacyRoot.Q<Label>("content-selection-summary");
            catalogStatus = legacyRoot.Q<Label>("catalog-status");
            emptyState = legacyRoot.Q<Label>("content-empty");
            launchBanner = legacyRoot.Q<VisualElement>("content-launch-banner");
            launchTitle = legacyRoot.Q<Label>("content-launch-title");
            launchBody = legacyRoot.Q<Label>("content-launch-body");
            VisualElement legacyHeader = legacyRoot.Q<VisualElement>(className: "content-management__header");
            VisualElement backRoot = legacyRoot.Q<VisualElement>("back-button");
            VisualElement refreshRoot = legacyRoot.Q<VisualElement>("refresh-button");
            VisualElement filterRoot = legacyRoot.Q<VisualElement>("content-filter-toggle");
            VisualElement selectFilteredRoot = legacyRoot.Q<VisualElement>("select-filtered-button");
            VisualElement clearSelectionRoot = legacyRoot.Q<VisualElement>("clear-selection-button");
            VisualElement downloadSelectedRoot = legacyRoot.Q<VisualElement>("download-selected-button");
            VisualElement queuePauseRoot = legacyRoot.Q<VisualElement>("queue-pause-button");
            VisualElement queueResumeRoot = legacyRoot.Q<VisualElement>("queue-resume-button");
            VisualElement queueRetryRoot = legacyRoot.Q<VisualElement>("queue-retry-button");
            VisualElement queueCancelRoot = legacyRoot.Q<VisualElement>("queue-cancel-button");
            VisualElement errorPanel = legacyRoot.Q<VisualElement>("content-error-panel");
            Label errorTitle = legacyRoot.Q<Label>("content-error-title");
            Label errorBody = legacyRoot.Q<Label>("content-error-body");
            VisualElement errorRetryRoot = legacyRoot.Q<VisualElement>("content-error-retry");
            VisualElement errorHomeRoot = legacyRoot.Q<VisualElement>("content-error-home");
            VisualElement clearLaunchRoot = legacyRoot.Q<VisualElement>("content-launch-clear");
            if (shell == null || packageList == null || filterPanel == null || queueActions == null ||
                filterRoot == null || searchFilter == null ||
                languageFilter == null || generationFilter == null || installFilter == null ||
                wifiOnlyToggle == null || selectionSummaryLabel == null || selectFilteredRoot == null ||
                clearSelectionRoot == null || downloadSelectedRoot == null ||
                queuePauseRoot == null || queueResumeRoot == null || queueRetryRoot == null ||
                queueCancelRoot == null ||
                catalogStatus == null || emptyState == null || backRoot == null || refreshRoot == null ||
                errorPanel == null || errorTitle == null || errorBody == null ||
                errorRetryRoot == null || errorHomeRoot == null ||
                launchBanner == null || launchTitle == null || launchBody == null ||
                clearLaunchRoot == null || legacyHeader == null)
                throw new InvalidOperationException("Content management view is missing required named elements.");

            backAction = new MobileActionControl(backRoot, BackToMenu);
            refreshAction = new MobileActionControl(refreshRoot, RefreshClicked);
            filterAction = new MobileActionControl(filterRoot, ToggleFilters);
            errorRetryAction = new MobileActionControl(errorRetryRoot, () => RetryCatalog());
            errorHomeAction = new MobileActionControl(errorHomeRoot, () => NavigatePrimary(MobileDestination.Home));
            clearLaunchAction = new MobileActionControl(clearLaunchRoot, ClearRecommendedLaunch);
            mobilePageShell = new MobilePageShell("content-management");
            mobilePageShell.Root.AddToClassList("content-management");
            mobilePageShell.Root.AddToClassList("collection-theme");
            mobileTopBar = new MobileTopBar(string.Empty, string.Empty);
            mobilePageShell.HeaderSlot.Add(mobileTopBar.Root);
            legacyHeader.RemoveFromHierarchy();
            mobilePageShell.ContentSlot.Add(shell);
            downloadPreview = new VisualElement { name = "download-series-preview", pickingMode = PickingMode.Ignore };
            downloadPreview.AddToClassList("content-download-preview");
            downloadPreviewCover = new PackageCover();
            var previewCopy = new VisualElement { pickingMode = PickingMode.Ignore };
            previewCopy.AddToClassList("content-download-preview__copy");
            downloadPreviewCaption = new Label { pickingMode = PickingMode.Ignore };
            downloadPreviewCaption.AddToClassList("mobile-sheet__body");
            downloadPreviewCaption.AddToClassList("content-download-preview__caption");
            downloadPreviewName = new Label { enableRichText = false, pickingMode = PickingMode.Ignore };
            downloadPreviewName.AddToClassList("mobile-sheet__body");
            downloadPreviewName.AddToClassList("content-download-preview__name");
            previewCopy.Add(downloadPreviewCaption);
            previewCopy.Add(downloadPreviewName);
            downloadPreview.Add(previewCopy);
            downloadPreview.Add(downloadPreviewCover.Root);
            MobileTypography.Bind(downloadPreview, MobileTypographyProfiles.Shared);
            mobilePageShell.ContentSlot.Add(downloadPreview);
            legacyRoot.Clear();
            legacyRoot.RemoveFromClassList("content-management");
            legacyRoot.RemoveFromClassList("safe-area-root");
            legacyRoot.AddToClassList("content-management-host");
            legacyRoot.name = "content-view-host";
            legacyRoot.Add(mobilePageShell.Root);
            pageRoot = mobilePageShell.Root;
            title = mobileTopBar.Title;
            subtitle = mobileTopBar.Subtitle;
            title.name = "content-title";
            subtitle.name = "content-subtitle";
            errorPresenter = new PlayerUiErrorPresenter(
                errorPanel, errorTitle, errorBody, errorRetryRoot, home: errorHomeRoot);
            selectFilteredAction = new MobileActionControl(selectFilteredRoot, () =>
            {
                UIFeedbackService.Play(FeedbackCue.ButtonClick);
                SelectAllFilteredPackages();
            });
            clearSelectionAction = new MobileActionControl(clearSelectionRoot, () =>
            {
                UIFeedbackService.Play(FeedbackCue.ButtonClick);
                ClearPackageSelection();
            });
            downloadSelectedAction = new MobileActionControl(downloadSelectedRoot, () =>
            {
                RequestSelectedDownloadConfirmation();
            });
            queuePauseAction = new MobileActionControl(queuePauseRoot, () =>
            {
                if (PauseInstallQueue()) UIFeedbackService.Play(FeedbackCue.ButtonClick);
            });
            queueResumeAction = new MobileActionControl(queueResumeRoot, () =>
            {
                if (ResumeInstallQueue()) UIFeedbackService.Play(FeedbackCue.ButtonClick);
            });
            queueRetryAction = new MobileActionControl(queueRetryRoot, () =>
            {
                if (RetryFailedQueueItems()) UIFeedbackService.Play(FeedbackCue.ButtonClick);
            });
            queueCancelAction = new MobileActionControl(queueCancelRoot, () =>
            {
                if (CancelInstallQueue()) UIFeedbackService.Play(FeedbackCue.Back);
            });
            primaryNavigation = new MobilePrimaryNavigation(
                MobileDestination.Content,
                NavigatePrimary);
            mobilePageShell.BottomNavigationSlot.Add(primaryNavigation.BottomNavigation.Root);
            mobileTopBar.AddAction(backAction);
            primaryNavigation.AttachSettingsAction(mobileTopBar);
            confirmationPresenter = new MobileConfirmationPresenter();
            downloadConfirmationDetails = new VisualElement { name = "download-confirmation-details" };
            downloadConfirmationDetails.AddToClassList("content-download-confirmation__details");
            foreach (string field in DownloadConfirmationFields)
            {
                var row = new VisualElement { name = "download-confirmation-" + field };
                row.AddToClassList("content-download-confirmation__field");
                var caption = new Label { name = "caption" };
                caption.AddToClassList("mobile-sheet__body");
                caption.AddToClassList("content-download-confirmation__caption");
                var value = new Label { name = "value", enableRichText = false };
                value.AddToClassList("mobile-sheet__body");
                value.AddToClassList("content-download-confirmation__value");
                row.Add(caption);
                row.Add(value);
                downloadConfirmationDetails.Add(row);
                downloadConfirmationFields.Add(field, (row, caption, value));
            }
            confirmationPresenter.Sheet.Content.Add(downloadConfirmationDetails);
            MobileTypography.Bind(confirmationPresenter.Root, MobileTypographyProfiles.Shared);
            downloadFailure = new DownloadFailureView(ContinueFailedDownload, () => CloseDownloadFailure());
            mobilePageShell.ModalLayer.Add(downloadFailure.Sheet.Root);
            mobilePageShell.ModalLayer.Add(confirmationPresenter.Root);
            shell.touchScrollBehavior = ScrollView.TouchScrollBehavior.Clamped;
            shell.contentViewport.RegisterCallback<GeometryChangedEvent>(OnLibraryViewportChanged);
            packageList.virtualizationMethod = CollectionVirtualizationMethod.DynamicHeight;
            ScrollView packageScroll = packageList.Q<ScrollView>();
            if (packageScroll != null)
            {
                packageScroll.verticalScrollerVisibility = ScrollerVisibility.AlwaysVisible;
                packageScroll.touchScrollBehavior = ScrollView.TouchScrollBehavior.Clamped;
                packageScroll.nestedInteractionKind = ScrollView.NestedInteractionKind.ForwardScrolling;
                packageScroll.contentViewport.RegisterCallback<GeometryChangedEvent>(evt =>
                {
                    if (evt.newRect.height > 0f)
                        packageScroll.contentContainer.style.minHeight = evt.newRect.height;
                });
            }
            // DynamicHeight uses this only until actual rows are measured. Match
            // the USS minimum instead of creating a screenful of 22px placeholders
            // (and install coordinators) before our larger cards finish layout.
            packageList.fixedItemHeight = 148f;
            typography = MobileTypography.Bind(shell, MobileTypographyProfiles.Content);
            typography.RegisterSubtree(backAction.Root);
            packageList.selectionType = SelectionType.None;
            packageList.makeItem = MakePackageRow;
            packageList.bindItem = BindPackageRow;
            packageList.unbindItem = UnbindPackageRow;
            packageList.destroyItem = DestroyPackageRow;
            searchFilter.RegisterValueChangedCallback(_ => ApplyLibraryQuery());
            languageFilter.RegisterValueChangedCallback(_ => ApplyLibraryQuery());
            generationFilter.RegisterValueChangedCallback(_ => ApplyLibraryQuery());
            installFilter.RegisterValueChangedCallback(_ => ApplyLibraryQuery());
            wifiOnlyToggle.RegisterValueChangedCallback(OnWifiOnlyChanged);
            ConfigureAccessibility(errorTitle, errorBody);
            ConfigureFilterChoices();
            ApplyLocalizedChrome();
        }

        private void OnLibraryViewportChanged(GeometryChangedEvent evt)
        {
            float viewportHeight = evt.newRect.height;
            if (!(viewportHeight > 0f))
                return;

            // UI Toolkit derives the touch range from content height minus the viewport.
            // Short content should have a zero range instead of permitting a negative offset.
            shell.contentContainer.style.minHeight = viewportHeight;
            UpdatePackageViewportHeight(viewportHeight);
        }

        private void UpdatePackageViewportHeight(float viewportHeight)
        {
            if (!(viewportHeight > 0f))
                return;

            // Leave room for browsing and batch actions while giving multiple rows
            // space to fit on tall screens. The inner list stays bounded for virtualization.
            float maximumHeight = displayedItems.Count > 1 ? 1040f : 420f;
            packageList.style.height = Mathf.Clamp(viewportHeight * 0.64f, 240f, maximumHeight);
        }

        private void ConfigureAccessibility(Label errorTitle, Label errorBody)
        {
            accessibility = new MobileAccessibilityPageBindings(pageRoot, "content");
            accessibility.Text("title", title, true);
            accessibility.Text("subtitle", subtitle);
            accessibility.Action("back", backAction);
            accessibility.Action("refresh", refreshAction);
            accessibility.Text("status", catalogStatus);
            accessibility.Text("empty", emptyState);
            accessibility.Text("error-title", errorTitle, true);
            accessibility.Text("error-body", errorBody);
            accessibility.Action("error-retry", errorRetryAction);
            accessibility.Action("error-home", errorHomeAction);
            accessibility.Action("clear-recommendation", clearLaunchAction);
            accessibility.Search("search", searchFilter);
            accessibility.Action("filters", filterAction);
            accessibility.Choice("language", languageFilter);
            accessibility.Choice("generation", generationFilter);
            accessibility.Choice("install-filter", installFilter);
            accessibility.Toggle("wifi-only", wifiOnlyToggle);
            accessibility.Text("selection-status", selectionSummaryLabel);
            accessibility.Action("select-filtered", selectFilteredAction);
            accessibility.Action("clear-selection", clearSelectionAction);
            accessibility.Action("download-selected", downloadSelectedAction);
            accessibility.Action("pause-queue", queuePauseAction);
            accessibility.Action("resume-queue", queueResumeAction);
            accessibility.Action("retry-queue", queueRetryAction);
            accessibility.Action("cancel-queue", queueCancelAction);
            accessibility.ListPosition("packages-position", packageList, () => title.text);
            accessibility.Navigation(primaryNavigation);
            MobileSheetPresenter confirmationSheet = confirmationPresenter.Sheet;
            accessibility.Sheet("confirmation", confirmationSheet, confirmationPresenter.TryCancel);
            accessibility.Text("body", confirmationSheet.Body);
            foreach (string field in DownloadConfirmationFields)
            {
                var row = downloadConfirmationFields[field];
                accessibility.Text(row.Root.name, row.Root, () => row.Caption.text + " · " + row.Value.text);
            }
            accessibility.ScrollPosition("confirmation-scroll", confirmationSheet.Scroll,
                () => confirmationSheet.Title.text);
            accessibility.Action("confirm", confirmationPresenter.Confirm);
            accessibility.Action("confirm-danger", confirmationPresenter.DangerConfirm);
            accessibility.Action("cancel", confirmationPresenter.Cancel);

            accessibility.Sheet("download-failure", downloadFailure.Sheet, CloseDownloadFailure);
            accessibility.Text("package", downloadFailure.PackageName);
            accessibility.Text("language", downloadFailure.Language);
            accessibility.Text("retained", downloadFailure.Retained);
            accessibility.Text("reason", downloadFailure.Reason);
            accessibility.Text("conditions", downloadFailure.Conditions);
            accessibility.ScrollPosition("download-failure-scroll", downloadFailure.Sheet.Scroll,
                () => downloadFailure.Sheet.Title.text);
            accessibility.Action("continue", downloadFailure.Retry);
            accessibility.Action("later", downloadFailure.Later);
        }

        private void Update()
        {
            if (destroyed || downloadPolicy == null || Time.unscaledTime < nextNetworkPollTime)
                return;
            nextNetworkPollTime = Time.unscaledTime + 1f;
            RefreshDownloadNetworkState();
        }

        private async void OnApplicationPause(bool paused)
        {
            if (!paused || destroyed)
                return;
            try
            {
                await SuspendAllOperationsAsync();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Content queue could not be suspended while the app paused: " + exception.Message);
            }
        }

        private async Task ReloadCatalogAsync()
        {
            int generation = ++loadGeneration;
            loadCancellation?.Cancel();
            loadCancellation?.Dispose();
            loadCancellation = new CancellationTokenSource();
            CancellationToken token = loadCancellation.Token;
            IsReady = false;
            catalogQueryAllowed = false;
            InitializationError = null;
            errorPresenter?.Hide();
            SetCatalogStatus(L("content.catalog.loading"), false);
            if (refreshAction != null)
                refreshAction.Allowed = false;

            if (catalogProvider == null || operationFactory == null)
            {
                ApplyCatalogFailure(
                    generation,
                    L("content.catalog.not_configured"),
                    PlayerUiErrorMapper.Create(PlayerUiErrorCode.ServiceUnavailable));
                return;
            }

            try
            {
                ContentPackageCatalogLoadResult result = await catalogProvider.LoadAsync(token);
                dispatcher.Post(() =>
                {
                    if (destroyed || generation != loadGeneration)
                        return;
                    if (result == null || !result.Succeeded)
                        ApplyCatalogFailure(generation, result?.ErrorMessage ?? "No catalog result was returned.",
                            PlayerUiErrorMapper.FromPackageCatalog(result,
                                downloadPolicy?.GetNetworkType() == ContentNetworkType.Offline));
                    else
                        ApplyCatalog(generation, result);
                });
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // A newer refresh or page destruction owns the UI now.
            }
            catch (Exception exception)
            {
                dispatcher.Post(() =>
                {
                    if (!destroyed && generation == loadGeneration)
                        ApplyCatalogFailure(generation, exception.Message);
                });
            }
        }

        private void ApplyCatalog(int generation, ContentPackageCatalogLoadResult result)
        {
            if (destroyed || generation != loadGeneration)
                return;
            LastAppliedThreadId = Environment.CurrentManagedThreadId;
            errorPresenter?.Hide();
            catalog = result.Catalog;
            catalogQueryAllowed = true;
            catalogUsedCache = result.UsedCachedCatalog;
            catalogHasCacheWarning = !string.IsNullOrWhiteSpace(result.WarningMessage);
            if (catalogHasCacheWarning)
                Debug.LogWarning("Content package catalog warning: " + result.WarningMessage);
            if (installQueue != null)
            {
                installQueue.Changed -= queueChanged;
                _ = installQueue.SuspendAsync();
            }
            CreateInstallQueue();
            removalResults.Clear();
            queueCompletionNotified = false;
            cellularConfirmationArmed = false;
            mobileBatchConsent = null;
            mobileAuthorizedPackages.Clear();
            pendingCellularPackageId = null;
            ClearOperations();
            rows.Clear();
            displayedItems.Clear();
            selectedPackageIds.RemoveWhere(id => catalog.Find(id) == null);
            if (installQueue.RestoredFromState)
            {
                foreach (string packageId in installQueue.SelectedPackageIds)
                    selectedPackageIds.Add(packageId);
            }
            notifiedFailures.Clear();
            ConfigureFilterChoices();
            ApplyRecommendedLaunch(ContentLaunchRequest.ConsumeRecommendation());
            ApplyLibraryQuery();
        }

        private void ApplyRecommendedLaunch(string packageId)
        {
            launchedRecommendationId = null;
            if (string.IsNullOrWhiteSpace(packageId))
            {
                RefreshLaunchBanner();
                return;
            }
            ContentPackageCatalogEntry entry = catalog.Find(packageId);
            if (entry == null || ContentPackageLibrary.IsCurrent(LookupInstalled(packageId), entry.Package))
            {
                RefreshLaunchBanner();
                return;
            }

            launchedRecommendationId = entry.Package.PackageId;
            selectedPackageIds.Add(launchedRecommendationId);
            SetRecommendedFilters(entry.Metadata);
            RefreshLaunchBanner();
        }

        private void SetRecommendedFilters(ContentPackageMetadata metadata)
        {
            int languageIndex = 0;
            if (string.Equals(metadata.ContentLanguageId, "en", StringComparison.OrdinalIgnoreCase))
                languageIndex = 1;
            else if (string.Equals(metadata.ContentLanguageId, "ja", StringComparison.OrdinalIgnoreCase))
                languageIndex = 2;
            else if (string.Equals(metadata.ContentLanguageId, "zh-cn", StringComparison.OrdinalIgnoreCase))
                languageIndex = 3;
            SetDropdownIndex(languageFilter, languageIndex);

            int generationIndex = 0;
            if (metadata.GenerationOrder.HasValue)
            {
                generationIndex = generationFilter.choices.FindIndex(value =>
                    string.Equals(
                        value,
                        metadata.GenerationOrder.Value.ToString(),
                        StringComparison.Ordinal));
            }
            SetDropdownIndex(generationFilter, Math.Max(0, generationIndex));
            SetDropdownIndex(installFilter, 0);
        }

        private void ApplyLibraryQuery(bool rebuild = true)
        {
            if (destroyed || !catalogQueryAllowed || catalog == null || packageList == null)
                return;
            try
            {
                library = ContentPackageLibrary.Project(
                    catalog,
                    LookupInstalled,
                    new ContentPackageLibraryQuery(
                        CurrentUiLanguageId(),
                        searchFilter?.value,
                        SelectedLanguage(),
                        SelectedGeneration(),
                        installFilter: SelectedInstallFilter()));
                displayedItems.Clear();
                displayedItems.AddRange(library.Items);
                rows.Clear();
                // Assigning a new source already refreshes and binds the ListView. Rebuilding
                // again here would immediately discard those idle coordinators and create them twice.
                if (!ReferenceEquals(packageList.itemsSource, displayedItems))
                    packageList.itemsSource = displayedItems;
                else if (rebuild)
                    packageList.Rebuild();
                else
                    packageList.RefreshItems();
                ScrollToLaunchedRecommendation();
                bool empty = displayedItems.Count == 0;
                emptyState.text = catalog.Packages.Count == 0
                    ? L("content.catalog.empty")
                    : L("content.filter.empty");
                emptyState.style.display = empty ? DisplayStyle.Flex : DisplayStyle.None;
                packageList.style.display = empty ? DisplayStyle.None : DisplayStyle.Flex;
                if (!empty)
                    UpdatePackageViewportHeight(shell.contentViewport.layout.height);
                IsReady = true;
                InitializationError = null;
                ApplyReadyCatalogStatus();
                RefreshSelectionUi();
                refreshAction.Allowed = true;
            }
            catch (Exception exception)
            {
                ApplyCatalogFailure(loadGeneration, exception.Message);
            }
        }

        private VisualElement MakePackageRow()
        {
            var row = new PackageRow(
                PrimaryClicked,
                PauseClicked,
                CancelClicked,
                RemoveClicked,
                packageId => ShowDownloadFailure(packageId),
                SelectionChanged);
            row.Root.userData = row;
            MobileTypography.Bind(row.Root, MobileTypographyProfiles.Content);
            return row.Root;
        }

        private void BindPackageRow(VisualElement element, int index)
        {
            if (destroyed || index < 0 || index >= displayedItems.Count)
                return;
            var row = (PackageRow)element.userData;
            ContentPackageLibraryItem item = displayedItems[index];
            string packageId = item.Package.PackageId;
            // Layout/text refresh can bind the same row again without an intervening unbind.
            // Its coordinator remains owned by this binding and must not be released/recreated.
            if (!string.Equals(row.Entry?.Package.PackageId, packageId, StringComparison.Ordinal))
                RemoveVisibleBinding(row);
            row.Bind(
                item.Entry,
                item.DisplayName,
                selectedPackageIds.Contains(item.Package.PackageId));
            BindPackageCover(row.Cover, item.Entry.Metadata);
            rows[packageId] = row;
            ContentPackageInstallCoordinator operation = EnsureOperation(packageId);
            RefreshInstalledState(row);
            ApplyOperation(packageId, operation.Current);
        }

        private void UnbindPackageRow(VisualElement element, int index)
        {
            if (!(element.userData is PackageRow row))
                return;
            RemoveVisibleBinding(row);
            row.Unbind();
        }

        private static void DestroyPackageRow(VisualElement element)
        {
            MobileTypography.Unbind(element, MobileTypographyProfiles.Content);
            if (!(element.userData is PackageRow row)) return;
            foreach (IDisposable semantic in row.Accessibility)
                semantic.Dispose();
            row.Cover.Dispose();
            row.Download.Dispose();
            row.Pause.Dispose();
            row.Remove.Dispose();
            row.Cancel.Dispose();
            row.FailureDetails.Dispose();
        }

        private void RemoveVisibleBinding(PackageRow row)
        {
            string packageId = row?.Entry?.Package.PackageId;
            if (packageId == null)
                return;
            if (rows.TryGetValue(packageId, out PackageRow current) && ReferenceEquals(current, row))
                rows.Remove(packageId);
            ReleaseIdleOperation(packageId);
        }

        private void BindPackageCover(PackageCover cover, ContentPackageMetadata metadata)
        {
            UniversalCatalog localCatalog = ApplicationServices.Catalog?.Catalog;
            if (localCatalog == null || !ApplicationServices.HasContentImages ||
                string.IsNullOrWhiteSpace(metadata?.GameId) || string.IsNullOrWhiteSpace(metadata.SetId) ||
                string.IsNullOrWhiteSpace(metadata.ContentLanguageId))
            {
                cover.Unbind();
                return;
            }

            SetDefinition set = localCatalog.Sets.Values.FirstOrDefault(candidate =>
                string.Equals(candidate.GameId, metadata.GameId, StringComparison.OrdinalIgnoreCase) &&
                (string.Equals(candidate.Id, metadata.SetId, StringComparison.OrdinalIgnoreCase) ||
                 candidate.Id.EndsWith(":" + metadata.SetId, StringComparison.OrdinalIgnoreCase)));
            PrintingDefinition printing = set == null ? null : localCatalog.GetPrintings(set.Id, metadata.ContentLanguageId)
                .FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate.ImageRelativePath));
            if (printing != null)
                packageCoverCache ??= new CardTextureCache(ApplicationServices.Images, 12);
            cover.Bind(packageCoverCache, printing);
        }

        private ContentPackageInstallCoordinator EnsureOperation(string packageId)
        {
            if (operations.TryGetValue(packageId, out ContentPackageInstallCoordinator existing))
                return existing;
            if (catalog?.Find(packageId) == null)
                throw new KeyNotFoundException("Content package is not in the active catalog: " + packageId);
            ContentPackageInstallCoordinator operation = operationFactory.Create(catalog, packageId);
            operation.CanStartTransfer = () => CanStartPackageTransfer(packageId, operation);
            var bridge = new ContentPackageOperationUiBridge(operation, dispatcher);
            bridge.Changed += snapshot => ApplyOperation(packageId, snapshot);
            bridge.FailureReported += ReportFailure;
            operations.Add(packageId, operation);
            bridges.Add(packageId, bridge);
            return operation;
        }

        private void ReleaseIdleOperation(string packageId)
        {
            if (rows.ContainsKey(packageId) || removingPackageIds.Contains(packageId) ||
                !operations.TryGetValue(packageId, out ContentPackageInstallCoordinator operation))
                return;
            ContentPackageOperationState state = operation.Current.State;
            if (state == ContentPackageOperationState.Planning ||
                state == ContentPackageOperationState.Downloading ||
                state == ContentPackageOperationState.Installing ||
                state == ContentPackageOperationState.Paused ||
                state == ContentPackageOperationState.Failed)
                return;
            if (bridges.TryGetValue(packageId, out ContentPackageOperationUiBridge bridge))
                bridge.Dispose();
            bridges.Remove(packageId);
            operations.Remove(packageId);
        }

        private void ConfigureFilterChoices()
        {
            if (languageFilter == null || generationFilter == null || installFilter == null)
                return;
            int languageIndex = Math.Max(0, languageFilter.index);
            int generationIndex = Math.Max(0, generationFilter.index);
            int installIndex = Math.Max(0, installFilter.index);
            languageFilter.choices = new List<string>
            {
                L("content.filter.all"),
                L("content.filter.language.en"),
                L("content.filter.language.ja"),
                L("content.filter.language.zh-cn")
            };
            var generations = new List<string> { L("content.filter.all") };
            if (catalog != null)
                generations.AddRange(catalog.Packages
                    .Where(value => value.Metadata.GenerationOrder.HasValue)
                    .Select(value => value.Metadata.GenerationOrder.Value)
                    .Distinct()
                    .OrderBy(value => value)
                    .Select(value => value.ToString()));
            generationFilter.choices = generations;
            installFilter.choices = new List<string>
            {
                L("content.filter.all"),
                L("content.filter.installed"),
                L("content.filter.not_installed"),
                L("content.filter.update")
            };
            SetDropdownIndex(languageFilter, languageIndex);
            SetDropdownIndex(generationFilter, generationIndex);
            SetDropdownIndex(installFilter, installIndex);
        }

        private static void SetDropdownIndex(DropdownField field, int index)
        {
            int safeIndex = Mathf.Clamp(index, 0, Math.Max(0, field.choices.Count - 1));
            field.index = safeIndex;
            field.SetValueWithoutNotify(field.choices.Count == 0 ? string.Empty : field.choices[safeIndex]);
        }

        private string SelectedLanguage()
        {
            switch (languageFilter?.index ?? 0)
            {
                case 1: return "en";
                case 2: return "ja";
                case 3: return "zh-cn";
                default: return null;
            }
        }

        private int? SelectedGeneration()
        {
            if (generationFilter == null || generationFilter.index <= 0)
                return null;
            return int.TryParse(generationFilter.value, out int generation) ? generation : (int?)null;
        }

        private ContentPackageInstallFilter SelectedInstallFilter()
        {
            switch (installFilter?.index ?? 0)
            {
                case 1: return ContentPackageInstallFilter.Installed;
                case 2: return ContentPackageInstallFilter.NotInstalled;
                case 3: return ContentPackageInstallFilter.UpdateAvailable;
                default: return ContentPackageInstallFilter.All;
            }
        }

        private static string CurrentUiLanguageId()
        {
            string code = LocalizationSettings.SelectedLocale?.Identifier.Code?.ToLowerInvariant();
            if (code != null && code.StartsWith("zh", StringComparison.Ordinal))
                return "zh-cn";
            if (code != null && code.StartsWith("ja", StringComparison.Ordinal))
                return "ja";
            return "en";
        }

        private void SelectionChanged(string packageId, bool selected)
        {
            if (string.IsNullOrWhiteSpace(packageId))
                return;
            if (selected)
                selectedPackageIds.Add(packageId);
            else
                selectedPackageIds.Remove(packageId);
            cellularConfirmationArmed = false;
            UIFeedbackService.Play(FeedbackCue.ButtonClick);
            RefreshSelectionUi();
        }

        private void RefreshSelectionUi()
        {
            if (catalog == null || selectionSummaryLabel == null)
                return;
            selectedPackageIds.RemoveWhere(id => catalog.Find(id) == null);
            selectionSummary = selectedPackageIds.Count == 0
                ? null
                : ContentPackageLibrary.SummarizeSelection(
                    catalog, selectedPackageIds, LookupInstalled);
            string selectionText = selectionSummary == null
                ? L("content.selection.none")
                : string.Format(
                    L("content.selection.summary"),
                    selectionSummary.SelectedCount,
                    selectionSummary.DependencyCount,
                    FormatBytes(selectionSummary.DownloadBytes),
                    FormatBytes(selectionSummary.InstalledBytes));
            downloadPreflight = downloadPolicy?.Evaluate(selectionSummary);
            if (downloadPreflight != null && selectionSummary != null)
                selectionText += "\n" + DescribePreflight(downloadPreflight);
            if (queueSnapshot != null && queueSnapshot.Items.Count > 0)
            {
                selectionText += "\n" + string.Format(
                    L("content.queue.summary"),
                    queueSnapshot.QueuedCount,
                    queueSnapshot.RunningCount,
                    queueSnapshot.SucceededCount,
                    queueSnapshot.FailedCount);
            }
            if (!string.IsNullOrWhiteSpace(installQueue?.PersistenceWarning))
                selectionText += "\n" + L("content.queue.restore_warning");
            selectionSummaryLabel.text = selectionText;

            ConfigureGlobalAction(selectFilteredAction, displayedItems.Count > 0);
            ConfigureGlobalAction(clearSelectionAction, selectedPackageIds.Count > 0);
            bool canAttemptDownload = (downloadPreflight?.CanStart == true ||
                                       downloadPreflight?.Status == ContentDownloadPreflightStatus.CellularConfirmationRequired) &&
                                      selectionSummary != null && !removingPackageIds.Overlaps(selectionSummary.PackageIds);
            downloadSelectedAction.SetLabel(L(cellularConfirmationArmed
                ? "content.action.confirm_cellular"
                : "content.action.download_selected"));
            ConfigureGlobalAction(downloadSelectedAction, canAttemptDownload);
            ContentPackageSelectionSummary retrySummary = SummarizeQueueRetry(FailedQueuePackageIds());
            ContentDownloadPreflightResult retryPreflight = retrySummary == null ? null : downloadPolicy?.Evaluate(retrySummary);
            bool canRetry = retryPreflight?.CanStart == true ||
                            retryPreflight?.Status == ContentDownloadPreflightStatus.CellularConfirmationRequired;
            ContentPackageSelectionSummary pending = PendingQueueSelection(queueSnapshot);
            ContentDownloadPreflightResult resume = pending == null ? null : downloadPolicy?.Evaluate(pending);
            ConfigureQueueActions(
                queueSnapshot?.RunningCount > 0,
                resume?.CanStart == true || resume?.Status == ContentDownloadPreflightStatus.CellularConfirmationRequired,
                canRetry,
                queueSnapshot != null && queueSnapshot.Items.Count > 0 && !queueSnapshot.IsComplete);
            if (downloadFailure?.Sheet.IsVisible == true)
                RefreshDownloadFailure();

            foreach (VisualElement element in packageList
                         .Query<VisualElement>(className: "content-package-row").ToList())
            {
                if (!(element.userData is PackageRow row) || row.Entry == null)
                    continue;
                bool selected = selectedPackageIds.Contains(row.Entry.Package.PackageId);
                row.Selection.SetValueWithoutNotify(selected);
                row.Root.EnableInClassList("is-selected", selected);
            }
        }

        private string[] FailedQueuePackageIds()
        {
            return queueSnapshot?.Items.Where(item => item.State == ContentPackageQueueItemState.Failed)
                .Select(item => item.PackageId).ToArray() ?? Array.Empty<string>();
        }

        private ContentPackageSelectionSummary SummarizeQueueRetry(string[] failedIds)
        {
            if (catalog == null || failedIds.Length == 0)
                return null;
            ContentPackageSelectionSummary summary = ContentPackageLibrary.SummarizeSelection(catalog, failedIds, LookupInstalled);
            return removingPackageIds.Overlaps(summary.PackageIds) ? null : summary;
        }

        public bool ShowDownloadFailure(string packageId)
        {
            if (downloadFailure == null || confirmationPresenter?.IsVisible == true ||
                !TryReadDownloadFailure(packageId, out ContentPackageCatalogEntry entry, out _, out _))
                return false;
            downloadFailurePackageId = packageId;
            BindPackageCover(downloadFailure.Cover, entry.Metadata);
            RefreshDownloadFailure();
            downloadFailure.Sheet.Show(L("content.failure.title"));
            downloadFailure.Sheet.Root.schedule.Execute(() =>
            {
                if (!destroyed && downloadFailure?.Sheet.IsVisible == true && downloadFailurePackageId == packageId)
                    MobileAccessibility.RequestFocus("content/download-failure/title");
            }).StartingIn(32);
            return true;
        }

        private bool TryReadDownloadFailure(
            string packageId,
            out ContentPackageCatalogEntry entry,
            out ContentPackageOperationSnapshot snapshot,
            out bool queued)
        {
            entry = packageId == null ? null : catalog?.Find(packageId);
            snapshot = null;
            queued = false;
            if (destroyed || entry == null || !operations.TryGetValue(packageId, out ContentPackageInstallCoordinator operation))
                return false;
            snapshot = operation.Current;
            ContentPackageQueueItemSnapshot queueItem = queueSnapshot?.Items.FirstOrDefault(item => item.PackageId == packageId);
            queued = queueItem?.State == ContentPackageQueueItemState.Failed;
            return IsDownloadFailure(snapshot, queueItem);
        }

        private static bool IsDownloadFailure(ContentPackageOperationSnapshot snapshot, ContentPackageQueueItemSnapshot queueItem) =>
            snapshot.State == ContentPackageOperationState.Failed || snapshot.State == ContentPackageOperationState.Blocked ||
            (snapshot.State == ContentPackageOperationState.Idle && queueItem?.State == ContentPackageQueueItemState.Failed);

        private void RefreshDownloadFailure()
        {
            if (!TryReadDownloadFailure(downloadFailurePackageId, out ContentPackageCatalogEntry entry,
                    out ContentPackageOperationSnapshot snapshot, out bool queued))
            {
                CloseDownloadFailure();
                return;
            }

            downloadFailure.Sheet.Title.text = L("content.failure.title");
            downloadFailure.PackageName.text = entry.Metadata.GetDisplayName(CurrentUiLanguageId(), entry.Package.PackageId);
            string language = entry.Metadata.ContentLanguageId;
            string languageKey = language == null ? null : "content.filter.language." + language.ToLowerInvariant();
            downloadFailure.Language.text = languageKey != null && EnglishFallbacks.ContainsKey(languageKey)
                ? L(languageKey) : language;
            long totalBytes = Math.Max(0, entry.Package.DownloadBytes);
            long bytes = Math.Min(totalBytes, Math.Max(0, snapshot.Download?.DownloadedBytes ?? 0));
            float progress = totalBytes > 0 ? (float)bytes * 100f / totalBytes : 0f;
            downloadFailure.Progress.value = progress;
            downloadFailure.Progress.title = Mathf.RoundToInt(progress) + "%";
            downloadFailure.Retained.text = bytes > 0
                ? string.Format(L("content.failure.retained"), FormatBytes(bytes), FormatBytes(totalBytes))
                : L("content.failure.restart");
            downloadFailure.Reason.text = queued && snapshot.State == ContentPackageOperationState.Idle
                ? L("content.failure.dependency") : DownloadFailureReason(snapshot);
            ContentDownloadPreflightResult preflight = FailurePreflight(entry.Package.PackageId, queued, out _);
            downloadFailure.Conditions.text = preflight == null ? string.Empty : DescribePreflight(preflight);
            downloadFailure.Retry.SetLabel(L(bytes > 0 ? "content.action.resume" : "content.action.retry"));
            bool canRetry = CanConfirmRetry(preflight);
            downloadFailure.Retry.SetEnabled(canRetry);
            downloadFailure.Retry.Root.EnableInClassList("is-disabled", !canRetry);
            downloadFailure.Later.SetLabel(L("content.failure.later"));
        }

        private ContentDownloadPreflightResult FailurePreflight(string packageId, bool queued, out string[] failedIds)
        {
            ContentPackageSelectionSummary summary = ContentPackageLibrary.SummarizeSelection(catalog, new[] { packageId }, LookupInstalled);
            failedIds = queued ? FailedQueuePackageIds().Intersect(summary.PackageIds, StringComparer.Ordinal).ToArray()
                : Array.Empty<string>();
            if (queued)
                summary = SummarizeQueueRetry(failedIds);
            return summary == null || removingPackageIds.Overlaps(summary.PackageIds) ? null : downloadPolicy?.Evaluate(summary);
        }

        private static bool CanConfirmRetry(ContentDownloadPreflightResult result) => result?.CanStart == true ||
            result?.Status == ContentDownloadPreflightStatus.CellularConfirmationRequired;

        private string DownloadFailureReason(ContentPackageOperationSnapshot snapshot) =>
            snapshot.FailureStage == ContentPackageOperationFailureStage.Download
                ? L("content.failure.transfer") : PlayerUiErrorText.Body(ErrorFor(snapshot));

        private void ContinueFailedDownload()
        {
            string packageId = downloadFailurePackageId;
            if (!TryReadDownloadFailure(packageId, out _, out _, out bool queued))
            {
                CloseDownloadFailure();
                return;
            }
            ContentDownloadPreflightResult preflight = FailurePreflight(packageId, queued, out string[] failedIds);
            if (!CanConfirmRetry(preflight))
            {
                RefreshDownloadFailure();
                return;
            }

            CloseDownloadFailure();
            if (queued)
                RetryQueuePackages(failedIds);
            else if (preflight.CanStart)
                StartConfirmedPackage(packageId, false);
            else
                RequestPackageDownloadConfirmation(packageId);
        }

        private bool CloseDownloadFailure()
        {
            if (downloadFailure?.Sheet.IsVisible != true)
                return false;
            string packageId = downloadFailurePackageId;
            downloadFailurePackageId = null;
            downloadFailure.Cover.Unbind();
            downloadFailure.Sheet.HideImmediately();
            int displayedIndex = displayedItems.FindIndex(item => item.Package.PackageId == packageId);
            if (!rows.ContainsKey(packageId) && displayedIndex >= 0)
                packageList.ScrollToItem(displayedIndex);
            packageList.schedule.Execute(() =>
            {
                if (destroyed || downloadFailure?.Sheet.IsVisible == true || confirmationPresenter?.IsVisible == true)
                    return;
                if (rows.TryGetValue(packageId, out PackageRow row) && row.FailureDetails.IsAvailable)
                {
                    row.FailureDetails.Root.Focus();
                    MobileAccessibility.RequestFocus("content/packages/failure-details/" + packageId);
                    return;
                }
                MobileAccessibility.RequestFocus("content/packages-position");
            }).StartingIn(32);
            return true;
        }

        private bool PrepareBatchDownload()
        {
            if (downloadPolicy == null || selectionSummary == null || removingPackageIds.Overlaps(selectionSummary.PackageIds))
                return false;
            ContentDownloadPreflightResult result = downloadPolicy.Evaluate(
                selectionSummary,
                cellularConfirmationArmed);
            downloadPreflight = result;
            if (result.Status == ContentDownloadPreflightStatus.CellularConfirmationRequired &&
                !cellularConfirmationArmed)
            {
                cellularConfirmationArmed = true;
                UIFeedbackService.Play(FeedbackCue.Confirm);
                RefreshSelectionUi();
                return false;
            }
            if (!result.CanStart)
            {
                UIFeedbackService.Play(result.Status == ContentDownloadPreflightStatus.WaitingForWifi
                    ? FeedbackCue.Confirm
                    : FeedbackCue.Error);
                RefreshSelectionUi();
                return false;
            }
            return true;
        }

        private void RequestSelectedDownloadConfirmation()
        {
            if (confirmationPresenter == null || confirmationPresenter.IsVisible ||
                downloadPolicy == null || selectionSummary == null)
                return;
            ContentDownloadPreflightResult result = downloadPolicy.Evaluate(selectionSummary, true);
            downloadPreflight = result;
            if (!result.CanStart)
            {
                UIFeedbackService.Play(result.Status == ContentDownloadPreflightStatus.WaitingForWifi
                    ? FeedbackCue.Confirm
                    : FeedbackCue.Error);
                RefreshSelectionUi();
                return;
            }
            ShowDownloadConfirmation(selectionSummary, result, selectedPackageIds,
                () =>
                {
                    cellularConfirmationArmed = result.NetworkType == ContentNetworkType.MobileData;
                    if (StartSelectedPackages())
                        RefreshSelectionUi();
                });
            UIFeedbackService.Play(FeedbackCue.Confirm);
        }

        private void RequestPackageDownloadConfirmation(string packageId)
        {
            ContentPackageCatalogEntry entry = catalog?.Find(packageId);
            if (confirmationPresenter == null || confirmationPresenter.IsVisible ||
                downloadPolicy == null || entry == null)
                return;
            ContentPackageSelectionSummary summary = ContentPackageLibrary.SummarizeSelection(
                catalog,
                new[] { packageId },
                LookupInstalled);
            if (removingPackageIds.Overlaps(summary.PackageIds)) return;
            ContentDownloadPreflightResult result = downloadPolicy.Evaluate(summary, true);
            if (!result.CanStart)
            {
                ShowPackagePreflight(packageId, result);
                UIFeedbackService.Play(result.Status == ContentDownloadPreflightStatus.WaitingForWifi
                    ? FeedbackCue.Confirm
                    : FeedbackCue.Error);
                return;
            }
            ShowDownloadConfirmation(summary, result, new[] { packageId },
                () => StartConfirmedPackage(packageId, result.NetworkType == ContentNetworkType.MobileData));
            UIFeedbackService.Play(FeedbackCue.Confirm);
        }

        private void ShowDownloadConfirmation(
            ContentPackageSelectionSummary summary,
            ContentDownloadPreflightResult result,
            IEnumerable<string> selectedIds,
            Action confirm)
        {
            ContentPackageCatalogEntry[] selected = selectedIds.Select(catalog.Find)
                .Where(entry => entry != null)
                .OrderBy(entry => entry.Package.PackageId, StringComparer.Ordinal).ToArray();
            string packs = selected.Length > 0 && selected.Length <= 3
                ? string.Join(" / ", selected.Select(entry =>
                    entry.Metadata.GetDisplayName(CurrentUiLanguageId(), entry.Package.PackageId)))
                : summary.SelectedCount.ToString();
            string languages = string.Join(", ", selected
                .Select(entry => entry.Metadata.ContentLanguageId)
                .Where(language => !string.IsNullOrWhiteSpace(language))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(language => language, StringComparer.OrdinalIgnoreCase)
                .Select(language =>
                {
                    string key = "content.filter.language." + language.ToLowerInvariant();
                    return EnglishFallbacks.ContainsKey(key) ? L(key) : language;
                }));

            SetDownloadConfirmationField("pack", packs);
            SetDownloadConfirmationField("language", languages);
            SetDownloadConfirmationField("dependencies", summary.DependencyCount > 0
                ? summary.DependencyCount.ToString()
                : string.Empty);
            SetDownloadConfirmationField("size", FormatBytes(summary.DownloadBytes));
            SetDownloadConfirmationField("installed", FormatBytes(summary.InstalledBytes));
            SetDownloadConfirmationField("available", FormatBytes(result.AvailableBytes));
            SetDownloadConfirmationField("required", FormatBytes(result.RequiredBytes));
            SetDownloadConfirmationField("network", NetworkName(result.NetworkType));
            downloadPreviewCaption.text = L("content.confirm.download.selected");
            downloadPreviewName.text = packs;
            BindPackageCover(downloadPreviewCover, selected.FirstOrDefault()?.Metadata);
            downloadPreview.AddToClassList("is-visible");

            downloadConfirmationDetails.AddToClassList("is-visible");
            confirmationPresenter.Root.AddToClassList("is-download-confirmation");
            confirmationPresenter.Show(
                L("content.confirm.download.title"),
                result.NetworkType == ContentNetworkType.MobileData
                    ? string.Format(L("content.preflight.cellular_confirmation"), FormatBytes(result.DownloadBytes))
                    : string.Empty,
                L("content.action.confirm_download"),
                L("content.action.cancel_confirmation"),
                () =>
                {
                    ClearDownloadPreview();
                    confirm();
                },
                onCancelled: ClearDownloadPreview,
                destructive: false);
        }

        private void ClearDownloadPreview()
        {
            downloadPreview.RemoveFromClassList("is-visible");
            downloadPreviewCover.Unbind();
        }

        private void SetDownloadConfirmationField(string field, string value)
        {
            var row = downloadConfirmationFields[field];
            row.Caption.text = L(field == "language"
                ? "content.filter.language"
                : "content.confirm.download.field." + field);
            row.Value.text = value;
            row.Root.EnableInClassList("is-empty", string.IsNullOrWhiteSpace(value));
        }

        private bool PreparePackageDownload(string packageId)
        {
            if (downloadPolicy == null || catalog?.Find(packageId) == null)
                return false;
            ContentPackageSelectionSummary summary = ContentPackageLibrary.SummarizeSelection(
                catalog,
                new[] { packageId },
                LookupInstalled);
            if (removingPackageIds.Overlaps(summary.PackageIds)) return false;
            bool confirmed = mobileAuthorizedPackages.Contains(packageId) ||
                             string.Equals(
                                 pendingCellularPackageId,
                                 packageId,
                                 StringComparison.Ordinal);
            ContentDownloadPreflightResult result = downloadPolicy.Evaluate(summary, confirmed);
            if (result.Status == ContentDownloadPreflightStatus.CellularConfirmationRequired &&
                !confirmed)
            {
                pendingCellularPackageId = packageId;
                ShowPackagePreflight(packageId, result);
                UIFeedbackService.Play(FeedbackCue.Confirm);
                return false;
            }
            if (!result.CanStart)
            {
                ShowPackagePreflight(packageId, result);
                UIFeedbackService.Play(result.Status == ContentDownloadPreflightStatus.WaitingForWifi
                    ? FeedbackCue.Confirm
                    : FeedbackCue.Error);
                return false;
            }
            pendingCellularPackageId = null;
            if (result.NetworkType == ContentNetworkType.MobileData)
                mobileAuthorizedPackages.Add(packageId);
            else
                mobileAuthorizedPackages.Remove(packageId);
            return true;
        }

        private void ShowPackagePreflight(
            string packageId,
            ContentDownloadPreflightResult result)
        {
            if (!rows.TryGetValue(packageId, out PackageRow row))
                return;
            row.Status.text = DescribePreflight(result);
            bool error = result.Status == ContentDownloadPreflightStatus.InsufficientSpace ||
                         result.Status == ContentDownloadPreflightStatus.StorageUnavailable ||
                         result.Status == ContentDownloadPreflightStatus.NetworkUnavailable ||
                         result.Status == ContentDownloadPreflightStatus.Offline;
            row.Status.EnableInClassList("is-error", error);
            AnimateRow(row, error);
        }

        private bool CanStartPackageTransfer(string packageId, ContentPackageInstallCoordinator operation)
        {
            if (destroyed || downloadPolicy == null || !operations.TryGetValue(packageId, out var active) ||
                !ReferenceEquals(active, operation))
                return false;

            ContentNetworkType current = downloadPolicy.GetNetworkType();
            ContentPackageInstallQueue queue = installQueue;
            // UI snapshots are posted asynchronously. Use the queue that owns this attempt.
            bool queued = queue?.Current.Items.Any(item => item.PackageId == packageId &&
                item.State == ContentPackageQueueItemState.Running) == true;
            if (!queued)
                return !ShouldPausePackageForNetwork(packageId, current);
            if (!ShouldPauseBatchForNetwork(current) &&
                (current != ContentNetworkType.MobileData || mobileBatchConsent.PackageIds.Contains(packageId)))
                return true;

            // Stop dispatching dependents too. The queue awaits this operation, so do not await it here.
            _ = queue.PauseAsync();
            return false;
        }

        private bool ShouldPauseBatchForNetwork(ContentNetworkType networkType)
        {
            if (networkType == ContentNetworkType.Offline ||
                networkType == ContentNetworkType.Unknown)
                return true;
            if (networkType != ContentNetworkType.MobileData)
                return false;
            if (mobileBatchConsent == null)
                return true;
            return downloadPolicy.Current.WifiOnlyForLargeDownloads &&
                   mobileBatchConsent.DownloadBytes >=
                   downloadPolicy.LargeDownloadThresholdBytes;
        }

        private bool ShouldPausePackageForNetwork(
            string packageId,
            ContentNetworkType networkType)
        {
            if (networkType == ContentNetworkType.Offline ||
                networkType == ContentNetworkType.Unknown)
                return true;
            if (networkType != ContentNetworkType.MobileData)
                return false;
            if (!mobileAuthorizedPackages.Contains(packageId))
                return true;
            ContentPackageSelectionSummary summary = ContentPackageLibrary.SummarizeSelection(
                catalog,
                new[] { packageId },
                LookupInstalled);
            return downloadPolicy.Current.WifiOnlyForLargeDownloads &&
                   summary.DownloadBytes >= downloadPolicy.LargeDownloadThresholdBytes;
        }

        private string DescribePreflight(ContentDownloadPreflightResult result)
        {
            switch (result.Status)
            {
                case ContentDownloadPreflightStatus.Ready:
                    return string.Format(
                        L("content.preflight.ready"),
                        FormatBytes(result.AvailableBytes),
                        FormatBytes(result.RequiredBytes),
                        NetworkName(result.NetworkType));
                case ContentDownloadPreflightStatus.AlreadyCurrent:
                    return L("content.preflight.current");
                case ContentDownloadPreflightStatus.Offline:
                    return L("content.preflight.offline");
                case ContentDownloadPreflightStatus.WaitingForWifi:
                    return string.Format(
                        L("content.preflight.waiting_wifi"),
                        FormatBytes(result.DownloadBytes));
                case ContentDownloadPreflightStatus.CellularConfirmationRequired:
                    return string.Format(
                        L("content.preflight.cellular_confirmation"),
                        FormatBytes(result.DownloadBytes));
                case ContentDownloadPreflightStatus.InsufficientSpace:
                    return string.Format(
                        L("content.preflight.insufficient_space"),
                        FormatBytes(result.AvailableBytes),
                        FormatBytes(result.RequiredBytes));
                case ContentDownloadPreflightStatus.StorageUnavailable:
                    return L("content.preflight.storage_unavailable");
                case ContentDownloadPreflightStatus.NetworkUnavailable:
                    return L("content.preflight.network_unavailable");
                default:
                    return L("content.selection.none");
            }
        }

        private string NetworkName(ContentNetworkType networkType)
        {
            switch (networkType)
            {
                case ContentNetworkType.WifiOrEthernet: return L("content.network.wifi");
                case ContentNetworkType.MobileData: return L("content.network.mobile");
                case ContentNetworkType.Offline: return L("content.network.offline");
                default: return L("content.network.unknown");
            }
        }

        private void OnWifiOnlyChanged(ChangeEvent<bool> evt)
        {
            if (bindingWifiOnly || downloadPolicy == null)
                return;
            try
            {
                downloadPolicy.SetWifiOnlyForLargeDownloads(evt.newValue);
                cellularConfirmationArmed = false;
                mobileBatchConsent = null;
                mobileAuthorizedPackages.Clear();
                UIFeedbackService.Play(FeedbackCue.ButtonClick);
                RefreshSelectionUi();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Content download preference could not be saved: " + exception.Message);
                ApplyDownloadPreferences(downloadPolicy.Current);
                UIFeedbackService.Play(FeedbackCue.Error);
            }
        }

        private void OnDownloadPreferencesChanged(ContentDownloadPreferences preferences)
        {
            ApplyDownloadPreferences(preferences);
            cellularConfirmationArmed = false;
            mobileBatchConsent = null;
            mobileAuthorizedPackages.Clear();
            RefreshSelectionUi();
        }

        private void ApplyDownloadPreferences(ContentDownloadPreferences preferences)
        {
            if (wifiOnlyToggle == null || preferences == null)
                return;
            bindingWifiOnly = true;
            wifiOnlyToggle.SetValueWithoutNotify(preferences.WifiOnlyForLargeDownloads);
            bindingWifiOnly = false;
        }

        private static void ConfigureGlobalAction(MobileActionControl action, bool allowed)
        {
            if (action == null)
                return;
            action.Allowed = allowed;
            KeepRenderNodeStable(action);
        }

        private void ConfigureQueueActions(bool pause, bool resume, bool retry, bool cancel)
        {
            ConfigureQueueSlot(queuePauseAction, pause);
            ConfigureQueueSlot(queueResumeAction, resume);
            ConfigureQueueSlot(queueRetryAction, retry);
            ConfigureQueueSlot(queueCancelAction, cancel);
            queueActions.EnableInClassList("has-actions", pause || resume || retry || cancel);
        }

        private static void ConfigureQueueSlot(MobileActionControl action, bool available)
        {
            ConfigureGlobalAction(action, available);
            action.Root.parent.EnableInClassList("is-visible", available);
        }

        private void CreateInstallQueue()
        {
            var queue = new ContentPackageInstallQueue(
                catalog, operationFactory, ContentPackageInstallQueue.DefaultMaximumConcurrentDownloads,
                queueStateStore, EnsureOperation);
            installQueue = queue;
            queueChanged = snapshot => dispatcher.Post(() =>
            {
                if (!destroyed && ReferenceEquals(installQueue, queue))
                    ApplyQueueSnapshot(snapshot);
            });
            queue.Changed += queueChanged;
            queueSnapshot = queue.Current;
        }

        private void ApplyQueueSnapshot(ContentPackageQueueSnapshot snapshot)
        {
            queueSnapshot = snapshot;
            RefreshSelectionUi();
            foreach (KeyValuePair<string, ContentPackageInstallCoordinator> pair in operations)
            {
                if (rows.ContainsKey(pair.Key))
                    ApplyOperation(pair.Key, pair.Value.Current);
            }
            if (snapshot == null || !snapshot.IsComplete || queueCompletionNotified)
                return;
            queueCompletionNotified = true;
            cellularConfirmationArmed = false;
            mobileBatchConsent = null;
            if (snapshot.FailedCount == 0)
            {
                UIFeedbackService.Play(FeedbackCue.DownloadComplete, true);
                ReloadLocalCatalog();
                ApplyLibraryQuery();
            }
            else
            {
                UIFeedbackService.Play(FeedbackCue.Error);
            }
        }

        private void ApplyCatalogFailure(int generation, string message, PlayerUiError playerError = null)
        {
            if (destroyed || generation != loadGeneration)
                return;
            LastAppliedThreadId = Environment.CurrentManagedThreadId;
            catalogUsedCache = false;
            catalogHasCacheWarning = false;
            InitializationError = string.IsNullOrWhiteSpace(message)
                ? "Content catalog is unavailable."
                : message.Trim();
            IsReady = false;
            catalogQueryAllowed = false;
            catalog = null;
            library = null;
            downloadPreflight = null;
            launchedRecommendationId = null;
            RefreshLaunchBanner();
            if (installQueue != null)
            {
                installQueue.Changed -= queueChanged;
                _ = installQueue.SuspendAsync();
            }
            installQueue = null;
            queueSnapshot = null;
            queueCompletionNotified = false;
            cellularConfirmationArmed = false;
            mobileBatchConsent = null;
            mobileAuthorizedPackages.Clear();
            pendingCellularPackageId = null;
            selectedPackageIds.Clear();
            selectionSummary = null;
            if (selectionSummaryLabel != null)
                selectionSummaryLabel.text = L("content.selection.none");
            ConfigureGlobalAction(selectFilteredAction, false);
            ConfigureGlobalAction(clearSelectionAction, false);
            ConfigureGlobalAction(downloadSelectedAction, false);
            ConfigureQueueActions(false, false, false, false);
            emptyState.style.display = DisplayStyle.Flex;
            PlayerUiError safeError = playerError ?? PlayerUiErrorMapper.FromDetail(
                InitializationError,
                downloadPolicy?.GetNetworkType() == ContentNetworkType.Offline);
            if (packageList != null)
            {
                displayedItems.Clear();
                rows.Clear();
                packageList.itemsSource = displayedItems;
                packageList.Rebuild();
                packageList.style.display = DisplayStyle.None;
            }
            errorPresenter?.Show(safeError);
            RefreshCatalogErrorText(safeError);
            if (refreshAction != null)
                refreshAction.Allowed = safeError.Supports(PlayerUiErrorAction.Retry);
        }

        private void ApplyOperation(string packageId, ContentPackageOperationSnapshot snapshot)
        {
            if (destroyed)
                return;
            if (snapshot.State == ContentPackageOperationState.Succeeded ||
                snapshot.State == ContentPackageOperationState.AlreadyCurrent ||
                snapshot.State == ContentPackageOperationState.Cancelled ||
                snapshot.State == ContentPackageOperationState.Failed ||
                snapshot.State == ContentPackageOperationState.Blocked)
            {
                mobileAuthorizedPackages.Remove(packageId);
                if (string.Equals(pendingCellularPackageId, packageId, StringComparison.Ordinal))
                    pendingCellularPackageId = null;
            }
            if (!rows.TryGetValue(packageId, out PackageRow row))
            {
                if (snapshot.State == ContentPackageOperationState.Succeeded)
                {
                    UIFeedbackService.Play(FeedbackCue.DownloadComplete, true);
                    ReloadLocalCatalog();
                }
                ReleaseIdleOperation(packageId);
                return;
            }
            LastAppliedThreadId = Environment.CurrentManagedThreadId;
            ContentPackageItemPresentation item = ContentPackageItemPresentation.Create(row.Entry, snapshot);
            ContentPackageOperationState? previous = row.LastState;
            row.LastState = snapshot.State;

            string packageIdentity = string.IsNullOrWhiteSpace(row.Entry.Metadata.SetCode)
                ? row.Entry.Package.PackageId
                : row.Entry.Metadata.SetCode;
            string generation = row.Entry.Metadata.GenerationOrder?.ToString() ?? "—";
            string releaseDate = row.Entry.Metadata.ReleaseDate?.ToString("yyyy-MM-dd") ?? "—";
            row.Metadata.text = packageIdentity + " · G" + generation + " · " + releaseDate + " · " + string.Format(
                L("content.package.metadata"),
                item.Version,
                FormatBytes(item.DownloadBytes));
            if (snapshot.State == ContentPackageOperationState.Succeeded ||
                snapshot.State == ContentPackageOperationState.AlreadyCurrent)
                RefreshInstalledState(row);

            bool installedCurrent = Matches(row.Installed, row.Entry.Package);
            string status = L(item.UiState.StatusKey);
            ContentPackageQueueItemSnapshot queueItem = queueSnapshot?.Items.FirstOrDefault(value =>
                string.Equals(value.PackageId, packageId, StringComparison.Ordinal));
            bool waitingInQueue = queueItem?.State == ContentPackageQueueItemState.Queued;
            bool queueOwnsOperation = queueItem != null &&
                (waitingInQueue ||
                 queueItem.State == ContentPackageQueueItemState.Running ||
                 queueItem.State == ContentPackageQueueItemState.Paused);
            if (waitingInQueue)
                status = L("content.status.queued");
            else if (!string.IsNullOrWhiteSpace(row.LifecycleError))
                status = PlayerUiErrorText.Body(PlayerUiErrorMapper.Create(PlayerUiErrorCode.Unexpected));
            else if (snapshot.State == ContentPackageOperationState.Idle && row.Installed != null)
                status = L(installedCurrent ? "content.status.current" : "content.status.update_available");
            if (!string.IsNullOrWhiteSpace(item.ErrorMessage))
                status = DownloadFailureReason(snapshot);
            else if (!string.IsNullOrWhiteSpace(item.WarningMessage))
                status = L("content.status.installed");
            bool removing = removingPackageIds.Contains(packageId);
            if (item.UiState.IsBusy || queueOwnsOperation)
                removalResults.Remove(packageId);
            bool removalCompleted = removalResults.TryGetValue(packageId, out PlayerUiError removalError);
            if (removing)
                status = L("content.status.removing");
            else if (removalCompleted)
                status = removalError == null ? L("content.status.removed") : PlayerUiErrorText.Body(removalError);
            row.Status.text = status;
            row.Status.EnableInClassList("is-error", !removing && (removalCompleted ? removalError != null :
                item.UiState.IsError || !string.IsNullOrWhiteSpace(row.LifecycleError)));
            row.Status.EnableInClassList("is-success", !removing && (removalCompleted ? removalError == null :
                snapshot.State == ContentPackageOperationState.Succeeded ||
                snapshot.State == ContentPackageOperationState.AlreadyCurrent ||
                snapshot.State == ContentPackageOperationState.Idle && installedCurrent));

            row.Progress.value = item.Progress01 * 100f;
            long downloaded = snapshot.Download?.DownloadedBytes ?? 0;
            row.Progress.title = string.Format(
                L("content.progress"),
                Mathf.RoundToInt(item.Progress01 * 100f),
                FormatBytes(downloaded),
                FormatBytes(item.DownloadBytes));
            bool showProgress = item.UiState.ShowProgress || waitingInQueue;
            row.Progress.style.display = showProgress ? DisplayStyle.Flex : DisplayStyle.None;
            row.ProgressLabel.text = showProgress ? row.Progress.title : string.Empty;
            row.ProgressLabel.style.display = row.Progress.style.display;
            row.FailureDetails.SetLabel(L("content.failure.review"));
            row.SetFailureDetails(IsDownloadFailure(snapshot, queueItem));

            bool hasPrimary = item.UiState.PrimaryAction != ContentPackagePrimaryAction.None;
            if (snapshot.State == ContentPackageOperationState.Idle && installedCurrent)
                hasPrimary = false;
            if (queueOwnsOperation)
                hasPrimary = false;
            bool canCancel = CanShowCancel(snapshot.State);
            bool canRemove = row.Installed != null && !item.UiState.IsBusy && !canCancel && !queueOwnsOperation;
            ConfigurePersistentActions(
                row,
                hasPrimary && !item.UiState.IsBusy && !removing,
                item.CanPause && !removing,
                canRemove && !removing,
                canCancel && !removing);

            if (previous.HasValue && previous.Value != snapshot.State)
                AnimateRow(row, snapshot.State == ContentPackageOperationState.Failed);
            if (previous.HasValue &&
                previous.Value != ContentPackageOperationState.Succeeded &&
                snapshot.State == ContentPackageOperationState.Succeeded)
                UIFeedbackService.Play(FeedbackCue.DownloadComplete, true);
            if (previous.HasValue &&
                previous.Value != ContentPackageOperationState.Succeeded &&
                snapshot.State == ContentPackageOperationState.Succeeded)
                ReloadLocalCatalog();
        }

        private void PrimaryClicked(string packageId)
        {
            RequestPackageDownloadConfirmation(packageId);
        }

        private void StartConfirmedPackage(string packageId, bool mobileConsent)
        {
            if (destroyed || !IsReady || !catalogQueryAllowed || downloadPolicy == null || catalog?.Find(packageId) == null)
                return;
            ContentPackageSelectionSummary summary = ContentPackageLibrary.SummarizeSelection(
                catalog,
                new[] { packageId },
                LookupInstalled);
            if (removingPackageIds.Overlaps(summary.PackageIds)) return;
            ContentDownloadPreflightResult result = downloadPolicy.Evaluate(summary, mobileConsent);
            if (!result.CanStart)
            {
                ShowPackagePreflight(packageId, result);
                UIFeedbackService.Play(result.Status == ContentDownloadPreflightStatus.WaitingForWifi ||
                                       result.Status == ContentDownloadPreflightStatus.CellularConfirmationRequired
                    ? FeedbackCue.Confirm
                    : FeedbackCue.Error);
                return;
            }
            if (result.NetworkType == ContentNetworkType.MobileData)
                mobileAuthorizedPackages.Add(packageId);
            else
                mobileAuthorizedPackages.Remove(packageId);
            StartPreparedPackage(packageId);
        }

        private async void StartPreparedPackage(string packageId)
        {
            if (!operations.TryGetValue(packageId, out ContentPackageInstallCoordinator operation))
                return;
            UIFeedbackService.Play(FeedbackCue.DownloadStart);
            try
            {
                ContentPackageOperationSnapshot current = operation.Current;
                if (current.CanRetry)
                    await operation.RetryAsync();
                else
                    await operation.StartAsync();
            }
            catch (Exception exception)
            {
                ShowUnexpectedError(packageId, exception);
            }
        }

        private async void PauseClicked(string packageId)
        {
            if (!operations.TryGetValue(packageId, out ContentPackageInstallCoordinator operation))
                return;
            UIFeedbackService.Play(FeedbackCue.Confirm);
            try
            {
                await operation.PauseAsync();
            }
            catch (Exception exception)
            {
                ShowUnexpectedError(packageId, exception);
            }
        }

        private async void CancelClicked(string packageId)
        {
            if (!operations.TryGetValue(packageId, out ContentPackageInstallCoordinator operation))
                return;
            UIFeedbackService.Play(FeedbackCue.Back);
            try
            {
                await operation.CancelAsync();
            }
            catch (Exception exception)
            {
                ShowUnexpectedError(packageId, exception);
            }
        }

        private void RemoveClicked(string packageId)
        {
            if (lifecycleService == null ||
                !rows.TryGetValue(packageId, out PackageRow row) ||
                row.Installed == null || removingPackageIds.Contains(packageId) || navigationRequested ||
                confirmationPresenter == null || confirmationPresenter.IsVisible ||
                !operations.TryGetValue(packageId, out ContentPackageInstallCoordinator operation))
                return;
            ContentPackageOperationState state = operation.Current.State;
            if (state == ContentPackageOperationState.Planning ||
                state == ContentPackageOperationState.Downloading ||
                state == ContentPackageOperationState.Installing)
                return;
            ContentPackageCatalogEntry entry = catalog?.Find(packageId);
            string name = entry?.Metadata.GetDisplayName(CurrentUiLanguageId(), packageId) ?? packageId;
            downloadConfirmationDetails.RemoveFromClassList("is-visible");
            confirmationPresenter.Root.RemoveFromClassList("is-download-confirmation");
            confirmationPresenter.Show(
                L("content.confirm.remove.title"),
                string.Format(L("content.confirm.remove.body"), name),
                L("content.action.confirm_remove"),
                L("content.action.cancel_confirmation"),
                () => RemoveConfirmed(packageId),
                destructive: true);
            UIFeedbackService.Play(FeedbackCue.Confirm);
        }

        private async void RemoveConfirmed(string packageId)
        {
            if (destroyed || lifecycleService == null ||
                !rows.TryGetValue(packageId, out PackageRow row) ||
                row.Installed == null || navigationRequested ||
                !operations.TryGetValue(packageId, out ContentPackageInstallCoordinator operation) ||
                !removingPackageIds.Add(packageId))
                return;
            try
            {
                removalResults.Remove(packageId);
                ApplyOperation(packageId, operation.Current);
                RefreshSelectionUi();
                AnimateRow(row, false);
                UIFeedbackService.Play(FeedbackCue.Back);
                ContentPackageRemovalResult result = await lifecycleService.RemoveAsync(packageId);
                if (destroyed)
                    return;
                if (result == null || !result.Succeeded)
                {
                    string error = result?.ErrorMessage ?? "No removal result was returned.";
                    Debug.LogWarning($"Content package removal failed for '{packageId}': {error}");
                    removalResults[packageId] = result == null
                        ? PlayerUiErrorMapper.Create(PlayerUiErrorCode.Unexpected)
                        : PlayerUiErrorMapper.FromRemoval(result.Status) ??
                          PlayerUiErrorMapper.Create(PlayerUiErrorCode.Unexpected);
                    UIFeedbackService.Play(FeedbackCue.Error);
                    return;
                }

                ContentPackageOperationSnapshot reset = await operation.ResetAfterRemovalAsync();
                if (destroyed)
                    return;
                string warning = CombineWarnings(result.WarningMessage, reset.WarningMessage);
                if (!string.IsNullOrWhiteSpace(warning))
                    Debug.LogWarning($"Content package removal cleanup warning for '{packageId}': {warning}");
                removalResults[packageId] = null;
                ReloadLocalCatalog();
                UIFeedbackService.Play(FeedbackCue.Confirm, true);
            }
            catch (Exception exception)
            {
                if (destroyed)
                    return;
                removalResults[packageId] = PlayerUiErrorMapper.FromException(exception);
                Debug.LogWarning($"Content package removal failed for '{packageId}': {exception.Message}");
                UIFeedbackService.Play(FeedbackCue.Error);
            }
            finally
            {
                removingPackageIds.Remove(packageId);
                if (!destroyed && catalogQueryAllowed)
                {
                    if (rows.TryGetValue(packageId, out PackageRow boundRow) &&
                        operations.TryGetValue(packageId, out ContentPackageInstallCoordinator boundOperation))
                    {
                        RefreshInstalledState(boundRow);
                        ApplyOperation(packageId, boundOperation.Current);
                        AnimateRow(boundRow, removalResults.TryGetValue(packageId, out PlayerUiError error) && error != null);
                    }
                    ReleaseIdleOperation(packageId);
                    RefreshSelectionUi();
                }
            }
        }

        private void ReportFailure(ContentPackageOperationFailure failure)
        {
            string key = failure.PackageId + ":" + failure.Attempt;
            if (!notifiedFailures.Add(key))
                return;
            Debug.LogWarning($"Content package operation failed for '{failure.PackageId}' at {failure.Stage}: {failure.ErrorMessage}");
            UIFeedbackService.Play(FeedbackCue.Error);
            if (rows.TryGetValue(failure.PackageId, out PackageRow row))
                AnimateRow(row, true);
        }

        private void ShowUnexpectedError(string packageId, Exception exception)
        {
            Debug.LogWarning($"Content package UI action failed for '{packageId}': {exception.Message}");
            UIFeedbackService.Play(FeedbackCue.Error);
            if (rows.TryGetValue(packageId, out PackageRow row))
            {
                row.Status.text = PlayerUiErrorText.Body(PlayerUiErrorMapper.FromException(exception));
                row.Status.EnableInClassList("is-error", true);
                AnimateRow(row, true);
            }
        }

        private void RefreshClicked() => RetryCatalog();

        private void BackToMenu()
        {
            TryHandleBack();
        }

        public bool TryHandleBack()
        {
            if (destroyed)
                return false;
            if (confirmationPresenter?.TryCancel() == true || CloseDownloadFailure() ||
                navigationRequested || removingPackageIds.Count > 0)
                return true;
            string sceneName = ContentReturnNavigation.PeekOrDefault("002_MainMenuScene");
            NavigateAfterSuspend(
                sceneName,
                DestinationForScene(sceneName),
                true);
            return true;
        }

        private void ClearRecommendedLaunch()
        {
            if (!string.IsNullOrWhiteSpace(launchedRecommendationId))
                selectedPackageIds.Remove(launchedRecommendationId);
            launchedRecommendationId = null;
            RefreshLaunchBanner();
            RefreshSelectionUi();
        }

        private void NavigatePrimary(MobileDestination destination)
        {
            if (destination == MobileDestination.Content)
            {
                packageList?.ScrollToItem(0);
                return;
            }
            NavigateAfterSuspend(
                MobilePrimaryNavigation.SceneName(destination),
                destination,
                destination != MobileDestination.Settings);
        }

        private async Task ReloadAfterSuspendAsync()
        {
            if (destroyed)
                return;
            refreshAction?.SetEnabled(false);
            try
            {
                await SuspendAllOperationsAsync();
                if (!destroyed)
                    await ReloadCatalogAsync();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Content refresh could not suspend the active queue: " + exception.Message);
                if (!destroyed)
                    ApplyCatalogFailure(
                        loadGeneration,
                        null,
                        PlayerUiErrorMapper.Create(PlayerUiErrorCode.Unexpected));
            }
        }

        private async void NavigateAfterSuspend(
            string sceneName,
            MobileDestination destination,
            bool clearReturn)
        {
            if (destroyed || navigationRequested || removingPackageIds.Count > 0 || string.IsNullOrWhiteSpace(sceneName))
                return;
            navigationRequested = true;
            primaryNavigation?.SetPending(destination);
            SetCatalogStatus(CardUiText.Get("common.navigation.loading"), false, cardUiKey: "common.navigation.loading");
            UIFeedbackService.Play(destination == MobileDestination.Home
                ? FeedbackCue.Back
                : FeedbackCue.ButtonClick);
            try
            {
                await SuspendAllOperationsAsync();
                if (destroyed)
                    return;
                if (destination == MobileDestination.Settings)
                    SettingsReturnNavigation.Remember(MobileDestination.Content);
                if (sceneLoaderOverrideForTests != null)
                    sceneLoaderOverrideForTests(sceneName);
                else
                    SceneManager.LoadScene(sceneName);
                if (clearReturn)
                    ContentReturnNavigation.Clear();
            }
            catch (Exception exception)
            {
                if (destroyed)
                    return;
                Debug.LogWarning("Content navigation could not suspend the active queue: " + exception.Message);
                navigationRequested = false;
                primaryNavigation?.ClearPending(MobileDestination.Content);
                SetCatalogStatus(CardUiText.Get("common.navigation.failed"), true, cardUiKey: "common.navigation.failed");
                UIFeedbackService.Play(FeedbackCue.Error);
            }
        }

        private static MobileDestination DestinationForScene(string sceneName)
        {
            if (string.Equals(sceneName, MobilePrimaryNavigation.SceneName(MobileDestination.Gacha), StringComparison.Ordinal))
                return MobileDestination.Gacha;
            if (string.Equals(sceneName, MobilePrimaryNavigation.SceneName(MobileDestination.Collection), StringComparison.Ordinal))
                return MobileDestination.Collection;
            if (string.Equals(sceneName, MobilePrimaryNavigation.SceneName(MobileDestination.Settings), StringComparison.Ordinal))
                return MobileDestination.Settings;
            return MobileDestination.Home;
        }

        private async Task SuspendAllOperationsAsync()
        {
            if (suspendOperationsOverrideForTests != null)
            {
                await suspendOperationsOverrideForTests();
                return;
            }
            ContentPackageInstallQueue queue = installQueue;
            Task queueSuspension = queue == null
                ? Task.CompletedTask
                : queue.SuspendAsync();
            HashSet<string> queuedOperations = queue?.Current.Items
                .Where(value => value.State == ContentPackageQueueItemState.Running)
                .Select(value => value.PackageId)
                .ToHashSet(StringComparer.Ordinal) ?? new HashSet<string>(StringComparer.Ordinal);
            Task[] independentSuspensions = operations
                .Where(pair => pair.Value != null && !queuedOperations.Contains(pair.Key))
                .Select(pair => pair.Value)
                .Distinct()
                .Select(value => (Task)value.SuspendAsync())
                .ToArray();
            await Task.WhenAll(new[] { queueSuspension, Task.WhenAll(independentSuspensions) });
        }

        private async Task SuspendForShutdownAsync()
        {
            try
            {
                await SuspendAllOperationsAsync();
            }
            catch (Exception exception)
            {
                // The view is gone. Observe cleanup faults without touching disposed controls or feedback.
                Debug.LogWarning("Content shutdown could not suspend the active queue: " + exception.Message);
            }
        }

        private void ScrollToLaunchedRecommendation()
        {
            if (string.IsNullOrWhiteSpace(launchedRecommendationId) || packageList == null)
                return;
            int index = displayedItems.FindIndex(item => string.Equals(
                item.Package.PackageId,
                launchedRecommendationId,
                StringComparison.Ordinal));
            if (index < 0)
                return;
            packageList.schedule.Execute(() =>
            {
                if (!destroyed && packageList != null)
                    packageList.ScrollToItem(index);
            });
        }

        private void RefreshLaunchBanner()
        {
            if (launchBanner == null)
                return;
            ContentPackageCatalogEntry entry = string.IsNullOrWhiteSpace(launchedRecommendationId)
                ? null
                : catalog?.Find(launchedRecommendationId);
            bool visible = entry != null;
            launchBanner.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            clearLaunchAction?.SetEnabled(visible);
            if (!visible)
                return;
            launchTitle.text = L("content.recommended.title");
            launchBody.text = string.Format(
                L("content.recommended.body"),
                entry.Metadata.GetDisplayName(CurrentUiLanguageId(), entry.Package.PackageId));
        }

        private string cardUiCatalogStatusKey;

        private void OnCardUiTextChanged()
        {
            if (destroyed || pageRoot == null) return;
            // The library has its own localization pass. Refresh these shared strings
            // without re-running selection projection or rebinding virtual rows.
            backAction?.SetLabel(CardUiText.Get("common.action.back"));
            if (cardUiCatalogStatusKey != null && catalogStatus != null)
                catalogStatus.text = CardUiText.Get(cardUiCatalogStatusKey);
            if (!navigationRequested && errorPresenter?.Current is PlayerUiError error && emptyState != null)
                emptyState.text = PlayerUiErrorText.Body(error);
        }

        private void OnSelectedLocaleChanged(Locale locale)
        {
            RefreshLocalization();
        }

        private void OnExperienceSettingsChanged(ExperienceSettings settings)
        {
            ApplyMotionPreference();
        }

        private void ApplyMotionPreference()
        {
            if (pageRoot == null)
                return;
            bool reduceMotion = UIFeedbackService.ReduceMotion;
            pageRoot.EnableInClassList("reduce-motion", reduceMotion);
            if (!reduceMotion)
                return;

            StopEntranceAnimation();
            if (shell != null)
                ResetShellEntranceStyle();
            foreach (PackageRow row in rows.Values)
            {
                row.Animation?.Pause();
                row.Animation = null;
                row.Root.style.opacity = 1f;
                row.Root.style.translate = new Translate(0f, 0f, 0f);
            }
        }

        private void RefreshLocalization()
        {
            if (localizationRoutine != null)
                StopCoroutine(localizationRoutine);
            localized.Clear();
            ApplyLocalizedChrome();
            if (errorPresenter?.Current == null)
            {
                string loadingKey = initialCatalogLoadPending ? "common.status.loading" : "common.language.loading";
                SetCatalogStatus(CardUiText.Get(loadingKey), false, cardUiKey: loadingKey);
            }
            localizationRoutine = StartCoroutine(LoadLocalizedText());
        }

        private IEnumerator LoadLocalizedText()
        {
            yield return LocalizationSettings.InitializationOperation;
            var tableOperation = LocalizationSettings.StringDatabase.GetTableAsync(StringTable);
            yield return tableOperation;
            var table = tableOperation.Result;
            foreach (KeyValuePair<string, string> pair in EnglishFallbacks)
            {
                string translated = table?.GetEntry(pair.Key)?.LocalizedValue;
                localized[pair.Key] = string.IsNullOrWhiteSpace(translated)
                    ? pair.Value
                    : translated;
            }
            ApplyLocalizedChrome();
            if (IsReady)
            {
                ConfigureFilterChoices();
                foreach (VisualElement element in packageList
                             .Query<VisualElement>(className: "content-package-row").ToList())
                {
                    if (!(element.userData is PackageRow row) || row.Entry == null)
                        continue;
                    string packageId = row.Entry.Package.PackageId;
                    row.Name.text = row.Entry.Metadata.GetDisplayName(
                        CurrentUiLanguageId(), row.Entry.Package.PackageId);
                    if (operations.TryGetValue(
                            packageId, out ContentPackageInstallCoordinator operation))
                        ApplyOperation(packageId, operation.Current);
                    else
                    {
                        row.Download.SetLabel(L("content.action.download"));
                        row.Pause.SetLabel(L("content.action.pause"));
                        row.Remove.SetLabel(L("content.action.remove"));
                        row.Cancel.SetLabel(L("content.action.cancel"));
                    }
                }
                ApplyReadyCatalogStatus();
            }
            else
            {
                foreach (KeyValuePair<string, ContentPackageInstallCoordinator> pair in operations)
                    ApplyOperation(pair.Key, pair.Value.Current);
                if (errorPresenter?.Current == null)
                    SetCatalogStatus(L("content.catalog.loading"), false);
            }
            localizationRoutine = null;
            if (navigationRequested)
                SetCatalogStatus(CardUiText.Get("common.navigation.loading"), false, cardUiKey: "common.navigation.loading");
            if (initialCatalogLoadPending && !destroyed)
            {
                initialCatalogLoadPending = false;
                _ = ReloadCatalogAsync();
            }
        }

        private void ApplyLocalizedChrome()
        {
            if (title == null)
                return;
            title.text = L("content.title");
            subtitle.text = L("content.subtitle");
            backAction.SetLabel(CardUiText.Get("common.action.back"));
            refreshAction.SetLabel(L("content.action.refresh"));
            searchFilter.label = L("content.filter.search");
            RefreshFilterAction();
            languageFilter.label = L("content.filter.language");
            generationFilter.label = L("content.filter.generation");
            installFilter.label = L("content.filter.install");
            wifiOnlyToggle.label = L("content.policy.wifi_only");
            selectFilteredAction.SetLabel(L("content.action.select_filtered"));
            clearSelectionAction.SetLabel(L("content.action.clear_selection"));
            downloadSelectedAction.SetLabel(L("content.action.download_selected"));
            queuePauseAction.SetLabel(L("content.action.pause"));
            queueResumeAction.SetLabel(L("content.action.resume"));
            queueRetryAction.SetLabel(L("content.action.retry"));
            queueCancelAction.SetLabel(L("content.action.cancel"));
            errorPresenter?.RefreshLanguage();
            clearLaunchAction.SetLabel(L("content.action.choose_another"));
            primaryNavigation?.RefreshText();
            RefreshLaunchBanner();
            if (!navigationRequested && errorPresenter?.Current is PlayerUiError error)
                RefreshCatalogErrorText(error);
            else if (catalog != null)
                emptyState.text = catalog.Packages.Count == 0
                    ? L("content.catalog.empty")
                    : L("content.filter.empty");
            if (catalog != null)
                RefreshSelectionUi();
        }

        private string L(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                return string.Empty;
            if (localized.TryGetValue(key, out string value))
                return value;
            return EnglishFallbacks.TryGetValue(key, out string fallback) ? fallback : key;
        }

        private void ToggleFilters()
        {
            filterPanel.EnableInClassList("is-expanded", !filterPanel.ClassListContains("is-expanded"));
            RefreshFilterAction();
        }

        private void RefreshFilterAction()
        {
            bool expanded = filterPanel.ClassListContains("is-expanded");
            filterAction.SetLabel(L(expanded ? "content.filter.hide" : "content.filter.show"));
        }

        private void ApplyReadyCatalogStatus()
        {
            if (!IsReady)
                return;
            if (catalogUsedCache)
            {
                SetCatalogStatus(
                    FormatCatalogCount("content.catalog.cached"),
                    false,
                    true);
                return;
            }
            if (catalogHasCacheWarning)
            {
                SetCatalogStatus(
                    FormatCatalogCount("content.catalog.cache_warning"),
                    false,
                    true);
                return;
            }
            SetCatalogStatus(catalog.Packages.Count == 0
                ? L("content.catalog.empty")
                : FormatCatalogCount("content.catalog.loaded"), false);
        }

        private string FormatCatalogCount(string key) =>
            string.Format(L(PackageCount == 1 ? key + "_one" : key), PackageCount);

        private void SetCatalogStatus(string value, bool error, bool warning = false, string cardUiKey = null)
        {
            cardUiCatalogStatusKey = cardUiKey;
            if (catalogStatus == null)
                return;
            catalogStatus.text = value;
            catalogStatus.EnableInClassList("is-error", error);
            catalogStatus.EnableInClassList("is-warning", warning && !error);
        }

        private void RefreshCatalogErrorText(PlayerUiError error)
        {
            if (emptyState != null)
                emptyState.text = PlayerUiErrorText.Body(error);
            string titleKey = PlayerUiErrorText.Key(error, "title");
            SetCatalogStatus(CardUiText.Get(titleKey), true, cardUiKey: titleKey);
        }

        private void PlayEntrance()
        {
            StopEntranceAnimation();
            if (shell == null)
                return;

            ResetShellEntranceStyle();
            if (UIFeedbackService.ReduceMotion)
                return;

            float duration = 0.28f / UIFeedbackService.AnimationSpeed;
            entranceAnimation = StartCoroutine(AnimateEntrance(duration));
        }

        private IEnumerator AnimateEntrance(float duration)
        {
            // Android UI Toolkit can retain a stale render transform for a large parent element
            // until the native surface is resized. Never animate opacity or scale on the page
            // shell: a border glow gives entrance feedback without risking the entire interactive
            // subtree becoming visually blank while its hit-test geometry remains active.
            // Resolve the semantic border from USS; presentation themes must not inject a cyan
            // page-wide accent. Keep the stable-root Android rendering workaround below.
            Color target = shell.resolvedStyle.borderTopColor;
            Color start = new Color(target.r, target.g, target.b, 0.16f);
            float startedAt = Time.realtimeSinceStartup;
            while (!destroyed && shell != null && !UIFeedbackService.ReduceMotion)
            {
                float progress = Mathf.SmoothStep(0f, 1f,
                    Mathf.Clamp01((Time.realtimeSinceStartup - startedAt) / duration));
                SetShellBorderColor(Color.Lerp(start, target, progress));
                if (progress >= 1f)
                    break;
                yield return null;
            }

            if (!destroyed && shell != null)
                ResetShellEntranceStyle();
            entranceAnimation = null;
        }

        private void SetShellBorderColor(Color color)
        {
            shell.style.borderTopColor = color;
            shell.style.borderRightColor = color;
            shell.style.borderBottomColor = color;
            shell.style.borderLeftColor = color;
            shell.MarkDirtyRepaint();
        }

        private void ResetShellEntranceStyle()
        {
            if (shell == null)
                return;
            shell.style.borderTopColor = StyleKeyword.Null;
            shell.style.borderRightColor = StyleKeyword.Null;
            shell.style.borderBottomColor = StyleKeyword.Null;
            shell.style.borderLeftColor = StyleKeyword.Null;
            shell.MarkDirtyRepaint();
        }

        private void StopEntranceAnimation()
        {
            if (entranceAnimation == null)
                return;
            StopCoroutine(entranceAnimation);
            entranceAnimation = null;
        }

        private static void AnimateRow(PackageRow row, bool error)
        {
            row.Animation?.Pause();
            if (UIFeedbackService.ReduceMotion)
            {
                row.Root.style.opacity = 1f;
                row.Root.style.translate = new Translate(0f, 0f, 0f);
                return;
            }
            float startedAt = Time.realtimeSinceStartup;
            float duration = 0.18f / UIFeedbackService.AnimationSpeed;
            row.Animation = row.Root.schedule.Execute(() =>
            {
                float progress = Mathf.Clamp01((Time.realtimeSinceStartup - startedAt) / duration);
                row.Root.style.opacity = Mathf.Lerp(0.72f, 1f, progress);
                float offset = error
                    ? Mathf.Sin(progress * Mathf.PI * 4f) * (1f - progress) * 9f
                    : Mathf.Lerp(8f, 0f, Mathf.SmoothStep(0f, 1f, progress));
                row.Root.style.translate = new Translate(offset, 0f, 0f);
                if (progress >= 1f)
                {
                    row.Root.style.opacity = 1f;
                    row.Root.style.translate = new Translate(0f, 0f, 0f);
                    row.Animation?.Pause();
                    row.Animation = null;
                }
            }).Every(16);
        }

        private void ClearOperations()
        {
            foreach (ContentPackageOperationUiBridge bridge in bridges.Values)
                bridge.Dispose();
            foreach (PackageRow row in rows.Values)
            {
                row.Animation?.Pause();
            }
            bridges.Clear();
            operations.Clear();
        }

        private void ShowInitializationFailure(string message)
        {
            InitializationError = message;
            IsReady = false;
            Debug.LogWarning("Content management UI could not initialize: " + message);
            PlayerUiError error = PlayerUiErrorMapper.FromDetail(message);
            errorPresenter?.Show(error);
            if (catalogStatus != null)
                RefreshCatalogErrorText(error);
        }

        private static bool CanShowCancel(ContentPackageOperationState state)
        {
            return state == ContentPackageOperationState.Downloading ||
                   state == ContentPackageOperationState.Paused ||
                   state == ContentPackageOperationState.Installing ||
                   state == ContentPackageOperationState.Failed;
        }

        private void ConfigurePersistentActions(
            PackageRow row,
            bool downloadEnabled,
            bool pauseEnabled,
            bool removeEnabled,
            bool cancelEnabled)
        {
            // Android UI Toolkit can retain stale TextElement geometry after a Button is hidden,
            // disabled, shown, moved, or repurposed. These four controls are therefore permanent:
            // hierarchy, enabled state, display, visibility, label, class and geometry stay fixed.
            // Controller guards enforce availability without mutating the render node.
            row.Download.SetLabel(L("content.action.download"));
            row.Pause.SetLabel(L("content.action.pause"));
            row.Remove.SetLabel(L("content.action.remove"));
            row.Cancel.SetLabel(L("content.action.cancel"));
            row.DownloadAllowed = downloadEnabled;
            row.PauseAllowed = pauseEnabled;
            row.RemoveAllowed = removeEnabled;
            row.CancelAllowed = cancelEnabled;
            KeepRenderNodeStable(row.Download);
            KeepRenderNodeStable(row.Pause);
            KeepRenderNodeStable(row.Remove);
            KeepRenderNodeStable(row.Cancel);
        }

        private static void KeepRenderNodeStable(MobileActionControl action)
        {
            action.Root.style.visibility = Visibility.Visible;
            action.Root.style.display = DisplayStyle.Flex;
            action.Root.style.opacity = 1f;
            action.Root.pickingMode = PickingMode.Position;
        }

        private void RefreshInstalledState(PackageRow row)
        {
            row.Installed = null;
            row.LifecycleError = null;
            if (lifecycleService == null)
                return;
            try
            {
                row.Installed = lifecycleService.FindInstalled(row.Entry.Package.PackageId);
            }
            catch (Exception exception)
            {
                row.LifecycleError = exception.Message;
                Debug.LogWarning($"Installed content state could not be read for '{row.Entry.Package.PackageId}': {exception.Message}");
            }
        }

        private static PlayerUiError ErrorFor(ContentPackageOperationSnapshot snapshot)
        {
            if (snapshot?.Plan != null)
            {
                PlayerUiError plan = PlayerUiErrorMapper.FromInstallPlan(snapshot.Plan.Status);
                if (plan != null && snapshot.Plan.Status != ContentInstallPlanStatus.Ready &&
                    snapshot.Plan.Status != ContentInstallPlanStatus.AlreadyCurrent)
                    return plan;
            }
            if (snapshot?.InstallResult != null)
            {
                PlayerUiError install = PlayerUiErrorMapper.FromInstall(snapshot.InstallResult.Status);
                if (install != null)
                    return install;
            }
            return PlayerUiErrorMapper.Create(PlayerUiErrorCode.Unexpected);
        }

        private InstalledContentPackage LookupInstalled(string packageId)
        {
            if (lifecycleService == null || string.IsNullOrWhiteSpace(packageId))
                return null;
            return lifecycleService.FindInstalled(packageId);
        }

        private static bool Matches(InstalledContentPackage installed, ContentPackageDescriptor package)
        {
            return ContentPackageLibrary.IsCurrent(installed, package);
        }

        private void ReloadLocalCatalog()
        {
            CatalogSession session = ApplicationServices.Catalog;
            if (session == null)
                return;
            CatalogLoadResult result = session.EnsureLoaded(true);
            if (result.Succeeded)
                ApplicationServices.Languages?.RefreshContentLanguage(result.Catalog);
            foreach (PackageRow row in rows.Values)
                BindPackageCover(row.Cover, row.Entry?.Metadata);
        }

        private static string CombineWarnings(string first, string second)
        {
            if (string.IsNullOrWhiteSpace(first))
                return string.IsNullOrWhiteSpace(second) ? null : second.Trim();
            if (string.IsNullOrWhiteSpace(second))
                return first.Trim();
            return first.Trim() + " | " + second.Trim();
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes < 1024)
                return bytes + " B";
            if (bytes < 1024L * 1024L)
                return (bytes / 1024d).ToString("0.0") + " KiB";
            if (bytes < 1024L * 1024L * 1024L)
                return (bytes / (1024d * 1024d)).ToString("0.0") + " MiB";
            return (bytes / (1024d * 1024d * 1024d)).ToString("0.0") + " GiB";
        }
    }
}
