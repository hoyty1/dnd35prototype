using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// Barbarian class definition (D&D 3.5 PHB).
/// Fierce warriors who channel primal rage for devastating combat prowess.
/// </summary>
public class BarbarianClass : ICharacterClass
{
    public string ClassName => "Barbarian";
    public string Description => "A ferocious warrior of great strength and toughness from the wild frontier.";

    // Core Stats
    public int HitDie => 12;
    public int BABAtLevel3 => 3; // Full BAB progression
    public int SkillPointsPerLevel => 4;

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
        "Listen",
        "Ride",
        "Survival",
        "Swim"
    };

    // Starting Equipment Defaults
    public int DefaultArmorBonus => 3;
    public int DefaultShieldBonus => 0;
    public int DefaultDamageDice => 12;

    // The half-orc barbarian package's armor, weapons and arrows (PHB p.26).
    public void SetupStartingEquipment(InventoryComponent inv)
    {
        ItemDatabase.Init();
        inv.CharacterInventory.DirectEquip(ItemDatabase.CloneItem(ItemIDs.STUDDED_LEATHER), EquipSlot.Armor);
        inv.CharacterInventory.DirectEquip(ItemDatabase.CloneItem(ItemIDs.GREATAXE), EquipSlot.RightHand);

        inv.CharacterInventory.AddItem(ItemDatabase.CloneItem(ItemIDs.SHORTBOW));
        inv.CharacterInventory.AddItem(ItemDatabase.CloneItem(ItemIDs.AMMO_ARROW));
        inv.CharacterInventory.AddItem(ItemDatabase.CloneItem(ItemIDs.DAGGER));
        Debug.Log("[Barbarian] Equipment: Studded Leather, Greataxe, Shortbow, Arrows (20), Dagger");
    }

    // Spellcasting
    public bool IsSpellcaster => false;

    // UI
    public Color TitleColor => new Color(0.9f, 0.4f, 0.3f);
    public Color ButtonColor => new Color(0.5f, 0.15f, 0.1f);
    public string InfoText => "Hit Die: d12 | BAB: full\nGood Saves: Fortitude\n\u2022 Rage (+4 STR/CON; 1/day, one more every 4 levels from L4)\nEquipment: Studded Leather, Greataxe";

    // Class Features
    // D&D 3.5e PHB p.24-26: Barbarians do NOT receive any automatic feats.
    // Rage, Fast Movement, Uncanny Dodge, etc. are class features, not feats.
    public void InitFeats(CharacterStats stats)
    {
        // No automatic feats for Barbarian — Rage, Fast Movement, etc. are class features.
        Debug.Log($"[Barbarian] {stats.CharacterName}: Barbarian has no automatic feats (Rage, Fast Movement are class features)");
    }

    /// <summary>
    /// Returns a pre-built level 3 Barbarian quick start character.
    /// Grok the Half-Orc Barbarian — focuses on STR, CON, DEX.
    /// </summary>
    public static CharacterCreationData GetQuickStartCharacter()
    {
        RaceDatabase.Init();
        var data = new CharacterCreationData
        {
            CharacterName = "Grok",
            RaceName = "Half-Orc",
            Race = RaceDatabase.GetRace("Half-Orc"),
            ClassName = "Barbarian",
            STR = 17, DEX = 13, CON = 16,
            INT = 8, WIS = 10, CHA = 6,
            SelectedFeats = new List<string> { "Power Attack", "Cleave" },
            BonusFeats = new List<string>(),
            SelectedSpellIds = new List<string>(), // Barbarians don't cast spells
            ChosenAlignment = Alignment.ChaoticNeutral
        };
        data.ComputeFinalStats();
        // 12 skill points at Int 6 (8 with the half-orc's -2): 2 x 4 + 2 + 2 (PHB p.24)
        data.SkillRanks["Climb"] = 6;
        data.SkillRanks["Listen"] = 6;
        return data;
    }
}
