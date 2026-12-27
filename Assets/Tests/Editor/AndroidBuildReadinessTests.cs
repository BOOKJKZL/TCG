using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Gacha.EditorTools;
using NUnit.Framework;
using UnityEditor;

internal static class EditorTestInputs
{
    public const string Company = "Personal";
    public const string Product = "Universal Gacha Simulator";
    public const string QaCompany = "CodexGachaGalleryQA";
    public const string QaProduct = "StudioGachaQA";

    // The QA project has only a sample. Original files are comparison inputs only.
    public static (string Source, string Imports) Resolve()
    {
        string source = Environment.GetEnvironmentVariable("GACHA_TEST_SOURCE_ROOT");
        string imports = Environment.GetEnvironmentVariable("GACHA_TEST_FULL_CONTENT_ROOT");
        string current = Directory.GetCurrentDirectory();
        if (source == null && imports == null)
        {
            Assert.That(PlayerSettings.productName, Is.EqualTo(Product));
            return (null, Path.Combine(current, "LocalContent", "Imports"));
        }

        Assert.That(PlayerSettings.companyName, Is.EqualTo(QaCompany));
        Assert.That(PlayerSettings.productName, Is.EqualTo(QaProduct));
        source = RequireRoot(source);
        imports = RequireRoot(imports);
        Assert.That(string.Equals(source, current, StringComparison.OrdinalIgnoreCase), Is.False);
        Assert.That(Directory.Exists(Path.Combine(source, "ProjectSettings")), Is.True);
        Assert.That(Directory.Exists(Path.Combine(source, "Assets")), Is.True);
        Assert.That(imports, Is.EqualTo(Path.Combine(source, "LocalContent", "Imports")));
        return (source, imports);
    }

    private static string RequireRoot(string value)
    {
        Assert.That(string.IsNullOrWhiteSpace(value), Is.False, "Both absolute QA input roots are required.");
        string path = value.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar)
            .TrimEnd(Path.DirectorySeparatorChar);
        Assert.That(Path.IsPathRooted(path), Is.True);
        Assert.That(path.StartsWith(@"\\", StringComparison.Ordinal), Is.False);
        Assert.That(path, Is.EqualTo(Path.GetFullPath(path)));
        Assert.That(Directory.Exists(path), Is.True, "Required original QA input is missing.");
        return path;
    }
}

public class AndroidBuildReadinessTests
{
    private const string AndroidIdentifier = "com.personal.universalgacha";
    private static readonly string[] GameplayScenes =
    {
        "001_StartScene",
        "002_MainMenuScene",
        "003_GachaScene",
        "004_CollectionScene",
        "005_SettingScene",
        "006_ContentScene"
    };

    [Test]
    public void AndroidBuild_UsesStableIdentityAndAllGameplayScenes()
    {
        Assert.That(PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android), Is.EqualTo(AndroidIdentifier));
        string source = EditorTestInputs.Resolve().Source;
        if (source != null)
        {
            AssertIsolatedSettings(source);
            AssertIsolatedScenes(source);
        }

