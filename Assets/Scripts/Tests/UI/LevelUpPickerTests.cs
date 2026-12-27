using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DND35e.Identifiers;
using UnityEngine;
using UnityEngine.UI;

namespace Tests.UI
{
/// <summary>
/// The feat and spell pickers of character creation and level-up, driven through their own buttons on a canvas of the
/// suite's own. Checks:
/// UI-069 (PHB p.59, p.41): the level-up feat picker shows no Cancel button (creation keeps it) and Confirm goes on with
/// the level-up; a monk who has both feats of a bonus list goes on with no pick, one who has one picks the other;
/// PHB p.87: Confirm tests the prerequisites of the picks again, so Cleave without its Power Attack is refused;
/// CHR-203 (PHB p.101): Toughness picked at a level-up raises current hit points with the maximum, twice for two takings;
/// SPL-531 (PHB p.28, Table 3-5; p.54, Table 3-17): each new spell known of a sorcerer or bard belongs to one spell level,
/// a pick over a level's number is refused in the picker, and a spell refused by SpontaneousCastingData joins no list;
/// SPL-529 (PHB p.59): the picker counts as known only what the advancing class knows, not another class's spells;
/// UI-003: the creation picker asks for the table's numbers (a 1st-level bard: four 0-level spells and none of 1st);
/// CHR-116 (1): a wizard with nothing left to learn is not asked for spells;
/// CHR-215 (PHB p.12, p.87): the creation feat step tests prerequisites on scores with one racial adjustment.
/// Needs Play mode (the pickers rebuild their rows with Destroy).
/// </summary>
public static class LevelUpPickerTests
{
    private static int _passed;
    private static int _failed;
    private static readonly List<GameObject> _built = new List<GameObject>();

    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== LEVEL-UP PICKER TESTS (UI-069, SPL-531, CHR-215, CHR-203) ==========");

        if (!Application.isPlaying)
        {
            Assert(false, "The suite needs Play mode");
            return;
        }

        RaceDatabase.Init();
        ClassRegistry.Init();
        FeatDefinitions.Init();
        ItemDatabase.Init();
        SpellDatabase.Init();

        Run(TestLevelUpFeatPickerHasNoCancel);
        Run(TestConfirmTestsPrerequisitesAgain);
        Run(TestMonkBonusListEmptyOrShort);
        Run(TestToughnessRaisesCurrentHitPoints);
        Run(TestSorcererPicksPerSpellLevel);
        Run(TestBardPicksPerSpellLevel);
        Run(TestRefusedSpellJoinsNoList);
        Run(TestMulticlassPicksFromOwnList);
        Run(TestCreationSpellCounts);
        Run(TestWizardWithNothingToLearn);
        Run(TestCreationFeatStepScores);

        Debug.Log($"====== Level-up picker results: {_passed} passed, {_failed} failed ======");
    }

