using UnityEngine;

public class TownHallBuilding : BuildingInteractable
{
    private void Awake()
    {
        canAssignWorker = false;
    }

    public override string GetStatusText()
    {
        var prog = SettlementProgression.Instance;
        if (prog == null) return "Центр поселения";

        var cost = prog.GetNextUpgradeCost();
        if (cost == null)
            return $"Уровень поселения: {prog.TownHallLevel} (МАКС.)\nНаселение: {Settler.All.Count}/{prog.PopulationCap}";

        return $"Уровень поселения: {prog.TownHallLevel} / {prog.MaxLevel}\n" +
               $"Население: {Settler.All.Count}/{prog.PopulationCap}\n" +
               $"Улучшение: {cost.coins} монет, {cost.wood} дерева, {cost.stone} камня";
    }
}