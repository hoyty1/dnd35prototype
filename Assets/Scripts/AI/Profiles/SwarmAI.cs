using System.Collections.Generic;
using UnityEngine;

namespace DND35.AI.Profiles
{
    /// <summary>
    /// Swarm AI: locks onto nearest enemy, occupies its space, and keeps pressuring until that target dies.
    /// </summary>
    [CreateAssetMenu(fileName = "Swarm AI", menuName = "DND35/AI/Profiles/Swarm")]
    public class SwarmAI : AIProfile
    {
        protected CharacterController CurrentTarget;

        public override void ApplyRuntimeDefaults()
        {
            base.ApplyRuntimeDefaults();

            ProfileName = "Swarm";
            Description = "Occupies the nearest enemy's space and stays on that target until it dies.";
            CombatStyle = CombatStyle.Melee;
            Aggression = 1f;
            PrioritizeWounded = false;
            PrioritizeIsolated = false;
            SwitchTargetsOften = false;

            if (Movement == null)
                Movement = new MovementPreferences();

            Movement.PreferredRangeSquares = 0;
            Movement.AvoidAoOs = false;
            Movement.SeekFlanking = false;
            Movement.MaintainDistance = false;
        }

        /// <summary>Runtime state only; the tuning is <see cref="ApplyRuntimeDefaults"/> (AI-017).</summary>
        protected virtual void OnEnable()
        {
            CurrentTarget = null;
        }

        public virtual CharacterController ResolveTarget(CharacterController swarm, List<CharacterController> candidateTargets)
        {
            if (swarm == null)
            {
                CurrentTarget = null;
                return null;
            }

            if (!IsValidCurrentTarget(CurrentTarget, candidateTargets))
                CurrentTarget = FindNearestTarget(swarm, candidateTargets);

            return CurrentTarget;
        }

        public bool IsOccupyingTargetSpace(CharacterController swarm, CharacterController target)
        {
            if (swarm == null || target == null)
                return false;

            DND35.AI.Knowledge.Sighting at = DND35.AI.Knowledge.KnownPlace.Of(swarm, target);
            return at.HasSquare && at.Square == swarm.GridPosition;
        }

        public override float ScoreTarget(CharacterController target, CharacterController self)
        {
            if (target == null || target.Stats == null || target.Stats.IsDead || self == null)
                return float.MinValue;

            int distance = DND35.AI.Knowledge.KnownPlace.AnchorDistance(self, target);
            return 100f - distance;
        }

        protected virtual bool IsValidCurrentTarget(CharacterController target, List<CharacterController> candidateTargets)
        {
            return target != null
                   && target.Stats != null
                   && !target.Stats.IsDead
                   && candidateTargets != null
                   && candidateTargets.Contains(target);
        }

        protected virtual CharacterController FindNearestTarget(CharacterController swarm, List<CharacterController> candidateTargets)
        {
            if (swarm == null || candidateTargets == null || candidateTargets.Count == 0)
                return null;

            CharacterController nearest = null;
            int minDistance = int.MaxValue;

            for (int i = 0; i < candidateTargets.Count; i++)
            {
                CharacterController candidate = candidateTargets[i];
                if (candidate == null || candidate == swarm || candidate.Stats == null || candidate.Stats.IsDead)
                    continue;

                // Where it last noticed one it does not see (batch 17 step 6b), unless it lies on it.
                int distance = SwarmRules.Covers(swarm, candidate)
                    ? VerticalGeometry.AnchorDistanceSquares(swarm, candidate)
                    : DND35.AI.Valuation.TargetNumbers.BelievedDistanceSquares(swarm, candidate);
                if (distance < minDistance)
                {
                    minDistance = distance;
                    nearest = candidate;
                }
            }

            return nearest;
        }
    }
}
