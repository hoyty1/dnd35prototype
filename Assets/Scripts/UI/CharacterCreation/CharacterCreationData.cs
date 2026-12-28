using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Stores all data for a character being created through the character creation UI.
/// Used as a data transfer object between CharacterCreationUI and GameManager.
/// </summary>
[System.Serializable]
public class CharacterCreationData
{
    // Step 1: Rolled stats (6 values from 4d6 drop lowest)
    public int[] RolledStats = new int[6];

    // Step 2: Assigned stats
    public int STR, DEX, CON, INT, WIS, CHA;

    // Step 3: Race
    public string RaceName;
    public RaceData Race;

    // Step 4: Class
    public string ClassName; // "Fighter" or "Rogue"

    // Character level state for creation flow
    public int CharacterLevel = 3;
    public int TargetLevel = 3;

    // Step 4b: Alignment
    public Alignment ChosenAlignment = Alignment.None;

    // Step 4c: Deity (all classes, especially important for clerics)
    /// <summary>The deity ID chosen during character creation (e.g., "pelor").</summary>
    public string ChosenDeityId = "";

    // Step 4d: Domains (clerics only — choose 2 from deity's domain list)
    /// <summary>Domain names selected for a cleric (e.g., "Healing", "Good"). Max 2.</summary>
    public List<string> ChosenDomains = new List<string>();

    // Step 4e: Spontaneous Casting (clerics only)
    /// <summary>
    /// D&D 3.5e Spontaneous Casting type for clerics.
    /// Good clerics automatically get Cure, Evil clerics get Inflict.
    /// Neutral clerics (on Good/Evil axis) must choose during character creation.
    /// </summary>
    public SpontaneousCastingType SpontaneousCasting = SpontaneousCastingType.None;

    // Step 4f: Wizard specialization (wizard level 1 only)
    public WizardSpecialization WizardSpecialization = WizardSpecialization.CreateGeneralist();

    // Step 4g: Wizard familiar (wizard level 1 only)
    public WizardFamiliar WizardFamiliar = WizardFamiliar.CreateNone();

    // Step 4h: Ranger choices (PHB p.47-48): favored enemies by ranger level and the combat style from 2nd level
    // (RangerFeatureSelectionUI; copied to the character by RangerRules.ApplyCreationChoices, CHR-020).
    public FavoredEnemyData RangerFavoredEnemies = new FavoredEnemyData();
    public RangerCombatStyle RangerCombatStyleChoice = RangerCombatStyle.None;

    // Step 5: Skills
    public Dictionary<string, int> SkillRanks = new Dictionary<string, int>();
    /// <summary>Unspent skill points remaining after character creation allocation.
    /// These carry over into the class skill point pool for the first level-up.</summary>
    public int UnspentSkillPoints;

    // Step 5b: Feats
    public List<string> SelectedFeats = new List<string>();
    public List<string> BonusFeats = new List<string>(); // Fighter bonus feats
    public string WeaponFocusChoice = ""; // Legacy single weapon — still used by quickstart presets
    /// <summary>All weapons chosen for Weapon Focus during creation (one per feat instance).</summary>
    public List<string> WeaponFocusWeapons = new List<string>();
    public string SkillFocusChoice = "";

    // Step 5c: Spells (Wizard spellbook selection)
    /// <summary>SpellIds selected for Wizard spellbook during character creation.
    /// Clerics don't select — they have access to all Cleric spells.</summary>
    public List<string> SelectedSpellIds = new List<string>();

    // Step 5d: Spell Preparation (Wizard spell slot assignments)
    /// <summary>SpellIds prepared in each spell slot (in slot order: cantrip slots, then 1st, then 2nd).
    /// Empty string means the slot is empty. Used to initialize SpellcastingComponent slots.</summary>
    public List<string> PreparedSpellSlotIds = new List<string>();

