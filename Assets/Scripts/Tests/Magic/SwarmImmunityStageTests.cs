#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using DND35.AI.Valuation;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.Magic
{
/// <summary>
/// Batch 15 step 13 (docs/designs/npc_spellcasting_batch15.md, b15-swarm-undead-targets; AI-059, AI-062, CRE-007, R10,
/// R11). The swarm rules (SwarmRules, MM p.316): the damage dice by Hit Dice (1-5 HD 1d6, 6-10 2d6, 11-15 3d6, 16-20 4d6,
/// 21+ 5d6) and every swarm template's display dice equal to them; a swarm is immune to a spell that targets a specific
/// number of creatures, except a mind-affecting one on a swarm with an Intelligence score and a hive mind (the hellwasp
/// swarm while it has at least 1 hp per HD, MM p.238). The energy rules the healer AI and the cure items read
/// (SpellDiceRules.RestoresHitPointsTo, PositiveEnergyOutcome; PHB p.215, p.244). In Play mode (the scene GameManager):
/// the cast core's SwarmImmunity stage ends an AI-path and a UI-path Magic Missile at a swarm Failed, with the slot and
/// the action spent and no damage, while the same cast at a creature that is not a swarm resolves; a melee touch spell and
/// a held charge's delivery at a swarm still roll the touch, a landed touch discharging the spell with no effect and a
/// missed one holding or keeping the charge; the AI's swarm tests (AISpellcastingStrategist.IsWastedOnSwarm,
/// TargetNumbers.SwarmImmuneTo, SpellValue.FoeFor); and a cure potion (a spell potion and a HealHP one) harms an undead
/// drinker and does nothing to a construct, and a charmed creature gives no cure potion to an undead charmer (R11).
/// </summary>
public static class SwarmImmunityStageTests
{
    private static int _passed;
    private static int _failed;

    private static readonly string[] SwarmIds =
        { "bat_swarm", "centipede_swarm", "hellwasp_swarm", "locust_swarm", "rat_swarm", "spider_swarm" };

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== SWARM IMMUNITY STAGE TESTS (batch 15 step 13) ======");

        TestHelpers.EnsureCoreDatabasesInitialized();
        SpellDatabase.Init();
        NPCDatabase.Init();
        ItemDatabase.Init();

        TestDamageDice();
        TestSpellTargeting();
        TestImmunity();
        TestEnergyRules();
        TestWhoIsHarmed();

        if (GameManager.Instance != null)
        {
            TestCasts(GameManager.Instance);
            TestCurePotionOnUndeadAndConstruct(GameManager.Instance);
            TestCharmedPotionRefusesUndeadCharmer(GameManager.Instance);
        }
        else
        {
            Debug.Log("  SKIP: the casts and the potions (no scene GameManager; they run in the Play pass)");
        }

        Debug.Log($"====== Results: {_passed} passed, {_failed} failed ======");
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
            Debug.LogError($"  FAIL: {testName}" + (string.IsNullOrEmpty(detail) ? "" : " - " + detail));
        }
    }

    // ── Whom swarm damage harms and distracts (CRE-060, CRE-352, CRE-353) ─────────

    private static void TestWhoIsHarmed()
    {
        CharacterController swarm = TestHelpers.CreateCharacter("Test Swarm", level: 4, gridPosition: new Vector2Int(40, 40));
        CharacterController victim = TestHelpers.CreateCharacter("Test Victim", level: 4, gridPosition: new Vector2Int(41, 40));
        try
        {
            swarm.Stats.IsSwarm = true;
            swarm.Stats.SwarmTraits = new SwarmTraits { IsSwarm = true, SwarmDamageType = DamageType.Piercing };
            Assert(!SwarmRules.Covers(swarm, victim), "A swarm harms no creature beside its space (MM p.316)");
            Assert(!SwarmRules.Covers(swarm, swarm), "A swarm does not harm itself");
            Assert(SwarmRules.CanHurt(victim) && SwarmRules.CanDistract(swarm, victim), "A living creature without damage reduction is harmed and distracted");

            victim.Stats.AddDamageReduction(5, DamageBypassTag.Magic);
            Assert(SwarmRules.CanDistract(swarm, victim), "Damage reduction 5 leaves 1 of the most a 1d6 swarm deals: still distracted");
            victim.Stats.AddDamageReduction(10, DamageBypassTag.Magic);
            Assert(!SwarmRules.CanDistract(swarm, victim), "Damage reduction 10 stops a 1d6 swarm's damage: no distraction (MM p.316)");

            swarm.Stats.SwarmTraits.AttackBypassTags = NPCDatabase.Get("hellwasp_swarm").Clone().SwarmTraits.AttackBypassTags;
            Assert(victim.Stats.FlatMitigationAgainst(SwarmRules.AttackPacket(swarm)) == 0, "The hellwasp swarm's attack passes damage reduction 10/magic (MM p.238)");
            swarm.Stats.SwarmTraits.AttackBypassTags = DamageBypassTag.None;

            victim.Stats.IsSwarm = true;
            victim.Stats.Immunities = new CreatureImmunities { immuneToWeaponDamage = false };
            Assert(SwarmRules.CanHurt(victim), "A swarm of Tiny creatures can be hurt by another swarm");
            victim.Stats.Immunities.immuneToWeaponDamage = true;
            Assert(!SwarmRules.CanHurt(victim), "A swarm immune to weapon damage is not hurt by a swarm's attack (delegated RAW reading 2026-12-23)");
        }
        finally
        {
            TestHelpers.DestroyCharacters(swarm, victim);
        }

        Assert(BleedingRules.HealCheckDc == 10 && BleedingRules.HitPointsPerRound == 1, "A bleeding wound costs 1 hp a round, DC 10 to stop (MM p.238)");
        NPCDefinition bats = NPCDatabase.Get("bat_swarm"), rats = NPCDatabase.Get("rat_swarm"), spiders = NPCDatabase.Get("spider_swarm");
        Assert(bats.SwarmTraits.HasWounding && rats.SwarmTraits.HasDisease && spiders.SwarmTraits.HasPoison
            && PoisonDatabase.GetPoison(spiders.SwarmTraits.PoisonId) != null, "The bat, rat and spider swarms carry their wounding, disease and poison");
    }

    // ── The damage dice (CRE-007) ───────────────────────────────────────

    private static void TestDamageDice()
    {
        int[] hd = { 1, 5, 6, 10, 11, 15, 16, 20, 21, 30 };
        int[] dice = { 1, 1, 2, 2, 3, 3, 4, 4, 5, 5 };
        bool tableOk = true;
        string bad = "";
        for (int i = 0; i < hd.Length; i++)
        {
            if (SwarmRules.DamageDiceCount(hd[i]) != dice[i])
            {
                tableOk = false;
                bad += $" {hd[i]} HD gives {SwarmRules.DamageDiceCount(hd[i])}d6;";
            }
        }
        Assert(tableOk, "Swarm damage follows MM p.316 by Hit Dice (1d6 to 5d6 in steps of 5 HD)", bad);
        Assert(SwarmRules.DamageDiceText(12) == "3d6" && Mathf.Approximately(SwarmRules.AverageDamage(12), 10.5f),
            "A 12 HD swarm deals 3d6, 10.5 on average", SwarmRules.DamageDiceText(12) + " " + SwarmRules.AverageDamage(12));

        foreach (string id in SwarmIds)
        {
            NPCDefinition def = NPCDatabase.Get(id);
            Assert(def != null && def.IsSwarm && def.SwarmTraits != null, id + " is a swarm template");
            if (def == null || def.SwarmTraits == null)
                continue;
            Assert(def.SwarmTraits.SwarmDamageDice == SwarmRules.DamageDiceText(def.HitDice),
                $"{id}'s listed swarm damage is the dice of its {def.HitDice} HD",
                def.SwarmTraits.SwarmDamageDice + " vs " + SwarmRules.DamageDiceText(def.HitDice));
        }

        Assert(typeof(SwarmTraits).GetField("SwarmDamage") == null && typeof(SwarmTraits).GetField("SwarmDamageCount") == null,
            "SwarmTraits keeps no separate damage die count (the dice come from the Hit Dice)");

        CharacterStats hellwasp = SwarmStats("hellwasp_swarm");
        int min = int.MaxValue, max = int.MinValue;
        for (int i = 0; i < 200; i++)
        {
            int roll = SwarmRules.RollDamage(hellwasp);
            min = Mathf.Min(min, roll);
            max = Mathf.Max(max, roll);
        }
        Assert(min >= 3 && max <= 18 && max > min, "A hellwasp swarm (12 HD) rolls 3d6 swarm damage", $"min {min} max {max}");
        Assert(SwarmRules.RollDamage(null) == 0, "No stats, no swarm damage");
    }

    // ── The spells a swarm ignores (R10, AI-059) ────────────────────────

    private static void TestSpellTargeting()
    {
        CheckTargets(SpellNames.MAGIC_MISSILE, true, "Magic Missile (creatures, up to five)");
        CheckTargets(SpellNames.RAY_OF_FROST, true, "Ray of Frost (a ray)");
        CheckTargets(SpellNames.HOLD_PERSON, true, "Hold Person (one humanoid)");
        CheckTargets(SpellNames.CHARM_PERSON, true, "Charm Person (one humanoid)");
        CheckTargets(SpellNames.BURNING_HANDS, false, "Burning Hands (a cone)");
        CheckTargets(SpellNames.SLEEP, false, "Sleep (a burst)");
        CheckTargets(SpellNames.SILENCE, false, "Silence (an emanation)");
        CheckTargets(SpellNames.MAGIC_CIRCLE_AGAINST_EVIL, false, "Magic Circle against Evil (an emanation from the touched creature)");
        CheckTargets(SpellNames.SPIRITUAL_WEAPON, false, "Spiritual Weapon (an Effect that makes its own attacks, PHB p.283)");
        CheckTargets(SpellNames.PRODUCE_FLAME, false, "Produce Flame (an Effect that makes its own attacks, PHB p.265)");
        CheckTargets(SpellNames.INFLICT_LIGHT_WOUNDS, true, "Inflict Light Wounds (a creature touched)");
        Assert(!SwarmRules.TargetsSpecificNumberOfCreatures(null), "No spell targets nothing");
    }

    private static void CheckTargets(string spellId, bool expected, string label)
    {
        SpellData spell = SpellDatabase.GetSpell(spellId);
        Assert(spell != null, spellId + " exists");
        if (spell == null)
            return;
        Assert(SwarmRules.TargetsSpecificNumberOfCreatures(spell) == expected,
            label + (expected ? " targets a specific number of creatures" : " is an area, which a swarm does not resist"),
            $"TargetType {spell.TargetType} shape {spell.AoEShapeType} radius {spell.AreaRadius}");
    }

    private static void TestImmunity()
    {
        SpellData missile = SpellDatabase.GetSpell(SpellNames.MAGIC_MISSILE);
        // Charm Person, not Command: Command lacks its mind-affecting flag (SPL-315).
        SpellData command = SpellDatabase.GetSpell(SpellNames.CHARM_PERSON);
        SpellData burning = SpellDatabase.GetSpell(SpellNames.BURNING_HANDS);
        Assert(command != null && command.IsMindAffecting, "Charm Person is mind-affecting");

        CharacterStats locust = SwarmStats("locust_swarm");
        CharacterStats bat = SwarmStats("bat_swarm");
        CharacterStats hellwasp = SwarmStats("hellwasp_swarm");
        CharacterStats fighter = TestHelpers.CreateStats(name: "SwarmTestFighter", level: 3);

        Assert(SwarmRules.IsImmuneToSpell(locust, missile), "A locust swarm is immune to Magic Missile");
        Assert(SwarmRules.IsImmuneToSpell(bat, missile), "A bat swarm is immune to Magic Missile");
        Assert(!SwarmRules.IsImmuneToSpell(locust, burning), "A locust swarm is not immune to Burning Hands");
        Assert(SwarmRules.IsImmuneToSpell(locust, command), "A mindless locust swarm is immune to a mind-affecting targeted spell too");
        Assert(!SwarmRules.IsImmuneToSpell(fighter, missile), "A creature that is not a swarm is not immune");

        Assert(SwarmRules.HasIntelligenceAndHiveMind(hellwasp), "A hellwasp swarm at full hp has an Intelligence score and a hive mind (MM p.238)",
            $"INT {hellwasp.INT} mindless {hellwasp.IsMindless} hp {hellwasp.CurrentHP} HD {hellwasp.GetHitDice()}");
        Assert(!SwarmRules.IsImmuneToSpell(hellwasp, command), "A hellwasp swarm can be affected by a mind-affecting targeted spell, Charm Person (MM p.316)");
        Assert(SwarmRules.IsImmuneToSpell(hellwasp, missile), "A hellwasp swarm is still immune to Magic Missile");
        hellwasp.CurrentHP = hellwasp.GetHitDice() - 1;
        Assert(!SwarmRules.HasIntelligenceAndHiveMind(hellwasp) && SwarmRules.IsImmuneToSpell(hellwasp, command),
            "Below 1 hp per HD the hellwasp swarm's hive mind is gone and the mind-affecting spell fails too", "hp " + hellwasp.CurrentHP);
        Assert(!SwarmRules.LooksImmuneToSpell(hellwasp, command) && SwarmRules.LooksImmuneToSpell(hellwasp, missile),
            "The AI's view reads the hive mind from its tag, not the swarm's hidden hit points (it still looks open to Charm Person)");
        Assert(SwarmRules.LooksImmuneToSpell(locust, command) && !SwarmRules.LooksImmuneToSpell(locust, burning),
            "The AI's view: a locust swarm looks immune to Charm Person, not to Burning Hands");
        Assert(!SwarmRules.HasIntelligenceAndHiveMind(locust), "A locust swarm has no hive mind");
        Assert(!CharacterStats.SwarmHiveMindTag.Equals(CharacterStats.HiveMindTag, StringComparison.OrdinalIgnoreCase),
            "The swarm hive mind is its own tag, apart from the formian hive mind");
    }

    // ── The energy rules the healer AI and the items read (R11, AI-062) ─

    private static void TestEnergyRules()
    {
        SpellData cure = SpellDatabase.GetSpell(SpellNames.CURE_LIGHT_WOUNDS);
        SpellData inflict = SpellDatabase.GetSpell(SpellNames.INFLICT_LIGHT_WOUNDS);
        CharacterStats living = TestHelpers.CreateStats(name: "LivingPatient");
        CharacterStats undead = TestHelpers.CreateStats(name: "UndeadPatient");
        undead.CreatureType = "Undead";
        CharacterStats construct = TestHelpers.CreateStats(name: "ConstructPatient");
        construct.CreatureType = "Construct";

        Assert(SpellDiceRules.RestoresHitPointsTo(cure, living), "A cure restores a living creature's hit points");
        Assert(!SpellDiceRules.RestoresHitPointsTo(cure, undead), "A cure does not restore an undead's hit points (it harms it, PHB p.215)");
        Assert(SpellDiceRules.RestoresHitPointsTo(inflict, undead), "An inflict spell restores an undead's hit points (PHB p.244)");
        Assert(!SpellDiceRules.RestoresHitPointsTo(inflict, living), "An inflict spell does not restore a living creature's hit points");
        Assert(!SpellDiceRules.RestoresHitPointsTo(cure, construct) && !SpellDiceRules.RestoresHitPointsTo(inflict, construct),
            "Neither restores a construct's hit points");
        Assert(SpellDiceRules.PositiveEnergyOutcome(undead) == SpellEnergyOutcome.HarmsUndead
               && SpellDiceRules.PositiveEnergyOutcome(construct) == SpellEnergyOutcome.NoEffect
               && SpellDiceRules.PositiveEnergyOutcome(living) == SpellEnergyOutcome.Normal,
            "A cure item's positive energy harms an undead, does nothing to a construct and heals the living");
    }

    // ── The cast core and the AI (Play mode) ────────────────────────────

    /// <summary>A UI-path stand-in decider: fills every choice, casts at once, lets a threatened cast proceed.</summary>
    private sealed class ProceedDecider : ICastDecider
    {
        public int Finishes;
        public bool IsSynchronous => true;
        public bool CanFill(SpellCastRequest req) => true;
        public CastChoiceFill FillChoices(GameManager gm, CastContext ctx) => CastChoiceFill.Filled;
        public void ChooseTouchDelivery(GameManager gm, CastContext ctx, Action<CastTouchDelivery> answer) => answer(CastTouchDelivery.CastNow);
        public void ChooseProvocation(GameManager gm, CastContext ctx, Action<CastProvocationAnswer> answer) => answer(CastProvocationAnswer.Proceeds);
        public bool ForgoSave(CharacterController self, CharacterController caster, SpellData spell)
            => SpellSaveRules.IsHarmlessOrBeneficialTo(self, caster, spell);
        public void BeforeCombatEndCheck(GameManager gm, CastContext ctx) { }
        public void OnCastFinished(GameManager gm, CastContext ctx, CastOutcome outcome) { Finishes++; }
    }

    private static void TestCasts(GameManager gm)
    {
        if (gm.Harness_OpenCastCount != 0)
        {
            Debug.Log("  SKIP: the casts (a cast is open in this Play session)");
            return;
        }
        CombatEndRules.SideCounts sides = gm.GetCombatEndSides();
        if (sides.PlayersOut || sides.EnemiesOut)
        {
            Debug.Log("  SKIP: the casts (a side is out of the fight in this Play session, so a cast's combat-end check would end it)");
            return;
        }

        CharacterController caster = null;
        CharacterController swarm = null;
        CharacterController foe = null;
        try
        {
            caster = TestHelpers.CreateCharacter("SwarmTestWizard", "Wizard", level: 5, con: 14, intelligence: 18, bab: 2);
            swarm = TestHelpers.CreateCharacter("SwarmTestLocusts", "Fighter", level: 20, con: 30, bab: 20, gridPosition: new Vector2Int(1, 0));
            foe = TestHelpers.CreateCharacter("SwarmTestFoe", "Fighter", level: 20, con: 30, bab: 20, gridPosition: new Vector2Int(0, 1));
            caster.SetTeam(CharacterTeam.Player);
            swarm.SetTeam(CharacterTeam.Enemy);
            foe.SetTeam(CharacterTeam.Enemy);
            swarm.Stats.IsSwarm = true;
            SpellcastingComponent sc = caster.gameObject.AddComponent<SpellcastingComponent>();
            sc.Init(caster.Stats);
            sc.SpellSlots.Clear();

            SpellData missile = SpellDatabase.GetSpell(SpellNames.MAGIC_MISSILE);
            SpellData burning = SpellDatabase.GetSpell(SpellNames.BURNING_HANDS);

            // The AI's tests read the same rule.
            Assert(AISpellcastingStrategist.IsWastedOnSwarm(null, missile, swarm) && !AISpellcastingStrategist.IsWastedOnSwarm(null, missile, foe)
                   && !AISpellcastingStrategist.IsWastedOnSwarm(null, burning, swarm),
                "The AI's target test: Magic Missile is wasted on the swarm only, Burning Hands is not");
            Assert(TargetNumbers.SwarmImmuneTo(null, missile, swarm) && !TargetNumbers.SwarmImmuneTo(null, burning, swarm),
                "TargetNumbers.SwarmImmuneTo reads the swarm rule");
            var all = new List<CharacterController> { caster, swarm, foe };
            CharacterController valued = SpellValue.FoeFor(missile, caster, swarm, all, null, out string noFoe);
            Assert(valued == foe && noFoe == null, "A single-target spell aimed at a swarm is valued against the nearest foe it can affect",
                valued != null ? valued.Stats.CharacterName : "null");
            CharacterController onlySwarm = SpellValue.FoeFor(missile, caster, swarm, new List<CharacterController> { caster, swarm }, null, out string noFoe2);
            Assert(onlySwarm == null && !string.IsNullOrEmpty(noFoe2), "With only a swarm to hit, a single-target spell is worth nothing", noFoe2);
            CharacterController areaFoe = SpellValue.FoeFor(burning, caster, swarm, all, null, out string noFoe3);
            Assert(areaFoe == swarm && noFoe3 == null, "An area spell is still valued against the swarm");

            // The cast core: an AI-path Magic Missile at the swarm.
            int swarmHp = swarm.Stats.CurrentHP;
            var events = new List<string>();
            SpellCastRequest aiReq = BeginRequest(sc, caster, swarm, SpellNames.MAGIC_MISSILE, out SpellSlot aiSlot, ai: true);
            bool cast = gm.RunCastSync(aiReq, out CastOutcome aiOutcome, stage => events.Add(stage.ToString()));
            Assert(cast && aiOutcome != null && aiOutcome.Kind == CastOutcomeKind.Failed && aiOutcome.At == CastStage.SwarmImmunity
                   && aiOutcome.Reason == GameManager.ReasonSwarmImmune && aiOutcome.WasCast,
                "AI: Magic Missile at a swarm fails at the SwarmImmunity stage and counts as cast", "" + aiOutcome);
            Assert(events.Contains("Globe") && events.Contains("SwarmImmunity") && !events.Contains("Resolve")
                   && events.IndexOf("Globe") < events.IndexOf("SwarmImmunity"),
                "AI: the SwarmImmunity stage runs after Globe and the spell never resolves", string.Join(",", events));
            Assert(aiSlot.IsUsed && caster.Actions.StandardActionUsed, "AI: the slot and the standard action are spent (MM p.316: no effect)");
            Assert(swarm.Stats.CurrentHP == swarmHp, "AI: the swarm takes no damage", swarmHp + " -> " + swarm.Stats.CurrentHP);
            Assert(gm.Harness_OpenCastCount == 0, "AI: the cast is ended");
            Assert(gm.Harness_LastCombatLog != null && gm.Harness_LastCombatLog.Contains("swarm is immune"),
                "AI: the log says the swarm is immune", gm.Harness_LastCombatLog);
            sc.SpellSlots.Remove(aiSlot);

            // The same cast on the UI path.
            var uiEvents = new List<string>();
            var decider = new ProceedDecider();
            SpellCastRequest uiReq = BeginRequest(sc, caster, swarm, SpellNames.MAGIC_MISSILE, out SpellSlot uiSlot, ai: false);
            uiReq.Decider = decider;
            CastContext ctx = gm.BeginCast(uiReq);
            ctx.StageObserver = stage => uiEvents.Add(stage.ToString());
            CastOutcome uiOutcome = null;
            gm.ExecuteCast(ctx, o => uiOutcome = o);
            Assert(uiOutcome != null && uiOutcome.Kind == CastOutcomeKind.Failed && uiOutcome.At == CastStage.SwarmImmunity
                   && uiOutcome.Reason == GameManager.ReasonSwarmImmune && decider.Finishes == 1,
                "UI: Magic Missile at a swarm fails at the SwarmImmunity stage, the same rule as the AI's", "" + uiOutcome);
            Assert(uiEvents.Contains("SwarmImmunity") && !uiEvents.Contains("Resolve"), "UI: the spell never resolves", string.Join(",", uiEvents));
            Assert(uiSlot.IsUsed && caster.Actions.StandardActionUsed && swarm.Stats.CurrentHP == swarmHp,
                "UI: the slot and the action are spent and the swarm takes no damage");
            Assert(ctx.Ended && gm.Harness_OpenCastCount == 0, "UI: the cast is ended");
            sc.SpellSlots.Remove(uiSlot);

            // A creature that is not a swarm: the stage passes the cast on to Resolve.
            int foeHp = foe.Stats.CurrentHP;
            var foeEvents = new List<string>();
            SpellCastRequest foeReq = BeginRequest(sc, caster, foe, SpellNames.MAGIC_MISSILE, out SpellSlot foeSlot, ai: true);
            bool foeCast = gm.RunCastSync(foeReq, out CastOutcome foeOutcome, stage => foeEvents.Add(stage.ToString()));
            Assert(foeCast && foeOutcome != null && foeOutcome.Kind == CastOutcomeKind.Resolved && foeOutcome.At == CastStage.CombatEnd,
                "Magic Missile at a creature that is not a swarm resolves", "" + foeOutcome);
            Assert(foeEvents.Contains("SwarmImmunity") && foeEvents.Contains("Resolve")
                   && foeEvents.IndexOf("SwarmImmunity") < foeEvents.IndexOf("Resolve"),
                "The SwarmImmunity stage runs before Resolve on every single-target cast", string.Join(",", foeEvents));
            Assert(foe.Stats.CurrentHP < foeHp, "Magic Missile damages the creature that is not a swarm", foeHp + " -> " + foe.Stats.CurrentHP);
            sc.SpellSlots.Remove(foeSlot);

            TestTouchAtSwarm(gm, caster, sc, swarm);
        }
        finally
        {
            if (gm.Harness_OpenCastCount > 0)
                gm.Harness_EndAllCasts("SwarmImmunityStageTests cleanup");
            if (caster != null)
                Object.DestroyImmediate(caster.gameObject);
            if (swarm != null)
                Object.DestroyImmediate(swarm.gameObject);
            if (foe != null)
                Object.DestroyImmediate(foe.gameObject);
        }
    }

    /// <summary>
    /// A melee touch spell and a held charge's delivery at a swarm (R10 with PHB p.141; delegated RAW reading 2026-11-30, as
    /// the globe's): the touch is rolled; a landed touch discharges the spell with no effect, a missed one holds (a fresh
    /// cast) or keeps (a delivery) the charge. The swarm takes no damage either way.
    /// </summary>
    private static void TestTouchAtSwarm(GameManager gm, CharacterController caster, SpellcastingComponent sc, CharacterController swarm)
    {
        int swarmHp = swarm.Stats.CurrentHP;
        sc.ClearHeldTouchCharge("SwarmImmunityStageTests setup");

        // A fresh Inflict Light Wounds at the swarm (the AI path).
        var events = new List<string>();
        SpellCastRequest req = BeginRequest(sc, caster, swarm, SpellNames.INFLICT_LIGHT_WOUNDS, out SpellSlot slot, ai: true);
        bool cast = gm.RunCastSync(req, out CastOutcome outcome, stage => events.Add(stage.ToString()));
        SpellResult result = outcome != null ? outcome.Result : null;
        Assert(cast && outcome != null && outcome.WasCast && events.Contains("SwarmImmunity") && events.Contains("Resolve")
               && events.IndexOf("SwarmImmunity") < events.IndexOf("Resolve"),
            "A touch spell at a swarm goes on from the SwarmImmunity stage to Resolve: the touch is rolled", outcome + " " + string.Join(",", events));
        Assert(swarm.Stats.CurrentHP == swarmHp, "The touch spell deals the swarm nothing", swarmHp + " -> " + swarm.Stats.CurrentHP);
        Assert(slot.IsUsed, "The touch spell's slot is spent");
        if (result != null && result.AttackHit)
            Assert(result.BlockedBySwarmImmunity && !result.Success && !sc.HasHeldTouchCharge,
                "A landed touch on a swarm discharges the spell with no effect (MM p.316)", result.NoEffectReason);
        else
            Assert(result != null && !result.BlockedBySwarmImmunity && sc.HasHeldTouchCharge,
                "A missed touch on a swarm holds the charge (PHB p.141)", result != null ? "hit " + result.AttackHit : "no result");
        sc.SpellSlots.Remove(slot);

        // A held charge delivered to the swarm.
        sc.ClearHeldTouchCharge("SwarmImmunityStageTests delivery setup");
        SpellData inflict = SpellDatabase.GetSpell(SpellNames.INFLICT_LIGHT_WOUNDS).Clone();
        inflict.HasMaterialComponent = false;
        inflict.HasFocusComponent = false;
        sc.SetHeldTouchCharge(inflict, null);
        caster.Actions.Reset();
        SpellCastRequest delivery = SpellCastRequest.ForAIHeldChargeDelivery(caster, swarm);
        Assert(delivery != null && delivery.Source.Kind == CastSourceKind.HeldChargeDelivery, "The held charge can be delivered");
        if (delivery == null)
            return;
        var deliveryEvents = new List<string>();
        gm.RunCastSync(delivery, out CastOutcome deliveryOutcome, stage => deliveryEvents.Add(stage.ToString()));
        SpellResult deliveryResult = deliveryOutcome != null ? deliveryOutcome.Result : null;
        Assert(deliveryEvents.Contains("SwarmImmunity") && deliveryEvents.Contains("Resolve"),
            "A held charge's delivery at a swarm rolls its touch", deliveryOutcome + " " + string.Join(",", deliveryEvents));
        Assert(swarm.Stats.CurrentHP == swarmHp, "The delivered charge deals the swarm nothing", swarmHp + " -> " + swarm.Stats.CurrentHP);
        if (deliveryResult != null && deliveryResult.AttackHit)
            Assert(deliveryResult.BlockedBySwarmImmunity && !sc.HasHeldTouchCharge,
                "A delivery that lands on a swarm discharges the held charge with no effect (it is not kept for good)", deliveryResult.NoEffectReason);
        else
            Assert(deliveryResult != null && sc.HasHeldTouchCharge,
                "A delivery that misses the swarm keeps the held charge (PHB p.141)", deliveryResult != null ? "hit " + deliveryResult.AttackHit : "no result");
        sc.ClearHeldTouchCharge("SwarmImmunityStageTests cleanup");
        if (gm.Harness_OpenCastCount > 0)
            gm.Harness_EndAllCasts("SwarmImmunityStageTests touch cleanup");
    }

    /// <summary>A request for <paramref name="spellId"/> with a fresh slot and the caster's actions reset (AI or UI path).</summary>
    private static SpellCastRequest BeginRequest(SpellcastingComponent sc, CharacterController caster, CharacterController target,
        string spellId, out SpellSlot slot, bool ai)
    {
        SpellData template = SpellDatabase.GetSpell(spellId);
        slot = new SpellSlot(template.SpellLevel, template.Clone(), false, "Wizard");
        sc.SpellSlots.Add(slot);
        caster.Actions.Reset();
        SpellCastRequest req;
        if (ai)
        {
            req = SpellCastRequest.ForAI(caster, target, template);
        }
        else
        {
            req = SpellCastRequest.ForUi(caster, template, null, new CastSource());
            req.Aim.Target = target;
        }
        req.Spell.HasMaterialComponent = false; // the request's own clone: the test wizard carries no pouch
        req.Spell.HasFocusComponent = false;
        return req;
    }

    // ── A cure potion and its drinker (R11, Play mode) ──────────────────

    private static void TestCurePotionOnUndeadAndConstruct(GameManager gm)
    {
        if (gm.Harness_OpenCastCount != 0)
        {
            Debug.Log("  SKIP: the potions (a cast is open in this Play session)");
            return;
        }

        CharacterController zombie = Spawn(gm, "zombie_shambler");
        if (zombie != null)
        {
            try
            {
                Assert(SpellDiceRules.IsUndead(zombie.Stats), "The zombie is undead");
                zombie.Stats.CurrentHP = zombie.Stats.MaxHP;
                int before = zombie.Stats.CurrentHP;
                int index = AddPotion(zombie);
                bool used = index >= 0 && gm.TryUseConsumableFromInventory(zombie, index, out string feedback);
                int lost = before - zombie.Stats.CurrentHP;
                Assert(used, "An undead can drink a cure potion");
                Assert(lost >= 1 && lost <= 9, "A potion of Cure Light Wounds (1d8+1) harms the undead drinker, half on a Will save (PHB p.215)",
                    $"lost {lost} ({before} -> {zombie.Stats.CurrentHP})");

                // A HealHP potion with no spell (as the Potion of Greater Healing, 4d4+4) takes the same rule.
                zombie.Stats.CurrentHP = zombie.Stats.MaxHP;
                int beforeHealHp = zombie.Stats.CurrentHP;
                int healHpIndex = AddHealHpPotion(zombie);
                bool usedHealHp = healHpIndex >= 0 && gm.TryUseConsumableFromInventory(zombie, healHpIndex, out string healHpFeedback);
                int lostHealHp = beforeHealHp - zombie.Stats.CurrentHP;
                Assert(usedHealHp && lostHealHp >= 4 && lostHealHp <= 20,
                    "A HealHP healing potion (4d4+4) harms the undead drinker too, half on a Will save", $"lost {lostHealHp}");
            }
            finally
            {
                Cleanup(gm, zombie);
            }
        }

        CharacterController construct = Spawn(gm, "ogre");
        if (construct != null)
        {
            try
            {
                construct.Stats.CreatureType = "Construct"; // the spawned creature's own stats, not the template
                construct.Stats.CurrentHP = Mathf.Max(1, construct.Stats.MaxHP - 5);
                int before = construct.Stats.CurrentHP;
                int index = AddPotion(construct);
                bool used = index >= 0 && gm.TryUseConsumableFromInventory(construct, index, out string feedback);
                Assert(used && construct.Stats.CurrentHP == before, "A cure potion does nothing to a construct (PHB p.215)",
                    $"{before} -> {construct.Stats.CurrentHP}");
                int healHpIndex = AddHealHpPotion(construct);
                bool usedHealHp = healHpIndex >= 0 && gm.TryUseConsumableFromInventory(construct, healHpIndex, out string healHpFeedback);
                Assert(usedHealHp && construct.Stats.CurrentHP == before, "A HealHP healing potion does nothing to a construct",
                    $"{before} -> {construct.Stats.CurrentHP}");
            }
            finally
            {
                Cleanup(gm, construct);
            }
        }
    }

    /// <summary>
    /// A charmed creature holding a cure potion next to an undead charmer gives it none (R11): the potion would harm it
    /// (CharmedBehaviorController.AdministerHealingPotion, reached by reflection).
    /// </summary>
    private static void TestCharmedPotionRefusesUndeadCharmer(GameManager gm)
    {
        System.Reflection.MethodInfo administer = typeof(CharmedBehaviorController).GetMethod("AdministerHealingPotion",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        Assert(administer != null, "CharmedBehaviorController.AdministerHealingPotion exists (reflection)");
        if (administer == null)
            return;
        CharacterController charmed = Spawn(gm, "ogre");
        CharacterController charmer = Spawn(gm, "zombie_shambler");
        try
        {
            if (charmed == null || charmer == null)
                return;
            int index = AddPotion(charmed);
            bool? answer = null;
            var routine = administer.Invoke(null, new object[] { gm, charmed, charmer, new Action<bool>(b => answer = b) }) as System.Collections.IEnumerator;
            bool more = routine != null && routine.MoveNext();
            global::Inventory inv = charmed.InventoryComp != null ? charmed.InventoryComp.CharacterInventory : null;
            Assert(!more && answer == false && index >= 0 && inv != null && inv.GeneralSlots[index] != null,
                "A charmed creature gives no cure potion to an undead charmer (PHB p.215)", $"more {more} answer {answer}");
            Assert(administer.Invoke(null, new object[] { gm, charmed, null, new Action<bool>(b => answer = b) }) is System.Collections.IEnumerator noCharmer
                   && !noCharmer.MoveNext(),
                "No charmer, no potion (the null test comes first)");
        }
        finally
        {
            Cleanup(gm, charmed);
            Cleanup(gm, charmer);
        }
    }

    /// <summary>A HealHP potion with no spell, as ItemDatabase's Potion of Greater Healing (4d4+4, spell level 2).</summary>
    private static int AddHealHpPotion(CharacterController drinker)
    {
        global::Inventory inv = drinker.InventoryComp != null ? drinker.InventoryComp.CharacterInventory : null;
        if (inv == null)
            return -1;
        var potion = new ItemData
        {
            Id = "swarm_test_healhp_potion",
            Name = "Test Potion of Healing",
            Type = ItemType.Consumable,
            Slot = EquipSlot.None,
            ConsumableEffect = ConsumableEffectType.HealHP,
            HealDiceCount = 4,
            HealDiceSides = 4,
            HealBonus = 4,
            IsPotion = true,
            PotionSpellLevel = 2,
            StackCount = 1
        };
        inv.AddItem(potion);
        for (int i = 0; i < inv.GeneralSlots.Length; i++)
            if (ReferenceEquals(inv.GeneralSlots[i], potion))
                return i;
        return -1;
    }

    private static int AddPotion(CharacterController drinker)
    {
        global::Inventory inv = drinker.InventoryComp != null ? drinker.InventoryComp.CharacterInventory : null;
        Assert(inv != null, drinker.Stats.CharacterName + " has an inventory");
        if (inv == null)
            return -1;
        ItemData potion = ItemDatabase.CloneItem(ItemID.PotionCureLightWounds);
        // The store potion carries its spell (RegisterSpellPotion), so it resolves through TryApplySpellConsumableEffect's
        // Healing branch; a HealHP item takes the same ApplyPositiveEnergyToDrinker rule.
        Assert(potion != null && potion.IsConsumable && potion.ConsumableSpellName == "Cure Light Wounds",
            "A potion of Cure Light Wounds is a consumable carrying its spell", potion != null ? potion.ConsumableEffect + " " + potion.ConsumableSpellName : "null");
        if (potion == null)
            return -1;
        inv.AddItem(potion);
        for (int i = 0; i < inv.GeneralSlots.Length; i++)
            if (inv.GeneralSlots[i] != null && inv.GeneralSlots[i].Id == potion.Id)
                return i;
        return -1;
    }

    private static CharacterController Spawn(GameManager gm, string npcId)
    {
        NPCDefinition template = NPCDatabase.Get(npcId);
        Assert(template != null, npcId + " exists in NPCDatabase");
        if (template == null)
            return null;
        var go = new GameObject("SwarmImmunityTest_" + npcId);
        CharacterController cc = go.AddComponent<CharacterController>();
        gm.InitializeNPCFromDefinition(cc, template.Clone(), new Vector2Int(-64, -64), null, null);
        return cc;
    }

    private static void Cleanup(GameManager gm, CharacterController cc)
    {
        if (cc == null)
            return;
        if (gm != null && gm.Grid != null)
            gm.Grid.ClearCreatureOccupancy(cc);
        Object.DestroyImmediate(cc.gameObject);
    }

    // ── Helpers ─────────────────────────────────────────────────────────

    /// <summary>The stats the swarm rules read, from <paramref name="npcId"/>'s template (never changed).</summary>
    private static CharacterStats SwarmStats(string npcId)
    {
        NPCDefinition def = NPCDatabase.Get(npcId);
        CharacterStats stats = TestHelpers.CreateStats(name: npcId, level: def != null ? Mathf.Max(1, def.HitDice) : 1,
            intelligence: def != null ? def.INT : 0);
        if (def == null)
        {
            Assert(false, npcId + " exists in NPCDatabase");
            return stats;
        }
        stats.HitDice = def.HitDice;
        stats.CreatureType = def.CreatureType;
        stats.IsSwarm = def.IsSwarm;
        stats.CreatureTags = def.CreatureTags != null ? new List<string>(def.CreatureTags) : new List<string>();
        stats.ApplyMindlessTrait(def.IsMindless);
        stats.CurrentHP = stats.MaxHP;
        return stats;
    }
}
}
#endif
