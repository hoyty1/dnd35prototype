#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;

namespace Tests.Character
{
/// <summary>
/// Batch 17 step 1 (CRE-480, CRE-338, CRE-308, CRE-292, CRE-357, CHR-019): senses as data. Every creature of the DMG
/// encounter tables and the summon lists against its MM line (<see cref="Rows"/>: what the creature senses with, the page,
/// and why it differs from its type's senses), the dragons, the devils, the templates, clones, races, items, dungeon
/// animals, summons and the see invisibility effect. No rule reads the new senses yet. The suite also prints the light
/// census of finding F23 (docs/designs/fair_sight_batch17.md): how many random encounters have an enemy that cannot see in
/// the dark. Needs Play mode (a scene GameManager, for the spawns).
/// </summary>
public static class CreatureSensesTests
{
    private static int _passed;
    private static int _failed;

    private static readonly Vector2Int SpawnPos = new Vector2Int(-46, -40);
    private const string DragonSenses = "darkvision 120, low-light 2/4, blindsense 60";

    /// <summary>
    /// id, page, the senses its MM entry gives (type traits included, MM p.305-317), and for a creature that differs from its
    /// type the reason (null: the type's senses). A page names the stat block; read 2026-12-23.
    /// </summary>
    private static readonly (string id, string page, string senses, string why)[] Rows =
    {
        ("dire_wolf", "MM p.65", "low-light 2/2, scent 30", "printed: scent 30"),
        ("tiger", "MM p.281", "low-light 2/2, scent 30", "printed: scent 30"),
        ("brown_bear", "MM p.269", "low-light 2/2, scent 30", "printed: scent 30"),
        ("dire_bear", "MM p.63", "low-light 2/2, scent 30", "printed: scent 30"),
        ("allip", "MM p.10", "darkvision 60", null),
        ("ape", "MM p.268", "low-light 2/2, scent 30", "printed: scent 30"),
        ("aboleth", "MM p.9", "darkvision 60", null),
        ("average_salamander", "MM p.219", "darkvision 60", null),
        ("annis", "MM p.143", "darkvision 60", null),
        ("arrowhawk_juvenile", "MM p.19", "darkvision 60", null),
        ("badger", "MM p.268", "low-light 2/2, scent 30", "printed: scent 30"),
        ("bat_swarm", "MM p.238", "low-light 2/2, blindsense 20, by hearing", "bats' echolocation"),
        ("bugbear", "MM p.29", "darkvision 60, scent 30", "printed: darkvision 60, scent 30"),
        ("giant_bee", "MM p.284", "darkvision 60", null),
        ("giant_bombardier_beetle", "MM p.284", "darkvision 60", null),
        ("black_bear", "MM p.269", "low-light 2/2, scent 30", "printed: scent 30"),
        ("bison", "MM p.270", "low-light 2/2, scent 30", "printed: scent 30"),
        ("boar", "MM p.270", "low-light 2/2, scent 30", "printed: scent 30"),
        ("babau", "MM p.40", "darkvision 60", null),
        ("barghest", "MM p.23", "darkvision 60, scent 30", "printed: scent 30"),
        ("basilisk", "MM p.24", "darkvision 60, low-light 2/2", null),
        ("bearded_devil", "MM p.52", "darkvision 60, sees in magical darkness", "see in darkness (Su)"),
        ("behir", "MM p.25", "darkvision 60, low-light 2/2, scent 30", "printed: scent 30"),
        ("black_pudding", "MM p.201", "sightless, blindsight 60", "printed: blindsight 60"),
        ("blue_slaad", "MM p.229", "darkvision 60", null),
        ("bodak", "MM p.28", "darkvision 60", null),
        ("bralani", "MM p.94", "darkvision 60, low-light 2/2", "eladrin subtype"),
        ("greater_barghest", "MM p.23", "darkvision 60, scent 30", "printed: scent 30"),
        ("cloaker", "MM p.36", "darkvision 60, waits by Hide", "it lies still and looks like a cloak"),
        ("cockatrice", "MM p.37", "darkvision 60, low-light 2/2", null),
        ("monstrous_centipede_medium", "MM p.286", "darkvision 60", null),
        ("monstrous_centipede_large", "MM p.286", "darkvision 60", null),
        ("monstrous_centipede_gargantuan", "MM p.286", "darkvision 60", null),
        ("crocodile", "MM p.271", "low-light 2/2", null),
        ("constrictor_snake", "MM p.279", "low-light 2/2, scent 30", "printed: scent 30"),
        ("carrion_crawler", "MM p.30", "darkvision 60, scent 30", "printed: scent 30"),
        ("celestial_lion", "MM p.31", "darkvision 60, low-light 2/2, scent 30", "printed: scent 30"),
        ("centipede_swarm", "MM p.238", "darkvision 60, tremorsense 30", "printed: tremorsense 30"),
        ("chain_devil", "MM p.53", "darkvision 60", null),
        ("chaos_beast", "MM p.33", "darkvision 60", null),
        ("choker", "MM p.34", "darkvision 60", null),
        ("chuul", "MM p.35", "darkvision 60", null),
        ("dog", "MM p.271", "low-light 2/2, scent 30", "printed: scent 30"),
        ("riding_dog", "MM p.272", "low-light 2/2, scent 30", "printed: scent 30"),
        ("dire_rat", "MM p.64", "low-light 2/2, scent 30", "printed: scent 30"),
        ("dire_bat", "MM p.63", "low-light 2/2, blindsense 40, by hearing", "echolocation"),
        ("dire_badger", "MM p.62", "low-light 2/2, scent 30", "printed: scent 30"),
        ("dire_weasel", "MM p.65", "low-light 2/2, scent 30", "printed: scent 30"),
        ("dretch", "MM p.42", "darkvision 60", null),
        ("dark_naga", "MM p.191", "darkvision 60", null),
        ("derro", "MM p.49", "darkvision 60", null),
        ("destrachan", "MM p.50", "sightless, blindsight 100, by hearing", "blind; it hears its way"),
        ("digester", "MM p.59", "darkvision 60, low-light 2/2, scent 30", "printed: scent 30"),
        ("displacer_beast", "MM p.66", "darkvision 60, low-light 2/2", null),
        ("djinni", "MM p.114", "darkvision 60", null),
        ("doppelganger", "MM p.67", "darkvision 60", null),
        ("drider", "MM p.89", "darkvision 60", null),
        ("drow", "MM p.103", "darkvision 120, light blind", "the race: in place of low-light vision"),
        ("duergar", "MM p.92", "darkvision 120, light sensitive", "the race"),
        ("dwarf_warrior", "MM p.91", "darkvision 60", "the race (PHB p.15)"),
        ("dire_boar", "MM p.63", "low-light 2/2, scent 30", "printed: scent 30"),
        ("darkmantle", "MM p.38", "darkvision 60, low-light 2/2, blindsight 90, by hearing, waits by Hide", "high sounds, so silence blinds it"),
        ("dire_ape", "MM p.62", "low-light 2/2, scent 30", "printed: scent 30"),
        ("dire_wolverine", "MM p.66", "low-light 2/2, scent 30", "printed: scent 30"),
        ("deinonychus", "MM p.60", "low-light 2/2, scent 30", "printed: scent 30"),
        ("eagle", "MM p.272", "low-light 2/2", null),
        ("giant_eagle", "MM p.93", "darkvision 60, low-light 2/2", null),
        ("small_air_elemental", "MM p.96", "darkvision 60", null),
        ("small_fire_elemental", "MM p.99", "darkvision 60", null),
        ("small_earth_elemental", "MM p.97", "darkvision 60", null),
        ("small_water_elemental", "MM p.100", "darkvision 60", null),
        ("medium_air_elemental", "MM p.96", "darkvision 60", null),
        ("medium_earth_elemental", "MM p.97", "darkvision 60", null),
        ("medium_fire_elemental", "MM p.99", "darkvision 60", null),
        ("medium_water_elemental", "MM p.100", "darkvision 60", null),
        ("efreeti", "MM p.115", "darkvision 60", null),
        ("elf_warrior", "MM p.103", "low-light 2/2", "the race (PHB p.16)"),
        ("erinyes", "MM p.54", "darkvision 60, true seeing, sees in magical darkness", "see in darkness and constant true seeing"),
        ("ethereal_filcher", "MM p.104", "darkvision 60", null),
        ("ethereal_marauder", "MM p.105", "darkvision 60, low-light 2/2", null),
        ("ettercap", "MM p.106", "darkvision 60, low-light 2/2", "printed: low-light 2/2"),
        ("ettin", "MM p.107", "low-light 2/2", null),
        ("giant_fire_beetle", "MM p.285", "darkvision 60", null),
        ("fiendish_dire_rat", "MM p.107", "darkvision 60, low-light 2/2, scent 30", "printed: scent 30"),
        ("flamebrother_salamander", "MM p.219", "darkvision 60", null),
        ("flesh_golem", "MM p.135", "darkvision 60, low-light 2/2", null),
        ("formian_taskmaster", "MM p.109", "darkvision 60", null),
        ("formian_worker", "MM p.110", "darkvision 60", null),
        ("gargoyle", "MM p.113", "darkvision 60, own Spot DC 20 when still", "freeze (Ex)"),
        ("gelatinous_cube", "MM p.202", "sightless, blindsight 60, own Spot DC 15, on the move", "transparent (Ex); it travels along the corridors"),
        ("gnoll", "MM p.130", "darkvision 60", "racial darkvision"),
        ("goblin", "MM p.133", "darkvision 60", "the goblins' racial darkvision"),
        ("giant_owl", "MM p.205", "darkvision 60, low-light 2/5", "five times a human in dim light"),
        ("giant_wasp", "MM p.285", "darkvision 60", null),
        ("giant_praying_mantis", "MM p.285", "darkvision 60", null),
        ("noble_djinni", "MM p.115", "darkvision 60", null),
        ("ghast", "MM p.119", "darkvision 60, smell 3", "an overwhelming stench"),
        ("ghoul", "MM p.119", "darkvision 60", null),
        ("giant_constrictor_snake", "MM p.280", "low-light 2/2, scent 30", "printed: scent 30"),
        ("giant_stag_beetle", "MM p.285", "darkvision 60", null),
        ("giant_worker_ant", "MM p.284", "darkvision 60, scent 30", "printed: scent 30"),
        ("gibbering_mouther", "MM p.126", "darkvision 60", null),
        ("gorgon", "MM p.137", "darkvision 60, low-light 2/2, scent 30", "printed: scent 30"),
        ("gray_ooze", "MM p.202", "sightless, blindsight 60, own Spot DC 15", "transparent (Ex)"),
        ("greater_shadow", "MM p.221", "darkvision 60", null),
        ("grick", "MM p.139", "darkvision 60, scent 30", "printed: scent 30"),
        ("grimlock", "MM p.140", "sightless, blindsight 40, scent 30", "eyeless; smell and hearing"),
        ("green_hag", "MM p.143", "darkvision 90", "printed: darkvision 90"),
        ("gauth", "MM p.26", "darkvision 60", null),
        ("ghost", "MM p.117", "darkvision 60", null),
        ("giant_crocodile", "MM p.271", "low-light 2/2", null),
        ("hawk", "MM p.273", "low-light 2/2", null),
        ("howler", "MM p.154", "darkvision 60", null),
        ("hell_hound", "MM p.152", "darkvision 60, scent 30", "printed: scent 30"),
        ("hippogriff", "MM p.152", "darkvision 60, low-light 2/2, scent 30", "printed: scent 30"),
        ("huge_monstrous_centipede", "MM p.286", "darkvision 60", null),
        ("halfling_warrior", "MM p.149", "none", null),
        ("harpy", "MM p.151", "darkvision 60", null),
        ("hellcat", "MM p.55", "darkvision 60, scent 30, hiding InvisibleInLight", "invisible in light (Ex), scent"),
        ("hellwasp_swarm", "MM p.238", "darkvision 60, low-light 2/2", null),
        ("hill_giant", "MM p.123", "low-light 2/2", null),
        ("hobgoblin", "MM p.153", "darkvision 60", "the hobgoblins' racial darkvision"),
        ("hound_archon", "MM p.17", "darkvision 60, low-light 2/2, scent 30", "archon subtype, scent"),
        ("hyena", "MM p.274", "low-light 2/2, scent 30", "printed: scent 30"),
        ("human_warrior", "PHB p.13", "none", null),
        ("hobgoblin_warrior", "MM p.153", "darkvision 60", "the hobgoblins' racial darkvision"),
        ("hydra_5head", "MM p.156", "darkvision 60, low-light 2/2, scent 30", "printed: scent 30"),
        ("hydra_7head", "MM p.156", "darkvision 60, low-light 2/2, scent 30", "printed: scent 30"),
        ("lantern_archon", "MM p.16", "darkvision 60, low-light 2/2", "archon subtype"),
        ("lemure", "MM p.57", "darkvision 60, sees in magical darkness", "see in darkness (Su)"),
        ("lion", "MM p.274", "low-light 2/2, scent 30", "printed: scent 30"),
        ("large_shark", "MM p.279", "low-light 2/2, scent 180", "keen scent; the blindsense is for water only"),
        ("large_viper", "MM p.280", "low-light 2/2, scent 30", "printed: scent 30"),
        ("lizardfolk", "MM p.169", "none", null),
        ("locust_swarm", "MM p.239", "darkvision 60", null),
        ("monkey", "MM p.276", "low-light 2/2", null),
        ("air_mephit", "MM p.181", "darkvision 60", null),
        ("dust_mephit", "MM p.181", "darkvision 60", null),
        ("earth_mephit", "MM p.182", "darkvision 60", null),
        ("fire_mephit", "MM p.182", "darkvision 60", null),
        ("ice_mephit", "MM p.182", "darkvision 60", null),
        ("magma_mephit", "MM p.183", "darkvision 60", null),
        ("ooze_mephit", "MM p.183", "darkvision 60", null),
        ("salt_mephit", "MM p.184", "darkvision 60", null),
        ("steam_mephit", "MM p.184", "darkvision 60", null),
        ("water_mephit", "MM p.185", "darkvision 60", null),
        ("monstrous_scorpion_small", "MM p.287", "darkvision 60, tremorsense 60", "printed: tremorsense 60"),
        ("monstrous_spider_small", "MM p.289", "darkvision 60, tremorsense 60", "printed: tremorsense 60"),
        ("manticore", "MM p.179", "darkvision 60, low-light 2/2, scent 30", "printed: scent 30"),
        ("medusa", "MM p.180", "darkvision 60", null),
        ("mimic", "MM p.186", "darkvision 60", null),
        ("mind_flayer", "MM p.187", "darkvision 60", null),
        ("minotaur", "MM p.188", "darkvision 60, scent 30", "printed: scent 30"),
        ("mohrg", "MM p.189", "darkvision 60", null),
        ("monitor_lizard", "MM p.275", "low-light 2/2", null),
        ("mummy", "MM p.190", "darkvision 60", null),
        ("human_monk_5", "PHB p.13", "none", null),
        ("ochre_jelly", "MM p.202", "sightless, blindsight 60", "printed: blindsight 60"),
        ("owl", "MM p.277", "low-light 2/2", null),
        ("octopus", "MM p.276", "low-light 2/2", null),
        ("ogre", "MM p.199", "darkvision 60, low-light 2/2", "printed: darkvision 60"),
        ("ogre_mage", "MM p.200", "darkvision 60, low-light 2/2", "printed: darkvision 60"),
        ("otyugh", "MM p.204", "darkvision 60, scent 30", "printed: scent 30"),
        ("owlbear", "MM p.206", "darkvision 60, low-light 2/2, scent 30", "printed: scent 30"),
        ("orc_warrior", "MM p.203", "darkvision 60, light sensitive", "racial; light sensitivity (Ex)"),
        ("rat_swarm", "MM p.239", "low-light 2/2, scent 30", "printed: scent 30"),
        ("raven", "MM p.278", "low-light 2/2", null),
        ("red_slaad", "MM p.228", "darkvision 60", null),
        ("rust_monster", "MM p.216", "darkvision 60, scent 30", "printed: scent 30"),
        ("shadow", "MM p.221", "darkvision 60", null),
        ("spider_swarm", "MM p.240", "darkvision 60, tremorsense 30", "printed: tremorsense 30"),
        ("stirge", "MM p.236", "darkvision 60, low-light 2/2", null),
        ("monstrous_scorpion_medium", "MM p.287", "darkvision 60, tremorsense 60", "printed: tremorsense 60"),
        ("monstrous_scorpion_large", "MM p.287", "darkvision 60, tremorsense 60", "printed: tremorsense 60"),
        ("monstrous_spider_medium", "MM p.289", "darkvision 60, tremorsense 60", "printed: tremorsense 60"),
        ("monstrous_spider_large", "MM p.289", "darkvision 60, tremorsense 60", "printed: tremorsense 60"),
        ("shadow_mastiff", "MM p.222", "darkvision 60, scent 30, hiding ShadowBlend", "shadow blend (Su), scent"),
        ("shocker_lizard", "MM p.225", "darkvision 60, low-light 2/2", null),
        ("shrieker", "MM p.112", "low-light 2/2", null),
        ("skum", "MM p.228", "darkvision 60", null),
        ("spectre", "MM p.232", "darkvision 60", null),
        ("stone_giant", "MM p.124", "darkvision 60, low-light 2/2", "printed: darkvision 60"),
        ("succubus", "MM p.47", "darkvision 60", null),
        ("svirfneblin", "MM p.132", "darkvision 120, low-light 2/2", "the race: both senses"),
        ("satyr", "MM p.219", "low-light 2/2", null),
        ("troglodyte", "MM p.246", "darkvision 90, smell 3", "the example of an overpowering smell (MM p.314)"),
        ("troll", "MM p.247", "darkvision 90, low-light 2/2, scent 30", "printed: darkvision 90, scent 30"),
        ("thoqqua", "MM p.242", "darkvision 60, tremorsense 60", "printed: tremorsense 60"),
        ("viper_tiny", "MM p.280", "low-light 2/2, scent 30", "printed: scent 30"),
        ("viper_small", "MM p.280", "low-light 2/2, scent 30", "printed: scent 30"),
        ("viper_medium", "MM p.280", "low-light 2/2, scent 30", "printed: scent 30"),
        ("viper_large", "MM p.280", "low-light 2/2, scent 30", "printed: scent 30"),
        ("viper_huge", "MM p.280", "low-light 2/2, scent 30", "printed: scent 30"),
        ("vampire_spawn", "MM p.253", "darkvision 60", null),
        ("vampire", "MM p.251", "darkvision 60", null),
        ("vargouille", "MM p.254", "darkvision 60", null),
        ("violet_fungus", "MM p.112", "low-light 2/2", null),
        ("wraith", "MM p.258", "darkvision 60", null),
        ("wolverine", "MM p.283", "low-light 2/2, scent 30", "printed: scent 30"),
        ("will_o_wisp", "MM p.255", "darkvision 60", null),
        ("worg", "MM p.256", "darkvision 60, low-light 2/2, scent 30", "printed: scent 30"),
        ("wight", "MM p.255", "darkvision 60", null),
        ("yeth_hound", "MM p.260", "darkvision 60, scent 30", "printed: scent 30"),
        ("yuan_ti_abomination", "MM p.264", "darkvision 60, scent 30", "printed: scent 30"),
        ("yuan_ti_halfblood", "MM p.264", "darkvision 60, scent 30", "printed: scent 30"),
        ("yuan_ti_pureblood", "MM p.263", "darkvision 60", null),
        ("skeleton_human_warrior", "MM p.226", "darkvision 60", null),
        ("skeleton_owlbear", "MM p.226", "darkvision 60", null),
        ("skeleton_advanced_megaraptor", "MM p.226", "darkvision 60", null),
        ("zombie_human_commoner", "MM p.266", "darkvision 60", null),
        ("zombie_troglodyte", "MM p.266", "darkvision 60", null),
        ("zombie_minotaur", "MM p.266", "darkvision 60", null),
        ("werewolf", "MM p.175", "low-light 2/2, scent 30", "printed: low-light 2/2, scent 30"),
        ("wererat", "MM p.173", "low-light 2/2, scent 30", "printed: low-light 2/2, scent 30"),
        ("wereboar", "MM p.172", "low-light 2/2, scent 30", "printed: low-light 2/2, scent 30"),
        ("weretiger", "MM p.174", "low-light 2/2, scent 30", "printed: low-light 2/2, scent 30"),
        ("werebear", "MM p.171", "low-light 2/2, scent 30", "printed: low-light 2/2, scent 30"),
        ("imp", "MM p.56", "darkvision 60", null),
        ("invisible_stalker", "MM p.161", "darkvision 60, hiding Invisible, purge-proof", "natural invisibility (Su)"),
        ("janni", "MM p.116", "darkvision 60", null),
        ("krenshar", "MM p.163", "darkvision 60, low-light 2/2, scent 30", "printed: scent 30"),
        ("kobold_warrior", "MM p.161", "darkvision 60, light sensitive", "racial; light sensitivity (Ex)"),
        ("phantom_fungus", "MM p.207", "low-light 2/2, hiding Invisible, purge-proof", "greater invisibility (Su)"),
        ("phase_spider", "MM p.207", "darkvision 60, low-light 2/2", null),
        ("phasm", "MM p.208", "darkvision 60, tremorsense 60, scent 30", "printed: tremorsense 60, scent 30"),
        ("quasit", "MM p.46", "darkvision 60", null),
        ("umber_hulk", "MM p.249", "darkvision 60, tremorsense 60", "printed: tremorsense 60"),
        ("unicorn", "MM p.250", "darkvision 60, low-light 2/2, scent 30", "printed: scent 30"),
        ("average_xorn", "MM p.261", "darkvision 60, tremorsense 60", "printed: tremorsense 60"),
        ("minor_xorn", "MM p.261", "darkvision 60, tremorsense 60", "printed: tremorsense 60"),
        ("xill", "MM p.259", "darkvision 60", null),
        ("wolf", "MM p.283", "low-light 2/2, scent 30", "printed: scent 30"),
    };

