using System;
using System.Collections.Generic;
using UnityEngine;
using DND35e.Identifiers;

/// <summary>
/// D&D 3.5e Skeleton Template (Monster Manual p.226).
/// Converts any corporeal creature with a skeletal structure into an animated skeleton.
///
/// Template rules summary:
/// - Type changes to Undead
/// - Drop class HD, keep racial HD (minimum 1), convert to d12
/// - Recalculate HP from d12 HD (no CON bonus)
/// - Remove flight from wings (keep magical flight)
/// - Set natural armor by size
/// - Keep natural weapons and manufactured weapons
/// - Gain claw attacks (1 per hand for bipeds) at full BAB
/// - BAB = 1/2 HD (undead poor BAB)
/// - Remove all special attacks (breath weapons, poison, etc.)
/// - Gain: cold immunity, DR 5/bludgeoning, undead immunities
/// - Saves: Fort = HD/3, Ref = HD/3, Will = HD/2 + 2
/// - Abilities: DEX +2, no CON, no INT, WIS 10, CHA 1
/// - No skills; gain Improved Initiative
/// - Alignment: Always Neutral Evil
/// - CR by HD table
/// </summary>
public static class SkeletonTemplate
{
    // ────────────────────────────────────────────
    //  Public API
    // ────────────────────────────────────────────

