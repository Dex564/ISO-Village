using UnityEngine;

/// <summary>
/// «Жизнь» колонии: идёт время, на рассвете расходуются припасы, случаются события, выполняются цели.
/// Числа и формулы — в ColonyRules, тексты событий — в ColonyEvents, цели — в ColonyGoals.
/// Компонент добавляет GameBootstrap после загрузки мира.
/// </summary>
public class ColonyLife : MonoBehaviour
{
    public static ColonyData Data => SaveManager.Current.colony;
    public static Season Season => ColonyRules.SeasonOf(Data.day);
    public static float WorkMultiplier => ColonyRules.WorkMultiplier(Data);

    private static readonly string[] Names = { "Ива", "Мирон", "Дарья", "Тихон", "Злата", "Фрол", "Весна", "Лука" };

    private GameObject[] settlerPrefabs;
    private ColonyHud hud;
    private float goalCheckTimer;
    private int initFrame;
    private bool pendingShown;

    public void Init(GameObject[] prefabs)
    {
        settlerPrefabs = prefabs;

        if (Data.day == 0)  // новый мир или сохранение до появления сезонов
        {
            Data.day = 1;
            ResourceService.Add(ResourceType.Food, ColonyRules.StartFood);
        }

        hud = gameObject.AddComponent<ColonyHud>();
        hud.Init(this);

        initFrame = Time.frameCount;
        RestoreMarks();
        SaveManager.OnBeforeSave += CaptureMarks;
    }

    private void OnDestroy()
    {
        SaveManager.OnBeforeSave -= CaptureMarks;
    }

    // Пометки «добывать» теперь переживают перезапуск: без этого пришлось бы помечать кусты заново
    private static void CaptureMarks()
    {
        Data.marked.Clear();
        if (JobBoard.Instance == null) return;

        foreach (ResourceNode node in JobBoard.Instance.Designated)
            if (node != null) Data.marked.Add(node.CellPos);
    }

    private static void RestoreMarks()
    {
        WorldMap map = WorldMap.Instance;
        if (map == null || JobBoard.Instance == null) return;

        foreach (Vector2Int pos in Data.marked)
        {
            Cell cell = map.GetCell(pos);
            if (cell == null || cell.Occupant == null) continue;
            JobBoard.Instance.Designate(cell.Occupant.GetComponent<ResourceNode>());
        }
    }

    private void Update()
    {
        // Событие, на которое не ответили до выхода из игры.
        // Ждём кадр: дома регистрируются в своих Start, а без них «нет свободного дома».
        if (!pendingShown && Time.frameCount > initFrame)
        {
            pendingShown = true;
            ColonyEvent pending = ColonyEvents.Find(Data.pendingEventId);
            if (pending != null) hud.ShowEvent(pending);
        }

        HandleSpeedKeys();

        // На паузе deltaTime = 0, поэтому отдельная проверка времени не нужна
        Data.dayProgress += Time.deltaTime / ColonyRules.DaySeconds;
        if (Data.dayProgress >= 1f)
        {
            Data.dayProgress -= 1f;
            NewDay();
        }

        goalCheckTimer -= Time.deltaTime;
        if (goalCheckTimer <= 0f)
        {
            goalCheckTimer = 0.5f;
            CheckGoal();
        }
    }

    private static void HandleSpeedKeys()
    {
        if (ColonyHud.IsModalOpen || ControlsHelp.IsOpen) return;

        if (Input.GetKeyDown(KeyCode.Alpha1)) GamePause.SetSpeed(1);
        if (Input.GetKeyDown(KeyCode.Alpha2)) GamePause.SetSpeed(2);
        if (Input.GetKeyDown(KeyCode.Alpha3)) GamePause.SetSpeed(3);
        if (Input.GetKeyDown(KeyCode.Space)) GamePause.TogglePause();
    }

    private void NewDay()
    {
        Season before = Season;
        DawnReport report = ColonyRules.ResolveDawn(Data, Settler.All.Count,
            ResourceService.Get(ResourceType.Food), ResourceService.Get(ResourceType.Wood));

        ResourceService.Add(ResourceType.Food, -report.foodEaten);
        ResourceService.Add(ResourceType.Wood, -report.woodBurned);

        ScreenLog.Info($"Рассвет дня {Data.day}. Съедено еды: {report.foodEaten}." +
                       (report.woodBurned > 0 ? $" Сожжено дров: {report.woodBurned}." : ""));
        if (report.hungry) ScreenLog.Error("Еды не хватило! Жители голодают и работают вдвое медленнее.");
        if (report.cold) ScreenLog.Error("Не хватило дров! Жители мёрзнут.");
        if (report.someoneLeaves) SettlerLeaves();
        if (Season != before) ScreenLog.Warn(SeasonMessage(Season));

        if (Data.day % ColonyRules.EventEveryDays == 0) StartRandomEvent();

        SaveManager.Save();
    }

