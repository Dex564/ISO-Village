using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ResourceDisplay : MonoBehaviour
{
    [Header("Управление")]
    [SerializeField] private KeyCode toggleKey = KeyCode.Tab;
    [SerializeField] private bool startHidden = true;

    [Header("Пиксельная рамка")]
    [SerializeField] private bool usePixelFrame = true;
    [SerializeField] private Vector2 panelOffset = new Vector2(16f, -16f);
    [SerializeField] private float minPanelWidth = 200f;

    private readonly StringBuilder _sb = new StringBuilder(64);

    private RectTransform rootRect;
    private Image frameImage;
    private VerticalLayoutGroup layout;
    private ContentSizeFitter fitter;
    private TMP_Text label;

    private bool isOpen;

    private void Awake()
    {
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
        if (Input.GetKeyDown(toggleKey))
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

        frameImage = rootGo.GetComponent<Image>();
        if (usePixelFrame)
            PixelUiStyle.ApplyPanel(frameImage);
        else
            frameImage.color = new Color(0f, 0f, 0f, 0.6f);
        frameImage.raycastTarget = false;

        layout = rootGo.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(22, 22, 18, 18);
        layout.spacing = 4f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        fitter = rootGo.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var textGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(rootRect, false);

        label = textGo.GetComponent<TextMeshProUGUI>();
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        label.color = new Color(0.92f, 0.92f, 0.92f);

        var le = textGo.AddComponent<LayoutElement>();
        le.minWidth = Mathf.Max(0f, minPanelWidth - layout.padding.horizontal);
    }

    public void SetVisible(bool visible)
    {
        isOpen = visible;
        if (rootRect == null) return;

        rootRect.gameObject.SetActive(visible);
        if (visible) Refresh();
    }

    private void Refresh()
    {
        if (label == null) return;

        _sb.Clear();

        foreach (ResourceType type in Enum.GetValues(typeof(ResourceType)))
        {
            _sb.Append(type.DisplayName())
               .Append(": ")
               .Append(ResourceService.Get(type))
               .Append('\n');
        }

        if (_sb.Length > 0) _sb.Length--;

        label.text = _sb.ToString();

        if (label.gameObject.activeInHierarchy)
            label.ForceMeshUpdate();

        if (rootRect != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(rootRect);
    }
}