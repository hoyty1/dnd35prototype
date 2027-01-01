using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// The dead of a campaign (gameplay loop step 33; the owner's decision W2): they are entered when they have died, lose their place, and
// the party goes on without them. Until raising has its rules (step 50) the stand-in for the day off brings them back. The skirmish has
// none of it: there the full rest after every fight raises everybody.
public partial class GameManager
{
    /// <summary>
    /// Enters every member who has died since the last call (<see cref="CampaignState.EnterFallen"/>) and names him in the log. Between the
    /// stages after a fight he leaves the field only when the XP is shared out (<see cref="FinishPostFight"/>), else at once. Called
    /// when a minute after a fight begins, whenever time has passed, and before a fight is placed.
    /// </summary>
    private void EnterTheFallen()
    {
        if (Mode != SessionMode.Campaign)
            return;
        foreach (CampaignMember member in Campaign.Living().Where(m => m.Controller != null && m.Controller.Stats != null && m.Controller.Stats.IsDead).ToList())
        {
            Campaign.EnterFallen(member);
            CombatUI?.ShowCombatLog(CombatLogHelper.CriticalFailure("☠", $"{PartyLog.Who(member.Controller)} is dead. The others take the body with them."));
        }
        if (Campaign.Stage != LoopStage.Fight)
            TakeFallenOffField();
    }

    /// <summary>The dead lose their places: hidden, with their panels, they have no square, no turn, no share of the XP and are nobody's target.</summary>
    private void TakeFallenOffField()
    {
        foreach (CampaignMember member in Campaign.Dead().Where(m => m.Slot >= 0).ToList())
        {
            member.Slot = -1;
            SetPCActiveState(member.Controller, false, PanelOf(member.Controller));
        }
    }

    /// <summary>
    /// Before the stand-in for the day off: the dead have their places again, so that the full rest reaches them. They take no square;
    /// the rest puts everybody on his start square. Returns who came back.
    /// </summary>
    private List<CampaignMember> PutFallenBack()
    {
        List<CampaignMember> fallen = Campaign.Dead().Where(m => m.Controller != null).ToList();
        foreach (CampaignMember member in fallen)
        {
            member.Slot = System.Array.FindIndex(PartySlots(), s => ReferenceEquals(s.pc, member.Controller));
            member.Controller.gameObject.SetActive(true);
            GameObject panel = PanelOf(member.Controller);
            if (panel != null)
                panel.SetActive(true);
        }
        return fallen;
    }

    /// <summary>
    /// After the rest has raised them: they are no longer among the dead, look alive and receive the XP held for them (DMG p.41). Their
    /// level loss comes with gameplay loop step 50. Returns who gained a level by it.
    /// </summary>
    private List<CharacterController> WelcomeBack(List<CampaignMember> raised)
    {
        var levelled = new List<CharacterController>();
        foreach (CampaignMember member in raised)
        {
            CharacterController hero = member.Controller;
            int held = member.Fallen.HeldXp, before = hero.Stats.ExperiencePoints;
            member.Fallen = null;
            hero.ShowSpriteOfState();
            if (held > 0 && hero.Stats.AddExperience(held))
                levelled.Add(hero);
            int gained = hero.Stats.ExperiencePoints - before;
            CombatUI?.ShowCombatLog(CombatLogHelper.Success("✨", $"{PartyLog.Who(hero)} is alive again{(gained > 0 ? $" and receives the {gained} XP held for him" : "")}."));
        }
        return levelled;
    }

    private GameObject PanelOf(CharacterController pc) => PartySlots().FirstOrDefault(s => ReferenceEquals(s.pc, pc)).panel;

    /// <summary>Everything a dead member has on him, worn, held and packed, each thing once.</summary>
    internal List<ItemData> GearOf(CampaignMember member)
    {
        Inventory inventory = GetCharacterInventory(member.Controller);
        return inventory == null ? new List<ItemData>() : FightAftermath.ItemsOf(inventory).Concat(inventory.GetEquippedSlotlessItems()).Distinct().ToList();
    }

    /// <summary>All that a dead member has on him goes into the party's stash. It takes no time yet: gameplay loop step 34 gives armor its own.</summary>
    internal void TakeGearOf(CampaignMember member)
    {
        List<ItemData> gear = GearOf(member);
        Inventory inventory = GetCharacterInventory(member.Controller);
        inventory.MeldAllEquipment(); // everything worn comes off as it does one by one: what a ring or a wondrous item does ends
        while (inventory.SlotlessItems.Count > 0 && inventory.UnequipSlotless(0)) { }
        foreach (ItemData item in gear)
        {
            inventory.RemoveItem(item);
            PartyStash.AddItem(item);
        }
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("🎒", $"The party takes {gear.Count} item{(gear.Count == 1 ? "" : "s")} from {PartyLog.Who(member.Controller)}'s body into the stash."));
    }
}
