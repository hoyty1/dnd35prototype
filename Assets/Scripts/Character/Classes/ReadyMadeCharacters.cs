using System;
using System.Collections.Generic;
using DND35e.Identifiers;

/// <summary>
/// The ready-made characters of the eleven PHB classes by level: the 3rd-level ones of the class files
/// (<c>GetQuickStartCharacter</c>) and their 1st-level versions, the same people with the feats, skills and spells of the
/// PHB starting packages (gameplay loop step 1; PHB p.26-58). A 1st-level record copies name, race, ability scores,
/// alignment, deity and domains of the 3rd-level one. Every chosen skill has 4 ranks, as the packages assume. Where a
/// package names nothing, or something the game cannot do yet (Detect Magic, Read Magic and Silent Image are placeholders,
/// the dwarven waraxe is no item, CRE-052), the row's comment says what stands there instead.
/// Each call returns a new record that the caller owns.
/// </summary>
public static class ReadyMadeCharacters
{
    /// <summary>The ranks a starting package puts in each chosen skill, the most a 1st-level character may have (PHB p.62).</summary>
    public const int FirstLevelRanks = 4;

    /// <summary>The classes that have a ready-made character.</summary>
    public static readonly string[] Classes =
        { "Fighter", "Rogue", "Cleric", "Wizard", "Monk", "Barbarian", "Sorcerer", "Ranger", "Paladin", "Bard", "Druid" };

    /// <summary>
    /// A new creation record of the ready-made <paramref name="className"/> of <paramref name="level"/> 1 or 3, or null for
    /// a class that has none. Any other level throws: there is no such character.
    /// </summary>
    public static CharacterCreationData Get(string className, int level)
    {
        switch (level)
        {
            case 1: return FirstLevel(className);
            case 3: return ThirdLevel(className);
            default: throw new ArgumentOutOfRangeException(nameof(level), level, "Ready-made characters are of 1st or 3rd level.");
        }
    }

