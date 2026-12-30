using UnityEngine;

public class FarmBuilding : BuildingInteractable
{
    [Header("Ферма (Пшеница)")]
    [SerializeField] private float growDurationSeconds = 20f;
    [SerializeField] private float harvestDurationSeconds = 4f;
    [SerializeField] private int wheatYield = 6;

    private float growProgress;
    private float harvestProgress;
    public bool IsRipe => growProgress >= growDurationSeconds;

    private static float SettlementGrowth =>
        SettlementProgression.Instance != null ? SettlementProgression.Instance.GrowthMultiplier : 1f;

    public override void Capture(PlacedBuildingData data)
    {
        base.Capture(data);
        data.progress = growProgress;
        data.progressB = harvestProgress;
    }

    public override void Restore(PlacedBuildingData data)
    {
        base.Restore(data);
        growProgress = Mathf.Clamp(data.progress, 0f, growDurationSeconds);
        harvestProgress = Mathf.Clamp(data.progressB, 0f, harvestDurationSeconds);
    }

    public override string GetStatsText() =>
        $"Урожай: {ResourceType.Wheat.DisplayName()} ×{wheatYield}\nРост: {growDurationSeconds / TierMultiplier:0.#} с, сбор: {harvestDurationSeconds:0.#} с";

    private void Update()
    {
        if (!IsRipe)
        {
            growProgress = Mathf.Min(growDurationSeconds, growProgress + Time.deltaTime
                * ColonyRules.GrowthMultiplier(ColonyLife.Season) * Bonus.Multiplier * TierMultiplier * SettlementGrowth);
        }
    }

    public override void TickWork(Settler worker, float deltaTime)
    {
        if (!IsRipe) return;

        float speed = SkillProgression.SpeedMultiplier(worker.Skills.GetLevel(requiredSkill));
        harvestProgress += deltaTime * speed * ColonyLife.WorkMultiplier;

        if (harvestProgress >= harvestDurationSeconds)
        {
            harvestProgress = 0f;
            growProgress = 0f;
            ResourceService.Add(ResourceType.Wheat, wheatYield);
            worker.Skills.AddXp(requiredSkill, 12f, worker.GetMaxLevel(requiredSkill));
        }
    }

    public override string GetStatusText()
    {
        if (!IsRipe && ColonyLife.Season == Season.Winter)
            return $"{base.GetStatusText()}\nЗимой пшеница не растёт";

        if (!IsRipe)
        {
            float pct = (growProgress / growDurationSeconds) * 100f;
            return $"{base.GetStatusText()}\nРост пшеницы: {pct:0}%";
        }
        float hPct = (harvestProgress / harvestDurationSeconds) * 100f;
        return $"{base.GetStatusText()}\nСозрела! Сбор урожая: {hPct:0}%";
    }
}