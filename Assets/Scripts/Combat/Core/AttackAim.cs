// ============================================================================
// AttackAim.cs: the square an attack goes to when the attacker does not see its foe.
//
// Batch 17 step 8 (docs/designs/fair_sight_batch17.md, readings R4, R11, DR10 and DR11; CMB-365, CMB-376, CMB-429). A creature
// that cannot see its foe attacks a square (PHB p.152), and whoever is there is struck, or nobody (DMG p.295). The attack
// sequence (GameManager.RunAttackSequence), the AI's guard (AiAttackGuard), an NPC's attack (NPCPerformAttack) and a readied
// attack ask SquareAttackRules.Check, so none of them declares an attack that another refuses. The player's click (step 8b) names a
// square: of the space where the character believes a foe to be, or any other (AttackSquare, GameManager.PickAttackAt).
// ============================================================================
using System.Collections.Generic;
using DND35.AI.Valuation;
using UnityEngine;

/// <summary>The square one attack step goes to (null: at a creature the attacker sees). Heights in feet: a square is a 5-ft cube.</summary>
internal sealed class AttackAim
{
    public Vector2Int Square { get; private set; }
    public int Feet { get; private set; }

    /// <summary>Struck at random in the dark (DMG p.302): the square, or for a shot the adjacent square it is loosed towards, is drawn when the step is made.</summary>
    public bool Random { get; private set; }

    /// <summary>A shot at whatever is nearest that way, not at one square (DMG p.302).</summary>
    public bool Direction { get; private set; }

    /// <summary>The foe the attack is meant for; null for a strike at random, which is meant for nobody.</summary>
    public CharacterController Meant { get; internal set; }

    /// <summary>Who is there, friend or foe; null when nobody is (<see cref="SquareAttackRules.FindStruck"/>).</summary>
    public CharacterController Struck { get; private set; }

    /// <summary>The square as the log names it. It never tells whether somebody is there.</summary>
    public string Where => Direction ? $"blindly towards {NoticeRules.PlaceText(Square, Feet)}" : $"the square {NoticeRules.PlaceText(Square, Feet)}";

    internal static AttackAim At(Vector2Int square, int feet) => new AttackAim { Square = square, Feet = feet };
    internal static AttackAim AtRandom() => new AttackAim { Random = true };

    /// <summary>
    /// At the square of the space nearest to <paramref name="attacker"/>, or at the one <paramref name="chosen"/> while the space fills it;
    /// at the height of the space nearest to its own.
    /// </summary>
    internal static AttackAim AtNearest(CharacterController attacker, CreatureLineOfEffect.Space space, Vector2Int? chosen = null)
    {
        CreatureLineOfEffect.Space from = CreatureLineOfEffect.Space.Of(attacker);
        int top = space.BottomFeet + VerticalGeometry.FeetPerSquare * (Mathf.Max(1, Mathf.CeilToInt(space.HeightFeet / VerticalGeometry.FeetPerSquare - 1e-4f)) - 1);
        return At(chosen.HasValue && space.Contains(chosen.Value) ? chosen.Value : new Vector2Int(Mathf.Clamp(from.Base.x, space.Base.x, space.Base.x + space.Size - 1), Mathf.Clamp(from.Base.y, space.Base.y, space.Base.y + space.Size - 1)),
            Mathf.Clamp(from.BottomFeet, space.BottomFeet, top));
    }

    internal void Draw(Vector2Int square, int feet, bool direction)
    {
        Square = square;
        Feet = feet;
        Direction = direction;
    }

    internal void Strike(CharacterController creature) => Struck = creature;
}

