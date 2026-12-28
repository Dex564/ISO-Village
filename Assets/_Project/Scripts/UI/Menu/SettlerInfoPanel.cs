using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class SettlerInfoPanel : MonoBehaviour
{
    [Header("Вид")]
    [SerializeField] private Vector2 panelSize = new Vector2(390f, 540f);
    [SerializeField] private float margin = 16f;
    [SerializeField] private int fontSize = 18;
    [SerializeField] private Font font;
    [SerializeField] private float refreshInterval = 0.2f;

    private GameObject panelRoot;
    private GameObject rosterPanel;
    private RectTransform rosterContent;
    private Text counterText;
    private Text headerText;
    private Text statusText;
    private Text speedText;
    private Text perksText;
    private RectTransform skillsContainer;

    private readonly List<(Image fill, Text label)> skillBars = new();
    private readonly Dictionary<ResourceNodeData, int> totals = new();
    private readonly System.Text.StringBuilder sb = new(512);

    private Settler shownFor;
    private float nextRefresh;
    private bool rosterOpen;

    private void Awake() => BuildUi();

    private void Update()
    {
        if (panelRoot == null || rosterPanel == null) return;
        Settler selected = SelectionManager.Instance != null ? SelectionManager.Instance.Selected : null;

        bool show = selected != null;
        if (panelRoot.activeSelf != show)
        {
            panelRoot.SetActive(show);
            if (!show) rosterOpen = false;
        }

        if (!show)
        {
            shownFor = null;
            return;
        }

        if (selected != shownFor)
        {
            shownFor = selected;
            nextRefresh = 0f;
            RebuildSkillBars(selected);
            if (rosterOpen) RebuildRoster();
        }

        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + refreshInterval;

        Refresh(selected);
    }

    private void CycleSettler(int delta)
    {
        if (panelRoot == null || rosterPanel == null) return;
        var list = Settler.All;
        if (list == null || list.Count == 0) return;

        int idx = shownFor != null ? list.IndexOf(shownFor) : 0;
        if (idx < 0) idx = 0;

        idx = (idx + delta) % list.Count;
        if (idx < 0) idx += list.Count;

        SelectionManager.Instance?.Select(list[idx]);
    }

    private void ToggleRoster()
    {
        rosterOpen = !rosterOpen;
        rosterPanel.SetActive(rosterOpen);
        if (rosterOpen) RebuildRoster();
    }

    private void RebuildRoster()
    {
        for (int i = rosterContent.childCount - 1; i >= 0; i--)
            Destroy(rosterContent.GetChild(i).gameObject);

        Font f = GetFont();
        var list = Settler.All;

        for (int i = 0; i < list.Count; i++)
        {
            Settler s = list[i];
            if (s == null) continue;

            var btnGo = new GameObject("SettlerBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGo.transform.SetParent(rosterContent, false);
            btnGo.GetComponent<LayoutElement>().preferredHeight = 42f;

            var img = btnGo.GetComponent<Image>();
            var btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = img;

            bool isCurrent = s == shownFor;
            PixelUiStyle.ApplyButton(img, btn, isCurrent ? new Color(0.78f, 0.58f, 0.22f, 1f) : new Color(0.28f, 0.34f, 0.44f, 1f));

            Settler capture = s;
            btn.onClick.AddListener(() =>
            {
                SelectionManager.Instance?.Select(capture);
                rosterOpen = false;
                rosterPanel.SetActive(false);
            });

            var lbl = CreateText(btnGo.transform, f, 15, FontStyle.Bold, TextAnchor.MiddleLeft);
            lbl.text = $"  {s.DisplayName}  <color=#D8D8D8>• {s.StatusText}</color>";
            Stretch((RectTransform)lbl.transform, 4f);
        }
    }

    private void RebuildSkillBars(Settler s)
    {
        for (int i = skillsContainer.childCount - 1; i >= 0; i--)
            Destroy(skillsContainer.GetChild(i).gameObject);
        skillBars.Clear();

        Font f = GetFont();
        foreach (SkillState st in s.Skills.All)
        {
            var row = new GameObject("SkillRow", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            row.transform.SetParent(skillsContainer, false);
            var rowLe = row.GetComponent<LayoutElement>();
            rowLe.minHeight = 32f;
            rowLe.preferredHeight = 32f;
            rowLe.flexibleHeight = 0f;
            PixelUiStyle.ApplyInset(row.GetComponent<Image>());

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(row.transform, false);
            var fillRt = (RectTransform)fillGo.transform;
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = new Vector2(0f, 1f);
            fillRt.offsetMin = new Vector2(2f, 2f);
            fillRt.offsetMax = new Vector2(0f, -2f);

            var fillImg = fillGo.GetComponent<Image>();
            fillImg.color = new Color(0.26f, 0.56f, 0.82f, 0.75f);
            fillImg.raycastTarget = false;

            var lbl = CreateText(row.transform, f, Mathf.Max(15, fontSize - 1), FontStyle.Bold, TextAnchor.MiddleLeft);
            lbl.rectTransform.anchorMin = Vector2.zero;
            lbl.rectTransform.anchorMax = Vector2.one;
            lbl.rectTransform.offsetMin = new Vector2(10f, 0f);
            lbl.rectTransform.offsetMax = new Vector2(-10f, 0f);
            lbl.verticalOverflow = VerticalWrapMode.Overflow;
            lbl.transform.SetAsLastSibling();

            var outline = lbl.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.03f, 0.03f, 0.05f, 0.98f);
            outline.effectDistance = new Vector2(1f, -1f);

            skillBars.Add((fillImg, lbl));
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(skillsContainer);
    }

    private void Refresh(Settler s)
    {
        var list = Settler.All;
        int idx = list.IndexOf(s);
        counterText.text = list.Count > 0 ? $"{Mathf.Max(1, idx + 1)} / {list.Count}" : "0 / 0";

        string raceName = s.Race != null ? s.Race.raceName : "Без расы";
        headerText.text = $"<b>{s.DisplayName}</b>  <color=#FFD27D>• {raceName}</color>";
        statusText.text = s.StatusText;

        var states = s.Skills.All;
        if (skillBars.Count != states.Count) RebuildSkillBars(s);

        for (int i = 0; i < states.Count; i++)
        {
            SkillState st = states[i];
            int max = Mathf.Max(1, s.GetMaxLevel(st.skill));
            var (fill, lbl) = skillBars[i];

            if (st.level >= max)
            {
                fill.rectTransform.anchorMax = new Vector2(1f, 1f);
                fill.color = new Color(0.86f, 0.66f, 0.22f, 0.72f);
                lbl.text = $"{st.skill.DisplayName()}   <color=#FFE082>[Ур. {st.level}/{max} • МАКС]</color>";
            }
            else
            {
                float need = Mathf.Max(1f, SkillProgression.XpToNext(st.level));
                float ratio = Mathf.Clamp01(st.xp / need);
                fill.rectTransform.anchorMax = new Vector2(ratio, 1f);
                fill.color = new Color(0.26f, 0.56f, 0.82f, 0.72f);
                lbl.text = $"{st.skill.DisplayName()}   <color=#FFD27D>[Ур. {st.level}/{max}]</color>  <color=#E5E5E5>{Mathf.FloorToInt(st.xp)}/{Mathf.CeilToInt(need)}</color>";
            }
        }

        sb.Clear();
        ResourceNodeData res = s.WorkResource;
        if (res == null)
        {
            sb.Append("<color=#AAAAAA>Ещё не работал</color>\n");
        }
        else if (!s.CanWork(res))
        {
            sb.Append(res.displayName).Append(": <color=#FF7B6B>не умеет</color>\n");
        }
        else
        {
            float sec = s.GetSecondsPerAction(res);
            sb.Append(res.displayName).Append(": <b>").Append(s.GetTheoreticalRate(res).ToString("0.00")).Append(" ед/с</b> ")
              .Append("<color=#BBBBBB>(").Append(sec.ToString("0.0")).Append(" с)</color>\n");
        }

        s.Stats.GetRecentTotals(totals);
        float win = s.Stats.WindowSeconds;
        sb.Append("<color=#AAAAAA>За ").Append(Mathf.RoundToInt(win)).Append(" с:</color> ");
        if (totals.Count == 0)
        {
            sb.Append("<color=#888888>нет данных</color>");
        }
        else
        {
            bool first = true;
            foreach (var kv in totals)
            {
                if (!first) sb.Append(", ");
                first = false;
                sb.Append(kv.Key.displayName).Append(" +").Append(kv.Value);
            }
        }
        speedText.text = sb.ToString();

        sb.Clear();
        if (s.Race != null && s.Race.modifiers != null && s.Race.modifiers.Length > 0)
        {
            foreach (RaceModifier m in s.Race.modifiers)
                if (!string.IsNullOrEmpty(m.label)) sb.Append("• ").Append(m.label).Append('\n');
        }
        perksText.gameObject.SetActive(sb.Length > 0);
        perksText.text = sb.ToString();

        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)panelRoot.transform);
    }

    private void BuildUi()
    {
        var canvasGo = new GameObject("SettlerInfoCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        Font f = GetFont();

        panelRoot = new GameObject("Panel", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
        panelRoot.transform.SetParent(canvasGo.transform, false);
        var rt = (RectTransform)panelRoot.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0.5f);
        rt.anchoredPosition = new Vector2(-margin, 0f);
        rt.sizeDelta = panelSize;
        PixelUiStyle.ApplyPanel(panelRoot.GetComponent<Image>());

        var vl = panelRoot.GetComponent<VerticalLayoutGroup>();
        vl.padding = new RectOffset(18, 18, 18, 18);
        vl.spacing = 8f;
        vl.childControlWidth = true;
        vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;

        // Верхняя строка: ◀  1/3  ▶  Список
        var navRow = new GameObject("NavRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        navRow.transform.SetParent(panelRoot.transform, false);
        navRow.GetComponent<LayoutElement>().preferredHeight = 36f;
        var navHl = navRow.GetComponent<HorizontalLayoutGroup>();
        navHl.spacing = 6f;
        navHl.childControlHeight = true;
        navHl.childForceExpandHeight = true;

        MakeNavBtn(navRow.transform, f, "◀", 44f, () => CycleSettler(-1));
        counterText = CreateText(navRow.transform, f, 16, FontStyle.Bold, TextAnchor.MiddleCenter);
        counterText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        MakeNavBtn(navRow.transform, f, "▶", 44f, () => CycleSettler(+1));
        MakeNavBtn(navRow.transform, f, "Список", 88f, ToggleRoster);

        headerText = CreateText(panelRoot.transform, f, fontSize + 4, FontStyle.Bold, TextAnchor.MiddleLeft);
        headerText.gameObject.AddComponent<LayoutElement>().preferredHeight = 32f;

        statusText = CreateText(panelRoot.transform, f, fontSize - 1, FontStyle.Italic, TextAnchor.UpperLeft);
        statusText.color = new Color(0.82f, 0.88f, 0.96f, 1f);
        statusText.gameObject.AddComponent<LayoutElement>().preferredHeight = 42f;

        var skillsGo = new GameObject("SkillsBox", typeof(RectTransform), typeof(LayoutElement));
        skillsGo.transform.SetParent(panelRoot.transform, false);
        skillsContainer = (RectTransform)skillsGo.transform;
        var sl = skillsGo.AddComponent<VerticalLayoutGroup>();
        sl.spacing = 5f;
        sl.childControlWidth = true;
        sl.childControlHeight = true;
        sl.childForceExpandWidth = true;
        sl.childForceExpandHeight = false;

        var speedBox = new GameObject("SpeedBox", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        speedBox.transform.SetParent(panelRoot.transform, false);
        speedBox.GetComponent<LayoutElement>().preferredHeight = 76f;
        PixelUiStyle.ApplyInset(speedBox.GetComponent<Image>());
        speedText = CreateText(speedBox.transform, f, fontSize - 2, FontStyle.Normal, TextAnchor.UpperLeft);
        Stretch((RectTransform)speedText.transform, 8f);

        perksText = CreateText(panelRoot.transform, f, fontSize - 3, FontStyle.Normal, TextAnchor.UpperLeft);
        perksText.color = new Color(0.86f, 0.95f, 0.82f, 1f);

        // Выпадающий список всех поселенцев левее карточки
        rosterPanel = new GameObject("RosterPanel", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
        rosterPanel.transform.SetParent(canvasGo.transform, false);
        var rRt = (RectTransform)rosterPanel.transform;
        rRt.anchorMin = new Vector2(1f, 0.5f);
        rRt.anchorMax = new Vector2(1f, 0.5f);
        rRt.pivot = new Vector2(1f, 0.5f);
        rRt.anchoredPosition = new Vector2(-margin - panelSize.x - 12f, 0f);
        rRt.sizeDelta = new Vector2(340f, 440f);
        PixelUiStyle.ApplyPanel(rosterPanel.GetComponent<Image>());

        var vp = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
        vp.transform.SetParent(rosterPanel.transform, false);
        Stretch((RectTransform)vp.transform, 10f);

        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(ContentSizeFitter));
        contentGo.transform.SetParent(vp.transform, false);
        rosterContent = (RectTransform)contentGo.transform;
        rosterContent.anchorMin = new Vector2(0f, 1f);
        rosterContent.anchorMax = new Vector2(1f, 1f);
        rosterContent.pivot = new Vector2(0.5f, 1f);

        var cl = contentGo.AddComponent<VerticalLayoutGroup>();
        cl.spacing = 6f;
        cl.childControlWidth = true;
        cl.childControlHeight = true;
        cl.childForceExpandWidth = true;
        cl.childForceExpandHeight = false;

        var cf = contentGo.GetComponent<ContentSizeFitter>();
        cf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var sr = rosterPanel.GetComponent<ScrollRect>();
        sr.viewport = (RectTransform)vp.transform;
        sr.content = rosterContent;
        sr.horizontal = false;
        rosterPanel.SetActive(false);

        panelRoot.SetActive(false);
    }

    private void MakeNavBtn(Transform parent, Font f, string label, float width, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject("NavBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        go.GetComponent<LayoutElement>().preferredWidth = width;
        var img = go.GetComponent<Image>();
        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        PixelUiStyle.ApplyButton(img, btn, new Color(0.32f, 0.44f, 0.58f, 1f));
        btn.onClick.AddListener(onClick);
        var t = CreateText(go.transform, f, 15, FontStyle.Bold, TextAnchor.MiddleCenter);
        t.text = label;
        Stretch((RectTransform)t.transform, 2f);
    }

    private Font GetFont() => font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    private static Text CreateText(Transform parent, Font f, int size, FontStyle style, TextAnchor align)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        t.font = f;
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = align;
        t.color = Color.white;
        t.supportRichText = true;
        t.raycastTarget = false;
        return t;
    }

    private static void Stretch(RectTransform rt, float pad)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(pad, pad);
        rt.offsetMax = new Vector2(-pad, -pad);
    }
}