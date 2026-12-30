using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class SaveManager
{
    private const string SaveFolder = "Saves";
    private const string IndexFile  = "worlds_index.json";
    public const int FormatVersion = 3;

    public static SaveData Current { get; private set; } = new SaveData();
    public static string CurrentWorldId { get; private set; } = null;

    public static event Action OnLoaded;
    public static event Action OnBeforeSave;

    private static string SavesDir => Path.Combine(Application.persistentDataPath, SaveFolder);
    private static string IndexPath => Path.Combine(SavesDir, IndexFile);
    private static string WorldPath(string id) => Path.Combine(SavesDir, $"world_{id}.json");

    public static List<WorldMeta> GetWorlds()
    {
        if (!Directory.Exists(SavesDir)) return new List<WorldMeta>();

        if (TryReadJson(IndexPath, out WorldMetaList wrapper) && wrapper.worlds != null)
            return wrapper.worlds;

        // Список миров пропал или испорчен — собираем его заново из файлов миров
        return RebuildIndex();
    }

    private static List<WorldMeta> RebuildIndex()
    {
        var worlds = new List<WorldMeta>();
        foreach (string path in Directory.GetFiles(SavesDir, "world_*.json"))
        {
            if (!TryReadWithBackup(path, out SaveData data)) continue;

            worlds.Add(new WorldMeta
            {
                id = Path.GetFileNameWithoutExtension(path).Substring("world_".Length),
                worldName = data.worldName,
                seed = data.seed,
                lastPlayed = File.GetLastWriteTimeUtc(path).ToString("o")
            });
        }
        return worlds;
    }

    private static void SaveIndex(List<WorldMeta> worlds)
    {
        Directory.CreateDirectory(SavesDir);
        var wrapper = new WorldMetaList { worlds = worlds };
        WriteAtomic(IndexPath, JsonUtility.ToJson(wrapper, true));
    }

    [Serializable] private class WorldMetaList { public List<WorldMeta> worlds = new(); }

    // false, если файла нет, он пустой или в нём не JSON
    private static bool TryReadJson<T>(string path, out T result) where T : class
    {
        result = null;
        if (!File.Exists(path)) return false;

        try
        {
            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json)) return false;
            result = JsonUtility.FromJson<T>(json);
            return result != null;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Save] Не удалось прочитать {path}: {e.Message}");
            return false;
        }
    }

    // Сначала основной файл, а если он испорчен — резервная копия .bak
    private static bool TryReadWithBackup<T>(string path, out T result) where T : class
    {
        if (TryReadJson(path, out result)) return true;
        if (!TryReadJson(path + ".bak", out result)) return false;

        Debug.LogWarning($"[Save] Использована резервная копия для {path}");
        return true;
    }

    public static string CreateNewWorld(string worldName, int seed)
    {
        Directory.CreateDirectory(SavesDir);

        // Список читаем до создания файла мира, чтобы новый мир не попал в него дважды
        var worlds = GetWorlds();
        string id = Guid.NewGuid().ToString("N").Substring(0, 8);
        var data = new SaveData
        {
            worldName = worldName,
            seed = seed,
            buildings = new(),
        };

        WriteAtomic(WorldPath(id), JsonUtility.ToJson(data, true));

        worlds.Add(new WorldMeta
        {
            id = id,
            worldName = worldName,
            seed = seed,
            lastPlayed = DateTime.UtcNow.ToString("o")
        });
        SaveIndex(worlds);

        CurrentWorldId = id;
        Current = data;
        return id;
    }

    public static bool LoadWorld(string id)
    {
        if (!TryReadWithBackup(WorldPath(id), out SaveData data))
        {
            Debug.LogError($"[Save] Мир {id} не читается");
            return false;
        }

        Migrate(data);
        Current = data;
        CurrentWorldId = id;

        try
        {
            var worlds = GetWorlds();
            var meta = worlds.Find(w => w.id == id);
            if (meta != null) { meta.lastPlayed = DateTime.UtcNow.ToString("o"); SaveIndex(worlds); }
        }
        catch (Exception e) { Debug.LogWarning($"[Save] Не обновился список миров: {e.Message}"); }

        OnLoaded?.Invoke();
        Debug.Log($"[Save] Мир загружен: {id}");
        return true;
    }

    // Приводит старое сохранение к текущему формату. Повторный вызов ничего не меняет.
    private static void Migrate(SaveData data)
    {
        data.resources ??= new();
        data.resourceNodes ??= new();
        data.buildings ??= new();
        data.settlers ??= new();
        data.colony ??= new();
        data.colony.marked ??= new();

        foreach (PlacedBuildingData building in data.buildings)
            if (building.tier < 1) building.tier = 1;

        foreach (SettlerState settler in data.settlers)
        {
            settler.skills ??= new();
            settler.orders ??= new();
        }

        data.version = FormatVersion;
    }

    public static void Save() => Save(true);

    /// <param name="announce">false — не писать «Мир сохранён» в журнал (частые фоновые сохранения).</param>
    public static void Save(bool announce)
    {
        if (string.IsNullOrEmpty(CurrentWorldId)) return;
        try
        {
            OnBeforeSave?.Invoke();
            Directory.CreateDirectory(SavesDir);
            WriteAtomic(WorldPath(CurrentWorldId), JsonUtility.ToJson(Current, true));
            if (announce) ScreenLog.Info("Мир сохранён.");
        }
        catch (Exception e) { ScreenLog.Error($"Ошибка сохранения мира: {e}"); }
    }

    // Пишем во временный файл и подменяем им старый: если игра упадёт посреди записи,
    // старое сохранение останется целым. Предыдущая версия сохраняется как .bak.
    private static void WriteAtomic(string path, string json)
    {
        string tmp = path + ".tmp";
        using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write))
        using (var writer = new StreamWriter(stream))
        {
            writer.Write(json);
            writer.Flush();
            stream.Flush(true);     // данные должны быть на диске до подмены файла
        }
        if (File.Exists(path)) File.Replace(tmp, path, path + ".bak");
        else File.Move(tmp, path);
    }

    public static void DeleteWorld(string id)
    {
        // Сначала список, потом файлы
        var worlds = GetWorlds();
        worlds.RemoveAll(w => w.id == id);

        string path = WorldPath(id);
        foreach (string file in new[] { path, path + ".bak", path + ".tmp" })
            if (File.Exists(file)) File.Delete(file);

        SaveIndex(worlds);
    }
}
