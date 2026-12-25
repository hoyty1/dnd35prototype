using System;
using System.Collections.Generic;

/// <summary>
/// The senses that a creature's MM entry prints beyond its type's (batch 17 step 1; CRE-480, CRE-292, CRE-308, CRE-357), by
/// NPCDatabase id, with the MM page of each line. <see cref="NPCDatabase"/>'s Register merges a line into
/// <see cref="NPCDefinition.Senses"/>. A creature without a line has its type's senses (<see cref="SenseRules.TypeDefault"/>).
/// Three things are written elsewhere, once each:
/// <list type="bullet">
/// <item>the usual scent (30 ft): <c>HasScent = true</c> in the entry;</item>
/// <item>the senses of a race (dwarf, drow, svirfneblin ...): <see cref="RaceData.Senses"/>;</item>
/// <item>the true dragons' senses: NPCDatabase_Dragons.cs, <c>BuildDragonDefinition</c>.</item>
/// </list>
/// CreatureSensesTests checks every in-scope creature against its MM line. The text summarizes the book and does not copy it.
/// </summary>
public static class MonsterSenseData
{
    /// <summary>One creature's exceptions to its type's senses.</summary>
    public sealed class Entry
    {
        public string NpcId;
        /// <summary>The page the line was read from ("MM p.29").</summary>
        public string Source;
        public CreatureSenses Senses;
    }

    private static Dictionary<string, Entry> _entries;

    /// <summary>Every creature with a line.</summary>
    public static IEnumerable<Entry> Entries
    {
        get { EnsureBuilt(); return _entries.Values; }
    }

    /// <summary>The line of <paramref name="npcId"/>, or null.</summary>
    public static Entry Get(string npcId)
    {
        EnsureBuilt();
        return npcId != null && _entries.TryGetValue(npcId, out Entry e) ? e : null;
    }

    /// <summary>Merges the line of <paramref name="def"/>'s id into its own record (NPCDatabase.Register). Applying it twice changes nothing.</summary>
    public static void ApplyTo(NPCDefinition def)
    {
        if (def == null)
            return;
        if (def.Senses == null)
            def.Senses = new CreatureSenses();
        def.Senses.Merge(Get(def.Id)?.Senses);
    }

