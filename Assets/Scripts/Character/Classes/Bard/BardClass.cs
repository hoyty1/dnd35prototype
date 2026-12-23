using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// Bard class definition (D&D 3.5 PHB p.26-29).
/// Versatile performers who weave magic through music, with spontaneous arcane casting
/// (CHA-based, max 6th-level spells), Bardic Music abilities, and Bardic Knowledge.
/// High skill class (6 + Int per level).
/// </summary>
public class BardClass : ICharacterClass
{
    public string ClassName => "Bard";
    public string Description => "A versatile performer who weaves magic through music, with extensive lore knowledge and inspiring abilities.";

    // Core Stats (PHB p.26)
    public int HitDie => 6;
    public int BABAtLevel3 => 2; // Medium (3/4) BAB progression
    public int SkillPointsPerLevel => 6;

    // Save Progressions (PHB p.26)
    public bool GoodFortitude => false;
    public bool GoodReflex => true;
    public bool GoodWill => true;

    // Class Skills (PHB p.27) — high-skill class
    public HashSet<string> ClassSkills { get; } = new HashSet<string>
    {
        "Appraise",
        "Balance",
        "Bluff",
        "Climb",
        "Concentration",
        "Decipher Script",
        "Diplomacy",
        "Disguise",
        "Escape Artist",
        "Gather Information",
        "Hide",
        "Intimidate",
        "Jump",
        "Knowledge (Arcana)",
        "Knowledge (History)",
        "Knowledge (Local)",
        "Knowledge (Nature)",
        "Knowledge (Nobility)",
        "Knowledge (Religion)",
        "Knowledge (The Planes)",
        "Listen",
        "Move Silently",
        "Perform",
        "Search",
        "Sense Motive",
        "Sleight of Hand",
        "Spellcraft",
        "Spot",
        "Swim",
        "Tumble",
        "Use Magic Device",
        "Use Rope"
    };

    // Starting Equipment Defaults — light armor proficiency
    public int DefaultArmorBonus => 3; // Studded leather armor
    public int DefaultShieldBonus => 0; // Bards typically don't use shields (arcane spell failure)
    public int DefaultDamageDice => 8; // Longsword

    // The gnome bard package's armor, weapons, bolts and torches (PHB p.30).
    public void SetupStartingEquipment(InventoryComponent inv)
    {
        ItemDatabase.Init();
        inv.CharacterInventory.DirectEquip(ItemDatabase.CloneItem(ItemIDs.STUDDED_LEATHER), EquipSlot.Armor);
        inv.CharacterInventory.DirectEquip(ItemDatabase.CloneItem(ItemIDs.LONGSWORD), EquipSlot.RightHand);

        inv.CharacterInventory.AddItem(ItemDatabase.CloneItem(ItemIDs.CROSSBOW_LIGHT));
        ItemData bolts = ItemDatabase.CloneItem(ItemIDs.AMMO_BOLT);
        bolts.Quantity = 10; // the package's case holds 10 (PHB p.30)
        inv.CharacterInventory.AddItem(bolts);
        inv.CharacterInventory.AddItem(ItemDatabase.CloneItem(ItemIDs.TORCH));
        inv.CharacterInventory.AddItem(ItemDatabase.CloneItem(ItemIDs.TORCH));
        inv.CharacterInventory.AddItem(ItemDatabase.CloneItem(ItemIDs.TORCH));
        inv.CharacterInventory.AddItem(ItemDatabase.CloneItem(ItemIDs.COMPONENT_SPELL_POUCH));
        Debug.Log("[Bard] Equipment: Studded Leather, Longsword, Light Crossbow, Bolts (10), 3x Torch, Spell Component Pouch");
    }

    // Spellcasting — spontaneous arcane caster (CHA-based, max 6th-level)
    public bool IsSpellcaster => true;

    // UI — purple/silver artistic theme
    public Color TitleColor => new Color(0.6f, 0.35f, 0.75f);
    public Color ButtonColor => new Color(0.35f, 0.18f, 0.45f);
    // Class-selection text lists only what works (CHR-053): bardic music to 8th level needs Perform ranks (3; 6 for Inspire
    // Competence, 9 for Suggestion); bardic knowledge is data only (the game has no lore checks).
    public string InfoText => "Hit Die: d6 | BAB: +2 (3/4)\nGood Saves: Reflex, Will\n• Bardic Music (needs Perform ranks): Countersong, Fascinate, Inspire Courage, Inspire Competence (3rd), Suggestion (6th)\n• Spontaneous Arcane Spells (CHA)\n• 6 skill points per level\nNot yet implemented: bardic knowledge checks, Inspire Greatness and the later songs";

