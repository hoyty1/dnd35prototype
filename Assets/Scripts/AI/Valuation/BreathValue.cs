using System.Collections.Generic;
using DND35.AI.Knowledge;
using UnityEngine;

namespace DND35.AI.Valuation
{
    /// <summary>
    /// The limits a breath aim must meet to be worth firing (batch 16 step 11): at least <see cref="MinFoes"/> foes in the
    /// area and at most <see cref="MaxAllies"/> allies. A Dragon-profile creature reads them from its profile
    /// (DragonAIProfile.MinEnemiesForBreath and MaxAcceptableAllyHits); every other breather takes <see cref="Default"/>:
    /// one foe, no ally. AI choices, not rules.
    /// </summary>
    public struct BreathThresholds
    {
        public int MinFoes;
        public int MaxAllies;

        public BreathThresholds(int minFoes, int maxAllies)
        {
            MinFoes = minFoes;
            MaxAllies = maxAllies;
        }

        /// <summary>One foe at least, no ally (batch 16 step 11: the default of a breather without the Dragon profile).</summary>
        public static BreathThresholds Default => new BreathThresholds(1, 0);
    }

    /// <summary>
    /// A breath plan (batch 16 step 11; was DragonAIProfile.BreathPositionCandidate): the breath mode, the square to breathe
    /// from (the creature's own when <see cref="RequiresMove"/> is false), the creature the cone, line or stream is aimed at,
    /// the aim itself, which is the one that is fired (ActionContext.Aim, batch 17 step 21), and the foes and allies that
    /// the creature believes the area takes from there.
    /// </summary>
    public struct BreathPlan
    {
        public int Mode;
        public Vector2Int Position;
        public CharacterController AimTarget;
        public AreaAim Aim;
        public int EnemyHits;
        public int AllyHits;
        public bool RequiresMove;
    }

    /// <summary>
    /// The AI's value of a breath weapon this turn in expected hit points, the unit of AttackValue and SpellValue (batch 16
    /// step 11, docs/designs/mm_specials_batch16.md design choice DC2; AI-033, AI-008). Moved here from DragonAIProfile
    /// (FindBestBreathPosition, FindBestStandStillBreath, ExpectedBreathDamage) and AIService.DragonBreathValueThisTurn, so
    /// every AI routine, not only the Dragon routine, weighs a ready breath against its attacks. Each breath mode is valued
    /// on its own (its shape, range, save, damage and failed-save effect); <see cref="ThisTurn"/> keeps the mode worth the
    /// most. Estimates for choosing, never a rule: the breath core (GameManager.NPCExecuteBreathWeaponForAI) resolves the real
    /// breath. Pure: no dice, no log line the game hashes, no state change.
    /// </summary>
    public static class BreathValue
    {
        // ── DC2: the effect weights ────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// DC2's weight of a breath's failed-save effect on a foe with <paramref name="foeHitPoints"/> current hit points
        /// (AI choices in one table, game direction the owner may overrule): 1.0 for petrification and paralysis (and death,
        /// which no breath in the game deals); 0.8 for sleep; 0.5 for slow, repulsion and any other condition; for Strength
        /// (or other ability) damage 0.3 per point per 10 hit points of the foe, at most 1.0 (so each point is worth about 3
        /// hit points); 0.2 for the mephits' penalties. The effect's value is the foe's hit points times its chance to fail
        /// the save times this weight. 0 for no effect.
        /// </summary>
        public static float EffectWeight(BreathEffect effect, int foeHitPoints)
        {
            if (effect == null)
                return 0f;
            switch (effect.Kind)
            {
                case BreathEffectKind.Petrify:
                    return 1f;
                case BreathEffectKind.Condition:
                    if (effect.Condition == CombatConditionType.Paralyzed || effect.Condition == CombatConditionType.Dead)
                        return 1f;
                    if (effect.Condition == CombatConditionType.Asleep)
                        return 0.8f;
                    return 0.5f;
                case BreathEffectKind.Slowed:
                case BreathEffectKind.Repel:
                    return 0.5f;
                case BreathEffectKind.AbilityDamage:
                    return Mathf.Min(1f, 0.3f * Mathf.Max(0, effect.Amount) * 10f / Mathf.Max(1, foeHitPoints));
                case BreathEffectKind.AttackAcPenalty:
                    return 0.2f;
                default:
                    return 0f;
            }
        }

