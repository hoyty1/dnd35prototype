// ============================================================================
// GropeRules.cs: feeling about for a foe one cannot see (batch 17 step 9; CMB-303).
//
// DMG p.295 (invisible foes) and p.302-303 (the blinded): as a standard action a creature makes a touch attack, with its hands or a
// weapon, into each of two adjacent 5-ft. squares. One that finds an unseen creature (with the 50% miss chance) does no damage and
// tells its square, which holds until the creature moves. One rule for PCs and NPCs (the grope entry of the catalog,
// GropeActionExecutor); the player picks the two squares (GameManager.GropeAndLook.cs), the AI takes AimFor's.
// Delegated RAW readings, RULES_COVERAGE 4.1.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;

/// <summary>The two squares a creature gropes in (ActionContext.CoreRequest of the grope entry); without a height, at its own.</summary>
internal sealed class GropeRequest
{
    public readonly AttackSquare First, Second;

    public GropeRequest(AttackSquare first, AttackSquare second)
    {
        First = first;
        Second = second;
    }
}

internal static class GropeRules
{
    /// <summary>The d20 context of the touch attacks (a scenario can force it).</summary>
    public const string TouchDiceContext = "Grope touch attack";

    /// <summary>The d100 context of the miss chance of a touch that met nobody or missed.</summary>
    private const string MissDiceContext = "Concealment miss chance";

    /// <summary>Why <paramref name="actor"/> cannot grope now, or null: a standard action, no grapple (PHB p.156). It never tells whether there is a foe to find.</summary>
    internal static string StartRefusal(CharacterController actor)
    {
        if (actor == null || actor.Stats == null || actor.Actions == null)
            return "no actor";
        if (!actor.Actions.HasStandardAction)
            return "no standard action left";
        if (actor.Stats.IsSwarm)
            return "a swarm makes no attack rolls (MM p.316)";
        return GameManager.GetSupportActionGrappleRefusal(actor);
    }

    /// <summary>
    /// Whether <paramref name="actor"/> may grope in the two squares of <paramref name="request"/>: next to each other, both in reach of its
    /// hands or both of its melee weapon, in line of effect, and neither one where it sees a creature or its own.
    /// </summary>
    internal static Legality Check(CharacterController actor, GropeRequest request)
    {
        if (actor == null || actor.Stats == null || request == null)
            return Legality.Refused(LegalityBar.Target, "no squares to grope in");
        int feetA = FeetOf(actor, request.First), feetB = FeetOf(actor, request.Second);
        if (!AreAdjacent(request.First.Coords, feetA, request.Second.Coords, feetB))
            return Legality.Refused(LegalityBar.Target, "the two squares are not adjacent (DMG p.295)");
        Legality one = MayFeelIn(actor, request.First), other = MayFeelIn(actor, request.Second);
        if (!one.Ok)
            return one;
        if (!other.Ok)
            return other;
        foreach (DirectAttackKind kind in Means)
            if (AttackLegality.CheckSquare(actor, request.First.Coords, feetA, kind, null).Ok && AttackLegality.CheckSquare(actor, request.Second.Coords, feetB, kind, null).Ok)
                return Legality.Allowed();
        return Legality.Refused(LegalityBar.Reach, "neither hands nor weapon reach both squares");
    }

    /// <summary>With the hands (natural reach), or with the melee weapon in hand.</summary>
    private static readonly DirectAttackKind[] Means = { DirectAttackKind.Touch, DirectAttackKind.AoO };

    /// <summary>Whether one <paramref name="square"/> alone can be groped in: in reach, in line of effect, with nobody in sight there. What the actor knows.</summary>
    internal static Legality MayFeelIn(CharacterController actor, AttackSquare square)
    {
        int feet = FeetOf(actor, square);
        CreatureLineOfEffect.Space self = CreatureLineOfEffect.Space.Of(actor);
        if (self.Contains(square.Coords) && feet >= self.BottomFeet && feet < self.BottomFeet + Mathf.Max(VerticalGeometry.FeetPerSquare, self.HeightFeet))
            return Legality.Refused(LegalityBar.Target, "its own space");
        CharacterController there = SquareAttackRules.OccupantOf(square.Coords, feet, actor, null);
        if (there != null && SightRules.Sees(actor, there))
            return Legality.Refused(LegalityBar.Target, $"{actor.Stats.CharacterName} sees {there.Stats.CharacterName} there");
        Legality byHand = AttackLegality.CheckSquare(actor, square.Coords, feet, DirectAttackKind.Touch, null);
        return byHand.Ok ? byHand : AttackLegality.CheckSquare(actor, square.Coords, feet, DirectAttackKind.AoO, null);
    }

