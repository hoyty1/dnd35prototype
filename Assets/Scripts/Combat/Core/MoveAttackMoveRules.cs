using System.Collections.Generic;
using UnityEngine;

/// <summary>The two feats that split a move around the attack action (PHB p.100; combat basics step 18, CMB-023).</summary>
public enum MoveAttackMoveKind
{
    /// <summary>Spring Attack: a melee attack, at least 5 ft of movement before and after it, no attack of opportunity from
    /// the creature attacked, not in heavy armor.</summary>
    SpringAttack,
    /// <summary>Shot on the Run: a ranged attack, movement before and after it (no minimum, no attack-of-opportunity clause).</summary>
    ShotOnTheRun
}

/// <summary>
/// One split move (combat basics step 18, CMB-023; PHB p.100): the mover walks to <see cref="AttackSquare"/>, makes the
/// attack action's one attack on <see cref="Target"/>, then walks on to <see cref="EndSquare"/>, the whole movement within
/// its speed. The PC's three clicks, the AI's choice (AiMoveAttackMoveChoice) and a scripted step build it; the catalog's
/// spring-attack and shot-on-the-run entries carry it as ActionContext.CoreRequest and GameManager.ActionCore_MoveAttackMove
/// runs it. Each leg may change height (<see cref="AttackElevationFeet"/>, <see cref="EndElevationFeet"/>: the leg is then
/// planned by MovementService.FindFlightPath and priced by AerialMovementRules.PlanFlight), so Flyby Attack (CMB-309) can
/// reuse the request with a standard action in place of the attack. The run's results are written back here.
/// </summary>
public sealed class MoveAttackMoveRequest
{
    public CharacterController Mover;
    public MoveAttackMoveKind Kind;
    public CharacterController Target;
    /// <summary>The square the player picked of the space where the mover believes an unseen target to be (batch 17 step 8b); null: the nearest.</summary>
    public Vector2Int? TargetSquare;
    /// <summary>Where the attack is made from (the mover's own square: no movement before it, Shot on the Run only).</summary>
    public Vector2Int AttackSquare;
    /// <summary>The height in feet of the bottom of the mover's space at <see cref="AttackSquare"/>; null: its current height.</summary>
    public int? AttackElevationFeet;
    /// <summary>Where the movement ends (<see cref="AttackSquare"/>: no movement after it, Shot on the Run only).</summary>
    public Vector2Int EndSquare;
    /// <summary>The height in feet at <see cref="EndSquare"/>; null: the height at the attack square.</summary>
    public int? EndElevationFeet;
    /// <summary>Ui: the per-step walker and the PC's wording; AI: the segment walker (MoveQuirk.AiSegmentLoop).</summary>
    public ActorSource Source = ActorSource.AI;
    public float SecondsPerStep = 0.08f;
    /// <summary>
    /// The creatures whose reach the legs go round: for an AI choice, and the player's under fair information, those the mover sees (batch 17 steps 18 and 22); null: every enemy.
    /// The attacks of opportunity that the legs provoke are everybody's either way.
    /// </summary>
    public List<CharacterController> Attackers;

    // ── Results (written by GameManager.ActionCore_MoveAttackMove) ──
    /// <summary>The run was refused before anything was spent (see <see cref="Refusal"/>).</summary>
    public bool Refused;
    public string Refusal = string.Empty;
    /// <summary>The first leg started (its move action is spent).</summary>
    public bool Started;
    /// <summary>The attack was made (the standard action is spent).</summary>
    public bool Attacked;
    /// <summary>Squares of movement the first and the second leg spent.</summary>
    public int FirstLegSquares;
    public int SecondLegSquares;
    /// <summary>Why the run stopped short (the first leg stopped before 5 ft, the target out of reach, the mover dropped), or empty.</summary>
    public string StopReason = string.Empty;
    /// <summary>The mover was dropped (dead, dying or unconscious) on the way.</summary>
    public bool MoverDown;

