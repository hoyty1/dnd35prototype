using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DND35.AI.Knowledge;
using UnityEngine;
using DND35e.Identifiers;

public partial class GameManager
{
    private readonly List<FlamingSphereEntity> _activeFlamingSpheres = new List<FlamingSphereEntity>();
    private FlamingSphereEntity _selectedFlamingSphereForControl;

    public bool HasActiveFlamingSphere(CharacterController caster)
    {
        CleanupFlamingSpheres();
        return GetPrimaryFlamingSphereForCaster(caster) != null;
    }

    public bool CanControlFlamingSphere(CharacterController caster)
    {
        return CanControlFlamingSphere(caster, out _);
    }

    /// <summary>
    /// The PC panel's read of the shared rule (<see cref="CheckDirectSpellEffect"/> with no destination yet): whether
    /// <paramref name="caster"/> may direct its sphere now, and why not.
    /// </summary>
    public bool CanControlFlamingSphere(CharacterController caster, out string reason)
    {
        Legality legal = CheckDirectSpellEffect(caster, null);
        reason = legal.Ok ? string.Empty : legal.Reason;
        return legal.Ok;
    }

    /// <summary>
    /// Whether <paramref name="caster"/> has a spell effect of its own it could direct (an active Flaming Sphere), whatever
    /// its actions this turn: the catalog's DirectSpellEffect entry's availability (ActionDefinition.IsAvailableTo). Pure.
    /// </summary>
    internal bool HasDirectableSpellEffect(CharacterController caster)
        => FindPrimaryFlamingSphere(caster) != null;

    /// <summary>
    /// Whether <paramref name="caster"/> may direct its spell effect now (batch 15 step 14, R12), one rule for every
    /// creature (the PC button and the AI reach it through the catalog's DirectSpellEffectExecutor):
    /// - it has an active Flaming Sphere of its own (the only directable effect today);
    /// - not by a creature that can take no actions (ConditionRules.DeniesAllActions); not while nauseated (PHB p.310
    ///   glossary: a nauseated creature cannot concentrate on spells or do anything else requiring attention, and the
    ///   sphere moves only while its caster actively directs it, PHB p.232; delegated RAW reading 2026-11-30); not while
    ///   grappling (PHB p.156 lists what a grappler may do and directing a spell is not on it; delegated RAW reading
    ///   2026-11-30, the reading the dismissal of a spell, SPL-336, and total defense apply: directing is a Table 8-2 action
    ///   of its own, not the purely mental concentration a grappling caster may keep up);
    /// - once a round: a sphere that already moved, or stopped in a creature's space this round (PHB p.232: it stops moving
    ///   for the round; its creation on a creature counts, delegated RAW reading 2026-11-30), cannot move again;
    /// - directing it is a move action that does not provoke (PHB p.141 Table 8-2, direct or redirect an active spell;
    ///   PHB p.232): a move action left, or the standard action to convert (PHB p.141);
    /// - the sphere within the spell's range of the caster (PHB p.232: it winks out beyond it; <see cref="TryDirectSpellEffect"/>
    ///   ends a sphere found beyond it);
    /// - with <paramref name="destination"/>, a 30-ft. path for the sphere to that square, or to a square beside the
    ///   creature in it (<see cref="TryBuildFlamingSphereTravelPath"/>), and a ram of that creature the shared attack gate
    ///   allows (<see cref="CheckRamTarget"/>: not the caster's charmer, not a creature inside a Resilient Sphere).
    /// Pure: no log, no state change.
    /// </summary>
    internal Legality CheckDirectSpellEffect(CharacterController caster, Vector2Int? destination)
    {
        FlamingSphereEntity sphere = FindPrimaryFlamingSphere(caster);
        if (sphere == null)
            return Legality.Refused(LegalityBar.Resource, "No active sphere");
        Legality alive = ExecutorUtil.Alive(caster);
        if (!alive.Ok)
            return alive;
        if (caster.Actions == null)
            return Legality.Refused(LegalityBar.Target, "No actor");
        if (ConditionRules.DeniesAllActions(caster))
            return Legality.Refused(LegalityBar.Condition, "Cannot act");
        // Delegated RAW reading 2026-11-30 (batch 15 step 14 review): directing needs the caster's attention.
        if (caster.HasCondition(CombatConditionType.Nauseated))
            return Legality.Refused(LegalityBar.Condition, "Nauseated");
        // Delegated RAW reading 2026-11-30 (batch 15 step 14): not on PHB p.156's list of a grappler's actions.
        if (caster.IsGrappling())
            return Legality.Refused(LegalityBar.Condition, "Grappling");
        if (sphere.MovedThisTurn)
            return Legality.Refused(LegalityBar.Resource, "Already moved");
        if (!ActionCosts.CanAfford(caster, ActionCostType.Move))
            return Legality.Refused(LegalityBar.Action, "Move used");
        if (!IsFlamingSphereWithinRangeOfCaster(sphere, caster))
            return Legality.Refused(LegalityBar.Range, "Out of range");
        if (destination.HasValue)
        {
            if (!TryBuildFlamingSphereTravelPath(sphere, destination.Value, out _, out _))
                return Legality.Refused(LegalityBar.Terrain, "No path for the sphere to that square within 30 ft");
            foreach (CharacterController rammed in GetFlamingSphereVictims(destination.Value))
            {
                Legality ram = CheckRamTarget(caster, sphere, rammed);
                if (!ram.Ok)
                    return ram;
            }
        }
        return Legality.Allowed();
    }

