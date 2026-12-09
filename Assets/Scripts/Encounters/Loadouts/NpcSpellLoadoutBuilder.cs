using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>One change the builder made to a sample list (DR2, DR3 or DR4), for the log and the manifest test.</summary>
public sealed class NpcLoadoutSwap
{
    public readonly string FromSpellId;
    public readonly string ToSpellId;
    public readonly int Level;
    /// <summary>"DR2 domain", "DR3 barred", "DR4 missing", "CRE-313 workaround" (not a RAW reading), "DR1 d fill" or "DR1 d short".</summary>
    public readonly string Rule;
    public readonly string Reason;

    public NpcLoadoutSwap(string from, string to, int level, string rule, string reason)
    {
        FromSpellId = from;
        ToSpellId = to;
        Level = level;
        Rule = rule;
        Reason = reason;
    }

    public override string ToString()
        => Rule + ": " + FromSpellId + " -> " + (ToSpellId ?? "(none)") + " (level " + Level + ", " + Reason + ")";
}

/// <summary>What <see cref="NpcSpellLoadoutBuilder.Apply"/> wrote, for the spawn log and NpcSpellLoadoutTests.</summary>
public sealed class NpcLoadoutReport
{
    public string LoadoutId;
    public string ClassName;
    public int ClassLevel;
    public readonly List<NpcLoadoutSwap> Swaps = new List<NpcLoadoutSwap>();
    /// <summary>Sample gear ids the item database does not have.</summary>
    public readonly List<string> MissingGear = new List<string>();
    /// <summary>True when the builder wrote a list (false: not a caster class it fills, or the definition already had one).</summary>
    public bool Applied;
    public string Skipped;

    public string Summary()
        => Applied
            ? LoadoutId + " (" + ClassName + " " + ClassLevel + ")" + (Swaps.Count > 0 ? "; swaps [" + string.Join("; ", Swaps) + "]" : "")
              + (MissingGear.Count > 0 ? "; gear not in the item database [" + string.Join(", ", MissingGear) + "]" : "")
            : "no loadout (" + (Skipped ?? "?") + ")";
}

