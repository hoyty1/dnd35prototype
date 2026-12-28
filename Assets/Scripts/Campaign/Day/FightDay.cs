using System;
using System.Collections.Generic;
using Random = UnityEngine.Random;

/// <summary>
/// A fight day (gameplay loop step 22): its encounters are rolled together, ahead of time, and held until each begins.
/// CampaignState.NextDay has the one to come; <see cref="FightDayRoller"/> makes it. Plain data, so a save can write it out.
/// Neither a level gained later nor a longer day off changes its fights (delegated RAW reading R29).
/// </summary>
[Serializable]
public sealed class FightDay
{
    /// <summary>The campaign's first fight day is 1.</summary>
    public int Number;
    /// <summary>The party's level when the day was rolled: it chose the table and the number of fights.</summary>
    public int PartyLevelAtRoll;
    /// <summary>In the order they come.</summary>
    public List<HeldEncounter> Fights = new List<HeldEncounter>();
    /// <summary>How many have been fought, so the index of the next one.</summary>
    public int Fought;
    /// <summary>The campaign clock's time at which the next fight begins at the latest. Each morning, break and day off sets it (GameManager.EnterStage).</summary>
    public long NextFightAt;
}

/// <summary>
/// One encounter of a day to come: who is there is settled, down to the number and the kinds, and nobody stands anywhere yet.
/// It keeps the definition and not the stat blocks; preparing it rolls nothing, so it gives the same creatures each time
/// (<see cref="HeldEncounterTruth"/>). Awareness, hiding and initiative are left for the fight.
/// </summary>
[Serializable]
public sealed class HeldEncounter
{
    /// <summary>"day-3/fight-2".</summary>
    public string Id;
    /// <summary>The dungeon table it was rolled on (DMG p.79-81); that one's d% may have led to another.</summary>
    public int TableLevel;
    /// <summary>
    /// Counts fixed, no dice left in it. Its Name is the table row's own text, not who comes (the row's dice, hydras with fewer
    /// heads): never show it to the player.
    /// </summary>
    public EncounterDefinition Definition;
    /// <summary>The seed of what is still rolled when the creatures are placed, such as the charges of a wand: <see cref="WithSpawnDice{T}"/>.</summary>
    public int SpawnSeed;
    /// <summary>What the party has learned about it, the only part a screen may show.</summary>
    public PartyIntel Known = new PartyIntel();
    /// <summary>What the party did to it beforehand; null: nothing.</summary>
    public EncounterChanges Changes;

    /// <summary>Runs <paramref name="spawn"/> with this encounter's own dice, the same each time, and then puts the game's dice back as they were.</summary>
    public T WithSpawnDice<T>(Func<T> spawn)
    {
        Random.State outside = Random.state;
        Random.InitState(SpawnSeed);
        try
        {
            return spawn();
        }
        finally
        {
            Random.state = outside;
        }
    }
}

/// <summary>What the party knows about an encounter to come. Nothing writes it yet (asking around and scouting are later work).</summary>
[Serializable]
public sealed class PartyIntel
{
    public List<IntelFact> Facts = new List<IntelFact>();
}

/// <summary>One thing the party has learned; its contents come with what finds it out.</summary>
[Serializable]
public sealed class IntelFact
{
}

/// <summary>What sabotage changed in an encounter to come; later work.</summary>
[Serializable]
public sealed class EncounterChanges
{
}
