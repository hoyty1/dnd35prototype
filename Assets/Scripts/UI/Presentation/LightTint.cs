using System.Collections.Generic;

/// <summary>
/// The dim tint of the squares that are not brightly lit (batch 17 step 5), as a human's eyes see them on the ground; the
/// party's view (PartyView, step 16) left it so: it does not show what the acting character's own eyes see. It goes through the presentation gate like every
/// other picture and shows nothing while the room is bright, so a lit fight looks and records as before.
/// </summary>
internal static class LightTint
{
    private static bool _shown;

    /// <summary>Shows the light as <see cref="LightField"/> has it now; its callers are LightField's changes and the light and darkness spells.</summary>
    internal static void Refresh()
    {
        if (!LightField.CanHide && !_shown)
            return;
        SquareGrid grid = GameManager.Instance != null ? GameManager.Instance.Grid : null;
        if (grid == null)
            return;
        _shown = LightField.CanHide;
        var levels = new List<KeyValuePair<SquareCell, LightLevel>>(grid.Cells.Count);
        foreach (SquareCell cell in grid.Cells.Values)
            if (cell != null)
                levels.Add(new KeyValuePair<SquareCell, LightLevel>(cell, LightField.At(cell.Coords, 0, null)));
        CombatPresentation.Defer(() =>
        {
            for (int i = 0; i < levels.Count; i++)
                if (levels[i].Key != null)
                    levels[i].Key.ShowLight(levels[i].Value);
        }, "light");
    }
}
