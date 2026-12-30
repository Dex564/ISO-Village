using UnityEngine;

public class ResourceProducerBuilding : BuildingInteractable
{
    [Header("Добыча")]
    [SerializeField] private ResourceType producedResource = ResourceType.Stone;
    [SerializeField] private int amountPerCycle = 3;
    [SerializeField] private float baseCycleSeconds = 5f;

    private float workTimer;

    public ResourceType Produces => producedResource;

    public override void Capture(PlacedBuildingData data)
    {
        base.Capture(data);
        data.progress = workTimer;
    }

    public override void Restore(PlacedBuildingData data)
    {
        base.Restore(data);
        workTimer = Mathf.Clamp(data.progress, 0f, baseCycleSeconds);
    }

    public override string GetStatsText() =>
        $"Выработка: {producedResource.DisplayName()} ×{amountPerCycle}\nБазовый цикл: {baseCycleSeconds / TierMultiplier:0.#} с";

    public override void TickWork(Settler worker, float deltaTime)
    {
        float levelMult = SkillProgression.SpeedMultiplier(worker.Skills.GetLevel(requiredSkill));
        float raceMult = worker.Race != null ? worker.Race.GetWorkSpeedMultiplier(requiredSkill) : 1f;
        float speed = Mathf.Max(0.2f, levelMult * raceMult);

        workTimer += deltaTime * speed * ColonyLife.WorkMultiplier * Bonus.Multiplier * TierMultiplier;
        if (workTimer >= baseCycleSeconds)
        {
            workTimer -= baseCycleSeconds;
            ResourceService.Add(producedResource, amountPerCycle);
            worker.Skills.AddXp(requiredSkill, 10f, worker.GetMaxLevel(requiredSkill));
        }
    }

    public override string GetStatusText()
    {
        float pct = Mathf.Clamp01(workTimer / baseCycleSeconds) * 100f;
        return $"{base.GetStatusText()}\nДобыча «{producedResource.DisplayName()}»: {pct:0}% (+{amountPerCycle} шт.)";
    }
}