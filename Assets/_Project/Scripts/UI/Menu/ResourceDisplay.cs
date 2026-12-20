using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ResourceDisplay : MonoBehaviour
{
    [Header("Ссылки")]
    [SerializeField] private TMP_Text label;
    [SerializeField] private GameObject panelToToggle;

    [Header("Управление")]
    [SerializeField] private KeyCode toggleKey = KeyCode.Tab;
    [SerializeField] private bool startHidden = true;

    [Header("Пиксельная рамка")]
    [SerializeField] private bool usePixelFrame = true;
    [SerializeField] private Vector2 panelOffset = new Vector2(16f, -16f);
    [SerializeField] private float minPanelWidth = 200f;

    private readonly StringBuilder _sb = new StringBuilder(64);
    private GameObject targetRoot;
    private RectTransform targetRect;
    private CanvasGroup canvasGroup;
    private bool isOpen;

    private void Awake()
    {
        SetupFrame();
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
        {
            SetVisible(!isOpen);
        }
    }

    private void OnResourcesChanged()
    {
        if (isOpen) Refresh();
    }

    private void SetupFrame()
    {
        if (panelToToggle != null)
        {
            targetRoot = panelToToggle;
            targetRect = panelToToggle.GetComponent<RectTransform>();

            if (usePixelFrame)
            {
                var img = panelToToggle.GetComponent<Image>() ?? panelToToggle.AddComponent<Image>();
                PixelUiStyle.ApplyPanel(img);
            }
            return;
        }

        if (label == null) return;

        if (!usePixelFrame)
        {
            targetRoot = label.gameObject;
            targetRect = label.rectTransform;
            return;
        }

        RectTransform labelRect = label.rectTransform;
        Transform originalParent = labelRect.parent;
        int siblingIndex = labelRect.GetSiblingIndex();
        float width = minPanelWidth;

        var frameGo = new GameObject(
            "ResourcesPixelPanel",
            typeof(RectTransform),
            typeof(Image),
            typeof(VerticalLayoutGroup),
            typeof(ContentSizeFitter)
        );
        frameGo.transform.SetParent(originalParent, false);
        frameGo.transform.SetSiblingIndex(siblingIndex);

        // Жёсткая привязка к верхнему левому углу, чтобы панель росла только вниз
        var frameRect = (RectTransform)frameGo.transform;
        frameRect.anchorMin = new Vector2(0f, 1f);
        frameRect.anchorMax = new Vector2(0f, 1f);
        frameRect.pivot = new Vector2(0f, 1f);
        frameRect.anchoredPosition = panelOffset;
        frameRect.sizeDelta = new Vector2(width, 0f);

        var fitter = frameGo.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var imgFrame = frameGo.GetComponent<Image>();
        PixelUiStyle.ApplyPanel(imgFrame);
        imgFrame.raycastTarget = false;

        var layout = frameGo.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(22, 22, 18, 18);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        // Отключаем перенос строк, чтобы текст не ломался
        label.textWrappingMode = TextWrappingModes.NoWrap;

        // Сохраняем минимальную ширину панели с учётом отступов (22 + 22 = 44)
        var labelLayout = label.GetComponent<LayoutElement>() ?? label.gameObject.AddComponent<LayoutElement>();
        labelLayout.minWidth = Mathf.Max(0f, minPanelWidth - layout.padding.horizontal);

        labelRect.SetParent(frameGo.transform, false);

        targetRoot = frameGo;
        targetRect = frameRect;
    }

    public void SetVisible(bool visible)
    {
        isOpen = visible;
        if (targetRoot == null) return;

        if (transform.IsChildOf(targetRoot.transform))
        {
            if (canvasGroup == null)
                canvasGroup = targetRoot.GetComponent<CanvasGroup>() ?? targetRoot.AddComponent<CanvasGroup>();

            canvasGroup.alpha = visible ? 1f : 0f;
            canvasGroup.blocksRaycasts = visible;
            canvasGroup.interactable = visible;
        }
        else
        {
            targetRoot.SetActive(visible);
        }

        if (visible) Refresh();
    }

    private void Refresh()
    {
        if (label == null) return;

        _sb.Clear();

        foreach (ResourceType type in Enum.GetValues(typeof(ResourceType)))
        {
            _sb.Append(type)
               .Append(": ")
               .Append(ResourceService.Get(type))
               .Append('\n');
        }

        if (_sb.Length > 0) _sb.Length--;

        label.text = _sb.ToString();

        if (label.gameObject.activeInHierarchy)
            label.ForceMeshUpdate();

        if (targetRect != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(targetRect);
    }
}