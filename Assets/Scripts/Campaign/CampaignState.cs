using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The two ways to play (gameplay loop step 17). The skirmish is the menu of single fights and test presets; the campaign is
/// one party's way from fight to fight. The harness, the static suites and whoever does not choose play the skirmish.
/// </summary>
public enum SessionMode { Skirmish, Campaign }

/// <summary>
/// What a campaign is (gameplay loop step 13): the purse, the stash, the session's numbers, the time (step 14) and who belongs
/// to the party.
/// GameManager.Campaign owns the one that is played, and GameManager.BeginSession starts it over; EconomyService, the
/// screens and GameManager's own PartyGold and PartyStash read it and keep no copy. Plain data: a save would write this
/// object out, without the parts marked NonSerialized.
/// </summary>
[Serializable]
public sealed class CampaignState
{
    /// <summary>How this session is played (step 17); set by GameManager.BeginSession, read through GameManager.Mode.</summary>
    public SessionMode Mode = SessionMode.Skirmish;

    /// <summary>
    /// The level a new party starts at (step 18): 1st in a campaign, 0 XP (PHB p.22, Table 3-2; the owner's decision W1), and
    /// 3rd in the skirmish, as before.
    /// </summary>
    public int StartingLevel => Mode == SessionMode.Campaign ? 1 : 3;

    /// <summary>
    /// What the purse of a new session holds before the party is made, in gp (step 20): nothing in a campaign, where each
    /// character brings the gold of his package or his rolled gold (PHB p.111), and the skirmish's 1,000 as before.
    /// </summary>
    public int StartingGold => Mode == SessionMode.Campaign ? 0 : 1000;
    /// <summary>
    /// The party's one purse (step 16): the store, crafting and the priced spell components of every member are paid from it
    /// (<see cref="PurseOf"/>). It is emptied and filled, never replaced, so whoever listens to it may stay.
    /// </summary>
    public readonly Purse Purse = new Purse(1000 * Purse.CpPerGp);

    public PartyStash Stash = new PartyStash();
    /// <summary>The stash has had its default items, or is meant to stay without them (a campaign's, step 20).</summary>
    public bool StashSeeded;

    // The numbers of the campaign so far.
    public int FightsWon, LootItems, RestsTaken;
    public long XpDefeated;

    /// <summary>The time. It is started over with the campaign, never replaced, so whoever listens to it may stay.</summary>
    public CampaignClock Clock = new CampaignClock();
    /// <summary>The last dawn that was handled, as a time of the campaign's clock; -1 before the first (GameManager.ListenToClock).</summary>
    public long LastDawn = -1;

    /// <summary>
    /// The fight day to come or under way, its fights rolled ahead (step 22): the first when a campaign's party is ready, each
    /// later one when the day off before it begins (step 24). Null in the skirmish.
    /// </summary>
    public FightDay NextDay;
    /// <summary>Where the campaign stands (step 24, GameManager.EnterStage). The skirmish does not use it.</summary>
    public LoopStage Stage;

    /// <summary>Everybody who belongs to the party, living and dead, in the order they joined. Any number: only four have a place.</summary>
    public List<CampaignMember> Members = new List<CampaignMember>();

    public IEnumerable<CampaignMember> Living() => Members.Where(m => m.Fallen == null);
    /// <summary>The living members with one of the four places.</summary>
    public IEnumerable<CampaignMember> Fighters() => Members.Where(m => m.Fallen == null && m.Slot >= 0);
    public IEnumerable<CampaignMember> Dead() => Members.Where(m => m.Fallen != null);

    /// <summary>The member whose object <paramref name="controller"/> is, shown or hidden, or null.</summary>
    public CampaignMember MemberOf(CharacterController controller)
        => controller is null ? null : Members.Find(m => ReferenceEquals(m.Controller, controller));

    public CampaignMember MemberById(string id) => string.IsNullOrEmpty(id) ? null : Members.Find(m => m.Id == id);

    /// <summary>A new member with an id of his own. <paramref name="slot"/> is his place (0-3), or -1 for one without a place.</summary>
    public CampaignMember Join(string name, int slot, CharacterController controller)
    {
        var member = new CampaignMember { Id = Guid.NewGuid().ToString("N"), Name = name, Slot = slot, Controller = controller };
        Members.Add(member);
        return member;
    }

    /// <summary>The character that <paramref name="controller"/> held is gone for good, because the object gets another one.</summary>
    public void Leave(CharacterController controller)
    {
        if (!(controller is null))
            Members.RemoveAll(m => ReferenceEquals(m.Controller, controller));
    }

    /// <summary>
    /// Enters <paramref name="member"/>, who is dead, in the list of the dead: when, of what and at which level he died. Call it before
    /// anybody takes his gear. His share of the fight's XP is added when it is known (<see cref="Fallen.HeldXp"/>), and he keeps his
    /// place until he is taken off the field (GameManager.TakeFallenOffField). Once is enough: a second call changes nothing.
    /// </summary>
    public Fallen EnterFallen(CampaignMember member)
        => member.Fallen ??= new Fallen
        {
            DiedAt = Clock.Now,
            Cause = member.Controller.Stats.DeathCause ?? "wounds",
            Level = Math.Max(1, member.Controller.Stats.Level)
        };

    /// <summary>An empty stash. <see cref="EnsureStash"/> gives it the default items, unless it is to stay empty.</summary>
    public void NewStash(bool stayEmpty = false)
    {
        Stash = new PartyStash();
        StashSeeded = stayEmpty;
    }

    /// <summary>There is a stash, and it has had its default items once.</summary>
    public void EnsureStash()
    {
        Stash ??= new PartyStash();
        if (StashSeeded)
            return;
        Stash.SeedDefaultItemsIfEmpty();
        StashSeeded = true;
    }

    /// <summary>Day 1, 7:00, and no dawn handled.</summary>
    public void StartClockOver()
    {
        Clock.StartOver();
        LastDawn = -1;
    }

    /// <summary>
    /// The numbers and the clock at zero, no dawn handled, no fight day rolled, nobody in the party. Mode, gold and stash: GameManager.BeginSession.
    /// </summary>
    public void ClearHistory()
    {
        FightsWon = LootItems = RestsTaken = 0;
        XpDefeated = 0;
        NextDay = null;
        Stage = LoopStage.Morning;
        StartClockOver();
        Members.Clear();
    }
}

/// <summary>One who belongs to the party, by identity: the place and the object may change, <see cref="Id"/> does not.</summary>
[Serializable]
public sealed class CampaignMember
{
    /// <summary>Made once, when the member joins.</summary>
    public string Id;
    public string Name;
    /// <summary>0-3 while the member has one of the four places, shown or hidden; -1 without one, or dead.</summary>
    public int Slot = -1;
    /// <summary>The hour of day at which each divine class prays (step 36 fills it).</summary>
    public Dictionary<string, int> PrayerHour = new Dictionary<string, int>();
    /// <summary>Null while alive (<see cref="CampaignState.EnterFallen"/>).</summary>
    public Fallen Fallen;
    [NonSerialized] public CharacterController Controller;
}

/// <summary>How a member died.</summary>
[Serializable]
public sealed class Fallen
{
    /// <summary>The time of the campaign's clock.</summary>
    public long DiedAt;
    /// <summary>In words: "wounds", or what else is noted in <see cref="CharacterStats.DeathCause"/>.</summary>
    public string Cause;
    /// <summary>His share of the fight he died in, before a multiclass penalty: he receives it when he lives again (DMG p.41), else never.</summary>
    public int HeldXp;
    public int Level;
}
