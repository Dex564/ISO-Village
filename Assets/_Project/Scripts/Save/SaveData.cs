using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class WorldMeta
{
    public string id;
    public string worldName;
    public int seed;
    public string lastPlayed;
}

[Serializable]
public class SaveData
{
    // Версия формата: пригодится, когда после обновления игры формат поменяется
    public int version = SaveManager.FormatVersion;
    public string worldName;
    public int seed = 0;
    public string lastPlayed;

    public List<ResourceEntry> resources = new()
    {
        new() { type = ResourceType.Coins,    amount = 100 },
        new() { type = ResourceType.Wood,     amount = 50 },
        new() { type = ResourceType.Stone,    amount = 50 }
    };

    public List<ResourceNodeState> resourceNodes = new();

    public List<PlacedBuildingData> buildings = new();

    public int townHallLevel = 1;
    public bool startSettlersSpawned;
    public List<SettlerState> settlers = new();

    public ColonyData colony = new();
}

[Serializable] public class ResourceEntry { public ResourceType type; public int amount; }

[Serializable]
public class PlacedBuildingData
{
    public string buildingName;
    public int originX;
    public int originY;
    public int footprintX;
    public int footprintY;
    public bool flipped;
}

[Serializable]
public class SettlerState
{
    public string id;
    public string prefabId;
    public string displayName;
    public Vector2Int cell;

    public bool hasTarget;
    public Vector2Int targetCell;

    public bool hasWorkplace;
    public Vector2Int workplaceCell;

    public List<SkillState> skills = new();
}