using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-50)]
public class PlacementSystem : MonoBehaviour
{
    private enum Block { None, Limit, Locked, Resources, Terrain, Spacing, Settler }

    [Header("Buildings")]
    [SerializeField] private int startIndex = 0;
    [SerializeField, Min(0)] private int minSpacingCells = 1;
    private BuildingData[] availableBuildings;

    [Header("References")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private Transform buildingsParent;
    [SerializeField] private BuildingSpawner buildingManager;
    [SerializeField] private BuildModeBar buildModeBar;

    [Header("Ghost")]
    [SerializeField, Range(0f, 1f)] private float ghostAlpha = 0.6f;
    [SerializeField] private Color validTint = Color.white;
    [SerializeField] private Color invalidTint = new Color(1f, 0.3f, 0.3f, 1f);

    [Header("Подсветка клеток")]
    [SerializeField] private Color validCells = new Color(0.3f, 1f, 0.4f, 0.45f);
    [SerializeField] private Color invalidCells = new Color(1f, 0.3f, 0.3f, 0.5f);

    [Header("Input")]
    [SerializeField] private KeyCode togglePlacementKey = KeyCode.B;
    [SerializeField] private KeyCode cancelKey = KeyCode.Escape;
    [SerializeField] private KeyCode cycleNextKey = KeyCode.E;
    [SerializeField] private KeyCode cyclePrevKey = KeyCode.Q;
    [SerializeField] private KeyCode flipKey = KeyCode.R;

    private bool isPlacing;
    private bool flipped;
    private int currentIndex;
    public bool IsPlacing => isPlacing;

    private GameObject ghost;
    private readonly List<SpriteRenderer> ghostRenderers = new List<SpriteRenderer>();
    private readonly List<Color> ghostBaseColors = new List<Color>();
    private bool? lastValid;

    private SelectionOverlay overlay;
    private Vector2Int shownOrigin;
    private Block shownBlock;
    private bool previewDirty = true;
    private float nextPreviewRefresh;
    private string hint = "";

    private BuildingData CurrentBuilding => availableBuildings[currentIndex];

    private void Awake()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        availableBuildings = buildingManager.availableBuildings;

        if (availableBuildings == null || availableBuildings.Length == 0)
        {
            Debug.LogWarning("PlacementSystem: не задан список зданий.");
            enabled = false;
            return;
        }

        currentIndex = Mathf.Clamp(startIndex, 0, availableBuildings.Length - 1);
        overlay = new GameObject("PlacementOverlay").AddComponent<SelectionOverlay>();
        overlay.transform.SetParent(transform, false);
    }

    private void OnDestroy() => Unsubscribe();

    private void Update()
    {
        if (ColonyHud.IsModalOpen)
        {
            if (isPlacing) StopPlacing();
            return;
        }
        if (UiGate.Blocked) return;

        if (Input.GetKeyDown(togglePlacementKey))
        {
            if (isPlacing) StopPlacing();
            else StartPlacing();
        }

        if (!isPlacing) return;

        bool overUi = UiGate.PointerOverUi;
        if ((Input.GetKeyDown(cancelKey) && UiGate.TryTakeEscape()) ||
            (Input.GetMouseButtonDown(1) && !overUi && UiGate.TryTakeRightClick()))
        {
            StopPlacing();
            return;
        }

        if (Input.GetKeyDown(cycleNextKey)) CycleBuilding(+1);
        if (Input.GetKeyDown(cyclePrevKey)) CycleBuilding(-1);

        if (Input.GetKeyDown(flipKey))
        {
            flipped = !flipped;
            ApplyFlip(ghost);
            previewDirty = true;
        }

        WorldMap map = WorldMap.Instance;
        if (ghost == null || map == null) return;

        Vector2Int footprint = GetFootprint();
        Vector2Int origin = GetOrigin(map);
        ghost.transform.position = GetCenter(map, origin, footprint);

        Block block = Evaluate(map, origin, footprint);
        SetGhostValid(block == Block.None);
        RefreshPreview(map, origin, footprint, block);
        ColonyHud.ShowCursorHint(overUi ? "" : hint);

        if (Input.GetMouseButtonDown(0) && !overUi && UiGate.TryTakeLeftClick())
        {
            if (block == Block.None) PlaceBuilding(map, origin, footprint);
            else ScreenLog.Info(Describe(block));
        }
    }

