using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Canonical damage/mitigation model used by weapon and spell damage resolution.
/// Supports D&D-style DR X/bypass, flat resistance by type, and immunity by type.
/// </summary>
[Flags]
public enum DamageBypassTag
{
    None = 0,
    Bludgeoning = 1 << 0,
    Piercing = 1 << 1,
    Slashing = 1 << 2,
    Magic = 1 << 3,
    Silver = 1 << 4,
    ColdIron = 1 << 5,
    Adamantine = 1 << 6,
    Good = 1 << 7,
    Evil = 1 << 8,
    Lawful = 1 << 9,
    Chaotic = 1 << 10,
    Ranged = 1 << 11,
}

public enum DamageType
{
    Untyped,
    Bludgeoning,
    Piercing,
    Slashing,
    Fire,
    Cold,
    Acid,
    Electricity,
    Sonic,
    Force,
    Positive,
    Negative,
}

public enum AttackSource
{
    Weapon,
    Spell,
    Natural,
    Other,
}

[Serializable]
public class DamageReductionEntry
{
    public int Amount;
    public DamageBypassTag BypassAnyTag = DamageBypassTag.None;
    public bool AppliesToRangedOnly;

    public string GetDisplayString()
    {
        string ranged = AppliesToRangedOnly ? " (ranged only)" : "";
        string bypass = BypassAnyTag == DamageBypassTag.None ? "—" : DamageTextUtils.FormatBypassTags(BypassAnyTag);
        return $"DR {Amount}/{bypass}{ranged}";
    }
}

[Serializable]
public class DamageResistanceEntry
{
    public DamageType Type = DamageType.Untyped;
    public int Amount;

    public string GetDisplayString() => $"Resist {Amount} {DamageTextUtils.GetDamageTypeDisplay(Type)}";
}

public class DamagePacket
{
    public int RawDamage;
    public HashSet<DamageType> Types = new HashSet<DamageType>();
    public DamageBypassTag AttackTags = DamageBypassTag.None;
    public bool IsRanged;
    public bool IsNonlethal;
    public AttackSource Source = AttackSource.Other;
    public string SourceName;
    /// <summary>
    /// True if the damage source allowed a save for half damage (Reflex half, etc.).
    /// Used by Fire Shield: if the protected element damage source allows a save for half,
    /// the character takes 0 damage instead (50% of half = 0). PHB p.230
    /// </summary>
    public bool SavedForHalf;
    /// <summary>
    /// The creature whose effect deals the damage (a Fire Shield's wearer, a breath weapon's breather, a swarm), or null
    /// when the caller does not name one (GameManager.DealDamage then takes the caster of the cast in progress, if any).
    /// Read only by the "disturbed by a foe's effect" trigger of the bombardier beetle's acid spray (MM p.285, D1).
    /// </summary>
    public CharacterController SourceCreature;
}

public class DamageResolutionResult
{
    /// <summary>Who took the damage, for the log (GameManager.DescribeMitigation); set by GameManager.ApplyDamagePacket, else null.</summary>
    public CharacterController Target;
    public int RawDamage;
    public int DamageAfterImmunity;
    public int ProtectionFromEnergyAbsorbed;
    public int DamageAfterProtectionFromEnergy;
    public int ResistanceApplied;
    public int DamageAfterResistance;
    public int DamageReductionApplied;
    public int FinalDamage;
    public bool ImmunityTriggered;
    public DamageType ImmunityType = DamageType.Untyped;
    /// <summary>The immunity is to weapons, whatever their type (a swarm's; CharacterStats.IsImmuneToWeaponPacket).</summary>
    public bool ImmuneToWeapons;
    public bool ProtectionFromEnergyDischarged;
    public List<string> Notes = new List<string>();

    public int TotalPrevented => Math.Max(0, RawDamage - FinalDamage);

