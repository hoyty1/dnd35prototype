using System.Collections.Generic;
using UnityEngine;

namespace DND35.AI.Profiles
{
    /// <summary>
    /// Tactical dragon AI profile with breath weapon optimization and intelligent
    /// priority targeting. Suitable for dragons, hell hounds, and other creatures
    /// with breath weapons and/or innate spellcasting.
    ///
    /// Priority order:
    /// 1. Cast buff spells (if not in melee range)
    /// 2. Cast attack spells (if not in melee range)
    /// 3. Avoid attacks of opportunity
    /// 4. Prioritize healers/mages (unless a closer target exists)
    /// 5. Use breath weapon when available to hit the most targets
    /// 6. Full melee attack as last resort
    /// </summary>
    [CreateAssetMenu(fileName = "Dragon AI", menuName = "DND35/AI/Profiles/Dragon")]
    public class DragonAIProfile : AIProfile
    {
        // ── Targeting ──────────────────────────────────────────────────
        [Header("Dragon Targeting")]
        [Tooltip("Extra score for caster/healer targets (Class: Wizard, Cleric, Sorcerer, Druid).")]
        [Range(0f, 10f)] public float CasterTargetBonus = 5f;

        [Tooltip("Per-square distance penalty — closer targets are weighted higher.")]
        [Range(0f, 4f)] public float DistanceWeight = 1.2f;

        [Tooltip("Bonus for wounded targets (HP < 50%).")]
        [Range(0f, 6f)] public float WoundedTargetBonus = 2f;

        // ── Breath Weapon ──────────────────────────────────────────────
        [Header("Breath Weapon")]
        [Tooltip("Minimum enemies the breath weapon must hit to be worth using (when alternative melee exists).")]
        [Range(1, 6)] public int MinEnemiesForBreath = 1;

        [Tooltip("Strongly prefer breath weapon when it can hit this many or more enemies.")]
        [Range(2, 8)] public int PreferBreathThreshold = 2;

        [Tooltip("Maximum acceptable allies hit by breath weapon (0 = never hit allies).")]
        [Range(0, 4)] public int MaxAcceptableAllyHits = 0;

        // ── Spellcasting ───────────────────────────────────────────────
        [Header("Spellcasting")]
        [Tooltip("Maximum melee-adjacent enemies before the dragon gives up on casting and just fights.")]
        [Range(0, 4)] public int MaxMeleeEnemiesBeforeCasting = 2;

        // ── Internal ───────────────────────────────────────────────────
        /// <summary>
        /// When set by the AI turn logic, indicates the dragon wants to use its
        /// breath weapon this turn (and has already selected the best aim target).
        /// Reset each turn by AIService.
        /// </summary>
        [System.NonSerialized] public bool WantsToUseBreathWeapon;
        [System.NonSerialized] public CharacterController BreathWeaponAimTarget;
        [System.NonSerialized] public int BreathWeaponExpectedHits;
        [System.NonSerialized] public bool WantsToUseSecondaryBreath;

        public override void ApplyRuntimeDefaults()
        {
            base.ApplyRuntimeDefaults();

            ProfileName = "Dragon";
            Description = "Tactical dragon AI: breath weapon optimization, spell priority, caster targeting.";

            CombatStyle = CombatStyle.Mixed;
            Aggression = 0.8f;
            PrioritizeWounded = true;
            PrioritizeIsolated = false;
            SwitchTargetsOften = false;

            if (Movement == null)
                Movement = new MovementPreferences();

            // Dragons are intelligent — they avoid provoking AoOs.
            Movement.AvoidAoOs = true;
            Movement.PreferredRangeSquares = 2; // Prefer slight distance to maximize breath weapon use
            Movement.MaintainDistance = false;   // Will close to melee when needed
            Movement.SeekFlanking = false;
            Movement.UseCover = false;

            if (Maneuvers == null)
                Maneuvers = new ManeuverPreferences();

            Maneuvers.AttemptTrip = false;
            Maneuvers.AttemptDisarm = false;
            Maneuvers.AttemptSunder = false;
            Maneuvers.AttemptBullRush = false;
            Maneuvers.AttemptOverrun = false;
            Maneuvers.UsePowerAttack = true; // Dragons have high Str, power attack is efficient.
        }

        // ── Target Scoring ─────────────────────────────────────────────

