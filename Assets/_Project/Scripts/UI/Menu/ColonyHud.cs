using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Интерфейс колонии: верхняя панель, окно события, затемнение ночью и зимой,
/// подсказка у курсора при стройке. Всё создаётся из кода.
/// </summary>
public class ColonyHud : MonoBehaviour
{
    private static readonly string[] SeasonNames = { "Весна", "Лето", "Осень", "Зима" };
    private static readonly Color NightColor = new Color(0.03f, 0.05f, 0.2f, 0.5f);
    private static readonly Color DuskColor = new Color(0.55f, 0.22f, 0.05f, 0.18f);
    private static readonly Color DayColor = new Color(0.55f, 0.22f, 0.05f, 0f);
    private static readonly Color WinterDayColor = new Color(0.75f, 0.85f, 1f, 0.16f);

    public static bool IsModalOpen { get; private set; }
    private static ColonyHud instance;

    public const float TopWidth = 880f;
    private const float TopMinHeight = 170f;
    private const float ChoiceStep = 76f;

    /// <summary>Сколько места сверху занимает панель (нужно соседним панелям).</summary>
    public static float TopPanelHeight { get; private set; } = TopMinHeight;

    private ColonyLife life;
    private Image tint;
    private Image dayBar;
    private Text info;
    private Text cursorHint;
    private Transform canvas;
    private Transform modalCanvas;
    private GameObject modal;
    private readonly Queue<System.Action> pendingModals = new();
    private RectTransform topRect;
    private Text autoPauseLabel;
    private float nextRefresh;
    private readonly StringBuilder sb = new StringBuilder(300);

    private Button pauseBtn;
    private readonly Dictionary<int, Button> speedButtons = new();

    public void Init(ColonyLife owner)
    {
        instance = this;
        life = owner;
        BuildUi();
        if (SettlementProgression.Instance != null)
            SettlementProgression.Instance.OnProgressionChanged += RefreshSoon;
    }

    private void RefreshSoon() => nextRefresh = 0f;

    private void OnDestroy()
    {
        GamePause.OnStateChanged -= RefreshSpeedButtons;
        if (SettlementProgression.Instance != null)
            SettlementProgression.Instance.OnProgressionChanged -= RefreshSoon;
        GamePause.Unlock(this);
        if (instance == this) instance = null;
        IsModalOpen = false;
    }

    private void Update()
    {
        if (life == null) return;

        ColonyData data = ColonyLife.Data;
        tint.color = SkyColor(data.dayProgress, ColonyLife.Season);
        dayBar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(data.dayProgress), 1f);

        if (Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.25f;
        info.text = BuildText(data);

        // Панель растёт вместе с текстом, чтобы строки не обрезались
        float height = Mathf.Max(TopMinHeight, info.preferredHeight + 40f);
        topRect.sizeDelta = new Vector2(TopWidth, height);
        TopPanelHeight = height;
    }

    // 0..0.55 — день, 0.55..0.7 — закат, 0.7..0.92 — ночь, дальше рассвет
    private static Color SkyColor(float t, Season season)
    {
        Color day = season == Season.Winter ? WinterDayColor : DayColor;

        if (t < 0.55f) return day;
        if (t < 0.7f) return Color.Lerp(day, DuskColor, (t - 0.55f) / 0.15f);
        if (t < 0.78f) return Color.Lerp(DuskColor, NightColor, (t - 0.7f) / 0.08f);
        if (t < 0.92f) return NightColor;
        return Color.Lerp(NightColor, day, (t - 0.92f) / 0.08f);
    }

