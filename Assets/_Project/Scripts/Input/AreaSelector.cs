using System;
using UnityEngine;

[DefaultExecutionOrder(-40)]
public class AreaSelector : MonoBehaviour
{
    [Serializable]
    public class DesignationTool
    {
        public string label = "Добыча";
        public KeyCode key = KeyCode.M;
        [Tooltip("Какие ресурсы этот инструмент помечает (по навыку)")]
        public WorkSkill skill = WorkSkill.Mining;
        public Color color = new Color(0.3f, 0.65f, 1f, 0.55f);
        [NonSerialized] public bool uproot;     // не метит ресурсы, а убирает кусты
    }

    [Header("Ссылки")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private SelectionOverlay overlay;
    [SerializeField] private PlacementSystem placement;

    [Header("Инструменты")]
    [SerializeField] private DesignationTool[] tools;

    [Header("Управление")]
    [SerializeField] private int selectMouseButton = 0;
    [SerializeField] private KeyCode cancelKey = KeyCode.Escape;
    [SerializeField] private KeyCode removeModifier = KeyCode.LeftControl;
    [SerializeField] private KeyCode removeToggleKey = KeyCode.X;
    [SerializeField] private KeyCode clearBushesKey = KeyCode.C;
    [SerializeField] private int maxAreaCells = 3000;

    [Header("Цвета")]
    [SerializeField] private Color targetColor = new Color(1f, 0.85f, 0.2f, 1f);
    [SerializeField] private Color removeColor = new Color(1f, 0.35f, 0.35f, 0.55f);

    private DesignationTool active;
    private bool dragging;
    private Vector2Int dragStart;
    private Vector2Int lastMin, lastMax;
    private bool lastRemove;
    private bool hasLast;
    private int targetCount;
    private bool tooLarge;

    private DesignationTool hintTool;
    private bool hintRemove;
    private int hintCount;
    private string hint;
    public bool IsModeActive => active != null;

    public DesignationTool[] Tools
    {
        get
        {
            EnsureClearTool();
            return tools;
        }
    }
    public DesignationTool ActiveTool => active;
    public bool RemoveMode { get; set; }

    private void Reset()
    {
        tools = new[] { new DesignationTool() };
    }

    private void Awake()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        EnsureClearTool();
    }

    // Добавляется кодом, чтобы не править список инструментов в сцене
    private void EnsureClearTool()
    {
        if (tools == null) tools = new DesignationTool[0];
        if (Array.Exists(tools, t => t != null && t.uproot)) return;

        Array.Resize(ref tools, tools.Length + 1);
        tools[tools.Length - 1] = new DesignationTool
        {
            label = "Расчистка",
            key = clearBushesKey,
            color = new Color(1f, 0.5f, 0.15f, 0.55f),
            uproot = true
        };
    }

    private void Update()
    {
        WorldMap map = WorldMap.Instance;
        if (map == null || map.Size == 0 || overlay == null) return;
        if (UiGate.Blocked)
        {
            if (dragging) EndDrag();
            return;
        }

        if (placement != null && placement.IsPlacing)
        {
            if (active != null) ExitMode();
            return;
        }

        HandleToolKeys();
        if (active == null) return;

        if (Input.GetKeyDown(removeToggleKey)) RemoveMode = !RemoveMode;

        bool overUi = UiGate.PointerOverUi;
        if ((Input.GetKeyDown(cancelKey) && UiGate.TryTakeEscape()) ||
            (Input.GetMouseButtonDown(1) && !overUi && UiGate.TryTakeRightClick()))
        {
            if (dragging) EndDrag();
            else ExitMode();
            return;
        }

        Vector2Int raw = map.WorldToCell(mainCamera.ScreenToWorldPoint(Input.mousePosition));

        ShowHint(RemoveMode || Input.GetKey(removeModifier));
        if (!dragging && !overUi && Input.GetMouseButtonDown(selectMouseButton) && map.InBounds(raw)
            && UiGate.TryTakeLeftClick())
        {
            dragging = true;
            dragStart = raw;
            hasLast = false;
        }

        if (!dragging) return;

        Vector2Int end = ClampToMap(map, raw);
        Vector2Int min = Vector2Int.Min(dragStart, end);
        Vector2Int max = Vector2Int.Max(dragStart, end);
        bool remove = RemoveMode || Input.GetKey(removeModifier);

        if (!hasLast || min != lastMin || max != lastMax || remove != lastRemove)
        {
            Redraw(map, min, max, remove);
            lastMin = min;
            lastMax = max;
            lastRemove = remove;
            hasLast = true;
        }

        if (Input.GetMouseButtonUp(selectMouseButton))
        {
            Apply(map, min, max, remove);
            EndDrag();
        }
    }

    private void HandleToolKeys()
    {
        if (tools == null) return;

        foreach (DesignationTool tool in tools)
        {
            if (!Input.GetKeyDown(tool.key)) continue;

            SetTool(tool);
            if (active != null && BuildingInteractionUI.Instance != null) BuildingInteractionUI.Instance.Close();
            return;
        }
    }