    private static readonly (string type, string senses)[] Types =
    {
        ("Aberration", "darkvision 60"),                        // MM p.305
        ("Animal", "low-light 2/2"),                            // MM p.306
        ("Construct", "darkvision 60, low-light 2/2"),          // MM p.307
        ("Dragon", "darkvision 60, low-light 2/2"),             // MM p.308
        ("Elemental", "darkvision 60"),                         // MM p.308
        ("Fey", "low-light 2/2"),                               // MM p.309
        ("Giant", "low-light 2/2"),                             // MM p.310
        ("Humanoid", "none"),                                   // MM p.310
        ("Magical Beast", "darkvision 60, low-light 2/2"),      // MM p.311
        ("MagicalBeast", "darkvision 60, low-light 2/2"),       // the other spelling in the data
        ("Monstrous Humanoid", "darkvision 60"),                // MM p.311
        ("Ooze", "sightless"),                                  // MM p.313
        ("Outsider", "darkvision 60"),                          // MM p.313
        ("Plant", "low-light 2/2"),                             // MM p.313
        ("Undead", "darkvision 60"),                            // MM p.317
        ("Vermin", "darkvision 60"),                            // MM p.317
        ("no such type", "none"),
        (null, "none"),
    };

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== CreatureSensesTests (batch 17 step 1) ======");
        TestHelpers.EnsureCoreDatabasesInitialized();
        NPCDatabase.Init();

