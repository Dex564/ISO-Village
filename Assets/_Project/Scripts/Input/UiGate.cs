using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Кому достаётся нажатие. За кадр каждую кнопку «забирает» только один обработчик.
/// Порядок задан DefaultExecutionOrder:
/// меню паузы (-100) → панель здания (-60) → стройка (-50) → выделение области (-40)
/// → список жителей (-35) → выбор мышью (-30) → приказы ПКМ (-20).
/// </summary>
public static class UiGate
{
    private static int leftFrame = -1;
    private static int rightFrame = -1;
    private static int escapeFrame = -1;

    /// <summary>Открыто окно поверх игры: мир не реагирует ни на что.</summary>
    public static bool Blocked => GamePause.IsLocked || ColonyHud.IsModalOpen || ControlsHelp.IsOpen;

    public static bool PointerOverUi => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

    public static bool LeftClickTaken => leftFrame == Time.frameCount;

    public static bool TryTakeLeftClick() => Take(ref leftFrame);
    public static bool TryTakeRightClick() => Take(ref rightFrame);
    public static bool TryTakeEscape() => Take(ref escapeFrame);

    private static bool Take(ref int frame)
    {
        if (frame == Time.frameCount) return false;
        frame = Time.frameCount;
        return true;
    }
}
