using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Whirlwind Attack (PHB p.102; combat basics step 19, CMB-022), one rule for PCs and NPCs:
/// <list type="bullet">
/// <item>the feat with its prerequisites as they are now (FeatManager.CanUseWhirlwindAttack: Dexterity 13, Intelligence 13,
/// Combat Expertise, Dodge, Mobility, Spring Attack, base attack bonus +4; a feat whose prerequisite is lost cannot be used,
/// PHB p.87);</item>
/// <item>a full attack (a full-round action, PHB p.143): the creature gives up its regular attacks and makes one melee
/// attack at its full base attack bonus against each opponent within reach;</item>
/// <item>it forfeits every bonus or extra attack from other feats, spells or abilities (Cleave, Great Cleave, haste, a
/// second weapon, natural attacks beside the weapon): the attack sequence makes exactly one attack per opponent and the
/// post-attack hook runs no Cleave (AttackResolution.NoCleave);</item>
/// <item>"each opponent within reach": every living enemy within the weapon's reach (or the natural or unarmed reach) when
/// the action starts, in 3D (GameManager.IsTargetInStepRange), that the shared direct-attack gate lets it attack (the
/// Sphere, the hold bar, a known failed ward save, the charm link, line of effect); the list is fixed when the action
/// starts, and an opponent that is dead, gone or no longer attackable when its turn in the list comes is skipped
/// (delegated RAW reading 2026-12-20).</item>
/// </list>
/// The attack is a melee attack: not with a ranged weapon in hand (delegated RAW reading 2026-12-20). No dice; no state change.
/// </summary>
public static class WhirlwindAttackRules
{
    public const string FeatName = "Whirlwind Attack";

    /// <summary>
    /// The actor-level gate (the catalog executor's CanStart, the PC button, the legal set and the AI): the feat, the
    /// full-round action, not grappling (PHB p.156), a melee attack in hand, and at least one opponent within reach.
    /// </summary>
    public static Legality StartRefusal(CharacterController actor, IList<CharacterController> all)
    {
        if (actor == null || actor.Stats == null)
            return Legality.Refused(LegalityBar.Target, "no actor");
        if (CombatEndRules.IsOutOfFight(actor))
            return Legality.Refused(LegalityBar.Condition, actor.Stats.CharacterName + " is out of the fight");
        if (!FeatManager.CanUseWhirlwindAttack(actor.Stats))
            return Legality.Refused(LegalityBar.Resource,
                "needs Whirlwind Attack (with Dexterity 13, Intelligence 13, Combat Expertise, Dodge, Mobility, Spring Attack and base attack bonus +4)");
        ActionEconomy actions = actor.Actions;
        if (actions == null || !actions.HasFullRoundAction)
            return Legality.Refused(LegalityBar.Action, "needs a full-round action (a full attack, PHB p.102, p.143)");
        if (!actor.CanTakeTurnActions())
            return Legality.Refused(LegalityBar.Condition, "cannot act");
        if (actor.IsGrappling())
            return Legality.Refused(LegalityBar.Condition, "grappling: only grapple actions (PHB p.156)");
        ItemData weapon = actor.GetEquippedMainWeapon();
        if (weapon != null && weapon.WeaponCat == WeaponCategory.Ranged)
            return Legality.Refused(LegalityBar.Equipment, "a ranged weapon in hand: Whirlwind Attack makes melee attacks");
        if (all != null && Targets(actor, all).Count == 0)
            return Legality.Refused(LegalityBar.Target, "no opponent within reach");
        return Legality.Allowed();
    }