/// <summary>
/// Batch 15 step 8 (ENC-021): gives a DMG class-levelled caster's spawn clone its spells, domains, conversion and sample
/// gear, before the spawn reads them (GameManager.InitializeNPCFromDefinition through NPCDefinition.KnownSpellIds,
/// PreparedSpellEntries, ClericDomains, ClericSpontaneousChoice and BackpackItemIds). Called from
/// DungeonEncounterSpawner.BuildSpawnDefinition on the spawn clone only, never on a template (CLAUDE.md: never mutate
/// database templates). Delegated RAW readings (docs/designs/npc_spellcasting_batch15.md; RULES_COVERAGE 4.1, 2026-11-30):
/// <list type="bullet">
/// <item>DR1: the DMG chapter 4 sample of the class and level (<see cref="NpcSpellLoadouts.SampleFor"/>), verbatim for the
/// race it is printed for and for any other race (racial ability changes alter the bonus spells and DCs through the shared
/// slot rule, not the list), adjusted only by DR2-DR4; with no sample, the class's DC1 order (the adept's DC2 order since
/// batch 15 step 10; DR1 d: each level's base
/// spells per day for a prepared caster, its spells known for a spontaneous one; the rest of a prepared caster's slots
/// are filled by preference at spawn, FillRule.FillByPreference).</item>
/// <item>DR2: a race whose entry sets its clerics' domains takes the first two of its options (DC6's order) that the
/// cleric's alignment allows (PHB p.32; the troglodyte: Evil and Destruction for a chaotic evil one); a
/// sample domain spell that is not a spell of those domains at its level gives way to the first spell of the domain slot
/// order that is.</item>
/// <item>DR3: a sample spell whose alignment descriptor the caster's alignment opposes (PHB p.32 for a cleric, p.35 for
/// a druid) becomes its opposite-alignment counterpart of the same level (magic circle against evil becomes magic circle
/// against good), or with none the next DC1 spell of that level.</item>
/// <item>DR4: a sample spell the game lacks (not in SpellDatabase) becomes the next DC1 spell of that level the caster
/// does not already have; logged here and listed in <see cref="NpcSpellLoadouts.Missing"/>. The same swap covers a
/// spell the game's data leaves off the class's list against RAW (Guidance for the druid, SPL-251): a workaround for
/// that data defect, not a RAW reading, which falls away when the data is fixed. A placeholder spell stays (the sample
/// is verbatim; the AI skips it).</item>
/// <item>Conversion (PHB p.32): a good cleric converts into cure spells, an evil one into inflict spells, a cleric
/// neutral on that axis into cure spells, so it turns undead (PHB p.32-33 ties the two choices; the game's turning
/// reads alignment, CMB-026, which gives a neutral cleric turning too).</item>
/// <item>Gear: the sample's scrolls, potions and wands as backpack items (ItemDatabase ids, cloned at spawn); weapons,
/// armor and permanent magic items stay the base creature's (ENC-037).</item>
/// <item>A wizard's chosen spells also go in its spellbook (KnownSpellIds) with every Sor/Wiz cantrip (PHB p.57), so
/// each prepared entry is a spell it owns.</item>
/// </list>
/// </summary>
public static class NpcSpellLoadoutBuilder
{
    /// <summary>
    /// Writes the loadout of a <paramref name="className"/> <paramref name="classLevel"/> of race
    /// <paramref name="raceId"/> (the base creature id) into <paramref name="spawnClone"/>. Does nothing for a class it
    /// does not fill or a definition that already lists spells (a sample base keeps its own).
    /// </summary>
    public static NpcLoadoutReport Apply(NPCDefinition spawnClone, string className, int classLevel, string raceId)
    {
        var report = new NpcLoadoutReport { ClassName = className, ClassLevel = classLevel };
        if (spawnClone == null || string.IsNullOrWhiteSpace(className) || classLevel <= 0)
        {
            report.Skipped = "no definition or class";
            return report;
        }
        CasterClassInfo info = CasterClassRegistry.Get(className);
        if (info == null || info.Kind == CasterKind.Partial)
        {
            report.Skipped = "not a full casting class";
            return report;
        }
        bool hasList = (spawnClone.KnownSpellIds != null && spawnClone.KnownSpellIds.Count > 0)
            || (spawnClone.PreparedSpellSlotIds != null && spawnClone.PreparedSpellSlotIds.Count > 0)
            || (spawnClone.PreparedSpellEntries != null && spawnClone.PreparedSpellEntries.Count > 0);
        if (hasList)
        {
            report.Skipped = "the definition already lists spells";
            return report;
        }

        SpellDatabase.Init();
        string cls = info.ClassName;
        NpcSpellSample sample = NpcSpellLoadouts.SampleFor(cls, classLevel);
        if (sample == null && NpcSpellLoadouts.Preference(cls, 0).Count == 0)
        {
            report.Skipped = "no DMG sample and no DC1 order for " + cls;
            return report;
        }

        Alignment alignment = spawnClone.CharacterAlignment;
        bool banned = SpellAlignmentRules.ClassHasBan(cls);

        // Domains (PHB p.32): the race's that the alignment allows (DR2), else the sample's. Kept in locals and written to
        // the clone only once a spell list resolves, so a skipped definition is left untouched.
        List<string> domains = null;
        SpontaneousCastingType conversion = spawnClone.ClericSpontaneousChoice;
        if (info.HasDomains)
        {
            IReadOnlyList<string> raceDomains = NpcSpellLoadouts.DomainsForRace(raceId, alignment);
            domains = raceDomains != null ? raceDomains.ToList()
                : sample != null && sample.Domains.Count > 0 ? new List<string>(sample.Domains)
                : new List<string>(NpcSpellLoadouts.SampleFor("Cleric", 5).Domains);
            // Neutral on the good-evil axis: cure, and so turning (PHB p.32-33 ties the two; delegated RAW reading).
            conversion = AlignmentHelper.IsEvil(alignment) ? SpontaneousCastingType.Inflict : SpontaneousCastingType.Cure;
        }
        var gear = new List<string>();

        var chosen = new List<(string id, int level, bool domain)>();
        if (sample != null)
        {
            report.LoadoutId = sample.Id;
            var have = new HashSet<string>(StringComparer.Ordinal);
            foreach (NpcSampleSpell s in sample.Spells)
            {
                if (Preparable(s.SpellId, cls, s.Level, alignment, banned) && (!s.Domain || domains == null || IsDomainSpellOf(SpellDatabase.GetSpellQuiet(s.SpellId), domains, s.Level)))
                    have.Add(s.SpellId);
            }
            foreach (NpcSampleSpell s in sample.Spells)
            {
                string id = s.SpellId;
                if (s.Domain && domains != null)
                    id = ResolveDomainSpell(s, domains, alignment, have, report);
                else
                    id = ResolveClassSpell(s.SpellId, cls, s.Level, alignment, banned, have, report);
                for (int i = 0; i < s.Count && id != null; i++)
                    chosen.Add((id, s.Level, s.Domain));
            }
            foreach (string item in sample.GearItemIds)
            {
                if (ItemDatabase.HasItem(item))
                    gear.Add(item);
                else
                    report.MissingGear.Add(item);
            }
        }
        else
        {
            // DR1 d: the class's DC1 order.
            report.LoadoutId = NpcSpellLoadouts.PreferencePrefix + cls.ToLowerInvariant() + classLevel;
            int highest = Math.Min(SpellSlotTables.HighestSpellLevel(cls, classLevel), NpcSpellLoadouts.MaxPreferenceLevel);
            for (int level = 0; level <= highest; level++)
            {
                int count = info.Kind == CasterKind.Spontaneous ? SpellSlotTables.Known(cls, classLevel, level) : SpellSlotTables.PerDay(cls, classLevel, level);
                List<string> order = NpcSpellLoadouts.Preference(cls, level)
                    .Where(id => Preparable(id, cls, level, alignment, banned)).ToList();
                if (order.Count == 0)
                    continue;
                for (int i = 0; i < count; i++)
                {
                    if (info.Kind == CasterKind.Spontaneous && i >= order.Count)
                        break; // spells known are distinct
                    chosen.Add((order[i % order.Count], level, false));
                }
            }
        }

        if (chosen.Count == 0)
        {
            report.Skipped = "no spell resolved";
            return report;
        }

        spawnClone.SpellLoadoutId = report.LoadoutId;
        if (domains != null)
        {
            spawnClone.ClericDomains = new List<string>(domains);
            spawnClone.ClericSpontaneousChoice = conversion;
        }
        if (spawnClone.BackpackItemIds == null)
            spawnClone.BackpackItemIds = new List<string>();
        spawnClone.BackpackItemIds.AddRange(gear);
        if (info.Kind == CasterKind.Spontaneous)
        {
            spawnClone.KnownSpellIds = chosen.Select(c => c.id).Distinct().ToList();
        }
        else
        {
            spawnClone.PreparedSpellEntries = chosen.Select(c => new PreparedSpellEntry(c.id, cls)).ToList();
            if (string.Equals(cls, "Wizard", StringComparison.OrdinalIgnoreCase))
            {
                // The spellbook (PHB p.57): every cantrip and each chosen spell, so the wizard owns what it prepares.
                var book = SpellDatabase.GetSpellsForClassAtLevel("Wizard", 0).Where(s => s != null).Select(s => s.SpellId).ToList();
                foreach (var c in chosen)
                {
                    if (!book.Contains(c.id))
                        book.Add(c.id);
                }
                spawnClone.KnownSpellIds = book;
            }
        }
        report.Applied = true;

        foreach (NpcLoadoutSwap swap in report.Swaps)
            Debug.Log($"[NpcSpellLoadout] {spawnClone.Name}: {swap} (batch 15 step 8, delegated RAW reading)");
        Debug.Log($"[NpcSpellLoadout] {spawnClone.Name}: {report.Summary()}");
        return report;
    }

