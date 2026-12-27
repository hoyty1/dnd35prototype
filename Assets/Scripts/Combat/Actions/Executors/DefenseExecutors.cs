using System.Collections;
using System.Collections.Generic;

/// <summary>
/// The total defense rule (PHB p.142; CMB-179, batch 13 step 4, decision D2, docs/systems/RULES_COVERAGE.md 4.1), one rule
/// for every creature:
/// - a standard action that does not provoke (Table 8-2);
/// - a +4 dodge bonus to AC from the moment it is taken until the start of the creature's next turn, +6 with 5 or more
///   ranks in Tumble (PHB p.85, Tumble's synergy); as a dodge bonus it goes with the Dexterity bonus to AC (PHB p.136,
///   CharacterStats.DodgeACBonus);
/// - not with fighting defensively or Combat Expertise: both are declared with an attack (PHB p.142), so only a creature
///   that attacked with either this turn is refused (it has no standard action left anyway); a fighting-defensively flag
///   set without an attack (the cornered frightened creature's stance, AI-044; a PC's abandoned Attack Defensively
///   targeting) is no declaration, and total defense clears it so the two bonuses never stack;
/// - no attacks of opportunity while it lasts (ThreatSystem.CanMakeAoO);
/// - not while grappling: a grappling creature takes only the grapple actions (PHB p.156);
/// - not by a creature whose condition takes its own choice of action away: one that can take no action at all
///   (ConditionRules.DeniesAllActions: cowering, fascinated, stunned and the rest), a turned creature (it flees, or cowers
///   when it cannot, PHB p.159) and a panicked one, except when it is cornered (it cowers, typically using total defense,
///   PHB p.311; TurnStartState.CorneredInPanic, set only by FrightenedBehaviorController.ExecuteDecision; D2).
/// </summary>
public static class TotalDefenseRules
{
    public const int DodgeBonusBase = 4;
    public const int DodgeBonusWithTumble = 6;
    public const int TumbleRanksForSynergy = 5;

    /// <summary>The dodge bonus total defense gives <paramref name="stats"/>: +4, or +6 with 5 or more ranks in Tumble (PHB p.142, p.85).</summary>
    public static int DodgeBonus(CharacterStats stats)
    {
        if (stats == null)
            return DodgeBonusBase;
        int tumbleRanks = stats.Skills != null && stats.Skills.TryGetValue("Tumble", out Skill tumble) && tumble != null ? tumble.Ranks : 0;
        return tumbleRanks >= TumbleRanksForSynergy ? DodgeBonusWithTumble : DodgeBonusBase;
    }

    public const int FightingDefensivelyDodgeBase = 2;
    public const int FightingDefensivelyDodgeWithTumble = 3;

    /// <summary>
    /// The dodge bonus to AC of fighting defensively for <paramref name="stats"/>: +2, or +3 with 5 or more ranks in Tumble
    /// (PHB p.140, p.84; combat basics step 14, CMB-204). Every fighting-defensively AC reader calls it, PC and NPC alike:
    /// the attack builders' and the touch attack's AC terms, the spell touch attack and the character sheet.
    /// </summary>
    public static int FightingDefensivelyDodgeBonus(CharacterStats stats)
    {
        if (stats == null)
            return FightingDefensivelyDodgeBase;
        int tumbleRanks = stats.Skills != null && stats.Skills.TryGetValue("Tumble", out Skill tumble) && tumble != null ? tumble.Ranks : 0;
        return tumbleRanks >= TumbleRanksForSynergy ? FightingDefensivelyDodgeWithTumble : FightingDefensivelyDodgeBase;
    }

    /// <summary>The fighting-defensively AC bonus <paramref name="target"/> has now: <see cref="FightingDefensivelyDodgeBonus"/>
    /// while it fights defensively, else 0; 0 too while a condition denies it its Dexterity bonus to AC (flat-footed, stunned
    /// and the rest, CharacterStats.DeniedDexToAcByCondition): a dodge bonus goes with the Dexterity bonus (PHB p.136), as
    /// total defense's does. The denial by one attacker only (an unseen attacker, a grapple) is not applied yet (CMB-320).</summary>
    public static int FightingDefensivelyACBonusOf(CharacterController target)
        => target != null && target.IsFightingDefensively && (target.Stats == null || !target.Stats.DeniedDexToAcByCondition)
            ? FightingDefensivelyDodgeBonus(target.Stats) : 0;