    // Строку пересобираем только когда что-то изменилось, чтобы не мусорить каждый кадр
    private void ShowHint(bool remove)
    {
        int count = dragging ? (tooLarge ? -2 : targetCount) : -1;
        if (hint == null || hintTool != active || hintRemove != remove || hintCount != count)
        {
            hintTool = active;
            hintRemove = remove;
            hintCount = count;
            string second = count == -2 ? "Область слишком большая"
                : count >= 0 ? $"Ресурсов в области: {count}"
                : active.uproot ? "ЛКМ — клетка или область, ПКМ/Esc — отмена"
                : "ЛКМ — область, X — снять/выделить, ПКМ/Esc — выход";
            if (active.uproot && count >= 0) second = $"Кустов в области: {count}";
            string title = active.uproot ? "убрать кусты навсегда" : remove ? "снимаем метки" : "помечаем";
            hint = $"{active.label}: {title}\n{second}";
        }
        ColonyHud.ShowCursorHint(hint);
    }

    private void ExitMode()
    {
        active = null;
        hint = null;
        EndDrag();
        ColonyHud.ShowCursorHint("");
    }

    private void EndDrag()
    {
        dragging = false;
        hasLast = false;
        tooLarge = false;
        overlay.Clear();
    }

    private void Redraw(WorldMap map, Vector2Int min, Vector2Int max, bool remove)
    {
        int width = max.x - min.x + 1;
        int height = max.y - min.y + 1;

        targetCount = 0;
        tooLarge = width * height > maxAreaCells;

        overlay.Begin();
        if (!tooLarge)
        {
            Color areaColor = remove && !active.uproot ? removeColor : active.color;

            for (int x = min.x; x <= max.x; x++)
            {
                for (int y = min.y; y <= max.y; y++)
                {
                    var p = new Vector2Int(x, y);
                    overlay.Add(p, areaColor, true);

                    if (IsTarget(GetNode(map, p), remove))
                    {
                        targetCount++;
                        overlay.Add(p, targetColor, false);
                    }
                }
            }
        }
        overlay.End();
    }

    private void Apply(WorldMap map, Vector2Int min, Vector2Int max, bool remove)
    {
        if (tooLarge)
        {
            ScreenLog.Warn($"Область слишком большая (максимум {maxAreaCells} клеток).");
            return;
        }

        if (active.uproot)
        {
            UprootArea(map, min, max);
            return;
        }

        JobBoard board = JobBoard.Instance;
        if (board == null)
        {
            Debug.LogWarning("AreaSelector: в сцене нет JobBoard.");
            return;
        }

        int changed = 0;
        for (int x = min.x; x <= max.x; x++)
        {
            for (int y = min.y; y <= max.y; y++)
            {
                ResourceNode node = GetNode(map, new Vector2Int(x, y));
                if (!IsTarget(node, remove)) continue;

                if (remove) board.Cancel(node);
                else board.Designate(node);
                changed++;
            }
        }

        ScreenLog.Info($"{active.label}: {(remove ? "снято меток" : "помечено ресурсов")}: {changed}");
    }

    private void UprootArea(WorldMap map, Vector2Int min, Vector2Int max)
    {
        int removed = 0;
        for (int x = min.x; x <= max.x; x++)
        {
            for (int y = min.y; y <= max.y; y++)
            {
                ResourceNode node = GetNode(map, new Vector2Int(x, y));
                if (node == null || !node.IsBush) continue;

                node.Uproot();
                removed++;
            }
        }

        if (removed > 0) SaveManager.Save(false);
        ScreenLog.Info($"Убрано кустов: {removed}");
    }

    private bool IsTarget(ResourceNode node, bool remove)
    {
        if (active.uproot) return node != null && node.IsBush;
        if (node == null || node.Data == null || node.Data.skill != active.skill) return false;
        return !remove || node.IsDesignated;
    }

    private static ResourceNode GetNode(WorldMap map, Vector2Int pos)
    {
        Cell cell = map.GetCell(pos);
        if (cell == null || cell.Occupant == null) return null;
        return cell.Occupant.GetComponent<ResourceNode>();
    }

    private static Vector2Int ClampToMap(WorldMap map, Vector2Int p)
    {
        int minX = map.Origin.x;
        int minY = map.Origin.y;
        int maxX = minX + map.Size - 1;
        int maxY = minY + map.Size - 1;
        return new Vector2Int(Mathf.Clamp(p.x, minX, maxX), Mathf.Clamp(p.y, minY, maxY));
    }

    public void SetTool(DesignationTool tool)
    {
        if (tool == null || active == tool)
        {
            ExitMode();
            return;
        }

        if (placement != null && placement.IsPlacing) placement.StopPlacing();
        active = tool;
        EndDrag();
    }

    public void Deactivate() => ExitMode();
}
