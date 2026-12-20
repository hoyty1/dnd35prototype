using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Listen, Spot, Hide and Move Silently ranks of the in-scope creatures, read from their MM entries (CHR-067, combat
/// basics step 10b: creatures A-L by id; M-Z, the true dragons and the summons' templates follow in step 10c; the other
/// MM skills in batch 19). Owner answer Q1 (2026-12-02): the creatures get their MM skills; never cut or shrink this data.
/// <list type="bullet">
/// <item>Ranks, never totals: ranks = the MM total minus the ability modifier, the size modifier (Hide), the racial and
/// feat bonuses (Alertness, Stealthy, Skill Focus) and the armor check penalty of the entry's armor, all by the entry's own
/// numbers. <see cref="CharacterStats.GetSkillBonus"/> adds every one of those terms back at the check, so none is
/// stored twice. A rank the MM arithmetic would make negative is 0 (duergar, ghost; listed in MmSkillTotalsTests).</item>
/// <item><see cref="Entry.RacialBonuses"/> holds the entry's unconditional racial bonuses that its race
/// (<see cref="NPCDefinition.RaceName"/>, RaceDatabase) does not already give; the spawn records them as
/// <see cref="BonusType.Racial"/> in CharacterStats.Bonuses (NpcSkillRules).</item>
/// <item><see cref="Entry.Conditional"/> holds the bonuses the MM gives only in some terrain, light or form (marked with
/// an asterisk and left out of the printed total), with a <see cref="SkillBonusConditions"/> tag.</item>
/// <item>A creature with class levels takes its class's DMG chapter 4 sample: the MM 1st-level warriors their MM lines
/// (the entries below), a DMG encounter table NPC row and a DMG table human class entry (human_monk_3/5/7) the sample of
/// its class, scaled to its level (<see cref="DmgNpcSampleRanks"/>; delegated RAW readings 2026-12-19,
/// RULES_COVERAGE 4.1).</item>
/// <item>The in-scope A-L creatures without a line here print none of the four skills: black pudding, flesh golem,
/// gelatinous cube, the giant bombardier, fire and stag beetles, the giant worker ant, gray ooze and lemure (mindless or
/// "Skills: --"), the lizardfolk (Balance, Jump and Swim only, MM p.169) and the human paladins 3, 5 and 7 (the DMG p.118
/// paladin sample takes Concentration, Heal and Ride only). MmSkillTotalsTests checks that every A-L id of the DMG tables
/// and the summon lists is here or in that list.</item>
/// </list>
/// The text is a summary of the books' numbers; the books' wording is not copied.
/// </summary>
public static class MonsterSkillData
{
    /// <summary>One creature's four-skill data.</summary>
    public sealed class Entry
    {
        public string NpcId;
        /// <summary>The page the line was read from ("MM p.29", "DMG p.118").</summary>
        public string Source;
        public readonly Dictionary<string, int> Ranks = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, int> RacialBonuses = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public readonly List<ConditionalSkillBonus> Conditional = new List<ConditionalSkillBonus>();

        /// <summary>An unconditional racial bonus of the entry's text.</summary>
        public Entry Racial(string skill, int value)
        {
            RacialBonuses[skill] = value;
            return this;
        }

        /// <summary>A conditional bonus, kept off the total.</summary>
        public Entry When(string skill, int value, BonusType type, string condition, int page)
        {
            Conditional.Add(new ConditionalSkillBonus(skill, value, type, condition, page));
            return this;
        }
    }

    private static Dictionary<string, Entry> _entries;

    /// <summary>Every creature with data.</summary>
    public static IEnumerable<Entry> Entries
    {
        get { EnsureBuilt(); return _entries.Values; }
    }

    /// <summary>The entry of <paramref name="npcId"/>, or null.</summary>
    public static Entry Get(string npcId)
    {
        EnsureBuilt();
        return npcId != null && _entries.TryGetValue(npcId, out Entry e) ? e : null;
    }

    /// <summary>
    /// Gives <paramref name="def"/> its data when it has an entry and no ranks of its own yet (NPCDatabase.Register).
    /// Fresh copies: a definition never shares this table's dictionaries (CRE-023). Returns true when it gave them.
    /// </summary>
    public static bool ApplyTo(NPCDefinition def)
    {
        if (def == null || string.IsNullOrEmpty(def.Id))
            return false;
        Entry e = Get(def.Id);
        if (e == null || (def.SkillRanks != null && def.SkillRanks.Count > 0))
            return false;
        def.SkillRanks = NPCDefinition.CloneSkillMap(e.Ranks);
        def.RacialSkillBonuses = NPCDefinition.CloneSkillMap(e.RacialBonuses);
        def.ConditionalSkillBonuses = ConditionalSkillBonus.CloneList(e.Conditional);
        return true;
    }

    /// <summary>
    /// The four-skill ranks of the DMG chapter 4 sample NPC of <paramref name="className"/> (DMG p.112-125) at
    /// <paramref name="classLevel"/>, derived from the 5th-level sample's printed totals by its own terms, or null for a
    /// class without a sample read here. Delegated RAW reading 2026-12-19 (RULES_COVERAGE 4.1): a DMG encounter table
    /// row's "5th-level NPC" of a class (DMG p.97-101) takes that class's sample skill line, as the DMG builds its NPCs
    /// from these samples (DMG p.110-111). The samples: barbarian (half-orc, p.112: Listen +7), cleric (human, p.114:
    /// Listen +11, read as +7: Listen is a cleric cross-class skill, so 4 ranks is the 5th-level maximum, PHB p.62, and
    /// the sample's 8 points left after Concentration and Spellcraft buy exactly 4 cross-class ranks), druid (lizardfolk,
    /// p.115: none of the four), fighter (hobgoblin, p.117: Move Silently -1 in full plate and a heavy steel shield),
    /// monk (human, p.118: Hide +10), rogue (goblin, p.123: Hide +20, Listen +8, Move Silently +12, Spot +8; Hide capped
    /// at 8 ranks, the 5th-level maximum, PHB p.62) and sorcerer (kobold, p.124: none of the four take ranks; its Hide,
    /// Listen and Spot totals are size, ability and Alertness alone).
    /// <para>Delegated RAW reading 2026-12-19 (RULES_COVERAGE 4.1): at another level the class keeps the sample's picks in
    /// the same share of the maximum rank, rank x (level + 3) / 8 rounded down (PHB p.62: the maximum is level + 3), so a
    /// pick at the maximum stays at the maximum (monk Hide 6 at 3rd level and 10 at 7th; the DMG p.118 15th-level monk
    /// also has Hide at the maximum).</para>
    /// </summary>
    public static Dictionary<string, int> DmgNpcSampleRanks(string className, int classLevel)
    {
        if (classLevel < 1 || string.IsNullOrEmpty(className))
            return null;
        var ranks = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        switch (className)
        {
            case "Barbarian": ranks["Listen"] = 6; break;
            case "Cleric": ranks["Listen"] = 4; break;
            case "Druid": break;
            case "Fighter": ranks["Move Silently"] = 1; break;
            case "Monk": ranks["Hide"] = 8; break;
            case "Rogue": ranks["Hide"] = 8; ranks["Listen"] = 8; ranks["Move Silently"] = 4; ranks["Spot"] = 8; break;
            case "Sorcerer": break;
            default: return null;
        }
        if (classLevel == 5)
            return ranks;
        var scaled = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, int> kvp in ranks)
            scaled[kvp.Key] = kvp.Value * (classLevel + 3) / 8;
        return scaled;
    }

    /// <summary>One skill's rank of <see cref="DmgNpcSampleRanks"/> (0 when the sample has none).</summary>
    public static int DmgNpcSampleRank(string className, int classLevel, string skill)
    {
        Dictionary<string, int> ranks = DmgNpcSampleRanks(className, classLevel);
        return ranks != null && ranks.TryGetValue(skill, out int r) ? r : 0;
    }

    private static Entry Add(string id, string source, int? hide = null, int? listen = null, int? moveSilently = null, int? spot = null)
    {
        var e = new Entry { NpcId = id, Source = source };
        if (hide.HasValue) e.Ranks["Hide"] = hide.Value;
        if (listen.HasValue) e.Ranks["Listen"] = listen.Value;
        if (moveSilently.HasValue) e.Ranks["Move Silently"] = moveSilently.Value;
        if (spot.HasValue) e.Ranks["Spot"] = spot.Value;
        if (_entries.ContainsKey(id))
            Debug.LogWarning($"[MonsterSkillData] duplicate entry '{id}'.");
        _entries[id] = e;
        return e;
    }

    private static void EnsureBuilt()
    {
        if (_entries != null)
            return;
        _entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        Build();
    }

    // Ranks by MM entry (A-L). A templated summon (celestial lion, fiendish dire rat) keeps its base animal's ranks
    // (MM p.31, p.108: the templates change no skills); the MM sample blocks are read directly.
    private static void Build()
    {
        Add("aboleth", "MM p.9", listen: 11, spot: 11);
        Add("air_mephit", "MM p.181", hide: 6, listen: 6, moveSilently: 6, spot: 6);
        Add("allip", "MM p.10", hide: 7, listen: 7, spot: 7);
        Add("annis", "MM p.143", hide: 8, listen: 7, spot: 7);
        Add("ape", "MM p.268", listen: 3, spot: 3);
        Add("arrowhawk_juvenile", "MM p.19", listen: 6, moveSilently: 6, spot: 6);
        Add("average_salamander", "MM p.219", hide: 10, listen: 4, moveSilently: 10, spot: 4);
        Add("average_xorn", "MM p.261", hide: 10, listen: 10, moveSilently: 10, spot: 6)
            .Racial("Spot", 4); // all-around vision +4 Spot (MM p.260)
        Add("babau", "MM p.40", hide: 10, listen: 10, moveSilently: 10)
            .Racial("Hide", 8)
            .Racial("Listen", 8)
            .Racial("Move Silently", 8);
        Add("badger", "MM p.268", listen: 2, spot: 2);
        Add("barghest", "MM p.23", hide: 9, listen: 9, moveSilently: 8, spot: 9)
            .When("Hide", 4, BonusType.Circumstance, SkillBonusConditions.WolfForm, 23);
        Add("basilisk", "MM p.24", hide: 1, listen: 4, spot: 4)
            .When("Hide", 4, BonusType.Racial, SkillBonusConditions.NaturalSetting, 24);
        Add("bat_swarm", "MM p.237", listen: 3, spot: 3)
            .Racial("Listen", 4)
            .Racial("Spot", 4); // lost while blindsense is negated (MM p.238)
        Add("bearded_devil", "MM p.52", hide: 9, listen: 9, moveSilently: 7, spot: 9);
        Add("behir", "MM p.25", hide: 12, listen: 0, spot: 0);
        Add("bison", "MM p.270", listen: 5, spot: 3);
        Add("black_bear", "MM p.269", listen: 3, spot: 3);
        Add("blue_slaad", "MM p.229", hide: 11, listen: 11, moveSilently: 11, spot: 11);
        Add("boar", "MM p.270", listen: 4, spot: 2);
        Add("bodak", "MM p.28", listen: 8, moveSilently: 8, spot: 8);
        Add("bralani", "MM p.93", hide: 9, listen: 9, moveSilently: 9, spot: 9);
        Add("brown_bear", "MM p.269", listen: 3, spot: 6);
        Add("bugbear", "MM p.29", hide: 4, listen: 2, moveSilently: 2, spot: 2)
            .Racial("Move Silently", 4);
        Add("celestial_lion", "MM p.31", hide: 0, listen: 2, moveSilently: 4, spot: 2)
            .Racial("Hide", 4)
            .Racial("Move Silently", 4)
            .When("Hide", 4, BonusType.Racial, SkillBonusConditions.TallGrassOrUndergrowth, 31);
        Add("centipede_swarm", "MM p.238", spot: 0)
            .Racial("Spot", 4);
        Add("chain_devil", "MM p.53", listen: 11, spot: 11);
        Add("chaos_beast", "MM p.33", hide: 11, listen: 11, spot: 11);
        Add("choker", "MM p.34", hide: 2, moveSilently: 2);
        Add("chuul", "MM p.35", hide: 14, listen: 7, spot: 7);
        Add("cloaker", "MM p.36", hide: 9, listen: 9, moveSilently: 9, spot: 9);
        Add("carrion_crawler", "MM p.30", listen: 2, spot: 2);
        Add("cockatrice", "MM p.37", listen: 4, spot: 4);
        Add("constrictor_snake", "MM p.279", hide: 3, listen: 0, spot: 0)
            .Racial("Hide", 4)
            .Racial("Listen", 4)
            .Racial("Spot", 4);
        Add("crocodile", "MM p.271", hide: 3, listen: 1, spot: 1)
            .When("Hide", 4, BonusType.Racial, SkillBonusConditions.InWater, 271);
        Add("dark_naga", "MM p.191", listen: 11, spot: 11);
        Add("darkmantle", "MM p.38", hide: 2, listen: 1, spot: 1)
            .Racial("Hide", 4)
            .Racial("Listen", 4)
            .Racial("Spot", 4); // Listen and Spot bonuses lost while blindsight is negated (MM p.38)
        Add("deinonychus", "MM p.60", hide: 2, listen: 1, spot: 1)
            .Racial("Hide", 8)
            .Racial("Listen", 8)
            .Racial("Spot", 8);
        Add("derro", "MM p.49", hide: 2, listen: 4, moveSilently: 4)
            .Racial("Hide", 4)
            .Racial("Move Silently", 4);
        Add("destrachan", "MM p.49", hide: 11, listen: 11, moveSilently: 6)
            .Racial("Listen", 10);
        Add("digester", "MM p.59", hide: 3, listen: 3, spot: 3)
            .Racial("Hide", 4);
        Add("dire_ape", "MM p.62", listen: 2, moveSilently: 2, spot: 3);
        Add("dire_badger", "MM p.62", listen: 3, spot: 3);
        Add("dire_bat", "MM p.62", hide: 0, listen: 4, moveSilently: 3, spot: 0)
            .Racial("Listen", 4)
            .Racial("Spot", 4); // lost while blindsense is negated (MM p.63)
        Add("dire_bear", "MM p.63", listen: 7, spot: 7);
        Add("dire_boar", "MM p.63", listen: 5, spot: 5);
        Add("dire_rat", "MM p.64", hide: 1, listen: 1, moveSilently: 1, spot: 1);
        Add("dire_weasel", "MM p.65", hide: 2, listen: 0, moveSilently: 2, spot: 2);
        Add("dire_wolf", "MM p.65", hide: 0, listen: 4, moveSilently: 0, spot: 4)
            .Racial("Hide", 2)
            .Racial("Listen", 2)
            .Racial("Move Silently", 2)
            .Racial("Spot", 2);
        Add("dire_wolverine", "MM p.66", listen: 4, spot: 4);
        Add("displacer_beast", "MM p.66", hide: 2, listen: 2, moveSilently: 3, spot: 2)
            .Racial("Hide", 8); // displacement (MM p.67)
        Add("djinni", "MM p.114", listen: 10, moveSilently: 10, spot: 10);
        Add("dog", "MM p.271", listen: 2, spot: 2);
        Add("doppelganger", "MM p.67", listen: 4, spot: 4);
        Add("dretch", "MM p.42", hide: 5, listen: 5, moveSilently: 5, spot: 5);
        Add("drider", "MM p.89", hide: 8, listen: 6, moveSilently: 6, spot: 6)
            .Racial("Hide", 4)
            .Racial("Move Silently", 4);
        Add("drow", "MM p.102", hide: 2, listen: 1, spot: 2);
        Add("duergar", "MM p.91", listen: 3, moveSilently: 0, spot: 2); // the MM total of Move Silently -4 is one below its own terms at 0 ranks (+4 racial, -7 armor check), so 0 ranks
        Add("dust_mephit", "MM p.181", hide: 6, listen: 6, moveSilently: 6, spot: 6);
        Add("dwarf_warrior", "MM p.91", listen: 3, spot: 3);
        Add("eagle", "MM p.272", listen: 0, spot: 4)
            .Racial("Spot", 8);
        Add("earth_mephit", "MM p.182", hide: 6, listen: 6, moveSilently: 6, spot: 6);
        Add("efreeti", "MM p.115", listen: 13, moveSilently: 13, spot: 13);
        Add("elf_warrior", "MM p.102", hide: 2, listen: 1, spot: 1);
        Add("erinyes", "MM p.54", hide: 12, listen: 12, moveSilently: 12, spot: 12);
        Add("ethereal_filcher", "MM p.104", listen: 4, spot: 4)
            .Racial("Listen", 4)
            .Racial("Spot", 4);
        Add("ethereal_marauder", "MM p.105", listen: 2, moveSilently: 2, spot: 1)
            .Racial("Listen", 2)
            .Racial("Move Silently", 2)
            .Racial("Spot", 2);
        Add("ettercap", "MM p.106", hide: 2, listen: 2, spot: 2)
            .Racial("Hide", 4)
            .Racial("Spot", 4);
        Add("ettin", "MM p.106", listen: 6, spot: 6)
            .Racial("Listen", 2)
            .Racial("Spot", 2);
        Add("fiendish_dire_rat", "MM p.107", hide: 1, listen: 1, moveSilently: 1, spot: 1);
        Add("fire_mephit", "MM p.182", hide: 6, listen: 6, moveSilently: 6, spot: 6);
        Add("flamebrother_salamander", "MM p.219", hide: 7, listen: 7, moveSilently: 5, spot: 7);
        Add("formian_taskmaster", "MM p.109", hide: 9, listen: 9, moveSilently: 9, spot: 9);
        Add("formian_worker", "MM p.109", hide: 0, listen: 4, spot: 4);
        Add("gargoyle", "MM p.113", hide: 3, listen: 2, spot: 2)
            .Racial("Hide", 2)
            .Racial("Listen", 2)
            .Racial("Spot", 2)
            .When("Hide", 8, BonusType.Racial, SkillBonusConditions.StoneBackground, 113);
        Add("gauth", "MM p.26", hide: 9, listen: 0, spot: 9)
            .Racial("Spot", 4); // many eyes +4 Spot (beholder text, MM p.25)
        Add("ghast", "MM p.119", hide: 5, moveSilently: 5, spot: 6);
        Add("ghost", "MM p.117", hide: 0, listen: 2, spot: 2)
            .Racial("Hide", 8)
            .Racial("Listen", 8)
            .Racial("Spot", 8); // MM p.117 sample; its Hide -1 is below its own terms at 0 ranks (+1 Dex, +8 racial, -8 armor check), so 0 ranks
        Add("ghoul", "MM p.119", hide: 4, moveSilently: 4, spot: 5);
        Add("giant_bee", "MM p.284", spot: 0)
            .Racial("Spot", 4);
        Add("giant_constrictor_snake", "MM p.280", hide: 8, listen: 2, spot: 2)
            .Racial("Hide", 4)
            .Racial("Listen", 4)
            .Racial("Spot", 4);
        Add("giant_crocodile", "MM p.271", hide: 5, listen: 2, spot: 2)
            .When("Hide", 4, BonusType.Racial, SkillBonusConditions.InWater, 271);
        Add("giant_eagle", "MM p.93", listen: 2, spot: 7)
            .Racial("Spot", 4);
        Add("giant_owl", "MM p.205", listen: 5, moveSilently: 5, spot: 2)
            .Racial("Listen", 8)
            .Racial("Spot", 4)
            .When("Move Silently", 8, BonusType.Untyped, SkillBonusConditions.InFlight, 205);
        Add("giant_praying_mantis", "MM p.285", hide: 0, spot: 0)
            .Racial("Hide", 4)
            .Racial("Spot", 4)
            .When("Hide", 8, BonusType.Racial, SkillBonusConditions.Foliage, 285);
        Add("giant_wasp", "MM p.285", spot: 0)
            .Racial("Spot", 8);
        Add("gibbering_mouther", "MM p.126", listen: 3, spot: 4)
            .Racial("Spot", 4);
        Add("gnoll", "MM p.130", listen: 2, spot: 3);
        Add("goblin", "MM p.133", hide: 1, listen: 1, moveSilently: 1, spot: 1)
            .Racial("Move Silently", 4);
        Add("gorgon", "MM p.137", listen: 6, spot: 5);
        Add("greater_barghest", "MM p.23", hide: 12, listen: 12, moveSilently: 12, spot: 12)
            .When("Hide", 4, BonusType.Circumstance, SkillBonusConditions.WolfForm, 23);
        Add("greater_shadow", "MM p.221", hide: 12, listen: 4, spot: 4)
            .Racial("Listen", 2)
            .Racial("Spot", 2)
            .When("Hide", 4, BonusType.Racial, SkillBonusConditions.ShadowyIllumination, 222)
            .When("Hide", -4, BonusType.Untyped, SkillBonusConditions.BrightLight, 222);
        Add("green_hag", "MM p.143", hide: 8, listen: 8, spot: 8);
        Add("grick", "MM p.139", hide: 1, listen: 2, spot: 2)
            .When("Hide", 8, BonusType.Racial, SkillBonusConditions.RockyArea, 139);
        Add("grimlock", "MM p.140", hide: 2, listen: 4, spot: 2)
            .When("Hide", 10, BonusType.Racial, SkillBonusConditions.MountainsOrUnderground, 140);
        Add("halfling_warrior", "MM p.149", hide: 1, listen: 2, moveSilently: 0);
        Add("harpy", "MM p.151", listen: 2, spot: 2)
            .Racial("Listen", 4);
        Add("hawk", "MM p.273", listen: 0, spot: 4)
            .Racial("Spot", 8);
        Add("hell_hound", "MM p.152", hide: 7, listen: 7, moveSilently: 7, spot: 7)
            .Racial("Hide", 5)
            .Racial("Move Silently", 5);
        Add("hellcat", "MM p.54", hide: 12, listen: 11, moveSilently: 11, spot: 11)
            .Racial("Listen", 4)
            .Racial("Move Silently", 4);
        Add("hellwasp_swarm", "MM p.238", hide: 1, listen: 7, spot: 7);
        Add("hill_giant", "MM p.123", listen: 3, spot: 6);
        Add("hippogriff", "MM p.152", listen: 3, spot: 3)
            .Racial("Spot", 4);
        Add("hobgoblin", "MM p.153", hide: 4, listen: 1, moveSilently: 0, spot: 1)
            .Racial("Move Silently", 4);
        Add("hobgoblin_warrior", "MM p.153", hide: 4, listen: 1, moveSilently: 0, spot: 1)
            .Racial("Move Silently", 4);
        Add("hound_archon", "MM p.17", hide: 9, listen: 9, moveSilently: 9, spot: 9)
            .When("Hide", 4, BonusType.Circumstance, SkillBonusConditions.CanineForm, 17);
        Add("howler", "MM p.154", hide: 9, listen: 9, moveSilently: 9, spot: 9);
        Add("huge_monstrous_centipede", "MM p.286", hide: 0, spot: 0)
            .Racial("Hide", 8)
            .Racial("Spot", 4);
        // DMG p.118 sample monk; the 3rd- and 7th-level table monks scale it (delegated RAW reading 2026-12-19).
        Add("human_monk_3", "DMG p.118", hide: DmgNpcSampleRank("Monk", 3, "Hide"));
        Add("human_monk_5", "DMG p.118", hide: DmgNpcSampleRank("Monk", 5, "Hide"));
        Add("human_monk_7", "DMG p.118", hide: DmgNpcSampleRank("Monk", 7, "Hide"));
        Add("hydra_5head", "MM p.156", listen: 4, spot: 4)
            .Racial("Listen", 2)
            .Racial("Spot", 2);
        Add("hyena", "MM p.274", hide: 1, listen: 3, spot: 1)
            .When("Hide", 4, BonusType.Racial, SkillBonusConditions.TallGrassOrUndergrowth, 274);
        Add("ice_mephit", "MM p.182", hide: 6, listen: 6, moveSilently: 6, spot: 6);
        Add("imp", "MM p.56", hide: 6, listen: 6, moveSilently: 6, spot: 6);
        Add("invisible_stalker", "MM p.160", listen: 11, moveSilently: 11, spot: 11);
        Add("janni", "MM p.116", listen: 9, moveSilently: 9, spot: 9);
        Add("kobold_warrior", "MM p.161", hide: 1, listen: 1, moveSilently: 1, spot: 1);
        Add("krenshar", "MM p.163", hide: 2, listen: 2, moveSilently: 0)
            .Racial("Move Silently", 4);
        Add("lantern_archon", "MM p.16", listen: 4, spot: 4);
        Add("large_shark", "MM p.279", listen: 5, spot: 4);
        Add("large_viper", "MM p.280", hide: 5, listen: 0, spot: 1)
            .Racial("Hide", 4)
            .Racial("Listen", 4)
            .Racial("Spot", 4); // snakes (MM p.279)
        Add("lion", "MM p.275", hide: 0, listen: 2, moveSilently: 4, spot: 2)
            .Racial("Hide", 4)
            .Racial("Move Silently", 4)
            .When("Hide", 8, BonusType.Racial, SkillBonusConditions.TallGrassOrUndergrowth, 275);
        Add("locust_swarm", "MM p.239", listen: 0, spot: 0)
            .Racial("Listen", 4)
            .Racial("Spot", 4);
    }
}
