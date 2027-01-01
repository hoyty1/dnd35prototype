/// <summary>
/// The bleeding wound of the bat swarm's wounding (MM p.238; CRE-352), the same for every victim, PC or NPC: a living
/// creature the swarm damages loses 1 hit point a round from then on; several wounds bleed no faster than one; a DC 10 Heal
/// check (the First Aid action, GameManager.ActionCore_FirstAid) or any healing magic (CharacterStats.HealDamage) stops it.
/// The state is <see cref="CombatConditionType.Bleeding"/> with no duration, so it goes with the creature's other conditions
/// at its death, in the full rest and on slot reuse. Delegated RAW reading 2026-12-23 (RULES_COVERAGE 4.1): the hit
/// point is lost at the start of the victim's own turn, whether or not it can act (<see cref="AtTurnStart"/>, from
/// GameManager.BeginCombatantTurn). After the fight the wound bleeds on, a hit point in each round that passes, until it is
/// tended (GameManager.TickRoundOutsideFight; LastingEffects); in a campaign the party tends it in the minute after the fight
/// (GameManager.PassMinute, gameplay loop step 31).
/// </summary>
public static class BleedingRules
{
    /// <summary>The DC of the Heal check that stops the bleeding (MM p.238).</summary>
    public const int HealCheckDc = 10;

    /// <summary>The hit points a bleeding creature loses each round, however many wounds it has (MM p.238).</summary>
    public const int HitPointsPerRound = 1;

    /// <summary>Whether <paramref name="creature"/> has a bleeding wound.</summary>
    public static bool IsBleeding(CharacterController creature)
        => creature != null && creature.Stats != null && creature.HasConditionDirect(CombatConditionType.Bleeding);

    /// <summary>
    /// <paramref name="source"/>'s wounding attack damaged <paramref name="victim"/>: a living creature that does not bleed yet
    /// starts to. True when it did.
    /// </summary>
    public static bool Start(CharacterController victim, CharacterController source, GameManager gm)
    {
        if (gm == null || victim == null || !SpellCaster.IsLivingCreature(victim.Stats) || IsBleeding(victim))
            return false;
        gm.ApplyCondition(victim, CombatConditionType.Bleeding, -1, source, sourceCategory: "Wounding");
        if (!IsBleeding(victim))
            return false;
        gm.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🩸", $"{PartyLog.Who(victim)} is bleeding: {HitPointsPerRound} HP a round until a DC {HealCheckDc} Heal check or healing magic."));
        return true;
    }

    /// <summary>
    /// Whether a living swarm with a wounding attack lies over <paramref name="creature"/>, so a wound closed now opens again
    /// at the swarm's next turn: the AI healer's reason to leave it (AIService.TryHealerFirstAid), no rule.
    /// </summary>
    public static bool WoundWillReopen(CharacterController creature, System.Collections.Generic.List<CharacterController> all)
        => all != null && all.Exists(s => s != null && s.Stats != null && !s.Stats.IsDead && s.Stats.IsSwarm
            && s.Stats.SwarmTraits != null && s.Stats.SwarmTraits.HasWounding && SwarmRules.Covers(s, creature));

    /// <summary>The start of <paramref name="creature"/>'s turn: its bleeding wound costs it 1 hit point.</summary>
    public static void AtTurnStart(CharacterController creature, GameManager gm)
    {
        if (gm == null || !IsBleeding(creature) || creature.Stats.IsDead)
            return;
        int before = creature.Stats.CurrentHP;
        gm.DealDamage(creature, HitPointsPerRound, DamagePackets.Bleeding());
        gm.CombatUI?.ShowCombatLog(CombatLogHelper.Damage("🩸", $"{PartyLog.Who(creature)} bleeds{PartyLog.Hp(creature, $" ({before} → {creature.Stats.CurrentHP} HP)")}."));
    }

    /// <summary>Healing magic reached <paramref name="creature"/> (null for stats with no creature): its bleeding stops.</summary>
    public static bool StopByHealingMagic(CharacterController creature) => Stop(creature, "healing magic");

    /// <summary><paramref name="creature"/>'s bleeding stops by <paramref name="by"/>. False when it was not bleeding.</summary>
    public static bool Stop(CharacterController creature, string by)
    {
        if (!IsBleeding(creature))
            return false;
        GameManager gm = GameManager.Instance;
        if (gm == null || !gm.RemoveCondition(creature, CombatConditionType.Bleeding))
            creature.RemoveConditionDirect(CombatConditionType.Bleeding);
        gm?.CombatUI?.ShowCombatLog(CombatLogHelper.Success("🩹", $"{PartyLog.Who(creature)}'s bleeding is stopped by {by}."));
        return true;
    }
}
