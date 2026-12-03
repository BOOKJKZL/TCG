using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Gacha.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

public class MobileDesignSystemContractTests
{
    private const string MobileUiPath = "Assets/Resources/UI/Mobile";
    private const string StylesPath = "Assets/Resources/UI/MobileGameDesignSystem.uss";
    private const string HomeStylesPath = "Assets/Resources/UI/HomeView.uss";
    private const string TokensPath = "Assets/Resources/UI/CoreNeutralTokens.uss";
    private const string HomeTokensPath = "Assets/Resources/UI/HomeShowcaseTokens.uss";

    private static readonly (string File, string Root)[] Templates =
    {
        ("MobileAction.uxml", "mobile-action"),
        ("MobilePageShell.uxml", "mobile-page"),
        ("MobileTopBar.uxml", "mobile-top-bar"),
        ("MobileBottomNavigation.uxml", "mobile-bottom-navigation"),
        ("MobileCard.uxml", "mobile-card"),
        ("MobileStateView.uxml", "mobile-state-view"),
        ("MobileProgress.uxml", "mobile-progress"),
        ("MobileToast.uxml", "mobile-toast"),
        ("MobileSheet.uxml", "mobile-sheet")
    };

    [Test]
    public void Templates_ImportAndExposeStableNamedRoots()
    {
        foreach ((string file, string rootName) in Templates)
        {
            string path = MobileUiPath + "/" + file;
            VisualTreeAsset asset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(path);
            Assert.That(asset, Is.Not.Null, path);
            VisualElement tree = asset.CloneTree();
            VisualElement root = tree.Q<VisualElement>(rootName);
            Assert.That(root, Is.Not.Null, path);
            Assert.That(root.styleSheets.count, Is.GreaterThan(0),
                path + " must link the shared stylesheet explicitly.");
        }
    }

    [Test]
    public void Templates_AvoidNativeButtonsAndInlineDurableStyles()
    {
        foreach ((string file, _) in Templates)
        {
            string path = MobileUiPath + "/" + file;
            string source = File.ReadAllText(path).Replace("\r\n", "\n");
            Assert.That(source, Does.Not.Contain("<ui:Button"), path);
            Assert.That(source, Does.Not.Match(@"\sstyle\s*="), path);
            Assert.That(source, Does.Contain("MobileGameDesignSystem.uss"), path);
        }
    }

    [Test]
    public void Styles_UseUnitySupportedMobileContracts()
    {
        string styles = File.ReadAllText(StylesPath).Replace("\r\n", "\n");
        string[] unsupported =
        {
            "gap", "z-index", "box-shadow", "filter", "outline", "gradient", ":nth-child"
        };
        foreach (string property in unsupported)
            Assert.That(styles, Does.Not.Match(@"(?m)(^|[;{]\s*)" + Regex.Escape(property) + @"\s*[:(]"), property);
        Assert.That(styles, Does.Not.Contain("url(http"));
        Assert.That(styles, Does.Not.Contain(".mobile-action:active"),
            "Android press feedback must not mutate the action root render node.");

        Match action = Regex.Match(styles, @"(?ms)^\.mobile-action\s*\{(?<body>.*?)\}");
        Match pressed = Regex.Match(styles, @"(?ms)^\.mobile-action__label\.is-pressed\s*\{(?<body>.*?)\}");
        Assert.That(action.Success, Is.True);
        Assert.That(action.Groups["body"].Value, Does.Contain("min-height: 50px;"));
        Assert.That(action.Groups["body"].Value, Does.Not.Match(@"(?m)^\s*height\s*:"),
            "Long localized labels must be allowed to grow beyond the minimum touch target.");
        Assert.That(action.Groups["body"].Value, Does.Not.Contain("transition"));
        Assert.That(action.Groups["body"].Value, Does.Not.Contain("scale"));
        Assert.That(pressed.Success, Is.True);
        Assert.That(pressed.Groups["body"].Value, Does.Contain("color:"));
        Assert.That(pressed.Groups["body"].Value, Does.Not.Contain("background-color:"));
        Assert.That(pressed.Groups["body"].Value, Does.Not.Contain("border-color:"));
        Assert.That(MobileUiTokens.MinimumTouchTarget, Is.GreaterThanOrEqualTo(48f));
    }