    internal static bool AreAdjacent(Vector2Int a, int feetA, Vector2Int b, int feetB)
        => VerticalGeometry.Combine(SquareGridUtils.GetChebyshevDistance(a, b), Mathf.Abs(feetA - feetB) / VerticalGeometry.FeetPerSquare, chebyshev: true) == 1;

    private static int FeetOf(CharacterController actor, AttackSquare square) => square.Feet ?? CreatureLineOfEffect.Space.Of(actor).BottomFeet;

    /// <summary>
    /// The two touches, once the action is paid: each rolls both its dice whether or not somebody is there (R11), so the log says only what
    /// was found. A foe that is found is pinpointed; a friend is "something" too. A touch attack is an attack: it ends the groper's own
    /// invisibility and wards and is heard as one, a ward on the creature there can stop it (PHB p.241, p.274), and one with bare hands
    /// provokes from an armed foe there, before the touch (PHB p.139). Returns whether anything was found.
    /// </summary>
    internal static bool Resolve(CharacterController actor, GropeRequest request, GameManager gm)
    {
        var found = new List<string>();
        LastKnownPositionTracker tracker = LastKnownPositionTracker.Ensure(actor);
        ItemData weapon = WeaponFor(actor, request);
        bool stopped = false;
        CombatFlowService.BreakProtectiveWardsOnAttack(actor);
        NoticeRules.FoughtOrSpoke(actor);
        foreach (AttackSquare square in new[] { request.First, request.Second })
        {
            int feet = FeetOf(actor, square);
            CharacterController there = SquareAttackRules.OccupantOf(square.Coords, feet, actor, null);
            if (there != null && !CanFeel(actor, there, weapon))
                there = null;
            // The ward, then the provoked attack of opportunity, then the touch: the order of every attack (GameManager.ResolveUnarmedAttackAoO).
            if (there != null && weapon == null && gm != null && !actor.HeldChargeArms(there) && !gm.ResolveUnarmedAttackAoO(actor, there, out _))
            {
                if (gm.CurrentPhase == GameManager.TurnPhase.CombatOver || CombatEndRules.IsOutOfFight(actor) || actor.IsGrappling() || !actor.CanAttackWithWeapon(null, out string _))
                {
                    stopped = true;
                    break;
                }
                there = null;
            }
            bool touches = Touches(actor, there, gm);
            if (!touches)
                continue;
            string where = NoticeRules.PlaceText(square.Coords, feet);
            if (TeamUtility.IsEnemy(actor, there) && !SightRules.Sees(actor, there))
            {
                tracker?.Pinpoint(there);
                HidingRules.Touched(actor, there);
            }
            NoticeRules.OnStruck(there, actor, ranged: false, gm);
            gm?.NotifyAttackedOrDisturbed(there, actor);
            found.Add(where);
        }
        HidingRules.AfterAttack(actor);
        string name = PartyLog.Who(actor);
        string squares = NoticeRules.PlaceText(request.First.Coords, FeetOf(actor, request.First)) + " and " + NoticeRules.PlaceText(request.Second.Coords, FeetOf(actor, request.Second));
        NoticeRules.Show(gm, "✋", $"{name} gropes{PartyLog.Place(actor, $" in the squares {squares}")}: " + (found.Count > 0 ? "something unseen" + PartyLog.Place(actor, " is at " + string.Join(" and at ", found)) + "."
            : stopped ? "it gets no further." : "nothing found."));
        return found.Count > 0;
    }

    /// <summary>The melee weapon in hand when it reaches both squares, else null: the groper uses its hands (PHB p.139: those can provoke).</summary>
    private static ItemData WeaponFor(CharacterController actor, GropeRequest request)
    {
        ItemData weapon = actor.GetHeldMeleeWeapon();
        bool reaches(AttackSquare s) => actor.CanMeleeAttackDistance(actor.GetMinimumDistanceToCell(s.Coords, FeetOf(actor, s), chebyshev: true), weapon);
        return weapon != null && reaches(request.First) && reaches(request.Second) ? weapon : null;
    }

    /// <summary>
    /// Whether a touch can meet <paramref name="there"/> at all: hands and mundane weapons pass through the incorporeal, a magic weapon does not
    /// (MM p.310-311); a summoned creature cannot touch one behind a protection barrier (PHB p.266); and a ward the groper fails to overcome
    /// keeps it off (PHB p.241, p.274).
    /// </summary>
    private static bool CanFeel(CharacterController actor, CharacterController there, ItemData weapon)
    {
        if (there.IsIncorporeal && !actor.IsIncorporeal && (weapon == null || (weapon.GetBypassTags() & DamageBypassTag.Magic) == 0))
            return false;
        return !AttackLegality.IsSummonBarredAttempt(actor, there, DirectAttackKind.Touch, null)
            && AttackLegality.CommitWard(actor, there, DirectAttackKind.Touch) != WardVerdict.Failed;
    }

