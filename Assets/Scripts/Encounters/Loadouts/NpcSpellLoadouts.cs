using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;

/// <summary>One spell of a DMG sample list: its id, the level the sample lists it at, how many times, and the sample's
/// domain mark (the asterisk).</summary>
public sealed class NpcSampleSpell
{
    public readonly string SpellId;
    public readonly int Level;
    public readonly int Count;
    public readonly bool Domain;

    public NpcSampleSpell(string spellId, int level, int count = 1, bool domain = false)
    {
        SpellId = spellId;
        Level = level;
        Count = Math.Max(1, count);
        Domain = domain;
    }
}

/// <summary>
/// A DMG chapter 4 sample NPC's spells and gear (DR1 a): the class and level, the race the sample is printed for, its
/// domains, its spell list (prepared for a prepared caster, known for a spontaneous one) and the item ids of its
/// consumable gear (scrolls, potions, wands) that the game has, plus the gear it names that the game cannot give.
/// </summary>
public sealed class NpcSpellSample
{
    public string Id;
    public string ClassName;
    public int ClassLevel;
    public string SampleRace;
    public string Source;
    public List<string> Domains = new List<string>();
    public List<NpcSampleSpell> Spells = new List<NpcSampleSpell>();
    /// <summary>Item ids (ItemDatabase, cloned at spawn through ItemDatabase.CloneItem as backpack items), one per item.</summary>
    public List<string> GearItemIds = new List<string>();
    /// <summary>The sample's other possessions the loadout does not give (weapons and armor stay the base creature's; magic items the game lacks).</summary>
    public List<string> GearNotGiven = new List<string>();
}

/// <summary>A sample spell the game cannot prepare as printed, with the reason (DR4: the Missing list of the manifest).</summary>
public sealed class NpcMissingSampleSpell
{
    public readonly string SampleId;
    public readonly string SpellId;
    public readonly int Level;
    public readonly string Reason;
    public readonly string Issue;

    public NpcMissingSampleSpell(string sampleId, string spellId, int level, string reason, string issue)
    {
        SampleId = sampleId;
        SpellId = spellId;
        Level = level;
        Reason = reason;
        Issue = issue;
    }
}

/// <summary>
/// Batch 15 step 8 (ENC-021; docs/designs/npc_spellcasting_batch15.md DR1-DR4, DC1, DC6): the data the DMG class-levelled
/// casters' spawns read through <see cref="NpcSpellLoadoutBuilder"/>.
/// <list type="bullet">
/// <item>The DMG chapter 4 samples of the three DMG caster rows: cleric 5 (DMG p.114-115, the human cleric), druid 5
/// (DMG p.116-117, the lizardfolk druid, its crocodile on p.116) and sorcerer 5 (DMG p.124, the kobold sorcerer), with
/// their consumable gear (DR1 a and b). Spell lists are summarized from the books as ids, never quoted.</item>
/// <item>The DC1 class preference orders, per class and spell level (0-3, the levels a 5th-level caster reaches):
/// the spells the DMG samples of that class choose at any level (5th and 15th), then by combat value (damage and
/// control, then defense, then healing, then utility; a sample's own choice keeps its place, so the samples' Detect Magic
/// and Light come early at level 0). Each id is a spell the game has on that class's
/// list at that level (NpcSpellLoadoutTests pins it). They feed the DR1 d fallback and the DR3 and DR4 substitutions;
/// the FillByPreference order (SpellcastingComponent.PreferenceCandidates) is not changed by this step.</item>
/// <item>The domain slot order (DR2 and DC6), the race domains (DR2: troglodyte clerics take Evil and Destruction) and the
/// opposite-alignment counterparts (DR3).</item>
/// <item>The DR4 Missing list: the sample spells the game cannot prepare as printed.</item>
/// </list>
/// Delegated RAW readings and design choices recorded in docs/systems/RULES_COVERAGE.md 4.1 (2026-11-30).
/// </summary>
public static class NpcSpellLoadouts
{
    public const string Cleric5Id = "dmg:cleric5";
    public const string Druid5Id = "dmg:druid5";
    public const string Sorcerer5Id = "dmg:sorcerer5";
    /// <summary>The prefix of a loadout built by DC1 alone (DR1 d): "dc1:" + class + level.</summary>
    public const string PreferencePrefix = "dc1:";

    private static readonly List<NpcSpellSample> SampleList = BuildSamples();

    /// <summary>Every DMG sample with a spell list in the game.</summary>
    public static IReadOnlyList<NpcSpellSample> Samples => SampleList;

    /// <summary>The DMG sample of <paramref name="className"/> at <paramref name="classLevel"/> (DR1 a, b), or null.</summary>
    public static NpcSpellSample SampleFor(string className, int classLevel)
    {
        foreach (NpcSpellSample s in SampleList)
        {
            if (s.ClassLevel == classLevel && string.Equals(s.ClassName, className, StringComparison.OrdinalIgnoreCase))
                return s;
        }
        return null;
    }