    [Test]
    public void CoreNeutral_ImportsOnePaletteForSharedComponentsAndHome()
    {
        Assert.That(AssetDatabase.LoadAssetAtPath<StyleSheet>(TokensPath), Is.Not.Null);
        foreach (string path in new[] { StylesPath, HomeStylesPath })
        {
            Assert.That(AssetDatabase.GetDependencies(path), Does.Contain(TokensPath),
                path + " must resolve the shared palette as an imported Unity asset.");
            string source = File.ReadAllText(path);
            Assert.That(source, Does.Not.Match(@"#[0-9A-Fa-f]{3,8}\b|\brgba?\s*\("),
                path + " must consume semantic tokens rather than duplicate palette values.");
        }
    }

    [Test]
    public void ShowcasePalette_IsScopedAndImportedOnlyByApprovedPages()
    {
        string[] scopes = { ".home-showcase", ".collection-theme" };
        string[] themeStyles =
        {
            HomeStylesPath,
            "Assets/Resources/UI/StartView.uss",
            "Assets/Resources/UI/FirstRunContentSetup.uss",
            "Assets/Resources/UI/PokedexStyles.uss",
            "Assets/Resources/UI/SettingsView.uss",
            "Assets/UI/Styles.uss",
            "Assets/UI/CollectionShowcase.uss",
            "Assets/UI/ContentShowcase.uss"
        };
        Assert.That(AssetDatabase.LoadAssetAtPath<StyleSheet>(HomeTokensPath), Is.Not.Null);
        string tokens = Regex.Replace(File.ReadAllText(HomeTokensPath), @"/\*.*?\*/", string.Empty, RegexOptions.Singleline);
        MatchCollection tokenRules = Regex.Matches(tokens, @"([^{}]+)\{([^{}]*)\}");
        Assert.That(tokenRules.Cast<Match>().SelectMany(rule => rule.Groups[1].Value.Split(','))
            .Select(selector => selector.Trim()).Distinct(), Is.EquivalentTo(scopes),
            "Showcase palette variables must only apply to the explicit page scopes.");
        foreach (Match rule in tokenRules)
        {
            Assert.That(rule.Groups[2].Value, Does.Contain("--home-"));
            Assert.That(rule.Groups[2].Value, Does.Not.Contain("--ui-"),
                "The showcase theme must not override the shared palette.");
        }
        foreach (string path in themeStyles)
        {
            Assert.That(File.ReadAllText(path), Does.Match(@"@import\s+url\([^)]*HomeShowcaseTokens\.uss"),
                path + " must import the showcase palette explicitly.");
            Assert.That(AssetDatabase.GetDependencies(path), Does.Contain(HomeTokensPath), path);
        }
        foreach (string directory in new[] { "Assets/Resources/UI", "Assets/UI" })
        foreach (string filename in Directory.EnumerateFiles(directory, "*.uss", SearchOption.AllDirectories))
        {
            string path = filename.Replace('\\', '/');
            if (path == HomeTokensPath || themeStyles.Contains(path))
                continue;
            string source = File.ReadAllText(filename);
            Assert.That(source, Does.Not.Contain("HomeShowcaseTokens.uss"), path);
            if (path != StylesPath)
            {
                Assert.That(source, Does.Not.Match(@"var\(\s*--home-"), path);
                continue;
            }

            string sharedRules = Regex.Replace(source, @"/\*.*?\*/|@import[^;]+;", string.Empty, RegexOptions.Singleline);
            foreach (Match rule in Regex.Matches(sharedRules, @"([^{}]+)\{([^{}]*)\}"))
            {
                if (!Regex.IsMatch(rule.Groups[2].Value, @"var\(\s*--home-"))
                    continue;
                foreach (string selector in rule.Groups[1].Value.Split(','))
                    Assert.That(selector, Does.Match(@"^\s*(?:(?:\.mobile-bottom-navigation)?\.collection-navigation|(?:\.home-showcase|\.collection-theme)\s+\.game-exit-confirmation)(?=\s|$)"),
                        "Shared showcase tokens require opt-in collection navigation or a themed exit confirmation.");
            }
        }
    }

