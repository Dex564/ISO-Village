using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.Events;

public class BuildingInteractionUI : MonoBehaviour
{
    private enum AvailabilityFilter { All, Free, Busy }
    private enum SkillFilterMode { BuildingSkill, AllSkills, SpecificSkill }

    private static BuildingInteractionUI instance;

    public bool IsOpen => panelRoot != null && panelRoot.activeSelf;
    public static bool IsAnyOpen => instance != null && instance.IsOpen;

    [Header("Ссылки")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private PlacementSystem placement;
    [SerializeField] private AreaSelector areaSelector;
    [SerializeField] private Font font;

    [Header("Размеры интерфейса")]
    [SerializeField] private float panelWidth = 640f;
    [SerializeField] private float maxPanelHeight = 780f;
    [SerializeField] private float minPanelHeight = 220f;
    [SerializeField] private float actionButtonHeight = 40f;
    [SerializeField] private float workerRowHeight = 62f;
    [SerializeField] private float footerHeight = 44f;

    private const float TitleHeight = 38f;

    private GameObject panelRoot;
    private RectTransform panelRect;
    private VerticalLayoutGroup rootLayout;
    private Text titleText;
    private Text statusText;
    private LayoutElement statusLayout;

    private GameObject actionsSection;
    private RectTransform actionsContainer;

    private GameObject workersSection;
    private LayoutElement workersSectionLayout;
    private RectTransform workersContainer;
    private ScrollRect workersScroll;
    private Text workersCountText;

    private readonly List<Button> availabilityButtons = new();
    private readonly List<Image> availabilityImages = new();
    private Button skillModeBtn;
    private Image skillModeImg;
    private Text skillModeLabel;
    private Button specificSkillBtn;
    private Image specificSkillImg;
    private Text specificSkillLabel;

    private GameObject footerSection;
    private Button demolishBtn;
    private Text demolishLabel;

    private BuildingInteractable selectedBuilding;
    private BuildingSpawner cachedSpawner;
    private bool confirmDemolish;

    private AvailabilityFilter availabilityFilter = AvailabilityFilter.All;
    private SkillFilterMode skillFilterMode = SkillFilterMode.BuildingSkill;
    private WorkSkill specificSkill = WorkSkill.Mining;

    private readonly List<Settler> filteredWorkers = new();

    private void Awake()
    {
        instance = this;
        if (mainCamera == null) mainCamera = Camera.main;
        cachedSpawner = FindAnyObjectByType<BuildingSpawner>();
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
        availabilityFilter = AvailabilityFilter.All;
        skillFilterMode = SkillFilterMode.BuildingSkill;
        specificSkill = building != null ? building.RequiredSkill : WorkSkill.Mining;

        panelRoot.SetActive(true);
        RebuildAll(resetScroll: true);
    }

    public void Close()
    {
        selectedBuilding = null;
        panelRoot.SetActive(false);
    }

    private void RebuildAll(bool resetScroll = false)
    {
        if (selectedBuilding == null) return;

        titleText.text = selectedBuilding.BuildingTitle;
        string status = selectedBuilding.GetStatusText();
        statusText.text = status;

        float statusHeight = CalculateStatusHeight(status);
        statusLayout.minHeight = statusHeight;
        statusLayout.preferredHeight = statusHeight;

        int actionCount = RebuildActions();
        bool hasWorkers = selectedBuilding.CanAssignWorker;

        RebuildWorkerFilters(hasWorkers);
        int workerCount = hasWorkers ? RebuildWorkersList(resetScroll) : 0;
        RefreshDemolishButton();

        RecalculatePanelSize(statusHeight, actionCount, hasWorkers, workerCount);

        LayoutRebuilder.ForceRebuildLayoutImmediate(panelRect);
        if (resetScroll && workersScroll != null)
            workersScroll.verticalNormalizedPosition = 1f;
    }

    private void RecalculatePanelSize(float statusHeight, int actionCount, bool hasWorkers, int workerCount)
    {
        int visibleSections = 2; // title + status
        float sectionsHeight = TitleHeight + statusHeight;

        if (actionCount > 0)
        {
            visibleSections++;
            float actionsH = actionCount * actionButtonHeight + Mathf.Max(0, actionCount - 1) * 6f;
            sectionsHeight += actionsH;
        }

        // Footer
        visibleSections++;
        sectionsHeight += footerHeight;

        float chromeAndSpacing = rootLayout.padding.vertical + rootLayout.spacing * (visibleSections - 1);

        if (!hasWorkers)
        {
            workersSectionLayout.flexibleHeight = 0f;
            workersSectionLayout.minHeight = 0f;
            workersSectionLayout.preferredHeight = 0f;

            float total = Mathf.Clamp(sectionsHeight + chromeAndSpacing, minPanelHeight, maxPanelHeight);
            panelRect.sizeDelta = new Vector2(panelWidth, total);
            return;
        }

        visibleSections++;
        chromeAndSpacing = rootLayout.padding.vertical + rootLayout.spacing * (visibleSections - 1);

        float filterChrome = 10f * 2 + 36f * 2 + 8f * 2 + 12f; // padding + 2 rows + spacing + scroll margin
        float desiredRowsHeight = Mathf.Max(1, workerCount) * workerRowHeight + Mathf.Max(0, workerCount - 1) * 6f;
        float desiredWorkersHeight = filterChrome + Mathf.Clamp(desiredRowsHeight, 120f, 380f);

        float desiredTotal = sectionsHeight + chromeAndSpacing + desiredWorkersHeight;
        float clampedTotal = Mathf.Clamp(desiredTotal, minPanelHeight, maxPanelHeight);

        float availableWorkersHeight = Mathf.Max(220f, clampedTotal - sectionsHeight - chromeAndSpacing);
        workersSectionLayout.flexibleHeight = 1f;
        workersSectionLayout.minHeight = 220f;
        workersSectionLayout.preferredHeight = availableWorkersHeight;

        panelRect.sizeDelta = new Vector2(panelWidth, clampedTotal);
    }

    private int RebuildActions()
    {
        ClearChildren(actionsContainer);
        int count = 0;

        if (selectedBuilding is TownHallBuilding)
        {
            var prog = SettlementProgression.Instance;
            var cost = prog != null ? prog.GetNextUpgradeCost() : null;
            if (cost != null)
            {
                CreateSimpleButton(actionsContainer, "Улучшить поселение", actionButtonHeight, 17,
                    new Color(0.28f, 0.56f, 0.36f, 1f), true, () =>
                    {
                        if (prog.TryUpgradeTownHall()) RebuildAll();
                    });
                count++;
            }
        }

        if (selectedBuilding is TavernBuilding tavern && tavern.HireOptions != null)
        {
            for (int i = 0; i < tavern.HireOptions.Length; i++)
            {
                int idx = i;
                HireOption option = tavern.HireOptions[idx];
                bool canHire = tavern.CanHire(idx, out string reason);

                string title = string.IsNullOrWhiteSpace(option.title) ? "Поселенец" : option.title.Trim();
                string label = canHire ? title : $"{title} ({reason})";

                CreateSimpleButton(actionsContainer, label, actionButtonHeight, 16,
                    new Color(0.32f, 0.48f, 0.65f, 1f), canHire, () =>
                    {
                        if (tavern.TryHireSettler(idx)) RebuildAll();
                    });
                count++;
            }
        }

        if (selectedBuilding.CanAssignWorker && selectedBuilding.AssignedWorker != null)
        {
            CreateSimpleButton(actionsContainer, $"Снять рабочего: {selectedBuilding.AssignedWorker.DisplayName}",
                actionButtonHeight, 16, new Color(0.62f, 0.38f, 0.24f, 1f), true, () =>
                {
                    selectedBuilding.UnassignWorker();
                    RebuildAll();
                });
            count++;
        }

        actionsSection.SetActive(count > 0);
        return count;
    }

    private void RebuildWorkerFilters(bool show)
    {
        workersSection.SetActive(show);
        if (!show) return;

        Color activeColor = new Color(0.82f, 0.62f, 0.22f, 1f);
        Color idleColor = new Color(0.28f, 0.34f, 0.44f, 1f);

        for (int i = 0; i < availabilityButtons.Count; i++)
        {
            var mode = (AvailabilityFilter)i;
            bool isSelected = availabilityFilter == mode;
            PixelUiStyle.ApplyButton(availabilityImages[i], availabilityButtons[i], isSelected ? activeColor : idleColor);
        }

        WorkSkill activeSkill = GetActiveSkillFilter();
        string skillName = activeSkill.DisplayName();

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

    private WorkSkill GetActiveSkillFilter()
    {
        return skillFilterMode == SkillFilterMode.SpecificSkill
            ? specificSkill
            : selectedBuilding.RequiredSkill;
    }

    private int RebuildWorkersList(bool resetScroll = false)
    {
        ClearChildren(workersContainer);
        filteredWorkers.Clear();

        WorkSkill targetSkill = GetActiveSkillFilter();

        for (int i = 0; i < Settler.All.Count; i++)
        {
            Settler s = Settler.All[i];
            if (s == null || s == selectedBuilding.AssignedWorker) continue;

            bool isBusy = s.HasAssignedWorkplace;
            if (availabilityFilter == AvailabilityFilter.Free && isBusy) continue;
            if (availabilityFilter == AvailabilityFilter.Busy && !isBusy) continue;

            if (skillFilterMode != SkillFilterMode.AllSkills)
            {
                if (s.GetMaxLevel(targetSkill) <= 0) continue;
            }

            filteredWorkers.Add(s);
        }

        filteredWorkers.Sort((a, b) =>
        {
            int lvlA = a.Skills.GetLevel(targetSkill);
            int lvlB = b.Skills.GetLevel(targetSkill);
            int cmp = lvlB.CompareTo(lvlA);
            if (cmp != 0) return cmp;

            int freeCmp = a.HasAssignedWorkplace.CompareTo(b.HasAssignedWorkplace);
            if (freeCmp != 0) return freeCmp;

            return string.Compare(a.DisplayName, b.DisplayName, StringComparison.CurrentCulture);
        });

        workersCountText.text = $"{filteredWorkers.Count} / {Settler.All.Count}";

        Font f = GetFont();
        for (int i = 0; i < filteredWorkers.Count; i++)
            CreateWorkerRow(workersContainer, f, filteredWorkers[i], targetSkill);

        if (filteredWorkers.Count == 0)
        {
            var empty = CreateText(workersContainer, f, 16, FontStyle.Italic, 40f, TextAnchor.MiddleCenter);
            empty.color = new Color(0.75f, 0.75f, 0.8f, 1f);
            empty.text = "Нет подходящих поселенцев.";
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(workersContainer);
        if (resetScroll && workersScroll != null)
            workersScroll.verticalNormalizedPosition = 1f;

        return filteredWorkers.Count;
    }

    private void CreateWorkerRow(Transform parent, Font f, Settler settler, WorkSkill skill)
    {
        var row = new GameObject("WorkerRow", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        row.transform.SetParent(parent, false);

        var le = row.GetComponent<LayoutElement>();
        le.minHeight = workerRowHeight;
        le.preferredHeight = workerRowHeight;
        le.flexibleHeight = 0f;

        PixelUiStyle.ApplyInset(row.GetComponent<Image>());

        var hl = row.GetComponent<HorizontalLayoutGroup>();
        hl.padding = new RectOffset(10, 10, 6, 6);
        hl.spacing = 10f;
        hl.childAlignment = TextAnchor.MiddleLeft;
        hl.childControlWidth = true;
        hl.childControlHeight = true;
        hl.childForceExpandWidth = false;
        hl.childForceExpandHeight = true;

        var infoGo = new GameObject("Info", typeof(RectTransform), typeof(Text), typeof(LayoutElement));
        infoGo.transform.SetParent(row.transform, false);
        var infoLe = infoGo.GetComponent<LayoutElement>();
        infoLe.minWidth = 0f;
        infoLe.flexibleWidth = 1f;

        var infoText = infoGo.GetComponent<Text>();
        infoText.font = f;
        infoText.fontSize = 14;
        infoText.alignment = TextAnchor.MiddleLeft;
        infoText.color = Color.white;
        infoText.supportRichText = true;
        infoText.raycastTarget = false;
        infoText.horizontalOverflow = HorizontalWrapMode.Wrap;
        infoText.verticalOverflow = VerticalWrapMode.Truncate;
        infoText.resizeTextForBestFit = true;
        infoText.resizeTextMinSize = 11;
        infoText.resizeTextMaxSize = 14;

        int lvl = settler.Skills.GetLevel(skill);
        int maxLvl = Mathf.Max(1, settler.GetMaxLevel(skill));
        string race = settler.Race != null ? settler.Race.raceName : "—";
        string busyBadge = settler.HasAssignedWorkplace
            ? $"<color=#FFD27D>Занят: {settler.AssignedWorkplace.BuildingTitle}</color>"
            : "<color=#8CFF8C>Свободен</color>";

        infoText.text = $"<b>{settler.DisplayName}</b> <color=#C8C8C8>({race})</color> • {skill.DisplayName()} <b>{lvl}/{maxLvl}</b>\n{busyBadge}";

        bool isBusy = settler.HasAssignedWorkplace;
        string btnLabel = isBusy ? "Перевести" : "Назначить";
        Color btnColor = isBusy ? new Color(0.55f, 0.46f, 0.24f, 1f) : new Color(0.26f, 0.54f, 0.36f, 1f);

        Settler capture = settler;
        var btnLe = CreateSimpleButton(row.transform, btnLabel, 42f, 14, btnColor, true, () =>
        {
            selectedBuilding.AssignWorker(capture);
            RebuildAll();
        }).GetComponent<LayoutElement>();
        btnLe.minWidth = 120f;
        btnLe.preferredWidth = 140f;
        btnLe.flexibleWidth = 0f;
    }

    private void RefreshDemolishButton()
    {
        demolishLabel.text = confirmDemolish ? "Точно снести?" : "Снести (50%)";
        PixelUiStyle.ApplyButton(
            (Image)demolishBtn.targetGraphic,
            demolishBtn,
            confirmDemolish ? new Color(0.82f, 0.24f, 0.24f, 1f) : new Color(0.48f, 0.26f, 0.26f, 1f)
        );
    }

    private void CycleSkillMode()
    {
        skillFilterMode = skillFilterMode switch
        {
            SkillFilterMode.BuildingSkill => SkillFilterMode.AllSkills,
            SkillFilterMode.AllSkills => SkillFilterMode.SpecificSkill,
            _ => SkillFilterMode.BuildingSkill
        };
        RebuildWorkerFilters(true);
        int cnt = RebuildWorkersList(resetScroll: true);
        RecalculatePanelSize(CalculateStatusHeight(statusText.text), actionsContainer.childCount, true, cnt);
    }

    private void CycleSpecificSkill()
    {
        var values = (WorkSkill[])Enum.GetValues(typeof(WorkSkill));
        int idx = Array.IndexOf(values, specificSkill);
        specificSkill = values[(idx + 1) % values.Length];
        RebuildWorkerFilters(true);
        int cnt = RebuildWorkersList(resetScroll: true);
        RecalculatePanelSize(CalculateStatusHeight(statusText.text), actionsContainer.childCount, true, cnt);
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
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(panelWidth, minPanelHeight);

        var panelImg = panelRoot.GetComponent<Image>();
        PixelUiStyle.ApplyPanel(panelImg);
        panelImg.raycastTarget = true;

        rootLayout = panelRoot.AddComponent<VerticalLayoutGroup>();
        rootLayout.padding = new RectOffset(20, 20, 18, 18);
        rootLayout.spacing = 10f;
        rootLayout.childControlWidth = true;
        rootLayout.childControlHeight = true;
        rootLayout.childForceExpandWidth = true;
        rootLayout.childForceExpandHeight = false;

        Font f = GetFont();

        titleText = CreateText(panelRoot.transform, f, 26, FontStyle.Bold, TitleHeight, TextAnchor.MiddleLeft);
        statusText = CreateText(panelRoot.transform, f, 18, FontStyle.Normal, 48f, TextAnchor.UpperLeft);
        statusLayout = statusText.GetComponent<LayoutElement>();

        actionsSection = new GameObject("ActionsSection", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        actionsSection.transform.SetParent(panelRoot.transform, false);
        actionsContainer = (RectTransform)actionsSection.transform;
        var al = actionsSection.GetComponent<VerticalLayoutGroup>();
        al.spacing = 6f;
        al.childControlWidth = true;
        al.childControlHeight = true;
        al.childForceExpandWidth = true;
        al.childForceExpandHeight = false;
        actionsSection.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        workersSection = new GameObject("WorkersSection", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(LayoutElement));
        workersSection.transform.SetParent(panelRoot.transform, false);
        PixelUiStyle.ApplyInset(workersSection.GetComponent<Image>());
        workersSectionLayout = workersSection.GetComponent<LayoutElement>();

        var wl = workersSection.GetComponent<VerticalLayoutGroup>();
        wl.padding = new RectOffset(10, 10, 10, 10);
        wl.spacing = 8f;
        wl.childControlWidth = true;
        wl.childControlHeight = true;
        wl.childForceExpandWidth = true;
        wl.childForceExpandHeight = false;

        var filterRow1 = new GameObject("FilterRow1", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        filterRow1.transform.SetParent(workersSection.transform, false);
        var f1Le = filterRow1.GetComponent<LayoutElement>();
        f1Le.minHeight = 36f;
        f1Le.preferredHeight = 36f;
        f1Le.flexibleHeight = 0f;
        var f1 = filterRow1.GetComponent<HorizontalLayoutGroup>();
        f1.spacing = 6f;
        f1.childControlWidth = true;
        f1.childControlHeight = true;
        f1.childForceExpandWidth = false;
        f1.childForceExpandHeight = false;

        string[] availLabels = { "Все", "Свободные", "Занятые" };
        for (int i = 0; i < availLabels.Length; i++)
        {
            var mode = (AvailabilityFilter)i;
            var btn = CreateSimpleButton(filterRow1.transform, availLabels[i], 36f, 15, Color.white, true, () =>
            {
                availabilityFilter = mode;
                RebuildAll(resetScroll: true);
            });
            btn.GetComponent<LayoutElement>().flexibleWidth = 1f;
            availabilityButtons.Add(btn);
            availabilityImages.Add((Image)btn.targetGraphic);
        }

        workersCountText = CreateText(filterRow1.transform, f, 15, FontStyle.Bold, 36f, TextAnchor.MiddleRight);
        var countLe = workersCountText.GetComponent<LayoutElement>();
        countLe.minWidth = 84f;
        countLe.preferredWidth = 84f;
        countLe.flexibleWidth = 0f;

        var filterRow2 = new GameObject("FilterRow2", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        filterRow2.transform.SetParent(workersSection.transform, false);
        var f2Le = filterRow2.GetComponent<LayoutElement>();
        f2Le.minHeight = 36f;
        f2Le.preferredHeight = 36f;
        f2Le.flexibleHeight = 0f;
        var f2 = filterRow2.GetComponent<HorizontalLayoutGroup>();
        f2.spacing = 6f;
        f2.childControlWidth = true;
        f2.childControlHeight = true;
        f2.childForceExpandWidth = false;
        f2.childForceExpandHeight = false;

        skillModeBtn = CreateSimpleButton(filterRow2.transform, "Навык", 36f, 15, Color.white, true, CycleSkillMode);
        skillModeBtn.GetComponent<LayoutElement>().flexibleWidth = 1f;
        skillModeImg = (Image)skillModeBtn.targetGraphic;
        skillModeLabel = skillModeBtn.GetComponentInChildren<Text>();

        specificSkillBtn = CreateSimpleButton(filterRow2.transform, "Навык ▸", 36f, 15, Color.white, true, CycleSpecificSkill);
        var specLe = specificSkillBtn.GetComponent<LayoutElement>();
        specLe.minWidth = 200f;
        specLe.preferredWidth = 200f;
        specLe.flexibleWidth = 0f;
        specificSkillImg = (Image)specificSkillBtn.targetGraphic;
        specificSkillLabel = specificSkillBtn.GetComponentInChildren<Text>();

        var scrollGo = new GameObject("WorkersScroll", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect), typeof(LayoutElement));
        scrollGo.transform.SetParent(workersSection.transform, false);
        var sLe = scrollGo.GetComponent<LayoutElement>();
        sLe.flexibleHeight = 1f;
        sLe.minHeight = 110f;
        scrollGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.25f);

        var contentGo = new GameObject("WorkersContent", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        contentGo.transform.SetParent(scrollGo.transform, false);
        workersContainer = (RectTransform)contentGo.transform;
        workersContainer.anchorMin = new Vector2(0f, 1f);
        workersContainer.anchorMax = new Vector2(1f, 1f);
        workersContainer.pivot = new Vector2(0.5f, 1f);
        workersContainer.offsetMin = Vector2.zero;
        workersContainer.offsetMax = Vector2.zero;

        var cl = contentGo.GetComponent<VerticalLayoutGroup>();
        cl.padding = new RectOffset(4, 4, 4, 4);
        cl.spacing = 6f;
        cl.childControlWidth = true;
        cl.childControlHeight = true;
        cl.childForceExpandWidth = true;
        cl.childForceExpandHeight = false;

        var cf = contentGo.GetComponent<ContentSizeFitter>();
        if (cf == null) cf = contentGo.AddComponent<ContentSizeFitter>();
        cf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        cf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        workersScroll = scrollGo.GetComponent<ScrollRect>();
        workersScroll.viewport = (RectTransform)scrollGo.transform;
        workersScroll.content = workersContainer;
        workersScroll.horizontal = false;
        workersScroll.vertical = true;
        workersScroll.movementType = ScrollRect.MovementType.Clamped;
        workersScroll.scrollSensitivity = 40f;

        footerSection = new GameObject("Footer", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        footerSection.transform.SetParent(panelRoot.transform, false);
        var footerLe = footerSection.GetComponent<LayoutElement>();
        footerLe.minHeight = footerHeight;
        footerLe.preferredHeight = footerHeight;
        footerLe.flexibleHeight = 0f;

        var fl = footerSection.GetComponent<HorizontalLayoutGroup>();
        fl.spacing = 10f;
        fl.childControlHeight = true;
        fl.childForceExpandHeight = true;

        demolishBtn = CreateSimpleButton(footerSection.transform, "Снести (50%)", footerHeight, 17,
            new Color(0.48f, 0.26f, 0.26f, 1f), true, () =>
            {
                if (!confirmDemolish)
                {
                    confirmDemolish = true;
                    RefreshDemolishButton();
                    return;
                }
                if (cachedSpawner == null) cachedSpawner = FindAnyObjectByType<BuildingSpawner>();
                cachedSpawner?.Demolish(selectedBuilding);
                Close();
            });
        demolishBtn.GetComponent<LayoutElement>().flexibleWidth = 1f;
        demolishLabel = demolishBtn.GetComponentInChildren<Text>();

        var closeBtn = CreateSimpleButton(footerSection.transform, "Закрыть", footerHeight, 17,
            new Color(0.62f, 0.28f, 0.28f, 1f), true, Close);
        closeBtn.GetComponent<LayoutElement>().preferredWidth = 160f;

        panelRoot.SetActive(false);
    }

    private float CalculateStatusHeight(string text)
    {
        float contentWidth = Mathf.Max(100f, panelWidth - 40f);
        var settings = statusText.GetGenerationSettings(new Vector2(contentWidth, 0f));
        float ppu = Mathf.Max(0.01f, statusText.pixelsPerUnit);
        float preferred = statusText.cachedTextGeneratorForLayout.GetPreferredHeight(text ?? string.Empty, settings) / ppu;
        return Mathf.Clamp(preferred + 8f, 28f, 150f);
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

    private Text CreateText(Transform parent, Font f, int size, FontStyle style, float height, TextAnchor alignment)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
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
        t.supportRichText = true;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        return t;
    }

    private Button CreateSimpleButton(Transform parent, string text, float height, int fontSize, Color bgColor, bool interactable, UnityAction onClick)
    {
        var go = new GameObject("Btn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        var le = go.GetComponent<LayoutElement>();
        le.minHeight = height;
        le.preferredHeight = height;
        le.flexibleHeight = 0f;

        var img = go.GetComponent<Image>();
        img.raycastTarget = true;

        var btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        btn.interactable = interactable;
        btn.onClick.AddListener(onClick);
        PixelUiStyle.ApplyButton(img, btn, bgColor);

        var lblGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
        lblGo.transform.SetParent(go.transform, false);
        var r = (RectTransform)lblGo.transform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(10f, 2f);
        r.offsetMax = new Vector2(-10f, -2f);

        var t = lblGo.GetComponent<Text>();
        t.font = GetFont();
        t.fontSize = fontSize;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        t.raycastTarget = false;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = 11;
        t.resizeTextMaxSize = fontSize;
        t.text = text;
        return btn;
    }
}