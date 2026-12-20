// ============================================================================
// ShootingIntoMeleeRules.cs — the -4 for shooting or throwing into a melee (PHB p.140)
//
// Combat basics step 10 (docs/designs/combat_basics.md; CMB-237, CMB-269): one predicate in place of the two copies of
// GetShootingIntoMeleePenalty (CharacterController, SpellCaster), read by the weapon attack terms and the touch attack
// rule, PCs and NPCs alike.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shooting or throwing into a melee (PHB p.140, checked 2026-12-19): a ranged attack on a target engaged in melee with a
/// friendly character takes -4, none with Precise Shot (PHB p.98).
/// <list type="bullet">
/// <item><b>Engaged:</b> two creatures are engaged in melee when they are enemies of each other and either threatens the
/// other (ThreatSystem's threat at height, with line of effect). An unconscious or otherwise immobilized creature (helpless:
/// paralyzed, held, asleep, unconscious, bound; or pinned) is not engaged unless it is actually being attacked: its
/// opponent in the pair has made a melee attack roll against it since the start of that opponent's latest turn
/// (GameManager.HasMeleeAttackedSinceTurnStart; delegated RAW reading 2026-12-19, RULES_COVERAGE 4.1).</item>
/// <item><b>Friendly character:</b> any ally of the attacker (TeamUtility.IsAlly), not the attacker, not dead.</item>
/// <item><b>Distance:</b> no penalty when the target, or for a big target some square of it the shooter may aim at
/// (PHB p.140), is at least 10 ft from the nearest friendly character (the creature distance with DR10's vertical term,
/// diagonals 5-10-5; 2 squares or more).</item>
/// </list>
/// Pure: no dice, no state but the GameManager's melee attack record.
/// </summary>
public static class ShootingIntoMeleeRules
{
    /// <summary>The penalty (PHB p.140).</summary>
    public const int Penalty = -4;

    /// <summary>
    /// The modifier on <paramref name="attacker"/>'s ranged attack (<paramref name="isRanged"/>) at <paramref name="target"/>:
    /// -4 when the target is engaged in melee with a friend of the attacker near it, 0 otherwise, and 0 with Precise Shot
    /// (<paramref name="preciseShotNegated"/> true when the feat cancelled it). <paramref name="combatants"/>: the creatures
    /// to read (null: GameManager's active combatants).
    /// </summary>
    public static int Modifier(CharacterController attacker, CharacterController target, bool isRanged, out bool preciseShotNegated,
        IList<CharacterController> combatants = null)
    {
        preciseShotNegated = false;
        if (!isRanged || !IsShootingIntoMelee(attacker, target, combatants))
            return 0;
        if (attacker.Stats != null && attacker.Stats.HasFeat("Precise Shot"))
        {
            preciseShotNegated = true;
            return 0;
        }
        return Penalty;
    }

    /// <summary>
    /// Whether a ranged attack by <paramref name="attacker"/> at <paramref name="target"/> is shot into a melee (PHB p.140):
    /// some friend of the attacker is engaged in melee with the target (<see cref="AreEngagedInMelee"/>), and no square of
    /// the target the shooter may aim at is 10 ft or more from every friend.
    /// </summary>
    public static bool IsShootingIntoMelee(CharacterController attacker, CharacterController target, IList<CharacterController> combatants = null)
    {
        if (attacker == null || target == null || attacker == target || attacker.Stats == null || target.Stats == null)
            return false;
        combatants = combatants ?? AllCombatants();
        if (combatants == null || combatants.Count == 0)
            return false;
        if (!AnyFriendEngaged(attacker, target, combatants))
            return false;

        return !SomeSquareClearOfFriends(attacker, target, combatants);
    }

    /// <summary>
    /// The squares of a big <paramref name="target"/> that <paramref name="attacker"/>'s ranged attack aims at to avoid the
    /// -4 (PHB p.140: "the part of your target you're aiming at"), for the cover of the same aimed square
    /// (CoverRules.AttackArmorClassBonus; delegated RAW reading R10 (3), 2026-12-19: cover and the shooting-into-melee term
    /// come from one aimed square). Filled only when the target takes more than one square, some friend of the attacker is
    /// engaged in melee with it, the attacker lacks Precise Shot, and some but not all of its squares are 10 ft or more
    /// from every friend; else <paramref name="into"/> is left empty (no restriction: every square may be aimed at, the
    /// penalty and the cover being the same from each, or the penalty applying anyway). Aiming at those squares is never
    /// worse for the shooter: cover there costs at most +4 AC, the other squares cost the -4.
    /// </summary>
    public static void AimSquaresClearOfFriends(CharacterController attacker, CharacterController target, bool isRanged,
        List<Vector2Int> into, IList<CharacterController> combatants = null)
    {
        if (into == null)
            return;
        into.Clear();
        if (!isRanged || attacker == null || target == null || attacker == target || attacker.Stats == null || target.Stats == null)
            return;
        if (CreatureLineOfEffect.Space.Of(target).Size <= 1 || attacker.Stats.HasFeat("Precise Shot"))
            return;
        combatants = combatants ?? AllCombatants();
        if (combatants == null || combatants.Count == 0 || !AnyFriendEngaged(attacker, target, combatants))
            return;
        List<Vector2Int> squares = target.GetOccupiedSquares();
        if (squares == null || squares.Count <= 1)
            return;
        for (int s = 0; s < squares.Count; s++)
            if (IsSquareClearOfFriends(attacker, target, squares[s], combatants))
                into.Add(squares[s]);
        if (into.Count == squares.Count)
            into.Clear(); // every square clear: no restriction
    }

