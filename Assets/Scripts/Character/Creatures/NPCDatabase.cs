using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Data-driven NPC type definitions for the D&D 3.5 hex RPG prototype.
/// Each NPCDefinition describes a complete NPC template including stats,
/// equipment, creature tags, AI behavior preference, and visual appearance.
/// 
/// Enemy types are balanced for encounters against level 3 PCs.
/// </summary>
public static partial class NPCDatabase
{
    private static Dictionary<string, NPCDefinition> _npcs = new Dictionary<string, NPCDefinition>();
    private static bool _initialized = false;

    public static void Init()
    {
        if (_initialized) return;
        _initialized = true;
        _npcs.Clear();

        // Register all non-Monster Manual creatures first.
        RegisterCustomCreatures();

        // Register Monster Manual creatures from alphabetical files.
        RegisterCreatures_A();
        RegisterCreatures_B();
        RegisterCreatures_C();
        RegisterCreatures_D();
        RegisterCreatures_E();
        RegisterCreatures_F();
        RegisterCreatures_G();
        RegisterCreatures_H();
        RegisterCreatures_L();
        RegisterCreatures_M();
        RegisterCreatures_O();
        RegisterCreatures_R();
        RegisterCreatures_S();
        RegisterCreatures_T();
        RegisterCreatures_V();
        RegisterCreatures_W();
        RegisterCreatures_Y();
        RegisterCreatures_Dragons();
        RegisterCreatures_Skeletons();
        RegisterCreatures_Zombies();
        RegisterCreatures_Lycanthropes();
        RegisterCreatures_I();
        RegisterCreatures_J();
        RegisterCreatures_K();
        RegisterCreatures_P();
        RegisterCreatures_Q();
        RegisterCreatures_U();
        RegisterCreatures_X();
        RegisterCreatures_N();

        // Register summon compatibility aliases (map legacy IDs to existing creature entries).
        RegisterSummonCreatureAliases();

        // The batch 14 personality test creatures, last so every earlier entry keeps its enumeration order.
        RegisterPersonalityTestCreatures();

        // A creature without a CR counts by its level in the XP award and the treasure's Encounter Level (CRE-035).
        var unrated = new List<string>();
        foreach (KeyValuePair<string, NPCDefinition> entry in _npcs)
            if (string.IsNullOrWhiteSpace(entry.Value.ChallengeRating))
                unrated.Add(entry.Key);
        if (unrated.Count > 0)
            Debug.LogWarning($"[NPCDatabase] {unrated.Count} entries have no Challenge Rating (CRE-035): {string.Join(", ", unrated)}");

        Debug.Log($"[NPCDatabase] Initialized with {_npcs.Count} NPC types.");
    }

    /// <summary>Retrieve an NPC definition by ID.</summary>
    public static NPCDefinition Get(string id)
    {
        Init();
        if (_npcs.TryGetValue(id, out var def)) return def;
        Debug.LogWarning($"[NPCDatabase] Unknown NPC ID: '{id}'");
        return null;
    }

    /// <summary>Whether an NPC id is registered; no warning when it is not, unlike <see cref="Get"/>.</summary>
    public static bool Contains(string id)
    {
        Init();
        return !string.IsNullOrEmpty(id) && _npcs.ContainsKey(id);
    }

    /// <summary>Get all registered NPC definitions.</summary>
    public static IEnumerable<NPCDefinition> AllNPCs => _npcs.Values;

    /// <summary>Get the configured AI profile archetype for an NPC ID.</summary>
    public static NPCAIProfileArchetype GetAIProfileArchetype(string id)
    {
        NPCDefinition def = Get(id);
        return def != null ? def.AIProfileArchetype : NPCAIProfileArchetype.None;
    }

    /// <summary>
    /// Prebuilt encounter presets selectable before combat starts.
    /// </summary>
    public static List<EncounterPreset> ListEncounterPresets()
    {
        var presets = new List<EncounterPreset>
        {
            new EncounterPreset("test_2_goblins", "🧪 Test: 2 Goblins", "Quick test encounter - 2 basic goblins for fast combat and loot validation.", new List<string> { "goblin", "goblin" }),
            new EncounterPreset("grapple_test", "🧪 Grapple Test Encounter", "Fighter vs orc in adjacent squares for dedicated grappling checks.", new List<string> { "orc_grapple_drill" }),
            new EncounterPreset("grease_test", "🧪 Grease Mechanics Test", "Wizard + fighter versus clustered low-Reflex grapplers for Grease area/object/armor mode and grapple-defense validation.", new List<string> { "grease_test_grappler1", "grease_test_grappler2", "grease_test_grappler3", "grease_test_grappler4" }),
            new EncounterPreset("feint_sneak_test", "🗡️ Feint & Sneak Attack Test", "Level 6 rogue vs one goblin tuned for Bluff feints and sneak attack validation.", new List<string> { "goblin_feint_drill" }),
            new EncounterPreset("turn_undead_test", "✝️ Turn Undead Test", "Expanded cleric stress test with 12 skeletons and 3 wights to force HD-pool target selection.", new List<string> {
                "skeleton_archer", "skeleton_archer", "skeleton_archer", "skeleton_archer", "skeleton_archer", "skeleton_archer",
                "wight_dreadwalker", "wight_dreadwalker", "wight_dreadwalker",
                "skeleton_archer", "skeleton_archer", "skeleton_archer", "skeleton_archer", "skeleton_archer", "skeleton_archer"
            }),
            new EncounterPreset("armor_targeting_test", "🏹 Armor Priority Targeting Test", "Wizard (unarmored), rogue (light), fighter (heavy) vs 2 skeleton archers that prioritize weakest armor in range.", new List<string> { "skeleton_archer", "skeleton_archer" }),
            new EncounterPreset("tiger_hunt_test", "🐅 Tiger Hunt Test", "Three-PC behavior test for tiger pounce, improved grab, rake, scent vs invisible target, and low-HP withdraw AI.", new List<string> { "tiger" }),
            new EncounterPreset("ogre_battle_test", "🧙 Ogre Battle", "Player-controlled wizard and dire tiger ally versus two ogre brutes.", new List<string> { "dire_tiger", "ogre_brute", "ogre_brute" }),
            new EncounterPreset("shield_bash_test", "🛡️ Shield Bash Test", "Compare shield bash AC behavior: Shielder keeps shield AC with Improved Shield Bash while Basher loses shield AC until next turn.", new List<string> { "orc_berserker", "orc_berserker" }),
            new EncounterPreset("celestial_template_test", "✨ Celestial Template Test", "Good cleric with celestial wolf + celestial dire bear allies against evil undead. Templates are applied at spawn time.", new List<string> { "wolf_pack_hunter", "dire_bear", "skeleton_warrior", "skeleton_archer", "zombie_shambler" }),
            new EncounterPreset("fiendish_template_test", "🔥 Fiendish Template Test", "Evil necromancer with fiendish wolf + fiendish dire bear allies against good paladin and cleric. Templates are applied at spawn time.", new List<string> { "fiendish_wolf", "fiendish_dire_bear", "human_paladin", "human_cleric" }),
            new EncounterPreset("summon_monster_test", "🌀 Summon Monster Test", "Cleric + wizard summon drill with Summon Monster I/II prepared on both casters for selection UI, placement, and command validation.", new List<string> { "orc_berserker", "skeleton_archer", "goblin_warchief" }),
            new EncounterPreset("npc_magic_missile_test", "🧪 NPC Magic Missile Test", "Enemy evoker only casts Magic Missile; Shield should block damage during resolution (not targeting).", new List<string> { "arcane_missile_adept" }),
            new EncounterPreset("protection_from_evil_test", "🛡️ Protection from Evil Test", "Single protected wizard versus evil and non-evil threats to validate mental-control block, summoned contact barrier, +2 AC/save bonuses vs Evil, and no bonus vs non-Evil controls.", new List<string> { "evil_enchanter_test", "fiendish_wolf", "evil_goblin_test", "neutral_bandit_test", "neutral_mage_test", "evil_acolyte_test" }),
            new EncounterPreset("wind_dispersion_test", "🌫️ Obscuring Mist Test", "Focused concealment test for Obscuring Mist (20% at 5 ft, 50% beyond 5 ft) with mixed target sizes and ranged pressure.", new List<string> { "test_halfling_gust", "test_fighter_gust", "test_barbarian_gust", "test_ogre_gust", "test_archer_gust" }),
            new EncounterPreset("obscuring_mist_ranged_only", "🏹 Obscuring Mist - Ranged Combat Only", "Dedicated ranged concealment scenario: six ranged attackers with mixed weapon types surround a party in Obscuring Mist to validate total concealment targeting, last-known-position behavior, and visible-target prioritization.", new List<string> { "ranged_test_archer_north", "ranged_test_archer_ne", "ranged_test_archer_east", "ranged_test_archer_se", "ranged_test_archer_south", "ranged_test_archer_west" }),
            new EncounterPreset("disrupt_undead_test", "☀️ Disrupt Undead Test", "Wizard cantrip drill versus mixed targets: skeletons + zombie + one living orc to confirm undead-only damage.", new List<string> { "skeleton_warrior", "skeleton_warrior", "zombie_shambler", "orc_berserker" }),
            new EncounterPreset("true_strike_test", "🎯 True Strike Test", "Focused True Strike validation (next attack +20 insight, concealment bypass, expiration timing) using the wizard spell test setup.", new List<string> { "target_dummy" }),
            new EncounterPreset("wizard_spell_test", "📘 Wizard Spell Test", "Single wizard scenario with every implemented wizard spell auto-populated into prepared slots versus a low-defense target dummy.", new List<string> { "target_dummy" }),
            new EncounterPreset("cleric_spell_test", "📖 Cleric Spell Test", "Single cleric scenario with every implemented cleric spell auto-populated into prepared slots versus a low-defense target dummy.", new List<string> { "target_dummy" }),
            new EncounterPreset("charm_person_test", "💞 Charm Person Test", "Wizard enchanter scenario: humanoid target (4 HD) with nearby hostiles to validate humanoid-only targeting, threatened +5 Will save bonus, charm AI non-hostility, and healing support behavior.", new List<string> { "human_cleric", "orc_berserker" }),
            new EncounterPreset("sleep_spell_test", "💤 Sleep Spell Test", "Wizard Sleep validation: mixed-HD enemies to test the 4 HD pool, lowest-HD-first targeting, 4 HD cap immunity, wake-on-damage, and Aid Another wake ally flow.", new List<string> { "skeleton_archer", "goblin_warchief", "orc_berserker", "human_cleric" }),
            new EncounterPreset("mirror_image_test", "🪞 Mirror Image Test Arena", "Level 5 wizard duel sandbox with four shortbow goblins on cardinal points to validate the random figure pick per attack, image destruction and the real caster being struck.", new List<string> { "mirror_image_test_goblin", "mirror_image_test_goblin", "mirror_image_test_goblin", "mirror_image_test_goblin" }),
            new EncounterPreset("ai_personality_test", "🧪 AI Personality Test", "Batch 14 personality creatures: a cowardly goblin healer, a sadistic orc and a smart hobgoblin captain.", new List<string> { "goblin_adept", "orc_sadist", "hobgoblin_captain" }),
            new EncounterPreset("ai_sadist_fallen", "🧪 AI Sadist Test", "Two sadistic orcs (Sadistic .7, Berserker .3). They deliver a coup de grace on a helpless party member at Normal difficulty and above, never on Easy (batch 14 step 5).", new List<string> { "orc_sadist", "orc_sadist" }),
            new EncounterPreset("ai_captain_focus", "🧪 AI Captain Focus Test", "A smart hobgoblin captain (Smart .5) with two goblins. It prefers the soft, wounded target it expects to drop (batch 14 step 5).", new List<string> { "hobgoblin_captain", "goblin", "goblin" }),
            new EncounterPreset("xp_levelup_test", "🎯 XP Level-Up Test", "1× XP Piñata Goblin (CR 15) for guaranteed level-up validation. Instant-kill target with oversized XP reward (~3,300 XP each for a level 3 party of 4).", new List<string> { "xp_pinata_goblin" }),
            new EncounterPreset("creature_showcase", "🕷️ Creature Showcase - Animals & Vermin", "Showcase encounter covering newly implemented Monster Manual animals, vermin, and viper variants.", new List<string> { "dog", "owl", "badger", "monkey", "dire_rat", "raven", "hawk", "giant_fire_beetle", "monstrous_centipede_medium", "monstrous_scorpion_medium", "monstrous_spider_medium", "viper_medium" }),
            new EncounterPreset("mephit_swarm", "🌪️ Mephit Menagerie", "Mixed mephit encounter: air, fire, ice, and earth mephits with varied breath weapons and spell-like abilities.", new List<string> { "air_mephit", "fire_mephit", "ice_mephit", "earth_mephit" }),
            new EncounterPreset("outsider_hunt", "👹 Outsider Hunt", "Yeth hound, howler, and lantern archon in a mixed-alignment outsider encounter.", new List<string> { "yeth_hound", "howler", "lantern_archon" }),
            new EncounterPreset("beast_arena", "🦁 Beast Arena", "Lion, giant eagle, giant owl, and dire wolf — classic Monster Manual beasts with pounce, trip, and flight.", new List<string> { "lion", "giant_eagle", "giant_owl", "dire_wolf" }),
            new EncounterPreset("vermin_nest", "🐛 Vermin Nest", "Giant wasp, giant praying mantis, large monstrous spider, and huge viper — dangerous vermin and animals.", new List<string> { "giant_wasp", "giant_praying_mantis", "monstrous_spider_large", "viper_huge" }),
            new EncounterPreset("goblin_raiders", "Goblin Raiders", "Balanced skirmish against goblins and an archer.", new List<string> { "goblin_warchief", "hobgoblin_sergeant", "skeleton_archer" }),
            new EncounterPreset("undead_ambush", "Undead Ambush", "Ranged pressure from skeletons with melee support.", new List<string> { "skeleton_archer", "skeleton_archer", "orc_berserker" }),
            new EncounterPreset("wolf_pack", "Wolf Pack", "Fast-moving animals that try to surround and trip.", new List<string> { "dire_wolf", "wolf_pack_hunter", "wolf_pack_hunter" }),
            new EncounterPreset("ogre_bodyguard", "Ogre Bodyguard", "A dangerous large brute protected by disciplined infantry.", new List<string> { "ogre_brute", "hobgoblin_sergeant", "goblin_warchief" }),
            new EncounterPreset("mixed_patrol", "Mixed Patrol", "Varied enemies showcasing melee, ranged, and size differences.", new List<string> { "wolf_pack_hunter", "skeleton_archer", "orc_berserker", "goblin_warchief" }),

            // Tiers 1-3 Monster encounters
            new EncounterPreset("tier1_vermin_rats", "🐀 Tier 1: Rat Infestation", "4 giant rats and 2 dire rats (with filth fever). Low-level vermin encounter (EL 2).", new List<string> { "giant_rat", "giant_rat", "giant_rat", "giant_rat", "dire_rat", "dire_rat" }),
            new EncounterPreset("tier1_goblinoid_raid", "⚔️ Tier 1: Goblinoid Raid", "2 gnolls and a bugbear ambush party. Humanoid skirmish (EL 3).", new List<string> { "gnoll", "gnoll", "bugbear" }),
            new EncounterPreset("tier1_cave_crawl", "🕳️ Tier 1: Cave Crawl", "Troglodyte with stench aura, giant centipede with poison, and 2 stirges. Diverse low-level threats (EL 3).", new List<string> { "troglodyte", "giant_centipede", "stirge", "stirge" }),
            new EncounterPreset("tier2_ooze_dungeon", "🧪 Tier 2: Ooze Dungeon", "Gelatinous cube (paralysis + engulf) and ochre jelly (acid + split). Ooze gauntlet (EL 5).", new List<string> { "gelatinous_cube", "ochre_jelly" }),
            new EncounterPreset("tier2_gargoyle_roost", "🗿 Tier 2: Gargoyle Roost", "2 gargoyles with DR 10/magic. Tests magic weapon requirements (EL 6).", new List<string> { "gargoyle", "gargoyle" }),
            new EncounterPreset("tier2_undead_shadows", "👻 Tier 2: Shadows & Wight", "2 shadows (incorporeal, STR drain) and a wight (energy drain). Incorporeal + drain combo (EL 5).", new List<string> { "shadow", "shadow", "wight_dreadwalker" }),
            new EncounterPreset("tier2_cockatrice_nest", "🐓 Tier 2: Cockatrice Nest", "2 cockatrices with petrification bite (DC 12 Fort). Save-or-die encounter (EL 5).", new List<string> { "cockatrice", "cockatrice" }),
            new EncounterPreset("tier2_troll_bridge", "🧌 Tier 2: Troll Bridge", "Troll with regeneration 5 (fire/acid). Tests regeneration suppression (EL 5).", new List<string> { "troll" }),
            new EncounterPreset("tier3_incorporeal_gauntlet", "💀 Tier 3: Incorporeal Gauntlet", "Wraith (CON drain + energy drain) and allip (WIS drain + babble). All incorporeal (EL 6).", new List<string> { "wraith", "allip" }),
            new EncounterPreset("tier3_hell_hound_pack", "🔥 Tier 3: Hell Hound Pack", "3 hell hounds with breath weapons and fiery bite. Tests breath weapon system (EL 7).", new List<string> { "hell_hound", "hell_hound", "hell_hound" }),
            new EncounterPreset("tier3_cloaker_ambush", "🦇 Tier 3: Cloaker Ambush", "Cloaker with engulf, moan aura, and shadow shift. Boss-style encounter (EL 5).", new List<string> { "cloaker" }),
            new EncounterPreset("tier1_3_showcase", "🏟️ Tiers 1-3 Monster Showcase", "One of each new creature type for testing all mechanics. WARNING: High difficulty!", new List<string> { "giant_rat", "stirge", "gnoll", "troglodyte", "cockatrice", "shadow", "troll", "wraith" }),
            new EncounterPreset("tier2_ghoul_pack", "🧟 Tier 2: Ghoul Pack", "3 ghouls with paralysing claws and ghoul fever. Tests tactical undead AI (EL 4).", new List<string> { "ghoul", "ghoul", "ghoul" }),
            new EncounterPreset("tier3_ghast_ambush", "💀 Tier 3: Ghast Ambush", "Ghast with stench aura + 2 ghouls. Paralysis combo with area denial (EL 5).", new List<string> { "ghast", "ghoul", "ghoul" }),
            new EncounterPreset("tier3_mummy_tomb", "🏛️ Tier 3: Mummy's Tomb", "Mummy with despair aura and mummy rot. Brute undead AI test (EL 5).", new List<string> { "mummy" }),
            new EncounterPreset("tier4_bodak_encounter", "💀 Tier 4: Bodak Encounter", "Bodak with death gaze. Save-or-die undead (EL 8).", new List<string> { "bodak" }),
            new EncounterPreset("tier4_vampire_hunt", "🧛 Tier 4: Vampire Hunt", "Vampire (the MM p.250 human fighter 5, no spells) with energy drain, domination, and blood drain (EL 7).", new List<string> { "vampire" }),
            new EncounterPreset("tier4_vampire_coven", "🧛 Tier 4: Vampire Coven", "Vampire lord with 2 vampire spawn. Tests Vampire AI + tactical undead coordination (EL 9).", new List<string> { "vampire", "vampire_spawn", "vampire_spawn" }),
            new EncounterPreset("tier5_lich_sanctum", "💀 Tier 5: Lich's Sanctum", "Lich with full wizard spell arsenal, fear aura, and paralyzing touch. Boss encounter (EL 13).", new List<string> { "lich" }),
            new EncounterPreset("tier5_lich_with_minions", "💀 Tier 5: Lich & Undead Army", "Lich supported by bodak and 2 wights. Ultimate undead encounter (EL 13).", new List<string> { "lich", "bodak", "wight", "wight" }),
            new EncounterPreset("undead_showcase", "🏟️ Intelligent Undead Showcase", "One of each intelligent undead type. All new AI profiles in action!", new List<string> { "ghoul", "ghast", "mummy", "shadow", "wraith", "allip", "wight", "vampire_spawn" })
        };

        // Add dragon encounter presets
        presets.AddRange(GetDragonEncounterPresets());

        // Add skeleton encounter presets
        presets.AddRange(GetSkeletonEncounterPresets());

        // Add zombie encounter presets
        presets.AddRange(GetZombieEncounterPresets());

        // Add lycanthrope encounter presets
        presets.AddRange(GetLycanthropeEncounterPresets());

        return presets;
    }

