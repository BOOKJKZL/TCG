using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Gacha.Application;
using Gacha.Domain;
using Gacha.Presentation;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

public sealed class MainMenuBackController : MonoBehaviour
{
    private static readonly string[] CardLanguageIds = { "en", "zh-cn", "ja" };
    private static readonly float[] AnimationSpeeds = { 0.5f, 1f, 1.5f, 2f };

    private MobileSettingsPresenter presenter;
    private LanguageSelectionService languages;
    private ExperienceSettingsService experience;
    private ContentDownloadPolicyService downloadPolicy;
    private InventoryRecoveryService recovery;
    private RecoveryDocumentPicker picker;
    private LocalDiagnosticLogStore diagnostics;
    private InventoryRecoveryPreview pendingPreview;
    private MobileSettingsRecoveryPreviewData pendingPreviewOverride;
    private string pendingImportPath;
    private string confirmationTitleKey, confirmationBodyKey, confirmationActionKey;
    private string languageStatusKey = "settings.language.status.ready";
    private string recoveryStatusKey = "settings.recovery.status.ready";
    private string experienceStatusKey = "settings.experience.auto_save";
    private string downloadStatusKey = "settings.download.status.ready";
    private string identityStatusKey;
    private string cloudStatusKey = "settings.cloud.status.none";
    private string diagnosticsStatusKey = "settings.diagnostics.status.ready";
    private bool recoveryStatusError;
    private bool languageStatusError;
    private bool experienceStatusError;
    private bool downloadStatusError;
    private bool identityStatusError;
    private bool cloudStatusError;
    private bool cloudSyncSucceeded;
    private bool diagnosticsStatusError;
    private bool navigationRequested;
    private bool navigationFailed;
    private bool busy;
    private bool pickerRequestActive;
    private bool destroyed;
    private int operationGeneration;
    private Action<string> sceneLoaderOverrideForTests;
    private MobileSettingsOperationOverrides operationOverridesForTests;

    public MobileSettingsPresenter SettingsPresenter => presenter;
    public bool IsBusy => busy;
    public bool HasPendingImport => pendingPreview != null || pendingPreviewOverride != null;

    private void Awake()
    {
        if (!ApplicationServices.IsConfigured)
            GameApplicationBootstrap.EnsureConfigured();
        HideLegacyCanvas();
    }

    private void Start()
    {
        languages = ApplicationServices.Languages;
        experience = ApplicationServices.ExperienceSettings;
        downloadPolicy = ApplicationServices.ContentDownloadPolicy;
        recovery = new InventoryRecoveryService();
        picker = RecoveryDocumentPicker.GetOrCreate();
        diagnostics = new LocalDiagnosticLogStore(
            Path.Combine(Application.persistentDataPath, "diagnostics"));

        presenter = new MobileSettingsPresenter(gameObject, new MobileSettingsCallbacks
        {
            CycleUiLanguage = CycleUiLanguage,
            CycleCardLanguage = CycleCardLanguage,
            ToggleSound = ToggleSound,
            ToggleReduceMotion = ToggleReduceMotion,
            ToggleHaptics = ToggleHaptics,
            CycleAnimationSpeed = CycleAnimationSpeed,
            ToggleWifiOnly = ToggleWifiOnly,
            ExportSave = ExportSave,
            ChooseImport = ChooseImport,
            ConfirmImport = RequestImportConfirmation,
            CloseRecoveryFlow = CloseRecoveryFlow,
            ExportDiagnostics = ExportDiagnostics,
            ClearDiagnostics = RequestClearDiagnostics,
            ConnectIdentity = ConnectIdentity,
            ReturnToGame = () => Navigate(SettingsReturnNavigation.PeekOrDefault()),
            KeepLocal = () => RequestCloudChoice(InventoryConflictChoice.KeepLocal),
            UseCloud = () => RequestCloudChoice(InventoryConflictChoice.UseCloud),
            SafeMerge = () => RequestCloudChoice(InventoryConflictChoice.SafeMerge),
            Back = MenuBtnClick,
            Navigate = Navigate
        });

        if (languages != null)
        {
            languages.UiLanguageChanged += OnUiLanguageChanged;
            languages.ContentLanguageChanged += OnContentLanguageChanged;
        }
        if (experience != null)
            experience.Changed += OnExperienceChanged;
        if (downloadPolicy != null)
            downloadPolicy.Changed += OnDownloadPreferencesChanged;
        if (picker != null)
            picker.BusyChanged += OnPickerBusyChanged;
        LocalizationSettings.SelectedLocaleChanged += OnSelectedLocaleChanged;
        CardUiText.TextChanged += RefreshAll;
        GameIdentityService.Changed += OnIdentityChanged;
        GameCloudConflictSession.Current.Changed += OnConflictChanged;
        if (Inventory.Instance != null)
            GameCloudConflictSession.Current.RefreshLocal(Inventory.Instance.Data);
        RefreshAll();
    }

    private void OnDestroy()
    {
        destroyed = true;
        operationGeneration++;
        if (languages != null)
        {
            languages.UiLanguageChanged -= OnUiLanguageChanged;
            languages.ContentLanguageChanged -= OnContentLanguageChanged;
        }
        if (experience != null)
            experience.Changed -= OnExperienceChanged;
        if (downloadPolicy != null)
            downloadPolicy.Changed -= OnDownloadPreferencesChanged;
        if (picker != null)
            picker.BusyChanged -= OnPickerBusyChanged;
        LocalizationSettings.SelectedLocaleChanged -= OnSelectedLocaleChanged;
        CardUiText.TextChanged -= RefreshAll;
        GameIdentityService.Changed -= OnIdentityChanged;
        GameCloudConflictSession.Current.Changed -= OnConflictChanged;
        if (pickerRequestActive)
        {
            if (operationOverridesForTests?.CancelPendingPicker != null)
                operationOverridesForTests.CancelPendingPicker();
            else
                picker?.CancelPending();
            pickerRequestActive = false;
        }
        presenter?.Dispose();
        presenter = null;
    }

    public void MenuBtnClick()
    {
        TryHandleBack();
    }

    public bool TryHandleBack()
    {
        if (destroyed)
            return false;
        if (presenter?.Confirmation.TryCancel() == true)
            return true;
        if (navigationRequested || busy)
            return true;
        if (presenter?.RecoveryFlowActive == true)
        {
            CloseRecoveryFlow();
            return true;
        }
        if (presenter?.TryCloseSection() == true)
            return true;
        Navigate(SettingsReturnNavigation.PeekOrDefault());
        return true;
    }

