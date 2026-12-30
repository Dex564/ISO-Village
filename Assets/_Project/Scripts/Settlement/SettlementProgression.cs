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

    [Serializable]
    public class LevelPerks
    {
        public string title;
        [Tooltip("Мест сверх базы и жилья (итог для уровня, не прибавка)")]
        public int populationBonus;
        [Tooltip("Скорость работы всех жителей")]
        public float workMultiplier = 1f;
        [Tooltip("Скорость роста пшеницы")]
        public float growthMultiplier = 1f;
        [Range(1, BuildingInteractable.MaxTier)] public int maxBuildingTier = 1;
    }

    [Header("Перки по уровням (элемент 0 — уровень 1)")]
    [SerializeField]
    private LevelPerks[] perks =
    {
        new LevelPerks { title = "Деревня" },
        new LevelPerks { title = "Посёлок", populationBonus = 1, workMultiplier = 1.05f, maxBuildingTier = 2 },
        new LevelPerks { title = "Городок", populationBonus = 2, workMultiplier = 1.1f, growthMultiplier = 1.15f, maxBuildingTier = 2 },
        new LevelPerks { title = "Город", populationBonus = 4, workMultiplier = 1.2f, growthMultiplier = 1.25f, maxBuildingTier = 3 }
    };

    private static readonly LevelPerks NoPerks = new LevelPerks { title = "Поселение" };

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

    public int HouseCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < houses.Count; i++)
                if (houses[i] != null) count++;
            return count;
        }
    }

    public LevelPerks PerksFor(int level) =>
        perks == null || perks.Length == 0 ? NoPerks : perks[Mathf.Clamp(level - 1, 0, perks.Length - 1)];

    public string LevelTitle(int level) => PerksFor(level).title;
    public float WorkMultiplier => PerksFor(townHallLevel).workMultiplier;
    public float GrowthMultiplier => PerksFor(townHallLevel).growthMultiplier;
    public int MaxBuildingTier => PerksFor(townHallLevel).maxBuildingTier;

    public string DescribePerks(int level)
    {
        LevelPerks p = PerksFor(level);
        var text = new System.Text.StringBuilder();
        if (p.populationBonus > 0) text.Append("жильё +").Append(p.populationBonus).Append(", ");
        if (p.workMultiplier > 1f) text.Append("работа +").Append(Mathf.RoundToInt((p.workMultiplier - 1f) * 100f)).Append("%, ");
        if (p.growthMultiplier > 1f) text.Append("рост ферм +").Append(Mathf.RoundToInt((p.growthMultiplier - 1f) * 100f)).Append("%, ");
        if (p.maxBuildingTier > 1) text.Append("здания до ур. ").Append(p.maxBuildingTier).Append(", ");
        return text.Length == 0 ? "пока нет" : text.ToString(0, text.Length - 2);
    }

    /// <summary>Названия зданий, которые открываются ровно на этом уровне.</summary>
    public static string DescribeUnlocks(int level, BuildingData[] buildings)
    {
        if (buildings == null) return "";
        var text = new System.Text.StringBuilder();
        foreach (BuildingData b in buildings)
        {
            if (b == null || b.requiredTownHallLevel != level) continue;
            if (text.Length > 0) text.Append(", ");
            text.Append(b.buildingName);
        }
        return text.ToString();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        RecalculatePopulation();
    }

    public void LoadLevel(int level)
    {
        townHallLevel = Mathf.Clamp(level, 1, MaxLevel);
        RecalculatePopulation();    // вызывает OnProgressionChanged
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

        PopulationCap = basePopulationCap + bonus + PerksFor(townHallLevel).populationBonus;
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
        RecalculatePopulation();    // вызывает OnProgressionChanged
        return true;
    }
}