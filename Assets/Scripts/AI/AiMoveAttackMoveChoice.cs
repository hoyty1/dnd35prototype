using System.Collections;
using System.Collections.Generic;
using DND35.AI.Valuation;
using UnityEngine;

/// <summary>
/// The AI's Spring Attack and Shot on the Run (combat basics step 18, CMB-023, design choice D3; PHB p.100), in expected
/// hit points through batch 14's values (DND35.AI.Valuation.TurnOptionValue, AttackValue) and the melee turn's margin
/// (C8: max(0.5, 0.15 S), S the creature's one attack on the target):
/// <list type="bullet">
/// <item>the split move's worth: the one attack on the target (TurnOptionValue.SingleAttackDamage after the target's
/// resistance and damage reduction), less the attacks of opportunity the two legs provoke (one per foe, the Spring Attack
/// target none; a Shot on the Run fired from a threatened square provokes too) and the foes' next-round damage where the
/// move ends (<see cref="Exposure"/>);</item>
/// <item>the alternatives: a full attack from where the creature stands (less its exposure there), or a move to the same
/// attack square and one attack (less the first leg's attacks of opportunity and the exposure at the attack square);</item>
/// <item>the split move is taken when its worth beats the best alternative by the margin.</item>
/// </list>
/// Every candidate is checked by the shared plan (GameManager.PlanMoveAttackMove, with the direct-attack gate's static part
/// and line of effect from the attack square) and the pick by the legal set
/// (AiLegal.CanUse), then run through the catalog's entry (<see cref="Run"/>), the PC panel's own. Bounded: a few attack
/// squares and end squares are planned per turn (timed in the Action bucket). The legs are level (a flier's split move with
/// a climb or dive is not chosen yet). An AI choice, not a rule; the foes' threat and damage are read as the older AI
/// code reads them (omniscient until batch 17's fair sight).
/// </summary>
public static class AiMoveAttackMoveChoice
{
    private const int MaxPairs = 6;
    private const int MaxEndPlansPerPair = 3;

    /// <summary>The chosen split move with its values, for the routine's trace and log.</summary>
    public sealed class Choice
    {
        public MoveAttackMoveRequest Request;
        public float Value;
        public float Alternative;
        public float Margin;
    }