    /// <summary>
    /// Apply the skeleton template to a base creature definition.
    /// Returns a new NPCDefinition with skeleton modifications.
    /// The base creature is NOT modified.
    /// </summary>
    /// <param name="baseCreature">The base creature definition to skeletonize.</param>
    /// <param name="overrideId">Optional ID override. If null, generates "skeleton_[baseid]".</param>
    /// <param name="overrideName">Optional name override. If null, generates "[BaseName] Skeleton".</param>
    /// <param name="hasHands">Whether the creature has hands for claw attacks (true for humanoids/bipeds).</param>
    /// <param name="hasWings">Not read since batch 16 step 2's review: the data decides whether the skeleton keeps a fly
    /// speed (<see cref="NPCDefinition.FliesWithoutWings"/>, MM p.225), on every path (the factories and the template
    /// registry alike). Kept so existing callers compile.</param>
    /// <returns>A new skeleton NPCDefinition.</returns>
    public static NPCDefinition Apply(
        NPCDefinition baseCreature,
        string overrideId = null,
        string overrideName = null,
        bool hasHands = true,
        bool hasWings = false)
    {
        if (baseCreature == null)
        {
            Debug.LogError("[SkeletonTemplate] Cannot apply template to null base creature.");
            return null;
        }

        // Start from a deep clone so we never mutate the database entry.
        NPCDefinition skel = baseCreature.Clone();

        // ── Identity ──
        skel.Id = overrideId ?? $"skeleton_{baseCreature.Id}";
        skel.Name = overrideName ?? $"{baseCreature.Name} Skeleton";

        // ── Type → Undead ──
        skel.CreatureType = "Undead";
        // DMG p.226: undead other than vampires are not affected by the loss of their heads; a headless base creature
        // keeps no head (delegated RAW reading 2026-10-14, ITM-067).
        skel.Beheading = skel.Beheading == BeheadingResult.NoHead ? BeheadingResult.NoHead : BeheadingResult.ByType;
        skel.MaterialComposition = MaterialComposition.Bone;
        // A skeleton loses the base creature's racial traits (MM p.226; CHR-019).
        skel.RaceName = null;

        // ── Alignment: always neutral evil (MM p.226; CRE-002) ──
        skel.CharacterAlignment = Alignment.NeutralEvil;

        // ── Stability (PHB p.154/157/158) ──
        // Legs survive the template (a wolf skeleton is still a quadruped), so the clone keeps
        // IsExceptionallyStable. A humanoid has two legs, so its flag can only come from a racial
        // trait (dwarf or duergar stability), and a skeleton loses the base creature's special
        // qualities apart from extraordinary ones that improve its attacks (MM p.226).
        if (IsHumanoidBase(baseCreature))
            skel.IsExceptionallyStable = false;

        // ── Hit Dice ──
        // Drop class HD, keep racial HD. Minimum 1 HD.
        // For creatures with class levels, we use their racial HitDice field.
        int racialHD = Mathf.Max(1, baseCreature.HitDice);
        skel.HitDice = racialHD;
        skel.Level = 0;
        skel.CharacterClass = null;
        skel.RangerStyle = RangerCombatStyle.None; // no class levels, so no ranger choices (CHR-020)
        skel.RangerFavoredEnemies = new List<FavoredEnemyEntry>();
        // The template drops the class levels, so no class grants proficiency (CHR-072).
        skel.ClassLevelsAreRacialHitDice = true;

        // ── Abilities (modify before HP calc) ──
        // DEX +2, CON = none, INT = none, WIS = 10, CHA = 1
        skel.DEX = baseCreature.DEX + 2;
        skel.CON = CharacterStats.NO_SCORE;
        skel.INT = CharacterStats.NO_SCORE;
        skel.WIS = 10;
        skel.CHA = 1;
        // STR stays the same

        // ── HP from d12 HD (no CON modifier for undead) ──
        // The MM pooled average: 6.5 per d12, summed and rounded down once (owner interpretation 2026-10-11, CRE-041).
        skel.BaseHitDieHP = ClassProgression.PooledAverageHitDice(12, racialHD);
        skel.FirstHitDieMaximized = false;

        // ── BAB = 1/2 HD (Undead poor BAB) ──
        int bab = racialHD / 2;
        skel.BAB = bab;
        skel.BABOverride = BABProgression.Poor;
        skel.BaseAttackBonusOverride = bab;

        // ── Saves: Fort = HD/3, Ref = HD/3, Will = HD/2 + 2 ──
        // These are set as overrides since the template replaces all saves.
        skel.FortitudeSaveOverride = SaveProgression.Poor;
        skel.ReflexSaveOverride = SaveProgression.Poor;
        skel.WillSaveOverride = SaveProgression.Good;

        // ── Natural Armor by size ──
        skel.NaturalArmorBonus = GetSkeletonNaturalArmor(skel.SizeCategory);

        // ── Speed: keep the base speed; a winged skeleton cannot fly with its wings (MM p.225: one whose base creature
        // flew magically still can, so only a fly speed that does not come from wings stays; batch 16 step 2, GRID-027).
        // Read from the data, not from hasWings, so the template registry's path (SkeletonCreatureTemplate) agrees. ──
        if (skel.FlySpeedFeet > 0 && !skel.FliesWithoutWings)
        {
            skel.FlySpeedFeet = 0;
            skel.FlyManeuverability = FlyManeuverability.None;
        }

        // ── Natural Attacks ──
        // Keep existing natural weapons (bite, tail slap, etc.)
        // but strip all on-hit special effects (poison, paralysis, disease, etc.)
        if (skel.NaturalAttacks != null)
        {
            for (int i = 0; i < skel.NaturalAttacks.Count; i++)
            {
                UndeadTemplateUtils.StripSpecialEffects(skel.NaturalAttacks[i]);
            }
        }

        // Add claw attacks for creatures with hands
        if (hasHands)
        {
            int clawDice = GetSkeletonClawDamageDice(skel.SizeCategory);
            int clawCount = GetSkeletonClawDamageCount(skel.SizeCategory);
            bool hasBite = false;
            bool hasOtherNatural = false;

            if (skel.NaturalAttacks != null)
            {
                for (int i = 0; i < skel.NaturalAttacks.Count; i++)
                {
                    string name = skel.NaturalAttacks[i].Name;
                    if (name != null && name.IndexOf("Bite", StringComparison.OrdinalIgnoreCase) >= 0)
                        hasBite = true;
                    else if (name != null && name.IndexOf("Claw", StringComparison.OrdinalIgnoreCase) < 0)
                        hasOtherNatural = true;
                }
            }
            else
            {
                skel.NaturalAttacks = new List<NaturalAttackDefinition>();
            }

            // Remove any existing claw attacks (we'll add ours)
            skel.NaturalAttacks.RemoveAll(a =>
                a.Name != null && a.Name.IndexOf("Claw", StringComparison.OrdinalIgnoreCase) >= 0);

            // Claw attacks: 2 claws for bipeds, primary attacks
            // If creature has other natural attacks, claws are still primary for skeletons
            skel.NaturalAttacks.Insert(0, new NaturalAttackDefinition
            {
                Name = "Claw",
                DamageDice = clawDice,
                DamageCount = clawCount,
                Count = 2,
                BonusDamageSource = DamageBonusSource.Strength,
                IsPrimary = true,
                Range = 1
            });

            // If creature also has a bite, make it secondary (1/2 STR damage)
            if (hasBite)
            {
                for (int i = 0; i < skel.NaturalAttacks.Count; i++)
                {
                    if (skel.NaturalAttacks[i].Name != null &&
                        skel.NaturalAttacks[i].Name.IndexOf("Bite", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        skel.NaturalAttacks[i].IsPrimary = false;
                        skel.NaturalAttacks[i].BonusDamageSource = DamageBonusSource.StrengthHalf;
                    }
                }
            }
        }

        // ── Remove ALL special attacks ──
        skel.BreathWeapon = null;
        skel.FrightfulPresence = null;
        skel.Engulf = null;
        skel.AuraAbility = null;
        skel.Stench = null;
        skel.SpellLikeAbilities = null; // a skeleton loses its spell-like abilities (MM p.226)
        skel.BloodDrain = null; // a skeleton loses every special attack (MM p.226)
        skel.HasTripAttack = false;
        skel.HasImprovedGrab = false;
        skel.HasPounce = false;
        skel.HasRake = false;
        skel.RakeAttack = null;
        skel.GainsSmiteEvil = false;
        skel.GainsSmiteGood = false;

        // ── Remove rake attack ──
        skel.RakeAttack = null;

        // ── Immunities: Undead immunities + cold ──
        skel.Immunities = ImmunityPresets.UndeadImmunities();
        skel.Immunities.immuneToCold = true;
        skel.DamageImmunities = new List<DamageType> { DamageType.Cold };
        skel.IsMindless = true;

        // ── DR 5/bludgeoning ──
        skel.DamageReductionAmount = 5;
        skel.DamageReductionBypass = DamageBypassTag.Bludgeoning;
        skel.DamageReductionRangedOnly = false;

        // ── Clear resistances from base creature ──
        skel.DamageResistances = new List<DamageResistanceEntry>();

        // ── Clear regeneration / SR ──
        skel.RegenerationAmount = 0;
        skel.RegenerationSuppressedBy = DamageBypassTag.None;
        skel.SpellResistance = 0;

        // ── Not incorporeal ──
        skel.IsIncorporeal = false;
        skel.IsSwarm = false;
        skel.SwarmTraits = new SwarmTraits();

        // ── Senses: only the undead type's (MM p.225: the base's special qualities go) ──
        skel.Senses = new CreatureSenses();
        skel.Glow = null;

        // ── Skills: None (MM p.226: "no skills") ──
        // The base creature's ranks and its racial and conditional skill bonuses go (CHR-067); IsMindless blocks
        // only the Intelligence-based skills.
        skel.SkillRanks = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase);
        skel.RacialSkillBonuses = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase);
        skel.ConditionalSkillBonuses = new List<ConditionalSkillBonus>();

