using System.Collections.Generic;
using System.Linq;
using DND35.AI.Knowledge;
using DND35.AI.Valuation;
using UnityEngine;

namespace DND35.AI.Profiles
{
    /// <summary>
    /// Base profile for spellcasters with school priorities and ally-aware AoE logic.
    /// </summary>
    [CreateAssetMenu(fileName = "Spellcaster AI", menuName = "DND35/AI/Profiles/Spellcaster")]
    public class SpellcasterAIProfile : AIProfile
    {
        [Header("Spellcaster")]
        public List<SpellSchoolPriority> SchoolPriorities = new List<SpellSchoolPriority>();

        public AOECastingPreferences AOECasting = new AOECastingPreferences();
        public SpellSelectionPreferences SpellSelection = new SpellSelectionPreferences();

        [Range(1, 12)]
        public int PreferredCastingDistanceSquares = 6;

        [Range(0f, 1f)]
        public float FleeHealthThreshold = 0.25f;

        /// <summary>A casting profile: without a usable ranged weapon its out-of-reach fallback is total defense (C1).</summary>
        public override bool IsCastingProfile => true;

        public override void ApplyRuntimeDefaults()
        {
            base.ApplyRuntimeDefaults();

            ProfileName = "Spellcaster";

            if (Movement == null)
                Movement = new MovementPreferences();

            Movement.AvoidAoOs = true;
            Movement.PreferredRangeSquares = PreferredCastingDistanceSquares;
            Movement.MaintainDistance = true;
            Movement.SeekFlanking = false;

            if (SchoolPriorities == null)
                SchoolPriorities = new List<SpellSchoolPriority>();
        }

        public float GetSchoolPriority(SpellSchool school)
        {
            if (SchoolPriorities == null || SchoolPriorities.Count == 0)
                return 1f;

            SpellSchoolPriority entry = SchoolPriorities.FirstOrDefault(p => p != null && p.School == school);
            return entry != null ? Mathf.Max(0f, entry.Priority) : 1f;
        }

