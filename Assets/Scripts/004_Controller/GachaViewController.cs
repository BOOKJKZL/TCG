using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Gacha.Application;
using Gacha.Domain;
using Gacha.Presentation;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

public sealed class GachaViewController : MonoBehaviour
{
    private enum GachaPageState
    {
        Loading,
        Selection,
        Prepared,
        Opening,
        CommittedFailure,
        Revealing,
        RevealOverview,
        Summary,
        Recovery,
        History,
        Error
    }

    private sealed class ProductRow
    {
        public ProductDefinition Product;
        public AsyncCardImageView Image;
        public Label Name;
        public Label Metadata;
        public IDisposable Accessibility;
    }

    private sealed class OpeningHistoryRow
    {
        public Label Group;
        public VisualElement Summary;
        public Image Artwork;
        public Label Product;
        public Label Details;
        public Label Saved;
        public Label Unavailable;
        public ProductOpeningHistoryEntry Entry;
        public OpeningPresentationReceipt Receipt;
        public MobileActionControl View;
        public IDisposable Accessibility;
        public IDisposable ViewAccessibility;
    }

    private sealed class RevealEntry
    {
        public PrintingDefinition Printing;
        public InventoryAward Award;
        public int ProductIndex;
    }

    private sealed class SummaryRow
    {
        public VisualElement Root;
        public VisualElement Thumbnail;
        public PrintingDefinition Printing;
        public AsyncCardImageView Preview;
        public IDisposable Accessibility;
    }

    [SerializeField] private UIDocument uiDocument;
    [SerializeField] private VisualTreeAsset viewAsset;
    [SerializeField] private string productId;
    [SerializeField, Range(1, 20)] private int cardsPerPack = 5;
    [SerializeField, Range(8, 64)] private int textureCacheCapacity = 24;

    private readonly List<ProductDefinition> products = new List<ProductDefinition>();
    private readonly List<RevealEntry> revealEntries = new List<RevealEntry>();
    private readonly HashSet<AsyncCardImageView> imageViews = new HashSet<AsyncCardImageView>();

    private UniversalCatalog catalog;
    private ProductOpeningService openingService;
    private bool openingJournalUsesPlayerInventory;
    private ProductDefinition selectedProduct;
    private ProductRuleProfile selectedProfile;
    private ProductOddsSummary selectedOdds;
    private ProductOpeningTheme selectedTheme = ProductOpeningThemeService.DefaultTheme;
    private ProductOpeningBatchOutcome currentBatchOutcome;
    private OpeningPresentationReceipt savedOpening;
    private OpeningHistoryData savedOpeningRecord;
    private ProductDefinition savedOpeningProduct;
    private int savedRevealCount;
    private const string OpeningPresentationProgressKey = "gacha.opening.presentation";
    private CardTextureCache textureCache;
    private int revealIndex = -1;
    private int preparedProductCount = 1;
    private bool packAnimating;
    private bool revealAnimating;
    private bool currentRevealHighlighted;
    private string appliedThemeClass;
    private string frozenContentLanguageId;
    private Texture2D selectedThemeArtwork;
    private Texture2D selectedThemeBackArtwork;
    private GachaPageState pageState = GachaPageState.Loading;
    private bool pendingContentLanguageRefresh;
    private bool navigationRequested;
    private bool navigationFailed;
    private SystemBackNavigation systemBack;
    private bool destroyed;
    private int pendingConfirmationCount;
    private string requestedHomeProductId;
    private bool prepareHomeProduct;
    private bool homeProductUnavailable;
    private string homeProductId;
    private bool homeProductPrepared;
    private bool homePackDetail;
    private GachaPageState historyReturnPage;

    private VisualElement root;
    private VisualElement body;
    private VisualElement selectionPage;
    private ScrollView selectedProductScroll;
    private VisualElement selectedProductDetail;
    private VisualElement detailExamples;
    private VisualElement detailExamplesList;
    private Label detailExamplesTitle;
    private Label detailRuleTitle;
    private MobileActionControl detailPokedexAction;
    private VisualElement batchActions;
    private VisualElement scrollingActions;
    private VisualElement detailFooter;
    private readonly List<AsyncCardImageView> detailPreviewImages = new List<AsyncCardImageView>();
    private readonly List<IDisposable> detailPreviewSemantics = new List<IDisposable>();
    private readonly List<IDisposable> ruleSourceSemantics = new List<IDisposable>();
    private readonly List<IDisposable> oddsSemantics = new List<IDisposable>();
    private VisualElement openingPage;
    private VisualElement selectedArtSlot;
    private VisualElement oddsList;
    private VisualElement ruleSourceList;
    private VisualElement packStage;
    private VisualElement packParticleLayer;
    private VisualElement packShell;
    private VisualElement interactivePackHost;
    private VisualElement revealStage;
    private VisualElement revealParticleLayer;
    private VisualElement revealCard;
    private VisualElement revealAura;
    private VisualElement revealArtSlot;
    private VisualElement revealOverview;
    private ScrollView revealOverviewScroll;
    private VisualElement revealOverviewGrid;
    private VisualElement summaryStage;
    private ListView productList;
    private ScrollView summaryList;
    private VisualElement summaryArtwork;
    private VisualElement openingHistory;
    private VisualElement openingHistoryPage;
    private ListView openingHistoryList;
    private Label openingHistoryEmpty;
    private VisualElement openingHistoryResult;
    private Label openingHistoryResultProduct;
    private Label openingHistoryResultMeta;
    private ScrollView openingHistoryResultList;
    private readonly Dictionary<string, OpeningPresentationReceipt> openingHistoryReceipts =
        new Dictionary<string, OpeningPresentationReceipt>(StringComparer.Ordinal);
    private readonly List<SummaryRow> openingHistoryResultRows = new List<SummaryRow>();
    private ProductOpeningHistoryEntry historyViewedEntry;
    private OpeningPresentationReceipt historyViewedReceipt;
    private IVisualElementScheduledItem openingHistoryThumbnailRefresh;
    private IVisualElementScheduledItem historyReturnFocus;
    private ScrollView openingRecoveryPage;
    private VisualElement openingRecoveryLayout;
    private Image openingRecoveryArtwork;
    private Image openingRecoveryPackArtwork;
    private Label openingRecoveryTitle;
    private Label openingRecoveryBody;
    private Label openingRecoveryProduct;
    private Label openingRecoveryProgress;
    private Label openingRecoveryPackCount;
    private Label openingRecoverySaved;
    private Label openingRecoveryNote;
    private Label title;
    private Label subtitle;
    private Label status;
    private Label selectedName;
    private Label selectedMetadata;
    private Label ruleBadge;
    private Label ruleNotice;
    private Label ruleEvidenceSummary;
    private Label oddsHeading;
    private Label packTitle;
    private Label packHint;
    private Label revealProgress;
    private Label revealName;
    private Label revealMetadata;
    private Label revealNewBadge;
    private Label revealOverviewMetadata;
    private Label revealOverviewProduct;
    private Label revealOverviewSaved;
    private Label summaryTitle;
    private Label summaryMetadata;
    private Label openingStatistics;
    private MobilePageShell mobilePageShell;
    private MobileTypographyBinding typography;
    private MobileAccessibilityPageBindings accessibility;
    private MobileTopBar mobileTopBar;
    private MobilePrimaryNavigation primaryNavigation;
    private MobileConfirmationPresenter confirmationPresenter;
    private InteractivePackCarousel packCarousel;
    private MobileActionControl menuAction;
    private MobileActionControl manageContentAction;
    private MobileActionControl prepareAction;
    private MobileActionControl prepareTenAction;
    private MobileActionControl tearAction;
    private MobileActionControl revealAction;
    private MobileActionControl revealAllAction;
    private MobileActionControl revealOverviewResultsAction;
    private MobileActionControl backToProductsAction;
    private MobileActionControl openAgainAction;
    private MobileActionControl summaryCollectionAction;
    private MobileActionControl productOpeningHistoryAction;
    private MobileActionControl summaryOpeningHistoryAction;
    private MobileActionControl recoveryContinueAction;
    private MobileActionControl recoveryResultsAction;
    private MobileActionControl recoveryHistoryAction;
    private MobileActionControl errorRetryAction;
    private MobileActionControl errorManageAction;
    private MobileActionControl errorHomeAction;
    private readonly List<MobileActionControl> ruleSourceActions = new List<MobileActionControl>();
    private readonly List<SummaryRow> summaryRows = new List<SummaryRow>();
    private readonly List<SummaryRow> revealOverviewRows = new List<SummaryRow>();
    private readonly List<AsyncCardImageView> summaryPreviews = new List<AsyncCardImageView>();
    private IVisualElementScheduledItem summaryThumbnailRefresh;
    private IVisualElementScheduledItem revealOverviewThumbnailRefresh;
    private IVisualElementScheduledItem revealOverviewLayoutRefresh;

    private AsyncCardImageView selectedImage;
    private AsyncCardImageView revealImage;
    private IVisualElementScheduledItem packAnimation;
    private IVisualElementScheduledItem revealAnimation;
    private ThemeParticleField packParticles;
    private ThemeParticleField revealParticles;
    private PlayerUiErrorPresenter errorPresenter;
    private bool shellInitialized;
    private bool contentLanguageSubscribed;

    public static IInventoryProgressStore InventoryStoreOverride { private get; set; }
    public static ICatalogProvider CatalogProviderOverride { private get; set; }
    public static Action<string> SceneLoaderOverride { private get; set; }
    public static bool? MultiTouchPackOverride { private get; set; }

    public bool IsReady { get; private set; }
    public string InitializationError { get; private set; }
    public int ProductCount => products.Count;
    public string SelectedProductId => selectedProduct?.Id;
    public ProductRuleTrust SelectedRuleTrust => selectedProfile?.Trust ?? ProductRuleTrust.Simulated;
    public ProductRuleConfidence SelectedRuleConfidence =>
        selectedProfile?.Confidence ?? ProductRuleConfidence.Unverified;
    public string SelectedRuleProfileId => selectedProfile?.Id;
    public string SelectedRuleRegionId => selectedProfile?.RegionId;
    public int SelectedRuleEvidenceCount => selectedProfile?.Evidence.Count ?? 0;
    public string SelectedThemeId => selectedTheme?.Id;
    public string SelectedThemeStyleClass => selectedTheme?.StyleClass;
    public string SelectedThemePackAudioKey => selectedTheme?.PackOpenAudioKey;
    public string SelectedThemeRareAudioKey => selectedTheme?.RareRevealAudioKey;
    public string SelectedThemeArtworkResourcePath => selectedTheme?.PackArtworkResourcePath;
    public bool HasSelectedThemeArtwork => selectedThemeArtwork != null;
    public int SelectedInteractivePackIndex => packCarousel?.SelectedIndex ?? -1;
    public InteractivePackGesturePhase InteractivePackPhase =>
        packCarousel?.SelectedPack.Phase ?? InteractivePackGesturePhase.Idle;
    public bool IsCurrentRevealHighlighted => currentRevealHighlighted;
    public int PackParticleCount => packParticles?.ActiveParticleCount ?? 0;
    public int RevealParticleCount => revealParticles?.ActiveParticleCount ?? 0;
    public bool ArePackParticlesRunning => packParticles?.IsRunning ?? false;
    public bool AreRevealParticlesRunning => revealParticles?.IsRunning ?? false;
    public int LastOpenedCardCount => currentBatchOutcome?.Draws.Sum(draw => draw.Printings.Count) ??
                                      savedOpeningRecord?.CardCount ?? 0;
    public int LastOpenedProductCount => currentBatchOutcome?.Draws.Count ?? savedOpeningRecord?.ProductCount ?? 0;
    private bool HasCommittedPresentation => currentBatchOutcome != null || savedOpening != null;
    private int ActiveNewPrintingCount => currentBatchOutcome?.Inventory.NewPrintingCount ??
                                          savedOpeningRecord?.NewPrintingCount ?? 0;
    private int ActiveProductOrdinal => currentBatchOutcome?.Inventory.ProductsOpened ??
                                       savedOpening?.Packs[savedOpening.Packs.Count - 1].Ordinal ?? 0;
    public int PreparedProductCount => preparedProductCount;
    public int RecentHistoryCount => openingService?.GetOpeningHistory(10).Count ?? 0;
    public int RevealedCount => revealIndex + 1;
    public int CachedTextureCount => textureCache?.Count ?? 0;
    public long CachedTextureBytes => textureCache?.DecodedBytes ?? 0L;
    public long CachedTextureBudgetBytes => textureCache?.MaximumDecodedBytes ?? 0L;
    public bool IsSummaryVisible => summaryStage != null && summaryStage.resolvedStyle.display == DisplayStyle.Flex;
    public bool IsConfirmationVisible => confirmationPresenter?.IsVisible ?? false;
    public string CurrentStage => pageState.ToString();
    public string FrozenContentLanguageId => frozenContentLanguageId;

    public event Action<ProductDrawResult> PackOpened;
    public event Action<string> InitializationFailed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRuntimeState()
    {
        InventoryStoreOverride = null;
        CatalogProviderOverride = null;
        SceneLoaderOverride = null;
        MultiTouchPackOverride = null;
    }

    private void Awake()
    {
        EnsureDocumentAssets();
    }

    private IEnumerator Start()
    {
        try
        {
            EnsureShell();
        }
        catch (Exception exception)
        {
            ShowInitializationFailure(PlayerUiErrorMapper.FromException(exception), exception);
            yield break;
        }
        while (LocalizationSettings.SelectedLocale == null)
            yield return null;
        RefreshLocalizedChrome();
        yield return null;
        LoadCatalog(false);
    }

    private void OnDestroy()
    {
        systemBack?.DisposeBinding();
        destroyed = true;
        CancelHistoryReturnFocus();
        root?.UnregisterCallback<PointerDownEvent>(OnHistoryPointerDown, TrickleDown.TrickleDown);
        if (summaryList != null)
        {
            summaryList.verticalScroller.valueChanged -= OnSummaryScrollChanged;
            summaryList.contentViewport.UnregisterCallback<GeometryChangedEvent>(OnSummaryViewportChanged);
            summaryList.contentContainer.UnregisterCallback<GeometryChangedEvent>(OnSummaryViewportChanged);
            summaryStage.UnregisterCallback<GeometryChangedEvent>(OnSummaryViewportChanged);
        }
        ClearSummaryRows();
        if (revealOverviewScroll != null)
        {
            revealOverviewScroll.verticalScroller.valueChanged -= OnRevealOverviewScrollChanged;
            revealOverviewScroll.contentViewport.UnregisterCallback<GeometryChangedEvent>(OnRevealOverviewViewportChanged);
        }
        CloseRevealOverview();
        if (openingHistoryResultList != null)
        {
            openingHistoryResultList.verticalScroller.valueChanged -= OnOpeningHistoryResultScrollChanged;
            openingHistoryResultList.contentViewport.UnregisterCallback<GeometryChangedEvent>(OnOpeningHistoryResultViewportChanged);
        }
        ClearOpeningHistoryResult();
        openingRecoveryPage?.contentViewport.UnregisterCallback<GeometryChangedEvent>(OnRecoveryViewportChanged);
        accessibility?.Dispose();
        accessibility = null;
        ClearSummaryArtwork();
        if (productList != null)
            productList.selectionChanged -= OnProductSelectionChanged;
        openingHistoryList?.Query<VisualElement>(className: "gacha-history-item").ForEach(DestroyHistoryRow);
        DisposeRuleSourceActions();
        ClearDetailPreviews();
        ClearSemantics(oddsSemantics);
        DisposeAction(ref detailPokedexAction);
        confirmationPresenter?.Dispose();
        confirmationPresenter = null;
        if (packCarousel != null)
        {
            packCarousel.TearAccepted -= OnInteractivePackAccepted;
            packCarousel.Dispose();
            packCarousel = null;
        }
        primaryNavigation?.Dispose();
        primaryNavigation = null;
        DisposeAction(ref menuAction);
        DisposeAction(ref manageContentAction);
        DisposeAction(ref prepareAction);
        DisposeAction(ref prepareTenAction);
        DisposeAction(ref tearAction);
        DisposeAction(ref revealAction);
        DisposeAction(ref revealAllAction);
        DisposeAction(ref revealOverviewResultsAction);
        DisposeAction(ref backToProductsAction);
        DisposeAction(ref openAgainAction);
        DisposeAction(ref summaryCollectionAction);
        DisposeAction(ref productOpeningHistoryAction);
        DisposeAction(ref summaryOpeningHistoryAction);
        DisposeAction(ref recoveryContinueAction);
        DisposeAction(ref recoveryResultsAction);
        DisposeAction(ref recoveryHistoryAction);
        DisposeAction(ref errorRetryAction);
        DisposeAction(ref errorManageAction);
        DisposeAction(ref errorHomeAction);
        mobilePageShell?.Dispose();
        if (typography != null)
            typography.Source.Changed -= OnRevealOverviewFontScaleChanged;
        typography?.Dispose();
        mobilePageShell = null;
        errorPresenter?.Dispose();
        errorPresenter = null;
        if (ApplicationServices.IsConfigured)
        {
            ApplicationServices.Languages.UiLanguageChanged -= OnUiLanguageChanged;
            ApplicationServices.Languages.ContentLanguageChanged -= OnContentLanguageChanged;
        }
        LocalizationSettings.SelectedLocaleChanged -= OnSelectedLocaleChanged;
        CardUiText.TextChanged -= OnCardUiTextChanged;

        packAnimation?.Pause();
        revealAnimation?.Pause();
        packParticles?.Dispose();
        revealParticles?.Dispose();
        packParticles = null;
        revealParticles = null;
        foreach (AsyncCardImageView imageView in imageViews.ToArray())
            imageView.Dispose();
        imageViews.Clear();
        textureCache?.Dispose();
        textureCache = null;
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
            CompleteActiveAnimationsForPause();
    }

