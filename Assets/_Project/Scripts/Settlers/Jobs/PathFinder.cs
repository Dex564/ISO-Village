using System.Collections.Generic;
using UnityEngine;

public static class Pathfinder
{
    private static readonly Vector2Int[] Dirs =
    {
        new Vector2Int( 1,  0), new Vector2Int(-1,  0), new Vector2Int( 0,  1), new Vector2Int( 0, -1),
        new Vector2Int( 1,  1), new Vector2Int( 1, -1), new Vector2Int(-1,  1), new Vector2Int(-1, -1)
    };


    // Буферы создаются один раз и переиспользуются. На карте 500×500 это 250 000 клеток:
    // выделять и очищать такие массивы на каждый поиск — заметные рывки (сборка мусора).
    // Вместо очистки у каждого поиска свой номер: клетка «посещена», если на ней стоит этот номер.
    private static float[] g;
    private static int[] parent;
    private static int[] visited;
    private static int[] closed;
    private static int searchId;
    private static readonly MinHeap heap = new MinHeap();

    private static void PrepareBuffers(int total)
    {
        if (g == null || g.Length != total)
        {
            g = new float[total];
            parent = new int[total];
            visited = new int[total];
            closed = new int[total];
            searchId = 0;
        }

        searchId++;
        heap.Clear();
    }

    public static List<Vector2Int> FindPath(WorldMap map, Vector2Int start, Vector2Int goal)
    {
        if (map == null || !map.InBounds(start) || !map.InBounds(goal)) return null;
        if (start == goal) return new List<Vector2Int>();

        Cell goalCell = map.GetCell(goal);
        if (goalCell == null || !goalCell.Walkable) return null;

        return Search(map, start, goal, false, Vector2Int.one);
    }

    public static List<Vector2Int> FindPathToNeighbour(WorldMap map, Vector2Int start, Vector2Int target)
    {
        if (map == null || !map.InBounds(start) || !map.InBounds(target)) return null;
        return Search(map, start, target, true, Vector2Int.one);
    }

    public static List<Vector2Int> FindPathToArea(WorldMap map, Vector2Int start, Vector2Int areaOrigin, Vector2Int areaSize)
    {
        if (map == null || !map.InBounds(start) || !map.InBounds(areaOrigin)) return null;
        return Search(map, start, areaOrigin, true, areaSize);
    }

    private static List<Vector2Int> Search(WorldMap map, Vector2Int start, Vector2Int target, bool toNeighbour, Vector2Int areaSize)
    {
        int size = map.Size;
        Vector2Int origin = map.Origin;
        int total = size * size;

        Vector3 c0 = map.CellToWorld(start);
        Vector2 ex = map.CellToWorld(start + Vector2Int.right) - c0;
        Vector2 ey = map.CellToWorld(start + Vector2Int.up) - c0;

        float Dist(Vector2Int d) => (d.x * ex + d.y * ey).magnitude;
        int Index(Vector2Int p) => (p.x - origin.x) + (p.y - origin.y) * size;

        float maxStep = 0f;
        for (int i = 0; i < Dirs.Length; i++) maxStep = Mathf.Max(maxStep, Dist(Dirs[i]));

        Vector2Int max = target + areaSize - Vector2Int.one;

        bool IsGoal(Vector2Int p)
        {
            if (!toNeighbour) return p == target;

            bool inside = p.x >= target.x && p.x <= max.x && p.y >= target.y && p.y <= max.y;
            bool near = p.x >= target.x - 1 && p.x <= max.x + 1 && p.y >= target.y - 1 && p.y <= max.y + 1;
            return near && !inside;
        }

        float Heuristic(Vector2Int p)
        {
            if (!toNeighbour) return Dist(target - p);

            var nearest = new Vector2Int(Mathf.Clamp(p.x, target.x, max.x), Mathf.Clamp(p.y, target.y, max.y));
            return Mathf.Max(0f, Dist(nearest - p) - maxStep);
        }

        if (IsGoal(start)) return new List<Vector2Int>();

        PrepareBuffers(total);

        int startIndex = Index(start);
        g[startIndex] = 0f;
        visited[startIndex] = searchId;
        heap.Push(startIndex, Heuristic(start));

        while (heap.Count > 0)
        {
            int cur = heap.Pop();
            if (closed[cur] == searchId) continue;
            closed[cur] = searchId;

            Vector2Int cp = new Vector2Int(cur % size + origin.x, cur / size + origin.y);
            if (IsGoal(cp)) return Reconstruct(cur, startIndex, origin, size);

            for (int d = 0; d < Dirs.Length; d++)
            {
                Vector2Int np = cp + Dirs[d];
                Cell nc = map.GetCell(np);
                if (nc == null || !nc.Walkable) continue;

                int ni = Index(np);
                if (closed[ni] == searchId) continue;

                if (d >= 4)
                {
                    Cell a = map.GetCell(new Vector2Int(cp.x + Dirs[d].x, cp.y));
                    Cell b = map.GetCell(new Vector2Int(cp.x, cp.y + Dirs[d].y));
                    if (a == null || !a.Walkable || b == null || !b.Walkable) continue;
                }

                float ng = g[cur] + Dist(Dirs[d]);
                if (visited[ni] == searchId && ng >= g[ni]) continue;

                visited[ni] = searchId;
                g[ni] = ng;
                parent[ni] = cur;
                heap.Push(ni, ng + Heuristic(np));
            }
        }

        return null;
    }

    private static List<Vector2Int> Reconstruct(int cur, int startIndex, Vector2Int origin, int size)
    {
        var path = new List<Vector2Int>();

        while (cur != startIndex)
        {
            path.Add(new Vector2Int(cur % size + origin.x, cur / size + origin.y));
            cur = parent[cur];
        }

        path.Reverse();
        return path;
    }

    private sealed class MinHeap
    {
        private readonly List<int> items = new List<int>();
        private readonly List<float> keys = new List<float>();

        public int Count => items.Count;

        public void Clear()
        {
            items.Clear();
            keys.Clear();
        }

        public void Push(int item, float key)
        {
            items.Add(item);
            keys.Add(key);

            int i = items.Count - 1;
            while (i > 0)
            {
                int up = (i - 1) / 2;
                if (keys[up] <= keys[i]) break;
                Swap(i, up);
                i = up;
            }
        }

        public int Pop()
        {
            int top = items[0];
            int last = items.Count - 1;

            items[0] = items[last];
            keys[0] = keys[last];
            items.RemoveAt(last);
            keys.RemoveAt(last);

            int n = items.Count;
            int i = 0;
            while (true)
            {
                int left = 2 * i + 1;
                int right = left + 1;
                int smallest = i;

                if (left < n && keys[left] < keys[smallest]) smallest = left;
                if (right < n && keys[right] < keys[smallest]) smallest = right;
                if (smallest == i) break;

                Swap(i, smallest);
                i = smallest;
            }

            return top;
        }

        private void Swap(int a, int b)
        {
            (items[a], items[b]) = (items[b], items[a]);
            (keys[a], keys[b]) = (keys[b], keys[a]);
        }
    }
}