    public int AttackFeet => AttackElevationFeet ?? (Mover != null ? Mover.ElevationFeet : 0);
    public int EndFeet => EndElevationFeet ?? AttackFeet;
}

/// <summary>
/// The planned legs of a <see cref="MoveAttackMoveRequest"/> (GameManager.PlanMoveAttackMove): the first leg's route
/// from the mover's square (its attacks of opportunity and, for a height change, its flight plan), the second leg's route
/// from the attack square, and their costs in squares of movement. Pure data; the executor walks the first leg as planned
/// and plans the second again from where the mover stands after the attack.
/// </summary>
public sealed class MoveAttackMovePlan
{
    public List<Vector2Int> FirstLeg = new List<Vector2Int>();
    public List<AoOThreatInfo> FirstLegProvoked;
    public FlightPlan FirstLegFlight;
    public int FirstLegCost;
    public List<Vector2Int> SecondLeg = new List<Vector2Int>();
    public int SecondLegCost;
    public int SpeedSquares;
    public int TotalCost => FirstLegCost + SecondLegCost;

    /// <summary>A copy with the first leg only (its lists shared, never changed), for planning another second leg on it.</summary>
    public MoveAttackMovePlan CopyFirstLeg()
        => new MoveAttackMovePlan
        {
            FirstLeg = FirstLeg, FirstLegProvoked = FirstLegProvoked, FirstLegFlight = FirstLegFlight,
            FirstLegCost = FirstLegCost, SpeedSquares = SpeedSquares,
        };
}

/// <summary>
/// The rules of Spring Attack and Shot on the Run (PHB p.100; combat basics step 18, CMB-023), one rule for PCs and NPCs:
/// <list type="bullet">
/// <item>the feat and its prerequisites (FeatManager.CanUseSpringAttack, CanUseShotOnTheRun: Dexterity 13 as it is now,
/// Dodge, Mobility, base attack bonus +4, and Point Blank Shot for Shot on the Run; a feat whose prerequisite is lost
/// cannot be used, PHB p.87);</item>
/// <item>the attack action with movement before and after it: both the standard and the move action unspent, no single-action
/// limit, no 5-foot step taken, the ordinary movement legality (MovementService.CanStartMovement); the move action is spent
/// when the first leg starts and the standard action at the attack's commit (delegated RAW reading 2026-12-20);</item>
/// <item>the total movement within the creature's speed (one move's budget, GameManager.GetCurrentMoveRangeSquares);</item>
/// <item>Spring Attack: a melee attack (a melee weapon, the unarmed strike or a natural weapon; delegated RAW reading
/// 2026-12-20), at least 5 ft of movement before and after the attack, not in heavy armor (mithral counts one category
/// lighter, DMG p.284), and the creature attacked gets no attack of opportunity from the movement, before or after
/// (<see cref="SuppressesAttackOfOpportunity"/>, read by ThreatSystem.ExecuteAoO and the movement walkers);</item>
/// <item>Shot on the Run: a ranged attack with a weapon of the Ranged category (a bow, a crossbow, a javelin; not a thrown
/// melee weapon, delegated RAW reading 2026-12-20), no minimum movement, no attack-of-opportunity clause.</item>
/// </list>
/// The attack is one attack (no Rapid Shot, two-weapon fighting or off-hand attack); a trip, disarm or sunder in its
/// place is legal by RAW but not built (CMB-323). No dice; no state change.
/// </summary>
public static class MoveAttackMoveRules
{
    public const string SpringAttackFeat = "Spring Attack";
    public const string ShotOnTheRunFeat = "Shot on the Run";

    /// <summary>Spring Attack's least movement on each side of the attack: 5 ft (PHB p.100).</summary>
    public const int SpringAttackMinimumLegSquares = 1;