        foreach ((string type, string senses) in Types)
            Equal(SenseRules.TypeDefault(type).ToString(), senses, "Type default of " + (type ?? "no type"));
        TestEveryCreatureAgainstItsLine();
        TestEveryInScopeIdHasARow();
        TestDragons();
        TestDevils();
        TestMerge();
        TestTemplates();
        TestClones();
        TestDungeonAnimals();
        TestSummonOptions();
        PrintLightCensus();
        if (GameManager.Instance != null)
        {
            TestSpawnAndSlotReuse();
            TestWildShape();
            TestSummonedRat();
        }
        else
            Assert(false, "The spawn checks need a scene GameManager (Play mode)");
        TestRacesItemsAndSpells();

        Debug.Log($"====== CreatureSensesTests Results: {_passed} passed, {_failed} failed ======");
    }

    private static bool Assert(bool condition, string name, string detail = "")
    {
        if (condition)
        {
            _passed++;
            Debug.Log("  PASS: " + name);
        }
        else
        {
            _failed++;
            Debug.LogError("  FAIL: " + name + (string.IsNullOrEmpty(detail) ? "" : " - " + detail));
        }
        return condition;
    }

    private static void Equal(string got, string expected, string name)
        => Assert(got == expected, name + ": " + expected, "got " + got);

