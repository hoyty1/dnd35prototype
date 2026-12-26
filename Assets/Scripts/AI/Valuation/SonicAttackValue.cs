using System.Collections.Generic;
using UnityEngine;

namespace DND35.AI.Valuation
{
    /// <summary>One way to use a sonic attack: the effect (a mode's label), the creature it is aimed at (null for a spread), a cone's aim (the one that is fired, ActionContext.Aim) and its value.</summary>
    public struct SonicAttackPlan
    {
        public AuraAbilityDefinition Mode;
        public string Variant;
        public CharacterController Aim;
        public AreaAim Cone;
        public float Value;
        public int Foes;
        public int Allies;
    }

    /// <summary>
    /// A sonic attack's value on the batch 14/15 expected-hit-point scale (batch 16 step 18, CRE-079; AI choices, game
    /// direction the owner may overrule): the krenshar's scare, the cloaker's moan and the shadow mastiff's bay, valued as
    /// a gaze's failed save is (<see cref="GazeValue"/>): each subject's current hit points times its chance to fail the
    /// save (1 with no save) times the effect's weight (<see cref="GazeValue.EffectWeight"/>), scaled by the effect's
    /// expected rounds against three (a round of -2 is worth a third of three), a partial effect on a save (the scare's
    /// shaken round) added the same way; foes count for it and every other subject (the moan and the bay spare no ally)
    /// against it. Subjects come from AuraTriggerRules.Subjects (area, scope, immunity) through TargetNumbers (the
    /// omniscience lint); a subject that already suffers the effect or a worse one adds nothing
    /// (<see cref="AlreadyAffected"/>), and the creature's charmer or controller counts against it, as an ally. Pure.
    /// </summary>
    public static class SonicAttackValue
    {
        /// <summary>The rounds an effect is weighed against: a full weight needs this many expected rounds.</summary>
        public const float FullWeightRounds = 3f;

        /// <summary>The expected rounds of <paramref name="mode"/>'s effect (the dice's mean plus the bonus, else the fixed rounds).</summary>
        public static float ExpectedRounds(AuraAbilityDefinition mode)
        {
            if (mode == null)
                return 0f;
            if (mode.DurationDice <= 0)
                return Mathf.Max(1, mode.DurationRounds);
            return Mathf.Max(1f, Mathf.Max(1, mode.DurationDiceCount) * (mode.DurationDice + 1) / 2f + mode.DurationBonus);
        }

        private static float DurationFactor(float rounds) => Mathf.Clamp01(rounds / FullWeightRounds);

        /// <summary>
        /// Whether <paramref name="effect"/> would add nothing to <paramref name="subject"/>: it already suffers the effect,
        /// or cannot act at all (paralyzed, helpless, petrified, stunned, asleep or cowering), or the effect takes no more
        /// from it than it has lost (panicked or nauseated, it makes no attack, so fear, nausea and penalties add nothing;
        /// frightened, so being shaken adds nothing). A hold still adds to a foe that only flees or is sick.
        /// </summary>
        private static bool AlreadyAffected(CharacterController observer, AuraEffectType effect, CharacterController subject)
        {
            if (TargetNumbers.Suffers(observer, subject, CombatConditionType.Paralyzed) || TargetNumbers.Suffers(observer, subject, CombatConditionType.Helpless)
                || TargetNumbers.Suffers(observer, subject, CombatConditionType.Petrified) || TargetNumbers.Suffers(observer, subject, CombatConditionType.Stunned)
                || TargetNumbers.Suffers(observer, subject, CombatConditionType.Asleep) || TargetNumbers.Suffers(observer, subject, CombatConditionType.Cowering))
                return true;
            bool noAttack = TargetNumbers.Suffers(observer, subject, CombatConditionType.Panicked) || TargetNumbers.Suffers(observer, subject, CombatConditionType.Nauseated);
            switch (effect)
            {
                case AuraEffectType.Shaken:
                    if (noAttack || TargetNumbers.Suffers(observer, subject, CombatConditionType.Frightened))
                        return true;
                    break;
                case AuraEffectType.Fear:
                case AuraEffectType.Frightened:
                case AuraEffectType.Panicked:
                case AuraEffectType.Nauseated:
                case AuraEffectType.AttackDamagePenalty:
                    if (noAttack)
                        return true;
                    break;
            }
            CombatConditionType? condition = AuraEffectRules.ConditionFor(effect);
            return condition.HasValue && TargetNumbers.Suffers(observer, subject, condition.Value);
        }

