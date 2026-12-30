using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ScreenLogPanel : MonoBehaviour
{
    [Header("Пиксельная рамка")]
    [SerializeField] private bool usePixelFrame = true;
    [SerializeField] private Vector2 panelOffset = new Vector2(-16f, -16f);
    [SerializeField] private float minPanelWidth = 320f;

    [Header("Поведение")]
    [SerializeField] private float messageLifetime = 2f;
    [SerializeField] private int maxMessages = 12;

    private RectTransform rootRect;
    private Image frameImage;
    private VerticalLayoutGroup layout;
    private ContentSizeFitter fitter;
    private readonly List<MessageEntry> entries = new List<MessageEntry>();
    private bool isVisible = false;

    private struct MessageEntry
    {
        public TMP_Text text;
        public float expires;
        public float lifetimeScale;
        public string message;
        public int repeats;
    }

    private void Awake()
    {
        BuildUI();
        SetVisible(false);
    }

    private void BuildUI()
    {
        if (rootRect != null) return;

        var rootGo = new GameObject(
            "ScreenLogPanel",
            typeof(RectTransform),
            typeof(Image),
            typeof(VerticalLayoutGroup),
            typeof(ContentSizeFitter)
        );
        rootGo.transform.SetParent(transform, false);

        rootRect = (RectTransform)rootGo.transform;
        rootRect.anchorMin = new Vector2(1f, 1f);
        rootRect.anchorMax = new Vector2(1f, 1f);
        rootRect.pivot = new Vector2(1f, 1f);
        rootRect.anchoredPosition = panelOffset;
        rootRect.sizeDelta = new Vector2(minPanelWidth, 0f);

        frameImage = rootGo.GetComponent<Image>();
        if (usePixelFrame)
        {
            PixelUiStyle.ApplyPanel(frameImage);
        }
        else
        {
            frameImage.color = new Color(0f, 0f, 0f, 0.6f);
        }
        frameImage.raycastTarget = false;

        layout = rootGo.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(18, 18, 14, 14);
        layout.spacing = 4f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        fitter = rootGo.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    public void AddMessage(string message, Color color) => AddMessage(message, color, 1f);

    public void AddMessage(string message, Color color, float lifetimeScale)
    {
        if (string.IsNullOrEmpty(message)) return;
        BuildUI();

        // Повтор последнего сообщения не занимает новую строку
        if (entries.Count > 0)
        {
            MessageEntry last = entries[entries.Count - 1];
            if (last.message == message && last.text != null)
            {
                last.repeats++;
                last.text.text = $"{message} ×{last.repeats}";
                last.expires = Time.unscaledTime + messageLifetime * last.lifetimeScale;
                entries[entries.Count - 1] = last;
                return;
            }
        }

        var textGo = new GameObject("Msg", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(rootRect, false);

        var tmp = textGo.GetComponent<TextMeshProUGUI>();
        tmp.text = message;
        tmp.color = color;
        tmp.fontSize = 22f;
        tmp.raycastTarget = false;

        var le = textGo.AddComponent<LayoutElement>();
        le.minWidth = Mathf.Max(0f, minPanelWidth - layout.padding.horizontal);
        le.preferredWidth = 420f;

        entries.Add(new MessageEntry
        {
            text = tmp,
            expires = Time.unscaledTime + messageLifetime * lifetimeScale,
            lifetimeScale = lifetimeScale,
            message = message,
            repeats = 1
        });

        while (entries.Count > maxMessages)
        {
            var old = entries[0];
            entries.RemoveAt(0);
            if (old.text != null) Destroy(old.text.gameObject);
        }

        SetVisible(true);
        LayoutRebuilder.ForceRebuildLayoutImmediate(rootRect);
    }

    private void Update()
    {
        if (entries.Count == 0)
        {
            if (isVisible) SetVisible(false);
            return;
        }

        if (messageLifetime <= 0f) return;

        float now = Time.unscaledTime;
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            if (now > entries[i].expires)
            {
                if (entries[i].text != null)
                    Destroy(entries[i].text.gameObject);
                entries.RemoveAt(i);
            }
        }

        if (entries.Count == 0)
            SetVisible(false);
    }

    private void SetVisible(bool visible)
    {
        isVisible = visible;
        if (rootRect != null)
            rootRect.gameObject.SetActive(visible);
    }
}