    /// <summary>
    /// Batch 15 step 9 (R9; CRE-016, CRE-090, CRE-135): the spells known of an MM monster that casts as an innate sorcerer
    /// of <paramref name="casterLevel"/> (a dragon of its age, MM p.69; the drider, MM p.89-90; the dark naga, MM p.192; since
    /// batch 16 step 19 the spirit naga, MM p.193, and the couatl, MM p.38),
    /// with PHB Table 3-17's spells-known count at each spell level (SpellSlotTables.Known). Delegated RAW reading DR1 c
    /// (RULES_COVERAGE 4.1, 2026-11-30):
    /// <list type="bullet">
    /// <item>at the printed sample's own caster level, the sample's list, verbatim but for DR4;</item>
    /// <item>at another caster level (a dragon colour's other ages), the sample's spells of each level, the ones earliest in
    /// the DC1 order first when the age knows fewer, then DC1 for the rest;</item>
    /// <item>with no sample (<paramref name="sample"/> null: the white and brass dragons), DC1 alone (DR1 d);</item>
    /// <item>DR4: a sample spell the game lacks (not in SpellDatabase; DR4, RULES_COVERAGE 4.1: the couatl's gaseous form) gives way to the next DC1 spell of that
    /// level not yet known (report rule "DR4 missing"), and so does a sorcerer spell printed at a level it does not have (rule
    /// "MM level": the couatl's obscuring mist and wind wall). A placeholder spell stays (the sample is verbatim).</item>
    /// <item>Not a RAW reading: a cleric spell the game's sorcerer list cannot hold (a dragon colour that casts cleric
    /// spells as arcane spells, MM p.73-87) gets the same swap as a workaround for the missing rules path (report rule
    /// "CRE-313 workaround"), which falls away when CRE-313 is fixed. Both are listed in
    /// <see cref="NpcSpellLoadouts.InnateMissing"/>.</item>
    /// <item>A sample whose printed count at its own caster level differs from Table 3-17 (none does; InnateCasterTests
    /// pins it) and a spell level the DC1 order cannot fill (DC1 stops at spell level 3) are logged as warnings, the
    /// second also reported as "DR1 d short" (the couatl's 4th-level freedom of movement: it knows charm monster alone).</item>
    /// </list>
    /// Pure data: it reads SpellDatabase and the tables and writes nothing but the returned list and the report.
    /// </summary>
    public static List<string> InnateKnownSpells(NpcSpellSample sample, int casterLevel, NpcLoadoutReport report = null)
    {
        const string cls = "Sorcerer";
        var known = new List<string>();
        if (report != null)
        {
            report.ClassName = cls;
            report.ClassLevel = casterLevel;
            report.LoadoutId = sample != null ? sample.Id : NpcSpellLoadouts.PreferencePrefix + "sorcerer" + casterLevel;
        }
        if (casterLevel <= 0)
            return known;
        SpellDatabase.Init();
        bool verbatim = sample != null && sample.ClassLevel == casterLevel;
        int highest = SpellSlotTables.HighestSpellLevel(cls, casterLevel);
        var have = new HashSet<string>(StringComparer.Ordinal);
        for (int level = 0; level <= highest; level++)
        {
            int count = SpellSlotTables.Known(cls, casterLevel, level);
            if (count <= 0)
                continue;
            var printed = sample != null ? sample.Spells.Where(s => s.Level == level).Select(s => s.SpellId).Distinct().ToList() : new List<string>();
            var usable = printed.Where(id => Preparable(id, cls, level, default, false)).ToList();
            var unusable = printed.Where(id => !usable.Contains(id)).ToList();
            if (verbatim && printed.Count != count)
                Debug.LogWarning($"[NpcSpellLoadout] {sample.Id}: prints {printed.Count} level-{level} spells at its own caster level {casterLevel}, PHB Table 3-17 gives {count}");
            List<string> picked = usable;
            if (usable.Count > count)
            {
                IReadOnlyList<string> order = NpcSpellLoadouts.Preference(cls, level);
                picked = usable
                    .Select((id, i) => (id, rank: IndexOf(order, id), i))
                    .OrderBy(t => t.rank).ThenBy(t => t.i)
                    .Take(count).Select(t => t.id).ToList();
            }
            var atLevel = new List<string>(picked);
            foreach (string id in picked)
                have.Add(id);
            int swapped = 0;
            while (atLevel.Count < count)
            {
                string next = NextPreference(cls, level, default, false, have);
                if (next == null)
                    break;
                atLevel.Add(next);
                if (report != null)
                {
                    if (swapped < unusable.Count)
                    {
                        string from = unusable[swapped];
                        SpellData data = SpellDatabase.GetSpellQuiet(from);
                        report.Swaps.Add(data == null
                            ? new NpcLoadoutSwap(from, next, level, "DR4 missing", "not in SpellDatabase")
                            : SpellcastingComponent.IsOnClassList(data, cls)
                            ? new NpcLoadoutSwap(from, next, level, "MM level", "printed at level " + level + ", a level-" + SpellcastingComponent.SpellLevelForClass(data, cls) + " " + cls + " spell")
                            : new NpcLoadoutSwap(from, next, level, "CRE-313 workaround", "a cleric spell cast as arcane; not on the " + cls + " list at level " + level));
                    }
                    else
                    {
                        report.Swaps.Add(new NpcLoadoutSwap(null, next, level, "DR1 d fill", "the sample has no more spells of this level"));
                    }
                }
                swapped++;
            }
            if (atLevel.Count < count)
            {
                Debug.LogWarning($"[NpcSpellLoadout] {(sample != null ? sample.Id : "sorcerer " + casterLevel)}: knows {atLevel.Count} level-{level} spells, PHB Table 3-17 gives {count} (no DC1 spell left)");
                if (report != null)
                    report.Swaps.Add(new NpcLoadoutSwap(null, null, level, "DR1 d short", (count - atLevel.Count) + " below PHB Table 3-17; the DC1 order has no more spells of this level"));
            }
            known.AddRange(atLevel);
        }
        if (report != null)
            report.Applied = known.Count > 0;
        return known;
    }

