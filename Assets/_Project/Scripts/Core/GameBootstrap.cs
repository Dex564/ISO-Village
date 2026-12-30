using UnityEngine;

public class GameBootstrap : MonoBehaviour
{
    [SerializeField] private WorldMap worldMap;
    [SerializeField] private WorldGenerator worldGenerator;
    [SerializeField] private BuildingSpawner buildingManager;
    [SerializeField] private GameObject[] settlerPrefabs;

    [SerializeField] private float autoSaveSeconds = 120f;

    private bool worldReady;
    private float autoSaveTimer;

    private void Start()
    {
        gameObject.AddComponent<ControlsHelp>();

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

            gameObject.AddComponent<ColonyLife>().Init(settlerPrefabs);

            // Подписываемся только после успешной загрузки. Иначе при ошибке на полпути
            // сохранение перезаписало бы список поселенцев пустым.
            SaveManager.OnBeforeSave += SettlerSave.Capture;
            SaveManager.OnBeforeSave += SettlementSave.Capture;
            SaveManager.OnBeforeSave += BuildingSave.Capture;
            SaveManager.OnBeforeSave += ResourceNodeSave.CaptureRegrowing;
            worldReady = true;
        }
        finally
        {
            worldGenerator.OnWorldGenerated -= OnWorldReady;
        }
    }

    private void Update()
    {
        if (!worldReady) return;

        // unscaled — чтобы отсчёт не зависел от паузы
        autoSaveTimer += Time.unscaledDeltaTime;
        if (autoSaveTimer < autoSaveSeconds) return;

        autoSaveTimer = 0f;
        SaveManager.Save();
    }

    private void OnDestroy()
    {
        SaveManager.OnBeforeSave -= SettlerSave.Capture;
        SaveManager.OnBeforeSave -= SettlementSave.Capture;
        SaveManager.OnBeforeSave -= BuildingSave.Capture;
        SaveManager.OnBeforeSave -= ResourceNodeSave.CaptureRegrowing;
        worldGenerator.OnWorldGenerated -= OnWorldReady;
    }

    // Наполовину загруженный мир не сохраняем: это перезаписало бы целый файл
    private void OnApplicationPause(bool paused) { if (paused && worldReady) SaveManager.Save(); }
    private void OnApplicationQuit() { if (worldReady) SaveManager.Save(); }
}