    private static string Senses(NPCDefinition def) => SenseRules.OfDefinition(def).ToString();

    // ── Data ──────────────────────────────────────────────────────────────

    private static void TestEveryCreatureAgainstItsLine()
    {
        foreach ((string id, string page, string senses, string why) in Rows)
        {
            NPCDefinition def = NPCDatabase.Get(id);
            if (!Assert(def != null, id + " is registered"))
                continue;
            Equal(Senses(def), senses, id + " (" + page + ")");
            bool differs = senses != SenseRules.TypeDefault(def.CreatureType).ToString();
            Assert(differs == (why != null), id + (differs ? " differs from its type for a stated reason" : " has its type's senses and needs no reason"), why ?? "no reason");
        }
        Assert(Rows.Select(r => r.id).Distinct().Count() == Rows.Length, "Each creature has one row");

        var unknown = MonsterSenseData.Entries.Where(e => !NPCDatabase.Contains(e.NpcId)).Select(e => e.NpcId).ToList();
        Assert(unknown.Count == 0, "Every MonsterSenseData line belongs to a registered creature", string.Join(", ", unknown));
        var idle = MonsterSenseData.Entries.Where(e => e.Senses.ToString() == "none" || !e.Source.StartsWith("MM p.", StringComparison.Ordinal)).Select(e => e.NpcId).ToList();
        Assert(idle.Count == 0, "Every MonsterSenseData line says something and cites its page", string.Join(", ", idle));
    }