    private static int IndexOf(IReadOnlyList<string> order, string id)
    {
        for (int i = 0; i < order.Count; i++)
        {
            if (order[i] == id)
                return i;
        }
        return int.MaxValue;
    }

    /// <summary>A sample spell of a regular slot (or a spontaneous caster's): kept, or swapped by DR3 or DR4.</summary>
    private static string ResolveClassSpell(string id, string cls, int level, Alignment alignment, bool banned, HashSet<string> have, NpcLoadoutReport report)
    {
        SpellData spell = SpellDatabase.GetSpellQuiet(id);
        if (spell == null || !OnClassListAt(spell, cls, level))
        {
            string to = NextPreference(cls, level, alignment, banned, have);
            report.Swaps.Add(new NpcLoadoutSwap(id, to, level, "DR4 missing", spell == null ? "not in SpellDatabase" : "not on the " + cls + " list at level " + level));
            return to;
        }
        if (banned && SpellAlignmentRules.Opposes(spell, alignment))
        {
            string counterpart = NpcSpellLoadouts.Counterpart(id);
            string to = counterpart != null && Preparable(counterpart, cls, level, alignment, banned)
                ? counterpart
                : NextPreference(cls, level, alignment, banned, have);
            if (to != null)
                have.Add(to);
            report.Swaps.Add(new NpcLoadoutSwap(id, to, level, "DR3 barred", "its alignment descriptor opposes " + alignment));
            return to;
        }
        return id;
    }

