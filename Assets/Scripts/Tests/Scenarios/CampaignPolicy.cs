#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>
    /// Makes the choices of a level-up in a campaign job, without a window (gameplay loop step 7; docs/TESTING.md 3.4, "The
    /// policy"): the same choice every time, no dice, nothing left over. It takes what the AI uses, because the AI plays the
    /// heroes. TEST CODE: no rule and no advice for the player; every rule is asked from <see cref="LevelUpRules"/>, as the
    /// windows do. The lists below are part of the campaign baselines: a changed entry moves every leg after that level.
    /// </summary>
    internal sealed class CampaignPolicy : ILevelUpDecider
    {
        private readonly string _multiclass;
        private readonly Action<string> _note;
        private string _who;
        private List<SlotEntry> _preparedBefore = new List<SlotEntry>();

        /// <param name="multiclass">Every hero without this class takes his next level in it, and goes on in his own; null: nobody does.</param>
        /// <param name="note">Gets one line for each choice, for the leg's record.</param>
        public CampaignPolicy(string multiclass = null, Action<string> note = null)
        {
            _multiclass = multiclass;
            _note = note;
        }

        public bool IsSynchronous => true;

        // ── The fixed lists ─────────────────────────────────────────────

        internal static readonly IReadOnlyDictionary<string, AbilityType> MainAbility = new Dictionary<string, AbilityType>
        {
            ["Fighter"] = AbilityType.STR, ["Barbarian"] = AbilityType.STR, ["Rogue"] = AbilityType.DEX, ["Ranger"] = AbilityType.DEX,
            ["Cleric"] = AbilityType.WIS, ["Druid"] = AbilityType.WIS, ["Monk"] = AbilityType.WIS, ["Wizard"] = AbilityType.INT,
            ["Sorcerer"] = AbilityType.CHA, ["Bard"] = AbilityType.CHA, ["Paladin"] = AbilityType.CHA
        };

        /// <summary>General feats and a fighter's bonus feats, by the hero's own class; <see cref="CommonFeats"/> come after them.</summary>
        internal static readonly IReadOnlyDictionary<string, string[]> ClassFeats = new Dictionary<string, string[]>
        {
            ["Fighter"] = new[] { "Cleave", "Weapon Specialization", "Improved Initiative", "Greater Weapon Focus", "Great Cleave", "Improved Critical",
                                  "Blind-Fight", "Combat Reflexes" },
            ["Barbarian"] = new[] { "Power Attack", "Cleave", "Great Cleave", "Improved Critical" },
            ["Paladin"] = new[] { "Power Attack", "Cleave", "Great Cleave" },
            ["Rogue"] = new[] { "Weapon Finesse", "Dodge", "Mobility" },
            ["Ranger"] = new[] { "Weapon Focus", "Improved Critical" },
            ["Monk"] = new[] { "Weapon Finesse", "Weapon Focus" },
            ["Cleric"] = new[] { "Combat Casting" },
            ["Druid"] = new[] { "Combat Casting" },
            ["Wizard"] = new[] { "Combat Casting" },
            ["Sorcerer"] = new[] { "Combat Casting" },
            ["Bard"] = new[] { "Combat Casting", "Weapon Finesse" }
        };

        /// <summary>For every class; Toughness can be taken again and again, so the lists never run out.</summary>
        internal static readonly string[] CommonFeats = { "Improved Initiative", "Iron Will", "Lightning Reflexes", "Great Fortitude", "Toughness" };

        internal static readonly string[] MonkBonusFeats = { "Stunning Fist", "Combat Reflexes", "Improved Trip", "Improved Grapple", "Deflect Arrows", "Improved Disarm" };

        internal static readonly string[] WizardBonusFeats = { "Extend Spell", "Empower Spell", "Enlarge Spell", "Silent Spell", "Still Spell" };

        private static readonly string[][] ArcaneSpells =
        {
            new[] { SpellNames.RAY_OF_FROST, SpellNames.ACID_SPLASH, SpellNames.DAZE, SpellNames.DISRUPT_UNDEAD, SpellNames.TOUCH_OF_FATIGUE,
                    SpellNames.FLARE, SpellNames.RESISTANCE, SpellNames.GHOST_SOUND, SpellNames.LIGHT },
            new[] { SpellNames.MAGIC_MISSILE, SpellNames.MAGE_ARMOR, SpellNames.SLEEP, SpellNames.COLOR_SPRAY, SpellNames.SHIELD, SpellNames.BURNING_HANDS,
                    SpellNames.CAUSE_FEAR, SpellNames.RAY_OF_ENFEEBLEMENT, SpellNames.GREASE, SpellNames.CHARM_PERSON },
            new[] { SpellNames.SCORCHING_RAY, SpellNames.MELFS_ACID_ARROW, SpellNames.GLITTERDUST, SpellNames.MIRROR_IMAGE, SpellNames.WEB, SpellNames.BLUR,
                    SpellNames.INVISIBILITY, SpellNames.BULLS_STRENGTH },
            new[] { SpellNames.FIREBALL, SpellNames.HASTE, SpellNames.LIGHTNING_BOLT, SpellNames.STINKING_CLOUD, SpellNames.HOLD_PERSON, SpellNames.SLOW,
                    SpellNames.DISPEL_MAGIC },
            new[] { SpellNames.ICE_STORM, SpellNames.CONFUSION, SpellNames.STONESKIN, SpellNames.ENERVATION, SpellNames.PHANTASMAL_KILLER, SpellNames.FEAR }
        };

        /// <summary>
        /// The spells learned, by class and spell level. The bard's cantrips begin with those the ready-made bard does not
        /// know: she knows four under ids of the bard's own (SPL-578).
        /// </summary>
        internal static readonly IReadOnlyDictionary<string, string[][]> Spells = new Dictionary<string, string[][]>
        {
            ["Wizard"] = ArcaneSpells,
            ["Sorcerer"] = ArcaneSpells,
            ["Bard"] = new[]
            {
                new[] { SpellNames.LULLABY, SpellNames.MESSAGE, SpellNames.DANCING_LIGHTS, SpellNames.KNOW_DIRECTION, SpellNames.DAZE, SpellNames.RESISTANCE,
                        SpellNames.GHOST_SOUND, SpellNames.LIGHT },
                new[] { SpellNames.CURE_LIGHT_WOUNDS, SpellNames.SLEEP, SpellNames.HIDEOUS_LAUGHTER, SpellNames.GREASE, SpellNames.CHARM_PERSON },
                new[] { SpellNames.CURE_MODERATE_WOUNDS, SpellNames.HOLD_PERSON, SpellNames.GLITTERDUST, SpellNames.MIRROR_IMAGE, SpellNames.SOUND_BURST,
                        SpellNames.HEROISM },
                new[] { SpellNames.CURE_SERIOUS_WOUNDS, SpellNames.HASTE, SpellNames.SLOW, SpellNames.DISPEL_MAGIC }
            }
        };

        /// <summary>The favored enemies of the DMG's sample ranger in their order, as RangerRules.ApplyNpcChoices takes them (DMG p.122).</summary>
        internal static readonly string[] FavoredEnemies = { "Humanoid (Elf)", "Humanoid (Human)", "Magical Beast", "Fey" };

        // ── Class, ability score, ranger ────────────────────────────────

        public void ChooseClass(LevelUpSession session, List<string> classes, Action<string> answer)
        {
            CharacterStats stats = session.Stats;
            _who = stats.CharacterName + " to " + session.Data.NewLevel;
            _preparedBefore = Prepared(session.Character.Spellcasting);
            string chosen = _multiclass != null && stats.GetClassLevel(_multiclass) == 0 ? _multiclass : OwnClass(stats);
            Note("class " + chosen);
            answer(chosen);
        }

        /// <summary>The class the hero began with: with multiclass= the class he last advanced in is another one.</summary>
        private static string OwnClass(CharacterStats stats)
            => stats.ClassLevels != null && stats.ClassLevels.Count > 0 ? stats.ClassLevels[0].ClassName : stats.CharacterClass;

        public void ChooseAbility(LevelUpSession session, Action<AbilityType> answer)
        {
            AbilityType ability = MainAbility[OwnClass(session.Stats)];
            Note("ability " + ability);
            answer(ability);
        }

        /// <summary>
        /// As RangerRules.ApplyNpcChoices, but it keeps what was chosen before (that method makes the record anew): the next
        /// favored enemy of the DMG's sample, with the +2 for the first one chosen; archery with a bow in hand, else two weapons.
        /// </summary>
        public void MakeRangerChoices(LevelUpSession session, Action done)
        {
            CharacterStats stats = session.Stats;
            FavoredEnemyData favored = stats.RangerFavoredEnemies;
            int level = stats.RangerLevel;
            while (RangerRules.PendingFavoredEnemySelections(favored, level) > 0)
            {
                string raised = RangerRules.NextSelectionGrantsIncrease(favored) ? favored.Enemies[0].CreatureType : null;
                string type = FavoredEnemies.First(t => !favored.Enemies.Any(e => e.CreatureType == t));
                if (!RangerRules.TryApplyFavoredEnemySelection(favored, level, type, raised, out string reason))
                {
                    Debug.LogError("[CampaignPolicy] favored enemy " + type + ": " + reason);
                    break;
                }
                Note("favored enemy " + type + (raised != null ? ", +2 for " + raised : ""));
            }
            if (RangerRules.NeedsCombatStyleChoice(stats.RangerCombatStyle, level))
            {
                ItemData weapon = session.Character.GetEquippedMainWeapon();
                RangerCombatStyle style = weapon != null && weapon.RequiresAmmoType == AmmunitionType.Arrow ? RangerCombatStyle.Archery : RangerCombatStyle.TwoWeaponFighting;
                RangerRules.TryChooseCombatStyle(stats.RangerCombatStyle, level, style, out _);
                Note("combat style " + style);
            }
            done();
        }

        // ── Feats ───────────────────────────────────────────────────────

        public void ChooseFeats(LevelUpSession session, LevelUpFeatSource source, int count, int monkLevel, Action<IList<string>> answer)
        {
            CharacterStats stats = session.Stats;
            IEnumerable<string> order = source == LevelUpFeatSource.MonkBonus ? MonkBonusFeats
                : source == LevelUpFeatSource.WizardBonus ? WizardBonusFeats
                : ClassFeats[OwnClass(stats)].Concat(CommonFeats);
            var picked = new List<string>();
            while (picked.Count < count)
            {
                List<string> offered = LevelUpRules.FeatChoices(stats, source, monkLevel, picked).Select(f => f.FeatName).ToList();
                // A list names a feat once: a second Weapon Focus would be for a weapon he does not use. Toughness stacks.
                string feat = FirstOf(order.Where(f => f == "Toughness" || !stats.HasOwnFeat(f)), offered);
                if (feat == null)
                    break;
                List<string> options = LevelUpRules.FeatOptions(stats, feat, picked);
                ItemData weapon = session.Character.GetEquippedMainWeapon();
                string option = options.FirstOrDefault(o => FeatManager.ChoiceNamesWeapon(o, weapon)) ?? options.FirstOrDefault();
                picked.Add(option != null ? FeatNameParser.Format(feat, option) : feat);
            }
            Note(source + " feat " + string.Join(", ", picked));
            answer(picked);
        }

        /// <summary>The first name of <paramref name="order"/> that is offered, else the first offered by name, else null.</summary>
        private static string FirstOf(IEnumerable<string> order, List<string> offered)
            => order.FirstOrDefault(offered.Contains) ?? offered.OrderBy(o => o, StringComparer.Ordinal).FirstOrDefault();

        // ── Skills ──────────────────────────────────────────────────────

        /// <summary>
        /// The class skills he has ranks in, the highest first, each as far as it goes; then the other class skills, then the
        /// cross-class ones, by name, until no point can be spent. Nothing stays in the pool (CHR-155).
        /// </summary>
        public void SpendSkillPoints(LevelUpSession session, Action done)
        {
            LevelUpSkillPoints points = LevelUpRules.OpenSkills(session);
            CharacterStats stats = points.Stats;
            List<string> order = stats.Skills.Where(s => s.Value != null)
                .OrderBy(s => stats.GetSkillPointCost(s.Key, points.ClassName))
                .ThenByDescending(s => s.Value.Ranks)
                .ThenBy(s => s.Key, StringComparer.Ordinal)
                .Select(s => s.Key).ToList();
            var raised = new List<string>();
            foreach (string skill in order)
            {
                int ranks = 0;
                while (stats.AvailableSkillPoints > 0 && stats.AddSkillRank(skill, points.ClassName))
                    ranks++;
                if (ranks > 0)
                    raised.Add(skill + " +" + ranks);
            }
            LevelUpRules.CloseSkills(points);
            Note("skills " + string.Join(", ", raised));
            done();
        }

        // ── A new wizard or cleric (multiclass= only) ───────────────────

        public void ChooseSpecialization(LevelUpSession session, Action<WizardSpecialization> answer)
        {
            Note("generalist");
            answer(null);
        }

        public void ChooseFamiliar(LevelUpSession session, Action<WizardFamiliar> answer)
        {
            Note("no familiar");
            answer(null);
        }

        public void ChooseDomains(LevelUpSession session, int count, Action<IList<string>> answer)
        {
            List<string> domains = LevelUpRules.DomainChoices(session.Stats).Take(count).ToList();
            Note("domains " + string.Join(", ", domains));
            answer(domains);
        }

        // ── Spells ──────────────────────────────────────────────────────

        /// <summary>By the class's list, the highest spell level first; a level whose list is used up takes the first by name.</summary>
        public void ChooseSpells(LevelUpSession session, LevelUpSpellOffer offer, Action<IList<string>> answer)
        {
            Spells.TryGetValue(offer.ClassName, out string[][] lists);
            var picked = new List<string>();
            foreach (int level in offer.SpellLevels.Reverse())
            {
                string[] order = lists != null && level < lists.Length ? lists[level] : Array.Empty<string>();
                while (true)
                {
                    List<string> open = offer.Spells.Where(s => offer.LevelOf(s) == level && offer.CanPick(s, picked)).OrderBy(s => s.Name, StringComparer.Ordinal)
                        .Select(s => s.SpellId).ToList();
                    if (open.Count == 0)
                        break;
                    picked.Add(order.FirstOrDefault(open.Contains) ?? open[0]);
                }
            }
            Note("spells " + string.Join(", ", picked));
            answer(picked);
        }

        // ── Preparation ─────────────────────────────────────────────────

        private struct SlotEntry
        {
            public PreparedSpellEntry Entry;
            public bool Used;
            public string Key => Entry.ClassName + "|" + Entry.SlotLevel + "|" + Entry.SpellId;
        }

        private static List<SlotEntry> Prepared(SpellcastingComponent spellcasting)
            => spellcasting == null ? new List<SlotEntry>() : spellcasting.SpellSlots.Where(s => s != null && s.HasSpell)
                .Select(s => new SlotEntry
                {
                    Entry = new PreparedSpellEntry(s.PreparedSpell.SpellId, s.CasterClassName, s.Level, s.HasMetamagic ? s.AppliedMetamagic.Clone() : null),
                    Used = s.IsUsed
                }).ToList();

        /// <summary>
        /// The spells prepared before the level, what the level itself put into a slot (a wizard's new spell), then the open
        /// slots by the class's preference order. A slot spent today stays spent until the rest.
        /// Step 36 of the gameplay loop takes this out: new slots then wait for the next preparation.
        /// </summary>
        public void PrepareSpells(LevelUpSession session, Action done)
        {
            SpellcastingComponent spellcasting = session.Character.Spellcasting;
            var entries = new List<SlotEntry>(_preparedBefore);
            var unmatched = new List<SlotEntry>(_preparedBefore);
            foreach (SlotEntry now in Prepared(spellcasting))
            {
                int same = unmatched.FindIndex(e => e.Key == now.Key);
                if (same >= 0)
                    unmatched.RemoveAt(same);
                else
                    entries.Add(now);
            }
            PreparationReport report = PreparationPlan.Apply(spellcasting, entries.Select(e => e.Entry).ToList(), FillRule.FillByPreference);
            foreach (PreparationPlacement placed in report.Placed)
                placed.Slot.IsUsed = entries.First(e => e.Entry == placed.Entry).Used;
            spellcasting.SyncPreparedSpellsFromSlots();
            Note("prepared " + report.Placed.Count + ", new " + string.Join(", ", report.Filled.Select(s => s.PreparedSpell.SpellId)));
            done();
        }

        private void Note(string text) => _note?.Invoke(_who + ": " + text);
    }
}
#endif