    /// <summary>The catalog entry of <paramref name="kind"/>.</summary>
    public static string ActionIdOf(MoveAttackMoveKind kind)
        => kind == MoveAttackMoveKind.SpringAttack ? ActionIds.SpringAttack : ActionIds.ShotOnTheRun;

    /// <summary>The feat's name, for the log.</summary>
    public static string NameOf(MoveAttackMoveKind kind)
        => kind == MoveAttackMoveKind.SpringAttack ? SpringAttackFeat : ShotOnTheRunFeat;

    /// <summary>The least movement in squares before and after the attack: 1 for Spring Attack, 0 for Shot on the Run.</summary>
    public static int MinimumLegSquares(MoveAttackMoveKind kind)
        => kind == MoveAttackMoveKind.SpringAttack ? SpringAttackMinimumLegSquares : 0;

    /// <summary>Whether <paramref name="actor"/> has the feat with its prerequisites (FeatManager).</summary>
    public static bool HasFeat(CharacterController actor, MoveAttackMoveKind kind)
    {
        if (actor == null || actor.Stats == null)
            return false;
        return kind == MoveAttackMoveKind.SpringAttack
            ? FeatManager.CanUseSpringAttack(actor.Stats)
            : FeatManager.CanUseShotOnTheRun(actor.Stats);
    }

    /// <summary>
    /// Whether <paramref name="actor"/> wears heavy armor for Spring Attack's bar (PHB p.100): the armor's category after its
    /// material (mithral heavy armor counts as medium, DMG p.284; MaterialProperties.GetEffectiveArmorCategory, the run's
    /// reading too).
    /// </summary>
    public static bool WearsHeavyArmor(CharacterController actor)
    {
        CharacterStats stats = actor != null ? actor.Stats : null;
        if (stats == null || stats.EquippedArmorItem == null || !stats.EquippedArmorItem.IsArmor)
            return false;
        return MaterialProperties.GetEffectiveArmorCategory(stats.EquippedArmorItem) == ArmorCategory.Heavy;
    }

    /// <summary>The weapon the attack is made with: the main weapon in hand (null: the unarmed strike or a natural weapon).</summary>
    public static ItemData AttackWeapon(CharacterController actor)
        => actor != null ? actor.GetEquippedMainWeapon() : null;

    /// <summary>
    /// The refusal of the weapon in hand for <paramref name="kind"/>, or null: Spring Attack is a melee attack (no ranged
    /// weapon in hand; the unarmed strike and natural weapons are melee attacks); Shot on the Run needs a weapon of the
    /// Ranged category that can shoot now (ammunition, a loaded crossbow; GameManager.CanShootWithWeapon).
    /// </summary>
    public static string WeaponRefusal(CharacterController actor, MoveAttackMoveKind kind)
    {
        ItemData weapon = AttackWeapon(actor);
        if (kind == MoveAttackMoveKind.SpringAttack)
            return weapon != null && weapon.WeaponCat == WeaponCategory.Ranged ? "a ranged weapon in hand: Spring Attack is a melee attack" : null;
        if (weapon == null || weapon.WeaponCat != WeaponCategory.Ranged)
            return "no ranged weapon in hand: Shot on the Run is a ranged attack";
        GameManager gm = GameManager.Instance;
        if (gm != null && !gm.CanShootWithWeapon(actor, weapon, out string shootReason))
            return string.IsNullOrEmpty(shootReason) ? "the weapon cannot shoot now" : shootReason;
        return null;
    }

