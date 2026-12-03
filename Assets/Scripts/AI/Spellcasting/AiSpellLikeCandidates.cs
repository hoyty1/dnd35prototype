using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The spell-like abilities an AI-run creature would use (batch 16 step 16, b16-spell-like-ai; design choice DC5,
/// docs/designs/mm_specials_batch16.md): each usable one becomes a candidate in the AI's spell chooser
/// (AIService.ScoreCastableSpells, after the slots' and the items' candidates), scored on the same expected-hit-point
/// scale as a slot's spell, as the ability's own clone (SpellLikeAbilityRules.AiCandidate: the MM p.315 DC and level preset,
/// the dice at the ability's caster level) carrying its source (SpellData.AiSpellLikeSource). The AI's legality probes then
/// test the spell-like cast (SpellCastRequest.ForAI and AiSourceFor read the source), and the chosen one is cast through the
/// catalog's cast entry (the cast core spends a use, not a slot), the rule the PC's spell menu block runs. Modelled on
/// <see cref="AiItemCastCandidates"/>: stateless, tactics only (the rules are SpellLikeAbilityRules' and the cast core's).
/// <list type="bullet">
/// <item>Usable: granted, its Charisma gate met, its spell in the game and a use left (SpellLikeAbilityRules.Refusal); an
/// at-will ability always has one (MM p.315).</item>
/// <item>Worth weighing: these skips run before the cap (no modelled combat effect, a caster choice the AI cannot give, a
/// buff still active on the user, a casting action the creature cannot take now, CastActionRules.Refusal), so an ability
/// they skip never takes another's place (DC5: detect evil, continual flame are skipped). The chooser's later tests (the
/// cast core's other caster tests, an area's aim, the self-cast probe of a "self only" ability) run after it.</item>
/// <item>At most <see cref="MaxSpellLikeCandidates"/> per decision (DC5; AiDecisionTimer reports the time), the highest
/// spell levels first, then the most uses left (at will first), then the grant order.</item>
/// <item>Valued and aimed at the ability's caster level (MM p.315: the stated one, else the Hit Dice):
/// <see cref="AiItemCastCandidates.CasterLevelFor"/> and <see cref="AiItemCastCandidates.RangeSquaresFor"/> read the
/// source for the AI's spell resistance, duration and range terms; no slot reserve applies (the resource term is 0).</item>
/// </list>
/// </summary>
public static class AiSpellLikeCandidates
{
    /// <summary>At most this many spell-like candidates per decision (DC5).</summary>
    public const int MaxSpellLikeCandidates = 6;

    /// <summary>True when <paramref name="spell"/> is a spell-like candidate (it carries its ability's source).</summary>
    public static bool IsSpellLikeCandidate(SpellData spell) => spell != null && spell.AiSpellLikeSource != null;

    /// <summary>
    /// Whether <paramref name="caster"/> has anything the AI's spell walk may cast: a casting class (CharacterStats.IsSpellcaster)
    /// or a spell-like ability it may use now with a modelled combat effect (<see cref="HasUsableCombatAbility"/>). The gate
    /// of the AI's cast entry points (AIService.TryExecuteSpellcastAction, BestSpellValueThisTurn, the ranged and grappled
    /// cast tests; F3: an SLA-only creature such as an imp has no SpellcastingComponent), so a gnome's ghost sound alone
    /// does not send it through the spell walk each turn. The rules' and the catalog's gates keep
    /// SpellLikeAbilityRules.HasUsable.
    /// </summary>
    public static bool CanCastAnything(CharacterController caster)
        => caster != null && caster.Stats != null && (caster.Stats.IsSpellcaster || HasUsableCombatAbility(caster));

    /// <summary>
    /// Whether <paramref name="caster"/> has a spell-like ability it may use now (SpellLikeAbilityRules.Refusal) whose spell
    /// has a modelled combat effect (AISpellcastingStrategist.HasNoModelledCombatEffect): read from the state, no clone built
    /// (the runtime twin of <see cref="DefinitionHasCombatAbility"/>).
    /// </summary>
    public static bool HasUsableCombatAbility(CharacterController caster)
    {
        SpellLikeAbilityState state = SpellLikeAbilityRules.StateOf(caster);
        if (state == null || state.Count == 0)
            return false;
        for (int i = 0; i < state.Abilities.Count; i++)
        {
            SpellLikeAbility ability = state.Abilities[i];
            if (ability == null || SpellLikeAbilityRules.Refusal(caster, ability.SpellId) != null)
                continue;
            if (!AISpellcastingStrategist.HasNoModelledCombatEffect(SpellDatabase.GetSpell(ability.SpellId)))
                return true;
        }
        return false;
    }

    /// <summary>
    /// The spell-like candidates of <paramref name="caster"/> now, at most <see cref="MaxSpellLikeCandidates"/>, each a clone
    /// with SpellData.AiSpellLikeSource set. <paramref name="considered"/> counts the granted abilities looked at.
    /// <paramref name="log"/>: log why an ability is no candidate (the cast's own walk, not every planning call). Empty
    /// for a creature with no ability.
    /// </summary>
    public static List<SpellData> Candidates(CharacterController caster, bool log, out int considered)
    {
        considered = 0;
        var result = new List<SpellData>();
        SpellLikeAbilityState state = SpellLikeAbilityRules.StateOf(caster);
        if (caster == null || caster.Stats == null || state == null || state.Count == 0)
            return result;

        var built = new List<(SpellData spell, int level, int uses)>();
        for (int i = 0; i < state.Abilities.Count; i++)
        {
            SpellLikeAbility ability = state.Abilities[i];
            if (ability == null)
                continue;
            considered++;
            SpellData candidate = Build(caster, ability.SpellId, out string refusal);
            if (candidate == null)
            {
                if (log)
                    Debug.Log($"[AI][Spell] {caster.Stats.CharacterName}: spell-like {ability.SpellId} is no candidate ({refusal}).");
                continue;
            }
            int uses = state.UsesLeft(ability.SpellId);
            built.Add((candidate, candidate.SpellLevel, uses < 0 ? int.MaxValue : uses));
        }

        // DC5's order: the highest spell levels first, then the most uses left (at will first); a stable insertion keeps
        // the grant order among equals.
        var ordered = new List<(SpellData spell, int level, int uses)>(built.Count);
        for (int i = 0; i < built.Count; i++)
        {
            int at = ordered.Count;
            while (at > 0 && (ordered[at - 1].level < built[i].level
                              || (ordered[at - 1].level == built[i].level && ordered[at - 1].uses < built[i].uses)))
                at--;
            ordered.Insert(at, built[i]);
        }
        for (int i = 0; i < ordered.Count && result.Count < MaxSpellLikeCandidates; i++)
            result.Add(ordered[i].spell);
        return result;
    }

    /// <summary>
    /// The candidate clone of <paramref name="caster"/>'s ability <paramref name="spellId"/>, or null with
    /// <paramref name="refusal"/>: an ability it may not use now (SpellLikeAbilityRules.Refusal), one with no modelled
    /// combat effect, one whose spell needs a caster choice the AI cannot give (AI-071), a buff still active on it, or a
    /// casting action it cannot take now (CastActionRules.Refusal: a 1-round casting time without a full-round action left,
    /// a second quickened spell; the cast core tests the same, so a refused one never fills a place under the cap).
    /// </summary>
    public static SpellData Build(CharacterController caster, string spellId, out string refusal)
    {
        refusal = SpellLikeAbilityRules.Refusal(caster, spellId);
        if (refusal != null)
            return null;
        SpellData template = SpellDatabase.GetSpell(spellId);
        if (AISpellcastingStrategist.HasNoModelledCombatEffect(template))
        {
            refusal = "no modelled combat effect";
            return null;
        }
        if (AISpellcastingStrategist.NeedsCasterChoiceAiCannotGive(template))
        {
            refusal = "a caster choice the AI cannot give (AI-071)";
            return null;
        }
        if (AISpellcastingStrategist.IsBuffStillActive(caster, template, out int remaining))
        {
            refusal = "already active (" + remaining + " rounds remaining)";
            return null;
        }
        SpellData spell = SpellLikeAbilityRules.AiCandidate(caster, spellId);
        if (spell == null)
        {
            refusal = "no spell";
            return null;
        }
        string actionRefusal = CastActionRules.Refusal(caster, spell, null, spell.AiSpellLikeSource);
        if (actionRefusal != null)
        {
            refusal = actionRefusal;
            return null;
        }
        return spell;
    }

    /// <summary>
    /// Whether <paramref name="def"/>'s spell-like abilities give its creature something the AI casts: an entry whose spell is
    /// in the game (DR4: a missing one is left out at spawn) and has a modelled combat effect (DC5). The Caster archetype's
    /// profile test (GameManager.DefinitionGivesSpells), so a creature whose only abilities are out-of-combat ones keeps
    /// the Brute fallback (AI-038's lesson: a casting profile with nothing to cast held its distance).
    /// </summary>
    public static bool DefinitionHasCombatAbility(NPCDefinition def)
    {
        if (def == null || def.SpellLikeAbilities == null)
            return false;
        for (int i = 0; i < def.SpellLikeAbilities.Count; i++)
        {
            SpellLikeAbility ability = def.SpellLikeAbilities[i];
            SpellData spell = ability != null && !string.IsNullOrWhiteSpace(ability.SpellId) ? SpellDatabase.GetSpellQuiet(ability.SpellId) : null;
            if (spell != null && !AISpellcastingStrategist.HasNoModelledCombatEffect(spell))
                return true;
        }
        return false;
    }

    /// <summary>The ability's caster level of a spell-like candidate (the stated one, else the Hit Dice), or null for another spell.</summary>
    public static int? CasterLevelFor(CharacterController caster, SpellData spell)
    {
        if (!IsSpellLikeCandidate(spell))
            return null;
        int? stated = spell.AiSpellLikeSource.SpellLikeCasterLevel;
        return stated.HasValue ? Mathf.Max(1, stated.Value) : CasterLevelRules.HitDiceCasterLevel(caster != null ? caster.Stats : null);
    }

    /// <summary>
    /// True when <paramref name="spell"/> is a spell-like candidate of an ability that affects only its user (an entry's
    /// "self only", SpellLikeAbilityRules.IsSelfOnly): the cast core refuses any other target
    /// (SpellLikeAbilityRules.TargetRefusal), so the AI scores and aims it at the user alone (AIService).
    /// </summary>
    public static bool IsSelfOnly(CharacterController caster, SpellData spell)
        => IsSpellLikeCandidate(spell) && SpellLikeAbilityRules.IsSelfOnly(caster, spell.AiSpellLikeSource.SpellLikeId);

    /// <summary>
    /// "Magic Missile (spell-like, 1/1 today, CL 9)" for the decision trace (every spell-like term is traced with its use
    /// count, step 16), else the planner's description of the spell (its metamagic).
    /// </summary>
    public static string Describe(CharacterController caster, SpellData spell)
    {
        if (!IsSpellLikeCandidate(spell))
            return AiMetamagicPlanner.Describe(spell);
        SpellLikeAbilityState state = SpellLikeAbilityRules.StateOf(caster);
        SpellLikeAbility ability = state != null ? state.Get(spell.AiSpellLikeSource.SpellLikeId) : null;
        string uses = ability != null ? SpellLikeAbilityRules.DescribeUses(caster, ability) : "not granted";
        return $"{spell.Name} (spell-like, {uses}, CL {CasterLevelFor(caster, spell)})";
    }
}
