// ============================================================================
// PrecisionRules.cs: what sight does to precision damage, the sneak attack and the ranger's favored enemy bonus.
//
// Batch 17 step 3b (docs/designs/fair_sight_batch17.md, readings R1, R13, DR16, DR26 and DR40; CMB-302, CMB-311, CMB-282's
// sneak dice, CRE-300). One rule for the weapon core, the coup de grace and the grapple damage, for PCs and NPCs alike. It
// rolls nothing, writes nothing and never reads IsControllable.
// ============================================================================
using DND35e.Identifiers;

/// <summary>Whether an attacker sees its target well enough for precision damage.</summary>
public static class PrecisionRules
{
    /// <summary>
    /// Why <paramref name="attacker"/> cannot sneak attack <paramref name="target"/>, or null when nothing bars it: it must
    /// see the target, and see it without concealment (PHB p.50). So a blinded rogue never can, and one with See Invisibility
    /// can against an invisible foe (DR26). Blur, Displacement and its cloak bar it, unless the attacker has True Seeing or an
    /// outline shows where the target is (PHB p.206, p.223, p.229), or blindsight perceives it (DMG p.290); Blink does, unless the attacker sees the invisible (PHB p.206). Entropic Shield is no concealment (PHB p.227, DR40), and an incorporeal body has its own immunity
    /// (CharacterController.IsTargetImmuneToSneakAttackDamage). Not the question True Strike asks
    /// (CharacterController.GetConcealmentMissChance): R1's table answers the two apart.
    /// </summary>
    public static string WhyNoSneakAttack(CharacterController attacker, CharacterController target, bool isRanged)
    {
        if (attacker == null || target == null)
            return null;

        bool outlined = target.IsOutlinedByFaerieFire;
        SightLook look = SightRules.Look(target, new SightQuery { Viewer = attacker, Ranged = isRanged, Outlined = outlined });
        if (!look.Sees)
            return "the attacker does not see the target" + Named(look.Why);
        if (look.Concealment > 0)
            return "target has concealment" + Named(look.Why);

        bool cloak = target.Stats != null && target.Stats.DisplacementMissChance > 0;
        if (!outlined && (cloak || HasEffect(target, SpellNames.DISPLACEMENT)) && !target.SeesPastDisplacement(attacker))
            return "target has concealment (displacement)";
        if (target.HasActiveBlinkEffect && !attacker.CanSeeInvisible(target))
            return "target has concealment (Blink)";
        return null;
    }

    /// <summary>
    /// Whether <paramref name="ranger"/>'s favored enemy bonus counts on a damage roll against <paramref name="target"/>. An
    /// incorporeal creature and an invisible one take no damage from being a favored enemy (DMG p.295), the invisible one only
    /// from a ranger that does not see it (DR26), and a ranger deals none to a creature that darkness keeps it from seeing (DMG
    /// p.302, judged for the pair, DR2; <see cref="SightRules.IsHiddenByDarkness"/>). Plain concealment does not stop it (PHB p.47).
    /// </summary>
    public static bool FavoredEnemyDamageCounts(CharacterController ranger, CharacterController target)
        => ranger != null && target != null && !target.IsIncorporeal && !IsInvisibleAndUnseen(ranger, target)
            && (!SightRules.IsHiddenByDarkness(ranger, target) || OtherSenses.PerceivesByBlindsight(ranger, target));

    /// <summary>
    /// <paramref name="subject"/> is invisible and <paramref name="viewer"/> does not see through that; a viewer that is blinded,
    /// or that darkness keeps from seeing it, sees through nothing, whatever spell it has on. Blindsight perceives it all the same.
    /// </summary>
    internal static bool IsInvisibleAndUnseen(CharacterController viewer, CharacterController subject)
        => SightRules.IsInvisibleTo(SightRules.CannotUseEyesOn(viewer, subject) ? null : viewer, subject)
            && !OtherSenses.PerceivesByBlindsight(viewer, subject);

    private static bool HasEffect(CharacterController creature, string spellId)
        => creature.StatusEffectManager != null && creature.StatusEffectManager.HasEffect(spellId);

    private static string Named(string why) => string.IsNullOrEmpty(why) ? string.Empty : " (" + why + ")";
}