    public static EncounterPreset GetEncounterPreset(string presetId)
    {
        var all = ListEncounterPresets();
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i].Id == presetId) return all[i];
        }
        return all.Count > 0 ? all[0] : null;
    }

    private static void RegisterCustomCreatures()
    {
        RegisterGoblinWarchief();
        RegisterGoblinFeintDrill();
        RegisterSkeletonArcher();
        RegisterSkeletonWarrior();
        RegisterWightDreadwalker();
        RegisterOrcBerserker();
        RegisterOrcGrappleDrill();
        RegisterGreaseTestGrapplers();
        RegisterHobgoblinSergeant();
        RegisterOgreBrute();
        RegisterDireWolf();
        RegisterTiger();
        RegisterDireTiger();
        RegisterBrownBear();
        RegisterDireBear();
        RegisterWolfPackHunter();
        RegisterFiendishWolf();
        RegisterFiendishDireBear();
        RegisterHumanPaladin();
        RegisterHumanCleric();
        RegisterArcaneMissileAdept();
        RegisterProtectionFromEvilTestCasters();
        RegisterProtectionFromEvilTestMelee();
        RegisterProtectionFromEvilTestControls();
        RegisterWindDispersionTestCasters();
        RegisterObscuringMistRangedOnlyTestNPCs();
        RegisterZombieShambler();
        RegisterTargetDummy();
        RegisterMirrorImageTestGoblin();
        RegisterXPPinataGoblin();
    }

    /// <summary>
    /// The three creatures that carry personality traits in batch 14 (docs/designs/personalities_batch14.md step 4, Q7
    /// default: no other creature gets traits): goblin_adept (Cowardly:0.6,Healer:0.4), orc_sadist (Sadistic:0.7,
    /// Berserker:0.3) and hobgoblin_captain (Smart:0.5). No DMG random encounter table maps to them; the encounter presets
    /// ai_personality_test, ai_sadist_fallen and ai_captain_focus use them.
    /// </summary>
    private static void RegisterPersonalityTestCreatures()
    {
        RegisterGoblinAdept();
        RegisterOrcSadist();
        RegisterHobgoblinCaptain();
    }

    private static void Register(NPCDefinition def)
    {
        // The entry's MM Listen, Spot, Hide and Move Silently ranks and racial bonuses (CHR-067, combat basics step 10b).
        MonsterSkillData.ApplyTo(def);
        // The senses its MM entry prints beyond its type's (batch 17 step 1).
        MonsterSenseData.ApplyTo(def);
        _npcs[def.Id] = def;
    }

    /// <summary>
    /// Register an NPCDefinition from external code (e.g., DungeonEncounterSpawner).
    /// Overwrites any existing entry with the same ID.
    /// </summary>
    public static void RegisterExternal(NPCDefinition def)
    {
        if (def == null || string.IsNullOrEmpty(def.Id)) return;
        Init();
        _npcs[def.Id] = def;
    }

    /// <summary>
    /// Remove a temporary spawn entry by ID. Used to clean up dynamically spawned entries.
    /// </summary>
    public static void Unregister(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        Init();
        _npcs.Remove(id);
    }

    /// <summary>
    /// Summon-list IDs that have no entry of their own. Only <c>wolf</c> (the MM p.283 wolf, stored as
    /// wolf_pack_hunter) needs one. The badger, riding_dog, owl, raven and giant_bee IDs that the Summon Monster
    /// lists (PHB p.287), wondrous items and presets name are their own Monster Manual entries (MM p.268, p.272,
    /// p.277, p.278, p.284), so they have no alias (CRE-003).
    /// </summary>
    private static void RegisterSummonCreatureAliases()
    {
        RegisterSummonAlias("wolf", "wolf_pack_hunter", "Wolf");
    }

    private static void RegisterSummonAlias(string aliasId, string sourceId, string overrideName = null)
    {
        // An alias never replaces a real entry: the ID would otherwise get another creature's statistics (CRE-003).
        if (_npcs.ContainsKey(aliasId))
        {
            Debug.LogWarning($"[NPCDatabase] Summon alias '{aliasId}' skipped: an entry with that ID already exists.");
            return;
        }

        NPCDefinition source = Get(sourceId);
        if (source == null)
            return;

        NPCDefinition alias = source.Clone();
        alias.Id = aliasId;

        if (!string.IsNullOrWhiteSpace(overrideName))
            alias.Name = overrideName;

        if (alias.CreatureTags == null)
            alias.CreatureTags = new List<string>();
        if (!alias.CreatureTags.Contains("SummonAlias"))
            alias.CreatureTags.Add("SummonAlias");

        Register(alias);
    }

    // Custom creature registrations are split into NPCDatabaseCustom.cs

}

