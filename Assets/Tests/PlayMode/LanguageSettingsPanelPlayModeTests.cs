using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Gacha.Application;
using Gacha.Domain;
using Gacha.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using UnityEngine.Video;

namespace Gacha.Tests.PlayMode
{
    public sealed class LanguageSettingsPanelPlayModeTests
    {
        private readonly List<string> unexpectedHeadlessErrors = new List<string>();
        private bool captureHeadlessErrors;
        private Scene sceneToUnload;

        [SetUp]
        public void SetUpHeadlessLogIsolation()
        {
            unexpectedHeadlessErrors.Clear();
            captureHeadlessErrors = Environment.GetCommandLineArgs().Any(argument =>
                string.Equals(argument, "-nographics", StringComparison.OrdinalIgnoreCase));
            if (!captureHeadlessErrors)
                return;
            LogAssert.ignoreFailingMessages = true;
            UnityEngine.Application.logMessageReceived += CaptureHeadlessError;
        }

        [TearDown]
        public void TearDownHeadlessLogIsolation()
        {
            if (!captureHeadlessErrors)
                return;
            UnityEngine.Application.logMessageReceived -= CaptureHeadlessError;
            LogAssert.ignoreFailingMessages = false;
            captureHeadlessErrors = false;
            Assert.That(unexpectedHeadlessErrors, Is.Empty,
                "Unexpected errors:\n" + string.Join("\n", unexpectedHeadlessErrors));
        }

        [UnityTearDown]
        public IEnumerator UnloadSettingsSceneAfterFailure()
        {
            if (!sceneToUnload.IsValid() || !sceneToUnload.isLoaded)
                yield break;
            Scene cleanup = SceneManager.CreateScene("Settings Test Cleanup");
            Assert.That(SceneManager.SetActiveScene(cleanup), Is.True);
            yield return SceneManager.UnloadSceneAsync(sceneToUnload);
            yield return null;
            yield return null;
            sceneToUnload = default;
        }

