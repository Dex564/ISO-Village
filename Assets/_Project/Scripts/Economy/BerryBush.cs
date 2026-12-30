using UnityEngine;

[RequireComponent(typeof(ResourceNode))]
public class BerryBush : MonoBehaviour
{
    [SerializeField] private Sprite emptyBushSprite;
    [SerializeField] private Sprite ripeBushSprite;
    [SerializeField] private float regrowSeconds = 60f;
    [SerializeField] private int regrowAmount = 15;

    private ResourceNode node;
    private SpriteRenderer sr;
    private float regrowTimer;
    private bool isRegrowing;

    public float RegrowLeft => isRegrowing ? regrowTimer : 0f;

    public void RestoreRegrow(float secondsLeft)
    {
        StartRegrow();
        if (secondsLeft > 0f) regrowTimer = secondsLeft;
    }

    private void Awake()
    {
        node = GetComponent<ResourceNode>();
        sr = GetComponentInChildren<SpriteRenderer>();
    }

    private void Update()
    {
        if (node == null) return;

        // Зимой ягод нет; весной куст отрастает не сразу
        if (ColonyLife.Season == Season.Winter)
        {
            if (!node.IsDepleted) node.SetRemaining(0);
            if (!isRegrowing) StartRegrow();
            regrowTimer = regrowSeconds * 0.5f;
            return;
        }

        // Пометку «добывать» не снимаем: когда ягоды вырастут, их снова соберут
        if (!isRegrowing && node.IsDepleted) StartRegrow();

        if (isRegrowing)
        {
            regrowTimer -= Time.deltaTime;
            if (regrowTimer <= 0f)
            {
                isRegrowing = false;
                node.SetRemaining(regrowAmount);
                if (sr != null && ripeBushSprite != null) sr.sprite = ripeBushSprite;
            }
        }
    }

    private void StartRegrow()
    {
        isRegrowing = true;
        regrowTimer = regrowSeconds;
        if (sr != null && emptyBushSprite != null) sr.sprite = emptyBushSprite;
    }
}
