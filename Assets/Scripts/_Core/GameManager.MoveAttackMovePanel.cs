using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// GameManager partial class: the PC's Spring Attack and Shot on the Run buttons (combat basics step 18, CMB-023; PHB
/// p.100). Three clicks in the move mode: the square the attack is made from (the squares within the speed, less the
/// 5 ft a Spring Attack keeps for after the attack, from which some enemy can be attacked; for Shot on the Run the own
/// square too), the target (an enemy within reach or range of that square), then the end square (the squares the rest of
/// the speed reaches from the attack square; for Shot on the Run the attack square too). Every click is checked by the
/// shared plan (GameManager.PlanMoveAttackMove); the last runs the catalog's entry through RunPlayerActionInline with a
/// <see cref="MoveAttackMoveRequest"/>, the rule the AI and the harness run. The legs are level at the PC's height (a
/// flier's split move with a climb or dive is the request's, not yet the panel's). Right-click or ESC cancels.
/// </summary>
public partial class GameManager
{
    private enum MoveAttackMoveStage { None, AttackSquare, Target, EndSquare }

    private MoveAttackMoveStage _mamStage = MoveAttackMoveStage.None;
    private MoveAttackMoveKind _mamKind;
    private Vector2Int _mamAttackSquare;
    private CharacterController _mamTarget;
    /// <summary>The square clicked for a target the character does not see (batch 17 step 8b); null for one it sees.</summary>
    private Vector2Int? _mamTargetSquare;

    /// <summary>The PC is choosing a Spring Attack's or Shot on the Run's squares and target.</summary>
    internal bool IsSelectingMoveAttackMove => _mamStage != MoveAttackMoveStage.None;

    /// <summary>The PC's Spring Attack button.</summary>
    public void OnSpringAttackButtonPressed() => OnMoveAttackMoveButtonPressed(MoveAttackMoveKind.SpringAttack);

    /// <summary>The PC's Shot on the Run button.</summary>
    public void OnShotOnTheRunButtonPressed() => OnMoveAttackMoveButtonPressed(MoveAttackMoveKind.ShotOnTheRun);

    /// <summary>
    /// Opens the split move's first choice, the attack square, after the start gate (<see cref="MoveAttackMoveRules.StartRefusal"/>,
    /// the catalog executor's CanStart); a refusal is logged.
    /// </summary>
    public void OnMoveAttackMoveButtonPressed(MoveAttackMoveKind kind)
    {
        CharacterController pc = ActivePC;
        if (pc == null || pc.Stats == null)
            return;
        string feat = MoveAttackMoveRules.NameOf(kind);
        if (RedirectPinnedCharacterToGrappleMenu(pc, feat))
            return;
        // A creature on a chosen flight flees and does not attack (PHB p.309, p.159; D15), as at every PC attack handler.
        if (IsActionBlockedByFlight(pc, MoveAttackMoveRules.ActionIdOf(kind), feat))
            return;
        Legality start = MoveAttackMoveRules.StartRefusal(pc, kind);
        if (!start.Ok)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{pc.Stats.CharacterName} cannot use {feat}: {start.Reason}."));
            return;
        }

