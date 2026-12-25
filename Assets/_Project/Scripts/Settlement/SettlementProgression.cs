using System;
using System.Collections.Generic;
using UnityEngine;

public class SettlementProgression : MonoBehaviour
{
    public static SettlementProgression Instance { get; private set; }

    [Serializable]
    public class UpgradeCost
    {
        public int coins;
        public int wood;
        public int stone;
    }

    [Header("Уровни поселения")]
    [SerializeField] private int townHallLevel = 1;
    [SerializeField] private int basePopulationCap = 3;
    [SerializeField]
    private UpgradeCost[] levelUpCosts = new[]
    {
        new UpgradeCost { coins = 50, wood = 30, stone = 20 },
        new UpgradeCost { coins = 150, wood = 80, stone = 60 },
        new UpgradeCost { coins = 400, wood = 200, stone = 150 }
    };

    public int TownHallLevel => townHallLevel;
    public int MaxLevel => levelUpCosts.Length + 1;
    public int PopulationCap { get; private set; }

    public event Action OnProgressionChanged;

    private readonly List<ResidentialBuilding> houses = new List<ResidentialBuilding>();
    private TownHallBuilding townHall;
    public bool HasTownHall => townHall != null;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        RecalculatePopulation();
    }

    public void LoadLevel(int level)
    {
        townHallLevel = Mathf.Clamp(level, 1, MaxLevel);
        OnProgressionChanged?.Invoke();
    }

    public void RegisterTownHall(TownHallBuilding hall)
    {
        if (hall == null || townHall != null) return;
        townHall = hall;
        OnProgressionChanged?.Invoke();
    }

    public void UnregisterTownHall(TownHallBuilding hall)
    {
        if (townHall != hall) return;
        townHall = null;
        OnProgressionChanged?.Invoke();
    }

    public void RegisterHouse(ResidentialBuilding house)
    {
        if (!houses.Contains(house)) houses.Add(house);
        RecalculatePopulation();
    }

    public void UnregisterHouse(ResidentialBuilding house)
    {
        houses.Remove(house);
        RecalculatePopulation();
    }

    public void RecalculatePopulation()
    {
        int bonus = 0;
        foreach (var h in houses)
            if (h != null) bonus += h.HousingCapacity;

        PopulationCap = basePopulationCap + bonus;
        OnProgressionChanged?.Invoke();
    }

    public bool IsBuildingUnlocked(BuildingData data)
    {
        if (data == null) return false;
        return townHallLevel >= data.requiredTownHallLevel;
    }

    public bool IsBuildingLimitReached(BuildingData data)
    {
        if (data == null || data.buildingPrefab == null) return false;
        return HasTownHall && data.buildingPrefab.GetComponentInChildren<TownHallBuilding>() != null;
    }

    public UpgradeCost GetNextUpgradeCost()
    {
        int idx = townHallLevel - 1;
        if (idx < 0 || idx >= levelUpCosts.Length) return null;
        return levelUpCosts[idx];
    }

    public bool TryUpgradeTownHall()
    {
        UpgradeCost cost = GetNextUpgradeCost();
        if (cost == null) return false;

        bool paid = ResourceService.TrySpend(
            new(ResourceType.Coins, cost.coins),
            new(ResourceType.Wood, cost.wood),
            new(ResourceType.Stone, cost.stone)
        );

        if (!paid) return false;

        townHallLevel++;
        OnProgressionChanged?.Invoke();
        Debug.Log($"Ратуша улучшена до уровня {townHallLevel}!");
        return true;
    }
}