    /// <summary>
    /// The opponents <paramref name="actor"/> attacks, in the order of <paramref name="all"/>: each living enemy that it sees or has
    /// pinpointed (DR32; batch 17 step 8), within its melee reach (3D), that the shared direct-attack gate lets it attack. One it
    /// does not see is attacked at the square where it pinpointed it (SquareAttackRules).
    /// </summary>
    public static List<CharacterController> Targets(CharacterController actor, IList<CharacterController> all)
    {
        var result = new List<CharacterController>();
        if (actor == null || actor.Stats == null || all == null)
            return result;
        AttackIntent intent = MeleeIntent(actor);
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController c = all[i];
            if (c == null || c == actor || c.Stats == null || c.Stats.IsDead || c.IsRemovedFromPlay)
                continue;
            if (!TeamUtility.IsEnemy(actor, c))
                continue;
            if (!SightRules.Sees(actor, c) && !actor.HasPinpointed(c))
                continue;
            Legality gate = SquareAttackRules.Check(actor, c, DirectAttackKind.Weapon, intent,
                AttackLegalityChecks.Sphere | AttackLegalityChecks.HoldBar | AttackLegalityChecks.Ward | AttackLegalityChecks.Charm | AttackLegalityChecks.LineOfEffect,
                stepRange: true, out _);
            if (!gate.Ok)
                continue;
            result.Add(c);
        }
        return result;
    }

    /// <summary>The attacks' intent: melee with the weapon in hand (null: the unarmed strike or the primary natural attack), one hand, no mode.</summary>
    public static AttackIntent MeleeIntent(CharacterController actor)
    {
        AttackIntent intent = AttackIntent.ForMode(AttackMode.Melee);
        ItemData weapon = actor != null ? actor.GetEquippedMainWeapon() : null;
        intent.Weapon = weapon != null && weapon.WeaponCat == WeaponCategory.Melee ? weapon : null;
        intent.RapidShot = false;
        intent.TwoWeapon = false;
        intent.Hand = AttackStepKind.MainHand;
        return intent;
    }
}

/// <summary>
/// Manyshot (PHB p.97; combat basics step 19, CMB-022), one rule for PCs and NPCs:
/// <list type="bullet">
/// <item>the feat with its prerequisites (FeatManager.CanUseManyshot: Dexterity 17, Point Blank Shot, Rapid Shot, base
/// attack bonus +6; an archery ranger 6 in light or no armor without them, PHB p.48);</item>
/// <item>a standard action: two arrows from a bow at one opponent within 30 ft (3D, the nearest squares of the two spaces);
/// for every 5 points of base attack bonus above +6 one more arrow may be added, up to four at +16, each arrow after the
/// second adding a cumulative -2 (-4 for two, -6 for three, -8 for four; <see cref="ArrowCount"/>, <see cref="Penalty"/>);</item>
/// <item>one attack roll for all the arrows (GameManager.RunAttackSequence's Manyshot step, CharacterController
/// ResolveManyshotAttack): when it hits, every arrow deals damage; damage reduction and resistance apply to each arrow;
/// precision damage (sneak attack) is added once and only the first arrow can deal critical damage; every arrow is
/// fired and spent, hit or miss;</item>
/// <item>the concealment miss chance is rolled once for the attack and Deflect Arrows may deflect one arrow (PHB p.93:
/// once per round, an arrow that would hit) (delegated RAW readings 2026-12-20).</item>
/// </list>
/// "May add" is the shooter's choice: the request carries the number of arrows, at most <see cref="ArrowCount"/>. No dice;
/// no state change.
/// </summary>
public static class ManyshotRules
{
    public const string FeatName = "Manyshot";

    /// <summary>The farthest target: 30 ft (PHB p.97).</summary>
    public const int MaxRangeFeet = 30;

    /// <summary>The most arrows at base attack bonus <paramref name="bab"/>: 2, 3 at +11, 4 at +16 (PHB p.97).</summary>
    public static int ArrowCount(int bab)
    {
        if (bab < 6)
            return 0;
        return 2 + Mathf.Clamp((bab - 6) / 5, 0, 2);
    }

    /// <summary>The attack penalty for <paramref name="arrows"/> arrows: -4 for two, -2 more for each further arrow (PHB p.97).</summary>
    public static int Penalty(int arrows) => -4 - 2 * Mathf.Max(0, arrows - 2);

    /// <summary>Whether <paramref name="weapon"/> is a bow (a projectile weapon that fires arrows; not a crossbow or a sling).</summary>
    public static bool IsBow(ItemData weapon)
        => weapon != null && weapon.IsProjectileWeapon && weapon.RequiresAmmoType == AmmunitionType.Arrow;

