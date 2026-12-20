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
