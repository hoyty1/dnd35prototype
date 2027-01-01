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
/// The dead of a campaign (GameManager.Fallen.cs, CampaignState.EnterFallen; gameplay loop step 33; PHB p.67, p.145, DMG p.37, p.41): who
/// counts in the division of the XP and whose share is held, who appraises, whose level counts for the party's, what is noted
/// of a death, and a whole fight day of the ready-made party through the game's own stages: the dead lose their places, the next
/// fight is fought without them, nothing comes back in a break, and the stand-in for the day off gives everything back, once.
/// The same day in the scenario harness is campaign/smoke-fallen; the buttons are in CampUiTests. Play only (a scene GameManager and
/// grid). The heroes are the suite's own; session, screens and party slots are put back.
/// </summary>
public static class FallenTests
{
    private const int Minute = SpellDurationRules.RoundsPerMinute, Hour = SpellDurationRules.RoundsPerHour;

    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== FALLEN TESTS (gameplay loop step 33) ==========");

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null || gm.CombatUI == null || gm.CharacterCreationUI == null)
        {
            Assert(false, "Fallen tests need Play mode with the scene's GameManager, grid and screens");
        }
        else
        {
            Random.State dice = Random.state;
            IDayDecider days = ScenarioHooks.DayDecider;
            Action<DungeonEncounterSpawner.SpawnResult, Action> placed = ScenarioHooks.HeldFightPlaced;
            Func<int, string, int, int> filter = ScenarioHooks.RollFilter;
            ScenarioHooks.DayDecider = _days;
            ScenarioHooks.HeldFightPlaced = (who, begin) => { };
            try
            {
                TestDivision();
                gm.Harness_KeepScreens(() => gm.Harness_KeepSession(() => CampaignStateTests.WithParty(gm, party =>
                {
                    TestAppraisers(gm, party);
                    TestPartyLevel(gm, party);
                    TestCauses(gm, party);
                    TestFightDay(gm, party);
                    TestDeathInTheMinute(gm, party);
                    TestDeathInABreak(gm, party);
                    TestLevelByTheHeldShare(gm, party);
                    TestGear(gm, party);
                    TestSkirmish(gm, party);
                })));
            }
            finally
            {
                ScenarioHooks.DayDecider = days;
                ScenarioHooks.HeldFightPlaced = placed;
                ScenarioHooks.RollFilter = filter;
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

    /// <summary>Keeps the way on of each stage until the test takes it.</summary>
    private sealed class Days : IDayDecider
    {
        public CampContext Context;
        public Action GoOn;
        private void Ask(CampContext c, Action goOn) { Context = c; GoOn = goOn; }
        public void Morning(GameManager gm, CampContext c, Action goOn) => Ask(c, goOn);
        public void Break(GameManager gm, CampContext c, Action goOn) => Ask(c, goOn);
        public void DayOff(GameManager gm, CampContext c, Action goOn) => Ask(c, goOn);
    }

    private static readonly Days _days = new Days();

    /// <summary>Lets the game itself say whether the party rests, and notes what stands when each question is asked.</summary>
    private sealed class Decider : IPostFightDecider
    {
        /// <summary>At the XP stage, and when the level-ups are asked for.</summary>
        public Action<PostFightContext> AtExperience, AtLevelUps;
        public int LevelUpStages;
        public IAftermathDecider Aftermath => AftermathPolicy.Instance;
        public bool IsSynchronous => true;
        public void AskAftermath(GameManager gm, PostFightContext ctx, Action<bool> run) => run(true);
        public void ChooseLoot(GameManager gm, PostFightContext ctx, Action done) => done();
        public void ShowExperience(GameManager gm, PostFightContext ctx, Action done) { AtExperience?.Invoke(ctx); done(); }
        public void RunLevelUps(GameManager gm, PostFightContext ctx, Action done) { LevelUpStages++; AtLevelUps?.Invoke(ctx); done(); }
        public void OnFinished(GameManager gm, PostFightContext ctx) => gm.GoOnAfterFight();
    }

    /// <summary>A new campaign of the ready-made fighter, rogue, cleric and wizard of 1st level; its first fight is placed.</summary>
    private static void NewFight(GameManager gm)
    {
        gm.StartNewPartyAfterDefeat();
        gm.BeginSession(SessionMode.Campaign);
        gm.CharacterCreationUI.CompleteWithParty(new[] { "Fighter", "Rogue", "Cleric", "Wizard" }.Select(c => ReadyMadeCharacters.Get(c, 1)).ToArray(), "FallenTests");
        _days.GoOn();
    }

    /// <summary>The fight that is placed ends as a won one, and the game's own stages follow.</summary>
    private static Decider WinFight(GameManager gm, Action<PostFightContext> atExperience = null, Action<PostFightContext> atLevelUps = null)
    {
        foreach (CharacterController foe in gm.NPCs.Where(n => n != null && n.gameObject.activeSelf))
            foe.Stats.CurrentHP = -10;
        gm.Harness_NoteGearAtStart(gm.GetPartyForXP().ToArray());
        var decider = new Decider { AtExperience = atExperience, AtLevelUps = atLevelUps };
        gm.Harness_RunPostFight(gm.Harness_NewPostFightContext(), decider);
        return decider;
    }

    private static string Names(IEnumerable<CharacterController> some) => string.Join(", ", some.Select(c => c.Stats.CharacterName));

    private static Sprite SpriteOf(CharacterController c) => c.GetComponent<SpriteRenderer>().sprite;

    private static bool HasSquare(GameManager gm, CharacterController c) => gm.Grid.Cells.Values.Any(cell => cell.ContainsOccupant(c));

    // ── The XP ──────────────────────────────────────────────────────────

    /// <summary>Three cases of the division (DMG p.37, p.41): everybody lives, one died in the fight, one was dead before it.</summary>
    private static void TestDivision()
    {
        var made = new List<CharacterController>();
        CharacterController Make(string name)
        {
            CharacterController c = AftermathSplitTests.Make(name, "Fighter");
            c.Stats.ExperiencePoints = ExperienceCalculator.GetXPForLevel(c.Stats.Level);
            made.Add(c);
            return c;
        }
        try
        {
            CharacterController a = Make("Ana"), b = Make("Bo"), dead = Make("Cai"), foe = Make("Foe");
            foe.Stats.ChallengeRating = "1";
            var foes = new List<CharacterController> { foe };
            int all = (int)ExperienceCalculator.GetBaseXPAward(ExperienceCalculator.GetAwardLevel(a.Stats), 1);
            int Xp(CharacterController c) => c.Stats.ExperiencePoints;

            int a0 = Xp(a);
            ExperienceCalculator.CombatXPResult r = ExperienceCalculator.Instance.CalculateXPForCombat(new List<CharacterController> { a, b, dead }, foes);
            Assert(all > 0 && r.PartySize == 3 && r.Held.Count == 0 && new[] { a, b, dead }.All(c => Xp(c) == a0 + all / 3), "All three live: each has a third", string.Join(", ", r.CharacterXPGained.Values));

            int a1 = Xp(a), dead1 = Xp(dead);
            r = ExperienceCalculator.Instance.CalculateXPForCombat(new List<CharacterController> { a, b, dead }, foes, new[] { dead });
            Assert(r.PartySize == 3 && Xp(a) == a1 + all / 3, "One has died in the fight: he counts in the division", $"(+{Xp(a) - a1} of {all})");
            Assert(Xp(dead) == dead1 && r.CharacterXPAward[dead] == all / 3 && r.CharacterXPGained[dead] == 0 && !r.CharacterLeveledUp[dead] && dead.Stats.PendingLevelUps == 0, "His share is known and held, and he gains no level", $"({Xp(dead) - dead1}, {r.CharacterXPAward[dead]})");
            Assert(CombatEndXPUI.AwardLine(r, dead).Contains($"= {all / 3} XP, held for a return") && CombatEndXPUI.AwardLine(r, a).Contains($"+{all / 3} XP"), "The XP window says so", CombatEndXPUI.AwardLine(r, dead));

            int a2 = Xp(a);
            r = ExperienceCalculator.Instance.CalculateXPForCombat(new List<CharacterController> { a, b }, foes);
            Assert(r.PartySize == 2 && Xp(a) == a2 + all / 2, "One was dead before it: the others have a half each", $"(+{Xp(a) - a2} of {all})");
        }
        finally
        {
            TestHelpers.DestroyCharacters(made.ToArray());
        }
    }

    // ── Who counts ──────────────────────────────────────────────────────

    /// <summary>Appraising takes a minute of full-round actions (PHB p.67).</summary>
    private static void TestAppraisers(GameManager gm, CharacterController[] party)
    {
        CharacterController fighter = party[0], rogue = party[1], cleric = party[2], wizard = party[3];
        void Only(string what, Action<CharacterController> harm)
        {
            NewFight(gm);
            harm(wizard);
            List<CharacterController> who = gm.Appraisers();
            Assert(who.SequenceEqual(new[] { fighter, rogue, cleric }), "No appraiser is one who is " + what, $"({Names(who)})");
        }
        NewFight(gm);
        Assert(gm.Appraisers().SequenceEqual(party), "Control: all four can appraise", Names(gm.Appraisers()));
        Only("dead", c => c.Stats.CurrentHP = -10);
        Only("dying", c => c.Stats.CurrentHP = -3);
        Only("stable", c => { c.Stats.CurrentHP = -3; c.Stabilize("a friend"); });
        Only("unconscious", c => c.Stats.ApplyNonlethalDamage(c.Stats.CurrentHP + 1));
        Only("helpless", c => gm.ApplyCondition(c, CombatConditionType.Paralyzed, 30));
        Only("dead and hidden", c => { c.Stats.CurrentHP = -10; c.gameObject.SetActive(false); });
    }

    private static void TestPartyLevel(GameManager gm, CharacterController[] party)
    {
        NewFight(gm);
        party[0].Stats.Level = 5;
        Assert(gm.GetCurrentPartyAverageLevel() == 2, "Control: levels 5, 1, 1, 1 are party level 2", $"({gm.GetCurrentPartyAverageLevel()})");
        party[0].Stats.CurrentHP = -10;
        Assert(gm.GetCurrentPartyAverageLevel() == 1 && FightDayRoller.PartyLevel(party.Select(c => c.Stats)) == 1, "A dead hero of 5th level does not pull the three others up (R30)", $"({gm.GetCurrentPartyAverageLevel()}, {FightDayRoller.PartyLevel(party.Select(c => c.Stats))})");
    }

    // ── A death is noted ────────────────────────────────────────────────

    private static void TestCauses(GameManager gm, CharacterController[] party)
    {
        NewFight(gm);
        party[0].Stats.CurrentHP = -12;
        party[1].ApplyAbilityDamage(AbilityType.CON, 40, "Test");
        gm.ApplyCondition(party[2], CombatConditionType.EnergyDrained, -1);
        party[2].Stats.RefreshNegativeLevelState();
        gm.SlayByDeathEffect(party[3]);
        Assert(party.All(c => c.IsDead), "Control: all four are dead", string.Join(", ", party.Select(c => c.Stats.CurrentHP)));
        string causes = string.Join("; ", party.Select(c => gm.Campaign.EnterFallen(gm.Campaign.MemberOf(c)).Cause));
        Assert(causes == "wounds; Constitution 0; negative levels; a death effect", "Each death has its cause", causes);
        Fallen first = gm.Campaign.MemberOf(party[0]).Fallen;
        gm.Campaign.Clock.Advance(1, TimeReason.Break);
        Assert(first.DiedAt == Hour && first.Level == 1 && ReferenceEquals(gm.Campaign.EnterFallen(gm.Campaign.MemberOf(party[0])), first) && first.DiedAt == Hour,
            "with its time and his level, and it is entered once", $"({first.DiedAt}, level {first.Level})");
        party[3].Stats.CurrentHP = 1;
        Assert(party[3].Stats.DeathCause == null, "Who lives again has no cause of death");
    }

    // ── A fight day ─────────────────────────────────────────────────────

    private static void TestFightDay(GameManager gm, CharacterController[] party)
    {
        CharacterController fighter = party[0], cleric = party[2], wizard = party[3];
        NewFight(gm);
        CampaignMember dead = gm.Campaign.MemberOf(wizard);
        GameObject panel = gm.CombatUI.PC4Panel;
        Sprite alive = ScriptableSprite("alive"), corpse = ScriptableSprite("dead");
        wizard.AliveSprite = alive;
        wizard.DeadSprite = corpse;
        wizard.ShowSpriteOfState();
        cleric.Spellcasting.SpellSlots.First(s => s.Level == 1).IsUsed = true;
        cleric.Stats.TurnUndeadAttemptsUsedToday = 1;
        fighter.Stats.CurrentHP -= 2;
        int hurt = fighter.Stats.CurrentHP, slots = Spent(cleric), held = 0;
        long end = gm.Campaign.Clock.Now;
        gm.CombatUI.ClearCombatLog();
        wizard.Stats.CurrentHP = -10;

        bool there = false;
        WinFight(gm, ctx =>
        {
            held = ctx.Experience.CharacterXPAward[wizard];
            there = dead.Fallen != null && dead.Slot == 3 && wizard.gameObject.activeSelf && ctx.Experience.PartySize == 4;
        });
        Assert(there, "Dead after the first fight he is entered before the loot, and has his place until the XP is shared out");
        Assert(dead.Fallen != null && dead.Fallen.DiedAt == end && dead.Fallen.HeldXp == held && held > 0 && wizard.Stats.ExperiencePoints == 0 && fighter.Stats.ExperiencePoints == held,
            "His share is held, and the others have theirs", $"(held {dead.Fallen?.HeldXp}, a share is {held}, he has {wizard.Stats.ExperiencePoints})");
        Assert(dead.Slot == -1 && !wizard.gameObject.activeSelf && !panel.activeSelf && !HasSquare(gm, wizard) && gm.Campaign.Fighters().Count() == 3, "Then he has no place, no panel and no square",
            $"(slot {dead.Slot}, shown {wizard.gameObject.activeSelf}, panel {panel.activeSelf})");
        List<string> log = gm.CombatUI.GetComponent<CombatLogPanel>().GetAllMessages();
        Assert(log.Count(l => l.Contains(wizard.Stats.CharacterName + " is dead")) == 1, "One line of the log names him", string.Join(" / ", log));

        Assert(_days.Context.Kind == CampKind.Break && fighter.Stats.CurrentHP == hurt && Spent(cleric) == slots && slots > 0 && cleric.Stats.TurnUndeadAttemptsUsedToday == 1 && gm.Campaign.RestsTaken == 0,
            "In the break nothing has come back: no hit point, no slot, no use", $"({fighter.Stats.CurrentHP} hp, {Spent(cleric)} slots spent)");
        Assert(fighter.GridPosition == new Vector2Int(3, 6), "The living stand on their start squares", fighter.GridPosition.ToString());

        _days.GoOn();
        List<CharacterController> fighters = gm.GetPartyForXP();
        Assert(fighters.Count == 3 && !fighters.Contains(wizard) && !wizard.gameObject.activeSelf && !panel.activeSelf, "The second fight is for three", Names(fighters));
        int share = 0;
        WinFight(gm, ctx => share = ctx.Experience.PartySize == 3 && !ctx.Experience.CharacterXPAward.ContainsKey(wizard) ? ctx.Experience.CharacterXPAward[fighter] : 0);
        Assert(share > 0 && dead.Fallen.HeldXp == held, "Its XP is divided by three, and his share is still that of the first", $"({share}, held {dead.Fallen.HeldXp})");
        Assert(Spent(cleric) == slots && dead.Fallen != null, "The second break gives nothing back either");

        // The third fight is the day's last one.
        _days.GoOn();
        cleric.StatusEffectManager.AddEffect(AftermathSplitTests.Spell(SpellNames.BLESS), "Test", 3);
        gm.CombatUI.ClearCombatLog();
        WinFight(gm);
        Assert(_days.Context.Kind == CampKind.DayOff && gm.Campaign.RestsTaken == 1, "After the last fight of the day comes the one full rest", $"({_days.Context.Kind}, {gm.Campaign.RestsTaken} rests)");
        Assert(fighter.Stats.CurrentHP == fighter.Stats.TotalMaxHP && Spent(cleric) == 0 && cleric.Stats.TurnUndeadAttemptsUsedToday == 0 && cleric.StatusEffectManager.ActiveEffects.Count == 0, "It gives back hit points, slots and uses and ends every effect", $"({fighter.Stats.CurrentHP} hp, {Spent(cleric)} slots spent)");
        Assert(dead.Fallen == null && dead.Slot == 3 && !wizard.IsDead && wizard.Stats.CurrentHP == wizard.Stats.TotalMaxHP && wizard.gameObject.activeSelf && panel.activeSelf && HasSquare(gm, wizard) && wizard.GridPosition == new Vector2Int(3, 15),
            "The wizard lives and has his place, his panel and his square", $"(slot {dead.Slot}, {wizard.Stats.CurrentHP} hp, {wizard.GridPosition})");
        Assert(SpriteOf(wizard) == alive && wizard.Stats.ExperiencePoints == held, "He looks alive, and the XP held for him is his", $"({SpriteOf(wizard)?.name}, {wizard.Stats.ExperiencePoints} of {held})");
        log = gm.CombatUI.GetComponent<CombatLogPanel>().GetAllMessages();
        Assert(log.Any(l => l.Contains("stands in for it")) && log.Any(l => l.Contains(wizard.Stats.CharacterName + " is alive again")), "The log says that the rest is a stand-in", string.Join(" / ", log));
        long evening = gm.Campaign.Clock.Now;
        _days.GoOn();
        Assert(_days.Context.Kind == CampKind.Morning && gm.Campaign.Clock.Now > evening + SpellDurationRules.RoundsPerDay && gm.Campaign.RestsTaken == 1, "The time of the day off passes after it, and nothing is given twice", $"({gm.Campaign.RestsTaken} rests)");
        _days.GoOn();
        Assert(gm.GetPartyForXP().Count == 4, "The next day's first fight is for four again", Names(gm.GetPartyForXP()));
        UnityEngine.Object.DestroyImmediate(alive);
        UnityEngine.Object.DestroyImmediate(corpse);
    }

    private static int Spent(CharacterController c) => c.Spellcasting.SpellSlots.Count(s => s.IsUsed);

    private static Sprite ScriptableSprite(string name)
    {
        Sprite sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero);
        sprite.name = name;
        return sprite;
    }

    /// <summary>Dying when the fight is won, dead before anybody loots.</summary>
    private static void TestDeathInTheMinute(GameManager gm, CharacterController[] party)
    {
        NewFight(gm);
        CharacterController rogue = party[1];
        foreach (CharacterController c in party)
            foreach (ItemData item in FightAftermath.ItemsOf(c.InventoryComp.CharacterInventory).ToList())
                c.InventoryComp.CharacterInventory.RemoveItem(item); // no potion, no healer's kit
        party[2].Spellcasting.SpellSlots.ForEach(s => s.IsUsed = true);
        party[2].Spellcasting.SyncPreparedSpellsFromSlots();
        ScenarioHooks.RollFilter = (sides, context, natural) => context == CharacterController.StabilizationCheckContext ? 50 : context == GameManager.FirstAidCheckContext ? 1 : natural;
        rogue.Stats.CurrentHP = -8;
        long end = gm.Campaign.Clock.Now;
        WinFight(gm);
        ScenarioHooks.RollFilter = null;
        Fallen fallen = gm.Campaign.MemberOf(rogue).Fallen;
        Assert(fallen != null && fallen.DiedAt == end + 2 && fallen.HeldXp > 0 && rogue.Stats.ExperiencePoints == 0 && !rogue.gameObject.activeSelf,
            "Who dies of his wounds in the minute after the fight took part in it: his share is held", $"({(fallen == null ? "not entered" : $"at {fallen.DiedAt - end}, {fallen.HeldXp} XP")})");
    }

    /// <summary>The XP is paid by then.</summary>
    private static void TestDeathInABreak(GameManager gm, CharacterController[] party)
    {
        NewFight(gm);
        CharacterController rogue = party[1];
        WinFight(gm);
        int xp = rogue.Stats.ExperiencePoints;
        rogue.Stats.CurrentHP = -9;
        ScenarioHooks.RollFilter = (sides, context, natural) => context == CharacterController.StabilizationCheckContext ? 50 : natural;
        gm.WaitInCamp(_days.Context, Minute);
        ScenarioHooks.RollFilter = null;
        Fallen fallen = gm.Campaign.MemberOf(rogue).Fallen;
        Assert(fallen != null && fallen.HeldXp == 0 && xp > 0 && rogue.Stats.ExperiencePoints == xp && !rogue.gameObject.activeSelf && !HasSquare(gm, rogue),
            "Who dies in a break is entered too, keeps the XP he has and leaves the field at once", $"({(fallen == null ? "not entered" : $"{fallen.HeldXp} held")}, shown {rogue.gameObject.activeSelf})");

        // A death that no time follows: the next fight is placed without him all the same.
        party[3].Stats.CurrentHP = -10;
        _days.GoOn();
        Assert(Names(gm.GetPartyForXP()) == Names(new[] { party[0], party[2] }), "Nor is one who died just before the party set out in the next fight", Names(gm.GetPartyForXP()));
    }

    /// <summary>What was held for him carries him to 2nd level when he is back: then the level-up is asked for, and nobody else's again.</summary>
    private static void TestLevelByTheHeldShare(GameManager gm, CharacterController[] party)
    {
        CharacterController fighter = party[0], wizard = party[3];
        NewFight(gm);
        gm.Campaign.NextDay.Fought = gm.Campaign.NextDay.Fights.Count - 1; // the last one of the day
        fighter.Stats.ExperiencePoints = wizard.Stats.ExperiencePoints = 999;
        wizard.Stats.CurrentHP = -10;
        var asked = new List<string>();
        Decider decider = WinFight(gm, ctx => asked.Add("XP"), ctx =>
        {
            asked.Add(Names(ctx.LevelledUp));
            foreach (CharacterController c in ctx.LevelledUp)
                c.Stats.ApplyPendingLevelUp(c.Stats.CharacterClass);
        });
        Assert(decider.LevelUpStages == 2 && string.Join("; ", asked) == $"XP; {fighter.Stats.CharacterName}; {wizard.Stats.CharacterName}", "The fighter's new level comes with the XP, the dead wizard's only when he lives again", string.Join("; ", asked));
        Assert(wizard.Stats.Level == 2 && wizard.Stats.PendingLevelUps == 0 && wizard.Stats.CurrentHP == wizard.Stats.TotalMaxHP && _days.Context.Kind == CampKind.DayOff, "and the campaign goes on after it", $"(level {wizard.Stats.Level}, {_days.Context.Kind})");
    }

    private static void TestGear(GameManager gm, CharacterController[] party)
    {
        NewFight(gm);
        CharacterController fighter = party[0];
        ItemData worn = fighter.InventoryComp.CharacterInventory.ArmorRobeSlot;
        fighter.Stats.CurrentHP = -10;
        WinFight(gm);
        CampaignMember dead = gm.Campaign.MemberOf(fighter);
        List<ItemData> gear = gm.GearOf(dead);
        int stash = gm.PartyStash.Count;
        long now = gm.Campaign.Clock.Now;
        Assert(gear.Count > 2 && worn != null && gear.Contains(worn) && gear.Distinct().Count() == gear.Count, "He has his gear on him, each thing once", string.Join(", ", gear.Select(i => i.Name)));
        gm.TakeGearOf(dead);
        Assert(gm.GearOf(dead).Count == 0 && gm.PartyStash.Count == stash + gear.Count && gear.All(gm.PartyStash.GetItems().Contains), "All of it goes into the stash", $"({gm.PartyStash.Count - stash} of {gear.Count})");
        Assert(fighter.Stats.ArmorBonus == 0 && gm.Campaign.Clock.Now == now, "He has no armor on any more, and no time has passed", $"(armor {fighter.Stats.ArmorBonus})");
    }

    /// <summary>In the skirmish nothing of this happens: the full rest raises everybody after every fight.</summary>
    private static void TestSkirmish(GameManager gm, CharacterController[] party)
    {
        NewFight(gm);
        gm.Campaign.Mode = SessionMode.Skirmish;
        CharacterController wizard = party[3];
        wizard.Stats.CurrentHP = -10;
        bool held = true;
        WinFight(gm, ctx => held = ctx.Experience.Held.Count > 0 || !ctx.FullRest);
        Assert(!held && !wizard.IsDead && wizard.Stats.ExperiencePoints > 0 && gm.Campaign.Members.All(m => m.Fallen == null && m.Slot >= 0), "In the skirmish the dead have their XP at once and the rest raises them",
            $"(held {held}, {wizard.Stats.CurrentHP} hp, {wizard.Stats.ExperiencePoints} XP)");
    }
}
}
#endif
