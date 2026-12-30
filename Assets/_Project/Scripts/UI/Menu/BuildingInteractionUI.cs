using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Клики по миру обрабатывает SelectionManager, здесь только само окно
[DefaultExecutionOrder(-60)]
public class BuildingInteractionUI : MonoBehaviour
{
    private enum AvailabilityFilter { All, Free, Busy }
    private enum SkillFilterMode { BuildingSkill, AllSkills, SpecificSkill }

    /// <summary>Кнопка действия: подпись и доступность обновляются на месте, без пересоздания.</summary>
    private sealed class ActionView
    {
        public Button button;
        public Text label;
        public Func<(string text, bool enabled)> state;
    }

    private static BuildingInteractionUI instance;
    public static BuildingInteractionUI Instance => instance;

    public bool IsOpen => panelRoot != null && panelRoot.activeSelf;
    public static bool IsAnyOpen => instance != null && instance.IsOpen;

    [Header("Ссылки")]
    [SerializeField] private Font font;

    [Header("Размеры интерфейса")]
    [SerializeField] private float panelWidth = 640f;
    [SerializeField] private float maxPanelHeight = 960f;
    [SerializeField] private float actionButtonHeight = 40f;
    [SerializeField] private float workerRowHeight = 62f;
    [SerializeField] private float footerHeight = 48f;

    private const float RefreshInterval = 0.25f;

    private GameObject panelRoot;
    private RectTransform panelRect;
    private Text titleText;
    private Text statusText;
    private GameObject statsBox;
    private Text statsText;
    private RectTransform actionsContainer;

    private GameObject workersSection;
    private RectTransform workersContainer;
    private ScrollRect workersScroll;
    private LayoutElement workersScrollLayout;
    private Text workersCountText;

    private readonly List<Button> availabilityButtons = new();
    private readonly List<Image> availabilityImages = new();
    private Button skillModeBtn;
    private Image skillModeImg;
    private Text skillModeLabel;
    private Button specificSkillBtn;
    private Image specificSkillImg;
    private Text specificSkillLabel;

    private Button demolishBtn;
    private Text demolishLabel;

    private readonly List<ActionView> actions = new();
    private readonly List<Settler> filteredWorkers = new();

    private BuildingInteractable selectedBuilding;
    private BuildingSpawner spawner;
    private bool confirmDemolish;
    private int shownSignature;
    private float nextRefresh;

    private AvailabilityFilter availabilityFilter = AvailabilityFilter.All;
    private SkillFilterMode skillFilterMode = SkillFilterMode.BuildingSkill;
    private WorkSkill specificSkill = WorkSkill.Mining;

