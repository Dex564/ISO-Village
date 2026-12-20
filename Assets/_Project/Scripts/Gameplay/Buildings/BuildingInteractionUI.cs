using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.Events;

public class BuildingInteractionUI : MonoBehaviour
{
    [Header("Ссылки")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private PlacementSystem placement;
    [SerializeField] private AreaSelector areaSelector;
    [SerializeField] private Font font;

    [Header("Размеры интерфейса")]
    [SerializeField] private Vector2 panelSize = new Vector2(620f, 740f);
    [SerializeField] private float maxButtonHeight = 48f;
    [SerializeField] private float minButtonHeight = 28f;
    [SerializeField] private float maxButtonSpacing = 8f;
    [SerializeField] private float minButtonSpacing = 4f;

    private GameObject panelRoot;
    private Text titleText;
    private Text statusText;
    private ScrollRect scrollRect;
    private RectTransform buttonsContainer;
    private VerticalLayoutGroup buttonsLayout;
    private BuildingInteractable selectedBuilding;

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
        panelRoot.SetActive(true);
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)panelRoot.transform);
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
        statusText.text = selectedBuilding.GetStatusText();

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

        CalculateButtonLayout(actions.Count, out float btnHeight, out float spacing, out int fontSize);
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

        LayoutRebuilder.ForceRebuildLayoutImmediate(buttonsContainer);

        if (resetScroll && scrollRect != null)
            scrollRect.verticalNormalizedPosition = 1f;
    }

    private void CalculateButtonLayout(int count, out float height, out float spacing, out int fontSize)
    {
        if (count <= 1)
        {
            height = maxButtonHeight;
            spacing = maxButtonSpacing;
            fontSize = 20;
            return;
        }

        float viewportHeight = scrollRect != null && scrollRect.viewport != null
            ? scrollRect.viewport.rect.height
            : panelSize.y - 290f;

        if (viewportHeight <= 10f)
            viewportHeight = Mathf.Max(200f, panelSize.y - 290f);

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

        var rect = (RectTransform)panelRoot.transform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = panelSize;

        var panelImg = panelRoot.GetComponent<Image>();
        PixelUiStyle.ApplyPanel(panelImg);
        panelImg.raycastTarget = true;

        var layout = panelRoot.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(28, 28, 26, 26);
        layout.spacing = 12f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        Font usedFont = GetFont();

        titleText = CreateText(panelRoot.transform, usedFont, 30, FontStyle.Bold, 44f, TextAnchor.MiddleLeft);
        statusText = CreateText(panelRoot.transform, usedFont, 20, FontStyle.Normal, 115f, TextAnchor.UpperLeft);

        // Утопленная пиксельная область прокрутки для списка кнопок
        var scrollGo = new GameObject("ButtonsScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect), typeof(LayoutElement));
        scrollGo.transform.SetParent(panelRoot.transform, false);

        var scrollImg = scrollGo.GetComponent<Image>();
        PixelUiStyle.ApplyInset(scrollImg);
        scrollImg.raycastTarget = true;

        var scrollLe = scrollGo.GetComponent<LayoutElement>();
        scrollLe.minHeight = 200f;
        scrollLe.flexibleHeight = 1f;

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

        // Закреплённая нижняя пиксельная кнопка "Закрыть"
        CreateButton(
            panelRoot.transform,
            "Закрыть",
            Close,
            46f,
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