    // Step 5e: Starting equipment (StartingKits, PHB p.24-58, p.111; gameplay loop steps 19 and 20), chosen in a campaign only.
    public KitKind Kit = KitKind.Legacy;
    /// <summary>The starting package taken (StartingPackage.Id), for <see cref="KitKind.Package"/>.</summary>
    public string PackageId;
    /// <summary>
    /// The gold (gp) that goes into the party's purse with the kit (GameManager.GiveStartingGold). In place of a package it is
    /// <see cref="RolledGold"/>; a package's own is rolled when the campaign begins.
    /// </summary>
    public int StartingGold;
    private readonly Dictionary<string, int> _rolledGoldByClass = new Dictionary<string, int>();
    /// <summary>
    /// What the dice gave this character as <see cref="ClassName"/> when he first asked for gold, 0 before that. It stays the
    /// same however often the player changes his mind, by way of another class too.
    /// </summary>
    public int RolledGold => ClassName != null && _rolledGoldByClass.TryGetValue(ClassName, out int gold) ? gold : 0;

    // Step 6: Name
    public string CharacterName = "";

    // Derived values (computed during review)
    public int FinalSTR, FinalDEX, FinalCON, FinalINT, FinalWIS, FinalCHA;
    /// <summary>Hit points at creation: CON once per Hit Die, minimum 1 per die (PHB p.9, p.23; CHR-001).</summary>
    public int HP;
    /// <summary>
    /// The value to pass as the CharacterStats constructor's baseHitDieHP: <see cref="HP"/> without the CON
    /// modifier per Hit Die, which the constructor adds back, so the built character has exactly <see cref="HP"/>.
    /// </summary>
    public int BaseHitDieHP;
    public int AC;
    public int AttackBonus;
    public int BAB;
    public int HitDie;
    public int BaseSpeed;

    /// <summary>He takes the class's starting package <paramref name="id"/>.</summary>
    public void TakePackage(string id)
    {
        Kit = KitKind.Package;
        PackageId = id;
    }

    /// <summary>He takes gold in place of a package (PHB p.111). The dice of a class are rolled once.</summary>
    public void TakeRolledGold()
    {
        Kit = KitKind.RolledGold;
        PackageId = null;
        if (RolledGold == 0)
            _rolledGoldByClass[ClassName] = StartingKits.RollGold(ClassName);
        StartingGold = RolledGold;
    }

    /// <summary>No kit is chosen: he takes another class. What he rolled as the old one is kept, should he come back to it.</summary>
    public void ForgetKit()
    {
        Kit = KitKind.Legacy;
        PackageId = null;
        StartingGold = 0;
    }

    /// <summary>Apply racial modifiers to compute final ability scores.</summary>
    public void ComputeFinalStats()
    {
        FinalSTR = STR + (Race != null ? Race.STRModifier : 0);
        FinalDEX = DEX + (Race != null ? Race.DEXModifier : 0);
        FinalCON = CON + (Race != null ? Race.CONModifier : 0);
        FinalINT = INT + (Race != null ? Race.INTModifier : 0);
        FinalWIS = WIS + (Race != null ? Race.WISModifier : 0);
        FinalCHA = CHA + (Race != null ? Race.CHAModifier : 0);

        int safeLevel = Mathf.Max(1, CharacterLevel);

        // Hit die and BAB from the class definition (CHR-002), as CharacterStats and CreatureClassEngine use them.
        HitDie = ClassProgression.GetHitDie(ClassName);
        BAB = ClassProgression.GetClassBaseAttackBonus(ClassName, safeLevel);

        // HP: maximum die at 1st level, the MM pooled average for the later dice (the Quick Start shortcut; owner interpretation
        // 2026-10-11, CRE-041), each die plus the CON modifier with a minimum of 1 (PHB p.9, p.23; CHR-001: CON once).
        int conMod = CharacterStats.GetModifier(FinalCON);
        HP = ClassProgression.CreationHitPoints(HitDie, conMod, safeLevel);
        BaseHitDieHP = HP - conMod * safeLevel;

        // Speed from race
        BaseSpeed = Race != null ? Race.BaseSpeedSquares : 6;
    }

    /// <summary>Get a formatted stat line with racial mods shown.</summary>
    public string GetFinalStatString(string label, int baseVal, int raceMod)
    {
        int final_ = baseVal + raceMod;
        int mod = CharacterStats.GetModifier(final_);
        string modStr = mod >= 0 ? $"+{mod}" : $"{mod}";
        string raceStr = raceMod != 0 ? $" ({(raceMod > 0 ? "+" : "")}{raceMod} racial)" : "";
        return $"{label}: {final_} ({modStr}){raceStr}";
    }
}