        /// <summary>
        /// Whether <paramref name="foe"/> already suffers <paramref name="effect"/>, so a second dose adds nothing: the same
        /// condition, already petrified, slowed (the Slow spell's penalties), compelled away (Suggested) or tormented. Ability
        /// damage always adds.
        /// </summary>
        public static bool AlreadyAffected(CharacterController observer, BreathEffect effect, CharacterController foe)
        {
            if (effect == null || foe == null)
                return false;
            switch (effect.Kind)
            {
                case BreathEffectKind.Petrify: return TargetNumbers.Suffers(observer, foe, CombatConditionType.Petrified);
                case BreathEffectKind.Condition: return TargetNumbers.Suffers(observer, foe, effect.Condition);
                case BreathEffectKind.Slowed: return TargetNumbers.SlowAttackPenaltyOf(observer, foe) < 0;
                case BreathEffectKind.Repel: return TargetNumbers.Suffers(observer, foe, CombatConditionType.Suggested);
                case BreathEffectKind.AttackAcPenalty: return TargetNumbers.Suffers(observer, foe, CombatConditionType.Tormented);
                default: return false;
            }
        }

        // ── One mode's area and value ──────────────────────────────────────────────────────────────────────

        /// <summary>
        /// The squares of <paramref name="self"/>'s breath mode <paramref name="mode"/> fired from <paramref name="position"/>
        /// (its own square or one it could move to) at <paramref name="aimTarget"/>: for a cone or line the best directed aim
        /// that starts at an intersection on the edge of its space and covers the target (AoESystem.BestDirectedAimAt; MM
        /// p.69; batch 11 step 24, D5; its volume, batch 16 step 5, DR11), which the breath core fires from there; for a
        /// stream (the digester's, MM p.59) the target's own squares, only from where it stands (GameManager.AimBreathWeapon).
        /// Null when no aim covers the target. All of it as the creature knows it: <paramref name="known"/> is its own (KnownSpaces;
        /// batch 17 step 21).
        /// </summary>
        public static AreaAim AimFrom(CharacterController self, int mode, Vector2Int position, CharacterController aimTarget, GameManager gm, KnownSpaces known = null)
        {
            BreathWeaponDefinition bw = self != null ? self.GetBreathMode(mode) : null;
            if (gm == null || gm.Grid == null || bw == null || aimTarget == null)
                return null;
            if (bw.Shape == BreathWeaponShape.Stream)
                return position == self.GridPosition ? gm.AimBreathWeapon(self, aimTarget, mode) : null;
            AoEShape shape = bw.Shape == BreathWeaponShape.Cone ? AoEShape.Cone
                : bw.Shape == BreathWeaponShape.Line ? AoEShape.Line
                : AoEShape.None;
            if (shape == AoEShape.None)
                return null;
            return AoESystem.BestDirectedAimAt(self, position, shape, Mathf.Max(1, bw.RangeFeet / 5), aimTarget, gm.Grid, known);
        }

