public static class SettlementSave
{
    public static void Capture()
    {
        var prog = SettlementProgression.Instance;
        if (prog != null) SaveManager.Current.townHallLevel = prog.TownHallLevel;
    }

    public static void Apply()
    {
        var prog = SettlementProgression.Instance;
        if (prog != null) prog.LoadLevel(SaveManager.Current.townHallLevel);
    }
}