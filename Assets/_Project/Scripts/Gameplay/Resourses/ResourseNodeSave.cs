using System;
using UnityEngine;

[Serializable]
public class ResourceNodeState
{
    public int x;
    public int y;
    public int remaining;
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

    public static void ApplyAll(WorldMap map)
    {
        if (map == null) return;

        var states = SaveManager.Current.resourceNodes.ToArray();
        foreach (ResourceNodeState s in states)
        {
            Cell cell = map.GetCell(new Vector2Int(s.x, s.y));
            if (cell == null || cell.Occupant == null) continue;

            ResourceNode node = cell.Occupant.GetComponent<ResourceNode>();
            if (node != null) node.SetRemaining(s.remaining);
        }
    }
}