    /// <summary>
    /// <paramref name="name"/>, or with the next free number ("Aldric II") when somebody among <paramref name="taken"/> has
    /// it: two ready-made heroes of one class, or the sorcerer and the ranger, who are both a Kael.
    /// </summary>
    public static string FreeName(string name, IEnumerable<string> taken)
    {
        var used = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase);
        string[] numbers = { "II", "III", "IV" };
        string free = name;
        for (int i = 0; used.Contains(free); i++)
            free = name + " " + (i < numbers.Length ? numbers[i] : (i + 2).ToString());
        return free;
    }

    private static CharacterCreationData ThirdLevel(string className)
    {
        switch (className)
        {
            case "Fighter": return FighterClass.GetQuickStartCharacter();
            case "Rogue": return RogueClass.GetQuickStartCharacter();
            case "Cleric": return ClericClass.GetQuickStartCharacter();
            case "Wizard": return WizardClass.GetQuickStartCharacter();
            case "Monk": return MonkClass.GetQuickStartCharacter();
            case "Barbarian": return BarbarianClass.GetQuickStartCharacter();
            case "Sorcerer": return SorcererClass.GetQuickStartCharacter();
            case "Ranger": return RangerClass.GetQuickStartCharacter();
            case "Paladin": return PaladinClass.GetQuickStartCharacter();
            case "Bard": return BardClass.GetQuickStartCharacter();
            case "Druid": return DruidClass.GetQuickStartCharacter();
            default: return null;
        }
    }

    private static CharacterCreationData FirstLevel(string className)
    {
        CharacterCreationData person = ThirdLevel(className);
        if (person == null)
            return null;

        var data = new CharacterCreationData
        {
            CharacterName = person.CharacterName,
            RaceName = person.RaceName,
            Race = person.Race,
            ClassName = person.ClassName,
            STR = person.STR, DEX = person.DEX, CON = person.CON,
            INT = person.INT, WIS = person.WIS, CHA = person.CHA,
            ChosenAlignment = person.ChosenAlignment,
            ChosenDeityId = person.ChosenDeityId,
            ChosenDomains = new List<string>(person.ChosenDomains),
            SpontaneousCasting = person.SpontaneousCasting,
            CharacterLevel = 1,
            TargetLevel = 1
        };

        switch (className)
        {
            case "Fighter": // dwarf, PHB p.38
                data.SelectedFeats.Add("Weapon Focus");
                data.WeaponFocusChoice = "Longsword"; // the package: dwarven waraxe (CRE-052)
                data.BonusFeats.Add("Power Attack");
                Skills(data, "Climb", "Jump");
                break;

            case "Rogue": // PHB p.51
                data.SelectedFeats.Add("Improved Initiative");
                Skills(data, "Climb", "Disable Device", "Hide", "Listen", "Move Silently", "Open Lock", "Search",
                    "Sleight of Hand", "Spot", "Use Magic Device");
                break;

            case "Cleric": // PHB p.33. SelectedSpellIds stays empty: a filled list limits the orisons he can prepare (SPL-533)
                data.SelectedFeats.AddRange(new[] { "Scribe Scroll", "Alertness" });
                Skills(data, "Spellcraft", "Concentration", "Heal");
                // The package names no spells: 3 orisons, 1 + 1 (Wisdom) of 1st level, the Healing domain's Cure Light Wounds
                data.PreparedSpellSlotIds.AddRange(new[]
                {
                    SpellNames.CURE_MINOR_WOUNDS, SpellNames.GUIDANCE, "light_clr",
                    SpellNames.BLESS, SpellNames.SHIELD_OF_FAITH, SpellNames.CURE_LIGHT_WOUNDS
                });
                break;

            case "Wizard": // elf, PHB p.58
                data.SelectedFeats.Add("Toughness");
                data.BonusFeats.Add("Scribe Scroll"); // the class's own (PHB p.57)
                // The package's cross-class picks are left out for a fifth class skill, Knowledge (dungeoneering)
                Skills(data, "Spellcraft", "Concentration", "Knowledge (Arcana)", "Decipher Script", "Knowledge (Dungeoneering)");
                // The book: every cantrip, three spells, and one more for each point of the Intelligence bonus (3)
                foreach (SpellData cantrip in SpellDatabase.GetSpellsForClassAtLevel("Wizard", 0))
                    data.SelectedSpellIds.Add(cantrip.SpellId);
                data.SelectedSpellIds.AddRange(new[]
                {
                    SpellNames.CHARM_PERSON, SpellNames.SUMMON_MONSTER_1, SpellNames.SLEEP,
                    SpellNames.CAUSE_FEAR, SpellNames.COLOR_SPRAY, SpellNames.MAGIC_MISSILE
                });
                // The package prepares nothing: 3 cantrips, 1 + 1 (Intelligence) of 1st level
                data.PreparedSpellSlotIds.AddRange(new[]
                {
                    SpellNames.DAZE, SpellNames.RAY_OF_FROST, SpellNames.ACID_SPLASH,
                    SpellNames.SLEEP, SpellNames.COLOR_SPRAY
                });
                break;

            case "Monk": // PHB p.42
                data.SelectedFeats.AddRange(new[] { "Dodge", "Mobility" });
                data.BonusFeats.Add("Stunning Fist"); // the class's choice at 1st level (PHB p.41); the package names neither
                Skills(data, "Listen", "Climb", "Move Silently", "Tumble", "Jump");
                break;

            case "Barbarian": // half-orc, PHB p.26
                data.SelectedFeats.Add("Weapon Focus");
                data.WeaponFocusChoice = "Greataxe";
                Skills(data, "Climb", "Survival");
                break;

            case "Sorcerer": // human, PHB p.54
                data.SelectedFeats.AddRange(new[] { "Toughness", "Combat Casting" });
                Skills(data, "Spellcraft", "Concentration", "Knowledge (Arcana)");
                // Daze and Ray of Frost for the package's Detect Magic and Read Magic
                data.SelectedSpellIds.AddRange(new[]
                {
                    SpellNames.GHOST_SOUND, SpellNames.LIGHT, SpellNames.DAZE, SpellNames.RAY_OF_FROST,
                    SpellNames.MAGIC_MISSILE, SpellNames.SLEEP
                });
                break;

            case "Ranger": // PHB p.48. The combat style comes at 2nd level (PHB p.48)
                // The package is an elf's with one feat; the human's extra feat is the one Point Blank Shot leads to
                data.SelectedFeats.AddRange(new[] { "Point Blank Shot", "Precise Shot" });
                RangerRules.TryApplyFavoredEnemySelection(data.RangerFavoredEnemies, 1, "Magical Beast", null, out _);
                Skills(data, "Climb", "Hide", "Knowledge (Nature)", "Listen", "Move Silently", "Spot", "Survival");
                break;

            case "Paladin": // human, PHB p.45
                data.SelectedFeats.AddRange(new[] { "Weapon Focus", "Improved Initiative" });
                data.WeaponFocusChoice = "Longsword";
                Skills(data, "Heal", "Ride", "Diplomacy");
                break;

            case "Bard": // PHB p.30
                data.SelectedFeats.Add("Dodge");
                Skills(data, "Perform", "Spellcraft", "Use Magic Device", "Gather Information", "Listen", "Decipher Script",
                    "Diplomacy");
                // Daze and Resistance for the package's Detect Magic and Read Magic; no 1st-level spell before 2nd level
                data.SelectedSpellIds.AddRange(new[] { "ghost_sound_brd", "light_brd", "daze_brd", "resistance_brd" });
                break;

            case "Druid": // PHB p.37. SelectedSpellIds stays empty, as the cleric's: a filled list is all she could prepare
                // The package is a half-elf's with one feat; Combat Casting is the human's extra one
                data.SelectedFeats.AddRange(new[] { "Scribe Scroll", "Combat Casting" });
                Skills(data, "Spellcraft", "Concentration", "Survival", "Heal", "Handle Animal");
                // The package names no spells: 3 orisons, 1 + 1 (Wisdom) of 1st level
                data.PreparedSpellSlotIds.AddRange(new[]
                {
                    "resistance_drd", "resistance_drd", "light_drd",
                    "entangle_drd", "cure_light_wounds_drd"
                });
                break;
        }

        data.ComputeFinalStats();
        return data;
    }

    private static void Skills(CharacterCreationData data, params string[] skills)
    {
        foreach (string skill in skills)
            data.SkillRanks[skill] = FirstLevelRanks;
    }
}
