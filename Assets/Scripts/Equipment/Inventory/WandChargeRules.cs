/// <summary>
/// A wand's charges as the DMG sets them (batch 15 step 16, R13): a wand has 50 charges when created (DMG p.245); a
/// charged item found as random treasure has d% / 2 charges left, rounded down, at least 1 (DMG p.214), and a magic item
/// with charges in an NPC's gear has its charges rolled the same way (DMG p.110: as for a random magic item). The charges
/// are stored twice (ITM-034): <see cref="SetCharges"/> writes both ItemData.CurrentCharges and WandData.CurrentCharges.
/// </summary>
public static class WandChargeRules
{
    /// <summary>The dice context of the charge roll (the scenario harness can force it).</summary>
    public const string ChargesRollContext = "Wand charges";

    /// <summary>A newly created wand's charges (DMG p.245).</summary>
    public const int FullCharges = 50;

    /// <summary>The charges left on a random wand for a d% roll of <paramref name="percentile"/> (1-100): half, rounded down, at least 1 (DMG p.214).</summary>
    public static int RandomCharges(int percentile)
    {
        int charges = percentile / 2;
        if (charges < 1)
            charges = 1;
        return charges > FullCharges ? FullCharges : charges;
    }

    /// <summary>
    /// Rolls the charges of a wand in an NPC's gear (DMG p.110, p.214) and sets them; null or a non-wand is left as it is.
    /// Returns the charges set, or -1 when nothing was set.
    /// </summary>
    public static int RollNpcGearCharges(ItemData wand)
    {
        if (wand == null || !wand.IsWand)
            return -1;
        int charges = RandomCharges(DiceService.Percentile(ChargesRollContext));
        SetCharges(wand, charges);
        return charges;
    }

    /// <summary>Sets a wand's charges left in both places they are stored (ITM-034).</summary>
    public static void SetCharges(ItemData wand, int charges)
    {
        if (wand == null)
            return;
        wand.CurrentCharges = charges;
        if (wand.Wand != null)
            wand.Wand.CurrentCharges = charges;
    }
}
