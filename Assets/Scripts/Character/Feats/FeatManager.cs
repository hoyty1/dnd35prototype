using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

// ============================================================================
// D&D 3.5 Feat Manager - Applies feat effects to characters
// ============================================================================

/// <summary>
/// Manages feat application and effect calculation for characters.
/// Handles passive bonuses, combat modifiers, and feat queries.
/// </summary>
public static class FeatManager
{
    /// <summary>
    /// Apply all passive feat effects to a character's stats.
    /// Call this after feats are assigned and whenever stats need recalculation.
    /// </summary>
    public static void ApplyPassiveFeats(CharacterStats stats)
    {
        FeatDefinitions.Init();
        Debug.Log($"[FeatManager] Applying passive feats for {stats.CharacterName} ({stats.Feats.Count} feats)");

        // Calculate and apply HP bonuses (Toughness)
        int hpBonus = GetTotalHPBonus(stats);
        if (hpBonus > 0)
        {
            // If character is at full health (fresh init), set CurrentHP to include feat HP bonus
            if (stats.CurrentHP == stats.MaxHP)
            {
                stats.CurrentHP = stats.TotalMaxHP;
            }
            Debug.Log($"[FeatManager] {stats.CharacterName}: +{hpBonus} HP from feats (Toughness) → TotalMaxHP={stats.TotalMaxHP}, CurrentHP={stats.CurrentHP}");
        }

        // Log save bonuses
        int fortBonus = GetFortitudeSaveBonus(stats);
        int refBonus = GetReflexSaveBonus(stats);
        int willBonus = GetWillSaveBonus(stats);
        if (fortBonus > 0) Debug.Log($"[FeatManager] {stats.CharacterName}: +{fortBonus} Fortitude saves");
        if (refBonus > 0) Debug.Log($"[FeatManager] {stats.CharacterName}: +{refBonus} Reflex saves");
        if (willBonus > 0) Debug.Log($"[FeatManager] {stats.CharacterName}: +{willBonus} Will saves");

        // Log initiative bonus
        int initBonus = GetInitiativeBonus(stats);
        if (initBonus > 0) Debug.Log($"[FeatManager] {stats.CharacterName}: +{initBonus} Initiative");

        // Apply skill bonuses
        ApplySkillFeatBonuses(stats);
    }

    // ========================================================================
    // HP BONUSES
    // ========================================================================

    /// <summary>Hit points per Toughness taken (PHB p.101).</summary>
    public const int ToughnessHitPoints = 3;

    /// <summary>Get total HP bonus from feats: Toughness +3 each time it was taken (PHB p.101; CharacterStats.GetFeatCount, CHR-008).</summary>
    public static int GetTotalHPBonus(CharacterStats stats)
    {
        return stats != null ? ToughnessHitPoints * stats.GetFeatCount("Toughness") : 0;
    }

    /// <summary>
    /// Hit points that a feat list gives: Toughness +3 for each entry (PHB p.101; the feat stacks, so a list naming it
    /// twice gives +6, CHR-008). Used for an <see cref="NPCDefinition"/>'s feats, whose hit point total counts them
    /// (CRE-041).
    /// </summary>
    public static int HitPointBonusForFeats(ICollection<string> feats)
    {
        int bonus = 0;
        if (feats == null)
            return bonus;
        foreach (string feat in feats)
        {
            if (FeatNameParser.TryParse(feat, out string name, out _) && name == "Toughness")
                bonus += ToughnessHitPoints;
        }
        return bonus;
    }

    // ========================================================================
    // SAVE BONUSES
    // ========================================================================

    /// <summary>Get total Fortitude save bonus from feats.</summary>
    public static int GetFortitudeSaveBonus(CharacterStats stats)
    {
        int bonus = 0;
        if (stats.HasFeat("Great Fortitude")) bonus += 2;
        return bonus;
    }

    /// <summary>Get total Reflex save bonus from feats.</summary>
    public static int GetReflexSaveBonus(CharacterStats stats)
    {
        int bonus = 0;
        if (stats.HasFeat("Lightning Reflexes")) bonus += 2;
        return bonus;
    }

    /// <summary>Get total Will save bonus from feats.</summary>
    public static int GetWillSaveBonus(CharacterStats stats)
    {
        int bonus = 0;
        if (stats.HasFeat("Iron Will")) bonus += 2;
        return bonus;
    }

    // ========================================================================
    // INITIATIVE BONUS
    // ========================================================================

    /// <summary>Get total initiative bonus from feats.</summary>
    public static int GetInitiativeBonus(CharacterStats stats)
    {
        int bonus = 0;
        if (stats.HasFeat("Improved Initiative")) bonus += 4;
        return bonus;
    }

    // ========================================================================
    // AC BONUSES
    // ========================================================================

    /// <summary>Get total feat AC bonus (Dodge, etc.).</summary>
    public static int GetACBonus(CharacterStats stats)
    {
        int bonus = 0;
        if (stats.HasFeat("Dodge")) bonus += 1;
        return bonus;
    }

    /// <summary>Get Two-Weapon Defense AC bonus (if dual wielding).</summary>
    public static int GetTWFDefenseACBonus(CharacterStats stats, bool isDualWielding)
    {
        if (isDualWielding && stats.HasFeat("Two-Weapon Defense"))
            return 1;
        return 0;
    }

    // ========================================================================
    // ATTACK BONUSES
    // ========================================================================

    // ----- Feats that name one weapon (combat basics step 4, CHR-008, CMB-010) -----
    // Weapon Focus, Weapon Specialization, Greater Weapon Focus, Greater Weapon Specialization and Improved Critical each
    // name one weapon each time they are taken, a natural weapon included (PHB p.94-95, p.102; MM p.304: "bite" or "claw").
    // The weapon is the feat instance's parameter (CharacterStats.AddFeat, "Weapon Focus (bite)"); Weapon Focus also keeps
    // its list in CharacterStats.WeaponFocusWeapons. A creature wields the weapon by name: the item's name or id, a natural
    // attack's name ("Bite"), or "Unarmed Strike".

    /// <summary>The five feats that name one weapon per taking (PHB p.94-95, p.102).</summary>
    public static readonly string[] WeaponChoiceFeats =
    {
        "Weapon Focus", "Weapon Specialization", "Greater Weapon Focus", "Greater Weapon Specialization", "Improved Critical"
    };

    /// <summary>
    /// Whether a weapon named by a feat (<see cref="WeaponChoiceFeats"/>, <see cref="ProficiencyChoiceFeats"/>) is the kind
    /// of weapon <paramref name="weapon"/> is: its name or id, or those of the plain item it is a copy of
    /// (<see cref="ItemData.KindId"/>: a magic, masterwork or special-material weapon is still that kind, PHB p.94, p.97,
    /// p.102), or a shield's Table 7-5 kind, wood or steel alike (<see cref="ShieldBashWeaponName"/>).
    /// </summary>
    public static bool ChoiceNamesWeapon(string choice, ItemData weapon)
    {
        if (weapon == null || string.IsNullOrWhiteSpace(choice))
            return false;
        if (WeaponNamesMatch(choice, weapon.Name) || WeaponNamesMatch(choice, weapon.Id)
            || WeaponNamesMatch(choice, weapon.KindId) || WeaponNamesMatch(choice, ShieldBashWeaponName(weapon)))
            return true;
        ItemData plain = string.IsNullOrEmpty(weapon.BaseItemId) ? null : ItemDatabase.GetItem(weapon.BaseItemId);
        return plain != null && WeaponNamesMatch(choice, plain.Name);
    }

    /// <summary>
    /// True for the feats whose prerequisite is Weapon Focus with the same weapon (Weapon Specialization, Greater Weapon
    /// Focus, Greater Weapon Specialization: PHB p.95, p.102). A bare taking of one of them (a test fixture or an older
    /// entry with no weapon) takes the Weapon Focus weapons, the weapon its prerequisite names.
    /// </summary>
    public static bool DependsOnWeaponFocusWeapon(string featName)
        => featName == "Weapon Specialization" || featName == "Greater Weapon Focus" || featName == "Greater Weapon Specialization";

    /// <summary>
    /// The weapons <paramref name="featName"/> names for this creature (empty when it lacks the feat): its instances'
    /// parameters (Weapon Focus: also <see cref="CharacterStats.WeaponFocusWeapons"/>); for a bare Weapon Specialization,
    /// Greater Weapon Focus or Greater Weapon Specialization, the Weapon Focus weapons (<see cref="DependsOnWeaponFocusWeapon"/>).
    /// A bare Improved Critical names no weapon and doubles nothing (PHB p.95). Delegated RAW reading 2026-12-19
    /// (docs/systems/RULES_COVERAGE.md 4.1): the books never give a weapon feat with no weapon.
    /// </summary>
    public static List<string> GetWeaponChoices(CharacterStats stats, string featName)
    {
        if (stats == null || string.IsNullOrEmpty(featName) || !stats.HasFeat(featName))
            return new List<string>();
        List<string> choices = stats.GetFeatParameters(featName);
        if (choices.Count == 0 && DependsOnWeaponFocusWeapon(featName))
            choices = stats.GetFeatParameters("Weapon Focus");
        return choices;
    }