        /// <summary>The value of <paramref name="self"/>'s effect <paramref name="mode"/> aimed at <paramref name="aimTarget"/> (null for a spread) now.</summary>
        public static SonicAttackPlan Value(GameManager gm, CharacterController self, AuraAbilityDefinition mode, CharacterController aimTarget,
            IList<CharacterController> all)
        {
            var plan = new SonicAttackPlan { Mode = mode, Variant = mode != null ? mode.ModeLabel : null, Aim = aimTarget };
            if (mode == null || self == null)
                return plan;
            float weight = GazeValue.EffectWeight(mode) * DurationFactor(ExpectedRounds(mode));
            float partialWeight = 0f;
            if (mode.HasPartialEffect)
            {
                var partial = new AuraAbilityDefinition { Effect = mode.PartialEffect };
                partialWeight = GazeValue.EffectWeight(partial) * DurationFactor(Mathf.Max(1, mode.PartialRounds));
            }
            string saveName = mode.IsWillSave ? "Will" : "Fortitude";
            foreach (CharacterController subject in TargetNumbers.SonicAttackSubjects(self, self, mode, aimTarget, all, gm))
            {
                if (!TargetNumbers.Alive(self, subject))
                    continue;
                float fail = mode.NoSave ? 1f : GazeValue.FailChance(TargetNumbers.SaveBonusAgainst(self, subject, saveName), mode.SaveDC);
                float hp = TargetNumbers.CurrentHitPoints(self, subject);
                float v = AlreadyAffected(self, mode.Effect, subject) ? 0f : hp * fail * weight;
                if (mode.HasPartialEffect && !AlreadyAffected(self, mode.PartialEffect, subject))
                    v += hp * (1f - fail) * partialWeight;
                if (TeamUtility.IsEnemy(self, subject) && !CharmRules.RefusesToHarm(self, subject))
                {
                    plan.Value += v;
                    plan.Foes++;
                }
                else
                {
                    plan.Value -= v;
                    plan.Allies++;
                }
            }
            return plan;
        }

        /// <summary>
        /// The best use of <paramref name="self"/>'s sonic attack from where it stands: every effect (AuraTriggerRules.ModesOf),
        /// a spread once, a cone or a single-target effect at each creature it can be aimed at (AuraTriggerRules.AimRefusal);
        /// the first of equal values (the modes' order, then the creatures' order). Null when no use is worth more than 0.
        /// </summary>
        public static SonicAttackPlan? Best(GameManager gm, CharacterController self, IList<CharacterController> all)
        {
            SonicAttackPlan? best = null;
            foreach (AuraAbilityDefinition mode in AuraTriggerRules.ModesOf(AuraTriggerRules.ActionAuraOf(self)))
            {
                if (!AuraTriggerRules.NeedsTarget(mode))
                {
                    Consider(ref best, Value(gm, self, mode, null, all));
                    continue;
                }
                if (all == null)
                    continue;
                for (int i = 0; i < all.Count; i++)
                {
                    CharacterController aimTarget = all[i];
                    if (aimTarget == null || aimTarget == self || !TargetNumbers.Alive(self, aimTarget))
                        continue;
                    AreaAim cone = AuraTriggerRules.ConeAim(self, mode, aimTarget, gm);
                    if ((mode.Area == AuraArea.Cone && cone == null) || AuraTriggerRules.AimRefusal(self, mode, aimTarget, gm, cone) != null)
                        continue;
                    SonicAttackPlan plan = Value(gm, self, mode, aimTarget, all);
                    plan.Cone = cone;
                    Consider(ref best, plan);
                }
            }
            return best;
        }

        private static void Consider(ref SonicAttackPlan? best, SonicAttackPlan plan)
        {
            if (plan.Value > 0f && (!best.HasValue || plan.Value > best.Value.Value))
                best = plan;
        }
    }
}
