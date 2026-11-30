using System.Collections;

/// <summary>
/// Direct a spell effect (batch 15 step 14, R12; docs/designs/npc_spellcasting_batch15.md): move the actor's own
/// controllable spell effect, a Flaming Sphere today, as a move action that does not provoke (PHB p.141 Table 8-2, direct
/// or redirect an active spell; PHB p.232). The rule is GameManager.CheckDirectSpellEffect and the act
/// GameManager.TryDirectSpellEffect, one for every creature: the PC's Control Flaming Sphere button and its destination
/// click (RunPlayerAction) and the AI's DirectEffect choice after a standard action (AIService.UseMoveAfterStandardAction,
/// RunAIAction) reach them only through this executor. The context's <see cref="ActionContext.Cell"/> is the destination:
/// an empty square the sphere rolls to, or a creature's square, which it rams from the square beside it.
/// </summary>
public sealed class DirectSpellEffectExecutor : IActionExecutor
{
    public Legality CanStart(CharacterController actor)
    {
        GameManager gm = ExecutorUtil.Gm;
        return gm != null ? gm.CheckDirectSpellEffect(actor, null) : Legality.Refused(LegalityBar.Other, "no GameManager");
    }

    public Legality CanExecute(ActionContext ctx)
    {
        if (ctx == null)
            return Legality.Refused(LegalityBar.Other, "no context");
        if (ctx.Actor == null || ctx.Actor.Stats == null)
            return Legality.Refused(LegalityBar.Target, "no actor");
        if (!ctx.Cell.HasValue)
            return Legality.Refused(LegalityBar.Target, "no destination chosen");
        GameManager gm = ExecutorUtil.Gm;
        return gm != null ? gm.CheckDirectSpellEffect(ctx.Actor, ctx.Cell) : Legality.Refused(LegalityBar.Other, "no GameManager");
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
        o.Performed = gm.TryDirectSpellEffect(ctx.Actor, ctx.Cell.Value, out Legality refusal);
        if (!o.Performed)
            o.Refuse(refusal);
    }
}
