using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using DND35.AI.Valuation;
using UnityEngine;

/// <summary>
/// The AI's Whirlwind Attack, Manyshot and Stunning Fist (combat basics step 19, CMB-022, design choice D3; PHB p.102,
/// p.97, p.101), in expected hit points through batch 14's values (DND35.AI.Valuation.TurnOptionValue, AttackValue) and
/// the melee turn's margin (C8: max(0.5, 0.15 S), S the creature's one attack):
/// <list type="bullet">
/// <item>Whirlwind Attack: one attack on each opponent within reach (TurnOptionValue.SingleAttackDamage, melee, after
/// each target's resistance and damage reduction), summed, against the full attack on the best target within reach
/// (AttackValue.ExpectedRoundDamage); at least two opponents;</item>
/// <item>Manyshot: the arrows' damage on one roll (n x SingleAttackDamage at ManyshotRules.Penalty(n)) for the best
/// target within 30 ft. and arrow count, against the full attack (when the full-round action is left) or one shot;</item>
/// <item>Stunning Fist: the chance the first unarmed attack hits and the target fails its Fortitude save times the
/// target's own next-round damage on the creature (what the stun takes away), against the margin (a daily use spent); not
/// on an immune target (PHB p.101).</item>
/// </list>
/// Each pick is checked by the legal set (AiLegal.CanUse) and run through the catalog's entry, the PC buttons' own. The
/// target's AC is read as the creature knows it (KnowledgeService's AcEstimate); the foes' damage as the older AI code
/// reads it (omniscient until batch 17's fair sight). An AI choice, not a rule.
/// </summary>
public static class AiFeatAttackChoice
{
    /// <summary>A chosen Whirlwind Attack or Manyshot with its values, for the routine's trace and log.</summary>
    public sealed class Choice
    {
        public string ActionId;
        public CharacterController Target;
        public int Arrows;
        public float Value;
        public float Alternative;
        public float Margin;
    }

    /// <summary>
    /// Whether <paramref name="npc"/> should use Whirlwind Attack now, or null (not legal, fewer than two opponents within
    /// reach, or not worth the margin over a full attack). Pure: no dice, nothing changed.
    /// </summary>
    public static Choice ChooseWhirlwind(GameManager gm, CharacterController npc)
    {
        if (gm == null || npc == null || npc.Stats == null || !FeatManager.HasWhirlwindAttack(npc.Stats))
            return null;
        if (!AiLegal.CanUse(npc, ActionIds.WhirlwindAttack, gm))
            return null;
        using AiDecisionTimer.Scope timing = AiDecisionTimer.Open(AiTimeBucket.Action, npc);
        // The rule attacks every opponent within reach, a downed one too (PHB p.102); the choice counts and scores only those
        // still in the fight (CombatEndRules.IsOutOfFight), as the normal attack's target picker does (step 19 review).
        List<CharacterController> targets = WhirlwindAttackRules.Targets(npc, gm.GetAllCharactersForAI());
        targets.RemoveAll(CombatEndRules.IsOutOfFight);
        if (targets.Count < 2)
            return null;
        float value = 0f, alternative = 0f, bestSingle = 0f;
        for (int i = 0; i < targets.Count; i++)
        {
            CharacterController t = targets[i];
            int ac = KnownAC(npc, t);
            float single = TurnOptionValue.SingleAttackDamage(npc, npc, ac, 0, true, t);
            value += single;
            bestSingle = Mathf.Max(bestSingle, single);
            alternative = Mathf.Max(alternative, AttackValue.ExpectedRoundDamage(npc, ac, t, npc));
        }
        var choice = new Choice
        {
            ActionId = ActionIds.WhirlwindAttack,
            Value = value,
            Alternative = alternative,
            Margin = Mathf.Max(0.5f, 0.15f * bestSingle),
        };
        string values = string.Format(CultureInfo.InvariantCulture, "value={0:0.##} alternative={1:0.##} margin={2:0.##} opponents={3}",
            choice.Value, choice.Alternative, choice.Margin, targets.Count);
        return Decide(npc, "WhirlwindAttack", choice, values);
    }

    /// <summary>
    /// The Manyshot attack <paramref name="npc"/> should make now (target and arrows), or null (not legal, no foe within
    /// 30 ft., or not worth the margin over a full attack or one shot). With <paramref name="attackTarget"/> (the target the
    /// routine's normal attack picker chose: visibility, priority target, frightened source and Sanctuary already applied)
    /// only that target is weighed, so Manyshot never shoots a foe the ordinary attack would not (step 19 review); a foe out
    /// of the fight is never weighed, nor one it does not see, whose distance it does not know. Pure: no dice, nothing changed.
    /// </summary>
    public static Choice ChooseManyshot(GameManager gm, CharacterController npc, CharacterController attackTarget = null)
    {
        if (gm == null || npc == null || npc.Stats == null || !FeatManager.HasManyshot(npc.Stats))
            return null;
        if (!AiLegal.CanUse(npc, ActionIds.Manyshot, gm))
            return null;
        using AiDecisionTimer.Scope timing = AiDecisionTimer.Open(AiTimeBucket.Action, npc);
        List<CharacterController> all = gm.GetAllCharactersForAI();
        List<CharacterController> targets = ManyshotRules.Targets(npc, all);
        targets.RemoveAll(t => CombatEndRules.IsOutOfFight(t) || (attackTarget != null && t != attackTarget) || !SightRules.Sees(npc, t));
        if (targets.Count == 0)
            return null;
        int most = ManyshotRules.ArrowsToFire(npc, 0);
        if (most < 2)
            return null;
        bool full = npc.Actions != null && npc.Actions.HasFullRoundAction;
        Choice best = null;
        float alternative = 0f, bestSingle = 0f;
        for (int i = 0; i < targets.Count; i++)
        {
            CharacterController t = targets[i];
            int ac = KnownAC(npc, t);
            float single = TurnOptionValue.SingleAttackDamage(npc, npc, ac, 0, false, t);
            bestSingle = Mathf.Max(bestSingle, single);
            alternative = Mathf.Max(alternative, full ? AttackValue.ExpectedRoundDamage(npc, ac, t, npc) : single);
            for (int n = 2; n <= most; n++)
            {
                float v = n * TurnOptionValue.SingleAttackDamage(npc, npc, ac, ManyshotRules.Penalty(n), false, t);
                if (best == null || v > best.Value)
                    best = new Choice { ActionId = ActionIds.Manyshot, Target = t, Arrows = n, Value = v };
            }
        }
        if (best == null)
            return null;
        best.Alternative = alternative;
        best.Margin = Mathf.Max(0.5f, 0.15f * bestSingle);
        string values = string.Format(CultureInfo.InvariantCulture, "value={0:0.##} alternative={1:0.##} margin={2:0.##} target={3} arrows={4}",
            best.Value, best.Alternative, best.Margin, best.Target.Stats.CharacterName, best.Arrows);
        return Decide(npc, "Manyshot", best, values);
    }