        public override float ScoreTarget(CharacterController target, CharacterController self)
        {
            float score = base.ScoreTarget(target, self);
            if (score == float.MinValue || self == null || target == null || target.Stats == null)
                return score;

            // Distance: prefer closer targets
            int distance = SquareGridUtils.GetDistance(self.GridPosition, target.GridPosition);
            float distanceBonus = Mathf.Max(0, 10 - distance) * DistanceWeight;
            score += distanceBonus;

            // Prioritize casters/healers (unless they're really far away)
            if (IsCasterOrHealer(target))
            {
                // Full bonus up to 6 squares away, reduced beyond that
                float rangeFactor = distance <= 6 ? 1f : Mathf.Max(0f, 1f - (distance - 6) * 0.15f);
                score += CasterTargetBonus * rangeFactor;
            }

            // Wounded bonus
            float hpPct = target.Stats.TotalMaxHP > 0
                ? (float)target.Stats.CurrentHP / target.Stats.TotalMaxHP
                : 1f;
            if (hpPct < 0.5f)
                score += WoundedTargetBonus;

            return score;
        }

        // ── Breath Weapon Evaluation ───────────────────────────────────

        /// <summary>
        /// Evaluates breath weapon usage. Returns true if the dragon should use its
        /// breath weapon this turn, and sets <see cref="BreathWeaponAimTarget"/> to
        /// the best direction anchor: the aim <see cref="FindBestStandStillBreath"/> finds from where it stands.
        /// </summary>
        public bool EvaluateBreathWeapon(
            CharacterController self,
            List<CharacterController> allCombatants,
            GameManager gameManager)
        {
            WantsToUseBreathWeapon = false;
            BreathWeaponAimTarget = null;
            BreathWeaponExpectedHits = 0;

            BreathPositionCandidate? best = FindBestStandStillBreath(self, allCombatants, gameManager);
            if (!best.HasValue)
                return false;

            WantsToUseBreathWeapon = true;
            BreathWeaponAimTarget = best.Value.AimTarget;
            BreathWeaponExpectedHits = best.Value.EnemyHits;

            Debug.Log($"[AI][Dragon] {self.Stats.CharacterName} plans breath weapon aimed at {best.Value.AimTarget.Stats.CharacterName} " +
                      $"(expected hits: {best.Value.EnemyHits} enemies, {best.Value.AllyHits} allies)");

            return true;
        }

        /// <summary>
        /// The breath section's stand-still search: the best aim of <paramref name="self"/>'s breath from the square it
        /// stands on (most foes in the area, then fewest allies, the first such foe on a tie; no configuration with more
        /// than <see cref="MaxAcceptableAllyHits"/> allies; at least <see cref="MinEnemiesForBreath"/> foes), as a candidate
        /// with <c>RequiresMove</c> false. <see cref="EvaluateBreathWeapon"/> fires this aim, and the dragon turn values it
        /// when the best plan needs a move the dragon cannot make before it breathes (AI-102). Null when no aim qualifies.
        /// Pure: it sets no field.
        /// </summary>
        public BreathPositionCandidate? FindBestStandStillBreath(
            CharacterController self,
            List<CharacterController> allCombatants,
            GameManager gameManager)
        {
            if (self == null || !self.HasBreathWeapon || !self.IsBreathWeaponReady || allCombatants == null || gameManager == null)
                return null;

            BreathWeaponDefinition bw = self.GetBreathWeaponDefinition();
            if (bw == null)
                return null;

            int rangeSquares = Mathf.Max(1, bw.RangeFeet / 5);

            // Gather enemy targets
            var enemies = new List<CharacterController>();
            var allies = new List<CharacterController>();
            for (int i = 0; i < allCombatants.Count; i++)
            {
                CharacterController c = allCombatants[i];
                if (c == null || c.Stats == null || c.Stats.IsDead || c == self)
                    continue;

                if (gameManager.IsEnemyTeamForAI(self, c))
                    enemies.Add(c);
                else
                    allies.Add(c);
            }

            if (enemies.Count == 0)
                return null;

            // For each enemy, simulate aiming the breath weapon at them and count hits.
            CharacterController bestTarget = null;
            int bestEnemyHits = 0;
            int bestAllyHits = int.MaxValue;

            for (int e = 0; e < enemies.Count; e++)
            {
                CharacterController aimTarget = enemies[e];
                AreaAim cells = GetBreathCells(self, aimTarget, bw, rangeSquares, gameManager);
                if (cells == null || cells.Cells.Count == 0)
                    continue;

                int enemyHits = 0;
                int allyHits = 0;

                for (int i = 0; i < enemies.Count; i++)
                {
                    if (AoESystem.IsCreatureInArea(cells, enemies[i]))
                        enemyHits++;
                }

                for (int i = 0; i < allies.Count; i++)
                {
                    if (AoESystem.IsCreatureInArea(cells, allies[i]))
                        allyHits++;
                }

                // Skip configurations that hit too many allies
                if (allyHits > MaxAcceptableAllyHits)
                    continue;

                // Pick best: most enemies, fewest allies, then closest aim target
                bool isBetter = enemyHits > bestEnemyHits
                    || (enemyHits == bestEnemyHits && allyHits < bestAllyHits);

                if (isBetter)
                {
                    bestTarget = aimTarget;
                    bestEnemyHits = enemyHits;
                    bestAllyHits = allyHits;
                }
            }

            if (bestTarget == null || bestEnemyHits < MinEnemiesForBreath)
                return null;

            return new BreathPositionCandidate
            {
                Position = self.GridPosition,
                AimTarget = bestTarget,
                EnemyHits = bestEnemyHits,
                AllyHits = bestAllyHits,
                RequiresMove = false
            };
        }

