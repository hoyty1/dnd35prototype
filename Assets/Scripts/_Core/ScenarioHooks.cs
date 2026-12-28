using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Test instrumentation. Every member is null or false in normal play; rules code must never read these values.
/// The scenario harness (editor only) sets them to observe or steer a fight: force dice through
/// <see cref="RollFilter"/>, record attacks, maneuvers, NPC casts, moves, conditions and phase changes, script
/// turns, trace the stages of every spell cast (<see cref="CastStage"/>), force the initiative head and set the battle-start awareness (<see cref="AwarenessOverride"/>). Raise sites are single null-conditional calls, so the game
/// behaves identically while the hooks are null.
///
/// Handlers run inline inside rules code. Install every observer through <c>Safe</c> (any arity)
/// and every scripted turn through <see cref="SafeTurn"/>: an exception in a harness handler is then
/// recorded in <see cref="HookErrors"/> and logged, and the game path goes on as if no hook were set.
/// A run must fail when <see cref="HookErrors"/> is not empty. Call <see cref="ClearAll"/> when a run
/// ends; the editor-only ScenarioSessionGuard (on leaving Play mode) and the static suite runner
/// (before a pass) also clear leftovers.
/// </summary>
public static class ScenarioHooks
{
    /// <summary>
    /// Replaces a die result after it was drawn: (sides, context, natural) returns the value to use.
    /// The natural roll is always drawn first, so forcing a die never shifts later rolls.
    /// Context is the DiceService context string, or null for DiceRoller and context-free rolls.
    /// A filter that throws or returns a value outside 1..sides is recorded in <see cref="HookErrors"/>
    /// and the natural roll is used.
    /// </summary>
    public static Func<int, string, int, int> RollFilter;

    /// <summary>Every resolved weapon attack roll (CharacterController.PerformSingleAttackWithCrit): attacker, result.</summary>
    public static Action<CharacterController, CombatResult> AttackResolved;

    /// <summary>Every attack of opportunity that was made: threatener, target, trigger, result.</summary>
    public static Action<CharacterController, CharacterController, string, CombatResult> AoOResolved;

    /// <summary>Every CharacterController.ExecuteSpecialAttack call: attacker, target, type, result.</summary>
    public static Action<CharacterController, CharacterController, SpecialAttackType, SpecialAttackResult> ManeuverResolved;

    /// <summary>A spell cast while threatened: caster, spell, cast defensively, spell proceeds, threatener count.</summary>
    public static Action<CharacterController, SpellData, bool, bool, int> ThreatenedCast;

    /// <summary>
    /// A cast begins, right after its action is spent and before Concentration, spell failure, AoOs or counterspells
    /// decide whether it goes off: caster, target (null for an area, summon or Grease cast and a held charge), spell.
    /// Raised for every caster by the cast core's Cost stage (GameManager.ExecuteCast: PerformSpellCast for a PC and,
    /// since batch 11 step 8, TryNPCPerformSpellCast for an NPC, since step 9 PerformAoESpellCast for a PC area cast,
    /// since step 10 the PC summon, Grease and hold casts: PerformSummonMonsterCast, PerformSummonSwarmCast,
    /// PerformGreaseCast and BeginHoldTouchCharge; scroll and wand casts included, the delivery of a held charge not).
    /// </summary>
    public static Action<CharacterController, CharacterController, SpellData> SpellCast;

    /// <summary>
    /// A stage point of a spell cast was reached (CastStageTrace.Mark): caster, spell, stage, detail (may be null).
    /// Raised by every cast (the cast core run by PerformSpellCast, PerformAoESpellCast, TryNPCPerformSpellCast,
    /// PerformSummonMonsterCast, PerformSummonSwarmCast, PerformGreaseCast and BeginHoldTouchCharge;
    /// HandleConcentrationOnCasting) and by
    /// the spell effect handlers when they claim a cast. The scenario harness writes it to a side file
    /// (caststages.jsonl) that is not part of the hashed trace; handlers must not register actors or emit trace events.
    /// </summary>
    public static Action<CharacterController, SpellData, string, string> CastStage;