        /// <summary>
        /// The expected value of <paramref name="self"/>'s breath mode <paramref name="mode"/> fired from
        /// <paramref name="position"/> at <paramref name="aimTarget"/>, over the foes in its area (was
        /// DragonAIProfile.ExpectedBreathDamage, batch 15 step 14, AI-037). Each foe's share:
        /// <list type="bullet">
        /// <item>damage: the mode's average (its dice) less the foe's energy resistance (0 when immune), times the chance it
        /// fails its save (the mode's own save) plus half the chance it succeeds (a damaging breath allows a save for half;
        /// nothing on a success when the save negates; MM p.69), with Evasion and Improved Evasion against a Reflex half as
        /// the resolution applies them (PHB p.50, p.41-42), less DC2's sleep value of a foe it would wake (damage wakes a
        /// sleeper, PHB p.280; at least 0; batch 16 step 11 review);</item>
        /// <item>a failed-save effect (batch 16 step 10): the foe's current hit points times its chance to fail times DC2's
        /// <see cref="EffectWeight"/>, nothing when the foe is immune (TargetNumbers.ImmuneToBreathEffect) or
        /// already affected (<see cref="AlreadyAffected"/>);</item>
        /// <item>a mode with neither (no such data today): the foe's hit points times its chance to fail, as before.</item>
        /// </list>
        /// The foes' numbers are read through TargetNumbers and their places from <paramref name="known"/>. 0 when the aim reaches no foe.
        /// <paramref name="aim"/>: the aim a search already found from there; else it is worked out.
        /// </summary>
        public static float ExpectedValue(CharacterController self, int mode, Vector2Int position, CharacterController aimTarget,
            List<CharacterController> allCombatants, GameManager gm, AreaAim aim = null, KnownSpaces known = null)
        {
            if (self == null || aimTarget == null || allCombatants == null || gm == null || !self.HasBreathWeapon)
                return 0f;
            BreathWeaponDefinition bw = self.GetBreathMode(mode);
            if (bw == null)
                return 0f;
            known ??= new KnownSpaces(self);
            AreaAim cells = aim ?? AimFrom(self, mode, position, aimTarget, gm, known);
            if (cells == null || cells.Cells.Count == 0)
                return 0f;
            BreathEffect effect = bw.FailedSaveEffect != null && bw.FailedSaveEffect.Kind != BreathEffectKind.None ? bw.FailedSaveEffect : null;
            float total = 0f;
            for (int i = 0; i < allCombatants.Count; i++)
            {
                CharacterController foe = allCombatants[i];
                if (foe == null || foe == self || !TargetNumbers.Alive(self, foe) || !gm.IsEnemyTeamForAI(self, foe))
                    continue;
                if (!known.InArea(cells, foe))
                    continue;
                int? saveBonus = TargetNumbers.SaveBonusAgainst(self, foe, bw.SaveType.ToString());
                float success = saveBonus.HasValue ? Mathf.Clamp((21f + saveBonus.Value - bw.SaveDC) / 20f, 0.05f, 0.95f) : 0f;
                int hitPoints = TargetNumbers.CurrentHitPoints(self, foe);
                bool energyHarmed = true;
                if (bw.DealsDamage)
                {
                    float average = AttackValue.AverageOfDice(bw.DamageCount, bw.DamageDice, bw.DamageBonus);
                    int resistance = TargetNumbers.EnergyResistance(self, foe, bw.DamageType);
                    float perFoe = resistance < 0 ? 0f : Mathf.Max(0f, average - resistance);
                    energyHarmed = perFoe > 0f;
                    // The shares the breath's damage takes (GameManager's breath resolution): half on a save unless the save
                    // negates; on a Reflex-half breath, Evasion takes nothing on a save and Improved Evasion half on a failure
                    // (PHB p.50, p.41-42; SpellSaveResolver.ApplyEvasion).
                    float failShare = 1f;
                    float saveShare = bw.SaveNegates ? 0f : 0.5f;
                    if (bw.IsReflexSave && !bw.SaveNegates)
                    {
                        if (TargetNumbers.HasEvasion(self, foe))
                            saveShare = 0f;
                        if (TargetNumbers.HasImprovedEvasion(self, foe))
                            failShare = 0.5f;
                    }
                    float share = perFoe * ((1f - success) * failShare + success * saveShare);
                    // Damage wakes a sleeping foe (PHB p.280, CharacterController.OnCurrentHPChanged), and a sleeper is
                    // helpless (PHB p.310): the damage costs the sleep it ends, DC2's sleep value (0.8 of its hit points),
                    // so the AI does not breathe fire into foes its own gas just put to sleep (batch 16 step 11 review).
                    if (perFoe > 0f && TargetNumbers.Suffers(self, foe, CombatConditionType.Asleep))
                        share = Mathf.Max(0f, share - hitPoints * SleepWeight);
                    total += share;
                }
                else if (effect == null)
                {
                    total += (1f - success) * hitPoints;
                    continue;
                }
                if (effect != null
                    && !TargetNumbers.ImmuneToBreathEffect(self, foe, effect, bw, self, energyHarmed)
                    && !AlreadyAffected(self, effect, foe))
                    total += (1f - success) * hitPoints * EffectWeight(effect, hitPoints);
            }
            return total;
        }