// ======================================================================
// Support classes for monster special abilities (Tiers 1-3)
// ======================================================================

/// <summary>
/// A breath's shape: a cone or a line from an intersection adjacent to the breather (MM p.69, p.306), or a stream at one
/// target within <see cref="BreathWeaponDefinition.RangeFeet"/> (the digester's concentrated acid, MM p.59; batch 16 step 10, CRE-074).
/// </summary>
public enum BreathWeaponShape { Cone, Line, Stream }

/// <summary>
/// One breath mode (dragons, behir, chimera, digester, gorgon, mephits, the bombardier beetle's acid spray, etc.): a
/// creature's modes are <see cref="NPCDefinition.BreathModes"/>, the primary at index 0, and share one recharge (MM p.69;
/// batch 16 step 10). Every field but <see cref="FailedSaveEffect"/> is a value type or an immutable string; <see cref="Clone"/>
/// copies the effect too.
/// </summary>
[System.Serializable]
public class BreathWeaponDefinition
{
    public BreathWeaponShape Shape = BreathWeaponShape.Cone;
    public int RangeFeet = 30;          // e.g., 30 ft. cone or 60 ft. line
    public int DamageDice = 6;          // die size (d6, d8, etc.)
    public int DamageCount = 2;         // number of dice
    /// <summary>Fixed damage added to the dice (the bombardier beetle's 1d4+2, MM p.285).</summary>
    public int DamageBonus;
    public DamageType DamageType = DamageType.Fire;
    public int SaveDC = 13;
    /// <summary>The save against it: Reflex (most breaths) or Fortitude (the bombardier beetle's spray, MM p.285).</summary>
    public SavingThrowType SaveType = SavingThrowType.Reflex;
    /// <summary>True when a successful save negates the damage (MM p.285 acid spray); false for half damage.</summary>
    public bool SaveNegates;
    /// <summary>Compatibility view of <see cref="SaveType"/>: true = Reflex, false = Fortitude.</summary>
    public bool IsReflexSave
    {
        get => SaveType == SavingThrowType.Reflex;
        set => SaveType = value ? SavingThrowType.Reflex : SavingThrowType.Fortitude;
    }
    /// <summary>
    /// The fixed rounds before the breath can be used again ("once every 10 rounds", MM p.25), used when
    /// <see cref="RechargeDice"/> is null. Its rounds pass at the creature's turn start (CharacterController.TickTurnCooldowns).
    /// </summary>
    public int RechargeRounds = 3;
    /// <summary>
    /// The MM's recharge dice ("1d4" rounds, MM p.69), rolled on each use by CharacterController.UseBreathWeapon, or null
    /// for the fixed <see cref="RechargeRounds"/> (CRE-073, D14).
    /// </summary>
    public string RechargeDice;
    /// <summary>The most uses per day (the gorgon's "no more than five times per day", MM p.138), or 0 for no daily limit.</summary>
    public int UsesPerDay;
    /// <summary>
    /// Usable at most once per round instead of on a recharge (the bombardier beetle's acid spray, MM p.285). Such a use
    /// is a reaction to being attacked or disturbed (GameManager.AttackedReactions.cs, D1), never the generic breath executor.
    /// </summary>
    public bool OncePerRound;
    /// <summary>
    /// The mode's name in the PC's Monster Abilities list and the log ("sleep gas", "acid stream"); null for a creature's
    /// only or primary damaging breath, named by its shape and energy.
    /// </summary>
    public string ModeName;
    /// <summary>
    /// What a creature that fails its save suffers besides the damage (batch 16 step 10, CRE-077): petrification, a
    /// condition, slow, ability damage, repulsion or the mephits' penalties; null for damage only. A mode with no damage
    /// dice saves to negate it (<see cref="SaveNegates"/>), a damaging one keeps its save for half and applies the effect
    /// on a failed save (MM p.306).
    /// </summary>
    public BreathEffect FailedSaveEffect;

    /// <summary>True when the mode rolls damage.</summary>
    public bool DealsDamage => DamageCount > 0 && DamageDice > 0;

    /// <summary>The mode's label: its name, else "N-ft cone of fire".</summary>
    public string Label()
    {
        if (!string.IsNullOrEmpty(ModeName))
            return ModeName;
        string shape = Shape == BreathWeaponShape.Cone ? "cone" : Shape == BreathWeaponShape.Line ? "line" : "stream";
        return RangeFeet + "-ft " + shape + " of " + DamageType;
    }

    public BreathWeaponDefinition Clone()
    {
        var clone = (BreathWeaponDefinition)MemberwiseClone();
        clone.FailedSaveEffect = FailedSaveEffect?.Clone();
        return clone;
    }
}

/// <summary>
/// Engulf ability (Gelatinous Cube, Ochre Jelly, Cloaker).
/// </summary>
[System.Serializable]
public class EngulfDefinition
{
    public int ReflexSaveDC = 13;       // DC to avoid engulf
    public int DamagePerRound = 6;      // automatic acid/bludgeoning damage per round
    public DamageType DamageType = DamageType.Acid;
    public int ParalysisDC;             // 0 = no paralysis (Gelatinous Cube has this)
    public int ParalysisDurationRounds = 4;
    public int EscapeDC = 15;           // Grapple/STR check to escape

    public EngulfDefinition Clone()
    {
        return (EngulfDefinition)MemberwiseClone();
    }
}

/// <summary>
/// The effect of an aura or a gaze on a creature that fails its save, the effect id (batch 16 step 12; read through
/// <see cref="AuraEffectRules"/>, which replaced AIService.AuraEffectToCondition): a condition for the first seven, and
/// for the gazes of the levels 1-8 tables (MM p.309) a -2 penalty on attack rolls (the chain devil, MM p.54: the Unnerved
/// condition), a stun (the gauth, MM p.26), death (the bodak, MM p.28, a death effect) and paralysis. Confused with
/// <see cref="AuraAbilityDefinition.EffectCasterLevel"/> is confusion as the spell at that caster level (the umber hulk,
/// MM p.249: 1 round per level, PHB p.212). New values go at the end. Since batch 16 step 18 (CRE-079): panicked (the
/// shadow mastiff's bay and the cloaker's fear moan, MM p.222, p.36), nauseated (the nausea moan, MM p.36), shaken (the
/// krenshar's scare on a successful save, as the scare spell, PHB p.274, p.208) and a -2 penalty on attack and damage
/// rolls (the unnerve moan, MM p.36: the UnnervedByMoan condition). Since batch 16 step 19: charmed as charm person (the spirit
/// naga's gaze, MM p.193), and Panicked with a caster level is fear as the spell, 1 round per level (the lich, MM p.167).
/// </summary>
public enum AuraEffectType { Sickened, Frightened, Fascinated, Confused, Wisdom_Drain, Petrified, Fear, AttackPenalty, Stunned, Death, Paralyzed, Panicked, Nauseated, Shaken, AttackDamagePenalty, CharmPerson }

/// <summary>
/// When an aura's effect happens (batch 16 step 18, CRE-079; docs/designs/mm_specials_batch16.md R9, R11, DR9):
/// <list type="bullet">
/// <item><see cref="BearerTurnStart"/>: at the start of the bearer's acting turn, once per round (GameManager.ProcessTurnStartAura,
/// batch 13 step 19, D13): the gibbering, the harpy's song, the allip's babble (MM p.10: it mutters constantly).</item>
/// <item><see cref="Sight"/>: a viewer that sees the bearer saves at the start of its own turn, through the gaze rule's
/// sight test (the mummy's despair, MM p.190, "at the mere sight"; the lich's fear aura, MM p.167, creatures that look at
/// it: DR9; AuraTriggerRules.SightSaveAtTurnStart).</item>
/// <item><see cref="StandardAction"/>: the bearer uses it as a standard action through the catalog's sonic-attack entry,
/// PC or AI (the krenshar's scare, MM p.163; the cloaker's moan, MM p.36; the shadow mastiff's bay, MM p.222, a
/// supernatural ability with no action named, so a standard action, MM p.315).</item>
/// </list>
/// A gaze (<see cref="AuraAbilityDefinition.IsGaze"/>) has its own rule (GazeRules) whatever this says.
/// </summary>
public enum AuraTrigger { BearerTurnStart, Sight, StandardAction }

/// <summary>
/// The area of an aura used as a standard action (batch 16 step 18): a spread from the user's space of
/// <see cref="AuraAbilityDefinition.RangeFeet"/> (MM p.315: a sonic attack follows the spread rules, measured from the
/// creature), a cone of that length aimed at a creature (the nausea moan, MM p.36), or one creature within that range (the
/// stupor moan, MM p.36; the krenshar's scare, as the scare spell at caster level 3: one target, PHB p.274).
/// </summary>
public enum AuraArea { Spread, Cone, Single }

/// <summary>
/// Saving throw type for creature ability definitions (maps to D&D 3.5e save categories).
/// </summary>
public enum SavingThrowType { Fortitude, Reflex, Will }

/// <summary>
/// Supernatural aura ability (Allip babble, Cloaker moan, Troglodyte stench).
/// </summary>
[System.Serializable]
public class AuraAbilityDefinition
{
    public string Name = "Aura";
    public int SaveDC = 15;
    public bool IsWillSave = true;      // true = Will, false = Fort
    public int RangeFeet = 60;
    public AuraEffectType Effect = AuraEffectType.Frightened;
    public int DurationRounds = 4;
    /// <summary>For Wisdom drain aura (Allip): amount drained on failed save.</summary>
    public int AbilityDrainAmount;

    /// <summary>
    /// If > 0, duration is rolled as 1d(DurationDice) instead of using fixed DurationRounds.
    /// E.g., DurationDice=2 means 1d2 rounds. Set to 0 to use fixed DurationRounds.
    /// </summary>
    public int DurationDice = 0;

    /// <summary>
    /// If true, a successful save grants 24-hour immunity to this aura (per MM rules for
    /// gibbering mouther, frightful presence, etc.). Tracked per-source on the target.
    /// </summary>
    public bool GrantsImmunityOnSave = false;

    /// <summary>
    /// If true, this aura is a mind-affecting effect and creatures with immuneToMindAffecting
    /// are automatically immune. D&D 3.5e: Gibbering is a sonic mind-affecting compulsion.
    /// </summary>
    public bool IsMindAffecting = false;

    /// <summary>
    /// A sonic effect (MM: harpy captivating song, gibbering mouther gibbering, allip babble, cloaker moan, shadow mastiff
    /// bay): a creature within 30 ft of a countersinging bard may use his Perform result in place of its save (PHB p.29;
    /// BardicMusicRules.ApplyCountersong, CHR-026).
    /// </summary>
    public bool IsSonic = false;

    /// <summary>An enchantment effect (a charm or compulsion): the elf's +2, Still Mind (SaveRules, CHR-018).</summary>
    public bool IsEnchantment = false;

    /// <summary>
    /// The aura affects every creature in range, allies included, except creatures bearing an aura of the same name (MM
    /// p.126: gibbering affects all creatures other than mouthers). False: opponents only. Read by
    /// GameManager.ProcessTurnStartAura (batch 13 step 19, D13).
    /// </summary>
    public bool AffectsAllCreatures = false;

    /// <summary>A charm effect (the harpy's song): Inspire Courage's morale bonus applies (PHB p.29).</summary>
    public bool IsCharm = false;

    /// <summary>
    /// A gaze attack (MM p.309-310; batch 16 step 12, CRE-076): it is not fired by its bearer's turn start
    /// (<c>GameManager.ProcessTurnStartAura</c> skips it); each creature in range that looks at the gazer saves at the
    /// start of its own turn (<see cref="GazeRules.SaveAtTurnStart"/>), the gazer's allies after their 50% chance to avert
    /// their eyes.
    /// </summary>
    public bool IsGaze = false;

