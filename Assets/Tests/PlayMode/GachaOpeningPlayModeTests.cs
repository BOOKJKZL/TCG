using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Gacha.Application;
using Gacha.Domain;
using Gacha.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Gacha.Tests.PlayMode
{
    public class GachaOpeningPlayModeTests
    {
        [UnityTest]
        public IEnumerator EmptyCatalog_KeepsMobileNavigationAndManageContentReachable()
        {
            Type controllerType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType("GachaViewController"))
                .First(type => type != null);
            PropertyInfo catalogOverride = controllerType.GetProperty(
                "CatalogProviderOverride",
                BindingFlags.Static | BindingFlags.Public);
            PropertyInfo storeOverride = controllerType.GetProperty(
                "InventoryStoreOverride",
                BindingFlags.Static | BindingFlags.Public);
            PropertyInfo sceneOverride = controllerType.GetProperty(
                "SceneLoaderOverride",
                BindingFlags.Static | BindingFlags.Public);
            string routedScene = null;
            catalogOverride.SetValue(null, new EmptyCatalogProvider());
            storeOverride.SetValue(null, new MemoryProgressStore());
            sceneOverride.SetValue(null, (Action<string>)(scene => routedScene = scene));
            try
            {
                yield return SceneManager.LoadSceneAsync("003_GachaScene", LoadSceneMode.Single);
                Component controller = UnityEngine.Object.FindFirstObjectByType(controllerType) as Component;
                float deadline = Time.realtimeSinceStartup + 5f;
                while (!(bool)GetProperty(controller, "IsReady") && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That((bool)GetProperty(controller, "IsReady"), Is.True,
                    GetProperty(controller, "InitializationError") as string);
                yield return null;
                Assert.That((int)GetProperty(controller, "ProductCount"), Is.Zero);
                UIDocument document = controller.GetComponent<UIDocument>();
                VisualElement root = document.rootVisualElement;
                Assert.That(root.Q<VisualElement>("mobile-bottom-navigation").childCount, Is.EqualTo(4));
                Assert.That(root.Q<VisualElement>("mobile-top-bar").Q<VisualElement>("nav-settings"), Is.Not.Null);
                VisualElement manage = root.Q<VisualElement>("gacha-manage-content-button");
                Assert.That(manage.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(manage.worldBound.height, Is.GreaterThanOrEqualTo(48f));
                Assert.That(root.Q<Label>("gacha-status").text, Is.Not.Empty);
                SendTap(manage);
                yield return null;
                Assert.That(routedScene, Is.EqualTo("006_ContentScene"));
            }
            finally
            {
                catalogOverride.SetValue(null, null);
                storeOverride.SetValue(null, null);
                sceneOverride.SetValue(null, null);
            }
        }

        [UnityTest]
        public IEnumerator GachaScene_OpensAndRevealsASimulatedPack()
        {
            Type controllerType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType("GachaViewController"))
                .First(type => type != null);
            var store = new MemoryProgressStore();
            var fontScale = new TestFontScaleSource();
            using IDisposable fontScaleBinding = MobileTypography.OverrideSourceForTests(fontScale);
            PropertyInfo storeOverride = controllerType.GetProperty(
                "InventoryStoreOverride",
                BindingFlags.Static | BindingFlags.Public);
            storeOverride.SetValue(null, store);
            PropertyInfo sceneLoaderOverride = controllerType.GetProperty(
                "SceneLoaderOverride",
                BindingFlags.Static | BindingFlags.Public);
            var cues = new List<FeedbackCue>();
            string originalUiLanguage = null;
            string originalContentLanguage = null;
            CoreNeutralSceneCapture visualCapture = null;
            bool originalReduceMotion = UIFeedbackService.ReduceMotion;
            bool originalHaptics = UIFeedbackService.HapticsEnabled;
            bool originalSound = UIFeedbackService.SoundEnabled;
            float originalAnimationSpeed = UIFeedbackService.AnimationSpeed;
            UIFeedbackService.FeedbackPlayed += cues.Add;
            try
            {
                AsyncOperation load = SceneManager.LoadSceneAsync("003_GachaScene", LoadSceneMode.Single);
                yield return load;
                yield return null;

                MonoBehaviour controller = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                        FindObjectsInactive.Include,
                        FindObjectsSortMode.None)
                    .Single(component => component.GetType() == controllerType);
                float deadline = Time.realtimeSinceStartup + 6f;
                while (!(bool)GetProperty(controller, "IsReady") && Time.realtimeSinceStartup < deadline)
                    yield return null;

                Assert.That((bool)GetProperty(controller, "IsReady"), Is.True,
                    GetProperty(controller, "InitializationError") as string);
                int productCount = (int)GetProperty(controller, "ProductCount");
                Assert.That(productCount, Is.GreaterThanOrEqualTo(5));

                UIDocument document = controller.GetComponent<UIDocument>();
                Assert.That(document.rootVisualElement.Q<Label>("gacha-status").text, Is.Empty,
                    "A ready pack selector must clear its loading status.");
                var confirmation = GetPrivateField(controller, "confirmationPresenter") as MobileConfirmationPresenter;
                Assert.That(confirmation, Is.Not.Null);
                Assert.That(document.rootVisualElement.Q<VisualElement>("safe-area")
                    .ClassListContains("safe-area-bound"), Is.True);
                Assert.That(document.rootVisualElement.Q<VisualElement>("mobile-bottom-navigation")
                    .childCount, Is.EqualTo(4));
                Assert.That(document.rootVisualElement.Q<VisualElement>("nav-gacha")
                    .Q<VisualElement>("action-selection-indicator").ClassListContains("is-selected"), Is.True);
                ListView productList = document.rootVisualElement.Q<ListView>("product-list");
                Assert.That(productList.itemsSource.Count, Is.EqualTo(productCount));
                Assert.That(productList.virtualizationMethod, Is.EqualTo(CollectionVirtualizationMethod.DynamicHeight));
                Assert.That(controller.gameObject.scene.GetRootGameObjects()
                    .SelectMany(sceneRoot => sceneRoot.GetComponentsInChildren<Canvas>(true))
                    .All(canvas => !canvas.gameObject.activeInHierarchy), Is.True);

                var viewport = new VisualElement { name = "gacha-contract-viewport" };
                viewport.style.position = Position.Relative;
                viewport.style.width = 720f;
                viewport.style.height = 1600f;
                VisualElement gachaHost = document.rootVisualElement.Q<VisualElement>("gacha-opening");
                VisualElement pageRoot = gachaHost.Q<VisualElement>("gacha-opening-page-shell");
                document.rootVisualElement.Clear();
                document.rootVisualElement.Add(viewport);
                viewport.Add(gachaHost);
                object pageShell = GetPrivateField(controller, "mobilePageShell");
                var safeAreaBinding = GetPrivateField(pageShell, "safeAreaBinding") as UiToolkitSafeAreaBinding;
                Assert.That(safeAreaBinding, Is.Not.Null);
                safeAreaBinding.Suspend();
                VisualElement safeArea = pageRoot.Q<VisualElement>("safe-area");
                safeArea.AddToClassList("mobile-layout--compact");
                safeArea.style.paddingLeft = 48f;
                safeArea.style.paddingTop = 60f;
                safeArea.style.paddingRight = 12f;
                safeArea.style.paddingBottom = 84f;
                visualCapture = CoreNeutralSceneCapture.BeginForFixedViewport(document, viewport,
                    "GachaScene_OpensAndRevealsASimulatedPack; installed local catalog/art; MemoryProgressStore inventory");
                yield return null;
                yield return null;
                Rect safeContent = InsetRect(safeArea.worldBound, safeArea.resolvedStyle);
                Assert.That((Color32)pageRoot.resolvedStyle.backgroundColor,
                    Is.EqualTo(new Color32(242, 247, 248, 255)));
                Assert.That((Color32)pageRoot.Q<VisualElement>("prepare-pack-button").resolvedStyle.backgroundColor,
                    Is.EqualTo(new Color32(8, 127, 135, 255)));
                AssertContained(safeContent, pageRoot.Q<VisualElement>("mobile-top-bar").worldBound, "top bar");
                AssertContained(safeContent,
                    pageRoot.Q<VisualElement>("mobile-bottom-navigation").worldBound,
                    "bottom navigation");
                VisualElement bottomNavigation = pageRoot.Q<VisualElement>("bottom-navigation-slot");
                Assert.That(bottomNavigation.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                foreach (string destination in new[] { "home", "gacha", "collection", "content", "settings" })
                {
                    VisualElement nav = pageRoot.Q<VisualElement>("nav-" + destination);
                    Assert.That(nav.worldBound.height, Is.GreaterThanOrEqualTo(48f), destination);
                    AssertContained(safeContent, nav.worldBound, destination);
                }
                ScrollView selectedScroll = pageRoot.Q<ScrollView>("selected-product-scroll");
                Assert.That(selectedScroll.worldBound.yMin,
                    Is.GreaterThanOrEqualTo(productList.worldBound.yMax - 1f));
                originalUiLanguage = ApplicationServices.Languages.UiLanguageId;
                originalContentLanguage = ApplicationServices.Languages.RequestedContentLanguageId;
                ApplicationServices.Languages.SelectUiLanguage("ja");
                yield return null;
                yield return null;
                VisualElement prepareTen = pageRoot.Q<VisualElement>("prepare-ten-button");
                selectedScroll.ScrollTo(prepareTen);
                yield return null;
                yield return null;
                Assert.That(selectedScroll.contentViewport.worldBound.Contains(prepareTen.worldBound.center), Is.True,
                    $"Selected viewport {selectedScroll.contentViewport.worldBound}; action {prepareTen.worldBound}; " +
                    $"scroll {selectedScroll.worldBound}.");
                Assert.That(prepareTen.worldBound.height, Is.GreaterThanOrEqualTo(48f));
                UiToolkitSafeAreaBinding sheetBinding = GetPrivateField(
                    confirmation.Sheet,
                    "safeAreaBinding") as UiToolkitSafeAreaBinding;
                Assert.That(sheetBinding, Is.Not.Null);
                sheetBinding.Suspend();
                VisualElement sheetSafeArea = pageRoot.Q<VisualElement>("sheet-safe-area");
                sheetSafeArea.AddToClassList("mobile-layout--compact");
                sheetSafeArea.style.paddingLeft = 48f;
                sheetSafeArea.style.paddingTop = 60f;
                sheetSafeArea.style.paddingRight = 12f;
                sheetSafeArea.style.paddingBottom = 84f;
                SendTap(prepareTen);
                yield return null;
                yield return null;
                Assert.That(confirmation.IsVisible, Is.True);
                yield return WaitForLocalizedUi(() => pageRoot.Q<Label>("sheet-title").text == "パック開封の確認",
                    "The visible confirmation must finish switching to Japanese.");
                Assert.That((Color32)pageRoot.Q<VisualElement>("confirmation-confirm").resolvedStyle.backgroundColor,
                    Is.EqualTo(new Color32(8, 127, 135, 255)));
                Assert.That(pageRoot.Q<Label>("sheet-title").text, Is.Not.EqualTo("Confirm pack opening"));
                Rect sheetSafeContent = InsetRect(sheetSafeArea.worldBound, sheetSafeArea.resolvedStyle);
                VisualElement sheetPanel = pageRoot.Q<VisualElement>("sheet-panel");
                AssertContained(sheetSafeContent, sheetPanel.worldBound,
                    $"Japanese confirmation sheet; safe={sheetSafeContent}; panel={sheetPanel.worldBound}; " +
                    $"resolved width={sheetPanel.resolvedStyle.width}, margins=" +
                    $"{sheetPanel.resolvedStyle.marginLeft}/{sheetPanel.resolvedStyle.marginRight}");
                Assert.That(pageRoot.Q<VisualElement>("confirmation-confirm").worldBound.height,
                    Is.GreaterThanOrEqualTo(48f));
                Assert.That(pageRoot.Q<VisualElement>("confirmation-cancel").worldBound.height,
                    Is.GreaterThanOrEqualTo(48f));
                SendTap(confirmation.Cancel.Root);
                yield return null;
                Assert.That(confirmation.IsVisible, Is.False);
                ApplicationServices.Languages.SelectUiLanguage("en");
                yield return WaitForLocalizedUi(() => document.rootVisualElement.Q<Label>("gacha-title").text == "Open a Pack", "English gacha title");
                int initialBaseIndex = productList.itemsSource.Cast<ProductDefinition>()
                    .Select((product, index) => new { product, index })
                    .Single(pair => pair.product.SetId.EndsWith(":base1", StringComparison.Ordinal))
                    .index;
                productList.SetSelection(initialBaseIndex);
                yield return null;

                Assert.That(GetProperty(controller, "SelectedRuleTrust").ToString(), Is.EqualTo("HistoricallyVerified"));
                Assert.That(GetProperty(controller, "SelectedRuleConfidence").ToString(), Is.EqualTo("Corroborated"));
                Assert.That((string)GetProperty(controller, "SelectedRuleRegionId"),
                    Is.EqualTo("pokemon-international-en"));
                Assert.That((int)GetProperty(controller, "SelectedRuleEvidenceCount"), Is.EqualTo(2));

                Assert.That((string)GetProperty(controller, "SelectedThemeId"),
                    Is.EqualTo("pokemon-base1-vintage"));
                Assert.That((string)GetProperty(controller, "SelectedThemePackAudioKey"),
                    Is.EqualTo("pack.open.vintage"));
                Assert.That((string)GetProperty(controller, "SelectedThemeArtworkResourcePath"),
                    Is.EqualTo("Gacha/Themes/vintage-pack"));
                Assert.That((bool)GetProperty(controller, "HasSelectedThemeArtwork"), Is.True);
                Assert.That(document.rootVisualElement.Q<VisualElement>("gacha-opening")
                    .ClassListContains("gacha-theme--vintage"), Is.True);
                ApplicationServices.Languages.SelectUiLanguage("zh");
                yield return WaitForLocalizedUi(() => document.rootVisualElement.Q<Label>("gacha-title").text == "开启卡包", "Chinese gacha title");
                Assert.That(document.rootVisualElement.Q<Label>("gacha-title").text, Is.EqualTo("开启卡包"));
                Assert.That(ActionText(document.rootVisualElement, "prepare-pack-button"), Is.EqualTo("开 1 包"));
                Assert.That(ActionText(document.rootVisualElement, "prepare-ten-button"), Is.EqualTo("十连开包"));
                Assert.That(document.rootVisualElement.Q<Label>("rule-evidence-summary").text,
                    Does.Contain("已佐证").And.Contain("2026-07-23"));
                Assert.That(document.rootVisualElement.Q<VisualElement>("rule-source-list").childCount,
                    Is.EqualTo(2));
                Assert.That(document.rootVisualElement.Q<VisualElement>("rule-source-list")
                    .Children().First().Q<Label>().text, Does.StartWith("来源 1："));
                ApplicationServices.Languages.SelectUiLanguage("en");
                yield return WaitForLocalizedUi(() => document.rootVisualElement.Q<Label>("gacha-title").text == "Open a Pack", "English gacha title");
                Assert.That(document.rootVisualElement.Q<Label>("gacha-title").text, Is.EqualTo("Open a Pack"));
                Assert.That(ActionText(document.rootVisualElement, "prepare-pack-button"), Is.EqualTo("Open 1 pack"));
                Assert.That(ActionText(document.rootVisualElement, "prepare-ten-button"), Is.EqualTo("Open 10 packs"));
                Assert.That(document.rootVisualElement.Q<Label>("rule-evidence-summary").text,
                    Does.Contain("Corroborated").And.Contain("2026-07-23"));
                Assert.That(document.rootVisualElement.Q<VisualElement>("rule-source-list")
                    .Children().First().Q<Label>().text, Does.StartWith("Source 1:"));

                int exIndex = productList.itemsSource.Cast<ProductDefinition>()
                    .Select((product, index) => new { product, index })
                    .Single(pair => pair.product.SetId.EndsWith(":ex1", StringComparison.Ordinal))
                    .index;
                productList.SetSelection(exIndex);
                yield return null;
                Assert.That((string)GetProperty(controller, "SelectedRuleProfileId"),
                    Is.EqualTo("pokemon-ex1-psa-empirical-v1"));
                Assert.That((int)GetProperty(controller, "SelectedRuleEvidenceCount"), Is.EqualTo(1));
                Assert.That(document.rootVisualElement.Q<Label>("rule-notice").text,
                    Does.Contain("1 Reverse Holo"));
                Assert.That((string)GetProperty(controller, "SelectedThemeId"),
                    Is.EqualTo("pokemon-ex1-ruby"));
                Assert.That(document.rootVisualElement.Q<VisualElement>("gacha-opening")
                    .ClassListContains("gacha-theme--ruby"), Is.True);

                int sourcedIndex = productList.itemsSource.Cast<ProductDefinition>()
                    .Select((product, index) => new { product, index })
                    .Single(pair => pair.product.SetId.EndsWith(":swsh1", StringComparison.Ordinal))
                    .index;
                productList.SetSelection(sourcedIndex);
                yield return null;
                Assert.That(GetProperty(controller, "SelectedRuleTrust").ToString(),
                    Is.EqualTo("SourceInformedSimulation"));
                Assert.That(GetProperty(controller, "SelectedRuleConfidence").ToString(),
                    Is.EqualTo("Corroborated"));
                Assert.That(document.rootVisualElement.Q<Label>("rule-badge").text,
                    Is.EqualTo("SOURCED SIMULATION"));
                Assert.That(document.rootVisualElement.Q<Label>("rule-notice").text,
                    Does.Contain("5 Common").And.Contain("Basic Energy"));
                Assert.That(document.rootVisualElement.Q<Label>("rule-evidence-summary").text,
                    Does.Contain("Corroborated").And.Contain("2026-07-25"));
                Assert.That(document.rootVisualElement.Q<VisualElement>("rule-source-list").childCount,
                    Is.EqualTo(3));
                Assert.That((string)GetProperty(controller, "SelectedThemeId"),
                    Is.EqualTo("pokemon-swsh1-electric"));
                Assert.That((string)GetProperty(controller, "SelectedThemeArtworkResourcePath"),
                    Is.EqualTo("Gacha/Themes/electric-pack"));
                Assert.That((bool)GetProperty(controller, "HasSelectedThemeArtwork"), Is.True);
                Assert.That(document.rootVisualElement.Q<VisualElement>("gacha-opening")
                    .ClassListContains("gacha-theme--electric"), Is.True);

                int scarletVioletIndex = productList.itemsSource.Cast<ProductDefinition>()
                    .Select((product, index) => new { product, index })
                    .Single(pair => pair.product.SetId.EndsWith(":sv01", StringComparison.Ordinal))
                    .index;
                productList.SetSelection(scarletVioletIndex);
                yield return null;
                Assert.That((string)GetProperty(controller, "SelectedRuleProfileId"),
                    Is.EqualTo("pokemon-sv01-sourced-simulation-v1"));
                Assert.That(GetProperty(controller, "SelectedRuleTrust").ToString(),
                    Is.EqualTo("SourceInformedSimulation"));
                Assert.That(GetProperty(controller, "SelectedRuleConfidence").ToString(),
                    Is.EqualTo("Corroborated"));
                Assert.That(document.rootVisualElement.Q<Label>("rule-badge").text,
                    Is.EqualTo("SOURCED SIMULATION"));
                Assert.That(document.rootVisualElement.Q<Label>("rule-notice").text,
                    Does.Contain("4 Common").And.Contain("2 foil slots"));
                Assert.That(document.rootVisualElement.Q<Label>("rule-evidence-summary").text,
                    Does.Contain("Corroborated").And.Contain("2026-07-25"));
                Assert.That(document.rootVisualElement.Q<VisualElement>("rule-source-list").childCount,
                    Is.EqualTo(2));
                Assert.That((string)GetProperty(controller, "SelectedThemeId"),
                    Is.EqualTo("pokemon-sv01-gallery"));
                Assert.That(document.rootVisualElement.Q<VisualElement>("gacha-opening")
                    .ClassListContains("gacha-theme--gallery"), Is.True);

                int baseIndex = productList.itemsSource.Cast<ProductDefinition>()
                    .Select((product, index) => new { product, index })
                    .Single(pair => pair.product.SetId.EndsWith(":base1", StringComparison.Ordinal))
                    .index;
                productList.SetSelection(baseIndex);
                yield return null;
                Assert.That(GetProperty(controller, "SelectedRuleTrust").ToString(), Is.EqualTo("HistoricallyVerified"));
                Assert.That(document.rootVisualElement.Q<VisualElement>("rule-source-list").childCount,
                    Is.EqualTo(2));
                Assert.That((string)GetProperty(controller, "SelectedThemeId"),
                    Is.EqualTo("pokemon-base1-vintage"));
                Assert.That(document.rootVisualElement.Q<VisualElement>("gacha-opening")
                    .ClassListContains("gacha-theme--vintage"), Is.True);
                Assert.That(document.rootVisualElement.Q<VisualElement>("gacha-opening")
                    .ClassListContains("gacha-theme--gallery"), Is.False);

                VisualElement preparePack = document.rootVisualElement.Q<VisualElement>("prepare-pack-button");
                selectedScroll.ScrollTo(preparePack);
                yield return null;
                if (visualCapture != null)
                    yield return visualCapture.Capture("gacha-selection", "Selection; base1 product; existing selected-product scroll position",
                        productList);
                SendTap(preparePack);
                yield return null;
                Assert.That((bool)GetProperty(controller, "IsConfirmationVisible"), Is.True);
                Assert.That(document.rootVisualElement.Q<Label>("sheet-body").text,
                    Does.Contain("Card language:").And.Contain("Rule:"));
                SendTap(confirmation.Cancel.Root);
                yield return null;
                Assert.That((bool)GetProperty(controller, "IsConfirmationVisible"), Is.False);
                Assert.That((string)GetProperty(controller, "CurrentStage"), Is.EqualTo("Selection"));
                Assert.That(store.ProductsOpened, Is.Zero);
                deadline = Time.realtimeSinceStartup + 1f;
                while (confirmation.Root.resolvedStyle.display != DisplayStyle.None &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(confirmation.Root.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                selectedScroll.ScrollTo(preparePack);
                yield return null;
                yield return null;
                Assert.That(selectedScroll.contentViewport.worldBound.Contains(preparePack.worldBound.center), Is.True);
                SendTap(preparePack);
                yield return null;
                yield return null;
                Assert.That((bool)GetProperty(controller, "IsConfirmationVisible"), Is.True,
                    "Reopening the confirmation after cancellation should succeed.");
                VisualElement confirmOpen = confirmation.Confirm.Root;
                deadline = Time.realtimeSinceStartup + 1f;
                while (confirmOpen.worldBound.width <= 0f && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(confirmation.Confirm.IsEnabled, Is.True);
                Assert.That(confirmOpen.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(confirmOpen.worldBound.width, Is.GreaterThan(0f));
                Assert.That(confirmOpen.worldBound.height, Is.GreaterThanOrEqualTo(48f));
                SendTap(confirmOpen);
                Assert.That((bool)GetProperty(controller, "IsConfirmationVisible"), Is.False,
                    "The real pointer sequence should activate the confirmation action.");
                Assert.That((string)GetProperty(controller, "CurrentStage"), Is.EqualTo("Prepared"),
                    "The confirmation callback should advance the opening state exactly once.");
                SendTap(confirmOpen);
                yield return null;
                Assert.That((string)GetProperty(controller, "CurrentStage"), Is.EqualTo("Prepared"));
                Assert.That(store.ProductsOpened, Is.Zero);
                Assert.That(document.rootVisualElement.Q<VisualElement>("pack-stage").resolvedStyle.display,
                    Is.EqualTo(DisplayStyle.Flex));
                VisualElement carouselRoot = document.rootVisualElement
                    .Q<VisualElement>("interactive-pack-carousel");
                Assert.That(carouselRoot, Is.Not.Null);
                Assert.That(carouselRoot.Q<VisualElement>("interactive-pack-carousel-rail").childCount,
                    Is.EqualTo(5));
                InteractivePackView interactivePack = carouselRoot
                    .Q<VisualElement>(className: "interactive-pack-carousel__slot--selected")
                    .Q<InteractivePackView>();
                ScrollView packStageScroll = document.rootVisualElement.Q<ScrollView>("pack-stage");
                packStageScroll.ScrollTo(document.rootVisualElement.Q<VisualElement>("pack-shell"));
                deadline = Time.realtimeSinceStartup + 1f;
                while (interactivePack.worldBound.width <= 0f && Time.realtimeSinceStartup < deadline)
                    yield return null;
                AssertContained(safeContent, packStageScroll.worldBound, "pack stage scroll");
                Assert.That(bottomNavigation.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Assert.That(document.rootVisualElement.Q<VisualElement>("pack-shell").resolvedStyle.alignSelf,
                    Is.EqualTo(Align.Center));
                AssertContained(
                    document.rootVisualElement.Q<VisualElement>("pack-shell").worldBound,
                    interactivePack.worldBound,
                    "interactive pack");
                ApplicationServices.Languages.SelectUiLanguage("ja");
                yield return WaitForLocalizedUi(() => document.rootVisualElement.Q<Label>("pack-hint").text.Contains("パック") &&
                    !document.rootVisualElement.Q<Label>("pack-hint").text.Contains("Drag to rotate"), "Japanese pack instruction");
                Assert.That(document.rootVisualElement.Q<Label>("pack-hint").text,
                    Does.Contain("パック").And.Not.Contain("Drag to rotate"));
                VisualElement accessibleTear = document.rootVisualElement.Q<VisualElement>("tear-pack-button");
                packStageScroll.ScrollTo(accessibleTear);
                yield return null;
                yield return null;
                Assert.That(accessibleTear.worldBound.height, Is.GreaterThanOrEqualTo(48f));
                Assert.That(packStageScroll.contentViewport.worldBound.Contains(accessibleTear.worldBound.center),
                    Is.True);
                AssertContained(safeContent, accessibleTear.worldBound, "accessible tear action");
                ApplicationServices.Languages.SelectUiLanguage("en");
                packStageScroll.ScrollTo(document.rootVisualElement.Q<VisualElement>("pack-shell"));
                yield return null;
                Assert.That(document.rootVisualElement
                    .Q<Label>("interactive-pack-carousel-position").text, Does.Contain("1").And.Contain("10"));
                if (visualCapture != null)
                {
                    VisualElement animatedPack = document.rootVisualElement.Q<VisualElement>("pack-shell");
                    float visualDeadline = Time.realtimeSinceStartup + 3f;
                    while (animatedPack.resolvedStyle.opacity < 0.99f && Time.realtimeSinceStartup < visualDeadline)
                        yield return null;
                    Assert.That(animatedPack.resolvedStyle.opacity, Is.GreaterThanOrEqualTo(0.99f),
                        "Capture the settled pack, not a transient fade-in frame.");
                    yield return visualCapture.Capture("gacha-pack", "Prepared; vintage interactive pack; before opening transaction",
                        interactivePack);
                }
                VisualElement sidePack = carouselRoot.Q<VisualElement>(
                    className: "interactive-pack-carousel__slot--near-right");
                Label sidePackFeedback = sidePack.Q<Label>(className: "interactive-pack-carousel__slot-label");
                yield return null;
                yield return null;
                Rect sidePackGeometry = sidePack.worldBound;
                Color sidePackBackground = sidePack.resolvedStyle.backgroundColor;
                Color sidePackBorder = sidePack.resolvedStyle.borderLeftColor;
                SendPointerDown(sidePack);
                yield return null;
                Assert.That(sidePack.ClassListContains("is-pressed"), Is.False,
                    "Pressed feedback must never mutate the stable carousel slot root.");
                Assert.That(sidePackFeedback.ClassListContains("is-pressed"), Is.True);
                Assert.That(sidePackFeedback.resolvedStyle.backgroundColor.a, Is.GreaterThan(0.1f),
                    "The child pressed layer must resolve to visible feedback on Android UI Toolkit.");
                Assert.That(sidePack.worldBound, Is.EqualTo(sidePackGeometry));
                Assert.That(sidePack.resolvedStyle.backgroundColor, Is.EqualTo(sidePackBackground));
                Assert.That(sidePack.resolvedStyle.borderLeftColor, Is.EqualTo(sidePackBorder));
                SendPointerUp(sidePack, sidePack.worldBound.center);
                yield return null;
                Assert.That(sidePackFeedback.ClassListContains("is-pressed"), Is.False);
                Assert.That((int)GetProperty(controller, "SelectedInteractivePackIndex"), Is.EqualTo(1));
                Assert.That(document.rootVisualElement
                    .Q<Label>("interactive-pack-carousel-position").text,
                    Is.EqualTo("Pack 2 of 10 selected"));
                SendPointerDown(sidePack);
                Assert.That(sidePackFeedback.ClassListContains("is-pressed"), Is.True);
                SendPointerCancel(sidePack);
                Assert.That(sidePackFeedback.ClassListContains("is-pressed"), Is.False,
                    "Pointer cancellation must clear the child pressed state without selection.");
                Assert.That((int)GetProperty(controller, "SelectedInteractivePackIndex"), Is.EqualTo(1));
                SendDesktopPartialTear(interactivePack);
                Assert.That((string)GetProperty(controller, "CurrentStage"), Is.EqualTo("Prepared"));
                Assert.That(store.ProductsOpened, Is.Zero);
                Assert.That(GetProperty(controller, "InteractivePackPhase").ToString(), Is.EqualTo("Idle"));
                Assert.That((bool)GetProperty(controller, "ArePackParticlesRunning"), Is.True);
                Assert.That((int)GetProperty(controller, "PackParticleCount"), Is.EqualTo(6));
                Assert.That(document.rootVisualElement.Q<VisualElement>("pack-particle-layer").childCount,
                    Is.EqualTo(ThemeParticleField.MaximumParticleCount));
                EventInfo packOpenedEvent = controllerType.GetEvent("PackOpened");
                Action<ProductDrawResult> throwingSubscriber = _ =>
                    throw new InvalidOperationException("post-commit presentation sentinel");
                packOpenedEvent.AddEventHandler(controller, throwingSubscriber);
                SendDesktopTear(interactivePack);
                Assert.That((string)GetProperty(controller, "CurrentStage"), Is.EqualTo("Opening"));
                packOpenedEvent.RemoveEventHandler(controller, throwingSubscriber);
                Assert.That(store.ProductsOpened, Is.EqualTo(1),
                    "A subscriber failure after OpenBatch must not roll back the committed result.");
                int committedSelection = (int)GetProperty(controller, "SelectedInteractivePackIndex");
                VisualElement disabledSidePack = carouselRoot.Q<VisualElement>(
                    className: "interactive-pack-carousel__slot--near-right");
                Assert.That(interactivePack.focusable, Is.False);
                Assert.That(interactivePack.tabIndex, Is.EqualTo(-1));
                Assert.That(disabledSidePack.focusable, Is.False);
                Assert.That(disabledSidePack.Q<Label>(className: "interactive-pack-carousel__slot-label")
                    .ClassListContains("is-disabled"), Is.True);
                SendTap(disabledSidePack);
                Assert.That((int)GetProperty(controller, "SelectedInteractivePackIndex"),
                    Is.EqualTo(committedSelection),
                    "Opening must disable the whole carousel, including side-pack selection actions.");
                Assert.That(InvokeBool(controller, "TearPack"), Is.False,
                    "A committed opening must never return to the state that can draw again.");

                deadline = Time.realtimeSinceStartup + 3f;
                VisualElement revealStage = document.rootVisualElement.Q<VisualElement>("reveal-stage");
                while (revealStage.resolvedStyle.display != DisplayStyle.Flex && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That((bool)GetProperty(controller, "ArePackParticlesRunning"), Is.False);
                VisualElement cardBack = revealStage.Q<VisualElement>(className: "gacha-reveal-card__back");
                Assert.That(cardBack.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That(cardBack.worldBound.height, Is.GreaterThan(100f));
                Assert.That(revealStage.Q<VisualElement>("reveal-art-slot").resolvedStyle.display,
                    Is.EqualTo(DisplayStyle.None), "The next printing must remain hidden until its first reveal.");

                int openedCardCount = (int)GetProperty(controller, "LastOpenedCardCount");
                Assert.That(openedCardCount, Is.EqualTo(11));
                ApplicationServices.Languages.SelectUiLanguage("zh");
                yield return WaitForLocalizedUi(() => document.rootVisualElement.Q<Label>("reveal-progress").text == "第 0 / 11 张", "Chinese reveal progress");
                Assert.That(document.rootVisualElement.Q<Label>("reveal-progress").text, Is.EqualTo("第 0 / 11 张"));
                Assert.That(ActionText(document.rootVisualElement, "reveal-next-button"), Is.EqualTo("翻开第一张"));
                ApplicationServices.Languages.SelectUiLanguage("en");
                yield return WaitForLocalizedUi(() => document.rootVisualElement.Q<Label>("reveal-progress").text == "0 of 11 cards", "English reveal progress");
                Assert.That(document.rootVisualElement.Q<Label>("reveal-progress").text, Is.EqualTo("0 of 11 cards"));
                Assert.That(ActionText(document.rootVisualElement, "reveal-next-button"), Is.EqualTo("Reveal first card"));
                Assert.That(store.ProductsOpened, Is.EqualTo(1));
                Assert.That(store.TotalCards, Is.EqualTo(openedCardCount));
                Assert.That(cues, Does.Contain(FeedbackCue.PackOpen));

                for (int index = 0; index < openedCardCount; index++)
                {
                    Assert.That(InvokeBool(controller, "RevealNextCard"), Is.True);
                    yield return new WaitForSecondsRealtime(0.28f);
                }

                deadline = Time.realtimeSinceStartup + 4f;
                while ((int)GetProperty(controller, "CachedTextureCount") == 0 && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That((int)GetProperty(controller, "RevealedCount"), Is.EqualTo(openedCardCount));
                Assert.That(cardBack.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Assert.That(bottomNavigation.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Assert.That(document.rootVisualElement.Q<VisualElement>("reveal-card").resolvedStyle.alignSelf,
                    Is.EqualTo(Align.Center));
                Assert.That((int)GetProperty(controller, "CachedTextureCount"), Is.GreaterThan(0));
                long cachedBytes = (long)GetProperty(controller, "CachedTextureBytes");
                long budgetBytes = (long)GetProperty(controller, "CachedTextureBudgetBytes");
                Assert.That(cachedBytes, Is.GreaterThan(0L));
                Assert.That(cachedBytes, Is.LessThanOrEqualTo(budgetBytes));
                Assert.That((bool)GetProperty(controller, "IsCurrentRevealHighlighted"), Is.True);
                Assert.That((bool)GetProperty(controller, "AreRevealParticlesRunning"), Is.True);
                Assert.That((int)GetProperty(controller, "RevealParticleCount"), Is.EqualTo(10));
                Assert.That(document.rootVisualElement.Q<VisualElement>("reveal-aura")
                    .ClassListContains("is-highlighted"), Is.True);
                Assert.That(cues.Count(cue => cue == FeedbackCue.CardFlip), Is.EqualTo(openedCardCount));
                Assert.That(cues, Does.Contain(FeedbackCue.RareReveal));
                if (visualCapture != null)
                {
                    var revealArt = GetPrivateField(controller, "revealImage") as AsyncCardImageView;
                    Assert.That(revealArt, Is.Not.Null);
                    yield return visualCapture.Capture("gacha-single-card", "Revealing; current single-card view after 11 reveals in one pack",
                        revealStage, revealArt);
                }

                Assert.That(InvokeBool(controller, "RevealNextCard"), Is.True);
                yield return null;
                Assert.That((bool)GetProperty(controller, "IsSummaryVisible"), Is.True);
                Assert.That(bottomNavigation.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                Assert.That((bool)GetProperty(controller, "AreRevealParticlesRunning"), Is.False);
                Assert.That(cues, Does.Contain(FeedbackCue.CollectionNew));
                var accessibility = (MobileAccessibilitySession)typeof(MobileAccessibility)
                    .GetField("session", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
                VisualElement summaryArtwork = document.rootVisualElement.Q<VisualElement>("summary-artwork");
                var resultPreviews = (List<AsyncCardImageView>)GetPrivateField(controller, "summaryPreviews");
                Assert.That(resultPreviews.Count, Is.EqualTo(3));
                Assert.That(resultPreviews.Select(preview => preview.Printing.Id).Distinct().Count(), Is.EqualTo(3));
                deadline = Time.realtimeSinceStartup + 5f;
                while (resultPreviews.Any(preview => preview.State == AsyncCardImageState.Loading) &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(resultPreviews.Any(preview => preview.State == AsyncCardImageState.Ready), Is.True);
                ScrollView resultsList = document.rootVisualElement.Q<ScrollView>("summary-list");
                VisualElement firstResult = resultsList[0];
                yield return WaitForResultThumbnail(firstResult);
                Assert.That(ActionText(document.rootVisualElement, "summary-collection-button"),
                    Is.EqualTo(CardUiText.Get("home.collection.title")));
                if (visualCapture != null)
                    yield return visualCapture.Capture("gacha-printing-summary", "One saved pack; visible printing previews; full ordered result rows", summaryArtwork);
                AssertSummaryReadingOrder(document.rootVisualElement, accessibility, openedCardCount);
                ApplicationServices.Languages.SelectUiLanguage("zh");
                yield return WaitForLocalizedUi(() => document.rootVisualElement.Q<Label>("summary-title").text == "开包完成", "Chinese summary title");
                Assert.That(document.rootVisualElement.Q<Label>("summary-title").text, Is.EqualTo("开包完成"));
                Assert.That(document.rootVisualElement.Q<Label>("summary-metadata").text, Does.Contain("张卡牌"));
                AssertSummaryReadingOrder(document.rootVisualElement, accessibility, openedCardCount);
                ApplicationServices.Languages.SelectUiLanguage("en");
                yield return WaitForLocalizedUi(() => document.rootVisualElement.Q<Label>("summary-title").text == "Pack complete", "English summary title");
                Assert.That(document.rootVisualElement.Q<Label>("summary-title").text, Is.EqualTo("Pack complete"));
                Assert.That(document.rootVisualElement.Q<Label>("summary-metadata").text, Does.Contain("cards"));
                Assert.That(ActionText(document.rootVisualElement, "open-again-button"), Is.EqualTo("Open another"));

                string frozenLanguage = (string)GetProperty(controller, "FrozenContentLanguageId");
                string firstSummaryName = document.rootVisualElement
                    .Q<ScrollView>("summary-list").contentContainer
                    .Q<Label>(className: "gacha-summary-row__name").text;
                UniversalCatalog runtimeCatalog = GetPrivateField(controller, "catalog") as UniversalCatalog;
                ApplicationServices.Languages.SelectContentLanguage("ja", runtimeCatalog);
                yield return null;
                Assert.That((string)GetProperty(controller, "CurrentStage"), Is.EqualTo("Summary"));
                Assert.That((bool)GetProperty(controller, "IsSummaryVisible"), Is.True);
                Assert.That((string)GetProperty(controller, "FrozenContentLanguageId"), Is.EqualTo(frozenLanguage));
                Assert.That(document.rootVisualElement.Q<ScrollView>("summary-list").contentContainer
                    .Q<Label>(className: "gacha-summary-row__name").text, Is.EqualTo(firstSummaryName));
                UIFeedbackService.Configure(true, false, 1f, false);
                SendTap(document.rootVisualElement.Q<VisualElement>("open-again-button"));
                yield return null;
                Assert.That((string)GetProperty(controller, "CurrentStage"), Is.EqualTo("Selection"));
                Assert.That((string)GetProperty(controller, "FrozenContentLanguageId"), Is.Null);
                Assert.That((bool)GetProperty(controller, "IsConfirmationVisible"), Is.True);
                Assert.That(document.rootVisualElement.Q<Label>("sheet-body").text, Does.Contain(CardUiText.Get("language.ja")));
                Assert.That(document.rootVisualElement.Q<Label>("sheet-body").text, Does.Not.Contain("Card language: ja"));
                yield return null;
                SendTap(confirmation.Confirm.Root);
                yield return null;
                Assert.That((string)GetProperty(controller, "FrozenContentLanguageId"), Is.EqualTo("ja"));
                VisualElement tearPackButton = document.rootVisualElement.Q<VisualElement>("tear-pack-button");
                packStageScroll.ScrollTo(tearPackButton);
                yield return null;
                store.ThrowOnHistoryRead = true;
                SendTap(tearPackButton);
                store.ThrowOnHistoryRead = false;
                Assert.That((string)GetProperty(controller, "CurrentStage"), Is.EqualTo("Revealing"));
                Assert.That((bool)GetProperty(controller, "ArePackParticlesRunning"), Is.False);
                Assert.That((bool)GetProperty(controller, "AreRevealParticlesRunning"), Is.False);
                deadline = Time.realtimeSinceStartup + 3f;
                while (revealStage.resolvedStyle.display != DisplayStyle.Flex &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(InvokeBool(controller, "RevealAllCards"), Is.True);
                yield return null;
                Assert.That(store.GetOpeningHistory(1).Single().LanguageId, Is.EqualTo("ja"));
                UIFeedbackService.Configure(false, true, 1f, true);
                ApplicationServices.Languages.SelectContentLanguage(originalContentLanguage, runtimeCatalog);
                yield return null;
                InvokePrivate(controller, "ShowSelectionPage");
                yield return null;
                string japanese = CardUiText.Get("language.ja");
                var history = document.rootVisualElement.Q<VisualElement>("opening-history");
                Assert.That(history.Children().OfType<Label>().Any(row => row.text.EndsWith(japanese)), Is.True);
                Assert.That(document.rootVisualElement.Q<Label>("opening-statistics").text, Does.Contain(japanese));

                int neoIndex = productList.itemsSource.Cast<ProductDefinition>()
                    .Select((product, index) => new { product, index })
                    .Single(pair => pair.product.SetId.EndsWith(":neo1", StringComparison.Ordinal))
                    .index;
                productList.SetSelection(neoIndex);
                yield return null;
                Assert.That((string)GetProperty(controller, "SelectedRuleProfileId"),
                    Is.EqualTo("pokemon-neo1-first-edition-psa-v1"));
                Assert.That((int)GetProperty(controller, "SelectedRuleEvidenceCount"), Is.EqualTo(1));
                Assert.That(document.rootVisualElement.Q<VisualElement>("rule-source-list").childCount,
                    Is.EqualTo(1));
                string ruleNotice = document.rootVisualElement.Q<Label>("rule-notice").text;
                Assert.That(ruleNotice.Contains("First Edition") || ruleNotice.Contains("第一版"), Is.True);
                Assert.That((string)GetProperty(controller, "SelectedThemeId"),
                    Is.EqualTo("pokemon-neo1-forest"));
                Assert.That(document.rootVisualElement.Q<VisualElement>("gacha-opening")
                    .ClassListContains("gacha-theme--forest"), Is.True);

                Assert.That(InvokeBool(controller, "PrepareSelectedProduct"), Is.True);
                packStageScroll.ScrollTo(tearPackButton);
                yield return null;
                SendTap(tearPackButton);
                InvokePrivate(controller, "OnApplicationPause", true);
                Assert.That((string)GetProperty(controller, "CurrentStage"), Is.EqualTo("Revealing"));
                Assert.That((bool)GetProperty(controller, "ArePackParticlesRunning"), Is.False);
                yield return new WaitForSecondsRealtime(0.35f);
                Assert.That((string)GetProperty(controller, "CurrentStage"), Is.EqualTo("Revealing"));
                deadline = Time.realtimeSinceStartup + 3f;
                while (revealStage.resolvedStyle.display != DisplayStyle.Flex && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That((int)GetProperty(controller, "LastOpenedCardCount"), Is.EqualTo(11));
                Assert.That(store.LastCommittedIds.Count, Is.EqualTo(11));
                Assert.That(store.LastCommittedIds.All(id => id.Contains("first-edition")), Is.True);

                VisualElement revealAll = document.rootVisualElement.Q<VisualElement>("reveal-all-button");
                Assert.That(revealAll, Is.Not.Null);
                Assert.That(revealAll.ClassListContains("gacha-button--quiet"), Is.True);
                ((ScrollView)revealStage).ScrollTo(revealAll);
                yield return null;
                int countBeforeOverview = store.ProductsOpened;
                int progressBeforeOverview = (int)GetProperty(controller, "RevealedCount");
                SendTap(revealAll);
                yield return null;
                Assert.That((string)GetProperty(controller, "CurrentStage"), Is.EqualTo("RevealOverview"));
                Assert.That(store.ProductsOpened, Is.EqualTo(countBeforeOverview));
                VisualElement overview = document.rootVisualElement.Q<VisualElement>("reveal-overview");
                VisualElement overviewGrid = overview.Q<VisualElement>("reveal-overview-grid");
                VisualElement resultAction = overview.Q<VisualElement>("reveal-overview-results");
                Assert.That(bottomNavigation.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Assert.That(resultAction.worldBound.height, Is.GreaterThanOrEqualTo(48f));
                AssertContained(safeContent, resultAction.worldBound, "overview results action");
                Assert.That(overviewGrid.childCount, Is.EqualTo(store.LastCommittedIds.Count));
                accessibility.Refresh();
                MobileAccessibilityNodeData[] overviewNodes = accessibility.Model.Nodes.ToArray();
                MobileAccessibilityNodeData[] overviewCards = overviewNodes.Where(node =>
                    node.Id.StartsWith("gacha/reveal-overview-card/", StringComparison.Ordinal)).ToArray();
                Assert.That(overviewCards, Has.Length.EqualTo(overviewGrid.childCount));
                for (int index = 0; index < overviewCards.Length; index++)
                {
                    PrintingDefinition printing = runtimeCatalog.Printings[store.LastCommittedIds[index]];
                    string printedName = printing.GetDisplayName(printing.Identity.LanguageId);
                    Assert.That(overviewGrid[index].Q<Label>(className: "gacha-summary-row__name").text,
                        Is.EqualTo(printedName));
                    Assert.That(overviewCards[index].Id, Is.EqualTo($"gacha/reveal-overview-card/{index}"));
                    Assert.That(overviewCards[index].Label, Does.StartWith(printedName));
                    Assert.That(overviewCards[index].Role, Is.EqualTo(MobileAccessibilityRole.Text));
                    Assert.That(overviewCards[index].CanActivate, Is.False);
                }
                Assert.That(Array.FindIndex(overviewNodes, node => node.Id == "gacha/reveal-overview-results"),
                    Is.GreaterThan(Array.IndexOf(overviewNodes, overviewCards[^1])));
                if (visualCapture != null)
                    yield return visualCapture.Capture("gacha-reveal-overview",
                        "Visible single-pack grid in draw order, with the detailed result action", overview);

                Label overviewTitle = document.rootVisualElement.Q<Label>("gacha-title");
                Assert.That(overviewTitle.text, Is.EqualTo("Cards from this pack"));
                Label overviewMetadata = overview.Q<Label>("reveal-overview-metadata");
                float overviewFontSize = overviewMetadata.resolvedStyle.fontSize;
                Label wideName = overviewGrid[0].Q<Label>(className: "gacha-summary-row__name");
                string originalName = wideName.text;
                wideName.text = "Whimsicott";
                viewport.style.width = 520f;
                viewport.style.height = 840f;
                fontScale.Set(2f);
                ApplicationServices.Languages.SelectUiLanguage("zh");
                yield return WaitForLocalizedUi(() => overviewTitle.text == "这一包的收获", "Chinese overview title");
                Assert.That(overviewMetadata.text, Does.Contain("张卡牌"));
                ApplicationServices.Languages.SelectUiLanguage("ja");
                yield return WaitForLocalizedUi(() => overviewTitle.text == "このパックで出会ったカード", "Japanese overview title");
                Assert.That(overviewMetadata.resolvedStyle.fontSize, Is.GreaterThan(overviewFontSize * 1.8f));
                float wordWidth = wideName.MeasureTextSize(wideName.text, 0f, VisualElement.MeasureMode.Undefined,
                    0f, VisualElement.MeasureMode.Undefined).x;
                Assert.That(wideName.contentRect.width, Is.GreaterThanOrEqualTo(wordWidth - 0.5f),
                    $"Long card name: word={wordWidth}; label={wideName.contentRect.width}; " +
                    $"tile={overviewGrid[0].layout.width}; viewport={overviewGrid.layout.width}");
                Rect shortSafeContent = InsetRect(safeArea.worldBound, safeArea.resolvedStyle);
                AssertContained(shortSafeContent, resultAction.worldBound, "large-text overview results action");
                ScrollView overviewScroll = overview.Q<ScrollView>("reveal-overview-scroll");
                VisualElement lastCard = overviewGrid[overviewGrid.childCount - 1];
                overviewScroll.ScrollTo(lastCard);
                yield return null;
                Assert.That(overviewScroll.contentViewport.worldBound.Overlaps(lastCard.worldBound), Is.True);
                AssertContained(shortSafeContent, resultAction.worldBound, "overview action after scrolling");
                wideName.text = originalName;
                viewport.style.width = 720f;
                viewport.style.height = 1600f;
                fontScale.Set(1f);
                ApplicationServices.Languages.SelectUiLanguage("en");
                yield return WaitForLocalizedUi(() => overviewTitle.text == "Cards from this pack", "restored English overview title");

                Assert.That(InvokeBool(controller, "TryHandleBack"), Is.True);
                yield return null;
                Assert.That((string)GetProperty(controller, "CurrentStage"), Is.EqualTo("Revealing"));
                Assert.That((int)GetProperty(controller, "RevealedCount"), Is.EqualTo(progressBeforeOverview));
                Assert.That(store.ProductsOpened, Is.EqualTo(countBeforeOverview));
                Assert.That(overviewGrid.childCount, Is.Zero);
                SendTap(revealAll);
                yield return null;
                SendTap(resultAction);
                yield return null;
                Assert.That((int)GetProperty(controller, "RevealedCount"), Is.EqualTo(11));
                Assert.That((bool)GetProperty(controller, "IsSummaryVisible"), Is.True);
                Assert.That(store.ProductsOpened, Is.EqualTo(countBeforeOverview));
                Assert.That(InvokeBool(controller, "RevealAllCards"), Is.False);

                VisualElement summaryProducts =
                    document.rootVisualElement.Q<VisualElement>("back-to-products-button");
                deadline = Time.realtimeSinceStartup + 1f;
                while (summaryProducts.worldBound.height < 48f && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(summaryProducts.worldBound.height, Is.GreaterThanOrEqualTo(48f));
                SendTap(summaryProducts);
                yield return null;
                Assert.That((string)GetProperty(controller, "CurrentStage"), Is.EqualTo("Selection"));
                deadline = Time.realtimeSinceStartup + 1f;
                do
                {
                    selectedScroll.ScrollTo(prepareTen);
                    yield return null;
                } while (!selectedScroll.contentViewport.worldBound.Contains(prepareTen.worldBound.center) &&
                         Time.realtimeSinceStartup < deadline);
                Assert.That(selectedScroll.contentViewport.worldBound.Contains(prepareTen.worldBound.center), Is.True);
                SendTap(prepareTen);
                yield return null;
                yield return null;
                Assert.That((bool)GetProperty(controller, "IsConfirmationVisible"), Is.True);
                VisualElement confirmTen = confirmation.Confirm.Root;
                SendTap(confirmTen);
                SendTap(confirmTen);
                yield return null;
                Assert.That((int)GetProperty(controller, "PreparedProductCount"), Is.EqualTo(10));
                Assert.That(document.rootVisualElement.Q<Label>("pack-hint").text,
                    Does.Contain("first of 10 packs"));
                packStageScroll.ScrollTo(tearPackButton);
                yield return null;
                SendTap(tearPackButton);
                deadline = Time.realtimeSinceStartup + 3f;
                while (revealStage.resolvedStyle.display != DisplayStyle.Flex && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That((int)GetProperty(controller, "LastOpenedProductCount"), Is.EqualTo(10));
                Assert.That((int)GetProperty(controller, "LastOpenedCardCount"), Is.EqualTo(110));
                Assert.That(store.ProductsOpened, Is.EqualTo(13));
                ((ScrollView)revealStage).ScrollTo(revealAll);
                yield return null;
                SendTap(revealAll);
                yield return null;
                Assert.That((string)GetProperty(controller, "CurrentStage"), Is.EqualTo("Summary"));
                Assert.That(document.rootVisualElement.Q<Label>("summary-title").text,
                    Is.EqualTo("Batch complete"));
                Assert.That(document.rootVisualElement.Q<Label>("summary-metadata").text,
                    Does.Contain("10 packs").And.Contain("110 cards"));
                Assert.That(ActionText(document.rootVisualElement, "open-again-button"), Is.EqualTo("Open 10 again"));
                Assert.That(resultPreviews.Count, Is.EqualTo(3));
                AssertSummaryReadingOrder(document.rootVisualElement, accessibility, 110);
                yield return WaitForResultThumbnail(resultsList[0]);
                Assert.That(resultsList.Query<VisualElement>(className: "async-card-image").ToList().Count,
                    Is.LessThan(resultsList.childCount));
                VisualElement laterResult = resultsList[90];
                resultsList.ScrollTo(laterResult);
                yield return WaitForResultThumbnail(laterResult);
                Assert.That(resultsList[0].Q<VisualElement>("async-card-image"), Is.Null);
                resultsList.scrollOffset = Vector2.zero;
                yield return WaitForResultThumbnail(resultsList[0]);
                Assert.That((int)GetProperty(controller, "RecentHistoryCount"), Is.EqualTo(4));
                Assert.That(document.rootVisualElement.Q<Label>("opening-statistics").text,
                    Does.Contain("13 packs").And.Contain("137 cards"));
                Assert.That(document.rootVisualElement.Q<VisualElement>("opening-history").childCount,
                    Is.EqualTo(4));
                Assert.That(cues.Count(cue => cue == FeedbackCue.PackOpen), Is.EqualTo(4));
                if (visualCapture != null)
                    yield return visualCapture.Capture("gacha-ten-pack-summary", "Summary; existing test completed 10 packs and 110 cards",
                        document.rootVisualElement.Q<VisualElement>("summary-stage"));

                // Keep the ten-pack results visible through a short-screen and large-text transition.
                float tallPreview = summaryArtwork.resolvedStyle.height;
                var topInset = safeArea.style.paddingTop;
                var bottomInset = safeArea.style.paddingBottom;
                safeArea.style.paddingTop = 8f;
                safeArea.style.paddingBottom = 8f;
                viewport.style.height = 840f;
                fontScale.Set(2f);
                foreach (string language in new[] { "zh", "ja" })
                {
                    ApplicationServices.Languages.SelectUiLanguage(language);
                    string expectedTitle = language == "zh" ? "十连完成" : "連続開封完了";
                    yield return WaitForLocalizedUi(() => pageRoot.Q<Label>("summary-title").text == expectedTitle,
                        language + " ten-pack title");
                    resultsList.scrollOffset = Vector2.zero;
                    yield return null;
                    yield return null;
                    Rect clip = resultsList.contentViewport.worldBound;
                    Debug.Log($"Ten-pack {language} preview={summaryArtwork.worldBound} viewport={clip} " +
                        $"first={resultsList[0].worldBound} last={resultsList[resultsList.childCount - 1].worldBound} " +
                        $"actions={pageRoot.Q(className: "gacha-summary__actions").worldBound}");
                    AssertContained(clip, resultsList[0].worldBound, language + " first result");
                    foreach (string part in new[] { "thumbnail", "name", "metadata", "badge" })
                    {
                        Rect bounds = resultsList[0].Q(className: "gacha-summary-row__" + part).worldBound;
                        Assert.That(bounds.width * bounds.height, Is.GreaterThan(0f), language + " " + part);
                        AssertContained(clip, bounds, language + " first " + part);
                    }
                    Label newBadge = resultsList.Q<Label>(className: "is-new");
                    Assert.That(newBadge, Is.Not.Null);
                    Assert.That(newBadge.text, Is.EqualTo(language == "zh" ? "新卡" : "NEW"));
                    resultsList.ScrollTo(newBadge.parent);
                    yield return null;
                    AssertContained(resultsList.contentViewport.worldBound, newBadge.worldBound, language + " new badge");
                    Rect safe = InsetRect(safeArea.worldBound, safeArea.resolvedStyle);
                    foreach (string action in new[] { "summary-collection-button", "open-again-button", "summary-opening-history-button" })
                    {
                        VisualElement button = pageRoot.Q(action);
                        Debug.Log($"{language} {action} button={button.worldBound} text={button.Q<Label>().worldBound}");
                        AssertContained(safe, button.worldBound, language + " " + action);
                        AssertContained(button.worldBound, button.Q<Label>().worldBound, language + " " + action + " text");
                    }
                    VisualElement finalRow = resultsList[resultsList.childCount - 1];
                    resultsList.ScrollTo(finalRow);
                    yield return null;
                    AssertContained(resultsList.contentViewport.worldBound, finalRow.worldBound, language + " last result");

                    // Force a wrapped title on a non-leading row independently of the random draw.
                    Label finalName = finalRow.Q<Label>(className: "gacha-summary-row__name");
                    Label finalMetadata = finalRow.Q<Label>(className: "gacha-summary-row__metadata");
                    string previousName = finalName.text;
                    string previousMetadata = finalMetadata.text;
                    try
                    {
                        finalName.text = "Test\nCard";
                        finalMetadata.text = "#110\nNormal";
                        yield return null;
                        yield return null;
                        resultsList.ScrollTo(finalRow);
                        yield return null;
                        Rect wrappedClip = resultsList.contentViewport.worldBound;
                        Debug.Log($"Wrapped result {language} viewport={wrappedClip} row={finalRow.worldBound} " +
                            $"name={finalName.worldBound} metadata={finalMetadata.worldBound}");
                        Assert.That(finalName.worldBound.height, Is.GreaterThan(finalName.resolvedStyle.fontSize * 2f));
                        AssertContained(wrappedClip, finalRow.worldBound, language + " wrapped result");
                        foreach (string part in new[] { "thumbnail", "name", "metadata", "badge" })
                            AssertContained(wrappedClip, finalRow.Q(className: "gacha-summary-row__" + part).worldBound,
                                language + " wrapped " + part);
                    }
                    finally
                    {
                        finalName.text = previousName;
                        finalMetadata.text = previousMetadata;
                    }
                }
                resultsList.scrollOffset = Vector2.zero;
                viewport.style.height = 1600f;
                safeArea.style.paddingTop = topInset;
                safeArea.style.paddingBottom = bottomInset;
                fontScale.Set(1f);
                ApplicationServices.Languages.SelectUiLanguage("en");
                yield return WaitForLocalizedUi(() => pageRoot.Q<Label>("summary-title").text == "Batch complete" &&
                    Mathf.Abs(summaryArtwork.resolvedStyle.height - tallPreview) < 1f &&
                    pageRoot.Q<Label>("gacha-title").worldBound.height > 0f, "Restore tall summary preview");
                Assert.That(store.ProductsOpened, Is.EqualTo(13));
                Assert.That(pageRoot.Q<Label>("gacha-title").worldBound.height, Is.GreaterThan(0f));

                VisualElement historyButton = document.rootVisualElement.Q("summary-opening-history-button");
                Assert.That(historyButton.Q<Label>().text, Is.EqualTo("Opening history"));
                SendTap(historyButton);
                yield return WaitForLocalizedUi(() => document.rootVisualElement.Q<Label>("gacha-title").text ==
                    "Opening history", "opening history from the real results button");
                var historyPage = document.rootVisualElement.Q("gacha-opening-history-page");
                var historyList = historyPage.Q<ListView>("gacha-opening-history-list");
                var records = historyList.itemsSource.Cast<ProductOpeningHistoryEntry>().ToArray();
                Assert.That(records.Select(entry => entry.TransactionId),
                    Is.EqualTo(store.GetOpeningHistory(4).Select(entry => entry.TransactionId)));
                Assert.That(records[0].ProductCount, Is.EqualTo(10));
                Assert.That(records[0].CardCount, Is.EqualTo(110));
                Assert.That(resultsList.childCount, Is.EqualTo(110));
                yield return WaitForLocalizedUi(() => historyList.Q<Label>(className: "gacha-history-group") != null,
                    "Opening history renders its newest group");
                Assert.That(historyList.Q<Label>(className: "gacha-history-group").text, Is.EqualTo("Most recent"));
                Assert.That(historyList.Query<Label>().ToList().Any(label =>
                    label.text == "Individual card results are unavailable for this record."), Is.True);
                Assert.That(historyList.Query<VisualElement>(name: "gacha-opening-history-view-cards").ToList().All(action =>
                    action.resolvedStyle.display == DisplayStyle.None), Is.True);
                accessibility.Refresh();
                Assert.That(accessibility.Model.Nodes.Any(node =>
                    node.Id.StartsWith("gacha/opening-record/", StringComparison.Ordinal)), Is.True);
                if (visualCapture != null)
                    yield return visualCapture.Capture("gacha-opening-history", "Saved opening history from the result page",
                        historyPage);

                ApplicationServices.Languages.SelectUiLanguage("zh");
                yield return WaitForLocalizedUi(() => document.rootVisualElement.Q<Label>("gacha-title").text ==
                    "开包记录", "Chinese opening history");
                ApplicationServices.Languages.SelectUiLanguage("ja");
                yield return WaitForLocalizedUi(() => document.rootVisualElement.Q<Label>("gacha-title").text ==
                    "開封履歴", "Japanese opening history");
                ApplicationServices.Languages.SelectUiLanguage("en");
                yield return WaitForLocalizedUi(() => document.rootVisualElement.Q<Label>("gacha-title").text ==
                    "Opening history", "English opening history");
                Assert.That(InvokeBool(controller, "TryHandleBack"), Is.True);
                yield return null;
                Assert.That(document.rootVisualElement.Q<Label>("summary-title").text, Is.EqualTo("Batch complete"));
                Assert.That(resultsList.childCount, Is.EqualTo(110));
                Assert.That(store.ProductsOpened, Is.EqualTo(13));
                Assert.That(store.GetOpeningHistory(4).Select(entry => entry.TransactionId),
                    Is.EqualTo(records.Select(entry => entry.TransactionId)));

                InvokePrivate(controller, "ShowSelectionPage");
                yield return null;
                accessibility.Refresh();
                Assert.That(accessibility.Model.Nodes.Any(node =>
                    node.Id.StartsWith("gacha/summary-card/", StringComparison.Ordinal)), Is.False);
                Assert.That(document.rootVisualElement.Q<ScrollView>("summary-list").childCount, Is.Zero);
                Assert.That(summaryArtwork.childCount, Is.Zero);
                Assert.That(resultPreviews, Is.Empty);
                int productsBeforeMalformedCommit = store.ProductsOpened;
                store.ReturnMismatchedAwardsOnce = true;
                Assert.That(InvokeBool(controller, "PrepareSelectedProduct"), Is.True);
                InteractivePackView malformedPack = document.rootVisualElement
                    .Q<VisualElement>(className: "interactive-pack-carousel__slot--selected")
                    .Q<InteractivePackView>();
                packStageScroll.ScrollTo(malformedPack);
                yield return null;
                Assert.That(malformedPack.AcceptFromAccessibleAction(), Is.True);
                Assert.That((string)GetProperty(controller, "CurrentStage"), Is.EqualTo("CommittedFailure"));
                Assert.That(store.ProductsOpened, Is.EqualTo(productsBeforeMalformedCommit + 1),
                    "The malformed presentation fixture still represents an irreversible inventory commit.");
                Assert.That(malformedPack.AcceptFromAccessibleAction(), Is.False);
                Assert.That(InvokeBool(controller, "TearPack"), Is.False,
                    "A reveal-entry mismatch after commit must never make the draw repeatable.");

                int routeCalls = 0;
                string requestedScene = null;
                sceneLoaderOverride.SetValue(null, (Action<string>)(sceneName =>
                {
                    routeCalls++;
                    requestedScene = sceneName;
                }));
                SendTap(document.rootVisualElement.Q<VisualElement>("nav-gacha"));
                yield return null;
                Assert.That(routeCalls, Is.Zero);
                SendTap(document.rootVisualElement.Q<VisualElement>("nav-content"));
                SendTap(document.rootVisualElement.Q<VisualElement>("nav-settings"));
                yield return null;
                Assert.That(routeCalls, Is.EqualTo(1));
                Assert.That(requestedScene, Is.EqualTo("006_ContentScene"));
                Assert.That(document.rootVisualElement.Q<VisualElement>("nav-content")
                    .Q<VisualElement>("action-selection-indicator").ClassListContains("is-selected"), Is.True);
                Assert.That(document.rootVisualElement.Q<VisualElement>("nav-gacha")
                    .Q<VisualElement>("action-selection-indicator").ClassListContains("is-selected"), Is.False);
            }
            finally
            {
                visualCapture?.Dispose();
                if (!string.IsNullOrWhiteSpace(originalUiLanguage) && ApplicationServices.IsConfigured)
                    ApplicationServices.Languages.SelectUiLanguage(originalUiLanguage);
                if (!string.IsNullOrWhiteSpace(originalContentLanguage) && ApplicationServices.IsConfigured)
                {
                    UniversalCatalog installed = ApplicationServices.Catalog.Catalog;
                    if (installed != null)
                        ApplicationServices.Languages.SelectContentLanguage(originalContentLanguage, installed);
                }
                UIFeedbackService.FeedbackPlayed -= cues.Add;
                storeOverride.SetValue(null, null);
                sceneLoaderOverride.SetValue(null, null);
                UIFeedbackService.Configure(
                    originalReduceMotion,
                    originalHaptics,
                    originalAnimationSpeed,
                    originalSound);
            }
        }

#if UNITY_EDITOR
        [UnityTest]
        public IEnumerator DefaultStore_RecoveryLockKeepsPackPreparedUntilRetry() =>
            VerifyFailedOpening(true);

        [UnityTest]
        public IEnumerator DefaultStore_TemporaryWriteFailureKeepsPackPreparedUntilRetry() =>
            VerifyFailedOpening(false);

        [UnityTest]
        public IEnumerator DefaultStore_ResumesCommittedRevealAndHistoryWithoutASecondDraw()
        {
            const string preference = "gacha.opening.presentation";
            Type controllerType = Type.GetType("GachaViewController, Gacha.Runtime.Controllers", true);
            PropertyInfo catalogOverride = controllerType.GetProperty("CatalogProviderOverride");
            object previousCatalog = catalogOverride.GetValue(null);
            bool previousReduceMotion = UIFeedbackService.ReduceMotion;
            string previousProgress = PlayerPrefs.GetString(preference, string.Empty);
            bool hadProgress = PlayerPrefs.HasKey(preference);
            using var save = new IsolatedPlayerSave();
            save.Initialize();
            try
            {
                PlayerPrefs.DeleteKey(preference);
                UIFeedbackService.Configure(true, UIFeedbackService.HapticsEnabled,
                    UIFeedbackService.AnimationSpeed, UIFeedbackService.SoundEnabled);
                catalogOverride.SetValue(null, new OpeningCatalog());
                yield return SceneManager.LoadSceneAsync("003_GachaScene", LoadSceneMode.Single);
                var controller = (Component)UnityEngine.Object.FindFirstObjectByType(controllerType);
                yield return WaitForLocalizedUi(() => (bool)GetProperty(controller, "IsReady"), "Opening ready");
                Assert.That(GetProperty(controller, "CurrentStage"), Is.EqualTo("Selection"));
                Assert.That(InvokeBool(controller, "PrepareSelectedProduct"), Is.True);
                Assert.That(InvokeBool(controller, "TearPack"), Is.True);
                yield return WaitForLocalizedUi(() => (string)GetProperty(controller, "CurrentStage") == "Revealing",
                    "New opening committed");
                Assert.That(InvokeBool(controller, "RevealNextCard"), Is.True);
                yield return WaitForLocalizedUi(() => PlayerPrefs.GetString(preference, string.Empty)
                    .EndsWith(":1:reveal", StringComparison.Ordinal), "First fully displayed reveal saved");

                var service = (ProductOpeningService)GetPrivateField(controller, "openingService");
                ProductOpeningHistoryEntry original = service.GetOpeningHistory().Single();
                int cardCount = original.CardCount;
                string snapshot = save.InventorySnapshot;
                string firstName = controller.GetComponent<UIDocument>().rootVisualElement.Q<Label>("reveal-name").text;
                save.VerifyReload(1);

                yield return SceneManager.LoadSceneAsync("003_GachaScene", LoadSceneMode.Single);
                controller = (Component)UnityEngine.Object.FindFirstObjectByType(controllerType);
                yield return WaitForLocalizedUi(() => (string)GetProperty(controller, "CurrentStage") == "Recovery",
                    "Saved opening entry restored");
                Assert.That(((MobileActionControl)GetPrivateField(controller, "recoveryHistoryAction")).TryActivate(),
                    Is.True);
                Assert.That(GetProperty(controller, "CurrentStage"), Is.EqualTo("History"));
                var history = controller.GetComponent<UIDocument>().rootVisualElement.Q<ListView>(
                    "gacha-opening-history-list");
                Assert.That(history.itemsSource.Cast<ProductOpeningHistoryEntry>().Single().TransactionId,
                    Is.EqualTo(original.TransactionId));
                Assert.That(InvokeBool(controller, "TryHandleBack"), Is.True);
                Assert.That(GetProperty(controller, "CurrentStage"), Is.EqualTo("Recovery"));
                Assert.That(((MobileActionControl)GetPrivateField(controller, "recoveryContinueAction")).TryActivate(),
                    Is.True);
                Assert.That(GetProperty(controller, "CurrentStage"), Is.EqualTo("Revealing"));
                Assert.That(GetProperty(controller, "RevealedCount"), Is.EqualTo(1));
                Assert.That(controller.GetComponent<UIDocument>().rootVisualElement.Q<Label>("reveal-name").text,
                    Is.EqualTo(firstName));
                Assert.That(InvokeBool(controller, "TearPack"), Is.False);
                Assert.That(save.InventorySnapshot, Is.EqualTo(snapshot));

                yield return SceneManager.LoadSceneAsync("003_GachaScene", LoadSceneMode.Single);
                controller = (Component)UnityEngine.Object.FindFirstObjectByType(controllerType);
                yield return WaitForLocalizedUi(() => (string)GetProperty(controller, "CurrentStage") == "Recovery",
                    "Interrupted resumed presentation remains available");
                Assert.That(((MobileActionControl)GetPrivateField(controller, "recoveryResultsAction")).TryActivate(),
                    Is.True);
                Assert.That(GetProperty(controller, "CurrentStage"), Is.EqualTo("Summary"));
                Assert.That(controller.GetComponent<UIDocument>().rootVisualElement.Q<ScrollView>("summary-list").childCount,
                    Is.EqualTo(cardCount));
                Assert.That(PlayerPrefs.GetString(preference), Is.EqualTo(original.TransactionId + ":" + cardCount + ":complete"));
                Assert.That(save.InventorySnapshot, Is.EqualTo(snapshot));
                save.VerifyReload(1);

                yield return SceneManager.LoadSceneAsync("003_GachaScene", LoadSceneMode.Single);
                controller = (Component)UnityEngine.Object.FindFirstObjectByType(controllerType);
                yield return WaitForLocalizedUi(() => (bool)GetProperty(controller, "IsReady"), "Completed opening stays in history");
                Assert.That(GetProperty(controller, "CurrentStage"), Is.EqualTo("Selection"));
                Assert.That(save.InventorySnapshot, Is.EqualTo(snapshot));
            }
            finally
            {
                if (hadProgress) PlayerPrefs.SetString(preference, previousProgress);
                else PlayerPrefs.DeleteKey(preference);
                PlayerPrefs.Save();
                UIFeedbackService.Configure(previousReduceMotion, UIFeedbackService.HapticsEnabled,
                    UIFeedbackService.AnimationSpeed, UIFeedbackService.SoundEnabled);
                catalogOverride.SetValue(null, previousCatalog);
            }
        }

        [UnityTest]
        public IEnumerator DefaultStore_ViewingOlderResultDoesNotChangeTheNewestReveal()
        {
            const string preference = "gacha.opening.presentation";
            Type controllerType = Type.GetType("GachaViewController, Gacha.Runtime.Controllers", true);
            PropertyInfo catalogOverride = controllerType.GetProperty("CatalogProviderOverride");
            object previousCatalog = catalogOverride.GetValue(null);
            bool previousReduceMotion = UIFeedbackService.ReduceMotion;
            bool hadProgress = PlayerPrefs.HasKey(preference);
            string previousProgress = PlayerPrefs.GetString(preference);
            CoreNeutralSceneCapture visualCapture = null;
            using var save = new IsolatedPlayerSave();
            save.Initialize();
            try
            {
                PlayerPrefs.DeleteKey(preference);
                UIFeedbackService.Configure(true, UIFeedbackService.HapticsEnabled,
                    UIFeedbackService.AnimationSpeed, UIFeedbackService.SoundEnabled);
                catalogOverride.SetValue(null, new OpeningCatalog());
                yield return SceneManager.LoadSceneAsync("003_GachaScene", LoadSceneMode.Single);
                var controller = (Component)UnityEngine.Object.FindFirstObjectByType(controllerType);
                yield return WaitForLocalizedUi(() => (bool)GetProperty(controller, "IsReady"), "Opening ready");
                Assert.That(InvokeBool(controller, "PrepareSelectedProduct"), Is.True);
                Assert.That(InvokeBool(controller, "TearPack"), Is.True);
                yield return WaitForLocalizedUi(() => (string)GetProperty(controller, "CurrentStage") == "Revealing",
                    "Older opening committed");
                Assert.That(InvokeBool(controller, "RevealAllCards"), Is.True);
                var root = controller.GetComponent<UIDocument>().rootVisualElement;
                string[] olderNames = root.Q<ScrollView>("summary-list").Children()
                    .Select(row => row.Q<Label>(className: "gacha-summary-row__name").text).ToArray();
                Assert.That(InvokeBool(controller, "TryHandleBack"), Is.True);
                Assert.That(InvokeBool(controller, "PrepareTenProducts"), Is.True);
                Assert.That(InvokeBool(controller, "TearPack"), Is.True);
                yield return WaitForLocalizedUi(() => (string)GetProperty(controller, "CurrentStage") == "Revealing",
                    "Newest opening committed");
                Assert.That(InvokeBool(controller, "RevealNextCard"), Is.True);
                yield return WaitForLocalizedUi(() => PlayerPrefs.GetString(preference, string.Empty)
                    .EndsWith(":1:reveal", StringComparison.Ordinal), "Newest opening reveal saved");

                var service = (ProductOpeningService)GetPrivateField(controller, "openingService");
                ProductOpeningHistoryEntry[] records = service.GetOpeningHistory().ToArray();
                Assert.That(records.Select(entry => entry.ProductCount), Is.EqualTo(new[] { 10, 1 }));
                string newestProgress = PlayerPrefs.GetString(preference);
                Assert.That(newestProgress, Is.EqualTo(records[0].TransactionId + ":1:reveal"));
                save.VerifyReload(2);
                Assert.That(save.InventoryField<Dictionary<string, int>>("PacksOpened").Values.Single(), Is.EqualTo(11));
                string snapshot = save.InventorySnapshot;

                yield return SceneManager.LoadSceneAsync("003_GachaScene", LoadSceneMode.Single);
                controller = (Component)UnityEngine.Object.FindFirstObjectByType(controllerType);
                yield return WaitForLocalizedUi(() => (string)GetProperty(controller, "CurrentStage") == "Recovery",
                    "Newest incomplete opening restores");
                var document = controller.GetComponent<UIDocument>();
                root = document.rootVisualElement;
                var viewport = new VisualElement();
                viewport.style.width = 720f;
                viewport.style.height = 1600f;
                VisualElement host = root.Q("gacha-opening");
                root.Clear();
                root.Add(viewport);
                viewport.Add(host);
                visualCapture = CoreNeutralSceneCapture.BeginForFixedViewport(document, viewport,
                    "DefaultStore_ViewingOlderResultDoesNotChangeTheNewestReveal; local committed cards");
                yield return null;
                yield return null;
                var recovery = root.Q<ScrollView>("gacha-opening-recovery-page");
                VisualElement continueButton = recovery.Q("gacha-recovery-continue");
                VisualElement resultButton = recovery.Q("gacha-recovery-results");
                Assert.That(continueButton.worldBound.yMin,
                    Is.GreaterThan(recovery.contentViewport.worldBound.yMin + recovery.contentViewport.worldBound.height * 0.70f));
                Assert.That(recovery.contentViewport.worldBound.Contains(resultButton.worldBound.center), Is.True);
                yield return visualCapture.Capture("gacha-opening-recovery-tall", "Latest incomplete opening and bottom actions",
                    recovery);
                byte[] inventoryBeforeReview = File.ReadAllBytes(save.SavePath);
                Assert.That(((MobileActionControl)GetPrivateField(controller, "recoveryHistoryAction")).TryActivate(),
                    Is.True);
                var list = root.Q<ListView>("gacha-opening-history-list");
                list.ScrollToItem(1);
                Label olderGroup = null;
                yield return WaitForLocalizedUi(() =>
                {
                    olderGroup = list.Query<Label>(className: "gacha-history-group").ToList()
                        .FirstOrDefault(label => label.resolvedStyle.display == DisplayStyle.Flex &&
                            label.text == CardUiText.Get("gacha.history.older"));
                    return olderGroup != null;
                }, "The older group contains a bound row");
                VisualElement detailButton = olderGroup.parent.Q("gacha-opening-history-view-cards");
                Assert.That(detailButton.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                SendTap(detailButton);
                var viewed = (ProductOpeningHistoryEntry)GetPrivateField(controller, "historyViewedEntry");
                Assert.That(viewed?.TransactionId, Is.EqualTo(records[1].TransactionId));
                Assert.That(root.Q<ScrollView>("gacha-opening-history-result-list").Children()
                    .Select(row => row.Q<Label>(className: "gacha-summary-row__name").text), Is.EqualTo(olderNames));
                yield return visualCapture.Capture("gacha-opening-history-older-result", "The older transaction's saved cards",
                    root.Q("gacha-opening-history-result"));
                Assert.That(PlayerPrefs.GetString(preference), Is.EqualTo(newestProgress));
                Assert.That(File.ReadAllBytes(save.SavePath), Is.EqualTo(inventoryBeforeReview));
                Assert.That(save.InventorySnapshot, Is.EqualTo(snapshot));

                // A render texture has no screen-space accessibility frames. Return to the real panel first.
                visualCapture.Dispose();
                visualCapture = null;
                yield return null;
                yield return null;
                Assert.That(document.panelSettings.targetTexture, Is.Null);
                var session = (MobileAccessibilitySession)typeof(MobileAccessibility)
                    .GetField("session", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
                var remembered = (Dictionary<string, MobileAccessibilityNodeData>)GetPrivateField(session.Model, "focusByScope");
                // First return normally, then deliberately delay publication of the returning ListView.
                foreach (int recordIndex in new[] { 1, 0 })
                {
                    string target = "gacha/opening-record-result/" + records[recordIndex].TransactionId;
                    if (recordIndex == 0)
                    {
                        list.ScrollToItem(0);
                        yield return WaitForLocalizedUi(() => session.Model.Contains(target), "Newest record visible");
                        Assert.That(session.TryActivate(target), Is.True);
                        list.style.visibility = Visibility.Hidden;
                    }
                    yield return WaitForLocalizedUi(() => session.Model.Contains("gacha/history-result-product"),
                        "Detail published before return");
                    Assert.That(InvokeBool(controller, "TryHandleBack"), Is.True);
                    Assert.That(GetPrivateField(controller, "historyViewedEntry"), Is.Null);
                    if (recordIndex == 0)
                    {
                        yield return null;
                        yield return null;
                        Assert.That(session.Model.Contains(target), Is.False);
                        list.style.visibility = StyleKeyword.Null;
                    }
                    bool HasFocus() => session.Model.Contains(target) &&
                        remembered.TryGetValue("gacha", out var node) && node.Id == target;
                    float deadline = Time.realtimeSinceStartup + 3f;
                    while (!HasFocus() && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    Assert.That(HasFocus(), Is.True, $"Return to row {recordIndex}, target present={session.Model.Contains(target)}, " +
                        $"remembered={(remembered.TryGetValue("gacha", out var last) ? last.Id : "none")}");
                    Assert.That(session.TryActivate(remembered["gacha"].Id), Is.True);
                    var reopened = (ProductOpeningHistoryEntry)GetPrivateField(controller, "historyViewedEntry");
                    Assert.That(reopened?.TransactionId, Is.EqualTo(records[recordIndex].TransactionId));
                    Assert.That(InvokeBool(controller, "TryHandleBack"), Is.True);
                    yield return null;
                }
                Assert.That(File.ReadAllBytes(save.SavePath), Is.EqualTo(inventoryBeforeReview));
                Assert.That(InvokeBool(controller, "TryHandleBack"), Is.True);
                Assert.That(GetProperty(controller, "CurrentStage"), Is.EqualTo("Recovery"));
                Assert.That(((MobileActionControl)GetPrivateField(controller, "recoveryContinueAction")).TryActivate(),
                    Is.True);
                Assert.That(GetProperty(controller, "RevealedCount"), Is.EqualTo(1));
                Assert.That(PlayerPrefs.GetString(preference), Is.EqualTo(newestProgress));
                Assert.That(save.InventorySnapshot, Is.EqualTo(snapshot));
            }
            finally
            {
                visualCapture?.Dispose();
                if (hadProgress) PlayerPrefs.SetString(preference, previousProgress);
                else PlayerPrefs.DeleteKey(preference);
                PlayerPrefs.Save();
                UIFeedbackService.Configure(previousReduceMotion, UIFeedbackService.HapticsEnabled,
                    UIFeedbackService.AnimationSpeed, UIFeedbackService.SoundEnabled);
                catalogOverride.SetValue(null, previousCatalog);
            }
        }

        private static IEnumerator VerifyFailedOpening(bool lockForRecovery)
        {
            Type controllerType = Type.GetType("GachaViewController, Gacha.Runtime.Controllers", true);
            PropertyInfo catalogOverride = controllerType.GetProperty("CatalogProviderOverride");
            object previousCatalog = catalogOverride.GetValue(null);
            using (var save = new IsolatedPlayerSave())
            {
                save.Initialize();
                try
                {
                    catalogOverride.SetValue(null, new OpeningCatalog());
                    yield return SceneManager.LoadSceneAsync("003_GachaScene", LoadSceneMode.Single);
                    var controller = (Component)UnityEngine.Object.FindFirstObjectByType(controllerType);
                    yield return WaitForLocalizedUi(() => (bool)GetProperty(controller, "IsReady"),
                        "Opening fixture failed to initialize.");
                    var artwork = GetPrivateField(controller, "selectedThemeArtwork") as Texture2D;
                    Assert.That(artwork, Is.Not.Null, "A product without bespoke artwork must still show a pack.");
                    Assert.That(artwork.name, Is.EqualTo("gallery-pack"));
                    int openedEvents = 0;
                    controllerType.GetEvent("PackOpened").AddEventHandler(controller,
                        (Action<ProductDrawResult>)(_ => openedEvents++));
                    Assert.That(InvokeBool(controller, "PrepareSelectedProduct"), Is.True);
                    string before = save.InventorySnapshot;
                    byte[] oldSave = File.ReadAllBytes(save.SavePath);
                    if (lockForRecovery) save.LockAfterFailedLoad();
                    else Directory.CreateDirectory(save.SavePath + ".tmp");

                    Assert.That(InvokeBool(controller, "TearPack"), Is.False);
                    Assert.That(GetProperty(controller, "CurrentStage"), Is.EqualTo("Prepared"));
                    Assert.That(GetProperty(controller, "LastOpenedCardCount"), Is.EqualTo(0));
                    Assert.That(openedEvents, Is.Zero);
                    Assert.That(save.InventorySnapshot, Is.EqualTo(before));
                    Assert.That(File.ReadAllBytes(save.SavePath), Is.EqualTo(oldSave));
                    if (!lockForRecovery) Directory.Delete(save.SavePath + ".tmp");
                    save.VerifyReload(0);

                    Assert.That(InvokeBool(controller, "TearPack"), Is.True);
                    Assert.That(InvokeBool(controller, "TearPack"), Is.False);
                    Assert.That(openedEvents, Is.EqualTo(1));
                    int cardCount = (int)GetProperty(controller, "LastOpenedCardCount");
                    Assert.That(cardCount, Is.GreaterThan(0));
                    var opening = (ProductOpeningService)GetPrivateField(controller, "openingService");
                    var stats = opening.GetOpeningStatistics();
                    Assert.That(stats.ProductsByLanguage["en"], Is.EqualTo(1));
                    Assert.That(stats.ProductsBySet["home-set"], Is.EqualTo(1));
                    Assert.That(stats.CardsByRarity["home-rare"], Is.EqualTo(cardCount));
                    Assert.That(opening.GetOpeningHistory(10).Single().CardCount, Is.EqualTo(cardCount));
                    Assert.That(save.InventoryField<Dictionary<string, int>>("PacksOpened").Values.Single(), Is.EqualTo(1));
                    var cards = save.InventoryField<Dictionary<string, int>>("Cards");
                    Assert.That(cards.Values.Sum(), Is.EqualTo(2 + cardCount));
                    Assert.That(save.InventoryField<HashSet<string>>("UnseenPrintings"), Is.EquivalentTo(cards.Keys));
                    save.VerifyReload(1);

                    yield return WaitForLocalizedUi(() => (string)GetProperty(controller, "CurrentStage") == "Revealing",
                        "The committed pack must reach the reveal stage.");
                    Assert.That(InvokeBool(controller, "RevealAllCards"), Is.True);
                    yield return null;
                    VisualElement root = controller.GetComponent<UIDocument>().rootVisualElement;
                    ScrollView results = root.Q<ScrollView>("summary-list");
                    Assert.That(results.childCount, Is.EqualTo(cardCount));
                    foreach (VisualElement row in results.Children())
                    {
                        VisualElement thumbnail = row.Q<VisualElement>(className: "gacha-summary-row__thumbnail");
                        Assert.That(thumbnail, Is.Not.Null);
                        Assert.That(thumbnail.childCount, Is.Zero, "The missing image must leave the visible placeholder.");
                        Assert.That(row.Q<Label>(className: "gacha-summary-row__name").text, Is.Not.Empty);
                    }
                }
                finally
                {
                    catalogOverride.SetValue(null, previousCatalog);
                }
            }
        }

        private sealed class OpeningCatalog : ICatalogProvider
        {
            public CatalogLoadResult Load()
            {
                UniversalCatalog catalog = HomePlayModeTests.FixtureCatalog();
                return CatalogLoadResult.Success(catalog, catalog.Sets.Count, catalog.Items.Count, catalog.Printings.Count);
            }
        }
#endif

        [UnityTest]
        public IEnumerator GachaScene_MobileTwoPointerTearCommitsExactlyOnce()
        {
            Type controllerType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType("GachaViewController"))
                .First(type => type != null);
            PropertyInfo storeOverride = controllerType.GetProperty(
                "InventoryStoreOverride",
                BindingFlags.Static | BindingFlags.Public);
            PropertyInfo multiTouchOverride = controllerType.GetProperty(
                "MultiTouchPackOverride",
                BindingFlags.Static | BindingFlags.Public);
            var store = new MemoryProgressStore();
            bool originalReduceMotion = UIFeedbackService.ReduceMotion;
            bool originalHaptics = UIFeedbackService.HapticsEnabled;
            bool originalSound = UIFeedbackService.SoundEnabled;
            float originalAnimationSpeed = UIFeedbackService.AnimationSpeed;
            storeOverride.SetValue(null, store);
            multiTouchOverride.SetValue(null, true);
            UIFeedbackService.Configure(true, false, 1f, false);
            try
            {
                yield return SceneManager.LoadSceneAsync("003_GachaScene", LoadSceneMode.Single);
                MonoBehaviour controller = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(
                        FindObjectsInactive.Include,
                        FindObjectsSortMode.None)
                    .Single(component => component.GetType() == controllerType);
                float deadline = Time.realtimeSinceStartup + 6f;
                while (!(bool)GetProperty(controller, "IsReady") && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That((bool)GetProperty(controller, "IsReady"), Is.True,
                    GetProperty(controller, "InitializationError") as string);
                Assert.That(InvokeBool(controller, "PrepareSelectedProduct"), Is.True);
                yield return null;
                UIDocument document = controller.GetComponent<UIDocument>();
                InteractivePackView pack = document.rootVisualElement
                    .Q<VisualElement>(className: "interactive-pack-carousel__slot--selected")
                    .Q<InteractivePackView>();
                deadline = Time.realtimeSinceStartup + 1f;
                while (pack.worldBound.width <= 0f && Time.realtimeSinceStartup < deadline)
                    yield return null;

                Rect bounds = pack.worldBound;
                int firstId = PointerId.touchPointerIdBase;
                int secondId = PointerId.touchPointerIdBase + 1;
                Vector2 firstStart = new Vector2(bounds.center.x - bounds.width * 0.04f, bounds.center.y);
                Vector2 secondStart = new Vector2(bounds.center.x + bounds.width * 0.04f, bounds.center.y);

                SendTouchDown(pack, firstId, firstStart, true);
                SendTouchDown(pack, secondId, secondStart, false);
                Assert.That(pack.HasPointerCapture(firstId), Is.True);
                Assert.That(pack.HasPointerCapture(secondId), Is.True);
                pack.ReleasePointer(firstId);
                yield return null;
                // UI Toolkit applies a release requested from inside PointerCaptureOut when
                // the next event for that pointer is processed. A real touch move/up supplies
                // that event; the assertion still fails if the sibling release was omitted.
                SendTouchMove(pack, secondId, secondStart, false);
                Assert.That(pack.HasPointerCapture(firstId), Is.False);
                Assert.That(pack.HasPointerCapture(secondId), Is.False,
                    "Losing either pointer capture must release the other pointer in the gesture transaction.");
                Assert.That(pack.Phase, Is.EqualTo(InteractivePackGesturePhase.Idle));

                SendTouchDown(pack, firstId, firstStart, true);
                SendTouchDown(pack, secondId, secondStart, false);
                SendTouchCancel(pack, firstId, firstStart, true);
                Assert.That(pack.HasPointerCapture(firstId), Is.False);
                Assert.That(pack.HasPointerCapture(secondId), Is.False);
                Assert.That(pack.Phase, Is.EqualTo(InteractivePackGesturePhase.Idle));

                SendTouchDown(pack, firstId, firstStart, true);
                SendTouchDown(pack, secondId, secondStart, false);
                InvokePrivate(controller, "OnApplicationPause", true);
                Assert.That(pack.HasPointerCapture(firstId), Is.False);
                Assert.That(pack.HasPointerCapture(secondId), Is.False);
                Assert.That(pack.Phase, Is.EqualTo(InteractivePackGesturePhase.Idle));
                Assert.That(store.ProductsOpened, Is.Zero);

                SendTouchDown(pack, firstId, firstStart, true);
                SendTouchMove(pack, firstId,
                    new Vector2(bounds.center.x - bounds.width * 0.20f, bounds.center.y), true);
                Assert.That(store.ProductsOpened, Is.Zero,
                    "A single touch may rotate the mobile pack but must never open it.");
                SendTouchDown(pack, secondId, secondStart, false);
                SendTouchMove(pack, secondId,
                    new Vector2(bounds.center.x + bounds.width * 0.28f, bounds.center.y), false);
                SendTouchMove(pack, firstId,
                    new Vector2(bounds.center.x - bounds.width * 0.28f, bounds.center.y), true);
                Assert.That(store.ProductsOpened, Is.EqualTo(1));
                Assert.That((string)GetProperty(controller, "CurrentStage"), Is.EqualTo("Revealing"));
                SendTouchUp(pack, firstId,
                    new Vector2(bounds.center.x - bounds.width * 0.28f, bounds.center.y), true);
                SendTouchUp(pack, secondId,
                    new Vector2(bounds.center.x + bounds.width * 0.28f, bounds.center.y), false);
                Assert.That(store.ProductsOpened, Is.EqualTo(1),
                    "Late pointer-up events after acceptance must not submit again.");
            }
            finally
            {
                storeOverride.SetValue(null, null);
                multiTouchOverride.SetValue(null, null);
                UIFeedbackService.Configure(
                    originalReduceMotion,
                    originalHaptics,
                    originalAnimationSpeed,
                    originalSound);
            }
        }

        private static IEnumerator WaitForResultThumbnail(VisualElement row)
        {
            VisualElement thumbnail = row.Q<VisualElement>(className: "gacha-summary-row__thumbnail");
            Assert.That(thumbnail, Is.Not.Null);
            float deadline = Time.realtimeSinceStartup + 5f;
            while (thumbnail.Q<VisualElement>(className: "is-ready") == null && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(thumbnail.Q<VisualElement>(className: "is-ready"), Is.Not.Null,
                "A visible row must show the printing that was actually awarded.");
        }

        private static void AssertSummaryReadingOrder(VisualElement root, MobileAccessibilitySession accessibility, int expectedCount)
        {
            accessibility.Refresh();
            MobileAccessibilityNodeData[] nodes = accessibility.Model.Nodes.ToArray();
            MobileAccessibilityNodeData[] cards = nodes.Where(node =>
                node.Id.StartsWith("gacha/summary-card/", StringComparison.Ordinal)).ToArray();
            Assert.That(cards, Has.Length.EqualTo(expectedCount));
            int summary = Array.FindIndex(nodes, node => node.Id == "gacha/summary-metadata");
            int collection = Array.FindIndex(nodes, node => node.Id == "gacha/summary-collection");
            int openAgain = Array.FindIndex(nodes, node => node.Id == "gacha/open-again");
            Assert.That(summary, Is.GreaterThanOrEqualTo(0).And.LessThan(Array.IndexOf(nodes, cards[0])));
            Assert.That(collection, Is.GreaterThan(Array.IndexOf(nodes, cards[^1])));
            Assert.That(openAgain, Is.GreaterThan(collection));
            VisualElement[] rows = root.Q<ScrollView>("summary-list").Children().ToArray();
            for (int index = 0; index < cards.Length; index++)
            {
                VisualElement row = rows[index];
                string name = row.Q<Label>(className: "gacha-summary-row__name").text;
                string metadata = row.Q<Label>(className: "gacha-summary-row__metadata").text;
                Label badge = row.Q<Label>(className: "gacha-summary-row__badge");
                string expected = badge.ClassListContains("is-new") ? $"{name}. {metadata}. {badge.text}" : $"{name}. {metadata}";
                Assert.That(cards[index].Id, Is.EqualTo($"gacha/summary-card/{index}"));
                Assert.That(cards[index].Label, Is.EqualTo(expected));
                Assert.That(cards[index].Role, Is.EqualTo(MobileAccessibilityRole.Text));
                Assert.That(cards[index].CanActivate, Is.False);
            }
        }

        private static object GetProperty(object target, string name)
        {
            return target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(target);
        }

        private static string ActionText(VisualElement root, string name) =>
            root.Q<VisualElement>(name)?.Q<Label>()?.text;

        private static bool InvokeBool(object target, string name, params object[] arguments)
        {
            return (bool)target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public)
                ?.Invoke(target, arguments);
        }

        private static object GetPrivateField(object target, string name) =>
            target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(target);

        private static void InvokePrivate(object target, string name, params object[] arguments) =>
            target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
                ?.Invoke(target, arguments);

        private static Rect InsetRect(Rect bounds, IResolvedStyle style) => new Rect(
            bounds.xMin + style.paddingLeft,
            bounds.yMin + style.paddingTop,
            bounds.width - style.paddingLeft - style.paddingRight,
            bounds.height - style.paddingTop - style.paddingBottom);

        private static void AssertContained(Rect outer, Rect inner, string label)
        {
            string bounds = $"{label}: outer={outer}, inner={inner}";
            Assert.That(inner.xMin, Is.GreaterThanOrEqualTo(outer.xMin - 1f), bounds);
            Assert.That(inner.yMin, Is.GreaterThanOrEqualTo(outer.yMin - 1f), bounds);
            Assert.That(inner.xMax, Is.LessThanOrEqualTo(outer.xMax + 1f), bounds);
            Assert.That(inner.yMax, Is.LessThanOrEqualTo(outer.yMax + 1f), bounds);
        }

        private static IEnumerator WaitForLocalizedUi(Func<bool> ready, string description)
        {
            // Observe the existing event-driven consumer; no table preload or manual refresh is allowed here.
            float deadline = Time.realtimeSinceStartup + 3f;
            while (!ready() && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(ready(), Is.True, description);
        }

        private static void SendTap(VisualElement control)
        {
            Assert.That(control, Is.Not.Null);
            using (PointerDownEvent down = PointerDownEvent.GetPooled(new Event
                   {
                       type = EventType.MouseDown,
                       button = 0,
                       mousePosition = control.worldBound.center
                   }))
                control.SendEvent(down);
            using (PointerUpEvent up = PointerUpEvent.GetPooled(new Event
                   {
                       type = EventType.MouseUp,
                       button = 0,
                       mousePosition = control.worldBound.center
                   }))
                control.SendEvent(up);
        }

        private static void SendPointerDown(VisualElement control)
        {
            using (PointerDownEvent evt = PointerDownEvent.GetPooled(new Event
                   {
                       type = EventType.MouseDown,
                       button = 0,
                       mousePosition = control.worldBound.center
                   }))
                control.SendEvent(evt);
        }

        private static void SendPointerUp(VisualElement control, Vector2 position)
        {
            using (PointerUpEvent evt = PointerUpEvent.GetPooled(new Event
                   {
                       type = EventType.MouseUp,
                       button = 0,
                       mousePosition = position
                   }))
                control.SendEvent(evt);
        }

        private static void SendPointerCancel(VisualElement control)
        {
            using (PointerCancelEvent evt = PointerCancelEvent.GetPooled(
                       new TestPointerEvent(
                           PointerId.mousePointerId,
                           control.worldBound.center,
                           true,
                           0,
                           0,
                           UnityEngine.UIElements.PointerType.mouse)))
                control.SendEvent(evt);
        }

        private static void SendDesktopTear(InteractivePackView pack)
        {
            Assert.That(pack, Is.Not.Null);
            Rect bounds = pack.worldBound;
            Vector2 start = new Vector2(bounds.center.x - bounds.width * 0.03f, bounds.center.y);
            Vector2 finish = new Vector2(bounds.center.x - bounds.width * 0.34f, bounds.center.y);
            using (PointerDownEvent down = PointerDownEvent.GetPooled(new Event
                   {
                       type = EventType.MouseDown,
                       button = 0,
                       mousePosition = start
                   }))
                pack.SendEvent(down);
            using (PointerMoveEvent move = PointerMoveEvent.GetPooled(new Event
                   {
                       type = EventType.MouseDrag,
                       button = 0,
                       mousePosition = finish
                   }))
                pack.SendEvent(move);
            using (PointerUpEvent up = PointerUpEvent.GetPooled(new Event
                   {
                       type = EventType.MouseUp,
                       button = 0,
                       mousePosition = finish
                   }))
                pack.SendEvent(up);
        }

        private static void SendDesktopPartialTear(InteractivePackView pack)
        {
            Assert.That(pack, Is.Not.Null);
            Rect bounds = pack.worldBound;
            Vector2 start = new Vector2(bounds.center.x - bounds.width * 0.03f, bounds.center.y);
            Vector2 finish = new Vector2(bounds.center.x - bounds.width * 0.12f, bounds.center.y);
            using (PointerDownEvent down = PointerDownEvent.GetPooled(new Event
                   {
                       type = EventType.MouseDown,
                       button = 0,
                       mousePosition = start
                   }))
                pack.SendEvent(down);
            using (PointerMoveEvent move = PointerMoveEvent.GetPooled(new Event
                   {
                       type = EventType.MouseDrag,
                       button = 0,
                       mousePosition = finish
                   }))
                pack.SendEvent(move);
            using (PointerUpEvent up = PointerUpEvent.GetPooled(new Event
                   {
                       type = EventType.MouseUp,
                       button = 0,
                       mousePosition = finish
                   }))
                pack.SendEvent(up);
        }

        private static void SendTouchDown(
            VisualElement target,
            int pointerId,
            Vector2 position,
            bool primary)
        {
            using (PointerDownEvent evt = PointerDownEvent.GetPooled(
                       new TestPointerEvent(pointerId, position, primary, 0, 1)))
                target.SendEvent(evt);
        }

        private static void SendTouchMove(
            VisualElement target,
            int pointerId,
            Vector2 position,
            bool primary)
        {
            using (PointerMoveEvent evt = PointerMoveEvent.GetPooled(
                       new TestPointerEvent(pointerId, position, primary, -1, 1)))
                target.SendEvent(evt);
        }

        private static void SendTouchUp(
            VisualElement target,
            int pointerId,
            Vector2 position,
            bool primary)
        {
            using (PointerUpEvent evt = PointerUpEvent.GetPooled(
                       new TestPointerEvent(pointerId, position, primary, 0, 0)))
                target.SendEvent(evt);
        }

        private static void SendTouchCancel(
            VisualElement target,
            int pointerId,
            Vector2 position,
            bool primary)
        {
            using (PointerCancelEvent evt = PointerCancelEvent.GetPooled(
                       new TestPointerEvent(pointerId, position, primary, 0, 0)))
                target.SendEvent(evt);
        }

        private sealed class TestPointerEvent : IPointerEvent
        {
            public TestPointerEvent(
                int pointerId,
                Vector2 position,
                bool primary,
                int button,
                int pressedButtons,
                string type = null)
            {
                this.pointerId = pointerId;
                this.position = position;
                localPosition = position;
                isPrimary = primary;
                this.button = button;
                this.pressedButtons = pressedButtons;
                pointerType = type ?? UnityEngine.UIElements.PointerType.touch;
            }

            public int pointerId { get; }
            public string pointerType { get; }
            public bool isPrimary { get; }
            public int button { get; }
            public int pressedButtons { get; }
            public Vector3 position { get; }
            public Vector3 localPosition { get; }
            public Vector3 deltaPosition => Vector3.zero;
            public float deltaTime => 0f;
            public int clickCount => 1;
            public float pressure => 1f;
            public float tangentialPressure => 0f;
            public float altitudeAngle => 0f;
            public float azimuthAngle => 0f;
            public float twist => 0f;
            public Vector2 tilt => Vector2.zero;
            public PenStatus penStatus => PenStatus.None;
            public Vector2 radius => Vector2.one;
            public Vector2 radiusVariance => Vector2.zero;
            public EventModifiers modifiers => EventModifiers.None;
            public bool shiftKey => false;
            public bool ctrlKey => false;
            public bool commandKey => false;
            public bool altKey => false;
            public bool actionKey => false;
        }

        private sealed class MemoryProgressStore : IInventoryProgressStore
        {
            private readonly Dictionary<string, int> cards = new Dictionary<string, int>();
            private readonly List<ProductOpeningHistoryEntry> history = new List<ProductOpeningHistoryEntry>();
            private readonly Dictionary<string, int> productsByLanguage = new Dictionary<string, int>();
            private readonly Dictionary<string, int> productsBySet = new Dictionary<string, int>();
            private readonly Dictionary<string, int> cardsByRarity = new Dictionary<string, int>();
            public int ProductsOpened { get; private set; }
            public int TotalCards => cards.Values.Sum();
            public IReadOnlyList<string> LastCommittedIds { get; private set; } = Array.Empty<string>();
            public bool ReturnMismatchedAwardsOnce { get; set; }
            public bool ThrowOnHistoryRead { get; set; }

            public int GetProductsOpened(string productId)
            {
                return ProductsOpened;
            }

            public ProductInventoryBatchCommit CommitBatch(ProductOpeningBatchCommitRequest request)
            {
                var commits = new List<ProductInventoryCommit>();
                LastCommittedIds = request.Draws.SelectMany(draw => draw.Printings)
                    .Select(printing => printing.PrintingId).ToArray();
                foreach (ProductDrawResult result in request.Draws)
                {
                    var awards = new List<InventoryAward>();
                    foreach (DrawnPrinting printing in result.Printings)
                    {
                        int previous = cards.TryGetValue(printing.PrintingId, out int count) ? count : 0;
                        cards[printing.PrintingId] = previous + 1;
                        awards.Add(new InventoryAward(printing.PrintingId, previous, previous + 1));
                    }
                    if (ReturnMismatchedAwardsOnce && awards.Count > 0)
                    {
                        ReturnMismatchedAwardsOnce = false;
                        awards.RemoveAt(awards.Count - 1);
                    }
                    ProductsOpened++;
                    commits.Add(new ProductInventoryCommit(result.ProductId, ProductsOpened, awards.AsReadOnly()));
                }
                Add(productsByLanguage, request.LanguageId, request.Draws.Count);
                Add(productsBySet, request.SetId, request.Draws.Count);
                var rarityCounts = new Dictionary<string, int>();
                foreach (DrawnPrinting drawn in request.Draws.SelectMany(draw => draw.Printings))
                {
                    string rarityId = request.RarityByPrintingId[drawn.PrintingId];
                    Add(cardsByRarity, rarityId, 1);
                    Add(rarityCounts, rarityId, 1);
                }
                history.Add(new ProductOpeningHistoryEntry(
                    request.TransactionId,
                    request.OpenedAtUtc,
                    request.ProductId,
                    request.SetId,
                    request.LanguageId,
                    request.ProfileId,
                    request.Draws.Count,
                    request.Draws.Sum(draw => draw.Printings.Count),
                    commits.Sum(commit => commit.NewPrintingCount),
                    rarityCounts));
                return new ProductInventoryBatchCommit(request.TransactionId, commits.AsReadOnly());
            }

            public IReadOnlyList<ProductOpeningHistoryEntry> GetOpeningHistory(int maximumCount)
            {
                if (ThrowOnHistoryRead)
                    throw new InvalidOperationException("post-commit history sentinel");
                return history
                    .AsEnumerable()
                    .Reverse()
                    .Take(maximumCount)
                    .ToList()
                    .AsReadOnly();
            }

            public ProductOpeningStatistics GetOpeningStatistics() =>
                new ProductOpeningStatistics(productsByLanguage, productsBySet, cardsByRarity);

            private static void Add(Dictionary<string, int> counts, string id, int amount)
            {
                counts[id] = counts.TryGetValue(id, out int current) ? current + amount : amount;
            }
        }

        private sealed class EmptyCatalogProvider : ICatalogProvider
        {
            public CatalogLoadResult Load() => CatalogLoadResult.Success(
                new UniversalCatalog(
                    Array.Empty<LanguageDefinition>(),
                    Array.Empty<GameDefinition>(),
                    Array.Empty<SetDefinition>(),
                    Array.Empty<CollectibleItemDefinition>(),
                    Array.Empty<RarityDefinition>(),
                    Array.Empty<VariantDefinition>(),
                    Array.Empty<PrintingDefinition>(),
                    Array.Empty<ProductDefinition>()),
                0,
                0,
                0);
        }
    }
}
