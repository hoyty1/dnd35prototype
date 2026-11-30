using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// Adept NPC class (D&D 3.5e DMG p.107-108).
/// Village wise folk and hedge wizards. Divine spellcaster (WIS-based, 0-5th level),
/// familiar at 1st level, d6 HD, poor BAB, Will good save.
/// </summary>
public class AdeptClass : ICharacterClass
{
    public string ClassName => "Adept";
    public string Description => "A minor divine spellcaster found in primitive villages and remote communities. Casts spells through innate wisdom.";

    // Core Stats
    public int HitDie => 6;
    public int BABAtLevel3 => 1; // Poor BAB (0.5/level → 1 at L3 via floor(3*1/2)=1)
    public int SkillPointsPerLevel => 2;

    // Save Progressions
    public bool GoodFortitude => false;
    public bool GoodReflex => false;
    public bool GoodWill => true;

    // Class Skills (DMG p.107)
    public HashSet<string> ClassSkills { get; } = new HashSet<string>
    {
        "Knowledge (Arcana)",
        "Knowledge (Religion)",
        "Knowledge (Nature)",
        "Knowledge (History)",
        "Survival",
        "Listen",
        "Spot",
        "Search"
    };

    // Starting Equipment
    public int DefaultArmorBonus => 0; // No armor proficiency
    public int DefaultShieldBonus => 0;
    public int DefaultDamageDice => 6; // Quarterstaff

    public void SetupStartingEquipment(InventoryComponent inv)
    {
        ItemDatabase.Init();
        inv.CharacterInventory.DirectEquip(ItemDatabase.CloneItem(ItemIDs.QUARTERSTAFF), EquipSlot.RightHand);
        inv.CharacterInventory.AddItem(ItemDatabase.CloneItem(ItemIDs.DAGGER));
        inv.CharacterInventory.AddItem(ItemDatabase.CloneItem(ItemIDs.POTION_HEALING));
        Debug.Log("[Adept] Equipment: Quarterstaff, Dagger, Healing Potion");
    }

    // Spellcasting — prepared divine (WIS-based, 0-5th level)
    public bool IsSpellcaster => true;

    // UI — mystic purple/grey theme
    public Color TitleColor => new Color(0.5f, 0.35f, 0.6f);
    public Color ButtonColor => new Color(0.3f, 0.2f, 0.4f);
    public string InfoText => "Hit Die: d6 | BAB: Poor\nGood Save: Will\n• Divine spells (WIS, 0-5th)\n• Familiar at 1st level\n• NPC class";

    public void InitFeats(CharacterStats stats) { }

    // ─────────────────────────────────────────────
    // Adept Spell Progression (DMG p.107)
    // ─────────────────────────────────────────────

    // The adept's spells per day are SpellSlotTables' "Adept" table (DMG Table 4-2 p.107; batch 15 step 3), the one copy
    // the slots read; these helpers read it (-1 there is a dash).

    /// <summary>Get spells per day for a given adept level and spell level (0 for a dash).</summary>
    public static int GetSpellsPerDay(int adeptLevel, int spellLevel)
    {
        if (adeptLevel < 1 || adeptLevel > 20 || spellLevel < 0 || spellLevel > 5) return 0;
        return Mathf.Max(0, SpellSlotTables.PerDay(Name_, adeptLevel, spellLevel));
    }

    /// <summary>Can the adept access spells of this level?</summary>
    public static bool CanCastSpellLevel(int adeptLevel, int spellLevel)
    {
        if (adeptLevel < 1 || adeptLevel > 20 || spellLevel < 0 || spellLevel > 5) return false;
        return SpellSlotTables.PerDay(Name_, adeptLevel, spellLevel) >= 0;
    }

    /// <summary>Maximum spell level accessible at given adept level.</summary>
    public static int MaxSpellLevel(int adeptLevel)
        => Mathf.Max(0, SpellSlotTables.HighestSpellLevel(Name_, adeptLevel));

    private const string Name_ = "Adept";

    /// <summary>Adept gains a familiar at level 1 (DMG p.107).</summary>
    public static bool HasFamiliar(int adeptLevel) => adeptLevel >= 1;

    /// <summary>Whether the adept has Summon Familiar at this level (same as L2+ per DMG).</summary>
    public static bool HasSummonFamiliar(int adeptLevel) => adeptLevel >= 2;
}
