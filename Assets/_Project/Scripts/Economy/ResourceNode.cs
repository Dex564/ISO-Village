using UnityEngine;


public class ResourceNode : MonoBehaviour
{
    private static readonly Color DesignatedTint = new Color(1f, 0.85f, 0.45f, 1f);

    [SerializeField] private ResourceNodeData data;
    [SerializeField, Min(0)] private int remaining;

    public ResourceNodeData Data => data;
    public int Remaining => remaining;
    public int InitialPool { get; private set; }
    public bool IsDepleted => remaining <= 0;
    public bool IsBush => regrows;

    public Vector2Int CellPos { get; private set; }

    public bool IsDesignated { get; private set; }

    public Settler ClaimedBy { get; set; }

    public float NextPathAttemptTime { get; set; }

    private SpriteRenderer sr;
    private Color baseColor = Color.white;
    private bool regrows;   // куст не исчезает, а ждёт нового урожая

    private void Awake()
    {
        sr = GetComponentInChildren<SpriteRenderer>();
        if (sr != null) baseColor = sr.color;
        regrows = GetComponent<BerryBush>() != null;
    }

    public void Init(ResourceNodeData nodeData, Vector2Int cell, int pool)
    {
        data = nodeData;
        CellPos = cell;
        InitialPool = pool;
        remaining = pool;
    }

    public void SetRemaining(int value)
    {
        remaining = Mathf.Clamp(value, 0, InitialPool);
        if (IsDepleted) Deplete();
    }

    public void SetDesignated(bool value)
    {
        IsDesignated = value;
        if (sr != null) sr.color = value ? baseColor * DesignatedTint : baseColor;
    }

    public int Harvest(int requested)
    {
        if (IsDepleted || requested <= 0) return 0;

        int taken = Mathf.Min(requested, remaining);
        remaining -= taken;

        ResourceNodeSave.Record(CellPos, remaining);

        if (IsDepleted) Deplete();
        return taken;
    }

    private void Deplete()
    {
        // Пустой куст остаётся на карте вместе с пометкой: BerryBush вернёт запас
        if (!regrows) RemoveFromMap();
    }

    /// <summary>Выкорчевать насовсем, чтобы освободить место. Остаток ягод пропадает.</summary>
    public void Uproot()
    {
        ResourceNodeSave.MarkCleared(CellPos);
        RemoveFromMap();
    }

    private void RemoveFromMap()
    {
        if (JobBoard.Instance != null) JobBoard.Instance.Cancel(this);

        WorldMap map = WorldMap.Instance;
        if (map != null) map.Free(CellPos, Vector2Int.one, gameObject);

        Destroy(gameObject);
    }
}