    /// <summary>
    /// Whether <paramref name="caster"/>'s sphere may ram <paramref name="target"/> (batch 15 step 14 review): a ram puts
    /// the spell's damaging effect on the creature, so the shared attack gate's tests for a hostile spell apply, PC or NPC
    /// alike: a charmed caster makes no hostile spell on its charmer (PHB p.209; AttackLegality, the Charm bit), and
    /// nothing passes a Resilient Sphere's boundary (PHB p.258), so a creature inside one cannot be rammed (the sphere rolls
    /// outside it). A ward (Sanctuary) does not stop an effect spell and is not tested. Pure.
    /// </summary>
    internal Legality CheckRamTarget(CharacterController caster, FlamingSphereEntity sphere, CharacterController target)
    {
        if (caster == null || target == null || target == caster || sphere == null)
            return Legality.Allowed();
        if (ResilientSphereAreaEffect.IsCharacterInAnySphere(target))
            return Legality.Refused(LegalityBar.Target,
                $"{target.Stats.CharacterName} is inside a Resilient Sphere: nothing passes its boundary (PHB p.258)");
        return CheckRamCharm(caster, sphere, target);
    }

    /// <summary>The charm part of <see cref="CheckRamTarget"/>, all of it that a caster knows of a creature it does not see (batch 17 step 21). Pure.</summary>
    private static Legality CheckRamCharm(CharacterController caster, FlamingSphereEntity sphere, CharacterController target)
        => AttackLegality.Check(caster, target, DirectAttackKind.Spell, AttackIntent.ForSpell(sphere.SourceSpell), AttackLegalityChecks.Charm);

    /// <summary>
    /// Directs <paramref name="caster"/>'s sphere to <paramref name="destination"/> (batch 15 step 14, R12): the shared rule
    /// (<see cref="CheckDirectSpellEffect"/>), the move action paid (ActionCosts.TryPay; no AoO), the roll and the ram of the
    /// creatures in the destination square (<see cref="TryMoveFlamingSphere"/>), the end of the caster's Invisibility after a
    /// ram, then the combat-end check. False, with nothing else changed, when the rule refuses; a sphere found beyond the
    /// spell's range then winks out (PHB p.232).
    /// </summary>
    internal bool TryDirectSpellEffect(CharacterController caster, Vector2Int destination, out Legality refusal)
    {
        refusal = CheckDirectSpellEffect(caster, destination);
        if (!refusal.Ok)
        {
            if (refusal.Bar == LegalityBar.Range)
                EndDirectableEffectBeyondRange(caster);
            return false;
        }
        FlamingSphereEntity sphere = FindPrimaryFlamingSphere(caster);
        SpellData spell = sphere.SourceSpell;
        List<CharacterController> victims = GetFlamingSphereVictims(destination); // before the ram kills one
        if (!TryMoveFlamingSphere(caster, sphere, destination, consumeMoveAction: true, showLog: true, out CharacterController rammed))
        {
            refusal = Legality.Refused(LegalityBar.Terrain, "No path for the sphere to that square within 30 ft");
            return false;
        }
        // A ram puts the spell's effect on a foe, an attack for Invisibility (PHB p.245: any spell whose area or effect
        // includes a foe; delegated RAW reading 2026-11-30, batch 15 step 14 review), as the creation impact is (the cast
        // core's invisibility stage).
        if (rammed != null)
            BreakInvisibilityOnHostileSpellCast(caster, spell, rammed, victims);
        EvaluateCombatEnd("Flaming Sphere");
        return true;
    }

    /// <summary>
    /// The range rule of a directed effect (PHB p.232: a flaming sphere winks out if it exceeds the spell's range), one for
    /// every caster: ends <paramref name="caster"/>'s sphere when it is beyond the spell's range of it. Run when the caster
    /// would direct it (<see cref="TryDirectSpellEffect"/>, the PC's Control Flaming Sphere button, the AI's move after a
    /// standard action) and at the caster's turn start (<see cref="HandleFlamingSphereTurnStart"/>); a caster that walks out
    /// of range and back within one turn without trying to direct it keeps it (SPL-348). True when a sphere winked out.
    /// </summary>
    internal bool EndDirectableEffectBeyondRange(CharacterController caster)
    {
        FlamingSphereEntity sphere = FindPrimaryFlamingSphere(caster);
        if (sphere == null || caster == null || caster.Stats == null || IsFlamingSphereWithinRangeOfCaster(sphere, caster))
            return false;
        DissipateFlamingSphere(sphere, "Sphere exceeded maximum spell range.");
        return true;
    }

    /// <summary>One creature a directed sphere could ram now (<see cref="GetDirectSpellEffectRamsForAI"/>).</summary>
    internal readonly struct DirectEffectRam
    {
        public readonly CharacterController Target;
        /// <summary>The square to direct the sphere to (the target's own square: the sphere rams it from beside it).</summary>
        public readonly Vector2Int Destination;
        /// <summary>The square beside the target where the sphere stops (PHB p.232).</summary>
        public readonly Vector2Int EndCell;
        /// <summary>The end square is within the spell's range of the caster, so the sphere does not wink out after the ram.</summary>
        public readonly bool StaysInRange;
        /// <summary>Every creature the ram burns, <see cref="Target"/> included (GetFlamingSphereVictims).</summary>
        public readonly IReadOnlyList<CharacterController> Victims;

        public DirectEffectRam(CharacterController target, Vector2Int destination, Vector2Int endCell, bool staysInRange, IReadOnlyList<CharacterController> victims)
        {
            Victims = victims;
            Target = target;
            Destination = destination;
            EndCell = endCell;
            StaysInRange = staysInRange;
        }
    }

