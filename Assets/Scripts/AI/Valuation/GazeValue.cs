using UnityEngine;

namespace DND35.AI.Valuation
{
    /// <summary>
    /// A gaze's value on the batch 14/15 expected-hit-point scale (batch 16 step 13, docs/designs/mm_specials_batch16.md
    /// DC3; AI choices, game direction the owner may overrule): the active gaze's value against a foe, and what one save
    /// against a gaze costs the creature itself. A failed save is worth the creature's current hit points times its chance
    /// to fail times the effect's weight (<see cref="EffectWeight"/>: DC2's table carried over to the gaze effects). Foes
    /// are read through TargetNumbers (the omniscience lint). Pure.
    /// </summary>
    public static class GazeValue
    {
        /// <summary>
        /// The weight of a gaze's failed-save effect (DC2's table, batch 16 step 11, extended at step 13): 1.0 for
        /// petrification, death and paralysis; 0.5 for confusion, stunning, fear, fascination and charm (a turn or more
        /// lost or turned against its side, like DC2's slow); 0.2 for a penalty (the chain devil's -2 on attack rolls; the
        /// cloaker's unnerve and the shaken of a scare's save, batch 16 step 18) and sickness. 0 for none.
        /// </summary>
        public static float EffectWeight(AuraAbilityDefinition gaze)
        {
            if (gaze == null)
                return 0f;
            switch (gaze.Effect)
            {
                case AuraEffectType.Petrified:
                case AuraEffectType.Death:
                case AuraEffectType.Paralyzed:
                    return 1f;
                case AuraEffectType.AttackPenalty:
                case AuraEffectType.AttackDamagePenalty:
                case AuraEffectType.Shaken:
                case AuraEffectType.Sickened:
                    return 0.2f;
                default:
                    return 0.5f;
            }
        }

        /// <summary>The chance to fail a save of DC <paramref name="dc"/> with <paramref name="saveBonus"/> (a natural 1 fails, a natural 20 succeeds); 0 with no bonus known.</summary>
        public static float FailChance(int? saveBonus, int dc)
            => saveBonus.HasValue ? 1f - Mathf.Clamp((21f + saveBonus.Value - dc) / 20f, 0.05f, 0.95f) : 0f;

        /// <summary><paramref name="subject"/>'s save bonus against <paramref name="gazer"/>'s gaze: charm person's +5 included for a gaze that works as it (PHB p.209; the spirit naga, batch 16 step 19).</summary>
        private static int? SaveBonus(AuraAbilityDefinition gaze, CharacterController subject, CharacterController gazer)
        {
            int? bonus = TargetNumbers.SaveBonusAgainst(subject, SaveTypeName(gaze));
            return gaze.Effect == AuraEffectType.CharmPerson ? bonus + TargetNumbers.CharmThreatBonus(subject, gazer) : bonus;
        }

        private static string SaveTypeName(AuraAbilityDefinition gaze) => gaze != null && gaze.IsWillSave ? "Will" : "Fortitude";

        /// <summary>
        /// Whether the effect of <paramref name="gazer"/>'s <paramref name="gaze"/> already holds <paramref name="subject"/>
        /// (a second dose adds nothing). A charm asks the rule's own test (AuraEffectRules.AlreadyHeldBy, as
        /// GazeRules.ResolveGazeSave does): only this gazer's charm stops the save, so a foe charmed by another creature
        /// keeps its value.
        /// </summary>
        private static bool AlreadyAffected(AuraAbilityDefinition gaze, CharacterController subject, CharacterController gazer)
        {
            if (gaze.Effect == AuraEffectType.CharmPerson)
                return TargetNumbers.HeldByAura(subject, gazer, gaze);
            CombatConditionType? condition = AuraEffectRules.ConditionFor(gaze.Effect);
            return condition.HasValue && TargetNumbers.Suffers(subject, condition.Value);
        }

        /// <summary>
        /// The active gaze's value against <paramref name="foe"/> (MM p.310): its current hit points times its chance to
        /// fail the save times <see cref="EffectWeight"/>, halved when it averts its eyes (50% to need no save), nothing
        /// when it does not meet the gaze (blind, eyes shut, out of range or sight, immune) or already suffers the effect.
        /// </summary>
        public static float ActiveValue(CharacterController self, CharacterController foe)
        {
            AuraAbilityDefinition gaze = GazeRules.GazeOf(self);
            if (gaze == null || !TargetNumbers.Alive(foe) || !TargetNumbers.MeetsGaze(foe, self) || AlreadyAffected(gaze, foe, self))
                return 0f;
            float looks = TargetNumbers.GazeStanceOf(foe) == GazeStance.Averted ? 1f - GazeRules.AllyAvertChancePercent / 100f : 1f;
            float fail = FailChance(SaveBonus(gaze, foe, self), gaze.SaveDC);
            return looks * TargetNumbers.CurrentHitPoints(foe) * fail * EffectWeight(gaze);
        }

        /// <summary>
        /// What the passive gaze of <paramref name="self"/> costs <paramref name="target"/>, friend or foe, at its next save, in
        /// expected hit points: its current hit points times its chance to fail times <see cref="EffectWeight"/>; nothing when it
        /// does not see, is immune or already suffers the effect. The choice to turn a gaze off reads it (AIService.TryChooseGazeSwitchForAI,
        /// batch 17 step 3); the chance to avert is the caller's.
        /// </summary>
        public static float PassiveValue(CharacterController self, CharacterController target)
        {
            AuraAbilityDefinition gaze = GazeRules.GazeOf(self);
            if (gaze == null || !TargetNumbers.Alive(target) || TargetNumbers.IgnoresGaze(target, self) || AlreadyAffected(gaze, target, self))
                return 0f;
            return TargetNumbers.CurrentHitPoints(target) * FailChance(SaveBonus(gaze, target, self), gaze.SaveDC) * EffectWeight(gaze);
        }

        /// <summary>
        /// What one save against <paramref name="gazer"/>'s gaze costs <paramref name="self"/> (DC3: its chance to fail
        /// times the effect's weight, against its own value, its current hit points): nothing when it is immune (its own
        /// kind, the shared immunities), cannot see, or is already charmed by it (no new save, batch 16 step 19).
        /// </summary>
        public static float SelfLossPerSave(CharacterController self, CharacterController gazer)
        {
            AuraAbilityDefinition gaze = GazeRules.GazeOf(gazer);
            if (gaze == null || self == null || self.Stats == null || GazeRules.IsSightless(self) || GazeRules.Immunity(self, gazer, gaze) != null
                || (gaze.Effect == AuraEffectType.CharmPerson && TargetNumbers.HeldByAura(self, gazer, gaze)))
                return 0f;
            float fail = FailChance(SaveBonus(gaze, self, gazer), gaze.SaveDC);
            return Mathf.Max(0, self.Stats.CurrentHP) * fail * EffectWeight(gaze);
        }
    }
}
