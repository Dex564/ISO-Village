using UnityEngine;

public class CraftingBuilding : BuildingInteractable
{
    [Header("Рецепт переработки")]
    [SerializeField] private ResourceType inputResource = ResourceType.Wheat;
    [SerializeField] private int inputAmount = 2;
    [SerializeField] private ResourceType outputResource = ResourceType.Bread;
    [SerializeField] private int outputAmount = 1;
    [SerializeField] private float craftSeconds = 6f;

    private float craftTimer;
    private bool isCrafting;

    public override void TickWork(Settler worker, float deltaTime)
    {
        if (!isCrafting)
        {
            if (ResourceService.TrySpend(new ResourceService.ResourceCost[] { new(inputResource, inputAmount) }))
            {
                isCrafting = true;
                craftTimer = 0f;
            }
            else
            {
                return;
            }
        }

        float speed = SkillProgression.SpeedMultiplier(worker.Skills.GetLevel(requiredSkill));
        craftTimer += deltaTime * speed;

        if (craftTimer >= craftSeconds)
        {
            isCrafting = false;
            craftTimer = 0f;
            ResourceService.Add(outputResource, outputAmount);
            worker.Skills.AddXp(requiredSkill, 15f, worker.GetMaxLevel(requiredSkill));
        }
    }

    public override string GetStatusText()
    {
        if (!isCrafting)
            return $"{base.GetStatusText()}\nОжидает сырьё: {inputAmount} {inputResource}";

        float pct = Mathf.Clamp01(craftTimer / craftSeconds) * 100f;
        return $"{base.GetStatusText()}\nГотовит {outputResource}: {pct:0}%";
    }
}