using System.Collections;

/// <summary>
/// Delay (status New; combat basics step 15, CMB-029; PHB p.160, Table 8-2: no action; design choice D2, reading R3): the
/// actor, on its own turn and before any action, waits to act right after <see cref="ActionContext.Target"/> (the actor
/// itself: its own next count, where the delayed action is lost). The rule is <see cref="DelayRules"/>; the executor
/// records the delay in the turn order (GameManager.ActionCore_Delay, TurnService.BeginDelay) and logs it. It spends
/// nothing; the caller then ends the turn (the PC runner through the entry's UiAfter EndTurn, an NPC turn routine as
/// usual), and GameManager.NextInitiativeTurn skips the end-of-turn effects of a creature that is delaying: they come at
/// the end of its delayed turn. The PC's Delay button (GameManager.OnDelayButtonPressed: the creature list in initiative
/// order) and the harness's Step.Delay run it; the AI never delays (D3).
/// </summary>
public sealed class DelayActionExecutor : IActionExecutor
{
    public Legality CanStart(CharacterController actor)
    {
        GameManager gm = ExecutorUtil.Gm;
        if (gm == null)
            return Legality.Refused(LegalityBar.Other, "no game");
        return DelayRules.StartRefusal(actor, gm.TurnOrder);
    }

    public Legality CanExecute(ActionContext ctx)
    {
        if (ctx == null)
            return Legality.Refused(LegalityBar.Other, "no context");
        Legality start = CanStart(ctx.Actor);
        if (!start.Ok)
            return start;
        GameManager gm = ExecutorUtil.Gm;
        return DelayRules.TargetRefusal(ctx.Actor, ctx.Target, gm != null ? gm.TurnOrder : null);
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
        if (gm == null || !gm.ActionCore_Delay(ctx.Actor, ctx.Target))
        {
            o.Refuse(Legality.Refused(LegalityBar.Other, "the turn order refused the delay"));
            yield break;
        }
        o.Performed = true;
    }
}

/// <summary>
/// Ready (status New; combat basics step 16, CMB-029; PHB p.160, Table 8-2: a standard action that provokes no attack of
/// opportunity; design choice D1, owner question Q3's default triggers T1-T4): the actor, on its own turn, readies the
/// <see cref="ReadiedAction"/> in <see cref="ActionContext.CoreRequest"/> (its trigger, the action and the 5-foot-step
/// allowance). The rule is <see cref="ReadyRules"/>; the executor stores it (GameManager.ActionCore_Ready: the standard
/// action, or ReadyCounterspell for a counterspell) and logs it. The trigger points fire it (GameManager.ReadyAction.cs).
/// The PC's Ready panel (GameManager.OnReadyButtonPressed), the AI's three clear cases (AiReadyChoice, D3) and the harness's
/// Step.Ready run it (combat basics step 17); CMB-322 keeps the readied kinds and trigger points not built.
/// </summary>
public sealed class ReadyActionExecutor : IActionExecutor
{
    public Legality CanStart(CharacterController actor)
    {
        GameManager gm = ExecutorUtil.Gm;
        if (gm == null)
            return Legality.Refused(LegalityBar.Other, "no game");
        return ReadyRules.StartRefusal(actor, gm.TurnOrder);
    }

    public Legality CanExecute(ActionContext ctx)
    {
        if (ctx == null)
            return Legality.Refused(LegalityBar.Other, "no context");
        Legality start = CanStart(ctx.Actor);
        if (!start.Ok)
            return start;
        var readied = ctx.CoreRequest as ReadiedAction;
        if (readied == null)
            return Legality.Refused(LegalityBar.Other, "no readied action named");
        return ReadyRules.TemplateRefusal(ctx.Actor, readied);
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
        if (gm == null || !gm.ActionCore_Ready(ctx.Actor, (ReadiedAction)ctx.CoreRequest))
        {
            o.Refuse(Legality.Refused(LegalityBar.Action, "the readied action could not be paid"));
            yield break;
        }
        o.Performed = true;
    }
}

/// <summary>
/// Start a full-round action (status New; combat basics step 22, CMB-278, SPL-168; PHB p.142, a standard action): the
/// actor, limited to a single action this turn (StartedFullRoundRules.ActorRefusal), spends a standard action to start
/// loading a heavy crossbow, a coup de grace or a full-round casting
/// (<see cref="StartedFullRoundRules"/>), named by <see cref="ActionContext.CoreRequest"/> (a
/// <see cref="StartedFullRoundAction"/>) or by <see cref="ActionContext.Variant"/> ("reload", "coup-de-grace" with the
/// context's target, "cast" with its spell). The core stores it (GameManager.ActionCore_StartFullRound); the creature
/// completes it next turn with the action itself at a standard action's cost. The PC's Start Full-Round button
/// (GameManager.OnStartFullRoundButtonPressed), the AI (AIService.TryStartedFullRoundTurn: a creature limited to one
/// action starts a heavy crossbow's load or a coup de grace) and the harness's Step.StartFullRound run it.
/// </summary>
public sealed class StartFullRoundActionExecutor : IActionExecutor
{
    public Legality CanStart(CharacterController actor)
    {
        GameManager gm = ExecutorUtil.Gm;
        if (gm == null)
            return Legality.Refused(LegalityBar.Other, "no game");
        Legality actorBar = StartedFullRoundRules.ActorRefusal(actor, gm.TurnOrder);
        if (!actorBar.Ok)
            return actorBar;
        return StartedFullRoundRules.Candidates(actor).Count > 0
            ? Legality.Allowed()
            : Legality.Refused(LegalityBar.Other, "no full-round action it could start (a heavy crossbow's load, a coup de grace or a 1-round casting)");
    }

    /// <summary>The started action the context names (its CoreRequest, else its variant, target and spell).</summary>
    public static StartedFullRoundAction TemplateOf(ActionContext ctx)
        => ctx == null ? null
            : ctx.CoreRequest as StartedFullRoundAction ?? StartedFullRoundRules.FromVariant(ctx.Actor, ctx.Variant, ctx.Target, ctx.Spell);

    public Legality CanExecute(ActionContext ctx)
    {
        if (ctx == null)
            return Legality.Refused(LegalityBar.Other, "no context");
        GameManager gm = ExecutorUtil.Gm;
        if (gm == null)
            return Legality.Refused(LegalityBar.Other, "no game");
        Legality actorBar = StartedFullRoundRules.ActorRefusal(ctx.Actor, gm.TurnOrder);
        if (!actorBar.Ok)
            return actorBar;
        StartedFullRoundAction template = TemplateOf(ctx);
        if (template == null)
            return Legality.Refused(LegalityBar.Other, "no full-round action named");
        return StartedFullRoundRules.TemplateRefusal(ctx.Actor, template);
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
        if (gm == null || !gm.ActionCore_StartFullRound(ctx.Actor, TemplateOf(ctx)))
        {
            o.Refuse(Legality.Refused(LegalityBar.Action, "the standard action could not be paid"));
            yield break;
        }
        o.Performed = true;
    }
}
