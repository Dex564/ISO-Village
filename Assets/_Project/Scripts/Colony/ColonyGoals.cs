using System;
using UnityEngine;

public class ColonyGoal
{
    public string text;
    public int target;
    public Func<int> progress;  // сколько уже сделано
    public Amount[] reward;
}

/// <summary>Цепочка целей: всегда активна одна, по порядку.</summary>
public static class ColonyGoals
{
    private static Amount[] R(ResourceType type, int value) => new[] { new Amount(type, value) };

    private static int Level => SettlementProgression.Instance != null ? SettlementProgression.Instance.TownHallLevel : 1;

    // Считаем по компонентам построенных зданий, а не по строковым ID из BuildingData
    private static int TownHalls() => BuildingInteractable.CountOf<TownHallBuilding>();
    private static int Houses() => BuildingInteractable.CountOf<ResidentialBuilding>();
    private static int Farms() => BuildingInteractable.CountOf<FarmBuilding>();

    private static int Bakeries()
    {
        int count = 0;
        foreach (BuildingInteractable b in BuildingInteractable.All)
            if (b is CraftingBuilding c && c.Consumes == ResourceType.Wheat) count++;
        return count;
    }

    public static readonly ColonyGoal[] All =
    {
        new ColonyGoal { text = "Построй Ратушу (B)", target = 1, progress = TownHalls, reward = R(ResourceType.Wood, 30) },
        new ColonyGoal { text = "Запаси 60 еды: пометь кусты (Y)", target = 60, progress = () => ResourceService.Get(ResourceType.Food), reward = R(ResourceType.Stone, 25) },
        new ColonyGoal { text = "Построй жилой дом", target = 1, progress = Houses, reward = R(ResourceType.Coins, 30) },
        new ColonyGoal { text = "Улучши поселение до 2 уровня (клик по Ратуше)", target = 2, progress = () => Level, reward = R(ResourceType.Wood, 40) },
        new ColonyGoal { text = "Найми жителей в Таверне: всего 4", target = 4, progress = () => Settler.All.Count, reward = R(ResourceType.Food, 30) },
        new ColonyGoal { text = "Построй Ферму", target = 1, progress = Farms, reward = R(ResourceType.Stone, 40) },
        new ColonyGoal { text = "Переживи первую зиму", target = ColonyRules.DaysPerYear + 1, progress = () => SaveManager.Current.colony.day, reward = R(ResourceType.Coins, 100) },
        new ColonyGoal { text = "Улучши поселение до 3 уровня и построй Пекарню", target = 1, progress = () => Level >= 3 ? Bakeries() : 0, reward = R(ResourceType.Wood, 80) },
        new ColonyGoal { text = "Население 8", target = 8, progress = () => Settler.All.Count, reward = R(ResourceType.Coins, 150) },
        new ColonyGoal { text = "Город: уровень 4 и 12 жителей", target = 12, progress = () => Level >= 4 ? Settler.All.Count : Mathf.Min(11, Settler.All.Count), reward = R(ResourceType.Coins, 300) }
    };
}