    private string BuildText(ColonyData data)
    {
        int people = Settler.All.Count;
        int food = ResourceService.Get(ResourceType.Food);
        int perDay = people * ColonyRules.FoodPerSettler;
        int untilWinter = ColonyRules.DaysUntilWinter(data.day);
        SettlementProgression prog = SettlementProgression.Instance;

        sb.Clear();
        sb.Append("<b>Год ").Append(ColonyRules.YearOf(data.day))
          .Append("  •  ").Append(SeasonNames[(int)ColonyLife.Season])
          .Append("  •  День ").Append(data.day).Append("</b>   ×").Append(GamePause.Speed).Append('\n');

        sb.Append("Жители ").Append(people);
        if (prog != null)
            sb.Append('/').Append(prog.PopulationCap)
              .Append("   •   ").Append(prog.LevelTitle(prog.TownHallLevel)).Append(" (ур. ").Append(prog.TownHallLevel).Append(')');
        sb.Append("   •   Еда ").Append(food).Append(" (−").Append(perDay).Append(" в день)\n");

        if (untilWinter > 0)
        {
            int winterFood = perDay * ColonyRules.DaysPerSeason;
            int winterWood = people * ColonyRules.WinterWoodPerSettler * ColonyRules.DaysPerSeason;
            sb.Append("До зимы дней: ").Append(untilWinter)
              .Append(". Нужно запасти еды ").Append(winterFood)
              .Append(", дерева ").Append(winterWood).Append('\n');
        }
        else
        {
            sb.Append("<color=#BFD8FF>Зима: дров нужно ").Append(people * ColonyRules.WinterWoodPerSettler)
              .Append(" в день</color>\n");
        }

        float multiplier = ColonyLife.WorkMultiplier;
        if (!Mathf.Approximately(multiplier, 1f))
        {
            sb.Append(multiplier < 1f ? "<color=#FF7B6B>" : "<color=#8CFF8C>")
              .Append("Скорость работы ").Append(Mathf.RoundToInt(multiplier * 100f)).Append('%');
            if (data.hungryDays > 0) sb.Append(" • голод");
            if (data.cold) sb.Append(" • холод");
            float perk = ColonyLife.SettlementMultiplier;
            if (perk > 1f) sb.Append(" • ратуша +").Append(Mathf.RoundToInt((perk - 1f) * 100f)).Append('%');
            sb.Append("</color>\n");
        }

        if (data.buffDaysLeft > 0 && !Mathf.Approximately(data.buffMultiplier, 1f))
        {
            int percent = Mathf.RoundToInt((data.buffMultiplier - 1f) * 100f);
            sb.Append("Эффект события: ").Append(percent > 0 ? "+" : "").Append(percent)
              .Append("%, дней: ").Append(data.buffDaysLeft).Append('\n');
        }

        if (!string.IsNullOrEmpty(data.lastDawn))
            sb.Append("<color=#B8B8C4>").Append(data.lastDawn).Append("</color>\n");

        if (GamePause.IsPaused && !GamePause.IsLocked)
            sb.Append("<color=#FF9C7A>Пауза: приказы и стройка доступны</color>\n");

        ColonyGoal goal = life.CurrentGoal;
        if (goal != null)
        {
            sb.Append("<color=#FFD27D>Цель: ").Append(goal.text).Append("  (")
              .Append(Mathf.Min(goal.progress(), goal.target)).Append('/').Append(goal.target).Append(")</color>");
        }
        else
        {
            sb.Append("<color=#FFD27D>Все цели выполнены</color>");
        }
        return sb.ToString();
    }

    // ---------- Окно события ----------

    public void ShowEvent(ColonyEvent e)
    {
        var buttons = new (string, string, System.Action)[e.choices.Length];
        for (int i = 0; i < e.choices.Length; i++)
        {
            EventChoice choice = e.choices[i];
            buttons[i] = (choice.label, life.GetBlockReason(choice), () => life.Choose(choice));
        }
        ShowModal(e.title, e.text, buttons);
    }

    public void ShowVictory()
    {
        ShowModal("Победа!", "Ваша деревня стала настоящим городом. Можно играть дальше и строить сколько угодно.",
            new (string, string, System.Action)[] { ("Играть дальше", null, () => { }) });
    }

