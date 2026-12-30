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

        string max = prog.GetNextUpgradeCost() == null ? " (МАКС.)" : $" из {prog.MaxLevel}";
        return $"«{prog.LevelTitle(prog.TownHallLevel)}», уровень {prog.TownHallLevel}{max}\n" +
               $"Население: {Settler.All.Count}/{prog.PopulationCap}\n" +
               $"Перки: {prog.DescribePerks(prog.TownHallLevel)}";
    }
}