    /// <summary>
    /// The actor-level gate of <paramref name="kind"/> (the catalog executor's CanStart, the PC button, the legal set and the
    /// AI): the feat, heavy armor (Spring Attack), the actions, the movement legality, the weapon and a speed that leaves
    /// room for both legs. Allowed or the first refusal with its bar.
    /// </summary>
    public static Legality StartRefusal(CharacterController actor, MoveAttackMoveKind kind)
    {
        if (actor == null || actor.Stats == null)
            return Legality.Refused(LegalityBar.Target, "no actor");
        if (CombatEndRules.IsOutOfFight(actor))
            return Legality.Refused(LegalityBar.Condition, actor.Stats.CharacterName + " is out of the fight");
        if (!HasFeat(actor, kind))
            return Legality.Refused(LegalityBar.Resource, kind == MoveAttackMoveKind.SpringAttack
                ? "needs Spring Attack (with Dexterity 13, Dodge, Mobility and base attack bonus +4)"
                : "needs Shot on the Run (with Dexterity 13, Dodge, Mobility, Point Blank Shot and base attack bonus +4)");
        if (kind == MoveAttackMoveKind.SpringAttack && WearsHeavyArmor(actor))
            return Legality.Refused(LegalityBar.Equipment, "not in heavy armor (PHB p.100)");
        ActionEconomy actions = actor.Actions;
        if (actions == null)
            return Legality.Refused(LegalityBar.Action, "no actions");
        if (actions.SingleActionOnly || actions.MoveActionOnly)
            return Legality.Refused(LegalityBar.Action, "limited to a single action: no attack with movement before and after it");
        if (!actions.HasFullRoundAction)
            return Legality.Refused(LegalityBar.Action, "needs both the standard and the move action");
        if (!actor.CanTakeTurnActions())
            return Legality.Refused(LegalityBar.Condition, "cannot act");
        Legality move = MovementService.CanStartMovement(actor, MoveKind.Move);
        if (!move.Ok)
            return Legality.Refused(move.Bar == LegalityBar.Other ? LegalityBar.Condition : move.Bar, move.Reason);
        string weapon = WeaponRefusal(actor, kind);
        if (weapon != null)
            return Legality.Refused(LegalityBar.Equipment, weapon);
        int speed = MovementService.SingleMoveBudgetSquares(actor);
        if (kind == MoveAttackMoveKind.SpringAttack && speed < 2 * SpringAttackMinimumLegSquares)
            return Legality.Refused(LegalityBar.Condition, "too slow to move 5 ft before and 5 ft after the attack");
        return Legality.Allowed();
    }

    /// <summary>The target's own refusal, or null: a living creature other than the mover.</summary>
    public static string TargetRefusal(CharacterController actor, CharacterController target)
    {
        if (target == null || target.Stats == null)
            return "no target";
        if (ReferenceEquals(target, actor))
            return "cannot attack itself";
        if (target.Stats.IsDead || target.IsRemovedFromPlay)
            return "the target is gone";
        return null;
    }

    /// <summary>
    /// The part of the shared direct-attack gate that does not depend on where the mover stands (AttackLegality.Check with
    /// the Sphere, the hold bar, the ward read only (WardSaveLedger.Predict: a known failed save refuses, an unrolled one
    /// does not) and the charm link), or null. The plan reads it, so the PC's highlights, the AI's candidates and the
    /// executor's CanExecute refuse a target the attack could not be made on before any movement is spent; reach, range
    /// and line of effect from the attack square are <see cref="CanAttackFrom"/>'s (step 18 review). The core checks the
    /// whole gate again after the first leg.
    /// </summary>
    public static string AttackGateRefusal(CharacterController actor, CharacterController target)
    {
        Legality gate = AttackLegality.Check(actor, target, DirectAttackKind.Weapon, null,
            AttackLegalityChecks.Sphere | AttackLegalityChecks.HoldBar | AttackLegalityChecks.Ward | AttackLegalityChecks.Charm);
        return gate.Ok ? null : (string.IsNullOrEmpty(gate.Reason) ? "the target cannot be attacked" : gate.Reason);
    }

