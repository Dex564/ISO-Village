using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class BuildingInteractionUI : MonoBehaviour
{
    [SerializeField] private Camera mainCamera;
    [SerializeField] private PlacementSystem placement;
    [SerializeField] private AreaSelector areaSelector;
    [SerializeField] private Font font;

    private GameObject panelRoot;
    private Text titleText;
    private Text statusText;
    private Transform buttonsContainer;
    private BuildingInteractable selectedBuilding;

    private void Awake()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        BuildUi();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape) && panelRoot.activeSelf)
        {
            Close();
            return;
        }

        if (Input.GetMouseButtonDown(0))
        {
            if (placement != null && placement.IsPlacing) return;
            if (areaSelector != null && areaSelector.IsModeActive) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            WorldMap map = WorldMap.Instance;
            if (map == null || map.Size == 0) return;

            Vector2Int cellPos = map.WorldToCell(mainCamera.ScreenToWorldPoint(Input.mousePosition));
            Cell cell = map.GetCell(cellPos);

            if (cell != null && cell.Occupant != null)
            {
                var building = cell.Occupant.GetComponent<BuildingInteractable>();
                if (building != null)
                {
                    Open(building);
                    return;
                }
            }
        }

        if (panelRoot.activeSelf && selectedBuilding != null)
        {
            statusText.text = selectedBuilding.GetStatusText();
        }
    }

    public void Open(BuildingInteractable building)
    {
        selectedBuilding = building;
        panelRoot.SetActive(true);
        RebuildActions();
    }

    public void Close()
    {
        selectedBuilding = null;
        panelRoot.SetActive(false);
    }

    private void RebuildActions()
    {
        foreach (Transform child in buttonsContainer)
            Destroy(child.gameObject);

        if (selectedBuilding == null) return;

        titleText.text = selectedBuilding.BuildingTitle;
        statusText.text = selectedBuilding.GetStatusText();

        if (selectedBuilding is TownHallBuilding)
        {
            var prog = SettlementProgression.Instance;
            if (prog != null && prog.GetNextUpgradeCost() != null)
            {
                CreateButton("Улучшить поселение", () =>
                {
                    if (prog.TryUpgradeTownHall()) RebuildActions();
                });
            }
        }

        if (selectedBuilding is TavernBuilding tavern)
        {
            CreateButton("Нанять поселенца", () =>
            {
                if (tavern.TryHireSettler()) RebuildActions();
            });
        }

        if (selectedBuilding.CanAssignWorker)
        {
            if (selectedBuilding.AssignedWorker != null)
            {
                CreateButton($"Снять рабочего ({selectedBuilding.AssignedWorker.DisplayName})", () =>
                {
                    selectedBuilding.UnassignWorker();
                    RebuildActions();
                });
            }

            foreach (Settler s in Settler.All)
            {
                if (s == selectedBuilding.AssignedWorker) continue;
                int lvl = s.Skills.GetLevel(selectedBuilding.RequiredSkill);
                string label = $"Назначить: {s.DisplayName} (Навык ур. {lvl})";
                Settler capture = s;

                CreateButton(label, () =>
                {
                    selectedBuilding.AssignWorker(capture);
                    RebuildActions();
                });
            }
        }

        CreateButton("Закрыть", Close);
    }

    private void BuildUi()
    {
        var canvasGo = new GameObject("BuildingInteractionCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        canvasGo.AddComponent<GraphicRaycaster>();

        panelRoot = new GameObject("BuildingPanel", typeof(RectTransform), typeof(Image));
        panelRoot.transform.SetParent(canvasGo.transform, false);
        var rect = (RectTransform)panelRoot.transform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(420f, 500f);
        panelRoot.GetComponent<Image>().color = new Color(0.1f, 0.1f, 0.12f, 0.92f);

        var layout = panelRoot.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(20, 20, 20, 20);
        layout.spacing = 10f;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = true;

        Font usedFont = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        titleText = CreateText(panelRoot.transform, usedFont, 26, FontStyle.Bold, 36f);
        statusText = CreateText(panelRoot.transform, usedFont, 18, FontStyle.Normal, 90f);

        var listGo = new GameObject("Buttons", typeof(RectTransform), typeof(VerticalLayoutGroup));
        listGo.transform.SetParent(panelRoot.transform, false);
        var listLayout = listGo.GetComponent<VerticalLayoutGroup>();
        listLayout.spacing = 8f;
        listLayout.childControlHeight = false;
        listLayout.childForceExpandWidth = true;
        buttonsContainer = listGo.transform;

        panelRoot.SetActive(false);
    }

    private Text CreateText(Transform parent, Font f, int size, FontStyle style, float height)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        ((RectTransform)go.transform).sizeDelta = new Vector2(0f, height);
        var t = go.GetComponent<Text>();
        t.font = f;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = Color.white;
        return t;
    }

    private void CreateButton(string text, UnityEngine.Events.UnityAction onClick)
    {
        Font usedFont = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var btnGo = new GameObject("Btn", typeof(RectTransform), typeof(Image), typeof(Button));
        btnGo.transform.SetParent(buttonsContainer, false);
        ((RectTransform)btnGo.transform).sizeDelta = new Vector2(0f, 38f);
        btnGo.GetComponent<Image>().color = new Color(0.25f, 0.35f, 0.45f, 1f);

        var btn = btnGo.GetComponent<Button>();
        btn.onClick.AddListener(onClick);

        var txtGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
        txtGo.transform.SetParent(btnGo.transform, false);
        var r = (RectTransform)txtGo.transform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        var t = txtGo.GetComponent<Text>();
        t.font = usedFont;
        t.fontSize = 18;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        t.text = text;
    }
}