public enum ResourceType
{
    Coins = 0,
    Wood = 1,
    Stone = 2,
    Food = 3,
    Wheat = 4
}

public static class ResourceNames
{
    public static string DisplayName(this ResourceType type)
    {
        switch (type)
        {
            case ResourceType.Coins: return "Монеты";
            case ResourceType.Wood: return "Дерево";
            case ResourceType.Stone: return "Камень";
            case ResourceType.Food: return "Еда";
            case ResourceType.Wheat: return "Пшеница";
            default: return type.ToString();
        }
    }
}
