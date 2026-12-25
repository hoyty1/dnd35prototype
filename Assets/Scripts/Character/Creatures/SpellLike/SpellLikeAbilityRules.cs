using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The spell-like ability rules (batch 16 step 15, docs/designs/mm_specials_batch16.md; MM p.315, PHB p.180), one rule
/// for PCs and NPCs (docs/systems/PC_NPC_PARITY.md): the PC spell menu's "Spell-like abilities" block, the AI's
/// candidates (AiSpellLikeSource) and the cast core read the same tests, and every use is a cast of
/// <see cref="CastSourceKind.SpellLike"/> through the one cast core.
///
/// RAW applied (R1, R2; delegated RAW readings DR1, DR2 in docs/systems/RULES_COVERAGE.md 4.1):
/// - An SLA works like the spell of its name, but has no verbal, somatic or material component, no focus and no XP cost;
///   armor (arcane spell failure) never affects it; silence and deafness do not hinder it (no verbal component); it cannot
///   counterspell or be counterspelled; it uses no slot. Like a spell it is a standard action unless the spell's casting
///   time says otherwise, provokes attacks of opportunity, may be used defensively, can be disrupted, and meets spell
///   resistance and dispel magic (PHB p.180, MM p.315).
/// - Uses: at will, or a number per day (or per hour). The caster level is the one stated, else the creature's Hit Dice;
///   the save DC is 10 + the spell's level (the sorcerer/wizard version's, else cleric, druid, bard, paladin, ranger) + the
///   creature's Charisma modifier (MM p.315; SpellSaveDCRules.ExplainSpellLikeAbility). The gnome's list states its own
///   caster level (1st) and the same DC (PHB p.17).
/// - DR1: an NPC's uses reset at spawn (each encounter is a new creature); a PC's at a full rest; a per-hour use is once
///   per encounter.
/// - DR2: no metamagic on an SLA (the metamagic feats change spells a caster prepares or knows; an SLA is neither).
/// </summary>
public static class SpellLikeAbilityRules
{
    public const string RefusalNotGranted = "spell-like-not-granted";
    public const string RefusalNoUsesLeft = "spell-like-no-uses";
    public const string RefusalCharisma = "spell-like-charisma";
    public const string RefusalUnknownSpell = "spell-like-unknown-spell";
    public const string RefusalSelfOnlyTarget = "spell-like-self-only";
    public const string RefusalSummonedTravel = "spell-like-summoned-travel";

    /// <summary>The creature's ability state, or null.</summary>
    public static SpellLikeAbilityState StateOf(CharacterController creature)
        => creature != null && creature.Stats != null ? creature.Stats.SpellLikeAbilities : null;

    /// <summary>True when <paramref name="creature"/> has any spell-like ability whose Charisma gate it meets, used or not.</summary>
    public static bool HasAny(CharacterController creature)
    {
        SpellLikeAbilityState state = StateOf(creature);
        if (state == null || state.Count == 0)
            return false;
        for (int i = 0; i < state.Abilities.Count; i++)
        {
            if (MeetsCharismaGate(creature.Stats, state.Abilities[i]))
                return true;
        }
        return false;
    }

    /// <summary>True when <paramref name="creature"/> has a spell-like ability it may use now (<see cref="Refusal"/>).</summary>
    public static bool HasUsable(CharacterController creature)
    {
        SpellLikeAbilityState state = StateOf(creature);
        if (state == null)
            return false;
        for (int i = 0; i < state.Abilities.Count; i++)
        {
            if (Refusal(creature, state.Abilities[i].SpellId) == null)
                return true;
        }
        return false;
    }

    /// <summary>The abilities the PC menu lists for <paramref name="creature"/>: those whose Charisma gate it meets.</summary>
    public static List<SpellLikeAbility> Listed(CharacterController creature)
    {
        var list = new List<SpellLikeAbility>();
        SpellLikeAbilityState state = StateOf(creature);
        if (state == null)
            return list;
        for (int i = 0; i < state.Abilities.Count; i++)
        {
            if (MeetsCharismaGate(creature.Stats, state.Abilities[i]))
                list.Add(state.Abilities[i]);
        }
        return list;
    }

