using UnityEngine;

public class CraftingBuilding : BuildingInteractable
{
    [Header("Рецепт переработки")]
    [SerializeField] private ResourceType inputResource = ResourceType.Wheat;
    [Min(1)][SerializeField] private int inputAmount = 2;

    [Header("Второй ресурс (0 = не нужен)")]
    [SerializeField] private ResourceType secondInputResource = ResourceType.Wood;
    [Min(0)][SerializeField] private int secondInputAmount = 0;

    [Header("Результат")]
    [SerializeField] private ResourceType outputResource = ResourceType.Food;
    [Min(1)][SerializeField] private int outputAmount = 1;
    [SerializeField] private float craftSeconds = 6f;

    private float craftTimer;
    private bool isCrafting;

    public override void TickWork(Settler worker, float deltaTime)
    {
        if (!isCrafting)
        {
            bool spent = secondInputAmount > 0
                ? ResourceService.TrySpend(
                    new ResourceService.ResourceCost(inputResource, inputAmount),
                    new ResourceService.ResourceCost(secondInputResource, secondInputAmount))
                : ResourceService.TrySpend(
                    new ResourceService.ResourceCost(inputResource, inputAmount));

            if (spent)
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
        {
            string needed = secondInputAmount > 0
                ? $"{inputAmount} {inputResource} и {secondInputAmount} {secondInputResource}"
                : $"{inputAmount} {inputResource}";

            return $"{base.GetStatusText()}\nОжидает сырьё: {needed}";
        }

        float pct = Mathf.Clamp01(craftTimer / craftSeconds) * 100f;
        return $"{base.GetStatusText()}\nГотовит {outputResource}: {pct:0}%";
    }
}