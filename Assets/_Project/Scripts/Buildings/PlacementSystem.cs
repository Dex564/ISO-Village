using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

public class PlacementSystem : MonoBehaviour
{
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
    }

    private void Update()
    {
        if (GamePause.IsPaused) return;

        if (ColonyHud.IsModalOpen || BuildingInteractionUI.IsAnyOpen)
        {
            if (isPlacing) StopPlacing();
            return;
        }

        if (Input.GetKeyDown(cycleNextKey)) CycleBuilding(+1);
        if (Input.GetKeyDown(cyclePrevKey)) CycleBuilding(-1);

        if (Input.GetKeyDown(togglePlacementKey))
        {
            if (isPlacing) StopPlacing();
            else StartPlacing();
        }

        if (!isPlacing) return;

        if (Input.GetKeyDown(cancelKey))
        {
            StopPlacing();
            return;
        }

        if (Input.GetKeyDown(flipKey))
        {
            flipped = !flipped;
            ApplyFlip(ghost);
        }

        WorldMap map = WorldMap.Instance;
        if (ghost == null || map == null) return;

        Vector2Int footprint = GetFootprint();
        Vector2Int origin = GetOrigin(map, footprint);

        ghost.transform.position = GetCenter(map, origin, footprint);

        bool unlocked = SettlementProgression.Instance == null
                        || SettlementProgression.Instance.IsBuildingUnlocked(CurrentBuilding);
        bool limitReached = SettlementProgression.Instance != null
                            && SettlementProgression.Instance.IsBuildingLimitReached(CurrentBuilding);
        bool hasResources = HasEnoughResources(CurrentBuilding);
        bool settlerInTheWay = IsSettlerInArea(origin, footprint);
        bool canPlace = !settlerInTheWay
                        && unlocked
                        && !limitReached
                        && hasResources
                        && map.CanPlace(origin, footprint)
                        && HasEnoughSpacing(map, origin, footprint);
        SetGhostValid(canPlace);
        ColonyHud.ShowCursorHint(PlacementBonus.Calculate(
            CurrentBuilding.buildingPrefab.GetComponentInChildren<BuildingInteractable>(), origin, footprint, ghost).Text);

        bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        if (Input.GetMouseButtonDown(0) && !overUi)
        {
            if (limitReached)
            {
                ScreenLog.Info("Ратуша уже построена — в поселении может быть только одна.");
            }
            else if (!unlocked)
            {
                ScreenLog.Info($"Здание «{CurrentBuilding.buildingName}» откроется на {CurrentBuilding.requiredTownHallLevel} уровне Ратуши.");
            }
            else if (!hasResources)
            {
                ScreenLog.Info($"Не хватает ресурсов для постройки «{CurrentBuilding.buildingName}».");
            }
            else if (canPlace)
            {
                PlaceBuilding(map, origin, footprint);
            }
            else if (settlerInTheWay)
            {
                ScreenLog.Info("Здесь стоит поселенец — отведите его.");
            }
            else
            {
                ScreenLog.Info("Здесь нельзя строить.");
            }
        }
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

    private bool HasEnoughResources(BuildingData data)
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

                Vector2Int cell = new Vector2Int(x, y);
                if (!map.CanPlace(cell, Vector2Int.one))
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
        BuildGhost();
        ShowBuildBar();
    }

    public void StopPlacing()
    {
        isPlacing = false;
        ColonyHud.ShowCursorHint("");
        DestroyGhost();
        if (buildModeBar != null) buildModeBar.Hide();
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

    private Vector2Int GetOrigin(WorldMap map, Vector2Int footprint)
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

        ghostRenderers.Clear();
        ghostBaseColors.Clear();
        foreach (var sr in ghost.GetComponentsInChildren<SpriteRenderer>(true))
        {
            Color c = sr.color;
            c.a = ghostAlpha;
            sr.color = c;

            ghostRenderers.Add(sr);
            ghostBaseColors.Add(c);
        }

        lastValid = null;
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

    private static void GetBuildingUIInfo(BuildingData data, out string title, out string desc, out Sprite icon)
    {
        title = !string.IsNullOrEmpty(data.displayName) ? data.displayName : data.buildingName;
        desc = !string.IsNullOrEmpty(data.description) ? data.description : $"Монеты: {data.coins}  •  Дерево: {data.wood}  •  Камень: {data.stone}";

        icon = data.icon;
        if (icon == null && data.buildingPrefab != null)
        {
            var sr = data.buildingPrefab.GetComponentInChildren<SpriteRenderer>();
            if (sr != null) icon = sr.sprite;
        }
    }
}