        // ── Secondary Breath Weapon Evaluation (Metallic Dragons) ─────

        /// <summary>
        /// Evaluates whether the dragon should use its secondary breath weapon
        /// (paralysis gas, sleep gas, etc.) instead of its primary. Returns true
        /// if the secondary breath is available and tactically preferable.
        /// Both breaths share one 1d4-round recharge (MM p.69, CRE-073), so on a
        /// ready turn this only chooses between primary and secondary; the old
        /// "primary on cooldown" case cannot occur. Still uncalled: the gas is breath mode 1 since
        /// batch 16 step 10 (CharacterController.GetBreathMode); the AI picks a mode from step 11 (AI-008).
        /// </summary>
        public bool EvaluateSecondaryBreathWeapon(
            CharacterController self,
            List<CharacterController> allCombatants,
            GameManager gameManager)
        {
            WantsToUseSecondaryBreath = false;

            if (self == null || self.BreathModeCount < 2 || !self.IsBreathWeaponReady)
                return false;

            // The breaths share one recharge (MM p.69), so primaryAvailable is true whenever the secondary is
            // ready; the choice is by tactics: CC beats raw damage against groups of 3+ enemies.
            bool primaryAvailable = self.HasBreathWeapon && self.IsBreathWeaponReady;
            int enemyCount = 0;
            for (int i = 0; i < allCombatants.Count; i++)
            {
                var c = allCombatants[i];
                if (c != null && c.Stats != null && !c.Stats.IsDead && c != self
                    && gameManager.IsEnemyTeamForAI(self, c))
                    enemyCount++;
            }

            // Use secondary against 3+ enemies (CC value)
            if (primaryAvailable && enemyCount < 3)
                return false;

            WantsToUseSecondaryBreath = true;
            Debug.Log($"[AI][Dragon] {self.Stats.CharacterName} wants to use secondary breath weapon " +
                      $"(primary ready={primaryAvailable}, enemies={enemyCount})");
            return true;
        }

        /// <summary>
        /// Returns true if the dragon is in melee with too many enemies to safely cast spells.
        /// </summary>
        public bool IsTooCloseForCasting(CharacterController self, List<CharacterController> allCombatants, GameManager gameManager)
        {
            if (self == null || allCombatants == null || gameManager == null)
                return true;

            int meleeEnemies = 0;
            for (int i = 0; i < allCombatants.Count; i++)
            {
                CharacterController c = allCombatants[i];
                if (c == null || c.Stats == null || c.Stats.IsDead || c == self)
                    continue;

                if (!gameManager.IsEnemyTeamForAI(self, c))
                    continue;

                int dist = SquareGridUtils.GetDistance(self.GridPosition, c.GridPosition);
                if (dist <= 1) // Adjacent = melee range
                    meleeEnemies++;
            }

            return meleeEnemies > MaxMeleeEnemiesBeforeCasting;
        }

        // ── Overrides ──────────────────────────────────────────────────

        public override bool ShouldIgnoreAoO(CharacterController self)
        {
            // Dragons are smart — never ignore AoO risk.
            return false;
        }