    /// <summary>
    /// A creature of the bearer's own kind (the same base creature id, <see cref="CharacterStats.BaseCreatureId"/>) is
    /// immune (MM p.310: a creature is immune to the gaze of others of its kind unless otherwise noted; delegated RAW
    /// reading DR5). Read by the gaze rule and, since batch 16 step 18, by the sight trigger and the standard-action uses
    /// (AuraEffectRules.ScopeRefusal: the moan, MM p.36, the scare, MM p.163); true by default, as the MM's default.
    /// </summary>
    public bool OwnKindImmune = true;

    /// <summary>
    /// Only creatures with fewer Hit Dice than this are affected (0: no cap), e.g. the lich's fear aura (MM p.167, fewer
    /// than 5 HD). Read by every aura and gaze (AuraEffectRules.Immunity, batch 16 step 12); the krenshar's scare sets it
    /// (fewer than 6 HD, as the scare spell, PHB p.274; step 18).
    /// </summary>
    public int HdCap = 0;

    /// <summary>
    /// A creature that rolls a save against the effect, whether or not it succeeds, is immune to this bearer's effect for
    /// 24 hours (the encounter, as every aura immunity). Set by the mummy's despair (MM p.190) and the shadow mastiff's bay
    /// (MM p.222), resolved in AuraTriggerRules since batch 16 step 18; the gaze rule and <c>ProcessTurnStartAura</c> read it too.
    /// </summary>
    public bool ImmuneAfterAnySave = false;

    /// <summary>
    /// The caster level of an effect that works "as the spell" (0: none): Confused with a caster level is confusion as the
    /// spell, 1 round per level (the umber hulk's gaze, caster level 8, MM p.249; PHB p.212); Panicked is fear as the spell,
    /// 1 round per level (the lich's aura, MM p.167; PHB p.229); CharmPerson is charm person, 1 hour per level (the spirit
    /// naga's gaze, MM p.193; PHB p.209).
    /// </summary>
    public int EffectCasterLevel = 0;

    // ── Batch 16 step 18 (CRE-079; R9, R11, DR9): the triggers, the areas and the effects of the sight and fear auras ──

    /// <summary>When the effect happens (<see cref="AuraTrigger"/>): the bearer's turn start by default.</summary>
    public AuraTrigger Trigger = AuraTrigger.BearerTurnStart;

    /// <summary>The area of a standard-action use (<see cref="AuraArea"/>); a spread by default.</summary>
    public AuraArea Area = AuraArea.Spread;

    /// <summary>
    /// The effects a standard-action ability chooses among (the cloaker's moan: unnerve, fear, nausea, stupor; MM p.36),
    /// each its own definition with its <see cref="ModeLabel"/>, area, save and effect; null for an ability with one effect.
    /// Not serialized by Unity (a list of its own type would pass the serializer's depth limit); every spawn sets it from
    /// the database through <see cref="Clone"/>.
    /// </summary>
    [System.NonSerialized]
    public List<AuraAbilityDefinition> Modes;

    /// <summary>The name of one of <see cref="Modes"/> ("fear"), the catalog variant that picks it; null otherwise.</summary>
    public string ModeLabel;

    /// <summary>
    /// A fear effect (MM p.309: all fear attacks are mind-affecting fear effects): the save's fear bonuses apply and a
    /// creature immune to fear is unaffected (a paladin's aura of courage, PHB p.44).
    /// </summary>
    public bool IsFear = false;

    /// <summary>Evil outsiders are unaffected (the shadow mastiff's bay, MM p.222).</summary>
    public bool ExemptEvilOutsiders = false;

    /// <summary>Only living creatures are affected (the krenshar's scare, as the scare spell: one living creature, PHB p.274).</summary>
    public bool LivingOnly = false;

    /// <summary>No save: everyone in the area takes the effect (the unnerve moan, MM p.36: automatically).</summary>
    public bool NoSave = false;

    /// <summary>The number of <see cref="DurationDice"/> rolled for the duration (2 for 2d4 rounds); 1 by default.</summary>
    public int DurationDiceCount = 1;

    /// <summary>Rounds added to a rolled duration (the nausea moan's 1d4+1, MM p.36).</summary>
    public int DurationBonus = 0;

    /// <summary>
    /// A partial effect on a successful save (the krenshar's scare, Will partial as the scare spell: shaken for 1 round,
    /// PHB p.274, p.208): <see cref="PartialEffect"/> for <see cref="PartialRounds"/> rounds.
    /// </summary>
    public bool HasPartialEffect = false;

    /// <summary>The partial effect (<see cref="HasPartialEffect"/>).</summary>
    public AuraEffectType PartialEffect = AuraEffectType.Shaken;

    /// <summary>The partial effect's rounds (<see cref="HasPartialEffect"/>).</summary>
    public int PartialRounds = 1;

    /// <summary>A creature that fails its save also falls prone (the nausea moan, MM p.36).</summary>
    public bool KnocksProne = false;

    /// <summary>
    /// The ability's name with its effect ("Moan (fear)"), or the name alone for an ability with one effect: the log's
    /// name and the 24-hour immunity's key (MM p.36: immune to the same moan effect from the same cloaker).
    /// </summary>
    public string FullName => string.IsNullOrEmpty(ModeLabel) ? Name : Name + " (" + ModeLabel + ")";

    /// <summary>Alias for RangeFeet — allows initializer shorthand.</summary>
    public int Range { get { return RangeFeet; } set { RangeFeet = value; } }

    /// <summary>Alias for Effect — allows initializer shorthand.</summary>
    public AuraEffectType EffectType { get { return Effect; } set { Effect = value; } }

    /// <summary>Save type alias — sets IsWillSave from a SavingThrowType enum value.</summary>
    public SavingThrowType SaveType
    {
        get { return IsWillSave ? SavingThrowType.Will : SavingThrowType.Fortitude; }
        set { IsWillSave = (value == SavingThrowType.Will); }
    }

    public AuraAbilityDefinition Clone()
    {
        var copy = (AuraAbilityDefinition)MemberwiseClone();
        // The moan's effects are definitions of their own: a deep copy, so no spawn writes a template's (CRE-023).
        if (Modes != null)
        {
            copy.Modes = new List<AuraAbilityDefinition>(Modes.Count);
            for (int i = 0; i < Modes.Count; i++)
                copy.Modes.Add(Modes[i] != null ? Modes[i].Clone() : null);
        }
        return copy;
    }
}

/// <summary>
/// Ranged special attack (Spittle, Web, Acid Spray, etc.).
/// Used by creatures that need tactical ranged abilities distinct from standard weapons.
/// </summary>
[System.Serializable]
public class RangedSpecialAttackDefinition
{
    public string Name = "Spittle";
    public int RangeFeet = 30;
    public bool IsRangedTouchAttack = true;  // true = ranged touch AC, false = standard AC
    public int DamageDice = 4;
    public int DamageCount = 1;
    public DamageType DamageType = DamageType.Acid;
    public int SaveDC;                       // 0 = no save, otherwise Reflex or Will
    public bool IsSaveReflex = true;         // true = Reflex, false = Will
    public int CooldownRounds = 0;           // 0 = at-will, X = must wait X rounds between uses
    /// <summary>Recharge dice ("1d4" rounds) rolled on each use instead of the fixed <see cref="CooldownRounds"/>, or null (CRE-073).</summary>
    public string RechargeDice;
    /// <summary>
    /// If true, this attack is a FREE ACTION and fires every round at the start of turn
    /// without consuming any action economy. The creature can still take standard/move/full actions.
    /// MM p.126: Gibbering mouther Spittle is a free action each round.
    /// </summary>
    public bool IsFreeAction = false;
    
    /// <summary>On-hit status effect (blinding, sickening, etc.). Can be null.</summary>
    public string OnHitStatusEffectType;     // e.g., "Blinded"
    public int OnHitSaveDC;                  // Save DC for the on-hit effect
    public int OnHitDurationRounds;
    /// <summary>True if on-hit effect triggers only on critical hit, false if always.</summary>
    public bool OnHitOnCritOnly = false;
    /// <summary>
    /// If true, on-hit save uses Fortitude instead of Will. Default false (Will).
    /// MM p.126: Spittle blindness uses Fort save DC 18 (Constitution-based).
    /// </summary>
    public bool OnHitSaveIsFortitude = false;
    /// <summary>
    /// If > 0, on-hit duration is rolled as 1d(OnHitDurationDice) instead of fixed OnHitDurationRounds.
    /// E.g., OnHitDurationDice=4 means 1d4 rounds. Set to 0 to use fixed OnHitDurationRounds.
    /// </summary>
    public int OnHitDurationDice = 0;
    
    /// <summary>If true, attack affects cone area; if false, single target ranged touch.</summary>
    public bool IsCone = false;
    public int ConeLengthFeet = 30;          // Length of cone in feet
    
    public RangedSpecialAttackDefinition Clone()
    {
        return (RangedSpecialAttackDefinition)MemberwiseClone();
    }
}

/// <summary>
/// A stench (Ex): the ghast (MM p.119) and the troglodyte (MM p.247); batch 16 step 14, CRE-031, rule R8 and delegated RAW
/// reading DR6. Read by <see cref="StenchRules"/> at the start of the bearer's acting turn: every living creature within
/// <see cref="RangeFeet"/> of the bearer (allies too: both entries say "living creatures") makes a save
/// (<see cref="Save"/>, Fortitude in both entries) against its DC (<see cref="DcAbility"/>, <see cref="SaveDC"/>) or gains <see cref="Condition"/>
/// (sickened) for the duration below; a creature that saves cannot be affected by the same bearer's stench for 24 hours.
/// Both entries: creatures immune to poison are unaffected and creatures resistant to poison add their bonus
/// (<see cref="PoisonEffect"/>), and a neutralize poison (or delay poison) spell removes the effect.
/// The duration is (<see cref="DurationDiceCount"/>d<see cref="DurationDieSides"/> + <see cref="DurationBonus"/>) units of
/// <see cref="RoundsPerUnit"/> rounds: the ghast's 1d6+4 minutes is 1, 6, 4 and 10 (DR6: 10 rounds per minute), the
/// troglodyte's 10 rounds is 0, 0, 10 and 1. Cloned by <see cref="NPCDefinition.Clone"/> and every template's
/// CopyDefinitionFields (CRE-023).
/// </summary>
[System.Serializable]
public class StenchDefinition
{
    public string Name = "Stench";
    /// <summary>The entry's printed DC: the DC of a bearer without <see cref="DcAbility"/>'s score, and the data's record. A bearer's DC is
    /// figured at read time (<see cref="StenchRules.SaveDC"/>).</summary>
    public int SaveDC;
    /// <summary>The ability the DC is based on (the ghast's Charisma, MM p.119; the troglodyte's Constitution, MM p.247): the DC is
    /// 10 + half the bearer's racial Hit Dice + that ability's modifier (MM p.7), so a changed score (a class-levelled troglodyte's
    /// array) changes it. <see cref="AbilityType.None"/>: <see cref="SaveDC"/> stands.</summary>
    public AbilityType DcAbility = AbilityType.None;
    public int RangeFeet;
    public SavingThrowType Save = SavingThrowType.Fortitude;
    public CombatConditionType Condition = CombatConditionType.Sickened;
    public int DurationDiceCount;
    public int DurationDieSides;
    public int DurationBonus;
    /// <summary>Rounds per unit of the duration: 1 for rounds, 10 for minutes (PHB p.304: a minute is 10 rounds).</summary>
    public int RoundsPerUnit = 1;
    /// <summary>Only living creatures are affected (undead and constructs are not alive: MM p.317, p.307). Both entries.</summary>
    public bool LivingOnly = true;
    /// <summary>Creatures of the bearer's kind (the same base creature id) are unaffected: the troglodyte (MM p.247).</summary>
    public bool OwnKindExempt;
    /// <summary>A poison effect for its immunities and bonuses (both entries: poison immunity, poison resistance, neutralize poison).</summary>
    public bool PoisonEffect = true;

    public StenchDefinition Clone()
    {
        return (StenchDefinition)MemberwiseClone();
    }
}

