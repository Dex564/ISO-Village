using UnityEngine;

public static class SettlerSave
{
    public static void Capture()
    {
        SaveData data = SaveManager.Current;
        data.settlers.Clear();

        foreach (Settler s in Settler.All)
        {
            var state = new SettlerState
            {
                id = s.Id,
                prefabId = s.PrefabId,
                displayName = s.DisplayName,
                cell = s.CellPos,
                skills = s.Skills.Snapshot(),
                autoWorkOff = !s.AutoWork
            };

            foreach (SettlerOrder o in s.Orders)
                state.orders.Add(new SettlerOrder { mine = o.mine, cell = o.cell });

            if (s.HasAssignedWorkplace)
            {
                state.hasWorkplace = true;
                state.workplaceCell = s.AssignedWorkplace.Origin;
            }

            // Текущий ресурс сохраняем и у рабочего здания: это может быть приказ игрока
            if (s.TargetNode != null && !s.TargetNode.IsDepleted)
            {
                state.hasTarget = true;
                state.targetCell = s.TargetNode.CellPos;
            }

            data.settlers.Add(state);
        }
    }

    public static void ApplyAll(WorldMap map, GameObject[] prefabs)
    {
        if (map == null) return;

        foreach (SettlerState s in SaveManager.Current.settlers)
        {
            GameObject prefab = FindPrefab(prefabs, s.prefabId);
            if (prefab == null)
            {
                Debug.LogWarning($"[Save] Нет префаба '{s.prefabId}' в списке GameBootstrap, поселенец {s.displayName} пропущен.");
                continue;
            }

            Settler settler = SettlerSpawner.Spawn(prefab, s.cell);
            if (settler == null && SettlerSpawner.TryFindFreeCellNear(s.cell, 6, out Vector2Int free))
                settler = SettlerSpawner.Spawn(prefab, free);
            if (settler == null) continue;

            settler.ApplySavedState(s);

            if (s.hasWorkplace)
            {
                Cell c = map.GetCell(s.workplaceCell);
                BuildingInteractable b = c != null && c.Occupant != null
                    ? c.Occupant.GetComponentInChildren<BuildingInteractable>()
                    : null;
                if (b != null) b.AssignWorker(settler);
            }

            settler.LoadOrders(s.orders);
        }
    }

    public static void SpawnStarting(GameObject[] prefabs, Vector2Int center)
    {
        SaveData data = SaveManager.Current;
        if (data.startSettlersSpawned || prefabs == null) return;
        data.startSettlersSpawned = true;

        for (int i = 0; i < prefabs.Length; i++)
        {
            if (SettlerSpawner.TryFindFreeCellNear(center + new Vector2Int(i * 2, 0), 6, out Vector2Int cell))
                SettlerSpawner.Spawn(prefabs[i], cell);
        }
    }

    private static GameObject FindPrefab(GameObject[] prefabs, string id)
    {
        if (prefabs == null) return null;
        foreach (GameObject p in prefabs)
            if (p != null && p.name == id) return p;
        return null;
    }
}