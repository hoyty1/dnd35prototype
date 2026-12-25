using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The skill bonuses that an MM entry gives in one setting only (<see cref="ConditionalSkillBonus"/>), for a check that knows where it is
/// made (batch 17 step 10): Hide and Spot when creatures hide (<see cref="HidingRules"/>), Listen, Spot and Move Silently in
/// <see cref="NoticeRules"/> and <see cref="EncounterAwareness"/>. CharacterStats.GetSkillBonus never includes them, as the MM's printed
/// totals do not. The same for PCs and NPCs; pure but for the die of <see cref="Roll"/>.
/// </summary>
public static class SkillSettingRules
{
    /// <summary>
    /// Whether <paramref name="condition"/> (a <see cref="SkillBonusConditions"/> tag) holds for <paramref name="c"/> where it stands.
    /// Every random fight is a dungeon encounter of the DMG, so it is underground and among rock. Never true, because the game does not
    /// model it: grass and undergrowth, a natural setting, foliage, water, a lair, a spider's own webs, the chameleon power, the wolf and
    /// canine forms, and a background of stone: the gargoyle would need a wall square beside it (delegated RAW reading 2026-12-25), and the
    /// map has none.
    /// </summary>
    public static bool Holds(string condition, CharacterController c)
    {
        if (c == null)
            return false;
        switch (condition)
        {
            case SkillBonusConditions.Underground:
            case SkillBonusConditions.MountainsOrUnderground:
            case SkillBonusConditions.RockyOrUnderground:
            case SkillBonusConditions.RockyArea:
                return true;
            case SkillBonusConditions.BrightLight:
                return LightField.At(c.GridPosition, c.ElevationFeet, null) == LightLevel.Bright;
            case SkillBonusConditions.ShadowyIllumination:
                return LightField.At(c.GridPosition, c.ElevationFeet, null) == LightLevel.Shadowy;
            case SkillBonusConditions.InFlight:
                return AerialMovementRules.IsFlying(c);
            default:
                return false;
        }
    }

    /// <summary>
    /// What the setting adds to <paramref name="c"/>'s <paramref name="skill"/> check, over CharacterStats.GetSkillBonus: each bonus whose
    /// condition holds, under its own source (<see cref="NpcSkillRules.ConditionalLedgerSource"/>), stacked with the ledger's (PHB p.171).
    /// </summary>
    public static int Modifier(CharacterController c, string skill)
    {
        if (c == null || c.Stats == null || c.Stats.ConditionalSkillBonuses == null || c.Stats.ConditionalSkillBonuses.Count == 0)
            return 0;
        List<TypedBonus> all = null;
        int without = 0;
        foreach (ConditionalSkillBonus bonus in NpcSkillRules.ConditionalBonusesFor(c.Stats, skill))
        {
            if (!Holds(bonus.Condition, c))
                continue;
            if (all == null)
            {
                all = new List<TypedBonus>();
                c.Stats.Bonuses.Collect(BonusTarget.Skill, all, NpcSkillRules.CanonicalSkillName(skill), BonusTarget.AllSkills);
                without = BonusStacking.Combine(all);
            }
            all.Add(new TypedBonus(bonus.Type, bonus.Value, NpcSkillRules.ConditionalLedgerSource(bonus)));
        }
        return all == null ? 0 : BonusStacking.Combine(all) - without;
    }

    /// <summary>The whole modifier of the check: CharacterStats.GetSkillBonus and what the setting adds.</summary>
    public static int Bonus(CharacterController c, string skill) => c.Stats.GetSkillBonus(skill) + Modifier(c, skill);

    /// <summary>CharacterStats.RollSkillCheck with what the setting adds; -1, as there, when the creature cannot attempt it.</summary>
    public static int Roll(CharacterController c, string skill, string diceContext)
    {
        int total = c.Stats.RollSkillCheck(skill, diceContext);
        return c.Stats.CanAttemptSkill(skill) ? total + Modifier(c, skill) : total;
    }
}