        /// <summary>
        /// The profile's score of <paramref name="spell"/> in expected hit points (batch 15 step 12, AI-022): the
        /// strategist's terms (AISpellcastingStrategist.ScoreSpellComprehensive: the effect and its situational terms) plus
        /// the profile's own, each reported to <see cref="SpellScoreTerms"/>:
        /// <list type="bullet">
        /// <item>school: the profile's school preference, a bounded 0-12 term (AISpellcastingStrategist.SchoolTerm);</item>
        /// <item>single (+4 for a single-target spell, -5 for an area when the profile prefers single targets), buildup (+4
        /// for a buff above 65% of its hit points when it buffs before damage), counter (+2 for control or a debuff on an
        /// enemy caster), conserve (-1 or -4 for a 3rd-level or higher spell), utility (-5 for a Utility or Divination
        /// spell when it does not use them);</item>
        /// <item>casualties and area: an aimed area's expected ally casualties (-10 each) and its vetoes (-1000 for no safe
        /// aim or a beneficial area that reaches no ally; -6 for fewer foes than the profile's minimum). The foes and allies
        /// an area reaches are counted by the effect now, no longer +3 each here;</item>
        /// <item>active: -1000 for a buff or illusion still running on the caster.</item>
        /// </list>
        /// A preference never makes a worthless spell worth casting: the positive profile terms are added only when the
        /// rest of the score is above doing nothing (AISpellcastingStrategist.DoingNothingScore).
        /// </summary>
        public virtual float ScoreSpell(
            SpellData spell,
            CharacterController caster,
            CharacterController primaryTarget,
            List<CharacterController> allCombatants,
            GameManager gameManager)
        {
            if (spell == null)
                return float.MinValue;

            float score = 0f;
            bool trace = SpellScoreTerms.Current != null;
            // The positive preferences, added only when the rest of the score is worth casting (below): plain locals, no
            // allocation per call (batch 15 step 12 review).
            float buildup = 0f, schoolTerm = 0f, single = 0f, counter = 0f;
            string schoolReason = null;

            // ── Buff-already-active check ──
            if ((spell.EffectType == SpellEffectType.Buff || spell.EffectType == SpellEffectType.Illusion)
                && caster != null && caster.Stats != null)
            {
                StatusEffectManager statusMgr = caster.StatusEffectManager;
                if (statusMgr != null && statusMgr.HasEffect(spell.SpellId))
                {
                    int remaining = statusMgr.GetRemainingRounds(spell.SpellId);
                    if (remaining > 1 || remaining == -1)
                        return SpellScoreTerms.Note("active", -1000f, "already running (" + remaining + " rounds)");
                }

                if (SpellSelection.BuffBeforeDamage)
                {
                    float hpPct = caster.Stats.TotalMaxHP > 0 ? (float)caster.Stats.CurrentHP / caster.Stats.TotalMaxHP : 1f;
                    if (hpPct > 0.65f)
                        buildup = 4f;
                }
            }

            // ── School preference (profile-driven, bounded; AI-022) ──
            SpellSchool school = SpellSchoolUtils.Parse(spell.School);
            float priority = GetSchoolPriority(school);
            schoolTerm = AISpellcastingStrategist.SchoolTerm(priority);
            if (trace)
                schoolReason = school + " priority " + priority.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "/10";

            // ── AoE evaluation (profile-driven) ──
            bool isAoe = spell.TargetType == SpellTargetType.Area || spell.AoEShapeType != AoEShape.None;

            if (isAoe)
            {
                if (AOECasting.PreferSingleTarget)
                    score += SpellScoreTerms.Note("single", -5f, "prefers single targets");

                // The best aim the caster has (AreaAimSearch, batch 11 step 25): the spell is scored on that placement.
                SpellAOEEvaluation aoeEval = EvaluateAOECast(spell, caster, primaryTarget, allCombatants, gameManager);
                AreaAimPolarity polarity = AreaAimSearch.PolarityOf(spell);
                if (polarity == AreaAimPolarity.Beneficial || polarity == AreaAimPolarity.Mixed)
                {
                    if (aoeEval.Placement == null)
                        score += SpellScoreTerms.Note("area", -1000f, "no aim reaches an ally");
                }
                else if (polarity == AreaAimPolarity.Zone)
                {
                    // A light or darkness zone (batch 16 step 8b): cast only where it is worth something (ConcealmentValue).
                    if (aoeEval.Placement == null)
                        score += SpellScoreTerms.Note("area", -1000f, "no aim changes concealment for the better");
                }
                else
                {
                    score += SpellScoreTerms.Note("casualties", -aoeEval.EffectiveAllyCasualties * 10f, "expected ally casualties");

                    if (aoeEval.EnemiesHit < AOECasting.MinimumEnemiesInAOE)
                        score += SpellScoreTerms.Note("area", -6f, aoeEval.EnemiesHit + " foes, below " + AOECasting.MinimumEnemiesInAOE);

                    if (!aoeEval.IsSafe)
                        score += SpellScoreTerms.Note("area", -1000f, "no safe aim");
                }
            }
            else
            {
                if (AOECasting.PreferSingleTarget)
                    single = 4f;
            }

            // ── Profile-driven preferences ──
            // A spell-like ability spends a use, not a slot (MM p.315): no slot to conserve, so no term (batch 16 step 16
            // review; its resource term says why, AISpellcastingStrategist.GetResourceManagementScore). The level is the
            // casting class's (R5) through SpellValue.CastingLevel, which reads a spell-like clone's MM p.315 level.
            if (SpellSelection.ConserveHighLevelSpells && !AiSpellLikeCandidates.IsSpellLikeCandidate(spell)
                && DND35.AI.Valuation.SpellValue.CastingLevel(caster, spell) >= 3) // R5
            {
                int casterLevel = caster != null && caster.Stats != null ? caster.Stats.Level : 1;
                bool targetIsHighThreat = primaryTarget != null && primaryTarget.Stats != null
                    && (IsWizardOrCleric(caster, primaryTarget) || TargetNumbers.LevelOf(caster, primaryTarget) >= casterLevel);
                score += SpellScoreTerms.Note("conserve", targetIsHighThreat ? -1f : -4f, "conserves 3rd-level and higher spells");
            }

            if (SpellSelection.CounterEnemySpells && primaryTarget != null && primaryTarget.Stats != null
                && IsWizardOrCleric(caster, primaryTarget)
                && (spell.EffectType == SpellEffectType.Debuff || spell.EffectType == SpellEffectType.Control))
            {
                counter = 2f;
            }

            if (!SpellSelection.UseUtilitySpells &&
                (spell.EffectType == SpellEffectType.Utility || spell.EffectType == SpellEffectType.Divination))
                score += SpellScoreTerms.Note("utility", -5f, "does not use utility spells");

            // ── Comprehensive AI Strategist scoring (the effect and its situational terms) ──
            score += AISpellcastingStrategist.ScoreSpellComprehensive(
                spell, caster, primaryTarget, allCombatants, gameManager, this);

            // A preference only between spells worth casting (batch 15 step 12, AI-069).
            if (score > AISpellcastingStrategist.DoingNothingScore)
            {
                score += SpellScoreTerms.Note("buildup", buildup, "buffs before damage while healthy");
                score += SpellScoreTerms.Note("school", schoolTerm, schoolReason);
                score += SpellScoreTerms.Note("single", single, "prefers single targets");
                score += SpellScoreTerms.Note("counter", counter, "control on an enemy caster");
            }

            return score;
        }

