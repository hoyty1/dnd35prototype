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
        /// <summary>Units of each item worn or carried, by item id.</summary>
        public readonly SortedDictionary<string, int> Items = new SortedDictionary<string, int>(StringComparer.Ordinal);
        /// <summary>The sections beside the dump's: hit point state, nonlethal damage, conditions, running spells, items.</summary>
        private readonly List<KeyValuePair<string, string>> _now = new List<KeyValuePair<string, string>>();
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
            r.SlotsSpent = SpentSlots(c.Spellcasting);
            r.CountItems(c.InventoryComp != null ? c.InventoryComp.CharacterInventory : null);

            r.Add("state", c.CurrentHPState.ToString());
            r.Add("nonlethal", r.Nonlethal > 0 ? r.Nonlethal.ToString() : "");
            r.Add("conditions", string.Join(", ", ScenarioTrace.ConditionNames(c)));
            r.Add("spells", c.StatusEffectManager != null
                ? string.Join(", ", c.StatusEffectManager.ActiveEffects.Where(e => e != null).Select(e => e.SpellId + " " + e.RemainingRounds).OrderBy(x => x, StringComparer.Ordinal))
                : "");
            r.Add("items", string.Join(", ", r.Items.Select(i => i.Value > 1 ? i.Key + " x" + i.Value : i.Key)));
            return r;
        }

        /// <summary>The units of <paramref name="itemId"/> he has.</summary>
        public int Count(string itemId) => Items.TryGetValue(itemId, out int n) ? n : 0;

        public string Line() => Key + ": " + _dump.Line() + string.Concat(_now.Where(p => p.Value.Length > 0).Select(p => " | " + p.Key + ": " + p.Value));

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
        }

        private static int SpentSlots(SpellcastingComponent sc)
        {
            if (sc == null)
                return 0;
            int n = sc.SpellSlots.Count(x => x != null && x.IsUsed);
            foreach (SpontaneousCastingData data in sc.SpontaneousClasses)
                for (int level = 0; level <= 9 && data != null; level++)
                    n += Math.Max(0, data.GetMaxSlots(level) - data.GetSlotsRemaining(level));
            if (sc.IsPartialCaster)
                for (int level = 1; level < sc.PartialData.SlotsMax.Length; level++)
                    n += Math.Max(0, sc.PartialData.SlotsMax[level] - sc.PartialData.SlotsRemaining[level]);
            return n;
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
        public int GoldStart, GoldEnd, Coins, StashStart, StashEnd;
        public readonly List<string> Looted = new List<string>();
        /// <summary>The choices of the level-ups after the fight, one line each (<see cref="CampaignPolicy"/>).</summary>
        public readonly List<string> LevelUps = new List<string>();
        /// <summary>The fight was won and nobody's death afterwards turned it into a defeat.</summary>
        public bool Won => Outcome == Outcome.Victory && StopReason != CampaignRun.LostAfterVictory;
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
            Add(lines, "start", Start);
            Add(lines, "fight end", FightEnd);
            Add(lines, "after loot", AfterLoot);
            lines.AddRange(LevelUps.Select(l => "level-up | " + l));
            Add(lines, "after rest", AfterRest);
            Add(lines, "handed over", HandedOver);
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
                .Set("levelsGained", AfterLoot.Sum(h => h.PendingLevelUps)).Set("heroesDead", FightEnd.Count(h => h.Dead)).Set("legCheck", CheckNotes).Set("betweenErrors", Errors).Set("stop", StopReason)
                .Set("recordHash", ScenarioTrace.Hash(Lines())); // two runs with the same options are compared by it, as by the trace hash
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
        /// <summary>How many of the definition's checks this campaign leaves out: all when legs= asks for another number of fights than they are written for.</summary>
        public int ChecksSkipped => MaxLegs != Spec.MaxLegs ? Spec.Checks.Count : 0;

        public CampaignSpec Spec => Def.Campaign;
        public IEnumerable<string> Errors => Legs.SelectMany(l => l.Errors);

        public const string Lost = "lost", LostAfterVictory = "lost after the victory (poison)", Stalemate = "stalemate",
            AllPlayed = "all legs played", Fault = "a fault between fights",
            Aborted = "aborted", Interrupted = "interrupted";

        /// <summary>True for an end that is a result of the campaign, false for a fault, an abort or a leg that ended as an error.</summary>
        public static bool IsResult(string stop) => stop == Lost || stop == LostAfterVictory || stop == Stalemate || stop == AllPlayed;

        public CampaignRun(ScenarioDef def, int seed, int rep, int? maxLegs)
        {
            Def = def;
            Seed = seed;
            Rep = rep;
            MaxLegs = maxLegs ?? def.Campaign.MaxLegs;
        }

        /// <summary>The seed of one leg's dice.</summary>
        public static int LegSeed(int campaignSeed, int leg) => unchecked(campaignSeed * 1000003 + leg);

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
            => Spec.Carry == LegCarry.Fresh || (Spec.Carry == LegCarry.Day && leg.FightOfDay >= leg.FightsToday);

        /// <summary>Makes <paramref name="job"/> the job of <paramref name="leg"/>.</summary>
        public void Enter(ScenarioJob job, CampaignLeg leg)
        {
            job.Campaign = this;
            job.Leg = leg;
            job.LegRecord = new LegRecord { Leg = leg };
            job.Def = Def.ForLeg(leg.Number);
        }

        /// <summary>The average level of <paramref name="party"/>, rounded as the game rounds it (GameManager.GetCurrentPartyAverageLevel).</summary>
        public static int PartyLevel(List<HeroRecord> party)
            => party.Count == 0 ? 1 : Mathf.Max(1, Mathf.RoundToInt((float)party.Sum(h => h.Level) / party.Count));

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
