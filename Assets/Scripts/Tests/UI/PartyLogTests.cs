using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using DND35.AI.Knowledge;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.UI
{
/// <summary>
/// The numbers in the combat log (batch 17 steps 22b and 22c, docs/designs/fair_sight_batch17.md Q4, UI-054): under open information the drawn
/// line is the line without the tags, colours included; under fair information a stranger's armor class, hit points, defenses, save and check bonuses and Hit Dice are
/// left out, the party's own stay, and what the harness reads is the same under both. Play mode only (FairBoard).
/// </summary>
public static class PartyLogTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== PARTY LOG TESTS (batch 17 steps 22b, 22c) ======");
        TestHelpers.EnsureCoreDatabasesInitialized();
        SpellDatabase.Init();
        if (!Application.isPlaying)
            Assert(false, "The party's log needs Play mode");
        else
        {
            Run(TestTheFilter);
            Run(TestEmptyLines);
            Run(TestWhose);
            Run(TestAttackLines);
            Run(TestCritImmunity);
            Run(TestMitigation);
            Run(TestSpellLines);
            Run(TestHealing);
            Run(TestDefenseNotes);
            Run(TestCoupDeGrace);
            Run(TestARealAttack);
            Run(TestSaves);
            Run(TestNaturalRolls);
            Run(TestSpellResistance);
            Run(TestOpposedChecks);
            Run(TestCheckLines);
            Run(TestHitPointStates);
            Run(TestReasons);
            Run(TestWards);
            Run(TestMagicVestment);
            Run(TestDetectReport);
            Run(TestTheFacade);
        }
        Debug.Log($"====== Party Log Results: {_passed} passed, {_failed} failed ======");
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

    private static void Same(string got, string want, string testName) => Assert(got == want, testName, $"got [{got}], want [{want}]");

    private static void Run(Action test)
    {
        try { test(); }
        catch (Exception e)
        {
            _failed++;
            Debug.LogError($"  [FAIL] {test.Method.Name} threw {e.GetType().Name}: {e.Message}\n{e.StackTrace}");
        }
        finally
        {
            PartyView.PartyForTests = null;
            PartyView.ActingForTests = null;
            PartyView.Clear();
        }
    }

    /// <summary>A character of the party and a foe, under fair information.</summary>
    private sealed class Field : IDisposable
    {
        private readonly FairBoard _board = new FairBoard();
        public readonly CharacterController Hero, Foe;

        public Field()
        {
            Hero = _board.Watcher();
            Foe = _board.Foe();
            PartyView.PartyForTests = new List<CharacterController> { Hero };
            PartyView.ActingForTests = Hero;
        }

        public CharacterController Add(string name, CharacterTeam team, int x, int level = 5) => _board.Add(name, team, x, level: level);
        public void Dispose() => _board.Dispose();
    }

    private static string Open(string line)
    {
        IKnowledgeProvider before = KnowledgeService.Provider;
        try
        {
            KnowledgeService.Provider = OmniscientKnowledgeProvider.Instance;
            return PartyLog.Filter(line);
        }
        finally { KnowledgeService.Provider = before; }
    }

    /// <summary>What ScenarioTrace hashes.</summary>
    private static string Hashed(string line) => Regex.Replace(PartyLog.Plain(line), "<[^>]*>", "").Trim();

    private static bool HasLine(string text, string line) => text.Split('\n').Any(l => l.TrimEnd('\r') == line);

    // ── The filter ──

    private static void TestTheFilter()
    {
        using var field = new Field();
        CharacterController foe = field.Foe;
        const string plain = "<b>Foe</b> <color=#FF0000>falls</color> at 3 < 4";
        Assert(ReferenceEquals(PartyLog.Filter(plain), plain) && PartyLog.Filter(null) == null && PartyLog.Filter("") == "", "A line without a tag is left alone");
        string line = $"<color=#8FD3FF>d20 = 17{PartyLog.Ac(foe, " vs AC 15")} - HIT!</color>";
        Same(Open(line), "<color=#8FD3FF>d20 = 17 vs AC 15 - HIT!</color>", "Open information draws the whole line, colours included");
        Same(PartyLog.Plain(line), Open(line), "Plain is the same line, whatever the setting");
        Same(PartyLog.Filter(line), "<color=#8FD3FF>d20 = 17 - HIT!</color>", "Fair information leaves the armor class out and keeps the total, the outcome and the colour");
        Same(Hashed(line), Hashed(Open(line)), "The harness reads what open information draws");
        Same(Hashed($"fails{PartyLog.Hp(foe, " - 16 < 350 HP")}. No effect."), "fails - 16 < 350 HP. No effect.", "and a < in the text does not swallow the rest");

        string nested = $"a{PartyLog.Hp(foe, $" b{PartyLog.Ac(foe, " c")} <color=red>d")} e</color>";
        Same(Open(nested), "a b c <color=red>d e</color>", "Tags may lie inside each other");
        Same(PartyLog.Filter(nested), "a<color=red> e</color>", "The outer one hides both, and no colour tag loses its partner");
        Same(PartyLog.Filter("a <link=\"other\">b</link> c</link> d"), "a b c d", "Every link tag goes, ours or not");
        Same(PartyLog.Filter("5 <b></b>" + PartyLog.Hp(foe, "3 < 4 <i>x</i> <y")) , "5 <b></b><i></i>", "A bare < inside is text and goes with it");
        Same(PartyLog.Filter("a <link=\"n:"), "a <link=\"n:", "A broken tag is text");
        Same(PartyLog.Ac(foe, ""), "", "Nothing to wrap, no tag");
    }

    private static void TestEmptyLines()
    {
        using var field = new Field();
        string hp = PartyLog.HpChange(field.Foe, "Foe", 12, 5);
        foreach (string nl in new[] { "\n", "\r\n" })
        {
            string line = $"One{nl}  {hp}{nl}{nl}Two{nl}  {hp}";
            Same(Open(line), $"One{nl}  Foe: 12 → 5 HP{nl}{nl}Two{nl}  Foe: 12 → 5 HP", "Open information keeps every line");
            Same(PartyLog.Filter(line), $"One{nl}{nl}Two", "A line that held only the hidden part goes, an empty line of the text stays");
        }
        Same(PartyLog.Filter($"One\n<color=red>  {hp}</color>\nTwo"), "One\n<color=red></color>Two", "Its colour tags stay");
        Same(PartyLog.Filter($"One\n  Special: {hp}\nTwo"), "One\nTwo", "A label with nothing after it goes too");
        Same(PartyLog.Filter(hp), "", "A message of that one line is empty");
    }

    private static void TestWhose()
    {
        using var field = new Field();
        CharacterController ally = field.Add("Summon", CharacterTeam.Player, 66);
        CharacterController foe = field.Foe;
        Same(PartyLog.Filter(PartyLog.HpChange(field.Hero, "Watcher", 9, 4)), "Watcher: 9 → 4 HP", "The party's own hit points show");
        Same(PartyLog.Filter(PartyLog.HpChange(ally, "Summon", 9, 4)), "Summon: 9 → 4 HP", "A summoned ally's too");
        Same(PartyLog.Filter("x" + PartyLog.Hp(null, " 4 HP")), "x", "A number of nobody's is hidden");
        Same(Open("x" + PartyLog.Hp(null, " 4 HP")), "x 4 HP", "and shown under open information");
        PartyView.ActingForTests = foe;
        Same(PartyLog.Filter("x" + PartyLog.Hp(foe, " 4 HP")), PartyView.IsOwn(foe) ? "x 4 HP" : "x", "The acting creature follows PartyView");
        PartyView.ActingForTests = field.Hero;

        string old = "x" + PartyLog.Hp(field.Hero, " 4 HP");
        PartyLog.Clear();
        Same(PartyLog.Filter(old), "x", "A tag from before the encounter's end names nobody");
        Same(PartyLog.Filter("x" + PartyLog.Hp(field.Hero, " 4 HP")), "x 4 HP", "Control: a new one does");
    }

    // ── The lines ──

    private static CombatResult Blow(Field field, bool foeStruck = true) => new CombatResult
    {
        Attacker = foeStruck ? field.Hero : field.Foe, Defender = foeStruck ? field.Foe : field.Hero,
        WeaponName = "Longsword", DieRoll = 12, TotalRoll = 17, TargetAC = 15, Hit = true, BaseDamageDiceStr = "1d8",
        Damage = 9, RawTotalDamage = 9, FinalDamageDealt = 4, MitigationSummary = "DR 5", DefenderHPBefore = 12, DefenderHPAfter = 8,
    };

    private static void TestAttackLines()
    {
        using var field = new Field();
        CombatResult blow = Blow(field);
        blow.CombatExpertisePenalty = -2;
        blow.AidAnotherTargetAcBonus = 2;
        blow.FightingDefensivelyACBonus = 2;
        blow.FeintDexDeniedToAc = 1;
        blow.ProtectionDeflectionBonusToAc = 2;
        blow.ProtectionSourceName = "Protection from Evil";
        string summary = blow.GetDetailedSummary();
        string open = Open(summary), fair = PartyLog.Filter(summary);
        int final = blow.TotalDamage;
        foreach (string line in new[] { "    = 17 vs AC 15 - HIT!", "    Mitigation: DR 5", "  Foe: 12 → 8 HP", "  Protection from Evil: +2 deflection AC vs this attacker",
            "  COMPARISON: A non-opposed attacker making the same roll would target the defender's normal AC.", "  Defender aided: +2 AC vs this attack",
            "  Feint: defender loses +1 DEX bonus to AC" })
            Assert(HasLine(open, line), "Open information: " + line.Trim(), open);
        Assert(open.Contains("Combat Expertise (-2 atk/+2 AC)") && open.Contains("Target Aided (+2 AC)"), "and the feats with their AC", open);
        foreach (string line in new[] { "    = 17 - HIT!", "    Mitigation: partly prevented", "    = 9 raw damage", $"    = {final} final damage",
            "  Defender aided", "  Feint: defender loses DEX bonus to AC" })
            Assert(HasLine(fair, line), "Fair information: " + line.Trim(), fair);
        Assert(fair.Contains("Combat Expertise (-2 atk/+2 AC)"), "The attacker's own AC bonus shows", fair);
        Assert(!fair.Contains("vs AC") && !fair.Contains("DR 5") && !fair.Contains(" HP") && !fair.Contains("deflection") && !fair.Contains("COMPARISON") && !fair.Contains("Target Aided (") && !fair.Contains("<link"),
            "No armor class, hit points or defense of the foe is left", fair);
        Assert(!open.Contains("<link") && Hashed(summary) == Hashed(open), "The harness reads the open line", open);

        string breakdown = blow.GetAttackBreakdown("Attack 1");
        Assert(HasLine(Open(breakdown), "      = 17 vs AC 15 - HIT!") && HasLine(PartyLog.Filter(breakdown), "      = 17 - HIT!"), "A full attack's lines likewise", PartyLog.Filter(breakdown));
        var full = new FullAttackResult { Attacker = field.Hero, Defender = field.Foe, DefenderHPBefore = 12, DefenderHPAfter = 8 };
        full.Attacks.Add(blow);
        Assert(HasLine(Open(full.GetFullSummary()), "  Foe: 12 → 8 HP") && !PartyLog.Filter(full.GetFullSummary()).Contains(" HP"), "and its hit points");

        string struck = Blow(field, foeStruck: false).GetDetailedSummary();
        Same(PartyLog.Filter(struck), Open(struck), "A blow against the party reads the same under both");
        CombatResult guarded = Blow(field, foeStruck: false);
        guarded.CombatExpertisePenalty = -3;
        Assert(PartyLog.Filter(guarded.GetDetailedSummary()).Contains("Combat Expertise (-3 atk)"), "but not what the foe's own feat gives its AC", PartyLog.Filter(guarded.GetDetailedSummary()));
    }

    private static void TestCritImmunity()
    {
        using var field = new Field();
        CombatResult blow = Blow(field);
        blow.IsCritThreat = true;
        blow.CritImmunityPrevented = true;
        blow.ConfirmationRoll = 3;
        blow.ConfirmationTotal = 8;
        string line = PartyLog.Filter(blow.GetDetailedSummary());
        Assert(line.Contains("= 8 - not confirmed") && !line.Contains("immune"), "A threat that was not confirmed tells nothing of an immunity", line);
        Assert(Open(blow.GetDetailedSummary()).Contains("= 8 vs AC 15 - not confirmed; the target is immune to critical hits: normal damage"), "Open information does");
        blow.CritEffectsOnly = true;
        Assert(PartyLog.Filter(blow.GetDetailedSummary()).Contains("confirmed, but the target is immune to critical hits"), "One that was confirmed and did nothing shows it");
    }

    private static void TestMitigation()
    {
        using var field = new Field();
        CharacterController foe = field.Foe;
        DamageResolutionResult Dealt(int raw, int final, int resist, string note = null)
        {
            var r = new DamageResolutionResult { Target = foe, RawDamage = raw, FinalDamage = final, ResistanceApplied = resist };
            if (note != null)
                r.Notes.Add(note);
            return r;
        }
        void Check(DamageResolutionResult r, string open, string fair, string name)
        {
            string text = GameManager.DescribeMitigation(r);
            Same(Open(text), open, name + ", open");
            Same(PartyLog.Filter(text), fair, name + ", fair");
            Assert(!r.GetMitigationSummary().Contains("<"), name + ": the summary itself has no tag");
        }
        Check(Dealt(12, 2, 10), " (12 rolled; Resist 10)", " (12 rolled; partly prevented)", "Some got through");
        Check(Dealt(8, 0, 8), " (8 rolled; Resist 8)", " (8 rolled; no effect)", "None did");
        Check(Dealt(8, 8, 0, "bypasses Protection from Arrows"), " (8 rolled; bypasses Protection from Arrows)", "", "A ward that did not count");
        Check(Dealt(8, 8, 0), Open(GameManager.DescribeMitigation(Dealt(8, 8, 0))), Open(GameManager.DescribeMitigation(Dealt(8, 8, 0))), "Nothing to tell");
        foe = field.Hero;
        Check(Dealt(12, 2, 10), " (12 rolled; Resist 10)", " (12 rolled; Resist 10)", "The party's own");

        DamageResolutionResult real = GameManager.ApplyDamagePacket(field.Foe, 1, DamagePackets.Spell("Test", DamageType.Fire));
        Assert(real.Target == field.Foe, "ApplyDamagePacket names who took it");
    }

    private static void TestSpellLines()
    {
        using var field = new Field();
        SpellResult result = SpellCaster.Cast(SpellDatabase.GetSpell(SpellNames.MAGIC_MISSILE).Clone(), field.Hero.Stats, field.Foe.Stats, null, false, false, field.Hero, field.Foe);
        Assert(result.Target == field.Foe, "The cast's result names its target");
        string text = result.GetFormattedLog();
        string hp = $"  Foe: {result.TargetHPBefore} → {result.TargetHPAfter} HP";
        Assert(HasLine(Open(text), hp), "Open information: the target's hit points", Open(text));
        string fair = PartyLog.Filter(text);
        Assert(!HasLine(fair, hp) && !fair.Contains(" HP") && fair.Contains($"= {result.DamageDealt} final damage"), "Fair information: the damage without them", fair);
        result.MitigationSummary = "Resist 5";
        result.DamageDealt = Mathf.Max(0, result.DamageRolled - 1);
        text = result.GetFormattedLog();
        Assert(HasLine(Open(text), "    Mitigation: Resist 5") && !PartyLog.Filter(text).Contains("Resist") && PartyLog.Filter(text).Contains("Mitigation: "), "What held some back is not named", PartyLog.Filter(text));
    }

    private static void TestHealing()
    {
        using var field = new Field();
        SpellResult healed = null;
        for (int i = 0; i < 40 && (healed == null || healed.HealingDone <= 0); i++) // a touch attack may miss
        {
            field.Foe.Stats.CurrentHP = field.Foe.Stats.TotalMaxHP - 1;
            healed = SpellCaster.Cast(SpellDatabase.GetSpell(SpellNames.CURE_LIGHT_WOUNDS).Clone(), field.Hero.Stats, field.Foe.Stats, null, false, true, field.Hero, field.Foe);
        }
        string text = healed.GetFormattedLog(), open = Open(text), fair = PartyLog.Filter(text);
        Assert(HasLine(open, "    = 1 HP restored") && HasLine(open, $"  Foe: {healed.TargetHPBefore} → {healed.TargetHPAfter} HP"), "Open information: what was restored", open);
        Assert(fair.Contains($"= {healed.HealRolled}") && !fair.Contains("restored") && !fair.Contains($"→ {healed.TargetHPAfter} HP"), "Fair information: the roll, but not how much was missing", fair);
        Same(Hashed(text), Hashed(open), "and it hashes as the open line");
    }

    private static void TestDefenseNotes()
    {
        using var field = new Field();
        field.Foe.Stats.CreatureType = "Undead";
        string note = StunningFistRules.ApplyOnHit(field.Hero, field.Foe, 5).Note;
        Same(Open(note), "Stunning Fist: Foe is immune (undead; PHB p.101).", "Open information: why a creature cannot be stunned");
        Same(PartyLog.Filter(note), "Stunning Fist: Foe is immune.", "Fair information: only that it cannot");
    }

    private static void TestCoupDeGrace()
    {
        using var field = new Field();
        CharacterController foe = field.Foe;
        TestHelpers.SetGridPosition(foe, 61, 60);
        FairBoard.Wear(field.Hero, ItemID.WeaponLongsword, EquipSlot.RightHand);
        ItemData armor = ItemDatabase.CloneItem(ItemID.ArmorChainShirt);
        armor.Enchantment = new ItemEnchantmentData();
        armor.Enchantment.Abilities.Add(EnchantmentType.FortificationHeavy);
        global::Inventory worn = foe.GetComponent<InventoryComponent>().CharacterInventory;
        worn.DirectEquip(armor, EquipSlot.Armor);
        worn.RecalculateStats();
        foe.Stats.AddDamageReduction(3, DamageBypassTag.Silver);
        foe.ApplyCondition(CombatConditionType.Unconscious, 5, "Test");
        Func<int, string, int, int> before = ScenarioHooks.RollFilter;
        SpecialAttackResult cdg;
        try
        {
            ScenarioHooks.RollFilter = (sides, context, natural) => sides == 100 ? 1 : sides == 20 ? 20 : natural; // the fortification works, the save succeeds
            cdg = field.Hero.ExecuteSpecialAttack(SpecialAttackType.CoupDeGrace, foe);
        }
        finally { ScenarioHooks.RollFilter = before; }
        string text = cdg.Log ?? "", open = Open(text), fair = PartyLog.Filter(text);
        Assert(cdg.Success && Regex.IsMatch(open, @"Fortification \(\d+%\): critical hit") && open.Contains("DR 3"), "Open information: the fortification's chance and the damage reduction", open);
        Assert(fair.Contains("Fortification: critical hit") && !fair.Contains("%") && !fair.Contains("DR 3") && !fair.Contains(" → "), "Fair information: that the critical was turned, no numbers", fair);
        Assert(fair.Contains($"= {cdg.RawDamage}; ") && fair.Contains($"mitigated to {cdg.DamageDealt}. "), "and that damage was held back, from the two totals that stay", fair);
        Same(Hashed(text), Hashed(open), "and it hashes as the open line");
    }

    private static void TestARealAttack()
    {
        using var field = new Field();
        TestHelpers.SetGridPosition(field.Foe, 61, 60);
        CombatResult r = field.Hero.Attack(field.Foe, false, 0, null);
        string text = r.GetDetailedSummary(), open = Open(text), fair = PartyLog.Filter(text);
        Assert(open.Contains($"= {r.TotalRoll} vs AC {r.TargetAC} - ") && fair.Contains($"= {r.TotalRoll} - ") && !fair.Contains("vs AC"), "An attack made by the rules reads so", fair);
        Same(Hashed(text), Hashed(open), "and hashes as the open line");
    }

    // ── Everything else (step 22c) ──

    /// <summary>Runs <paramref name="body"/> with every d20 showing <paramref name="d20"/>.</summary>
    private static T Rolled<T>(int d20, Func<T> body)
    {
        Func<int, string, int, int> before = ScenarioHooks.RollFilter;
        try
        {
            ScenarioHooks.RollFilter = (sides, context, natural) => sides == 20 ? d20 : natural;
            return body();
        }
        finally { ScenarioHooks.RollFilter = before; }
    }

    private static int Count(string text, string what) => Regex.Matches(text, Regex.Escape(what)).Count;

    /// <summary>What holds for every tagged text: the harness reads the open line, and no tag is ever drawn.</summary>
    private static void Sound(string text, string name)
        => Assert(text.Contains("<link") && Hashed(text) == Hashed(Open(text)) && !Open(text).Contains("<link") && !PartyLog.Filter(text).Contains("<link"),
            name + ": tagged, hashed as the open line, and no tag drawn", text);

    private static void TestSaves()
    {
        using var field = new Field();
        string Line(CharacterController who, int die, int dc)
        {
            var sb = new System.Text.StringBuilder();
            Rolled(die, () => SpellSaveResolver.RollSave(who, SaveType.Will, dc)).AppendToLog(sb);
            return sb.ToString().TrimEnd();
        }
        int bonus = SpellSaveResolver.RollSave(field.Foe, SaveType.Will, 15).Modifier;
        string line = Line(field.Foe, 12, 15), outcome = 12 + bonus >= 15 ? "SAVED" : "FAILED";
        Same(Open(line), $"  Will: d20(12) + {bonus} = {12 + bonus} vs DC 15 → {outcome}", "Open information: a save's die and bonus");
        Same(PartyLog.Filter(line), $"  Will: {12 + bonus} vs DC 15 → {outcome}", "Fair information: the total and the outcome");
        Sound(line, "A save");
        line = Line(field.Foe, 20, 60);
        Same(Open(line), $"  Will: d20(20) + {bonus} = {20 + bonus} vs DC 60 → SAVED (natural 20)", "Open information: a natural 20");
        Same(PartyLog.Filter(line), "  Will: vs DC 60 → SAVED (natural 20)", "Fair information: a natural 20 without the total, which would be the bonus");
        line = Line(field.Hero, 12, 15);
        Same(PartyLog.Filter(line), Open(line), "The party's own save reads the same under both");

        SavingThrowResolver.SaveResult resolved = Rolled(12, () => SavingThrowResolver.ResolveWillSave(field.Foe.Stats, 15, "Test"));
        Assert(Open(resolved.LogMessage).Contains("12") && !PartyLog.Filter(resolved.LogMessage).Contains("d20") && PartyLog.Filter(resolved.LogMessage).Contains((12 + bonus).ToString()),
            "The saves of SavingThrowResolver likewise", PartyLog.Filter(resolved.LogMessage));
        Sound(resolved.LogMessage, "SavingThrowResolver's line");
        Same(PartyLog.Filter("Will" + PartyLog.Save(field.Foe, "", 17, "") + " vs DC 15"), "Will 17 vs DC 15", "A line with the total alone keeps it");
        Same(PartyLog.Filter("Will" + PartyLog.Save(field.Foe, "", 9, " (natural 20)") + " vs DC 15 (natural 20)"), "Will vs DC 15 (natural 20)", "but not next to the natural roll");
    }

    /// <summary>What <paramref name="act"/> sends to the combat log, tags and colours as the harness hears them.</summary>
    private static string Heard(Action act)
    {
        var heard = new List<string>();
        Action<string> before = ScenarioHooks.CombatLog;
        try
        {
            ScenarioHooks.CombatLog = heard.Add;
            act();
        }
        finally { ScenarioHooks.CombatLog = before; }
        return string.Join("\n", heard);
    }

    /// <summary>Lines worded in their own way: beside a natural 1 the total is gone with the die, since the total less 1 is the bonus.</summary>
    private static void TestNaturalRolls()
    {
        using var field = new Field();
        CharacterController foe = field.Foe, hero = field.Hero;
        foe.Stats.Bonuses.Set("test:party-log", BonusTarget.AllSaves, BonusType.Untyped, 30);
        int reflex = Rolled(1, () => SaveRollRules.Roll(foe.Stats, SavingThrowType.Reflex, 14, null, null)).Total;
        int will = Rolled(1, () => SaveRollRules.Roll(foe.Stats, SavingThrowType.Will, 14, null, null)).Total;
        void Gone(string text, string open, string fair, int total, string name)
        {
            Assert(Open(text).Contains(open), name + ": open information shows the total", Open(text));
            Assert(PartyLog.Filter(text).Contains(fair) && !Regex.IsMatch(PartyLog.Filter(text), $@"\b{total}\b"), name + ": fair information does not", PartyLog.Filter(text));
            Sound(text, name);
        }

        var notes = new List<string>();
        var javelin = new JavelinOfLightningBehavior();
        javelin.Initialize(new ItemData { Name = "Javelin of Lightning" });
        Rolled(1, () => javelin.Activate(foe, notes));
        Gone(string.Join("\n", notes), $"fails save (Reflex DC 14: {reflex}, natural 1), takes", "fails save (Reflex DC 14, natural 1), takes", reflex, "Javelin of Lightning");

        notes.Clear();
        var arrow = new SleepArrowBehavior();
        arrow.Initialize(new ItemData { Name = "Sleep Arrow" });
        Rolled(1, () => { arrow.OnHitApplied(foe, 1, notes); return 0; });
        Gone(string.Join("\n", notes), $" failed: 1, total {will})", " failed)", will, "Sleep Arrow");
        foe.RemoveCondition(CombatConditionType.Asleep); // which takes its Dexterity

        if (GameManager.Instance == null || GameManager.Instance.CombatUI == null)
        {
            Assert(false, "Entangle and the countersong need the scene");
            return;
        }
        var host = new GameObject("PartyLogTests_Entangle");
        try
        {
            EntangleAreaEffect entangle = host.AddComponent<EntangleAreaEffect>();
            entangle.Caster = hero;
            entangle.SaveDC = 14;
            var again = typeof(EntangleAreaEffect).GetMethod("OnCreatureInAreaAtRoundStart", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            string text = Heard(() => Rolled(1, () => again.Invoke(entangle, new object[] { foe })));
            Gone(text, $"becomes entangled again! Reflex {reflex} vs DC 14 (natural 1)", "becomes entangled again! Reflex vs DC 14 (natural 1)", reflex, "Entangle, a later round");
        }
        finally { Object.DestroyImmediate(host); }

        List<CharacterController> party = GameManager.Instance.PCs;
        CharacterController bard = field.Add("Bard", CharacterTeam.Enemy, 64);
        bard.Stats.BardBardicMusic = new BardicMusicData();
        bard.Stats.BardBardicMusic.Initialize(5, 2, 8);
        bard.Stats.BardBardicMusic.StartPerformance(BardicAbility.Countersong);
        bard.Stats.BardBardicMusic.LastPerformCheck = 25;
        party.Add(bard);
        party.Add(foe);
        try
        {
            string text = Heard(() => Rolled(1, () => SaveRollRules.Roll(foe.Stats, SavingThrowType.Will, 14, SaveContext.ForSpellId(SpellNames.SOUND_BURST), null)));
            Gone(text, $"in place of its save ({will}, natural 1) against", "in place of its save (natural 1) against", will, "A countersong");
        }
        finally
        {
            party.Remove(bard);
            party.Remove(foe);
        }

        string Rest(string suffix) => PartyLog.Filter("Reflex negates (" + PartyLog.Save(foe, "", "d20 12 + 5 = ", "17 ", suffix) + "vs DC 15).");
        Same(Rest(""), "Reflex negates (17 vs DC 15).", "Another wording: the total stays");
        Same(Rest(" (natural 20)"), "Reflex negates (vs DC 15).", "and goes beside a natural roll");
    }

    private static void TestMagicVestment()
    {
        using var field = new Field();
        var handler = typeof(GameManager).GetMethod("TryResolveMagicVestmentSpellEffect", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (GameManager.Instance == null || handler == null)
        {
            Assert(false, "Magic Vestment needs the scene and its handler");
            return;
        }
        SpellData spell = SpellDatabase.GetSpell(SpellNames.MAGIC_VESTMENT).Clone();
        string text = Heard(() => handler.Invoke(GameManager.Instance, new object[] { field.Foe, field.Foe, spell, null }));
        Assert(Regex.IsMatch(Open(text), @"   \+\d enhancement bonus to armor \(CL"), "Open information: Magic Vestment's bonus", Open(text));
        Assert(PartyLog.Filter(text).Contains("   enhancement bonus to armor (CL") && PartyLog.Filter(text).Contains("casts Magic Vestment"), "Fair information: that it was cast, not its bonus", PartyLog.Filter(text));
        Sound(text, "Magic Vestment");
    }

    private static void TestSpellResistance()
    {
        using var field = new Field();
        field.Foe.Stats.SpellResistance = 18;
        var sb = new System.Text.StringBuilder();
        Rolled(9, () => SpellSaveResolver.RollSpellResistance(field.Hero, field.Foe, 5)).AppendToLog(sb);
        string line = sb.ToString().TrimEnd();
        Assert(Open(line).Contains("= 14 vs SR 18 → BLOCKED by SR"), "Open information: the spell resistance", Open(line));
        Assert(PartyLog.Filter(line).Contains("d20(9) + 5 = 14 → BLOCKED by SR"), "Fair information: the caster's check and that it was blocked", PartyLog.Filter(line));
        Sound(line, "A spell resistance check");
    }

    private static void TestOpposedChecks()
    {
        using var field = new Field();
        CharacterController hero = field.Hero, foe = field.Foe;
        TestHelpers.SetGridPosition(foe, 61, 60);
        FairBoard.Wear(hero, ItemID.WeaponLongsword, EquipSlot.RightHand);
        FairBoard.Wear(foe, ItemID.WeaponLongsword, EquipSlot.RightHand);
        // Every d20 shows 13: a hidden die is one "13" less.
        void Check(SpecialAttackType type, CharacterController actor, CharacterController target, string die)
        {
            string who = (actor == hero ? "The party's " : "A foe's ") + type;
            string text = Rolled(13, () => actor.ExecuteSpecialAttack(type, target)).Log ?? "";
            string open = Open(text), fair = PartyLog.Filter(text);
            Sound(text, who);
            Assert(Count(open, die) >= 2 && Count(fair, die) < Count(open, die) && Count(fair, die) >= 1, $"{who}: a stranger's die is gone, the party's stays", $"open [{open}] fair [{fair}]");
            if (actor == hero)
                Assert(!Regex.IsMatch(fair, @"[Tt]ouch AC"), who + ": no touch armor class of the foe", fair);
        }
        foreach (bool party in new[] { true, false })
        {
            CharacterController actor = party ? hero : foe, target = party ? foe : hero;
            Check(SpecialAttackType.Trip, actor, target, "d20 13");
            foreach (CharacterController c in new[] { hero, foe })
                c.RemoveCondition(CombatConditionType.Prone);
            Check(SpecialAttackType.Feint, actor, target, "13+");
        }

        void Breakdown(string text, string name)
        {
            Sound(text, name);
            Assert(PartyLog.Filter(text).Split('\n').Length < Open(text).Split('\n').Length, name + ": the foe's terms are left out", PartyLog.Filter(text));
        }
        SpecialAttackResult disarm = Rolled(13, () => hero.ExecuteSpecialAttack(SpecialAttackType.Disarm, foe));
        Breakdown(disarm.Log, "Disarm");
        FairBoard.Wear(foe, ItemID.WeaponLongsword, EquipSlot.RightHand);
        FairBoard.Wear(hero, ItemID.WeaponLongsword, EquipSlot.RightHand);
        SpecialAttackResult sunder = Rolled(13, () => hero.ExecuteSpecialAttack(SpecialAttackType.Sunder, foe));
        Sound(sunder.Log, "Sunder");
        Assert(Open(sunder.Log).Contains("Defender check: d20 13") && !PartyLog.Filter(sunder.Log).Contains("Defender check: d20"), "Sunder: the defender's terms are left out", PartyLog.Filter(sunder.Log));
        SpecialAttackResult grapple = Rolled(13, () => hero.ExecuteSpecialAttack(SpecialAttackType.Grapple, foe));
        Sound(grapple.Log, "Grapple");
        Assert(!PartyLog.Filter(grapple.Log).Contains("ouch AC"), "Grapple: no touch armor class", PartyLog.Filter(grapple.Log));
    }

    private static void TestCheckLines()
    {
        using var field = new Field();
        CharacterController foe = field.Foe;
        for (int i = 0; i < 40; i++)
            foe.RunTracker.RoundsInARow++;
        string line = Rolled(20, () => { RunRules.TryKeepRunning(foe, out string log); return log; });
        Assert(line != null && Open(line).Contains("Constitution d20(20)") && !PartyLog.Filter(line).Contains("d20") && PartyLog.Filter(line).Contains("vs DC 10"),
            "A foe's Constitution check to run on: the total only", line);
        Sound(line ?? "", "The run check");
    }

    private static void TestHitPointStates()
    {
        using var field = new Field();
        if (GameManager.Instance == null || GameManager.Instance.CombatUI == null)
        {
            Assert(false, "The state lines need the scene");
            return;
        }
        var heard = new List<string>();
        Action<string> before = ScenarioHooks.CombatLog;
        try
        {
            ScenarioHooks.CombatLog = heard.Add;
            field.Foe.Stats.CurrentHP = 0;
            field.Foe.Stats.CurrentHP = -4;
        }
        finally { ScenarioHooks.CombatLog = before; }
        string text = string.Join("\n", heard);
        Assert(Open(text).Contains("Foe is DISABLED at 0 HP (one move") && Open(text).Contains("Foe is DYING at -4 HP and falls"), "Open information: the hit points of a fallen foe", Open(text));
        Assert(PartyLog.Filter(text).Contains("Foe is DISABLED (one move") && PartyLog.Filter(text).Contains("Foe is DYING and falls"), "Fair information: its state alone", PartyLog.Filter(text));
    }

    private static void TestReasons()
    {
        using var field = new Field();
        CharacterController big = field.Add("Big", CharacterTeam.Enemy, 62, level: 9);
        SpellResult daze = SpellCaster.Cast(SpellDatabase.GetSpell(SpellNames.DAZE_MONSTER).Clone(), field.Hero.Stats, big.Stats, null, false, false, field.Hero, big);
        string why = daze.NoEffectReason ?? "";
        Same(Open(why), "Immune (7+ HD). Target has 9 HD.", "Open information: why a spell did nothing");
        Same(PartyLog.Filter(why), "Immune.", "Fair information: that it did nothing, not its Hit Dice");
        Sound(why, "The reason");
        Same(PartyLog.Filter($"Foe is {PartyLog.Unaffected(field.Foe, "immune to disease")}!"), "Foe is unaffected!", "An immunity reads \"unaffected\"");
        Same(PartyLog.Filter($"Foe{PartyLog.Hd(field.Foe, " (3 HD)")} sleeps.{PartyLog.Hd(null, " Remaining: 2")}"), "Foe sleeps.", "Hit Dice and a pool's remainder are gone");
    }

    private static void TestWards()
    {
        using var field = new Field();
        SpellResult armor = SpellCaster.Cast(SpellDatabase.GetSpell(SpellNames.MAGE_ARMOR).Clone(), field.Foe.Stats, field.Foe.Stats, null, false, true, field.Foe, field.Foe);
        string text = armor.GetFormattedLog();
        Assert(Open(text).Contains("+4 armor AC bonus (Mage Armor)") && PartyLog.Filter(text).Contains("Mage Armor") && !PartyLog.Filter(text).Contains("+4"), "A foe's ward: that it stands, not its number", PartyLog.Filter(text));
        armor = SpellCaster.Cast(SpellDatabase.GetSpell(SpellNames.MAGE_ARMOR).Clone(), field.Hero.Stats, field.Hero.Stats, null, false, true, field.Hero, field.Hero);
        Same(PartyLog.Filter(armor.GetFormattedLog()), Open(armor.GetFormattedLog()), "The party's own ward reads the same under both");
    }

    private static void TestDetectReport()
    {
        using var field = new Field();
        CharacterController ally = field.Add("Friend", CharacterTeam.Player, 62);
        AlignmentDetectionEffectData report = AlignmentDetectionEffectData.CreateFromSpell(SpellNames.DETECT_EVIL, field.Hero);
        report.ConcentrationRounds = 3;
        report.DetectedCreatures.Add(new DetectedCreatureInfo { Creature = field.Foe, CreatureName = "Foe", AuraStrength = "Strong", HitDice = 6 });
        report.DetectedCreatures.Add(new DetectedCreatureInfo { Creature = ally, CreatureName = "Friend", AuraStrength = "Faint", HitDice = 2 });
        string text = report.GetDetectionSummary().Replace("\r", "");
        Same(Open(text), "2 evil aura(s) detected:\n  • Foe: Strong aura (HD 6)\n  • Friend: Faint aura (HD 2)", "Open information: a detect spell's report");
        Same(PartyLog.Filter(text), "2 evil aura(s) detected:\n  • Strong aura\n  • Friend: Faint aura (HD 2)", "Fair information: the auras (PHB p.218), no name and no Hit Dice of a stranger");
        Sound(text, "The report");
    }

    // ── Where it is drawn ──

    private static void TestTheFacade()
    {
        CombatUI ui = Object.FindAnyObjectByType<CombatUI>(FindObjectsInactive.Include);
        if (ui == null)
        {
            Assert(false, "The facade check needs the scene's CombatUI");
            return;
        }
        using var field = new Field();
        string probe = "[party log test]" + PartyLog.Ac(field.Foe, " vs AC 15") + " end", heard = null;
        Action<string> before = ScenarioHooks.CombatLog;
        PresentationTrace.Begin();
        try
        {
            ScenarioHooks.CombatLog = m => heard = m;
            ui.ShowCombatLog(probe);
            string drawn = PresentationTrace.Lines.LastOrDefault(l => l.Contains("[party log test]")) ?? "";
            Assert(heard == probe, "The harness hears the line with its tags", heard);
            Assert(drawn.Contains("[party log test] end"), "The panel gets the filtered one", drawn);
            int rows = PresentationTrace.Lines.Count;
            string allHidden = $"<color=#88FF88>{PartyLog.Hp(field.Foe, "Foe regenerates 2 HP.")}</color>";
            ui.ShowCombatLog(allHidden);
            Assert(heard == allHidden && PresentationTrace.Lines.Count == rows, "A line that told only hidden numbers leaves no blank row, and the harness hears it");
            ui.ShowCombatLog("");
            Assert(PresentationTrace.Lines.Count == rows + 1, "A blank row that was meant stays");

            CombatPresentation.Enqueue(new PresentationBeat { Kind = BeatKind.Deferred, Text = "A", Show = () => { } });
            ui.ShowCombatLog(probe.Replace("end", "queued"));
            IKnowledgeProvider fair = KnowledgeService.Provider;
            KnowledgeService.Provider = OmniscientKnowledgeProvider.Instance;
            try { CombatPresentation.CatchUpNow(); }
            finally { KnowledgeService.Provider = fair; }
            Assert(PresentationTrace.Lines.Any(l => l.Contains("[party log test] queued")), "A line played back later shows what the party knew when it was written");
        }
        finally
        {
            ScenarioHooks.CombatLog = before;
            CombatPresentation.Clear();
            PresentationTrace.Stop();
        }
    }
}
}