    /// <summary>
    /// The distance in squares from <paramref name="mover"/>'s space with its anchor at <paramref name="anchor"/> (its bottom
    /// at <paramref name="bottomFeet"/>) to <paramref name="target"/>'s space (VerticalGeometry.SpaceDistanceSquares: the
    /// nearest squares with DR10's vertical term).
    /// </summary>
    public static int DistanceFrom(CharacterController mover, Vector2Int anchor, int bottomFeet, CharacterController target, bool chebyshev)
    {
        if (mover == null || target == null)
            return int.MaxValue;
        return VerticalGeometry.SpaceDistanceSquares(mover.GetOccupiedSquaresAt(anchor), bottomFeet, VerticalGeometry.HeightFeet(mover),
            target.GetOccupiedSquares(), target.ElevationFeet, VerticalGeometry.HeightFeet(target), chebyshev);
    }

    /// <summary>
    /// Whether <paramref name="mover"/> standing at <paramref name="anchor"/> (bottom at <paramref name="bottomFeet"/>) can
    /// make <paramref name="kind"/>'s attack on <paramref name="target"/>: Spring Attack, the target within its melee reach
    /// (CharacterController.CanMeleeAttackDistance with the weapon in hand, or the natural reach); Shot on the Run, within
    /// the weapon's maximum range, with line of effect from that space (CreatureLineOfEffect) that no Solid Fog stops. The attack sequence checks
    /// the rest (concealment, the ward, cover) when it is made. A target the mover does not see counts where it believes it to be
    /// (batch 17 step 8b), at the square <paramref name="chosen"/> of that space when one is, and not at all when it has no square in mind.
    /// </summary>
    public static bool CanAttackFrom(CharacterController mover, MoveAttackMoveKind kind, CharacterController target, Vector2Int anchor, int bottomFeet, Vector2Int? chosen = null)
    {
        if (mover == null || target == null || target.Stats == null)
            return false;
        bool seen = SightRules.Sees(mover, target);
        if (!(SquareAttackRules.KnownSpaceOf(mover, target, seen) is CreatureLineOfEffect.Space to) || !CanAttackFrom(mover, kind, target, seen, to, anchor, bottomFeet))
            return false;
        return seen || !chosen.HasValue || !to.Contains(chosen.Value) || CanAttackFrom(mover, kind, target, seen,
            new CreatureLineOfEffect.Space(chosen.Value, 1, AttackAim.AtNearest(mover, to, chosen).Feet, VerticalGeometry.FeetPerSquare), anchor, bottomFeet);
    }

    /// <summary>The same for a target whose space the caller already knows (<see cref="SquareAttackRules.KnownSpaceOf"/>), for a search over many squares.</summary>
    internal static bool CanAttackFrom(CharacterController mover, MoveAttackMoveKind kind, CharacterController target, bool seen, CreatureLineOfEffect.Space to,
        Vector2Int anchor, int bottomFeet)
    {
        CreatureLineOfEffect.Space from = CreatureLineOfEffect.Space.At(mover, anchor, bottomFeet);
        ItemData weapon = AttackWeapon(mover);
        if (kind == MoveAttackMoveKind.SpringAttack)
        {
            int d = seen ? DistanceFrom(mover, anchor, bottomFeet, target, chebyshev: true) : from.ReachSquaresTo(to);
            if (!mover.CanMeleeAttackDistance(d, weapon != null && weapon.WeaponCat == WeaponCategory.Melee ? weapon : null))
                return false;
            // A melee attack needs line of effect too (total cover, PHB p.151; combat basics step 9, R10): a wall corner
            // between the attack square and the target bars it (step 18 review).
            return CreatureLineOfEffect.HasLineOfEffect(from, to);
        }
        if (weapon == null || weapon.WeaponCat != WeaponCategory.Ranged)
            return false;
        int dist = seen ? DistanceFrom(mover, anchor, bottomFeet, target, chebyshev: false) : from.DistanceSquaresTo(to);
        bool inRange = weapon.RangeIncrement > 0
            ? RangeCalculator.IsWithinMaxRange(RangeCalculator.SquaresToFeet(dist), weapon.RangeIncrement, weapon.IsThrown)
            : dist <= Mathf.Max(1, mover.Stats.AttackRange);
        if (!inRange)
            return false;
        // Solid Fog stops the shot as it stops any (PHB p.281; AttackLegality.IsStoppedBySolidFog).
        return CreatureLineOfEffect.HasLineOfEffect(from, to) && !SolidFogAreaEffect.StopsRangedWeapons(from, to);
    }

