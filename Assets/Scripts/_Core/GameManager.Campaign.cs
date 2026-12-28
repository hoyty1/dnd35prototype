using UnityEngine;

// The campaign that is played (gameplay loop step 13): its state, its start, and who joins the party.
public partial class GameManager
{
    /// <summary>
    /// Purse, stash, numbers and members of this session, one object for the whole session. Made here and not in Awake,
    /// which runs before the scene's references are set (CORE-009).
    /// </summary>
    public CampaignState Campaign { get; } = new CampaignState();

    /// <summary>Skirmish or campaign (gameplay loop step 17): what the player chose in the start menu, else the skirmish.</summary>
    public SessionMode Mode => Campaign.Mode;

    /// <summary>
    /// The one place that starts over: at game start, with a choice in the start menu, for a new party after a defeat, and at
    /// the start and end of a harness campaign. The clock shows day 1, 7:00, the numbers are zero, nobody belongs to the
    /// party yet, and no use of a ring, rest or crafting day of the last party counts any more (CORE-043). The new party is
    /// of <see cref="CampaignState.StartingLevel"/>. A campaign begins with an empty purse and a stash that stays empty until
    /// the party fills it; the skirmish has <see cref="CampaignState.StartingGold"/> and the default items, which
    /// <see cref="EnsurePartyStashInitialized"/> puts in the stash (gameplay loop step 20).
    /// </summary>
    public void BeginSession(SessionMode mode)
    {
        Campaign.Mode = mode;
        PartyGold = Campaign.StartingGold;
        Campaign.NewStash(stayEmpty: mode == SessionMode.Campaign);
        Campaign.ClearHistory();
        RingUseTracker.Instance.Reset();
        CraftingTimeTracker.Reset();
        Debug.Log($"[Campaign] New session | mode={mode} | startingGold={Campaign.StartingGold}");
    }

    /// <summary>
    /// A campaign can be ended while it waits at the encounter list or at the screen between fights, and none of that
    /// screen's windows lies over it.
    /// </summary>
    public bool CanGiveUpCampaign => Mode == SessionMode.Campaign && (WaitingForEncounterSelection || (CampUI != null && CampUI.IsOpen));

    /// <summary>
    /// The player ends the running campaign, after a warning (the owner's decision W15): the party and all it has are gone,
    /// and the start menu opens, the only door to the skirmish.
    /// </summary>
    public void GiveUpCampaign()
    {
        if (!CanGiveUpCampaign)
            return;
        Debug.Log("[Campaign] The player gave up the campaign.");
        EncounterSelectionUI?.Close();
        WaitingForEncounterSelection = false;
        StartNewPartyAfterDefeat();
    }

    /// <summary>The four party slots with their panels, in order.</summary>
    private (CharacterController pc, GameObject panel)[] PartySlots() => new[]
    {
        (PC1, CombatUI != null ? CombatUI.PC1Panel : null),
        (PC2, CombatUI != null ? CombatUI.PC2Panel : null),
        (PC3, CombatUI != null ? CombatUI.PC3Panel : null),
        (PC4, CombatUI != null ? CombatUI.PC4Panel : null),
    };

    /// <summary>
    /// A new party of <paramref name="partySize"/> fills the first slots. The others lose the hero of an earlier party with
    /// everything he had on him and are as at game start, but hidden: no stats and no inventory, so they count for no level,
    /// no fight and no rest (CORE-044).
    /// </summary>
    private void EmptyPartySlotsBeyond(int partySize)
    {
        (CharacterController pc, GameObject panel)[] slots = PartySlots();
        for (int i = partySize; i < slots.Length; i++)
        {
            if (slots[i].pc != null)
            {
                ResetPCSlotForNewCharacter(slots[i].pc);
                if (slots[i].pc.InventoryComp != null)
                    DestroyImmediate(slots[i].pc.InventoryComp);
                slots[i].pc.Stats = null;
            }
            SetPCActiveState(slots[i].pc, false, slots[i].panel);
        }
    }

    /// <summary>
    /// The character in party slot <paramref name="pc"/> joins the party, unless he belongs to it already. Call it when a
    /// slot has got a new character; the one it held left in <see cref="ResetPCSlotForNewCharacter"/>.
    /// </summary>
    private void EnterPartyMember(CharacterController pc)
    {
        if (pc == null || pc.Stats == null || Campaign.MemberOf(pc) != null)
            return;
        int slot = System.Array.IndexOf(new[] { PC1, PC2, PC3, PC4 }, pc);
        Campaign.Join(pc.Stats.CharacterName, slot, pc);
    }

    /// <summary>
    /// The gold of a new member's starting kit goes into the party's one purse (delegated RAW reading 2026-12-28, R32): what
    /// he rolled in place of a package, or a package's own gold, which is rolled here. The class's own kit has none.
    /// </summary>
    private void GiveStartingGold(CharacterController pc, CharacterCreationData data)
    {
        if (data.Kit == KitKind.Legacy)
            return;
        if (data.Kit == KitKind.Package)
            data.StartingGold = StartingKits.RollPackageGold(data.PackageId);
        Campaign.Purse.Add(data.StartingGold * (long)Purse.CpPerGp);
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("💰", $"{PartyLog.Who(pc)} brings {data.StartingGold} gp to the party's purse ({Purse.Format(Campaign.Purse.Copper)})."));
    }

    /// <summary>
    /// The characters a test preset has put in the place of members join (CORE-004). It shows the slots it has filled and
    /// hides the others; in a scenario job one of those may still hold a hero of an earlier job, who does not come back.
    /// </summary>
    private void EnterTestPartyMembers()
    {
        foreach (CharacterController pc in new[] { PC1, PC2, PC3, PC4 })
            if (pc != null && pc.gameObject.activeSelf)
                EnterPartyMember(pc);
    }

    /// <summary>Everybody in the four slots who does not belong to the party yet joins it: the default characters.</summary>
    private void EnterPartyMembers()
    {
        EnterPartyMember(PC1);
        EnterPartyMember(PC2);
        EnterPartyMember(PC3);
        EnterPartyMember(PC4);
    }
}