    /// <summary>The arrows <paramref name="actor"/> carries for its bow, or 0.</summary>
    public static int ArrowsCarried(CharacterController actor)
    {
        Inventory inv = actor != null ? actor.GetInventoryData() : null;
        return inv != null ? inv.GetTotalAmmoCount(AmmunitionType.Arrow) : 0;
    }

    /// <summary>
    /// The actor-level gate (the catalog executor's CanStart, the PC button, the legal set and the AI): the feat, the
    /// standard action (none spent on another attack this turn), not grappling, a bow in hand that can shoot now, and
    /// two arrows at least.
    /// </summary>
    public static Legality StartRefusal(CharacterController actor)
    {
        if (actor == null || actor.Stats == null)
            return Legality.Refused(LegalityBar.Target, "no actor");
        if (CombatEndRules.IsOutOfFight(actor))
            return Legality.Refused(LegalityBar.Condition, actor.Stats.CharacterName + " is out of the fight");
        if (!FeatManager.CanUseManyshot(actor.Stats))
            return Legality.Refused(LegalityBar.Resource, "needs Manyshot (with Dexterity 17, Point Blank Shot, Rapid Shot and base attack bonus +6)");
        ActionEconomy actions = actor.Actions;
        if (actions == null || !actions.HasStandardAction || actor.ProgressiveAttackPool.HasStartedAttacking)
            return Legality.Refused(LegalityBar.Action, "needs a standard action (PHB p.97)");
        if (!actor.CanTakeTurnActions())
            return Legality.Refused(LegalityBar.Condition, "cannot act");
        if (actor.IsGrappling())
            return Legality.Refused(LegalityBar.Condition, "grappling: only grapple actions (PHB p.156)");
        ItemData weapon = actor.GetEquippedMainWeapon();
        if (!IsBow(weapon))
            return Legality.Refused(LegalityBar.Equipment, "no bow in hand: Manyshot fires arrows from a bow");
        GameManager gm = GameManager.Instance;
        if (gm != null && !gm.CanShootWithWeapon(actor, weapon, out string shootReason))
            return Legality.Refused(LegalityBar.Equipment, string.IsNullOrEmpty(shootReason) ? "the bow cannot shoot now" : shootReason);
        if (ArrowsCarried(actor) < 2)
            return Legality.Refused(LegalityBar.Ammunition, "needs two arrows");
        return Legality.Allowed();
    }

    /// <summary>
    /// The target's refusal, or null: a living creature other than the shooter, within 30 ft (3D), within the bow's range,
    /// and attackable by the shared direct-attack gate (with line of effect).
    /// </summary>
    public static string TargetRefusal(CharacterController actor, CharacterController target)
    {
        if (target == null || target.Stats == null)
            return "no target";
        if (ReferenceEquals(target, actor))
            return "cannot shoot itself";
        if (target.Stats.IsDead || target.IsRemovedFromPlay)
            return "the target is gone";
        // Every arrow goes at the same target (PHB p.97), so a foe it does not see needs a square it is believed to be in, judged below; no
        // volley goes in a random direction in the dark (delegated RAW reading 2026-12-24, batch 17 step 8b).
        AttackIntent intent = RangedIntent(actor);
        if (!SightRules.Sees(actor, target))
        {
            if (!SquareAttackRules.KnowsAPlaceOf(actor, target))
                return "it does not know where the target is";
        }
        else
        {
            if (actor.GetMinimumDistanceToTarget(target, chebyshev: false) * 5 > MaxRangeFeet)
                return "the target is farther than 30 ft. (PHB p.97)";
            if (!GameManager.IsTargetInStepRange(actor, target, intent))
                return "the target is out of range";
        }
        // The gate the volley's step will ask, at the square where the shooter believes an unseen target to be (batch 17 step 8), so
        // a volley that would be refused there is refused before its action is paid.
        Legality gate = SquareAttackRules.Check(actor, target, DirectAttackKind.Weapon, intent,
            AttackLegalityChecks.Sphere | AttackLegalityChecks.HoldBar | AttackLegalityChecks.Ward | AttackLegalityChecks.Charm | AttackLegalityChecks.LineOfEffect,
            stepRange: false, out AttackAim aim);
        if (gate.Ok && aim != null && actor.GetMinimumDistanceToCell(aim.Square, aim.Feet, chebyshev: false) * 5 > MaxRangeFeet)
            return "the target's square is farther than 30 ft. (PHB p.97)";
        return gate.Ok ? null : (string.IsNullOrEmpty(gate.Reason) ? "the target cannot be attacked" : gate.Reason);
    }

