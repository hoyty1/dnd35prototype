using System;
using System.Collections.Generic;

/// <summary>
/// One level-up of one character while its choices are made (gameplay loop step 6). <see cref="LevelUpRules"/> opens it,
/// says what may be chosen and applies what was chosen; a window or a policy only asks and answers.
/// </summary>
public sealed class LevelUpSession
{
    public CharacterController Character;

    /// <summary>What the level gives: numbers of <see cref="LevelUpCalculator"/> for the class looked at or applied last.</summary>
    public LevelUpData Data;

    /// <summary>The class chosen so far; it is applied by <see cref="LevelUpRules.ApplyClass"/>.</summary>
    public string ClassName;

    public CharacterStats Stats => Character != null ? Character.Stats : null;

    /// <summary>The class whose level this is once it is applied; the character's present class when none is named.</summary>
    public string AdvancingClass
        => !string.IsNullOrWhiteSpace(Data?.SelectedClassName) ? Data.SelectedClassName : Stats?.CharacterClass;
}

/// <summary>Which list a feat of a level-up is picked from, in the order the lists are asked.</summary>
public enum LevelUpFeatSource { General, FighterBonus, MonkBonus, WizardBonus }

/// <summary>Where one feat of a list stands for a character with the feats already picked in this step.</summary>
public struct LevelUpFeatState
{
    public bool MeetsPrerequisites;
    /// <summary>The character has it (or the proficiency it gives) and cannot gain from another taking.</summary>
    public bool AlreadyHas;
    public bool Picked;
    /// <summary>Picked, and it may be picked once more: another weapon, skill or school, or a feat that stacks.</summary>
    public bool CanPickAgain;
    /// <summary>It may be picked now (for the first time or again).</summary>
    public bool CanPick;
}

/// <summary>
/// The skill points of a level while they are spent: <see cref="LevelUpRules.OpenSkills"/> lends them to the character's own
/// counters, so <see cref="CharacterStats.AddSkillRank"/> spends them, and <see cref="LevelUpRules.CloseSkills"/> puts the
/// counters back.
/// </summary>
public sealed class LevelUpSkillPoints
{
    public CharacterStats Stats;
    /// <summary>The class whose level this is: its class skills cost 1 point a rank, others 2.</summary>
    public string ClassName;
    public int NewPoints;
    /// <summary>Points of earlier levels in this class that were not spent (CHR-155).</summary>
    public int PoolPoints;
    public int TotalBefore;
    public int AvailableBefore;
}

/// <summary>
/// The spells a level-up may add (<see cref="LevelUpRules.SpellOffer"/>). <see cref="Count"/> 0: there is nothing to choose.
/// </summary>
public sealed class LevelUpSpellOffer
{
    public string ClassName;

    /// <summary>The list by spell level and name; it holds the spells already known too (<see cref="Known"/>).</summary>
    public List<SpellData> Spells = new List<SpellData>();

    /// <summary>Ids of the spells the advancing class already knows.</summary>
    public readonly HashSet<string> Known = new HashSet<string>();

    /// <summary>How many spells are picked in all.</summary>
    public int Count;

    /// <summary>
    /// The picks of a sorcerer or bard by spell level: the open places of each level's own number of spells known (PHB p.28,
    /// p.54; SPL-531). Empty for a wizard, whose new spells are free among the levels she can cast (PHB p.57).
    /// </summary>
    public readonly SortedDictionary<int, int> PicksByLevel = new SortedDictionary<int, int>();

    public readonly SortedSet<int> SpellLevels = new SortedSet<int>();

    /// <summary>The spells of a new wizard's first spellbook.</summary>
    public bool FirstSpellbook;

    /// <summary>The spell's level on the advancing class's list (SPL-008).</summary>
    public int LevelOf(SpellData spell) => SpellcastingComponent.SpellLevelForClass(spell, ClassName);

    public bool IsKnown(SpellData spell) => spell != null && Known.Contains(spell.SpellId);

    /// <summary>
    /// Whether a spell of <paramref name="level"/> may still be added to <paramref name="picked"/>: a pick is left, and for a
    /// sorcerer or bard one of that level's own places (SPL-531).
    /// </summary>
    public bool HasOpenPick(int level, ICollection<string> picked)
    {
        if (picked.Count >= Count) return false;
        if (PicksByLevel.Count == 0) return true; // a wizard's picks are not tied to a level
        return PicksByLevel.TryGetValue(level, out int picks) && CountAtLevel(level, picked) < picks;
    }

    /// <summary>Whether <paramref name="spell"/> may be added to <paramref name="picked"/>.</summary>
    public bool CanPick(SpellData spell, ICollection<string> picked)
        => spell != null && !IsKnown(spell) && !picked.Contains(spell.SpellId) && HasOpenPick(LevelOf(spell), picked);

    public int CountAtLevel(int level, IEnumerable<string> picked)
    {
        int count = 0;
        foreach (string id in picked)
        {
            SpellData spell = SpellDatabase.GetSpell(id);
            if (spell != null && LevelOf(spell) == level) count++;
        }
        return count;
    }
}
