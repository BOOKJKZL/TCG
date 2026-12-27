using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Gacha.Application;
using Gacha.Domain;
using Gacha.Pokemon.Presentation;
using Gacha.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Gacha.Tests.PlayMode
{
    public class CollectionBrowserPlayModeTests
    {
        [UnityTest]
        public IEnumerator EmptyCatalog_KeepsMobileNavigationAndManageContentReachable()
        {
            Type controllerType = FindControllerType();
            PropertyInfo catalogOverride = StaticProperty(controllerType, "CatalogOverride");
            PropertyInfo storeOverride = StaticProperty(controllerType, "CollectionProgressStoreOverride");
            PropertyInfo sceneOverride = StaticProperty(controllerType, "SceneLoaderOverride");
            string routedScene = null;
            catalogOverride.SetValue(null, EmptyCatalog());
            storeOverride.SetValue(null, new MemoryCollectionProgressStore());
            sceneOverride.SetValue(null, (Action<string>)(scene => routedScene = scene));
            try
            {
                yield return SceneManager.LoadSceneAsync("004_CollectionScene", LoadSceneMode.Single);
                Component controller = FindController(controllerType);
                yield return WaitUntilReady(controller);
                UIDocument document = controller.GetComponent<UIDocument>();
                VisualElement root = document.rootVisualElement;

                Assert.That((int)GetProperty(controller, "InstalledSetCount"), Is.Zero);
                AssertCollectionNavigation(root);
                Assert.That(root.Q<VisualElement>("nav-collection")
                    .Q<VisualElement>("action-selection-indicator").ClassListContains("is-selected"), Is.True);
                VisualElement manage = root.Q<VisualElement>("collection-manage-content-button");
                Assert.That(manage.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(manage.worldBound.height, Is.GreaterThanOrEqualTo(48f));
                Assert.That(root.Q<Label>("collection-zero-content-text").text, Is.Not.Empty);
                Assert.That(root.Q("collection-empty-album").ClassListContains("is-hidden"), Is.True);
                Assert.That(controller.gameObject.scene.GetRootGameObjects()
                    .SelectMany(sceneRoot => sceneRoot.GetComponentsInChildren<Canvas>(true))
                    .All(canvas => !canvas.gameObject.activeInHierarchy), Is.True);

                SendTap(manage);
                SendTap(root.Q<VisualElement>("nav-settings"));
                yield return null;
                Assert.That(routedScene, Is.EqualTo("006_ContentScene"));
                Assert.That((bool)GetProperty(controller, "NavigationPending"), Is.True);
                Assert.That(root.Q<VisualElement>("nav-collection")
                    .Q<VisualElement>("action-selection-indicator").ClassListContains("is-selected"), Is.True);
            }
            finally
            {
                catalogOverride.SetValue(null, null);
                storeOverride.SetValue(null, null);
                sceneOverride.SetValue(null, null);
            }
        }

        [UnityTest]
        public IEnumerator InstalledEmptyAlbum_UsesNormalRoutesAndPreservesDirectEntry()
        {
            Type type = FindControllerType();
            PropertyInfo catalogOverride = StaticProperty(type, "CatalogOverride");
            PropertyInfo storeOverride = StaticProperty(type, "CollectionProgressStoreOverride");
            PropertyInfo sceneOverride = StaticProperty(type, "SceneLoaderOverride");
            object oldCatalog = catalogOverride.GetValue(null);
            object oldStore = storeOverride.GetValue(null);
            object oldScene = sceneOverride.GetValue(null);
            var fixture = HomePlayModeTests.FixtureCatalog();
            GameDefinition game = fixture.Games.Values.Single();
            PrintingDefinition sample = fixture.Printings.Values.First();
            var alternate = new SetDefinition("second-album", game.Id,
                new Dictionary<string, string> { ["en"] = "Another album" });
            var secondCard = new PrintingDefinition("alternate-printing", sample.ItemId,
                new PrintingIdentity(game.Id, alternate.Id, "001", "en", sample.Identity.VariantId),
                sample.RarityId, new Dictionary<string, string> { ["en"] = "A card in another album" });
            var installed = new UniversalCatalog(fixture.Languages.Values, fixture.Games.Values,
                fixture.Sets.Values.Append(alternate), fixture.Items.Values, fixture.Rarities.Values,
                fixture.Variants.Values, fixture.Printings.Values.Append(secondCard), fixture.Products.Values);
            var progress = new MemoryCollectionProgressStore();
            var routes = new List<string>();
            catalogOverride.SetValue(null, installed);
            storeOverride.SetValue(null, progress);
            sceneOverride.SetValue(null, new Action<string>(routes.Add));
            string savedLanguage = null;
            var scale = new TestFontScaleSource();
            scale.Set(2f);
            using (MobileTypography.OverrideSourceForTests(scale))
            {
                try
                {
                    HomeSceneRequest.Clear();
                    yield return SceneManager.LoadSceneAsync("004_CollectionScene", LoadSceneMode.Single);
                    Component controller = FindController(type);
                    yield return WaitUntilReady(controller);
                    savedLanguage = ApplicationServices.Languages.UiLanguageId;
                    VisualElement document = controller.GetComponent<UIDocument>().rootVisualElement;
                    VisualElement host = document.Q("collection-browser");
                    VisualElement page = host.Q("collection-page-shell");
                    var viewport = new VisualElement();
                    viewport.style.width = 720f;
                    viewport.style.height = 840f;
                    viewport.style.flexShrink = 0f;
                    document.Add(viewport);
                    viewport.Add(host);
                    ((UiToolkitSafeAreaBinding)GetPrivateField(GetPrivateField(controller, "mobilePageShell"),
                        "safeAreaBinding")).Suspend();
                    VisualElement safe = page.Q("safe-area");
                    safe.AddToClassList("mobile-layout--compact");
                    safe.style.paddingLeft = 48f;
                    safe.style.paddingRight = 12f;
                    safe.style.paddingTop = 60f;
                    safe.style.paddingBottom = 84f;
                    ScrollView album = page.Q<ScrollView>("collection-empty-album");
                    viewport.style.height = 1600f;
                    scale.Set(1f);
                    yield return null;
                    yield return null;
                    VisualElement emptyContent = album.Q(className: "collection-empty-album__content");
                    Assert.That(emptyContent.worldBound.height, Is.LessThan(album.contentViewport.worldBound.height),
                        "The fixture must give the empty album a tall viewport.");
                    Assert.That(Mathf.Abs(emptyContent.worldBound.center.y - album.contentViewport.worldBound.center.y),
                        Is.LessThan(album.contentViewport.worldBound.height * 0.1f),
                        "When the empty album fits, its card art and actions must use the tall view.");
                    viewport.style.height = 840f;
                    scale.Set(2f);
                    var titles = new Dictionary<string, string>
                    {
                        ["en"] = "No cards collected yet",
                        ["zh"] = "没有收藏卡牌",
                        ["ja"] = "まだ集めたカードがありません"
                    };
                    foreach (KeyValuePair<string, string> locale in titles)
                    {
                        ApplicationServices.Languages.SelectUiLanguage(locale.Key);
                        float deadline = Time.realtimeSinceStartup + 4f;
                        while (page.Q<Label>("collection-empty-album-title").text != locale.Value &&
                               Time.realtimeSinceStartup < deadline)
                            yield return null;
                        Assert.That(page.Q<Label>("collection-empty-album-title").text, Is.EqualTo(locale.Value));
                        yield return null;
                        Assert.That(album.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                        Assert.That(page.Q("collection-zero-content").ClassListContains("is-hidden"), Is.True);
                        foreach (string action in new[] { "packs", "browse", "pokedex" })
                        {
                            VisualElement control = album.Q("collection-empty-album-" + action);
                            album.ScrollTo(control);
                            yield return null;
                            Assert.That(album.contentViewport.worldBound.Contains(control.worldBound.center), Is.True, action);
                            Assert.That(control.worldBound.height, Is.GreaterThanOrEqualTo(48f), action);
                        }
                    }
                    MobileAccessibility.Refresh();
                    var accessibility = (MobileAccessibilitySession)typeof(MobileAccessibility)
                        .GetField("session", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
                    Assert.That(accessibility.Model.Nodes.Count(node =>
                        node.Id.StartsWith("collection/empty-album-", StringComparison.Ordinal) && node.CanActivate),
                        Is.GreaterThanOrEqualTo(3));
                    SendTap(album.Q("collection-empty-album-pokedex"));
                    yield return null;
                    var dex = controller.GetComponent<PokemonPokedexController>();
                    Assert.That(dex.IsOpen, Is.True);
                    Invoke(controller, "TryHandleBack");
                    yield return null;
                    Assert.That(dex.IsOpen, Is.False);
                    Assert.That(album.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                    album.ScrollTo(album.Q("collection-empty-album-browse"));
                    yield return null;
                    SendTap(album.Q("collection-empty-album-browse"));
                    yield return null;
                    ListView sets = page.Q<ListView>("set-list");
                    Assert.That(sets.itemsSource.Count, Is.EqualTo(2));
                    Assert.That(album.ClassListContains("is-hidden"), Is.True);
                    Assert.That((bool)controller.GetType().GetMethod("OpenSet").Invoke(controller, new object[] { alternate.Id }), Is.True);
                    Assert.That((int)GetProperty(controller, "CurrentCardCount"), Is.EqualTo(1));
                    Assert.That((bool)controller.GetType().GetMethod("ShowPrintingDetails").Invoke(controller, new object[] { secondCard.Id }), Is.True);
                    Invoke(controller, "TryHandleBack");
                    Invoke(controller, "TryHandleBack");
                    Assert.That(album.ClassListContains("is-hidden"), Is.True, "Returning from a card preserves the installed-sets list.");
                    Invoke(controller, "TryHandleBack");
                    yield return null;
                    Assert.That(album.ClassListContains("is-hidden"), Is.False);
                    progress.Set(sample.Id, 1, false);
                    Invoke(controller, "RefreshCollectionProgress");
                    Assert.That(album.ClassListContains("is-hidden"), Is.True, "Existing ownership keeps the standard set browser.");
                    progress.Set(sample.Id, 0, false);
                    Invoke(controller, "RefreshCollectionProgress");
                    yield return null;
                    album.ScrollTo(album.Q("collection-empty-album-packs"));
                    yield return null;
                    SendTap(album.Q("collection-empty-album-packs"));
                    Assert.That(routes, Is.EqualTo(new[] { "003_GachaScene" }));

                    HomeSceneRequest.RequestPrinting(secondCard.Id);
                    yield return SceneManager.LoadSceneAsync("004_CollectionScene", LoadSceneMode.Single);
                    controller = FindController(type);
                    yield return WaitUntilReady(controller);
                    document = controller.GetComponent<UIDocument>().rootVisualElement;
                    Assert.That(document.Q("collection-empty-album").ClassListContains("is-hidden"), Is.True);
                    Assert.That(document.Q<Label>("detail-name").text, Is.EqualTo(secondCard.GetDisplayName("en")));
                    Assert.That(progress.GetProgress(secondCard.Id).OwnedCount, Is.Zero);
                }
                finally
                {
                    HomeSceneRequest.Clear();
                    Component active = UnityEngine.Object.FindFirstObjectByType(type) as Component;
                    if (active != null) UnityEngine.Object.DestroyImmediate(active.gameObject);
                    if (savedLanguage != null) ApplicationServices.Languages.SelectUiLanguage(savedLanguage);
                    catalogOverride.SetValue(null, oldCatalog);
                    storeOverride.SetValue(null, oldStore);
                    sceneOverride.SetValue(null, oldScene);
                }
            }
        }

        [UnityTest]
        public IEnumerator JapaneseShortScreen_EmptyAlbumScrollAndBrowseOpensInstalledSets()
        {
            using var scene = new JapaneseShortCollection();
            yield return scene.LoadScene();
            ScrollView album = scene.Root.Q<ScrollView>("collection-empty-album");
            Label title = album.Q<Label>("collection-empty-album-title");
            VisualElement browse = album.Q("collection-empty-album-browse");
            yield return WaitForCollection(() => title.text == "まだ集めたカードがありません" &&
                album.verticalScroller.highValue > 0f, "Japanese empty album must overflow the short viewport.");
            scene.AssertShortLayout(title);
            Assert.That(MobileAccessibilityGeometry.IsVisible(album), Is.True);
            Assert.That(album.contentViewport.worldBound.Contains(browse.worldBound.center), Is.False,
                "The fixture must require scrolling to reach Browse.");
            float before = album.scrollOffset.y;
            yield return RevealCollectionTarget(browse);
            Assert.That(album.scrollOffset.y, Is.GreaterThan(before));
            AssertContained(album.contentViewport.worldBound, browse.worldBound, "scrolled Browse action");
            Assert.That(browse.worldBound.height, Is.GreaterThanOrEqualTo(48f));

            // One semantic activation is the callback behind a reader double-tap, not an Android gesture.
            Assert.That(scene.Accessibility.TryActivate("collection/empty-album-browse"), Is.True);
            ListView sets = scene.Root.Q<ListView>("set-list");
            yield return WaitForCollection(() => !MobileAccessibilityGeometry.IsVisible(album) &&
                MobileAccessibilityGeometry.IsVisible(sets) && sets.Q(className: "set-row")?.worldBound.height > 0f,
                "Browse must reveal the installed sets in the same collection scene.");
            Label firstSet = sets.Q<Label>(className: "browser-row__title");
            scene.AssertShortLayout(firstSet);
            Assert.That(sets.Q<ScrollView>().contentViewport.worldBound.Contains(firstSet.worldBound.center), Is.True);
            string[] installed = sets.itemsSource.Cast<SetDefinition>().Select(set => set.Id).ToArray();
            Assert.That(installed, Is.EquivalentTo(new[] { "language-set", "japanese-only-set" }));
            scene.Accessibility.Refresh();
            Assert.That(scene.Accessibility.Model.Nodes.Any(node =>
                node.Id == "collection/sets/" + installed[0] && node.CanActivate), Is.True);
            Assert.That(MobileAccessibilityGeometry.IsVisible(scene.Root.Q("card-page")), Is.False);
        }

        [UnityTest]
        public IEnumerator JapaneseShortScreen_DetailRetryAndSystemBackRestoreFocusAndReopenSamePrinting() =>
            CheckJapaneseDetailReturn(useReader: true);

        [UnityTest]
        public IEnumerator JapaneseShortScreen_TouchRetryAndSystemBackRestoreLeafFocus() =>
            CheckJapaneseDetailReturn(useReader: false);

        private static IEnumerator CheckJapaneseDetailReturn(bool useReader)
        {
            using var reader = useReader ? new CollectionReader() : null;
            using var scene = new JapaneseShortCollection();
            yield return scene.LoadScene();
            Component controller = scene.Controller;
            Assert.That((bool)controller.GetType().GetMethod("OpenSet").Invoke(controller,
                new object[] { "language-set" }), Is.True);
            ListView grid = scene.Root.Q<ListView>("card-list");
            // Deliberately use the second cell. Falling back to the first visible item must fail.
            yield return WaitForCollection(() => grid.Q("card-tile-1")?.Q("async-card-image")
                ?.ClassListContains("is-failed") == true, "Missing art in the second cell.");
            VisualElement tile = grid.Q("card-tile-1");
            Label name = tile.Q<Label>(className: "card-tile__name");
            AsyncCardImageView thumbnail = TileImage(tile);
            Assert.That(thumbnail.Printing.Id, Is.EqualTo(JapaneseShortCollection.PrintingId));
            yield return RevealCollectionTarget(name, tile);
            scene.AssertShortLayout(name);
            if (useReader)
                reader.ReadAndActivateSecondCard(tile, thumbnail.Printing.Id);
            else
                SendTap(tile, name.worldBound.center, () =>
                    Assert.That(LeafFocus(grid), Is.SameAs(tile), "The tap must focus the originating tile."));

            var sheet = (MobileSheetPresenter)GetPrivateField(controller, "detailSheet");
            var detail = (AsyncCardImageView)GetPrivateField(controller, "detailImage");
            yield return WaitForCollection(() => sheet.IsVisible && detail.State == AsyncCardImageState.Failed &&
                detail.RetryVisible, "The selected detail must offer retry.");
            Assert.That(GetProperty(controller, "DetailPrintingId"), Is.EqualTo(JapaneseShortCollection.PrintingId));
            VisualElement retry = detail.Element.Q("card-image-retry");
            yield return RevealCollectionTarget(retry);
            scene.AssertShortLayout(scene.Root.Q<Label>("detail-name"));
            scene.RestoreArtwork();
            if (useReader)
                reader.ActivateRetry(retry);
            else
                SendTap(retry, retry.worldBound.center, () =>
                    Assert.That(LeafFocus(grid), Is.SameAs(retry), "Focus must leave the grid for the retry action."));
            yield return WaitForCollection(() => detail.State == AsyncCardImageState.Ready &&
                thumbnail.State == AsyncCardImageState.Ready, "Detail retry must repair the original thumbnail.");
            Assert.That(detail.Printing.Id, Is.EqualTo(JapaneseShortCollection.PrintingId));
            Assert.That(detail.RetryVisible, Is.False);
            if (useReader)
                reader.ObserveNextReturn();
            else
            {
                Assert.That(LeafFocus(grid), Is.Not.SameAs(tile));
                TestContext.WriteLine($"Sheet saved focus: {GetPrivateField(sheet, "previousFocus")}");
            }
            Assert.That(controller.GetComponent<SystemBackNavigation>().HandleBack(), Is.True);
            yield return WaitForCollection(() => !sheet.IsVisible && !MobileAccessibilityGeometry.IsVisible(sheet.Root),
                "System back must dismiss the details sheet.");
            if (!useReader)
            {
                float deadline = Time.realtimeSinceStartup + 6f;
                while (LeafFocus(grid) != tile && Time.realtimeSinceStartup < deadline)
                    yield return null;
            }
            yield return null;

            // Observe the returned focus without selecting, scrolling or focusing an item in the test.
            VisualElement returned = useReader ? reader.ReturnedCard(grid) : LeafFocus(grid);
            Assert.That(returned, Is.SameAs(tile),
                $"System back must restore the same cell. Reader={useReader}, public focus={grid.panel.focusController.focusedElement}");
            Assert.That(grid.Contains(returned), Is.True);
            Assert.That(GetProperty(controller, "DetailPrintingId"), Is.Null);
            AsyncCardImageView repaired = TileImage(returned);
            Assert.That(repaired, Is.SameAs(thumbnail));
            Assert.That(returned.Q("async-card-image"), Is.SameAs(repaired.Element));
            Assert.That(repaired.State, Is.EqualTo(AsyncCardImageState.Ready));
            Assert.That(repaired.Printing.Id, Is.EqualTo(JapaneseShortCollection.PrintingId));
            Assert.That(grid.Q<ScrollView>().contentViewport.worldBound.Contains(name.worldBound.center), Is.True);
            AssertCollectionHit(returned, name);
            scene.AssertShortLayout(name);
            if (useReader)
                reader.ReactivateReturnedCard();
            else
                SendTap(returned, name.worldBound.center);
            yield return WaitForCollection(() => sheet.IsVisible && detail.State == AsyncCardImageState.Ready,
                "The focused cell must reopen with its recovered art.");
            scene.AssertShortLayout(scene.Root.Q<Label>("detail-name"));
            Assert.That(GetProperty(controller, "DetailPrintingId"), Is.EqualTo(JapaneseShortCollection.PrintingId));
            Assert.That(detail.Printing.Id, Is.EqualTo(JapaneseShortCollection.PrintingId));
            Assert.That(scene.Root.Q<Label>("detail-metadata").text, Does.Contain("#094"));
            Assert.That((int)GetProperty(controller, "OwnedCardCount"), Is.Zero);
        }

        [UnityTest]
        public IEnumerator FilteredSummary_CountsEachPrintingOnceAndRefreshesAfterMarkSeen()
        {
            Type type = FindControllerType();
            PropertyInfo catalogOverride = StaticProperty(type, "CatalogOverride");
            PropertyInfo storeOverride = StaticProperty(type, "CollectionProgressStoreOverride");
            object oldCatalog = catalogOverride.GetValue(null);
            object oldStore = storeOverride.GetValue(null);
            var progress = new MemoryCollectionProgressStore();
            progress.Set("home-printing-001", 3, true);
            progress.Set("home-printing-002", 1, false);
            try
            {
                catalogOverride.SetValue(null, HomePlayModeTests.FixtureCatalog());
                storeOverride.SetValue(null, progress);
                HomeSceneRequest.Clear();
                yield return SceneManager.LoadSceneAsync("004_CollectionScene", LoadSceneMode.Single);
                Component controller = FindController(type);
                yield return WaitUntilReady(controller);
                Invoke(controller, "OpenSet", "home-set");
                VisualElement root = controller.GetComponent<UIDocument>().rootVisualElement;
                Label summary = root.Q<Label>("card-count");
                TextField search = root.Q<TextField>("card-search");

                // No matching rows means only the full-set summary needs progress reads.
                search.value = "no-card-matches-this";
                int before = progress.ReadCount;
                Invoke(controller, "SetNewOnlyFilter", true);
                Assert.That(progress.ReadCount - before, Is.EqualTo(3));
                Assert.That(summary.text, Is.EqualTo(CardUiText.Format("collection.summary.filtered", 0, 2, 3, 1)));

                search.value = string.Empty;
                Invoke(controller, "SetOwnedOnlyFilter", true);
                Assert.That(summary.text, Is.EqualTo(CardUiText.Format("collection.summary.filtered", 1, 2, 3, 1)));
                Invoke(controller, "ShowPrintingDetails", "home-printing-001");
                yield return null;
                Assert.That(summary.text, Is.EqualTo(CardUiText.Format("collection.summary.filtered", 0, 2, 3, 0)));
                Assert.That(GetProperty(controller, "DetailPrintingId"), Is.EqualTo("home-printing-001"));
            }
            finally
            {
                storeOverride.SetValue(null, oldStore);
                catalogOverride.SetValue(null, oldCatalog);
            }
        }

        [UnityTest]
        public IEnumerator CollectionScene_UsesSafeVirtualizedGridAndRealTouchActions()
        {
            Type controllerType = FindControllerType();
            var progressStore = new MemoryCollectionProgressStore();
            PropertyInfo storeOverride = StaticProperty(controllerType, "CollectionProgressStoreOverride");
            PropertyInfo sceneOverride = StaticProperty(controllerType, "SceneLoaderOverride");
            object originalStoreOverride = storeOverride.GetValue(null);
            object originalSceneOverride = sceneOverride.GetValue(null);
            storeOverride.SetValue(null, progressStore);
            var routedScenes = new List<string>();
            sceneOverride.SetValue(null, (Action<string>)(scene => routedScenes.Add(scene)));
            string originalUiLanguage = null;
            CoreNeutralSceneCapture visualCapture = null;
            bool originalReduceMotion = UIFeedbackService.ReduceMotion;
            bool originalHaptics = UIFeedbackService.HapticsEnabled;
            bool originalSound = UIFeedbackService.SoundEnabled;
            float originalAnimationSpeed = UIFeedbackService.AnimationSpeed;
            UIFeedbackService.Configure(true, false, 1f, false);
            try
            {
                yield return SceneManager.LoadSceneAsync("004_CollectionScene", LoadSceneMode.Single);
                Component controller = FindController(controllerType);
                yield return WaitUntilReady(controller);
                UIDocument document = controller.GetComponent<UIDocument>();
                VisualElement documentRoot = document.rootVisualElement;
                originalUiLanguage = ApplicationServices.Languages.UiLanguageId;

                Assert.That(documentRoot.Q<VisualElement>("safe-area")
                    .ClassListContains("safe-area-bound"), Is.True);
                AssertCollectionNavigation(documentRoot);
                var pokedex = UnityEngine.Object.FindFirstObjectByType<PokemonPokedexController>();
                Assert.That(pokedex, Is.Not.Null);
                SendTap(documentRoot.Q<VisualElement>("nav-pokedex"));
                Assert.That(pokedex.IsOpen, Is.True);
                Assert.That(routedScenes, Is.Empty);
                UIDocument pokedexDocument = pokedex.GetComponent<UIDocument>();
                SendTap(pokedexDocument.rootVisualElement.Q<VisualElement>("nav-collection"));
                Assert.That(pokedex.IsOpen, Is.False);
                ListView setList = documentRoot.Q<ListView>("set-list");
                ListView cardList = documentRoot.Q<ListView>("card-list");
                Assert.That(setList.virtualizationMethod, Is.EqualTo(CollectionVirtualizationMethod.DynamicHeight));
                Assert.That(cardList.virtualizationMethod, Is.EqualTo(CollectionVirtualizationMethod.DynamicHeight));

                var viewport = new VisualElement { name = "collection-contract-viewport" };
                viewport.style.position = Position.Relative;
                viewport.style.width = 720f;
                viewport.style.height = 1600f;
                VisualElement host = documentRoot.Q<VisualElement>("collection-browser");
                VisualElement pageRoot = host.Q<VisualElement>("collection-page-shell");
                documentRoot.Clear();
                documentRoot.Add(viewport);
                viewport.Add(host);
                object pageShell = GetPrivateField(controller, "mobilePageShell");
                var safeBinding = GetPrivateField(pageShell, "safeAreaBinding") as UiToolkitSafeAreaBinding;
                Assert.That(safeBinding, Is.Not.Null);
                safeBinding.Suspend();
                VisualElement safeArea = pageRoot.Q<VisualElement>("safe-area");
                safeArea.AddToClassList("mobile-layout--compact");
                safeArea.style.paddingLeft = 48f;
                safeArea.style.paddingTop = 60f;
                safeArea.style.paddingRight = 12f;
                safeArea.style.paddingBottom = 84f;
                visualCapture = CoreNeutralSceneCapture.BeginForFixedViewport(document, viewport,
                    "CollectionScene_UsesSafeVirtualizedGridAndRealTouchActions; installed local catalog/art; MemoryCollectionProgressStore");
                yield return null;
                yield return null;

                Rect safeContent = InsetRect(safeArea.worldBound, safeArea.resolvedStyle);
                Assert.That((Color32)pageRoot.resolvedStyle.backgroundColor,
                    Is.EqualTo(new Color32(242, 247, 248, 255)));
                AssertContained(safeContent, pageRoot.Q<VisualElement>("mobile-top-bar").worldBound, "top bar");
                AssertContained(safeContent,
                    pageRoot.Q<VisualElement>("mobile-bottom-navigation").worldBound,
                    "bottom navigation");
                foreach (string destination in new[] { "home", "collection", "pokedex" })
                {
                    VisualElement nav = pageRoot.Q<VisualElement>("nav-" + destination);
                    Assert.That(nav.worldBound.height, Is.GreaterThanOrEqualTo(48f), destination);
                    AssertContained(safeContent, nav.worldBound, destination);
                }
                VisualElement settings = pageRoot.Q<VisualElement>("nav-settings");
                VisualElement topBar = pageRoot.Q<VisualElement>("mobile-top-bar");
                Assert.That(topBar.Contains(settings), Is.True, "Settings belongs to the persistent top bar.");
                Assert.That(pageRoot.Q<VisualElement>("mobile-bottom-navigation").Contains(settings), Is.False);
                Assert.That(settings.worldBound.width, Is.GreaterThanOrEqualTo(48f));
                Assert.That(settings.worldBound.height, Is.GreaterThanOrEqualTo(48f));
                AssertContained(topBar.worldBound, settings.worldBound, "top-bar settings");
                VisualElement content = pageRoot.Q<VisualElement>("nav-content");
                Assert.That(content.worldBound.height, Is.GreaterThanOrEqualTo(48f));
                AssertContained(safeContent, content.worldBound, "page content entry");

                ApplicationServices.Languages.SelectUiLanguage("ja");
                float deadline = Time.realtimeSinceStartup + 3f;
                while (pageRoot.Q<Label>("collection-title").text != "カードコレクション" &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(pageRoot.Q<Label>("collection-title").text, Is.EqualTo("カードコレクション"));
                Assert.That(pageRoot.Q<TextField>("card-search").label, Is.EqualTo("名前またはカード番号を検索"));
                Assert.That(pageRoot.Q<DropdownField>("card-sort").label, Is.EqualTo("並び順"));

                if (!pageRoot.Q("collection-empty-album").ClassListContains("is-hidden"))
                {
                    SendTap(pageRoot.Q("collection-empty-album-browse"));
                    yield return null;
                }
                deadline = Time.realtimeSinceStartup + 3f;
                while (setList.Q<VisualElement>(className: "set-row") == null && Time.realtimeSinceStartup < deadline)
                    yield return null;
                VisualElement setAction = setList.Q<VisualElement>(className: "set-row");
                Assert.That(setAction, Is.Not.Null);
                SendTap(setAction);
                yield return null;
                Assert.That((int)GetProperty(controller, "CurrentCardCount"), Is.GreaterThan(0));

                var cardsBySet = (Dictionary<string, List<PrintingDefinition>>)GetPrivateField(
                    controller,
                    "cardsBySet");
                string populatedSet = cardsBySet
                    .OrderByDescending(pair => pair.Value.Count)
                    .First(pair => pair.Value.Count > 2)
                    .Key;
                Invoke(controller, "OpenSet", populatedSet);
                yield return null;
                yield return null;

                var visibleCards = ((IEnumerable<PrintingDefinition>)GetPrivateField(controller, "cards")).ToArray();
                progressStore.Set(visibleCards[0].Id, 2, true);
                progressStore.Set(visibleCards[1].Id, 1, false);
                Invoke(controller, "RefreshCollectionProgress");
                yield return null;
                Assert.That(cardList.itemsSource.Count, Is.EqualTo((visibleCards.Length + 1) / 2));
                VisualElement[] visibleTiles = cardList.Query<VisualElement>(className: "card-tile").ToList()
                    .Where(tile => tile.resolvedStyle.display == DisplayStyle.Flex &&
                                   tile.worldBound.width > 0f && tile.worldBound.height > 0f)
                    .Take(2)
                    .ToArray();
                Assert.That(visibleTiles.Length, Is.EqualTo(2));
                foreach (VisualElement tile in visibleTiles)
                {
                    Assert.That(tile.worldBound.xMin, Is.GreaterThanOrEqualTo(safeContent.xMin - 1f),
                        "Each virtualized column must stay inside the asymmetric Safe Area horizontally.");
                    Assert.That(tile.worldBound.xMax, Is.LessThanOrEqualTo(safeContent.xMax + 1f),
                        "Each virtualized column must stay inside the asymmetric Safe Area horizontally.");
                }
                VisualElement firstTile = visibleTiles[0];
                Assert.That(firstTile, Is.Not.Null);
                Assert.That(firstTile.worldBound.height, Is.GreaterThanOrEqualTo(48f));
                Label firstTileName = firstTile.Q<Label>(className: "card-tile__name");
                if (visualCapture != null)
                    yield return visualCapture.Capture("collection-grid", "Real virtualized grid; most populated installed set; first two cards owned only in memory",
                        cardList);
                // Capture waits for async art; virtualization may recycle the previous row meanwhile.
                firstTile = cardList.Query<VisualElement>(className: "card-tile").ToList()
                    .First(tile => tile.resolvedStyle.display == DisplayStyle.Flex && tile.worldBound.height > 0f &&
                        (CardTileData(tile)?.GetType().GetField("Printing")?.GetValue(CardTileData(tile)) as PrintingDefinition)?.Id == visibleCards[0].Id);
                firstTileName = firstTile.Q<Label>(className: "card-tile__name");
                Assert.That(cardList.Q<ScrollView>().contentViewport.worldBound.Contains(firstTileName.worldBound.center), Is.True,
                    $"viewport={cardList.Q<ScrollView>().contentViewport.worldBound}; name={firstTileName.worldBound}; " +
                    $"list={cardList.worldBound}; styleHeight={cardList.style.height}; layoutY={cardList.layout.y}; " +
                    $"innerOffset={cardList.Q<ScrollView>().scrollOffset}; " +
                    $"outerOffset={document.rootVisualElement.Q<ScrollView>("card-page")?.scrollOffset}; " +
                    $"root={document.rootVisualElement.worldBound}");
                VisualElement pickedTile = firstTile.panel.Pick(firstTileName.worldBound.center);
                Assert.That(pickedTile == firstTile || firstTile.Contains(pickedTile), Is.True,
                    "The visible card name must be reachable in the rendered grid.");
                Assert.That(pickedTile?.name, Is.Not.EqualTo("card-image-retry"));
                SendTap(firstTile, firstTileName.worldBound.center, () =>
                    Assert.That(firstTileName.ClassListContains("is-pressed"), Is.True,
                        "The visible card name must own pressed feedback."));
                Assert.That(firstTileName.ClassListContains("is-pressed"), Is.False);
                yield return null;
                var detailSheet = GetPrivateField(controller, "detailSheet") as MobileSheetPresenter;
                Assert.That(detailSheet, Is.Not.Null);
                Assert.That(detailSheet.IsVisible, Is.True);
                Assert.That(progressStore.GetProgress(visibleCards[0].Id).IsNew, Is.False);

                var detailSafeBinding = GetPrivateField(detailSheet, "safeAreaBinding") as UiToolkitSafeAreaBinding;
                Assert.That(detailSafeBinding, Is.Not.Null);
                detailSafeBinding.Suspend();
                VisualElement detailSafeArea = pageRoot.Q<VisualElement>("collection-details-panel")
                    .Q<VisualElement>("sheet-safe-area");
                detailSafeArea.AddToClassList("mobile-layout--compact");
                detailSafeArea.style.paddingLeft = 48f;
                detailSafeArea.style.paddingTop = 60f;
                detailSafeArea.style.paddingRight = 12f;
                detailSafeArea.style.paddingBottom = 84f;
                yield return null;
                yield return null;
                Rect detailSafeContent = InsetRect(detailSafeArea.worldBound, detailSafeArea.resolvedStyle);
                VisualElement detailPanel = pageRoot.Q<VisualElement>("collection-details-panel")
                    .Q<VisualElement>("sheet-panel");
                AssertContained(detailSafeContent, detailPanel.worldBound, "collection detail panel");
                VisualElement close = pageRoot.Q<VisualElement>("details-close-button");
                Assert.That(close.worldBound.height, Is.GreaterThanOrEqualTo(48f));
                AssertContained(detailPanel.worldBound, close.worldBound, "detail close action");
                if (visualCapture != null)
                {
                    var detailArt = GetPrivateField(controller, "detailImage") as AsyncCardImageView;
                    Assert.That(detailArt, Is.Not.Null);
                    float imageDeadline = Time.realtimeSinceStartup + 5f;
                    while (detailArt.State == AsyncCardImageState.Loading && Time.realtimeSinceStartup < imageDeadline)
                        yield return null;
                    if (detailArt.State == AsyncCardImageState.Failed)
                    {
                        Assert.That(detailArt.RetryVisible, Is.True);
                        Assert.That(detailArt.StatusText, Is.Not.Empty);
                        yield return visualCapture.Capture("collection-detail-missing-art",
                            "Real detail sheet; local catalog present but selected art failed; visible retry is not ready-art acceptance",
                            detailPanel);
                    }
                    else
                    {
                        yield return visualCapture.Capture("collection-detail", "Real detail sheet opened by tapping the first installed card; owned count=2 in memory",
                            detailPanel, detailArt);
                    }
                }
                SendTap(close);
                yield return null;
                Assert.That(detailSheet.IsVisible, Is.False);

                if (visualCapture != null)
                {
                    // Use the catalog's own installed file and integrity hash. No generated card
                    // art, alternate image source, network download, or inventory write is allowed.
                    string localRoot = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,
                        "../LocalContent/Imports"));
                    PrintingDefinition localPrinting = ApplicationServices.Catalog.Catalog.Printings.Values
                        .Where(printing => printing.Identity.LanguageId == "en" &&
                            !string.IsNullOrWhiteSpace(printing.ImageRelativePath) &&
                            printing.ImageRelativePath.Replace('\\', '/').StartsWith("en/base1/", StringComparison.Ordinal))
                        .OrderBy(printing => printing.Id, StringComparer.Ordinal)
                        .FirstOrDefault(printing => File.Exists(Path.Combine(localRoot, printing.ImageRelativePath)));
                    Assert.That(localPrinting, Is.Not.Null,
                        "Ready-art capture requires an existing catalog-referenced en/base1 image under LocalContent/Imports.");
                    var productionCache = GetPrivateField(controller, "textureCache") as ICardTextureCache;
                    Assert.That(productionCache, Is.Not.Null);
                    var probe = productionCache.LoadAsync(localPrinting);
                    float probeDeadline = Time.realtimeSinceStartup + 5f;
                    while (!probe.IsCompleted && Time.realtimeSinceStartup < probeDeadline)
                        yield return null;
                    Assert.That(probe.IsCompleted, Is.True, "Production image-cache probe timed out: " + localPrinting.Id);
                    using (CardTextureLoadResult result = probe.GetAwaiter().GetResult())
                    {
                        Assert.That(result.Succeeded, Is.True,
                            "Production image-cache failure; printing=" + localPrinting.Id +
                            "; path=" + localPrinting.ImageRelativePath + "; hash=" + localPrinting.ImageSha256 +
                            "; source=" + ApplicationServices.Images.GetType().FullName +
                            "; status=" + result.Status + "; error=" + result.ErrorMessage);
                    }
                    Assert.That((bool)controllerType.GetMethod("ShowPrintingDetails")
                        .Invoke(controller, new object[] { localPrinting.Id }), Is.True);
                    yield return null;
                    var readyArt = GetPrivateField(controller, "detailImage") as AsyncCardImageView;
                    Assert.That(readyArt, Is.Not.Null);
                    yield return visualCapture.Capture("collection-detail-ready-art",
                        "Real detail sheet; printing=" + localPrinting.Id + "; catalog image=" +
                        localPrinting.ImageRelativePath + "; SHA-256=" + localPrinting.ImageSha256 +
                        "; existing local content; progress store is memory-only", detailPanel, readyArt);
                    Assert.That(GetProperty(controller, "DetailPrintingId"), Is.EqualTo(localPrinting.Id));
                    Assert.That(readyArt.RetryVisible, Is.False);
                    var detailScroll = pageRoot.Q<ScrollView>("detail-content");
                    Assert.That(detailScroll, Is.Not.Null);
                    Assert.That(readyArt.Element.worldBound.center.x,
                        Is.EqualTo(detailScroll.contentViewport.worldBound.center.x).Within(2f),
                        "The loaded card must be horizontally centered in the detail viewport.");
                    SendTap(close);
                    yield return null;
                    Assert.That(detailSheet.IsVisible, Is.False);
                    Assert.That(readyArt.State, Is.EqualTo(AsyncCardImageState.Empty),
                        "Closing the detail must release the image lease and clear its binding.");
                }

                SendTap(pageRoot.Q<VisualElement>("open-filters-button"));
                yield return null;
                var filterSheet = GetPrivateField(controller, "filterSheet") as MobileSheetPresenter;
                Assert.That(filterSheet, Is.Not.Null);
                Assert.That(filterSheet.IsVisible, Is.True);
                var filterSafeBinding = GetPrivateField(filterSheet, "safeAreaBinding") as UiToolkitSafeAreaBinding;
                Assert.That(filterSafeBinding, Is.Not.Null);
                filterSafeBinding.Suspend();
                VisualElement filterSafeArea = pageRoot.Q<VisualElement>("collection-filter-sheet")
                    .Q<VisualElement>("sheet-safe-area");
                filterSafeArea.style.paddingLeft = 48f;
                filterSafeArea.style.paddingTop = 60f;
                filterSafeArea.style.paddingRight = 12f;
                filterSafeArea.style.paddingBottom = 84f;
                yield return null;
                Rect filterSafeContent = InsetRect(filterSafeArea.worldBound, filterSafeArea.resolvedStyle);
                VisualElement filterPanel = pageRoot.Q<VisualElement>("collection-filter-sheet")
                    .Q<VisualElement>("sheet-panel");
                AssertContained(filterSafeContent, filterPanel.worldBound, "collection filter panel");
                var search = pageRoot.Q<TextField>("card-search");
                var searchInput = search.Q(className: TextField.inputUssClassName) ?? search;
                searchInput.Focus();
                yield return null;
                MethodInfo applyKeyboardOcclusion = filterSheet.GetType().GetMethod(
                    "ApplyKeyboardOcclusion", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(applyKeyboardOcclusion, Is.Not.Null);
                Rect originalKeyboardArea = filterSafeArea.worldBound;
                const float startingOcclusion = 0.78f;
                applyKeyboardOcclusion.Invoke(filterSheet, new object[] { startingOcclusion });
                yield return null;
                yield return null;
                ScrollView filterScroll = filterSheet.Scroll;
                float keyboardTopBeforeResize = originalKeyboardArea.yMax - filterSheet.Root.worldBound.height * startingOcclusion;
                string layout = $"root={filterSheet.Root.worldBound}; original={originalKeyboardArea}; " +
                    $"safe={filterSafeArea.worldBound}; panel={filterPanel.worldBound}; viewport={filterScroll.contentViewport.worldBound}; " +
                    $"content={filterScroll.contentContainer.worldBound}; bottom={filterSafeArea.style.bottom}; " +
                    $"scrollLimit={filterScroll.verticalScroller.highValue}";
                Assert.That(filterSafeArea.worldBound.yMax, Is.EqualTo(keyboardTopBeforeResize).Within(2f), layout);
                filterScroll.verticalScroller.value = filterScroll.verticalScroller.highValue;
                yield return null;
                Assert.That(search.worldBound.yMin, Is.LessThan(filterScroll.contentViewport.worldBound.yMin),
                    $"The test must scroll the focused search field offscreen before the viewport changes. {layout}; " +
                    $"scrollOffset={filterScroll.scrollOffset}; search={search.worldBound}");

                const float coveredFraction = 0.70f;
                applyKeyboardOcclusion.Invoke(filterSheet, new object[] { coveredFraction });
                yield return null;
                yield return null;
                float keyboardTop = originalKeyboardArea.yMax - filterSheet.Root.worldBound.height * coveredFraction;
                Assert.That(filterPanel.worldBound.yMax, Is.LessThanOrEqualTo(keyboardTop + 1f));
                Assert.That(filterScroll.verticalScroller.highValue, Is.GreaterThan(0f),
                    "The shortened filter sheet must still be scrollable.");
                AssertContained(filterScroll.contentViewport.worldBound, search.worldBound,
                    "focused search field above the keyboard");
                var focused = pageRoot.panel.focusController.focusedElement as VisualElement;
                Assert.That(focused == search || (focused != null && search.Contains(focused)), Is.True,
                    "The inset must preserve the existing text focus.");
                applyKeyboardOcclusion.Invoke(filterSheet, new object[] { 0f });
                yield return null;
                yield return null;
                Assert.That(filterSafeArea.worldBound.yMax, Is.EqualTo(originalKeyboardArea.yMax).Within(1f));

                VisualElement owned = pageRoot.Q<VisualElement>("owned-only-button");
                SendTap(owned);
                yield return null;
                Assert.That((int)GetProperty(controller, "CurrentCardCount"), Is.EqualTo(2));
                SendTap(pageRoot.Q<VisualElement>("clear-filters-button"));
                yield return null;
                Assert.That((int)GetProperty(controller, "CurrentCardCount"), Is.GreaterThan(2));
                SendTap(pageRoot.Q<VisualElement>("close-filters-button"));
                yield return null;
                Assert.That(filterSheet.IsVisible, Is.False);

                SendTap(pageRoot.Q<VisualElement>("open-filters-button"));
                const string noMatch = "no-card-matching-this-query-490321";
                search.value = noMatch;
                float filterDeadline = Time.realtimeSinceStartup + 3f;
                while ((int)GetProperty(controller, "CurrentCardCount") != 0 && Time.realtimeSinceStartup < filterDeadline)
                    yield return null;
                Assert.That((int)GetProperty(controller, "CurrentCardCount"), Is.Zero);
                SendTap(pageRoot.Q<VisualElement>("close-filters-button"));
                yield return null;
                yield return null;
                VisualElement emptyPanel = pageRoot.Q<VisualElement>("filter-empty-panel");
                Assert.That(emptyPanel.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(cardList.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Assert.That(emptyPanel.Q<Label>("filter-empty-context").text, Is.EqualTo(noMatch));
                Assert.That(emptyPanel.Q<Label>("filter-empty-body").text, Is.EqualTo("コレクションはそのまま保存されています。"));
                ScrollView collectionScroll = pageRoot.Q<ScrollView>("card-page");
                VisualElement adjust = emptyPanel.Q<VisualElement>("empty-adjust-filters-button");
                collectionScroll.ScrollTo(adjust);
                yield return null;
                Assert.That(adjust.worldBound.height, Is.GreaterThanOrEqualTo(48f));
                SendTap(adjust);
                yield return null;
                Assert.That(filterSheet.IsVisible, Is.True);
                Assert.That(search.value, Is.EqualTo(noMatch));
                SendTap(pageRoot.Q<VisualElement>("close-filters-button"));
                yield return null;
                VisualElement clear = emptyPanel.Q<VisualElement>("empty-clear-filters-button");
                collectionScroll.ScrollTo(clear);
                yield return null;
                Assert.That(clear.worldBound.height, Is.GreaterThanOrEqualTo(48f));
                SendTap(clear);
                yield return null;
                yield return null;
                Assert.That(emptyPanel.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Assert.That(cardList.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(search.value, Is.Empty);
                Assert.That((int)GetProperty(controller, "CurrentCardCount"), Is.EqualTo(visibleCards.Length));
                Assert.That(progressStore.GetProgress(visibleCards[0].Id).OwnedCount, Is.EqualTo(2));

                SendTap(pageRoot.Q<VisualElement>("nav-collection"));
                Assert.That(routedScenes, Is.Empty);
                SendTap(pageRoot.Q<VisualElement>("nav-content"));
                SendTap(pageRoot.Q<VisualElement>("nav-settings"));
                yield return null;
                Assert.That(routedScenes, Is.EqualTo(new[] { "006_ContentScene" }));
                Assert.That((bool)GetProperty(controller, "NavigationPending"), Is.True);
                VisualElement pendingTile = cardList.Query<VisualElement>(className: "card-tile").ToList()
                    .First(tile => tile.resolvedStyle.display == DisplayStyle.Flex);
                Assert.That(pendingTile.Q<Label>(className: "card-tile__name")
                    .ClassListContains("is-disabled"), Is.True,
                    "Navigation pending must leave visible disabled feedback on the card name.");
            }
            finally
            {
                visualCapture?.Dispose();
                if (!string.IsNullOrWhiteSpace(originalUiLanguage) && ApplicationServices.IsConfigured)
                    ApplicationServices.Languages.SelectUiLanguage(originalUiLanguage);
                storeOverride.SetValue(null, originalStoreOverride);
                sceneOverride.SetValue(null, originalSceneOverride);
                UIFeedbackService.Configure(
                    originalReduceMotion,
                    originalHaptics,
                    originalAnimationSpeed,
                    originalSound);
            }
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator DefaultStore_MoveFailureKeepsNewBadgeUntilRetry()
        {
            Type controllerType = FindControllerType();
            PropertyInfo catalogOverride = StaticProperty(controllerType, "CatalogOverride");
            object previousCatalog = catalogOverride.GetValue(null);
            using (var save = new IsolatedPlayerSave())
            {
                save.Initialize();
                try
                {
                    catalogOverride.SetValue(null, BuildCardLanguageCatalog());
                    yield return SceneManager.LoadSceneAsync("004_CollectionScene", LoadSceneMode.Single);
                    Component controller = FindController(controllerType);
                    yield return WaitUntilReady(controller);
                    var root = controller.GetComponent<UIDocument>().rootVisualElement;
                    Label badge = root.Q<Label>("detail-new-badge");
                    string before = save.InventorySnapshot;
                    byte[] oldSave = File.ReadAllBytes(save.SavePath);
                    Directory.CreateDirectory(save.SavePath + ".backup");
                    Invoke(controller, "ShowPrintingDetails", "card-025-en");
                    Assert.That(root.Q<Label>("browser-status").ClassListContains("is-error"), Is.True);
                    yield return null;
                    Assert.That(badge.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                    Assert.That(save.InventorySnapshot, Is.EqualTo(before));
                    Assert.That(File.ReadAllBytes(save.SavePath), Is.EqualTo(oldSave));
                    Directory.Delete(save.SavePath + ".backup");
                    save.VerifyReload(0);

                    Invoke(controller, "ShowPrintingDetails", "card-025-en");
                    yield return null;
                    Assert.That(badge.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                    Invoke(controller, "ShowPrintingDetails", "card-025-en");
                    Assert.That(save.InventoryField<HashSet<string>>("UnseenPrintings"), Is.Empty);
                    Assert.That(save.InventoryField<Dictionary<string, int>>("Cards")["card-025-en"], Is.EqualTo(2));
                    save.VerifyReload(1);
                }
                finally
                {
                    catalogOverride.SetValue(null, previousCatalog);
                }
            }
        }
#endif

        [UnityTest]
        public IEnumerator DetailLanguageActions_SwitchOnlyInstalledPrintingWithoutChangingGlobalLanguages()
        {
            Type controllerType = FindControllerType();
            PropertyInfo catalogOverride = StaticProperty(controllerType, "CatalogOverride");
            PropertyInfo storeOverride = StaticProperty(controllerType, "CollectionProgressStoreOverride");
            PropertyInfo sceneOverride = StaticProperty(controllerType, "SceneLoaderOverride");
            object previousLoader = sceneOverride.GetValue(null);
            string previousReturn = ContentReturnNavigation.PeekOrDefault(null);
            UniversalCatalog testCatalog = BuildCardLanguageCatalog();
            var progressStore = new MemoryCollectionProgressStore();
            progressStore.Set("card-025-en", 2, false);
            progressStore.Set("card-025-ja", 5, false);
            catalogOverride.SetValue(null, testCatalog);
            storeOverride.SetValue(null, progressStore);
            string originalUiLanguage = null;
            string originalCardLanguage = null;
            bool originalReduceMotion = UIFeedbackService.ReduceMotion;
            bool originalHaptics = UIFeedbackService.HapticsEnabled;
            bool originalSound = UIFeedbackService.SoundEnabled;
            float originalAnimationSpeed = UIFeedbackService.AnimationSpeed;
            var cues = new List<FeedbackCue>();
            UIFeedbackService.FeedbackPlayed += cues.Add;
            UIFeedbackService.Configure(true, false, 1f, false);
            try
            {
                yield return SceneManager.LoadSceneAsync("004_CollectionScene", LoadSceneMode.Single);
                Component controller = FindController(controllerType);
                yield return WaitUntilReady(controller);
                originalUiLanguage = ApplicationServices.Languages.UiLanguageId;
                originalCardLanguage = ApplicationServices.Languages.RequestedContentLanguageId;
                ApplicationServices.Languages.SelectContentLanguage("en", testCatalog);
                yield return null;
                UIDocument document = controller.GetComponent<UIDocument>();
                Assert.That(((IEnumerable<SetDefinition>)GetPrivateField(controller, "sets"))
                    .Select(set => set.Id), Is.EqualTo(new[] { "language-set" }),
                    "The current card language must exclude sets with no matching installed printings.");
                Invoke(controller, "OpenSet", "language-set");
                yield return null;
                yield return null;
                Assert.That(((IEnumerable<PrintingDefinition>)GetPrivateField(controller, "cards"))
                    .Select(card => card.Identity.CardNumber), Is.EqualTo(new[] { "001", "002", "010", "025" }));
                DropdownField sort = document.rootVisualElement.Q<DropdownField>("card-sort");
                sort.index = 1;
                yield return null;
                Assert.That(((IEnumerable<PrintingDefinition>)GetPrivateField(controller, "cards"))
                    .Select(card => card.Id), Is.EqualTo(new[]
                    {
                        "card-025-en", "trainer-001-en", "trainer-002-en", "trainer-010-en"
                    }));

                VisualElement retryAction = null;
                ScrollView retryScroll = document.rootVisualElement.Q<ListView>("card-list").Q<ScrollView>();
                float retryDeadline = Time.realtimeSinceStartup + 3f;
                while (Time.realtimeSinceStartup < retryDeadline)
                {
                    retryAction = document.rootVisualElement.Query<VisualElement>("card-image-retry").ToList()
                        .FirstOrDefault(action => action.resolvedStyle.display == DisplayStyle.Flex &&
                            action.worldBound.width > 0f && action.worldBound.height > 0f &&
                            !float.IsNaN(action.worldBound.center.x) && !float.IsNaN(action.worldBound.center.y) &&
                            retryScroll.contentViewport.worldBound.Contains(action.worldBound.center) &&
                            action.panel != null &&
                            (action.panel.Pick(action.worldBound.center) == action ||
                             action.Contains(action.panel.Pick(action.worldBound.center))));
                    if (retryAction != null)
                        break;
                    VisualElement clippedRetry = retryScroll.Query<VisualElement>("card-image-retry").ToList()
                        .FirstOrDefault(action => action.resolvedStyle.display == DisplayStyle.Flex &&
                            action.worldBound.width > 0f && action.worldBound.height > 0f);
                    if (clippedRetry != null)
                        retryScroll.ScrollTo(clippedRetry);
                    yield return null;
                }
                Assert.That(retryAction, Is.Not.Null, "Retry must have a laid-out, pickable target after sorting/rebinding. " +
                    $"viewport={retryScroll.contentViewport.worldBound} offset={retryScroll.scrollOffset} " +
                    string.Join("; ", document.rootVisualElement.Query<VisualElement>("card-image-retry").ToList()
                        .Take(4).Select(action => $"bounds={action.worldBound} display={action.resolvedStyle.display} " +
                            $"picked={action.panel?.Pick(action.worldBound.center)?.name} root={document.rootVisualElement.worldBound}")));
                VisualElement navigation = document.rootVisualElement.Q<VisualElement>("mobile-bottom-navigation");
                Assert.That(retryScroll.contentViewport.worldBound.yMax,
                    Is.LessThanOrEqualTo(navigation.worldBound.yMin + 1f),
                    "The actual scroll viewport must shrink above navigation on a short Editor/landscape screen.");
                var detailSheetBeforeRetry = GetPrivateField(controller, "detailSheet") as MobileSheetPresenter;
                cues.Clear();
                SendTap(retryAction, retryAction.worldBound.center, () =>
                    Assert.That(retryAction.Q<Label>().ClassListContains("is-pressed"), Is.True,
                        "The laid-out retry target must own pointer-down feedback."));
                yield return null;
                Assert.That(cues, Does.Contain(FeedbackCue.Confirm),
                    "The image retry action must receive the tap.");
                Assert.That(detailSheetBeforeRetry.IsVisible, Is.False,
                    "Retrying card art must not open the enclosing card detail action.");

                Assert.That((bool)controllerType.GetMethod("ShowPrintingDetails")
                    .Invoke(controller, new object[] { "card-025-en" }), Is.True);
                yield return null;

                var detailArt = (AsyncCardImageView)GetPrivateField(controller, "detailImage");
                Assert.That(detailArt.State, Is.EqualTo(AsyncCardImageState.Failed));
                MobileAccessibility.Refresh();
                var accessibility = (MobileAccessibilitySession)typeof(MobileAccessibility)
                    .GetField("session", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
                MobileAccessibilityNodeData[] detailNodes = accessibility.Model.Nodes.ToArray();
                const string detailScope = "collection/card-details/";
                int statusIndex = Array.FindIndex(detailNodes, node => node.Id == detailScope + "image-status");
                int retryIndex = Array.FindIndex(detailNodes, node => node.Id == detailScope + "image-retry");
                int manageIndex = Array.FindIndex(detailNodes, node => node.Id == detailScope + "image-manage");
                int closeIndex = Array.FindIndex(detailNodes, node => node.Id == detailScope + "close");
                Assert.That(statusIndex, Is.GreaterThanOrEqualTo(0));
                Assert.That(detailNodes[statusIndex].Label, Is.EqualTo(detailArt.StatusText));
                Assert.That(detailNodes[statusIndex].Role, Is.EqualTo(MobileAccessibilityRole.Text));
                Assert.That(retryIndex, Is.GreaterThan(statusIndex));
                Assert.That(manageIndex, Is.GreaterThan(retryIndex));
                Assert.That(closeIndex, Is.GreaterThan(manageIndex));
                Assert.That(detailNodes.Single(node => node.Id == detailScope + "image-progress-note").Label,
                    Is.EqualTo(CardUiText.Get("collection.detail.image_progress_preserved")));
                Assert.That(detailNodes[retryIndex].CanActivate, Is.True);
                cues.Clear();
                Assert.That(accessibility.TryActivate(detailScope + "image-retry"), Is.True);
                Assert.That(cues, Does.Contain(FeedbackCue.Confirm));
                Assert.That(GetProperty(controller, "DetailPrintingId"), Is.EqualTo("card-025-en"));

                VisualElement switcher = document.rootVisualElement.Q<VisualElement>("detail-language-switcher");
                VisualElement[] languageActions = switcher.Children().ToArray();
                Assert.That((bool)GetProperty(controller, "HasDetailLanguageSwitcher"), Is.True);
                Assert.That((int)GetProperty(controller, "DetailLanguageCount"), Is.EqualTo(3));
                Assert.That(languageActions.Select(action => action.Q<Label>().text),
                    Is.EqualTo(new[] { "中", "EN", "日" }));
                Assert.That(languageActions.All(action => action.worldBound.height >= 48f), Is.True);

                SendTap(document.rootVisualElement.Q<VisualElement>("detail-language-ja"));
                yield return null;
                Assert.That(GetProperty(controller, "DetailPrintingId"), Is.EqualTo("card-025-ja"));
                Assert.That(document.rootVisualElement.Q<Label>("detail-name").text, Is.EqualTo("ピカチュウ"));
                Assert.That(document.rootVisualElement.Q<Label>("detail-metadata").text, Does.Contain("日本語セット"));
                Assert.That(document.rootVisualElement.Q<Label>("detail-progress").text, Does.Contain("5"));
                Assert.That(document.rootVisualElement.Q<VisualElement>("detail-language-ja")
                    .ClassListContains("is-selected"), Is.True);
                Assert.That(ApplicationServices.Languages.UiLanguageId, Is.EqualTo(originalUiLanguage));
                Assert.That(ApplicationServices.Languages.RequestedContentLanguageId, Is.EqualTo("en"));
                Assert.That(ApplicationServices.Languages.ContentLanguage.ResolvedLanguageId, Is.EqualTo("en"));

                Assert.That((bool)controllerType.GetMethod("ShowPrintingDetails")
                    .Invoke(controller, new object[] { "trainer-001-en" }), Is.True);
                yield return null;
                Assert.That((bool)GetProperty(controller, "HasDetailLanguageSwitcher"), Is.False);
                Assert.That(switcher.childCount, Is.Zero);
                Assert.That(switcher.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                string routedScene = null;
                sceneOverride.SetValue(null, (Action<string>)(scene => routedScene = scene));
                Assert.That(accessibility.TryActivate(detailScope + "image-manage"), Is.True);
                Assert.That(routedScene, Is.EqualTo("006_ContentScene"));
                Assert.That(ContentReturnNavigation.PeekOrDefault(null), Is.EqualTo("004_CollectionScene"));
                Assert.That(progressStore.GetProgress("card-025-en").OwnedCount, Is.EqualTo(2));
                Assert.That(progressStore.GetProgress("card-025-ja").OwnedCount, Is.EqualTo(5));
            }
            finally
            {
                catalogOverride.SetValue(null, null);
                storeOverride.SetValue(null, null);
                sceneOverride.SetValue(null, previousLoader);
                ContentReturnNavigation.Clear();
                if (previousReturn != null) ContentReturnNavigation.RememberCurrentScene(previousReturn);
                UIFeedbackService.FeedbackPlayed -= cues.Add;
                if (ApplicationServices.IsConfigured)
                {
                    if (!string.IsNullOrWhiteSpace(originalUiLanguage))
                        ApplicationServices.Languages.SelectUiLanguage(originalUiLanguage);
                    UniversalCatalog installed = ApplicationServices.Catalog.EnsureLoaded().Catalog;
                    if (!string.IsNullOrWhiteSpace(originalCardLanguage))
                        ApplicationServices.Languages.SelectContentLanguage(originalCardLanguage, installed);
                }
                UIFeedbackService.Configure(
                    originalReduceMotion,
                    originalHaptics,
                    originalAnimationSpeed,
                    originalSound);
            }
        }

        // Unity 6000.0 retargets focusedElement to the ListView composite root. Observe the
        // actual leaf without calling Focus or treating the enclosing list as a matching tile.
        private static VisualElement LeafFocus(VisualElement grid)
        {
            var focus = grid.panel.focusController;
            MethodInfo leaf = focus.GetType().GetMethod("GetLeafFocusedElement",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(leaf, Is.Not.Null, "Recheck the UI Toolkit leaf-focus API for this Unity version.");
            return leaf.Invoke(focus, null) as VisualElement;
        }

        private sealed class CollectionReader : IDisposable
        {
            private static readonly FieldInfo SessionField = typeof(MobileAccessibility)
                .GetField("session", BindingFlags.Static | BindingFlags.NonPublic);
            private readonly MobileAccessibilitySession previous = (MobileAccessibilitySession)SessionField.GetValue(null);
            private readonly MobileAccessibilitySession session;
            private bool observingReturn;
            private string originId, returnedId;
            private AccessibilityNode returnedNode;

            public CollectionReader()
            {
                // The fixture renders into a texture. Project logical panel bounds into a detached
                // Unity hierarchy, never into the OS. The production scene registers all actions.
                session = new MobileAccessibilitySession(false, ProjectFrame);
                SessionField.SetValue(null, session);
            }

            private Rect ProjectFrame(VisualElement element)
            {
                // Native.Update receives the focus request only on the scope change. Observe it
                // during that first projection, before a later Refresh clears RequestedFocusId.
                if (observingReturn && session.Model.ActiveScopeId == "collection")
                {
                    returnedId = session.Model.RequestedFocusId;
                    observingReturn = false;
                }
                return element.worldBound;
            }

            public void ReadAndActivateSecondCard(VisualElement tile, string printingId)
            {
                session.Refresh();
                Assert.That(session.Native.IsPublished, Is.False);
                var cards = session.Model.Nodes.Where(node => node.ItemGroupId == "cards").ToArray();
                Assert.That(cards.Length, Is.EqualTo(2));
                originId = cards[1].Id;
                Assert.That(originId, Is.EqualTo("collection/cards/" + printingId));
                // Simulate forward reading before opening the sheet. No focus input follows selection.
                foreach (var card in cards)
                    InvokeNode(Button(card.Id), "InvokeFocusChanged", true);
                session.Refresh();
                AccessibilityNode origin = Button(originId);
                Assert.That(origin.frame, Is.EqualTo(tile.worldBound));
                Assert.That(InvokeNode(origin, "InvokeSelected"), Is.True);
            }

            public void ActivateRetry(VisualElement retry)
            {
                session.Refresh();
                Assert.That(session.Model.ActiveScopeId, Is.EqualTo("collection/card-details"));
                Assert.That(session.Native.FindNode(originId), Is.Null);
                AccessibilityNode action = Button("collection/card-details/image-retry");
                Assert.That(action.frame, Is.EqualTo(retry.worldBound));
                Assert.That(InvokeNode(action, "InvokeSelected"), Is.True);
            }

            public void ObserveNextReturn()
            {
                session.Refresh();
                Assert.That(session.Model.ActiveScopeId, Is.EqualTo("collection/card-details"));
                Assert.That(session.Native.FindNode(originId), Is.Null);
                observingReturn = true;
            }

            public VisualElement ReturnedCard(ListView grid)
            {
                session.Refresh();
                Assert.That(session.Model.ActiveScopeId, Is.EqualTo("collection"));
                Assert.That(observingReturn, Is.False, "The grid was not projected after system back.");
                Assert.That(returnedId, Is.EqualTo(originId), "Reader focus must return to the second card.");
                returnedNode = Button(returnedId);
                TestContext.WriteLine($"Restored reader request: {returnedId}, detached node {returnedNode.id}");
                return grid.Query<VisualElement>(className: "card-tile").ToList()
                    .Single(cell => cell.worldBound == returnedNode.frame);
            }

            public void ReactivateReturnedCard() =>
                Assert.That(InvokeNode(returnedNode, "InvokeSelected"), Is.True);

            private AccessibilityNode Button(string id)
            {
                AccessibilityNode node = session.Native.FindNode(id);
                Assert.That(node, Is.Not.Null, id);
                Assert.That(node.isActive, Is.True, id);
                Assert.That(node.role, Is.EqualTo(AccessibilityRole.Button), id);
                Assert.That(node.state.HasFlag(AccessibilityState.Disabled), Is.False, id);
                return node;
            }

            private static object InvokeNode(AccessibilityNode node, string method, params object[] arguments)
            {
                MethodInfo callback = typeof(AccessibilityNode).GetMethod(method,
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(callback, Is.Not.Null, "Recheck the Unity accessibility callback " + method);
                return callback.Invoke(node, arguments);
            }

            public void Dispose()
            {
                SessionField.SetValue(null, previous);
                session.Dispose();
            }
        }

        private static AsyncCardImageView TileImage(VisualElement tile)
        {
            object data = CardTileData(tile);
            Assert.That(data, Is.Not.Null, "The focused element must still be a bound grid cell.");
            return (AsyncCardImageView)data.GetType().GetField("Image").GetValue(data);
        }

        private static IEnumerator WaitForCollection(Func<bool> ready, string reason)
        {
            float deadline = Time.realtimeSinceStartup + 6f;
            while (!ready() && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(ready(), Is.True, reason);
        }

        private static IEnumerator RevealCollectionTarget(VisualElement target, VisualElement action = null)
        {
            yield return WaitForCollection(() => target.worldBound.height > 0f &&
                MobileAccessibilityGeometry.IsVisible(target), "Missing layout for " + target.name);
            // DynamicHeight rows and the outer card viewport are measured on successive frames.
            for (int frame = 0; frame < 4; frame++) yield return null;
            // Let each nested scroll view finish layout before measuring the next one.
            for (VisualElement ancestor = target.parent; ancestor != null; ancestor = ancestor.parent)
            {
                if (!(ancestor is ScrollView scroll)) continue;
                scroll.ScrollTo(target);
                yield return null;
                yield return null;
            }
            AssertCollectionHit(action ?? target, target);
        }

        private static void AssertCollectionHit(VisualElement action, VisualElement target)
        {
            VisualElement picked = action.panel.Pick(target.worldBound.center);
            Assert.That(picked != null && (picked == action || action.Contains(picked)), Is.True,
                $"Action {action.name} at {target.worldBound} is covered by {picked?.name}.");
        }

        // A fixed logical panel and memory-only services exercise the real scene, not the OS reader.
        private sealed class JapaneseShortCollection : IDisposable, ICatalogProvider, ILanguagePreferenceStore, IContentImageSource
        {
            public const string PrintingId = "short-094-ja";
            private const string ArtPath = "short-094-ja.png";
            private readonly PropertyInfo store = StaticProperty(FindControllerType(), "CollectionProgressStoreOverride");
            private readonly PropertyInfo loader = StaticProperty(FindControllerType(), "SceneLoaderOverride");
            private readonly object previousStore, previousLoader;
            private readonly CatalogSession previousCatalog = ApplicationServices.Catalog;
            private readonly LanguageSelectionService previousLanguages = ApplicationServices.Languages;
            private readonly IContentImageSource previousImages = ApplicationServices.Images;
            private readonly bool motion = UIFeedbackService.ReduceMotion, haptics = UIFeedbackService.HapticsEnabled,
                sound = UIFeedbackService.SoundEnabled;
            private readonly float speed = UIFeedbackService.AnimationSpeed;
            private readonly IDisposable font;
            private UnityEngine.Localization.Locale previousLocale;
            private PanelSettings panel;
            private RenderTexture target;
            private byte[] restored;
            private string route;
            private LanguagePreferences preferences = new LanguagePreferences("ja", "ja");
            public Component Controller { get; private set; }
            public VisualElement Root => Controller.GetComponent<UIDocument>().rootVisualElement;
            public MobileAccessibilitySession Accessibility => (MobileAccessibilitySession)typeof(MobileAccessibility)
                .GetField("session", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);

            public JapaneseShortCollection()
            {
                previousStore = store.GetValue(null);
                previousLoader = loader.GetValue(null);
                var scale = new TestFontScaleSource();
                scale.Set(2f);
                font = MobileTypography.OverrideSourceForTests(scale);
            }

            public IEnumerator LoadScene()
            {
                yield return LocalizationSettings.InitializationOperation;
                previousLocale = LocalizationSettings.SelectedLocale;
                HomeSceneRequest.Clear();
                store.SetValue(null, new MemoryCollectionProgressStore());
                loader.SetValue(null, new Action<string>(scene => route = scene));
                ConfigureCollection(new CatalogSession(this),
                    new LanguageSelectionService(this, new[] { "en", "zh", "ja" }), this);
                UIFeedbackService.Configure(true, false, 1f, false);
                LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.Locales
                    .Single(locale => locale.Identifier.Code == "ja");
                yield return SceneManager.LoadSceneAsync("004_CollectionScene", LoadSceneMode.Single);
                Controller = FindController(FindControllerType());
                yield return WaitUntilReady(Controller);
                UIDocument document = Controller.GetComponent<UIDocument>();
                panel = UnityEngine.Object.Instantiate(document.panelSettings);
                panel.hideFlags = HideFlags.HideAndDontSave;
                panel.scaleMode = PanelScaleMode.ConstantPixelSize;
                panel.scale = 1f;
                target = new RenderTexture(720, 840, 24) { hideFlags = HideFlags.HideAndDontSave };
                Assert.That(target.Create(), Is.True);
                panel.targetTexture = target;
                document.panelSettings = panel;
                var page = (MobilePageShell)GetPrivateField(Controller, "mobilePageShell");
                var details = (MobileSheetPresenter)GetPrivateField(Controller, "detailSheet");
                BindInsets(page, page.SafeArea);
                BindInsets(details, details.SafeArea);
                for (int frame = 0; frame < 4; frame++) yield return null;
            }

            private static void BindInsets(object owner, VisualElement safe)
            {
                ((UiToolkitSafeAreaBinding)GetPrivateField(owner, "safeAreaBinding")).Suspend();
                safe.AddToClassList("mobile-layout--compact");
                safe.style.paddingLeft = safe.style.paddingRight = 24f;
                safe.style.paddingTop = 48f;
                safe.style.paddingBottom = 72f;
            }

            public void AssertShortLayout(Label label)
            {
                Assert.That(route, Is.Null);
                Assert.That(ApplicationServices.Languages.UiLanguageId, Is.EqualTo("ja"));
                Assert.That(ApplicationServices.Languages.ContentLanguage.ResolvedLanguageId, Is.EqualTo("ja"));
                Assert.That(Root.panel.visualTree.worldBound.size, Is.EqualTo(new Vector2(720f, 840f)));
                Assert.That(label.resolvedStyle.fontSize,
                    Is.EqualTo(MobileTypographyProfiles.Collection.Match(label).CompactSize * 2f).Within(0.5f),
                    "The visible label must still use double-size text.");
            }

            // Preserve optional services by reference. Configure disposes replaced package operations.
            private static void ConfigureCollection(CatalogSession catalog, LanguageSelectionService languages,
                IContentImageSource images) => ApplicationServices.Configure(catalog, languages, images,
                ApplicationServices.ProductRules, ApplicationServices.ExperienceSettings,
                ApplicationServices.ContentPackages, ApplicationServices.ContentPackageInstaller,
                ApplicationServices.ContentPackageOperations, ApplicationServices.ContentPackageCatalogs,
                ApplicationServices.ContentPackageLifecycle, ApplicationServices.ContentDownloadPolicy,
                ApplicationServices.ContentPackageQueueState);

            CatalogLoadResult ICatalogProvider.Load()
            {
                UniversalCatalog source = BuildCardLanguageCatalog();
                var names = new Dictionary<string, string> { ["ja"] = "テストカード" };
                var missing = new PrintingDefinition(PrintingId, "trainer",
                    new PrintingIdentity("pokemon", "language-set", "094", "ja", "normal"), "rare", names,
                    imageRelativePath: ArtPath);
                var pack = new ProductDefinition("short-pack", "pokemon", "language-set", names, "booster",
                    new[] { "card-025-ja", PrintingId });
                var catalog = new UniversalCatalog(source.Languages.Values, source.Games.Values, source.Sets.Values,
                    source.Items.Values, source.Rarities.Values, source.Variants.Values,
                    source.Printings.Values.Append(missing), new[] { pack });
                return CatalogLoadResult.Success(catalog, catalog.Sets.Count, catalog.Items.Count, catalog.Printings.Count);
            }

            LanguagePreferences ILanguagePreferenceStore.Load() => preferences;
            void ILanguagePreferenceStore.Save(LanguagePreferences value) => preferences = value;

            public void RestoreArtwork()
            {
                var texture = new Texture2D(2, 2);
                try { restored = texture.EncodeToPNG(); }
                finally { UnityEngine.Object.Destroy(texture); }
            }

            public Task<ContentImageLoadResult> LoadAsync(string path, string expectedSha256 = null,
                CancellationToken cancellationToken = default) => Task.FromResult(path == ArtPath && restored != null
                ? ContentImageLoadResult.Success(path, restored, expectedSha256)
                : ContentImageLoadResult.Failure(ContentImageLoadStatus.NotFound, path, "Missing test image."));

            public void Dispose()
            {
                if (Controller != null) UnityEngine.Object.DestroyImmediate(Controller.gameObject);
                if (target != null)
                {
                    target.Release();
                    UnityEngine.Object.Destroy(target);
                }
                if (panel != null) UnityEngine.Object.Destroy(panel);
                font.Dispose();
                HomeSceneRequest.Clear();
                store.SetValue(null, previousStore);
                loader.SetValue(null, previousLoader);
                if (previousCatalog != null && previousLanguages != null)
                    ConfigureCollection(previousCatalog, previousLanguages, previousImages);
                else
                    ApplicationServices.Reset();
                if (previousLocale != null) LocalizationSettings.SelectedLocale = previousLocale;
                UIFeedbackService.Configure(motion, haptics, speed, sound);
            }
        }

        private static void AssertCollectionNavigation(VisualElement root)
        {
            VisualElement navigation = root.Q<VisualElement>("mobile-bottom-navigation");
            Assert.That(navigation.Children().Select(item => item.name),
                Is.EqualTo(new[] { "nav-home", "nav-collection", "nav-pokedex" }));
            Assert.That(navigation.Children().Single(item => item.ClassListContains("collection-navigation__selected"))
                .name, Is.EqualTo("nav-collection"));
            Assert.That(root.Q<VisualElement>("collection-tools").Contains(root.Q<VisualElement>("nav-content")),
                Is.True);
        }

        private static Type FindControllerType() => AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("CollectionViewController"))
            .First(type => type != null);

        private static PropertyInfo StaticProperty(Type type, string name) => type.GetProperty(
            name,
            BindingFlags.Static | BindingFlags.Public);

        private static Component FindController(Type type) => UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None)
            .Single(component => component.GetType() == type);

        private static IEnumerator WaitUntilReady(Component controller)
        {
            float deadline = Time.realtimeSinceStartup + 6f;
            while (!(bool)GetProperty(controller, "IsReady") && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That((bool)GetProperty(controller, "IsReady"), Is.True,
                GetProperty(controller, "InitializationError") as string);
            yield return null;
        }

        private static object GetProperty(object target, string name) => target.GetType()
            .GetProperty(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(target);

        private static object CardTileData(VisualElement tile)
        {
            object row = tile.parent?.userData;
            var tiles = row?.GetType().GetField("Tiles")?.GetValue(row) as Array;
            return tiles?.Cast<object>().FirstOrDefault(data =>
                ReferenceEquals(data.GetType().GetField("Root")?.GetValue(data), tile));
        }

        private static object GetPrivateField(object target, string name) => target.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target);

        private static void Invoke(object target, string name, params object[] arguments) => target.GetType()
            .GetMethod(name, BindingFlags.Instance | BindingFlags.Public)?.Invoke(target, arguments);

        private static Rect InsetRect(Rect bounds, IResolvedStyle style) => new Rect(
            bounds.xMin + style.paddingLeft,
            bounds.yMin + style.paddingTop,
            bounds.width - style.paddingLeft - style.paddingRight,
            bounds.height - style.paddingTop - style.paddingBottom);

        private static void AssertContained(Rect outer, Rect inner, string label)
        {
            Assert.That(inner.xMin, Is.GreaterThanOrEqualTo(outer.xMin - 1f), label);
            Assert.That(inner.yMin, Is.GreaterThanOrEqualTo(outer.yMin - 1f), label);
            Assert.That(inner.xMax, Is.LessThanOrEqualTo(outer.xMax + 1f), label);
            Assert.That(inner.yMax, Is.LessThanOrEqualTo(outer.yMax + 1f), label);
        }

        private static void SendTap(VisualElement control)
        {
            SendTap(control, control.worldBound.center);
        }

        private static void SendTap(VisualElement control, Vector2 position, Action afterPointerDown = null)
        {
            Assert.That(control, Is.Not.Null);
            using (PointerDownEvent down = PointerDownEvent.GetPooled(new Event
                   {
                       type = EventType.MouseDown,
                       button = 0,
                       mousePosition = position
                   }))
                control.SendEvent(down);
            try
            {
                afterPointerDown?.Invoke();
            }
            finally
            {
                // A failed pressed-state assertion must not leak pointer capture into the next test.
                using (PointerUpEvent up = PointerUpEvent.GetPooled(new Event
                       {
                           type = EventType.MouseUp,
                           button = 0,
                           mousePosition = position
                       }))
                    control.SendEvent(up);
            }
        }

        private static UniversalCatalog EmptyCatalog() => new UniversalCatalog(
            Array.Empty<LanguageDefinition>(),
            Array.Empty<GameDefinition>(),
            Array.Empty<SetDefinition>(),
            Array.Empty<CollectibleItemDefinition>(),
            Array.Empty<RarityDefinition>(),
            Array.Empty<VariantDefinition>(),
            Array.Empty<PrintingDefinition>(),
            Array.Empty<ProductDefinition>());

        private static UniversalCatalog BuildCardLanguageCatalog()
        {
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["en"] = "Pokemon TCG",
                ["ja"] = "ポケモンカード",
                ["zh-cn"] = "宝可梦卡牌"
            };
            var languages = new[]
            {
                new LanguageDefinition("en", new Dictionary<string, string> { ["en"] = "English" }),
                new LanguageDefinition("ja", new Dictionary<string, string> { ["ja"] = "日本語" }),
                new LanguageDefinition("zh-cn", new Dictionary<string, string> { ["zh-cn"] = "简体中文" })
            };
            var game = new GameDefinition("pokemon", names, languages.Select(value => value.Id));
            var set = new SetDefinition("language-set", game.Id, new Dictionary<string, string>
            {
                ["en"] = "English Set",
                ["ja"] = "日本語セット",
                ["zh-cn"] = "简体中文系列"
            });
            var japaneseOnlySet = new SetDefinition("japanese-only-set", game.Id,
                new Dictionary<string, string> { ["ja"] = "Japanese-only set" });
            var pokemon = new CollectibleItemDefinition("pikachu", game.Id, new Dictionary<string, string>
            {
                ["en"] = "Pikachu",
                ["ja"] = "ピカチュウ",
                ["zh-cn"] = "皮卡丘"
            }, "pokemon");
            var trainer = new CollectibleItemDefinition("trainer", game.Id,
                new Dictionary<string, string> { ["en"] = "Trainer" }, "trainer");
            var japaneseOnlyItem = new CollectibleItemDefinition("japanese-only-item", game.Id,
                new Dictionary<string, string> { ["ja"] = "Japanese-only card" }, "pokemon");
            var rarity = new RarityDefinition("rare", game.Id, new Dictionary<string, string>
            {
                ["en"] = "Rare",
                ["ja"] = "レア",
                ["zh-cn"] = "稀有"
            }, 1);
            var variant = new VariantDefinition("normal", game.Id, new Dictionary<string, string>
            {
                ["en"] = "Normal",
                ["ja"] = "通常",
                ["zh-cn"] = "普通"
            });
            var printings = new[]
            {
                new PrintingDefinition("card-025-en", pokemon.Id,
                    new PrintingIdentity(game.Id, set.Id, "025", "en", variant.Id), rarity.Id,
                    new Dictionary<string, string> { ["en"] = "Pikachu" }),
                new PrintingDefinition("card-025-ja", pokemon.Id,
                    new PrintingIdentity(game.Id, set.Id, "025", "ja", variant.Id), rarity.Id,
                    new Dictionary<string, string> { ["ja"] = "ピカチュウ" }),
                new PrintingDefinition("card-025-zh-cn", pokemon.Id,
                    new PrintingIdentity(game.Id, set.Id, "025", "zh-cn", variant.Id), rarity.Id,
                    new Dictionary<string, string> { ["zh-cn"] = "皮卡丘" }),
                new PrintingDefinition("trainer-001-en", trainer.Id,
                    new PrintingIdentity(game.Id, set.Id, "001", "en", variant.Id), rarity.Id,
                    new Dictionary<string, string> { ["en"] = "Trainer" }),
                new PrintingDefinition("trainer-002-en", trainer.Id,
                    new PrintingIdentity(game.Id, set.Id, "002", "en", variant.Id), rarity.Id,
                    new Dictionary<string, string> { ["en"] = "Trainer" }),
                new PrintingDefinition("trainer-010-en", trainer.Id,
                    new PrintingIdentity(game.Id, set.Id, "010", "en", variant.Id), rarity.Id,
                    new Dictionary<string, string> { ["en"] = "Trainer" }),
                new PrintingDefinition("japanese-only-card", japaneseOnlyItem.Id,
                    new PrintingIdentity(game.Id, japaneseOnlySet.Id, "001", "ja", variant.Id), rarity.Id,
                    new Dictionary<string, string> { ["ja"] = "Japanese-only Pikachu" })
            };
            return new UniversalCatalog(
                languages,
                new[] { game },
                new[] { set, japaneseOnlySet },
                new[] { pokemon, trainer, japaneseOnlyItem },
                new[] { rarity },
                new[] { variant },
                printings,
                Array.Empty<ProductDefinition>());
        }

        private sealed class MemoryCollectionProgressStore : ICollectionProgressStore
        {
            private readonly Dictionary<string, CollectionItemProgress> progress =
                new Dictionary<string, CollectionItemProgress>(StringComparer.Ordinal);

            public int ReadCount { get; private set; }

            public void Set(string printingId, int count, bool isNew)
            {
                progress[printingId] = new CollectionItemProgress(printingId, count, isNew);
            }

            public CollectionItemProgress GetProgress(string printingId)
            {
                ReadCount++;
                return progress.TryGetValue(printingId, out CollectionItemProgress value)
                    ? value
                    : new CollectionItemProgress(printingId, 0, false);
            }

            public bool MarkSeen(string printingId)
            {
                CollectionItemProgress current = GetProgress(printingId);
                if (!current.IsNew)
                    return false;
                Set(printingId, current.OwnedCount, false);
                return true;
            }
        }
    }

#if UNITY_EDITOR
    // The PlayMode assembly accesses the runtime singleton just as its scene tests access controllers.
    internal sealed class IsolatedPlayerSave : IDisposable
    {
        private static readonly Type SaveService = Type.GetType("LocalSaveService, Gacha.Runtime.Core", true);
        private static readonly Type InventoryType = Type.GetType("Inventory, Gacha.Runtime.Core", true);
        private static readonly FieldInfo PathOverride = SaveService.GetField("DefaultPathOverride",
            BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly FieldInfo AutomaticSaveEnabled = SaveService.GetField("automaticSaveEnabled",
            BindingFlags.NonPublic | BindingFlags.Static);
        private readonly string root = Path.Combine(Path.GetTempPath(), "gacha-commit-" + Guid.NewGuid().ToString("N"));
        private readonly object previousPath = PathOverride.GetValue(null);
        private readonly object previousEnabled = AutomaticSaveEnabled.GetValue(null);
        private GameObject ownedInventory;
        private object previousData;
        private Component inventory;

        public string SavePath => Path.Combine(root, "save.json");
        public string InventorySnapshot => Snapshot(InventoryType.GetProperty("Data").GetValue(inventory));

        public T InventoryField<T>(string name)
        {
            object data = InventoryType.GetProperty("Data").GetValue(inventory);
            return (T)data.GetType().GetField(name).GetValue(data);
        }

        public void Initialize()
        {
            Directory.CreateDirectory(root);
            PathOverride.SetValue(null, SavePath);
            File.WriteAllText(SavePath,
                "{\"Version\":4,\"Gold\":7,\"Cards\":[{\"Id\":\"card-025-en\",\"Amount\":2}]," +
                "\"UnseenPrintings\":[\"card-025-en\"]}");
            inventory = (Component)InventoryType.GetProperty("Instance").GetValue(null);
            if (inventory == null)
            {
                ownedInventory = new GameObject("Isolated player inventory");
                inventory = ownedInventory.AddComponent(InventoryType);
            }
            previousData = InventoryType.GetProperty("Data").GetValue(inventory);
            object result = Load();
            Assert.That(Property(result, "CanSave"), Is.True);
            InventoryType.GetMethod("ReplaceData").Invoke(inventory, new[] { Property(result, "Data") });
        }

        public void LockAfterFailedLoad()
        {
            byte[] baseline = File.ReadAllBytes(SavePath);
            File.WriteAllText(SavePath, "{broken");
            Assert.That(Property(Load(), "CanSave"), Is.False);
            // Restoring the bytes alone must not authorize a gameplay commit during recovery.
            File.WriteAllBytes(SavePath, baseline);
        }

        public void VerifyReload(long revision)
        {
            object result = Load();
            Assert.That(Property(result, "CanSave"), Is.True);
            Assert.That(Property(result, "Revision"), Is.EqualTo(revision));
            Assert.That(Snapshot(Property(result, "Data")), Is.EqualTo(InventorySnapshot));
        }

        public void Dispose()
        {
            try
            {
                if (ownedInventory != null) UnityEngine.Object.DestroyImmediate(ownedInventory);
                else if (inventory != null && previousData != null)
                    InventoryType.GetMethod("ReplaceData").Invoke(inventory, new[] { previousData });
            }
            finally
            {
                PathOverride.SetValue(null, previousPath);
                AutomaticSaveEnabled.SetValue(null, previousEnabled);
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        private static object Load() => SaveService.GetMethod("LoadDetailed").Invoke(null, null);
        private static object Property(object instance, string name) =>
            instance.GetType().GetProperty(name).GetValue(instance);
        private static string Snapshot(object data) =>
            JsonUtility.ToJson(data.GetType().GetMethod("ToSnapshot").Invoke(data, null));
    }
#endif
}
