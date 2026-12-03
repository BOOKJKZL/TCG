using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Gacha.Application;
using Gacha.Domain;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gacha.Presentation
{
    public enum MobileSettingsIdentityState
    {
        SetupRequired,
        Available,
        Connected,
        Busy
    }

    public enum MobileSettingsIdentityOutcome
    {
        SetupRequired,
        Linked,
        CloudPending,
        ConflictPending,
        Failed
    }

    public enum MobileSettingsCloudChoice
    {
        KeepLocal,
        UseCloud,
        SafeMerge
    }

    public enum MobileSettingsRecoveryPage
    {
        Tools,
        Preview,
        Exported,
        Restored,
        ImportFailed
    }

    public sealed class MobileSettingsOperationResult
    {
        public MobileSettingsOperationResult(
            bool succeeded,
            bool cancelled = false,
            string path = null,
            string developerDetail = null)
        {
            Succeeded = succeeded;
            Cancelled = cancelled;
            Path = path;
            DeveloperDetail = developerDetail;
        }

        public bool Succeeded { get; }
        public bool Cancelled { get; }
        public string Path { get; }
        public string DeveloperDetail { get; }
    }

    public sealed class MobileSettingsRecoveryPreviewData
    {
        public MobileSettingsRecoveryPreviewData(
            DateTime createdAtUtc,
            int distinctPrintings,
            long totalCards,
            long totalProducts,
            int historyCount,
            string uiLanguageId,
            string contentLanguageId)
        {
            CreatedAtUtc = createdAtUtc;
            DistinctPrintings = distinctPrintings;
            TotalCards = totalCards;
            TotalProducts = totalProducts;
            HistoryCount = historyCount;
            UiLanguageId = uiLanguageId;
            ContentLanguageId = contentLanguageId;
        }

        public DateTime CreatedAtUtc { get; }
        public int DistinctPrintings { get; }
        public long TotalCards { get; }
        public long TotalProducts { get; }
        public int HistoryCount { get; }
        public string UiLanguageId { get; }
        public string ContentLanguageId { get; }
    }

    public sealed class MobileSettingsIdentityStatusData
    {
        public MobileSettingsIdentityStatusData(MobileSettingsIdentityState state, string redactedIdentity = null)
        {
            State = state;
            RedactedIdentity = redactedIdentity;
        }

        public MobileSettingsIdentityState State { get; }
        public string RedactedIdentity { get; }
    }

    public sealed class MobileSettingsIdentityResultData
    {
        public MobileSettingsIdentityResultData(
            MobileSettingsIdentityOutcome outcome,
            string developerDetail = null)
        {
            Outcome = outcome;
            DeveloperDetail = developerDetail;
        }

        public MobileSettingsIdentityOutcome Outcome { get; }
        public string DeveloperDetail { get; }
    }

    public sealed class MobileSettingsProgressSummaryData
    {
        public MobileSettingsProgressSummaryData(
            DateTime lastModifiedUtc,
            int distinctPrintings,
            long totalCards,
            long totalProducts,
            int historyCount)
        {
            LastModifiedUtc = lastModifiedUtc;
            DistinctPrintings = distinctPrintings;
            TotalCards = totalCards;
            TotalProducts = totalProducts;
            HistoryCount = historyCount;
        }

        public DateTime LastModifiedUtc { get; }
        public int DistinctPrintings { get; }
        public long TotalCards { get; }
        public long TotalProducts { get; }
        public int HistoryCount { get; }
    }

    public sealed class MobileSettingsCloudStateData
    {
        public MobileSettingsCloudStateData(
            bool hasPending,
            bool isResolving,
            MobileSettingsProgressSummaryData local = null,
            MobileSettingsProgressSummaryData cloud = null)
        {
            HasPending = hasPending;
            IsResolving = isResolving;
            Local = local;
            Cloud = cloud;
        }

        public bool HasPending { get; }
        public bool IsResolving { get; }
        public MobileSettingsProgressSummaryData Local { get; }
        public MobileSettingsProgressSummaryData Cloud { get; }
    }

    public sealed class MobileSettingsDiagnosticsData
    {
        public MobileSettingsDiagnosticsData(
            int fileCount,
            long totalBytes,
            int maximumAgeDays,
            long maximumBytes,
            bool saveProtectionActive)
        {
            FileCount = fileCount;
            TotalBytes = totalBytes;
            MaximumAgeDays = maximumAgeDays;
            MaximumBytes = maximumBytes;
            SaveProtectionActive = saveProtectionActive;
        }

        public int FileCount { get; }
        public long TotalBytes { get; }
        public int MaximumAgeDays { get; }
        public long MaximumBytes { get; }
        public bool SaveProtectionActive { get; }
    }

    public sealed class MobileSettingsOperationOverrides
    {
        public Func<bool> RecoveryAvailable { get; set; }
        public Func<bool> PickerBusy { get; set; }
        public Action<Action<MobileSettingsOperationResult>> ExportRecovery { get; set; }
        public Action<Action<MobileSettingsOperationResult>> ChooseImport { get; set; }
        public Func<string, MobileSettingsRecoveryPreviewData> PreviewRecovery { get; set; }
        public Func<string, bool> RestoreRecovery { get; set; }
        public Action CancelPendingPicker { get; set; }
        public Func<MobileSettingsIdentityStatusData> IdentityStatus { get; set; }
        public Func<Task<MobileSettingsIdentityResultData>> ConnectIdentity { get; set; }
        public Func<MobileSettingsCloudStateData> CloudState { get; set; }
        public Func<MobileSettingsCloudChoice, Task<MobileSettingsOperationResult>> ResolveCloud { get; set; }
        public Func<MobileSettingsDiagnosticsData> DiagnosticsStatus { get; set; }
        public Action<Action<MobileSettingsOperationResult>> ExportDiagnostics { get; set; }
        public Func<int> ClearDiagnostics { get; set; }
    }

    public sealed class MobileSettingsCallbacks
    {
        public Action CycleUiLanguage { get; set; }
        public Action CycleCardLanguage { get; set; }
        public Action ToggleSound { get; set; }
        public Action ToggleReduceMotion { get; set; }
        public Action ToggleHaptics { get; set; }
        public Action CycleAnimationSpeed { get; set; }
        public Action ToggleWifiOnly { get; set; }
        public Action ExportSave { get; set; }
        public Action ChooseImport { get; set; }
        public Action ConfirmImport { get; set; }
        public Action CloseRecoveryFlow { get; set; }
        public Action ConnectIdentity { get; set; }
        public Action ReturnToGame { get; set; }
        public Action KeepLocal { get; set; }
        public Action UseCloud { get; set; }
        public Action SafeMerge { get; set; }
        public Action ExportDiagnostics { get; set; }
        public Action ClearDiagnostics { get; set; }
        public Action Back { get; set; }
        public Action<MobileDestination> Navigate { get; set; }
    }

    public sealed class MobileSettingsPresenter : IDisposable
    {
        private sealed class SettingsSection
        {
            public string Id;
            public string TitleKey;
            public VisualElement Body;
            public MobileActionControl Entry;
            public Label Summary;
            public Label GroupHeading;
            public Func<string> ReadSummary;
        }

        private readonly VisualElement hub;
        private readonly Label experienceGroup;
        private readonly Label contentGroup;
        private readonly Label supportGroup;
        private readonly SettingsSection[] sections;
        private readonly SettingsSection accountSection;
        private readonly VisualElement accountCard;
        private readonly VisualElement accountArtwork;
        private readonly VisualElement cloudResult;
        private readonly VisualElement cloudArtwork;
        private readonly VisualElement[] cloudArtworkSlots;
        private readonly CollectionArtwork accountCardImages = new CollectionArtwork();
        private readonly CollectionArtwork cloudCardImages = new CollectionArtwork();
        private bool cloudPending;
        private bool cloudResultVisible;
        private string cloudFailureNoticeKey;
        private const string PreservedCloudNoticeKey = "settings.cloud.failure.local_preserved";
        private readonly VisualElement recoveryTools;
        private readonly VisualElement recoveryFlow;
        private readonly VisualElement recoveryArtwork;
        private readonly VisualElement diagnosticsTools;
        private readonly VisualElement diagnosticsResult;
        private readonly VisualElement diagnosticsArtwork;
        private readonly VisualElement[] diagnosticsArtworkSlots;
        private readonly List<AsyncCardImageView> diagnosticsCardImages = new List<AsyncCardImageView>(3);
        private CardTextureCache diagnosticsTextureCache;
        private bool diagnosticsResultVisible;
        private readonly List<AsyncCardImageView> recoveryCardImages = new List<AsyncCardImageView>();
        private CardTextureCache recoveryTextureCache;
        private SettingsSection activeSection;
        private MobileSettingsIdentityState identityState;
        private readonly MobileActionControl[] settingActions;
        private readonly MobileActionControl backAction;
        private readonly Action requestBack;
        private readonly SystemBackNavigation systemBack;
        private bool disposed;
        private bool hasTextState;
        private string textUiLanguage, textCardLanguage;
        private ExperienceSettings textExperience;
        private bool textWifiOnly;
        private readonly MobileTypographyBinding typography;
        private readonly MobileAccessibilityPageBindings accessibility;

        public MobileSettingsPresenter(GameObject host, MobileSettingsCallbacks callbacks)
        {
            if (host == null)
                throw new ArgumentNullException(nameof(host));
            callbacks = callbacks ?? throw new ArgumentNullException(nameof(callbacks));
            requestBack = callbacks.Back ?? (() =>
            {
                if (!TryCloseSection())
                    callbacks.Navigate?.Invoke(MobileDestination.Home);
            });

            PanelSettings panelSettings = Resources.Load<PanelSettings>("UI/Collection Panel Settings");
            if (panelSettings == null)
                throw new InvalidOperationException("The mobile settings Panel Settings asset is missing.");

            Document = host.GetComponent<UIDocument>() ?? host.AddComponent<UIDocument>();
            Document.panelSettings = panelSettings;
            Document.sortingOrder = 10;
            Document.rootVisualElement.Clear();
            Document.rootVisualElement.name = "mobile-settings-document";

            Shell = new MobilePageShell("mobile-settings-page");
            Shell.Root.AddToClassList("collection-theme");
            Document.rootVisualElement.Add(Shell.Root);
            TopBar = new MobileTopBar(string.Empty);
            backAction = new MobileActionControl("settings-back-action", string.Empty, requestBack, MobileActionTone.Quiet);
            TopBar.AddAction(backAction);
            Shell.HeaderSlot.Add(TopBar.Root);
            NavigationStatus = new Label { name = "settings-navigation-status" };
            NavigationStatus.AddToClassList("settings-card__status");
            NavigationStatus.AddToClassList("settings-navigation-status");
            NavigationStatus.AddToClassList("is-hidden");
            Shell.HeaderSlot.Add(NavigationStatus);
            systemBack = host.AddComponent<SystemBackNavigation>();
            systemBack.Bind(Document.rootVisualElement, () => { requestBack(); return true; });

            Scroll = MobileGameDesignSystem.CloneTemplateRoot("UI/SettingsView", "settings-scroll") as ScrollView;
            if (Scroll == null)
                throw new InvalidOperationException("The mobile settings view root must be a ScrollView.");
            for (int index = 0; index < Scroll.styleSheets.count; index++)
                Shell.Root.styleSheets.Add(Scroll.styleSheets[index]);
            Shell.ContentSlot.Add(Scroll);
            typography = MobileTypography.Bind(Shell.Root, MobileTypographyProfiles.Settings);

            hub = RequiredElement("settings-hub");
            accountCard = RequiredElement("settings-account-card");
            accountArtwork = RequiredElement("settings-account-artwork");
            cloudResult = RequiredElement("settings-cloud-result");
            cloudArtwork = RequiredElement("settings-cloud-artwork");
            cloudArtworkSlots = new[]
            {
                RequiredElement("settings-cloud-card-center"),
                RequiredElement("settings-cloud-card-left"),
                RequiredElement("settings-cloud-card-right")
            };
            recoveryTools = RequiredElement("settings-recovery-tools");
            recoveryFlow = RequiredElement("settings-recovery-flow");
            recoveryArtwork = RequiredElement("settings-recovery-artwork");
            diagnosticsTools = RequiredElement("settings-diagnostics-tools");
            diagnosticsResult = RequiredElement("settings-diagnostics-result");
            diagnosticsArtwork = RequiredElement("settings-diagnostics-artwork");
            diagnosticsArtworkSlots = new[]
            {
                RequiredElement("settings-diagnostics-card-center"),
                RequiredElement("settings-diagnostics-card-left"),
                RequiredElement("settings-diagnostics-card-right")
            };
            Scroll.contentViewport.RegisterCallback<GeometryChangedEvent>(OnFlowViewportChanged);
            experienceGroup = RequiredLabel("settings-group-experience");
            contentGroup = RequiredLabel("settings-group-content");
            supportGroup = RequiredLabel("settings-group-support");
            accountSection = CreateSection("account", "settings-account-section", "settings.account.title",
                summary: AccountSummary);
            sections = new[]
            {
                CreateSection("language", "settings-language-card", "settings.language.title", experienceGroup,
                    () => UiLanguageAction.Label.text + " / " + CardLanguageAction.Label.text),
                CreateSection("feedback", "settings-experience-card", "settings.hub.feedback",
                    summary: () => SoundAction.Label.text),
                CreateSection("download", "settings-download-card", "settings.download.title", contentGroup,
                    () => WifiOnlyAction.Label.text),
                CreateSection("recovery", "settings-recovery-card", "settings.recovery.title",
                    summary: () => ImportAction.Label.text),
                accountSection,
                CreateSection("diagnostics", "settings-diagnostics-card", "settings.diagnostics.title", supportGroup,
                    () => ExportDiagnosticsAction.Label.text)
            };
            typography.RegisterSubtree(hub);

            UiLanguageAction = Add("settings-ui-language-slot", "settings-ui-language-action", callbacks.CycleUiLanguage);
            CardLanguageAction = Add("settings-card-language-slot", "settings-card-language-action", callbacks.CycleCardLanguage);
            SoundAction = Add("settings-sound-slot", "settings-sound-action", callbacks.ToggleSound);
            MotionAction = Add("settings-motion-slot", "settings-motion-action", callbacks.ToggleReduceMotion);
            HapticsAction = Add("settings-haptics-slot", "settings-haptics-action", callbacks.ToggleHaptics);
            SpeedAction = Add("settings-speed-slot", "settings-speed-action", callbacks.CycleAnimationSpeed);
            WifiOnlyAction = Add("settings-wifi-slot", "settings-wifi-action", callbacks.ToggleWifiOnly);
            ExportAction = Add("settings-export-slot", "settings-export-action", callbacks.ExportSave);
            ImportAction = Add("settings-import-slot", "settings-import-action", callbacks.ChooseImport);
            ConfirmImportAction = Add(
                "settings-confirm-import-slot",
                "settings-confirm-import-action",
                callbacks.ConfirmImport,
                MobileActionTone.Primary);
            RetryImportAction = Add("settings-retry-import-slot", "settings-retry-import-action",
                callbacks.ChooseImport, MobileActionTone.Primary);
            RecoveryFlowBackAction = Add("settings-recovery-return-slot", "settings-recovery-return-action",
                callbacks.CloseRecoveryFlow ?? (() => ShowRecoveryPage(MobileSettingsRecoveryPage.Tools)),
                MobileActionTone.Quiet);
            ExportDiagnosticsAction = Add(
                "settings-diagnostics-export-slot",
                "settings-diagnostics-export-action",
                callbacks.ExportDiagnostics);
            ClearDiagnosticsAction = Add(
                "settings-diagnostics-clear-slot",
                "settings-diagnostics-clear-action",
                callbacks.ClearDiagnostics,
                MobileActionTone.Danger);
            DiagnosticsDoneAction = Add("settings-diagnostics-done-slot", "settings-diagnostics-done-action",
                () => TryCloseDiagnosticsResult(), MobileActionTone.Primary);
            IdentityAction = Add("settings-connect-slot", "settings-connect-action", callbacks.ConnectIdentity);
            Action returnToGame = callbacks.ReturnToGame ?? requestBack;
            AccountReturnAction = Add("settings-account-return-slot", "settings-account-return-action",
                returnToGame, MobileActionTone.Primary);
            CloudDoneAction = Add("settings-cloud-done-slot", "settings-cloud-done-action",
                () => TryCloseCloudResult(), MobileActionTone.Primary);
            CloudRetryAction = Add("settings-cloud-retry-slot", "settings-cloud-retry-action",
                () => TryCloseCloudResult(), MobileActionTone.Primary);
            CloudReturnAction = Add("settings-cloud-return-slot", "settings-cloud-return-action",
                returnToGame, MobileActionTone.Quiet);
            KeepLocalAction = Add("settings-cloud-local-slot", "settings-cloud-local-action", callbacks.KeepLocal);
            UseCloudAction = Add(
                "settings-cloud-remote-slot",
                "settings-cloud-remote-action",
                callbacks.UseCloud,
                MobileActionTone.Danger);
            MergeAction = Add("settings-cloud-merge-slot", "settings-cloud-merge-action", callbacks.SafeMerge);
            settingActions = new[]
            {
                UiLanguageAction, CardLanguageAction, SoundAction, MotionAction, HapticsAction,
                SpeedAction, WifiOnlyAction, ExportAction, ImportAction, ConfirmImportAction,
                RetryImportAction, RecoveryFlowBackAction,
                ExportDiagnosticsAction, ClearDiagnosticsAction, DiagnosticsDoneAction,
                IdentityAction, AccountReturnAction, CloudDoneAction, CloudRetryAction, CloudReturnAction,
                KeepLocalAction, UseCloudAction, MergeAction
            };

            PrimaryNavigation = new MobilePrimaryNavigation(
                MobileDestination.Settings,
                callbacks.Navigate ?? throw new ArgumentNullException(nameof(callbacks.Navigate)));
            Shell.BottomNavigationSlot.Add(PrimaryNavigation.BottomNavigation.Root);

            Confirmation = new MobileConfirmationPresenter();
            Shell.ModalLayer.Add(Confirmation.Root);

            LanguageTitle = RequiredLabel("settings-language-title");
            LanguageDescription = RequiredLabel("settings-language-description");
            UiLanguageLabel = RequiredLabel("settings-ui-language-label");
            CardLanguageLabel = RequiredLabel("settings-card-language-label");
            LanguageStatus = RequiredLabel("settings-language-status");
            ExperienceTitle = RequiredLabel("settings-experience-title");
            ExperienceDescription = RequiredLabel("settings-experience-description");
            ExperienceStatus = RequiredLabel("settings-experience-status");
            DownloadTitle = RequiredLabel("settings-download-title");
            DownloadDescription = RequiredLabel("settings-download-description");
            DownloadStatus = RequiredLabel("settings-download-status");
            RecoveryTitle = RequiredLabel("settings-recovery-title");
            RecoveryDescription = RequiredLabel("settings-recovery-description");
            RecoveryPreview = RequiredElement("settings-recovery-preview");
            RecoveryPreviewDate = RequiredLabel("settings-recovery-preview-date");
            RecoveryPreviewCards = RequiredLabel("settings-recovery-preview-cards");
            RecoveryPreviewHistory = RequiredLabel("settings-recovery-preview-history");
            RecoveryPreviewLanguages = RequiredLabel("settings-recovery-preview-languages");
            RecoveryPreviewUnchanged = RequiredLabel("settings-recovery-preview-unchanged");
            RecoveryArtworkStatus = RequiredLabel("settings-recovery-artwork-status");
            RecoveryStatus = RequiredLabel("settings-recovery-status");
            RecoveryFlowTitle = RequiredLabel("settings-recovery-flow-title");
            RecoveryFlowBody = RequiredLabel("settings-recovery-flow-body");
            RecoveryFlowStatus = RequiredLabel("settings-recovery-flow-status");
            DiagnosticsTitle = RequiredLabel("settings-diagnostics-title");
            DiagnosticsDescription = RequiredLabel("settings-diagnostics-description");
            DiagnosticsSummary = RequiredLabel("settings-diagnostics-summary");
            SaveProtectionStatus = RequiredLabel("settings-save-protection-status");
            DiagnosticsStatus = RequiredLabel("settings-diagnostics-status");
            DiagnosticsResultHeading = RequiredLabel("settings-diagnostics-result-heading");
            DiagnosticsResultBody = RequiredLabel("settings-diagnostics-result-body");
            AccountTitle = RequiredLabel("settings-account-title");
            AccountDescription = RequiredLabel("settings-account-description");
            IdentityStatus = RequiredLabel("settings-identity-status");
            IdentityFeedback = RequiredLabel("settings-identity-feedback");
            AccountSyncStatus = RequiredLabel("settings-account-sync-status");
            CloudResultHeading = RequiredLabel("settings-cloud-result-heading");
            CloudResultBody = RequiredLabel("settings-cloud-result-body");
            CloudFailureNotice = RequiredLabel("settings-cloud-failure-notice");
            CloudFailurePending = RequiredLabel("settings-cloud-failure-pending");
            CloudCard = RequiredElement("settings-cloud-card");
            CloudTitle = RequiredLabel("settings-cloud-title");
            CloudDescription = RequiredLabel("settings-cloud-description");
            CloudLocalTitle = RequiredLabel("settings-cloud-local-title");
            CloudRemoteTitle = RequiredLabel("settings-cloud-remote-title");
            CloudLocalSummary = RequiredLabel("settings-cloud-local");
            CloudRemoteSummary = RequiredLabel("settings-cloud-remote");
            CloudNotice = RequiredLabel("settings-cloud-notice");
            CloudStatus = RequiredLabel("settings-cloud-status");
            // The controller supplies current settings text immediately after construction.
            // Semantic callbacks read those labels when the attached frame is published.
            accessibility = MobileAccessibilityPageBindings.ForSettings(this);
            CardUiText.TextChanged += RefreshCurrentText;
        }

        public UIDocument Document { get; }
        public MobilePageShell Shell { get; }
        public MobileTopBar TopBar { get; }
        public ScrollView Scroll { get; }
        public MobilePrimaryNavigation PrimaryNavigation { get; }
        public MobileConfirmationPresenter Confirmation { get; }
        public MobileActionControl BackAction => backAction;
        public MobileActionControl UiLanguageAction { get; }
        public MobileActionControl CardLanguageAction { get; }
        public MobileActionControl SoundAction { get; }
        public MobileActionControl MotionAction { get; }
        public MobileActionControl HapticsAction { get; }
        public MobileActionControl SpeedAction { get; }
        public MobileActionControl WifiOnlyAction { get; }
        public MobileActionControl ExportAction { get; }
        public MobileActionControl ImportAction { get; }
        public MobileActionControl ConfirmImportAction { get; }
        public MobileActionControl RetryImportAction { get; }
        public MobileActionControl RecoveryFlowBackAction { get; }
        public MobileActionControl ExportDiagnosticsAction { get; }
        public MobileActionControl ClearDiagnosticsAction { get; }
        public MobileActionControl IdentityAction { get; }
        public MobileActionControl KeepLocalAction { get; }
        public MobileActionControl UseCloudAction { get; }
        public MobileActionControl MergeAction { get; }
        public Label NavigationStatus { get; }
        public Label LanguageTitle { get; }
        public Label LanguageDescription { get; }
        public Label UiLanguageLabel { get; }
        public Label CardLanguageLabel { get; }
        public Label LanguageStatus { get; }
        public Label ExperienceTitle { get; }
        public Label ExperienceDescription { get; }
        public Label ExperienceStatus { get; }
        public Label DownloadTitle { get; }
        public Label DownloadDescription { get; }
        public Label DownloadStatus { get; }
        public Label RecoveryTitle { get; }
        public Label RecoveryDescription { get; }
        public VisualElement RecoveryPreview { get; }
        public Label RecoveryPreviewDate { get; }
        public Label RecoveryPreviewCards { get; }
        public Label RecoveryPreviewHistory { get; }
        public Label RecoveryPreviewLanguages { get; }
        public Label RecoveryPreviewUnchanged { get; }
        public Label RecoveryArtworkStatus { get; }
        public Label RecoveryFlowTitle { get; }
        public Label RecoveryFlowBody { get; }
        public Label RecoveryFlowStatus { get; }
        public MobileSettingsRecoveryPage RecoveryPage { get; private set; }
        public bool RecoveryFlowActive => activeSection?.Id == "recovery" && RecoveryPage != MobileSettingsRecoveryPage.Tools;
        public Label RecoveryStatus { get; }
        public Label DiagnosticsTitle { get; }
        public Label DiagnosticsDescription { get; }
        public Label DiagnosticsSummary { get; }
        public Label SaveProtectionStatus { get; }
        public Label DiagnosticsStatus { get; }
        public Label DiagnosticsResultHeading { get; }
        public Label DiagnosticsResultBody { get; }
        public MobileActionControl DiagnosticsDoneAction { get; }
        public bool DiagnosticsResultActive => activeSection?.Id == "diagnostics" && diagnosticsResultVisible;
        public Label AccountTitle { get; }
        public Label AccountDescription { get; }
        public Label IdentityStatus { get; }
        public Label IdentityFeedback { get; }
        public Label AccountSyncStatus { get; }
        public MobileActionControl AccountReturnAction { get; }
        public Label CloudResultHeading { get; }
        public Label CloudResultBody { get; }
        public MobileActionControl CloudDoneAction { get; }
        public MobileActionControl CloudRetryAction { get; }
        public MobileActionControl CloudReturnAction { get; }
        public Label CloudFailureNotice { get; }
        public Label CloudFailurePending { get; }
        public bool CloudFailureActive => CloudResultActive && cloudFailureNoticeKey != null;
        public bool CloudResultActive => activeSection == accountSection && cloudResultVisible;
        private bool AccountShowcase => identityState == MobileSettingsIdentityState.Connected && !cloudPending;
        public VisualElement CloudCard { get; }
        public Label CloudTitle { get; }
        public Label CloudDescription { get; }
        public Label CloudLocalTitle { get; }
        public Label CloudRemoteTitle { get; }
        public Label CloudLocalSummary { get; }
        public Label CloudRemoteSummary { get; }
        public Label CloudNotice { get; }
        public Label CloudStatus { get; }

        public void RefreshText(
            string uiLanguageId,
            string cardLanguageId,
            ExperienceSettings experience,
            bool wifiOnly)
        {
            if (disposed)
                return;
            experience = experience ?? new ExperienceSettings();
            hasTextState = true;
            textUiLanguage = uiLanguageId;
            textCardLanguage = cardLanguageId;
            textExperience = experience;
            textWifiOnly = wifiOnly;
            RefreshPageTitle();
            experienceGroup.text = CardUiText.Get("settings.hub.experience");
            contentGroup.text = CardUiText.Get("settings.hub.content");
            supportGroup.text = CardUiText.Get("settings.hub.support");
            foreach (SettingsSection section in sections)
                section.Entry.SetLabel(CardUiText.Get(section.TitleKey));
            backAction.SetLabel(CardUiText.Get("common.action.back"));
            LanguageTitle.text = CardUiText.Get("settings.language.title");
            LanguageDescription.text = CardUiText.Get("settings.language.description");
            UiLanguageLabel.text = CardUiText.Get("settings.language.ui");
            CardLanguageLabel.text = CardUiText.Get("settings.language.content");
            UiLanguageAction.SetLabel(CardUiText.Get(LanguageKey(uiLanguageId)));
            CardLanguageAction.SetLabel(CardUiText.Get(LanguageKey(cardLanguageId)));
            ExperienceTitle.text = CardUiText.Get("settings.experience.title");
            ExperienceDescription.text = CardUiText.Get("settings.experience.description");
            SoundAction.SetLabel(SettingValue(
                "settings.experience.sound",
                experience.SoundEnabled ? "settings.experience.sound_on" : "settings.experience.muted"));
            MotionAction.SetLabel(SettingValue(
                "settings.experience.reduce_motion",
                experience.ReduceMotion ? "settings.experience.on" : "settings.experience.off"));
            HapticsAction.SetLabel(SettingValue(
                "settings.experience.haptics",
                experience.HapticsEnabled ? "settings.experience.on" : "settings.experience.off"));
            SpeedAction.SetLabel(SettingValue(
                "settings.experience.animation_speed",
                experience.AnimationSpeed.ToString("0.0") + "×",
                localizeValue: false));
            DownloadTitle.text = CardUiText.Get("settings.download.title");
            DownloadDescription.text = CardUiText.Get("settings.download.description");
            WifiOnlyAction.SetLabel(SettingValue(
                "content.policy.wifi_only",
                wifiOnly ? "settings.experience.on" : "settings.experience.off"));
            RecoveryTitle.text = CardUiText.Get("settings.recovery.title");
            RecoveryDescription.text = CardUiText.Get("settings.recovery.description");
            ExportAction.SetLabel(CardUiText.Get("settings.recovery.action.export"));
            ImportAction.SetLabel(CardUiText.Get("settings.recovery.action.preview"));
            ConfirmImportAction.SetLabel(CardUiText.Get("settings.recovery.page.continue"));
            RetryImportAction.SetLabel(CardUiText.Get("settings.recovery.page.retry"));
            RefreshRecoveryPageText();
            DiagnosticsTitle.text = CardUiText.Get("settings.diagnostics.title");
            DiagnosticsDescription.text = CardUiText.Get("settings.diagnostics.description");
            DiagnosticsResultHeading.text = CardUiText.Get("settings.diagnostics.result.heading");
            DiagnosticsResultBody.text = CardUiText.Get("settings.diagnostics.result.body");
            DiagnosticsDoneAction.SetLabel(CardUiText.Get("settings.diagnostics.result.done"));
            ExportDiagnosticsAction.SetLabel(CardUiText.Get("settings.diagnostics.action.export"));
            ClearDiagnosticsAction.SetLabel(CardUiText.Get("settings.diagnostics.action.clear"));
            RefreshAccountTitle();
            AccountReturnAction.SetLabel(CardUiText.Get("settings.identity.connected.return"));
            RefreshCloudResultText();
            AccountDescription.text = CardUiText.Get("settings.account.description");
            IdentityAction.SetLabel(CardUiText.Get("settings.identity.action.connect"));
            CloudTitle.text = CardUiText.Get("settings.cloud.title");
            CloudDescription.text = CardUiText.Get("settings.cloud.description");
            CloudLocalTitle.text = CardUiText.Get("settings.cloud.local");
            CloudRemoteTitle.text = CardUiText.Get("settings.cloud.remote");
            CloudNotice.text = CardUiText.Get("settings.cloud.merge_notice");
            KeepLocalAction.SetLabel(CardUiText.Get("settings.cloud.action.local"));
            UseCloudAction.SetLabel(CardUiText.Get("settings.cloud.action.remote"));
            MergeAction.SetLabel(CardUiText.Get("settings.cloud.action.merge"));
            foreach (SettingsSection section in sections)
                section.Summary.text = section.ReadSummary?.Invoke() ?? string.Empty;
            PrimaryNavigation.RefreshText();
        }

        private void RefreshCurrentText()
        {
            if (hasTextState && !disposed)
                RefreshText(textUiLanguage, textCardLanguage, textExperience, textWifiOnly);
        }

        public void SetStatus(Label target, string text, bool error = false)
        {
            if (disposed || target == null)
                return;
            target.text = text ?? string.Empty;
            target.EnableInClassList("is-error", error);
        }

        public void SetRecoveryPreview(MobileSettingsRecoveryPreviewData preview)
        {
            RecoveryPreview.EnableInClassList("is-hidden", preview == null);
            if (preview == null)
                return;
            RecoveryPreviewDate.text = CardUiText.Format("settings.recovery.page.preview_date",
                preview.CreatedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm"));
            RecoveryPreviewCards.text = CardUiText.Format("settings.recovery.page.preview_cards",
                preview.DistinctPrintings, preview.TotalCards);
            RecoveryPreviewHistory.text = CardUiText.Format("settings.recovery.page.preview_history",
                preview.TotalProducts, preview.HistoryCount);
            RecoveryPreviewLanguages.text = CardUiText.Format("settings.recovery.page.preview_languages",
                CardUiText.LanguageName(preview.UiLanguageId), CardUiText.LanguageName(preview.ContentLanguageId));
            RecoveryPreviewUnchanged.text = CardUiText.Get("settings.recovery.page.preview_unchanged");
        }

        public void SetRecoveryPreviewFeedback(string text, bool error)
        {
            SetStatus(RecoveryFlowStatus, text ?? string.Empty, error);
            RecoveryFlowStatus.EnableInClassList("is-hidden", string.IsNullOrEmpty(text));
        }

        public void RestoreRecoveryConfirmFocus()
        {
            Scroll.schedule.Execute(() =>
            {
                if (disposed || !RecoveryFlowActive || RecoveryPage != MobileSettingsRecoveryPage.Preview ||
                    Confirmation.IsVisible)
                    return;
                Scroll.ScrollTo(ConfirmImportAction.Root);
                ConfirmImportAction.Root.Focus();
                MobileAccessibility.RequestFocus("settings/recovery/confirm");
            }).StartingIn(32);
        }

        public void ShowRestoredArtwork(IContentImageSource source, IReadOnlyList<PrintingDefinition> printings)
        {
            ClearRestoredArtwork();
            if (source == null || printings.Count == 0)
            {
                RecoveryArtworkStatus.EnableInClassList("is-hidden", false);
                return;
            }
            recoveryTextureCache = new CardTextureCache(source, 3);
            foreach (PrintingDefinition printing in printings)
            {
                var preview = new AsyncCardImageView(recoveryTextureCache, decorative: true);
                var name = new Label(printing.GetDisplayName(printing.Identity.LanguageId)) { pickingMode = PickingMode.Ignore };
                name.AddToClassList("settings-card__description");
                name.AddToClassList("settings-recovery-artwork__fallback");
                preview.Element.Add(name);
                recoveryCardImages.Add(preview);
                recoveryArtwork.Add(preview.Element);
                typography.RegisterSubtree(preview.Element);
                preview.Bind(printing);
            }
            recoveryArtwork.EnableInClassList("is-hidden", false);
        }

        private void ClearRestoredArtwork()
        {
            foreach (AsyncCardImageView preview in recoveryCardImages)
            {
                typography.UnregisterSubtree(preview.Element);
                preview.Dispose();
            }
            recoveryCardImages.Clear();
            recoveryArtwork.Clear();
            recoveryArtwork.EnableInClassList("is-hidden", true);
            RecoveryArtworkStatus.EnableInClassList("is-hidden", true);
            recoveryTextureCache?.Dispose();
            recoveryTextureCache = null;
        }

        public void ShowRecoveryPage(MobileSettingsRecoveryPage page)
        {
            if (RecoveryPage == page)
                return;
            MobileSettingsRecoveryPage previous = RecoveryPage;
            RecoveryPage = page;
            if (previous == MobileSettingsRecoveryPage.Restored)
                ClearRestoredArtwork();
            Shell.Root.EnableInClassList("settings-recovery-preview-active", page == MobileSettingsRecoveryPage.Preview);
            recoveryTools.EnableInClassList("is-hidden", page != MobileSettingsRecoveryPage.Tools);
            recoveryFlow.EnableInClassList("is-hidden", page == MobileSettingsRecoveryPage.Tools);
            recoveryFlow.EnableInClassList("is-complete",
                page == MobileSettingsRecoveryPage.Exported || page == MobileSettingsRecoveryPage.Restored);
            recoveryFlow.EnableInClassList("is-error", page == MobileSettingsRecoveryPage.ImportFailed);
            ConfirmImportAction.Root.parent.EnableInClassList("is-hidden", page != MobileSettingsRecoveryPage.Preview);
            RetryImportAction.Root.parent.EnableInClassList("is-hidden", page != MobileSettingsRecoveryPage.ImportFailed);
            RefreshRecoveryPageText();
            RefreshPageTitle();
            if (activeSection?.Id != "recovery")
                return;
            if (RecoveryFlowActive)
                UpdateFlowHeight(recoveryFlow, Scroll.contentViewport.layout.height);
            Scroll.scrollOffset = Vector2.zero;
            Scroll.schedule.Execute(() =>
            {
                if (disposed || activeSection?.Id != "recovery" || RecoveryPage != page)
                    return;
                if (page == MobileSettingsRecoveryPage.Tools)
                {
                    bool exported = previous == MobileSettingsRecoveryPage.Exported;
                    MobileActionControl source = exported ? ExportAction : ImportAction;
                    Scroll.ScrollTo(source.Root);
                    source.Root.Focus();
                    MobileAccessibility.RequestFocus(exported ? "settings/recovery/export" : "settings/recovery/import");
                }
                else
                {
                    MobileAccessibility.RequestFocus("settings/recovery/flow-title");
                }
            }).StartingIn(32);
        }

        public void ShowDiagnosticsResult(IContentImageSource source, IReadOnlyList<PrintingDefinition> examples)
        {
            if (disposed || activeSection?.Id != "diagnostics" || diagnosticsResultVisible)
                return;
            SetDiagnosticsResultVisible(true);
            if (source == null || examples.Count == 0)
                return;

            diagnosticsTextureCache = new CardTextureCache(source, diagnosticsArtworkSlots.Length);
            for (int index = 0; index < Math.Min(examples.Count, diagnosticsArtworkSlots.Length); index++)
            {
                var preview = new AsyncCardImageView(diagnosticsTextureCache, decorative: true);
                diagnosticsCardImages.Add(preview);
                diagnosticsArtworkSlots[index].Add(preview.Element);
                preview.Bind(examples[index]);
            }
        }

        private void ClearDiagnosticsArtwork()
        {
            foreach (AsyncCardImageView preview in diagnosticsCardImages)
            {
                preview.Dispose();
                preview.Element.RemoveFromHierarchy();
            }
            diagnosticsCardImages.Clear();
            diagnosticsTextureCache?.Dispose();
            diagnosticsTextureCache = null;
        }

        private bool TryCloseDiagnosticsResult()
        {
            if (!DiagnosticsResultActive)
                return false;
            SetDiagnosticsResultVisible(false);
            return true;
        }

        private void SetDiagnosticsResultVisible(bool visible)
        {
            diagnosticsResultVisible = visible;
            diagnosticsTools.EnableInClassList("is-hidden", visible);
            diagnosticsResult.EnableInClassList("is-hidden", !visible);
            RefreshPageTitle();
            if (visible)
                UpdateDiagnosticsFlowLayout(Scroll.contentViewport.layout);
            else
                ClearDiagnosticsArtwork();
            Scroll.scrollOffset = Vector2.zero;
            Scroll.schedule.Execute(() =>
            {
                if (disposed || activeSection?.Id != "diagnostics" || diagnosticsResultVisible != visible)
                    return;
                if (visible)
                    MobileAccessibility.RequestFocus("settings/diagnostics/result-heading");
                else
                {
                    Scroll.ScrollTo(ExportDiagnosticsAction.Root);
                    ExportDiagnosticsAction.Root.Focus();
                    MobileAccessibility.RequestFocus("settings/diagnostics/export");
                }
            }).StartingIn(32);
        }

        private void OnFlowViewportChanged(GeometryChangedEvent change)
        {
            if (RecoveryFlowActive)
                UpdateFlowHeight(recoveryFlow, change.newRect.height);
            else if (DiagnosticsResultActive)
                UpdateDiagnosticsFlowLayout(change.newRect);
            else if (CloudResultActive)
                UpdateResultArtworkLayout(cloudResult, cloudArtwork, change.newRect);
            else if (activeSection == accountSection && AccountShowcase)
                UpdateAccountLayout(change.newRect);
        }

        private void UpdateDiagnosticsFlowLayout(Rect viewport)
        {
            UpdateResultArtworkLayout(diagnosticsResult, diagnosticsArtwork, viewport);
        }

        private void UpdateResultArtworkLayout(VisualElement flow, VisualElement artwork, Rect viewport)
        {
            UpdateFlowHeight(flow, viewport.height);
            if (!(viewport.width > 0f) || !(viewport.height > 0f))
                return;
            const float artworkHeightPerWidth = 0.60f;
            float widthAvailable = Mathf.Min(viewport.width * 0.92f, 840f);
            float widthFromHeight = viewport.height * 0.34f / artworkHeightPerWidth;
            float artworkWidth = Mathf.Min(widthAvailable, widthFromHeight);
            artwork.style.width = artworkWidth;
            artwork.style.height = artworkWidth * artworkHeightPerWidth;
        }

        private void UpdateFlowHeight(VisualElement flow, float height)
        {
            if (!(height > 0f))
                return;
            IResolvedStyle scrollStyle = Scroll.contentContainer.resolvedStyle;
            IResolvedStyle card = flow.parent.resolvedStyle;
            float reserved = scrollStyle.paddingTop + scrollStyle.paddingBottom +
                card.paddingTop + card.paddingBottom + card.borderTopWidth + card.borderBottomWidth +
                card.marginTop + card.marginBottom;
            flow.style.minHeight = Mathf.Max(0f, height - reserved);
        }

        private string RecoveryPageKey()
        {
            switch (RecoveryPage)
            {
                case MobileSettingsRecoveryPage.Preview: return "settings.recovery.page.preview";
                case MobileSettingsRecoveryPage.Exported: return "settings.recovery.page.exported";
                case MobileSettingsRecoveryPage.Restored: return "settings.recovery.page.restored";
                case MobileSettingsRecoveryPage.ImportFailed: return "settings.recovery.page.import_failed";
                default: return null;
            }
        }

        private void RefreshRecoveryPageText()
        {
            string key = RecoveryPageKey();
            RecoveryFlowTitle.text = key == null ? string.Empty : CardUiText.Get(key + "_heading");
            RecoveryFlowBody.text = key == null ? string.Empty : CardUiText.Get(key + "_body");
            RecoveryArtworkStatus.text = CardUiText.Get("settings.recovery.page.restored_art_unavailable");
            RecoveryFlowBackAction.SetLabel(CardUiText.Get(RecoveryPage == MobileSettingsRecoveryPage.Preview
                ? "common.action.cancel" : "settings.recovery.page.return"));
        }

        public void SetDiagnosticsSummary(string summary, string saveProtection, bool protectionActive)
        {
            if (disposed)
                return;
            DiagnosticsSummary.text = summary ?? string.Empty;
            SaveProtectionStatus.text = saveProtection ?? string.Empty;
            SaveProtectionStatus.EnableInClassList("is-warning", protectionActive);
        }

        public bool SetIdentitySummaryState(MobileSettingsIdentityState state)
        {
            bool wasConnected = identityState == MobileSettingsIdentityState.Connected;
            bool connected = state == MobileSettingsIdentityState.Connected;
            identityState = state;
            if (wasConnected && !connected)
                accountCardImages.Dispose();
            RefreshAccountLayout();
            return connected && !wasConnected;
        }

        public void SetCloudVisible(bool visible)
        {
            cloudPending = visible;
            RefreshAccountLayout();
        }

        public void ShowConnectedArtwork(IContentImageSource source, IReadOnlyList<PrintingDefinition> printings)
        {
            accountCardImages.Show(source, printings, new[] { accountArtwork });
        }

        public void FocusConnectedHeading()
        {
            AccountTitle.schedule.Execute(() =>
            {
                if (!disposed && activeSection == accountSection && AccountShowcase && !CloudResultActive)
                    MobileAccessibility.RequestFocus("settings/account/title");
            }).StartingIn(32);
        }

        public void ShowCloudResult(IContentImageSource source, IReadOnlyList<PrintingDefinition> printings)
        {
            if (disposed || activeSection != accountSection || cloudResultVisible)
                return;
            cloudCardImages.Show(source, printings, cloudArtworkSlots);
            OpenCloudResult(null);
        }

        public void ShowCloudFailure(string noticeKey)
        {
            if (disposed || activeSection != accountSection || cloudResultVisible)
                return;
            OpenCloudResult(noticeKey);
        }

        private void OpenCloudResult(string failureNoticeKey)
        {
            cloudResultVisible = true;
            cloudFailureNoticeKey = failureNoticeKey;
            cloudResult.EnableInClassList("is-cloud-failure", CloudFailureActive);
            RefreshCloudResultText();
            RefreshAccountLayout();
            RefreshPageTitle();
            Scroll.scrollOffset = Vector2.zero;
            CloudResultHeading.schedule.Execute(() =>
            {
                if (!disposed && CloudResultActive)
                    MobileAccessibility.RequestFocus("settings/cloud/result-heading");
            }).StartingIn(32);
        }

        private bool TryCloseCloudResult()
        {
            if (!CloudResultActive)
                return false;
            bool returnToChoice = CloudFailureActive && cloudPending;
            cloudResultVisible = false;
            cloudFailureNoticeKey = null;
            cloudCardImages.Dispose();
            RefreshAccountLayout();
            RefreshPageTitle();
            Scroll.scrollOffset = Vector2.zero;
            Scroll.schedule.Execute(() =>
            {
                if (disposed || activeSection != accountSection || CloudResultActive)
                    return;
                if (returnToChoice && cloudPending)
                {
                    Scroll.ScrollTo(CloudTitle);
                    MobileAccessibility.RequestFocus("settings/cloud/title");
                }
                else
                {
                    MobileAccessibility.RequestFocus("settings/account/title");
                }
            }).StartingIn(32);
            return true;
        }

        private void RefreshCloudResultText()
        {
            bool failed = CloudFailureActive;
            CloudResultHeading.text = CardUiText.Get(failed
                ? "settings.cloud.failure.heading" : "settings.cloud.result.heading");
            CloudResultBody.text = CardUiText.Get(failed
                ? "settings.cloud.failure.body" : "settings.cloud.result.body");
            CloudFailureNotice.text = CardUiText.Get(cloudFailureNoticeKey);
            CloudFailureNotice.EnableInClassList("is-warning",
                failed && cloudFailureNoticeKey != PreservedCloudNoticeKey);
            CloudFailurePending.text = CardUiText.Get("settings.cloud.failure.pending");
            CloudDoneAction.SetLabel(CardUiText.Get("settings.cloud.result.done"));
            CloudRetryAction.SetLabel(CardUiText.Get("settings.cloud.failure.retry"));
            CloudReturnAction.SetLabel(CardUiText.Get("settings.identity.connected.return"));
        }

        private void RefreshAccountLayout()
        {
            CloudFailurePending.EnableInClassList("is-hidden", !cloudPending);
            CloudRetryAction.Root.parent.EnableInClassList("is-hidden", !cloudPending);
            accountCard.EnableInClassList("is-hidden", cloudResultVisible);
            CloudCard.EnableInClassList("is-hidden", !cloudPending || cloudResultVisible);
            cloudResult.parent.EnableInClassList("is-hidden", !cloudResultVisible);
            accountCard.EnableInClassList("is-connected", AccountShowcase);
            accountArtwork.EnableInClassList("is-hidden", !AccountShowcase);
            IdentityAction.Root.parent.EnableInClassList("is-hidden",
                identityState == MobileSettingsIdentityState.Connected && !cloudPending);
            AccountReturnAction.Root.parent.EnableInClassList("is-hidden", !AccountShowcase);
            accountSection.Summary.text = AccountSummary();
            RefreshAccountTitle();
            if (CloudResultActive)
                UpdateResultArtworkLayout(cloudResult, cloudArtwork, Scroll.contentViewport.layout);
            else if (AccountShowcase)
                UpdateAccountLayout(Scroll.contentViewport.layout);
            else
                accountCard.style.minHeight = StyleKeyword.Null;
        }

        private void RefreshAccountTitle()
        {
            AccountTitle.text = CardUiText.Get(AccountShowcase
                ? "settings.identity.connected.heading" : "settings.account.title");
        }

        private void UpdateAccountLayout(Rect viewport)
        {
            UpdateFlowHeight(accountCard, viewport.height);
            if (!(viewport.width > 0f) || !(viewport.height > 0f))
                return;
            float height = Mathf.Min(viewport.width * 0.68f, viewport.height * 0.36f, 380f);
            accountArtwork.style.height = height;
            accountArtwork.style.width = height * 0.76f;
        }

        private string AccountSummary()
        {
            if (cloudPending)
                return CardUiText.Get("settings.cloud.title");
            if (identityState == MobileSettingsIdentityState.Busy)
                return CardUiText.Get("settings.identity.status.connecting");
            return CardUiText.Get(identityState == MobileSettingsIdentityState.Connected
                ? "settings.hub.connected" : "settings.hub.not_connected");
        }

        public void RefreshNavigationStatus(bool pending, bool failed)
        {
            string message = pending ? CardUiText.Get("common.navigation.loading")
                : failed ? CardUiText.Get("common.navigation.failed") : string.Empty;
            SetStatus(NavigationStatus, message, failed);
            NavigationStatus.EnableInClassList("is-hidden", message.Length == 0);
        }

        public void SetNavigationPending(MobileDestination destination)
        {
            if (disposed || destination == MobileDestination.Settings)
                return;
            PrimaryNavigation.SetPending(destination);
            backAction.SetLoading(true);
            backAction.SetEnabled(false);
            RefreshNavigationStatus(pending: true, failed: false);
            foreach (MobileActionControl action in settingActions)
                action.SetEnabled(false);
            foreach (SettingsSection section in sections)
                section.Entry.SetEnabled(false);
        }

        public void ClearNavigationPending()
        {
            if (disposed)
                return;
            PrimaryNavigation.ClearPending(MobileDestination.Settings);
            backAction.SetLoading(false);
            backAction.SetEnabled(true);
        }

        public void ApplyAvailability(
            bool enabled,
            bool recoveryAvailable,
            bool hasPendingImport,
            bool diagnosticsAvailable,
            bool identityAvailable,
            bool conflictAvailable)
        {
            if (disposed)
                return;
            UiLanguageAction.SetEnabled(enabled);
            CardLanguageAction.SetEnabled(enabled);
            SoundAction.SetEnabled(enabled);
            MotionAction.SetEnabled(enabled);
            HapticsAction.SetEnabled(enabled);
            SpeedAction.SetEnabled(enabled);
            WifiOnlyAction.SetEnabled(enabled);
            ExportAction.SetEnabled(enabled && recoveryAvailable);
            ImportAction.SetEnabled(enabled && recoveryAvailable);
            ConfirmImportAction.SetEnabled(enabled && recoveryAvailable && hasPendingImport);
            RetryImportAction.SetEnabled(enabled && recoveryAvailable);
            RecoveryFlowBackAction.SetEnabled(enabled);
            ExportDiagnosticsAction.SetEnabled(enabled && diagnosticsAvailable);
            ClearDiagnosticsAction.SetEnabled(enabled && diagnosticsAvailable);
            DiagnosticsDoneAction.SetEnabled(enabled);
            CloudDoneAction.SetEnabled(enabled);
            CloudRetryAction.SetEnabled(enabled && conflictAvailable);
            CloudReturnAction.SetEnabled(enabled);
            AccountReturnAction.SetEnabled(enabled);
            IdentityAction.SetEnabled(enabled && identityAvailable);
            KeepLocalAction.SetEnabled(enabled && conflictAvailable);
            UseCloudAction.SetEnabled(enabled && conflictAvailable);
            MergeAction.SetEnabled(enabled && conflictAvailable);
            backAction.SetEnabled(enabled);
            foreach (SettingsSection section in sections)
                section.Entry.SetEnabled(enabled);
            foreach (MobileDestination destination in Enum.GetValues(typeof(MobileDestination)))
                PrimaryNavigation.GetAction(destination).SetEnabled(enabled);
        }

        public void Dispose()
        {
            if (disposed)
                return;
            disposed = true;
            CardUiText.TextChanged -= RefreshCurrentText;
            Scroll.contentViewport.UnregisterCallback<GeometryChangedEvent>(OnFlowViewportChanged);
            ClearRestoredArtwork();
            ClearDiagnosticsArtwork();
            accountCardImages.Dispose();
            cloudCardImages.Dispose();
            accessibility?.Dispose();
            typography?.Dispose();
            VisualElement documentRoot = Document != null ? Document.rootVisualElement : null;
            systemBack.DisposeBinding();
            VisualElement focusedElement = documentRoot?.panel?.focusController?.focusedElement as VisualElement;
            if (focusedElement != null && documentRoot.Contains(focusedElement))
                focusedElement.Blur();
            foreach (MobileActionControl action in settingActions)
                action.Dispose();
            foreach (SettingsSection section in sections)
                section.Entry.Dispose();
            backAction.Dispose();
            PrimaryNavigation.Dispose();
            Confirmation.Dispose();
            Shell.Dispose();
            documentRoot?.Clear();
        }

        public bool TryCloseSection()
        {
            if (TryCloseDiagnosticsResult() || TryCloseCloudResult())
                return true;
            if (activeSection == null)
                return false;
            SettingsSection previous = activeSection;
            ShowSection(null);
            previous.Entry.Root.schedule.Execute(() =>
            {
                if (disposed || activeSection != null)
                    return;
                Scroll.ScrollTo(previous.Entry.Root);
                previous.Entry.Root.Focus();
                MobileAccessibility.RequestFocus("settings/section/" + previous.Id);
            }).StartingIn(32);
            return true;
        }

        internal void BindSettingsSections(MobileAccessibilityPageBindings binding)
        {
            foreach (SettingsSection section in sections)
            {
                if (section.GroupHeading != null)
                    binding.Text(section.GroupHeading.name, section.GroupHeading, true);
                binding.Action("section/" + section.Id, section.Entry, () => section.Summary.text);
            }
        }

        private SettingsSection CreateSection(string id, string bodyName, string titleKey,
            Label heading = null, Func<string> summary = null)
        {
            var section = new SettingsSection
            {
                Id = id, TitleKey = titleKey, Body = RequiredElement(bodyName), GroupHeading = heading, ReadSummary = summary
            };
            string entryName = "settings-open-" + id;
            section.Entry = Add(entryName + "-slot", entryName, () => ShowSection(section));
            section.Entry.Root.AddToClassList("settings-hub__row");
            section.Summary = new Label { pickingMode = PickingMode.Ignore };
            section.Summary.AddToClassList("settings-hub__summary");
            section.Entry.Root.Add(section.Summary);
            var chevron = new Label("›") { pickingMode = PickingMode.Ignore };
            chevron.AddToClassList("settings-hub__chevron");
            section.Entry.Root.Add(chevron);
            return section;
        }

        private void ShowSection(SettingsSection section)
        {
            activeSection = section;
            hub.EnableInClassList("is-hidden", section != null);
            foreach (SettingsSection candidate in sections)
                candidate.Body.EnableInClassList("is-hidden", candidate != section);
            Scroll.scrollOffset = Vector2.zero;
            RefreshPageTitle();
            if (section == null)
                return;
            TopBar.Title.schedule.Execute(() =>
            {
                if (!disposed && activeSection == section)
                    MobileAccessibility.RequestFocus("settings/title");
            }).StartingIn(32);
        }

        private void RefreshPageTitle()
        {
            if (activeSection == null)
                TopBar.SetText(CardUiText.Get("settings.title"), CardUiText.Get("settings.subtitle"));
            else if (DiagnosticsResultActive)
                TopBar.SetText(CardUiText.Get("settings.diagnostics.result.title"), null);
            else if (CloudResultActive)
                TopBar.SetText(CardUiText.Get(CloudFailureActive
                    ? "settings.cloud.failure.title" : "settings.cloud.result.title"), null);
            else
                TopBar.SetText(CardUiText.Get(RecoveryFlowActive ? RecoveryPageKey() : activeSection.TitleKey), null);
        }

        private MobileActionControl Add(
            string slotName,
            string actionName,
            Action clicked,
            MobileActionTone tone = MobileActionTone.Standard)
        {
            var action = new MobileActionControl(
                actionName,
                string.Empty,
                clicked ?? throw new ArgumentNullException(actionName),
                tone);
            RequiredElement(slotName).Add(action.Root);
            return action;
        }

        private Label RequiredLabel(string name) =>
            Scroll.Q<Label>(name) ?? throw new InvalidOperationException(
                "The mobile settings view is missing label '" + name + "'.");

        private VisualElement RequiredElement(string name) =>
            Scroll.Q<VisualElement>(name) ?? throw new InvalidOperationException(
                "The mobile settings view is missing element '" + name + "'.");

        private sealed class CollectionArtwork : IDisposable
        {
            private readonly List<AsyncCardImageView> views = new List<AsyncCardImageView>(3);
            private CardTextureCache cache;

            public void Show(
                IContentImageSource source, IReadOnlyList<PrintingDefinition> printings, VisualElement[] slots)
            {
                Dispose();
                if (source == null || printings.Count == 0)
                    return;
                cache = new CardTextureCache(source, slots.Length);
                for (int index = 0; index < Math.Min(printings.Count, slots.Length); index++)
                {
                    var view = new AsyncCardImageView(cache, decorative: true);
                    views.Add(view);
                    slots[index].Add(view.Element);
                    view.Bind(printings[index]);
                }
            }

            public void Dispose()
            {
                foreach (AsyncCardImageView view in views)
                {
                    view.Dispose();
                    view.Element.RemoveFromHierarchy();
                }
                views.Clear();
                cache?.Dispose();
                cache = null;
            }
        }

        private static string SettingValue(string labelKey, string valueKeyOrText, bool localizeValue = true)
        {
            // Decimal values contain a dot too; only explicit localization keys are looked up.
            string value = localizeValue && valueKeyOrText != null
                ? CardUiText.Get(valueKeyOrText)
                : valueKeyOrText ?? string.Empty;
            return CardUiText.Format("settings.value", CardUiText.Get(labelKey), value);
        }

        private static string LanguageKey(string languageId)
        {
            if (string.IsNullOrWhiteSpace(languageId))
                return "language.en";
            string normalized = languageId.Replace('_', '-');
            int separator = normalized.IndexOf('-');
            string root = separator > 0 ? normalized.Substring(0, separator) : normalized;
            return "language." + root.ToLowerInvariant();
        }
    }
}
