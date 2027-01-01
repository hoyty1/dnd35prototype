using System.Collections.Generic;
using DND35e.Treasure;

/// <summary>
/// What one won fight leaves behind, on its way from the last blow to the next fight (GameManager.RunPostFight; gameplay
/// loop step 5). The stages fill it, the decider reads it.
/// </summary>
public sealed class PostFightContext
{
    /// <summary>The party members who took part, from the fight's start: the ones the XP is divided among (DMG p.37), the dead too.</summary>
    public List<CharacterController> Fighters = new List<CharacterController>();

    /// <summary>The random treasure (DMG Table 3-5), or null when nobody was defeated.</summary>
    public TreasureResult Treasure;

    /// <summary>The treasure's gems, art and items as items, appraised, or null without a treasure.</summary>
    public TreasureItemConverter.ConversionResult Converted;

    /// <summary>What can be picked up: the gear of the defeated, what lies on the ground, the treasure's items.</summary>
    public List<LootCollectionUI.LootStackEntry> Loot = new List<LootCollectionUI.LootStackEntry>();

    /// <summary>The treasure's coins, already in the party's purse.</summary>
    public int CoinsGp;

    /// <summary>How many items went into the stash (GameManager.TakeLoot counts them).</summary>
    public int LootedCount;

    /// <summary>The XP award, already credited, or null when there was nobody or nothing to award.</summary>
    public ExperienceCalculator.CombatXPResult Experience;

    /// <summary>Who goes through a new level now: whoever gained one by it, and later those who came back from the dead and gained one by what was held for them.</summary>
    public List<CharacterController> LevelledUp = new List<CharacterController>();

    /// <summary>The gate was answered with yes and the aftermath stage ran.</summary>
    public bool AftermathRan;

    /// <summary>
    /// The party gets the full rest (GameManager.RestorePartyAfterCombat). False: it only leaves the field and carries on as it
    /// is. The game sets it (GameManager.NewPostFightContext): true after every fight of the skirmish, in a campaign only after
    /// the last fight of a day, where it stands in for the day off until gameplay loop step 57. A test's decider may change it
    /// until the rest stage.
    /// </summary>
    public bool FullRest = true;
}