        /// <summary>As far as <paramref name="observer"/> knows (batch 17 step 20).</summary>
        protected static bool IsWizardOrCleric(CharacterController observer, CharacterController c)
            => TargetNumbers.KnownAs(observer, c, "Wizard") || TargetNumbers.KnownAs(observer, c, "Cleric");

        /// <summary>
        /// How the best area cast of <paramref name="spell"/> would land (batch 11 step 25): the best of the aims the caster
        /// has (AreaAimSearch.Search: the step 24 geometry and line of effect, the same tests the PC cursor and the cast core
        /// make, so the aim evaluated is one the cast core lets through), wherever the enemies stand, not only at
        /// <paramref name="primaryTarget"/>. A harmful spell's aim must reach an enemy it affects, a beneficial one's an ally
        /// it helps, Prayer's an ally or a foe not already under it. The best is a safe aim first (AOECasting: the allies' expected casualties within
        /// MaxAcceptableAllyCasualties when AvoidHittingAllies), then the search's score (the enemies affected less twice the
        /// allies affected), then fewer allies harmed, then the first found. A creature counts when any square of its space
        /// is in the area (AoESystem.IsCreatureInCells) and the spell's filter takes it in. No aim: unsafe, nothing hit.
        /// </summary>
        public virtual SpellAOEEvaluation EvaluateAOECast(
            SpellData spell,
            CharacterController caster,
            CharacterController primaryTarget,
            List<CharacterController> allCombatants,
            GameManager gameManager)
        {
            if (spell == null || caster == null || gameManager == null || gameManager.Grid == null)
                return new SpellAOEEvaluation(false, 0, 0, 999f);

            AreaAimPolarity polarity = AreaAimSearch.PolarityOf(spell);
            AreaPlacement best = null;
            bool bestSafe = false;
            float bestCasualties = 999f;
            var known = new KnownSpaces(caster);
            foreach (AreaPlacement aim in AreaAimSearch.Search(spell, caster, allCombatants, gameManager.Grid))
            {
                if (polarity == AreaAimPolarity.Harmful && aim.EnemiesHit == 0)
                    continue;
                if (polarity == AreaAimPolarity.Beneficial && aim.AlliesBenefited == 0)
                    continue;
                if (polarity == AreaAimPolarity.Mixed && aim.AlliesBenefited + aim.EnemiesHit == 0)
                    continue;
                if (polarity == AreaAimPolarity.Zone && aim.Score <= 0f)
                    continue;
                float casualties = GetPlacementCasualties(spell, caster, aim, allCombatants, known);
                bool safe = IsSafeCasualties(casualties);
                if (best == null || (safe && !bestSafe) || (safe == bestSafe && AreaAimSearch.IsBetter(aim, best)))
                {
                    best = aim;
                    bestSafe = safe;
                    bestCasualties = casualties;
                }
            }

            if (best == null)
                return new SpellAOEEvaluation(false, 0, 0, 999f);
            return new SpellAOEEvaluation(bestSafe, best.EnemiesHit, best.AlliesHit, bestCasualties, best.AlliesBenefited, best);
        }

        /// <summary>
        /// The aim this profile casts <paramref name="spell"/> at (batch 11 step 25): the best worthwhile aim
        /// (AreaAimSearch.FindBest) that is safe for its allies by this profile's AOECasting; null when there is none, and
        /// then the AI drops the spell (no fallback).
        /// </summary>
        public AreaPlacement FindAreaPlacement(SpellData spell, CharacterController caster, List<CharacterController> allCombatants, GameManager gameManager)
        {
            if (spell == null || caster == null || gameManager == null)
                return null;
            var known = new KnownSpaces(caster);
            var options = new AreaAimOptions
            {
                Accept = aim => IsSafeCasualties(GetPlacementCasualties(spell, caster, aim, allCombatants, known))
            };
            return AreaAimSearch.FindBest(spell, caster, allCombatants, gameManager.Grid, options);
        }

