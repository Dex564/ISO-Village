using UnityEngine;

public class TavernBuilding : BuildingInteractable
{
    [Header("Наём поселенцев")]
    [SerializeField] private GameObject settlerPrefab;
    [SerializeField] private int hireCoinsCost = 25;
    [SerializeField] private int hireBreadCost = 5;
    [SerializeField] private string[] randomNames = { "Олаф", "Хельга", "Бьорн", "Астрид", "Ингвар", "Фрейя" };

    private void Awake()
    {
        canAssignWorker = false;
    }

    public bool CanHire(out string reason)
    {
        var prog = SettlementProgression.Instance;
        if (prog != null && Settler.All.Count >= prog.PopulationCap)
        {
            reason = "Нет свободных домов! Постройте жильё.";
            return false;
        }

        if (ResourceService.Get(ResourceType.Coins) < hireCoinsCost ||
            ResourceService.Get(ResourceType.Bread) < hireBreadCost)
        {
            reason = $"Нужно: {hireCoinsCost} монет и {hireBreadCost} хлеба.";
            return false;
        }

        reason = "Готов к найму";
        return true;
    }

    public bool TryHireSettler()
    {
        if (!CanHire(out _)) return false;

        bool paid = ResourceService.TrySpend(
            new(ResourceType.Coins, hireCoinsCost),
            new(ResourceType.Bread, hireBreadCost)
        );
        if (!paid) return false;

        WorldMap map = WorldMap.Instance;
        Vector2Int spawnCell = OriginCell + Vector2Int.down;
        Vector3 worldPos = map != null ? map.CellToWorld(spawnCell) : transform.position;

        GameObject go = Instantiate(settlerPrefab, worldPos, Quaternion.identity);
        if (randomNames.Length > 0)
            go.name = randomNames[Random.Range(0, randomNames.Length)];

        return true;
    }

    public override string GetStatusText()
    {
        var prog = SettlementProgression.Instance;
        int cur = Settler.All.Count;
        int max = prog != null ? prog.PopulationCap : 3;
        CanHire(out string status);
        return $"Население: {cur}/{max}\nСтоимость найма: {hireCoinsCost} монет, {hireBreadCost} хлеба\n({status})";
    }
}