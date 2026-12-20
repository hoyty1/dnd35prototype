/// <summary>
/// Unified combat condition catalog.
/// Includes all D&D 3.5e SRD conditions plus existing project-specific tactical states.
/// </summary>
public enum CombatConditionType
{
    None = 0,

    // D&D 3.5e SRD conditions
    Blinded,
    BlownAway,
    Checked,
    Confused,
    Cowering,
    Dazed,
    Dazzled,
    Dead,
    Deafened,
    Disabled,
    Dying,
    EnergyDrained,
    Entangled,
    Exhausted,
    Fascinated,
    Charmed,
    Asleep,
    Fatigued,
    FlatFooted,
    Frightened,
    Grappling,
    Helpless,
    HideousLaughter,
    Incorporeal,
    Invisible,
    KnockedDown,
    Nauseated,
    Panicked,
    Paralyzed,
    Petrified,
    Pinned,
    Prone,
    Shaken,
    Sickened,
    Stable,
    Staggered,
    Stunned,
    Turned,
    Commanded,
    Unconscious,

    Blinking,

    // Bestow Curse conditions (permanent until Remove Curse)
    BestowCurseGeneralPenalty,
    BestowCurseActionLoss,

    // Existing project tactical / status states
    Poisoned,
    Bleeding,
    Grappled,
    Disarmed,
    Feinted,
    ChargePenalty,
    Flanked,
    LostShieldAC,

    // A suggestion's course of activity (the bard's Suggestion, PHB p.29 and p.285; SuggestedConditionData, CHR-026)
    Suggested,

    // A mephit's tormenting breath: -4 AC and -2 on attack rolls for 3 rounds (MM p.181-184; batch 16 step 10)
    Tormented,

    // A chain devil's unnerving gaze: -2 on attack rolls for 1d3 rounds (MM p.54; batch 16 step 12)
    Unnerved,

    // A cloaker's unnerve moan: -2 on attack and damage rolls while the moan lasts (MM p.36; batch 16 step 18, CRE-079)
    UnnervedByMoan,

    // A runner without the Run feat: no Dexterity bonus to AC until its next turn starts (PHB p.144; combat basics step 13, CMB-202)
    Running
}
