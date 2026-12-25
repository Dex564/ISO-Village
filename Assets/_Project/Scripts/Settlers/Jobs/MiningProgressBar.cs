using UnityEngine;

public class MiningProgressBar : MonoBehaviour
{
    [Header("Настройки")]
    [SerializeField] private Settler settler;
    [SerializeField] private string containerName = "MiningBars";
    [SerializeField] private bool autoAboveSprite = true;
    [SerializeField] private float topMargin = 0.15f;
    [SerializeField] private Vector3 offset = new Vector3(0f, 0.85f, 0f);
    [SerializeField] private Vector2 size = new Vector2(0.7f, 0.1f);
    [SerializeField] private float padding = 0.02f;

    [Header("Цвета")]
    [SerializeField] private Color bgColor = new Color(0.1f, 0.1f, 0.1f, 0.85f);
    [SerializeField] private Color fillColor = new Color(0.95f, 0.78f, 0.2f, 1f);

    [Header("Сортировка")]
    [SerializeField] private bool renderOnTopLayer = true;
    [SerializeField] private string sortingLayerName = "Overlay";
    [SerializeField] private int sortingOrder = 50;

    private GameObject barRoot;
    private SpriteRenderer fillRenderer;
    private ResourceNode cachedTarget;
    private SpriteRenderer[] cachedTargetRenderers;
    private static Sprite whiteSprite;
    private static Transform barsContainer;

    private void Awake()
    {
        if (settler == null) settler = GetComponent<Settler>();
        CreateBar();
        barRoot.SetActive(false);
    }

    private void LateUpdate()
    {
        if (settler == null || !settler.IsMining || settler.MiningTarget == null)
        {
            if (barRoot.activeSelf) barRoot.SetActive(false);
            cachedTarget = null;
            cachedTargetRenderers = null;
            return;
        }

        if (!barRoot.activeSelf) barRoot.SetActive(true);

        if (cachedTarget != settler.MiningTarget)
        {
            cachedTarget = settler.MiningTarget;
            cachedTargetRenderers = cachedTarget.GetComponentsInChildren<SpriteRenderer>();
        }

        barRoot.transform.position = GetBarPosition();

        float progress = settler.MiningProgress;
        float maxWidth = size.x - padding * 2f;
        float width = maxWidth * progress;

        fillRenderer.transform.localScale = new Vector3(width, size.y - padding * 2f, 1f);
        fillRenderer.transform.localPosition = new Vector3(-maxWidth * 0.5f + width * 0.5f, 0f, 0f);
    }

    private Vector3 GetBarPosition()
    {
        if (autoAboveSprite && cachedTargetRenderers != null && cachedTargetRenderers.Length > 0)
        {
            bool hasBounds = false;
            Bounds bounds = default;

            for (int i = 0; i < cachedTargetRenderers.Length; i++)
            {
                SpriteRenderer sr = cachedTargetRenderers[i];
                if (sr == null || !sr.enabled) continue;

                if (!hasBounds)
                {
                    bounds = sr.bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(sr.bounds);
                }
            }

            if (hasBounds)
                return new Vector3(bounds.center.x, bounds.max.y + topMargin, cachedTarget.transform.position.z);
        }

        return cachedTarget.transform.position + offset;
    }

    private void OnDestroy()
    {
        if (barRoot != null) Destroy(barRoot);
    }

    private void CreateBar()
    {
        EnsureWhiteSprite();

        barRoot = new GameObject($"MiningBar_{name}");
        barRoot.transform.SetParent(GetBarsContainer(), false);

        var bg = new GameObject("BG");
        bg.transform.SetParent(barRoot.transform, false);
        bg.transform.localScale = new Vector3(size.x, size.y, 1f);
        var bgSr = bg.AddComponent<SpriteRenderer>();
        bgSr.sprite = whiteSprite;
        bgSr.color = bgColor;
        ApplySorting(bgSr, 0);

        var fill = new GameObject("Fill");
        fill.transform.SetParent(barRoot.transform, false);
        fillRenderer = fill.AddComponent<SpriteRenderer>();
        fillRenderer.sprite = whiteSprite;
        fillRenderer.color = fillColor;
        ApplySorting(fillRenderer, 1);
    }

    private Transform GetBarsContainer()
    {
        if (barsContainer == null)
        {
            string rootName = string.IsNullOrWhiteSpace(containerName) ? "MiningBars" : containerName;
            GameObject existing = GameObject.Find(rootName);
            barsContainer = existing != null
                ? existing.transform
                : new GameObject(rootName).transform;
        }

        return barsContainer;
    }

    private void ApplySorting(SpriteRenderer sr, int orderOffset)
    {
        if (renderOnTopLayer && SortingLayer.layers.Length > 0)
        {
            sr.sortingLayerName = SortingLayer.layers[SortingLayer.layers.Length - 1].name;
            sr.sortingOrder = Mathf.Max(sortingOrder, 10000) + orderOffset;
            return;
        }

        if (System.Array.Exists(SortingLayer.layers, l => l.name == sortingLayerName))
            sr.sortingLayerName = sortingLayerName;
        sr.sortingOrder = sortingOrder + orderOffset;
    }

    private static void EnsureWhiteSprite()
    {
        if (whiteSprite != null) return;
        var tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        whiteSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
    }
}