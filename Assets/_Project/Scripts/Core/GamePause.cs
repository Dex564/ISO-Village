using System;
using UnityEngine;

public static class GamePause
{
    public static readonly int[] Speeds = { 1, 2, 3, 5, 10 };

    public static bool IsPaused { get; private set; }
    public static int Speed { get; private set; } = 1;

    public static event Action<bool, int> OnStateChanged;

    public static void Set(bool paused)
    {
        IsPaused = paused;
        ApplyTimeScale();
        OnStateChanged?.Invoke(IsPaused, Speed);
    }

    public static void TogglePause() => Set(!IsPaused);

    public static void SetSpeed(int speed)
    {
        Speed = NormalizeSpeed(speed);
        ApplyTimeScale();
        OnStateChanged?.Invoke(IsPaused, Speed);
    }

    public static void CycleSpeed()
    {
        int idx = Array.IndexOf(Speeds, Speed);
        int next = Speeds[(idx + 1 + Speeds.Length) % Speeds.Length];
        SetSpeed(next);
    }

    private static int NormalizeSpeed(int speed)
    {
        if (speed <= 1) return 1;
        int best = Speeds[0];
        for (int i = 0; i < Speeds.Length; i++)
        {
            if (Speeds[i] <= speed) best = Speeds[i];
        }
        return best;
    }

    private static void ApplyTimeScale()
    {
        Time.timeScale = IsPaused ? 0f : Speed;
    }
}