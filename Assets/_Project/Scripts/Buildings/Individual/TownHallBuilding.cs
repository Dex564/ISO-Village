using UnityEngine;

public class TownHallBuilding : BuildingInteractable
{
    private void Awake()
    {
        canAssignWorker = false;
    }

    protected override void Start()
    {
        base.Start();
        if (SettlementProgression.Instance != null)
            SettlementProgression.Instance.RegisterTownHall(this);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (SettlementProgression.Instance != null)
            SettlementProgression.Instance.UnregisterTownHall(this);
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