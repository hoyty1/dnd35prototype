using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;
using Tests.Utilities;

namespace Tests.Combat
{
/// <summary>
/// The Ready action's rule (combat basics step 16, CMB-029, CMB-273, SPL-047; PHB p.160; design choice D1, owner question
/// Q3's default triggers T1-T4): <see cref="ReadyRules"/> and the state it keeps on a creature.
///
/// Checks: the start and template refusals (no actor; a move trigger names its creature, the threatened-square trigger
/// none; the watched creature is another living one; a counterspell waits for a spell and needs a caster; a readied spell
/// takes a standard action and aims at one creature or the caster); the trigger matching (T1 for an enemy that entered a
/// square the readier threatens, never at the start of a move or for an ally; T4 for the watched creature only; T2 for the
/// watched creature or any enemy, a spell-like ability never triggering a counterspell; T3 likewise); a readier never
/// fires on its own turn; the 5-foot-step allowance; set against a charge (the halberd, longspear, spear and trident
/// flags in the database and their clones, ItemBuilder's copy; double damage on a melee hit of a charging creature only);
/// the readied attack's intent (ranged for a bow); the initiative move (TurnService.MoveInInitiative before the current
/// creature: the readier keeps its d20, takes the count, and a readied action that fires in the next round before the
/// readier's own turn takes that round's turn); the lapse and the slot reset (ResetForNewCreature) clearing it.
/// Run with ReadyRulesTests.RunAll().
/// </summary>
public static class ReadyRulesTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("====== READY RULES TESTS (combat basics step 16) ======");
        TestHelpers.EnsureCoreDatabasesInitialized();

        TestTemplateRefusals();
        TestMovementMatching();
        TestCastAndAttackMatching();
        TestCanFireAndFiveFootStep();
        TestSetAgainstChargeFlags();
        TestSetAgainstChargeMultiplier();
        TestReadiedIntent();
        TestInitiativeMove();
        TestLapseAndReset();

