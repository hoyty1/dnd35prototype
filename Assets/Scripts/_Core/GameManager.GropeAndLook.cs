using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// GameManager partial class: the player's Grope and Look / Listen buttons (batch 17 step 9, docs/designs/fair_sight_batch17.md;
/// DMG p.295, PHB p.79, p.83; CMB-303, CMB-183). They only collect the choice: the catalog's grope and look-again entries
/// (Combat/Actions/Executors/SearchExecutors.cs) hold the rules, for the AI too.
/// </summary>
public partial class GameManager
{
    /// <summary>The first of the two squares the player gropes in, once clicked.</summary>
    private Vector2Int? _gropeFirstSquare;

    /// <summary>The Grope button: marks the squares in reach where the character sees nobody, and waits for two adjacent ones.</summary>
    public void OnGropeButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null || pc.Stats == null || RedirectPinnedCharacterToGrappleMenu(pc, "groping"))
            return;
        if (IsActionBlockedByFlight(pc, ActionIds.Grope, "groping"))
        {
            CombatUI?.UpdateActionButtons(pc);
            return;
        }
        Legality start = ActionCatalog.Get(ActionIds.Grope).Executor.CanStart(pc);
        if (!start.Ok)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{pc.Stats.CharacterName} cannot grope now: {start.Reason}."));
            CombatUI?.UpdateActionButtons(pc);
            return;
        }
        EndAttackSequence();
        _pendingAttackMode = PendingAttackMode.Grope;
        CurrentSubPhase = PlayerSubPhase.SelectingAttackTarget;
        CombatUI?.SetActionButtonsVisible(false);
        _gropeFirstSquare = null;
        ShowGropeSquares(pc);
    }

    private void ShowGropeSquares(CharacterController pc)
    {
        Grid.ClearAllHighlights();
        _highlightedCells.Clear();
        HighlightCharacterFootprint(pc, HighlightType.Selected);
        var squares = new HashSet<Vector2Int>(SquareAttackRules.SquaresInReach(pc, DirectAttackKind.Touch, null));
        squares.UnionWith(SquareAttackRules.SquaresInReach(pc, DirectAttackKind.AoO, null));
        foreach (Vector2Int square in squares)
        {
            bool offered = _gropeFirstSquare.HasValue
                ? GropeRules.Check(pc, GropeAt(_gropeFirstSquare.Value, square)).Ok
                : GropeRules.MayFeelIn(pc, AttackSquare.Free(square)).Ok;
            SquareCell cell = offered ? Grid.GetCell(square) : null;
            if (cell == null)
                continue;
            cell.SetHighlight(HighlightType.AttackRange);
            _highlightedCells.Add(cell);
        }
        if (_gropeFirstSquare.HasValue && Grid.GetCell(_gropeFirstSquare.Value) is SquareCell first)
            first.SetHighlight(HighlightType.Attack);
        CombatUI?.SetTurnIndicator(_highlightedCells.Count == 0 ? "GROPE: no square in reach to feel in | Right-click to cancel"
            : _gropeFirstSquare.HasValue ? "GROPE: click the second square, next to the first | Right-click to cancel"
            : "GROPE: click the first of two adjacent squares | Right-click to cancel");
    }

    private static GropeRequest GropeAt(Vector2Int first, Vector2Int second) => new GropeRequest(AttackSquare.Free(first), AttackSquare.Free(second));

    /// <summary>The player's click while groping: the first square, then the second; a click off the marked squares cancels.</summary>
    private void HandleGropeClick(CharacterController pc, SquareCell cell)
    {
        if (cell != null && _highlightedCells.Contains(cell) && !_gropeFirstSquare.HasValue)
        {
            _gropeFirstSquare = cell.Coords;
            ShowGropeSquares(pc);
            return;
        }
        GropeRequest request = cell != null && _highlightedCells.Contains(cell) ? GropeAt(_gropeFirstSquare.Value, cell.Coords) : null;
        Grid.ClearAllHighlights();
        _highlightedCells.Clear();
        _gropeFirstSquare = null;
        _pendingAttackMode = PendingAttackMode.Single;
        if (request == null)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("↩", "Groping cancelled."));
            ShowActionChoices();
            return;
        }
        CurrentSubPhase = PlayerSubPhase.Animating;
        ActionContext ctx = ActionContext.For(ActionIds.Grope, pc, ActorSource.Ui);
        ctx.CoreRequest = request;
        RunPlayerAction(ctx);
    }

    /// <summary>The Look / Listen button: a list of the ways the character can try again, one a move action.</summary>
    public void OnLookAgainButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null || pc.Stats == null)
            return;
        var variants = new List<string>();
        var labels = new List<string>();
        void Offer(string variant, string label)
        {
            if (NoticeRules.TryAgainRefusal(pc, variant) != null)
                return;
            variants.Add(variant);
            labels.Add(label);
        }
        Offer(NoticeRules.ListenVariant, $"Listen for what you missed (Listen {CharacterStats.FormatMod(SkillSettingRules.Bonus(pc, "Listen"))})");
        Offer(NoticeRules.SpotVariant, $"Look for the hidden, and for the invisible within {NoticeRules.SpotRangeFeet} ft. (Spot {CharacterStats.FormatMod(SkillSettingRules.Bonus(pc, "Spot"))})");
        Offer(NoticeRules.SmellVariant, "Smell where a scent comes from");
        Legality start = ActionCatalog.Get(ActionIds.LookAgain).Executor.CanStart(pc);
        if (!start.Ok || variants.Count == 0)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{pc.Stats.CharacterName} cannot look or listen again now: {start.Reason}."));
            ShowActionChoices();
            return;
        }
        CombatUI?.ShowPickUpItemSelection(
            actorName: pc.Stats.CharacterName,
            itemOptions: labels,
            onSelect: index =>
            {
                if (index < 0 || index >= variants.Count)
                {
                    ShowActionChoices();
                    return;
                }
                ActionContext ctx = ActionContext.For(ActionIds.LookAgain, pc, ActorSource.Ui);
                ctx.Variant = variants[index];
                RunPlayerAction(ctx);
            },
            onCancel: ShowActionChoices,
            titleOverride: "Look or Listen Again",
            bodyOverride: "A move action, for whatever you do not see. Squares you already know stay known:");
    }
}