/// <summary>
/// Passive ongoing ability triggered while grappling (Blood Drain, Constrict drain, etc.).
/// </summary>
[System.Serializable]
public class BloodDrainDefinition
{
    public string Name = "Blood Drain";
    public int AbilityDrainAmount = 1;       // CON, STR, etc. drained per round (fixed amount)
    public string AbilityType = "Constitution"; // "Strength", "Dexterity", "Constitution", etc.
    public int DamagePerRound = 0;           // Optional physical damage (0 = none)
    public DamageType DamageType = DamageType.Piercing;

    /// <summary>
    /// If > 0, ability drain is rolled as 1d(AbilityDrainDice) instead of fixed AbilityDrainAmount.
    /// E.g., AbilityDrainDice=4 means 1d4 CON drain. Set to 0 to use fixed AbilityDrainAmount.
    /// MM p.126: Gibbering mouther drains 1d4 CON per round from swallowed opponents.
    /// </summary>
    public int AbilityDrainDice = 0;

    /// <summary>
    /// The drain fires when its bearer pins a grapple opponent and again each round it keeps the pin (a successful pin
    /// renewal): the vampire (MM p.251) and the vampire spawn (MM p.253). Read by <see cref="BloodDrainRules.ApplyOnPin"/>
    /// from the shared grapple resolution (batch 16 step 14, CRE-031). False: another trigger (the gibbering mouther's
    /// swallowed opponent, MM p.126, whose swallow whole is not built: CRE-328).
    /// </summary>
    public bool OnPin = false;

    /// <summary>Temporary hit points the bearer gains on each drain (the vampire and the vampire spawn: 5, MM p.251, p.253).</summary>
    public int TempHitPoints = 0;

    /// <summary>The loss is ability damage, not drain (the gibbering mouther's Constitution damage, MM p.126).</summary>
    public bool IsAbilityDamage = false;

    public BloodDrainDefinition Clone()
    {
        return (BloodDrainDefinition)MemberwiseClone();
    }
}

/// <summary>
/// Terrain manipulation ability (Ground Manipulation bog, Spike Growth, Caltrops, etc.).
/// Creates difficult terrain or hazardous areas in a radius.
/// </summary>
[System.Serializable]
public class TerrainManipulationDefinition
{
    public string Name = "Ground Manipulation";
    public int RadiusFeet = 10;              // Affected area radius in feet
    public TerrainEffectType EffectType = TerrainEffectType.DifficultTerrain;
    public int DamagePerRound = 0;           // 0 = no damage, X = X damage each round standing in it
    public DamageType DamageType = DamageType.Piercing;
    public int SetupRounds = 0;              // 0 = instant, X = X rounds to manifest
    public int DurationRounds = 10;          // How long effect persists
    /// <summary>If true, effect is centered on caster and moves with them. If false, fixed location.</summary>
    public bool FollowsCaster = true;
    
    public TerrainManipulationDefinition Clone()
    {
        return (TerrainManipulationDefinition)MemberwiseClone();
    }
}

public enum TerrainEffectType
{
    DifficultTerrain,
    Dangerous,
    Slippery
}

/// <summary>
/// What a Vorpal weapon's severed head does to a creature (DMG p.226): it has no head, it is not affected by the loss of
/// its head, or it dies. <see cref="ByType"/> leaves it to the creature-type defaults in
/// <see cref="CharacterStats.GetVorpalBeheadingResult"/>; the other values are per-creature readings of the MM
/// description (delegated RAW reading 2026-10-14, ITM-067).
/// </summary>
public enum BeheadingResult
{
    ByType = 0,
    NoHead,
    Unaffected,
    Dies
}

/// <summary>
/// Complete definition of an NPC type — everything needed to instantiate
/// a fully configured CharacterStats, equip items, and choose AI behavior.
/// </summary>
[System.Serializable]
public class NPCDefinition
{
    public string Id;

    /// <summary>
    /// The base creature's id when <see cref="Id"/> is a spawn's own id (DungeonEncounterSpawner registers each spawn as
    /// "spawn_&lt;id&gt;_&lt;n&gt;"); null or empty means <see cref="Id"/> is the base id. Identity, like <see cref="Id"/>: the
    /// in-place templates keep the target's own (their CopyDefinitionFields preserve the identity fields); <see cref="Clone"/>'s
    /// member copy carries it. Written to <see cref="CharacterStats.BaseCreatureId"/>, the "own kind" of the gaze rule (MM
    /// p.310, DR5; batch 16 step 12).
    /// </summary>
    public string BaseCreatureId;

    public string Name;
    public string Description;

    /// <summary>
    /// D&D 3.5e Challenge Rating (CR). Stored as string to preserve fractions
    /// such as "1/8", "1/4", "1/3", "1/2".
    /// </summary>
    public string ChallengeRating;

    // Core D&D 3.5 stats
    public int Level;
    public string CharacterClass;
    public string CreatureType = "Humanoid";
    public Alignment CharacterAlignment = Alignment.None;
    public MaterialComposition MaterialComposition = MaterialComposition.Organic;
    public int HitDice = 1;
    public BABProgression? BABOverride;
    public int? BaseAttackBonusOverride;
    public SaveProgression? FortitudeSaveOverride;
    public SaveProgression? ReflexSaveOverride;
    public SaveProgression? WillSaveOverride;
    public SizeCategory SizeCategory = SizeCategory.Medium;
    public bool IsTallCreature = true;
    /// <summary>
    /// A four-legged creature (PHB p.162 quadruped carrying capacity multipliers, used by the Improved Grab drag limit;
    /// delegated RAW reading 2026-10-14, CMB-163). Set for the four-legged Improved Grab creatures; every other entry
    /// uses the biped multipliers. A value field, so <see cref="Clone"/> copies it.
    /// </summary>
    public bool IsQuadruped;
    public int NaturalArmorBonus;
    public bool HasTripAttack;
    /// <summary>The MM Trip (Ex) entry's printed check modifier, reference only (CharacterStats.TripAttackCheckBonus).</summary>
    public int TripAttackCheckBonus;
    /// <summary>
    /// The natural attack whose hit allows the Trip (Ex) free trip, as the MM entry names it ("Bite"; the cheetah's
    /// "Claw, Bite"). Set for every creature with <see cref="HasTripAttack"/>; empty falls back to the bite
    /// (CharacterStats.TripTriggerAttackName, CMB-125).
    /// </summary>
    public string TripTriggerAttackName;
    public bool HasImprovedGrab;
    public string ImprovedGrabTriggerAttackName;
    /// <summary>
    /// The largest target size the MM entry's Improved Grab names, when it differs from the MM p.310 default (at least
    /// one size category smaller than the creature); null keeps the default. An entry worded relative to the creature
    /// ("its size or smaller", "up to two size categories larger") is stored at its stat-block size (CMB-143).
    /// </summary>
    public SizeCategory? ImprovedGrabMaxTargetSize;
    public bool HasPounce;
    public bool HasRake;
    /// <summary>
    /// The senses this entry adds to its creature type's (batch 17 step 1, CRE-480): MonsterSenseData, HasScent and the
    /// templates write it, never the type's own senses. Read the whole through SenseRules.OfDefinition. Copied by
    /// <see cref="Clone"/> and by each in-place template's CopyDefinitionFields (CRE-023).
    /// </summary>
    public CreatureSenses Senses = new CreatureSenses();
    /// <summary>
    /// The light it sheds by itself, or null (MM p.16 lantern archon, p.256 will-o'-wisp, p.285 giant fire beetle; batch 17 step 5b): a shared,
    /// unchanging row. <see cref="Clone"/>'s member copy and each template's CopyDefinitionFields carry it (CRE-023).
    /// </summary>
    public LightEmission Glow;
    /// <summary>The scent ability (MM p.314) as entries state it: the usual 30 ft in <see cref="Senses"/>, not a second source.</summary>
    public bool HasScent
    {
        get => Senses != null && Senses.ScentFeet > 0;
        set
        {
            if (Senses == null)
                Senses = new CreatureSenses();
            Senses.ScentFeet = value ? CreatureSenses.ScentRangeFeet : 0;
        }
    }
    public bool HasTrample;
    public NaturalAttackDefinition RakeAttack;
    public int STR, DEX, CON, WIS, INT, CHA;
    public int BAB;
    /// <summary>The MM entry's land speed in 5-ft squares; 0 for a creature with none (batch 16 step 2, GRID-027).</summary>
    public int BaseSpeed;
    /// <summary>
    /// The MM entry's fly speed in feet (0: none) and its maneuverability (MM p.312). Value fields, so
    /// <see cref="Clone"/>'s member copy carries them; every template's CopyDefinitionFields copies them (CRE-023).
    /// Batch 16 step 2 (GRID-027): read by AerialMovementRules through CharacterStats.FlySpeedFeet.
    /// </summary>
    public int FlySpeedFeet;
    public FlyManeuverability FlyManeuverability;
    /// <summary>
    /// True when the creature's flight does not come from wings (MM text: a genie, archon, eladrin, air elemental,
    /// incorporeal undead, will-o'-wisp, invisible stalker, nightmare, ogre mage, yeth hound, beholder or gauth). A skeleton
    /// keeps such a fly speed and loses a winged one (MM p.225); a polymorph-type form gives only winged flight (PHB p.197).
    /// Batch 16 step 2 review (GRID-027). Copied by <see cref="Clone"/> and every CopyDefinitionFields (CRE-023).
    /// </summary>
    public bool FliesWithoutWings;

    // Optional natural attacks used when no manufactured weapon is equipped
    public List<NaturalAttackDefinition> NaturalAttacks = new List<NaturalAttackDefinition>();

    // Built-in mitigation profile
    public int DamageReductionAmount;
    public DamageBypassTag DamageReductionBypass = DamageBypassTag.None;
    public bool DamageReductionRangedOnly;
    public List<DamageResistanceEntry> DamageResistances = new List<DamageResistanceEntry>();
    public List<DamageType> DamageImmunities = new List<DamageType>();
    public CreatureImmunities Immunities = new CreatureImmunities();
    public bool IsMindless;
    /// <summary>Zombie-style single actions only: can take move OR standard each turn, never both (except charge).</summary>
    public bool IsSingleActionsOnly;
    public bool IsSwarm;
    /// <summary>
    /// Exceptionally stable: +4 on checks to resist bull rush, trip and overrun (PHB p.154, p.157,
    /// p.158). True when the MM description gives the creature more than two legs, or a named
    /// stability trait (dwarves and duergar, PHB p.15, MM p.92). Copied to
    /// <see cref="CharacterStats.IsExceptionallyStable"/>.
    /// </summary>
    public bool IsExceptionallyStable;
    /// <summary>
    /// Vorpal beheading override from the MM description (DMG p.226): <see cref="BeheadingResult.ByType"/> uses the
    /// type defaults. Copied to <see cref="CharacterStats.Beheading"/> (ITM-067).
    /// </summary>
    public BeheadingResult Beheading = BeheadingResult.ByType;
    public SwarmTraits SwarmTraits = new SwarmTraits();
    public bool CanMakeAttacksOfOpportunity = true;
    public int RegenerationAmount;
    public DamageBypassTag RegenerationSuppressedBy = DamageBypassTag.None;
    public int SpellResistance;
    public int BaseHitDieHP;

    // --- Incorporeal trait ---
    /// <summary>True for incorporeal undead (Shadow, Wraith, Allip). 50% miss chance, deflection AC from CHA, no STR.</summary>
    public bool IsIncorporeal;

    // --- Breath weapon ---
    /// <summary>
    /// The creature's breath modes (batch 16 step 10, R4): the primary at index 0, then any other (a metallic dragon's gas,
    /// the digester's acid stream). Every mode shares one recharge, rolled from mode 0's dice (MM p.69: a creature with
    /// more than one breath still breathes once per recharge). Null or empty: no breath. Cloned by <see cref="Clone"/>
    /// and the templates' CopyDefinitionFields (<see cref="CloneBreathModes"/>, CRE-023).
    /// </summary>
    public List<BreathWeaponDefinition> BreathModes;

    /// <summary>
    /// The primary breath (<see cref="BreathModes"/>[0]), or null. Setting it replaces mode 0 (a new list when there is
    /// none); setting null removes every mode.
    /// </summary>
    public BreathWeaponDefinition BreathWeapon
    {
        get => BreathModes != null && BreathModes.Count > 0 ? BreathModes[0] : null;
        set
        {
            if (value == null)
                BreathModes = null;
            else if (BreathModes == null || BreathModes.Count == 0)
                BreathModes = new List<BreathWeaponDefinition> { value };
            else
                BreathModes[0] = value;
        }
    }

