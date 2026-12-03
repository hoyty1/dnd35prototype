using System;
using System.Collections.Generic;

/// <summary>
/// One spell-like ability (Sp) of a creature or a race (batch 16 step 15, docs/designs/mm_specials_batch16.md; MM p.315,
/// PHB p.180): the spell it works like, its uses and its caster level. Data only; the rules are
/// <see cref="SpellLikeAbilityRules"/> and the uses left are <see cref="SpellLikeAbilityState"/>. A definition's or a
/// race's list is shared data: a creature gets clones (<see cref="Clone"/>).
/// </summary>
[Serializable]
public sealed class SpellLikeAbility
{
    /// <summary>The SpellId of the spell the ability works like (SpellNames).</summary>
    public string SpellId;

    /// <summary>Uses per day (or per hour with <see cref="PerHour"/>); 0 = at will (MM p.315: no use limit).</summary>
    public int UsesPerDay;

    /// <summary>
    /// True when <see cref="UsesPerDay"/> counts uses per hour: once per encounter, since the game has no clock between
    /// encounters and every encounter is shorter than an hour (delegated RAW reading DR1, RULES_COVERAGE 4.1).
    /// </summary>
    public bool PerHour;

    /// <summary>The stated caster level; 0 = the creature's Hit Dice (MM p.315).</summary>
    public int CasterLevel;

    /// <summary>True when the ability affects only its user (an entry's "self only").</summary>
    public bool SelfOnly;

    /// <summary>The Charisma score the ability needs (the gnome's 10, PHB p.17); 0 = none.</summary>
    public int MinCharisma;

    /// <summary>
    /// A racial modifier the entry adds to the ability's save DC (the svirfneblin's +4, MM p.132); 0 for most. Added to the
    /// MM p.315 DC by <see cref="SpellLikeAbilityRules.BuildSpell"/> (batch 16 step 17).
    /// </summary>
    public int DcBonus;

    /// <summary>A free note from the entry (e.g. "burrowing mammals only").</summary>
    public string Notes;

    /// <summary>Who granted it: <see cref="SourceRace"/>, <see cref="SourceCreature"/> or a test's own label.</summary>
    public string Source;

    public const string SourceRace = "race";
    public const string SourceCreature = "creature";

    /// <summary>True for an ability with no use limit.</summary>
    public bool IsAtWill => UsesPerDay <= 0;

    public SpellLikeAbility Clone() => (SpellLikeAbility)MemberwiseClone();

    /// <summary>A deep copy of <paramref name="list"/> (null stays null).</summary>
    public static List<SpellLikeAbility> CloneList(List<SpellLikeAbility> list)
    {
        if (list == null)
            return null;
        var copy = new List<SpellLikeAbility>(list.Count);
        for (int i = 0; i < list.Count; i++)
            copy.Add(list[i] != null ? list[i].Clone() : null);
        return copy;
    }

    /// <summary>"3/day", "1/hour" or "at will".</summary>
    public string DescribeFrequency() => IsAtWill ? "at will" : UsesPerDay + (PerHour ? "/hour" : "/day");

    public override string ToString() => $"{SpellId} {DescribeFrequency()}" + (CasterLevel > 0 ? $" CL {CasterLevel}" : "");
}

/// <summary>
/// The spell-like abilities a creature has and the uses it has left, by spell id (batch 16 step 15): one per
/// <see cref="CharacterStats"/> (<see cref="CharacterStats.SpellLikeAbilities"/>), read and spent by
/// <see cref="SpellLikeAbilityRules"/> for PCs and NPCs alike. An at-will ability always has a use left. Uses reset when
/// the creature spawns (an NPC: each encounter is a new creature) and at a full rest (a PC), DR1.
/// </summary>
public sealed class SpellLikeAbilityState
{
    private readonly List<SpellLikeAbility> _abilities = new List<SpellLikeAbility>();
    private readonly Dictionary<string, int> _usesLeft = new Dictionary<string, int>(StringComparer.Ordinal);

    /// <summary>The granted abilities, in grant order.</summary>
    public IReadOnlyList<SpellLikeAbility> Abilities => _abilities;

    public int Count => _abilities.Count;

