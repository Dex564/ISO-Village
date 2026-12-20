using System;
using System.Collections.Generic;
using UnityEngine;

public static class SkillProgression
{
    public const int StartLevel = 1;

    public static float XpToNext(int level)
    {
        return 20f * level;
    }

    public static float SpeedMultiplier(int level)
    {
        return 1f + 0.1f * (Mathf.Max(1, level) - 1);
    }
}

[Serializable]
public class SkillState
{
    public WorkSkill skill;
    public int level = SkillProgression.StartLevel;
    public float xp;
}

[Serializable]
public class SettlerSkills
{
    [SerializeField] private List<SkillState> states = new List<SkillState>();

    public IReadOnlyList<SkillState> All => states;

    public void EnsureFor(RaceData race)
    {
        foreach (WorkSkill skill in Enum.GetValues(typeof(WorkSkill)))
        {
            bool allowed = race == null || race.GetMaxLevel(skill) >= SkillProgression.StartLevel;
            SkillState s = Get(skill);

            if (!allowed)
            {
                if (s != null) states.Remove(s);
                continue;
            }

            if (s == null) states.Add(new SkillState { skill = skill });
            else if (race != null) s.level = Mathf.Clamp(s.level, SkillProgression.StartLevel, race.GetMaxLevel(skill));
        }
    }

    public SkillState Get(WorkSkill skill)
    {
        foreach (SkillState s in states)
        {
            if (s.skill == skill) return s;
        }
        return null;
    }

    public int GetLevel(WorkSkill skill)
    {
        SkillState s = Get(skill);
        return s != null ? s.level : 0;
    }

    public bool CanWork(ResourceNodeData resource)
    {
        return resource != null && GetLevel(resource.skill) >= resource.requiredSkillLevel;
    }

    public bool AddXp(WorkSkill skill, float amount, int maxLevel)
    {
        SkillState s = Get(skill);
        if (s == null || amount <= 0f || s.level >= maxLevel) return false;

        s.xp += amount;
        bool leveledUp = false;

        while (s.level < maxLevel && s.xp >= SkillProgression.XpToNext(s.level))
        {
            s.xp -= SkillProgression.XpToNext(s.level);
            s.level++;
            leveledUp = true;
        }

        if (s.level >= maxLevel) s.xp = 0f;
        return leveledUp;
    }

    public List<SkillState> Snapshot()
    {
        var copy = new List<SkillState>();
        foreach (SkillState s in states)
            copy.Add(new SkillState { skill = s.skill, level = s.level, xp = s.xp });
        return copy;
    }

    public void Load(List<SkillState> saved)
    {
        states.Clear();
        if (saved == null) return;
        foreach (SkillState s in saved)
            states.Add(new SkillState { skill = s.skill, level = s.level, xp = s.xp });
    }
}