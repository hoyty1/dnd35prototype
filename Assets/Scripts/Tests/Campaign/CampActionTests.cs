#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Tests.Campaign
{
/// <summary>
/// One action outside a fight (GameManager.RunOutOfFight, CampCastDecider, SpellCampRules, CampTasks; gameplay loop step 30): it
/// runs through the catalog and the cast core, spends what it spends in a fight, takes its rounds off the campaign's clock and puts
/// everybody back; a refused one costs nothing, one that does not fit in the time left is refused; whoever could take no turn in a
/// fight takes no action here; long tasks run side by side, and a long casting that cannot be ended loses its spell; an
/// NPC gets the same as a member. A sweep casts every spell a screen would offer once. Play only: the party list holds the suite's
/// own heroes, on the start squares three apart, while it runs.
/// </summary>
public static class CampActionTests
{
    private const int Minute = SpellDurationRules.RoundsPerMinute;

    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== CAMP ACTION TESTS (gameplay loop step 30) ==========");

        TestCatalog();
        TestOffers();
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null)
        {
            Assert(false, "Camp action tests need Play mode with a scene GameManager and grid");
        }
        else
        {
            Random.State dice = Random.state;
            try
            {
                TestCureAFriend(gm);
                TestConversion(gm);
                TestPotions(gm);
                TestScrollForAFriend(gm);
                TestWandForAFriend(gm);
                TestWandsThatRemove(gm);
                TestWandWithoutSpellcasting(gm);
                TestPartyArea(gm);
                TestRoomToGrow(gm);
                TestCastingTime(gm);
                TestRefusalsCostNothing(gm);
                TestTimeLeft(gm);
                TestTasksSideBySide(gm);
                TestUnableToAct(gm);
                TestLostCasting(gm);
                TestOneActionARound(gm);
                TestInvisibleHelper(gm);
                TestHands(gm);
                TestStrain(gm);
                TestAnNpc(gm);
                TestEveryOfferedSpell(gm);
            }
            finally
            {
                Random.state = dice;
            }
        }

        Debug.Log($"========== RESULTS: {_passed} passed, {_failed} failed ==========");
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

    // ── Helpers ─────────────────────────────────────────────────────────

    private static CharacterController Make(string name, string characterClass, int level, CharacterTeam team = CharacterTeam.Player)
    {
        TestHelpers.EnsureCoreDatabasesInitialized();
        var go = new GameObject("CampAction_" + name);
        go.AddComponent<SpriteRenderer>();
        CharacterController c = go.AddComponent<CharacterController>();
        CharacterStats stats = TestHelpers.CreateStats(name, level, characterClass, str: 14, dex: 12, con: 14, wis: 18, intelligence: 18, cha: 18, bab: 2);
        stats.EnsureMulticlassDataInitialized();
        stats.CharacterAlignment = Alignment.NeutralGood;
        c.Init(stats, new Vector2Int(-1, -1), null, null);
        c.SetTeam(team);
        go.AddComponent<InventoryComponent>().Init(stats);
        if (stats.IsSpellcaster)
            go.AddComponent<SpellcastingComponent>().Init(stats);
        (c.StatusEffectManager ?? go.AddComponent<StatusEffectManager>()).Init(stats);
        foreach (string id in new[] { ItemIDs.COMPONENT_SPELL_POUCH, ItemIDs.HOLY_SYMBOL_WOODEN })
            Give(c, id);
        return c;
    }

    /// <summary>Runs <paramref name="test"/> with the heroes as the whole party and its members, on their start squares, at 7:00 of a skirmish.</summary>
    internal static void With(GameManager gm, Action<CharacterController[]> test, params (string Class, int Level)[] heroes)
        => gm.Harness_KeepSession(() =>
        {
            CharacterController[] party = heroes.Select((h, i) => Make(h.Class + i, h.Class, h.Level)).ToArray();
            AftermathSplitTests.WithParty(gm, party, () =>
            {
                gm.Campaign.Members.Clear();
                gm.Campaign.StartClockOver();
                gm.PartyGold = 10000;
                for (int i = 0; i < party.Length; i++)
                {
                    AftermathSplitTests.Put(gm, party[i], 3, 6 + 3 * i);
                    gm.Campaign.Join(party[i].Stats.CharacterName, i, party[i]);
                }
                test(party);
            });
        });

    internal static ItemData Give(CharacterController c, string id)
    {
        Scenarios.CastPipelineScenarios.GiveItem(c, id);
        return c.InventoryComp.CharacterInventory.GeneralSlots.Last(i => i != null && i.Id == id);
    }

    internal static int IndexOf(CharacterController c, ItemData item) => Array.IndexOf(c.InventoryComp.CharacterInventory.GeneralSlots, item);

    /// <summary>Every slot of the spell's level that is no domain slot holds it, ready.</summary>
    internal static SpellData Prepare(CharacterController c, string spellId)
    {
        SpellData spell = AftermathSplitTests.Spell(spellId);
        int level = c.Spellcasting.GetCastingSpellLevel(spell);
        foreach (SpellSlot slot in c.Spellcasting.SpellSlots.Where(s => s != null && s.Level == level && !s.IsDomainSlot))
            slot.PreparedSpell = AftermathSplitTests.Spell(spellId);
        c.Spellcasting.SyncPreparedSpellsFromSlots();
        return spell;
    }

    internal static int SlotsLeft(CharacterController c) => c.Spellcasting.SpellSlots.Count(s => s != null && !s.IsUsed);

    private static ActionContext Cast(CharacterController caster, CharacterController target, SpellData spell)
    {
        ActionContext ctx = ActionContext.For(ActionIds.CastSpell, caster, ActorSource.AI, target);
        ctx.Spell = spell;
        return ctx;
    }

    private static ActionContext Use(CharacterController user, ItemData item, CharacterController target = null)
    {
        ActionContext ctx = ActionContext.For(ActionIds.UseItem, user, ActorSource.AI, target);
        ctx.Item = item;
        ctx.InventoryIndex = IndexOf(user, item);
        return ctx;
    }

    private static string Of(OutOfFightAction a) => $"{a.RoundsTaken} rounds, {a.Refusal ?? "done"}, {a.Outcome}";

    private static string Squares(params CharacterController[] who) => string.Join(" ", who.Select(c => c.GridPosition.ToString()));

    /// <summary>Runs <paramref name="act"/>; as soon as any time has passed in it, <paramref name="meanwhile"/> happens, once.</summary>
    private static void WhileTimePasses(GameManager gm, Action meanwhile, Action act)
    {
        void Once(long rounds, TimeReason reason)
        {
            gm.Campaign.Clock.Advanced -= Once;
            meanwhile();
        }
        gm.Campaign.Clock.Advanced += Once;
        try
        {
            act();
        }
        finally
        {
            gm.Campaign.Clock.Advanced -= Once;
        }
    }

    /// <summary>A break in campaign mode with <paramref name="rounds"/> left.</summary>
    internal static void BreakWith(GameManager gm, long rounds)
    {
        gm.Campaign.Mode = SessionMode.Campaign;
        gm.Campaign.NextDay = new FightDay { Fights = new List<HeldEncounter> { new HeldEncounter() }, NextFightAt = gm.Campaign.Clock.Now + rounds };
        gm.Campaign.Stage = LoopStage.Break;
    }

    // ── What can be done ────────────────────────────────────────────────

    private static void TestCatalog()
    {
        string[] allowed = { ActionIds.FirstAid, ActionIds.CastSpell, ActionIds.UseItem, ActionIds.LayOnHands, ActionIds.WildShape, ActionIds.DomainPower, ActionIds.DonArmor };
        string got = string.Join(", ", ActionCatalog.All.Where(d => d.OutOfFight != null).Select(d => d.Id));
        Assert(got == string.Join(", ", allowed), "Only magic, items, first aid, the powers that heal or protect and a change of armor can be used outside a fight", got);
        Func<ActionContext, bool> power = ActionCatalog.Get(ActionIds.DomainPower).OutOfFight;
        string[] domains = { "Strength", "Destruction", "Death", "Travel", "Plant", "Luck", "Air", "Earth", "Fire", "Water", "Sun" };
        got = string.Join(", ", domains.Where(d => power(new ActionContext { Variant = d })));
        Assert(got == "Travel", "Of the domain powers the one that protects", got);
    }

    private static void TestOffers()
    {
        TestHelpers.EnsureCoreDatabasesInitialized();
        foreach (string id in new[]
                 {
                     SpellNames.CURE_LIGHT_WOUNDS, SpellNames.MAGE_ARMOR, SpellNames.SHIELD, SpellNames.BLESS, SpellNames.PRAYER, SpellNames.INVISIBILITY, SpellNames.REMOVE_DISEASE,
                     SpellNames.REMOVE_CURSE, SpellNames.RESTORATION, SpellNames.BREAK_ENCHANTMENT, SpellNames.RESIST_ENERGY, SpellNames.MAGIC_WEAPON, SpellNames.TRUE_SEEING,
                 })
            Assert(SpellCampRules.IsUseful(SpellDatabase.GetSpell(id)), id + " is offered between fights", SpellCampRules.WhyNotOffered(SpellDatabase.GetSpell(id)));
        foreach (string id in new[]
                 {
                     SpellNames.FIREBALL, SpellNames.MAGIC_MISSILE, SpellNames.HOLD_PERSON, SpellNames.BANE, SpellNames.SUMMON_MONSTER_1, SpellNames.WALL_OF_FIRE, SpellNames.OBSCURING_MIST,
                     SpellNames.DARKNESS, SpellNames.DETECT_EVIL, SpellNames.TRUE_STRIKE, SpellNames.DIMENSION_DOOR, SpellNames.IMBUE_WITH_SPELL_ABILITY, SpellNames.LESSER_RESTORATION,
                     SpellNames.PASSWALL, SpellNames.LESSER_GLOBE_OF_INVULNERABILITY, SpellNames.RESURRECTION,
                 })
            Assert(!string.IsNullOrEmpty(SpellCampRules.WhyNotOffered(SpellDatabase.GetSpell(id))), id + " is not, with a reason");
        SpellData minute = SpellDatabase.GetSpell(SpellNames.BREAK_ENCHANTMENT);
        Assert(SpellDatabase.GetSpell(SpellNames.RESURRECTION).CastingTimeRounds == 100, "Resurrection takes ten minutes (PHB p.272)");
        Assert(minute.CastingTimeRounds == 10 && minute.Clone().CastingTimeRounds == 10 && SpellDatabase.GetSpell(SpellNames.RESTORATION).CastingTimeRounds == 3
            && SpellDatabase.GetSpell(SpellNames.CURE_LIGHT_WOUNDS).CastingTimeRounds == 0, "Break Enchantment takes a minute, Restoration three rounds (PHB p.207, p.272), a clone the same");
    }

    // ── Casting ─────────────────────────────────────────────────────────

    private static void TestCureAFriend(GameManager gm)
        => With(gm, party =>
        {
            CharacterController cleric = party[0], fighter = party[1];
            SpellData cure = Prepare(cleric, SpellNames.CURE_LIGHT_WOUNDS);
            fighter.Stats.CurrentHP = 3;
            cleric.CommitStandardAction(); // the last fight's last turn
            string squares = Squares(cleric, fighter);
            int slots = SlotsLeft(cleric);
            GameManager.TurnPhase phase = gm.CurrentPhase;

            OutOfFightAction done = gm.RunOutOfFight(Cast(cleric, fighter, cure));
            Assert(done.Refusal == null && fighter.Stats.CurrentHP >= 9 && fighter.Stats.CurrentHP <= 16, "A cleric cures a friend three squares away (1d8+5)", Of(done) + ", " + fighter.Stats.CurrentHP + " hp");
            Assert(SlotsLeft(cleric) == slots - 1 && done.RoundsTaken == 1 && gm.Campaign.Clock.Now == 1, "It costs a slot and a round", $"{slots} -> {SlotsLeft(cleric)} slots, clock {gm.Campaign.Clock.Now}");
            Assert(Squares(cleric, fighter) == squares && gm.Grid.GetCell(cleric.GridPosition).ContainsOccupant(cleric), "Everybody stands where he stood", Squares(cleric, fighter));
            // In a whole pass the suites before this one have had foes on the field.
            Assert(gm.CurrentPhase == phase && !gm.WaitingForLootCollection && gm.Harness_OpenCastCount == 0, "No fight ends by it, and no cast stays open", gm.CurrentPhase.ToString());

            // A spell of a minute per level has its casting round behind it, as at the caster's next turn in a fight.
            gm.RunOutOfFight(Cast(cleric, fighter, Prepare(cleric, SpellNames.SHIELD_OF_FAITH)));
            Assert(fighter.StatusEffectManager.GetRemainingRounds(SpellNames.SHIELD_OF_FAITH) == 5 * Minute - 1, "Shield of Faith runs with the clock", fighter.StatusEffectManager.GetRemainingRounds(SpellNames.SHIELD_OF_FAITH) + " rounds left");
        }, ("Cleric", 5), ("Fighter", 5));

    private static void TestConversion(GameManager gm)
        => With(gm, party =>
        {
            CharacterController cleric = party[0], fighter = party[1];
            cleric.Stats.SpontaneousCasting = SpontaneousCastingType.Cure;
            Prepare(cleric, SpellNames.BLESS);
            fighter.Stats.CurrentHP = 3;
            SpellData cure = AiConversionPlanner.Candidates(cleric, cleric.Spellcasting.GetCastablePreparedSpells()).FirstOrDefault(s => s.SpellId == SpellNames.CURE_LIGHT_WOUNDS);
            if (cure == null)
            {
                Assert(false, "The cleric can convert Bless into a cure");
                return;
            }
            int blesses = cleric.Spellcasting.CountAvailablePreparedSpell(AftermathSplitTests.Spell(SpellNames.BLESS));
            ActionContext ctx = ActionContext.For(ActionIds.CastSpell, cleric, ActorSource.AI, fighter);
            ctx.CoreRequest = SpellCastRequest.ForCamp(cleric, fighter, cure, null, SpellCastRequest.AiSourceFor(cleric, cure), null);
            OutOfFightAction done = gm.RunOutOfFight(ctx);
            int left = cleric.Spellcasting.CountAvailablePreparedSpell(AftermathSplitTests.Spell(SpellNames.BLESS));
            Assert(done.Refusal == null && fighter.Stats.CurrentHP > 3 && left == blesses - 1, "A conversion gives up the prepared spell (PHB p.32)", Of(done) + $", {blesses} -> {left}");
        }, ("Cleric", 5), ("Fighter", 5));

    private static void TestPartyArea(GameManager gm)
        => With(gm, party =>
        {
            OutOfFightAction done = gm.RunOutOfFight(Cast(party[0], null, Prepare(party[0], SpellNames.BLESS)));
            Assert(done.Refusal == null && party.All(c => c.StatusEffectManager.HasEffect(SpellNames.BLESS)), "Bless reaches the whole party on its start squares",
                Of(done) + ", " + string.Join(" ", party.Select(c => c.StatusEffectManager.HasEffect(SpellNames.BLESS))));
        }, ("Cleric", 5), ("Fighter", 5), ("Rogue", 5), ("Wizard", 5));

    private static void TestCastingTime(GameManager gm)
        => With(gm, party =>
        {
            CharacterController cleric = party[0], fighter = party[1];
            SpellData breaking = Prepare(cleric, SpellNames.BREAK_ENCHANTMENT);
            fighter.StatusEffectManager.AddEffect(AftermathSplitTests.Spell(SpellNames.HEROISM), "Hero", 5);
            int slots = SlotsLeft(cleric);
            OutOfFightAction done = gm.RunOutOfFight(Cast(cleric, fighter, breaking));
            Assert(done.Refusal == null && done.RoundsTaken == Minute && gm.Campaign.Clock.Now == Minute && SlotsLeft(cleric) == slots - 1, "A casting of a minute takes a minute", Of(done) + ", clock " + gm.Campaign.Clock.Now);

            // The spell begins when its casting is over (PHB p.174): none of its time is gone.
            SpellData slow = Prepare(cleric, SpellNames.SHIELD_OF_FAITH);
            slow.CastingTimeRounds = 4 * Minute;
            done = gm.RunOutOfFight(Cast(cleric, fighter, slow));
            Assert(done.RoundsTaken == 4 * Minute && fighter.StatusEffectManager.GetRemainingRounds(SpellNames.SHIELD_OF_FAITH) == 9 * Minute, "A long casting's effect begins at its end",
                Of(done) + ", " + fighter.StatusEffectManager.GetRemainingRounds(SpellNames.SHIELD_OF_FAITH) + " rounds left");
        }, ("Cleric", 9), ("Fighter", 5));

    // ── Items ───────────────────────────────────────────────────────────

    private static void TestPotions(GameManager gm)
        => With(gm, party =>
        {
            CharacterController fighter = party[0], rogue = party[1];
            ItemData potion = Give(fighter, ItemIDs.POTION_HEALING);
            fighter.Stats.CurrentHP = 5;
            bool used = gm.TryUseConsumableFromInventory(fighter, IndexOf(fighter, potion), out string feedback);
            Assert(used && fighter.Stats.CurrentHP > 5 && gm.Campaign.Clock.Now == 1 && IndexOf(fighter, potion) < 0, "A potion from the inventory costs a round: the hand to the pack and the drink", feedback + ", clock " + gm.Campaign.Clock.Now);

            potion = Give(fighter, ItemIDs.POTION_HEALING);
            OutOfFightAction refused = gm.RunOutOfFight(Use(fighter, potion, rogue));
            Assert(refused.Refusal != null && refused.RoundsTaken == 0 && IndexOf(fighter, potion) >= 0, "Nobody pours it into a friend who is awake", Of(refused));
            rogue.Stats.CurrentHP = -3;
            OutOfFightAction given = gm.RunOutOfFight(Use(fighter, potion, rogue));
            Assert(given.Refusal == null && given.RoundsTaken == 2 && gm.Campaign.Clock.Now == 3 && rogue.Stats.CurrentHP > -3 && IndexOf(fighter, potion) < 0,
                "For an unconscious friend it takes a full round after the one that gets it out (DMG p.229)", Of(given) + ", " + rogue.Stats.CurrentHP + " hp");
        }, ("Fighter", 5), ("Rogue", 5));

    /// <summary>A spell whose range reaches the friend is cast from where the caster stands, so that whoever grows has room.</summary>
    private static void TestRoomToGrow(GameManager gm)
        => With(gm, party =>
        {
            OutOfFightAction done = gm.RunOutOfFight(Cast(party[0], party[1], Prepare(party[0], SpellNames.MASS_ENLARGE_PERSON)));
            Assert(done.Refusal == null && done.RoundsTaken == 1 && party.All(c => c.GetVisualSquaresOccupied() == 2) && Squares(party) == "(3, 6) (3, 9)",
                "Mass Enlarge Person: caster and friend grow, each on his own square", Of(done) + ", " + string.Join(" ", party.Select(c => c.GetVisualSquaresOccupied())) + ", " + Squares(party));
        }, ("Wizard", 9), ("Fighter", 5));

    private static void TestScrollForAFriend(GameManager gm)
        => With(gm, party =>
        {
            CharacterController cleric = party[0], fighter = party[1];
            ItemData scroll = Give(cleric, ScrollFactory.GenerateScrollId(SpellNames.CURE_LIGHT_WOUNDS, "Divine"));
            cleric.Stats.CurrentHP = 5;
            fighter.Stats.CurrentHP = 5;
            int slots = SlotsLeft(cleric);
            OutOfFightAction done = gm.RunOutOfFight(Use(cleric, scroll, fighter));
            Assert(done.Refusal == null && fighter.Stats.CurrentHP > 5 && cleric.Stats.CurrentHP == 5, "A scroll read for a friend acts on the friend", Of(done) + $", reader {cleric.Stats.CurrentHP}, friend {fighter.Stats.CurrentHP}");
            Assert(done.RoundsTaken == 1 && IndexOf(cleric, scroll) < 0 && SlotsLeft(cleric) == slots, "It takes a round and the scroll, no slot", Of(done));

            scroll = Give(cleric, ScrollFactory.GenerateScrollId(SpellNames.BLESS, "Divine"));
            done = gm.RunOutOfFight(Use(cleric, scroll));
            Assert(done.Refusal == null && fighter.StatusEffectManager.HasEffect(SpellNames.BLESS), "A scroll of an area reaches the party", Of(done));

            scroll = Give(cleric, ScrollFactory.GenerateScrollId(SpellNames.RESIST_ENERGY, "Divine"));
            long before = gm.Campaign.Clock.Now;
            done = gm.RunOutOfFight(Use(cleric, scroll, fighter));
            Assert(done.Refusal != null && done.Refusal.Contains("energy type") && gm.Campaign.Clock.Now == before && !cleric.IsHoldingRetrievedItem(scroll), "A scroll whose choice is not made stays in the pack", Of(done));
            done = gm.RunOutOfFight(Use(cleric, scroll, fighter), new CastChoices { Energy = ResistEnergyType.Cold });
            Assert(done.Refusal == null && fighter.Stats.ActiveResistEnergyEffects.Any(e => e.EnergyType == ResistEnergyType.Cold), "With the choice it is read", Of(done));
        }, ("Cleric", 9), ("Fighter", 5));

    private static void TestWandForAFriend(GameManager gm)
        => With(gm, party =>
        {
            CharacterController cleric = party[0], fighter = party[1];
            ItemData wand = Give(cleric, WandFactory.GenerateWandId(SpellNames.CURE_LIGHT_WOUNDS));
            cleric.Stats.CurrentHP = fighter.Stats.CurrentHP = 5;
            int charges = wand.CurrentCharges;
            OutOfFightAction done = gm.RunOutOfFight(Use(cleric, wand, fighter));
            Assert(done.Refusal == null && done.RoundsTaken == 1 && wand.CurrentCharges == charges - 1 && wand.Wand.CurrentCharges == charges - 1 && cleric.Stats.CurrentHP == 5
                && fighter.Stats.CurrentHP >= 7 && fighter.Stats.CurrentHP <= 14, "A store wand of Cure Light Wounds heals the friend it is meant for, 1d8+1 (ITM-442)",
                Of(done) + $", cleric {cleric.Stats.CurrentHP}, fighter {fighter.Stats.CurrentHP}, {wand.CurrentCharges} charges");
            done = gm.RunOutOfFight(Use(cleric, wand));
            Assert(done.Refusal == null && wand.CurrentCharges == charges - 2 && cleric.Stats.CurrentHP > 5, "With no friend named he uses it on himself", Of(done));
            Assert(cleric.RetrievedItem == null, "The wand is stowed again: the next fight does not begin with it in hand (D7)");
        }, ("Cleric", 5), ("Fighter", 5));

    /// <summary>The store wands of spells that take something away do so. Those of Remove Disease and Restoration did nothing (ITM-445).</summary>
    private static void TestWandsThatRemove(GameManager gm)
        => With(gm, party =>
        {
            CharacterController cleric = party[0], fighter = party[1];
            void Works(string spellId, int rounds, Action harm, Func<bool> harmed)
            {
                harm();
                bool before = harmed();
                ItemData wand = Give(cleric, WandFactory.GenerateWandId(spellId));
                int charges = wand.CurrentCharges;
                OutOfFightAction done = gm.RunOutOfFight(Use(cleric, wand, fighter));
                Assert(before && !harmed() && done.Refusal == null && done.RoundsTaken == rounds && wand.CurrentCharges == charges - 1, "A store wand works on a friend: " + spellId,
                    $"{Of(done)}, harmed {before} -> {harmed()}, {wand.CurrentCharges} charges");
            }
            Works(SpellNames.REMOVE_BLINDNESS_DEAFNESS, 1, () => fighter.ApplyCondition(CombatConditionType.Blinded, -1, "Blindness"), () => fighter.HasCondition(CombatConditionType.Blinded));
            // The game asks a caster level check against an ordinary disease, which the book does not (SPL-264; PHB p.271): here one
            // that every roll beats.
            Works(SpellNames.REMOVE_DISEASE, 1, () => fighter.ActiveDiseases.Add(new ActiveDisease(new DiseaseData { Name = "Test Fever", FortitudeDC = 6, IncubationPeriod = "1d3" })),
                () => fighter.ActiveDiseases.Count > 0);
            Works(SpellNames.REMOVE_CURSE, 1, () => AftermathSplitTests.Curse(gm, cleric, fighter, 0, 0), () => fighter.Stats.GetCursePenalty(AbilityType.STR) > 0);
            // Three rounds of casting (PHB p.272, DMG p.245) after the one that draws the wand.
            Works(SpellNames.RESTORATION, 4, () => fighter.ApplyAbilityDamage(AbilityType.STR, 3, "Test"), () => fighter.Stats.GetAbilityDamage(AbilityType.STR) > 0);
        }, ("Cleric", 9), ("Fighter", 5));

    /// <summary>Use Magic Device is all a character without spellcasting needs (PHB p.85-86; ITM-541).</summary>
    private static void TestWandWithoutSpellcasting(GameManager gm)
        => With(gm, party =>
        {
            CharacterController rogue = party[0], fighter = party[1];
            rogue.Stats.Skills["Use Magic Device"] = new Skill("Use Magic Device", AbilityType.CHA, isClassSkill: true) { Ranks = 30 }; // enough on any roll
            ItemData wand = Give(rogue, WandFactory.GenerateWandId(SpellNames.CURE_LIGHT_WOUNDS));
            ItemData scroll = Give(rogue, ScrollFactory.GenerateScrollId(SpellNames.CURE_MODERATE_WOUNDS, "Divine"));
            foreach (ItemData item in new[] { wand, scroll })
            {
                fighter.Stats.CurrentHP = 5;
                OutOfFightAction done = gm.RunOutOfFight(Use(rogue, item, fighter));
                Assert(rogue.Spellcasting == null && done.Refusal == null && fighter.Stats.CurrentHP > 5, "A rogue cures a friend with a " + item.Name, Of(done) + $", {fighter.Stats.CurrentHP} hp");
            }
            Assert(wand.CurrentCharges == 49 && IndexOf(rogue, scroll) < 0, "The charge and the scroll are spent", wand.CurrentCharges + " charges");
        }, ("Rogue", 5), ("Fighter", 5));

    // ── Refusals and time ───────────────────────────────────────────────

    private static void TestRefusalsCostNothing(GameManager gm)
        => With(gm, party =>
        {
            CharacterController wizard = party[0], fighter = party[1];
            void Refused(string what, ActionContext ctx, CastChoices choices = null)
            {
                int slots = SlotsLeft(wizard);
                string squares = Squares(party);
                OutOfFightAction a = gm.RunOutOfFight(ctx, choices);
                Assert(!string.IsNullOrEmpty(a.Refusal) && a.RoundsTaken == 0 && gm.Campaign.Clock.Now == 0 && SlotsLeft(wizard) == slots && Squares(party) == squares, "Refused at no cost: " + what, Of(a));
            }
            Refused("a spell without its choice", Cast(wizard, fighter, Prepare(wizard, SpellNames.RESIST_ENERGY)));
            Refused("a spell for its caster only, on a friend", Cast(wizard, fighter, Prepare(wizard, SpellNames.SHIELD)));
            Refused("a spell that is not prepared", Cast(wizard, fighter, AftermathSplitTests.Spell(SpellNames.BULLS_STRENGTH)));
            Refused("a summoning", Cast(wizard, null, Prepare(wizard, SpellNames.SUMMON_MONSTER_1)));
            Refused("an area that helps nobody", Cast(wizard, null, Prepare(wizard, SpellNames.FIREBALL)));
            Refused("a scroll of Grease, whatever its mode", Use(wizard, Give(wizard, ScrollFactory.GenerateScrollId(SpellNames.GREASE, "Arcane")), fighter), new CastChoices { GreaseMode = GreaseCastMode.Armor });
            ItemData shield = Give(wizard, ScrollFactory.GenerateScrollId(SpellNames.FIRE_SHIELD, "Arcane"));
            Refused("a scroll of Fire Shield, which acts without the choice it is given", Use(wizard, shield), new CastChoices { FireShieldWarm = true });
            Assert(IndexOf(wizard, shield) >= 0 && !wizard.StatusEffectManager.HasEffect(SpellNames.FIRE_SHIELD), "and the scroll is in the pack still");
            Refused("an attack", ActionContext.For(ActionIds.Attack, fighter, ActorSource.AI, wizard));
            Refused("first aid for one who is not dying", ActionContext.For(ActionIds.FirstAid, fighter, ActorSource.AI, wizard));
            Refused("lay on hands without the power", ActionContext.For(ActionIds.LayOnHands, fighter, ActorSource.AI, wizard));
            fighter.Stats.CurrentHP = -4;
            Refused("an actor who is down", Use(fighter, Give(fighter, ItemIDs.POTION_HEALING)));
        }, ("Wizard", 5), ("Fighter", 5));

    private static void TestTimeLeft(GameManager gm)
        => With(gm, party =>
        {
            SpellData slow = Prepare(party[0], SpellNames.SHIELD_OF_FAITH);
            slow.CastingTimeRounds = 10 * Minute;
            BreakWith(gm, 9 * Minute);
            int slots = SlotsLeft(party[0]);
            OutOfFightAction a = gm.RunOutOfFight(Cast(party[0], party[1], slow));
            Assert(a.Refusal != null && a.Refusal.Contains("10 min") && a.Refusal.Contains("9 min") && gm.Campaign.Clock.Now == 0 && SlotsLeft(party[0]) == slots,
                "A casting of ten minutes does not fit in nine, and says so", Of(a));
            BreakWith(gm, 10 * Minute);
            a = gm.RunOutOfFight(Cast(party[0], party[1], slow));
            Assert(a.Refusal == null && gm.Campaign.Clock.Now == 10 * Minute, "It fits in ten", Of(a));
            slow.CastingTimeRounds = 0;
            a = gm.RunOutOfFight(Cast(party[0], party[1], slow));
            Assert(a.Refusal != null && SlotsLeft(party[0]) == slots - 1, "Then no time is left even for a round", Of(a));

            BreakWith(gm, 1);
            ItemData potion = Give(party[0], ItemIDs.POTION_HEALING);
            party[1].Stats.CurrentHP = -3;
            a = gm.RunOutOfFight(Use(party[0], potion, party[1]));
            Assert(a.Refusal != null && a.RoundsTaken == 0 && !party[0].IsHoldingRetrievedItem(potion), "One round is not enough to give a stored potion to a friend who is down", Of(a));
            gm.Campaign.Stage = LoopStage.DayOff;
            slow.CastingTimeRounds = 10 * Minute;
            party[1].Stats.CurrentHP = 10;
            a = gm.RunOutOfFight(Cast(party[0], party[1], slow));
            Assert(a.Refusal == null, "The day off has time for everything", Of(a));
        }, ("Cleric", 5), ("Fighter", 5));

    private static void TestTasksSideBySide(GameManager gm)
        => With(gm, party =>
        {
            CharacterController one = party[0], two = party[1], fighter = party[2];
            CampTask Casting(CharacterController caster, CharacterController target, string spellId, int minutes)
            {
                SpellData spell = Prepare(caster, spellId);
                spell.CastingTimeRounds = minutes * Minute;
                return gm.LongCasting(new OutOfFightAction { Ctx = Cast(caster, target, spell) });
            }
            CampTask longer = Casting(one, fighter, SpellNames.SHIELD_OF_FAITH, 4), shorter = Casting(two, fighter, SpellNames.PROTECTION_FROM_EVIL, 1),
                again = Casting(two, one, SpellNames.PROTECTION_FROM_EVIL, 1);
            long passed = CampTasks.Start(gm, new[] { longer, shorter, again });
            Assert(passed == 4 * Minute && gm.Campaign.Clock.Now == 4 * Minute && longer.Refusal == null && shorter.Refusal == null, "Two long tasks of different members cost the longer one (R21)",
                passed + " rounds; " + longer.Refusal + "; " + shorter.Refusal);
            Assert(fighter.StatusEffectManager.GetRemainingRounds(SpellNames.SHIELD_OF_FAITH) == 5 * Minute && fighter.StatusEffectManager.GetRemainingRounds(SpellNames.PROTECTION_FROM_EVIL) == 2 * Minute,
                "Each ends at its own time: the shorter spell has run for three minutes", fighter.StatusEffectManager.GetRemainingRounds(SpellNames.PROTECTION_FROM_EVIL) + " rounds left");
            Assert(again.Refusal != null && !one.StatusEffectManager.HasEffect(SpellNames.PROTECTION_FROM_EVIL), "A member has one task at a time", again.Refusal);

            var helped = new CampTask { Actor = one, Helpers = new[] { two }, Rounds = 20, Finish = () => null };
            var busy = new CampTask { Actor = two, Rounds = 5, Finish = () => null };
            CampTasks.Start(gm, new[] { helped, busy });
            Assert(helped.Refusal == null && busy.Refusal != null && gm.Campaign.Clock.Now == 4 * Minute + 20, "A helper counts as busy", busy.Refusal);
        }, ("Cleric", 5), ("Cleric", 5), ("Fighter", 5));

    /// <summary>Paralyzed or stunned, nobody does here what he could not do in a fight (ConditionRules.DeniesAllActions), and he can again when it has run out.</summary>
    private static void TestUnableToAct(GameManager gm)
        => With(gm, party =>
        {
            CharacterController cleric = party[0], paladin = party[1], fighter = party[2];
            SpellData cure = Prepare(cleric, SpellNames.CURE_LIGHT_WOUNDS);
            ItemData scroll = Give(cleric, ScrollFactory.GenerateScrollId(SpellNames.CURE_LIGHT_WOUNDS, "Divine"));
            fighter.Stats.CurrentHP = 5;
            gm.ApplyCondition(cleric, CombatConditionType.Paralyzed, 4, fighter);
            gm.ApplyCondition(paladin, CombatConditionType.Stunned, 4, fighter);
            int slots = SlotsLeft(cleric);
            OutOfFightAction cast = gm.RunOutOfFight(Cast(cleric, fighter, cure)), read = gm.RunOutOfFight(Use(cleric, scroll, fighter)),
                hands = gm.RunOutOfFight(ActionContext.For(ActionIds.LayOnHands, paladin, ActorSource.AI, fighter));
            Assert(cast.Refusal != null && cast.Refusal.Contains("paralyzed") && read.Refusal != null && hands.Refusal != null && gm.Campaign.Clock.Now == 0 && SlotsLeft(cleric) == slots
                && IndexOf(cleric, scroll) >= 0 && fighter.Stats.CurrentHP == 5, "Whoever is paralyzed or stunned casts, reads and lays on nothing, at no cost", Of(cast) + " / " + Of(read) + " / " + Of(hands));
            var helped = new CampTask { Actor = fighter, Helpers = new[] { cleric }, Rounds = 20, Finish = () => null };
            CampTasks.Start(gm, new[] { helped });
            Assert(helped.Refusal != null && gm.Campaign.Clock.Now == 0, "Nor does he help with a task", helped.Refusal);
            gm.Campaign.Clock.Advance(5, TimeReason.Break);
            cast = gm.RunOutOfFight(Cast(cleric, fighter, cure));
            Assert(cast.Refusal == null && fighter.Stats.CurrentHP > 5, "He casts again when it has run out", Of(cast));
        }, ("Cleric", 5), ("Paladin", 5), ("Fighter", 5));

    /// <summary>A casting of a minute that cannot be ended: the spell is lost with its slot or scroll, and the time with it (PHB p.171, p.174).</summary>
    private static void TestLostCasting(GameManager gm)
    {
        void Lost(string what, bool fromScroll, Action<CharacterController, CharacterController> meanwhile)
            => With(gm, party =>
            {
                CharacterController cleric = party[0], fighter = party[1];
                SpellData breaking = Prepare(cleric, SpellNames.BREAK_ENCHANTMENT);
                ItemData scroll = Give(cleric, ScrollFactory.GenerateScrollId(SpellNames.BREAK_ENCHANTMENT, "Divine"));
                int slots = SlotsLeft(cleric);
                OutOfFightAction a = null;
                WhileTimePasses(gm, () => meanwhile(cleric, fighter), () => a = gm.RunOutOfFight(fromScroll ? Use(cleric, scroll, fighter) : Cast(cleric, fighter, breaking)));
                int rounds = fromScroll ? Minute + 1 : Minute; // a scroll is got out first
                Assert(a.Refusal != null && a.Refusal.Contains("The spell is lost") && a.RoundsTaken == rounds && gm.Campaign.Clock.Now == rounds, what + ": the time is gone", Of(a) + ", clock " + gm.Campaign.Clock.Now);
                Assert(SlotsLeft(cleric) == (fromScroll ? slots : slots - 1) && IndexOf(cleric, scroll) >= 0 == !fromScroll && cleric.RetrievedItem == null && gm.Harness_OpenCastCount == 0,
                    what + ": the spell is gone", $"{slots} -> {SlotsLeft(cleric)} slots, scroll at {IndexOf(cleric, scroll)}");
            }, ("Cleric", 9), ("Fighter", 5));

        void Dies(CharacterController c)
        {
            c.Stats.CurrentHP = -20;
            c.SyncHPStateFromCurrentHP();
        }
        Lost("The target dies during the casting", false, (caster, target) => Dies(target));
        Lost("The caster is held during the casting", false, (caster, target) => gm.ApplyCondition(caster, CombatConditionType.Paralyzed, 100, target));
        Lost("The caster is nauseated at its end", false, (caster, target) => gm.ApplyCondition(caster, CombatConditionType.Nauseated, 100, target));
        Lost("The target dies while a scroll is read", true, (caster, target) => Dies(target));
        Lost("The reader of a scroll is held", true, (caster, target) => gm.ApplyCondition(caster, CombatConditionType.Paralyzed, 100, target));
    }

    /// <summary>Who has a single action a round (PHB p.145), or a move action only, needs a second round for a stored item and cannot do what takes a full round.</summary>
    private static void TestOneActionARound(GameManager gm)
        => With(gm, party =>
        {
            CharacterController cleric = party[0], fighter = party[1], rogue = party[2];
            void Refused(string what, ActionContext ctx, ItemData item = null)
            {
                long before = gm.Campaign.Clock.Now;
                int slots = SlotsLeft(cleric);
                OutOfFightAction a = gm.RunOutOfFight(ctx);
                Assert(a.Refusal != null && a.RoundsTaken == 0 && gm.Campaign.Clock.Now == before && SlotsLeft(cleric) == slots && (item == null || IndexOf(ctx.Actor, item) >= 0) && ctx.Actor.RetrievedItem == null,
                    "Refused at no cost: " + what, Of(a));
            }
            ItemData potion = Give(fighter, ItemIDs.POTION_HEALING);
            rogue.Stats.CurrentHP = -3;
            gm.ApplyCondition(fighter, CombatConditionType.Nauseated, 50, cleric);
            Refused("a potion for one who is nauseated", Use(fighter, potion), potion);
            fighter.RemoveCondition(CombatConditionType.Nauseated);

            cleric.Stats.CurrentHP = fighter.Stats.CurrentHP = 0;
            Refused("a casting of a minute by a disabled cleric", Cast(cleric, fighter, Prepare(cleric, SpellNames.BREAK_ENCHANTMENT)));
            Refused("a disabled fighter giving his potion away", Use(fighter, potion, rogue), potion);
            BreakWith(gm, 1);
            Refused("a stored potion of a disabled fighter with one round left", Use(fighter, potion), potion);
            BreakWith(gm, 2);
            OutOfFightAction done = gm.RunOutOfFight(Use(fighter, potion));
            Assert(done.Refusal == null && done.RoundsTaken == 2 && fighter.Stats.CurrentHP > 0 && IndexOf(fighter, potion) < 0, "In two rounds he gets it out and drinks it", Of(done));

            // The friend dies while the potion is got out: it is kept, and stowed.
            gm.Campaign.Stage = LoopStage.DayOff;
            potion = Give(fighter, ItemIDs.POTION_HEALING);
            WhileTimePasses(gm, () => { rogue.Stats.CurrentHP = -20; rogue.SyncHPStateFromCurrentHP(); }, () => done = gm.RunOutOfFight(Use(fighter, potion, rogue)));
            Assert(done.Refusal != null && done.RoundsTaken == 1 && IndexOf(fighter, potion) >= 0 && fighter.RetrievedItem == null, "A use that stops after the retrieval leaves the item in the pack", Of(done));
        }, ("Cleric", 9), ("Fighter", 5), ("Rogue", 5));

    /// <summary>An invisible cleric who steps up to a friend and back stands still again: the next fight's Hide check has the whole bonus (PHB p.245).</summary>
    private static void TestInvisibleHelper(GameManager gm)
        => With(gm, party =>
        {
            gm.RunOutOfFight(Cast(party[2], party[0], Prepare(party[2], SpellNames.INVISIBILITY)));
            int before = party[0].GetInvisibilityHideBonus();
            party[1].Stats.CurrentHP = 3;
            OutOfFightAction done = gm.RunOutOfFight(Cast(party[0], party[1], Prepare(party[0], SpellNames.CURE_LIGHT_WOUNDS)));
            Assert(done.Refusal == null && party[1].Stats.CurrentHP > 3 && before == 40 && party[0].GetInvisibilityHideBonus() == before, "An invisible helper is not on the move afterwards", $"{Of(done)}, {before} -> {party[0].GetInvisibilityHideBonus()}");
        }, ("Cleric", 5), ("Fighter", 5), ("Wizard", 5));

    // ── First aid, powers, strain ───────────────────────────────────────

    private static void TestHands(GameManager gm)
    {
        With(gm, party =>
        {
            party[1].Stats.CurrentHP = -3;
            OutOfFightAction a = null;
            for (int tries = 0; tries < 60 && party[1].CurrentHPState == HPState.Dying; tries++)
                a = gm.RunOutOfFight(ActionContext.For(ActionIds.FirstAid, party[0], ActorSource.AI, party[1]));
            Assert(a != null && a.Refusal == null && a.RoundsTaken == 1 && party[1].CurrentHPState == HPState.Stable, "First aid makes a dying friend stable, a round for each try", a == null ? "not dying" : Of(a));
        }, ("Cleric", 5), ("Fighter", 5));
        With(gm, party =>
        {
            party[1].Stats.CurrentHP = 5;
            OutOfFightAction a = gm.RunOutOfFight(ActionContext.For(ActionIds.LayOnHands, party[0], ActorSource.AI, party[1]));
            Assert(a.Refusal == null && a.RoundsTaken == 1 && party[1].Stats.CurrentHP > 5, "A paladin lays hands on a friend", Of(a) + ", " + party[1].Stats.CurrentHP + " hp");
        }, ("Paladin", 5), ("Fighter", 5));
        With(gm, party =>
        {
            CharacterController druid = party[0];
            ActionContext shape = ActionContext.For(ActionIds.WildShape, druid, ActorSource.AI);
            shape.Variant = WildShapeRules.GetAvailableForms(druid.Stats).First().Id;
            OutOfFightAction a = gm.RunOutOfFight(shape);
            Assert(a.Refusal == null && WildShapeRules.IsWildShaped(druid.Stats) && a.RoundsTaken == 1, "A druid takes her shape before the fight", Of(a));
            ActionContext back = ActionContext.For(ActionIds.WildShape, druid, ActorSource.AI);
            back.Variant = WildShapeActionExecutor.RevertVariant;
            a = gm.RunOutOfFight(back);
            Assert(a.Refusal == null && !WildShapeRules.IsWildShaped(druid.Stats), "And her own again", Of(a));
        }, ("Druid", 5));
    }

    /// <summary>A disabled caster pays a hit point for the strain unless the act healed him (PHB p.145), as at the end of a turn in a fight.</summary>
    private static void TestStrain(GameManager gm)
        => With(gm, party =>
        {
            party[0].Stats.CurrentHP = 0;
            gm.RunOutOfFight(Cast(party[0], party[1], Prepare(party[0], SpellNames.SHIELD_OF_FAITH)));
            Assert(party[0].Stats.CurrentHP == -1 && party[1].StatusEffectManager.HasEffect(SpellNames.SHIELD_OF_FAITH), "A disabled cleric casts and is dying after it", party[0].Stats.CurrentHP + " hp");
            party[0].Stats.CurrentHP = 0;
            gm.RunOutOfFight(Cast(party[0], party[0], Prepare(party[0], SpellNames.CURE_LIGHT_WOUNDS)));
            Assert(party[0].Stats.CurrentHP > 0, "A cure for himself costs him nothing", party[0].Stats.CurrentHP + " hp");
        }, ("Cleric", 5), ("Fighter", 5));

    // ── Whoever acts ────────────────────────────────────────────────────

    /// <summary>A cleric who belongs to nobody's party, controlled by nobody, does the same with the same dice (PC_NPC_PARITY).</summary>
    private static void TestAnNpc(GameManager gm)
    {
        string Run(bool npc)
        {
            string got = null;
            With(gm, party =>
            {
                CharacterController cleric = party[0], friend = party[1];
                if (npc)
                {
                    foreach (CharacterController c in party)
                    {
                        c.SetTeam(CharacterTeam.Enemy);
                        c.IsControllable = false;
                        gm.Campaign.Leave(c);
                        gm.PCs.Remove(c);
                        gm.NPCs.Add(c);
                    }
                }
                try
                {
                    friend.Stats.CurrentHP = 3;
                    Random.InitState(30);
                    OutOfFightAction cure = gm.RunOutOfFight(Cast(cleric, friend, Prepare(cleric, SpellNames.CURE_LIGHT_WOUNDS)));
                    OutOfFightAction scroll = gm.RunOutOfFight(Use(cleric, Give(cleric, ScrollFactory.GenerateScrollId(SpellNames.CURE_LIGHT_WOUNDS, "Divine")), friend));
                    got = Of(cure) + " | " + Of(scroll) + " | " + friend.Stats.CurrentHP + " hp, " + SlotsLeft(cleric) + " slots, clock " + gm.Campaign.Clock.Now + ", " + Squares(party);
                }
                finally
                {
                    if (npc)
                        foreach (CharacterController c in party)
                            gm.NPCs.Remove(c);
                }
            }, ("Cleric", 5), ("Fighter", 5));
            return got;
        }
        string member = Run(false), outsider = Run(true);
        Assert(member == outsider && member.Contains("done"), "An NPC's action gives the same result as a member's", member + " / " + outsider);
    }

    /// <summary>Each spell that a screen would offer, cast once by a 9th-level caster on somebody with every ill that magic mends.</summary>
    private static void TestEveryOfferedSpell(GameManager gm)
    {
        string[] classes = { "Cleric", "Wizard", "Druid", "Paladin", "Ranger", "Bard" };
        var refused = new List<string>();
        var idle = new List<string>();
        var nobody = new List<string>();
        int cast = 0;
        foreach (SpellData offered in SpellDatabase.GetAllSpells().Where(SpellCampRules.IsUseful).OrderBy(s => s.SpellId, StringComparer.Ordinal))
        {
            string cls = classes.FirstOrDefault(c => offered.IsAvailableFor(c, offered.GetSpellLevelFor(c)) && offered.GetSpellLevelFor(c) >= 0 && offered.GetSpellLevelFor(c) <= 5);
            if (cls == null || cls == "Bard" || cls == "Paladin" || cls == "Ranger")
            {
                nobody.Add(offered.SpellId);
                continue;
            }
            With(gm, party =>
            {
                CharacterController caster = party[0], friend = offered.TargetType == SpellTargetType.Self ? caster : party[1];
                if (friend != caster)
                    Afflict(gm, friend, party[2]);
                foreach (string component in new[] { ItemIDs.HOLLY_AND_MISTLETOE, ItemIDs.FOCUS_PLATINUM_RINGS, ItemIDs.COMPONENT_DIAMOND_DUST, ItemIDs.AMMO_ARROW })
                    Give(caster, component);
                ItemData sword = Give(friend, ItemIDs.LONGSWORD);
                friend.InventoryComp.CharacterInventory.EquipFromInventory(IndexOf(friend, sword), EquipSlot.RightHand);
                var choices = new CastChoices
                {
                    Energy = ResistEnergyType.Fire, FireShieldWarm = true, MagicWeaponItem = sword, GreaterMagicWeaponItem = sword, KeenEdgeItem = sword, DisguiseRace = "Elf",
                    AlterSelfFormId = offered.SpellId == SpellNames.ALTER_SELF ? AlterSelfRules.GetAvailableForms(caster, 9).First().Id : null
                };
                SpellData spell = Prepare(caster, offered.SpellId);
                gm.Campaign.Members.Clear(); // no time passes for them: what changes is the spell's doing
                caster.Stats.OwnPurse.Add(1000L * Purse.CpPerGp);
                string before = All(friend);
                OutOfFightAction a = gm.RunOutOfFight(Cast(caster, friend, spell), choices);
                cast++;
                if (a.Refusal != null)
                    refused.Add(offered.SpellId + " (" + a.Refusal + ")");
                else if (All(friend) == before)
                    idle.Add(offered.SpellId);
            }, (cls, 9), ("Fighter", 9), ("Wizard", 9));
        }
        Assert(cast > 60 && refused.Count == 0, "Every offered spell can be cast outside a fight", cast + " cast; refused: " + string.Join(", ", refused));
        Assert(idle.Count == 0, "Each of them changes somebody", string.Join(", ", idle));
        Debug.Log("  Offered, but no caster of the suite has them: " + string.Join(", ", nobody));
    }

    private static void Afflict(GameManager gm, CharacterController c, CharacterController foe)
    {
        c.Stats.CurrentHP -= 20;
        foreach (CombatConditionType ill in new[] { CombatConditionType.Blinded, CombatConditionType.Deafened, CombatConditionType.Shaken })
            gm.ApplyCondition(c, ill, -1, foe);
        c.Stats.ApplyAbilityDamage(AbilityType.STR, 2);
        AftermathSplitTests.Curse(gm, foe, c, 1);
        c.ActiveDiseases.Add(new ActiveDisease(DiseaseDatabase.GetDisease(DiseaseType.FilthFever)));
        c.StatusEffectManager.AddEffect(AftermathSplitTests.Spell(SpellNames.SLOW), "Foe", 1); // easily dispelled
    }

    private static string All(CharacterController c)
        => TimePassageTests.State(c) + " | " + string.Join(",", c.Stats.ActiveConditions.Select(x => x.Type.ToString()).OrderBy(x => x, StringComparer.Ordinal)) + " | " + CurseTracker.GetCurseCount(c)
            + " | " + c.ActiveDiseases.Count + " | " + string.Join(",", c.StatusEffectManager.ActiveEffects.Select(e => e.SpellId));
}
}
#endif