    private static void TestEveryInScopeIdHasARow()
    {
        var ids = new SortedSet<string>(StringComparer.Ordinal);
        if (!DungeonEncounterTableManager.IsLoaded)
            DungeonEncounterTableManager.LoadTables();
        for (int level = 1; level <= 8; level++)
            foreach (DungeonEncounterTableEntry row in DungeonEncounterTableManager.GetTable(level).Entries)
                if (!row.IsCascade)
                    foreach (EncounterCreatureEntry c in row.Creatures)
                    {
                        if (c.MixedKindSets != null)
                            ids.UnionWith(c.MixedKindSets.SelectMany(set => set));
                        else if (!string.IsNullOrEmpty(c.BaseCreatureId))
                            ids.Add(c.BaseCreatureId);
                    }
        foreach (SummonMonsterOption option in SummonOptions())
            ids.Add(option.NpcDefinitionId);
        var rows = new HashSet<string>(Rows.Select(r => r.id), StringComparer.Ordinal);
        var missing = ids.Where(id => NPCDatabase.Contains(id) && !rows.Contains(id) && !id.StartsWith("dragon_", StringComparison.Ordinal)).ToList();
        Assert(missing.Count == 0, "Every creature of the DMG tables and the summon lists has a row (the dragons have their own check)", string.Join(", ", missing));
        Assert(ids.Count >= 195, "The coverage check reaches the in-scope set", ids.Count + " ids");
    }

    private static List<SummonMonsterOption> SummonOptions()
    {
        var options = new List<SummonMonsterOption>();
        foreach (string field in new[] { "OptionsByLevel", "NaturesAllyOptionsByLevel" })
        {
            var fi = typeof(SummonMonsterLists).GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            if (Assert(fi?.GetValue(null) is Dictionary<int, List<SummonMonsterOption>>, "SummonMonsterLists." + field + " is readable"))
                options.AddRange(((Dictionary<int, List<SummonMonsterOption>>)fi.GetValue(null)).Values.Where(l => l != null).SelectMany(l => l).Where(o => o != null && !string.IsNullOrEmpty(o.NpcDefinitionId)));
        }
        return options;
    }

    private static void TestDragons()
    {
        int count = 0;
        var wrong = new List<string>();
        foreach (DragonType type in DragonData.AllTypes())
            foreach (DragonAgeCategory age in DragonData.AllAges())
            {
                NPCDefinition def = NPCDatabase.Get(DragonData.GetNPCId(type, age));
                if (def == null)
                    continue;
                count++;
                if (Senses(def) != DragonSenses)
                    wrong.Add(def.Id + " " + Senses(def));
            }
        Assert(count == 60, "The sixty true dragons are registered", count.ToString());
        Assert(wrong.Count == 0, "Each true dragon: " + DragonSenses + " (MM p.68-69)", string.Join("; ", wrong));
        Equal(Senses(NPCDatabase.Get("wyvern")), "darkvision 60, low-light 2/2, scent 30", "The wyvern is a dragon by type only (MM p.259)");
    }

    private static void TestDevils()
    {
        var seeing = NPCDatabase.AllNPCs.Where(d => SenseRules.OfDefinition(d).SeesInMagicalDarkness).Select(d => d.Id).OrderBy(id => id, StringComparer.Ordinal).ToList();
        Equal(string.Join(",", seeing), "bearded_devil,erinyes,lemure", "Only these see in magical darkness (MM p.52, p.54, p.57)");
        NPCDefinition chain = NPCDatabase.Get("chain_devil");
        Assert(chain.CreatureTags.Contains("Baatezu") && !SenseRules.OfDefinition(chain).SeesInMagicalDarkness,
            "The chain devil does not, although it carries the Baatezu tag (MM p.53; CRE-174)");
        Assert(!chain.SpecialAbilities.Any(a => a.StartsWith("See in Darkness", StringComparison.Ordinal))
               && NPCDatabase.Get("lemure").SpecialAbilities.Any(a => a.StartsWith("See in Darkness", StringComparison.Ordinal)),
            "Their text says the same");
        var constant = NPCDatabase.AllNPCs.Where(d => SenseRules.OfDefinition(d).TrueSeeing).Select(d => d.Id).ToList();
        Equal(string.Join(",", constant), "erinyes", "Only this one has constant true seeing (MM p.54)");
        var hiding = NPCDatabase.AllNPCs.Where(d => SenseRules.OfDefinition(d).Hiding != NaturalHiding.None).Select(d => d.Id).OrderBy(id => id, StringComparer.Ordinal).ToList();
        Equal(string.Join(",", hiding), "hellcat,invisible_stalker,phantom_fungus,shadow_mastiff", "Only these hide by nature (R18)");
    }

    private static void TestMerge()
    {
        var merged = new CreatureSenses { DarkvisionFeet = 60, ScentFeet = 30, OwnSpotDc = 20, OwnSpotDcOnlyWhenStill = true }
            .Merge(new CreatureSenses { DarkvisionFeet = 120, SmellStrength = 2, OwnSpotDc = 15 }.WithLowLight()).Merge(null);
        Equal(merged.ToString(), "darkvision 120, low-light 2/2, scent 30, smell 2, own Spot DC 20 when still", "A merge takes the best of each sense and adds none up");
        NPCDefinition grimlock = NPCDatabase.Get("grimlock");
        Assert(grimlock.CreatureTags.Contains(MirrorImageRules.SightlessTag) && !grimlock.Senses.Sightless && SenseRules.TypeAndEntry(grimlock).Sightless,
            "A sightless entry says so once, by its tag");
        int before = grimlock.Senses.BlindsightFeet;
        MonsterSenseData.ApplyTo(grimlock);
        Assert(grimlock.Senses.BlindsightFeet == before, "Applying a line twice changes nothing");
    }

