using System;
using System.Collections.Generic;

/// <summary>
/// The state of one open cast (batch 11, cast_core_batch11.md): its <see cref="SpellCastRequest"/> and the fields the
/// staged cast core (GameManager.ExecuteCast, Spell/Resolution/GameManager.CastCore.cs) fills as the cast runs.
/// GameManager keeps open contexts on a stack (BeginCast and EndCast, Spell/Resolution/GameManager.CastContext.cs): a
/// synchronous AI cast nests on top of a Ui cast that waits for the player, and a pop that does not match the top is a
/// scenario-harness violation.
/// </summary>
public sealed class CastContext
{
    public readonly SpellCastRequest Request;

    /// <summary>The cast's SpellCaster result, once resolved.</summary>
    public SpellResult Result;

    /// <summary>Whether a save negated the effect.</summary>
    public bool EffectNegatedBySave;

    /// <summary>The caster level and save DC the cast uses (filled from batch 11 step 14, CasterLevelRules).</summary>
    public int CasterLevel;
    public int SaveDC;

    /// <summary>
    /// The quickened and spontaneous prefixes of the cast's result log, built once by the Cost stage (SPL-063): the
    /// quickened line, then the spontaneous line, each ending in a newline; empty for a plain cast.
    /// </summary>
    public string LogPrefix = "";

    /// <summary>The actions and spells per day before the spend, for a cancel to give back (moves here with the cast core).</summary>
    internal CastResourceSnapshot Snapshot;

    /// <summary>Set when the context left the cast stack (EndCast, or a combat reset).</summary>
    public bool Ended { get; internal set; }

    /// <summary>The stage the cast core is running or ran last.</summary>
    public CastStage Stage { get; internal set; }

    /// <summary>The outcome FinishCast gave the cast, or null while it runs or waits for the player.</summary>
    public CastOutcome Outcome { get; internal set; }

    /// <summary>
    /// Called with each stage as the cast core enters it (a static test records the sequence). Null in play: the core
    /// then does nothing extra.
    /// </summary>
    public Action<CastStage> StageObserver;

    // ── The current run's state (GameManager.CastCore.cs); a run that re-enters after a dialog starts it again ──

    /// <summary>The continuation ExecuteCast was given; FinishCast calls it once.</summary>
    internal Action<CastOutcome> Done;

    /// <summary>
    /// Set while the run waits for the decider's provocation answer (the PC's AoO prompt). ExecuteCast refuses to start
    /// another run of this context meanwhile (GameManager.RejectCastReentry); ResetRun leaves it alone.
    /// </summary>
    internal bool AwaitingDecider;

    internal bool IsHeldChargeDelivery;
    /// <summary>
    /// The warded target whose Sanctuary save the Ward stage just rolled and passed (batch 12 step 12, D6): a cancel at
    /// the AoO prompt forgets that save (WardSaveLedger.ForgetSanctuarySave), since nothing was attempted. Null otherwise.
    /// </summary>
    internal CharacterController WardSaveRolledAgainst;
    /// <summary>
    /// Set once the run has ended the caster's concentration for this casting (decision D1, batch 11 step 16): at the
    /// provocation, before its rolls, or at the ConcentrationOnCast stage, so the step runs once per run.
    /// </summary>
    internal bool ConcentrationHandled;
    internal bool IsQuickened;
    /// <summary>A quickened cast or a free-action spell (Feather Fall): the round's quickened spell, no provocation (CastActionRules).</summary>
    internal bool CountsAsQuickenedSpell;
    internal bool IsSpontaneousConversion;
    internal int SpontaneousLevel = -1;
    internal string SpontaneousSacrificedSpellId;
    internal bool HasMetamagicApplied;
    internal int SlotLevelToConsume;
    internal SpellcastingComponent SpellComp;
    internal bool SkipFriendlyTouchAttackRoll;
    /// <summary>
    /// Whether the single-target cast's target gives up its save (<see cref="TargetForgoesSave"/>, asked at the
    /// InvisibilityBreak stage; SpellCaster.Cast then records a failed save).
    /// </summary>
    internal bool ForgoesSingleTargetSave;
    internal bool AppliesTrackedEffect;
    internal bool ClaimedByHandler;
    internal bool RetainedHeldChargeOnMiss;
    internal bool CombatEnded;

