using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What a feat attack (Whirlwind Attack or Manyshot; combat basics step 19, CMB-022) was asked to do and did: the actor,
/// its side, the target and arrows of a Manyshot attack, and the run's outcome. Built by the PC buttons
/// (GameManager.FeatAttackPanel.cs), the AI (AiFeatAttackChoice) and the harness; run by
/// <see cref="GameManager.ActionCore_WhirlwindAttack"/> and <see cref="GameManager.ActionCore_Manyshot"/>.
/// </summary>
public sealed class FeatAttackRequest
{
    public CharacterController Actor;
    public ActorSource Source;
    /// <summary>A Manyshot attack's target (Whirlwind Attack takes every opponent within reach).</summary>
    public CharacterController Target;
    /// <summary>A Manyshot attack's arrows (0: the most it may fire; ManyshotRules.ArrowsToFire).</summary>
    public int Arrows;

    /// <summary>The action was paid and its attacks began.</summary>
    public bool Started;
    public bool Refused;
    public string Refusal;
    public bool ActorDown;
    public bool CombatEnded;
    /// <summary>The opponents a Whirlwind Attack took, or the arrows a Manyshot attack fired.</summary>
    public int Count;
    public AttackSequenceOutcome Sequence;

    public void Refuse(string reason)
    {
        Refused = true;
        Refusal = reason;
    }
}

/// <summary>
/// GameManager partial class: Whirlwind Attack and Manyshot (combat basics step 19, CMB-022; PHB p.102, p.97), one core
/// each for PCs and NPCs, both through the shared attack sequence (<see cref="RunAttackSequence"/>; the Whirlwind and
/// Manyshot kinds). The catalog's whirlwind-attack, manyshot and stunning-fist entries run them
/// (<see cref="WhirlwindAttackActionExecutor"/>, <see cref="ManyshotActionExecutor"/>, <see cref="StunningFistActionExecutor"/>).
/// No UI follow-up here: the entries' UiAfter and the runner continue the PC's turn; ActionCatalogTests scans this file.
/// </summary>
public partial class GameManager
{
    /// <summary>
    /// A Whirlwind Attack (PHB p.102; <see cref="WhirlwindAttackRules"/>): the start gate, the opponents within reach
    /// fixed now, the full-round action paid, Sanctuary and Hide from Undead broken (PHB p.274, p.241), then one melee
    /// attack at full base attack bonus against each (<see cref="AttackSequenceRequest.ForWhirlwind"/>), with no Cleave.
    /// A refusal is logged and spends nothing.
    /// </summary>
    internal IEnumerator ActionCore_WhirlwindAttack(FeatAttackRequest req)
    {
        CharacterController actor = req != null ? req.Actor : null;
        if (actor == null || actor.Stats == null)
        {
            req?.Refuse("no actor");
            yield break;
        }
        string name = actor.Stats.CharacterName;
        List<CharacterController> all = GetAllCharacters();
        Legality start = WhirlwindAttackRules.StartRefusal(actor, all);
        if (!start.Ok)
        {
            req.Refuse(start.Reason);
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⛔", $"{PartyLog.Who(actor, name)} cannot use Whirlwind Attack: {start.Reason}."));
            yield break;
        }
        List<CharacterController> targets = WhirlwindAttackRules.Targets(actor, all);
        if (!ActionCosts.TryPay(actor, ActionCostType.FullRound))
        {
            req.Refuse("needs a full-round action");
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⛔", $"{PartyLog.Who(actor, name)} cannot use Whirlwind Attack: it needs a full-round action."));
            yield break;
        }
        req.Started = true;
        req.Count = targets.Count;
        CombatFlowService.BreakProtectiveWardsOnAttack(actor);
        var names = new List<string>();
        foreach (CharacterController t in targets)
            names.Add(t.Stats.CharacterName);
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("🌀",
            $"{PartyLog.Who(actor, name)} uses Whirlwind Attack: one attack at full base attack bonus against each of {targets.Count} opponent{(targets.Count == 1 ? "" : "s")} within reach ({string.Join(", ", names)})."));

