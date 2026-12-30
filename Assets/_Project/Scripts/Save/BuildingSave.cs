using System.Collections.Generic;
using UnityEngine;

/// <summary>Переносит уровень и таймеры построенных зданий в SaveData перед записью.</summary>
public static class BuildingSave
{
    private static readonly Dictionary<Vector2Int, PlacedBuildingData> byOrigin = new Dictionary<Vector2Int, PlacedBuildingData>();

    public static void Capture()
    {
        byOrigin.Clear();
        foreach (PlacedBuildingData data in SaveManager.Current.buildings)
            byOrigin[new Vector2Int(data.originX, data.originY)] = data;

        foreach (BuildingInteractable building in BuildingInteractable.All)
            if (building != null && byOrigin.TryGetValue(building.Origin, out PlacedBuildingData data))
                building.Capture(data);
    }
}