    private static string SeasonMessage(Season season)
    {
        switch (season)
        {
            case Season.Summer: return "Наступило лето: фермы растут быстрее.";
            case Season.Autumn: return "Наступила осень. Пора делать запасы на зиму!";
            case Season.Winter: return "Зима! Фермы и кусты не растут, по ночам нужны дрова.";
            default: return "Пришла весна.";
        }
    }

    // Уходит последний из списка, но только тот, без кого колония не останется без сборщиков еды
    private void SettlerLeaves()
    {
        Settler leaving = null;
        for (int i = Settler.All.Count - 1; i >= 0; i--)
        {
            Settler s = Settler.All[i];
            if (s.GetMaxLevel(WorkSkill.Foraging) == 0) { leaving = s; break; }
        }
        if (leaving == null) leaving = Settler.All[Settler.All.Count - 1];

        ScreenLog.Error($"{leaving.DisplayName} уходит из поселения: нечего есть.");

        if (leaving.HasAssignedWorkplace) leaving.AssignedWorkplace.UnassignWorker(leaving);
        if (SelectionManager.Instance != null && SelectionManager.Instance.Selected == leaving)
            SelectionManager.Instance.Select(null);

        leaving.gameObject.SetActive(false);    // сразу исчезает из Settler.All
        Destroy(leaving.gameObject);
    }

    // ---------- События ----------

    private void StartRandomEvent()
    {
        ColonyEvent[] all = ColonyEvents.All;
        ColonyEvent next;
        do next = all[Random.Range(0, all.Length)];
        while (next.id == Data.lastEventId);

        Data.pendingEventId = next.id;
        Data.lastEventId = next.id;
        hud.ShowEvent(next);
    }

    public bool CanChoose(EventChoice choice)
    {
        foreach (Amount a in choice.cost)
            if (ResourceService.Get(a.type) < a.value) return false;

        if (!choice.addSettler) return true;

        SettlementProgression prog = SettlementProgression.Instance;
        return prog == null || Settler.All.Count < prog.PopulationCap;
    }

    public void Choose(EventChoice choice)
    {
        if (!CanChoose(choice)) return;

        foreach (Amount a in choice.cost) ResourceService.Add(a.type, -a.value);
        foreach (Amount a in choice.gain) ResourceService.Add(a.type, a.value);

        if (choice.foodLost > 0f)
            ResourceService.Add(ResourceType.Food, -Mathf.RoundToInt(ResourceService.Get(ResourceType.Food) * choice.foodLost));

        if (choice.buffDays > 0)
        {
            Data.buffMultiplier = choice.buff;
            Data.buffDaysLeft = choice.buffDays;
        }

        if (choice.addSettler) AddSettler();

        Data.pendingEventId = null;
    }

    private void AddSettler()
    {
        if (settlerPrefabs == null || settlerPrefabs.Length == 0) return;
        if (!SettlerSpawner.TryFindFreeCellNear(Vector2Int.zero, 12, out Vector2Int cell)) return;

        Settler s = SettlerSpawner.Spawn(settlerPrefabs[Random.Range(0, settlerPrefabs.Length)], cell);
        if (s != null) s.SetDisplayName(Names[Random.Range(0, Names.Length)]);
    }

    // ---------- Цели ----------

    public ColonyGoal CurrentGoal =>
        Data.goalIndex < ColonyGoals.All.Length ? ColonyGoals.All[Data.goalIndex] : null;

    private void CheckGoal()
    {
        ColonyGoal goal = CurrentGoal;
        if (goal == null || goal.progress() < goal.target) return;

        foreach (Amount a in goal.reward) ResourceService.Add(a.type, a.value);
        ScreenLog.Warn($"Цель выполнена: {goal.text}. Награда: " +
                       $"{goal.reward[0].type.DisplayName()} +{goal.reward[0].value}");
        Data.goalIndex++;

        if (CurrentGoal == null) hud.ShowVictory();
    }
}