    /// <summary>
    /// The per-cast context stack went wrong (GameManager.BeginCast, EndCast; batch 11 step 4): a cast ended while another
    /// was on top of the stack, a Ui cast began inside an AI cast, or a Ui exit tried to end an AI cast. The scenario
    /// harness turns it into a 'cast-stack' violation.
    /// </summary>
    public static Action<string> CastStackViolation;

    /// <summary>
    /// A monster special ability or a flight event was resolved (SpecialTrace.Mark; batch 16 step 1): kind (a SpecialTrace
    /// constant), the acting creature, detail (may be null). The scenario harness keeps the marks as data outside the
    /// hashed trace (the soak's special columns); handlers must not register actors or emit trace events. No rules code
    /// raises it yet: each later batch 16 step adds the marks of the ability it builds.
    /// </summary>
    public static Action<string, CharacterController, string> Special;

    /// <summary>A position change: mover, from, to, movement type ("move", "path-move", "teleport", ...).</summary>
    public static Action<CharacterController, Vector2Int, Vector2Int, string> Moved;

    /// <summary>A condition added to or removed from a creature: target, type, added, rounds, source.</summary>
    public static Action<CharacterController, CombatConditionType, bool, int, string> ConditionChanged;

    /// <summary>Every combat log line, before it reaches the panel.</summary>
    public static Action<string> CombatLog;

    /// <summary>GameManager.CurrentPhase changed: old phase, new phase.</summary>
    public static Action<GameManager.TurnPhase, GameManager.TurnPhase> PhaseChanged;

    /// <summary>
    /// Scripted turn for an AI-run actor. Called by AIService.ExecuteNPCTurn after the turn-start rules,
    /// the HP gate and the confused, charmed and fascinated gates. A non-null coroutine replaces the
    /// whole rest of the AI turn, so it also bypasses the automatic stand-up from prone, the
    /// frightened/panicked gate, the Animate Rope escape, the no-target search turn, the turned-undead
    /// gate, the grapple turn, free auras and spittle, and the Resilient Sphere restriction. The provider
    /// must return null for Frightened, Panicked or Turned actors (and for grappling ones unless the
    /// script runs the grapple rules), so the AI applies those compulsions. Install the provider through
    /// <see cref="SafeTurn"/> so a throwing script ends the turn normally instead of stalling it.
    /// </summary>
    public static Func<CharacterController, IEnumerator> ScriptedTurn;

    /// <summary>When non-empty, these combatants go first in initiative, in this order.</summary>
    public static List<CharacterController> ForcedFirstInitiative;

    /// <summary>
    /// Awareness at the battle start (combat basics step 22b, CMB-028): GameManager.StartCombat calls it with the
    /// combatants before the rule (EncounterAwareness.Decide). A non-null answer is the aware list, used as given with no
    /// dice and no log line (the harness's awareness=all, the default, answers every combatant, so every scenario written
    /// before step 22b keeps its hash; a scenario's scripted list answers its actors); null applies the rule
    /// (awareness=rule). Null outside the harness, where the rule always applies.
    /// </summary>
    public static Func<IReadOnlyList<CharacterController>, IEnumerable<CharacterController>> AwarenessOverride;

    /// <summary>
    /// Who answers after a won fight in place of the player's windows (gameplay loop step 5): GameManager reads it once, when
    /// the loot step begins. The harness sets one for every job, so that nothing after the victory touches a creature
    /// before the job's last snapshot. Null outside the harness: UiPostFightDecider answers.
    /// </summary>
    public static IPostFightDecider PostFightDecider;

    /// <summary>
    /// Who makes the choices of a level-up in place of the player's windows (gameplay loop step 7): LevelUpFlow reads it for
    /// each character. The harness sets one for the jobs of a campaign only. Null everywhere else: UiLevelUpDecider answers.
    /// </summary>
    public static ILevelUpDecider LevelUpDecider;