    /// <summary>
    /// True once the run's combat-end check (GameManager.EvaluateCombatEnd) has run, at the CombatEnd stage or an
    /// effect's exit; FinishCast runs it for a cast that counts as cast and has not (batch 12 step 9, CORE-039).
    /// </summary>
    internal bool CombatEndChecked;

    /// <summary>
    /// The globe of invulnerability around the target of a melee touch spell it excludes, or null: the touch is still
    /// made, and a touch that lands discharges the spell with no effect (GameManager.CastStageGlobe, SpellCaster.Cast;
    /// delegated RAW reading 2026-10-14, SPL-141).
    /// </summary>
    internal LesserGlobeOfInvulnerabilityAreaEffect GlobeAgainstTouch;

    /// <summary>
    /// True when the target of a melee touch spell, or of a held charge's delivery, is a swarm immune to the spell: the
    /// touch is still made, and a touch that lands discharges the spell with no effect, while a missed one holds or keeps
    /// the charge (GameManager.CastStageSwarmImmunity, SpellCaster.Cast; delegated RAW reading 2026-11-30, as the globe's
    /// of 2026-10-14; batch 15 step 13, R10).
    /// </summary>
    internal bool SwarmImmuneAgainstTouch;

    /// <summary>The TargetBlink stage rolled the 50% of a blinking target (PHB p.206), so the touch roll of this spell leaves Blink out (batch 17 step 3).</summary>
    internal bool TargetBlinkRolled;

    /// <summary>The aim the Legality stage accepted for <see cref="SquareAim"/>, held to if it is no longer legal when the spell goes off.</summary>
    internal AttackAim AcceptedAim;

    /// <summary>The square a ray or a touch at what the caster does not see goes to, with whoever is struck there (GameManager.CastStageWard, SpellAimRules; batch 17 step 9); else null.</summary>
    internal AttackAim SquareAim;

    /// <summary>Whether <see cref="SquareAim"/> finds nobody: the spell strikes nothing, and the request's target is not touched by it.</summary>
    internal bool AtNobody => SquareAim != null && SquareAim.Struck == null;

    /// <summary>
    /// Whether the spell went to a square, for a foe its caster does not see, whoever was met there: a ray or a touch
    /// (<see cref="SquareAim"/>), or a held charge delivered by an attack step (<see cref="SpellCastRequest.DeliveryAtSquare"/>).
    /// </summary>
    internal bool WentToSquare => SquareAim != null || Request.DeliveryAtSquare;

    /// <summary>The missiles of a missile spell that the MirrorImage stage's per-missile picks spent on images (SpellCaster.Cast fires the rest).</summary>
    internal int MissilesSpentOnImages;

    /// <summary>
    /// Whether the target could not see the caster just before the InvisibilityBreak stage ended its invisibility (the
    /// +2 and the target's lost Dexterity bonus of an unseen attacker, PHB p.151 Table 8-5): the touch or ray attack the
    /// spell then makes is made unseen (SpellCaster.Cast, the MirrorImage stage, Produce Flame's handler; combat basics
    /// step 7, CMB-235). Null for a cast that did not reach the stage with a single target.
    /// </summary>
    internal UnseenAttacker? UnseenAttackerAtBreak;

    /// <summary>
    /// Who has seen this casting so far, from the Counterspell stage on (OutcomeRecorder, batch 17 step 14; no rule reads it). Null
    /// when the spell was lost before it, and for a held charge's delivery, which is no casting.
    /// </summary>
    internal SpellWatchers Watchers;

    /// <summary>The creatures against which the caster already knows that this cast failed (OutcomeRecorder, batch 17 step 14; no rule reads it); null for none.</summary>
    internal HashSet<CharacterController> KnownToHaveFailedAgainst;

    /// <summary>The cast's result log (with <see cref="LogPrefix"/>), shown once (GameManager.FlushCastLog).</summary>
    internal string ResultLog;
    internal bool ResultLogShown;

    /// <summary>
    /// The console label FlushCastLog puts before the result log when GameManager.LogAttacksToConsole is on, or null for
    /// none (an area handler's log; the generic area loop's is "[AoE Spell] ").
    /// </summary>
    internal string ConsoleLogLabel = "[Spell] ";

    /// <summary>The area handler resolving an area cast (GameManager.SpellHandlerRegistry.cs, batch 11 step 9), once chosen.</summary>
    internal AreaHandlerEntry AreaHandler;

    public CastContext(SpellCastRequest request)
    {
        Request = request ?? new SpellCastRequest();
    }