    private static void Run(System.Action test)
    {
        try { test(); }
        finally
        {
            foreach (GameObject go in _built)
                if (go != null) Object.DestroyImmediate(go);
            _built.Clear();
        }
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

    // ========== HELPERS ==========

    private static GameObject Track(GameObject go)
    {
        _built.Add(go);
        return go;
    }

    private static Canvas NewCanvas() => Track(new GameObject("LevelUpPickerTest_Canvas", typeof(RectTransform))).AddComponent<Canvas>();

    private static CharacterController NewCharacter(string cls, int level, int str = 10, int dex = 14, int intelligence = 10, int cha = 10)
    {
        GameObject go = Track(new GameObject("LevelUpPickerTest_" + cls));
        CharacterController controller = go.AddComponent<CharacterController>();
        var stats = new CharacterStats(
            name: "Picker " + cls, level: level, characterClass: cls,
            str: str, dex: dex, con: 12, wis: 10, intelligence: intelligence, cha: cha,
            bab: 0, armorBonus: 0, shieldBonus: 0,
            damageDice: 4, damageCount: 1, bonusDamage: 0,
            baseSpeed: 6, atkRange: 1, baseHitDieHP: 6 * level, raceName: "Human");
        controller.Stats = stats;
        return controller;
    }

    private static SpellcastingComponent GiveSpells(CharacterController controller, params string[] known)
    {
        SpellcastingComponent sc = controller.gameObject.AddComponent<SpellcastingComponent>();
        sc.SelectedSpellIds = known.ToList();
        sc.Init(controller.Stats);
        return sc;
    }

    private static void SetClassLevel(CharacterController controller, string cls, int level)
    {
        controller.Stats.ClassLevels = new List<ClassLevelEntry> { new ClassLevelEntry(cls, level) };
        controller.Stats.InvalidateClassLevelCache();
    }

    private static void AddClassLevel(CharacterController controller, string first, string second)
    {
        controller.Stats.ClassLevels = new List<ClassLevelEntry> { new ClassLevelEntry(first, 1), new ClassLevelEntry(second, 1) };
        controller.Stats.InvalidateClassLevelCache();
    }

    /// <summary>The button <paramref name="name"/> under the object <paramref name="parent"/> of the canvas, the newest one (old rows die at the frame's end).</summary>
    private static Button FindButton(Canvas canvas, string parent, string name)
        => canvas.GetComponentsInChildren<Button>(true).LastOrDefault(b => b.name == name && (parent == null || b.transform.parent.name == parent));

    /// <summary>A mouse click: only an active, interactable button reacts.</summary>
    private static bool Click(Button button)
    {
        if (button == null || !button.gameObject.activeInHierarchy || !button.interactable) return false;
        button.onClick.Invoke();
        return true;
    }

    private static Button FeatButton(Canvas canvas, string feat) => FindButton(canvas, "FeatRow_" + feat, "SelectBtn");
    private static Button SpellButton(Canvas canvas, string spellId) => FindButton(canvas, "Row_" + spellId, "SelBtn");
    private static Button SpellConfirm(SpellSelectionUI ui) => (Button)typeof(SpellSelectionUI).GetField("_confirmButton", Private).GetValue(ui);

    private static List<string> SpellIds(string cls, int level) => SpellDatabase.GetSpellsForClassAtLevel(cls, level).Select(s => s.SpellId).ToList();

    /// <summary>Starts the real level-up flow (no skills, no spells) on a picker of the suite's own.</summary>
    private static FeatSelectionUI StartFeatLevelUp(Canvas canvas, CharacterController character, LevelUpData data, System.Action onComplete)
    {
        FeatSelectionUI picker = canvas.gameObject.AddComponent<FeatSelectionUI>();
        picker.BuildUI(canvas);
        CharacterCreationManager manager = canvas.gameObject.AddComponent<CharacterCreationManager>();
        typeof(CharacterCreationManager).GetField("_featSelectionUI", Private).SetValue(manager, picker);
        data.Character = character;
        data.NeedsFeat = true;
        LevelUpFlow.RunChoices(new LevelUpSession { Character = character, Data = data }, new UiLevelUpDecider(manager), onComplete);
        return picker;
    }

    // ========== FEATS ==========

    private static void TestLevelUpFeatPickerHasNoCancel()
    {
        Canvas canvas = NewCanvas();
        CharacterController fighter = NewCharacter("Fighter", 3, str: 15);
        bool done = false;
        FeatSelectionUI picker = StartFeatLevelUp(canvas, fighter, new LevelUpData { GeneralFeatsToSelect = 1 }, () => done = true);

        Button cancel = FindButton(canvas, "FeatPanel", "CancelBtn");
        Assert(picker.IsOpen && !done, "UI-069: the level-up feat picker opens and the level-up waits for it");
        Assert(cancel != null && !cancel.gameObject.activeInHierarchy, "UI-069: the level-up feat picker shows no Cancel button");
        Assert(!Click(cancel) && picker.IsOpen, "UI-069: nothing but Confirm closes the level-up feat picker");
        Assert(!Click(FindButton(canvas, "FeatPanel", "ConfirmBtn")) && !done, "UI-069: Confirm waits for the pick");
        Assert(Click(FeatButton(canvas, "Power Attack")) && Click(FindButton(canvas, "FeatPanel", "ConfirmBtn")), "UI-069: a feat is picked and confirmed");
        Assert(done && !picker.IsOpen && fighter.Stats.HasOwnFeat("Power Attack"), "UI-069: the confirmed feat is learned and the level-up goes on");

        picker.OpenForSelection(fighter.Stats, 1);
        Assert(cancel != null && cancel.gameObject.activeInHierarchy && Click(cancel) && !picker.IsOpen,
            "UI-069: outside a level-up (creation, with its Back button) Cancel is there again");
    }

    /// <summary>Cleave picked on a Power Attack of the same step, which is then put back: Confirm refuses (PHB p.87, p.92).</summary>
    private static void TestConfirmTestsPrerequisitesAgain()
    {
        Canvas canvas = NewCanvas();
        CharacterController fighter = NewCharacter("Fighter", 3, str: 15);
        bool done = false;
        FeatSelectionUI picker = StartFeatLevelUp(canvas, fighter, new LevelUpData { GeneralFeatsToSelect = 2 }, () => done = true);
        Assert(!FeatButton(canvas, "Cleave").interactable && Click(FeatButton(canvas, "Power Attack")) && Click(FeatButton(canvas, "Cleave")),
            "Cleave opens with the Power Attack picked beside it");
        Assert(Click(FeatButton(canvas, "Power Attack")) && Click(FeatButton(canvas, "Iron Will")), "Power Attack is put back for Iron Will");
        Assert(Click(FindButton(canvas, "FeatPanel", "ConfirmBtn")) && picker.IsOpen && !done && !fighter.Stats.HasOwnFeat("Cleave"),
            "Confirm refuses Cleave without Power Attack, and nothing is learned");
        Assert(Click(FeatButton(canvas, "Iron Will")) && Click(FeatButton(canvas, "Power Attack")) && Click(FindButton(canvas, "FeatPanel", "ConfirmBtn"))
               && done && fighter.Stats.HasOwnFeat("Cleave") && fighter.Stats.HasOwnFeat("Power Attack"), "With Power Attack again both are learned");
    }

    private static void TestMonkBonusListEmptyOrShort()
    {
        Canvas canvas = NewCanvas();
        CharacterController monk = NewCharacter("Monk", 2);
        monk.Stats.AddFeat("Combat Reflexes");
        monk.Stats.AddFeat("Deflect Arrows");
        int feats = monk.Stats.Feats.Count;
        bool done = false;
        FeatSelectionUI picker = StartFeatLevelUp(canvas, monk, new LevelUpData { MonkBonusFeatLevelToSelect = 2 }, () => done = true);
        Assert(done && !picker.IsOpen && monk.Stats.Feats.Count == feats,
            "UI-069: a monk with both 2nd-level bonus feats goes on without a pick (PHB p.41, delegated RAW reading)");

        Canvas other = NewCanvas();
        CharacterController second = NewCharacter("Monk", 2);
        second.Stats.AddFeat("Combat Reflexes");
        done = false;
        picker = StartFeatLevelUp(other, second, new LevelUpData { MonkBonusFeatLevelToSelect = 2 }, () => done = true);
        Assert(picker.IsOpen && !done && FeatButton(other, "Combat Reflexes") == null, "UI-069: a monk with one of the two is still asked, for the other");
        Assert(Click(FeatButton(other, "Deflect Arrows")) && Click(FindButton(other, "FeatPanel", "ConfirmBtn")) && done
               && second.Stats.HasOwnFeat("Deflect Arrows"), "UI-069: he takes the other feat, without its prerequisites (PHB p.41)");
    }

    private static void TestToughnessRaisesCurrentHitPoints()
    {
        Canvas canvas = NewCanvas();
        CharacterController fighter = NewCharacter("Fighter", 3);
        CharacterStats stats = fighter.Stats;
        stats.CurrentHP = stats.TotalMaxHP;
        int max = stats.TotalMaxHP;
        StartFeatLevelUp(canvas, fighter, new LevelUpData { GeneralFeatsToSelect = 1 }, null);
        Click(FeatButton(canvas, "Toughness"));
        Click(FindButton(canvas, "FeatPanel", "ConfirmBtn"));
        Assert(stats.TotalMaxHP == max + 3 && stats.CurrentHP == max + 3, "CHR-203: Toughness at a level-up gives +3 current and maximum hit points (PHB p.101)",
            $"got {stats.CurrentHP}/{stats.TotalMaxHP}, was {max}");

        Canvas other = NewCanvas();
        stats.CurrentHP = max - 5;
        StartFeatLevelUp(other, fighter, new LevelUpData { GeneralFeatsToSelect = 2 }, null);
        Click(FeatButton(other, "Toughness"));
        Click(FeatButton(other, "Toughness"));
        Click(FindButton(other, "FeatPanel", "ConfirmBtn"));
        Assert(stats.TotalMaxHP == max + 9 && stats.CurrentHP == max + 1, "CHR-203: two more takings give a wounded fighter +6, his wounds stay",
            $"got {stats.CurrentHP}/{stats.TotalMaxHP}, was {max - 5}/{max + 3}");
    }

    // ========== SPELLS ==========

    /// <summary>Sorcerer 3 to 4 (PHB p.54, Table 3-17: 5/3 to 6/3/1): one new 0-level and one new 2nd-level spell.</summary>
    private static void TestSorcererPicksPerSpellLevel()
    {
        Canvas canvas = NewCanvas();
        SpellSelectionUI ui = canvas.gameObject.AddComponent<SpellSelectionUI>();
        ui.BuildUI(canvas);
        CharacterController sorcerer = NewCharacter("Sorcerer", 3, cha: 16);
        List<string> cantrips = SpellIds("Sorcerer", 0), first = SpellIds("Sorcerer", 1).Except(SpellIds("Sorcerer", 0)).ToList(), second = SpellIds("Sorcerer", 2);
        SpellcastingComponent sc = GiveSpells(sorcerer, cantrips.Take(5).Concat(first.Take(3)).ToArray());
        SetClassLevel(sorcerer, "Sorcerer", 4);
        sc.RefreshSpellSlots();
        Assert(sc.SpontaneousData.GetAvailableSlots(0) == 1 && sc.SpontaneousData.GetAvailableSlots(1) == 0 && sc.SpontaneousData.GetAvailableSlots(2) == 1,
            "SPL-531: the new sorcerer 4 has one open 0-level and one open 2nd-level spell known");

        List<string> picked = null;
        ui.ShowForLevelUp(sorcerer, "Sorcerer", ids => picked = ids);
        string a = second[0], b = second[1], cantrip = cantrips[5];
        Assert(Click(SpellButton(canvas, a)), "SPL-531: the sorcerer picks a 2nd-level spell");
        Assert(!SpellButton(canvas, b).interactable && SpellButton(canvas, cantrip).interactable,
            "SPL-531: a second 2nd-level spell is closed, the 0-level pick is still open");
        SpellButton(canvas, b).onClick.Invoke(); // the rule itself, past the greyed-out button
        Assert(!SpellConfirm(ui).interactable, "SPL-531: two 2nd-level spells cannot be confirmed");
        Assert(Click(SpellButton(canvas, a)) && SpellButton(canvas, b).interactable, "SPL-531: taking the pick back opens the level again");
        Click(SpellButton(canvas, b));
        Assert(Click(SpellButton(canvas, cantrip)) && Click(SpellConfirm(ui)), "SPL-531: one 0-level and one 2nd-level spell are confirmed");
        Assert(picked != null && picked.Count == 2 && picked.Contains(b) && picked.Contains(cantrip), "SPL-531: the picker hands over exactly those two",
            picked == null ? "none" : string.Join(", ", picked));

        foreach (string id in picked ?? new List<string>()) sc.LearnSpellForClass("Sorcerer", id);
        Assert(sc.SpontaneousData.IsSpellKnown(b, 2) && sc.SpontaneousData.IsSpellKnown(cantrip, 0)
               && Enumerable.Range(0, 10).All(l => sc.SpontaneousData.GetAvailableSlots(l) == 0), "SPL-531: both are known and no place stays open");
    }

    /// <summary>Bard 1 to 2 with Charisma 14 (PHB p.28, Table 3-5: 4 to 5/2, the 2 because he has a bonus 1st-level spell).</summary>
    private static void TestBardPicksPerSpellLevel()
    {
        Canvas canvas = NewCanvas();
        SpellSelectionUI ui = canvas.gameObject.AddComponent<SpellSelectionUI>();
        ui.BuildUI(canvas);
        CharacterController bard = NewCharacter("Bard", 1, cha: 14);
        List<string> cantrips = SpellIds("Bard", 0), first = SpellIds("Bard", 1);
        // The fifth is the pick a 1st-level bard was once forced to make; he knows no 1st-level spell yet.
        SpellcastingComponent sc = GiveSpells(bard, cantrips.Take(4).Append(first[0]).ToArray());
        Assert(sc.SpontaneousData.GetSpellsKnownCount(1) == 0 && !sc.GetAllKnownSpells().Contains(first[0]),
            "SPL-531: a 1st-level bard's 1st-level spell is refused at creation and listed nowhere (PHB p.28)");

        SetClassLevel(bard, "Bard", 2);
        sc.RefreshSpellSlots();
        List<string> picked = null;
        ui.ShowForLevelUp(bard, "Bard", ids => picked = ids);
        Assert(Click(SpellButton(canvas, first[0])), "SPL-531: he can learn that spell at bard 2");
        Assert(Click(SpellButton(canvas, first[1])) && !SpellButton(canvas, first[2]).interactable, "SPL-531: bard 2 takes two 1st-level spells, no third");
        Assert(!Click(SpellConfirm(ui)) && Click(SpellButton(canvas, cantrips[4])) && Click(SpellConfirm(ui)) && picked != null && picked.Count == 3,
            "SPL-531: and one 0-level spell");
    }

    private static void TestRefusedSpellJoinsNoList()
    {
        CharacterController sorcerer = NewCharacter("Sorcerer", 1, cha: 16);
        List<string> first = SpellIds("Sorcerer", 1);
        SpellcastingComponent sc = GiveSpells(sorcerer, first[0], first[1]);
        sc.LearnSpellForClass("Sorcerer", first[2]);
        Assert(!sc.SpontaneousData.IsSpellKnown(first[2], 1) && !sc.GetAllKnownSpells().Contains(first[2]) && !sc.SelectedSpellIds.Contains(first[2]),
            "SPL-531: a third 1st-level spell of a sorcerer 1 (PHB p.54: two known) joins no list");
        Assert(sc.GetAllKnownSpells().Contains(first[0]) && sc.GetAllKnownSpells().Contains(first[1]), "SPL-531: the two he knows are listed");
    }

    /// <summary>A class gained at a level-up picks from its own list, whatever the character's other class knows (PHB p.59).</summary>
    private static void TestMulticlassPicksFromOwnList()
    {
        // Wizard 1, then sorcerer 1 with Charisma 16: the spellbook holds every cantrip, the sorcerer knows none yet.
        Canvas canvas = NewCanvas();
        SpellSelectionUI ui = canvas.gameObject.AddComponent<SpellSelectionUI>();
        ui.BuildUI(canvas);
        CharacterController mage = NewCharacter("Wizard", 1, intelligence: 14, cha: 16);
        List<string> cantrips = SpellIds("Wizard", 0), first = SpellIds("Wizard", 1);
        SpellcastingComponent sc = GiveSpells(mage, cantrips.Concat(first.Take(3)).ToArray());
        AddClassLevel(mage, "Wizard", "Sorcerer");
        sc.RefreshSpellSlots();
        List<string> picked = null;
        ui.ShowForLevelUp(mage, "Sorcerer", ids => picked = ids);
        Assert(ui.IsOpen && cantrips.Take(4).All(id => Click(SpellButton(canvas, id))) && !SpellButton(canvas, cantrips[4]).interactable,
            "SPL-529: a wizard who becomes a sorcerer picks four 0-level spells his spellbook holds too (PHB p.54, p.59)");
        Assert(first.Take(2).All(id => Click(SpellButton(canvas, id))) && Click(SpellConfirm(ui)) && picked != null && picked.Count == 6,
            "SPL-529: and two 1st-level spells of the spellbook");
        foreach (string id in picked ?? new List<string>()) sc.LearnSpellForClass("Sorcerer", id);
        SpontaneousCastingData sorcerer = sc.GetSpontaneousData("Sorcerer");
        Assert(sorcerer != null && sorcerer.GetSpellsKnownCount(0) == 4 && sorcerer.GetSpellsKnownCount(1) == 2,
            "SPL-529: he knows them as a sorcerer");
        Assert(sc.GetKnownSpellsForClass("Wizard").Count == cantrips.Count + 3, "SPL-529: his spellbook is as it was");

        // Cleric 1, then wizard 1: a spell of both lists, known as a cleric, still goes into the spellbook.
        Canvas other = NewCanvas();
        ui = other.gameObject.AddComponent<SpellSelectionUI>();
        ui.BuildUI(other);
        CharacterController cleric = NewCharacter("Cleric", 1, intelligence: 14);
        sc = GiveSpells(cleric, SpellIds("Cleric", 0).ToArray());
        string shared = first.FirstOrDefault(id => sc.GetKnownSpellsForClass("Cleric").Any(s => s.SpellId == id));
        AddClassLevel(cleric, "Cleric", "Wizard");
        sc.RefreshSpellSlots();
        sc.ResetKnownSpellsForClass("Wizard", keepCantrips: true); // as the level-up flow does for a first wizard level
        ui.ShowForLevelUp(cleric, "Wizard", _ => { });
        Assert(shared != null && sc.GetAllKnownSpells().Contains(shared) && Click(SpellButton(other, shared)),
            "SPL-529: a cleric who becomes a wizard may write a spell of both lists into her spellbook (PHB p.57)", $"spell {shared}");
        Assert(!SpellIds("Wizard", 0).Any(id => Click(SpellButton(other, id))), "SPL-529: the cantrips of the book are not asked for again");
    }

    private static void TestCreationSpellCounts()
    {
        AssertCreationCounts("Bard", 1, 16, 4, 0, "PHB p.28, Table 3-5: four 0-level spells, none of 1st level");
        AssertCreationCounts("Bard", 3, 16, 6, 3, "PHB p.28, Table 3-5");
        AssertCreationCounts("Sorcerer", 1, 16, 4, 2, "PHB p.54, Table 3-17");
        AssertCreationCounts("Sorcerer", 1, 10, 4, 0, "PHB p.54: Charisma 11 for a 1st-level spell");
        AssertCreationCounts("Sorcerer", 1, 9, 0, 0, "PHB p.54: Charisma 10 for a 0-level spell");
    }

    /// <summary>Opens the creation picker, clicks every spell row and confirms: exactly the numbers the class can learn come out.</summary>
    private static void AssertCreationCounts(string cls, int level, int cha, int cantrips, int first, string rule)
    {
        Canvas canvas = NewCanvas();
        SpellSelectionUI ui = canvas.gameObject.AddComponent<SpellSelectionUI>();
        ui.BuildUI(canvas);
        List<string> picked = null;
        ui.OnSpellsConfirmed = ids => picked = ids;
        ui.OpenForSorcerer(level, cha, cls);
        foreach (string id in SpellIds(cls, 0).Concat(SpellIds(cls, 1)))
            Click(SpellButton(canvas, id));
        bool confirmed = Click(SpellConfirm(ui));
        int gotCantrips = picked == null ? -1 : picked.Count(id => SpellDatabase.GetSpell(id).GetSpellLevelFor(cls) == 0);
        int gotFirst = picked == null ? -1 : picked.Count(id => SpellDatabase.GetSpell(id).GetSpellLevelFor(cls) == 1);
        Assert(confirmed && gotCantrips == cantrips && gotFirst == first, $"UI-003: a {cls} {level} with Charisma {cha} picks {cantrips}/{first} ({rule})",
            $"got {gotCantrips}/{gotFirst}");
    }

    /// <summary>A wizard 2 with Intelligence 10 has slots for cantrips only and knows them all: the level-up goes on.</summary>
    private static void TestWizardWithNothingToLearn()
    {
        Canvas canvas = NewCanvas();
        SpellSelectionUI ui = canvas.gameObject.AddComponent<SpellSelectionUI>();
        ui.BuildUI(canvas);
        CharacterController dull = NewCharacter("Wizard", 2, intelligence: 10);
        GiveSpells(dull, SpellIds("Wizard", 0).ToArray());
        List<string> picked = null;
        ui.ShowForLevelUp(dull, "Wizard", ids => picked = ids);
        Assert(picked != null && picked.Count == 0 && !ui.IsOpen, "CHR-116: a wizard with no spell left to learn is not held at the picker",
            $"open={ui.IsOpen}");

        CharacterController bright = NewCharacter("Wizard", 2, intelligence: 16);
        List<string> first = SpellIds("Wizard", 1);
        GiveSpells(bright, SpellIds("Wizard", 0).Append(first[0]).ToArray());
        picked = null;
        ui.ShowForLevelUp(bright, "Wizard", ids => picked = ids);
        Assert(ui.IsOpen && Click(SpellButton(canvas, first[1])) && Click(SpellButton(canvas, first[2])) && Click(SpellConfirm(ui))
               && picked != null && picked.Count == 2, "A wizard's two new spells may still be of one spell level (PHB p.57)");
    }

    // ========== CREATION FEAT STEP ==========

    private static void TestCreationFeatStepScores()
    {
        // Halfling Str 15 - 2 = 13: Power Attack (Str 13). Half-orc Int 15 - 2 = 13: Combat Expertise (Int 13).
        AssertFeatStep("Halfling", d => d.STR = 15, "Power Attack", true);
        AssertFeatStep("Half-Orc", d => d.INT = 15, "Combat Expertise", true);
        // Elf Dex 10 + 2 = 12: no Dodge (Dex 13). Elf Dex 11 + 2 = 13: Dodge.
        AssertFeatStep("Elf", d => d.DEX = 10, "Dodge", false);
        AssertFeatStep("Elf", d => d.DEX = 11, "Dodge", true);
        AssertFeatStep("Human", d => d.STR = 13, "Power Attack", true);
    }

    private static void AssertFeatStep(string race, System.Action<CharacterCreationData> scores, string feat, bool offered)
    {
        Canvas canvas = NewCanvas();
        FeatSelectionUI picker = canvas.gameObject.AddComponent<FeatSelectionUI>();
        picker.BuildUI(canvas);
        CharacterCreationUI creation = canvas.gameObject.AddComponent<CharacterCreationUI>();
        creation.FeatUI = picker;
        var data = new CharacterCreationData
        {
            RaceName = race, Race = RaceDatabase.GetRace(race), ClassName = "Fighter", CharacterLevel = 1,
            STR = 10, DEX = 10, CON = 10, INT = 10, WIS = 10, CHA = 10
        };
        scores(data);
        creation.CreatedCharacters[creation.CurrentCharacterIndex] = data;
        typeof(CharacterCreationUI).GetMethod("StartFeatSelection", Private).Invoke(creation, null);

        var tested = (CharacterStats)typeof(FeatSelectionUI).GetField("_stats", Private).GetValue(picker);
        data.ComputeFinalStats();
        Assert(data.Race != null && tested.STR == data.FinalSTR && tested.DEX == data.FinalDEX && tested.CON == data.FinalCON
               && tested.INT == data.FinalINT && tested.WIS == data.FinalWIS && tested.CHA == data.FinalCHA,
            $"CHR-215: the {race}'s feat step tests the scores of the character sheet (PHB p.12, Table 2-1)",
            $"got {tested.STR}/{tested.DEX}/{tested.CON}/{tested.INT}/{tested.WIS}/{tested.CHA}");
        Button button = FeatButton(canvas, feat);
        Assert(button != null && button.interactable == offered,
            $"CHR-215: {feat} is {(offered ? "offered to" : "closed for")} the {race} (Str {data.FinalSTR}, Dex {data.FinalDEX}, Int {data.FinalINT}; PHB p.87)");
    }
}
}