        public override bool ShouldSwitchTargetsMidFullAttack(CharacterController self)
        {
            // Intelligent creatures switch to better targets mid-full-attack.
            return true;
        }

        public override bool ShouldTakeFiveFootStepToContinueFullAttack(CharacterController self)
        {
            return true;
        }

        public override bool ShouldUseCoupDeGrace(CharacterController self)
        {
            // Dragons are too tactical to waste a full-round on a helpless foe
            // when active threats remain.
            return false;
        }

        public override bool ShouldPreferCharge(CharacterController self, CharacterController target, int distanceSquares, bool preferAggression)
        {
            // Only charge if the dragon has no breath weapon ready and target is at moderate range.
            if (self != null && self.HasBreathWeapon && self.IsBreathWeaponReady)
                return false; // Prefer breath weapon over charge

            return distanceSquares >= 3 && distanceSquares <= 8;
        }

        public override float GetRangedAoORiskToleranceMultiplier()
        {
            // Dragons are tough but smart — moderate risk tolerance for ranged/breath.
            return 0.85f;
        }

        // ── Tactical Breath Weapon Positioning ─────────────────────────

        /// <summary>Result of evaluating a candidate position for breath weapon usage.</summary>
        public struct BreathPositionCandidate
        {
            public Vector2Int Position;
            public CharacterController AimTarget;
            public int EnemyHits;
            public int AllyHits;
            public bool RequiresMove; // true if position != current position
        }

        /// <summary>
        /// Finds the best position within the dragon's movement range to maximize
        /// breath weapon effectiveness. Evaluates the current position plus all
        /// reachable cells, scoring each by enemy hits and ally avoidance.
        /// </summary>
        /// <returns>Best candidate, or null if no valid breath position exists.</returns>
        public BreathPositionCandidate? FindBestBreathPosition(
            CharacterController self,
            List<CharacterController> allCombatants,
            GameManager gameManager)
        {
            if (self == null || !self.HasBreathWeapon || !self.IsBreathWeaponReady)
                return null;

            BreathWeaponDefinition bw = self.GetBreathWeaponDefinition();
            if (bw == null)
                return null;

            int rangeSquares = Mathf.Max(1, bw.RangeFeet / 5);

            // Gather enemies and allies
            var enemies = new List<CharacterController>();
            var allies = new List<CharacterController>();
            for (int i = 0; i < allCombatants.Count; i++)
            {
                CharacterController c = allCombatants[i];
                if (c == null || c.Stats == null || c.Stats.IsDead || c == self)
                    continue;

                if (gameManager.IsEnemyTeamForAI(self, c))
                    enemies.Add(c);
                else
                    allies.Add(c);
            }

            if (enemies.Count == 0)
                return null;

            // Build list of candidate positions: current + all reachable cells
            var candidatePositions = new List<Vector2Int>();
            candidatePositions.Add(self.GridPosition); // Always evaluate current position first

            int moveRange = gameManager.GetCurrentMoveRangeSquares(self);
            if (moveRange > 0 && gameManager.Grid != null)
            {
                List<SquareCell> moveCells = gameManager.Grid.GetCellsInRange(self.GridPosition, moveRange);
                int moverSize = self.GetVisualSquaresOccupied();

                for (int i = 0; i < moveCells.Count; i++)
                {
                    SquareCell cell = moveCells[i];
                    if (cell == null || cell.Coords == self.GridPosition)
                        continue;

                    if (!gameManager.Grid.CanPlaceCreature(cell.Coords, moverSize, self))
                        continue;

                    candidatePositions.Add(cell.Coords);
                }
            }

            Debug.Log($"🐉 [AI][DragonBreath] {self.Stats.CharacterName} evaluating {candidatePositions.Count} positions " +
                      $"for {bw.Shape} breath (range={bw.RangeFeet}ft/{rangeSquares}sq, enemies={enemies.Count})");

            BreathPositionCandidate? bestCandidate = null;
            int bestEnemyHits = 0;
            int bestAllyHits = int.MaxValue;
            int candidatesEvaluated = 0;
            int candidatesWithHits = 0;

            for (int p = 0; p < candidatePositions.Count; p++)
            {
                Vector2Int candidatePos = candidatePositions[p];
                bool requiresMove = (candidatePos != self.GridPosition);

                // If this position requires movement, verify a path exists
                if (requiresMove)
                {
                    AoOPathResult pathResult = gameManager.FindPath(self, candidatePos, avoidThreats: false, maxRangeOverride: moveRange);
                    if (pathResult == null || pathResult.Path == null || pathResult.Path.Count == 0)
                        continue;
                }

                candidatesEvaluated++;

                // For each enemy, simulate aiming breath weapon from this position
                for (int e = 0; e < enemies.Count; e++)
                {
                    CharacterController aimTarget = enemies[e];
                    AreaAim cells = GetBreathCellsFromPosition(
                        self, candidatePos, aimTarget, bw, rangeSquares, gameManager);

                    if (cells == null || cells.Cells.Count == 0)
                        continue;

                    int enemyHits = 0;
                    int allyHits = 0;

                    for (int i = 0; i < enemies.Count; i++)
                    {
                        if (AoESystem.IsCreatureInArea(cells, enemies[i]))
                            enemyHits++;
                    }

                    for (int i = 0; i < allies.Count; i++)
                    {
                        if (AoESystem.IsCreatureInArea(cells, allies[i]))
                            allyHits++;
                    }

                    // Skip configurations that hit too many allies
                    if (allyHits > MaxAcceptableAllyHits)
                        continue;

                    if (enemyHits > 0)
                        candidatesWithHits++;

                    // Scoring: prioritize enemy hits, then fewer ally hits, then prefer no-move
                    bool isBetter = enemyHits > bestEnemyHits
                        || (enemyHits == bestEnemyHits && allyHits < bestAllyHits)
                        || (enemyHits == bestEnemyHits && allyHits == bestAllyHits && !requiresMove);

                    if (isBetter && enemyHits >= MinEnemiesForBreath)
                    {
                        bestCandidate = new BreathPositionCandidate
                        {
                            Position = candidatePos,
                            AimTarget = aimTarget,
                            EnemyHits = enemyHits,
                            AllyHits = allyHits,
                            RequiresMove = requiresMove
                        };
                        bestEnemyHits = enemyHits;
                        bestAllyHits = allyHits;
                    }
                }
            }

            if (bestCandidate.HasValue)
            {
                var bc = bestCandidate.Value;
                Debug.Log($"🐉 [AI][DragonBreath] {self.Stats.CharacterName} BEST position: {bc.Position} " +
                          $"(hits={bc.EnemyHits} enemies, {bc.AllyHits} allies, " +
                          $"move={bc.RequiresMove}, aim={bc.AimTarget.Stats.CharacterName}) " +
                          $"[evaluated {candidatesEvaluated} positions, {candidatesWithHits} had hits]");
            }
            else
            {
                Debug.Log($"🐉 [AI][DragonBreath] {self.Stats.CharacterName} found no viable breath position " +
                          $"(evaluated {candidatesEvaluated}, {candidatesWithHits} had hits, " +
                          $"minEnemies={MinEnemiesForBreath})");
            }

            return bestCandidate;
        }

