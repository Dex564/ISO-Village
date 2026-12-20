using UnityEngine;

public abstract class BuildingInteractable : MonoBehaviour
{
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

    public Vector2Int OriginCell { get; private set; }

    protected virtual void Start()
    {
        WorldMap map = WorldMap.Instance;
        if (map != null) OriginCell = map.WorldToCell(transform.position);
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
        return AssignedWorker != null
            ? $"Рабочий: {AssignedWorker.DisplayName}"
            : "Рабочий не назначен";
    }

    protected virtual void OnDestroy()
    {
        if (AssignedWorker != null) AssignedWorker.ClearWorkplace();
    }
}