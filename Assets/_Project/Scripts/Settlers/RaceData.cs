using System;
using UnityEngine;
using UnityEngine.Serialization;

public enum WorkSkill
{
    Mining,
    Woodcutting,
    Foraging,
    Farming,
    Crafting,
    Cooking
}

public static class WorkSkillNames
{
    public static string DisplayName(this WorkSkill skill)
    {
        switch (skill)
        {
            case WorkSkill.Mining: return "Добыча";
            case WorkSkill.Woodcutting: return "Лесорубство";
            case WorkSkill.Farming: return "Земледелие";
            case WorkSkill.Crafting: return "Ремесло";
            case WorkSkill.Foraging: return "Собирательство";
            case WorkSkill.Cooking: return "Готовка";
            default: return skill.ToString();
        }
    }
}

public enum RaceModifierType
{
    WorkSpeed,
    BonusYield,
    XpGain
}

[Serializable]
public struct RaceModifier
{
    [Tooltip("Текст для интерфейса, например: Дворф: 20% шанс удвоить добычу руды")]
    public string label;
    public RaceModifierType type;
    public WorkSkill skill;
    [Tooltip("WorkSpeed: множитель скорости. BonusYield: во сколько раз больше. XpGain: множитель опыта.")]
    public float value;
    [Range(0f, 1f)]
    [Tooltip("Только для BonusYield: шанс срабатывания за одну порцию добычи")]
    public float chance;
}

[CreateAssetMenu(fileName = "NewRace", menuName = "Colony/Race Data")]
public class RaceData : ScriptableObject
{
    [Serializable]
    public struct SkillEntry
    {
        public WorkSkill skill;
        [FormerlySerializedAs("level")]
        [Min(0)] public int maxLevel;
    }

    public string raceName = "Человек";
    [Min(0.1f)] public float moveSpeed = 1.5f;
    public SkillEntry[] skills;
    public RaceModifier[] modifiers;

    public int GetMaxLevel(WorkSkill skill)
    {
        if (skills == null) return 0;

        foreach (SkillEntry e in skills)
        {
            if (e.skill == skill) return Mathf.Max(0, e.maxLevel);
        }
        return 0;
    }

    public float GetWorkSpeedMultiplier(WorkSkill skill)
    {
        return ProductOf(RaceModifierType.WorkSpeed, skill);
    }

    public float GetXpMultiplier(WorkSkill skill)
    {
        return ProductOf(RaceModifierType.XpGain, skill);
    }

    public float RollYieldMultiplier(WorkSkill skill)
    {
        float result = 1f;
        if (modifiers == null) return result;

        foreach (RaceModifier m in modifiers)
        {
            if (m.type != RaceModifierType.BonusYield || m.skill != skill) continue;
            if (UnityEngine.Random.value < m.chance) result *= Mathf.Max(1f, m.value);
        }
        return result;
    }

    public float GetExpectedYieldMultiplier(WorkSkill skill)
    {
        float result = 1f;
        if (modifiers == null) return result;

        foreach (RaceModifier m in modifiers)
        {
            if (m.type != RaceModifierType.BonusYield || m.skill != skill) continue;
            result *= 1f + m.chance * (Mathf.Max(1f, m.value) - 1f);
        }
        return result;
    }

    private float ProductOf(RaceModifierType type, WorkSkill skill)
    {
        float result = 1f;
        if (modifiers == null) return result;

        foreach (RaceModifier m in modifiers)
        {
            if (m.type == type && m.skill == skill && m.value > 0f) result *= m.value;
        }
        return result;
    }
}