        // ── Feats: Replace with Improved Initiative ──
        skel.Feats = new List<string> { "Improved Initiative" };
        skel.WeaponFocusChoice = null;

        // ── Spells: None ──
        skel.KnownSpellIds = new List<string>();
        skel.PreparedSpellSlotIds = new List<string>();
        skel.PreparedSpellEntries = new List<PreparedSpellEntry>();
        skel.ClericDomains = new List<string>();
        skel.ClericSpontaneousChoice = SpontaneousCastingType.None;
        skel.InnateSpellcastingClass = null; // a dragon's sorcerer casting is lost too (MM p.225, p.266: no special attacks or spells)
        skel.InnateCasterLevel = 0;
        skel.SpellLoadoutId = null; // no spell list, so no loadout (batch 15 step 9)

        // ── CR ──
        skel.ChallengeRating = GetSkeletonCR(racialHD);

        // ── Tags ──
        skel.CreatureTags = new List<string> { "Undead", "Skeleton" };

        // ── Special Abilities display ──
        skel.SpecialAbilities = BuildSkeletonAbilities(skel.SizeCategory, racialHD, hasHands);

        // ── Template tracking ──
        // Added to the base's lists, not replacing them, so a template applied earlier stays recorded; marked baked
        // because the changes are in these statistics and the spawn-time registry must not apply them again (CRE-001).
        CreatureTemplateRegistry.MarkTemplateApplied(skel, "skeleton");

