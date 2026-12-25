// ============================================================================
// MissChanceRoll.cs: the one roll of an attack's miss chance, and Blind-Fight's second try at it.
//
// Batch 17 step 3b (docs/designs/fair_sight_batch17.md, readings R1 and R8; CMB-059, CHR-021's reroll, CHR-210). The weapon
// core (CharacterController.PerformSingleAttackWithCritCore) and every touch attack (TouchAttackRules.MissesByConcealment)
// roll here, for PCs and NPCs alike; the AI's touch and maneuver odds (TargetNumbers.TouchNotConcealedChance) read
// ExpectedMissShare. ConcealmentValue keeps a simpler share of its own (MissShare).
// ============================================================================
using UnityEngine;

/// <summary>Blind-Fight's help in melee (PHB p.89), one test for its reroll and for its defence against an unseen attacker.</summary>
public static class BlindFightRules
{
    /// <summary>
    /// Whether <paramref name="fighter"/>'s Blind-Fight helps it in melee against <paramref name="foe"/> (PHB p.89): it has the
    /// feat, the foe does not blink (the feat names Blink as its exception), and the foe is no incorporeal creature that is
    /// invisible to the fighter (DMG p.296). Melee only, which the caller knows. Pure.
    /// </summary>
    public static bool Helps(CharacterController fighter, CharacterController foe)
    {
        if (fighter == null || fighter.Stats == null || foe == null || !FeatManager.HasBlindFight(fighter.Stats))
            return false;
        return !foe.HasActiveBlinkEffect && !(foe.IsIncorporeal && PrecisionRules.IsInvisibleAndUnseen(fighter, foe));
    }
}

/// <summary>The miss chance roll of one attack that hit (PHB p.152).</summary>
public struct MissChanceRoll
{
    /// <summary>The percent rolled against: the highest one that applies, 0 for none (then nothing is rolled).</summary>
    public int Chance;
    /// <summary>The d% that counts: the first, or Blind-Fight's second.</summary>
    public int Roll;
    /// <summary>The d% Blind-Fight rerolled; 0 without a reroll.</summary>
    public int RerolledFrom;
    /// <summary>The attack is lost.</summary>
    public bool Misses;

    /// <summary>
    /// Rolls the miss chance of a hit by <paramref name="attacker"/> on <paramref name="target"/>: the higher of
    /// <paramref name="concealment"/> and <paramref name="other"/>, the part that is no concealment (they do not add up, PHB
    /// p.152). A melee miss that concealment caused is rolled once more by a creature with Blind-Fight (PHB p.89;
    /// <see cref="BlindFightRules.Helps"/>); one that the other part gives as well (an incorporeal body, a blinking one) is not.
    /// <paramref name="untold"/>: the attacker does not see the target, so the log says nothing of the rolls (DR11).
    /// </summary>
    public static MissChanceRoll Resolve(CharacterController attacker, CharacterController target, bool isRanged, int concealment, int other, bool untold = false)
    {
        var r = new MissChanceRoll { Chance = Mathf.Max(concealment, other) };
        if (r.Chance <= 0)
            return r;
        r.Roll = DiceService.Percentile("Concealment miss chance");
        r.Misses = CombatCalculationService.ConcealmentMiss(r.Roll, r.Chance);
        if (r.Misses && Rerolls(attacker, target, isRanged, concealment, other))
        {
            r.RerolledFrom = r.Roll;
            r.Roll = DiceService.Percentile("Blind-Fight concealment reroll");
            r.Misses = CombatCalculationService.ConcealmentMiss(r.Roll, r.Chance);
            if (!untold)
                GameManager.Instance?.CombatUI?.ShowCombatLog(CombatLogHelper.IceBlue("👁",
                    $"Blind-Fight: {attacker.Stats.CharacterName} rerolls the miss chance ({r.RerolledFrom} ≤ {r.Chance}%): {r.Roll}, {(r.Misses ? "still a miss" : "the attack hits")} (PHB p.89)."));
        }
        return r;
    }

    /// <summary>
    /// The share of hits the miss chance takes away, the reroll counted (the AI's estimates; pure). Improved Precise Shot
    /// drops a ranged attack's concealment short of total first (PHB p.96), as the rolls do.
    /// </summary>
    public static float ExpectedMissShare(CharacterController attacker, CharacterController target, bool isRanged, int concealment, int other)
    {
        if (isRanged && attacker != null && FeatManager.ShouldIgnoreConcealment(attacker.Stats, concealment))
            concealment = 0;
        float miss = Mathf.Clamp01(Mathf.Max(concealment, other) / 100f);
        return Rerolls(attacker, target, isRanged, concealment, other) ? miss * miss : miss;
    }

    private static bool Rerolls(CharacterController attacker, CharacterController target, bool isRanged, int concealment, int other)
        => !isRanged && concealment > other && BlindFightRules.Helps(attacker, target);
}
