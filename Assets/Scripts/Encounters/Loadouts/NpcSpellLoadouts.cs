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
    };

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
    /// </summary>
    private static readonly Dictionary<string, string[]> RaceDomainOptions = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        { "troglodyte", new[] { "Evil", "Destruction", "Chaos", "Death" } },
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
}