        Debug.Log($"====== Ready Rules Results: {_passed} passed, {_failed} failed ======");
    }

    private static void Assert(bool condition, string testName, string detail = "")
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  PASS: {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  FAIL: {testName} {detail}");
        }
    }

    private static int _nextX;

    private static CharacterController Make(string name, CharacterTeam team, Vector2Int? at = null, string characterClass = "Fighter")
    {
        _nextX += 3;
        CharacterController c = TestHelpers.CreateCharacter(name: name, characterClass: characterClass,
            gridPosition: at ?? new Vector2Int(-40 + (_nextX % 30), -60 - (_nextX / 30) * 3));
        c.SetTeam(team);
        return c;
    }

    /// <summary>Puts a fresh copy of <paramref name="weapon"/> in <paramref name="c"/>'s main hand (nothing in the off hand).</summary>
    private static void ArmWith(CharacterController c, ItemID weapon)
    {
        InventoryComponent comp = c.GetComponent<InventoryComponent>();
        global::Inventory inv = comp != null ? comp.CharacterInventory : null;
        if (inv == null)
            return;
        inv.RightHandSlot = ItemDatabase.CloneItem(weapon);
        inv.LeftHandSlot = null;
        inv.RecalculateStats();
    }

    private static void Destroy(params Object[] objects)
    {
        foreach (Object o in objects)
        {
            if (o == null) continue;
            if (o is Component c) Object.DestroyImmediate(c.gameObject);
            else Object.DestroyImmediate(o);
        }
    }

    // ── Refusals ────────────────────────────────────────────────────

    private static void TestTemplateRefusals()
    {
        CharacterController fighter = Make("Ready Fighter", CharacterTeam.Player);
        CharacterController orc = Make("Ready Orc", CharacterTeam.Enemy);
        try
        {
            Assert(!ReadyRules.StartRefusal(null, null).Ok, "StartRefusal refuses no actor");
            Assert(!ReadyRules.StartRefusal(fighter, null).Ok, "StartRefusal refuses a creature in no initiative order");
            Assert(!ReadyRules.TemplateRefusal(fighter, null).Ok, "TemplateRefusal refuses no readied action");
            Assert(!ReadyRules.TemplateRefusal(fighter, new ReadiedAction { Trigger = ReadyTrigger.CreatureMoves, Kind = ReadiedActionKind.Attack }).Ok,
                "A move trigger (T4) names the creature it watches");
            Assert(!ReadyRules.TemplateRefusal(fighter, new ReadiedAction { Trigger = ReadyTrigger.EnemyEntersThreatenedSquare, Kind = ReadiedActionKind.Attack, Watched = orc }).Ok,
                "The threatened-square trigger (T1) watches every enemy, never one creature");
            Assert(!ReadyRules.TemplateRefusal(fighter, new ReadiedAction { Trigger = ReadyTrigger.CreatureAttacks, Kind = ReadiedActionKind.Attack, Watched = fighter }).Ok,
                "A readier cannot watch itself");
            Assert(ReadyRules.TemplateRefusal(fighter, new ReadiedAction { Trigger = ReadyTrigger.CreatureMoves, Kind = ReadiedActionKind.Attack, Watched = orc }).Ok,
                "A readied attack when a named creature moves is allowed");
            Assert(ReadyRules.TemplateRefusal(fighter, new ReadiedAction { Trigger = ReadyTrigger.CreatureCasts, Kind = ReadiedActionKind.Attack }).Ok,
                "A readied attack when any enemy casts is allowed");
            Assert(!ReadyRules.TemplateRefusal(fighter, new ReadiedAction { Trigger = ReadyTrigger.CreatureAttacks, Kind = ReadiedActionKind.Counterspell }).Ok,
                "A counterspell waits for a spell (PHB p.170), never an attack");
            Assert(!ReadyRules.TemplateRefusal(fighter, new ReadiedAction { Trigger = ReadyTrigger.CreatureCasts, Kind = ReadiedActionKind.Counterspell, Watched = orc }).Ok,
                "A fighter with no spell cannot ready a counterspell (PHB p.170)");
            Assert(!ReadyRules.TemplateRefusal(fighter, new ReadiedAction { Trigger = ReadyTrigger.CreatureCasts, Kind = ReadiedActionKind.CastSpell }).Ok,
                "A readied spell names its spell");
            Assert(!ReadyRules.SpellTemplateRefusal(fighter, SpellDatabase.GetSpell(SpellNames.MAGIC_MISSILE)).Ok,
                "A creature that cannot cast the spell cannot ready it");
            Legality anyCounter = ReadyRules.TemplateRefusal(fighter, new ReadiedAction { Trigger = ReadyTrigger.CreatureCasts, Kind = ReadiedActionKind.Counterspell });
            Assert(!anyCounter.Ok && anyCounter.Reason.Contains("names the opponent"),
                "A counterspell names the opponent it targets (PHB p.170): no counterspell against any enemy", anyCounter.Reason);
            orc.Stats.CurrentHP = -20;
            Assert(!ReadyRules.TemplateRefusal(fighter, new ReadiedAction { Trigger = ReadyTrigger.CreatureMoves, Kind = ReadiedActionKind.Attack, Watched = orc }).Ok,
                "The watched creature must be alive");
            orc.Stats.CurrentHP = orc.Stats.MaxHP;
        }
        finally
        {
            Destroy(fighter, orc);
        }
    }

    // ── Triggers ────────────────────────────────────────────────────

    private static void TestMovementMatching()
    {
        var at = new Vector2Int(-30, -80);
        CharacterController readier = Make("T1 Readier", CharacterTeam.Player, at);
        CharacterController enemy = Make("T1 Enemy", CharacterTeam.Enemy, at + Vector2Int.right);
        CharacterController ally = Make("T1 Ally", CharacterTeam.Player, at + Vector2Int.left);
        CharacterController far = Make("T1 Far", CharacterTeam.Enemy, at + new Vector2Int(5, 0));
        try
        {
            ArmWith(readier, ItemID.WeaponLongsword); // an unarmed creature without Improved Unarmed Strike threatens nothing (PHB p.139)
            var t1 = new ReadiedAction { Trigger = ReadyTrigger.EnemyEntersThreatenedSquare, Kind = ReadiedActionKind.Attack };
            bool threatens = ThreatSystem.ThreatensFootprint(readier, enemy);
            Assert(threatens, "Fixture: the readier threatens the adjacent enemy (ThreatSystem.ThreatensFootprint)");
            Assert(ReadyRules.MatchesMovement(readier, t1, enemy, entered: true),
                "T1: an enemy that entered a square the readier threatens triggers it (PHB p.160)");
            Assert(!ReadyRules.MatchesMovement(readier, t1, enemy, entered: false),
                "T1: an enemy standing where its move began has entered nothing");
            Assert(!ReadyRules.MatchesMovement(readier, t1, ally, entered: true), "T1: an ally does not trigger it");
            Assert(!ReadyRules.MatchesMovement(readier, t1, far, entered: true), "T1: an enemy out of reach does not trigger it");
            Assert(!ReadyRules.MatchesMovement(readier, t1, readier, entered: true), "T1: the readier's own move does not trigger it");

            var t4 = new ReadiedAction { Trigger = ReadyTrigger.CreatureMoves, Kind = ReadiedActionKind.Attack, Watched = far };
            Assert(ReadyRules.MatchesMovement(readier, t4, far, entered: false) && ReadyRules.MatchesMovement(readier, t4, far, entered: true),
                "T4: the watched creature's move triggers it from its first square on, in reach or not (the firing checks reach)");
            Assert(!ReadyRules.MatchesMovement(readier, t4, enemy, entered: true), "T4: another creature's move does not trigger it");

            // Elevation (R11): an enemy flying 30 ft. above the adjacent square is out of a Medium readier's reach.
            enemy.SetElevation(30, "ReadyRulesTests");
            Assert(!ReadyRules.MatchesMovement(readier, t1, enemy, entered: true),
                "T1 uses the 3D threat test: an enemy 30 ft. above the adjacent square is not threatened");
            enemy.SetElevation(0, "ReadyRulesTests");
        }
        finally
        {
            Destroy(readier, enemy, ally, far);
        }
    }

    private static void TestCastAndAttackMatching()
    {
        CharacterController readier = Make("T2 Readier", CharacterTeam.Player);
        CharacterController caster = Make("T2 Caster", CharacterTeam.Enemy);
        CharacterController other = Make("T2 Other", CharacterTeam.Enemy);
        CharacterController ally = Make("T2 Ally", CharacterTeam.Player);
        try
        {
            var anyCast = new ReadiedAction { Trigger = ReadyTrigger.CreatureCasts, Kind = ReadiedActionKind.Attack };
            Assert(ReadyRules.MatchesCast(readier, anyCast, caster, spellLike: false) && ReadyRules.MatchesCast(readier, anyCast, other, spellLike: false),
                "T2 with no creature named: any enemy's casting triggers it");
            Assert(!ReadyRules.MatchesCast(readier, anyCast, ally, spellLike: false), "T2: an ally's casting does not trigger it");
            Assert(ReadyRules.MatchesCast(readier, anyCast, caster, spellLike: true),
                "T2: a spell-like ability triggers a readied attack (MM p.315; delegated RAW reading 2026-12-20)");
            var named = new ReadiedAction { Trigger = ReadyTrigger.CreatureCasts, Kind = ReadiedActionKind.Attack, Watched = caster };
            Assert(ReadyRules.MatchesCast(readier, named, caster, false) && !ReadyRules.MatchesCast(readier, named, other, false),
                "T2 naming a creature: only its casting triggers it");
            var counter = new ReadiedAction { Trigger = ReadyTrigger.CreatureCasts, Kind = ReadiedActionKind.Counterspell };
            Assert(ReadyRules.MatchesCast(readier, counter, caster, false) && !ReadyRules.MatchesCast(readier, counter, caster, true),
                "A readied counterspell waits for a spell, never a spell-like ability (PHB p.180, SPL-047)");
            Assert(!ReadyRules.MatchesAttack(readier, anyCast, caster), "A cast trigger is not an attack trigger");

            var anyAttack = new ReadiedAction { Trigger = ReadyTrigger.CreatureAttacks, Kind = ReadiedActionKind.Attack };
            Assert(ReadyRules.MatchesAttack(readier, anyAttack, caster) && !ReadyRules.MatchesAttack(readier, anyAttack, ally),
                "T3 with no creature named: any enemy's attack triggers it, an ally's does not");
            var namedAttack = new ReadiedAction { Trigger = ReadyTrigger.CreatureAttacks, Kind = ReadiedActionKind.Attack, Watched = other };
            Assert(ReadyRules.MatchesAttack(readier, namedAttack, other) && !ReadyRules.MatchesAttack(readier, namedAttack, caster),
                "T3 naming a creature: only its attack triggers it");
            Assert(!ReadyRules.MatchesCast(readier, anyAttack, caster, false), "An attack trigger is not a cast trigger");
        }
        finally
        {
            Destroy(readier, caster, other, ally);
        }
    }

    private static void TestCanFireAndFiveFootStep()
    {
        CharacterController readier = Make("Fire Readier", CharacterTeam.Player);
        CharacterController foe = Make("Fire Foe", CharacterTeam.Enemy);
        var host = new GameObject("ReadyRulesTest_TurnService");
        TurnService turns = host.AddComponent<TurnService>();
        try
        {
            Assert(!ReadyRules.CanFire(readier, null), "A creature with no readied action has nothing to fire");
            readier.ReadiedAction = new ReadiedAction { Trigger = ReadyTrigger.CreatureMoves, Kind = ReadiedActionKind.Attack, Watched = foe, FiveFootStepAllowed = true };
            var order = new List<CharacterController> { readier, foe };
            turns.StartCombat(order, null, _ => true, order);
            Assert(turns.IsCurrentTurnOf(readier) && !ReadyRules.CanFire(readier, turns),
                "A readied action never fires on the readier's own turn");
            turns.EndTurn();
            Assert(turns.IsCurrentTurnOf(foe) && ReadyRules.CanFire(readier, turns), "It may fire on another creature's turn");
            readier.Stats.CurrentHP = -3;
            Assert(!ReadyRules.CanFire(readier, turns), "A dying readier cannot take its readied action");
            readier.Stats.CurrentHP = readier.Stats.MaxHP;

            // The readier must be able to take the readied kind (delegated RAW reading 2026-12-20).
            readier.ApplyCondition(CombatConditionType.Nauseated, 2, "ReadyRulesTests");
            Assert(!ReadyRules.CanFire(readier, turns) && !ReadyRules.CanTakeReadiedKind(readier, ReadiedActionKind.CastSpell),
                "A nauseated readier can neither attack nor cast (PHB p.310): its readied action does not fire");
            readier.RemoveCondition(CombatConditionType.Nauseated);
            readier.ApplyCondition(CombatConditionType.Confused, 2, "ReadyRulesTests");
            Assert(!ReadyRules.CanFire(readier, turns), "A confused readier's actions come from its d% roll (PHB p.301): no readied action");
            readier.RemoveCondition(CombatConditionType.Confused);
            readier.ApplyCondition(CombatConditionType.Paralyzed, 2, "ReadyRulesTests");
            Assert(!ReadyRules.CanFire(readier, turns) && ReadyRules.TriggerActorStopped(readier),
                "A paralyzed readier takes no action, and a paralyzed creature is stopped (TriggerActorStopped)");
            Assert(ReadyRules.AttackerStoppedByReadied(readier) && ReadyRules.CasterStoppedByReadied(readier),
                "A paralyzed attacker or caster cannot go on after a readied action (PHB p.160)");
            readier.RemoveCondition(CombatConditionType.Paralyzed);
            Assert(ReadyRules.CanFire(readier, turns) && !ReadyRules.TriggerActorStopped(readier), "Cleared, it may fire again");

            Assert(ReadyRules.MayTakeFiveFootStep(readier), "A readier that had not moved may take a 5-foot step with it (PHB p.160)");
            readier.ReadiedAction.FiveFootStepAllowed = false;
            Assert(!ReadyRules.MayTakeFiveFootStep(readier), "One that moved in the round it readied may not");
            turns.EndCombat();
        }
        finally
        {
            readier.ReadiedAction = null;
            Destroy(readier, foe);
            Object.DestroyImmediate(host);
        }
    }

    // ── Set against a charge ────────────────────────────────────────

    private static void TestSetAgainstChargeFlags()
    {
#pragma warning disable CS0618 // string ids: the longspear, trident and halberd have no ItemID value
        string[] setIds = { ItemIDs.HALBERD, ItemIDs.LONGSPEAR, ItemIDs.SPEAR, ItemIDs.TRIDENT };
        foreach (string id in setIds)
        {
            ItemData template = ItemDatabase.Get(id);
            ItemData clone = ItemDatabase.CloneItem(id);
            Assert(template != null && template.CanBeSetAgainstCharge, id + " can be set against a charge (PHB p.116-121)");
            Assert(clone != null && clone.CanBeSetAgainstCharge && !ReferenceEquals(clone, template), id + ": ItemDatabase.CloneItem copies the flag");
        }
        ItemData longsword = ItemDatabase.Get(ItemIDs.LONGSWORD);
        Assert(longsword != null && !longsword.CanBeSetAgainstCharge, "A longsword cannot be set against a charge");
        ItemData built = ItemBuilder.Weapon("ready_test_longspear_plus").FromBase(ItemIDs.LONGSPEAR).Build();
#pragma warning restore CS0618
        Assert(built != null && built.CanBeSetAgainstCharge, "ItemBuilder.CopyBaseProperties copies the flag");
    }

    private static void TestSetAgainstChargeMultiplier()
    {
        CharacterController charger = Make("Charger", CharacterTeam.Enemy);
        try
        {
#pragma warning disable CS0618
            ItemData spear = ItemDatabase.CloneItem(ItemIDs.LONGSPEAR);
            ItemData sword = ItemDatabase.CloneItem(ItemIDs.LONGSWORD);
#pragma warning restore CS0618
            Assert(ReadyRules.DamageMultiplier(spear, charger, false) == 1, "No double damage on a creature that is not charging");
            charger.ChargeInProgress = true;
            Assert(ReadyRules.IsSetAgainstChargeHit(spear, charger, false) && ReadyRules.DamageMultiplier(spear, charger, false) == 2,
                "A longspear set against a charge deals double damage to the charging creature (PHB p.116-121)");
            Assert(ReadyRules.DamageMultiplier(sword, charger, false) == 1, "A longsword deals normal damage to a charger");
            Assert(ReadyRules.DamageMultiplier(spear, charger, true) == 1, "A thrown spear is not set against the charge");
            Assert(ReadyRules.DamageMultiplier(null, charger, false) == 1, "No weapon, no double damage");
        }
        finally
        {
            charger.ChargeInProgress = false;
            Destroy(charger);
        }
    }

    private static void TestReadiedIntent()
    {
        CharacterController archer = Make("Ready Archer", CharacterTeam.Player);
        try
        {
            InventoryComponent comp = archer.GetComponent<InventoryComponent>();
            global::Inventory inv = comp != null ? comp.CharacterInventory : null;
            Assert(inv != null, "Fixture: the archer has an inventory");
            if (inv == null)
                return;
            inv.RightHandSlot = ItemDatabase.CloneItem(ItemID.WeaponLongbow);
            inv.LeftHandSlot = null;
            inv.RecalculateStats();
            Assert(ReadyRules.AttackIntentFor(archer).Mode == AttackMode.Ranged, "A readied attack with a bow is a ranged attack");
            inv.RightHandSlot = ItemDatabase.CloneItem(ItemID.WeaponLongsword);
            inv.RecalculateStats();
            Assert(ReadyRules.AttackIntentFor(archer).Mode == AttackMode.Melee, "A readied attack with a longsword is a melee attack");
            Assert(!ReadyRules.ThreatensAnySquare(null), "No creature threatens nothing");
        }
        finally
        {
            Destroy(archer);
        }
    }

    // ── Initiative ──────────────────────────────────────────────────

    private static void TestInitiativeMove()
    {
        CharacterController trigger = Make("Init Trigger", CharacterTeam.Enemy);
        CharacterController readier = Make("Init Readier", CharacterTeam.Player);
        CharacterController third = Make("Init Third", CharacterTeam.Enemy);
        var host = new GameObject("ReadyRulesTest_TurnService2");
        TurnService turns = host.AddComponent<TurnService>();
        var log = new List<string>();
        try
        {
            turns.OnNewRound += r => log.Add("round" + r);
            turns.OnTurnStarted += ch => log.Add("turn:" + ch.Stats.CharacterName);
            var order = new List<CharacterController> { trigger, readier, third };
            turns.StartCombat(order, null, _ => true, order);
            int roll = turns.GetInitiative(readier).Roll;
            turns.EndTurn(); // trigger's round-1 turn ends; the readier readies on its turn
            turns.EndTurn(); // the readier's turn ends
            turns.EndTurn(); // third's turn ends: round 2, the trigger's turn
            Assert(turns.IsCurrentTurnOf(trigger) && turns.CurrentRound == 2, "Fixture: round 2, the trigger creature's turn");
            // The trigger fires on the trigger creature's round-2 turn: the readier moves to just before it (PHB p.160).
            bool moved = turns.MoveInInitiative(readier, trigger, after: false);
            TurnService.InitiativeEntry entry = turns.GetInitiative(readier);
            Assert(moved && entry != null && entry.Roll == roll && entry.Total == turns.GetInitiative(trigger).Total,
                "The readier keeps its d20 and takes the count of the creature whose turn is running (PHB p.160)",
                entry == null ? "no entry" : $"roll {entry.Roll} (was {roll}), total {entry.Total}");
            Assert(turns.IsCurrentTurnOf(trigger), "The trigger creature's turn goes on");
            turns.EndTurn(); // the trigger's turn ends: the readier's round-2 count has passed
            turns.EndTurn(); // third
            string got = string.Join(" ", log);
            string want = "round1 turn:Init Trigger turn:Init Readier turn:Init Third round2 turn:Init Trigger turn:Init Third round3 turn:Init Readier";
            Assert(got == want, "A readied action that fires in the next round before the readier's turn takes that round's turn; the readier acts first from then on (PHB p.160)", "got: " + got);
            turns.EndCombat();
        }
        finally
        {
            Destroy(trigger, readier, third);
            Object.DestroyImmediate(host);
        }
    }

    // ── State ───────────────────────────────────────────────────────

    private static void TestLapseAndReset()
    {
        CharacterController readier = Make("Lapse Readier", CharacterTeam.Player);
        CharacterController foe = Make("Lapse Foe", CharacterTeam.Enemy);
        try
        {
            readier.ReadiedAction = new ReadiedAction { Trigger = ReadyTrigger.CreatureMoves, Kind = ReadiedActionKind.Attack, Watched = foe };
            readier.LapseReadiedAction();
            Assert(readier.ReadiedAction == null, "An unfired readied action lapses (LapseReadiedAction, called at the readier's next turn)");

            readier.ReadiedAction = new ReadiedAction { Trigger = ReadyTrigger.CreatureMoves, Kind = ReadiedActionKind.Attack, Watched = foe };
            readier.ForgetCreature(foe);
            Assert(readier.ReadiedAction == null, "A readied action watching a creature that leaves its slot is cleared (ForgetCreature, CRE-046)");

            readier.ReadiedAction = new ReadiedAction { Trigger = ReadyTrigger.EnemyEntersThreatenedSquare, Kind = ReadiedActionKind.Attack };
            readier.ChargeInProgress = true;
            readier.ResetForNewCreature("ReadyRulesTests");
            Assert(readier.ReadiedAction == null && !readier.ChargeInProgress,
                "Slot reuse clears the readied action and the charge marker (ResetForNewCreature, CRE-046)");
        }
        finally
        {
            Destroy(readier, foe);
        }
    }
}
}
