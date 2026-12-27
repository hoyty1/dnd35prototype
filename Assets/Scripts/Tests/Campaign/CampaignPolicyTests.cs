#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using Tests.Scenarios;
using Tests.Utilities;
using UnityEngine;

namespace Tests.Campaign
{
/// <summary>
/// The level-up without a window (gameplay loop step 7): the order in which <see cref="LevelUpFlow"/> asks and what it does
/// with an answer, and the harness's <see cref="CampaignPolicy"/>, which takes every ready-made class from 1st to 8th level
/// with nothing left open. A <see cref="Judge"/> stands between the two and tests that each answer was on offer. The windows
/// go through the same flow in LevelUpGoldenTests. Average hit points, no dice. Needs Play mode (the scene GameManager builds
/// the characters).
/// </summary>
public static class CampaignPolicyTests
{
    private const int LastLevel = 8;

    private static int _passed;
    private static int _failed;
    private static readonly List<GameObject> _built = new List<GameObject>();

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("========== CAMPAIGN POLICY TESTS (gameplay loop step 7) ==========");

        GameManager gm = GameManager.Instance;
        if (!Application.isPlaying || gm == null)
        {
            Assert(false, "The suite needs Play mode with a scene GameManager");
            return;
        }

        TestHelpers.EnsureCoreDatabasesInitialized();
        HPCalculationMode hitPoints = GameSettings.Instance.hpCalculationMode;
        GameSettings.Instance.hpCalculationMode = HPCalculationMode.Average;
        try
        {
            Run(TestLists);
            foreach (string cls in ReadyMadeCharacters.Classes)
                Run(() => TestClass(gm, cls), cls);
            Run(() => TestRanger(gm), "ranger");
            Run(() => TestFeats(gm), "feats");
            Run(() => TestPreparation(gm), "preparation");
            Run(() => TestSlotOfTheRaisedScore(gm), "slots");
            Run(() => TestMulticlass(gm), "multiclass");
            Run(() => TestOrderOfQuestions(gm), "order");
            Run(() => TestLateAndDoubleAnswers(gm), "answers");
            Run(() => TestLevelNotApplied(gm), "level not applied");
            Run(() => TestOneAfterTheOther(gm), "in turn");
        }
        finally
        {
            GameSettings.Instance.hpCalculationMode = hitPoints;
        }

        Debug.Log($"====== Campaign policy results: {_passed} passed, {_failed} failed ======");
    }

