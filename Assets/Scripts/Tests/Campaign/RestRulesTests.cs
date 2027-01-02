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
/// The night's rest (RestRules; gameplay loop step 35; PHB p.75-76, p.146, p.308; DMG p.289, p.293): what a night or a day in bed
/// gives by kind, care, level and negative levels, and to whom it gives nothing; a night hour by hour for a party whose members
/// rest differently; fatigue; the armor put on in haste; whose care counts for which night; the shortest day off and a week of
/// them; care for one who lies untended, the dawn on which one begins to heal by himself, the ring of regeneration. Play only: the party list holds the suite's own heroes while it runs.
/// </summary>
public static class RestRulesTests
{
    private const int Hour = SpellDurationRules.RoundsPerHour, Day = SpellDurationRules.RoundsPerDay;

    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== REST RULES TESTS (gameplay loop step 35) ==========");

        GameManager gm = GameManager.Instance;
        if (gm == null || gm.Grid == null)
        {
            Assert(false, "Rest rules tests need Play mode with a scene GameManager and grid");
        }
        else
        {
            Random.State dice = Random.state;
            Func<int, string, int, int> filter = ScenarioHooks.RollFilter;
            ScenarioHooks.RollFilter = (sides, context, natural) => context == CharacterController.StabilizationCheckContext ? 10 // whoever is dying becomes stable at once
                : context == RecoveryRules.WakeContext || context == RecoveryRules.HealAloneContext ? 50 : natural; // and nobody wakes or begins to heal by himself
            try
            {
                TestTable(gm);
                TestLimits(gm);
                TestWhoHealsNothing(gm);
                TestUntended(gm);
                TestUntendedInCare(gm);
                TestBeginsToHealAtDawn(gm);
                TestRingOfRegeneration(gm);
                TestNightOfAParty(gm);
                TestHourByHour(gm);
                TestHourlyByNegativeLevels(gm);
                TestFatigue(gm);
                TestDeathInTheNight(gm);
                TestArmorInHaste(gm);
                TestWhoseCare(gm);
                TestDaysOff(gm);
            }
            finally
            {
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

    /// <summary>The heroes as the whole party at 7:00 of day 1, each with 100 hit points more than his level gives, so that a score's damage and the maximum stay out of the way.</summary>
    private static void With(GameManager gm, Action<CharacterController[]> test, params (string Class, int Level)[] heroes)
        => CampActionTests.With(gm, party =>
        {
            foreach (CharacterController c in party)
                Toughen(c);
            test(party);
        }, heroes);

    private static void Toughen(CharacterController c)
    {
        c.Stats.BonusMaxHP += 100;
        c.Stats.CurrentHP = c.Stats.TotalMaxHP;
    }

    private static CampaignMember Member(GameManager gm, CharacterController c) => gm.Campaign.MemberOf(c);

    private static void Evening(GameManager gm) => gm.Campaign.Clock.AdvanceTo(CampaignClock.NightHour, TimeReason.Break);

    private static string Of(RestGain g) => g == null ? "nothing" : $"{g.HealedHp} hp, {g.HealedAbility} ability{(g.CanPrepareArcane ? "" : ", no spells")}";

    private static int Damage(CharacterController c, AbilityType ability) => c.Stats.GetAbilityDamage(ability);

    // ── One rest ────────────────────────────────────────────────────────

    private static void TestTable(GameManager gm)
        => With(gm, party =>
        {
            foreach (CharacterController c in party)
                foreach (int negative in new[] { 0, 2 })
                {
                    int level = c.Stats.GetHitDice();
                    if (negative >= level)
                        continue;
                    for (int i = 0; i < negative; i++)
                        gm.ApplyCondition(c, CombatConditionType.EnergyDrained, -1);
                    foreach (RestKind kind in new[] { RestKind.Night, RestKind.BedRest })
                        foreach (bool tended in new[] { false, true })
                        {
                            c.HealAbilityDamageDaily(99);
                            c.ApplyAbilityDamage(AbilityType.STR, 5, "Test");
                            c.ApplyAbilityDamage(AbilityType.WIS, 5, "Test");
                            c.Stats.CurrentHP = 10;
                            int times = (kind == RestKind.BedRest ? 2 : 1) * (tended ? 2 : 1), hp = times * (level - negative);
                            RestGain gain = RestRules.Heal(gm, c, kind, tended);
                            Assert(c.Stats.NegativeLevelCount == negative && Of(gain) == $"{hp} hp, {2 * times} ability" && c.Stats.CurrentHP == 10 + hp && Damage(c, AbilityType.STR) == 5 - times && Damage(c, AbilityType.WIS) == 5 - times,
                                $"Level {level}{(negative > 0 ? $" with {negative} negative levels" : "")}, {(kind == RestKind.BedRest ? "a day in bed" : "a night")}{(tended ? " with care" : "")}: {hp} hit points and {times} for each of two damaged scores",
                                $"({Of(gain)}; {c.Stats.CurrentHP - 10} hp, {c.Stats.NegativeLevelCount} negative)");
                        }
                }
        }, ("Fighter", 1), ("Wizard", 3), ("Fighter", 5));

    private static void TestLimits(GameManager gm)
        => With(gm, party =>
        {
            CharacterController c = party[0], foe = party[1];
            CharacterStats s = c.Stats;
            s.CurrentHP = s.TotalMaxHP - 3;
            s.ApplyNonlethalDamage(4);
            RestGain gain = RestRules.Heal(gm, c, RestKind.BedRest, true);
            Assert(gain.HealedHp == 3 && s.CurrentHP == s.TotalMaxHP && s.NonlethalDamage == 4, "It stops at the maximum and heals wounds alone: nonlethal damage has its own rate, by the hour", Of(gain) + $", nonlethal {s.NonlethalDamage}");
            s.ClearNonlethalDamage();
            c.ApplyAbilityDrain(AbilityType.CHA, 3, "Test");
            AftermathSplitTests.Curse(gm, foe, c, 0);
            AbilityType cursed = ((AbilityType[])Enum.GetValues(typeof(AbilityType))).First(a => s.GetCursePenalty(a) > 0);
            int penalty = s.GetCursePenalty(cursed);
            gain = RestRules.Heal(gm, c, RestKind.BedRest, true);
            Assert(gain.HealedAbility == 0 && s.GetAbilityDrain(AbilityType.CHA) == 3 && s.GetCursePenalty(cursed) == penalty, "Neither drain nor a curse's penalty is ability damage", Of(gain));
            c.ApplyAbilityDamage(AbilityType.DEX, 1, "Test");
            gain = RestRules.Heal(gm, c, RestKind.BedRest, true);
            Assert(gain.HealedAbility == 1 && Damage(c, AbilityType.DEX) == 0, "and a score gets back no more than it lost", Of(gain));
        }, ("Fighter", 5), ("Cleric", 5));

    private static void TestWhoHealsNothing(GameManager gm)
        => With(gm, party =>
        {
            CharacterController stone = party[0], dead = party[1];
            foreach (CharacterController c in party)
            {
                c.ApplyAbilityDamage(AbilityType.STR, 2, "Test");
                c.Stats.CurrentHP = 10;
            }
            stone.ApplyPetrification(null, "Gorgon", "Breath", "test");
            dead.Stats.CurrentHP = -10;
            string got = Of(RestRules.Heal(gm, stone, RestKind.BedRest, true)) + " / " + Of(RestRules.Heal(gm, dead, RestKind.BedRest, true));
            Assert(got == "0 hp, 0 ability, no spells / 0 hp, 0 ability, no spells" && stone.Stats.CurrentHP == 10 && Damage(stone, AbilityType.STR) == 2 && dead.Stats.CurrentHP == -10, "Stone and the dead heal nothing", got);
        }, ("Fighter", 5), ("Rogue", 5));

    /// <summary>A stable hero below 0: whoever was helped heals as others do, whoever became stable alone has no hit point back but ability damage heals (PHB p.146).</summary>
    private static void TestUntended(GameManager gm)
        => With(gm, party =>
        {
            CharacterController helped = party[0], alone = party[1];
            foreach (CharacterController c in party)
            {
                c.Stats.CurrentHP = -1;
                c.ProcessEndOfTurnHPState(rollOut: true);
                c.ApplyAbilityDamage(AbilityType.CHA, 2, "Test");
            }
            helped.Stats.StabilizedWithHelp = true;
            Assert(!RecoveryRules.IsUntended(helped) && RecoveryRules.IsUntended(alone), "Control: of two stable heroes one was helped, the other was not");
            Dictionary<CampaignMember, RestGain> gains = RestRules.Night(gm, new RestRequest());
            Assert(Of(gains[Member(gm, helped)]) == "5 hp, 1 ability" && helped.Stats.CurrentHP == 4 && helped.CurrentHPState == HPState.Healthy, "Whoever was helped heals as others do and is well again", Of(gains[Member(gm, helped)]) + ", " + helped.CurrentHPState);
            Assert(Of(gains[Member(gm, alone)]) == "0 hp, 1 ability" && alone.Stats.CurrentHP == -9 && alone.CurrentHPState == HPState.Stable,
                "Whoever became stable alone loses his hit point each hour and has none back, but his ability damage heals (PHB p.146)", Of(gains[Member(gm, alone)]) + $", {alone.Stats.CurrentHP} hp");
            alone.Stats.NaturalHealingStarted = true;
            Assert(Of(RestRules.Heal(gm, alone, RestKind.Night, false)) == "5 hp, 1 ability", "Once he heals by himself he has his hit points too");
        }, ("Fighter", 5), ("Rogue", 5));

    /// <summary>Long-term care is help too: two heroes became stable alone, one of them has come to since, and the cleric cares for both (PHB p.75-76, p.146).</summary>
    private static void TestUntendedInCare(GameManager gm)
        => With(gm, party =>
        {
            CharacterController cleric = party[0], cared = party[1], awake = party[2];
            cleric.Stats.WIS = 20; // he takes 10 and makes the check
            gm.Campaign.Stage = LoopStage.DayOff;
            gm.Campaign.Clock.Advance(Hour, TimeReason.DayOff);
            foreach (CharacterController c in new[] { cared, awake })
            {
                c.Stats.CurrentHP = -1;
                c.ProcessEndOfTurnHPState(rollOut: true);
            }
            awake.WakeFromStable();
            Assert(RecoveryRules.IsUntended(cared) && RecoveryRules.IsUntended(awake) && awake.CurrentHPState == HPState.Disabled, "Control: one lies stable and one is awake below 0, and nobody has tended them");
            string refusal = gm.RunTask(HealSkillRules.CareTask(gm, cleric, new[] { cared, awake }), TimeReason.Care).Refusal;
            int before = cared.Stats.CurrentHP;
            Assert(refusal == null && !RecoveryRules.IsUntended(cared) && !RecoveryRules.IsUntended(awake) && cared.CurrentHPState == HPState.Stable && awake.CurrentHPState == HPState.Disabled && before < 0 && awake.Stats.CurrentHP == -1,
                "After a day's successful care both have been tended, the one still unconscious, the other awake", $"{refusal} {cared.CurrentHPState} at {before}, {awake.CurrentHPState} at {awake.Stats.CurrentHP}");
            Evening(gm);
            Dictionary<CampaignMember, RestGain> gains = RestRules.Night(gm, RestRequest.Tonight(gm.Campaign));
            Assert(Of(gains[Member(gm, cared)]) == "10 hp, 0 ability" && cared.Stats.CurrentHP == before + 10 && Of(gains[Member(gm, awake)]) == "10 hp, 0 ability" && awake.Stats.CurrentHP == 9,
                "and that night they lose nothing and heal twice their level", $"{Of(gains[Member(gm, cared)])}, {cared.Stats.CurrentHP} hp / {Of(gains[Member(gm, awake)])}, {awake.Stats.CurrentHP} hp");
        }, ("Cleric", 5), ("Fighter", 5), ("Rogue", 5));

    /// <summary>The day on which he begins to heal by himself counts already (PHB p.146): the clock's dawn rolls before the night heals.</summary>
    private static void TestBeginsToHealAtDawn(GameManager gm)
        => With(gm, party =>
        {
            CharacterController c = party[0];
            c.Stats.CurrentHP = -1;
            c.ProcessEndOfTurnHPState(rollOut: true);
            c.WakeFromStable();
            Evening(gm);
            Func<int, string, int, int> filter = ScenarioHooks.RollFilter;
            ScenarioHooks.RollFilter = (sides, context, natural) => context == RecoveryRules.HealAloneContext ? RecoveryRules.Chance : natural;
            try
            {
                Assert(RecoveryRules.IsUntended(c) && c.CurrentHPState == HPState.Disabled && c.Stats.CurrentHP == -1, "Control: he is awake at -1 and nobody has tended him");
                RestGain gain = RestRules.Night(gm, new RestRequest())[Member(gm, c)];
                Assert(Of(gain) == "5 hp, 0 ability" && c.Stats.CurrentHP == 4, "Whoever begins to heal by himself at a dawn has the healing of that dawn", Of(gain) + $", {c.Stats.CurrentHP} hp");
            }
            finally
            {
                ScenarioHooks.RollFilter = filter;
            }
        }, ("Fighter", 5));

    private static void TestRingOfRegeneration(GameManager gm)
        => With(gm, party =>
        {
            CharacterController c = party[0];
            c.gameObject.AddComponent<RegenerationEffect>().IsActive = true;
            c.ApplyAbilityDamage(AbilityType.STR, 5, "Test");
            var request = new RestRequest();
            request.Tended.Add(Member(gm, c));
            Evening(gm);
            c.Stats.CurrentHP = 10;
            RestGain gain = RestRules.Night(gm, request)[Member(gm, c)];
            Assert(c.Stats.CurrentHP == 10 + 8 * 5 && Of(gain) == "0 hp, 2 ability", "The ring of regeneration heals the level each hour in place of the night's healing, and care adds nothing to it but for the damaged score (DMG p.232)", $"{c.Stats.CurrentHP} hp, {Of(gain)}");
        }, ("Fighter", 5));

    // ── A night ─────────────────────────────────────────────────────────

    /// <summary>Five members, one of them without a place, who rest differently on the same night.</summary>
    private static void TestNightOfAParty(GameManager gm)
        => With(gm, party =>
        {
            CharacterController fifth = AftermathSplitTests.Make("Fifth", "Ranger");
            try
            {
                Toughen(fifth);
                CampaignMember[] members = party.Select(c => Member(gm, c)).Append(gm.Campaign.Join("Fifth", -1, fifth)).ToArray();
                foreach (CampaignMember m in members)
                {
                    m.Controller.Stats.CurrentHP = 10;
                    m.Controller.ApplyAbilityDamage(AbilityType.CON, 4, "Test");
                }
                var request = new RestRequest();
                request.Kind[members[1]] = request.Kind[members[3]] = RestKind.BedRest;
                request.Kind[members[2]] = RestKind.Night;
                request.Tended.UnionWith(new[] { members[2], members[3], members[4] });
                Evening(gm);
                int rests = gm.Campaign.RestsTaken;
                Dictionary<CampaignMember, RestGain> gains = RestRules.Night(gm, request);
                string got = string.Join(" | ", members.Select(m => Of(gains[m])));
                Assert(got == "5 hp, 1 ability | 10 hp, 2 ability | 10 hp, 2 ability | 20 hp, 4 ability | 10 hp, 2 ability",
                    "In one night five heroes of 5th level heal 5 asleep, 10 after a day in bed, 10 with care, 20 with both, and 10 with care without a place in the party", got);
                Assert(members.Select(m => m.Controller.Stats.CurrentHP).SequenceEqual(new[] { 15, 20, 20, 30, 20 }), "and have them", string.Join(", ", members.Select(m => m.Controller.Stats.CurrentHP)));
                Assert(gm.Campaign.RestsTaken == rests + 1, "It counts as one rest");
                Assert(gm.Campaign.Clock.Day == 2 && gm.Campaign.Clock.HourOfDay == CampaignClock.DawnHour && gm.Campaign.LastDawn == gm.Campaign.Clock.Now, "From 22:00 it lasts until dawn, and the dawn is handled", gm.Campaign.Clock.ToString());
            }
            finally
            {
                TestHelpers.DestroyCharacters(fifth);
            }
        }, ("Fighter", 5), ("Cleric", 5), ("Rogue", 5), ("Wizard", 5));

    /// <summary>The clock's own hourly work runs in the night, once an hour, and the rest adds none to it.</summary>
    private static void TestHourByHour(GameManager gm)
        => With(gm, party =>
        {
            CharacterController c = party[0];
            Evening(gm);
            c.Stats.CurrentHP = 50;
            c.Stats.ApplyNonlethalDamage(45);
            var hours = new List<string>();
            var spans = new List<string>();
            CampaignClock clock = gm.Campaign.Clock;
            Action<long> hour = at => hours.Add(c.Stats.NonlethalDamage + "/" + c.Stats.CurrentHP);
            Action<long, TimeReason> advanced = (rounds, reason) => spans.Add(rounds + " " + reason);
            clock.HourPassed += hour;
            clock.Advanced += advanced;
            try
            {
                RestRules.Night(gm, new RestRequest());
            }
            finally
            {
                clock.HourPassed -= hour;
                clock.Advanced -= advanced;
            }
            Assert(string.Join(" ", hours) == "40/50 35/50 30/50 25/50 20/50 15/50 10/50 5/50" && c.Stats.NonlethalDamage == 5 && c.Stats.CurrentHP == 55,
                "Eight hours take 5 nonlethal damage each from a 5th-level hero, and the hit points come once, at the end", string.Join(" ", hours) + $" -> {c.Stats.NonlethalDamage}/{c.Stats.CurrentHP}");
            Assert(spans.Count == 8 && spans.All(x => x == Hour + " " + TimeReason.Night), "The time is the night's, hour by hour", string.Join(", ", spans));
        }, ("Fighter", 5));

    /// <summary>What heals by the hour counts the level in the same way: nonlethal damage (PHB p.146) and the ring of regeneration (DMG p.232), less the negative levels (DMG p.293).</summary>
    private static void TestHourlyByNegativeLevels(GameManager gm)
        => With(gm, party =>
        {
            CharacterController c = party[0], wearer = party[1];
            wearer.gameObject.AddComponent<RegenerationEffect>().IsActive = true;
            foreach (CharacterController hero in party)
            {
                gm.ApplyCondition(hero, CombatConditionType.EnergyDrained, -1);
                gm.ApplyCondition(hero, CombatConditionType.EnergyDrained, -1);
                hero.Stats.CurrentHP = 60;
                hero.Stats.ApplyNonlethalDamage(40);
            }
            gm.Campaign.Clock.Advance(Hour, TimeReason.Break);
            Assert(c.Stats.NonlethalDamage == 37 && c.Stats.CurrentHP == 60 && wearer.Stats.NonlethalDamage == 4 && wearer.Stats.CurrentHP == 63,
                "With two negative levels a 5th-level hero loses 3 nonlethal damage in an hour, one with the ring 36, and he has 3 hit points back",
                $"{c.Stats.NonlethalDamage}, {c.Stats.CurrentHP} / {wearer.Stats.NonlethalDamage}, {wearer.Stats.CurrentHP}");
        }, ("Fighter", 5), ("Rogue", 5));

    private static void TestFatigue(GameManager gm)
        => With(gm, party =>
        {
            CharacterController exhausted = party[0], tired = party[1], stone = party[2];
            gm.ApplyCondition(exhausted, CombatConditionType.Exhausted, -1);
            gm.ApplyCondition(tired, CombatConditionType.Fatigued, -1);
            gm.ApplyCondition(stone, CombatConditionType.Exhausted, -1);
            stone.ApplyPetrification(null, "Gorgon", "Breath", "test");
            string State(CharacterController c) => c.Stats.IsExhaustedState ? "E" : c.Stats.IsFatiguedState ? "F" : "-";
            var hours = new List<string>();
            Action<long> hour = at => hours.Add(State(exhausted) + State(tired));
            gm.Campaign.Clock.HourPassed += hour;
            try
            {
                RestRules.Night(gm, new RestRequest());
            }
            finally
            {
                gm.Campaign.Clock.HourPassed -= hour;
            }
            Assert(string.Join(" ", hours) == "EF FF FF FF FF FF FF FF", "After the first hour the exhausted hero is fatigued, and he and the fatigued one stay so through the night", string.Join(" ", hours));
            Assert(State(exhausted) + State(tired) == "--", "After the eighth neither is (PHB p.308)", State(exhausted) + State(tired));
            Assert(State(stone) == "E", "Stone does not rest", State(stone));
        }, ("Fighter", 5), ("Rogue", 5), ("Cleric", 5));

    private static void TestDeathInTheNight(GameManager gm)
        => With(gm, party =>
        {
            CharacterController alone = party[0], other = party[1];
            alone.Stats.CurrentHP = -5;
            alone.ProcessEndOfTurnHPState(rollOut: true);
            other.Stats.CurrentHP = 10;
            Dictionary<CampaignMember, RestGain> gains = RestRules.Night(gm, new RestRequest());
            Assert(alone.CurrentHPState == HPState.Dead && gains.Count == 1 && Of(gains[Member(gm, other)]) == "5 hp, 0 ability", "A hero whom nobody tends is dead after the fifth hour and has nothing of the night; the other sleeps on",
                $"{alone.CurrentHPState}, {gains.Count} rested");
            Assert(RestRules.Night(gm, new RestRequest()).Count == 1, "The next night is without him");
        }, ("Fighter", 5), ("Rogue", 5));

    private static void TestArmorInHaste(GameManager gm)
        => With(gm, party =>
        {
            CharacterController c = party[0];
            ItemData mail = CampActionTests.Give(c, ItemIDs.CHAINMAIL);
            string refusal = gm.ChangeWornItem(c, EquipSlot.Armor, mail, hasty: true).Refusal;
            Assert(refusal == null && mail.DonnedHastily && c.Stats.ArmorBonus == 4, "Control: the chainmail is on in haste and 1 worse", refusal);
            RestRules.Night(gm, new RestRequest());
            Assert(!mail.DonnedHastily && c.Stats.ArmorBonus == 5 && c.InventoryComp.CharacterInventory.ArmorRobeSlot == mail, "It was off for the night, and in the morning it sits as it should", $"({c.Stats.ArmorBonus})");

            // Full plate needs a helper (PHB p.123); the rogue is stone, then himself again.
            CharacterController friend = party[1];
            ItemData plate = CampActionTests.Give(c, ItemIDs.FULL_PLATE);
            friend.ApplyPetrification(null, "Gorgon", "Breath", "test");
            refusal = gm.ChangeWornItem(c, EquipSlot.Armor, plate, hasty: true).Refusal;
            RestRules.Night(gm, new RestRequest());
            Assert(refusal == null && plate.DonnedHastily, "Full plate goes on in haste again when nobody can help in the morning", refusal);
            friend.RemoveCondition(CombatConditionType.Petrified);
            RestRules.Night(gm, new RestRequest());
            Assert(!plate.DonnedHastily, "and properly when somebody can", gm.WhyCannotChoose(friend));
            plate.DonnedHastily = true;
            c.ApplyPetrification(null, "Gorgon", "Breath", "test");
            RestRules.Night(gm, new RestRequest());
            Assert(plate.DonnedHastily, "Stone does not take its armor off");
        }, ("Fighter", 5), ("Rogue", 5));

    // ── Days ────────────────────────────────────────────────────────────

    private static void TestWhoseCare(GameManager gm)
        => With(gm, party =>
        {
            CharacterController c = party[0];
            CampaignClock clock = gm.Campaign.Clock;
            c.LongTermCareDay = 1;
            var got = new List<string>();
            void Look() => got.Add((RestRules.HadCare(c, clock.Now) ? "yes" : "no") + "/" + RestRequest.Tonight(gm.Campaign).Tended.Count);
            Evening(gm);
            Look();
            clock.AdvanceTo(2, TimeReason.Night);
            Look();
            clock.Advance(clock.RoundsUntil(CampaignClock.DawnHour) - 1, TimeReason.Night);
            Look();
            clock.Advance(1, TimeReason.Night);
            Look();
            Evening(gm);
            Look();
            Assert(string.Join(" ", got) == "yes/1 yes/1 yes/1 no/0 no/0", "Care given on day 1 counts for the night that follows, until its dawn, and not for the next one (R28)", string.Join(" ", got));
            Assert(!RestRules.HadCare(party[1], clock.Now) && !RestRules.HadCare(party[1], 0), "Whoever had none has none");
        }, ("Fighter", 5), ("Rogue", 5));

    /// <summary>The evening after the last fight, its night, a day off and its night: the table of the step for a hero of 5th level (W12: two nights); then seven days.</summary>
    private static void TestDaysOff(GameManager gm)
    {
        int Healed(int days, bool inBed, bool care, out int ability, out long time)
        {
            int hp = 0, points = 0;
            long passed = 0;
            With(gm, party =>
            {
                CharacterController c = party[0];
                CampaignMember m = Member(gm, c);
                c.Stats.CurrentHP = 1;
                c.ApplyAbilityDamage(AbilityType.INT, 12, "Test");
                for (int day = 0; day <= days; day++)
                {
                    c.LongTermCareDay = care ? gm.Campaign.Clock.Day : 0;
                    Evening(gm);
                    RestRequest request = RestRequest.Tonight(gm.Campaign);
                    if (day > 0 && inBed)
                        request.Kind[m] = RestKind.BedRest;
                    RestRules.Night(gm, request);
                }
                hp = c.Stats.CurrentHP - 1;
                points = 12 - Damage(c, AbilityType.INT);
                passed = gm.Campaign.Clock.Now;
            }, ("Wizard", 5));
            ability = points;
            time = passed;
            return hp;
        }

        foreach ((int days, bool inBed, bool care, int hp, int ability) in new[]
                 { (1, false, false, 10, 2), (1, true, false, 15, 3), (1, false, true, 20, 4), (1, true, true, 30, 6), (7, false, false, 40, 8), (7, true, false, 75, 12) })
        {
            int healed = Healed(days, inBed, care, out int points, out long time);
            Assert(healed == hp && points == ability && time == (days + 1) * Day - Hour,
                $"{(days == 1 ? "The shortest day off" : "A week off")}, {(inBed ? "in bed" : "up and about")}{(care ? ", with care" : "")}: {hp} hit points and {ability} points of a score at 5th level", $"({healed} hp, {points}, {time} rounds)");
        }
    }
}
}
#endif
