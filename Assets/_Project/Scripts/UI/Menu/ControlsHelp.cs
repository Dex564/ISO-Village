using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Окно «Как играть». Открывается по F1 и само при самом первом запуске.
/// Интерфейс строится из кода, поэтому в сцене настраивать ничего не нужно:
/// компонент добавляет GameBootstrap.
/// </summary>
// После остальных скриптов: в кадре закрытия окна они ещё видят паузу и не реагируют на тот же Esc
[DefaultExecutionOrder(100)]
public class ControlsHelp : MonoBehaviour
{
    private const string SeenKey = "controlsHelpSeen2";

    private const string Body =
        "<b>Цель</b> всегда написана вверху экрана. Жители едят каждый день,\n" +
        "а зимой кусты и фермы не растут и нужны дрова — запасайся заранее.\n" +
        "Лесопилка у леса и каменоломня у камней работают быстрее.\n" +
        "Монеты даёт Плавильня. Жильё позволяет нанимать жителей в Таверне.\n" +
        "Ратуша даёт перки, открывает здания и их улучшения.\n\n" +
        "<b>Камера:</b> WASD или стрелки, средняя кнопка мыши, колесо — зум\n" +
        "<b>Выбрать жителя или здание:</b> ЛКМ     <b>Список жителей:</b> L\n" +
        "<b>Приказ жителю:</b> ПКМ по клетке, ресурсу или зданию (назначить)\n" +
        "<b>Приказ в очередь:</b> Shift + ПКМ     <b>Авторабота жителя:</b> F\n" +
        "<b>Метки добычи:</b> T — камень, Y — кусты, U — деревья,\n" +
        "        выделить область ЛКМ; X или Ctrl — снимать метки\n" +
        "<b>Убрать кусты под стройку:</b> C (насовсем)\n" +
        "<b>Стройка:</b> B, выбор — Q / E, повернуть — R, отмена — ПКМ\n" +
        "<b>Склад:</b> Tab\n" +
        "<b>Пауза:</b> Пробел (приказы доступны)     <b>Скорость:</b> 1 – 5\n" +
        "<b>Отмена / меню:</b> Esc";

    public static bool IsOpen { get; private set; }

    private GameObject window;

    private void Start()
    {
        BuildUi();

        if (PlayerPrefs.GetInt(SeenKey, 0) == 0) Open();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F1))
        {
            if (IsOpen) Close();
            else Open();
        }
        else if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
        {
            Close();
        }
    }

    private void Open()
    {
        GamePause.Lock(this);
        window.SetActive(true);
        IsOpen = true;
    }

    private void Close()
    {
        window.SetActive(false);
        IsOpen = false;
        GamePause.Unlock(this);

        PlayerPrefs.SetInt(SeenKey, 1);
        PlayerPrefs.Save();
    }

    private void OnDestroy()
    {
        IsOpen = false;
        GamePause.Unlock(this);
    }

    private void BuildUi()
    {
        var canvasGo = new GameObject("ControlsHelpCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100; // поверх остальных окон

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Маленькая подпись в правом нижнем углу
        Text hint = CreateText(canvasGo.transform, "F1 — управление", 20, TextAnchor.LowerRight);
        RectTransform hintRect = hint.rectTransform;
        hintRect.anchorMin = hintRect.anchorMax = hintRect.pivot = new Vector2(1f, 0f);
        hintRect.anchoredPosition = new Vector2(-16f, 12f);
        hintRect.sizeDelta = new Vector2(300f, 30f);

        // Затемнение на весь экран: заодно не пропускает клики в игру
        window = new GameObject("Window", typeof(RectTransform), typeof(Image));
        window.transform.SetParent(canvasGo.transform, false);
        Stretch((RectTransform)window.transform, 0f);
        window.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

        // Высота окна подстраивается под текст
        var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        panel.transform.SetParent(window.transform, false);
        ((RectTransform)panel.transform).sizeDelta = new Vector2(980f, 0f);
        var layout = panel.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(40, 40, 32, 32);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        panel.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        PixelUiStyle.ApplyPanel(panel.GetComponent<Image>());

        CreateText(panel.transform, Body + "\n\n<color=#FFD27D>F1 или Esc — закрыть</color>", 24, TextAnchor.MiddleLeft);

        window.SetActive(false);
    }

    private static Text CreateText(Transform parent, string content, int size, TextAnchor alignment)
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
        text.text = content;
        return text;
    }

    private static void Stretch(RectTransform rect, float padding)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padding, padding);
        rect.offsetMax = new Vector2(-padding, -padding);
    }
}