    /// <summary>True when the creature's Charisma meets the ability's gate (the gnome's 10, PHB p.17; a creature with no score fails a gate).</summary>
    public static bool MeetsCharismaGate(CharacterStats stats, SpellLikeAbility ability)
    {
        if (ability == null || ability.MinCharisma <= 0)
            return true;
        if (stats == null)
            return false;
        int cha = stats.EffectiveCHAScore;
        return cha != CharacterStats.NO_SCORE && cha >= ability.MinCharisma;
    }

    /// <summary>
    /// Why <paramref name="caster"/> cannot use its spell-like ability <paramref name="spellId"/> now, or null: not
    /// granted, a Charisma gate it fails, no use left, or a spell SpellDatabase lacks. The action, the target and the
    /// grapple are the cast core's other Legality tests.
    /// </summary>
    public static string Refusal(CharacterController caster, string spellId)
    {
        SpellLikeAbilityState state = StateOf(caster);
        SpellLikeAbility ability = state != null ? state.Get(spellId) : null;
        if (ability == null)
            return RefusalNotGranted;
        if (!MeetsCharismaGate(caster.Stats, ability))
            return RefusalCharisma;
        if (SpellDatabase.GetSpell(spellId) == null)
            return RefusalUnknownSpell;
        if (!state.CanUse(spellId))
            return RefusalNoUsesLeft;
        if (IsSummonedTravelOrConjuring(caster, spellId))
            return RefusalSummonedTravel;
        return null;
    }

    /// <summary>
    /// The spells a summoned monster may not use (PHB p.286, Summon Monster I: it cannot summon or otherwise conjure
    /// another creature, nor use any teleportation or planar travel ability; batch 16 step 17, AI-108): the summoning
    /// spells, Insect Plague (a Conjuration (Summoning) that brings locust swarms, PHB p.244), Mount (a conjured steed),
    /// the teleportation spells (Dimension Door) and the planar travel spells (Plane Shift; Blink, which shifts its user
    /// back and forth between the Material and the Ethereal Plane, PHB p.206, as Ethereal Jaunt moves it to the Ethereal
    /// Plane); the game's missing greater teleport and ethereal jaunt join by id when they are built (delegated RAW
    /// reading 2026-12-03, RULES_COVERAGE 4.1). Only the spell-like path (<see cref="Refusal"/>) asks this: a summon's
    /// slot and item casts are not gated (SPL-366; no Summon Monster or Summon Nature's Ally I-IV creature casts spells).
    /// </summary>
    public static readonly HashSet<string> SummonForbiddenSpellIds = new HashSet<string>(System.StringComparer.Ordinal)
    {
        DND35e.Identifiers.SpellNames.SUMMON_MONSTER_1, DND35e.Identifiers.SpellNames.SUMMON_MONSTER_2,
        DND35e.Identifiers.SpellNames.SUMMON_MONSTER_3, DND35e.Identifiers.SpellNames.SUMMON_MONSTER_4,
        DND35e.Identifiers.SpellNames.SUMMON_NATURES_ALLY_1, DND35e.Identifiers.SpellNames.SUMMON_NATURES_ALLY_2,
        DND35e.Identifiers.SpellNames.SUMMON_NATURES_ALLY_3, DND35e.Identifiers.SpellNames.SUMMON_NATURES_ALLY_4,
        DND35e.Identifiers.SpellNames.SUMMON_SWARM, DND35e.Identifiers.SpellNames.INSECT_PLAGUE, DND35e.Identifiers.SpellNames.MOUNT,
        DND35e.Identifiers.SpellNames.DIMENSION_DOOR, DND35e.Identifiers.SpellNames.PLANE_SHIFT, DND35e.Identifiers.SpellNames.BLINK,
        MonsterSpellLikeData.GreaterTeleport, MonsterSpellLikeData.EtherealJaunt
    };

