using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>What a preparation does with the slots no entry fills.</summary>
public enum FillRule
{
    /// <summary>
    /// Unplaced slots stay empty (PHB p.177-178: a caster may leave slots open and fill them later that day). PC creation
    /// and level-up: the player's picks are the whole preparation.
    /// </summary>
    LeaveOpen,

    /// <summary>
    /// Unplaced slots are filled from the class's preference order (SpellcastingComponent.PreferenceCandidates; DC1's
    /// NpcSpellLoadouts orders come with batch 15 step 8). NPCs and the PC Auto-prepare button. The fill offers each slot
    /// only spells of its own level, so a slot whose level offers no spell the slot rule accepts stays open even when a
    /// lower spell would fit (SPL-320).
    /// </summary>
    FillByPreference
}

/// <summary>One entry placed in one slot.</summary>
public sealed class PreparationPlacement
{
    public PreparedSpellEntry Entry;
    public SpellData Spell;
    public SpellSlot Slot;
    /// <summary>The level the spell is prepared as (its class level, a domain slot's level, or a metamagic spell's adjusted level).</summary>
    public int PreparedLevel;
    /// <summary>True when the slot's level is above <see cref="PreparedLevel"/> (R4, PHB p.178).</summary>
    public bool LowerInHigher => Slot != null && Slot.Level > PreparedLevel;
}

/// <summary>One entry no slot took, with the reason.</summary>
public sealed class PreparationRefusal
{
    public PreparedSpellEntry Entry;
    public string Reason;
}

/// <summary>The outcome of <see cref="PreparationPlan.Apply"/>: placed entries, refused entries with a reason, filled slots.</summary>
public sealed class PreparationReport
{
    public readonly List<PreparationPlacement> Placed = new List<PreparationPlacement>();
    public readonly List<PreparationRefusal> Refused = new List<PreparationRefusal>();
    /// <summary>The slots <see cref="FillRule.FillByPreference"/> filled after the entries.</summary>
    public readonly List<SpellSlot> Filled = new List<SpellSlot>();
    /// <summary>Slots of the prepared classes still empty after the preparation.</summary>
    public int OpenSlots;
    public FillRule Rule;

    public string Summary()
    {
        string refused = Refused.Count == 0
            ? string.Empty
            : " refused [" + string.Join("; ", Refused.Select(r => r.Entry + ": " + r.Reason)) + "]";
        return $"placed {Placed.Count}, refused {Refused.Count}, filled {Filled.Count}, open {OpenSlots} ({Rule}){refused}";
    }
}

/// <summary>
/// Preparation by entry (batch 15 step 6, SPL-015; Architecture "PreparationPlan" of docs/designs/npc_spellcasting_batch15.md).
/// Places a list of <see cref="PreparedSpellEntry"/> into a prepared caster's slots by a maximum bipartite matching
/// (Kuhn's augmenting paths) between entries and slots, so no entry is lost to its position in the list and the most
/// entries that the slots can hold are placed. A slot takes an entry when the slot's own rule accepts the spell
/// (<see cref="SpellcastingComponent.PreparationRefusal"/>, the same rule the PC preparation screen and PrepareSpellInSlot
/// use): the spell on the slot's list (its class's list, a domain slot's two domains, a specialist slot's school) at a
/// level no higher than the slot's (R4, PHB p.178; a domain slot too, DR5), the key score (R2, PHB p.8) and the alignment
/// ban (R6, PHB p.32, p.35). Ties: domain-only entries first, then regular-only, then flexible ones (a spell both a
/// regular and a domain or specialist slot take), then entries no slot of their own level takes (a lower spell in a
/// higher slot); each entry tries the slots of its own level before higher ones, regular slots before bonus slots; within
/// a group, entries keep their order. One rule for the PC and the NPC: PC creation and level-up leave the rest open, NPCs
/// and the Auto-prepare button fill it.
/// </summary>
public static class PreparationPlan
{
    /// <summary>
    /// Legacy positional id lists (CharacterCreationData.PreparedSpellSlotIds, NPCDefinition.PreparedSpellSlotIds) as
    /// entries, by id (SPL-015): empty ids (an open slot in the old order) are dropped, every other id is one entry for
    /// any prepared class, in list order.
    /// </summary>
    public static List<PreparedSpellEntry> EntriesFromIds(IEnumerable<string> ids, string className = null)
    {
        var result = new List<PreparedSpellEntry>();
        if (ids == null)
            return result;
        foreach (string id in ids)
        {
            if (!string.IsNullOrWhiteSpace(id))
                result.Add(new PreparedSpellEntry(id, className));
        }
        return result;
    }

