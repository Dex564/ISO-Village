using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.Events;

public class BuildingInteractionUI : MonoBehaviour
{
    private static BuildingInteractionUI instance;

    public bool IsOpen => panelRoot != null && panelRoot.activeSelf;
    public static bool IsAnyOpen => instance != null && instance.IsOpen;

    [Header("Ссылки")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private PlacementSystem placement;
    [SerializeField] private AreaSelector areaSelector;
    [SerializeField] private Font font;

    [Header("Размеры интерфейса")]
    [Tooltip("X — ширина окна, Y — максимальная высота (при большом числе кнопок включится скролл).")]
    [SerializeField] private Vector2 panelSize = new Vector2(620f, 740f);
    [SerializeField] private float maxButtonHeight = 48f;
    [SerializeField] private float minButtonHeight = 28f;
    [SerializeField] private float maxButtonSpacing = 8f;
    [SerializeField] private float minButtonSpacing = 4f;

    private const float TitleHeight = 44f;
    private const float CloseButtonHeight = 46f;

    private GameObject panelRoot;
    private RectTransform panelRect;
    private VerticalLayoutGroup panelLayout;
    private Text titleText;
    private Text statusText;
    private LayoutElement statusLayout;
    private GameObject scrollGo;
    private LayoutElement scrollLayout;
    private ScrollRect scrollRect;
    private RectTransform buttonsContainer;
    private VerticalLayoutGroup buttonsLayout;
    private BuildingInteractable selectedBuilding;
    private bool confirmDemolish;

    private readonly struct ActionEntry
    {
        public readonly string Label;
        public readonly UnityAction OnClick;
        public readonly bool Interactable;

        public ActionEntry(string label, UnityAction onClick, bool interactable = true)
        {
            Label = label;
            OnClick = onClick;
            Interactable = interactable;
        }
    }

    private void Awake()
    {
        instance = this;
        if (mainCamera == null) mainCamera = Camera.main;
        BuildUi();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Update()
    {
        if (GamePause.IsPaused) return;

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

        if (panelRoot.activeSelf)
        {
            if (selectedBuilding == null)
            {
                Close();
                return;
            }

            statusText.text = selectedBuilding.GetStatusText();
        }
    }

    public void Open(BuildingInteractable building)
    {
        selectedBuilding = building;
        confirmDemolish = false;
        panelRoot.SetActive(true);
        RebuildActions(resetScroll: true);
    }

    public void Close()
    {
        selectedBuilding = null;
        panelRoot.SetActive(false);
    }

    private void RebuildActions(bool resetScroll = false)
    {
        for (int i = buttonsContainer.childCount - 1; i >= 0; i--)
        {
            Transform child = buttonsContainer.GetChild(i);
            child.SetParent(null, false);
            Destroy(child.gameObject);
        }

        if (selectedBuilding == null) return;

        titleText.text = selectedBuilding.BuildingTitle;
        string status = selectedBuilding.GetStatusText();
        statusText.text = status;

        float statusHeight = CalculateStatusHeight(status);
        statusLayout.minHeight = statusHeight;
        statusLayout.preferredHeight = statusHeight;

        var actions = new List<ActionEntry>();

        if (selectedBuilding is TownHallBuilding)
        {
            var prog = SettlementProgression.Instance;
            if (prog != null && prog.GetNextUpgradeCost() != null)
            {
                actions.Add(new ActionEntry("Улучшить поселение", () =>
                {
                    if (prog.TryUpgradeTownHall()) RebuildActions();
                }));
            }
        }

        if (selectedBuilding is TavernBuilding tavern && tavern.HireOptions != null)
        {
            for (int i = 0; i < tavern.HireOptions.Length; i++)
            {
                int index = i;
                HireOption option = tavern.HireOptions[index];
                bool canHire = tavern.CanHire(index, out _);

                actions.Add(new ActionEntry(option.title, () =>
                {
                    if (tavern.TryHireSettler(index)) RebuildActions();
                }, canHire));
            }
        }

        if (selectedBuilding.CanAssignWorker)
        {
            if (selectedBuilding.AssignedWorker != null)
            {
                actions.Add(new ActionEntry($"Снять рабочего ({selectedBuilding.AssignedWorker.DisplayName})", () =>
                {
                    selectedBuilding.UnassignWorker();
                    RebuildActions();
                }));
            }

            foreach (Settler s in Settler.All)
            {
                if (s == null || s == selectedBuilding.AssignedWorker) continue;
                int lvl = s.Skills.GetLevel(selectedBuilding.RequiredSkill);
                string label = $"Назначить: {s.DisplayName} (Навык ур. {lvl})";
                Settler capture = s;

                actions.Add(new ActionEntry(label, () =>
                {
                    selectedBuilding.AssignWorker(capture);
                    RebuildActions();
                }));
            }
        }

        // Снос — в два клика, чтобы не снести случайно
        actions.Add(new ActionEntry(confirmDemolish ? "Точно снести?" : "Снести (вернётся половина)", () =>
        {
            if (!confirmDemolish)
            {
                confirmDemolish = true;
                RebuildActions();
                return;
            }

            FindAnyObjectByType<BuildingSpawner>().Demolish(selectedBuilding);
            Close();
        }));

        if (actions.Count == 0)
        {
            scrollGo.SetActive(false);

            float totalHeight = panelLayout.padding.vertical
                + TitleHeight
                + statusHeight
                + CloseButtonHeight
                + panelLayout.spacing * 2f;

            panelRect.sizeDelta = new Vector2(panelSize.x, Mathf.Min(panelSize.y, totalHeight));
            LayoutRebuilder.ForceRebuildLayoutImmediate(panelRect);
            return;
        }

        scrollGo.SetActive(true);

        float chromeHeight = panelLayout.padding.vertical
            + TitleHeight
            + statusHeight
            + CloseButtonHeight
            + panelLayout.spacing * 3f;

        float maxScrollHeight = Mathf.Max(120f, panelSize.y - chromeHeight);

        CalculateButtonLayout(actions.Count, maxScrollHeight, out float btnHeight, out float spacing, out int fontSize);
        buttonsLayout.spacing = spacing;

        Color actionColor = new Color(0.32f, 0.48f, 0.65f, 1f);
        for (int i = 0; i < actions.Count; i++)
        {
            CreateButton(
                buttonsContainer,
                actions[i].Label,
                actions[i].OnClick,
                btnHeight,
                fontSize,
                actionColor,
                actions[i].Interactable
            );
        }

        float contentHeight = actions.Count * btnHeight
            + Mathf.Max(0, actions.Count - 1) * spacing
            + buttonsLayout.padding.vertical;

        float scrollHeight = Mathf.Min(contentHeight, maxScrollHeight);
        scrollLayout.minHeight = scrollHeight;
        scrollLayout.preferredHeight = scrollHeight;
        scrollLayout.flexibleHeight = 0f;

        scrollRect.vertical = contentHeight > scrollHeight + 1f;
        panelRect.sizeDelta = new Vector2(panelSize.x, Mathf.Min(panelSize.y, chromeHeight + scrollHeight));

        LayoutRebuilder.ForceRebuildLayoutImmediate(buttonsContainer);
        LayoutRebuilder.ForceRebuildLayoutImmediate(panelRect);

        if (resetScroll && scrollRect != null)
            scrollRect.verticalNormalizedPosition = 1f;
    }

    private float CalculateStatusHeight(string text)
    {
        float contentWidth = Mathf.Max(100f, panelSize.x - panelLayout.padding.horizontal);
        var settings = statusText.GetGenerationSettings(new Vector2(contentWidth, 0f));
        float ppu = Mathf.Max(0.01f, statusText.pixelsPerUnit);
        float preferred = statusText.cachedTextGeneratorForLayout.GetPreferredHeight(text ?? string.Empty, settings) / ppu;
        return Mathf.Clamp(preferred + 10f, 36f, 180f);
    }

    private void CalculateButtonLayout(int count, float viewportHeight, out float height, out float spacing, out int fontSize)
    {
        if (count <= 1)
        {
            height = maxButtonHeight;
            spacing = maxButtonSpacing;
            fontSize = 20;
            return;
        }

        float availableHeight = viewportHeight - buttonsLayout.padding.top - buttonsLayout.padding.bottom;
        float maxNeeded = count * maxButtonHeight + (count - 1) * maxButtonSpacing;

        if (maxNeeded <= availableHeight)
        {
            height = maxButtonHeight;
            spacing = maxButtonSpacing;
        }
        else
        {
            float rawHeight = (availableHeight - (count - 1) * minButtonSpacing) / count;
            height = Mathf.Clamp(rawHeight, minButtonHeight, maxButtonHeight);

            float t = Mathf.InverseLerp(minButtonHeight, maxButtonHeight, height);
            spacing = Mathf.Lerp(minButtonSpacing, maxButtonSpacing, t);

            float total = count * height + (count - 1) * spacing;
            if (total > availableHeight && height > minButtonHeight)
            {
                height = Mathf.Max(minButtonHeight, (availableHeight - (count - 1) * spacing) / count);
            }
        }

        fontSize = Mathf.Clamp(Mathf.RoundToInt(height * 0.44f), 14, 20);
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
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        panelRoot = new GameObject("BuildingPanel", typeof(RectTransform), typeof(Image));
        panelRoot.transform.SetParent(canvasGo.transform, false);

        panelRect = (RectTransform)panelRoot.transform;
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = panelSize;

        var panelImg = panelRoot.GetComponent<Image>();
        PixelUiStyle.ApplyPanel(panelImg);
        panelImg.raycastTarget = true;

        panelLayout = panelRoot.AddComponent<VerticalLayoutGroup>();
        panelLayout.padding = new RectOffset(28, 28, 26, 26);
        panelLayout.spacing = 12f;
        panelLayout.childControlWidth = true;
        panelLayout.childControlHeight = true;
        panelLayout.childForceExpandWidth = true;
        panelLayout.childForceExpandHeight = false;

        Font usedFont = GetFont();

        titleText = CreateText(panelRoot.transform, usedFont, 30, FontStyle.Bold, TitleHeight, TextAnchor.MiddleLeft);
        statusText = CreateText(panelRoot.transform, usedFont, 20, FontStyle.Normal, 60f, TextAnchor.UpperLeft);
        statusLayout = statusText.GetComponent<LayoutElement>();

        scrollGo = new GameObject("ButtonsScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect), typeof(LayoutElement));
        scrollGo.transform.SetParent(panelRoot.transform, false);

        var scrollImg = scrollGo.GetComponent<Image>();
        PixelUiStyle.ApplyInset(scrollImg);
        scrollImg.raycastTarget = true;

        scrollLayout = scrollGo.GetComponent<LayoutElement>();
        scrollLayout.minHeight = 68f;
        scrollLayout.preferredHeight = 68f;
        scrollLayout.flexibleHeight = 0f;

        var contentGo = new GameObject("ButtonsContent", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        contentGo.transform.SetParent(scrollGo.transform, false);

        buttonsContainer = (RectTransform)contentGo.transform;
        buttonsContainer.anchorMin = new Vector2(0f, 1f);
        buttonsContainer.anchorMax = new Vector2(1f, 1f);
        buttonsContainer.pivot = new Vector2(0.5f, 1f);
        buttonsContainer.anchoredPosition = Vector2.zero;
        buttonsContainer.sizeDelta = Vector2.zero;

        buttonsLayout = contentGo.GetComponent<VerticalLayoutGroup>();
        buttonsLayout.padding = new RectOffset(10, 10, 10, 10);
        buttonsLayout.spacing = maxButtonSpacing;
        buttonsLayout.childAlignment = TextAnchor.UpperCenter;
        buttonsLayout.childControlWidth = true;
        buttonsLayout.childControlHeight = true;
        buttonsLayout.childForceExpandWidth = true;
        buttonsLayout.childForceExpandHeight = false;

        var fitter = contentGo.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scrollRect = scrollGo.GetComponent<ScrollRect>();
        scrollRect.viewport = (RectTransform)scrollGo.transform;
        scrollRect.content = buttonsContainer;
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.scrollSensitivity = 35f;

        CreateButton(
            panelRoot.transform,
            "Закрыть",
            Close,
            CloseButtonHeight,
            20,
            new Color(0.62f, 0.28f, 0.28f, 1f)
        );

        panelRoot.SetActive(false);
    }

    private Font GetFont()
    {
        return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private Text CreateText(Transform parent, Font f, int size, FontStyle style, float height, TextAnchor alignment)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        ((RectTransform)go.transform).sizeDelta = new Vector2(0f, height);

        var le = go.GetComponent<LayoutElement>();
        le.minHeight = height;
        le.preferredHeight = height;
        le.flexibleHeight = 0f;

        var t = go.GetComponent<Text>();
        t.font = f;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = alignment;
        t.color = Color.white;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        return t;
    }

    private void CreateButton(
        Transform parent,
        string text,
        UnityAction onClick,
        float height,
        int fontSize,
        Color bgColor,
        bool interactable = true)
    {
        Font usedFont = GetFont();

        var btnGo = new GameObject("Btn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        btnGo.transform.SetParent(parent, false);
        ((RectTransform)btnGo.transform).sizeDelta = new Vector2(0f, height);

        var le = btnGo.GetComponent<LayoutElement>();
        le.minHeight = height;
        le.preferredHeight = height;
        le.flexibleHeight = 0f;

        var img = btnGo.GetComponent<Image>();
        img.raycastTarget = true;

        var btn = btnGo.GetComponent<Button>();
        btn.targetGraphic = img;
        btn.interactable = interactable;
        btn.onClick.AddListener(onClick);
        PixelUiStyle.ApplyButton(img, btn, bgColor);

        var txtGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
        txtGo.transform.SetParent(btnGo.transform, false);

        var r = (RectTransform)txtGo.transform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(12f, 2f);
        r.offsetMax = new Vector2(-12f, -2f);

        var t = txtGo.GetComponent<Text>();
        t.font = usedFont;
        t.fontSize = fontSize;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        t.raycastTarget = false;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = 11;
        t.resizeTextMaxSize = fontSize;
        t.text = text;
    }
}