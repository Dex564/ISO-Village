using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(-35)]
public class SettlerInfoPanel : MonoBehaviour
{
    private const float MinPanelWidth = 420f;     // в сцене сохранено 340: для этого текста мало
    private const float BottomOffset = 52f;       // над подписью «F1 — управление»
    private const float TopReserve = 200f;        // полоса сверху для журнала сообщений

    private enum RosterAvailability { All, Free, Busy }

    private sealed class RosterRow
    {
        public Settler settler;
        public GameObject root;
        public Image image;
        public Button button;
        public Text nameLabel;
        public Text stateLabel;
        public string lastState;
        public int lastSkillLevel = -1;
        public bool lastSelected;
    }

    [Header("Вид")]
    [SerializeField] private Vector2 panelSize = new Vector2(460f, 760f);
    [SerializeField] private Vector2 rosterSize = new Vector2(520f, 620f);
    [SerializeField] private float margin = 16f;
    [SerializeField] private float panelGap = 14f;
    [SerializeField] private int fontSize = 16;
    [SerializeField] private Font font;
    [SerializeField] private float refreshInterval = 0.25f;

    [Header("Клавиша и камера")]
    [SerializeField] private KeyCode toggleRosterKey = KeyCode.L;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private float doubleClickTime = 0.35f;
    [SerializeField] private float focusZoomSize = 7f; // 1x приближение

    private GameObject panelRoot;
    private GameObject rosterPanel;
    private RectTransform rosterContent;
    private ScrollRect rosterScroll;
    private Text counterText;
    private Text headerText;
    private Text statusText;
    private Text speedText;
    private Text perksText;
    private RectTransform skillsContainer;
    private Text autoWorkLabel;
    private Button unassignButton;
    private Button stopButton;

    // Высокая карточка (много навыков, низкий экран) уменьшается, а не уезжает за край
    private void LateUpdate()
    {
        if (panelRoot == null || !panelRoot.activeSelf) return;

        var rt = (RectTransform)panelRoot.transform;
        float height = rt.rect.height;
        if (height <= 0f) return;

        float available = ((RectTransform)rt.parent).rect.height - BottomOffset - TopReserve;
        float scale = Mathf.Clamp(available / height, 0.6f, 1f);
        rt.localScale = new Vector3(scale, scale, 1f);
    }

    public bool IsRosterOpen => rosterOpen;
    private float PanelWidth => Mathf.Max(panelSize.x, MinPanelWidth);

    private RosterAvailability rosterAvailability = RosterAvailability.All;
    private bool filterBySkill = false;
    private WorkSkill rosterSkillFilter = WorkSkill.Mining;

    private readonly List<Button> availButtons = new();
    private readonly List<Image> availImages = new();
    private Button skillToggleBtn;
    private Image skillToggleImg;
    private Text skillToggleLabel;
    private Button skillCycleBtn;
    private Image skillCycleImg;
    private Text skillCycleLabel;

    private readonly List<(Image fill, Text topLeft, Text topRight, Text xpLbl)> skillBars = new();
    private readonly Dictionary<ResourceNodeData, int> totals = new();
    private readonly List<Settler> filteredRoster = new();
    private readonly List<RosterRow> rosterRows = new();
    private readonly System.Text.StringBuilder sb = new(512);

    private Settler shownFor;
    private float nextRefresh;
    private bool rosterOpen;
    private bool rosterDirty = true;
    private int lastSettlerCount = -1;
    private bool uiBuilt;

    private Settler lastClickedSettler;
    private float lastClickTime;

    private void Awake()
    {
        if (mainCamera == null) mainCamera = Camera.main;
        BuildUi();
    }

