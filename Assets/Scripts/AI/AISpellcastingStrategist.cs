using System;
using System.Collections.Generic;
using System.Linq;
using DND35.AI;
using DND35.AI.Profiles;
using DND35.Magic;
using DND35e.Identifiers;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Comprehensive AI spellcasting brain for D&D 3.5e.
/// Handles all tactical spell decisions: target selection, spell scoring,
/// pre-buffing, defensive casting, save exploitation, resistance awareness,
/// resource management, dispel logic, summoning, combos, area denial,
/// metamagic, and class-specific features.
///
/// Tiers implemented:
///   T1: Ally targeting, pre-buff, defensive casting, save exploit, resistance awareness
///   T2: Expanded spell categories, resource management, dispel, summoning
///   T3: Multi-round planning, spell combos, area denial, enhanced counterspell, metamagic
///   T4: Wizard prep strategy, cleric domains, bard music, druid features, pattern learning
/// </summary>
public static class AISpellcastingStrategist
{
    // ═══════════════════════════════════════════════════════════════════════
    //  CONSTANTS & THRESHOLDS
    // ═══════════════════════════════════════════════════════════════════════

    // T1.1: Ally targeting
    private const float HEAL_SCORE_CRITICAL = 35f;
    private const float HEAL_SCORE_NORMAL = 25f;
    private const float BUFF_ALLY_MELEE_BONUS = 8f;
    private const float BUFF_ALLY_CASTER_BONUS = 4f;

    // T1.2: Pre-buffing
    private const int PRE_BUFF_ROUNDS = 2;
    private const float PRE_BUFF_SCORE_BOOST = 20f;
    private const float SAFE_CASTING_DISTANCE = 6; // squares

    // T1.3: Defensive casting
    private const float MIN_DEFENSIVE_CAST_SUCCESS = 0.50f;
    // DC constant now in ConcentrationService.DEFENSIVE_CASTING_DC_BASE

    // T1.4: Save exploitation
    private const float WEAK_SAVE_BONUS = 15f;
    private const float MEDIUM_SAVE_BONUS = 5f;
    private const float STRONG_SAVE_PENALTY = -10f;
    private const float NO_SAVE_BONUS = 10f;

    // T1.5: Resistance awareness
    private const float IMMUNE_PENALTY = -50f;
    private const float HIGH_RESIST_PENALTY = -30f;
    private const float MED_RESIST_PENALTY = -15f;
    private const float LOW_RESIST_PENALTY = -5f;
    private const float FORCE_DAMAGE_BONUS = 5f;

    // T2.2: Resource management
    private const float LOW_RESOURCE_THRESHOLD = 0.30f;
    private const float CRITICAL_SLOT_PENALTY = -20f;
    private const float LAST_SLOT_PENALTY = -35f;

    // T2.3: Dispel
    private const float DISPEL_PER_BUFF_BONUS = 10f;
    private const float DISPEL_GAME_CHANGING_BONUS = 25f;

    // T2.4: Summoning
    private const float SUMMON_OUTNUMBERED_BONUS = 15f;
    private const float SUMMON_ALONE_BONUS = 20f;

    // T3.1: Multi-round planning
    private const float SETUP_SPELL_BONUS = 12f;

    // T3.2: Spell combos
    private const float COMBO_SETUP_BONUS = 10f;
    private const float COMBO_FOLLOWUP_BONUS = 15f;

    // T3.3: Area denial
    private const float WALL_SPLIT_BONUS = 20f;
    private const float AREA_DENIAL_BONUS = 12f;
    // An area's aim (AreaAimSearch, batch 11 step 25): per point of placement score, for a caster with no profile (the
    // profile's ScoreSpell adds 3 per enemy hit itself).
    private const float AREA_PLACEMENT_VALUE = 3f;

    // T4 class bonuses
    private const float DOMAIN_SPELL_BONUS = 6f;
    private const float SCHOOL_SPEC_BONUS = 5f;

    // ═══════════════════════════════════════════════════════════════════════
    //  COMBAT STATE TRACKING (per-encounter)
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Tracks multi-round AI plan per NPC (instanceId → plan).</summary>
    private static readonly Dictionary<int, AISpellPlan> _activePlans = new Dictionary<int, AISpellPlan>();

    /// <summary>Tracks what damage types failed against each target (targetId → set of ineffective types).</summary>
    private static readonly Dictionary<int, HashSet<DamageType>> _ineffectiveDamageTypes = new Dictionary<int, HashSet<DamageType>>();

    /// <summary>Tracks spells that failed (save succeeded) against specific targets.</summary>
    private static readonly Dictionary<int, HashSet<string>> _failedSpellsPerTarget = new Dictionary<int, HashSet<string>>();

    /// <summary>Clear all tracking data (call at combat start).</summary>
    public static void ResetCombatState()
    {
        _activePlans.Clear();
        _ineffectiveDamageTypes.Clear();
        _failedSpellsPerTarget.Clear();
    }

    /// <summary>
    /// Drops the plan of the character with this instance id and what was learned against it as a target. Used when
    /// the controller is reused for a different creature (CRE-046).
    /// </summary>
    public static void ForgetCharacter(int instanceId)
    {
        _activePlans.Remove(instanceId);
        _ineffectiveDamageTypes.Remove(instanceId);
        _failedSpellsPerTarget.Remove(instanceId);
    }

    /// <summary>Record that a damage type was ineffective against a target.</summary>
    public static void RecordIneffectiveDamage(int targetId, DamageType type)
    {
        if (!_ineffectiveDamageTypes.TryGetValue(targetId, out var set))
        {
            set = new HashSet<DamageType>();
            _ineffectiveDamageTypes[targetId] = set;
        }
        set.Add(type);
    }

