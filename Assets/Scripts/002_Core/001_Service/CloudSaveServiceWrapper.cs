using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
using Unity.Services.Core;
using UnityEngine;

/// <summary>
/// Unity Gaming Services adapter. The rest of the game only exchanges an
/// InventoryData object and does not depend on Cloud Save response types.
/// </summary>
public static class CloudSaveServiceWrapper
{
    private const string SnapshotKey = "inventory_v4";
    private const string PreviousSnapshotKey = "inventory_v3";
    private const string OlderSnapshotKey = "inventory_v2";
    private const string LegacyInventoryKey = "inventory";
    private const string LegacyGoldKey = "gold";

    // Only the latest read in the current login may authorize an upload.
    // An account can sign out and back in with the very same profile and player id.
    private sealed class CloudRead
    {
        public readonly (string Profile, string PlayerId) Identity;
        public bool Succeeded;

        public CloudRead((string, string) identity) => Identity = identity;
    }

    private static CloudRead currentRead;
    private static IAuthenticationService observedAuthentication;

#if UNITY_EDITOR
    internal static Func<(string Profile, string PlayerId)> IdentityOverride;
    internal static Func<Task<CloudInventoryLoadResult>> ReadOverride;
    internal static Func<Dictionary<string, object>, Task> WriteOverride;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void InvalidateSession()
    {
        currentRead = null;
        if (observedAuthentication == null) return;
        observedAuthentication.SignedOut -= InvalidateSession;
        observedAuthentication.Expired -= InvalidateSession;
        observedAuthentication = null;
    }

    private static (string Profile, string PlayerId) CurrentIdentity()
    {
#if UNITY_EDITOR
        if (IdentityOverride != null) return IdentityOverride();
#endif
        if (UnityServices.State != ServicesInitializationState.Initialized)
            return default;
        var authentication = AuthenticationService.Instance;
        if (!authentication.IsSignedIn || authentication.IsExpired)
            return default;
        return (authentication.Profile, authentication.PlayerId);
    }

    private static bool TryGetIdentity(out (string Profile, string PlayerId) identity)
    {
        identity = CurrentIdentity();
        if (currentRead != null && currentRead.Identity != identity)
            InvalidateSession();
        return !string.IsNullOrWhiteSpace(identity.Profile) && !string.IsNullOrWhiteSpace(identity.PlayerId);
    }

    public static bool IsReady => TryGetIdentity(out _);

    public static async Task<bool> InitializeAsync()
    {
#if UNITY_EDITOR
        if (IdentityOverride != null) return IsReady;
#endif
        try
        {
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync();

            if (!AuthenticationService.Instance.IsSignedIn)
            {
                string savedProfile = new PlayerPrefsGameIdentityProfileStore().ActiveProfile;
                if (!string.IsNullOrWhiteSpace(savedProfile) &&
                    !string.Equals(AuthenticationService.Instance.Profile, savedProfile, StringComparison.Ordinal))
                {
                    AuthenticationService.Instance.SwitchProfile(savedProfile);
                }
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }

            return IsReady;
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Unity Services is unavailable; continuing offline. {exception.Message}");
            return false;
        }
    }

    public static Task<bool> SaveInventoryAsync(InventoryData inventory) =>
        GameIdentityService.IsBusy ? Task.FromResult(false) : SaveInventoryForIdentityAsync(inventory);

    internal static Task<bool> SaveInventoryForIdentityAsync(InventoryData inventory) =>
        SaveInventoryInternalAsync(inventory, resolvingConflict: false);

    public static Task<bool> SaveInventoryForConflictResolutionAsync(InventoryData inventory) =>
        SaveInventoryInternalAsync(inventory, resolvingConflict: true);

    private static async Task<bool> SaveInventoryInternalAsync(InventoryData inventory, bool resolvingConflict)
    {
        var conflicts = GameCloudConflictSession.Current;
        if (inventory == null || !IsReady || currentRead == null || !currentRead.Succeeded ||
            conflicts.HasPending != resolvingConflict || conflicts.IsResolving != resolvingConflict)
            return false;

        var read = currentRead;
        try
        {
            string json = JsonUtility.ToJson(inventory.ToSnapshot());
            var data = new Dictionary<string, object> { { SnapshotKey, json } };
#if UNITY_EDITOR
            if (IdentityOverride != null)
                await WriteOverride(data);
            else
#endif
                await CloudSaveService.Instance.Data.Player.SaveAsync(data);
            return IsReady && currentRead == read;
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Cloud save failed; the local save is still available. {exception.Message}");
            return false;
        }
    }