        // ── AI: mindless melee ──
        skel.AIBehavior = NPCAIBehavior.AggressiveMelee;
        skel.AIProfileArchetype = NPCAIProfileArchetype.UndeadMindless;
        skel.UseCoupDeGrace = null;
        skel.AITargetPriority = null;

        // ── Visuals: bone white ──
        skel.SpriteColor = new Color(0.85f, 0.85f, 0.75f, 1f);
        skel.PanelColor = new Color(0.2f, 0.2f, 0.3f, 0.85f);
        skel.NameColor = new Color(0.7f, 0.85f, 1f);

        // ── Description ──
        skel.Description = $"An animated skeleton of a {baseCreature.Name.ToLowerInvariant()}. " +
                          "Its bones clatter as it moves with unnatural purpose, " +
                          "eye sockets glowing with faint necromantic energy.";

        return skel;
    }

    /// <summary>
    /// True when the base creature is of the humanoid type (not monstrous humanoid). Humanoids have
    /// two legs, so their <see cref="NPCDefinition.IsExceptionallyStable"/> can only come from a
    /// racial stability trait, which the skeleton and zombie templates remove.
    /// </summary>
    public static bool IsHumanoidBase(NPCDefinition baseCreature)
    {
        string type = baseCreature?.CreatureType;
        return !string.IsNullOrWhiteSpace(type)
            && type.Trim().StartsWith("Humanoid", StringComparison.OrdinalIgnoreCase);
    }

    // ────────────────────────────────────────────
    //  Lookup Tables
    // ────────────────────────────────────────────

    /// <summary>
    /// Natural armor bonus by size (MM p.226).
    /// </summary>
    public static int GetSkeletonNaturalArmor(SizeCategory size)
    {
        switch (size)
        {
            case SizeCategory.Fine:
            case SizeCategory.Diminutive:
            case SizeCategory.Tiny:
                return 0;
            case SizeCategory.Small:
                return 1;
            case SizeCategory.Medium:
            case SizeCategory.Large:
                return 2;
            case SizeCategory.Huge:
                return 3;
            case SizeCategory.Gargantuan:
                return 6;
            case SizeCategory.Colossal:
                return 10;
            default:
                return 0;
        }
    }

    /// <summary>
    /// Claw damage dice by size (MM p.226).
    /// Returns the die size (e.g., 4 for d4).
    /// For Fine/Diminutive (flat 1 damage), returns 1.
    /// </summary>
    public static int GetSkeletonClawDamageDice(SizeCategory size)
    {
        switch (size)
        {
            case SizeCategory.Fine:
            case SizeCategory.Diminutive:
                return 1;   // flat 1 damage
            case SizeCategory.Tiny:
                return 2;   // 1d2
            case SizeCategory.Small:
                return 3;   // 1d3
            case SizeCategory.Medium:
                return 4;   // 1d4
            case SizeCategory.Large:
                return 6;   // 1d6
            case SizeCategory.Huge:
                return 8;   // 1d8
            case SizeCategory.Gargantuan:
                return 6;   // 2d6
            case SizeCategory.Colossal:
                return 8;   // 2d8
            default:
                return 4;
        }
    }

    /// <summary>
    /// Claw damage count (number of dice) by size.
    /// Most sizes are 1dX; Gargantuan = 2d6, Colossal = 2d8.
    /// </summary>
    public static int GetSkeletonClawDamageCount(SizeCategory size)
    {
        switch (size)
        {
            case SizeCategory.Gargantuan:
            case SizeCategory.Colossal:
                return 2;
            default:
                return 1;
        }
    }

    /// <summary>
    /// CR by Hit Dice (MM p.226 table).
    /// Returns a string like "1/6", "1/3", "1", "2", etc.
    /// </summary>
    public static string GetSkeletonCR(int hitDice)
    {
        if (hitDice <= 0) return "1/6";
        if (hitDice == 1) return "1/3";
        if (hitDice <= 3) return "1";
        if (hitDice <= 5) return "2";
        if (hitDice <= 7) return "3";
        if (hitDice <= 9) return "4";
        if (hitDice <= 11) return "5";
        if (hitDice <= 14) return "6";
        if (hitDice <= 17) return "7";
        if (hitDice <= 20) return "8";
        return "9";
    }

    // ────────────────────────────────────────────
    //  Internal helpers
    // ────────────────────────────────────────────

    /// <summary>
    /// Strip all on-hit special effects from a natural attack
    /// (poison, paralysis, disease, energy drain, etc.)
    /// </summary>
    // StripSpecialEffects moved to UndeadTemplateUtils.StripSpecialEffects()

    /// <summary>
    /// Build the Special Abilities display list for a skeleton.
    /// </summary>
    private static List<string> BuildSkeletonAbilities(SizeCategory size, int hitDice, bool hasHands)
    {
        var abilities = new List<string>();
        abilities.Add("Undead traits (immune to mind-affecting, poison, sleep, paralysis, stunning, disease, death effects)");
        abilities.Add("Immune to cold");
        abilities.Add("DR 5/bludgeoning");
        abilities.Add("Not subject to critical hits or sneak attack");
        abilities.Add("Darkvision 60 ft.");

        // Only a creature with hands gains the claw attacks (MM p.226).
        if (hasHands)
        {
            string clawDmg;
            int dice = GetSkeletonClawDamageDice(size);
            int count = GetSkeletonClawDamageCount(size);
            if (dice <= 1)
                clawDmg = "1";
            else
                clawDmg = $"{count}d{dice}";
            abilities.Add($"2 claws ({clawDmg} + STR)");
        }

        abilities.Add($"CR {GetSkeletonCR(hitDice)} ({hitDice} HD)");

        return abilities;
    }
}