    private void CycleUiLanguage()
    {
        if (languages == null || languages.AvailableUiLanguageIds.Count == 0)
            return;
        int current = IndexOf(languages.AvailableUiLanguageIds, languages.UiLanguageId);
        try
        {
            languages.SelectUiLanguage(languages.AvailableUiLanguageIds[(current + 1) % languages.AvailableUiLanguageIds.Count]);
            languageStatusKey = "settings.language.status.saved";
            languageStatusError = false;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("UI language preference was not saved: " + exception);
            languageStatusKey = "settings.language.status.failed";
            languageStatusError = true;
        }
        RefreshAll();
    }

    private void CycleCardLanguage()
    {
        if (languages == null)
            return;
        int current = IndexOf(CardLanguageIds, languages.RequestedContentLanguageId);
        try
        {
            languages.SelectContentLanguage(CardLanguageIds[(current + 1) % CardLanguageIds.Length],
                ApplicationServices.Catalog?.Catalog);
            languageStatusKey = "settings.language.status.saved";
            languageStatusError = false;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Card language preference was not saved: " + exception);
            languageStatusKey = "settings.language.status.failed";
            languageStatusError = true;
        }
        RefreshAll();
    }

    private void ToggleSound() => UpdateExperience(
        () => experience?.SetSoundEnabled(!experience.Current.SoundEnabled),
        presenter?.SoundAction);

    private void ToggleReduceMotion() => UpdateExperience(
        () => experience?.SetReduceMotion(!experience.Current.ReduceMotion),
        presenter?.MotionAction);

    private void ToggleHaptics()
    {
        bool enabling = experience != null && !experience.Current.HapticsEnabled;
        UpdateExperience(
            () => experience?.SetHapticsEnabled(enabling),
            presenter?.HapticsAction);
        if (enabling && experience?.Current.HapticsEnabled == true)
            UIFeedbackService.Play(FeedbackCue.Confirm, true);
    }

    private void CycleAnimationSpeed()
    {
        if (experience == null)
            return;
        int current = Array.FindIndex(
            AnimationSpeeds,
            value => Math.Abs(value - experience.Current.AnimationSpeed) < 0.01f);
        float next = AnimationSpeeds[(Math.Max(0, current) + 1) % AnimationSpeeds.Length];
        UpdateExperience(() => experience.SetAnimationSpeed(next), presenter?.SpeedAction);
    }

    private void UpdateExperience(
        Func<ExperienceSettingsUpdateResult> update,
        MobileActionControl source)
    {
        if (busy || update == null)
            return;
        ExperienceSettingsUpdateResult result = update();
        if (result == null || !result.Succeeded)
        {
            Debug.LogWarning("Experience preference was not saved: " + result?.ErrorMessage);
            experienceStatusKey = "settings.experience.save_failed_safe";
            experienceStatusError = true;
            UIFeedbackService.Play(FeedbackCue.Error);
        }
        else
        {
            experienceStatusKey = "settings.experience.saved";
            experienceStatusError = false;
        }
        RefreshAll();
    }

    private void ToggleWifiOnly()
    {
        if (busy || downloadPolicy == null)
            return;
        try
        {
            downloadPolicy.SetWifiOnlyForLargeDownloads(!downloadPolicy.Current.WifiOnlyForLargeDownloads);
            downloadStatusKey = "settings.download.status.saved";
            downloadStatusError = false;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Download preference was not saved: " + exception);
            downloadStatusKey = "settings.download.status.failed";
            downloadStatusError = true;
            UIFeedbackService.Play(FeedbackCue.Error);
        }
        RefreshAll();
    }

    private void ExportSave() => ExportRecoverySave(keepImportPreview: false);

    private void ExportRecoverySave(bool keepImportPreview)
    {
        if (busy || (keepImportPreview && !HasPendingImport))
            return;
        UnityPlayerRecoveryTarget target = null;
        if (operationOverridesForTests == null && !TryCreateRecoveryTarget(out target))
            return;
        if (operationOverridesForTests != null && !RecoveryAvailable())
        {
            SetRecoveryUnavailable();
            return;
        }
        MobileActionControl source = keepImportPreview ? presenter.ConfirmImportAction : presenter.ExportAction;
        int generation = BeginBusy(source);
        try
        {
            pickerRequestActive = true;
            Action<MobileSettingsOperationResult> completed = result =>
            {
                pickerRequestActive = false;
                if (!CanComplete(generation))
                    return;
                EndBusy(source);
                if (result != null && result.Succeeded)
                {
                    Debug.Log("Recovery export completed through the document picker.");
                    recoveryStatusKey = keepImportPreview
                        ? "settings.recovery.status.exported_current"
                        : "settings.recovery.status.exported_safe";
                    recoveryStatusError = false;
                    if (!keepImportPreview)
                        presenter.ShowRecoveryPage(MobileSettingsRecoveryPage.Exported);
                    UIFeedbackService.Play(FeedbackCue.Confirm);
                }
                else if (result != null && result.Cancelled)
                {
                    recoveryStatusKey = "settings.recovery.status.cancelled";
                    recoveryStatusError = false;
                    UIFeedbackService.Play(FeedbackCue.Back);
                }
                else
                {
                    Debug.LogWarning("Recovery export picker failed: " + result?.DeveloperDetail);
                    SetRecoveryFailure();
                }
                RefreshAll();
                if (keepImportPreview)
                    presenter.RestoreRecoveryConfirmFocus();
            };
            if (operationOverridesForTests?.ExportRecovery != null)
            {
                operationOverridesForTests.ExportRecovery(completed);
            }
            else
            {
                string directory = StagingDirectory();
                Directory.CreateDirectory(directory);
                string fileName = "universal-gacha-save-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + ".gachasave";
                string stagingPath = Path.Combine(directory, fileName);
                recovery.Export(stagingPath, target.Capture(), RecoveryInstallIdentity.GetOrCreate());
                picker.CreateDocument(stagingPath, fileName, result => completed(ToMobileResult(result)));
            }
        }
        catch (Exception exception)
        {
            pickerRequestActive = false;
            Debug.LogWarning("Recovery export failed: " + exception);
            EndBusy(source);
            SetRecoveryFailure();
            RefreshAll();
            if (keepImportPreview)
                presenter.RestoreRecoveryConfirmFocus();
        }
    }