    [TestCase("text", "canvas")]
    [TestCase("text", "surface")]
    [TestCase("text", "raised")]
    [TestCase("text-secondary", "canvas")]
    [TestCase("text-secondary", "surface")]
    [TestCase("text-secondary", "raised")]
    [TestCase("primary", "surface")]
    [TestCase("primary", "raised")]
    [TestCase("primary", "primary-soft")]
    [TestCase("on-primary", "primary")]
    [TestCase("primary-soft", "primary")]
    [TestCase("on-primary", "error")]
    [TestCase("error-surface", "error")]
    [TestCase("success", "success-surface")]
    [TestCase("warning", "warning-surface")]
    [TestCase("error", "error-surface")]
    public void CoreNeutral_TextAndStatePairsMeetMinimumContrast(string foreground, string background)
    {
        string source = File.ReadAllText(TokensPath);
        double foregroundLuminance = Luminance(ReadTokenColor(source, foreground));
        double backgroundLuminance = Luminance(ReadTokenColor(source, background));
        double contrast = (Math.Max(foregroundLuminance, backgroundLuminance) + 0.05d) /
                          (Math.Min(foregroundLuminance, backgroundLuminance) + 0.05d);
        Assert.That(contrast, Is.GreaterThanOrEqualTo(4.5d),
            foreground + " on " + background + " must remain readable, including pressed and disabled text.");
    }

    [Test]
    public void ActionStates_KeepPermanentRootRenderContract()
    {
        using var action = new MobileActionControl("test-action", "Action", () => { });
        int childCount = action.Root.childCount;
        string[] rootClasses = action.Root.GetClasses().OrderBy(value => value).ToArray();
        PickingMode pickingMode = action.Root.pickingMode;
        bool focusable = action.Root.focusable;
        bool enabledSelf = action.Root.enabledSelf;
        StyleEnum<DisplayStyle> display = action.Root.style.display;
        StyleEnum<Visibility> visibility = action.Root.style.visibility;

        action.SetEnabled(false);
        action.SetLoading(true);
        action.SetSelected(true);
        action.SetLoading(false);
        action.SetEnabled(true);
        action.SetSelected(false);

        Assert.That(action.Root, Is.Not.TypeOf<Button>());
        Assert.That(action.Root.childCount, Is.EqualTo(childCount));
        Assert.That(action.Root.GetClasses().OrderBy(value => value), Is.EqualTo(rootClasses));
        Assert.That(action.Root.pickingMode, Is.EqualTo(pickingMode));
        Assert.That(action.Root.focusable, Is.EqualTo(focusable));
        Assert.That(action.Root.enabledSelf, Is.EqualTo(enabledSelf));
        Assert.That(action.Root.style.display, Is.EqualTo(display));
        Assert.That(action.Root.style.visibility, Is.EqualTo(visibility));
        Assert.That(action.Label.pickingMode, Is.EqualTo(PickingMode.Ignore));
        Assert.That(action.LoadingIndicator.pickingMode, Is.EqualTo(PickingMode.Ignore));
        Assert.That(action.Label.ClassListContains("is-disabled"), Is.False);
        Assert.That(action.LoadingIndicator.ClassListContains("is-visible"), Is.False);
    }

    [Test]
    public void Components_ExposeFixedSlotsForPageAndStateComposition()
    {
        using var shell = new MobilePageShell("test-page");
        var topBar = new MobileTopBar("A localized title", "A localized subtitle");
        using var first = new MobileActionControl("first", "First", () => { }, MobileActionTone.Navigation);
        using var second = new MobileActionControl("second", "Second", () => { }, MobileActionTone.Navigation);
        var navigation = new MobileBottomNavigation(first, second);
        var card = new MobileCard();
        var empty = new MobileEmptyState("Nothing here", "Install content to continue.");

        shell.HeaderSlot.Add(topBar.Root);
        shell.ContentSlot.Add(card.Root);
        shell.ContentSlot.Add(empty.Root);
        shell.BottomNavigationSlot.Add(navigation.Root);
        navigation.Select(1);

        Assert.That(shell.Root.Q<VisualElement>("safe-area"), Is.SameAs(shell.SafeArea));
        Assert.That(shell.Root.Q<VisualElement>("overlay-layer"), Is.SameAs(shell.OverlayLayer));
        Assert.That(shell.Root.Q<VisualElement>("modal-layer"), Is.SameAs(shell.ModalLayer));
        Assert.That(shell.OverlayLayer.parent, Is.SameAs(shell.SafeArea),
            "Transient messages must inherit the page Safe Area.");
        Assert.That(shell.ModalLayer.parent, Is.SameAs(shell.Root),
            "Modal sheets own their edge-to-edge scrim and Safe Area binding.");
        Assert.That(topBar.Leading.childCount, Is.Zero);
        Assert.That(topBar.Root.Q<VisualElement>(className: "mobile-top-bar__lens"), Is.Null);
        Assert.That(topBar.Root.Query<VisualElement>(className: "mobile-top-bar__light").ToList(), Is.Empty);
        Assert.That(card.Root.childCount, Is.EqualTo(3));
        Assert.That(navigation.Count, Is.EqualTo(2));
        Assert.That(first.IsSelected, Is.False);
        Assert.That(second.IsSelected, Is.True);
        Assert.That(navigation.Root.Children().Any(child => child is Button), Is.False);
    }