    private void Update()
    {
        if (!uiBuilt || panelRoot == null || rosterPanel == null) return;

        if (!UiGate.Blocked && Input.GetKeyDown(toggleRosterKey))
        {
            ToggleRoster();
        }

        // Список и окно здания занимают одно место
        if (rosterOpen && (BuildingInteractionUI.IsAnyOpen ||
                           (!UiGate.Blocked && Input.GetKeyDown(KeyCode.Escape) && UiGate.TryTakeEscape())))
        {
            ToggleRoster();
        }

        Settler selected = SelectionManager.Instance != null ? SelectionManager.Instance.Selected : null;

        bool show = selected != null;
        if (panelRoot.activeSelf != show)
        {
            panelRoot.SetActive(show);
        }

        if (show && selected != shownFor)
        {
            shownFor = selected;
            nextRefresh = 0f;
            RebuildSkillBars(selected);
            Refresh(selected);
            if (rosterOpen) UpdateRosterSelectionVisuals(selected);
        }
        else if (!show && shownFor != null)
        {
            shownFor = null;
            if (rosterOpen) UpdateRosterSelectionVisuals(null);
        }

        int currentCount = Settler.All.Count;
        if (currentCount != lastSettlerCount)
        {
            lastSettlerCount = currentCount;
            rosterDirty = true;
        }

        if (rosterOpen && rosterDirty)
        {
            RebuildRoster(resetScroll: false);
        }

        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + refreshInterval;

        if (show) Refresh(selected);
        if (rosterOpen) RefreshRosterRowsState(selected);
    }

    private void CycleSettler(int delta)
    {
        var list = Settler.All;
        if (list == null || list.Count == 0) return;

        int idx = shownFor != null ? list.IndexOf(shownFor) : 0;
        if (idx < 0) idx = 0;

        idx = (idx + delta) % list.Count;
        if (idx < 0) idx += list.Count;

        Settler next = list[idx];
        SelectionManager.Instance?.Select(next);
        FocusCameraOn(next, resetZoomTo1x: false);
    }

    private void ToggleRoster()
    {
        if (rosterPanel == null) return;
        rosterOpen = !rosterOpen;
        rosterPanel.SetActive(rosterOpen);
        if (rosterOpen)
        {
            RefreshRosterFilterVisuals();
            RebuildRoster(resetScroll: true);
        }
    }

    private void FocusCameraOn(Settler target, bool resetZoomTo1x)
    {
        if (target == null) return;
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null) return;

        Vector3 pos = mainCamera.transform.position;
        pos.x = target.transform.position.x;
        pos.y = target.transform.position.y;
        mainCamera.transform.position = pos;

