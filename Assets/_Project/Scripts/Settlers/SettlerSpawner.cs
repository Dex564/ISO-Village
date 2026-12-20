using UnityEngine;

public class SettlerSpawner : MonoBehaviour
{
    public static GameObject SettlerInstantiate(GameObject prefab, Vector2Int pos, Quaternion rotation)
    {
        if (prefab == null) return null;

        WorldMap map = WorldMap.Instance;
        if (!map.InBounds(pos) || map == null) return null;

        Cell cell = map.GetCell(pos);
        if (cell == null || cell.IsOccupied) return null;

        Vector3 worldPos = map.CellToWorld(pos);

        GameObject settler = Instantiate(prefab, worldPos, rotation);
        return settler;
    }
}