/// <summary>
/// Attacks at a square (batch 17 steps 8 and 8b). <see cref="Check"/> and <see cref="CheckSquare"/> are pure; only
/// <see cref="FindStruck"/> rolls, and only for a random strike. None reads IsControllable.
/// </summary>
internal static class SquareAttackRules
{
    /// <summary>
    /// Whether <paramref name="attacker"/> may make this step at <paramref name="target"/>, and at which square
    /// (<paramref name="aim"/>; null when it sees the target, which is then tested as before).
    /// <para>An unseen foe is attacked where the attacker believes it to be, pinpointed or remembered (DR10). With no square in mind
    /// it strikes at random when darkness blinds it (R4), and otherwise does not attack that foe. Whether the foe is really there
    /// plays no part.</para>
    /// <para>The square answers for what lies between (sphere, line of effect, fog) and for reach or range
    /// (<see cref="AttackLegality.CheckSquare"/>); the rest of <paramref name="checks"/> stays with the creature the attacker means.
    /// A random strike keeps the test of the foe's true place: whom the blow meets is a rule, not a choice.</para>
    /// </summary>
    /// <param name="chosen">The square of the believed space that the attacker picked (DMG p.295); without one, the nearest.</param>
    /// <param name="stepRange">Also the reach or range of the step's mode (GameManager.IsTargetInStepRange) for a target it sees.</param>
    internal static Legality Check(CharacterController attacker, CharacterController target, DirectAttackKind kind, AttackIntent intent,
        AttackLegalityChecks checks, bool stepRange, out AttackAim aim, Vector2Int? chosen = null)
    {
        aim = null;
        bool atItsPlace = true;
        if (attacker == null || attacker.Stats == null || target == null || target.Stats == null)
            return Legality.Refused(LegalityBar.Target, "no attacker or no target");

        if (attacker != target && !SightRules.Sees(attacker, target))
        {
            atItsPlace = false;
            aim = Believed(attacker, target, chosen, out string reason);
            if (aim == null)
                return Legality.Refused(LegalityBar.Target, reason);
            aim.Meant = aim.Random ? null : target;
        }

        if (atItsPlace || aim.Random)
        {
            Legality legality = AttackLegality.Check(attacker, target, kind, intent, checks);
            if (legality.Ok && stepRange && !GameManager.IsTargetInStepRange(attacker, target, intent))
                legality = Legality.Refused(LegalityBar.Reach, $"{target.Stats.CharacterName} is out of {attacker.Stats.CharacterName}'s reach or range");
            return legality;
        }

        Legality ofTheFoe = AttackLegality.Check(attacker, target, kind, intent,
            checks & (AttackLegalityChecks.HoldBar | AttackLegalityChecks.Charm | AttackLegalityChecks.Ward));
        if (!ofTheFoe.Ok)
            return ofTheFoe;
        Legality ofTheSquare = AttackLegality.CheckSquare(attacker, aim.Square, aim.Feet, kind, intent);
        // A reach weapon strikes no creature in an adjacent square (PHB p.113), at whichever square of its space the blow is sent.
        if (ofTheSquare.Ok && chosen.HasValue && NearestIsTooNear(attacker, target, kind, intent))
            ofTheSquare = Legality.Refused(LegalityBar.Reach, $"the space around {NoticeRules.PlaceText(aim.Square, aim.Feet)} begins too near for {attacker.Stats.CharacterName}'s reach weapon (PHB p.113)");
        return ofTheSquare.Ok ? ofTheFoe : ofTheSquare;
    }

    /// <summary>Whether the nearest square of the space where <paramref name="target"/> is believed to be lies out of reach though a farther one was in it: a reach weapon's dead zone.</summary>
    private static bool NearestIsTooNear(CharacterController attacker, CharacterController target, DirectAttackKind kind, AttackIntent intent)
    {
        if (!(NoticedSpaceOf(attacker, target) is CreatureLineOfEffect.Space there) || there.Size < 2)
            return false;
        AttackAim nearest = AttackAim.AtNearest(attacker, there);
        return !AttackLegality.IsSquareInReachOrRange(attacker, nearest.Square, nearest.Feet, kind, intent);
    }

