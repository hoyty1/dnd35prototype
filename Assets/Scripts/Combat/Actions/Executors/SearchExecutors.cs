using System.Collections;

/// <summary>
/// Groping for an unseen foe (status New; batch 17 step 9, CMB-303; DMG p.295, p.302-303): a standard action, a touch into each of two
/// adjacent squares (<see cref="ActionContext.CoreRequest"/>, a GropeRequest). CanStart never depends on whether there is a foe to find. The PC's
/// Grope button, the AI's search (AIService.TryGropeForAI) and the harness's Step.Grope run it alike, through GropeRules.
/// </summary>
public sealed class GropeActionExecutor : IActionExecutor
{
    public Legality CanStart(CharacterController actor)
    {
        Legality alive = ExecutorUtil.Alive(actor);
        return alive.Ok ? SupportLegality.FromReason(GropeRules.StartRefusal(actor)) : alive;
    }

    public Legality CanExecute(ActionContext ctx)
    {
        if (ctx == null)
            return Legality.Refused(LegalityBar.Other, "no context");
        Legality start = CanStart(ctx.Actor);
        return start.Ok ? GropeRules.Check(ctx.Actor, ctx.CoreRequest as GropeRequest) : start;
    }

    public IEnumerator Execute(ActionContext ctx, ActionOutcome o)
    {
        Legality legal = CanExecute(ctx);
        if (legal.Ok && !ActionCosts.TryPay(ctx.Actor, ActionCostType.Standard))
            legal = Legality.Refused(LegalityBar.Action, "no standard action left");
        if (!legal.Ok)
        {
            o.Refuse(legal);
            yield break;
        }
        o.Performed = true;
        GameManager gm = ExecutorUtil.Gm;
        o.CoreOutcome = GropeRules.Resolve(ctx.Actor, (GropeRequest)ctx.CoreRequest, gm);
        gm?.Combat_UpdateAllStatsUI();
    }
}

/// <summary>
/// Looking, listening or smelling again for unseen foes (status New; batch 17 step 9, CMB-183, CRE-308; PHB p.79, p.83, MM p.314): a move
/// action, its <see cref="ActionContext.Variant"/> "spot", "listen" or "smell" (NoticeRules.TryAgain). The PC's Look / Listen button, the AI's
/// search (AIService) and the harness's Step.LookAgain run it alike.
/// </summary>
public sealed class LookAgainActionExecutor : IActionExecutor
{
    public Legality CanStart(CharacterController actor)
    {
        Legality alive = ExecutorUtil.Alive(actor);
        if (!alive.Ok)
            return alive;
        string grappled = GameManager.GetSupportActionGrappleRefusal(actor);
        if (grappled != null)
            return SupportLegality.FromReason(grappled);
        if (!ActionCosts.CanAfford(actor, ActionCostType.Move))
            return Legality.Refused(LegalityBar.Action, "no move action left");
        string spot = NoticeRules.TryAgainRefusal(actor, NoticeRules.SpotVariant);
        return spot == null || NoticeRules.TryAgainRefusal(actor, NoticeRules.ListenVariant) == null || NoticeRules.TryAgainRefusal(actor, NoticeRules.SmellVariant) == null
            ? Legality.Allowed()
            : Legality.Refused(LegalityBar.Condition, spot);
    }

    public Legality CanExecute(ActionContext ctx)
    {
        if (ctx == null)
            return Legality.Refused(LegalityBar.Other, "no context");
        Legality start = CanStart(ctx.Actor);
        if (!start.Ok)
            return start;
        string reason = NoticeRules.TryAgainRefusal(ctx.Actor, ctx.Variant);
        return reason == null ? Legality.Allowed() : Legality.Refused(LegalityBar.Condition, reason);
    }

    public IEnumerator Execute(ActionContext ctx, ActionOutcome o)
    {
        Legality legal = CanExecute(ctx);
        if (legal.Ok && !ActionCosts.TryPay(ctx.Actor, ActionCostType.Move))
            legal = Legality.Refused(LegalityBar.Action, "no move action left");
        if (!legal.Ok)
        {
            o.Refuse(legal);
            yield break;
        }
        o.Performed = true;
        GameManager gm = ExecutorUtil.Gm;
        o.CoreOutcome = NoticeRules.TryAgain(ctx.Actor, ctx.Variant, gm != null ? gm.GetCombatantsForRules() : null, gm);
        gm?.Combat_UpdateAllStatsUI();
    }
}
