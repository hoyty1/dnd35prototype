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
/// The purse (Purse, PurseOf; gameplay loop step 16, ITM-029): copper, silver and gold (PHB p.112), a spend that cannot be
/// paid changes nothing, and whose purse pays. Play only for the last part: the party's members, the store and the workshop
/// share one purse, a creature outside the party pays from its own by the same code, and a refund goes back where it came from.
/// </summary>
public static class PurseTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== PURSE TESTS (gameplay loop step 16) ==========");

        TestCoins();
        TestTold();
        TestFormat();
        TestOwnPurse();
        TestServiceSpendsWholeGp();

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null || gm.Economy == null)
        {
            Assert(false, "The party's purse needs Play mode with a scene GameManager and grid");
        }
        else
        {
            Random.State dice = Random.state;
            gm.Harness_KeepSession(() =>
            {
                CampaignStateTests.WithParty(gm, party => TestOnePurse(gm, party));
                CampaignStateTests.WithParty(gm, party => TestComponents(gm, party));
                CampaignStateTests.WithParty(gm, party => TestOutsider(gm, party));
                CampaignStateTests.WithParty(gm, party => TestCrafting(gm, party));
                TestNewCampaign(gm);
            });
            Random.state = dice;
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

    private static long Gp(int gp) => gp * (long)Purse.CpPerGp;

    private static SpellData Spell(string id) => SpellDatabase.GetSpell(id);

    /// <summary>Why <paramref name="caster"/> cannot cast the spell, or null.</summary>
    private static string Refusal(CharacterController caster, string spellId)
        => SpellComponentRules.Refusal(caster, Spell(spellId), new CastSource(), out _);

    /// <summary>The caster pays for one casting; returns the log line and the gp paid.</summary>
    private static string Pay(CharacterController caster, string spellId, out int gp)
        => SpellComponentRules.SpendCostlyComponents(caster, Spell(spellId), new CastSource(), new List<KeyValuePair<int, ItemData>>(), out gp);

    /// <summary>A crafting project that is ready to be made: 100 gp of materials, no XP and no days. An unknown item cannot be made.</summary>
    private static CraftingProject Project(CharacterStats crafter, bool known) => new CraftingProject
    {
        Definition = new CraftableItemDefinition
        {
            ItemId = known ? "potion_" + SpellNames.CURE_LIGHT_WOUNDS : "purse_test_no_such_item",
            DisplayName = "Purse test potion",
            RequiredFeat = CraftingFeatType.BrewPotion,
            IsDynamic = known,
            DynamicSpellId = known ? SpellNames.CURE_LIGHT_WOUNDS : null
        },
        IsValid = true,
        Crafter = crafter,
        ItemCasterLevel = 1,
        GoldCost = 100
    };

    // ── The purse alone ─────────────────────────────────────────────────

    private static void TestCoins()
    {
        var purse = new Purse();
        Assert(purse.Copper == 0 && purse.WholeGp == 0, "A new purse is empty");
        purse.Add(95);
        Assert(purse.WholeGp == 0, "95 cp are no whole gold piece");
        purse.Add(7);
        Assert(purse.Copper == 102 && purse.WholeGp == 1, "10 cp to the sp and 10 sp to the gp: 95 cp and 7 cp are 1 gp and 2 cp (PHB p.112)", $"({purse.Copper} cp)");
        Assert(purse.TrySpend(5) && purse.Copper == 97 && purse.WholeGp == 0, "A gold piece is broken to pay 5 cp", $"({purse.Copper} cp)");
        Assert(!purse.TrySpend(98) && purse.Copper == 97, "Spending more than is there changes nothing", $"({purse.Copper} cp)");
        Assert(purse.TrySpend(97) && purse.Copper == 0, "The last copper can be spent");
        Assert(purse.TrySpend(0) && purse.TrySpend(-50) && purse.Copper == 0, "Nothing to pay is paid, and a negative price gives no money", $"({purse.Copper} cp)");
        purse.Add(-50);
        purse.SetTo(-50);
        Assert(purse.Copper == 0 && new Purse(-50).Copper == 0, "A purse is never below 0", $"({purse.Copper} cp)");
        Assert(new Purse(long.MaxValue).WholeGp == int.MaxValue, "The whole gp of a huge sum do not turn negative");
    }

    private static void TestTold()
    {
        var purse = new Purse(500);
        int told = 0;
        purse.Changed += () => told++;
        purse.TrySpend(501);
        purse.TrySpend(0);
        purse.Add(0);
        purse.SetTo(500);
        Assert(told == 0, "What changes nothing is not told", $"({told})");
        purse.TrySpend(1);
        purse.Add(1);
        purse.SetTo(3);
        Assert(told == 3, "Every change is told once", $"({told})");
    }

    private static void TestFormat()
    {
        string all = string.Join(" / ", new long[] { 0, 5, 20, 320, 1234, 100, 123456700, -320 }.Select(Purse.Format));
        Assert(all == "0 gp / 5 cp / 2 sp / 3 gp 2 sp / 12 gp 3 sp 4 cp / 1 gp / 1,234,567 gp / -3 gp 2 sp", "An amount in words has only the coins there are", all);
    }

    private static void TestOwnPurse()
    {
        CharacterStats a = TestHelpers.CreateStats("Purse Loner", 3, "Wizard"), b = TestHelpers.CreateStats("Purse Other", 3, "Wizard");
        Assert(a.OwnPurse.Copper == 0, "Nobody starts with money of his own (ITM-029)");
        Assert(PurseOf.Of(a) == a.OwnPurse && PurseOf.Of(b) == b.OwnPurse && a.OwnPurse != b.OwnPurse && PurseOf.Of(null) == null,
            "Who is in no party pays from his own purse, each from another");
    }

    private static void TestServiceSpendsWholeGp()
    {
        var go = new GameObject("PurseTest_Economy");
        try
        {
            EconomyService service = go.AddComponent<EconomyService>();
            service.Initialize(null, () => null, 5);
            service.PartyGold = 3;
            Assert(service.PartyGold == 3 && service.CanAfford(3) && !service.CanAfford(4) && !service.SpendGold(4) && service.SpendGold(3) && service.PartyGold == 0,
                "EconomyService spends whole gp as before");
        }
        finally
        {
            TestHelpers.Cleanup(go);
        }
    }

    // ── The party's purse ───────────────────────────────────────────────

    private static void TestOnePurse(GameManager gm, CharacterController[] party)
    {
        Purse purse = gm.Campaign.Purse;
        Assert(party.All(c => PurseOf.Of(c.Stats) == purse && c.Stats.OwnPurse.Copper == 0), "Every member pays from the party's purse");

        purse.SetTo(Gp(500) + 50);
        Assert(gm.PartyGold == 500 && gm.Economy.PartyGold == 500, "The store sees the whole gp of the same purse", $"({gm.PartyGold}, {gm.Economy.PartyGold})");
        gm.AddGold(20);
        Assert(gm.SpendGold(70) && purse.Copper == Gp(450) + 50, "Buying and earning in gp leave the silver and copper alone", $"({Purse.Format(purse.Copper)})");
        Assert(!gm.SpendGold(451) && purse.Copper == Gp(450) + 50, "5 sp do not make up for a missing gold piece", $"({Purse.Format(purse.Copper)})");

        var told = new List<int>();
        Action<int> hear = told.Add;
        gm.OnGoldChanged += hear;
        try
        {
            PurseOf.Of(party[3].Stats).TrySpend(Gp(100));
            gm.SpendGold(50);
        }
        finally
        {
            gm.OnGoldChanged -= hear;
        }
        Assert(told.SequenceEqual(new[] { 350, 300 }), "The screens hear of what a member pays as of what the store takes", string.Join(", ", told));

        bool controllable = party[3].IsControllable;
        party[3].SetControllable(false);
        Assert(PurseOf.Of(party[3].Stats) == purse, "Who decides for a member does not change whose purse pays");
        party[3].SetControllable(controllable);

        party[0].gameObject.SetActive(false);
        Assert(PurseOf.Of(party[0].Stats) == purse, "A member who is not on the map pays from it too");
    }

    private static void TestComponents(GameManager gm, CharacterController[] party)
    {
        CharacterController cleric = party[2], wizard = party[3];
        gm.PartyGold = 180;
        Assert(Refusal(wizard, SpellNames.IDENTIFY) == null && Refusal(cleric, SpellNames.CONSECRATE) == null,
            "With 180 gp the wizard can pay for Identify and the cleric for Consecrate (PHB p.243, p.212)",
            Refusal(wizard, SpellNames.IDENTIFY) + " / " + Refusal(cleric, SpellNames.CONSECRATE));
        string first = Pay(wizard, SpellNames.IDENTIFY, out int pearl);
        string second = Pay(cleric, SpellNames.CONSECRATE, out int dust);
        Assert(pearl == 100 && dust == 50 && gm.PartyGold == 30, "Both pay from the one purse", $"({pearl}, {dust}, {gm.PartyGold} gp left)");
        Assert(first != null && first.EndsWith("(80 gp of components left).") && second != null && second.EndsWith("(30 gp of components left)."),
            "The second payer sees what the first has left", first + " / " + second);
        Assert(Refusal(cleric, SpellNames.CONSECRATE) == SpellComponentRules.ReasonNoCostlyComponent, "What the wizard has spent the cleric cannot spend again (PHB p.174)");
        gm.AddGold(20);
        Assert(Refusal(cleric, SpellNames.CONSECRATE) == null, "Money the party finds pays for a component");

        SpellComponentRules.RefundCostlyComponents(cleric, null, dust);
        Assert(gm.PartyGold == 100 && cleric.Stats.OwnPurse.Copper == 0, "A cancelled cast's money goes back to the party's purse", $"({gm.PartyGold} gp)");
    }

    private static void TestOutsider(GameManager gm, CharacterController[] party)
    {
        CharacterController npc = null;
        try
        {
            npc = TestHelpers.CreateCharacter("PurseTest_Npc", "Wizard", level: 5, intelligence: 16);
            npc.SetTeam(CharacterTeam.Enemy);
#pragma warning disable CS0618 // ItemIDs constants
            npc.GetInventoryData().AddItem(ItemDatabase.CloneItem(ItemIDs.COMPONENT_SPELL_POUCH));
#pragma warning restore CS0618
            gm.PartyGold = 1000;
            Assert(PurseOf.Of(npc.Stats) == npc.Stats.OwnPurse && Refusal(npc, SpellNames.IDENTIFY) == SpellComponentRules.ReasonNoCostlyComponent,
                "An enemy without money cannot pay for Identify, whatever the party has", Refusal(npc, SpellNames.IDENTIFY));
            npc.Stats.OwnPurse.Add(Gp(120));
            Assert(Refusal(npc, SpellNames.IDENTIFY) == null, "With 120 gp of its own it can", Refusal(npc, SpellNames.IDENTIFY));
            string log = Pay(npc, SpellNames.IDENTIFY, out int paid);
            Assert(paid == 100 && npc.Stats.OwnPurse.Copper == Gp(20) && gm.PartyGold == 1000 && log != null && log.EndsWith("(20 gp of components left)."),
                "It pays from its own purse by the same line of code", $"({paid}, {Purse.Format(npc.Stats.OwnPurse.Copper)}, {gm.PartyGold} gp; {log})");
            SpellComponentRules.RefundCostlyComponents(npc, null, paid);
            Assert(npc.Stats.OwnPurse.Copper == Gp(120) && gm.PartyGold == 1000, "and gets a refund back into it", Purse.Format(npc.Stats.OwnPurse.Copper));
            npc.SetTeam(CharacterTeam.Player);
            npc.SetControllable(true);
            Assert(PurseOf.Of(npc.Stats) == npc.Stats.OwnPurse, "One who fights for the party without belonging to it does not get into its purse");
        }
        finally
        {
            TestHelpers.DestroyCharacters(npc);
        }
    }

    private static void TestCrafting(GameManager gm, CharacterController[] party)
    {
        CharacterStats cleric = party[2].Stats;
        bool debug = CraftingValidator.DebugMode;
        CraftingValidator.DebugMode = false;
        try
        {
            gm.PartyGold = 99;
            Assert(!CraftingExecutor.Execute(Project(cleric, true), null).Success && gm.PartyGold == 99, "With 99 gp nothing for 100 gp is made", $"({gm.PartyGold} gp)");
            gm.PartyGold = 250;
            CraftingExecutor.CraftingResult made = CraftingExecutor.Execute(Project(cleric, true), null);
            Assert(made.Success && gm.PartyGold == 150, "The party's gold pays for what a member crafts", $"({made.Message}; {gm.PartyGold} gp)");
            Assert(!CraftingExecutor.Execute(Project(cleric, false), null).Success && gm.PartyGold == 150, "and comes back when nothing is made", $"({gm.PartyGold} gp)");
        }
        finally
        {
            CraftingValidator.DebugMode = debug;
        }
    }

    private static void TestNewCampaign(GameManager gm)
    {
        Purse purse = gm.Campaign.Purse;
        purse.SetTo(7);
        gm.BeginSession(SessionMode.Skirmish);
        Assert(gm.Campaign.Purse == purse && purse.Copper == Gp(1000), "A new campaign fills the same purse, the old copper gone", Purse.Format(purse.Copper));
    }
}
}
#endif