    // Class Features
    // D&D 3.5e PHB p.28: Bards do NOT receive any automatic feats.
    // Bardic Music and Bardic Knowledge are class features.
    public void InitFeats(CharacterStats stats)
    {
        // No automatic feats for Bard — Bardic Music and Bardic Knowledge are class features
        Debug.Log($"[Bard] {stats.CharacterName}: Bard has no automatic feats (Bardic Music is a class feature)");
    }

    /// <summary>
    /// Returns a pre-built Quick Start character: Lyric the Half-Elf Bard.
    /// Spontaneous caster: knows a fixed set of spells, uses CHA.
    /// Level 3 Bard with CHA 16 for casting and Bardic Music DCs.
    /// </summary>
    public static CharacterCreationData GetQuickStartCharacter()
    {
        RaceDatabase.Init();
        SpellDatabase.Init();

        var data = new CharacterCreationData
        {
            CharacterName = "Lyric",
            RaceName = "Half-Elf",
            Race = RaceDatabase.GetRace("Half-Elf"),
            ClassName = "Bard",
            STR = 10, DEX = 14, CON = 12,
            INT = 13, WIS = 10, CHA = 16, // CHA primary for casting + music DCs
            SelectedFeats = new List<string> { "Dodge", "Improved Initiative" },
            SelectedSpellIds = new List<string>(),
            ChosenAlignment = Alignment.ChaoticGood
        };

        // Bard known spells at level 3 (PHB p.26):
        // 6 cantrips + 3 first-level spells known
        // Use spells that exist in the database
        // Cantrips — pick from what's available
        var cantrips = new List<string> { SpellNames.DETECT_MAGIC, "daze", "ghost_sound", "mage_hand", "prestidigitation", "read_magic_wiz" };
        var level1Spells = new List<string> { "charm_person", "cure_light_wounds", "sleep" };

        foreach (var id in cantrips)
        {
            if (SpellDatabase.GetSpell(id) != null) data.SelectedSpellIds.Add(id);
        }
        foreach (var id in level1Spells)
        {
            if (SpellDatabase.GetSpell(id) != null) data.SelectedSpellIds.Add(id);
        }

        data.ComputeFinalStats();
        data.PreparedSpellSlotIds = new List<string>(); // Spontaneous caster

        // Perform at the maximum (character level + 3): the bard's music needs 3 ranks, 6 for Inspire Competence (PHB p.29).
        data.SkillRanks["Perform"] = 6;
        data.SkillRanks["Diplomacy"] = 6;
        data.SkillRanks["Bluff"] = 6;
        data.SkillRanks["Listen"] = 4;
        data.SkillRanks["Hide"] = 4;
        data.SkillRanks["Move Silently"] = 4;
        data.SkillRanks["Tumble"] = 4;
        data.SkillRanks["Knowledge (Arcana)"] = 6;
        data.SkillRanks["Knowledge (History)"] = 2;
        return data;
    }

    // ─────────────────────────────────────────────
    // Bard Class Feature Queries (static helpers)
    // ─────────────────────────────────────────────

    /// <summary>Bardic Music uses per day = Bard level (PHB p.29).</summary>
    public static int BardicMusicUsesPerDay(int level) => Mathf.Max(0, level);

    /// <summary>
    /// Inspire Courage morale bonus progression (PHB p.29).
    /// +1 at L1, +2 at L8, +3 at L14, +4 at L20.
    /// </summary>
    public static int InspireCourageBonus(int level)
    {
        if (level < 1) return 0;
        if (level < 8) return 1;
        if (level < 14) return 2;
        if (level < 20) return 3;
        return 4;
    }

    /// <summary>
    /// Fascinate target count (PHB p.29).
    /// 1 at L1, +1 per 3 levels after 1st.
    /// </summary>
    public static int FascinateTargets(int level)
    {
        if (level < 1) return 0;
        return 1 + (level - 1) / 3;
    }

    /// <summary>
    /// The save DC of the bard's Suggestion (and Mass Suggestion): 10 + 1/2 bard level + Cha modifier, a negative one
    /// included (PHB p.29). Fascinate's DC is the bard's Perform check result instead.
    /// </summary>
    public static int BardicMusicDC(int level, int chaMod)
    {
        return 10 + level / 2 + chaMod;
    }

    /// <summary>
    /// Bardic Knowledge modifier = Bard level + Int modifier (PHB p.28).
    /// </summary>
    public static int BardicKnowledgeModifier(int level, int intMod)
    {
        return level + intMod;
    }
}