        /// <summary>
        /// The expected damage of <paramref name="self"/>'s breath fired from <paramref name="position"/> at
        /// <paramref name="aimTarget"/> (batch 15 step 14, AI-037: the dragon's comparison of its spell, breath and full
        /// attack in expected hit points): over the foes in its area (the aim <see cref="FindBestBreathPosition"/> scored),
        /// each foe's share is the breath's average damage (MM p.69: the dice by age) less its energy resistance (0 when
        /// immune), times the chance it fails its save (on the breath's own save, MM p.69) plus half the chance it succeeds (a
        /// damaging breath allows a save for half, MM p.69; nothing on a success when the breath's save negates it), with
        /// Evasion and Improved Evasion against a Reflex-half breath as the resolution applies them. A breath that deals no damage (a
        /// petrifying or sleeping gas) is worth the hit points of the foes it would take out, times their chance to fail.
        /// The foes' numbers are read through TargetNumbers. An estimate for choosing, never a rule.
        /// </summary>
        public static float ExpectedBreathDamage(CharacterController self, Vector2Int position, CharacterController aimTarget,
            List<CharacterController> allCombatants, GameManager gameManager)
        {
            if (self == null || aimTarget == null || allCombatants == null || gameManager == null || !self.HasBreathWeapon)
                return 0f;
            BreathWeaponDefinition bw = self.GetBreathWeaponDefinition();
            if (bw == null)
                return 0f;
            AreaAim cells = GetBreathCellsFromPosition(self, position, aimTarget, bw, Mathf.Max(1, bw.RangeFeet / 5), gameManager);
            if (cells == null || cells.Cells.Count == 0)
                return 0f;
            float total = 0f;
            for (int i = 0; i < allCombatants.Count; i++)
            {
                CharacterController foe = allCombatants[i];
                if (foe == null || foe == self || foe.Stats == null || foe.Stats.IsDead || !gameManager.IsEnemyTeamForAI(self, foe))
                    continue;
                if (!AoESystem.IsCreatureInArea(cells, foe))
                    continue;
                int? saveBonus = DND35.AI.Valuation.TargetNumbers.SaveBonusAgainst(foe, bw.SaveType.ToString());
                float success = saveBonus.HasValue ? Mathf.Clamp((21f + saveBonus.Value - bw.SaveDC) / 20f, 0.05f, 0.95f) : 0f;
                if (bw.DamageCount <= 0)
                {
                    total += (1f - success) * DND35.AI.Valuation.TargetNumbers.CurrentHitPoints(foe);
                    continue;
                }
                float average = DND35.AI.Valuation.AttackValue.AverageOfDice(bw.DamageCount, bw.DamageDice, bw.DamageBonus);
                int resistance = DND35.AI.Valuation.TargetNumbers.EnergyResistance(foe, bw.DamageType);
                float perFoe = resistance < 0 ? 0f : Mathf.Max(0f, average - resistance);
                // The shares the breath's damage takes (GameManager's breath resolution): half on a save unless the save
                // negates; on a Reflex-half breath, Evasion takes nothing on a save and Improved Evasion half on a failure
                // (PHB p.50, p.41-42; SpellSaveResolver.ApplyEvasion).
                float failShare = 1f;
                float saveShare = bw.SaveNegates ? 0f : 0.5f;
                if (bw.IsReflexSave && !bw.SaveNegates)
                {
                    if (foe.Stats.HasEvasion)
                        saveShare = 0f;
                    if (foe.Stats.HasImprovedEvasion)
                        failShare = 0.5f;
                }
                total += perFoe * ((1f - success) * failShare + success * saveShare);
            }
            return total;
        }