    /// <summary>Whether <paramref name="featName"/> (one of <see cref="WeaponChoiceFeats"/>) names the weapon <paramref name="weaponName"/>.</summary>
    public static bool HasWeaponFeatFor(CharacterStats stats, string featName, string weaponName)
    {
        if (string.IsNullOrWhiteSpace(weaponName))
            return false;
        List<string> choices = GetWeaponChoices(stats, featName);
        for (int i = 0; i < choices.Count; i++)
        {
            if (WeaponNamesMatch(choices[i], weaponName))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Whether <paramref name="featName"/> (one of <see cref="WeaponChoiceFeats"/>) names the kind of weapon
    /// <paramref name="weapon"/> is (null: an unarmed strike; <see cref="ChoiceNamesWeapon"/>).
    /// </summary>
    public static bool HasWeaponFeatFor(CharacterStats stats, string featName, ItemData weapon)
    {
        if (weapon == null)
            return HasWeaponFeatFor(stats, featName, "Unarmed Strike");
        return GetWeaponChoices(stats, featName).Exists(choice => ChoiceNamesWeapon(choice, weapon));
    }

    /// <summary>
    /// Get attack bonus from Weapon Focus and Greater Weapon Focus for a specific weapon (+1 each, PHB p.95, p.102): each
    /// feat applies only with the weapon it names.
    /// </summary>
    public static int GetWeaponFocusBonus(CharacterStats stats, string weaponName)
    {
        int bonus = 0;
        if (HasWeaponFeatFor(stats, "Weapon Focus", weaponName)) bonus += 1;
        if (HasWeaponFeatFor(stats, "Greater Weapon Focus", weaponName)) bonus += 1;
        return bonus;
    }

    /// <summary>
    /// Get damage bonus from Weapon Specialization and Greater Weapon Specialization (+2 each, PHB p.95, p.102): each feat
    /// applies only with the weapon it names.
    /// </summary>
    public static int GetWeaponSpecializationBonus(CharacterStats stats, string weaponName)
    {
        int bonus = 0;
        if (HasWeaponFeatFor(stats, "Weapon Specialization", weaponName)) bonus += 2;
        if (HasWeaponFeatFor(stats, "Greater Weapon Specialization", weaponName)) bonus += 2;
        return bonus;
    }

    /// <summary>
    /// Check if a weapon name matches ANY of the character's Weapon Focus choices.
    /// D&D 3.5e: Weapon Focus can be taken multiple times for different weapons.
    /// </summary>
    public static bool IsWeaponFocusMatch(CharacterStats stats, string weaponName)
        => HasWeaponFeatFor(stats, "Weapon Focus", weaponName);

    /// <summary>
    /// The weapons a creature may name when it takes <paramref name="featName"/> (one of <see cref="WeaponChoiceFeats"/>),
    /// for the creation and level-up feat picker (combat basics step 4, CHR-008), sorted with the unarmed strike first:
    /// <list type="bullet">
    /// <item>Weapon Focus and Improved Critical: a weapon it is proficient with, the unarmed strike or one of its natural
    /// attacks (PHB p.95, p.102; MM p.304);</item>
    /// <item>Weapon Specialization and Greater Weapon Focus: a weapon it has Weapon Focus with (PHB p.95, p.102);</item>
    /// <item>Greater Weapon Specialization: a weapon it has Greater Weapon Focus and Weapon Specialization with (PHB p.95).</item>
    /// </list>
    /// A weapon the feat already names, on the creature or among <paramref name="sessionChoices"/> (feat name to the weapons
    /// picked for it in this picker session, not yet on the creature), is left out; a session pick of Weapon Focus counts as
    /// the creature's for the feats that need it. Grapple and ray are not offered (CHR-174).
    /// </summary>
    public static List<string> GetWeaponChoiceOptions(CharacterStats stats, string featName,
        IDictionary<string, List<string>> sessionChoices = null)
    {
        var options = new List<string>();
        if (stats == null || string.IsNullOrEmpty(featName))
            return options;

        System.Func<string, List<string>> held = name =>
        {
            var list = stats.HasFeat(name) ? GetWeaponChoices(stats, name) : new List<string>();
            if (sessionChoices != null && sessionChoices.TryGetValue(name, out List<string> picked) && picked != null)
                list.AddRange(picked);
            return list;
        };
        System.Func<List<string>, string, bool> names = (list, weapon) => list.Exists(w => WeaponNamesMatch(w, weapon));

        var candidates = new List<string>();
        switch (featName)
        {
            case "Weapon Focus":
            case "Improved Critical":
                candidates.Add("Unarmed Strike");
                foreach (NaturalAttackDefinition natural in stats.GetValidNaturalAttacks())
                {
                    if (natural != null && !string.IsNullOrWhiteSpace(natural.Name))
                        candidates.Add(natural.Name.Trim());
                }
                ItemDatabase.Init();
                foreach (ItemData item in ItemDatabase.AllItems)
                {
                    // Proficient already, or through a Martial or Exotic Weapon Proficiency picked in this session (a
                    // feat gained at the same level meets another's prerequisite, PHB p.87; combat basics step 5).
                    if (item != null && item.Type == ItemType.Weapon
                        && (stats.IsProficientWithWeapon(item) || SessionNamesProficiency(sessionChoices, item)))
                        candidates.Add(item.Name);
                }
                break;
            case "Weapon Specialization":
            case "Greater Weapon Focus":
                candidates.AddRange(held("Weapon Focus"));
                break;
            case "Greater Weapon Specialization":
            {
                List<string> gwf = held("Greater Weapon Focus");
                List<string> ws = held("Weapon Specialization");
                foreach (string w in gwf)
                {
                    if (names(ws, w))
                        candidates.Add(w);
                }
                break;
            }
            default:
                return options;
        }

        List<string> taken = held(featName);
        foreach (string candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate) || names(taken, candidate) || names(options, candidate))
                continue;
            options.Add(candidate);
        }

        options.Sort((a, b) =>
        {
            if (a == "Unarmed Strike") return -1;
            if (b == "Unarmed Strike") return 1;
            return string.Compare(a, b, System.StringComparison.OrdinalIgnoreCase);
        });
        return options;
    }

    // ----- Proficiency feats (combat basics step 5, CHR-022; PHB p.89-102) -----

    /// <summary>Martial and Exotic Weapon Proficiency: one weapon of that kind per taking (PHB p.94, p.97).</summary>
    public static readonly string[] ProficiencyChoiceFeats =
    {
        FeatDefinitions.MartialWeaponProficiency, FeatDefinitions.ExoticWeaponProficiency
    };

    /// <summary>
    /// Whether a weapon picked for Martial or Exotic Weapon Proficiency in this picker session (<paramref name="sessionChoices"/>,
    /// not yet on the creature) names <paramref name="weapon"/>, so Weapon Focus and Improved Critical may name it in the
    /// same session (PHB p.87: a feat gained at the same level counts as a prerequisite).
    /// </summary>
    private static bool SessionNamesProficiency(IDictionary<string, List<string>> sessionChoices, ItemData weapon)
    {
        if (sessionChoices == null || weapon == null)
            return false;
        for (int f = 0; f < ProficiencyChoiceFeats.Length; f++)
        {
            if (!sessionChoices.TryGetValue(ProficiencyChoiceFeats[f], out List<string> picked) || picked == null)
                continue;
            for (int i = 0; i < picked.Count; i++)
            {
                if (ChoiceNamesWeapon(picked[i], weapon))
                    return true;
            }
        }
        return false;
    }

    /// <summary>
    /// The weapons a creature may name when it takes Martial or Exotic Weapon Proficiency, for the picker: each weapon of
    /// that kind (PHB Table 7-5) it is not yet proficient with, a weapon picked in this session excluded; a dwarf's or
    /// gnome's familiarity weapon counts as martial (PHB p.15, p.17), and Martial Weapon Proficiency also offers the shield
    /// kinds whose bash it lacks (<see cref="ShieldBashWeaponName"/>). Exotic Weapon Proficiency with a bastard sword or a
    /// dwarven waraxe needs Str 13 (PHB p.94); neither weapon is in ItemDatabase yet (ITM-125). Sorted by name.
    /// </summary>
    public static List<string> GetProficiencyChoiceOptions(CharacterStats stats, string featName,
        IDictionary<string, List<string>> sessionChoices = null)
    {
        var options = new List<string>();
        if (stats == null || System.Array.IndexOf(ProficiencyChoiceFeats, featName) < 0)
            return options;

        bool exotic = featName == FeatDefinitions.ExoticWeaponProficiency;
        List<string> picked = null;
        if (sessionChoices != null)
            sessionChoices.TryGetValue(featName, out picked);

        ItemDatabase.Init();
        foreach (ItemData item in ItemDatabase.AllItems)
        {
            if (item == null || item.Type != ItemType.Weapon || string.IsNullOrWhiteSpace(item.Name))
                continue;
            if (item.IsMasterwork || item.Enchantment != null || item.IsSpecificItem)
                continue; // the base weapon names the type; a masterwork or magic copy is the same weapon (PHB p.94, p.97)
            bool familiar = stats.OwnRace != null && stats.OwnRace.WeaponFamiliarity != null
                && stats.OwnRace.WeaponFamiliarity.Contains(item.KindId);
            bool kind = exotic
                ? item.Proficiency == WeaponProficiency.Exotic && !familiar
                : item.Proficiency == WeaponProficiency.Martial || (item.Proficiency == WeaponProficiency.Exotic && familiar);
            if (!kind || stats.IsProficientWithWeapon(item))
                continue;
            if (exotic && stats.STR < 13 && NeedsStrength13ForExoticProficiency(item))
                continue;
            if ((picked != null && picked.Exists(p => WeaponNamesMatch(p, item.Name)))
                || options.Exists(o => WeaponNamesMatch(o, item.Name)))
                continue;
            options.Add(item.Name);
        }

        // A shield bash is a martial weapon (PHB Table 7-5: light and heavy shields and their spiked versions), so a
        // shield-proficient cleric or druid may take Martial Weapon Proficiency with its shield. The option names the kind
        // the table lists ("Light Shield"), wood or steel alike (ShieldBashWeaponName).
        if (!exotic)
        {
            foreach (ItemData item in ItemDatabase.AllItems)
            {
                string kindName = ShieldBashWeaponName(item);
                if (kindName == null || item.IsMasterwork || item.Enchantment != null || item.IsSpecificItem)
                    continue;
                if (stats.IsProficientWithWeapon(item))
                    continue;
                if ((picked != null && picked.Exists(p => WeaponNamesMatch(p, kindName)))
                    || options.Exists(o => WeaponNamesMatch(o, kindName)))
                    continue;
                options.Add(kindName);
            }
        }
        options.Sort(System.StringComparer.OrdinalIgnoreCase);
        return options;
    }

