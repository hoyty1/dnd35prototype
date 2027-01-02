using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>One change of armor (ActionContext.CoreRequest of the don-armor entry): what goes on, or what comes off.</summary>
public sealed class ArmorChange
{
    /// <summary>The armor to put on, out of the pack, or the worn one to put on again; null: the worn one comes off.</summary>
    public ItemData Item;

    /// <summary>Somebody who does nothing else meanwhile, or null.</summary>
    public CharacterController Helper;

    public bool Hasty;
}

/// <summary>
/// How long armor takes to put on and take off, and whose help it needs (PHB p.123, Table 7-7; gameplay loop step 34), for any creature.
/// It is done outside a fight only (ITM-095): GameManager.ArmorTask is the one way, through the don-armor entry of the catalog. Put on in
/// haste, the armor gives 1 less and hinders 1 more (<see cref="ItemData.DonnedHastily"/>). How a shield is readied and loosed, a move
/// action each, says <see cref="EquipmentActionRules"/>.
/// </summary>
public static class DonArmorRules
{
    /// <summary>The DiceService context of the minutes it takes to get out of plate.</summary>
    public const string RemovePlateContext = "Minutes to take plate off";

    private const int Minute = SpellDurationRules.RoundsPerMinute;

    /// <summary>One helper has time for two who stand beside him (Table 7-7, note 1).</summary>
    public const int ServedByOneHelper = 2;

    /// <summary>The table's row for <paramref name="item"/>. An armor without one goes by its weight.</summary>
    public static ArmorDonGroup Group(ItemData item)
        => item == null || !item.IsArmor ? ArmorDonGroup.None
            : item.DonGroup != ArmorDonGroup.None ? item.DonGroup
            : item.ArmorCat == ArmorCategory.Heavy ? ArmorDonGroup.Plate
            : item.ArmorCat == ArmorCategory.Medium ? ArmorDonGroup.Mail : ArmorDonGroup.Light;

    /// <summary>
    /// The row of an armor known by its name alone, as a treasure is ("Masterwork half-plate", "+1 Hide"). Of the specific armors, DMG p.220,
    /// the demon's is plate, and the elven and the celestial one are chainmail.
    /// </summary>
    public static ArmorDonGroup GroupOfName(string name)
    {
        string n = (name ?? "").ToLowerInvariant();
        bool Has(params string[] words) => words.Any(n.Contains);
        return Has("breastplate") ? ArmorDonGroup.Mail
            : Has("plate", "demon armor") ? ArmorDonGroup.Plate
            : Has("mail", "elven chain", "celestial armor") ? ArmorDonGroup.Mail : ArmorDonGroup.Light;
    }

    /// <summary>It cannot be put on in the ordinary way without help (note 2).</summary>
    public static bool NeedsHelper(ItemData item) => Group(item) == ArmorDonGroup.Plate;

    /// <summary>He can put it on in haste only.</summary>
    public static bool HastyOnly(ItemData item, bool helped) => NeedsHelper(item) && !helped;

    /// <summary>
    /// The rounds it takes to put <paramref name="item"/> on. Help halves the time where note 1 says so: the minutes of mail, and the
    /// haste with plate. Plate without help is put on in haste, whatever is asked.
    /// </summary>
    public static int Rounds(ItemData item, bool helped, bool hasty)
    {
        switch (Group(item))
        {
            case ArmorDonGroup.Light: return hasty ? 5 : Minute;
            case ArmorDonGroup.Mail: return hasty ? Minute : Half(4 * Minute, helped);
            case ArmorDonGroup.Plate: return hasty || !helped ? Half(4 * Minute, helped) : 4 * Minute;
            default: return 0;
        }
    }

    /// <summary>The rounds it takes to take <paramref name="item"/> off; plate takes <paramref name="plateMinutes"/>, 1d4+1, and at most 5.</summary>
    public static int RemoveRounds(ItemData item, bool helped, int plateMinutes = 5)
    {
        switch (Group(item))
        {
            case ArmorDonGroup.None: return 0;
            case ArmorDonGroup.Plate: return Half(plateMinutes * Minute, helped);
            default: return Half(Minute, helped);
        }
    }

    private static int Half(int rounds, bool helped) => helped ? rounds / 2 : rounds;

    /// <summary>
    /// The rounds of the whole change, the worn armor off and the other one on; a robe in its place is an item like another and takes a
    /// round. The longest it can take, unless <paramref name="plateMinutes"/> were rolled.
    /// </summary>
    public static int ChangeRounds(ItemData worn, ArmorChange change, int plateMinutes = 5)
    {
        bool helped = change.Helper != null;
        int off = worn != null && !worn.IsArmor ? 1 : RemoveRounds(worn, helped, plateMinutes);
        return off + Rounds(change.Item, helped, change.Hasty);
    }

    /// <summary>Why <paramref name="actor"/> cannot change his armor so, or null. Time and the state of whoever takes part are asked elsewhere.</summary>
    public static string Refusal(CharacterController actor, ArmorChange change)
    {
        Inventory inv = EquipmentActionRules.InventoryOf(actor);
        if (inv == null || change == null)
            return "no armor is chosen";
        string barred = GameManager.ItemManipulationConditionRefusal(actor) ?? (change.Helper != null ? GameManager.ItemManipulationConditionRefusal(change.Helper) : null);
        if (barred != null)
            return barred;
        if (change.Helper == actor)
            return "nobody helps himself";
        ItemData worn = inv.GetEquipped(EquipSlot.ArmorRobe), item = change.Item;
        if (item == null)
            return Group(worn) == ArmorDonGroup.None ? "no armor is worn" : null;
        if (Group(item) == ArmorDonGroup.None || !item.CanEquipIn(EquipSlot.ArmorRobe) || !inv.Holds(item))
            return item.Name + " cannot be put on";
        if (item == worn && (!worn.DonnedHastily || change.Hasty))
            return item.Name + " is worn already";
        if (!change.Hasty && HastyOnly(item, change.Helper != null))
            return item.Name + " goes on properly only with somebody's help; alone it can be put on in haste (PHB p.123)";
        return null;
    }

    /// <summary>
    /// Gives each change that gains by it a helper out of <paramref name="free"/>, whoever needs one first, then the longest: a helper
    /// serves two (<see cref="ServedByOneHelper"/>), and none of them may change his own armor meanwhile.
    /// </summary>
    public static void AssignHelpers(IEnumerable<(CharacterController Actor, ArmorChange Change)> changes, IEnumerable<CharacterController> free)
    {
        List<(CharacterController Actor, ArmorChange Change)> all = changes.ToList();
        var hands = new Queue<CharacterController>(free.Where(c => all.All(e => e.Actor != c)).SelectMany(c => Enumerable.Repeat(c, ServedByOneHelper)));
        int Time((CharacterController Actor, ArmorChange Change) e, CharacterController helper)
            => ChangeRounds(EquipmentActionRules.InventoryOf(e.Actor)?.GetEquipped(EquipSlot.ArmorRobe), new ArmorChange { Item = e.Change.Item, Hasty = e.Change.Hasty, Helper = helper });
        foreach ((CharacterController Actor, ArmorChange Change) e in all.OrderByDescending(e => NeedsHelper(e.Change.Item) && !e.Change.Hasty).ThenByDescending(e => Time(e, null)))
        {
            e.Change.Helper = null;
            if (hands.Count > 0 && ((NeedsHelper(e.Change.Item) && !e.Change.Hasty) || Time(e, hands.Peek()) < Time(e, null)))
                e.Change.Helper = hands.Dequeue();
        }
    }
}