/// <summary>
/// Factory for creating pre-defined skeleton variants from base creature blueprints.
/// Since many "base" creatures don't exist in the database (owlbear, minotaur, etc.),
/// this factory defines inline base stats and applies the skeleton template.
/// </summary>
public static class SkeletonFactory
{
    // ────────────────────────────────────────────
    //  Public API
    // ────────────────────────────────────────────

    /// <summary>
    /// Create a skeleton from an existing registered creature.
    /// </summary>
    public static NPCDefinition CreateFromRegistered(string baseCreatureId, string overrideId = null, string overrideName = null, bool hasHands = true, bool hasWings = false)
    {
        NPCDefinition baseDef = NPCDatabase.Get(baseCreatureId);
        if (baseDef == null)
        {
            Debug.LogWarning($"[SkeletonFactory] Base creature '{baseCreatureId}' not found in database.");
            return null;
        }
        return SkeletonTemplate.Apply(baseDef, overrideId, overrideName, hasHands, hasWings);
    }

    // ────────────────────────────────────────────
    //  Pre-defined Skeleton Variants
    // ────────────────────────────────────────────

    /// <summary>
    /// Human Warrior Skeleton — The classic MM skeleton.
    /// Base: Human warrior 1 (Medium humanoid, 1 HD).
    /// MM 3.5e p.226.
    /// </summary>
    public static NPCDefinition HumanWarriorSkeleton()
    {
        var baseDef = new NPCDefinition
        {
            Id = "base_human_warrior",
            Name = "Human Warrior",
            HitDice = 1,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 13, DEX = 11, CON = 12, WIS = 11, INT = 10, CHA = 8,
            BAB = 1,
            BaseSpeed = 6,
            NaturalArmorBonus = 0,
            CreatureType = "Humanoid",
        };

        var skel = SkeletonTemplate.Apply(baseDef, "skeleton_human_warrior", "Human Warrior Skeleton", hasHands: true);

        // MM p.226: a scimitar and a heavy steel shield, no armor (AC 15)
        skel.EquipmentIds = new List<EquipmentSlotPair>
        {
            new EquipmentSlotPair(ItemIDs.SCIMITAR, EquipSlot.RightHand),
            new EquipmentSlotPair(ItemIDs.SHIELD_HEAVY_STEEL, EquipSlot.LeftHand)
        };
        skel.EntryShieldProficiency = true; // it wears no armor to grant it; the scimitar is +1 with the shield (MM p.226)
        skel.BackpackItemIds = new List<string>();

        // MM stats: STR 13, DEX 13 (11 base +2), no CON/INT, WIS 10, CHA 1
        // HP: 1d12 = 6.5 → 6
        // BAB: +0 (1/2 of 1 HD)
        // CR: 1/3

        skel.Description = "A human skeleton behind a battered steel shield, gripping a scimitar with bony fingers. The classic animated dead.";
        return skel;
    }

