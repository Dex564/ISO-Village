using System;
using UnityEngine;

[Serializable]
public struct Amount
{
    public ResourceType type;
    public int value;
    public Amount(ResourceType type, int value) { this.type = type; this.value = value; }
}

public class EventChoice
{
    public string label;
    public Amount[] cost = Array.Empty<Amount>();   // без этого вариант недоступен
    public Amount[] gain = Array.Empty<Amount>();
    public float foodLost;          // доля запаса еды, которая пропадёт (0..1)
    public bool addSettler;         // нужен свободный дом
    public float buff = 1f;         // множитель скорости работы
    public int buffDays;
}

public class ColonyEvent
{
    public string id;
    public string title;
    public string text;
    public EventChoice[] choices;
}

/// <summary>
/// Список случайных событий. Чтобы добавить новое — добавь элемент в массив All.
/// Правило: хотя бы один вариант должен быть без цены, иначе игрок может застрять в окне.
/// </summary>
public static class ColonyEvents
{
    private static Amount[] A(ResourceType type, int value) => new[] { new Amount(type, value) };

    public static readonly ColonyEvent[] All =
    {
        new ColonyEvent
        {
            id = "food_trader", title = "Странствующий торговец",
            text = "Торговец разложил у дороги мешки с провизией.",
            choices = new[]
            {
                new EventChoice { label = "Купить 40 еды за 25 монет", cost = A(ResourceType.Coins, 25), gain = A(ResourceType.Food, 40) },
                new EventChoice { label = "Продать 20 еды за 20 монет", cost = A(ResourceType.Food, 20), gain = A(ResourceType.Coins, 20) },
                new EventChoice { label = "Отпустить с миром" }
            }
        },
        new ColonyEvent
        {
            id = "wood_trader", title = "Плотники из соседней деревни",
            text = "Им нужны доски, и они готовы платить.",
            choices = new[]
            {
                new EventChoice { label = "Отдать 40 дерева за 30 монет", cost = A(ResourceType.Wood, 40), gain = A(ResourceType.Coins, 30) },
                new EventChoice { label = "Нам самим нужнее" }
            }
        },
        new ColonyEvent
        {
            id = "refugee", title = "Путник у ворот",
            text = "Уставший путник просит принять его. Лишние руки и лишний рот.",
            choices = new[]
            {
                new EventChoice { label = "Принять (нужен свободный дом)", addSettler = true },
                new EventChoice { label = "Дать 10 еды в дорогу — жители воодушевлены (+15% на 2 дня)",
                                  cost = A(ResourceType.Food, 10), buff = 1.15f, buffDays = 2 },
                new EventChoice { label = "Отказать" }
            }
        },
        new ColonyEvent
        {
            id = "rats", title = "Крысы на складе",
            text = "Кто-то прогрыз доски и добрался до припасов.",
            choices = new[]
            {
                new EventChoice { label = "Починить склад (15 дерева)", cost = A(ResourceType.Wood, 15) },
                new EventChoice { label = "Само пройдёт (пропадёт четверть еды)", foodLost = 0.25f }
            }
        },
        new ColonyEvent
        {
            id = "feast", title = "Праздник",
            text = "Жители хотят устроить гулянье.",
            choices = new[]
            {
                new EventChoice { label = "Накрыть столы: 25 еды (+30% на 2 дня)",
                                  cost = A(ResourceType.Food, 25), buff = 1.3f, buffDays = 2 },
                new EventChoice { label = "Не время (−10% на 1 день)", buff = 0.9f, buffDays = 1 }
            }
        },
        new ColonyEvent
        {
            id = "fever", title = "Лихорадка",
            text = "Несколько жителей слегли.",
            choices = new[]
            {
                new EventChoice { label = "Купить травы за 20 монет", cost = A(ResourceType.Coins, 20) },
                new EventChoice { label = "Переждать (−30% на 2 дня)", buff = 0.7f, buffDays = 2 }
            }
        },
        new ColonyEvent
        {
            id = "vein", title = "Старый рудокоп",
            text = "Он знает, где лежит хороший камень, но не бесплатно.",
            choices = new[]
            {
                new EventChoice { label = "Заплатить 15 монет за 50 камня", cost = A(ResourceType.Coins, 15), gain = A(ResourceType.Stone, 50) },
                new EventChoice { label = "Не верить" }
            }
        }
    };

    public static ColonyEvent Find(string id)
    {
        foreach (ColonyEvent e in All)
            if (e.id == id) return e;
        return null;
    }
}
