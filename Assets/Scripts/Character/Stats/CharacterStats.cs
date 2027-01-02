using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using Random = UnityEngine.Random;

/// <summary>
/// D&D 3.5 edition character stats system.
/// Holds the six core ability scores and derives all combat stats from them.
/// Now supports racial modifiers applied to base ability scores.
/// </summary>
public enum SpellcastingType
{
    None,
    Arcane,
    Divine
}

public enum EncumbranceLevel
{
    Light,
    Medium,
    Heavy,
    Overloaded
}

/// <summary>
/// Source of damage bonus for natural attacks.
/// </summary>
public enum DamageBonusSource
{
    None,
    Strength,
    StrengthHalf,
    StrengthOneAndHalf
}

[System.Serializable]
public class NaturalAttackDefinition
{
    public string Name = "Natural attack";
    public int DamageDice;
    public int DamageCount = 1;
    public int Count = 1;
    public DamageBonusSource BonusDamageSource = DamageBonusSource.Strength;
    /// <summary>Flat bonus damage added to this natural attack (e.g., magic fang).</summary>
    public int BonusDamage;
    public int Range = 1;
    public bool IsPrimary = true;
    public string PoisonOnHitId;

    /// <summary>
    /// Physical damage types this natural attack deals, as the Bludgeoning, Piercing and Slashing flags
    /// of <see cref="DamageBypassTag"/>. None (the default) means "by the attack's name", per the MM p.312
    /// list (<see cref="GetDefaultPhysicalDamageTypes"/>); set it for an attack that list does not name.
    /// Read through <see cref="GetPhysicalDamageTypes"/> by sunder (CMB-102), the Improved Grab grapple damage packet
    /// (CMB-148) and, since combat basics step 6 (CMB-140), every natural attack hit's damage packet
    /// (CharacterController.BuildWeaponHitPacket through WeaponDamageBreakdown.NaturalDamageTypes) and the AI's estimate.
    /// </summary>
    public DamageBypassTag PhysicalDamageTypes = DamageBypassTag.None;

    /// <summary>
    /// Whether this natural attack is made with a hand that could hold a weapon or a shield (combat basics step 6, CMB-077;
    /// MM p.311: a creature that combines a manufactured weapon with natural attacks uses only the natural weapons the
    /// weapon leaves free). Null (the default) reads the name (<see cref="DefaultUsesHand"/>); set it for a creature whose
    /// claws are not its weapon hands (the harpy's talons, MM p.151; the xill's second pair of arms, MM p.259).
    /// </summary>
    public bool? UsesHand;

    /// <summary>True when this attack needs a hand a held item could occupy: <see cref="UsesHand"/>, else by name.</summary>
    public bool UsesWeaponHand => UsesHand ?? DefaultUsesHand(Name);

    /// <summary>
    /// Delegated RAW reading (combat basics step 6, 2026-12-19): a claw or a slam is made with an arm's hand, so a held
    /// weapon or shield in that hand leaves it unusable (MM p.312 lists a claw as a sharp appendage and a slam as an
    /// appendage; the MM entries that combine both drop the claws a held weapon uses: the lizardfolk's club, shield and
    /// bite, MM p.169; the bearded devil's glaive or its claws, MM p.52; the hound archon's greatsword and bite, MM p.17).
    /// A tail slap, bite, gore, sting, tentacle, talon, wing, hoof, rake and the medusa's snakes use no hand.
    /// </summary>
    public static bool DefaultUsesHand(string attackName)
    {
        string name = GetBaseAttackName(attackName);
        if (name.Length == 0 || name.Contains("tail"))
            return false;
        return name.Contains("claw") || name.Contains("slam") || name == "slap";
    }

    /// <summary>
    /// A copy of this attack made as a secondary natural attack beside a manufactured weapon (MM p.311): secondary
    /// (-5 on the attack roll, -2 with Multiattack, <see cref="CharacterStats.GetNaturalAttackSequencePenalty"/>) even
    /// when it is normally the primary one, and half the Strength bonus on damage (MM p.312); an attack that adds no
    /// Strength keeps none.
    /// </summary>
    public NaturalAttackDefinition AsSecondaryBesideWeapon()
    {
        NaturalAttackDefinition copy = Clone();
        copy.IsPrimary = false;
        if (copy.BonusDamageSource != DamageBonusSource.None)
            copy.BonusDamageSource = DamageBonusSource.StrengthHalf;
        return copy;
    }

    // --- On-hit special effects (Tiers 1-3 monsters) ---
    /// <summary>Fort save DC for paralysis on hit (0 = no paralysis). Duration in rounds.</summary>
    public int ParalysisOnHitDC;
    public int ParalysisOnHitDurationRounds;

    /// <summary>Number of negative levels applied on hit (0 = none). Fort DC for removal next day.</summary>
    public int EnergyDrainOnHit;
    public int EnergyDrainRemovalDC;

    /// <summary>Ability drain on hit: type and amount (0 = none).</summary>
    public AbilityType AbilityDrainType = AbilityType.STR;
    public int AbilityDrainAmount;

    /// <summary>Disease exposure on hit (None = no disease).</summary>
    public DiseaseType DiseaseOnHitType = DiseaseType.FilthFever;
    public bool HasDiseaseOnHit;

    /// <summary>Fort save DC for petrification on hit (0 = no petrification).</summary>
    public int PetrificationOnHitDC;

    /// <summary>Bonus elemental damage on hit (e.g., Hell Hound's fiery bite).</summary>
    public int BonusElementalDamageDice;
    public int BonusElementalDamageCount;
    public DamageType BonusElementalDamageType = DamageType.Fire;

    /// <summary>Blood drain (Con damage per round while attached, e.g., Stirge).</summary>
    public bool HasBloodDrain;
    public int BloodDrainConDamagePerRound;

    private const DamageBypassTag PhysicalDamageMask = DamageBypassTag.Bludgeoning | DamageBypassTag.Piercing | DamageBypassTag.Slashing;

    /// <summary>The physical damage types of this attack: <see cref="PhysicalDamageTypes"/> when set, else by name (MM p.312).</summary>
    public DamageBypassTag GetPhysicalDamageTypes()
    {
        DamageBypassTag explicitTypes = PhysicalDamageTypes & PhysicalDamageMask;
        return explicitTypes != DamageBypassTag.None ? explicitTypes : GetDefaultPhysicalDamageTypes(Name);
    }

    /// <summary>
    /// Sunder needs a slashing or bludgeoning weapon (PHB p.158). A natural attack may sunder when it deals
    /// either (owner ruling 2026-10-08, CMB-102): bites, claws, talons, slams, slaps and tentacles can; gores
    /// and stings, which deal only piercing damage, cannot. An unarmed strike listed as a natural attack (no shipped
    /// entry since CRE-042: the NPC monks use the monk code) is bludgeoning (PHB p.116 Table 7-5), so it may sunder as a light weapon, as a PC's unarmed
    /// strike may (owner interpretation 2026-10-11, CMB-141).
    /// </summary>
    public bool CanSunder
        => (GetPhysicalDamageTypes() & (DamageBypassTag.Bludgeoning | DamageBypassTag.Slashing)) != DamageBypassTag.None;

    /// <summary>
    /// True for an entry named "Unarmed Strike" (data may list an unarmed strike as a natural attack; the NPC monks no longer do, CRE-042).
    /// It is bludgeoning (PHB p.116 Table 7-5) but not a natural weapon: disarm and sunder treat it as a light
    /// weapon (PHB p.155, p.158; owner interpretation 2026-10-11 for sunder, CMB-141), as for a PC's unarmed strike.
    /// </summary>
    public bool IsUnarmedStrike => GetBaseAttackName(Name) == "unarmed strike";

    /// <summary>The attack name in lower case without a parenthetical ("Bite (lion)" is "bite").</summary>
    private static string GetBaseAttackName(string attackName)
    {
        if (string.IsNullOrWhiteSpace(attackName))
            return string.Empty;

        string name = attackName.ToLowerInvariant();
        int parenthesis = name.IndexOf('(');
        if (parenthesis >= 0)
            name = name.Substring(0, parenthesis);
        return name.Trim();
    }

    /// <summary>
    /// Damage types of a natural attack by its name, from the MM p.312 list of natural weapon types: bite
    /// bludgeoning, piercing and slashing; claw or talon piercing and slashing (a rake is a claw attack); gore
    /// piercing (an antler or horn, so "horn" too); slap or slam bludgeoning (a tail slap too); sting piercing;
    /// tentacle bludgeoning. The MM dragon entry (p.68) describes a wing attack as a slam, so "wing" is
    /// bludgeoning, and an unarmed strike is bludgeoning (PHB p.116 Table 7-5; it sunders as a light weapon,
    /// <see cref="IsUnarmedStrike"/>). Names the MM p.312 list does not cover, where the creature's MM entry gives no
    /// type either (owner interpretation 2026-10-11, CMB-138): a hoof and a head butt are bludgeoning, quills
    /// piercing, a snake attack (the medusa's snakes) is a bite (bludgeoning, piercing and slashing), and a chain
    /// (the chain devil's) slashing. A creature whose MM entry states a type sets <see cref="PhysicalDamageTypes"/>
    /// in the data. Matched case-insensitively on the name without a parenthetical ("Bite (lion)"). Any other name
    /// returns None: touches, rays and other attacks that deal no physical damage.
    /// </summary>
    public static DamageBypassTag GetDefaultPhysicalDamageTypes(string attackName)
    {
        string name = GetBaseAttackName(attackName);
        if (name.Length == 0)
            return DamageBypassTag.None;

        if (name.Contains("bite"))
            return DamageBypassTag.Bludgeoning | DamageBypassTag.Piercing | DamageBypassTag.Slashing;
        if (name.Contains("claw") || name.Contains("talon") || name == "rake")
            return DamageBypassTag.Piercing | DamageBypassTag.Slashing;
        if (name.Contains("gore") || name == "horn" || name.Contains("sting"))
            return DamageBypassTag.Piercing;
        if (name.Contains("slam") || name.Contains("slap") || name.Contains("tentacle")
            || name == "wing" || name == "wings" || name == "unarmed strike")
            return DamageBypassTag.Bludgeoning;

        // Owner interpretation 2026-10-11 (CMB-138): names the MM p.312 list does not cover.
        if (name == "hoof" || name == "hooves" || name == "head butt" || name == "headbutt")
            return DamageBypassTag.Bludgeoning;
        if (name == "quill" || name == "quills")
            return DamageBypassTag.Piercing;
        if (name == "snake" || name == "snakes")
            return DamageBypassTag.Bludgeoning | DamageBypassTag.Piercing | DamageBypassTag.Slashing;
        if (name == "chain" || name == "chains")
            return DamageBypassTag.Slashing;

        return DamageBypassTag.None;
    }

    /// <summary>
    /// This attack's Strength share of damage (MM p.312): the full modifier, 1/2 the bonus for a secondary attack, 1-1/2
    /// times the bonus for a sole natural attack, rounded down. A Strength penalty is never halved or multiplied: it
    /// applies in full, as on a weapon's off-hand or two-handed damage (PHB p.113-114, p.134; owner interpretation
    /// 2026-10-11, CMB-161; the same helper as <see cref="CharacterStats.GetWeaponDamageModifier"/>).
    /// </summary>
    public int GetDamageBonus(int strengthModifier)
    {
        switch (BonusDamageSource)
        {
            case DamageBonusSource.Strength:
                return strengthModifier;
            case DamageBonusSource.StrengthHalf:
                return CombatCalculationService.ApplyStrDamageMultiplier(strengthModifier, 0.5f);
            case DamageBonusSource.StrengthOneAndHalf:
                return CombatCalculationService.ApplyStrDamageMultiplier(strengthModifier, 1.5f);
            case DamageBonusSource.None:
            default:
                return 0;
        }
    }

    public NaturalAttackDefinition Clone()
    {
        return new NaturalAttackDefinition
        {
            Name = Name,
            DamageDice = DamageDice,
            DamageCount = Mathf.Max(1, DamageCount),
            Count = Mathf.Max(1, Count),
            BonusDamageSource = BonusDamageSource,
            Range = Mathf.Max(1, Range),
            IsPrimary = IsPrimary,
            PoisonOnHitId = PoisonOnHitId,
            PhysicalDamageTypes = PhysicalDamageTypes,
            UsesHand = UsesHand,
            ParalysisOnHitDC = ParalysisOnHitDC,
            ParalysisOnHitDurationRounds = ParalysisOnHitDurationRounds,
            EnergyDrainOnHit = EnergyDrainOnHit,
            EnergyDrainRemovalDC = EnergyDrainRemovalDC,
            AbilityDrainType = AbilityDrainType,
            AbilityDrainAmount = AbilityDrainAmount,
            DiseaseOnHitType = DiseaseOnHitType,
            HasDiseaseOnHit = HasDiseaseOnHit,
            PetrificationOnHitDC = PetrificationOnHitDC,
            BonusElementalDamageDice = BonusElementalDamageDice,
            BonusElementalDamageCount = BonusElementalDamageCount,
            BonusElementalDamageType = BonusElementalDamageType,
            HasBloodDrain = HasBloodDrain,
            BloodDrainConDamagePerRound = BloodDrainConDamagePerRound
        };
    }
}

[System.Serializable]
public class ClassLevelEntry
{
    public string ClassName;
    public int Level;

    public ClassLevelEntry() { }

    public ClassLevelEntry(string className, int level)
    {
        ClassName = className;
        Level = Mathf.Max(1, level);
    }
}

[System.Serializable]
public class ClassHitPointEntry
{
    public string ClassName;
    public int CharacterLevel;
    public int HitDie;
    public int Roll;
    public int ConstitutionBonus;
    public int TotalGain;
}

[System.Serializable]
public class CharacterStats
{
    /// <summary>
    /// Sentinel for abilities that are naturally absent in D&D 3.5e (displayed as "—").
    /// Distinct from a real score of 0 (which causes severe incapacitation).
    /// </summary>
    public const int NO_SCORE = -1;

    // ========== IDENTITY ==========
    public string CharacterName;
    public int Level;

    [Header("Multiclassing")]
    public List<ClassLevelEntry> ClassLevels = new List<ClassLevelEntry>();

    /// <summary>
    /// Cached class-level lookups. Built lazily on first GetClassLevel() call
    /// after EnsureMulticlassDataInitialized(). Invalidated by InvalidateClassLevelCache().
    /// Keys are lower-cased class names for O(1) lookup.
    /// </summary>
    private Dictionary<string, int> _classLevelCache;

    public string FavoredClass;
    /// <summary>
    /// The part of every XP award an uneven multiclass character loses, in percent (PHB p.60; <see cref="MulticlassXpRules"/>), by
    /// the classes he has now. Racial Hit Dice and an innate caster level are no classes (MM p.309).
    /// </summary>
    public int XpPenaltyPercent => MulticlassXpRules.PenaltyPercent(ClassLevels?.Where(c => !IsRacialHitDiceStandInEntry(c)), FavoredClass);
    public bool HasXPPenalty => XpPenaltyPercent > 0;
    public int PendingLevelUps;

    /// <summary>
    /// Unspent level-up skill points tracked separately per class name.
    /// Example keys: "Fighter", "Wizard".
    /// </summary>
    public Dictionary<string, int> classSkillPointPools = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    public List<ClassHitPointEntry> HitPointGainsByClassLevel = new List<ClassHitPointEntry>();

    /// <summary>
    /// How many of this character's averaged Hit Dice carry a half point (every Hit Die size is even, so every averaged
    /// die): the dice after 1st level of a character built above 1st level, plus each level-up in the Average mode.
    /// Averaged dice form one pool rounded down once, the MM pooled average (owner interpretation 2026-10-11, CRE-041;
    /// <see cref="ClassProgression.PooledAverageHitDice"/>), so an averaged d8 gives 4 and 5 by turns.
    /// </summary>
    public int AveragedHalfPointHitDice;

    [Header("Experience")]
    public int ExperiencePoints = 0;

    /// <summary>
    /// The creature's own money, empty unless something gives it some. A member of the party pays from the party's purse
    /// instead: ask <see cref="PurseOf.Of"/>, never this, for the purse that pays (gameplay loop step 16, ITM-029).
    /// </summary>
    public Purse OwnPurse { get; } = new Purse();

    public string CharacterClass; // e.g., "Fighter", "Rogue", "Warrior"
    public string SourceNpcDefinitionId;

    /// <summary>
    /// The base creature id of an NPC (NPCDefinition.BaseCreatureId, else its definition id; null for a PC): a creature's
    /// "kind" for the gaze rule's own-kind immunity (MM p.310; GazeRules, batch 16 step 12). Set with
    /// <see cref="SourceNpcDefinitionId"/> by GameManager's NPC setup.
    /// </summary>
    public string BaseCreatureId;

    /// <summary>
    /// D&D 3.5e Challenge Rating for monsters/NPCs (fractional values stored as strings, e.g. "1/3").
    /// Null/empty for PCs and custom non-CR-tagged entries.
    /// </summary>
    public string ChallengeRating;
    public string ChallengeRatingDisplay => ChallengeRatingUtils.Format(ChallengeRating);

    /// <summary>
    /// True for an NPC's animal companion (NPCDefinition.CompanionOfNpc, batch 15 step 8, DC8): its CR is part of the NPC's
    /// (DMG p.116-117), so the XP awards skip it. Set at spawn on the fresh stats, so a reused slot never keeps it (CRE-046).
    /// </summary>
    public bool CompanionOfNpc;

    public Alignment CharacterAlignment = Alignment.None;

    /// <summary>Full alignment name for display (e.g., "Lawful Good").</summary>
    public string AlignmentName => AlignmentHelper.GetFullName(CharacterAlignment);

    /// <summary>Alignment abbreviation (e.g., "LG").</summary>
    public string AlignmentAbbr => AlignmentHelper.GetAbbreviation(CharacterAlignment);

    // ========== DEITY & DOMAINS ==========

    /// <summary>ID of the character's chosen deity (e.g., "pelor"). Empty if none.</summary>
    public string DeityId = "";

    /// <summary>Names of the cleric's chosen domains (e.g., ["Healing", "Good"]). Empty for non-clerics.</summary>
    public System.Collections.Generic.List<string> ChosenDomains = new System.Collections.Generic.List<string>();

    /// <summary>
    /// D&D 3.5e Spontaneous Casting type for clerics.
    /// Cure = can convert prepared spells to cure spells.
    /// Inflict = can convert prepared spells to inflict spells.
    /// None = not a cleric or not set.
    /// </summary>
    public SpontaneousCastingType SpontaneousCasting = SpontaneousCastingType.None;

    /// <summary>Get the DeityData for this character's deity, or null.</summary>
    public DeityData Deity
    {
        get
        {
            if (string.IsNullOrEmpty(DeityId)) return null;
            DeityDatabase.Init();
            return DeityDatabase.GetDeity(DeityId);
        }
    }

    /// <summary>Display name of the deity, or "None".</summary>
    public string DeityName
    {
        get
        {
            var d = Deity;
            return d != null ? d.Name : "None";
        }
    }

    /// <summary>Domains display string (e.g., "Healing, Good").</summary>
    public string DomainsDisplay => ChosenDomains.Count > 0 ? string.Join(", ", ChosenDomains) : "None";

    /// <summary>Check if this character has a specific domain.</summary>
    public bool HasDomain(string domainName)
    {
        if (string.IsNullOrEmpty(domainName) || ChosenDomains == null) return false;
        for (int i = 0; i < ChosenDomains.Count; i++)
        {
            if (string.Equals(ChosenDomains[i], domainName, System.StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Check if this character has the Magic domain.
    /// D&D 3.5e PHB: "Use spell completion and spell trigger items as a wizard of half your cleric level."
    /// </summary>
    public bool HasMagicDomain => HasDomain("Magic");

    /// <summary>
    /// Get the effective wizard level granted by the Magic domain power.
    /// D&D 3.5e PHB: cleric level ÷ 2 (integer division, minimum 1 if cleric level > 0).
    /// Used for caster level checks when using arcane spell completion/trigger items.
    /// </summary>
    public int MagicDomainEffectiveWizardLevel
    {
        get
        {
            if (!HasMagicDomain) return 0;
            int clericLevel = GetClassLevel("Cleric");
            if (clericLevel <= 0) return 0;
            return Mathf.Max(1, clericLevel / 2);
        }
    }

    // ========== WIZARD SPECIALIZATION & FAMILIAR ==========
    public WizardSpecialization WizardSpecialization = WizardSpecialization.CreateGeneralist();
    public WizardFamiliar WizardFamiliar = WizardFamiliar.CreateNone();

    public bool IsWizardSpecialist => WizardSpecialization != null && !WizardSpecialization.IsGeneralist;

    public bool IsSpellFromProhibitedSchool(SpellData spell)
    {
        if (spell == null || WizardSpecialization == null || WizardSpecialization.IsGeneralist)
            return false;

        string school = WizardSpecialization.NormalizeSchoolName(spell.School);
        return WizardSpecialization.IsProhibitedSchool(school);
    }

    public string WizardSpecializationDisplay => IsWizardSpecialist ? WizardSpecialization.GetSpecialistTitle() : "Generalist";

    public string WizardProhibitedSchoolsDisplay
    {
        get
        {
            if (!IsWizardSpecialist || WizardSpecialization.prohibitedSchools == null || WizardSpecialization.prohibitedSchools.Count == 0)
                return "None";
            return string.Join(", ", WizardSpecialization.prohibitedSchools);
        }
    }

    public string WizardFamiliarDisplay
    {
        get
        {
            if (WizardFamiliar == null || !WizardFamiliar.hasFamiliar || string.IsNullOrWhiteSpace(WizardFamiliar.familiarType))
                return "None";

            WizardFamiliar.EnsureBonusesInitialized();
            string bonusText = WizardFamiliar.serializedBonuses != null && WizardFamiliar.serializedBonuses.Count > 0
                ? string.Join(", ", WizardFamiliar.serializedBonuses.Select(b => $"{(b.value >= 0 ? "+" : string.Empty)}{b.value} {b.key}"))
                : "special bonus";
            return $"{WizardFamiliar.familiarType} ({bonusText})";
        }
    }

    public void ApplyWizardFamiliar(WizardFamiliar familiar)
    {
        int oldHpBonus = WizardFamiliar != null ? WizardFamiliar.HitPointBonus : 0;

        WizardFamiliar = familiar ?? WizardFamiliar.CreateNone();
        WizardFamiliar.RebuildBonuses();

        int newHpBonus = WizardFamiliar.HitPointBonus;
        int delta = newHpBonus - oldHpBonus;
        if (delta != 0)
            CurrentHP = Mathf.Clamp(CurrentHP + delta, -10, TotalMaxHP);
    }

    public void EnsureMulticlassDataInitialized()
    {
        // Invalidate cache — this method may add/remove entries
        _classLevelCache = null;

        if (ClassLevels == null)
            ClassLevels = new List<ClassLevelEntry>();

        if (ClassLevels.Count == 0)
        {
            string fallbackClass = !string.IsNullOrWhiteSpace(CharacterClass) ? CharacterClass : "Fighter";
            ClassLevels.Add(new ClassLevelEntry(fallbackClass, Mathf.Max(1, Level)));
        }

        for (int i = ClassLevels.Count - 1; i >= 0; i--)
        {
            ClassLevelEntry entry = ClassLevels[i];
            if (entry == null || string.IsNullOrWhiteSpace(entry.ClassName) || entry.Level <= 0)
                ClassLevels.RemoveAt(i);
        }

        if (ClassLevels.Count == 0)
            ClassLevels.Add(new ClassLevelEntry(!string.IsNullOrWhiteSpace(CharacterClass) ? CharacterClass : "Fighter", Mathf.Max(1, Level)));

        // The innate spellcasting entry (a dragon's sorcerer caster level, MM p.68-69) is a caster level, not class levels,
        // so it adds nothing to Level (CRE-016): a dragon's Level stays its Hit Dice.
        int total = 0;
        for (int i = 0; i < ClassLevels.Count; i++)
        {
            if (IsInnateSpellcastingEntry(ClassLevels[i]))
                continue;
            total += Mathf.Max(1, ClassLevels[i].Level);
        }

        int pending = Mathf.Max(0, PendingLevelUps);
        Level = Mathf.Max(1, total + pending);

        if (string.IsNullOrWhiteSpace(CharacterClass) || !ClassLevels.Any(c => string.Equals(c.ClassName, CharacterClass, StringComparison.OrdinalIgnoreCase)))
            CharacterClass = ClassLevels[0].ClassName;

        if (string.IsNullOrWhiteSpace(FavoredClass) && Race != null)
            FavoredClass = Race.FavoredClass;

        if (WizardSpecialization == null)
            WizardSpecialization = WizardSpecialization.CreateGeneralist();
        WizardSpecialization.Normalize();

        if (WizardFamiliar == null)
            WizardFamiliar = WizardFamiliar.CreateNone();
        WizardFamiliar.EnsureBonusesInitialized();

        EnsureClassSkillPointPoolsInitialized();
    }

    public void EnsureClassSkillPointPoolsInitialized()
    {
        if (classSkillPointPools == null)
            classSkillPointPools = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        // Ensure known classes always have an explicit entry for backwards-compatible defaults.
        for (int i = 0; i < ClassLevels.Count; i++)
        {
            ClassLevelEntry classLevel = ClassLevels[i];
            if (classLevel == null || string.IsNullOrWhiteSpace(classLevel.ClassName))
                continue;

            if (!classSkillPointPools.ContainsKey(classLevel.ClassName))
                classSkillPointPools[classLevel.ClassName] = 0;
            else
                classSkillPointPools[classLevel.ClassName] = Mathf.Max(0, classSkillPointPools[classLevel.ClassName]);
        }
    }

    public int GetClassSkillPointPool(string className)
    {
        if (string.IsNullOrWhiteSpace(className))
            return 0;

        EnsureClassSkillPointPoolsInitialized();
        return classSkillPointPools.TryGetValue(className, out int points) ? Mathf.Max(0, points) : 0;
    }

    public void SetClassSkillPointPool(string className, int value)
    {
        if (string.IsNullOrWhiteSpace(className))
            return;

        EnsureClassSkillPointPoolsInitialized();
        classSkillPointPools[className] = Mathf.Max(0, value);
    }

    public int GetClassLevel(string className)
    {
        if (TruthProbe.On) TruthProbe.Read(this, TruthKind.Class);
        if (string.IsNullOrWhiteSpace(className))
            return 0;

        EnsureMulticlassDataInitialized();

        // Build cache on first access (or after invalidation)
        if (_classLevelCache == null)
            RebuildClassLevelCache();

        return _classLevelCache.TryGetValue(className.ToLowerInvariant(), out int level) ? level : 0;
    }

    public bool HasClass(string className) => GetClassLevel(className) > 0;

    /// <summary>
    /// Rebuild the class-level cache from the current ClassLevels list.
    /// Called lazily by GetClassLevel() and explicitly after class changes.
    /// </summary>
    private void RebuildClassLevelCache()
    {
        _classLevelCache = new Dictionary<string, int>(ClassLevels.Count, StringComparer.Ordinal);
        for (int i = 0; i < ClassLevels.Count; i++)
        {
            ClassLevelEntry entry = ClassLevels[i];
            if (entry != null && !string.IsNullOrWhiteSpace(entry.ClassName))
            {
                string key = entry.ClassName.ToLowerInvariant();
                _classLevelCache[key] = Mathf.Max(0, entry.Level);
            }
        }
    }

    /// <summary>
    /// Invalidate the class-level cache. Must be called whenever ClassLevels is modified
    /// (add, remove, level-up, etc.). Next GetClassLevel() call will rebuild automatically.
    /// </summary>
    public void InvalidateClassLevelCache()
    {
        _classLevelCache = null;
    }

    public string ClassSummary
    {
        get
        {
            EnsureMulticlassDataInitialized();
            return string.Join(" / ", ClassLevels
                .Where(c => c != null && !string.IsNullOrWhiteSpace(c.ClassName) && c.Level > 0)
                .Select(c => $"{c.ClassName} {c.Level}"));
        }
    }

    public string ClassSummaryWithWizardSpecialization
    {
        get
        {
            EnsureMulticlassDataInitialized();
            return string.Join(" / ", ClassLevels
                .Where(c => c != null && !string.IsNullOrWhiteSpace(c.ClassName) && c.Level > 0)
                .Select(c =>
                {
                    string classLabel = $"{c.ClassName} {c.Level}";
                    if (string.Equals(c.ClassName, "Wizard", StringComparison.OrdinalIgnoreCase) && IsWizardSpecialist)
                        classLabel += $" ({WizardSpecialization.GetSpecialistTitle()})";
                    return classLabel;
                }));
        }
    }

    /// <summary>Whether this character is a Rogue (eligible for sneak attack).</summary>
    public bool IsRogue => HasClass("Rogue");

    /// <summary>Whether this character is a Monk.</summary>
    public bool IsMonk => HasClass("Monk");

    /// <summary>Whether this character is a Barbarian.</summary>
    public bool IsBarbarian => HasClass("Barbarian");

    /// <summary>Whether this character is a Wizard.</summary>
    public bool IsWizard => HasClass("Wizard");

    /// <summary>Whether this character is a Cleric.</summary>
    public bool IsCleric => HasClass("Cleric");

    /// <summary>Whether this character is a Paladin.</summary>
    public bool IsPaladin => HasClass("Paladin");

    /// <summary>Whether this character is a Sorcerer.</summary>
    public bool IsSorcerer => HasClass("Sorcerer");

    /// <summary>Whether this character is a Fighter.</summary>
    public bool IsFighter => HasClass("Fighter");

    /// <summary>Whether this character is a Ranger.</summary>
    public bool IsRanger => HasClass("Ranger");

    /// <summary>Whether this character is a Bard.</summary>
    public bool IsBard => HasClass("Bard");

    /// <summary>Whether this character is a Druid.</summary>
    public bool IsDruid => HasClass("Druid");

    // ── NPC Class Checks ──
    /// <summary>Whether this character is an Adept.</summary>
    public bool IsAdept => HasClass("Adept");
    /// <summary>Whether this character is an Aristocrat.</summary>
    public bool IsAristocrat => HasClass("Aristocrat");
    /// <summary>Whether this character is a Commoner.</summary>
    public bool IsCommoner => HasClass("Commoner");
    /// <summary>Whether this character is an Expert.</summary>
    public bool IsExpert => HasClass("Expert");
    /// <summary>Whether this character is a Warrior.</summary>
    public bool IsWarrior => HasClass("Warrior");

    /// <summary>Whether this character has any NPC class (Adept, Aristocrat, Commoner, Expert, Warrior).</summary>
    public bool HasNPCClass => IsAdept || IsAristocrat || IsCommoner || IsExpert || IsWarrior;

    // ── ECL Tracking ──
    /// <summary>ECL tracker for creatures with racial HD and/or level adjustment.</summary>
    public ECLTracker ECL;

    /// <summary>Level adjustment (e.g., Drow +2). 0 for standard races.</summary>
    public int LevelAdjustment;

    /// <summary>Effective Character Level accounting for racial HD and level adjustment.</summary>
    public int EffectiveCharacterLevel => ECL != null ? ECL.ECL : Level;

    // ─────────────────────────────────────────────
    // Bard Class Features (PHB p.26-29)
    // ─────────────────────────────────────────────

    /// <summary>Bard's bardic music tracking data. Lazily initialized on first access via EnsureBardicMusicInitialized().</summary>
    public BardicMusicData BardBardicMusic;

    /// <summary>
    /// Ensures BardBardicMusic is created and up-to-date for a bard character: bard level, Charisma modifier and Perform
    /// ranks (each ability needs a minimum, PHB p.29; BardicMusicRules). Safe to call repeatedly.
    /// </summary>
    public void EnsureBardicMusicInitialized()
    {
        if (!IsBard) return;
        int bardLevel = GetClassLevel("Bard");
        if (bardLevel < 1) return;

        int performRanks = Skills != null && Skills.TryGetValue("Perform", out Skill perform) && perform != null ? perform.Ranks : 0;
        if (BardBardicMusic == null)
        {
            BardBardicMusic = new BardicMusicData();
            BardBardicMusic.Initialize(bardLevel, CHAMod, performRanks);
            Debug.Log($"[CharacterStats] Initialized BardicMusicData for {CharacterName} (Bard L{bardLevel}, CHA mod {CHAMod}, Perform {performRanks})");
        }
        else
        {
            // Re-sync level, CHA and ranks in case of level-up or buff changes
            BardBardicMusic.Initialize(bardLevel, CHAMod, performRanks);
        }
    }

    /// <summary>Whether this character is currently receiving Inspire Courage from a bard ally.</summary>
    public bool HasInspireCourageBonus;

    /// <summary>The magnitude of the Inspire Courage bonus currently applied.</summary>
    public int AppliedInspireCourageValue;

    /// <summary>Ledger key (owner and stacking source) of Inspire Courage: two bards' songs are the same effect and do not stack.</summary>
    public const string InspireCourageBonusSource = "inspire_courage";

    /// <summary>Ledger key of the charge's +2 bonus on the attack roll (untyped, PHB p.154), set for a pounce's full attack.</summary>
    public const string ChargeBonusSource = "charge";

    /// <summary>
    /// Apply Inspire Courage's morale bonus (PHB p.29): on attack and weapon damage rolls through <see cref="Bonuses"/>
    /// (morale, so it does not stack with Bless or Heroism), and on saves against charm and fear effects only, which
    /// <see cref="SaveRules"/> adds for such a save (<see cref="AppliedInspireCourageValue"/>).
    /// </summary>
    public void ApplyInspireCourage(int bonus)
    {
        if (HasInspireCourageBonus) return; // Already has the bonus
        Bonuses.Set(InspireCourageBonusSource, BonusTarget.AttackRoll, BonusType.Morale, bonus, "Inspire Courage");
        Bonuses.Set(InspireCourageBonusSource, BonusTarget.WeaponDamage, BonusType.Morale, bonus, "Inspire Courage");
        HasInspireCourageBonus = true;
        AppliedInspireCourageValue = bonus;
        Debug.Log($"[BardicMusic] Applied Inspire Courage +{bonus} to {CharacterName} (Atk/Dmg/Save)");
    }

    /// <summary>
    /// Sets the Inspire Courage morale bonus to <paramref name="bonus"/> (the best song this creature hears; two bards'
    /// songs are one effect and do not stack, PHB p.171), or removes it at 0 (BardicMusicRules.RefreshInspireCourage).
    /// </summary>
    public void SetInspireCourage(int bonus)
    {
        if (bonus <= 0)
        {
            RemoveInspireCourage();
            return;
        }
        if (HasInspireCourageBonus && AppliedInspireCourageValue == bonus)
            return;
        Bonuses.RemoveOwner(InspireCourageBonusSource);
        HasInspireCourageBonus = false;
        ApplyInspireCourage(bonus);
    }

    /// <summary>
    /// Remove Inspire Courage morale bonuses from this character.
    /// </summary>
    public void RemoveInspireCourage()
    {
        if (!HasInspireCourageBonus) return;
        Bonuses.RemoveOwner(InspireCourageBonusSource);
        HasInspireCourageBonus = false;
        Debug.Log($"[BardicMusic] Removed Inspire Courage from {CharacterName}");
        AppliedInspireCourageValue = 0;
    }

    /// <summary>
    /// Bard's bardic knowledge (PHB p.28: d20 + bard level + Int modifier). Data only: the game has no lore check to make
    /// with it (CHR-020). Kept in step by <see cref="EnsureBardicKnowledgeInitialized"/>.
    /// </summary>
    public BardicKnowledgeData BardBardicKnowledge;

    /// <summary>Creates or re-syncs <see cref="BardBardicKnowledge"/> for a bard (level and Int modifier).</summary>
    public BardicKnowledgeData EnsureBardicKnowledgeInitialized()
    {
        int bardLevel = GetClassLevel("Bard");
        if (bardLevel < 1)
            return null;
        BardBardicKnowledge ??= new BardicKnowledgeData();
        BardBardicKnowledge.Initialize(bardLevel, INTMod);
        return BardBardicKnowledge;
    }

    /// <summary>Bardic Music uses per day = bard level (PHB p.29).</summary>
    public int BardicMusicUsesPerDay => IsBard ? BardClass.BardicMusicUsesPerDay(GetClassLevel("Bard")) : 0;

    /// <summary>Inspire Courage morale bonus at current bard level (PHB p.29).</summary>
    public int InspireCourageBonus => IsBard ? BardClass.InspireCourageBonus(GetClassLevel("Bard")) : 0;

    /// <summary>The bard's Suggestion DC = 10 + half bard level + CHA mod (PHB p.29); Fascinate's DC is the Perform check.</summary>
    public int BardicMusicDC => IsBard ? BardClass.BardicMusicDC(GetClassLevel("Bard"), CHAMod) : 0;

    /// <summary>Bardic Knowledge modifier = bard level + INT modifier (PHB p.28).</summary>
    public int BardicKnowledgeModifier => IsBard ? BardClass.BardicKnowledgeModifier(GetClassLevel("Bard"), INTMod) : 0;

    /// <summary>Maximum Fascinate targets at current bard level (PHB p.29).</summary>
    public int FascinateTargets => IsBard ? BardClass.FascinateTargets(GetClassLevel("Bard")) : 0;

    // ─────────────────────────────────────────────
    // Druid Class Features (PHB p.33-37)
    // ─────────────────────────────────────────────

    /// <summary>
    /// The wild shape in effect (what the creature was before it took the form), or null in its own form
    /// (WildShapeRules, PHB p.37; CHR-020). A new spawn has a new CharacterStats, so it starts null.
    /// </summary>
    [NonSerialized] public WildShapeState ActiveWildShape;

    /// <summary>
    /// The Alter Self form in effect (what the creature was before it took the form), or null in its own form
    /// (AlterSelfRules, PHB p.197; SPL-135). A new spawn has a new CharacterStats, so it starts null.
    /// </summary>
    [NonSerialized] public AlterSelfState ActiveAlterSelf;

    /// <summary>Wild shapes taken today (WildShapeRules.UsesLeft); the post-combat rest resets it.</summary>
    public int WildShapeUsesToday;

    /// <summary>Druid's animal companion data. Uses the full druid level (a ranger's is one-half his ranger level, PHB p.48).</summary>
    public AnimalCompanionData DruidAnimalCompanion;

    /// <summary>Nature Sense (L1): +2 Knowledge (Nature) and Survival (PHB p.35).</summary>
    public int DruidNatureSenseBonus => IsDruid ? DruidClass.NatureSenseBonus : 0;

    /// <summary>Whether this druid has Wild Shape (L5+, PHB p.37).</summary>
    public bool HasWildShape => IsDruid && DruidClass.HasWildShape(GetClassLevel("Druid"));

    /// <summary>Wild Shape uses per day at current druid level.</summary>
    public int WildShapeUsesPerDay => IsDruid ? DruidClass.WildShapeUsesPerDay(GetClassLevel("Druid")) : 0;

    /// <summary>Trackless Step at level 3 (PHB p.36): leaves no trail in natural surroundings.</summary>
    public bool HasTracklessStep => IsDruid && DruidClass.HasTracklessStep(GetClassLevel("Druid"));

    /// <summary>Resist Nature's Lure at level 4 (PHB p.37): +4 on saves against the spell-like abilities of fey (SaveRules).</summary>
    public bool HasResistNaturesLure => IsDruid && DruidClass.HasResistNaturesLure(GetClassLevel("Druid"));

    /// <summary>Resist Nature's Lure save bonus (+4, PHB p.37).</summary>
    public int ResistNaturesLureBonus => HasResistNaturesLure ? DruidClass.ResistNaturesLureBonus : 0;

    /// <summary>Venom Immunity at level 9 (PHB p.37): immune to all poisons.</summary>
    public bool HasVenomImmunity => IsDruid && DruidClass.HasVenomImmunity(GetClassLevel("Druid"));

    /// <summary>A Thousand Faces at level 13 (PHB p.37): alter self at will.</summary>
    public bool HasAThousandFaces => IsDruid && DruidClass.HasAThousandFaces(GetClassLevel("Druid"));

    /// <summary>Timeless Body at level 15 (PHB p.37): no aging penalties.</summary>
    public bool HasTimelessBody => IsDruid && DruidClass.HasTimelessBody(GetClassLevel("Druid"));

    /// <summary>Druid's effective level for animal companion = full druid level.</summary>
    public int DruidEffectiveLevel => IsDruid ? DruidClass.GetEffectiveDruidLevel(GetClassLevel("Druid")) : 0;

    // ─────────────────────────────────────────────
    // Ranger Class Features (PHB p.46-48)
    // ─────────────────────────────────────────────

    /// <summary>Ranger class level (0 for a creature without ranger levels).</summary>
    public int RangerLevel => GetClassLevel("Ranger");

    /// <summary>
    /// The ranger's favored enemies and their bonuses (PHB p.47; RangerRules, CHR-020): set from the creation record
    /// (RangerRules.ApplyCreationChoices), the level-up choice (RangerFeatureSelectionUI) or the NPC definition
    /// (RangerRules.ApplyNpcChoices). Null for a creature that never had ranger levels.
    /// </summary>
    public FavoredEnemyData RangerFavoredEnemies;

    /// <summary>
    /// The ranger's combat style (PHB p.48). Its feats are never added to <see cref="Feats"/>: <see cref="HasFeat"/>
    /// treats the ranger as having them while he wears light or no armor (RangerRules.CombatStyleTreatsAsHavingFeat).
    /// </summary>
    public CombatStyleData RangerCombatStyle;

    /// <summary>Ranger's animal companion data. No companion exists in play yet (CHR-020).</summary>
    public AnimalCompanionData RangerAnimalCompanion;

    /// <summary>
    /// A skill check modifier against <paramref name="creature"/>: <see cref="GetSkillBonus"/> plus the ranger's favored
    /// enemy bonus on Bluff, Listen, Sense Motive, Spot and Survival against a creature of a favored type (PHB p.47).
    /// </summary>
    public int GetSkillBonusAgainst(string skillName, CharacterStats creature)
    {
        int total = GetSkillBonus(skillName);
        if (IsSkillBlockedByMindless(skillName))
            return total;
        return total + RangerRules.FavoredEnemySkillBonus(this, creature, skillName);
    }

    /// <summary>
    /// Woodland Stride: a druid from 2nd level (PHB p.36) or a ranger from 7th (PHB p.48) moves through natural
    /// undergrowth at normal speed (CHR-020; no natural undergrowth terrain reads it yet).
    /// </summary>
    public bool HasWoodlandStride => DruidClass.HasWoodlandStride(GetClassLevel("Druid")) || GetClassLevel("Ranger") >= 7;

    /// <summary>Ranger has Swift Tracker at level 8 (PHB p.48): track at normal speed without penalty.</summary>
    public bool HasSwiftTracker => IsRanger && GetClassLevel("Ranger") >= 8;

    /// <summary>Ranger has Camouflage at level 13 (PHB p.48): use Hide in any natural terrain.</summary>
    public bool HasCamouflage => IsRanger && GetClassLevel("Ranger") >= 13;

    /// <summary>Ranger has Hide in Plain Sight at level 17 (PHB p.48): Hide even while observed in natural terrain.</summary>
    public bool HasHideInPlainSight => IsRanger && GetClassLevel("Ranger") >= 17;

    /// <summary>Ranger's effective druid level for the animal companion: one-half the ranger level, from 4th (PHB p.48).</summary>
    public int RangerEffectiveDruidLevel => IsRanger ? RangerClass.GetEffectiveDruidLevel(GetClassLevel("Ranger")) : 0;

    // ─────────────────────────────────────────────
    // Paladin Class Features (PHB p.42-45)
    // ─────────────────────────────────────────────

    /// <summary>Paladin class level (0 for a creature without paladin levels).</summary>
    public int PaladinLevel => IsPaladin ? GetClassLevel("Paladin") : 0;

    /// <summary>
    /// Paladin Smite Evil uses today (PHB p.44). Read it through <see cref="GetPaladinSmiteEvil"/>, which creates it and
    /// keeps its paladin level and Charisma modifier current (a level-up, an ability change), for PCs and NPCs alike.
    /// </summary>
    public SmiteEvilData PaladinSmiteEvil;

    /// <summary>Paladin Lay on Hands pool spent today (PHB p.44); read it through <see cref="GetPaladinLayOnHands"/>.</summary>
    public LayOnHandsData PaladinLayOnHands;

    /// <summary>
    /// The smite this creature declared for its next melee attack this turn (SmiteRules; the paladin's Smite Evil and the
    /// template smites). Cleared when an attack uses it, at the end of the creature's turn and on a full rest.
    /// </summary>
    public SmiteSource DeclaredSmite;

    /// <summary>The paladin's smite tracker, synced to the current paladin level and Charisma modifier; null without paladin levels.</summary>
    public SmiteEvilData GetPaladinSmiteEvil()
    {
        int level = PaladinLevel;
        if (level <= 0)
            return null;
        if (PaladinSmiteEvil == null)
            PaladinSmiteEvil = new SmiteEvilData();
        PaladinSmiteEvil.Initialize(level, CHAMod);
        return PaladinSmiteEvil;
    }

    /// <summary>
    /// The paladin's Lay on Hands tracker, synced to the current paladin level and Charisma modifier; null below paladin
    /// level 2 (PHB p.44: "Beginning at 2nd level"). Its pool is 0 with a Charisma score below 12 (no Charisma bonus).
    /// </summary>
    public LayOnHandsData GetPaladinLayOnHands()
    {
        int level = PaladinLevel;
        if (level < 2)
            return null;
        if (PaladinLayOnHands == null)
            PaladinLayOnHands = new LayOnHandsData();
        PaladinLayOnHands.Initialize(level, CHAMod);
        return PaladinLayOnHands;
    }

    /// <summary>Restores the paladin's daily smites and Lay on Hands pool (the full rest stand-in, CORE-015).</summary>
    public void RefreshPaladinDailyUses()
    {
        PaladinSmiteEvil?.RefreshUses();
        PaladinLayOnHands?.RefreshPool();
        DeclaredSmite = SmiteSource.None;
    }

    /// <summary>
    /// Divine Grace (L2, PHB p.44): CHA modifier (if positive) as a bonus on all saving throws; part of GetSaveTotal.
    /// </summary>
    public int DivineGraceBonus => (IsPaladin && GetClassLevel("Paladin") >= 2) ? Mathf.Max(0, CHAMod) : 0;

    /// <summary>
    /// Aura of Courage (L3, PHB p.44): the paladin is immune to fear (<see cref="IsImmuneToFear"/>), and each ally within
    /// 10 ft gets +4 morale on saves against fear while she is conscious (SaveRules.AuraOfCourageBonus, CHR-018).
    /// </summary>
    public bool HasAuraOfCourage => IsPaladin && GetClassLevel("Paladin") >= 3;

    /// <summary>
    /// Immune to fear, magical or otherwise: a paladin of level 3+ (Aura of Courage, PHB p.44). The fear conditions
    /// (shaken, frightened, panicked) are then not applied (<see cref="BlocksFearCondition"/>), whatever their source.
    /// Undead and constructs are kept out of fear spells separately (SpellUtilities.IsLivingCreatureForFear).
    /// </summary>
    public bool IsImmuneToFear => HasAuraOfCourage;

    /// <summary>
    /// True when <paramref name="type"/> is a fear condition (shaken, frightened, panicked; DMG p.300-301) and this
    /// character is immune to fear. Checked where a condition is applied (CharacterStats.ApplyCondition,
    /// ConditionManager.ApplyCondition), so every fear source, PC or NPC, is covered.
    /// </summary>
    public bool BlocksFearCondition(CombatConditionType type)
    {
        if (!IsImmuneToFear)
            return false;
        CombatConditionType normalized = ConditionRules.Normalize(type);
        return normalized == CombatConditionType.Shaken
            || normalized == CombatConditionType.Frightened
            || normalized == CombatConditionType.Panicked;
    }

    /// <summary>
    /// Divine Health (Ex, L3, PHB p.44): immune to all diseases, supernatural and magical ones included (mummy rot,
    /// lycanthropy); read by <see cref="IsImmuneToDisease"/>, which every disease exposure checks.
    /// </summary>
    public bool HasDivineHealth => IsPaladin && GetClassLevel("Paladin") >= 3;

    /// <summary>Smites per day at current paladin level (PHB p.44).</summary>
    public int SmitesPerDay => IsPaladin ? PaladinClass.SmitesPerDay(GetClassLevel("Paladin")) : 0;

    /// <summary>Lay on Hands pool per day = paladin level × Charisma bonus, from 2nd level (PHB p.44).</summary>
    public int LayOnHandsTotalPool => IsPaladin ? PaladinClass.LayOnHandsPool(GetClassLevel("Paladin"), CHAMod) : 0;

    /// <summary>Remove Disease uses per week (PHB p.44).</summary>
    public int RemoveDiseasePerWeek => IsPaladin ? PaladinClass.RemoveDiseasePerWeek(GetClassLevel("Paladin")) : 0;

    /// <summary>
    /// Number of Fighter bonus combat feats available at current level (D&D 3.5e PHB p.37).
    /// Bonus feat at levels 1, 2, 4, 6, 8, 10, 12, 14, 16, 18, 20 (11 total by L20).
    /// Formula: 1 + FighterLevel / 2 (integer division).
    /// </summary>
    public int FighterBonusFeatCount
    {
        get
        {
            if (!IsFighter) return 0;
            int fighterLevel = GetClassLevel("Fighter");
            if (fighterLevel <= 0) return 0;
            return 1 + fighterLevel / 2;
        }
    }

    /// <summary>Number of fighter bonus feats already granted/selected.</summary>
    public int FighterBonusFeatsGranted;

    /// <summary>Number of pending fighter bonus feats that haven't been selected yet.</summary>
    public int PendingFighterBonusFeats => Mathf.Max(0, FighterBonusFeatCount - FighterBonusFeatsGranted);

    /// <summary>
    /// Whether a given Fighter level grants a bonus combat feat (D&D 3.5e PHB p.37).
    /// Bonus feats at levels 1, 2, and every even level after (4, 6, 8, ..., 20).
    /// </summary>
    public static bool IsFighterBonusFeatLevel(int fighterLevel)
    {
        if (fighterLevel <= 0) return false;
        if (fighterLevel <= 2) return true; // Levels 1 and 2
        return fighterLevel % 2 == 0;       // Even levels 4, 6, 8, 10, 12, 14, 16, 18, 20
    }

    /// <summary>
    /// The modifier of <paramref name="className"/>'s key spellcasting ability (CasterClassRegistry: wizard INT; cleric,
    /// druid, paladin, ranger and adept WIS; sorcerer and bard CHA), whatever the character's other classes (PHB p.59;
    /// CHR-117: the old GetPrimaryCastingModifier read the class last advanced and is gone). 0 for a class that casts no
    /// spells.
    /// </summary>
    public int GetCastingModifierFor(string className) => CasterClassRegistry.KeyModifier(this, className);

    /// <summary>The key spellcasting ability score of <paramref name="className"/> (CasterClassRegistry.KeyScore), or NO_SCORE.</summary>
    public int GetCastingScoreFor(string className) => CasterClassRegistry.KeyScore(this, className);

    /// <summary>Whether this character is a spellcaster. Delegates to ClassRegistry.</summary>
    public bool IsSpellcaster
    {
        get
        {
            if (TruthProbe.On) TruthProbe.Read(this, TruthKind.Class);
            EnsureMulticlassDataInitialized();
            ClassRegistry.Init();
            for (int i = 0; i < ClassLevels.Count; i++)
            {
                ICharacterClass classDef = ClassRegistry.GetClass(ClassLevels[i].ClassName);
                if (classDef != null && classDef.IsSpellcaster)
                    return true;
            }

            return false;
        }
    }

    /// <summary>
    /// True when one of this character's classes casts arcane spells (wizard, sorcerer, bard;
    /// ClassAssociationRules.IsArcaneCasterClass), including a creature's innate sorcerer casting. Gates the Robe of the
    /// Archmagi (DMG p.265).
    /// </summary>
    public bool HasArcaneSpellcasterClass
    {
        get
        {
            EnsureMulticlassDataInitialized();
            for (int i = 0; i < ClassLevels.Count; i++)
            {
                ClassLevelEntry entry = ClassLevels[i];
                if (entry != null && entry.Level > 0 && !string.IsNullOrWhiteSpace(entry.ClassName)
                    && ClassAssociationRules.IsArcaneCasterClass(entry.ClassName.Trim()))
                    return true;
            }
            return false;
        }
    }

    private string GetPrimarySpellcastingClass()
    {
        EnsureMulticlassDataInitialized();
        ClassRegistry.Init();

        string bestClass = null;
        int bestLevel = -1;
        for (int i = 0; i < ClassLevels.Count; i++)
        {
            ClassLevelEntry entry = ClassLevels[i];
            if (entry == null)
                continue;

            ICharacterClass classDef = ClassRegistry.GetClass(entry.ClassName);
            if (classDef == null || !classDef.IsSpellcaster)
                continue;

            if (entry.Level > bestLevel)
            {
                bestClass = entry.ClassName;
                bestLevel = entry.Level;
            }
        }

        return bestClass;
    }

    public SpellcastingType GetSpellcastingKind(string className)
    {
        if (string.IsNullOrWhiteSpace(className))
            return SpellcastingType.None;

        // The class's tradition from the one casting-class list (CasterClassRegistry; the adept is divine, DMG p.108).
        // A name the registry does not know keeps the old answer, arcane.
        CasterClassInfo info = CasterClassRegistry.Get(className);
        return info != null ? info.Tradition : SpellcastingType.Arcane;
    }

    /// <summary>
    /// D&D 3.5e spellcasting type used for Arcane Spell Failure handling.
    /// Uses the highest-level spellcasting class for mixed-class characters.
    /// </summary>
    public SpellcastingType SpellcastingKind
    {
        get
        {
            if (!IsSpellcaster)
                return SpellcastingType.None;

            string className = GetPrimarySpellcastingClass();
            return GetSpellcastingKind(className);
        }
    }

    /// <summary>True when this character's spells are subject to Arcane Spell Failure from armor/shields.</summary>
    public bool IsAffectedByArcaneSpellFailure => SpellcastingKind == SpellcastingType.Arcane;

    // ========== MONK CLASS FEATURES (PHB p.39-42, Table 3-10) ==========
    // One actor-agnostic set of monk rules: PC monks and the NPC monk entries read the same members (CHR-003, CRE-042).

    /// <summary>Monk class level (0 for a creature without monk levels).</summary>
    public int MonkLevel => GetClassLevel("Monk");

    /// <summary>
    /// Wearing armor: an item of the armor type in the armor slot. Bracers of armor (DMG p.250), mage armor (PHB p.249)
    /// and a robe are not armor, so they never count, although bracers and mage armor give an armor bonus
    /// (<see cref="ArmorBonus"/>, <see cref="SpellACBonus"/>).
    /// </summary>
    public bool IsWearingArmor => EquippedArmorItem != null && EquippedArmorItem.IsArmor;

    /// <summary>Carrying a shield: a shield item in hand (the shield spell is not a shield).</summary>
    public bool IsCarryingShield => EquippedShieldItem != null;

    /// <summary>Carrying a medium or heavy load (or more), PHB p.161-162.</summary>
    public bool CarriesMediumOrHeavyLoad => CurrentEncumbrance != EncumbranceLevel.Light;

    /// <summary>
    /// PHB p.40: a monk wearing armor, using a shield, or carrying a medium or heavy load loses her AC bonus, fast
    /// movement and flurry of blows. The fast movement text (p.41) names only armor and load; the shield removes it too,
    /// since p.40 names all three abilities (delegated RAW reading 2026-10-14, CHR-003).
    /// </summary>
    public bool MonkUnfettered => !IsWearingArmor && !IsCarryingShield && !CarriesMediumOrHeavyLoad;

    /// <summary>Why the monk's AC bonus, fast movement and flurry are lost (armor, shield or load), or null.</summary>
    public string GetMonkFetterReason()
    {
        if (IsWearingArmor) return "wearing armor";
        if (IsCarryingShield) return "carrying a shield";
        if (CarriesMediumOrHeavyLoad) return "carrying a medium or heavy load";
        return null;
    }

    /// <summary>
    /// Monk AC bonus (PHB p.40): her Wisdom bonus (if any) plus +1 at 5th level and +1 more per five monk levels
    /// (+2 at 10th, +4 at 20th). It applies to touch AC and when flat-footed (both AC formulas add it), and is lost in
    /// armor, with a shield or a medium or heavy load (<see cref="MonkUnfettered"/>), and while immobilized or helpless.
    /// Bracers of armor and mage armor do not switch it off: they are not armor (CHR-003).
    /// </summary>
    public int MonkACBonus
    {
        get
        {
            int monkLevel = MonkLevel;
            if (monkLevel <= 0 || !MonkUnfettered || IsImmobilizedOrHelplessForMonkAC())
                return 0;
            return Mathf.Max(0, WISMod) + monkLevel / 5;
        }
    }

    /// <summary>
    /// Helpless (a helpless-like condition: paralyzed, unconscious, asleep, helpless) or immobilized. A pinned creature is
    /// held immobile (PHB p.157), so pinned counts as immobilized (delegated RAW reading 2026-10-14, CHR-003).
    /// </summary>
    private bool IsImmobilizedOrHelplessForMonkAC()
    {
        if (ActiveConditions == null)
            return false;

        for (int i = 0; i < ActiveConditions.Count; i++)
        {
            StatusEffect active = ActiveConditions[i];
            if (active == null)
                continue;
            if (ConditionRules.IsHelplessLike(active.Type) || ConditionRules.Normalize(active.Type) == CombatConditionType.Pinned)
                return true;
        }

        return false;
    }

    /// <summary>
    /// A Medium monk's unarmed damage by monk level (PHB Table 3-10): 1d6 at 1st-3rd, 1d8 at 4th-7th, 1d10 at 8th-11th,
    /// 2d6 at 12th-15th, 2d8 at 16th-19th, 2d10 at 20th. False for a non-monk (1d3 unarmed). Other sizes resize this
    /// with the weapon size table (CharacterController.GetUnarmedDamage, DMG p.28), which gives PHB Table 3-11 exactly
    /// for Small and Large monks; Tiny and Huge monks follow the same table (delegated RAW reading 2026-10-14, CHR-003).
    /// Armor does not change it.
    /// </summary>
    public bool TryGetMonkUnarmedMediumDamage(out int damageCount, out int damageDice)
    {
        int monkLevel = MonkLevel;
        damageCount = 1;
        damageDice = 3;
        if (monkLevel <= 0)
            return false;

        if (monkLevel >= 20) { damageCount = 2; damageDice = 10; }
        else if (monkLevel >= 16) { damageCount = 2; damageDice = 8; }
        else if (monkLevel >= 12) { damageCount = 2; damageDice = 6; }
        else if (monkLevel >= 8) { damageCount = 1; damageDice = 10; }
        else if (monkLevel >= 4) { damageCount = 1; damageDice = 8; }
        else { damageCount = 1; damageDice = 6; }
        return true;
    }

    /// <summary>
    /// Monk fast movement (PHB p.41, Table 3-10 Unarmored Speed Bonus): an enhancement bonus to speed of +10 ft at 3rd
    /// level and +10 ft more every three monk levels (+20 at 6th, +30 at 9th, up to +60 at 18th). Lost in any armor, with
    /// a shield or a medium or heavy load (<see cref="MonkUnfettered"/>); bracers of armor do not remove it.
    /// </summary>
    public int MonkFastMovementBonusFeet
    {
        get
        {
            int monkLevel = MonkLevel;
            if (monkLevel < 3 || !MonkUnfettered)
                return 0;
            return Mathf.Min(60, monkLevel / 3 * 10);
        }
    }

    /// <summary>
    /// Still Mind (PHB p.41): +2 bonus on saving throws against enchantment spells and effects (SaveRules).
    /// Gained at Monk level 3.
    /// </summary>
    public int StillMindBonus => (IsMonk && GetClassLevel("Monk") >= 3) ? 2 : 0;

    /// <summary>
    /// Evasion: On a successful Reflex save for half damage, take no damage instead.
    /// Monk gains this at level 2. Rogue also gains at level 2.
    /// </summary>
    public bool HasEvasion => (IsMonk && GetClassLevel("Monk") >= 2) || (IsRogue && GetClassLevel("Rogue") >= 2) || (IsRanger && GetClassLevel("Ranger") >= 9) || RingGrantsEvasion;

    /// <summary>
    /// Improved Evasion: on successful Reflex save take no damage, on failure take half.
    /// Monk 9+, Rogue (special — only via class feature at higher levels in some variants).
    /// D&D 3.5e PHB p.42 (Monk), p.52 (Rogue).
    /// </summary>
    public bool HasImprovedEvasion => (IsMonk && GetClassLevel("Monk") >= 9);

    /// <summary>
    /// Convenience property for effective caster level (delegates to GetCasterLevel).
    /// </summary>
    public int CasterLevel => GetCasterLevel();

    /// <summary>
    /// Flurry of Blows penalty on every attack of the round the monk flurries, her attacks of opportunity before her next
    /// turn included (PHB p.40): -2 through 4th level, -1 at 5th-8th, none from 9th. Added by
    /// CharacterController.BuildAttackBonus while <see cref="AttackPool.IsFlurryOfBlows"/> is set (CHR-003).
    /// </summary>
    public int FlurryOfBlowsAttackPenalty
    {
        get
        {
            int monkLevel = MonkLevel;
            if (monkLevel <= 0) return 0;
            return monkLevel >= 9 ? 0 : (monkLevel >= 5 ? -1 : -2);
        }
    }

    /// <summary>Extra attacks a flurry adds at the highest base attack bonus: one, and a second from 11th level (PHB p.41).</summary>
    public int FlurryOfBlowsExtraAttacks
    {
        get
        {
            int monkLevel = MonkLevel;
            if (monkLevel <= 0) return 0;
            return monkLevel >= 11 ? 2 : 1;
        }
    }

    /// <summary>
    /// The base attack bonus of each attack of a flurry (PHB p.40-41): the character's iterative attacks from her base
    /// attack bonus, with the extra attack (two from 11th level) at the highest. The base attack bonus is the character's
    /// total from every class: the flurry text gives the extra attack at "her highest base attack bonus" (delegated RAW
    /// reading 2026-10-14, CHR-003). For a single-classed monk these plus the penalty are Table 3-10's Flurry of Blows
    /// column (8th level: +6/+6/+1, -1 each: +5/+5/+0). The shared attack sequence (CharacterCombatStats.GetAttackBonuses,
    /// CharacterController.FullAttack) uses these steps while the monk flurries; Haste adds its attack after them.
    /// </summary>
    public int[] GetFlurryOfBlowsBaseAttackBonuses()
    {
        if (!IsMonk)
            return new int[0];

        // The one iterative ladder (CMB-044), with the extra attack(s) after the first step.
        List<int> iterative = CharacterCombatStats.GetBaseAttackLadder(BaseAttackBonus);
        var steps = new List<int>(iterative.Count + 2) { iterative[0] };
        for (int i = 0; i < FlurryOfBlowsExtraAttacks; i++)
            steps.Add(iterative[0]);
        for (int i = 1; i < iterative.Count; i++)
            steps.Add(iterative[i]);
        return steps.ToArray();
    }

    /// <summary>
    /// The modified base attack bonuses of a flurry (for a single-classed monk, Table 3-10's Flurry of Blows Attack Bonus
    /// column): each step of <see cref="GetFlurryOfBlowsBaseAttackBonuses"/> plus the flurry penalty. For labels and
    /// tests; the attack roll adds ability, size and the other terms through BuildAttackBonus.
    /// </summary>
    public int[] GetFlurryOfBlowsModifiedBaseAttackBonuses()
    {
        int[] steps = GetFlurryOfBlowsBaseAttackBonuses();
        int penalty = FlurryOfBlowsAttackPenalty;
        for (int i = 0; i < steps.Length; i++)
            steps[i] += penalty;
        return steps;
    }

    /// <summary>
    /// The special monk weapons a monk may flurry with (PHB p.40): kama, nunchaku, quarterstaff, sai, shuriken and
    /// siangham, matched by a whole word of the item's id or name ("+1 Quarterstaff", "Masterwork Kama").
    /// </summary>
    public static bool IsSpecialMonkWeapon(ItemData weapon)
    {
        if (weapon == null)
            return false;

        return NameHasMonkWeaponWord(weapon.Id) || NameHasMonkWeaponWord(weapon.Name);
    }

    private static readonly string[] MonkWeaponWords = { "kama", "nunchaku", "quarterstaff", "sai", "shuriken", "siangham" };

    private static bool NameHasMonkWeaponWord(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        string[] words = text.ToLowerInvariant().Split(new[] { ' ', '_', '-', '+', '(', ')', ',', '.', '/' }, StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < words.Length; i++)
        {
            for (int j = 0; j < MonkWeaponWords.Length; j++)
            {
                if (words[i] == MonkWeaponWords[j])
                    return true;
            }
        }

        return false;
    }

    // ========== BARBARIAN CLASS FEATURES (D&D 3.5) ==========

    /// <summary>Whether the barbarian is currently raging.</summary>
    public bool IsRaging;

    /// <summary>Rounds of rage remaining in current rage.</summary>
    public int RageRoundsRemaining;

    /// <summary>Number of times rage has been used today.</summary>
    public int RagesUsedToday;

    /// <summary>
    /// Whether this barbarian has raged in the current encounter: a barbarian can fly into a rage only once per encounter
    /// (PHB p.25; D10). Set by <see cref="ActivateRage"/>; cleared at each combat start (GameManager.StartCombat's combatants)
    /// and by the between-encounter rest. A fatigued barbarian that has not raged yet may rage (PHB p.25 bars
    /// only the second rage, not fatigue; explicit RAW, 2026-10-30).
    /// </summary>
    public bool RagedThisEncounter;

    /// <summary>
    /// Maximum rages per day (D&D 3.5e PHB p.25).
    /// 1/day at level 1, +1 per 4 levels: 1 at L1, 2 at L4, 3 at L8, 4 at L12, 5 at L16, 6 at L20.
    /// </summary>
    public int MaxRagesPerDay
    {
        get
        {
            if (!IsBarbarian) return 0;
            int barbLevel = GetClassLevel("Barbarian");
            if (barbLevel <= 0) return 0;
            return 1 + barbLevel / 4;
        }
    }

    /// <summary>Turn Undead attempts consumed today.</summary>
    public int TurnUndeadAttemptsUsedToday;

    // ========== DOMAIN POWER DAILY USES ==========
    /// <summary>Strength domain: feat of strength used today (1/day).</summary>
    public int StrengthDomainUsesToday;
    /// <summary>Destruction domain: smite used today (1/day).</summary>
    public int DestructionDomainUsesToday;
    /// <summary>Death domain: death touch used today (1/day).</summary>
    public int DeathDomainUsesToday;
    /// <summary>Sun domain: greater turning used today (1/day).</summary>
    public int SunDomainUsesToday;
    /// <summary>Travel domain: freedom of movement used today (1/day).</summary>
    public int TravelDomainUsesToday;
    /// <summary>Destruction domain smite is active for next melee attack.</summary>
    public bool DestructionSmiteActive;
    /// <summary>Strength domain enhancement bonus active rounds remaining.</summary>
    public int StrengthDomainBonusRounds;
    /// <summary>Travel domain freedom of movement rounds remaining.</summary>
    public int TravelDomainFreedomRounds;
    // Plant domain uses TurnUndeadAttemptsUsedToday (shares the pool per D&D 3.5e)

    // ========== LUCK DOMAIN ==========
    /// <summary>Luck domain: reroll used today (1/day).</summary>
    public int LuckDomainUsesToday;
    /// <summary>Luck domain: reroll is armed and will trigger on the next d20 roll.</summary>
    public bool LuckRerollPending;

    /// <summary>
    /// Apply the Luck domain reroll if armed: roll a second d20 and take the better result.
    /// Consumes the daily use and disarms the reroll toggle.
    /// </summary>
    /// <param name="originalRoll">The first d20 result.</param>
    /// <param name="context">Description of the roll (e.g. "attack", "save", "skill check") for logging.</param>
    /// <returns>The (possibly improved) d20 result to use.</returns>
    public int ApplyLuckReroll(int originalRoll, string context)
    {
        if (!LuckRerollPending) return originalRoll;

        int reroll = DiceRoller.D20();
        int best = Mathf.Max(originalRoll, reroll);

        // Consume the power
        LuckRerollPending = false;
        LuckDomainUsesToday = 1;

        string usedLabel = best == originalRoll ? "original" : "reroll";
        Debug.Log($"[Luck Domain] {CharacterName} rerolls {context}: original {originalRoll}, reroll {reroll}, using {usedLabel} ({best})");

        // Store info for combat-log display by the caller
        LastLuckRerollOriginal = originalRoll;
        LastLuckRerollSecond = reroll;
        LastLuckRerollUsed = best;
        LastLuckRerollContext = context;
        LastLuckRerollTriggered = true;

        return best;
    }

    // Transient fields for combat-log display after a Luck reroll
    [System.NonSerialized] public bool LastLuckRerollTriggered;
    [System.NonSerialized] public int LastLuckRerollOriginal;
    [System.NonSerialized] public int LastLuckRerollSecond;
    [System.NonSerialized] public int LastLuckRerollUsed;
    [System.NonSerialized] public string LastLuckRerollContext;
    /// <summary>Sun domain: next turn undead destroys instead of turning.</summary>
    public bool GreaterTurningActive;
    /// <summary>Temporary enhancement bonus to STR from domain powers / spells.</summary>
    public int TemporarySTRBonus;

    /// <summary>
    /// Effective turning level (PHB p.159-160): cleric level, plus paladin level - 3 from paladin 4th level (PHB p.44:
    /// "turns undead as a cleric of three levels lower"; PHB p.59: a cleric/paladin adds the two, so a paladin 5/cleric 4
    /// turns as a 6th-level cleric). 0 when the creature cannot turn. Improved Turning is added by the turning code.
    /// </summary>
    public int TurnUndeadEffectiveLevel
    {
        get
        {
            int level = IsCleric ? Mathf.Max(0, GetClassLevel("Cleric")) : 0;
            int paladin = PaladinLevel;
            if (paladin >= 4)
                level += paladin - 3;
            return level;
        }
    }

    /// <summary>True when the creature has the turn undead ability (a cleric, or a paladin of 4th level or higher).</summary>
    public bool CanEverTurnUndead => TurnUndeadEffectiveLevel > 0;

    /// <summary>
    /// D&D 3.5e Turn Undead attempts per day: 3 + Charisma modifier (PHB p.159, p.44), plus Extra Turning. No minimum:
    /// both texts give 3 + Charisma modifier with no floor, so a Charisma penalty of -3 or worse leaves none. A
    /// cleric/paladin has one pool of 3 + Charisma modifier, not one per class (delegated RAW reading 2026-10-14: PHB p.59
    /// calls it "the same ability" and merges only the turning level; RULES_COVERAGE 4.1).
    /// </summary>
    public int MaxTurnUndeadAttemptsPerDay
    {
        get
        {
            if (!CanEverTurnUndead)
                return 0;

            int baseUses = Mathf.Max(0, 3 + CHAMod);

            // Extra Turning feat (PHB p.94): +4 turn undead uses per day
            if (FeatManager.HasExtraTurning(this))
                baseUses += FeatManager.GetExtraTurningUses(this);

            return baseUses;
        }
    }

    /// <summary>Whether the barbarian is fatigued (after rage ends).</summary>
    public bool IsFatigued;

    // ========== SPECIAL COMBAT CONDITIONS ==========

    /// <summary>Active combat conditions tracked on this character.</summary>
    public List<StatusEffect> ActiveConditions = new List<StatusEffect>();

    private int _cachedNegativeLevelCount;

    public int NegativeLevelCount => CountConditionStacks(CombatConditionType.EnergyDrained);
    public int NegativeLevelHpPenalty => Mathf.Max(0, NegativeLevelCount) * 5;
    public int EffectiveLevelAfterDrain => Mathf.Max(1, Level - NegativeLevelCount);

    private int CountConditionStacks(CombatConditionType type)
    {
        if (ActiveConditions == null || ActiveConditions.Count == 0)
            return 0;

        CombatConditionType normalized = ConditionRules.Normalize(type);
        int count = 0;
        for (int i = 0; i < ActiveConditions.Count; i++)
        {
            StatusEffect active = ActiveConditions[i];
            if (active == null)
                continue;

            if (ConditionRules.Normalize(active.Type) == normalized)
                count++;
        }

        return count;
    }

    private bool HasNormalizedCondition(CombatConditionType type)
    {
        CombatConditionType normalized = ConditionRules.Normalize(type);
        return ActiveConditions.Any(c => ConditionRules.Normalize(c.Type) == normalized);
    }

    private int SumConditionValue(System.Func<ConditionDefinition, int> selector)
    {
        int total = 0;
        for (int i = 0; i < ActiveConditions.Count; i++)
        {
            var def = ConditionRules.GetDefinition(ActiveConditions[i].Type);
            if (def.Type == CombatConditionType.Blinded && HasWorkingBlindsight)
                continue;
            total += selector(def);
        }
        return total;
    }

    /// <summary>Its blindsight works, so blindness costs it nothing but its eyes (DMG p.290; batch 17 step 7, <see cref="SightRules.IsBlind"/>).</summary>
    private bool HasWorkingBlindsight => OtherSenses.BlindsightFeetOf(OwnerCharacter) > 0;

    /// <summary>
    /// True when a condition takes away this creature's Dexterity bonus to AC. Flat-footed does not while it has uncanny
    /// dodge (PHB p.26, p.50, p.137; CMB-028); its other conditions still do (an immobilized creature loses it anyway).
    /// The AC formulas keep a Dexterity penalty when the bonus is denied (PHB p.137: "Dexterity bonus to AC (if any)").
    /// </summary>
    public bool DeniedDexToAcByCondition => TryGetDexDenyingCondition(ignoreFeinted: false, out _);

    /// <summary>
    /// The first active condition that denies this creature its Dexterity bonus to AC, with the same uncanny dodge
    /// exception as <see cref="DeniedDexToAcByCondition"/>. Darkness it cannot see through, or a lost blindsight, counts as Blinded
    /// (<see cref="IsInEffectBlinded"/>), and Blinded does not count for a creature with blindsight. <paramref name="ignoreFeinted"/> skips the Feinted mark, which
    /// the sneak attack test reads per attacker instead (CharacterController.IsTargetDeniedDexForSneakAttack).
    /// </summary>
    public bool TryGetDexDenyingCondition(bool ignoreFeinted, out CombatConditionType conditionType)
    {
        conditionType = CombatConditionType.None;
        for (int i = 0; i < ActiveConditions.Count; i++)
        {
            StatusEffect active = ActiveConditions[i];
            if (active == null)
                continue;

            CombatConditionType normalized = ConditionRules.Normalize(active.Type);
            if (normalized == CombatConditionType.FlatFooted && HasUncannyDodge)
                continue;
            if (ignoreFeinted && normalized == CombatConditionType.Feinted)
                continue;

            ConditionDefinition def = ConditionRules.GetDefinition(active.Type);
            if (def.DeniesDexToAc && !(normalized == CombatConditionType.Blinded && HasWorkingBlindsight))
            {
                conditionType = normalized;
                return true;
            }
        }

        if (!IsInEffectBlinded)
            return false;
        conditionType = CombatConditionType.Blinded;
        return true;
    }

    /// <summary>
    /// In effect blinded without the Blinded condition, by the dark it stands in (SightRules.IsBlindedByDarkness; DMG p.302) or
    /// for want of the blindsight it uses in place of eyes (<see cref="LacksBlindsightForEyes"/>): it loses its Dexterity bonus to
    /// AC and takes the condition's -2 to AC and -4 on skills. A blinded creature has those already.
    /// </summary>
    private bool IsInEffectBlinded
        => (LacksBlindsightForEyes || (LightField.CanHide && SightRules.IsBlindedByDarkness(OwnerCharacter)))
           && !HasNormalizedCondition(CombatConditionType.Blinded);

    /// <summary>A darkmantle or destrachan whose hearing fails (MM p.38, p.50): blinded, at half speed too.</summary>
    private bool LacksBlindsightForEyes => OtherSenses.LacksSight(OwnerCharacter) && !HasWorkingBlindsight;

    /// <summary>The -1 of the Dazzled condition (DMG p.300) that daylight gives a light-sensitive creature (<see cref="LightSensitivityRules"/>), once with the condition itself.</summary>
    private int DaylightPenalty
        => LightSensitivityRules.IsDazzled(OwnerCharacter) && !HasNormalizedCondition(CombatConditionType.Dazzled)
            ? ConditionRules.GetDefinition(CombatConditionType.Dazzled).AttackModifier : 0;

    /// <summary>
    /// Flat-footed (PHB p.137) and without uncanny dodge, so flat-footedness alone denies this creature its Dexterity
    /// bonus to AC (CMB-028). The one test for the AC, sneak attack, feint and Sword of Subtlety readers; the flat-footed
    /// state itself (no AoOs without Combat Reflexes, no Deflect Arrows) stays <c>HasCondition(FlatFooted)</c>.
    /// </summary>
    public bool IsDexDeniedByFlatFooted => HasNormalizedCondition(CombatConditionType.FlatFooted) && !HasUncannyDodge;

    /// <summary>Quick flags for common conditions.</summary>
    public bool IsProne => HasNormalizedCondition(CombatConditionType.Prone);
    public bool IsGrappled => HasNormalizedCondition(CombatConditionType.Grappled);
    public bool IsDisarmed => HasNormalizedCondition(CombatConditionType.Disarmed);
    public bool HasChargePenalty => HasNormalizedCondition(CombatConditionType.ChargePenalty);
    public bool IsFlanked => HasNormalizedCondition(CombatConditionType.Flanked);

    public bool HasFatiguedCondition => HasNormalizedCondition(CombatConditionType.Fatigued);
    public bool HasExhaustedCondition => HasNormalizedCondition(CombatConditionType.Exhausted);

    /// <summary>
    /// Legacy fatigue bool from barbarian rage plus the generalized condition system.
    /// Exhausted supersedes fatigued for penalties.
    /// </summary>
    public bool IsFatiguedState => IsFatigued || HasFatiguedCondition;
    public bool IsExhaustedState => HasExhaustedCondition;
    public bool IsFatiguedOrExhausted => IsFatiguedState || IsExhaustedState;

    public bool IsEntangledState => HasNormalizedCondition(CombatConditionType.Entangled);
    public bool CannotRunOrCharge => IsFatiguedOrExhausted || IsEntangledState;
    public bool CanRun => !CannotRunOrCharge;
    public bool CanCharge => !CannotRunOrCharge;

    public int StrengthConditionPenalty => IsExhaustedState ? 6 : (IsFatiguedState ? 2 : 0);
    public int DexterityConditionPenalty
    {
        get
        {
            int penalty = IsExhaustedState ? 6 : (IsFatiguedState ? 2 : 0);
            if (HasNormalizedCondition(CombatConditionType.Entangled))
                penalty += 4;
            return penalty;
        }
    }

    /// <summary>Total Strength penalty from active Ray of Enfeeblement effects (stacking).</summary>
    public int EnfeeblementStrengthPenalty { get; private set; }

    public void SetEnfeeblementStrengthPenalty(int totalPenalty)
    {
        // A penalty to a missing Strength score does nothing (MM p.312 "Nonabilities"; CRE-044).
        EnfeeblementStrengthPenalty = HasStrength() ? Mathf.Max(0, totalPenalty) : 0;
    }

    /// <summary>Aggregate attack modifier from active conditions, the dazzling of daylight included.</summary>
    public int ConditionAttackPenalty => SumConditionValue(d => d.AttackModifier) + DaylightPenalty + HasteAttackBonus + SlowAttackPenalty;

    /// <summary>Aggregate armor class modifier from active conditions, being in effect blinded included (<see cref="IsInEffectBlinded"/>).</summary>
    public int ConditionACPenalty => SumConditionValue(d => d.ArmorClassModifier)
        + (IsInEffectBlinded ? ConditionRules.GetDefinition(CombatConditionType.Blinded).ArmorClassModifier : 0);

    /// <summary>Aggregate saving throw modifiers from active conditions.</summary>
    public int ConditionFortitudeModifier => SumConditionValue(d => d.FortitudeModifier);
    public int ConditionReflexModifier => SumConditionValue(d => d.ReflexModifier) + HasteReflexBonus + SlowReflexPenalty;
    public int ConditionWillModifier => SumConditionValue(d => d.WillModifier);

    /// <summary>Aggregate initiative modifier from active conditions.</summary>
    public int ConditionInitiativeModifier => SumConditionValue(d => d.InitiativeModifier);

    /// <summary>Aggregate ability-check modifier from active conditions.</summary>
    public int ConditionAbilityCheckModifier => SumConditionValue(d => d.AbilityCheckModifier);

    /// <summary>Aggregate weapon damage roll modifier from active conditions (Sickened -2, DMG p.301; CMB-003).</summary>
    public int ConditionWeaponDamageModifier => SumConditionValue(d => d.WeaponDamageModifier);

    /// <summary>Movement blocked if any active condition prevents movement.</summary>
    public bool MovementBlockedByCondition => ActiveConditions.Any(c => ConditionRules.GetDefinition(c.Type).PreventsMovement);

    /// <summary>
    /// Movement multiplier from conditions (smallest multiplier wins). Blindness halves the speed, Blind-Fight halves that loss
    /// (three quarters of the speed, PHB p.89), and an incorporeal creature (MM p.311; CHR-249) or one with blindsight (DMG p.290)
    /// loses none. A creature whose blindsight is lost is blinded (<see cref="LacksBlindsightForEyes"/>); darkness is paid for by the square.
    /// </summary>
    public float ConditionMovementMultiplier
    {
        get
        {
            float mult = 1f;
            for (int i = 0; i < ActiveConditions.Count; i++)
            {
                float candidate = Mathf.Clamp01(ConditionRules.GetDefinition(ActiveConditions[i].Type).MovementMultiplier <= 0f
                    ? (ConditionRules.GetDefinition(ActiveConditions[i].Type).PreventsMovement ? 0f : 1f)
                    : ConditionRules.GetDefinition(ActiveConditions[i].Type).MovementMultiplier);
                if (ActiveConditions[i].Type == CombatConditionType.Blinded)
                    candidate = BlindSpeedMultiplier;
                if (candidate < mult) mult = candidate;
            }
            return LacksBlindsightForEyes ? Mathf.Min(mult, BlindSpeedMultiplier) : mult;
        }
    }

    private float BlindSpeedMultiplier
    {
        get
        {
            if ((OwnerCharacter != null && OwnerCharacter.IsIncorporeal) || HasWorkingBlindsight)
                return 1f;
            float half = ConditionRules.GetDefinition(CombatConditionType.Blinded).MovementMultiplier;
            return FeatManager.HasBlindFight(this) ? (1f + half) / 2f : half;
        }
    }

    /// <summary>
    /// Barbarian Fast Movement: +10 ft speed in medium or lighter armor.
    /// Always active (not lost when raging).
    /// </summary>
    public int BarbarianFastMovementBonus
    {
        get
        {
            if (!IsBarbarian) return 0;
            // +10 ft = 2 squares, only in medium or lighter armor and while not carrying a heavy/overloaded load.
            // D&D 3.5e: Mithral makes armor one category lighter for this check.
            ArmorCategory effectiveCat = EquippedArmorItem != null
                ? MaterialProperties.GetEffectiveArmorCategory(EquippedArmorItem)
                : ArmorCategory.Light;
            if (effectiveCat == ArmorCategory.Heavy)
                return 0;
            if (CurrentEncumbrance == EncumbranceLevel.Heavy || CurrentEncumbrance == EncumbranceLevel.Overloaded)
                return 0;
            return 2;
        }
    }

    /// <summary>
    /// Uncanny dodge (Ex): barbarian 2nd level (PHB p.26) or rogue 4th level (PHB p.50). The creature keeps its
    /// Dexterity bonus to AC while flat-footed (PHB p.137; read by DeniedDexToAcByCondition and IsDexDeniedByFlatFooted,
    /// CMB-028); it is still flat-footed otherwise (no attacks of opportunity before its first turn).
    /// </summary>
    public bool HasUncannyDodge => (IsBarbarian && GetClassLevel("Barbarian") >= 2)
        || (IsRogue && GetClassLevel("Rogue") >= 4);

    /// <summary>
    /// Trap Sense: Bonus on Reflex saves vs traps and dodge bonus to AC vs traps.
    /// +1 at level 3, +2 at level 6, etc.
    /// </summary>
    public int TrapSenseBonus => (IsBarbarian && GetClassLevel("Barbarian") >= 3) ? 1 + (GetClassLevel("Barbarian") - 3) / 3 : 0;

    /// <summary>
    /// Trap sense bonus on Reflex saves against traps from every class that has it: barbarian 3 (PHB p.26) and rogue 3
    /// (PHB p.51), +1 per three levels of each; bonuses from several classes stack. Read by SaveRules for a trap save.
    /// </summary>
    public int TrapSenseSaveBonus => TrapSenseBonus
        + ((IsRogue && GetClassLevel("Rogue") >= 3) ? GetClassLevel("Rogue") / 3 : 0);

    /// <summary>
    /// Returns the current rage tier based on Barbarian level (D&D 3.5e PHB p.25-26).
    /// 0 = Normal Rage (L1-10): +4 STR/CON, +2 Will, -2 AC
    /// 1 = Greater Rage (L11-19): +6 STR/CON, +3 Will, -2 AC
    /// 2 = Mighty Rage (L20): +8 STR/CON, +4 Will, -2 AC
    /// </summary>
    public int RageTier
    {
        get
        {
            if (!IsBarbarian) return 0;
            int barbLevel = GetClassLevel("Barbarian");
            if (barbLevel >= 20) return 2; // Mighty Rage
            if (barbLevel >= 11) return 1; // Greater Rage
            return 0; // Normal Rage
        }
    }

    /// <summary>STR/CON bonus from current rage tier: 4/6/8 for Normal/Greater/Mighty.</summary>
    public int RageAbilityBonus => 4 + RageTier * 2;

    /// <summary>
    /// Whether this Barbarian has Tireless Rage (level 17+, PHB p.26).
    /// At L17+, Barbarian is no longer fatigued at the end of rage.
    /// </summary>
    public bool HasTirelessRage => IsBarbarian && GetClassLevel("Barbarian") >= 17;

    /// <summary>
    /// Damage Reduction for Barbarian (PHB p.26).
    /// 1/— at level 7, +1 per 3 levels: 1 at L7, 2 at L10, 3 at L13, 4 at L16, 5 at L19.
    /// </summary>
    public int BarbarianDamageReduction
    {
        get
        {
            if (!IsBarbarian) return 0;
            int barbLevel = GetClassLevel("Barbarian");
            if (barbLevel < 7) return 0;
            return 1 + (barbLevel - 7) / 3;
        }
    }

    /// <summary>
    /// Improved Uncanny Dodge (PHB p.26): Cannot be flanked.
    /// Barbarian L5+, or Rogue L8+.
    /// </summary>
    public bool HasImprovedUncannyDodge
    {
        get
        {
            if (IsBarbarian && GetClassLevel("Barbarian") >= 5) return true;
            if (HasClass("Rogue") && GetClassLevel("Rogue") >= 8) return true;
            return false;
        }
    }

    /// <summary>
    /// Indomitable Will (PHB p.26): +4 bonus on Will saves vs enchantment spells while raging (SaveRules).
    /// Available at Barbarian L14+.
    /// </summary>
    public int IndomitableWillBonus => (IsBarbarian && GetClassLevel("Barbarian") >= 14 && IsRaging) ? 4 : 0;

    /// <summary>
    /// Activate Barbarian Rage. Duration: 3 + CON modifier rounds.
    /// Normal Rage (L1-10): +4 STR/CON, +2 Will, -2 AC
    /// Greater Rage (L11-19): +6 STR/CON, +3 Will, -2 AC
    /// Mighty Rage (L20): +8 STR/CON, +4 Will, -2 AC
    /// Fatigued after rage ends (unless Tireless Rage at L17+).
    /// Only once per encounter (PHB p.25, <see cref="RagedThisEncounter"/>); fatigue does not bar it (PHB p.25 has no such
    /// bar). The duration is 3 + the newly improved Constitution modifier (PHB p.25).
    /// </summary>
    public bool ActivateRage()
    {
        if (!IsBarbarian || IsRaging || RagedThisEncounter || RagesUsedToday >= MaxRagesPerDay)
        {
            Debug.Log($"[Barbarian] {CharacterName}: Cannot rage - " +
                      $"IsBarbarian={IsBarbarian}, IsRaging={IsRaging}, RagedThisEncounter={RagedThisEncounter}, " +
                      $"RagesUsed={RagesUsedToday}/{MaxRagesPerDay}");
            return false;
        }

        IsRaging = true;
        RagedThisEncounter = true;
        RagesUsedToday++;

        int bonus = RageAbilityBonus; // 4/6/8 based on rage tier

        // Apply rage bonuses
        STR += bonus;
        CON += bonus;

        // A fit of rage lasts 3 + the character's newly improved Constitution modifier rounds (PHB p.25), at least 1.
        RageRoundsRemaining = Mathf.Max(1, 3 + CONMod);

        // HP gain from CON increase: bonus/2 = CON mod increase, per Hit Die (PHB p.9; CHR-071)
        int conModIncrease = bonus / 2;
        int hpGain = GetHitDice() * conModIncrease;
        MaxHP += hpGain;
        CurrentHP += hpGain;

        string rageName = RageTier == 2 ? "MIGHTY RAGE" : (RageTier == 1 ? "GREATER RAGE" : "RAGE");
        Debug.Log($"[Barbarian] {CharacterName}: {rageName} ACTIVATED! +{bonus} STR/CON, " +
                  $"STR {STR}, CON {CON}, +{hpGain} HP (now {CurrentHP}/{MaxHP}), " +
                  $"Duration: {RageRoundsRemaining} rounds, -2 AC penalty");
        return true;
    }

    /// <summary>
    /// End Barbarian Rage. Remove rage bonuses and apply fatigued state.
    /// Fatigue penalties are applied dynamically via condition-aware ability modifiers.
    /// At L17+ (Tireless Rage), no fatigue after rage ends.
    /// </summary>
    public void DeactivateRage()
    {
        if (!IsRaging) return;

        IsRaging = false;

        int bonus = RageAbilityBonus; // 4/6/8 based on rage tier

        // Remove rage bonuses
        STR -= bonus;
        CON -= bonus;

        // Remove HP from CON decrease
        int conModDecrease = bonus / 2;
        int hpLoss = GetHitDice() * conModDecrease;
        MaxHP -= hpLoss;
        if (CurrentHP > MaxHP) CurrentHP = MaxHP;
        if (CurrentHP < -10) CurrentHP = -10;

        // Apply fatigue state unless Tireless Rage (L17+)
        if (!HasTirelessRage)
        {
            IsFatigued = true;
            Debug.Log($"[Barbarian] {CharacterName}: Rage ended! Now FATIGUED. " +
                      $"STR {STR}, DEX {DEX}, CON {CON}, HP {CurrentHP}/{MaxHP}");
        }
        else
        {
            Debug.Log($"[Barbarian] {CharacterName}: Rage ended! TIRELESS RAGE — not fatigued. " +
                      $"STR {STR}, DEX {DEX}, CON {CON}, HP {CurrentHP}/{MaxHP}");
        }
    }

    // ========== CONDITION MANAGEMENT ==========

    /// <summary>
    /// Apply (or refresh) a combat condition.
    /// Stacking behavior is governed by <see cref="ConditionRules"/> definitions.
    /// </summary>
    public void ApplyCondition(CombatConditionType type, int rounds, string sourceName)
    {
        if (BlocksFearCondition(type))
        {
            Debug.Log($"[Fear] {CharacterName} is immune to fear (Aura of Courage): {type} from {sourceName} not applied");
            return;
        }

        CombatConditionType normalized = ConditionRules.Normalize(type);

        // D&D 3.5: if something would make a fatigued creature fatigued again, it becomes exhausted.
        if (normalized == CombatConditionType.Fatigued)
        {
            if (IsExhaustedState)
            {
                // Already exhausted; no escalation beyond exhausted.
                return;
            }

            if (IsFatiguedState)
            {
                normalized = CombatConditionType.Exhausted;
                IsFatigued = false;
                RemoveCondition(CombatConditionType.Fatigued);
            }
        }

        // Exhausted supersedes fatigued.
        if (normalized == CombatConditionType.Exhausted)
        {
            IsFatigued = false;
            RemoveCondition(CombatConditionType.Fatigued);
        }

        ConditionDefinition def = ConditionRules.GetDefinition(normalized);

        if (def.StackingRule == ConditionStackingRule.StackBySource)
        {
            if (normalized == CombatConditionType.EnergyDrained)
            {
                ActiveConditions.Add(new StatusEffect(normalized, sourceName, rounds));
            }
            else
            {
                var existingBySource = ActiveConditions.FirstOrDefault(c =>
                    ConditionRules.Normalize(c.Type) == normalized && c.SourceName == sourceName);

                if (existingBySource == null)
                    ActiveConditions.Add(new StatusEffect(normalized, sourceName, rounds));
                else
                    RefreshConditionDuration(existingBySource, rounds);
            }

            EnsureLinkedParalyzedHelpless(normalized, rounds, sourceName);
            RefreshNegativeLevelState();
            return;
        }

        var existing = ActiveConditions.FirstOrDefault(c => ConditionRules.Normalize(c.Type) == normalized);
        if (existing == null)
            ActiveConditions.Add(new StatusEffect(normalized, sourceName, rounds));
        else
        {
            // Refresh semantics: latest applier becomes the active source label.
            existing.SourceName = sourceName;
            RefreshConditionDuration(existing, rounds);
        }

        EnsureLinkedParalyzedHelpless(normalized, rounds, sourceName);
        RefreshNegativeLevelState();
    }

    private void EnsureLinkedParalyzedHelpless(CombatConditionType normalized, int rounds, string sourceName)
    {
        if (normalized != CombatConditionType.Paralyzed)
            return;

        var helpless = ActiveConditions.FirstOrDefault(c => ConditionRules.Normalize(c.Type) == CombatConditionType.Helpless);
        if (helpless == null)
        {
            ActiveConditions.Add(new StatusEffect(CombatConditionType.Helpless, sourceName, rounds));
            return;
        }

        helpless.SourceName = sourceName;
        RefreshConditionDuration(helpless, rounds);
    }

    private static void RefreshConditionDuration(StatusEffect existing, int rounds) => TurnDurations.Refresh(existing, rounds);

    /// <summary>
    /// Remove a specific combat condition.
    /// </summary>
    public bool RemoveCondition(CombatConditionType type)
    {
        CombatConditionType normalized = ConditionRules.Normalize(type);
        int idx = ActiveConditions.FindIndex(c => ConditionRules.Normalize(c.Type) == normalized);
        if (idx < 0) return false;

        StatusEffect removed = ActiveConditions[idx];
        ActiveConditions.RemoveAt(idx);

        if (normalized == CombatConditionType.Paralyzed)
            RemoveLinkedHelplessIfNoOtherDriver(removed != null ? removed.SourceName : null);

        RefreshNegativeLevelState();
        return true;
    }

    /// <summary>
    /// Tick all condition durations and return expired effects.
    /// </summary>
    public List<StatusEffect> TickConditions() => TickConditions(null);

    /// <summary>
    /// Tick by one round the conditions whose <see cref="StatusEffect.DurationAnchor"/> passes
    /// <paramref name="ticksForAnchor"/> (null: every condition) and return the expired ones (CMB-006).
    /// </summary>
    public List<StatusEffect> TickConditions(System.Func<CharacterController, bool> ticksForAnchor)
    {
        var expired = new List<StatusEffect>();
        for (int i = ActiveConditions.Count - 1; i >= 0; i--)
        {
            var cond = ActiveConditions[i];
            if (ticksForAnchor != null && !ticksForAnchor(cond.DurationAnchor))
                continue;
            if (!cond.Tick())
                continue;

            CombatConditionType normalized = ConditionRules.Normalize(cond.Type);
            expired.Add(cond);
            ActiveConditions.RemoveAt(i);

            if (normalized == CombatConditionType.Paralyzed)
                RemoveLinkedHelplessIfNoOtherDriver(cond != null ? cond.SourceName : null);
        }

        RefreshNegativeLevelState();
        return expired;
    }

    public void RefreshNegativeLevelState()
    {
        int currentNegativeLevels = NegativeLevelCount;
        int delta = currentNegativeLevels - _cachedNegativeLevelCount;

        if (delta > 0)
            CurrentHP = Mathf.Max(-10, CurrentHP - (delta * 5));

        _cachedNegativeLevelCount = currentNegativeLevels;

        if (CurrentHP > TotalMaxHP)
            CurrentHP = TotalMaxHP;

        EnforceNegativeLevelDeathThreshold();
    }

    public bool EnforceNegativeLevelDeathThreshold()
    {
        int hitDiceForDeath = GetHitDice();
        if (NegativeLevelCount < hitDiceForDeath)
            return false;

        DeathCause ??= "negative levels";
        if (CurrentHP <= -10)
            return true;

        CurrentHP = -10;
        return true;
    }

    private void RemoveLinkedHelplessIfNoOtherDriver(string paralyzedSourceName)
    {
        bool hasOtherHelplessDriver = ActiveConditions.Any(c =>
        {
            if (c == null)
                return false;

            CombatConditionType normalized = ConditionRules.Normalize(c.Type);
            return normalized != CombatConditionType.Helpless
                && normalized != CombatConditionType.Paralyzed
                && ConditionRules.IsHelplessLike(normalized);
        });

        if (hasOtherHelplessDriver)
            return;

        int helplessIndex = ActiveConditions.FindIndex(c => ConditionRules.Normalize(c.Type) == CombatConditionType.Helpless);
        if (helplessIndex < 0)
            return;

        StatusEffect helpless = ActiveConditions[helplessIndex];
        bool linkedSource = string.Equals(helpless != null ? helpless.SourceName : null, paralyzedSourceName, System.StringComparison.Ordinal);
        if (!linkedSource && !string.IsNullOrEmpty(paralyzedSourceName))
            return;

        ActiveConditions.RemoveAt(helplessIndex);
    }

    /// <summary>
    /// Get compact condition display for UI.
    /// </summary>
    public string GetConditionSummary()
    {
        if (ActiveConditions.Count == 0) return "";

        var parts = new List<string>();
        foreach (var c in ActiveConditions)
        {
            ConditionDefinition def = ConditionRules.GetDefinition(c.Type);
            string color = c.Type == CombatConditionType.Grappled ? "#FFAA44"
                : c.Type == CombatConditionType.Prone ? "#FF7777"
                : c.Type == CombatConditionType.Feinted ? "#66CCFF"
                : c.Type == CombatConditionType.ChargePenalty ? "#FF9966"
                : c.Type == CombatConditionType.Flanked ? "#FFB347"
                : c.Type == CombatConditionType.Invisible ? "#88CCFF"
                : "#FFFF66";
            parts.Add($"<color={color}>{def.DisplayName}</color>({c.GetDurationLabel()})");
        }
        return string.Join(" ", parts);
    }

    /// <summary>
    /// Tick rage duration each round; auto-ends rage at 0 rounds.
    /// </summary>
    public void TickRage()
    {
        if (!IsRaging) return;
        RageRoundsRemaining--;
        Debug.Log($"[Barbarian] {CharacterName}: Rage tick - {RageRoundsRemaining} rounds remaining");
        if (RageRoundsRemaining <= 0)
        {
            Debug.Log($"[Barbarian] {CharacterName}: Rage expired!");
            DeactivateRage();
        }
    }

    public int ApplyAbilityDamage(AbilityType ability, int amount)
    {
        if (!HasAbilityScore(ability))
            return 0;

        return AbilityScoreDamage.ApplyDamage(ability, amount);
    }

    public int ApplyAbilityDrain(AbilityType ability, int amount)
    {
        if (!HasAbilityScore(ability))
            return 0;

        return AbilityScoreDamage.ApplyDrain(ability, amount);
    }

    public int HealAbilityDamage(AbilityType ability, int amount)
    {
        return AbilityScoreDamage.HealDamage(ability, amount);
    }

    public int RemoveAbilityDrain(AbilityType ability, int amount)
    {
        return AbilityScoreDamage.RemoveDrain(ability, amount);
    }

    public bool HasAnyAbilityDamageOrDrain()
    {
        return AbilityScoreDamage.HasAnyDamageOrDrain();
    }

    public int HealAllAbilityDamage(int amountPerAbility)
    {
        if (amountPerAbility <= 0)
            return 0;

        int healed = 0;
        healed += AbilityScoreDamage.HealDamage(AbilityType.STR, amountPerAbility);
        healed += AbilityScoreDamage.HealDamage(AbilityType.DEX, amountPerAbility);
        healed += AbilityScoreDamage.HealDamage(AbilityType.CON, amountPerAbility);
        healed += AbilityScoreDamage.HealDamage(AbilityType.INT, amountPerAbility);
        healed += AbilityScoreDamage.HealDamage(AbilityType.WIS, amountPerAbility);
        healed += AbilityScoreDamage.HealDamage(AbilityType.CHA, amountPerAbility);
        return healed;
    }

    /// <summary>Rage AC penalty (-2 while raging via barbarian class feature).</summary>
    public int RageACPenalty => IsRaging ? -2 : 0;

    /// <summary>
    /// AC penalty from the Rage spell (3rd-level Sor/Wiz). Set to -2 when the
    /// spell is active, reset to 0 when it expires. Separate from barbarian rage.
    /// </summary>
    public int SpellRageACPenalty;

    /// <summary>Haste spell bonuses (PHB p.239). +1 attack, +1 dodge AC, +1 Reflex.</summary>
    public int HasteAttackBonus;
    public int HasteACBonus;
    public int HasteReflexBonus;

    /// <summary>
    /// The dodge bonus of the total defense action (PHB p.142: +4, or +6 with 5 or more ranks in Tumble, PHB p.85), from
    /// the moment the action is taken until the start of the creature's next turn. Written only by
    /// CharacterController.BeginTotalDefense and EndTotalDefense (CMB-179, batch 13 step 4, D2); read in
    /// <see cref="DodgeACBonus"/>, so every AC formula sees it and it goes with the Dexterity bonus (PHB p.136).
    /// </summary>
    public int TotalDefenseACBonus;

    /// <summary>Slow spell penalties (PHB p.280). -1 attack, -1 AC, -1 Reflex.</summary>
    public int SlowAttackPenalty;
    public int SlowACPenalty;
    public int SlowReflexPenalty;

    /// <summary>Slow spell speed multiplier (0.5 = half speed). 1.0 = no penalty.</summary>
    public float SlowSpeedMultiplier = 1f;

    // ========== SOLID FOG (area effect, queried dynamically) ==========

    /// <summary>
    /// Solid Fog melee attack penalty (-2 if inside any Solid Fog, 0 otherwise).
    /// Queried dynamically from SolidFogAreaEffect.
    /// </summary>
    public int SolidFogMeleeAttackPenalty =>
        OwnerCharacter != null ? SolidFogAreaEffect.GetMeleeAttackPenaltyFor(OwnerCharacter) : 0;

    /// <summary>
    /// Solid Fog melee damage penalty (-2 if inside any Solid Fog, 0 otherwise).
    /// Queried dynamically from SolidFogAreaEffect.
    /// </summary>
    public int SolidFogMeleeDamagePenalty =>
        OwnerCharacter != null ? SolidFogAreaEffect.GetMeleeDamagePenaltyFor(OwnerCharacter) : 0;

    // ========== FIRE SHIELD ==========
    /// <summary>True while Fire Shield is active on this character.</summary>
    public bool FireShieldActive;
    /// <summary>True = Warm Shield (fire retribution, cold resist); False = Chill Shield (cold retribution, fire resist).</summary>
    public bool FireShieldIsWarm;
    /// <summary>Caster level of the Fire Shield effect (caps retribution damage).</summary>
    public int FireShieldCasterLevel;
    /// <summary>Remaining rounds of Fire Shield duration.</summary>
    public int FireShieldDurationRounds;

    // ========== RESILIENT SPHERE (PHB p.263) ==========
    // Resilient Sphere is now implemented as a STATIONARY AREA EFFECT
    // (ResilientSphereAreaEffect) — not tracked on CharacterStats.
    // Use ResilientSphereAreaEffect.IsCharacterInAnySphere(character) to check.
    // Use ResilientSphereAreaEffect.DoesSphereBlockInteraction(source, target) for blocking.

    /// <summary>
    /// Rage Will save bonus (D&D 3.5e PHB p.25-26).
    /// +2 Normal Rage (L1-10), +3 Greater Rage (L11-19), +4 Mighty Rage (L20).
    /// </summary>
    public int RageWillBonus => IsRaging ? (2 + RageTier) : 0;

    /// <summary>
    /// Total Hit Dice (PHB p.309: character level for a character, total HD for a creature; CHR-071). A creature
    /// built from a definition keeps its definition's total in <see cref="HitDice"/>; a character with class levels
    /// keeps <see cref="HitDice"/> equal to its racial HD plus its applied class levels (the constructor and
    /// <see cref="ApplyPendingLevelUp"/> maintain it; PHB races have no racial HD). Pending level-ups do not count.
    /// Use this, not <see cref="Level"/>, for every HD-gated rule; Level stays for XP, feats and skill caps.
    /// </summary>
    public int GetHitDice()
    {
        if (HitDice > 0)
            return HitDice;

        int classLevels = GetAppliedClassLevelTotal();
        return Mathf.Max(1, classLevels > 0 ? classLevels : Level);
    }

    /// <summary>Sum of the applied class levels (no pending level-ups), without normalising the list.</summary>
    private int GetAppliedClassLevelTotal()
    {
        if (ClassLevels == null)
            return 0;

        int total = 0;
        for (int i = 0; i < ClassLevels.Count; i++)
        {
            ClassLevelEntry entry = ClassLevels[i];
            if (entry != null && !string.IsNullOrWhiteSpace(entry.ClassName) && entry.Level > 0 && !IsInnateSpellcastingEntry(entry))
                total += entry.Level;
        }
        return total;
    }

    // ========== BASE SAVES (D&D 3.5) ==========
    // Racial Hit Dice (creature type progression, MM Table 4-1) plus every real class level (PHB Table 3-1), the same
    // sum for PCs and NPCs (MM p.290, PHB p.59; CRE-004). A PC has no racial Hit Dice, so only its classes count.

    /// <summary>
    /// The class of a <see cref="ClassLevels"/> entry that exists only so the creature casts spells as that class
    /// (MM: a dragon "casts spells as a sorcerer" of a level set by its age; GameManager.InitializeNPCFromDefinition
    /// injects the entry). It is a caster level, not class levels: no BAB, saves or Hit Dice (CRE-004). Null for
    /// everyone else.
    /// </summary>
    public string InnateSpellcastingClass;

    /// <summary>
    /// True when <paramref name="entry"/> is not a real class level for BAB and base saves: the class that only stands
    /// in for racial Hit Dice (<see cref="RacialHitDiceStandInClass"/>, CRE-024; those levels count as
    /// <see cref="RacialHitDice"/> with the creature type's progressions) or the <see cref="InnateSpellcastingClass"/>.
    /// </summary>
    private bool IsRacialHitDiceStandInEntry(ClassLevelEntry entry)
    {
        if (entry == null)
            return false;
        if (!string.IsNullOrEmpty(RacialHitDiceStandInClass)
            && string.Equals(entry.ClassName, RacialHitDiceStandInClass, StringComparison.OrdinalIgnoreCase))
            return true;
        return IsInnateSpellcastingEntry(entry);
    }

    /// <summary>
    /// True when <paramref name="entry"/> is the <see cref="InnateSpellcastingClass"/> entry: a caster level only, so it
    /// adds no BAB, saves or Hit Dice (CRE-004) and no character level (<see cref="Level"/>, CRE-016).
    /// </summary>
    private bool IsInnateSpellcastingEntry(ClassLevelEntry entry)
    {
        return entry != null && !string.IsNullOrEmpty(InnateSpellcastingClass)
            && string.Equals(entry.ClassName, InnateSpellcastingClass, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Sum of the base <paramref name="save"/> of every real class level (PHB p.59; ClassProgression).</summary>
    private int GetTotalClassSaveBonus(SavingThrowType save)
    {
        EnsureMulticlassDataInitialized();

        int total = 0;
        for (int i = 0; i < ClassLevels.Count; i++)
        {
            ClassLevelEntry classLevel = ClassLevels[i];
            if (classLevel == null || string.IsNullOrWhiteSpace(classLevel.ClassName) || IsRacialHitDiceStandInEntry(classLevel))
                continue;

            total += ClassProgression.GetClassBaseSave(classLevel.ClassName, Mathf.Max(1, classLevel.Level), save);
        }

        return total;
    }

    /// <summary>Base Fortitude save: racial Hit Dice (creature type, or the entry's override) plus class levels.</summary>
    public int ClassFortSave =>
        ProgressionCalculator.CalculateRacialSave(CreatureFortitudeProgression, RacialHitDice)
        + GetTotalClassSaveBonus(SavingThrowType.Fortitude);

    /// <summary>Base Reflex save: racial Hit Dice (creature type, or the entry's override) plus class levels.</summary>
    public int ClassRefSave =>
        ProgressionCalculator.CalculateRacialSave(CreatureReflexProgression, RacialHitDice)
        + GetTotalClassSaveBonus(SavingThrowType.Reflex);

    /// <summary>Base Will save: racial Hit Dice (creature type, or the entry's override) plus class levels.</summary>
    public int ClassWillSave =>
        ProgressionCalculator.CalculateRacialSave(CreatureWillProgression, RacialHitDice)
        + GetTotalClassSaveBonus(SavingThrowType.Will);

    /// <summary>
    /// Resistance bonus on all saves: the best of a Ring of Resistance, a Cloak of Resistance (or other worn
    /// resistance item), a Robe of the Archmagi and a resistance-typed spell such as Resistance (PHB p.272). Resistance
    /// bonuses do not stack (PHB p.171), so only the highest applies. Protection from alignment adds its own resistance
    /// bonus only beyond this one (AlignmentProtectionRules.ResistanceSaveIncrease).
    /// </summary>
    public int EffectiveResistanceSaveBonus => Mathf.Max(Mathf.Max(RingResistanceSaveBonus, WondrousSaveAllBonus),
        Mathf.Max(Mathf.Max(WondrousResistanceSaveBonusItem, ArchmagiResistanceSaveBonus), ResistanceSaveBonusFromSpells));

    /// <summary>
    /// A worn Robe of the Archmagi's resistance bonus on saves (+4, DMG p.265), which works only for an arcane
    /// spellcaster: checked here when the save is read, so gaining or losing an arcane class level counts at once.
    /// </summary>
    public int ArchmagiResistanceSaveBonus => WondrousArchmagiResistanceSaveBonus > 0 && HasArcaneSpellcasterClass
        ? WondrousArchmagiResistanceSaveBonus
        : 0;

    /// <summary>
    /// Competence bonus on all saves: the better of a Pale Green Prism ioun stone (+1, DMG p.260) and a competence-typed
    /// spell such as Guidance (PHB p.238). Competence bonuses do not stack (PHB p.171).
    /// </summary>
    public int EffectiveCompetenceSaveBonus => Mathf.Max(WondrousCompetenceSaveBonus, CompetenceSaveBonusFromSpells);

    /// <summary>
    /// Luck bonus on all saves from equipment: the best of a luck blade (LuckSaveBonus), a Stone of Good Luck (DMG p.267)
    /// and a Robe of Stars (DMG p.265). Luck bonuses do not stack (PHB glossary "luck bonus" p.310): only the highest
    /// applies, and in <see cref="EffectSaveBonus"/> it is also compared with luck-typed spells such as Prayer.
    /// </summary>
    public int EquipmentLuckSaveBonus => Mathf.Max(LuckSaveBonus, Mathf.Max(WondrousLuckSaveBonus, WondrousRobeLuckSaveBonus));

    /// <summary>The racial bonus on every save (halfling +1, PHB p.20; RaceData.SaveBonusAllSaves). 0 without a race.</summary>
    public int RacialAllSavesBonus => Race != null ? Mathf.Max(0, Race.SaveBonusAllSaves) : 0;

    /// <summary>
    /// The save modifier against an effect that has no special bonus (CHR-018, PHB p.177-178): ability modifier, base
    /// save (racial Hit Dice and class levels), feats (Great Fortitude, Lightning Reflexes, Iron Will), Divine Grace
    /// (paladin 2, CHA bonus, PHB p.44), the racial bonus on all saves, the resistance and competence bonuses above, the
    /// typed effect bonuses of <see cref="EffectSaveBonus"/> (spells, equipment luck, the barbarian's rage on Will; PHB
    /// p.171 stacking), a familiar's bonus and condition modifiers. Bonuses that apply only against some
    /// effects (racial against poison or enchantment, Still Mind, morale against fear, ...) are added by
    /// <see cref="SaveRules.Modifier(CharacterStats, SavingThrowType, SaveContext)"/>, which every save roll uses.
    /// </summary>
    public int GetSaveTotal(SavingThrowType save)
    {
        if (TruthProbe.On) TruthProbe.Read(this, TruthKind.Save);
        int shared = DivineGraceBonus + RacialAllSavesBonus + EffectSaveBonus(save)
            + EffectiveResistanceSaveBonus + EffectiveCompetenceSaveBonus;
        switch (save)
        {
            case SavingThrowType.Fortitude:
                return CONMod + ClassFortSave + FeatFortitudeBonus + shared + ConditionFortitudeModifier
                    + (WizardFamiliar != null ? WizardFamiliar.FortitudeBonus : 0);
            case SavingThrowType.Reflex:
                return DEXMod + ClassRefSave + FeatReflexBonus + shared + ConditionReflexModifier
                    + (WizardFamiliar != null ? WizardFamiliar.ReflexBonus : 0);
            default:
                return WISMod + ClassWillSave + FeatWillBonus + shared + ConditionWillModifier;
        }
    }

    /// <summary>Fortitude save against an effect with no special bonus (<see cref="GetSaveTotal"/>).</summary>
    public int FortitudeSave => GetSaveTotal(SavingThrowType.Fortitude);

    /// <summary>Reflex save against an effect with no special bonus (<see cref="GetSaveTotal"/>).</summary>
    public int ReflexSave => GetSaveTotal(SavingThrowType.Reflex);

    /// <summary>Will save against an effect with no special bonus (<see cref="GetSaveTotal"/>).</summary>
    public int WillSave => GetSaveTotal(SavingThrowType.Will);

    // ========== FEATS (D&D 3.5) ==========
    /// <summary>Set of feats this character has.</summary>
    public HashSet<string> Feats = new HashSet<string>();

    /// <summary>
    /// Whether this creature has a feat or is treated as having it: a feat it took (<see cref="Feats"/>), or a ranger's
    /// combat style feat while he wears light or no armor (PHB p.48; RangerRules.CombatStyleTreatsAsHavingFeat, CHR-020).
    /// Use <see cref="HasOwnFeat"/> to ask whether the feat was taken (feat selection, adding a feat). A feat taken on
    /// the strength of a combat style feat is unusable while the style does not apply (PHB p.87;
    /// RangerRules.LosesFeatToMissingStylePrerequisite).
    /// </summary>
    public bool HasFeat(string featName)
    {
        if (TruthProbe.On) TruthProbe.Read(this, TruthKind.Feat);
        if (Feats.Contains(featName))
            return !RangerRules.LosesFeatToMissingStylePrerequisite(this, featName);
        return RangerRules.CombatStyleTreatsAsHavingFeat(this, featName);
    }

    /// <summary>
    /// Whether this creature took <paramref name="featName"/> (it is in <see cref="Feats"/>), ignoring feats a class only treats it as
    /// having and those the form of a wild shape or an Alter Self lends it while it lasts (PHB p.197).
    /// </summary>
    public bool HasOwnFeat(string featName)
        => Feats.Contains(featName)
           && !(ActiveWildShape != null && ActiveWildShape.GainedFeats.Contains(featName))
           && !(ActiveAlterSelf != null && ActiveAlterSelf.GainedFeats.Contains(featName));

    /// <summary>Puts a feat's bare name among the creature's own: one its form lent it until now stays when the form ends.</summary>
    public void AddOwnFeatName(string featName)
    {
        Feats.Add(featName);
        ActiveWildShape?.GainedFeats.Remove(featName);
        ActiveAlterSelf?.GainedFeats.Remove(featName);
    }

    /// <summary>
    /// Each feat taking with its parameter and count, beside the bare names in <see cref="Feats"/> (combat basics step 4,
    /// CHR-008; <see cref="FeatInstance"/>). Filled by <see cref="AddFeat"/>; a feat added straight to <see cref="Feats"/>
    /// (test fixtures, wild shape and Alter Self forms) has no instance and counts once.
    /// </summary>
    public List<FeatInstance> FeatInstances = new List<FeatInstance>();

    /// <summary>
    /// Adds one taking of a feat (combat basics step 4, CHR-008). <paramref name="feat"/> is a bare name or the stat-block
    /// form "Name (param)" (<see cref="FeatNameParser"/>); <paramref name="parameter"/>, when given, is the choice instead.
    /// The bare name goes into <see cref="Feats"/>, so <see cref="HasFeat"/> keeps working; the instance keeps the
    /// parameter. A Weapon Focus weapon also joins <see cref="WeaponFocusWeapons"/>. Taking a feat again with the same
    /// parameter counts only for a feat that may be taken more than once and names no choice (Toughness, PHB p.101; Extra
    /// Turning, PHB p.94): a weapon, skill or school feat names a different choice each time (PHB p.94, p.100, p.102).
    /// </summary>
    public void AddFeat(string feat, string parameter = null)
    {
        if (!FeatNameParser.TryParse(feat, out string name, out string parsedParameter))
            return;
        string param = string.IsNullOrWhiteSpace(parameter) ? parsedParameter : parameter.Trim();

        FeatDefinition def = FeatDefinitions.GetFeat(name);
        bool stacks = def != null && def.CanTakeMultiple && string.IsNullOrWhiteSpace(param)
            && !FeatManager.RequiresFeatChoice(def);
        // A feat already in Feats with no instance (added by name) counts as one taking already.
        bool takenByNameOnly = HasOwnFeat(name) && !FeatInstances.Exists(f => f != null && f.Name == name);

        AddOwnFeatName(name);
        if (name == "Weapon Focus" && !string.IsNullOrWhiteSpace(param) && !HasWeaponFocus(param))
            WeaponFocusWeapons.Add(param);

        FeatInstance existing = FindFeatInstance(name, param);
        if (existing == null)
        {
            FeatInstances.Add(new FeatInstance(name, param, stacks && takenByNameOnly ? 2 : 1));
            return;
        }

        if (stacks)
            existing.Count++;
    }

    /// <summary>The instance of <paramref name="name"/> with <paramref name="parameter"/> (case-insensitive), or null.</summary>
    public FeatInstance FindFeatInstance(string name, string parameter)
    {
        for (int i = 0; i < FeatInstances.Count; i++)
        {
            FeatInstance instance = FeatInstances[i];
            if (instance == null || instance.Name != name)
                continue;
            bool bothEmpty = string.IsNullOrWhiteSpace(instance.Parameter) && string.IsNullOrWhiteSpace(parameter);
            if (bothEmpty || string.Equals(instance.Parameter, parameter, System.StringComparison.OrdinalIgnoreCase))
                return instance;
        }
        return null;
    }

    /// <summary>
    /// How many times this creature took <paramref name="name"/>: the counts of its instances, at least 1 while the name
    /// is in <see cref="Feats"/>, 0 when it is not (a form's feat taken away again). Toughness and Extra Turning read it.
    /// </summary>
    public int GetFeatCount(string name)
    {
        if (string.IsNullOrEmpty(name) || !Feats.Contains(name))
            return 0;
        int count = 0;
        for (int i = 0; i < FeatInstances.Count; i++)
        {
            if (FeatInstances[i] != null && FeatInstances[i].Name == name)
                count += FeatInstances[i].Count;
        }
        return Mathf.Max(1, count);
    }

    /// <summary>
    /// The choices this creature named for <paramref name="name"/> (its instances' parameters; for Weapon Focus also
    /// <see cref="WeaponFocusWeapons"/>), without duplicates. Empty when the feat names none.
    /// </summary>
    public List<string> GetFeatParameters(string name)
    {
        var result = new List<string>();
        if (string.IsNullOrEmpty(name))
            return result;
        if (name == "Weapon Focus")
        {
            for (int i = 0; i < WeaponFocusWeapons.Count; i++)
                AddDistinctParameter(result, WeaponFocusWeapons[i]);
        }
        for (int i = 0; i < FeatInstances.Count; i++)
        {
            FeatInstance instance = FeatInstances[i];
            if (instance != null && instance.Name == name)
                AddDistinctParameter(result, instance.Parameter);
        }
        return result;
    }

    private static void AddDistinctParameter(List<string> list, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;
        for (int i = 0; i < list.Count; i++)
        {
            if (string.Equals(list[i], value, System.StringComparison.OrdinalIgnoreCase))
                return;
        }
        list.Add(value.Trim());
    }


    /// <summary>
    /// Effective caster level for a class: the class's caster level (CasterLevelRules.ClassCasterLevel: the class level,
    /// or one-half of it from 4th level for a paladin or ranger, PHB p.44 and p.48) at the class level less the negative
    /// levels (DMG p.293), plus a worn item's caster level bonus. When className is omitted, returns the highest caster
    /// level among the spellcasting classes. A cast's caster level comes from CasterLevelRules.For (the casting class,
    /// the domain boost, an item's caster level).
    /// </summary>
    public int GetCasterLevel(string className = null)
    {
        if (!IsSpellcaster)
            return 0;

        EnsureMulticlassDataInitialized();

        if (!string.IsNullOrWhiteSpace(className))
            return WithItemCasterLevelBonus(CasterLevelRules.ClassCasterLevel(className, GetClassLevel(className) - NegativeLevelCount));

        int best = 0;
        for (int i = 0; i < ClassLevels.Count; i++)
        {
            ClassLevelEntry entry = ClassLevels[i];
            if (entry == null)
                continue;

            ICharacterClass classDef = ClassRegistry.GetClass(entry.ClassName);
            if (classDef == null || !classDef.IsSpellcaster)
                continue;

            best = Mathf.Max(best, CasterLevelRules.ClassCasterLevel(entry.ClassName, entry.Level - NegativeLevelCount));
        }

        return WithItemCasterLevelBonus(best);
    }

    /// <summary>
    /// Adds the caster level bonus of worn items (an Orange Prism ioun stone, +1 caster level, DMG p.260;
    /// <see cref="WondrousCasterLevelBonus"/>, CHR-018) to a caster level above 0. It raises the level the caster's
    /// spells work at, not the spells per day, which come from class level.
    /// </summary>
    private int WithItemCasterLevelBonus(int casterLevel)
    {
        return casterLevel > 0 ? casterLevel + Mathf.Max(0, WondrousCasterLevelBonus) : casterLevel;
    }

    /// <summary>
    /// Get domain-boosted caster level for a specific spell.
    /// D&D 3.5e PHB domain granted powers:
    ///   Good domain: +1 CL on [Good] spells
    ///   Evil domain: +1 CL on [Evil] spells
    ///   Law domain:  +1 CL on [Lawful] spells
    ///   Chaos domain: +1 CL on [Chaotic] spells
    ///   Healing domain: +1 CL on [Healing] spells
    ///   Knowledge domain: +1 CL on Divination spells
    /// </summary>
    public int GetDomainBoostedCasterLevel(SpellData spell, string className = null)
    {
        int baseCL = GetCasterLevel(className);
        if (spell == null || ChosenDomains == null || ChosenDomains.Count == 0)
            return baseCL;

        int bonus = 0;

        for (int i = 0; i < ChosenDomains.Count; i++)
        {
            string domain = ChosenDomains[i];
            if (string.IsNullOrEmpty(domain)) continue;

            switch (domain)
            {
                case "Good":
                    if (spell.HasDescriptor(SpellDescriptor.Good)) bonus = Mathf.Max(bonus, 1);
                    break;
                case "Evil":
                    if (spell.HasDescriptor(SpellDescriptor.Evil)) bonus = Mathf.Max(bonus, 1);
                    break;
                case "Law":
                    if (spell.HasDescriptor(SpellDescriptor.Lawful)) bonus = Mathf.Max(bonus, 1);
                    break;
                case "Chaos":
                    if (spell.HasDescriptor(SpellDescriptor.Chaotic)) bonus = Mathf.Max(bonus, 1);
                    break;
                case "Healing":
                    if (spell.HasDescriptor(SpellDescriptor.Healing)) bonus = Mathf.Max(bonus, 1);
                    break;
                case "Knowledge":
                    if (spell.HasDescriptor(SpellDescriptor.Divination)) bonus = Mathf.Max(bonus, 1);
                    break;
            }
        }

        return baseCL + bonus;
    }

    /// <summary>
    /// The level the casting Concentration proxy reads (CHR-085): the highest spellcasting class level less the negative
    /// levels, plus a worn item's caster level bonus, as GetCasterLevel() gave it before batch 11 step 14. It is not
    /// halved for a paladin or ranger: the proxy stands in for Concentration ranks (PHB p.69-70, up to the character
    /// level + 3), which the half caster level of PHB p.44 and p.48 does not touch.
    /// </summary>
    private int GetConcentrationProxyLevel()
    {
        if (!IsSpellcaster)
            return 0;

        EnsureMulticlassDataInitialized();

        int best = 0;
        for (int i = 0; i < ClassLevels.Count; i++)
        {
            ClassLevelEntry entry = ClassLevels[i];
            if (entry == null)
                continue;

            ICharacterClass classDef = ClassRegistry.GetClass(entry.ClassName);
            if (classDef == null || !classDef.IsSpellcaster)
                continue;

            best = Mathf.Max(best, Mathf.Max(0, entry.Level - NegativeLevelCount));
        }

        return WithItemCasterLevelBonus(best);
    }

    /// <summary>
    /// D&D 3.5e spellcasting concentration bonus used when casting in combat: the class-level proxy
    /// (<see cref="GetConcentrationProxyLevel"/>, CHR-085: RAW is Concentration ranks) + CON modifier (+4 Combat
    /// Casting when applicable).
    /// </summary>
    public int GetSpellcastingConcentrationBonus(bool includeCombatCasting = true)
    {
        int bonus = GetConcentrationProxyLevel() + CONMod;
        if (includeCombatCasting && HasFeat("Combat Casting"))
            bonus += 4;
        return bonus;
    }

    /// <summary>
    /// Human-readable concentration breakdown for combat spellcasting checks.
    /// </summary>
    public string GetSpellcastingConcentrationBreakdown(bool includeCombatCasting = true)
    {
        string breakdown = $"Caster Level {GetConcentrationProxyLevel()} + CON {FormatMod(CONMod)}";
        if (includeCombatCasting && HasFeat("Combat Casting"))
            breakdown += " + Combat Casting +4";
        return breakdown;
    }
    /// <summary>
    /// All weapons chosen for Weapon Focus (and related feats like Weapon Specialization, Improved Critical).
    /// D&D 3.5e: Weapon Focus can be taken multiple times, each time for a different weapon.
    /// </summary>
    public List<string> WeaponFocusWeapons = new List<string>();

    /// <summary>
    /// Backward-compatible accessor for the first/primary Weapon Focus weapon.
    /// Setting this adds the weapon to the list if not already present.
    /// Getting returns the first weapon in the list (or null/empty if none).
    /// </summary>
    public string WeaponFocusChoice
    {
        get => WeaponFocusWeapons.Count > 0 ? WeaponFocusWeapons[0] : null;
        set
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            if (!WeaponFocusWeapons.Contains(value))
                WeaponFocusWeapons.Add(value);
        }
    }

    /// <summary>Check if the character has Weapon Focus for a specific weapon.</summary>
    public bool HasWeaponFocus(string weaponName)
    {
        if (string.IsNullOrWhiteSpace(weaponName) || WeaponFocusWeapons.Count == 0)
            return false;
        for (int i = 0; i < WeaponFocusWeapons.Count; i++)
        {
            if (string.Equals(WeaponFocusWeapons[i], weaponName, System.StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Extra individual weapon proficiencies granted by a creature's Monster Manual entry (the weapons it is described as
    /// using, set by <see cref="CreatureProficiency.ApplyFromDefinition"/>, CHR-072) or other features. Matched by display
    /// name or by kind of weapon (WeaponKindKey), so copies and composite bows count. The War domain gives the Martial
    /// Weapon Proficiency feat instead (GameManager.GrantWarDomainFeats).
    /// </summary>
    public List<string> ExtraWeaponProficiencies = new List<string>();

    // ========== CREATURE-TYPE PROFICIENCY (MM p.305-317, CHR-072) ==========
    // Set only by CreatureProficiency.ApplyFromDefinition when a creature is built from an NPCDefinition; PCs keep the
    // defaults, so their proficiency comes from class, race and ExtraWeaponProficiencies alone.

    /// <summary>
    /// The class whose levels only stand in for racial Hit Dice (CRE-024: most monsters carry a placeholder Warrior
    /// level, and an empty class falls back to Fighter). The class proficiency tables ignore it, so a gnoll or an ogre
    /// gets the proficiencies of its creature type, not of a Warrior. Null when every class level is real.
    /// </summary>
    public string RacialHitDiceStandInClass;

    /// <summary>The creature type grants all simple weapons (MM type traits: humanoids without a class, fey, giants, monstrous humanoids, outsiders, undead, humanoid-shaped aberrations, elementals and dragons).</summary>
    public bool CreatureTypeSimpleWeaponProficiency;

    /// <summary>The creature type grants all martial weapons (MM type traits: giants and outsiders).</summary>
    public bool CreatureTypeMartialWeaponProficiency;

    /// <summary>
    /// The heaviest armor the creature is proficient with through its type: the armor its entry describes it wearing,
    /// and all lighter types (MM type traits). None when the type grants no armor.
    /// </summary>
    public ArmorCategory CreatureArmorProficiency = ArmorCategory.None;

    /// <summary>Shield proficiency from the creature type (any armor proficiency, MM type traits) or a racial trait in the entry (lizardfolk, MM p.169). Tower shields excluded.</summary>
    public bool CreatureShieldProficiency;

    /// <summary>Chosen skill for Skill Focus.</summary>
    public string SkillFocusChoice;

    /// <summary>Chosen school for Spell Focus (e.g. "Evocation", "Conjuration").</summary>
    public string SpellFocusSchool;

    /// <summary>Chosen school for Greater Spell Focus.</summary>
    public string GreaterSpellFocusSchool;

    /// <summary>Combat Expertise value (0 to 5): trade attack for AC.</summary>
    public int CombatExpertiseValue;

    // ========== ATTACKS OF OPPORTUNITY (D&D 3.5) ==========

    /// <summary>Number of AoOs used this round.</summary>
    public int AttacksOfOpportunityUsed;

    /// <summary>Maximum AoOs per round (1 default, 1+DEX mod with Combat Reflexes).</summary>
    public int MaxAttacksOfOpportunity = 1;

    /// <summary>
    /// Global AoO toggle for traits that never threaten/provoke AoOs (for example swarms).
    /// </summary>
    public bool CanMakeAttacksOfOpportunity = true;

    /// <summary>
    /// Reset AoO counters at the start of this character's turn.
    /// Recalculates MaxAttacksOfOpportunity based on Combat Reflexes feat.
    /// </summary>
    public void ResetAttacksOfOpportunity()
    {
        AttacksOfOpportunityUsed = 0;
        MaxAttacksOfOpportunity = FeatManager.GetMaxAoOPerRound(this);
        Debug.Log($"[CharacterStats] {CharacterName} AoO reset: {MaxAttacksOfOpportunity} max" +
                  (HasFeat("Combat Reflexes") ? $" (Combat Reflexes: 1 + {Mathf.Max(0, DEXMod)} DEX)" : ""));
    }

    /// <summary>Whether this character has remaining AoOs this round.</summary>
    public bool HasRemainingAoO => AttacksOfOpportunityUsed < MaxAttacksOfOpportunity;

    /// <summary>
    /// Adds feats from a list (character creation, presets, tests), each a bare name or "Name (param)" (<see cref="AddFeat"/>).
    /// Does NOT clear existing feats - adds to them.
    /// </summary>
    public void AddFeats(List<string> featNames)
    {
        foreach (string feat in featNames)
        {
            AddFeat(feat);
            Debug.Log($"[Feats] {CharacterName} gained feat: {feat}");
        }
    }

    /// <summary>
    /// Auto-grant ONLY legitimate automatic feats based on character class.
    /// Delegates to the class definition from ClassRegistry.
    /// 
    /// Per D&D 3.5e PHB p.40, only Monk gets an automatic feat (Improved Unarmed Strike
    /// at 1st level). All other classes have NO automatic feats.
    /// Note: Stunning Fist is NOT automatic — it's a bonus feat choice for Monks.
    /// Bonus feat selections (Fighter, Wizard, Monk choices) are handled separately
    /// by the character creation UI / level-up system.
    /// </summary>
    public void InitFeats()
    {
        Feats.Clear();
        FeatInstances.Clear();
        ClassRegistry.Init();
        EnsureMulticlassDataInitialized();

        for (int i = 0; i < ClassLevels.Count; i++)
        {
            ClassLevelEntry classLevel = ClassLevels[i];
            if (classLevel == null)
                continue;

            ICharacterClass classDef = ClassRegistry.GetClass(classLevel.ClassName);
            if (classDef != null)
                classDef.InitFeats(this);
        }
    }

    // ========== FEAT-DERIVED STATS ==========

    /// <summary>Total initiative modifier: DEX mod + feat bonuses + condition modifiers.</summary>
    public int InitiativeModifier => DEXMod + FeatManager.GetInitiativeBonus(this) + ConditionInitiativeModifier;

    /// <summary>Fortitude save bonus from feats (Great Fortitude).</summary>
    public int FeatFortitudeBonus => FeatManager.GetFortitudeSaveBonus(this);

    /// <summary>Reflex save bonus from feats (Lightning Reflexes).</summary>
    public int FeatReflexBonus => FeatManager.GetReflexSaveBonus(this);

    /// <summary>Will save bonus from feats (Iron Will).</summary>
    public int FeatWillBonus => FeatManager.GetWillSaveBonus(this);

    /// <summary>HP bonus from feats (Toughness).</summary>
    public int FeatHPBonus => FeatManager.GetTotalHPBonus(this);

    /// <summary>Bonus HP from wondrous item CON enhancement (e.g., Amulet of Health). = delta_CON_mod × Hit Dice (CHR-071).</summary>
    public int WondrousCONBonusHP
    {
        get
        {
            if (WondrousEnhancementCON <= 0 || !HasConstitution()) return 0;
            int baseCONMod = GetAbilityModifier(GetEffectiveAbilityScore(AbilityType.CON)); // without enhancement
            int enhancedCONMod = GetAbilityModifier(Cursed(AbilityType.CON, ScoreAfterLoss(AbilityType.CON) + WondrousEnhancementCON));
            int delta = enhancedCONMod - baseCONMod;
            return delta * GetHitDice();
        }
    }

    /// <summary>Total Max HP including feat bonuses, spell bonuses, familiar bonuses, wondrous CON bonus, and negative level reduction.</summary>
    public int TotalMaxHP
    {
        get
        {
            if (TruthProbe.On) TruthProbe.Read(this, TruthKind.HitPoints);
            return Mathf.Max(1, MaxHP + FeatHPBonus + BonusMaxHP + WondrousCONBonusHP + (WizardFamiliar != null ? WizardFamiliar.HitPointBonus : 0) - NegativeLevelHpPenalty);
        }
    }

    /// <summary>AC bonus from Dodge feat.</summary>
    public int FeatACBonus => FeatManager.GetACBonus(this);

    /// <summary>Attack bonus from Weapon Focus/Greater Weapon Focus (for primary/first weapon).</summary>
    public int WeaponFocusAttackBonus => WeaponFocusWeapons.Count > 0
        ? FeatManager.GetWeaponFocusBonus(this, WeaponFocusWeapons[0])
        : 0;

    /// <summary>Damage bonus from Weapon Specialization/Greater Weapon Specialization (for primary/first weapon).</summary>
    public int WeaponSpecDamageBonus => WeaponFocusWeapons.Count > 0
        ? FeatManager.GetWeaponSpecializationBonus(this, WeaponFocusWeapons[0])
        : 0;

    /// <summary>Get feat bonus for a specific skill.</summary>
    public int GetFeatSkillBonus(string skillName) => FeatManager.GetSkillFeatBonus(this, skillName);

    // ========== RACE ==========
    /// <summary>The character's race data (Dwarf, Elf, Human, etc.).</summary>
    public RaceData Race;

    /// <summary>The race she was born with, in a wild shape too, where <see cref="Race"/> is none: what a level-up asks (CHR-195).</summary>
    public RaceData OwnRace => ActiveWildShape != null ? ActiveWildShape.Race : Race;

    /// <summary>
    /// The creature's spell-like abilities and their uses left (batch 16 step 15; MM p.315): its race's
    /// (RacialTraitRules.GrantSpellLikeAbilities, the gnome's PHB p.17 list) and its entry's (NPCDefinition.SpellLikeAbilities).
    /// Cast through CastSourceKind.SpellLike by SpellLikeAbilityRules, for PCs and NPCs alike.
    /// </summary>
    public SpellLikeAbilityState SpellLikeAbilities = new SpellLikeAbilityState();

    /// <summary>
    /// The senses of the creature's type and entry (batch 17 step 1): written by GameManager.InitializeNPCFromDefinition for
    /// each spawn, a human's senses for a PC. The race's and the items' senses are in <see cref="RaceData.Senses"/> and
    /// <see cref="ItemSenses"/>; read all of them together through SenseRules.Of. A new shape does not rewrite this record:
    /// SenseRules.Of leaves the extraordinary senses out while a wild shape lasts (PHB p.197).
    /// </summary>
    public CreatureSenses Senses = new CreatureSenses();

    /// <summary>The light the creature sheds by itself (<see cref="NPCDefinition.Glow"/>), or null; LightBearers makes it shine.</summary>
    public LightEmission Glow;

    /// <summary>The senses that worn items give (goggles of night, robe of eyes), rebuilt by Inventory.RecalculateStats.</summary>
    public CreatureSenses ItemSenses = new CreatureSenses();

    /// <summary>Base size (normally from race, but can be overridden for monsters/templates).</summary>
    public global::SizeCategory BaseSizeCategory;

    /// <summary>Current effective size after temporary effects (Enlarge/Reduce, etc.).</summary>
    public global::SizeCategory CurrentSizeCategory;

    /// <summary>
    /// True for tall anatomies (humanoids/giants), false for long anatomies (quadrupeds/serpentine).
    /// Used to compute natural reach rules for Large+ creatures.
    /// </summary>
    public bool IsTallCreature = true;

    /// <summary>
    /// True for a four-legged creature, which carries and drags with the PHB p.162 quadruped multipliers; every other
    /// creature uses the biped ones (delegated RAW reading 2026-10-14, CMB-163; CharacterController.GetCarryingCapacityMultiplier).
    /// Set from NPCDefinition.IsQuadruped; false for PCs.
    /// </summary>
    public bool IsQuadruped;

    /// <summary>Broad creature type used by some spells (e.g., Humanoid-only effects).</summary>
    public string CreatureType = "Humanoid";

    /// <summary>Broad body-material composition used for spell/item interactions.</summary>
    public MaterialComposition MaterialComposition = MaterialComposition.Organic;

    /// <summary>
    /// Total Hit Dice: a creature's definition total, or a character's racial HD plus applied class levels (kept in
    /// step on every level-up, CHR-071). Read it through <see cref="GetHitDice"/>.
    /// </summary>
    public int HitDice;

    /// <summary>
    /// Racial Hit Dice: the part of <see cref="HitDice"/> that follows the creature type's progressions
    /// (<see cref="CreatureBABProgression"/> and the three save progressions, MM Table 4-1) rather than a class. 0 for a
    /// PC (PHB races have none) and for a creature whose Hit Dice are all class levels (a 1-HD humanoid, MM p.310). Set
    /// at spawn from <see cref="NPCDefinition.ResolveRacialHitDice"/>. BAB and base saves add this part and every real
    /// class level (MM p.290; CRE-004).
    /// </summary>
    public int RacialHitDice;

    /// <summary>BAB progression of the racial Hit Dice (creature type, or the entry's <c>BABOverride</c>).</summary>
    public BABProgression CreatureBABProgression = BABProgression.Medium;
    public SaveProgression CreatureFortitudeProgression = SaveProgression.Poor;
    public SaveProgression CreatureReflexProgression = SaveProgression.Poor;
    public SaveProgression CreatureWillProgression = SaveProgression.Poor;

    /// <summary>Innate natural armor bonus separate from worn armor.</summary>
    public int NaturalArmorBonus;

    /// <summary>
    /// MM Trip (Ex): a hit with the trigger natural attack (<see cref="TripTriggerAttackName"/>) allows a free trip
    /// attempt (GameManager.TryResolveFreeTripOnHit, ThreatSystem.ExecuteAoO; CMB-125).
    /// </summary>
    public bool HasTripAttack;

    /// <summary>
    /// The trip check modifier the creature's MM Trip (Ex) entry prints (wolf +1, MM p.283), kept as reference data
    /// only: nothing reads it. The trip check is computed from Strength and special size
    /// (CharacterController.GetTripAttackerCheckModifier), which gives the same number for a stat block that matches the MM.
    /// </summary>
    public int TripAttackCheckBonus;

    /// <summary>The trigger attack when <see cref="TripTriggerAttackName"/> is empty: every MM Trip (Ex) entry names the bite.</summary>
    public const string DefaultTripTriggerAttackName = "Bite";

    /// <summary>
    /// The natural attack whose hit allows the Trip (Ex) free trip, as the creature's MM entry names it (the bite for
    /// wolves, dire wolves, worgs, hyenas, shadow mastiffs, yeth hounds and werewolves; "Claw, Bite" for the cheetah,
    /// MM p.271). A comma-separated list names several attacks; empty means <see cref="DefaultTripTriggerAttackName"/>.
    /// Copied from <see cref="NPCDefinition.TripTriggerAttackName"/>; read through <see cref="IsTripTriggerAttack"/> (CMB-125).
    /// </summary>
    public string TripTriggerAttackName;

    /// <summary>
    /// Whether a hit with <paramref name="attackName"/> (a CombatResult.WeaponName or a natural attack's Name) allows
    /// this creature's Trip (Ex) free trip: it has the ability and the name contains one of its trigger attack names
    /// (case-insensitive, the same name match as the Improved Grab trigger). A weapon, an unarmed strike or another
    /// natural attack never triggers it (CMB-125). The one test for the free trip after a hit (PC and NPC turns,
    /// charges, AoOs) and for the AI's rider count (NaturalAttackChoice).
    /// </summary>
    public bool IsTripTriggerAttack(string attackName)
    {
        if (!HasTripAttack || string.IsNullOrWhiteSpace(attackName))
            return false;

        string triggers = string.IsNullOrWhiteSpace(TripTriggerAttackName) ? DefaultTripTriggerAttackName : TripTriggerAttackName;
        string[] names = triggers.Split(',');
        for (int i = 0; i < names.Length; i++)
        {
            string trigger = names[i].Trim();
            if (trigger.Length > 0 && attackName.IndexOf(trigger, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Exceptionally stable creature (more than two legs, or a stability trait): +4 on checks to
    /// resist bull rush, trip and overrun (PHB p.154, p.157, p.158). Copied from
    /// <see cref="NPCDefinition.IsExceptionallyStable"/>; read by
    /// <c>CharacterController.GetManeuverStabilityBonus</c>. PC dwarves get the same +4 from
    /// <c>RaceData.StabilityBonus</c>.
    /// </summary>
    public bool IsExceptionallyStable;

    /// <summary>
    /// Per-creature Vorpal beheading reading from the MM description, copied from
    /// <see cref="NPCDefinition.Beheading"/>; <see cref="BeheadingResult.ByType"/> (every PC) uses the type defaults in
    /// <see cref="GetVorpalBeheadingResult"/> (ITM-067).
    /// </summary>
    public BeheadingResult Beheading = BeheadingResult.ByType;

    /// <summary>
    /// What a Vorpal weapon's severed head does to this creature (DMG p.226): oozes and many aberrations have no head,
    /// golems and undead other than vampires are not affected by its loss, and most other creatures die. Defaults by
    /// type: ooze and swarm (no discernible anatomy, MM p.316) have no head; undead and golems are unaffected; every
    /// other creature, constructs other than golems, elementals and plants included, has a head and dies. A
    /// per-creature <see cref="Beheading"/> from the MM description overrides it (vampires and vampire spawn die, MM
    /// p.253-254; the air elemental, the fungi and the thoqqua have no head; headless aberrations; hydras are unaffected
    /// because one severed head does not kill them, MM p.155-156). Delegated RAW reading
    /// 2026-10-14 (ITM-067), the same for PCs and NPCs.
    /// </summary>
    public BeheadingResult GetVorpalBeheadingResult()
    {
        if (Beheading != BeheadingResult.ByType)
            return Beheading;
        if (IsSwarm)
            return BeheadingResult.NoHead;

        string type = string.IsNullOrEmpty(CreatureType) ? string.Empty : CreatureType.Trim().ToLowerInvariant();
        if (type == "ooze")
            return BeheadingResult.NoHead;
        if (type == "undead")
            return BeheadingResult.Unaffected;
        if (type == "construct" && IsGolem())
            return BeheadingResult.Unaffected;
        return BeheadingResult.Dies;
    }

    /// <summary>A golem by its MM entry id (flesh_golem), for <see cref="GetVorpalBeheadingResult"/>; never by display name (CORE-017).</summary>
    private bool IsGolem()
    {
        return SourceNpcDefinitionId != null && SourceNpcDefinitionId.IndexOf("golem", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// <summary>Monster special: successful natural-attack hit can start a grapple as a free action.</summary>
    public bool HasImprovedGrab;

    // ── Stunning Fist tracking ──
    /// <summary>
    /// Stunning Fist attempts per day (PHB p.101): one per four character levels; a monk with the feat gets one per monk
    /// level plus one per four levels in other classes (CHR-003). Character level is Hit Dice, so racial Hit Dice count as
    /// levels in other classes (MM p.290; delegated RAW reading 2026-10-14).
    /// </summary>
    public int StunningFistUsesPerDay
    {
        get
        {
            if (!HasFeat("Stunning Fist")) return 0;
            int hitDice = GetHitDice();
            int monkLevel = MonkLevel;
            if (monkLevel > 0)
                return monkLevel + Mathf.Max(0, hitDice - monkLevel) / 4;
            return hitDice / 4;
        }
    }
    public int StunningFistUsesRemaining = -1; // -1 means not yet initialized

    /// <summary>Initialize or reset daily Stunning Fist uses.</summary>
    public void ResetStunningFistUses()
    {
        StunningFistUsesRemaining = StunningFistUsesPerDay;
    }

    /// <summary>
    /// Stunning Fist is declared for the next unarmed melee attack (the catalog's stunning-fist entry; StunningFistRules,
    /// PHB p.101, combat basics step 19): that attack uses it up, hit or miss; unused, it lapses at the end of the turn.
    /// </summary>
    public bool StunningFistDeclared;

    /// <summary>A Stunning Fist attempt was made since this creature's turn started (once per round, PHB p.101; cleared at its turn start).</summary>
    public bool StunningFistAttemptedThisRound;

    // ── Deflect Arrows tracking ──
    /// <summary>Whether Deflect Arrows has been used this round.</summary>
    public bool DeflectArrowsUsedThisRound;

    // ── Mounted Combat tracking ──
    /// <summary>Whether Mounted Combat feat has been used this round (once per round).</summary>
    public bool HasUsedMountedCombatThisRound;

    // ── Spring Attack / Shot on the Run tracking ──
    /// <summary>
    /// When using Spring Attack or Shot on the Run, stores the target that was attacked
    /// this turn. The attacked target does not get an AoO against the mover.
    /// Reset at end of turn.
    /// </summary>
    [System.NonSerialized] public CharacterController SpringAttackTarget;

    /// <summary>Whether this character is currently executing a Spring Attack / Shot on the Run move.</summary>
    public bool IsUsingSpringAttackMovement;

    /// <summary>
    /// Optional attack-name filter for Improved Grab triggers (e.g., "Bite", "Claw"). Several attacks are separated by a
    /// comma (the tiger's "claw or bite", MM p.281: "Claw,Bite"). If empty, Improved Grab defaults to claw-based triggers.
    /// Read through <see cref="IsImprovedGrabTriggerAttackName"/>.
    /// </summary>
    public string ImprovedGrabTriggerAttackName;

    /// <summary>
    /// True when a hit with the attack named <paramref name="attackName"/> triggers this creature's Improved Grab (MM
    /// p.310: the attack its entry names): the name contains one of the comma-separated <see cref="ImprovedGrabTriggerAttackName"/>
    /// entries ("claw" when none), ignoring case. The one test of the PC and NPC grab paths and the AI's attack choice.
    /// </summary>
    public bool IsImprovedGrabTriggerAttackName(string attackName)
    {
        if (string.IsNullOrWhiteSpace(attackName))
            return false;

        string triggers = string.IsNullOrWhiteSpace(ImprovedGrabTriggerAttackName) ? "claw" : ImprovedGrabTriggerAttackName;
        string[] names = triggers.Split(',', '|');
        for (int i = 0; i < names.Length; i++)
        {
            string trigger = names[i].Trim();
            if (trigger.Length > 0 && attackName.IndexOf(trigger, System.StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }

        return false;
    }

    /// <summary>
    /// The largest size Improved Grab can seize when the creature's MM entry names one (for example the choker's
    /// "Large or smaller opponent", the behir's "any size"). Null applies the MM p.310 default: at least one size
    /// category smaller than the creature's current size. Read through CharacterController.GetImprovedGrabMaxTargetSizeIndex;
    /// callers test a target with CharacterController.CanImprovedGrabTargetBySize. A relative MM clause is stored at the
    /// stat-block size (CMB-143).
    /// </summary>
    public global::SizeCategory? ImprovedGrabMaxTargetSize;

    /// <summary>Monster special: can make a full natural attack sequence at the end of a charge.</summary>
    public bool HasPounce;

    /// <summary>Monster special: extra hind-claw attacks against grappled prey.</summary>
    public bool HasRake;

    /// <summary>The scent ability (MM p.314) from any source (SenseRules.Of).</summary>
    public bool HasScent => SenseRules.Of(this).ScentFeet > 0;

    /// <summary>Optional natural attack profile used for rake attacks while grappling.</summary>
    public NaturalAttackDefinition RakeAttack;

    /// <summary>
    /// Innate natural-weapon profiles used when no manufactured weapon is equipped
    /// (e.g., wolf bite, wight slam, claw).
    /// </summary>
    public List<NaturalAttackDefinition> NaturalAttacks = new List<NaturalAttackDefinition>();

    /// <summary>Creature type tags for this character (e.g., "Goblinoid", "Orc"). Used for racial attack bonuses.</summary>
    public List<string> CreatureTags = new List<string>();

    /// <summary>True when <see cref="CreatureTags"/> holds <paramref name="tag"/> (case-insensitive, trimmed).</summary>
    public bool HasCreatureTag(string tag)
    {
        if (CreatureTags == null || string.IsNullOrWhiteSpace(tag))
            return false;
        for (int i = 0; i < CreatureTags.Count; i++)
        {
            string t = CreatureTags[i];
            if (t != null && string.Equals(t.Trim(), tag, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>Creature tag: the creature is never caught flat-footed (minotaur, natural cunning, MM p.189).</summary>
    public const string NeverFlatFootedTag = "NeverFlatFooted";

    /// <summary>Creature tag: formian hive mind (MM p.108): if one formian in a group is not flat-footed, none are.</summary>
    public const string HiveMindTag = "HiveMind";

    /// <summary>
    /// Creature tag: a swarm's hive mind (the hellwasp swarm, MM p.238), which with an Intelligence score lets
    /// mind-affecting effects that target creatures affect the swarm (MM p.316; SwarmRules.HasIntelligenceAndHiveMind). Not
    /// <see cref="HiveMindTag"/>: the hellwasps' hive mind does not share the formians' awareness rule.
    /// </summary>
    public const string SwarmHiveMindTag = "SwarmHiveMind";

    /// <summary>
    /// Creature tag: it does not speak, though it is clever enough to understand a language. Its MM entry says so, or names no
    /// language and its Intelligence gives no bonus: a creature speaks the languages of its description and one for each point of
    /// the bonus (MM p.7). It calls nothing out (CallRules); what others say it understands.
    /// </summary>
    public const string NoSpeechTag = "NoSpeech";

    /// <summary>Never flat-footed (<see cref="NeverFlatFootedTag"/>): skipped by ConditionService.ApplyCombatStartFlatFooted (CMB-028).</summary>
    public bool IsNeverFlatFooted => HasCreatureTag(NeverFlatFootedTag);

    /// <summary>
    /// Creature tag: the creature completely fills the squares it occupies (the gelatinous cube, to a height of 15 ft.; PHB
    /// p.148, Designated Exceptions, MM p.201): it cannot be moved past, even with the Tumble skill (TumbleRules.CannotBeTumbledThrough).
    /// </summary>
    public const string FillsSpaceTag = "FillsSpace";

    /// <summary>Fills its space (<see cref="FillsSpaceTag"/>, PHB p.148).</summary>
    public bool FillsItsSpace => HasCreatureTag(FillsSpaceTag);


    // ========== DAMAGE MITIGATION ==========
    /// <summary>Damage Reduction entries (e.g., DR 5/bludgeoning, DR 10/magic).</summary>
    public List<DamageReductionEntry> DamageReductions = new List<DamageReductionEntry>();

    /// <summary>Typed damage resistances (e.g., Resist Fire 10).</summary>
    public List<DamageResistanceEntry> DamageResistances = new List<DamageResistanceEntry>();

    /// <summary>Typed immunities (e.g., Immune Cold).</summary>
    public List<DamageType> DamageImmunities = new List<DamageType>();

    /// <summary>
    /// Trait/effect immunities (poison, disease, mind-affecting, etc.) separate from typed damage immunity.
    /// </summary>
    public CreatureImmunities Immunities = new CreatureImmunities();

    /// <summary>
    /// D&D 3.5e mindless trait (MM glossary): creature has no Intelligence score (shown as "—")
    /// and is immune to mind-affecting effects.
    /// </summary>
    public bool IsMindless;

    /// <summary>Zombie-style: can only take move OR standard each turn, never both (except charge). Persists across turns.</summary>
    public bool IsSingleActionsOnly;

    /// <summary>True when this creature uses D&D 3.5e swarm rules.</summary>
    public bool IsSwarm;

    /// <summary>Swarm rule payload (automatic damage/distraction/special on-hit riders).</summary>
    public SwarmTraits SwarmTraits = new SwarmTraits();

    /// <summary>Display-friendly intelligence string. No-score creatures show an em dash.</summary>
    public string IntelligenceDisplay => GetAbilityScoreDisplay(AbilityType.INT);

    /// <summary>Runtime state for Protection from Arrows (if currently active).</summary>
    [NonSerialized] public ProtectionFromArrowsEffectData ActiveProtectionFromArrowsEffect;

    /// <summary>Runtime state for Stoneskin (if currently active). PHB p.285.</summary>
    [NonSerialized] public StoneskinEffectData ActiveStoneskinEffect;

    /// <summary>Runtime state for Dimensional Anchor (if currently active). PHB p.221.
    /// Blocks all extradimensional travel. Use TeleportationBlocker.IsBlocked() to check.</summary>
    [NonSerialized] public DimensionalAnchorEffectData ActiveDimensionalAnchorEffect;

    /// <summary>Runtime Resist Energy effects (can hold different energy types simultaneously).</summary>
    [NonSerialized] public List<ResistEnergyEffectData> ActiveResistEnergyEffects = new List<ResistEnergyEffectData>();

    /// <summary>Runtime Protection from Energy effects (one per energy type, different types can coexist).</summary>
    [NonSerialized] public List<ProtectionFromEnergyEffectData> ActiveProtectionFromEnergyEffects = new List<ProtectionFromEnergyEffectData>();

    /// <summary>Owning character controller (bound by CharacterController.Init).</summary>
    [NonSerialized] public CharacterController OwnerCharacter;

    /// <summary>Spell Resistance (SR), if any. 0 means no SR.</summary>
    public int SpellResistance;

    // Template-derived metadata/actions (Celestial/Fiendish, etc.)
    public bool IsCelestialTemplate;
    public bool IsFiendishTemplate;
    public bool HasTemplateSmiteEvil;
    public bool HasTemplateSmiteGood;
    public bool TemplateSmiteUsed;

    /// <summary>Creature trait strings shown in sheet/tooltip UI (e.g., "Darkvision 60 ft", "Smite Evil 1/day").</summary>
    public List<string> SpecialAbilities = new List<string>();

    // ========== BASE ABILITY SCORES (before racial modifiers) ==========
    /// <summary>Base ability scores BEFORE racial modifiers are applied.</summary>
    public int BaseSTR, BaseDEX, BaseCON, BaseWIS, BaseINT, BaseCHA;

    // ========== CORE ABILITY SCORES (D&D 3.5, with racial modifiers applied) ==========
    public int STR; // Strength
    public int DEX; // Dexterity
    public int CON; // Constitution
    public int WIS; // Wisdom
    public int INT; // Intelligence
    public int CHA; // Charisma

    [SerializeField] private AbilityScoreDamage _abilityScoreDamage = new AbilityScoreDamage();
    public AbilityScoreDamage AbilityScoreDamage => _abilityScoreDamage ?? (_abilityScoreDamage = new AbilityScoreDamage());

    // ========== INHERENT BONUSES (from Wish spell, tomes, manuals) ==========
    // D&D 3.5e PHB p.302: +1 inherent bonus to ability score, stackable to +5 max
    // with multiple wishes. Inherent bonuses are permanent and don't stack with
    // themselves from the same source type (e.g., two Tomes of STR +2 don't stack).
    public int InherentSTR;
    public int InherentDEX;
    public int InherentCON;
    public int InherentWIS;
    public int InherentINT;
    public int InherentCHA;

    /// <summary>Get inherent bonus for a specific ability type.</summary>
    public int GetInherentBonus(AbilityType ability)
    {
        switch (ability)
        {
            case AbilityType.STR: return InherentSTR;
            case AbilityType.DEX: return InherentDEX;
            case AbilityType.CON: return InherentCON;
            case AbilityType.INT: return InherentINT;
            case AbilityType.WIS: return InherentWIS;
            case AbilityType.CHA: return InherentCHA;
            default: return 0;
        }
    }

    /// <summary>
    /// Grant an inherent bonus to an ability score (from Wish, tomes, manuals).
    /// Returns the new total inherent bonus, or -1 if already at max (+5).
    /// </summary>
    public int GrantInherentBonus(AbilityType ability, int amount = 1)
    {
        if (!HasAbilityScore(ability))
            return -1; // a nonability cannot be raised (MM p.312; CRE-044)
        int current = GetInherentBonus(ability);
        int newValue = Mathf.Min(5, current + amount);
        if (newValue <= current)
            return -1; // Already at max

        int delta = newValue - current;
        switch (ability)
        {
            case AbilityType.STR: InherentSTR = newValue; STR += delta; break;
            case AbilityType.DEX: InherentDEX = newValue; DEX += delta; break;
            case AbilityType.CON:
                InherentCON = newValue;
                CON += delta;
                // CON increase grants retroactive HP (1 HP per Hit Die per +1 CON mod; PHB p.9, CHR-071)
                int oldMod = GetAbilityModifier(CON - delta);
                int newMod = GetAbilityModifier(CON);
                int hpGain = (newMod - oldMod) * GetHitDice();
                if (hpGain > 0) { MaxHP += hpGain; CurrentHP += hpGain; }
                break;
            case AbilityType.INT: InherentINT = newValue; INT += delta; break;
            case AbilityType.WIS: InherentWIS = newValue; WIS += delta; break;
            case AbilityType.CHA: InherentCHA = newValue; CHA += delta; break;
        }

        Debug.Log($"[Wish] {CharacterName}: Inherent {ability} bonus now +{newValue} (was +{current}, delta +{delta})");
        return newValue;
    }

    // ========== EQUIPMENT / BONUSES ==========
    public int ArmorBonus;      // From worn armor (e.g., chain shirt = +4)
    public int ShieldBonus;     // From shield
    [SerializeField] private int _baseAttackBonus; // BAB from class/level (fighter gets level, rogue gets 3/4)
    public int? BaseAttackBonusOverride;

    public int BaseAttackBonus
    {
        get
        {
            if (TruthProbe.On) TruthProbe.Read(this, TruthKind.Attack);
            if (BaseAttackBonusOverride.HasValue)
                return BaseAttackBonusOverride.Value;

            EnsureMulticlassDataInitialized();

            if ((ClassLevels == null || ClassLevels.Count == 0) && RacialHitDice <= 0)
                return _baseAttackBonus;

            // Racial Hit Dice by the creature type (MM Table 4-1) plus every real class level (PHB Table 3-1): the same
            // sum for PCs and NPCs (MM p.290, PHB p.59; CRE-004). A stand-in class for racial HD is not a class level.
            int totalBab = ProgressionCalculator.CalculateRacialBAB(CreatureBABProgression, RacialHitDice);
            for (int i = 0; i < ClassLevels.Count; i++)
            {
                ClassLevelEntry classLevel = ClassLevels[i];
                if (classLevel == null || string.IsNullOrWhiteSpace(classLevel.ClassName) || IsRacialHitDiceStandInEntry(classLevel))
                    continue;

                // From the class definition (PHB Table 3-1; CHR-002), the same numbers CreatureClassEngine uses.
                totalBab += ClassProgression.GetClassBaseAttackBonus(classLevel.ClassName, Mathf.Max(1, classLevel.Level));
            }

            return Mathf.Max(0, totalBab);
        }
        set => _baseAttackBonus = value;
    }

    public int BaseDamageDice;  // Number of sides on weapon damage die (e.g., 8 for longsword d8)
    public int BaseDamageCount; // Number of damage dice (usually 1)
    public int BonusDamage;     // Extra flat damage (magic weapon, etc.)
    public int AttackRange;     // Square tiles for attack reach (1 = melee)
    /// <summary>
    /// The land speed in 5-ft squares: the race's for a PC, the MM entry's land speed for an NPC, 0 for a creature that has
    /// none (a lantern archon, a shadow; batch 16 step 2, GRID-027). A fly speed is <see cref="FlySpeedFeet"/>. Movement
    /// budgets read <see cref="EffectiveSpeedFeet"/>, which takes the mode the creature moves in (DC6).
    /// </summary>
    public int BaseSpeed;
    /// <summary>
    /// The fly speed in feet (0: none; MM p.312): the MM entry's for an NPC (<see cref="NPCDefinition.FlySpeedFeet"/>), a
    /// wild shape or Alter Self form's (AerialMovementRules.FormFlySpeedFeet). Batch 16 step 2, GRID-027.
    /// </summary>
    public int FlySpeedFeet;
    /// <summary>The fly speed's maneuverability (MM p.312; <see cref="FlyManeuverability.None"/> without a fly speed).</summary>
    public FlyManeuverability FlyManeuverability;
    /// <summary>
    /// True while a fly spell is on this creature (PHB p.232; batch 16 step 6): its own fly speed of 60 ft. (40 ft. in
    /// medium or heavy armor or under a medium or heavy load) with good maneuverability, beside the creature's own
    /// <see cref="FlySpeedFeet"/> (AerialMovementRules.FlySpellSpeedFeet). Written only by StatusEffectManager when the
    /// spell's tracked effect is applied and removed; the stats of a new creature start without it.
    /// </summary>
    public bool FlySpellActive;
    /// <summary>
    /// Enhancement bonus to land speed in feet from effects (<see cref="Bonuses"/>): Longstrider, Expeditious Retreat,
    /// Haste. Enhancement bonuses do not stack, so the best applies (PHB p.171).
    /// </summary>
    public int LandSpeedEnhancementBonusFeet => Bonuses.Total(BonusTarget.LandSpeedFeet);

    /// <summary>
    /// The land speed enhancement bonus that applies: effects (<see cref="LandSpeedEnhancementBonusFeet"/>), an item's
    /// (<see cref="WondrousSpeedBonus"/>, boots of striding and springing, DMG p.250) and the monk's fast movement (an
    /// enhancement bonus to her speed, PHB p.41) together, the best enhancement only (PHB p.171): Longstrider's +10 and
    /// the boots' +10 give +10, and a monk under Haste gets +30, not +40. The barbarian's fast movement has no type
    /// (PHB p.25) and is added outside (<see cref="EffectiveSpeedFeet"/>).
    /// </summary>
    public int LandSpeedEnhancementWithItemsFeet
    {
        get
        {
            // The effects' stacked total with their best enhancement bonus replaced by the best of it, the boots' and the
            // monk's (all enhancement bonuses: only the highest applies). Read through the ledger's cached totals, since
            // movement and AI loops read the speed often.
            int effectsTotal = Bonuses.Total(BonusTarget.LandSpeedFeet);
            int effectsBestEnhancement = Bonuses.BestOfType(BonusTarget.LandSpeedFeet, BonusType.Enhancement);
            int bestEnhancement = Mathf.Max(effectsBestEnhancement, Mathf.Max(0, WondrousSpeedBonus), MonkFastMovementBonusFeet);
            return effectsTotal - effectsBestEnhancement + bestEnhancement;
        }
    }
    public int MagicVestmentACBonus;             // Enhancement bonus to armor from Magic Vestment (PHB p.251)
    public int CritThreatMin;   // Minimum natural d20 roll for crit threat (from equipped weapon, default 20)
    public int CritMultiplier;  // Crit damage multiplier (from equipped weapon, default 2)

    // ========== ARMOR & ENCUMBRANCE PROPERTIES (D&D 3.5) ==========
    public int MaxDexBonus;                // Effective Max DEX bonus to AC after armor + encumbrance limits (-1 = no limit)
    public int EquipmentMaxDexBonus = -1;  // Armor-derived Max DEX cap only (-1 = no limit)
    public int EncumbranceMaxDexBonus = -1;// Encumbrance-derived Max DEX cap only (-1 = no limit)

    public int ArmorCheckPenalty;          // Effective ACP after most-restrictive armor/shield vs encumbrance
    public int EquipmentArmorCheckPenalty; // Armor+shield ACP only (stored positive)
    public int EncumbranceCheckPenalty;    // Encumbrance ACP only (stored positive)

    public int ArcaneSpellFailure;         // Total arcane spell failure % (armor + shield)

    public float TotalCarriedWeightLbs;    // Combined weight of equipped + inventory items
    public float MaxCarryWeightLbs;        // Heavy load threshold from STR carrying capacity table
    public EncumbranceLevel CurrentEncumbrance = EncumbranceLevel.Light;


    // Runtime references to currently equipped items (set by Inventory.RecalculateStats)
    public ItemData EquippedArmorItem;
    public ItemData EquippedShieldItem;
    public ItemData EquippedMainWeaponItem;
    // ========== DERIVED STATS (calculated) ==========

    /// <summary>D&D 3.5 modifier: (score - 10) / 2, rounded down.</summary>
    public static int GetModifier(int abilityScore)
    {
        if (abilityScore == NO_SCORE)
            return 0;

        return Mathf.FloorToInt((abilityScore - 10) / 2f);
    }

    public static string GetAbilityScoreDisplay(int abilityScore)
    {
        return abilityScore == NO_SCORE ? "—" : abilityScore.ToString();
    }

    public static int GetAbilityModifier(int abilityScore)
    {
        return abilityScore == NO_SCORE ? 0 : GetModifier(abilityScore);
    }

    private static readonly int[] HeavyLoadByStrength =
    {
        0,    // STR 0 (invalid)
        10,   // STR 1
        20,   // STR 2
        30,   // STR 3
        40,   // STR 4
        50,   // STR 5
        60,   // STR 6
        70,   // STR 7
        80,   // STR 8
        90,   // STR 9
        100,  // STR 10
        115,  // STR 11
        130,  // STR 12
        150,  // STR 13
        175,  // STR 14
        200,  // STR 15
        230,  // STR 16
        260,  // STR 17
        300,  // STR 18
        350,  // STR 19
        400,  // STR 20
        466,  // STR 21
        533,  // STR 22
        600,  // STR 23
        700,  // STR 24
        800,  // STR 25
        933,  // STR 26
        1066, // STR 27
        1200, // STR 28
        1400  // STR 29
    };

    public static float GetHeavyLoadForStrength(int strength)
    {
        if (strength <= 0)
            return 0f;

        if (strength < HeavyLoadByStrength.Length)
            return HeavyLoadByStrength[strength];

        int reductionSteps = 0;
        int normalized = strength;
        while (normalized > 29)
        {
            normalized -= 10;
            reductionSteps++;
        }

        float baseHeavyLoad = HeavyLoadByStrength[Mathf.Max(1, normalized)];
        return baseHeavyLoad * Mathf.Pow(4f, reductionSteps);
    }

    public static EncumbranceLevel GetEncumbranceLevel(float carriedWeightLbs, float maxCarryWeightLbs)
    {
        if (maxCarryWeightLbs <= 0f)
            return carriedWeightLbs > 0f ? EncumbranceLevel.Overloaded : EncumbranceLevel.Light;

        if (carriedWeightLbs > maxCarryWeightLbs)
            return EncumbranceLevel.Overloaded;

        float lightMax = maxCarryWeightLbs / 3f;
        float mediumMax = (maxCarryWeightLbs * 2f) / 3f;

        if (carriedWeightLbs <= lightMax)
            return EncumbranceLevel.Light;
        if (carriedWeightLbs <= mediumMax)
            return EncumbranceLevel.Medium;
        return EncumbranceLevel.Heavy;
    }

    public static int GetEncumbranceDexCap(EncumbranceLevel level)
    {
        switch (level)
        {
            case EncumbranceLevel.Medium: return 3;
            case EncumbranceLevel.Heavy:
            case EncumbranceLevel.Overloaded:
                return 1;
            default:
                return -1;
        }
    }

    public static int GetEncumbranceCheckPenalty(EncumbranceLevel level)
    {
        switch (level)
        {
            case EncumbranceLevel.Medium: return 3;
            case EncumbranceLevel.Heavy:
            case EncumbranceLevel.Overloaded:
                return 6;
            default:
                return 0;
        }
    }

    /// <summary>
    /// True when the worn armor is medium or heavy for movement (PHB p.123 Table 7-6: those armors reduce speed; mithral
    /// counts one category lighter, DMG p.284, <see cref="MaterialProperties.GetEffectiveArmorCategory"/>, as for
    /// <see cref="BarbarianFastMovementBonus"/>). Light armor, a robe and no armor do not slow (ITM-010).
    /// </summary>
    public bool ArmorReducesSpeed
    {
        get
        {
            if (EquippedArmorItem == null || !EquippedArmorItem.IsArmor)
                return false;
            ArmorCategory cat = MaterialProperties.GetEffectiveArmorCategory(EquippedArmorItem);
            return cat == ArmorCategory.Medium || cat == ArmorCategory.Heavy;
        }
    }

    /// <summary>
    /// True when medium or heavy armor (<see cref="ArmorReducesSpeed"/>) or a medium or heavy load slows this creature
    /// (PHB p.123, p.162). The worse of armor and load applies and the two do not stack (PHB p.162: "use the worse
    /// figure"), and both give the same reduced speed, so one test covers both. A dwarf moves at its speed in any armor
    /// and under any load (PHB p.14, <see cref="SpeedNotReducedByArmor"/>).
    /// </summary>
    public bool SpeedReducedByArmorOrLoad
    {
        get
        {
            if (SpeedNotReducedByArmor)
                return false;
            return ArmorReducesSpeed
                || CurrentEncumbrance == EncumbranceLevel.Medium
                || CurrentEncumbrance == EncumbranceLevel.Heavy;
        }
    }

    /// <summary>
    /// The speed in medium or heavy armor or under a medium or heavy load (PHB p.123 Table 7-6, p.162 Table 9-2): 30 ft
    /// becomes 20 ft and 20 ft becomes 15 ft. PHB p.131 (barding) gives 40 ft to 30 ft, 50 ft to 35 ft and 60 ft to 40 ft.
    /// This takes two thirds of the speed rounded up to the next 5 ft, which gives all of those rows and the MM's armored
    /// speeds (40 to 30: ogre, hill and stone giants; 50 to 35: athach MM p.21, storm giant, zelekhut MM p.160, whose fly
    /// 60 goes to 40; 60 to 40: titan). The one MM exception is the ogre barbarian (MM p.199, 40 ft in hide from 50 ft),
    /// which adds fast movement after the armor reduction against PHB p.25; this code follows PHB p.25 and gives it 35 ft.
    /// Speeds outside those tables (such as 15 ft to 10 ft) are the delegated RAW reading 2026-10-29
    /// (RULES_COVERAGE.md 4.1; ITM-010). Never below 5 ft for a creature that can move.
    /// </summary>
    public static int ReducedSpeedFeet(int speedFeet)
    {
        if (speedFeet <= 0)
            return 0;
        // ceil(2s/3 / 5) * 5 in integers: ceil(2s/15) * 5.
        int reduced = ((speedFeet * 2 + 14) / 15) * 5;
        return Mathf.Max(5, reduced);
    }

    public static int CombineMostRestrictiveMaxDex(int firstCap, int secondCap)
    {
        if (firstCap < 0) return secondCap;
        if (secondCap < 0) return firstCap;
        return Mathf.Min(firstCap, secondCap);
    }

    public string EncumbranceLabel => CurrentEncumbrance.ToString();

    public string EncumbranceSummary
    {
        get
        {
            string carried = TotalCarriedWeightLbs == Mathf.Floor(TotalCarriedWeightLbs)
                ? $"{TotalCarriedWeightLbs:0}"
                : $"{TotalCarriedWeightLbs:0.##}";
            string max = MaxCarryWeightLbs == Mathf.Floor(MaxCarryWeightLbs)
                ? $"{MaxCarryWeightLbs:0}"
                : $"{MaxCarryWeightLbs:0.##}";
            return $"{EncumbranceLabel} ({carried}/{max} lbs)";
        }
    }

    public int GetBaseAbilityScore(AbilityType ability)
    {
        switch (ability)
        {
            case AbilityType.STR: return STR;
            case AbilityType.DEX: return DEX;
            case AbilityType.CON: return CON;
            case AbilityType.INT: return INT;
            case AbilityType.WIS: return WIS;
            case AbilityType.CHA: return CHA;
            default: return NO_SCORE;
        }
    }

    public bool HasAbilityScore(AbilityType ability)
    {
        return GetBaseAbilityScore(ability) != NO_SCORE;
    }

    public bool HasStrength() => HasAbilityScore(AbilityType.STR);
    public bool HasDexterity() => HasAbilityScore(AbilityType.DEX);
    public bool HasConstitution() => HasAbilityScore(AbilityType.CON);
    public bool HasIntelligence() => HasAbilityScore(AbilityType.INT);
    public bool HasWisdom() => HasAbilityScore(AbilityType.WIS);
    public bool HasCharisma() => HasAbilityScore(AbilityType.CHA);

    public int GetEffectiveAbilityScore(AbilityType ability)
    {
        int baseScore = GetBaseAbilityScore(ability);
        if (baseScore == NO_SCORE)
            return NO_SCORE;

        return Cursed(ability, ScoreAfterLoss(ability));
    }

    /// <summary>The score with ability damage and drain, never below 0, before the penalty of a curse.</summary>
    private int ScoreAfterLoss(AbilityType ability)
        => Mathf.Max(0, GetBaseAbilityScore(ability) - AbilityScoreDamage.GetTotalPenalty(ability));

    [NonSerialized] private int[] _cursePenalty;

    /// <summary>
    /// What a curse takes from an ability score (Bestow Curse's -6, PHB p.203), as a positive number. It is a penalty, no ability
    /// damage or drain (DMG p.290): nothing heals or restores it, and it ends with the curse. <see cref="CurseTracker"/>
    /// writes it from the curses it holds, and nobody else (CRE-291).
    /// </summary>
    public int GetCursePenalty(AbilityType ability)
        => _cursePenalty != null && ability > AbilityType.None && (int)ability < _cursePenalty.Length ? _cursePenalty[(int)ability] : 0;

    internal void SetCursePenalty(AbilityType ability, int penalty)
    {
        _cursePenalty ??= new int[7];
        if (ability > AbilityType.None && (int)ability < _cursePenalty.Length)
            _cursePenalty[(int)ability] = Mathf.Max(0, penalty);
    }

    /// <summary>
    /// <paramref name="score"/> under the curse on <paramref name="ability"/>: never below 1 through the curse (PHB p.203). A
    /// score that ability damage and drain alone bring to 0 stays 0 (delegated RAW reading, RULES_COVERAGE 4.1).
    /// </summary>
    private int Cursed(AbilityType ability, int score) => score <= 1 ? score : Mathf.Max(1, score - GetCursePenalty(ability));

    public bool IsAbilityReducedToZero(AbilityType ability)
    {
        return HasAbilityScore(ability) && GetEffectiveAbilityScore(ability) == 0;
    }

    public bool IsHelplessFromAbilityScore()
    {
        return IsAbilityReducedToZero(AbilityType.STR)
            || IsAbilityReducedToZero(AbilityType.DEX)
            || IsAbilityReducedToZero(AbilityType.INT)
            || IsAbilityReducedToZero(AbilityType.WIS)
            || IsAbilityReducedToZero(AbilityType.CHA);
    }

    /// <summary>
    /// Whether some score would be 0 without any ability damage: drain took it, which no time gives back, while damage heals by
    /// itself (PHB p.146, DMG p.289).
    /// </summary>
    public bool HasScoreDrainedToZero()
    {
        for (AbilityType ability = AbilityType.STR; ability <= AbilityType.CHA; ability++)
            if (HasAbilityScore(ability) && GetBaseAbilityScore(ability) <= GetAbilityDrain(ability))
                return true;
        return false;
    }

    public bool IsComatoseFromAbilityScore()
    {
        return IsAbilityReducedToZero(AbilityType.INT)
            || IsAbilityReducedToZero(AbilityType.WIS)
            || IsAbilityReducedToZero(AbilityType.CHA);
    }

    public string GetAbilityScoreDisplay(AbilityType ability)
    {
        int score = GetEffectiveAbilityScore(ability);
        if (score == NO_SCORE)
            return "—";

        if (score == 0)
            return "0*";

        return score.ToString();
    }

    public string GetAbilityModifierDisplay(AbilityType ability)
    {
        if (!HasAbilityScore(ability))
            return "—";

        return FormatMod(GetAbilityModifier(GetEffectiveAbilityScore(ability)));
    }

    public int GetAbilityDamage(AbilityType ability)
    {
        return AbilityScoreDamage.GetDamage(ability);
    }

    public int GetAbilityDrain(AbilityType ability)
    {
        return AbilityScoreDamage.GetDrain(ability);
    }

    public string GetAbilityScoreCurrentOverBaseDisplay(AbilityType ability)
    {
        if (!HasAbilityScore(ability))
            return "—";

        int baseScore = GetBaseAbilityScore(ability);
        int currentScore = GetEffectiveAbilityScore(ability);
        string currentDisplay = currentScore == 0 ? "0*" : currentScore.ToString();
        return $"{currentDisplay}/{baseScore}";
    }

    // EffectiveXXXScore: base score - ability damage/drain + the enhancement bonus of an item (and, for STR, the
    // Strength domain's feat of strength) beyond the spell enhancement bonus already in the score field, all that under a
    // curse's penalty, whose minimum of 1 is that of the whole score.
    private int EffectiveScore(AbilityType ability, int otherEnhancement)
        => HasAbilityScore(ability) ? Cursed(ability, ScoreAfterLoss(ability) + EnhancementBeyondSpells(ability, otherEnhancement)) : NO_SCORE;

    public int EffectiveSTRScore => EffectiveScore(AbilityType.STR, Mathf.Max(WondrousEnhancementSTR, TemporarySTRBonus));
    public int EffectiveDEXScore => EffectiveScore(AbilityType.DEX, WondrousEnhancementDEX);
    public int EffectiveCONScore => EffectiveScore(AbilityType.CON, WondrousEnhancementCON);
    public int EffectiveINTScore => EffectiveScore(AbilityType.INT, WondrousEnhancementINT);
    public int EffectiveWISScore => EffectiveScore(AbilityType.WIS, WondrousEnhancementWIS);
    public int EffectiveCHAScore => EffectiveScore(AbilityType.CHA, WondrousEnhancementCHA);

    /// <summary>
    /// The part of an item's (or the Strength domain's) enhancement bonus to <paramref name="ability"/> above the best
    /// spell enhancement bonus to it, which StatusEffectManager already put in the score field from <see cref="Bonuses"/>.
    /// Enhancement bonuses to one ability score do not stack: a belt of giant Strength and bull's strength give the
    /// better one only (PHB p.172; glossary "enhancement bonus" p.308; CHR-010). The domain power is an enhancement
    /// bonus too (PHB p.188, Strength domain; CHR-065).
    /// </summary>
    private int EnhancementBeyondSpells(AbilityType ability, int otherEnhancement)
    {
        if (otherEnhancement <= 0)
            return 0;
        int spellEnhancement = Bonuses.BestOfType(AbilityBonusTarget(ability), BonusType.Enhancement);
        return Mathf.Max(0, otherEnhancement - spellEnhancement);
    }

    [NonSerialized] private int[] _abilityBonusesApplied;

    /// <summary>
    /// Puts the change in the stacked <see cref="Bonuses"/> total for <paramref name="ability"/> into its score field
    /// (STR..CHA), so every reader of the field sees the spell bonuses that count by the PHB stacking rules: bull's
    /// strength and another enhancement bonus to Strength give the better one, enlarge person's size bonus adds to
    /// them. Returns the change made to the field. StatusEffectManager calls it whenever an effect with an ability bonus
    /// begins or ends. A creature without the score (<see cref="NO_SCORE"/>) gets nothing: a bonus or penalty to a
    /// nonability does nothing (MM p.312 "Nonabilities"; CRE-044), and its field stays NO_SCORE.
    /// </summary>
    public int SyncAbilityScoreWithBonuses(AbilityType ability)
    {
        _abilityBonusesApplied ??= new int[7];
        int index = (int)ability;
        if (index <= 0 || index >= _abilityBonusesApplied.Length)
            return 0;
        if (!HasAbilityScore(ability))
            return 0;
        int total = Bonuses.Total(AbilityBonusTarget(ability));
        int delta = total - _abilityBonusesApplied[index];
        if (delta == 0)
            return 0;
        _abilityBonusesApplied[index] = total;
        switch (ability)
        {
            case AbilityType.STR: STR += delta; break;
            case AbilityType.DEX: DEX += delta; break;
            case AbilityType.CON: CON += delta; break;
            case AbilityType.INT: INT += delta; break;
            case AbilityType.WIS: WIS += delta; break;
            case AbilityType.CHA: CHA += delta; break;
        }
        return delta;
    }

    /// <summary>
    /// The score field of <paramref name="ability"/> without the temporary bonuses in it: the ledger bonuses
    /// <see cref="SyncAbilityScoreWithBonuses"/> put there (spells, items), the barbarian's rage (<see cref="ActivateRage"/>
    /// adds it to Str and Con directly) and Death Knell's +2 Strength (EffectService adds it directly). What remains is the
    /// creature's own score (race, increases, inherent bonuses). A wild shape replaces this part with the form's score and
    /// leaves the temporary bonuses on top, so their later end lowers the form's score by exactly what they added
    /// (WildShapeRules; PHB p.263). Other direct writers (the rage spell's GameManager.ApplyStatBuff, StatusEffectManager.ApplyStatBonus, armor of
    /// rage) still count as the creature's own score (CHR-020).
    /// </summary>
    public int NaturalAbilityScore(AbilityType ability)
    {
        if (!HasAbilityScore(ability))
            return NO_SCORE; // a nonability has no temporary bonuses in its field (CRE-044)
        int index = (int)ability;
        int applied = _abilityBonusesApplied != null && index > 0 && index < _abilityBonusesApplied.Length ? _abilityBonusesApplied[index] : 0;
        if (IsRaging && (ability == AbilityType.STR || ability == AbilityType.CON))
            applied += RageAbilityBonus;
        if (DeathKnellActive && ability == AbilityType.STR)
            applied += DeathKnellStrBonus;
        switch (ability)
        {
            case AbilityType.STR: return STR - applied;
            case AbilityType.DEX: return DEX - applied;
            case AbilityType.CON: return CON - applied;
            case AbilityType.INT: return INT - applied;
            case AbilityType.WIS: return WIS - applied;
            case AbilityType.CHA: return CHA - applied;
            default: return 0;
        }
    }

    /// <summary>
    /// <see cref="NaturalAbilityScore"/> of the creature's own body: in a wild shape the score the druid has without it. This is the
    /// score a level's increase raises (PHB p.58).
    /// </summary>
    public int OwnAbilityScore(AbilityType ability)
    {
        int score = NaturalAbilityScore(ability);
        if (score == NO_SCORE || ActiveWildShape == null)
            return score;
        switch (ability)
        {
            case AbilityType.STR: return score - ActiveWildShape.StrengthDelta;
            case AbilityType.DEX: return score - ActiveWildShape.DexterityDelta;
            case AbilityType.CON: return score - ActiveWildShape.ConstitutionDelta;
            default: return score;
        }
    }

    /// <summary>
    /// The creature's score with its lasting changes only: race, increases, inherent bonuses, drain and a curse, which is
    /// permanent too (PHB p.203), without ability damage, the enhancement bonus of a spell or an item and the form of a wild shape.
    /// A level's skill points count by this Intelligence and its hit points by this Constitution (PHB p.58; CHR-133, CHR-195, ITM-401). <see cref="BaseINT"/> and its like are no substitute: they hold
    /// neither the race nor an inherent bonus.
    /// </summary>
    public int LastingAbilityScore(AbilityType ability)
    {
        int score = OwnAbilityScore(ability);
        return score == NO_SCORE ? NO_SCORE : Cursed(ability, Mathf.Max(0, score - AbilityScoreDamage.GetDrain(ability)));
    }

    /// <summary>The <see cref="BonusTarget"/> of an ability score (Strength for STR, ...).</summary>
    public static BonusTarget AbilityBonusTarget(AbilityType ability)
    {
        switch (ability)
        {
            case AbilityType.DEX: return BonusTarget.Dexterity;
            case AbilityType.CON: return BonusTarget.Constitution;
            case AbilityType.INT: return BonusTarget.Intelligence;
            case AbilityType.WIS: return BonusTarget.Wisdom;
            case AbilityType.CHA: return BonusTarget.Charisma;
            default: return BonusTarget.Strength;
        }
    }

    public int EffectiveStrengthScore => !HasStrength() ? NO_SCORE : Mathf.Max(1, EffectiveSTRScore - StrengthConditionPenalty - EnfeeblementStrengthPenalty);

    /// <summary>
    /// The Dexterity score, after fatigue, exhaustion and entanglement; 0 while the creature is helpless (a helpless-like
    /// condition: helpless, paralyzed, asleep, unconscious, dying, stable, petrified): a helpless defender's Dexterity is
    /// treated as 0, a -5 modifier, for its AC and its Reflex saves alike (PHB p.151 Table 8-6 note 4, p.153; DMG p.301;
    /// CMB-233). A creature with no Dexterity score keeps none (MM p.312). Delegated RAW reading 2026-12-19
    /// (docs/systems/RULES_COVERAGE.md 4.1): the score is 0 for every use of the Dexterity modifier, not only AC and Reflex.
    /// </summary>
    public int EffectiveDexterityScore => !HasDexterity() ? NO_SCORE
        : (HasHelplessLikeCondition ? 0 : Mathf.Max(0, EffectiveDEXScore - DexterityConditionPenalty));

    /// <summary>True while one of the active conditions is helpless-like (<see cref="ConditionRules.IsHelplessLike"/>).</summary>
    public bool HasHelplessLikeCondition
    {
        get
        {
            if (ActiveConditions == null)
                return false;
            for (int i = 0; i < ActiveConditions.Count; i++)
            {
                StatusEffect active = ActiveConditions[i];
                if (active != null && ConditionRules.IsHelplessLike(active.Type))
                    return true;
            }
            return false;
        }
    }

    /// <summary>
    /// True while the creature is paralyzed: its Strength score counts as 0 (DMG p.301), so every Strength modifier it
    /// adds is -5 (<see cref="STRMod"/>): its grapple checks and its opposed checks against a trip, disarm, sunder, bull
    /// rush or overrun (CMB-233). Delegated RAW reading 2026-12-19 (docs/systems/RULES_COVERAGE.md 4.1): the score itself
    /// (<see cref="EffectiveStrengthScore"/>) keeps its value for carrying capacity, which a creature that cannot move
    /// never uses, so its load is not recomputed when the paralysis starts and ends. A creature with no Strength score
    /// keeps none (MM p.312).
    /// </summary>
    public bool StrengthTreatedAsZeroByParalysis => HasStrength() && HasNormalizedCondition(CombatConditionType.Paralyzed);

    public int STRMod => StrengthTreatedAsZeroByParalysis ? GetAbilityModifier(0) : GetAbilityModifier(EffectiveStrengthScore);
    public int DEXMod => GetAbilityModifier(EffectiveDexterityScore);

    /// <summary>
    /// The Dexterity modifier without the helpless override of <see cref="EffectiveDexterityScore"/> (fatigue, exhaustion
    /// and entanglement still count). Read only by values cached past the helpless condition's end, such as the Combat
    /// Reflexes cap set at the start of the creature's turn (<see cref="FeatManager.GetMaxAoOPerRound"/>, PHB p.92): a
    /// creature asleep or held at its turn start that wakes before its next turn keeps its 1 + Dex attacks of opportunity.
    /// While it is helpless it makes none anyway (PreventsAoO).
    /// </summary>
    public int DEXModIgnoringHelpless => GetAbilityModifier(!HasDexterity() ? NO_SCORE
        : Mathf.Max(0, EffectiveDEXScore - DexterityConditionPenalty));

    public int CONMod => GetAbilityModifier(EffectiveCONScore);
    public int WISMod => GetAbilityModifier(EffectiveWISScore);
    public int INTMod => GetAbilityModifier(EffectiveINTScore);
    public int CHAMod => GetAbilityModifier(EffectiveCHAScore);

    /// <summary>
    /// The ability modifier a melee attack roll adds when no finesse applies: Strength, or Dexterity for a creature with
    /// no Strength score (MM p.312 "Nonabilities": it applies its Dexterity modifier to its base attack bonus; MM p.311:
    /// an incorporeal creature, which has none, adds Dexterity to its melee attacks; CRE-044). Damage adds no Strength
    /// for it: a nonability's modifier is +0 (<see cref="STRMod"/>).
    /// </summary>
    public int MeleeAttackAbilityModifier => HasStrength() ? STRMod : DEXMod;

    /// <summary>The label of <see cref="MeleeAttackAbilityModifier"/>: "STR", or "DEX(no Str)".</summary>
    public string MeleeAttackAbilityName => HasStrength() ? "STR" : "DEX(no Str)";

    /// <summary>Max HP = Base hit die HP + (CON modifier × level).</summary>
    public int MaxHP { get; private set; }

    /// <summary>Adjust MaxHP by a delta amount. Used by external systems (e.g., Augment Summoning, rage armor).</summary>
    public void AdjustMaxHP(int delta) { MaxHP += delta; }

    /// <summary>Most recent HP gained during level-up (used by UI summary).</summary>
    public int LastLevelUpHPGain { get; private set; }

    /// <summary>Max HP before the most recent level-up.</summary>
    public int LastLevelUpOldMaxHP { get; private set; }

    /// <summary>Max HP after the most recent level-up.</summary>
    public int LastLevelUpNewMaxHP { get; private set; }

    /// <summary>Current HP (can be negative under D&D 3.5e dying rules).</summary>
    private int _currentHP;
    public int CurrentHP
    {
        get
        {
            if (TruthProbe.On) TruthProbe.Read(this, TruthKind.HitPoints);
            return _currentHP;
        }
        set
        {
            if (_currentHP == value)
                return;

            int old = _currentHP;
            _currentHP = value;
            CurrentHPChanged?.Invoke(old, _currentHP);
        }
    }

    /// <summary>
    /// Tracked nonlethal damage total.
    /// D&D 3.5: if nonlethal damage equals current HP, creature is staggered;
    /// if it exceeds current HP, creature falls unconscious.
    /// </summary>
    private int _nonlethalDamage;
    public int NonlethalDamage
    {
        get => _nonlethalDamage;
        private set
        {
            int clamped = Mathf.Max(0, value);
            if (_nonlethalDamage == clamped)
                return;

            int old = _nonlethalDamage;
            _nonlethalDamage = clamped;
            NonlethalDamageChanged?.Invoke(old, _nonlethalDamage);
        }
    }

    /// <summary>
    /// How a creature below 0 hit points came through (PHB p.146; <see cref="RecoveryRules"/>): first aid or healing magic made it
    /// stable, else it did so alone; and, for one that did so alone, whether it has begun to heal by itself. Both are false again
    /// when it is dying anew, well or dead (CharacterController.OnHPStateChanged) and in ResetForNewCreature.
    /// </summary>
    public bool StabilizedWithHelp, NaturalHealingStarted;

    /// <summary>
    /// Fired whenever CurrentHP changes.
    /// Args: oldHP, newHP.
    /// </summary>
    public event System.Action<int, int> CurrentHPChanged;

    /// <summary>
    /// Fired whenever nonlethal damage changes.
    /// Args: oldNonlethal, newNonlethal.
    /// </summary>
    public event System.Action<int, int> NonlethalDamageChanged;

    /// <summary>
    /// Size modifier to AC and attack rolls from effective current size.
    /// </summary>
    public int SizeModifier => CurrentSizeCategory.GetAttackAndAcModifier();

    /// <summary>Natural reach in feet from effective current size category.</summary>
    public int NaturalReachFeet => CurrentSizeCategory.GetNaturalReachFeet(IsTallCreature);

    /// <summary>Natural reach in squares from effective current size category.</summary>
    public int NaturalReachSquares => CurrentSizeCategory.GetNaturalReachSquares(IsTallCreature);

    /// <summary>Simplified occupied footprint in squares (for UI/future multi-tile support).</summary>
    public int SpaceSquares => CurrentSizeCategory.GetSpaceSquares();

    /// <summary>
    /// AC = 10 + effective DEX modifier (capped by armor's Max Dex Bonus) + armor bonus + shield bonus + size modifier.
    /// D&D 3.5: MaxDexBonus of -1 means no limit; 0+ caps the DEX bonus to AC.
    /// Size bonus: Small +1, Medium 0, Large -1, etc.
    /// </summary>
    /// <summary>
    /// Bonus to AC from active spells (e.g., Mage Armor grants +4 armor bonus).
    /// This acts as an armor bonus and does NOT stack with regular ArmorBonus — 
    /// only the higher value applies per D&D 3.5 rules.
    /// </summary>
    public int SpellACBonus;

    /// <summary>
    /// Deflection bonus to AC from spells (e.g., Shield of Faith), written by StatusEffectManager. Item deflection
    /// is kept apart in <see cref="RingDeflectionBonus"/>; AC formulas read <see cref="EffectiveDeflectionBonus"/>.
    /// </summary>
    public int DeflectionBonus;

    /// <summary>
    /// The deflection bonus that applies to AC: the higher of spell deflection and ring deflection
    /// (PHB p.171: bonuses of the same type do not stack; only the better one applies; ITM-001).
    /// </summary>
    public int EffectiveDeflectionBonus => Mathf.Max(DeflectionBonus, RingDeflectionBonus);

    [NonSerialized] private BonusLedger _bonuses;

    /// <summary>
    /// The typed bonuses and penalties this creature has from effects: spells (StatusEffectManager registers each
    /// effect's attack, weapon damage, save, skill, speed and ability bonuses with its real type), Inspire Courage,
    /// Prayer, the charge's +2 and others. Totals follow the PHB stacking rules (<see cref="BonusStacking"/>): the same
    /// type does not stack except dodge, circumstance and untyped bonuses from different sources; the same source never
    /// stacks with itself (SPL-026).
    /// </summary>
    public BonusLedger Bonuses => _bonuses ??= new BonusLedger();

    /// <summary>
    /// The attack roll modifier from effects (<see cref="Bonuses"/>): Bless and Heroism (morale), Divine Favor and Prayer
    /// (luck), Magic Fang (enhancement), Inspire Courage (morale), the charge (+2, untyped), Bane and Prayer's penalty,
    /// combined by the PHB stacking rules.
    /// </summary>
    public int EffectAttackBonus => Bonuses.Total(BonusTarget.AttackRoll);

    /// <summary>The weapon damage modifier from effects (<see cref="Bonuses"/>): Divine Favor, Prayer, Inspire Courage, Magic Fang.</summary>
    public int EffectWeaponDamageBonus => Bonuses.Total(BonusTarget.WeaponDamage);

    /// <summary>
    /// The modifier on <paramref name="save"/> from effects and the bonuses typed like them, combined by the PHB stacking
    /// rules (<see cref="BonusStacking"/>): every effect in <see cref="Bonuses"/> for all saves or this save (Heroism
    /// morale, Prayer luck, Bane and Doom penalties, ...), the luck bonus of a luck blade, a stone of good luck and a robe
    /// of stars (luck bonuses do not stack, PHB glossary p.310; only the best applies), and on Will the barbarian's rage
    /// (morale, PHB p.25), which does not stack with a morale spell such as Heroism. Resistance, competence and
    /// fear-only morale bonuses are kept apart (<see cref="EffectiveResistanceSaveBonus"/>,
    /// <see cref="EffectiveCompetenceSaveBonus"/>, <see cref="SaveRules"/>).
    /// </summary>
    public int EffectSaveBonus(SavingThrowType save) => BonusStacking.Combine(CollectSaveBonuses(save));

    /// <summary>The highest bonus of <paramref name="type"/> on <paramref name="save"/> in <see cref="EffectSaveBonus"/> (0 when none).</summary>
    public int BestSaveBonusOfType(SavingThrowType save, BonusType type) => BonusStacking.BestBonusOfType(CollectSaveBonuses(save), type);

    /// <summary>
    /// What the modifiers on saves against fear only (<see cref="BonusTarget.FearSaves"/>: Bane's -1, PHB p.203) add to
    /// <paramref name="save"/> against a fear effect, stacked with the save's other effect modifiers (PHB p.171); 0 when
    /// none. SaveRules adds it for a fear save.
    /// </summary>
    public int FearOnlySaveModifier(SavingThrowType save)
    {
        if (!Bonuses.HasTarget(BonusTarget.FearSaves))
            return 0;
        List<TypedBonus> list = CollectSaveBonuses(save);
        int without = BonusStacking.Combine(list);
        Bonuses.Collect(BonusTarget.FearSaves, list);
        return BonusStacking.Combine(list) - without;
    }

    /// <summary>"Heroism +2, stone of good luck +1": the modifiers that count in <see cref="EffectSaveBonus"/>, for logs.</summary>
    public string DescribeEffectSaveBonus(SavingThrowType save) => BonusStacking.Describe(CollectSaveBonuses(save));

    private List<TypedBonus> CollectSaveBonuses(SavingThrowType save)
    {
        var list = new List<TypedBonus>();
        BonusTarget target = save == SavingThrowType.Fortitude ? BonusTarget.Fortitude
            : save == SavingThrowType.Reflex ? BonusTarget.Reflex : BonusTarget.Will;
        Bonuses.Collect(target, list, null, BonusTarget.AllSaves);
        if (LuckSaveBonus > 0) list.Add(new TypedBonus(BonusType.Luck, LuckSaveBonus, "item:luck_blade", "luck blade"));
        if (WondrousLuckSaveBonus > 0) list.Add(new TypedBonus(BonusType.Luck, WondrousLuckSaveBonus, "item:stone_of_good_luck", "stone of good luck"));
        if (WondrousRobeLuckSaveBonus > 0) list.Add(new TypedBonus(BonusType.Luck, WondrousRobeLuckSaveBonus, "item:robe_of_stars", "robe of stars"));
        if (save == SavingThrowType.Will && RageWillBonus > 0)
            list.Add(new TypedBonus(BonusType.Morale, RageWillBonus, "barbarian_rage", "rage"));
        return list;
    }

    /// <summary>
    /// The modifier on <paramref name="skillName"/> checks from effects (<see cref="Bonuses"/>, all skills or this one):
    /// Heroism (morale), Prayer (luck) and its penalty, the Jump spell (enhancement on Jump).
    /// </summary>
    public int EffectSkillBonus(string skillName) => Bonuses.Total(BonusTarget.Skill, skillName, BonusTarget.AllSkills);

    /// <summary>Luck bonus to saving throws from items toggled on equip (Luck Blade).</summary>
    public int LuckSaveBonus;

    /// <summary>
    /// The highest resistance-typed spell save bonus on this character (Resistance, PHB p.272), kept by
    /// StatusEffectManager outside <see cref="Bonuses"/> so that it does not stack with a cloak or ring of
    /// resistance (<see cref="EffectiveResistanceSaveBonus"/>, CHR-018).
    /// </summary>
    public int ResistanceSaveBonusFromSpells;

    /// <summary>
    /// The highest competence-typed spell save bonus on this character (Guidance, PHB p.238), kept by StatusEffectManager
    /// outside <see cref="Bonuses"/> so that it does not stack with a Pale Green Prism (<see cref="EffectiveCompetenceSaveBonus"/>).
    /// </summary>
    public int CompetenceSaveBonusFromSpells;

    /// <summary>
    /// The highest spell morale bonus on saves against fear only (Bless, PHB p.205; Aid, PHB p.196), kept by
    /// StatusEffectManager outside <see cref="Bonuses"/>; SaveRules adds it for a save against fear (CHR-018).
    /// </summary>
    public int FearMoraleSaveBonusFromSpells;

    // ── Sanctuary ──
    /// <summary>True if the Sanctuary spell is active on this character. Enemies must make a Will save to attack.</summary>
    [NonSerialized] public bool SanctuaryActive;
    /// <summary>DC for the Sanctuary Will save (10 + spell level + caster WIS mod).</summary>
    [NonSerialized] public int SanctuaryDC;
    /// <summary>Caster level of the Sanctuary effect (for dispel checks).</summary>
    [NonSerialized] public int SanctuaryCasterLevel;
    /// <summary>The Sanctuary casting now on this character: the key of the attackers' one save against it (WardSaveLedger, D6).</summary>
    [NonSerialized] public ActiveSpellEffect ActiveSanctuaryEffect;

    // ── Hide from Undead ──
    /// <summary>True if Hide from Undead is active on this character.</summary>
    [NonSerialized] public bool HideFromUndeadActive;
    /// <summary>DC for the Will save (intelligent undead only). 10 + spell level + caster WIS mod.</summary>
    [NonSerialized] public int HideFromUndeadDC;
    /// <summary>Caster level of the Hide from Undead effect.</summary>
    [NonSerialized] public int HideFromUndeadCasterLevel;
    /// <summary>The Hide from Undead casting now on this character: the key of the undead's one save against it (WardSaveLedger, D6).</summary>
    [NonSerialized] public ActiveSpellEffect ActiveHideFromUndeadEffect;

    // ── Remove Fear ──
    /// <summary>Morale bonus to saves vs fear from Remove Fear spell.</summary>
    [NonSerialized] public int RemoveFearMoraleBonus;

    // ── Entropic Shield ──
    /// <summary>True if the Entropic Shield spell is active on this character. Grants 20% miss chance vs ranged attacks.</summary>
    [NonSerialized] public bool EntropicShieldActive;
    /// <summary>Caster level of the Entropic Shield effect (for dispel checks and duration).</summary>
    [NonSerialized] public int EntropicShieldCasterLevel;

    // ── Magic Stone ──
    /// <summary>True if Magic Stone is active and charges remain.</summary>
    [NonSerialized] public bool MagicStoneActive;
    /// <summary>Number of enchanted stone charges remaining (max 3).</summary>
    [NonSerialized] public int MagicStoneCharges;
    /// <summary>Caster level of the Magic Stone effect.</summary>
    [NonSerialized] public int MagicStoneCasterLevel;

    // ── Shield of Faith ──
    /// <summary>The deflection bonus amount specifically from Shield of Faith (for CL scaling display).</summary>
    [NonSerialized] public int ShieldOfFaithDeflectionBonus;

    /// <summary>Competence bonus to Disguise checks from active effects (e.g., Disguise Self).</summary>
    public int DisguiseCompetenceBonus;

    /// <summary>Bonus to Jump checks from effects naming the Jump skill (the Jump spell's enhancement bonus, PHB p.246), from <see cref="Bonuses"/>.</summary>
    public int JumpEnhancementBonus => Bonuses.Total(BonusTarget.Skill, "Jump");

    // ── Ring Equipment Bonuses (D&D 3.5e DMG pp. 229–233) ──
    // These fields are set by Inventory.RecalculateStats() when rings are equipped.
    // They use the "best value wins" stacking rule for same bonus type.

    /// <summary>
    /// Deflection bonus to AC from equipped rings (Ring of Protection +1 to +5; the higher of two rings), recomputed
    /// from zero on every Inventory.RecalculateStats. Read through <see cref="EffectiveDeflectionBonus"/>.
    /// </summary>
    public int RingDeflectionBonus;
    /// <summary>Resistance bonus to all saving throws from equipped rings (Ring of Resistance +1–+5). Does not stack with spell resistance bonuses.</summary>
    public int RingResistanceSaveBonus;
    /// <summary>Competence bonus to Climb from equipped rings (Ring of Climbing: +5).</summary>
    public int RingClimbBonus;
    /// <summary>Competence bonus to Swim from equipped rings (Ring of Swimming: +5).</summary>
    public int RingSwimBonus;
    /// <summary>Competence bonus to Jump from equipped rings (Ring of Jumping: +5).</summary>
    public int RingJumpBonus;
    /// <summary>Competence bonus to Hide from equipped rings (Ring of Chameleon Power: +10).</summary>
    public int RingHideBonus;
    /// <summary>True if any equipped ring grants Evasion (Ring of Evasion).</summary>
    public bool RingGrantsEvasion;
    /// <summary>True if any equipped ring grants continuous Freedom of Movement.</summary>
    public bool RingGrantsFreedomOfMovement;
    /// <summary>True if any equipped ring grants continuous Feather Fall.</summary>
    public bool RingGrantsFeatherFall;
    /// <summary>True if any equipped ring grants Water Walking.</summary>
    public bool RingGrantsWaterWalking;
    /// <summary>True if any equipped ring grants Sustenance (no food/water/sleep).</summary>
    public bool RingGrantsSustenance;
    /// <summary>True if any equipped ring grants Mind Shielding (immune to detect thoughts, etc.).</summary>
    public bool RingGrantsMindShielding;
    /// <summary>True if any equipped ring grants Cold Endurance (Ring of Warmth).</summary>
    public bool RingGrantsColdEndurance;
    /// <summary>Shield bonus from ring (Ring of Force Shield: +2). Stacks are handled via max with physical shield.</summary>
    public int RingForceShieldBonus;

    // ── Wondrous Item Derived Stats (D&D 3.5e DMG pp. 248–271) ──
    /// <summary>Enhancement bonus to natural armor from Amulet of Natural Armor (+1 to +5). Highest wins.</summary>
    public int WondrousNaturalArmorBonus;
    /// <summary>
    /// Enhancement bonus to natural armor from a spell (Barkskin, PHB p.203): the highest applied one, set by
    /// StatusEffectManager. It stacks with NaturalArmorBonus but not with WondrousNaturalArmorBonus (both enhancement
    /// bonuses to natural armor: the higher applies, ArmorClass). A creature without natural armor counts as +0.
    /// </summary>
    public int SpellNaturalArmorEnhancementBonus;
    /// <summary>
    /// The enhancement bonus to natural armor that counts toward AC: the higher of an amulet's and a spell's (they do not
    /// stack, PHB p.171, p.203). Read by ArmorClass and the AC breakdowns.
    /// </summary>
    public int NaturalArmorEnhancementBonus => Mathf.Max(WondrousNaturalArmorBonus, SpellNaturalArmorEnhancementBonus);
    /// <summary>Armor bonus from Bracers of Armor (+1 to +8). Doesn't stack with physical armor; use highest.</summary>
    public int WondrousBracersArmorBonus;
    /// <summary>Resistance bonus to all saves from Cloak of Resistance (+1 to +5). Highest wins with ring resistance.</summary>
    public int WondrousSaveAllBonus;
    /// <summary>Luck bonus to all saves from a worn wondrous item (Stone of Good Luck +1, DMG p.267). Rebuilt by
    /// Inventory.ApplyAllWondrousItemBonuses; kept out of the resistance bonus so it stacks with cloaks and wards.</summary>
    public int WondrousLuckSaveBonus;
    /// <summary>Luck bonus to all saves from a worn Robe of Stars (+1, DMG p.265). Rebuilt by
    /// Inventory.ApplyAllWondrousItemBonuses; a luck bonus, so only the best of it, the Stone of Good Luck and other luck
    /// bonuses applies (<see cref="EffectSaveBonus"/>, PHB glossary p.310).</summary>
    public int WondrousRobeLuckSaveBonus;
    /// <summary>Enhancement bonus to base land speed from Boots of Striding (+10 ft). Highest wins.</summary>
    public int WondrousSpeedBonus;
    /// <summary>Displacement miss chance from Cloak of Displacement (20=minor, 50=major). Highest wins. Does not stack with concealment; uses best.</summary>
    public int DisplacementMissChance;

    // ── Wondrous Item Movement Modes (D&D 3.5e DMG) ──
    /// <summary>Whether a wondrous item grants flight (Wings of Flying, Winged Boots).</summary>
    public bool WondrousHasFlight;
    /// <summary>Flight speed in feet granted by wondrous item. 0 if no flight.</summary>
    public int WondrousFlightSpeed;
    /// <summary>Flight maneuverability: "clumsy", "poor", "average", "good", "perfect".</summary>
    public string WondrousFlightManeuverability;
    /// <summary>Whether a wondrous item grants spider climb (Slippers of Spider Climbing).</summary>
    public bool WondrousHasSpiderClimb;
    /// <summary>Spider climb speed in feet. 0 if no spider climb.</summary>
    public int WondrousSpiderClimbSpeed;
    /// <summary>Whether a wondrous item grants levitation (Boots of Levitation).</summary>
    public bool WondrousHasLevitation;
    /// <summary>Levitation speed in feet per round (vertical movement). 0 if no levitation.</summary>
    public int WondrousLevitationSpeed;
    /// <summary>Whether haste effect is currently active from Boots of Speed.</summary>
    public bool WondrousHasteActive;
    /// <summary>Remaining rounds of haste from Boots of Speed (max 10/day).</summary>
    public int WondrousHasteRoundsRemaining;
    /// <summary>Cold endurance from Boots of the Winterlands (endure elements cold).</summary>
    public bool WondrousEndureCold;

    // ── Wondrous Item Ability Score Enhancement Bonuses (Big Six) ──
    // Enhancement bonuses to ability scores from wondrous items. Highest wins per ability.
    // These are applied via Inventory.ApplyWondrousItemBonuses on equip/recalculate.
    /// <summary>Enhancement bonus to Strength from Belt of Giant Strength / Gauntlets of Ogre Power.</summary>
    public int WondrousEnhancementSTR;
    /// <summary>Enhancement bonus to Dexterity from Gloves of Dexterity.</summary>
    public int WondrousEnhancementDEX;
    /// <summary>Enhancement bonus to Constitution from Amulet of Health.</summary>
    public int WondrousEnhancementCON;
    /// <summary>Enhancement bonus to Intelligence from Headband of Intellect.</summary>
    public int WondrousEnhancementINT;
    /// <summary>Enhancement bonus to Wisdom from Periapt of Wisdom.</summary>
    public int WondrousEnhancementWIS;
    /// <summary>Enhancement bonus to Charisma from Cloak of Charisma.</summary>
    public int WondrousEnhancementCHA;

    /// <summary>True with darkvision from any source.</summary>
    public bool HasDarkvision => DarkvisionRange > 0;
    /// <summary>Darkvision range in feet: the best of type, entry, race and items (SenseRules.Of). 0 if none.</summary>
    public int DarkvisionRange => SenseRules.Of(this).DarkvisionFeet;

    // ── Wondrous Item Skill Bonuses (Phase 5: Stealth/Detection) ──
    /// <summary>
    /// Skill bonuses from equipped wondrous items, keyed by skill name.
    /// For each skill, stores the highest applicable bonus (same bonus type doesn't stack).
    /// Applied in GetSkillBonus() alongside feat/condition/spell modifiers.
    /// </summary>
    public Dictionary<string, int> WondrousSkillBonuses = new Dictionary<string, int>();

    // ── Wondrous Item Bow Bonuses (Phase 7: Bracers of Archery) ──
    /// <summary>Competence bonus to bow attack rolls from Bracers of Archery. Highest wins.</summary>
    public int WondrousBowAttackBonus;
    /// <summary>Competence bonus to bow damage rolls from Bracers of Archery (Greater). Highest wins.</summary>
    public int WondrousBowDamageBonus;

    // ── Wondrous Item Phase 9/10 Bonuses ──
    /// <summary>Insight bonus to AC from wondrous items (Dusty Rose Prism: +1). Highest wins.</summary>
    public int WondrousInsightACBonus;
    /// <summary>Competence bonus to all saves from wondrous items (Pale Green Prism: +1, DMG p.260). Highest wins (EffectiveCompetenceSaveBonus).</summary>
    public int WondrousCompetenceSaveBonus;
    /// <summary>Resistance bonus to all saves from wondrous items other than the Robe of the Archmagi. Highest wins (EffectiveResistanceSaveBonus).</summary>
    public int WondrousResistanceSaveBonusItem;
    /// <summary>Resistance bonus to all saves from a worn Robe of the Archmagi (+4, DMG p.265), before its arcane-caster
    /// gate (<see cref="ArchmagiResistanceSaveBonus"/>). Rebuilt by Inventory.ApplyAllWondrousItemBonuses.</summary>
    public int WondrousArchmagiResistanceSaveBonus;
    /// <summary>Caster level bonus from wondrous items (Orange Prism: +1, DMG p.260), added by GetCasterLevel. Stacks.</summary>
    public int WondrousCasterLevelBonus;
    /// <summary>HP regeneration per hour from wondrous items (Pearly White Spindle: 1).</summary>
    public int WondrousRegenPerHour;
    /// <summary>SR granted by wondrous items (Robe of Archmagi: 18). Highest wins.</summary>
    public int WondrousGrantedSR;
    /// <summary>Wondrous item grants poison immunity.</summary>
    public bool WondrousPoisonImmunity;
    /// <summary>Wondrous item grants disease immunity.</summary>
    public bool WondrousDiseaseImmunity;
    /// <summary>Wondrous item grants web immunity.</summary>
    public bool WondrousWebImmunity;
    /// <summary>Wondrous item prevents flanking.</summary>
    public bool WondrousPreventsFlanking;
    /// <summary>Luck bonus on Fortitude saves against spider poison (Cloak of Arachnida +2, DMG p.253), added by SaveRules for such a save.</summary>
    public int WondrousLuckFortSaveBonus;

    /// <summary>Temporary hit points from spells (e.g., False Life).</summary>
    public int TempHP;

    /// <summary>Bonus max HP from spell effects (e.g., CON buff retroactive HP).</summary>
    public int BonusMaxHP;

    /// <summary>Recursion guard for Shield Other damage sharing — prevents infinite loops when both characters protect each other.</summary>
    [NonSerialized] internal bool _isProcessingShieldOtherDamage;

    // ── Death Knell ──
    /// <summary>True while this character has the Death Knell buff active.</summary>
    [NonSerialized] public bool DeathKnellActive;
    /// <summary>Strength enhancement bonus from Death Knell (+2).</summary>
    [NonSerialized] public int DeathKnellStrBonus;
    /// <summary>Caster level bonus from Death Knell (+1).</summary>
    [NonSerialized] public int DeathKnellCLBonus;
    /// <summary>Rounds remaining for Death Knell buff (10 min/HD of killed creature).</summary>
    [NonSerialized] public int DeathKnellRoundsRemaining;

    // ── Shield Other ──
    /// <summary>True when this character is the PROTECTED target of Shield Other.</summary>
    [NonSerialized] public bool ShieldOtherProtectedActive;
    /// <summary>The CharacterController acting as protector (the caster) for this character's Shield Other.</summary>
    [NonSerialized] public CharacterController ShieldOtherProtector;
    /// <summary>True when this character is the CASTER/protector of Shield Other.</summary>
    [NonSerialized] public bool ShieldOtherProtectorActive;
    /// <summary>The CharacterController being protected by this character's Shield Other.</summary>
    [NonSerialized] public CharacterController ShieldOtherProtected;

    // ── Silence ──
    /// <summary>True when this character is directly targeted by a Silence spell.</summary>
    [NonSerialized] public bool SilenceActive;
    /// <summary>Rounds remaining for Silence effect on this character.</summary>
    [NonSerialized] public int SilenceRoundsRemaining;

    // ── Spiritual Weapon ──
    /// <summary>True when this character has an active Spiritual Weapon.</summary>
    [NonSerialized] public bool SpiritualWeaponActive;
    /// <summary>The current target of the Spiritual Weapon.</summary>
    [NonSerialized] public CharacterController SpiritualWeaponTarget;
    /// <summary>Caster level used for the Spiritual Weapon's attack bonus.</summary>
    [NonSerialized] public int SpiritualWeaponCasterLevel;
    /// <summary>Rounds remaining for Spiritual Weapon.</summary>
    [NonSerialized] public int SpiritualWeaponRoundsRemaining;

    // ── Consecrate ──
    /// <summary>True while this character is within a Consecrate area effect.</summary>
    [NonSerialized] public bool ConsecrateActive;

    // ── Desecrate ──
    /// <summary>True while this character is within a Desecrate area effect.</summary>
    [NonSerialized] public bool DesecrateActive;

    // ── Align Weapon ──
    /// <summary>True when this character's weapon has Align Weapon active.</summary>
    [NonSerialized] public bool AlignWeaponActive;
    /// <summary>The alignment applied by Align Weapon ("good", "evil", "lawful", "chaotic").</summary>
    [NonSerialized] public string AlignWeaponAlignment;
    /// <summary>Rounds remaining for Align Weapon.</summary>
    [NonSerialized] public int AlignWeaponRoundsRemaining;

    // ── Prayer ──
    /// <summary>True while this character is affected by a Prayer buff (+1 luck to attacks, damage, saves).</summary>
    [NonSerialized] public bool PrayerActive;
    /// <summary>Rounds remaining for Prayer buff on this character.</summary>
    [NonSerialized] public int PrayerRoundsRemaining;

    // ══════════════════════════════════════════════════════════════
    //  4th-Level Cleric Spell Buff Fields
    // ══════════════════════════════════════════════════════════════

    // ── Death Ward ──
    /// <summary>True while this character is protected by Death Ward (immune to death effects, energy drain, negative energy).</summary>
    [NonSerialized] public bool DeathWardActive;
    /// <summary>Rounds remaining for Death Ward.</summary>
    [NonSerialized] public int DeathWardRoundsRemaining;

    // ── Divine Power ──
    /// <summary>True while this character has Divine Power active (+6 STR, temp HP, BAB boost).</summary>
    [NonSerialized] public bool DivinePowerActive;
    /// <summary>Rounds remaining for Divine Power.</summary>
    [NonSerialized] public int DivinePowerRoundsRemaining;
    /// <summary>STR enhancement bonus applied by Divine Power (default +6).</summary>
    [NonSerialized] public int DivinePowerStrBonus;
    /// <summary>Temporary HP granted by Divine Power.</summary>
    [NonSerialized] public int DivinePowerTempHP;
    /// <summary>BAB bonus applied by Divine Power (character level minus current BAB).</summary>
    [NonSerialized] public int DivinePowerBABBonus;

    // ── Freedom of Movement ──
    /// <summary>True while this character has Freedom of Movement (immune to paralysis, entanglement, grapple penalties).</summary>
    [NonSerialized] public bool FreedomOfMovementActive;
    /// <summary>Rounds remaining for Freedom of Movement.</summary>
    [NonSerialized] public int FreedomOfMovementRoundsRemaining;

    // ── Spell Immunity ──
    /// <summary>True while this character has Spell Immunity active.</summary>
    [NonSerialized] public bool SpellImmunityActive;
    /// <summary>Rounds remaining for Spell Immunity.</summary>
    [NonSerialized] public int SpellImmunityRoundsRemaining;
    /// <summary>The SpellId this character is immune to (set at cast time).</summary>
    [NonSerialized] public string SpellImmunitySpellId;

    // ── Repel Vermin ──
    /// <summary>True while this character has Repel Vermin emanation active.</summary>
    [NonSerialized] public bool RepelVerminActive;
    /// <summary>Rounds remaining for Repel Vermin.</summary>
    [NonSerialized] public int RepelVerminRoundsRemaining;

    // ── Neutralize Poison (immunity portion) ──
    /// <summary>True while this character has Neutralize Poison immunity active.</summary>
    [NonSerialized] public bool NeutralizePoisonImmunityActive;
    /// <summary>Rounds remaining for Neutralize Poison immunity.</summary>
    [NonSerialized] public int NeutralizePoisonImmunityRoundsRemaining;

    // ══════════════════════════════════════════════════════════════
    //  IMBUE WITH SPELL ABILITY — Caster-side tracking
    // ══════════════════════════════════════════════════════════════

    /// <summary>True while this character has active Imbue with Spell Ability (as caster).
    /// Caster's spell slots are locked until target discharges or spell dismissed.</summary>
    [NonSerialized] public bool ImbueWithSpellAbilityCasterActive;

    /// <summary>The target character who received the imbued spells (caster-side reference).</summary>
    [NonSerialized] public CharacterController ImbueTarget;

    /// <summary>Indices of locked spell slots in SpellcastingComponent.SpellSlots (caster-side).</summary>
    [NonSerialized] public List<int> ImbueLockedSlotIndices = new List<int>();

    // ══════════════════════════════════════════════════════════════
    //  IMBUE WITH SPELL ABILITY — Target-side tracking
    // ══════════════════════════════════════════════════════════════

    /// <summary>True while this character has imbued spells to cast (as target).</summary>
    [NonSerialized] public bool ImbueWithSpellAbilityTargetActive;

    /// <summary>The caster who imbued this character (target-side reference).</summary>
    [NonSerialized] public CharacterController ImbueCaster;

    /// <summary>List of imbued spell data the target can cast.</summary>
    [NonSerialized] public List<ImbueSpellEntry> ImbuedSpells = new List<ImbueSpellEntry>();

    /// <summary>
    /// The Dexterity modifier this creature adds to AC, capped by its armor's maximum Dexterity bonus. A condition that
    /// denies the Dexterity bonus (DeniedDexToAcByCondition: flat-footed without uncanny dodge, stunned, pinned, ...) takes
    /// away only a bonus: a Dexterity penalty stays (PHB p.137; CMB-028). Shared by ArmorClass, TouchArmorClass and
    /// SpellcastingComponent.GetTouchAC.
    /// </summary>
    public int DexToArmorClass
    {
        get
        {
            int dexToAC = DeniedDexToAcByCondition ? Mathf.Min(0, DEXMod) : DEXMod;
            if (MaxDexBonus >= 0 && dexToAC > MaxDexBonus)
                dexToAC = MaxDexBonus;
            return dexToAC;
        }
    }

    /// <summary>
    /// The dodge bonuses kept in the AC formulas: the Dodge feat, Haste's +1 and total defense's +4 (PHB p.93, p.239,
    /// p.142; <see cref="TotalDefenseACBonus"/>, CMB-179). A creature that loses its Dexterity bonus to AC loses its
    /// dodge bonuses too (PHB p.136, p.93 Dodge; CMB-028). Racial dodge bonuses do the same in RacialDodgeACBonus and
    /// RacialTraitRules; fighting defensively is added per attack and is not covered here.
    /// </summary>
    public int DodgeACBonus => DeniedDexToAcByCondition ? 0 : FeatACBonus + HasteACBonus + TotalDefenseACBonus;

    public int ArmorClass
    {
        get
        {
            if (TruthProbe.On) TruthProbe.Read(this, TruthKind.ArmorClass);
            int dexToAC = DexToArmorClass;
            // Mage Armor is an armor bonus — it doesn't stack with worn armor.
            // Use the higher of ArmorBonus (from equipment) or SpellACBonus (from spells).
            // Magic Vestment adds enhancement bonus to armor (stacks with base armor, not with other armor enhancements).
            int effectiveArmorBonus = Mathf.Max(ArmorBonus + MagicVestmentACBonus, SpellACBonus);
            // Natural armor enhancement: an amulet and Barkskin do not stack (PHB p.171, p.203); the higher applies.
            return 10 + dexToAC + effectiveArmorBonus + ShieldBonus + NaturalArmorBonus + NaturalArmorEnhancementBonus + SizeModifier
                   + MonkACBonus + DodgeACBonus + RageACPenalty + SpellRageACPenalty + EffectiveDeflectionBonus + ConditionACPenalty
                   + SlowACPenalty + WondrousInsightACBonus + RacialDodgeACBonus;
        }
    }

    /// <summary>
    /// <see cref="ArmorClass"/> without the Dexterity bonus and the dodge bonuses (a Dexterity penalty stays): the AC a
    /// wall of thorns compares (PHB p.300: "Dexterity and dodge bonuses to AC do not count"; batch 11 step 23, SPL-042).
    /// </summary>
    public int ArmorClassWithoutDexAndDodge
        => ArmorClass - Mathf.Max(0, DexToArmorClass) - DodgeACBonus - Mathf.Max(0, RacialDodgeACBonus);

    /// <summary>
    /// Touch AC for attacks that ignore armor, shield, and natural armor.
    /// Includes DEX (subject to max DEX cap), size, deflection, and other non-physical AC modifiers.
    /// </summary>
    public int TouchArmorClass
    {
        get
        {
            if (TruthProbe.On) TruthProbe.Read(this, TruthKind.ArmorClass);
            return 10 + DexToArmorClass + SizeModifier
                   + MonkACBonus + DodgeACBonus + RageACPenalty + SpellRageACPenalty + EffectiveDeflectionBonus + ConditionACPenalty
                   + SlowACPenalty + RacialDodgeACBonus;
        }
    }

    /// <summary>Total melee attack bonus = BAB + STR modifier (DEX without a Strength score, MM p.312; CRE-044) + size modifier + morale bonus + condition penalties.</summary>
    public int AttackBonus => BaseAttackBonus + MeleeAttackAbilityModifier + SizeModifier + EffectAttackBonus + ConditionAttackPenalty;

    /// <summary>
    /// Convenience wrapper for AC comparisons used by AI profiles.
    /// </summary>
    public int GetArmorClass()
    {
        return ArmorClass;
    }

    /// <summary>Convenience wrapper for touch AC comparisons.</summary>
    public int GetTouchArmorClass()
    {
        return TouchArmorClass;
    }

    /// <summary>
    /// Estimated melee attack bonus for AI mode decisions.
    /// </summary>
    public int GetMeleeAttackBonus()
    {
        // Strength, or Dexterity without a Strength score, as the roll adds it (MM p.312; CRE-044).
        return BaseAttackBonus + MeleeAttackAbilityModifier + SizeModifier + EffectAttackBonus + ConditionAttackPenalty;
    }

    /// <summary>
    /// Estimated ranged attack bonus for AI mode decisions.
    /// </summary>
    public int GetRangedAttackBonus()
    {
        return BaseAttackBonus + DEXMod + SizeModifier + EffectAttackBonus + ConditionAttackPenalty;
    }

    /// <summary>Movement speed in squares per turn after class bonuses, encumbrance, conditions, and 5-ft rounding.</summary>
    public int MoveRange
    {
        get
        {
            if (MovementBlockedByCondition) return 0;
            return EffectiveSpeedFeet / 5;
        }
    }

    /// <summary>
    /// Effective movement in feet in the mode the creature moves in now (<see cref="AerialMovementRules.CurrentMode"/>:
    /// its fly speed while it flies, else its land speed; design choice DC6, batch 16 step 2), after class bonuses, the
    /// armor or load reduction, and condition multipliers. Every movement, charge, withdraw and run budget reads this (or
    /// <see cref="MoveRange"/>), so no caller reads <see cref="BaseSpeed"/> for a flier. Rounded down to 5-ft increments.
    /// </summary>
    public int EffectiveSpeedFeet => SpeedFeetFor(AerialMovementRules.CurrentMode(this));

    /// <summary>
    /// The creature's speed in feet in <paramref name="mode"/> (DC6), whatever mode it moves in now:
    /// <list type="bullet">
    /// <item>Land: <see cref="BaseSpeed"/> with the barbarian's fast movement and the best land speed enhancement (PHB p.25,
    /// p.41, p.171), then the armor or load reduction (PHB p.123, p.162).</item>
    /// <item>Fly: <see cref="FlySpeedFeet"/>, 0 without one or under more than a light load (MM p.312), or a fly spell's
    /// 60 ft. (40 ft. in medium or heavy armor or under a medium or heavy load, PHB p.232) when that is better. Haste's
    /// enhancement bonus is on every mode of movement, at most the mode's own speed again (PHB p.239); Longstrider,
    /// Expeditious Retreat, boots of striding and springing and the barbarian's and monk's fast movement are land speed
    /// only. Medium or heavy armor slows a fly speed as it slows a land speed (the MM's armored fliers: the janni's
    /// 20 ft. to 15 ft. in chainmail, MM p.116; the zelekhut's 60 ft. to 40 ft. in barding, MM p.160).</item>
    /// </list>
    /// Both then take the condition multipliers and Slow (PHB p.280). Fog and difficult terrain leave the speed alone and
    /// raise the cost of the squares (<see cref="MoveCost"/>), Solid Fog too (PHB p.281).
    /// </summary>
    public int SpeedFeetFor(MovementMode mode)
    {
        if (MovementBlockedByCondition) return 0;

        float speed = ModeSpeedBeforeMultipliersFeet(mode);
        if (speed <= 0f) return 0;

        speed *= ConditionMovementMultiplier;

        // Slow spell halves speed (PHB p.280)
        if (SlowSpeedMultiplier < 1f)
            speed *= SlowSpeedMultiplier;

        int roundedToFive = Mathf.FloorToInt(Mathf.Max(0f, speed) / 5f) * 5;
        return Mathf.Max(0, roundedToFive);
    }

    /// <summary>
    /// The creature's speed in feet in <paramref name="mode"/> before the condition and Slow multipliers
    /// (<see cref="SpeedFeetFor"/> applies them): the mode's own speed with its enhancement and fast movement, and the
    /// armor or load reduction. The mode a creature moves in is chosen from these (AerialMovementRules.IsFlying), so a
    /// condition that halves or stops movement never switches it between walking and flying.
    /// </summary>
    public int ModeSpeedBeforeConditionsFeet(MovementMode mode) => Mathf.FloorToInt(ModeSpeedBeforeMultipliersFeet(mode));

    private float ModeSpeedBeforeMultipliersFeet(MovementMode mode)
    {
        if (CurrentEncumbrance == EncumbranceLevel.Overloaded) return 0f;

        if (mode == MovementMode.Fly)
        {
            // The creature's own flight (MM p.312: up to a light load) and a fly spell's (PHB p.232: 60 ft., 40 ft. in
            // medium or heavy armor or under a medium or heavy load) are two fly speeds; it flies at the better one
            // (AerialMovementRules.FlySpellSpeedFeet; batch 16 step 6). Both figures come from the helpers that
            // AerialMovementRules.FliesByFlySpell compares, so the speed and the maneuverability agree (step 6 review).
            return Mathf.Max(AerialMovementRules.OwnFlySpeedUsableFeet(this), AerialMovementRules.FlySpellUsableFeet(this));
        }

        // BaseSpeed is the race's speed for a PC (set by the constructor) and the MM entry's land speed for an NPC,
        // whose RaceData is attached without changing its speed (CRE-038).
        // The barbarian's fast movement comes before the armor or load reduction (PHB p.25), as do the enhancement
        // bonuses, which raise the creature's speed itself.
        int baseFeet = BaseSpeed * 5
                       + BarbarianFastMovementBonus * 5
                       + Mathf.Max(0, LandSpeedEnhancementWithItemsFeet);

        // Medium or heavy armor, or a medium or heavy load, the worse of the two only (PHB p.123, p.162; ITM-010):
        // the speed for a creature whose base speed is the full total above, a dwarf excepted (PHB p.14).
        return SpeedReducedByArmorOrLoad ? ReducedSpeedFeet(baseFeet) : baseFeet;
    }

    /// <summary>
    /// The enhancement bonus in feet that applies to every mode of movement: Haste's (PHB p.239, "all of the subject's
    /// modes of movement"), read from its land speed entry in <see cref="Bonuses"/> without allocating (movement and AI
    /// loops read the speed often). 0 without Haste.
    /// </summary>
    public int AllModesSpeedEnhancementFeet
        => Bonuses.BestOfTypeFromSource(BonusTarget.LandSpeedFeet, BonusType.Enhancement, SpellNames.HASTE);

    /// <summary>
    /// Truly dead (D&D 3.5): dead at -10 HP or lower.
    /// </summary>
    public bool IsDead => CurrentHP <= -10;

    /// <summary>
    /// What kills the creature when it is not lost hit points, in words, where the cause is easy to note: Constitution 0, negative
    /// levels, a death effect. The one who kills it notes it before the hit points fall; it goes when the creature lives (CharacterController.OnHPStateChanged).
    /// Gameplay loop step 45 makes it exact (CRE-467).
    /// </summary>
    public string DeathCause;

    /// <summary>
    /// Unconscious/down state (D&D 3.5): 0 to -9 HP.
    /// Includes disabled (0 HP) and dying (-1 to -9 HP).
    /// </summary>
    public bool IsUnconscious => CurrentHP <= 0 && CurrentHP > -10;

    /// <summary>
    /// Disabled (D&D 3.5): exactly 0 HP.
    /// </summary>
    public bool IsDisabled => CurrentHP == 0;

    /// <summary>
    /// Dying (D&D 3.5): -1 to -9 HP.
    /// </summary>
    public bool IsDying => CurrentHP < 0 && CurrentHP > -10;

    // ========== CONSTRUCTOR ==========

    /// <summary>
    /// Create a character with full D&D 3.5 ability scores and racial modifiers.
    /// Ability scores passed in are BASE scores (before racial modifiers).
    /// Racial modifiers are applied automatically if a race is specified.
    /// </summary>
    /// <param name="name">Character name</param>
    /// <param name="level">Character level</param>
    /// <param name="characterClass">Character class (e.g., "Fighter", "Rogue")</param>
    /// <param name="str">Base Strength score (before racial modifier)</param>
    /// <param name="dex">Base Dexterity score (before racial modifier)</param>
    /// <param name="con">Base Constitution score (before racial modifier)</param>
    /// <param name="wis">Base Wisdom score (before racial modifier)</param>
    /// <param name="intelligence">Base Intelligence score (before racial modifier)</param>
    /// <param name="cha">Base Charisma score (before racial modifier)</param>
    /// <param name="bab">Base Attack Bonus</param>
    /// <param name="armorBonus">Armor bonus to AC</param>
    /// <param name="shieldBonus">Shield bonus to AC</param>
    /// <param name="damageDice">Sides on weapon damage die (e.g. 8 for d8)</param>
    /// <param name="damageCount">Number of weapon damage dice</param>
    /// <param name="bonusDamage">Flat bonus damage</param>
    /// <param name="baseSpeed">Movement range in squares (overridden by race if set)</param>
    /// <param name="atkRange">Attack range in squares</param>
    /// <param name="baseHitDieHP">Base HP from hit dice (before CON)</param>
    /// <param name="raceName">Race name (e.g., "Dwarf", "Elf", "Human"). Null for no race.</param>
    /// <summary>Default parameterless constructor for test/deserialization use.</summary>
    public CharacterStats() { }

    public CharacterStats(string name, int level, string characterClass,
        int str, int dex, int con, int wis, int intelligence, int cha,
        int bab, int armorBonus, int shieldBonus,
        int damageDice, int damageCount, int bonusDamage,
        int baseSpeed, int atkRange, int baseHitDieHP,
        string raceName = null)
    {
        CharacterName = name;
        Level = level;
        HitDice = Mathf.Max(1, level);
        CharacterClass = characterClass;
        ClassLevels = new List<ClassLevelEntry> { new ClassLevelEntry(characterClass, Mathf.Max(1, level)) };
        InvalidateClassLevelCache();
        PendingLevelUps = 0;
        HitPointGainsByClassLevel = new List<ClassHitPointEntry>();

        // Explicit defaults before race/template overrides.
        BaseSizeCategory = global::SizeCategory.Medium;
        CurrentSizeCategory = global::SizeCategory.Medium;

        // Store base ability scores (before racial modifiers)
        BaseSTR = str;
        BaseDEX = dex;
        BaseCON = con;
        BaseWIS = wis;
        BaseINT = intelligence;
        BaseCHA = cha;

        // Apply racial modifiers if a race is specified
        RaceDatabase.Init();
        Race = raceName != null ? RaceDatabase.GetRace(raceName) : null;

        if (Race != null)
        {
            STR = str + Race.STRModifier;
            DEX = dex + Race.DEXModifier;
            CON = con + Race.CONModifier;
            WIS = wis + Race.WISModifier;
            INT = intelligence + Race.INTModifier;
            CHA = cha + Race.CHAModifier;

            // Use racial speed (in squares)
            BaseSpeed = Race.BaseSpeedSquares;
            BaseSizeCategory = Race.RaceSize.ToSizeCategory();
            FavoredClass = Race.FavoredClass;
        }
        else
        {
            STR = str;
            DEX = dex;
            CON = con;
            WIS = wis;
            INT = intelligence;
            CHA = cha;
            BaseSpeed = baseSpeed;
            BaseSizeCategory = global::SizeCategory.Medium;
            FavoredClass = string.IsNullOrWhiteSpace(FavoredClass) ? "Any" : FavoredClass;
        }

        CurrentSizeCategory = BaseSizeCategory;

        BaseAttackBonus = bab;
        ArmorBonus = armorBonus;
        ShieldBonus = shieldBonus;
        BaseDamageDice = damageDice;
        BaseDamageCount = damageCount;
        BonusDamage = bonusDamage;
        AttackRange = atkRange;

        // Default crit stats (can be overridden by equipped weapons via Inventory.RecalculateStats)
        CritThreatMin = 20;   // Only natural 20 threatens by default
        CritMultiplier = 2;   // ×2 by default

        // Default armor/encumbrance properties
        MaxDexBonus = -1;       // -1 = no limit
        EquipmentMaxDexBonus = -1;
        EncumbranceMaxDexBonus = -1;
        ArmorCheckPenalty = 0;
        EquipmentArmorCheckPenalty = 0;
        EncumbranceCheckPenalty = 0;
        ArcaneSpellFailure = 0;
        TotalCarriedWeightLbs = 0f;
        MaxCarryWeightLbs = GetHeavyLoadForStrength(STR);
        CurrentEncumbrance = EncumbranceLevel.Light;

        // MaxHP: the CON-free hit-die total plus the CON modifier once per Hit Die, negative too and 0 without a CON
        // score (NO_SCORE; a score of 0 adds nothing either), minimum 1 HP per die (PHB p.9, p.23, p.59; CHR-001).
        // Uses final CON (racial modifier applied). A creature spawned from an NPCDefinition has its MaxHP replaced by
        // the definition total afterwards (GameManager.InitializeNPCFromDefinition, ClassProgression.CreatureMaxHitPoints).
        MaxHP = ClassProgression.ApplyConstitution(baseHitDieHP, Mathf.Max(1, level), ClassProgression.HitPointConstitutionModifier(CON));
        CurrentHP = MaxHP;

        EnsureMulticlassDataInitialized();

        // Auto-grant feats based on class
        InitFeats();
    }

    /// <summary>What is left of an award after the multiclass penalty (<see cref="XpPenaltyPercent"/>).</summary>
    public int GetEffectiveXpGain(int rawGain)
    {
        if (rawGain <= 0)
            return 0;

        EnsureMulticlassDataInitialized();
        return MulticlassXpRules.Reduce(rawGain, XpPenaltyPercent);
    }

    // ========== CRAFTING XP SPENDING (D&D 3.5e Item Creation Feats) ==========

    /// <summary>
    /// Maximum XP the character can spend on crafting without dropping below their current level's minimum XP.
    /// D&D 3.5e DMG p.282: A character cannot reduce their XP below the minimum for their current level.
    /// </summary>
    public int MaxSpendableXP()
    {
        int currentLevelMinXP = ExperienceCalculator.GetXPForLevel(Mathf.Max(1, Level));
        return Mathf.Max(0, ExperiencePoints - currentLevelMinXP);
    }

    /// <summary>
    /// Spend XP on crafting a magic item. Returns true if successful.
    /// Fails if spending would drop XP below current level minimum.
    /// </summary>
    public bool SpendXP(int xpCost)
    {
        if (xpCost <= 0) return true; // No cost, always succeeds
        if (xpCost > MaxSpendableXP())
        {
            Debug.LogWarning($"[Crafting] {CharacterName} cannot spend {xpCost} XP — would drop below level {Level} minimum. Max spendable: {MaxSpendableXP()}");
            return false;
        }

        int oldXP = ExperiencePoints;
        ExperiencePoints -= xpCost;
        Debug.Log($"[Crafting] {CharacterName} spent {xpCost} XP on crafting. XP: {oldXP} → {ExperiencePoints}");
        return true;
    }

    /// <summary>
    /// Adds an award, less the multiclass penalty. One award raises a character by one level at most: what would carry him
    /// past the next level stops 1 XP short of the one after it, and the rest is lost (PHB p.58, CHR-080). A level still
    /// waiting (<see cref="PendingLevelUps"/>) counts as reached: <see cref="Level"/> holds it already. True when he gains a level.
    /// </summary>
    public bool AddExperience(int xp)
    {
        int gain = Mathf.Max(0, xp);
        if (gain <= 0)
        {
            Debug.Log($"[XP] {CharacterName} received non-positive XP ({xp}); skipping.");
            return false;
        }

        int adjustedGain = GetEffectiveXpGain(gain);
        int oldXp = ExperiencePoints;
        int oldLevel = Mathf.Max(1, Level);

        int minimumXpForCurrentLevel = ExperienceCalculator.GetXPForLevel(oldLevel);
        if (ExperiencePoints < minimumXpForCurrentLevel)
        {
            Debug.LogWarning($"[XP] {CharacterName} had XP ({ExperiencePoints}) below level {oldLevel} floor ({minimumXpForCurrentLevel}). Syncing baseline before award.");
            ExperiencePoints = minimumXpForCurrentLevel;
        }

        int most = ExperienceCalculator.GetXPForLevel(oldLevel + 2) - 1;
        int lost = Mathf.Max(0, ExperiencePoints + adjustedGain - most);
        ExperiencePoints += adjustedGain - lost;
        Debug.Log($"[XP] {CharacterName} gained {adjustedGain - lost} XP (raw {gain}, multiclass penalty {XpPenaltyPercent}%) (Total: {ExperiencePoints})");
        if (lost > 0)
            Debug.Log($"[XP] {CharacterName} loses {lost} XP: one level at a time (PHB p.58)");

        int newLevel = CalculateLevelFromXP(ExperiencePoints);
        bool leveledUp = newLevel > oldLevel;

        if (leveledUp)
        {
            int levelsGained = Mathf.Max(1, newLevel - oldLevel);
            Level = newLevel;
            PendingLevelUps += levelsGained;
            LastLevelUpHPGain = 0;
            LastLevelUpOldMaxHP = MaxHP;
            LastLevelUpNewMaxHP = MaxHP;

            Debug.Log($"[XP] ⭐⭐⭐ {CharacterName} LEVELED UP to {newLevel}! Pending class selections: {PendingLevelUps} ⭐⭐⭐");
        }
        else if (newLevel < oldLevel)
        {
            Debug.LogWarning($"[XP] {CharacterName} computed lower level ({newLevel}) than current level ({oldLevel}); preserving current level.");
            Level = oldLevel;
        }

        Debug.Log($"[XP] {CharacterName}: {oldLevel} → {Level} (Level up: {leveledUp}) | XP {oldXp} → {ExperiencePoints}");
        return leveledUp;
    }

    public bool ApplyPendingLevelUp(string className)
    {
        EnsureMulticlassDataInitialized();

        if (PendingLevelUps <= 0)
            return false;

        string selectedClass = string.IsNullOrWhiteSpace(className)
            ? (!string.IsNullOrWhiteSpace(CharacterClass) ? CharacterClass : ClassLevels[0].ClassName)
            : className;

        // Racial HD (none for PHB races) are whatever HitDice holds beyond the applied class levels (CHR-071).
        int racialHitDice = Mathf.Max(0, HitDice - GetAppliedClassLevelTotal());

        ClassLevelEntry classEntry = ClassLevels.FirstOrDefault(c => c != null && string.Equals(c.ClassName, selectedClass, StringComparison.OrdinalIgnoreCase));
        if (classEntry == null)
        {
            // Important: adding a brand-new multiclass entry should start at level 1.
            // ClassLevelEntry clamps to minimum level 1, so do not increment again in this branch.
            classEntry = new ClassLevelEntry(selectedClass, 1);
            ClassLevels.Add(classEntry);
        }
        else
        {
            classEntry.Level += 1;
        }

        InvalidateClassLevelCache();
        CharacterClass = selectedClass;
        PendingLevelUps = Mathf.Max(0, PendingLevelUps - 1);
        // Every level-up adds a Hit Die, so HD-gated rules (Sleep, Color Spray, Daze, Bear's Endurance) see it.
        HitDice = racialHitDice + GetAppliedClassLevelTotal();

        int oldMaxHp = MaxHP;
        // The class definition's hit die (PHB ch.3; CHR-002): Rogue and Bard d6, Ranger d8.
        int hitDieSize = ClassProgression.GetHitDie(selectedClass);
        // By the lasting Constitution: what a spell, an item, ability damage or a wild shape changes for a while would stay in MaxHP (CHR-195).
        int constitutionBonus = GetAbilityModifier(LastingAbilityScore(AbilityType.CON));
        int hpGain = CalculateHPGainForSingleLevel(hitDieSize, constitutionBonus, out int hitDieResult);

        MaxHP += hpGain;
        CurrentHP = Mathf.Min(TotalMaxHP, CurrentHP + hpGain);

        LastLevelUpOldMaxHP = oldMaxHp;
        LastLevelUpNewMaxHP = MaxHP;
        LastLevelUpHPGain = hpGain;

        HitPointGainsByClassLevel ??= new List<ClassHitPointEntry>();
        HitPointGainsByClassLevel.Add(new ClassHitPointEntry
        {
            ClassName = selectedClass,
            CharacterLevel = Mathf.Max(1, Level - PendingLevelUps),
            HitDie = hitDieSize,
            Roll = hitDieResult,
            ConstitutionBonus = constitutionBonus,
            TotalGain = hpGain
        });

        RefreshSkillClassFlags();
        EnsureMulticlassDataInitialized();
        // Class bonus feats by class level (PHB p.47-48: a ranger's Track at 1st and Endurance at 3rd ranger level).
        RangerRules.GrantAutomaticFeats(this);
        Debug.Log($"[LevelUp] Applied level-up for {CharacterName}: +1 {selectedClass} (class level now {classEntry.Level}), HP +{hpGain}, pending {PendingLevelUps}");

        if (OwnerCharacter != null)
        {
            SpellcastingComponent spellcasting = OwnerCharacter.Spellcasting;
            if (spellcasting != null)
                spellcasting.RefreshSpellSlots();
        }

        return true;
    }

    public int CalculateLevelFromXP(int xp)
    {
        int safeXp = Mathf.Max(0, xp);
        for (int level = 20; level >= 1; level--)
        {
            if (safeXp >= ExperienceCalculator.GetXPForLevel(level))
                return level;
        }

        return 1;
    }

    /// <summary>
    /// Hit points for one new Hit Die: the die result (rolled, average or maximum by GameSettings.hpCalculationMode)
    /// plus the CON modifier, minimum 1 (PHB p.9, p.23, p.59; ClassProgression.HitPointsForHitDie).
    /// </summary>
    private int CalculateHPGainForSingleLevel(int hitDieSize, int conMod, out int dieResult)
    {
        HPCalculationMode mode = GameSettings.Instance != null
            ? GameSettings.Instance.hpCalculationMode
            : HPCalculationMode.Roll;

        switch (mode)
        {
            case HPCalculationMode.Roll:
                dieResult = UnityEngine.Random.Range(1, hitDieSize + 1);
                break;
            case HPCalculationMode.Average:
                // The MM pooled average over the character's averaged dice (owner interpretation 2026-10-11, CRE-041).
                dieResult = ClassProgression.PooledAverageHitDice(hitDieSize, 1, AveragedHalfPointHitDice);
                AveragedHalfPointHitDice = ClassProgression.HalfPointDiceAfter(hitDieSize, 1, AveragedHalfPointHitDice);
                break;
            case HPCalculationMode.Maximum:
                dieResult = hitDieSize;
                break;
            default:
                dieResult = UnityEngine.Random.Range(1, hitDieSize + 1);
                Debug.LogWarning($"[HP] Unknown HP mode {mode}; rolling instead.");
                break;
        }

        int hpGain = ClassProgression.HitPointsForHitDie(dieResult, conMod);
        Debug.Log($"[HP] Mode={mode} | {dieResult} on d{hitDieSize} + {conMod} CON = {hpGain} HP (minimum 1)");
        return hpGain;
    }

    private static bool IsValidNaturalAttack(NaturalAttackDefinition attack)
    {
        return attack != null && attack.DamageDice > 0 && attack.DamageCount > 0;
    }

    public bool HasNaturalAttacks => NaturalAttacks != null && NaturalAttacks.Any(IsValidNaturalAttack);

    public List<NaturalAttackDefinition> GetValidNaturalAttacks() => ValidNaturalAttacksOf(NaturalAttacks);

    /// <summary>The attacks of a creature's list that deal damage; empty without a list.</summary>
    internal static List<NaturalAttackDefinition> ValidNaturalAttacksOf(List<NaturalAttackDefinition> attacks)
    {
        if (attacks == null || attacks.Count == 0)
            return new List<NaturalAttackDefinition>();

        return attacks.Where(IsValidNaturalAttack).ToList();
    }

    public NaturalAttackDefinition GetPrimaryNaturalAttack() => PrimaryNaturalAttackOf(NaturalAttacks);

    /// <summary>The primary attack of a creature's list, else its first; null without any.</summary>
    internal static NaturalAttackDefinition PrimaryNaturalAttackOf(List<NaturalAttackDefinition> attacks)
    {
        List<NaturalAttackDefinition> validAttacks = ValidNaturalAttacksOf(attacks);
        if (validAttacks.Count == 0)
            return null;

        for (int i = 0; i < validAttacks.Count; i++)
        {
            NaturalAttackDefinition attack = validAttacks[i];
            if (attack.IsPrimary)
                return attack;
        }

        return validAttacks[0];
    }

    public int GetNaturalAttackBonus(NaturalAttackDefinition attack)
    {
        // Strength, or Dexterity without a Strength score, as the roll adds it (MM p.312; CRE-044).
        if (!IsValidNaturalAttack(attack))
            return BaseAttackBonus + MeleeAttackAbilityModifier + SizeModifier;

        // Weapon Focus and Greater Weapon Focus that name this natural weapon (combat basics step 4, CHR-008; MM p.283).
        return BaseAttackBonus + GetNaturalAttackSequencePenalty(attack) + MeleeAttackAbilityModifier + SizeModifier
            + FeatManager.GetWeaponFocusBonus(this, attack.Name);
    }

    /// <summary>
    /// Attack penalty for a natural attack's place in the routine: 0 for a primary attack; -5 for a
    /// secondary attack, or -2 with the Multiattack feat (MM p.312 Natural Weapons, MM p.304 Multiattack).
    /// The same penalty applies to a maneuver that replaces that natural attack (CMB-102).
    /// </summary>
    public int GetNaturalAttackSequencePenalty(NaturalAttackDefinition attack)
    {
        if (!IsValidNaturalAttack(attack) || attack.IsPrimary)
            return 0;
        return HasFeat("Multiattack") ? -2 : -5;
    }

    /// <summary>
    /// The natural attack at this place of the innate natural-attack sequence: the valid natural
    /// attacks in list order, each repeated by its Count (claw, claw, bite is indices 0, 1, 2).
    /// Null when the index is out of range. The order FullAttack and the attack-sequence steps use.
    /// </summary>
    public NaturalAttackDefinition GetNaturalAttackAtSequenceIndex(int sequenceIndex)
    {
        if (sequenceIndex < 0)
            return null;

        List<NaturalAttackDefinition> validAttacks = GetValidNaturalAttacks();
        int currentIndex = 0;
        for (int i = 0; i < validAttacks.Count; i++)
        {
            int count = Mathf.Max(1, validAttacks[i].Count);
            if (sequenceIndex < currentIndex + count)
                return validAttacks[i];
            currentIndex += count;
        }

        return null;
    }

    public DamageBonusSource GetDefaultNaturalAttackDamageSource(NaturalAttackDefinition attack)
    {
        if (!IsValidNaturalAttack(attack))
            return DamageBonusSource.None;

        if (!attack.IsPrimary)
            return DamageBonusSource.StrengthHalf;

        return GetTotalNaturalAttackCount() == 1
            ? DamageBonusSource.StrengthOneAndHalf
            : DamageBonusSource.Strength;
    }

    public int GetNaturalAttackDamageBonus(NaturalAttackDefinition attack)
    {
        if (!IsValidNaturalAttack(attack))
            return 0;

        return attack.GetDamageBonus(STRMod);
    }

    public void GetScaledNaturalAttackDamage(NaturalAttackDefinition attack, out int damageCount, out int damageDice)
        => ScaleNaturalAttackDamage(attack, BaseSizeCategory, CurrentSizeCategory, out damageCount, out damageDice);

    /// <summary>The dice of <paramref name="attack"/>, written for a creature of size <paramref name="from"/>, at size <paramref name="to"/>.</summary>
    internal static void ScaleNaturalAttackDamage(NaturalAttackDefinition attack, global::SizeCategory from, global::SizeCategory to, out int damageCount, out int damageDice)
    {
        int baseCount = attack != null ? Mathf.Max(1, attack.DamageCount) : 1;
        int baseDice = attack != null ? Mathf.Max(1, attack.DamageDice) : 1;

        if (!WeaponDamageScaler.TryScaleDamageDice(baseCount, baseDice, from, to, out damageCount, out damageDice))
        {
            damageCount = baseCount;
            damageDice = baseDice;
        }
    }

    public int GetTotalNaturalAttackCount()
    {
        int total = 0;
        List<NaturalAttackDefinition> validAttacks = GetValidNaturalAttacks();
        for (int i = 0; i < validAttacks.Count; i++)
            total += Mathf.Max(1, validAttacks[i].Count);

        return total;
    }

    public void SetNaturalAttacks(IEnumerable<NaturalAttackDefinition> attacks)
    {
        NaturalAttacks = attacks != null
            ? attacks.Where(IsValidNaturalAttack)
                .Select(a =>
                {
                    NaturalAttackDefinition clone = a.Clone();
                    clone.Count = Mathf.Max(1, clone.Count);
                    return clone;
                })
                .ToList()
            : new List<NaturalAttackDefinition>();
    }

    public void SetRakeAttack(NaturalAttackDefinition attack)
    {
        if (attack == null)
        {
            RakeAttack = null;
            return;
        }

        RakeAttack = attack.Clone();
        RakeAttack.Count = Mathf.Max(1, RakeAttack.Count);
    }

    public NaturalAttackDefinition GetRakeAttackDefinition()
    {
        if (!HasRake || RakeAttack == null || !IsValidNaturalAttack(RakeAttack))
            return null;

        return RakeAttack;
    }

    public void AddSpecialAbility(string trait)
    {
        if (string.IsNullOrWhiteSpace(trait))
            return;

        if (SpecialAbilities == null)
            SpecialAbilities = new List<string>();

        for (int i = 0; i < SpecialAbilities.Count; i++)
        {
            if (string.Equals(SpecialAbilities[i], trait, System.StringComparison.OrdinalIgnoreCase))
                return;
        }

        SpecialAbilities.Add(trait);
    }

    public string GetSpecialAbilitiesSummary()
    {
        var traits = new List<string>();
        if (HasImprovedGrab) traits.Add("Improved Grab");
        if (HasPounce) traits.Add("Pounce");
        if (HasRake) traits.Add("Rake");
        if (HasScent) traits.Add("Scent");
        if (IsMindless) traits.Add("Mindless (Intelligence —)");

        if (HasTemplateSmiteEvil)
            traits.Add(TemplateSmiteUsed ? "Smite Evil (used)" : "Smite Evil 1/day");
        if (HasTemplateSmiteGood)
            traits.Add(TemplateSmiteUsed ? "Smite Good (used)" : "Smite Good 1/day");

        if (SpellResistance > 0)
            traits.Add($"SR {SpellResistance}");

        string mitigationSummary = GetMitigationSummaryString();
        if (!string.IsNullOrWhiteSpace(mitigationSummary))
            traits.Add(mitigationSummary);

        if (Immunities != null)
        {
            foreach (string immunityTrait in Immunities.GetDisplayTraits())
            {
                if (!string.IsNullOrWhiteSpace(immunityTrait))
                    traits.Add(immunityTrait);
            }
        }

        if (SpecialAbilities != null)
        {
            for (int i = 0; i < SpecialAbilities.Count; i++)
            {
                string trait = SpecialAbilities[i];
                if (string.IsNullOrWhiteSpace(trait))
                    continue;

                bool duplicate = false;
                for (int t = 0; t < traits.Count; t++)
                {
                    if (string.Equals(traits[t], trait, System.StringComparison.OrdinalIgnoreCase))
                    {
                        duplicate = true;
                        break;
                    }
                }

                if (!duplicate)
                    traits.Add(trait);
            }
        }

        return traits.Count > 0 ? string.Join(", ", traits) : string.Empty;
    }

    public void ApplyMindlessTrait(bool isMindless)
    {
        IsMindless = isMindless;
        if (IsMindless)
        {
            INT = NO_SCORE;
            BaseINT = NO_SCORE;

            // Mindless creatures have no Intelligence score, so existing INT damage/drain is irrelevant.
            AbilityScoreDamage.HealDamage(AbilityType.INT, int.MaxValue);
            AbilityScoreDamage.RemoveDrain(AbilityType.INT, int.MaxValue);

            if (Immunities == null)
                Immunities = new CreatureImmunities();
            Immunities.immuneToMindAffecting = true;
        }
    }

    public bool IsImmuneToMindAffecting()
    {
        if (Immunities != null && Immunities.immuneToMindAffecting)
            return true;

        if (IsMindless)
            return true;

        string creatureType = string.IsNullOrWhiteSpace(CreatureType)
            ? string.Empty
            : CreatureType.Trim().ToLowerInvariant();

        return creatureType == "undead"
            || creatureType == "construct"
            || creatureType == "ooze"
            || creatureType == "plant"
            || creatureType == "vermin";
    }

    public bool IsImmuneToPoison()
    {
        if (Immunities != null && Immunities.immuneToPoison)
            return true;
        if (WondrousPoisonImmunity)
            return true;
        if (HasVenomImmunity) // druid 9 (PHB p.37)
            return true;

        string creatureType = string.IsNullOrWhiteSpace(CreatureType)
            ? string.Empty
            : CreatureType.Trim().ToLowerInvariant();

        return creatureType == "undead"
            || creatureType == "construct"
            || creatureType == "ooze"
            || creatureType == "elemental"
            || creatureType == "plant";
    }

    public bool IsImmuneToDisease()
    {
        if (Immunities != null && Immunities.immuneToDisease)
            return true;
        if (WondrousDiseaseImmunity)
            return true;
        // Divine Health (Ex): a paladin of 3rd level or higher (PHB p.44; CHR-020).
        if (HasDivineHealth)
            return true;

        string creatureType = string.IsNullOrWhiteSpace(CreatureType)
            ? string.Empty
            : CreatureType.Trim().ToLowerInvariant();

        return creatureType == "undead"
            || creatureType == "construct"
            || creatureType == "ooze"
            || creatureType == "elemental";
    }

    public bool IsSkillBlockedByMindless(string skillName, Skill skill = null)
    {
        if (!IsMindless)
            return false;

        if (skill != null && skill.KeyAbility == AbilityType.INT)
            return true;

        if (string.IsNullOrWhiteSpace(skillName))
            return false;

        string normalized = skillName.Trim().ToLowerInvariant();
        return normalized == "bluff"
            || normalized == "diplomacy"
            || normalized == "sense motive"
            || normalized == "sense_motive"
            || normalized == "use magic device"
            || normalized == "use_magic_device"
            || normalized == "decipher script"
            || normalized == "decipher_script"
            || normalized == "forgery"
            || normalized == "disable device"
            || normalized == "disable_device"
            || normalized == "search"
            || normalized == "knowledge"
            || normalized.StartsWith("knowledge(")
            || normalized.StartsWith("knowledge_");
    }

    public string GetMindlessSkillRestrictionMessage(string skillName)
    {
        return $"{CharacterName} is mindless and cannot use {skillName}.";
    }

    public string GetNaturalAttackSummary()
    {
        List<NaturalAttackDefinition> validAttacks = GetValidNaturalAttacks();
        if (validAttacks.Count == 0)
            return string.Empty;

        var entries = new List<string>();
        for (int i = 0; i < validAttacks.Count; i++)
        {
            NaturalAttackDefinition attack = validAttacks[i];
            int count = Mathf.Max(1, attack.Count);
            string attackName = string.IsNullOrWhiteSpace(attack.Name) ? "Natural attack" : attack.Name;
            string displayName = count > 1 ? $"{count} {attackName}s" : attackName;
            int attackBonus = GetNaturalAttackBonus(attack);
            int damageBonus = GetNaturalAttackDamageBonus(attack);
            GetScaledNaturalAttackDamage(attack, out int scaledDamageCount, out int scaledDamageDice);
            string damageBonusPart = damageBonus != 0 ? FormatMod(damageBonus) : string.Empty;
            entries.Add($"{displayName} {FormatMod(attackBonus)} ({scaledDamageCount}d{scaledDamageDice}{damageBonusPart})");
        }

        return string.Join(", ", entries);
    }

    // ========== COMBAT METHODS ==========

    /// <summary>
    /// Roll a d20 + total attack bonus vs target AC.
    /// Natural 20 always hits, natural 1 always misses (D&D 3.5 rules).
    /// </summary>
    public (bool hit, int roll, int total) RollToHit(int targetAC)
    {
        int roll = DiceRoller.D20(); // 1-20
        roll = ApplyLuckReroll(roll, "attack roll");
        int total = roll + AttackBonus;

        // Natural 20 always hits, natural 1 always misses
        bool hit;
        if (roll == 20) hit = true;
        else if (roll == 1) hit = false;
        else hit = total >= targetAC;

        return (hit, roll, total);
    }

    /// <summary>
    /// Roll a d20 + total attack bonus + flanking bonus vs target AC.
    /// </summary>
    public (bool hit, int roll, int total) RollToHitWithFlanking(int targetAC, int flankingBonus)
    {
        int roll = DiceRoller.D20();
        roll = ApplyLuckReroll(roll, "attack roll");
        int total = roll + AttackBonus + flankingBonus;

        bool hit;
        if (roll == 20) hit = true;
        else if (roll == 1) hit = false;
        else hit = total >= targetAC;

        return (hit, roll, total);
    }

    /// <summary>
    /// Roll d20 + a specific total attack modifier (for iterative attacks, TWF, etc.) vs target AC.
    /// </summary>
    /// <param name="totalAttackMod">The total attack modifier to add to the d20 roll</param>
    /// <param name="targetAC">Target's Armor Class</param>
    public (bool hit, int roll, int total) RollToHitWithMod(int totalAttackMod, int targetAC)
    {
        int roll = DiceRoller.D20();
        roll = ApplyLuckReroll(roll, "attack roll");
        int total = roll + totalAttackMod;

        bool hit;
        if (roll == 20) hit = true;
        else if (roll == 1) hit = false;
        else hit = total >= targetAC;

        return (hit, roll, total);
    }

    /// <summary>
    /// Roll weapon damage: (BaseDamageCount)d(BaseDamageDice) + STR modifier + BonusDamage.
    /// Minimum 1 damage on a hit (D&D 3.5 rule).
    /// </summary>
    public int RollDamage()
    {
        int total = 0;
        for (int i = 0; i < BaseDamageCount; i++)
        {
            total += UnityEngine.Random.Range(1, BaseDamageDice + 1);
        }
        total += STRMod + BonusDamage + EffectWeaponDamageBonus;
        return Mathf.Max(1, total); // Minimum 1 damage on a hit
    }

    /// <summary>
    /// Roll damage for a specific weapon with a specific STR modifier fraction.
    /// Used for off-hand attacks (half STR) and two-handed (1.5x STR).
    /// </summary>
    /// <param name="damageDice">Sides of the damage die</param>
    /// <param name="damageCount">Number of dice</param>
    /// <param name="bonusDamage">Flat bonus damage from weapon</param>
    /// <param name="strMultiplier">STR mod multiplier (1.0 for main hand, 0.5 for off-hand)</param>
    public int RollDamageWithWeapon(int damageDice, int damageCount, int bonusDamage, float strMultiplier)
    {
        int total = 0;
        for (int i = 0; i < damageCount; i++)
        {
            total += UnityEngine.Random.Range(1, damageDice + 1);
        }
        int strBonus = ApplyStrengthDamageMultiplier(STRMod, strMultiplier);
        total += strBonus + bonusDamage;
        return Mathf.Max(1, total);
    }

    // ========== CRITICAL HIT METHODS (D&D 3.5) ==========

    /// <summary>
    /// Check if a natural d20 roll threatens a critical hit given the weapon's threat range.
    /// Natural 20 is always a threat regardless of weapon.
    /// </summary>
    /// <param name="naturalRoll">The natural d20 roll (1-20)</param>
    /// <param name="critThreatMin">Minimum roll to threaten (e.g. 19 for 19-20 range, 20 for 20 only)</param>
    public static bool IsCritThreat(int naturalRoll, int critThreatMin)
    {
        if (naturalRoll == 20) return true; // Natural 20 always threatens
        int threatMin = critThreatMin > 0 ? critThreatMin : 20;
        return naturalRoll >= threatMin;
    }

    /// <summary>
    /// Roll a confirmation roll for a critical hit threat.
    /// Uses the same attack modifier as the original attack, rolled against the same AC.
    /// </summary>
    /// <param name="totalAttackMod">Total attack modifier (same as original attack)</param>
    /// <param name="targetAC">Target's Armor Class</param>
    /// <returns>(confirmed, naturalRoll, total) - confirmed is true if the crit is confirmed</returns>
    public (bool confirmed, int roll, int total) RollCritConfirmation(int totalAttackMod, int targetAC)
    {
        int roll = DiceRoller.D20();
        int total = roll + totalAttackMod;

        // Natural 20 on confirmation always confirms; natural 1 always fails confirmation
        bool confirmed;
        if (roll == 20) confirmed = true;
        else if (roll == 1) confirmed = false;
        else confirmed = total >= targetAC;

        return (confirmed, roll, total);
    }

    /// <summary>
    /// The energy type (acid, cold, electricity, fire or sonic) of the last energy damage this creature took this
    /// encounter, before any mitigation; null when none. A fact the creature saw, kept for the AI's choices (the energy a
    /// Resist Energy guards against, AiCastChoiceHeuristics; batch 11 step 22). No rule reads it. Cleared between
    /// encounters (GameManager.ResetCombatStateForNextEncounter); a new creature gets new stats.
    /// </summary>
    public DamageType? LastEnergyDamageTaken;

    private static readonly DamageType[] EnergyDamageTypes =
        { DamageType.Fire, DamageType.Cold, DamageType.Acid, DamageType.Electricity, DamageType.Sonic };

    private void RecordEnergyDamageTaken(HashSet<DamageType> types)
    {
        if (types == null)
            return;
        for (int i = 0; i < EnergyDamageTypes.Length; i++)
            if (types.Contains(EnergyDamageTypes[i]))
            {
                LastEnergyDamageTaken = EnergyDamageTypes[i];
                return;
            }
    }

    /// <summary>
    /// The damage reduction that applies to a hit of <paramref name="packet"/> (<see cref="PickDamageReduction"/>): the
    /// highest amount among the entries the packet does not bypass, and the flags the pipeline's Protection from Arrows
    /// notes read.
    /// </summary>
    public struct DamageReductionPick
    {
        /// <summary>The highest applicable amount (0: none applies).</summary>
        public int Amount;
        /// <summary>That amount is a ranged-only entry (Protection from Arrows, PHB p.266).</summary>
        public bool BestWasRangedOnly;
        /// <summary>The creature has a ranged-only entry.</summary>
        public bool HasRangedOnly;
        /// <summary>A ranged-only entry was bypassed by the packet's tags.</summary>
        public bool RangedOnlyBypassed;
        /// <summary>A ranged-only entry was bypassed and the packet is magic.</summary>
        public bool RangedOnlyBypassedByMagic;
    }

    /// <summary>
    /// The damage reduction rule of <see cref="ApplyIncomingDamage"/> (MM p.307, DMG p.291), pure: DR
    /// applies only to a weapon or natural attack (a ranged-only entry only to a ranged one), an entry is bypassed when the
    /// packet carries any of its bypass tags (the weapon's material, magic, alignment or damage form), and the best
    /// remaining amount applies (DRs do not stack). The pipeline and the AI's estimate (<see cref="EstimateDamageAfterMitigation"/>,
    /// AI-091) both read it, so the estimate never drifts from the rule. Nothing changed.
    /// </summary>
    public DamageReductionPick PickDamageReduction(DamagePacket packet)
    {
        var pick = new DamageReductionPick();
        if (packet == null || DamageReductions == null)
            return pick;
        bool sourceCountsAsWeapon = packet.Source == AttackSource.Weapon || packet.Source == AttackSource.Natural;
        for (int i = 0; i < DamageReductions.Count; i++)
        {
            var dr = DamageReductions[i];
            if (dr == null || dr.Amount <= 0) continue;

            if (dr.AppliesToRangedOnly)
            {
                pick.HasRangedOnly = true;
                if (!(packet.IsRanged && sourceCountsAsWeapon))
                    continue;
            }
            else if (!sourceCountsAsWeapon)
            {
                continue;
            }

            bool bypassed = (dr.BypassAnyTag != DamageBypassTag.None) && ((packet.AttackTags & dr.BypassAnyTag) != 0);
            if (dr.AppliesToRangedOnly && bypassed)
            {
                pick.RangedOnlyBypassed = true;
                if ((packet.AttackTags & DamageBypassTag.Magic) != 0)
                    pick.RangedOnlyBypassedByMagic = true;
            }

            if (!bypassed && dr.Amount > pick.Amount)
            {
                pick.Amount = dr.Amount;
                pick.BestWasRangedOnly = dr.AppliesToRangedOnly;
            }
        }
        return pick;
    }

    /// <summary>
    /// The resistance rule of <see cref="ApplyIncomingDamage"/> (MM p.314), pure: the highest typed resistance among
    /// <paramref name="types"/> (<see cref="DamageResistances"/>) or the Resist Energy spell's (PHB p.272), whichever is
    /// higher. Read by the pipeline and the AI's estimate (<see cref="EstimateDamageAfterMitigation"/>, AI-091).
    /// </summary>
    public int GetResistanceAgainst(HashSet<DamageType> types, out int typedResistance, out int resistEnergyResistance,
        out DamageType resistEnergyTypeMatched)
    {
        if (TruthProbe.On) TruthProbe.Read(this, TruthKind.Defense);
        typedResistance = 0;
        if (types != null && DamageResistances != null)
        {
            foreach (var type in types)
            {
                for (int i = 0; i < DamageResistances.Count; i++)
                {
                    var entry = DamageResistances[i];
                    if (entry != null && entry.Type == type)
                        typedResistance = Mathf.Max(typedResistance, entry.Amount);
                }
            }
        }

        resistEnergyResistance = GetResistEnergyResistanceForTypes(types, out resistEnergyTypeMatched);
        return Mathf.Max(typedResistance, resistEnergyResistance);
    }

    /// <summary>
    /// The swarm trait's weapon immunity rule of <see cref="ApplyIncomingDamage"/> (MM p.315-316), pure: a creature
    /// immune to weapon damage takes none from a weapon packet unless the packet carries fire. Read by the pipeline and
    /// the AI's estimate (<see cref="IsDamageNegatedByImmunity"/>, AI-091).
    /// </summary>
    public bool IsImmuneToWeaponPacket(DamagePacket packet)
        => packet != null && Immunities != null && Immunities.immuneToWeaponDamage && packet.Source == AttackSource.Weapon
           && (packet.Types == null || !packet.Types.Contains(DamageType.Fire));

    /// <summary>
    /// The typed immunity rule of <see cref="ApplyIncomingDamage"/>, pure: the first of <paramref name="types"/> this
    /// creature is immune to (<see cref="DamageImmunities"/> or <see cref="CreatureImmunities.IsImmuneTo"/>); any match
    /// negates the whole hit. Read by the pipeline and the AI's estimate (<see cref="IsDamageNegatedByImmunity"/>).
    /// </summary>
    public bool TryGetTypedImmunity(HashSet<DamageType> types, out DamageType immuneType)
    {
        if (TruthProbe.On) TruthProbe.Read(this, TruthKind.Defense);
        immuneType = DamageType.Untyped;
        if (types == null)
            return false;
        foreach (var type in types)
        {
            if ((DamageImmunities != null && DamageImmunities.Contains(type)) || (Immunities != null && Immunities.IsImmuneTo(type)))
            {
                immuneType = type;
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// The creature has any entry the AI's estimate reads (<see cref="DamageReductions"/>, <see cref="DamageResistances"/>,
    /// an active Resist Energy, <see cref="DamageImmunities"/>, a typed or the swarm's weapon immunity in
    /// <see cref="Immunities"/>), so <see cref="EstimateDamageAfterMitigation"/> or <see cref="FlatMitigationAgainst"/> may
    /// take something off; without one every hit estimate is the raw value (AI-091).
    /// </summary>
    public bool HasDamageMitigation
        => (DamageReductions != null && DamageReductions.Count > 0)
           || (DamageResistances != null && DamageResistances.Count > 0)
           || (ActiveResistEnergyEffects != null && ActiveResistEnergyEffects.Count > 0)
           || (DamageImmunities != null && DamageImmunities.Count > 0)
           || (Immunities != null && (Immunities.immuneToWeaponDamage || Immunities.immuneToFire || Immunities.immuneToCold
               || Immunities.immuneToElectricity || Immunities.immuneToAcid || Immunities.immuneToSonic || Immunities.immuneToForce
               || Immunities.immuneToPositive || Immunities.immuneToNegative));

    /// <summary>
    /// A hit of <paramref name="packet"/> does no damage to this creature by immunity: the swarm's weapon immunity
    /// (<see cref="IsImmuneToWeaponPacket"/>) or a typed immunity (<see cref="TryGetTypedImmunity"/>), the pipeline's
    /// steps 0 and 1. Pure; for the AI's estimate (AI-091).
    /// </summary>
    public bool IsDamageNegatedByImmunity(DamagePacket packet)
        => packet != null && (IsImmuneToWeaponPacket(packet) || TryGetTypedImmunity(EstimateTypes(packet), out _));

    /// <summary>
    /// An estimate for the AI (AI-091; never a rule): the flat amount this creature takes off every hit of
    /// <paramref name="packet"/>, its resistance (<see cref="GetResistanceAgainst"/>) plus its damage reduction
    /// (<see cref="PickDamageReduction"/>, a ranged-only entry capped by Protection from Arrows' remaining pool); the
    /// pipeline takes them off each hit in turn, each to a minimum of 0, so one hit of d points deals max(0, d - amount).
    /// Immunity is separate (<see cref="IsDamageNegatedByImmunity"/>); Protection from Energy, Fire Shield, hardness and
    /// the Stoneskin pool are left out. Pure: nothing changed, no pool spent.
    /// </summary>
    public int FlatMitigationAgainst(DamagePacket packet)
    {
        if (packet == null)
            return 0;
        int resistance = Mathf.Max(0, GetResistanceAgainst(EstimateTypes(packet), out _, out _, out _));
        DamageReductionPick dr = PickDamageReduction(packet);
        int amount = dr.Amount;
        if (amount > 0 && dr.BestWasRangedOnly)
        {
            ProtectionFromArrowsEffectData protection = ActiveProtectionFromArrowsEffect;
            amount = protection == null ? 0 : Mathf.Min(amount, protection.RemainingAbsorptionPool);
        }
        return resistance + Mathf.Max(0, amount);
    }

    /// <summary>
    /// An estimate for the AI (AI-091; never a rule): one hit of <paramref name="hitDamage"/> points of
    /// <paramref name="packet"/> after this creature's immunity (0), resistance and damage reduction
    /// (<see cref="FlatMitigationAgainst"/>), at least 0; <paramref name="hitDamage"/> unchanged when nothing applies.
    /// Exact for one whole hit (DamagePacketRulesTests pins it to the pipeline); for a hit's expected damage over its
    /// dice, AttackValue.ExpectedHitAfterReduction reduces each roll instead. Pure.
    /// </summary>
    public float EstimateDamageAfterMitigation(float hitDamage, DamagePacket packet)
    {
        if (hitDamage <= 0f || packet == null)
            return hitDamage;
        if (IsDamageNegatedByImmunity(packet))
            return 0f;
        int amount = FlatMitigationAgainst(packet);
        return amount > 0 ? Mathf.Max(0f, hitDamage - amount) : hitDamage;
    }

    /// <summary>The packet's types as the pipeline reads them (untyped when it has none).</summary>
    private static HashSet<DamageType> EstimateTypes(DamagePacket packet)
        => packet.Types != null && packet.Types.Count > 0 ? packet.Types : new HashSet<DamageType> { DamageType.Untyped };

    /// <summary>
    /// Apply incoming damage through the full mitigation pipeline:
    /// immunity -> typed resistance -> DR (weapon damage only) -> HP/Temp HP.
    /// Then whoever sees the creature remembers what came of it (OutcomeRecorder, batch 17 step 14; no rule reads that).
    /// </summary>
    public DamageResolutionResult ApplyIncomingDamage(int amount, DamagePacket packet)
    {
        DamageResolutionResult result = ResolveIncomingDamage(amount, packet);
        OutcomeRecorder.OnDamage(OwnerCharacter, packet, result);
        return result;
    }

    private DamageResolutionResult ResolveIncomingDamage(int amount, DamagePacket packet)
    {
        var result = new DamageResolutionResult
        {
            RawDamage = Mathf.Max(0, amount),
            DamageAfterImmunity = Mathf.Max(0, amount),
            DamageAfterResistance = Mathf.Max(0, amount),
            FinalDamage = Mathf.Max(0, amount)
        };

        if (result.RawDamage <= 0)
            return result;

        if (packet == null)
            packet = new DamagePacket
            {
                RawDamage = result.RawDamage,
                Source = AttackSource.Other,
                IsRanged = false,
                SourceName = "damage"
            };

        if (packet.Types == null || packet.Types.Count == 0)
            packet.Types = new HashSet<DamageType> { DamageType.Untyped };

        // ── Resilient Sphere damage interception (PHB p.263) ──
        // Now handled as an area effect. Check if this character is inside a sphere.
        // Damage from sources outside the sphere is completely blocked.
        // NOTE: The caller (CombatFlowService, etc.) should check DoesSphereBlockInteraction
        // before reaching this point, but we add a safety net here.
        // We cannot check the attacker here, so this is a fallback that blocks ALL damage
        // if the character is inside a sphere. The proper sphere-boundary check is done upstream.

        // Swarm trait immunity: weapon attacks do no damage unless the weapon attack is fire-based.
        if (IsImmuneToWeaponPacket(packet))
        {
            DamageType firstType = DamageType.Untyped;
            foreach (DamageType type in packet.Types)
            {
                firstType = type;
                break;
            }

            result.ImmunityTriggered = true;
            result.ImmuneToWeapons = true;
            result.ImmunityType = firstType;
            result.DamageAfterImmunity = 0;
            result.DamageAfterResistance = 0;
            result.FinalDamage = 0;
            result.Notes.Add("Immune to weapon damage.");
            TakeDamage(0);
            return result;
        }

        RecordEnergyDamageTaken(packet.Types);

        // 1) Immunity check: any matching type negates all damage
        if (TryGetTypedImmunity(packet.Types, out DamageType immuneType))
        {
            result.ImmunityTriggered = true;
            result.ImmunityType = immuneType;
            result.DamageAfterImmunity = 0;
            result.DamageAfterResistance = 0;
            result.FinalDamage = 0;
            TakeDamage(0);
            return result;
        }

        // 2a) Protection from Energy: absorbs energy damage BEFORE resistance
        //     Per PHB p.266: Protection from Energy absorbs first, then Resist Energy applies to remainder.
        int damageAfterProtection = result.DamageAfterImmunity;
        int totalProtAbsorbed = 0;
        bool anyProtDischarged = false;

        if (ActiveProtectionFromEnergyEffects != null && ActiveProtectionFromEnergyEffects.Count > 0)
        {
            foreach (DamageType type in packet.Types)
            {
                if (damageAfterProtection <= 0) break;

                int absorbed = AbsorbDamageWithProtectionFromEnergy(damageAfterProtection, type, out bool discharged, out int remainingPool);
                if (absorbed > 0)
                {
                    totalProtAbsorbed += absorbed;
                    damageAfterProtection -= absorbed;
                    string typeLabel = DamageTextUtils.GetDamageTypeDisplay(type);

                    if (discharged)
                    {
                        anyProtDischarged = true;
                        result.Notes.Add($"Protection from Energy ({typeLabel}) absorbs {absorbed} damage — discharged!");
                    }
                    else
                    {
                        result.Notes.Add($"Protection from Energy ({typeLabel}) absorbs {absorbed} damage ({remainingPool} pts remaining)");
                    }
                }
            }
        }

        result.ProtectionFromEnergyAbsorbed = totalProtAbsorbed;
        result.DamageAfterProtectionFromEnergy = Mathf.Max(0, damageAfterProtection);
        result.ProtectionFromEnergyDischarged = anyProtDischarged;

        // 2b) Resistance check: use highest resistance among matching damage types
        //     Applied to damage remaining AFTER Protection from Energy
        int damageForResistance = result.DamageAfterProtectionFromEnergy;
        int finalResistance = GetResistanceAgainst(packet.Types, out int typedResistance, out int resistEnergyResistance,
            out DamageType resistEnergyTypeMatched);

        result.ResistanceApplied = Mathf.Min(damageForResistance, Mathf.Max(0, finalResistance));
        result.DamageAfterResistance = Mathf.Max(0, damageForResistance - result.ResistanceApplied);

        if (resistEnergyResistance > 0 && resistEnergyResistance >= typedResistance && resistEnergyTypeMatched != DamageType.Untyped && result.ResistanceApplied > 0)
        {
            string typeLabel = DamageTextUtils.GetDamageTypeDisplay(resistEnergyTypeMatched);
            result.Notes.Add($"{damageForResistance} {typeLabel} damage reduced to {result.DamageAfterResistance} by Resist Energy ({typeLabel} {resistEnergyResistance})");
        }

        // 2b) Fire Shield elemental damage reduction (PHB p.230)
        // Warm Shield: cold damage reduced by 50%. Chill Shield: fire damage reduced by 50%.
        // If the damage source allowed a save for half, the protected character takes 0 instead.
        if (FireShieldActive && result.DamageAfterResistance > 0 && packet.Types != null && packet.Types.Count > 0)
        {
            DamageType fireShieldReduceType = FireShieldIsWarm ? DamageType.Cold : DamageType.Fire;
            if (packet.Types.Contains(fireShieldReduceType))
            {
                int beforeFireShield = result.DamageAfterResistance;
                if (packet.SavedForHalf)
                {
                    // Save-for-half + Fire Shield 50% = 0 damage
                    result.DamageAfterResistance = 0;
                    string typeLabel = DamageTextUtils.GetDamageTypeDisplay(fireShieldReduceType);
                    string shieldName = FireShieldIsWarm ? "Warm Shield" : "Chill Shield";
                    result.Notes.Add($"{beforeFireShield} {typeLabel} damage negated by Fire Shield ({shieldName}) — save for half + 50% reduction = 0");
                }
                else
                {
                    // Normal 50% reduction
                    int reduced = beforeFireShield / 2;
                    result.DamageAfterResistance = beforeFireShield - reduced;
                    string typeLabel = DamageTextUtils.GetDamageTypeDisplay(fireShieldReduceType);
                    string shieldName = FireShieldIsWarm ? "Warm Shield" : "Chill Shield";
                    result.Notes.Add($"{beforeFireShield} {typeLabel} damage reduced to {result.DamageAfterResistance} by Fire Shield ({shieldName}, 50%)");
                }
            }
        }

        // 3) DR check: applies only to physical weapon-like attacks (weapon or natural)
        int drApplied = 0;
        bool hasRangedOnlyDr = false;
        bool bestDrWasRangedOnly = false;
        bool rangedOnlyDrBypassed = false;
        bool rangedOnlyDrBypassedByMagic = false;

        if (result.DamageAfterResistance > 0)
        {
            DamageReductionPick pick = PickDamageReduction(packet);
            hasRangedOnlyDr = pick.HasRangedOnly;
            bestDrWasRangedOnly = pick.BestWasRangedOnly;
            rangedOnlyDrBypassed = pick.RangedOnlyBypassed;
            rangedOnlyDrBypassedByMagic = pick.RangedOnlyBypassedByMagic;
            drApplied = Mathf.Min(result.DamageAfterResistance, pick.Amount);
        }

        if (hasRangedOnlyDr && packet.IsRanged && packet.Source == AttackSource.Spell)
        {
            string sourceName = string.IsNullOrWhiteSpace(packet.SourceName) ? "Spell attack" : packet.SourceName;
            result.Notes.Add($"{sourceName} bypasses Protection from Arrows (spell attack)");
        }

        if (bestDrWasRangedOnly)
        {
            ProtectionFromArrowsEffectData protectionData = ActiveProtectionFromArrowsEffect;
            if (protectionData == null || protectionData.RemainingAbsorptionPool <= 0)
            {
                drApplied = 0;
                if (protectionData != null && protectionData.RemainingAbsorptionPool <= 0)
                    TryDischargeProtectionFromArrows();
            }
            else if (drApplied > 0)
            {
                int poolBefore = protectionData.RemainingAbsorptionPool;
                int absorbed = Mathf.Min(drApplied, poolBefore);
                drApplied = absorbed;

                if (absorbed > 0)
                {
                    protectionData.CurrentAbsorbedDamage = Mathf.Min(protectionData.TotalAbsorptionPool, protectionData.CurrentAbsorbedDamage + absorbed);
                    protectionData.AttacksBlocked++;

                    int poolAfter = protectionData.RemainingAbsorptionPool;
                    result.Notes.Add($"{absorbed} damage absorbed ({poolAfter} remaining)");

                    if (poolAfter <= 0)
                    {
                        result.Notes.Add("Protection from Arrows discharged!");
                        TryDischargeProtectionFromArrows();
                    }
                }
            }
        }
        else if (rangedOnlyDrBypassed)
        {
            string sourceName = string.IsNullOrWhiteSpace(packet.SourceName) ? "ranged attack" : packet.SourceName;
            if (rangedOnlyDrBypassedByMagic)
                result.Notes.Add($"{sourceName} is magical and bypasses Protection from Arrows.");
        }

        if (drApplied > 0 && bestDrWasRangedOnly)
        {
            string sourceName = string.IsNullOrWhiteSpace(packet.SourceName) ? "ranged attack" : packet.SourceName;
            result.Notes.Add($"Protection from Arrows blocked {drApplied} damage from {sourceName}!");
        }

        // ── Stoneskin absorption tracking (PHB p.285) ──
        // Stoneskin grants DR 10/adamantine with an absorption pool (10/CL, max 150).
        // When the DR from Stoneskin blocks damage, that amount counts against the pool.
        // Once the pool is depleted, the spell is discharged.
        if (ActiveStoneskinEffect != null && drApplied > 0 && !bestDrWasRangedOnly)
        {
            // Check if the best DR that was applied is from Stoneskin
            // (i.e., bypass is Adamantine and the attack didn't have Adamantine tag)
            bool stoneskinDrWasBest = false;
            for (int i = 0; i < DamageReductions.Count; i++)
            {
                var dr = DamageReductions[i];
                if (dr == null || dr.Amount <= 0 || dr.AppliesToRangedOnly) continue;
                if (dr.BypassAnyTag == DamageBypassTag.Adamantine && dr.Amount == ActiveStoneskinEffect.DamageReductionAmount)
                {
                    bool bypassed = (packet.AttackTags & DamageBypassTag.Adamantine) != 0;
                    if (!bypassed)
                    {
                        stoneskinDrWasBest = true;
                        break;
                    }
                }
            }

            if (stoneskinDrWasBest)
            {
                int poolBefore = ActiveStoneskinEffect.RemainingAbsorptionPool;
                int stoneskinAbsorbed = Mathf.Min(drApplied, poolBefore);

                if (stoneskinAbsorbed > 0)
                {
                    ActiveStoneskinEffect.CurrentAbsorbedDamage += stoneskinAbsorbed;
                    ActiveStoneskinEffect.HitsBlocked++;

                    int poolAfter = ActiveStoneskinEffect.RemainingAbsorptionPool;
                    result.Notes.Add($"Stoneskin absorbs {stoneskinAbsorbed} ({poolAfter} remaining)");

                    if (poolAfter <= 0)
                    {
                        // If stoneskin absorbed less than what DR claimed, reduce drApplied
                        if (stoneskinAbsorbed < drApplied)
                        {
                            drApplied = stoneskinAbsorbed;
                        }
                        result.Notes.Add("Stoneskin discharged!");
                        TryDischargeStoneskin();
                    }
                }
                else if (poolBefore <= 0)
                {
                    // Pool already depleted, DR shouldn't have been counted from Stoneskin
                    drApplied = 0;
                    TryDischargeStoneskin();
                }
            }
        }

        result.DamageReductionApplied = drApplied;
        result.FinalDamage = Mathf.Max(0, result.DamageAfterResistance - drApplied);

        int hardness = 0;
        for (int i = 0; i < ActiveConditions.Count; i++)
        {
            StatusEffect active = ActiveConditions[i];
            if (active == null)
                continue;

            ConditionDefinition def = ConditionRules.GetDefinition(active.Type);
            if (def.Hardness > hardness)
                hardness = def.Hardness;
        }

        if (hardness > 0 && result.FinalDamage > 0)
        {
            int hardnessBlocked = Mathf.Min(result.FinalDamage, hardness);
            result.FinalDamage = Mathf.Max(0, result.FinalDamage - hardnessBlocked);
            result.DamageReductionApplied += hardnessBlocked;
            result.Notes.Add($"Hardness {hardness} blocked {hardnessBlocked}");
        }

        if (packet.IsNonlethal)
        {
            ApplyNonlethalDamage(result.FinalDamage);
            if (result.FinalDamage > 0)
                result.Notes.Add($"Applied {result.FinalDamage} nonlethal damage.");
        }
        else
        {
            TakeDamage(result.FinalDamage);
        }

        OwnerCharacter?.NotifyIncomingDamage(packet, result.FinalDamage);

        return result;
    }

    private void TryDischargeProtectionFromArrows()
    {
        if (ActiveProtectionFromArrowsEffect == null)
            return;

        ActiveProtectionFromArrowsEffect = null;

        CharacterController owner = OwnerCharacter;
        if (owner == null)
            return;

        StatusEffectManager statusMgr = owner.StatusEffectManager;
        if (statusMgr != null && statusMgr.HasEffect(SpellNames.PROTECTION_FROM_ARROWS))
            statusMgr.RemoveEffectsBySpellId(SpellNames.PROTECTION_FROM_ARROWS);

        if (GameManager.Instance != null && GameManager.Instance.CombatUI != null && owner.Stats != null)
            GameManager.Instance.CombatUI.ShowCombatLog(CombatLogHelper.Expired("🛡", $"Protection from Arrows discharged on {PartyLog.Who(owner)}!"));
    }

    private void TryDischargeStoneskin()
    {
        if (ActiveStoneskinEffect == null)
            return;

        ActiveStoneskinEffect = null;

        CharacterController owner = OwnerCharacter;
        if (owner == null)
            return;

        // Remove the DR entry that Stoneskin added
        RemoveDamageReduction(10, DamageBypassTag.Adamantine, false);

        StatusEffectManager statusMgr = owner.StatusEffectManager;
        if (statusMgr != null && statusMgr.HasEffect(SpellNames.STONESKIN))
            statusMgr.RemoveEffectsBySpellId(SpellNames.STONESKIN);

        if (GameManager.Instance != null && GameManager.Instance.CombatUI != null && owner.Stats != null)
            GameManager.Instance.CombatUI.ShowCombatLog(CombatLogHelper.Expired("🪨", $"Stoneskin discharged on {PartyLog.Who(owner)}! (absorption pool depleted)"));
    }

    /// <summary>
    /// Apply raw HP damage (already mitigated), clamping HP to -10 minimum.
    /// </summary>
    public void TakeDamage(int amount)
    {
        string ownerName = OwnerCharacter != null && OwnerCharacter.Stats != null ? OwnerCharacter.Stats.CharacterName : "<unknown>";
        int hpBefore = CurrentHP;
        int tempHpBefore = TempHP;
        Debug.Log($"[DeathFlow][TakeDamage] ENTER | target={ownerName} | incoming={amount} | hpBefore={hpBefore} | tempHpBefore={tempHpBefore} | isDeadBefore={IsDead}");

        // ── Shield Other damage sharing (PHB p.278) ──
        // If this character is protected by Shield Other, the caster takes half the damage.
        // The protected character takes the other half. This happens BEFORE temp HP absorption.
        if (ShieldOtherProtectedActive && ShieldOtherProtector != null
            && ShieldOtherProtector.Stats != null && amount > 0
            && !ShieldOtherProtector.Stats._isProcessingShieldOtherDamage)
        {
            int sharedDamage = amount / 2; // Half to protector (round down)
            int remainingDamage = amount - sharedDamage; // Other half to protected

            Debug.Log($"[ShieldOther] {ownerName} takes {amount} damage → sharing {sharedDamage} to protector {ShieldOtherProtector.Stats.CharacterName}, {remainingDamage} remains");

            // Apply shared damage to protector (prevent infinite recursion via flag)
            ShieldOtherProtector.Stats._isProcessingShieldOtherDamage = true;
            ShieldOtherProtector.Stats.TakeDamage(sharedDamage);
            ShieldOtherProtector.Stats._isProcessingShieldOtherDamage = false;

            amount = remainingDamage;

            if (amount <= 0)
            {
                Debug.Log($"[DeathFlow][TakeDamage] Shield Other absorbed all damage | target={ownerName}");
                return;
            }
        }

        // Temp HP absorbs damage first
        if (TempHP > 0 && amount > 0)
        {
            if (amount <= TempHP)
            {
                TempHP -= amount;
                Debug.Log($"[DeathFlow][TakeDamage] Temp HP fully absorbed damage | target={ownerName} | hpAfter={CurrentHP} | tempHpAfter={TempHP} | isDeadAfter={IsDead}");
                return;
            }
            else
            {
                amount -= TempHP;
                TempHP = 0;
                Debug.Log($"[DeathFlow][TakeDamage] Temp HP depleted | target={ownerName} | remainingDamage={amount}");
            }
        }

        CurrentHP = Mathf.Max(-10, CurrentHP - amount);

        // ── Ring of Regeneration death prevention (DMG p.232) ──
        // If wearer has regeneration, they cannot die from HP damage alone.
        // Clamp HP to -9 (one above the -10 death threshold).
        if (CurrentHP <= -10 && OwnerCharacter != null)
        {
            RegenerationEffect.CheckDeathPrevention(OwnerCharacter);
        }

        Debug.Log($"[DeathFlow][TakeDamage] EXIT | target={ownerName} | hpBefore={hpBefore} | hpAfter={CurrentHP} | finalApplied={Mathf.Max(0, hpBefore - CurrentHP)} | isDeadAfter={IsDead}");
    }

    /// <summary>
    /// Apply nonlethal damage. Nonlethal damage does not reduce HP directly,
    /// but contributes to staggered/unconscious state checks.
    /// </summary>
    public void ApplyNonlethalDamage(int amount)
    {
        if (amount <= 0)
            return;

        NonlethalDamage += amount;
    }

    /// <summary>
    /// Clears all accumulated nonlethal damage.
    /// </summary>
    public void ClearNonlethalDamage()
    {
        NonlethalDamage = 0;
    }

    /// <summary>Takes up to <paramref name="amount"/> off the nonlethal damage alone and returns how much; none from a petrified creature, as in <see cref="HealDamage"/>.</summary>
    public int HealNonlethalDamage(int amount)
    {
        int healed = HasNormalizedCondition(CombatConditionType.Petrified) ? 0 : Mathf.Clamp(amount, 0, NonlethalDamage);
        NonlethalDamage -= healed;
        return healed;
    }

    /// <summary>
    /// The level that natural healing counts by, of wounds by the night and of nonlethal damage by the hour (PHB p.146): the Hit Dice, each
    /// negative level one less (DMG p.293), and never less than 1. A level not taken yet does not count.
    /// </summary>
    public int NaturalHealingLevel => Mathf.Max(1, GetHitDice() - NegativeLevelCount);

    /// <summary>
    /// Heals wounds alone, up to the maximum, as natural healing does: no nonlethal damage first, no bleeding stopped. Returns how
    /// much; none for a petrified creature, as in <see cref="HealDamage"/>.
    /// </summary>
    public int HealLethalDamage(int amount)
    {
        int before = CurrentHP;
        if (amount <= 0 || before >= TotalMaxHP || HasNormalizedCondition(CombatConditionType.Petrified))
            return 0;
        CurrentHP = Mathf.Min(TotalMaxHP, before + amount);
        return CurrentHP - before;
    }

    /// <summary>
    /// Heal damage with D&D 3.5 nonlethal-first ordering.
    /// Healing removes nonlethal damage first, then restores lethal HP damage.
    /// Returns healed lethal HP and outputs removed nonlethal amount.
    /// Magical healing also stops a bleeding wound (MM p.238; BleedingRules), also at full hit points;
    /// <paramref name="magical"/> is false for a creature's own regeneration (MM p.314), which is no healing magic.
    /// </summary>
    public int HealDamage(int amount, out int nonlethalHealed, bool magical = true)
    {
        if (HasNormalizedCondition(CombatConditionType.Petrified))
        {
            nonlethalHealed = 0;
            return 0;
        }

        int remaining = Mathf.Max(0, amount);
        if (remaining <= 0)
        {
            nonlethalHealed = 0;
            return 0;
        }

        if (magical)
            BleedingRules.StopByHealingMagic(OwnerCharacter);

        nonlethalHealed = Mathf.Min(NonlethalDamage, remaining);
        if (nonlethalHealed > 0)
        {
            NonlethalDamage -= nonlethalHealed;
            remaining -= nonlethalHealed;
        }

        int hpBefore = CurrentHP;
        if (remaining > 0 && CurrentHP < TotalMaxHP)
            CurrentHP = Mathf.Min(TotalMaxHP, CurrentHP + remaining);
        if (magical && CurrentHP > hpBefore && CurrentHP < 0)
            StabilizedWithHelp = true;

        return Mathf.Max(0, CurrentHP - hpBefore);
    }

    public void SetResistEnergyEffect(ResistEnergyEffectData newEffect)
    {
        if (newEffect == null)
            return;

        if (ActiveResistEnergyEffects == null)
            ActiveResistEnergyEffects = new List<ResistEnergyEffectData>();

        DamageType incomingType = newEffect.ToDamageType();
        int existingIndex = -1;

        for (int i = 0; i < ActiveResistEnergyEffects.Count; i++)
        {
            ResistEnergyEffectData existing = ActiveResistEnergyEffects[i];
            if (existing == null || existing.ToDamageType() != incomingType)
                continue;

            if (existingIndex < 0)
                existingIndex = i;
        }

        // Same type: keep strongest. If equal strength, keep longer duration.
        if (existingIndex >= 0)
        {
            ResistEnergyEffectData existing = ActiveResistEnergyEffects[existingIndex];
            bool isStronger = newEffect.ResistanceAmount > existing.ResistanceAmount;
            bool isLongerEqualStrength = newEffect.ResistanceAmount == existing.ResistanceAmount
                && newEffect.DurationRemainingRounds > existing.DurationRemainingRounds;

            if (isStronger || isLongerEqualStrength)
            {
                existing.ResistanceAmount = newEffect.ResistanceAmount;
                existing.DurationRemainingRounds = newEffect.DurationRemainingRounds;
                existing.Caster = newEffect.Caster;
            }

            // Remove any duplicate entries of same type; keep canonical single entry.
            for (int i = ActiveResistEnergyEffects.Count - 1; i >= 0; i--)
            {
                if (i == existingIndex)
                    continue;

                ResistEnergyEffectData duplicate = ActiveResistEnergyEffects[i];
                if (duplicate != null && duplicate.ToDamageType() == incomingType)
                    ActiveResistEnergyEffects.RemoveAt(i);
            }

            return;
        }

        ActiveResistEnergyEffects.Add(newEffect);
    }

    public int GetResistEnergyResistanceForTypes(HashSet<DamageType> incomingTypes, out DamageType matchedType)
    {
        matchedType = DamageType.Untyped;
        if (incomingTypes == null || incomingTypes.Count == 0 || ActiveResistEnergyEffects == null || ActiveResistEnergyEffects.Count == 0)
            return 0;

        int resistance = 0;
        foreach (DamageType type in incomingTypes)
        {
            for (int i = 0; i < ActiveResistEnergyEffects.Count; i++)
            {
                ResistEnergyEffectData effect = ActiveResistEnergyEffects[i];
                if (effect == null || effect.ToDamageType() != type)
                    continue;

                if (effect.ResistanceAmount > resistance)
                {
                    resistance = effect.ResistanceAmount;
                    matchedType = type;
                }
            }
        }

        return Mathf.Max(0, resistance);
    }

    // ================================================================
    //  PROTECTION FROM ENERGY
    // ================================================================

    /// <summary>
    /// Sets a Protection from Energy effect. Same energy type replaces previous.
    /// Different energy types coexist independently.
    /// </summary>
    public void SetProtectionFromEnergyEffect(ProtectionFromEnergyEffectData newEffect)
    {
        if (newEffect == null)
            return;

        if (ActiveProtectionFromEnergyEffects == null)
            ActiveProtectionFromEnergyEffects = new List<ProtectionFromEnergyEffectData>();

        DamageType incomingType = newEffect.ToDamageType();

        // Replace existing protection of same energy type
        for (int i = ActiveProtectionFromEnergyEffects.Count - 1; i >= 0; i--)
        {
            ProtectionFromEnergyEffectData existing = ActiveProtectionFromEnergyEffects[i];
            if (existing != null && existing.ToDamageType() == incomingType)
                ActiveProtectionFromEnergyEffects.RemoveAt(i);
        }

        ActiveProtectionFromEnergyEffects.Add(newEffect);
    }

    /// <summary>
    /// Gets the active Protection from Energy effect for a specific damage type.
    /// Returns null if no active protection exists for that type.
    /// </summary>
    public ProtectionFromEnergyEffectData GetProtectionFromEnergy(DamageType type)
    {
        if (ActiveProtectionFromEnergyEffects == null || ActiveProtectionFromEnergyEffects.Count == 0)
            return null;

        for (int i = 0; i < ActiveProtectionFromEnergyEffects.Count; i++)
        {
            ProtectionFromEnergyEffectData effect = ActiveProtectionFromEnergyEffects[i];
            if (effect != null && effect.ToDamageType() == type && effect.IsActive)
                return effect;
        }

        return null;
    }

    /// <summary>
    /// Checks if the character has active Protection from Energy for any of the given damage types.
    /// </summary>
    public bool HasProtectionFromEnergy(HashSet<DamageType> types)
    {
        if (types == null || types.Count == 0 || ActiveProtectionFromEnergyEffects == null || ActiveProtectionFromEnergyEffects.Count == 0)
            return false;

        foreach (DamageType type in types)
        {
            if (GetProtectionFromEnergy(type) != null)
                return true;
        }
        return false;
    }

    /// <summary>
    /// Removes a Protection from Energy effect for a specific damage type.
    /// </summary>
    public void RemoveProtectionFromEnergy(DamageType type)
    {
        if (ActiveProtectionFromEnergyEffects == null)
            return;

        for (int i = ActiveProtectionFromEnergyEffects.Count - 1; i >= 0; i--)
        {
            ProtectionFromEnergyEffectData effect = ActiveProtectionFromEnergyEffects[i];
            if (effect != null && effect.ToDamageType() == type)
                ActiveProtectionFromEnergyEffects.RemoveAt(i);
        }
    }

    /// <summary>
    /// Absorbs energy damage through Protection from Energy.
    /// Returns the amount absorbed. Handles discharge when pool reaches 0.
    /// Must be called BEFORE energy resistance is applied.
    /// </summary>
    public int AbsorbDamageWithProtectionFromEnergy(int damage, DamageType type, out bool discharged, out int remaining)
    {
        discharged = false;
        remaining = 0;

        ProtectionFromEnergyEffectData effect = GetProtectionFromEnergy(type);
        if (effect == null || damage <= 0)
            return 0;

        int absorbed = effect.AbsorbDamage(damage);
        remaining = effect.RemainingAbsorptionPoints;
        discharged = effect.IsDischarged;

        if (discharged)
        {
            RemoveProtectionFromEnergy(type);
        }

        return absorbed;
    }

    public void AddDamageResistance(DamageType type, int amount)
    {
        if (amount <= 0) return;
        DamageResistances.Add(new DamageResistanceEntry { Type = type, Amount = amount });
    }

    public void RemoveDamageResistance(DamageType type, int amount)
    {
        for (int i = 0; i < DamageResistances.Count; i++)
        {
            var entry = DamageResistances[i];
            if (entry != null && entry.Type == type && entry.Amount == amount)
            {
                DamageResistances.RemoveAt(i);
                return;
            }
        }
    }

    public void AddDamageImmunity(DamageType type)
    {
        if (type == DamageType.Untyped) return;
        if (!DamageImmunities.Contains(type))
            DamageImmunities.Add(type);

        if (Immunities == null)
            Immunities = new CreatureImmunities();

        switch (type)
        {
            case DamageType.Fire:
                Immunities.immuneToFire = true;
                break;
            case DamageType.Cold:
                Immunities.immuneToCold = true;
                break;
            case DamageType.Electricity:
                Immunities.immuneToElectricity = true;
                break;
            case DamageType.Acid:
                Immunities.immuneToAcid = true;
                break;
            case DamageType.Sonic:
                Immunities.immuneToSonic = true;
                break;
            case DamageType.Force:
                Immunities.immuneToForce = true;
                break;
            case DamageType.Positive:
                Immunities.immuneToPositive = true;
                break;
            case DamageType.Negative:
                Immunities.immuneToNegative = true;
                break;
        }
    }

    public void RemoveDamageImmunity(DamageType type)
    {
        DamageImmunities.Remove(type);

        if (Immunities == null)
            return;

        switch (type)
        {
            case DamageType.Fire:
                Immunities.immuneToFire = false;
                break;
            case DamageType.Cold:
                Immunities.immuneToCold = false;
                break;
            case DamageType.Electricity:
                Immunities.immuneToElectricity = false;
                break;
            case DamageType.Acid:
                Immunities.immuneToAcid = false;
                break;
            case DamageType.Sonic:
                Immunities.immuneToSonic = false;
                break;
            case DamageType.Force:
                Immunities.immuneToForce = false;
                break;
            case DamageType.Positive:
                Immunities.immuneToPositive = false;
                break;
            case DamageType.Negative:
                Immunities.immuneToNegative = false;
                break;
        }
    }

    public void AddDamageReduction(int amount, DamageBypassTag bypassTags, bool rangedOnly = false)
    {
        if (amount <= 0) return;
        DamageReductions.Add(new DamageReductionEntry
        {
            Amount = amount,
            BypassAnyTag = bypassTags,
            AppliesToRangedOnly = rangedOnly
        });
    }

    public void RemoveDamageReduction(int amount, DamageBypassTag bypassTags, bool rangedOnly = false)
    {
        for (int i = 0; i < DamageReductions.Count; i++)
        {
            var dr = DamageReductions[i];
            if (dr == null) continue;
            if (dr.Amount == amount && dr.BypassAnyTag == bypassTags && dr.AppliesToRangedOnly == rangedOnly)
            {
                DamageReductions.RemoveAt(i);
                return;
            }
        }
    }

    public string GetMitigationSummaryString()
    {
        var parts = new List<string>();

        if (DamageReductions.Count > 0)
        {
            for (int i = 0; i < DamageReductions.Count; i++)
            {
                var dr = DamageReductions[i];
                if (dr != null && dr.Amount > 0)
                    parts.Add(dr.GetDisplayString());
            }
        }

        if (DamageResistances.Count > 0)
        {
            for (int i = 0; i < DamageResistances.Count; i++)
            {
                var r = DamageResistances[i];
                if (r != null && r.Amount > 0)
                    parts.Add(r.GetDisplayString());
            }
        }

        if (ActiveResistEnergyEffects != null && ActiveResistEnergyEffects.Count > 0)
        {
            for (int i = 0; i < ActiveResistEnergyEffects.Count; i++)
            {
                ResistEnergyEffectData effect = ActiveResistEnergyEffects[i];
                if (effect == null || effect.ResistanceAmount <= 0)
                    continue;

                parts.Add($"Resist Energy ({DamageTextUtils.GetDamageTypeDisplay(effect.ToDamageType())} {effect.ResistanceAmount})");
            }
        }

        if (DamageImmunities.Count > 0)
        {
            for (int i = 0; i < DamageImmunities.Count; i++)
                parts.Add($"Immune {DamageTextUtils.GetDamageTypeDisplay(DamageImmunities[i])}");
        }

        if (SpellResistance > 0)
            parts.Add($"SR {SpellResistance}");

        return string.Join(", ", parts);
    }

    // ========== DISPLAY HELPERS ==========

    /// <summary>Format a modifier as "+X" or "-X".</summary>
    public static string FormatMod(int mod)
    {
        return mod >= 0 ? $"+{mod}" : $"{mod}";
    }

    /// <summary>Get a formatted string for an ability score, e.g. "STR 16 (+3)".</summary>
    public string GetAbilityString(string abilityName, int score)
    {
        if (score == NO_SCORE)
            return $"{abilityName} —";

        return $"{abilityName} {score} ({FormatMod(GetAbilityModifier(score))})";
    }

    // ========== RACIAL HELPERS ==========

    /// <summary>
    /// Get formatted ability score string with racial modifier annotation.
    /// E.g., "CON 16 (+3) [+2 racial]" for a Dwarf with base CON 14.
    /// </summary>
    public string GetAbilityStringWithRacial(string abilityName, int finalScore, int racialMod)
    {
        if (finalScore == NO_SCORE)
            return $"{abilityName} —";

        string baseStr = $"{abilityName} {finalScore}({FormatMod(GetAbilityModifier(finalScore))})";
        if (racialMod != 0)
            baseStr += $"<size=10>[{FormatMod(racialMod)}]</size>";
        return baseStr;
    }

    /// <summary>Get the racial modifier for a specific ability, or 0 if no race.</summary>
    public int GetRacialModifier(string ability)
    {
        if (Race == null) return 0;
        switch (ability.ToUpper())
        {
            case "STR": return Race.STRModifier;
            case "DEX": return Race.DEXModifier;
            case "CON": return Race.CONModifier;
            case "WIS": return Race.WISModifier;
            case "INT": return Race.INTModifier;
            case "CHA": return Race.CHAModifier;
            default: return 0;
        }
    }

    /// <summary>
    /// The racial attack bonus against <paramref name="target"/>'s kind (dwarf +1 against orcs and goblinoids, gnome +1
    /// against kobolds and goblinoids; <see cref="RacialTraitRules.AttackBonusAgainst"/>, CHR-019).
    /// </summary>
    public int GetRacialAttackBonus(CharacterStats target) => RacialTraitRules.AttackBonusAgainst(this, target);

    /// <summary>
    /// The racial dodge bonus to AC against every creature (svirfneblin +4, MM p.132), lost with the Dexterity bonus to AC
    /// (PHB p.136). The dodge bonus against one kind of attacker (dwarf and gnome against giants) is applied per attack by
    /// <see cref="RacialTraitRules.KindDodgeACBonusAgainst"/> (CHR-019).
    /// </summary>
    public int RacialDodgeACBonus => Race != null && Race.DodgeACBonusAllCreatures > 0 && !DeniedDexToAcByCondition
        ? Race.DodgeACBonusAllCreatures
        : 0;

    /// <summary>
    /// The racial bonus on <paramref name="skillName"/> (elf +2 Listen, Search and Spot, PHB p.16; halfling +2 Climb, Jump,
    /// Listen and Move Silently, p.20; and so on), plus the size modifier on Hide (PHB p.76: Small +4, Large -4). The
    /// conditional racial bonuses (stone, metal, alchemy) name no skill and add nothing (CHR-019).
    /// </summary>
    public int GetRacialSkillModifier(string skillName)
    {
        if (string.IsNullOrWhiteSpace(skillName))
            return 0;
        int modifier = 0;
        if (Race != null && Race.RacialSkillBonuses != null)
        {
            foreach (KeyValuePair<string, int> kvp in Race.RacialSkillBonuses)
                if (string.Equals(kvp.Key, skillName, System.StringComparison.OrdinalIgnoreCase))
                    modifier += kvp.Value;
        }
        if (string.Equals(skillName, "Hide", System.StringComparison.OrdinalIgnoreCase))
            modifier += SizeHideModifier;
        return modifier;
    }

    /// <summary>
    /// Check if this character has racial proficiency with a weapon (by item ID; a copy counts as its plain weapon).
    /// </summary>
    public bool HasRacialWeaponProficiency(string weaponId)
    {
        if (OwnRace == null || string.IsNullOrEmpty(weaponId)) return false;
        return OwnRace.HasRacialProficiency(WeaponKindKey(weaponId));
    }

    private static readonly HashSet<string> BardSpecificWeaponProficiencies = new HashSet<string>
    {
        ItemIDs.LONGSWORD, ItemIDs.RAPIER, "sap", ItemIDs.SHORT_SWORD, ItemIDs.SHORTBOW, ItemIDs.WHIP
    };

    private static readonly HashSet<string> DruidSpecificWeaponProficiencies = new HashSet<string>
    {
        ItemIDs.CLUB, ItemIDs.DAGGER, ItemIDs.DART, ItemIDs.QUARTERSTAFF, ItemIDs.SCIMITAR, ItemIDs.SICKLE, ItemIDs.SHORTSPEAR, ItemIDs.SLING, ItemIDs.SPEAR
    };

    private static readonly HashSet<string> MonkSpecificWeaponProficiencies = new HashSet<string>
    {
        ItemIDs.CLUB, ItemIDs.CROSSBOW_LIGHT, ItemIDs.CROSSBOW_HEAVY, ItemIDs.DAGGER, ItemIDs.HANDAXE, ItemIDs.JAVELIN,
        "kama", "nunchaku", ItemIDs.QUARTERSTAFF, "sai", "shuriken", "siangham", ItemIDs.SLING
    };

    private static readonly HashSet<string> RogueSpecificWeaponProficiencies = new HashSet<string>
    {
        "crossbow_hand", ItemIDs.RAPIER, ItemIDs.SHORTBOW, ItemIDs.SHORT_SWORD
    };

    private static readonly HashSet<string> WizardSpecificWeaponProficiencies = new HashSet<string>
    {
        ItemIDs.CLUB, ItemIDs.DAGGER, ItemIDs.CROSSBOW_LIGHT, ItemIDs.CROSSBOW_HEAVY, ItemIDs.QUARTERSTAFF
    };

    private static readonly HashSet<string> DnDArmorCheckPenaltySkills = new HashSet<string>
    {
        "balance", "climb", "escape_artist", "hide", SpellNames.JUMP, "move_silently", "sleight_of_hand", "swim", "tumble"
    };

    // Class proficiency tables. PHB classes: PHB chapter 3 class entries (the ranger has light armor only, p.47; the
    // paladin and the ranger have shields except tower shields, p.44, p.47; the sorcerer's list is CHR-075). NPC classes (DMG p.108-109, CHR-072): the
    // warrior and the aristocrat are proficient with all simple and martial weapons, all armor and shields; the adept
    // with simple weapons only; the expert with simple weapons and light armor, not shields; the commoner with one
    // simple weapon (the one its entry carries, through ExtraWeaponProficiencies) and no armor. "Shields" in the NPC
    // class and creature type entries excludes tower shields, which are a separate proficiency (PHB p.101 Tower Shield
    // Proficiency needs Shield Proficiency; owner interpretation 2026-10-11, CHR-072): only the fighter has them.
    private static readonly string[] SimpleWeaponClasses = { "Barbarian", "Bard", "Cleric", "Fighter", "Paladin", "Ranger", "Rogue", "Sorcerer", "Warrior", "Aristocrat", "Adept", "Expert" };
    private static readonly string[] MartialWeaponClasses = { "Barbarian", "Fighter", "Paladin", "Ranger", "Warrior", "Aristocrat" };
    private static readonly string[] LightArmorClasses = { "Barbarian", "Bard", "Cleric", "Druid", "Fighter", "Paladin", "Ranger", "Rogue", "Warrior", "Aristocrat", "Expert" };
    private static readonly string[] MediumArmorClasses = { "Barbarian", "Cleric", "Druid", "Fighter", "Paladin", "Warrior", "Aristocrat" };
    private static readonly string[] HeavyArmorClasses = { "Cleric", "Fighter", "Paladin", "Warrior", "Aristocrat" };
    private static readonly string[] ShieldClasses = { "Barbarian", "Bard", "Cleric", "Druid", "Fighter", "Paladin", "Ranger", "Warrior", "Aristocrat" };
    private static readonly string[] TowerShieldClasses = { "Fighter" };

    private bool HasAnyClass(string[] classNames)
    {
        EnsureMulticlassDataInitialized();
        for (int i = 0; i < classNames.Length; i++)
        {
            if (HasProficiencyGrantingClass(classNames[i]))
                return true;
        }

        return false;
    }

    /// <summary>
    /// True when this character has real levels in <paramref name="className"/>: a class that only stands in for racial
    /// Hit Dice (<see cref="RacialHitDiceStandInClass"/>, CRE-024) grants no proficiency (CHR-072).
    /// </summary>
    private bool HasProficiencyGrantingClass(string className)
    {
        if (!string.IsNullOrEmpty(RacialHitDiceStandInClass)
            && string.Equals(className, RacialHitDiceStandInClass, System.StringComparison.OrdinalIgnoreCase))
            return false;
        return HasClass(className);
    }

    /// <summary>
    /// Whether this character has broad simple weapon proficiency (all simple weapons): class, creature type or the Simple
    /// Weapon Proficiency feat (PHB p.100; combat basics step 5, CHR-022).
    /// </summary>
    public bool HasSimpleWeaponProficiency()
    {
        return CreatureTypeSimpleWeaponProficiency || HasAnyClass(SimpleWeaponClasses)
            || HasFeat(FeatDefinitions.SimpleWeaponProficiency);
    }

    /// <summary>
    /// Whether this character has broad martial weapon proficiency (all martial weapons): class or creature type. The
    /// Martial Weapon Proficiency feat names one weapon per taking (PHB p.97), so it is read per weapon by
    /// <see cref="IsProficientWithWeapon"/> (<see cref="HasWeaponProficiencyFeatFor"/>), not here.
    /// </summary>
    public bool HasMartialWeaponProficiency()
    {
        return CreatureTypeMartialWeaponProficiency || HasAnyClass(MartialWeaponClasses);
    }

    /// <summary>Armor proficiency: light armor (class, creature type and worn armor, or Armor Proficiency (light), PHB p.89).</summary>
    public bool HasLightArmorProficiency()
    {
        return CreatureArmorProficiency >= ArmorCategory.Light && CreatureArmorProficiency <= ArmorCategory.Heavy
            || HasAnyClass(LightArmorClasses)
            || HasFeat(FeatDefinitions.ArmorProficiencyLight);
    }

    /// <summary>Armor proficiency: medium armor (class, creature type and worn armor, or Armor Proficiency (medium), PHB p.89).</summary>
    public bool HasMediumArmorProficiency()
    {
        return CreatureArmorProficiency == ArmorCategory.Medium || CreatureArmorProficiency == ArmorCategory.Heavy
            || HasAnyClass(MediumArmorClasses)
            || HasFeat(FeatDefinitions.ArmorProficiencyMedium);
    }

    /// <summary>Armor proficiency: heavy armor (class, creature type and worn armor, or Armor Proficiency (heavy), PHB p.89).</summary>
    public bool HasHeavyArmorProficiency()
    {
        return CreatureArmorProficiency == ArmorCategory.Heavy || HasAnyClass(HeavyArmorClasses)
            || HasFeat(FeatDefinitions.ArmorProficiencyHeavy);
    }

    /// <summary>Armor proficiency: shields, tower shield excluded (class, creature type, or Shield Proficiency, PHB p.100).</summary>
    public bool HasShieldProficiency()
    {
        return CreatureShieldProficiency || HasAnyClass(ShieldClasses)
            || HasFeat(FeatDefinitions.ShieldProficiency);
    }

    /// <summary>
    /// Armor proficiency: tower shield, from a class that names it (the fighter, PHB p.38) or the Tower Shield Proficiency
    /// feat (PHB p.101). An NPC class's or creature type's "shields" does not include it (owner interpretation 2026-10-11,
    /// CHR-072; PHB p.101).
    /// </summary>
    public bool HasTowerShieldProficiency()
    {
        return HasAnyClass(TowerShieldClasses) || HasFeat(FeatDefinitions.TowerShieldProficiency);
    }

    /// <summary>
    /// Whether a Martial or Exotic Weapon Proficiency taking (<paramref name="featName"/>) names <paramref name="weapon"/>
    /// (PHB p.94, p.97; combat basics step 5, CHR-022): its parameter matched to the weapon's name or id as the weapon feats
    /// match it (<see cref="FeatManager.ChoiceNamesWeapon"/>), so "Exotic Weapon Proficiency (spiked chain)" covers a
    /// masterwork or +1 spiked chain too.
    /// </summary>
    public bool HasWeaponProficiencyFeatFor(string featName, ItemData weapon)
    {
        if (weapon == null || string.IsNullOrEmpty(featName) || !HasFeat(featName))
            return false;
        List<string> choices = GetFeatParameters(featName);
        for (int i = 0; i < choices.Count; i++)
        {
            if (FeatManager.ChoiceNamesWeapon(choices[i], weapon))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Check if this character is proficient with a specific weapon item.
    /// </summary>
    public bool IsProficientWithWeapon(ItemData weapon)
    {
        if (weapon == null) return true; // unarmed or no weapon selected

        bool treatAsWeaponAttack = weapon.Type == ItemType.Weapon
            || (weapon.Type == ItemType.Shield && weapon.DamageDice > 0 && weapon.DamageCount > 0);
        if (!treatAsWeaponAttack) return true;

        // The kind of weapon: a magic, masterwork, special-material or composite copy counts as its plain weapon
        string weaponId = WeaponKindKey(weapon.KindId);
        if (HasRacialWeaponProficiency(weaponId))
            return true;

        if (HasClassSpecificWeaponProficiency(weaponId))
            return true;

        // Extra proficiencies granted by the creature's MM entry or other features (matched by display name or by kind)
        if (ExtraWeaponProficiencies != null && ExtraWeaponProficiencies.Count > 0)
        {
            string weaponName = weapon.Name ?? "";
            for (int ep = 0; ep < ExtraWeaponProficiencies.Count; ep++)
            {
                string extra = ExtraWeaponProficiencies[ep];
                if (string.Equals(extra, weaponName, System.StringComparison.OrdinalIgnoreCase)
                    || WeaponKindKey(extra) == weaponId)
                    return true;
            }
        }

        // A shield bash is a martial weapon (PHB Table 7-5), named per shield kind by Martial Weapon Proficiency.
        if (weapon.Type == ItemType.Shield && weapon.Proficiency == WeaponProficiency.None)
            return HasMartialWeaponProficiency() || HasWeaponProficiencyFeatFor(FeatDefinitions.MartialWeaponProficiency, weapon);

        if (weapon.Proficiency == WeaponProficiency.Simple)
            return HasSimpleWeaponProficiency();

        if (weapon.Proficiency == WeaponProficiency.Martial)
            return HasMartialWeaponProficiency() || HasWeaponProficiencyFeatFor(FeatDefinitions.MartialWeaponProficiency, weapon);

        if (weapon.Proficiency == WeaponProficiency.Exotic)
        {
            // Exotic Weapon Proficiency names one exotic weapon per taking (PHB p.94; combat basics step 5, CHR-022).
            if (HasWeaponProficiencyFeatFor(FeatDefinitions.ExoticWeaponProficiency, weapon))
                return true;
            // Weapon familiarity lets some races treat specific exotic weapons as martial (PHB p.15), so a Martial Weapon
            // Proficiency naming it counts too.
            bool hasFamiliarity = OwnRace != null && OwnRace.WeaponFamiliarity != null
                && OwnRace.WeaponFamiliarity.Contains(weaponId);
            if (hasFamiliarity)
                return HasMartialWeaponProficiency() || HasWeaponProficiencyFeatFor(FeatDefinitions.MartialWeaponProficiency, weapon);
        }

        return false;
    }

    private bool HasClassSpecificWeaponProficiency(string weaponId)
    {
        if (string.IsNullOrEmpty(weaponId)) return false;
        weaponId = WeaponKindKey(weaponId);

        EnsureMulticlassDataInitialized();
        for (int i = 0; i < ClassLevels.Count; i++)
        {
            string className = ClassLevels[i] != null ? ClassLevels[i].ClassName : null;
            switch (className)
            {
                case "Bard":
                    if (BardSpecificWeaponProficiencies.Contains(weaponId)) return true;
                    break;
                case "Druid":
                    if (DruidSpecificWeaponProficiencies.Contains(weaponId)) return true;
                    break;
                case "Monk":
                    if (MonkSpecificWeaponProficiencies.Contains(weaponId)) return true;
                    break;
                case "Rogue":
                    if (RogueSpecificWeaponProficiencies.Contains(weaponId)) return true;
                    break;
                case "Wizard":
                    if (WizardSpecificWeaponProficiencies.Contains(weaponId)) return true;
                    break;
            }
        }

        return false;
    }

    /// <summary>
    /// Check armor/shield proficiency for an equipped item.
    /// </summary>
    public bool IsProficientWithArmor(ItemData equippedItem)
    {
        if (equippedItem == null) return true;

        if (equippedItem.Type == ItemType.Shield)
        {
            bool isTowerShield = NormalizeItemKey(equippedItem.Id).Contains(ItemIDs.TOWER_SHIELD)
                || (equippedItem.Name != null && equippedItem.Name.ToLowerInvariant().Contains("tower shield"));
            return isTowerShield ? HasTowerShieldProficiency() : HasShieldProficiency();
        }

        if (equippedItem.Type != ItemType.Armor)
            return true;

        // D&D 3.5e: Mithral armor counts as one category lighter for proficiency.
        ArmorCategory effectiveCat = MaterialProperties.GetEffectiveArmorCategory(equippedItem);
        switch (effectiveCat)
        {
            case ArmorCategory.Light: return HasLightArmorProficiency();
            case ArmorCategory.Medium: return HasMediumArmorProficiency();
            case ArmorCategory.Heavy: return HasHeavyArmorProficiency();
            default: return true;
        }
    }

    /// <summary>Attack penalty from non-proficient weapon use (D&D 3.5: -4).</summary>
    public int GetWeaponNonProficiencyPenalty(ItemData weapon)
    {
        return IsProficientWithWeapon(weapon) ? 0 : -4;
    }

    /// <summary>
    /// Attack penalty from wearing non-proficient armor and/or shield.
    /// Uses each non-proficient item's ACP as an attack penalty.
    /// </summary>
    public int GetArmorNonProficiencyAttackPenalty()
    {
        int totalPenalty = 0;

        if (EquippedArmorItem != null && !IsProficientWithArmor(EquippedArmorItem))
            totalPenalty -= Mathf.Abs(EquippedArmorItem.EffectiveArmorCheckPenalty);

        if (EquippedShieldItem != null && !IsProficientWithArmor(EquippedShieldItem))
            totalPenalty -= Mathf.Abs(EquippedShieldItem.EffectiveArmorCheckPenalty);

        return totalPenalty;
    }

    /// <summary>
    /// Returns true if this skill receives Armor Check Penalty in D&D 3.5.
    /// </summary>
    public bool IsArmorCheckPenaltySkill(string skillName)
    {
        if (string.IsNullOrEmpty(skillName)) return false;
        return DnDArmorCheckPenaltySkills.Contains(NormalizeItemKey(skillName));
    }

    /// <summary>
    /// Effective ACP applied to a skill (negative value).
    /// If armor/shield is not proficient, that item's ACP is doubled for skills.
    /// Swim then doubles the final ACP again per D&D 3.5.
    /// </summary>
    public int GetArmorCheckPenaltyForSkill(string skillName)
    {
        if (!IsArmorCheckPenaltySkill(skillName)) return 0;

        int equipmentAcp = 0;

        // Preferred path: use concrete equipped item refs (supports proficiency-aware doubling).
        if (EquippedArmorItem != null || EquippedShieldItem != null)
        {
            equipmentAcp += GetSkillAcpContributionForItem(EquippedArmorItem);
            equipmentAcp += GetSkillAcpContributionForItem(EquippedShieldItem);
        }
        else
        {
            // Fallback for non-inventory test contexts.
            equipmentAcp += Mathf.Max(0, EquipmentArmorCheckPenalty > 0 ? EquipmentArmorCheckPenalty : ArmorCheckPenalty);
        }

        int effectiveAcp = Mathf.Max(Mathf.Abs(equipmentAcp), Mathf.Abs(EncumbranceCheckPenalty));

        if (NormalizeItemKey(skillName) == "swim")
            effectiveAcp *= 2;

        return -Mathf.Abs(effectiveAcp);
    }

    private int GetSkillAcpContributionForItem(ItemData item)
    {
        if (item == null) return 0;

        // D&D 3.5e: Use effective ACP (reduced by masterwork/mithral) for skill checks.
        int acp = Mathf.Abs(item.EffectiveArmorCheckPenalty);
        if (acp <= 0) return 0;

        if (!IsProficientWithArmor(item))
            acp *= 2;

        return acp;
    }

    /// <summary>
    /// Check weapon proficiency by display name/id for feat prerequisites.
    /// Supports broad simple/martial checks and specific named weapons.
    /// </summary>
    public bool IsProficientWithWeaponByName(string weaponNameOrId)
    {
        if (string.IsNullOrEmpty(weaponNameOrId)) return false;

        string key = NormalizeItemKey(weaponNameOrId);

        if (key.Contains("martial_weapon") || key == "martial")
            return HasMartialWeaponProficiency();

        if (key.Contains("simple_weapon") || key == "simple")
            return HasSimpleWeaponProficiency();

        // Armor/shield proficiency feat prerequisites occasionally use this query path.
        if (key == SpellNames.SHIELD || key == "shields" || key == "shield_proficiency")
            return HasShieldProficiency();

        if (key == ItemIDs.TOWER_SHIELD || key == "tower_shield_proficiency")
            return HasTowerShieldProficiency();

        // The armor proficiency feats' prerequisites (PHB p.89; combat basics step 5, CHR-022): a class that has the
        // proficiency "automatically has" the feat, so the check reads the proficiency, not the feat name.
        if (key == "light_armor" || key == "armor_proficiency_light")
            return HasLightArmorProficiency();
        if (key == "medium_armor" || key == "armor_proficiency_medium")
            return HasMediumArmorProficiency();
        if (key == "heavy_armor" || key == "armor_proficiency_heavy")
            return HasHeavyArmorProficiency();

        ItemData weapon = FindWeaponByNameOrId(key);
        if (weapon != null)
            return IsProficientWithWeapon(weapon);

        // Unknown weapon key: only class-specific/racial explicit checks can satisfy it.
        return HasClassSpecificWeaponProficiency(key) || HasRacialWeaponProficiency(key);
    }

    /// <summary>The registered item with this id, else the first weapon with this display name; null when there is none.</summary>
    public static ItemData FindWeaponByNameOrId(string nameOrId)
    {
        string key = NormalizeItemKey(nameOrId);
        ItemData item = ItemDatabase.GetItem(key);
        if (item != null)
            return item;

        foreach (ItemData candidate in ItemDatabase.AllItems)
        {
            if (candidate != null && candidate.Type == ItemType.Weapon && NormalizeItemKey(candidate.Name) == key)
                return candidate;
        }
        return null;
    }

    /// <summary>
    /// The id of the kind of weapon an item id stands for, as every proficiency list compares it: a registered magic,
    /// masterwork or special-material copy is its plain weapon (<see cref="ItemData.KindId"/>; PHB p.112), and a composite
    /// longbow or shortbow of any strength rating is a longbow or shortbow (PHB p.119, p.121).
    /// </summary>
    private static string WeaponKindKey(string itemId)
    {
        string key = NormalizeItemKey(itemId);
        ItemData registered = ItemDatabase.GetItem(key);
        if (registered != null)
            key = registered.KindId;

        if (key.StartsWith(ItemIDs.COMPOSITE_LONGBOW, System.StringComparison.Ordinal))
            return ItemIDs.LONGBOW;
        if (key.StartsWith(ItemIDs.COMPOSITE_SHORTBOW, System.StringComparison.Ordinal))
            return ItemIDs.SHORTBOW;
        return key;
    }

    private static string NormalizeItemKey(string value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        string normalized = value.ToLowerInvariant();
        normalized = normalized.Replace(",", "_")
                               .Replace("-", "_")
                               .Replace(" ", "_")
                               .Replace("(", "")
                               .Replace(")", "")
                               .Replace("/", "_");

        while (normalized.Contains("__"))
            normalized = normalized.Replace("__", "_");

        return normalized.Trim('_');
    }
    /// <summary>
    /// Whether this character's race prevents armor from reducing speed.
    /// </summary>
    public bool SpeedNotReducedByArmor => Race != null && Race.SpeedNotReducedByArmor;

    /// <summary>Race name string for display (or "" if no race set).</summary>
    public string RaceName => Race != null ? Race.RaceName : "";

    /// <summary>Size category string for display (effective current size).</summary>
    public string SizeCategoryName => CurrentSizeCategory.ToString();

    /// <summary>Whether this character is currently Small size.</summary>
    public bool IsSmallSize => CurrentSizeCategory == global::SizeCategory.Small;

    /// <summary>Size grapple modifier from effective size category.</summary>
    public int SizeGrappleModifier => CurrentSizeCategory.GetGrappleModifier();

    /// <summary>Size hide modifier from effective size category.</summary>
    public int SizeHideModifier => CurrentSizeCategory.GetHideModifier();

    /// <summary>Legacy helper for AC size modifier lookup.</summary>
    public int GetSizeACModifier() => SizeModifier;

    /// <summary>Legacy helper for attack size modifier lookup.</summary>
    public int GetSizeAttackModifier() => SizeModifier;

    /// <summary>Legacy helper for grapple size modifier lookup.</summary>
    public int GetSizeGrappleModifier() => SizeGrappleModifier;

    /// <summary>Legacy helper for Hide skill size modifier lookup.</summary>
    public int GetSizeHideModifier() => SizeHideModifier;

    /// <summary>Legacy helper for occupied space lookup.</summary>
    public int GetSpaceSquares() => SpaceSquares;

    /// <summary>Legacy helper for natural reach in squares lookup.</summary>
    public int GetNaturalReachSquares() => NaturalReachSquares;

    /// <summary>Legacy helper to apply a temporary size delta.</summary>
    public bool ChangeSize(int categoryDelta) => TryShiftCurrentSize(categoryDelta);

    /// <summary>Current speed in feet for display and movement UI.</summary>
    public int SpeedInFeet => EffectiveSpeedFeet;

    /// <summary>
    /// D&D 3.5e Jump speed modifier: +4 per 10 ft above 30 ft, -6 per 10 ft below 30 ft.
    /// Speeds not crossing a full 10-ft increment from 30 ft give no modifier. A jump is made on land, so this reads the
    /// land speed (PHB p.77), never a fly speed (<see cref="SpeedInFeet"/> is the fly speed while a creature flies, DC6).
    /// </summary>
    public int JumpSpeedModifier
    {
        get
        {
            int speedDelta = SpeedFeetFor(MovementMode.Land) - 30;
            if (speedDelta >= 0)
                return (speedDelta / 10) * 4;

            return -((Mathf.Abs(speedDelta) / 10) * 6);
        }
    }

    /// <summary>
    /// Equivalent Jump DC adjustment from current speed.
    /// Positive values mean DC is reduced; negative means DC increases.
    /// </summary>
    public int JumpDcAdjustmentFromSpeed => JumpSpeedModifier;


    /// <summary>
    /// Sets both base and current size category (used by monster definitions and initialization overrides).
    /// </summary>
    public void SetBaseSizeCategory(global::SizeCategory newBaseSize)
    {
        BaseSizeCategory = newBaseSize;
        CurrentSizeCategory = newBaseSize;
    }

    /// <summary>
    /// Applies a temporary size shift by category steps.
    /// Returns false if size is already at limit and cannot shift.
    /// </summary>
    public bool TryShiftCurrentSize(int categoryDelta)
    {
        if (categoryDelta == 0) return true;

        var size = CurrentSizeCategory;
        bool changed = false;

        if (categoryDelta > 0)
        {
            for (int i = 0; i < categoryDelta; i++)
            {
                if (!size.TryIncrease(out size))
                    return changed;
                changed = true;
            }
        }
        else
        {
            for (int i = 0; i < Mathf.Abs(categoryDelta); i++)
            {
                if (!size.TryDecrease(out size))
                    return changed;
                changed = true;
            }
        }

        CurrentSizeCategory = size;
        return changed;
    }

    /// <summary>
    /// Restores temporary size changes back to the base size.
    /// </summary>
    public void ResetCurrentSizeToBase()
    {
        CurrentSizeCategory = BaseSizeCategory;
    }

    // ========== SKILLS SYSTEM (D&D 3.5) ==========

    /// <summary>
    /// The skills this character has entries for, keyed by skill name, ignoring case (CHR-086). A created PC has every
    /// skill (<see cref="InitializeSkills"/>); an NPC may have none or only some (CHR-067), and
    /// <see cref="TryGetSkillOrUntrained"/> gives the untrained skill for the rest.
    /// </summary>
    public Dictionary<string, Skill> Skills = new Dictionary<string, Skill>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The creature's conditional skill bonuses from its MM entry ("+8 on Hide in rocky areas"), each with its condition
    /// tag (<see cref="SkillBonusConditions"/>; CHR-067, combat basics step 10b). Never part of
    /// <see cref="GetSkillBonus"/>: a check that knows its setting adds the matching ones (<see cref="SkillSettingRules"/>). Written by
    /// NpcSkillRules.ApplyFromDefinition on each spawn (a new CharacterStats per spawn).
    /// </summary>
    public List<ConditionalSkillBonus> ConditionalSkillBonuses = new List<ConditionalSkillBonus>();

    /// <summary>Number of unspent skill points available for allocation.</summary>
    public int AvailableSkillPoints;

    /// <summary>Total skill points this character has been granted.</summary>
    public int TotalSkillPoints;

    /// <summary>
    /// Initialize all skills for this character based on class and level.
    /// Creates all skill entries and calculates available skill points.
    /// </summary>
    /// <param name="characterClass">Character's class name (e.g., "Fighter", "Rogue")</param>
    /// <param name="level">Character level</param>
    public void InitializeSkills(string characterClass, int level)
    {
        EnsureMulticlassDataInitialized();
        EnsureClassSkillPointPoolsInitialized();

        Skills.Clear();
        HashSet<string> classSkills = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < ClassLevels.Count; i++)
        {
            ClassLevelEntry classLevel = ClassLevels[i];
            if (classLevel == null || string.IsNullOrWhiteSpace(classLevel.ClassName))
                continue;

            foreach (string skillName in ClassSkillDefinitions.GetClassSkills(classLevel.ClassName))
                classSkills.Add(skillName);
        }

        foreach (var skillDef in ClassSkillDefinitions.AllSkills)
        {
            bool isClass = classSkills.Contains(skillDef.name);
            Skill skill = new Skill(skillDef.name, skillDef.ability, isClass, skillDef.trainedOnly);
            Skills[skillDef.name] = skill;
        }

        int intModifier = GetAbilityModifier(LastingAbilityScore(AbilityType.INT)); // as at a level-up (LevelUpCalculator.UpdateSkillPoints)
        int totalSkillPoints = 0;
        int runningCharacterLevel = 0;
        for (int i = 0; i < ClassLevels.Count; i++)
        {
            ClassLevelEntry classLevel = ClassLevels[i];
            if (classLevel == null || string.IsNullOrWhiteSpace(classLevel.ClassName))
                continue;

            int perLevelBase = Mathf.Max(1, ClassSkillDefinitions.GetBaseSkillPointsPerLevel(classLevel.ClassName) + intModifier);
            for (int classLevelIndex = 1; classLevelIndex <= classLevel.Level; classLevelIndex++)
            {
                int points = (runningCharacterLevel == 0) ? perLevelBase * 4 : perLevelBase;
                points += RacialExtraSkillPoints(runningCharacterLevel + 1);
                totalSkillPoints += points;
                runningCharacterLevel++;
            }
        }

        TotalSkillPoints = totalSkillPoints;
        AvailableSkillPoints = TotalSkillPoints;

        Debug.Log($"[Skills] {CharacterName} ({ClassSummary}): {TotalSkillPoints} skill points (INT mod {intModifier})");
    }

    /// <summary>
    /// The race's extra skill points at character level <paramref name="characterLevel"/>: a human gets 4 at 1st level
    /// and 1 at each later level (PHB p.13; <see cref="RaceData.ExtraSkillPointsPerLevel"/>, CHR-019).
    /// </summary>
    public int RacialExtraSkillPoints(int characterLevel)
    {
        int perLevel = OwnRace != null ? Mathf.Max(0, OwnRace.ExtraSkillPointsPerLevel) : 0;
        return characterLevel <= 1 ? perLevel * 4 : perLevel;
    }

    public void RefreshSkillClassFlags()
    {
        if (Skills == null || Skills.Count == 0)
            return;

        EnsureMulticlassDataInitialized();

        HashSet<string> classSkills = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < ClassLevels.Count; i++)
        {
            ClassLevelEntry classLevel = ClassLevels[i];
            if (classLevel == null || string.IsNullOrWhiteSpace(classLevel.ClassName))
                continue;

            foreach (string skillName in ClassSkillDefinitions.GetClassSkills(classLevel.ClassName))
                classSkills.Add(skillName);
        }

        // Knowledge domain: all Knowledge skills become class skills (D&D 3.5e)
        if (ChosenDomains != null && ChosenDomains.Contains("Knowledge"))
        {
            foreach (var skillDef in ClassSkillDefinitions.AllSkills)
            {
                if (skillDef.name.StartsWith("Knowledge"))
                    classSkills.Add(skillDef.name);
            }
        }

        foreach (KeyValuePair<string, Skill> kvp in Skills)
        {
            if (kvp.Value != null)
                kvp.Value.IsClassSkill = classSkills.Contains(kvp.Key);
        }
    }

    public bool IsSkillClassSkillForClass(string skillName, string className)
    {
        if (string.IsNullOrWhiteSpace(skillName) || string.IsNullOrWhiteSpace(className))
            return false;

        return ClassSkillDefinitions.GetClassSkills(className).Contains(skillName);
    }

    public int GetSkillPointCost(string skillName, string advancingClassName = null)
    {
        if (string.IsNullOrWhiteSpace(skillName) || Skills == null || !Skills.ContainsKey(skillName))
            return 2;

        string classContext = string.IsNullOrWhiteSpace(advancingClassName)
            ? CharacterClass
            : advancingClassName;

        bool isClassSkillForCurrentLevel = IsSkillClassSkillForClass(skillName, classContext);
        return isClassSkillForCurrentLevel ? 1 : 2;
    }

    public int GetSkillMaxRanks(string skillName)
    {
        if (string.IsNullOrWhiteSpace(skillName) || Skills == null || !Skills.TryGetValue(skillName, out Skill skill) || skill == null)
            return Mathf.Max(0, (Level + 3) / 2);

        int classMax = Level + 3;
        return skill.IsClassSkill ? classMax : classMax / 2;
    }

    /// <summary>
    /// Add one rank to a skill.
    /// Cost is based on the class currently being advanced:
    /// - Class skill for advancing class: 1 point/rank
    /// - Cross-class for advancing class: 2 points/rank
    /// Returns false if: not enough points, max ranks reached, or skill not found.
    /// </summary>
    public bool AddSkillRank(string skillName, string advancingClassName = null)
    {
        if (!Skills.ContainsKey(skillName))
        {
            Debug.LogWarning($"[Skills] Skill '{skillName}' not found.");
            return false;
        }

        Skill skill = Skills[skillName];
        int cost = GetSkillPointCost(skillName, advancingClassName);

        if (AvailableSkillPoints < cost)
        {
            Debug.Log($"[Skills] Not enough skill points to add rank to {skillName} (need {cost}, have {AvailableSkillPoints}).");
            return false;
        }

        int maxRanks = GetSkillMaxRanks(skillName);
        if (skill.Ranks >= maxRanks)
        {
            Debug.Log($"[Skills] {skillName} already at max ranks ({maxRanks}) for level {Level}.");
            return false;
        }

        skill.Ranks++;
        AvailableSkillPoints -= cost;
        string costLabel = cost == 1 ? "class" : "cross-class";
        string advancingContext = string.IsNullOrWhiteSpace(advancingClassName) ? "" : $", advancing {advancingClassName}";
        Debug.Log($"[Skills] Added rank to {skillName} ({costLabel}, cost {cost}{advancingContext}): now {skill.Ranks}/{maxRanks} ({AvailableSkillPoints} points remaining)");
        return true;
    }

    /// <summary>
    /// Remove one rank from a skill and refund points using the current advancing-class cost.
    /// </summary>
    public bool RemoveSkillRank(string skillName, string advancingClassName = null)
    {
        if (!Skills.ContainsKey(skillName))
        {
            Debug.LogWarning($"[Skills] Skill '{skillName}' not found.");
            return false;
        }

        Skill skill = Skills[skillName];
        if (skill.Ranks <= 0)
        {
            Debug.Log($"[Skills] {skillName} already has 0 ranks.");
            return false;
        }

        int refund = GetSkillPointCost(skillName, advancingClassName);
        skill.Ranks--;
        AvailableSkillPoints += refund;
        string advancingContext = string.IsNullOrWhiteSpace(advancingClassName) ? "" : $", advancing {advancingClassName}";
        Debug.Log($"[Skills] Removed rank from {skillName} (refunded {refund}{advancingContext}): now {skill.Ranks} ({AvailableSkillPoints} points remaining)");
        return true;
    }

    public int GetConditionSkillModifier(string skillName)
    {
        int total = 0;

        TryGetSkillOrUntrained(skillName, out Skill skill);

        for (int i = 0; i < ActiveConditions.Count; i++)
        {
            StatusEffect active = ActiveConditions[i];
            if (active == null)
                continue;

            CombatConditionType normalized = ConditionRules.Normalize(active.Type);
            if (normalized == CombatConditionType.Blinded && HasWorkingBlindsight)
                continue;
            ConditionDefinition def = ConditionRules.GetDefinition(normalized);
            total += def.SkillCheckModifier;

            // Dazzled explicitly applies only to sight-based checks by SRD text.
            if (normalized == CombatConditionType.Dazzled)
            {
                if (!IsSpotOrSearch(skillName))
                    total -= def.SkillCheckModifier;
            }

            if (normalized == CombatConditionType.Blinded)
                total += BlindedSkillModifier(skill);

            // Fascinated: -4 penalty on reaction Listen/Spot checks.
            // The current skill subsystem does not distinguish reaction-vs-proactive checks,
            // so we apply this to all Listen/Spot rolls while fascinated.
            if (normalized == CombatConditionType.Fascinated)
            {
                bool isListenOrSpot = string.Equals(skillName, "Listen", System.StringComparison.OrdinalIgnoreCase)
                                      || string.Equals(skillName, "Spot", System.StringComparison.OrdinalIgnoreCase);
                if (isListenOrSpot)
                    total -= 4;
            }
        }
        if (IsInEffectBlinded)
            total += BlindedSkillModifier(skill);
        if (IsSpotOrSearch(skillName))
            total += DaylightPenalty;

        return total;
    }

    private static bool IsSpotOrSearch(string skillName)
        => string.Equals(skillName, "Spot", System.StringComparison.OrdinalIgnoreCase)
           || string.Equals(skillName, "Search", System.StringComparison.OrdinalIgnoreCase);

    /// <summary>The checks that fail without sight (DMG p.300: Spot, and those that take reading). Search only takes -4.</summary>
    private static bool ReliesOnSight(string skillName)
        => string.Equals(skillName, "Spot", System.StringComparison.OrdinalIgnoreCase)
           || string.Equals(skillName, "Decipher Script", System.StringComparison.OrdinalIgnoreCase)
           || string.Equals(skillName, "Forgery", System.StringComparison.OrdinalIgnoreCase);

    /// <summary>Blinded, by a condition or by the dark: -4 on Search and on Strength- and Dexterity-based skill checks (DMG p.300, p.302).</summary>
    private static int BlindedSkillModifier(Skill skill)
        => skill != null && (skill.KeyAbility == AbilityType.STR || skill.KeyAbility == AbilityType.DEX
            || string.Equals(skill.SkillName, "Search", System.StringComparison.OrdinalIgnoreCase)) ? -4 : 0;

    /// <summary>
    /// The spell and effect term of a skill check, shared by <see cref="GetSkillBonus"/> and <see cref="RollSkillCheck"/>
    /// so the two cannot drift: the hand-kept spell and ring fields (<see cref="GetSpellSkillModifier"/>) plus the typed
    /// effect bonuses stacked by the PHB rules (<see cref="EffectSkillBonus"/>: the Jump spell, Heroism, Prayer).
    /// </summary>
    public int SpellAndEffectSkillModifier(string skillName) => GetSpellSkillModifier(skillName) + EffectSkillBonus(skillName);

    private int GetSpellSkillModifier(string skillName)
    {
        if (string.IsNullOrWhiteSpace(skillName))
            return 0;

        int modifier = 0;

        if (string.Equals(skillName, "Disguise", System.StringComparison.OrdinalIgnoreCase))
            modifier += DisguiseCompetenceBonus;

        if (string.Equals(skillName, "Jump", System.StringComparison.OrdinalIgnoreCase))
            modifier += JumpSpeedModifier;

        if (string.Equals(skillName, "Hide", System.StringComparison.OrdinalIgnoreCase) && OwnerCharacter != null)
        {
            modifier += OwnerCharacter.GetInvisibilityHideBonus();
            modifier += OwnerCharacter.GetGlitterdustHidePenalty();
        }

        if (string.Equals(skillName, "Listen", System.StringComparison.OrdinalIgnoreCase) || string.Equals(skillName, "Spot", System.StringComparison.OrdinalIgnoreCase))
            modifier += SpellCaster.LullabyCheckPenalty(OwnerCharacter) - OtherSenses.LostSkillBonus(OwnerCharacter);

        // Ring competence bonuses (D&D 3.5e: competence bonuses do not stack — use highest)
        if (string.Equals(skillName, "Climb", System.StringComparison.OrdinalIgnoreCase))
            modifier += RingClimbBonus;
        if (string.Equals(skillName, "Swim", System.StringComparison.OrdinalIgnoreCase))
            modifier += RingSwimBonus;
        if (string.Equals(skillName, "Jump", System.StringComparison.OrdinalIgnoreCase))
            modifier += RingJumpBonus;
        if (string.Equals(skillName, "Hide", System.StringComparison.OrdinalIgnoreCase))
            modifier += RingHideBonus;

        return modifier;
    }

    private int GetFamiliarSkillModifier(string skillName)
    {
        if (WizardFamiliar == null || !WizardFamiliar.hasFamiliar || string.IsNullOrWhiteSpace(skillName))
            return 0;

        WizardFamiliar.EnsureBonusesInitialized();
        return WizardFamiliar.GetBonus(skillName);
    }

    /// <summary>
    /// The skill a check by this creature uses: its entry in <see cref="Skills"/>, or, when it has none (an NPC: no skill
    /// ranks yet, CHR-067), a transient untrained skill built as <see cref="InitializeSkills"/> builds it from
    /// <see cref="ClassSkillDefinitions.AllSkills"/> (key ability, trained only, 0 ranks, not a class skill). The name is
    /// matched ignoring case (CHR-086). The transient skill is never added to <see cref="Skills"/>. False for a name that
    /// is no skill. PHB p.63-64: any creature may attempt a skill that is not trained only, using its ability modifier.
    /// </summary>
    public bool TryGetSkillOrUntrained(string skillName, out Skill skill)
    {
        skill = null;
        if (string.IsNullOrWhiteSpace(skillName))
            return false;

        string name = skillName.Trim();
        if (Skills != null && Skills.TryGetValue(name, out skill) && skill != null)
            return true;

        foreach (var skillDef in ClassSkillDefinitions.AllSkills)
        {
            if (!string.Equals(skillDef.name, name, StringComparison.OrdinalIgnoreCase))
                continue;
            skill = new Skill(skillDef.name, skillDef.ability, false, skillDef.trainedOnly);
            return true;
        }

        skill = null;
        return false;
    }

    /// <summary>
    /// The modifier of a check with <paramref name="skill"/> (without the d20), the one total behind
    /// <see cref="GetSkillBonus"/> and <see cref="RollSkillCheck"/> so they cannot drift (CHR-086): ranks, key ability,
    /// feats, armor check penalty, conditions, spells and effects, the familiar's bonus to its master, wondrous items,
    /// racial and size modifiers and class features. The terms are read under the skill's canonical name.
    /// <paramref name="breakdown"/> is the log text of the terms when <paramref name="withBreakdown"/> is set.
    /// </summary>
    private int SkillCheckModifier(Skill skill, bool withBreakdown, out string breakdown)
    {
        string name = skill.SkillName;
        int abilityMod = GetAbilityModForSkill(skill);
        int featBonus = GetFeatSkillBonus(name);
        int acpPenalty = GetArmorCheckPenaltyForSkill(name);
        int conditionModifier = GetConditionSkillModifier(name);
        int spellModifier = SpellAndEffectSkillModifier(name);
        int familiarModifier = GetFamiliarSkillModifier(name);
        int wondrousBonus = GetWondrousSkillModifier(name);
        int racialModifier = GetRacialSkillModifier(name);
        int classFeatureBonus = GetClassFeatureSkillModifier(name);
        int total = skill.GetTotalBonus(abilityMod) + featBonus + acpPenalty + conditionModifier + spellModifier
            + familiarModifier + wondrousBonus + racialModifier + classFeatureBonus;

        breakdown = null;
        if (withBreakdown)
        {
            breakdown = $"{skill.Ranks}(ranks) + {abilityMod}({skill.KeyAbility})"
                + (featBonus > 0 ? $" + {featBonus}(feat)" : "")
                + (acpPenalty < 0 ? $" {acpPenalty}(ACP)" : "")
                + (conditionModifier != 0 ? $" {conditionModifier}(condition)" : "")
                + (spellModifier != 0 ? $" + {spellModifier}(spell)" : "")
                + (familiarModifier != 0 ? $" {FormatMod(familiarModifier)}(familiar)" : "")
                + (wondrousBonus != 0 ? $" + {wondrousBonus}(wondrous)" : "")
                + (racialModifier != 0 ? $" {FormatMod(racialModifier)}(racial/size)" : "")
                + (classFeatureBonus != 0 ? $" {FormatMod(classFeatureBonus)}(class feature)" : "");
        }
        return total;
    }

    /// <summary>
    /// The total modifier of a check with this skill (see <see cref="SkillCheckModifier"/>), for any creature: a skill
    /// the creature has no entry for is used untrained (<see cref="TryGetSkillOrUntrained"/>, CHR-067). 0 for a name
    /// that is no skill, a skill a mindless creature cannot use, and a trained-only skill with 0 ranks, which cannot be
    /// used untrained (PHB p.63-64).
    /// </summary>
    public int GetSkillBonus(string skillName)
    {
        if (!TryGetAttemptableSkill(skillName, out Skill skill))
            return 0;

        return SkillCheckModifier(skill, false, out _);
    }

    /// <summary>
    /// Whether this creature may attempt a check with this skill at all, for any creature (PC or NPC): the name is a
    /// skill (<see cref="TryGetSkillOrUntrained"/>), a mindless creature is not barred from it
    /// (<see cref="IsSkillBlockedByMindless"/>), and it is not a trained-only skill with 0 ranks (PHB p.63-64, Table 4-2
    /// and Untrained Skill Checks: without Spellcraft you cannot identify a spell, without Use Magic Device you cannot
    /// try one). Callers that gate an action on a skill use this, never <c>GetSkillBonus(...) &gt; 0</c>: 0 is also a
    /// real total. The deafened Listen failure is an automatic failure, not a bar, and stays in
    /// <see cref="RollSkillCheck"/>. Not modelled: the untrained uses RAW gives two trained-only skills (Knowledge, an
    /// INT check of DC 10 or lower, PHB p.78; Handle Animal with domestic animals, PHB p.75); see RULES_COVERAGE Ch.4.
    /// </summary>
    public bool CanAttemptSkill(string skillName) => TryGetAttemptableSkill(skillName, out _);

    private bool TryGetAttemptableSkill(string skillName, out Skill skill)
    {
        if (!TryGetSkillOrUntrained(skillName, out skill))
            return false;
        if (IsSkillBlockedByMindless(skill.SkillName, skill))
            return false;
        return !(skill.TrainedOnly && skill.Ranks == 0);
    }

    /// <summary>
    /// Class-feature bonuses on a skill that apply to every check: the druid's Nature Sense, +2 on Knowledge (nature) and
    /// Survival (PHB p.35; CHR-020). Bonuses against one kind of creature (the ranger's favored enemy) are in
    /// <see cref="GetSkillBonusAgainst"/>.
    /// </summary>
    public int GetClassFeatureSkillModifier(string skillName)
    {
        if (string.IsNullOrWhiteSpace(skillName) || DruidNatureSenseBonus == 0)
            return 0;
        if (string.Equals(skillName, "Survival", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(skillName, "Knowledge (Nature)", System.StringComparison.OrdinalIgnoreCase))
            return DruidNatureSenseBonus;
        return 0;
    }

    /// <summary>
    /// Get the wondrous item skill bonus for a skill.
    /// These are competence/enhancement bonuses from equipped wondrous items
    /// (e.g., Boots of Elvenkind +5 Move Silently, Cloak of Elvenkind +5 Hide).
    /// </summary>
    private int GetWondrousSkillModifier(string skillName)
    {
        if (WondrousSkillBonuses == null || string.IsNullOrEmpty(skillName)) return 0;
        return WondrousSkillBonuses.TryGetValue(skillName, out int bonus) ? bonus : 0;
    }

    /// <summary>
    /// Hide bonus resolver used for observer-specific perception checks.
    /// See Invisible removes only invisibility-derived Hide bonuses,
    /// while preserving mundane Hide modifiers (ranks, DEX, size, feats, etc.).
    /// </summary>
    public int GetHideSkillBonusAgainstObserver(CharacterController observer)
    {
        int totalHide = GetSkillBonus("Hide");
        if (OwnerCharacter == null)
            return totalHide;

        int baseInvisibilityHide = OwnerCharacter.GetInvisibilityHideBonus();
        if (baseInvisibilityHide <= 0)
            return totalHide;

        int observerSpecificInvisibilityHide = OwnerCharacter.GetInvisibilityHideBonusAgainst(observer);
        return totalHide - baseInvisibilityHide + observerSpecificInvisibilityHide;
    }

    /// <summary>
    /// Roll a skill check for a specific skill, for any creature (a skill without an entry is used untrained, CHR-067):
    /// d20 + <see cref="SkillCheckModifier"/>. -1 (the check cannot be made) for a name that is no skill, a skill a
    /// mindless creature cannot use, Listen while deafened, Spot and reading while blinded, and a trained-only skill with 0 ranks (PHB p.63-64).
    /// Logs the full breakdown to the console. <paramref name="diceContext"/>, when given, is the d20's DiceService context
    /// (a scenario can force it); otherwise the d20 is drawn as before (DiceRoller.D20).
    /// </summary>
    public int RollSkillCheck(string skillName, string diceContext = null)
    {
        if (!TryGetSkillOrUntrained(skillName, out Skill skill))
        {
            Debug.LogWarning($"[Skills] Skill '{skillName}' not found for {CharacterName}.");
            return -1;
        }

        string name = skill.SkillName;
        if (IsSkillBlockedByMindless(name, skill))
        {
            Debug.Log($"[Skills] {GetMindlessSkillRestrictionMessage(name)}");
            return -1;
        }

        if (HasNormalizedCondition(CombatConditionType.Deafened)
            && string.Equals(name, "Listen", System.StringComparison.OrdinalIgnoreCase))
        {
            Debug.Log($"[Skills] {CharacterName} automatically fails Listen while deafened.");
            return -1;
        }

        // Blinded, by a condition or by the dark it stands in (DMG p.300, p.302), or without eyes: what needs them fails, blindsight or not.
        if (ReliesOnSight(name) && (HasNormalizedCondition(CombatConditionType.Blinded) || IsInEffectBlinded || OtherSenses.LacksSight(OwnerCharacter)))
        {
            Debug.Log($"[Skills] {CharacterName} automatically fails {name} while blinded.");
            return -1;
        }

        if (skill.TrainedOnly && skill.Ranks == 0)
        {
            Debug.Log($"[Skills] {CharacterName} cannot use {name} - requires training (0 ranks)");
            return -1;
        }

        int d20 = string.IsNullOrEmpty(diceContext) ? DiceRoller.D20() : DiceService.D20(diceContext);
        d20 = ApplyLuckReroll(d20, $"{name} skill check");
        GameManager.Instance?.LogLuckRerollIfTriggered(this);
        int modifier = SkillCheckModifier(skill, true, out string breakdown);
        int total = d20 + modifier;
        Debug.Log($"[Skills] {CharacterName} rolls {name}: d20({d20}) + {breakdown} = {total}");

        return total;
    }

    /// <summary>
    /// A check with this skill when the creature takes 10 (PHB p.65): allowed when nothing threatens or distracts it, which the caller
    /// knows. -1 where <see cref="RollSkillCheck"/> can make no check either.
    /// </summary>
    public int TakeTen(string skillName)
    {
        if (!TryGetAttemptableSkill(skillName, out Skill skill))
            return -1;
        bool deaf = HasNormalizedCondition(CombatConditionType.Deafened) && string.Equals(skill.SkillName, "Listen", System.StringComparison.OrdinalIgnoreCase);
        bool blind = ReliesOnSight(skill.SkillName) && (HasNormalizedCondition(CombatConditionType.Blinded) || IsInEffectBlinded || OtherSenses.LacksSight(OwnerCharacter));
        return deaf || blind ? -1 : 10 + SkillCheckModifier(skill, false, out _);
    }

    /// <summary>
    /// Get the ability modifier that applies to a skill based on its key ability.
    /// </summary>
    public int GetAbilityModForSkill(Skill skill)
    {
        switch (skill.KeyAbility)
        {
            case AbilityType.STR: return STRMod;
            case AbilityType.DEX: return DEXMod;
            case AbilityType.CON: return CONMod;
            case AbilityType.WIS: return WISMod;
            case AbilityType.INT: return INTMod;
            case AbilityType.CHA: return CHAMod;
            default: return 0;
        }
    }

    // ========== DAMAGE MODIFIER HELPERS (D&D 3.5) ==========

    /// <summary>
    /// Apply a Strength damage multiplier: a bonus is multiplied and rounded down, a penalty applies in full (PHB
    /// p.113-114, p.134; owner interpretation 2026-10-11, CMB-161). Natural attacks use the same helper
    /// (<see cref="NaturalAttackDefinition.GetDamageBonus"/>).
    /// </summary>
    private static int ApplyStrengthDamageMultiplier(int strengthMod, float multiplier)
        => CombatCalculationService.ApplyStrDamageMultiplier(strengthMod, multiplier);

    /// <summary>
    /// Calculate the STR-based damage bonus for a weapon based on its DamageModifierType.
    /// Returns the integer bonus to add to damage (can be negative for low STR).
    /// </summary>
    /// <param name="weapon">The weapon being used (null = unarmed, uses full STR)</param>
    /// <param name="isOffHand">True if this is an off-hand attack (overrides to 0.5× STR bonus)</param>
    public int GetWeaponDamageModifier(ItemData weapon, bool isOffHand = false)
    {
        if (weapon != null && (weapon.NoStrengthToDamage || weapon.HasSpecialProperty("no_str_damage")))
            return 0;

        if (isOffHand)
        {
            // Off-hand: 0.5× STR bonus, but STR penalties are applied at full value.
            return ApplyStrengthDamageMultiplier(STRMod, 0.5f);
        }

        if (weapon == null)
        {
            // Unarmed: full STR
            return STRMod;
        }

        switch (weapon.DmgModType)
        {
            case DamageModifierType.None:
                return 0;

            case DamageModifierType.Strength:
                return STRMod;

            case DamageModifierType.StrengthOneAndHalf:
                return ApplyStrengthDamageMultiplier(STRMod, 1.5f);

            case DamageModifierType.StrengthHalf:
                return ApplyStrengthDamageMultiplier(STRMod, 0.5f);

            case DamageModifierType.Composite:
                // Add STR up to the composite rating (minimum 0 — negative STR still applies fully)
                if (STRMod <= 0) return STRMod; // Negative STR always applies
                return Mathf.Min(STRMod, weapon.CompositeRating);

            default:
                return STRMod;
        }
    }

    /// <summary>
    /// Get a descriptive string for the damage modifier type applied by a weapon.
    /// Used in combat log display. A Strength penalty is never halved or multiplied (CMB-161), so with a penalty the
    /// off-hand and two-handed shares read plain "STR".
    /// </summary>
    /// <param name="weapon">The weapon being used</param>
    /// <param name="isOffHand">True if off-hand attack</param>
    public string GetDamageModifierDescription(ItemData weapon, bool isOffHand = false)
    {
        if (weapon != null && (weapon.NoStrengthToDamage || weapon.HasSpecialProperty("no_str_damage")))
            return "no STR modifier";

        bool strPenalty = STRMod < 0;
        if (isOffHand) return strPenalty ? "STR" : "0.5× STR";

        if (weapon == null) return "STR";

        switch (weapon.DmgModType)
        {
            case DamageModifierType.None:
                return "";
            case DamageModifierType.Strength:
                if (weapon.IsThrown) return "thrown, STR";
                return "STR";
            case DamageModifierType.StrengthOneAndHalf:
                return strPenalty ? "STR" : "1.5× STR";
            case DamageModifierType.StrengthHalf:
                return strPenalty ? "STR" : "0.5× STR";
            case DamageModifierType.Composite:
                return $"composite +{weapon.CompositeRating}";
            default:
                return "STR";
        }
    }

    /// <summary>
    /// Roll just the weapon damage dice (no modifiers). Used for combat log breakdown.
    /// </summary>
    public int RollBaseDamage(int damageDice, int damageCount)
    {
        int total = 0;
        for (int i = 0; i < damageCount; i++)
        {
            total += UnityEngine.Random.Range(1, damageDice + 1);
        }
        return total;
    }

    /// <summary>
    /// Roll damage using the weapon's DamageModifierType system instead of a raw strMultiplier.
    /// </summary>
    public int RollDamageWithModType(int damageDice, int damageCount, int bonusDamage, int damageModifier)
    {
        int total = 0;
        for (int i = 0; i < damageCount; i++)
        {
            total += UnityEngine.Random.Range(1, damageDice + 1);
        }
        total += damageModifier + bonusDamage;
        return Mathf.Max(1, total);
    }
}