    /// <summary>
    /// The martial weapon a shield is when it bashes, by PHB Table 7-5's rows: "Light Shield", "Heavy Shield", "Light
    /// Spiked Shield" or "Heavy Spiked Shield", wood or steel alike, so "Martial Weapon Proficiency (light shield)" covers
    /// every light shield's bash. Null for an item that is not a shield with a bash (a buckler, a tower shield) (combat
    /// basics step 5, CHR-022).
    /// </summary>
    public static string ShieldBashWeaponName(ItemData item)
    {
        if (item == null || item.Type != ItemType.Shield || item.DamageDice <= 0 || item.DamageCount <= 0)
            return null;
        string text = ((item.Id ?? string.Empty) + " " + (item.Name ?? string.Empty)).ToLowerInvariant();
        bool light = item.WeaponSize == WeaponSizeCategory.Light || item.IsLightWeapon;
        return (light ? "Light" : "Heavy") + (text.Contains("spiked") ? " Spiked Shield" : " Shield");
    }

    /// <summary>The bastard sword and the dwarven waraxe: Exotic Weapon Proficiency with them needs Str 13 (PHB p.94).</summary>
    public static bool NeedsStrength13ForExoticProficiency(ItemData weapon)
    {
        if (weapon == null)
            return false;
        string text = ((weapon.Id ?? string.Empty) + " " + (weapon.Name ?? string.Empty)).ToLowerInvariant().Replace('_', ' ');
        return text.Contains("bastard") || text.Contains("waraxe");
    }

    /// <summary>
    /// Whether the creature already has what a proficiency feat gives (PHB p.89-101 Special lines: a class that has it
    /// "need not select it"; PHB p.89: a feat taken twice is the same as once): Simple Weapon Proficiency, Armor
    /// Proficiency (light, medium, heavy), Shield Proficiency and Tower Shield Proficiency, from any source, and Martial
    /// Weapon Proficiency when the creature has every martial weapon (a fighter: no weapon is left to name). The creation
    /// and level-up picker shows such a feat as held (combat basics step 5, CHR-022).
    /// </summary>
    public static bool AlreadyHasProficiencyOf(CharacterStats stats, string featName)
    {
        if (stats == null || string.IsNullOrEmpty(featName))
            return false;
        switch (featName)
        {
            case FeatDefinitions.MartialWeaponProficiency: return stats.HasMartialWeaponProficiency();
            case FeatDefinitions.SimpleWeaponProficiency: return stats.HasSimpleWeaponProficiency();
            case FeatDefinitions.ArmorProficiencyLight: return stats.HasLightArmorProficiency();
            case FeatDefinitions.ArmorProficiencyMedium: return stats.HasMediumArmorProficiency();
            case FeatDefinitions.ArmorProficiencyHeavy: return stats.HasHeavyArmorProficiency();
            case FeatDefinitions.ShieldProficiency: return stats.HasShieldProficiency();
            case FeatDefinitions.TowerShieldProficiency: return stats.HasTowerShieldProficiency();
            default: return false;
        }
    }

    /// <summary>Spell Focus and Greater Spell Focus name a school of magic per taking (PHB p.94, p.100).</summary>
    public static bool IsSchoolChoiceFeat(string featName)
        => featName == "Spell Focus" || featName == "Greater Spell Focus";

    /// <summary>
    /// Whether the feat names a choice at each taking, so the creation and level-up picker asks for it: a weapon
    /// (<see cref="WeaponChoiceFeats"/>, and Martial and Exotic Weapon Proficiency, <see cref="ProficiencyChoiceFeats"/>), a
    /// skill (Skill Focus, PHB p.100) or a school (<see cref="IsSchoolChoiceFeat"/>).
    /// The picker's output ("Spell Focus (Evocation)") is the stat-block form an NPC entry uses, so PCs and NPCs feed the
    /// same <see cref="CharacterStats.AddFeat"/> and the same rules (combat basics step 4, CHR-008).
    /// </summary>
    public static bool RequiresFeatChoice(FeatDefinition feat)
        => feat != null
           && ((feat.Benefit != null && (feat.Benefit.RequiresWeaponChoice || feat.Benefit.RequiresSkillChoice))
               || IsSchoolChoiceFeat(feat.FeatName));

    /// <summary>
    /// The choices a creature may name when it takes <paramref name="featName"/>, for the picker
    /// (<see cref="RequiresFeatChoice"/>): the weapon feats' lists (<see cref="GetWeaponChoiceOptions"/>); Martial and Exotic
    /// Weapon Proficiency, a weapon of that kind not yet held (<see cref="GetProficiencyChoiceOptions"/>); Skill Focus, any
    /// skill (PHB p.100); Spell Focus, any school of magic, universal excepted (universal spells belong to no school, PHB
    /// p.172); Greater Spell Focus, a school it has Spell Focus in (PHB p.94). A choice the feat already names, on the
    /// creature or among <paramref name="sessionChoices"/>, is left out; a session pick of Spell Focus counts for Greater
    /// Spell Focus. Empty for a feat that names no choice.
    /// </summary>
    public static List<string> GetFeatChoiceOptions(CharacterStats stats, string featName,
        IDictionary<string, List<string>> sessionChoices = null)
    {
        if (System.Array.IndexOf(WeaponChoiceFeats, featName) >= 0)
            return GetWeaponChoiceOptions(stats, featName, sessionChoices);
        if (System.Array.IndexOf(ProficiencyChoiceFeats, featName) >= 0)
            return GetProficiencyChoiceOptions(stats, featName, sessionChoices);

        var options = new List<string>();
        if (stats == null || string.IsNullOrEmpty(featName))
            return options;

        System.Func<string, List<string>> held = name =>
        {
            var list = stats.HasFeat(name) ? stats.GetFeatParameters(name) : new List<string>();
            string chosen = name == "Skill Focus" ? stats.SkillFocusChoice
                : name == "Spell Focus" ? stats.SpellFocusSchool
                : name == "Greater Spell Focus" ? stats.GreaterSpellFocusSchool : null;
            if (stats.HasFeat(name) && !string.IsNullOrWhiteSpace(chosen))
                list.Add(chosen);
            if (sessionChoices != null && sessionChoices.TryGetValue(name, out List<string> picked) && picked != null)
                list.AddRange(picked);
            return list;
        };

        var candidates = new List<string>();
        switch (featName)
        {
            case "Skill Focus":
                foreach (var skill in ClassSkillDefinitions.AllSkills)
                    candidates.Add(skill.name);
                break;
            case "Spell Focus":
                foreach (SpellSchool school in System.Enum.GetValues(typeof(SpellSchool)))
                {
                    if (school != SpellSchool.None && school != SpellSchool.Universal)
                        candidates.Add(school.ToString());
                }
                break;
            case "Greater Spell Focus":
                foreach (string school in held("Spell Focus"))
                {
                    SpellSchool parsed = SpellSchoolUtils.Parse(school);
                    if (parsed != SpellSchool.None && parsed != SpellSchool.Universal)
                        candidates.Add(parsed.ToString());
                }
                break;
            default:
                return options;
        }

        List<string> taken = held(featName);
        bool isSchool = IsSchoolChoiceFeat(featName);
        System.Func<string, string, bool> same = (a, b) => isSchool
            ? SameSpellSchool(a, b)
            : string.Equals(a?.Trim(), b?.Trim(), System.StringComparison.OrdinalIgnoreCase);
        foreach (string candidate in candidates)
        {
            if (taken.Exists(t => same(t, candidate)) || options.Exists(o => same(o, candidate)))
                continue;
            options.Add(candidate);
        }
        options.Sort(System.StringComparer.OrdinalIgnoreCase);
        return options;
    }