    private Block Evaluate(WorldMap map, Vector2Int origin, Vector2Int footprint)
    {
        SettlementProgression prog = SettlementProgression.Instance;
        if (prog != null && prog.IsBuildingLimitReached(CurrentBuilding)) return Block.Limit;
        if (prog != null && !prog.IsBuildingUnlocked(CurrentBuilding)) return Block.Locked;
        if (!HasEnoughResources(CurrentBuilding)) return Block.Resources;
        if (!map.CanPlace(origin, footprint)) return Block.Terrain;
        if (!HasEnoughSpacing(map, origin, footprint)) return Block.Spacing;
        return IsSettlerInArea(origin, footprint) ? Block.Settler : Block.None;
    }

    private string Describe(Block block)
    {
        switch (block)
        {
            case Block.Limit: return "Ратуша уже построена — в поселении может быть только одна.";
            case Block.Locked: return $"Здание «{CurrentBuilding.buildingName}» откроется на {CurrentBuilding.requiredTownHallLevel} уровне Ратуши.";
            case Block.Resources: return $"Не хватает ресурсов для постройки «{CurrentBuilding.buildingName}».";
            case Block.Terrain: return "Клетки заняты или за краем карты.";
            case Block.Spacing: return $"Нужен свободный зазор вокруг здания: {minSpacingCells} кл.";
            case Block.Settler: return "Здесь стоит поселенец — отведите его.";
            default: return "";
        }
    }

    // Подсказку и подсветку пересчитываем при смене клетки и изредка: это дорого для каждого кадра
    private void RefreshPreview(WorldMap map, Vector2Int origin, Vector2Int footprint, Block block)
    {
        if (!previewDirty && origin == shownOrigin && block == shownBlock && Time.unscaledTime < nextPreviewRefresh) return;

        previewDirty = false;
        shownOrigin = origin;
        shownBlock = block;
        nextPreviewRefresh = Time.unscaledTime + 0.5f;

        var target = CurrentBuilding.buildingPrefab.GetComponentInChildren<BuildingInteractable>();
        string bonus = PlacementBonus.Calculate(target, origin, footprint, ghost).Text;
        string reason = block == Block.None ? "" : $"<color=#FF7B6B>{Describe(block)}</color>";
        hint = bonus.Length > 0 && reason.Length > 0 ? bonus + "\n" + reason : bonus + reason;

        DrawCells(map, origin, footprint, block == Block.None);
    }

    private void DrawCells(WorldMap map, Vector2Int origin, Vector2Int footprint, bool valid)
    {
        overlay.Begin();
        int pad = minSpacingCells;
        for (int x = origin.x - pad; x < origin.x + footprint.x + pad; x++)
        {
            for (int y = origin.y - pad; y < origin.y + footprint.y + pad; y++)
            {
                var cell = new Vector2Int(x, y);
                bool inside = x >= origin.x && x < origin.x + footprint.x && y >= origin.y && y < origin.y + footprint.y;

                if (inside) overlay.Add(cell, valid ? validCells : invalidCells, true);
                else if (!map.CanPlace(cell, Vector2Int.one)) overlay.Add(cell, invalidCells, false);    // мешает зазору
            }
        }
        overlay.End();
    }

    // Иначе здание построится прямо на поселенце и он окажется замурован
    private static bool IsSettlerInArea(Vector2Int origin, Vector2Int footprint)
    {
        var area = new RectInt(origin, footprint);
        foreach (Settler s in Settler.All)
        {
            if (area.Contains(s.CellPos) || area.Contains(s.NextCell)) return true;
        }
        return false;
    }

    private static bool HasEnoughResources(BuildingData data)
    {
        if (data == null) return false;

        return ResourceService.Get(ResourceType.Coins) >= data.coins
            && ResourceService.Get(ResourceType.Wood) >= data.wood
            && ResourceService.Get(ResourceType.Stone) >= data.stone;
    }

