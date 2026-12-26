#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Tests.Scenarios
{
    /// <summary>
    /// Invariants, combat-end detection and the watchdog for one job. Each invariant has an id; a broken one
    /// becomes a 'violation' trace event, matched against the def's and the global waivers
    /// (<see cref="KnownIssueWaivers"/>). Checks run inside game callbacks, so they never throw into rules code
    /// (the trace wraps them) and never change game state, except the harness halts listed below.
    /// </summary>
    internal sealed class ScenarioChecks
    {
        public const string HpBounds = "hp-bounds";
        public const string GridInv = "grid";
        public const string TurnStructure = "turn-structure";
        public const string NoActWhenDown = "no-act-when-down";
        public const string AttackMath = "attack-math";
        public const string Econ = "econ";
        public const string AoOBudget = "aoo-budget";
        public const string ProneMove = "prone-move";
        public const string TeamStable = "team-stable";
        public const string NoErrors = "no-errors";
        public const string CombatEndDetected = "combat-end-detected";
        public const string CombatEndEarly = "combat-end-early";
        public const string PhaseAfterCombatOver = "phase-after-combatover";
        public const string HookError = "hook-error";
        /// <summary>The per-cast context stack (GameManager.BeginCast, EndCast; batch 11 step 4) was popped out of order or misused.</summary>
        public const string CastStack = "cast-stack";

        /// <summary>Frames and game-seconds without progress before a soft lock is declared.</summary>
        public int SoftLockFrames = 300;
        public float SoftLockGameSeconds = 60f;
        public float WallClockCapSeconds = 120f;

        private readonly ScenarioJob _job;
        private readonly GameManager _gm;
        private readonly Dictionary<CharacterController, int> _lastTurnRound = new Dictionary<CharacterController, int>();
        private readonly Dictionary<CharacterController, int> _aooSinceTurn = new Dictionary<CharacterController, int>();
        private readonly Dictionary<CharacterController, CharacterTeam> _team = new Dictionary<CharacterController, CharacterTeam>();
        private readonly Dictionary<CharacterController, int> _speedSquaresAtTurnStart = new Dictionary<CharacterController, int>();
        // Pairs left in one space by a pin release, with where each stood. Releasing a pin ends the grapple and moves
        // neither creature (PHB p.157, CMB-089); nothing forces either out until it moves (CMB-122), so the grid
        // invariant accepts the pair until one of them moves. Only a pin release grants this: an
        // escape must move the escaper (PHB p.157), so a grapple ended any other way still has to separate them.
        // Keyed both ways round, (a, b) and (b, a).
        private readonly Dictionary<(CharacterController, CharacterController), (Vector2Int, Vector2Int)> _grappleSharedSquares
            = new Dictionary<(CharacterController, CharacterController), (Vector2Int, Vector2Int)>();
        // Pinned creature -> its pinner, while the Pinned condition is on (see OnPinChanged).
        private readonly Dictionary<CharacterController, CharacterController> _pinnedBy = new Dictionary<CharacterController, CharacterController>();
        // (pinned, pinner) pairs whose pin just ended; ResolveEndedPins sorts a release from a lapse or an escape.
        private readonly List<(CharacterController, CharacterController)> _pinsEnded = new List<(CharacterController, CharacterController)>();
        private bool _singleActionAtTurnStart;
        private bool _moveOnlyAtTurnStart;
        private CharacterController _openTurn;
        private int _ownMoveSquares;
        private int _movesSinceAction;
        private int _lastRound;
        private int _turnStartsFrame = -1;
        private int _turnStartsInFrame;
        private int _hookErrorsSeen;
        private float _startRealtime;

        public ScenarioChecks(ScenarioJob job, GameManager gm)
        {
            _job = job;
            _gm = gm;
            _startRealtime = Time.realtimeSinceStartup;
        }

        public void RegisterActor(CharacterController c)
        {
            if (c != null && !_team.ContainsKey(c))
                _team[c] = c.Team;
        }

        // ── Helpers ─────────────────────────────────────────────────────

        /// <summary>
        /// Dead, dying, stable or unconscious (CharacterController.IsUnconscious covers the HP states and the
        /// Unconscious condition). A disabled creature can still act: at 0 HP (PHB p.145), and at negative HP with
        /// Diehard (PHB p.93), so negative HP alone does not make a creature down.
        /// </summary>
        public static bool IsDown(CharacterController c)
        {
            if (c == null || c.Stats == null)
                return true;
            return c.IsDead || c.Stats.IsDead || c.IsUnconscious;
        }

        /// <summary>
        /// True when a trace snapshot (TraceView.Final or a turn_start snap) shows the creature gone or out of the fight
        /// by the game's own predicate (the snapshot's "out" flag, <see cref="CombatEndRules.IsOutOfFight"/>: dead,
        /// dying, stable, unconscious, petrified or asleep). A snapshot without the flag falls back to its HP state and
        /// conditions. A missing snapshot is not "down" (false), so a trace defect fails the caller's check.
        /// </summary>
        public static bool IsDownSnapshot(JsonObj snap)
        {
            if (snap == null)
                return false;
            if (snap.Get("gone") is bool g && g)
                return true;
            if (snap.Get("out") is bool o)
                return o;
            object st = snap.Get("st");
            if (st is HPState s && (s == HPState.Dead || s == HPState.Dying || s == HPState.Stable || s == HPState.Unconscious))
                return true;
            if (snap.Get("conds") is List<string> conds)
                return conds.Contains(nameof(CombatConditionType.Unconscious))
                    || conds.Contains(nameof(CombatConditionType.Petrified))
                    || conds.Contains(nameof(CombatConditionType.Asleep));
            return false;
        }

        /// <summary>
        /// Combat-end policy (owner decision 2026-10-07): the game's own predicate,
        /// <see cref="CombatEndRules.IsOutOfFight"/> (dead, dying or unconscious, petrified and asleep included,
        /// regeneration and fast healing too; a disabled creature is still in), so the harness and
        /// GameManager.EvaluateCombatEnd agree. The predicate cases are pinned independently by CombatEndRulesTests.
        /// </summary>
        public static bool IsOutOfFight(CharacterController c) => CombatEndRules.IsOutOfFight(c);

        private static bool IsActive(CharacterController c) => CombatEndRules.IsActiveCombatant(c);

        /// <summary>
        /// For each side, whether it has any active member and whether every active member is out
        /// (<see cref="GameManager.GetCombatEndSides"/>, the counts GameManager.EvaluateCombatEnd uses, including a side
        /// that had members earlier in the combat and has none left), plus a per-actor detail.
        /// </summary>
        public void SideState(out bool playersOut, out bool enemiesOut, out string detail)
        {
            List<CharacterController> all = _gm.GetCombatantsForRules();
            CombatEndRules.SideCounts sides = _gm.GetCombatEndSides();
            var parts = new List<string>();
            foreach (CharacterController c in all)
            {
                if (!IsActive(c) || c.Team == CharacterTeam.Neutral)
                    continue;
                parts.Add(_job.Trace.KeyOf(c) + "=" + c.Stats.CurrentHP + "/" + c.CurrentHPState);
            }
            playersOut = sides.PlayersOut;
            enemiesOut = sides.EnemiesOut;
            detail = "players " + sides.PlayersIn + "/" + sides.PlayersAll + " in, enemies " + sides.EnemiesIn + "/" + sides.EnemiesAll + " in: " + string.Join(", ", parts);
        }

        private void Violation(string inv, string detail, CharacterController actor = null)
        {
            _job.AddViolation(inv, detail, actor != null ? _job.Trace.KeyOf(actor) : null);
        }

        // ── Turn structure, snapshots ───────────────────────────────────

        public void OnNewRound(int round)
        {
            if (round < _lastRound)
                Violation(TurnStructure, "round went from " + _lastRound + " to " + round);
            _lastRound = round;

            if (round > _job.MaxRounds && !_job.Decided)
                _job.Decide(Outcome.Stalemate, "round " + round + " exceeds MaxRounds " + _job.MaxRounds, haltNow: false);
        }

        public void OnTurnStart(CharacterController a, List<JsonObj> snaps, bool resumesDelayedTurn = false)
        {
            // Skip-chain guard (CORE-012): turns start synchronously inside each other.
            if (_turnStartsFrame != Time.frameCount)
            {
                _turnStartsFrame = Time.frameCount;
                _turnStartsInFrame = 0;
            }
            _turnStartsInFrame++;
            int limit = 3 * Math.Max(1, _job.InitiativeCount);
            if (_turnStartsInFrame > limit && !_job.Decided)
            {
                _job.Decide(Outcome.SkipChainRunaway, _turnStartsInFrame + " turn starts in one frame (limit " + limit + ")", haltNow: true);
                return;
            }

            // A creature that left play during its own turn (a summon slain on it, CRE-312) publishes no turn_end: its turn
            // closed when it left, also when the next turn starts in the same frame, before Unity destroys it (so the
            // check reads IsRemovedFromPlay, not only Unity's destroyed-object null).
            if (_openTurn != null && !_openTurn.IsRemovedFromPlay)
                Violation(TurnStructure, "turn_start for " + _job.Trace.KeyOf(a) + " while " + _job.Trace.KeyOf(_openTurn) + "'s turn is still open", a);
            _openTurn = a;
            _ownMoveSquares = 0;
            _movesSinceAction = 0;
            _aooSinceTurn[a] = 0;
            _speedSquaresAtTurnStart[a] = a.Stats != null ? Math.Max(0, a.Stats.EffectiveSpeedFeet / 5) : 0;
            // Disabled, staggered or slowed when the turn starts (CharacterController.RefreshActionLimits; the flag is
            // read again at turn end only if it was already set here, so a creature dropped to 0 HP mid-charge is not
            // flagged). Nauseated likewise for the move-only limit. The turn_start event fires in GameManager.OnTurnStarted
            // before BeginCombatantTurn runs StartNewTurn for every creature (batch 12 step 6), so these are the limits the
            // conditions set (ConditionManager refreshes them on every change), not yet this turn's reset.
            // A surprise-round turn is limited to a single action too (combat basics step 22c, PHB p.137-138); its flag is set
            // by this turn's reset, after this event, so the round is read here.
            _singleActionAtTurnStart = (a.Actions != null && a.Actions.SingleActionOnly) || _gm.IsSurpriseRound;
            _moveOnlyAtTurnStart = a.Actions != null && a.Actions.MoveActionOnly;
            // An unaware creature has no turn in the surprise round (PHB p.138, R7).
            if (_gm.IsSurprised(a))
                Violation(TurnStructure, _job.Trace.KeyOf(a) + " was unaware at the battle start but has a turn in the surprise round", a);

            int round = _gm.CurrentRound;
            // A delayed turn resumed in the round it was begun is the rest of that turn (combat basics step 15).
            if (!resumesDelayedTurn && _lastTurnRound.TryGetValue(a, out int last) && last == round)
                Violation(TurnStructure, _job.Trace.KeyOf(a) + " has a second turn in round " + round, a);
            _lastTurnRound[a] = round;

            if (a.IsDead || (a.Stats != null && a.Stats.IsDead))
                Violation(TurnStructure, "turn_start for dead " + _job.Trace.KeyOf(a), a);

            CheckState("turn_start");
        }

        public void OnTurnEnd(CharacterController a, TraceEvent ev)
        {
            if (_openTurn != a)
                Violation(TurnStructure, "turn_end for " + _job.Trace.KeyOf(a) + " but the open turn is " + (_openTurn != null ? _job.Trace.KeyOf(_openTurn) : "none"), a);
            _openTurn = null;

            ActionEconomy act = a.Actions;
            if (act != null)
            {
                // A disabled or staggered creature may take only a move or a standard action (PHB p.145-146).
                // A slowed creature likewise (PHB p.280); a nauseated one takes only a move action (PHB p.310).
                if (_singleActionAtTurnStart && act.SingleActionOnly && act.FullRoundActionUsed)
                    Violation(Econ, _job.Trace.KeyOf(a) + " took a full-round action while limited to a single action", a);
                if (_moveOnlyAtTurnStart && act.MoveActionOnly && (act.StandardActionUsed || act.FullRoundActionUsed))
                    Violation(Econ, _job.Trace.KeyOf(a) + " took a standard or full-round action while limited to a move action", a);
                // No 5-ft step in a round with other movement, either way round (PHB p.144). The step itself is a
                // "reposition" event, not own movement; CharacterController.HasTakenFiveFootStep records it (ActionEconomy's
                // HasMoved5Ft is never set). Batch 12 step 22, GRID-019.
                // _ownMoveSquares counts only move and path-move events: the NPC executors. A Ui actor's own moves
                // (GameManager.ExecuteMovement) trace as path-reposition, so this and the speed check below miss them.
                if ((act.HasMoved5Ft || a.HasTakenFiveFootStep) && _ownMoveSquares > 0)
                    Violation(Econ, _job.Trace.KeyOf(a) + " took a 5-ft step and moved " + _ownMoveSquares + " squares", a);
            }
            _speedSquaresAtTurnStart.TryGetValue(a, out int speed);
            if (speed > 0 && _ownMoveSquares > 4 * speed)
                Violation(Econ, _job.Trace.KeyOf(a) + " moved " + _ownMoveSquares + " squares with speed " + speed, a);

            CheckState("turn_end");
            CheckHookErrors();

            // Combat end: a side out with no CombatOver by the end of the turn in which it went out.
            if (!_job.Decided && _gm.CurrentPhase != GameManager.TurnPhase.CombatOver)
            {
                SideState(out bool playersOut, out bool enemiesOut, out string detail);
                if (playersOut || enemiesOut)
                {
                    bool victory = enemiesOut && !playersOut;
                    // The game checks the same predicate at every turn boundary (GameManager.EvaluateCombatEnd from
                    // NextInitiativeTurn), so a side out at the end of a turn without CombatOver is a missed check.
                    Violation(CombatEndDetected, (victory ? "victory" : "defeat") + " side out but the game did not end combat: " + detail);
                    _job.Decide(victory ? Outcome.VictoryUndetected : Outcome.DefeatUndetected, detail, haltNow: false);
                }
            }
        }

        /// <summary>
        /// Trace hook for the Pinned condition. The pinner is linked before the condition is applied, and the condition
        /// is removed while the grapple link still exists, so an ended pin is only resolved at the next check.
        /// </summary>
        public void OnPinChanged(CharacterController pinned, bool added)
        {
            if (pinned == null)
                return;
            if (added)
            {
                CharacterController pinner = null;
                try { pinner = pinned.GetPinnedBy(); } catch (Exception) { }
                if (pinner != null)
                    _pinnedBy[pinned] = pinner;
                return;
            }
            if (_pinnedBy.TryGetValue(pinned, out CharacterController by))
            {
                _pinnedBy.Remove(pinned);
                _pinsEnded.Add((pinned, by));
            }
        }

        /// <summary>
        /// An ended pin after which neither creature grapples and both still share a square was a release (CMB-089):
        /// record the allowance. A pin that lapsed, was renewed or was escaped leaves the grapple on, so it grants none.
        /// </summary>
        private void ResolveEndedPins()
        {
            if (_pinsEnded.Count == 0)
                return;
            foreach ((CharacterController a, CharacterController b) in _pinsEnded)
            {
                if (a == null || b == null || a.Stats == null || b.Stats == null)
                    continue;
                if (SafeGrappling(a) || SafeGrappling(b) || !SpacesOverlap(a, b))
                    continue;
                _grappleSharedSquares[(a, b)] = (a.GridPosition, b.GridPosition);
                _grappleSharedSquares[(b, a)] = (b.GridPosition, a.GridPosition);
            }
            _pinsEnded.Clear();
        }

        /// <summary>
        /// An Improved Grab hold with one body part (MM p.310: the holder pulls the held creature into its space) that has
        /// ended with both creatures free and still in one square was let go (CMB-163): as after a pin release, they may
        /// share that square until one moves out. Holds are sampled at every check.
        /// </summary>
        private void ResolveEndedHolds()
        {
            var current = new Dictionary<CharacterController, CharacterController>();
            foreach (CharacterController c in _job.Trace.KnownActors)
            {
                if (c == null || c.Stats == null)
                    continue;
                try
                {
                    if (c.TryGetImprovedGrabHold(out CharacterController held, out _) && held != null)
                        current[c] = held;
                }
                catch (Exception) { }
            }

            foreach (KeyValuePair<CharacterController, CharacterController> hold in _holds)
            {
                CharacterController a = hold.Key, b = hold.Value;
                if (current.TryGetValue(a, out CharacterController still) && still == b)
                    continue;
                if (a == null || b == null || a.Stats == null || b.Stats == null)
                    continue;
                if (SafeGrappling(a) || SafeGrappling(b) || !SpacesOverlap(a, b))
                    continue;
                _grappleSharedSquares[(a, b)] = (a.GridPosition, b.GridPosition);
                _grappleSharedSquares[(b, a)] = (b.GridPosition, a.GridPosition);
            }
            _holds = current;
        }

        private Dictionary<CharacterController, CharacterController> _holds = new Dictionary<CharacterController, CharacterController>();

        /// <summary>
        /// A grapple (the grappler moved into its opponent's space, PHB p.156 step 4) that has ended with both creatures free
        /// and still in one square, for any reason (an opponent knocked unconscious, an escape that left them together):
        /// as after a pin release, they may share that square until one moves out (PHB p.148 lets no one end a move there,
        /// but neither moved). Grapple pairs are sampled at every check (combat basics step 22c's review: soak seed 33's
        /// mimic and the rogue it grappled, unconscious, then healed in the shared square).
        /// </summary>
        private void ResolveEndedGrapples()
        {
            var current = new HashSet<(CharacterController, CharacterController)>();
            foreach (CharacterController c in _job.Trace.KnownActors)
            {
                if (c == null || c.Stats == null || !SafeGrappling(c))
                    continue;
                List<CharacterController> opponents = null;
                try { c.TryGetActiveGrappleOpponents(out opponents); } catch (Exception) { opponents = null; }
                if (opponents == null)
                    continue;
                foreach (CharacterController o in opponents)
                    if (o != null)
                        current.Add((c, o));
            }

            foreach ((CharacterController a, CharacterController b) in _grapplePairs)
            {
                if (current.Contains((a, b)) || a == null || b == null || a.Stats == null || b.Stats == null)
                    continue;
                if (SafeGrappling(a) || SafeGrappling(b) || !SpacesOverlap(a, b))
                    continue;
                _grappleSharedSquares[(a, b)] = (a.GridPosition, b.GridPosition);
                _grappleSharedSquares[(b, a)] = (b.GridPosition, a.GridPosition);
            }
            _grapplePairs = current;
        }

        private HashSet<(CharacterController, CharacterController)> _grapplePairs = new HashSet<(CharacterController, CharacterController)>();

        /// <summary>True when <paramref name="a"/> and <paramref name="b"/> still stand where a pin release or an ended grapple or hold left them.</summary>
        private bool InSquareLeftByGrapple(CharacterController a, CharacterController b)
            => _grappleSharedSquares.TryGetValue((a, b), out (Vector2Int, Vector2Int) at) && at == (a.GridPosition, b.GridPosition);

        private static bool SpacesOverlap(CharacterController a, CharacterController b)
            => a.GetOccupiedSquares().Intersect(b.GetOccupiedSquares()).Any();

        /// <summary>True when <paramref name="a"/> and <paramref name="b"/> are in one grapple or hold, so they share a space rightly (PHB p.156, MM p.310).</summary>
        private static bool InOneGrapple(CharacterController a, CharacterController b)
        {
            try { return a.TryGetActiveGrappleOpponents(out List<CharacterController> partners) && partners.Contains(b); } catch (Exception) { return false; }
        }

        private void CheckState(string when)
        {
            ResolveEndedPins();
            ResolveEndedHolds();
            ResolveEndedGrapples();
            SquareGrid grid = _gm.Grid;
            var bySquare = new Dictionary<Vector2Int, List<CharacterController>>();
            foreach (CharacterController c in _job.Trace.KnownActors)
            {
                if (!IsActive(c))
                    continue;
                string key = _job.Trace.KeyOf(c);
                CharacterStats s = c.Stats;

                // hp-bounds
                if (s.CurrentHP > s.TotalMaxHP + Math.Max(0, s.TempHP))
                    Violation(HpBounds, when + ": " + key + " HP " + s.CurrentHP + " above max " + s.TotalMaxHP + " + temp " + s.TempHP, c);
                string stateProblem = HpStateProblem(c);
                if (stateProblem != null)
                    Violation(HpBounds, when + ": " + key + " " + stateProblem, c);

                // team-stable
                if (_team.TryGetValue(c, out CharacterTeam team) && team != c.Team
                    && !c.HasCondition(CombatConditionType.Charmed) && !c.HasCondition(CombatConditionType.Commanded))
                    Violation(TeamStable, when + ": " + key + " changed team " + team + " -> " + c.Team + " with no charm", c);

                // grid
                if (c.IsDead || s.IsDead)
                    continue;
                if (grid != null)
                {
                    if (!grid.IsValidPosition(c.GridPosition))
                    {
                        Violation(GridInv, when + ": " + key + " is off the grid at " + c.GridPosition, c);
                        continue;
                    }
                    SquareCell cell = grid.GetCell(c.GridPosition);
                    if (cell != null && !cell.ContainsOccupant(c))
                        Violation(GridInv, when + ": " + key + " at " + c.GridPosition + " is not in that square's occupancy", c);
                }
                // Grapple opponents stay together: a grappling creature takes no ordinary movement (PHB p.156) and the
                // grapple's own move drags its opponents along (PHB p.157). Natural reach is allowed for a holder at reach.
                if (SafeGrappling(c))
                {
                    List<CharacterController> opponents = null;
                    try { c.TryGetActiveGrappleOpponents(out opponents); } catch (Exception) { opponents = null; }
                    if (opponents != null)
                        foreach (CharacterController o in opponents)
                        {
                            if (o == null || o.Stats == null || !IsActive(o) || o.IsDead || o.Stats.IsDead)
                                continue;
                            int apart = c.GetMinimumDistanceToTarget(o, chebyshev: true);
                            int allowedApart = Math.Max(1, Math.Max(c.Stats.GetNaturalReachSquares(), o.Stats.GetNaturalReachSquares()));
                            if (apart > allowedApart)
                                Violation(GridInv, when + ": grapple opponents " + key + " and " + _job.Trace.KeyOf(o) + " are " + apart + " squares apart", c);
                        }
                }
                // Every square of the space, so a big creature's partial overlap counts too (GRID-029).
                var met = new HashSet<CharacterController>();
                foreach (Vector2Int square in c.GetOccupiedSquares())
                {
                    if (!bySquare.TryGetValue(square, out List<CharacterController> there))
                        bySquare[square] = there = new List<CharacterController>();
                    met.UnionWith(there);
                    there.Add(c);
                }
                foreach (CharacterController other in met)
                {
                    // The creatures of one grapple share a space (PHB p.156), and two creatures whose grapple a pin release ended
                    // stay in that square until one moves out (PHB p.157, CMB-089, CMB-122). A creature may end its
                    // move in a helpless creature's square (PHB p.148, Ending Your Movement). A swarm can occupy the
                    // same space as a creature of any size (MM p.237 and p.316, the swarm subtype). Two creatures whose
                    // spaces do not meet in height share the square (batch 16 step 7, DR7: a flier above another creature).
                    bool allowed = InOneGrapple(c, other) || InSquareLeftByGrapple(c, other)
                        || IsHelpless(c) || IsHelpless(other)
                        || (c.Stats != null && c.Stats.IsSwarm) || (other.Stats != null && other.Stats.IsSwarm)
                        || VerticalGeometry.VerticalGapSquares(c, other) > 0;
                    if (!allowed)
                        Violation(GridInv, when + ": " + key + " and " + _job.Trace.KeyOf(other) + " share a square, at " + c.GridPosition + " and " + other.GridPosition, c);
                }
            }
        }

        private static bool IsHelpless(CharacterController c)
            => IsDown(c) || c.HasCondition(CombatConditionType.Helpless) || c.HasCondition(CombatConditionType.Paralyzed);

        private static bool SafeGrappling(CharacterController c)
        {
            try { return c.IsGrappling(); } catch (Exception) { return false; }
        }

        /// <summary>Null when the HP state agrees with HP (CharacterController.DetermineStateFromHPTransition), else the problem.</summary>
        private static string HpStateProblem(CharacterController c)
        {
            int hp = c.Stats.CurrentHP;
            HPState st = c.CurrentHPState;
            if (st == HPState.Dead)
                return null; // death effects may kill above -10
            if (hp <= -10)
                return "HP " + hp + " but state " + st;
            if (hp < 0 && st != HPState.Dying && st != HPState.Stable && st != HPState.Disabled)
                return "HP " + hp + " but state " + st;
            if (hp == 0 && st != HPState.Disabled && st != HPState.Unconscious)
                return "HP 0 but state " + st;
            if (hp > 0 && st != HPState.Healthy && st != HPState.Staggered && st != HPState.Unconscious)
                return "HP " + hp + " but state " + st;
            return null;
        }

        // ── Actions ─────────────────────────────────────────────────────

        public void OnAttack(CharacterController attacker, TraceEvent ev)
        {
            _movesSinceAction = 0;
            string key = ev.Str("attacker");
            if (ev.Bool("attackerDown"))
                Violation(NoActWhenDown, key + " attacked while down", attacker);

            int die = ev.Int("die");
            if (die <= 0)
                return; // no attack roll (automatic hit or a non-roll path)
            int total = ev.Int("total");
            int ac = ev.Int("ac");
            bool hit = ev.Bool("hit");
            int flankBonus = ev.Int("flankBonus");
            if (flankBonus != 0 && flankBonus != 2)
                Violation(AttackMath, key + " flanking bonus " + flankBonus + " (PHB p.153: +2)", attacker);
            if (ev.Bool("nat1") && hit)
                Violation(AttackMath, key + " hit on a natural 1 (PHB p.134)", attacker);
            // Concealment, a protection barrier and Deflect Arrows (PHB p.93) all turn a hit into a miss.
            bool excused = ev.Bool("conceal") || ev.Bool("barrier") || ev.Bool("deflected");
            // Nobody was in the square (DMG p.295): there is no Armor Class to compare with, and no hit.
            if (ev.Bool("empty"))
            {
                if (hit)
                    Violation(AttackMath, key + " hit in a square where nobody is", attacker);
                return;
            }
            // An attack on a Mirror Image image (PHB p.254) never hits the target: its roll decides only the image.
            if (ev.Bool("mirrorImage"))
            {
                bool struck = ev.Bool("imageStruck");
                if (struck != ((total >= ac || ev.Bool("nat20")) && !ev.Bool("nat1")))
                    Violation(AttackMath, key + " Mirror Image roll " + total + " against image AC " + ac + " but struck=" + struck, attacker);
                return;
            }
            if (hit && total < ac && !ev.Bool("nat20"))
                Violation(AttackMath, key + " hit with " + total + " against AC " + ac + " (die " + die + ")", attacker);
            if (!hit && total >= ac && !ev.Bool("nat1") && !excused)
                Violation(AttackMath, key + " missed with " + total + " against AC " + ac + " (die " + die + ")", attacker);
        }

        public void OnAoO(CharacterController threatener, TraceEvent ev)
        {
            _movesSinceAction = 0;
            string key = ev.Str("by");
            if (threatener == null || threatener.Stats == null)
                return;
            _aooSinceTurn.TryGetValue(threatener, out int n);
            n++;
            _aooSinceTurn[threatener] = n;
            // One AoO per round, more with Combat Reflexes (PHB p.92, p.137); the count resets on the threatener's turn.
            int budget = 1 + (threatener.Stats.HasFeat("Combat Reflexes") ? Math.Max(0, threatener.Stats.DEXMod) : 0);
            if (n > budget)
                Violation(AoOBudget, key + " made " + n + " AoOs since its last turn (budget " + budget + ")", threatener);
        }

        public void OnActed(CharacterController actor, TraceEvent ev, string what)
        {
            ResolveEndedPins();
            if (ev.Bool("attackerDown"))
                Violation(NoActWhenDown, _job.Trace.KeyOf(actor) + " resolved a " + what + " while down", actor);

            // The bull rush follow goes through MoveToCell with markAsMoved, so it arrives as ordinary 'move' events
            // before the maneuver event. It is part of the maneuver, not the actor's own movement (PHB p.154 limits
            // the follow only by normal movement; whether it ends a 5-ft step is not settled RAW), so take back the
            // squares moved since the actor's last action or AoO. This can also take back a move made just before an
            // Improved Bull Rush with no AoO, so the econ squares stay a lower bound. An overrun's squares are its move
            // action's own (GameManager.RunOverrunMove, batch 12 step 20) and count.
            object type = ev.Get("type");
            if (actor == _openTurn && type is SpecialAttackType t
                && (t == SpecialAttackType.BullRushAttack || t == SpecialAttackType.BullRushCharge))
                _ownMoveSquares = Math.Max(0, _ownMoveSquares - _movesSinceAction);
            _movesSinceAction = 0;
        }

        public void OnMove(CharacterController mover, TraceEvent ev)
        {
            // A creature that left the square a pin release left it in loses that allowance; coming back is a new move.
            ResolveEndedPins();
            if (mover != null && _grappleSharedSquares.Count > 0)
            {
                var stale = new List<(CharacterController, CharacterController)>();
                foreach (KeyValuePair<(CharacterController, CharacterController), (Vector2Int, Vector2Int)> kv in _grappleSharedSquares)
                    if ((kv.Key.Item1 == mover && kv.Value.Item1 != mover.GridPosition) || (kv.Key.Item2 == mover && kv.Value.Item2 != mover.GridPosition))
                        stale.Add(kv.Key);
                foreach ((CharacterController, CharacterController) k in stale)
                    _grappleSharedSquares.Remove(k);
            }
            string type = ev.Str("type");
            bool own = type == "move" || type == "path-move";
            if (!own)
                return;
            int sq = ev.Int("sq");
            if (mover == _openTurn)
            {
                _ownMoveSquares += sq;
                _movesSinceAction += sq;
            }
            // A prone creature can only crawl 5 ft as a move action (PHB p.143, CMB-074).
            if (ev.Bool("prone") && sq > 1)
                Violation(ProneMove, _job.Trace.KeyOf(mover) + " moved " + sq + " squares while prone", mover);
        }

        // ── Combat end, phase ───────────────────────────────────────────

        public void OnPhaseChanged(GameManager.TurnPhase from, GameManager.TurnPhase to, List<string> by)
        {
            if (from == GameManager.TurnPhase.CombatOver && to != GameManager.TurnPhase.CombatOver && _job.CombatOverSeen)
                Violation(PhaseAfterCombatOver, "phase " + from + " -> " + to + " after the game ended combat");

            if (to != GameManager.TurnPhase.CombatOver || !_job.Started)
                return;
            _job.CombatOverSeen = true;
            if (_job.Decided)
                return;

            SideState(out bool playersOut, out bool enemiesOut, out string detail);
            string byText = by != null ? string.Join(" < ", by) : "";
            Outcome outcome;
            if (enemiesOut && !playersOut)
                outcome = Outcome.Victory;
            else if (playersOut && !enemiesOut)
                outcome = Outcome.Defeat;
            else if (playersOut)
            {
                // Both sides out at once: the game rolls out the PCs' dying and decides (owner interpretation 2026-10-11,
                // CORE-038), so the outcome is the one it declared (HandleCombatVictoryDetected or ...DefeatDetected).
                outcome = DeclaredOutcome(by, byText);
            }
            else
            {
                outcome = DeclaredOutcome(by, byText);
                Violation(CombatEndEarly, (outcome == Outcome.Victory ? "victory" : "defeat") + " declared by " + byText + " while both sides have creatures in the fight: " + detail);
            }
            _job.Decide(outcome, "CombatOver by " + byText, haltNow: false);
        }

        /// <summary>
        /// The outcome the game declared when it set CombatOver: the nearest of its victory or defeat handler frames in
        /// <paramref name="by"/> (a caller name such as CheckCombatVictory further up does not count). Without a handler
        /// frame, the old guess from the whole frame text.
        /// </summary>
        private static Outcome DeclaredOutcome(List<string> by, string byText)
        {
            if (by != null)
            {
                foreach (string frame in by)
                {
                    if (frame == "HandleCombatVictoryDetected")
                        return Outcome.Victory;
                    if (frame == "HandleCombatDefeatDetected")
                        return Outcome.Defeat;
                }
            }
            return byText.IndexOf("Victory", StringComparison.Ordinal) >= 0 ? Outcome.Victory : Outcome.Defeat;
        }

        // ── Logs, hooks, watchdog ───────────────────────────────────────

        /// <summary>
        /// Where a logged error or exception came from, by its stack trace: "harness" (a frame in the scenario
        /// harness or ScenarioHooks; a throwing hook handler is already a hook-error), "game" (a frame elsewhere
        /// under Assets/Scripts), or "foreign" (no project frame: editor windows, the agent's MCP CommandScripts).
        /// An empty stack trace cannot be placed and counts as "game".
        /// </summary>
        public static string LogOrigin(string stackTrace)
        {
            if (string.IsNullOrEmpty(stackTrace))
                return "game";
            string st = stackTrace.Replace('\\', '/');
            if (st.IndexOf("Assets/Scripts/Tests/Scenarios/", StringComparison.Ordinal) >= 0
                || st.IndexOf("Assets/Scripts/_Core/ScenarioHooks.cs", StringComparison.Ordinal) >= 0)
                return "harness";
            if (st.IndexOf("Assets/Scripts/", StringComparison.Ordinal) >= 0)
                return "game";
            return "foreign";
        }

        public void OnLogMessage(string condition, string stackTrace, LogType type)
        {
            string origin = LogOrigin(stackTrace);
            if (origin != "game")
            {
                // Not game code: never a violation or an Exception ending (a typo in a Poll script must not cost the session).
                if (_job.Notes.Count < 50)
                    _job.Notes.Add(origin + " " + type.ToString().ToLowerInvariant() + " (not counted): " + FirstLine(condition));
                return;
            }
            if (type == LogType.Exception)
            {
                string first = FirstLine(condition);
                Violation(NoErrors, "exception: " + first + " | " + FirstLine(stackTrace));
                if (!_job.Decided)
                    _job.Decide(Outcome.Exception, first, haltNow: false); // halted by the runner next frame: halting inside a log callback is unsafe
            }
            else if (type == LogType.Error || type == LogType.Assert)
            {
                Violation(NoErrors, "error: " + FirstLine(condition));
            }
        }

        private static string FirstLine(string s)
        {
            if (string.IsNullOrEmpty(s))
                return "";
            int nl = s.IndexOf('\n');
            string line = nl >= 0 ? s.Substring(0, nl) : s;
            return line.Length > 300 ? line.Substring(0, 300) : line;
        }

        /// <summary>A per-cast context stack fault reported by the game (ScenarioHooks.CastStackViolation).</summary>
        public void OnCastStackViolation(string detail) => Violation(CastStack, detail);

        public void CheckHookErrors()
        {
            while (_hookErrorsSeen < ScenarioHooks.HookErrors.Count)
            {
                Violation(HookError, ScenarioHooks.HookErrors[_hookErrorsSeen]);
                _hookErrorsSeen++;
            }
        }

        /// <summary>Per-frame checks from the runner's monitor loop.</summary>
        public void Frame()
        {
            CheckHookErrors();
            if (_job.Decided)
                return;

            ScenarioTrace trace = _job.Trace;
            int idleFrames = Time.frameCount - trace.LastProgressFrame;
            float idleSeconds = Time.time - trace.LastProgressTime;
            if (idleFrames > SoftLockFrames && idleSeconds > SoftLockGameSeconds)
            {
                // The counts and the dump vary with timing, so they go in 'diag', which the trace hash leaves out.
                _job.Decide(Outcome.SoftLock, "no progress", haltNow: false,
                    diag: "no progress for " + idleFrames + " frames and " + idleSeconds.ToString("0") + " game-seconds; " + Diagnose());
                return;
            }

            if (Time.realtimeSinceStartup - _startRealtime > WallClockCapSeconds)
                _job.Decide(Outcome.Timeout, "wall-clock cap " + WallClockCapSeconds + " s", haltNow: false, diag: Diagnose());
        }

        /// <summary>What the game is waiting for: Harness_DumpState, the open prompt-like UI, and the last trace lines (also added to the job notes).</summary>
        public string Diagnose()
        {
            string state;
            try { state = _gm.Harness_DumpState(); } catch (Exception ex) { state = "DumpState threw " + ex.GetType().Name + ": " + ex.Message; }

            var open = new List<string>();
            try
            {
                foreach (Canvas canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
                {
                    foreach (Transform t in canvas.GetComponentsInChildren<Transform>(false))
                    {
                        string n = t.name;
                        if ((n.IndexOf("Prompt", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Dialog", StringComparison.OrdinalIgnoreCase) >= 0
                             || n.IndexOf("Confirm", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("Panel", StringComparison.OrdinalIgnoreCase) >= 0)
                            && !open.Contains(n) && open.Count < 30)
                            open.Add(n);
                    }
                }
            }
            catch (Exception ex)
            {
                open.Add("canvas scan threw " + ex.GetType().Name);
            }

            _job.Notes.Add("diagnosis: " + state);
            _job.Notes.Add("open UI: " + (open.Count > 0 ? string.Join(", ", open) : "none"));
            foreach (string line in _job.Trace.LastLines(20))
                _job.Notes.Add("trace: " + line);
            return state + " | open UI: " + (open.Count > 0 ? string.Join(", ", open) : "none");
        }
    }
}
#endif