    /// <summary>
    /// Whether a feat's weapon <paramref name="choice"/> names the weapon <paramref name="weaponName"/>, case-insensitive:
    /// after stripping enhancement notation ("+1 Longsword"), a composite rating ("Composite Longbow (+2)"), a "Masterwork "
    /// prefix and an id's underscores ("dwarven_waraxe"); a natural attack's own parenthetical ("Bite (lion)") and a plural
    /// ("Claws", "Tentacles") still match. A composite longbow counts as a longbow and a composite shortbow as a shortbow,
    /// both ways (PHB p.119, p.121). The rest is a delegated RAW reading of 2026-12-19 (docs/systems/RULES_COVERAGE.md 4.1):
    /// the books do not say how a name is matched. With an item at hand use <see cref="ChoiceNamesWeapon"/>.
    /// </summary>
    public static bool WeaponNamesMatch(string choice, string weaponName)
    {
        string a = NormalizeWeaponName(choice);
        string b = NormalizeWeaponName(weaponName);
        if (a.Length == 0 || b.Length == 0)
            return false;
        if (string.Equals(a, b, System.StringComparison.OrdinalIgnoreCase))
            return true;

        string bBase = StripTrailingParenthetical(b);
        if (!string.Equals(bBase, b, System.StringComparison.Ordinal) && string.Equals(a, bBase, System.StringComparison.OrdinalIgnoreCase))
            return true;

        return string.Equals(a + "s", bBase, System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(a, bBase + "s", System.StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Normalize a weapon name for matching purposes.
    /// Strips enhancement notation like "+1 Longsword" → "Longsword",
    /// a "Masterwork " prefix and an item id's underscores, and gives a composite bow of any rating
    /// ("Composite Longbow (+2)", "composite_longbow_2") its plain bow's name, "Longbow" (PHB p.119, p.121).
    /// </summary>
    private static string NormalizeWeaponName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "";

        // Strip leading enhancement bonus: "+1 Longsword" → "Longsword"
        string result = ItemData.StripEnhancementNotation(name).Trim().Replace('_', ' ');

        // Strip trailing composite rating: "Composite Longbow (+2)" → "Composite Longbow"
        int parenIdx = result.IndexOf(" (+");
        if (parenIdx > 0)
            result = result.Substring(0, parenIdx).Trim();

        if (result.StartsWith("Masterwork ", System.StringComparison.OrdinalIgnoreCase))
            result = result.Substring("Masterwork ".Length).Trim();

        if (result.StartsWith("Composite ", System.StringComparison.OrdinalIgnoreCase))
        {
            string bow = result.Substring("Composite ".Length).TrimEnd(' ', '0', '1', '2', '3', '4', '5', '6', '7', '8', '9').Trim();
            if (string.Equals(bow, "Longbow", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(bow, "Shortbow", System.StringComparison.OrdinalIgnoreCase))
                return bow;
        }

        return result;
    }

    private static string StripTrailingParenthetical(string name)
    {
        int open = name.LastIndexOf(" (", System.StringComparison.Ordinal);
        return open > 0 && name.EndsWith(")", System.StringComparison.Ordinal) ? name.Substring(0, open).Trim() : name;
    }

    /// <summary>
    /// Get Weapon Focus attack bonus for a specific weapon item (null: an unarmed strike).
    /// This is the preferred overload when you have the actual weapon ItemData.
    /// </summary>
    public static int GetWeaponFocusBonus(CharacterStats stats, ItemData weapon)
    {
        int bonus = 0;
        if (HasWeaponFeatFor(stats, "Weapon Focus", weapon)) bonus += 1;
        if (HasWeaponFeatFor(stats, "Greater Weapon Focus", weapon)) bonus += 1;
        return bonus;
    }

    /// <summary>
    /// Get Weapon Specialization damage bonus for a specific weapon item (null: an unarmed strike).
    /// This is the preferred overload when you have the actual weapon ItemData.
    /// </summary>
    public static int GetWeaponSpecializationBonus(CharacterStats stats, ItemData weapon)
    {
        int bonus = 0;
        if (HasWeaponFeatFor(stats, "Weapon Specialization", weapon)) bonus += 2;
        if (HasWeaponFeatFor(stats, "Greater Weapon Specialization", weapon)) bonus += 2;
        return bonus;
    }

    /// <summary>
    /// Check if Weapon Finesse should apply (use DEX instead of STR for attack).
    /// Applies to light weapons, rapier, whip, spiked chain.
    /// </summary>
    public static bool ShouldUseWeaponFinesse(CharacterStats stats, ItemData weapon)
    {
        if (!stats.HasFeat("Weapon Finesse")) return false;
        if (weapon == null) return true; // Unarmed counts as light
        return weapon.IsLightWeapon || weapon.Name.ToLower().Contains(ItemIDs.RAPIER);
    }

    /// <summary>
    /// Get the attack modifier accounting for Weapon Finesse.
    /// Returns DEX mod if Weapon Finesse applies, otherwise STR mod.
    /// </summary>
    public static int GetMeleeAttackAbilityMod(CharacterStats stats, ItemData weapon)
    {
        if (ShouldUseWeaponFinesse(stats, weapon))
            return stats.DEXMod;
        return stats.STRMod;
    }

    // ========================================================================
    // COMBAT EXPERTISE (Active feat - like Power Attack but for AC)
    // ========================================================================

    /// <summary>
    /// Get max Combat Expertise value (up to 5 or BAB, whichever is lower).
    /// </summary>
    public static int GetMaxCombatExpertise(CharacterStats stats)
    {
        if (!stats.HasFeat("Combat Expertise")) return 0;
        return Mathf.Min(5, stats.BaseAttackBonus);
    }

    // ========================================================================
    // TWO-WEAPON FIGHTING PENALTIES
    // ========================================================================

    /// <summary>
    /// Get TWF penalties adjusted for TWF feats.
    /// Without feat: -6/-10 (normal) or -4/-8 (light off-hand)
    /// With TWF feat: -4/-4 (normal) or -2/-2 (light off-hand)
    /// </summary>
    public static (int mainPenalty, int offPenalty) GetTWFPenalties(CharacterStats stats, bool lightOffHand)
    {
        if (stats.HasFeat("Two-Weapon Fighting"))
        {
            // TWF feat: -2/-2 with light off-hand, -4/-4 without
            return lightOffHand ? (-2, -2) : (-4, -4);
        }
        else
        {
            // No TWF feat: -4/-8 with light off-hand, -6/-10 without
            return lightOffHand ? (-4, -8) : (-6, -10);
        }
    }

    /// <summary>
    /// Get the number of off-hand attacks for TWF.
    /// Base: 1. Improved TWF: 2. Greater TWF: 3.
    /// </summary>
    public static int GetOffHandAttackCount(CharacterStats stats)
    {
        int count = 1;
        if (stats.HasFeat("Improved Two-Weapon Fighting")) count++;
        if (stats.HasFeat("Greater Two-Weapon Fighting")) count++;
        return count;
    }

    // ========================================================================
    // THREAT RANGE (Improved Critical)
    // ========================================================================

    /// <summary>
    /// The threat range of an attack with <paramref name="weaponName"/> after Improved Critical (PHB p.95; combat basics
    /// step 4, CMB-010): the feat applies only with the weapon it names, and doubles that weapon's base threat range
    /// (19-20 becomes 17-20; 20 becomes 19-20). It does not stack with any other effect that expands the threat range
    /// (keen, Keen Edge): <paramref name="threatMin"/> is the range with those effects, <paramref name="unexpandedThreatMin"/>
    /// the weapon's own range before them (0: the same as <paramref name="threatMin"/>), and the wider of the two ranges
    /// wins, so a keen longsword with Improved Critical stays 17-20 (delegated RAW reading 2026-12-19, RULES_COVERAGE 4.1).
    /// </summary>
    public static int GetAdjustedCritThreatMin(CharacterStats stats, int threatMin, string weaponName, int unexpandedThreatMin = 0)
    {
        return HasWeaponFeatFor(stats, "Improved Critical", weaponName)
            ? ImprovedCriticalThreatMin(threatMin, unexpandedThreatMin)
            : threatMin;
    }

    /// <summary>As above, for an attack with the item <paramref name="weapon"/> (null: an unarmed strike).</summary>
    public static int GetAdjustedCritThreatMin(CharacterStats stats, int threatMin, ItemData weapon, int unexpandedThreatMin = 0)
    {
        return HasWeaponFeatFor(stats, "Improved Critical", weapon)
            ? ImprovedCriticalThreatMin(threatMin, unexpandedThreatMin)
            : threatMin;
    }

    private static int ImprovedCriticalThreatMin(int threatMin, int unexpandedThreatMin)
    {
        int baseMin = unexpandedThreatMin > 0 ? unexpandedThreatMin : threatMin;
        return Mathf.Min(threatMin, DoubleThreatRange(baseMin));
    }

    /// <summary>The threat minimum of a doubled threat range: 21 - 2 x (21 - min), never below 2 (PHB p.95, p.224).</summary>
    public static int DoubleThreatRange(int threatMin)
    {
        int threatRange = 21 - Mathf.Clamp(threatMin, 2, 20); // e.g., 19-20 = 2, 20 = 1
        return Mathf.Max(2, 21 - threatRange * 2);
    }

    /// <summary>The threat minimum before a doubling: undoes <see cref="DoubleThreatRange"/> (a keen weapon's own range).</summary>
    public static int HalveThreatRange(int threatMin)
    {
        int threatRange = 21 - Mathf.Clamp(threatMin, 2, 20);
        return 21 - Mathf.Max(1, threatRange / 2);
    }

    // ========================================================================
    // SKILL BONUSES
    // ========================================================================

    /// <summary>
    /// Apply all feat-based skill bonuses to a character's skills.
    /// Called during passive feat application.
    /// </summary>
    public static void ApplySkillFeatBonuses(CharacterStats stats)
    {
        if (stats.Skills == null || stats.Skills.Count == 0) return;

        var bonuses = GetAllSkillBonuses(stats);
        foreach (var kvp in bonuses)
        {
            if (stats.Skills.ContainsKey(kvp.Key))
            {
                Debug.Log($"[FeatManager] {stats.CharacterName}: +{kvp.Value} feat bonus to {kvp.Key}");
            }
        }
    }

    /// <summary>
    /// Get all skill bonuses from feats, keyed by skill name.
    /// </summary>
    public static Dictionary<string, int> GetAllSkillBonuses(CharacterStats stats)
    {
        var bonuses = new Dictionary<string, int>();
        FeatDefinitions.Init();

        foreach (string featName in stats.Feats)
        {
            var featDef = FeatDefinitions.GetFeat(featName);
            if (featDef == null) continue;

            foreach (var kvp in featDef.Benefit.SkillBonuses)
            {
                if (!bonuses.ContainsKey(kvp.Key))
                    bonuses[kvp.Key] = 0;
                bonuses[kvp.Key] += kvp.Value;
            }
        }

        // Skill Focus: +3 to each skill it was taken for (PHB p.100): the instances' skills ("Skill Focus (Hide)",
        // CHR-008) and the creation choice SkillFocusChoice, each once.
        if (stats.HasFeat("Skill Focus"))
        {
            List<string> skills = stats.GetFeatParameters("Skill Focus");
            if (!string.IsNullOrWhiteSpace(stats.SkillFocusChoice)
                && !skills.Exists(s => string.Equals(s, stats.SkillFocusChoice, System.StringComparison.OrdinalIgnoreCase)))
                skills.Add(stats.SkillFocusChoice);
            foreach (string skill in skills)
            {
                if (!bonuses.ContainsKey(skill))
                    bonuses[skill] = 0;
                bonuses[skill] += 3;
            }
        }

        return bonuses;
    }

    /// <summary>
    /// Get total feat bonus for a specific skill.
    /// </summary>
    public static int GetSkillFeatBonus(CharacterStats stats, string skillName)
    {
        var bonuses = GetAllSkillBonuses(stats);
        return bonuses.ContainsKey(skillName) ? bonuses[skillName] : 0;
    }

    // ========================================================================
    // COMBAT QUERIES
    // ========================================================================

    /// <summary>Does this character have Cleave?</summary>
    public static bool HasCleave(CharacterStats stats) => stats.HasFeat("Cleave");

    /// <summary>Does this character have Great Cleave (unlimited)?</summary>
    public static bool HasGreatCleave(CharacterStats stats) => stats.HasFeat("Great Cleave");

    /// <summary>Does this character have Precise Shot (no penalty shooting into melee)?</summary>
    public static bool HasPreciseShot(CharacterStats stats) => stats.HasFeat("Precise Shot");

    /// <summary>Does this character have Blind-Fight? Whether it helps against one foe is BlindFightRules.Helps.</summary>
    public static bool HasBlindFight(CharacterStats stats) => stats.HasFeat("Blind-Fight");

    /// <summary>Does this character have Combat Reflexes (extra AoOs)?</summary>
    public static bool HasCombatReflexes(CharacterStats stats) => stats.HasFeat("Combat Reflexes");

    /// <summary>
    /// Get the max AoOs per round (1 normally, 1+DEX mod with Combat Reflexes, PHB p.92). The cap is cached at the turn
    /// start, so it reads the Dexterity modifier without the helpless Dexterity 0 (CharacterStats.DEXModIgnoringHelpless):
    /// a creature that wakes before its next turn keeps its full cap.
    /// </summary>
    public static int GetMaxAoOPerRound(CharacterStats stats)
    {
        if (stats.HasFeat("Combat Reflexes"))
            return 1 + Mathf.Max(0, stats.DEXModIgnoringHelpless);
        return 1;
    }

    /// <summary>Does this character have Spring Attack?</summary>
    public static bool HasSpringAttack(CharacterStats stats) => stats.HasFeat("Spring Attack");

    /// <summary>Does this character have Shot on the Run?</summary>
    public static bool HasShotOnTheRun(CharacterStats stats) => stats.HasFeat("Shot on the Run");

    /// <summary>Does this character have Quick Draw?</summary>
    public static bool HasQuickDraw(CharacterStats stats) => stats.HasFeat("Quick Draw");

    /// <summary>Does this character keep shield AC while performing a shield bash?</summary>
    public static bool HasImprovedShieldBash(CharacterStats stats) => stats != null && stats.HasFeat("Improved Shield Bash");

    /// <summary>Does this character have Improved Unarmed Strike (lethal unarmed by default)?</summary>
    public static bool HasImprovedUnarmedStrike(CharacterStats stats) => stats != null && stats.HasFeat("Improved Unarmed Strike");

    // ========================================================================
    // SPELL FOCUS / SPELL PENETRATION
    // ========================================================================

    /// <summary>
    /// Returns the total Spell Focus DC bonus for a given spell school.
    /// Spell Focus = +1, Greater Spell Focus = +1 (stacking to +2 total; PHB p.94, p.100).
    /// Schools are compared by <see cref="SpellSchoolUtils.Parse"/>, so a school string with a subschool or
    /// descriptor ("Evocation [Fire]") still matches its school (part of SPL-009).
    /// </summary>
    public static int GetSpellFocusDCBonus(CharacterStats stats, string spellSchool)
    {
        if (stats == null || string.IsNullOrEmpty(spellSchool))
            return 0;

        int bonus = 0;
        if (HasSpellFocusFor(stats, "Spell Focus", stats.SpellFocusSchool, spellSchool))
            bonus += 1;

        if (HasSpellFocusFor(stats, "Greater Spell Focus", stats.GreaterSpellFocusSchool, spellSchool))
            bonus += 1;

        return bonus;
    }

    /// <summary>
    /// Whether <paramref name="featName"/> names <paramref name="spellSchool"/>: the creation choice
    /// <paramref name="chosenSchool"/> or a school an instance names ("Spell Focus (Evocation)", CHR-008). Each taking of
    /// the feat names one school (PHB p.94, p.100).
    /// </summary>
    private static bool HasSpellFocusFor(CharacterStats stats, string featName, string chosenSchool, string spellSchool)
    {
        if (!stats.HasFeat(featName))
            return false;
        if (SameSpellSchool(chosenSchool, spellSchool))
            return true;
        foreach (string school in stats.GetFeatParameters(featName))
        {
            if (SameSpellSchool(school, spellSchool))
                return true;
        }
        return false;
    }

    private static bool SameSpellSchool(string chosenSchool, string spellSchool)
    {
        if (string.IsNullOrWhiteSpace(chosenSchool) || string.IsNullOrWhiteSpace(spellSchool))
            return false;
        SpellSchool chosen = SpellSchoolUtils.Parse(chosenSchool);
        if (chosen != SpellSchool.None)
            return chosen == SpellSchoolUtils.Parse(spellSchool);
        return string.Equals(chosenSchool.Trim(), spellSchool.Trim(), System.StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Returns the total Spell Penetration bonus to caster level checks vs SR.
    /// Spell Penetration = +2, Greater Spell Penetration = +2 (stacking to +4 total).
    /// </summary>
    public static int GetSpellPenetrationBonus(CharacterStats stats)
    {
        if (stats == null)
            return 0;

        int bonus = 0;
        if (stats.HasFeat("Spell Penetration"))
            bonus += 2;
        if (stats.HasFeat("Greater Spell Penetration"))
            bonus += 2;

        return bonus;
    }

    /// <summary>Does this character have Mobility (+4 AC vs movement AoO)?</summary>
    public static bool HasMobility(CharacterStats stats) => stats != null && stats.HasFeat("Mobility");

    /// <summary>Does this character have Diehard (conscious at negative HP)?</summary>
    public static bool HasDiehard(CharacterStats stats) => stats != null && stats.HasFeat("Diehard");

    /// <summary>Does this character have the Run feat (5× speed)?</summary>
    public static bool HasRun(CharacterStats stats) => stats != null && stats.HasFeat("Run");

    // ========================================================================
    // STUNNING FIST (D&D 3.5 PHB p.101)
    // ========================================================================

    /// <summary>Does this character have Stunning Fist?</summary>
    public static bool HasStunningFist(CharacterStats stats) => stats != null && stats.HasFeat("Stunning Fist");

    /// <summary>
    /// The Stunning Fist prerequisites met now (PHB p.101: Dexterity 13, Wisdom 13, Improved Unarmed Strike, base attack
    /// bonus +8; PHB p.87: a feat whose prerequisite is lost cannot be used; Dexterity and Wisdom as they are now, no score
    /// does not meet them). A monk is exempt: her 1st-level bonus feat is taken "even if she does not meet the
    /// prerequisites" (PHB p.40, p.101), and a creature with monk levels is read as having taken it so (delegated RAW
    /// reading 2026-12-20, combat basics step 19 review).
    /// </summary>
    public static bool MeetsStunningFistPrerequisites(CharacterStats stats)
    {
        if (!HasStunningFist(stats)) return false;
        if (stats.MonkLevel > 0) return true;
        if (!MeetsFeatDexterity13(stats)) return false;
        int wis = stats.EffectiveWISScore;
        if (wis == CharacterStats.NO_SCORE || wis < 13) return false;
        if (!stats.HasFeat("Improved Unarmed Strike")) return false;
        if (stats.BaseAttackBonus < 8) return false;
        return true;
    }

    /// <summary>Can this character use Stunning Fist right now?</summary>
    public static bool CanUseStunningFist(CharacterStats stats)
    {
        if (!HasStunningFist(stats)) return false;
        // Lazy-initialize remaining uses if not yet set
        if (stats.StunningFistUsesRemaining < 0)
            stats.ResetStunningFistUses();
        return stats.StunningFistUsesRemaining > 0;
    }

    /// <summary>
    /// The Stunning Fist DC: 10 + half the character level (Hit Dice) + the Wisdom modifier (PHB p.101; StunningFistRules.Dc).
    /// </summary>
    public static int GetStunningFistDC(CharacterStats stats) => StunningFistRules.Dc(stats);

    /// <summary>
    /// Spends one Stunning Fist attempt and resolves it on <paramref name="target"/> as after an unarmed hit that dealt
    /// damage (StunningFistRules.ApplyOnHit: the immunities, the Fortitude save, the 1-round stun timed from
    /// <paramref name="attacker"/>'s initiative count, CMB-006). The attack core spends the attempt at the declared attack
    /// itself (StunningFistRules.ConsumeForAttack, combat basics step 19); this helper is for a caller that already knows
    /// the hit dealt damage (TurnDurationRulesTests). True when the target is stunned.
    /// </summary>
    public static bool TryApplyStunningFist(CharacterStats attackerStats, CharacterController target, CharacterController attacker = null)
    {
        if (attackerStats == null || target == null || target.Stats == null) return false;
        if (!CanUseStunningFist(attackerStats)) return false;
        attackerStats.StunningFistUsesRemaining--;
        attackerStats.StunningFistDeclared = false;
        CharacterController owner = attacker != null ? attacker : attackerStats.OwnerCharacter;
        return StunningFistRules.ApplyOnHit(owner, target, 1).Stunned;
    }

    // ========================================================================
    // DEFLECT ARROWS (D&D 3.5 PHB p.93)
    // ========================================================================

    /// <summary>Does this character have Deflect Arrows?</summary>
    public static bool HasDeflectArrows(CharacterStats stats) => stats != null && stats.HasFeat("Deflect Arrows");

    /// <summary>Does this character have Snatch Arrows?</summary>
    public static bool HasSnatchArrows(CharacterStats stats) => stats != null && stats.HasFeat("Snatch Arrows");

    /// <summary>
    /// Check if a character can deflect an incoming ranged attack this round.
    /// Requirements: Deflect Arrows feat, at least one free hand, not flat-footed,
    /// not already used this round, must be aware of the attack: <paramref name="perceivesAttacker"/>, whether it saw the
    /// attacker when the shot was made (UnseenAttacker.NotPerceived; delegated RAW reading DR42, CHR-212).
    /// </summary>
    public static bool CanDeflectArrow(CharacterController defender, bool perceivesAttacker)
    {
        if (!perceivesAttacker) return false;
        if (defender == null || defender.Stats == null) return false;
        if (!HasDeflectArrows(defender.Stats)) return false;
        if (defender.Stats.DeflectArrowsUsedThisRound) return false;

        // Must not be flat-footed, stunned, or otherwise unable to act
        if (defender.HasCondition(CombatConditionType.Stunned)) return false;
        if (defender.HasCondition(CombatConditionType.Paralyzed)) return false;
        if (defender.HasCondition(CombatConditionType.Helpless)) return false;
        if (defender.HasCondition(CombatConditionType.FlatFooted)) return false;

        // Must have at least one free hand (check if wielding two-handed or dual-wielding)
        if (!HasFreeHandForDeflection(defender)) return false;

        return true;
    }

    /// <summary>
    /// Attempt to deflect a ranged attack. Returns true if deflected (attack negated).
    /// </summary>
    public static bool TryDeflectArrow(CharacterController defender, CharacterController attacker, bool perceivesAttacker)
    {
        if (!CanDeflectArrow(defender, perceivesAttacker)) return false;

        // Mark as used this round
        defender.Stats.DeflectArrowsUsedThisRound = true;

        string defName = defender.Stats.CharacterName ?? "Defender";
        string atkName = attacker?.Stats?.CharacterName ?? "Attacker";

        bool snatched = HasSnatchArrows(defender.Stats);
        if (snatched)
        {
            Debug.Log($"[Snatch Arrows] {defName} CATCHES {atkName}'s ranged attack!");
        }
        else
        {
            Debug.Log($"[Deflect Arrows] {defName} DEFLECTS {atkName}'s ranged attack!");
        }

        return true;
    }

    /// <summary>Check if the character has at least one hand free for deflection.</summary>
    private static bool HasFreeHandForDeflection(CharacterController character)
    {
        if (character == null) return false;
        Inventory inv = character.GetInventoryData();
        if (inv == null) return true; // No inventory → assume free hands

        ItemData rightHand = inv.RightHandSlot;
        ItemData leftHand = inv.LeftHandSlot;
        ItemData twoHand = inv.HandsSlot;

        // Two-handed weapon → no free hand
        if (twoHand != null) return false;

        // Both hands occupied → no free hand
        if (rightHand != null && leftHand != null) return false;

        return true;
    }

    // ========================================================================
    // MANYSHOT (D&D 3.5 PHB p.97)
    // ========================================================================

    /// <summary>Does this character have Manyshot?</summary>
    public static bool HasManyshot(CharacterStats stats) => stats != null && stats.HasFeat("Manyshot");

    /// <summary>
    /// Quick prerequisite check: does this character meet all Manyshot feat prerequisites?
    /// Does not check weapon or distance — use the overload for combat-time validation.
    /// Prereqs: Manyshot feat, Point Blank Shot, Rapid Shot, DEX 17+, BAB +6.
    /// </summary>
    public static bool CanUseManyshot(CharacterStats stats)
    {
        if (!HasManyshot(stats)) return false;
        // An archery ranger 6+ in light or no armor is treated as having Manyshot "even if he does not have the normal
        // prerequisites" (PHB p.48; CHR-020), so the prerequisite checks below apply only to a Manyshot taken as a feat.
        if (RangerRules.CombatStyleTreatsAsHavingFeat(stats, "Manyshot")) return true;
        if (!stats.HasFeat("Point Blank Shot")) return false;
        if (!stats.HasFeat("Rapid Shot")) return false;
        // Dexterity 17 as it is now (PHB p.97, p.87; combat basics step 19: a Dex 16, also +3, was let through before).
        int dex = stats.EffectiveDexterityScore;
        if (dex == CharacterStats.NO_SCORE || dex < 17) return false;
        if (stats.BaseAttackBonus < 6) return false;
        return true;
    }

    /// <summary>
    /// Full combat-time check: can use Manyshot with this specific weapon at this distance (a bow, ManyshotRules.IsBow;
    /// within 30 ft., PHB p.97)?
    /// </summary>
    public static bool CanUseManyshot(CharacterStats stats, ItemData weapon, float distanceFeet)
    {
        if (!CanUseManyshot(stats)) return false;
        if (!ManyshotRules.IsBow(weapon)) return false;
        return distanceFeet <= ManyshotRules.MaxRangeFeet;
    }

    /// <summary>The Manyshot attack penalty for <paramref name="arrows"/> arrows: -4 for two, -2 more per further arrow (PHB p.97; ManyshotRules.Penalty).</summary>
    public static int GetManyshotAttackPenalty(int arrows = 2) => ManyshotRules.Penalty(arrows);

    /// <summary>The most arrows Manyshot fires at base attack bonus <paramref name="bab"/>: 2, 3 at +11, 4 at +16 (PHB p.97; ManyshotRules.ArrowCount).</summary>
    public static int GetManyshotArrowCount(int bab = 6) => ManyshotRules.ArrowCount(bab);

    // ========================================================================
    // IMPROVED PRECISE SHOT (D&D 3.5 PHB p.96)
    // ========================================================================

    /// <summary>Does this character have Improved Precise Shot?</summary>
    public static bool HasImprovedPreciseShot(CharacterStats stats) => stats != null && stats.HasFeat("Improved Precise Shot");

    /// <summary>
    /// Should concealment miss chance be ignored for this ranged attack?
    /// Improved Precise Shot ignores anything less than total concealment (50%).
    /// Total concealment still applies its full miss chance.
    /// </summary>
    public static bool ShouldIgnoreConcealment(CharacterStats attackerStats, int missChancePercent)
    {
        if (!HasImprovedPreciseShot(attackerStats)) return false;
        // Ignore partial concealment (20%) but not total concealment (50%)
        return missChancePercent < CombatCalculationService.TotalConcealmentMissChance;
    }

    /// <summary>
    /// Should cover AC bonus be ignored for this ranged attack?
    /// Improved Precise Shot ignores anything less than total cover.
    /// </summary>
    public static bool ShouldIgnoreCover(CharacterStats attackerStats)
    {
        return HasImprovedPreciseShot(attackerStats);
    }

    // ========================================================================
    // SPRING ATTACK (D&D 3.5 PHB p.100)
    // ========================================================================

    // NOTE: HasSpringAttack() is defined above at the feat-query section (line ~428)

    /// <summary>
    /// Can this character use Spring Attack? Requires Dex 13, Dodge, Mobility, BAB +4 (PHB p.100). The Dexterity is the
    /// score as it is now (<see cref="CharacterStats.EffectiveDexterityScore"/>: entangled, fatigued, damaged or drained
    /// below 13, or no score at all, the feat cannot be used, PHB p.87). Spring Attack: move, make single melee attack,
    /// continue moving. The attack target does not get an AoO against the character.
    /// </summary>
    public static bool CanUseSpringAttack(CharacterStats stats)
    {
        if (!HasSpringAttack(stats)) return false;
        if (!MeetsFeatDexterity13(stats)) return false;
        if (!stats.HasFeat("Dodge")) return false;
        if (!stats.HasFeat("Mobility")) return false;
        if (stats.BaseAttackBonus < 4) return false;
        return true;
    }

    // ========================================================================
    // SHOT ON THE RUN (D&D 3.5 PHB p.100)
    // ========================================================================

    // NOTE: HasShotOnTheRun() is defined above at the feat-query section (line ~431)

    /// <summary>
    /// Can this character use Shot on the Run? Ranged version of Spring Attack: Dex 13 (as it is now, as for Spring
    /// Attack), Dodge, Mobility, Point Blank Shot, BAB +4 (PHB p.100).
    /// </summary>
    public static bool CanUseShotOnTheRun(CharacterStats stats)
    {
        if (!HasShotOnTheRun(stats)) return false;
        if (!MeetsFeatDexterity13(stats)) return false;
        if (!stats.HasFeat("Dodge")) return false;
        if (!stats.HasFeat("Mobility")) return false;
        if (!stats.HasFeat("Point Blank Shot")) return false;
        if (stats.BaseAttackBonus < 4) return false;
        return true;
    }

    /// <summary>
    /// The Dex 13 prerequisite of Spring Attack and Shot on the Run met now (PHB p.100; a lost prerequisite bars the feat,
    /// PHB p.87): <see cref="CharacterStats.EffectiveDexterityScore"/> at least 13; no Dexterity score
    /// (<see cref="CharacterStats.NO_SCORE"/>) does not meet it (combat basics step 18 review).
    /// </summary>
    private static bool MeetsFeatDexterity13(CharacterStats stats)
    {
        if (stats == null) return false;
        int dex = stats.EffectiveDexterityScore;
        return dex != CharacterStats.NO_SCORE && dex >= 13;
    }

    // ========================================================================
    // WHIRLWIND ATTACK (D&D 3.5 PHB p.102)
    // ========================================================================

    /// <summary>Does this character have Whirlwind Attack?</summary>
    public static bool HasWhirlwindAttack(CharacterStats stats) => stats != null && stats.HasFeat("Whirlwind Attack");

    /// <summary>
    /// Can this character use Whirlwind Attack (PHB p.102): the feat with its prerequisites as they are now (Dexterity 13,
    /// Intelligence 13, Combat Expertise, Dodge, Mobility, Spring Attack, base attack bonus +4; PHB p.87: a feat whose
    /// prerequisite is lost cannot be used). The action is WhirlwindAttackRules (combat basics step 19, CMB-022).
    /// </summary>
    public static bool CanUseWhirlwindAttack(CharacterStats stats)
    {
        if (!HasWhirlwindAttack(stats)) return false;
        int dex = stats.EffectiveDexterityScore;
        if (dex == CharacterStats.NO_SCORE || dex < 13) return false;
        int intelligence = stats.EffectiveINTScore;
        if (intelligence == CharacterStats.NO_SCORE || intelligence < 13) return false;
        if (!stats.HasFeat("Combat Expertise")) return false;
        if (!stats.HasFeat("Dodge")) return false;
        if (!stats.HasFeat("Mobility")) return false;
        if (!stats.HasFeat("Spring Attack")) return false;
        if (stats.BaseAttackBonus < 4) return false;
        return true;
    }

    // ========================================================================
    // PHASE 2: SPECIALIZED TACTICS FEATS
    // ========================================================================

    // ── FAR SHOT (D&D 3.5 PHB p.94) ──

    /// <summary>Does this character have Far Shot?</summary>
    public static bool HasFarShot(CharacterStats stats) => stats != null && stats.HasFeat("Far Shot");

    /// <summary>
    /// Get the range increment multiplier for Far Shot.
    /// Projectile weapons: ×1.5. Thrown weapons: ×2.0. No Far Shot: ×1.0.
    /// </summary>
    public static float GetFarShotRangeMultiplier(CharacterStats stats, bool isThrownWeapon)
    {
        if (!HasFarShot(stats)) return 1.0f;
        return isThrownWeapon ? 2.0f : 1.5f;
    }

    // ── RAPID RELOAD (D&D 3.5 PHB p.99) ──
    // NOTE: Rapid Reload runtime mechanics are already fully implemented in
    // CharacterEquipment.HasRapidReloadForWeapon() and ItemData.GetEffectiveReloadAction().

    /// <summary>Does this character have any Rapid Reload variant?</summary>
    public static bool HasAnyRapidReload(CharacterStats stats)
    {
        if (stats == null) return false;
        return stats.HasFeat("Rapid Reload (Light Crossbow)")
            || stats.HasFeat("Rapid Reload (Heavy Crossbow)")
            || stats.HasFeat("Rapid Reload (Hand Crossbow)")
            || stats.HasFeat("Rapid Reload (Repeating Crossbow)");
    }

    // ── SNATCH ARROWS (D&D 3.5 PHB p.100) ──
    // Extends Deflect Arrows: catch the projectile and throw it back.

    // NOTE: HasSnatchArrows() already exists in the feat-query section above.

    /// <summary>
    /// Can this character use Snatch Arrows? Requires Deflect Arrows, Improved Unarmed Strike, DEX 15+.
    /// </summary>
    public static bool CanUseSnatchArrows(CharacterStats stats)
    {
        if (!HasSnatchArrows(stats)) return false;
        if (!stats.HasFeat("Deflect Arrows")) return false;
        if (!stats.HasFeat("Improved Unarmed Strike")) return false;
        if (stats.DEXMod < 2) return false; // DEX 15 → mod +2
        return true;
    }

    /// <summary>
    /// After deflecting a ranged attack, attempt to snatch the arrow and throw it back.
    /// Returns true if the character has Snatch Arrows (the throw-back is handled by the caller).
    /// </summary>
    public static bool ShouldSnatchAfterDeflect(CharacterController target)
    {
        if (target == null || target.Stats == null) return false;
        return CanUseSnatchArrows(target.Stats) && HasFreeHandForDeflection(target);
    }

    // ── IMPROVED COMBAT MANEUVERS ──
    // NOTE: Improved Bull Rush, Improved Overrun, Improved Sunder, and Improved Grapple
    // are implemented where the maneuvers resolve:
    //   - CharacterController.RollBullRushAttackerCheck() (+4 from Improved Bull Rush)
    //   - CharacterCombatStats.GetGrappleModifier() (+4 from Improved Grapple)
    //   - CharacterController.ResolveSunder() (+4 from Improved Sunder)
    //   - CharacterController.GetOverrunAttackerCheckModifier() (+4 from Improved Overrun, used by
    //     ResolveOverrun); the target may not avoid (GameManager.RunOverrunMove). It does not stop the
    //     defender's AoO (PHB p.96, p.157; CMB-086).
    //   - ThreatSystem.DoesManeuverProvokeAoO / GetManeuverAoOProvokers (the AoOs Improved Grapple,
    //     Sunder, Trip, Disarm and Bull Rush remove)

    /// <summary>Does this character have Improved Bull Rush?</summary>
    public static bool HasImprovedBullRush(CharacterStats stats) => stats != null && stats.HasFeat("Improved Bull Rush");

    /// <summary>Does this character have Improved Overrun?</summary>
    public static bool HasImprovedOverrun(CharacterStats stats) => stats != null && stats.HasFeat("Improved Overrun");

    /// <summary>Does this character have Improved Sunder?</summary>
    public static bool HasImprovedSunder(CharacterStats stats) => stats != null && stats.HasFeat("Improved Sunder");

    /// <summary>Does this character have Improved Grapple?</summary>
    public static bool HasImprovedGrapple(CharacterStats stats) => stats != null && stats.HasFeat("Improved Grapple");

    // ── AUGMENT SUMMONING (D&D 3.5 PHB p.89) ──

    /// <summary>Does this character have Augment Summoning?</summary>
    public static bool HasAugmentSummoning(CharacterStats stats) => stats != null && stats.HasFeat("Augment Summoning");

    /// <summary>
    /// Apply Augment Summoning bonuses to a summoned creature's stats.
    /// +4 enhancement bonus to STR and CON.
    /// </summary>
    public static void ApplyAugmentSummoningBonuses(CharacterStats summonStats)
    {
        if (summonStats == null) return;
        summonStats.BaseSTR += 4;
        summonStats.BaseCON += 4;
        // Recalculate HP for CON increase: +2 HP per hit die (from +4 CON = +2 mod)
        int conHPBonus = 2 * summonStats.GetHitDice();
        summonStats.AdjustMaxHP(conHPBonus);
        summonStats.CurrentHP += conHPBonus;
        Debug.Log($"[AugmentSummoning] {summonStats.CharacterName} gains +4 STR (now {summonStats.BaseSTR}), +4 CON (now {summonStats.BaseCON}), +{conHPBonus} HP");
    }

    // ── NATURAL SPELL (D&D 3.5 PHB p.97) ──

    /// <summary>Does this character have Natural Spell?</summary>
    public static bool HasNaturalSpell(CharacterStats stats) => stats != null && stats.HasFeat("Natural Spell");

    /// <summary>
    /// Can this character cast spells while in wild shape?
    /// Requires Natural Spell feat + Wild Shape class feature.
    /// </summary>
    public static bool CanCastInWildShape(CharacterStats stats)
    {
        if (!HasNaturalSpell(stats)) return false;
        return stats.HasWildShape;
    }

    // ── EXTRA TURNING (D&D 3.5 PHB p.94) ──

    /// <summary>Does this character have Extra Turning?</summary>
    public static bool HasExtraTurning(CharacterStats stats) => stats != null && stats.HasFeat("Extra Turning");

    /// <summary>
    /// Get the bonus turning attempts from Extra Turning feat.
    /// Each time the feat is taken it grants +4 attempts per day (PHB p.94; CharacterStats.GetFeatCount, CHR-008).
    /// </summary>
    public static int GetExtraTurningUses(CharacterStats stats)
    {
        if (!HasExtraTurning(stats)) return 0;
        return 4 * Mathf.Max(1, stats.GetFeatCount("Extra Turning"));
    }

    // ── IMPROVED TURNING (D&D 3.5 PHB p.96) ──

    /// <summary>Does this character have Improved Turning?</summary>
    public static bool HasImprovedTurning(CharacterStats stats) => stats != null && stats.HasFeat("Improved Turning");

    /// <summary>
    /// Get the effective turning level bonus from Improved Turning.
    /// +1 to effective cleric level for turning checks and turning damage.
    /// </summary>
    public static int GetImprovedTurningLevelBonus(CharacterStats stats)
    {
        if (!HasImprovedTurning(stats)) return 0;
        return 1;
    }

    // ════════════════════════════════════════════════════════════════════════
    // PHASE 3: MOUNTED COMBAT FEATS (D&D 3.5 PHB p.98-101, 157-158)
    // ════════════════════════════════════════════════════════════════════════

    // ── MOUNTED COMBAT (PHB p.98) ──

    /// <summary>Does this character have Mounted Combat?</summary>
    public static bool HasMountedCombat(CharacterStats stats) => stats != null && stats.HasFeat("Mounted Combat");

    // ── RIDE-BY ATTACK (PHB p.99) ──

    /// <summary>Does this character have Ride-By Attack?</summary>
    public static bool HasRideByAttack(CharacterStats stats) => stats != null && stats.HasFeat("Ride-By Attack");

    // ── SPIRITED CHARGE (PHB p.100) ──

    /// <summary>Does this character have Spirited Charge?</summary>
    public static bool HasSpiritedCharge(CharacterStats stats) => stats != null && stats.HasFeat("Spirited Charge");

    // ── TRAMPLE (PHB p.101) ──

    /// <summary>Does this character have Trample?</summary>
    public static bool HasTrample(CharacterStats stats) => stats != null && stats.HasFeat("Trample");

    // ── MOUNTED ARCHERY (PHB p.98) ──

    /// <summary>Does this character have Mounted Archery?</summary>
    public static bool HasMountedArchery(CharacterStats stats) => stats != null && stats.HasFeat("Mounted Archery");

    /// <summary>
    /// Get the ranged penalty while mounted. Delegates to MountedCombatSystem.
    /// Returns 0 if not mounted.
    /// </summary>
    public static int GetMountedRangedPenalty(CharacterController rider, bool mountIsRunning = false)
    {
        return MountedCombatSystem.GetMountedRangedPenalty(rider, mountIsRunning);
    }

    /// <summary>
    /// Check if a character has any mounted combat feat.
    /// </summary>
    public static bool HasAnyMountedFeat(CharacterStats stats)
    {
        if (stats == null) return false;
        return HasMountedCombat(stats) || HasRideByAttack(stats) ||
               HasSpiritedCharge(stats) || HasTrample(stats) || HasMountedArchery(stats);
    }

    // ========================================================================
    // FEAT SUMMARY FOR DISPLAY
    // ========================================================================

    /// <summary>
    /// Get a summary of all feat bonuses for display in the character sheet.
    /// </summary>
    public static string GetFeatSummary(CharacterStats stats)
    {
        var lines = new List<string>();

        // Attack bonuses: each weapon-choice feat with the weapon it names (CHR-008)
        foreach (string wfWeapon in GetWeaponChoices(stats, "Weapon Focus"))
        {
            int wfBonus = GetWeaponFocusBonus(stats, wfWeapon);
            if (wfBonus > 0) lines.Add($"Weapon Focus ({wfWeapon}): +{wfBonus} attack");
        }
        var specWeapons = new List<string>(GetWeaponChoices(stats, "Weapon Specialization"));
        foreach (string gws in GetWeaponChoices(stats, "Greater Weapon Specialization"))
        {
            if (!specWeapons.Exists(w => WeaponNamesMatch(w, gws)))
                specWeapons.Add(gws);
        }
        foreach (string wsWeapon in specWeapons)
        {
            int wsBonus = GetWeaponSpecializationBonus(stats, wsWeapon);
            if (wsBonus > 0) lines.Add($"Weapon Spec ({wsWeapon}): +{wsBonus} damage");
        }

        if (stats.HasFeat("Weapon Finesse")) lines.Add("Weapon Finesse: DEX to attack");

        // Defense
        int acBonus = GetACBonus(stats);
        if (acBonus > 0) lines.Add($"Dodge: +{acBonus} AC");

        // Saves
        int fort = GetFortitudeSaveBonus(stats);
        int refSave = GetReflexSaveBonus(stats);
        int will = GetWillSaveBonus(stats);
        if (fort > 0) lines.Add($"Great Fortitude: +{fort} Fort");
        if (refSave > 0) lines.Add($"Lightning Reflexes: +{refSave} Ref");
        if (will > 0) lines.Add($"Iron Will: +{will} Will");

        // Initiative
        int init = GetInitiativeBonus(stats);
        if (init > 0) lines.Add($"Improved Initiative: +{init} Init");

        // HP
        int hp = GetTotalHPBonus(stats);
        if (hp > 0) lines.Add($"Toughness: +{hp} HP");

        // Special abilities
        if (stats.HasFeat("Cleave")) lines.Add("Cleave: Extra attack when foe drops");
        if (stats.HasFeat("Great Cleave")) lines.Add("Great Cleave: Unlimited cleave");
        if (stats.HasFeat("Power Attack")) lines.Add("Power Attack: Trade attack for damage");
        if (stats.HasFeat("Combat Expertise")) lines.Add("Combat Expertise: Trade attack for AC");
        if (stats.HasFeat("Combat Reflexes")) lines.Add($"Combat Reflexes: {GetMaxAoOPerRound(stats)} AoO/round");
        if (stats.HasFeat("Blind-Fight")) lines.Add("Blind-Fight: Reroll concealment miss");
        foreach (string icWeapon in GetWeaponChoices(stats, "Improved Critical"))
            lines.Add($"Improved Critical ({icWeapon}): Double threat range");
        if (stats.HasFeat("Spell Focus")) lines.Add($"Spell Focus ({DescribeSchools(stats, "Spell Focus", stats.SpellFocusSchool)}): +1 DC");
        if (stats.HasFeat("Greater Spell Focus")) lines.Add($"Greater Spell Focus ({DescribeSchools(stats, "Greater Spell Focus", stats.GreaterSpellFocusSchool)}): +1 DC");
        if (stats.HasFeat("Spell Penetration")) lines.Add("Spell Penetration: +2 vs SR");
        if (stats.HasFeat("Greater Spell Penetration")) lines.Add("Greater Spell Penetration: +2 vs SR");
        if (stats.HasFeat("Mobility")) lines.Add("Mobility: +4 dodge AC vs movement AoO");
        if (stats.HasFeat("Diehard")) lines.Add("Diehard: Conscious at negative HP");
        if (stats.HasFeat("Run")) lines.Add("Run: 5× speed");
        if (stats.HasFeat("Quick Draw")) lines.Add("Quick Draw: Draw weapon as free action");
        if (stats.HasFeat("Spring Attack")) lines.Add("Spring Attack: Move before/after melee, no AoO from target");
        if (stats.HasFeat("Shot on the Run")) lines.Add("Shot on the Run: Move before/after ranged attack");
        if (stats.HasFeat("Whirlwind Attack")) lines.Add("Whirlwind Attack: One melee attack against each opponent within reach (full attack)");
        if (HasStunningFist(stats)) lines.Add($"Stunning Fist: DC {GetStunningFistDC(stats)}, {stats.StunningFistUsesPerDay}/day");
        if (stats.HasFeat("Deflect Arrows")) lines.Add("Deflect Arrows: Deflect 1 ranged/round (free hand required)");
        if (stats.HasFeat("Snatch Arrows")) lines.Add("Snatch Arrows: Catch deflected arrows");
        if (stats.HasFeat("Manyshot")) lines.Add("Manyshot: Fire 2 arrows at -4 (standard action, ≤30ft)");
        if (stats.HasFeat("Improved Precise Shot")) lines.Add("Improved Precise Shot: Ignore cover/concealment (except total)");

        // Phase 2 Specialized Tactics feats
        if (HasFarShot(stats)) lines.Add("Far Shot: Range increment ×1.5 (projectile) or ×2 (thrown)");
        if (HasAnyRapidReload(stats)) lines.Add("Rapid Reload: Reduce crossbow reload time by one step");
        if (HasImprovedBullRush(stats)) lines.Add("Improved Bull Rush: +4 bonus, no AoO from the defender on bull rush");
        if (HasImprovedOverrun(stats)) lines.Add("Improved Overrun: +4 bonus, the target cannot avoid");
        if (HasImprovedSunder(stats)) lines.Add("Improved Sunder: +4 bonus, no AoO on sunder");
        if (HasImprovedGrapple(stats)) lines.Add("Improved Grapple: +4 bonus, no AoO on grapple");
        if (HasAugmentSummoning(stats)) lines.Add("Augment Summoning: Summoned creatures gain +4 STR/CON");
        if (HasNaturalSpell(stats)) lines.Add("Natural Spell: Cast spells while in wild shape");
        if (HasExtraTurning(stats)) lines.Add($"Extra Turning: +{GetExtraTurningUses(stats)} turn undead uses/day");
        if (HasImprovedTurning(stats)) lines.Add($"Improved Turning: +{GetImprovedTurningLevelBonus(stats)} effective cleric level for turning");

        // Phase 3 Mounted Combat feats
        if (HasMountedCombat(stats)) lines.Add("Mounted Combat: Ride check to negate hit on mount (1/round)");
        if (HasRideByAttack(stats)) lines.Add("Ride-By Attack: Attack during mounted charge, continue moving");
        if (HasSpiritedCharge(stats)) lines.Add("Spirited Charge: ×2 damage on mounted charge (×3 with lance)");
        if (HasTrample(stats)) lines.Add("Trample: Target can't avoid mounted overrun, mount gets hoof attack");
        if (HasMountedArchery(stats)) lines.Add("Mounted Archery: Halve ranged penalty while mounted (-2 instead of -4)");

        // Metamagic feats
        foreach (var mmId in MetamagicData.AllMetamagicFeats)
        {
            string featName = MetamagicData.GetFeatName(mmId);
            if (stats.HasFeat(featName))
                lines.Add($"⚡ {featName}: {MetamagicData.GetShortEffect(mmId)}");
        }

        return string.Join("\n", lines);
    }

    /// <summary>The schools a Spell Focus names for the summary: the creation choice and every instance's school.</summary>
    private static string DescribeSchools(CharacterStats stats, string featName, string chosenSchool)
    {
        var schools = stats.GetFeatParameters(featName);
        if (!string.IsNullOrWhiteSpace(chosenSchool) && !schools.Exists(s => SameSpellSchool(s, chosenSchool)))
            schools.Insert(0, chosenSchool);
        return string.Join(", ", schools);
    }

    /// <summary>
    /// Check if a character has any metamagic feats.
    /// </summary>
    public static bool HasAnyMetamagicFeat(CharacterStats stats)
    {
        foreach (var mmId in MetamagicData.AllMetamagicFeats)
        {
            if (stats.HasFeat(MetamagicData.GetFeatName(mmId)))
                return true;
        }
        return false;
    }
}