    private bool HasEnoughSpacing(WorldMap map, Vector2Int origin, Vector2Int footprint)
    {
        if (minSpacingCells <= 0) return true;

        int startX = origin.x - minSpacingCells;
        int endX = origin.x + footprint.x + minSpacingCells;
        int startY = origin.y - minSpacingCells;
        int endY = origin.y + footprint.y + minSpacingCells;

        for (int x = startX; x < endX; x++)
        {
            for (int y = startY; y < endY; y++)
            {
                bool isInsideBuilding = x >= origin.x && x < origin.x + footprint.x &&
                                        y >= origin.y && y < origin.y + footprint.y;
                if (isInsideBuilding) continue;

                if (!map.CanPlace(new Vector2Int(x, y), Vector2Int.one))
                    return false;
            }
        }

        return true;
    }

    public void StartPlacing()
    {
        if (isPlacing) return;
        isPlacing = true;
        flipped = false;
        if (BuildingInteractionUI.Instance != null) BuildingInteractionUI.Instance.Close();
        BuildGhost();
        ShowBuildBar();

        ResourceService.OnChanged += UpdateBuildBar;
        if (SettlementProgression.Instance != null) SettlementProgression.Instance.OnProgressionChanged += UpdateBuildBar;
    }

    public void StopPlacing()
    {
        isPlacing = false;
        Unsubscribe();
        ColonyHud.ShowCursorHint("");
        DestroyGhost();
        if (overlay != null) overlay.Clear();
        if (buildModeBar != null) buildModeBar.Hide();
    }

    private void Unsubscribe()
    {
        ResourceService.OnChanged -= UpdateBuildBar;
        if (SettlementProgression.Instance != null) SettlementProgression.Instance.OnProgressionChanged -= UpdateBuildBar;
    }

    private void CycleBuilding(int delta)
    {
        currentIndex = (currentIndex + delta) % availableBuildings.Length;
        if (currentIndex < 0) currentIndex += availableBuildings.Length;

        if (isPlacing)
        {
            BuildGhost();
            UpdateBuildBar();
        }
    }

    private Vector2Int GetFootprint()
    {
        Vector2Int fp = CurrentBuilding.footprint;
        fp.x = Mathf.Max(1, fp.x);
        fp.y = Mathf.Max(1, fp.y);
        return flipped ? new Vector2Int(fp.y, fp.x) : fp;
    }

    private Vector2Int GetOrigin(WorldMap map)
    {
        Vector3 mouseWorld = mainCamera.ScreenToWorldPoint(Input.mousePosition);
        return map.WorldToCell(mouseWorld);
    }

    private static Vector3 GetCenter(WorldMap map, Vector2Int origin, Vector2Int footprint)
    {
        Vector3 a = map.CellToWorld(origin);
        Vector3 b = map.CellToWorld(origin + footprint - Vector2Int.one);
        return (a + b) * 0.5f;
    }

    private void PlaceBuilding(WorldMap map, Vector2Int origin, Vector2Int footprint)
    {
        BuildingData data = CurrentBuilding;

        bool bought = ResourceService.TrySpend(
            new(ResourceType.Coins, data.coins),
            new(ResourceType.Wood, data.wood),
            new(ResourceType.Stone, data.stone)
        );
        if (!bought) return;

        Vector3 center = GetCenter(map, origin, footprint);

        GameObject building = Instantiate(data.buildingPrefab, center, Quaternion.identity, buildingsParent);
        building.name = data.buildingNameID;
        ApplyFlip(building);

        map.Occupy(origin, footprint, building);
        building.GetComponentInChildren<BuildingInteractable>()?.Init(origin, footprint);

        buildingManager.RegisterPlaced(data, origin, footprint, flipped);
        previewDirty = true;

        var hall = building.GetComponentInChildren<TownHallBuilding>();
        if (hall != null)
        {
            SettlementProgression.Instance?.RegisterTownHall(hall);
            if (availableBuildings.Length > 1) CycleBuilding(+1);
            else StopPlacing();
        }
    }