    private static List<NpcSpellSample> BuildSamples()
    {
        var list = new List<NpcSpellSample>();

        // DMG p.114-115: the sample 5th-level NPC cleric (a human, Healing and Protection; 5/5/4/3 with Wis 16).
        var cleric = new NpcSpellSample
        {
            Id = Cleric5Id, ClassName = "Cleric", ClassLevel = 5, SampleRace = "human", Source = "DMG p.114-115",
            Domains = new List<string> { "Healing", "Protection" },
        };
        cleric.Spells.Add(new NpcSampleSpell(SpellNames.DETECT_MAGIC, 0));
        cleric.Spells.Add(new NpcSampleSpell(SpellNames.GUIDANCE, 0, 2));
        cleric.Spells.Add(new NpcSampleSpell(SpellNames.LIGHT, 0));
        cleric.Spells.Add(new NpcSampleSpell(SpellNames.RESISTANCE, 0));
        cleric.Spells.Add(new NpcSampleSpell(SpellNames.BANE, 1));
        cleric.Spells.Add(new NpcSampleSpell(SpellNames.BLESS, 1, 2));
        cleric.Spells.Add(new NpcSampleSpell(SpellNames.SANCTUARY, 1, 1, domain: true));
        cleric.Spells.Add(new NpcSampleSpell(SpellNames.SHIELD_OF_FAITH, 1));
        cleric.Spells.Add(new NpcSampleSpell(SpellNames.AID, 2));
        cleric.Spells.Add(new NpcSampleSpell(SpellNames.BULLS_STRENGTH, 2));
        cleric.Spells.Add(new NpcSampleSpell(SpellNames.CURE_MODERATE_WOUNDS, 2, 1, domain: true));
        cleric.Spells.Add(new NpcSampleSpell(SpellNames.SOUND_BURST, 2));
        cleric.Spells.Add(new NpcSampleSpell(SpellNames.DISPEL_MAGIC, 3));
        cleric.Spells.Add(new NpcSampleSpell(SpellNames.MAGIC_CIRCLE_AGAINST_EVIL, 3));
        cleric.Spells.Add(new NpcSampleSpell(SpellNames.PROTECTION_FROM_ENERGY, 3, 1, domain: true));
        cleric.GearItemIds.Add(ScrollFactory.GenerateScrollId(SpellNames.CURE_LIGHT_WOUNDS, "Divine"));
        cleric.GearItemIds.Add(ScrollFactory.GenerateScrollId(SpellNames.CURE_LIGHT_WOUNDS, "Divine"));
        cleric.GearNotGiven.AddRange(new[] { "+1 full plate", "+1 heavy steel shield", "masterwork morningstar", "light crossbow and 10 bolts", "wooden holy symbol", "6 torches" });
        list.Add(cleric);

        // DMG p.116-117: the sample 5th-level NPC druid (a lizardfolk with a crocodile companion; 5/4/3/2 with Wis 16).
        var druid = new NpcSpellSample
        {
            Id = Druid5Id, ClassName = "Druid", ClassLevel = 5, SampleRace = "lizardfolk", Source = "DMG p.116-117",
        };
        druid.Spells.Add(new NpcSampleSpell(SpellNames.DETECT_MAGIC, 0));
        druid.Spells.Add(new NpcSampleSpell(SpellNames.DETECT_POISON, 0));
        druid.Spells.Add(new NpcSampleSpell(SpellNames.GUIDANCE, 0));
        druid.Spells.Add(new NpcSampleSpell(SpellNames.LIGHT, 0));
        druid.Spells.Add(new NpcSampleSpell(SpellNames.PURIFY_FOOD_DRINK, 0));
        druid.Spells.Add(new NpcSampleSpell(SpellNames.ENTANGLE, 1));
        druid.Spells.Add(new NpcSampleSpell(SpellNames.MAGIC_FANG, 1, 2));
        druid.Spells.Add(new NpcSampleSpell(SpellNames.OBSCURING_MIST, 1));
        druid.Spells.Add(new NpcSampleSpell(SpellNames.BARKSKIN, 2));
        druid.Spells.Add(new NpcSampleSpell(FlameBladeId, 2));
        druid.Spells.Add(new NpcSampleSpell(SpellNames.RESIST_ENERGY, 2));
        druid.Spells.Add(new NpcSampleSpell(SpellNames.CALL_LIGHTNING, 3));
        druid.Spells.Add(new NpcSampleSpell(SpellNames.PROTECTION_FROM_ENERGY, 3));
        druid.GearItemIds.Add(ScrollFactory.GenerateScrollId(SpellNames.CURE_MODERATE_WOUNDS, "Divine"));
        druid.GearItemIds.Add(ScrollFactory.GenerateScrollId(SpellNames.CURE_MODERATE_WOUNDS, "Divine"));
        druid.GearItemIds.Add(ScrollFactory.GenerateScrollId(SpellNames.NEUTRALIZE_POISON, "Divine"));
        druid.GearItemIds.Add(ScrollFactory.GenerateScrollId(SpellNames.NEUTRALIZE_POISON, "Divine"));
        druid.GearItemIds.Add(WandFactory.GenerateWandId(SpellNames.CURE_LIGHT_WOUNDS));
        druid.GearNotGiven.AddRange(new[] { "2 scrolls of speak with plants (no such spell in the game)", "phylactery of faithfulness", "2 Quaal's feather tokens (tree)", "heavy wooden shield", "masterwork scimitar", "masterwork sling and 10 bullets" });
        list.Add(druid);

        // DMG p.124: the sample 5th-level NPC sorcerer (a kobold with a Tiny viper familiar; known 6/4/2, per day 6/7/5 with Cha 16).
        var sorcerer = new NpcSpellSample
        {
            Id = Sorcerer5Id, ClassName = "Sorcerer", ClassLevel = 5, SampleRace = "kobold", Source = "DMG p.124",
        };
        foreach (string id in new[] { SpellNames.DAZE, SpellNames.GHOST_SOUND, SpellNames.MAGE_HAND, SpellNames.RAY_OF_FROST, SpellNames.READ_MAGIC, SpellNames.TOUCH_OF_FATIGUE })
            sorcerer.Spells.Add(new NpcSampleSpell(id, 0));
        foreach (string id in new[] { SpellNames.CAUSE_FEAR, SpellNames.MAGE_ARMOR, SpellNames.MAGIC_MISSILE, SpellNames.SLEEP })
            sorcerer.Spells.Add(new NpcSampleSpell(id, 1));
        foreach (string id in new[] { SpellNames.BLUR, SpellNames.FLAMING_SPHERE })
            sorcerer.Spells.Add(new NpcSampleSpell(id, 2));
        sorcerer.GearItemIds.Add(PotionFactory.GeneratePotionId(SpellNames.BLUR));
        sorcerer.GearItemIds.Add(PotionFactory.GeneratePotionId(SpellNames.CURE_MODERATE_WOUNDS));
        sorcerer.GearItemIds.Add(PotionFactory.GeneratePotionId(SpellNames.HASTE));
        sorcerer.GearItemIds.Add(ScrollFactory.GenerateScrollId(SpellNames.INVISIBILITY, "Arcane"));
        sorcerer.GearItemIds.Add(ScrollFactory.GenerateScrollId(SpellNames.INVISIBILITY, "Arcane"));
        sorcerer.GearItemIds.Add(ScrollFactory.GenerateScrollId(SpellNames.MELFS_ACID_ARROW, "Arcane"));
        sorcerer.GearItemIds.Add(ScrollFactory.GenerateScrollId(SpellNames.MELFS_ACID_ARROW, "Arcane"));
        sorcerer.GearItemIds.Add(ScrollFactory.GenerateScrollId(SpellNames.WEB, "Arcane"));
        sorcerer.GearItemIds.Add(ScrollFactory.GenerateScrollId(SpellNames.WEB, "Arcane"));
        sorcerer.GearNotGiven.AddRange(new[] { "bracers of armor +1", "masterwork halfspear", "masterwork light crossbow and 10 bolts", "dagger", "Tiny viper familiar" });
        list.Add(sorcerer);

        return list;
    }

    // ── Spells the samples name that SpellDatabase lacks (no SpellNames constant either) ──

    /// <summary>Flame blade (PHB p.231; Drd 2): not in SpellDatabase (SPL-344).</summary>
    public const string FlameBladeId = "flame_blade";