    /// <summary>
    /// Grants a clone of <paramref name="ability"/> with its full uses. An ability of the same spell is replaced (uses are
    /// kept by spell id). False for a null ability or one with no spell id.
    /// </summary>
    public bool Grant(SpellLikeAbility ability)
    {
        if (ability == null || string.IsNullOrWhiteSpace(ability.SpellId))
            return false;
        SpellLikeAbility copy = ability.Clone();
        int index = IndexOf(copy.SpellId);
        if (index >= 0)
            _abilities[index] = copy;
        else
            _abilities.Add(copy);
        _usesLeft[copy.SpellId] = copy.IsAtWill ? 0 : copy.UsesPerDay;
        return true;
    }

    /// <summary>Removes every ability granted by <paramref name="source"/> (a race's list before it is granted again).</summary>
    public void RemoveFromSource(string source)
    {
        for (int i = _abilities.Count - 1; i >= 0; i--)
        {
            if (string.Equals(_abilities[i].Source, source, StringComparison.Ordinal))
            {
                _usesLeft.Remove(_abilities[i].SpellId);
                _abilities.RemoveAt(i);
            }
        }
    }

    /// <summary>The ability of <paramref name="spellId"/>, or null.</summary>
    public SpellLikeAbility Get(string spellId)
    {
        int index = IndexOf(spellId);
        return index >= 0 ? _abilities[index] : null;
    }

    public bool Has(string spellId) => IndexOf(spellId) >= 0;

    /// <summary>The uses left of <paramref name="spellId"/>: -1 at will, 0 when spent or not granted.</summary>
    public int UsesLeft(string spellId)
    {
        SpellLikeAbility ability = Get(spellId);
        if (ability == null)
            return 0;
        if (ability.IsAtWill)
            return -1;
        return _usesLeft.TryGetValue(spellId, out int left) ? left : 0;
    }

    /// <summary>True when <paramref name="spellId"/> is granted and has a use left (always, at will).</summary>
    public bool CanUse(string spellId)
    {
        SpellLikeAbility ability = Get(spellId);
        return ability != null && (ability.IsAtWill || UsesLeft(spellId) > 0);
    }

    /// <summary>Spends one use (none for an at-will ability). False when it cannot be used.</summary>
    public bool Spend(string spellId)
    {
        if (!CanUse(spellId))
            return false;
        SpellLikeAbility ability = Get(spellId);
        if (!ability.IsAtWill)
            _usesLeft[spellId] = UsesLeft(spellId) - 1;
        return true;
    }

    /// <summary>Gives back one use (a cast cancelled after its spend), never above the ability's uses.</summary>
    public void Refund(string spellId)
    {
        SpellLikeAbility ability = Get(spellId);
        if (ability == null || ability.IsAtWill)
            return;
        _usesLeft[spellId] = Math.Min(ability.UsesPerDay, UsesLeft(spellId) + 1);
    }

    /// <summary>Every ability back to its full uses (a full rest, a spawn; DR1).</summary>
    public void ResetForRest()
    {
        for (int i = 0; i < _abilities.Count; i++)
            _usesLeft[_abilities[i].SpellId] = _abilities[i].IsAtWill ? 0 : _abilities[i].UsesPerDay;
    }

    /// <summary>Removes every ability (a reused slot, CRE-046).</summary>
    public void Clear()
    {
        _abilities.Clear();
        _usesLeft.Clear();
    }

    /// <summary>The uses left by spell id, for the cast core's cancel snapshot (CastResourceSnapshot).</summary>
    public Dictionary<string, int> SnapshotUses() => new Dictionary<string, int>(_usesLeft, StringComparer.Ordinal);

    /// <summary>Puts back uses a <see cref="SnapshotUses"/> recorded.</summary>
    public void RestoreUses(Dictionary<string, int> snapshot)
    {
        if (snapshot == null)
            return;
        foreach (KeyValuePair<string, int> kv in snapshot)
        {
            if (Has(kv.Key))
                _usesLeft[kv.Key] = kv.Value;
        }
    }

    private int IndexOf(string spellId)
    {
        if (string.IsNullOrEmpty(spellId))
            return -1;
        for (int i = 0; i < _abilities.Count; i++)
        {
            if (string.Equals(_abilities[i].SpellId, spellId, StringComparison.Ordinal))
                return i;
        }
        return -1;
    }
}
