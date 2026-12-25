using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DND35.AI.Knowledge;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Tests.UI
{
/// <summary>
/// The party's map (batch 17 step 16, docs/designs/fair_sight_batch17.md "The player's screen"; DC5, DC9, DC10, R16, DR23): PartyView's
/// answer for each row of the screen table, the union of the party's knowledge, the dead, the initiative strip and its Surprised
/// list, the panels, tooltip and icons of a stranger, and the token itself, live and while a group is recorded (captured when the
/// rules run). Under open information everything is as before. Play mode only (FairBoard, TokenView). How it looks is the owner's check.
/// </summary>
public static class PartyViewTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== PARTY VIEW TESTS (batch 17 step 16) ======");
        TestHelpers.EnsureCoreDatabasesInitialized();
        SpellDatabase.Init();
        CombatPresentation.Clear();
        Run(TestLabels);
        if (!Application.isPlaying)
            Assert(false, "The party's map needs Play mode");
        else
        {
            Run(TestOpenInformation);
            Run(TestScreenTable);
            Run(TestUnion);
            Run(TestWhoCounts);
            Run(TestTheDead);
            Run(TestDeadAsTheLiving);
            Run(TestAskingWritesNothing);
            Run(TestStrip);
            Run(TestSurprisedList);
            Run(TestTurnText);
            Run(TestPanels);
            Run(TestTooltip);
            Run(TestHover);
            Run(TestIcons);
            Run(TestIconsTellNoNumber);
            Run(TestIconsNameTheRightSpell);
            Run(TestStableLooksDying);
            Run(TestLiveToken);
            Run(TestHeldToken);
            Run(TestToggle);
            Run(TestToggleDuringATurn);
        }
        CombatPresentation.Clear();
        CombatPresentation.ResetGroupLog();
        Debug.Log($"====== Party View Results: {_passed} passed, {_failed} failed ======");
    }

    private static void Assert(bool condition, string testName, string detail = null)
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  [PASS] {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  [FAIL] {testName}{(detail != null ? " | " + detail : "")}");
        }
    }

    private static void Run(Action test)
    {
        try { test(); }
        catch (Exception e)
        {
            _failed++;
            Debug.LogError($"  [FAIL] {test.Method.Name} threw {e.GetType().Name}: {e.Message}\n{e.StackTrace}");
            CombatPresentation.Clear();
        }
        finally
        {
            PartyView.PartyForTests = null;
            PartyView.ActingForTests = null;
            PartyView.Clear();
        }
    }

    /// <summary>Two characters and a foe in the open, the first one acting.</summary>
    private sealed class Field : IDisposable
    {
        public readonly FairBoard Board = new FairBoard();
        public readonly CharacterController Hero, Friend, Foe;

        public Field()
        {
            Hero = Board.Watcher();
            Friend = Board.Add("Friend", CharacterTeam.Player, 60, 62);
            Foe = Board.Foe();
            PartyView.PartyForTests = new List<CharacterController> { Hero, Friend };
            PartyView.ActingForTests = Hero;
        }

        public void Dispose() => Board.Dispose();
    }

    private static PartySight SightOf(CharacterController c) => PartyView.Of(c).Sight;
    private static void Blind(CharacterController c) => c.ApplyCondition(CombatConditionType.Blinded, 5, "Test");

    // ── Where ──

    private static void TestLabels()
    {
        Assert(PartyView.LabelOf(InformationMode.Open) == "Info: Open" && PartyView.LabelOf(InformationMode.Fair) == "Info: Fair (preview)", "The toggle names what is in force, fair information as a preview until step 24");
        Assert(PartyMarker.TextOf(new PartyMark(PartySight.SquareFresh, default, 0, 3, 0)) == "?" && PartyMarker.TextOf(new PartyMark(PartySight.Noticed)) == "", "A fresh square shows a bare question mark, a creature without one nothing");
        string old = PartyMarker.TextOf(new PartyMark(PartySight.SquareOld, default, 15, 3, 2));
        Assert(old.StartsWith("?") && old.Contains("round 3") && old.Contains("15 ft"), "An old one tells the round and the height", old);
        Assert(PartyMarker.OldAlpha(1) > PartyMarker.OldAlpha(3) && PartyMarker.OldAlpha(99) > 0.2f, "It fades with the rounds and never goes");
    }

    private static void TestOpenInformation()
    {
        using var field = new Field();
        IKnowledgeProvider fair = KnowledgeService.Provider;
        try
        {
            KnowledgeService.Provider = OmniscientKnowledgeProvider.Instance;
            FairBoard.Vanish(field.Foe);
            Assert(!PartyView.InForce && PartyView.Of(field.Foe).Equals(default) && PartyView.IsOwn(field.Foe) && PartyView.StripName(field.Foe) == "Foe", "Under open information everything is shown");
            field.Foe.Stats.CurrentHP = -30;
            Assert(PartyView.Of(field.Foe).Draws && PartyView.StripName(field.Foe) == null, "The dead are drawn and off the strip, as before");
            var row = new PanelRowSnapshot();
            Assert(!PartyView.FillPanelRow(row, field.Foe) && row.Name == null && row.Veil == PanelVeil.None, "And its panel row is left alone");
        }
        finally { KnowledgeService.Provider = fair; }
        Assert(PartyView.InForce, "A perceived provider puts the party's view in force");
    }

    private static void TestScreenTable()
    {
        using var field = new Field();
        CharacterController hero = field.Hero, foe = field.Foe;
        Assert(SightOf(foe) == PartySight.Shown, "The acting character sees it: normal");
        FairBoard.Saw(hero, foe);
        Vector2Int seenAt = foe.GridPosition;
        FairBoard.Vanish(foe);
        PartyMark mark = PartyView.Of(foe);
        Assert(mark.Sight == PartySight.SquareFresh && mark.Square == seenAt && !mark.Draws, "Seen a moment ago and gone: a bright question mark on the square", mark.ToString());
        TestHelpers.SetGridPosition(foe, seenAt.x + 4, seenAt.y);
        Assert(PartyView.Of(foe).Equals(mark), "It stays where the party believes the creature to be, whatever that does");
        hero.GetComponent<LastKnownPositionTracker>().BeginTurn();
        mark = PartyView.Of(foe);
        Assert(mark.Sight == PartySight.SquareOld && mark.Square == seenAt, "Learned before the finder's last turn: a faded one", mark.ToString());

        CharacterController other = field.Board.Add("Lurker", CharacterTeam.Enemy, 66);
        FairBoard.Vanish(other);
        Assert(SightOf(other) == PartySight.Unknown, "Nobody knows of it: nothing");
        LastKnownPositionTracker.Ensure(hero).NotePresence(other, null);
        Assert(SightOf(other) == PartySight.Noticed && !PartyView.Of(other).HasSquare && !PartyView.Of(other).Draws, "Noticed without a square: nothing on the map");
        LastKnownPositionTracker.Ensure(field.Friend).Pinpoint(other);
        Assert(SightOf(other) == PartySight.SquareFresh, "A square that one of them has counts for more than another's inkling");
    }

    private static void TestUnion()
    {
        using var field = new Field();
        Blind(field.Hero);
        Assert(SightOf(field.Foe) == PartySight.ShownToOthers && PartyView.Of(field.Foe).Draws, "Only another character sees it: drawn, with the ring");
        PartyView.ActingForTests = null;
        Assert(SightOf(field.Foe) == PartySight.Shown, "Between their turns whoever sees it shows it plainly");
        PartyView.ActingForTests = field.Hero;
        LastKnownPositionTracker mine = FairBoard.Saw(field.Hero, field.Foe);
        Vector2Int first = field.Foe.GridPosition;
        TestHelpers.SetGridPosition(field.Foe, 65, 60);
        FairBoard.Saw(field.Friend, field.Foe);
        FairBoard.Vanish(field.Foe);
        Assert(mine.GetLastKnownPosition(field.Foe) == first && PartyView.Of(field.Foe).Square == new Vector2Int(65, 60), "Of two squares the one learned last is shown");
        FairBoard.Vanish(field.Friend);
        Assert(SightOf(field.Friend) == PartySight.Shown, "The party's own are always drawn (DC5)");
    }

    private static void TestWhoCounts()
    {
        using var field = new Field();
        CharacterController summon = field.Board.Add("Summon", CharacterTeam.Player, 61, 64);
        Blind(field.Hero);
        Blind(field.Friend);
        Assert(SightOf(field.Foe) == PartySight.Unknown && SightOf(summon) == PartySight.Shown, "A summoned ally is drawn, and what it alone sees is not the party's");
        PartyView.ActingForTests = summon;
        Assert(SightOf(field.Foe) == PartySight.Shown, "On its own turn it answers for itself");
        PartyView.ActingForTests = field.Hero;
        CharacterController third = field.Board.Add("Third", CharacterTeam.Player, 60, 58);
        PartyView.PartyForTests.Add(third);
        Assert(SightOf(field.Foe) == PartySight.ShownToOthers, "A third character sees it");
        third.ApplyCondition(CombatConditionType.Asleep, 5, "Test");
        Assert(SightOf(field.Foe) == PartySight.Unknown, "Asleep it does not (DMG p.301)");
    }

    private static void TestTheDead()
    {
        using var field = new Field();
        CharacterController foe = field.Foe;
        foe.Stats.CurrentHP = -30;
        Assert(SightOf(foe) == PartySight.Shown && PartyView.StripName(foe) == null && PartyView.StateText(foe) == "Dead", "A body in view is drawn, dead, and off the strip (DR23)", PartyView.StateText(foe));
        PartyView.OnDeath(foe);
        Blind(field.Hero);
        Blind(field.Friend);
        Assert(SightOf(foe) == PartySight.Shown, "Once seen it stays on the map");
        PartyView.Clear();
        Assert(SightOf(foe) == PartySight.Unknown, "Control: without that memory it is gone");

        using var second = new Field();
        CharacterController ghost = second.Foe;
        FairBoard.Saw(second.Hero, ghost);
        FairBoard.Vanish(ghost);
        TestHelpers.SetGridPosition(ghost, 66, 66);
        PartyMark before = PartyView.Of(ghost);
        ghost.Stats.CurrentHP = -30;
        PartyView.OnDeath(ghost);
        PartyView.LookForBodies(second.Board.Creatures);
        Assert(before.HasSquare && PartyView.Of(ghost).Equals(before) && PartyView.StripName(ghost) == PartyView.UnseenName,
            "A foe that dies unseen keeps its question mark and its place on the strip", before + " -> " + PartyView.Of(ghost));
        ghost.ForceEndInvisibility("test");
        Assert(SightOf(ghost) == PartySight.Shown, "When its body comes into view it is drawn");
    }

    /// <summary>The "?" of a foe that died unseen goes when that of a living one would, and not before (DR8, DR23).</summary>
    private static void TestDeadAsTheLiving()
    {
        string Walk(bool dies, bool lies = false)
        {
            using var field = new Field();
            CharacterController hero = field.Hero, foe = field.Foe;
            Vector2Int seenAt = foe.GridPosition;
            FairBoard.Saw(hero, foe);
            FairBoard.Vanish(foe);
            if (!lies)
                TestHelpers.SetGridPosition(foe, 66, 66);
            if (dies)
            {
                foe.Stats.CurrentHP = -30;
                PartyView.OnDeath(foe);
            }
            var told = new List<string>();
            void Step(int x, int y)
            {
                TestHelpers.SetGridPosition(hero, x, y);
                SightRecorder.OnMoved(hero, field.Board.Creatures);
                PartyView.LookForBodies(field.Board.Creatures);
                told.Add(PartyView.Of(foe).HasSquare + "/" + PartyView.StripName(foe));
            }
            Step(seenAt.x - 1, seenAt.y);
            Step(seenAt.x, seenAt.y);
            Step(seenAt.x - 2, seenAt.y);
            return string.Join(" ", told);
        }
        string living = Walk(dies: false), dead = Walk(dies: true);
        Assert(living.StartsWith("True/") && living.EndsWith("False/"), "Control: a living foe's question mark goes for good when a character stands on it", living);
        Assert(dead == living, "That of a foe that died elsewhere goes at the same step and does not come back", dead + " / " + living);
        Assert(Walk(dies: true, lies: true).EndsWith("True/" + PartyView.UnseenName), "Where the unseen body really lies it stays");
    }

    private static void TestAskingWritesNothing()
    {
        using var field = new Field();
        FairBoard.Saw(field.Hero, field.Foe);
        FairBoard.Vanish(field.Foe);
        LastKnownPositionTracker tracker = field.Hero.GetComponent<LastKnownPositionTracker>();
        long learned = tracker.LearnedAt(field.Foe);
        UnityEngine.Random.State dice = UnityEngine.Random.state;
        PartyMark one = PartyView.Of(field.Foe), two = PartyView.Of(field.Foe);
        PartyView.At(new Vector2Int(63, 60), field.Board.Creatures, out _);
        PartyView.LookForBodies(field.Board.Creatures);
        Assert(one.Equals(two) && tracker.LearnedAt(field.Foe) == learned && UnityEngine.Random.state.Equals(dice) && field.Foe.gameObject.activeSelf, "Asking changes no memory, no die and no model");
    }

    // ── The strip ──

    private static void TestStrip()
    {
        using var field = new Field();
        CharacterController lurker = field.Board.Add("Lurker", CharacterTeam.Enemy, 66), heard = field.Board.Add("Heard", CharacterTeam.Enemy, 68);
        FairBoard.Vanish(lurker);
        FairBoard.Vanish(heard);
        LastKnownPositionTracker.Ensure(field.Hero).NotePresence(heard, null);
        WithTurns(turns =>
        {
            turns.StartCombat(new List<CharacterController>(field.Board.Creatures), null, _ => true, new List<CharacterController>(field.Board.Creatures));
            string strip = turns.GetInitiativeDisplayString();
            Assert(strip.Contains("Watcher") && strip.Contains("Friend") && strip.Contains("Foe"), "The strip names whom the party sees", strip);
            Assert(strip.Contains(PartyView.UnseenName) && !strip.Contains("Heard") && !strip.Contains("Lurker"), "One it only noticed is an unseen creature, and one it does not know of is not on it", strip);
            Assert(Count(strip, PartyView.UnseenName) == 1, "There is one of them", strip);
        });
    }

    private static void TestSurprisedList()
    {
        using var field = new Field();
        CharacterController lurker = field.Board.Add("Lurker", CharacterTeam.Enemy, 66);
        FairBoard.Vanish(lurker);
        var all = new List<CharacterController>(field.Board.Creatures);
        WithTurns(turns =>
        {
            turns.StartCombat(all, null, _ => true, all, c => c != field.Foe && c != lurker);
            string strip = turns.GetInitiativeDisplayString();
            int at = strip.IndexOf("Surprised:", StringComparison.Ordinal);
            Assert(at > 0 && strip.IndexOf("Foe", StringComparison.Ordinal) > at && !strip.Contains("Lurker") && !strip.Contains(PartyView.UnseenName), "The Surprised list names whom the party sees, and nobody it does not know of", strip);
            LastKnownPositionTracker.Ensure(field.Friend).Pinpoint(lurker);
            strip = turns.GetInitiativeDisplayString();
            Assert(strip.IndexOf(PartyView.UnseenName, StringComparison.Ordinal) > at && !strip.Contains("Lurker"), "One it has a square for is on it without a name", strip);
        });
    }

    private static int Count(string text, string part) => (text.Length - text.Replace(part, string.Empty).Length) / part.Length;

    private static void WithTurns(Action<TurnService> test)
    {
        var host = new GameObject("PartyViewTest_Turns");
        TurnService turns = host.AddComponent<TurnService>();
        try { test(turns); }
        finally
        {
            turns.EndCombat();
            Object.DestroyImmediate(host);
        }
    }

    private static void TestTurnText()
    {
        using var field = new Field();
        CharacterController foe = field.Foe;
        Assert(PartyView.TurnText(field.Hero, "Watcher [S] (3 rounds)") == "Watcher [S] (3 rounds)'s turn...", "Of its own side the indicator says all");
        Assert(PartyView.TurnText(foe, "Foe [S] (3 rounds)") == "Foe's turn...", "Of a stranger its name, not how long it stays");
        FairBoard.Vanish(foe);
        Assert(PartyView.TurnText(foe, "Foe") == null, "Of one nobody knows of nothing: no text of its own");
        LastKnownPositionTracker.Ensure(field.Hero).NotePresence(foe, null);
        Assert(PartyView.TurnText(foe, "Foe") == PartyView.UnseenName + "'s turn...", "Of one that was noticed that it acts");
    }

    // ── What ──

    private static void TestPanels()
    {
        using var field = new Field();
        CharacterController foe = field.Foe;
        PanelRowSnapshot Row(CharacterController c)
        {
            var row = new PanelRowSnapshot();
            Assert(PartyView.FillPanelRow(row, c), "A stranger's row is the party's to fill");
            return row;
        }
        Assert(!PartyView.FillPanelRow(new PanelRowSnapshot(), field.Friend), "The party's own rows keep their numbers (DC10)");
        PanelRowSnapshot whole = Row(foe);
        Assert(whole.Name.StartsWith("Foe (") && !whole.Name.Contains("CR") && !whole.Name.Contains("Lv") && whole.Hp == "Unhurt" && whole.Ac == "" && whole.Atk == "" && whole.Ability == "" && whole.Speed == ""
               && whole.BarFill == 1f && whole.Veil == PanelVeil.None, "A foe in view: its name, its kind and that it is unhurt; no number", whole.Encode());
        Assert(!whole.Name.Contains("Unknown") && !PartyView.TooltipText(foe).Contains("Unknown"), "A monster without a race is named by its type", whole.Name);
        int max = foe.Stats.CurrentHP;
        foe.Stats.CurrentHP = max - 1;
        PanelRowSnapshot scratched = Row(foe);
        foe.Stats.CurrentHP = 1;
        PanelRowSnapshot nearlyDown = Row(foe);
        Assert(scratched.Hp == "Wounded" && scratched.Encode() == nearlyDown.Encode() && scratched.BarFill < 1f, "Wounded looks the same at every depth (R16, PHB p.145)", scratched.Encode() + " / " + nearlyDown.Encode());
        foe.Stats.CurrentHP = max;
        FairBoard.Saw(field.Hero, foe);
        FairBoard.Vanish(foe);
        PanelRowSnapshot unseen = Row(foe);
        Assert(unseen.Name == PartyView.UnseenName && unseen.Hp == "" && unseen.BarFill == 0f && unseen.BarColor.a == 0f && unseen.Veil == PanelVeil.Look, "One out of sight: no name, no picture", unseen.Encode());
        field.Hero.GetComponent<LastKnownPositionTracker>().ClearAllPositions();
        PanelRowSnapshot unknown = Row(foe);
        Assert(unknown.Name == "" && unknown.Veil == PanelVeil.All, "One nobody knows of: no panel", unknown.Encode());

        // The write half: the veil comes and goes, the panel's active state is not touched.
        var panel = new GameObject("PartyViewTest_Panel", typeof(RectTransform));
        var picture = new GameObject("Icon", typeof(RectTransform)).AddComponent<Image>();
        picture.transform.SetParent(panel.transform, false);
        try
        {
            void Show(PanelVeil veil)
            {
                var snap = new PanelSnapshot();
                snap.Rows.Add(new PanelRowSnapshot { Slot = "test", Panel = panel, Icon = picture, Veil = veil });
                CharacterInfoPanel.Apply(snap);
            }
            Show(PanelVeil.None);
            Assert(panel.GetComponent<CanvasGroup>() == null && picture.color.a == 1f, "A panel that is never veiled gets nothing");
            Show(PanelVeil.All);
            Assert(panel.activeSelf && panel.GetComponent<CanvasGroup>().alpha == 0f, "A veiled panel is not drawn and stays active");
            Show(PanelVeil.Look);
            Assert(panel.GetComponent<CanvasGroup>().alpha == 1f && picture.color.a == 0f, "Without its picture only");
            Show(PanelVeil.None);
            Assert(panel.GetComponent<CanvasGroup>().alpha == 1f && picture.color.a == 1f, "And back");
        }
        finally { Object.DestroyImmediate(panel); }
    }

    private static void TestTooltip()
    {
        using var field = new Field();
        CharacterController foe = field.Foe;
        ItemData sword = ItemDatabase.CloneItem(ItemID.WeaponLongsword);
        string plain = sword.Name;
        sword.Name = plain + " +2";
        foe.GetComponent<InventoryComponent>().CharacterInventory.DirectEquip(sword, EquipSlot.RightHand);
        foe.ApplyCondition(CombatConditionType.Prone, 5, "Test");
        foe.ApplyCondition(CombatConditionType.Sickened, 5, "Test");
        foe.Stats.CurrentHP -= 1;
        string text = PartyView.TooltipText(foe);
        Assert(text.StartsWith("Foe\n") && text.Contains(plain) && !text.Contains("+2") && text.Contains("Wounded"), "The tooltip of a stranger: name, gear without its enchantment, wounded", text);
        Assert(text.Contains("Prone") && !text.Contains("Sickened") && !text.Contains("CR") && !text.Contains("HP"), "What shows of its conditions, and no number", text);
        string mark = PartyView.TooltipText(new PartyMark(PartySight.SquareOld, default, 10, 4, 1));
        Assert(mark.StartsWith(PartyView.UnseenName) && mark.Contains("round 4") && mark.Contains("10 ft"), "The tooltip of a question mark names nobody", mark);
    }

    private static void TestHover()
    {
        using var field = new Field();
        CharacterController foe = field.Foe;
        Vector2Int seenAt = foe.GridPosition, now = new Vector2Int(67, 60);
        Assert(PartyView.At(seenAt, field.Board.Creatures, out PartyMark mark) == foe && mark.Draws, "A creature in view is under the pointer");
        FairBoard.Saw(field.Hero, foe);
        FairBoard.Vanish(foe);
        TestHelpers.SetGridPosition(foe, now.x, now.y);
        Assert(PartyView.At(now, field.Board.Creatures, out _) == null, "The square where an unseen foe stands is empty to the player");
        Assert(PartyView.At(seenAt, field.Board.Creatures, out mark) == foe && mark.HasSquare, "The one where it is believed to be has the question mark");

        using var second = new Field();
        CharacterController corpse = second.Foe;
        Vector2Int shared = corpse.GridPosition;
        CharacterController low = second.Board.Foe(), high = second.Board.Foe();
        high.SetElevation(10, "test");
        corpse.Stats.CurrentHP = -30;
        Assert(PartyView.At(shared, second.Board.Creatures, out _) == high, "Of several on a square the highest living one, whatever the order");
        FairBoard.Vanish(high);
        Assert(PartyView.At(shared, second.Board.Creatures, out mark) == low && mark.Draws, "A living creature before the body it stands on");
        FairBoard.Saw(second.Hero, low);
        FairBoard.Vanish(low);
        Assert(PartyView.At(shared, second.Board.Creatures, out mark) == low && mark.HasSquare, "A question mark before a body");
        second.Hero.GetComponent<LastKnownPositionTracker>().ClearAllPositions();
        Assert(PartyView.At(shared, second.Board.Creatures, out mark) == corpse && mark.Draws, "A body alone");
    }

    private static void TestIcons()
    {
        using var field = new Field();
        CharacterController foe = field.Foe, friend = field.Friend;
        StatusEffectIndicator icons = foe.GetComponent<StatusEffectIndicator>();
        foe.ApplyCondition(CombatConditionType.Prone, 5, "Test");
        foe.ApplyCondition(CombatConditionType.Sickened, 5, "Test");
        foe.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(SpellNames.BLUR).Clone(), "Somebody", 5);
        List<StatusEffectIndicator.IconData> shown = icons.CaptureIcons();
        Assert(shown.Any(i => i.Key == "Prone") && shown.All(i => i.Key != "Sickened" && i.Key != "Blur"), "A stranger's icons: what shows on it, not what it hides", string.Join(",", shown.Select(i => i.Key)));
        Assert(shown.All(i => i.Duration == 0 && !i.Tooltip.Contains("\n") && !i.Tooltip.Contains("Test")), "By name alone: no rounds, no source");
        SawCast(friend, foe, SpellNames.BLUR);
        Assert(icons.CaptureIcons().Any(i => i.Key == "Blur"), "A spell that one of the party saw cast on it has its icon");
        friend.ApplyCondition(CombatConditionType.Sickened, 5, "Test");
        Assert(friend.GetComponent<StatusEffectIndicator>().CaptureIcons().Any(i => i.Key == "Sickened" && i.Duration == 5), "The party's own keep all of theirs");
        FairBoard.Vanish(foe);
        Assert(icons.CaptureIcons().Count == 0 && icons.CaptureIconSignature() == "none", "Nothing on a creature nobody sees");
        Assert(!PartyView.Knows(foe, CombatConditionType.Prone) && !PartyView.KnowsSpellOn(foe, SpellNames.BLUR), "Nor does the party know a condition or a spell of it now");
        foe.ForceEndInvisibility("test");
        Assert(PartyView.Knows(foe, CombatConditionType.Prone) && PartyView.KnowsSpellOn(foe, SpellNames.BLUR), "Control: in view it does");
    }

    private static void SawCast(CharacterController onlooker, CharacterController foe, string spellId)
        => onlooker.Memory.Open(foe).NoteSpell(new SpellSeen(spellId, 2, CastSourceKind.PreparedSlot, false, false, 1, new[] { foe.EncounterEntityId }));

    private static void Under(CharacterController c, string spellId) => c.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(spellId).Clone(), "Somebody", 5);

    private static string Told(StatusEffectIndicator icons) => string.Join(" | ", icons.CaptureIcons().Select(i => i.Key + ":" + i.ShortLabel + ":" + i.Tooltip + ":" + i.Color + ":" + i.Duration));

    /// <summary>Q4: no armor class, resistance or count, whatever was seen cast.</summary>
    private static void TestIconsTellNoNumber()
    {
        using var field = new Field();
        CharacterController foe = field.Foe;
        StatusEffectIndicator icons = foe.GetComponent<StatusEffectIndicator>();
        foreach (string id in new[] { SpellNames.SHIELD_OF_FAITH, SpellNames.MAGIC_STONE, SpellNames.RESIST_ENERGY, SpellNames.REMOVE_FEAR, SpellNames.PROTECTION_FROM_ENERGY })
        {
            Under(foe, id);
            SawCast(field.Friend, foe, id);
        }
        foe.Stats.ShieldOfFaithDeflectionBonus = 3;
        foe.Stats.MagicStoneActive = true;
        foe.Stats.MagicStoneCharges = 2;
        foe.Stats.RemoveFearMoraleBonus = 4;
        foe.Stats.ActiveResistEnergyEffects.Add(new ResistEnergyEffectData { EnergyType = ResistEnergyType.Fire, ResistanceAmount = 10, DurationRemainingRounds = 5 });
        foe.Stats.ActiveResistEnergyEffects.Add(new ResistEnergyEffectData { EnergyType = ResistEnergyType.Cold, ResistanceAmount = 20, DurationRemainingRounds = 5 });
        foe.Stats.ActiveProtectionFromEnergyEffects.Add(new ProtectionFromEnergyEffectData { EnergyType = ResistEnergyType.Acid, MaxAbsorptionPoints = 60, RemainingAbsorptionPoints = 36, DurationRemainingRounds = 5 });
        List<StatusEffectIndicator.IconData> shown = icons.CaptureIcons();
        string[] keys = shown.Select(i => i.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        Assert(string.Join(",", keys) == "MagicStone,ProtEnergy,RemoveFear,ResistEnergy,ShieldOfFaith", "Each spell that was seen cast has its icon, once", string.Join(",", keys));
        Assert(shown.All(i => !i.ShortLabel.Any(char.IsDigit) && !i.Tooltip.Any(char.IsDigit)), "None tells a number, on its badge or in its tooltip", Told(icons));
        Assert(shown.Single(i => i.Key == "ResistEnergy").Tooltip == SpellDatabase.GetSpell(SpellNames.RESIST_ENERGY).Name, "The energy is not named", Told(icons));
        string before = Told(icons);
        foe.Stats.MagicStoneCharges = 1;
        foe.Stats.ActiveProtectionFromEnergyEffects[0].RemainingAbsorptionPoints = 5;
        Assert(Told(icons) == before, "And none changes when a number does", Told(icons));
    }

    private static void TestIconsNameTheRightSpell()
    {
        using var field = new Field();
        CharacterController foe = field.Foe;
        StatusEffectIndicator icons = foe.GetComponent<StatusEffectIndicator>();
        foreach (string id in new[] { SpellNames.PROTECTION_FROM_GOOD, SpellNames.PROTECTION_FROM_ARROWS, SpellNames.PROTECTION_FROM_LAW })
            Under(foe, id);
        SawCast(field.Friend, foe, SpellNames.PROTECTION_FROM_ARROWS);
        Assert(string.Join(",", icons.CaptureIcons().Select(i => i.Key)) == "ProtectionFromArrows", "A ward seen cast does not give away another one", Told(icons));
        SawCast(field.Friend, foe, SpellNames.PROTECTION_FROM_LAW);
        List<string> labels = icons.CaptureIcons().Select(i => i.ShortLabel).ToList();
        Assert(labels.Contains("PL") && !labels.Contains("PG"), "Nor one against another alignment", string.Join(",", labels));
    }

    /// <summary>That a dying creature has become stable does not show (DR23), in no icon, no order and no text.</summary>
    private static void TestStableLooksDying()
    {
        string Look(bool stable)
        {
            using var field = new Field();
            CharacterController foe = field.Foe;
            foe.ApplyCondition(CombatConditionType.Dying, -1, "HP State");
            foe.ApplyCondition(CombatConditionType.Unconscious, -1, "HP State");
            foe.ApplyCondition(CombatConditionType.Prone, -1, "Test");
            if (stable) // as CharacterController.UpdateConditionsForHPState does it
            {
                foe.RemoveCondition(CombatConditionType.Dying);
                foe.RemoveCondition(CombatConditionType.Unconscious);
                foe.ApplyCondition(CombatConditionType.Stable, -1, "HP State");
                foe.ApplyCondition(CombatConditionType.Unconscious, -1, "HP State");
            }
            StatusEffectIndicator icons = foe.GetComponent<StatusEffectIndicator>();
            string text = PartyView.TooltipText(foe);
            return Told(icons) + " # " + icons.CaptureIconSignature() + " # " + text.Substring(text.IndexOf("Status:", StringComparison.Ordinal));
        }
        string dying = Look(false), stable = Look(true);
        Assert(dying.Contains("Dying:") && dying.Contains("Prone:"), "Control: a dying foe has its icon", dying);
        Assert(stable == dying, "A stable one has the same icons, in the same order", stable + " / " + dying);
    }

    // ── The token ──

    private static readonly MethodInfo ViewLateUpdate = typeof(TokenView).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);

    private static void Frame(TokenView view)
    {
        PartyView.ForgetFrame(); // these frames all fall into one of the engine's
        ViewLateUpdate.Invoke(view, null);
    }

    private static bool Draws(TokenView view)
    {
        Renderer[] all = view.Body.GetComponentsInChildren<Renderer>(true);
        return all.Length > 0 && all.All(r => !r.forceRenderingOff);
    }

    private static bool Hides(TokenView view) => view.Body.GetComponentsInChildren<Renderer>(true).All(r => r.forceRenderingOff);

    private static void TestLiveToken()
    {
        using var field = new Field();
        CharacterController foe = field.Foe;
        TokenView view = foe.View;
        Frame(view);
        Assert(Draws(view) && view.PartyMarker == null, "In view: the token as it is");
        PartyView.ActingForTests = field.Hero;
        Blind(field.Hero);
        Frame(view);
        Assert(Draws(view) && view.PartyMarker != null && view.PartyMarker.RingShown, "Seen by another character: the token with the ring");
        FairBoard.Saw(field.Friend, foe);
        Vector2Int seenAt = foe.GridPosition;
        FairBoard.Vanish(foe);
        foe.transform.position += new Vector3(5f, 0f, 0f);
        Frame(view);
        Assert(Hides(view) && view.Body.gameObject.activeSelf && foe.gameObject.activeSelf, "Out of sight: not drawn, and neither the model nor the view is deactivated");
        Assert(view.PartyMarker.QuestionText == "?" && (view.PartyMarker.QuestionPosition - SquareGridUtils.GridToWorld(seenAt)).sqrMagnitude < 1e-6f, "The question mark stands on the square, not where the token is");
        Assert(view.IsSyncedWithModel(out string problem), "The view still mirrors its model", problem);
        var late = new GameObject("PartyViewTest_LateBadge");
        late.transform.SetParent(view.Body, false);
        late.AddComponent<SpriteRenderer>();
        Frame(view);
        Assert(Hides(view), "A renderer built later is not drawn either");
        float fresh = view.PartyMarker.QuestionColor.a;
        field.Friend.GetComponent<LastKnownPositionTracker>().BeginTurn();
        Frame(view);
        Assert(view.PartyMarker.QuestionColor.a < fresh && view.PartyMarker.QuestionText.Contains("start"), "Later it is fainter and tells when", view.PartyMarker.QuestionText);
        foe.ForceEndInvisibility("test");
        PartyView.ActingForTests = field.Friend;
        Frame(view);
        Assert(Draws(view) && view.PartyMarker.QuestionText == "" && !view.PartyMarker.RingShown, "In view again: the token alone");
    }

    private static void TestHeldToken()
    {
        using var field = new Field();
        CharacterController foe = field.Foe;
        TokenView view = foe.View;
        Frame(view);
        FairBoard.Saw(field.Hero, foe);
        CombatPresentation.OpenGroup();
        try
        {
            CombatPresentation.Boundary(PresentationBoundary.Wait);
            CombatPresentation.CatchUpNow();
            TokenPicture seen = TokenPicture.Capture(view);
            string seenLine = TokenKeyframe.Capture(view).Encode();
            FairBoard.Vanish(foe);
            TokenPicture gone = TokenPicture.Capture(view);
            Assert(!gone.SameAs(seen) && !gone.DiffersOnlyInPosition(seen) && gone.Active && gone.Mark.HasSquare, "Out of sight is a picture of its own, on a flag of its own");
            Assert(!seenLine.Contains("party=") && TokenKeyframe.Capture(view).Encode().Contains("|party=SquareFresh@63,60"), "The trace tells it, and says nothing for a token drawn as it is", TokenKeyframe.Capture(view).Encode());
            CombatPresentation.Boundary(PresentationBoundary.Wait);
            foe.ForceEndInvisibility("test"); // the rules run on
            CombatPresentation.Boundary(PresentationBoundary.Wait);
            Frame(view);
            Assert(Draws(view), "While a group is recorded the screen does not run ahead");
            view.ApplyPicture(gone);
            Frame(view);
            Assert(Hides(view) && view.PartyMarker.QuestionText == "?", "The keyframe shows what the party knew when it was taken, not what it knows by now");
            CombatPresentation.CatchUpNow();
            Assert(Draws(view) && view.PartyMarker.QuestionText == "", "And the last one the end of it");
        }
        finally { CombatPresentation.Clear(); }
    }

    /// <summary>The turn indicator is written when an AI-run turn begins; the button writes it anew in the middle of one.</summary>
    private static void TestToggleDuringATurn()
    {
        GameManager gm = GameManager.Instance;
        FieldInfo phaseField = typeof(GameManager).GetField("_currentPhase", BindingFlags.NonPublic | BindingFlags.Instance);
        FieldInfo currentField = typeof(TurnService).GetField("_currentCharacter", BindingFlags.NonPublic | BindingFlags.Instance);
        if (gm == null || gm.CombatUI == null || gm.CombatUI.TurnIndicatorText == null || gm.TurnOrder == null || phaseField == null || currentField == null)
        {
            Assert(false, "The scene's turn order and turn indicator are there to look at");
            return;
        }
        Text indicator = gm.CombatUI.TurnIndicatorText;
        InformationMode information = GameSettings.Instance.information;
        object phase = phaseField.GetValue(gm), current = currentField.GetValue(gm.TurnOrder);
        string text = indicator.text;
        using var field = new Field();
        IKnowledgeProvider fair = KnowledgeService.Provider;
        try
        {
            phaseField.SetValue(gm, GameManager.TurnPhase.NPCTurn);
            currentField.SetValue(gm.TurnOrder, field.Foe);
            // The field gives the provider itself, so each press asks what it is told here, whatever the setting says.
            string Pressed(IKnowledgeProvider provider)
            {
                KnowledgeService.Provider = provider;
                gm.TogglePartyInformation();
                return indicator.text;
            }
            FairBoard.Vanish(field.Foe);
            indicator.text = "Foe's turn...";
            string unknown = Pressed(fair), open = Pressed(OmniscientKnowledgeProvider.Instance);
            LastKnownPositionTracker.Ensure(field.Hero).NotePresence(field.Foe, null);
            string noticed = Pressed(fair);
            Assert(unknown == "" && open.Contains("Foe") && noticed == PartyView.UnseenName + "'s turn...", "Pressed in the turn of an unseen foe it takes the name away, and gives it back", unknown + " / " + open + " / " + noticed);
        }
        finally
        {
            KnowledgeService.Provider = fair;
            phaseField.SetValue(gm, phase);
            currentField.SetValue(gm.TurnOrder, current);
            GameSettings.Instance.information = information;
            gm.CombatUI.RefreshInformationButton();
            gm.CombatUI.SetActiveNPC(-1, null);
            indicator.text = text;
        }
    }

    private static void TestToggle()
    {
        GameSettings settings = GameSettings.Instance;
        InformationMode before = settings.information;
        using var field = new Field();
        try
        {
            settings.information = InformationMode.Open;
            field.Foe.Stats.CurrentHP = -30;
            PartyView.ToggleInformation(field.Board.Creatures);
            Blind(field.Hero);
            Blind(field.Friend);
            Assert(settings.information == InformationMode.Fair && PartyView.ButtonLabel == "Info: Fair (preview)" && SightOf(field.Foe) == PartySight.Shown,
                "The toggle turns fair information on; whoever is dead by then was seen dying");
            PartyView.ToggleInformation(field.Board.Creatures);
            Assert(settings.information == InformationMode.Open && PartyView.ButtonLabel == "Info: Open", "And off again");
        }
        finally { settings.information = before; }
        CombatUI ui = GameManager.Instance != null ? GameManager.Instance.CombatUI : null;
        Assert(ui != null && ui.InformationButton != null && ui.InformationLabel != null && ui.InformationLabel.text == PartyView.ButtonLabel, "The button is on the combat log's title bar and says what is in force");
        if (ui == null || ui.InformationButton == null)
            return;
        Rect Bar(Button b) { RectTransform r = (RectTransform)b.transform; return new Rect(r.anchoredPosition.x - r.sizeDelta.x, r.anchoredPosition.y, r.sizeDelta.x, r.sizeDelta.y); }
        Assert(!Bar(ui.InformationButton).Overlaps(Bar(ui.GroupAiTurnsButton)) && !Bar(ui.GroupAiTurnsButton).Overlaps(Bar(ui.AiSpeedButton)), "The three buttons do not overlap");
    }
}
}
