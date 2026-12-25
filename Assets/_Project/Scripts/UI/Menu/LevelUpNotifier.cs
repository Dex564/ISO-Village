using UnityEngine;

public class LevelUpNotifier : MonoBehaviour
{
    private string message;
    private float hideAt;

    private void Start()
    {
        foreach (Settler s in Settler.All)
        {
            s.OnSkillLevelUp += HandleLevelUp;
        }
    }
    private void OnDestroy()
    {
        foreach (Settler s in Settler.All)
        {
            s.OnSkillLevelUp -= HandleLevelUp;
        }
    }

    private void HandleLevelUp(Settler settler, WorkSkill skill, int level)
    {
        message = $"Поселенец {settler.DisplayName} повысил уровень навыка {skill.DisplayName()} до {level}";
        hideAt = Time.time + 3f;
        ScreenLog.Info(message);
    }

    private void OnGUI()
    {
        if (Time.time < hideAt)
        {
            GUI.Label(new Rect(0, 400, 500, 300), message);
        }
    }
}