    public static async Task<CloudInventoryLoadResult> LoadInventoryAsync()
    {
        InvalidateSession();
        if (!TryGetIdentity(out var identity))
            return CloudInventoryLoadResult.Failed();

        var read = currentRead = new CloudRead(identity);
#if UNITY_EDITOR
        if (IdentityOverride == null)
#endif
        {
            observedAuthentication = AuthenticationService.Instance;
            observedAuthentication.SignedOut += InvalidateSession;
            observedAuthentication.Expired += InvalidateSession;
        }
        try
        {
            CloudInventoryLoadResult result;
#if UNITY_EDITOR
            if (IdentityOverride != null)
                result = await ReadOverride();
            else
#endif
                result = await ReadInventoryAsync();
            if (!IsReady || currentRead != read || result == null || !result.Succeeded ||
                (result.Found && result.Data == null))
                return CloudInventoryLoadResult.Failed();
            read.Succeeded = true;
            return result;
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Cloud load failed; continuing with the local save. {exception.Message}");
            return CloudInventoryLoadResult.Failed();
        }
    }

    private static async Task<CloudInventoryLoadResult> ReadInventoryAsync()
    {
        var keys = new HashSet<string>
        {
            SnapshotKey,
            PreviousSnapshotKey,
            OlderSnapshotKey,
            LegacyInventoryKey,
            LegacyGoldKey
        };
        var results = await CloudSaveService.Instance.Data.Player.LoadAsync(keys);

        if (results.TryGetValue(SnapshotKey, out var snapshotItem) ||
            results.TryGetValue(PreviousSnapshotKey, out snapshotItem) ||
            results.TryGetValue(OlderSnapshotKey, out snapshotItem))
            return ReadSnapshot(snapshotItem.Value.GetAs<string>());

        // One-time migration from the old two-key cloud format.
        bool hasLegacyData = results.ContainsKey(LegacyInventoryKey) || results.ContainsKey(LegacyGoldKey);
        if (!hasLegacyData)
            return CloudInventoryLoadResult.Empty();

        var legacy = new InventoryData();
        if (results.TryGetValue(LegacyInventoryKey, out var inventoryItem))
        {
            legacy.Cards = inventoryItem.Value.GetAs<Dictionary<string, int>>() ??
                throw new InvalidOperationException("The legacy cloud inventory is missing its card counts.");
        }
        if (results.TryGetValue(LegacyGoldKey, out var goldItem))
            legacy.Gold = goldItem.Value.GetAs<int>();
        return CloudInventoryLoadResult.Success(InventoryData.FromSnapshot(legacy.ToSnapshot()));
    }

    private static CloudInventoryLoadResult ReadSnapshot(string json)
    {
        // A present but unreadable key is not an empty cloud.
        if (string.IsNullOrWhiteSpace(json)) return CloudInventoryLoadResult.Failed();
        var snapshot = JsonUtility.FromJson<InventorySnapshot>(json);
        return snapshot == null
            ? CloudInventoryLoadResult.Failed()
            : CloudInventoryLoadResult.Success(InventoryData.FromSnapshot(snapshot));
    }
}

public sealed class CloudInventoryLoadResult
{
    public bool Succeeded { get; private set; }
    public bool Found { get; private set; }
    public InventoryData Data { get; private set; }

    private CloudInventoryLoadResult() { }

    public static CloudInventoryLoadResult Success(InventoryData data)
    {
        return new CloudInventoryLoadResult { Succeeded = true, Found = true, Data = data };
    }

    public static CloudInventoryLoadResult Empty()
    {
        return new CloudInventoryLoadResult { Succeeded = true, Found = false };
    }

    public static CloudInventoryLoadResult Failed()
    {
        return new CloudInventoryLoadResult { Succeeded = false, Found = false };
    }
}