        /// <summary>DC2's weight of sleep (<see cref="EffectWeight"/>), the value a damaging breath takes from a sleeper it wakes.</summary>
        private const float SleepWeight = 0.8f;

        // ── The searches (moved from DragonAIProfile) ──────────────────────────────────────────────────────

        /// <summary>
        /// The foes and allies a search of <paramref name="self"/>'s breath mode <paramref name="bw"/> counts. A mode that
        /// deals no damage and has a failed-save effect (the gorgon's petrifying breath, the metallic dragons' gases) counts
        /// no foe it cannot affect: one already under the effect (<see cref="AlreadyAffected"/>) or immune to it
        /// (TargetNumbers.ImmuneToBreathEffect), as <see cref="ExpectedValue"/> values them at nothing; such a foe is neither a foe
        /// nor an ally of the count (batch 16 step 11 review), so the search aims at the foes the breath can still take.
        /// A damaging mode counts every living foe, as before.
        /// </summary>
        private static void SplitSides(CharacterController self, BreathWeaponDefinition bw, List<CharacterController> allCombatants, GameManager gm,
            List<CharacterController> enemies, List<CharacterController> allies)
        {
            BreathEffect effectOnly = bw != null && !bw.DealsDamage && bw.FailedSaveEffect != null && bw.FailedSaveEffect.Kind != BreathEffectKind.None
                ? bw.FailedSaveEffect : null;
            for (int i = 0; i < allCombatants.Count; i++)
            {
                CharacterController c = allCombatants[i];
                if (c == null || c == self || !TargetNumbers.Alive(self, c))
                    continue;
                if (gm.IsEnemyTeamForAI(self, c))
                {
                    if (effectOnly != null
                        && (AlreadyAffected(self, effectOnly, c) || TargetNumbers.ImmuneToBreathEffect(self, c, effectOnly, bw, self, true)))
                        continue;
                    enemies.Add(c);
                }
                else
                    allies.Add(c);
            }
        }

        private static void CountHits(AreaAim cells, KnownSpaces known, List<CharacterController> enemies, List<CharacterController> allies, out int enemyHits, out int allyHits)
        {
            enemyHits = 0;
            allyHits = 0;
            for (int i = 0; i < enemies.Count; i++)
                if (known.InArea(cells, enemies[i]))
                    enemyHits++;
            for (int i = 0; i < allies.Count; i++)
                if (known.InArea(cells, allies[i]))
                    allyHits++;
        }

