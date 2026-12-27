#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Tests.Utilities
{
    /// <summary>
    /// A character as text: what it keeps from one fight to the next (gameplay loop step 3). One section for each kind of
    /// thing, each a list of items: class levels, level and XP, hit points, scores, feats with their choices, skill ranks,
    /// skill points, a class's own choices, spells known and spell slots. <see cref="Line"/> writes it on one line;
    /// <see cref="Changes"/> writes only what differs between two dumps. It reads the character and changes nothing.
    /// </summary>
    public sealed class CharacterDump
    {
        private readonly List<KeyValuePair<string, List<string>>> _sections = new List<KeyValuePair<string, List<string>>>();

        private CharacterDump() { }

        public static CharacterDump Of(CharacterController c)
        {
            var dump = new CharacterDump();
            CharacterStats s = c != null ? c.Stats : null;
            if (s == null)
                return dump;

            s.EnsureMulticlassDataInitialized();
            dump.Add("classes", s.ClassLevels.Where(e => e != null).Select(e => $"{e.ClassName} {e.Level}"));
            dump.Add("advancing", new[] { s.CharacterClass });
            dump.Add("level", new[] { $"{s.Level} ({s.GetHitDice()} HD, {s.PendingLevelUps} pending)" });
            dump.Add("xp", new[] { s.ExperiencePoints.ToString() });
            dump.Add("hp", new[] { $"{s.CurrentHP}/{s.TotalMaxHP}" });
            dump.Add("scores", new[]
            {
                Score("Str", s.STR, s.BaseSTR), Score("Dex", s.DEX, s.BaseDEX), Score("Con", s.CON, s.BaseCON),
                Score("Int", s.INT, s.BaseINT), Score("Wis", s.WIS, s.BaseWIS), Score("Cha", s.CHA, s.BaseCHA)
            });
            dump.Add("feats", Feats(s));
            dump.Add("skills", s.Skills.Where(k => k.Value != null && k.Value.Ranks != 0)
                .OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => $"{k.Key} {k.Value.Ranks}"));
            dump.Add("points", new[] { $"{s.TotalSkillPoints} granted", $"{s.AvailableSkillPoints} open" }
                .Concat(s.ClassLevels.Where(e => e != null).Select(e => $"{e.ClassName} pool {s.GetClassSkillPointPool(e.ClassName)}")));
            dump.Add("choices", Choices(s));
            SpellcastingComponent sc = c.Spellcasting;
            dump.Add("known", sc != null ? Known(s, sc) : null);
            dump.Add("slots", sc != null ? Slots(s, sc) : null);
            return dump;
        }

        /// <summary>The whole character on one line; a section with nothing in it is left out.</summary>
        public string Line()
            => string.Join(" | ", _sections.Where(p => p.Value.Count > 0).Select(p => p.Key + ": " + string.Join(", ", Grouped(p.Value))));

        /// <summary>
        /// What is different in <paramref name="after"/>, on one line: in each section "-" and the items that went, "+" and
        /// the ones that came. Empty when both are the same.
        /// </summary>
        public static string Changes(CharacterDump before, CharacterDump after)
        {
            var parts = new List<string>();
            foreach (KeyValuePair<string, List<string>> section in after._sections)
            {
                List<string> old = before._sections.Where(p => p.Key == section.Key).SelectMany(p => p.Value).ToList();
                var gone = new List<string>(old);
                foreach (string item in section.Value)
                    gone.Remove(item);
                var come = new List<string>(section.Value);
                foreach (string item in old)
                    come.Remove(item);
                if (gone.Count + come.Count > 0)
                    parts.Add(section.Key + ": " + string.Join(", ", Grouped(gone).Select(x => "-" + x).Concat(Grouped(come).Select(x => "+" + x))));
            }
            return string.Join(" | ", parts);
        }

        private void Add(string key, IEnumerable<string> items)
            => _sections.Add(new KeyValuePair<string, List<string>>(key, items != null ? items.ToList() : new List<string>()));

        /// <summary>Equal items once, with their number: "Wizard 1: open x2".</summary>
        private static IEnumerable<string> Grouped(List<string> items)
            => items.GroupBy(x => x).Select(g => g.Count() > 1 ? $"{g.Key} x{g.Count()}" : g.Key);

        /// <summary>The score in play, with the Base field beside it where the two differ: that one holds neither the race's adjustment nor a spell.</summary>
        private static string Score(string name, int live, int basis) => live == basis ? $"{name} {live}" : $"{name} {live} (base {basis})";

        private static IEnumerable<string> Feats(CharacterStats s)
        {
            foreach (string feat in s.Feats.OrderBy(f => f, StringComparer.Ordinal))
            {
                List<string> choices = s.GetFeatParameters(feat);
                foreach (string choice in choices)
                    yield return $"{feat} ({choice})";
                if (choices.Count == 0)
                    yield return s.GetFeatCount(feat) > 1 ? $"{feat} (taken {s.GetFeatCount(feat)} times)" : feat;
            }
        }

        private static IEnumerable<string> Choices(CharacterStats s)
        {
            if (s.RangerCombatStyle != null && s.RangerCombatStyle.HasStyleSelected)
                yield return "style " + s.RangerCombatStyle.Style;
            if (s.RangerFavoredEnemies != null)
            {
                foreach (FavoredEnemyEntry enemy in s.RangerFavoredEnemies.Enemies)
                    yield return $"favored {enemy.CreatureType} +{enemy.Bonus}";
            }
            if (s.WizardSpecialization != null && !s.WizardSpecialization.IsGeneralist)
                yield return $"school {s.WizardSpecialization.specializationSchool} without {string.Join(" and ", s.WizardSpecialization.prohibitedSchools)}";
            if (s.WizardFamiliar != null && s.WizardFamiliar.hasFamiliar)
                yield return "familiar " + s.WizardFamiliar.familiarType;
            if (s.ChosenDomains != null)
            {
                foreach (string domain in s.ChosenDomains)
                    yield return "domain " + domain;
            }
            if (s.GetClassLevel("Cleric") > 0)
                yield return "converts to " + s.SpontaneousCasting;
        }

        /// <summary>
        /// The spells known, each as "class level: spell". Where a class knows the whole list of a spell level only that is
        /// said, so a spell added to the game later does not change the line; a prepared class that lacks a part of its
        /// whole list is counted. A spell on the class's list at two levels (SPL-101) counts for both.
        /// </summary>
        private static IEnumerable<string> Known(CharacterStats s, SpellcastingComponent sc)
        {
            foreach (ClassLevelEntry entry in s.ClassLevels.Where(e => e != null))
            {
                string cls = entry.ClassName;
                SpontaneousCastingData spontaneous = sc.GetSpontaneousData(cls);
                if (spontaneous == null && !sc.HasPreparedCasterClass(cls))
                    continue;
                List<SpellData> prepared = spontaneous == null ? sc.GetKnownSpellsForClass(cls) : null;
                var all = new HashSet<string>(prepared != null ? prepared.Select(x => x.SpellId) : Enumerable.Empty<string>());
                for (int level = 0; level <= 9; level++)
                {
                    List<string> known = (spontaneous != null
                            ? spontaneous.GetKnownSpellsAtLevel(level)
                            : prepared.Where(x => SpellcastingComponent.SpellLevelForClass(x, cls) == level).Select(x => x.SpellId))
                        .Distinct().ToList();
                    if (known.Count == 0)
                        continue;
                    List<string> list = SpellDatabase.GetSpellsForClassAtLevel(cls, level).Select(x => x.SpellId).Distinct().ToList();
                    int had = list.Count(id => all.Contains(id) || known.Contains(id));
                    if (list.Count > 0 && had == list.Count)
                        yield return $"{cls} {level}: the whole list";
                    else if (sc.ClassKnowsAllSpells(cls))
                        yield return $"{cls} {level}: {had} of the list's {list.Count}";
                    else
                    {
                        foreach (string id in known.OrderBy(x => x, StringComparer.Ordinal))
                            yield return $"{cls} {level}: {id}";
                    }
                }
            }
        }

        /// <summary>Each prepared slot with its spell ("open" when empty), the others as left/per day for each spell level.</summary>
        private static IEnumerable<string> Slots(CharacterStats s, SpellcastingComponent sc)
        {
            foreach (SpontaneousCastingData data in sc.SpontaneousClasses)
            {
                for (int level = 0; level <= 9; level++)
                {
                    if (data.GetMaxSlots(level) > 0)
                        yield return $"{data.CasterClassName} {level}: {data.GetSlotsRemaining(level)}/{data.GetMaxSlots(level)}";
                }
            }
            if (sc.IsPartialCaster)
            {
                for (int level = 1; level < sc.PartialData.SlotsMax.Length; level++)
                {
                    if (sc.PartialData.SlotsMax[level] > 0)
                        yield return $"{sc.PartialData.ClassName} {level}: {sc.PartialData.SlotsRemaining[level]}/{sc.PartialData.SlotsMax[level]}";
                }
            }
            foreach (ClassLevelEntry entry in s.ClassLevels.Where(e => e != null))
            {
                foreach (SpellSlot slot in sc.GetSlotsForClass(entry.ClassName))
                {
                    var text = new StringBuilder($"{entry.ClassName} {slot.Level}");
                    text.Append(slot.IsDomainSlot ? " domain" : slot.IsSpecialistSlot ? " school" : "");
                    text.Append(": ").Append(slot.HasSpell ? slot.PreparedSpell.SpellId : "open");
                    if (slot.HasSpell && slot.AppliedMetamagic != null && slot.AppliedMetamagic.HasAnyMetamagic)
                        text.Append(" ").Append(slot.AppliedMetamagic.GetDisplayName());
                    text.Append(slot.IsUsed ? " (used)" : "").Append(slot.DisabledByNegativeLevel ? " (lost)" : "");
                    yield return text.ToString();
                }
            }
        }
    }
}
#endif
