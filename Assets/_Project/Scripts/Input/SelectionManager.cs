using System;
using UnityEngine;

// Единственный обработчик ЛКМ по миру: житель → здание → пустое место
[DefaultExecutionOrder(-30)]
public class SelectionManager : MonoBehaviour
{
    public static SelectionManager Instance { get; private set; }

    [SerializeField] private Camera mainCamera;
    [SerializeField] private PlacementSystem placement;
    [SerializeField] private AreaSelector areaSelector;
    [SerializeField] private int selectMouseButton = 0;
    [Tooltip("Запас вокруг спрайта поселенца, в единицах мира (маленькие спрайты трудно выбирать)")]
    [SerializeField] private float clickPadding = 0.15f;
    [SerializeField] private KeyCode autoWorkKey = KeyCode.F;

    public Settler Selected { get; private set; }

    public event Action<Settler> OnSelectionChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (mainCamera == null) mainCamera = Camera.main;
    }

    private void Update()
    {
        // Выбранный житель мог уйти из поселения
        if (!ReferenceEquals(Selected, null) && Selected == null) Select(null);

        if (UiGate.Blocked) return;

        bool inMode = (placement != null && placement.IsPlacing) || (areaSelector != null && areaSelector.IsModeActive);

        if (Selected != null)
        {
            if (Input.GetKeyDown(autoWorkKey)) Selected.AutoWork = !Selected.AutoWork;

            if (!inMode && !BuildingInteractionUI.IsAnyOpen && Input.GetKeyDown(KeyCode.Escape) && UiGate.TryTakeEscape())
                Select(null);
        }

        if (inMode || !Input.GetMouseButtonDown(selectMouseButton)) return;
        if (UiGate.PointerOverUi || !UiGate.TryTakeLeftClick()) return;

        Vector3 mouse = mainCamera.ScreenToWorldPoint(Input.mousePosition);
        BuildingInteractionUI buildingUi = BuildingInteractionUI.Instance;

        // Житель нарисован поверх здания, поэтому он в приоритете
        Settler settler = FindSettlerAt(mouse);
        if (settler != null)
        {
            if (buildingUi != null) buildingUi.Close();
            Select(settler);
            return;
        }

        WorldMap map = WorldMap.Instance;
        Cell cell = map != null ? map.GetCell(map.WorldToCell(mouse)) : null;
        if (cell != null && cell.Occupant != null && cell.Occupant.TryGetComponent(out BuildingInteractable building))
        {
            if (buildingUi != null) buildingUi.Open(building);
            return;
        }

        if (buildingUi != null) buildingUi.Close();
        Select(null);
    }

    public void Select(Settler settler)
    {
        if (ReferenceEquals(settler, Selected)) return;

        if (Selected != null) Selected.SetSelected(false);
        Selected = settler;
        if (Selected != null) Selected.SetSelected(true);

        OnSelectionChanged?.Invoke(Selected);
    }

    private Settler FindSettlerAt(Vector3 world)
    {
        Settler best = null;
        float bestDistance = float.MaxValue;

        foreach (Settler s in Settler.All)
        {
            if (!s.ContainsPoint(world, clickPadding)) continue;

            float d = ((Vector2)s.transform.position - (Vector2)world).sqrMagnitude;
            if (d < bestDistance)
            {
                bestDistance = d;
                best = s;
            }
        }

        return best;
    }
}