    /// <summary>
    /// The same for a step at a <paramref name="square"/> the attacker chose with no foe of its own in mind there (batch 17 step 8b;
    /// DMG p.295, PHB p.152): at the height <paramref name="atFeet"/>, else at its own, whoever is there. One that darkness blinds strikes at
    /// random instead (DMG p.302).
    /// </summary>
    internal static Legality CheckSquare(CharacterController attacker, Vector2Int square, int? atFeet, DirectAttackKind kind, AttackIntent intent, out AttackAim aim)
    {
        aim = null;
        if (attacker == null || attacker.Stats == null)
            return Legality.Refused(LegalityBar.Target, "no attacker");
        int feet = atFeet ?? CreatureLineOfEffect.Space.Of(attacker).BottomFeet;
        Legality legality = AttackLegality.CheckSquare(attacker, square, feet, kind, intent);
        if (legality.Ok)
            aim = StrikesAtRandom(attacker, square, feet) ? AttackAim.AtRandom() : AttackAim.At(square, feet);
        return legality;
    }

    /// <summary><see cref="CheckSquare"/> for a step at a free <paramref name="square"/>, else <see cref="Check"/> for its target, at the square picked of its believed space.</summary>
    internal static Legality Check(CharacterController attacker, CharacterController target, AttackSquare? square, DirectAttackKind kind, AttackIntent intent,
        AttackLegalityChecks checks, bool stepRange, out AttackAim aim)
        => AttackSquare.IsFree(square) ? CheckSquare(attacker, square.Value.Coords, square.Value.Feet, kind, intent, out aim)
            : Check(attacker, target, kind, intent, checks, stepRange, out aim, square?.Coords);

    /// <summary>
    /// The foe <paramref name="attacker"/> does not see and believes to be in <paramref name="square"/>, one it has pinpointed first;
    /// null when it has none in mind there.
    /// </summary>
    internal static CharacterController BelievedIn(CharacterController attacker, Vector2Int square)
    {
        CharacterController remembered = null;
        foreach (CharacterController c in Combatants())
        {
            if (!IsUnseenFoe(attacker, c) || !(NoticedSpaceOf(attacker, c) is CreatureLineOfEffect.Space there) || !there.Contains(square))
                continue;
            if (attacker.HasPinpointed(c))
                return c;
            remembered = remembered ?? c;
        }
        return remembered;
    }

    /// <summary>
    /// Whether <paramref name="attacker"/> has cause to strike where it sees nobody: it cannot use its eyes, or it has noticed a foe
    /// that it does not see. What it knows, never the truth.
    /// </summary>
    internal static bool SuspectsAnUnseenFoe(CharacterController attacker)
    {
        if (attacker == null)
            return false;
        if (SightRules.IsBlindOrInTheDark(attacker))
            return true;
        LastKnownPositionTracker knows = attacker.GetComponent<LastKnownPositionTracker>();
        if (knows == null)
            return false;
        foreach (CharacterController c in Combatants())
            if (IsUnseenFoe(attacker, c) && (knows.HasLastKnownPosition(c) || knows.TryGetPresence(c, out _)))
                return true;
        return false;
    }

    private static bool IsUnseenFoe(CharacterController attacker, CharacterController c)
        => attacker != null && c != null && c != attacker && c.Stats != null && !c.Stats.IsDead && !c.IsRemovedFromPlay
           && TeamUtility.IsEnemy(attacker, c) && !SightRules.Sees(attacker, c);

    /// <summary>
    /// The creature a step at a square is rolled against when nobody is there, so that the dice fall as they always do (DMG p.295):
    /// the nearest living foe, else anybody. Nothing happens to it and nothing names it; null when nobody else is left.
    /// </summary>
    internal static CharacterController StandIn(CharacterController attacker)
    {
        CharacterController best = null;
        int bestDistance = int.MaxValue;
        foreach (CharacterController c in Combatants())
        {
            if (c == null || c == attacker || c.Stats == null || c.Stats.IsDead || c.IsRemovedFromPlay)
                continue;
            int distance = attacker.GetMinimumDistanceToTarget(c, chebyshev: false) + (TeamUtility.IsEnemy(attacker, c) ? 0 : 100000);
            if (distance < bestDistance)
            {
                best = c;
                bestDistance = distance;
            }
        }
        return best;
    }