        if (resetZoomTo1x)
        {
            var zoom = mainCamera.GetComponent<CameraZoom>();
            if (zoom != null)
            {
                float targetZoom = focusZoomSize > 0f ? focusZoomSize : zoom.startSize;
                zoom.SetZoom(targetZoom, instant: true);
            }
            else if (mainCamera.orthographic)
            {
                mainCamera.orthographicSize = focusZoomSize;
            }
        }
    }

    private void RefreshRosterFilterVisuals()
    {
        if (skillToggleLabel == null || skillCycleLabel == null) return;

        Color active = new Color(0.82f, 0.62f, 0.22f, 1f);
        Color idle = new Color(0.28f, 0.34f, 0.44f, 1f);

        for (int i = 0; i < availButtons.Count; i++)
        {
            bool sel = (RosterAvailability)i == rosterAvailability;
            PixelUiStyle.ApplyButton(availImages[i], availButtons[i], sel ? active : idle);
        }

        skillToggleLabel.text = filterBySkill ? "Навык: ВКЛ" : "Навык: ВСЕ";
        PixelUiStyle.ApplyButton(skillToggleImg, skillToggleBtn, filterBySkill ? new Color(0.28f, 0.52f, 0.38f, 1f) : idle);

        skillCycleLabel.text = $"{rosterSkillFilter.DisplayName()} ▸";
        skillCycleBtn.interactable = filterBySkill;
        PixelUiStyle.ApplyButton(skillCycleImg, skillCycleBtn, filterBySkill ? new Color(0.32f, 0.46f, 0.64f, 1f) : new Color(0.2f, 0.23f, 0.29f, 1f));
    }

    private void RebuildRoster(bool resetScroll)
    {
        if (rosterContent == null) return;

        for (int i = rosterContent.childCount - 1; i >= 0; i--)
            Destroy(rosterContent.GetChild(i).gameObject);
        rosterRows.Clear();

        filteredRoster.Clear();
        var list = Settler.All;

        for (int i = 0; i < list.Count; i++)
        {
            Settler s = list[i];
            if (s == null) continue;

            bool busy = s.HasAssignedWorkplace;
            if (rosterAvailability == RosterAvailability.Free && busy) continue;
            if (rosterAvailability == RosterAvailability.Busy && !busy) continue;

            if (filterBySkill && s.GetMaxLevel(rosterSkillFilter) <= 0) continue;

            filteredRoster.Add(s);
        }

        if (filterBySkill)
        {
            filteredRoster.Sort((a, b) =>
            {
                int cmp = b.Skills.GetLevel(rosterSkillFilter).CompareTo(a.Skills.GetLevel(rosterSkillFilter));
                if (cmp != 0) return cmp;
                return string.Compare(a.DisplayName, b.DisplayName, StringComparison.CurrentCulture);
            });
        }

        Settler selected = SelectionManager.Instance != null ? SelectionManager.Instance.Selected : null;
        Font f = GetFont();

        for (int i = 0; i < filteredRoster.Count; i++)
        {
            Settler s = filteredRoster[i];

            var btnGo = new GameObject("SettlerBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnGo.transform.SetParent(rosterContent, false);
            var le = btnGo.GetComponent<LayoutElement>();
            le.minHeight = 60f;
            le.preferredHeight = 60f;
            le.flexibleHeight = 0f;

            var img = btnGo.GetComponent<Image>();
            var btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = img;

            bool isCurrent = s == selected;
            PixelUiStyle.ApplyButton(img, btn, isCurrent ? new Color(0.78f, 0.58f, 0.22f, 1f) : new Color(0.28f, 0.34f, 0.44f, 1f));

            var row = EnsureLayout<HorizontalLayoutGroup>(btnGo);
            row.padding = new RectOffset(10, 10, 5, 5);
            row.spacing = 8f;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = true;

            var nameLbl = CreateText(btnGo.transform, f, 15, FontStyle.Bold, TextAnchor.MiddleLeft);
            nameLbl.horizontalOverflow = HorizontalWrapMode.Wrap;
            nameLbl.verticalOverflow = VerticalWrapMode.Truncate;
            var nameLe = nameLbl.gameObject.AddComponent<LayoutElement>();
            nameLe.preferredWidth = 0f;
            nameLe.flexibleWidth = 1f;
            nameLe.minWidth = 0f;

            var stateLbl = CreateText(btnGo.transform, f, 13, FontStyle.Normal, TextAnchor.MiddleRight);
            stateLbl.horizontalOverflow = HorizontalWrapMode.Wrap;
            stateLbl.verticalOverflow = VerticalWrapMode.Truncate;
            var stateLe = stateLbl.gameObject.AddComponent<LayoutElement>();
            stateLe.preferredWidth = 0f;
            stateLe.flexibleWidth = 1.2f;
            stateLe.minWidth = 0f;

            var rowView = new RosterRow
            {
                settler = s,
                root = btnGo,
                image = img,
                button = btn,
                nameLabel = nameLbl,
                stateLabel = stateLbl,
                lastSelected = isCurrent
            };
            PopulateRosterRow(rowView, selected);
            rosterRows.Add(rowView);

            Settler capture = s;
            btn.onClick.AddListener(() =>
            {
                float now = Time.unscaledTime;
                bool isDoubleClick = lastClickedSettler == capture && (now - lastClickTime) <= doubleClickTime;
                lastClickedSettler = capture;
                lastClickTime = now;

                SelectionManager.Instance?.Select(capture);
                FocusCameraOn(capture, resetZoomTo1x: isDoubleClick);
                UpdateRosterSelectionVisuals(capture);
            });
        }

        if (filteredRoster.Count == 0)
        {
            var empty = CreateText(rosterContent, f, 15, FontStyle.Italic, TextAnchor.MiddleCenter);
            empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 46f;
            empty.color = new Color(0.75f, 0.75f, 0.8f, 1f);
            empty.text = "Нет поселенцев по фильтру";
        }

        rosterDirty = false;
        LayoutRebuilder.ForceRebuildLayoutImmediate(rosterContent);
        if (resetScroll && rosterScroll != null)
            rosterScroll.verticalNormalizedPosition = 1f;
    }

    private void PopulateRosterRow(RosterRow rowView, Settler selected)
    {
        Settler s = rowView.settler;
        if (s == null) return;

        string state = s.StatusText;
        int skillLvl = filterBySkill ? s.Skills.GetLevel(rosterSkillFilter) : 0;
        bool isSelected = s == selected;

        if (rowView.lastSelected != isSelected)
        {
            rowView.lastSelected = isSelected;
            PixelUiStyle.ApplyButton(rowView.image, rowView.button,
                isSelected ? new Color(0.78f, 0.58f, 0.22f, 1f) : new Color(0.28f, 0.34f, 0.44f, 1f));
        }

        if (rowView.lastState == state && rowView.lastSkillLevel == skillLvl) return;
        rowView.lastState = state;
        rowView.lastSkillLevel = skillLvl;

        string raceShort = s.Race != null ? s.Race.raceName : "";
        rowView.nameLabel.text = filterBySkill
            ? $"{s.DisplayName} <color=#FFD27D>ур.{skillLvl}</color>"
            : (string.IsNullOrEmpty(raceShort) ? s.DisplayName : $"{s.DisplayName} <color=#D8D8D8>({raceShort})</color>");

        rowView.stateLabel.text = s.HasAssignedWorkplace
            ? $"<color=#FFD27D>{state}</color>"
            : $"<color=#8CFF8C>{state}</color>";
    }

    private void RefreshRosterRowsState(Settler selected)
    {
        for (int i = 0; i < rosterRows.Count; i++)
        {
            RosterRow row = rosterRows[i];
            if (row.settler == null)
            {
                rosterDirty = true;
                return;
            }
            PopulateRosterRow(row, selected);
        }
    }

    private void UpdateRosterSelectionVisuals(Settler selected)
    {
        for (int i = 0; i < rosterRows.Count; i++)
        {
            RosterRow row = rosterRows[i];
            bool isSelected = row.settler != null && row.settler == selected;
            if (row.lastSelected == isSelected) continue;

            row.lastSelected = isSelected;
            PixelUiStyle.ApplyButton(row.image, row.button,
                isSelected ? new Color(0.78f, 0.58f, 0.22f, 1f) : new Color(0.28f, 0.34f, 0.44f, 1f));
        }
    }

    private void RebuildSkillBars(Settler s)
    {
        if (s == null || skillsContainer == null) return;

        for (int i = skillsContainer.childCount - 1; i >= 0; i--)
        {
            GameObject old = skillsContainer.GetChild(i).gameObject;
            old.SetActive(false);   // Destroy срабатывает в конце кадра, а раскладка считается сейчас
            Destroy(old);
        }
        skillBars.Clear();

        Font f = GetFont();
        foreach (SkillState st in s.Skills.All)
        {
            var card = new GameObject("SkillCard", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            card.transform.SetParent(skillsContainer, false);
            var cardLe = card.GetComponent<LayoutElement>();
            cardLe.minHeight = 44f;
            cardLe.preferredHeight = 44f;
            cardLe.flexibleHeight = 0f;
            PixelUiStyle.ApplyInset(card.GetComponent<Image>());

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(card.transform, false);
            var fillRt = (RectTransform)fillGo.transform;
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = new Vector2(0f, 1f);
            fillRt.offsetMin = new Vector2(2f, 2f);
            fillRt.offsetMax = new Vector2(0f, -2f);

            var fillImg = fillGo.GetComponent<Image>();
            fillImg.color = new Color(0.26f, 0.56f, 0.82f, 0.65f);
            fillImg.raycastTarget = false;

            var colGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup));
            colGo.transform.SetParent(card.transform, false);
            Stretch((RectTransform)colGo.transform, 0f);
            var vl = EnsureLayout<VerticalLayoutGroup>(colGo);
            vl.padding = new RectOffset(10, 10, 4, 4);
            vl.spacing = 1f;
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;

            var topRow = new GameObject("TopRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            topRow.transform.SetParent(colGo.transform, false);
            topRow.GetComponent<LayoutElement>().preferredHeight = 20f;
            var hl = EnsureLayout<HorizontalLayoutGroup>(topRow);
            hl.spacing = 6f;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = true;

            var topLeft = CreateText(topRow.transform, f, 15, FontStyle.Bold, TextAnchor.MiddleLeft);
            topLeft.horizontalOverflow = HorizontalWrapMode.Wrap;
            topLeft.verticalOverflow = VerticalWrapMode.Truncate;
            topLeft.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            AddShadowOutline(topLeft);

            var topRight = CreateText(topRow.transform, f, 14, FontStyle.Bold, TextAnchor.MiddleRight);
            topRight.horizontalOverflow = HorizontalWrapMode.Wrap;
            topRight.verticalOverflow = VerticalWrapMode.Truncate;
            topRight.gameObject.AddComponent<LayoutElement>().preferredWidth = 112f;
            AddShadowOutline(topRight);

            var xpLbl = CreateText(colGo.transform, f, 12, FontStyle.Normal, TextAnchor.MiddleRight);
            xpLbl.gameObject.AddComponent<LayoutElement>().preferredHeight = 15f;
            xpLbl.horizontalOverflow = HorizontalWrapMode.Wrap;
            xpLbl.verticalOverflow = VerticalWrapMode.Truncate;
            AddShadowOutline(xpLbl);

            skillBars.Add((fillImg, topLeft, topRight, xpLbl));
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(skillsContainer);
    }

    private static void AddShadowOutline(Text t)
    {
        if (t == null) return;
        var outline = t.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.03f, 0.03f, 0.05f, 0.98f);
        outline.effectDistance = new Vector2(1f, -1f);
    }

    private void Refresh(Settler s)
    {
        if (s == null) return;

        var list = Settler.All;
        int idx = list.IndexOf(s);
        counterText.text = list.Count > 0 ? $"{Mathf.Max(1, idx + 1)} / {list.Count}" : "0 / 0";

        string raceName = s.Race != null ? s.Race.raceName : "Без расы";
        headerText.text = $"<b>{s.DisplayName}</b>  <color=#FFD27D>({raceName})</color>";
        statusText.text = s.StatusText;

        var states = s.Skills.All;
        if (skillBars.Count != states.Count) RebuildSkillBars(s);

        for (int i = 0; i < states.Count; i++)
        {
            SkillState st = states[i];
            int max = Mathf.Max(1, s.GetMaxLevel(st.skill));
            var (fill, topLeft, topRight, xpLbl) = skillBars[i];

            topLeft.text = st.skill.DisplayName();
            topRight.text = $"<color=#FFD27D>Ур. {st.level}/{max}</color>";

            if (st.level >= max)
            {
                fill.rectTransform.anchorMax = new Vector2(1f, 1f);
                fill.color = new Color(0.86f, 0.66f, 0.22f, 0.68f);
                xpLbl.text = "<color=#FFE082>МАКСИМУМ</color>";
            }
            else
            {
                float need = Mathf.Max(1f, SkillProgression.XpToNext(st.level));
                float ratio = Mathf.Clamp01(st.xp / need);
                fill.rectTransform.anchorMax = new Vector2(ratio, 1f);
                fill.color = new Color(0.26f, 0.56f, 0.82f, 0.68f);
                xpLbl.text = $"<color=#E5E5E5>Опыт: {Mathf.FloorToInt(st.xp)}/{Mathf.CeilToInt(need)}</color>";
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

        autoWorkLabel.text = s.AutoWork ? "Авторабота: вкл [F]" : "Авторабота: выкл [F]";
        unassignButton.interactable = s.HasAssignedWorkplace;
        stopButton.interactable = s.Orders.Count > 0 || s.TargetNode != null;
    }

    private Settler Current => SelectionManager.Instance != null ? SelectionManager.Instance.Selected : null;

    private void BuildCommands(Font f)
    {
        var row = new GameObject("Commands", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        row.transform.SetParent(panelRoot.transform, false);
        row.GetComponent<LayoutElement>().preferredHeight = 36f;
        var hl = row.GetComponent<HorizontalLayoutGroup>();
        hl.spacing = 6f;
        hl.childControlWidth = true;
        hl.childControlHeight = true;
        hl.childForceExpandWidth = false;

        var (autoBtn, _, autoLbl) = MakeBarBtn(row.transform, f, "Авторабота", 0f, () =>
        {
            Settler s = Current;
            if (s == null) return;
            s.AutoWork = !s.AutoWork;
            nextRefresh = 0f;
        });
        autoBtn.GetComponent<LayoutElement>().flexibleWidth = 1f;
        autoWorkLabel = autoLbl;

        var (leaveBtn, _, _) = MakeBarBtn(row.transform, f, "С работы", 96f, () =>
        {
            Settler s = Current;
            if (s != null && s.HasAssignedWorkplace) s.AssignedWorkplace.UnassignWorker(s);
            nextRefresh = 0f;
        });
        unassignButton = leaveBtn;

        var (haltBtn, _, _) = MakeBarBtn(row.transform, f, "Стоп", 70f, () =>
        {
            Settler s = Current;
            if (s != null) s.ClearOrders();
            nextRefresh = 0f;
        });
        stopButton = haltBtn;

        Text tip = CreateText(panelRoot.transform, f, 13, FontStyle.Normal, TextAnchor.MiddleCenter);
        tip.color = new Color(0.7f, 0.7f, 0.76f, 1f);
        tip.text = "ПКМ — приказ,  Shift+ПКМ — в очередь";
    }

    private void BuildUi()
    {
        if (uiBuilt) return;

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

        panelRoot = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panelRoot.transform.SetParent(canvasGo.transform, false);
        var rt = (RectTransform)panelRoot.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(-margin, BottomOffset);
        rt.sizeDelta = new Vector2(PanelWidth, 0f);
        panelRoot.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var panelImg = panelRoot.GetComponent<Image>();
        PixelUiStyle.ApplyPanel(panelImg);
        panelImg.raycastTarget = true;

        var vl = EnsureLayout<VerticalLayoutGroup>(panelRoot);
        vl.padding = new RectOffset(16, 16, 16, 16);
        vl.spacing = 7f;
        vl.childControlWidth = true;
        vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;

        var navRow = new GameObject("NavRow", typeof(RectTransform), typeof(LayoutElement));
        navRow.transform.SetParent(panelRoot.transform, false);
        var navLe = navRow.GetComponent<LayoutElement>();
        navLe.minHeight = 36f;
        navLe.preferredHeight = 36f;
        navLe.flexibleHeight = 0f;
        var navHl = EnsureLayout<HorizontalLayoutGroup>(navRow);
        navHl.spacing = 6f;
        navHl.childControlHeight = true;
        navHl.childForceExpandHeight = true;

        MakeNavBtn(navRow.transform, f, "◀", 44f, () => CycleSettler(-1));
        counterText = CreateText(navRow.transform, f, 16, FontStyle.Bold, TextAnchor.MiddleCenter);
        counterText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        MakeNavBtn(navRow.transform, f, "▶", 44f, () => CycleSettler(+1));
        MakeNavBtn(navRow.transform, f, "Список", 92f, ToggleRoster);

        headerText = CreateText(panelRoot.transform, f, fontSize + 3, FontStyle.Bold, TextAnchor.MiddleLeft);
        var hLe = headerText.gameObject.AddComponent<LayoutElement>();
        hLe.minHeight = 34f;
        hLe.preferredHeight = 38f;
        hLe.flexibleHeight = 0f;
        headerText.horizontalOverflow = HorizontalWrapMode.Wrap;
        headerText.verticalOverflow = VerticalWrapMode.Truncate;

        statusText = CreateText(panelRoot.transform, f, fontSize - 1, FontStyle.Italic, TextAnchor.UpperLeft);
        statusText.color = new Color(0.82f, 0.88f, 0.96f, 1f);
        statusText.gameObject.AddComponent<LayoutElement>().minHeight = 24f;
        statusText.horizontalOverflow = HorizontalWrapMode.Wrap;

        BuildCommands(f);

        var skillsGo = new GameObject("SkillsBox", typeof(RectTransform), typeof(LayoutElement));
        skillsGo.transform.SetParent(panelRoot.transform, false);
        skillsContainer = (RectTransform)skillsGo.transform;
        var sl = EnsureLayout<VerticalLayoutGroup>(skillsGo);
        sl.spacing = 5f;
        sl.childControlWidth = true;
        sl.childControlHeight = true;
        sl.childForceExpandWidth = true;
        sl.childForceExpandHeight = false;

        var speedBox = new GameObject("SpeedBox", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
        speedBox.transform.SetParent(panelRoot.transform, false);
        var spVl = speedBox.GetComponent<VerticalLayoutGroup>();
        spVl.padding = new RectOffset(8, 8, 8, 8);
        spVl.childControlWidth = true;
        spVl.childControlHeight = true;
        PixelUiStyle.ApplyInset(speedBox.GetComponent<Image>());
        speedText = CreateText(speedBox.transform, f, fontSize - 2, FontStyle.Normal, TextAnchor.UpperLeft);
        speedText.horizontalOverflow = HorizontalWrapMode.Wrap;



        perksText = CreateText(panelRoot.transform, f, fontSize - 2, FontStyle.Normal, TextAnchor.UpperLeft);
        perksText.color = new Color(0.86f, 0.95f, 0.82f, 1f);
        perksText.horizontalOverflow = HorizontalWrapMode.Wrap;

        rosterPanel = new GameObject("RosterPanel", typeof(RectTransform), typeof(Image));
        rosterPanel.transform.SetParent(canvasGo.transform, false);
        var rRt = (RectTransform)rosterPanel.transform;
        rRt.anchorMin = rRt.anchorMax = rRt.pivot = new Vector2(1f, 0f);
        rRt.anchoredPosition = new Vector2(-margin - PanelWidth - panelGap, BottomOffset);
        rRt.sizeDelta = rosterSize;
        var rImg = rosterPanel.GetComponent<Image>();
        PixelUiStyle.ApplyPanel(rImg);
        rImg.raycastTarget = true;

        var rVl = EnsureLayout<VerticalLayoutGroup>(rosterPanel);
        rVl.padding = new RectOffset(10, 10, 10, 10);
        rVl.spacing = 6f;
        rVl.childControlWidth = true;
        rVl.childControlHeight = true;
        rVl.childForceExpandWidth = true;
        rVl.childForceExpandHeight = false;

        var availRow = new GameObject("AvailRow", typeof(RectTransform), typeof(LayoutElement));
        availRow.transform.SetParent(rosterPanel.transform, false);
        var aLe = availRow.GetComponent<LayoutElement>();
        aLe.minHeight = 36f;
        aLe.preferredHeight = 38f;
        aLe.flexibleHeight = 0f;
        var aHl = EnsureLayout<HorizontalLayoutGroup>(availRow);
        aHl.spacing = 4f;
        aHl.childControlHeight = true;
        aHl.childForceExpandHeight = true;

        string[] availLabels = { "Все", "Свободные", "Занятые" };
        for (int i = 0; i < availLabels.Length; i++)
        {
            var mode = (RosterAvailability)i;
            var (btn, img, _) = MakeBarBtn(availRow.transform, f, availLabels[i], 0f, () =>
            {
                rosterAvailability = mode;
                RefreshRosterFilterVisuals();
                RebuildRoster(resetScroll: true);
            });
            btn.GetComponent<LayoutElement>().flexibleWidth = 1f;
            availButtons.Add(btn);
            availImages.Add(img);
        }

        var skillRow = new GameObject("SkillFilterRow", typeof(RectTransform), typeof(LayoutElement));
        skillRow.transform.SetParent(rosterPanel.transform, false);
        var sLe = skillRow.GetComponent<LayoutElement>();
        sLe.minHeight = 36f;
        sLe.preferredHeight = 38f;
        sLe.flexibleHeight = 0f;
        var sHl = EnsureLayout<HorizontalLayoutGroup>(skillRow);
        sHl.spacing = 4f;
        sHl.childControlHeight = true;
        sHl.childForceExpandHeight = true;

        var (tBtn, tImg, tLbl) = MakeBarBtn(skillRow.transform, f, "Навык: ВСЕ", 140f, () =>
        {
            filterBySkill = !filterBySkill;
            RefreshRosterFilterVisuals();
            RebuildRoster(resetScroll: true);
        });
        skillToggleBtn = tBtn;
        skillToggleImg = tImg;
        skillToggleLabel = tLbl;

        var (cBtn, cImg, cLbl) = MakeBarBtn(skillRow.transform, f, "Добыча ▸", 0f, () =>
        {
            var vals = (WorkSkill[])Enum.GetValues(typeof(WorkSkill));
            int idx = Array.IndexOf(vals, rosterSkillFilter);
            rosterSkillFilter = vals[(idx + 1) % vals.Length];
            RefreshRosterFilterVisuals();
            RebuildRoster(resetScroll: true);
        });
        cBtn.GetComponent<LayoutElement>().flexibleWidth = 1f;
        skillCycleBtn = cBtn;
        skillCycleImg = cImg;
        skillCycleLabel = cLbl;

        var scrollGo = new GameObject("RosterScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect), typeof(LayoutElement));
        scrollGo.transform.SetParent(rosterPanel.transform, false);
        var scLe = scrollGo.GetComponent<LayoutElement>();
        scLe.flexibleHeight = 1f;
        scLe.minHeight = 180f;
        var scImg = scrollGo.GetComponent<Image>();
        PixelUiStyle.ApplyInset(scImg);
        scImg.raycastTarget = true;

        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(ContentSizeFitter));
        contentGo.transform.SetParent(scrollGo.transform, false);
        rosterContent = (RectTransform)contentGo.transform;
        rosterContent.anchorMin = new Vector2(0f, 1f);
        rosterContent.anchorMax = new Vector2(1f, 1f);
        rosterContent.pivot = new Vector2(0.5f, 1f);
        rosterContent.offsetMin = Vector2.zero;
        rosterContent.offsetMax = Vector2.zero;

        var cl = EnsureLayout<VerticalLayoutGroup>(contentGo);
        cl.padding = new RectOffset(5, 5, 5, 5);
        cl.spacing = 6f;
        cl.childControlWidth = true;
        cl.childControlHeight = true;
        cl.childForceExpandWidth = true;
        cl.childForceExpandHeight = false;

        var cf = contentGo.GetComponent<ContentSizeFitter>();
        cf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        cf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        rosterScroll = scrollGo.GetComponent<ScrollRect>();
        rosterScroll.viewport = (RectTransform)scrollGo.transform;
        rosterScroll.content = rosterContent;
        rosterScroll.horizontal = false;
        rosterScroll.vertical = true;
        rosterScroll.movementType = ScrollRect.MovementType.Clamped;
        rosterScroll.scrollSensitivity = 35f;

        rosterPanel.SetActive(false);
        panelRoot.SetActive(false);
        uiBuilt = true;
    }

    private static T EnsureLayout<T>(GameObject go) where T : LayoutGroup
    {
        var existing = go.GetComponent<LayoutGroup>();
        if (existing != null)
        {
            if (existing is T typed) return typed;
            Destroy(existing);
        }
        return go.AddComponent<T>();
    }

    private (Button btn, Image img, Text lbl) MakeBarBtn(Transform parent, Font f, string label, float width, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject("BarBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        var le = go.GetComponent<LayoutElement>();
        le.minHeight = 34f;
        le.preferredHeight = 36f;
        le.flexibleHeight = 0f;
        if (width > 0f) le.preferredWidth = width;
        var img = go.GetComponent<Image>();
        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        PixelUiStyle.ApplyButton(img, btn, new Color(0.28f, 0.34f, 0.44f, 1f));
        btn.onClick.AddListener(onClick);
        var t = CreateText(go.transform, f, 14, FontStyle.Bold, TextAnchor.MiddleCenter);
        t.text = label;
        Stretch((RectTransform)t.transform, 2f);
        return (btn, img, t);
    }

    private void MakeNavBtn(Transform parent, Font f, string label, float width, UnityEngine.Events.UnityAction onClick)
    {
        var go = new GameObject("NavBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        var le = go.GetComponent<LayoutElement>();
        le.preferredWidth = width;
        le.flexibleHeight = 1f;
        var img = go.GetComponent<Image>();
        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        PixelUiStyle.ApplyButton(img, btn, new Color(0.32f, 0.44f, 0.58f, 1f));
        btn.onClick.AddListener(onClick);
        var t = CreateText(go.transform, f, 15, FontStyle.Bold, TextAnchor.MiddleCenter);
        t.text = label;
        Stretch((RectTransform)t.transform, 2f);
    }

    private Font GetFont()
    {
        if (font != null) return font;
        Font builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        return builtin != null ? builtin : Resources.GetBuiltinResource<Font>("Arial.ttf");
    }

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