    private void ChooseImport()
    {
        if (busy || (operationOverridesForTests == null && (recovery == null || picker == null)))
            return;
        if (!RecoveryAvailable())
        {
            SetRecoveryUnavailable();
            return;
        }
        MobileActionControl source = presenter.RecoveryPage == MobileSettingsRecoveryPage.ImportFailed
            ? presenter.RetryImportAction
            : presenter.ImportAction;
        int generation = BeginBusy(source);
        try
        {
            pickerRequestActive = true;
            Action<MobileSettingsOperationResult> completed = result =>
            {
                pickerRequestActive = false;
                if (!CanComplete(generation))
                    return;
                EndBusy(source);
                if (result != null && result.Succeeded)
                    PreviewImport(result.Path);
                else if (result != null && result.Cancelled)
                {
                    recoveryStatusKey = "settings.recovery.status.cancelled";
                    recoveryStatusError = false;
                    UIFeedbackService.Play(FeedbackCue.Back);
                }
                else
                {
                    Debug.LogWarning("Recovery import picker failed: " + result?.DeveloperDetail);
                    ShowImportFailure();
                }
                RefreshAll();
            };
            if (operationOverridesForTests?.ChooseImport != null)
            {
                operationOverridesForTests.ChooseImport(completed);
            }
            else
            {
                string directory = StagingDirectory();
                Directory.CreateDirectory(directory);
                string destination = Path.Combine(directory, "incoming-preview.gachasave");
                picker.OpenDocument(destination, result => completed(ToMobileResult(result)));
            }
        }
        catch (Exception exception)
        {
            pickerRequestActive = false;
            Debug.LogWarning("Recovery import picker failed: " + exception);
            EndBusy(source);
            ShowImportFailure();
            RefreshAll();
        }
    }

    public bool PreviewImport(string path)
    {
        if (busy || string.IsNullOrWhiteSpace(path))
            return false;
        try
        {
            if (operationOverridesForTests?.PreviewRecovery != null)
            {
                pendingPreviewOverride = operationOverridesForTests.PreviewRecovery(path);
                pendingPreview = null;
                if (pendingPreviewOverride == null)
                    throw new InvalidOperationException("The recovery preview was unavailable.");
            }
            else
            {
                pendingPreview = recovery.Preview(path);
                pendingPreviewOverride = null;
            }
            pendingImportPath = path;
            recoveryStatusKey = "settings.recovery.status.preview_ready";
            recoveryStatusError = false;
            presenter.ShowRecoveryPage(MobileSettingsRecoveryPage.Preview);
            UIFeedbackService.Play(FeedbackCue.Confirm);
            RefreshAll();
            return true;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Recovery preview failed: " + exception);
            ShowImportFailure();
            RefreshAll();
            return false;
        }
    }

    private void RequestImportConfirmation()
    {
        if (busy || !HasPendingImport || string.IsNullOrWhiteSpace(pendingImportPath))
            return;
        confirmationTitleKey = "settings.recovery.confirm.title";
        confirmationBodyKey = "settings.recovery.confirm.body_with_export";
        confirmationActionKey = "settings.recovery.action.confirm";
        presenter.Confirmation.Show(
            CardUiText.Get(confirmationTitleKey),
            CardUiText.Get(confirmationBodyKey),
            CardUiText.Get(confirmationActionKey),
            CardUiText.Get("common.action.cancel"),
            () => ConfirmImport(),
            null,
            destructive: true,
            alternativeLabel: CardUiText.Get("settings.recovery.action.export_current"),
            onAlternative: () => ExportRecoverySave(keepImportPreview: true));
    }