    private static void EnsureBuilt()
    {
        if (_entries != null)
            return;
        _entries = new Dictionary<string, Entry>(StringComparer.Ordinal);

        // ── Darkvision and low-light vision above the type ──
        Add("MM p.29", new CreatureSenses { DarkvisionFeet = 60 }, "bugbear");
        Add("MM p.130", new CreatureSenses { DarkvisionFeet = 60 }, "gnoll");
        Add("MM p.133", new CreatureSenses { DarkvisionFeet = 60 }, "goblin", "goblin_warrior", "goblin_adept", "goblin_warchief",
            "goblin_feint_drill", "evil_goblin_test", "mirror_image_test_goblin", "xp_pinata_goblin");
        Add("MM p.153", new CreatureSenses { DarkvisionFeet = 60 }, "hobgoblin", "hobgoblin_warrior", "hobgoblin_captain", "hobgoblin_sergeant");
        Add("MM p.161", new CreatureSenses { DarkvisionFeet = 60, LightSensitive = true }, "kobold_warrior");
        Add("MM p.203", new CreatureSenses { DarkvisionFeet = 60, LightSensitive = true }, "orc_warrior", "orc_sadist", "orc_berserker", "orc_grapple_drill");
        // Its stench is the book's example of an overpowering smell (MM p.314).
        Add("MM p.246", new CreatureSenses { DarkvisionFeet = 90, SmellStrength = 3 }, "troglodyte");
        Add("MM p.143", new CreatureSenses { DarkvisionFeet = 90 }, "green_hag");
        Add("MM p.247", new CreatureSenses { DarkvisionFeet = 90 }, "troll");
        Add("MM p.199", new CreatureSenses { DarkvisionFeet = 60 }, "ogre", "ogre_brute", "test_ogre_gust");
        Add("MM p.200", new CreatureSenses { DarkvisionFeet = 60 }, "ogre_mage");
        Add("MM p.124", new CreatureSenses { DarkvisionFeet = 60 }, "stone_giant");
        Add("MM p.106", new CreatureSenses().WithLowLight(), "ettercap");
        // The angel, archon and eladrin subtypes have low-light vision (MM p.305, p.306, p.308).
        Add("MM p.16", new CreatureSenses().WithLowLight(), "lantern_archon", "hound_archon");
        Add("MM p.94", new CreatureSenses().WithLowLight(), "bralani");
        Add("MM p.205", new CreatureSenses { LowLightBright = 2, LowLightShadowy = 5 }, "giant_owl");

        // ── Blindsight and blindsense ──
        Add("MM p.38", new CreatureSenses { BlindsightFeet = 90, SensesByHearing = true, HearingSkillBonus = 4, WaitsByHide = true }, "darkmantle");
        // The destrachan and the grimlock are sightless by their "Sightless" tag (SenseRules.TypeAndEntry), the oozes by type.
        Add("MM p.50", new CreatureSenses { BlindsightFeet = 100, SensesByHearing = true }, "destrachan");
        // By smell and hearing: with either one negated it is worth only the Blind-Fight feat, with both the grimlock is
        // effectively blinded (MM p.140). SensesByHearing says that losing hearing alone ends the sense, so it is not set; the
        // partial loss has no rule yet (CRE-292).
        Add("MM p.140", new CreatureSenses { BlindsightFeet = 40 }, "grimlock");
        Add("MM p.201", new CreatureSenses { BlindsightFeet = 60 }, "black_pudding");
        Add("MM p.202", new CreatureSenses { BlindsightFeet = 60 }, "ochre_jelly");
        Add("MM p.202", new CreatureSenses { BlindsightFeet = 60, OwnSpotDc = 15, OnTheMove = true }, "gelatinous_cube"); // it creeps along the corridors
        Add("MM p.202", new CreatureSenses { BlindsightFeet = 60, OwnSpotDc = 15 }, "gray_ooze");
        Add("MM p.63", new CreatureSenses { BlindsenseFeet = 40, SensesByHearing = true, HearingSkillBonus = 4 }, "dire_bat");
        // By hearing as the dire bat's; the swarm's entry does not say how (delegated RAW reading 2026-12-23).
        Add("MM p.238", new CreatureSenses { BlindsenseFeet = 20, SensesByHearing = true, HearingSkillBonus = 4 }, "bat_swarm");

        // ── Tremorsense and scent ──
        Add("MM p.14", new CreatureSenses { TremorsenseFeet = 60 }, "ankheg");
        Add("MM p.30", new CreatureSenses { TremorsenseFeet = 60 }, "bulette");
        Add("MM p.208", new CreatureSenses { TremorsenseFeet = 60 }, "phasm");
        Add("MM p.211", new CreatureSenses { TremorsenseFeet = 60 }, "purple_worm");
        Add("MM p.242", new CreatureSenses { TremorsenseFeet = 60 }, "thoqqua");
        Add("MM p.249", new CreatureSenses { TremorsenseFeet = 60 }, "umber_hulk");
        Add("MM p.261", new CreatureSenses { TremorsenseFeet = 60 }, "minor_xorn", "average_xorn", "elder_xorn");
        Add("MM p.287", new CreatureSenses { TremorsenseFeet = 60 }, "monstrous_scorpion_tiny", "monstrous_scorpion_small",
            "monstrous_scorpion_medium", "monstrous_scorpion_large", "monstrous_scorpion_huge", "monstrous_scorpion_gargantuan", "monstrous_scorpion_colossal");
        Add("MM p.289", new CreatureSenses { TremorsenseFeet = 60 }, "monstrous_spider_tiny", "monstrous_spider_small",
            "monstrous_spider_medium", "monstrous_spider_large", "monstrous_spider_huge", "monstrous_spider_gargantuan", "monstrous_spider_colossal");
        Add("MM p.238", new CreatureSenses { TremorsenseFeet = 30 }, "centipede_swarm");
        Add("MM p.240", new CreatureSenses { TremorsenseFeet = 30 }, "spider_swarm");
        // Keen scent. Its blindsense (30 ft) works only under water, and no battle is under water, so it has no field.
        Add("MM p.279", new CreatureSenses { ScentFeet = 180 }, "large_shark");

        // ── Magical darkness and the invisible ──
        Add("MM p.52", new CreatureSenses { SeesInMagicalDarkness = true }, "bearded_devil");
        Add("MM p.57", new CreatureSenses { SeesInMagicalDarkness = true }, "lemure");
        Add("MM p.54", new CreatureSenses { SeesInMagicalDarkness = true, TrueSeeing = true }, "erinyes");

        // ── Hard to notice, or strongly smelling ──
        Add("MM p.113", new CreatureSenses { OwnSpotDc = 20, OwnSpotDcOnlyWhenStill = true }, "gargoyle");
        // It lies flat like a cloak on the floor or the wall; the darkmantle (above) hangs like a stalactite.
        Add("MM p.36", new CreatureSenses { WaitsByHide = true }, "cloaker");
        // The entry calls its stench of death overwhelming; as strong as the troglodyte's (delegated RAW reading 2026-12-23).
        Add("MM p.119", new CreatureSenses { SmellStrength = 3 }, "ghast");
        Add("MM p.207", new CreatureSenses { Hiding = NaturalHiding.Invisible, PurgeProof = true }, "phantom_fungus");
        Add("MM p.161", new CreatureSenses { Hiding = NaturalHiding.Invisible, PurgeProof = true }, "invisible_stalker");
        Add("MM p.55", new CreatureSenses { Hiding = NaturalHiding.InvisibleInLight }, "hellcat");
        Add("MM p.222", new CreatureSenses { Hiding = NaturalHiding.ShadowBlend }, "shadow_mastiff");
    }

    private static void Add(string source, CreatureSenses senses, params string[] npcIds)
    {
        for (int i = 0; i < npcIds.Length; i++)
            _entries.Add(npcIds[i], new Entry { NpcId = npcIds[i], Source = source, Senses = senses.Clone() });
    }
}
