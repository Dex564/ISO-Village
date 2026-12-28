using System;
using System.Text;
using UnityEngine;
using UnityEngine.Serialization;

[Serializable]
public class HireOption
{
    public string title = "Человек";
    public GameObject prefab;
    public int coinsCost = 25;
    [FormerlySerializedAs("breadCost")]
    public int foodCost = 5;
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

        if (ResourceService.Get(ResourceType.Coins) < option.coinsCost || ResourceService.Get(ResourceType.Food) < option.foodCost)
        {
            reason = $"Нужно: {option.coinsCost} монет и {option.foodCost} еды.";
            return false;
        }

        reason = "Готов к найму";
        return true;
    }

    public bool TryHireSettler(int optionIndex)
    {
        if (!CanHire(optionIndex, out _)) return false;

        HireOption option = hireOptions[optionIndex];

        if (!SettlerSpawner.TryFindFreeCellNear(Origin, 6, out Vector2Int spawnCell))
        {
            ScreenLog.Info("Таверна: нет свободного места для нового поселенца.");
            return false;
        }

        bool paid = ResourceService.TrySpend(new(ResourceType.Coins, option.coinsCost),new(ResourceType.Food, option.foodCost));
        if (!paid) return false;

        Settler settler = SettlerSpawner.Spawn(option.prefab, spawnCell);
        if (settler == null) return false;

        if (option.randomNames != null && option.randomNames.Length > 0)
            settler.SetDisplayName(option.randomNames[UnityEngine.Random.Range(0, option.randomNames.Length)]);

        return true;
    }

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
                sb.AppendLine($"{opt.title}: {opt.coinsCost} монет, {opt.foodCost} еды");
            }
        }

        return sb.ToString().TrimEnd();
    }
}