#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;

namespace Tests.Classes
{
/// <summary>
/// The ready-made characters of 1st level (ReadyMadeCharacters; gameplay loop step 1), each built through the game's own
/// creation setup (GameManager.SetupCreatedCharacters): exactly the feats, ranks and spells of the plan's table arrive (the
/// PHB starting packages, p.26-58), no skill point is left, every feat exists and its prerequisites hold (PHB p.87; a monk's
/// bonus feat needs none, p.41), no chosen spell is a placeholder, every slot is filled, hit points are the full first die
/// plus Constitution (PHB p.23), the attack bonus with the chosen weapon has Weapon Focus in it, 0 XP and nothing pending.
/// The 3rd-level ones stay the class files' Quick Start characters.
/// Needs Play mode (the scene GameManager). The characters are the suite's own controllers, never the party slots.
/// </summary>
public static class ReadyMadeCharactersTests
{
    private sealed class Row
    {
        public string Class, Name, Race;
        public string[] Feats;
        /// <summary>Feats the class gives by itself or without prerequisites (PHB p.41, p.48, p.57).</summary>
        public string[] ClassFeats = new string[0];
        public string[] Skills;
        public int HitPoints;
        /// <summary>The Weapon Focus weapon in the main hand, with the melee attack bonus it makes (0: no such feat).</summary>
        public string FocusWeapon;
        public int Attack;
        /// <summary>Prepared spells as "level:spell", a domain slot as "level*:spell"; null for a class that prepares none.</summary>
        public string[] Prepared;
        /// <summary>Known spells of a sorcerer or bard, or the wizard's book above 0 level.</summary>
        public string[] Known;
    }

    private static readonly Row[] Rows =
    {
        new Row { Class = "Fighter", Name = "Aldric", Race = "Dwarf", Feats = new[] { "Weapon Focus", "Power Attack" },
            Skills = new[] { "Climb", "Jump" }, HitPoints = 13, FocusWeapon = "Longsword", Attack = 5 }, // BAB 1, Str 16, focus 1
        new Row { Class = "Rogue", Name = "Lyra", Race = "Elf", Feats = new[] { "Improved Initiative" },
            Skills = new[] { "Climb", "Disable Device", "Hide", "Listen", "Move Silently", "Open Lock", "Search", "Sleight of Hand", "Spot", "Use Magic Device" },
            HitPoints = 6 },
        new Row { Class = "Cleric", Name = "Theron", Race = "Human", Feats = new[] { "Scribe Scroll", "Alertness" },
            Skills = new[] { "Spellcraft", "Concentration", "Heal" }, HitPoints = 10,
            Prepared = new[] { "0:cure_minor_wounds", "0:guidance", "0:light", "1:bless", "1:shield_of_faith", "1*:cure_light_wounds" } },
        new Row { Class = "Wizard", Name = "Elara", Race = "Elf", Feats = new[] { "Toughness" }, ClassFeats = new[] { "Scribe Scroll" },
            Skills = new[] { "Spellcraft", "Concentration", "Knowledge (Arcana)", "Decipher Script", "Knowledge (Dungeoneering)" },
            HitPoints = 4 + 3, // Toughness
            Prepared = new[] { "0:daze", "0:ray_of_frost", "0:acid_splash", "1:sleep", "1:color_spray" },
            Known = new[] { "charm_person", "summon_monster_1", "sleep", "cause_fear", "color_spray", "magic_missile" } },
        new Row { Class = "Monk", Name = "Kira", Race = "Human", Feats = new[] { "Dodge", "Mobility" },
            ClassFeats = new[] { "Stunning Fist", "Improved Unarmed Strike" },
            Skills = new[] { "Listen", "Climb", "Move Silently", "Tumble", "Jump" }, HitPoints = 9 },
        new Row { Class = "Barbarian", Name = "Grok", Race = "Half-Orc", Feats = new[] { "Weapon Focus" },
            Skills = new[] { "Climb", "Survival" }, HitPoints = 15, FocusWeapon = "Greataxe", Attack = 6 }, // BAB 1, Str 19, focus 1
        new Row { Class = "Sorcerer", Name = "Kael", Race = "Human", Feats = new[] { "Toughness", "Combat Casting" },
            Skills = new[] { "Spellcraft", "Concentration", "Knowledge (Arcana)" }, HitPoints = 5 + 3, // Toughness
            Known = new[] { "ghost_sound", "light", "daze", "ray_of_frost", "magic_missile", "sleep" } },
        new Row { Class = "Ranger", Name = "Kael", Race = "Human", Feats = new[] { "Point Blank Shot", "Precise Shot" }, ClassFeats = new[] { "Track" },
            Skills = new[] { "Climb", "Hide", "Knowledge (Nature)", "Listen", "Move Silently", "Spot", "Survival" }, HitPoints = 9 },
        new Row { Class = "Paladin", Name = "Corrin", Race = "Human", Feats = new[] { "Weapon Focus", "Improved Initiative" },
            Skills = new[] { "Heal", "Ride", "Diplomacy" }, HitPoints = 12, FocusWeapon = "Longsword", Attack = 5 }, // BAB 1, Str 16, focus 1
        new Row { Class = "Bard", Name = "Lyric", Race = "Half-Elf", Feats = new[] { "Dodge" },
            Skills = new[] { "Perform", "Spellcraft", "Use Magic Device", "Gather Information", "Listen", "Decipher Script", "Diplomacy" }, HitPoints = 7,
            Known = new[] { "ghost_sound", "light", "daze", "resistance" } },
        new Row { Class = "Druid", Name = "Ashara", Race = "Human", Feats = new[] { "Scribe Scroll", "Combat Casting" },
            Skills = new[] { "Spellcraft", "Concentration", "Survival", "Heal", "Handle Animal" }, HitPoints = 10,
            Prepared = new[] { "0:resistance", "0:resistance", "0:light", "1:entangle", "1:cure_light_wounds" } },
    };

    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("========== READY-MADE CHARACTERS TESTS (gameplay loop step 1) ==========");

