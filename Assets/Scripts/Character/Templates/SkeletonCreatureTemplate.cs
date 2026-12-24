/// <summary>
/// ICreatureTemplate wrapper around <see cref="SkeletonTemplate"/>.
/// Allows skeleton creation to be driven by the CreatureTemplateRegistry via
/// AppliedTemplateIds (e.g., a "Fiendish Skeleton" creature definition).
///
/// The underlying SkeletonTemplate.Apply() returns a new clone, so this wrapper
/// applies in-place by delegating to Apply() then copying the result's fields
/// back onto the passed definition.  Because ApplyTemplatesClone already cloned
/// the source, this is safe.
/// </summary>
public sealed class SkeletonCreatureTemplate : ICreatureTemplate
{
    public string TemplateId => "skeleton";

    /// <summary>Undead templates radically change the creature type — apply first.</summary>
    public int ApplicationOrder => 10;

    public void ApplyToDefinition(NPCDefinition definition)
    {
        if (definition == null)
            return;

        // SkeletonTemplate.Apply clones internally, so we apply and copy back
        NPCDefinition result = SkeletonTemplate.Apply(
            definition,
            definition.Id,
            definition.Name != null ? definition.Name + " Skeleton" : "Skeleton",
            hasHands: true);

        if (result == null)
            return;

        CopyDefinitionFields(result, definition);
    }

    /// <summary>
    /// Copies all gameplay-relevant fields from source to target in-place.
    /// This bridges the gap between SkeletonTemplate.Apply (which returns a new object)
    /// and ICreatureTemplate.ApplyToDefinition (which mutates in place).
    /// </summary>
    private static void CopyDefinitionFields(NPCDefinition source, NPCDefinition target)
    {
        // Identity — preserve original Id but update Name
        target.Name = source.Name;

        // Core stats
        target.STR = source.STR;
        target.DEX = source.DEX;
        target.CON = source.CON;
        target.INT = source.INT;
        target.WIS = source.WIS;
        target.CHA = source.CHA;

        // Combat
        target.HitDice = source.HitDice;
        target.BAB = source.BAB;
        target.BABOverride = source.BABOverride;
        target.BaseAttackBonusOverride = source.BaseAttackBonusOverride;
        target.FortitudeSaveOverride = source.FortitudeSaveOverride;
        target.ReflexSaveOverride = source.ReflexSaveOverride;
        target.WillSaveOverride = source.WillSaveOverride;
        target.BaseHitDieHP = source.BaseHitDieHP;

        // Type and properties
        target.CreatureType = source.CreatureType;
        target.RaceName = source.RaceName;
        target.CharacterAlignment = source.CharacterAlignment; // always neutral evil (CRE-002)
        target.NaturalArmorBonus = source.NaturalArmorBonus;
        target.MaterialComposition = source.MaterialComposition;
        target.IsExceptionallyStable = source.IsExceptionallyStable;
        // The template's flight (skeleton: winged flight lost, MM p.225; zombie: clumsy, MM p.265; batch 16 step 2)
        target.FlySpeedFeet = source.FlySpeedFeet;
        target.FlyManeuverability = source.FlyManeuverability;
        target.FliesWithoutWings = source.FliesWithoutWings;
        target.Beheading = source.Beheading;

        // Proficiency data (CHR-072; CreatureProficiency.ApplyFromDefinition)
        target.EntryWeaponIds = source.EntryWeaponIds;
        target.EntryArmorCategory = source.EntryArmorCategory;
        target.EntryShieldProficiency = source.EntryShieldProficiency;
        target.IsHumanoidForm = source.IsHumanoidForm;
        target.ClassLevelsAreRacialHitDice = source.ClassLevelsAreRacialHitDice;
        target.HasRacialHumanoidHitDice = source.HasRacialHumanoidHitDice;
        target.FirstHitDieMaximized = source.FirstHitDieMaximized;

        // Defenses
        target.DamageReductionAmount = source.DamageReductionAmount;
        target.DamageReductionBypass = source.DamageReductionBypass;
        target.Immunities = source.Immunities;
        target.IsMindless = source.IsMindless;
        target.Senses = source.Senses?.Clone(); // the base's senses are gone (batch 17 step 1)
        target.Glow = source.Glow;

        // Attacks
        target.NaturalAttacks = source.NaturalAttacks;

        // Cleared capabilities
        target.HasImprovedGrab = source.HasImprovedGrab;
        target.IsQuadruped = source.IsQuadruped;
        target.ImprovedGrabTriggerAttackName = source.ImprovedGrabTriggerAttackName;
        target.ImprovedGrabMaxTargetSize = source.ImprovedGrabMaxTargetSize;
        target.TripTriggerAttackName = source.TripTriggerAttackName;
        target.KnownSpellIds = source.KnownSpellIds;
        target.PreparedSpellSlotIds = source.PreparedSpellSlotIds;
        target.PreparedSpellEntries = source.PreparedSpellEntries;
        target.SpellLoadoutId = source.SpellLoadoutId;
        target.CompanionOfNpc = source.CompanionOfNpc;
        target.ClericDomains = source.ClericDomains;
        target.ClericSpontaneousChoice = source.ClericSpontaneousChoice;
        target.InnateSpellcastingClass = source.InnateSpellcastingClass;
        target.InnateCasterLevel = source.InnateCasterLevel;
        target.SpellResistance = source.SpellResistance;

        // Display
        target.SpecialAbilities = source.SpecialAbilities;
        target.CreatureTags = source.CreatureTags;
        target.AppliedTemplateIds = source.AppliedTemplateIds;
        target.BakedTemplateIds = source.BakedTemplateIds;
        target.ChallengeRating = source.ChallengeRating;

        // AI personality spec (batch 14 step 4, CRE-023): kept from the base; the template attaches no trait, and a
        // mindless result drops every trait above its tier when the personality is built (C13)
        target.AIPersonality = source.AIPersonality;
        target.IsTestFixture = source.IsTestFixture;

        // Feats (skeleton clears these)
        target.Feats = source.Feats;
        target.BonusFeats = source.BonusFeats;
        // Skills (CHR-067, CRE-023): the template result's ranks, racial and conditional bonuses.
        target.SkillRanks = source.SkillRanks;
        target.RacialSkillBonuses = source.RacialSkillBonuses;
        target.ConditionalSkillBonuses = source.ConditionalSkillBonuses;

        // Ranger choices (CHR-020; CRE-023): the skeleton has no class levels, so the template result clears them.
        target.RangerStyle = source.RangerStyle;
        target.RangerFavoredEnemies = NPCDefinition.CloneFavoredEnemies(source.RangerFavoredEnemies);

        // Breath weapons, frightful presence and engulf (every BreathWeaponDefinition field included: damage bonus, save type, recharge dice, once per round;
        // CRE-023, CRE-040): the template result's own, which the factory clears (a skeleton loses the base creature's special attacks, MM p.226).
        target.BreathModes = NPCDefinition.CloneBreathModes(source.BreathModes);
        target.FrightfulPresence = source.FrightfulPresence?.Clone();
        target.Engulf = source.Engulf?.Clone();
        // The stench and the grapple blood drain (batch 16 step 14, CRE-031, CRE-023): the template result's own.
        target.Stench = source.Stench?.Clone();
        target.SpellLikeAbilities = SpellLikeAbility.CloneList(source.SpellLikeAbilities);
        target.BloodDrain = source.BloodDrain?.Clone();
    }
}