        /// <summary>
        /// The stand-still search (was DragonAIProfile.FindBestStandStillBreath): the best aim of mode <paramref name="mode"/>
        /// from the square <paramref name="self"/> stands on (most foes in the area, then fewest allies, the first such foe
        /// on a tie; no aim with more than <paramref name="limits"/>' allies; at least its foes), as a plan with
        /// <c>RequiresMove</c> false. The AI fires this aim, and values it when the best plan needs a move the creature
        /// cannot make before it breathes (AI-102). Null when no aim qualifies or the breath is not ready.
        /// </summary>
        public static BreathPlan? FindBestStandStill(CharacterController self, int mode, BreathThresholds limits,
            List<CharacterController> allCombatants, GameManager gm, KnownSpaces known = null)
        {
            if (self == null || !self.HasBreathWeapon || !self.IsBreathWeaponReady || allCombatants == null || gm == null)
                return null;
            BreathWeaponDefinition bw = self.GetBreathMode(mode);
            if (bw == null)
                return null;

            var enemies = new List<CharacterController>();
            var allies = new List<CharacterController>();
            SplitSides(self, bw, allCombatants, gm, enemies, allies);
            if (enemies.Count == 0)
                return null;

            known ??= new KnownSpaces(self);
            CharacterController bestTarget = null;
            AreaAim bestAim = null;
            int bestEnemyHits = 0;
            int bestAllyHits = int.MaxValue;
            for (int e = 0; e < enemies.Count; e++)
            {
                CharacterController aimTarget = enemies[e];
                AreaAim cells = AimFrom(self, mode, self.GridPosition, aimTarget, gm, known);
                if (cells == null || cells.Cells.Count == 0)
                    continue;
                CountHits(cells, known, enemies, allies, out int enemyHits, out int allyHits);
                if (allyHits > limits.MaxAllies)
                    continue;
                bool isBetter = enemyHits > bestEnemyHits || (enemyHits == bestEnemyHits && allyHits < bestAllyHits);
                if (isBetter)
                {
                    bestTarget = aimTarget;
                    bestAim = cells;
                    bestEnemyHits = enemyHits;
                    bestAllyHits = allyHits;
                }
            }

            if (bestTarget == null || bestEnemyHits < limits.MinFoes)
                return null;
            return new BreathPlan
            {
                Mode = mode,
                Position = self.GridPosition,
                AimTarget = bestTarget,
                Aim = bestAim,
                EnemyHits = bestEnemyHits,
                AllyHits = bestAllyHits,
                RequiresMove = false
            };
        }

