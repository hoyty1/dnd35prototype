using UnityEngine;

/// <summary>
/// Maneuvers at a foe the attacker does not see (batch 17 step 9 item 4, docs/designs/fair_sight_batch17.md; CMB-447; PHB p.152, DMG p.295,
/// p.302): like any attack, a trip, disarm, sunder, grapple, bull rush or feint goes to the square where the attacker thinks the foe is,
/// and finds whoever is there, or nobody. The maneuver core (GameManager.ExecuteManeuver) uses it for PCs and NPCs alike. A coup de
/// grace on an unseen foe is another rule (PHB p.154, CMB-282).
/// </summary>
internal static class ManeuverAimRules
{
    /// <summary>The maneuvers made at one opponent in reach. An overrun and a charge's bull rush are moves.</summary>
    internal static bool GoesAtSquares(SpecialAttackType type)
        => type == SpecialAttackType.Trip || type == SpecialAttackType.Disarm || type == SpecialAttackType.Sunder
           || type == SpecialAttackType.Grapple || type == SpecialAttackType.BullRushAttack || type == SpecialAttackType.Feint;

    internal static bool IsAtSquare(ManeuverRequest req)
        => req != null && GoesAtSquares(req.Type) && (AttackSquare.IsFree(req.Square) || !SightRules.Sees(req.Attacker, req.Target));

    /// <summary>
    /// Whether the attacker may make the maneuver at the square it means, and at which (<paramref name="aim"/>). It asks what the
    /// attacker knows: whether the creature there can be tripped, grappled or pushed shows only when it is tried.
    /// </summary>
    internal static Legality Check(ManeuverRequest req, out AttackAim aim)
    {
        aim = null;
        string bar = AttackerBar(req.Attacker, req.Type);
        return bar != null ? Legality.Refused(LegalityBar.Condition, bar)
            : SquareAttackRules.Check(req.Attacker, req.Target, req.Square, DirectAttackKind.Maneuver, req.Intent ?? AttackIntent.ForManeuver(req.Type),
                AttackLegalityChecks.All, false, out aim);
    }

    /// <summary>What keeps the attacker itself from the maneuver, whoever it is made at (CanTrip, CanBullRush, GrappleEntryRules), or null.</summary>
    private static string AttackerBar(CharacterController attacker, SpecialAttackType type)
    {
        string name = attacker.Stats.CharacterName;
        switch (type)
        {
            case SpecialAttackType.Trip:
                return attacker.Stats.IsSwarm ? $"{name} cannot make trip attempts while in swarm form"
                    : attacker.IsIncorporeal ? $"{name} is incorporeal and cannot trip" : null;
            case SpecialAttackType.BullRushAttack:
                return attacker.Stats.IsSwarm ? "a swarm cannot bull rush"
                    : attacker.IsIncorporeal ? "an incorporeal creature cannot physically push another"
                    : attacker.IsGrappling() || attacker.IsPinned() ? "cannot bull rush while grappling" : null;
            case SpecialAttackType.Grapple:
                return attacker.Stats.IsSwarm || !attacker.CanUseStandardGrapple() ? $"{name} cannot start a grapple"
                    : attacker.IsInAnyGrappleLink(out _) ? $"{name} is already in a grapple" : null;
            default:
                return null;
        }
    }

    /// <summary>
    /// Finds who is in the square, once the maneuver is paid for: null when nobody is, or when it cannot be tried on whoever is there (a foe
    /// too big to trip, a swarm, one with nothing to disarm), which the attacker learns no more of than that it failed.
    /// </summary>
    internal static CharacterController FindStruck(ManeuverRequest req, AttackAim aim)
    {
        SquareAttackRules.FindStruck(aim, req.Attacker, req.Target, DirectAttackKind.Maneuver, req.Intent, ranged: false);
        CharacterController struck = aim.Struck;
        if (struck == null || req.Attacker.IsBarredFromSpecialAttackOn(req.Type, struck, out _))
            return null;
        switch (req.Type)
        {
            case SpecialAttackType.Grapple:
                return GrappleEntryRules.StartRefusal(req.Attacker, struck) == null ? struck : null;
            case SpecialAttackType.Disarm:
                return struck.HasDisarmableWeaponEquipped() ? struck : null;
            case SpecialAttackType.Sunder:
                return struck.HasSunderableItemEquipped() ? struck : null;
            default:
                return struck;
        }
    }

    /// <summary>
    /// A maneuver that met nobody: rolled like any other for nothing (R11), heard as an attack is, and the end of an invisibility that an
    /// attack ends. A feint is no attack and rolls its Bluff check only.
    /// </summary>
    internal static SpecialAttackResult MeetNobody(ManeuverRequest req, AttackAim aim)
    {
        NoticeRules.FoughtOrSpoke(req.Attacker);
        if (req.Type == SpecialAttackType.Feint)
            DiceService.D20("Feint Bluff check");
        else
        {
            req.Attacker.BreakInvisibility("attack action");
            TouchAttackRules.RollAtEmptySquare();
            HidingRules.AfterAttack(req.Attacker);
        }
        return Missed(req, aim);
    }

    /// <summary>
    /// What the attacker is told of a maneuver at a square: a failure that laid no hand on anybody reads the same whether somebody
    /// was there (R11). A success, a hit that lost the opposed check, a push withstood and a disarm that was answered are told in full.
    /// </summary>
    internal static SpecialAttackResult AsTold(ManeuverRequest req, AttackAim aim, SpecialAttackResult result)
        => aim == null || result == null || result.Success || result.TouchHit || result.CounterAttempted || req.Type == SpecialAttackType.BullRushAttack
            ? result : Missed(req, aim);

    /// <summary>
    /// Whether the maneuver at a believed square missed as an attack there does (it counts toward giving the foe up): it met nobody, or laid no
    /// hand on whoever is there. A push withstood or a disarm answered met somebody.
    /// </summary>
    internal static bool MissedTheSquare(AttackAim aim, CharacterController struck, SpecialAttackResult result, SpecialAttackResult told)
        => aim?.Meant != null && (struck == null || told != result);

    private static SpecialAttackResult Missed(ManeuverRequest req, AttackAim aim)
        => new SpecialAttackResult
        {
            ManeuverName = req.Type.ToString(),
            Success = false,
            Log = $"{req.Attacker.Stats.CharacterName} tries a {Word(req.Type)} at {aim.Where}: miss."
        };

    private static string Word(SpecialAttackType type) => type == SpecialAttackType.BullRushAttack ? "bull rush" : type.ToString().ToLowerInvariant();
}
