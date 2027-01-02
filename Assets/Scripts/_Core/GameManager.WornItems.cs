using System;
using System.Collections.Generic;
using System.Linq;

// What a creature wears and holds, changed outside a fight (gameplay loop step 34): one way for the inventory windows, the screen
// between fights and the tests. Armor goes by DonArmorRules through the catalog's don-armor entry, any other item takes a round; a
// starting kit is put on by Inventory.DirectEquip and takes no time. In a fight the catalog's equipment entries do it (ITM-069).
public partial class GameManager
{
    /// <summary>
    /// <paramref name="actor"/> puts <paramref name="item"/>, out of his pack or from another place on him, in <paramref name="slot"/>, or
    /// takes off what is there (null). What was there goes into the pack. The campaign's clock moves by the time it takes; refused, for
    /// want of time too, it costs nothing. <paramref name="helper"/> and <paramref name="hasty"/> matter for armor alone.
    /// </summary>
    internal OutOfFightAction ChangeWornItem(CharacterController actor, EquipSlot slot, ItemData item, CharacterController helper = null, bool hasty = false)
    {
        if (PostFightRuns)
            return new OutOfFightAction { Refusal = "The fight is not settled yet." };
        Inventory inv = EquipmentActionRules.InventoryOf(actor);
        ItemData worn = inv?.GetEquipped(slot);
        if (worn != null && worn.IsArmor || item != null && item.IsArmor)
            return RunOutOfFight(ArmorContext(actor, new ArmorChange { Item = item, Helper = helper, Hasty = hasty }));

        var action = new OutOfFightAction();
        // The belt of a friend who lies there is taken off him by another.
        CharacterController hands = item == null && WhyCannotChoose(actor) != null && FreeHelperOf(actor) is CharacterController other ? other : actor;
        // Two hands change what they hold in one round (two move actions, PHB p.142); a worn item is a standard action each (DMG p.213).
        int rounds = worn != null && item != null && !EquipmentActionRules.IsHandSlot(slot) ? 2 : 1;
        var task = new CampTask
        {
            Actor = hands,
            Rounds = rounds,
            Begin = () => ItemManipulationConditionRefusal(actor) ?? WhyNotIn(inv, slot, item),
            Finish = () =>
            {
                action.RoundsTaken = rounds;
                return PutIn(inv, slot, item) ? null : "It cannot be changed.";
            }
        };
        CampTasks.Start(this, new[] { task }, TimeReason.Gear);
        action.Refusal = task.Refusal;
        return action;
    }

    /// <summary>
    /// A won fight's stages have not come to their end: a change now would pass minutes on the clock before anybody has helped the dying.
    /// </summary>
    private bool PostFightRuns => WaitingForLootCollection || _postCombatLootCollectionTriggered || (Mode == SessionMode.Campaign && Campaign.Stage == LoopStage.Fight);

    private static string WhyNotIn(Inventory inv, EquipSlot slot, ItemData item)
    {
        if (inv == null)
            return "Nobody wears anything.";
        if (item == null)
            return inv.GetEquipped(slot) == null ? "Nothing is worn there." : null;
        return !inv.Holds(item) || !item.CanEquipIn(slot) || inv.GetEquipped(slot) == item ? $"{item.Name} cannot go there." : null;
    }

    /// <summary>The change itself. Two worn items that fit in each other's places trade them.</summary>
    private static bool PutIn(Inventory inv, EquipSlot slot, ItemData item)
    {
        if (item == null)
            return inv.Unequip(slot);
        ItemData there = inv.GetEquipped(slot);
        EquipSlot from = Inventory.AllEquipmentSlots.FirstOrDefault(s => inv.GetEquipped(s) == item);
        bool wasWorn = inv.GetEquipped(from) == item;
        if (wasWorn && !inv.Unequip(from))
            return false;
        if (!inv.EquipFromInventory(Array.IndexOf(inv.GeneralSlots, item), slot))
            return false;
        if (wasWorn && there != null && there.CanEquipIn(from))
            inv.EquipFromInventory(Array.IndexOf(inv.GeneralSlots, there), from);
        return true;
    }