    public string GetMitigationSummary()
    {
        if (RawDamage <= 0) return "";
        var parts = new List<string>();

        if (ImmunityTriggered)
            parts.Add($"Immune to {DamageTextUtils.GetDamageTypeDisplay(ImmunityType)} (blocked {RawDamage})");
        else
        {
            if (ProtectionFromEnergyAbsorbed > 0) parts.Add($"Protection absorbs {ProtectionFromEnergyAbsorbed}");
            if (ResistanceApplied > 0) parts.Add($"Resist {ResistanceApplied}");
            if (DamageReductionApplied > 0) parts.Add($"DR {DamageReductionApplied}");
        }

        if (Notes != null)
        {
            for (int i = 0; i < Notes.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(Notes[i]))
                    parts.Add(Notes[i]);
            }
        }

        if (parts.Count == 0) return "";
        return string.Join(" + ", parts);
    }
}

public static class DamageTextUtils
{
    public static string GetDamageTypeDisplay(DamageType type)
    {
        switch (type)
        {
            case DamageType.Bludgeoning: return "bludgeoning";
            case DamageType.Piercing: return "piercing";
            case DamageType.Slashing: return "slashing";
            case DamageType.Fire: return "fire";
            case DamageType.Cold: return "cold";
            case DamageType.Acid: return "acid";
            case DamageType.Electricity: return "electricity";
            case DamageType.Sonic: return "sonic";
            case DamageType.Force: return "force";
            case DamageType.Positive: return "positive";
            case DamageType.Negative: return "negative";
            default: return "untyped";
        }
    }

    public static string FormatDamageTypes(IEnumerable<DamageType> types)
    {
        if (types == null) return "untyped";
        var ordered = types.Where(t => t != DamageType.Untyped).Distinct().Select(GetDamageTypeDisplay).ToList();
        return ordered.Count == 0 ? "untyped" : string.Join("/", ordered);
    }

    public static string FormatBypassTags(DamageBypassTag tags)
    {
        if (tags == DamageBypassTag.None) return "none";
        var parts = new List<string>();
        if (tags.HasFlag(DamageBypassTag.Bludgeoning)) parts.Add("bludgeoning");
        if (tags.HasFlag(DamageBypassTag.Piercing)) parts.Add("piercing");
        if (tags.HasFlag(DamageBypassTag.Slashing)) parts.Add("slashing");
        if (tags.HasFlag(DamageBypassTag.Magic)) parts.Add("magic");
        if (tags.HasFlag(DamageBypassTag.Silver)) parts.Add("silver");
        if (tags.HasFlag(DamageBypassTag.ColdIron)) parts.Add("cold iron");
        if (tags.HasFlag(DamageBypassTag.Adamantine)) parts.Add("adamantine");
        if (tags.HasFlag(DamageBypassTag.Good)) parts.Add("good");
        if (tags.HasFlag(DamageBypassTag.Evil)) parts.Add("evil");
        if (tags.HasFlag(DamageBypassTag.Lawful)) parts.Add("lawful");
        if (tags.HasFlag(DamageBypassTag.Chaotic)) parts.Add("chaotic");
        if (tags.HasFlag(DamageBypassTag.Ranged)) parts.Add("ranged");
        return string.Join("/", parts);
    }