        string[] scenes = EditorBuildSettings.scenes
            .Where(scene => scene.enabled)
            .Select(scene => Path.GetFileNameWithoutExtension(scene.path))
            .ToArray();
        Assert.That(scenes, Is.EqualTo(source == null ? GameplayScenes : GameplayScenes.Skip(1).ToArray()));
    }

    private static void AssertIsolatedSettings(string source)
    {
        const string version = "ProjectSettings/ProjectVersion.txt";
        string originalVersion = File.ReadAllText(Path.Combine(source, version));
        Assert.That(File.ReadAllText(version), Is.EqualTo(originalVersion));
        Assert.That(originalVersion.Split('\r', '\n')[0],
            Is.EqualTo("m_EditorVersion: " + UnityEngine.Application.unityVersion));

        const string settings = "ProjectSettings/ProjectSettings.asset";
        string original = File.ReadAllText(Path.Combine(source, settings));
        Assert.That(Setting(original, "companyName"), Is.EqualTo(EditorTestInputs.Company));
        Assert.That(Setting(original, "productName"), Is.EqualTo(EditorTestInputs.Product));
        Assert.That(Setting(original, "bundleVersion"), Is.EqualTo(PlayerSettings.bundleVersion));
        Assert.That(Setting(original, "AndroidBundleVersionCode"),
            Is.EqualTo(PlayerSettings.Android.bundleVersionCode.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        Assert.That(Regex.IsMatch(original, @"(?m)^  applicationIdentifier:\r?\n    Android: " +
            Regex.Escape(AndroidIdentifier) + @"\r?$"), Is.True);
        Assert.That(Regex.IsMatch(original, @"(?m)^  AndroidKey(?:store|alias)Name:[ \t]*\S"), Is.False);

        // Mirror the five permitted substitutions without including project metadata in assertion output.
        string expected = ReplaceSetting(original, "companyName", EditorTestInputs.QaCompany);
        expected = ReplaceSetting(expected, "productName", EditorTestInputs.QaProduct);
        foreach (string key in new[] { "cloudProjectId", "organizationId", "projectName" })
            expected = ReplaceSetting(expected, key, "");
        Assert.That(File.ReadAllBytes(settings).SequenceEqual(Encoding.UTF8.GetBytes(expected)), Is.True,
            "QA PlayerSettings must differ only by the approved identity and cleared cloud fields.");
    }

    private static string Setting(string text, string key)
    {
        MatchCollection matches = Regex.Matches(text, @"(?m)^  " + key + @":([^\r\n]*)");
        Assert.That(matches.Count, Is.EqualTo(1), key);
        string value = matches[0].Groups[1].Value.TrimStart(' ');
        Assert.That(string.IsNullOrWhiteSpace(value), Is.False, key);
        return value;
    }

    private static string ReplaceSetting(string text, string key, string value)
    {
        Setting(text, key); // Require exactly one populated field in the original.
        return Regex.Replace(text, @"(?m)^  " + key + @":[^\r\n]*", "  " + key + ": " + value);
    }

    private static void AssertIsolatedScenes(string source)
    {
        const string build = "ProjectSettings/EditorBuildSettings.asset";
        string original = File.ReadAllText(Path.Combine(source, build));
        var entries = Regex.Matches(original,
            @"(?m)^  - enabled: ([01])\r?\n    path: ([^\r\n]+)\r?\n    guid: ([a-f0-9]{32})\r?$");
        Assert.That(entries.Count, Is.EqualTo(GameplayScenes.Length + 1));
        Assert.That(Regex.Matches(original, @"(?m)^  - enabled:").Count, Is.EqualTo(entries.Count));
        Assert.That(entries[0].Groups[1].Value, Is.EqualTo("0"));
        Assert.That(entries[0].Groups[2].Value, Is.EqualTo("Assets/Scenes/SampleScene.unity"));
        for (int i = 0; i < GameplayScenes.Length; ++i)
        {
            Match entry = entries[i + 1];
            string path = "Assets/Scenes/" + GameplayScenes[i] + ".unity";
            Assert.That(entry.Groups[1].Value, Is.EqualTo("1"), path);
            Assert.That(entry.Groups[2].Value, Is.EqualTo(path));
            Assert.That(File.Exists(Path.Combine(source, path)), Is.True, path);
            string guid = entry.Groups[3].Value;
            Assert.That(File.ReadAllLines(Path.Combine(source, path + ".meta")), Does.Contain("guid: " + guid));
            Assert.That(AssetDatabase.AssetPathToGUID(path), Is.EqualTo(guid));
            Assert.That(EditorBuildSettings.scenes.Count(scene => scene.path == path && scene.enabled == (i > 0)),
                Is.EqualTo(1), path);
        }

        // The source enables all six scenes. Only the boot scene is disabled in QA.
        int flag = entries[1].Groups[1].Index;
        string expected = original.Remove(flag, 1).Insert(flag, "0");
        Assert.That(File.ReadAllBytes(build).SequenceEqual(Encoding.UTF8.GetBytes(expected)), Is.True,
            "Unexpected QA build scene changes.");
    }

    [Test]
    public void AndroidBuild_DoesNotEmbedPrivateImportedContent()
    {
        Assert.That(Directory.Exists("Assets/StreamingAssets/LocalContent"), Is.False);
        Assert.That(AndroidSmokeBuilder.OutputPath.Replace('\\', '/'), Does.StartWith("Builds/"),
            "Build artifacts must remain outside Assets so they cannot inflate the application package.");
        Assert.That(AndroidSmokeBuilder.EmulatorOutputPath.Replace('\\', '/'), Does.StartWith("Builds/"));
        Assert.That(AndroidSmokeBuilder.EmulatorOutputPath, Does.Contain("x86_64"),
            "The emulator acceptance artifact must state its non-production ABI explicitly.");
        Assert.That(AndroidSmokeBuilder.SmokeArchitecture, Is.EqualTo(AndroidArchitecture.ARM64),
            "The production smoke build must force ARM64 even when mutable editor state still selects x86_64.");
        Assert.That(AndroidSmokeBuilder.EmulatorArchitecture, Is.EqualTo(AndroidArchitecture.X86_64));
        Assert.That(
            (AndroidSmokeBuilder.SmokeBuildOptions & BuildOptions.CleanBuildCache) != 0,
            Is.True,
            "Smoke builds must compact incremental Android archive tombstones before package-size verification.");
        Assert.That(
            (AndroidSmokeBuilder.EmulatorBuildOptions & BuildOptions.CleanBuildCache) != 0,
            Is.True,
            "Emulator acceptance builds must also compact incremental archive tombstones before size verification.");
        Assert.That(AndroidSmokeBuilder.EmulatorUsesBuiltInRenderPipeline, Is.True,
            "The x86_64 emulator artifact must isolate SwiftShader URP failures from software acceptance.");

        Assert.That(AndroidReleaseBuilder.OutputDirectory.Replace('\\', '/'),
            Is.EqualTo("Builds/Android/Release"));
        Assert.That(AndroidReleaseBuilder.ReleaseArchitecture, Is.EqualTo(AndroidArchitecture.ARM64));
        Assert.That(
            AndroidReleaseBuilder.ReleaseBuildOptions & AndroidReleaseBuilder.ForbiddenReleaseBuildOptions,
            Is.EqualTo(BuildOptions.None),
            "Stable builds must not include development, debugging, profiler, test, assertion, or connection flags.");
        Assert.That(
            (AndroidReleaseBuilder.ReleaseBuildOptions & BuildOptions.CleanBuildCache) != 0,
            Is.True);
        Assert.That(
            (AndroidReleaseBuilder.ReleaseBuildOptions & BuildOptions.CompressWithLz4HC) != 0,
            Is.True);
        Assert.That(
            AndroidReleaseBuilder.GetOutputPath("0.1.1", 2).Replace('\\', '/'),
            Is.EqualTo("Builds/Android/Release/UniversalGachaSimulator-release-0.1.1+2.apk"));
    }

    [Test]
    public void AndroidRelease_RequiresStrictlyNewVersionAndNonDevelopmentOptions()
    {
        Assert.DoesNotThrow(() => AndroidReleaseBuilder.ValidateVersion("0.1.1", 2, 1));
        Assert.Throws<System.ArgumentOutOfRangeException>(
            () => AndroidReleaseBuilder.ValidateVersion("0.1.1", 1, 1));
        Assert.Throws<System.ArgumentException>(
            () => AndroidReleaseBuilder.ValidateVersion("release-one", 2, 1));
        Assert.DoesNotThrow(
            () => AndroidReleaseBuilder.ValidateBuildOptions(AndroidReleaseBuilder.ReleaseBuildOptions));
        Assert.Throws<System.InvalidOperationException>(
            () => AndroidReleaseBuilder.ValidateBuildOptions(
                AndroidReleaseBuilder.ReleaseBuildOptions | BuildOptions.Development));
        Assert.Throws<System.InvalidOperationException>(
            () => AndroidReleaseBuilder.ValidateBuildOptions(BuildOptions.CompressWithLz4HC));
    }

    [Test]
    public void AndroidBuild_UsesOnlyTheNewInputSystem()
    {
        const string settingsPath = "ProjectSettings/ProjectSettings.asset";
        string settings = File.ReadAllText(settingsPath);

        Assert.That(settings, Does.Contain("  activeInputHandler: 1"),
            "Android does not support Active Input Handling = Both in Unity 6. " +
            "The project uses InputSystemUIInputModule and must keep only the new Input System enabled.");
        Assert.That(settings, Does.Not.Contain("  activeInputHandler: 2"));
    }

    [Test]
    public void AndroidRecovery_UsesSystemDocumentPickerWithoutBroadStoragePermission()
    {
        const string bridgePath = "Assets/Plugins/Android/RecoveryDocumentBridge.java";
        Assert.That(File.Exists(bridgePath), Is.True);
        string bridge = File.ReadAllText(bridgePath);

        Assert.That(bridge, Does.Contain("Intent.ACTION_CREATE_DOCUMENT"));
        Assert.That(bridge, Does.Contain("Intent.ACTION_OPEN_DOCUMENT"));
        Assert.That(bridge, Does.Contain("MAXIMUM_BYTES"));
        Assert.That(bridge, Does.Not.Contain("READ_EXTERNAL_STORAGE"));
        Assert.That(bridge, Does.Not.Contain("WRITE_EXTERNAL_STORAGE"));
        Assert.That(bridge, Does.Not.Contain("MANAGE_EXTERNAL_STORAGE"));
    }
}