    /// <summary>
    /// The space <paramref name="target"/> fills as far as <paramref name="attacker"/> knows: where it stands when seen, else where it
    /// is believed to be; null when the attacker has no idea.
    /// </summary>
    internal static CreatureLineOfEffect.Space? KnownSpaceOf(CharacterController attacker, CharacterController target, bool? seen = null)
        => seen ?? SightRules.Sees(attacker, target) ? CreatureLineOfEffect.Space.Of(target) : NoticedSpaceOf(attacker, target);

    /// <summary>
    /// The square <paramref name="observer"/> has noticed <paramref name="target"/> in, by the rules and whatever the information setting: its
    /// true square when it sees it or is on its side (TargetNumbers.LocatesTruly), else the one where it last saw or pinpointed it
    /// (LastKnownPositionTracker); null without one. A choice asks TargetNumbers.BelievedSquareOf.
    /// </summary>
    internal static Vector2Int? NoticedSquareOf(CharacterController observer, CharacterController target)
    {
        if (target == null || target.Stats == null)
            return null;
        if (TargetNumbers.LocatesTruly(observer, target))
            return target.GridPosition;
        LastKnownPositionTracker tracker = observer.GetComponent<LastKnownPositionTracker>();
        return tracker != null ? tracker.GetLastKnownPosition(target) : null;
    }

    /// <summary>The elevation in feet that goes with <see cref="NoticedSquareOf"/>.</summary>
    internal static int? NoticedElevationOf(CharacterController observer, CharacterController target)
    {
        if (target == null || target.Stats == null)
            return null;
        if (TargetNumbers.LocatesTruly(observer, target))
            return target.ElevationFeet;
        LastKnownPositionTracker tracker = observer.GetComponent<LastKnownPositionTracker>();
        return tracker != null ? tracker.GetLastKnownElevation(target) : null;
    }

    /// <summary>The space <paramref name="target"/> fills there: its size at <see cref="NoticedSquareOf"/>.</summary>
    internal static CreatureLineOfEffect.Space? NoticedSpaceOf(CharacterController observer, CharacterController target)
        => NoticedSquareOf(observer, target) is Vector2Int square
            ? CreatureLineOfEffect.Space.At(target, square, NoticedElevationOf(observer, target) ?? 0) : (CreatureLineOfEffect.Space?)null;

    /// <summary>
    /// Whether an attack by <paramref name="attacker"/> at a <paramref name="square"/> where it has no foe in mind goes astray in the dark
    /// (DMG p.302): darkness blinds it and hides that square too. One it can see into is struck as chosen.
    /// </summary>
    internal static bool StrikesAtRandom(CharacterController attacker, Vector2Int square, int feet)
        => attacker != null && !SightRules.HasNoEyes(attacker) && SightRules.IsBlindedByDarkness(attacker)
           && LightField.IsDarkFor(attacker, square, feet, VerticalGeometry.FeetPerSquare);

    /// <summary>
    /// Whether <paramref name="attacker"/> would strike at <paramref name="target"/> at random (DMG p.302): darkness blinds it, the foe
    /// is in the dark too, and it has no idea of the foe's square.
    /// </summary>
    internal static bool StrikesAtRandom(CharacterController attacker, CharacterController target)
        => attacker != null && target != null && target.Stats != null && !target.Stats.IsDead && !SightRules.HasNoEyes(attacker)
           && SightRules.IsBlindedByDarkness(attacker) && SightRules.IsHiddenByDarkness(attacker, target)
           && !WardSaveLedger.IsHiddenFromUndead(attacker, target) && !KnowsAPlaceOf(attacker, target);

    internal static bool KnowsAPlaceOf(CharacterController attacker, CharacterController target)
    {
        LastKnownPositionTracker tracker = attacker.GetComponent<LastKnownPositionTracker>();
        return tracker != null && tracker.HasLastKnownPosition(target);
    }

    /// <summary>
    /// Whether <paramref name="target"/> is in reach or range of the weapon in hand (CharacterController.IsTargetInCurrentWeaponRange) as
    /// far as <paramref name="attacker"/> knows: an unseen one where it believes it to be, if it has a square in mind.
    /// </summary>
    internal static bool InWeaponRange(CharacterController attacker, CharacterController target)
        => InRange(attacker, target, null) ?? (attacker != null && attacker.IsTargetInCurrentWeaponRange(target));