    // ── Templates, clones ─────────────────────────────────────────────────

    private static NPCDefinition WithTemplate(string baseId, string templateId)
    {
        NPCDefinition def = NPCDatabase.Get(baseId).Clone();
        def.AppliedTemplateIds = new List<string> { templateId };
        return CreatureTemplateRegistry.ApplyTemplatesClone(def);
    }

    private static void TestTemplates()
    {
        // Through the registry, so through each template's CopyDefinitionFields (CRE-023).
        Equal(Senses(WithTemplate("wolf", "skeleton")), "darkvision 60", "A wolf's skeleton keeps neither scent nor low-light vision (MM p.225)");
        Equal(Senses(WithTemplate("troglodyte", "zombie")), "darkvision 60", "A troglodyte's zombie keeps neither its 90 ft nor its smell (MM p.266)");
        Equal(Senses(WithTemplate("orc_warrior", "skeleton")), "darkvision 60", "An orc's skeleton is not sensitive to light");
        Equal(Senses(WithTemplate("dog", "celestial")), "darkvision 60, low-light 2/2, scent 30", "A celestial dog adds darkvision (MM p.31)");
        Equal(Senses(WithTemplate("monstrous_spider_small", "fiendish")), "darkvision 60, low-light 2/2, tremorsense 60",
            "A fiendish spider keeps its tremorsense and gains a magical beast's low-light vision (MM p.108, p.311)");
        Equal(Senses(WithTemplate("troll", "fiendish")), "darkvision 90, low-light 2/2, scent 30", "A fiendish troll keeps its longer darkvision");
        Equal(Senses(NPCDatabase.Get("dog")), "low-light 2/2, scent 30", "The base entry is unchanged");

        ICreatureTemplate were = CreatureTemplateRegistry.ResolveTemplates(new NPCDefinition { AppliedTemplateIds = new List<string> { "werewolf" } }).FirstOrDefault();
        if (Assert(were != null, "The werewolf template is registered"))
        {
            NPCDefinition orc = NPCDatabase.Get("orc_warrior").Clone();
            were.ApplyToDefinition(orc);
            Equal(Senses(orc), "darkvision 60, low-light 2/2, scent 30, light sensitive", "An orc werewolf adds low-light vision and scent to its own senses (MM p.176)");
        }
    }

    private static void TestClones()
    {
        NPCDefinition erinyes = NPCDatabase.Get("erinyes");
        NPCDefinition clone = erinyes.Clone();
        Equal(Senses(clone), Senses(erinyes), "A clone has the same senses");
        clone.Senses.DarkvisionFeet = 5;
        clone.HasScent = true;
        Assert(!ReferenceEquals(clone.Senses, erinyes.Senses) && erinyes.Senses.DarkvisionFeet == 0 && !erinyes.HasScent, "And its own record (CRE-023)");
        clone.HasScent = false;
        Assert(clone.Senses.ScentFeet == 0 && !clone.HasScent, "HasScent reads and writes the record");
        Assert(NPCDatabase.Get("large_shark").HasScent && NPCDatabase.Get("large_shark").Senses.ScentFeet == 180, "A keen scent is a scent");
    }

    // ── Dungeon animals and summons ───────────────────────────────────────

    private static void TestDungeonAnimals()
    {
        DungeonEncounterSpawner.SpawnResult rats = DungeonEncounterSpawner.PrepareCreature("dire_rat", 2);
        DungeonEncounterSpawner.SpawnResult goblins = DungeonEncounterSpawner.PrepareCreature("troglodyte");
        DungeonEncounterSpawner.SpawnResult row = null;
        try
        {
            Assert(rats.Definitions.Count == 2 && rats.Definitions.All(d => Senses(d) == "darkvision 60, low-light 2/2, scent 30"),
                "A dungeon rat has darkvision 60 ft (DMG p.76; DR36, CRE-338)", string.Join("; ", rats.Definitions.Select(Senses)));
            Equal(Senses(NPCDatabase.Get("dire_rat")), "low-light 2/2, scent 30", "The rat's entry does not (MM p.64)");
            Equal(Senses(goblins.Definitions[0]), Senses(NPCDatabase.Get("troglodyte")), "Only animals gain it");

            DungeonEncounterTableEntry druid = null;
            for (int level = 1; level <= 8 && druid == null; level++)
                druid = DungeonEncounterTableManager.GetTable(level).Entries.FirstOrDefault(e => !e.IsCascade && e.Creatures.Any(c => c.CompanionOfEntry >= 0));
            if (!Assert(druid != null, "A table row has a companion (the lizardfolk druid's crocodile)"))
                return;
            row = DungeonEncounterSpawner.PrepareEncounter(druid.ToEncounterDefinition());
            NPCDefinition companion = row.Definitions.FirstOrDefault(d => d.CompanionOfNpc);
            Assert(companion != null && companion.CreatureType == "Animal" && Senses(companion) == "low-light 2/2",
                "An encounter row's companion keeps the MM's senses", companion == null ? "no companion" : companion.Name + " " + Senses(companion));
        }
        finally
        {
            DungeonEncounterSpawner.CleanupSpawnEntries(rats);
            DungeonEncounterSpawner.CleanupSpawnEntries(goblins);
            if (row != null)
                DungeonEncounterSpawner.CleanupSpawnEntries(row);
        }
    }

    private static void TestSummonOptions()
    {
        // BaseCreatureId, set for summons since step 1, is read by the gaze and stench rules only: no option has either.
        var bearers = SummonOptions().Select(o => NPCDatabase.Get(o.NpcDefinitionId))
            .Where(d => d != null && (d.Stench != null || (d.AuraAbility != null && d.AuraAbility.IsGaze))).Select(d => d.Id).Distinct().ToList();
        Assert(bearers.Count == 0, "No summon option has a gaze or a stench", string.Join(", ", bearers));
    }

