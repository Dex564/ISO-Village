using UnityEngine;

public class ResidentialBuilding : BuildingInteractable
{
    [Header("Жильё")]
    [SerializeField] private int housingCapacity = 2;
    public int HousingCapacity => housingCapacity + (Tier - 1);
    public override bool Upgradable => true;

    protected override void OnTierChanged()
    {
        if (SettlementProgression.Instance != null)
            SettlementProgression.Instance.RecalculatePopulation();
    }

    private void Awake()
    {
        canAssignWorker = false;
    }

    protected override void Start()
    {
        base.Start();
        if (SettlementProgression.Instance != null)
            SettlementProgression.Instance.RegisterHouse(this);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (SettlementProgression.Instance != null)
            SettlementProgression.Instance.UnregisterHouse(this);
    }

    public override string GetStatusText()
    {
        return $"Даёт мест для жителей: +{HousingCapacity}";
    }
}