using System.Collections.Generic;
using UnityEngine;

public class BuildingSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] public BuildingData[] availableBuildings;
    [SerializeField] private Transform buildingsParent;

    private readonly Dictionary<string, BuildingData> _byName = new();

    private void Awake()
    {
        foreach (var b in availableBuildings)
        {
            if (b == null || string.IsNullOrEmpty(b.buildingNameID)) continue;
            if (_byName.ContainsKey(b.buildingNameID))
            {
                Debug.LogError($"[BuildingManager] Дублирующийся buildingName '{b.buildingNameID}'");
                continue;
            }
            _byName[b.buildingNameID] = b;
        }
    }

    public void RegisterPlaced(BuildingData data, Vector2Int origin, Vector2Int footprint, bool flipped)
    {
        if (data == null || string.IsNullOrEmpty(data.buildingNameID)) return;

        SaveManager.Current.buildings.Add(new PlacedBuildingData
        {
            buildingName = data.buildingNameID,
            originX = origin.x,
            originY = origin.y,
            footprintX = footprint.x,
            footprintY = footprint.y,
            flipped = flipped
        });
        SaveManager.Save();
    }

    /// <summary>Сносит здание и возвращает половину стоимости.</summary>
    public void Demolish(BuildingInteractable building)
    {
        if (building == null) return;

        List<PlacedBuildingData> placed = SaveManager.Current.buildings;
        int index = placed.FindIndex(b => b.originX == building.Origin.x && b.originY == building.Origin.y);
        if (index < 0) return;

        if (_byName.TryGetValue(placed[index].buildingName, out BuildingData data))
        {
            ResourceService.Add(ResourceType.Coins, data.coins / 2);
            ResourceService.Add(ResourceType.Wood, data.wood / 2);
            ResourceService.Add(ResourceType.Stone, data.stone / 2);
        }

        building.UnassignWorker();
        WorldMap.Instance.Free(building.Origin, building.Footprint, building.gameObject);
        placed.RemoveAt(index);
        Destroy(building.gameObject);
        SaveManager.Save();
    }

    public void RebuildAll(WorldMap map)
    {
        if (map == null)
        {
            Debug.LogError("[BuildingManager] RebuildAll: WorldMap == null");
            return;
        }

        foreach (var b in SaveManager.Current.buildings)
        {
            if (!_byName.TryGetValue(b.buildingName, out var data))
            {
                Debug.LogWarning($"[BuildingManager] Пропущен неизвестный buildingName '{b.buildingName}'");
                continue;
            }

            Vector2Int origin = new(b.originX, b.originY);
            Vector2Int footprint = new(Mathf.Max(1, b.footprintX), Mathf.Max(1, b.footprintY));

            Vector3 center = GetCenter(map, origin, footprint);
            GameObject building = Instantiate(data.buildingPrefab, center, Quaternion.identity, buildingsParent);
            building.name = data.buildingNameID;

            Vector3 scale = data.buildingPrefab.transform.localScale;
            scale.x = Mathf.Abs(scale.x) * (b.flipped ? -1f : 1f);
            building.transform.localScale = scale;

            map.Occupy(origin, footprint, building);
            building.GetComponentInChildren<BuildingInteractable>()?.Init(origin, footprint);
        }
    }

    private static Vector3 GetCenter(WorldMap map, Vector2Int origin, Vector2Int footprint)
    {
        Vector3 a = map.CellToWorld(origin);
        Vector3 b = map.CellToWorld(origin + footprint - Vector2Int.one);
        return (a + b) * 0.5f;
    }
}