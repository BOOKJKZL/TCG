using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Gacha.Application;
using NUnit.Framework;
using UnityEngine;

public sealed class CloudSaveSessionTests
{
    private const BindingFlags HiddenStatic = BindingFlags.Static | BindingFlags.NonPublic;
    private readonly Stack<Action> cleanup = new Stack<Action>();
    private readonly List<int> uploads = new List<int>();
    private (string Profile, string PlayerId) identity;
    private Func<Task<CloudInventoryLoadResult>> read;
    private Func<Task> write;
    private GameObject host;
    private Inventory inventory;
    private GameBootloader boot;
    private static CloudInventoryConflictCoordinator Conflicts => GameCloudConflictSession.Current;

    [SetUp]
    public void SetUp()
    {
        uploads.Clear();
        identity = ("default", "player-a");
        read = () => Task.FromResult(CloudInventoryLoadResult.Empty());
        write = () => Task.CompletedTask;
        Override(typeof(CloudSaveServiceWrapper), "IdentityOverride",
            (Func<(string, string)>)(() => identity));
        Override(typeof(CloudSaveServiceWrapper), "ReadOverride",
            (Func<Task<CloudInventoryLoadResult>>)(() => read()));
        Override(typeof(CloudSaveServiceWrapper), "WriteOverride",
            (Func<Dictionary<string, object>, Task>)RecordUpload);
        EndSession();
        Conflicts.Reset();

        string root = Path.Combine(Path.GetTempPath(), "gacha-cloud-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        cleanup.Push(() => Directory.Delete(root, true));
        Override(typeof(LocalSaveService), "DefaultPathOverride", Path.Combine(root, "save.json"));
        Override(typeof(LocalSaveService), "automaticSaveEnabled", true);
        Override(typeof(GameIdentityService), "isBusy", false);
        host = new GameObject(nameof(CloudSaveSessionTests));
        host.SetActive(false);
        cleanup.Push(() => UnityEngine.Object.DestroyImmediate(host));
        inventory = host.AddComponent<Inventory>();
        OverrideProperty(typeof(Inventory), nameof(Inventory.Instance), inventory);
        OverrideProperty(typeof(GameBootloader), nameof(GameBootloader.IsReady), false);
        var preferences = new Preferences();
        OverrideProperty(typeof(ApplicationServices), nameof(ApplicationServices.Catalog),
            new CatalogSession(new UnusedCatalog()));
        OverrideProperty(typeof(ApplicationServices), nameof(ApplicationServices.Languages),
            new LanguageSelectionService(preferences, new[] { "en", "zh" }));
        OverrideProperty(typeof(ApplicationServices), nameof(ApplicationServices.ExperienceSettings),
            new ExperienceSettingsService(preferences));
    }

    [TearDown]
    public void TearDown()
    {
        if (boot != null)
            typeof(GameBootloader).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.Invoke(boot, null);
        Conflicts.Reset();
        EndSession();
        while (cleanup.Count != 0) cleanup.Pop()();
    }

    [Test]
    public async Task FailedRead_ManualSaveAndIdentityLinkCannotOverwriteCloud()
    {
        inventory.ReplaceData(new InventoryData { Gold = 77 });
        read = () => Task.FromResult(CloudInventoryLoadResult.Failed());
        Assert.That((await CloudSaveServiceWrapper.LoadInventoryAsync()).Succeeded, Is.False);
        Assert.That(CloudSaveServiceWrapper.IsReady, Is.True);
        bool manual = await CloudSaveServiceWrapper.SaveInventoryAsync(inventory.Data);
        bool linked = await new UnityGameIdentityPlayerTarget().SaveCloudAsync(inventory.Data);
        TestContext.WriteLine($"failed read: manual={manual} identity={linked} uploads={uploads.Count}");
        Assert.That(uploads, Is.Empty);
        Assert.That(manual || linked, Is.False);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task Retry_OnlyLatestSuccessfulReadAllowsSaving(bool found)
    {
        var data = new InventoryData { Gold = 17 };
        Assert.That(await CloudSaveServiceWrapper.SaveInventoryAsync(data), Is.False);
        Assert.That((await CloudSaveServiceWrapper.LoadInventoryAsync()).Succeeded, Is.True);
        var pending = new TaskCompletionSource<CloudInventoryLoadResult>();
        read = () => pending.Task;
        Task<CloudInventoryLoadResult> inFlight = CloudSaveServiceWrapper.LoadInventoryAsync();
        Assert.That(await CloudSaveServiceWrapper.SaveInventoryAsync(data), Is.False);
        pending.SetResult(CloudInventoryLoadResult.Failed());
        Assert.That((await inFlight).Succeeded, Is.False);
        Assert.That(await CloudSaveServiceWrapper.SaveInventoryAsync(data), Is.False);
        read = () => Task.FromResult(found
            ? CloudInventoryLoadResult.Success(data) : CloudInventoryLoadResult.Empty());
        Assert.That((await CloudSaveServiceWrapper.LoadInventoryAsync()).Found, Is.EqualTo(found));
        Assert.That(await CloudSaveServiceWrapper.SaveInventoryAsync(data), Is.True);
        Assert.That(uploads, Is.EqualTo(new[] { 17 }));
    }

    [TestCase("default", "player-b")]
    [TestCase("linked", "player-a")]
    [TestCase("default", "")]
    [TestCase(null, null)]
    public async Task ChangedIdentity_RequiresAnotherReadEvenWhenReturning(string profile, string playerId)
    {
        var original = identity;
        await CloudSaveServiceWrapper.LoadInventoryAsync();
        identity = (profile, playerId);
        Assert.That(await CloudSaveServiceWrapper.SaveInventoryAsync(inventory.Data), Is.False);
        identity = original;
        Assert.That(await CloudSaveServiceWrapper.SaveInventoryAsync(inventory.Data), Is.False);
        Assert.That(uploads, Is.Empty);
        await CloudSaveServiceWrapper.LoadInventoryAsync();
        Assert.That(await CloudSaveServiceWrapper.SaveInventoryAsync(inventory.Data), Is.True);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task ReorderedReads_LateResultCannotGrantOrRevokeNewSession(bool newerSucceeded)
    {
        var pending = new TaskCompletionSource<CloudInventoryLoadResult>();
        read = () => pending.Task;
        var older = CloudSaveServiceWrapper.LoadInventoryAsync();
        read = () => Task.FromResult(newerSucceeded
            ? CloudInventoryLoadResult.Empty() : CloudInventoryLoadResult.Failed());
        var current = await CloudSaveServiceWrapper.LoadInventoryAsync();
        Assert.That(current.Succeeded, Is.EqualTo(newerSucceeded));
        pending.SetResult(CloudInventoryLoadResult.Success(new InventoryData { Gold = 900 }));
        Assert.That((await older).Succeeded, Is.False);
        Assert.That(await CloudSaveServiceWrapper.SaveInventoryAsync(inventory.Data), Is.EqualTo(newerSucceeded));
        Assert.That(uploads.Count, Is.EqualTo(newerSucceeded ? 1 : 0));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task LateBootRead_CannotApplyAfterAccountChangeOrSamePlayerRelogin(bool samePlayer)
    {
        var pending = new TaskCompletionSource<CloudInventoryLoadResult>();
        read = () => pending.Task;
        StartBoot();
        if (samePlayer) EndSession();
        else identity = ("linked", "player-b");
        pending.SetResult(CloudInventoryLoadResult.Success(new InventoryData { Gold = 888 }));
        await WaitReady();
        Assert.That(inventory.Data.Gold, Is.Zero);
        Assert.That(uploads, Is.Empty);
        Assert.That(await CloudSaveServiceWrapper.SaveInventoryAsync(inventory.Data), Is.False);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task BootAndManualRecovery_UseCurrentLocalDataAndShareTheReadGuard(bool success)
    {
        var pending = new TaskCompletionSource<CloudInventoryLoadResult>();
        read = () => pending.Task;
        StartBoot();
        inventory.ReplaceData(new InventoryData { Gold = 77 });
        pending.SetResult(success ? CloudInventoryLoadResult.Empty() : CloudInventoryLoadResult.Failed());
        await WaitReady();
        Assert.That(inventory.Data.Gold, Is.EqualTo(77));
        Conflicts.Reset();
        BootCall("OnApplicationPause", true);
        BootCall("OnApplicationQuit");
        Assert.That(LocalSaveService.LoadDetailed().Data.Gold, Is.EqualTo(77));
        Assert.That(uploads, Is.EqualTo(success ? new[] { 77, 77, 77 } : Array.Empty<int>()));

        inventory.ReplaceData(new InventoryData { Gold = 88 });
        Assert.That(await CloudSaveServiceWrapper.SaveInventoryAsync(Inventory.Instance.Data), Is.EqualTo(success));
        identity = ("linked", "player-b");
        BootCall("OnApplicationPause", true);
        Assert.That(uploads.Count, Is.EqualTo(success ? 4 : 0));
        read = () => Task.FromResult(CloudInventoryLoadResult.Empty());
        await CloudSaveServiceWrapper.LoadInventoryAsync();
        BootCall("OnApplicationPause", true);
        Assert.That(uploads.Count, Is.EqualTo(success ? 5 : 1));
        Assert.That(uploads[uploads.Count - 1], Is.EqualTo(88));
    }

    [Test]
    public async Task IdentityLink_BlocksOrdinarySaveDuringSwitchButAllowsVerifiedSync()
    {
        await CloudSaveServiceWrapper.LoadInventoryAsync();
        Override(typeof(GameIdentityService), "isBusy", true);
        var target = new UnityGameIdentityPlayerTarget();
        Assert.That(await CloudSaveServiceWrapper.SaveInventoryAsync(inventory.Data), Is.False);
        Assert.That(await target.SaveCloudAsync(new InventoryData { Gold = 4 }), Is.True);
        identity = ("linked", "player-b");
        Assert.That(await target.SaveCloudAsync(inventory.Data), Is.False);
        await target.LoadCloudAsync();
        Assert.That(await target.SaveCloudAsync(new InventoryData { Gold = 6 }), Is.True);
        Assert.That(uploads, Is.EqualTo(new[] { 4, 6 }));
    }

    [TestCase(InventoryConflictChoice.KeepLocal)]
    [TestCase(InventoryConflictChoice.UseCloud)]
    [TestCase(InventoryConflictChoice.SafeMerge)]
    public async Task PendingConflict_OnlyExplicitChoiceCanWriteThenOrdinarySavesResume(InventoryConflictChoice choice)
    {
        var local = new InventoryData { Gold = 4 };
        var cloud = new InventoryData { Gold = 12 };
        inventory.ReplaceData(local);
        read = () => Task.FromResult(CloudInventoryLoadResult.Success(cloud));
        var result = await CloudSaveServiceWrapper.LoadInventoryAsync();
        Assert.That(Conflicts.Prepare(local, result.Data, result.Found).RequiresChoice, Is.True);
        Assert.That(await CloudSaveServiceWrapper.SaveInventoryAsync(local), Is.False);
        Assert.That(await new UnityGameIdentityPlayerTarget().SaveCloudAsync(local), Is.False);
        var target = new ConflictTarget(inventory);
        var resolved = await Conflicts.ResolveAsync(choice, target);
        Assert.That(resolved.Succeeded, Is.True, resolved.Error);
        Assert.That(uploads, Is.EqualTo(new[] { inventory.Data.Gold }));
        Assert.That(await CloudSaveServiceWrapper.SaveInventoryAsync(inventory.Data), Is.True);
        Assert.That(uploads.Count, Is.EqualTo(2));
    }

    [Test]
    public async Task LateConflictWrite_CannotAcknowledgeNewPlayerOrClearPending()
    {
        var local = new InventoryData { Gold = 4 };
        inventory.ReplaceData(local);
        var cloud = new InventoryData { Gold = 12 };
        read = () => Task.FromResult(CloudInventoryLoadResult.Success(cloud));
        await CloudSaveServiceWrapper.LoadInventoryAsync();
        Conflicts.Prepare(local, cloud, true);
        var delayed = new TaskCompletionSource<bool>();
        write = () => delayed.Task;
        var choice = Conflicts.ResolveAsync(InventoryConflictChoice.UseCloud, new ConflictTarget(inventory));
        Assert.That(Conflicts.IsResolving, Is.True);
        Assert.That(await CloudSaveServiceWrapper.SaveInventoryAsync(local), Is.False);
        identity = ("linked", "player-b");
        delayed.SetResult(true);
        Assert.That((await choice).Succeeded, Is.False);
        Assert.That(Conflicts.HasPending, Is.True);
        Assert.That(inventory.Data.Gold, Is.EqualTo(4));
        Assert.That(uploads, Is.EqualTo(new[] { 12 }));
    }

    [Test]
    public async Task PresentSnapshot_RejectsBlankPayloadAndAllowsValidRetry()
    {
        var decode = typeof(CloudSaveServiceWrapper).GetMethod("ReadSnapshot", HiddenStatic);
        string json = "";
        read = () => Task.FromResult((CloudInventoryLoadResult)decode.Invoke(null, new object[] { json }));
        Assert.That((await CloudSaveServiceWrapper.LoadInventoryAsync()).Succeeded, Is.False);
        Assert.That(await CloudSaveServiceWrapper.SaveInventoryAsync(inventory.Data), Is.False);
        json = JsonUtility.ToJson(new InventoryData { Gold = 45 }.ToSnapshot());
        var loaded = await CloudSaveServiceWrapper.LoadInventoryAsync();
        Assert.That(loaded.Data.Gold, Is.EqualTo(45));
        Assert.That(await CloudSaveServiceWrapper.SaveInventoryAsync(loaded.Data), Is.True);
        Assert.That(uploads, Is.EqualTo(new[] { 45 }));
    }

    [Test]
    public async Task ExpiredOrThrowingRead_RequiresFreshReadForAllRoutes()
    {
        await CloudSaveServiceWrapper.LoadInventoryAsync();
        Assert.That(await CloudSaveServiceWrapper.SaveInventoryForConflictResolutionAsync(inventory.Data), Is.False);
        EndSession();
        Assert.That(await CloudSaveServiceWrapper.SaveInventoryAsync(inventory.Data), Is.False);
        await CloudSaveServiceWrapper.LoadInventoryAsync();
        read = () => Task.FromException<CloudInventoryLoadResult>(new IOException("Synthetic failed read"));
        Assert.That((await CloudSaveServiceWrapper.LoadInventoryAsync()).Succeeded, Is.False);
        Assert.That(await CloudSaveServiceWrapper.SaveInventoryAsync(inventory.Data), Is.False);
        Assert.That(await new UnityGameIdentityPlayerTarget().SaveCloudAsync(inventory.Data), Is.False);
        Assert.That(uploads, Is.Empty);
    }

    private Task RecordUpload(Dictionary<string, object> data)
    {
        uploads.Add(JsonUtility.FromJson<InventorySnapshot>((string)data["inventory_v4"]).Gold);
        return write();
    }

    private void StartBoot()
    {
        boot = host.AddComponent<GameBootloader>();
        BootCall("Awake");
        Assert.That(GameBootloader.IsReady, Is.False);
    }

    private void BootCall(string name, params object[] args) =>
        typeof(GameBootloader).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(boot, args);

    private static async Task WaitReady()
    {
        for (int i = 0; i < 50 && !GameBootloader.IsReady; i++) await Task.Yield();
        Assert.That(GameBootloader.IsReady, Is.True);
    }

    private static void EndSession() =>
        typeof(CloudSaveServiceWrapper).GetMethod("InvalidateSession", HiddenStatic).Invoke(null, null);

    private void Override(Type type, string name, object value)
    {
        var field = type.GetField(name, HiddenStatic);
        object previous = field.GetValue(null);
        cleanup.Push(() => field.SetValue(null, previous));
        field.SetValue(null, value);
    }

    private void OverrideProperty(Type type, string name, object value)
    {
        var property = type.GetProperty(name);
        object previous = property.GetValue(null);
        cleanup.Push(() => property.SetValue(null, previous));
        property.SetValue(null, value);
    }

    private sealed class ConflictTarget : IInventoryConflictTarget
    {
        private readonly Inventory target;
        public ConflictTarget(Inventory target) => this.target = target;
        public InventoryData CaptureLocal() => target.Data;
        public void ApplyLocal(InventoryData data) => target.ReplaceData(data);
        public Task<bool> SaveCloudAsync(InventoryData data) =>
            CloudSaveServiceWrapper.SaveInventoryForConflictResolutionAsync(data);
    }

    private sealed class UnusedCatalog : ICatalogProvider
    {
        public CatalogLoadResult Load() => throw new InvalidOperationException("Unexpected catalog load.");
    }

    private sealed class Preferences : ILanguagePreferenceStore, IExperienceSettingsStore
    {
        LanguagePreferences ILanguagePreferenceStore.Load() => new LanguagePreferences("en", "en");
        ExperienceSettings IExperienceSettingsStore.Load() => new ExperienceSettings();
        public void Save(LanguagePreferences value) { }
        public void Save(ExperienceSettings value) { }
    }
}
