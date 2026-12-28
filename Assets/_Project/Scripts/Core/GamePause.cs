using UnityEngine;

/// <summary>
/// Одно общее место, где хранится «стоит ли игра на паузе».
/// Time.timeScale = 0 останавливает только время: Update и клики продолжают работать,
/// поэтому скрипты с вводом сами проверяют GamePause.IsPaused.
/// </summary>
public static class GamePause
{
    public static bool IsPaused { get; private set; }
    public static int Speed { get; private set; } = 1;  // клавиши 1, 2, 3

    public static void Set(bool paused)
    {
        IsPaused = paused;
        Time.timeScale = paused ? 0f : Speed;
    }

    public static void SetSpeed(int speed)
    {
        Speed = speed;
        Set(IsPaused);
    }
}