        // ── Helpers ────────────────────────────────────────────────────

        /// <summary>
        /// The squares of <paramref name="self"/>'s breath fired from <paramref name="basePosition"/> (its own square or a
        /// square it could move to) at <paramref name="aimTarget"/>: the best of the cones or lines that start at an
        /// intersection on the edge of its space and cover the target (AoESystem.BestDirectedAimAt; MM p.69: a breath starts
        /// at an intersection adjacent to the creature; batch 11 step 24, decision D5). NPCExecuteBreathWeaponForAI fires
        /// the same aim, so the breath the AI scores is the breath it uses. Null when no aim covers the target. The aim
        /// carries its volume (batch 16 step 5, DR11: level at the breather's height, or tilted toward a target above or
        /// below), so a creature is counted when the breath meets its space at its height (AoESystem.IsCreatureInArea).
        /// </summary>
        private static AreaAim GetBreathCellsFromPosition(
            CharacterController self,
            Vector2Int basePosition,
            CharacterController aimTarget,
            BreathWeaponDefinition bw,
            int rangeSquares,
            GameManager gameManager)
        {
            if (gameManager == null || gameManager.Grid == null || bw == null)
                return null;

            AoEShape shape = bw.Shape == BreathWeaponShape.Cone ? AoEShape.Cone
                : bw.Shape == BreathWeaponShape.Line ? AoEShape.Line
                : AoEShape.None;
            if (shape == AoEShape.None)
                return null;

            return AoESystem.BestDirectedAimAt(self, basePosition, shape, rangeSquares, aimTarget, gameManager.Grid);
        }

        private static AreaAim GetBreathCells(
            CharacterController self,
            CharacterController aimTarget,
            BreathWeaponDefinition bw,
            int rangeSquares,
            GameManager gameManager)
        {
            return GetBreathCellsFromPosition(
                self, self.GridPosition, aimTarget, bw, rangeSquares, gameManager);
        }

        private static bool IsCasterOrHealer(CharacterController target)
        {
            if (target == null || target.Stats == null)
                return false;

            return target.Stats.IsWizard
                || target.Stats.IsCleric
                || target.Stats.HasClass("Sorcerer")
                || target.Stats.HasClass("Druid");
        }
    }
}