    /// <summary>A deep copy of a breath mode list (null stays null; CRE-023).</summary>
    public static List<BreathWeaponDefinition> CloneBreathModes(List<BreathWeaponDefinition> source)
    {
        if (source == null)
            return null;
        var copy = new List<BreathWeaponDefinition>(source.Count);
        for (int i = 0; i < source.Count; i++)
            copy.Add(source[i]?.Clone());
        return copy;
    }

    // --- Frightful Presence (Young Adult+ dragons) ---
    /// <summary>Frightful presence aura triggered when the dragon attacks. Will save or Shaken/Panicked.</summary>
    public FrightfulPresenceDefinition FrightfulPresence;

    // --- Engulf ---
    /// <summary>Engulf ability (Gelatinous Cube, Cloaker). Reflex save or engulfed; auto-damage per round.</summary>
    public EngulfDefinition Engulf;

    // --- Ranged Special Attack ---
    /// <summary>Ranged special ability (Spittle, Web, Acid Spray). Used by creatures with tactical ranged abilities.</summary>
    public RangedSpecialAttackDefinition RangedSpecialAttack;

    // --- Blood Drain ---
    /// <summary>Passive ability triggered while grappling (Blood Drain, Constrict drain).</summary>
    public BloodDrainDefinition BloodDrain;

    // --- Terrain Manipulation ---
    /// <summary>Ability to create difficult/hazardous terrain (Ground Manipulation bog, Caltrops, Spike Growth).</summary>
    public TerrainManipulationDefinition TerrainManipulation;

    // --- Stench ---
    /// <summary>
    /// Stench (Ex) (the ghast MM p.119, the troglodyte MM p.247): a save at the start of the bearer's acting turn or
    /// sickened (<see cref="StenchRules"/>; batch 16 step 14, CRE-031). Null: none. Cloned by <see cref="Clone"/> and every
    /// template's CopyDefinitionFields (CRE-023).
    /// </summary>
    public StenchDefinition Stench;

    // --- Spell-like abilities ---
    /// <summary>
    /// The creature's spell-like abilities (Sp, MM p.315; batch 16 step 15): each the spell it works like, its uses and
    /// its caster level (0 = Hit Dice). Granted with full uses at spawn (SpellLikeAbilityRules.GrantAll, DR1) and used
    /// through the one cast core as <see cref="CastSourceKind.SpellLike"/>. Null or empty: none. Cloned entry by entry by
    /// <see cref="Clone"/> and every template's CopyDefinitionFields (CRE-023); the skeleton and zombie templates clear it.
    /// </summary>
    public List<SpellLikeAbility> SpellLikeAbilities;

    // --- Moan/Babble aura ---
    /// <summary>Supernatural aura (Allip babble, Cloaker moan). Will save or affected.</summary>
    public AuraAbilityDefinition AuraAbility;

    // Template-afforded actions
    public bool GainsSmiteEvil;
    public bool GainsSmiteGood;

    /// <summary>
    /// The creature's race when it is a member of a PHB race or an MM subrace ("Dwarf", "Elf", "Halfling", "Half-Orc",
    /// "Human", "Drow", "Duergar", "Svirfneblin"; RaceDatabase names). The NPC gets that RaceData for its racial traits
    /// (RacialTraitRules.AttachNpcRace; CRE-038, CHR-019) while it is a humanoid; its ability scores, size and speed stay
    /// the entry's. Null for every other creature.
    /// </summary>
    public string RaceName;

    // Tags and feats
    public List<string> CreatureTags = new List<string>();
    public List<string> Feats = new List<string>();
    /// <summary>
    /// The racial bonus feats of the entry (the feats the MM marks with a superscript B), whether or not they are also in
    /// <see cref="Feats"/>. A druid in this form gains them, and only them of its feats (alter self, PHB p.197: "racial
    /// bonus feats" are physical qualities of the new form; WildShapeRules; CHR-020). Filled for the animals a druid of
    /// 1st-8th level may become.
    /// </summary>
    public List<string> BonusFeats = new List<string>();
    public string WeaponFocusChoice;

