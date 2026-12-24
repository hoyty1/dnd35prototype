using System;

/// <summary>
/// Inert side channel for the uses of monster special abilities and flight (batch 16 step 1,
/// docs/designs/mm_specials_batch16.md, design choice DC1): the rules code that resolves a breath weapon, a gaze,
/// stench or aura save, a spell-like ability, a flying move, a change of elevation, a fall or a Flyby Attack marks it
/// with <see cref="Mark"/>, and the scenario harness counts the marks in the soak's special columns
/// (Tests.Scenarios.SoakStats.SpecialColumns), writes them to the job's side file special-marks.jsonl and gives them
/// to a scenario's expectations (TraceView.Specials). Outside the harness <see cref="ScenarioHooks.Special"/> is null and
/// <see cref="Mark"/> does nothing: no logging, no dice, no allocation. Callers pass constant strings, or check
/// <c>ScenarioHooks.Special != null</c> before building a detail string. Rules code never reads anything back.
/// The marks are outside the hashed trace, so adding one moves no scenario hash.
/// <para>
/// Batch 16 step 1 defined the channel; each later step adds the marks of the ability it builds (breath: steps 10-11;
/// gaze: 12-13, the saves and the allies' averted eyes since step 12, GazeRules.SaveAtTurnStart; stench: 14; spell-like
/// abilities: 15-17; auras: 18; flight, elevation, falling and Flyby Attack: steps 2-8).
/// </para>
/// </summary>
public static class SpecialTrace
{
    // Kinds (the first hook argument). Constants, so a Mark never allocates.

    /// <summary>A breath weapon was used (any mode): the breather.</summary>
    public const string Breath = "breath";
    /// <summary>A breath's failed-save effect was applied to one creature (petrified, asleep, slowed...): the breather.</summary>
    public const string BreathEffect = "breath-effect";
    /// <summary>A save against a gaze was rolled: the creature that saved (the looker).</summary>
    public const string GazeSave = "gaze-save";
    /// <summary>A gaze save was not needed because the looker averted or shut its eyes (a gazer's ally's 50%, MM p.310): the looker.</summary>
    public const string GazeAvert = "gaze-avert";
    /// <summary>A gaze save was not needed because fog or magical darkness concealed the gazer (20%, DMG p.294): the looker. No soak column counts it.</summary>
    public const string GazeObscured = "gaze-obscured";
    /// <summary>A save against a stench was rolled: the creature that saved.</summary>
    public const string StenchSave = "stench-save";
    /// <summary>A save against another aura (despair, babble, moan, bay, scare, a fear aura) was rolled: the creature that saved.</summary>
    public const string AuraSave = "aura-save";
    /// <summary>A spell-like ability was cast: the caster.</summary>
    public const string SpellLike = "spell-like";
    /// <summary>A move made flying: the mover.</summary>
    public const string FlightMove = "flight-move";
    /// <summary>A creature's elevation changed: the creature.</summary>
    public const string ElevationChange = "elevation-change";
    /// <summary>A creature fell: the creature.</summary>
    public const string Fall = "fall";
    /// <summary>A Flyby Attack (a standard action taken during a flying move, MM p.303): the flier.</summary>
    public const string FlybyAttack = "flyby-attack";

    /// <summary>Raises <see cref="ScenarioHooks.Special"/> when a handler is installed; otherwise does nothing.</summary>
    public static void Mark(string kind, CharacterController actor, string detail = null)
    {
        Action<string, CharacterController, string> hook = ScenarioHooks.Special;
        if (hook != null)
            hook(kind, actor, detail);
    }
}
