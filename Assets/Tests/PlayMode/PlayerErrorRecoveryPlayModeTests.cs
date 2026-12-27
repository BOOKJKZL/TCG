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
    public sealed class PlayerErrorRecoveryPlayModeTests
    {
        private const string Sentinel = "/storage/private/Content https://credential.example sentinel-stack";

        private sealed class FailOnceCatalogProvider : ICatalogProvider
        {
            public int Calls { get; private set; }

            public CatalogLoadResult Load()
            {
                Calls++;
                return Calls == 1
                    ? CatalogLoadResult.Failure(Sentinel)
                    : ApplicationServices.Catalog.EnsureLoaded();
            }
        }

        private sealed class FailOncePackageCatalogProvider : IContentPackageCatalogProvider
        {
            public int Calls { get; private set; }

            public Task<ContentPackageCatalogLoadResult> LoadAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Calls++;
                return Calls == 1
                    ? Task.FromResult(ContentPackageCatalogLoadResult.Failure(Sentinel))
                    : Task.FromResult(ContentPackageCatalogLoadResult.Success(
                        new ContentPackageCatalog(
                            ContentPackageCatalog.SupportedSchemaVersion,
                            1,
                            Array.Empty<ContentPackageCatalogEntry>())));
            }
        }

        private sealed class SuccessThenFailurePackageCatalogProvider : IContentPackageCatalogProvider
        {
            public int Calls { get; private set; }

            public Task<ContentPackageCatalogLoadResult> LoadAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Calls++;
                return Task.FromResult(Calls == 1
                    ? ContentPackageCatalogLoadResult.Success(new ContentPackageCatalog(
                        ContentPackageCatalog.SupportedSchemaVersion,
                        1,
                        Array.Empty<ContentPackageCatalogEntry>()))
                    : ContentPackageCatalogLoadResult.Failure(Sentinel));
            }
        }

        private sealed class EmptyInventoryStore : IInventoryProgressStore
        {
            private static readonly IReadOnlyDictionary<string, int> EmptyCounts =
                new Dictionary<string, int>();

            public int GetProductsOpened(string productId) => 0;
            public ProductInventoryBatchCommit CommitBatch(ProductOpeningBatchCommitRequest request) =>
                throw new InvalidOperationException("This recovery test does not open products.");
            public IReadOnlyList<ProductOpeningHistoryEntry> GetOpeningHistory(int maximumCount) =>
                Array.Empty<ProductOpeningHistoryEntry>();
            public ProductOpeningStatistics GetOpeningStatistics() =>
                new ProductOpeningStatistics(EmptyCounts, EmptyCounts, EmptyCounts);
        }

        private sealed class EmptyCollectionProgressStore : ICollectionProgressStore
        {
            public CollectionItemProgress GetProgress(string printingId) =>
                new CollectionItemProgress(printingId, 0, false);
            public bool MarkSeen(string printingId) => false;
        }

        [UnityTest]
        public IEnumerator GachaFailure_KeepsLocalizedNavigationAndRetriesInPlace()
        {
            var provider = new FailOnceCatalogProvider();
            Type controllerType = FindRuntimeType("GachaViewController");
            SetStaticProperty(controllerType, "CatalogProviderOverride", provider);
            SetStaticProperty(controllerType, "InventoryStoreOverride", new EmptyInventoryStore());
            string originalLanguage = null;
            try
            {
                yield return SceneManager.LoadSceneAsync("003_GachaScene", LoadSceneMode.Single);
                yield return null;
                Component controller = UnityEngine.Object.FindFirstObjectByType(controllerType) as Component;
                Assert.That(controller, Is.Not.Null);
                originalLanguage = ApplicationServices.Languages.UiLanguageId;
                UIDocument document = controller.GetComponent<UIDocument>();
                VisualElement root = document.rootVisualElement;
                VisualElement error = root.Q<VisualElement>("gacha-error-panel");

                yield return WaitForInitialCatalogFailure(provider, error);
                Assert.That(GetProperty<bool>(controller, "IsReady"), Is.False);
                Assert.That(error.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                AssertFailureShell(root, "gacha-error-retry", "gacha-error-manage", "gacha-error-home");
                ApplicationServices.Languages.SelectUiLanguage("en");
                yield return WaitForLocalizedErrorTitle(root.Q<Label>("gacha-error-title"), "Couldn't continue");
                string englishTitle = root.Q<Label>("gacha-error-title").text;
                ApplicationServices.Languages.SelectUiLanguage("zh");
                yield return WaitForLocalizedErrorTitle(root.Q<Label>("gacha-error-title"), "暂时无法继续");
                Assert.That(root.Q<Label>("gacha-error-title").text, Is.Not.EqualTo(englishTitle));

                Assert.That(InvokeBool(controller, "RetryInitialization"), Is.True,
                    GetProperty<string>(controller, "InitializationError"));
                float hideDeadline = Time.realtimeSinceStartup + 1f;
                while (error.resolvedStyle.display != DisplayStyle.None &&
                       Time.realtimeSinceStartup < hideDeadline)
                    yield return null;
                Assert.That(GetProperty<bool>(controller, "IsReady"), Is.True);
                Assert.That(error.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Assert.That(provider.Calls, Is.EqualTo(2));
            }
            finally
            {
                SetStaticProperty(controllerType, "CatalogProviderOverride", null);
                if (originalLanguage != null && ApplicationServices.IsConfigured)
                    ApplicationServices.Languages.SelectUiLanguage(originalLanguage);
                SetStaticProperty(controllerType, "InventoryStoreOverride", null);
            }
        }

        [UnityTest]
        public IEnumerator CollectionFailure_KeepsLocalizedNavigationAndRetriesInPlace()
        {
            var provider = new FailOnceCatalogProvider();
            Type controllerType = FindRuntimeType("CollectionViewController");
            SetStaticProperty(controllerType, "CatalogProviderOverride", provider);
            SetStaticProperty(
                controllerType,
                "CollectionProgressStoreOverride",
                new EmptyCollectionProgressStore());
            string originalLanguage = null;
            try
            {
                yield return SceneManager.LoadSceneAsync("004_CollectionScene", LoadSceneMode.Single);
                yield return null;
                Component controller = UnityEngine.Object.FindFirstObjectByType(controllerType) as Component;
                Assert.That(controller, Is.Not.Null);
                originalLanguage = ApplicationServices.Languages.UiLanguageId;
                UIDocument document = controller.GetComponent<UIDocument>();
                VisualElement root = document.rootVisualElement;
                VisualElement error = root.Q<VisualElement>("collection-error-panel");

                yield return WaitForInitialCatalogFailure(provider, error);
                Assert.That(GetProperty<bool>(controller, "IsReady"), Is.False);
                Assert.That(error.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                AssertFailureShell(
                    root,
                    new[] { "home", "collection", "pokedex" },
                    "collection-error-retry",
                    "collection-error-manage",
                    "collection-error-home");
                ApplicationServices.Languages.SelectUiLanguage("en");
                yield return WaitForLocalizedErrorTitle(root.Q<Label>("collection-error-title"), "Couldn't continue");
                string englishTitle = root.Q<Label>("collection-error-title").text;
                ApplicationServices.Languages.SelectUiLanguage("ja");
                yield return WaitForLocalizedErrorTitle(root.Q<Label>("collection-error-title"), "続行できませんでした");
                Assert.That(root.Q<Label>("collection-error-title").text, Is.Not.EqualTo(englishTitle));

                SendTap(root.Q<VisualElement>("collection-error-retry"));
                float hideDeadline = Time.realtimeSinceStartup + 1f;
                while (error.resolvedStyle.display != DisplayStyle.None &&
                       Time.realtimeSinceStartup < hideDeadline)
                    yield return null;
                Assert.That(GetProperty<bool>(controller, "IsReady"), Is.True);
                Assert.That(error.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Assert.That(provider.Calls, Is.EqualTo(2));
            }
            finally
            {
                SetStaticProperty(controllerType, "CatalogProviderOverride", null);
                if (originalLanguage != null && ApplicationServices.IsConfigured)
                    ApplicationServices.Languages.SelectUiLanguage(originalLanguage);
                SetStaticProperty(controllerType, "CollectionProgressStoreOverride", null);
            }
        }


        [UnityTest]
        public IEnumerator ContentFailure_KeepsLocalizedNavigationAndRetriesInPlace()
        {
            var provider = new FailOncePackageCatalogProvider();
            ContentManagementController.CatalogProviderOverride = provider;
            string originalLanguage = null;
            try
            {
                yield return SceneManager.LoadSceneAsync("006_ContentScene", LoadSceneMode.Single);
                ContentManagementController controller =
                    UnityEngine.Object.FindFirstObjectByType<ContentManagementController>();
                Assert.That(controller, Is.Not.Null);
                originalLanguage = ApplicationServices.Languages.UiLanguageId;
                float deadline = Time.realtimeSinceStartup + 5f;
                while (string.IsNullOrWhiteSpace(controller.InitializationError) &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;

                VisualElement root = controller.GetComponent<UIDocument>().rootVisualElement;
                VisualElement error = root.Q<VisualElement>("content-error-panel");
                Assert.That(controller.IsReady, Is.False);
                Assert.That(error.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
                AssertFailureShell(root, "content-error-retry", "content-error-home");
                ApplicationServices.Languages.SelectUiLanguage("en");
                yield return WaitForLocalizedErrorTitle(root.Q<Label>("content-error-title"), "Couldn't continue");
                string englishTitle = root.Q<Label>("content-error-title").text;
                ApplicationServices.Languages.SelectUiLanguage("zh");
                yield return WaitForLocalizedErrorTitle(root.Q<Label>("content-error-title"), "暂时无法继续");
                Assert.That(root.Q<Label>("content-error-title").text, Is.Not.EqualTo(englishTitle));

                Assert.That(controller.RetryCatalog(), Is.True);
                deadline = Time.realtimeSinceStartup + 5f;
                while (!controller.IsReady && Time.realtimeSinceStartup < deadline)
                    yield return null;
                yield return new WaitForSecondsRealtime(0.15f);
                Assert.That(controller.IsReady, Is.True, controller.InitializationError);
                Assert.That(error.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
                Assert.That(provider.Calls, Is.EqualTo(2));
            }
            finally
            {
                ContentManagementController.CatalogProviderOverride = null;
                if (originalLanguage != null && ApplicationServices.IsConfigured)
                    ApplicationServices.Languages.SelectUiLanguage(originalLanguage);
            }
        }

        private sealed class NoInstallFactory : IContentPackageInstallCoordinatorFactory
        {
            public int Calls { get; private set; }

            public ContentPackageInstallCoordinator Create(ContentPackageCatalog catalog, string packageId)
            {
                Calls++;
                throw new InvalidOperationException("A catalog refresh must not start installation.");
            }
        }

        private sealed class RejectedPackageCatalogProvider : IContentPackageCatalogProvider
        {
            public ContentPackageCatalogFailureReason Reason { get; }
            public int Calls { get; private set; }

            public RejectedPackageCatalogProvider(ContentPackageCatalogFailureReason reason) => Reason = reason;

            public Task<ContentPackageCatalogLoadResult> LoadAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Calls++;
                return Task.FromResult(ContentPackageCatalogLoadResult.Failure(Sentinel, Reason));
            }
        }

        [UnityTest]
        public IEnumerator ContentCatalogRejections_LocalizeRecoveryActionsWithoutInstalling()
        {
            var cases = new[]
            {
                (reason: ContentPackageCatalogFailureReason.AppUpdateRequired, key: "update_required", retry: false),
                (reason: ContentPackageCatalogFailureReason.UnsupportedFormat, key: "catalog_unsupported", retry: false),
                (reason: ContentPackageCatalogFailureReason.InvalidCatalog, key: "catalog_corrupt", retry: true)
            };
            Type type = typeof(ContentManagementController);
            FieldInfo loader = type.GetField("sceneLoaderOverrideForTests", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(loader, Is.Not.Null);
            PropertyInfo catalogOverride = type.GetProperty(nameof(ContentManagementController.CatalogProviderOverride));
            PropertyInfo factoryOverride = type.GetProperty(nameof(ContentManagementController.OperationFactoryOverride));
            object previousCatalog = catalogOverride.GetValue(null);
            object previousFactory = factoryOverride.GetValue(null);
            if (!ApplicationServices.IsConfigured)
                FindRuntimeType("GameApplicationBootstrap").GetMethod("EnsureConfigured").Invoke(null, null);
            yield return LocalizationSettings.InitializationOperation;
            string originalLanguage = ApplicationServices.Languages.UiLanguageId;
            string previousReturn = ContentReturnNavigation.ConsumeOrDefault(null);
            var factory = new NoInstallFactory();
            ContentManagementController controller = null;
            try
            {
                ContentManagementController.OperationFactoryOverride = factory;
                foreach (var scenario in cases)
                {
                    var provider = new RejectedPackageCatalogProvider(scenario.reason);
                    ContentManagementController.CatalogProviderOverride = provider;
                    yield return SceneManager.LoadSceneAsync("006_ContentScene", LoadSceneMode.Single);
                    controller = UnityEngine.Object.FindFirstObjectByType<ContentManagementController>();
                    Assert.That(controller, Is.Not.Null);
                    string destination = null;
                    loader.SetValue(controller, (Action<string>)(scene => destination = scene));
                    float deadline = Time.realtimeSinceStartup + 5f;
                    while (string.IsNullOrWhiteSpace(controller.InitializationError) && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    Assert.That(provider.Calls, Is.EqualTo(1), scenario.key);
                    Assert.That(controller.InitializationError, Is.Not.Null.And.Not.Empty, scenario.key);
                    VisualElement root = controller.GetComponent<UIDocument>().rootVisualElement;
                    VisualElement panel = root.Q("content-error-panel");
                    Label title = panel.Q<Label>("content-error-title");
                    Label body = panel.Q<Label>("content-error-body");
                    VisualElement retry = panel.Q("content-error-retry");
                    VisualElement home = panel.Q("content-error-home");
                    var titles = new HashSet<string>();
                    var bodies = new HashSet<string>();
                    foreach (string language in new[] { "en", "zh", "ja" })
                    {
                        string context = scenario.key + " / " + language;
                        ApplicationServices.Languages.SelectUiLanguage(language);
                        var locale = LocalizationSettings.AvailableLocales.GetLocale(language);
                        Assert.That(locale, Is.Not.Null, context);
                        var table = LocalizationSettings.StringDatabase.GetTableAsync(CardUiText.TableName, locale);
                        deadline = Time.realtimeSinceStartup + 5f;
                        while ((!table.IsDone || LocalizationSettings.SelectedLocale != locale) &&
                               Time.realtimeSinceStartup < deadline)
                            yield return null;
                        Assert.That(LocalizationSettings.SelectedLocale, Is.EqualTo(locale), context);
                        Assert.That(table.IsDone, Is.True, context);
                        Assert.That(table.Result, Is.Not.Null, context);
                        Assert.That(table.Result.LocaleIdentifier.Code, Is.EqualTo(language), context);
                        string prefix = "player_error." + scenario.key + ".";
                        string expectedTitle = table.Result.GetEntry(prefix + "title")?.GetLocalizedString(locale, null, null);
                        string expectedBody = table.Result.GetEntry(prefix + "body")?.GetLocalizedString(locale, null, null);
                        Assert.That(string.IsNullOrWhiteSpace(expectedTitle) || string.IsNullOrWhiteSpace(expectedBody),
                            Is.False, context);
                        Assert.That(titles.Add(expectedTitle), Is.True, context + " repeated a title from another language.");
                        Assert.That(bodies.Add(expectedBody), Is.True, context + " repeated a body from another language.");
                        // Observe the scene's own locale and table callbacks without forcing a presenter refresh.
                        deadline = Time.realtimeSinceStartup + 5f;
                        while ((title.text != expectedTitle || body.text != expectedBody) && Time.realtimeSinceStartup < deadline)
                            yield return null;
                        yield return null;
                        Assert.That(title.text, Is.EqualTo(expectedTitle), context);
                        Assert.That(body.text, Is.EqualTo(expectedBody), context);
                        Assert.That(controller.IsReady, Is.False, context);
                        Assert.That(panel.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex), context);
                        Assert.That(title.worldBound.height, Is.GreaterThan(0f), context);
                        Assert.That(body.worldBound.height, Is.GreaterThan(0f), context);
                        Assert.That(home.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex), context);
                        Assert.That(retry.resolvedStyle.display,
                            Is.EqualTo(scenario.retry ? DisplayStyle.Flex : DisplayStyle.None), context);
                        AssertFailureShell(root, "content-error-home");
                        if (!scenario.retry)
                            Assert.That(controller.RetryCatalog(), Is.False, context);
                        Assert.That(provider.Calls, Is.EqualTo(1), context);
                    }
                    if (scenario.retry)
                    {
                        AssertFailureShell(root, "content-error-retry", "content-error-home");
                        SendTap(retry);
                        deadline = Time.realtimeSinceStartup + 5f;
                        while ((provider.Calls < 2 || string.IsNullOrWhiteSpace(controller.InitializationError)) &&
                               Time.realtimeSinceStartup < deadline)
                            yield return null;
                        Assert.That(provider.Calls, Is.EqualTo(2));
                        Assert.That(controller.InitializationError, Is.Not.Null.And.Not.Empty);
                        yield return null;
                    }
                    ContentReturnNavigation.RememberCurrentScene("003_GachaScene");
                    SendTap(home);
                    deadline = Time.realtimeSinceStartup + 5f;
                    while (destination == null && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    Assert.That(destination, Is.EqualTo("002_MainMenuScene"), scenario.key);
                    Assert.That(provider.Calls, Is.EqualTo(scenario.retry ? 2 : 1), scenario.key);
                    Assert.That(factory.Calls, Is.Zero, scenario.key);
                }
            }
            finally
            {
                if (controller != null)
                    loader.SetValue(controller, null);
                catalogOverride.SetValue(null, previousCatalog);
                factoryOverride.SetValue(null, previousFactory);
                ContentReturnNavigation.Clear();
                if (!string.IsNullOrEmpty(previousReturn))
                    ContentReturnNavigation.RememberCurrentScene(previousReturn);
                if (ApplicationServices.IsConfigured)
                    ApplicationServices.Languages.SelectUiLanguage(originalLanguage);
            }
        }

        [UnityTest]
        public IEnumerator ContentRefreshFailure_FilterCannotReviveTheStaleCatalog()
        {
            var provider = new SuccessThenFailurePackageCatalogProvider();
            var factory = new NoInstallFactory();
            ContentManagementController.CatalogProviderOverride = provider;
            ContentManagementController.OperationFactoryOverride = factory;
            try
            {
                yield return SceneManager.LoadSceneAsync("006_ContentScene", LoadSceneMode.Single);
                ContentManagementController controller =
                    UnityEngine.Object.FindFirstObjectByType<ContentManagementController>();
                Assert.That(controller, Is.Not.Null);
                float deadline = Time.realtimeSinceStartup + 5f;
                while (!controller.IsReady && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Assert.That(controller.IsReady, Is.True, controller.InitializationError);

                Assert.That(controller.RetryCatalog(), Is.True);
                deadline = Time.realtimeSinceStartup + 5f;
                while (string.IsNullOrWhiteSpace(controller.InitializationError) &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                VisualElement root = controller.GetComponent<UIDocument>().rootVisualElement;
                TextField search = root.Q<TextField>("content-search");
                search.value = "stale-filter";
                yield return null;

                Assert.That(controller.IsReady, Is.False);
                const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
                Assert.That(typeof(ContentManagementController).GetField("catalog", instance).GetValue(controller), Is.Null);
                Assert.That(typeof(ContentManagementController).GetField("library", instance).GetValue(controller), Is.Null);
                Assert.That(controller.DownloadPreflight, Is.Null);
                Assert.That(root.Q<VisualElement>("content-error-panel").resolvedStyle.display,
                    Is.EqualTo(DisplayStyle.Flex));
                Assert.That(root.Q<ListView>("package-list").resolvedStyle.display,
                    Is.EqualTo(DisplayStyle.None));
                AssertFailureShell(root, "content-error-retry", "content-error-home");
                Assert.That(provider.Calls, Is.EqualTo(2));
                Assert.That(factory.Calls, Is.Zero);
            }
            finally
            {
                ContentManagementController.OperationFactoryOverride = null;
                ContentManagementController.CatalogProviderOverride = null;
            }
        }

        private static void AssertFailureShell(VisualElement root, params string[] actionNames)
        {
            AssertFailureShell(root, new[] { "home", "gacha", "collection", "content" }, actionNames);
        }

        private static void AssertFailureShell(VisualElement root, string[] destinations, params string[] actionNames)
        {
            string playerCopy = string.Join("\n", root.Query<Label>().ToList().Select(label => label.text));
            Assert.That(playerCopy, Does.Not.Contain(Sentinel));
            Assert.That(playerCopy, Does.Not.Contain("/storage/"));
            Assert.That(playerCopy, Does.Not.Contain("credential.example"));
            VisualElement navigation = root.Q<VisualElement>("mobile-bottom-navigation");
            Assert.That(navigation, Is.Not.Null);
            Assert.That(navigation.childCount, Is.EqualTo(destinations.Length));
            Assert.That(navigation.Q<VisualElement>("nav-settings"), Is.Null);
            foreach (string destination in destinations)
            {
                VisualElement action = navigation.Q<VisualElement>("nav-" + destination);
                Assert.That(action, Is.Not.Null, destination);
                Assert.That(action.enabledInHierarchy, Is.True, destination);
            }
            VisualElement settings = root.Q<VisualElement>("mobile-top-bar").Q<VisualElement>("nav-settings");
            Assert.That(settings, Is.Not.Null, "Catalog failure must not hide settings/recovery.");
            Assert.That(settings.enabledInHierarchy, Is.True);
            foreach (string actionName in actionNames)
            {
                VisualElement action = root.Q<VisualElement>(actionName);
                Assert.That(action, Is.Not.Null, actionName);
                Assert.That(action.enabledInHierarchy, Is.True, actionName);
                string label = action is Button button ? button.text : action.Q<Label>()?.text;
                Assert.That(label, Is.Not.Empty, actionName);
            }
        }

        private static IEnumerator WaitForLocalizedErrorTitle(Label title, string expected)
        {
            Assert.That(title, Is.Not.Null);
            // Observe the consumer's TextChanged update. Do not preload the table or refresh the presenter here.
            float deadline = Time.realtimeSinceStartup + 3f;
            while (title.text != expected && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(title.text, Is.EqualTo(expected), "The visible error must finish localizing after the language switch.");
        }

        private static IEnumerator WaitForInitialCatalogFailure(FailOnceCatalogProvider provider, VisualElement error)
        {
            Assert.That(error, Is.Not.Null);
            // Start now presents its loading shell for a frame before loading the catalog.
            // Observe the real failed request and applied layout before exercising recovery.
            float deadline = Time.realtimeSinceStartup + 3f;
            while ((provider.Calls == 0 || error.resolvedStyle.display != DisplayStyle.Flex) &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(provider.Calls, Is.EqualTo(1), "The initial request must fail exactly once before retry.");
        }

        private static void SendTap(VisualElement control)
        {
            Assert.That(control, Is.Not.Null);
            Vector2 position = control.worldBound.center;
            using (PointerDownEvent down = PointerDownEvent.GetPooled(new Event
                   {
                       type = EventType.MouseDown,
                       button = 0,
                       mousePosition = position
                   }))
                control.SendEvent(down);
            using (PointerUpEvent up = PointerUpEvent.GetPooled(new Event
                   {
                       type = EventType.MouseUp,
                       button = 0,
                       mousePosition = position
                   }))
                control.SendEvent(up);
        }

        private static Type FindRuntimeType(string name)
        {
            Type type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType(name, false))
                .FirstOrDefault(candidate => candidate != null);
            Assert.That(type, Is.Not.Null, name);
            return type;
        }

        private static void SetStaticProperty(Type type, string name, object value)
        {
            type.GetProperty(name)?.SetValue(null, value);
        }

        private static T GetProperty<T>(object target, string name)
        {
            return (T)target.GetType().GetProperty(name).GetValue(target);
        }

        private static bool InvokeBool(object target, string name)
        {
            return (bool)target.GetType().GetMethod(name).Invoke(target, null);
        }
    }
}