    /// <summary>Runs the catalog's entry for <paramref name="choice"/> (the AI's routines yield it).</summary>
    public static IEnumerator Run(GameManager gm, CharacterController npc, Choice choice, ActionOutcome o)
    {
        if (gm == null || npc == null || choice == null)
            yield break;
        ActionContext ctx = ActionContext.For(choice.ActionId, npc, ActorSource.AI, choice.Target);
        if (choice.Arrows > 0)
            ctx.Variant = choice.Arrows.ToString(CultureInfo.InvariantCulture);
        yield return gm.RunAIAction(ctx, o);
    }

    /// <summary>
    /// Declares Stunning Fist before <paramref name="npc"/>'s attack on <paramref name="target"/> when it is worth a daily
    /// use (the class summary), through the catalog's stunning-fist entry. Only when the first attack is an unarmed one (no
    /// weapon or a gauntlet in hand, and no natural attack to make it with instead) and the target is within reach. True
    /// when declared.
    /// </summary>
    public static bool DeclareStunningFistIfWorth(GameManager gm, CharacterController npc, CharacterController target)
    {
        if (gm == null || npc == null || npc.Stats == null || target == null || target.Stats == null || !FeatManager.HasStunningFist(npc.Stats))
            return false;
        if (npc.Stats.StunningFistDeclared || !AiLegal.CanUse(npc, ActionIds.StunningFist, gm))
            return false;
        ItemData weapon = npc.GetEquippedMainWeapon();
        if (!StunningFistRules.IsUnarmedAttack(weapon, weapon == null && !npc.Stats.IsMonk && npc.Stats.HasNaturalAttacks, false))
            return false;
        if (!SquareAttackRules.InWeaponRange(npc, target) || StunningFistRules.IsImmune(target, out _))
            return false;
        float value, margin;
        using (AiDecisionTimer.Open(AiTimeBucket.Action, npc))
        {
            int ac = KnownAC(npc, target);
            float hit = AttackValue.HitChance(npc.Stats.GetMeleeAttackBonus(), ac);
            float fail = GazeValue.FailChance(TargetNumbers.SaveBonusAgainst(npc, target, "Fortitude"), StunningFistRules.Dc(npc.Stats));
            float denied = AttackValue.ExpectedRoundDamage(target, npc.Stats.ArmorClass, npc, npc);
            value = hit * fail * denied;
            margin = Mathf.Max(0.5f, 0.15f * TurnOptionValue.SingleAttackDamage(npc, npc, ac, 0, true, target));
        }
        bool take = value >= margin;
        string values = string.Format(CultureInfo.InvariantCulture, "value={0:0.##} margin={1:0.##} target={2} dc={3}",
            value, margin, target.Stats.CharacterName, StunningFistRules.Dc(npc.Stats));
        if (AiDecisionTrace.HasOpenTurn(npc))
            AiDecisionTrace.Record(npc, "StunningFist", take ? ActionIds.StunningFist : "none", "routine", value - margin, values);
        Debug.Log($"[AI][StunningFist] {npc.Stats.CharacterName}: {(take ? "declares" : "no")} Stunning Fist ({values}; D3)");
        if (!take)
            return false;
        ActionOutcome o = gm.RunAIActionNow(ActionContext.For(ActionIds.StunningFist, npc, ActorSource.AI));
        return o != null && o.Performed;
    }

    private static Choice Decide(CharacterController npc, string site, Choice choice, string values)
    {
        bool take = choice.Value > 0f && choice.Value >= choice.Alternative + choice.Margin;
        if (AiDecisionTrace.HasOpenTurn(npc))
            AiDecisionTrace.Record(npc, site, take ? choice.ActionId : "none", "routine", choice.Value - choice.Alternative, values);
        Debug.Log($"[AI][{site}] {npc.Stats.CharacterName}: {(take ? choice.ActionId : "no " + choice.ActionId)} ({values}; D3)");
        return take ? choice : null;
    }

    /// <summary>The target's AC as the creature knows it (the AcEstimate fact), else its AC.</summary>
    private static int KnownAC(CharacterController npc, CharacterController target)
    {
        DND35.AI.Knowledge.ITargetView view = DND35.AI.Knowledge.KnowledgeService.ViewOf(npc, target);
        DND35.AI.Knowledge.FactValue ac = view != null ? view.Get(DND35.AI.Knowledge.FactKey.AcEstimate) : DND35.AI.Knowledge.FactValue.Unknown;
        return ac.IsKnown ? ac.Number : target.Stats.ArmorClass;
    }
}