    /// <summary>
    /// Prepares the slots of every prepared class of <paramref name="sc"/> (or of <paramref name="onlyClass"/>): clears
    /// them (a slot locked by Imbue with Spell Ability is kept as it is), places <paramref name="entries"/> by a maximum
    /// matching, then applies <paramref name="rule"/> to the rest. Entries for another class than
    /// <paramref name="onlyClass"/> are ignored.
    /// </summary>
    public static PreparationReport Apply(SpellcastingComponent sc, IList<PreparedSpellEntry> entries, FillRule rule, string onlyClass = null)
    {
        var report = new PreparationReport { Rule = rule };
        if (sc == null || sc.SpellSlots == null)
            return report;

        SpellDatabase.Init();
        List<string> classes = string.IsNullOrWhiteSpace(onlyClass)
            ? sc.GetPreparedCasterClassNames()
            : new List<string> { onlyClass };

        List<SpellSlot> slots = sc.SpellSlots
            .Where(s => s != null && !s.LockedByImbue && classes.Any(c => SameClass(c, s.CasterClassName)))
            .ToList();
        foreach (SpellSlot slot in slots)
            slot.Clear();

        // Resolve the entries.
        var live = new List<PreparedSpellEntry>();
        var spells = new List<SpellData>();
        if (entries != null)
        {
            foreach (PreparedSpellEntry entry in entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.SpellId))
                    continue;
                if (!string.IsNullOrWhiteSpace(entry.ClassName) && !classes.Any(c => SameClass(c, entry.ClassName)))
                {
                    if (string.IsNullOrWhiteSpace(onlyClass))
                        report.Refused.Add(new PreparationRefusal { Entry = entry, Reason = $"no prepared {entry.ClassName} class" });
                    continue;
                }
                SpellData spell = SpellDatabase.GetSpell(entry.SpellId);
                if (spell == null)
                {
                    report.Refused.Add(new PreparationRefusal { Entry = entry, Reason = "unknown spell id" });
                    continue;
                }
                live.Add(entry);
                spells.Add(spell);
            }
        }

        // The slots each entry may take, in the entry's preference order, and the entry's tie-break group.
        int n = live.Count;
        var candidates = new List<IList<int>>(n);
        var preparedLevels = new List<int[]>(n);
        var groups = new int[n];
        var firstRefusal = new string[n];
        var refusalFromHighSlot = new bool[n];
        for (int e = 0; e < n; e++)
        {
            PreparedSpellEntry entry = live[e];
            var accepted = new List<int>();
            int[] levels = new int[slots.Count];
            for (int s = 0; s < slots.Count; s++)
            {
                SpellSlot slot = slots[s];
                levels[s] = -1;
                if (!string.IsNullOrWhiteSpace(entry.ClassName) && !SameClass(entry.ClassName, slot.CasterClassName))
                    continue;
                if (entry.SlotLevel >= 0 && slot.Level != entry.SlotLevel)
                    continue;
                string refusal = sc.PreparationRefusal(spells[e], entry.Metamagic, slot);
                if (refusal != null)
                {
                    // The reason worth giving comes from a slot high enough for the spell (the alignment ban, the list,
                    // the key score), else from any slot (too low a level).
                    bool highEnough = slot.Level >= sc.PreparedLevelFor(spells[e], entry.Metamagic, slot);
                    if (firstRefusal[e] == null || (highEnough && !refusalFromHighSlot[e]))
                    {
                        firstRefusal[e] = refusal;
                        refusalFromHighSlot[e] = highEnough;
                    }
                    continue;
                }
                levels[s] = sc.PreparedLevelFor(spells[e], entry.Metamagic, slot);
                accepted.Add(s);
            }

            bool exactRegular = accepted.Any(s => slots[s].Level == levels[s] && !IsBonus(slots[s]));
            bool exactBonus = accepted.Any(s => slots[s].Level == levels[s] && IsBonus(slots[s]));
            groups[e] = exactBonus && !exactRegular ? 0 : exactRegular && !exactBonus ? 1 : exactRegular ? 2 : 3;
            int[] lv = levels;
            candidates.Add(accepted
                .OrderBy(s => slots[s].Level == lv[s] ? 0 : 1)
                .ThenBy(s => slots[s].Level)
                .ThenBy(s => IsBonus(slots[s]) ? 1 : 0)
                .ThenBy(s => s)
                .ToList());
            preparedLevels.Add(levels);
        }

        List<int> order = Enumerable.Range(0, n).OrderBy(e => groups[e]).ThenBy(e => e).ToList();
        var preferred = new List<ICollection<int>>(n);
        for (int e = 0; e < n; e++)
        {
            int[] lv = preparedLevels[e];
            preferred.Add(new HashSet<int>(candidates[e].Where(s => slots[s].Level == lv[s])));
        }
        int[] slotOfEntry = Match(n, slots.Count, candidates, order, preferred);

        // Within each set of interchangeable slots (one class, level and kind), the entries keep their list order.
        var byGroup = new Dictionary<string, List<int>>();
        for (int e = 0; e < n; e++)
        {
            if (slotOfEntry[e] < 0)
                continue;
            string key = GroupKey(slots[slotOfEntry[e]]);
            if (!byGroup.TryGetValue(key, out List<int> members))
                byGroup[key] = members = new List<int>();
            members.Add(e);
        }
        foreach (List<int> members in byGroup.Values)
        {
            List<int> groupSlots = members.Select(e => slotOfEntry[e]).OrderBy(s => s).ToList();
            members.Sort();
            for (int i = 0; i < members.Count; i++)
                slotOfEntry[members[i]] = groupSlots[i];
        }

        for (int e = 0; e < n; e++)
        {
            int s = slotOfEntry[e];
            if (s < 0)
            {
                string reason = candidates[e].Count == 0
                    ? (firstRefusal[e] ?? "no slot of its class and level")
                    : "every slot that takes it holds another entry";
                report.Refused.Add(new PreparationRefusal { Entry = live[e], Reason = reason });
                continue;
            }
            sc.PlaceInSlot(slots[s], spells[e], live[e].Metamagic);
            report.Placed.Add(new PreparationPlacement { Entry = live[e], Spell = spells[e], Slot = slots[s], PreparedLevel = preparedLevels[e][s] });
        }

        if (rule == FillRule.FillByPreference)
            Fill(sc, slots, report);

        report.OpenSlots = slots.Count(s => !s.HasSpell);
        sc.SyncPreparedSpellsFromSlots();

        string who = sc.Stats != null ? sc.Stats.CharacterName : sc.name;
        if (report.Refused.Count > 0)
            Debug.LogWarning($"[Preparation] {who}: {report.Summary()}");
        else
            Debug.Log($"[Preparation] {who}: {report.Summary()}");
        return report;
    }

    /// <summary>
    /// <see cref="FillRule.FillByPreference"/>: each empty slot, in slot order, from the preference candidates of its
    /// class, level and kind (<see cref="SpellcastingComponent.PreferenceCandidates"/>), cycling through them as the old
    /// auto-preparation did, so a caster with no entries prepares exactly what it prepared before step 6.
    /// </summary>
    private static void Fill(SpellcastingComponent sc, List<SpellSlot> slots, PreparationReport report)
    {
        var cycle = new Dictionary<string, int>();
        var cache = new Dictionary<string, List<SpellData>>();
        foreach (SpellSlot slot in slots)
        {
            if (slot.HasSpell)
                continue;
            string key = GroupKey(slot);
            if (!cache.TryGetValue(key, out List<SpellData> list))
                cache[key] = list = sc.PreferenceCandidates(slot);
            if (list == null || list.Count == 0)
                continue;
            cycle.TryGetValue(key, out int i);
            sc.PlaceInSlot(slot, list[i % list.Count], null);
            cycle[key] = i + 1;
            report.Filled.Add(slot);
        }
    }

    /// <summary>
    /// A maximum bipartite matching by augmenting paths (Kuhn's algorithm): entries are tried in <paramref name="order"/>,
    /// each over its <paramref name="candidates"/> in order, a free slot before an occupied one. A matched entry stays
    /// matched while later ones augment, and an entry that finds no augmenting path never finds one later (whatever the
    /// matching it starts from), so the matching is maximum and favours the entries earlier in <paramref name="order"/>.
    /// With <paramref name="preferred"/> (an entry's slots of its own level) it runs in two phases: first every entry, in
    /// order, over preferred edges only (paths that keep every entry on them in a preferred slot); then every entry still
    /// unplaced, in order, over the full search. So a spell goes up a level only after every entry has had its own level,
    /// and a lower spell that overflows never takes a higher slot a later entry needs at its own level (R4 as the last
    /// tie-break; batch 15 step 6 review). Returns each entry's slot, or -1.
    /// </summary>
    public static int[] Match(int entryCount, int slotCount, IList<IList<int>> candidates, IList<int> order,
        IList<ICollection<int>> preferred = null)
    {
        int[] slotOfEntry = Enumerable.Repeat(-1, entryCount).ToArray();
        int[] entryOfSlot = Enumerable.Repeat(-1, slotCount).ToArray();
        if (preferred != null)
        {
            foreach (int e in order)
                TryAugment(e, candidates, preferred, true, new bool[slotCount], slotOfEntry, entryOfSlot);
        }
        foreach (int e in order)
        {
            if (slotOfEntry[e] < 0)
                TryAugment(e, candidates, preferred, false, new bool[slotCount], slotOfEntry, entryOfSlot);
        }
        return slotOfEntry;
    }

    private static bool TryAugment(int e, IList<IList<int>> candidates, IList<ICollection<int>> preferred, bool preferredOnly,
        bool[] visited, int[] slotOfEntry, int[] entryOfSlot)
    {
        foreach (int s in candidates[e])
        {
            if (visited[s] || entryOfSlot[s] >= 0 || (preferredOnly && !preferred[e].Contains(s)))
                continue;
            visited[s] = true;
            entryOfSlot[s] = e;
            slotOfEntry[e] = s;
            return true;
        }
        foreach (int s in candidates[e])
        {
            if (visited[s] || (preferredOnly && !preferred[e].Contains(s)))
                continue;
            visited[s] = true;
            if (TryAugment(entryOfSlot[s], candidates, preferred, preferredOnly, visited, slotOfEntry, entryOfSlot))
            {
                entryOfSlot[s] = e;
                slotOfEntry[e] = s;
                return true;
            }
        }
        return false;
    }

    private static bool IsBonus(SpellSlot slot) => slot.IsDomainSlot || slot.IsSpecialistSlot;

    private static string GroupKey(SpellSlot slot)
        => (slot.CasterClassName ?? string.Empty).ToLowerInvariant() + "|" + slot.Level + "|"
           + (slot.IsDomainSlot ? "D" : slot.IsSpecialistSlot ? "S" : "R");

    private static bool SameClass(string a, string b) => string.Equals(a, b, System.StringComparison.OrdinalIgnoreCase);
}