    /// <summary>Record that a spell's save was made by the target.</summary>
    public static void RecordSpellSaveSuccess(int targetId, string spellId)
    {
        if (string.IsNullOrEmpty(spellId)) return;
        if (!_failedSpellsPerTarget.TryGetValue(targetId, out var set))
        {
            set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _failedSpellsPerTarget[targetId] = set;
        }
        set.Add(spellId);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  T1.1: ALLY/ENEMY TARGET SELECTION
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Get valid targets for a spell based on its effect type and target type.
    /// Fixes the critical bug where SelectBestSpellTarget only returned enemies.
    /// </summary>
    public static List<CharacterController> GetValidSpellTargets(
        SpellData spell, CharacterController caster,
        List<CharacterController> allCombatants, GameManager gm)
    {
        var targets = new List<CharacterController>();
        if (spell == null || caster == null || allCombatants == null || gm == null)
            return targets;

        // Self-only spells
        if (spell.TargetType == SpellTargetType.Self)
        {
            targets.Add(caster);
            return targets;
        }

        bool isAllySpell = IsAllyTargetedSpell(spell);
        bool isEnemySpell = IsEnemyTargetedSpell(spell);

        int rangeSquares = AiMetamagicPlanner.RangeSquaresFor(caster, spell); // an Enlarged candidate's doubled range (batch 11 step 28 review)
        if (rangeSquares <= 0) rangeSquares = 1;

        for (int i = 0; i < allCombatants.Count; i++)
        {
            CharacterController candidate = allCombatants[i];
            if (candidate == null || candidate.Stats == null || candidate.Stats.IsDead)
                continue;

            bool isAlly = candidate == caster || TeamUtility.IsAlly(caster, candidate);
            bool isEnemy = TeamUtility.IsEnemy(caster, candidate);

            // Filter by spell target type
            if (isAllySpell && !isAlly) continue;
            if (isEnemySpell && !isEnemy) continue;

            // Touch spells allow both — use effect type to determine
            if (spell.TargetType == SpellTargetType.Touch)
            {
                if (spell.EffectType == SpellEffectType.Healing || spell.EffectType == SpellEffectType.Buff)
                {
                    if (!isAlly) continue;
                }
                else
                {
                    if (!isEnemy) continue;
                }
            }

            // Range check
            int distance = CasterLevelRules.DistanceToTarget(caster, candidate);
            if (distance > rangeSquares)
                continue;

            targets.Add(candidate);
        }

        return targets;
    }

    /// <summary>
    /// A spell the game casts but whose combat effect is not modelled, so an AI cast spends an action for nothing:
    /// Alter Self (PHB p.197) until its form traits exist (SPL-135). The AI skips these; a PC can still cast them.
    /// </summary>
    public static bool HasNoModelledCombatEffect(SpellData spell)
    {
        return spell != null && spell.SpellId == SpellNames.ALTER_SELF;
    }

    /// <summary>
    /// A spell whose shared handler needs a caster choice the AI cannot give yet, so the AI leaves it out of its
    /// candidates (a selection exclusion, not a rule fork: the handler resolves the same for every caster; batch 11
    /// step 6; AI-071): Imbue with Spell Ability (PHB p.243; the caster picks the prepared spells to transfer in a UI
    /// panel that only a player can answer). Dimension Door left the list in batch 11 step 27: its destination is a cast
    /// choice the AI decider fills (CastChoices.Destination, GameManager.ChooseDimensionDoorDestination).
    /// </summary>
    public static bool NeedsCasterChoiceAiCannotGive(SpellData spell)
    {
        return spell != null && spell.SpellId == SpellNames.IMBUE_WITH_SPELL_ABILITY;
    }

    /// <summary>Is this a spell that should target allies?</summary>
    public static bool IsAllyTargetedSpell(SpellData spell)
    {
        if (spell == null) return false;
        if (spell.TargetType == SpellTargetType.SingleAlly) return true;
        if (spell.TargetType == SpellTargetType.Self) return true;
        // Effect-type based for Touch/Area
        return spell.EffectType == SpellEffectType.Healing ||
               (spell.EffectType == SpellEffectType.Buff && spell.TargetType != SpellTargetType.Area);
    }

    /// <summary>Is this a spell that should target enemies?</summary>
    public static bool IsEnemyTargetedSpell(SpellData spell)
    {
        if (spell == null) return false;
        if (spell.TargetType == SpellTargetType.SingleEnemy) return true;
        return spell.EffectType == SpellEffectType.Damage ||
               spell.EffectType == SpellEffectType.Debuff ||
               spell.EffectType == SpellEffectType.Control ||
               spell.EffectType == SpellEffectType.Dispel;
    }

    /// <summary>
    /// Select the best target for a spell — supports ally AND enemy targeting. With a GameManager every candidate must
    /// pass the cast core's legality test for the NPC cast (<see cref="IsLegalSpellTarget"/>, GameManager.CheckLegalityForAI:
    /// IsValidTargetForSpell, the range to the footprint, the caster's own tests; batch 11 step 22), and allies and
    /// enemies are told apart by TeamUtility (AI-016). Null when no candidate is legal.
    /// </summary>
    public static CharacterController SelectBestSpellTarget(
        CharacterController caster, SpellData spell,
        CharacterController fallbackTarget,
        List<CharacterController> allCombatants, GameManager gm)
    {
        if (spell == null || caster == null)
            return fallbackTarget;

        // Self-targeting spells (none when a globe around the caster would stop the spell, PHB p.236)
        if (spell.TargetType == SpellTargetType.Self)
            return IsWastedOnGlobe(spell, caster) || !IsLegalSpellTarget(gm, caster, spell, caster, int.MaxValue) ? null : caster;

        bool isAllySpell = IsAllyTargetedSpell(spell);

        if (isAllySpell)
            return SelectBestAllyTarget(caster, spell, allCombatants, gm);

        return SelectBestEnemyTarget(caster, spell, fallbackTarget, allCombatants, gm);
    }

    /// <summary>Select best ally target for healing/buff spells.</summary>
    private static CharacterController SelectBestAllyTarget(
        CharacterController caster, SpellData spell,
        List<CharacterController> allCombatants, GameManager gm)
    {
        if (allCombatants == null) return caster;

        int rangeSquares = AiMetamagicPlanner.RangeSquaresFor(caster, spell); // an Enlarged candidate's doubled range (batch 11 step 28 review)
        if (rangeSquares <= 0) rangeSquares = 1;

        CharacterController bestTarget = null;
        float bestScore = float.NegativeInfinity;

        for (int i = 0; i < allCombatants.Count; i++)
        {
            CharacterController candidate = allCombatants[i];
            if (candidate == null || candidate.Stats == null || candidate.Stats.IsDead)
                continue;
            if (candidate != caster && !TeamUtility.IsAlly(caster, candidate)) continue;

            int distance = CasterLevelRules.DistanceToTarget(caster, candidate);
            if (distance > rangeSquares) continue;
            if (IsWastedOnGlobe(spell, candidate)) continue;
            // Magic Weapon, Greater Magic Weapon and Keen Edge need a wielded weapon the spell can enchant (the AI's
            // weapon choice, AiCastDecider; SPL-113): an ally without one is no target.
            if (AiCastChoiceHeuristics.IsWeaponChoiceSpell(spell) && AiCastChoiceHeuristics.ChooseWeapon(candidate, spell, caster) == null) continue;
            if (!IsLegalSpellTarget(gm, caster, spell, candidate, rangeSquares)) continue;

            float score = ScoreAllyTarget(caster, candidate, spell);
            if (score > bestScore)
            {
                bestScore = score;
                bestTarget = candidate;
            }
        }

        // Every candidate refused a healing spell (an undead or construct, or nobody hurt): no target rather than a
        // wasted cure on the caster (SPL-005).
        if (bestTarget == null && spell.EffectType == SpellEffectType.Healing)
            return null;
        if (bestTarget == null && IsWastedOnGlobe(spell, caster))
            return null;
        if (bestTarget == null && AiCastChoiceHeuristics.IsWeaponChoiceSpell(spell))
            return null;
        if (bestTarget == null && !IsLegalSpellTarget(gm, caster, spell, caster, rangeSquares))
            return null;
        return bestTarget ?? caster;
    }

    /// <summary>
    /// The AI's legality filter for one candidate target (batch 11 step 22): with a GameManager, the cast core's
    /// legality test of the NPC cast (GameManager.CheckLegalityForAI, the same CheckLegality the cast runs, so the AI
    /// ranks only casts it would let through); without one (a static test), the range test alone.
    /// </summary>
    private static bool IsLegalSpellTarget(GameManager gm, CharacterController caster, SpellData spell, CharacterController target, int rangeSquares)
    {
        if (caster == null || spell == null || target == null)
            return false;
        if (gm != null)
            return gm.CheckLegalityForAI(caster, target, spell).Kind != CastOutcomeKind.Refused;
        return CasterLevelRules.DistanceToTarget(caster, target) <= rangeSquares;
    }

    /// <summary>Score an ally as a target for a healing or buff spell.</summary>
    private static float ScoreAllyTarget(CharacterController caster, CharacterController ally, SpellData spell)
    {
        float score = 0f;
        if (ally == null || ally.Stats == null) return float.NegativeInfinity;

        float hpPct = ally.Stats.TotalMaxHP > 0
            ? (float)ally.Stats.CurrentHP / ally.Stats.TotalMaxHP : 1f;

        if (spell.EffectType == SpellEffectType.Healing)
        {
            // A cure harms an undead ally and does nothing to a construct (SpellDiceRules.OutcomeFor, PHB p.215; SPL-005).
            if (!SpellDiceRules.Heals(spell, ally.Stats))
                return float.NegativeInfinity;

            // A spell that cures hit points does nothing for an ally with no damage, lethal or nonlethal.
            int estimatedHeal = EstimateHealAmount(spell, caster);
            int missingHP = ally.Stats.TotalMaxHP - ally.Stats.CurrentHP;
            if (estimatedHeal > 0 && missingHP <= 0 && ally.Stats.NonlethalDamage <= 0)
                return float.NegativeInfinity;

            // Prioritize lowest HP% ally
            score += (1f - hpPct) * 100f;

            // Prefer wounded frontline fighters
            if (IsFrontliner(ally)) score += 10f;

            // Consider healing efficiency — don't overheal
            if (estimatedHeal > 0 && missingHP > 0)
            {
                float efficiency = Mathf.Min(1f, (float)missingHP / estimatedHeal);
                score += efficiency * 10f;
            }

            // Critical condition bonus
            if (hpPct <= 0.25f) score += 20f;
        }
        else if (spell.EffectType == SpellEffectType.Buff)
        {
            // Check if already buffed by this spell
            StatusEffectManager statusMgr = ally.StatusEffectManager;
            if (statusMgr != null && statusMgr.HasEffect(spell.SpellId))
            {
                int remaining = statusMgr.GetRemainingRounds(spell.SpellId);
                if (remaining > 1 || remaining == -1)
                    return float.NegativeInfinity; // Already has this buff
            }

            // Single-target buffs: prefer melee fighters for combat buffs
            if (IsFrontliner(ally))
                score += BUFF_ALLY_MELEE_BONUS;
            else
                score += BUFF_ALLY_CASTER_BONUS;

            // Self-buff for protective spells
            if (ally == caster && IsProtectiveSpell(spell))
                score += 6f;

            // Healthy allies are better buff targets (won't die before buff matters)
            score += hpPct * 5f;
        }

        return score;
    }

    /// <summary>Select best enemy target for offensive spells (with save/resistance awareness).</summary>
    private static CharacterController SelectBestEnemyTarget(
        CharacterController caster, SpellData spell, CharacterController fallbackTarget,
        List<CharacterController> allCombatants, GameManager gm)
    {
        if (allCombatants == null) return fallbackTarget;

        int rangeSquares = AiMetamagicPlanner.RangeSquaresFor(caster, spell); // an Enlarged candidate's doubled range (batch 11 step 28 review)
        if (rangeSquares <= 0) rangeSquares = 1;

        CharacterController bestTarget = null;
        float bestScore = float.NegativeInfinity;

        for (int i = 0; i < allCombatants.Count; i++)
        {
            CharacterController candidate = allCombatants[i];
            if (candidate == null || candidate.Stats == null || candidate.Stats.IsDead)
                continue;
            if (!TeamUtility.IsEnemy(caster, candidate)) continue; // allies and neutrals (AI-016)

            int distance = CasterLevelRules.DistanceToTarget(caster, candidate);
            if (distance > rangeSquares) continue;

            // Sight of a single enemy target (PHB p.175: the caster must see or touch the target), with or without a
            // GameManager: the legality test below does not cover it for every spell, because IsValidTargetForSpell
            // returns before its sight test for Daze, Charm Person, Charm Monster, Dominate Person, Hold Monster, Touch of
            // Idiocy and the Person transmutations (SPL-185). See Invisibility lets the caster see an invisible enemy, as
            // in the cast core's test.
            bool requiresLOS = spell.TargetType == SpellTargetType.SingleEnemy;
            if (requiresLOS && !CanSeeSpellTarget(caster, candidate, spell))
                continue;
            if (IsWastedOnGlobe(spell, candidate))
                continue;
            // The cast core's legality, read only: it refuses a target behind a Resilient Sphere or one this caster
            // already failed its Sanctuary or Hide from Undead save against (CheckCastDirectAttackLegality; CMB-092, AI-005).
            if (!IsLegalSpellTarget(gm, caster, spell, candidate, rangeSquares))
                continue;

            float score = ScoreEnemyTarget(caster, candidate, spell, gm);
            // A ward not yet saved against: the cast's commit may lose the casting action (D6), so score it lower.
            score += AttackLegality.WardTargetScoreAdjustment(caster, candidate);
            if (score > bestScore)
            {
                bestScore = score;
                bestTarget = candidate;
            }
        }

        // The caller's fallback only when it is an enemy (AI-016): the Healer turn passes its wounded ally, and the cast
        // walk (AIService.TryExecuteSpellcastAction) goes on to offensive spells when the cure finds no target, so an
        // offensive spell with no enemy in reach must not fall back to that ally.
        if (bestTarget == null && (fallbackTarget == null || !TeamUtility.IsEnemy(caster, fallbackTarget)))
            return null;
        // Nor an enemy the caster cannot see, for a single-enemy spell (PHB p.175; the sight test above, SPL-185).
        if (bestTarget == null && spell.TargetType == SpellTargetType.SingleEnemy && !CanSeeSpellTarget(caster, fallbackTarget, spell))
            return null;
        // An inflict spell cures an undead and does nothing to a construct (SpellDiceRules, SPL-005): no such fallback.
        if (bestTarget == null && fallbackTarget != null && spell.EffectType == SpellEffectType.Damage
            && spell.Energy != SpellEnergy.None && !SpellDiceRules.Harms(spell, fallbackTarget.Stats))
            return null;
        if (bestTarget == null && IsWastedOnGlobe(spell, fallbackTarget))
            return null;
        // The caller's fallback only when the cast at it is legal (batch 11 step 22): a refused cast spends the turn's try.
        if (bestTarget == null && fallbackTarget != null && gm != null && !IsLegalSpellTarget(gm, caster, spell, fallbackTarget, rangeSquares))
            return null;
        return bestTarget ?? fallbackTarget;
    }

    /// <summary>
    /// Whether <paramref name="caster"/> sees <paramref name="target"/> well enough to aim <paramref name="spell"/> at it
    /// (PHB p.175): CharacterController.CanSee (ranged-touch spells by their own rule), or an invisible target that the
    /// caster's See Invisibility reveals, the same test as GameManager.IsValidTargetForSpell's enemy sight test.
    /// </summary>
    private static bool CanSeeSpellTarget(CharacterController caster, CharacterController target, SpellData spell)
    {
        if (caster == null || target == null || spell == null)
            return false;
        if (target.HasActiveInvisibilityEffect && caster.CanSeeInvisible(target))
            return true;
        return caster.CanSee(target, spell.IsRangedTouchSpell());
    }

    /// <summary>
    /// Whether <paramref name="spell"/> is worth landing on <paramref name="target"/> (batch 11 step 27 review): the
    /// target-worth tests the single-target choice applies (<see cref="SelectBestEnemyTarget"/>,
    /// <see cref="SelectBestAllyTarget"/>), without range or legality: not a creature a globe shields from it
    /// (<see cref="IsWastedOnGlobe"/>); for a foe, a spell that harms it (an inflict spell cures an undead and does nothing
    /// to a construct, SpellDiceRules.Harms; ScoreEnemyTarget); for the caster or an ally, a spell that helps it (a cure
    /// that heals it and has damage to heal, a buff it lacks; ScoreAllyTarget) and, for a weapon spell, a weapon to
    /// enchant. The held-charge choices (AIService.SelectHoldChargeTarget, TryDeliverHeldChargeTurn) use it.
    /// </summary>
    public static bool IsWorthwhileSpellTarget(CharacterController caster, SpellData spell, CharacterController target, GameManager gm)
    {
        if (caster == null || spell == null || target == null || target.Stats == null || target.Stats.IsDead)
            return false;
        if (IsWastedOnGlobe(spell, target))
            return false;
        if (TeamUtility.IsEnemy(caster, target))
            return !float.IsNegativeInfinity(ScoreEnemyTarget(caster, target, spell, gm));
        if (target != caster && !TeamUtility.IsAlly(caster, target))
            return false;
        if (AiCastChoiceHeuristics.IsWeaponChoiceSpell(spell) && AiCastChoiceHeuristics.ChooseWeapon(target, spell, caster) == null)
            return false;
        return !float.IsNegativeInfinity(ScoreAllyTarget(caster, target, spell));
    }

    /// <summary>
    /// True when a visible globe of invulnerability around <paramref name="target"/> keeps <paramref name="spell"/> from
    /// affecting it (PHB p.236), so the cast would spend its slot and action for nothing; the AI does not pick that target.
    /// A targeted Dispel Magic (which can bring the globe down) and Prayer and Invisibility Purge (whose burst leaves only
    /// the globe out) are still allowed, as the cast core lets them through (GameManager.CastStageGlobe; batch 11 step 11,
    /// SPL-141). The same globe test as the cast's, so the AI picks only among legal, effective casts.
    /// </summary>
    public static bool IsWastedOnGlobe(SpellData spell, CharacterController target)
    {
        if (spell == null || target == null)
            return false;
        if (spell.SpellId == SpellNames.DISPEL_MAGIC || GameManager.CutsGlobeOutOfOwnBurst(spell))
            return false;
        return LesserGlobeOfInvulnerabilityAreaEffect.DoesAnyGlobeBlockSpell(spell, target);
    }

    /// <summary>Score an enemy as a target for offensive spells (incorporates save/resistance analysis).</summary>
    private static float ScoreEnemyTarget(CharacterController caster, CharacterController enemy, SpellData spell, GameManager gm)
    {
        float score = 10f;
        if (enemy == null || enemy.Stats == null) return float.NegativeInfinity;

        // An inflict spell would cure an undead enemy and does nothing to a construct (SpellDiceRules, SPL-005).
        if (spell.EffectType == SpellEffectType.Damage && spell.Energy != SpellEnergy.None && !SpellDiceRules.Harms(spell, enemy.Stats))
            return float.NegativeInfinity;

        // Base priority scoring
        float hpPct = enemy.Stats.TotalMaxHP > 0
            ? (float)enemy.Stats.CurrentHP / enemy.Stats.TotalMaxHP : 1f;

        // Prioritize wounded targets
        if (hpPct <= 0.35f) score += 8f;
        else if (hpPct <= 0.65f) score += 3f;

        // Prioritize spellcasters
        if (enemy.Stats.IsSpellcaster) score += 5f;
        if (enemy.Stats.IsWizard || enemy.Stats.IsCleric) score += 3f;

        // T1.4: Save exploitation — prefer targets with weak saves
        score += GetSaveExploitScore(enemy, spell);

        // T1.5: Resistance penalty — avoid immune/resistant targets
        score += GetResistancePenalty(enemy, spell);

        // T4.5: Pattern learning — avoid spells that previously failed
        int enemyId = enemy.GetInstanceID();
        if (_failedSpellsPerTarget.TryGetValue(enemyId, out var failedSet))
        {
            if (failedSet.Contains(spell.SpellId))
                score -= 12f; // Previously saved against this spell
        }

        // "Finishing blow" logic — if damage will kill, prefer this target
        if (spell.EffectType == SpellEffectType.Damage && spell.DamageCount > 0)
        {
            int estDamage = EstimateAverageDamage(spell, caster);
            if (estDamage >= enemy.Stats.CurrentHP && enemy.Stats.CurrentHP > 0)
                score += 15f; // This spell will likely kill the target
        }

        // Spell resistance penalty
        if (spell.SpellResistanceApplies && enemy.Stats.SpellResistance > 0)
        {
            int casterLevel = CasterLevelRules.ForCaster(caster, spell);
            int srPenBonus = FeatManager.GetSpellPenetrationBonus(caster.Stats);
            int effectiveCL = casterLevel + srPenBonus;
            float srChance = SpellResistanceSuccessChance(effectiveCL, enemy.Stats.SpellResistance);
            if (srChance < 0.5f) score -= 15f;
            else if (srChance < 0.75f) score -= 5f;
        }

        return score;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  T1.2: PRE-BUFFING LOGIC
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Calculate pre-buff score bonus based on combat phase.</summary>
    public static float GetPreBuffBonus(SpellData spell, CharacterController caster,
        GameManager gm, List<CharacterController> allCombatants)
    {
        if (spell == null || caster == null || gm == null) return 0f;
        if (spell.EffectType != SpellEffectType.Buff &&
            spell.EffectType != SpellEffectType.Illusion) return 0f;

        int round = gm.CurrentRound;
        if (round > PRE_BUFF_ROUNDS) return 0f;

        // Check if enemies are adjacent
        bool adjacentEnemy = HasAdjacentEnemy(caster, allCombatants);
        if (adjacentEnemy) return 0f;

        // Check distance to nearest enemy
        float nearestEnemyDist = GetNearestEnemyDistance(caster, allCombatants);
        if (nearestEnemyDist < SAFE_CASTING_DISTANCE) return PRE_BUFF_SCORE_BOOST * 0.5f;

        float bonus = PRE_BUFF_SCORE_BOOST;

        // Prioritize long-duration buffs first (Mage Armor > Shield in round 1)
        if (spell.DurationType == DurationType.Hours ||
            (spell.BuffDurationRounds > 100 && spell.BuffDurationRounds != -1))
            bonus += 5f;

        // Protective self-buffs get extra priority
        if (IsProtectiveSpell(spell))
            bonus += 3f;

        return bonus;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  T1.3: DEFENSIVE CASTING
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Evaluate whether the AI should attempt defensive casting.
    /// Returns: 0 = don't cast, 1 = cast defensively, 2 = cast normally (no threat).
    /// </summary>
    public static int EvaluateDefensiveCasting(
        CharacterController caster, SpellData spell,
        List<CharacterController> allCombatants)
    {
        if (spell == null || caster == null || caster.Stats == null) return 0;

        // A quickened cast provokes no attack of opportunity (PHB p.88, p.98), as the cast core rules for every caster
        // (CastActionRules.IsQuickened): the AI's prepared Quickened candidate is cast normally (batch 11 step 21).
        if (CastActionRules.IsQuickened(SpellCastRequest.AiMetamagicFor(spell), SpellCastRequest.AiSourceFor(caster, spell)))
            return 2;

        bool threatened = HasAdjacentEnemy(caster, allCombatants);
        if (!threatened) return 2; // Safe to cast normally

        if (ShouldCastDefensively(caster, spell))
            return 1; // Cast defensively

        // Try lower-level alternative: score penalty for high-level spells in melee
        // Caller should prefer lower-level spells
        return 0;
    }

    /// <summary>
    /// The AI's choice for a threatened caster: true = cast defensively (PHB p.140: Concentration
    /// DC 15 + spell level, failure loses the spell), false = cast normally and provoke AoOs.
    /// Defensive when the estimated success chance is at least <see cref="MIN_DEFENSIVE_CAST_SUCCESS"/>,
    /// or when the caster is at 25% HP or less and the spell is a Healing or Escape spell.
    /// <c>GameManager.ResolveNPCSpellcastProvocation</c> rolls this choice on the NPC cast path (SPL-006).
    /// </summary>
    public static bool ShouldCastDefensively(CharacterController caster, SpellData spell)
    {
        if (spell == null || caster == null || caster.Stats == null) return false;

        // Defensive casting: DC = 15 + spell level
        int dc = ConcentrationService.GetDefensiveCastingDC(spell.SpellLevel);
        int concentrationBonus = ConcentrationService.GetConcentrationBonus(caster);
        float successChance = ConcentrationService.CalculateSuccessChanceFraction(concentrationBonus, dc);

        if (successChance >= MIN_DEFENSIVE_CAST_SUCCESS)
            return true;

        // Desperate: if caster is low HP and spell is critical (heal self), attempt anyway
        float hpPct = caster.Stats.TotalMaxHP > 0
            ? (float)caster.Stats.CurrentHP / caster.Stats.TotalMaxHP : 1f;
        return hpPct <= 0.25f && (spell.EffectType == SpellEffectType.Healing ||
                                  spell.EffectType == SpellEffectType.Escape);
    }

    /// <summary>Get score modifier for spells cast while threatened (T1.3).</summary>
    public static float GetThreatenedCastingPenalty(
        CharacterController caster, SpellData spell,
        List<CharacterController> allCombatants)
    {
        if (spell == null || caster == null) return 0f;

        bool threatened = HasAdjacentEnemy(caster, allCombatants);
        if (!threatened) return 0f;

        int dc = ConcentrationService.GetDefensiveCastingDC(spell.SpellLevel);
        int concentrationBonus = ConcentrationService.GetConcentrationBonus(caster);
        float successChance = ConcentrationService.CalculateSuccessChanceFraction(concentrationBonus, dc);

        if (successChance >= 0.75f) return -2f;  // Minor penalty, likely to succeed
        if (successChance >= 0.50f) return -8f;  // Moderate penalty
        if (successChance >= 0.25f) return -20f; // Heavy penalty, risky
        return -40f; // Almost certain to fail, avoid
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  T1.4: SAVE-TYPE EXPLOITATION
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Score bonus/penalty based on targeting an enemy's save weaknesses.</summary>
    public static float GetSaveExploitScore(CharacterController enemy, SpellData spell)
    {
        if (enemy == null || enemy.Stats == null || spell == null) return 0f;
        if (!spell.AllowsSavingThrow || string.IsNullOrEmpty(spell.SavingThrowType))
            return NO_SAVE_BONUS; // No save = guaranteed effect

        int fort = enemy.Stats.FortitudeSave;
        int reflex = enemy.Stats.ReflexSave;
        int will = enemy.Stats.WillSave;

        // Determine which save this spell targets
        int targetedSave;
        if (spell.SavingThrowType.IndexOf("Fort", StringComparison.OrdinalIgnoreCase) >= 0)
            targetedSave = fort;
        else if (spell.SavingThrowType.IndexOf("Ref", StringComparison.OrdinalIgnoreCase) >= 0)
            targetedSave = reflex;
        else if (spell.SavingThrowType.IndexOf("Will", StringComparison.OrdinalIgnoreCase) >= 0)
            targetedSave = will;
        else
            return 0f;

        // Find weakest and strongest saves
        int minSave = Mathf.Min(fort, Mathf.Min(reflex, will));
        int maxSave = Mathf.Max(fort, Mathf.Max(reflex, will));
        int midSave = fort + reflex + will - minSave - maxSave;

        // Score based on whether we're targeting weak, medium, or strong save
        if (targetedSave <= minSave)
            return WEAK_SAVE_BONUS;
        if (targetedSave >= maxSave)
            return STRONG_SAVE_PENALTY;
        return MEDIUM_SAVE_BONUS;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  T1.5: RESISTANCE AWARENESS
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Score penalty for spells against resistant/immune targets.</summary>
    public static float GetResistancePenalty(CharacterController enemy, SpellData spell)
    {
        if (enemy == null || enemy.Stats == null || spell == null) return 0f;
        if (spell.DamageCount <= 0 && spell.MissileCount <= 0) return 0f;
        if (string.IsNullOrEmpty(spell.DamageType)) return 0f;

        DamageType damageType = DamageTextUtils.ParseSingleDamageType(spell.DamageType);
        if (damageType == DamageType.Untyped) return 0f;

        // Force damage bonus — always works
        if (damageType == DamageType.Force) return FORCE_DAMAGE_BONUS;

        // Check immunity
        if (enemy.Stats.DamageImmunities != null && enemy.Stats.DamageImmunities.Contains(damageType))
            return IMMUNE_PENALTY;

        // Check resistance
        if (enemy.Stats.DamageResistances != null)
        {
            for (int i = 0; i < enemy.Stats.DamageResistances.Count; i++)
            {
                var entry = enemy.Stats.DamageResistances[i];
                if (entry != null && entry.Type == damageType && entry.Amount > 0)
                {
                    if (entry.Amount >= 20) return HIGH_RESIST_PENALTY;
                    if (entry.Amount >= 10) return MED_RESIST_PENALTY;
                    return LOW_RESIST_PENALTY;
                }
            }
        }

        // Check learned ineffectiveness from combat history
        int enemyId = enemy.GetInstanceID();
        if (_ineffectiveDamageTypes.TryGetValue(enemyId, out var ineffective) &&
            ineffective.Contains(damageType))
            return MED_RESIST_PENALTY;

        return 0f;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  T2.2: RESOURCE MANAGEMENT
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Score modifier based on spell slot conservation.</summary>
    public static float GetResourceManagementScore(
        CharacterController caster, SpellData spell,
        SpellcastingComponent spellcasting)
    {
        if (spell == null || caster == null || spellcasting == null) return 0f;

        float score = 0f;
        // The spell's level for the caster's casting class (R5; batch 15 step 4, SPL-008), for it and every castable spell.
        int spellLevel = spellcasting.GetCastingSpellLevel(spell);

        // Count remaining slots at this level
        List<SpellData> allCastable = spellcasting.GetCastablePreparedSpells();
        int slotsAtLevel = 0;
        int totalSlots = 0;
        if (allCastable != null)
        {
            for (int i = 0; i < allCastable.Count; i++)
            {
                if (allCastable[i] != null)
                {
                    totalSlots++;
                    if (spellcasting.GetCastingSpellLevel(allCastable[i]) == spellLevel)
                        slotsAtLevel++;
                }
            }
        }

        // Last slot at this level penalty
        if (slotsAtLevel <= 1 && spellLevel >= 2)
            score += LAST_SLOT_PENALTY + (spellLevel * 2);

        // Critical slot: only one slot left at this level and it's high-level
        if (slotsAtLevel <= 1 && spellLevel >= 4)
            score += CRITICAL_SLOT_PENALTY;

        // Low total resources: be more conservative with high-level spells
        float resourceRatio = totalSlots > 0 ? (float)totalSlots / Mathf.Max(1, caster.Stats?.Level ?? 1) : 1f;
        if (resourceRatio < LOW_RESOURCE_THRESHOLD && spellLevel >= 3)
            score -= spellLevel * 3f;

        // Emergency reserves: always keep one healing spell for healers
        if (IsHealerProfile(caster) && spell.EffectType == SpellEffectType.Healing)
        {
            int healingSlotsRemaining = CountSpellsByEffect(allCastable, SpellEffectType.Healing);
            if (healingSlotsRemaining <= 1)
                score -= 15f; // Discourage using the last heal casually
        }

        // Emergency reserves: keep one escape spell if available
        if (spell.EffectType == SpellEffectType.Escape)
        {
            int escapeSlots = CountSpellsByEffect(allCastable, SpellEffectType.Escape);
            float hpPct = caster.Stats?.TotalMaxHP > 0
                ? (float)caster.Stats.CurrentHP / caster.Stats.TotalMaxHP : 1f;
            if (escapeSlots <= 1 && hpPct > 0.40f)
                score -= 20f; // Save escape spells for emergencies
        }

        // Spell level weighting: higher-level spells have inherently higher base value
        score += spellLevel * 2f;

        return score;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  T2.3: DISPEL MAGIC LOGIC
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Score bonus for Dispel Magic/Remove Curse based on enemy buffs.</summary>
    public static float GetDispelScore(
        CharacterController caster, CharacterController enemy, SpellData spell,
        GameManager gm)
    {
        if (spell == null || enemy == null) return 0f;
        if (spell.EffectType != SpellEffectType.Dispel) return 0f;

        StatusEffectManager enemyStatus = enemy.StatusEffectManager;
        if (enemyStatus == null) return -20f; // No buffs to dispel

        int activeBuffCount = enemyStatus.ActiveEffectCount;
        if (activeBuffCount <= 0) return -20f;

        float score = activeBuffCount * DISPEL_PER_BUFF_BONUS;

        // Check for game-changing buffs
        if (enemyStatus.HasEffect(SpellNames.HASTE)) score += DISPEL_GAME_CHANGING_BONUS;
        if (enemyStatus.HasEffect(SpellNames.DISPLACEMENT)) score += DISPEL_GAME_CHANGING_BONUS;
        if (enemyStatus.HasEffect(SpellNames.MIRROR_IMAGE)) score += 15f;
        if (enemyStatus.HasEffect(SpellNames.INVISIBILITY)) score += 15f;
        if (enemyStatus.HasEffect(SpellNames.MAGE_ARMOR)) score += 5f;
        if (enemyStatus.HasEffect(SpellNames.SHIELD)) score += 5f;

        // If 3+ buffs, strongly prefer dispel
        if (activeBuffCount >= 3) score += 15f;

        return score;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  T2.4: SUMMONING TACTICS
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Score bonus for summoning spells based on tactical situation.</summary>
    public static float GetSummonScore(
        CharacterController caster, SpellData spell,
        List<CharacterController> allCombatants)
    {
        if (spell == null || caster == null) return 0f;
        if (spell.EffectType != SpellEffectType.Summon) return 0f;

        int allyCount = 0;
        int enemyCount = 0;
        if (allCombatants != null)
        {
            for (int i = 0; i < allCombatants.Count; i++)
            {
                var c = allCombatants[i];
                if (c == null || c.Stats == null || c.Stats.IsDead) continue;
                if (c == caster || TeamUtility.IsAlly(caster, c)) allyCount++;
                else if (TeamUtility.IsEnemy(caster, c)) enemyCount++;
            }
        }

        float score = 0f;

        // Caster alone: summon for protection
        if (allyCount <= 1) score += SUMMON_ALONE_BONUS;

        // Outnumbered: summon for numbers advantage
        if (enemyCount > allyCount) score += SUMMON_OUTNUMBERED_BONUS;

        // Higher-level summon spells are more valuable
        score += spell.SpellLevel * 2f;

        return score;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  T3.1: MULTI-ROUND PLANNING
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Simple multi-round plan for AI spellcasters.</summary>
    public struct AISpellPlan
    {
        public string PlannedSpellId;      // Spell planned for next round
        public int PlannedRound;           // What round this plan is for
        public SpellEffectType PlanPhase;  // What phase the plan is in (Buff → Damage)
        public bool IsSetupComplete;       // Whether the setup spell was cast
    }

    /// <summary>Get score bonus for spells that fit into a multi-round plan.</summary>
    public static float GetMultiRoundPlanScore(
        CharacterController caster, SpellData spell, GameManager gm)
    {
        if (spell == null || caster == null || gm == null) return 0f;

        int casterId = caster.GetInstanceID();
        int currentRound = gm.CurrentRound;

        // Check if there's an active plan
        if (_activePlans.TryGetValue(casterId, out var plan))
        {
            if (plan.PlannedRound == currentRound && !string.IsNullOrEmpty(plan.PlannedSpellId))
            {
                // This round should execute the follow-up
                if (string.Equals(spell.SpellId, plan.PlannedSpellId, StringComparison.OrdinalIgnoreCase))
                {
                    _activePlans.Remove(casterId);
                    return COMBO_FOLLOWUP_BONUS;
                }
            }

            // Plan expired
            if (plan.PlannedRound < currentRound)
                _activePlans.Remove(casterId);
        }

        // Create plans for setup spells
        if (spell.EffectType == SpellEffectType.Buff && currentRound <= 2)
        {
            // Plan: buff now, attack next round
            return SETUP_SPELL_BONUS;
        }

        return 0f;
    }

    /// <summary>Register a planned follow-up spell for next round.</summary>
    public static void RegisterPlan(int casterId, string followUpSpellId, int nextRound)
    {
        _activePlans[casterId] = new AISpellPlan
        {
            PlannedSpellId = followUpSpellId,
            PlannedRound = nextRound,
            IsSetupComplete = true
        };
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  T3.2: SPELL COMBOS
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Score bonus for spells that form tactical combos.</summary>
    public static float GetComboScore(
        CharacterController caster, SpellData spell,
        List<CharacterController> allCombatants, GameManager gm)
    {
        if (spell == null || caster == null) return 0f;

        float score = 0f;

        // Haste + full attack team synergy
        if (spell.SpellId == SpellNames.HASTE)
        {
            int meleeAllies = CountMeleeAllies(caster, allCombatants);
            score += meleeAllies * 5f; // +5 per melee ally who benefits
        }

        // Grease/Web + area damage combo (enemy area + ranged attacks)
        if (spell.EffectType == SpellEffectType.Control &&
            (spell.SpellId == SpellNames.WEB || spell.SpellId == SpellNames.GREASE))
        {
            // If we have ranged allies, control is more valuable
            int rangedAllies = CountRangedAllies(caster, allCombatants);
            score += rangedAllies * 3f;
        }

        // Invisibility + reposition combo
        if (spell.SpellId == SpellNames.INVISIBILITY || spell.EffectType == SpellEffectType.Illusion)
        {
            bool threatened = HasAdjacentEnemy(caster, allCombatants);
            if (threatened) score += 8f; // Escape from melee via invisibility
        }

        // Summon + buff summon combo
        if (spell.EffectType == SpellEffectType.Summon)
        {
            SpellcastingComponent sc = caster.Spellcasting;
            if (sc != null)
            {
                var castable = sc.GetCastablePreparedSpells();
                bool hasBuff = castable != null && castable.Any(s =>
                    s != null && s.EffectType == SpellEffectType.Buff && s.SpellLevel <= 2);
                if (hasBuff) score += COMBO_SETUP_BONUS;
            }
        }

        return score;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  T3.3: AREA DENIAL & BATTLEFIELD CONTROL
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Score bonus for wall and area denial spells. Since batch 11 step 25 an area spell the AI casts is judged on the aim
    /// its search found (<paramref name="placement"/>, AreaAimSearch: the enemies its area would affect), not on every
    /// enemy on the map; without a placement an area spell gets no area bonus (the AI does not cast it). Whether the caster
    /// is outnumbered is still read from the whole fight.
    /// </summary>
    public static float GetAreaDenialScore(
        CharacterController caster, SpellData spell,
        List<CharacterController> allCombatants,
        AreaPlacement placement = null)
    {
        if (spell == null || caster == null) return 0f;

        float score = 0f;

        if (spell.EffectType == SpellEffectType.Wall)
        {
            int enemyCount = placement != null ? placement.EnemiesHit : CountEnemies(caster, allCombatants);

            // Walls are valuable when enemies are clustered
            if (enemyCount >= 3) score += WALL_SPLIT_BONUS;
            else if (enemyCount >= 2) score += WALL_SPLIT_BONUS * 0.5f;

            // Wall of Fire does damage — extra value
            if (spell.DamageCount > 0) score += 8f;

            // Walls protect ranged allies
            int rangedAllies = CountRangedAllies(caster, allCombatants);
            if (rangedAllies >= 1) score += 5f;
        }

        if (spell.EffectType == SpellEffectType.Control)
        {
            int enemyCount = CountEnemies(caster, allCombatants);
            int allyCount = CountAllies(caster, allCombatants);

            // Control is more valuable when outnumbered
            if (enemyCount > allyCount) score += AREA_DENIAL_BONUS;

            // AoE control (Web, Entangle) scales with the enemies its aim takes in (batch 11 step 25)
            bool isAoE = spell.TargetType == SpellTargetType.Area || spell.AoEShapeType != AoEShape.None;
            if (isAoE && placement != null && placement.EnemiesHit >= 3) score += 10f;
        }

        return score;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  T3.4: ENHANCED COUNTERSPELL
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Evaluate whether to ready a counterspell (enhanced version).</summary>
    public static float GetCounterspellScore(
        CharacterController caster, SpellData spell,
        List<CharacterController> allCombatants)
    {
        if (spell == null || caster == null) return 0f;
        // Counterspell readiness is handled separately in TryAIReadyCounterspell
        // This scores Dispel Magic higher when enemy casters are present
        if (spell.SpellId != SpellNames.DISPEL_MAGIC) return 0f;

        int enemyCasters = 0;
        if (allCombatants != null)
        {
            for (int i = 0; i < allCombatants.Count; i++)
            {
                var c = allCombatants[i];
                if (c == null || c.Stats == null || c.Stats.IsDead) continue;
                if (!TeamUtility.IsEnemy(caster, c)) continue;
                if (c.Stats.IsSpellcaster) enemyCasters++;
            }
        }

        return enemyCasters > 0 ? 5f * enemyCasters : 0f;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  T3.5: METAMAGIC INTEGRATION
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Score bonus for the spell's own components in the caster's situation (the part of the old metamagic score that was
    /// never about metamagic; batch 11 step 28 moved the metamagic value to AiMetamagicPlanner.Value): a grappling caster
    /// prefers a spell without a somatic component (PHB p.156), and a spell without a verbal one gets a point.
    /// </summary>
    public static float GetComponentSituationScore(CharacterController caster, SpellData spell)
    {
        if (spell == null || caster == null || caster.Stats == null) return 0f;

        float score = 0f;

        // Grappled casters: prefer spells without somatic components
        if (caster.IsGrappling() && !spell.HasSomaticComponent)
            score += 10f; // Can cast this while grappled

        // Spells without verbal components are useful if verbal is restricted
        if (!spell.HasVerbalComponent)
            score += 1f;

        return score;
    }

    /// <summary>
    /// The chance that a caster level check beats spell resistance <paramref name="spellResistance"/> (PHB p.177: 1d20 +
    /// caster level at least equal to the spell resistance): (21 + <paramref name="effectiveCasterLevel"/> - SR) / 20,
    /// clamped to 0..1; <paramref name="effectiveCasterLevel"/> includes Spell Penetration. AI-046 (batch 11 step 28): the
    /// estimate was (CL + 1 - SR) / 20, 20 points too low.
    /// </summary>
    public static float SpellResistanceSuccessChance(int effectiveCasterLevel, int spellResistance)
    {
        if (spellResistance <= 0)
            return 1f;
        return Mathf.Clamp01((21f + effectiveCasterLevel - spellResistance) / 20f);
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  T4.1: WIZARD SPELL PREPARATION STRATEGY
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Score bonus for school specialization (wizard).</summary>
    public static float GetSchoolSpecializationScore(CharacterController caster, SpellData spell)
    {
        if (spell == null || caster == null || caster.Stats == null) return 0f;

        float score = 0f;

        // Wizard specialization: prefer specialty school spells
        if (caster.Stats.IsWizard && caster.Stats.IsWizardSpecialist &&
            !string.IsNullOrEmpty(spell.School))
        {
            // Spells from specialty school get +1 DC (handled by game system) — AI should prefer them
            score += SCHOOL_SPEC_BONUS;
        }

        return score;
    }

    /// <summary>Get Spell Focus DC bonus as a spell score modifier.</summary>
    public static float GetSpellFocusDCScore(CharacterController caster, SpellData spell)
    {
        if (spell == null || caster == null || caster.Stats == null) return 0f;
        if (!spell.AllowsSavingThrow) return 0f;

        int focusBonus = FeatManager.GetSpellFocusDCBonus(caster.Stats, spell.School ?? "");
        return focusBonus * SCHOOL_SPEC_BONUS;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  T4.2: CLERIC DOMAIN POWERS
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Score bonus for domain spells (bonus spells should be used freely).</summary>
    public static float GetDomainSpellScore(CharacterController caster, SpellData spell)
    {
        if (spell == null || caster == null) return 0f;

        // Domain spells are bonus spells — encourage their use
        if (spell.AvailableFor != null)
        {
            for (int i = 0; i < spell.AvailableFor.Count; i++)
            {
                var avail = spell.AvailableFor[i];
                if (avail != null && !string.IsNullOrWhiteSpace(avail.Domain))
                    return DOMAIN_SPELL_BONUS;
            }
        }

        return 0f;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  T4.3: BARD BARDIC MUSIC
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Score modifier for bard spells (music usually better early combat).</summary>
    public static float GetBardSpellScore(CharacterController caster, SpellData spell, GameManager gm)
    {
        if (spell == null || caster == null || gm == null) return 0f;
        if (caster.Stats == null || !caster.Stats.HasClass("Bard")) return 0f;

        // Bards should prefer music early, spells for specific problems
        int round = gm.CurrentRound;
        if (round <= 1)
        {
            // First round: slight penalty to spells (music is usually better)
            return -3f;
        }

        // After music is active, spells that address specific problems are valuable
        if (spell.EffectType == SpellEffectType.Control ||
            spell.EffectType == SpellEffectType.Healing)
            return 4f;

        return 0f;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  T4.4: DRUID FEATURES
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Score modifier for druid spells (nature-themed priorities).</summary>
    public static float GetDruidSpellScore(CharacterController caster, SpellData spell)
    {
        if (spell == null || caster == null || caster.Stats == null) return 0f;
        if (!caster.Stats.HasClass("Druid")) return 0f;

        float score = 0f;

        // Summon Nature's Ally spells are preferred for druids
        if (spell.EffectType == SpellEffectType.Summon)
            score += 3f;

        // Entangle/plant-themed control spells
        if (spell.EffectType == SpellEffectType.Control)
            score += 2f;

        return score;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  T4.5: ESCAPE SPELL LOGIC
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Score bonus for escape spells when caster is in danger.</summary>
    public static float GetEscapeScore(CharacterController caster, SpellData spell,
        List<CharacterController> allCombatants)
    {
        if (spell == null || caster == null || caster.Stats == null) return 0f;
        if (spell.EffectType != SpellEffectType.Escape) return 0f;

        float hpPct = caster.Stats.TotalMaxHP > 0
            ? (float)caster.Stats.CurrentHP / caster.Stats.TotalMaxHP : 1f;

        // Low HP: strongly prefer escape
        if (hpPct <= 0.25f) return 30f;
        if (hpPct <= 0.40f && HasAdjacentEnemy(caster, allCombatants)) return 20f;

        // Outnumbered and surrounded
        int adjacentEnemies = CountAdjacentEnemies(caster, allCombatants);
        if (adjacentEnemies >= 3 && hpPct <= 0.50f) return 25f;

        // Not in danger — don't waste escape spells
        return -10f;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  COMPREHENSIVE SPELL SCORING (combines all tiers)
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Master spell scoring function — applies ALL tactical modifiers from Tiers 1–4.
    /// Called by SpellcasterAIProfile.ScoreSpell and AIService.SelectSpell.
    /// </summary>
    public static float ScoreSpellComprehensive(
        SpellData spell,
        CharacterController caster,
        CharacterController primaryTarget,
        List<CharacterController> allCombatants,
        GameManager gm,
        SpellcasterAIProfile profile = null)
    {
        if (spell == null) return float.MinValue;

        float score = 0f;

        // ── Base: Effect type scoring ──
        score += GetEffectTypeBaseScore(spell, caster, primaryTarget, allCombatants);

        // ── T1.2: Pre-buffing ──
        score += GetPreBuffBonus(spell, caster, gm, allCombatants);

        // ── T1.3: Defensive casting penalty ──
        score += GetThreatenedCastingPenalty(caster, spell, allCombatants);

        // ── T1.4: Save exploitation (for offensive spells targeting a specific enemy) ──
        if (primaryTarget != null && IsEnemyTargetedSpell(spell))
            score += GetSaveExploitScore(primaryTarget, spell);

        // ── T1.5: Resistance awareness ──
        if (primaryTarget != null && IsEnemyTargetedSpell(spell))
            score += GetResistancePenalty(primaryTarget, spell);

        // ── T2.2: Resource management ──
        SpellcastingComponent sc = caster?.Spellcasting;
        if (sc != null)
            score += GetResourceManagementScore(caster, spell, sc);

        // ── T2.3: Dispel logic ──
        if (primaryTarget != null)
            score += GetDispelScore(caster, primaryTarget, spell, gm);

        // ── T2.4: Summoning tactics ──
        score += GetSummonScore(caster, spell, allCombatants);

        // ── T3.1: Multi-round planning ──
        score += GetMultiRoundPlanScore(caster, spell, gm);

        // ── T3.2: Spell combos ──
        score += GetComboScore(caster, spell, allCombatants, gm);

        // ── T3.3: Area denial, on the area's best aim (batch 11 step 25) ──
        // An area spell the AI casts is scored on the placement its aim search finds (AreaAimSearch; the profile's own
        // ally sparing when it has one, which also adds the placement's value in SpellcasterAIProfile.ScoreSpell).
        AreaPlacement placement = null;
        if (gm != null && AreaAimSearch.IsAreaCastForAI(spell))
        {
            placement = profile != null
                ? profile.FindAreaPlacement(spell, caster, allCombatants, gm)
                : AreaAimSearch.FindBest(spell, caster, allCombatants, gm.Grid);
            if (profile == null && placement != null)
                score += AREA_PLACEMENT_VALUE * placement.Score;
        }
        score += GetAreaDenialScore(caster, spell, allCombatants, placement);

        // ── T3.4: Counterspell bonus ──
        score += GetCounterspellScore(caster, spell, allCombatants);

        // ── T3.5: The spell's components in the caster's situation ──
        // The metamagic a candidate carries is valued by the planner (AIService.ScoreCastableSpells adds
        // AiMetamagicPlanner.Value; batch 11 step 28, AI-001).
        score += GetComponentSituationScore(caster, spell);

        // ── T4.1: Spell Focus / School specialization ──
        score += GetSpellFocusDCScore(caster, spell);

        // ── T4.2: Domain spell bonus ──
        score += GetDomainSpellScore(caster, spell);

        // ── T4.3: Bard modifier ──
        score += GetBardSpellScore(caster, spell, gm);

        // ── T4.4: Druid modifier ──
        score += GetDruidSpellScore(caster, spell);

        // ── T4.5: Escape logic ──
        score += GetEscapeScore(caster, spell, allCombatants);

        // ── T4.5: Enemy type recognition ──
        if (primaryTarget != null)
            score += GetEnemyTypeScore(caster, primaryTarget, spell);

        return score;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  EFFECT TYPE BASE SCORING
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Base score for each spell effect type (replaces old flat scoring).</summary>
    private static float GetEffectTypeBaseScore(
        SpellData spell, CharacterController caster,
        CharacterController primaryTarget,
        List<CharacterController> allCombatants)
    {
        if (spell == null) return 0f;

        float score = 0f;

        switch (spell.EffectType)
        {
            case SpellEffectType.Damage:
                score += 8f;
                // Finishing blow bonus
                if (primaryTarget != null && primaryTarget.Stats != null)
                {
                    int estDamage = EstimateAverageDamage(spell, caster);
                    if (estDamage >= primaryTarget.Stats.CurrentHP && primaryTarget.Stats.CurrentHP > 0)
                        score += 15f;
                }
                break;

            case SpellEffectType.Healing:
                score += 6f;
                // Self-heal bonus when low
                if (caster != null && caster.Stats != null)
                {
                    float hpPct = caster.Stats.TotalMaxHP > 0
                        ? (float)caster.Stats.CurrentHP / caster.Stats.TotalMaxHP : 1f;
                    if (hpPct <= 0.25f) score += 20f;
                    else if (hpPct <= 0.40f) score += 10f;
                }
                break;

            case SpellEffectType.Buff:
                score += 5f;
                break;

            case SpellEffectType.Debuff:
                score += 7f;
                break;

            case SpellEffectType.Control:
                score += 9f; // Control is very valuable in D&D 3.5e
                // Extra value when outnumbered
                if (allCombatants != null)
                {
                    int enemies = CountEnemies(caster, allCombatants);
                    int allies = CountAllies(caster, allCombatants);
                    if (enemies > allies) score += 5f;
                }
                break;

            case SpellEffectType.Summon:
                score += 6f;
                break;

            case SpellEffectType.Utility:
                score += 1f; // Low combat priority
                break;

            case SpellEffectType.Escape:
                score += 2f; // Only valuable when in danger (handled by GetEscapeScore)
                break;

            case SpellEffectType.Dispel:
                score += 4f; // Situational (handled by GetDispelScore)
                break;

            case SpellEffectType.Wall:
                score += 7f;
                break;

            case SpellEffectType.Illusion:
                score += 6f;
                // Illusions are great for self-protection
                if (spell.TargetType == SpellTargetType.Self) score += 4f;
                break;

            case SpellEffectType.Divination:
                score += 1f; // Rarely useful in combat
                break;
        }

        // Spell level contributes to base value
        score += spell.SpellLevel * 1.5f;

        return score;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  ENEMY TYPE RECOGNITION (T3.6 / T4.5)
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Score modifier based on enemy creature type.</summary>
    private static float GetEnemyTypeScore(CharacterController caster, CharacterController enemy, SpellData spell)
    {
        if (enemy == null || enemy.Stats == null || spell == null) return 0f;

        float score = 0f;

        // Immune to mind-affecting effects: the one shared rule the spell resolver applies (CharacterStats.IsImmuneToMindAffecting:
        // undead, constructs, oozes, plants and vermin by type, any mindless creature, an explicit immunity; MM p.313, which
        // gives plants the immunity whatever their Intelligence). Until batch 13 step 7 the AI kept its own per-type list,
        // which missed plants and counted a mindless creature as undead. It reads the truth, as the omniscient provider does;
        // batch 17 can expose it as a knowledge fact.
        if (spell.IsMindAffecting && SpellUtilities.IsImmuneToMindAffecting(enemy))
            score -= 50f;

        if (IsCreatureType(caster, enemy, "Undead"))
        {
            // An inflict spell cures an undead (PHB p.244; SPL-005)
            if (SpellDiceRules.OutcomeFor(spell, enemy.Stats) == SpellEnergyOutcome.HealsUndead) score -= 100f;
            // Positive energy heals are damage to undead — bonus
            if (spell.EffectType == SpellEffectType.Damage &&
                !string.IsNullOrEmpty(spell.DamageType) &&
                spell.DamageType.IndexOf("positive", StringComparison.OrdinalIgnoreCase) >= 0)
                score += 10f;
        }

        // Construct: immune to many spell effects
        if (IsCreatureType(caster, enemy, "Construct"))
        {
            if (spell.EffectType == SpellEffectType.Control) score -= 20f;
        }

        return score;
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  ENCOUNTER DIFFICULTY ESTIMATION (T2.2)
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Estimate encounter difficulty relative to caster level.
    /// Returns 0=easy, 1=medium, 2=hard, 3=boss.
    /// </summary>
    public static int EstimateEncounterDifficulty(
        CharacterController caster, List<CharacterController> allCombatants)
    {
        if (caster == null || caster.Stats == null || allCombatants == null) return 1;

        int casterLevel = caster.Stats.Level;
        int maxEnemyLevel = 0;
        int enemyCount = 0;

        for (int i = 0; i < allCombatants.Count; i++)
        {
            var c = allCombatants[i];
            if (c == null || c.Stats == null || c.Stats.IsDead) continue;
            if (!TeamUtility.IsEnemy(caster, c)) continue;
            enemyCount++;
            if (c.Stats.Level > maxEnemyLevel) maxEnemyLevel = c.Stats.Level;
        }

        if (enemyCount == 0) return 0;

        int levelDiff = maxEnemyLevel - casterLevel;
        if (levelDiff >= 4 || enemyCount >= 6) return 3; // Boss
        if (levelDiff >= 2 || enemyCount >= 4) return 2; // Hard
        if (levelDiff >= 0 || enemyCount >= 2) return 1; // Medium
        return 0; // Easy
    }

    // ═══════════════════════════════════════════════════════════════════════
    //  HELPER METHODS
    // ═══════════════════════════════════════════════════════════════════════

    private static bool HasAdjacentEnemy(CharacterController caster, List<CharacterController> allCombatants)
    {
        if (caster == null || allCombatants == null) return false;
        for (int i = 0; i < allCombatants.Count; i++)
        {
            var c = allCombatants[i];
            if (c == null || c.Stats == null || c.Stats.IsDead) continue;
            if (!TeamUtility.IsEnemy(caster, c)) continue;
            // Adjacent or in the caster's own square (a square-mate threatens it, PHB p.149, CMB-131).
            if (SquareGridUtils.GetChebyshevDistance(caster.GridPosition, c.GridPosition) <= 1)
                return true;
        }
        return false;
    }

    private static int CountAdjacentEnemies(CharacterController caster, List<CharacterController> allCombatants)
    {
        if (caster == null || allCombatants == null) return 0;
        int count = 0;
        for (int i = 0; i < allCombatants.Count; i++)
        {
            var c = allCombatants[i];
            if (c == null || c.Stats == null || c.Stats.IsDead) continue;
            if (!TeamUtility.IsEnemy(caster, c)) continue;
            // Adjacent or in the caster's own square (a square-mate threatens it, PHB p.149, CMB-131).
            if (SquareGridUtils.GetChebyshevDistance(caster.GridPosition, c.GridPosition) <= 1)
                count++;
        }
        return count;
    }

    private static float GetNearestEnemyDistance(CharacterController caster, List<CharacterController> allCombatants)
    {
        if (caster == null || allCombatants == null) return float.MaxValue;
        float minDist = float.MaxValue;
        for (int i = 0; i < allCombatants.Count; i++)
        {
            var c = allCombatants[i];
            if (c == null || c.Stats == null || c.Stats.IsDead) continue;
            if (!TeamUtility.IsEnemy(caster, c)) continue;
            int dist = SquareGridUtils.GetDistance(caster.GridPosition, c.GridPosition);
            if (dist < minDist) minDist = dist;
        }
        return minDist;
    }

    private static int CountEnemies(CharacterController caster, List<CharacterController> allCombatants)
    {
        if (caster == null || allCombatants == null) return 0;
        int count = 0;
        for (int i = 0; i < allCombatants.Count; i++)
        {
            var c = allCombatants[i];
            if (c == null || c.Stats == null || c.Stats.IsDead) continue;
            if (TeamUtility.IsEnemy(caster, c)) count++;
        }
        return count;
    }

    private static int CountAllies(CharacterController caster, List<CharacterController> allCombatants)
    {
        if (caster == null || allCombatants == null) return 0;
        int count = 0;
        for (int i = 0; i < allCombatants.Count; i++)
        {
            var c = allCombatants[i];
            if (c == null || c.Stats == null || c.Stats.IsDead) continue;
            if (c == caster || TeamUtility.IsAlly(caster, c)) count++;
        }
        return count;
    }

    private static int CountMeleeAllies(CharacterController caster, List<CharacterController> allCombatants)
    {
        if (caster == null || allCombatants == null) return 0;
        int count = 0;
        for (int i = 0; i < allCombatants.Count; i++)
        {
            var c = allCombatants[i];
            if (c == null || c.Stats == null || c.Stats.IsDead) continue;
            if (c != caster && !TeamUtility.IsAlly(caster, c)) continue;
            if (IsFrontliner(c)) count++;
        }
        return count;
    }

    private static int CountRangedAllies(CharacterController caster, List<CharacterController> allCombatants)
    {
        if (caster == null || allCombatants == null) return 0;
        int count = 0;
        for (int i = 0; i < allCombatants.Count; i++)
        {
            var c = allCombatants[i];
            if (c == null || c.Stats == null || c.Stats.IsDead) continue;
            if (c != caster && !TeamUtility.IsAlly(caster, c)) continue;
            if (!IsFrontliner(c)) count++;
        }
        return count;
    }

    private static bool IsFrontliner(CharacterController character)
    {
        if (character == null || character.Stats == null) return false;
        // Fighter, Barbarian, Paladin, Ranger with melee, Monk
        return character.Stats.HasClass("Fighter") || character.Stats.IsBarbarian ||
               character.Stats.IsPaladin || character.Stats.IsMonk ||
               (character.Stats.GetMeleeAttackBonus() > character.Stats.GetRangedAttackBonus());
    }

    private static bool IsProtectiveSpell(SpellData spell)
    {
        if (spell == null) return false;
        return spell.BuffACBonus > 0 || spell.BuffShieldBonus > 0 ||
               spell.BuffDeflectionBonus > 0 || spell.BuffTempHP > 0 ||
               spell.BuffDamageResistanceAmount > 0 || spell.BuffDamageReductionAmount > 0;
    }

    /// <summary>Average healing at the caster's caster level (SpellDiceRules, SPL-005).</summary>
    private static int EstimateHealAmount(SpellData spell, CharacterController caster)
    {
        if (spell == null) return 0;
        int casterLevel = SpellDiceRules.CasterLevelFor(caster?.Stats, spell);
        return Mathf.FloorToInt(SpellDiceRules.Healing(spell, casterLevel).Average);
    }

    /// <summary>
    /// Average damage at the caster's caster level (SpellDiceRules, SPL-005); a custom resolver's dice where the spell's data
    /// dice are a placeholder (CustomSpellDice.TryDamageEstimate, batch 11 step 28: Fireball's 1d6 per level, which this
    /// estimate read as 1d6 before); Magic Missile counts its listed missiles.
    /// </summary>
    private static int EstimateAverageDamage(SpellData spell, CharacterController caster)
    {
        if (spell == null) return 0;
        int casterLevel = SpellDiceRules.CasterLevelFor(caster?.Stats, spell);
        SpellDice damage = CustomSpellDice.TryDamageEstimate(spell, casterLevel, out SpellDice custom) ? custom : SpellDiceRules.Damage(spell, casterLevel);
        int diceAvg = Mathf.FloorToInt(damage.Average);
        int missileAvg = 0;
        if (spell.AutoHit && spell.MissileCount > 0)
            missileAvg = spell.MissileCount * ((spell.DamageDice + 1) / 2 + spell.BonusDamage);
        return Mathf.Max(diceAvg, missileAvg);
    }

    private static bool IsHealerProfile(CharacterController caster)
    {
        if (caster == null) return false;
        return caster.aiProfile is HealerAIProfile;
    }

    private static int CountSpellsByEffect(List<SpellData> spells, SpellEffectType effectType)
    {
        if (spells == null) return 0;
        int count = 0;
        for (int i = 0; i < spells.Count; i++)
        {
            if (spells[i] != null && spells[i].EffectType == effectType)
                count++;
        }
        return count;
    }

    /// <summary>
    /// True when <paramref name="caster"/> knows <paramref name="character"/> to be of creature type <paramref name="type"/>:
    /// the typed CreatureType fact through the knowledge provider, its spelling normalized by the one creature-type parser
    /// (batch 13 step 7, AI-078). Before, any creature tag containing the type's name counted, and a mindless creature
    /// counted as undead.
    /// </summary>
    private static bool IsCreatureType(CharacterController caster, CharacterController character, string type)
    {
        if (character == null || character.Stats == null) return false;
        return DND35.AI.Knowledge.KnowledgeService.ViewOf(caster, character).Has(DND35.AI.Knowledge.FactKey.CreatureType, type);
    }
}
