using UnityEngine;

/// <summary>
/// The grapple blood drain (batch 16 step 14, docs/designs/mm_specials_batch16.md; CRE-031): the vampire's (MM p.251) and
/// the vampire spawn's (MM p.253), read from the bearer's <see cref="BloodDrainDefinition"/> with
/// <see cref="BloodDrainDefinition.OnPin"/>. Both entries: the creature drinks from a living victim it pins, dealing 1d4
/// points of Constitution drain when it pins the foe and each round it keeps the pin, and gains 5 temporary hit points
/// each time. The shared grapple resolution (CharacterController's Pin Opponent action, a first pin and a successful
/// renewal, PHB p.156) leaves the victim on its result (<see cref="SpecialAttackResult.BloodDrainVictim"/>), and
/// <see cref="ResolvePending"/> drinks it once the pin's log is shown, from the PC grapple flow and the AI grapple turn
/// alike, so a controllable bearer and an AI-run one drain alike.
/// <list type="bullet">
/// <item>Only a living victim with a Constitution score loses blood (both entries say "a living victim"; undead and
/// constructs are not alive, MM p.307, p.317).</item>
/// <item>Delegated RAW reading (2026-12-03): the temporary hit points do not stack with themselves or other temporary hit
/// points; the creature keeps the higher total (the reading EffectService applies to every source), and they last the
/// encounter (the entries' "up to 1 hour"; no encounter lasts an hour).</item>
/// <item>The gibbering mouther's blood drain (a swallowed opponent, MM p.126) is not a pin: its swallow whole is not built
/// (CRE-328), so its definition is not read here.</item>
/// </list>
/// </summary>
public static class BloodDrainRules
{
    /// <summary>The dice context of a blood drain's amount (DiceService; a test can force it by this label).</summary>
    public const string DiceContext = "Blood drain";

    /// <summary>The ability a definition names ("Constitution", "CON", ...), or <see cref="AbilityType.None"/>.</summary>
    public static AbilityType AbilityOf(BloodDrainDefinition drain)
    {
        string a = drain != null && drain.AbilityType != null ? drain.AbilityType.Trim().ToLowerInvariant() : string.Empty;
        if (a.StartsWith("con")) return AbilityType.CON;
        if (a.StartsWith("str")) return AbilityType.STR;
        if (a.StartsWith("dex")) return AbilityType.DEX;
        if (a.StartsWith("int")) return AbilityType.INT;
        if (a.StartsWith("wis")) return AbilityType.WIS;
        if (a.StartsWith("cha")) return AbilityType.CHA;
        return AbilityType.None;
    }

    /// <summary>
    /// Why <paramref name="pinner"/>'s blood drain does not fire on <paramref name="victim"/>, or null when it does: no
    /// pin-triggered drain, a victim that is not alive, or one without the drained ability's score. Pure.
    /// </summary>
    public static string Refusal(CharacterController pinner, CharacterController victim)
    {
        BloodDrainDefinition drain = pinner != null ? pinner.GetBloodDrainDefinition() : null;
        if (drain == null || !drain.OnPin)
            return "no blood drain on a pin";
        if (victim == null || victim.Stats == null || !SpellCaster.IsLivingCreature(victim.Stats))
            return "not a living victim (MM p.251)";
        AbilityType ability = AbilityOf(drain);
        if (ability == AbilityType.None || !victim.Stats.HasAbilityScore(ability))
            return "no score to drain";
        return null;
    }

    /// <summary>
    /// <paramref name="pinner"/> has just pinned <paramref name="victim"/> or kept the pin (a first pin or a successful
    /// renewal): its blood drain, if any, fires (see the class summary). The loss itself is logged by the victim's
    /// ability drain or damage (one line, with its death line when the score reaches 0); the returned line is the
    /// drinker's: it feeds, and its temporary hit points. Null when nothing happened.
    /// </summary>
    public static string ApplyOnPin(CharacterController pinner, CharacterController victim)
    {
        string refusal = Refusal(pinner, victim);
        if (refusal != null)
            return null;

        BloodDrainDefinition drain = pinner.GetBloodDrainDefinition();
        AbilityType ability = AbilityOf(drain);
        int amount = drain.AbilityDrainDice > 0 ? DiceService.Roll(1, drain.AbilityDrainDice, DiceContext) : Mathf.Max(1, drain.AbilityDrainAmount);
        string source = pinner.Stats.CharacterName + "'s " + (string.IsNullOrEmpty(drain.Name) ? "blood drain" : drain.Name.ToLowerInvariant());
        if (drain.IsAbilityDamage)
            victim.ApplyAbilityDamage(ability, amount, source);
        else
            victim.ApplyAbilityDrain(ability, amount, source);

        string temp = ".";
        if (drain.TempHitPoints > 0)
        {
            int before = pinner.Stats.TempHP;
            pinner.Stats.TempHP = Mathf.Max(before, drain.TempHitPoints);
            temp = pinner.Stats.TempHP > before
                ? $" and gains {PartyLog.Hp(pinner, $"{drain.TempHitPoints} ")}temporary hit points."
                : PartyLog.Hp(pinner, $"; its {before} temporary hit points do not stack with {drain.TempHitPoints} more") + ".";
        }
        return $"{pinner.Stats.CharacterName} feeds on {victim.Stats.CharacterName}'s blood{temp}";
    }

    /// <summary>
    /// Drinks the blood a pin left pending (<see cref="SpecialAttackResult.BloodDrainVictim"/>, set by the Pin Opponent
    /// resolution) once the pin's own log is shown, so the drain follows the pin in the log. Called by the PC grapple flow
    /// (GameManager.FinalizeGrappleActionResolution) and the AI grapple turn (GameManager.AI_GrappleRestrictedTurn) alike.
    /// Sets <see cref="SpecialAttackResult.TargetKilled"/> when the drain killed the victim (Constitution 0, MM p.312:
    /// CharacterController.CheckAbilityScoreZeroEffects). Returns true when blood was drunk.
    /// </summary>
    public static bool ResolvePending(CharacterController pinner, SpecialAttackResult result, GameManager gm)
    {
        if (result == null || result.BloodDrainVictim == null)
            return false;
        CharacterController victim = result.BloodDrainVictim;
        result.BloodDrainVictim = null; // spent once
        string line = ApplyOnPin(pinner, victim);
        if (line == null)
            return false;
        gm?.CombatUI?.ShowCombatLog(CombatLogHelper.Special("🩸", line));
        if (victim.Stats != null && victim.Stats.IsDead)
            result.TargetKilled = true;
        return true;
    }
}