        /// <summary>
        /// The best square within <paramref name="self"/>'s move to breathe mode <paramref name="mode"/> from (was
        /// DragonAIProfile.FindBestBreathPosition): its own square first, then every square it could stand on within its
        /// move (GameManager.GetCurrentMoveRangeSquares) with a path there; scored by foes in the area, then fewer allies,
        /// then no move. A square from which no foe is within the breath's length of the creature's space (plus the
        /// intersection on its edge) is skipped before its path search: no aim from there could reach a foe. So is a square
        /// from which too few foes are within that length to beat the best plan so far (fewer than its foes, or as many when
        /// it hits no ally: a square that needs a move wins only with more foes or fewer allies), and the search stops once a
        /// plan takes every foe and no ally; neither bound changes the result, they only spare the aims (the decision time of
        /// batch 16 step 11). A stream is aimed only from where the creature stands. <paramref name="reachable"/> caches the
        /// path searches across the modes of one turn (null: none). Null when no aim qualifies.
        /// </summary>
        public static BreathPlan? FindBestPosition(CharacterController self, int mode, BreathThresholds limits,
            List<CharacterController> allCombatants, GameManager gm, Dictionary<Vector2Int, bool> reachable = null, KnownSpaces known = null)
        {
            if (self == null || !self.HasBreathWeapon || !self.IsBreathWeaponReady || allCombatants == null || gm == null)
                return null;
            BreathWeaponDefinition bw = self.GetBreathMode(mode);
            if (bw == null)
                return null;
            int rangeSquares = Mathf.Max(1, bw.RangeFeet / 5);

            var enemies = new List<CharacterController>();
            var allies = new List<CharacterController>();
            SplitSides(self, bw, allCombatants, gm, enemies, allies);
            if (enemies.Count == 0)
                return null;

            // Candidate positions: the current square, then every reachable square (a stream fires only from here).
            var candidatePositions = new List<Vector2Int> { self.GridPosition };
            int moveRange = gm.GetCurrentMoveRangeSquares(self);
            int moverSize = self.GetVisualSquaresOccupied();
            if (bw.Shape != BreathWeaponShape.Stream && moveRange > 0 && gm.Grid != null)
            {
                List<SquareCell> moveCells = gm.Grid.GetCellsInRange(self.GridPosition, moveRange);
                for (int i = 0; i < moveCells.Count; i++)
                {
                    SquareCell cell = moveCells[i];
                    if (cell == null || cell.Coords == self.GridPosition)
                        continue;
                    if (!gm.Grid.CanPlaceCreature(cell.Coords, moverSize, self))
                        continue;
                    candidatePositions.Add(cell.Coords);
                }
            }

            BreathPlan? best = null;
            int bestEnemyHits = 0;
            int bestAllyHits = int.MaxValue;
            MoveSearch moves = gm.OpenMoveSearch(self, avoidThreats: false, maxRangeOverride: moveRange);
            known ??= new KnownSpaces(self);
            // The foes' spaces, asked once: one with no known square cannot be reached (batch 17 steps 13b and 21).
            var enemySpaces = new List<CreatureLineOfEffect.Space>();
            for (int i = 0; candidatePositions.Count > 1 && i < enemies.Count; i++)
                if (known.TryGet(enemies[i], out CreatureLineOfEffect.Space there))
                    enemySpaces.Add(there);
            for (int p = 0; p < candidatePositions.Count; p++)
            {
                Vector2Int candidatePos = candidatePositions[p];
                bool requiresMove = candidatePos != self.GridPosition;
                if (requiresMove)
                {
                    // Every foe and no ally: no later square (each needs a move) can beat it.
                    if (best.HasValue && bestEnemyHits >= enemies.Count && bestAllyHits == 0)
                        break;
                    int within = FoesWithin(candidatePos, Mathf.Max(1, moverSize), enemySpaces, rangeSquares + 1);
                    if (within == 0 || within < bestEnemyHits || (within == bestEnemyHits && bestAllyHits == 0))
                        continue;
                    if (!IsReachable(moves, candidatePos, reachable))
                        continue;
                }

                for (int e = 0; e < enemies.Count; e++)
                {
                    CharacterController aimTarget = enemies[e];
                    AreaAim cells = AimFrom(self, mode, candidatePos, aimTarget, gm, known);
                    if (cells == null || cells.Cells.Count == 0)
                        continue;
                    CountHits(cells, known, enemies, allies, out int enemyHits, out int allyHits);
                    if (allyHits > limits.MaxAllies)
                        continue;
                    // Scoring: most foes, then fewer allies, then no move (a later tie that needs no move wins).
                    bool isBetter = enemyHits > bestEnemyHits
                        || (enemyHits == bestEnemyHits && allyHits < bestAllyHits)
                        || (enemyHits == bestEnemyHits && allyHits == bestAllyHits && !requiresMove);
                    if (isBetter && enemyHits >= limits.MinFoes)
                    {
                        best = new BreathPlan
                        {
                            Mode = mode,
                            Position = candidatePos,
                            AimTarget = aimTarget,
                            Aim = cells,
                            EnemyHits = enemyHits,
                            AllyHits = allyHits,
                            RequiresMove = requiresMove
                        };
                        bestEnemyHits = enemyHits;
                        bestAllyHits = allyHits;
                    }
                }
            }
            return best;
        }

        /// <summary>
        /// How many foes' spaces (<paramref name="enemySpaces"/>) are within <paramref name="squares"/> (Chebyshev, horizontal) of a space of
        /// <paramref name="size"/> squares anchored at <paramref name="anchor"/>: a bound below every breath distance (the
        /// 5-10-5 count and the height only add), so no aim from that space reaches more foes than this.
        /// </summary>
        private static int FoesWithin(Vector2Int anchor, int size, List<CreatureLineOfEffect.Space> enemySpaces, int squares)
        {
            int count = 0;
            for (int i = 0; i < enemySpaces.Count; i++)
            {
                int foeSize = enemySpaces[i].Size;
                Vector2Int f = enemySpaces[i].Base;
                int dx = Mathf.Max(0, Mathf.Max(f.x - (anchor.x + size - 1), anchor.x - (f.x + foeSize - 1)));
                int dy = Mathf.Max(0, Mathf.Max(f.y - (anchor.y + size - 1), anchor.y - (f.y + foeSize - 1)));
                if (Mathf.Max(dx, dy) <= squares)
                    count++;
            }
            return count;
        }

        private static bool IsReachable(MoveSearch moves, Vector2Int cell, Dictionary<Vector2Int, bool> cache)
        {
            if (cache != null && cache.TryGetValue(cell, out bool known))
                return known;
            AoOPathResult path = moves.FindPath(cell);
            bool ok = path != null && path.Path != null && path.Path.Count > 0;
            if (cache != null)
                cache[cell] = ok;
            return ok;
        }