    /// <summary>
    /// The spell of <paramref name="caster"/>'s directable effect (its sphere's cast clone, metamagic included), or null.
    /// The AI values a ram with it (SpellValue.DirectedRamValue). Pure.
    /// </summary>
    internal SpellData GetDirectableEffectSpellForAI(CharacterController caster)
    {
        FlamingSphereEntity sphere = FindPrimaryFlamingSphere(caster);
        return sphere != null ? sphere.SourceSpell : null;
    }

    /// <summary>
    /// The living creatures that <paramref name="caster"/> knows of and its sphere could ram with one direction now, each where the caster has
    /// it (KnownSpaces; batch 17 step 21: one it does not see is gone for in its believed squares, and the answer is the same whether it is
    /// still there or not, <see cref="TryGetFlamingSphereWayAtUnseen"/>), in the field's order:
    /// empty when the shared rule refuses the direction (<see cref="CheckDirectSpellEffect"/>), and never a creature the
    /// ram gate refuses (<see cref="CheckRamTarget"/>: the caster's charmer, a creature it sees in a Resilient Sphere). Every square
    /// of a creature's space is tried as the destination, as a PC may click any of them; of the squares that would burn the
    /// same creatures the cheapest path is kept, so a big creature sharing one square with another is listed once with it
    /// and once alone, the cheaper first; a creature farther from the sphere than its move plus one square is skipped before any path
    /// search. For each, the square to direct it to, where it stops and whether it stays within the spell's range there.
    /// Which of them is worth it is the AI's choice (AIService.PlanDirectEffect). Pure: no dice, no log, no state change.
    /// </summary>
    internal List<DirectEffectRam> GetDirectSpellEffectRamsForAI(CharacterController caster)
    {
        var result = new List<DirectEffectRam>();
        if (!CheckDirectSpellEffect(caster, null).Ok)
            return result;
        FlamingSphereEntity sphere = FindPrimaryFlamingSphere(caster);
        int maxRange = Mathf.Max(1, sphere.MaxRangeSquares);
        int reach = Mathf.Max(1, sphere.MoveRangeSquares) + 1;
        var spaces = new KnownSpaces(caster);
        List<CharacterController> known = KnowledgeService.KnownTo(caster);
        List<CharacterController> hidden = known.FindAll(v => v != null && v.Stats != null && !v.Stats.IsDead && !spaces.IsSeen(v)); // none under open information
        foreach (CharacterController c in known)
        {
            if (c == null || c == caster || c.Stats == null || c.Stats.IsDead)
                continue;
            // The sphere rolls on the ground (PHB p.232): its square to the creature's nearest square, across heights
            // (batch 16 step 4, DR10).
            if (!spaces.TryGet(c, out CreatureLineOfEffect.Space there))
                continue;
            bool inView = spaces.IsSeen(c);
            int nearest = there.ReachSquaresTo(new CreatureLineOfEffect.Space(sphere.GridPosition, 1, 0, VerticalGeometry.FeetPerSquare));
            if (nearest > reach)
                continue;
            List<Vector2Int> squares = spaces.SquaresOf(c);
            if (!MayRam(c))
                continue;

            // One ram for each different group of creatures a square of its space would burn, by its cheapest path.
            var rams = new List<(DirectEffectRam ram, int cost)>();
            for (int i = 0; i < squares.Count; i++)
            {
                Vector2Int square = squares[i];
                List<CharacterController> burned = GetFlamingSphereVictims(square, v => known.Contains(v) && spaces.IsSeen(v));
                burned.AddRange(hidden.FindAll(v => spaces.TryGet(v, out CreatureLineOfEffect.Space at) && at.Contains(square)
                    && VerticalGeometry.VerticalGapSquares(at.BottomFeet, at.HeightFeet, there.BottomFeet, there.HeightFeet) == 0));
                if (!burned.Contains(c) || !burned.TrueForAll(MayRam))
                    continue;
                List<Vector2Int> path;
                if (inView ? !TryBuildFlamingSphereTravelPath(sphere, square, out path, out _) : !TryGetFlamingSphereWayAtUnseen(sphere, square, out path))
                    continue;
                int cost = SquareGridUtils.CalculatePathCost(sphere.GridPosition, path, ignoreDifficultTerrain: true);
                int same = rams.FindIndex(r => r.ram.Victims.Count == burned.Count && burned.TrueForAll(v => r.ram.Victims.Contains(v)));
                if (same >= 0 && cost >= rams[same].cost)
                    continue;
                Vector2Int end = path[path.Count - 1];
                // An unseen creature's square may be empty: then the sphere rolls into it and ends there.
                var ram = new DirectEffectRam(c, square, end, StaysInRange(end) && (inView || StaysInRange(square)), burned);
                if (same >= 0)
                    rams[same] = (ram, cost);
                else
                    rams.Add((ram, cost));
            }
            foreach ((DirectEffectRam ram, int cost) entry in rams.OrderBy(r => r.cost)) // stable: ties keep the squares' order
                result.Add(entry.ram);
        }
        return result;

        bool StaysInRange(Vector2Int at) => SquareGridUtils.GetDistance(caster.GridPosition, at) <= maxRange;
        bool MayRam(CharacterController v) => (spaces.IsSeen(v) ? CheckRamTarget(caster, sphere, v) : CheckRamCharm(caster, sphere, v)).Ok;
    }