        EndAttackSequence();
        _isSelectingWithdraw = false;
        _selectingFullRoundMove = null;
        _uiMoveElevationFeet = null; // the panel's legs are level
        _uiTumbleMode = TumbleMode.None; // no tumble inside a split move
        _mamKind = kind;
        _mamStage = MoveAttackMoveStage.AttackSquare;
        _mamTarget = null;
        _mamTargetSquare = null;
        CurrentSubPhase = PlayerSubPhase.Moving;
        ShowMoveAttackMoveAttackSquares(pc);
        CombatUI.SetActionButtonsVisible(false);
        CombatUI.SetTurnIndicator($"{pc.Stats.CharacterName} - {feat}: select the square to attack from (right-click/ESC to cancel)");
        int speed = GetCurrentMoveRangeSquares(pc);
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("🏃", kind == MoveAttackMoveKind.SpringAttack
            ? $"{pc.Stats.CharacterName} prepares a Spring Attack: a melee attack with movement before and after it, at least 5 ft. each and {speed * 5} ft. in all; the target gets no attack of opportunity from the movement (PHB p.100)."
            : $"{pc.Stats.CharacterName} prepares Shot on the Run: a ranged attack with movement before and after it, {speed * 5} ft. in all (PHB p.100)."));
    }

    /// <summary>The PC's click while choosing a split move: the attack square, the target, then the end square.</summary>
    private void HandleMoveAttackMoveClick(CharacterController pc, SquareCell cell)
    {
        if (pc == null || cell == null)
            return;
        string feat = MoveAttackMoveRules.NameOf(_mamKind);
        switch (_mamStage)
        {
            case MoveAttackMoveStage.AttackSquare:
            {
                if (!_highlightedCells.Contains(cell))
                {
                    if (cell.Coords == pc.GridPosition)
                        CancelMovementSelection();
                    return;
                }
                _mamAttackSquare = cell.Coords;
                List<CharacterController> targets = MoveAttackMoveTargetsFrom(pc, _mamAttackSquare);
                if (targets.Count == 0)
                {
                    CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"No enemy can be attacked from ({cell.Coords.x},{cell.Coords.y})."));
                    return;
                }
                _mamStage = MoveAttackMoveStage.Target;
                Grid.ClearAllHighlights();
                _highlightedCells.Clear();
                for (int i = 0; i < targets.Count; i++)
                {
                    bool seen = SightRules.Sees(pc, targets[i]);
                    foreach (SquareCell c in KnownCellsOf(pc, targets[i]))
                    {
                        // Of an unseen foe's believed space, the squares the attack can go to from there.
                        if (!seen && !IsMoveAttackMoveTargetFrom(pc, targets[i], _mamAttackSquare, c.Coords))
                            continue;
                        c.SetHighlight(seen ? HighlightType.Attack : HighlightType.BelievedFoe);
                        _highlightedCells.Add(c);
                    }
                }
                SquareCell from = Grid.GetCell(_mamAttackSquare);
                if (from != null)
                    from.SetHighlight(HighlightType.Selected);
                CombatUI.SetTurnIndicator($"{pc.Stats.CharacterName} - {feat}: select the target (from ({_mamAttackSquare.x},{_mamAttackSquare.y}); right-click/ESC to cancel)");
                return;
            }
            case MoveAttackMoveStage.Target:
            {
                // A foe it sees there; else the one it believes to be there (batch 17 step 8b), whoever is.
                CharacterController target = cell.GetOccupantOtherThan(pc, o => IsLivingAndSeen(pc, o) && TeamUtility.IsEnemy(pc, o)
                    && IsMoveAttackMoveTargetFrom(pc, o, _mamAttackSquare));
                _mamTargetSquare = null;
                if (target == null)
                {
                    target = SquareAttackRules.BelievedIn(pc, cell.Coords);
                    if (target != null && !IsMoveAttackMoveTargetFrom(pc, target, _mamAttackSquare, cell.Coords))
                        target = null;
                    if (target != null)
                        _mamTargetSquare = cell.Coords;
                }
                if (target == null)
                    return;
                _mamTarget = target;
                _mamStage = MoveAttackMoveStage.EndSquare;
                ShowMoveAttackMoveEndSquares(pc);
                CombatUI.SetTurnIndicator($"{pc.Stats.CharacterName} - {feat} on {KnownTargetText(pc, target, _mamTargetSquare)}: select where the movement ends (right-click/ESC to cancel)");
                return;
            }
            case MoveAttackMoveStage.EndSquare:
            {
                if (!_highlightedCells.Contains(cell))
                    return;
                MoveAttackMoveRequest req = UiMoveAttackMoveRequest(pc, _mamKind, _mamTarget, _mamAttackSquare, cell.Coords, _mamTargetSquare);
                string refusal = PlanMoveAttackMove(req, out MoveAttackMovePlan plan);
                if (refusal != null)
                {
                    CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{pc.Stats.CharacterName} cannot use {feat} that way: {refusal}."));
                    return;
                }
                // A split move that provokes asks first, as every provoking PC move does (HandleMovementClick, the run;
                // step 18 review): the legs' threateners (the Spring Attack target excepted, PHB p.100) and, for Shot on
                // the Run, those threatening the attack square (a ranged attack provokes, PHB p.137).
                List<CharacterController> threateners = MoveAttackMoveThreateners(pc, req, plan);
                if (threateners.Count == 0)
                {
                    _mamStage = MoveAttackMoveStage.None;
                    StartCoroutine(ExecuteUiMoveAttackMove(pc, req));
                    return;
                }
                Vector2Int endSquare = cell.Coords;
                ShowAoOActionConfirmation(new AoOProvokingActionInfo
                {
                    ActionType = AoOProvokingAction.Movement,
                    ActionName = _mamKind == MoveAttackMoveKind.SpringAttack ? "SPRING ATTACK" : "SHOT ON THE RUN",
                    ActionDescription = $"{feat} on {KnownTargetText(pc, _mamTarget, _mamTargetSquare)} from ({_mamAttackSquare.x},{_mamAttackSquare.y}) to ({endSquare.x},{endSquare.y})",
                    Actor = pc,
                    ThreateningEnemies = threateners,
                    OnProceed = () =>
                    {
                        _mamStage = MoveAttackMoveStage.None;
                        StartCoroutine(ExecuteUiMoveAttackMove(pc, req));
                    },
                    OnCancel = () =>
                    {
                        // Back to the end-square choice.
                        _mamStage = MoveAttackMoveStage.EndSquare;
                        CurrentSubPhase = PlayerSubPhase.Moving;
                        ShowMoveAttackMoveEndSquares(pc);
                        CombatUI.SetActionButtonsVisible(false);
                        CombatUI.SetTurnIndicator($"{pc.Stats.CharacterName} - {feat} on {KnownTargetText(pc, _mamTarget, _mamTargetSquare)}: select where the movement ends (right-click/ESC to cancel)");
                    }
                });
                return;
            }
        }
    }

    /// <summary>The PC's split move as a request: level legs at its height, round the threats it knows (<see cref="KnownAttackersOf"/>, batch 17 step 22), the PC's walker and timing.</summary>
    internal MoveAttackMoveRequest UiMoveAttackMoveRequest(CharacterController pc, MoveAttackMoveKind kind, CharacterController target, Vector2Int attackSquare, Vector2Int endSquare,
        Vector2Int? targetSquare = null)
    {
        return new MoveAttackMoveRequest
        {
            Mover = pc,
            Kind = kind,
            Target = target,
            TargetSquare = targetSquare,
            AttackSquare = attackSquare,
            EndSquare = endSquare,
            Source = ActorSource.Ui,
            Attackers = KnownAttackersOf(pc),
            SecondsPerStep = PlayerMoveSecondsPerStep,
        };
    }

    /// <summary>Runs the catalog's entry for the PC's split move (RunPlayerActionInline, the entry's UiAfter continuing the turn).</summary>
    private IEnumerator ExecuteUiMoveAttackMove(CharacterController pc, MoveAttackMoveRequest req)
    {
        if (pc == null || req == null)
            yield break;
        CurrentSubPhase = PlayerSubPhase.Animating;
        if (_pathPreview != null) _pathPreview.HidePath();
        if (_hoverMarker != null) _hoverMarker.Hide();
        Grid.ClearAllHighlights();
        _highlightedCells.Clear();
        ActionContext ctx = ActionContext.For(MoveAttackMoveRules.ActionIdOf(req.Kind), pc, ActorSource.Ui, req.Target);
        ctx.Cell = req.EndSquare;
        ctx.CoreRequest = req;
        IEnumerator run = RunPlayerActionInline(ctx, new ActionOutcome());
        while (run.MoveNext())
            yield return run.Current;
    }

    /// <summary>The living enemies <paramref name="pc"/> could attack with its split move's attack from <paramref name="square"/>.</summary>
    private List<CharacterController> MoveAttackMoveTargetsFrom(CharacterController pc, Vector2Int square)
    {
        var result = new List<CharacterController>();
        List<CharacterController> all = GetAllCharacters();
        if (all == null)
            return result;
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController c = all[i];
            if (c == null || c == pc || c.Stats == null || c.Stats.IsDead || c.IsRemovedFromPlay || !TeamUtility.IsEnemy(pc, c))
                continue;
            if (IsMoveAttackMoveTargetFrom(pc, c, square))
                result.Add(c);
        }
        return result;
    }

    /// <summary>
    /// Whether <paramref name="pc"/>'s split move could attack <paramref name="target"/> from <paramref name="square"/>: the
    /// plan's own target tests (the static part of the direct-attack gate, MoveAttackMoveRules.AttackGateRefusal; reach or
    /// range and line of effect, CanAttackFrom), so the highlight offers no target the plan refuses (step 18 review).
    /// </summary>
    private bool IsMoveAttackMoveTargetFrom(CharacterController pc, CharacterController target, Vector2Int square, Vector2Int? chosen = null)
        => MoveAttackMoveRules.TargetRefusal(pc, target) == null && MoveAttackMoveRules.AttackGateRefusal(pc, target) == null
           && MoveAttackMoveRules.CanAttackFrom(pc, _mamKind, target, square, pc.ElevationFeet, chosen);

    /// <summary>
    /// The creatures whose attack of opportunity the planned split move would draw (the confirmation's list): the first
    /// leg's (the plan's), the second leg's (GameManager.CheckForAoO on the planned route from the attack square) and, for
    /// Shot on the Run, those threatening the mover at the attack square (ThreatSystem.GetThreateningEnemies), each once;
    /// the Spring Attack target draws none (PHB p.100).
    /// </summary>
    private List<CharacterController> MoveAttackMoveThreateners(CharacterController pc, MoveAttackMoveRequest req, MoveAttackMovePlan plan)
    {
        var result = new List<CharacterController>();
        var seen = new HashSet<CharacterController>();
        void Add(CharacterController c)
        {
            if (c == null || (req.Kind == MoveAttackMoveKind.SpringAttack && ReferenceEquals(c, req.Target)))
                return;
            if (seen.Add(c))
                result.Add(c);
        }
        if (plan == null)
            return result;
        if (plan.FirstLegProvoked != null)
            foreach (AoOThreatInfo info in plan.FirstLegProvoked)
                Add(info != null ? info.Threatener : null);
        if (plan.SecondLeg != null && plan.SecondLeg.Count > 0)
        {
            // The panel's legs are level: the whole route from where the PC stands (each threatener listed once, PHB p.138).
            var joined = new List<Vector2Int>(plan.FirstLeg ?? new List<Vector2Int>());
            joined.AddRange(plan.SecondLeg);
            List<AoOThreatInfo> all = CheckForAoO(pc, joined);
            if (all != null)
                foreach (AoOThreatInfo info in all)
                    Add(info != null ? info.Threatener : null);
        }
        if (req.Kind == MoveAttackMoveKind.ShotOnTheRun)
        {
            List<CharacterController> atSquare = ThreatSystem.GetThreateningEnemies(req.AttackSquare, pc, GetAllCharacters());
            if (atSquare != null)
                foreach (CharacterController c in atSquare)
                    Add(c);
        }
        return result;
    }

    /// <summary>
    /// The first choice's highlight: the squares within the speed (less the 5 ft a Spring Attack keeps for after the
    /// attack) the PC may end a step in and from which some enemy can be attacked; for Shot on the Run the own square too.
    /// The click is checked by the plan's route.
    /// </summary>
    private void ShowMoveAttackMoveAttackSquares(CharacterController pc)
    {
        Grid.ClearAllHighlights();
        _highlightedCells.Clear();
        if (pc == null)
            return;
        List<SquareCell> candidates = MoveAttackMoveAttackSquareCandidates(pc, _mamKind);
        for (int i = 0; i < candidates.Count; i++)
        {
            SquareCell cell = candidates[i];
            if (cell == null || MoveAttackMoveTargetsFrom(pc, cell.Coords).Count == 0)
                continue;
            cell.SetHighlight(HighlightType.Move);
            _highlightedCells.Add(cell);
        }
        HighlightCharacterFootprint(pc, HighlightType.Selected);
    }

    /// <summary>The last choice's highlight: every end square the shared plan accepts from the chosen attack square and target.</summary>
    private void ShowMoveAttackMoveEndSquares(CharacterController pc)
    {
        Grid.ClearAllHighlights();
        _highlightedCells.Clear();
        int speed = GetCurrentMoveRangeSquares(pc);
        List<SquareCell> cells = Grid.GetCellsInRange(_mamAttackSquare, Mathf.Max(0, speed));
        // The first leg planned once for every candidate end square (step 18 review), the answer the plan gives per square.
        List<SquareCell> accepted = MoveAttackMoveAcceptedEndSquares(UiMoveAttackMoveRequest(pc, _mamKind, _mamTarget, _mamAttackSquare, _mamAttackSquare, _mamTargetSquare), cells);
        for (int i = 0; i < accepted.Count; i++)
        {
            accepted[i].SetHighlight(HighlightType.Move);
            _highlightedCells.Add(accepted[i]);
        }
        SquareCell from = Grid.GetCell(_mamAttackSquare);
        if (from != null && !_highlightedCells.Contains(from))
            from.SetHighlight(HighlightType.Selected);
    }
}
