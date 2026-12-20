using System;
using System.Text;
using UnityEngine;

[Serializable]
public class HireOption
{
    public string title = "Человек";
    public GameObject prefab;
    public int coinsCost = 25;
    public int breadCost = 5;
    public string[] randomNames = { "Олаф", "Хельга", "Бьорн", "Астрид" };
}

public class TavernBuilding : BuildingInteractable
{
    [Header("Варианты найма")]
    [SerializeField] private HireOption[] hireOptions;

    public HireOption[] HireOptions => hireOptions;

    private void Awake()
    {
        canAssignWorker = false;
    }

    public bool CanHire(int optionIndex, out string reason)
    {
        if (hireOptions == null || optionIndex < 0 || optionIndex >= hireOptions.Length)
        {
            reason = "Неверный тип поселенца.";
            return false;
        }

        HireOption option = hireOptions[optionIndex];
        if (option.prefab == null)
        {
            reason = $"Не назначен префаб для: {option.title}.";
            return false;
        }

        var prog = SettlementProgression.Instance;
        if (prog != null && Settler.All.Count >= prog.PopulationCap)
        {
            reason = "Нет свободных домов! Постройте жильё.";
            return false;
        }

        if (ResourceService.Get(ResourceType.Coins) < option.coinsCost ||
            ResourceService.Get(ResourceType.Bread) < option.breadCost)
        {
            reason = $"Нужно: {option.coinsCost} монет и {option.breadCost} хлеба.";
            return false;
        }

        reason = "Готов к найму";
        return true;
    }

    public bool TryHireSettler(int optionIndex)
    {
        if (!CanHire(optionIndex, out _)) return false;

        HireOption option = hireOptions[optionIndex];

        if (!SettlerSpawner.TryFindFreeCellNear(OriginCell, 6, out Vector2Int spawnCell))
        {
            Debug.Log("Таверна: нет свободного места для нового поселенца.");
            return false;
        }

        bool paid = ResourceService.TrySpend(
            new(ResourceType.Coins, option.coinsCost),
            new(ResourceType.Bread, option.breadCost)
        );
        if (!paid) return false;

        Settler settler = SettlerSpawner.Spawn(option.prefab, spawnCell);
        if (settler == null) return false;

        if (option.randomNames != null && option.randomNames.Length > 0)
            settler.name = option.randomNames[UnityEngine.Random.Range(0, option.randomNames.Length)];

        return true;
    }

    // Оставлены для совместимости, чтобы старый UI не сломался сразу
    public bool CanHire(out string reason) => CanHire(0, out reason);
    public bool TryHireSettler() => TryHireSettler(0);

    public override string GetStatusText()
    {
        var prog = SettlementProgression.Instance;
        int cur = Settler.All.Count;
        int max = prog != null ? prog.PopulationCap : 3;

        var sb = new StringBuilder();
        sb.AppendLine($"Население: {cur}/{max}");

        if (hireOptions != null)
        {
            for (int i = 0; i < hireOptions.Length; i++)
            {
                var opt = hireOptions[i];
                sb.AppendLine($"{opt.title}: {opt.coinsCost} монет, {opt.breadCost} хлеба");
            }
        }

        return sb.ToString().TrimEnd();
    }
}