#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Tests.Campaign;
using Tests.Scenarios;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Tests.UI
{
/// <summary>
/// The level a new party starts at (CharacterCreationUI.StartingLevel; gameplay loop step 18): Play Now!, Quick Start and a
/// party of ready-made heroes and heroes built step by step give four characters of 1st level with 0 XP and no level waiting
/// in a campaign (PHB p.22, Table 3-2), and in the skirmish the 3rd-level party of before, field by field. Also the texts of
/// the creation screens that named 3rd-level numbers (UI-070), Quick Start's eleven classes and its party of four in a
/// campaign, and heroes of one class with a name and a record of their own. Everything goes through the buttons. Play only
/// (a scene GameManager, grid and canvas): the party slots hold the suite's own characters, session and screens are put back.
/// </summary>
public static class CampaignCreationTests
{
    private static readonly string[] PlayNow = { "Fighter", "Rogue", "Cleric", "Wizard" };
    private const int Human = 6, HalfOrc = 4; // the race buttons

    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== CAMPAIGN CREATION TESTS (gameplay loop step 18, UI-070) ==========");

        TestNames();
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null || gm.CharacterCreationUI == null || gm.StartMenuUI == null)
        {
            Assert(false, "Campaign creation tests need Play mode with the scene's GameManager, grid and screens");
        }
        else
        {
            Random.State dice = Random.state;
            gm.Harness_KeepScreens(() => gm.Harness_KeepSession(() => CampaignStateTests.WithParty(gm, party =>
            {
                TestRecordsOfTheMode(gm);
                foreach (SessionMode mode in new[] { SessionMode.Campaign, SessionMode.Skirmish })
                {
                    TestPlayNow(gm, party, mode);
                    TestQuickStart(gm, party, mode);
                    TestSheets(gm, mode);
                    TestMixedParty(gm, party, mode);
                }
            })));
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

    private static void AssertEq(string got, string want, string testName) => Assert(got == want, testName, $"\n    got      {got}\n    expected {want}");

    // ── Helpers ─────────────────────────────────────────────────────────

    /// <summary>A mouse click on the newest button of that name that is shown (a rebuilt window's old ones go at the frame's end).</summary>
    private static bool Click(GameManager gm, string name)
    {
        Button button = gm.StartMenuUI.transform.GetComponentsInChildren<Button>(false).LastOrDefault(b => b.name == name);
        if (button == null || !button.interactable)
        {
            Assert(false, $"The button {name} can be pressed", button == null ? "(not shown)" : "(greyed out)");
            return false;
        }
        button.onClick.Invoke();
        return true;
    }

    private static string ShownText(GameManager gm, string name)
        => gm.StartMenuUI.transform.GetComponentsInChildren<Text>(false).LastOrDefault(t => t.name == name)?.text ?? "";

    /// <summary>The window Quick Start shows, or null when it is shut.</summary>
    private static Transform QuickStartWindow(GameManager gm)
    {
        Transform overlay = gm.StartMenuUI.transform.Find("QSOverlay");
        return overlay != null && overlay.gameObject.activeSelf ? overlay.GetChild(overlay.childCount - 1) : null;
    }

    private static void Begin(GameManager gm, SessionMode mode)
    {
        gm.StartNewPartyAfterDefeat();
        Click(gm, mode == SessionMode.Campaign ? "NewCampaign" : "Skirmish");
    }

    private static int LevelOf(SessionMode mode) => mode == SessionMode.Campaign ? 1 : 3;

    /// <summary>Every public field of a creation record, to compare two of them.</summary>
    private static string Dump(CharacterCreationData data)
        => string.Join("; ", typeof(CharacterCreationData).GetFields(BindingFlags.Public | BindingFlags.Instance).Select(f => f.Name + "=" + Show(f.GetValue(data))));

    private static string Show(object value)
    {
        switch (value)
        {
            case null: return "null";
            case string text: return text;
            case RaceData race: return race.RaceName;
            case IDictionary map: return string.Join(",", map.Keys.Cast<object>().Select(k => k + ":" + map[k]));
            case IEnumerable list: return string.Join(",", list.Cast<object>());
            default: return value.GetType().IsPrimitive || value is Enum ? value.ToString() : JsonUtility.ToJson(value);
        }
    }

    private static string Names(GameManager gm) => string.Join(", ", gm.Campaign.Members.Select(m => m.Name));

    /// <summary>Four members of the mode's level, with exactly the XP of that level and no level waiting.</summary>
    private static void CheckParty(GameManager gm, CharacterController[] party, SessionMode mode, string how)
    {
        int level = LevelOf(mode), xp = mode == SessionMode.Campaign ? 0 : 3000;
        Assert(gm.Mode == mode && gm.WaitingForEncounterSelection && gm.Campaign.Members.Count == 4 && party.All(c => c.Stats != null && gm.Campaign.MemberOf(c) != null),
            $"{how}, {mode}: four members wait at the encounter list", $"({gm.Mode}, {Names(gm)})");
        Assert(party.All(c => c.Stats != null && c.Stats.Level == level && c.Stats.GetHitDice() == level && c.Stats.PendingLevelUps == 0 && c.Stats.ExperiencePoints == xp),
            $"{how}, {mode}: all of level {level}, {xp} XP, no level waiting",
            string.Join(", ", party.Where(c => c.Stats != null).Select(c => $"{c.Stats.CharacterName} {c.Stats.Level} ({c.Stats.PendingLevelUps} waiting, {c.Stats.ExperiencePoints} XP)")));
    }

    // ── Tests ───────────────────────────────────────────────────────────

    private static void TestNames()
    {
        AssertEq(ReadyMadeCharacters.FreeName("Aldric", new string[0]), "Aldric", "A free name stays");
        AssertEq(ReadyMadeCharacters.FreeName("Aldric", new[] { "Lyra", "Aldric" }), "Aldric II", "A taken name gets a number");
        AssertEq(ReadyMadeCharacters.FreeName("Aldric", new[] { "aldric", "Aldric II", "Aldric III", "Aldric IV" }), "Aldric 5", "And the next free one");
        ClassRegistry.Init();
        Assert(ReadyMadeCharacters.Classes.All(c => !ClassRegistry.GetClass(c).InfoText.Contains("BAB: +")), "No class card shows the base attack of one level");
    }

    private static void TestRecordsOfTheMode(GameManager gm)
    {
        foreach (SessionMode mode in new[] { SessionMode.Campaign, SessionMode.Skirmish, SessionMode.Campaign })
        {
            Begin(gm, mode);
            CharacterCreationData[] records = gm.CharacterCreationUI.CreatedCharacters;
            Assert(gm.CharacterCreationUI.StartingLevel == LevelOf(mode) && records.Length == 4 && records.Distinct().Count() == 4
                   && records.All(r => r.CharacterLevel == 1 && r.TargetLevel == LevelOf(mode)), $"The four empty records after \"{mode}\" lead to level {LevelOf(mode)}",
                string.Join(", ", records.Select(r => r.CharacterLevel + "/" + r.TargetLevel)));
        }
    }

    private static void TestPlayNow(GameManager gm, CharacterController[] party, SessionMode mode)
    {
        Begin(gm, mode);
        Click(gm, "VeryQuickStartBtn");
        CheckParty(gm, party, mode, "Play Now!");
        for (int i = 0; i < PlayNow.Length; i++)
            AssertEq(Dump(gm.CharacterCreationUI.CreatedCharacters[i]), Dump(ReadyMadeCharacters.Get(PlayNow[i], LevelOf(mode))),
                $"Play Now!, {mode}: the ready-made {PlayNow[i]}, field by field");
    }

    private static void TestQuickStart(GameManager gm, CharacterController[] party, SessionMode mode)
    {
        Begin(gm, mode);
        Click(gm, "QuickStartBtn");
        AssertEq(QuickStartWindow(gm)?.name, mode == SessionMode.Campaign ? "QSSlotPanel" : "QSPartySizePanel",
            mode == SessionMode.Campaign ? "A campaign is not asked for the party's size" : "The skirmish still asks for the party's size");
        if (mode == SessionMode.Campaign)
        {
            Click(gm, "QSSlotBack");
            Assert(QuickStartWindow(gm) == null, "Back from the slots leaves Quick Start");
        }
        Click(gm, "QSSlotBtn0", mode);
        string[] offered = QuickStartWindow(gm).GetComponentsInChildren<Button>().Select(b => b.name).Where(n => n.StartsWith("QSClass_", StringComparison.Ordinal))
            .Select(n => n.Substring("QSClass_".Length)).ToArray();
        AssertEq(string.Join(",", offered), string.Join(",", ReadyMadeCharacters.Classes), $"Quick Start, {mode}: all eleven classes are offered");

        Pick(gm, party, mode, new[] { "Rogue", "Cleric", "Wizard", "Monk" }, "Lyra, Theron, Elara, Kira");
        Pick(gm, party, mode, new[] { "Barbarian", "Paladin", "Bard", "Druid" }, "Grok, Corrin, Lyric, Ashara");
        Pick(gm, party, mode, new[] { "Fighter", "Fighter", "Sorcerer", "Ranger" }, "Aldric, Aldric II, Kael, Kael II");
        Assert(party[0].Stats != party[1].Stats && party[0].InventoryComp != party[1].InventoryComp, $"Quick Start, {mode}: the two fighters share nothing");

        // The name follows the slots before it.
        Begin(gm, mode);
        Choose(gm, 0, "Fighter", mode);
        Choose(gm, 1, "Fighter", mode);
        Click(gm, "QSSlotBtn0");
        Click(gm, "QSClass_Rogue");
        Click(gm, "QSPreviewCancel");
        Assert(ShownLabel(gm, "QSSlotBtn1").StartsWith("Aldric —", StringComparison.Ordinal), $"Quick Start, {mode}: without the first fighter the second has the plain name",
            ShownLabel(gm, "QSSlotBtn1"));
        Assert(!QuickStartWindow(gm).GetComponentsInChildren<Button>().Last(b => b.name == "QSStartGame").interactable, "And the empty slot holds the start back");
    }

    private static string ShownLabel(GameManager gm, string button)
        => QuickStartWindow(gm).GetComponentsInChildren<Button>().Last(b => b.name == button).GetComponentInChildren<Text>().text;

    /// <summary>Presses <paramref name="name"/> in Quick Start's list of slots, which it opens first when it is shut.</summary>
    private static void Click(GameManager gm, string name, SessionMode mode)
    {
        if (QuickStartWindow(gm) == null)
            Click(gm, "QuickStartBtn");
        if (mode == SessionMode.Skirmish && QuickStartWindow(gm).name == "QSPartySizePanel")
            Click(gm, "QSSize4");
        Click(gm, name);
    }

    private static void Choose(GameManager gm, int slot, string cls, SessionMode mode)
    {
        Click(gm, "QSSlotBtn" + slot, mode);
        Click(gm, "QSClass_" + cls);
        Click(gm, "QSPreviewConfirm");
    }

    private static void Pick(GameManager gm, CharacterController[] party, SessionMode mode, string[] classes, string names)
    {
        Begin(gm, mode);
        for (int i = 0; i < classes.Length; i++)
            Choose(gm, i, classes[i], mode);
        Click(gm, "QSStartGame");
        string how = "Quick Start (" + string.Join(", ", classes) + ")";
        CheckParty(gm, party, mode, how);
        AssertEq(Names(gm), names, $"{how}, {mode}: everybody has a name of his own");
        CharacterCreationData[] records = gm.CharacterCreationUI.CreatedCharacters;
        Assert(records.Distinct().Count() == 4, $"{how}, {mode}: each slot has its own record");
        for (int i = 0; i < classes.Length; i++)
        {
            CharacterCreationData want = ReadyMadeCharacters.Get(classes[i], LevelOf(mode));
            want.CharacterName = records[i].CharacterName;
            AssertEq(Dump(records[i]), Dump(want), $"{how}, {mode}: the ready-made {classes[i]}, field by field");
            SpellcastingComponent casting = party[i].Spellcasting;
            if (classes[i] == "Bard" || classes[i] == "Sorcerer")
                Assert(casting != null && casting.KnownSpells.Count > 0 && casting.KnownSpells.All(s => casting.CanCast(s)), $"{how}, {mode}: the {classes[i]} can cast every spell he knows (SPL-578)",
                    casting == null ? "no spells" : string.Join(", ", casting.KnownSpells.Where(s => !casting.CanCast(s)).Select(s => s.SpellId)));
        }
    }

    /// <summary>The preview's saves and spell line are those of the level (PHB p.22, Table 3-1; p.31, Table 3-6; p.35, Table 3-8).</summary>
    private static void TestSheets(GameManager gm, SessionMode mode)
    {
        bool first = mode == SessionMode.Campaign;
        Begin(gm, mode);
        foreach (string cls in new[] { "Fighter", "Cleric", "Druid", "Wizard" })
        {
            Click(gm, "QSSlotBtn0", mode);
            Click(gm, "QSClass_" + cls);
            string sheet = ShownText(gm, "QSSheetText");
            Assert(sheet.Contains($", Level {LevelOf(mode)}\n"), $"{mode}: the {cls}'s sheet names his level", sheet);
            if (cls == "Fighter")
                Assert(sheet.Contains(first ? "Fortitude: +5   (base 2 " : "Fortitude: +6   (base 3 ") && sheet.Contains(first ? "Reflex: +1   (base 0 " : "Reflex: +2   (base 1 ")
                       && sheet.Contains(first ? "Will: +0   (base 0 " : "Will: +1   (base 1 "),
                    $"{mode}: the fighter's saves are those of level {LevelOf(mode)}", sheet);
            string line = first ? "Prepares from full 1st level spell list" : "Prepares from full 1st & 2nd level spell list";
            bool wholeList = cls == "Cleric" || cls == "Druid";
            Assert(wholeList ? sheet.Contains(line) : !sheet.Contains("Prepares from full"), $"{mode}: the {cls}'s sheet {(wholeList ? "names the levels of his slots" : "has no such line")}", sheet);
            Click(gm, "QSPreviewCancel");
        }
    }

    /// <summary>
    /// Two ready-made rogues and a fighter, with a hero built step by step after the first: a human fighter, in the skirmish
    /// a half-orc barbarian, who has fewer feats to pick (the feat list's old rows stay to the frame's end, so each build of
    /// it takes longer than the last).
    /// </summary>
    private static void TestMixedParty(GameManager gm, CharacterController[] party, SessionMode mode)
    {
        bool campaign = mode == SessionMode.Campaign;
        int choices = 0;
        ILevelUpDecider before = ScenarioHooks.LevelUpDecider;
        ScenarioHooks.LevelUpDecider = new CampaignPolicy(null, _ => choices++);
        CharacterCreationData[] records;
        try
        {
            Begin(gm, mode);
            Ready(gm, "Rogue");
            records = gm.CharacterCreationUI.CreatedCharacters;
            if (campaign)
                BuildHero(gm, Human, "Fighter", new[] { "Toughness", "Iron Will" }, "Improved Initiative", "Lyra II");
            else
                BuildHero(gm, HalfOrc, "Barbarian", new[] { "Toughness" }, null, "Lyra II");
            Ready(gm, "Rogue");
            Ready(gm, "Fighter");
        }
        finally
        {
            ScenarioHooks.LevelUpDecider = before;
        }

        CheckParty(gm, party, mode, "A mixed party");
        AssertEq(Names(gm), "Lyra, Lyra II, Lyra III, Aldric", $"A mixed party, {mode}: everybody has a name of his own");
        Assert(records[1].CharacterLevel == 1 && records[1].TargetLevel == LevelOf(mode), $"A mixed party, {mode}: the built hero starts at 1st level and goes to {LevelOf(mode)}",
            $"({records[1].CharacterLevel}, {records[1].TargetLevel})");
        Assert(campaign ? choices == 0 : choices > 0, $"A mixed party, {mode}: {(campaign ? "nobody is asked for a level-up" : "the levels to 3rd are taken before the first fight")}",
            $"({choices} choices)");
    }

    private static void Ready(GameManager gm, string cls)
    {
        Click(gm, "PremadeBtn");
        Click(gm, "Premade_" + cls);
    }

    /// <summary>One hero through every step of creation, with the dice as they fall and his skill points left over.</summary>
    private static void BuildHero(GameManager gm, int race, string cls, string[] feats, string bonusFeat, string name)
    {
        Click(gm, "RollBtn");
        Click(gm, "AcceptBtn");
        for (int i = 0; i < 6; i++)
        {
            Click(gm, "RollVal" + i);
            Click(gm, "StatSlot" + i);
        }
        Click(gm, "ConfirmAssign");
        Click(gm, "Race" + race);
        Click(gm, "ConfirmRace");
        Click(gm, "Select" + cls);
        Click(gm, "ConfirmClass");
        Click(gm, "Align4"); // neutral, open to both classes
        Click(gm, "ConfirmAlign");
        Click(gm, "SkipDeity");
        Click(gm, "ConfirmBtn"); // the skills

        if (race == Human)
            Assert(ShownText(gm, "Title").Contains("(2 total)") && ShownText(gm, "Subtitle").StartsWith("Includes 1 general feat + 1 bonus human feat", StringComparison.Ordinal),
                "UI-070: the human is told of the two feats he picks (PHB p.13, p.22)", ShownText(gm, "Subtitle"));
        foreach (string feat in feats)
            PickFeat(gm, feat);
        Click(gm, "ConfirmBtn");
        if (bonusFeat != null)
        {
            PickFeat(gm, bonusFeat);
            Click(gm, "ConfirmBtn");
        }
        InputField input = gm.StartMenuUI.transform.GetComponentsInChildren<InputField>(false).LastOrDefault(f => f.name == "NameInput");
        AssertEq(input != null ? input.text : "(no review)", name, $"The {cls}'s suggested name is free");
        Click(gm, "CreateBtn");
    }

    private static void PickFeat(GameManager gm, string feat)
    {
        Button button = gm.StartMenuUI.transform.GetComponentsInChildren<Button>(false).LastOrDefault(b => b.name == "SelectBtn" && b.transform.parent.name == "FeatRow_" + feat);
        Assert(button != null && button.interactable, $"{feat} can be picked");
        if (button != null)
            button.onClick.Invoke();
    }
}
}
#endif