        // ── This turn ──────────────────────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Mode <paramref name="mode"/> of <paramref name="npc"/>'s breath this turn in expected hit points, and the plan it
        /// would carry out (was AIService.DragonBreathValueThisTurn; batch 15 step 14, AI-037; AI-102): the best breath
        /// position (<see cref="FindBestPosition"/>, a move included) when the creature can make that move and still breathe
        /// (AIService.CanMoveBeforeBreath); otherwise, and whenever the best plan stays put, the best aim from where it
        /// stands (<see cref="FindBestStandStill"/>, the aim the routine fires), never the moved plan's aim fired from where
        /// it stands. Valued by <see cref="ExpectedValue"/> at the plan's position and aim. 0 and no plan when no aim reaches
        /// a foe.
        /// </summary>
        public static float ModeThisTurn(GameManager gm, CharacterController npc, int mode, BreathThresholds limits,
            List<CharacterController> allCombatants, out BreathPlan? plan, Dictionary<Vector2Int, bool> reachable = null, KnownSpaces known = null)
        {
            plan = null;
            if (gm == null || npc == null || allCombatants == null)
                return 0f;
            known ??= new KnownSpaces(npc);
            plan = FindBestPosition(npc, mode, limits, allCombatants, gm, reachable, known);
            // A plan that stays put, or one whose move it cannot make, is the stand-still search's aim: the aim the routine
            // fires (FindBestPosition keeps the last of tying stand-still aims, the stand-still search the first; AI-102 review).
            if (plan.HasValue && (!plan.Value.RequiresMove || !AIService.CanMoveBeforeBreath(gm, npc)))
                plan = FindBestStandStill(npc, mode, limits, allCombatants, gm, known);
            if (!plan.HasValue)
                return 0f;
            return ExpectedValue(npc, mode, plan.Value.Position, plan.Value.AimTarget, allCombatants, gm, plan.Value.Aim, known);
        }

        /// <summary>
        /// <paramref name="npc"/>'s breath this turn (batch 16 step 11, DC2; AI-008): every mode it may use
        /// (BreathWeaponActionExecutor.ModeRefusal: never a once-per-round reaction) valued by <see cref="ModeThisTurn"/>,
        /// and the mode worth the most kept (a tie keeps the lower mode, the primary first). All modes share one recharge
        /// (MM p.69), so the choice is by value alone. <paramref name="why"/> lists each mode's value for the decision trace.
        /// 0 and no plan when no mode reaches a foe.
        /// </summary>
        public static float ThisTurn(GameManager gm, CharacterController npc, BreathThresholds limits,
            List<CharacterController> allCombatants, out BreathPlan? plan, out string why)
        {
            plan = null;
            why = "no breath";
            if (gm == null || npc == null || allCombatants == null || !npc.HasBreathWeapon)
                return 0f;
            int modes = Mathf.Max(1, npc.BreathModeCount);
            var reachable = new Dictionary<Vector2Int, bool>();
            var known = new KnownSpaces(npc);
            float best = 0f;
            var parts = new List<string>();
            for (int m = 0; m < modes; m++)
            {
                if (!BreathWeaponActionExecutor.ModeRefusal(npc, m).Ok)
                    continue;
                float v = ModeThisTurn(gm, npc, m, limits, allCombatants, out BreathPlan? modePlan, reachable, known);
                BreathWeaponDefinition bw = npc.GetBreathMode(m);
                parts.Add("mode " + m + " (" + (bw != null ? bw.Label() : "?") + ") "
                    + v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
                    + (modePlan.HasValue ? " " + modePlan.Value.EnemyHits + " foes" : " no aim"));
                if (modePlan.HasValue && v > best)
                {
                    best = v;
                    plan = modePlan;
                }
            }
            why = parts.Count > 0 ? string.Join("; ", parts) : "no usable mode";
            return best;
        }
    }
}
