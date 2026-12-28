using System.Collections.Generic;

/// <summary>
/// The caster's actions, spells per day and the cast's scroll or wand captured before a cast spends them, so that
/// cancelling the cast at the AoO prompt, or a spend that fails, gives them back (GameManager.CaptureSpellcastResourceSnapshot
/// and RestoreSpellcastResourceSnapshot). It was GameManager's private nested SpellcastResourceSnapshot until batch 11
/// step 4; it is a top-level internal type so a <see cref="CastContext"/> can hold it. Since batch 11 step 14 it records
/// the scroll's stack and slot and both of a wand's charge stores (ITM-084; ITM-034: ItemData.CurrentCharges and
/// WandData.CurrentCharges are both restored).
/// </summary>
internal sealed class CastResourceSnapshot
{
    public CharacterController Caster;
    public bool MoveActionUsed;
    public bool StandardActionUsed;
    public bool FullRoundActionUsed;
    public bool SwiftActionUsed;
    public bool StandardConvertedToMove;
    // A disabled caster's owed strenuous damage and its no-further-actions limit (CharacterController.MarkStrenuousAction):
    // a refunded cast never completed its act, so it owes nothing for it.
    public bool StrenuousDamagePending;
    public bool NoFurtherActions;
    public bool QuickenedSpellUsed;
    public List<bool> SlotUsedStates;
    // Spells-per-day counters spent before the AoO prompt (spontaneous casters,
    // the legacy per-level array and paladin/ranger partial casters), so a
    // cancelled cast refunds every kind of caster alike (SPL-138 review).
    public int[] SpontaneousSlotsRemaining;
    /// <summary>The spells per day of each further spontaneous class (SpellcastingComponent.SpontaneousClasses[1..]; a
    /// Bard/Sorcerer, batch 15 step 7, SPL-011); null when the caster has one or none.</summary>
    public List<int[]> OtherSpontaneousSlotsRemaining;
    public int[] LegacySlotsRemaining;
    public int[] PartialSlotsRemaining;

    // The cast's scroll or wand (a Scroll or Wand source), so a cancelled or unspent item cast keeps its item (ITM-084).
    /// <summary>The cast's source, whose item and pack slot the spend clears (GameManager.MarkCastItemSpent).</summary>
    public CastSource ItemSource;
    /// <summary>The scroll or wand; null when the cast uses none.</summary>
    public ItemData Item;
    /// <summary>The item's general pack slot (Inventory.GeneralSlots), where a used-up scroll is put back.</summary>
    public int ItemIndex = -1;
    /// <summary>The scroll's stack count before the spend.</summary>
    public int ItemStackCount;
    /// <summary>The wand's ItemData.CurrentCharges before the spend.</summary>
    public int ItemCharges;
    /// <summary>The wand's WandData.CurrentCharges before the spend; -1 without WandData.</summary>
    public int WandDataCharges = -1;
    /// <summary>
    /// The item the caster held in hand before the cast (CharacterController.RetrievedItem, batch 13 step 14, D7): the
    /// spend of a scroll clears it, so a cancel puts the scroll back in hand.
    /// </summary>
    public ItemData RetrievedItem;
    /// <summary>
    /// The spell whose components the caster held in hand in a grapple before the cast
    /// (CharacterController.ComponentInHandSpellId, combat basics step 21): the spend of a material component clears it, so a
    /// cast cancelled at the AoO prompt, or a failed spend, puts it back in hand.
    /// </summary>
    public string ComponentInHandSpellId;
    /// <summary>
    /// The caster's started full-round action before the cast (CharacterController.StartedFullRound, combat basics step 22):
    /// a cast that completes a started casting clears it at the Cost stage, so a cancel at the AoO prompt, or a failed
    /// spend, puts it back.
    /// </summary>
    public StartedFullRoundAction StartedFullRound;

    // The priced material components the spend used up (batch 11 step 17, SpellComponentRules.SpendCostlyComponents), so
    // a cast cancelled at the AoO prompt gives them back with the slot.
    /// <summary>The component items taken from the pack, with their pack index.</summary>
    public List<KeyValuePair<int, ItemData>> ComponentItemsSpent;
    /// <summary>The gp the spend paid from the caster's purse (<see cref="PurseOf"/>); a refund puts them back there.</summary>
    public int ComponentGoldSpent;

    /// <summary>
    /// The caster's spell-like ability uses left by spell id before a spell-like use (batch 16 step 15), so a use cancelled
    /// at the AoO prompt, or one whose spend failed, gives its use back; null for any other source.
    /// </summary>
    public Dictionary<string, int> SpellLikeUses;
}