        var seq = new AttackSequenceOutcome();
        req.Sequence = seq;
        yield return RunAttackSequence(AttackSequenceRequest.ForWhirlwind(this, actor, targets, req.Source), seq);
        req.CombatEnded = seq.CombatEnded || CurrentPhase == TurnPhase.CombatOver;
        req.ActorDown = seq.AttackerOutOfFight || CombatEndRules.IsOutOfFight(actor);
    }

    /// <summary>
    /// A Manyshot attack (PHB p.97; <see cref="ManyshotRules"/>): the start gate, the target within 30 ft., the arrows
    /// (<see cref="ManyshotRules.ArrowsToFire"/>), the standard action paid, Sanctuary and Hide from Undead broken, then
    /// one ranged step that fires every arrow on one roll (<see cref="AttackSequenceRequest.ForManyshot"/>). A refusal is
    /// logged and spends nothing.
    /// </summary>
    internal IEnumerator ActionCore_Manyshot(FeatAttackRequest req)
    {
        CharacterController actor = req != null ? req.Actor : null;
        if (actor == null || actor.Stats == null)
        {
            req?.Refuse("no actor");
            yield break;
        }
        string name = actor.Stats.CharacterName;
        Legality start = ManyshotRules.StartRefusal(actor);
        string refusal = start.Ok ? ManyshotRules.TargetRefusal(actor, req.Target) : start.Reason;
        int arrows = refusal == null ? ManyshotRules.ArrowsToFire(actor, req.Arrows) : 0;
        if (refusal == null && arrows < 2)
            refusal = "needs two arrows";
        if (refusal != null)
        {
            req.Refuse(refusal);
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⛔", $"{PartyLog.Who(actor, name)} cannot use Manyshot: {refusal}."));
            yield break;
        }
        if (!ActionCosts.TryPay(actor, ActionCostType.Standard))
        {
            req.Refuse("needs a standard action");
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⛔", $"{PartyLog.Who(actor, name)} cannot use Manyshot: it needs a standard action."));
            yield break;
        }
        req.Started = true;
        req.Count = arrows;
        CombatFlowService.BreakProtectiveWardsOnAttack(actor);
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("🏹",
            $"{PartyLog.Who(actor, name)} uses Manyshot: {arrows} arrows on one attack roll at {ManyshotRules.Penalty(arrows)} against {PartyLog.Who(req.Target)}."));

        var seq = new AttackSequenceOutcome();
        req.Sequence = seq;
        yield return RunAttackSequence(AttackSequenceRequest.ForManyshot(this, actor, req.Target, arrows, req.Source), seq);
        req.CombatEnded = seq.CombatEnded || CurrentPhase == TurnPhase.CombatOver;
        req.ActorDown = seq.AttackerOutOfFight || CombatEndRules.IsOutOfFight(actor);
    }
}

/// <summary>
/// The catalog's whirlwind-attack entry (combat basics step 19, CMB-022): <see cref="GameManager.ActionCore_WhirlwindAttack"/>
/// with the context's actor and side.
/// </summary>
public sealed class WhirlwindAttackActionExecutor : IActionExecutor
{
    public Legality CanStart(CharacterController actor)
    {
        GameManager gm = ExecutorUtil.Gm;
        return WhirlwindAttackRules.StartRefusal(actor, gm != null ? gm.GetCombatantsForRules() : null);
    }

    public Legality CanExecute(ActionContext ctx)
    {
        if (ctx == null)
            return Legality.Refused(LegalityBar.Other, "no context");
        return CanStart(ctx.Actor);
    }

