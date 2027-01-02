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
    /// Opens the screen between fights. <paramref name="goOn"/> is called once, when the player goes on and has answered what there is to
    /// ask; the screen is shut by then. A morning asks about unprepared casters who can still prepare, and its hour passes before the
    /// fight (R3), so it lists what would be over by then. A break asks nothing: the fight begins in the next round (the owner's
    /// decision W11). Nor does the day off, for the morning follows it.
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
        void LetPass(long rounds, Action passed) => ConfirmWhatEnds(rounds, "Wait", () =>
        {
            WaitInCamp(context, rounds);
            passed();
        });
        CampUI.Open(CombatUI.GetComponentInParent<UnityEngine.Canvas>().transform, context, CampEntries(context.Kind), () => CampPartyText(context), () =>
        {
            if (context.Kind != CampKind.Morning)
            {
                Leave();
                return;
            }
            _subWindowHome = CampUI.Show; // for the spell window the question may lead to
            ConfirmUnpreparedCasters(() => ConfirmWhatEnds(context.TimeLeft, "To the fight", Leave), "Go On Anyway", WhoCanPrepare(context.Kind));
        }, LetPass, CampLogText);
        StartMenuUI?.RaiseEndCampaignButton(); // the screen may follow the last one, or the encounter list, within a frame
    }

    private void CloseCamp()
    {
        WaitingForCamp = false;
        _subWindowHome = null;
        CampUI?.Close();
    }

    /// <summary>
    /// Lists what would be over on the party when <paramref name="rounds"/> rounds have passed, and who loses hit points meanwhile or may, and
    /// asks; <paramref name="proceed"/> follows at once when there is nothing to list.
    /// </summary>
    private void ConfirmWhatEnds(long rounds, string proceedLabel, Action proceed)
    {
        List<CharacterController> party = MembersOnField();
        List<string> ends = PartyCards.EndingWithin(party, rounds);
        List<string> losing = party.Select(c => (Who: c, What: LossWithin(c, rounds))).Where(l => l.What != null).Select(l => l.Who.Stats.CharacterName + " " + l.What).ToList();
        if (rounds <= 0 || ends.Count + losing.Count == 0)
        {
            proceed();
            return;
        }
        var lines = new List<string>();
        if (ends.Count > 0)
            lines.Add($"These will be over when {CampContext.Words(rounds)} have passed:\n" + string.Join("\n", ends));
        lines.AddRange(losing);
        CampUI.Ask(string.Join("\n\n", lines), proceedLabel, proceed);
    }

    /// <summary>
    /// How <paramref name="c"/> loses hit points while <paramref name="rounds"/> pass, or null when he does not: round by round when he bleeds
    /// or is dying (PHB p.145), and when nobody has tended him by the rolls that fall in that time, each hour while he lies there and at
    /// dawn once he is awake (PHB p.146, <see cref="RecoveryRules"/>).
    /// </summary>
    private string LossWithin(CharacterController c, long rounds)
    {
        if (BleedingRules.IsBleeding(c))
            return "bleeds and loses hit points each round.";
        if (c.CurrentHPState == HPState.Dying)
            return "is dying and loses a hit point each round until he is stable.";
        if (!RecoveryRules.IsUntended(c))
            return null;
        if (RecoveryRules.RollsToWake(c))
            return c.WakingRollRounds <= rounds ? "lies untended and may lose a hit point each hour." : null;
        return c.CurrentHPState == HPState.Disabled && Campaign.Clock.RoundsUntil(CampaignClock.DawnHour) <= rounds ? "has had no help and may lose a hit point at dawn." : null;
    }

    /// <summary>
    /// What can be done between fights. What takes time says so in its refusal when too little is left. Not in a break: preparing
    /// spells, which would fill a spent slot again (until gameplay loop step 36 gives it its time and its rule), and treating a disease,
    /// whose patient must come from eight hours of rest (DMG p.293). Nowhere but on the day off:
    /// crafting, for an item takes at least a day (DMG p.283). On the day off nothing that costs time, until step 42.
    /// </summary>
    private IEnumerable<ICampEntry> CampEntries(CampKind kind)
    {
        if (kind != CampKind.DayOff)
        {
            yield return new PickEntry("cast", "Cast a spell", c => CampPicker.CanCast(this) ? c.RefusalForTime(1) : "Nobody in the party has a spell to cast.", () => CampPicker.Cast(this), this);
            yield return new PickEntry("items", "Use an item", c => CampPicker.HasItems(this) ? c.RefusalForTime(1) : "Nobody carries anything to use.", () => CampPicker.UseItem(this), this);
        }
        if (kind == CampKind.Break)
            yield return new PickEntry("tend", "Tend somebody", c => CampPicker.CanTend(this) ? c.RefusalForTime(1) : "Nobody needs first aid, and nobody can heal by touch.", () => CampPicker.Tend(this), this);
        if (kind == CampKind.Morning)
            yield return new PickEntry("treat", "Treat a disease", c => CampPicker.IsAnybodyIll(this) ? c.RefusalForTime(HealSkillRules.DiseaseRounds) : "Nobody has a disease that can be treated.", () => CampPicker.Treat(this), this);
        if (kind != CampKind.DayOff)
        {
            var plan = new Dictionary<CharacterController, ArmorChange>();
            yield return new PickEntry("armor", "Change armor", c => CampPicker.HasArmor(this) ? c.RefusalForTime(1) : "Nobody has any armor.", () => CampPicker.ChangeArmor(this, plan), this);
        }
        yield return new PickEntry("gear", "Take the gear of the dead", _ => !Campaign.Dead().Any() ? "Nobody of the party is dead." : CampPicker.HasGearOfTheDead(this) ? null : "The dead have nothing left on them.", () => CampPicker.GearOfTheDead(this), this);
        yield return new WindowEntry("inventory", "Inventory and stash", () => null, OpenInventoryFromPreCombat, this);
        yield return new WindowEntry("store", "Store", () => null, OpenStoreFromPreCombat, this);
        if (kind != CampKind.Break)
            yield return new WindowEntry("spells", "Prepare spells",
                () => !GetActivePartyMembersForPreCombat().Any(IsPreparedCaster) ? "Nobody in the party prepares spells."
                    : WhoCanPrepare(kind).Count == 0 ? "Who prepares spells has cast one today: a spent slot stays empty until after the next rest." : null,
                _ => OpenSpellPreparationFromPreCombat(WhoCanPrepare(kind)), this);
        if (kind == CampKind.DayOff)
            yield return new WindowEntry("crafting", "Crafting workshop",
                () => FirstCrafter(GetActivePartyMembersForPreCombat()) != null ? null : "Nobody in the party has an item creation feat.", OpenCraftingWorkshopFromPreCombat, this);
    }

    /// <summary>
    /// The prepared casters whose spells can be chosen now: on a morning only those who have spent no slot yet, because the window fills a
    /// spent one again, which the rule forbids until the next rest. That is stricter than the rule, as the closed break is: whoever has cast
    /// may still fill the slots he left open (PHB p.178), and those of another class. Gameplay loop step 36 goes by the slot.
    /// </summary>
    private List<CharacterController> WhoCanPrepare(CampKind kind)
        => GetActivePartyMembersForPreCombat().Where(c => IsPreparedCaster(c) && (kind != CampKind.Morning || !c.Spellcasting.SpellSlots.Exists(s => s != null && s.IsUsed))).ToList();

    /// <summary>An entry that puts rows to choose from in the place of the list (<see cref="CampPicker"/>).</summary>
    private sealed class PickEntry : ICampEntry
    {
        private readonly string _label;
        private readonly Func<CampContext, string> _refusal;
        private readonly Func<List<CampPick>> _rows;
        private readonly GameManager _gm;

        public PickEntry(string id, string label, Func<CampContext, string> refusal, Func<List<CampPick>> rows, GameManager gm)
        {
            Id = id;
            _label = label;
            _refusal = refusal;
            _rows = rows;
            _gm = gm;
        }

        public string Id { get; }
        public string Label(CampContext c) => _label;
        public string Refusal(CampContext c) => _refusal(c);
        public void Open(CampContext c, Action back) => _gm.CampUI.OpenPicker(_label, _rows); // its "Back" shows the list again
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

    /// <summary>A card for each member, the dead last, then the lines of the casters as in the pre-combat hub.</summary>
    private string CampPartyText(CampContext context)
        => string.Join("\n", MembersOnField().Select(pc => PartyCards.Of(pc, context.Kind == CampKind.Morning ? context.TimeLeft : 0))
            .Concat(Campaign.Dead().Select(PartyCards.OfFallen)).Append("").Concat(BuildSpellPreparationStatusLines(GetActivePartyMembersForPreCombat())));

    /// <summary>The end of the combat log: what came of the last fight and what was done since.</summary>
    private string CampLogText()
    {
        List<string> lines = CombatUI != null ? CombatUI.GetComponent<CombatLogPanel>()?.GetAllMessages() : null;
        if (lines == null)
            return "";
        int first = lines.Count, letters = 0;
        while (first > 0 && lines.Count - first < MostLogLines)
        {
            letters += lines[first - 1].Length + 1;
            if (letters > MostLogLetters && first < lines.Count)
                break;
            first--; // whole messages only, for each closes its own color tags
        }
        return string.Join("\n", lines.Skip(first));
    }

    /// <summary>
    /// The log's end in messages and, one message being a line or a whole attack, in letters: one text object draws about 16,000 (65,000
    /// corners, four to a letter), and what it cannot draw would be the newest.
    /// </summary>
    private const int MostLogLines = 60, MostLogLetters = 12000;
}
