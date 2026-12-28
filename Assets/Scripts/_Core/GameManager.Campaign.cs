using UnityEngine;

// The campaign that is played (gameplay loop step 13): its state, its start, and who joins the party.
public partial class GameManager
{
    /// <summary>
    /// Purse, stash, numbers and members of this session, one object for the whole session. Made here and not in Awake,
    /// which runs before the scene's references are set (CORE-009).
    /// </summary>
    public CampaignState Campaign { get; } = new CampaignState();

    /// <summary>
    /// The one place that starts over: at game start, for a new party after a defeat, and at the start and end of a
    /// harness campaign. The gold is <paramref name="gold"/>, the stash is new (<see cref="EnsurePartyStashInitialized"/>
    /// gives it its default items), the clock shows day 1, 7:00, the numbers are zero, nobody belongs to the party yet, and
    /// no use of a ring, rest or crafting day of the last party counts any more (CORE-043).
    /// </summary>
    public void BeginNewCampaign(int gold)
    {
        Campaign.StartingGold = gold;
        PartyGold = gold;
        Campaign.NewStash();
        Campaign.ClearHistory();
        RingUseTracker.Instance.Reset();
        CraftingTimeTracker.Reset();
        Debug.Log($"[Campaign] New campaign | startingGold={gold}");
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
    /// The characters a test preset has put in the place of members join (CORE-004). It shows the slots it has filled and
    /// hides the others; one of those may still hold a hero of a lost party, who does not come back.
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
