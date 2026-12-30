using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasGroup))]
public class BuildModeBar : MonoBehaviour
{
    [Header("Элементы UI")]
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text hintText;

    [Header("Позиция и слой")]
    [SerializeField] private int canvasSortingOrder = 50;
    [SerializeField] private float bottomMargin = 56f;
    [SerializeField] private Vector2 barSize = new Vector2(820f, 112f);

    [Header("Анимация появления")]
    [SerializeField] private float fadeSpeed = 10f;

    [Header("Текст подсказки")]
    [SerializeField]
    private string controlsHint = "<color=#FFD27D>[ЛКМ]</color> Поставить   •   " + "<color=#FFD27D>[Q / E]</color> Выбор   •   " + "<color=#FFD27D>[R]</color> Повернуть   •   " + "<color=#FFD27D>[B]</color> Выйти";

    private CanvasGroup canvasGroup;
    private float targetAlpha;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        canvasGroup.alpha = 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
        targetAlpha = 0f;

        ApplyBottomLayout();

        // Текст подсказки сохранён в сцене, поэтому новую клавишу дописываем здесь
        if (hintText != null)
            hintText.text = controlsHint + "   •   <color=#FFD27D>[ПКМ / Esc]</color> Отмена";
    }

    private void ApplyBottomLayout()
    {
        Canvas parentCanvas = GetComponentInParent<Canvas>();
        if (parentCanvas != null)
        {
            parentCanvas.overrideSorting = true;
            parentCanvas.sortingOrder = canvasSortingOrder;
        }

        if (transform is RectTransform rt)
        {
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, bottomMargin);
            rt.sizeDelta = new Vector2(barSize.x, Mathf.Max(barSize.y, 136f));   // цена и описание в две строки
        }
    }

    private void Update()
    {
        if (Mathf.Approximately(canvasGroup.alpha, targetAlpha)) return;

        canvasGroup.alpha = Mathf.MoveTowards(
            canvasGroup.alpha,
            targetAlpha,
            fadeSpeed * Time.unscaledDeltaTime
        );
    }

    public void Show(string buildingName, string description, Sprite icon = null)
    {
        UpdateInfo(buildingName, description, icon);
        targetAlpha = 1f;
    }

    public void UpdateInfo(string buildingName, string description, Sprite icon = null)
    {
        if (titleText != null)
            titleText.text = buildingName;

        if (descriptionText != null)
        {
            descriptionText.overflowMode = TextOverflowModes.Ellipsis;
            descriptionText.text = string.IsNullOrEmpty(description) ? "" : description;
        }

        if (iconImage != null)
        {
            iconImage.sprite = icon;
            iconImage.gameObject.SetActive(icon != null);
        }
    }

    public void Hide()
    {
        targetAlpha = 0f;
    }
}