    /// <summary>
    /// True when <paramref name="caster"/> is a summoned creature (GameManager.IsSummonedCreature, a PC's or an NPC's
    /// summon alike) and <paramref name="spellId"/> is one of <see cref="SummonForbiddenSpellIds"/> (PHB p.286).
    /// </summary>
    public static bool IsSummonedTravelOrConjuring(CharacterController caster, string spellId)
    {
        if (caster == null || spellId == null || !SummonForbiddenSpellIds.Contains(spellId))
            return false;
        GameManager gm = GameManager.Instance;
        return gm != null && gm.IsSummonedCreature(caster);
    }

    /// <summary>
    /// True when <paramref name="stats"/> has telepathy (the MM's "telepathy 100 ft.": a creature tag that starts with
    /// "Telepathy", as the mind flayer's and the succubus's "Telepathy100").
    /// </summary>
    public static bool IsTelepathic(CharacterStats stats) => TelepathyFeet(stats) > 0;

    /// <summary>The range of its telepathy in feet, the number in the tag; 0 when it has none.</summary>
    public static int TelepathyFeet(CharacterStats stats)
    {
        const string prefix = "Telepathy";
        if (stats == null || stats.CreatureTags == null)
            return 0;
        for (int i = 0; i < stats.CreatureTags.Count; i++)
        {
            string tag = stats.CreatureTags[i];
            if (tag != null && tag.StartsWith(prefix, System.StringComparison.Ordinal))
                return int.TryParse(tag.Substring(prefix.Length), out int feet) ? feet : 100;
        }
        return 0;
    }

    /// <summary>
    /// True when <paramref name="caster"/>'s ability <paramref name="spellId"/> affects only its user (an MM entry's "self
    /// only", <see cref="SpellLikeAbility.SelfOnly"/>; delegated RAW reading 2026-12-03, RULES_COVERAGE 4.1).
    /// </summary>
    public static bool IsSelfOnly(CharacterController caster, string spellId)
    {
        SpellLikeAbilityState state = StateOf(caster);
        SpellLikeAbility ability = state != null ? state.Get(spellId) : null;
        return ability != null && ability.SelfOnly;
    }

    /// <summary>True when <paramref name="source"/> is a use of a "self only" ability of <paramref name="caster"/> (<see cref="IsSelfOnly"/>).</summary>
    public static bool IsSelfOnlyUse(CharacterController caster, CastSource source)
        => source != null && source.IsSpellLike && IsSelfOnly(caster, source.SpellLikeId);

    /// <summary>
    /// The target test of a use of <paramref name="spellId"/> (batch 16 step 16 review, SPL-364): a "self only" ability may
    /// target only its user, so another creature is refused (<see cref="RefusalSelfOnlyTarget"/>). Null when the use may
    /// target <paramref name="target"/> (or names none: an area's aim). The cast core's Legality stage runs it for every
    /// caster, PC or NPC; the PC aim casts such an ability on its user (GameManager.BeginPendingSpellTargeting) and the AI
    /// aims it there (AIService), both only choosing inside this rule.
    /// </summary>
    public static string TargetRefusal(CharacterController caster, string spellId, CharacterController target)
    {
        if (target == null || target == caster)
            return null;
        return IsSelfOnly(caster, spellId) ? RefusalSelfOnlyTarget : null;
    }