    public bool ConfirmImport()
    {
        if (busy || !HasPendingImport || string.IsNullOrWhiteSpace(pendingImportPath))
        {
            return false;
        }
        UnityPlayerRecoveryTarget target = null;
        if (operationOverridesForTests == null && !TryCreateRecoveryTarget(out target))
            return false;
        BeginBusy(presenter.ConfirmImportAction);
        try
        {
            bool restored;
            if (operationOverridesForTests?.RestoreRecovery != null)
            {
                restored = operationOverridesForTests.RestoreRecovery(pendingImportPath);
            }
            else
            {
                string backupDirectory = Path.Combine(Application.persistentDataPath, "Recovery", "Backups");
                Directory.CreateDirectory(backupDirectory);
                string backupPath = Path.Combine(
                    backupDirectory,
                    "pre-import-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff") + ".gachasave");
                restored = recovery.Restore(
                    pendingImportPath,
                    backupPath,
                    target,
                    RecoveryInstallIdentity.GetOrCreate()) != null;
            }
            if (!restored)
                throw new InvalidOperationException("The recovery import did not complete.");
            Debug.Log("Recovery import completed with a verified safety backup.");
            pendingPreview = null;
            pendingPreviewOverride = null;
            pendingImportPath = null;
            recoveryStatusKey = "settings.recovery.status.imported_safe";
            recoveryStatusError = false;
            EndBusy(presenter.ConfirmImportAction);
            presenter.ShowRecoveryPage(MobileSettingsRecoveryPage.Restored);
            ShowRestoredCardArtwork();
            UIFeedbackService.Play(FeedbackCue.CollectionNew, true);
            if (CloudSaveServiceWrapper.IsReady && Inventory.Instance != null)
                _ = CloudSaveServiceWrapper.SaveInventoryAsync(Inventory.Instance.Data);
            RefreshAll();
            return true;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Recovery import failed: " + exception);
            EndBusy(presenter.ConfirmImportAction);
            SetRecoveryFailure();
            RefreshAll();
            return false;
        }
    }

    private void ShowRestoredCardArtwork()
    {
        try
        {
            var catalog = ApplicationServices.Catalog?.Catalog;
            var cards = Inventory.Instance?.Data?.Cards;
            var images = ApplicationServices.Images;
            if (catalog != null && cards != null && images != null)
            {
                PrintingDefinition[] examples = cards.Where(pair => pair.Value > 0)
                    .Select(pair => catalog.Printings.TryGetValue(pair.Key, out var printing) ? printing : null)
                    .Where(printing => printing != null)
                    .OrderBy(printing => string.IsNullOrWhiteSpace(printing.ImageRelativePath))
                    .ThenBy(printing => printing.Id, StringComparer.Ordinal)
                    .Take(3)
                    .ToArray();
                presenter.ShowRestoredArtwork(images, examples);
                return;
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Could not display artwork for restored cards: " + exception.GetType().Name);
        }
        presenter.ShowRestoredArtwork(null, Array.Empty<PrintingDefinition>());
    }

    private void ExportDiagnostics()
    {
        if (busy || presenter.DiagnosticsResultActive || !DiagnosticsAvailable())
            return;
        int generation = BeginBusy(presenter.ExportDiagnosticsAction);
        try
        {
            pickerRequestActive = true;
            Action<MobileSettingsOperationResult> completed = result =>
            {
                if (!CanComplete(generation) || !busy)
                    return;
                pickerRequestActive = false;
                EndBusy(presenter.ExportDiagnosticsAction);
                if (result != null && result.Succeeded)
                {
                    diagnosticsStatusKey = "settings.diagnostics.status.exported_safe";
                    diagnosticsStatusError = false;
                    ShowDiagnosticsExportResult();
                    UIFeedbackService.Play(FeedbackCue.Confirm);
                }
                else if (result != null && result.Cancelled)
                {
                    diagnosticsStatusKey = "settings.diagnostics.status.cancelled";
                    diagnosticsStatusError = false;
                    UIFeedbackService.Play(FeedbackCue.Back);
                }
                else
                {
                    Debug.LogWarning("Diagnostic export picker failed: " + result?.DeveloperDetail);
                    SetDiagnosticsFailure();
                }
                RefreshAll();
            };
            if (operationOverridesForTests?.ExportDiagnostics != null)
            {
                operationOverridesForTests.ExportDiagnostics(completed);
            }
            else
            {
                string directory = StagingDirectory();
                Directory.CreateDirectory(directory);
                string fileName = "universal-gacha-diagnostics-" +
                                  DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + ".json";
                string stagingPath = Path.Combine(directory, fileName);
                diagnostics.Export(stagingPath);
                picker.CreateDocument(stagingPath, fileName, result => completed(ToMobileResult(result)));
            }
        }
        catch (Exception exception)
        {
            pickerRequestActive = false;
            Debug.LogWarning("Diagnostic export failed: " + exception);
            EndBusy(presenter.ExportDiagnosticsAction);
            SetDiagnosticsFailure();
            RefreshAll();
        }
    }

    private void ShowDiagnosticsExportResult()
    {
        UniversalCatalog catalog = ApplicationServices.Catalog?.Catalog;
        IContentImageSource images = ApplicationServices.Images;
        if (catalog == null || images == null)
        {
            presenter.ShowDiagnosticsResult(null, Array.Empty<PrintingDefinition>());
            return;
        }

        string language = languages?.ContentLanguage?.ResolvedLanguageId;
        var displayedItems = new HashSet<string>(StringComparer.Ordinal);
        PrintingDefinition[] examples = catalog.Sets.Keys.OrderBy(id => id, StringComparer.Ordinal)
            .SelectMany(id => catalog.GetPrintings(id, language))
            .Where(printing => !string.IsNullOrWhiteSpace(printing.ImageRelativePath) && displayedItems.Add(printing.ItemId))
            .Take(3).ToArray();
        presenter.ShowDiagnosticsResult(images, examples);
    }

    private void RequestClearDiagnostics()
    {
        if (busy || !DiagnosticsAvailable())
            return;
        confirmationTitleKey = "settings.diagnostics.confirm.title";
        confirmationBodyKey = "settings.diagnostics.confirm.body";
        confirmationActionKey = "settings.diagnostics.action.clear";
        presenter.Confirmation.Show(
            CardUiText.Get("settings.diagnostics.confirm.title"),
            CardUiText.Get("settings.diagnostics.confirm.body"),
            CardUiText.Get("settings.diagnostics.action.clear"),
            CardUiText.Get("common.action.cancel"),
            ConfirmClearDiagnostics,
            null,
            true);
    }

    private void ConfirmClearDiagnostics()
    {
        if (busy || !DiagnosticsAvailable())
            return;
        BeginBusy(presenter.ClearDiagnosticsAction);
        try
        {
            if (operationOverridesForTests?.ClearDiagnostics != null)
                operationOverridesForTests.ClearDiagnostics();
            else
                diagnostics.Clear();
            diagnosticsStatusKey = "settings.diagnostics.status.cleared";
            diagnosticsStatusError = false;
            EndBusy(presenter.ClearDiagnosticsAction);
            UIFeedbackService.Play(FeedbackCue.Confirm);
            RefreshAll();
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Diagnostic clear failed: " + exception);
            EndBusy(presenter.ClearDiagnosticsAction);
            SetDiagnosticsFailure();
            RefreshAll();
        }
    }

    private async void ConnectIdentity()
    {
        if (busy || GetIdentityStatus().State != MobileSettingsIdentityState.Available ||
            GetCloudState().HasPending)
        {
            return;
        }
        int generation = BeginBusy(presenter.IdentityAction);
        cloudSyncSucceeded = false;
        identityStatusKey = "settings.identity.status.connecting";
        identityStatusError = false;
        RefreshAll();
        MobileSettingsIdentityResultData result;
        try
        {
            result = operationOverridesForTests?.ConnectIdentity != null
                ? await operationOverridesForTests.ConnectIdentity()
                : ToMobileIdentityResult(await GameIdentityService.ConnectAsync());
        }
        catch (Exception exception)
        {
            if (!CanComplete(generation))
                return;
            Debug.LogWarning("Player identity connection failed: " + exception);
            EndBusy(presenter.IdentityAction);
            identityStatusKey = "settings.identity.status.failed_safe";
            identityStatusError = true;
            UIFeedbackService.Play(FeedbackCue.Error);
            RefreshAll();
            return;
        }
        if (!CanComplete(generation))
            return;
        EndBusy(presenter.IdentityAction);
        switch (result?.Outcome ?? MobileSettingsIdentityOutcome.Failed)
        {
            case MobileSettingsIdentityOutcome.Linked:
                identityStatusKey = null;
                cloudStatusError = false;
                cloudSyncSucceeded = true;
                identityStatusError = false;
                UIFeedbackService.Play(FeedbackCue.CollectionNew, true);
                break;
            case MobileSettingsIdentityOutcome.CloudPending:
                Debug.LogWarning("Player identity linked with pending cloud sync: " + result.DeveloperDetail);
                identityStatusKey = "settings.identity.status.cloud_pending_safe";
                identityStatusError = true;
                UIFeedbackService.Play(FeedbackCue.Error);
                break;
            case MobileSettingsIdentityOutcome.ConflictPending:
                identityStatusKey = "settings.identity.status.conflict";
                identityStatusError = false;
                break;
            case MobileSettingsIdentityOutcome.SetupRequired:
                identityStatusKey = "settings.identity.status.setup_required";
                identityStatusError = false;
                break;
            default:
                Debug.LogWarning("Player identity was not changed: " + result?.DeveloperDetail);
                identityStatusKey = "settings.identity.status.failed_safe";
                identityStatusError = true;
                UIFeedbackService.Play(FeedbackCue.Error);
                break;
        }
        RefreshAll();
        if (result?.Outcome == MobileSettingsIdentityOutcome.Linked ||
            result?.Outcome == MobileSettingsIdentityOutcome.CloudPending)
            presenter.FocusConnectedHeading();
    }

    private void RequestCloudChoice(InventoryConflictChoice choice)
    {
        if (busy || !GetCloudState().HasPending)
            return;
        confirmationTitleKey = "settings.cloud.confirm.title";
        confirmationBodyKey = "settings.cloud.confirm.body";
        confirmationActionKey = CloudActionKey(choice);
        presenter.Confirmation.Show(
            CardUiText.Get("settings.cloud.confirm.title"),
            CardUiText.Get("settings.cloud.confirm.body"),
            CardUiText.Get(CloudActionKey(choice)),
            CardUiText.Get("common.action.cancel"),
            () => ResolveCloudChoice(choice),
            null,
            choice == InventoryConflictChoice.UseCloud);
    }

    private async void ResolveCloudChoice(InventoryConflictChoice choice)
    {
        if (busy || !GetCloudState().HasPending)
            return;
        int generation = BeginBusy(CloudAction(choice));
        cloudStatusKey = "settings.cloud.status.resolving";
        cloudStatusError = false;
        cloudSyncSucceeded = false;
        RefreshAll();
        if (operationOverridesForTests?.ResolveCloud == null)
        {
            try
            {
                CreateCloudSafetyBackup();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Cloud conflict safety backup failed: " + exception);
                EndBusy(CloudAction(choice));
                ShowCloudResolutionFailure("settings.cloud.status.backup_failed_safe");
                return;
            }
        }

        MobileSettingsOperationResult result;
        bool restoredLocalProgress = false;
        try
        {
            if (operationOverridesForTests?.ResolveCloud != null)
            {
                result = await operationOverridesForTests.ResolveCloud(ToMobileCloudChoice(choice));
            }
            else
            {
                InventoryConflictResolutionResult resolved = await GameCloudConflictSession.Current.ResolveAsync(
                    choice,
                    new UnityInventoryConflictTarget());
                result = new MobileSettingsOperationResult(resolved.Succeeded, developerDetail: resolved.Error);
                restoredLocalProgress = resolved.LocalProgressRestored;
            }
        }
        catch (Exception exception)
        {
            if (!CanComplete(generation))
                return;
            Debug.LogWarning("Cloud conflict resolution failed: " + exception);
            EndBusy(CloudAction(choice));
            ShowCloudResolutionFailure("settings.cloud.failure.unverified");
            return;
        }
        if (!CanComplete(generation))
            return;
        EndBusy(CloudAction(choice));
        if (result != null && result.Succeeded)
        {
            cloudStatusKey = "settings.cloud.status.resolved_safe";
            cloudStatusError = false;
            cloudSyncSucceeded = true;
            if (identityStatusKey == "settings.identity.status.conflict")
                identityStatusKey = null;
            IContentImageSource images = ApplicationServices.Images;
            PrintingDefinition[] printings = GetOwnedSyncArtwork(images);
            presenter.ShowCloudResult(images, printings);
            if (GetIdentityStatus().State == MobileSettingsIdentityState.Connected)
                presenter.ShowConnectedArtwork(images, printings);
            UIFeedbackService.Play(FeedbackCue.CollectionNew, true);
        }
        else
        {
            Debug.LogWarning("Cloud conflict resolution failed: " + result?.DeveloperDetail);
            ShowCloudResolutionFailure(restoredLocalProgress
                ? "settings.cloud.failure.local_preserved" : "settings.cloud.failure.unverified");
            return;
        }
        RefreshAll();
    }

    private void ShowCloudResolutionFailure(string noticeKey)
    {
        cloudStatusKey = noticeKey;
        cloudStatusError = true;
        UIFeedbackService.Play(FeedbackCue.Error);
        presenter.ShowCloudFailure(noticeKey);
        RefreshAll();
    }

    private void Navigate(MobileDestination destination)
    {
        if (destination == MobileDestination.Settings)
        {
            if (presenter?.TryCloseSection() == false)
                presenter.Scroll.scrollOffset = Vector2.zero;
            return;
        }
        if (navigationRequested || busy)
            return;
        navigationRequested = true;
        navigationFailed = false;
        operationGeneration++;
        presenter?.SetNavigationPending(destination);
        string sceneName = MobilePrimaryNavigation.SceneName(destination);
        if (destination == MobileDestination.Content)
        {
            // Content -> Settings -> Content must retain Content's original return source.
            MobileDestination source = SettingsReturnNavigation.PeekOrDefault();
            if (source != MobileDestination.Content)
                ContentReturnNavigation.RememberCurrentScene(MobilePrimaryNavigation.SceneName(source));
        }
        void Completed()
        {
            SettingsReturnNavigation.Clear();
            if (destination != MobileDestination.Content)
                ContentReturnNavigation.Clear();
        }
        void Failed(Exception exception)
        {
            if (destroyed)
                return;
            navigationRequested = false;
            presenter?.ClearNavigationPending();
            navigationFailed = true;
            RefreshAll();
            Debug.LogWarning("Settings navigation failed: " + exception);
        }
        try
        {
            if (sceneLoaderOverrideForTests != null)
            {
                sceneLoaderOverrideForTests(sceneName);
                Completed();
            }
            else if (GameManager.Instance != null && GameManager.Instance.loadManager != null)
                GameManager.Instance.loadManager.LoadScene(sceneName, Completed, Failed);
            else
            {
                SceneManager.LoadScene(sceneName);
                Completed();
            }
        }
        catch (Exception exception)
        {
            Failed(exception);
        }
    }

    private void RefreshAll()
    {
        if (destroyed || presenter == null)
            return;
        ExperienceSettings currentExperience = experience?.Current ?? new ExperienceSettings();
        presenter.RefreshText(
            languages?.UiLanguageId ?? "en",
            languages?.RequestedContentLanguageId ?? "en",
            currentExperience,
            downloadPolicy?.Current.WifiOnlyForLargeDownloads ?? true);
        presenter.RefreshNavigationStatus(navigationRequested, navigationFailed);
        presenter.SetStatus(presenter.LanguageStatus, LanguageStatusText(), languageStatusError);
        presenter.SetStatus(presenter.ExperienceStatus, CardUiText.Get(experienceStatusKey), experienceStatusError);
        presenter.SetStatus(presenter.DownloadStatus, CardUiText.Get(downloadStatusKey), downloadStatusError);
        presenter.SetRecoveryPreview(pendingPreviewOverride ?? ToSettingsRecoveryPreview(pendingPreview));
        presenter.SetStatus(presenter.RecoveryStatus, CardUiText.Get(recoveryStatusKey), recoveryStatusError);
        bool showPreviewFeedback = presenter.RecoveryPage == MobileSettingsRecoveryPage.Preview &&
            recoveryStatusKey != "settings.recovery.status.preview_ready";
        presenter.SetRecoveryPreviewFeedback(
            showPreviewFeedback ? CardUiText.Get(recoveryStatusKey) : null, recoveryStatusError);
        MobileSettingsDiagnosticsData diagnosticStatus = GetDiagnosticsStatus();
        presenter.SetDiagnosticsSummary(
            FormatDiagnosticsSummary(diagnosticStatus),
            CardUiText.Get(diagnosticStatus.SaveProtectionActive
                ? "settings.diagnostics.save_protection.active"
                : "settings.diagnostics.save_protection.available"),
            diagnosticStatus.SaveProtectionActive);
        presenter.SetStatus(
            presenter.DiagnosticsStatus,
            CardUiText.Get(diagnosticsStatusKey),
            diagnosticsStatusError);
        RefreshIdentity();
        RefreshConflict();
        RefreshAvailability();
        if (presenter.Confirmation.IsVisible && confirmationTitleKey != null)
        {
            presenter.Confirmation.Sheet.Title.text = CardUiText.Get(confirmationTitleKey);
            presenter.Confirmation.Sheet.Body.text = CardUiText.Get(confirmationBodyKey);
            presenter.Confirmation.Confirm.SetLabel(CardUiText.Get(confirmationActionKey));
            presenter.Confirmation.DangerConfirm.SetLabel(CardUiText.Get(confirmationActionKey));
            presenter.Confirmation.Cancel.SetLabel(CardUiText.Get("common.action.cancel"));
        }
    }

    private string LanguageStatusText()
    {
        if (!languageStatusError && languages?.ContentLanguage is ContentLanguageSelection selection &&
            selection.UsedFallback)
        {
            string requested = CardUiText.LanguageName(selection.RequestedLanguageId);
            string resolved = CardUiText.LanguageName(selection.ResolvedLanguageId);
            if (requested != resolved)
                return CardUiText.Format("settings.language.fallback", requested, resolved);
        }
        return CardUiText.Get(languageStatusKey);
    }

    private void RefreshIdentity()
    {
        MobileSettingsIdentityStatusData status = GetIdentityStatus();
        string stateText = status.State switch
        {
            MobileSettingsIdentityState.Connected when !string.IsNullOrWhiteSpace(status.RedactedIdentity) =>
                CardUiText.Format("settings.identity.status.connected", status.RedactedIdentity),
            MobileSettingsIdentityState.Connected => CardUiText.Get("settings.hub.connected"),
            MobileSettingsIdentityState.Available => CardUiText.Get("settings.identity.status.available"),
            MobileSettingsIdentityState.Busy => CardUiText.Get("settings.identity.status.connecting"),
            _ => CardUiText.Get("settings.identity.status.setup_required")
        };
        if (presenter.SetIdentitySummaryState(status.State))
        {
            IContentImageSource images = ApplicationServices.Images;
            presenter.ShowConnectedArtwork(images, GetOwnedSyncArtwork(images));
        }
        presenter.SetStatus(presenter.IdentityStatus, stateText, false);
        string feedback = CardUiText.Get(identityStatusKey);
        SetAccountStatus(presenter.IdentityFeedback, stateText == feedback ? null : feedback, identityStatusError);
    }

    private void RefreshConflict()
    {
        MobileSettingsCloudStateData state = GetCloudState();
        presenter.SetCloudVisible(state.HasPending);
        string status = null;
        if (!state.HasPending)
        {
            if (cloudStatusError)
                status = CardUiText.Get(cloudStatusKey);
            else if (cloudSyncSucceeded)
                status = CardUiText.Get("settings.cloud.result.heading");
        }
        SetAccountStatus(presenter.AccountSyncStatus, status, cloudStatusError);
        if (!state.HasPending)
            return;
        presenter.CloudLocalSummary.text = FormatCloudSummary(state.Local);
        presenter.CloudRemoteSummary.text = FormatCloudSummary(state.Cloud);
        if (cloudStatusError || cloudStatusKey == "settings.cloud.status.resolving")
            SetAccountStatus(presenter.CloudStatus, CardUiText.Get(cloudStatusKey), cloudStatusError);
        else
            SetAccountStatus(presenter.CloudStatus, null, false);
    }

    private void SetAccountStatus(Label label, string text, bool error)
    {
        presenter.SetStatus(label, text, error);
        label.EnableInClassList("is-hidden", string.IsNullOrEmpty(text));
    }

    private static PrintingDefinition[] GetOwnedSyncArtwork(IContentImageSource images)
    {
        var catalog = ApplicationServices.Catalog?.Catalog;
        var holdings = Inventory.Instance?.Data?.Cards;
        if (images == null || catalog == null || holdings == null)
            return Array.Empty<PrintingDefinition>();
        return holdings.Where(pair => pair.Value > 0)
            .Select(pair => catalog.Printings.TryGetValue(pair.Key, out var printing) ? printing : null)
            .Where(printing => printing != null && !string.IsNullOrWhiteSpace(printing.ImageRelativePath))
            .OrderBy(printing => printing.Id, StringComparer.Ordinal)
            .GroupBy(printing => printing.ItemId, StringComparer.Ordinal)
            .Select(group => group.First()).Take(3).ToArray();
    }

    private void RefreshAvailability()
    {
        if (presenter == null || navigationRequested)
            return;
        bool recoveryAvailable = RecoveryAvailable() && !PickerBusy();
        bool diagnosticsAvailable = DiagnosticsAvailable() && !PickerBusy();
        MobileSettingsIdentityState identity = GetIdentityStatus().State;
        MobileSettingsCloudStateData conflict = GetCloudState();
        bool conflictAvailable = conflict.HasPending && !conflict.IsResolving;
        presenter.ApplyAvailability(
            !busy,
            recoveryAvailable,
            HasPendingImport,
            diagnosticsAvailable,
            identity == MobileSettingsIdentityState.Available && !conflict.HasPending,
            conflictAvailable);
    }

    private bool TryCreateRecoveryTarget(out UnityPlayerRecoveryTarget target)
    {
        target = null;
        if (Inventory.Instance == null || languages == null || experience == null)
        {
            recoveryStatusKey = "settings.recovery.status.unavailable";
            recoveryStatusError = true;
            RefreshAll();
            return false;
        }
        target = new UnityPlayerRecoveryTarget(
            Inventory.Instance,
            LocalSaveService.CommitRecovery,
            languages,
            experience,
            null);
        return true;
    }

    private bool RecoveryAvailable() => operationOverridesForTests?.RecoveryAvailable != null
        ? operationOverridesForTests.RecoveryAvailable()
        : Inventory.Instance != null && ApplicationServices.IsConfigured;

    private bool PickerBusy() => operationOverridesForTests?.PickerBusy != null
        ? operationOverridesForTests.PickerBusy()
        : picker != null && picker.IsBusy;

    private bool DiagnosticsAvailable() => diagnostics != null ||
                                           operationOverridesForTests?.DiagnosticsStatus != null;

    private MobileSettingsDiagnosticsData GetDiagnosticsStatus()
    {
        try
        {
            if (operationOverridesForTests?.DiagnosticsStatus != null)
            {
                return operationOverridesForTests.DiagnosticsStatus() ??
                       DefaultDiagnosticsStatus();
            }
            LocalDiagnosticLogSummary summary = diagnostics?.GetSummary();
            return summary == null
                ? DefaultDiagnosticsStatus()
                : new MobileSettingsDiagnosticsData(
                    summary.FileCount,
                    summary.TotalBytes,
                    summary.MaximumAgeDays,
                    summary.MaximumBytes,
                    !LocalSaveService.IsAutomaticSaveEnabled);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Diagnostic status could not be read: " + exception);
            diagnosticsStatusKey = "settings.diagnostics.status.error_safe";
            diagnosticsStatusError = true;
            return DefaultDiagnosticsStatus();
        }
    }

    private static MobileSettingsDiagnosticsData DefaultDiagnosticsStatus() =>
        new MobileSettingsDiagnosticsData(
            0,
            0,
            LocalDiagnosticLogStore.DefaultMaximumAgeDays,
            LocalDiagnosticLogStore.DefaultMaximumBytes,
            !LocalSaveService.IsAutomaticSaveEnabled);

    private MobileSettingsIdentityStatusData GetIdentityStatus()
    {
        if (operationOverridesForTests?.IdentityStatus != null)
            return operationOverridesForTests.IdentityStatus() ??
                   new MobileSettingsIdentityStatusData(MobileSettingsIdentityState.SetupRequired);
        GameIdentityStatus status = GameIdentityService.GetStatus();
        MobileSettingsIdentityState state = status.Kind switch
        {
            GameIdentityStatusKind.Available => MobileSettingsIdentityState.Available,
            GameIdentityStatusKind.Connected => MobileSettingsIdentityState.Connected,
            GameIdentityStatusKind.Busy => MobileSettingsIdentityState.Busy,
            _ => MobileSettingsIdentityState.SetupRequired
        };
        return new MobileSettingsIdentityStatusData(state, status.RedactedIdentity);
    }

    private MobileSettingsCloudStateData GetCloudState()
    {
        if (operationOverridesForTests?.CloudState != null)
            return operationOverridesForTests.CloudState() ?? new MobileSettingsCloudStateData(false, false);
        InventoryConflictPreview preview = GameCloudConflictSession.Current.PendingPreview;
        return preview == null
            ? new MobileSettingsCloudStateData(false, GameCloudConflictSession.Current.IsResolving)
            : new MobileSettingsCloudStateData(
                true,
                GameCloudConflictSession.Current.IsResolving,
                ToMobileSummary(preview.Local),
                ToMobileSummary(preview.Cloud));
    }

    private void SetRecoveryUnavailable()
    {
        recoveryStatusKey = "settings.recovery.status.unavailable";
        recoveryStatusError = true;
        RefreshAll();
    }

    private int BeginBusy(MobileActionControl source)
    {
        busy = true;
        int generation = ++operationGeneration;
        source?.SetLoading(true);
        RefreshAvailability();
        return generation;
    }

    private void EndBusy(MobileActionControl source)
    {
        busy = false;
        source?.SetLoading(false);
        RefreshAvailability();
    }

    private bool CanComplete(int generation) =>
        !destroyed && generation == operationGeneration && presenter != null;

    private void SetRecoveryFailure()
    {
        recoveryStatusKey = "settings.recovery.status.error_safe";
        recoveryStatusError = true;
        UIFeedbackService.Play(FeedbackCue.Error);
    }

    private void ShowImportFailure()
    {
        pendingPreview = null;
        pendingPreviewOverride = null;
        pendingImportPath = null;
        SetRecoveryFailure();
        presenter.ShowRecoveryPage(MobileSettingsRecoveryPage.ImportFailed);
    }

    private void CloseRecoveryFlow()
    {
        if (busy)
            return;
        pendingPreview = null;
        pendingPreviewOverride = null;
        pendingImportPath = null;
        recoveryStatusKey = "settings.recovery.status.ready";
        recoveryStatusError = false;
        presenter.ShowRecoveryPage(MobileSettingsRecoveryPage.Tools);
        RefreshAll();
    }

    private void SetDiagnosticsFailure()
    {
        diagnosticsStatusKey = "settings.diagnostics.status.error_safe";
        diagnosticsStatusError = true;
        UIFeedbackService.Play(FeedbackCue.Error);
    }

    private void OnUiLanguageChanged(string _) => RefreshAll();
    private void OnContentLanguageChanged(ContentLanguageSelection _) => RefreshAll();
    private void OnExperienceChanged(ExperienceSettings _) => RefreshAll();
    private void OnDownloadPreferencesChanged(ContentDownloadPreferences _) => RefreshAll();
    private void OnPickerBusyChanged(bool _) => RefreshAvailability();
    private void OnSelectedLocaleChanged(Locale _)
    {
        presenter?.Confirmation.Hide();
        RefreshAll();
    }
    private void OnIdentityChanged() => RefreshAll();
    private void OnConflictChanged() => RefreshAll();

    private void HideLegacyCanvas()
    {
        foreach (GameObject sceneRoot in gameObject.scene.GetRootGameObjects())
        {
            foreach (Canvas canvas in sceneRoot.GetComponentsInChildren<Canvas>(true))
            {
                if (canvas != null && canvas.gameObject.scene == gameObject.scene)
                    canvas.gameObject.SetActive(false);
            }
        }
    }

    private void CreateCloudSafetyBackup()
    {
        if (!TryCreateRecoveryTarget(out UnityPlayerRecoveryTarget target))
            throw new InvalidOperationException("Player recovery services are unavailable.");
        string directory = Path.Combine(Application.persistentDataPath, "Recovery", "Backups");
        Directory.CreateDirectory(directory);
        string path = Path.Combine(
            directory,
            "pre-cloud-choice-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff") + ".gachasave");
        recovery.Export(path, target.Capture(), RecoveryInstallIdentity.GetOrCreate());
    }

    private static MobileSettingsRecoveryPreviewData ToSettingsRecoveryPreview(InventoryRecoveryPreview preview) =>
        preview == null ? null : new MobileSettingsRecoveryPreviewData(
            preview.CreatedAtUtc,
            preview.DistinctPrintingCount,
            preview.TotalCardCount,
            preview.TotalProductsOpened,
            preview.HistoryCount,
            preview.UiLanguageId,
            preview.ContentLanguageId);

    private static string FormatDiagnosticsSummary(MobileSettingsDiagnosticsData status) =>
        CardUiText.Format(
            "settings.diagnostics.summary",
            Math.Max(0, status.FileCount),
            FormatBytes(status.TotalBytes),
            Math.Max(1, status.MaximumAgeDays),
            FormatBytes(status.MaximumBytes));

    private static string FormatBytes(long bytes)
    {
        double safe = Math.Max(0L, bytes);
        if (safe >= 1024d * 1024d)
            return (safe / (1024d * 1024d)).ToString("0.##") + " MiB";
        if (safe >= 1024d)
            return (safe / 1024d).ToString("0.##") + " KiB";
        return ((long)safe) + " B";
    }

    private static string FormatCloudSummary(InventoryProgressSummary summary)
    {
        string time = summary.LastModifiedUtc == DateTime.MinValue
            ? "—"
            : summary.LastModifiedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
        return CardUiText.Format(
            "settings.cloud.summary",
            time,
            summary.DistinctPrintingCount,
            summary.TotalCardCount,
            summary.TotalProductsOpened,
            summary.HistoryCount);
    }

    private static string FormatCloudSummary(MobileSettingsProgressSummaryData summary)
    {
        if (summary == null)
            return CardUiText.Get("settings.cloud.status.none");
        string time = summary.LastModifiedUtc == DateTime.MinValue
            ? "\u2014"
            : summary.LastModifiedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
        return CardUiText.Format(
            "settings.cloud.summary",
            time,
            summary.DistinctPrintings,
            summary.TotalCards,
            summary.TotalProducts,
            summary.HistoryCount);
    }

    private static MobileSettingsOperationResult ToMobileResult(RecoveryDocumentPickerResult result) =>
        result == null
            ? new MobileSettingsOperationResult(false, developerDetail: "Document picker returned no result.")
            : new MobileSettingsOperationResult(result.Succeeded, result.Cancelled, result.Path, result.Error);

    private static MobileSettingsIdentityResultData ToMobileIdentityResult(GameIdentityConnectResult result)
    {
        if (result == null)
            return new MobileSettingsIdentityResultData(MobileSettingsIdentityOutcome.Failed);
        MobileSettingsIdentityOutcome outcome = result.Outcome switch
        {
            GameIdentityConnectOutcome.LinkedCurrentPlayer => MobileSettingsIdentityOutcome.Linked,
            GameIdentityConnectOutcome.ExistingPlayerReady => MobileSettingsIdentityOutcome.Linked,
            GameIdentityConnectOutcome.LinkedCurrentPlayerCloudPending => MobileSettingsIdentityOutcome.CloudPending,
            GameIdentityConnectOutcome.ConflictPending => MobileSettingsIdentityOutcome.ConflictPending,
            GameIdentityConnectOutcome.ExternalSetupRequired => MobileSettingsIdentityOutcome.SetupRequired,
            _ => MobileSettingsIdentityOutcome.Failed
        };
        return new MobileSettingsIdentityResultData(outcome, result.Error);
    }

    private static MobileSettingsProgressSummaryData ToMobileSummary(InventoryProgressSummary summary) =>
        new MobileSettingsProgressSummaryData(
            summary.LastModifiedUtc,
            summary.DistinctPrintingCount,
            summary.TotalCardCount,
            summary.TotalProductsOpened,
            summary.HistoryCount);

    private static MobileSettingsCloudChoice ToMobileCloudChoice(InventoryConflictChoice choice) => choice switch
    {
        InventoryConflictChoice.KeepLocal => MobileSettingsCloudChoice.KeepLocal,
        InventoryConflictChoice.UseCloud => MobileSettingsCloudChoice.UseCloud,
        _ => MobileSettingsCloudChoice.SafeMerge
    };

    private MobileActionControl CloudAction(InventoryConflictChoice choice) => choice switch
    {
        InventoryConflictChoice.KeepLocal => presenter.KeepLocalAction,
        InventoryConflictChoice.UseCloud => presenter.UseCloudAction,
        _ => presenter.MergeAction
    };

    private static string CloudActionKey(InventoryConflictChoice choice) => choice switch
    {
        InventoryConflictChoice.KeepLocal => "settings.cloud.action.local",
        InventoryConflictChoice.UseCloud => "settings.cloud.action.remote",
        _ => "settings.cloud.action.merge"
    };

    private static int IndexOf(System.Collections.Generic.IReadOnlyList<string> values, string current)
    {
        for (int index = 0; index < values.Count; index++)
        {
            if (string.Equals(values[index], current, StringComparison.OrdinalIgnoreCase))
                return index;
        }
        return -1;
    }

    private static string StagingDirectory() =>
        Path.Combine(Application.persistentDataPath, "Recovery", "Staging");

    private sealed class UnityInventoryConflictTarget : IInventoryConflictTarget
    {
        private IReadOnlyList<OpeningPresentationReceipt> originalOpeningHistory;

        public InventoryData CaptureLocal()
        {
            originalOpeningHistory = LocalSaveService.ReadOpeningPresentationHistory();
            return CloudInventoryConflictCoordinator.Clone(Inventory.Instance?.Data);
        }

        public void ApplyLocal(InventoryData inventory)
        {
            if (Inventory.Instance == null)
                throw new InvalidOperationException("The player inventory is unavailable.");
            InventoryData selected = CloudInventoryConflictCoordinator.Clone(inventory);
            LocalSaveService.CommitCloudChoice(selected, originalOpeningHistory);
            Inventory.Instance.ReplaceData(selected);
        }

        public Task<bool> SaveCloudAsync(InventoryData inventory) =>
            CloudSaveServiceWrapper.SaveInventoryForConflictResolutionAsync(inventory);
    }
}