    /// <summary>The arrows to fire: <paramref name="wanted"/> (0: the most) within 2 and <see cref="ArrowCount"/> and the arrows carried.</summary>
    public static int ArrowsToFire(CharacterController actor, int wanted)
    {
        if (actor == null || actor.Stats == null)
            return 0;
        int most = Mathf.Min(ArrowCount(actor.Stats.BaseAttackBonus), ArrowsCarried(actor));
        if (most < 2)
            return 0;
        return wanted <= 0 ? most : Mathf.Clamp(wanted, 2, most);
    }

    /// <summary>The shot's intent: ranged with the bow in hand, one hand, no Rapid Shot.</summary>
    public static AttackIntent RangedIntent(CharacterController actor)
    {
        AttackIntent intent = AttackIntent.ForMode(AttackMode.Ranged);
        intent.Weapon = actor != null ? actor.GetEquippedMainWeapon() : null;
        intent.RapidShot = false;
        intent.TwoWeapon = false;
        intent.Hand = AttackStepKind.MainHand;
        return intent;
    }

    /// <summary>The living foes <paramref name="actor"/> may shoot with Manyshot now (<see cref="TargetRefusal"/> passes).</summary>
    public static List<CharacterController> Targets(CharacterController actor, IList<CharacterController> all)
    {
        var result = new List<CharacterController>();
        if (actor == null || all == null)
            return result;
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController c = all[i];
            if (c != null && c != actor && TeamUtility.IsEnemy(actor, c) && TargetRefusal(actor, c) == null)
                result.Add(c);
        }
        return result;
    }
}

/// <summary>What one Stunning Fist attempt did on a hit (<see cref="StunningFistRules.ApplyOnHit"/>).</summary>
public struct StunningFistOutcome
{
    public bool Applied;
    public bool Immune;
    public bool Stunned;
    public int Dc;
    public string Note;
}

/// <summary>
/// Stunning Fist (PHB p.101; combat basics step 19, CMB-022), one rule for PCs and NPCs:
/// <list type="bullet">
/// <item>declared before the attack roll (the catalog's stunning-fist entry, a free declaration on the creature's own
/// turn); the next unarmed melee attack it makes uses the attempt up, hit or miss ("a failed attack roll ruins the
/// attempt"): an unarmed strike, or an attack with a gauntlet (PHB p.118: a gauntlet's attack is an unarmed attack);
/// not a weapon, a spiked gauntlet or a natural weapon (delegated RAW reading 2026-12-20);</item>
/// <item>no more than once per round: a round runs from the start of the creature's turn to the start of its next (the
/// attempt flag is cleared at its turn start; delegated RAW reading 2026-12-20); a declaration unused by the end of the
/// creature's turn lapses with no attempt spent, as a smite's does;</item>
/// <item>attempts per day (CharacterStats.StunningFistUsesPerDay): one per four character levels; a monk one per monk level
/// plus one per four levels in other classes (PHB p.40, p.101);</item>
/// <item>a foe damaged by the attack (damage after its reduction, more than 0) makes a Fortitude save, DC 10 + half the
/// attacker's character level (Hit Dice) + its Wisdom modifier, or is stunned for 1 round, until just before the
/// attacker's next action (TurnDurations anchored on the attacker);</item>
/// <item>immune: constructs, oozes, plants, undead, incorporeal creatures and creatures immune to critical hits (the
/// attempt is still spent).</item>
/// </list>
/// </summary>
public static class StunningFistRules
{
    public const string FeatName = "Stunning Fist";