    /// <summary>
    /// The split move of <paramref name="kind"/> <paramref name="npc"/> should take now, or null (not legal, no planned
    /// candidate, or not worth the margin over its alternatives). Pure: no dice, nothing changed.
    /// </summary>
    public static Choice Choose(GameManager gm, CharacterController npc, MoveAttackMoveKind kind)
    {
        if (gm == null || npc == null || npc.Stats == null || npc.Actions == null || npc.IsGrappling())
            return null;
        if (!AiLegal.CanUse(npc, MoveAttackMoveRules.ActionIdOf(kind), gm))
            return null;
        using AiDecisionTimer.Scope timing = AiDecisionTimer.Open(AiTimeBucket.Action, npc);
        var eval = new Evaluator(gm, npc, kind);
        if (eval.Enemies.Count == 0)
            return null;

        // The alternative (a): a full attack from where it stands.
        float alternative = float.NegativeInfinity;
        float bestSingle = 0f;
        Vector2Int here = npc.GridPosition;
        for (int i = 0; i < eval.Enemies.Count; i++)
        {
            CharacterController t = eval.Enemies[i];
            float single = eval.Single(t);
            bestSingle = Mathf.Max(bestSingle, single);
            if (MoveAttackMoveRules.CanAttackFrom(npc, kind, t, here, npc.ElevationFeet))
                alternative = Mathf.Max(alternative, AttackValue.ExpectedRoundDamage(npc, eval.KnownAC(t), t, npc)
                    - eval.Exposure(here) - (kind == MoveAttackMoveKind.ShotOnTheRun ? eval.ShotProvokes(here, null) : 0f));
        }

        // The candidate pairs of attack square and target, the safest attack squares first.
        var pairs = new List<(SquareCell cell, CharacterController target, float pre)>();
        List<SquareCell> squares = gm.MoveAttackMoveAttackSquareCandidates(npc, kind);
        for (int t = 0; t < eval.Enemies.Count; t++)
        {
            CharacterController target = eval.Enemies[t];
            float single = eval.Single(target);
            if (single <= 0f)
                continue;
            for (int s = 0; s < squares.Count; s++)
                if (squares[s] != null)
                    pairs.Add((squares[s], target, single - eval.Exposure(squares[s].Coords)));
        }
        pairs.Sort((a, b) => b.pre.CompareTo(a.pre));

        // Where each enemy stands as far as the creature knows, looked up once for all its squares.
        var known = new Dictionary<CharacterController, (bool seen, CreatureLineOfEffect.Space? at)>();
        for (int t = 0; t < eval.Enemies.Count; t++)
        {
            bool seen = SightRules.Sees(npc, eval.Enemies[t]);
            known[eval.Enemies[t]] = (seen, SquareAttackRules.KnownSpaceOf(npc, eval.Enemies[t], seen));
        }

        Choice best = null;
        int speed = gm.GetCurrentMoveRangeSquares(npc);
        int taken = 0;
        for (int p = 0; p < pairs.Count && taken < MaxPairs; p++)
        {
            Vector2Int a = pairs[p].cell.Coords;
            CharacterController target = pairs[p].target;
            if (!known[target].at.HasValue || !MoveAttackMoveRules.CanAttackFrom(npc, kind, target, known[target].seen, known[target].at.Value, a, npc.ElevationFeet))
                continue;
            taken++;
            float single = eval.Single(target);
            var probe = new MoveAttackMoveRequest { Mover = npc, Kind = kind, Target = target, AttackSquare = a, EndSquare = a, Source = ActorSource.AI };
            List<Vector2Int> firstLeg = new List<Vector2Int>();
            int firstCost = 0;
            if (a != here)
            {
                AoOPathResult route = gm.MoveAttackMoveRoute(probe, here, a, speed - MoveAttackMoveRules.MinimumLegSquares(kind), null, null);
                if (route == null || route.Path == null || route.Path.Count == 0 || route.Path[route.Path.Count - 1] != a)
                    continue;
                firstLeg = route.Path;
                firstCost = SquareGridUtils.CalculatePathCost(npc, here, firstLeg);
            }
            var provokers = new HashSet<CharacterController>();
            float firstAoO = eval.PathProvokes(here, firstLeg, target, provokers);
            float shotAoO = kind == MoveAttackMoveKind.ShotOnTheRun ? eval.ShotProvokes(a, provokers) : 0f;
            // The alternative (b): a move to the same square and one attack.
            alternative = Mathf.Max(alternative, single - firstAoO - shotAoO - eval.Exposure(a));

            int left = speed - firstCost;
            if (left < MoveAttackMoveRules.MinimumLegSquares(kind) || left <= 0)
                continue;
            List<SquareCell> ends = gm.Grid != null ? gm.Grid.GetCellsInRange(a, left) : null;
            if (ends == null)
                continue;
            var ranked = new List<(Vector2Int sq, float exposure)>();
            for (int e = 0; e < ends.Count; e++)
            {
                if (ends[e] == null || ends[e].Coords == a)
                    continue;
                ranked.Add((ends[e].Coords, eval.Exposure(ends[e].Coords)));
            }
            ranked.Sort((x, y) => x.exposure.CompareTo(y.exposure));
            int planned = 0;
            for (int e = 0; e < ranked.Count && planned < MaxEndPlansPerPair; e++)
            {
                var req = new MoveAttackMoveRequest
                {
                    Mover = npc, Kind = kind, Target = target, AttackSquare = a, EndSquare = ranked[e].sq,
                    Source = ActorSource.AI, SecondsPerStep = gm.GetPlayerMoveSecondsPerStepForAI(),
                };
                planned++;
                if (gm.PlanMoveAttackMove(req, out MoveAttackMovePlan plan) != null)
                    continue;
                // Priced on the planned legs (the plan may take the direct first leg where the steered one costs too much).
                var legProvokers = new HashSet<CharacterController>();
                float plannedFirst = eval.PathProvokes(here, plan.FirstLeg, target, legProvokers);
                float plannedShot = kind == MoveAttackMoveKind.ShotOnTheRun ? eval.ShotProvokes(a, legProvokers) : 0f;
                float secondAoO = eval.PathProvokes(a, plan.SecondLeg, target, legProvokers);
                float value = single - plannedFirst - plannedShot - secondAoO - ranked[e].exposure;
                if (best == null || value > best.Value)
                    best = new Choice { Request = req, Value = value };
            }
        }
        if (best == null)
            return null;
        best.Alternative = float.IsNegativeInfinity(alternative) ? 0f : alternative;
        best.Margin = Mathf.Max(0.5f, 0.15f * bestSingle);
        string values = string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "value={0:0.##} alternative={1:0.##} margin={2:0.##} target={3} attack=({4},{5}) end=({6},{7})",
            best.Value, best.Alternative, best.Margin, best.Request.Target.Stats.CharacterName,
            best.Request.AttackSquare.x, best.Request.AttackSquare.y, best.Request.EndSquare.x, best.Request.EndSquare.y);
        bool take = best.Value > 0f && best.Value >= best.Alternative + best.Margin;
        if (AiDecisionTrace.HasOpenTurn(npc))
            AiDecisionTrace.Record(npc, "MoveAttackMove", take ? MoveAttackMoveRules.ActionIdOf(kind) : "none", "routine",
                best.Value - best.Alternative, values);
        Debug.Log($"[AI][MoveAttackMove] {npc.Stats.CharacterName}: {(take ? MoveAttackMoveRules.NameOf(kind) : "no " + MoveAttackMoveRules.NameOf(kind))} ({values}; D3)");
        return take ? best : null;
    }

    /// <summary>Runs the catalog's entry for the chosen split move (the AI's routines yield it).</summary>
    public static IEnumerator Run(GameManager gm, CharacterController npc, Choice choice, ActionOutcome o)
    {
        if (gm == null || npc == null || choice == null || choice.Request == null)
            yield break;
        MoveAttackMoveRequest req = choice.Request;
        ActionContext ctx = ActionContext.For(MoveAttackMoveRules.ActionIdOf(req.Kind), npc, ActorSource.AI, req.Target);
        ctx.Cell = req.EndSquare;
        ctx.CoreRequest = req;
        yield return gm.RunAIAction(ctx, o);
    }

    /// <summary>The per-turn reads: the living enemies, the foes' reach, and the cached values.</summary>
    private sealed class Evaluator
    {
        public readonly List<CharacterController> Enemies = new List<CharacterController>();
        private readonly List<TurnOptionValue.FoeReach> _foes = new List<TurnOptionValue.FoeReach>();
        private readonly Dictionary<Vector2Int, float> _exposure = new Dictionary<Vector2Int, float>();
        private readonly Dictionary<CharacterController, float> _full = new Dictionary<CharacterController, float>();
        private readonly Dictionary<CharacterController, float> _one = new Dictionary<CharacterController, float>();
        private readonly Dictionary<CharacterController, float> _single = new Dictionary<CharacterController, float>();
        private readonly CharacterController _npc;
        private readonly MoveAttackMoveKind _kind;
        private readonly List<Vector2Int> _offsets = new List<Vector2Int>();
        private readonly int _ac;

        public Evaluator(GameManager gm, CharacterController npc, MoveAttackMoveKind kind)
        {
            _npc = npc;
            _kind = kind;
            _ac = npc.Stats.ArmorClass;
            List<Vector2Int> mine = npc.GetOccupiedSquares();
            for (int i = 0; i < mine.Count; i++)
                _offsets.Add(mine[i] - npc.GridPosition);
            if (_offsets.Count == 0)
                _offsets.Add(Vector2Int.zero);
            List<CharacterController> all = gm.GetAllCharactersForAI();
            if (all == null)
                return;
            for (int i = 0; i < all.Count; i++)
            {
                CharacterController c = all[i];
                if (c == null || c == npc || c.Stats == null || c.Stats.IsDead || c.IsRemovedFromPlay || CombatEndRules.IsOutOfFight(c))
                    continue;
                if (!gm.IsEnemyTeamForAI(npc, c))
                    continue;
                _foes.Add(new TurnOptionValue.FoeReach(npc, c));
                // A target the attack could not be made on (a Resilient Sphere, the hold bar, a known failed ward save, the
                // charm link: MoveAttackMoveRules.AttackGateRefusal, the plan's own gate) is no candidate (the owner's
                // 2026-10-29 rule; step 18 review).
                if (MoveAttackMoveRules.TargetRefusal(npc, c) == null && MoveAttackMoveRules.AttackGateRefusal(npc, c) == null)
                    Enemies.Add(c);
            }
        }

        /// <summary>The target's AC as the creature knows it (the AcEstimate fact), else its AC.</summary>
        public int KnownAC(CharacterController target)
        {
            DND35.AI.Knowledge.ITargetView view = DND35.AI.Knowledge.KnowledgeService.ViewOf(_npc, target);
            DND35.AI.Knowledge.FactValue ac = view != null ? view.Get(DND35.AI.Knowledge.FactKey.AcEstimate) : DND35.AI.Knowledge.FactValue.Unknown;
            return ac.IsKnown ? ac.Number : target.Stats.ArmorClass;
        }

        /// <summary>The split move's one attack on <paramref name="target"/> (melee only for Spring Attack).</summary>
        public float Single(CharacterController target)
        {
            if (!_single.TryGetValue(target, out float v))
            {
                v = TurnOptionValue.SingleAttackDamage(_npc, _npc, KnownAC(target), 0, _kind == MoveAttackMoveKind.SpringAttack, target);
                _single[target] = v;
            }
            return v;
        }

        /// <summary>
        /// The foes' expected damage on the creature next round were it to stand at <paramref name="anchor"/>: a full attack
        /// from each foe that threatens a square of its space there, one attack from each that one move or a charge brings
        /// into reach (TurnOptionValue.FoeReach; each after the creature's resistance and damage reduction, AI-091).
        /// </summary>
        public float Exposure(Vector2Int anchor)
        {
            if (_exposure.TryGetValue(anchor, out float cached))
                return cached;
            float sum = 0f;
            for (int f = 0; f < _foes.Count; f++)
            {
                TurnOptionValue.FoeReach foe = _foes[f];
                if (!foe.CanAttack)
                    continue;
                bool threatens = false, couldThreaten = false;
                for (int o = 0; o < _offsets.Count && !threatens; o++)
                {
                    Vector2Int sq = anchor + _offsets[o];
                    if (foe.ThreatensSquare(sq))
                        threatens = true;
                    else if (!couldThreaten && foe.CouldThreatenNextTurn(sq))
                        couldThreaten = true;
                }
                if (threatens)
                    sum += Full(foe.Foe);
                else if (couldThreaten)
                    sum += One(foe.Foe);
            }
            _exposure[anchor] = sum;
            return sum;
        }

        /// <summary>
        /// The attacks of opportunity a level route from <paramref name="start"/> along <paramref name="path"/> provokes: each
        /// foe that threatens a square the creature's space leaves (the target of a Spring Attack none, PHB p.100), once per
        /// foe (<paramref name="counted"/> carries those already counted), one melee attack each.
        /// </summary>
        public float PathProvokes(Vector2Int start, List<Vector2Int> path, CharacterController target, HashSet<CharacterController> counted)
        {
            if (path == null || path.Count == 0)
                return 0f;
            float sum = 0f;
            for (int f = 0; f < _foes.Count; f++)
            {
                TurnOptionValue.FoeReach foe = _foes[f];
                if (!foe.CanAttack || counted.Contains(foe.Foe))
                    continue;
                if (_kind == MoveAttackMoveKind.SpringAttack && ReferenceEquals(foe.Foe, target))
                    continue;
                bool provokes = false;
                Vector2Int from = start;
                for (int i = 0; i < path.Count && !provokes; i++)
                {
                    for (int o = 0; o < _offsets.Count && !provokes; o++)
                        if (foe.ThreatensSquare(from + _offsets[o]))
                            provokes = true;
                    from = path[i];
                }
                if (!provokes)
                    continue;
                counted.Add(foe.Foe);
                sum += One(foe.Foe);
            }
            return sum;
        }

        /// <summary>The attacks of opportunity a ranged attack from <paramref name="anchor"/> provokes (PHB p.137), once per foe.</summary>
        public float ShotProvokes(Vector2Int anchor, HashSet<CharacterController> counted)
        {
            float sum = 0f;
            for (int f = 0; f < _foes.Count; f++)
            {
                TurnOptionValue.FoeReach foe = _foes[f];
                if (!foe.CanAttack || (counted != null && counted.Contains(foe.Foe)))
                    continue;
                bool threatens = false;
                for (int o = 0; o < _offsets.Count && !threatens; o++)
                    threatens = foe.ThreatensSquare(anchor + _offsets[o]);
                if (!threatens)
                    continue;
                counted?.Add(foe.Foe);
                sum += One(foe.Foe);
            }
            return sum;
        }

        private float Full(CharacterController foe)
        {
            if (!_full.TryGetValue(foe, out float v))
            {
                v = AttackValue.ExpectedRoundDamage(foe, _ac, _npc, _npc);
                _full[foe] = v;
            }
            return v;
        }

        private float One(CharacterController foe)
        {
            if (!_one.TryGetValue(foe, out float v))
            {
                v = TurnOptionValue.SingleAttackDamage(_npc, foe, _ac, 0, true, _npc);
                _one[foe] = v;
            }
            return v;
        }
    }
}
