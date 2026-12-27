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

    private void Awake()
    {
        node = GetComponent<ResourceNode>();
        sr = GetComponentInChildren<SpriteRenderer>();
    }

    private void Update()
    {
        if (node == null) return;

        if (!isRegrowing && node.Remaining <= 1)
        {
            isRegrowing = true;
            regrowTimer = regrowSeconds;
            if (sr != null && emptyBushSprite != null) sr.sprite = emptyBushSprite;
            if (JobBoard.Instance != null) JobBoard.Instance.Cancel(node);
        }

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
}