    /// <summary>The save DC: 10 + half the character level (Hit Dice) + the Wisdom modifier (PHB p.101).</summary>
    public static int Dc(CharacterStats stats)
    {
        if (stats == null)
            return 10;
        return 10 + stats.GetHitDice() / 2 + stats.WISMod;
    }

    /// <summary>The attempts left today (lazily set to the daily count).</summary>
    public static int UsesLeft(CharacterStats stats)
    {
        if (stats == null || !FeatManager.HasStunningFist(stats))
            return 0;
        if (stats.StunningFistUsesRemaining < 0)
            stats.ResetStunningFistUses();
        return stats.StunningFistUsesRemaining;
    }

    /// <summary>
    /// The declaration's gate (the catalog executor's CanStart, the PC button, the legal set and the AI): the feat with its
    /// prerequisites as they are now (FeatManager.MeetsStunningFistPrerequisites; a monk exempt), an attempt left today,
    /// none this round, none declared, the creature's own turn.
    /// </summary>
    public static Legality DeclareRefusal(CharacterController actor, CharacterController current)
    {
        if (actor == null || actor.Stats == null)
            return Legality.Refused(LegalityBar.Target, "no actor");
        if (CombatEndRules.IsOutOfFight(actor))
            return Legality.Refused(LegalityBar.Condition, actor.Stats.CharacterName + " is out of the fight");
        if (!FeatManager.HasStunningFist(actor.Stats))
            return Legality.Refused(LegalityBar.Resource, "needs Stunning Fist");
        if (!FeatManager.MeetsStunningFistPrerequisites(actor.Stats))
            return Legality.Refused(LegalityBar.Resource,
                "Stunning Fist needs Dexterity 13, Wisdom 13, Improved Unarmed Strike and base attack bonus +8 as they are now (PHB p.101, p.87; a monk is exempt)");
        if (UsesLeft(actor.Stats) <= 0)
            return Legality.Refused(LegalityBar.Resource, "no Stunning Fist attempt left today (PHB p.101)");
        if (actor.Stats.StunningFistAttemptedThisRound)
            return Legality.Refused(LegalityBar.Resource, "Stunning Fist was already attempted this round (PHB p.101)");
        if (actor.Stats.StunningFistDeclared)
            return Legality.Refused(LegalityBar.Other, "Stunning Fist is already declared");
        if (current != actor)
            return Legality.Refused(LegalityBar.Action, "declared only on its own turn, before the attack");
        if (!actor.CanTakeTurnActions())
            return Legality.Refused(LegalityBar.Condition, "cannot act");
        return Legality.Allowed();
    }

    /// <summary>Declares the attempt (the gate checked by the caller); the log line.</summary>
    public static string Declare(CharacterController actor)
    {
        actor.Stats.StunningFistDeclared = true;
        return $"{actor.Stats.CharacterName} declares Stunning Fist on its next unarmed attack (Fortitude DC {Dc(actor.Stats)}; {UsesLeft(actor.Stats)} attempts left today).";
    }

    /// <summary>The end of the creature's turn: an unused declaration lapses with no attempt spent. True when one lapsed.</summary>
    public static bool LapseAtTurnEnd(CharacterStats stats)
    {
        if (stats == null || !stats.StunningFistDeclared)
            return false;
        stats.StunningFistDeclared = false;
        return true;
    }

    /// <summary>
    /// Whether an attack with <paramref name="weapon"/> (null, or the registered unarmed-strike item: the unarmed strike) is an
    /// unarmed attack for Stunning Fist. A natural-attack entry named "Unarmed Strike" reaches here with
    /// <paramref name="naturalAttack"/> false (WeaponDamageBreakdown.IsNaturalAttack).
    /// </summary>
    public static bool IsUnarmedAttack(ItemData weapon, bool naturalAttack, bool rangedAttack)
        => !rangedAttack && !naturalAttack
            && (weapon == null
                || string.Equals(weapon.Id, DND35e.Identifiers.ItemIDs.UNARMED_STRIKE, System.StringComparison.OrdinalIgnoreCase)
                || CharacterEquipment.IsGauntletItem(weapon));

