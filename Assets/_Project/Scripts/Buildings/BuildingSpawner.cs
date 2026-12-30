using System.Collections.Generic;
using UnityEngine;

public class BuildingSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] public BuildingData[] availableBuildings;
    [SerializeField] private Transform buildingsParent;

    private readonly Dictionary<string, BuildingData> _byName = new();

    public BuildingData GetData(string buildingId) =>
        buildingId != null && _byName.TryGetValue(buildingId, out BuildingData data) ? data : null;

    private static int FindPlacedIndex(BuildingInteractable building) =>
        SaveManager.Current.buildings.FindIndex(b => b.originX == building.Origin.x && b.originY == building.Origin.y);

    private BuildingData DataOf(BuildingInteractable building)
    {
        int index = building != null ? FindPlacedIndex(building) : -1;
        return index < 0 ? null : GetData(SaveManager.Current.buildings[index].buildingName);
    }

    // Уровень N стоит как (N−1) постройки: 2-й — одна, 3-й — ещё две
    private static int InvestedMultiplier(int tier) => 1 + tier * (tier - 1) / 2;

    /// <summary>false — здание не улучшается или уже максимального уровня.</summary>
    public bool TryGetUpgradeCost(BuildingInteractable building, out int coins, out int wood, out int stone)
    {
        coins = wood = stone = 0;
        BuildingData data = DataOf(building);
        if (data == null || !building.Upgradable || building.Tier >= BuildingInteractable.MaxTier) return false;

        coins = data.coins * building.Tier;
        wood = data.wood * building.Tier;
        stone = data.stone * building.Tier;
        return true;
    }

    public void GetRefund(BuildingInteractable building, out int coins, out int wood, out int stone)
    {
        coins = wood = stone = 0;
        BuildingData data = DataOf(building);
        if (data == null) return;

        int invested = InvestedMultiplier(building.Tier);
        coins = data.coins * invested / 2;
        wood = data.wood * invested / 2;
        stone = data.stone * invested / 2;
    }

    public bool TryUpgrade(BuildingInteractable building, out string reason)
    {
        if (!TryGetUpgradeCost(building, out int coins, out int wood, out int stone))
        {
            reason = "Здание больше не улучшается.";
            return false;
        }

        SettlementProgression prog = SettlementProgression.Instance;
        if (prog != null && building.Tier >= prog.MaxBuildingTier)
        {
            reason = "Сначала улучшите Ратушу.";
            return false;
        }

        if (!ResourceService.TrySpend(new(ResourceType.Coins, coins), new(ResourceType.Wood, wood), new(ResourceType.Stone, stone)))
        {
            reason = "Не хватает ресурсов.";
            return false;
        }

        building.SetTier(building.Tier + 1);
        building.Capture(SaveManager.Current.buildings[FindPlacedIndex(building)]);
        SaveManager.Save(false);
        reason = "";
        return true;
    }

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
        SaveManager.Save(false);
    }

    /// <summary>Сносит здание и возвращает половину стоимости.</summary>
    public void Demolish(BuildingInteractable building)
    {
        if (building == null) return;

        List<PlacedBuildingData> placed = SaveManager.Current.buildings;
        int index = FindPlacedIndex(building);
        if (index < 0) return;

        GetRefund(building, out int coins, out int wood, out int stone);
        ResourceService.Add(ResourceType.Coins, coins);
        ResourceService.Add(ResourceType.Wood, wood);
        ResourceService.Add(ResourceType.Stone, stone);

        building.UnassignWorker();
        WorldMap.Instance.Free(building.Origin, building.Footprint, building.gameObject);
        placed.RemoveAt(index);
        Destroy(building.gameObject);
        SaveManager.Save(false);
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

            ClearResources(map, origin, footprint);
            map.Occupy(origin, footprint, building);
            BuildingInteractable interactable = building.GetComponentInChildren<BuildingInteractable>();
            if (interactable != null)
            {
                interactable.Init(origin, footprint);
                interactable.Restore(b);
            }
        }
    }

    // В старых сохранениях пустой куст исчезал, и на его месте могли построить здание
    private static void ClearResources(WorldMap map, Vector2Int origin, Vector2Int footprint)
    {
        for (int x = 0; x < footprint.x; x++)
        {
            for (int y = 0; y < footprint.y; y++)
            {
                Cell cell = map.GetCell(origin + new Vector2Int(x, y));
                if (cell != null && cell.Occupant != null && cell.Occupant.TryGetComponent(out ResourceNode node))
                    node.Uproot();
            }
        }
    }

    private static Vector3 GetCenter(WorldMap map, Vector2Int origin, Vector2Int footprint)
    {
        Vector3 a = map.CellToWorld(origin);
        Vector3 b = map.CellToWorld(origin + footprint - Vector2Int.one);
        return (a + b) * 0.5f;
    }
}