    private void Awake()
    {
        instance = this;
        spawner = FindAnyObjectByType<BuildingSpawner>();
        BuildUi();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Update()
    {
        if (!panelRoot.activeSelf) return;

        if (selectedBuilding == null || ColonyHud.IsModalOpen)
        {
            Close();
            return;
        }
        if (UiGate.Blocked) return;

        if (Input.GetKeyDown(KeyCode.Escape) && UiGate.TryTakeEscape())
        {
            Close();
            return;
        }

        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + RefreshInterval;

        // Список пересоздаём только когда изменился состав, иначе клик может пропасть
        if (Signature() != shownSignature) RebuildAll();
        else RefreshTexts();
    }

    public void Open(BuildingInteractable building)
    {
        if (building == null) return;

        selectedBuilding = building;
        confirmDemolish = false;
        availabilityFilter = AvailabilityFilter.All;
        skillFilterMode = SkillFilterMode.BuildingSkill;
        specificSkill = building.RequiredSkill;

        panelRoot.SetActive(true);
        RebuildAll(resetScroll: true);
    }

    public void Close()
    {
        selectedBuilding = null;
        panelRoot.SetActive(false);
    }

    private int Signature()
    {
        unchecked
        {
            SettlementProgression prog = SettlementProgression.Instance;
            int hash = selectedBuilding.Tier;
            hash = hash * 31 + (prog != null ? prog.TownHallLevel : 0);
            hash = hash * 31 + (selectedBuilding.AssignedWorker != null ? selectedBuilding.AssignedWorker.GetHashCode() : 0);
            foreach (Settler s in Settler.All)
            {
                hash = hash * 31 + s.GetHashCode();
                hash = hash * 31 + (s.HasAssignedWorkplace ? s.AssignedWorkplace.GetHashCode() : 0);
            }
            return hash;
        }
    }

    private void RebuildAll(bool resetScroll = false)
    {
        if (selectedBuilding == null) return;

        float scroll = workersScroll.verticalNormalizedPosition;
        shownSignature = Signature();
        nextRefresh = Time.unscaledTime + RefreshInterval;

        titleText.text = selectedBuilding.Upgradable
            ? $"{selectedBuilding.BuildingTitle}  <color=#FFD27D>ур. {selectedBuilding.Tier}</color>"
            : selectedBuilding.BuildingTitle;

        RebuildActions();

        bool hasWorkers = selectedBuilding.CanAssignWorker;
        workersSection.SetActive(hasWorkers);
        if (hasWorkers)
        {
            RefreshWorkerFilters();
            RebuildWorkersList();
        }

        RefreshTexts();
        FitHeight();
        workersScroll.verticalNormalizedPosition = resetScroll ? 1f : scroll;
    }

    private void RefreshTexts()
    {
        statusText.text = selectedBuilding.GetStatusText();

        string stats = selectedBuilding.GetStatsText();
        statsBox.SetActive(stats.Length > 0);
        statsText.text = stats;

        foreach (ActionView action in actions)
        {
            var (text, enabled) = action.state();
            action.label.text = text;
            action.button.interactable = enabled;
        }

        RefreshDemolishButton();
    }

    // Список работников получает всё место, что осталось от остальных разделов
    private void FitHeight()
    {
        int rows = Mathf.Max(1, filteredWorkers.Count);
        workersScrollLayout.preferredHeight = Mathf.Min(4, rows) * (workerRowHeight + 6f) + 4f;
        LayoutRebuilder.ForceRebuildLayoutImmediate(panelRect);

        float excess = panelRect.rect.height - maxPanelHeight;
        if (excess <= 0f || !workersSection.activeSelf) return;

        workersScrollLayout.preferredHeight = Mathf.Max(workerRowHeight + 10f, workersScrollLayout.preferredHeight - excess);
        LayoutRebuilder.ForceRebuildLayoutImmediate(panelRect);
    }

    // ---------- Действия ----------

    private void RebuildActions()
    {
        ClearChildren(actionsContainer);
        actions.Clear();

        if (selectedBuilding is TownHallBuilding) AddTownHallUpgrade();
        else if (selectedBuilding.Upgradable) AddBuildingUpgrade();

        if (selectedBuilding is TavernBuilding tavern && tavern.HireOptions != null)
        {
            for (int i = 0; i < tavern.HireOptions.Length; i++) AddHire(tavern, i);
        }

        Settler worker = selectedBuilding.CanAssignWorker ? selectedBuilding.AssignedWorker : null;
        if (worker != null)
        {
            AddAction(actionButtonHeight, new Color(0.62f, 0.38f, 0.24f, 1f),
                () => ($"Снять рабочего: {worker.DisplayName}", true),
                () =>
                {
                    selectedBuilding.UnassignWorker();
                    RebuildAll();
                });
        }

        actionsContainer.gameObject.SetActive(actions.Count > 0);
    }

    private void AddTownHallUpgrade()
    {
        SettlementProgression prog = SettlementProgression.Instance;
        var cost = prog != null ? prog.GetNextUpgradeCost() : null;
        if (cost == null) return;

        int next = prog.TownHallLevel + 1;
        string unlocks = SettlementProgression.DescribeUnlocks(next, spawner != null ? spawner.availableBuildings : null);
        string perks = prog.DescribePerks(next) + (unlocks.Length > 0 ? $"\nОткроет: {unlocks}" : "");

        AddAction(96f, new Color(0.28f, 0.56f, 0.36f, 1f),
            () =>
            {
                bool enough = CanAfford(cost.coins, cost.wood, cost.stone);
                return ($"Улучшить до «{prog.LevelTitle(next)}»: {Price(cost.coins, cost.wood, cost.stone)}\n{perks}", enough);
            },
            () =>
            {
                if (!prog.TryUpgradeTownHall()) return;
                ScreenLog.Warn($"Теперь это «{prog.LevelTitle(prog.TownHallLevel)}»! {perks.Replace("\nОткроет", ". Открыто")}");
                SaveManager.Save(false);
                RebuildAll();
            });
    }

    private void AddBuildingUpgrade()
    {
        if (spawner == null || !spawner.TryGetUpgradeCost(selectedBuilding, out int coins, out int wood, out int stone)) return;

        SettlementProgression prog = SettlementProgression.Instance;
        int next = selectedBuilding.Tier + 1;
        string gain = selectedBuilding is ResidentialBuilding ? "+1 место" : "+25% скорости";

        AddAction(58f, new Color(0.28f, 0.56f, 0.36f, 1f),
            () =>
            {
                string head = $"Улучшить до ур. {next} ({gain})";
                if (prog != null && next > prog.MaxBuildingTier)
                    return ($"{head}\nнужна Ратуша уровня {RequiredHallLevel(prog, next)}", false);
                return ($"{head}\n{Price(coins, wood, stone)}", CanAfford(coins, wood, stone));
            },
            () =>
            {
                if (!spawner.TryUpgrade(selectedBuilding, out string reason)) ScreenLog.Info(reason);
                RebuildAll();
            });
    }

    private void AddHire(TavernBuilding tavern, int index)
    {
        HireOption option = tavern.HireOptions[index];
        string title = string.IsNullOrWhiteSpace(option.title) ? "Поселенец" : option.title.Trim();

        AddAction(58f, new Color(0.32f, 0.48f, 0.65f, 1f),
            () =>
            {
                bool can = tavern.CanHire(index, out string reason);
                string second = can ? $"{option.coinsCost} монет, {option.foodCost} еды" : reason;
                return ($"Нанять: {title}\n{second}", can);
            },
            () =>
            {
                if (tavern.TryHireSettler(index)) RebuildAll();
            });
    }

    private static int RequiredHallLevel(SettlementProgression prog, int tier)
    {
        for (int level = 1; level <= prog.MaxLevel; level++)
            if (prog.PerksFor(level).maxBuildingTier >= tier) return level;
        return prog.MaxLevel;
    }

    private static bool CanAfford(int coins, int wood, int stone) =>
        ResourceService.Get(ResourceType.Coins) >= coins &&
        ResourceService.Get(ResourceType.Wood) >= wood &&
        ResourceService.Get(ResourceType.Stone) >= stone;

    private static string Price(int coins, int wood, int stone) => $"монеты {coins}, дерево {wood}, камень {stone}";

    private void AddAction(float height, Color color, Func<(string, bool)> state, UnityAction onClick)
    {
        Button button = CreateButton(actionsContainer, "", height, 16, color, onClick);
        actions.Add(new ActionView { button = button, label = button.GetComponentInChildren<Text>(), state = state });
    }

    // ---------- Работники ----------

    private WorkSkill ActiveSkill =>
        skillFilterMode == SkillFilterMode.SpecificSkill ? specificSkill : selectedBuilding.RequiredSkill;

    private void RefreshWorkerFilters()
    {
        Color activeColor = new Color(0.82f, 0.62f, 0.22f, 1f);
        Color idleColor = new Color(0.28f, 0.34f, 0.44f, 1f);

        for (int i = 0; i < availabilityButtons.Count; i++)
        {
            bool isSelected = availabilityFilter == (AvailabilityFilter)i;
            PixelUiStyle.ApplyButton(availabilityImages[i], availabilityButtons[i], isSelected ? activeColor : idleColor);
        }

        string skillName = ActiveSkill.DisplayName();
        skillModeLabel.text = skillFilterMode switch
        {
            SkillFilterMode.BuildingSkill => $"Навык: здания ({skillName})",
            SkillFilterMode.AllSkills => "Навык: все",
            _ => $"Навык: {skillName}"
        };
        PixelUiStyle.ApplyButton(skillModeImg, skillModeBtn,
            skillFilterMode == SkillFilterMode.AllSkills ? idleColor : new Color(0.28f, 0.46f, 0.64f, 1f));

        specificSkillLabel.text = $"Выбрать: {specificSkill.DisplayName()} ▸";
        specificSkillBtn.gameObject.SetActive(skillFilterMode == SkillFilterMode.SpecificSkill);
        PixelUiStyle.ApplyButton(specificSkillImg, specificSkillBtn, idleColor);
    }

    private void RebuildWorkersList()
    {
        ClearChildren(workersContainer);
        filteredWorkers.Clear();

        WorkSkill skill = ActiveSkill;
        foreach (Settler s in Settler.All)
        {
            if (s == null || s == selectedBuilding.AssignedWorker) continue;

            bool busy = s.HasAssignedWorkplace;
            if (availabilityFilter == AvailabilityFilter.Free && busy) continue;
            if (availabilityFilter == AvailabilityFilter.Busy && !busy) continue;
            if (skillFilterMode != SkillFilterMode.AllSkills && s.GetMaxLevel(skill) <= 0) continue;

            filteredWorkers.Add(s);
        }

        // Выбранный житель — первым, дальше по уровню навыка и занятости
        Settler selected = SelectionManager.Instance != null ? SelectionManager.Instance.Selected : null;
        filteredWorkers.Sort((a, b) =>
        {
            int cmp = (b == selected).CompareTo(a == selected);
            if (cmp != 0) return cmp;
            cmp = b.Skills.GetLevel(skill).CompareTo(a.Skills.GetLevel(skill));
            if (cmp != 0) return cmp;
            cmp = a.HasAssignedWorkplace.CompareTo(b.HasAssignedWorkplace);
            return cmp != 0 ? cmp : string.Compare(a.DisplayName, b.DisplayName, StringComparison.CurrentCulture);
        });

        workersCountText.text = $"{filteredWorkers.Count} / {Settler.All.Count}";

        foreach (Settler s in filteredWorkers) CreateWorkerRow(s, skill);

        if (filteredWorkers.Count == 0)
        {
            Text empty = CreateText(workersContainer, 16, FontStyle.Italic, TextAnchor.MiddleCenter);
            empty.gameObject.AddComponent<LayoutElement>().preferredHeight = workerRowHeight;
            empty.color = new Color(0.75f, 0.75f, 0.8f, 1f);
            empty.text = "Нет подходящих поселенцев.";
        }
    }

    private void CreateWorkerRow(Settler settler, WorkSkill skill)
    {
        var row = new GameObject("WorkerRow", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        row.transform.SetParent(workersContainer, false);
        SetHeight(row.GetComponent<LayoutElement>(), workerRowHeight);
        PixelUiStyle.ApplyInset(row.GetComponent<Image>());

        var hl = row.GetComponent<HorizontalLayoutGroup>();
        hl.padding = new RectOffset(10, 10, 6, 6);
        hl.spacing = 10f;
        hl.childAlignment = TextAnchor.MiddleLeft;
        hl.childControlWidth = true;
        hl.childControlHeight = true;
        hl.childForceExpandWidth = false;
        hl.childForceExpandHeight = true;

        Text info = CreateText(row.transform, 14, FontStyle.Normal, TextAnchor.MiddleLeft);
        var infoLe = info.gameObject.AddComponent<LayoutElement>();
        infoLe.preferredWidth = 0f;
        infoLe.flexibleWidth = 1f;

        int level = settler.Skills.GetLevel(skill);
        int max = settler.GetMaxLevel(skill);
        string race = settler.Race != null ? settler.Race.raceName : "—";
        bool busy = settler.HasAssignedWorkplace;
        string badge = busy
            ? $"<color=#FFD27D>Занят: {settler.AssignedWorkplace.BuildingTitle}</color>"
            : "<color=#8CFF8C>Свободен</color>";
        string skillLine = max > 0 ? $"{skill.DisplayName()} <b>{level}/{max}</b>" : $"{skill.DisplayName()}: не обучен";
        info.text = $"<b>{settler.DisplayName}</b> <color=#C8C8C8>({race})</color> • {skillLine}\n{badge}";

        Color color = busy ? new Color(0.55f, 0.46f, 0.24f, 1f) : new Color(0.26f, 0.54f, 0.36f, 1f);
        Button button = CreateButton(row.transform, busy ? "Перевести" : "Назначить", 42f, 14, color, () =>
        {
            selectedBuilding.AssignWorker(settler);
            RebuildAll();
        });
        var le = button.GetComponent<LayoutElement>();
        le.minWidth = 130f;
        le.preferredWidth = 130f;
    }

    // ---------- Снос ----------

    private void RefreshDemolishButton()
    {
        if (spawner == null) return;
        spawner.GetRefund(selectedBuilding, out int coins, out int wood, out int stone);

        string head = confirmDemolish ? "Точно снести?" : "Снести";
        demolishLabel.text = $"{head}  (вернётся {coins} / {wood} / {stone})";
        ((Image)demolishBtn.targetGraphic).color =
            confirmDemolish ? new Color(0.82f, 0.24f, 0.24f, 1f) : new Color(0.48f, 0.26f, 0.26f, 1f);
    }

    private void OnDemolishClicked()
    {
        if (!confirmDemolish)
        {
            confirmDemolish = true;
            RefreshDemolishButton();
            return;
        }
        if (spawner != null) spawner.Demolish(selectedBuilding);
        Close();
    }

    // ---------- Построение интерфейса ----------

    private void BuildUi()
    {
        var canvasGo = new GameObject("BuildingInteractionCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        panelRoot = new GameObject("BuildingPanel", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        panelRoot.transform.SetParent(canvasGo.transform, false);
        panelRect = (RectTransform)panelRoot.transform;
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(panelWidth, 0f);
        PixelUiStyle.ApplyPanel(panelRoot.GetComponent<Image>());
        SetupColumn(panelRoot.GetComponent<VerticalLayoutGroup>(), new RectOffset(20, 20, 18, 18), 10f);
        panelRoot.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        titleText = CreateText(panelRoot.transform, 26, FontStyle.Bold, TextAnchor.MiddleLeft);
        statusText = CreateText(panelRoot.transform, 18, FontStyle.Normal, TextAnchor.UpperLeft);

        statsBox = new GameObject("Stats", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
        statsBox.transform.SetParent(panelRoot.transform, false);
        PixelUiStyle.ApplyInset(statsBox.GetComponent<Image>());
        SetupColumn(statsBox.GetComponent<VerticalLayoutGroup>(), new RectOffset(10, 10, 8, 8), 0f);
        statsText = CreateText(statsBox.transform, 16, FontStyle.Normal, TextAnchor.UpperLeft);
        statsText.color = new Color(0.82f, 0.88f, 0.96f, 1f);

        var actionsGo = new GameObject("Actions", typeof(RectTransform), typeof(VerticalLayoutGroup));
        actionsGo.transform.SetParent(panelRoot.transform, false);
        actionsContainer = (RectTransform)actionsGo.transform;
        SetupColumn(actionsGo.GetComponent<VerticalLayoutGroup>(), new RectOffset(), 6f);

        BuildWorkersSection();
        BuildFooter();

        panelRoot.SetActive(false);
    }

    private void BuildWorkersSection()
    {
        workersSection = new GameObject("WorkersSection", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
        workersSection.transform.SetParent(panelRoot.transform, false);
        PixelUiStyle.ApplyInset(workersSection.GetComponent<Image>());
        SetupColumn(workersSection.GetComponent<VerticalLayoutGroup>(), new RectOffset(10, 10, 10, 10), 8f);

        Transform row1 = CreateRow(workersSection.transform, "FilterRow1", 36f);
        string[] labels = { "Все", "Свободные", "Занятые" };
        for (int i = 0; i < labels.Length; i++)
        {
            var mode = (AvailabilityFilter)i;
            Button b = CreateButton(row1, labels[i], 36f, 15, Color.white, () =>
            {
                availabilityFilter = mode;
                RebuildAll(resetScroll: true);
            });
            b.GetComponent<LayoutElement>().flexibleWidth = 1f;
            availabilityButtons.Add(b);
            availabilityImages.Add((Image)b.targetGraphic);
        }
        workersCountText = CreateText(row1, 15, FontStyle.Bold, TextAnchor.MiddleRight);
        workersCountText.gameObject.AddComponent<LayoutElement>().preferredWidth = 84f;

        Transform row2 = CreateRow(workersSection.transform, "FilterRow2", 36f);
        skillModeBtn = CreateButton(row2, "Навык", 36f, 15, Color.white, () =>
        {
            skillFilterMode = (SkillFilterMode)(((int)skillFilterMode + 1) % 3);
            RebuildAll(resetScroll: true);
        });
        skillModeBtn.GetComponent<LayoutElement>().flexibleWidth = 1f;
        skillModeImg = (Image)skillModeBtn.targetGraphic;
        skillModeLabel = skillModeBtn.GetComponentInChildren<Text>();

        specificSkillBtn = CreateButton(row2, "Навык ▸", 36f, 15, Color.white, () =>
        {
            int count = Enum.GetValues(typeof(WorkSkill)).Length;
            specificSkill = (WorkSkill)(((int)specificSkill + 1) % count);
            RebuildAll(resetScroll: true);
        });
        var specLe = specificSkillBtn.GetComponent<LayoutElement>();
        specLe.minWidth = 220f;
        specLe.preferredWidth = 220f;
        specificSkillImg = (Image)specificSkillBtn.targetGraphic;
        specificSkillLabel = specificSkillBtn.GetComponentInChildren<Text>();

        var scrollGo = new GameObject("WorkersScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect), typeof(LayoutElement));
        scrollGo.transform.SetParent(workersSection.transform, false);
        workersScrollLayout = scrollGo.GetComponent<LayoutElement>();
        scrollGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.25f);

        var contentGo = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        contentGo.transform.SetParent(scrollGo.transform, false);
        workersContainer = (RectTransform)contentGo.transform;
        workersContainer.anchorMin = new Vector2(0f, 1f);
        workersContainer.anchorMax = new Vector2(1f, 1f);
        workersContainer.pivot = new Vector2(0.5f, 1f);
        workersContainer.offsetMin = Vector2.zero;
        workersContainer.offsetMax = Vector2.zero;
        SetupColumn(contentGo.GetComponent<VerticalLayoutGroup>(), new RectOffset(4, 4, 4, 4), 6f);
        contentGo.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        workersScroll = scrollGo.GetComponent<ScrollRect>();
        workersScroll.viewport = (RectTransform)scrollGo.transform;
        workersScroll.content = workersContainer;
        workersScroll.horizontal = false;
        workersScroll.movementType = ScrollRect.MovementType.Clamped;
        workersScroll.scrollSensitivity = 40f;

        Text tip = CreateText(workersSection.transform, 13, FontStyle.Normal, TextAnchor.MiddleCenter);
        tip.color = new Color(0.7f, 0.7f, 0.76f, 1f);
        tip.text = "Можно и так: выбрать жителя и нажать ПКМ по зданию";
    }

    private void BuildFooter()
    {
        Transform footer = CreateRow(panelRoot.transform, "Footer", footerHeight);

        demolishBtn = CreateButton(footer, "Снести", footerHeight, 15, new Color(0.48f, 0.26f, 0.26f, 1f), OnDemolishClicked);
        demolishBtn.GetComponent<LayoutElement>().flexibleWidth = 1f;
        demolishLabel = demolishBtn.GetComponentInChildren<Text>();

        Button close = CreateButton(footer, "Закрыть", footerHeight, 17, new Color(0.32f, 0.36f, 0.44f, 1f), Close);
        close.GetComponent<LayoutElement>().preferredWidth = 160f;
    }

    private static void SetupColumn(VerticalLayoutGroup layout, RectOffset padding, float spacing)
    {
        layout.padding = padding;
        layout.spacing = spacing;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
    }

    private static Transform CreateRow(Transform parent, string name, float height)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        SetHeight(go.GetComponent<LayoutElement>(), height);

        var layout = go.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 8f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        return go.transform;
    }

    private static void SetHeight(LayoutElement element, float height)
    {
        element.minHeight = height;
        element.preferredHeight = height;
    }

    private static void ClearChildren(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Transform child = parent.GetChild(i);
            child.SetParent(null, false);
            Destroy(child.gameObject);
        }
    }

    private Font GetFont() => font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    private Text CreateText(Transform parent, int size, FontStyle style, TextAnchor alignment)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        var t = go.GetComponent<Text>();
        t.font = GetFont();
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = alignment;
        t.color = Color.white;
        t.supportRichText = true;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        return t;
    }

    private Button CreateButton(Transform parent, string text, float height, int fontSize, Color color, UnityAction onClick)
    {
        var go = new GameObject("Btn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        SetHeight(go.GetComponent<LayoutElement>(), height);

        var image = go.GetComponent<Image>();
        var button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(onClick);
        PixelUiStyle.ApplyButton(image, button, color);

        Text label = CreateText(go.transform, fontSize, FontStyle.Normal, TextAnchor.MiddleCenter);
        var r = label.rectTransform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(10f, 2f);
        r.offsetMax = new Vector2(-10f, -2f);
        label.text = text;
        return button;
    }
}