    /// <summary>
    /// Spring Attack's suppression (PHB p.100): <paramref name="threatener"/> is the creature <paramref name="mover"/>'s
    /// Spring Attack is made against, so the mover's movement draws no attack of opportunity from it, before or after the
    /// attack. Read by the movement walkers (GameManager.ResolveMovementAoOsBeforeStep: no movement opportunity is recorded
    /// or taken) and, before UseAoO, by ThreatSystem.ExecuteAoO.
    /// </summary>
    public static bool SuppressesAttackOfOpportunity(CharacterController threatener, CharacterController mover)
        => threatener != null && mover != null && mover.Stats != null
           && mover.Stats.IsUsingSpringAttackMovement && ReferenceEquals(mover.Stats.SpringAttackTarget, threatener);

    /// <summary>Sets Spring Attack's suppression on <paramref name="mover"/> against <paramref name="target"/> (Shot on the Run sets nothing).</summary>
    public static void BeginSuppression(CharacterController mover, MoveAttackMoveKind kind, CharacterController target)
    {
        if (mover == null || mover.Stats == null || kind != MoveAttackMoveKind.SpringAttack)
            return;
        mover.Stats.IsUsingSpringAttackMovement = true;
        mover.Stats.SpringAttackTarget = target;
    }

    /// <summary>Clears Spring Attack's suppression on <paramref name="mover"/> (every exit of the run; StartNewTurn and ResetForNewCreature too).</summary>
    public static void EndSuppression(CharacterController mover)
    {
        if (mover == null || mover.Stats == null)
            return;
        mover.Stats.IsUsingSpringAttackMovement = false;
        mover.Stats.SpringAttackTarget = null;
    }

    /// <summary>
    /// The movement cost in squares of <paramref name="first"/> then <paramref name="second"/> from <paramref name="start"/> as
    /// one move (SquareGridUtils.CalculatePathCost: the 1-2-1 diagonals counted across both legs, difficult terrain), so the
    /// second leg's first diagonal costs what it would in one unbroken move (delegated RAW reading 2026-12-20: the split
    /// move is one move).
    /// </summary>
    public static int CombinedCost(CharacterController mover, Vector2Int start, IList<Vector2Int> first, IList<Vector2Int> second)
    {
        var all = new List<Vector2Int>();
        if (first != null) all.AddRange(first);
        if (second != null) all.AddRange(second);
        return all.Count == 0 ? 0 : SquareGridUtils.CalculatePathCost(mover, start, all);
    }

    /// <summary>
    /// The cost in squares of a level <paramref name="second"/> leg after a <paramref name="first"/> leg that changed
    /// height (a flight priced by AerialMovementRules.PlanFlight): the second leg's diagonals continue the 1-2-1 count of
    /// the flight's horizontal squares (PHB p.147), as in one unbroken move (delegated RAW reading 2026-12-20: the split
    /// move is one move; step 18 review), so the whole move cannot come out a square over the speed.
    /// </summary>
    public static int LevelCostAfter(CharacterController mover, Vector2Int start, IList<Vector2Int> first, IList<Vector2Int> second)
    {
        if (second == null || second.Count == 0)
            return 0;
        var firstList = first != null ? new List<Vector2Int>(first) : new List<Vector2Int>();
        return CombinedCost(mover, start, firstList, second) - (firstList.Count == 0 ? 0 : SquareGridUtils.CalculatePathCost(mover, start, firstList));
    }
}