    /// <summary>
    /// Whether a lesser globe or globe of invulnerability keeps this cast's spell from affecting <paramref name="target"/>
    /// (PHB p.236; LesserGlobeOfInvulnerabilityAreaEffect.DoesAnyGlobeBlockSpell, at the spell's heightened level, PHB p.95), and which
    /// globe does. The cast core's Globe stages test it before any effect (batch 11 step 11, SPL-141); the single-target
    /// stage lets a targeted Dispel Magic, a melee touch and the spells whose own handler cuts the globe out of their burst
    /// through (GameManager.CastStageGlobe).
    /// </summary>
    public bool IsBlockedByGlobe(CharacterController target, out LesserGlobeOfInvulnerabilityAreaEffect blockingGlobe)
    {
        blockingGlobe = null;
        return target != null && Request.Spell != null
               && LesserGlobeOfInvulnerabilityAreaEffect.DoesAnyGlobeBlockSpell(Request.Spell, target, out blockingGlobe);
    }

    /// <summary>
    /// Whether <paramref name="target"/> gives up its save against this cast (PHB p.177; batch 11 step 18): its own decider
    /// answers (SpellSaveRules.TargetForgoesSave, ICastDecider.ForgoSave), yes only against a harmless or beneficial
    /// spell of its own side.
    /// </summary>
    public bool TargetForgoesSave(CharacterController target)
        => SpellSaveRules.TargetForgoesSave(Request.Caster, target, Request.Spell);

    /// <summary>
    /// <paramref name="target"/>'s save against this cast's spell (SpellSaveRules.RollSave): given up when
    /// <see cref="TargetForgoesSave"/>, else one d20 with SaveRules.Modifier for the spell-and-caster context (SPL-018).
    /// </summary>
    public SaveResult RollSave(CharacterController target, SaveType save, int dc, string diceContext = null, int extraModifier = 0)
        => SpellSaveRules.RollSave(Request.Caster, target, Request.Spell, save, dc, diceContext, extraModifier);

    /// <summary>
    /// The caster level check against <paramref name="target"/>'s spell resistance (PHB p.177): d20 + the cast's caster
    /// level (CasterLevelRules.For, a scroll's or wand's own) + Spell Penetration; skipped when it has none (SPL-122).
    /// </summary>
    public SRResult RollSpellResistance(CharacterController target, string diceContext = null)
        => SpellSaveRules.RollSpellResistance(Request.Caster, target, Request.Spell, diceContext, CasterLevelRules.For(Request));

    /// <summary>
    /// Rolls this cast's spell dice with its metamagic (SpellDiceRules.Roll): the request's metamagic, else the one stamped
    /// on its spell clone; Maximize, Empower and both as PHB p.93 and p.97 give them (batch 11 step 19, SPL-038, SPL-097).
    /// </summary>
    public SpellDiceRoll RollSpellDice(SpellDice dice, string diceContext = null)
        => SpellDiceRules.Roll(dice, SpellDiceRules.MetamagicOf(Request.Spell, Request.Metamagic), diceContext);

    /// <summary>Clears the run state before a run of the cast core (a cast suspended at a dialog runs again).</summary>
    internal void ResetRun()
    {
        Result = null;
        EffectNegatedBySave = false;
        LogPrefix = "";
        Outcome = null;
        Done = null;
        IsHeldChargeDelivery = false;
        WardSaveRolledAgainst = null;
        ConcentrationHandled = false;
        IsQuickened = false;
        CountsAsQuickenedSpell = false;
        IsSpontaneousConversion = false;
        SpontaneousLevel = -1;
        SpontaneousSacrificedSpellId = null;
        HasMetamagicApplied = false;
        SlotLevelToConsume = 0;
        SpellComp = null;
        SkipFriendlyTouchAttackRoll = false;
        ForgoesSingleTargetSave = false;
        AppliesTrackedEffect = false;
        ClaimedByHandler = false;
        RetainedHeldChargeOnMiss = false;
        CombatEnded = false;
        CombatEndChecked = false;
        GlobeAgainstTouch = null;
        SwarmImmuneAgainstTouch = false;
        TargetBlinkRolled = false;
        MissilesSpentOnImages = 0;
        UnseenAttackerAtBreak = null;
        Watchers = null;
        KnownToHaveFailedAgainst = null;
        ResultLog = null;
        ResultLogShown = false;
        ConsoleLogLabel = "[Spell] ";
        AreaHandler = null;
    }
}
