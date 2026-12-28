using UnityEngine;

/// <summary>
/// Бонус здания за соседство: лесопилка любит деревья, каменоломня — камни,
/// ферма — другие фермы, пекарня — ферму рядом. Поэтому важно, ГДЕ строить.
/// </summary>
public static class PlacementBonus
{
    public const int Radius = 6;    // клеток от края здания

    public struct Result
    {
        public bool applies;    // есть ли у этого здания бонус вообще
        public float value;     // 0.4 = +40% к скорости
        public string reason;

        public float Multiplier => 1f + value;
        public string Text => applies ? $"Бонус места: +{Mathf.RoundToInt(value * 100f)}% ({reason})" : "";
    }

    public static Result Calculate(BuildingInteractable building, Vector2Int origin, Vector2Int footprint, GameObject self)
    {
        switch (building)
        {
            case ResourceProducerBuilding p when p.Produces == ResourceType.Wood:
                return Make(CountNodes(origin, footprint, WorkSkill.Woodcutting), 0.1f, 1f, "деревья рядом");
            case ResourceProducerBuilding p when p.Produces == ResourceType.Stone:
                return Make(CountNodes(origin, footprint, WorkSkill.Mining), 0.05f, 1f, "камни рядом");
            case FarmBuilding _:
                return Make(CountBuildings<FarmBuilding>(origin, footprint, self), 0.25f, 0.5f, "фермы рядом");
            case CraftingBuilding c when c.Consumes == ResourceType.Wheat:
                return Make(CountBuildings<FarmBuilding>(origin, footprint, self), 0.5f, 0.5f, "ферма рядом");
            default:
                return default;
        }
    }

    private static Result Make(int count, float perItem, float max, string what)
    {
        return new Result { applies = true, value = Mathf.Min(max, count * perItem), reason = $"{what}: {count}" };
    }

    private static int CountNodes(Vector2Int origin, Vector2Int footprint, WorkSkill skill)
    {
        WorldMap map = WorldMap.Instance;
        if (map == null) return 0;

        int count = 0;
        for (int x = origin.x - Radius; x < origin.x + footprint.x + Radius; x++)
        {
            for (int y = origin.y - Radius; y < origin.y + footprint.y + Radius; y++)
            {
                Cell cell = map.GetCell(new Vector2Int(x, y));
                if (cell == null || cell.Occupant == null) continue;

                ResourceNode node = cell.Occupant.GetComponent<ResourceNode>();
                if (node != null && node.Data != null && node.Data.skill == skill) count++;
            }
        }
        return count;
    }

    private static int CountBuildings<T>(Vector2Int origin, Vector2Int footprint, GameObject self)
    {
        WorldMap map = WorldMap.Instance;
        if (map == null) return 0;

        // Одно здание занимает много клеток, поэтому запоминаем, кого уже посчитали
        var found = new System.Collections.Generic.HashSet<GameObject>();
        for (int x = origin.x - Radius; x < origin.x + footprint.x + Radius; x++)
        {
            for (int y = origin.y - Radius; y < origin.y + footprint.y + Radius; y++)
            {
                Cell cell = map.GetCell(new Vector2Int(x, y));
                if (cell == null || cell.Occupant == null || cell.Occupant == self) continue;

                if (cell.Occupant.GetComponent<T>() != null) found.Add(cell.Occupant);
            }
        }
        return found.Count;
    }
}