    /// <summary>
    /// Wolf Skeleton — Skeletal beast variant.
    /// Base: Wolf (Medium animal, 2 HD).
    /// </summary>
    public static NPCDefinition WolfSkeleton()
    {
        var baseDef = new NPCDefinition
        {
            Id = "base_wolf",
            IsExceptionallyStable = true, // four legs: +4 vs bull rush, trip, overrun (PHB p.154)
            Name = "Wolf",
            HitDice = 2,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = false,
            STR = 13, DEX = 15, CON = 15, WIS = 12, INT = 2, CHA = 6,
            BAB = 1,
            BaseSpeed = 10, // 50 ft
            NaturalArmorBonus = 2,
            CreatureType = "Animal",
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition
                {
                    Name = "Bite",
                    DamageDice = 6,
                    DamageCount = 1,
                    Count = 1,
                    BonusDamageSource = DamageBonusSource.StrengthOneAndHalf,
                    IsPrimary = true,
                    Range = 1
                }
            }
        };

        var skel = SkeletonTemplate.Apply(baseDef, "skeleton_wolf", "Wolf Skeleton", hasHands: false);

        // Wolf skeleton has no claws (quadruped), only bite
        skel.EquipmentIds = new List<EquipmentSlotPair>();
        skel.BackpackItemIds = new List<string>();

