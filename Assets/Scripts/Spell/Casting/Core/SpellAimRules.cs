// ============================================================================
// SpellAimRules.cs: a ray, a thrown flame or a touch at a foe that the caster does not see.
//
// Batch 17 step 9 (docs/designs/fair_sight_batch17.md, readings R4, R11, R14 and DR10; SPL-329). A ray is aimed as a ranged weapon
// is, so it may be fired into the dark or at an invisible creature (PHB p.175-176), and a touch needs no sight (PHB p.175). Such a
// spell goes to a square, by the rules of a weapon attack (SquareAttackRules): where the caster believes its foe to be, or a square
// the player picks. The cast core (legality, then who is struck), the PC's targeting and the AI's choice all ask here.
// ============================================================================
using System;
using DND35e.Identifiers;
using UnityEngine;

internal static class SpellAimRules
{
    /// <summary>Whether <paramref name="spell"/> is aimed as an attack is: a ray or another ranged touch, Produce Flame's thrown flame (PHB p.265), or a melee touch.</summary>
    internal static bool GoesAtSquares(SpellData spell)
        => spell != null && (spell.IsMeleeTouchSpell() || IsRay(spell));

    /// <summary>The ranged ones of <see cref="GoesAtSquares"/>: a ray or another ranged touch, and Produce Flame.</summary>
    internal static bool IsRay(SpellData spell)
        => spell != null && (spell.IsRangedTouchSpell() || string.Equals(spell.SpellId, SpellNames.PRODUCE_FLAME, StringComparison.Ordinal));

    /// <summary>
    /// Whether this cast goes to a square: one the player picked, or that of an enemy the caster does not see. Not the touch of a held
    /// charge made as an attack step, whose square the attack sequence has settled, nor one made as an attack of opportunity.
    /// </summary>
    internal static bool IsAtSquare(SpellCastRequest req)
    {
        if (req == null || req.Caster == null || req.Aim == null || req.Aim.Target == null || req.ResolveKind != CastResolveKind.Single
            || req.DeliveryStepCommitted || req.DeliveryAsAoO || !GoesAtSquares(req.Spell))
            return false;
        return AttackSquare.IsFree(req.Aim.Square)
            || (req.Aim.Target != req.Caster && TeamUtility.IsEnemy(req.Caster, req.Aim.Target) && !SightRules.Sees(req.Caster, req.Aim.Target));
    }

    /// <summary>The legality of <paramref name="req"/>'s aim (<see cref="IsAtSquare"/>), at the cast's own range, and the square it goes to.</summary>
    internal static Legality Check(SpellCastRequest req, out AttackAim aim)
    {
        Legality legality = Check(req.Caster, req.Aim.Target, req.Aim.Square, req.Spell, CasterLevelRules.RangeSquares(req), out aim);
        // A ray loosed blindly in the dark is judged at the foe's true place, as a shot is (SquareAttackRules.Check); a free square was measured.
        if (legality.Ok && aim != null && aim.Random && !AttackSquare.IsFree(req.Aim.Square) && !CasterLevelRules.InRange(req, req.Aim.Target))
            return Legality.Refused(LegalityBar.Range, $"{req.Aim.Target.Stats.CharacterName} is out of the range of {req.Spell.Name}");
        return legality;
    }

    /// <summary>The same for the player's click and the highlight, before there is a cast to judge.</summary>
    internal static Legality Check(CharacterController caster, CharacterController target, AttackSquare? square, SpellData spell, int rangeSquares, out AttackAim aim)
        => SquareAttackRules.Check(caster, target, square, DirectAttackKind.Spell, IntentFor(spell, rangeSquares), AttackLegalityChecks.All, stepRange: false, out aim);

    /// <summary>
    /// Who is in the square the cast goes to (<see cref="SquareAttackRules.FindStruck"/>; a ray in the dark draws its direction, DMG p.302),
    /// or null when nobody is. <paramref name="aim"/> as <see cref="Check(SpellCastRequest, out AttackAim)"/> gave it.
    /// </summary>
    internal static CharacterController FindStruck(SpellCastRequest req, AttackAim aim)
    {
        SquareAttackRules.FindStruck(aim, req.Caster, req.Aim.Target, DirectAttackKind.Spell,
            IntentFor(req.Spell, CasterLevelRules.RangeSquares(req)), ranged: !req.Spell.IsMeleeTouchSpell());
        return aim.Struck;
    }

    /// <summary>
    /// Whether <paramref name="caster"/> may choose the enemy <paramref name="target"/>, as far as it knows (the AI's choice): it sees it, has a
    /// square of it in mind, or, blinded by the dark, may loose a ray at random (DMG p.302). What it knows, never a legality.
    /// </summary>
    internal static bool KnowsWhereToAimRay(CharacterController caster, CharacterController target)
        => SightRules.Sees(caster, target) || SquareAttackRules.KnowsAPlaceOf(caster, target) || SquareAttackRules.StrikesAtRandom(caster, target);

    /// <summary>
    /// Whether the player's click at <paramref name="square"/>, where the character has no foe in mind, may loose the spell there: it has
    /// cause to suspect somebody it does not see, or the square is dark to it (PHB p.175: "into the dark"). Any other empty square is a slip.
    /// </summary>
    internal static bool MayAimAtFreeSquare(CharacterController caster, Vector2Int square)
        => caster != null && (SquareAttackRules.SuspectsAnUnseenFoe(caster)
            || LightField.IsDarkFor(caster, square, caster.ElevationFeet, VerticalGeometry.FeetPerSquare));

    /// <summary>The cast core's reason token of a refused aim.</summary>
    internal static string ReasonOf(SpellCastRequest req, Legality refusal)
    {
        switch (refusal.Bar)
        {
            case LegalityBar.Reach:
            case LegalityBar.Range:
                return "out-of-range";
            case LegalityBar.Terrain:
                return "no-line-of-effect";
            case LegalityBar.Charm:
                return "charmed";
            case LegalityBar.Target:
                return "invalid-target";
        }
        return !AttackSquare.IsFree(req.Aim.Square) && !WardSaveLedger.Predict(req.Caster, req.Aim.Target).Ok ? "ward-save-failed" : "resilient-sphere";
    }

    private static AttackIntent IntentFor(SpellData spell, int rangeSquares)
    {
        AttackIntent intent = AttackIntent.ForSpell(spell);
        intent.SpellRangeSquares = Mathf.Max(1, rangeSquares); // a touch: one square, as CasterLevelRules.InRange
        return intent;
    }
}