    /// <summary>
    /// Whether <paramref name="actor"/> may take total defense now: alive and in the fight, no condition that takes its
    /// choice of action away (the cornered panicked creature excepted), not grappling, a standard action left, and no
    /// attack made fighting defensively or with Combat Expertise this turn. Pure: no dice, no log, no state change.
    /// </summary>
    public static Legality Check(CharacterController actor)
    {
        Legality alive = ExecutorUtil.Alive(actor);
        if (!alive.Ok)
            return alive;
        if (ConditionRules.DeniesAllActions(actor))
            return Legality.Refused(LegalityBar.Condition, "a creature that can take no actions cannot take total defense (PHB p.307-311)");
        if (actor.HasCondition(CombatConditionType.Turned))
            return Legality.Refused(LegalityBar.Condition, "a turned creature flees, or cowers when it cannot (PHB p.159)");
        if (actor.HasCondition(CombatConditionType.Panicked) && !actor.CurrentTurnStart.CorneredInPanic)
            return Legality.Refused(LegalityBar.Condition, "a panicked creature flees; only a cornered one takes total defense (PHB p.311)");
        if (actor.IsGrappling())
            return Legality.Refused(LegalityBar.Condition, "a grappling creature can take only the grapple actions (PHB p.156)");
        if (actor.IsFightingDefensively && actor.HasAttackedThisTurn)
            return Legality.Refused(LegalityBar.Action, "total defense cannot be combined with fighting defensively (PHB p.142)");
        if (actor.HasAttackedThisTurn && actor.Stats.CombatExpertiseValue > 0 && actor.Stats.HasFeat("Combat Expertise"))
            return Legality.Refused(LegalityBar.Action, "total defense cannot be combined with Combat Expertise (PHB p.142)");
        if (!ActionCosts.CanAfford(actor, ActionCostType.Standard))
            return Legality.Refused(LegalityBar.Action, "total defense needs a standard action (PHB p.142)");
        return Legality.Allowed();
    }
}

/// <summary>
/// Total defense (status New; PHB p.142, CMB-179): pays the standard action through ActionCosts.TryPay
/// (CharacterController.CommitStandardAction, so a disabled creature's act is strenuous, PHB p.145), then sets
/// CharacterController.IsInTotalDefense and the dodge bonus (BeginTotalDefense) and logs the action. The PC's Total Defense
/// button (GameManager.RunPlayerAction, UiAfter ShowChoices) and the AI (GameManager.RunAIAction: the cornered panicked
/// creature, PHB p.311) run it alike.
/// </summary>
public sealed class TotalDefenseActionExecutor : IActionExecutor
{
    public Legality CanStart(CharacterController actor) => TotalDefenseRules.Check(actor);

    public Legality CanExecute(ActionContext ctx)
        => ctx == null ? Legality.Refused(LegalityBar.Other, "no context") : CanStart(ctx.Actor);

    public IEnumerator Execute(ActionContext ctx, ActionOutcome o)
    {
        CharacterController actor = ctx != null ? ctx.Actor : null;
        Legality legal = CanExecute(ctx);
        if (!legal.Ok)
        {
            o.Refuse(legal);
            yield break;
        }
        if (!ActionCosts.TryPay(actor, ActionCostType.Standard))
        {
            o.Refuse(Legality.Refused(LegalityBar.Action, "total defense needs a standard action (PHB p.142)"));
            yield break;
        }

        int bonus = TotalDefenseRules.DodgeBonus(actor.Stats);
        actor.BeginTotalDefense(bonus); // also ends an undeclared fighting-defensively stance (PHB p.142: they do not combine)
        o.Performed = true;

        GameManager gm = ExecutorUtil.Gm;
        if (gm != null)
        {
            gm.CombatUI?.ShowCombatLog(CombatLogHelper.TotalDefense(PartyLog.Who(actor), bonus));
            gm.Combat_UpdateAllStatsUI();
        }
    }
}