    /// <summary>The log line of a <see cref="Refusal"/> or <see cref="TargetRefusal"/> code.</summary>
    public static string DescribeRefusal(string refusal, string casterName, string spellName)
    {
        switch (refusal)
        {
            case RefusalSelfOnlyTarget:
                return $"{casterName} can use {spellName} only on itself: the ability is self only.";
            case RefusalNotGranted:
                return $"{casterName} has no spell-like ability {spellName}.";
            case RefusalCharisma:
                return $"{casterName} cannot use {spellName}: its Charisma is too low for the ability (PHB p.17).";
            case RefusalUnknownSpell:
                return $"{casterName} cannot use {spellName}: the spell it works like is not in the game.";
            case RefusalNoUsesLeft:
                return $"{casterName} has no use of {spellName} left today (MM p.315).";
            case RefusalSummonedTravel:
                return $"{casterName} cannot use {spellName}: a summoned creature cannot summon, conjure, teleport or travel to another plane (PHB p.286).";
            default:
                return null;
        }
    }

    /// <summary>
    /// The caster level of <paramref name="ability"/> for <paramref name="stats"/> (MM p.315): the stated level less the
    /// negative levels (DMG p.293), else the creature's Hit Dice (CasterLevelRules.HitDiceCasterLevel). Either way a worn
    /// item's caster level bonus (WondrousCasterLevelBonus) is added, as the Hit Dice level adds it (delegated RAW reading
    /// 2026-12-03, RULES_COVERAGE 4.1 reading 13). At least 1.
    /// </summary>
    public static int CasterLevel(CharacterStats stats, SpellLikeAbility ability)
    {
        if (ability != null && ability.CasterLevel > 0)
        {
            int level = Mathf.Max(0, ability.CasterLevel - (stats != null ? stats.NegativeLevelCount : 0));
            if (level > 0 && stats != null)
                level += Mathf.Max(0, stats.WondrousCasterLevelBonus);
            return Mathf.Max(1, level);
        }
        return CasterLevelRules.HitDiceCasterLevel(stats);
    }

    /// <summary>
    /// The source of a use of <paramref name="spellId"/> by <paramref name="caster"/>: <see cref="CastSourceKind.SpellLike"/>
    /// with the ability's id and caster level.
    /// </summary>
    public static CastSource SourceFor(CharacterController caster, string spellId)
    {
        SpellLikeAbilityState state = StateOf(caster);
        SpellLikeAbility ability = state != null ? state.Get(spellId) : null;
        return new CastSource
        {
            Kind = CastSourceKind.SpellLike,
            SpellLikeId = spellId,
            SpellLikeCasterLevel = CasterLevel(caster != null ? caster.Stats : null, ability)
        };
    }

    /// <summary>
    /// The spell a use of <paramref name="spellId"/> casts: a clone of the database spell (never the template) with
    /// - its save DC preset to the spell-like DC (10 + level + Charisma modifier, MM p.315; SpellSaveDCRules.Explain
    ///   honours a preset DC), so every reader of the cast's DC gets it;
    /// - its level set to the spell-like level (the sorcerer/wizard version's, else cleric, druid, bard, paladin, ranger;
    ///   MM p.315, SpellSaveDCRules.GetSpellLikeAbilityLevel), so the checks that read the spell's level (casting
    ///   defensively DC 15 + level, the grappled DC 20 + level, the damage disruption DC, a globe's level limit) read the
    ///   level the DC uses: delegated RAW reading 2026-12-03 (RULES_COVERAGE 4.1, reading 12);
    /// - its dice fixed at the ability's caster level (SpellDiceRules.BakeForCasterLevel, as a scroll's or wand's are), so
    ///   the generic dice roll at the stated caster level or the Hit Dice, never a casting class's level (MM p.315).
    /// Null for an unknown spell.
    /// </summary>
    public static SpellData BuildSpell(CharacterController caster, string spellId)
    {
        SpellData template = SpellDatabase.GetSpell(spellId);
        if (template == null)
            return null;
        SpellData spell = SpellCastRequest.CloneForCast(template);
        SpellLikeAbilityState state = StateOf(caster);
        SpellLikeAbility ability = state != null ? state.Get(spellId) : null;
        // The MM p.315 DC, plus an entry's racial modifier (the svirfneblin's +4, MM p.132; batch 16 step 17).
        spell.SaveDC = SpellSaveDCRules.ExplainSpellLikeAbility(caster != null ? caster.Stats : null, template).Total
            + (ability != null ? ability.DcBonus : 0);
        // A telepathic user's language-dependent ability needs no sound (delegated RAW reading 2026-12-02 for step 17, MM
        // p.187; LanguageDependentRules.SpellProblem reads it).
        spell.SpellLikeTelepathic = IsTelepathic(caster != null ? caster.Stats : null);
        spell.SpellLevel = SpellSaveDCRules.GetSpellLikeAbilityLevel(template);
        SpellDiceRules.BakeForCasterLevel(spell, SourceFor(caster, spellId).SpellLikeCasterLevel ?? CasterLevelRules.HitDiceCasterLevel(caster != null ? caster.Stats : null));
        return spell;
    }

