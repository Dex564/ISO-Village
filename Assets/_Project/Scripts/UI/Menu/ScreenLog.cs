using UnityEngine;

public static class ScreenLog
{
    private static ScreenLogPanel panel;

    private static ScreenLogPanel EnsurePanel()
    {
        if (panel != null) return panel;

        panel = Object.FindAnyObjectByType<ScreenLogPanel>();
        if (panel == null)
        {
            Debug.LogWarning("[ScreenLog] ScreenLogPanel не найден.");
        }
        return panel;
    }

    // Предупреждения и ошибки держатся дольше обычных сообщений
    public static void Info(string message) => Write(message, new Color(0.92f, 0.92f, 0.92f), 1f);
    public static void Warn(string message) => Write(message, new Color(1.00f, 0.82f, 0.35f), 2.5f);
    public static void Error(string message) => Write(message, new Color(1.00f, 0.38f, 0.38f), 2.5f);

    private static void Write(string message, Color color, float lifetimeScale)
    {
        var p = EnsurePanel();
        if (p != null) p.AddMessage(message, color, lifetimeScale);
    }
}