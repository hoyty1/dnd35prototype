using DND35e.Identifiers;
using UnityEngine;

/// <summary>
/// How a creature below 0 hit points comes round when time passes, PC or NPC (gameplay loop step 31; PHB p.145-146). One who is
/// dying rolls each round (CharacterController.ProcessEndOfTurnHPState, in a fight and outside one). One who is stable has a 10%
/// chance to wake an hour after he became so, and each hour from then on, and is disabled then, still below 0. Whom first aid or healing magic made stable
/// (<see cref="CharacterStats.StabilizedWithHelp"/>) loses nothing on the way. Whoever did it alone loses 1 hit point each hour he
/// does not wake; once awake he has a 10% chance each day to begin to heal
/// (<see cref="CharacterStats.NaturalHealingStarted"/>), and loses 1 hit point on each day he does not.
/// His hour runs from the moment he became stable (<see cref="CharacterController.WakingRollRounds"/>), through a fight's rounds too; the
/// day turns at dawn (delegated RAW reading 2026-12-31, RULES_COVERAGE 4.1), when <see cref="TimePassage"/> calls <see cref="PassDay"/>.
/// </summary>
public static class RecoveryRules
{
    /// <summary>The DiceService contexts of the two d% rolls (a test can force them).</summary>
    public const string WakeContext = "Recovery check by the hour", HealAloneContext = "Recovery check by the day";

    /// <summary>The d% roll that wakes him, or lets him begin to heal, is this or less (PHB p.146).</summary>
    public const int Chance = 10;

    /// <summary>
    /// Stable or awake below 0 hit points, but nobody has tended him and he does not heal by himself: he loses hit points by the hour or
    /// the day. Not one with Diehard, whom the feat makes stable without a roll (PHB p.93; delegated RAW reading 2026-12-31).
    /// </summary>
    public static bool IsUntended(CharacterController c)
        => c != null && c.Stats != null && c.Stats.CurrentHP < 0 && (c.CurrentHPState == HPState.Stable || c.CurrentHPState == HPState.Disabled)
            && !c.Stats.StabilizedWithHelp && !c.Stats.NaturalHealingStarted && !c.HasRegeneration && !FeatManager.HasDiehard(c.Stats);

    /// <summary>He is below 0 and losing hit points, by the round, the hour or the day: what first aid ends (PHB p.75, DC 15).</summary>
    public static bool NeedsFirstAid(CharacterController c) => c != null && (c.CurrentHPState == HPState.Dying || IsUntended(c));

    /// <summary>Alive, but he cannot take part in a fight: down, asleep, petrified, or helpless in another way (R27).</summary>
    public static bool CannotFight(CharacterController c)
        => c != null && c.Stats != null && !c.IsDead && !c.Stats.IsDead && (CombatEndRules.IsOutOfFight(c) || c.IsHelplessLikeConditionState());

    /// <summary>
    /// Whether time alone can bring him back to his feet: he is alive, and nothing keeps him from acting that somebody else must cure, as
    /// petrification does or an ability score drained to 0 (<see cref="LastingEffects"/>). A score that damage took to 0 comes back
    /// (<see cref="HealAbilitiesAtDawn"/>).
    /// </summary>
    public static bool ComesRoundAlone(CharacterController c)
        => c != null && c.Stats != null && !c.IsDead && !c.Stats.IsDead
            && !c.GetActiveConditions().Exists(e => e != null && ConditionRules.DeniesAllActions(e.Type) && LastingEffects.FateOf(c, e) == ConditionFate.UntilCured && !IsFromAbilityDamage(c, e.Type));

    /// <summary>He is helpless or unconscious because ability damage, not drain, took a score to 0.</summary>
    private static bool IsFromAbilityDamage(CharacterController c, CombatConditionType type)
    {
        type = ConditionRules.Normalize(type);
        return !c.Stats.HasScoreDrainedToZero()
            && ((type == CombatConditionType.Helpless && c.Stats.IsHelplessFromAbilityScore()) || (type == CombatConditionType.Unconscious && c.Stats.IsComatoseFromAbilityScore()));
    }

    /// <summary>
    /// It is dawn for a creature that has lain still for <paramref name="rounds"/>: each damaged ability score has 1 point back after a
    /// night of 8 hours, 2 after a whole day (PHB p.146). Stone heals nothing. Only GameManager.WaitForSomebody calls it, until gameplay
    /// loop step 35 gives every night its rest. True when it was long enough to count.
    /// </summary>
    public static bool HealAbilitiesAtDawn(CharacterController c, long rounds)
    {
        if (rounds < 8 * SpellDurationRules.RoundsPerHour)
            return false;
        if (!c.IsDead && !c.Stats.IsDead && !c.HasConditionDirect(CombatConditionType.Petrified))
            c.HealAbilityDamageDaily(rounds < SpellDurationRules.RoundsPerDay ? 1 : 2, "Natural healing");
        return true;
    }

    /// <summary>He lies there and rolls by the hour to wake. Stone does not (no time counts for him).</summary>
    public static bool RollsToWake(CharacterController c)
        => c != null && c.CurrentHPState == HPState.Stable && !c.HasConditionDirect(CombatConditionType.Petrified);

    /// <summary>A round has passed, in a fight or outside one; with the last one of his hour he rolls.</summary>
    public static void TickRound(GameManager gm, CharacterController c)
    {
        if (!RollsToWake(c) || --c.WakingRollRounds > 0)
            return;
        c.WakingRollRounds = SpellDurationRules.RoundsPerHour;
        int roll = DiceService.Percentile(WakeContext);
        gm.CombatUI?.ShowCombatLog(CombatLogHelper.Info("🎲", $"{PartyLog.Who(c)} is unconscious: d%({roll}) vs {Chance} or less to wake (PHB p.146)"));
        if (roll <= Chance)
        {
            c.WakeFromStable();
            gm.CombatUI?.ShowCombatLog(CombatLogHelper.Success("👁", $"{PartyLog.Who(c)} wakes and is disabled{PartyLog.Hp(c, $" at {c.Stats.CurrentHP} HP")}."));
        }
        else if (IsUntended(c))
        {
            Lose(gm, c);
        }
    }

    /// <summary>It is dawn.</summary>
    public static void PassDay(GameManager gm, CharacterController c)
    {
        if (c.CurrentHPState != HPState.Disabled || !IsUntended(c) || c.HasConditionDirect(CombatConditionType.Petrified))
            return;
        int roll = DiceService.Percentile(HealAloneContext);
        gm.CombatUI?.ShowCombatLog(CombatLogHelper.Info("🎲", $"{PartyLog.Who(c)} has had no help: d%({roll}) vs {Chance} or less to begin to heal (PHB p.146)"));
        if (roll <= Chance)
        {
            c.Stats.NaturalHealingStarted = true;
            gm.CombatUI?.ShowCombatLog(CombatLogHelper.Success("🩹", $"{PartyLog.Who(c)}'s wounds begin to heal."));
        }
        else
        {
            Lose(gm, c);
        }
    }

    private static void Lose(GameManager gm, CharacterController c)
    {
        int before = c.Stats.CurrentHP;
        c.LoseHitPointAlone();
        gm.CombatUI?.ShowCombatLog(CombatLogHelper.Failure("💉", $"{PartyLog.Who(c)} has nobody to tend him and loses 1 HP{PartyLog.Hp(c, $" ({before} → {c.Stats.CurrentHP})")}."));
        gm.CleanUpIfDead(c);
    }
}