    /// <summary>
    /// The creature's skill ranks (skill name to ranks; CHR-067, combat basics step 10b). Ranks only, never the MM totals:
    /// the spawn adds the ability modifier, the size modifier on Hide, feats, the race's own bonuses and the armor check
    /// penalty (CharacterStats.GetSkillBonus). Filled from <see cref="MonsterSkillData"/> when the entry registers;
    /// NpcSkillRules.ApplyFromDefinition writes them into the creature's skills. A DMG NPC table row's class levels set
    /// them from the class's DMG sample (CreatureClassEngine).
    /// </summary>
    public Dictionary<string, int> SkillRanks = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The entry's unconditional racial skill bonuses from its MM text (a bugbear's +4 on Move Silently) that its
    /// <see cref="RaceName"/> race does not already give. The spawn records them in CharacterStats.Bonuses as
    /// BonusType.Racial (NpcSkillRules), never summed by hand.
    /// </summary>
    public Dictionary<string, int> RacialSkillBonuses = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The entry's conditional skill bonuses ("+8 on Hide in rocky areas", "+4 circumstance on Hide in wolf form"), each
    /// with its condition tag (<see cref="SkillBonusConditions"/>). Kept off the base total: the spawn copies them to
    /// CharacterStats.ConditionalSkillBonuses for the check that knows its setting (SkillSettingRules).
    /// </summary>
    public List<ConditionalSkillBonus> ConditionalSkillBonuses = new List<ConditionalSkillBonus>();

    // Optional spellcasting loadout for NPC AI casters.
    public List<string> KnownSpellIds = new List<string>();
    public List<string> PreparedSpellSlotIds = new List<string>();

    /// <summary>
    /// The spells a prepared caster prepares, as entries (batch 15 step 6, SPL-015): placed by PreparationPlan's maximum
    /// matching, then the rest filled by preference. Wins over <see cref="PreparedSpellSlotIds"/>, which is read by id.
    /// Cloned entry by entry (CRE-023): a spawn never shares a template's list.
    /// </summary>
    public List<PreparedSpellEntry> PreparedSpellEntries = new List<PreparedSpellEntry>();

    /// <summary>
    /// The loadout that wrote this definition's spell lists, domains and sample gear, or null: on a DMG class-levelled
    /// caster's spawn clone, set at spawn by <c>NpcSpellLoadoutBuilder.Apply</c> (batch 15 step 8, e.g. "dmg:cleric5");
    /// on the template of an MM innate caster, set by its definition (batch 15 step 9: "mm:drider", "mm:dark_naga",
    /// "mm:dragon_&lt;colour&gt;" or "dc1:sorcerer&lt;caster level&gt;"). CRE-023: copied by Clone and every
    /// CopyDefinitionFields; the skeleton and zombie templates, which drop the spells, clear it.
    /// </summary>
    public string SpellLoadoutId;

    /// <summary>
    /// True for an NPC's animal companion spawned beside it (a DMG row's "(with crocodile)", batch 15 step 8, DC8): part
    /// of that NPC's CR, so it earns no XP of its own and adds nothing to the encounter's EL (DMG p.116-117: the
    /// lizardfolk druid 5 is CR 6 and its crocodile companion's block reads CR "--"; delegated RAW reading, RULES_COVERAGE
    /// 4.1, 2026-11-30). Set only on a spawn clone (CRE-023: copied by Clone and every CopyDefinitionFields).
    /// </summary>
    public bool CompanionOfNpc;

    /// <summary>
    /// A cleric's two domains (PHB p.32), copied to <see cref="CharacterStats.ChosenDomains"/> at spawn so the shared
    /// <c>SpellcastingComponent</c> gives the NPC its domain slots, and the stats their domain caster-level bonuses, as
    /// for a PC (CRE-062). Activated granted powers have no AI executor and the other granted powers are partial
    /// (CHR-070). An alignment domain must match the cleric's alignment (PHB p.32); nothing checks it yet (CHR-078).
    /// </summary>
    public List<string> ClericDomains = new List<string>();

    /// <summary>
    /// The spontaneous casting a cleric neutral on the good-evil axis chose (PHB p.32: such a cleric converts into cure
    /// or inflict spells, as the player chooses). <see cref="SpontaneousCastingType.None"/> is not a RAW state for a
    /// neutral cleric: it is a data error (the cleric converts nothing, the spawn logs a warning and
    /// CreatureProgressionTests fails on a database entry left so); no entry or generator sets this yet, because no
    /// neutral cleric entry exists (CHR-070). A good cleric always converts into cure spells and an evil one into inflict spells, whatever this
    /// says (GameManager.ApplyNpcSpontaneousCasting; CHR-070). Read at spawn only for a creature with cleric levels.
    /// </summary>
    public SpontaneousCastingType ClericSpontaneousChoice = SpontaneousCastingType.None;

    /// <summary>
    /// The class a creature casts spells as without having its levels (MM p.68-69: a true dragon "casts spells as a
    /// sorcerer" of a caster level set by its age), or null. With <see cref="InnateCasterLevel"/> above 0 the spawn gives
    /// the creature a caster-level entry of that class (GameManager.InitializeNPCFromDefinition), which adds no BAB,
    /// saves, Hit Dice or character level (CharacterStats.InnateSpellcastingClass; CRE-004, CRE-016).
    /// </summary>
    public string InnateSpellcastingClass;

    /// <summary>The caster level of <see cref="InnateSpellcastingClass"/> (MM p.68-69 for a dragon's age); 0: none.</summary>
    public int InnateCasterLevel;

    /// <summary>
    /// A ranger's combat style (PHB p.48), copied to the creature at spawn by <see cref="RangerRules.ApplyNpcChoices"/>.
    /// None: the DMG p.122 sample NPC ranger's choice (archery). Read only for a creature with ranger levels (CHR-020).
    /// </summary>
    public RangerCombatStyle RangerStyle = RangerCombatStyle.None;

    /// <summary>
    /// A ranger's favored enemies with their bonuses (PHB p.47, Table 3-14 names), copied at spawn by
    /// <see cref="RangerRules.ApplyNpcChoices"/>. Empty: the DMG p.122 sample NPC ranger's choices (elves, then humans
    /// with +2 more on elves). Read only for a creature with ranger levels (CHR-020).
    /// </summary>
    public List<FavoredEnemyEntry> RangerFavoredEnemies = new List<FavoredEnemyEntry>();

    // Optional descriptive traits surfaced in tooltips/UI (e.g., "Darkvision 60 ft", "Smite Evil 1/day").
    public List<string> SpecialAbilities = new List<string>();

    // Runtime template descriptors: every template this creature has, whether still to be applied at spawn (a request
    // such as fiendish_wolf's "fiendish") or already folded into these statistics.
    public List<string> AppliedTemplateIds = new List<string>();

    /// <summary>
    /// Templates whose changes are already in this definition's statistics (a factory-built skeleton, zombie or
    /// lycanthrope entry, or a definition that went through <see cref="CreatureTemplateRegistry.ApplyTemplatesClone"/>).
    /// The registry skips them, so a template is added to a creature once (MM p.291, p.293; CRE-001).
    /// </summary>
    public List<string> BakedTemplateIds = new List<string>();

    /// <summary>
    /// Source template identifier (e.g., "Fighter_10") for spell auto-update system.
    /// Set by QuickSpawnSystem.CreateFromTemplate() to track which DMG template
    /// was used to create this NPC. Used by TemplateSpellUpdater to re-validate
    /// spells when new ones are implemented in SpellDatabase.
    /// </summary>
    public string SourceTemplateId;

    // Equipment
    public List<EquipmentSlotPair> EquipmentIds = new List<EquipmentSlotPair>();
    public List<string> BackpackItemIds = new List<string>();

    // --- Weapon and armor proficiency (CHR-072; applied by CreatureProficiency.ApplyFromDefinition) ---
    // Every weapon in EquipmentIds and BackpackItemIds, and the armor in the Armor slot, count as described in the
    // entry; the fields below add what the MM entry names but the definition does not carry as an item.

    /// <summary>
    /// Item ids of weapons the MM entry names that the definition does not carry (the troglodyte's club
    /// and javelin). The creature is proficient with them.
    /// </summary>
    public List<string> EntryWeaponIds = new List<string>();

    /// <summary>
    /// The heaviest armor the MM entry describes the creature wearing when the definition does not carry it.
    /// None when the entry names no armor beyond what it carries.
    /// </summary>
    public ArmorCategory EntryArmorCategory = ArmorCategory.None;

    /// <summary>Shield proficiency from a racial trait in the entry, without armor proficiency (lizardfolk, MM p.169).</summary>
    public bool EntryShieldProficiency;

    /// <summary>
    /// Generally humanoid in form: an aberration, elemental or dragon of that shape is proficient with all simple
    /// weapons and the weapons in its entry (MM p.305, p.308), a construct with the weapons in its entry only (MM p.307).
    /// Without it these types use natural weapons only.
    /// </summary>
    public bool IsHumanoidForm;

    /// <summary>
    /// The creature keeps humanoid racial Hit Dice beside real class levels: a gnoll, bugbear, lizardfolk or troglodyte
    /// (more than 1 racial HD, MM p.310) given a class by <see cref="CreatureClassEngine.ApplyClassToDefinition"/>. Its
    /// racial HD still carry the humanoid type's simple weapons, worn armor and entry weapons (CHR-072). False for a
    /// 1-HD humanoid, whose class level replaces its racial HD.
    /// </summary>
    public bool HasRacialHumanoidHitDice;

    /// <summary>
    /// The first Hit Die in <see cref="BaseHitDieHP"/> is at its maximum: set by
    /// <see cref="CreatureClassEngine.ApplyClassToDefinition"/> when a PC class replaces a 1-HD humanoid's Hit Die (the
    /// first class die), or when an elite DMG-table "NPC" row keeps its racial Hit Dice (the first racial die). DMG p.110:
    /// an elite character's first Hit Die is the maximum; DMG-table NPC rows are elite, NPC classes are average
    /// (delegated RAW readings 2026-10-14, CRE-058). Every
    /// other die of a total is averaged (MM totals average every die), so further class levels continue the averaged
    /// pool without it (<see cref="CreatureClassEngine.AveragedHalfPointDice"/>; owner interpretation 2026-10-11, CRE-041).
    /// </summary>
    public bool FirstHitDieMaximized;

    /// <summary>
    /// True when <see cref="CharacterClass"/> only stands in for racial Hit Dice (CRE-024), so it grants no class
    /// proficiency, BAB or saves; false when the levels are real class levels. Null derives it: an empty class, a class
    /// name with no registered definition (noble_djinni's "Outsider"), or a Warrior class on a creature that is not a
    /// humanoid, is a stand-in. Humanoids with more than 1 racial Hit Die (gnoll, bugbear, lizardfolk, troglodyte;
    /// MM p.310) set it to true, since a 1-HD humanoid's level is a real warrior level.
    /// <see cref="CreatureClassEngine.ApplyClassToDefinition"/> sets it to false.
    /// </summary>
    public bool? ClassLevelsAreRacialHitDice;

    /// <summary>Resolves <see cref="ClassLevelsAreRacialHitDice"/> (see there).</summary>
    public bool ResolveClassLevelsAreRacialHitDice()
    {
        if (ClassLevelsAreRacialHitDice.HasValue)
            return ClassLevelsAreRacialHitDice.Value;
        if (string.IsNullOrWhiteSpace(CharacterClass))
            return true;
        if (!ClassRegistry.TryGetClass(CharacterClass, out _))
            return true;
        if (!string.Equals(CharacterClass, "Warrior", System.StringComparison.OrdinalIgnoreCase))
            return false;
        return !(CreatureTypeProgressionDatabase.TryParseCreatureType(CreatureType, out CreatureTypeId type)
                 && type == CreatureTypeId.Humanoid);
    }

    /// <summary>
    /// The class name that only stands in for racial Hit Dice (<see cref="ResolveClassLevelsAreRacialHitDice"/>): the
    /// definition's class, or "Fighter" for an empty one (the CharacterStats fallback class); null when the levels are
    /// real. CharacterStats.RacialHitDiceStandInClass takes this value, so the stand-in grants no BAB, saves or proficiency.
    /// </summary>
    public string ResolveRacialHitDiceStandInClass()
    {
        if (!ResolveClassLevelsAreRacialHitDice())
            return null;
        return string.IsNullOrWhiteSpace(CharacterClass) ? "Fighter" : CharacterClass;
    }

    /// <summary>Total Hit Dice of the creature: <see cref="HitDice"/>, else <see cref="Level"/>, at least 1.</summary>
    public int ResolveTotalHitDice()
    {
        return System.Math.Max(1, HitDice > 0 ? HitDice : Level);
    }

    /// <summary>
    /// Racial Hit Dice: the Hit Dice that follow the creature type's progressions (MM Table 4-1, p.290) rather than a
    /// class. All of them when the class only stands in for racial HD (<see cref="ResolveClassLevelsAreRacialHitDice"/>);
    /// otherwise the total less the real class levels (<see cref="Level"/> of <see cref="CharacterClass"/>), so 0 for a
    /// 1-HD humanoid or a classed human (MM p.310) and the monster's own HD for a monster given class levels by
    /// <see cref="CreatureClassEngine.ApplyClassToDefinition"/> (CRE-004).
    /// </summary>
    public int ResolveRacialHitDice()
    {
        int total = ResolveTotalHitDice();
        if (ResolveClassLevelsAreRacialHitDice())
            return total;
        return System.Math.Max(0, total - System.Math.Max(0, Level));
    }

    // Team/control flags
    public bool IsAlly = false;
    public bool IsControllable = false;

    // AI
    public NPCAIBehavior AIBehavior = NPCAIBehavior.AggressiveMelee;
    public NPCAIProfileArchetype AIProfileArchetype = NPCAIProfileArchetype.None;
    /// <summary>Optional explicit enemy character name this NPC should prioritize.</summary>
    public string AITargetPriority;
    // null = use AI profile default, true/false = force this individual NPC behavior.
    public bool? UseCoupDeGrace;
    /// <summary>
    /// Optional weighted personality traits, "Id:weight" entries split by ',' (for example "Cowardly:0.6,Healer:0.4";
    /// batch 14 step 4, docs/designs/personalities_batch14.md). Null or empty: the creature plays as its Role alone.
    /// GameManager.InitializeNPCFromDefinition builds CharacterController.Personality from it through
    /// DND35.AI.Personality.PersonalityFactory. An AI choice, never a rule. Copied by <see cref="Clone"/> (an immutable
    /// string) and by each in-place template's CopyDefinitionFields (CRE-023).
    /// </summary>
    public string AIPersonality;

    /// <summary>
    /// True for an entry that exists for the test presets and is no book creature: the encounter builder's list leaves it
    /// out (CustomEncounterBuilderUI.IsTestCreature). No rule reads it. Copied by <see cref="Clone"/> and by each in-place
    /// template's CopyDefinitionFields (CRE-023).
    /// </summary>
    public bool IsTestFixture;

    // Visuals
    public Color SpriteColor = Color.white;
    public Color PanelColor = new Color(0.4f, 0.1f, 0.1f, 0.85f);
    public Color NameColor = new Color(1f, 0.4f, 0.4f);

    /// <summary>
    /// Deep-clone this definition so spawn-time template mutation never edits the shared database entry.
    /// </summary>
    public NPCDefinition Clone()
    {
        NPCDefinition clone = (NPCDefinition)MemberwiseClone();

        clone.NaturalAttacks = new List<NaturalAttackDefinition>();
        if (NaturalAttacks != null)
        {
            for (int i = 0; i < NaturalAttacks.Count; i++)
            {
                NaturalAttackDefinition attack = NaturalAttacks[i];
                if (attack == null) continue;
                clone.NaturalAttacks.Add(attack.Clone());
            }
        }

        clone.RakeAttack = RakeAttack?.Clone();
        clone.Senses = Senses != null ? Senses.Clone() : new CreatureSenses();

        clone.DamageResistances = new List<DamageResistanceEntry>();
        if (DamageResistances != null)
        {
            for (int i = 0; i < DamageResistances.Count; i++)
            {
                DamageResistanceEntry entry = DamageResistances[i];
                if (entry == null) continue;
                clone.DamageResistances.Add(new DamageResistanceEntry { Type = entry.Type, Amount = entry.Amount });
            }
        }

        clone.DamageImmunities = DamageImmunities != null
            ? new List<DamageType>(DamageImmunities)
            : new List<DamageType>();
        clone.Immunities = Immunities != null ? Immunities.Clone() : new CreatureImmunities();
        clone.IsMindless = IsMindless;
        clone.IsSingleActionsOnly = IsSingleActionsOnly;
        clone.IsSwarm = IsSwarm;
        clone.IsExceptionallyStable = IsExceptionallyStable;
        clone.Beheading = Beheading;
        clone.ImprovedGrabMaxTargetSize = ImprovedGrabMaxTargetSize;
        clone.SwarmTraits = SwarmTraits != null
            ? SwarmTraits.Clone()
            : new SwarmTraits();
        clone.CanMakeAttacksOfOpportunity = CanMakeAttacksOfOpportunity;
        clone.RegenerationAmount = RegenerationAmount;
        clone.RegenerationSuppressedBy = RegenerationSuppressedBy;
        clone.RaceName = RaceName;
        clone.CreatureTags = CreatureTags != null
            ? new List<string>(CreatureTags)
            : new List<string>();
        clone.Feats = Feats != null
            ? new List<string>(Feats)
            : new List<string>();
        clone.BonusFeats = BonusFeats != null
            ? new List<string>(BonusFeats)
            : new List<string>();
        // Skills (CHR-067): a spawn or template never shares the template's dictionaries (CRE-023).
        clone.SkillRanks = CloneSkillMap(SkillRanks);
        clone.RacialSkillBonuses = CloneSkillMap(RacialSkillBonuses);
        clone.ConditionalSkillBonuses = ConditionalSkillBonus.CloneList(ConditionalSkillBonuses);
        clone.KnownSpellIds = KnownSpellIds != null
            ? new List<string>(KnownSpellIds)
            : new List<string>();
        clone.PreparedSpellSlotIds = PreparedSpellSlotIds != null
            ? new List<string>(PreparedSpellSlotIds)
            : new List<string>();
        clone.PreparedSpellEntries = new List<PreparedSpellEntry>();
        if (PreparedSpellEntries != null)
        {
            foreach (PreparedSpellEntry entry in PreparedSpellEntries)
            {
                if (entry != null)
                    clone.PreparedSpellEntries.Add(entry.Clone());
            }
        }
        clone.ClericDomains = ClericDomains != null
            ? new List<string>(ClericDomains)
            : new List<string>();
        clone.ClericSpontaneousChoice = ClericSpontaneousChoice;
        clone.SpellLoadoutId = SpellLoadoutId;
        clone.CompanionOfNpc = CompanionOfNpc;
        clone.InnateSpellcastingClass = InnateSpellcastingClass;
        clone.InnateCasterLevel = InnateCasterLevel;
        clone.RangerStyle = RangerStyle;
        clone.RangerFavoredEnemies = CloneFavoredEnemies(RangerFavoredEnemies);
        clone.SpecialAbilities = SpecialAbilities != null
            ? new List<string>(SpecialAbilities)
            : new List<string>();
        clone.AppliedTemplateIds = AppliedTemplateIds != null
            ? new List<string>(AppliedTemplateIds)
            : new List<string>();
        clone.BakedTemplateIds = BakedTemplateIds != null
            ? new List<string>(BakedTemplateIds)
            : new List<string>();
        clone.SourceTemplateId = SourceTemplateId;

        clone.EquipmentIds = new List<EquipmentSlotPair>();
        if (EquipmentIds != null)
        {
            for (int i = 0; i < EquipmentIds.Count; i++)
            {
                EquipmentSlotPair eq = EquipmentIds[i];
                if (eq == null) continue;
                clone.EquipmentIds.Add(new EquipmentSlotPair(eq.ItemId, eq.Slot));
            }
        }

        clone.BackpackItemIds = BackpackItemIds != null
            ? new List<string>(BackpackItemIds)
            : new List<string>();
        clone.EntryWeaponIds = EntryWeaponIds != null
            ? new List<string>(EntryWeaponIds)
            : new List<string>();
        clone.EntryArmorCategory = EntryArmorCategory;
        clone.EntryShieldProficiency = EntryShieldProficiency;
        clone.IsHumanoidForm = IsHumanoidForm;
        clone.ClassLevelsAreRacialHitDice = ClassLevelsAreRacialHitDice;
        clone.HasRacialHumanoidHitDice = HasRacialHumanoidHitDice;
        clone.FirstHitDieMaximized = FirstHitDieMaximized;

        // Deep-clone monster special ability definitions
        clone.BreathModes = CloneBreathModes(BreathModes);
        clone.FrightfulPresence = FrightfulPresence?.Clone();
        clone.Engulf = Engulf?.Clone();
        clone.AuraAbility = AuraAbility?.Clone();
        clone.Stench = Stench?.Clone();
        clone.SpellLikeAbilities = SpellLikeAbility.CloneList(SpellLikeAbilities);
        clone.BloodDrain = BloodDrain?.Clone();

        return clone;
    }

    /// <summary>A deep copy of a favored enemy list (entries are mutable; CRE-023).</summary>
    public static List<FavoredEnemyEntry> CloneFavoredEnemies(List<FavoredEnemyEntry> source)
    {
        var copy = new List<FavoredEnemyEntry>();
        if (source == null)
            return copy;
        for (int i = 0; i < source.Count; i++)
        {
            if (source[i] != null)
                copy.Add(new FavoredEnemyEntry(source[i].CreatureType, source[i].Bonus));
        }
        return copy;
    }

    /// <summary>A copy of a skill-name map (<see cref="SkillRanks"/>, <see cref="RacialSkillBonuses"/>), case-insensitive.</summary>
    public static Dictionary<string, int> CloneSkillMap(Dictionary<string, int> source)
        => source != null
            ? new Dictionary<string, int>(source, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
}

