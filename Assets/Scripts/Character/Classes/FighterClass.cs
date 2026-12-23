using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// Fighter class definition (D&D 3.5 PHB).
/// Masters of martial combat with full BAB, d10 hit die, and bonus combat feats.
/// </summary>
public class FighterClass : ICharacterClass
{
    public string ClassName => "Fighter";
    public string Description => "A warrior with great combat capability and unmatched prowess with weapons and armor.";

    // Core Stats
    public int HitDie => 10;
    public int BABAtLevel3 => 3; // Full BAB progression
    public int SkillPointsPerLevel => 2;

    // Save Progressions
    public bool GoodFortitude => true;
    public bool GoodReflex => false;
    public bool GoodWill => false;

    // Class Skills
    public HashSet<string> ClassSkills { get; } = new HashSet<string>
    {
        "Climb",
        "Handle Animal",
        "Intimidate",
        "Jump",
        "Ride",
        "Swim"
    };

    // Starting Equipment Defaults
    public int DefaultArmorBonus => 4;
    public int DefaultShieldBonus => 2;
    public int DefaultDamageDice => 8;

    public void SetupStartingEquipment(InventoryComponent inv)
    {
        ItemDatabase.Init();
        inv.CharacterInventory.DirectEquip(ItemDatabase.CloneItem(ItemIDs.SCALE_MAIL), EquipSlot.Armor);
        inv.CharacterInventory.DirectEquip(ItemDatabase.CloneItem(ItemIDs.LONGSWORD), EquipSlot.RightHand);
        inv.CharacterInventory.DirectEquip(ItemDatabase.CloneItem(ItemIDs.SHIELD_HEAVY_WOODEN), EquipSlot.LeftHand);
        inv.CharacterInventory.DirectEquip(ItemDatabase.CloneItem(ItemIDs.SPIKED_GAUNTLET), EquipSlot.Hands);

        inv.CharacterInventory.AddItem(ItemDatabase.CloneItem(ItemIDs.SHORTBOW));
        inv.CharacterInventory.AddItem(ItemDatabase.CloneItem(ItemIDs.AMMO_ARROW));
        inv.CharacterInventory.AddItem(ItemDatabase.CloneItem(ItemIDs.LONGSPEAR));
        inv.CharacterInventory.AddItem(ItemDatabase.CloneItem(ItemIDs.POTION_HEALING));
        inv.CharacterInventory.AddItem(ItemDatabase.CloneItem(ItemIDs.GAUNTLET));
        inv.CharacterInventory.AddItem(ItemDatabase.CloneItem(ItemIDs.POTION_HEALING));
        inv.CharacterInventory.AddItem(ItemDatabase.CloneItem(ItemIDs.POTION_SHIELD_OF_FAITH));
        inv.CharacterInventory.AddItem(ItemDatabase.CloneItem(ItemIDs.TORCH));
        Debug.Log("[Fighter] Equipment: Scale Mail, Heavy Shield, Longsword, Spiked Gauntlet, Shortbow, Longspear");
    }

    // Spellcasting
    public bool IsSpellcaster => false;

    // UI
    public Color TitleColor => new Color(0.9f, 0.6f, 0.3f);
    public Color ButtonColor => new Color(0.5f, 0.3f, 0.15f);
    public string InfoText => "Hit Die: d10 | BAB: +3 (full)\nGood Saves: Fortitude\n\u2022 Bonus combat feats\nEquipment: Scale Mail, Shield, Longsword";

    // Class Features
    // D&D 3.5e PHB p.38-39: Fighters do NOT receive any automatic feats.
    // They gain bonus feat SELECTIONS at levels 1, 2, and every 2 levels thereafter,
    // but these are chosen by the player during character creation / level-up,
    // not granted automatically. Do not add any feats here.
    public void InitFeats(CharacterStats stats)
    {
        // No automatic feats for Fighter — bonus feat selections are handled
        // by the character creation UI / level-up system.
        Debug.Log($"[Fighter] {stats.CharacterName}: Fighter has no automatic feats (bonus feat selections handled separately)");
    }

    /// <summary>
    /// Returns a pre-built Quick Start character: Aldric the Dwarf Fighter.
    /// Used by CharacterCreationUI for the Quick Start button.
    /// </summary>
    public static CharacterCreationData GetQuickStartCharacter()
    {
        RaceDatabase.Init();
        var data = new CharacterCreationData
        {
            CharacterName = "Aldric",
            RaceName = "Dwarf",
            Race = RaceDatabase.GetRace("Dwarf"),
            ClassName = "Fighter",
            STR = 16, DEX = 12, CON = 14,
            INT = 10, WIS = 10, CHA = 13,
            SelectedFeats = new List<string> { "Power Attack", "Cleave" },
            BonusFeats = new List<string> { "Weapon Focus" },
            WeaponFocusChoice = "Longsword",
            SelectedSpellIds = new List<string>(), // Fighters don't cast spells
            ChosenAlignment = Alignment.LawfulGood
        };
        data.ComputeFinalStats();
        // 12 skill points at Int 10: 2 x 4 + 2 + 2 (PHB p.38)
        data.SkillRanks["Climb"] = 4;
        data.SkillRanks["Intimidate"] = 4;
        data.SkillRanks["Jump"] = 4;
        return data;
    }
}