    /// <summary>The caster's first active sphere, without the list cleanup (pure; <see cref="GetPrimaryFlamingSphereForCaster"/> cleans first).</summary>
    private FlamingSphereEntity FindPrimaryFlamingSphere(CharacterController caster)
    {
        if (caster == null)
            return null;
        for (int i = 0; i < _activeFlamingSpheres.Count; i++)
        {
            FlamingSphereEntity sphere = _activeFlamingSpheres[i];
            if (sphere != null && sphere.Caster == caster && sphere.RemainingRounds > 0)
                return sphere;
        }
        return null;
    }

    public void OnControlFlamingSphereButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null)
            return;

        EndDirectableEffectBeyondRange(pc);
        if (!CanControlFlamingSphere(pc, out string reason))
        {
            if (!string.IsNullOrWhiteSpace(reason))
                CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"Cannot control Flaming Sphere: {reason}."));
            ShowActionChoices();
            return;
        }

        BeginFlamingSphereControlSelection(pc);
    }

    public void HandleFlamingSphereTurnStart(CharacterController character)
    {
        CleanupFlamingSpheres();
        if (character == null)
            return;

        for (int i = _activeFlamingSpheres.Count - 1; i >= 0; i--)
        {
            FlamingSphereEntity sphere = _activeFlamingSpheres[i];
            if (sphere == null)
                continue;

            if (sphere.Caster == null || sphere.Caster == character)
            {
                sphere.RemainingRounds = Mathf.Max(0, sphere.RemainingRounds - 1);
                sphere.MovedThisTurn = false;
                sphere.WarnedNotMovedThisTurn = false;

                if (sphere.RemainingRounds <= 0)
                {
                    DissipateFlamingSphere(sphere, "Duration expired.");
                    continue;
                }
            }

            if (!IsFlamingSphereWithinRangeOfCaster(sphere, sphere.Caster))
            {
                DissipateFlamingSphere(sphere, "Sphere exceeded maximum spell range.");
            }
        }
    }

    public void WarnFlamingSphereNotMovedAtTurnEnd(CharacterController character)
    {
        if (character == null)
            return;

        CleanupFlamingSpheres();
        for (int i = 0; i < _activeFlamingSpheres.Count; i++)
        {
            FlamingSphereEntity sphere = _activeFlamingSpheres[i];
            if (sphere == null || sphere.Caster != character || sphere.RemainingRounds <= 0)
                continue;
            if (sphere.MovedThisTurn || sphere.WarnedNotMovedThisTurn)
                continue;

            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{character.Stats.CharacterName} ends turn without moving Flaming Sphere."));
            sphere.WarnedNotMovedThisTurn = true;
        }
    }

    private bool TryResolveFlamingSphereAoECast(CharacterController caster, SpellData spell, HashSet<Vector2Int> aoeCells, out string log)
    {
        log = string.Empty;
        if (caster == null || caster.Stats == null || spell == null)
            return false;
        if (!string.Equals(spell.SpellId, SpellNames.FLAMING_SPHERE, StringComparison.Ordinal))
            return false;

        CleanupFlamingSpheres();

        Vector2Int targetCell = caster.GridPosition;
        if (aoeCells != null && aoeCells.Count > 0)
        {
            int bestDist = int.MaxValue;
            foreach (Vector2Int cell in aoeCells)
            {
                int d = SquareGridUtils.GetDistance(caster.GridPosition, cell);
                if (d < bestDist)
                {
                    bestDist = d;
                    targetCell = cell;
                }
            }
        }

        int casterLevel = SpellCastingHelper.GetEffectiveCasterLevel(caster, spell);
        int durationRounds = SpellCastingHelper.CalculateDuration(spell, casterLevel);
        int maxRangeSquares = Mathf.Max(1, spell.GetRangeSquaresForCasterLevel(casterLevel));

        GameObject go = new GameObject($"FlamingSphere_{caster.Stats.CharacterName}");
        FlamingSphereEntity sphere = go.AddComponent<FlamingSphereEntity>();
        sphere.Initialize(caster, spell, targetCell, durationRounds, maxRangeSquares);
        _activeFlamingSpheres.Add(sphere);

        List<CharacterController> occupants = GetFlamingSphereVictims(targetCell);
        var impactLog = new StringBuilder();
        bool anyImpact = false;
        Vector2Int sphereFinalCell = targetCell;
        bool repositionedAfterInitialImpact = false;
        if (occupants.Count > 0)
        {
            // A sphere that enters a creature's space stops moving for the round (PHB p.232); its creation in a creature's
            // square, which the creation impact treats as entering it, counts (delegated RAW reading 2026-11-30, batch 15
            // step 14): it cannot be directed again until its caster's next turn, so it never rams twice in a round.
            sphere.MovedThisTurn = true;
            foreach (CharacterController occupant in occupants)
            {
                // A creature inside a globe of invulnerability that excludes the sphere takes no impact (PHB p.236; batch 11
                // step 11, SPL-141). The sphere's later rams are a persistent effect, not tested (SPL-141's open part).
                if (LesserGlobeOfInvulnerabilityAreaEffect.DoesAnyGlobeBlockSpell(spell, occupant, out LesserGlobeOfInvulnerabilityAreaEffect blockingGlobe))
                {
                    CastStageTrace.Mark(caster, spell, CastStageTrace.Globe, "blocked " + occupant.Stats.CharacterName);
                    impactLog.AppendLine($"  🛡 Initial impact: {occupant.Stats.CharacterName} is inside {LesserGlobeOfInvulnerabilityAreaEffect.DescribeBlock(blockingGlobe)}: no effect.");
                    continue;
                }
                SpellResult impactResult = ResolveFlamingSphereImpactDamage(caster, sphere, occupant, spell, "on creation");
                if (impactResult == null)
                    continue;
                anyImpact = true;
                impactLog.AppendLine($"  Initial impact: {occupant.Stats.CharacterName}");
                if (impactResult.RequiredSave)
                {
                    string saveOutcome = impactResult.SaveSucceeded ? "SUCCESS" : "FAIL";
                    impactLog.AppendLine($"    Reflex{PartyLog.Save(occupant, $"d20({impactResult.SaveRoll}) + {impactResult.SaveMod} = ", impactResult.SaveTotal, impactResult.SaveNaturalSuffix)} vs DC {impactResult.SaveDC} → {saveOutcome}");
                }
                impactLog.AppendLine($"    Damage: {impactResult.DamageDealt} fire");
                impactLog.AppendLine("    " + PartyLog.Hp(occupant, $"HP: {impactResult.TargetHPBefore} → {impactResult.TargetHPAfter}"));
            }

            if (TryGetInitialFlamingSphereAdjacentCellClosestToCaster(caster, targetCell, out Vector2Int adjacentCell))
            {
                sphere.SetGridPosition(adjacentCell);
                sphereFinalCell = adjacentCell;
                repositionedAfterInitialImpact = true;
            }
        }

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("═══════════════════════════════════");
        sb.AppendLine($"✨ {caster.Stats.CharacterName} casts Flaming Sphere!");
        sb.AppendLine($"  Sphere placed at ({targetCell.x}, {targetCell.y})");
        sb.AppendLine($"  Duration: {durationRounds} rounds");
        sb.AppendLine($"  Control: move action each turn, up to 30 ft");
        sb.AppendLine($"  Maximum tether range: {maxRangeSquares * 5} ft");

        if (impactLog.Length > 0)
        {
            sb.Append(impactLog);
            if (repositionedAfterInitialImpact)
                sb.AppendLine($"  Sphere settles on near side at ({sphereFinalCell.x}, {sphereFinalCell.y}).");
            else if (anyImpact)
                sb.AppendLine("  Sphere cannot move to an adjacent valid square and remains in the target square.");
        }
        else
        {
            sb.AppendLine("  No creature in target space on creation.");
        }

        sb.AppendLine($"  ⚠ Use Control Flaming Sphere (Move) before ending turn to reposition.");
        sb.Append("═══════════════════════════════════");
        log = sb.ToString();
        return true;
    }

    private void BeginFlamingSphereControlSelection(CharacterController caster)
    {
        FlamingSphereEntity sphere = GetPrimaryFlamingSphereForCaster(caster);
        if (sphere == null)
        {
            ShowActionChoices();
            return;
        }

        _selectedFlamingSphereForControl = sphere;
        CurrentSubPhase = PlayerSubPhase.SelectingFlamingSphereTarget;
        CombatUI?.SetActionButtonsVisible(false);

        Grid.ClearAllHighlights();
        _highlightedCells.Clear();
        _pathPreview?.HidePath();

        SquareCell originCell = Grid != null ? Grid.GetCell(sphere.GridPosition) : null;
        if (originCell != null)
        {
            originCell.SetHighlight(HighlightType.Selected);
            _highlightedCells.Add(originCell);
        }

        foreach (SquareCell gridCell in GetCellsInChebyshevRange(sphere.GridPosition, sphere.MoveRangeSquares, includeCenter: false))
        {
            if (gridCell == null)
                continue;

            if (!TryBuildFlamingSphereTravelPath(sphere, gridCell.Coords, out List<Vector2Int> previewPath, out _))
                continue;

            if (previewPath == null || previewPath.Count <= 0)
                continue;

            gridCell.SetHighlight(HighlightType.Move);
            if (!_highlightedCells.Contains(gridCell))
                _highlightedCells.Add(gridCell);
        }

        if (_highlightedCells.Count <= 1)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "No valid control destinations for Flaming Sphere."));
            CancelFlamingSphereControlSelection(showCancelLog: false);
            return;
        }

        CombatUI?.SetTurnIndicator($"FLAMING SPHERE: Select destination within 30 ft (6 squares). Right-click/ESC to cancel.");
    }

    private void HandleFlamingSphereControlClick(CharacterController caster, SquareCell cell)
    {
        FlamingSphereEntity sphere = _selectedFlamingSphereForControl;
        if (caster == null || sphere == null || cell == null)
        {
            CancelFlamingSphereControlSelection(showCancelLog: false);
            return;
        }

        if (!_highlightedCells.Contains(cell))
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", "Choose a highlighted destination for Flaming Sphere."));
            return;
        }

        if (cell.Coords == sphere.GridPosition)
        {
            CancelFlamingSphereControlSelection(showCancelLog: false);
            ShowActionChoices();
            return;
        }

        // The catalog's direct-spell-effect entry (batch 15 step 14, R12): the executor the AI runs too; the runner shows the
        // action panel after it, or the refusal's reason.
        _selectedFlamingSphereForControl = null;
        Grid.ClearAllHighlights();
        _highlightedCells.Clear();
        _pathPreview?.HidePath();
        _hoverMarker?.Hide();
        ActionContext direct = ActionContext.For(ActionIds.DirectSpellEffect, caster, ActorSource.Ui);
        direct.Cell = cell.Coords;
        // The creature in the square is the ram's target, so the legal set's charm bar sees it (PHB p.209).
        direct.Target = GetLivingCharacterAtCell(cell.Coords);
        RunPlayerAction(direct);
    }

    private void CancelFlamingSphereControlSelection(bool showCancelLog)
    {
        CharacterController caster = ActivePC;
        _selectedFlamingSphereForControl = null;
        Grid.ClearAllHighlights();
        _highlightedCells.Clear();
        _pathPreview?.HidePath();
        _hoverMarker?.Hide();

        if (showCancelLog && caster != null && caster.Stats != null)
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("↩", $"{caster.Stats.CharacterName} cancels Flaming Sphere control."));

        ShowActionChoices();
    }

    private bool TryMoveFlamingSphere(
        CharacterController caster,
        FlamingSphereEntity sphere,
        Vector2Int destination,
        bool consumeMoveAction,
        bool showLog,
        out CharacterController rammed)
    {
        rammed = null;
        if (caster == null || sphere == null)
            return false;

        if (consumeMoveAction)
        {
            if (!ActionCosts.CanAfford(caster, ActionCostType.Move))
                return false;
        }

        if (!IsFlamingSphereWithinRangeOfCaster(sphere, caster))
        {
            DissipateFlamingSphere(sphere, "Sphere exceeded maximum spell range.");
            return false;
        }

        if (!TryBuildFlamingSphereTravelPath(sphere, destination, out List<Vector2Int> travelPath, out CharacterController hitTarget))
            return false;

        if (travelPath == null || travelPath.Count <= 0)
            return false;

        List<CharacterController> victims = GetFlamingSphereVictims(destination);
        Vector2Int finalPos = travelPath[travelPath.Count - 1];
        sphere.SetGridPosition(finalPos);
        sphere.MovedThisTurn = true;
        sphere.WarnedNotMovedThisTurn = false;

        if (consumeMoveAction)
            ActionCosts.TryPay(caster, ActionCostType.Move); // the move action, else the standard converted (PHB p.141)

        if (showLog)
        {
            string who = caster.Stats != null ? caster.Stats.CharacterName : "Caster";
            CombatUI?.ShowCombatLog(CombatLogHelper.Damage("🔥", $"{who} rolls Flaming Sphere to ({finalPos.x}, {finalPos.y})."));
        }

        if (hitTarget != null)
        {
            rammed = hitTarget;
            foreach (CharacterController victim in victims)
                ResolveFlamingSphereImpactDamage(caster, sphere, victim, sphere.SourceSpell, "while moving");
        }

        if (!IsFlamingSphereWithinRangeOfCaster(sphere, caster))
        {
            DissipateFlamingSphere(sphere, "Sphere exceeded maximum spell range.");
        }

        UpdateAllStatsUI();
        return true;
    }

    private bool TryBuildFlamingSphereTravelPath(
        FlamingSphereEntity sphere,
        Vector2Int requestedDestination,
        out List<Vector2Int> path,
        out CharacterController hitTarget)
    {
        path = null;
        hitTarget = null;

        if (sphere == null || Grid == null)
            return false;

        Vector2Int start = sphere.GridPosition;
        if (requestedDestination == start)
            return false;

        CharacterController destinationOccupant = GetLivingCharacterAtCell(requestedDestination);
        int maxRange = Mathf.Max(1, sphere.MoveRangeSquares);

        if (destinationOccupant != null)
        {
            if (!TryGetBestFlamingSpherePathToAdjacentTarget(start, requestedDestination, maxRange, out path))
                return false;

            hitTarget = destinationOccupant;
            return path != null && path.Count > 0;
        }

        if (!TryGetBestFlamingSpherePath(start, requestedDestination, maxRange, out path))
            return false;

        return path != null && path.Count > 0;
    }

    /// <summary>
    /// The way of <paramref name="sphere"/> to the <paramref name="square"/> where its caster has a creature it does not see: to the square beside
    /// it, where the sphere stops if the creature is there (<see cref="TryBuildFlamingSphereTravelPath"/>), and only when the sphere could also
    /// roll on into the square within its move, in case nobody is. Who really stands in <paramref name="square"/> changes neither the
    /// answer nor the way, which would tell the caster (batch 17 step 21, R11). Pure.
    /// </summary>
    private bool TryGetFlamingSphereWayAtUnseen(FlamingSphereEntity sphere, Vector2Int square, out List<Vector2Int> path)
    {
        Vector2Int start = sphere.GridPosition;
        int maxRange = Mathf.Max(1, sphere.MoveRangeSquares);
        path = null;
        if (square == start || Grid.GetCell(square) == null || !TryGetBestFlamingSpherePathToAdjacentTarget(start, square, maxRange, out path, closed: square))
            return false;

        foreach (Vector2Int beside in SquareGridUtils.GetNeighbors(square))
        {
            var into = new List<Vector2Int>();
            if (beside != start)
            {
                if (Grid.GetCell(beside) == null || !TryGetBestFlamingSpherePath(start, beside, maxRange, out List<Vector2Int> way, closed: square))
                    continue;
                into.AddRange(way);
            }
            into.Add(square);
            if (SquareGridUtils.CalculatePathCost(start, into, ignoreDifficultTerrain: true) <= maxRange) // a barrier closes the last step too
                return true;
        }
        path = null;
        return false;
    }

    /// <summary>
    /// The sphere's cheapest path to <paramref name="destination"/>. <paramref name="closed"/>: a square it may not pass, whoever is there; the
    /// search goes through it only when there is no other way (it weighs as a threatened square), and such a path is refused.
    /// </summary>
    private bool TryGetBestFlamingSpherePath(Vector2Int start, Vector2Int destination, int maxRange, out List<Vector2Int> path, Vector2Int? closed = null)
    {
        path = null;

        AoOPathResult pathResult = Grid.FindPathAoOAware(
            start,
            destination,
            threatenedSquares: closed.HasValue ? new HashSet<Vector2Int> { closed.Value } : null,
            maxRange: maxRange,
            moverSizeSquares: 1,
            mover: null,
            allowThroughAllies: false,
            allowThroughEnemies: false,
            ignoreDifficultTerrain: true); // the sphere rolls its 30 ft whatever the footing (PHB p.232)

        if (!IsPathResultReachDestination(pathResult, destination))
            return false;

        if (closed.HasValue && pathResult.Path.Contains(closed.Value))
            return false;

        path = pathResult.Path;
        return path != null && path.Count > 0;
    }

    private bool TryGetBestFlamingSpherePathToAdjacentTarget(Vector2Int start, Vector2Int occupiedTargetCell, int maxRange, out List<Vector2Int> bestPath,
        Vector2Int? closed = null)
    {
        bestPath = null;
        int bestCost = int.MaxValue;
        int bestSteps = int.MaxValue;

        Vector2Int[] neighbors = SquareGridUtils.GetNeighbors(occupiedTargetCell);
        for (int i = 0; i < neighbors.Length; i++)
        {
            Vector2Int neighbor = neighbors[i];
            if (neighbor == start)
                continue;

            if (Grid.GetCell(neighbor) == null)
                continue;

            if (!TryGetBestFlamingSpherePath(start, neighbor, maxRange, out List<Vector2Int> candidatePath, closed))
                continue;

            int cost = SquareGridUtils.CalculatePathCost(start, candidatePath, ignoreDifficultTerrain: true);
            int steps = candidatePath != null ? candidatePath.Count : int.MaxValue;
            if (cost < bestCost || (cost == bestCost && steps < bestSteps))
            {
                bestCost = cost;
                bestSteps = steps;
                bestPath = candidatePath;
            }
        }

        return bestPath != null && bestPath.Count > 0;
    }

    private bool TryGetInitialFlamingSphereAdjacentCellClosestToCaster(CharacterController caster, Vector2Int occupiedTargetCell, out Vector2Int bestCell)
    {
        bestCell = occupiedTargetCell;
        if (caster == null || Grid == null)
            return false;

        Vector2Int[] neighbors = SquareGridUtils.GetNeighbors(occupiedTargetCell);
        bool found = false;
        float bestDistanceSq = float.MaxValue;

        for (int i = 0; i < neighbors.Length; i++)
        {
            Vector2Int neighbor = neighbors[i];
            if (Grid.GetCell(neighbor) == null)
                continue;

            if (!TryGetBestFlamingSpherePath(occupiedTargetCell, neighbor, 1, out List<Vector2Int> candidatePath))
                continue;

            if (candidatePath == null || candidatePath.Count == 0 || candidatePath[candidatePath.Count - 1] != neighbor)
                continue;

            float dx = neighbor.x - caster.GridPosition.x;
            float dy = neighbor.y - caster.GridPosition.y;
            float distanceSq = dx * dx + dy * dy;

            if (!found || distanceSq < bestDistanceSq)
            {
                found = true;
                bestDistanceSq = distanceSq;
                bestCell = neighbor;
            }
        }

        return found;
    }

    private static bool IsPathResultReachDestination(AoOPathResult pathResult, Vector2Int destination)
    {
        if (pathResult == null || pathResult.Path == null || pathResult.Path.Count == 0)
            return false;

        return pathResult.Path[pathResult.Path.Count - 1] == destination;
    }

    private SpellResult ResolveFlamingSphereImpactDamage(CharacterController caster, FlamingSphereEntity sphere, CharacterController target, SpellData spell, string context)
    {
        if (caster == null || target == null || spell == null || caster.Stats == null || target.Stats == null)
            return null;

        // The sphere's spell is the cast's clone, so every impact, the creation one and every later ram, takes the cast's
        // Empower and Maximize (SpellDiceRules; batch 11 step 19, SPL-038).
        SpellResult result = SpellCaster.Cast(spell, caster.Stats, target.Stats, SpellDiceRules.MetamagicOf(spell), false, false, caster, target);

        if (result != null)
        {
            if (result.RequiredSave)
            {
                string saveOutcome = result.SaveSucceeded ? "negates" : "fails";
                CombatUI?.ShowCombatLog(CombatLogHelper.Damage("🔥", $"Flaming Sphere hits {target.Stats.CharacterName} {context}: Reflex {saveOutcome} ({PartyLog.Save(target, string.Empty, $"d20 {result.SaveRoll} + {result.SaveMod} = ", $"{result.SaveTotal} ", result.SaveNaturalSuffix)}vs DC {result.SaveDC})."));
            }

            if (result.DamageDealt > 0)
            {
                CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"   {target.Stats.CharacterName} takes {result.DamageDealt} fire damage{PartyLog.Hp(target, $" ({result.TargetHPBefore} → {result.TargetHPAfter} HP)")}."));
                CheckConcentrationOnDamage(target, result.DamageDealt);
            }

            if (result.TargetKilled)
            {
                target.OnDeath();
                HandleSummonDeathCleanup(target);
                CombatUI?.ShowCombatLog(CombatLogHelper.Death("💀", $"{target.Stats.CharacterName} is slain by Flaming Sphere."));
            }
        }

        return result;
    }

    private FlamingSphereEntity GetPrimaryFlamingSphereForCaster(CharacterController caster)
    {
        if (caster == null)
            return null;

        CleanupFlamingSpheres();
        for (int i = 0; i < _activeFlamingSpheres.Count; i++)
        {
            FlamingSphereEntity sphere = _activeFlamingSpheres[i];
            if (sphere != null && sphere.Caster == caster && sphere.RemainingRounds > 0)
                return sphere;
        }

        return null;
    }

    private bool IsFlamingSphereWithinRangeOfCaster(FlamingSphereEntity sphere, CharacterController caster)
    {
        if (sphere == null || caster == null || caster.Stats == null)
            return false;

        int maxRange = Mathf.Max(1, sphere.MaxRangeSquares);
        // The caster's square to the sphere's, on the ground (PHB p.232), across heights (batch 16 step 4, DR10).
        int distance = VerticalGeometry.AnchorToCellDistanceSquares(caster, sphere.GridPosition, 0);
        return distance <= maxRange;
    }

    /// <summary>The first creature a sphere entering <paramref name="cell"/> burns (<see cref="GetFlamingSphereVictims"/>), or null.</summary>
    private CharacterController GetLivingCharacterAtCell(Vector2Int cell)
    {
        List<CharacterController> victims = GetFlamingSphereVictims(cell);
        return victims.Count > 0 ? victims[0] : null;
    }

    /// <summary>
    /// The creatures a sphere entering <paramref name="cell"/> burns, one rule for its creation, a PC's direction and the
    /// AI's (SPL-555): the living creatures there, whatever lies dead under them. The book speaks of one creature in the
    /// space it enters; when several share it (a grapple, a swarm and its victim) each is burned (delegated RAW reading
    /// 2026-12-23, PHB p.232). When they are at different heights only the lowest and those level with it are burned: the
    /// caster cannot name the height yet, though the sphere may rise to strike (SPL-410). <paramref name="counts"/>: only these are
    /// looked at (those the AI's caster sees). Pure.
    /// </summary>
    private List<CharacterController> GetFlamingSphereVictims(Vector2Int cell, Predicate<CharacterController> counts = null)
    {
        var victims = new List<CharacterController>();
        SquareCell squareCell = Grid != null ? Grid.GetCell(cell) : null;
        if (squareCell == null)
            return victims;
        CharacterController lowest = null;
        foreach (CharacterController occupant in squareCell.Occupants)
        {
            if (occupant == null || occupant.Stats == null || occupant.Stats.IsDead || (counts != null && !counts(occupant)))
                continue;
            victims.Add(occupant);
            if (lowest == null || occupant.ElevationFeet < lowest.ElevationFeet)
                lowest = occupant;
        }
        victims.RemoveAll(v => v != lowest && VerticalGeometry.VerticalGapSquares(lowest, v) != 0);
        return victims;
    }

    private void DissipateFlamingSphere(FlamingSphereEntity sphere, string reason)
    {
        if (sphere == null)
            return;

        CharacterController caster = sphere.Caster;
        string casterName = caster != null && caster.Stats != null ? caster.Stats.CharacterName : "Unknown";
        CombatUI?.ShowCombatLog(CombatLogHelper.SpellEffect("", $"🕯 Flaming Sphere ({casterName}) dissipates: {reason}"));

        _activeFlamingSpheres.Remove(sphere);
        if (_selectedFlamingSphereForControl == sphere)
            _selectedFlamingSphereForControl = null;

        sphere.PutOutLight();
        Destroy(sphere.gameObject);
    }

    /// <summary>
    /// Ends every Flaming Sphere without a log (batch 15 step 14): called with the other area effects when the
    /// battlefield is cleared and after a fight, so no sphere outlives its encounter. The creature slots are reused
    /// (CRE-046): a sphere left over kept its caster's controller, so the slot's next creature could direct a sphere it
    /// never cast, and the PC's sphere ticked on into the next fight.
    /// </summary>
    private void ClearAllFlamingSpheres()
    {
        for (int i = _activeFlamingSpheres.Count - 1; i >= 0; i--)
        {
            FlamingSphereEntity sphere = _activeFlamingSpheres[i];
            if (sphere != null)
                Destroy(sphere.gameObject);
        }
        _activeFlamingSpheres.Clear();
        _selectedFlamingSphereForControl = null;
    }

    private void CleanupFlamingSpheres()
    {
        for (int i = _activeFlamingSpheres.Count - 1; i >= 0; i--)
        {
            FlamingSphereEntity sphere = _activeFlamingSpheres[i];
            if (sphere == null)
                _activeFlamingSpheres.RemoveAt(i);
        }
    }

    private static List<Vector2Int> BuildBresenhamPath(Vector2Int start, Vector2Int end)
    {
        List<Vector2Int> points = new List<Vector2Int>();

        int x0 = start.x;
        int y0 = start.y;
        int x1 = end.x;
        int y1 = end.y;

        int dx = Mathf.Abs(x1 - x0);
        int sx = x0 < x1 ? 1 : -1;
        int dy = -Mathf.Abs(y1 - y0);
        int sy = y0 < y1 ? 1 : -1;
        int err = dx + dy;

        while (true)
        {
            points.Add(new Vector2Int(x0, y0));
            if (x0 == x1 && y0 == y1)
                break;

            int e2 = 2 * err;
            if (e2 >= dy)
            {
                err += dy;
                x0 += sx;
            }

            if (e2 <= dx)
            {
                err += dx;
                y0 += sy;
            }
        }

        return points;
    }
}