        TestHelpers.EnsureCoreDatabasesInitialized();
        Assert(Rows.Select(r => r.Class).SequenceEqual(ReadyMadeCharacters.Classes.OrderBy(c => Array.FindIndex(Rows, r => r.Class == c)))
               && ReadyMadeCharacters.Classes.Length == 11, "The eleven PHB classes have a ready-made character", string.Join(", ", ReadyMadeCharacters.Classes));

        TestRecords();

        GameManager gm = GameManager.Instance;
        Assert(gm != null && gm.Grid != null, "The scene GameManager is there (Play mode)");
        if (gm != null && gm.Grid != null)
        {
            CharacterController first = gm.PC1;
            UnityEngine.UI.Image icon = gm.CombatUI != null ? gm.CombatUI.PC1Icon : null;
            Sprite sprite = icon != null ? icon.sprite : null;
            bool shown = icon != null && icon.enabled;
            foreach (Row row in Rows)
                TestBuilt(gm, row);
            Assert(gm.PC1 == first && icon != null && icon.sprite == sprite && icon.enabled == shown,
                "The first party slot and its panel's icon are as they were", icon == null ? "no icon" : "");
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

    private static void AssertEq(int got, int want, string testName) => Assert(got == want, testName, $"got {got}, expected {want}");

    private static void AssertSame(IEnumerable<string> got, IEnumerable<string> want, string testName)
    {
        string g = string.Join(", ", got.OrderBy(x => x, StringComparer.Ordinal));
        string w = string.Join(", ", want.OrderBy(x => x, StringComparer.Ordinal));
        Assert(g == w, testName, $"got [{g}], expected [{w}]");
    }

    private static void TestRecords()
    {
        Debug.Log("--- The records: 1st level beside the 3rd-level Quick Start characters ---");
        foreach (string cls in ReadyMadeCharacters.Classes)
        {
            CharacterCreationData first = ReadyMadeCharacters.Get(cls, 1);
            CharacterCreationData third = ReadyMadeCharacters.Get(cls, 3);
            Assert(first.CharacterLevel == 1 && first.TargetLevel == 1 && third.CharacterLevel == 3 && third.TargetLevel == 3,
                cls + ": levels 1 and 3", $"got {first.CharacterLevel}/{first.TargetLevel} and {third.CharacterLevel}/{third.TargetLevel}");
            Assert(first.CharacterName == third.CharacterName && first.RaceName == third.RaceName && first.Race != null && first.ClassName == cls
                   && first.STR == third.STR && first.DEX == third.DEX && first.CON == third.CON
                   && first.INT == third.INT && first.WIS == third.WIS && first.CHA == third.CHA
                   && first.ChosenAlignment == third.ChosenAlignment && first.ChosenDeityId == third.ChosenDeityId
                   && first.ChosenDomains.SequenceEqual(third.ChosenDomains) && first.SpontaneousCasting == third.SpontaneousCasting,
                cls + ": the same person at both levels");
            CharacterCreationData again = ReadyMadeCharacters.Get(cls, 1);
            Assert(again != first && again.SelectedFeats != first.SelectedFeats && again.SkillRanks != first.SkillRanks
                   && again.ChosenDomains != first.ChosenDomains && again.RangerFavoredEnemies != first.RangerFavoredEnemies,
                cls + ": every call gives a record of its own");
        }
        // A filled list would limit the orisons a cleric can prepare (SPL-533), and all of a druid's spells.
        Assert(ReadyMadeCharacters.Get("Cleric", 1).SelectedSpellIds.Count == 0 && ReadyMadeCharacters.Get("Druid", 1).SelectedSpellIds.Count == 0,
            "The cleric and the druid pick no spells at creation");
        Assert(ReadyMadeCharacters.Get("Adept", 1) == null && ReadyMadeCharacters.Get("Adept", 3) == null, "A class without a ready-made character gives null");
        bool threw = false;
        try { ReadyMadeCharacters.Get("Fighter", 2); }
        catch (ArgumentOutOfRangeException) { threw = true; }
        Assert(threw, "Level 2 throws");
    }

    private static void TestBuilt(GameManager gm, Row row)
    {
        Debug.Log($"--- {row.Class} 1, built by the creation setup ---");
        string who = row.Class + " 1";
        var go = new GameObject("ReadyMade_" + row.Class);
        try
        {
            CharacterController c = go.AddComponent<CharacterController>();
            gm.Harness_BuildCreatedCharacter(c, ReadyMadeCharacters.Get(row.Class, 1));
            CharacterStats s = c.Stats;
            Assert(s != null, who + " is built");
            if (s == null)
                return;

            Assert(s.CharacterName == row.Name && s.CharacterClass == row.Class && s.Race != null && s.Race.RaceName == row.Race,
                who + $" is {row.Name}, {row.Race}", $"got {s.CharacterName}, {(s.Race != null ? s.Race.RaceName : "no race")} {s.CharacterClass}");
            Assert(s.Level == 1 && s.GetHitDice() == 1 && s.ExperiencePoints == 0 && s.PendingLevelUps == 0,
                who + ": level 1, 1 HD, 0 XP, no pending level", $"got level {s.Level}, {s.GetHitDice()} HD, {s.ExperiencePoints} XP, {s.PendingLevelUps} pending");
            Assert(s.TotalMaxHP == row.HitPoints && s.CurrentHP == row.HitPoints,
                who + $": {row.HitPoints} hit points, the full die plus Constitution", $"got {s.CurrentHP}/{s.TotalMaxHP}");

            TestFeats(who, row, s);
            TestSkills(who, row, s);
            TestWeaponFocus(who, row, c);
            TestSpells(who, row, c);

            if (row.Class == "Ranger")
            {
                Assert(s.RangerFavoredEnemies.Enemies.Count == 1 && s.RangerFavoredEnemies.Has("Magical Beast") && s.RangerFavoredEnemies.Enemies[0].Bonus == 2,
                    who + ": favored enemy magical beast +2", s.RangerFavoredEnemies.GetSummary());
                Assert(!s.RangerCombatStyle.HasStyleSelected && !RangerRules.HasPendingChoices(s), who + ": no combat style before 2nd level, no choice open");
            }
            if (row.Class == "Cleric")
                Assert(s.DeityId == "pelor" && s.ChosenDomains.SequenceEqual(new[] { "Healing", "Good" }) && s.SpontaneousCasting == SpontaneousCastingType.Cure,
                    who + ": Pelor, Healing and Good, spontaneous cure spells", $"got {s.DeityId}, {string.Join("/", s.ChosenDomains)}, {s.SpontaneousCasting}");
        }
        finally
        {
            TestHelpers.Cleanup(go);
        }
    }

    private static void TestFeats(string who, Row row, CharacterStats s)
    {
        AssertSame(s.Feats, row.Feats.Concat(row.ClassFeats), who + ": exactly the feats of the table");
        foreach (string feat in row.Feats.Concat(row.ClassFeats))
        {
            FeatDefinition def = FeatDefinitions.GetFeat(feat);
            Assert(def != null && s.GetFeatCount(feat) == 1, who + $": {feat} is a feat of the game, taken once", $"count {s.GetFeatCount(feat)}");
            if (def != null && !row.ClassFeats.Contains(feat))
                Assert(def.MeetsPrerequisites(s), who + $": the prerequisites of {feat} hold", string.Join(", ", def.GetUnmetPrerequisites(s)));
        }
    }

    private static void TestSkills(string who, Row row, CharacterStats s)
    {
        AssertSame(s.Skills.Where(k => k.Value.Ranks != 0).Select(k => k.Key + " " + k.Value.Ranks), row.Skills.Select(k => k + " 4"),
            who + ": 4 ranks in each skill of the table and none elsewhere");
        Assert(row.Skills.All(k => s.Skills.TryGetValue(k, out Skill skill) && skill.IsClassSkill), who + ": all of them class skills");
        Assert(s.AvailableSkillPoints == 0 && s.GetClassSkillPointPool(row.Class) == 0 && s.TotalSkillPoints == 4 * row.Skills.Length,
            who + ": no skill point is left", $"got {s.AvailableSkillPoints} of {s.TotalSkillPoints}, pool {s.GetClassSkillPointPool(row.Class)}");
    }

    private static void TestWeaponFocus(string who, Row row, CharacterController c)
    {
        CharacterStats s = c.Stats;
        if (row.FocusWeapon == null)
            return;
        ItemData weapon = c.GetEquippedMainWeapon();
        AssertSame(s.GetFeatParameters("Weapon Focus"), new[] { row.FocusWeapon }, who + ": Weapon Focus names one weapon");
        Assert(weapon != null && weapon.Name == row.FocusWeapon && s.IsProficientWithWeapon(weapon), who + $": holds a {row.FocusWeapon} it is proficient with",
            weapon != null ? weapon.Name : "no weapon");
        if (weapon == null)
            return;
        AttackBonusBreakdown attack = c.BuildAttackBonus(null, weapon, false, null, false, 0, s.BaseAttackBonus, weapon.IsTwoHanded);
        AssertEq(attack.Total, row.Attack, who + $": attack bonus +{row.Attack} with it, Weapon Focus included");
    }

    private static void TestSpells(string who, Row row, CharacterController c)
    {
        SpellcastingComponent sc = c.GetComponent<SpellcastingComponent>();
        if (row.Prepared == null && row.Known == null)
        {
            Assert(sc == null || (sc.KnownSpells.Count == 0 && sc.SpellSlots.Count == 0), who + ": no spells yet");
            return;
        }
        Assert(sc != null, who + " casts spells");
        if (sc == null)
            return;

        var chosen = new List<string>();
        if (row.Prepared != null)
        {
            AssertSame(sc.SpellSlots.Select(x => x.Level + (x.IsDomainSlot ? "*:" : ":") + (x.HasSpell ? x.PreparedSpell.SpellId : "-")), row.Prepared,
                who + ": every slot holds the spell of the table");
            Assert(sc.LastPreparationReport != null && sc.LastPreparationReport.Refused.Count == 0 && sc.LastPreparationReport.OpenSlots == 0,
                who + ": nothing refused, no slot open", sc.LastPreparationReport != null ? sc.LastPreparationReport.Summary() : "no report");
            chosen.AddRange(row.Prepared.Select(p => p.Substring(p.IndexOf(':') + 1)));
        }
        if (row.Known != null)
            chosen.AddRange(row.Known);
        foreach (string id in chosen.Distinct())
        {
            SpellData spell = SpellDatabase.GetSpell(id);
            Assert(spell != null && !spell.IsPlaceholder, who + $": {id} works in the game");
        }

        if (sc.IsSpontaneousCaster)
        {
            SpontaneousCastingData data = sc.SpontaneousData;
            AssertSame(data.GetAllKnownSpellIds(), row.Known, who + ": knows exactly the spells of the table, by their own ids");
            foreach (string id in row.Known) // a caster casts any spell he knows while a slot is left (PHB p.28, p.54; SPL-578)
                Assert(sc.CanCast(SpellDatabase.GetSpell(id)), who + $": can cast {id}");
            Assert(Enumerable.Range(0, data.MaxSpellsKnownByLevel.Length).All(l => data.SpellsKnownByLevel[l].Count == Mathf.Max(0, data.MaxSpellsKnownByLevel[l])),
                who + ": as many as the class table gives at each level", string.Join(",", data.MaxSpellsKnownByLevel));
        }
        else if (row.Class == "Wizard")
        {
            IEnumerable<string> cantrips = SpellDatabase.GetSpellsForClassAtLevel("Wizard", 0).Select(x => x.SpellId);
            AssertSame(sc.KnownSpells.Select(x => x.SpellId), cantrips.Concat(row.Known), who + ": the book holds every cantrip and the table's spells");
        }
        else
        {
            int orisons = SpellDatabase.GetSpellsForClassAtLevel(row.Class, 0).Select(x => x.SpellId).Distinct().Count();
            AssertEq(sc.KnownSpells.Count(x => x.GetSpellLevelFor(row.Class) == 0), orisons, who + ": may prepare every orison of the list (SPL-533)");
        }
    }
}
}
#endif