    private static bool AnyFriendEngaged(CharacterController attacker, CharacterController target, IList<CharacterController> combatants)
    {
        for (int i = 0; i < combatants.Count; i++)
        {
            CharacterController friend = combatants[i];
            if (IsFriend(attacker, friend) && friend != target && AreEngagedInMelee(friend, target))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Whether <paramref name="a"/> and <paramref name="b"/> are engaged in melee (PHB p.140): enemies of each other, either
    /// threatens the other, and neither is an unconscious or immobilized creature that is not actually being attacked by
    /// the other.
    /// </summary>
    public static bool AreEngagedInMelee(CharacterController a, CharacterController b)
    {
        if (a == null || b == null || a == b || a.Stats == null || b.Stats == null || a.Stats.IsDead || b.Stats.IsDead
            || a.IsDead || b.IsDead || a.IsRemovedFromPlay || b.IsRemovedFromPlay)
            return false;
        if (!TeamUtility.IsEnemy(a, b))
            return false;
        if (!ThreatSystem.ThreatensFootprint(a, b) && !ThreatSystem.ThreatensFootprint(b, a))
            return false;
        if (IsImmobilized(a) && !IsBeingAttacked(a, b))
            return false;
        if (IsImmobilized(b) && !IsBeingAttacked(b, a))
            return false;
        return true;
    }

    /// <summary>An unconscious or otherwise immobilized creature (PHB p.140): helpless (CharacterController.IsHelplessForCoupDeGrace) or pinned.</summary>
    public static bool IsImmobilized(CharacterController c)
        => c != null && (c.IsHelplessForCoupDeGrace() || c.HasCondition(CombatConditionType.Pinned));

    /// <summary>Whether <paramref name="attacker"/> has made a melee attack roll against <paramref name="c"/> since the start of its latest turn.</summary>
    private static bool IsBeingAttacked(CharacterController c, CharacterController attacker)
    {
        GameManager gm = GameManager.Instance;
        return gm != null && gm.HasMeleeAttackedSinceTurnStart(attacker, c);
    }

    private static bool IsFriend(CharacterController attacker, CharacterController c)
        => c != null && c != attacker && c.Stats != null && !c.Stats.IsDead && !c.IsDead && !c.IsRemovedFromPlay && TeamUtility.IsAlly(attacker, c);

    /// <summary>
    /// Whether some square of <paramref name="target"/>'s space is at least 10 ft (2 squares, diagonals 5-10-5, with DR10's
    /// vertical term) from every friend of <paramref name="attacker"/>: the penalty does not apply when the target, or the
    /// part of a big target aimed at, is that far from the nearest friendly character (PHB p.140).
    /// </summary>
    private static bool SomeSquareClearOfFriends(CharacterController attacker, CharacterController target, IList<CharacterController> combatants)
    {
        List<Vector2Int> squares = target.GetOccupiedSquares();
        if (squares == null || squares.Count == 0)
            return IsSquareClearOfFriends(attacker, target, target.GridPosition, combatants);
        for (int s = 0; s < squares.Count; s++)
            if (IsSquareClearOfFriends(attacker, target, squares[s], combatants))
                return true;
        return false;
    }

    private static readonly Vector2Int[] _oneSquare = new Vector2Int[1];

    /// <summary>Whether <paramref name="square"/> of <paramref name="target"/> (at its height) is 2 squares or more from every friend of <paramref name="attacker"/>.</summary>
    private static bool IsSquareClearOfFriends(CharacterController attacker, CharacterController target, Vector2Int square,
        IList<CharacterController> combatants)
    {
        float targetHeight = VerticalGeometry.HeightFeet(target);
        _oneSquare[0] = square;
        for (int i = 0; i < combatants.Count; i++)
        {
            CharacterController friend = combatants[i];
            if (!IsFriend(attacker, friend) || friend == target)
                continue;
            int d = VerticalGeometry.SpaceDistanceSquares(_oneSquare, target.ElevationFeet, targetHeight,
                friend.GetOccupiedSquares(), friend.ElevationFeet, VerticalGeometry.HeightFeet(friend), chebyshev: false);
            if (d < 2)
                return false;
        }
        return true;
    }

    private static readonly List<CharacterController> _combatantScratch = new List<CharacterController>();

    /// <summary>GameManager's active combatants in a reused list (no allocation per attack; read within one call only).</summary>
    private static IList<CharacterController> AllCombatants()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
            return null;
        gm.FillActiveCombatants(_combatantScratch);
        return _combatantScratch;
    }
}
