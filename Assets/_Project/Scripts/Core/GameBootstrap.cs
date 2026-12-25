using UnityEngine;

public class GameBootstrap : MonoBehaviour
{
    [SerializeField] private WorldMap worldMap;
    [SerializeField] private WorldGenerator worldGenerator;
    [SerializeField] private BuildingSpawner buildingManager;
    [SerializeField] private GameObject[] settlerPrefabs;

    private void Start()
    {
        SaveManager.OnBeforeSave += SettlerSave.Capture;
        SaveManager.OnBeforeSave += SettlementSave.Capture;

        worldGenerator.OnWorldGenerated += OnWorldReady;

        var data = SaveManager.Current;

        Debug.Log($"Запуск мира '{data.worldName}', сид = {data.seed}");
        worldGenerator.Generate(data.seed);
    }

    private void OnWorldReady()
    {
        try
        {
            ResourceNodeSave.ApplyAll(worldMap);
            buildingManager.RebuildAll(worldMap);

            SettlementSave.Apply();

            SettlerSave.ApplyAll(worldMap, settlerPrefabs);
            SettlerSave.SpawnStarting(settlerPrefabs, Vector2Int.zero);
        }
        finally
        {
            worldGenerator.OnWorldGenerated -= OnWorldReady;
        }
    }

    private void OnDestroy()
    {
        SaveManager.OnBeforeSave -= SettlerSave.Capture;
        SaveManager.OnBeforeSave -= SettlementSave.Capture;
        worldGenerator.OnWorldGenerated -= OnWorldReady;
    }

    private void OnApplicationPause(bool paused) { if (paused) SaveManager.Save(); }
    private void OnApplicationQuit() { SaveManager.Save(); }
}