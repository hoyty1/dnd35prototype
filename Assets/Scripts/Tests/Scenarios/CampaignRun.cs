#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Tests.Utilities;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>One party member at one moment of a campaign: the character (<see cref="CharacterDump"/>) and what is on him now.</summary>
    internal sealed class HeroRecord
    {
        public string Key, Name;
        public int Level, PendingLevelUps, Hp, MaxHp, Nonlethal, Xp;
        /// <summary>Spell slots of every level, cantrips too, that are spent.</summary>
        public int SlotsSpent;
        public bool Dead;
        /// <summary>Below 0 hit points, unconscious or dead.</summary>
        public bool Down;
        /// <summary>For campaign-party.tsv (CampaignStats), a list as text where it is one: empty where there is nothing.</summary>
        public string State = "", Conditions = "", Spells = "", AbilityHarm = "", Diseases = "", Poisons = "", ClassLevels = "", LevelUpCon = "";
        /// <summary>The Constitution modifier now, and the one his last level's hit points were counted with.</summary>
        public int ConMod, LastLevelUpCon;
        /// <summary>The spell slots of each level, those of all his classes together: not yet spent, and all.</summary>
        public readonly SortedDictionary<int, (int left, int max)> Slots = new SortedDictionary<int, (int left, int max)>();
        /// <summary>What is left today of each ability of his with uses by the day. Not the uses of rings and wondrous items.</summary>
        public readonly SortedDictionary<string, int> Uses = new SortedDictionary<string, int>(StringComparer.Ordinal);
        /// <summary>Of <see cref="Items"/>, the ones that are used up: potions, scrolls, charges, ammunition.</summary>
        public readonly SortedDictionary<string, int> Consumables = new SortedDictionary<string, int>(StringComparer.Ordinal);
        /// <summary>Units of each item worn or carried, by item id.</summary>
        public readonly SortedDictionary<string, int> Items = new SortedDictionary<string, int>(StringComparer.Ordinal);
        /// <summary>The sections beside the dump's: hit point state, nonlethal damage, conditions, running spells, items.</summary>
        private readonly List<KeyValuePair<string, string>> _now = new List<KeyValuePair<string, string>>();
        /// <summary>Null in a record made by hand (CampaignStatsTests).</summary>
        private CharacterDump _dump;

        public static HeroRecord Of(string key, CharacterController c)
        {
            var r = new HeroRecord { Key = key, _dump = CharacterDump.Of(c) };
            CharacterStats s = c != null ? c.Stats : null;
            if (s == null)
                return r;
            r.Name = s.CharacterName;
            r.Level = Mathf.Max(1, s.Level);
            r.PendingLevelUps = s.PendingLevelUps;
            r.Hp = s.CurrentHP;
            r.MaxHp = s.TotalMaxHP;
            r.Nonlethal = s.NonlethalDamage;
            r.Xp = s.ExperiencePoints;
            r.Dead = c.IsDead;
            r.CountSlots(c.Spellcasting);
            r.SlotsSpent = r.Slots.Values.Sum(x => x.max - x.left);
            r.CountUses(s);
            r.CountItems(c.InventoryComp != null ? c.InventoryComp.CharacterInventory : null);

            r.State = c.CurrentHPState.ToString();
            r.Down = r.Dead || c.CurrentHPState == HPState.Unconscious || c.CurrentHPState == HPState.Dying || c.CurrentHPState == HPState.Stable;
            r.Conditions = string.Join(", ", ScenarioTrace.ConditionNames(c));
            r.Spells = c.StatusEffectManager != null
                ? string.Join(", ", c.StatusEffectManager.ActiveEffects.Where(e => e != null).Select(e => e.SpellId + " " + e.RemainingRounds).OrderBy(x => x, StringComparer.Ordinal))
                : "";
            r.AbilityHarm = string.Join(", ", ((AbilityType[])Enum.GetValues(typeof(AbilityType))).Where(a => s.GetAbilityDamage(a) > 0 || s.GetAbilityDrain(a) > 0)
                .Select(a => a + " " + s.GetAbilityDamage(a) + " damage " + s.GetAbilityDrain(a) + " drain"));
            r.Diseases = string.Join(", ", c.ActiveDiseases.Where(d => d != null).Select(d => d.GetStatusSummary()));
            r.Poisons = string.Join(", ", c.ActivePoisons.Where(p => p != null && p.PoisonData != null).Select(p => p.PoisonData.Name + " " + p.RoundsUntilSecondary));
            r.ClassLevels = string.Join("/", s.ClassLevels.Where(e => e != null).Select(e => e.ClassName + " " + e.Level));
            r.ConMod = s.CONMod;
            List<ClassHitPointEntry> levels = s.HitPointGainsByClassLevel ?? new List<ClassHitPointEntry>();
            r.LevelUpCon = string.Join(",", levels.Where(e => e != null).Select(e => e.CharacterLevel + ":" + e.ConstitutionBonus));
            r.LastLevelUpCon = levels.Count > 0 ? levels[levels.Count - 1].ConstitutionBonus : r.ConMod;

            r.Add("state", r.State);
            r.Add("nonlethal", r.Nonlethal > 0 ? r.Nonlethal.ToString() : "");
            r.Add("conditions", r.Conditions);
            r.Add("spells", r.Spells);
            r.Add("items", string.Join(", ", r.Items.Select(i => i.Value > 1 ? i.Key + " x" + i.Value : i.Key)));
            return r;
        }

        /// <summary>The units of <paramref name="itemId"/> he has.</summary>
        public int Count(string itemId) => Items.TryGetValue(itemId, out int n) ? n : 0;

        public string Line() => Key + ": " + _dump?.Line() + string.Concat(_now.Where(p => p.Value.Length > 0).Select(p => " | " + p.Key + ": " + p.Value));

        /// <summary>What differs in <paramref name="after"/>, or an empty text.</summary>
        public static string Changes(HeroRecord before, HeroRecord after)
        {
            string dump = CharacterDump.Changes(before._dump, after._dump);
            var parts = new List<string>();
            if (dump.Length > 0)
                parts.Add(dump);
            for (int i = 0; i < after._now.Count; i++)
            {
                string old = i < before._now.Count ? before._now[i].Value : "";
                if (old != after._now[i].Value)
                    parts.Add(after._now[i].Key + ": '" + old + "' -> '" + after._now[i].Value + "'");
            }
            return string.Join(" | ", parts);
        }

        private void Add(string key, string value) => _now.Add(new KeyValuePair<string, string>(key, value));

        private void CountItems(global::Inventory inventory)
        {
            if (inventory == null)
                return;
            var seen = new HashSet<ItemData>(); // a two-handed weapon stands in both hand slots
            foreach (EquipSlot slot in global::Inventory.AllEquipmentSlots)
                CountItem(inventory.GetEquipped(slot), seen);
            if (inventory.GeneralSlots != null)
                foreach (ItemData item in inventory.GeneralSlots)
                    CountItem(item, seen);
        }

        private void CountItem(ItemData item, HashSet<ItemData> seen)
        {
            if (item == null || !seen.Add(item))
                return;
            string id = string.IsNullOrEmpty(item.Id) ? item.Name : item.Id;
            // What a use takes one of: a wand's or staff's charge, a piece of ammunition, one of a stack.
            int units = item.IsWand ? item.CurrentCharges : item.IsStaff ? item.StaffCharges : item.Quantity > 1 ? item.Quantity : StoreSelling.UnitsIn(item);
            Items.TryGetValue(id, out int n);
            Items[id] = n + units;
            if (item.IsConsumable || item.Type == ItemType.Ammunition || item.IsPotion || item.IsScroll || item.IsWand || item.IsStaff)
                Consumables[id] = n + units;
        }

        private void CountSlots(SpellcastingComponent sc)
        {
            void Add(int level, int left, int max)
            {
                if (max <= 0)
                    return;
                Slots.TryGetValue(level, out (int left, int max) had);
                Slots[level] = (had.left + Mathf.Clamp(left, 0, max), had.max + max);
            }

            if (sc == null)
                return;
            foreach (SpellSlot slot in sc.SpellSlots)
                if (slot != null)
                    Add(slot.Level, slot.IsUsed ? 0 : 1, 1);
            foreach (SpontaneousCastingData data in sc.SpontaneousClasses)
                for (int level = 0; level <= 9 && data != null; level++)
                    Add(level, data.GetSlotsRemaining(level), data.GetMaxSlots(level));
            if (sc.IsPartialCaster)
                for (int level = 1; level < sc.PartialData.SlotsMax.Length; level++)
                    Add(level, sc.PartialData.SlotsRemaining[level], sc.PartialData.SlotsMax[level]);
        }

        /// <summary>Reads the counters themselves: the rules' own readers set some of them up on the first call, and a record changes nothing.</summary>
        private void CountUses(CharacterStats s)
        {
            void Add(string use, int perDay, int left)
            {
                if (perDay > 0)
                    Uses[use] = Mathf.Max(0, left);
            }

            Add("rage", s.MaxRagesPerDay, s.MaxRagesPerDay - s.RagesUsedToday);
            Add("turning", s.MaxTurnUndeadAttemptsPerDay, s.MaxTurnUndeadAttemptsPerDay - s.TurnUndeadAttemptsUsedToday);
            Add("smite", s.SmitesPerDay, s.PaladinSmiteEvil != null ? s.PaladinSmiteEvil.RemainingUses : s.SmitesPerDay);
            Add("template smite", s.HasTemplateSmiteEvil || s.HasTemplateSmiteGood ? 1 : 0, s.TemplateSmiteUsed ? 0 : 1);
            Add("lay on hands", s.LayOnHandsTotalPool, s.PaladinLayOnHands != null ? s.PaladinLayOnHands.RemainingPool : s.LayOnHandsTotalPool);
            Add("stunning fist", s.StunningFistUsesPerDay, s.StunningFistUsesRemaining >= 0 ? s.StunningFistUsesRemaining : s.StunningFistUsesPerDay);
            Add("bardic music", s.BardicMusicUsesPerDay, s.BardBardicMusic != null ? s.BardicMusicUsesPerDay - s.BardBardicMusic.UsesExpended : s.BardicMusicUsesPerDay);
            Add("wild shape", s.WildShapeUsesPerDay, s.WildShapeUsesPerDay - s.WildShapeUsesToday);
            Add("strength domain", s.HasDomain("Strength") ? 1 : 0, 1 - s.StrengthDomainUsesToday);
            Add("destruction domain", s.HasDomain("Destruction") ? 1 : 0, 1 - s.DestructionDomainUsesToday);
            Add("death domain", s.HasDomain("Death") ? 1 : 0, 1 - s.DeathDomainUsesToday);
            Add("sun domain", s.HasDomain("Sun") ? 1 : 0, 1 - s.SunDomainUsesToday);
            Add("travel domain", s.HasDomain("Travel") ? 1 : 0, 1 - s.TravelDomainUsesToday);
            Add("luck domain", s.HasDomain("Luck") ? 1 : 0, 1 - s.LuckDomainUsesToday);
            foreach (SpellLikeAbility ability in s.SpellLikeAbilities.Abilities)
                if (!ability.IsAtWill)
                    Add(ability.SpellId, ability.UsesPerDay, s.SpellLikeAbilities.UsesLeft(ability.SpellId));
        }
    }

    /// <summary>
    /// Every count of rounds that runs on the party at one moment between two fights (RoundCounters; gameplay loop step 29), and the
    /// check that the time between two such moments was taken off each of them.
    /// </summary>
    internal sealed class CounterRecord
    {
        public long Clock;
        /// <summary>By hero. A hero who is dead has none.</summary>
        public readonly SortedDictionary<string, List<RoundCounter>> Heroes = new SortedDictionary<string, List<RoundCounter>>(StringComparer.Ordinal);

        public static CounterRecord Of(IEnumerable<KeyValuePair<string, CharacterController>> party, GameManager gm)
        {
            var record = new CounterRecord { Clock = gm.Campaign.Clock.Now };
            foreach (KeyValuePair<string, CharacterController> hero in party)
                if (hero.Value != null && hero.Value.Stats != null && !hero.Value.Stats.IsDead)
                    record.Heroes[hero.Key] = RoundCounters.Of(hero.Value).Concat(RoundCounters.OfItems(RoundCounters.ItemsOn(hero.Value))).OrderBy(c => c.Name, StringComparer.Ordinal).ToList();
            return record;
        }

        /// <summary>"fighter: spell bless 40, bleeding; ..." or an empty text.</summary>
        public override string ToString()
            => string.Join("; ", Heroes.Where(h => h.Value.Count > 0).Select(h => h.Key + ": " + string.Join(", ", h.Value.Select(c => c.EachRound ? c.Name : c.Name + " " + c.RoundsLeft))));

        /// <summary>
        /// The counts that did not follow the clock: one that is still there longer than its rounds, one that ended before its time,
        /// one with other rounds left than it had less the time that passed. One of a name that was not there before is no problem
        /// (an effect may leave another), nor is one that starts anew when it is over, nor a hero who has died in between.
        /// </summary>
        public static IEnumerable<string> Problems(CounterRecord before, CounterRecord after)
        {
            if (before == null || after == null)
                yield break;
            long passed = after.Clock - before.Clock;
            foreach (KeyValuePair<string, List<RoundCounter>> hero in before.Heroes)
            {
                if (!after.Heroes.TryGetValue(hero.Key, out List<RoundCounter> now))
                    continue;
                foreach (IGrouping<string, RoundCounter> had in hero.Value.Where(c => !c.EachRound && !c.Recurs).GroupBy(c => c.Name))
                {
                    string expected = string.Join(", ", had.Select(c => c.RoundsLeft - passed).Where(left => left > 0).OrderBy(left => left));
                    string found = string.Join(", ", now.Where(c => c.Name == had.Key).Select(c => (long)c.RoundsLeft).OrderBy(left => left));
                    if (expected != found)
                        yield return passed + " rounds passed, and " + hero.Key + "'s " + had.Key + " went from " + string.Join(", ", had.Select(c => c.RoundsLeft)) + " to " + (found.Length > 0 ? found : "none");
                }
            }
        }
    }

    /// <summary>What one leg of a campaign did, from its start to the start of the next.</summary>
    internal sealed class LegRecord
    {
        public CampaignLeg Leg;
        public string Encounter;
        public Outcome Outcome;
        public int Rounds;
        /// <summary>The party before the fight, after it, with the loot and the XP credited, and after the rest; empty where the leg did not get so far.</summary>
        public List<HeroRecord> Start = new List<HeroRecord>(), FightEnd = new List<HeroRecord>(), AfterLoot = new List<HeroRecord>(), AfterRest = new List<HeroRecord>();
        /// <summary>The party as the next leg gets it: after the break or the day off.</summary>
        public List<HeroRecord> HandedOver = new List<HeroRecord>();
        /// <summary>What runs on the party when the after-fight stages are over, and when the next leg gets it: in the record's lines when it does not rest after every fight.</summary>
        public CounterRecord CountersBefore, CountersAfter;
        /// <summary>What the party keeps between the fights of this campaign.</summary>
        public LegCarry Carry;
        public int GoldStart, GoldEnd, Coins, StashStart, StashEnd;
        /// <summary>The campaign's clock before and after the fight, in rounds. It stays out of the record's lines (gameplay loop step 14).</summary>
        public long ClockStart, ClockEnd;
        /// <summary>
        /// In campaign mode, as the game itself has it (the leg's own day is the harness's count): the fight day, the fight of
        /// it, the fights rolled for it, the party's level at that roll, and the days off so far. Null in the skirmish. Outside
        /// the record's lines too.
        /// </summary>
        public int? GameDay, GameFight, FightsPlanned, LevelAtRoll, DaysOff;
        /// <summary>The living heroes who could not fight when the leg began and stayed behind (gameplay loop step 31), by key. In the record's lines when there are any.</summary>
        public readonly List<string> StayedBehind = new List<string>();
        /// <summary>The ids of the party's members at the start. They are random, so they stay out of the record's lines.</summary>
        public List<string> Members = new List<string>();
        public readonly List<string> Looted = new List<string>();
        /// <summary>For campaign-legs.tsv (CampaignStats), beside the record: the enemies, the encounter level the table gives and the one the game computes from them.</summary>
        public int Enemies, DungeonLevel, TableLevel, ComputedLevel;
        /// <summary>The list value of the items taken, and the value of the treasure roll alone, in gp; the game objects in the scene before the fight.</summary>
        public int LootedListGp, TreasureGp, SceneObjects;
        /// <summary>A hero's share of the fight's XP, the average over the party; 0 before it is credited. Not <see cref="XpOf"/>, what a hero really gained: less by the multiclass penalty or by what one award may give (PHB p.58).</summary>
        public double XpEach;
        /// <summary>The hash of the fight's trace.</summary>
        public string TraceHash;
        /// <summary>The numbers for CampaignStats that could not be read: they stand at 0, and the campaign goes on.</summary>
        public readonly List<string> StatsErrors = new List<string>();
        /// <summary>The hash of the record: two runs with the same options are compared by it, as by the trace hash.</summary>
        public string RecordHash => ScenarioTrace.Hash(Lines());
        /// <summary>The choices of the level-ups after the fight, one line each (<see cref="CampaignPolicy"/>).</summary>
        public readonly List<string> LevelUps = new List<string>();
        /// <summary>The fight was won and nobody's death afterwards turned it into a defeat.</summary>
        public bool Won => Outcome == Outcome.Victory && StopReason != CampaignRun.LostAfterVictory && StopReason != CampaignRun.LostInAftermath;
        /// <summary>What <c>LegCheck</c> found that a clean world would not hold: a report, no failure.</summary>
        public readonly List<string> CheckNotes = new List<string>();
        /// <summary>
        /// The errors between two fights, a soft lock included; one fails the leg and ends the campaign. After this fight until
        /// the next leg is listed, and before this fight from there on (the cleanup after the last leg and this one's setup).
        /// </summary>
        public readonly List<string> Errors = new List<string>();
        /// <summary>Why the campaign ended with this leg, or null when it went on.</summary>
        public string StopReason;

        public HeroRecord Hero(List<HeroRecord> party, string key) => party.FirstOrDefault(h => h.Key == key);

        /// <summary>The XP each member got for the fight; 0 before it is credited.</summary>
        public int XpOf(string key)
        {
            HeroRecord before = Hero(FightEnd, key), after = Hero(AfterLoot, key);
            return before != null && after != null ? after.Xp - before.Xp : 0;
        }

        /// <summary>The record as text, line by line: what two repetitions of a campaign must share.</summary>
        public List<string> Lines()
        {
            var lines = new List<string>
            {
                "leg " + Leg.Number + ", day " + Leg.Day + ", fight " + Leg.FightOfDay + " of " + Leg.FightsToday + ", party level " + Leg.PartyLevel + ", seed " + Leg.Seed,
                "encounter: " + Encounter + ", " + Outcome + " in round " + Rounds,
                "gold " + GoldStart + " -> " + GoldEnd + " (" + Coins + " in coins), stash " + StashStart + " -> " + StashEnd,
                "looted: " + string.Join(", ", Looted)
            };
            if (StayedBehind.Count > 0)
                lines.Add("stayed behind: " + string.Join(", ", StayedBehind));
            Add(lines, "start", Start);
            Add(lines, "fight end", FightEnd);
            Add(lines, "after loot", AfterLoot);
            lines.AddRange(LevelUps.Select(l => "level-up | " + l));
            Add(lines, "after rest", AfterRest);
            Add(lines, "handed over", HandedOver);
            if (Carry != LegCarry.Fresh && CountersBefore != null && CountersAfter != null) // a Fresh record keeps the lines of baseline B
            {
                lines.Add("running after the fight | " + CountersBefore);
                lines.Add("running after " + (CountersAfter.Clock - CountersBefore.Clock) + " rounds | " + CountersAfter);
            }
            lines.AddRange(CheckNotes.Select(n => "leg check: " + n));
            lines.AddRange(Errors.Select(e => "error: " + e));
            if (StopReason != null)
                lines.Add("stop: " + StopReason);
            return lines;
        }

        private static void Add(List<string> lines, string when, List<HeroRecord> party)
            => lines.AddRange(party.Select(h => when + " | " + h.Line()));

        public JsonObj ToJson()
            => new JsonObj().Set("number", Leg.Number).Set("day", Leg.Day).Set("fightOfDay", Leg.FightOfDay).Set("fightsToday", Leg.FightsToday)
                .Set("partyLevel", Leg.PartyLevel).Set("seed", Leg.Seed).Set("encounter", Encounter)
                .Set("goldStart", GoldStart).Set("coins", Coins).Set("goldEnd", GoldEnd)
                .Set("stashStart", StashStart).Set("stashEnd", StashEnd).Set("looted", Looted)
                .Set("xpEach", FightEnd.Select(h => h.Key + " +" + XpOf(h.Key)).ToList())
                .Set("levelsGained", AfterLoot.Sum(h => h.PendingLevelUps)).Set("heroesDead", FightEnd.Count(h => h.Dead)).Set("deadAfterMinute", AfterLoot.Count(h => h.Dead)).Set("downAfterMinute", AfterLoot.Count(h => h.Down && !h.Dead)).Set("stayedBehind", StayedBehind).Set("legCheck", CheckNotes).Set("betweenErrors", Errors).Set("stop", StopReason)
                .Set("recordHash", RecordHash);
    }

    /// <summary>
    /// One party's way through several fights (gameplay loop step 4): one for each (scenario, seed, repetition). Each fight is
    /// a job of its own; ScenarioRunner inserts the next one after a won fight, so a leg that is never played is never listed.
    /// </summary>
    internal sealed class CampaignRun
    {
        /// <summary>The scenario's own definition; a leg's is a copy with the leg's id.</summary>
        public readonly ScenarioDef Def;
        public readonly int Seed, Rep, MaxLegs;
        /// <summary>The legs begun so far, in order.</summary>
        public readonly List<LegRecord> Legs = new List<LegRecord>();
        /// <summary>Why the campaign is over: one of the results below, a fault, or what cut it off; null while it goes on.</summary>
        public string StopReason;
        public int Won => Legs.Count(l => l.Won);
        /// <summary>The run stopped it, neither the game nor a fault: it must be played again.</summary>
        public bool IsCutOff => StopReason == null || StopReason == Aborted || StopReason == Interrupted || StopReason == "ended " + Outcome.Halted;
        /// <summary>What the party keeps between two fights: the run's carry=, else the definition's.</summary>
        public readonly LegCarry Carry;
        /// <summary>How many of the definition's checks this campaign leaves out: all when legs= or carry= asks for something else than they are written for.</summary>
        public int ChecksSkipped => MaxLegs != Spec.MaxLegs || Carry != Spec.Carry ? Spec.Checks.Count : 0;

        public CampaignSpec Spec => Def.Campaign;
        /// <summary>Who decides between the fights in campaign mode; null in the skirmish.</summary>
        public readonly DayPolicy Days;
        public IEnumerable<string> Errors => Legs.SelectMany(l => l.Errors);

        public const string Lost = "lost", LostAfterVictory = "lost after the victory (poison)", LostInAftermath = "lost after the victory (nobody came back)", Stalemate = "stalemate",
            AllPlayed = "all legs played", Fault = "a fault between fights",
            Aborted = "aborted", Interrupted = "interrupted";

        /// <summary>True for an end that is a result of the campaign, false for a fault, an abort or a leg that ended as an error.</summary>
        public static bool IsResult(string stop) => stop == Lost || stop == LostAfterVictory || stop == LostInAftermath || stop == Stalemate || stop == AllPlayed;

        /// <param name="fullBreaks">The run's break=full.</param>
        /// <param name="carry">The run's carry=, or null.</param>
        public CampaignRun(ScenarioDef def, int seed, int rep, int? maxLegs, bool fullBreaks = false, LegCarry? carry = null)
        {
            Def = def;
            Seed = seed;
            Rep = rep;
            MaxLegs = maxLegs ?? def.Campaign.MaxLegs;
            Carry = carry ?? def.Campaign.Carry;
            if (def.Campaign.Mode == SessionMode.Campaign)
                Days = new DayPolicy(seed, fullBreaks || def.Campaign.WaitsOutBreaks);
        }

        /// <summary>The seed of one leg's dice.</summary>
        public static int LegSeed(int campaignSeed, int leg) => unchecked(campaignSeed * 1000003 + leg);

        /// <summary>The seed of the dice a fight day is rolled with in campaign mode (step 25), apart from the legs' (at most 99).</summary>
        public static int DaySeed(int campaignSeed, int day) => unchecked(campaignSeed * 1000003 + 500 + day);

        /// <summary>The first leg, or the one after <paramref name="before"/>: the same day while it has fights left, else the next.</summary>
        public CampaignLeg NextLeg(CampaignLeg before, int partyLevel)
        {
            int number = before != null ? before.Number + 1 : 1;
            bool sameDay = before != null && before.FightOfDay < before.FightsToday;
            return new CampaignLeg
            {
                Number = number,
                Day = before == null ? 1 : sameDay ? before.Day : before.Day + 1,
                FightOfDay = sameDay ? before.FightOfDay + 1 : 1,
                FightsToday = sameDay ? before.FightsToday : Math.Max(1, Spec.FightsPerDay(partyLevel)),
                Seed = LegSeed(Seed, number),
                PartyLevel = partyLevel
            };
        }

        /// <summary>Whether the game's full rest follows the leg: always in a Fresh campaign, after the last fight of a day in a Day one, never in CarryOn.</summary>
        public bool RestsAfter(CampaignLeg leg)
            => Carry == LegCarry.Fresh || (Carry == LegCarry.Day && leg.FightOfDay >= leg.FightsToday);

        /// <summary>Makes <paramref name="job"/> the job of <paramref name="leg"/>.</summary>
        public void Enter(ScenarioJob job, CampaignLeg leg)
        {
            job.Campaign = this;
            job.Leg = leg;
            job.LegRecord = new LegRecord { Leg = leg, Carry = Carry };
            job.Def = Def.ForLeg(leg.Number);
        }

        public JsonObj ToJson()
        {
            LegRecord last = Legs.LastOrDefault();
            return new JsonObj().Set("id", Def.Id).Set("seed", Seed).Set("rep", Rep).Set("legs", Legs.Count)
                .Set("days", last != null ? last.Leg.Day : 0).Set("won", Won).Set("stop", StopReason).Set("checksSkipped", ChecksSkipped)
                .Set("gold", last != null ? last.GoldEnd : 0).Set("looted", Legs.Sum(l => l.Looted.Count))
                .Set("legCheck", Legs.SelectMany(l => l.CheckNotes.Select(n => "leg " + l.Leg.Number + ": " + n)).ToList())
                .Set("errors", Errors.ToList());
        }
    }
}
#endif