    /// <summary>A sample domain spell (the asterisk): kept when it is a spell of the cleric's domains, else the domain slot order's first that is (DR2).</summary>
    private static string ResolveDomainSpell(NpcSampleSpell s, List<string> domains, Alignment alignment, HashSet<string> have, NpcLoadoutReport report)
    {
        SpellData spell = SpellDatabase.GetSpellQuiet(s.SpellId);
        if (spell != null && IsDomainSpellOf(spell, domains, s.Level) && !SpellAlignmentRules.Opposes(spell, alignment))
            return s.SpellId;
        string to = null;
        foreach (string id in NpcSpellLoadouts.DomainPreference(s.Level))
        {
            SpellData d = SpellDatabase.GetSpellQuiet(id);
            if (d != null && IsDomainSpellOf(d, domains, s.Level) && !SpellAlignmentRules.Opposes(d, alignment))
            {
                to = id;
                break;
            }
        }
        if (to == null)
        {
            // Any domain spell of the level the game has, in database order (no order entry fits).
            foreach (SpellData d in SpellDatabase.GetAllSpells())
            {
                if (d != null && !d.IsPlaceholder && IsDomainSpellOf(d, domains, s.Level) && !SpellAlignmentRules.Opposes(d, alignment))
                {
                    to = d.SpellId;
                    break;
                }
            }
        }
        report.Swaps.Add(new NpcLoadoutSwap(s.SpellId, to, s.Level, "DR2 domain",
            spell == null ? "not in SpellDatabase" : "not a spell of " + string.Join(" or ", domains) + " at level " + s.Level));
        if (to != null)
            have.Add(to);
        return to;
    }