    public IEnumerator Execute(ActionContext ctx, ActionOutcome o)
    {
        GameManager gm = ExecutorUtil.Gm;
        if (gm == null || ctx == null || ctx.Actor == null)
        {
            o.Refuse(Legality.Refused(LegalityBar.Other, "no actor"));
            yield break;
        }
        Legality start = CanStart(ctx.Actor);
        if (!start.Ok)
        {
            o.Refuse(start);
            yield break;
        }
        var req = new FeatAttackRequest { Actor = ctx.Actor, Source = ctx.Source };
        yield return gm.ActionCore_WhirlwindAttack(req);
        o.CoreOutcome = req;
        o.ActorDown = req.ActorDown;
        o.CombatEnded = req.CombatEnded;
        if (req.Refused)
        {
            o.Refuse(Legality.Refused(LegalityBar.Other, req.Refusal));
            o.RefusalLogged = true;
            yield break;
        }
        o.Performed = req.Started;
    }
}

/// <summary>
/// The catalog's manyshot entry (combat basics step 19, CMB-022): <see cref="GameManager.ActionCore_Manyshot"/> at the
/// context's target; the variant names the arrows ("2" to "4"; empty: the most it may fire).
/// </summary>
public sealed class ManyshotActionExecutor : IActionExecutor
{
    public Legality CanStart(CharacterController actor) => ManyshotRules.StartRefusal(actor);

    public Legality CanExecute(ActionContext ctx)
    {
        if (ctx == null)
            return Legality.Refused(LegalityBar.Other, "no context");
        Legality start = CanStart(ctx.Actor);
        if (!start.Ok)
            return start;
        string refusal = ManyshotRules.TargetRefusal(ctx.Actor, ctx.Target);
        return refusal == null ? Legality.Allowed() : Legality.Refused(LegalityBar.Target, refusal);
    }

    /// <summary>The arrows a variant names (0: the most).</summary>
    public static int ArrowsOf(string variant) => int.TryParse(variant, out int n) ? n : 0;

    public IEnumerator Execute(ActionContext ctx, ActionOutcome o)
    {
        GameManager gm = ExecutorUtil.Gm;
        if (gm == null || ctx == null || ctx.Actor == null)
        {
            o.Refuse(Legality.Refused(LegalityBar.Other, "no actor"));
            yield break;
        }
        Legality legal = CanExecute(ctx);
        if (!legal.Ok)
        {
            o.Refuse(legal);
            yield break;
        }
        var req = new FeatAttackRequest { Actor = ctx.Actor, Source = ctx.Source, Target = ctx.Target, Arrows = ArrowsOf(ctx.Variant) };
        yield return gm.ActionCore_Manyshot(req);
        o.CoreOutcome = req;
        o.ActorDown = req.ActorDown;
        o.CombatEnded = req.CombatEnded;
        if (req.Refused)
        {
            o.Refuse(Legality.Refused(LegalityBar.Other, req.Refusal));
            o.RefusalLogged = true;
            yield break;
        }
        o.Performed = req.Started;
    }
}

/// <summary>
/// The catalog's stunning-fist entry (combat basics step 19, CMB-022; PHB p.101): the free declaration before the next
/// unarmed attack (<see cref="StunningFistRules.Declare"/>); the attack that carries it is any attack action's.
/// </summary>
public sealed class StunningFistActionExecutor : IActionExecutor
{
    public Legality CanStart(CharacterController actor)
    {
        GameManager gm = ExecutorUtil.Gm;
        if (gm == null)
            return Legality.Refused(LegalityBar.Other, "no game");
        return StunningFistRules.DeclareRefusal(actor, gm.CurrentCharacter);
    }

    public Legality CanExecute(ActionContext ctx)
    {
        if (ctx == null)
            return Legality.Refused(LegalityBar.Other, "no context");
        return CanStart(ctx.Actor);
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
        string line = StunningFistRules.Declare(ctx.Actor);
        o.Performed = true;
        gm.CombatUI?.ShowCombatLog(CombatLogHelper.Info("👊", line));
        gm.Combat_UpdateAllStatsUI();
    }
}