    // ── Armor ───────────────────────────────────────────────────────────

    internal static ActionContext ArmorContext(CharacterController actor, ArmorChange change)
    {
        ActionContext ctx = ActionContext.For(ActionIds.DonArmor, actor, ActorSource.AI);
        ctx.CoreRequest = change;
        return ctx;
    }

    private static ItemData WornArmor(CharacterController c) => EquipmentActionRules.InventoryOf(c)?.GetEquipped(EquipSlot.ArmorRobe);

    /// <summary>
    /// A change of armor as a task of its wearer and his helper (CampTasks.Start). The time left is tested against the longest it can take,
    /// so that no roll for plate tells more than the clock will (delegated RAW reading 2027-01-02, RULES_COVERAGE 4.1).
    /// </summary>
    internal CampTask ArmorTask(OutOfFightAction action)
    {
        ActionContext ctx = action.Ctx;
        var change = ctx.CoreRequest as ArmorChange;
        string refusal = PrepareOutOfFight(ctx, null);
        int rounds = refusal == null ? RoundsNeeded(ctx) : 0;
        ItemData worn = WornArmor(ctx.Actor);
        if (refusal == null && DonArmorRules.Group(worn) == ArmorDonGroup.Plate && RefusalBetweenFights(rounds) == null)
            rounds = DonArmorRules.ChangeRounds(worn, change, DiceService.Roll(1, 4, DonArmorRules.RemovePlateContext) + 1);
        return new CampTask
        {
            Actor = ctx.Actor,
            Helpers = change?.Helper != null ? new[] { change.Helper } : Array.Empty<CharacterController>(),
            HelperServes = DonArmorRules.ServedByOneHelper,
            Rounds = rounds,
            Begin = () => refusal,
            Finish = () =>
            {
                action.RoundsTaken = rounds;
                action.Outcome = new ActionOutcome();
                RunToItsEnd(ctx.Definition.Executor.Execute(ctx, action.Outcome), ctx);
                return action.Outcome.Performed ? null : Sentence(action.Outcome.Refusal.Reason);
            },
            Lost = why =>
            {
                action.RoundsTaken = rounds;
                return why;
            }
        };
    }

    /// <summary>Several members change their armor side by side, and the clock moves once, by the longest of it (R21).</summary>
    internal List<OutOfFightAction> ChangeArmorTogether(IEnumerable<(CharacterController Actor, ArmorChange Change)> changes)
    {
        List<OutOfFightAction> actions = changes.Select(c => new OutOfFightAction { Ctx = ArmorContext(c.Actor, c.Change) }).ToList();
        List<CampTask> tasks = actions.Select(ArmorTask).ToList();
        CampTasks.Start(this, tasks, TimeReason.Gear);
        for (int i = 0; i < tasks.Count; i++)
            actions[i].Refusal = tasks[i].Refusal;
        return actions;
    }

    /// <summary>The don-armor executor's act, when the time is over.</summary>
    internal bool PutOnArmor(CharacterController actor, ArmorChange change)
    {
        Inventory inv = EquipmentActionRules.InventoryOf(actor);
        ItemData worn = WornArmor(actor);
        if (change.Item != worn && !PutIn(inv, EquipSlot.ArmorRobe, change.Item))
            return false;
        if (change.Item != null)
        {
            change.Item.DonnedHastily = change.Hasty;
            inv.RecalculateStats();
        }
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("🛡", PartyLog.Who(actor) + (change.Item == null ? $" takes {worn.Name} off" : $" puts {change.Item.Name} on")
            + (change.Hasty && change.Item != null ? " in haste" : "") + (change.Helper != null ? $", {PartyLog.Who(change.Helper)} helps" : "") + "."));
        UpdateAllStatsUI();
        return true;
    }

    /// <summary>Whoever of the party can lend <paramref name="actor"/> a hand now, or null.</summary>
    internal CharacterController FreeHelperOf(CharacterController actor) => FreeHelpers().FirstOrDefault(c => c != actor);

    internal List<CharacterController> FreeHelpers() => MembersOnField().Where(c => WhyCannotChoose(c) == null && ItemManipulationConditionRefusal(c) == null).ToList();
}