        [UnityTest]
        public IEnumerator SettingsScene_UsesMobileShellAndKeepsPreferencesIndependent()
        {
            AsyncOperation load = SceneManager.LoadSceneAsync("005_SettingScene", LoadSceneMode.Single);
            yield return load;
            yield return null;
            yield return null;
            DisableHeadlessVideo();
            yield return LocalizationSettings.InitializationOperation;

            MonoBehaviour controller = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None)
                .SingleOrDefault(component => component.GetType().Name == "MainMenuBackController");
            Assert.That(controller, Is.Not.Null);
            MobileSettingsPresenter page = controller.GetType().GetProperty("SettingsPresenter")
                ?.GetValue(controller) as MobileSettingsPresenter;
            Assert.That(page, Is.Not.Null);
            Assert.That(page.Document.rootVisualElement.name, Is.EqualTo("mobile-settings-document"));
            Assert.That(page.Shell.SafeArea.ClassListContains("safe-area-bound"), Is.True);
            Assert.That(page.Document.rootVisualElement.Query<UnityEngine.UIElements.Button>().ToList(), Is.Empty);
            Assert.That(page.PrimaryNavigation.Count, Is.EqualTo(4));
            foreach (MobileDestination destination in new[] { MobileDestination.Home, MobileDestination.Gacha,
                         MobileDestination.Collection, MobileDestination.Content })
                Assert.That(page.PrimaryNavigation.GetAction(destination).IsSelected, Is.False);
            Assert.That(page.PrimaryNavigation.BottomNavigation.Root.Q<VisualElement>("nav-settings"), Is.Null);
            Assert.That(UnityEngine.Object.FindFirstObjectByType<LanguageSettingsPanel>(FindObjectsInactive.Include), Is.Null);
            Assert.That(UnityEngine.Object.FindFirstObjectByType<ExperienceSettingsPanel>(FindObjectsInactive.Include), Is.Null);
            Assert.That(UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None)
                .Any(component => component.GetType().Name == "SaveRecoverySettingsPanel"), Is.False);
            Assert.That(UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None)
                .Any(component => component.GetType().Name == "CloudConflictSettingsDialog"), Is.False);
            Assert.That(controller.gameObject.scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Canvas>(true))
                .All(canvas => !canvas.gameObject.activeInHierarchy), Is.True);

            LanguageSelectionService languages = ApplicationServices.Languages;
            ExperienceSettingsService experience = ApplicationServices.ExperienceSettings;
            ContentDownloadPolicyService download = ApplicationServices.ContentDownloadPolicy;
            Scene settingsScene = controller.gameObject.scene;
            sceneToUnload = settingsScene;
            string originalUi = languages.UiLanguageId;
            string originalCard = languages.RequestedContentLanguageId;
            ExperienceSettings originalExperience = experience.Current;
            bool originalWifi = download.Current.WifiOnlyForLargeDownloads;
            try
            {
                languages.SelectUiLanguage("en");
                languages.SelectContentLanguage("en", null);
                yield return null;
                yield return OpenSettingsSection(page, "language");
                string cardBeforeUiTap = languages.RequestedContentLanguageId;
                Tap(page.UiLanguageAction);
                yield return WaitFor(() => languages.UiLanguageId == "zh");
                Assert.That(languages.RequestedContentLanguageId, Is.EqualTo(cardBeforeUiTap));
                Assert.That(page.TopBar.Title.text, Is.EqualTo(CardUiText.Get("settings.language.title")));

                string uiBeforeCardTap = languages.UiLanguageId;
                Tap(page.CardLanguageAction);
                yield return null;
                Assert.That(languages.RequestedContentLanguageId, Is.EqualTo("zh-cn"));
                Assert.That(languages.UiLanguageId, Is.EqualTo(uiBeforeCardTap));
                var englishOnly = new UniversalCatalog(
                    new[] { new LanguageDefinition("en", new Dictionary<string, string> { ["en"] = "English" }) },
                    null, null, null, null, null, null, null);
                languages.RefreshContentLanguage(englishOnly);
                yield return WaitFor(() => page.LanguageStatus.text.Contains("简体中文") &&
                    page.LanguageStatus.text.Contains("英语"));
                Assert.That(page.LanguageStatus.text, Is.EqualTo(CardUiText.Format("settings.language.fallback",
                    CardUiText.Get("language.zh"), CardUiText.Get("language.en"))));

                yield return OpenSettingsSection(page, "feedback");
                bool soundBefore = experience.Current.SoundEnabled;
                yield return ScrollToAndTap(page, page.SoundAction);
                Assert.That(experience.Current.SoundEnabled, Is.Not.EqualTo(soundBefore));
                bool motionBefore = experience.Current.ReduceMotion;
                yield return ScrollToAndTap(page, page.MotionAction);
                Assert.That(experience.Current.ReduceMotion, Is.Not.EqualTo(motionBefore));
                bool hapticsBefore = experience.Current.HapticsEnabled;
                yield return ScrollToAndTap(page, page.HapticsAction);
                Assert.That(experience.Current.HapticsEnabled, Is.Not.EqualTo(hapticsBefore));
                float speedBefore = experience.Current.AnimationSpeed;
                yield return ScrollToAndTap(page, page.SpeedAction);
                Assert.That(experience.Current.AnimationSpeed, Is.Not.EqualTo(speedBefore));

                yield return OpenSettingsSection(page, "download");
                yield return ScrollToAndTap(page, page.WifiOnlyAction);
                Assert.That(download.Current.WifiOnlyForLargeDownloads, Is.Not.EqualTo(originalWifi));
                Assert.That(page.IdentityAction.IsEnabled, Is.False,
                    "PLAYER ID must remain disabled while external setup is absent.");

                var routes = new List<string>();
                FieldInfo overrideField = controller.GetType().GetField(
                    "sceneLoaderOverrideForTests",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(overrideField, Is.Not.Null);
                overrideField.SetValue(controller, new Action<string>(routes.Add));
                Tap(page.PrimaryNavigation.GetAction(MobileDestination.Gacha));
                Tap(page.PrimaryNavigation.GetAction(MobileDestination.Collection));
                Assert.That(routes, Is.EqualTo(new[] { "003_GachaScene" }));
                Assert.That(page.PrimaryNavigation.GetAction(MobileDestination.Gacha).IsSelected, Is.True);
                Assert.That(page.PrimaryNavigation.GetAction(MobileDestination.Collection).IsEnabled, Is.False);
            }
            finally
            {
                languages.SelectUiLanguage(originalUi);
                languages.SelectContentLanguage(originalCard, ApplicationServices.Catalog?.Catalog);
                experience.SetSoundEnabled(originalExperience.SoundEnabled);
                experience.SetReduceMotion(originalExperience.ReduceMotion);
                experience.SetHapticsEnabled(originalExperience.HapticsEnabled);
                experience.SetAnimationSpeed(originalExperience.AnimationSpeed);
                download.SetWifiOnlyForLargeDownloads(originalWifi);
            }

            Scene cleanup = SceneManager.CreateScene("Settings PlayMode Cleanup");
            Assert.That(SceneManager.SetActiveScene(cleanup), Is.True);
            yield return SceneManager.UnloadSceneAsync(settingsScene);
            yield return null;
            yield return null;
            sceneToUnload = default;
        }

        [UnityTest]
        public IEnumerator SettingsRecoveryIdentityAndCloud_UseOneShotSafeOperationStates()
        {
            const string secret = @"C:\Users\secret\save.gachasave|PRIVATE_EXCEPTION";
            AsyncOperation load = SceneManager.LoadSceneAsync("005_SettingScene", LoadSceneMode.Single);
            yield return load;
            yield return null;
            yield return LocalizationSettings.InitializationOperation;

            MonoBehaviour controller = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None)
                .Single(component => component.GetType().Name == "MainMenuBackController");
            MobileSettingsPresenter page = controller.GetType().GetProperty("SettingsPresenter")
                ?.GetValue(controller) as MobileSettingsPresenter;
            Assert.That(page, Is.Not.Null);
            Scene settingsScene = controller.gameObject.scene;
            sceneToUnload = settingsScene;

            int exportCalls = 0;
            int importPickerCalls = 0;
            int restoreCalls = 0;
            int cancelPendingCalls = 0;
            int identityCalls = 0;
            int cloudCalls = 0;
            int diagnosticExportCalls = 0;
            int diagnosticClearCalls = 0;
            Action<MobileSettingsOperationResult> exportCompletion = null;
            Action<MobileSettingsOperationResult> importCompletion = null;
            Action<MobileSettingsOperationResult> diagnosticExportCompletion = null;
            bool importCanBeRead = false;
            MobileSettingsIdentityState identityState = MobileSettingsIdentityState.Available;
            MobileSettingsIdentityResultData identityResult =
                new MobileSettingsIdentityResultData(MobileSettingsIdentityOutcome.Failed, secret);
            MobileSettingsCloudStateData cloudState = new MobileSettingsCloudStateData(false, false);
            MobileSettingsDiagnosticsData diagnosticState = new MobileSettingsDiagnosticsData(
                2,
                4096,
                7,
                20L * 1024L * 1024L,
                true);
            var operations = new MobileSettingsOperationOverrides
            {
                RecoveryAvailable = () => true,
                PickerBusy = () => false,
                ExportRecovery = completed =>
                {
                    exportCalls++;
                    exportCompletion = completed;
                },
                ChooseImport = completed =>
                {
                    importPickerCalls++;
                    importCompletion = completed;
                },
                PreviewRecovery = _ => importCanBeRead
                    ? new MobileSettingsRecoveryPreviewData(DateTime.UtcNow, 3, 9, 2, 1, "ja", "zh-cn")
                    : throw new InvalidDataException(secret),
                RestoreRecovery = _ =>
                {
                    restoreCalls++;
                    return true;
                },
                CancelPendingPicker = () => cancelPendingCalls++,
                IdentityStatus = () => new MobileSettingsIdentityStatusData(identityState, "p***@example.com"),
                ConnectIdentity = () =>
                {
                    identityCalls++;
                    if (identityResult.Outcome == MobileSettingsIdentityOutcome.Linked ||
                        identityResult.Outcome == MobileSettingsIdentityOutcome.CloudPending)
                        identityState = MobileSettingsIdentityState.Connected;
                    return Task.FromResult(identityResult);
                },
                CloudState = () => cloudState,
                ResolveCloud = choice =>
                {
                    cloudCalls++;
                    cloudState = new MobileSettingsCloudStateData(false, false);
                    return Task.FromResult(new MobileSettingsOperationResult(true));
                },
                DiagnosticsStatus = () => diagnosticState,
                ExportDiagnostics = completed =>
                {
                    diagnosticExportCalls++;
                    diagnosticExportCompletion = completed;
                },
                ClearDiagnostics = () =>
                {
                    diagnosticClearCalls++;
                    diagnosticState = new MobileSettingsDiagnosticsData(
                        0,
                        0,
                        7,
                        20L * 1024L * 1024L,
                        true);
                    return 2;
                }
            };
            SetPrivateField(controller, "operationOverridesForTests", operations);
            InvokePrivate(controller, "RefreshAll");
            yield return null;

                yield return OpenSettingsSection(page, "recovery");
                yield return ScrollToAndTap(page, page.ExportAction);
                Tap(page.ExportAction);
                Assert.That(exportCalls, Is.EqualTo(1), "Busy export must reject duplicate taps.");
                exportCompletion(new MobileSettingsOperationResult(false, developerDetail: secret));
                yield return null;
                AssertPlayerTextDoesNotContain(page, secret);

                yield return ScrollToAndTap(page, page.ExportAction);
                exportCompletion(new MobileSettingsOperationResult(false, cancelled: true));
                yield return null;
                Assert.That(page.RecoveryStatus.text, Is.EqualTo(CardUiText.Get("settings.recovery.status.cancelled")));

                yield return ScrollToAndTap(page, page.ExportAction);
                exportCompletion(new MobileSettingsOperationResult(true, path: secret));
                yield return null;
                Assert.That(page.RecoveryStatus.text, Is.EqualTo(CardUiText.Get("settings.recovery.status.exported_safe")));
                Assert.That(page.RecoveryPage, Is.EqualTo(MobileSettingsRecoveryPage.Exported));
                Assert.That(page.RecoveryFlowTitle.text, Is.EqualTo(CardUiText.Get("settings.recovery.page.exported_heading")));
                AssertPlayerTextDoesNotContain(page, secret);
                yield return ScrollToAndTap(page, page.RecoveryFlowBackAction);
                Assert.That(page.RecoveryPage, Is.EqualTo(MobileSettingsRecoveryPage.Tools));

                yield return ScrollToAndTap(page, page.ImportAction);
                Tap(page.ImportAction);
                Assert.That(importPickerCalls, Is.EqualTo(1));
                importCompletion(new MobileSettingsOperationResult(true, path: secret));
                yield return null;
                Assert.That(page.RecoveryPage, Is.EqualTo(MobileSettingsRecoveryPage.ImportFailed));
                Assert.That(controller.GetType().GetProperty("HasPendingImport")?.GetValue(controller), Is.False);
                Assert.That(restoreCalls, Is.Zero);
                AssertPlayerTextDoesNotContain(page, secret);
                yield return ScrollToAndTap(page, page.RetryImportAction);
                Assert.That(importPickerCalls, Is.EqualTo(2));
                importCanBeRead = true;
                importCompletion(new MobileSettingsOperationResult(true, path: secret));
                yield return null;
                Assert.That(page.RecoveryPage, Is.EqualTo(MobileSettingsRecoveryPage.Preview));
                Assert.That(controller.GetType().GetProperty("HasPendingImport")?.GetValue(controller), Is.True);
                Assert.That(page.RecoveryPreviewLanguages.text, Does.Contain(CardUiText.Get("language.ja")));
                Assert.That(page.RecoveryPreviewLanguages.text, Does.Contain(CardUiText.Get("language.zh")));
                Assert.That(page.RecoveryPreviewLanguages.text, Does.Not.Contain("zh-cn"));
                Assert.That(page.RecoveryPreviewUnchanged.text,
                    Is.EqualTo(CardUiText.Get("settings.recovery.page.preview_unchanged")));
                AssertPlayerTextDoesNotContain(page, secret);

                yield return ScrollToAndTap(page, page.ConfirmImportAction);
                Assert.That(page.Confirmation.IsVisible, Is.True);
                Assert.That(page.Confirmation.Alternative.Label.text,
                    Is.EqualTo(CardUiText.Get("settings.recovery.action.export_current")));
                Tap(page.Confirmation.Alternative);
                Tap(page.Confirmation.Alternative);
                Assert.That(exportCalls, Is.EqualTo(4), "The optional export must be one-shot.");
                Assert.That(restoreCalls, Is.Zero);
                exportCompletion(new MobileSettingsOperationResult(true, path: secret));
                yield return null;
                Assert.That(page.RecoveryFlowStatus.text,
                    Is.EqualTo(CardUiText.Get("settings.recovery.status.exported_current")));
                Assert.That(page.Confirmation.Root.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Assert.That(controller.GetType().GetProperty("HasPendingImport")?.GetValue(controller), Is.True);
                Assert.That(page.RecoveryPage, Is.EqualTo(MobileSettingsRecoveryPage.Preview));
                AssertPlayerTextDoesNotContain(page, secret);

                yield return ScrollToAndTap(page, page.ConfirmImportAction);
                Tap(page.Confirmation.Alternative);
                Assert.That(exportCalls, Is.EqualTo(5));
                exportCompletion(new MobileSettingsOperationResult(false, cancelled: true));
                yield return null;
                Assert.That(page.RecoveryPage, Is.EqualTo(MobileSettingsRecoveryPage.Preview));
                Assert.That(page.RecoveryFlowStatus.text,
                    Is.EqualTo(CardUiText.Get("settings.recovery.status.cancelled")));
                Assert.That(page.Confirmation.Root.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Assert.That(restoreCalls, Is.Zero);

                yield return ScrollToAndTap(page, page.ConfirmImportAction);
                Assert.That(page.Confirmation.IsVisible, Is.True);
                Tap(page.Confirmation.Cancel);
                Tap(page.Confirmation.Cancel);
                Assert.That(restoreCalls, Is.Zero);
                Assert.That(controller.GetType().GetProperty("HasPendingImport")?.GetValue(controller), Is.True);
                Assert.That(page.RecoveryPage, Is.EqualTo(MobileSettingsRecoveryPage.Preview));

                yield return ScrollToAndTap(page, page.ConfirmImportAction);
                Tap(page.Confirmation.DangerConfirm);
                Tap(page.Confirmation.DangerConfirm);
                Assert.That(restoreCalls, Is.EqualTo(1), "Import confirmation must be one-shot.");
                Assert.That(controller.GetType().GetProperty("HasPendingImport")?.GetValue(controller), Is.False);
                Assert.That(page.RecoveryPage, Is.EqualTo(MobileSettingsRecoveryPage.Restored));
                Assert.That(page.RecoveryFlowTitle.text, Is.EqualTo(CardUiText.Get("settings.recovery.page.restored_heading")));
                yield return ScrollToAndTap(page, page.RecoveryFlowBackAction);
                Assert.That(page.RecoveryPage, Is.EqualTo(MobileSettingsRecoveryPage.Tools));

                yield return OpenSettingsSection(page, "diagnostics");
                Assert.That(page.SaveProtectionStatus.text,
                    Is.EqualTo(CardUiText.Get("settings.diagnostics.save_protection.active")));
                Assert.That(page.DiagnosticsSummary.text, Does.Contain("2"));
                yield return ScrollToAndTap(page, page.ExportDiagnosticsAction);
                Tap(page.ExportDiagnosticsAction);
                Assert.That(diagnosticExportCalls, Is.EqualTo(1),
                    "Busy diagnostic export must reject duplicate taps.");
                diagnosticExportCompletion(new MobileSettingsOperationResult(false, developerDetail: secret));
                yield return null;
                Assert.That(page.DiagnosticsStatus.text,
                    Is.EqualTo(CardUiText.Get("settings.diagnostics.status.error_safe")));
                Assert.That(page.DiagnosticsResultActive, Is.False);
                AssertPlayerTextDoesNotContain(page, secret);

                yield return ScrollToAndTap(page, page.ExportDiagnosticsAction);
                diagnosticExportCompletion(new MobileSettingsOperationResult(false, cancelled: true));
                yield return null;
                Assert.That(page.DiagnosticsStatus.text,
                    Is.EqualTo(CardUiText.Get("settings.diagnostics.status.cancelled")));
                Assert.That(page.DiagnosticsResultActive, Is.False);

                yield return ScrollToAndTap(page, page.ExportDiagnosticsAction);
                diagnosticExportCompletion(new MobileSettingsOperationResult(true, path: secret));
                yield return null;
                Assert.That(page.DiagnosticsStatus.text,
                    Is.EqualTo(CardUiText.Get("settings.diagnostics.status.exported_safe")));
                Assert.That(page.DiagnosticsResultActive, Is.True);
                Assert.That(page.DiagnosticsResultBody.text, Does.Not.Contain(secret));
                AssertPlayerTextDoesNotContain(page, secret);
                yield return ScrollToAndTap(page, page.DiagnosticsDoneAction);
                Assert.That(page.DiagnosticsResultActive, Is.False);
                diagnosticExportCompletion(new MobileSettingsOperationResult(true, path: secret));
                Assert.That(page.DiagnosticsResultActive, Is.False, "A repeated picker callback cannot reopen the result.");

                yield return ScrollToAndTap(page, page.ClearDiagnosticsAction);
                Assert.That(page.Confirmation.IsVisible, Is.True);
                Assert.That(page.Confirmation.AlternativeSlot.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                SendKeyboardActivate(page.Confirmation.Cancel.Root);
                yield return WaitFor(() =>
                    page.Confirmation.Root.resolvedStyle.display == DisplayStyle.None);
                Assert.That(diagnosticClearCalls, Is.Zero);
                Assert.That(page.Confirmation.IsVisible, Is.False);
                yield return ScrollToAndTap(page, page.ClearDiagnosticsAction);
                Assert.That(page.Confirmation.IsVisible, Is.True);
                SendKeyboardActivate(page.Confirmation.DangerConfirm.Root);
                SendKeyboardActivate(page.Confirmation.DangerConfirm.Root);
                yield return null;
                Assert.That(diagnosticClearCalls, Is.EqualTo(1),
                    "Diagnostic clear confirmation must be one-shot.");
                Assert.That(page.DiagnosticsStatus.text,
                    Is.EqualTo(CardUiText.Get("settings.diagnostics.status.cleared")));

                yield return OpenSettingsSection(page, "account");
                foreach (MobileSettingsIdentityOutcome outcome in Enum.GetValues(typeof(MobileSettingsIdentityOutcome)))
                {
                    identityState = MobileSettingsIdentityState.Available;
                    identityResult = new MobileSettingsIdentityResultData(outcome, secret);
                    InvokePrivate(controller, "RefreshAll");
                    yield return ScrollToAndTap(page, page.IdentityAction);
                    yield return null;
                    AssertPlayerTextDoesNotContain(page, secret);
                    if (outcome == MobileSettingsIdentityOutcome.Failed)
                        Assert.That(page.CloudResultActive, Is.False, "Identity failure is not a cloud choice failure.");
                    if (identityState == MobileSettingsIdentityState.Connected)
                    {
                        Assert.That(page.IdentityStatus.text, Does.Contain("p***@example.com"));
                        if (outcome == MobileSettingsIdentityOutcome.CloudPending)
                        {
                            Assert.That(page.IdentityFeedback.text,
                                Is.EqualTo(CardUiText.Get("settings.identity.status.cloud_pending_safe")));
                            Assert.That(page.IdentityFeedback.ClassListContains("is-error"), Is.True);
                            Assert.That(page.AccountSyncStatus.ClassListContains("is-hidden"), Is.True);
                        }
                        else
                        {
                            Assert.That(page.AccountSyncStatus.text,
                                Is.EqualTo(CardUiText.Get("settings.cloud.result.heading")));
                        }
                    }
                }
                operations.ConnectIdentity = () =>
                {
                    identityCalls++;
                    return Task.FromException<MobileSettingsIdentityResultData>(new InvalidOperationException(secret));
                };
                identityState = MobileSettingsIdentityState.Available;
                InvokePrivate(controller, "RefreshAll");
                yield return ScrollToAndTap(page, page.IdentityAction);
                yield return null;
                AssertPlayerTextDoesNotContain(page, secret);
                Assert.That(identityCalls, Is.EqualTo(Enum.GetValues(typeof(MobileSettingsIdentityOutcome)).Length + 1));

                identityState = MobileSettingsIdentityState.Connected;
                foreach (MobileSettingsCloudChoice choice in Enum.GetValues(typeof(MobileSettingsCloudChoice)))
                {
                    cloudState = PendingCloudState();
                    InvokePrivate(controller, "RefreshAll");
                    MobileActionControl action = CloudAction(page, choice);
                    Assert.That(action.IsEnabled, Is.True, choice + " should be available for a pending conflict.");
                    page.Scroll.ScrollTo(action.Root);
                    yield return null;
                    yield return null;
                    Assert.That(page.CloudCard.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex), choice.ToString());
                    Assert.That(action.Root.worldBound.height, Is.GreaterThan(1f), choice.ToString());
                    if (cloudCalls == 0)
                        Assert.That(page.CloudStatus.ClassListContains("is-hidden"), Is.True);
                    SendKeyboardActivate(action.Root);
                    yield return null;
                    Assert.That(page.Confirmation.IsVisible, Is.True, choice.ToString());
                    MobileActionControl confirm = choice == MobileSettingsCloudChoice.UseCloud
                        ? page.Confirmation.DangerConfirm
                        : page.Confirmation.Confirm;
                    Tap(confirm);
                    Tap(confirm);
                    yield return null;
                    Assert.That(page.CloudResultActive, Is.True, "A cleared conflict must still show completion.");
                    InvokePrivate(controller, "RefreshAll");
                    yield return null;
                    Assert.That(page.TopBar.Title.text, Is.EqualTo(CardUiText.Get("settings.cloud.result.title")));
                    Assert.That(page.CloudResultHeading.text, Is.EqualTo(CardUiText.Get("settings.cloud.result.heading")));
                    Assert.That(page.CloudCard.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                    if (choice == MobileSettingsCloudChoice.KeepLocal)
                        Assert.That(controller.GetType().GetMethod("TryHandleBack")?.Invoke(controller, null), Is.True);
                    else
                        yield return ScrollToAndTap(page, page.CloudDoneAction);
                    Assert.That(page.CloudResultActive, Is.False);
                    Assert.That(page.IdentityStatus.text, Does.Contain("p***@example.com"));
                    Assert.That(page.AccountSyncStatus.text,
                        Is.EqualTo(CardUiText.Get("settings.cloud.result.heading")));
                }
                Assert.That(cloudCalls, Is.EqualTo(3), "Each cloud choice must resolve exactly once.");

                int retryCalls = 0;
                operations.ResolveCloud = _ =>
                {
                    retryCalls++;
                    if (retryCalls < 3)
                        return Task.FromException<MobileSettingsOperationResult>(new InvalidOperationException(secret));
                    cloudState = new MobileSettingsCloudStateData(false, false);
                    return Task.FromResult(new MobileSettingsOperationResult(true));
                };
                cloudState = PendingCloudState();
                InvokePrivate(controller, "RefreshAll");

                IEnumerator ConfirmPendingChoice()
                {
                    page.Scroll.ScrollTo(page.KeepLocalAction.Root);
                    yield return null;
                    yield return null;
                    SendKeyboardActivate(page.KeepLocalAction.Root);
                    Assert.That(page.Confirmation.IsVisible, Is.True);
                    SendKeyboardActivate(page.Confirmation.Confirm.Root);
                    yield return null;
                    yield return WaitFor(() => page.Confirmation.Root.resolvedStyle.display == DisplayStyle.None,
                        "The confirmation must finish dismissing before interacting with the result screen.");
                }

                yield return ConfirmPendingChoice();
                InvokePrivate(controller, "RefreshAll");
                yield return null;
                Assert.That(page.CloudFailureActive, Is.True);
                Assert.That(page.TopBar.Title.text, Is.EqualTo(CardUiText.Get("settings.cloud.failure.title")));
                Assert.That(page.CloudFailureNotice.text, Is.EqualTo(CardUiText.Get("settings.cloud.failure.unverified")));
                Assert.That(page.CloudFailurePending.ClassListContains("is-hidden"), Is.False);
                Assert.That(page.CloudCard.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                AssertPlayerTextDoesNotContain(page, secret);
                Assert.That(controller.GetType().GetMethod("TryHandleBack")?.Invoke(controller, null), Is.True);
                yield return null;
                Assert.That(page.CloudResultActive, Is.False);
                Assert.That(page.CloudCard.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(retryCalls, Is.EqualTo(1), "System Back must only return to the comparison.");

                yield return ConfirmPendingChoice();
                Assert.That(page.CloudFailureActive, Is.True);
                MobileActionControl retry = page.CloudRetryAction;
                page.Scroll.ScrollTo(retry.Root);
                yield return null;
                yield return null;
                Assert.That(retry.IsAvailable, Is.True, "Retry must be available while the comparison is pending.");
                Rect retryBounds = retry.Root.worldBound;
                Rect retryViewport = page.Scroll.contentViewport.worldBound;
                Assert.That(retry.Root.parent.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(retryBounds.height, Is.GreaterThan(1f), "Retry must have a usable layout.");
                Assert.That(retryViewport.Contains(retryBounds.center), Is.True,
                    "The Retry center must be on screen. Button: " + retryBounds + ", viewport: " + retryViewport);
                VisualElement hit = retry.Root.panel.Pick(retryBounds.center);
                Assert.That(hit == retry.Root || (hit != null && retry.Root.Contains(hit)), Is.True,
                    "The pointer must hit Retry after the confirmation has closed. Hit: " + hit?.name);
                Tap(retry);
                yield return null;
                Assert.That(page.CloudResultActive, Is.False);
                Assert.That(page.CloudCard.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(retryCalls, Is.EqualTo(2), "Retry must not submit without the ordinary confirmation.");
                yield return ConfirmPendingChoice();
                Assert.That(retryCalls, Is.EqualTo(3));
                Assert.That(page.CloudResultActive, Is.True);
                Assert.That(page.CloudFailureActive, Is.False);
                yield return ScrollToAndTap(page, page.CloudDoneAction);
                Assert.That(page.CloudResultActive, Is.False, "Done must close the subsequent success screen.");
                Assert.That(page.IdentityStatus.text, Does.Contain("p***@example.com"));

                exportCompletion = null;
                yield return OpenSettingsSection(page, "recovery");
                page.Scroll.ScrollTo(page.ExportAction.Root);
                yield return null;
                yield return null;
                SendKeyboardActivate(page.ExportAction.Root);
                Assert.That(exportCompletion, Is.Not.Null);
                Assert.That(controller.GetType().GetProperty("IsBusy")?.GetValue(controller), Is.True);

                Scene cleanup = SceneManager.CreateScene("Settings Operation Cleanup");
                Assert.That(SceneManager.SetActiveScene(cleanup), Is.True);
                yield return SceneManager.UnloadSceneAsync(settingsScene);
                yield return null;
                yield return null;
                sceneToUnload = default;

                Assert.That(cancelPendingCalls, Is.EqualTo(1),
                    "Destroying a page that owns a picker request must abandon only that request.");
                Assert.DoesNotThrow(() =>
                    exportCompletion(new MobileSettingsOperationResult(false, developerDetail: secret)));
        }

        [UnityTest]
        public IEnumerator Settings_720By1600InsetsKeepScrollableJapaneseActionsAndSheetReachable()
        {
            yield return LocalizationSettings.InitializationOperation;
            Locale originalLocale = LocalizationSettings.SelectedLocale;
            var fontScale = new TestFontScaleSource();
            using IDisposable fontScaleBinding = MobileTypography.OverrideSourceForTests(fontScale);
            GameObject host = new GameObject("Mobile Settings Contract Host");
            MobileSettingsPresenter page = null;
            CoreNeutralSceneCapture visualCapture = null;
            try
            {
                page = new MobileSettingsPresenter(host, Callbacks());
                foreach (string language in new[] { "en", "zh", "ja" })
                {
                    SelectLocale(language);
                    page.RefreshText(language, "zh-cn", new ExperienceSettings(), true);
                    string expectedBack = language == "zh" ? "返回" : language == "ja" ? "戻る" : "Back";
                    // A table may complete after the locale event. Observe the actual
                    // presenter update instead of forcing a synchronous resource wait.
                    yield return WaitFor(() => page.BackAction.Label.text == expectedBack);
                    Assert.That(page.TopBar.Root.Q<VisualElement>("settings-back-action").Q<Label>().text,
                        Is.EqualTo(expectedBack));
                    Assert.That(page.SpeedAction.Label.text, Does.Contain(1f.ToString("0.0") + "×"));
                    Assert.That(page.SpeedAction.Label.text, Does.Not.Contain("No translation found"),
                        "Animation speed is a literal numeric value, not a localization key: " + language);
                }
                SelectLocale("ja");
                page.RefreshText("ja", "zh-cn", new ExperienceSettings(), true);
                page.SetCloudVisible(true);
                page.CloudLocalSummary.text = "2026-08-14 · 100 印刷版 / 999 枚 · 25 パック · 10 回";
                page.CloudRemoteSummary.text = "2026-08-13 · 98 印刷版 / 980 枚 · 24 パック · 9 回";

                var viewport = new VisualElement { name = "settings-contract-viewport" };
                viewport.style.position = Position.Relative;
                viewport.style.width = 720f;
                viewport.style.height = 1600f;
                page.Document.rootVisualElement.Clear();
                page.Document.rootVisualElement.Add(viewport);
                viewport.Add(page.Shell.Root);
                UiToolkitSafeAreaBinding binding = GetSafeAreaBinding(page.Shell);
                binding.Suspend();
                page.Shell.SafeArea.AddToClassList("mobile-layout--compact");
                page.Shell.SafeArea.style.paddingLeft = 48f;
                page.Shell.SafeArea.style.paddingTop = 60f;
                page.Shell.SafeArea.style.paddingRight = 12f;
                page.Shell.SafeArea.style.paddingBottom = 84f;
                // The sheet owns a separate safe-area binding. Apply the same
                // simulated insets to it so capture metadata matches both layers.
                GetSafeAreaBinding(page.Confirmation.Sheet).Suspend();
                VisualElement sheetSafeArea = page.Confirmation.Sheet.SafeArea;
                sheetSafeArea.AddToClassList("mobile-layout--compact");
                sheetSafeArea.style.paddingLeft = 48f;
                sheetSafeArea.style.paddingTop = 60f;
                sheetSafeArea.style.paddingRight = 12f;
                sheetSafeArea.style.paddingBottom = 84f;
                visualCapture = CoreNeutralSceneCapture.BeginForFixedViewport(page.Document, viewport,
                    "Existing MobileSettingsPresenter contract fixture, Japanese UI, fixed fake cloud summaries, " +
                    "default ExperienceSettings and no-op callbacks; no account, cloud or save operation.");
                yield return null;
                yield return null;

                Rect safe = InsetRect(page.Shell.SafeArea.worldBound, page.Shell.SafeArea.resolvedStyle);
                Assert.That((Color32)page.Shell.Root.resolvedStyle.backgroundColor,
                    Is.EqualTo(new Color32(242, 247, 248, 255)));
                Assert.That((Color32)page.UiLanguageAction.Root.resolvedStyle.backgroundColor,
                    Is.EqualTo(new Color32(242, 247, 248, 255)));
                AssertContained(safe, page.TopBar.Root.worldBound, "top bar");
                AssertContained(safe, page.PrimaryNavigation.BottomNavigation.Root.worldBound, "bottom navigation");
                foreach (MobileDestination destination in new[] { MobileDestination.Home, MobileDestination.Gacha,
                             MobileDestination.Collection, MobileDestination.Content })
                {
                    MobileActionControl action = page.PrimaryNavigation.GetAction(destination);
                    Assert.That(action.Root.resolvedStyle.height,
                        Is.GreaterThanOrEqualTo(MobileUiTokens.MinimumTouchTarget - 0.5f), destination.ToString());
                    AssertContained(safe, action.Root.worldBound, destination.ToString());
                }
                List<VisualElement> hubRows = page.Scroll.Query<VisualElement>(className: "settings-hub__row").ToList();
                Assert.That(hubRows, Has.Count.EqualTo(6));
                foreach (VisualElement row in hubRows)
                {
                    Label summary = row.Q<Label>(className: "settings-hub__summary");
                    Assert.That(summary.worldBound.width, Is.GreaterThan(row.worldBound.width * 0.36f), row.name);
                    AssertContained(row.worldBound, summary.worldBound, row.name);
                }
                fontScale.Set(2f);
                yield return null;
                foreach (VisualElement row in hubRows)
                {
                    Label summary = row.Q<Label>(className: "settings-hub__summary");
                    Assert.That(summary.resolvedStyle.fontSize, Is.EqualTo(32f).Within(0.1f), row.name);
                    AssertContained(row.worldBound, summary.worldBound, row.name);
                }
                fontScale.Set(1f);
                yield return null;
                if (visualCapture != null)
                    yield return visualCapture.Capture("settings", "japanese-settings-top", page.Shell.Root);

                yield return OpenSettingsSection(page, "account");
                page.Shell.SafeArea.RemoveFromClassList("mobile-layout--compact");
                page.Scroll.ScrollTo(page.MergeAction.Root);
                yield return null;
                yield return null;
                Assert.That(page.Scroll.contentViewport.worldBound.Contains(page.MergeAction.Root.worldBound.center), Is.True);
                Assert.That(page.MergeAction.Root.resolvedStyle.height,
                    Is.GreaterThanOrEqualTo(MobileUiTokens.MinimumTouchTarget - 0.5f));
                Assert.That(page.CloudDescription.resolvedStyle.whiteSpace, Is.EqualTo(WhiteSpace.Normal));
                AssertCloudChoicesStacked(page);

                page.Shell.SafeArea.AddToClassList("mobile-layout--compact");
                viewport.style.width = 420f;
                viewport.style.height = 800f;
                fontScale.Set(2f);
                yield return null;
                yield return null;
                AssertCloudChoicesStacked(page);
                page.Scroll.ScrollTo(page.MergeAction.Root);
                yield return null;
                yield return null;
                Assert.That(page.Scroll.contentViewport.worldBound.Contains(page.MergeAction.Root.worldBound.center), Is.True,
                    $"Narrow 200% merge bounds={page.MergeAction.Root.worldBound}; " +
                    $"viewport={page.Scroll.contentViewport.worldBound}; offset={page.Scroll.scrollOffset}");
                Assert.That(page.Scroll.scrollOffset.x, Is.EqualTo(0f).Within(0.5f));
                viewport.style.width = 720f;
                viewport.style.height = 1600f;
                fontScale.Set(1f);
                yield return null;

                yield return OpenSettingsSection(page, "diagnostics");
                page.Scroll.ScrollTo(page.ClearDiagnosticsAction.Root);
                yield return null;
                yield return null;
                Assert.That(page.Scroll.contentViewport.worldBound.Contains(
                    page.ClearDiagnosticsAction.Root.worldBound.center), Is.True);
                Assert.That(page.ClearDiagnosticsAction.Root.resolvedStyle.height,
                    Is.GreaterThanOrEqualTo(MobileUiTokens.MinimumTouchTarget - 0.5f));

                page.Confirmation.Show(
                    CardUiText.Get("settings.recovery.confirm.title"),
                    CardUiText.Get("settings.recovery.confirm.body"),
                    CardUiText.Get("settings.recovery.action.confirm"),
                    CardUiText.Get("common.action.cancel"),
                    () => { },
                    null,
                    true);
                yield return null;
                yield return null;
                yield return new WaitForSecondsRealtime(0.25f);
                AssertContained(InsetRect(sheetSafeArea.worldBound, sheetSafeArea.resolvedStyle),
                    page.Confirmation.Sheet.Panel.worldBound, "confirmation sheet safe area");
                AssertContained(page.Confirmation.Sheet.Scroll.contentViewport.worldBound,
                    page.Confirmation.DangerConfirm.Root.worldBound, "confirmation action viewport");
                Assert.That(page.Confirmation.DangerConfirm.Root.resolvedStyle.height,
                    Is.GreaterThanOrEqualTo(MobileUiTokens.MinimumTouchTarget - 0.5f));
                if (visualCapture != null)
                    yield return visualCapture.Capture("settings-confirmation", "japanese-confirmation-open",
                        page.Confirmation.Sheet.Panel);
            }
            finally
            {
                visualCapture?.Dispose();
                if (originalLocale != null)
                    LocalizationSettings.SelectedLocale = originalLocale;
                page?.Dispose();
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        [UnityTest]
        public IEnumerator SettingsBack_PreservesSourceOnFailureAndClosesConfirmationBeforeLeaving()
        {
            try
            {
                foreach (MobileDestination source in new[] { MobileDestination.Home, MobileDestination.Gacha,
                             MobileDestination.Collection, MobileDestination.Content })
                {
                    SettingsReturnNavigation.Remember(source);
                    ContentReturnNavigation.RememberCurrentScene("003_GachaScene");
                    yield return SceneManager.LoadSceneAsync("005_SettingScene", LoadSceneMode.Single);
                    yield return null;
                    yield return null;
                    MonoBehaviour controller = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                            FindObjectsInactive.Include, FindObjectsSortMode.None)
                        .Single(component => component.GetType().Name == "MainMenuBackController");
                    sceneToUnload = controller.gameObject.scene;
                    var page = (MobileSettingsPresenter)controller.GetType().GetProperty("SettingsPresenter")
                        .GetValue(controller);
                    MethodInfo back = controller.GetType().GetMethod("TryHandleBack");
                    Assert.That(back, Is.Not.Null);
                    var routes = new List<string>();
                    SetPrivateField(controller, "sceneLoaderOverrideForTests", new Action<string>(routes.Add));

                    yield return OpenSettingsSection(page, "feedback");
                    int cancelled = 0;
                    page.Confirmation.Show("Return test", "No data changes", "Confirm", "Cancel",
                        () => Assert.Fail("Back must not confirm a destructive action"), () => cancelled++);
                    yield return null;
                    using (NavigationCancelEvent cancel = NavigationCancelEvent.GetPooled())
                        page.Document.rootVisualElement.SendEvent(cancel);
                    Assert.That(cancelled, Is.EqualTo(1));
                    Assert.That(page.Confirmation.IsVisible, Is.False);
                    Assert.That(routes, Is.Empty);

                    SetPrivateField(controller, "busy", true);
                    Assert.That((bool)back.Invoke(controller, null), Is.True,
                        "A busy page must consume Back so a lower page cannot navigate away.");
                    Assert.That(routes, Is.Empty);
                    SetPrivateField(controller, "busy", false);
                    Assert.That(page.Scroll.Q("settings-hub").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                    SendKeyboardActivate(page.BackAction.Root);
                    yield return WaitFor(() => page.Scroll.Q("settings-hub").resolvedStyle.display == DisplayStyle.Flex);
                    Assert.That(routes, Is.Empty, "Back in a section must restore Settings before leaving the scene.");
                    SetPrivateField(controller, "sceneLoaderOverrideForTests", new Action<string>(
                        _ => throw new InvalidOperationException("Fixture scene unavailable")));
                    Assert.DoesNotThrow(() => back.Invoke(controller, null));
                    Assert.That(SettingsReturnNavigation.PeekOrDefault(), Is.EqualTo(source));
                    Assert.That(page.PrimaryNavigation.GetAction(MobileDestination.Home).IsEnabled, Is.True);
                    yield return null;
                    Assert.That(page.NavigationStatus.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                    Assert.That(page.NavigationStatus.text, Is.EqualTo(CardUiText.Get("common.navigation.failed")));
                    Assert.That(page.NavigationStatus.text, Does.Not.Contain("Fixture scene unavailable"));

                    SetPrivateField(controller, "sceneLoaderOverrideForTests", new Action<string>(routes.Add));
                    // Exercise the actual top-bar callback, then ensure a second request cannot leave twice.
                    SendKeyboardActivate(page.TopBar.Root.Q<VisualElement>("settings-back-action"));
                    Assert.That(routes, Is.EqualTo(new[] { MobilePrimaryNavigation.SceneName(source) }));
                    Assert.That((bool)back.Invoke(controller, null), Is.True,
                        "A pending navigation consumes repeated Back without starting a second load.");
                    Assert.That(routes.Count, Is.EqualTo(1));
                    Assert.That(SettingsReturnNavigation.PeekOrDefault(), Is.EqualTo(MobileDestination.Home));
                    if (source == MobileDestination.Content)
                        Assert.That(ContentReturnNavigation.PeekOrDefault("002_MainMenuScene"),
                            Is.EqualTo("003_GachaScene"), "Returning to Content must preserve its earlier caller.");
                }
            }
            finally
            {
                SettingsReturnNavigation.Clear();
                ContentReturnNavigation.Clear();
            }
        }

        private static MobileSettingsCallbacks Callbacks() => new MobileSettingsCallbacks
        {
            CycleUiLanguage = () => { }, CycleCardLanguage = () => { }, ToggleSound = () => { },
            ToggleReduceMotion = () => { }, ToggleHaptics = () => { }, CycleAnimationSpeed = () => { },
            ToggleWifiOnly = () => { }, ExportSave = () => { }, ChooseImport = () => { },
            ConfirmImport = () => { }, ExportDiagnostics = () => { }, ClearDiagnostics = () => { },
            ConnectIdentity = () => { }, KeepLocal = () => { },
            UseCloud = () => { }, SafeMerge = () => { }, Navigate = _ => { }
        };

        private static MobileSettingsCloudStateData PendingCloudState() => new MobileSettingsCloudStateData(
            true,
            false,
            new MobileSettingsProgressSummaryData(DateTime.UtcNow, 3, 9, 2, 1),
            new MobileSettingsProgressSummaryData(DateTime.UtcNow.AddMinutes(-5), 4, 12, 3, 2));

        private static MobileActionControl CloudAction(
            MobileSettingsPresenter page,
            MobileSettingsCloudChoice choice) => choice switch
        {
            MobileSettingsCloudChoice.KeepLocal => page.KeepLocalAction,
            MobileSettingsCloudChoice.UseCloud => page.UseCloudAction,
            _ => page.MergeAction
        };

        private static void SetPrivateField(MonoBehaviour target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, fieldName);
            field.SetValue(target, value);
        }

        private static void InvokePrivate(MonoBehaviour target, string methodName)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, methodName);
            method.Invoke(target, null);
        }

        private static void AssertPlayerTextDoesNotContain(MobileSettingsPresenter page, string sentinel)
        {
            string visibleText = string.Join("\n", page.Document.rootVisualElement.Query<Label>()
                .ToList()
                .Where(label => label.resolvedStyle.display != DisplayStyle.None)
                .Select(label => label.text));
            Assert.That(visibleText, Does.Not.Contain(sentinel));
            Assert.That(visibleText, Does.Not.Contain("C:\\Users\\secret"));
            Assert.That(visibleText, Does.Not.Contain("PRIVATE_EXCEPTION"));
        }

        private static void Tap(MobileActionControl control) => Tap(control.Root);

        private static void Tap(VisualElement control)
        {
            Vector2 position = control.worldBound.center;
            using (PointerDownEvent down = PointerDownEvent.GetPooled(new Event
                   {
                       type = EventType.MouseDown, button = 0, mousePosition = position
                   }))
            {
                control.SendEvent(down);
            }

            // Focusing a control inside a ScrollView may synchronously scroll it into view.
            // Release at the control's updated position so this remains a real inside tap.
            position = control.worldBound.center;
            using (PointerUpEvent up = PointerUpEvent.GetPooled(new Event
                   {
                       type = EventType.MouseUp, button = 0, mousePosition = position
                   }))
            {
                control.SendEvent(up);
            }
        }

        private static void SendKeyboardActivate(VisualElement control)
        {
            control.Focus();
            using (KeyDownEvent down = KeyDownEvent.GetPooled(new Event
                   {
                       type = EventType.KeyDown,
                       keyCode = KeyCode.Return
                   }))
                control.SendEvent(down);
            using (KeyUpEvent up = KeyUpEvent.GetPooled(new Event
                   {
                       type = EventType.KeyUp,
                       keyCode = KeyCode.Return
                   }))
                control.SendEvent(up);
        }

        private static IEnumerator WaitFor(Func<bool> condition, string message = null)
        {
            float deadline = Time.realtimeSinceStartup + 3f;
            while (!condition() && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(condition(), Is.True, message);
        }

        private static IEnumerator OpenSettingsSection(MobileSettingsPresenter page, string id)
        {
            yield return WaitFor(() => !page.Confirmation.IsVisible &&
                page.Confirmation.Root.resolvedStyle.display == DisplayStyle.None,
                "The preceding confirmation must finish closing before entering " + id);
            VisualElement hub = page.Scroll.Q("settings-hub");
            if (hub.resolvedStyle.display == DisplayStyle.None)
                SendKeyboardActivate(page.BackAction.Root);
            yield return WaitFor(() => hub.resolvedStyle.display == DisplayStyle.Flex,
                "Back must reveal the hub before entering " + id);
            VisualElement action = hub.Q("settings-open-" + id);
            Assert.That(action, Is.Not.Null, id);
            page.Scroll.ScrollTo(action);
            yield return null;
            Assert.That(page.Scroll.contentViewport.worldBound.Contains(action.worldBound.center), Is.True, id);
            Tap(action);
            yield return WaitFor(() => hub.resolvedStyle.display == DisplayStyle.None, "Tap must enter " + id);
            yield return null;
        }

        private static IEnumerator ScrollToAndTap(MobileSettingsPresenter page, MobileActionControl action)
        {
            page.Scroll.ScrollTo(action.Root);
            yield return null;
            yield return null;
            Tap(action);
            yield return null;
        }

        private static void SelectLocale(string localeId)
        {
            Locale locale = LocalizationSettings.AvailableLocales.Locales.FirstOrDefault(candidate =>
                candidate.Identifier.Code.StartsWith(localeId, StringComparison.OrdinalIgnoreCase));
            Assert.That(locale, Is.Not.Null);
            LocalizationSettings.SelectedLocale = locale;
        }

        private static UiToolkitSafeAreaBinding GetSafeAreaBinding(object shell)
        {
            FieldInfo field = shell.GetType().GetField(
                "safeAreaBinding",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (UiToolkitSafeAreaBinding)field.GetValue(shell);
        }

        private static Rect InsetRect(Rect outer, IResolvedStyle style) => new Rect(
            outer.xMin + style.paddingLeft,
            outer.yMin + style.paddingTop,
            outer.width - style.paddingLeft - style.paddingRight,
            outer.height - style.paddingTop - style.paddingBottom);

        private static void AssertCloudChoicesStacked(MobileSettingsPresenter page)
        {
            Rect card = page.CloudCard.worldBound;
            Rect local = page.KeepLocalAction.Root.worldBound;
            Rect cloud = page.UseCloudAction.Root.worldBound;
            Rect merge = page.MergeAction.Root.worldBound;
            AssertContained(card, local, "keep local");
            AssertContained(card, cloud, "use cloud");
            AssertContained(card, merge, "safe merge");
            Assert.That(cloud.yMin, Is.GreaterThanOrEqualTo(local.yMax - 0.5f));
            Assert.That(merge.yMin, Is.GreaterThanOrEqualTo(cloud.yMax - 0.5f));
        }

        private static void AssertContained(Rect outer, Rect inner, string label)
        {
            Assert.That(inner.xMin, Is.GreaterThanOrEqualTo(outer.xMin - 1f), label + " left");
            Assert.That(inner.yMin, Is.GreaterThanOrEqualTo(outer.yMin - 1f), label + " top");
            Assert.That(inner.xMax, Is.LessThanOrEqualTo(outer.xMax + 1f), label + " right");
            Assert.That(inner.yMax, Is.LessThanOrEqualTo(outer.yMax + 1f), label + " bottom");
        }

        private void DisableHeadlessVideo()
        {
            if (!captureHeadlessErrors)
                return;
            foreach (VideoPlayer player in UnityEngine.Object.FindObjectsByType<VideoPlayer>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                player.Stop();
                player.enabled = false;
            }
        }

        private void CaptureHeadlessError(string condition, string stackTrace, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
                return;
            if (condition == "RenderTexture.Create failed" ||
                condition == "Failed to set the active render target, ensure that it is a valid render target.")
                return;
            unexpectedHeadlessErrors.Add(condition + "\n" + stackTrace);
        }
    }
}