    /// <summary>
    /// The Missing list: each sample spell the game cannot prepare as printed, and why: a spell the game lacks (DR4) or a
    /// class entry the game's data lacks against RAW (a workaround, not a RAW reading: SPL-251). Pinned by NpcSpellLoadoutTests
    /// against SpellDatabase, so a spell added to the game (or a class entry fixed) fails the test until the list is
    /// updated and the substitution falls away.
    /// </summary>
    public static readonly IReadOnlyList<NpcMissingSampleSpell> Missing = new List<NpcMissingSampleSpell>
    {
        // Not a DR4 reading: RAW puts Guidance on the druid list (PHB p.238: Clr 0, Drd 0); the swap works around the game's
        // data, which lacks the druid entry (SPL-251), and falls away when that is fixed.
        new NpcMissingSampleSpell(Druid5Id, SpellNames.GUIDANCE, 0, "not on the druid list in the game (PHB p.238: Clr 0, Drd 0; a data workaround, SPL-251)", "SPL-251"),
        new NpcMissingSampleSpell(Druid5Id, FlameBladeId, 2, "not in SpellDatabase", "SPL-344"),
    };

    // ── DC1: class preference orders ──

    private static readonly Dictionary<string, string[][]> Orders = new Dictionary<string, string[][]>(StringComparer.OrdinalIgnoreCase)
    {
        {
            "Cleric", new[]
            {
                new[] { SpellNames.GUIDANCE, SpellNames.RESISTANCE, SpellNames.DETECT_MAGIC, SpellNames.LIGHT, SpellNames.INFLICT_MINOR_WOUNDS,
                        SpellNames.VIRTUE, SpellNames.CURE_MINOR_WOUNDS, SpellNames.CREATE_WATER, SpellNames.MENDING, SpellNames.READ_MAGIC, SpellNames.DETECT_POISON },
                new[] { SpellNames.BANE, SpellNames.BLESS, SpellNames.SHIELD_OF_FAITH, SpellNames.SANCTUARY, SpellNames.COMMAND, SpellNames.DOOM,
                        SpellNames.CAUSE_FEAR, SpellNames.INFLICT_LIGHT_WOUNDS, SpellNames.DIVINE_FAVOR, SpellNames.MAGIC_WEAPON, SpellNames.ENTROPIC_SHIELD,
                        SpellNames.PROTECTION_FROM_EVIL, SpellNames.PROTECTION_FROM_GOOD, SpellNames.PROTECTION_FROM_CHAOS, SpellNames.PROTECTION_FROM_LAW,
                        SpellNames.MAGIC_STONE, SpellNames.OBSCURING_MIST, SpellNames.CURE_LIGHT_WOUNDS },
                new[] { SpellNames.AID, SpellNames.BULLS_STRENGTH, SpellNames.SOUND_BURST, SpellNames.HOLD_PERSON, SpellNames.CURE_MODERATE_WOUNDS,
                        SpellNames.SPIRITUAL_WEAPON, SpellNames.SILENCE, SpellNames.INFLICT_MODERATE_WOUNDS, SpellNames.DEATH_KNELL, SpellNames.SHATTER,
                        SpellNames.BEARS_ENDURANCE, SpellNames.OWLS_WISDOM, SpellNames.SHIELD_OTHER, SpellNames.DARKNESS, SpellNames.DESECRATE, SpellNames.RESIST_ENERGY },
                new[] { SpellNames.DISPEL_MAGIC, SpellNames.MAGIC_CIRCLE_AGAINST_EVIL, SpellNames.PROTECTION_FROM_ENERGY, SpellNames.SEARING_LIGHT,
                        SpellNames.PRAYER, SpellNames.BESTOW_CURSE, SpellNames.BLINDNESS_DEAFNESS, SpellNames.INFLICT_SERIOUS_WOUNDS, SpellNames.CONTAGION,
                        SpellNames.MAGIC_CIRCLE_AGAINST_GOOD, SpellNames.MAGIC_CIRCLE_AGAINST_LAW, SpellNames.MAGIC_VESTMENT, SpellNames.DAYLIGHT,
                        SpellNames.CURE_SERIOUS_WOUNDS },
            }
        },
        {
            "Druid", new[]
            {
                new[] { SpellNames.DETECT_MAGIC, SpellNames.DETECT_POISON, SpellNames.LIGHT, SpellNames.RESISTANCE, SpellNames.CREATE_WATER,
                        SpellNames.KNOW_DIRECTION, SpellNames.MENDING, SpellNames.READ_MAGIC },
                new[] { SpellNames.ENTANGLE, SpellNames.MAGIC_FANG, SpellNames.OBSCURING_MIST, SpellNames.PRODUCE_FLAME, SpellNames.SUMMON_NATURES_ALLY_1,
                        SpellNames.CURE_LIGHT_WOUNDS, SpellNames.LONGSTRIDER, SpellNames.JUMP, SpellNames.MAGIC_STONE, SpellNames.CALM_ANIMALS },
                new[] { SpellNames.BARKSKIN, SpellNames.RESIST_ENERGY, SpellNames.FLAMING_SPHERE, SpellNames.HEAT_METAL, SpellNames.HOLD_ANIMAL,
                        SpellNames.SUMMON_NATURES_ALLY_2, SpellNames.BULLS_STRENGTH, SpellNames.BEARS_ENDURANCE, SpellNames.CATS_GRACE, SpellNames.OWLS_WISDOM,
                        SpellNames.FOG_CLOUD, SpellNames.GUST_OF_WIND },
                new[] { SpellNames.CALL_LIGHTNING, SpellNames.PROTECTION_FROM_ENERGY, SpellNames.SLEET_STORM, SpellNames.DOMINATE_ANIMAL,
                        SpellNames.SUMMON_NATURES_ALLY_3, SpellNames.PLANT_GROWTH, SpellNames.CONTAGION, SpellNames.DAYLIGHT },
            }
        },
        {
            // Sor/Wiz share one list (the wizard reads the same order).
            "Sorcerer", new[]
            {
                new[] { SpellNames.DAZE, SpellNames.GHOST_SOUND, SpellNames.MAGE_HAND, SpellNames.RAY_OF_FROST, SpellNames.READ_MAGIC, SpellNames.TOUCH_OF_FATIGUE,
                        SpellNames.DANCING_LIGHTS, SpellNames.DETECT_MAGIC, SpellNames.RESISTANCE, SpellNames.ACID_SPLASH, SpellNames.DISRUPT_UNDEAD,
                        SpellNames.FLARE, SpellNames.LIGHT, SpellNames.PRESTIDIGITATION, SpellNames.MENDING },
                new[] { SpellNames.CAUSE_FEAR, SpellNames.MAGE_ARMOR, SpellNames.MAGIC_MISSILE, SpellNames.OBSCURING_MIST, SpellNames.SLEEP,
                        SpellNames.SHIELD, SpellNames.BURNING_HANDS, SpellNames.COLOR_SPRAY, SpellNames.CHILL_TOUCH },
                new[] { SpellNames.BLUR, SpellNames.FLAMING_SPHERE, SpellNames.INVISIBILITY, SpellNames.MELFS_ACID_ARROW, SpellNames.SCORCHING_RAY,
                        SpellNames.GLITTERDUST, SpellNames.WEB, SpellNames.MIRROR_IMAGE, SpellNames.BULLS_STRENGTH, SpellNames.BEARS_ENDURANCE,
                        SpellNames.CATS_GRACE, SpellNames.DARKNESS },
                new[] { SpellNames.DISPEL_MAGIC, SpellNames.HOLD_PERSON, SpellNames.LIGHTNING_BOLT, SpellNames.FIREBALL, SpellNames.HASTE,
                        SpellNames.STINKING_CLOUD, SpellNames.SLEET_STORM, SpellNames.PROTECTION_FROM_ENERGY, SpellNames.MAGIC_CIRCLE_AGAINST_EVIL,
                        SpellNames.MAGIC_CIRCLE_AGAINST_GOOD },
            }
        },
        {
            // DC2 (batch 15 step 10; the adept preference order): the DMG prints no adept sample, so the order is the healer's
            // the goblin_adept fixture plays. At 1st level cure light wounds, bless, sleep, burning hands, cause fear, command;
            // at 2nd cure moderate wounds and scorching ray first (DC2 as written). The 0- and 3rd-level orders and the tails
            // follow the same pattern (a cure first, then damage and control, then defense, then utility; a design choice
            // recorded with DC2 in RULES_COVERAGE 4.1). Every id is on the adept list at that level (DMG p.108; the spells the
            // game lacks, SPL-347, are left out). AdeptCastingTests pins them.
            "Adept", new[]
            {
                new[] { SpellNames.CURE_MINOR_WOUNDS, SpellNames.TOUCH_OF_FATIGUE, SpellNames.GUIDANCE, SpellNames.LIGHT, SpellNames.GHOST_SOUND,
                        SpellNames.DETECT_MAGIC, SpellNames.CREATE_WATER, SpellNames.MENDING, SpellNames.READ_MAGIC, SpellNames.PURIFY_FOOD_DRINK },
                new[] { SpellNames.CURE_LIGHT_WOUNDS, SpellNames.BLESS, SpellNames.SLEEP, SpellNames.BURNING_HANDS, SpellNames.CAUSE_FEAR,
                        SpellNames.COMMAND, SpellNames.OBSCURING_MIST, SpellNames.PROTECTION_FROM_EVIL, SpellNames.PROTECTION_FROM_GOOD,
                        SpellNames.PROTECTION_FROM_CHAOS, SpellNames.PROTECTION_FROM_LAW, SpellNames.ENDURE_ELEMENTS, SpellNames.COMPREHEND_LANGUAGES,
                        SpellNames.DETECT_EVIL, SpellNames.DETECT_GOOD, SpellNames.DETECT_CHAOS, SpellNames.DETECT_LAW },
                new[] { SpellNames.CURE_MODERATE_WOUNDS, SpellNames.SCORCHING_RAY, SpellNames.WEB, SpellNames.BULLS_STRENGTH, SpellNames.INVISIBILITY,
                        SpellNames.MIRROR_IMAGE, SpellNames.BEARS_ENDURANCE, SpellNames.CATS_GRACE, SpellNames.DARKNESS, SpellNames.RESIST_ENERGY,
                        SpellNames.AID, SpellNames.SEE_INVISIBILITY, SpellNames.DELAY_POISON },
                new[] { SpellNames.CURE_SERIOUS_WOUNDS, SpellNames.LIGHTNING_BOLT, SpellNames.BESTOW_CURSE, SpellNames.CONTAGION, SpellNames.DAYLIGHT,
                        SpellNames.NEUTRALIZE_POISON, SpellNames.REMOVE_CURSE, SpellNames.REMOVE_DISEASE, SpellNames.CONTINUAL_FLAME },
            }
        },
    };

