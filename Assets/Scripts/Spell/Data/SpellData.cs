using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DND35e.Identifiers;

[Serializable]
public class SpellAvailability
{
    public string ClassName;
    public int Level;
    public string Domain;

    public SpellAvailability(string className, int level, string domain = null)
    {
        ClassName = className;
        Level = level;
        Domain = domain;
    }

    public bool MatchesClass(string className)
    {
        return !string.IsNullOrWhiteSpace(className) &&
               string.Equals(ClassName, className, StringComparison.OrdinalIgnoreCase);
    }

    public bool MatchesDomain(string domain)
    {
        return !string.IsNullOrWhiteSpace(domain) &&
               !string.IsNullOrWhiteSpace(Domain) &&
               string.Equals(Domain, domain, StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// Defines a spell's properties according to D&D 3.5e rules.
/// Analogous to ItemData for weapons/armor.
/// </summary>
[Serializable]
public class SpellData
{
    // ========== IDENTITY ==========
    public string SpellId;          // Unique key (e.g., SpellNames.MAGIC_MISSILE)
    public string Name;             // Display name (e.g., "Magic Missile")
    public string Description;      // Short description
    public int SpellLevel;          // 0 = cantrip, 1 = 1st level, etc.
    public string School;           // Evocation, Conjuration, Necromancy, Abjuration, etc.

    // ========== CLASSES ==========
    /// <summary>Legacy class list field (kept for backward compatibility with existing spell declarations).</summary>
    public string[] ClassList;

    /// <summary>
    /// Availability metadata for class/domain spell list membership.
    /// A spell may have multiple entries (e.g., Cleric 1 + Healing domain 1).
    /// </summary>
    public List<SpellAvailability> AvailableFor = new List<SpellAvailability>();

    public void AddAvailability(string className, int level, string domain = null)
    {
        if (string.IsNullOrWhiteSpace(className))
            return;

        bool exists = AvailableFor.Any(a =>
            a != null &&
            a.MatchesClass(className) &&
            a.Level == level &&
            (string.IsNullOrWhiteSpace(domain)
                ? string.IsNullOrWhiteSpace(a.Domain)
                : a.MatchesDomain(domain)));

        if (!exists)
            AvailableFor.Add(new SpellAvailability(className, level, domain));
    }

    public void EnsureAvailabilityFromLegacyClassList()
    {
        if (ClassList == null || ClassList.Length == 0)
            return;

        for (int i = 0; i < ClassList.Length; i++)
        {
            AddAvailability(ClassList[i], SpellLevel);
        }

        // D&D 3.5e PHB: Sorcerers and Wizards share the same arcane spell list (Sor/Wiz).
        // If a legacy ClassList includes one but not the other, add the missing class
        // so both can access the spell at the same level.
        bool hasWizard = ClassList.Any(c => string.Equals(c, "Wizard", StringComparison.OrdinalIgnoreCase));
        bool hasSorcerer = ClassList.Any(c => string.Equals(c, "Sorcerer", StringComparison.OrdinalIgnoreCase));
        if (hasWizard && !hasSorcerer)
            AddAvailability("Sorcerer", SpellLevel);
        else if (hasSorcerer && !hasWizard)
            AddAvailability("Wizard", SpellLevel);
    }

    public bool IsAvailableFor(string className, int spellLevel)
    {
        if (string.IsNullOrWhiteSpace(className))
            return false;

        if (AvailableFor != null && AvailableFor.Count > 0)
        {
            return AvailableFor.Any(a =>
                a != null &&
                a.MatchesClass(className) &&
                string.IsNullOrWhiteSpace(a.Domain) &&
                a.Level == spellLevel);
        }

        if (SpellLevel != spellLevel || ClassList == null)
            return false;

        // Fallback: check ClassList directly, treating Sorcerer/Wizard as interchangeable
        string altClass = null;
        if (string.Equals(className, "Sorcerer", StringComparison.OrdinalIgnoreCase))
            altClass = "Wizard";
        else if (string.Equals(className, "Wizard", StringComparison.OrdinalIgnoreCase))
            altClass = "Sorcerer";

        return ClassList.Any(cls =>
            string.Equals(cls, className, StringComparison.OrdinalIgnoreCase) ||
            (altClass != null && string.Equals(cls, altClass, StringComparison.OrdinalIgnoreCase)));
    }

    public bool IsAvailableForDomain(string domainName)
    {
        if (string.IsNullOrWhiteSpace(domainName) || AvailableFor == null)
            return false;

        return AvailableFor.Any(a => a != null && a.MatchesDomain(domainName));
    }

    public int GetSpellLevelFor(string className, string domain = null)
    {
        if (string.IsNullOrWhiteSpace(className))
            return -1;

        if (AvailableFor != null && AvailableFor.Count > 0)
        {
            SpellAvailability availability;
            if (string.IsNullOrWhiteSpace(domain))
            {
                availability = AvailableFor
                    .Where(a => a != null && a.MatchesClass(className) && string.IsNullOrWhiteSpace(a.Domain))
                    .OrderBy(a => a.Level)
                    .FirstOrDefault();
            }
            else
            {
                availability = AvailableFor
                    .Where(a => a != null && a.MatchesClass(className) && a.MatchesDomain(domain))
                    .OrderBy(a => a.Level)
                    .FirstOrDefault();
            }

            if (availability != null)
                return availability.Level;
        }

        if (ClassList != null && ClassList.Any(cls => string.Equals(cls, className, StringComparison.OrdinalIgnoreCase)))
            return SpellLevel;

        return -1;
    }

    // ========== DESCRIPTORS ==========
    /// <summary>
    /// D&D 3.5e spell descriptors (alignment, energy, etc.). Used for domain CL bonuses.
    /// Example: Protection from Evil has SpellDescriptor.Good; Cure spells have SpellDescriptor.Healing.
    /// </summary>
    public SpellDescriptor Descriptors;

    /// <summary>Check if this spell has a specific descriptor.</summary>
    public bool HasDescriptor(SpellDescriptor descriptor) => (Descriptors & descriptor) != 0;

    // ========== TARGETING ==========
    public SpellTargetType TargetType;  // SingleEnemy, SingleAlly, Self, Area

    /// <summary>
    /// Primary spell range definition. Use standard D&D 3.5e categories where possible.
    /// If set to a non-custom category, legacy range fields are auto-synchronized.
    /// </summary>
    private SpellRangeCategory _rangeCategory = SpellRangeCategory.Custom;
    public SpellRangeCategory RangeCategory
    {
        get => _rangeCategory;
        set
        {
            _rangeCategory = value;
            if (_rangeCategory != SpellRangeCategory.Custom)
            {
                SpellRanges.Configure(this, _rangeCategory);
            }
        }
    }

    // Legacy/manual range fields retained for backward compatibility and custom formulas.
    public int RangeSquares;            // Base range in squares (-1 = self, 1 = touch)
    public int RangeIncreasePerLevels;  // Optional scaling: +RangeIncreaseSquares per N caster levels (round down)
    public int RangeIncreaseSquares;    // Optional scaling amount in squares
    public int AreaRadius;              // For area spells, radius in squares (0 = single target)

    /// <summary>
    /// Configure this spell with one of the standard D&D 3.5e range categories.
    /// </summary>
    public void SetRange(SpellRangeCategory range)
    {
        RangeCategory = range;
    }

    public void SetRangeClose() => SetRange(SpellRangeCategory.Close);
    public void SetRangeMedium() => SetRange(SpellRangeCategory.Medium);
    public void SetRangeLong() => SetRange(SpellRangeCategory.Long);

    /// <summary>
    /// Convenience factory for creating a SpellData instance preconfigured
    /// with a standard range category.
    /// </summary>
    public static SpellData CreateWithRange(SpellRangeCategory range)
    {
        return new SpellData { RangeCategory = range };
    }

    /// <summary>
    /// Returns the effective range category (explicit category if set; otherwise auto-detected from legacy values).
    /// </summary>
    public SpellRangeCategory GetEffectiveRangeCategory()
    {
        if (RangeCategory != SpellRangeCategory.Custom)
            return RangeCategory;

        return SpellRanges.TryDetectCategory(RangeSquares, RangeIncreasePerLevels, RangeIncreaseSquares, out var detected)
            ? detected
            : SpellRangeCategory.Custom;
    }

    private void GetEffectiveRangeProfile(out int baseSquares, out int increasePerLevels, out int increaseSquares)
    {
        var category = GetEffectiveRangeCategory();
        if (SpellRanges.TryGetStandardRangeProfile(category, out baseSquares, out increasePerLevels, out increaseSquares))
            return;

        baseSquares = RangeSquares;
        increasePerLevels = RangeIncreasePerLevels;
        increaseSquares = RangeIncreaseSquares;
    }

    private int GetEffectiveBaseRangeSquares()
    {
        GetEffectiveRangeProfile(out int baseSquares, out _, out _);
        return baseSquares;
    }

    private int GetEffectiveRangeIncreasePerLevels()
    {
        GetEffectiveRangeProfile(out _, out int increasePerLevels, out _);
        return increasePerLevels;
    }

    private int GetEffectiveRangeIncreaseSquares()
    {
        GetEffectiveRangeProfile(out _, out _, out int increaseSquares);
        return increaseSquares;
    }

    /// <summary>
    /// Returns effective range in squares for a given caster level.
    /// Scaling uses integer division (round down), e.g. 5 + floor(level/2).
    /// </summary>
    public int GetRangeSquaresForCasterLevel(int casterLevel)
    {
        int baseRange = GetEffectiveBaseRangeSquares();

        // Preserve sentinel values and touch/self behavior.
        if (baseRange <= 0) return baseRange;

        int increasePerLevels = GetEffectiveRangeIncreasePerLevels();
        int increaseSquares = GetEffectiveRangeIncreaseSquares();

        if (increasePerLevels <= 0 || increaseSquares <= 0 || casterLevel <= 0)
            return baseRange;

        int increments = casterLevel / increasePerLevels;
        return baseRange + (increments * increaseSquares);
    }


    // ========== TOUCH ATTACK METADATA ==========
    /// <summary>Whether this spell is a touch spell (used for held charge and targeting UX).</summary>
    public bool IsTouch;
    /// <summary>Whether this spell uses a melee touch attack (vs touch AC) when applicable.</summary>
    public bool IsMeleeTouch;
    /// <summary>Whether this spell uses a ranged touch attack (vs touch AC) when applicable.</summary>
    public bool IsRangedTouch;

    /// <summary>
    /// Returns true if this spell should be treated as a touch spell.
    /// Falls back to range/target heuristics for backward compatibility.
    /// </summary>
    public bool IsTouchSpell()
    {
        if (IsTouch || IsMeleeTouch || IsRangedTouch) return true;
        return TargetType == SpellTargetType.Touch || GetEffectiveBaseRangeSquares() == 1;
    }

    /// <summary>
    /// Returns true if this spell should use a melee touch attack roll.
    /// Falls back to simple range heuristic for backward compatibility.
    /// </summary>
    public bool IsMeleeTouchSpell()
    {
        if (IsMeleeTouch) return true;
        if (IsRangedTouch) return false;
        return IsTouchSpell() && GetEffectiveBaseRangeSquares() <= 1;
    }

    /// <summary>
    /// A touch spell that touches several targets (Chill Touch, one touch per caster level, PHB p.209; Hide from Undead, one
    /// creature per caster level, PHB p.241; Protection from Spells, one per 4 levels, PHB p.266). PHB p.176: such a
    /// spell's charge cannot be held; every target must be touched in the round the casting is finished
    /// (<see cref="CanHoldCharge"/>; batch 11 step 27).
    /// </summary>
    public bool TouchesMultipleTargets;

    /// <summary>
    /// Whether this spell's charge can be held (PHB p.141, p.176): a melee touch spell with no area that is not cast on
    /// the caster alone and does not touch several targets (<see cref="TouchesMultipleTargets"/>). The cast core's hold
    /// legality (GameManager.CheckHoldChargeLegality), its missed-touch hold (MissedTouchHoldsCharge), the PC touch prompt
    /// and the AI's hold choice all read it.
    /// </summary>
    public bool CanHoldCharge()
        => IsMeleeTouchSpell() && AoEShapeType == AoEShape.None && TargetType != SpellTargetType.Self && !TouchesMultipleTargets;

    /// <summary>
    /// Returns true if this spell should use a ranged touch attack roll.
    /// Falls back to simple range heuristic for backward compatibility.
    /// </summary>
    public bool IsRangedTouchSpell()
    {
        if (IsRangedTouch) return true;
        if (IsMeleeTouch) return false;
        return IsTouchSpell() && GetEffectiveBaseRangeSquares() > 1;
    }
    // ========== AREA OF EFFECT ==========
    /// <summary>Shape of the AoE (None = single target, Burst = radius, Cone = emanation from caster).</summary>
    public AoEShape AoEShapeType;
    /// <summary>Size of the AoE in grid squares. For Burst: radius. For Cone: length.</summary>
    public int AoESizeSquares;
    /// <summary>
    /// The height in feet of a cylinder (Flame Strike, Ice Storm 40; Sleet Storm 20), of a spread the text caps at a height
    /// (the fogs and clouds, "20 ft. high") or of a one-square vertical effect (Call Lightning's 30-ft. bolt); 0 for none
    /// (a burst is then a sphere). Read by AreaVolume.ForPlacedSpell (batch 16 step 5, DR11); Widen Spell doubles it.
    /// </summary>
    public int AreaHeightFeet;
    /// <summary>
    /// True for a cylinder-shaped spell (Flame Strike, Ice Storm, Sleet Storm): its point of origin is the centre of the
    /// circle at its top and the spell shoots down from it through <see cref="AreaHeightFeet"/> (PHB p.175). False for a
    /// spread capped at a height (the fogs and clouds, Black Tentacles), which fills up from its point of origin. Read by
    /// AreaVolume.ForPlacedSpell (batch 16 step 5 review).
    /// </summary>
    public bool AreaIsCylinder;
    /// <summary>
    /// True for an effect on the ground's surface (Entangle's plants, Spike Stones, Soften Earth and Stone, Plant Growth;
    /// Grease is its own path): it affects only a creature standing on the ground, never a flier (DR12, batch 16 step 5).
    /// </summary>
    public bool AreaOnGround;
    /// <summary>How far the AoE origin can be placed from the caster (in squares). For cones, this is 0 (originates from caster).</summary>
    public int AoERangeSquares;
    /// <summary>Who is affected by the AoE (All, AlliesOnly, EnemiesOnly).</summary>
    public AoETargetFilter AoEFilter;

    // ========== EFFECTS ==========
    public SpellEffectType EffectType;  // Damage, Healing, Buff, Debuff
    public int DamageDice;              // Sides of damage die (e.g., 6 for d6)
    public int DamageCount;             // Number of dice
    public int BonusDamage;             // Flat bonus (e.g., per missile for Magic Missile)
    /// <summary>
    /// True when a custom handler of both cast pipelines rolls and deals this Damage spell's damage, so the generic
    /// damage branch of SpellCaster.Cast deals none (SPL-124). DamageDice/DamageCount stay set for AI scoring and UI.
    /// </summary>
    public bool DamageResolvedByHandler;
    /// <summary>
    /// True when the spell's ApplySpellBuff branch does all of its healing (Heal: 10 points per level, PHB p.239;
    /// Resurrection), or when the spell restores no hit points (Restoration, Remove Disease, Remove Paralysis, Make Whole),
    /// so the generic healing branch of SpellCaster.Cast heals nothing (SPL-037).
    /// </summary>
    public bool HealingResolvedByHandler;
    public string DamageType;           // "fire", "cold", "acid", "force", "negative", "positive"
    public bool AutoHit;                // True for Magic Missile (no attack roll)
    public bool AllowsSavingThrow;      // Whether targets get a save
    public string SavingThrowType;      // "Reflex", "Will", "Fortitude"
    public int SaveDC;                  // 0 = computed (10 + spell level + casting mod)
    public bool SaveHalves;             // True if save halves damage (e.g., Acid Splash)

    /// <summary>
    /// True for a "partial" save whose damage always lands (Sound Burst, PHB p.281: the save only avoids the stun its
    /// handler applies): SpellCaster.Cast deals the full damage whatever the save, and the handler reads the save from the
    /// cast's result. Without it a successful save that does not halve negates the damage (SPL-142).
    /// </summary>
    public bool DamageUnaffectedBySave;
    public bool SpellResistanceApplies; // True if target SR can negate the spell on a caster-level check

    /// <summary>
    /// True for [Mind-Affecting] spells/effects.
    /// Use this for broad mind-affecting mechanics (for example: undead/construct immunity).
    /// </summary>
    public bool IsMindAffecting;

    /// <summary>
    /// The spell grants its caster ongoing control over the subject (PHB p.266: charm effects and compulsions that grant
    /// ongoing control), so a ward against control (Protection from Evil, Good, Law or Chaos, a Magic Circle) suppresses it
    /// while the ward lasts, whatever the caster's alignment; the spell still targets the subject and takes hold, and its
    /// control resumes if the ward ends first (ControlWardRules; R15, batch 15 step 17, SPL-137).
    ///
    /// Set (audit of 2026-11-30, a delegated RAW reading, RULES_COVERAGE 4.1): Charm Person, Charm Monster, Dominate Person,
    /// Dominate Animal, Command Undead and Command Plants (the two PHB p.211 command spells give the caster control whatever
    /// their school, mindless subjects included).
    /// Not set: compulsions that give no one control (Sleep, Deep Slumber, Hold Person, Hold Monster, Hypnotism, Daze,
    /// Hideous Laughter), fear and morale effects.
    /// </summary>
    public bool BlockedByProtectionFromAlignment;

    // ========== BUFF/DEBUFF ==========
    public int BuffACBonus;             // AC bonus (Mage Armor = +4); with BuffType NaturalArmorBuffType, an enhancement bonus to natural armor (Barkskin)
    /// <summary>BuffType of a spell whose BuffACBonus is an enhancement bonus to natural armor (Barkskin, PHB p.203), not an armor bonus.</summary>
    public const string NaturalArmorBuffType = "natural_armor";
    /// <summary>
    /// LEGACY rounds count (0 = none, -1 = hours/level). It sets no duration: DurationType, DurationValue and
    /// DurationScalesWithLevel do, through SpellDurationRules (SPL-002); registration turns a spell that sets only this field
    /// into a real duration and warns. Still read by Extend's legacy doubling,
    /// SpellcastingComponent.ApplyBuff (the ActiveBuffs countdown) and AISpellcastingStrategist's long-duration pre-buff check.
    /// </summary>
    public int BuffDurationRounds;
    public string BuffType;             // LEGACY: "armor", SpellNames.SHIELD, "morale", etc. — use BuffBonusType enum instead

    /// <summary>
    /// D&D 3.5e bonus type enum for proper stacking rule enforcement.
    /// Preferred over the legacy string BuffType field.
    /// If not explicitly set (Untyped), falls back to parsing BuffType string.
    /// </summary>
    public BonusType BuffBonusType;

    /// <summary>Whether BuffBonusType was explicitly set (vs. defaulting to Untyped).</summary>
    public bool BonusTypeExplicitlySet;

    /// <summary>
    /// Get the effective BonusType for this spell. If BuffBonusType was explicitly set, use it.
    /// Otherwise, parse the legacy BuffType string for backward compatibility.
    /// </summary>
    public BonusType GetEffectiveBonusType()
    {
        if (BonusTypeExplicitlySet) return BuffBonusType;
        return BonusTypeHelper.FromString(BuffType);
    }

    // ========== DURATION SYSTEM (D&D 3.5e) ==========
    /// <summary>How the spell's duration is measured (Instantaneous, Rounds, Minutes, Hours, Permanent, Concentration).</summary>
    public DurationType DurationType;
    /// <summary>Base duration value (e.g., 1 for "1 min/level", 3 for "3 rounds").</summary>
    public int DurationValue;
    /// <summary>Whether duration scales with caster level (e.g., "1 min/level" = true, "3 rounds" = false).</summary>
    public bool DurationScalesWithLevel;
    /// <summary>Whether the caster can dismiss the spell early as a standard action.</summary>
    public bool IsDismissible;
    /// <summary>
    /// The PHB duration line, for display only, when the unit fields above cannot write it: a rolled duration ("1d6+2
    /// rounds"), a compound one ("Concentration + 1 round/level") or a capped one. Null otherwise; it never changes the
    /// rounds a spell lasts (<see cref="SpellDurationRules.Rounds"/>).
    /// </summary>
    public string DurationText;

    /// <summary>
    /// For a Concentration-duration spell whose duration is "concentration + N rounds" (Hypnotic Pattern, Minor Image,
    /// Summon Swarm +2; Rage, Lullaby, Rainbow Pattern +1 round/level): the rounds it keeps going after the caster stops
    /// concentrating, however the concentration ends (PHB p.176; <see cref="ConcentrationRules.TailRounds"/>). 0 = none.
    /// </summary>
    public int ConcentrationTailRounds;
    /// <summary>Whether <see cref="ConcentrationTailRounds"/> is per caster level ("+1 round/level").</summary>
    public bool ConcentrationTailScalesWithLevel;
    /// <summary>
    /// For a Concentration-duration spell with an "up to X" limit (Calm Emotions 1 round/level, Detect Magic 1 min./level):
    /// the most rounds the caster can keep it going (PHB p.176; <see cref="ConcentrationRules.MaxRounds"/>). 0 = no limit.
    /// </summary>
    public int ConcentrationMaxRounds;
    /// <summary>Whether <see cref="ConcentrationMaxRounds"/> is per caster level.</summary>
    public bool ConcentrationMaxScalesWithLevel;

    // ========== HEALING ==========
    public int HealDice;                // Sides of healing die
    public int HealCount;               // Number of dice
    public int BonusHealing;            // Flat bonus healing (the caster-level part of a Cure spell is LevelBonusPerLevels/LevelBonusMax)

    // ========== CASTER-LEVEL SCALING (SpellDiceRules, SPL-005) ==========
    // They scale the spell's own dice: the healing dice of a Healing spell, the damage dice otherwise. A spell whose
    // custom handler rolls its damage scales in that handler and leaves them at 0.
    /// <summary>One die per this many caster levels replaces DamageCount/HealCount (0 = fixed count). Burning Hands: 1.</summary>
    public int ScalingDicePerLevels;
    /// <summary>Most dice <see cref="ScalingDicePerLevels"/> gives (0 = no cap). Burning Hands: 5.</summary>
    public int ScalingDiceMax;
    /// <summary>+1 to the flat bonus per this many caster levels (0 = none). Cure Light Wounds: 1.</summary>
    public int LevelBonusPerLevels;
    /// <summary>Largest bonus <see cref="LevelBonusPerLevels"/> gives (0 = no cap). Cure Light Wounds: 5.</summary>
    public int LevelBonusMax;
    /// <summary>Positive (Cure) or negative (Inflict) energy: inverted on undead, no effect on constructs (SpellDiceRules.OutcomeFor).</summary>
    public SpellEnergy Energy;

    // ========== CASTING ==========
    public SpellActionType ActionType;  // Standard, FullRound, Swift, Free
    /// <summary>
    /// The casting time in rounds when it is longer than one (PHB p.174), else 0. It counts outside a fight only
    /// (GameManager.RunOutOfFight; gameplay loop step 30); in a fight such a spell is still cast by its ActionType (SPL-167).
    /// </summary>
    public int CastingTimeRounds;
    public bool ProvokesAoO;            // Most spells provoke AoO (true by default)
    public bool HasVerbalComponent = true; // Most spells include verbal components unless explicitly overridden.
    public bool HasSomaticComponent = true; // Most spells include somatic components unless explicitly overridden.
    // The material, focus and divine focus flags below come from the spell's PHB Components line
    // (SpellComponentLines.Apply, run by SpellDatabase.Register; batch 11 step 17): a spell block does not set them.
    public bool HasMaterialComponent = false; // M, or the arcane side of M/DF (PHB p.174).
    /// <summary>F, or the arcane side of F/DF (PHB p.174): a focus, not consumed (SpellComponentRules).</summary>
    public bool HasFocusComponent = false;
    public bool HasDivineFocus = false; // DF, alone or as the divine side of M/DF or F/DF (PHB p.174).
    /// <summary>
    /// "M/DF" on the Components line (PHB p.175): the arcane version needs the material component, the divine version a
    /// divine focus instead (<see cref="CastComponentRules.DivineFocusReplacesMaterial"/>). Not set for "M, DF" (both).
    /// </summary>
    public bool MaterialOrDivineFocus = false;
    /// <summary>
    /// "F/DF" on the Components line (PHB p.174): the arcane version needs the focus, the divine version a divine focus
    /// instead (SpellComponentRules). Not set for "F, DF" (both).
    /// </summary>
    public bool FocusOrDivineFocus = false;
    // ========== SPECIAL ==========
    /// <summary>Above 0 for a missile spell (Magic Missile). Not the number a cast fires: that is SpellCaster.MissileCountFor (1 at CL 1, +1 per 2 CL above 1st, at most 5).</summary>
    public int MissileCount;

    // ========== PLACEHOLDER & BUFF DETAIL ==========
    /// <summary>Whether this spell's mechanics are not yet fully implemented.</summary>
    public bool IsPlaceholder;
    /// <summary>Reason/description for placeholder status (e.g., "[PLACEHOLDER - Summoning not implemented]").</summary>
    public string PlaceholderReason;

    // ========== STAT BUFF DETAILS ==========
    /// <summary>Stat to buff (e.g., "STR", "DEX", "CON", "attack", "saves").</summary>
    public string BuffStatName;
    /// <summary>Stat bonus amount (e.g., +4 for Bull's Strength enhancement bonus to STR).</summary>
    public int BuffStatBonus;
    /// <summary>Shield bonus to AC (separate from armor for stacking).</summary>
    public int BuffShieldBonus;
    /// <summary>Deflection bonus to AC.</summary>
    public int BuffDeflectionBonus;
    /// <summary>Temporary HP granted.</summary>
    public int BuffTempHP;
    /// <summary>Attack bonus (morale, luck, etc.).</summary>
    public int BuffAttackBonus;
    /// <summary>Damage bonus (morale, luck, etc.).</summary>
    public int BuffDamageBonus;
    /// <summary>Save bonus (morale, luck, etc.).</summary>
    public int BuffSaveBonus;

    /// <summary>The <see cref="BuffSkillName"/> that means every skill check (Heroism, Prayer).</summary>
    public const string AllSkillsBuffSkillName = "All";

    /// <summary>Skill to buff (e.g., "Jump"), or <see cref="AllSkillsBuffSkillName"/> for every skill check.</summary>
    public string BuffSkillName;
    /// <summary>Skill bonus amount. If 0, spell-specific logic can compute it from caster level.</summary>
    public int BuffSkillBonus;

    /// <summary>Land speed bonus in feet (e.g., Expeditious Retreat +30 ft enhancement).</summary>
    public int BuffSpeedBonusFeet;


    // ========== ADVANCED MITIGATION BUFFS ==========
    /// <summary>Typed damage resistance amount granted by this spell (e.g., Resist Fire 10).</summary>
    public int BuffDamageResistanceAmount;
    /// <summary>Damage type for BuffDamageResistanceAmount.</summary>
    public global::DamageType BuffDamageResistanceType = global::DamageType.Untyped;

    /// <summary>Typed immunity granted by this spell.</summary>
    public global::DamageType BuffDamageImmunityType = global::DamageType.Untyped;

    /// <summary>Damage reduction amount granted by this spell (e.g., DR 10/magic).</summary>
    public int BuffDamageReductionAmount;
    /// <summary>Bypass tags for the granted DR.</summary>
    public DamageBypassTag BuffDamageReductionBypass = DamageBypassTag.None;
    /// <summary>If true, granted DR applies only against ranged weapon attacks.</summary>
    public bool BuffDamageReductionRangedOnly;
    // ========== METAMAGIC TRACKING ==========
    /// <summary>
    /// Original spell level before metamagic adjustments.
    /// Set on a prepared metamagic slot's spell (SpellcastingComponent.GetUniqueAvailableSpells, GetCastablePreparedSpells).
    /// </summary>
    public int BaseSpellLevel;

    /// <summary>
    /// Effective spell level after metamagic adjustments (capped at 9).
    /// This is the slot level consumed. Set on a prepared metamagic slot's spell (the slot's level).
    /// </summary>
    public int EffectiveSpellLevel;

    /// <summary>
    /// List of metamagic feats applied to this spell instance.
    /// Empty for unmodified spells.
    /// </summary>
    public List<MetamagicFeatId> AppliedMetamagics = new List<MetamagicFeatId>();

    /// <summary>Whether any metamagic was applied by a rod.</summary>
    public bool HasRodMetamagic;

    /// <summary>
    /// Reference to the MetamagicData used for this casting (for SpellCaster resolution): a prepared metamagic slot's
    /// metamagic, or the metamagic SpellCaster.ApplyMetamagicToSpellData stamped on a cast's clone (batch 11 step 19).
    /// </summary>
    [NonSerialized]
    public MetamagicData MetamagicDataRef;

    /// <summary>
    /// True on the spell of a prepared metamagic slot (SpellcastingComponent.GetUniqueAvailableSpells and
    /// GetCastablePreparedSpells, the AI's list since batch 11 step 21): only such a spell counts against metamagic slots of its metamagic
    /// (SpellcastingComponent.CountAvailablePreparedSpell). A cast's clone stamped by SpellCaster.ApplyMetamagicToSpellData
    /// carries its metamagic in <see cref="MetamagicDataRef"/> without this flag, so the spell menu's counts never read it
    /// (batch 11 step 19). <see cref="Clone"/> clears it with the reference; SpellCastRequest.CloneForCast keeps both.
    /// </summary>
    [NonSerialized]
    public bool IsPreparedMetamagicSlotSpell;

    /// <summary>
    /// The metamagic the AI chose to apply when it casts this spell spontaneously (batch 11 step 28, AI-001): set only on
    /// the AI's candidate clone of a known spell (AiMetamagicPlanner.CandidateFor), never on a database template, so the
    /// AI's legality probes, target choice and cast all carry the choice through SpellCastRequest.AiMetamagicFor, as a
    /// prepared metamagic slot's spell carries its slot's (<see cref="IsPreparedMetamagicSlotSpell"/>). The rules code never
    /// reads it: the cast's request takes the metamagic and its spell is a fresh clone. <see cref="Clone"/> clears it.
    /// </summary>
    [NonSerialized]
    public MetamagicData AiChosenMetamagic;

    /// <summary>
    /// The level of the cleric's prepared spell the AI chose to give up to cast this cure or inflict spell spontaneously
    /// (PHB p.32; CHR-070), or -1 for none: set only on the AI's candidate clone (AiConversionPlanner.Candidates), never
    /// on a database template, so the AI's legality probes and its cast build the conversion source from it
    /// (SpellCastRequest.AiSourceFor), as the spell menu's Convert button does for a PC (GameManager.BuildSpellMenuCastSource).
    /// The rules code never reads it. <see cref="Clone"/> clears it.
    /// </summary>
    [NonSerialized]
    public int AiConversionLevel = -1;

    /// <summary>The SpellId of the prepared spell the AI gives up with <see cref="AiConversionLevel"/>; null with none.</summary>
    [NonSerialized]
    public string AiConversionSacrificeId;

    /// <summary>
    /// The class the AI's metamagic candidate was tested as (a multiclass caster's spontaneous class; AiMetamagicPlanner,
    /// batch 15 step 7 review), so its cast spends that class (SpellCastRequest.AiSourceFor passes it to CastSource.ForSlot);
    /// null on any other spell. Set only on the AI's candidate clone, never on a database template; the rules code never
    /// reads it. <see cref="Clone"/> clears it.
    /// </summary>
    [NonSerialized]
    public string AiCastingClass;

    /// <summary>
    /// The scroll or wand the AI would cast this spell from (batch 15 step 16, AI-009; R13): set only on the AI's
    /// candidate clone of an item's spell (AiItemCastCandidates, built by GameManager.BuildScrollPipelineSpell or
    /// BuildWandPipelineSpell at the item's caster level), never on a database template, so the AI's legality probes,
    /// target choice and scoring read the item source (SpellCastRequest.AiSourceFor, ForAI) and its cast goes through
    /// the use-item entry. The rules code never reads it. <see cref="Clone"/> clears it.
    /// </summary>
    [NonSerialized]
    public CastSource AiItemSource;

    /// <summary>The metamagic of the item behind <see cref="AiItemSource"/> (a scroll's or wand's stored metamagic), or null. <see cref="Clone"/> clears it.</summary>
    [NonSerialized]
    public MetamagicData AiItemMetamagic;

    /// <summary>
    /// The spell-like ability the AI would use this spell as (batch 16 step 15; MM p.315): set only on an AI candidate
    /// clone built by SpellLikeAbilityRules.AiCandidate (its DC already preset), never on a database template, so the AI's
    /// legality probes and its cast read a <see cref="CastSourceKind.SpellLike"/> source (SpellCastRequest.AiSourceFor,
    /// ForAI) and spend a use, not a slot. The rules code never reads it. <see cref="Clone"/> clears it.
    /// </summary>
    [NonSerialized]
    public CastSource AiSpellLikeSource;

    /// <summary>
    /// True on a spell-like use's clone (SpellLikeAbilityRules.BuildSpell) when its user is telepathic (batch 16 step 17):
    /// its language-dependent effect needs no sound, so deafness and Silence do not stop it, though the listener still
    /// needs a language (LanguageDependentRules.SpellProblem; delegated RAW reading 2026-12-02, MM p.187). Never set on a
    /// database template; <see cref="Clone"/> keeps it, because a clone of that use is still that use.
    /// </summary>
    [NonSerialized]
    public bool SpellLikeTelepathic;

    /// <summary>
    /// The duration line is "Instantaneous/..." with a timed part after the instantaneous effect (Death Knell, PHB p.217:
    /// Instantaneous/10 minutes per HD of subject): Extend Spell doubles that timed part (SpellDurationRules.IsExtendable;
    /// delegated RAW reading 2026-10-14).
    /// </summary>
    public bool HasTimedAftereffect;

    /// <summary>Whether this spell has any metamagic applied.</summary>
    public bool HasMetamagic => AppliedMetamagics != null && AppliedMetamagics.Count > 0;

    /// <summary>Check if a specific metamagic was applied to this spell.</summary>
    public bool HasMetamagicType(MetamagicFeatId type)
    {
        return AppliedMetamagics != null && AppliedMetamagics.Contains(type);
    }

    /// <summary>Clone this spell data for independent modification.</summary>
    public SpellData Clone()
    {
        SpellData clone = (SpellData)this.MemberwiseClone();
        clone.AvailableFor = AvailableFor != null
            ? AvailableFor
                .Where(a => a != null)
                .Select(a => new SpellAvailability(a.ClassName, a.Level, a.Domain))
                .ToList()
            : new List<SpellAvailability>();
        // Deep clone metamagic tracking
        clone.AppliedMetamagics = AppliedMetamagics != null
            ? new List<MetamagicFeatId>(AppliedMetamagics)
            : new List<MetamagicFeatId>();
        clone.MetamagicDataRef = null; // Don't share mutable reference
        clone.IsPreparedMetamagicSlotSpell = false;
        clone.AiChosenMetamagic = null;
        clone.AiConversionLevel = -1;
        clone.AiConversionSacrificeId = null;
        clone.AiCastingClass = null;
        clone.AiItemSource = null;
        clone.AiItemMetamagic = null;
        clone.AiSpellLikeSource = null;
        return clone;
    }

    /// <summary>Get a formatted description for the spell list UI.</summary>
    public string GetShortDescription()
    {
        string levelStr = SpellLevel == 0 ? "Cantrip" : $"Level {SpellLevel}";

        int baseRangeSquares = GetEffectiveBaseRangeSquares();
        int rangeIncreasePerLevels = GetEffectiveRangeIncreasePerLevels();
        int rangeIncreaseSquares = GetEffectiveRangeIncreaseSquares();
        SpellRangeCategory effectiveRangeCategory = GetEffectiveRangeCategory();

        string rangeStr;
        if (effectiveRangeCategory == SpellRangeCategory.Unlimited)
        {
            rangeStr = "Unlimited";
        }
        else if (baseRangeSquares < 0)
        {
            rangeStr = "Self";
        }
        else if (effectiveRangeCategory == SpellRangeCategory.Touch || baseRangeSquares == 0)
        {
            rangeStr = "Touch";
        }
        else if (rangeIncreasePerLevels > 0 && rangeIncreaseSquares > 0)
        {
            rangeStr = $"{baseRangeSquares} sq + {rangeIncreaseSquares} sq/{rangeIncreasePerLevels} lv";
        }
        else
        {
            rangeStr = $"{baseRangeSquares} sq ({baseRangeSquares * 5} ft)";
        }

        string effectStr = "";
        if (EffectType == SpellEffectType.Damage)
        {
            if (AutoHit && MissileCount > 0)
                effectStr = $"1d{DamageDice}+{BonusDamage} {DamageType} per missile (1, +1 per 2 levels above 1st, max 5)";
            else
                effectStr = $"{SpellDiceRules.Describe(this)} {DamageType}";
        }
        else if (EffectType == SpellEffectType.Healing)
        {
            effectStr = $"Heals {SpellDiceRules.Describe(this)}";
        }
        else if (EffectType == SpellEffectType.Buff)
        {
            if (BuffACBonus > 0)
                effectStr = $"+{BuffACBonus} AC ({BuffType})";
            else if (BuffSpeedBonusFeet > 0)
                effectStr = $"+{BuffSpeedBonusFeet} ft speed";
        }

        // AoE info
        string aoeStr = "";
        if (AoEShapeType == AoEShape.Burst)
            aoeStr = $" | AoE: {AoESizeSquares * 5}-ft burst";
        else if (AoEShapeType == AoEShape.Cone)
            aoeStr = $" | AoE: {AoESizeSquares * 5}-ft cone";
        else if (AoEShapeType == AoEShape.Line)
            aoeStr = $" | AoE: {AoESizeSquares * 5}-ft line";
        else if (AoEShapeType == AoEShape.Cube)
            aoeStr = $" | AoE: {AoESizeSquares * 5}-ft cube";

        // Duration info: the PHB line (SpellDurationRules.Describe); nothing shown for an instantaneous spell.
        string durStr = DurationType == DurationType.Instantaneous && string.IsNullOrEmpty(DurationText)
            ? ""
            : $" | Dur: {SpellDurationRules.Describe(this)}";

        string placeholderStr = IsPlaceholder ? " <color=#FF8800>[PLACEHOLDER]</color>" : "";
        return $"[{levelStr}] {Name} ({School}){placeholderStr}\n{effectStr} | Range: {rangeStr}{aoeStr}{durStr}";
    }
}

/// <summary>
/// D&D 3.5e spell descriptors used for domain caster level bonuses and other mechanics.
/// [Flags] allows a spell to have multiple descriptors (e.g., Holy Smite is [Good, Evocation]).
/// </summary>
[Flags]
public enum SpellDescriptor
{
    None        = 0,
    Good        = 1 << 0,   // [Good] descriptor — boosted by Good domain
    Evil        = 1 << 1,   // [Evil] descriptor — boosted by Evil domain
    Lawful      = 1 << 2,   // [Lawful] descriptor — boosted by Law domain
    Chaotic     = 1 << 3,   // [Chaotic] descriptor — boosted by Chaos domain
    Healing     = 1 << 4,   // [Healing] subschool — boosted by Healing domain
    Divination  = 1 << 5,   // Divination school spells — boosted by Knowledge domain
    Fire        = 1 << 6,
    Cold        = 1 << 7,
    Acid        = 1 << 8,
    Electricity = 1 << 9,
    Sonic       = 1 << 10,
    Fear        = 1 << 11,
    MindAffecting = 1 << 12,
    Light       = 1 << 13,
    Darkness    = 1 << 14,
    Death       = 1 << 15,
    Force       = 1 << 16,
    LanguageDependent = 1 << 17, // [Language-Dependent] (PHB p.174): countersong works against it (PHB p.29)
    Air         = 1 << 18,   // [Air] (PHB p.172): Gust of Wind (SPL-252), Whispering Wind, Wind Wall; no rule reads it yet
    Water       = 1 << 19,   // [Water] (PHB p.174): Create Water; no rule reads it yet
}

/// <summary>Who or what the spell targets.</summary>
public enum SpellTargetType
{
    Self,           // Caster only (Mage Armor)
    SingleEnemy,    // One hostile (Ray of Frost, Magic Missile)
    SingleAlly,     // One friendly (Cure Light Wounds)
    Touch,          // Touch range, friendly or hostile
    Area            // Area of effect (future: Fireball)
}

/// <summary>What the spell does — expanded for AI tactical awareness (D&D 3.5e).</summary>
public enum SpellEffectType
{
    Damage,
    Healing,
    Buff,
    Debuff,
    Control,        // Action denial: Hold Person, Web, Grease, Entangle, Sleep, Deep Slumber, Color Spray
    Summon,         // Summon Monster I–IV, Summon Swarm, Summon Nature's Ally
    Utility,        // Non-combat: Detect Magic, Identify, Knock, Tongues
    Escape,         // Mobility/retreat: Dimension Door, Gaseous Form, Expeditious Retreat
    Dispel,         // Counter-magic: Dispel Magic, Remove Curse, Break Enchantment
    Wall,           // Area denial: Wall of Fire, Wall of Ice, Wall of Stone, Wind Wall
    Illusion,       // Concealment/deception: Invisibility, Mirror Image, Displacement, Blur
    Divination      // Information: Detect Evil, See Invisibility, True Seeing, Detect Undead
}

/// <summary>Action type required to cast.</summary>
public enum SpellActionType
{
    Standard,       // Most spells
    FullRound,      // Some longer spells
    Swift,          // Quickened spells
    Free            // Very rare
}