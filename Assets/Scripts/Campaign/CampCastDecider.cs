using System;

/// <summary>
/// The decider of a cast outside a fight (gameplay loop step 30), beside <see cref="UiCastDecider"/> and
/// <see cref="AiCastDecider"/>: every choice was made before the cast (<see cref="SpellCastRequest.ForCamp(CharacterController, CharacterController, SpellData, MetamagicData, CastSource, CastChoices)"/>),
/// so it asks nobody, opens no menu and makes no choice itself. It holds no rule.
/// </summary>
public sealed class CampCastDecider : ICastDecider
{
    public static readonly CampCastDecider Instance = new CampCastDecider();

    private CampCastDecider() { }

    public bool IsSynchronous => true;

    /// <summary>Only when the choices the spell needs are on the request (<see cref="SpellCampRules.MissingChoice"/>).</summary>
    public bool CanFill(SpellCastRequest req) => req == null || SpellCampRules.MissingChoice(req.Spell, req.Choices) == null;

    public CastChoiceFill FillChoices(GameManager gm, CastContext ctx) => CastChoiceFill.Filled;

    /// <summary>The caster stands beside the target: the touch comes with the casting (PHB p.141).</summary>
    public void ChooseTouchDelivery(GameManager gm, CastContext ctx, Action<CastTouchDelivery> answer) => answer?.Invoke(CastTouchDelivery.CastNow);

    public void ChooseProvocation(GameManager gm, CastContext ctx, Action<CastProvocationAnswer> answer) => AiCastDecider.Instance.ChooseProvocation(gm, ctx, answer);

    public bool ForgoSave(CharacterController self, CharacterController caster, SpellData spell) => AiCastDecider.Instance.ForgoSave(self, caster, spell);

    public void BeforeCombatEndCheck(GameManager gm, CastContext ctx) { }

    /// <summary>The panels read the creatures anew, as after an NPC's cast. No action menu, no pause.</summary>
    public void OnCastFinished(GameManager gm, CastContext ctx, CastOutcome outcome) => gm.AiOnCastFinished(ctx, outcome);
}