    [Test]
    public void ErrorAndOverlayComponents_KeepStructuredStateAndFixedActions()
    {
        int retries = 0;
        using var error = new MobileErrorState(() => retries++, () => { }, () => { }, () => { });
        PlayerUiError playerError = PlayerUiErrorMapper.Create(PlayerUiErrorCode.Offline);
        error.Presenter.Show(playerError);

        Assert.That(error.Presenter.Current, Is.SameAs(playerError));
        Assert.That(error.Root.Q<Button>(), Is.Null);
        Assert.That(error.Actions.childCount, Is.EqualTo(4));
        Assert.That(error.Title.text, Does.Not.Contain("/storage/emulated/0"));
        Assert.That(error.RetrySlot.style.display.value, Is.EqualTo(DisplayStyle.Flex));

        using var unavailableActions = new MobileErrorState(null, null, null, null);
        unavailableActions.Presenter.Show(playerError);
        Assert.That(unavailableActions.RetrySlot.style.display.value, Is.EqualTo(DisplayStyle.None));
        Assert.That(unavailableActions.ManageContentSlot.style.display.value, Is.EqualTo(DisplayStyle.None));
        Assert.That(unavailableActions.HomeSlot.style.display.value, Is.EqualTo(DisplayStyle.None));
        Assert.That(unavailableActions.CloseSlot.style.display.value, Is.EqualTo(DisplayStyle.None));

        var progress = new MobileProgressView("Download");
        progress.Set(140f);
        Assert.That(progress.Bar.value, Is.EqualTo(100f));
        Assert.That(progress.Value.text, Is.EqualTo("100%"));
        progress.Set(-20f);
        Assert.That(progress.Bar.value, Is.EqualTo(0f));

        using var toast = new MobileToastPresenter();
        toast.Show("Saved", MobileStatusTone.Success, 0);
        Assert.That(toast.IsVisible, Is.True);
        toast.HideImmediately();
        Assert.That(toast.IsVisible, Is.False);

        using var confirmation = new MobileConfirmationPresenter();
        confirmation.Show("Remove?", "Progress stays saved.", "Remove", "Cancel", null, destructive: true);
        Assert.That(confirmation.DangerConfirmSlot.style.display.value, Is.EqualTo(DisplayStyle.Flex));
        Assert.That(confirmation.ConfirmSlot.style.display.value, Is.EqualTo(DisplayStyle.None));
        Assert.That(confirmation.Root.Q<Button>(), Is.Null);
    }

    private static Color ReadTokenColor(string source, string name)
    {
        MatchCollection declarations = Regex.Matches(source,
            @"--ui-" + Regex.Escape(name) + @"\s*:\s*(#[0-9A-Fa-f]{6})\s*;");
        Assert.That(declarations.Count, Is.EqualTo(1), "The palette must define " + name + " once.");
        Assert.That(ColorUtility.TryParseHtmlString(declarations[0].Groups[1].Value, out Color color), Is.True);
        return color;
    }

    private static double Luminance(Color color) =>
        0.2126d * LinearChannel(color.r) + 0.7152d * LinearChannel(color.g) + 0.0722d * LinearChannel(color.b);

    private static double LinearChannel(double value) =>
        value <= 0.04045d ? value / 12.92d : Math.Pow((value + 0.055d) / 1.055d, 2.4d);
}