    /// <summary>The same for a throw of <paramref name="weapon"/> (CharacterController.IsTargetInThrownWeaponRange).</summary>
    internal static bool InThrownRange(CharacterController attacker, CharacterController target, ItemData weapon)
        => InRange(attacker, target, new AttackIntent { Mode = AttackMode.Thrown, Weapon = weapon }) ?? (attacker != null && attacker.IsTargetInThrownWeaponRange(target, weapon));

    private static bool? InRange(CharacterController attacker, CharacterController target, AttackIntent intent)
    {
        if (attacker == null || attacker.Stats == null || target == null || target.Stats == null || target.Stats.IsDead || SightRules.Sees(attacker, target)
            || !(NoticedSpaceOf(attacker, target) is CreatureLineOfEffect.Space there))
            return null;
        AttackAim aim = AttackAim.AtNearest(attacker, there);
        return AttackLegality.IsSquareInReachOrRange(attacker, aim.Square, aim.Feet, DirectAttackKind.Weapon, intent);
    }

    private static AttackAim Believed(CharacterController attacker, CharacterController target, Vector2Int? chosen, out string reason)
    {
        reason = null;
        CreatureLineOfEffect.Space? there = NoticedSpaceOf(attacker, target);
        if (!there.HasValue)
        {
            if (StrikesAtRandom(attacker, target))
                return AttackAim.AtRandom();
            reason = $"{attacker.Stats.CharacterName} does not know where {target.Stats.CharacterName} is";
            return null;
        }
        AttackAim aim = AttackAim.AtNearest(attacker, there.Value, chosen);
        // It sees that somebody else stands there, and has no quarrel with that one.
        CharacterController other = OccupantOf(aim.Square, aim.Feet, attacker, target);
        if (other != null && other != target && !TeamUtility.IsEnemy(attacker, other) && SightRules.Sees(attacker, other))
        {
            reason = $"{attacker.Stats.CharacterName} sees {other.Stats.CharacterName} where it believed {target.Stats.CharacterName} to be";
            return null;
        }
        return aim;
    }

    /// <summary>
    /// Finds who is struck, just before the attack is paid for: a random strike first draws its square (DMG p.302). In melee, one of
    /// the squares in reach at the attacker's own height that the attack can go into, whoever is or is not there; a shot goes in one of
    /// the eight directions at the nearest creature that way in range.
    /// </summary>
    internal static void FindStruck(AttackAim aim, CharacterController attacker, CharacterController target, DirectAttackKind kind, AttackIntent intent, bool ranged)
    {
        if (!aim.Random)
        {
            aim.Strike(StruckIn(aim, attacker, target, kind, intent, ranged));
            return;
        }
        CreatureLineOfEffect.Space self = CreatureLineOfEffect.Space.Of(attacker);
        if (ranged)
        {
            Vector2Int way = Directions[DiceService.Roll(1, Directions.Length, "Random direction in the dark") - 1];
            aim.Draw(new Vector2Int(way.x > 0 ? self.Base.x + self.Size : self.Base.x + way.x, way.y > 0 ? self.Base.y + self.Size : self.Base.y + way.y),
                self.BottomFeet, direction: true);
            aim.Strike(NearestThatWay(attacker, way, kind, intent));
            return;
        }
        List<Vector2Int> squares = SquaresInReach(attacker, kind, intent);
        // The foe is in reach, so there is a square; if every one is barred, the blow goes nowhere.
        aim.Draw(squares.Count > 0 ? squares[DiceService.Roll(1, squares.Count, "Random square in the dark") - 1] : self.Base, self.BottomFeet, direction: false);
        if (squares.Count > 0)
            aim.Strike(StruckIn(aim, attacker, target, kind, intent, ranged));
    }

