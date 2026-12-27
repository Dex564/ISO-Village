using UnityEngine;

public static class SettlerSpawner
{
    private const string settlersParent = "Settlers";

    private static Transform GetOrCreateContainer()
    {
        GameObject container = GameObject.Find(settlersParent);
        if (container == null)
        {
            container = new GameObject(settlersParent);
        }
        return container.transform;
    }

    public static Settler Spawn(GameObject prefab, Vector2Int cell)
    {
        if (prefab == null) return null;

        WorldMap map = WorldMap.Instance;
        if (map == null || !map.InBounds(cell)) return null;

        Cell c = map.GetCell(cell);
        if (c == null || !c.Walkable) return null;

        Transform parent = GetOrCreateContainer();
        GameObject go = Object.Instantiate(prefab, map.CellToWorld(cell), Quaternion.identity, parent);

        Settler settler = go.GetComponent<Settler>();
        if (settler == null)
        {
            Debug.LogError($"SettlerSpawner: на префабе {prefab.name} нет компонента Settler.");
            Object.Destroy(go);
            return null;
        }

        settler.PrefabId = prefab.name;
        settler.SetStartCell(cell);
        return settler;
    }

    public static bool TryFindFreeCellNear(Vector2Int center, int maxRadius, out Vector2Int result)
    {
        result = default;
        WorldMap map = WorldMap.Instance;
        if (map == null) return false;

        for (int r = 1; r <= maxRadius; r++)
        {
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r) continue;

                    Vector2Int p = center + new Vector2Int(dx, dy);
                    if (!map.InBounds(p)) continue;

                    Cell c = map.GetCell(p);
                    if (c != null && c.Walkable) { result = p; return true; }
                }
            }
        }
        return false;
    }
}