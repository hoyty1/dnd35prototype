using System.Collections.Generic;

/// <summary>
/// Starting and joining a grapple (combat basics step 20, CMB-121, CMB-260, CMB-294; PHB p.156-157). Pure rules shared by
/// the maneuver core's legality (GameManager.CanStartManeuver: a refused attempt spends nothing), the resolver
/// (CharacterController.ResolveGrapple), the attack-of-opportunity rule (ThreatSystem.GetManeuverAoOProvokers: no step 1
/// AoO from a target that is already grappling) and the AI's proposal (AiManeuverChooser.Propose), for PCs and NPCs alike.
/// <list type="bullet">
/// <item>Joining (PHB p.157): against a target already grappling someone else the grab succeeds automatically and the
/// target gets no attack of opportunity; the opposed grapple check (against the target, the opponent the joiner picks)
/// remains, and a won check deals the unarmed strike damage and moves the joiner into the target's space as any won hold.</item>
/// <item>Multiple grapplers (PHB p.157): up to four creatures of the target's size can grapple it; a smaller one counts
/// half, one a size larger double, one two or more sizes larger four times (<see cref="GrapplerUnits"/>).</item>
/// <item>Kept refused (CMB-163, the one grapple link per Improved Grab holder): a grapple with an Improved Grab hold with
/// one body part in it, and a grapple started by a creature already in a grapple.</item>
/// </list>
/// </summary>
public static class GrappleEntryRules
{
    /// <summary>The most creatures of the target's own size that can grapple it at once (PHB p.157).</summary>
    public const float MaxGrapplerUnits = 4f;

    /// <summary>
    /// True when a grapple started on <paramref name="target"/> joins its grapple (PHB p.157): the target is already
    /// grappling someone else (it is grappled, not an Improved Grab holder with one body part, which is not, MM p.310).
    /// A pure read (CharacterController.IsGrapplingAnyone): the AI's pricing and the AoO rule call it, so it ends no link.
    /// </summary>
    public static bool IsJoin(CharacterController target)
        => target != null && target.Stats != null && target.IsGrapplingAnyone();

    /// <summary>
    /// How much <paramref name="grappler"/> counts against the four-creature limit on <paramref name="grappled"/> (PHB p.157):
    /// 1/2 when it is one or more size categories smaller than the grappled creature, 1 at the same size, 2 one size larger,
    /// 4 two or more sizes larger.
    /// </summary>
    public static float GrapplerUnits(CharacterController grappler, CharacterController grappled)
    {
        if (grappler == null || grappled == null)
            return 1f;
        int diff = (int)grappler.GetCurrentSizeCategory() - (int)grappled.GetCurrentSizeCategory();
        if (diff < 0) return 0.5f;
        if (diff == 0) return 1f;
        if (diff == 1) return 2f;
        return 4f;
    }

    /// <summary>The count of the creatures grappling <paramref name="target"/> now (<see cref="GrapplerUnits"/> summed).</summary>
    public static float UnitsGrappling(CharacterController target)
    {
        float units = 0f;
        if (target == null)
            return units;
        List<CharacterController> opponents = target.GetDirectGrappleOpponents();
        for (int i = 0; i < opponents.Count; i++)
            units += GrapplerUnits(opponents[i], target);
        return units;
    }

    /// <summary>
    /// Why <paramref name="attacker"/> may not start (or join) a grapple on <paramref name="target"/> now, or null when it
    /// may. Pure: no dice, nothing spent. The touch attack, the size limit on the hold and the opposed check are the
    /// resolver's; the cost (an attack left) is the maneuver core's.
    /// </summary>
    public static string StartRefusal(CharacterController attacker, CharacterController target)
    {
        if (attacker == null || attacker.Stats == null || target == null || target.Stats == null)
            return "No valid grapple target.";

        if (attacker.Stats.IsSwarm)
            return $"{attacker.Stats.CharacterName} cannot initiate grapples while in swarm form.";

        if (target.Stats.IsSwarm)
            return $"{target.Stats.CharacterName} is a swarm and cannot be grappled.";

        if (!attacker.CanUseStandardGrapple())
            return $"{attacker.Stats.CharacterName} cannot initiate a standard grapple right now.";

        // A creature in a grapple takes the grapple's actions; it starts no other grapple (PHB p.156). A holder with one body
        // part (not IsGrappling, MM p.310) counts too (CMB-163).
        if (attacker.IsInAnyGrappleLink(out CharacterController currentOpponent))
            return $"{attacker.Stats.CharacterName} is already in a grapple with {NameOf(currentOpponent)}.";

        if (!target.IsInAnyGrappleLink(out CharacterController targetOpponent))
            return null;

        // An Improved Grab hold with one body part: the holder is not grappled and keeps one grapple link, so no creature
        // grapples the holder or joins the grapple of the creature it holds (CMB-163).
        if (!target.IsGrapplingAnyone() || target.IsGrappleGroupWithBodyPartHold())
            return $"{target.Stats.CharacterName} is already in a grapple with {NameOf(targetOpponent)}: an Improved Grab hold with one body part, which no other creature can join (CMB-163).";

        if (UnitsGrappling(target) + GrapplerUnits(attacker, target) > MaxGrapplerUnits)
            return $"{target.Stats.CharacterName} is already grappled by as many creatures as can grapple it (PHB p.157: up to four of its size).";

        return null;
    }

    private static string NameOf(CharacterController c)
        => c != null && c.Stats != null ? c.Stats.CharacterName : "another creature";
}
