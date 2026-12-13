using System;
using System.Threading.Tasks;
using UnityEngine;

public class GameBootloader : MonoBehaviour
{
    [SerializeField] private Inventory inventoryPrefab;

    public static bool IsReady { get; private set; }
    public static event Action Ready;

    private async void Awake()
    {
        IsReady = false;
        bool synced = false;
        EnsureCoreObjectsExist();

        // Local data is available immediately and is always the offline fallback.
        Inventory.Instance.ReplaceData(LocalSaveService.LoadDetailed().Data);

        if (await CloudSaveServiceWrapper.InitializeAsync())
        {
            CloudInventoryLoadResult cloudLoad = await CloudSaveServiceWrapper.LoadInventoryAsync();
            if (cloudLoad.Succeeded)
            {
                // A failed local commit may have replaced the inventory while the cloud was loading.
                InventoryConflictPreparation preparation =
                    GameCloudConflictSession.Current.Prepare(Inventory.Instance.Data, cloudLoad.Data, cloudLoad.Found);
                Inventory.Instance.ReplaceData(preparation.Selected);
                if (preparation.RequiresChoice)
                {
                    // Keep the verified local save available for play, but do not
                    // overwrite either side until the player reviews the conflict.
                    LocalSaveService.Save(Inventory.Instance.Data);
                }
                else
                {
                    // Persist migrations and automatic no-conflict decisions.
                    synced = await SaveAsync();
                }
            }
        }

        IsReady = true;
        Ready?.Invoke();
        Debug.Log(synced
            ? "Game data initialized with cloud synchronization."
            : "Game data initialized in offline mode.");
    }

    private void EnsureCoreObjectsExist()
    {
        if (Inventory.Instance == null)
            Instantiate(inventoryPrefab);
    }

    private void OnApplicationPause(bool pause)
    {
        if (pause)
            _ = SaveAsync();
    }

    private void OnApplicationQuit()
    {
        // Unity does not guarantee enough time for a network request while
        // quitting, so local save is synchronous and cloud save is best effort.
        _ = SaveAsync();
    }

    private static Task<bool> SaveAsync()
    {
        if (Inventory.Instance == null)
            return Task.FromResult(false);

        Inventory.Instance.Data.Touch();
        LocalSaveService.Save(Inventory.Instance.Data);
        return CloudSaveServiceWrapper.SaveInventoryAsync(Inventory.Instance.Data);
    }
}
