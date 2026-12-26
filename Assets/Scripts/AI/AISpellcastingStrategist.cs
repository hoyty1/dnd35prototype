using System;
using System.Collections.Generic;
using System.Linq;
using DND35.AI;
using DND35.AI.Knowledge;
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
    /// <summary>
    /// The share of a buff's effect that casting it before the foes close adds (batch 15 step 12, AI-022): it is then in
    /// place for the whole fight, past the effect's horizon of SpellValue.HorizonRounds rounds. Half with no foe within
    /// SAFE_CASTING_DISTANCE squares, a quarter with one closer; a long buff (hours) adds a quarter more, a protective one
    /// 15%. An AI estimate, not a rule.
    /// </summary>
    public const float PRE_BUFF_SHARE = 0.5f;
    private const float PRE_BUFF_NEAR_SHARE = 0.25f;
    private const float PRE_BUFF_LONG_SHARE = 0.25f;
    private const float PRE_BUFF_PROTECTIVE_SHARE = 0.15f;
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

    // T2.2: Resource management, as shares of the spell's own effect value (batch 15 step 12, AI-082)
    public const float LOW_RESOURCE_THRESHOLD = 0.30f;
    public const float LAST_SLOT_SHARE = 0.20f;
    public const float CRITICAL_SLOT_SHARE = 0.15f;
    public const float LAST_HEAL_SHARE = 0.25f;
    /// <summary>The most of its effect a last slot's reserve takes: a spell keeps at least half its worth.</summary>
    public const float MAX_RESERVE_SHARE = 0.5f;

    // T2.3: Dispel
    private const float DISPEL_PER_BUFF_BONUS = 10f;
    private const float DISPEL_GAME_CHANGING_BONUS = 25f;

    // T2.4: Summoning
    private const float SUMMON_OUTNUMBERED_BONUS = 15f;
    private const float SUMMON_ALONE_BONUS = 20f;

    // T3.1: Multi-round planning: only a registered plan's follow-up scores (RegisterPlan has no caller, AI-011); the flat
    // setup bonus every Buff got in rounds 1-2 was dropped in batch 15 step 12 (AI-022, AI-011 narrowed).

    /// <summary>
    /// Doing nothing is worth 0 (batch 15 step 12, AI-069): the AI casts a spell only when its score is above this
    /// (AIService.ScoreCastableSpells), in expected hit points like every term.
    /// </summary>
    public const float DoingNothingScore = 0f;

    /// <summary>The bound of a profile's school preference term (AI-022): 0 to this many expected hit points.</summary>
    public const float SchoolTermMax = 12f;

    // T3.2: Spell combos
    /// <summary>A summon with a buff to follow it: a quarter of its effect more (batch 15 step 12; was a flat +10).</summary>
    public const float COMBO_SUMMON_SHARE = 0.25f;
    /// <summary>Web or Grease: a tenth of its effect more for each ranged ally that shoots the held foes (batch 15 step 12; was +3 each).</summary>
    public const float COMBO_RANGED_ALLY_SHARE = 0.1f;
    private const float COMBO_FOLLOWUP_BONUS = 15f;

    // T3.3: Area denial
    private const float WALL_SPLIT_BONUS = 20f;
    /// <summary>A control spell while outnumbered: half its effect more (batch 15 step 12; was a flat +12, and +10 more for an aim on 3 foes, which the effect now counts).</summary>
    public const float OUTNUMBERED_CONTROL_SHARE = 0.5f;

    // T4 class bonuses
    private const float DOMAIN_SPELL_BONUS = 6f;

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
    /// True when <paramref name="spell"/> is a buff or illusion still active on <paramref name="caster"/> with more than
    /// a round left (or indefinite, or one it concentrates on, which a recast would only end and restart, PHB p.176), so
    /// the AI does not recast it: the same spell does not stack (PHB p.171). <paramref name="remaining"/> is its rounds
    /// left (StatusEffectManager.GetRemainingRounds). The chooser's buff-already-active test (AIService.ScoreCastableSpells)
    /// and the item candidates' (AiItemCastCandidates.Build, batch 15 step 16) both read it.
    /// </summary>
    public static bool IsBuffStillActive(CharacterController caster, SpellData spell, out int remaining)
    {
        remaining = 0;
        StatusEffectManager statusMgr = caster != null ? caster.StatusEffectManager : null;
        if (spell == null || statusMgr == null
            || (spell.EffectType != SpellEffectType.Buff && spell.EffectType != SpellEffectType.Illusion)
            || !statusMgr.HasEffect(spell.SpellId))
            return false;
        remaining = statusMgr.GetRemainingRounds(spell.SpellId);
        // Recast when about to expire (1 round or less): -1 is indefinite, ConcentrationRounds a concentration spell.
        return remaining > 1 || remaining == -1 || remaining == SpellDurationRules.ConcentrationRounds;
    }

    /// <summary>
    /// A spell whose cast in a fight spends an action for nothing, so the AI never takes it as a candidate (an AI choice,
    /// not a rule: a PC can still cast them): a spell flagged
    /// <see cref="SpellData.IsPlaceholder"/> (its effect is not built: Arcane Lock; a DMG sample may keep one prepared, DR4);
    /// and the spells with no combat effect in this build (<see cref="NoCombatEffectSpellIds"/>: Light, Detect Magic,
    /// Prestidigitation, Read Magic and the like). Batch 15 step 12 (AI-069) widened it from Alter Self alone, and step 19
    /// took Alter Self off once its form became real (SPL-135; SpellValue.AlterSelfValue weighs it); the melee
    /// routines' cast-first gate (AIProfile.IsCastFirstCandidate) reads it too.
    /// </summary>
    public static bool HasNoModelledCombatEffect(SpellData spell)
    {
        if (spell == null)
            return false;
        if (spell.IsPlaceholder)
            return true;
        return !string.IsNullOrEmpty(spell.SpellId) && NoCombatEffectSpellIds.Contains(spell.SpellId);
    }

    /// <summary>
    /// Spells whose effect does not change a fight in this build: light, minor tricks, reading, repairs, carrying, messages
    /// and marks, opening and locking, water, direction, the detections, identification, translation, erasing, a servant,
    /// an alarm, finding an object, purifying food, locks and portals, a floating disk, an augury (AI-069; moved here from
    /// AIProfile in batch 15 step 12, with Detect Magic, Detect Evil, Identify and Knock, which SpellCategoryClassifier files
    /// as Divination or Utility, Purify Food and Drink, which the step's first caster soak showed an NPC druid casting as
    /// an unmodelled Buff, and Arcane Lock, Hold Portal, Floating Disk and Augury). See Invisibility is not on it: it
    /// lets the caster see an invisible foe.
    /// </summary>
    private static readonly HashSet<string> NoCombatEffectSpellIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        SpellNames.LIGHT,
        SpellNames.DANCING_LIGHTS,
        SpellNames.PRESTIDIGITATION,
        SpellNames.READ_MAGIC,
        SpellNames.MENDING,
        SpellNames.MAGE_HAND,
        SpellNames.MESSAGE,
        SpellNames.ARCANE_MARK,
        SpellNames.OPEN_CLOSE,
        SpellNames.CREATE_WATER,
        SpellNames.KNOW_DIRECTION,
        SpellNames.DETECT_MAGIC,
        SpellNames.DETECT_EVIL,
        SpellNames.DETECT_POISON,
        SpellNames.DETECT_CHAOS,
        SpellNames.DETECT_GOOD,
        SpellNames.DETECT_LAW,
        SpellNames.DETECT_UNDEAD,
        SpellNames.DETECT_SECRET_DOORS,
        SpellNames.COMPREHEND_LANGUAGES,
        SpellNames.ERASE,
        SpellNames.UNSEEN_SERVANT,
        SpellNames.ALARM,
        SpellNames.CONTINUAL_FLAME,
        SpellNames.DARKVISION, // fights are lit unless a scenario says otherwise (batch 17 step 5b)
        SpellNames.LOCATE_OBJECT,
        SpellNames.MAKE_WHOLE,
        SpellNames.IDENTIFY,
        SpellNames.KNOCK,
        SpellNames.PURIFY_FOOD_DRINK,
        SpellNames.ARCANE_LOCK,
        SpellNames.HOLD_PORTAL,
        SpellNames.FLOATING_DISK,
        SpellNames.AUGURY,
        SpellNames.GHOST_SOUND,
        SpellNames.DISGUISE_SELF,
    };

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
            return IsWastedOnGlobe(spell, caster) || IsWastedOnSwarm(caster, spell, caster) || !IsLegalSpellTarget(gm, caster, spell, caster, int.MaxValue) ? null : caster;

        // An inflict spell for a wounded undead ally the caller named, the healer's patient (PHB p.244: negative energy
        // cures an undead; batch 15 step 13, AI-062): the healer turn passes its patient as the fallback. The spell is for
        // the patient: out of reach (the healer then approaches) it has no target, rather than a foe.
        if (IsUndeadPatient(caster, spell, fallbackTarget))
            return IsUndeadPatientFor(caster, spell, fallbackTarget, gm) ? fallbackTarget : null;

        bool isAllySpell = IsAllyTargetedSpell(spell);

        if (isAllySpell)
        {
            CharacterController ally = SelectBestAllyTarget(caster, spell, allCombatants, gm);
            // A cure with no one of its side to cure harms an undead foe (PHB p.215: Will half, spell resistance; batch 15
            // step 13, AI-062): the foe ScoreEnemyTarget lets through (only a foe the cure harms).
            // Never when the caller named a friendly patient (the healer's turn, which approaches a patient out of reach,
            // batch 14's ChooseHealerApproach): the cure is for that patient, not for a foe.
            if (ally == null && SpellDiceRules.CuresHitPoints(spell)
                && (fallbackTarget == null || TeamUtility.IsEnemy(caster, fallbackTarget)))
                return SelectBestEnemyTarget(caster, spell, fallbackTarget, allCombatants, gm);
            return ally;
        }

        return SelectBestEnemyTarget(caster, spell, fallbackTarget, allCombatants, gm);
    }

    /// <summary>
    /// Whether <paramref name="patient"/> is a wounded undead ally of <paramref name="caster"/> that the hostile-routed
    /// <paramref name="spell"/> cures (an inflict spell, SpellDiceRules.RestoresHitPointsTo; PHB p.244) and that the cast may
    /// reach: no globe or swarm immunity keeps the spell out, and the cast core's legality lets it through (batch 15 step 13,
    /// AI-062). A cure is ally-routed already and never takes this path.
    /// </summary>
    public static bool IsUndeadPatientFor(CharacterController caster, SpellData spell, CharacterController patient, GameManager gm)
    {
        if (!IsUndeadPatient(caster, spell, patient))
            return false;
        if (IsWastedOnGlobe(spell, patient) || IsWastedOnSwarm(caster, spell, patient))
            return false;
        int rangeSquares = Mathf.Max(1, AiMetamagicPlanner.RangeSquaresFor(caster, spell));
        return IsLegalSpellTarget(gm, caster, spell, patient, rangeSquares);
    }

    /// <summary>
    /// Whether <paramref name="patient"/> is a wounded undead ally of <paramref name="caster"/> (or the caster) that the
    /// hostile-routed <paramref name="spell"/> cures (an inflict spell; SpellDiceRules.RestoresHitPointsTo, PHB p.244),
    /// without the reach and ward tests of <see cref="IsUndeadPatientFor"/> (batch 15 step 13, AI-062).
    /// </summary>
    private static bool IsUndeadPatient(CharacterController caster, SpellData spell, CharacterController patient)
    {
        if (caster == null || spell == null || patient == null || patient.Stats == null || patient.Stats.IsDead)
            return false;
        if (IsAllyTargetedSpell(spell) || (patient != caster && !TeamUtility.IsAlly(caster, patient)))
            return false;
        if (!SpellDiceRules.IsUndead(patient.Stats) || !SpellDiceRules.RestoresHitPointsTo(spell, patient.Stats))
            return false;
        return patient.Stats.CurrentHP < patient.Stats.TotalMaxHP;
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
            if (IsWastedOnSwarm(caster, spell, candidate)) continue; // an allied swarm (MM p.316; AI-059)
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
        if (bestTarget == null && (IsWastedOnGlobe(spell, caster) || IsWastedOnSwarm(caster, spell, caster)))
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

            // A ray or a touch at a foe it does not see is measured to the square it goes to, by the legality below (batch 17 step 9).
            bool atSquare = SpellAimRules.GoesAtSquares(spell) && !SightRules.Sees(caster, candidate);
            if (!atSquare && CasterLevelRules.DistanceToTarget(caster, candidate) > rangeSquares) continue;

            // Sight of the enemy, or for a touch the square it stands in, with or without a GameManager (PHB p.175; the
            // cast core's own test, and what this caster can know).
            if (NeedsSpellTargetFound(spell) && !CanFindSpellTarget(caster, candidate, spell))
                continue;
            if (IsWastedOnGlobe(spell, candidate))
                continue;
            // A swarm is immune to a spell that targets creatures (MM p.316; batch 15 step 13, AI-059): an area takes it.
            if (IsWastedOnSwarm(caster, spell, candidate))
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
        // Nor an enemy the caster cannot see or find by touch (PHB p.175; the test above).
        if (bestTarget == null && NeedsSpellTargetFound(spell) && !CanFindSpellTarget(caster, fallbackTarget, spell))
            return null;
        // An inflict spell cures an undead and does nothing to a construct (SpellDiceRules, SPL-005): no such fallback.
        if (bestTarget == null && fallbackTarget != null && spell.EffectType == SpellEffectType.Damage
            && spell.Energy != SpellEnergy.None && !SpellDiceRules.Harms(spell, fallbackTarget.Stats))
            return null;
        // A cure on a foe it does not harm (a living one: it would heal it) is no fallback either (AI-062).
        if (bestTarget == null && fallbackTarget != null && spell.EffectType == SpellEffectType.Healing
            && !SpellDiceRules.Harms(spell, fallbackTarget.Stats))
            return null;
        if (bestTarget == null && (IsWastedOnGlobe(spell, fallbackTarget) || IsWastedOnSwarm(caster, spell, fallbackTarget)))
            return null;
        // Nor a foe that cannot understand a language-dependent spell, or one already following a suggestion from this
        // caster's side (batch 16 step 8c review; ScoreEnemyTarget's refusals).
        if (bestTarget == null && fallbackTarget != null && IsRefusedLanguageOrSuggestionTarget(spell, caster, fallbackTarget))
            return null;
        // The caller's fallback only when the cast at it is legal (batch 11 step 22): a refused cast spends the turn's try.
        if (bestTarget == null && fallbackTarget != null && gm != null && !IsLegalSpellTarget(gm, caster, spell, fallbackTarget, rangeSquares))
            return null;
        return bestTarget ?? fallbackTarget;
    }

    /// <summary>A spell aimed at one enemy, or a touch, needs its target found; an area does not.</summary>
    private static bool NeedsSpellTargetFound(SpellData spell)
        => spell.TargetType == SpellTargetType.SingleEnemy || spell.IsMeleeTouchSpell();

    /// <summary>
    /// Whether <paramref name="caster"/>, choosing a target, can aim <paramref name="spell"/> at the enemy <paramref name="target"/>: the
    /// rule's own test (SpellTargetingService.CanSeeOrTouch, PHB p.175, the cast core's and the PC's; batch 17 step 3) and,
    /// for an attack at an enemy it does not see, which the rule allows, knowing where to send it: for a touch the square pinpointed this
    /// round (CharacterController.HasPinpointed), for a ray any square it has in mind, or none in the dark (SpellAimRules, batch 17
    /// step 9). What the chooser knows, never a legality.
    /// </summary>
    internal static bool CanFindSpellTarget(CharacterController caster, CharacterController target, SpellData spell)
    {
        if (!SpellTargetingService.CanSeeOrTouch(caster, target, spell))
            return false;
        if (target == caster || SightRules.Sees(caster, target))
            return true;
        if (spell.IsMeleeTouchSpell())
            return caster.HasPinpointed(target);
        return !TeamUtility.IsEnemy(caster, target) || SpellAimRules.KnowsWhereToAimRay(caster, target);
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
        if (IsWastedOnGlobe(spell, target) || IsWastedOnSwarm(caster, spell, target))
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

    /// <summary>
    /// True when <paramref name="caster"/> knows <paramref name="target"/> for a swarm that <paramref name="spell"/> cannot affect (MM
    /// p.316: immune to a spell that targets a specific number of creatures, unless a mind-affecting one meets a swarm with an
    /// Intelligence score and a hive mind), so the cast would spend its slot and action for nothing at the cast core's SwarmImmunity
    /// stage (batch 15 step 13, AI-059). The AI picks no such target; with no other target the spell is no candidate and
    /// an area spell, which a swarm does not resist, is left to choose. It asks the same as the spell's score
    /// (TargetNumbers.SwarmImmuneTo; batch 17 step 17b): under fair information a spell that has not failed yet is tried once.
    /// While this read the rule and the score a guess, a wizard found every spell worth casting and none castable, and did nothing.
    /// </summary>
    public static bool IsWastedOnSwarm(CharacterController caster, SpellData spell, CharacterController target)
        => spell != null && target != null && DND35.AI.Valuation.TargetNumbers.SwarmImmuneTo(caster, spell, target);

    /// <summary>
    /// True when, for all <paramref name="caster"/> knows, <paramref name="spell"/> would do nothing to <paramref name="target"/>: a
    /// language-dependent spell at a creature that cannot understand it (TargetNumbers.LanguageProblem; PHB p.174), or
    /// Suggestion at one already following a suggestion from the caster or an ally (TargetNumbers.SuggestedBySide;
    /// a new one would only replace it). Batch 16 step 8c; what it knows since batch 17 step 17b, as in <see cref="IsWastedOnSwarm"/>.
    /// </summary>
    public static bool IsRefusedLanguageOrSuggestionTarget(SpellData spell, CharacterController caster, CharacterController target)
    {
        if (spell == null || target == null)
            return false;
        if (DND35.AI.Valuation.TargetNumbers.LanguageProblem(caster, spell, caster, target) != null)
            return true;
        return spell.SpellId == SpellNames.SUGGESTION && DND35.AI.Valuation.TargetNumbers.SuggestedBySide(caster, target, caster);
    }

    /// <summary>Score an enemy as a target for offensive spells (incorporates save/resistance analysis).</summary>
    private static float ScoreEnemyTarget(CharacterController caster, CharacterController enemy, SpellData spell, GameManager gm)
    {
        float score = 10f;
        if (enemy == null || enemy.Stats == null) return float.NegativeInfinity;

        // An inflict spell would cure an undead enemy and does nothing to a construct (SpellDiceRules, SPL-005).
        if (spell.EffectType == SpellEffectType.Damage && spell.Energy != SpellEnergy.None && !SpellDiceRules.Harms(spell, enemy.Stats))
            return float.NegativeInfinity;
        // A cure is aimed at a foe only when it harms it: an undead (PHB p.215; batch 15 step 13, AI-062).
        if (spell.EffectType == SpellEffectType.Healing && !SpellDiceRules.Harms(spell, enemy.Stats))
            return float.NegativeInfinity;
        // A swarm is immune to a spell that targets creatures (MM p.316; AI-059).
        if (IsWastedOnSwarm(caster, spell, enemy))
            return float.NegativeInfinity;
        // A language-dependent spell does nothing to a foe that cannot understand the caster (Int 2 or less, deafened, a
        // Silence; PHB p.174; LanguageDependentRules, batch 16 step 8c, SPL-334), and a second suggestion to a foe that already
        // follows one from this caster or an ally only replaces it: the AI picks neither.
        if (IsRefusedLanguageOrSuggestionTarget(spell, caster, enemy))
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
            float estDamage = EstimateAverageDamage(spell, caster);
            if (estDamage >= enemy.Stats.CurrentHP && enemy.Stats.CurrentHP > 0)
                score += 15f; // This spell will likely kill the target
        }

        // Spell resistance penalty
        if (spell.SpellResistanceApplies && enemy.Stats.SpellResistance > 0)
        {
            int casterLevel = AiItemCastCandidates.CasterLevelFor(caster, spell); // an item's own caster level (DMG p.238, p.245)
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

    /// <summary>
    /// The pre-buff term in expected hit points (batch 15 step 12, AI-022): a Buff or Illusion cast in rounds 1-2 (and in
    /// the surprise round, round 0, since combat basics step 22c) with no
    /// foe adjacent is worth a share of its own effect more (PRE_BUFF_SHARE and the shares beside it), so a buff worth
    /// nothing gains nothing and a pre-buff never outweighs an attack spell by a fixed amount (it was a flat +20, +10 with
    /// a foe within 6 squares, plus up to +8).
    /// </summary>
    public static float GetPreBuffBonus(SpellData spell, CharacterController caster,
        GameManager gm, List<CharacterController> allCombatants, float effect)
    {
        if (spell == null || caster == null || gm == null || effect <= 0f) return 0f;
        if (spell.EffectType != SpellEffectType.Buff &&
            spell.EffectType != SpellEffectType.Illusion) return 0f;

        // Rounds 0-2: the surprise round (round 0, combat basics step 22c) counts as an early round, like round 1, on
        // purpose (step 22c review, 2026-12-20; AI.md): a caster with no foe adjacent may still prefer a long buff there.
        int round = gm.CurrentRound;
        if (round > PRE_BUFF_ROUNDS) return 0f;

        // Check if enemies are adjacent
        bool adjacentEnemy = HasAdjacentEnemy(caster, allCombatants);
        if (adjacentEnemy) return 0f;

        // Check distance to nearest enemy
        float nearestEnemyDist = GetNearestEnemyDistance(caster, allCombatants);
        if (nearestEnemyDist < SAFE_CASTING_DISTANCE) return effect * PRE_BUFF_NEAR_SHARE;

        float share = PRE_BUFF_SHARE;

        // Prioritize long-duration buffs first (Mage Armor > Shield in round 1)
        if (spell.DurationType == DurationType.Hours ||
            (spell.BuffDurationRounds > 100 && spell.BuffDurationRounds != -1))
            share += PRE_BUFF_LONG_SHARE;

        // Protective self-buffs get extra priority
        if (IsProtectiveSpell(spell))
            share += PRE_BUFF_PROTECTIVE_SHARE;

        return effect * share;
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
        // A wand's activation provokes no attack of opportunity (spell trigger, DMG p.213, p.245; the cast core's
        // Provocation stage), so the AI's wand candidate is used normally (batch 15 step 16).
        if (spell.AiItemSource != null && spell.AiItemSource.Kind == CastSourceKind.Wand)
            return 2;

        // A grappling foe threatens no square (PHB p.156), so a cast provokes nothing from it, as the cast core's Provocation
        // stage rules (ThreatSystem): a grappled caster beside only its grappler casts normally (combat basics step 21 review).
        bool threatened = HasAdjacentEnemy(caster, allCombatants, skipGrappling: true);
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

    /// <summary>
    /// The slots <paramref name="spell"/>'s casting class has left (batch 15 step 12, AI-082): <see cref="AtLevel"/> at the
    /// spell's level for that class (R5), <see cref="Total"/> at 1st level and higher; and that class's caster level.
    /// </summary>
    public struct SlotsLeft
    {
        public string ClassName;
        public int SpellLevel;
        public int AtLevel;
        public int Total;
        public int CasterLevel;
    }

    /// <summary>
    /// Counts the real slots left for a cast of <paramref name="spell"/> (AI-082): the class the cast would take
    /// (SpellcastingComponent.CastingClassFor: a prepared slot holding it first, else a spontaneous class's spell per day);
    /// for a prepared class its uncast slots (any spell, not disabled by a negative level or locked by Imbue), for a
    /// spontaneous class its spells per day left, for a paladin or ranger its partial-caster slots left
    /// (PartialCasterData.SlotsRemaining, PHB p.44, p.48); at the level of the slot the cast spends and in all at 1st level
    /// and higher (orisons are not conserved). The slot level is the spell's level for that class (R5), raised by its
    /// metamagic: a prepared metamagic slot's spell spends its slot's level (SpellData.EffectiveSpellLevel), an AI
    /// spontaneous metamagic choice the adjusted level (SpellData.AiChosenMetamagic; PHB p.88) (batch 15 step 12 review).
    /// The caster level is the class's (CharacterStats.GetCasterLevel), else the spell's caster level
    /// (SpellDiceRules.CasterLevelFor). A prepared caster with two slots of its only 2nd-level spell has two left at 2nd
    /// level, not one.
    /// </summary>
    public static SlotsLeft CountSlotsLeft(SpellcastingComponent spellcasting, SpellData spell)
    {
        var result = new SlotsLeft();
        if (spellcasting == null || spell == null)
            return result;
        MetamagicData chosen = spell.AiChosenMetamagic != null && spell.AiChosenMetamagic.HasAnyMetamagic ? spell.AiChosenMetamagic : null;
        string castClass = spellcasting.CastingClassFor(spell, chosen);
        result.ClassName = castClass;
        int baseLevel = Mathf.Max(0, !string.IsNullOrWhiteSpace(castClass)
            ? spellcasting.GetCastingSpellLevel(spell, castClass) : spellcasting.GetCastingSpellLevel(spell));
        int slotLevel = baseLevel;
        if (spell.IsPreparedMetamagicSlotSpell && spell.EffectiveSpellLevel > baseLevel)
            slotLevel = spell.EffectiveSpellLevel;
        else if (chosen != null)
            slotLevel = Mathf.Max(baseLevel, chosen.GetEffectiveSpellLevel(baseLevel));
        result.SpellLevel = slotLevel;

        SpontaneousCastingData spontaneous = null;
        if (spellcasting.SpontaneousClasses != null)
        {
            foreach (SpontaneousCastingData d in spellcasting.SpontaneousClasses)
            {
                if (d != null && d.IsInitialized && (string.IsNullOrWhiteSpace(castClass)
                    || string.Equals(d.CasterClassName, castClass, StringComparison.OrdinalIgnoreCase)))
                {
                    spontaneous = d;
                    break;
                }
            }
        }

        // A spontaneous class's cast (the class CastingClassFor named, or a caster with no prepared slots) spends its spells
        // per day; a prepared class's spends an uncast slot; a paladin's or ranger's a partial-caster slot.
        bool spontaneousCast = spontaneous != null && (!string.IsNullOrWhiteSpace(castClass) || !spellcasting.HasPreparedSlots);
        PartialCasterData partial = spellcasting.IsPartialCaster ? spellcasting.PartialData : null;
        bool partialCast = !spontaneousCast && partial != null
            && (string.IsNullOrWhiteSpace(castClass) ? !spellcasting.HasPreparedSlots
                : string.Equals(partial.ClassName, castClass, StringComparison.OrdinalIgnoreCase));
        if (partialCast && string.IsNullOrWhiteSpace(castClass))
        {
            // The partial class's own list level (R5), with the cast's metamagic.
            castClass = partial.ClassName;
            result.ClassName = castClass;
            int partialLevel = spell.GetSpellLevelFor(castClass);
            if (partialLevel >= 1)
                result.SpellLevel = chosen != null ? Mathf.Max(partialLevel, chosen.GetEffectiveSpellLevel(partialLevel)) : partialLevel;
        }
        if (spontaneousCast)
        {
            result.AtLevel = Mathf.Max(0, spontaneous.GetSlotsRemaining(result.SpellLevel));
            for (int level = 1; level <= 9; level++)
                result.Total += Mathf.Max(0, spontaneous.GetSlotsRemaining(level));
        }
        else if (partialCast)
        {
            int[] left = partial.SlotsRemaining;
            if (left != null)
            {
                if (result.SpellLevel >= 1 && result.SpellLevel < left.Length)
                    result.AtLevel = Mathf.Max(0, left[result.SpellLevel]);
                for (int level = 1; level < left.Length; level++)
                    result.Total += Mathf.Max(0, left[level]);
            }
        }
        else
        {
            foreach (SpellSlot slot in spellcasting.SpellSlots)
            {
                if (slot == null || !slot.CanCast)
                    continue;
                if (!string.IsNullOrWhiteSpace(castClass) && !string.IsNullOrWhiteSpace(slot.CasterClassName)
                    && !string.Equals(slot.CasterClassName, castClass, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (slot.Level >= 1)
                    result.Total++;
                if (slot.Level == result.SpellLevel)
                    result.AtLevel++;
            }
        }

        CharacterController owner = spellcasting.GetComponent<CharacterController>();
        CharacterStats stats = owner != null ? owner.Stats : null;
        int classCasterLevel = stats != null && !string.IsNullOrWhiteSpace(castClass) ? stats.GetCasterLevel(castClass) : 0;
        result.CasterLevel = classCasterLevel > 0 ? classCasterLevel : Mathf.Max(1, SpellDiceRules.CasterLevelFor(stats, spell));
        return result;
    }

    /// <summary>
    /// The cures that <paramref name="spellcasting"/> can still cast (batch 15 step 12 review; the Healer's last-cure
    /// reserve): its uncast prepared slots holding a spell that cures hit points (SpellDiceRules.CuresHitPoints); a
    /// spontaneous class's spells per day left at each level where it knows such a spell; and, for a cleric who converts
    /// to cure spells (PHB p.32: a good cleric, or a neutral one that chose cure), each other uncast non-domain cleric slot,
    /// which it may give up for the cure of its level. Each slot counts once, whatever it holds.
    /// </summary>
    public static int CountCuresLeft(SpellcastingComponent spellcasting)
    {
        if (spellcasting == null)
            return 0;
        int cures = 0;
        bool convertsToCure = false;
        if (spellcasting.HasConversion("Cleric"))
        {
            SpellData conversion = spellcasting.GetSpontaneousSpell(1, "Cleric");
            convertsToCure = conversion != null && SpellDiceRules.CuresHitPoints(conversion);
        }
        foreach (SpellSlot slot in spellcasting.SpellSlots)
        {
            if (slot == null || !slot.CanCast)
                continue;
            if (SpellDiceRules.CuresHitPoints(slot.PreparedSpell))
                cures++;
            else if (convertsToCure && !slot.IsDomainSlot && string.Equals(slot.CasterClassName, "Cleric", StringComparison.OrdinalIgnoreCase))
                cures++;
        }
        if (spellcasting.SpontaneousClasses != null)
        {
            foreach (SpontaneousCastingData d in spellcasting.SpontaneousClasses)
            {
                if (d == null || !d.IsInitialized)
                    continue;
                for (int level = 0; level <= 9; level++)
                {
                    List<string> known = d.GetKnownSpellsAtLevel(level);
                    if (known == null)
                        continue;
                    bool knowsCure = false;
                    for (int i = 0; i < known.Count && !knowsCure; i++)
                        knowsCure = SpellDiceRules.CuresHitPoints(SpellDatabase.GetSpell(known[i]));
                    if (knowsCure)
                        cures += Mathf.Max(0, d.GetSlotsRemaining(level));
                }
            }
        }
        return cures;
    }

    /// <summary>
    /// The resource term in expected hit points (batch 15 step 12, AI-082): what keeping the slot for later is worth, a
    /// share of the spell's own <paramref name="effectValue"/>, from the real slots left (<see cref="CountSlotsLeft"/>):
    /// <list type="bullet">
    /// <item>the last slot of its level, at 2nd level or higher: -(<see cref="LAST_SLOT_SHARE"/> + 0.05 x level) of the
    /// effect, and at 4th level or higher a further -<see cref="CRITICAL_SLOT_SHARE"/>, at most
    /// <see cref="MAX_RESERVE_SHARE"/>;</item>
    /// <item>few slots left (fewer than <see cref="LOW_RESOURCE_THRESHOLD"/> per caster level) for a 3rd-level or higher
    /// spell: -1 per spell level;</item>
    /// <item>a Healer's last cure (<see cref="CountCuresLeft"/>: the slots and spells per day that can still cure):
    /// -<see cref="LAST_HEAL_SHARE"/> of the effect;</item>
    /// <item>the last escape spell while above 40% of its hit points: -20 (escape spells are valued only by the danger,
    /// GetEscapeScore).</item>
    /// </list>
    /// The last-slot reserve leaves a spell at least half its effect. It reads the slots, the casting class's spell level and its caster
    /// level, not the distinct spells, SpellData.SpellLevel or CharacterStats.Level (until step 12 it counted each castable
    /// spell once, so a caster with two copies of its only 2nd-level spell took the last-slot penalty on its first cast).
    /// <paramref name="reason"/> names the rules that applied.
    /// </summary>
    public static float GetResourceManagementScore(
        CharacterController caster, SpellData spell,
        SpellcastingComponent spellcasting, float effectValue, out string reason)
    {
        reason = null;
        if (spell == null || caster == null || spellcasting == null) return 0f;

        // A scroll or wand spends the item, not a slot (batch 15 step 16, AI-009): no slot reserve applies.
        if (AiItemCastCandidates.IsItemCandidate(spell))
        {
            reason = "from " + (spell.AiItemSource.Item != null ? spell.AiItemSource.Item.Name : "an item") + ": no slot spent";
            return 0f;
        }
        // A spell-like ability spends a use, not a slot (MM p.315; batch 16 step 16): no slot reserve applies.
        if (AiSpellLikeCandidates.IsSpellLikeCandidate(spell))
        {
            reason = "spell-like: a use, no slot spent";
            return 0f;
        }

        float worth = Mathf.Max(0f, effectValue);
        float score = 0f;
        // The reason is built only while a SpellScoreTerms collector is open (the cast walk's trace).
        List<string> parts = SpellScoreTerms.Current != null ? new List<string>() : null;
        SlotsLeft slots = CountSlotsLeft(spellcasting, spell);
        int spellLevel = slots.SpellLevel;

        if (slots.AtLevel <= 1 && spellLevel >= 2)
        {
            float share = LAST_SLOT_SHARE + 0.05f * spellLevel;
            if (spellLevel >= 4)
                share += CRITICAL_SLOT_SHARE;
            share = Mathf.Min(share, MAX_RESERVE_SHARE);
            score -= share * worth;
            parts?.Add("last level-" + spellLevel + " slot keeps " + share.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " of its effect");
        }

        float ratio = (float)slots.Total / Mathf.Max(1, slots.CasterLevel);
        if (ratio < LOW_RESOURCE_THRESHOLD && spellLevel >= 3)
        {
            score -= spellLevel;
            parts?.Add(slots.Total + " slots left at caster level " + slots.CasterLevel);
        }

        List<SpellData> allCastable = null;
        if (IsHealerProfile(caster) && SpellDiceRules.CuresHitPoints(spell))
        {
            int cures = CountCuresLeft(spellcasting);
            if (cures <= 1)
            {
                score -= LAST_HEAL_SHARE * worth;
                parts?.Add("last cure");
            }
        }

        if (spell.EffectType == SpellEffectType.Escape)
        {
            allCastable = allCastable ?? spellcasting.GetCastablePreparedSpells();
            int escapeSpells = CountSpellsByEffect(allCastable, SpellEffectType.Escape);
            float hpPct = caster.Stats != null && caster.Stats.TotalMaxHP > 0
                ? (float)caster.Stats.CurrentHP / caster.Stats.TotalMaxHP : 1f;
            if (escapeSpells <= 1 && hpPct > 0.40f)
            {
                score -= 20f;
                parts?.Add("last escape kept for danger");
            }
        }

        reason = parts != null && parts.Count > 0 ? string.Join(", ", parts) : null;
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

        // The summon's level is valued by its effect (SpellValue.Effect, batch 15 step 12), no longer here.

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
        return GetMultiRoundPlanScore(caster, spell, gm.CurrentRound);
    }

    /// <summary>
    /// The follow-up bonus of a registered plan (<see cref="RegisterPlan"/>, which nothing calls yet: AI-011) in round
    /// <paramref name="currentRound"/>. A plain Buff no longer gets a flat setup bonus in rounds 1-2 (batch 15 step 12,
    /// AI-022 and AI-011 narrowed): its value is its effect (SpellValue.BuffValue) and the pre-buff term.
    /// </summary>
    public static float GetMultiRoundPlanScore(CharacterController caster, SpellData spell, int currentRound)
    {
        if (spell == null || caster == null) return 0f;

        int casterId = caster.GetInstanceID();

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
        List<CharacterController> allCombatants, GameManager gm, float effect = 0f)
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
            score += rangedAllies * COMBO_RANGED_ALLY_SHARE * Mathf.Max(0f, effect);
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
                if (hasBuff) score += COMBO_SUMMON_SHARE * Mathf.Max(0f, effect);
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
        AreaPlacement placement = null, float effect = 0f)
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

            // Control is more valuable when outnumbered: a share of its effect (batch 15 step 12). The effect already
            // counts the enemies an area control spell's aim takes in (SpellValue.ControlValue), so the old +10 for an aim
            // on 3 or more is gone.
            if (enemyCount > allyCount) score += OUTNUMBERED_CONTROL_SHARE * Mathf.Max(0f, effect);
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
        // A readied counterspell is AiReadyChoice.ChooseCounterspell, called from AIService.TryExecuteSpellcastAction through
        // TryAIReadyCounterspell (combat basics step 17, D3). This scores casting Dispel Magic higher when enemy casters are present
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

    // The fixed-point school-specialization and Spell Focus terms (GetSchoolSpecializationScore, GetSpellFocusDCScore)
    // were removed in the batch 15 step 12 review (no caller since step 12; a 3.5e specialist gets no DC bonus): the
    // save-DC gain is in the effect term (SpellValue.SaveShare reads SpellUtilities.GetSpellSaveDC, Spell Focus included),
    // and the threatened-cast loss is ThreatenedCastChance.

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
        // Rounds 0 and 1: the surprise round (round 0, combat basics step 22c) is an early round too, on purpose (step 22c
        // review, 2026-12-20; AI.md).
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
    /// The strategist's score of <paramref name="spell"/> in expected hit points, the unit of AI/Valuation/AttackValue
    /// (batch 15 step 12, AI-022): the sum of its terms, each reported to <see cref="SpellScoreTerms"/> with its reason
    /// (AIService's cast walk writes them to AiDecisionTrace):
    /// <list type="bullet">
    /// <item>effect: what the spell does (SpellValue.Effect: expected damage after saves, spell resistance and
    /// resistance; healing up to what is lost; damage prevented or added by a buff; foes' damage denied by control; a
    /// summon's damage), counting the creatures an aimed area reaches;</item>
    /// <item>allies: for a caster with no profile, twice the per-foe effect for each ally an aimed harmful area harms (a
    /// profile prices its own casualties);</item>
    /// <item>finish (+15, a foe the damage likely drops), selfheal (+20 or +10 for a cure when the caster is at 25% or
    /// 40% of its hit points), prebuff (GetPreBuffBonus: a share of a buff's effect while no foe is close), threatened (the effect lost to a
    /// failed defensive cast: -(1 - success) x effect), resource (GetResourceManagementScore, AI-082), dispel, summon,
    /// plan, combo, area, counter, components, domain, bard, druid, escape and enemytype (immunities and undead), as
    /// their methods.</item>
    /// </list>
    /// The save-weakness and resistance bonuses (GetSaveExploitScore, GetResistancePenalty) and the Spell Focus bonus are
    /// no longer added: the effect's save chance and resistance already count them. A spell the AI casts must score above
    /// <see cref="DoingNothingScore"/>. Called by SpellcasterAIProfile.ScoreSpell and AIService.ScoreCastableSpells.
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

        // The area's best aim (batch 11 step 25): the effect counts the creatures it reaches. An area spell the AI casts is
        // scored on the placement its aim search finds (the profile's own ally sparing when it has one).
        AreaPlacement placement = null;
        if (gm != null && AreaAimSearch.IsAreaCastForAI(spell))
        {
            placement = profile != null
                ? profile.FindAreaPlacement(spell, caster, allCombatants, gm)
                : AreaAimSearch.FindBest(spell, caster, allCombatants, gm.Grid);
        }

        // ── Effect, in expected hit points ──
        float effect = DND35.AI.Valuation.SpellValue.Effect(spell, caster, primaryTarget, allCombatants, placement, out string effectReason);
        score += SpellScoreTerms.Note("effect", effect, effectReason);

        if (profile == null && placement != null && placement.AlliesHarmed > 0 && placement.EnemiesHit > 0
            && AreaAimSearch.PolarityOf(spell) == AreaAimPolarity.Harmful)
        {
            float perFoe = effect / placement.EnemiesHit;
            score += SpellScoreTerms.Note("allies", -2f * perFoe * placement.AlliesHarmed, placement.AlliesHarmed + " allies in the area");
        }

        // ── A foe the damage likely drops ──
        if (spell.EffectType == SpellEffectType.Damage && primaryTarget != null && primaryTarget.Stats != null
            && caster != null && TeamUtility.IsEnemy(caster, primaryTarget))
        {
            float estDamage = EstimateAverageDamage(spell, caster);
            if (estDamage >= primaryTarget.Stats.CurrentHP && primaryTarget.Stats.CurrentHP > 0)
                score += SpellScoreTerms.Note("finish", FINISHING_BLOW_VALUE, "average " + DND35.AI.Valuation.SpellValue.Fmt(estDamage) + " drops " + primaryTarget.Stats.CharacterName);
        }

        // ── A cure when the caster itself is low ──
        if (spell.EffectType == SpellEffectType.Healing && effect > 0f && caster != null && caster.Stats != null)
        {
            float hpPct = caster.Stats.TotalMaxHP > 0 ? (float)caster.Stats.CurrentHP / caster.Stats.TotalMaxHP : 1f;
            if (hpPct <= 0.25f) score += SpellScoreTerms.Note("selfheal", 20f, "caster at or below 25%");
            else if (hpPct <= 0.40f) score += SpellScoreTerms.Note("selfheal", 10f, "caster at or below 40%");
        }

        // ── T1.2: Pre-buffing ──
        score += SpellScoreTerms.Note("prebuff", GetPreBuffBonus(spell, caster, gm, allCombatants, effect), "a buff before the foes close");

        // ── T1.3: The effect lost to a failed defensive cast ──
        float castChance = ThreatenedCastChance(caster, spell, allCombatants);
        if (castChance < 1f)
            score += SpellScoreTerms.Note("threatened", -(1f - castChance) * Mathf.Max(0f, effect),
                "threatened, defensive cast succeeds " + castChance.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));

        // ── A scroll's activation (batch 15 step 16, R13): the effect lost to a failed caster level check (DMG p.238) ──
        if (AiItemCastCandidates.IsItemCandidate(spell))
        {
            float activation = AiItemCastCandidates.ActivationChance(caster, spell);
            if (activation < 1f)
                score += SpellScoreTerms.Note("item", -(1f - activation) * Mathf.Max(0f, effect),
                    "caster level check succeeds " + activation.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
            // A failed check can be a mishap that hurts the reader (DMG p.238; the engine's 1d6 per spell level).
            float mishap = AiItemCastCandidates.ExpectedMishapDamage(caster, spell);
            if (mishap > 0f)
                score += SpellScoreTerms.Note("item", -mishap,
                    "mishap expected " + mishap.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " hp to the reader");
        }

        // ── T2.2: Resource management (AI-082) ──
        SpellcastingComponent sc = caster?.Spellcasting;
        if (sc != null)
        {
            float resource = GetResourceManagementScore(caster, spell, sc, effect, out string resourceReason);
            score += SpellScoreTerms.Note("resource", resource, resourceReason);
        }

        // ── T2.3: Dispel logic ──
        if (primaryTarget != null)
            score += SpellScoreTerms.Note("dispel", GetDispelScore(caster, primaryTarget, spell, gm), "buffs on the target");

        // ── T2.4: Summoning tactics ──
        score += SpellScoreTerms.Note("summon", GetSummonScore(caster, spell, allCombatants), "alone or outnumbered");

        // ── T3.1: Multi-round planning (a registered plan's follow-up only) ──
        score += SpellScoreTerms.Note("plan", GetMultiRoundPlanScore(caster, spell, gm), "planned follow-up");

        // ── T3.2: Spell combos ──
        score += SpellScoreTerms.Note("combo", GetComboScore(caster, spell, allCombatants, gm, effect), "combo");

        // ── T3.3: Area denial, on the area's best aim (batch 11 step 25) ──
        score += SpellScoreTerms.Note("area", GetAreaDenialScore(caster, spell, allCombatants, placement, effect), "wall, or control while outnumbered");

        // ── T3.4: Counterspell bonus ──
        score += SpellScoreTerms.Note("counter", GetCounterspellScore(caster, spell, allCombatants), "enemy casters");

        // ── T3.5: The spell's components in the caster's situation ──
        // The metamagic a candidate carries is valued by the planner (AIService.ScoreCastableSpells adds
        // AiMetamagicPlanner.Value; batch 11 step 28, AI-001).
        score += SpellScoreTerms.Note("components", GetComponentSituationScore(caster, spell), "components");

        // ── T4.2: Domain spell bonus ──
        score += SpellScoreTerms.Note("domain", GetDomainSpellScore(caster, spell), "a domain spell");

        // ── T4.3: Bard modifier ──
        score += SpellScoreTerms.Note("bard", GetBardSpellScore(caster, spell, gm), "bard");

        // ── T4.4: Druid modifier ──
        score += SpellScoreTerms.Note("druid", GetDruidSpellScore(caster, spell), "druid");

        // ── T4.5: Escape logic ──
        score += SpellScoreTerms.Note("escape", GetEscapeScore(caster, spell, allCombatants), "danger");

        // ── T4.5: Enemy type recognition ──
        if (primaryTarget != null)
            score += SpellScoreTerms.Note("enemytype", GetEnemyTypeScore(caster, primaryTarget, spell), "immunity or undead");

        // A spell whose effect the estimate values and finds worth nothing now (a cure with nobody hurt, damage a foe is
        // immune to, control on an immune foe) is not lifted above doing nothing by its preference terms (domain,
        // components, druid and the like): it scores 0 at most (batch 15 step 12, AI-069).
        if (DND35.AI.Valuation.SpellValue.ValuesEffectType(spell.EffectType) && effect <= 0f && score > DoingNothingScore)
            score += SpellScoreTerms.Note("noeffect", DoingNothingScore - score, "its effect is worth nothing now");

        return score;
    }

    /// <summary>The value of a foe the damage likely drops: the rounds it would still have acted (an AI estimate).</summary>
    public const float FINISHING_BLOW_VALUE = 15f;

    /// <summary>
    /// The chance the cast goes off when the caster is threatened (batch 15 step 12): 1 when no foe is adjacent or the
    /// cast is quickened (EvaluateDefensiveCasting), else the defensive cast's Concentration success chance (DC 15 + spell
    /// level, PHB p.140). The threatened term takes the rest of the effect off.
    /// </summary>
    public static float ThreatenedCastChance(CharacterController caster, SpellData spell, List<CharacterController> allCombatants)
    {
        if (spell == null || caster == null || caster.Stats == null)
            return 1f;
        if (EvaluateDefensiveCasting(caster, spell, allCombatants) == 2)
            return 1f;
        int dc = ConcentrationService.GetDefensiveCastingDC(spell.SpellLevel);
        int concentrationBonus = ConcentrationService.GetConcentrationBonus(caster);
        return Mathf.Clamp01(ConcentrationService.CalculateSuccessChanceFraction(concentrationBonus, dc));
    }

    /// <summary>
    /// A profile's school preference as a bounded term (batch 15 step 12, AI-022): <paramref name="priority"/> (0-10, the
    /// SpellSchoolPriority range; 1 for a school the profile does not list) maps to 0-<see cref="SchoolTermMax"/>
    /// expected hit points, instead of x10, which reached +100 and swamped every other term.
    /// </summary>
    public static float SchoolTerm(float priority)
        => SchoolTermMax * Mathf.Clamp(priority, 0f, 10f) / 10f;

    // ═══════════════════════════════════════════════════════════════════════
    //  ENEMY TYPE RECOGNITION (T3.6 / T4.5)
    // ═══════════════════════════════════════════════════════════════════════

    /// <summary>Score modifier based on enemy creature type.</summary>
    private static float GetEnemyTypeScore(CharacterController caster, CharacterController enemy, SpellData spell)
    {
        if (enemy == null || enemy.Stats == null || spell == null) return 0f;
        // Not the healer's patient: an undead ally the inflict spell cures (AI-062) takes no undead penalty.
        if (caster != null && !TeamUtility.IsEnemy(caster, enemy) && SpellDiceRules.RestoresHitPointsTo(spell, enemy.Stats)) return 0f;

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

    private static bool HasAdjacentEnemy(CharacterController caster, List<CharacterController> allCombatants, bool skipGrappling = false)
    {
        if (caster == null || allCombatants == null) return false;
        allCombatants = KnowledgeService.SeenOf(caster, allCombatants);
        for (int i = 0; i < allCombatants.Count; i++)
        {
            var c = allCombatants[i];
            if (c == null || c.Stats == null || c.Stats.IsDead) continue;
            if (!TeamUtility.IsEnemy(caster, c)) continue;
            if (skipGrappling && c.IsGrappling()) continue; // a grappler threatens no square (PHB p.156)
            // Adjacent or in the caster's own square (a square-mate threatens it, PHB p.149, CMB-131).
            if (SquareGridUtils.GetChebyshevDistance(caster.GridPosition, c.GridPosition) <= 1)
                return true;
        }
        return false;
    }

    private static int CountAdjacentEnemies(CharacterController caster, List<CharacterController> allCombatants)
    {
        if (caster == null || allCombatants == null) return 0;
        allCombatants = KnowledgeService.SeenOf(caster, allCombatants);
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

    /// <summary>The AI's one damage estimate (DND35.AI.Valuation.SpellValue.AverageDamage).</summary>
    private static float EstimateAverageDamage(SpellData spell, CharacterController caster)
        => DND35.AI.Valuation.SpellValue.AverageDamage(spell, caster);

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