    /// <summary>
    /// Who decides what the party does between the fights of a campaign in place of the player's screen (gameplay loop step
    /// 24). The harness sets one for a campaign job that plays the campaign mode. Null everywhere else: UiDayDecider answers.
    /// </summary>
    public static IDayDecider DayDecider;

    /// <summary>
    /// The foes of a held fight stand on the field: who was prepared, and what begins the fight, which the handler must call
    /// (GameManager.StartHeldFight; gameplay loop step 24). The harness registers its actors in between. Null in play, where
    /// the fight begins in the same call.
    /// </summary>
    public static Action<DungeonEncounterSpawner.SpawnResult, Action> HeldFightPlaced;

    /// <summary>When true, GameManager.Update ignores mouse and keyboard world input.</summary>
    public static bool SuppressPlayerInput;

    /// <summary>Exceptions thrown by hook handlers and invalid filtered rolls since the last <see cref="ClearAll"/>.</summary>
    public static readonly List<string> HookErrors = new List<string>();

    /// <summary>Applies <see cref="RollFilter"/> to a drawn die; returns <paramref name="natural"/> when no filter is set.</summary>
    public static int FilterRoll(int sides, string ctx, int natural)
        => RollFilter == null ? natural : FilterRollChecked(sides, ctx, natural);

    private static int FilterRollChecked(int sides, string ctx, int natural)
    {
        int value;
        try
        {
            value = RollFilter(sides, ctx, natural);
        }
        catch (Exception ex)
        {
            RecordError("RollFilter", ex);
            return natural;
        }

        if (value < 1 || value > sides)
        {
            RecordError("RollFilter", "returned " + value + " for a d" + sides + " (context " + (ctx ?? "none") + "); natural " + natural + " used");
            return natural;
        }
        return value;
    }

    /// <summary>Wraps a hook handler so an exception is recorded instead of escaping into rules code.</summary>
    public static Action<T> Safe<T>(string name, Action<T> handler)
    {
        if (handler == null) return null;
        return a => { try { handler(a); } catch (Exception ex) { RecordError(name, ex); } };
    }

    /// <summary>Wraps a hook handler so an exception is recorded instead of escaping into rules code.</summary>
    public static Action<T1, T2> Safe<T1, T2>(string name, Action<T1, T2> handler)
    {
        if (handler == null) return null;
        return (a, b) => { try { handler(a, b); } catch (Exception ex) { RecordError(name, ex); } };
    }

    /// <summary>Wraps a hook handler so an exception is recorded instead of escaping into rules code.</summary>
    public static Action<T1, T2, T3> Safe<T1, T2, T3>(string name, Action<T1, T2, T3> handler)
    {
        if (handler == null) return null;
        return (a, b, c) => { try { handler(a, b, c); } catch (Exception ex) { RecordError(name, ex); } };
    }

    /// <summary>Wraps a hook handler so an exception is recorded instead of escaping into rules code.</summary>
    public static Action<T1, T2, T3, T4> Safe<T1, T2, T3, T4>(string name, Action<T1, T2, T3, T4> handler)
    {
        if (handler == null) return null;
        return (a, b, c, d) => { try { handler(a, b, c, d); } catch (Exception ex) { RecordError(name, ex); } };
    }

    /// <summary>Wraps a hook handler so an exception is recorded instead of escaping into rules code.</summary>
    public static Action<T1, T2, T3, T4, T5> Safe<T1, T2, T3, T4, T5>(string name, Action<T1, T2, T3, T4, T5> handler)
    {
        if (handler == null) return null;
        return (a, b, c, d, e) => { try { handler(a, b, c, d, e); } catch (Exception ex) { RecordError(name, ex); } };
    }