    /// <summary>The first DC1 spell of the level the caster can prepare and does not already have, or null; marked as had.</summary>
    private static string NextPreference(string cls, int level, Alignment alignment, bool banned, HashSet<string> have)
    {
        foreach (string id in NpcSpellLoadouts.Preference(cls, level))
        {
            if (have.Contains(id) || !Preparable(id, cls, level, alignment, banned))
                continue;
            have.Add(id);
            return id;
        }
        return null;
    }

    /// <summary>In SpellDatabase, on <paramref name="cls"/>'s list at <paramref name="level"/>, and not barred by the caster's alignment.</summary>
    public static bool Preparable(string id, string cls, int level, Alignment alignment, bool banned)
    {
        SpellData spell = SpellDatabase.GetSpellQuiet(id);
        return spell != null && OnClassListAt(spell, cls, level) && !(banned && SpellAlignmentRules.Opposes(spell, alignment));
    }

    /// <summary>
    /// True when <paramref name="spell"/> is on <paramref name="cls"/>'s own list (not a domain entry) at exactly
    /// <paramref name="level"/>: the slot rule's own test (SpellcastingComponent.IsOnClassList, Sor/Wiz one list, and
    /// SpellcastingComponent.SpellLevelForClass), so the builder never picks a spell PreparationPlan would refuse.
    /// </summary>
    public static bool OnClassListAt(SpellData spell, string cls, int level)
        => spell != null && SpellcastingComponent.IsOnClassList(spell, cls) && SpellcastingComponent.SpellLevelForClass(spell, cls) == level;

    /// <summary>True when <paramref name="spell"/> is a spell of one of <paramref name="domains"/> at <paramref name="level"/> (PHB p.32): the domain slot's own test, SpellcastingComponent.IsDomainSpellOf.</summary>
    public static bool IsDomainSpellOf(SpellData spell, IList<string> domains, int level)
        => SpellcastingComponent.IsDomainSpellOf(spell, domains, level);
}