    public bool TryInitialize()
    {
        if (IsReady)
            return true;

        try
        {
            EnsureShell();
            return LoadCatalog(false);
        }
        catch (Exception exception)
        {
            ShowInitializationFailure(PlayerUiErrorMapper.FromException(exception), exception);
            return false;
        }
    }

    public bool RetryInitialization()
    {
        if (!shellInitialized)
            return TryInitialize();
        UIFeedbackService.Play(FeedbackCue.ButtonClick);
        return LoadCatalog(true);
    }

    private void EnsureShell()
    {
        if (shellInitialized)
            return;
        GameApplicationBootstrap.EnsureConfigured();
        EnsureDocumentAssets();
        if (uiDocument == null || uiDocument.panelSettings == null)
            throw new InvalidOperationException("The pack opening UI document is not configured.");
        root = uiDocument.rootVisualElement.Q<VisualElement>("gacha-opening");
        if (root == null)
            throw new InvalidOperationException("GachaView.uxml is not attached to the UIDocument.");
        HideLegacyCanvas();
        body = root.Q<VisualElement>("gacha-body");
        if (body == null)
            throw new InvalidOperationException("GachaView.uxml is missing its mobile body.");
        body.RemoveFromHierarchy();
        mobilePageShell = new MobilePageShell("gacha-opening-page-shell");
        mobilePageShell.Root.AddToClassList("gacha-opening");
        mobileTopBar = new MobileTopBar(string.Empty, string.Empty);
        mobileTopBar.Title.name = "gacha-title";
        mobileTopBar.Subtitle.name = "gacha-subtitle";
        mobilePageShell.HeaderSlot.Add(mobileTopBar.Root);
        mobilePageShell.ContentSlot.Add(body);
        root.Clear();
        root.Add(mobilePageShell.Root);
        systemBack = gameObject.AddComponent<SystemBackNavigation>();
        systemBack.Bind(uiDocument.rootVisualElement, TryHandleBack);
        QueryVisualElements();
        typography = MobileTypography.Bind(body, MobileTypographyProfiles.Gacha);
        typography.Source.Changed += OnRevealOverviewFontScaleChanged;
        ConfigureActions();
        menuAction = new MobileActionControl(
            "gacha-menu-button",
            string.Empty,
            () => TryHandleBack(),
            MobileActionTone.Quiet);
        mobileTopBar.AddAction(menuAction);
        primaryNavigation = new MobilePrimaryNavigation(
            MobileDestination.Gacha,
            NavigatePrimary);
        primaryNavigation.AttachSettingsAction(mobileTopBar);
        mobilePageShell.BottomNavigationSlot.Add(primaryNavigation.BottomNavigation.Root);
        confirmationPresenter = new MobileConfirmationPresenter();
        mobilePageShell.ModalLayer.Add(confirmationPresenter.Root);
        errorPresenter = new PlayerUiErrorPresenter(
            Required<VisualElement>("gacha-error-panel"),
            Required<Label>("gacha-error-title"),
            Required<Label>("gacha-error-body"),
            errorRetryAction.Root,
            errorManageAction.Root,
            errorHomeAction.Root);
        ConfigureProductList();
        ConfigureAccessibility();
        ApplicationServices.Languages.UiLanguageChanged += OnUiLanguageChanged;
        LocalizationSettings.SelectedLocaleChanged += OnSelectedLocaleChanged;
        CardUiText.TextChanged += OnCardUiTextChanged;
        shellInitialized = true;
        RefreshLocalizedChrome();
        pageState = GachaPageState.Loading;
        ApplyActionAvailability();
        SetStatus(CardUiText.Get("common.status.loading"), false);
        HomeSceneRequest.TryConsumeProduct(out requestedHomeProductId, out prepareHomeProduct);
        homeProductId = requestedHomeProductId;
        homeProductPrepared = prepareHomeProduct;
    }

    private bool LoadCatalog(bool forceReload)
    {
        navigationFailed = false;
        IsReady = false;
        InitializationError = null;
        pageState = GachaPageState.Loading;
        pendingConfirmationCount = 0;
        confirmationPresenter?.Hide();
        errorPresenter.Hide();
        ApplyActionAvailability();
        SetStatus(CardUiText.Get("common.status.loading"), false);
        try
        {
            CatalogLoadResult load = CatalogProviderOverride?.Load() ??
                                     ApplicationServices.Catalog.EnsureLoaded(forceReload);
            if (!load.Succeeded)
            {
                ShowInitializationFailure(PlayerUiErrorMapper.FromCatalog(load), load.ErrorMessage);
                return false;
            }
            if (!ApplicationServices.HasContentImages)
            {
                ShowInitializationFailure(
                    PlayerUiErrorMapper.Create(PlayerUiErrorCode.ServiceUnavailable),
                    "The installed content image service is unavailable.");
                return false;
            }

            catalog = load.Catalog;
            ApplicationServices.Languages.RefreshContentLanguage(catalog);
            if (textureCache == null)
            {
                textureCache = new CardTextureCache(ApplicationServices.Images, textureCacheCapacity);
                selectedImage = Track(new AsyncCardImageView(textureCache));
                revealImage = Track(new AsyncCardImageView(textureCache));
                selectedImage.Element.AddToClassList("gacha-selected-art");
                revealImage.Element.AddToClassList("gacha-reveal-art");
                selectedArtSlot.Add(selectedImage.Element);
                revealArtSlot.Add(revealImage.Element);
            }

            IsReady = true;
            RebuildProducts();
            ShowSelectionPage();
            RefreshLocalizedChrome();
            if (!TryShowOpeningRecovery())
                ApplyHomeProductRequest();
            if (!contentLanguageSubscribed)
            {
                ApplicationServices.Languages.ContentLanguageChanged += OnContentLanguageChanged;
                contentLanguageSubscribed = true;
            }
            InitializationError = null;
            Debug.Log($"Pack opening ready: {products.Count} installed products.");
            return true;
        }
        catch (Exception exception)
        {
            ShowInitializationFailure(PlayerUiErrorMapper.FromException(exception), exception);
            return false;
        }
    }

    private void ShowInitializationFailure(PlayerUiError error, object developerDetail)
    {
        InitializationError = developerDetail?.ToString() ?? "Gacha initialization failed.";
        IsReady = false;
        pageState = GachaPageState.Error;
        pendingConfirmationCount = 0;
        confirmationPresenter?.Hide();
        if (selectionPage != null) selectionPage.style.display = DisplayStyle.None;
        if (openingPage != null) openingPage.style.display = DisplayStyle.None;
        if (manageContentAction != null) manageContentAction.Root.style.display = DisplayStyle.None;
        SetStatus(string.Empty, false);
        errorPresenter?.Show(error);
        ApplyActionAvailability();
        Debug.LogWarning("Gacha content could not be initialized: " + InitializationError);
        InitializationFailed?.Invoke(InitializationError);
    }

    private void ApplyHomeProductRequest()
    {
        if (requestedHomeProductId == null)
            return;
        bool prepare = prepareHomeProduct;
        requestedHomeProductId = null;
        prepareHomeProduct = false;
        if (selectedProduct == null)
        {
            homeProductUnavailable = true;
            SetStatus(CardUiText.Get("home.request.product_unavailable"), true);
            manageContentAction.Root.style.display = DisplayStyle.Flex;
            return;
        }
        if (prepare)
        {
            RequestOpenConfirmation(1);
            return;
        }
        SetHomePackDetail(true);
        selectedProductScroll.scrollOffset = Vector2.zero;
        root.schedule.Execute(() => MobileAccessibility.RequestFocus("gacha/title"));
    }

    public void OnOpenPack()
    {
        RequestOpenConfirmation(1);
    }

    public bool PrepareSelectedProduct()
    {
        return PrepareSelectedBatch(1);
    }

    public bool PrepareTenProducts()
    {
        return PrepareSelectedBatch(10);
    }

    public bool RequestOpenConfirmation(int productCount)
    {
        if (destroyed || !IsReady || selectedProduct == null || selectedProfile == null ||
            (pageState != GachaPageState.Selection && pageState != GachaPageState.Summary) ||
            (productCount != 1 && productCount != 10))
            return false;

        pendingConfirmationCount = productCount;
        string selectedId = selectedProduct.Id;
        string contentLanguageId = ApplicationServices.Languages.ContentLanguage.ResolvedLanguageId;
        GachaPageState requestedFrom = pageState;
        string productName = selectedProduct.GetDisplayName(contentLanguageId);
        confirmationPresenter.Show(
            CardUiText.Get("gacha.confirm.title"),
            CardUiText.Format(
                "gacha.confirm.body",
                productCount,
                productName,
                CardUiText.LanguageName(contentLanguageId),
                RuleTrustLabel(selectedProfile.Trust)),
            CardUiText.Get("gacha.action.confirm_open"),
            CardUiText.Get("common.action.cancel"),
            () =>
            {
                pendingConfirmationCount = 0;
                if (destroyed || pageState != requestedFrom ||
                    selectedProduct == null || !string.Equals(selectedProduct.Id, selectedId, StringComparison.Ordinal) ||
                    !string.Equals(
                        ApplicationServices.Languages.ContentLanguage.ResolvedLanguageId,
                        contentLanguageId,
                        StringComparison.OrdinalIgnoreCase))
                    return;
                PrepareSelectedBatch(productCount);
            },
            () =>
            {
                pendingConfirmationCount = 0;
                if (homePackDetail && pageState == GachaPageState.Selection)
                {
                    string target = productCount == 1 ? "gacha/prepare" : "gacha/prepare-ten";
                    root.schedule.Execute(() => MobileAccessibility.RequestFocus(target));
                }
            },
            false);
        return true;
    }

    private bool PrepareSelectedBatch(int productCount)
    {
        if (!IsReady || selectedProduct == null || selectedProfile == null || packAnimating ||
            (pageState != GachaPageState.Selection && pageState != GachaPageState.Summary))
            return false;

        pendingConfirmationCount = 0;
        preparedProductCount = productCount;
        frozenContentLanguageId = ApplicationServices.Languages.ContentLanguage.ResolvedLanguageId;
        pageState = GachaPageState.Prepared;
        UIFeedbackService.Play(FeedbackCue.Confirm);
        SetStatus(string.Empty, false);
        currentBatchOutcome = null;
        revealEntries.Clear();
        revealIndex = -1;
        selectionPage.style.display = DisplayStyle.None;
        openingPage.style.display = DisplayStyle.Flex;
        packStage.style.display = DisplayStyle.Flex;
        revealStage.style.display = DisplayStyle.None;
        summaryStage.style.display = DisplayStyle.None;
        ClearSummaryRows();
        ClearSummaryArtwork();
        packShell.style.opacity = 1f;
        packShell.style.scale = new Scale(Vector3.one);
        packCarousel.SetPresentation(selectedTheme.PackPresentation);
        packCarousel.SetTextures(selectedThemeArtwork, selectedThemeBackArtwork);
        packCarousel.SetItemCount(10);
        packCarousel.Reset();
        revealAura.RemoveFromClassList("is-highlighted");
        revealAura.style.opacity = 0f;
        currentRevealHighlighted = false;
        revealParticles.Stop();
        packParticles.PlayAmbient(selectedTheme.ParticleTheme);
        tearAction.SetEnabled(true);
        packTitle.text = productCount == 1
            ? DisplayName(selectedProduct, frozenContentLanguageId)
            : CardUiText.Format(
                "gacha.pack.batch_title",
                productCount,
                DisplayName(selectedProduct, frozenContentLanguageId));
        packHint.text = PackInteractionHint(productCount);
        ApplyActionAvailability();
        AnimatePackReady();
        return true;
    }

    public bool TearPack()
    {
        if (!IsReady || selectedProduct == null || pageState != GachaPageState.Prepared ||
            packAnimating || currentBatchOutcome != null)
            return false;

        ProductOpeningBatchOutcome committedOutcome;
        try
        {
            pageState = GachaPageState.Opening;
            ApplyActionAvailability();
            committedOutcome = openingService.OpenBatch(selectedProduct.Id, preparedProductCount);
        }
        catch (Exception exception)
        {
            currentBatchOutcome = null;
            pageState = GachaPageState.Prepared;
            packCarousel?.SelectedPack.ResetInteraction();
            ApplyActionAvailability();
            SetStatus(PlayerUiErrorText.Body(PlayerUiErrorMapper.FromException(exception)), true);
            Debug.LogWarning($"Pack opening failed: {exception.Message}");
            InitializationFailed?.Invoke(exception.Message);
            UIFeedbackService.Play(FeedbackCue.Error);
            return false;
        }

        // OpenBatch is the irreversible inventory boundary. Once it returns, never clear the
        // outcome or return to Prepared: presentation/event failures must not allow a second draw.
        currentBatchOutcome = committedOutcome;
        tearAction.SetEnabled(false);
        try
        {
            BuildRevealEntries();
        }
        catch (Exception exception)
        {
            ShowCommittedPresentationFailure(exception);
            return true;
        }

        NotifyPackOpenedSafely();
        try
        {
            RefreshOpeningJournal();
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Pack journal refresh failed after inventory commit: {exception}");
        }

        packAnimating = true;
        UIFeedbackService.Play(FeedbackCue.PackOpen, selectedTheme.PackOpenAudioKey, true);
        AnimatePackTear(BeginRevealStage);
        return true;
    }

    private void OnInteractivePackAccepted()
    {
        if (!TearPack() && pageState == GachaPageState.Prepared)
            packCarousel?.SelectedPack.ResetInteraction();
    }

