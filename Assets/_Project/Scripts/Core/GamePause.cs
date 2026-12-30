using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Две независимые причины остановить время:
/// пауза игрока (Пробел) — приказы и стройка при этом работают,
/// и блокировки окон (меню, событие, справка) — пока есть хоть одна, мир не принимает ввод.
/// </summary>
public static class GamePause
{
    public static readonly int[] Speeds = { 1, 2, 3, 5, 10 };

    private static readonly HashSet<object> locks = new HashSet<object>();
    private static bool userPaused;

    public static bool IsPaused => userPaused || locks.Count > 0;
    public static bool IsLocked => locks.Count > 0;
    public static int Speed { get; private set; } = 1;

    public static event Action<bool, int> OnStateChanged;

    /// <summary>Пауза игрока. Блокировки окон она не снимает.</summary>
    public static void Set(bool paused)
    {
        userPaused = paused;
        Apply();
    }

    public static void TogglePause() => Set(!userPaused);

    public static void Lock(object owner)
    {
        if (locks.Add(owner)) Apply();
    }

    public static void Unlock(object owner)
    {
        if (locks.Remove(owner)) Apply();
    }

    /// <summary>Вызывается при загрузке и выгрузке мира.</summary>
    public static void Reset()
    {
        locks.Clear();
        userPaused = false;
        Speed = 1;
        Apply();
    }

    public static void SetSpeed(int speed)
    {
        Speed = NormalizeSpeed(speed);
        Apply();
    }

    public static void CycleSpeed()
    {
        int idx = Array.IndexOf(Speeds, Speed);
        SetSpeed(Speeds[(idx + 1) % Speeds.Length]);
    }

    private static int NormalizeSpeed(int speed)
    {
        int best = Speeds[0];
        for (int i = 0; i < Speeds.Length; i++)
            if (Speeds[i] <= speed) best = Speeds[i];
        return best;
    }

    private static void Apply()
    {
        Time.timeScale = IsPaused ? 0f : Speed;
        OnStateChanged?.Invoke(IsPaused, Speed);
    }
}