        // 2 HD → CR 1
        skel.Description = "A wolf skeleton, jaws clacking as it stalks forward. Strips of dried sinew cling to its bones.";
        return skel;
    }

    /// <summary>
    /// Owlbear Skeleton — Large beast skeleton.
    /// Base: Owlbear (Large magical beast, 5 HD).
    /// MM 3.5e p.226 skeleton examples.
    /// </summary>
    public static NPCDefinition OwlbearSkeleton()
    {
        var baseDef = BaseCreatureDefinitions.Owlbear();

        var skel = SkeletonTemplate.Apply(baseDef, "skeleton_owlbear", "Owlbear Skeleton", hasHands: true);

        skel.EquipmentIds = new List<EquipmentSlotPair>();
        skel.BackpackItemIds = new List<string>();

        // 5 HD → CR 2
        // Large skeleton: nat armor +2, claw 1d6
        skel.Description = "The towering skeleton of an owlbear, its massive beak-skull and raking claws still terrifying even stripped of flesh.";
        return skel;
    }

    /// <summary>
    /// Minotaur Skeleton — Large humanoid skeleton.
    /// Base: Minotaur (Large monstrous humanoid, 6 HD).
    /// </summary>
    public static NPCDefinition MinotaurSkeleton()
    {
        var baseDef = BaseCreatureDefinitions.Minotaur();

        var skel = SkeletonTemplate.Apply(baseDef, "skeleton_minotaur", "Minotaur Skeleton", hasHands: true);

        // Minotaur skeleton typically wields a greataxe
        skel.EquipmentIds = new List<EquipmentSlotPair>
        {
            new EquipmentSlotPair(ItemIDs.GREATAXE, EquipSlot.RightHand)
        };
        skel.BackpackItemIds = new List<string>();

        // 6 HD → CR 3
        skel.Description = "A massive skeletal minotaur, horned skull lowered menacingly. Its bony hands grip a rusted greataxe.";
        return skel;
    }

    /// <summary>
    /// Megaraptor Skeleton — Large dinosaur skeleton.
    /// Base: Megaraptor (Large animal, 8 HD, MM p.60).
    /// </summary>
    public static NPCDefinition MegaraptorSkeleton()
    {
        // 8 HD → CR 4
        return BuildMegaraptorSkeleton(advanced: false, "skeleton_megaraptor", "Megaraptor Skeleton",
            "A nightmarish dinosaur skeleton stalks forward, its massive talons scraping the ground. A fearsome guardian for any crypt.");
    }

    /// <summary>
    /// Advanced Megaraptor Skeleton — the MM p.227 sample: Huge, 12d12 (78 hp), AC 14, talons 2d8, 2 claws 1d8, bite 2d6,
    /// space 15 ft., reach 10 ft.
    /// Base: Megaraptor advanced to 12 HD (Huge animal).
    /// </summary>
    public static NPCDefinition AdvancedMegaraptorSkeleton()
    {
        // 12 HD → CR 6
        return BuildMegaraptorSkeleton(advanced: true, "skeleton_advanced_megaraptor", "Advanced Megaraptor Skeleton",
            "The skeleton of an enormous megaraptor towers above, its massive talons scraping the ground.");
    }

    private static NPCDefinition BuildMegaraptorSkeleton(bool advanced, string id, string name, string description)
    {
        var baseDef = new NPCDefinition
        {
            Id = advanced ? "base_megaraptor_advanced" : "base_megaraptor",
            Name = "Megaraptor",
            HitDice = advanced ? 12 : 8,
            SizeCategory = advanced ? SizeCategory.Huge : SizeCategory.Large,
            IsTallCreature = false, // reach 5 ft. Large (MM p.60), 10 ft. Huge (MM p.227)
            STR = 21, DEX = 15, CON = 21, WIS = 15, INT = 2, CHA = 10,
            BAB = advanced ? 9 : 6,
            BaseSpeed = 12, // 60 ft
            NaturalArmorBonus = 6, // the template replaces it
            CreatureType = "Animal",
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition
                {
                    Name = "Talons",
                    DamageDice = advanced ? 8 : 6,
                    DamageCount = 2,
                    Count = 1,
                    BonusDamageSource = DamageBonusSource.Strength,
                    IsPrimary = true,
                    Range = 1
                },
                new NaturalAttackDefinition
                {
                    Name = "Bite",
                    DamageDice = 6,
                    DamageCount = 2,
                    Count = 1,
                    BonusDamageSource = DamageBonusSource.StrengthHalf,
                    IsPrimary = false,
                    Range = 1
                },
                new NaturalAttackDefinition
                {
                    Name = "Foreclaw",
                    DamageDice = 4,
                    DamageCount = 1,
                    Count = 2,
                    BonusDamageSource = DamageBonusSource.StrengthHalf,
                    IsPrimary = false,
                    Range = 1
                }
            },
            HasPounce = true
        };

        var skel = SkeletonTemplate.Apply(baseDef, id, name, hasHands: false);

        // The foreclaws stay secondary claws and take the skeleton claw damage for the size where it is better (MM p.226;
        // the MM p.227 sample's 1d8), so the template's own primary claws are not added.
        foreach (NaturalAttackDefinition attack in skel.NaturalAttacks)
        {
            if (attack.Name == "Foreclaw")
                attack.DamageDice = SkeletonTemplate.GetSkeletonClawDamageDice(skel.SizeCategory);
        }

        skel.EquipmentIds = new List<EquipmentSlotPair>();
        skel.BackpackItemIds = new List<string>();
        skel.Description = description;
        return skel;
    }

    /// <summary>
    /// War Horse Skeleton — Large animal skeleton, common undead mount.
    /// Base: Heavy warhorse (Large animal, 4 HD).
    /// </summary>
    public static NPCDefinition HorseSkeleton()
    {
        var baseDef = new NPCDefinition
        {
            Id = "base_warhorse",
            IsExceptionallyStable = true, // four legs: +4 vs bull rush, trip, overrun (PHB p.154)
            Name = "Heavy Warhorse",
            HitDice = 4,
            SizeCategory = SizeCategory.Large,
            IsTallCreature = false,
            STR = 18, DEX = 13, CON = 17, WIS = 13, INT = 2, CHA = 6,
            BAB = 3,
            BaseSpeed = 10, // 50 ft
            NaturalArmorBonus = 4,
            CreatureType = "Animal",
            NaturalAttacks = new List<NaturalAttackDefinition>
            {
                new NaturalAttackDefinition
                {
                    Name = "Hoof",
                    DamageDice = 6,
                    DamageCount = 1,
                    Count = 2,
                    BonusDamageSource = DamageBonusSource.Strength,
                    IsPrimary = true,
                    Range = 1
                },
                new NaturalAttackDefinition
                {
                    Name = "Bite",
                    DamageDice = 4,
                    DamageCount = 1,
                    Count = 1,
                    BonusDamageSource = DamageBonusSource.StrengthHalf,
                    IsPrimary = false,
                    Range = 1
                }
            }
        };

        var skel = SkeletonTemplate.Apply(baseDef, "skeleton_warhorse", "Warhorse Skeleton", hasHands: false);

        skel.EquipmentIds = new List<EquipmentSlotPair>();
        skel.BackpackItemIds = new List<string>();

        // 4 HD → CR 2
        skel.Description = "A skeletal warhorse, barding of bone and empty eye sockets. It gallops silently, driven by dark magic.";
        return skel;
    }

    /// <summary>
    /// Troll Skeleton — Large regenerating creature made into a skeleton.
    /// Base: Troll (Large giant, 6 HD).
    /// Note: skeleton loses regeneration!
    /// </summary>
    public static NPCDefinition TrollSkeleton()
    {
        NPCDefinition baseTroll = NPCDatabase.Get("troll");
        if (baseTroll == null)
        {
            Debug.LogWarning("[SkeletonFactory] Troll not found in database, creating from scratch.");
            baseTroll = new NPCDefinition
            {
                Id = "base_troll",
                Name = "Troll",
                HitDice = 6,
                SizeCategory = SizeCategory.Large,
                IsTallCreature = true,
                STR = 23, DEX = 14, CON = 23, WIS = 9, INT = 6, CHA = 6,
                BAB = 4,
                BaseSpeed = 6,
                NaturalArmorBonus = 5,
                CreatureType = "Giant",
            };
        }

        var skel = SkeletonTemplate.Apply(baseTroll, "skeleton_troll", "Troll Skeleton", hasHands: true);
        skel.EquipmentIds = new List<EquipmentSlotPair>();
        skel.BackpackItemIds = new List<string>();

        // 6 HD → CR 3
        skel.Description = "A lanky troll skeleton, its elongated arms ending in razor-sharp bone claws. Unlike its living counterpart, it cannot regenerate.";
        return skel;
    }

    /// <summary>
    /// Human Archer Skeleton — skeleton_archer.
    /// Human warrior skeleton equipped with shortbow for ranged encounter tables.
    /// </summary>
    public static NPCDefinition HumanArcherSkeleton()
    {
        var baseDef = new NPCDefinition
        {
            Id = "base_human_archer",
            Name = "Human Archer",
            HitDice = 1,
            SizeCategory = SizeCategory.Medium,
            IsTallCreature = true,
            STR = 13, DEX = 13, CON = 12, WIS = 11, INT = 10, CHA = 8,
            BAB = 1,
            BaseSpeed = 6,
            NaturalArmorBonus = 0,
            CreatureType = "Humanoid",
        };

        var skel = SkeletonTemplate.Apply(baseDef, "skeleton_archer", "Skeleton Archer", hasHands: true);

        skel.EquipmentIds = new List<EquipmentSlotPair>
        {
            new EquipmentSlotPair(ItemIDs.SHORTBOW, EquipSlot.RightHand),
            new EquipmentSlotPair(ItemIDs.SHORT_SWORD, EquipSlot.LeftHand)
        };
        skel.BackpackItemIds = new List<string>();
        skel.AIBehavior = NPCAIBehavior.Ranged;

        skel.Description = "Skeleton Archer. Undead human skeleton armed with a shortbow, still loosing arrows with mechanical precision.";
        return skel;
    }
}