    /// <summary>
    /// Called once per weapon attack roll, before the roll (CharacterController.PerformSingleAttackWithCritCore): a declared
    /// attempt is used up by an unarmed melee attack, hit or miss (the declaration cleared, an attempt spent, the round
    /// marked). Another attack leaves the declaration in place. True when this attack carries the attempt.
    /// </summary>
    public static bool ConsumeForAttack(CharacterController attacker, ItemData weapon, bool naturalAttack, bool rangedAttack)
    {
        if (attacker == null || attacker.Stats == null || !attacker.Stats.StunningFistDeclared)
            return false;
        if (!IsUnarmedAttack(weapon, naturalAttack, rangedAttack))
            return false;
        CharacterStats stats = attacker.Stats;
        stats.StunningFistDeclared = false;
        if (UsesLeft(stats) <= 0)
            return false;
        stats.StunningFistUsesRemaining--;
        stats.StunningFistAttemptedThisRound = true;
        return true;
    }

    /// <summary>Whether <paramref name="target"/> is immune to Stunning Fist (PHB p.101), with the reason.</summary>
    public static bool IsImmune(CharacterController target, out string reason)
    {
        reason = null;
        if (target == null || target.Stats == null)
            return false;
        string type = (target.Stats.CreatureType ?? string.Empty).Trim().ToLowerInvariant();
        if (type == "construct" || type == "ooze" || type == "plant" || type == "undead")
            reason = target.Stats.CreatureType.Trim().ToLowerInvariant();
        else if (target.IsIncorporeal)
            reason = "incorporeal";
        else if (target.IsImmuneToCriticalHits())
            reason = "immune to critical hits";
        return reason != null;
    }

    /// <summary>
    /// The attempt on a hit that dealt <paramref name="damageDealt"/> to <paramref name="target"/>: nothing when no damage
    /// got through or the target is dead; an immune target is unaffected; else its Fortitude save (SaveRollRules) against
    /// <see cref="Dc"/> or stunned for 1 round anchored on <paramref name="attacker"/>.
    /// </summary>
    public static StunningFistOutcome ApplyOnHit(CharacterController attacker, CharacterController target, int damageDealt)
    {
        var o = new StunningFistOutcome();
        if (attacker == null || attacker.Stats == null || target == null || target.Stats == null || target.Stats.IsDead)
            return o;
        o.Dc = Dc(attacker.Stats);
        string targetName = target.Stats.CharacterName;
        if (damageDealt <= 0)
        {
            o.Note = $"Stunning Fist wasted: no damage got through to {targetName} (PHB p.101).";
            return o;
        }
        o.Applied = true;
        if (IsImmune(target, out string why))
        {
            o.Immune = true;
            o.Note = $"Stunning Fist: {targetName} is immune{PartyLog.Hide(target, PartyLog.Kind.Defense, $" ({why}; PHB p.101)")}.";
            return o;
        }
        SaveRoll save = SaveRollRules.Roll(target.Stats, SavingThrowType.Fortitude, o.Dc,
            SaveContext.Effect(FeatName, attacker), "Stunning Fist Fort save");
        if (!save.Succeeded)
        {
            using (TurnDurations.Anchor(attacker))
                target.ApplyCondition(CombatConditionType.Stunned, 1, FeatName);
            o.Stunned = true;
            o.Note = $"Stunning Fist: {targetName} fails its Fortitude save ({PartyLog.Save(target, string.Empty, string.Empty, $"{save.Total} ", save.NaturalSuffix)}vs DC {o.Dc}{save.NaturalSuffix}) and is stunned for 1 round.";
        }
        else
        {
            o.Note = $"Stunning Fist: {targetName} resists (Fortitude{PartyLog.Save(target, string.Empty, save.Total, save.NaturalSuffix)} vs DC {o.Dc}{save.NaturalSuffix}).";
        }
        Debug.Log($"[Stunning Fist] {attacker.Stats.CharacterName} -> {targetName}: {o.Note} [{attacker.Stats.StunningFistUsesRemaining} attempts left]");
        return o;
    }
}