    private void ShowModal(string title, string text, (string label, string blockReason, System.Action onClick)[] buttons)
    {
        // Окна встают в очередь: новое не должно стирать событие без ответа
        if (modal != null)
        {
            pendingModals.Enqueue(() => ShowModal(title, text, buttons));
            return;
        }

        IsModalOpen = true;
        GamePause.Lock(this);

        // Затемнение на весь экран не пропускает клики в игру
        modal = CreateImage(modalCanvas, "Modal", new Color(0f, 0f, 0f, 0.55f)).gameObject;
        Stretch((RectTransform)modal.transform, 0f);

        Image panel = CreateImage(modal.transform, "Panel", Color.white);
        PixelUiStyle.ApplyPanel(panel);
        float height = 230f + buttons.Length * ChoiceStep;
        panel.rectTransform.sizeDelta = new Vector2(860f, height);

        Text header = CreateText(panel.transform, 34, TextAnchor.MiddleCenter);
        header.text = title;
        Place(header.rectTransform, height / 2f - 50f, 800f, 50f);

        Text body = CreateText(panel.transform, 24, TextAnchor.MiddleCenter);
        body.text = text;
        Place(body.rectTransform, height / 2f - 125f, 780f, 90f);

        for (int i = 0; i < buttons.Length; i++)
        {
            var (label, blockReason, onClick) = buttons[i];
            bool enabled = blockReason == null;

            Image image = CreateImage(panel.transform, "Choice", Color.white);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            PixelUiStyle.ApplyButton(image, button, new Color(0.32f, 0.48f, 0.65f, 1f));
            button.interactable = enabled;
            button.onClick.AddListener(() =>
            {
                CloseModal();
                onClick();
                if (modal == null && pendingModals.Count > 0) pendingModals.Dequeue()();
            });
            Place(image.rectTransform, height / 2f - 215f - i * ChoiceStep, 780f, 68f);

            Text caption = CreateText(image.transform, 20, TextAnchor.MiddleCenter);
            caption.text = enabled ? label : $"{label}\n<color=#FFB0A0>{blockReason}</color>";
            Stretch(caption.rectTransform, 6f);
        }
    }

    private void CloseModal()
    {
        if (modal == null) return;

        Destroy(modal);
        modal = null;
        IsModalOpen = false;
        GamePause.Unlock(this);     // пауза игрока, если была, остаётся
    }

    // ---------- Подсказка у курсора ----------

    public static void ShowCursorHint(string text)
    {
        if (instance == null) return;

        bool show = !string.IsNullOrEmpty(text);
        instance.cursorHint.gameObject.SetActive(show);
        if (!show) return;

        instance.cursorHint.text = text;

        // У правого и нижнего края подсказка разворачивается внутрь экрана
        Vector3 mouse = Input.mousePosition;
        bool left = mouse.x > Screen.width * 0.7f;
        bool up = mouse.y < Screen.height * 0.25f;
        RectTransform rt = instance.cursorHint.rectTransform;
        rt.pivot = new Vector2(left ? 1f : 0f, up ? 0f : 1f);
        instance.cursorHint.alignment = up
            ? (left ? TextAnchor.LowerRight : TextAnchor.LowerLeft)
            : (left ? TextAnchor.UpperRight : TextAnchor.UpperLeft);
        rt.position = mouse + new Vector3(left ? -24f : 24f, up ? 24f : -24f, 0f);
    }

    // ---------- Построение интерфейса ----------

    private void BuildUi()
    {
        // Отдельный холст под всеми окнами: цвет неба не должен красить интерфейс
        Transform sky = CreateCanvas("SkyCanvas", -10);
        tint = CreateImage(sky, "Tint", DayColor);
        tint.raycastTarget = false;
        Stretch(tint.rectTransform, 0f);

        canvas = CreateCanvas("ColonyCanvas", 40);
        modalCanvas = CreateCanvas("EventCanvas", 90);

        Image top = CreateImage(canvas, "TopPanel", Color.white);
        PixelUiStyle.ApplyPanel(top);
        RectTransform rect = top.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -10f);
        rect.sizeDelta = new Vector2(TopWidth, TopMinHeight);
        topRect = rect;

        info = CreateText(top.transform, 21, TextAnchor.UpperLeft);
        RectTransform infoRect = info.rectTransform;
        infoRect.anchorMin = Vector2.zero;
        infoRect.anchorMax = Vector2.one;
        infoRect.offsetMin = new Vector2(18f, 20f);
        infoRect.offsetMax = new Vector2(-300f, -16f);

        BuildSpeedControls(top.transform);

        Image track = CreateImage(top.transform, "DayTrack", new Color(0f, 0f, 0f, 0.5f));
        RectTransform trackRect = track.rectTransform;
        trackRect.anchorMin = new Vector2(0f, 0f);
        trackRect.anchorMax = new Vector2(1f, 0f);
        trackRect.offsetMin = new Vector2(14f, 8f);
        trackRect.offsetMax = new Vector2(-14f, 14f);