    private static bool Touches(CharacterController actor, CharacterController there, GameManager gm)
    {
        UnseenAttacker unseen = there != null ? UnseenAttacker.Capture(actor, there) : default;
        actor.BreakInvisibility("attack action");
        int roll = DiceService.D20(TouchDiceContext);
        if (there == null)
        {
            DiceService.Percentile(MissDiceContext);
            return false;
        }
        gm?.RecordMeleeAttackRoll(actor, there);
        int total = roll + TouchAttackRules.Attack(actor, actor.Stats, there, there.Stats, isRanged: false, unseen: unseen).Total;
        bool hit = CharacterController.IsManeuverTouchAttackHit(roll, total, TouchAttackRules.ArmorClass(there, there.Stats, actor, actor.Stats, isRanged: false, unseen).Total);
        if (!hit)
        {
            DiceService.Percentile(MissDiceContext);
            return false;
        }
        return !TouchAttackRules.NonspellTouchMissesAfterHit(actor, there, false, out _);
    }

    /// <summary>
    /// The two squares the AI gropes in for a foe it noticed since its last turn without learning its square (AI tuning; what a
    /// player would know, DR11): those in reach that lie most nearly in the direction it noticed, or any two when it has none. A foe
    /// straight above or below is felt for there. Null when it noticed nothing, or no such squares are in reach.
    /// </summary>
    internal static GropeRequest AimFor(CharacterController actor, IList<CharacterController> all)
    {
        LastKnownPositionTracker tracker = actor != null ? actor.GetComponent<LastKnownPositionTracker>() : null;
        if (tracker == null || all == null || !TryFindPresence(actor, tracker, all, out Vector2Int? way, out bool below))
            return null;
        CreatureLineOfEffect.Space self = CreatureLineOfEffect.Space.Of(actor);
        if (way == Vector2Int.zero)
        {
            int feet = below ? self.BottomFeet - VerticalGeometry.FeetPerSquare
                : self.BottomFeet + VerticalGeometry.FeetPerSquare * Mathf.Max(1, Mathf.CeilToInt(self.HeightFeet / VerticalGeometry.FeetPerSquare));
            foreach (Vector2Int side in Beside)
            {
                var column = new GropeRequest(AttackSquare.Free(self.Base, feet), AttackSquare.Free(self.Base + side, feet));
                if (feet >= 0 && Check(actor, column).Ok)
                    return column;
            }
            return null;
        }
        List<Vector2Int> squares = SquareAttackRules.SquaresInReach(actor, DirectAttackKind.Touch, null).FindAll(s => MayFeelIn(actor, AttackSquare.Free(s)).Ok);
        if (squares.Count < 2)
            return null;
        Vector2 toward = way ?? Vector2.zero;
        Vector2Int first = way.HasValue ? Best(squares, self, toward, null) ?? squares[0] : squares[Random.Range(0, squares.Count)];
        Vector2Int? second = Best(squares, self, toward, first);
        return second.HasValue ? new GropeRequest(AttackSquare.Free(first), AttackSquare.Free(second.Value)) : null;
    }

    private static readonly Vector2Int[] Beside = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

    private static Vector2Int? Best(List<Vector2Int> squares, CreatureLineOfEffect.Space self, Vector2 toward, Vector2Int? beside)
    {
        Vector2Int? best = null;
        float bestScore = float.NegativeInfinity;
        foreach (Vector2Int s in squares)
        {
            if (beside.HasValue && !AreAdjacent(s, 0, beside.Value, 0))
                continue;
            Vector2 way = new Vector2(s.x + 0.5f, s.y + 0.5f) - self.Middle;
            float score = Vector2.Dot(way.normalized, toward.normalized) - way.magnitude * 0.01f;
            if (score <= bestScore)
                continue;
            best = s;
            bestScore = score;
        }
        return best;
    }

    /// <summary>Whether <paramref name="actor"/> noticed a foe since its last turn whose square it does not know, and which way (null: it cannot tell; zero: straight up, or down when <paramref name="below"/>).</summary>
    internal static bool TryFindPresence(CharacterController actor, LastKnownPositionTracker tracker, IList<CharacterController> all, out Vector2Int? way, out bool below)
    {
        way = null;
        below = false;
        bool any = false;
        foreach (CharacterController foe in all)
        {
            if (foe == null || foe.Stats == null || foe.Stats.IsDead || !TeamUtility.IsEnemy(actor, foe) || SightRules.Sees(actor, foe) || tracker.HasLastKnownPosition(foe)
                || AiTargetFilter.IsFrightenedOf(actor, foe) || !tracker.TryGetPresence(foe, out NoticedPresence presence))
                continue;
            any = true;
            way = presence.Direction;
            below = presence.Below;
            if (way.HasValue)
                return true;
        }
        return any;
    }
}