    private void BuildGhost()
    {
        DestroyGhost();
        previewDirty = true;

        BuildingData data = CurrentBuilding;
        if (data == null || data.buildingPrefab == null)
        {
            Debug.LogWarning("PlacementSystem: у здания не задан buildingPrefab.");
            return;
        }

        ghost = Instantiate(data.buildingPrefab, buildingsParent);
        ghost.name = data.buildingNameID + "_Ghost";

        foreach (var mb in ghost.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(mb);
        foreach (var rb in ghost.GetComponentsInChildren<Rigidbody2D>(true)) Destroy(rb);
        foreach (var col in ghost.GetComponentsInChildren<Collider2D>(true)) Destroy(col);

        foreach (var sr in ghost.GetComponentsInChildren<SpriteRenderer>(true))
        {
            Color c = sr.color;
            c.a = ghostAlpha;
            sr.color = c;

            ghostRenderers.Add(sr);
            ghostBaseColors.Add(c);
        }

        ApplyFlip(ghost);
    }

    private void DestroyGhost()
    {
        if (ghost != null) Destroy(ghost);
        ghost = null;
        ghostRenderers.Clear();
        ghostBaseColors.Clear();
        lastValid = null;
    }

    private void ApplyFlip(GameObject go)
    {
        if (go == null) return;

        Vector3 scale = CurrentBuilding.buildingPrefab.transform.localScale;
        scale.x = Mathf.Abs(scale.x) * (flipped ? -1f : 1f);
        go.transform.localScale = scale;
    }

    private void SetGhostValid(bool valid)
    {
        if (lastValid == valid) return;
        lastValid = valid;

        Color tint = valid ? validTint : invalidTint;

        for (int i = 0; i < ghostRenderers.Count; i++)
        {
            if (ghostRenderers[i] == null) continue;

            Color baseColor = ghostBaseColors[i];
            ghostRenderers[i].color = new Color(baseColor.r * tint.r, baseColor.g * tint.g, baseColor.b * tint.b, baseColor.a);
        }
    }

    private void ShowBuildBar()
    {
        if (buildModeBar == null || CurrentBuilding == null) return;
        GetBuildingUIInfo(CurrentBuilding, out string title, out string desc, out Sprite icon);
        buildModeBar.Show(title, desc, icon);
    }

    private void UpdateBuildBar()
    {
        if (buildModeBar == null || CurrentBuilding == null) return;
        GetBuildingUIInfo(CurrentBuilding, out string title, out string desc, out Sprite icon);
        buildModeBar.UpdateInfo(title, desc, icon);
    }

    private static string Price(ResourceType type, int amount)
    {
        string text = $"{type.DisplayName()} {amount}";
        return ResourceService.Get(type) >= amount ? text : $"<color=#FF7B6B>{text}</color>";
    }

    private static void GetBuildingUIInfo(BuildingData data, out string title, out string desc, out Sprite icon)
    {
        title = !string.IsNullOrEmpty(data.displayName) ? data.displayName : data.buildingName;

        // Цена нужна всегда, даже когда у здания есть описание
        desc = $"{Price(ResourceType.Coins, data.coins)}  •  {Price(ResourceType.Wood, data.wood)}  •  {Price(ResourceType.Stone, data.stone)}";

        SettlementProgression prog = SettlementProgression.Instance;
        if (prog != null && prog.IsBuildingLimitReached(data)) desc += "  •  <color=#FFD27D>уже построена</color>";
        else if (prog != null && !prog.IsBuildingUnlocked(data))
            desc += $"  •  <color=#FFD27D>с {data.requiredTownHallLevel} уровня Ратуши</color>";

        if (!string.IsNullOrEmpty(data.description)) desc += "\n" + data.description;

        icon = data.icon;
        if (icon == null && data.buildingPrefab != null)
        {
            var sr = data.buildingPrefab.GetComponentInChildren<SpriteRenderer>();
            if (sr != null) icon = sr.sprite;
        }
    }
}
