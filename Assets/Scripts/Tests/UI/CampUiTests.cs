#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using Tests.Campaign;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Tests.UI
{
/// <summary>
/// What the player can do on the screen between fights (CampUI, CampPicker, PartyCards, GameManager.OpenCamp; gameplay loop step 32): the
/// picker's who, what and on whom, by its buttons; who and what cannot be chosen, with the reason; no preparation in a break, and on a
/// morning none for whoever has spent a slot; the party's cards and the log; and setting out: what runs when the party leaves runs in the
/// fight, "Wait" and a morning's way on list first what will be over, and no break is longer than two hours. The fights are placed but not
/// begun (ScenarioHooks.HeldFightPlaced); that a spell cast between fights runs in the fight that follows is campaign/smoke-camp. Play only
/// (the scene's GameManager, grid and canvas): the party slots hold the suite's own characters, session and screens are put back.
/// </summary>
public static class CampUiTests
{
    private const int Minute = SpellDurationRules.RoundsPerMinute, Hour = SpellDurationRules.RoundsPerHour;

    private static int _passed;
    private static int _failed;

    /// <summary>How many fights the game has placed.</summary>
    private static int _placed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== CAMP UI TESTS (gameplay loop step 32) ==========");

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null || gm.CharacterCreationUI == null || gm.StartMenuUI == null)
        {
            Assert(false, "Camp UI tests need Play mode with the scene's GameManager, grid and screens");
        }
        else
        {
            Random.State dice = Random.state;
            IDayDecider decider = ScenarioHooks.DayDecider;
            Action<DungeonEncounterSpawner.SpawnResult, Action> placed = ScenarioHooks.HeldFightPlaced;
            try
            {
                gm.Harness_KeepScreens(() => gm.Harness_KeepSession(() => CampaignStateTests.WithParty(gm, party =>
                {
                    ScenarioHooks.DayDecider = null; // the player's screen
                    ScenarioHooks.HeldFightPlaced = (who, begin) => _placed++;
                    TestCastByClicks(gm, party);
                    TestWhoCanAct(gm, party);
                    TestTargets(gm, party);
                    TestConversions(gm, party);
                    TestSpellLike(gm, party);
                    TestItems(gm, party);
                    TestItemsOfOneName(gm, party);
                    TestTend(gm, party);
                    TestArmor(gm, party);
                    TestArmorInTheInventory(gm, party);
                    TestSheetAfterTheFight(gm, party);
                    TestDisease(gm, party);
                    TestTooLong(gm, party);
                    TestPreparing(gm, party);
                    TestCards(gm, party);
                    TestTheDead(gm, party);
                    TestMorning(gm, party);
                    TestShieldInTheBreak(gm, party);
                    TestTenMinutesALevel(gm, party);
                    TestWhoLosesHitPoints(gm, party);
                    TestHarmLasts(gm, party);
                    TestTwoHoursAtMost(gm, party);
                    TestLog(gm, party);
                })));
            }
            finally
            {
                ScenarioHooks.DayDecider = decider;
                ScenarioHooks.HeldFightPlaced = placed;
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

    /// <summary>A new campaign of the ready-made fighter, rogue, cleric and wizard, on its first morning.</summary>
    private static void NewCampaign(GameManager gm, int level = 1)
    {
        gm.StartNewPartyAfterDefeat();
        gm.BeginSession(SessionMode.Campaign);
        gm.CharacterCreationUI.CompleteWithParty(new[] { "Fighter", "Rogue", "Cleric", "Wizard" }.Select(c => ReadyMadeCharacters.Get(c, level)).ToArray(), "CampUiTests");
    }

    /// <summary>A new campaign in its first break, two hours long.</summary>
    private static void NewBreak(GameManager gm, int level = 1)
    {
        NewCampaign(gm, level);
        Click(gm, "CampGoOn");
        WinFight(gm);
    }

    /// <summary>The fight that is placed ends as a won one, without the full rest, also when it is the last one of its day.</summary>
    private static void WinFight(GameManager gm)
    {
        foreach (CharacterController foe in gm.NPCs.Where(n => n != null && n.gameObject.activeSelf))
            foe.Stats.CurrentHP = -10;
        gm.Harness_RunPostFight(new PostFightContext { Fighters = gm.GetPartyForXP() }, new StableTrackTests.DayModeDecider());
    }

    private static IEnumerable<Button> Shown(GameManager gm) => gm.StartMenuUI.transform.GetComponentsInChildren<Button>(false);

    private static string Words(Button button) => button.GetComponentInChildren<Text>().text;

    private static void Press(Button button, string what)
    {
        if (button == null || !button.interactable)
            Assert(false, $"{what} can be pressed", button == null ? "(not shown)" : "(greyed out: " + Words(button) + ")");
        else
            button.onClick.Invoke();
    }

    private static void Click(GameManager gm, string name) => Press(Shown(gm).LastOrDefault(b => b.name == name), "The button " + name);

    private static List<Button> Picks(GameManager gm) => Shown(gm).Where(b => b.name == "CampPick").ToList();

    /// <summary>The rows of the picker, one that cannot be chosen in brackets with its reason.</summary>
    private static List<string> Rows(GameManager gm) => Picks(gm).Select(b => b.interactable ? Words(b) : "(" + Words(b).Replace("\n<size=13>", ": ").Replace("</size>", "") + ")").ToList();

    private static string All(GameManager gm) => string.Join(" / ", Rows(gm));

    private static void Pick(GameManager gm, string start) => Press(Picks(gm).FirstOrDefault(b => Words(b).StartsWith(start, StringComparison.Ordinal)), $"The row \"{start}\" of {All(gm)}");

    private static string TextOf(GameManager gm, string name)
        => gm.StartMenuUI.transform.GetComponentsInChildren<Text>(false).LastOrDefault(t => t.name == name)?.text ?? "(not shown)";

    private static string Entry(GameManager gm, string id)
    {
        Button entry = Shown(gm).LastOrDefault(b => b.name == "Camp_" + id);
        return entry == null ? "(not there)" : entry.interactable ? "open" : Words(entry);
    }

    /// <summary>The text of the question that lies over the screen, or "".</summary>
    private static string Question(GameManager gm) => Shown(gm).Any(b => b.name == "CampAskYes") ? TextOf(gm, "CampAskText") : "";

    private static string Name(CharacterController c) => c.Stats.CharacterName;

    private static int Left(CharacterController c, string spellId) => c.StatusEffectManager.HasEffect(spellId) ? c.StatusEffectManager.GetRemainingRounds(spellId) : 0;

    private static long Now(GameManager gm) => gm.Campaign.Clock.Now;

    /// <summary>Who, what and, when given, on whom.</summary>
    private static void Do(GameManager gm, string entry, CharacterController who, string what, string onWhom = null)
    {
        while (Shown(gm).Any(b => b.name == "CampPickBack"))
            Click(gm, "CampPickBack");
        Click(gm, "Camp_" + entry);
        Pick(gm, Name(who));
        Pick(gm, what);
        if (onWhom != null)
            Pick(gm, onWhom);
    }

    // ── The picker ──────────────────────────────────────────────────────

    private static void TestCastByClicks(GameManager gm, CharacterController[] party)
    {
        NewBreak(gm);
        CharacterController fighter = party[0], cleric = party[2];
        CampActionTests.Prepare(cleric, SpellNames.CURE_LIGHT_WOUNDS);
        fighter.Stats.CurrentHP = 1;
        gm.CampUI.Show();
        long before = Now(gm);
        int slots = CampActionTests.SlotsLeft(cleric);
        Assert(Entry(gm, "cast") == "open" && Entry(gm, "spells") == "(not there)" && Entry(gm, "crafting") == "(not there)", "In a break spells can be cast, and neither prepared nor anything crafted", Entry(gm, "cast"));

        Click(gm, "Camp_cast");
        Assert(Picks(gm).Count == 4 && Entry(gm, "cast") == "(not there)" && TextOf(gm, "CampPickTitle") == "Cast a spell", "The first rows are the four members", All(gm));
        Assert(Rows(gm)[0].Contains("casts no spells") && Rows(gm)[0].StartsWith("(", StringComparison.Ordinal), "The fighter casts nothing, and his row says so", All(gm));
        Pick(gm, Name(cleric));
        string spells = All(gm);
        Pick(gm, "Cure Light Wounds");
        Assert(Rows(gm).Count == 4 && Rows(gm)[0] == $"{Name(fighter)} (1 of {fighter.Stats.TotalMaxHP} hp)", "Then comes whom it is for, each with his hit points", spells + " -> " + All(gm));
        Pick(gm, Name(fighter));
        Assert(fighter.Stats.CurrentHP > 1 && CampActionTests.SlotsLeft(cleric) == slots - 1 && Now(gm) == before + 1, "The third click casts it: a slot, a round of the clock", $"({fighter.Stats.CurrentHP} hp, {slots} -> {CampActionTests.SlotsLeft(cleric)} slots, {Now(gm) - before} rounds)");
        Assert(TextOf(gm, "CampMessage") == "It took 1 round." && TextOf(gm, "CampPickTitle") == "Cast a spell > " + Name(cleric) && Picks(gm).Count > 0, "The cleric's spells are shown again", TextOf(gm, "CampMessage") + "; " + TextOf(gm, "CampPickTitle"));
        Assert(TextOf(gm, "CampParty").Contains($"<b>{Name(fighter)}</b>, {fighter.Stats.ClassSummary}: {fighter.Stats.CurrentHP} of") && TextOf(gm, "CampLog").Contains("Cure Light Wounds"), "The cards and the log have it", TextOf(gm, "CampLog"));
        cleric.Stats.CurrentHP = 1;
        gm.CampUI.Show();
        Pick(gm, "Cure Light Wounds");
        Pick(gm, $"{Name(cleric)} (1 of");
        Assert(cleric.Stats.CurrentHP > 1 && TextOf(gm, "CampPickTitle") == "Cast a spell > " + Name(cleric), "The title over them has no hit points, which a cure of his own would make old", TextOf(gm, "CampPickTitle"));
        Click(gm, "CampPickBack");
        Assert(Words(Picks(gm)[2]) == $"{Name(cleric)} ({cleric.Stats.CurrentHP} of {cleric.Stats.TotalMaxHP} hp)", "the members' rows have them anew", All(gm));
        Click(gm, "CampPickBack");
        Assert(Entry(gm, "cast") == "open" && Picks(gm).Count == 0, "\"Back\" leads through the rows to the list");
    }

    private static void TestWhoCanAct(GameManager gm, CharacterController[] party)
    {
        NewBreak(gm);
        CharacterController cleric = party[2], wizard = party[3];
        cleric.Stats.CurrentHP = 0;
        gm.CampUI.Show();
        Click(gm, "Camp_cast");
        Assert(Picks(gm)[2].interactable && Words(Picks(gm)[2]).Contains("leaves him dying") && !Words(Picks(gm)[3]).Contains("dying"), "A disabled cleric may act, and his row says what it costs him (PHB p.145)", All(gm));
        Click(gm, "CampPickBack");
        cleric.Stats.CurrentHP = -3;
        cleric.Stabilize("a friend");
        gm.CampUI.Show();
        Click(gm, "Camp_cast");
        Assert(!Picks(gm)[2].interactable && Words(Picks(gm)[2]).Contains("is unconscious") && Picks(gm)[3].interactable, "An unconscious cleric is no actor, the wizard is", All(gm));
        gm.ApplyCondition(wizard, CombatConditionType.Confused, 20);
        gm.CampUI.Show();
        Assert(!Picks(gm)[3].interactable && Words(Picks(gm)[3]).Contains("confused"), "Nor is a confused one", All(gm));
        cleric.Stats.CurrentHP = -10;
        gm.CampUI.Show();
        Assert(!Picks(gm)[2].interactable && Words(Picks(gm)[2]).Contains("is dead") && TextOf(gm, "CampParty").Contains($"<b>{Name(cleric)}</b>, {cleric.Stats.ClassSummary}: dead"), "Nor a dead one", All(gm));
        party[3].Stats.CurrentHP = -10;
        Assert(!CampPicker.CanTend(gm), "Nobody tends the dead");
    }

    private static void TestTargets(GameManager gm, CharacterController[] party)
    {
        NewBreak(gm, 3);
        CharacterController fighter = party[0], rogue = party[1], cleric = party[2], wizard = party[3];
        rogue.Stats.CurrentHP = -10;
        CampActionTests.Prepare(wizard, SpellNames.ENLARGE_PERSON);
        CampActionTests.Prepare(wizard, SpellNames.SCORCHING_RAY);
        CampActionTests.Prepare(cleric, SpellNames.RESIST_ENERGY);
        gm.CampUI.Show();
        Click(gm, "Camp_cast");
        Pick(gm, Name(wizard));
        Assert(Rows(gm).Any(r => r.StartsWith("(Scorching Ray", StringComparison.Ordinal) && r.Contains("of use in a fight only")) && Rows(gm).FindIndex(r => r.StartsWith("(", StringComparison.Ordinal)) > Rows(gm).FindIndex(r => r.StartsWith("Enlarge Person", StringComparison.Ordinal)),
            "A spell that only harms is shown with the reason, behind those that can be cast", All(gm));
        Pick(gm, "Enlarge Person");
        Assert(Rows(gm).Count == 3 && !All(gm).Contains(Name(rogue)), "A dead friend is no target", All(gm));
        fighter.Stats.CreatureType = "Undead";
        gm.CampUI.Show();
        Assert(Rows(gm).Count(r => r.StartsWith("(", StringComparison.Ordinal)) == 1 && Rows(gm)[0].StartsWith("(" + Name(fighter), StringComparison.Ordinal), "Nor is one who is no humanoid: by the cast's own test", All(gm));
        fighter.Stats.CreatureType = "Humanoid";

        Click(gm, "CampPickBack");
        Click(gm, "CampPickBack");
        Pick(gm, Name(cleric));
        Assert(Rows(gm).Count(r => r.StartsWith("Resist Energy: ", StringComparison.Ordinal)) == 5, "A spell against one energy has a row for each", All(gm));
        Pick(gm, "Resist Energy: fire");
        Pick(gm, Name(fighter));
        Assert(fighter.Stats.ActiveResistEnergyEffects.Any(e => e.ToDamageType() == DamageType.Fire) && PartyCards.Running(fighter).Count(r => r.Name.StartsWith("Resist Energy", StringComparison.Ordinal)) >= 1,
            "and the choice is the spell's", string.Join(", ", PartyCards.Running(fighter).Select(r => r.Name + " " + r.Rounds)));

        CampActionTests.Prepare(wizard, SpellNames.MAGIC_WEAPON);
        ItemData sword = fighter.InventoryComp.CharacterInventory.RightHandSlot;
        gm.CampUI.Show();
        Click(gm, "CampPickBack");
        Pick(gm, Name(wizard));
        Pick(gm, "Magic Weapon");
        Assert(sword != null && Rows(gm)[0].StartsWith($"{Name(fighter)}: {sword.Name}", StringComparison.Ordinal), "Magic Weapon is for a weapon, and the rows are those of the party", All(gm));
        Pick(gm, $"{Name(fighter)}: {sword.Name}");
        Assert(sword.ActiveSpellEffects.Any(e => e.SpellId == SpellNames.MAGIC_WEAPON) && TextOf(gm, "CampParty").Contains("Magic Weapon on " + sword.Name), "It is on the weapon, and the card says so", TextOf(gm, "CampParty"));
    }

    private static void TestConversions(GameManager gm, CharacterController[] party)
    {
        NewBreak(gm);
        CharacterController fighter = party[0], cleric = party[2];
        cleric.Stats.SpontaneousCasting = SpontaneousCastingType.Cure;
        CampActionTests.Prepare(cleric, SpellNames.BLESS);
        fighter.Stats.CurrentHP = 1;
        gm.CampUI.Show();
        int blesses = cleric.Spellcasting.CountAvailablePreparedSpell(AftermathSplitTests.Spell(SpellNames.BLESS));
        cleric.Spellcasting.SpellSlots.First(s => s.Level == 1 && !s.IsDomainSlot).PreparedSpell = AftermathSplitTests.Spell(SpellNames.CURE_LIGHT_WOUNDS);
        blesses--;
        gm.CampUI.Show();
        Do(gm, "cast", cleric, "Cure Light Wounds (gives up Bless)", Name(fighter));
        Assert(!Rows(gm).Any(r => r.Contains("(gives up Cure Light Wounds)")), "A cure is not given up for itself", All(gm));
        Assert(fighter.Stats.CurrentHP > 1 && cleric.Spellcasting.CountAvailablePreparedSpell(AftermathSplitTests.Spell(SpellNames.BLESS)) == blesses - 1, "A cleric gives up the spell he names for a cure (PHB p.32)", $"({fighter.Stats.CurrentHP} hp)");
        CampActionTests.Prepare(cleric, SpellNames.BLESS);
        cleric.Spellcasting.SpellSlots.ForEach(s => s.IsUsed = false);
        gm.CampUI.Show();
        Pick(gm, "Bless (");
        Assert(party.All(c => c.StatusEffectManager.HasEffect(SpellNames.BLESS)) && Picks(gm).Count > 0, "Bless needs no third click", All(gm));
    }

    /// <summary>A gnome's spells of his kind count when nobody has another one left (PHB p.17).</summary>
    private static void TestSpellLike(GameManager gm, CharacterController[] party)
    {
        NewBreak(gm);
        CharacterController fighter = party[0];
        foreach (CharacterController c in party.Where(c => c.Spellcasting != null))
            c.Spellcasting.SpellSlots.ForEach(s => s.IsUsed = true);
        gm.CampUI.Show();
        Assert(Entry(gm, "cast").Contains("Nobody in the party has a spell to cast."), "With every slot spent the entry says so", Entry(gm, "cast"));
        SpellLikeAbilityRules.GrantAll(fighter.Stats, RaceDatabase.GetRace("Gnome").SpellLikeAbilities.Select(a => { SpellLikeAbility own = a.Clone(); own.MinCharisma = 0; return own; }).ToList(), SpellLikeAbility.SourceRace);
        gm.CampUI.Show();
        string before = PartyCards.Of(fighter, 0);
        Assert(Entry(gm, "cast") == "open" && before.Contains("Dancing Lights 1/1"), "but not when a fighter has a gnome's, and his card has their uses", Entry(gm, "cast") + "; " + before);
        Click(gm, "Camp_cast");
        Pick(gm, Name(fighter));
        string row = Rows(gm).FirstOrDefault(r => !r.StartsWith("(", StringComparison.Ordinal));
        Assert(row != null && row.Contains("spell-like, 1/1 today"), "They are his rows", All(gm));
    }

    private static void TestItems(GameManager gm, CharacterController[] party)
    {
        NewBreak(gm);
        CharacterController fighter = party[0], rogue = party[1], wizard = party[3];
        foreach (CharacterController c in party)
            for (int i = 0; i < c.InventoryComp.CharacterInventory.GeneralSlots.Length; i++)
                if (c.InventoryComp.CharacterInventory.GeneralSlots[i]?.IsConsumable == true)
                    c.InventoryComp.CharacterInventory.GeneralSlots[i] = null;
        gm.CampUI.Show();
        Assert(Entry(gm, "items").Contains("Nobody carries anything to use."), "With empty packs the entry says so", Entry(gm, "items"));
        ItemData potion = CampActionTests.Give(fighter, ItemIDs.POTION_HEALING);
        CampActionTests.Give(fighter, ItemIDs.POTION_HEALING);
        fighter.Stats.CurrentHP = 1;
        gm.CampUI.Show();
        Click(gm, "Camp_items");
        Assert(Rows(gm)[1].Contains("has nothing to use"), "Who carries nothing cannot be chosen", All(gm));
        Pick(gm, Name(fighter));
        Assert(All(gm) == potion.Name + " x2", "Two alike are one row", All(gm));
        Pick(gm, potion.Name);
        Assert(Rows(gm).Count == 1 && Rows(gm)[0].StartsWith(Name(fighter), StringComparison.Ordinal), "A potion is for himself as long as nobody is unconscious (DMG p.229)", All(gm));
        Pick(gm, Name(fighter));
        Assert(fighter.Stats.CurrentHP > 1 && All(gm) == potion.Name, "He drinks one and has one left", $"({fighter.Stats.CurrentHP} hp; {All(gm)})");
        rogue.Stats.CurrentHP = -2;
        rogue.Stabilize("a friend");
        gm.CampUI.Show();
        Pick(gm, potion.Name);
        Pick(gm, "Give it to " + Name(rogue));
        Assert(rogue.Stats.CurrentHP > -2 && TextOf(gm, "CampMessage") == "It took 2 rounds." && Picks(gm).Count == 0, "The other one goes to the rogue who lies there", $"({rogue.Stats.CurrentHP} hp, {TextOf(gm, "CampMessage")})");

        ItemData wand = CampActionTests.Give(wizard, WandFactory.GenerateWandId(SpellNames.MAGIC_MISSILE));
        gm.CampUI.Show();
        Click(gm, "CampPickBack");
        Pick(gm, Name(wizard));
        Assert(!Picks(gm)[0].interactable && Words(Picks(gm)[0]).Contains($"{wand.CurrentCharges} charges") && Words(Picks(gm)[0]).Contains("of use in a fight only"), "A wand of Magic Missile is shown with its charges and the reason", All(gm));
    }

    /// <summary>A scroll written in the workshop is called by its spell alone, arcane or divine; a potion too, whatever its caster level.</summary>
    private static void TestItemsOfOneName(GameManager gm, CharacterController[] party)
    {
        NewBreak(gm, 3);
        CharacterController fighter = party[0], cleric = party[2], wizard = party[3];
        foreach (CharacterController c in party)
            for (int i = 0; i < c.InventoryComp.CharacterInventory.GeneralSlots.Length; i++)
                if (c.InventoryComp.CharacterInventory.GeneralSlots[i]?.IsConsumable == true)
                    c.InventoryComp.CharacterInventory.GeneralSlots[i] = null;
        ItemData arcane = CampActionTests.Give(cleric, ScrollFactory.GenerateScrollId(SpellNames.RESIST_ENERGY, "Arcane"));
        ItemData divine = CampActionTests.Give(cleric, ScrollFactory.GenerateScrollId(SpellNames.RESIST_ENERGY, "Divine"));
        arcane.Name = divine.Name = "Scroll of Resist Energy";
        gm.CampUI.Show();
        Click(gm, "Camp_items");
        Pick(gm, Name(cleric));
        Assert(Rows(gm).Count == 10 && Rows(gm).Count(r => r.StartsWith("Scroll of Resist Energy (arcane, ", StringComparison.Ordinal)) == 5, "An arcane and a divine scroll of one name are two items, and say so", All(gm));
        Pick(gm, $"Scroll of Resist Energy (divine, caster level {divine.ConsumableMinimumCasterLevel}, DC {divine.ScrollSavedDC}): fire");
        Pick(gm, Name(fighter));
        Assert(fighter.Stats.ActiveResistEnergyEffects.Count == 1 && CampActionTests.IndexOf(cleric, divine) < 0 && CampActionTests.IndexOf(cleric, arcane) >= 0, "The cleric reads the divine one, though the other lies before it", TextOf(gm, "CampMessage"));

        ItemData strong = CampActionTests.Give(fighter, ItemIDs.POTION_HEALING);
        strong.Id += "_strong"; // or the other one stacks with it
        strong.ConsumableMinimumCasterLevel += 4;
        ItemData weak = CampActionTests.Give(fighter, ItemIDs.POTION_HEALING);
        gm.CampUI.Show();
        Click(gm, "CampPickBack");
        Pick(gm, Name(fighter));
        Assert(Rows(gm).SequenceEqual(new[] { strong, weak }.Select(p => $"{weak.Name} (caster level {p.ConsumableMinimumCasterLevel})")), "So are two potions of one spell at two caster levels", All(gm));

        ItemData shield = CampActionTests.Give(wizard, ScrollFactory.GenerateScrollId(SpellNames.FIRE_SHIELD, "Arcane"));
        gm.CampUI.Show();
        Click(gm, "CampPickBack");
        Pick(gm, Name(wizard));
        Assert(Rows(gm).Count == 1 && !Picks(gm)[0].interactable && Words(Picks(gm)[0]).Contains("cannot be chosen for an item yet") && CampActionTests.IndexOf(wizard, shield) >= 0,
            "A scroll of Fire Shield, which would lose the choice of its kind (ITM-487), cannot be chosen", All(gm));
    }

    private static void TestTend(GameManager gm, CharacterController[] party)
    {
        NewBreak(gm);
        CharacterController fighter = party[0], cleric = party[2];
        Assert(Entry(gm, "tend").Contains("Nobody needs first aid"), "With everybody well there is nobody to tend", Entry(gm, "tend"));
        fighter.Stats.CurrentHP = -4;
        fighter.Stats.StabilizedWithHelp = false;
        gm.CampUI.Show();
        Assert(TextOf(gm, "CampParty").Contains("needs first aid") && TextOf(gm, "CampParty").Contains("stays behind"), "The fighter's card says that he needs help and cannot fight", TextOf(gm, "CampParty"));
        int tries = 0;
        for (Click(gm, "Camp_tend"), Pick(gm, Name(cleric)); AftermathRound.NeedsHelp(fighter) && !fighter.IsDead && tries < 5; tries++)
        {
            Random.InitState(tries);
            Pick(gm, "First aid");
            Pick(gm, Name(fighter));
        }
        Assert(tries > 0 && (fighter.IsDead || fighter.Stats.StabilizedWithHelp), "The cleric gives first aid, each try a round", $"({tries} tries, {fighter.CurrentHPState} at {fighter.Stats.CurrentHP})");
    }

    /// <summary>Two members change their armor at once: one in plate with help, the other in haste (gameplay loop step 34).</summary>
    private static void TestArmor(GameManager gm, CharacterController[] party)
    {
        NewBreak(gm);
        CharacterController fighter = party[0], rogue = party[1];
        fighter.InventoryComp.CharacterInventory.Unequip(EquipSlot.Armor);
        rogue.InventoryComp.CharacterInventory.Unequip(EquipSlot.Armor);
        ItemData plate = CampActionTests.Give(fighter, ItemIDs.FULL_PLATE), mail = CampActionTests.Give(rogue, ItemIDs.CHAINMAIL);
        gm.CampUI.Show();
        long before = Now(gm);
        Click(gm, "Camp_armor");
        Pick(gm, Name(fighter));
        Assert(Rows(gm).Any(r => r.StartsWith("Put Full Plate on (4 min with help)", StringComparison.Ordinal)) && Rows(gm).Any(r => r.StartsWith("Put Full Plate on in haste (4 min, 2 min with help)", StringComparison.Ordinal)),
            "Each armor in the pack has two rows, with their times", All(gm));
        Pick(gm, "Put Full Plate on (4");
        Assert(TextOf(gm, "CampPickTitle") == "Change armor" && Rows(gm)[0].StartsWith($"Begin: {Name(fighter)} (4 min)", StringComparison.Ordinal) && Rows(gm)[0].Contains("helps " + Name(fighter)) && Now(gm) == before,
            "It is only written down, and somebody will help him", All(gm));
        Pick(gm, Name(rogue));
        Pick(gm, "Put Chainmail on in haste (1 min)");
        Assert(Rows(gm)[0].StartsWith($"Begin: {Name(fighter)}, {Name(rogue)} (4 min)", StringComparison.Ordinal) && Rows(gm)[2].Contains("Will put Chainmail on in haste"), "The rogue joins in", All(gm));
        Pick(gm, "Begin");
        Assert(plate == fighter.InventoryComp.CharacterInventory.ArmorRobeSlot && !plate.DonnedHastily && mail.DonnedHastily && Now(gm) == before + 4 * Minute && TextOf(gm, "CampMessage") == "It took 4 min." && !Rows(gm)[0].StartsWith("Begin", StringComparison.Ordinal),
            "Both are done in the time of the longer one", TextOf(gm, "CampMessage") + $" {Now(gm) - before} rounds; " + All(gm));
        Assert(Rows(gm)[1].Contains("Wears Chainmail, put on in haste"), "and the list says who sits badly in his", All(gm));
        // The fighter plans plate in the ordinary time, and then his only helper plans a change of her own.
        foreach (CharacterController c in new[] { rogue, party[3] })
            c.Stats.CurrentHP = -3;
        foreach (CharacterController c in new[] { rogue, party[3] })
            c.Stabilize("a friend");
        CharacterController cleric = party[2];
        fighter.InventoryComp.CharacterInventory.Unequip(EquipSlot.Armor);
        cleric.InventoryComp.CharacterInventory.Unequip(EquipSlot.Armor);
        ItemData leather = CampActionTests.Give(cleric, ItemIDs.LEATHER_ARMOR);
        before = Now(gm);
        gm.CampUI.Show();
        Pick(gm, Name(fighter));
        Pick(gm, "Put Full Plate on (4");
        Pick(gm, Name(cleric));
        Pick(gm, "Put " + leather.Name + " on (1");
        Assert(Rows(gm)[0].StartsWith("(Begin: ", StringComparison.Ordinal) && Rows(gm)[0].Contains(Name(fighter) + ": Full Plate goes on properly only with somebody's help") && Rows(gm)[1].Contains("Will put Full Plate on, but"),
            "Without a helper left the plan cannot begin, and says whose change is in the way", All(gm));
        Assert(Now(gm) == before && fighter.InventoryComp.CharacterInventory.ArmorRobeSlot == null && cleric.InventoryComp.CharacterInventory.ArmorRobeSlot == null, "and nothing of it is done");
        Pick(gm, Name(fighter));
        Pick(gm, "Put Full Plate on in haste");
        Pick(gm, "Begin");
        Assert(plate == fighter.InventoryComp.CharacterInventory.ArmorRobeSlot && plate.DonnedHastily && leather == cleric.InventoryComp.CharacterInventory.ArmorRobeSlot && Now(gm) == before + 4 * Minute,
            "In haste it goes on beside hers", $"{Now(gm) - before} rounds; " + All(gm));
        cleric.Stats.CurrentHP = -3;
        cleric.Stabilize("a friend");
        fighter.InventoryComp.CharacterInventory.Unequip(EquipSlot.Armor);
        gm.CampUI.Show();
        Pick(gm, Name(fighter));
        Assert(Rows(gm).Any(r => r.StartsWith("(Put Full Plate on (4 min with help)", StringComparison.Ordinal)) && Rows(gm).Any(r => r.StartsWith("Put Full Plate on in haste (4 min)", StringComparison.Ordinal)),
            "With nobody to help, plate can be put on in haste only", All(gm));
    }

    /// <summary>The inventory window asks for the armor how, and for the rest takes its round.</summary>
    private static void TestArmorInTheInventory(GameManager gm, CharacterController[] party)
    {
        NewBreak(gm);
        CharacterController fighter = party[0];
        global::Inventory pack = fighter.InventoryComp.CharacterInventory;
        ItemData worn = pack.ArmorRobeSlot, plate = CampActionTests.Give(fighter, ItemIDs.FULL_PLATE);
        long before = Now(gm);
        Click(gm, "Camp_inventory");
        gm.PreCombatInventoryUI.Harness_Transfer(fighter, plate, EquipSlot.Armor);
        List<string> asked = Shown(gm).Where(b => b.name == "EquipButton" || b.name == "StashButton").Select(Words).ToList();
        Assert(asked.Count == 2 && asked[0].StartsWith("Put on (", StringComparison.Ordinal) && asked[1].StartsWith("In haste (", StringComparison.Ordinal) && pack.ArmorRobeSlot == worn && Now(gm) == before, "The window asks how, and nothing has happened yet", string.Join(", ", asked));
        Click(gm, "CancelButton");
        Assert(pack.ArmorRobeSlot == worn && !Shown(gm).Any(b => b.name == "EquipButton"), "Cancel leaves it as it is");
        gm.PreCombatInventoryUI.Harness_Transfer(fighter, plate, EquipSlot.Armor);
        Click(gm, "StashButton");
        long inHaste = Now(gm) - before;
        Assert(pack.ArmorRobeSlot == plate && plate.DonnedHastily && inHaste == (worn != null ? DonArmorRules.RemoveRounds(worn, true) : 0) + 2 * Minute, "In haste, with a friend's help", $"{inHaste} rounds");
        ItemData sword = pack.RightHandSlot;
        before = Now(gm);
        gm.PreCombatInventoryUI.Harness_Transfer(fighter, null, EquipSlot.RightHand);
        Assert(sword != null && pack.RightHandSlot == null && pack.Holds(sword) && Now(gm) == before + 1, "A weapon put away costs its round", $"{Now(gm) - before} rounds");
        Click(gm, "CloseButton");
    }

    /// <summary>The character sheet, left open during the last attack, is shut before the minute after the fight.</summary>
    private static void TestSheetAfterTheFight(GameManager gm, CharacterController[] party)
    {
        NewCampaign(gm);
        Click(gm, "CampGoOn");
        gm.CharacterSheetUI.Open(party[0]);
        bool open = gm.CharacterSheetUI.IsOpen;
        WinFight(gm);
        Assert(open && !gm.CharacterSheetUI.IsOpen, "The won fight shuts the character sheet");
    }

    private static void TestDisease(GameManager gm, CharacterController[] party)
    {
        NewCampaign(gm);
        CharacterController fighter = party[0], cleric = party[2];
        Assert(Entry(gm, "treat").Contains("Nobody has a disease"), "On a morning nobody is ill", Entry(gm, "treat"));
        var fever = new ActiveDisease(DiseaseDatabase.GetDisease(DiseaseType.FilthFever)) { IsIncubating = false, DaysUntilActive = 0 };
        fighter.ActiveDiseases.Add(fever);
        gm.CampUI.Show();
        Click(gm, "Camp_treat");
        Pick(gm, Name(cleric));
        Assert(Rows(gm).Count == 2 && Rows(gm)[0].EndsWith("taking 10", StringComparison.Ordinal) && Rows(gm)[1].EndsWith("rolling the die", StringComparison.Ordinal), "The healer takes 10 or rolls", All(gm));
        Pick(gm, Name(fighter));
        Assert(fever.Treated && TextOf(gm, "CampMessage") == "It took 10 min.", "The cleric treats the fighter's fever for ten minutes", TextOf(gm, "CampMessage") + "; " + All(gm));
        fighter.ActiveDiseases.Clear();
    }

    private static void TestTooLong(GameManager gm, CharacterController[] party)
    {
        NewBreak(gm);
        CharacterController cleric = party[2];
        CampActionTests.Prepare(cleric, SpellNames.BLESS);
        foreach (SpellSlot slot in cleric.Spellcasting.SpellSlots.Where(s => s.HasSpell && s.PreparedSpell.SpellId == SpellNames.BLESS))
            slot.PreparedSpell.CastingTimeRounds = 2 * Minute;
        gm.CampUI.Show();
        Click(gm, "Camp_cast");
        Pick(gm, Name(cleric));
        Assert(Rows(gm).Any(r => r.StartsWith("Bless (", StringComparison.Ordinal) && r.EndsWith(", takes 2 min", StringComparison.Ordinal)), "A long casting shows its time", All(gm));
        Click(gm, "CampWait");
        Click(gm, "CampWait2");
        Assert(Rows(gm).Any(r => r.StartsWith("(Bless (", StringComparison.Ordinal) && r.Contains("Takes 2 min, and there is 1 min left.")), "With a minute left it is refused, with the reason", All(gm));
        gm.WaitInCamp(Context(gm), Minute);
        Click(gm, "CampPickBack");
        Click(gm, "CampPickBack");
        Assert(new[] { "cast", "items" }.All(id => Entry(gm, id).Contains("there is no time left.")), "With no time left nothing can be done", Entry(gm, "cast") + "; " + Entry(gm, "items"));
        Button wait = Shown(gm).Last(b => b.name == "CampWait");
        Assert(!wait.interactable && Shown(gm).Last(b => b.name == "CampGoOn").interactable, "and \"Wait\" is off; only the fight is left");
        Assert(Entry(gm, "store") == "open" && Entry(gm, "inventory") == "open", "The store and the packs are open still: shopping takes no time (R26)");
    }

    /// <summary>What the screen's own context would say: the stage's end.</summary>
    private static CampContext Context(GameManager gm) => new CampContext(gm.Campaign.Clock) { Kind = CampKind.Break, EndsAt = gm.Campaign.NextDay.NextFightAt };

    /// <summary>The preparation window fills a spent slot again, so it may not be reached after one is spent (PHB p.178).</summary>
    private static void TestPreparing(GameManager gm, CharacterController[] party)
    {
        NewCampaign(gm);
        CharacterController cleric = party[2], wizard = party[3];
        Assert(Entry(gm, "spells") == "open", "On a morning spells can be prepared", Entry(gm, "spells"));
        wizard.Spellcasting.SpellSlots.First(s => s.HasSpell).IsUsed = true;
        gm.CampUI.Show();
        Click(gm, "Camp_spells");
        bool Lists(CharacterController c) => gm.StartMenuUI.transform.GetComponentsInChildren<Text>(false).Any(t => t.text.Contains(Name(c)) && t.GetComponentsInParent<Transform>().Any(p => p.name == "SpellPrepPanel"));
        bool clericsTurn = gm.SpellPreparationUI.IsOpen && Lists(cleric);
        Click(gm, "SkipCharacterBtn"); // it goes from caster to caster, and he is the only one
        Assert(clericsTurn && !gm.SpellPreparationUI.IsOpen && gm.CampUI.IsOpen, "but not by the wizard who has cast one already", $"({clericsTurn}, {gm.SpellPreparationUI.IsOpen})");
        if (gm.SpellPreparationUI.IsOpen)
            Click(gm, "BackToMenuBtn");
        cleric.Spellcasting.SpellSlots.First(s => s.HasSpell).IsUsed = true;
        gm.CampUI.Show();
        Assert(Entry(gm, "spells").Contains("a spent slot stays empty until after the next rest"), "nor by anybody once the cleric has, too", Entry(gm, "spells"));
    }

    // ── What is shown ───────────────────────────────────────────────────

    private static void TestCards(GameManager gm, CharacterController[] party)
    {
        NewCampaign(gm);
        CharacterController rogue = party[1], cleric = party[2], wizard = party[3];
        rogue.Stats.ApplyNonlethalDamage(2);
        gm.ApplyCondition(rogue, CombatConditionType.Shaken, 30);
        gm.ApplyCondition(rogue, CombatConditionType.Blinded, -1);
        rogue.Stats.ApplyAbilityDamage(AbilityType.STR, 2);
        rogue.StatusEffectManager.AddEffect(AftermathSplitTests.Spell(SpellNames.MAGE_ARMOR), "Test", 3);
        rogue.StatusEffectManager.AddEffect(AftermathSplitTests.Spell(SpellNames.SHIELD_OF_FAITH), "Test", 3);
        wizard.Spellcasting.SpellSlots.First(s => s.HasSpell && s.Level == 1).IsUsed = true;
        cleric.Stats.TurnUndeadAttemptsUsedToday = 1;
        string card = PartyCards.Of(rogue, Hour);
        foreach (string part in new[]
                 {
                     "2 nonlethal", "Shaken (3 min, <color=#FFC060>over before the fight</color>)", "Blinded", "STR damage 2", "Mage Armor (3 h)", "Shield of Faith (3 min, <color=#FFC060>over before the fight</color>)",
                 })
            Assert(card.Contains(part), "The rogue's card says: " + part, card);
        Assert(!PartyCards.Of(rogue, 0).Contains("over before"), "When the party sets out at once everything that runs is up in the fight", PartyCards.Of(rogue, 0));
        int first = wizard.Spellcasting.SpellSlots.Count(s => s.Level == 1);
        Assert(PartyCards.Of(wizard, 0).Contains($"1st {first - 1}/{first}"), "The wizard's has the slots that are left", PartyCards.Of(wizard, 0));
        int most = cleric.Stats.MaxTurnUndeadAttemptsPerDay;
        Assert(PartyCards.Of(cleric, 0).Contains($"turn undead {most - 1}/{most}"), "The cleric's has his turning attempts", PartyCards.Of(cleric, 0));
        gm.CampUI.Show();
        Assert(party.All(c => TextOf(gm, "CampParty").Contains(PartyCards.Of(c, Hour))), "The screen has the four cards, a morning's with its hour");
    }

    /// <summary>A hero dies in a fight: his card is grey with the day, and a button takes what he has on him (gameplay loop step 33).</summary>
    private static void TestTheDead(GameManager gm, CharacterController[] party)
    {
        NewCampaign(gm);
        Click(gm, "CampGoOn");
        CharacterController fighter = party[0];
        ItemData armor = fighter.InventoryComp.CharacterInventory.ArmorRobeSlot;
        fighter.Stats.CurrentHP = -10;
        WinFight(gm);
        string cards = TextOf(gm, "CampParty");
        Assert(cards.Contains($"<color=#8C8C8C><b>{Name(fighter)}</b>, {fighter.Stats.ClassSummary}: dead since day 1 (wounds)</color>") && cards.Split('\n').Count(line => line.Contains(Name(fighter))) == 1 && cards.Contains(PartyCards.Of(party[1], 0)),
            "The dead fighter's card is grey and says since when", cards);
        long now = Now(gm);
        int stash = gm.PartyStash.Count;
        Click(gm, "Camp_gear");
        Assert(Rows(gm).Count == 1 && Rows(gm)[0].StartsWith($"All that {Name(fighter)} has", StringComparison.Ordinal) && Rows(gm)[0].Contains(armor.Name), "\"Take the gear of the dead\" shows what he has on him", All(gm));
        Pick(gm, $"All that {Name(fighter)} has");
        Assert(gm.PartyStash.Count > stash && gm.PartyStash.GetItems().Contains(armor) && Rows(gm).Count == 0 && Now(gm) == now, "It goes into the stash in no time", $"({gm.PartyStash.Count - stash} things; {TextOf(gm, "CampMessage")})");
        Click(gm, "CampPickBack");
        Button entry = Shown(gm).Last(b => b.name == "Camp_gear");
        Assert(!entry.interactable && Words(entry).Contains("nothing left on them"), "Then there is nothing more to take", Words(entry));
    }

    // ── Setting out ─────────────────────────────────────────────────────

    private static void TestMorning(GameManager gm, CharacterController[] party)
    {
        NewCampaign(gm);
        CharacterController wizard = party[3];
        CampActionTests.Prepare(wizard, SpellNames.SHIELD);
        gm.CampUI.Show();
        int fights = _placed;
        Do(gm, "cast", wizard, "Shield (");
        Assert(Left(wizard, SpellNames.SHIELD) == Minute - 1 && Now(gm) == 1, "The wizard casts Shield at 7:00 (a minute per level, PHB p.278)", $"({Left(wizard, SpellNames.SHIELD)} rounds)");
        Click(gm, "CampGoOn");
        Assert(Question(gm).Contains("Shield: " + Name(wizard)) && Question(gm).Contains("59 min") && Now(gm) == 1, "The way to the fight first lists what will be over at 8:00", Question(gm));
        Click(gm, "CampAskNo");
        Assert(gm.CampUI.IsOpen && Now(gm) == 1 && _placed == fights, "\"Not yet\" changes nothing", $"({Now(gm)})");
        Click(gm, "CampWait");
        Assert(Question(gm).Contains("Shield: " + Name(wizard)) && Now(gm) == 1, "So does \"Wait\"", Question(gm));
        Click(gm, "CampAskYes");
        Assert(Now(gm) == Hour - Minute && Left(wizard, SpellNames.SHIELD) == 0 && gm.CampUI.IsOpen && TextOf(gm, "CampClock").Contains("7:59"), "which moves the clock to the hour's last minute", $"({Now(gm)}; {TextOf(gm, "CampClock")})");
        Do(gm, "cast", wizard, "Shield (");
        Click(gm, "CampGoOn");
        Assert(Question(gm).Contains("Shield: " + Name(wizard)), "Shield cast then has nine rounds left and so has the morning: it will just be over", $"({Left(wizard, SpellNames.SHIELD)}) " + Question(gm));
        Click(gm, "CampAskYes");
        Assert(_placed == fights + 1 && Now(gm) == Hour && !gm.WaitingForCamp, "The fight begins at 8:00 whatever was cast (R3)", $"({Now(gm)})");
    }

    private static void TestShieldInTheBreak(GameManager gm, CharacterController[] party)
    {
        foreach (bool waits in new[] { false, true })
        {
            NewBreak(gm);
            CharacterController wizard = party[3];
            CampActionTests.Prepare(wizard, SpellNames.SHIELD);
            gm.CampUI.Show();
            long began = Now(gm);
            int fights = _placed;
            if (waits)
            {
                Click(gm, "CampWait");
                Click(gm, "CampWait1");
            }
            Do(gm, "cast", wizard, "Shield (");
            Click(gm, "CampGoOn");
            Assert(_placed == fights + 1 && Left(wizard, SpellNames.SHIELD) == Minute - 1 && Now(gm) == began + (waits ? Hour : 0) + 1 && Question(gm) == "",
                $"Shield cast in the break {(waits ? "after an hour's wait" : "at once")} is up when the fight begins, in the round after it (W11)", $"({Left(wizard, SpellNames.SHIELD)} rounds, clock +{Now(gm) - began}; {Question(gm)})");
        }
    }

    private static void TestTenMinutesALevel(GameManager gm, CharacterController[] party)
    {
        foreach (bool waits in new[] { false, true })
        {
            NewCampaign(gm, 3);
            CharacterController fighter = party[0], cleric = party[2];
            CampActionTests.Prepare(cleric, SpellNames.RESIST_ENERGY);
            gm.CampUI.Show();
            Click(gm, "CampWait");
            Do(gm, "cast", cleric, "Resist Energy: cold", Name(fighter));
            bool Up() => fighter.Stats.ActiveResistEnergyEffects.Count > 0;
            Click(gm, "CampGoOn");
            Assert(Question(gm) == "" && Now(gm) == Hour && Up(), "A spell of ten minutes per level cast in the morning's last minute is up in the first fight", Question(gm));
            WinFight(gm);
            Assert(Up(), "and after it");
            if (waits)
            {
                Click(gm, "CampWait");
                Click(gm, "CampWait2");
                Assert(Question(gm).Contains("Resist Energy") && Question(gm).Contains(Name(fighter)) && Up(), "\"Wait\" says that it will be over", Question(gm));
                Click(gm, "CampAskYes");
            }
            Click(gm, "CampGoOn");
            Assert(gm.Campaign.Stage == LoopStage.Fight && Up() == !waits, waits ? "When the party waits to the last minute it is gone in the second fight" : "When the party sets out at once it is up in the second fight (W10)",
                string.Join(", ", PartyCards.Running(fighter).Select(r => r.Name + " " + r.Rounds)));
        }
    }

    /// <summary>The question names who loses hit points in the time it is about, by his state (PHB p.145-146), and nobody else.</summary>
    private static void TestWhoLosesHitPoints(GameManager gm, CharacterController[] party)
    {
        NewBreak(gm);
        CharacterController fighter = party[0], rogue = party[1];
        fighter.Stats.CurrentHP = -4;
        fighter.Stabilize("nobody");
        fighter.Stats.StabilizedWithHelp = false;
        gm.CampUI.Show();
        long before = Now(gm);
        Click(gm, "CampWait");
        Click(gm, "CampWait0");
        Assert(Question(gm) == "" && Now(gm) == before + 10 * Minute && fighter.Stats.CurrentHP == -4, "Ten minutes cost one who lies untended nothing, so nothing is asked", $"({Now(gm) - before}; {Question(gm)})");
        Click(gm, "CampWait");
        Click(gm, "CampWait1");
        Assert(Question(gm) == Name(fighter) + " lies untended and may lose a hit point each hour.", "An hour may", Question(gm));
        Click(gm, "CampAskNo");
        fighter.WakeFromStable();
        rogue.Stats.CurrentHP = -5;
        gm.CampUI.Show();
        Click(gm, "CampWait");
        Click(gm, "CampWait0");
        Assert(Question(gm) == Name(rogue) + " is dying and loses a hit point each round until he is stable.", "One who is dying loses them in any time; one who is awake not before dawn", Question(gm));
        Click(gm, "CampAskNo");
    }

    private static void TestHarmLasts(GameManager gm, CharacterController[] party)
    {
        NewCampaign(gm);
        CharacterController rogue = party[1];
        Click(gm, "CampGoOn");
        gm.ApplyCondition(rogue, CombatConditionType.Sickened, 50);
        WinFight(gm);
        Click(gm, "CampGoOn");
        StatusEffect sick = rogue.Stats.ActiveConditions.FirstOrDefault(c => c.Type == CombatConditionType.Sickened);
        Assert(gm.Campaign.Stage == LoopStage.Fight && sick != null && sick.RemainingRounds == 50 - Minute, "What a foe did to a hero runs on in the next fight when the party sets out at once (R24)", $"({sick?.RemainingRounds.ToString() ?? "gone"})");
    }

    private static void TestTwoHoursAtMost(GameManager gm, CharacterController[] party)
    {
        NewCampaign(gm);
        Click(gm, "CampGoOn");
        long end = Now(gm);
        WinFight(gm);
        long began = Now(gm);
        Assert(began == end + Minute, "The break begins a minute after the fight (R15)", $"({began - end})");
        Click(gm, "CampWait");
        Click(gm, "CampWait2");
        CharacterController wizard = party[3];
        gm.CampUI.Show();
        int casts = 0;
        for (Click(gm, "Camp_cast"), Pick(gm, Name(wizard)); casts < 15; casts++)
        {
            CampActionTests.Prepare(wizard, SpellNames.SHIELD);
            foreach (SpellSlot slot in wizard.Spellcasting.SpellSlots)
                slot.IsUsed = false;
            gm.CampUI.Show();
            Button shield = Picks(gm).FirstOrDefault(b => Words(b).StartsWith("Shield (", StringComparison.Ordinal));
            if (shield == null || !shield.interactable)
                break;
            shield.onClick.Invoke();
        }
        Assert(casts == Minute && Now(gm) == began + CampaignLoop.BreakRounds, "After the longest wait ten rounds of casting fill the two hours, and the eleventh is refused", $"({casts} casts, {Now(gm) - began} rounds)");
        Click(gm, "CampGoOn");
        Assert(gm.Campaign.Stage == LoopStage.Fight && Now(gm) - end == Minute + CampaignLoop.BreakRounds, "Between two fights never lies more than the minute and two hours (R24)", $"({Now(gm) - end})");
    }

    // ── The log ─────────────────────────────────────────────────────────

    private static void TestLog(GameManager gm, CharacterController[] party)
    {
        const string line = "The goblin king laughs.";
        List<string> Log() => gm.CombatUI.GetComponent<CombatLogPanel>().GetAllMessages();
        NewCampaign(gm);
        Click(gm, "CampGoOn");
        gm.CombatUI.ShowCombatLog(line);
        WinFight(gm);
        Assert(Log().Exists(l => l.Contains(line)) && TextOf(gm, "CampLog").Contains(line), "A campaign's screen shows the log of the fight just won", TextOf(gm, "CampLog"));
        for (int i = 0; i < 200; i++)
            gm.CombatUI.ShowCombatLog("line " + i);
        gm.CampUI.Show();
        Assert(TextOf(gm, "CampLog").Split('\n').Length == 60 && TextOf(gm, "CampLog").Contains("line 199"), "of a long one the end", TextOf(gm, "CampLog").Split('\n').Length + " lines");
        for (int i = 0; i < 60; i++)
            gm.CombatUI.ShowCombatLog($"blow {i} " + new string('x', 1000));
        gm.CampUI.Show();
        string log = TextOf(gm, "CampLog");
        Assert(log.Length <= 12000 && log.Length > 9000 && log.Contains("blow 59 ") && log.Split('\n')[0].Contains("blow "), "and of long messages no more than one text can draw, whole ones with the newest", $"({log.Length} letters)");

        gm.StartNewPartyAfterDefeat();
        gm.BeginSession(SessionMode.Skirmish);
        gm.CharacterCreationUI.CompleteWithParty(new[] { "Fighter", "Rogue", "Cleric", "Wizard" }.Select(c => ReadyMadeCharacters.Get(c, 1)).ToArray(), "CampUiTests");
        gm.CombatUI.ShowCombatLog(line);
        WinFight(gm);
        Assert(!Log().Exists(l => l.Contains(line)), "The skirmish empties it after the fight, as before");
    }
}
}
#endif
