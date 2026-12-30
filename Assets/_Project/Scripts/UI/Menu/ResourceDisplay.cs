using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ResourceDisplay : MonoBehaviour
{
    [Serializable]
    public struct IconOverride
    {
        public ResourceType type;
        public Sprite icon;
    }

    [Header("Управление")]
    [SerializeField] private KeyCode toggleKey = KeyCode.Tab;
    [SerializeField] private bool startHidden = true;

    [Header("Оформление")]
    [SerializeField] private bool usePixelFrame = true;
    [SerializeField] private Vector2 panelOffset = new Vector2(16f, -16f);
    [SerializeField] private float minPanelWidth = 235f;
    [SerializeField] private TMP_FontAsset fontAsset;
    [SerializeField] private IconOverride[] iconOverrides;

    [Header("Защита от наезда на TopPanel")]
    [SerializeField] private float topPanelReserveHeight = 196f;
    [SerializeField] private float topPanelReserveWidth = 860f;
    [SerializeField] private float horizontalGap = 24f;

    private sealed class RowView
    {
        public Image icon;
        public TMP_Text nameText;
        public TMP_Text valueText;
        public Image divider;
    }

    private RectTransform rootRect;
    private readonly Dictionary<ResourceType, RowView> rows = new();
    private readonly Dictionary<ResourceType, Sprite> overrideMap = new();
    private bool isOpen;

    private void Awake()
    {
        overrideMap.Clear();
        if (iconOverrides != null)
        {
            foreach (var o in iconOverrides)
                if (o.icon != null) overrideMap[o.type] = o.icon;
        }

        BuildUI();
        SetVisible(!startHidden);
    }

    private void OnEnable()
    {
        ResourceService.OnChanged += OnResourcesChanged;
        if (isOpen) Refresh();
    }

    private void OnDisable()
    {
        ResourceService.OnChanged -= OnResourcesChanged;
    }

    private void Update()
    {
        if (!UiGate.Blocked && Input.GetKeyDown(toggleKey))
            SetVisible(!isOpen);
    }

    private void OnResourcesChanged()
    {
        if (isOpen) Refresh();
    }

    private void BuildUI()
    {
        if (rootRect != null) return;

        var rootGo = new GameObject(
            "ResourcesPixelPanel",
            typeof(RectTransform),
            typeof(Image),
            typeof(VerticalLayoutGroup),
            typeof(ContentSizeFitter)
        );
        rootGo.transform.SetParent(transform, false);

        rootRect = (RectTransform)rootGo.transform;
        rootRect.anchorMin = new Vector2(0f, 1f);
        rootRect.anchorMax = new Vector2(0f, 1f);
        rootRect.pivot = new Vector2(0f, 1f);
        rootRect.anchoredPosition = panelOffset;
        rootRect.sizeDelta = new Vector2(minPanelWidth, 0f);

        var frameImage = rootGo.GetComponent<Image>();
        if (usePixelFrame) PixelUiStyle.ApplyPanel(frameImage);
        else frameImage.color = new Color(0f, 0f, 0f, 0.72f);
        frameImage.raycastTarget = false;

        var layout = rootGo.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(14, 14, 12, 12);
        layout.spacing = 5f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        var fitter = rootGo.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Заголовок
        var header = CreateTmp("Header", rootRect, 16, FontStyles.Bold, new Color(1f, 0.85f, 0.48f, 1f));
        header.text = "СКЛАД";
        header.characterSpacing = 2f;

        var values = (ResourceType[])Enum.GetValues(typeof(ResourceType));
        for (int i = 0; i < values.Length; i++)
        {
            ResourceType type = values[i];

            var rowGo = new GameObject("Row_" + type, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            rowGo.transform.SetParent(rootRect, false);

            var le = rowGo.GetComponent<LayoutElement>();
            le.minHeight = 28f;
            le.preferredHeight = 28f;

            var hl = rowGo.GetComponent<HorizontalLayoutGroup>();
            hl.spacing = 8f;
            hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = false;

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            iconGo.transform.SetParent(rowGo.transform, false);
            var iconLe = iconGo.GetComponent<LayoutElement>();
            iconLe.minWidth = 22f;
            iconLe.preferredWidth = 22f;
            iconLe.flexibleWidth = 0f;
            iconLe.minHeight = 22f;
            iconLe.preferredHeight = 22f;

            var iconImg = iconGo.GetComponent<Image>();
            iconImg.sprite = overrideMap.TryGetValue(type, out Sprite ov) ? ov : PixelUiStyle.GetResourceIcon(type);
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            var nameTmp = CreateTmp("Name", rowGo.transform, 17, FontStyles.Normal, new Color(0.90f, 0.88f, 0.84f, 1f));
            nameTmp.text = type.DisplayName();
            var nameLe = nameTmp.gameObject.AddComponent<LayoutElement>();
            nameLe.minWidth = 60f;
            nameLe.flexibleWidth = 1f;

            var valTmp = CreateTmp("Value", rowGo.transform, 18, FontStyles.Bold, Color.white);
            valTmp.alignment = TextAlignmentOptions.MidlineRight;
            var valLe = valTmp.gameObject.AddComponent<LayoutElement>();
            valLe.minWidth = 66f;
            valLe.preferredWidth = 74f;
            valLe.flexibleWidth = 0f;

            rows[type] = new RowView { icon = iconImg, nameText = nameTmp, valueText = valTmp };

            if (i < values.Length - 1)
            {
                var divGo = new GameObject("Divider", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                divGo.transform.SetParent(rootRect, false);
                var divLe = divGo.GetComponent<LayoutElement>();
                divLe.minHeight = 2f;
                divLe.preferredHeight = 2f;
                var divImg = divGo.GetComponent<Image>();
                divImg.color = new Color(0.45f, 0.40f, 0.33f, 0.35f);
                divImg.raycastTarget = false;
                rows[type].divider = divImg;
            }
        }
    }

    private TMP_Text CreateTmp(string name, Transform parent, float size, FontStyles style, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        if (fontAsset != null) tmp.font = fontAsset;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        tmp.raycastTarget = false;
        return tmp;
    }

    public void SetVisible(bool visible)
    {
        isOpen = visible;
        if (rootRect == null) return;
        rootRect.gameObject.SetActive(visible);
        if (visible)
        {
            Refresh();
            UpdateLayoutPosition();
        }
    }

    private void Refresh()
    {
        foreach (var kv in rows)
        {
            int amount = ResourceService.Get(kv.Key);
            kv.Value.valueText.text = FormatAmount(amount);

            bool empty = amount <= 0;
            kv.Value.nameText.color = empty ? new Color(0.55f, 0.55f, 0.58f, 1f) : new Color(0.92f, 0.90f, 0.86f, 1f);
            kv.Value.valueText.color = empty ? new Color(0.55f, 0.55f, 0.58f, 1f) : AccentFor(kv.Key);
        }

        if (rootRect != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(rootRect);
    }

    private static string FormatAmount(int amount)
    {
        if (amount < 0) return "-" + FormatAmount(-amount);
        if (amount < 1000) return amount.ToString();
        if (amount < 100_000)
        {
            float k = amount / 1000f;
            return k >= 99.95f ? "100K" : $"{k:0.0}K";
        }
        if (amount < 1_000_000) return $"{amount / 1000}K";

        float m = amount / 1_000_000f;
        return $"{m:0.0}M";
    }

    private static Color AccentFor(ResourceType type) => type switch
    {
        ResourceType.Coins => new Color(1f, 0.84f, 0.35f, 1f),
        ResourceType.Wood => new Color(0.84f, 0.65f, 0.42f, 1f),
        ResourceType.Stone => new Color(0.76f, 0.82f, 0.90f, 1f),
        ResourceType.Food => new Color(1f, 0.56f, 0.52f, 1f),
        ResourceType.Wheat => new Color(0.96f, 0.86f, 0.46f, 1f),
        _ => Color.white
    };

    private void UpdateLayoutPosition()
    {
        if (rootRect == null) return;

        LayoutRebuilder.ForceRebuildLayoutImmediate(rootRect);

        float canvasWidth = rootRect.parent is RectTransform parentRt ? parentRt.rect.width : Screen.width;
        float panelWidth = Mathf.Max(minPanelWidth, rootRect.sizeDelta.x);
        float topPanelLeftEdge = canvasWidth * 0.5f - Mathf.Max(topPanelReserveWidth, ColonyHud.TopWidth + 20f) * 0.5f;
        float panelRightEdge = panelOffset.x + panelWidth + horizontalGap;

        bool overlapsTop = panelRightEdge > topPanelLeftEdge;
        float y = overlapsTop ? -Mathf.Max(topPanelReserveHeight, ColonyHud.TopPanelHeight + 20f) : panelOffset.y;
        rootRect.anchoredPosition = new Vector2(panelOffset.x, y);
    }
}