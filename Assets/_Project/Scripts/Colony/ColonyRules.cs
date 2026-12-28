using UnityEngine;

public enum Season { Spring, Summer, Autumn, Winter }

public struct DawnReport
{
    public int foodEaten;
    public int woodBurned;
    public bool hungry;
    public bool cold;
    public bool someoneLeaves;
}

/// <summary>
/// Все числа баланса и расчёты без объектов сцены.
/// Хочешь сделать игру легче или сложнее — меняй константы здесь.
/// </summary>
public static class ColonyRules
{
    public const float DaySeconds = 90f;
    public const int DaysPerSeason = 3;
    public const int DaysPerYear = DaysPerSeason * 4;

    public const int FoodPerSettler = 5;        // в день
    public const int WinterWoodPerSettler = 3;  // в зимний день
    public const int StartFood = 40;
    public const int EventEveryDays = 2;
    public const int MinSettlersToStay = 2;     // последние двое не уходят, чтобы игра не зашла в тупик

    private const float HungryMultiplier = 0.5f;
    private const float ColdMultiplier = 0.7f;

    // day начинается с 1
    public static Season SeasonOf(int day) => (Season)((Mathf.Max(1, day) - 1) / DaysPerSeason % 4);
    public static int YearOf(int day) => (Mathf.Max(1, day) - 1) / DaysPerYear + 1;

    // 0, если сейчас зима
    public static int DaysUntilWinter(int day)
    {
        int dayOfYear = (Mathf.Max(1, day) - 1) % DaysPerYear;
        int winterStart = DaysPerSeason * 3;
        return Mathf.Max(0, winterStart - dayOfYear);
    }

    public static float GrowthMultiplier(Season season)
    {
        switch (season)
        {
            case Season.Summer: return 1.25f;
            case Season.Winter: return 0f;
            default: return 1f;
        }
    }

    public static float WorkMultiplier(ColonyData data)
    {
        float result = 1f;
        if (data.hungryDays > 0) result *= HungryMultiplier;
        if (data.cold) result *= ColdMultiplier;
        if (data.buffDaysLeft > 0) result *= data.buffMultiplier;
        return result;
    }

    // Что происходит на рассвете. food и wood — сколько есть на складе; сколько списать, вернётся в отчёте.
    public static DawnReport ResolveDawn(ColonyData data, int settlers, int food, int wood)
    {
        var report = new DawnReport();
        data.day++;

        int foodNeeded = settlers * FoodPerSettler;
        report.foodEaten = Mathf.Min(food, foodNeeded);
        report.hungry = food < foodNeeded;
        data.hungryDays = report.hungry ? data.hungryDays + 1 : 0;

        // Уходит по одному, начиная со второго голодного дня подряд
        report.someoneLeaves = data.hungryDays >= 2 && settlers > MinSettlersToStay;

        data.cold = false;
        if (SeasonOf(data.day) == Season.Winter)
        {
            int woodNeeded = settlers * WinterWoodPerSettler;
            report.woodBurned = Mathf.Min(wood, woodNeeded);
            report.cold = wood < woodNeeded;
            data.cold = report.cold;
        }

        if (data.buffDaysLeft > 0) data.buffDaysLeft--;
        return report;
    }
}