    private static void TestSummonedRat()
    {
        GameManager gm = GameManager.Instance;
        CharacterController caster = null, summon = null;
        try
        {
            caster = TestHelpers.CreateCharacter("Senses Caster", "Druid", gridPosition: SpawnPos);
            caster.ConfigureTeamControl(CharacterTeam.Player, false);
            summon = gm.Harness_SpawnSummonedCreature(caster, SpawnPos + new Vector2Int(2, 0),
                new SummonMonsterOption { DisplayName = "Dire Rat", NpcDefinitionId = "dire_rat", SummonedCreatureAlignment = Alignment.TrueNeutral });
            if (!Assert(summon != null && summon.Stats != null, "The game's summon spawn brings a dire rat"))
                return;
            Equal(SenseRules.Of(summon).ToString(), "low-light 2/2, scent 30", "A summoned rat keeps the MM's senses (CRE-338)");
            Equal(summon.Stats.BaseCreatureId, "dire_rat", "A summoned creature knows its own kind");
            Equal(summon.Stats.SourceNpcDefinitionId, "summon_runtime_dire_rat", "And keeps its runtime id");
        }
        finally
        {
            if (summon != null)
            {
                gm.Harness_DespawnSummon(summon);
                TestHelpers.DestroyCharacters(summon);
            }
            TestHelpers.DestroyCharacters(caster);
        }
    }

    private static void TestSpawnAndSlotReuse()
    {
        CharacterController cc = new GameObject("CreatureSensesTest_Slot").AddComponent<CharacterController>();
        try
        {
            foreach (string id in new[] { "erinyes", "dwarf_warrior", "drow", "svirfneblin", "gelatinous_cube", "human_warrior", "goblin" })
            {
                NPCDefinition def = NPCDatabase.Get(id);
                GameManager.Instance.InitializeNPCFromDefinition(cc, def, SpawnPos, null, null);
                Equal(SenseRules.Of(cc).ToString(), Senses(def), "Spawned in the same slot, " + id);
                if (id == "drow")
                    Assert(cc.Stats.HasDarkvision && cc.Stats.DarkvisionRange == 120 && !cc.Stats.HasScent, "CharacterStats' darkvision and scent read the record");
                if (id == "goblin")
                {
                    cc.Stats.Senses.DarkvisionFeet = 5;
                    Equal(Senses(def), "darkvision 60", "A creature has its own record, not the entry's");
                }
            }
            // A new type gives no senses (PHB p.197): the record is not derived from the live type.
            GameManager.Instance.InitializeNPCFromDefinition(cc, NPCDatabase.Get("human_warrior"), SpawnPos, null, null);
            cc.Stats.CreatureType = "Animal";
            Equal(SenseRules.Of(cc).ToString(), "none", "A creature in an animal's shape");
        }
        finally
        {
            TestHelpers.DestroyCharacters(cc);
        }
    }

    /// <summary>A wild shape takes the druid's own extraordinary senses, from a race and from an entry alike (PHB p.197).</summary>
    private static void TestWildShape()
    {
        CheckShape("A half-orc druid", RaceDatabase.GetRace("Half-Orc"), null, "darkvision 60", "none");
        // What a spawn stores for an entry without a race (InitializeNPCFromDefinition).
        CheckShape("A goblin druid", null, SenseRules.TypeAndEntry(NPCDatabase.Get("goblin")), "darkvision 60", "none");
        CheckShape("A gnoll with scent", null, SenseRules.TypeAndEntry(NPCDatabase.Get("gnoll")).Merge(new CreatureSenses { ScentFeet = 30 }), "darkvision 60, scent 30", "none");
        CheckShape("A druid with supernatural senses", null, new CreatureSenses { DarkvisionFeet = 60, TrueSeeing = true, SeesInMagicalDarkness = true },
            "darkvision 60, true seeing, sees in magical darkness", "true seeing, sees in magical darkness");
        Equal(NPCDatabase.Get("hellcat").Senses.SupernaturalPart().ToString(), "none", "The hellcat's invisibility in light is extraordinary (MM p.55)");
        Equal(NPCDatabase.Get("invisible_stalker").Senses.SupernaturalPart().ToString(), "hiding Invisible, purge-proof", "The stalker's is supernatural (MM p.161)");
    }

    private static void CheckShape(string who, RaceData race, CreatureSenses entry, string own, string shaped)
    {
        CharacterController druid = TestHelpers.CreateCharacter("Senses Druid", "Druid", 5, gridPosition: SpawnPos);
        try
        {
            CharacterStats s = druid.Stats;
            s.Race = race;
            if (entry != null)
                s.Senses = entry;
            Equal(SenseRules.Of(druid).ToString(), own, who + " in its own form");
            WildShapeResult result = WildShapeRules.Assume(druid, "wolf_pack_hunter");
            if (!Assert(result.Performed, who + " takes a wolf's form", result.Refusal))
                return;
            Equal(SenseRules.Of(druid).ToString(), shaped, who + " in a wolf's form");
            Assert(s.HasDarkvision == shaped.Contains("darkvision ") && s.HasScent == shaped.Contains("scent"), who + ": its statistics say the same");
            WildShapeRules.EndWithoutAction(druid, slain: false);
            Equal(SenseRules.Of(druid).ToString(), own, who + " back in its own form");
        }
        finally
        {
            TestHelpers.DestroyCharacters(druid);
        }
    }

    // ── Races, items, spells ──────────────────────────────────────────────