    private static void Run(Action test, string name = "lists")
    {
        try { test(); }
        catch (Exception ex) { Assert(false, name + " runs to its end", ex.ToString()); }
        finally
        {
            TestHelpers.Cleanup(_built.ToArray<UnityEngine.Object>());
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

    /// <summary>The ready-made character of 1st level, as the game builds it, with <paramref name="pending"/> levels waiting.</summary>
    private static CharacterController NewHero(GameManager gm, string cls, int pending = 0)
    {
        var go = new GameObject("CampaignPolicyTest_" + cls);
        _built.Add(go);
        CharacterController hero = go.AddComponent<CharacterController>();
        gm.Harness_BuildCreatedCharacter(hero, ReadyMadeCharacters.Get(cls, 1));
        hero.Stats.PendingLevelUps = pending;
        return hero;
    }

    /// <summary>One level, as a fight awards it; false when the level-up did not come to its end.</summary>
    private static bool LevelUp(CharacterController hero, ILevelUpDecider decider)
    {
        hero.Stats.PendingLevelUps++;
        hero.Stats.EnsureMulticlassDataInitialized();
        int ends = 0;
        LevelUpFlow.Run(hero, decider, () => ends++);
        return ends == 1 && hero.Stats.PendingLevelUps == 0;
    }

    /// <summary>What a finished level leaves open: a choice, a skill point, a spell to learn, a slot that some spell fits.</summary>
    private static List<string> LeftOpen(CharacterController hero)
    {
        CharacterStats stats = hero.Stats;
        var open = new List<string>();
        if (stats.PendingLevelUps != 0)
            open.Add(stats.PendingLevelUps + " levels");
        if (RangerRules.HasPendingChoices(stats))
            open.Add("a ranger's choice");
        if (stats.AvailableSkillPoints != 0)
            open.Add(stats.AvailableSkillPoints + " skill points");
        open.AddRange(stats.ClassLevels.Where(e => stats.GetClassSkillPointPool(e.ClassName) != 0).Select(e => stats.GetClassSkillPointPool(e.ClassName) + " points in the pool of " + e.ClassName));
        SpellcastingComponent spells = hero.Spellcasting;
        if (spells == null)
            return open;
        foreach (SpontaneousCastingData known in spells.SpontaneousClasses)
            for (int level = 0; level <= 9; level++)
                if (known.GetAvailableSlots(level) > 0)
                    open.Add(known.GetAvailableSlots(level) + " spells known of level " + level);
        open.AddRange(spells.SpellSlots.Where(s => !s.HasSpell).Select(s => $"a {s.CasterClassName} slot of level {s.Level}{(s.IsDomainSlot ? " (domain)" : "")}"));
        return open;
    }

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Hands each question on and tests the answer against what <see cref="LevelUpRules"/> offers: right number, each on offer,
    /// none twice. Notes the questions in their order.
    /// </summary>
    private sealed class Judge : ILevelUpDecider
    {
        private readonly ILevelUpDecider _inner;
        public readonly List<string> Asked = new List<string>();
        public readonly List<string> Wrong = new List<string>();
        /// <summary>Feats and spells that came from no fixed list.</summary>
        public readonly List<string> OffList = new List<string>();

        public Judge(ILevelUpDecider inner) => _inner = inner;

        public bool IsSynchronous => _inner.IsSynchronous;

        private void Test(bool right, LevelUpSession session, string what)
        {
            if (!right)
                Wrong.Add(session.Stats.ClassSummary + ": " + what);
        }

        public void ChooseClass(LevelUpSession session, List<string> classes, Action<string> answer)
        {
            Asked.Add("class");
            _inner.ChooseClass(session, classes, chosen => { Test(classes.Contains(chosen), session, "class " + chosen); answer(chosen); });
        }

        public void ChooseAbility(LevelUpSession session, Action<AbilityType> answer)
        {
            Asked.Add("ability");
            _inner.ChooseAbility(session, chosen => { Test(chosen != AbilityType.None, session, "no ability"); answer(chosen); });
        }

        public void MakeRangerChoices(LevelUpSession session, Action done)
        {
            Asked.Add("ranger");
            _inner.MakeRangerChoices(session, () => { Test(!RangerRules.HasPendingChoices(session.Stats), session, "a ranger's choice is open"); done(); });
        }

        public void ChooseFeats(LevelUpSession session, LevelUpFeatSource source, int count, int monkLevel, Action<IList<string>> answer)
        {
            Asked.Add(source + " feat");
            _inner.ChooseFeats(session, source, count, monkLevel, feats =>
            {
                Test(feats.Count == count, session, feats.Count + " of " + count + " feats");
                for (int i = 0; i < feats.Count; i++)
                {
                    List<string> before = feats.Take(i).ToList();
                    FeatNameParser.TryParse(feats[i], out string name, out string option);
                    List<string> options = LevelUpRules.FeatOptions(session.Stats, name, before);
                    Test(LevelUpRules.FeatChoices(session.Stats, source, monkLevel, before).Any(f => f.FeatName == name), session, "feat " + feats[i]);
                    Test(options.Count == 0 ? option == null : options.Any(o => Same(o, option)), session, "feat " + feats[i] + " names " + option);
                    if (!CampaignPolicy.ClassFeats.Values.SelectMany(f => f).Concat(CampaignPolicy.CommonFeats).Concat(CampaignPolicy.MonkBonusFeats).Concat(CampaignPolicy.WizardBonusFeats).Contains(name))
                        OffList.Add(name);
                }
                answer(feats);
            });
        }

        public void SpendSkillPoints(LevelUpSession session, Action done)
        {
            Asked.Add("skills");
            _inner.SpendSkillPoints(session, done);
        }

        public void ChooseSpecialization(LevelUpSession session, Action<WizardSpecialization> answer)
        {
            Asked.Add("school");
            _inner.ChooseSpecialization(session, answer);
        }

        public void ChooseFamiliar(LevelUpSession session, Action<WizardFamiliar> answer)
        {
            Asked.Add("familiar");
            _inner.ChooseFamiliar(session, answer);
        }

        public void ChooseDomains(LevelUpSession session, int count, Action<IList<string>> answer)
        {
            Asked.Add("domains");
            _inner.ChooseDomains(session, count, domains =>
            {
                Test(domains.Distinct().Count() == count && domains.All(LevelUpRules.DomainChoices(session.Stats).Contains), session, "domains " + string.Join(", ", domains));
                answer(domains);
            });
        }

        public void ChooseSpells(LevelUpSession session, LevelUpSpellOffer offer, Action<IList<string>> answer)
        {
            Asked.Add("spells");
            _inner.ChooseSpells(session, offer, spells =>
            {
                Test(spells.Count == offer.Count, session, spells.Count + " of " + offer.Count + " spells");
                for (int i = 0; i < spells.Count; i++)
                {
                    SpellData spell = offer.Spells.FirstOrDefault(s => s.SpellId == spells[i]);
                    Test(offer.CanPick(spell, spells.Take(i).ToList()), session, "spell " + spells[i]);
                    if (!CampaignPolicy.Spells[offer.ClassName].Any(level => level.Contains(spells[i])))
                        OffList.Add(spells[i]);
                }
                answer(spells);
            });
        }

        public void PrepareSpells(LevelUpSession session, Action done)
        {
            Asked.Add("preparation");
            _inner.PrepareSpells(session, done);
        }
    }

    // ========== THE FIXED LISTS ==========

    private static void TestLists()
    {
        List<string> feats = CampaignPolicy.ClassFeats.Values.SelectMany(f => f).Concat(CampaignPolicy.CommonFeats).ToList();
        string unknown = string.Join(", ", feats.Where(f => FeatDefinitions.GetFeat(f) == null));
        Assert(unknown == "", "Every feat of the lists is a feat of the game", unknown);
        List<string> wizard = FeatDefinitions.GetAllWizardBonusFeats().Select(f => f.FeatName).ToList();
        Assert(CampaignPolicy.WizardBonusFeats.All(wizard.Contains) && CampaignPolicy.MonkBonusFeats.All(f => FeatDefinitions.GetFeat(f) != null), "So is every bonus feat of the wizard and the monk");
        string missing = string.Join(", ", ReadyMadeCharacters.Classes.Where(c => !CampaignPolicy.ClassFeats.ContainsKey(c) || !CampaignPolicy.MainAbility.ContainsKey(c)));
        Assert(missing == "", "Each class has a main ability score and a feat list", missing);

        var wrong = new List<string>();
        foreach (KeyValuePair<string, string[][]> cls in CampaignPolicy.Spells)
            for (int level = 0; level < cls.Value.Length; level++)
            {
                List<SpellData> list = SpellDatabase.GetSpellsForClassAtLevel(cls.Key, level);
                wrong.AddRange(cls.Value[level].Where(id => !list.Any(s => s.SpellId == id && !s.IsPlaceholder)).Select(id => cls.Key + " " + level + " " + id));
                if (cls.Value[level].Distinct().Count() != cls.Value[level].Length)
                    wrong.Add(cls.Key + " " + level + " names a spell twice");
            }
        Assert(wrong.Count == 0, "Every spell of the lists is on its class's list at that level and does something", string.Join(", ", wrong));
    }

    // ========== EVERY CLASS TO 8TH LEVEL ==========

    private static void TestClass(GameManager gm, string cls)
    {
        List<string> first = ToLastLevel(gm, cls, true), second = ToLastLevel(gm, cls, false);
        int differs = Enumerable.Range(0, Mathf.Max(first.Count, second.Count)).FirstOrDefault(i => i >= first.Count || i >= second.Count || first[i] != second[i]);
        Assert(first.SequenceEqual(second), cls + ": the same choices every time", $"from line {differs}: {first.ElementAtOrDefault(differs)} / {second.ElementAtOrDefault(differs)}");
    }

    /// <summary>The hero after each level, and what the policy noted.</summary>
    private static List<string> ToLastLevel(GameManager gm, string cls, bool test)
    {
        CharacterController hero = NewHero(gm, cls);
        var lines = new List<string>();
        var judge = new Judge(new CampaignPolicy(null, lines.Add));
        var stuck = new List<string>();
        var open = new List<string>();
        AbilityType main = CampaignPolicy.MainAbility[cls];
        int score = Score(hero.Stats, main);
        while (hero.Stats.GetHitDice() < LastLevel && stuck.Count == 0)
        {
            hero.Stats.Level++; // as CharacterStats.AddExperience does
            if (!LevelUp(hero, judge))
                stuck.Add("to " + hero.Stats.Level);
            open.AddRange(LeftOpen(hero).Select(o => "at " + hero.Stats.Level + " " + o));
            lines.Add(CharacterDump.Of(hero).Line());
        }
        if (!test)
            return lines;
        Debug.Log(cls + ":\n" + string.Join("\n", lines));
        Assert(stuck.Count == 0 && hero.Stats.GetClassLevel(cls) == LastLevel && hero.Stats.ClassLevels.Count == 1, cls + ": to 8th level in the present class", string.Join(", ", stuck));
        Assert(judge.Wrong.Count == 0, cls + ": every answer was on offer, and as many as asked for", string.Join("; ", judge.Wrong));
        Assert(open.Count == 0, cls + ": no choice, skill point, spell or slot is left open", string.Join("; ", open));
        Assert(judge.OffList.Count == 0, cls + ": the fixed lists are long enough", string.Join(", ", judge.OffList));
        Assert(Score(hero.Stats, main) == score + 2, cls + ": the main score was raised at 4th and at 8th level", $"{score} -> {Score(hero.Stats, main)}");
        return lines;
    }

    private static int Score(CharacterStats s, AbilityType ability)
    {
        switch (ability)
        {
            case AbilityType.STR: return s.STR;
            case AbilityType.DEX: return s.DEX;
            case AbilityType.CON: return s.CON;
            case AbilityType.INT: return s.INT;
            case AbilityType.WIS: return s.WIS;
            default: return s.CHA;
        }
    }

    // ========== SINGLE CHOICES ==========

    private static void TestRanger(GameManager gm)
    {
        CharacterController swordsman = NewHero(gm, "Ranger"), archer = NewHero(gm, "Ranger");
        archer.InventoryComp.CharacterInventory.DirectEquip(ItemDatabase.CloneItem(ItemID.WeaponLongbow), EquipSlot.RightHand);
        ItemData held = archer.GetEquippedMainWeapon();
        Assert(held != null && held.Id == ItemIDs.LONGBOW, "Control: the archer holds his bow", held != null ? held.Id : "nothing");
        foreach (CharacterController ranger in new[] { swordsman, archer })
        {
            var policy = new CampaignPolicy();
            while (ranger.Stats.Level < 5)
            {
                ranger.Stats.Level++;
                LevelUp(ranger, policy);
            }
        }
        Assert(swordsman.Stats.RangerCombatStyle.Style == RangerCombatStyle.TwoWeaponFighting && archer.Stats.RangerCombatStyle.Style == RangerCombatStyle.Archery,
            "A ranger's combat style follows what he holds: archery with a bow, else two weapons", swordsman.Stats.RangerCombatStyle.Style + ", " + archer.Stats.RangerCombatStyle.Style);
        string enemies = string.Join(", ", archer.Stats.RangerFavoredEnemies.Enemies.Select(e => e.CreatureType + " +" + e.Bonus));
        Assert(enemies == "Magical Beast +4, Humanoid (Elf) +2", "The favored enemy of 1st level is kept and raised at 5th, where the next one comes (PHB p.47)", enemies);
    }

    private static void TestFeats(GameManager gm)
    {
        CharacterController fighter = NewHero(gm, "Fighter");
        fighter.Stats.Level = 2;
        LevelUpSession session = LevelUpRules.Open(fighter);
        IList<string> feats = null;
        new CampaignPolicy().ChooseFeats(session, LevelUpFeatSource.General, 1, 0, f => feats = f);
        Assert(feats != null && feats.SequenceEqual(new[] { "Cleave" }), "The first feat of the class's list that is offered", string.Join(", ", feats ?? new List<string>()));

        fighter.Stats.Level = 4;
        fighter.Stats.ClassLevels[0].Level = 4;
        fighter.Stats.InvalidateClassLevelCache();
        LevelUpRules.ApplyFeats(fighter.Stats, new[] { "Cleave", "Weapon Focus (Greataxe)" });
        new CampaignPolicy().ChooseFeats(LevelUpRules.Open(fighter), LevelUpFeatSource.FighterBonus, 2, 0, f => feats = f);
        ItemData axe = ItemDatabase.CloneItem(ItemID.WeaponGreataxe);
        string withSword = feats[0];
        fighter.InventoryComp.CharacterInventory.DirectEquip(axe, EquipSlot.RightHand);
        new CampaignPolicy().ChooseFeats(LevelUpRules.Open(fighter), LevelUpFeatSource.FighterBonus, 2, 0, f => feats = f);
        Assert(Same(withSword, "Weapon Specialization (Longsword)") && Same(feats[0], "Weapon Specialization (Greataxe)"), "A feat names the weapon in hand", withSword + ", " + feats[0]);
    }

    /// <summary>A level keeps what was prepared, spent slots too, and fills the new slots.</summary>
    private static void TestPreparation(GameManager gm)
    {
        CharacterController wizard = NewHero(gm, "Wizard");
        SpellSlot sleep = wizard.Spellcasting.SpellSlots.First(s => s.PreparedSpell.SpellId == SpellNames.SLEEP);
        sleep.IsUsed = true;
        List<string> before = Prepared(wizard);
        wizard.Stats.Level = 2;
        LevelUp(wizard, new CampaignPolicy());
        List<string> after = Prepared(wizard), added = new List<string>(after);
        bool kept = before.All(added.Remove);
        Assert(kept && added.Count == 2 && after.Count == wizard.Spellcasting.SpellSlots.Count, "The spells prepared before stay, and the new slots are filled", string.Join(", ", before) + " -> " + string.Join(", ", after));
        Assert(added.Contains("1 " + SpellNames.MAGE_ARMOR) || added.Contains("1 " + SpellNames.SHIELD), "A spell just learned goes into a new slot of its level", string.Join(", ", added));
        Assert(wizard.Spellcasting.SpellSlots.Count(s => s.IsUsed) == 1 && wizard.Spellcasting.SpellSlots.Single(s => s.IsUsed).PreparedSpell.SpellId == SpellNames.SLEEP,
            "A slot spent before the level is still spent after it");
    }

    /// <summary>
    /// A wizard who takes his 4th level as a fighter goes through no spell step, so the slot of the score raised at that level
    /// comes with the end of the level only.
    /// </summary>
    private static void TestSlotOfTheRaisedScore(GameManager gm)
    {
        CharacterController wizard = NewHero(gm, "Wizard");
        wizard.Stats.INT = 13;
        for (int level = 2; level <= 4; level++)
        {
            wizard.Stats.Level = level;
            LevelUp(wizard, new CampaignPolicy(level == 4 ? "Fighter" : null));
        }
        List<SpellSlot> second = wizard.Spellcasting.SpellSlots.Where(s => s.Level == 2).ToList();
        Assert(wizard.Stats.INT == 14 && wizard.Stats.GetClassLevel("Wizard") == 3 && second.Count == 2 && second.All(s => s.HasSpell),
            "Intelligence 14, raised with a fighter level, gives a wizard 3 a second slot of 2nd level (PHB p.8, p.55), and it is filled", $"Int {wizard.Stats.INT}, {second.Count} slots");
    }

    private static List<string> Prepared(CharacterController c) => c.Spellcasting.SpellSlots.Where(s => s.HasSpell).Select(s => s.Level + " " + s.PreparedSpell.SpellId).ToList();

    private static void TestMulticlass(GameManager gm)
    {
        CharacterController fighter = NewHero(gm, "Fighter"), cleric = NewHero(gm, "Cleric"), rogue = NewHero(gm, "Rogue");
        List<string> before = Prepared(cleric);
        var open = new List<string>();
        var wrong = new List<string>();
        foreach ((CharacterController hero, string other) in new[] { (fighter, "Wizard"), (cleric, "Wizard"), (rogue, "Cleric") })
        {
            var judge = new Judge(new CampaignPolicy(other));
            for (int level = 2; level <= 3; level++)
            {
                hero.Stats.Level = level;
                LevelUp(hero, judge);
                open.AddRange(LeftOpen(hero).Select(o => hero.Stats.ClassSummary + " " + o));
                if (level == 2 && hero == cleric)
                    Assert(before.All(new List<string>(Prepared(cleric)).Remove), "multiclass=: the first wizard level clears every slot (SPL-579), and the cleric's spells are prepared again", string.Join(", ", Prepared(cleric)));
            }
            wrong.AddRange(judge.Wrong);
        }
        string classes = string.Join("; ", new[] { fighter, cleric, rogue }.Select(h => string.Join(" ", h.Stats.ClassLevels.Select(e => e.ClassName + " " + e.Level))));
        Assert(classes == "Fighter 2 Wizard 1; Cleric 2 Wizard 1; Rogue 2 Cleric 1", "multiclass=: the next level in the other class, then on in his own", classes);
        Assert(open.Count == 0 && wrong.Count == 0, "multiclass=: nothing is left open, and every answer was on offer", string.Join("; ", open.Concat(wrong)));
        Assert(rogue.Stats.ChosenDomains.Count == 2 && fighter.Stats.WizardSpecialization.IsGeneralist, "multiclass=: a new cleric has two domains, a new wizard is a generalist");
    }

    // ========== THE FLOW ==========

    private static void TestOrderOfQuestions(GameManager gm)
    {
        CharacterController cleric = NewHero(gm, "Cleric", 0);
        var judge = new Judge(new CampaignPolicy("Wizard"));
        cleric.Stats.Level = 2;
        LevelUp(cleric, judge);
        string asked = string.Join(", ", judge.Asked);
        Assert(asked == "class, skills, school, familiar, spells, preparation", "A new wizard is asked in the order of PHB p.58, the preparation last", asked);

        CharacterController ranger = NewHero(gm, "Ranger", 0);
        judge = new Judge(new CampaignPolicy());
        for (int level = 2; level <= 4; level++)
        {
            ranger.Stats.Level = level;
            judge.Asked.Add("|");
            LevelUp(ranger, judge);
        }
        asked = string.Join(", ", judge.Asked);
        Assert(asked == "|, class, ranger, skills, |, class, General feat, skills, |, class, ability, skills", "The ranger's choices stand before the feats, the ability score before both", asked);

        CharacterController rogue = NewHero(gm, "Rogue", 0);
        judge = new Judge(new CampaignPolicy("Cleric"));
        rogue.Stats.Level = 3;
        rogue.Stats.PendingLevelUps = 1; // and one more: two levels in one go
        LevelUp(rogue, judge);
        asked = string.Join(", ", judge.Asked);
        Assert(rogue.Stats.PendingLevelUps == 0 && asked.StartsWith("class, skills, domains, preparation, class") && asked.EndsWith("preparation"),
            "Two levels waiting are taken one after the other; a new cleric chooses domains before the slots are filled", asked);
    }

    /// <summary>Keeps the answer to the class question; the policy answers the rest.</summary>
    private sealed class Slow : ILevelUpDecider
    {
        private readonly CampaignPolicy _policy = new CampaignPolicy();
        public Action Pending;
        public bool IsSynchronous { get; set; }
        public void ChooseClass(LevelUpSession s, List<string> classes, Action<string> answer) => Pending = () => _policy.ChooseClass(s, classes, answer);
        public void ChooseAbility(LevelUpSession s, Action<AbilityType> answer) => _policy.ChooseAbility(s, answer);
        public void MakeRangerChoices(LevelUpSession s, Action done) => _policy.MakeRangerChoices(s, done);
        public void ChooseFeats(LevelUpSession s, LevelUpFeatSource source, int count, int monkLevel, Action<IList<string>> answer) => _policy.ChooseFeats(s, source, count, monkLevel, answer);
        public void SpendSkillPoints(LevelUpSession s, Action done) => _policy.SpendSkillPoints(s, done);
        public void ChooseSpecialization(LevelUpSession s, Action<WizardSpecialization> answer) => _policy.ChooseSpecialization(s, answer);
        public void ChooseFamiliar(LevelUpSession s, Action<WizardFamiliar> answer) => _policy.ChooseFamiliar(s, answer);
        public void ChooseDomains(LevelUpSession s, int count, Action<IList<string>> answer) => _policy.ChooseDomains(s, count, answer);
        public void ChooseSpells(LevelUpSession s, LevelUpSpellOffer offer, Action<IList<string>> answer) => _policy.ChooseSpells(s, offer, answer);
        public void PrepareSpells(LevelUpSession s, Action done) => _policy.PrepareSpells(s, done);
    }

    /// <summary>Keeps the last error in place of writing it: this one is meant.</summary>
    private sealed class ErrorLog : ILogHandler
    {
        private readonly ILogHandler _inner;
        public string Error;

        public ErrorLog(ILogHandler inner) => _inner = inner;

        public void LogFormat(LogType logType, UnityEngine.Object context, string format, params object[] args)
        {
            if (logType == LogType.Error)
                Error = string.Format(format, args);
            else
                _inner.LogFormat(logType, context, format, args);
        }

        public void LogException(Exception exception, UnityEngine.Object context) => _inner.LogException(exception, context);
    }

    private static void TestLateAndDoubleAnswers(GameManager gm)
    {
        CharacterController rogue = NewHero(gm, "Rogue", 1);
        rogue.Stats.Level = 2;
        var slow = new Slow();
        int ends = 0;
        LevelUpFlow.Run(rogue, slow, () => ends++);
        Assert(ends == 0 && rogue.Stats.PendingLevelUps == 1 && slow.Pending != null, "The level-up waits for an answer that comes later");
        slow.Pending();
        string after = CharacterDump.Of(rogue).Line();
        Assert(ends == 1 && rogue.Stats.GetClassLevel("Rogue") == 2, "and goes on with it");
        rogue.Stats.PendingLevelUps = 1;
        slow.Pending();
        rogue.Stats.PendingLevelUps = 0;
        Assert(ends == 1 && CharacterDump.Of(rogue).Line() == after, "A second answer to the same question does nothing");

        ILogHandler handler = Debug.unityLogger.logHandler; // the suite runner puts its own in place of Unity's
        var log = new ErrorLog(handler);
        string early;
        try
        {
            Debug.unityLogger.logHandler = log;
            LevelUpFlow.Run(rogue, slow, () => ends++);
            early = log.Error;
            slow.IsSynchronous = true;
            LevelUpFlow.Run(rogue, slow, () => ends++);
        }
        finally
        {
            Debug.unityLogger.logHandler = handler;
        }
        Assert(early == null, "A decider that may answer later is not reported", early);
        Assert(ends == 1 && log.Error != null && log.Error.Contains("did not answer the class choice"), "One that should have answered at once is an error in the log", log.Error);
    }

    /// <summary>A level that still waits at its end stops the flow with an error, instead of being asked for ever.</summary>
    private static void TestLevelNotApplied(GameManager gm)
    {
        CharacterController rogue = NewHero(gm, "Rogue", 1);
        rogue.Stats.Level = 2;
        // Each note of the policy puts the level back; no more than 40 times, so that a flow without the guard ends too.
        int notes = 0, ends = 0;
        var judge = new Judge(new CampaignPolicy(null, _ => { if (notes++ < 40) rogue.Stats.PendingLevelUps = 1; }));
        ILogHandler handler = Debug.unityLogger.logHandler;
        var log = new ErrorLog(handler);
        try
        {
            Debug.unityLogger.logHandler = log;
            LevelUpFlow.Run(rogue, judge, () => ends++);
        }
        finally
        {
            Debug.unityLogger.logHandler = handler;
        }
        Assert(ends == 1 && judge.Asked.Count(a => a == "class") == 1 && rogue.Stats.PendingLevelUps == 1, "A level that is not applied is asked for once and stays pending", string.Join(", ", judge.Asked));
        Assert(log.Error != null && log.Error.Contains("the level was not applied"), "and is an error in the log", log.Error);
    }

    private static void TestOneAfterTheOther(GameManager gm)
    {
        CharacterController one = NewHero(gm, "Rogue", 1), two = NewHero(gm, "Wizard", 1);
        one.Stats.Level = two.Stats.Level = 2;
        ILevelUpDecider before = ScenarioHooks.LevelUpDecider;
        var judge = new Judge(new CampaignPolicy());
        int ends = 0;
        try
        {
            ScenarioHooks.LevelUpDecider = judge;
            Assert((ScenarioHooks.DescribeSet() ?? "").Contains("LevelUpDecider"), "The harness's hook is named among the hooks that are set");
            LevelUpFlow.Run(new List<CharacterController> { one, null, two }, () => ends++);
        }
        finally
        {
            ScenarioHooks.LevelUpDecider = before;
        }
        Assert(ends == 1 && one.Stats.PendingLevelUps == 0 && two.Stats.PendingLevelUps == 0 && judge.Asked.Count(a => a == "class") == 2,
            "Each character in turn with the harness's decider, one without stats is passed over, and one end", string.Join(", ", judge.Asked));
    }
}
}
#endif