/// <summary>
/// The gaze stance (status New; batch 16 step 13, MM p.310, DR5, DC4; CRE-076): a free choice on the creature's own turn
/// that persists until changed, its <see cref="ActionContext.Variant"/> "normal", "averted" or "shut" (GazeRules.TryParseStance).
/// Any creature has it; it may take it while a gazer is in sight (GazeRules.GazerInSight) or to open its eyes or look
/// normally again, and a gazer may always take it (MM p.310: it can veil its eyes, negating its gaze; batch 16 step 13
/// review). The PC's Gaze Stance button and the AI's turn-start choice (AIService.TryChooseGazeStanceForAI, DC3) both run
/// it; GazeRules.ChooseStance applies the stance (shut eyes: the Blinded condition, DMG p.300): a stricter one at once, a
/// looser one just before the creature's next save (DR38 of batch 17). A gazer also turns its gaze off and on here, its eyes
/// open (DMG p.294; variants "gaze-off" and "gaze-on", GazeRules.SetGazeOff; batch 17 step 3, CRE-470).
/// </summary>
public sealed class GazeStanceActionExecutor : IActionExecutor
{
    public Legality CanStart(CharacterController actor)
    {
        Legality alive = ExecutorUtil.Alive(actor);
        if (!alive.Ok)
            return alive;
        GameManager gm = ExecutorUtil.Gm;
        if (gm == null)
            return Legality.Refused(LegalityBar.Other, "no game");
        return StartGate(actor, gm.GetCombatantsForRules(), gm.CurrentCharacter);
    }

    /// <summary>
    /// The stance's start gate for a living <paramref name="actor"/>, pure (the executor passes the fight's creatures and
    /// the creature whose turn it is): from the normal stance only with a gazer in sight or as a gazer itself (its veil),
    /// else <see cref="LegalityBar.Other"/>; only on its own turn, else <see cref="LegalityBar.Action"/> (DR5).
    /// </summary>
    public static Legality StartGate(CharacterController actor, IList<CharacterController> all, CharacterController current)
    {
        if (actor.GazeStance == GazeStance.Normal && GazeRules.GazeOf(actor) == null && !GazeRules.GazerInSight(actor, all))
            return Legality.Refused(LegalityBar.Other, "no gazer in sight");
        if (current != actor)
            return Legality.Refused(LegalityBar.Action, "only on its own turn (DR5)");
        return Legality.Allowed();
    }

    public Legality CanExecute(ActionContext ctx)
    {
        if (ctx == null)
            return Legality.Refused(LegalityBar.Other, "no context");
        Legality start = CanStart(ctx.Actor);
        if (!start.Ok)
            return start;
        if (GazeRules.TryParseGazeSwitch(ctx.Variant, out bool off))
        {
            if (GazeRules.GazeOf(ctx.Actor) == null)
                return Legality.Refused(LegalityBar.Other, "no gaze to turn off");
            return ctx.Actor.GazeTurnedOff == off
                ? Legality.Refused(LegalityBar.Other, "its gaze is already " + (off ? "off" : "on"))
                : Legality.Allowed();
        }
        if (!GazeRules.TryParseStance(ctx.Variant, out GazeStance stance))
            return Legality.Refused(LegalityBar.Other, "no stance named ('" + ctx.Variant + "'): normal, averted or shut");
        if (!GazeRules.IsStanceChange(ctx.Actor, stance))
            return Legality.Refused(LegalityBar.Other, "already " + GazeRules.StanceLabel(stance));
        return Legality.Allowed();
    }

    public IEnumerator Execute(ActionContext ctx, ActionOutcome o)
    {
        Legality legal = CanExecute(ctx);
        if (!legal.Ok)
        {
            o.Refuse(legal);
            yield break;
        }
        GameManager gm = ExecutorUtil.Gm;
        string line;
        if (GazeRules.TryParseGazeSwitch(ctx.Variant, out bool off))
        {
            line = GazeRules.SetGazeOff(ctx.Actor, off);
        }
        else
        {
            GazeRules.TryParseStance(ctx.Variant, out GazeStance stance);
            line = GazeRules.ChooseStance(ctx.Actor, stance, gm);
        }
        o.Performed = true;
        if (gm != null)
        {
            if (!string.IsNullOrEmpty(line))
                gm.CombatUI?.ShowCombatLog(CombatLogHelper.Info("👁", PartyLog.Naming(ctx.Actor, line)));
            gm.Combat_UpdateAllStatsUI();
        }
    }
}