    private static void TestRacesItemsAndSpells()
    {
        foreach ((string race, string senses) in new[]
                 {
                     ("Human", "none"), ("Halfling", "none"), ("Dwarf", "darkvision 60"), ("Half-Orc", "darkvision 60"),
                     ("Elf", "low-light 2/2"), ("Gnome", "low-light 2/2"), ("Half-Elf", "low-light 2/2"), // PHB p.13-20
                     ("Drow", "darkvision 120, light blind"), ("Duergar", "darkvision 120, light sensitive"),
                     ("Svirfneblin", "darkvision 120, low-light 2/2"), // MM p.92, p.103, p.132
                 })
        {
            RaceData data = RaceDatabase.GetRace(race);
            Equal(data != null ? data.Senses.ToString() : "no race", senses, "Race " + race);
        }
        Assert(!ReferenceEquals(RaceDatabase.GetRace("Gnome").Senses, RaceDatabase.GetRace("Svirfneblin").Senses) && RaceDatabase.GetRace("Dwarf").DarkvisionRange == 60,
            "A subrace has its own record");

        CharacterController hero = null;
        try
        {
            hero = TestHelpers.CreateCharacter("Senses Hero", gridPosition: SpawnPos);
            var inv = hero.GetInventoryData();
            CharacterStats s = hero.Stats;
            Equal(SenseRules.Of(hero).ToString(), "none", "A human player character");
            Assert(inv.DirectEquip(WondrousItemFactory.CreateGogglesOfNight(), EquipSlot.FaceEyes), "Goggles of night go on");
            Equal(SenseRules.Of(hero).ToString(), "darkvision 60", "With goggles of night (DMG p.258)");
            Assert(inv.DirectEquip(WondrousItemFactory.CreateRobeOfEyes(), EquipSlot.Torso), "A robe of eyes goes on");
            Equal(SenseRules.Of(hero).ToString(), "darkvision 120, sees invisible 120", "With a robe of eyes as well: the better, not the sum (DMG p.265)");
            s.Race = RaceDatabase.GetRace("Elf");
            Equal(SenseRules.Of(hero).ToString(), "darkvision 120, low-light 2/2, sees invisible 120", "On an elf");
            hero.ApplySeeInvisibilityEffect(10, hero);
            Assert(SenseRules.Of(hero).SeeInvisibleFeet == int.MaxValue && SenseRules.Of(s).SeeInvisibleFeet == 120, "See Invisibility has no such limit, and is the creature's, not its statistics'");
            hero.ClearSeeInvisibilityEffect();
            Assert(!SenseRules.Of(hero).TrueSeeing, "No true seeing without the spell");
            StatusEffectManager effects = hero.StatusEffectManager ?? hero.gameObject.AddComponent<StatusEffectManager>();
            effects.Init(s);
            effects.AddEffect(SpellDatabase.GetSpell(SpellNames.TRUE_SEEING).Clone(), "Senses Hero", 9);
            Assert(SenseRules.Of(hero).TrueSeeing && !SenseRules.Of(s).TrueSeeing, "True Seeing gives what the erinyes has always (PHB p.296, MM p.54)");
            effects.RemoveEffectsBySpellId(SpellNames.TRUE_SEEING);
            Assert(!SenseRules.Of(hero).TrueSeeing, "And ends with the spell");
            s.Senses.Sightless = true;
            Assert(SenseRules.Of(hero).DarkvisionFeet == 0 && !SenseRules.Of(hero).HasLowLightVision, "No item gives sight to a creature without eyes");
            s.Senses.Sightless = false;
            inv.Unequip(EquipSlot.FaceEyes);
            inv.Unequip(EquipSlot.Torso);
            Equal(SenseRules.Of(hero).ToString(), "low-light 2/2", "The items' senses end with them");
#pragma warning disable CS0618 // no ItemID for this item; the string overload is the clone under test
            Assert(ItemDatabase.CloneItem(WondrousItemFactory.CreateRobeOfEyes().Id)?.WondrousSeeInvisibleRange == 120, "A cloned robe keeps its range (ItemDatabase.CloneItem)");
#pragma warning restore CS0618
        }
        finally
        {
            TestHelpers.DestroyCharacters(hero);
        }
    }

    // ── The light census (F23) ────────────────────────────────────────────

    private static bool BlindInTheDark(CreatureSenses s) => s.DarkvisionFeet == 0 && s.BlindsightFeet == 0;

    /// <summary>
    /// The share of random encounters with at least one enemy that cannot see in the dark, per dungeon level, weighted by the
    /// d% roll. Twice: with the senses in play, and as the MM entries stand (F23's way, dungeon animals without darkvision).
    /// </summary>
    private static void PrintLightCensus()
    {
        var inPlay = new List<string>();
        var byBook = new List<string>();
        float sumInPlay = 0f, sumByBook = 0f;
        var causes = new SortedDictionary<string, int>(StringComparer.Ordinal);
        for (int level = 1; level <= 8; level++)
        {
            int total = 0, dark = 0, darkByBook = 0;
            foreach (DungeonEncounterTableEntry row in DungeonEncounterTableManager.GetTable(level).Entries)
            {
                if (row.IsCascade)
                    continue;
                DungeonEncounterSpawner.SpawnResult spawn = DungeonEncounterSpawner.PrepareEncounter(row.ToEncounterDefinition());
                try
                {
                    if (spawn.Count == 0)
                        continue;
                    int weight = row.MaxRoll - row.MinRoll + 1;
                    total += weight;
                    List<string> blind = spawn.Definitions.Where(d => BlindInTheDark(SenseRules.OfDefinition(d))).Select(d => d.BaseCreatureId).Distinct().ToList();
                    if (blind.Count > 0)
                        dark += weight;
                    foreach (string id in blind)
                        causes[id] = (causes.TryGetValue(id, out int n) ? n : 0) + weight;
                    if (spawn.Definitions.Any(d => BlindInTheDark(SenseRules.OfDefinition(d)) || BlindInTheDark(SenseRules.OfDefinition(NPCDatabase.Get(d.BaseCreatureId)))))
                        darkByBook += weight;
                }
                finally
                {
                    DungeonEncounterSpawner.CleanupSpawnEntries(spawn);
                }
            }
            float share = 100f * dark / Mathf.Max(1, total), book = 100f * darkByBook / Mathf.Max(1, total);
            sumInPlay += share;
            sumByBook += book;
            inPlay.Add(Mathf.RoundToInt(share).ToString());
            byBook.Add(Mathf.RoundToInt(book).ToString());
        }
        string text = "with an enemy that cannot see in the dark, dungeon levels 1-8: " + string.Join(", ", inPlay) + " % (average " + (sumInPlay / 8f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                      + " %); without the dungeon animals' darkvision: " + string.Join(", ", byBook) + " % (average " + (sumByBook / 8f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " %)";
        Debug.Log("  LIGHT CENSUS: random encounters " + text);
        Debug.Log("  LIGHT CENSUS causes (creature, d% points over the eight tables): " + string.Join(", ", causes.OrderByDescending(c => c.Value).Select(c => c.Key + " " + c.Value)));
        Assert(sumInPlay <= sumByBook, "Darkvision for dungeon animals never raises the census", text);
        Assert(sumInPlay / 8f <= 16f, "The census stays at or under F23's 16 %, the ground of the owner's answer Q1", text);
    }
}
}
#endif
