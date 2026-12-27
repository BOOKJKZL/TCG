using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Gacha.Application;
using Gacha.Infrastructure.Content;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

public class RemoteContentBootstrapTests
{
    private const string QaCatalogUrl = "http://127.0.0.1:43177/catalog.json";
    private const int MaximumBytes = 1024 * 1024;
    private const string EnvironmentKey = "GACHA_CONTENT_CATALOG_URL";
    private const string BundledConfigurationResource = "Data/RemoteContent";
    private const string PublicCatalogUrl =
        "https://universal-gacha-content.jiejingleek.chatgpt.site/api/content/catalog.json";

    [Test]
    public void BundledConfiguration_ProvidesCredentialFreePublicCatalogDefault()
    {
        string source = EditorTestInputs.Resolve().Source;
        TextAsset asset = Resources.Load<TextAsset>(BundledConfigurationResource);
        Assert.That(asset, Is.Not.Null, "The APK needs a bundled catalog default.");
        if (source == null)
        {
            AssertBundle(asset.text, PublicCatalogUrl, 15);
            return;
        }

        const string relative = "Assets/Resources/Data/RemoteContent.json";
        AssertBundle(File.ReadAllText(Path.Combine(source, relative)), PublicCatalogUrl, 15);
        AssertBundle(asset.text, QaCatalogUrl, 3);
        Assert.That(asset.text == File.ReadAllText(relative), Is.True, "Unexpected QA resource on disk.");

        string local = File.ReadAllText("LocalContent/remote-content.json");
        JObject overlay = ReadObject(local);
        Assert.That(overlay.Properties().Select(property => property.Name), Is.EqualTo(new[] { "catalogUrl" }));
        Assert.That(overlay.Value<string>("catalogUrl") == QaCatalogUrl, Is.True);
        AssertParsedConfiguration("ParseRemoteContentConfiguration", new object[] { local }, QaCatalogUrl, 0, 0);

        // In the editor the URL override wins. Only the bundled QA resource supplies the 3-second limit.
        Assert.That(Environment.GetEnvironmentVariable(EnvironmentKey) == QaCatalogUrl, Is.True);
        AssertParsedConfiguration("LoadRemoteContentConfiguration", null, QaCatalogUrl, 0, 0);
        Assert.That(HttpContentPackageCatalogProvider.DefaultTimeout, Is.EqualTo(TimeSpan.FromSeconds(15)));
        Assert.That(HttpContentPackageCatalogProvider.DefaultMaximumCatalogBytes, Is.EqualTo(MaximumBytes));
    }

    private static JObject ReadObject(string json)
    {
        return JObject.Parse(json, new JsonLoadSettings
        {
            DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error
        });
    }

    private static void AssertBundle(string json, string expectedUrl, int timeout)
    {
        JObject configuration = ReadObject(json);
        Assert.That(
            configuration.Properties().Select(property => property.Name),
            Is.EquivalentTo(new[] { "catalogUrl", "timeoutSeconds", "maxCatalogBytes" }));
        Assert.That(configuration["catalogUrl"].Type, Is.EqualTo(JTokenType.String));
        Assert.That(configuration["timeoutSeconds"].Type, Is.EqualTo(JTokenType.Integer));
        Assert.That(configuration["maxCatalogBytes"].Type, Is.EqualTo(JTokenType.Integer));
        Assert.That(configuration.Value<string>("catalogUrl") == expectedUrl, Is.True, "Unexpected catalog endpoint.");
        Assert.That(configuration.Value<int>("timeoutSeconds"), Is.EqualTo(timeout));
        Assert.That(configuration.Value<int>("maxCatalogBytes"), Is.EqualTo(MaximumBytes));
        AssertParsedConfiguration("ParseRemoteContentConfiguration", new object[] { json }, expectedUrl, timeout, MaximumBytes);

        var catalogUri = new Uri(configuration.Value<string>("catalogUrl"), UriKind.Absolute);
        bool qa = expectedUrl == QaCatalogUrl;
        Assert.That(catalogUri.Scheme, Is.EqualTo(qa ? Uri.UriSchemeHttp : Uri.UriSchemeHttps));
        Assert.That(catalogUri.IsLoopback, Is.EqualTo(qa));
        Assert.That(catalogUri.UserInfo, Is.Empty);
        Assert.That(catalogUri.Fragment, Is.Empty);
        Assert.That(
            configuration.Properties().Any(property =>
                property.Name.IndexOf("token", StringComparison.OrdinalIgnoreCase) >= 0 ||
                property.Name.IndexOf("secret", StringComparison.OrdinalIgnoreCase) >= 0 ||
                property.Name.IndexOf("credential", StringComparison.OrdinalIgnoreCase) >= 0 ||
                property.Name.IndexOf("key", StringComparison.OrdinalIgnoreCase) >= 0),
            Is.False,
            "The APK may contain only the anonymous read URL and bounded client settings.");
    }

    private static void AssertParsedConfiguration(
        string method, object[] arguments, string expectedUrl, int timeout, int maximumBytes)
    {
        MethodInfo reader = typeof(GameApplicationBootstrap).GetMethod(
            method, BindingFlags.NonPublic | BindingFlags.Static);
        Assert.That(reader, Is.Not.Null);
        object parsed = reader.Invoke(null, arguments);
        Assert.That(parsed, Is.Not.Null);
        Type type = parsed.GetType();
        Assert.That((string)type.GetField("catalogUrl").GetValue(parsed) == expectedUrl, Is.True);
        Assert.That(type.GetField("timeoutSeconds").GetValue(parsed), Is.EqualTo(timeout));
        Assert.That(type.GetField("maxCatalogBytes").GetValue(parsed), Is.EqualTo(maximumBytes));
    }

    [Test]
    public void EnvironmentCatalogUrl_CreatesRemoteProviderWithoutRepositorySecrets()
    {
        string previous = Environment.GetEnvironmentVariable(EnvironmentKey);
        Environment.SetEnvironmentVariable(
            EnvironmentKey,
            "https://content.example.test/private/catalog.json");
        IDisposable provider = null;
        try
        {
            MethodInfo create = typeof(GameApplicationBootstrap).GetMethod(
                "CreateRemoteContentCatalogProvider",
                BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(create, Is.Not.Null);

            provider = create.Invoke(null, null) as IDisposable;

            Assert.That(provider, Is.TypeOf<CachedContentPackageCatalogProvider>());
        }
        finally
        {
            provider?.Dispose();
            Environment.SetEnvironmentVariable(EnvironmentKey, previous);
            ApplicationServices.Reset();
        }
    }
}