    /// <summary>
    /// Who is in the square aimed at and can be struck there: a big creature that also fills an adjacent square is too near for a reach
    /// weapon (PHB p.113), so the blow finds nobody.
    /// </summary>
    private static CharacterController StruckIn(AttackAim aim, CharacterController attacker, CharacterController meant, DirectAttackKind kind, AttackIntent intent, bool ranged)
    {
        CharacterController there = OccupantOf(aim.Square, aim.Feet, attacker, meant);
        return there == null || ranged || AttackLegality.IsInReachOrRange(attacker, there, kind, intent, out _) ? there : null;
    }

    private static readonly Vector2Int[] Directions =
    {
        new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(1, 0), new Vector2Int(1, -1),
        new Vector2Int(0, -1), new Vector2Int(-1, -1), new Vector2Int(-1, 0), new Vector2Int(-1, 1)
    };

    /// <summary>The squares on the grid, at the attacker's height, that a melee attack of this step can go into; its own space is left out.</summary>
    internal static List<Vector2Int> SquaresInReach(CharacterController attacker, DirectAttackKind kind, AttackIntent intent)
    {
        var squares = new List<Vector2Int>();
        SquareGrid grid = GameManager.Instance != null ? GameManager.Instance.Grid : SquareGrid.Instance;
        CreatureLineOfEffect.Space self = CreatureLineOfEffect.Space.Of(attacker);
        int reach = Mathf.Max(AttackLegality.UnarmedReachSquares(attacker), attacker.GetMeleeMaxAttackDistance(intent != null ? intent.Weapon : null));
        for (int y = self.Base.y - reach; y < self.Base.y + self.Size + reach; y++)
            for (int x = self.Base.x - reach; x < self.Base.x + self.Size + reach; x++)
            {
                var square = new Vector2Int(x, y);
                if (!self.Contains(square) && (grid == null || grid.GetCell(square) != null)
                    && AttackLegality.CheckSquare(attacker, square, self.BottomFeet, kind, intent).Ok)
                    squares.Add(square);
            }
        return squares;
    }

    private static CharacterController NearestThatWay(CharacterController attacker, Vector2Int way, DirectAttackKind kind, AttackIntent intent)
    {
        CharacterController nearest = null;
        int best = int.MaxValue;
        foreach (CharacterController c in Combatants())
        {
            if (c == null || c == attacker || c.Stats == null || c.Stats.IsDead || NoticeRules.DirectionTo(attacker, c) != way)
                continue;
            int distance = attacker.GetMinimumDistanceToTarget(c, chebyshev: false);
            if (kind == DirectAttackKind.Spell && distance > intent.SpellRangeSquares)
                continue;
            if (distance < best && AttackLegality.Check(attacker, c, kind == DirectAttackKind.Spell ? kind : DirectAttackKind.Weapon, intent,
                    AttackLegalityChecks.Sphere | AttackLegalityChecks.LineOfEffect | AttackLegalityChecks.Reach).Ok)
            {
                nearest = c;
                best = distance;
            }
        }
        return nearest;
    }

    /// <summary>
    /// Who fills that 5-ft cube: <paramref name="meant"/> when it does, else the first other living creature that does; null when nobody
    /// does. A foe that has climbed or dived out of it is not there (DMG p.295). The truth, never told to the attacker.
    /// </summary>
    internal static CharacterController OccupantOf(Vector2Int square, int feet, CharacterController attacker, CharacterController meant)
    {
        if (Fills(meant, square, feet))
            return meant;
        foreach (CharacterController c in Combatants())
            if (c != attacker && c != meant && Fills(c, square, feet))
                return c;
        return null;
    }

    private static bool Fills(CharacterController c, Vector2Int square, int feet)
    {
        if (c == null || c.Stats == null || c.Stats.IsDead || c.IsRemovedFromPlay)
            return false;
        CreatureLineOfEffect.Space space = CreatureLineOfEffect.Space.Of(c);
        return space.Contains(square) && feet >= space.BottomFeet && feet < space.BottomFeet + Mathf.Max(VerticalGeometry.FeetPerSquare, space.HeightFeet);
    }

    private static IList<CharacterController> Combatants()
        => GameManager.Instance != null ? GameManager.Instance.GetCombatantsForRules() : (IList<CharacterController>)System.Array.Empty<CharacterController>();
}