    private void NotifyPackOpenedSafely()
    {
        Delegate[] subscribers = PackOpened?.GetInvocationList();
        if (subscribers == null)
            return;

        foreach (ProductDrawResult draw in currentBatchOutcome.Draws)
        {
            foreach (Delegate subscriber in subscribers)
            {
                try
                {
                    ((Action<ProductDrawResult>)subscriber).Invoke(draw);
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"Pack opened subscriber failed after inventory commit: {exception}");
                }
            }
        }
    }

    private void ShowCommittedPresentationFailure(Exception exception)
    {
        packAnimation?.Pause();
        packAnimation = null;
        packParticles?.Stop();
        packAnimating = false;
        pageState = GachaPageState.CommittedFailure;
        SetStatus(PlayerUiErrorText.Body(PlayerUiErrorMapper.FromException(exception)), true);
        ApplyActionAvailability();
        Debug.LogWarning($"Pack presentation failed after inventory commit: {exception}");
        InitializationFailed?.Invoke(exception.Message);
        UIFeedbackService.Play(FeedbackCue.Error);
    }

    public bool RevealNextCard()
    {
        if (pageState != GachaPageState.Revealing || !HasCommittedPresentation ||
            packAnimating || revealAnimating)
            return false;
        if (revealIndex >= revealEntries.Count - 1)
        {
            ShowSummary();
            return true;
        }

        revealIndex++;
        RevealEntry entry = revealEntries[revealIndex];
        revealImage.Bind(entry.Printing);
        revealCard.RemoveFromClassList("is-face-down");
        revealName.text = DisplayName(entry.Printing, entry.Printing.Identity.LanguageId);
        revealMetadata.text = RevealMetadata(entry.Printing, entry.Award.CurrentCount);
        revealNewBadge.text = entry.Award.IsNew
            ? CardUiText.Get("common.badge.new")
            : CardUiText.Get("gacha.badge.owned");
        revealNewBadge.EnableInClassList("is-new", entry.Award.IsNew);
        revealProgress.text = preparedProductCount > 1
            ? CardUiText.Format(
                "gacha.reveal.batch_progress",
                entry.ProductIndex + 1,
                preparedProductCount,
                revealIndex + 1,
                revealEntries.Count)
            : CardUiText.Format("gacha.reveal.progress", revealIndex + 1, revealEntries.Count);
        revealAction.SetLabel(revealIndex == revealEntries.Count - 1
            ? CardUiText.Get("gacha.action.view_results")
            : CardUiText.Get("gacha.action.reveal_next"));

        currentRevealHighlighted = catalog.Rarities.TryGetValue(
            entry.Printing.RarityId,
            out RarityDefinition rarity) && selectedTheme.Highlights(rarity);
        revealAura.EnableInClassList("is-highlighted", currentRevealHighlighted);
        if (currentRevealHighlighted)
            revealParticles.PlayBurst(selectedTheme.ParticleTheme);
        else
            revealParticles.Stop();
        UIFeedbackService.Play(FeedbackCue.CardFlip, true);
        if (currentRevealHighlighted)
        {
            UIFeedbackService.Play(FeedbackCue.RareReveal, selectedTheme.RareRevealAudioKey, true);
        }
        AnimateRevealCard(currentRevealHighlighted, entry.ProductIndex > 0);
        return true;
    }

    public bool RevealAllCards()
    {
        if (pageState != GachaPageState.Revealing || !CanFinishReveal)
            return false;

        FinishReveal();
        return true;
    }

    private bool CanFinishReveal => HasCommittedPresentation && !packAnimating &&
        revealEntries.Count > 0 && !IsSummaryVisible;

    private void FinishReveal()
    {
        revealIndex = revealEntries.Count - 1;
        ShowSummary();
    }

    public void MenuBtnClick()
    {
        TryHandleBack();
    }

    public bool TryHandleBack()
    {
        if (destroyed)
            return false;
        if (confirmationPresenter?.TryCancel() == true)
            return true;
        if (navigationRequested || pageState == GachaPageState.Opening)
            return true;
        UIFeedbackService.Play(FeedbackCue.Back);
        if (pageState == GachaPageState.Revealing)
        {
            // Inventory was committed before presentation. Back skips to its receipt, never redraws.
            CompleteActiveAnimationsForPause();
            RevealAllCards();
        }
        else if (pageState == GachaPageState.RevealOverview)
        {
            CloseRevealOverview();
            pageState = GachaPageState.Revealing;
            revealStage.style.display = DisplayStyle.Flex;
            ApplyOpeningHeader();
            ApplyActionAvailability();
            FocusOpeningStage(GachaPageState.Revealing, "gacha/reveal-all");
        }
        else if (pageState == GachaPageState.History)
        {
            if (historyViewedEntry != null)
                CloseOpeningHistoryResult();
            else
                ReturnFromOpeningHistory();
        }
        else if (pageState == GachaPageState.Recovery)
        {
            ShowSelectionPage();
            ApplyHomeProductRequest();
        }
        else if (pageState == GachaPageState.Prepared || pageState == GachaPageState.Summary ||
                 pageState == GachaPageState.CommittedFailure)
            ShowSelectionPage();
        else
            NavigatePrimary(MobileDestination.Home);
        return true;
    }

    private void NavigatePrimary(MobileDestination destination)
    {
        if (destination == MobileDestination.Gacha || navigationRequested || destroyed ||
            pageState == GachaPageState.Opening)
            return;

        CancelHistoryReturnFocus();
        navigationRequested = true;
        primaryNavigation?.SetPending(destination);
        navigationFailed = false;
        SetStatus(CardUiText.Get("common.navigation.loading"), false);
        ApplyActionAvailability();
        string sceneName = MobilePrimaryNavigation.SceneName(destination);
        bool returningToHomeProduct = destination == MobileDestination.Home && homeProductId != null;
        if (returningToHomeProduct)
            HomeSceneRequest.RememberProductReturn(homeProductId, homeProductPrepared);
        if (destination == MobileDestination.Pokedex)
            HomeSceneRequest.RequestPokedex();
        if (destination == MobileDestination.Content)
            ContentReturnNavigation.RememberCurrentScene(MobilePrimaryNavigation.SceneName(MobileDestination.Gacha));
        if (destination == MobileDestination.Settings)
            SettingsReturnNavigation.Remember(MobileDestination.Gacha);

        void Completed()
        {
            if (destination != MobileDestination.Content)
                ContentReturnNavigation.Clear();
        }
        void Failed(Exception exception)
        {
            if (returningToHomeProduct)
                HomeSceneRequest.ClearProductReturn();
            if (destination == MobileDestination.Pokedex)
                HomeSceneRequest.Clear();
            if (destroyed)
                return;
            navigationRequested = false;
            primaryNavigation?.ClearPending(MobileDestination.Gacha);
            ApplyActionAvailability();
            navigationFailed = true;
            SetStatus(CardUiText.Get("common.navigation.failed"), true);
            Debug.LogWarning("Page navigation failed: " + exception);
        }
        try
        {
            if (SceneLoaderOverride != null)
            {
                SceneLoaderOverride(sceneName);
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

    private void QueryVisualElements()
    {
        selectionPage = Required<VisualElement>("gacha-selection-page");
        selectedProductScroll = Required<ScrollView>("selected-product-scroll");
        selectedProductDetail = Required<VisualElement>("gacha-product-detail");
        detailExamples = Required<VisualElement>("gacha-detail-examples");
        detailExamplesList = Required<VisualElement>("gacha-detail-examples-list");
        detailExamplesTitle = Required<Label>("gacha-detail-examples-title");
        detailRuleTitle = Required<Label>("gacha-detail-rule-title");
        batchActions = Required<VisualElement>("gacha-batch-actions");
        scrollingActions = Required<VisualElement>("gacha-scrolling-actions");
        detailFooter = Required<VisualElement>("gacha-detail-footer");
        openingPage = Required<VisualElement>("gacha-opening-page");
        selectedArtSlot = Required<VisualElement>("selected-art-slot");
        oddsList = Required<VisualElement>("odds-list");
        ruleSourceList = Required<VisualElement>("rule-source-list");
        packStage = Required<VisualElement>("pack-stage");
        packParticleLayer = Required<VisualElement>("pack-particle-layer");
        packShell = Required<VisualElement>("pack-shell");
        interactivePackHost = Required<VisualElement>("interactive-pack-host");
        revealStage = Required<VisualElement>("reveal-stage");
        revealParticleLayer = Required<VisualElement>("reveal-particle-layer");
        revealCard = Required<VisualElement>("reveal-card");
        revealAura = Required<VisualElement>("reveal-aura");
        revealArtSlot = Required<VisualElement>("reveal-art-slot");
        revealOverview = Required<VisualElement>("reveal-overview");
        revealOverviewScroll = Required<ScrollView>("reveal-overview-scroll");
        revealOverviewScroll.verticalScroller.valueChanged += OnRevealOverviewScrollChanged;
        revealOverviewScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        revealOverviewScroll.contentViewport.RegisterCallback<GeometryChangedEvent>(OnRevealOverviewViewportChanged);
        revealOverviewGrid = Required<VisualElement>("reveal-overview-grid");
        revealOverviewMetadata = Required<Label>("reveal-overview-metadata");
        revealOverviewProduct = Required<Label>("reveal-overview-product");
        revealOverviewSaved = Required<Label>("reveal-overview-saved");
        summaryStage = Required<VisualElement>("summary-stage");
        productList = Required<ListView>("product-list");
        summaryList = Required<ScrollView>("summary-list");
        summaryList.verticalScroller.valueChanged += OnSummaryScrollChanged;
        summaryList.contentViewport.RegisterCallback<GeometryChangedEvent>(OnSummaryViewportChanged);
        summaryList.contentContainer.RegisterCallback<GeometryChangedEvent>(OnSummaryViewportChanged);
        summaryStage.RegisterCallback<GeometryChangedEvent>(OnSummaryViewportChanged);
        summaryArtwork = Required<VisualElement>("summary-artwork");
        openingHistory = Required<VisualElement>("opening-history");
        openingHistoryPage = Required<VisualElement>("gacha-opening-history-page");
        openingHistoryList = Required<ListView>("gacha-opening-history-list");
        openingHistoryEmpty = Required<Label>("gacha-opening-history-empty");
        openingHistoryResult = Required<VisualElement>("gacha-opening-history-result");
        openingHistoryResultProduct = Required<Label>("gacha-opening-history-result-product");
        openingHistoryResultMeta = Required<Label>("gacha-opening-history-result-meta");
        openingHistoryResultList = Required<ScrollView>("gacha-opening-history-result-list");
        openingHistoryResultList.verticalScroller.valueChanged += OnOpeningHistoryResultScrollChanged;
        openingHistoryResultList.contentViewport.RegisterCallback<GeometryChangedEvent>(OnOpeningHistoryResultViewportChanged);
        ConfigureOpeningHistoryList();
        openingRecoveryPage = Required<ScrollView>("gacha-opening-recovery-page");
        openingRecoveryPage.contentViewport.RegisterCallback<GeometryChangedEvent>(OnRecoveryViewportChanged);
        openingRecoveryLayout = Required<VisualElement>("gacha-recovery-layout");
        openingRecoveryArtwork = Required<Image>("gacha-recovery-artwork");
        openingRecoveryArtwork.scaleMode = ScaleMode.ScaleToFit;
        openingRecoveryPackArtwork = Required<Image>("gacha-recovery-pack-artwork");
        openingRecoveryPackArtwork.scaleMode = ScaleMode.ScaleToFit;
        openingRecoveryTitle = Required<Label>("gacha-recovery-title");
        openingRecoveryBody = Required<Label>("gacha-recovery-body");
        openingRecoveryProduct = Required<Label>("gacha-recovery-product");
        openingRecoveryProgress = Required<Label>("gacha-recovery-progress");
        openingRecoveryPackCount = Required<Label>("gacha-recovery-pack-count");
        openingRecoverySaved = Required<Label>("gacha-recovery-saved-badge");
        openingRecoveryNote = Required<Label>("gacha-recovery-resume-note");
        title = mobileTopBar.Title;
        subtitle = mobileTopBar.Subtitle;
        status = Required<Label>("gacha-status");
        selectedName = Required<Label>("selected-product-name");
        selectedMetadata = Required<Label>("selected-product-metadata");
        ruleBadge = Required<Label>("rule-badge");
        ruleNotice = Required<Label>("rule-notice");
        ruleEvidenceSummary = Required<Label>("rule-evidence-summary");
        oddsHeading = Required<Label>("odds-heading");
        packTitle = Required<Label>("pack-title");
        packHint = Required<Label>("pack-hint");
        revealProgress = Required<Label>("reveal-progress");
        revealName = Required<Label>("reveal-name");
        revealMetadata = Required<Label>("reveal-metadata");
        revealNewBadge = Required<Label>("reveal-new-badge");
        summaryTitle = Required<Label>("summary-title");
        summaryMetadata = Required<Label>("summary-metadata");
        openingStatistics = Required<Label>("opening-statistics");
        packParticles?.Dispose();
        revealParticles?.Dispose();
        packParticles = new ThemeParticleField(packParticleLayer);
        revealParticles = new ThemeParticleField(revealParticleLayer);
        if (packCarousel == null)
        {
            packCarousel = new InteractivePackCarousel(
                selectedTheme.PackPresentation,
                MultiTouchPackOverride ?? Application.isMobilePlatform);
            packCarousel.TearAccepted += OnInteractivePackAccepted;
            interactivePackHost.Add(packCarousel.Root);
        }
    }

    private void ConfigureProductList()
    {
        productList.virtualizationMethod = CollectionVirtualizationMethod.DynamicHeight;
        productList.selectionType = SelectionType.Single;
        productList.makeItem = MakeProductRow;
        productList.bindItem = BindProductRow;
        productList.unbindItem = UnbindProductRow;
        productList.destroyItem = DestroyProductRow;
        productList.selectionChanged += OnProductSelectionChanged;
    }

    private void ConfigureOpeningHistoryList()
    {
        root.RegisterCallback<PointerDownEvent>(OnHistoryPointerDown, TrickleDown.TrickleDown);
        openingHistoryList.fixedItemHeight = 196f;
        openingHistoryList.makeItem = MakeOpeningHistoryRow;
        openingHistoryList.bindItem = BindOpeningHistoryRow;
        openingHistoryList.unbindItem = (element, _) => ReleaseHistoryRow(element);
        openingHistoryList.destroyItem = DestroyHistoryRow;
    }

    private VisualElement MakeOpeningHistoryRow()
    {
        var item = new VisualElement();
        item.AddToClassList("gacha-history-item");
        var row = new OpeningHistoryRow
        {
            Group = new Label(),
            Summary = new VisualElement(),
            Artwork = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore },
            Product = new Label(),
            Details = new Label(),
            Saved = new Label(),
            Unavailable = new Label()
        };
        var card = new VisualElement();
        var copy = new VisualElement();
        var footer = new VisualElement();
        var view = new VisualElement { name = "gacha-opening-history-view-cards" };
        row.Group.AddToClassList("gacha-stage__hint");
        row.Group.AddToClassList("gacha-history-group");
        card.AddToClassList("gacha-history-card");
        row.Summary.AddToClassList("gacha-history-card__summary");
        row.Artwork.AddToClassList("gacha-history-card__art");
        copy.AddToClassList("gacha-summary-row__copy");
        row.Product.AddToClassList("gacha-summary-row__name");
        row.Details.AddToClassList("gacha-summary-row__metadata");
        row.Saved.AddToClassList("gacha-summary-row__badge");
        row.Saved.AddToClassList("is-new");
        row.Saved.AddToClassList("gacha-history-card__saved");
        footer.AddToClassList("gacha-history-card__result");
        row.Unavailable.AddToClassList("gacha-stage__hint");
        view.AddToClassList("gacha-button");
        view.AddToClassList("gacha-button--quiet");
        row.View = new MobileActionControl(view, () => OpenHistoryResult(row.Entry, row.Receipt),
            fallbackLabelClass: "gacha-button__label");
        copy.Add(row.Product);
        copy.Add(row.Details);
        row.Summary.Add(row.Artwork);
        row.Summary.Add(copy);
        row.Summary.Add(row.Saved);
        footer.Add(row.Unavailable);
        footer.Add(view);
        card.Add(row.Summary);
        card.Add(footer);
        item.Add(row.Group);
        item.Add(card);
        item.userData = row;
        MobileTypography.Bind(item, MobileTypographyProfiles.Gacha);
        return item;
    }

    private void BindOpeningHistoryRow(VisualElement item, int index)
    {
        ReleaseHistoryRow(item);
        var entry = (ProductOpeningHistoryEntry)openingHistoryList.itemsSource[index];
        var row = (OpeningHistoryRow)item.userData;
        row.Entry = entry;
        row.Group.style.display = index < 2 ? DisplayStyle.Flex : DisplayStyle.None;
        row.Group.text = index == 0 ? CardUiText.Get("gacha.history.latest") :
            index == 1 ? CardUiText.Get("gacha.history.older") : string.Empty;
        catalog.Products.TryGetValue(entry.ProductId, out ProductDefinition product);
        row.Product.text = product != null ? DisplayName(product, entry.LanguageId) : entry.ProductId;
        row.Details.text = OpeningRecordDetails(entry);
        row.Saved.text = CardUiText.Get("gacha.opening.saved_badge");
        row.Artwork.image = LoadOpeningPackArtwork(product);
        openingHistoryReceipts.TryGetValue(entry.TransactionId, out row.Receipt);
        bool hasResults = HasOpeningCards(row.Receipt);
        row.View.SetLabel(CardUiText.Get("gacha.history.view_cards"));
        row.View.SetEnabled(hasResults);
        row.View.Root.style.display = hasResults ? DisplayStyle.Flex : DisplayStyle.None;
        row.Unavailable.style.display = hasResults ? DisplayStyle.None : DisplayStyle.Flex;
        row.Unavailable.text = hasResults ? string.Empty : CardUiText.Get(row.Receipt == null ?
            "gacha.history.no_card_details" : "gacha.history.content_missing");
        row.Accessibility = MobileAccessibility.RegisterText(row.Summary, "opening-record/" + entry.TransactionId,
            () => string.Join(". ", new[] { row.Group.text, row.Product.text, row.Details.text, row.Saved.text,
                row.Unavailable.text }.Where(value => !string.IsNullOrEmpty(value))));
        if (hasResults)
            row.ViewAccessibility = MobileAccessibility.RegisterButton(row.View.Root, HistoryCardsId(entry),
                () => row.View.Label.text, () => row.View.IsAvailable, () => row.View.IsSelected,
                () => row.View.IsLoading, row.View.TryActivate, () => row.Product.text);
    }

    private static string HistoryCardsId(ProductOpeningHistoryEntry entry) => "opening-record-result/" + entry.TransactionId;

    private bool HasOpeningCards(OpeningPresentationReceipt receipt) => receipt != null &&
        receipt.Packs.All(pack => pack.Cards.All(card => catalog.Printings.ContainsKey(card.PrintingId)));

    private static string OpeningRecordDetails(ProductOpeningHistoryEntry entry) => CardUiText.Format("gacha.history.details",
        entry.OpenedAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture), entry.ProductCount, entry.CardCount,
        entry.NewPrintingCount, CardUiText.LanguageName(entry.LanguageId));

    private static Texture2D LoadOpeningPackArtwork(ProductDefinition product)
    {
        if (product != null)
        {
            string path = ProductOpeningThemeService.Resolve(product).PackArtworkResourcePath;
            if (!string.IsNullOrWhiteSpace(path))
            {
                Texture2D artwork = Resources.Load<Texture2D>(path);
                if (artwork != null)
                    return artwork;
            }
        }
        return Resources.Load<Texture2D>("Gacha/Themes/gallery-pack");
    }

    private static void ReleaseHistoryRow(VisualElement item)
    {
        var row = (OpeningHistoryRow)item.userData;
        row.Accessibility?.Dispose();
        row.Accessibility = null;
        row.ViewAccessibility?.Dispose();
        row.ViewAccessibility = null;
        row.Entry = null;
        row.Receipt = null;
        row.Artwork.image = null;
    }

    private static void DestroyHistoryRow(VisualElement item)
    {
        ReleaseHistoryRow(item);
        ((OpeningHistoryRow)item.userData).View.Dispose();
    }

    private bool CanPresentSavedOpening => savedOpeningProduct != null &&
        HasOpeningCards(savedOpening);

    private bool TryShowOpeningRecovery()
    {
        if (!openingJournalUsesPlayerInventory || Inventory.Instance == null)
            return false;

        OpeningPresentationReceipt pending = LocalSaveService.ReadOpeningPresentation();
        OpeningHistoryData record = pending?.GetMatchingOpening(Inventory.Instance.Data);
        if (record == null)
            return false;
        string[] progress = PlayerPrefs.GetString(OpeningPresentationProgressKey, string.Empty).Split(':');
        if (progress.Length == 3 && progress[0] == pending.TransactionId &&
            int.TryParse(progress[1], NumberStyles.None, CultureInfo.InvariantCulture, out int seen))
        {
            if (progress[2] == "complete" && seen == record.CardCount)
                return false;
            savedRevealCount = Mathf.Clamp(seen, 0, record.CardCount);
        }

        savedOpening = pending;
        savedOpeningRecord = record;
        catalog.Products.TryGetValue(record.ProductId, out savedOpeningProduct);
        openingRecoveryArtwork.image = LoadOpeningPackArtwork(savedOpeningProduct);
        openingRecoveryPackArtwork.image = openingRecoveryArtwork.image;
        pageState = GachaPageState.Recovery;
        selectionPage.style.display = DisplayStyle.None;
        openingRecoveryPage.style.display = DisplayStyle.Flex;
        ApplyOpeningHeader();
        ApplyRecoveryText();
        ApplyActionAvailability();
        return true;
    }

    private void OnRecoveryViewportChanged(GeometryChangedEvent change)
    {
        if (change.newRect.height > 0f && !Mathf.Approximately(change.oldRect.height, change.newRect.height))
            openingRecoveryLayout.style.minHeight = change.newRect.height;
    }

    private void ApplyRecoveryText()
    {
        openingRecoveryTitle.text = CardUiText.Get("gacha.recovery.saved");
        openingRecoveryBody.text = CardUiText.Get(CanPresentSavedOpening ?
            "gacha.recovery.body" : "gacha.recovery.missing");
        openingRecoveryProduct.text = savedOpeningProduct != null
            ? DisplayName(savedOpeningProduct, savedOpeningRecord.LanguageId)
            : savedOpeningRecord.ProductId;
        openingRecoveryProgress.text = CardUiText.Format("gacha.recovery.progress",
            savedRevealCount, savedOpeningRecord.CardCount);
        openingRecoveryPackCount.text = CardUiText.Format("gacha.recovery.pack_count", savedOpeningRecord.ProductCount);
        openingRecoverySaved.text = CardUiText.Get("gacha.opening.saved_badge");
        openingRecoveryNote.text = CardUiText.Get("gacha.recovery.no_duplicate");
        recoveryContinueAction.SetLabel(CardUiText.Get("gacha.recovery.continue"));
        recoveryResultsAction.SetLabel(CardUiText.Get("gacha.action.view_results"));
        recoveryHistoryAction.SetLabel(CardUiText.Get("gacha.history.title"));
    }

    private void BeginSavedPresentation(bool showResults)
    {
        if (pageState != GachaPageState.Recovery || !CanPresentSavedOpening || navigationRequested)
            return;

        // Use the committed order and counts directly. The recovery route never invokes the draw service.
        SelectProduct(savedOpeningProduct);
        requestedHomeProductId = null;
        prepareHomeProduct = false;
        frozenContentLanguageId = savedOpeningRecord.LanguageId;
        preparedProductCount = savedOpeningRecord.ProductCount;
        revealEntries.Clear();
        for (int index = 0; index < savedOpening.Packs.Count; index++)
        {
            foreach (OpeningPresentationCard card in savedOpening.Packs[index].Cards)
            {
                revealEntries.Add(new RevealEntry
                {
                    Printing = catalog.Printings[card.PrintingId],
                    Award = new InventoryAward(card.PrintingId, card.PreviousCount, card.PreviousCount + 1),
                    ProductIndex = index
                });
            }
        }
        openingRecoveryPage.style.display = DisplayStyle.None;
        openingPage.style.display = DisplayStyle.Flex;
        BeginRevealStage();
        ApplyOpeningHeader();
        if (showResults)
        {
            RevealAllCards();
            return;
        }
        if (savedRevealCount == 0)
            return;

        revealIndex = savedRevealCount - 1;
        revealCard.RemoveFromClassList("is-face-down");
        revealCard.style.opacity = 1f;
        revealCard.style.scale = new Scale(Vector3.one);
        revealImage.Bind(revealEntries[revealIndex].Printing);
        revealNewBadge.EnableInClassList("is-new", revealEntries[revealIndex].Award.IsNew);
        ApplyRevealText();
        ApplyActionAvailability();
    }

    private void RememberOpeningProgress(bool complete)
    {
        string transaction = currentBatchOutcome?.Inventory.TransactionId ?? savedOpening?.TransactionId;
        if (!openingJournalUsesPlayerInventory || string.IsNullOrEmpty(transaction))
            return;
        string state = transaction + ":" + (revealIndex + 1).ToString(CultureInfo.InvariantCulture)
                       + ":" + (complete ? "complete" : "reveal");
        if (PlayerPrefs.GetString(OpeningPresentationProgressKey, string.Empty) == state)
            return;
        try
        {
            PlayerPrefs.SetString(OpeningPresentationProgressKey, state);
            PlayerPrefs.Save();
        }
        catch (PlayerPrefsException exception)
        {
            Debug.LogWarning("Could not remember opening presentation progress: " + exception.GetType().Name);
        }
    }

    private void OpenOpeningHistory()
    {
        if (!IsReady || navigationRequested || openingService == null ||
            (pageState != GachaPageState.Summary && pageState != GachaPageState.Selection &&
             pageState != GachaPageState.Recovery))
            return;

        List<ProductOpeningHistoryEntry> history;
        try
        {
            history = openingService.GetOpeningHistory(250).ToList();
            openingHistoryReceipts.Clear();
            if (openingJournalUsesPlayerInventory)
            {
                foreach (OpeningPresentationReceipt receipt in LocalSaveService.ReadOpeningPresentationHistory())
                    openingHistoryReceipts.Add(receipt.TransactionId, receipt);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Could not read opening history: " + exception.GetType().Name);
            SetStatus(CardUiText.Get("common.navigation.failed"), true);
            return;
        }
        historyReturnPage = pageState;
        pageState = GachaPageState.History;
        SetStatus(string.Empty, false);
        openingPage.style.display = DisplayStyle.None;
        selectionPage.style.display = DisplayStyle.None;
        summaryStage.style.display = DisplayStyle.None;
        openingRecoveryPage.style.display = DisplayStyle.None;
        ClearOpeningHistoryResult();
        openingHistoryPage.style.display = DisplayStyle.Flex;
        openingHistoryEmpty.text = CardUiText.Get("gacha.history.empty");
        openingHistoryList.itemsSource = history;
        openingHistoryList.style.display = history.Count == 0 ? DisplayStyle.None : DisplayStyle.Flex;
        openingHistoryEmpty.style.display = history.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
        if (history.Count != 0)
            openingHistoryList.ScrollToItem(0);
        ApplyOpeningHeader();
        ApplyActionAvailability();
        root.schedule.Execute(() => MobileAccessibility.RequestFocus("gacha/title"));
    }

    private void OpenHistoryResult(ProductOpeningHistoryEntry entry, OpeningPresentationReceipt receipt)
    {
        if (pageState != GachaPageState.History || historyViewedEntry != null || entry == null ||
            !HasOpeningCards(receipt) || !string.Equals(entry.TransactionId, receipt.TransactionId, StringComparison.Ordinal))
            return;

        CancelHistoryReturnFocus();
        historyViewedEntry = entry;
        historyViewedReceipt = receipt;
        openingHistoryList.style.display = DisplayStyle.None;
        openingHistoryResult.style.display = DisplayStyle.Flex;
        openingHistoryResultList.scrollOffset = Vector2.zero;
        BuildOpeningHistoryResult();
        ApplyOpeningHeader();
        root.schedule.Execute(() => MobileAccessibility.RequestFocus("gacha/history-result-product"));
    }

    private void BuildOpeningHistoryResult()
    {
        ClearResultRows(openingHistoryResultRows, openingHistoryResultList);
        catalog.Products.TryGetValue(historyViewedEntry.ProductId, out ProductDefinition product);
        openingHistoryResultProduct.text = product != null
            ? DisplayName(product, historyViewedEntry.LanguageId)
            : historyViewedEntry.ProductId;
        openingHistoryResultMeta.text = OpeningRecordDetails(historyViewedEntry);
        int index = 0;
        foreach (OpeningPresentationPack pack in historyViewedReceipt.Packs)
        {
            foreach (OpeningPresentationCard card in pack.Cards)
            {
                string id = "history-result-card/" + index.ToString(CultureInfo.InvariantCulture);
                SummaryRow row = CreateResultRow(catalog.Printings[card.PrintingId], null, card.PreviousCount == 0, id);
                openingHistoryResultRows.Add(row);
                openingHistoryResultList.Add(row.Root);
                index++;
            }
        }
        ScheduleOpeningHistoryThumbnails();
    }

    private void OnOpeningHistoryResultScrollChanged(float _) => ScheduleOpeningHistoryThumbnails();

    private void OnOpeningHistoryResultViewportChanged(GeometryChangedEvent _) => ScheduleOpeningHistoryThumbnails();

    private void ScheduleOpeningHistoryThumbnails()
    {
        if (destroyed || historyViewedEntry == null || openingHistoryThumbnailRefresh != null)
            return;
        openingHistoryThumbnailRefresh = openingHistoryResultList.schedule.Execute(() =>
        {
            openingHistoryThumbnailRefresh = null;
            UpdateResultThumbnails(openingHistoryResultRows, openingHistoryResultList.contentViewport.worldBound);
        });
    }

    private void ClearOpeningHistoryResult()
    {
        CancelHistoryReturnFocus();
        openingHistoryThumbnailRefresh?.Pause();
        openingHistoryThumbnailRefresh = null;
        historyViewedEntry = null;
        historyViewedReceipt = null;
        ClearResultRows(openingHistoryResultRows, openingHistoryResultList);
        if (openingHistoryResult != null)
            openingHistoryResult.style.display = DisplayStyle.None;
    }

    private void CloseOpeningHistoryResult()
    {
        ProductOpeningHistoryEntry entry = historyViewedEntry;
        int index = openingHistoryList.itemsSource.IndexOf(entry);
        string target = "gacha/" + HistoryCardsId(entry);
        ClearOpeningHistoryResult();
        openingHistoryList.style.display = DisplayStyle.Flex;
        ApplyOpeningHeader();
        if (index < 0)
            return;

        bool scrollPending = true;
        // Restoring display does not synchronously rebind or lay out a virtualized row.
        historyReturnFocus = openingHistoryList.schedule.Execute(() =>
        {
            if (destroyed || pageState != GachaPageState.History || historyViewedEntry != null ||
                openingHistoryList.itemsSource == null || index >= openingHistoryList.itemsSource.Count ||
                !ReferenceEquals(openingHistoryList.itemsSource[index], entry))
            {
                CancelHistoryReturnFocus();
                return;
            }

            if (scrollPending && openingHistoryList.layout.height > 0f)
            {
                openingHistoryList.ScrollToItem(index);
                scrollPending = false;
            }
            VisualElement item = openingHistoryList.GetRootElementForIndex(index);
            if (item?.userData is not OpeningHistoryRow row || !ReferenceEquals(row.Entry, entry) ||
                !row.View.IsAvailable || !openingHistoryList.worldBound.Contains(row.View.Root.worldBound.center))
                return;
            if (MobileAccessibility.RequestFocus(target))
                CancelHistoryReturnFocus();
        }).Every(16).ForDuration(500);
    }

    private void CancelHistoryReturnFocus()
    {
        historyReturnFocus?.Pause();
        historyReturnFocus = null;
    }

    private void OnHistoryPointerDown(PointerDownEvent _) => CancelHistoryReturnFocus();

    private void ReturnFromOpeningHistory()
    {
        ClearOpeningHistoryResult();
        openingHistoryPage.style.display = DisplayStyle.None;
        openingHistoryList.itemsSource = null;
        openingHistoryReceipts.Clear();
        pageState = historyReturnPage;
        bool fromResults = pageState == GachaPageState.Summary;
        bool fromRecovery = pageState == GachaPageState.Recovery;
        selectionPage.style.display = fromResults || fromRecovery ? DisplayStyle.None : DisplayStyle.Flex;
        openingRecoveryPage.style.display = fromRecovery ? DisplayStyle.Flex : DisplayStyle.None;
        openingPage.style.display = fromResults ? DisplayStyle.Flex : DisplayStyle.None;
        if (fromResults)
        {
            ApplySummaryText();
            summaryStage.style.display = DisplayStyle.Flex;
            ScheduleSummaryThumbnails();
        }
        ApplyOpeningHeader();
        ApplyActionAvailability();
        string target = fromResults ? "gacha/summary-opening-history" :
            fromRecovery ? "gacha/recovery-history" : "gacha/product-opening-history";
        root.schedule.Execute(() => MobileAccessibility.RequestFocus(target));
    }

    private void ConfigureAccessibility()
    {
        accessibility = new MobileAccessibilityPageBindings(root, "gacha");
        accessibility.Text("title", title, true);
        accessibility.Text("subtitle", subtitle);
        accessibility.Text("status", status);
        accessibility.Action("back", menuAction);
        accessibility.Text("error-title", Required<Label>("gacha-error-title"), true);
        accessibility.Text("error-body", Required<Label>("gacha-error-body"));
        accessibility.Action("retry", errorRetryAction);
        accessibility.Action("error-content", errorManageAction);
        accessibility.Action("error-home", errorHomeAction);
        accessibility.Action("manage-content", manageContentAction);
        accessibility.ListPosition("products-position", productList, () => title.text);
        accessibility.Text("selected-name", selectedName, true);
        accessibility.Text("selected-metadata", selectedMetadata);
        accessibility.ScrollPosition("detail-position", selectedProductScroll, () => selectedName.text);
        accessibility.Text("examples", detailExamplesTitle, true);
        accessibility.Action("detail-pokedex", detailPokedexAction);
        accessibility.Text("detail-rule", detailRuleTitle, true);
        accessibility.Text("rule", ruleBadge);
        accessibility.Text("rule-notice", ruleNotice);
        accessibility.Text("rule-evidence", ruleEvidenceSummary);
        accessibility.Text("odds", oddsHeading, true);
        accessibility.Action("prepare", prepareAction);
        accessibility.Action("prepare-ten", prepareTenAction);
        accessibility.Action("product-opening-history", productOpeningHistoryAction);
        accessibility.Action("back-to-products", backToProductsAction);
        accessibility.Text("pack-title", packTitle, true);
        accessibility.Text("pack-hint", packHint);
        accessibility.Action("tear", tearAction);
        accessibility.Text("reveal-progress", revealProgress);
        accessibility.Text("reveal-name", revealName, true);
        accessibility.Text("reveal-metadata", revealMetadata);
        accessibility.Text("reveal-new", revealNewBadge);
        accessibility.Action("reveal", revealAction);
        accessibility.Action("reveal-all", revealAllAction);
        accessibility.Text("reveal-overview-metadata", revealOverviewMetadata);
        accessibility.Text("reveal-overview-product", revealOverviewProduct);
        accessibility.Text("reveal-overview-saved", revealOverviewSaved);
        accessibility.ScrollPosition("reveal-overview-position", revealOverviewScroll, () => title.text);
        accessibility.Action("reveal-overview-results", revealOverviewResultsAction);
        accessibility.Text("summary-title", summaryTitle, true);
        accessibility.Text("summary-metadata", summaryMetadata);
        accessibility.ScrollPosition("summary-position", summaryList, () => summaryTitle.text);
        accessibility.Action("summary-collection", summaryCollectionAction);
        accessibility.Action("open-again", openAgainAction);
        accessibility.Action("summary-opening-history", summaryOpeningHistoryAction);
        accessibility.Text("history-empty", openingHistoryEmpty);
        accessibility.ListPosition("history-position", openingHistoryList, () => title.text);
        accessibility.Text("history-result-product", openingHistoryResultProduct, true);
        accessibility.Text("history-result-metadata", openingHistoryResultMeta);
        accessibility.ScrollPosition("history-result-position", openingHistoryResultList, () => openingHistoryResultProduct.text);
        accessibility.Text("recovery-title", openingRecoveryTitle, true);
        accessibility.Text("recovery-body", openingRecoveryBody);
        accessibility.Text("recovery-product", openingRecoveryProduct);
        accessibility.Text("recovery-progress", openingRecoveryProgress);
        accessibility.Text("recovery-pack-count", openingRecoveryPackCount);
        accessibility.Text("recovery-saved", openingRecoverySaved);
        accessibility.Text("recovery-note", openingRecoveryNote);
        accessibility.Action("recovery-continue", recoveryContinueAction);
        accessibility.Action("recovery-results", recoveryResultsAction);
        accessibility.Action("recovery-history", recoveryHistoryAction);
        accessibility.Navigation(primaryNavigation);
        accessibility.Confirmation("confirmation", confirmationPresenter);
    }

    private void ConfigureActions()
    {
        manageContentAction = new MobileActionControl(
            Required<VisualElement>("gacha-manage-content-button"),
            OpenContentManagement);
        errorRetryAction = new MobileActionControl(
            Required<VisualElement>("gacha-error-retry"),
            () => RetryInitialization());
        errorManageAction = new MobileActionControl(
            Required<VisualElement>("gacha-error-manage"),
            OpenContentManagement);
        errorHomeAction = new MobileActionControl(
            Required<VisualElement>("gacha-error-home"),
            MenuBtnClick);
        prepareAction = new MobileActionControl(
            Required<VisualElement>("prepare-pack-button"),
            () => RequestOpenConfirmation(1));
        prepareTenAction = new MobileActionControl(
            Required<VisualElement>("prepare-ten-button"),
            () => RequestOpenConfirmation(10));
        detailPokedexAction = new MobileActionControl(
            Required<VisualElement>("gacha-detail-pokedex"),
            () => NavigatePrimary(MobileDestination.Pokedex));
        tearAction = new MobileActionControl(
            Required<VisualElement>("tear-pack-button"),
            TearFromAccessibleAction);
        revealAction = new MobileActionControl(
            Required<VisualElement>("reveal-next-button"),
            () => RevealNextCard());
        revealAllAction = new MobileActionControl(
            Required<VisualElement>("reveal-all-button"),
            ShowRevealOverview);
        revealOverviewResultsAction = new MobileActionControl(
            Required<VisualElement>("reveal-overview-results"),
            () =>
            {
                if (pageState == GachaPageState.RevealOverview)
                    FinishReveal();
            });
        backToProductsAction = new MobileActionControl(
            Required<VisualElement>("back-to-products-button"),
            () =>
        {
            UIFeedbackService.Play(FeedbackCue.Back);
            ShowSelectionPage();
        });
        openAgainAction = new MobileActionControl(
            Required<VisualElement>("open-again-button"),
            RequestRepeatOpening);
        summaryCollectionAction = new MobileActionControl(
            Required<VisualElement>("summary-collection-button"),
            () => NavigatePrimary(MobileDestination.Collection));
        productOpeningHistoryAction = new MobileActionControl(
            Required<VisualElement>("product-opening-history-button"), OpenOpeningHistory);
        summaryOpeningHistoryAction = new MobileActionControl(
            Required<VisualElement>("summary-opening-history-button"), OpenOpeningHistory);
        recoveryContinueAction = new MobileActionControl(
            Required<VisualElement>("gacha-recovery-continue"), () => BeginSavedPresentation(false));
        recoveryResultsAction = new MobileActionControl(
            Required<VisualElement>("gacha-recovery-results"), () => BeginSavedPresentation(true));
        recoveryHistoryAction = new MobileActionControl(
            Required<VisualElement>("gacha-recovery-history"), OpenOpeningHistory);
    }

    private void TearFromAccessibleAction()
    {
        packCarousel?.SelectedPack.AcceptFromAccessibleAction();
    }

    private void RebuildProducts()
    {
        string languageId = ApplicationServices.Languages.ContentLanguage.ResolvedLanguageId;
        IProductRuleProvider simulatedRules = new UniformSimulationRuleProvider(cardsPerPack, languageId);
        IProductRuleProvider productRules = ApplicationServices.ProductRules == null
            ? simulatedRules
            : new FallbackProductRuleProvider(ApplicationServices.ProductRules, simulatedRules);
        IInventoryProgressStore inventoryStore = InventoryStoreOverride;
        openingJournalUsesPlayerInventory = inventoryStore == null;
        openingService = new ProductOpeningService(
            catalog,
            productRules,
            inventoryStore ?? new PlayerInventoryProgressStore(),
            contentLanguageId: languageId);

        products.Clear();
        products.AddRange(catalog.Products.Values
            .Where(product => product.EligiblePrintingIds.Any(printingId =>
                string.Equals(
                    catalog.Printings[printingId].Identity.LanguageId,
                    languageId,
                    StringComparison.OrdinalIgnoreCase)))
            .OrderBy(
                product => catalog.Sets[product.SetId],
                new SetDefinitionComparer(SetSortMode.Generation, languageId))
            .ThenBy(product => product.Id, StringComparer.Ordinal));
        productList.itemsSource = products;
        productList.Rebuild();

        string exactProductId = requestedHomeProductId ?? (homePackDetail ? homeProductId : null);
        ProductDefinition next = exactProductId != null
            ? products.FirstOrDefault(product => product.Id == exactProductId)
            : products.FirstOrDefault(product => product.Id == productId) ?? products.FirstOrDefault();
        if (next == null)
        {
            selectedProduct = null;
            selectedProfile = null;
            selectedOdds = null;
            selectedImage?.Unbind();
            bool unavailableDetail = homePackDetail;
            SetHomePackDetail(false);
            selectedProductDetail.AddToClassList("is-hidden");
            homeProductUnavailable = unavailableDetail;
            productList.SetSelectionWithoutNotify(Array.Empty<int>());
            prepareAction.SetEnabled(false);
            prepareTenAction.SetEnabled(false);
            SetStatus(CardUiText.Get(unavailableDetail
                ? "home.request.product_unavailable" : "gacha.status.no_products"), true);
            manageContentAction.Root.style.display = DisplayStyle.Flex;
            RefreshOpeningJournal();
            ApplyActionAvailability();
            return;
        }

        manageContentAction.Root.style.display = DisplayStyle.None;
        SelectProduct(next);
        int index = products.IndexOf(next);
        productList.SetSelectionWithoutNotify(new[] { index });
        RefreshOpeningJournal();
        ApplyActionAvailability();
    }

    private VisualElement MakeProductRow()
    {
        var row = new VisualElement();
        row.AddToClassList("gacha-product-row");
        AsyncCardImageView image = Track(new AsyncCardImageView(textureCache));
        image.Element.AddToClassList("gacha-product-row__cover");
        var copy = new VisualElement();
        copy.AddToClassList("gacha-product-row__copy");
        var name = new Label();
        name.AddToClassList("gacha-product-row__name");
        var metadata = new Label();
        metadata.AddToClassList("gacha-product-row__metadata");
        copy.Add(name);
        copy.Add(metadata);
        row.Add(image.Element);
        row.Add(copy);
        var binding = new ProductRow { Image = image, Name = name, Metadata = metadata };
        binding.Accessibility = MobileAccessibility.RegisterItem(row, "products", () => binding.Product?.Id,
            () => name.text, () => metadata.text, () => CanSelectProduct(binding.Product),
            () => binding.Product == selectedProduct, () =>
            {
                int index = products.IndexOf(binding.Product);
                if (index < 0) return false;
                productList.SetSelection(index);
                return true;
            });
        row.userData = binding;
        MobileTypography.Bind(row, MobileTypographyProfiles.Gacha);
        return row;
    }

    private void BindProductRow(VisualElement element, int index)
    {
        if (index < 0 || index >= products.Count)
            return;
        ProductDefinition product = products[index];
        SetDefinition set = catalog.Sets[product.SetId];
        var row = (ProductRow)element.userData;
        row.Product = product;
        row.Name.text = DisplayName(product);
        row.Metadata.text = ProductMetadata(product, set);
        PrintingDefinition cover = CoverFor(product);
        if (cover != null)
            row.Image.Bind(cover);
        else
            row.Image.Unbind();
        element.tooltip = row.Name.text;
    }

    private static void UnbindProductRow(VisualElement element, int index)
    {
        if (element.userData is ProductRow row)
        {
            row.Product = null;
            row.Image.Unbind();
        }
    }

    private void DestroyProductRow(VisualElement element)
    {
        MobileTypography.Unbind(element, MobileTypographyProfiles.Gacha);
        if (!(element.userData is ProductRow row))
            return;
        row.Accessibility?.Dispose();
        row.Image.Dispose();
        imageViews.Remove(row.Image);
    }

    private void OnProductSelectionChanged(IEnumerable<object> selection)
    {
        ProductDefinition product = selection.OfType<ProductDefinition>().FirstOrDefault();
        if (product == null || product == selectedProduct)
            return;
        UIFeedbackService.Play(FeedbackCue.Confirm);
        SelectProduct(product);
    }

    private bool CanSelectProduct(ProductDefinition product) =>
        product != null && !destroyed && !navigationRequested && pageState == GachaPageState.Selection;

    private void SelectProduct(ProductDefinition product)
    {
        homeProductUnavailable = false;
        selectedProductDetail.RemoveFromClassList("is-hidden");
        selectedProduct = product;
        productId = product.Id;
        ApplyTheme(ProductOpeningThemeService.Resolve(product));
        selectedProfile = openingService.GetProfile(product.Id);
        selectedOdds = ProductOddsAnalyzer.Analyze(catalog, selectedProfile.Rules);
        SetDefinition set = catalog.Sets[product.SetId];
        selectedName.text = DisplayName(product);
        selectedMetadata.text = ProductMetadata(product, set);
        bool isVerified = selectedProfile.Trust == ProductRuleTrust.HistoricallyVerified;
        bool isSourcedSimulation = selectedProfile.Trust == ProductRuleTrust.SourceInformedSimulation;
        string badgeKey = isVerified
            ? "gacha.rule.verified"
            : isSourcedSimulation
                ? "gacha.rule.sourced_simulation"
                : "gacha.rule.simulation";
        ruleBadge.text = CardUiText.Get(badgeKey);
        ruleBadge.EnableInClassList("is-verified", isVerified);
        ruleBadge.EnableInClassList("is-sourced", isSourcedSimulation);
        ruleNotice.text = selectedProfile.Trust == ProductRuleTrust.Simulated
            ? CardUiText.Get("gacha.rule.simulation_notice")
            : selectedProfile.GetDescription(ApplicationServices.Languages.UiLanguageId);
        BuildRuleEvidence();
        prepareAction.SetEnabled(true);
        prepareTenAction.SetEnabled(true);
        PrintingDefinition cover = CoverFor(product);
        if (cover != null)
            selectedImage.Bind(cover);
        else
            selectedImage.Unbind();
        if (homePackDetail)
            BuildDetailPreviews();
        BuildOddsList();
        SetStatus(string.Empty, false);
    }

    private void SetHomePackDetail(bool visible)
    {
        if (homePackDetail == visible)
            return;
        homePackDetail = visible;
        selectionPage.EnableInClassList("is-pack-detail", visible);
        productList.EnableInClassList("is-hidden", visible);
        typography.UnregisterSubtree(selectedName);
        selectedName.EnableInClassList("gacha-detail-product-name", visible);
        typography.RegisterSubtree(selectedName);
        detailRuleTitle.EnableInClassList("is-hidden", !visible);
        detailFooter.EnableInClassList("is-hidden", !visible);
        batchActions.RemoveFromHierarchy();
        (visible ? detailFooter : scrollingActions).Add(batchActions);
        if (visible)
            BuildDetailPreviews();
        else
        {
            selectedArtSlot.style.backgroundImage = StyleKeyword.None;
            ClearDetailPreviews();
        }
        ApplyOpeningHeader();
        ApplyActionAvailability();
    }

    private void BuildDetailPreviews()
    {
        ClearDetailPreviews();
        selectedArtSlot.style.backgroundImage = selectedThemeArtwork == null
            ? new StyleBackground(StyleKeyword.None) : new StyleBackground(selectedThemeArtwork);
        string languageId = ApplicationServices.Languages.ContentLanguage.ResolvedLanguageId;
        ProductDrawRules rules = selectedProfile.Rules;
        IEnumerable<PrintingDefinition> examples = rules.Slots
            .SelectMany(slot => rules.Pools[slot.PoolId].Entries)
            .Select(entry => entry.PrintingId)
            .Distinct(StringComparer.Ordinal)
            .Select(printingId => catalog.Printings[printingId])
            .Where(printing => string.Equals(printing.Identity.LanguageId, languageId, StringComparison.OrdinalIgnoreCase))
            .OrderBy(printing => string.IsNullOrWhiteSpace(printing.ImageRelativePath))
            .Take(4);
        foreach (PrintingDefinition printing in examples)
        {
            var tile = new VisualElement { userData = printing.Id };
            tile.AddToClassList("gacha-detail-example");
            if (!string.IsNullOrWhiteSpace(printing.ImageRelativePath))
            {
                var image = new AsyncCardImageView(textureCache, true);
                image.Element.AddToClassList("gacha-detail-example__art");
                image.Bind(printing);
                detailPreviewImages.Add(image);
                tile.Add(image.Element);
            }
            var name = new Label(DisplayName(printing, printing.Identity.LanguageId));
            name.AddToClassList("gacha-detail-example__name");
            tile.Add(name);
            detailExamplesList.Add(tile);
            MobileTypography.Bind(tile, MobileTypographyProfiles.Gacha);
            detailPreviewSemantics.Add(MobileAccessibility.RegisterText(tile,
                $"detail-card/{printing.Id}", () => name.text));
        }
        detailExamples.EnableInClassList("is-hidden", detailExamplesList.childCount == 0);
    }

    private void ClearDetailPreviews()
    {
        ClearSemantics(detailPreviewSemantics);
        foreach (AsyncCardImageView image in detailPreviewImages)
            image.Dispose();
        detailPreviewImages.Clear();
        if (detailExamplesList == null)
            return;
        foreach (VisualElement tile in detailExamplesList.Children())
            MobileTypography.Unbind(tile, MobileTypographyProfiles.Gacha);
        detailExamplesList.Clear();
        detailExamples.AddToClassList("is-hidden");
    }

    private static void ClearSemantics(List<IDisposable> registrations)
    {
        foreach (IDisposable registration in registrations)
            registration.Dispose();
        registrations.Clear();
    }

    private void ApplyTheme(ProductOpeningTheme theme)
    {
        selectedTheme = theme ?? ProductOpeningThemeService.DefaultTheme;
        if (root == null)
            return;
        if (!string.IsNullOrWhiteSpace(appliedThemeClass))
            root.RemoveFromClassList(appliedThemeClass);
        appliedThemeClass = selectedTheme.StyleClass;
        root.AddToClassList(appliedThemeClass);
        string frontPath = selectedTheme.PackArtworkResourcePath;
        selectedThemeArtwork = string.IsNullOrWhiteSpace(frontPath) ? null : Resources.Load<Texture2D>(frontPath);
        if (selectedThemeArtwork == null)
            selectedThemeArtwork = Resources.Load<Texture2D>("Gacha/Themes/gallery-pack");
        string backPath = selectedTheme.PackPresentation.BackArtworkResourcePath;
        selectedThemeBackArtwork = string.IsNullOrWhiteSpace(backPath) || string.Equals(backPath, frontPath, StringComparison.Ordinal)
            ? selectedThemeArtwork
            : Resources.Load<Texture2D>(backPath);
        if (selectedThemeBackArtwork == null)
            selectedThemeBackArtwork = selectedThemeArtwork;
        packCarousel?.SetPresentation(selectedTheme.PackPresentation);
        packCarousel?.SetTextures(selectedThemeArtwork, selectedThemeBackArtwork);
    }

    private void RefreshOddsHeading()
    {
        bool conditional = selectedOdds != null &&
            (selectedOdds.UsesBasePoolWeights || selectedOdds.HasConditionalGuarantees);
        oddsHeading.text = CardUiText.Get(conditional ? "gacha.odds.base_heading" : "gacha.odds.heading");
    }

    private void BuildOddsList()
    {
        RefreshOddsHeading();
        ClearSemantics(oddsSemantics);
        foreach (VisualElement row in oddsList.Children())
            MobileTypography.Unbind(row, MobileTypographyProfiles.Gacha);
        oddsList.Clear();
        if (selectedOdds == null)
            return;
        foreach (RarityOdds odds in selectedOdds.Rarities)
        {
            var row = new VisualElement();
            row.AddToClassList("gacha-odds-row");
            string name = catalog.Rarities.TryGetValue(odds.RarityId, out RarityDefinition rarity)
                ? DisplayName(rarity)
                : odds.RarityId;
            var nameLabel = new Label(name);
            nameLabel.AddToClassList("gacha-odds-row__name");
            var valueLabel = new Label(odds.AverageSlotProbability.ToString("P1"));
            valueLabel.AddToClassList("gacha-odds-row__value");
            row.Add(nameLabel);
            row.Add(valueLabel);
            oddsList.Add(row);
            MobileTypography.Bind(row, MobileTypographyProfiles.Gacha);
            oddsSemantics.Add(MobileAccessibility.RegisterText(row, $"odds/{odds.RarityId}",
                () => $"{nameLabel.text} · {valueLabel.text}"));
        }
    }

    private void RefreshOpeningJournal()
    {
        if (openingService == null || openingStatistics == null || openingHistory == null ||
            (openingJournalUsesPlayerInventory && Inventory.Instance == null))
            return;

        ProductOpeningStatistics statistics = openingService.GetOpeningStatistics();
        openingStatistics.text = statistics.TotalProductsOpened == 0
            ? CardUiText.Get("gacha.statistics.empty")
            : CardUiText.Format(
                "gacha.statistics.summary",
                statistics.TotalProductsOpened,
                statistics.TotalCardsDrawn,
                FormatCounts(statistics.ProductsByLanguage, CardUiText.LanguageName),
                FormatCounts(statistics.ProductsBySet, id =>
                    catalog.Sets.TryGetValue(id, out SetDefinition set) ? DisplayName(set) : id),
                FormatCounts(statistics.CardsByRarity, id =>
                    catalog.Rarities.TryGetValue(id, out RarityDefinition rarity) ? DisplayName(rarity) : id));

        openingHistory.Clear();
        IReadOnlyList<ProductOpeningHistoryEntry> history = openingService.GetOpeningHistory(8);
        if (history.Count == 0)
        {
            var empty = new Label(CardUiText.Get("gacha.history.empty"));
            empty.AddToClassList("gacha-history-row");
            openingHistory.Add(empty);
            MobileTypography.Bind(empty, MobileTypographyProfiles.Gacha);
            return;
        }

        foreach (ProductOpeningHistoryEntry entry in history)
        {
            string productName = catalog.Products.TryGetValue(entry.ProductId, out ProductDefinition product)
                ? DisplayName(product, entry.LanguageId)
                : entry.ProductId;
            var row = new Label(CardUiText.Format(
                "gacha.history.row",
                entry.OpenedAtUtc.ToLocalTime().ToString("MM-dd HH:mm", CultureInfo.CurrentCulture),
                productName,
                entry.ProductCount,
                entry.CardCount,
                entry.NewPrintingCount,
                CardUiText.LanguageName(entry.LanguageId)));
            row.AddToClassList("gacha-history-row");
            openingHistory.Add(row);
            MobileTypography.Bind(row, MobileTypographyProfiles.Gacha);
        }
    }

    private static string FormatCounts(
        IReadOnlyDictionary<string, int> counts,
        Func<string, string> getName)
    {
        if (counts == null || counts.Count == 0)
            return "—";
        return string.Join(", ", counts
            .OrderByDescending(pair => pair.Value)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Take(4)
            .Select(pair => $"{getName(pair.Key)} ×{pair.Value}"));
    }

    private void BuildRevealEntries()
    {
        revealEntries.Clear();
        if (currentBatchOutcome.Inventory.Products.Count != currentBatchOutcome.Draws.Count)
            throw new InvalidOperationException("Inventory product commits do not match the batch draws.");
        for (int productIndex = 0; productIndex < currentBatchOutcome.Draws.Count; productIndex++)
        {
            ProductDrawResult draw = currentBatchOutcome.Draws[productIndex];
            ProductInventoryCommit commit = currentBatchOutcome.Inventory.Products[productIndex];
            if (commit.Awards.Count != draw.Printings.Count)
                throw new InvalidOperationException("Inventory awards do not match the drawn cards.");
            for (int index = 0; index < draw.Printings.Count; index++)
            {
                DrawnPrinting drawn = draw.Printings[index];
                InventoryAward award = commit.Awards[index];
                if (!string.Equals(drawn.PrintingId, award.PrintingId, StringComparison.Ordinal))
                    throw new InvalidOperationException("Inventory award order does not match the draw result.");
                revealEntries.Add(new RevealEntry
                {
                    Printing = catalog.Printings[drawn.PrintingId],
                    Award = award,
                    ProductIndex = productIndex
                });
            }
        }
    }

    private void BeginRevealStage()
    {
        packParticles.Stop();
        revealParticles.Stop();
        packAnimating = false;
        pageState = GachaPageState.Revealing;
        packStage.style.display = DisplayStyle.None;
        revealStage.style.display = DisplayStyle.Flex;
        summaryStage.style.display = DisplayStyle.None;
        revealIndex = -1;
        revealImage.Unbind();
        revealCard.AddToClassList("is-face-down");
        revealAura.RemoveFromClassList("is-highlighted");
        revealAura.style.opacity = 0f;
        revealAura.style.scale = new Scale(Vector3.one);
        currentRevealHighlighted = false;
        revealName.text = CardUiText.Get("gacha.reveal.ready");
        revealMetadata.text = CardUiText.Get("gacha.reveal.one_at_time");
        revealNewBadge.text = string.Empty;
        revealProgress.text = CardUiText.Format("gacha.reveal.pending_progress", revealEntries.Count);
        revealAction.SetLabel(CardUiText.Get("gacha.action.reveal_first"));
        revealAction.SetEnabled(true);
        revealAllAction.SetLabel(CardUiText.Get("gacha.action.reveal_all"));
        revealAllAction.SetEnabled(true);
        ApplyActionAvailability();
    }

    private void ShowSummary()
    {
        bool fromOverview = pageState == GachaPageState.RevealOverview;
        if (fromOverview)
            CloseRevealOverview();
        packParticles.Stop();
        revealParticles.Stop();
        revealAnimation?.Pause();
        revealAnimation = null;
        revealAnimating = false;
        pageState = GachaPageState.Summary;
        revealStage.style.display = DisplayStyle.None;
        revealImage.Unbind();
        ApplySummaryText();
        BuildSummaryList();
        BuildSummaryArtwork();
        summaryStage.style.display = DisplayStyle.Flex;
        ScheduleSummaryThumbnails();
        ApplyOpeningHeader();
        ApplyActionAvailability();
        RememberOpeningProgress(true);
        if (fromOverview)
            FocusOpeningStage(GachaPageState.Summary, "gacha/summary-title");
        if (ActiveNewPrintingCount > 0)
            UIFeedbackService.Play(FeedbackCue.CollectionNew, true);
        else
            UIFeedbackService.Play(FeedbackCue.Confirm);
    }

    private void ShowRevealOverview()
    {
        if (pageState != GachaPageState.Revealing || !CanFinishReveal || revealAnimating)
            return;
        if (preparedProductCount != 1)
        {
            FinishReveal();
            return;
        }

        pageState = GachaPageState.RevealOverview;
        revealStage.style.display = DisplayStyle.None;
        revealOverview.style.display = DisplayStyle.Flex;
        revealOverviewScroll.scrollOffset = Vector2.zero;
        for (int index = 0; index < revealEntries.Count; index++)
        {
            RevealEntry entry = revealEntries[index];
            var card = new VisualElement();
            card.AddToClassList("gacha-reveal-overview__card");
            var image = new VisualElement { pickingMode = PickingMode.Ignore };
            image.AddToClassList("gacha-reveal-overview__image");
            card.Add(image);
            var name = new Label(DisplayName(entry.Printing, entry.Printing.Identity.LanguageId));
            name.AddToClassList("gacha-summary-row__name");
            card.Add(name);
            Label badge = null;
            if (entry.Award.IsNew)
            {
                badge = new Label { pickingMode = PickingMode.Ignore };
                badge.AddToClassList("gacha-summary-row__badge");
                badge.AddToClassList("is-new");
                card.Add(badge);
            }
            string id = "reveal-overview-card/" + index.ToString(CultureInfo.InvariantCulture);
            MobileTypography.Bind(card, MobileTypographyProfiles.Gacha);
            IDisposable reading = MobileAccessibility.RegisterText(card, id,
                () => badge == null ? name.text : $"{name.text}. {badge.text}", before: revealOverviewProduct);
            revealOverviewRows.Add(new SummaryRow { Root = card, Thumbnail = image, Printing = entry.Printing, Accessibility = reading });
            revealOverviewGrid.Add(card);
        }
        ApplyOpeningHeader();
        ApplyRevealOverviewText();
        ApplyActionAvailability();
        ScheduleRevealOverviewLayout();
        ScheduleRevealOverviewThumbnails();
        FocusOpeningStage(GachaPageState.RevealOverview, "gacha/title");
    }

    private void ApplyRevealOverviewText()
    {
        revealOverviewMetadata.text = CardUiText.Format("gacha.summary.metadata", revealEntries.Count,
            ActiveNewPrintingCount, ActiveProductOrdinal);
        revealOverviewProduct.text = DisplayName(selectedProduct, frozenContentLanguageId);
        revealOverviewSaved.text = CardUiText.Get("gacha.recovery.saved");
        revealOverviewResultsAction.SetLabel(CardUiText.Get("gacha.action.view_results"));
        foreach (SummaryRow row in revealOverviewRows)
        {
            Label badge = row.Root.Q<Label>(className: "gacha-summary-row__badge");
            if (badge != null)
                badge.text = CardUiText.Get("common.badge.new");
        }
    }

    private void FocusOpeningStage(GachaPageState expected, string target)
    {
        root.schedule.Execute(() =>
        {
            if (!destroyed && pageState == expected)
                MobileAccessibility.RequestFocus(target);
        });
    }

    private void CloseRevealOverview()
    {
        revealOverviewThumbnailRefresh?.Pause();
        revealOverviewThumbnailRefresh = null;
        revealOverviewLayoutRefresh?.Pause();
        revealOverviewLayoutRefresh = null;
        if (revealOverview != null)
            revealOverview.style.display = DisplayStyle.None;
        ClearResultRows(revealOverviewRows, revealOverviewGrid);
    }

    private void OnRevealOverviewScrollChanged(float _) => ScheduleRevealOverviewThumbnails();
    private void OnRevealOverviewFontScaleChanged(float _) => ScheduleRevealOverviewLayout();

    private void OnRevealOverviewViewportChanged(GeometryChangedEvent _)
    {
        ScheduleRevealOverviewLayout();
        ScheduleRevealOverviewThumbnails();
    }

    private void ScheduleRevealOverviewLayout()
    {
        if (destroyed || pageState != GachaPageState.RevealOverview || revealOverviewLayoutRefresh != null)
            return;
        revealOverviewLayoutRefresh = revealOverviewGrid.schedule.Execute(() =>
        {
            revealOverviewLayoutRefresh = null;
            float available = revealOverviewScroll.contentViewport.contentRect.width;
            if (available <= 0f || float.IsNaN(available))
                return;
            float cardWidth = Mathf.Clamp(available * 0.31f, 138f, 238f);
            foreach (SummaryRow row in revealOverviewRows)
            {
                Label name = row.Root.Q<Label>(className: "gacha-summary-row__name");
                IResolvedStyle card = row.Root.resolvedStyle;
                IResolvedStyle title = name.resolvedStyle;
                float inset = card.paddingLeft + card.paddingRight + card.borderLeftWidth + card.borderRightWidth +
                              title.marginLeft + title.marginRight + title.paddingLeft + title.paddingRight +
                              title.borderLeftWidth + title.borderRightWidth;
                foreach (string word in name.text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries))
                {
                    // CJK names can already wrap between ideographs. Preserve indivisible Latin words.
                    if (word.Any(character => character > '\u024f') || !word.Any(char.IsLetterOrDigit))
                        continue;
                    float width = name.MeasureTextSize(word, 0f, VisualElement.MeasureMode.Undefined,
                        0f, VisualElement.MeasureMode.Undefined).x;
                    if (!float.IsNaN(width) && !float.IsInfinity(width))
                        cardWidth = Mathf.Max(cardWidth, Mathf.Ceil(width + inset) + 2f);
                }
            }

            // The card keeps one percent margin on each side.
            cardWidth = Mathf.Min(cardWidth, Mathf.Floor(available * 0.98f));
            foreach (SummaryRow row in revealOverviewRows)
                row.Root.style.width = cardWidth;
        });
    }

    private void ScheduleRevealOverviewThumbnails()
    {
        if (destroyed || pageState != GachaPageState.RevealOverview || revealOverviewThumbnailRefresh != null)
            return;
        revealOverviewThumbnailRefresh = revealOverviewGrid.schedule.Execute(() =>
        {
            revealOverviewThumbnailRefresh = null;
            UpdateResultThumbnails(revealOverviewRows, revealOverviewScroll.contentViewport.worldBound);
        });
    }

    private void BuildSummaryList()
    {
        ClearSummaryRows();
        for (int index = 0; index < revealEntries.Count; index++)
        {
            RevealEntry entry = revealEntries[index];
            string rowId = "summary-card/" + index.ToString(CultureInfo.InvariantCulture);
            SummaryRow row = CreateResultRow(entry.Printing, entry.Award.CurrentCount, entry.Award.IsNew, rowId,
                summaryCollectionAction.Root);
            summaryRows.Add(row);
            summaryList.Add(row.Root);
        }
    }

    private SummaryRow CreateResultRow(PrintingDefinition printing, int? awardedCount, bool isNew, string rowId,
        VisualElement before = null)
    {
        var row = new VisualElement();
        row.AddToClassList("gacha-summary-row");
        var thumbnail = new VisualElement { pickingMode = PickingMode.Ignore };
        thumbnail.AddToClassList("gacha-summary-row__thumbnail");
        var copy = new VisualElement();
        copy.AddToClassList("gacha-summary-row__copy");
        var name = new Label(DisplayName(printing, printing.Identity.LanguageId));
        name.AddToClassList("gacha-summary-row__name");
        var metadata = new Label(RevealMetadata(printing, awardedCount));
        metadata.AddToClassList("gacha-summary-row__metadata");
        copy.Add(name);
        copy.Add(metadata);
        var badge = new Label(isNew ? CardUiText.Get("common.badge.new") :
            awardedCount.HasValue ? $"×{awardedCount.Value}" : string.Empty);
        badge.AddToClassList("gacha-summary-row__badge");
        badge.EnableInClassList("is-new", isNew);
        row.Add(thumbnail);
        row.Add(copy);
        if (isNew || awardedCount.HasValue)
            row.Add(badge);
        MobileTypography.Bind(row, MobileTypographyProfiles.Gacha);
        return new SummaryRow
        {
            Root = row,
            Thumbnail = thumbnail,
            Printing = printing,
            Accessibility = MobileAccessibility.RegisterText(row, rowId,
                () => isNew ? $"{name.text}. {metadata.text}. {badge.text}" : $"{name.text}. {metadata.text}", before: before)
        };
    }

    private void ClearSummaryRows()
    {
        summaryThumbnailRefresh?.Pause();
        summaryThumbnailRefresh = null;
        summaryStage?.RemoveFromClassList("gacha-summary--tight");
        ClearResultRows(summaryRows, summaryList);
    }

    private static void ClearResultRows(List<SummaryRow> rows, VisualElement list)
    {
        foreach (SummaryRow row in rows)
        {
            row.Accessibility.Dispose();
            row.Preview?.Dispose();
        }
        rows.Clear();
        list?.Clear();
    }

    private void OnSummaryScrollChanged(float _) => ScheduleSummaryThumbnails();

    private void OnSummaryViewportChanged(GeometryChangedEvent _)
    {
        FitSummaryPreview();
        ScheduleSummaryThumbnails();
    }

    private void FitSummaryPreview()
    {
        if (summaryRows.Count == 0 || pageState != GachaPageState.Summary)
            return;

        // Card names and counts can wrap differently even within one draw.
        // The content container resizes after layout, so one pass covers the whole list.
        float tallestRow = 0f;
        foreach (SummaryRow row in summaryRows)
        {
            float height = row.Root.layout.height;
            if (height > tallestRow)
                tallestRow = height;
        }
        float spaceBelowText = summaryStage.contentRect.yMax - summaryMetadata.layout.yMax;
        if (!(tallestRow > 0f && spaceBelowText > 0f))
            return;

        // Below this threshold even removing the preview cannot fit the three stacked actions.
        // Measure above the actions so switching their layout cannot switch it back on the next frame.
        const float stackedActionsAndSpacing = 3f * (52f + 6f) + 2f * 18f + 12f;
        // The shell also has a generic pack title. Keep the result heading and all navigation actions.
        // Use the outer height for this choice, independent of the height released by the heading.
        bool shortPage = mobilePageShell.Root.layout.height < 16f * summaryTitle.resolvedStyle.fontSize;
        mobilePageShell.Root.EnableInClassList("gacha-summary--short", shortPage);
        bool tight = shortPage || spaceBelowText < stackedActionsAndSpacing + 3f * summaryTitle.resolvedStyle.fontSize;
        summaryStage.EnableInClassList("gacha-summary--tight", tight);

        // Reserve room for the tallest result before assigning space to decorative cards.
        float available = summaryArtwork.layout.height + summaryList.contentViewport.layout.height;
        if (!(available >= 0f))
            return;
        float limit = Mathf.Floor(available - tallestRow - 2f);
        if (limit < 48f) // Collapse the decorative cards when only a narrow strip would fit.
            limit = 0f;
        foreach (AsyncCardImageView preview in summaryPreviews)
        {
            StyleLength previous = preview.Element.style.maxHeight;
            if (previous.keyword != StyleKeyword.Undefined || !Mathf.Approximately(previous.value.value, limit))
                preview.Element.style.maxHeight = limit;
        }
    }

    private void ScheduleSummaryThumbnails()
    {
        if (destroyed || pageState != GachaPageState.Summary || summaryThumbnailRefresh != null)
            return;
        summaryThumbnailRefresh = summaryList.schedule.Execute(() =>
        {
            summaryThumbnailRefresh = null;
            UpdateResultThumbnails(summaryRows, summaryList.contentViewport.worldBound);
        });
    }

    private void UpdateResultThumbnails(List<SummaryRow> rows, Rect viewport)
    {
        if (viewport.width <= 0f || viewport.height <= 0f)
            return;
        foreach (SummaryRow row in rows)
        {
            bool visible = row.Root.worldBound.Overlaps(viewport);
            if (visible && row.Preview == null && !string.IsNullOrWhiteSpace(row.Printing.ImageRelativePath))
            {
                row.Preview = new AsyncCardImageView(textureCache, decorative: true);
                row.Thumbnail.Add(row.Preview.Element);
                row.Preview.Bind(row.Printing);
            }
            else if (!visible && row.Preview != null)
            {
                row.Preview.Dispose();
                row.Preview.Element.RemoveFromHierarchy();
                row.Preview = null;
            }
        }
    }

    private void BuildSummaryArtwork()
    {
        ClearSummaryArtwork();
        var shownPrintings = new HashSet<string>(StringComparer.Ordinal);
        foreach (RevealEntry entry in revealEntries)
        {
            PrintingDefinition printing = entry.Printing;
            if (string.IsNullOrWhiteSpace(printing.ImageRelativePath) || !shownPrintings.Add(printing.Id))
                continue;
            var preview = new AsyncCardImageView(textureCache, decorative: true);
            preview.Element.AddToClassList("gacha-summary-artwork__card");
            preview.Element.AddToClassList("gacha-summary-artwork__card--" + summaryPreviews.Count);
            summaryPreviews.Add(preview);
            summaryArtwork.Add(preview.Element);
            preview.Bind(printing);
            if (summaryPreviews.Count == 3)
                break;
        }
        summaryArtwork.EnableInClassList("is-empty", summaryPreviews.Count == 0);
    }

    private void ClearSummaryArtwork()
    {
        foreach (AsyncCardImageView preview in summaryPreviews)
            preview.Dispose();
        summaryPreviews.Clear();
        summaryArtwork?.Clear();
    }

    private void ShowSelectionPage()
    {
        pendingConfirmationCount = 0;
        confirmationPresenter?.Hide();
        packParticles?.Stop();
        revealParticles?.Stop();
        packAnimation?.Pause();
        revealAnimation?.Pause();
        packAnimating = false;
        revealAnimating = false;
        currentBatchOutcome = null;
        savedOpening = null;
        savedOpeningRecord = null;
        savedOpeningProduct = null;
        savedRevealCount = 0;
        revealEntries.Clear();
        revealIndex = -1;
        currentRevealHighlighted = false;
        pageState = GachaPageState.Selection;
        ClearOpeningHistoryResult();
        openingHistoryPage.style.display = DisplayStyle.None;
        openingHistoryList.itemsSource = null;
        openingHistoryReceipts.Clear();
        openingRecoveryPage.style.display = DisplayStyle.None;
        openingRecoveryArtwork.image = null;
        openingRecoveryPackArtwork.image = null;
        openingPage.style.display = DisplayStyle.None;
        selectionPage.style.display = DisplayStyle.Flex;
        packStage.style.display = DisplayStyle.None;
        revealStage.style.display = DisplayStyle.None;
        summaryStage.style.display = DisplayStyle.None;
        CloseRevealOverview();
        ClearSummaryRows();
        ClearSummaryArtwork();
        packCarousel?.Reset();
        revealImage?.Unbind();
        if (revealAura != null)
        {
            revealAura.RemoveFromClassList("is-highlighted");
            revealAura.style.opacity = 0f;
            revealAura.style.scale = new Scale(Vector3.one);
        }
        frozenContentLanguageId = null;
        ApplyOpeningHeader();
        if (pendingContentLanguageRefresh && IsReady && catalog != null)
        {
            pendingContentLanguageRefresh = false;
            RebuildProducts();
            RefreshLocalizedChrome();
        }
        ApplyActionAvailability();
    }

    private void AnimatePackTear(Action completed)
    {
        packAnimation?.Pause();
        if (UIFeedbackService.ReduceMotion)
        {
            completed();
            return;
        }

        float startedAt = Time.realtimeSinceStartup;
        float duration = selectedTheme.PackTearDurationSeconds / UIFeedbackService.AnimationSpeed;
        packAnimation = packShell.schedule.Execute(() =>
        {
            float progress = Mathf.Clamp01((Time.realtimeSinceStartup - startedAt) / duration);
            float eased = Mathf.SmoothStep(0f, 1f, progress);
            float pulse = 1f + Mathf.Sin(progress * Mathf.PI * selectedTheme.PackPulseCycles) *
                (selectedTheme.PackPulseScale - 1f) * (1f - progress);
            packShell.style.scale = new Scale(new Vector3(pulse, pulse, 1f));
            packShell.style.opacity = 1f - Mathf.Max(0f, (progress - 0.72f) / 0.28f);
            if (progress < 1f)
                return;
            packAnimation?.Pause();
            packAnimation = null;
            completed();
        }).Every(16);
    }

    private void AnimatePackReady()
    {
        packAnimation?.Pause();
        if (UIFeedbackService.ReduceMotion)
        {
            packShell.style.opacity = 1f;
            packShell.style.scale = new Scale(Vector3.one);
            return;
        }

        packShell.style.opacity = 0f;
        packShell.style.scale = new Scale(new Vector3(0.94f, 0.94f, 1f));
        float startedAt = Time.realtimeSinceStartup;
        float duration = 0.24f / UIFeedbackService.AnimationSpeed;
        packAnimation = packShell.schedule.Execute(() =>
        {
            float progress = Mathf.SmoothStep(
                0f,
                1f,
                Mathf.Clamp01((Time.realtimeSinceStartup - startedAt) / duration));
            packShell.style.opacity = progress;
            float scale = Mathf.Lerp(0.94f, 1f, progress);
            packShell.style.scale = new Scale(new Vector3(scale, scale, 1f));
            if (progress < 1f)
                return;
            packAnimation?.Pause();
            packAnimation = null;
        }).Every(16);
    }

    private void AnimateRevealCard(bool highlighted, bool shortTransition)
    {
        revealAnimation?.Pause();
        if (UIFeedbackService.ReduceMotion)
        {
            revealCard.style.opacity = 1f;
            revealCard.style.scale = new Scale(Vector3.one);
            revealAura.style.opacity = highlighted ? 0.42f : 0f;
            revealAura.style.scale = new Scale(Vector3.one);
            revealAnimating = false;
            RememberOpeningProgress(false);
            ApplyActionAvailability();
            return;
        }

        revealAnimating = true;
        ApplyActionAvailability();
        revealCard.style.opacity = 0f;
        revealCard.style.scale = new Scale(new Vector3(
            selectedTheme.RevealStartScale,
            selectedTheme.RevealStartScale,
            1f));
        revealAura.style.opacity = 0f;
        revealAura.style.scale = new Scale(new Vector3(0.72f, 0.72f, 1f));
        float startedAt = Time.realtimeSinceStartup;
        float duration = (shortTransition
            ? Math.Min(selectedTheme.RevealDurationSeconds, 0.14f)
            : selectedTheme.RevealDurationSeconds) / UIFeedbackService.AnimationSpeed;
        revealAnimation = revealCard.schedule.Execute(() =>
        {
            float progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.realtimeSinceStartup - startedAt) / duration));
            revealCard.style.opacity = progress;
            float rareWave = highlighted ? Mathf.Sin(progress * Mathf.PI) : 0f;
            float scale = Mathf.Lerp(selectedTheme.RevealStartScale, 1f, progress) +
                rareWave * (selectedTheme.RarePulseScale - 1f);
            revealCard.style.scale = new Scale(new Vector3(scale, scale, 1f));
            if (highlighted)
            {
                float auraScale = Mathf.Lerp(0.72f, 1f, progress) +
                    rareWave * (selectedTheme.RarePulseScale - 1f);
                revealAura.style.opacity = Mathf.Clamp01(0.42f * progress + 0.38f * rareWave);
                revealAura.style.scale = new Scale(new Vector3(auraScale, auraScale, 1f));
            }
            if (progress < 1f)
                return;
            revealAnimation?.Pause();
            revealAnimation = null;
            revealAnimating = false;
            revealAura.style.opacity = highlighted ? 0.42f : 0f;
            revealAura.style.scale = new Scale(Vector3.one);
            RememberOpeningProgress(false);
            ApplyActionAvailability();
        }).Every(16);
    }

    private void RefreshLocalizedChrome()
    {
        RefreshLocalizedChrome(false);
    }

    private void OnCardUiTextChanged()
    {
        if (!destroyed && shellInitialized)
            RefreshLocalizedChrome(true);
    }

    private void RefreshLocalizedChrome(bool textOnly)
    {
        if (root == null)
            return;
        root.EnableInClassList("reduce-motion", UIFeedbackService.ReduceMotion);
        ApplyOpeningHeader();
        menuAction?.SetLabel(CardUiText.Get("common.action.back"));
        manageContentAction?.SetLabel(CardUiText.Get("common.action.manage_content"));
        errorPresenter?.RefreshLanguage();
        prepareAction?.SetLabel(CardUiText.Get("gacha.action.open_one"));
        prepareTenAction?.SetLabel(CardUiText.Get("gacha.action.open_ten"));
        detailExamplesTitle.text = CardUiText.Get("gacha.detail.examples");
        detailRuleTitle.text = CardUiText.Get("gacha.detail.rules");
        detailPokedexAction?.SetLabel(CardUiText.Get("home.nav.pokedex"));
        tearAction?.SetLabel(CardUiText.Get("gacha.action.tear"));
        packCarousel?.SetPositionFormatter((index, count) =>
            CardUiText.Format("gacha.pack.selection", index, count));
        revealAllAction?.SetLabel(CardUiText.Get("gacha.action.reveal_all"));
        backToProductsAction?.SetLabel(CardUiText.Get("gacha.action.all_products"));
        summaryCollectionAction?.SetLabel(CardUiText.Get("home.collection.title"));
        productOpeningHistoryAction?.SetLabel(CardUiText.Get("gacha.history.title"));
        summaryOpeningHistoryAction?.SetLabel(CardUiText.Get("gacha.history.title"));
        if (pageState == GachaPageState.History)
        {
            openingHistoryEmpty.text = CardUiText.Get("gacha.history.empty");
            openingHistoryList.RefreshItems();
            if (historyViewedEntry != null)
                BuildOpeningHistoryResult();
        }
        if (pageState == GachaPageState.Recovery)
            ApplyRecoveryText();
        if (pageState == GachaPageState.RevealOverview)
            ApplyRevealOverviewText();
        primaryNavigation?.RefreshText();
        RefreshOddsHeading();
        if (selectedProduct != null)
        {
            if (!textOnly) SelectProduct(selectedProduct);
            else
            {
                selectedName.text = DisplayName(selectedProduct);
                selectedMetadata.text = ProductMetadata(selectedProduct, catalog.Sets[selectedProduct.SetId]);
                ruleBadge.text = RuleTrustLabel(selectedProfile.Trust);
                ruleNotice.text = selectedProfile.Trust == ProductRuleTrust.Simulated
                    ? CardUiText.Get("gacha.rule.simulation_notice")
                    : selectedProfile.GetDescription(ApplicationServices.Languages.UiLanguageId);
                ruleEvidenceSummary.text = selectedProfile.LastCheckedOn.HasValue
                    ? CardUiText.Format("gacha.rule.evidence.checked", selectedProfile.GetRegionName(ApplicationServices.Languages.UiLanguageId),
                        ConfidenceLabel(selectedProfile.Confidence), selectedProfile.LastCheckedOn.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                    : CardUiText.Get("gacha.rule.evidence.unverified");
                for (int index = 0; index < Math.Min(ruleSourceActions.Count, selectedProfile.Evidence.Count); index++)
                    ruleSourceActions[index].SetLabel(CardUiText.Format("gacha.action.rule_source_number", index + 1, selectedProfile.Evidence[index].Title));
            }
        }
        else if (IsReady && products.Count == 0)
            SetStatus(CardUiText.Get("gacha.status.no_products"), true);
        if (HasCommittedPresentation)
            ApplyRevealText();
        if (IsSummaryVisible)
        {
            ApplySummaryText();
            for (int index = 0; index < Math.Min(summaryList.childCount, revealEntries.Count); index++)
            {
                RevealEntry entry = revealEntries[index];
                VisualElement row = summaryList[index];
                row.Q<Label>(className: "gacha-summary-row__metadata").text = RevealMetadata(entry.Printing, entry.Award.CurrentCount);
                row.Q<Label>(className: "gacha-summary-row__badge").text = entry.Award.IsNew
                    ? CardUiText.Get("common.badge.new") : $"×{entry.Award.CurrentCount}";
            }
        }
        if (packStage.resolvedStyle.display == DisplayStyle.Flex)
            packHint.text = PackInteractionHint(preparedProductCount);
        if (openingService != null)
            RefreshOpeningJournal();
        if (!textOnly) productList?.RefreshItems();
        else productList?.Query<VisualElement>(className: "gacha-product-row").ForEach(element =>
        {
            if (element.userData is ProductRow row && row.Product != null)
                row.Metadata.text = ProductMetadata(row.Product, catalog.Sets[row.Product.SetId]);
        });
        if (confirmationPresenter?.IsVisible == true && pendingConfirmationCount > 0)
        {
            if (!textOnly) RequestOpenConfirmation(pendingConfirmationCount);
            else
            {
                string languageId = ApplicationServices.Languages.ContentLanguage.ResolvedLanguageId;
                confirmationPresenter.Sheet.Title.text = CardUiText.Get("gacha.confirm.title");
                confirmationPresenter.Sheet.Body.text = CardUiText.Format("gacha.confirm.body", pendingConfirmationCount,
                    selectedProduct.GetDisplayName(languageId), CardUiText.LanguageName(languageId),
                    RuleTrustLabel(selectedProfile.Trust));
                confirmationPresenter.Confirm.SetLabel(CardUiText.Get("gacha.action.confirm_open"));
                confirmationPresenter.Cancel.SetLabel(CardUiText.Get("common.action.cancel"));
            }
        }
        if (navigationRequested)
            SetStatus(CardUiText.Get("common.navigation.loading"), false);
        else if (navigationFailed)
            SetStatus(CardUiText.Get("common.navigation.failed"), true);
        else if (pageState == GachaPageState.Loading)
            SetStatus(CardUiText.Get("common.status.loading"), false);
        else if (homeProductUnavailable)
            SetStatus(CardUiText.Get("home.request.product_unavailable"), true);
        ApplyActionAvailability();
    }

    private void ApplyOpeningHeader()
    {
        if (pageState != GachaPageState.Summary)
            mobilePageShell.Root.RemoveFromClassList("gacha-summary--short");
        bool historyOpen = pageState == GachaPageState.History;
        bool recoveryOpen = pageState == GachaPageState.Recovery;
        bool detailOpen = homePackDetail && pageState == GachaPageState.Selection;
        bool overviewOpen = pageState == GachaPageState.RevealOverview;
        title.text = CardUiText.Get(historyOpen ? historyViewedEntry == null ?
            "gacha.history.title" : "gacha.history.result_title" :
            recoveryOpen ? "gacha.recovery.title" :
            detailOpen ? "gacha.detail.title" :
            overviewOpen ? "gacha.reveal.overview_title" : "gacha.title");
        subtitle.text = historyOpen || recoveryOpen || detailOpen || overviewOpen ? string.Empty : CardUiText.Get("gacha.subtitle");
    }

    private void OpenContentManagement()
    {
        NavigatePrimary(MobileDestination.Content);
    }

    private void RequestRepeatOpening()
    {
        int count = preparedProductCount;
        if (pendingContentLanguageRefresh)
            ShowSelectionPage();
        RequestOpenConfirmation(count);
    }

    private void OnUiLanguageChanged(string languageId)
    {
        RefreshLocalizedChrome();
    }

    private static string PackInteractionHint(int productCount)
    {
        string batch = productCount == 1
            ? string.Empty
            : CardUiText.Format("gacha.pack.batch_hint", productCount) + "\n";
        string interaction = Application.isMobilePlatform
            ? CardUiText.Get("gacha.pack.interaction.mobile")
            : CardUiText.Get("gacha.pack.interaction.desktop");
        return batch + interaction;
    }

    private void OnSelectedLocaleChanged(Locale locale)
    {
        RefreshLocalizedChrome();
    }

    private void OnContentLanguageChanged(ContentLanguageSelection selection)
    {
        if (!IsReady || catalog == null)
            return;
        pendingConfirmationCount = 0;
        confirmationPresenter?.Hide();
        if (pageState == GachaPageState.Opening ||
            pageState == GachaPageState.Revealing ||
            pageState == GachaPageState.RevealOverview ||
            pageState == GachaPageState.Summary ||
            pageState == GachaPageState.Recovery ||
            pageState == GachaPageState.History)
        {
            pendingContentLanguageRefresh = true;
            return;
        }
        string previousProductId = selectedProduct?.Id;
        productId = previousProductId;
        ShowSelectionPage();
        RebuildProducts();
        RefreshLocalizedChrome();
    }

    private void BuildRuleEvidence()
    {
        DisposeRuleSourceActions();
        ruleSourceList.Clear();
        if (selectedProfile == null)
        {
            ruleEvidenceSummary.text = string.Empty;
            ruleSourceList.style.display = DisplayStyle.None;
            return;
        }

        string uiLanguage = ApplicationServices.Languages.UiLanguageId;
        if (selectedProfile.LastCheckedOn.HasValue)
        {
            ruleEvidenceSummary.text = CardUiText.Format(
                "gacha.rule.evidence.checked",
                selectedProfile.GetRegionName(uiLanguage),
                ConfidenceLabel(selectedProfile.Confidence),
                selectedProfile.LastCheckedOn.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }
        else
        {
            ruleEvidenceSummary.text = CardUiText.Get("gacha.rule.evidence.unverified");
        }

        int sourceIndex = 0;
        foreach (ProductRuleEvidence evidence in selectedProfile.Evidence)
        {
            sourceIndex++;
            string source = evidence.SourceReference;
            var actionRoot = new VisualElement { name = $"gacha-rule-source-{sourceIndex}" };
            actionRoot.AddToClassList("gacha-source-button");
            var label = new Label
            {
                text = CardUiText.Format("gacha.action.rule_source_number", sourceIndex, evidence.Title),
                pickingMode = PickingMode.Ignore
            };
            label.AddToClassList("gacha-source-button__label");
            actionRoot.Add(label);
            var action = new MobileActionControl(
                actionRoot,
                () => OpenRuleSource(source),
                fallbackLabelClass: "gacha-source-button__label");
            ruleSourceActions.Add(action);
            ruleSourceList.Add(action.Root);
            MobileTypography.Bind(action.Root, MobileTypographyProfiles.Gacha);
            ruleSourceSemantics.Add(MobileAccessibility.RegisterButton(action.Root,
                $"rule-source/{sourceIndex}", () => action.Label.text, () => action.IsAvailable,
                () => false, () => false, action.TryActivate));
        }
        ruleSourceList.style.display = ruleSourceList.childCount > 0
            ? DisplayStyle.Flex
            : DisplayStyle.None;
    }

    private static string ConfidenceLabel(ProductRuleConfidence confidence)
    {
        switch (confidence)
        {
            case ProductRuleConfidence.Authoritative:
                return CardUiText.Get("gacha.rule.confidence.authoritative");
            case ProductRuleConfidence.Corroborated:
                return CardUiText.Get("gacha.rule.confidence.corroborated");
            default:
                return CardUiText.Get("gacha.rule.confidence.unverified");
        }
    }

    private static void OpenRuleSource(string source)
    {
        if (string.IsNullOrWhiteSpace(source))
            return;
        UIFeedbackService.Play(FeedbackCue.Confirm);
        UnityEngine.Application.OpenURL(source);
    }

    private PrintingDefinition CoverFor(ProductDefinition product)
    {
        string languageId = ApplicationServices.Languages.ContentLanguage.ResolvedLanguageId;
        return product.EligiblePrintingIds
            .Select(id => catalog.Printings[id])
            .FirstOrDefault(printing =>
                string.Equals(printing.Identity.LanguageId, languageId, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(printing.ImageRelativePath));
    }

    private string ProductMetadata(ProductDefinition product, SetDefinition set)
    {
        string year = set.ReleaseDate?.Year.ToString() ?? "—";
        string languageId = ApplicationServices.Languages.ContentLanguage.ResolvedLanguageId;
        int cardCount = product.EligiblePrintingIds.Count(id =>
            string.Equals(catalog.Printings[id].Identity.LanguageId, languageId, StringComparison.OrdinalIgnoreCase));
        return CardUiText.Format("gacha.product.metadata", year, cardCount, languageId);
    }

    private string RevealMetadata(PrintingDefinition printing, int? ownedCount)
    {
        string rarity = catalog.Rarities.TryGetValue(printing.RarityId, out RarityDefinition definition)
            ? DisplayName(definition, printing.Identity.LanguageId)
            : printing.RarityId;
        return CardUiText.Format(
            ownedCount.HasValue ? "gacha.reveal.metadata" : "gacha.history.card_metadata",
            printing.Identity.CardNumber,
            rarity,
            CardVariantDisplayName.Resolve(catalog, printing.Identity.VariantId, printing.Identity.LanguageId),
            ownedCount);
    }

    private string DisplayName(Definition definition)
    {
        return ApplicationServices.Languages.GetDisplayName(definition);
    }

    private static string DisplayName(Definition definition, string contentLanguageId)
    {
        return definition.GetDisplayName(contentLanguageId);
    }

    private static string RuleTrustLabel(ProductRuleTrust trust)
    {
        switch (trust)
        {
            case ProductRuleTrust.HistoricallyVerified:
                return CardUiText.Get("gacha.rule.verified");
            case ProductRuleTrust.SourceInformedSimulation:
                return CardUiText.Get("gacha.rule.sourced_simulation");
            default:
                return CardUiText.Get("gacha.rule.simulation");
        }
    }

    private void ApplyActionAvailability()
    {
        bool available = !destroyed && !navigationRequested && pageState != GachaPageState.Opening;
        bool overviewOpen = pageState == GachaPageState.RevealOverview;
        bool immersive = pageState == GachaPageState.Prepared ||
                         pageState == GachaPageState.Opening ||
                         pageState == GachaPageState.Revealing || overviewOpen ||
                         (pageState == GachaPageState.Selection && homePackDetail);
        body?.EnableInClassList("is-reveal-overview", overviewOpen);
        mobilePageShell?.BottomNavigationSlot.EnableInClassList("is-hidden", immersive);
        if (!navigationRequested)
            primaryNavigation?.SetEnabled(available);
        menuAction?.SetEnabled(available);
        manageContentAction?.SetEnabled(available);
        errorRetryAction?.SetEnabled(available && pageState == GachaPageState.Error);
        errorManageAction?.SetEnabled(available && pageState == GachaPageState.Error);
        errorHomeAction?.SetEnabled(available && pageState == GachaPageState.Error);
        prepareAction?.SetEnabled(
            available && pageState == GachaPageState.Selection && selectedProduct != null);
        prepareTenAction?.SetEnabled(
            available && pageState == GachaPageState.Selection && selectedProduct != null);
        detailPokedexAction?.SetEnabled(available && pageState == GachaPageState.Selection && homePackDetail);
        tearAction?.SetEnabled(available && pageState == GachaPageState.Prepared && !packAnimating);
        packCarousel?.SetInteractionEnabled(
            available && pageState == GachaPageState.Prepared && !packAnimating);
        revealAction?.SetEnabled(available && pageState == GachaPageState.Revealing && !revealAnimating);
        revealAllAction?.SetEnabled(available && pageState == GachaPageState.Revealing && !revealAnimating);
        revealOverviewResultsAction?.SetEnabled(available && overviewOpen);
        backToProductsAction?.SetEnabled(
            available && (pageState == GachaPageState.Prepared ||
                          pageState == GachaPageState.CommittedFailure ||
                          pageState == GachaPageState.Revealing ||
                          pageState == GachaPageState.Summary));
        openAgainAction?.SetEnabled(available && pageState == GachaPageState.Summary);
        summaryCollectionAction?.SetEnabled(available && pageState == GachaPageState.Summary);
        productOpeningHistoryAction?.SetEnabled(available && IsReady && pageState == GachaPageState.Selection);
        summaryOpeningHistoryAction?.SetEnabled(available && pageState == GachaPageState.Summary);
        bool recoveryOpen = available && pageState == GachaPageState.Recovery;
        bool canContinue = recoveryOpen && CanPresentSavedOpening;
        recoveryContinueAction?.SetEnabled(canContinue);
        recoveryResultsAction?.SetEnabled(canContinue);
        recoveryHistoryAction?.SetEnabled(recoveryOpen);
    }

    private void CompleteActiveAnimationsForPause()
    {
        packAnimation?.Pause();
        packAnimation = null;
        revealAnimation?.Pause();
        revealAnimation = null;
        packParticles?.Stop();
        revealParticles?.Stop();
        if (pageState == GachaPageState.Prepared)
            packCarousel?.SelectedPack.ResetInteraction();

        if (pageState == GachaPageState.Opening && currentBatchOutcome != null)
        {
            packAnimating = false;
            BeginRevealStage();
            return;
        }

        packAnimating = false;
        revealAnimating = false;
        if (packShell != null)
        {
            packShell.style.opacity = 1f;
            packShell.style.scale = new Scale(Vector3.one);
        }
        if (revealCard != null)
        {
            revealCard.style.opacity = 1f;
            revealCard.style.scale = new Scale(Vector3.one);
        }
        ApplyActionAvailability();
    }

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

    private void DisposeRuleSourceActions()
    {
        ClearSemantics(ruleSourceSemantics);
        foreach (MobileActionControl action in ruleSourceActions)
        {
            MobileTypography.Unbind(action.Root, MobileTypographyProfiles.Gacha);
            action.Dispose();
        }
        ruleSourceActions.Clear();
    }

    private static void DisposeAction(ref MobileActionControl action)
    {
        action?.Dispose();
        action = null;
    }

    private void SetStatus(string message, bool isError)
    {
        if (status == null)
            return;
        status.text = message ?? string.Empty;
        status.style.display = string.IsNullOrWhiteSpace(message) ? DisplayStyle.None : DisplayStyle.Flex;
        status.EnableInClassList("is-error", isError);
    }

    private void EnsureDocumentAssets()
    {
        if (uiDocument == null)
            uiDocument = GetComponent<UIDocument>();
        if (uiDocument == null && UnityEngine.Application.isPlaying)
            uiDocument = gameObject.AddComponent<UIDocument>();
        if (uiDocument == null)
            return;
        if (uiDocument.panelSettings == null)
            uiDocument.panelSettings = Resources.Load<PanelSettings>("UI/Collection Panel Settings");
        if (uiDocument.visualTreeAsset == null && viewAsset != null)
            uiDocument.visualTreeAsset = viewAsset;
    }

    private T Required<T>(string name) where T : VisualElement
    {
        T element = root.Q<T>(name);
        if (element == null)
            throw new InvalidOperationException($"Pack opening element '{name}' is missing.");
        return element;
    }

    private AsyncCardImageView Track(AsyncCardImageView imageView)
    {
        imageViews.Add(imageView);
        return imageView;
    }

    private void ApplyRevealText()
    {
        revealAllAction.SetLabel(CardUiText.Get("gacha.action.reveal_all"));
        if (revealIndex < 0 || revealIndex >= revealEntries.Count)
        {
            revealName.text = CardUiText.Get("gacha.reveal.ready");
            revealMetadata.text = CardUiText.Get("gacha.reveal.one_at_time");
            revealNewBadge.text = string.Empty;
            revealProgress.text = CardUiText.Format("gacha.reveal.pending_progress", revealEntries.Count);
            revealAction.SetLabel(CardUiText.Get("gacha.action.reveal_first"));
            return;
        }

        RevealEntry entry = revealEntries[revealIndex];
        revealName.text = DisplayName(entry.Printing, entry.Printing.Identity.LanguageId);
        revealMetadata.text = RevealMetadata(entry.Printing, entry.Award.CurrentCount);
        revealNewBadge.text = entry.Award.IsNew
            ? CardUiText.Get("common.badge.new")
            : CardUiText.Get("gacha.badge.owned");
        revealProgress.text = preparedProductCount > 1
            ? CardUiText.Format(
                "gacha.reveal.batch_progress",
                entry.ProductIndex + 1,
                preparedProductCount,
                revealIndex + 1,
                revealEntries.Count)
            : CardUiText.Format("gacha.reveal.progress", revealIndex + 1, revealEntries.Count);
        revealAction.SetLabel(revealIndex == revealEntries.Count - 1
            ? CardUiText.Get("gacha.action.view_results")
            : CardUiText.Get("gacha.action.reveal_next"));
    }

    private void ApplySummaryText()
    {
        if (!HasCommittedPresentation)
            return;
        openAgainAction.SetLabel(CardUiText.Get(preparedProductCount == 1
            ? "gacha.action.open_another"
            : "gacha.action.open_ten_again"));
        summaryTitle.text = preparedProductCount == 1
            ? CardUiText.Get("gacha.summary.title")
            : CardUiText.Get("gacha.summary.batch_title");
        summaryMetadata.text = preparedProductCount == 1
            ? CardUiText.Format(
                "gacha.summary.metadata",
                revealEntries.Count,
                ActiveNewPrintingCount,
                ActiveProductOrdinal)
            : CardUiText.Format(
                "gacha.summary.batch_metadata",
                preparedProductCount,
                revealEntries.Count,
                ActiveNewPrintingCount,
                ActiveProductOrdinal);
    }
}