    /// <summary>
    /// Wraps a scripted-turn provider: a provider or script step (including nested IEnumerator steps)
    /// that throws is recorded and the script stops, so ExecuteNPCTurn returns and the turn ends normally.
    /// </summary>
    public static Func<CharacterController, IEnumerator> SafeTurn(Func<CharacterController, IEnumerator> provider)
    {
        if (provider == null) return null;
        return actor =>
        {
            IEnumerator script;
            try
            {
                script = provider(actor);
            }
            catch (Exception ex)
            {
                RecordError("ScriptedTurn", ex);
                return null;
            }
            return script == null ? null : SafeEnumerate(script);
        };
    }

    private static IEnumerator SafeEnumerate(IEnumerator script)
    {
        while (true)
        {
            object current;
            try
            {
                if (!script.MoveNext())
                    yield break;
                current = script.Current;
            }
            catch (Exception ex)
            {
                RecordError("ScriptedTurn", ex);
                yield break;
            }

            // A nested coroutine is wrapped too, so its exceptions are caught here as well.
            if (current is IEnumerator nested)
                yield return SafeEnumerate(nested);
            else
                yield return current;
        }
    }

    private static void RecordError(string name, Exception ex)
    {
        HookErrors.Add(name + ": " + ex.GetType().Name + ": " + ex.Message);
        Debug.LogException(ex);
    }

    private static void RecordError(string name, string message)
    {
        HookErrors.Add(name + ": " + message);
        Debug.LogWarning("[ScenarioHooks] " + name + ": " + message);
    }

    /// <summary>The names of the hooks that are not inert (and the error count), comma separated, or null when none is set.</summary>
    public static string DescribeSet()
    {
        var set = new List<string>();
        if (RollFilter != null) set.Add(nameof(RollFilter));
        if (AttackResolved != null) set.Add(nameof(AttackResolved));
        if (AoOResolved != null) set.Add(nameof(AoOResolved));
        if (ManeuverResolved != null) set.Add(nameof(ManeuverResolved));
        if (ThreatenedCast != null) set.Add(nameof(ThreatenedCast));
        if (SpellCast != null) set.Add(nameof(SpellCast));
        if (CastStage != null) set.Add(nameof(CastStage));
        if (CastStackViolation != null) set.Add(nameof(CastStackViolation));
        if (Special != null) set.Add(nameof(Special));
        if (Moved != null) set.Add(nameof(Moved));
        if (ConditionChanged != null) set.Add(nameof(ConditionChanged));
        if (CombatLog != null) set.Add(nameof(CombatLog));
        if (PhaseChanged != null) set.Add(nameof(PhaseChanged));
        if (ScriptedTurn != null) set.Add(nameof(ScriptedTurn));
        if (ForcedFirstInitiative != null) set.Add(nameof(ForcedFirstInitiative));
        if (AwarenessOverride != null) set.Add(nameof(AwarenessOverride));
        if (PostFightDecider != null) set.Add(nameof(PostFightDecider));
        if (LevelUpDecider != null) set.Add(nameof(LevelUpDecider));
        if (DayDecider != null) set.Add(nameof(DayDecider));
        if (HeldFightPlaced != null) set.Add(nameof(HeldFightPlaced));
        if (SuppressPlayerInput) set.Add(nameof(SuppressPlayerInput));
        if (HookErrors.Count > 0) set.Add(nameof(HookErrors) + "(" + HookErrors.Count + ")");
        return set.Count == 0 ? null : string.Join(", ", set);
    }

    /// <summary>Resets every hook to its inert value and clears <see cref="HookErrors"/>; read the errors first.</summary>
    public static void ClearAll()
    {
        RollFilter = null;
        AttackResolved = null;
        AoOResolved = null;
        ManeuverResolved = null;
        ThreatenedCast = null;
        SpellCast = null;
        CastStage = null;
        CastStackViolation = null;
        Special = null;
        Moved = null;
        ConditionChanged = null;
        CombatLog = null;
        PhaseChanged = null;
        ScriptedTurn = null;
        ForcedFirstInitiative = null;
        AwarenessOverride = null;
        PostFightDecider = null;
        LevelUpDecider = null;
        DayDecider = null;
        HeldFightPlaced = null;
        SuppressPlayerInput = false;
        HookErrors.Clear();
    }
}