    public static HashSet<DamageType> ParseDamageTypes(string source)
    {
        var set = new HashSet<DamageType>();
        if (string.IsNullOrWhiteSpace(source))
        {
            set.Add(DamageType.Untyped);
            return set;
        }

        string normalized = source.ToLowerInvariant().Replace(" ", "").Replace("_", "").Replace("-", "");
        var tokens = normalized.Split(new[] { '/', ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var token in tokens)
        {
            switch (token)
            {
                case "bludgeoning": set.Add(DamageType.Bludgeoning); break;
                case "piercing": set.Add(DamageType.Piercing); break;
                case "slashing": set.Add(DamageType.Slashing); break;
                case "fire": set.Add(DamageType.Fire); break;
                case "cold": set.Add(DamageType.Cold); break;
                case "acid": set.Add(DamageType.Acid); break;
                case "electricity":
                case "lightning": set.Add(DamageType.Electricity); break;
                case "sonic": set.Add(DamageType.Sonic); break;
                case "force": set.Add(DamageType.Force); break;
                case "positive":
                case "positiveenergy": set.Add(DamageType.Positive); break;
                case "negative":
                case "negativeenergy": set.Add(DamageType.Negative); break;
            }
        }

        if (set.Count == 0) set.Add(DamageType.Untyped);
        return set;
    }

    public static DamageType ParseSingleDamageType(string source)
    {
        var parsed = ParseDamageTypes(source);
        return parsed.FirstOrDefault();
    }

    public static DamageBypassTag ParseBypassTags(string source)
    {
        if (string.IsNullOrWhiteSpace(source)) return DamageBypassTag.None;
        string normalized = source.ToLowerInvariant().Replace("_", " ").Replace("-", " ");
        var tokens = normalized.Split(new[] { '/', ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries);
        DamageBypassTag tags = DamageBypassTag.None;

        foreach (var token in tokens)
        {
            string t = token.Trim();
            switch (t)
            {
                case "bludgeoning": tags |= DamageBypassTag.Bludgeoning; break;
                case "piercing": tags |= DamageBypassTag.Piercing; break;
                case "slashing": tags |= DamageBypassTag.Slashing; break;
                case "magic": tags |= DamageBypassTag.Magic; break;
                case "silver":
                case "silvered": tags |= DamageBypassTag.Silver; break;
                case "cold iron":
                case "coldiron": tags |= DamageBypassTag.ColdIron; break;
                case "adamantine": tags |= DamageBypassTag.Adamantine; break;
                case "good": tags |= DamageBypassTag.Good; break;
                case "evil": tags |= DamageBypassTag.Evil; break;
                case "lawful": tags |= DamageBypassTag.Lawful; break;
                case "chaotic": tags |= DamageBypassTag.Chaotic; break;
                case "ranged":
                case "arrow":
                case "arrows": tags |= DamageBypassTag.Ranged; break;
            }
        }

        return tags;
    }
}

/// <summary>
/// Packets for damage that is not a weapon hit (SPL-004). Every such damage goes through
/// <see cref="CharacterStats.ApplyIncomingDamage"/> (normally through <c>GameManager.DealDamage</c>), which applies
/// immunity and resistance by type and damage reduction only for weapon and natural attacks.
/// RAW: damage reduction does not reduce energy damage (even nonmagical), spells, spell-like abilities or supernatural
/// abilities (MM p.307); it does reduce a swarm's attack, which is nonmagical (MM p.316); resistance to energy ignores
/// the stated amount each time the creature takes damage of that type (MM p.314).
/// </summary>
public static class DamagePackets
{
    /// <summary>Acid, cold, electricity, fire or sonic.</summary>
    public static bool IsEnergy(DamageType type)
        => type == DamageType.Fire || type == DamageType.Cold || type == DamageType.Acid
            || type == DamageType.Electricity || type == DamageType.Sonic;

    /// <summary>Bludgeoning, piercing or slashing.</summary>
    public static bool IsPhysical(DamageType type)
        => type == DamageType.Bludgeoning || type == DamageType.Piercing || type == DamageType.Slashing;

    /// <summary>The damage-reduction bypass tag of a physical damage type (none for other types).</summary>
    public static DamageBypassTag PhysicalTag(DamageType type)
    {
        switch (type)
        {
            case DamageType.Bludgeoning: return DamageBypassTag.Bludgeoning;
            case DamageType.Piercing: return DamageBypassTag.Piercing;
            case DamageType.Slashing: return DamageBypassTag.Slashing;
            default: return DamageBypassTag.None;
        }
    }

    /// <summary>
    /// Damage from a spell or spell-like effect, of one type: immunity and resistance of that type apply, damage
    /// reduction never does (MM p.307; Spiritual Weapon "strikes as a spell", PHB p.283).
    /// <paramref name="savedForHalf"/> is true when the target made a Reflex save for half, which Fire Shield turns
    /// into no damage (PHB p.230).
    /// </summary>
    public static DamagePacket Spell(string sourceName, DamageType type, bool savedForHalf = false, bool isRanged = false)
        => new DamagePacket
        {
            Types = new HashSet<DamageType> { type },
            AttackTags = DamageBypassTag.None,
            IsRanged = isRanged,
            IsNonlethal = false,
            Source = AttackSource.Spell,
            SourceName = sourceName,
            SavedForHalf = savedForHalf,
        };

    /// <summary>
    /// Damage from a supernatural ability such as a breath weapon: immunity and resistance apply, damage reduction does
    /// not (MM p.307).
    /// </summary>
    public static DamagePacket Supernatural(string sourceName, DamageType type, bool savedForHalf = false)
        => new DamagePacket
        {
            Types = new HashSet<DamageType> { type },
            AttackTags = DamageBypassTag.None,
            IsRanged = false,
            IsNonlethal = false,
            Source = AttackSource.Other,
            SourceName = sourceName,
            SavedForHalf = savedForHalf,
        };

    /// <summary>
    /// Damage from a weapon hit rolled outside the weapon attack pipeline (a snatched arrow thrown back, PHB p.101; demon
    /// armor's claws): typed physical damage of the weapon, with <paramref name="extraTags"/> (the weapon's magic,
    /// material or alignment, DMG p.291), so damage reduction applies unless the tags bypass it (CMB-013).
    /// </summary>
    public static DamagePacket Weapon(string sourceName, DamageType type, DamageBypassTag extraTags = DamageBypassTag.None,
        bool isRanged = false, CharacterController sourceCreature = null)
        => new DamagePacket
        {
            Types = new HashSet<DamageType> { type },
            AttackTags = PhysicalTag(type) | extraTags | (isRanged ? DamageBypassTag.Ranged : DamageBypassTag.None),
            IsRanged = isRanged,
            IsNonlethal = false,
            Source = AttackSource.Weapon,
            SourceName = sourceName,
            SourceCreature = sourceCreature,
        };

    /// <summary>
    /// Falling damage (DMG p.303; batch 16 step 6, FallingRules): untyped, not a weapon or natural attack, so damage
    /// reduction does not apply (MM p.307 names the attacks it reduces) and no energy resistance matches it.
    /// </summary>
    public static DamagePacket Falling(string cause = null)
        => new DamagePacket
        {
            Types = new HashSet<DamageType> { DamageType.Untyped },
            AttackTags = DamageBypassTag.None,
            IsRanged = false,
            IsNonlethal = false,
            Source = AttackSource.Other,
            SourceName = string.IsNullOrEmpty(cause) ? "Falling" : "Falling (" + cause + ")",
        };

    /// <summary>
    /// The hit point a bleeding wound costs each round (MM p.238; <see cref="BleedingRules"/>): untyped and no attack, so
    /// neither damage reduction nor resistance applies.
    /// </summary>
    public static DamagePacket Bleeding()
        => new DamagePacket
        {
            Types = new HashSet<DamageType> { DamageType.Untyped },
            AttackTags = DamageBypassTag.None,
            IsRanged = false,
            IsNonlethal = false,
            Source = AttackSource.Other,
            SourceName = "Bleeding",
        };

    /// <summary>
    /// Damage from a creature's own nonmagical attack that is not a weapon roll (a swarm attack, spittle): physical
    /// damage counts as a natural attack, so damage reduction applies unless the damage type bypasses it (MM p.316);
    /// energy damage ignores damage reduction (MM p.307).
    /// </summary>
    public static DamagePacket CreatureAttack(string sourceName, DamageType type, bool isRanged = false)
    {
        bool physical = IsPhysical(type);
        return new DamagePacket
        {
            Types = new HashSet<DamageType> { type },
            AttackTags = PhysicalTag(type) | (isRanged && physical ? DamageBypassTag.Ranged : DamageBypassTag.None),
            IsRanged = isRanged,
            IsNonlethal = false,
            Source = physical ? AttackSource.Natural : AttackSource.Other,
            SourceName = sourceName,
        };
    }
}
