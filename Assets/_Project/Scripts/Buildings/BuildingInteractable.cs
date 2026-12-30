using System.Collections.Generic;
using UnityEngine;

public abstract class BuildingInteractable : MonoBehaviour
{
    public const int MaxTier = 3;
    private const float TierSpeedStep = 0.25f;

    /// <summary>Построенные здания (без «призрака» стройки: у него не вызывается Start).</summary>
    public static readonly List<BuildingInteractable> All = new List<BuildingInteractable>();

    public int Tier { get; private set; } = 1;
    public float TierMultiplier => 1f + TierSpeedStep * (Tier - 1);
    public virtual bool Upgradable => canAssignWorker;

    public void SetTier(int tier)
    {
        Tier = Mathf.Clamp(tier, 1, MaxTier);
        bonus = default;
        nextBonusCheck = 0f;
        OnTierChanged();
    }

    protected virtual void OnTierChanged() { }

    public static int CountOf<T>() where T : BuildingInteractable
    {
        int count = 0;
        for (int i = 0; i < All.Count; i++)
            if (All[i] is T) count++;
        return count;
    }

    // Состояние, которое переживает перезапуск (уровень здания и таймеры)
    public virtual void Capture(PlacedBuildingData data) => data.tier = Tier;
    public virtual void Restore(PlacedBuildingData data) => SetTier(data.tier);

    /// <summary>Постоянные характеристики: рецепт, выработка, вместимость.</summary>
    public virtual string GetStatsText() => "";

    [Header("Основные настройки")]
    [SerializeField] protected string buildingTitle = "Здание";
    [TextArea][SerializeField] protected string description;
    [SerializeField] protected bool canAssignWorker = true;
    [SerializeField] protected WorkSkill requiredSkill = WorkSkill.Mining;

    public string BuildingTitle => buildingTitle;
    public string Description => description;
    public bool CanAssignWorker => canAssignWorker;
    public WorkSkill RequiredSkill => requiredSkill;
    public Settler AssignedWorker { get; private set; }



    public Vector2Int Origin { get; private set; }
    public Vector2Int Footprint { get; private set; } = Vector2Int.one;

    public void Init(Vector2Int origin, Vector2Int footprint)
    {
        Origin = origin;
        Footprint = footprint;
    }

    private PlacementBonus.Result bonus;
    private float nextBonusCheck;

    // Деревья и камни вокруг со временем убывают, поэтому пересчитываем раз в пару секунд
    public PlacementBonus.Result Bonus
    {
        get
        {
            if (Time.time >= nextBonusCheck)
            {
                nextBonusCheck = Time.time + 2f;
                bonus = PlacementBonus.Calculate(this, Origin, Footprint, gameObject);
            }
            return bonus;
        }
    }

    protected virtual void Start()
    {
        if (!All.Contains(this)) All.Add(this);
    }

    public bool IsAdjacent(Vector2Int cell)
    {
        return cell.x >= Origin.x - 1 && cell.x <= Origin.x + Footprint.x && cell.y >= Origin.y - 1 && cell.y <= Origin.y + Footprint.y;
    }

    public bool AssignWorker(Settler settler)
    {
        if (!canAssignWorker || settler == null) return false;

        if (AssignedWorker != null)
            AssignedWorker.ClearWorkplace();

        AssignedWorker = settler;
        settler.AssignToBuilding(this);
        OnWorkerChanged();
        return true;
    }

    public void UnassignWorker(Settler settler = null)
    {
        if (AssignedWorker == null) return;
        if (settler != null && AssignedWorker != settler) return;

        Settler prev = AssignedWorker;
        AssignedWorker = null;
        prev.ClearWorkplace();
        OnWorkerChanged();
    }

    protected virtual void OnWorkerChanged() { }

    public virtual void TickWork(Settler worker, float deltaTime) { }

    public virtual string GetStatusText()
    {
        if (!canAssignWorker) return "Пассивное здание";
        string worker = AssignedWorker != null ? $"Рабочий: {AssignedWorker.DisplayName}" : "Рабочий не назначен";
        return Bonus.applies ? $"{worker}\n{Bonus.Text}" : worker;
    }

    protected virtual void OnDestroy()
    {
        All.Remove(this);
        if (AssignedWorker != null) AssignedWorker.ClearWorkplace();
    }
}