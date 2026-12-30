using System;
using UnityEngine;

[Serializable]
public class ResourceNodeState
{
    public int x;
    public int y;
    public int remaining;
    public float regrow;    // формат 3: сколько секунд кусту ещё отрастать
    public bool cleared;    // выкорчеван игроком
}

public static class ResourceNodeSave
{
    public static void Record(Vector2Int cell, int remaining)
    {
        var list = SaveManager.Current.resourceNodes;
        ResourceNodeState entry = list.Find(s => s.x == cell.x && s.y == cell.y);

        if (entry == null)
            list.Add(new ResourceNodeState { x = cell.x, y = cell.y, remaining = remaining });
        else
            entry.remaining = remaining;
    }

    public static void MarkCleared(Vector2Int cell)
    {
        Record(cell, 0);
        SaveManager.Current.resourceNodes.Find(s => s.x == cell.x && s.y == cell.y).cleared = true;
    }

    // Кусты меняют запас и без добычи (зима, отрастание), поэтому перед записью обновляем их
    public static void CaptureRegrowing()
    {
        WorldMap map = WorldMap.Instance;
        if (map == null) return;

        foreach (ResourceNodeState s in SaveManager.Current.resourceNodes)
        {
            Cell cell = map.GetCell(new Vector2Int(s.x, s.y));
            if (cell == null || cell.Occupant == null) continue;
            if (!cell.Occupant.TryGetComponent(out BerryBush bush)) continue;
            if (!cell.Occupant.TryGetComponent(out ResourceNode node)) continue;

            s.remaining = node.Remaining;
            s.regrow = bush.RegrowLeft;
        }
    }

    public static void ApplyAll(WorldMap map)
    {
        if (map == null) return;

        var states = SaveManager.Current.resourceNodes.ToArray();
        foreach (ResourceNodeState s in states)
        {
            Cell cell = map.GetCell(new Vector2Int(s.x, s.y));
            if (cell == null || cell.Occupant == null) continue;

            ResourceNode node = cell.Occupant.GetComponent<ResourceNode>();
            if (node == null) continue;

            if (s.cleared)
            {
                node.Uproot();
                continue;
            }

            node.SetRemaining(s.remaining);
            if (s.remaining <= 0 && node.TryGetComponent(out BerryBush bush)) bush.RestoreRegrow(s.regrow);
        }
    }
}