    /// <summary>
    /// An AI candidate for a use of <paramref name="spellId"/>: <see cref="BuildSpell"/> tagged with its source
    /// (SpellData.AiSpellLikeSource), which SpellCastRequest.ForAI and AiSourceFor read, so the AI's probes and its cast
    /// use the ability, not a slot. Null for an unknown spell.
    /// </summary>
    public static SpellData AiCandidate(CharacterController caster, string spellId)
    {
        SpellData spell = BuildSpell(caster, spellId);
        if (spell != null)
            spell.AiSpellLikeSource = SourceFor(caster, spellId);
        return spell;
    }

    /// <summary>Spends one use of <paramref name="spellId"/> (none for an at-will ability). False when it cannot be used.</summary>
    public static bool Spend(CharacterController caster, string spellId)
    {
        SpellLikeAbilityState state = StateOf(caster);
        return state != null && state.Spend(spellId);
    }

    /// <summary>
    /// Grants each ability of <paramref name="abilities"/> to <paramref name="stats"/> as <paramref name="source"/>, with
    /// its full uses, after removing that source's earlier grants. An ability whose spell SpellDatabase lacks is left out
    /// and logged (delegated RAW reading DR4: without the spell there is no ability). Returns how many were granted.
    /// </summary>
    public static int GrantAll(CharacterStats stats, List<SpellLikeAbility> abilities, string source)
    {
        if (stats == null)
            return 0;
        if (stats.SpellLikeAbilities == null)
            stats.SpellLikeAbilities = new SpellLikeAbilityState();
        stats.SpellLikeAbilities.RemoveFromSource(source);
        if (abilities == null)
            return 0;
        int granted = 0;
        for (int i = 0; i < abilities.Count; i++)
        {
            SpellLikeAbility ability = abilities[i];
            if (ability == null || string.IsNullOrWhiteSpace(ability.SpellId))
                continue;
            if (SpellDatabase.GetSpell(ability.SpellId) == null)
            {
                Debug.LogWarning($"[SpellLike] {stats.CharacterName}: spell-like ability '{ability.SpellId}' left out, no such spell (DR4).");
                continue;
            }
            SpellLikeAbility copy = ability.Clone();
            copy.Source = source;
            if (stats.SpellLikeAbilities.Grant(copy))
                granted++;
        }
        return granted;
    }

    /// <summary>The day's uses back (DR1: a PC's full rest; an NPC's spawn is a new state).</summary>
    public static void ResetForRest(CharacterStats stats)
    {
        stats?.SpellLikeAbilities?.ResetForRest();
    }

    /// <summary>"Ghost Sound (1/1 today)" or "Light (at will)" for the PC menu.</summary>
    public static string DescribeUses(CharacterController creature, SpellLikeAbility ability)
    {
        if (ability == null)
            return "";
        if (ability.IsAtWill)
            return "at will";
        SpellLikeAbilityState state = StateOf(creature);
        int left = state != null ? state.UsesLeft(ability.SpellId) : 0;
        return $"{left}/{ability.UsesPerDay} {(ability.PerHour ? "this encounter" : "today")}";
    }
}
