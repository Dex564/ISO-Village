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

    private void Update()
    {
        if (!IsRipe)
        {
            growProgress = Mathf.Min(growDurationSeconds, growProgress + Time.deltaTime
                * ColonyRules.GrowthMultiplier(ColonyLife.Season) * Bonus.Multiplier);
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