        private bool IsSafeCasualties(float casualties)
            => !AOECasting.AvoidHittingAllies || casualties <= AOECasting.MaxAcceptableAllyCasualties;

        /// <summary>
        /// The allies' expected casualties from <paramref name="aim"/> (GetAllyCasualtyWeight per ally the spell's filter
        /// takes in, where the caster has it), for a harmful spell when the profile avoids hitting allies; 0 otherwise. Faerie Fire harms no one: what
        /// an outlined ally loses is already a cost in its value (ConcealmentValue.OutlineValue; batch 16 step 8b), so it
        /// has no casualties.
        /// </summary>
        private float GetPlacementCasualties(SpellData spell, CharacterController caster, AreaPlacement aim, List<CharacterController> allCombatants, KnownSpaces known)
        {
            if (aim == null || allCombatants == null || !AOECasting.AvoidHittingAllies
                || AreaAimSearch.PolarityOf(spell) != AreaAimPolarity.Harmful
                || DND35.AI.Valuation.ConcealmentValue.ValuesOutline(spell))
                return 0f;
            int estimatedDamage = EstimateAverageDamage(spell, caster);
            DamageType damageType = DamageTextUtils.ParseSingleDamageType(spell.DamageType);
            AoETargetFilter filter = AreaAimSearch.IsGrease(spell) ? AoETargetFilter.All : spell.AoEFilter;
            float casualties = 0f;
            for (int i = 0; i < allCombatants.Count; i++)
            {
                CharacterController c = allCombatants[i];
                if (c == null || c.Stats == null || c.Stats.IsDead)
                    continue;
                if (c != caster && !TeamUtility.IsAlly(caster, c))
                    continue;
                if (!known.InArea(aim.Cells, aim.Volume, c) || !AoESystem.IncludedByFilter(caster, c, filter))
                    continue;
                if (!AreaAimSearch.WouldAffect(spell, c, caster))
                    continue;
                casualties += GetAllyCasualtyWeight(c, damageType, estimatedDamage);
            }
            return casualties;
        }

        private float GetAllyCasualtyWeight(CharacterController ally, DamageType damageType, int estimatedDamage)
        {
            if (ally == null || ally.Stats == null)
                return 0f;

            bool immune = ally.Stats.DamageImmunities != null && ally.Stats.DamageImmunities.Contains(damageType);
            if (immune && AOECasting.IgnoreImmuneAllies)
                return 0f;

            bool resistant = false;
            if (AOECasting.ConsiderAllyResistances && ally.Stats.DamageResistances != null)
            {
                resistant = ally.Stats.DamageResistances.Any(r => r != null && r.Type == damageType && r.Amount > 0);
            }

            float damageMultiplier = resistant ? 0.5f : 1f;
            float effectiveDamage = estimatedDamage * damageMultiplier;
            float hpPct = ally.Stats.TotalMaxHP > 0 ? effectiveDamage / ally.Stats.TotalMaxHP : 1f;

            if (hpPct <= AOECasting.AcceptableAllyDamagePercent)
                return 0f;

            if (resistant && AOECasting.ResistantAlliesCountHalf)
                return 0.5f;

            return 1f;
        }

        /// <summary>
        /// Average damage at the caster's caster level (SpellDiceRules, SPL-005); a custom resolver's dice where the spell's
        /// data dice are a placeholder (CustomSpellDice.TryDamageEstimate, as AISpellcastingStrategist's estimate; batch 11
        /// step 28 review: Fireball's 1d6 per level, read as 1d6 before).
        /// </summary>
        private static int EstimateAverageDamage(SpellData spell, CharacterController caster)
            => Mathf.FloorToInt(DND35.AI.Valuation.SpellValue.AverageDamage(spell, caster));

        public override float ScoreTarget(CharacterController target, CharacterController self)
        {
            float score = base.ScoreTarget(target, self);
            if (target == null || target.Stats == null)
                return score;

            if (Valuation.TargetNumbers.KnownAs(self, target, "Wizard") || Valuation.TargetNumbers.KnownAs(self, target, "Cleric"))
                score += 4f;

            return score;
        }

        public override bool ShouldUseCoupDeGrace(CharacterController self)
        {
            // Spellcasters typically prefer casting/control over spending a full-round execution action.
            return false;
        }

        public override float GetRangedAoORiskToleranceMultiplier()
        {
            // Spellcasters are generally more conservative about provoking while threatened.
            return 0.75f;
        }
    }
}
