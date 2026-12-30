using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ResourceDesignationBar : MonoBehaviour
{
    [Header("Внешний вид")]
    [SerializeField] private Font font;
    [SerializeField] private int sortingOrder = 48;
    [SerializeField] private float bottomMargin = 14f;
    [SerializeField] private float toggleButtonWidth = 190f;
    [SerializeField] private float toggleButtonHeight = 42f;
    [SerializeField] private float barHeight = 56f;

    [Header("Цвета")]
    [SerializeField] private Color toggleColor = new Color(0.28f, 0.42f, 0.58f, 1f);
    [SerializeField] private Color activeToolColor = new Color(0.82f, 0.62f, 0.22f, 1f);
    [SerializeField] private Color idleToolColor = new Color(0.32f, 0.36f, 0.44f, 1f);
    [SerializeField] private Color modeAssignColor = new Color(0.25f, 0.56f, 0.36f, 1f);
    [SerializeField] private Color modeRemoveColor = new Color(0.68f, 0.26f, 0.26f, 1f);

    private AreaSelector selector;
    private PlacementSystem placement;

    private GameObject menuPanel;
    private Button modeButton;
    private Image modeButtonImage;
    private Text modeButtonLabel;
    private readonly List<(AreaSelector.DesignationTool tool, Button btn, Image img, Text label)> toolButtons = new();
    private readonly List<int> shownCounts = new();
    private float nextCountRefresh;
    private bool isOpen;
    private AreaSelector.DesignationTool cachedTool;
    private bool cachedRemove;
    private bool cachedOpen;

    private void Awake()
    {
        ResolveRefs();
        BuildUi();
        SetMenuOpen(false);
    }

    private void ResolveRefs()
    {
        if (selector == null) selector = FindAnyObjectByType<AreaSelector>();
        if (placement == null) placement = FindAnyObjectByType<PlacementSystem>();
    }

    private void Update()
    {
        ResolveRefs();

        if (ColonyHud.IsModalOpen || BuildingInteractionUI.IsAnyOpen)
        {
            if (isOpen) SetMenuOpen(false);
            return;
        }

        // Панель инструментов и панель стройки занимают одно место
        if (placement != null && placement.IsPlacing)
        {
            if (isOpen) SetMenuOpen(false);
            return;
        }

        if (selector == null) return;

        // Инструмент могли включить горячей клавишей
        if (selector.IsModeActive && !isOpen) SetMenuOpen(true);
        if (isOpen) RefreshCounts();

        var active = selector.ActiveTool;
        bool remove = selector.RemoveMode;
        if (active != cachedTool || remove != cachedRemove || isOpen != cachedOpen)
            RefreshVisuals();
    }

    private void SetMenuOpen(bool open)
    {
        isOpen = open;
        if (menuPanel != null) menuPanel.SetActive(open);

        if (!open && selector != null && selector.IsModeActive)
            selector.Deactivate();

        RefreshVisuals();
    }

    private void RefreshCounts()
    {
        if (Time.unscaledTime < nextCountRefresh || JobBoard.Instance == null) return;
        nextCountRefresh = Time.unscaledTime + 0.3f;

        for (int i = 0; i < toolButtons.Count; i++)
        {
            var item = toolButtons[i];
            if (item.tool.uproot) continue;
            int count = JobBoard.Instance.CountBySkill(item.tool.skill);
            if (count == shownCounts[i]) continue;

            shownCounts[i] = count;
            item.label.text = count > 0
                ? $"{item.tool.label} [{item.tool.key}] · {count}"
                : $"{item.tool.label} [{item.tool.key}]";
        }
    }

    private void ClearAllMarks()
    {
        if (JobBoard.Instance == null) return;
        int removed = JobBoard.Instance.CancelAll();
        ScreenLog.Info($"Снято меток: {removed}");
        nextCountRefresh = 0f;
    }

    private void ToggleMode()
    {
        if (selector == null) return;
        selector.RemoveMode = !selector.RemoveMode;
        RefreshVisuals();
    }

    private void RefreshVisuals()
    {
        if (selector == null) return;

        cachedOpen = isOpen;
        cachedTool = selector.ActiveTool;
        cachedRemove = selector.RemoveMode;

        for (int i = 0; i < toolButtons.Count; i++)
        {
            var item = toolButtons[i];
            bool selected = isOpen && cachedTool == item.tool;
            PixelUiStyle.ApplyButton(item.img, item.btn, selected ? activeToolColor : idleToolColor);
        }

        if (modeButtonImage != null && modeButtonLabel != null)
        {
            modeButtonLabel.text = cachedRemove ? "Режим: Снимать" : "Режим: Выделять";
            PixelUiStyle.ApplyButton(modeButtonImage, modeButton, cachedRemove ? modeRemoveColor : modeAssignColor);
        }
    }

    private void BuildUi()
    {
        var canvasGo = new GameObject("DesignationBarCanvas");
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        Font usedFont = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var toggleGo = new GameObject("ToggleDesignationBtn", typeof(RectTransform), typeof(Image), typeof(Button));
        toggleGo.transform.SetParent(canvasGo.transform, false);
        var toggleRt = (RectTransform)toggleGo.transform;
        toggleRt.anchorMin = toggleRt.anchorMax = toggleRt.pivot = new Vector2(0.5f, 0f);
        toggleRt.anchoredPosition = new Vector2(-560f, bottomMargin);
        toggleRt.sizeDelta = new Vector2(toggleButtonWidth, toggleButtonHeight);

        var toggleImg = toggleGo.GetComponent<Image>();
        var toggleBtn = toggleGo.GetComponent<Button>();
        toggleBtn.targetGraphic = toggleImg;
        PixelUiStyle.ApplyButton(toggleImg, toggleBtn, toggleColor);
        toggleBtn.onClick.AddListener(() => SetMenuOpen(!isOpen));
        CreateLabel(toggleGo.transform, usedFont, "Выделение ресурсов", 17);

        menuPanel = new GameObject("DesignationMenuPanel", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        menuPanel.transform.SetParent(canvasGo.transform, false);
        var panelRt = (RectTransform)menuPanel.transform;
        panelRt.anchorMin = panelRt.anchorMax = panelRt.pivot = new Vector2(0.5f, 0f);
        panelRt.anchoredPosition = new Vector2(0f, bottomMargin + toggleButtonHeight + 8f);
        panelRt.sizeDelta = new Vector2(0f, barHeight);
        PixelUiStyle.ApplyPanel(menuPanel.GetComponent<Image>());

        var layout = menuPanel.GetComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(10, 10, 8, 8);
        layout.spacing = 8f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = true;

        var fitter = menuPanel.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

        if (selector != null && selector.Tools != null)
        {
            foreach (var tool in selector.Tools)
            {
                if (tool == null) continue;
                var captured = tool;
                var (btn, img, label) = CreateBarButton(menuPanel.transform, usedFont, $"{tool.label} [{tool.key}]", 190f, idleToolColor, () =>
                {
                    selector.SetTool(captured);
                    RefreshVisuals();
                });
                toolButtons.Add((captured, btn, img, label));
                shownCounts.Add(0);
            }
        }

        var (mBtn, mImg, mLbl) = CreateBarButton(menuPanel.transform, usedFont, "Режим: Выделять", 185f, modeAssignColor, ToggleMode);
        modeButton = mBtn;
        modeButtonImage = mImg;
        modeButtonLabel = mLbl;

        CreateBarButton(menuPanel.transform, usedFont, "Снять все", 130f, modeRemoveColor, ClearAllMarks);

        CreateBarButton(menuPanel.transform, usedFont, "Закрыть", 110f, new Color(0.55f, 0.25f, 0.25f, 1f), () => SetMenuOpen(false));
    }

    private static (Button btn, Image img, Text lbl) CreateBarButton(
        Transform parent, Font usedFont, string text, float width, Color color, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject("Btn_" + text, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(parent, false);

        var le = go.GetComponent<LayoutElement>();
        le.minWidth = width;
        le.preferredWidth = width;
        le.flexibleHeight = 1f;

        var img = go.GetComponent<Image>();
        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        PixelUiStyle.ApplyButton(img, btn, color);
        btn.onClick.AddListener(onClick);

        Text lbl = CreateLabel(go.transform, usedFont, text, 16);
        return (btn, img, lbl);
    }

    private static Text CreateLabel(Transform parent, Font usedFont, string text, int fontSize)
    {
        var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(8f, 2f);
        rt.offsetMax = new Vector2(-8f, -2f);

        var t = go.GetComponent<Text>();
        t.font = usedFont;
        t.fontSize = fontSize;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        t.raycastTarget = false;
        t.text = text;
        return t;
    }
}