    /// <summary>
    /// DC2 (batch 15 step 10): the prepared list a <paramref name="className"/> <paramref name="classLevel"/> with key score
    /// <paramref name="keyScore"/> gets from its preference order: at each spell level up to <see cref="MaxPreferenceLevel"/>,
    /// as many entries as BonusSpellRules gives slots (the class table, the key ability's bonus spells and the minimum
    /// score; DMG p.107-108 for the adept), taken from the order in turn (cycling when there are more slots than spells).
    /// Pure data: the goblin_adept fixture's list (NPCDatabase_G), filled to the slots its own Wisdom gives.
    /// </summary>
    public static List<PreparedSpellEntry> PreferenceFill(string className, int classLevel, int keyScore)
    {
        var entries = new List<PreparedSpellEntry>();
        int highest = Math.Min(SpellSlotTables.HighestSpellLevel(className, classLevel), MaxPreferenceLevel);
        for (int level = 0; level <= highest; level++)
        {
            IReadOnlyList<string> order = Preference(className, level);
            int count = BonusSpellRules.SlotsFor(className, classLevel, level, keyScore);
            for (int i = 0; i < count && order.Count > 0; i++)
                entries.Add(new PreparedSpellEntry(order[i % order.Count], className));
        }
        return entries;
    }

    /// <summary>The classes with a DC1 order (the wizard reads the sorcerer's, one Sor/Wiz list).</summary>
    public static IEnumerable<string> PreferenceClasses => Orders.Keys;

    /// <summary>The highest spell level a DC1 order covers.</summary>
    public const int MaxPreferenceLevel = 3;

    /// <summary>
    /// The DC1 order of <paramref name="className"/> at <paramref name="spellLevel"/> (the wizard reads the sorcerer's), or
    /// an empty list for a class or level with none.
    /// </summary>
    public static IReadOnlyList<string> Preference(string className, int spellLevel)
    {
        string key = string.Equals(className, "Wizard", StringComparison.OrdinalIgnoreCase) ? "Sorcerer" : className;
        if (key == null || !Orders.TryGetValue(key, out string[][] levels) || spellLevel < 0 || spellLevel >= levels.Length)
            return Array.Empty<string>();
        return levels[spellLevel];
    }

    // ── DR2 and DC6: domains ──