        dayBar = CreateImage(track.transform, "DayBar", new Color(1f, 0.82f, 0.35f, 1f));
        Stretch(dayBar.rectTransform, 0f);

        cursorHint = CreateText(canvas, 22, TextAnchor.UpperLeft);
        cursorHint.rectTransform.pivot = new Vector2(0f, 1f);
        cursorHint.rectTransform.sizeDelta = new Vector2(560f, 96f);
        cursorHint.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
        cursorHint.gameObject.SetActive(false);
    }

    private Transform CreateCanvas(string name, int order)
    {
        var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);

        var c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = order;

        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        return go.transform;
    }

    private static Image CreateImage(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        return image;
    }

    private static Text CreateText(Transform parent, int size, TextAnchor alignment)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);

        var text = go.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        text.supportRichText = true;
        return text;
    }

    private static void Stretch(RectTransform rect, float padding)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padding, padding);
        rect.offsetMax = new Vector2(-padding, -padding);
    }

    private static void Place(RectTransform rect, float y, float width, float height)
    {
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private void BuildSpeedControls(Transform parent)
    {
        var row = new GameObject("SpeedRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        row.transform.SetParent(parent, false);

        var rt = (RectTransform)row.transform;
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-14f, -14f);
        rt.sizeDelta = new Vector2(276f, 36f);

        var hl = row.GetComponent<HorizontalLayoutGroup>();
        hl.spacing = 6f;
        hl.childControlWidth = true;
        hl.childControlHeight = true;
        hl.childForceExpandWidth = true;
        hl.childForceExpandHeight = true;

        pauseBtn = MakeSpeedButton(row.transform, "❚❚", () => GamePause.TogglePause());

        foreach (int spd in GamePause.Speeds)
        {
            int captured = spd;
            speedButtons[spd] = MakeSpeedButton(row.transform, $"×{spd}", () =>
            {
                if (IsModalOpen) return;
                GamePause.Set(false);
                GamePause.SetSpeed(captured);
            });
        }

        Button autoPause = MakeSpeedButton(parent, "", () =>
        {
            ColonyLife.AutoPauseOnWarnings = !ColonyLife.AutoPauseOnWarnings;
            RefreshAutoPause();
        });
        var apRect = (RectTransform)autoPause.transform;
        apRect.anchorMin = apRect.anchorMax = apRect.pivot = new Vector2(1f, 1f);
        apRect.anchoredPosition = new Vector2(-14f, -56f);
        apRect.sizeDelta = new Vector2(276f, 32f);
        autoPauseLabel = autoPause.GetComponentInChildren<Text>();
        autoPauseLabel.fontSize = 16;
        RefreshAutoPause();

        GamePause.OnStateChanged -= RefreshSpeedButtons;
        GamePause.OnStateChanged += RefreshSpeedButtons;
        RefreshSpeedButtons(GamePause.IsPaused, GamePause.Speed);
    }

    private void RefreshAutoPause() =>
        autoPauseLabel.text = ColonyLife.AutoPauseOnWarnings ? "Автопауза при угрозе: вкл" : "Автопауза при угрозе: выкл";

    private Button MakeSpeedButton(Transform parent, string label, System.Action onClick)
    {
        Image img = CreateImage(parent, "SpeedBtn", Color.white);
        var btn = img.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        PixelUiStyle.ApplyButton(img, btn, new Color(0.32f, 0.48f, 0.65f, 1f));
        btn.onClick.AddListener(() => onClick());

        Text t = CreateText(img.transform, 18, TextAnchor.MiddleCenter);
        t.text = label;
        Stretch(t.rectTransform, 2f);
        return btn;
    }

    private void RefreshSpeedButtons(bool paused, int speed)
    {
        if (pauseBtn != null)
            pauseBtn.GetComponent<Image>().color = paused
                ? new Color(0.85f, 0.45f, 0.35f, 1f)
                : new Color(0.28f, 0.34f, 0.44f, 1f);

        nextRefresh = 0f;   // строка о паузе обновляется сразу

        foreach (var kv in speedButtons)
        {
            bool active = !paused && kv.Key == speed;
            kv.Value.GetComponent<Image>().color = active
                ? new Color(0.85f, 0.68f, 0.28f, 1f)
                : new Color(0.28f, 0.34f, 0.44f, 1f);
        }
    }
}