[System.Serializable]
public class EncounterPreset
{
    public string Id;
    public string DisplayName;
    public string Description;
    public List<string> NPCIds = new List<string>();

    public EncounterPreset(string id, string displayName, string description, List<string> npcIds)
    {
        Id = id;
        DisplayName = displayName;
        Description = description;
        NPCIds = npcIds ?? new List<string>();
    }
}
/// <summary>
/// Pairs an item ID with the slot it should be equipped to.
/// </summary>
[System.Serializable]
public class EquipmentSlotPair
{
    public string ItemId;
    public EquipSlot Slot;

    public EquipmentSlotPair(string itemId, EquipSlot slot)
    {
        ItemId = itemId;
        Slot = slot;
    }
}

/// <summary>
/// Runtime AI profile archetypes used to instantiate specialized AIProfile objects.
/// </summary>
public enum NPCAIProfileArchetype
{
    None,
    Animal,
    Humanoid,
    Berserk,
    Grappler,
    Ranged,
    Healer,
    Spellcaster,
    Evoker,
    Abjurer,
    Necromancer,
    UndeadMindless,
    Swarm,
    IndiscriminateSwarm,
    Dragon,
    Brute,
    Caster,
    Undead,
    UndeadTactical,
    UndeadBrute,
    UndeadIncorporeal,
    Vampire,
    Lich
}

/// <summary>
/// AI behavior archetypes that influence how an NPC acts during its turn.
/// The GameManager NPC AI coroutine uses this as fallback movement/attack behavior.
/// </summary>
public enum NPCAIBehavior
{
    /// <summary>Move directly toward closest PC and attack in melee.</summary>
    AggressiveMelee,

    /// <summary>Stay at range, shoot with ranged weapon. Retreat if enemies get close.</summary>
    RangedKiter,

    /// <summary>Advance cautiously, use Combat Expertise for extra AC, hold position.</summary>
    DefensiveMelee,

    /// <summary>Prefer ranged attacks, switch to melee only when forced.</summary>
    Ranged
}

/// <summary>
/// Difficulty labels for DMG-style random encounters.
/// </summary>
public enum RandomEncounterDifficulty
{
    Easy,
    Average,
    Challenging,
    Hard,
    Epic
}

/// <summary>
/// Utility helpers for D&D 3.5e Challenge Rating parsing/formatting and
/// encounter difficulty estimation.
/// </summary>
public static class ChallengeRatingUtils
{
    private static readonly Dictionary<string, float> FractionToValue = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase)
    {
        { "1/10", 0.1f },
        { "1/8", 0.125f },
        { "1/6", 1f / 6f },
        { "1/4", 0.25f },
        { "1/3", 1f / 3f },
        { "1/2", 0.5f }
    };

    private static readonly List<(float Value, string Label)> DisplayOrder = new List<(float, string)>
    {
        (0.1f, "1/10"),
        (0.125f, "1/8"),
        (1f / 6f, "1/6"),
        (0.25f, "1/4"),
        (1f / 3f, "1/3"),
        (0.5f, "1/2")
    };

    // DMG 3.5e XP table (CR/EL 1-20 + common fractions).
    private static readonly Dictionary<float, int> CrToXp = new Dictionary<float, int>
    {
        { 0.1f, 15 },
        { 0.125f, 25 },
        { 1f / 6f, 35 },
        { 0.25f, 75 },
        { 1f / 3f, 100 },
        { 0.5f, 150 },
        { 1f, 300 },
        { 2f, 600 },
        { 3f, 900 },
        { 4f, 1200 },
        { 5f, 1600 },
        { 6f, 2400 },
        { 7f, 3200 },
        { 8f, 4800 },
        { 9f, 6400 },
        { 10f, 9600 },
        { 11f, 12800 },
        { 12f, 19200 },
        { 13f, 25600 },
        { 14f, 38400 },
        { 15f, 51200 },
        { 16f, 76800 },
        { 17f, 102400 },
        { 18f, 153600 },
        { 19f, 204800 },
        { 20f, 307200 }
    };

    public static bool TryParse(string challengeRating, out float value)
    {
        value = 0f;
        if (string.IsNullOrWhiteSpace(challengeRating))
            return false;

        string normalized = challengeRating.Trim();
        if (FractionToValue.TryGetValue(normalized, out float fractionValue))
        {
            value = fractionValue;
            return true;
        }

        if (float.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
        {
            value = Mathf.Max(0f, parsed);
            return true;
        }

        return false;
    }

    public static string Format(string challengeRating)
    {
        if (!TryParse(challengeRating, out float parsed))
            return "—";

        return Format(parsed);
    }

    public static string Format(float value)
    {
        if (value <= 0f)
            return "0";

        for (int i = 0; i < DisplayOrder.Count; i++)
        {
            if (Mathf.Abs(value - DisplayOrder[i].Value) < 0.0001f)
                return DisplayOrder[i].Label;
        }

        if (Mathf.Abs(value - Mathf.Round(value)) < 0.0001f)
            return Mathf.RoundToInt(value).ToString(CultureInfo.InvariantCulture);

        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    public static int CalculateAPL(IList<int> partyLevels, int partySize)
    {
        if (partyLevels == null || partyLevels.Count == 0)
            return 1;

        int total = 0;
        int counted = 0;
        for (int i = 0; i < partyLevels.Count; i++)
        {
            total += Mathf.Max(1, partyLevels[i]);
            counted++;
        }

        if (counted == 0)
            return 1;

        int apl = Mathf.Max(1, Mathf.RoundToInt((float)total / counted));

        int effectivePartySize = partySize > 0 ? partySize : counted;
        if (effectivePartySize < 4)
            apl = Mathf.Max(1, apl - 1);
        else if (effectivePartySize > 6)
            apl += 1;

        return Mathf.Max(1, apl);
    }

    public static int GetTargetELForDifficulty(int apl, RandomEncounterDifficulty difficulty)
    {
        int clampedApl = Mathf.Max(1, apl);
        int offset = 0;
        switch (difficulty)
        {
            case RandomEncounterDifficulty.Easy:
                offset = -1;
                break;
            case RandomEncounterDifficulty.Average:
                offset = 0;
                break;
            case RandomEncounterDifficulty.Challenging:
                offset = 1;
                break;
            case RandomEncounterDifficulty.Hard:
                offset = 2;
                break;
            case RandomEncounterDifficulty.Epic:
                offset = 3;
                break;
            default:
                offset = 0;
                break;
        }

        return Mathf.Max(1, clampedApl + offset);
    }

    public static int GetXpForCr(float cr)
    {
        if (CrToXp.TryGetValue(cr, out int xp))
            return xp;

        // Fallback for non-table CR values: nearest known CR.
        float nearest = 1f;
        float bestDelta = float.MaxValue;
        foreach (var kv in CrToXp)
        {
            float delta = Mathf.Abs(kv.Key - cr);
            if (delta < bestDelta)
            {
                bestDelta = delta;
                nearest = kv.Key;
            }
        }

        return CrToXp[nearest];
    }

    public static int GetXpForEL(float el)
    {
        return GetXpForCr(el);
    }

    public static float GetEquivalentCrForTotalXp(int totalXp)
    {
        if (totalXp <= 0)
            return 0f;

        float bestCr = 0.5f;
        int bestXp = int.MaxValue;
        foreach (var kv in CrToXp)
        {
            if (kv.Value >= totalXp && kv.Value < bestXp)
            {
                bestXp = kv.Value;
                bestCr = kv.Key;
            }
        }

        if (bestXp == int.MaxValue)
            return 20f;

        return bestCr;
    }

    public static float GetEquivalentELForTotalXp(int totalXp)
    {
        return GetEquivalentCrForTotalXp(totalXp);
    }

    /// <summary>
    /// DMG 3.5 same-CR group rule:
    /// 1 creature = CR
    /// 2 = CR+2, 3-4 = CR+3, 5-8 = CR+4, 9-16 = CR+5, etc.
    /// </summary>
    public static float GetELForSameCrGroup(float creatureCr, int count)
    {
        if (count <= 0)
            return 0f;

        if (count == 1)
            return creatureCr;

        // Equivalent compact form of DMG doubling table.
        int bonus = 1 + Mathf.CeilToInt(Mathf.Log(count, 2f));
        return creatureCr + bonus;
    }

    public static float CalculateEncounterEL(IList<float> creatureCrs)
    {
        if (creatureCrs == null || creatureCrs.Count == 0)
            return 0f;

        bool allSame = true;
        float first = creatureCrs[0];
        for (int i = 1; i < creatureCrs.Count; i++)
        {
            if (Mathf.Abs(creatureCrs[i] - first) > 0.0001f)
            {
                allSame = false;
                break;
            }
        }

        if (allSame)
            return GetELForSameCrGroup(first, creatureCrs.Count);

        int totalXp = 0;
        for (int i = 0; i < creatureCrs.Count; i++)
            totalXp += GetXpForCr(creatureCrs[i]);

        return GetEquivalentELForTotalXp(totalXp);
    }

    public static EncounterDifficultySummary CalculateEncounterDifficulty(EncounterPreset preset, int partyAverageLevel)
    {
        int totalXp = 0;
        int creatureCount = 0;

        if (preset?.NPCIds != null)
        {
            for (int i = 0; i < preset.NPCIds.Count; i++)
            {
                NPCDefinition def = NPCDatabase.Get(preset.NPCIds[i]);
                // An NPC's companion is in the NPC's CR and adds nothing to the EL (batch 15 step 8, DC8).
                if (def == null || def.CompanionOfNpc || !TryParse(def.ChallengeRating, out float crValue))
                    continue;

                totalXp += GetXpForCr(crValue);
                creatureCount++;
            }
        }

        float equivalentCr = GetEquivalentCrForTotalXp(totalXp);
        int apl = Mathf.Max(1, partyAverageLevel);
        float delta = equivalentCr - apl;

        string tier;
        if (delta <= -2f) tier = "Easy";
        else if (delta <= -0.5f) tier = "Moderate";
        else if (delta <= 0.5f) tier = "Challenging";
        else if (delta <= 2f) tier = "Hard";
        else tier = "Deadly";

        return new EncounterDifficultySummary
        {
            CreatureCount = creatureCount,
            TotalXp = totalXp,
            EquivalentCR = equivalentCr,
            DifficultyTier = tier,
            PartyAverageLevel = apl
        };
    }
}

public struct EncounterDifficultySummary
{
    public int CreatureCount;
    public int TotalXp;
    public float EquivalentCR;
    public string DifficultyTier;
    public int PartyAverageLevel;

    public string BuildDisplayLine()
    {
        return $"CR {ChallengeRatingUtils.Format(EquivalentCR)} • XP {TotalXp} • {DifficultyTier} vs APL {PartyAverageLevel}";
    }
}