    /// <summary>
    /// DR2 (MM p.247: a troglodyte cleric takes two of Chaos, Death, Destruction and Evil; the pick is left open): the
    /// race's options in DC6's order. The game gives a troglodyte cleric the first two its alignment allows (PHB p.32: an
    /// alignment domain only for a cleric of that alignment, which MM p.247 keeps without a deity), so a chaotic evil one
    /// takes Evil and Destruction (DC6: Chaos + Evil and Chaos + Destruction are also complete in DomainDatabase, Death is
    /// not; batch 14's Destruction smite gives the most combat value at 5th level).
    /// The other races' options (MM p.29, 130, 134, 154, 169, 253, 260; the pick is left open there too) stand in the same
    /// kind of order: the usual alignment's domain first, then combat value.
    /// </summary>
    private static readonly Dictionary<string, string[]> RaceDomainOptions = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        { "troglodyte", new[] { "Evil", "Destruction", "Chaos", "Death" } },
        { "bugbear", new[] { "Evil", "Chaos", "War", "Trickery" } },           // MM p.29
        { "gnoll", new[] { "Evil", "Chaos", "War", "Trickery" } },             // MM p.130
        { "goblin", new[] { "Evil", "Trickery", "Chaos" } },                   // MM p.134
        { "hobgoblin", new[] { "Evil", "Destruction", "Trickery" } },          // MM p.154
        { "lizardfolk", new[] { "Animal", "Water", "Plant" } },                // MM p.169
        { "vampire", new[] { "Evil", "Destruction", "Chaos", "Trickery" } },   // MM p.253
        { "xill", new[] { "Evil", "Strength", "Law", "Travel" } },             // MM p.260
    };

    /// <summary>The race's domain options in DC6's order (DR2), or null when the sample's domains stand.</summary>
    public static IReadOnlyList<string> DomainOptionsForRace(string raceId)
    {
        if (string.IsNullOrWhiteSpace(raceId))
            return null;
        return RaceDomainOptions.TryGetValue(raceId.Trim(), out string[] d) ? d : null;
    }

    /// <summary>The domains the race's entry sets for its clerics of its usual alignment (DR2): its first two options, or null.</summary>
    public static IReadOnlyList<string> DomainsForRace(string raceId)
    {
        IReadOnlyList<string> options = DomainOptionsForRace(raceId);
        return options == null ? null : options.Take(2).ToList();
    }

    /// <summary>
    /// The two domains a cleric of <paramref name="raceId"/> and <paramref name="alignment"/> takes (DR2): the first two of
    /// the race's options (DC6's order) that the alignment allows (PHB p.32, GameManager.ClericDomainMatchesAlignment), or
    /// null when the race sets none. A troglodyte that is not evil skips Evil, one that is not chaotic skips Chaos.
    /// </summary>
    public static IReadOnlyList<string> DomainsForRace(string raceId, Alignment alignment)
    {
        IReadOnlyList<string> options = DomainOptionsForRace(raceId);
        if (options == null)
            return null;
        return options.Where(d => GameManager.ClericDomainMatchesAlignment(d, alignment)).Take(2).ToList();
    }

    /// <summary>
    /// The domain slot order (DC1 for domain slots): per spell level, the domain spells in combat value order (damage and
    /// control, then defense, then healing). A sample's domain spell that is not a spell of the cleric's domains (DR2)
    /// gives way to the first of these that is.
    /// </summary>
    private static readonly string[][] DomainOrder =
    {
        new string[0],
        new[] { SpellNames.INFLICT_LIGHT_WOUNDS, SpellNames.CAUSE_FEAR, SpellNames.PROTECTION_FROM_GOOD, SpellNames.PROTECTION_FROM_LAW,
                SpellNames.SANCTUARY, SpellNames.CURE_LIGHT_WOUNDS },
        new[] { SpellNames.SHATTER, SpellNames.DEATH_KNELL, SpellNames.DESECRATE, SpellNames.SHIELD_OTHER, SpellNames.CURE_MODERATE_WOUNDS },
        new[] { SpellNames.CONTAGION, SpellNames.MAGIC_CIRCLE_AGAINST_GOOD, SpellNames.MAGIC_CIRCLE_AGAINST_LAW, SpellNames.PROTECTION_FROM_ENERGY,
                SpellNames.CURE_SERIOUS_WOUNDS },
    };

    /// <summary>The domain slot order at <paramref name="spellLevel"/>, or an empty list.</summary>
    public static IReadOnlyList<string> DomainPreference(int spellLevel)
        => spellLevel >= 0 && spellLevel < DomainOrder.Length ? DomainOrder[spellLevel] : Array.Empty<string>();

    // ── DR3: opposite-alignment counterparts ──

    private static readonly Dictionary<string, string> Counterparts = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        { SpellNames.PROTECTION_FROM_EVIL, SpellNames.PROTECTION_FROM_GOOD },
        { SpellNames.PROTECTION_FROM_GOOD, SpellNames.PROTECTION_FROM_EVIL },
        { SpellNames.PROTECTION_FROM_CHAOS, SpellNames.PROTECTION_FROM_LAW },
        { SpellNames.PROTECTION_FROM_LAW, SpellNames.PROTECTION_FROM_CHAOS },
        { SpellNames.MAGIC_CIRCLE_AGAINST_EVIL, SpellNames.MAGIC_CIRCLE_AGAINST_GOOD },
        { SpellNames.MAGIC_CIRCLE_AGAINST_GOOD, SpellNames.MAGIC_CIRCLE_AGAINST_EVIL },
        { SpellNames.MAGIC_CIRCLE_AGAINST_CHAOS, SpellNames.MAGIC_CIRCLE_AGAINST_LAW },
        { SpellNames.MAGIC_CIRCLE_AGAINST_LAW, SpellNames.MAGIC_CIRCLE_AGAINST_CHAOS },
    };

    /// <summary>DR3: the opposite-alignment counterpart of <paramref name="spellId"/> (protection from evil and from good), or null.</summary>
    public static string Counterpart(string spellId)
        => spellId != null && Counterparts.TryGetValue(spellId, out string c) ? c : null;

    /// <summary>Every sample id in a stable order (for the manifest test).</summary>
    public static IEnumerable<string> SampleIds => SampleList.Select(s => s.Id);

    // ── DR1 c: the MM's printed innate sorcerer lists (batch 15 step 9, R9) ──

    public const string DriderId = "mm:drider";
    public const string DarkNagaId = "mm:dark_naga";
    public const string SpiritNagaId = "mm:spirit_naga";
    public const string CouatlId = "mm:couatl";
    /// <summary>The prefix of a true dragon colour's printed sample: "mm:dragon_" + the colour in lower case.</summary>
    public const string DragonPrefix = "mm:dragon_";

    private static readonly List<NpcSpellSample> InnateSampleList = BuildInnateSamples();

    /// <summary>
    /// The MM monsters' printed sorcerer spells known (DR1 c): the drider's typical sorcerer (MM p.89-90, caster level 6),
    /// the dark naga's (MM p.192, caster level 7), the spirit naga's (MM p.193, caster level 7) and the couatl's (MM p.38,
    /// caster level 9; both batch 16 step 19) and each true dragon colour's sample stat block that casts (MM p.72-88).
    /// <see cref="NpcSpellSample.ClassLevel"/> is the sample's caster level; a dragon's sample is printed for one age, and
    /// the colour's other ages pick from it (<see cref="NpcSpellLoadoutBuilder.InnateKnownSpells"/>). Only a dragon's spell levels
    /// 0-3 are kept: the game's ages (to Adult) reach caster level 7, which knows no 4th-level spell (PHB Table 3-17).
    /// The white (a young white, MM p.78) and brass (a wyrmling, MM p.80) samples cast nothing, so those colours take DC1.
    /// </summary>
    public static IReadOnlyList<NpcSpellSample> InnateSamples => InnateSampleList;

    /// <summary>The innate sample with <paramref name="id"/> (<see cref="DriderId"/>, <see cref="DarkNagaId"/>, a dragon's), or null.</summary>
    public static NpcSpellSample InnateSampleFor(string id)
    {
        if (string.IsNullOrEmpty(id))
            return null;
        foreach (NpcSpellSample s in InnateSampleList)
        {
            if (string.Equals(s.Id, id, StringComparison.Ordinal))
                return s;
        }
        return null;
    }

    /// <summary>The innate sample id of a true dragon colour (whether or not the colour has one).</summary>
    public static string DragonSampleId(DragonType type) => DragonPrefix + type.ToString().ToLowerInvariant();

    /// <summary>The printed sample of <paramref name="type"/> that casts, or null (white, brass).</summary>
    public static NpcSpellSample DragonSampleFor(DragonType type) => InnateSampleFor(DragonSampleId(type));

    private static NpcSpellSample Innate(string id, int casterLevel, string race, string source, params string[][] levels)
    {
        var s = new NpcSpellSample { Id = id, ClassName = "Sorcerer", ClassLevel = casterLevel, SampleRace = race, Source = source };
        for (int level = 0; level < levels.Length; level++)
        {
            foreach (string spellId in levels[level])
                s.Spells.Add(new NpcSampleSpell(spellId, level));
        }
        return s;
    }

    private static List<NpcSpellSample> BuildInnateSamples()
    {
        // Summarized from the books as ids, in the printed order; 3.0 names read as their 3.5 spells (Nystul's undetectable
        // aura and magic aura: Nystul's magic aura; resist elements: resist energy; protection from elements: protection
        // from energy).
        return new List<NpcSpellSample>
        {
            Innate(DriderId, 6, "drider", "MM p.89-90 (typical drider sorcerer)",
                new[] { SpellNames.DAZE, SpellNames.DETECT_MAGIC, SpellNames.GHOST_SOUND, SpellNames.MAGE_HAND, SpellNames.RAY_OF_FROST, SpellNames.READ_MAGIC, SpellNames.RESISTANCE },
                new[] { SpellNames.MAGE_ARMOR, SpellNames.MAGIC_MISSILE, SpellNames.RAY_OF_ENFEEBLEMENT, SpellNames.SILENT_IMAGE },
                new[] { SpellNames.INVISIBILITY, SpellNames.WEB },
                new[] { SpellNames.LIGHTNING_BOLT }),
            Innate(DarkNagaId, 7, "dark_naga", "MM p.192 (typical dark naga sorcerer)",
                new[] { SpellNames.DAZE, SpellNames.DETECT_MAGIC, SpellNames.LIGHT, SpellNames.MAGE_HAND, SpellNames.OPEN_CLOSE, SpellNames.RAY_OF_FROST, SpellNames.READ_MAGIC },
                new[] { SpellNames.EXPEDITIOUS_RETREAT, SpellNames.MAGIC_MISSILE, SpellNames.RAY_OF_ENFEEBLEMENT, SpellNames.SHIELD, SpellNames.SILENT_IMAGE },
                new[] { SpellNames.CATS_GRACE, SpellNames.INVISIBILITY, SpellNames.SCORCHING_RAY },
                new[] { SpellNames.DISPLACEMENT, SpellNames.LIGHTNING_BOLT }),
            // The spirit naga (MM p.193), caster level 7; cleric, Chaos and Evil domain spells as arcane spells.
            Innate(SpiritNagaId, 7, "spirit_naga", "MM p.193 (typical spirit naga sorcerer)",
                new[] { SpellNames.CURE_MINOR_WOUNDS, SpellNames.DAZE, SpellNames.DETECT_MAGIC, SpellNames.MAGE_HAND, SpellNames.OPEN_CLOSE, SpellNames.RAY_OF_FROST, SpellNames.READ_MAGIC },
                new[] { SpellNames.CHARM_PERSON, SpellNames.CURE_LIGHT_WOUNDS, SpellNames.DIVINE_FAVOR, SpellNames.MAGIC_MISSILE, SpellNames.SHIELD_OF_FAITH },
                new[] { SpellNames.CATS_GRACE, SpellNames.INVISIBILITY, SpellNames.SUMMON_SWARM },
                new[] { SpellNames.DISPLACEMENT, SpellNames.FIREBALL }),
            // The couatl (MM p.38), caster level 9; cleric, Air, Good and Law domain spells as arcane spells. The MM prints
            // obscuring mist at 0 level and wind wall at 1st, levels neither has on any list (PHB p.258, p.302).
            Innate(CouatlId, 9, "couatl", "MM p.38 (typical couatl)",
                new[] { SpellNames.CURE_MINOR_WOUNDS, SpellNames.DAZE, SpellNames.DISRUPT_UNDEAD, SpellNames.LIGHT, SpellNames.OBSCURING_MIST, SpellNames.RAY_OF_FROST, SpellNames.READ_MAGIC, SpellNames.RESISTANCE },
                new[] { SpellNames.ENDURE_ELEMENTS, SpellNames.MAGE_ARMOR, SpellNames.PROTECTION_FROM_CHAOS, SpellNames.TRUE_STRIKE, SpellNames.WIND_WALL },
                new[] { SpellNames.CURE_MODERATE_WOUNDS, SpellNames.EAGLES_SPLENDOR, SpellNames.SCORCHING_RAY, SpellNames.SILENCE },
                new[] { MonsterSpellLikeData.GaseousForm, SpellNames.MAGIC_CIRCLE_AGAINST_EVIL, SpellNames.SUMMON_MONSTER_3 },
                new[] { SpellNames.CHARM_MONSTER, SpellNames.FREEDOM_OF_MOVEMENT }),
            // The young adult black dragon (MM p.72), caster level 1.
            Innate(DragonSampleId(DragonType.Black), 1, "dragon_black", "MM p.72 (young adult black dragon)",
                new[] { SpellNames.DAZE, SpellNames.DETECT_MAGIC, SpellNames.RAY_OF_FROST, SpellNames.RESISTANCE },
                new[] { SpellNames.MAGE_ARMOR, SpellNames.PROTECTION_FROM_GOOD }),
            // The mature adult blue dragon (MM p.73-74), caster level 7; it casts cleric spells as arcane spells (MM p.73).
            Innate(DragonSampleId(DragonType.Blue), 7, "dragon_blue", "MM p.73-74 (mature adult blue dragon)",
                new[] { SpellNames.DANCING_LIGHTS, SpellNames.DETECT_MAGIC, SpellNames.GHOST_SOUND, SpellNames.MAGE_HAND, SpellNames.RAY_OF_FROST, SpellNames.READ_MAGIC, SpellNames.RESISTANCE },
                new[] { SpellNames.ALARM, SpellNames.COMMAND, SpellNames.MAGIC_MISSILE, SpellNames.NYSTULS_MAGIC_AURA, SpellNames.SHIELD_OF_FAITH },
                new[] { SpellNames.DARKNESS, SpellNames.INVISIBILITY, SpellNames.SHATTER },
                new[] { SpellNames.CURE_SERIOUS_WOUNDS, SpellNames.DISPEL_MAGIC }),
            // The adult green dragon (MM p.75), caster level 5.
            Innate(DragonSampleId(DragonType.Green), 5, "dragon_green", "MM p.75 (adult green dragon)",
                new[] { SpellNames.ARCANE_MARK, SpellNames.DANCING_LIGHTS, SpellNames.DETECT_MAGIC, SpellNames.GHOST_SOUND, SpellNames.READ_MAGIC, SpellNames.RESISTANCE },
                new[] { SpellNames.EXPEDITIOUS_RETREAT, SpellNames.NYSTULS_MAGIC_AURA, SpellNames.SHIELD, SpellNames.TRUE_STRIKE },
                new[] { SpellNames.BLUR, SpellNames.DETECT_THOUGHTS }),
            // The very old red dragon (MM p.77), caster level 13 (MM p.76's age table; "as 13th-level sorcerer"): its
            // 0-3rd-level spells; cleric spells as arcane (MM p.76).
            Innate(DragonSampleId(DragonType.Red), 13,"dragon_red", "MM p.77 (very old red dragon, levels 0-3)",
                new[] { SpellNames.ARCANE_MARK, SpellNames.DANCING_LIGHTS, SpellNames.DETECT_MAGIC, SpellNames.GHOST_SOUND, SpellNames.GUIDANCE, SpellNames.MAGE_HAND, SpellNames.PRESTIDIGITATION, SpellNames.READ_MAGIC, SpellNames.RESISTANCE },
                new[] { SpellNames.ALARM, SpellNames.CHILL_TOUCH, SpellNames.DIVINE_FAVOR, SpellNames.MAGIC_MISSILE, SpellNames.SHIELD },
                new[] { SpellNames.CATS_GRACE, SpellNames.CURE_MODERATE_WOUNDS, SpellNames.DARKNESS, SpellNames.DETECT_THOUGHTS, SpellNames.INVISIBILITY },
                new[] { SpellNames.DEEPER_DARKNESS, SpellNames.DISPEL_MAGIC, SpellNames.HASTE, SpellNames.PROTECTION_FROM_ENERGY }),
            // The juvenile bronze dragon (MM p.82), caster level 3; cleric spells as arcane (MM p.81).
            Innate(DragonSampleId(DragonType.Bronze), 3, "dragon_bronze", "MM p.82 (juvenile bronze dragon)",
                new[] { SpellNames.DANCING_LIGHTS, SpellNames.DETECT_MAGIC, SpellNames.MAGE_HAND, SpellNames.RAY_OF_FROST, SpellNames.READ_MAGIC },
                new[] { SpellNames.ANIMATE_ROPE, SpellNames.MAGIC_MISSILE, SpellNames.SHIELD }),
            // The young copper dragon (MM p.83-84), caster level 1; cleric spells as arcane (MM p.83).
            Innate(DragonSampleId(DragonType.Copper), 1, "dragon_copper", "MM p.83-84 (young copper dragon)",
                new[] { SpellNames.DANCING_LIGHTS, SpellNames.DAZE, SpellNames.DETECT_MAGIC, SpellNames.GHOST_SOUND },
                new[] { SpellNames.COMMAND, SpellNames.GREASE }),
            // The adult gold dragon (MM p.85-86), caster level 7; cleric spells as arcane (MM p.85).
            Innate(DragonSampleId(DragonType.Gold), 7, "dragon_gold", "MM p.85-86 (adult gold dragon)",
                new[] { SpellNames.ARCANE_MARK, SpellNames.DETECT_MAGIC, SpellNames.FLARE, SpellNames.LIGHT, SpellNames.MAGE_HAND, SpellNames.PRESTIDIGITATION, SpellNames.READ_MAGIC },
                new[] { SpellNames.CHARM_PERSON, SpellNames.MAGIC_MISSILE, SpellNames.PROTECTION_FROM_EVIL, SpellNames.SHIELD_OF_FAITH, SpellNames.TRUE_STRIKE },
                new[] { SpellNames.CURE_MODERATE_WOUNDS, SpellNames.FOG_CLOUD, SpellNames.RESIST_ENERGY },
                new[] { SpellNames.SEARING_LIGHT, SpellNames.SUGGESTION }),
            // The young adult silver dragon (MM p.87-88), caster level 5; cleric spells as arcane (MM p.87).
            Innate(DragonSampleId(DragonType.Silver), 5, "dragon_silver", "MM p.87-88 (young adult silver dragon)",
                new[] { SpellNames.DANCING_LIGHTS, SpellNames.DETECT_MAGIC, SpellNames.DETECT_POISON, SpellNames.MAGE_HAND, SpellNames.MENDING, SpellNames.PRESTIDIGITATION },
                new[] { SpellNames.CHILL_TOUCH, SpellNames.DIVINE_FAVOR, SpellNames.PROTECTION_FROM_EVIL, SpellNames.UNSEEN_SERVANT },
                new[] { SpellNames.CATS_GRACE, SpellNames.CURE_MODERATE_WOUNDS }),
        };
    }

    /// <summary>
    /// The innate samples' spells the game cannot give as printed: a spell not in SpellDatabase (DR4: the couatl's gaseous
    /// form, SPL-365); a sorcerer spell the MM prints at a level it does not have (the couatl's obscuring mist and wind wall,
    /// delegated RAW reading 2026-12-08: the spell lists set the level); or a
    /// cleric spell a dragon of that colour (MM p.73, p.76, p.81, p.83, p.85, p.87), the spirit naga (MM p.193) or the couatl
    /// (MM p.38) casts as an arcane spell that the
    /// game's sorcerer known list cannot hold (the CRE-313 workaround, not a RAW reading). Pinned by InnateCasterTests
    /// against SpellDatabase.
    /// </summary>
    public static readonly IReadOnlyList<NpcMissingSampleSpell> InnateMissing = new List<NpcMissingSampleSpell>
    {
        new NpcMissingSampleSpell(DragonPrefix + "blue", SpellNames.COMMAND, 1, "a cleric spell the blue dragon casts as arcane (MM p.73); not on the game's sorcerer list", "CRE-313"),
        new NpcMissingSampleSpell(DragonPrefix + "blue", SpellNames.SHIELD_OF_FAITH, 1, "a cleric spell the blue dragon casts as arcane (MM p.73); not on the game's sorcerer list", "CRE-313"),
        new NpcMissingSampleSpell(DragonPrefix + "blue", SpellNames.CURE_SERIOUS_WOUNDS, 3, "a cleric spell the blue dragon casts as arcane (MM p.73); not on the game's sorcerer list", "CRE-313"),
        new NpcMissingSampleSpell(DragonPrefix + "red", SpellNames.GUIDANCE, 0, "a cleric spell the red dragon casts as arcane (MM p.76); not on the game's sorcerer list", "CRE-313"),
        new NpcMissingSampleSpell(DragonPrefix + "red", SpellNames.DIVINE_FAVOR, 1, "a cleric spell the red dragon casts as arcane (MM p.76); not on the game's sorcerer list", "CRE-313"),
        new NpcMissingSampleSpell(DragonPrefix + "red", SpellNames.CURE_MODERATE_WOUNDS, 2, "a cleric spell the red dragon casts as arcane (MM p.76); not on the game's sorcerer list", "CRE-313"),
        new NpcMissingSampleSpell(DragonPrefix + "red", SpellNames.DEEPER_DARKNESS, 3, "a cleric spell the red dragon casts as arcane (MM p.76); not on the game's sorcerer list (in SpellDatabase since batch 16 step 8b)", "CRE-313"),
        new NpcMissingSampleSpell(DragonPrefix + "copper", SpellNames.COMMAND, 1, "a cleric spell the copper dragon casts as arcane (MM p.83); not on the game's sorcerer list", "CRE-313"),
        new NpcMissingSampleSpell(DragonPrefix + "gold", SpellNames.SHIELD_OF_FAITH, 1, "a cleric spell the gold dragon casts as arcane (MM p.85); not on the game's sorcerer list", "CRE-313"),
        new NpcMissingSampleSpell(DragonPrefix + "gold", SpellNames.CURE_MODERATE_WOUNDS, 2, "a cleric spell the gold dragon casts as arcane (MM p.85); not on the game's sorcerer list", "CRE-313"),
        new NpcMissingSampleSpell(DragonPrefix + "gold", SpellNames.SEARING_LIGHT, 3, "a cleric spell the gold dragon casts as arcane (MM p.85); not on the game's sorcerer list", "CRE-313"),
        new NpcMissingSampleSpell(DragonPrefix + "silver", SpellNames.DIVINE_FAVOR, 1, "a cleric spell the silver dragon casts as arcane (MM p.87); not on the game's sorcerer list", "CRE-313"),
        new NpcMissingSampleSpell(DragonPrefix + "silver", SpellNames.CURE_MODERATE_WOUNDS, 2, "a cleric spell the silver dragon casts as arcane (MM p.87); not on the game's sorcerer list", "CRE-313"),
        new NpcMissingSampleSpell(SpiritNagaId, SpellNames.CURE_MINOR_WOUNDS, 0, "a cleric spell the spirit naga casts as arcane (MM p.193); not on the game's sorcerer list", "CRE-313"),
        new NpcMissingSampleSpell(SpiritNagaId, SpellNames.CURE_LIGHT_WOUNDS, 1, "a cleric spell the spirit naga casts as arcane (MM p.193); not on the game's sorcerer list", "CRE-313"),
        new NpcMissingSampleSpell(SpiritNagaId, SpellNames.DIVINE_FAVOR, 1, "a cleric spell the spirit naga casts as arcane (MM p.193); not on the game's sorcerer list", "CRE-313"),
        new NpcMissingSampleSpell(SpiritNagaId, SpellNames.SHIELD_OF_FAITH, 1, "a cleric spell the spirit naga casts as arcane (MM p.193); not on the game's sorcerer list", "CRE-313"),
        new NpcMissingSampleSpell(CouatlId, SpellNames.CURE_MINOR_WOUNDS, 0, "a cleric spell the couatl casts as arcane (MM p.38); not on the game's sorcerer list", "CRE-313"),
        new NpcMissingSampleSpell(CouatlId, SpellNames.CURE_MODERATE_WOUNDS, 2, "a cleric spell the couatl casts as arcane (MM p.38); not on the game's sorcerer list", "CRE-313"),
        new NpcMissingSampleSpell(CouatlId, SpellNames.SILENCE, 2, "a cleric spell the couatl casts as arcane (MM p.38); not on the game's sorcerer list", "CRE-313"),
        new NpcMissingSampleSpell(CouatlId, SpellNames.FREEDOM_OF_MOVEMENT, 4, "a cleric spell the couatl casts as arcane (MM p.38); not on the game's sorcerer list", "CRE-313"),
        new NpcMissingSampleSpell(CouatlId, SpellNames.OBSCURING_MIST, 0, "printed at 0 level (MM p.38), a 1st-level spell on every list (PHB p.258)", "MM level"),
        new NpcMissingSampleSpell(CouatlId, SpellNames.WIND_WALL, 1, "printed at 1st level (MM p.38), a 3rd-level sorcerer and cleric and 2nd-level Air domain spell (PHB p.302)", "MM level"),
        new NpcMissingSampleSpell(CouatlId, MonsterSpellLikeData.GaseousForm, 3, "not in SpellDatabase (DR4)", "SPL-365"),
    };
}
