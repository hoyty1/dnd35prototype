using System;
using System.Collections.Generic;
using System.Linq;

// The screen between the fights of a campaign (gameplay loop step 23): what CampUI shows, and the way into its windows and
// back. UiDayDecider opens it for each morning, break and day off (GameManager.CampaignLoop.cs).
public partial class GameManager
{
    /// <summary>The screen, or null until it is opened for the first time.</summary>
    public CampUI CampUI { get; private set; }

    /// <summary>The screen between fights is open, or one of its windows is.</summary>
    public bool WaitingForCamp { get; private set; }

    /// <summary>
    /// Where a window that can be opened from more than one screen (store, inventory, spells, crafting) goes back to; null: the
    /// pre-combat hub. Only the hub's windows can start the fight (<see cref="StartFrom"/>).
    /// </summary>
    private Action _subWindowHome;

    /// <summary>
    /// Opens the screen between fights. <paramref name="goOn"/> is called once, when the player goes on and has answered the
    /// question about unprepared casters (not asked on the day off, for the morning follows it); the screen is shut by then.
    /// </summary>
    internal void OpenCamp(CampContext context, Action goOn)
    {
        CloseCamp();
        EnsurePartyStashInitialized();
        EnsureStoreInventoryInitialized();
        PartyStash.Unlock();
        if (CampUI == null)
            CampUI = gameObject.AddComponent<CampUI>();

        WaitingForCamp = true;
        _inputService?.SetInputMode(InputService.InputMode.MenuOpen); // Update leaves the mode alone while this waits
        void Leave()
        {
            CloseCamp();
            goOn();
        }
        CampUI.Open(CombatUI.GetComponentInParent<UnityEngine.Canvas>().transform, context, CampEntries(context.Kind), CampPartyText, () =>
        {
            if (context.Kind == CampKind.DayOff)
            {
                Leave();
                return;
            }
            _subWindowHome = CampUI.Show; // for the spell window the question may lead to
            ConfirmUnpreparedCasters(Leave, "Go On Anyway");
        }, rounds => WaitInBreak(context, rounds));
        StartMenuUI?.RaiseEndCampaignButton(); // the screen may follow the last one, or the encounter list, within a frame
    }

    private void CloseCamp()
    {
        WaitingForCamp = false;
        _subWindowHome = null;
        CampUI?.Close();
    }

    /// <summary>
    /// What can be done between fights. An item takes at least a day to make (DMG p.283), so crafting is there on the day off
    /// only. Nothing here costs time yet; what does asks <see cref="CampContext.RefusalForTime"/> in its refusal.
    /// </summary>
    private IEnumerable<ICampEntry> CampEntries(CampKind kind)
    {
        yield return new WindowEntry("inventory", "Inventory and stash", () => null, OpenInventoryFromPreCombat, this);
        yield return new WindowEntry("store", "Store", () => null, OpenStoreFromPreCombat, this);
        yield return new WindowEntry("spells", "Prepare spells",
            () => GetActivePartyMembersForPreCombat().Any(IsPreparedCaster) ? null : "Nobody in the party prepares spells.", OpenSpellPreparationFromPreCombat, this);
        if (kind == CampKind.DayOff)
            yield return new WindowEntry("crafting", "Crafting workshop",
                () => FirstCrafter(GetActivePartyMembersForPreCombat()) != null ? null : "Nobody in the party has an item creation feat.", OpenCraftingWorkshopFromPreCombat, this);
    }

    /// <summary>An entry that opens one of the hub's windows for the living party.</summary>
    private sealed class WindowEntry : ICampEntry
    {
        private readonly string _label;
        private readonly Func<string> _refusal;
        private readonly Action<List<CharacterController>> _open;
        private readonly GameManager _gm;

        public WindowEntry(string id, string label, Func<string> refusal, Action<List<CharacterController>> open, GameManager gm)
        {
            Id = id;
            _label = label;
            _refusal = refusal;
            _open = open;
            _gm = gm;
        }

        public string Id { get; }
        public string Label(CampContext c) => _label;
        public string Refusal(CampContext c) => _refusal();

        public void Open(CampContext c, Action back)
        {
            _gm._subWindowHome = back;
            _open(_gm.GetActivePartyMembersForPreCombat());
        }
    }

    /// <summary>A line for each member, then those of the casters as in the pre-combat hub.</summary>
    private string CampPartyText()
    {
        List<CharacterController> party = PCs.Where(pc => pc != null && pc.gameObject.activeSelf && pc.Stats != null).ToList();
        IEnumerable<string> members = party.Select(pc =>
            $"{pc.Stats.CharacterName}, {pc.Stats.ClassSummary}: " + (pc.IsDead ? "dead" : $"{pc.Stats.CurrentHP} of {pc.Stats.TotalMaxHP} hp"));
        return string.Join("\n", members.Append("").Concat(BuildSpellPreparationStatusLines(GetActivePartyMembersForPreCombat())));
    }
}
