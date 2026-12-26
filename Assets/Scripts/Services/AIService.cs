using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DND35.AI;
using DND35.AI.Knowledge;
using DND35.AI.Profiles;
using DND35.AI.Valuation;
using DND35.Magic;
using UnityEngine;
using DND35e.Identifiers;
using Random = UnityEngine.Random;

/// <summary>
/// Centralized NPC AI orchestration and tactical decision-making.
/// GameManager delegates hostile turn decisions and target/movement evaluation to this service.
/// </summary>
public class AIService : MonoBehaviour
{
    public enum AIDifficultyLevel
    {
        Easy,
        Normal,
        Hard
    }

    public enum AIActionType
    {
        Wait,
        Move,
        Attack,
        /// <summary>Unused since batch 14 step 9: SelectBestAction no longer returns it (the maneuver choice is DND35.AI.AiManeuverChooser, AI-027).</summary>
        SpecialManeuver,
        Charge,
        Retreat
    }

    private GameManager _gameManager;

    private System.Func<AIDifficultyLevel> _difficultySource;
    private System.Func<InformationMode> _informationSource;

    /// <summary>
    /// An override of the game setting (batch 14 step 4): null reads GameSettings.aiDifficulty live. The scenario harness
    /// sets it per job and gives the saved value (null included) back at teardown; nothing else writes it.
    /// </summary>
    public AIDifficultyLevel? DifficultyOverride { get; set; }

    /// <summary>
    /// The AI difficulty (batch 14 step 4, C11, Q6 default; AI-012): <see cref="DifficultyOverride"/> when set, else
    /// GameSettings.aiDifficulty read live (default Normal; no menu writes it yet, and a future menu writes that field),
    /// else Normal. Setting it sets the override. Read by the personality blend only, through
    /// DND35.AI.Personality.AiBlend.SettingsDifficulty, which <see cref="Initialize"/> points here: Easy skips the opinion
    /// rows marked MinDifficulty Normal (Sadistic's coup de grace Insist). A creature with no personality plays the same
    /// at every difficulty; Hard equals Normal in batch 14.
    /// </summary>
    public AIDifficultyLevel Difficulty
    {
        get
        {
            if (DifficultyOverride.HasValue)
                return DifficultyOverride.Value;
            GameSettings settings = GameSettings.Instance;
            return settings != null ? settings.aiDifficulty : AIDifficultyLevel.Normal;
        }
        set => DifficultyOverride = value;
    }

    /// <summary>
    /// When on, every finished AI turn of <see cref="AiDecisionTrace"/> is also one collapsed "[AI-TRACE]" Debug.Log line
    /// (batch 14 step 1). Off by default; the trace's ring and counts are kept either way in the editor and development
    /// builds. Never a combat-log line, so no scenario trace hash sees it.
    /// </summary>
    public static bool TraceEnabled { get; set; }

    /// <summary>
    /// The creatures that cast and held a touch charge this turn to move and touch (a HoldCharge candidate, batch 11 step
    /// 27), with the foe they meant to touch: the turn's end moves them into reach and delivers it.
    /// </summary>
    private readonly Dictionary<CharacterController, CharacterController> _heldChargePlans = new Dictionary<CharacterController, CharacterController>();

    public void Initialize(GameManager gameManager)
    {
        _gameManager = gameManager;
        // The personality blend reads the game's difficulty here (batch 14 step 4); read lazily, so GameSettings is
        // only touched when a personality decides.
        _difficultySource = () => Difficulty;
        DND35.AI.Personality.AiBlend.SettingsDifficulty = _difficultySource;
        _informationSource = () => GameSettings.CurrentInformation; // open or fair (batch 17 step 15b)
        DND35.AI.Knowledge.KnowledgeService.InformationSource = _informationSource;
    }

    public void Cleanup()
    {
        _gameManager = null;
        if (_difficultySource != null && DND35.AI.Personality.AiBlend.SettingsDifficulty == _difficultySource)
            DND35.AI.Personality.AiBlend.SettingsDifficulty = null;
        _difficultySource = null;
        if (_informationSource != null && DND35.AI.Knowledge.KnowledgeService.InformationSource == _informationSource)
            DND35.AI.Knowledge.KnowledgeService.InformationSource = null;
        _informationSource = null;
    }

    /// <summary>
    /// True once victory or defeat has been declared (GameManager.EvaluateCombatEnd, CORE-011). A turn in progress
    /// stops at its next step: the AI neither moves nor acts after the combat is over.
    /// </summary>
    private bool CombatEnded()
        => _gameManager == null || _gameManager.CurrentPhase == GameManager.TurnPhase.CombatOver;

    /// <summary>
    /// The context of a save against a creature's aura (ExecuteAura): a fear aura is a fear effect for the bonuses that
    /// apply against fear (SaveRules, CHR-018); a charm or compulsion is an enchantment (the elf's +2, Still Mind) and a
    /// charm gets Inspire Courage's bonus; a sonic aura (a harpy's song, a gibbering mouther's gibbering) can be met with
    /// a bard's countersong (PHB p.29; BardicMusicRules.ApplyCountersong, CHR-026).
    /// </summary>
    public static SaveContext AuraSaveContext(AuraAbilityDefinition aura, CombatConditionType conditionType, CharacterController source = null)
    {
        if (aura == null)
            return SaveContext.None;
        // The bearer (an aura's bearer or a gaze's gazer, batch 16 step 12) as the source: the bonuses that depend on the
        // creature that made the effect apply (an alignment ward, PHB p.266).
        // A fear aura (MM p.309: every fear attack is a mind-affecting fear effect; batch 16 step 18) is a fear effect
        // whatever its condition (the bay's and the moan's panic, the despair's paralysis), so the bonuses against fear apply.
        return new SaveContext(enchantment: aura.IsEnchantment || aura.IsCharm, fear: aura.IsFear || conditionType == CombatConditionType.Frightened,
            label: aura.Name, charm: aura.IsCharm, sonicOrLanguageDependent: aura.IsSonic,
            // A gaze that works as charm person (the spirit naga, MM p.193; batch 16 step 19) gives the spell's +5 to a
            // creature its side threatens or attacks (PHB p.209); it is supernatural, so it is no spell for other bonuses.
            sourceSpell: aura.Effect == AuraEffectType.CharmPerson ? AuraEffectRules.CharmPersonSpell : null, sourceCaster: source);
    }

    /// <summary>
    /// Whether <see cref="ExecuteNPCTurn"/> runs a non-summoned creature with this behaviour and profile through the
    /// ranged-kiter routine: with a profile, a healer (its default route; it melees only when
    /// <see cref="HealerAIProfile.DetermineCombatMode"/> picks melee for a physical attack, a stat comparison made at
    /// run time), not a dragon (its own routine), not DefensiveMelee, otherwise a ranged behaviour or a Ranged
    /// <see cref="AIProfile.CombatStyle"/>; without a profile, a ranged behaviour. The ranged behaviours are RangedKiter
    /// and Ranged ("prefer ranged attacks"), which since batch 13 step 8 runs the same ranged routine and shoots, with or
    /// without a profile (AI-003). The spawn uses the same test to decide which weapon a creature starts holding
    /// (<see cref="Inventory.EquipStartingLoadout"/>, ITM-004).
    /// </summary>
    internal static bool RoutesToRangedTurn(NPCAIBehavior behavior, AIProfile profile)
    {
        // See RunsRangedRoutine for the turn's extra test on the Ranged behaviour (a creature with no ranged means).
        bool rangedBehavior = behavior == NPCAIBehavior.RangedKiter || behavior == NPCAIBehavior.Ranged;
        if (profile == null)
            return rangedBehavior;
        if (profile is HealerAIProfile)
            return true;
        if (profile is DragonAIProfile)
            return false;
        if (behavior == NPCAIBehavior.DefensiveMelee)
            return false;
        return rangedBehavior || profile.CombatStyle == CombatStyle.Ranged;
    }

    /// <summary>
    /// The turn's routing test: <see cref="RoutesToRangedTurn"/>, except that a creature routed there only by the Ranged
    /// behaviour ("prefers ranged attacks"; AI-003, batch 13 step 8) that has no ranged means now
    /// (<see cref="HasRangedMeans"/>: no ranged weapon that can shoot, no throwable weapon, no castable spell beyond touch)
    /// runs the aggressive melee routine, with its charge and its standard-action ranged specials. Such creatures are the
    /// gauth and beholder, whose eye rays are text only (CRE-017), and an archer whose
    /// quiver is empty (AI-073). An AI choice, not a rule: preferring ranged attacks means nothing without one.
    /// </summary>
    private bool RunsRangedRoutine(CharacterController npc, CharacterController target, NPCAIBehavior behavior, AIProfile profile)
    {
        if (!RoutesToRangedTurn(behavior, profile))
            return false;
        bool onlyByRangedBehavior = behavior == NPCAIBehavior.Ranged
            && !(profile is HealerAIProfile)
            && (profile == null || profile.CombatStyle != CombatStyle.Ranged);
        if (onlyByRangedBehavior && !HasRangedMeans(npc, target))
        {
            Debug.Log($"[AI] {npc.Stats.CharacterName} prefers ranged attacks but has no ranged means: aggressive melee routine (AI-003)");
            return false;
        }
        return true;
    }

    /// <summary>
    /// The NPC's turn (<see cref="ExecuteNPCTurnBody"/>), then, when the AI cast and held a touch charge this turn to
    /// reach a foe out of reach (a HoldCharge candidate, batch 11 step 27, SPL-115), the move into reach and the touch
    /// (<see cref="TryDeliverHeldChargeTurn"/>; PHB p.141: in the casting round the caster may move between casting and
    /// touching).
    /// </summary>
    public IEnumerator ExecuteNPCTurn(CharacterController npc, NPCAIBehavior behavior)
    {
        if (npc != null)
        {
            _heldChargePlans.Remove(npc);
            // A height plan lives only within the AI turn that made it (batch 16 step 8 review).
            _heightPlans.Remove(npc);
            _heightLogOnce.Clear();
            _ownRoutineThisTurn = null;
            BeginDecisionRecords(npc);
        }

        yield return _gameManager != null ? _gameManager.StartCoroutine(ExecuteNPCTurnBody(npc, behavior)) : null;

        // Reference checks for the bookkeeping: a summon slain during its own turn leaves play at once and Unity destroys it
        // at the end of that frame (CRE-312), so Unity's null check would skip closing its records depending on frames.
        if (!ReferenceEquals(npc, null) && _heldChargePlans.TryGetValue(npc, out CharacterController plannedTarget))
        {
            _heldChargePlans.Remove(npc);
            if (npc != null && !npc.IsRemovedFromPlay && !CombatEnded() && npc.Stats != null && npc.CanTakeTurnActions())
                yield return _gameManager.StartCoroutine(TryDeliverHeldChargeTurn(npc, plannedTarget));
        }

        if (npc != null && ReferenceEquals(_ownRoutineThisTurn, npc))
        {
            _ownRoutineThisTurn = null;
            yield return _gameManager.StartCoroutine(TryMinimumMoveTurn(npc));
        }

        if (!ReferenceEquals(npc, null))
        {
            _heightPlans.Remove(npc);
            AiDecisionTimer.EndTurn(npc);
            AiDecisionTrace.EndTurn(npc);
        }
    }

    /// <summary>
    /// The creature whose turn went to its own routine this turn, not to a compulsion, a script or a skipped turn (null:
    /// none); <see cref="ExecuteNPCTurn"/> reads it for the last choice below.
    /// </summary>
    private CharacterController _ownRoutineThisTurn;

    /// <summary>
    /// The last choice of a creature whose routine found no use for its whole turn because it is too slow for one square
    /// (batch 17 step 4b; PHB p.163, <see cref="MinimumMoveRules"/>): the full-round action that moves it 5 ft. nearer to the
    /// best target it cannot attack from here, for range or because the attack is not legal (a shot that Solid Fog stops, PHB
    /// p.281). An AI choice under the limits of <see cref="TrySecondApproach"/>: not under a
    /// flier it can never reach, nor toward an undead it turned, nor through a threat when it never provokes.
    /// </summary>
    private IEnumerator TryMinimumMoveTurn(CharacterController npc)
    {
        if (CombatEnded() || npc.IsRemovedFromPlay || npc.Stats == null || !npc.CanTakeTurnActions()
            || !npc.Actions.HasFullRoundAction || !AiLegal.CanUse(npc, ActionIds.MinimumMove, _gameManager))
            yield break;
        Vector2Int? square = ChooseMinimumMoveSquare(npc);
        if (square.HasValue)
            yield return _gameManager.StartCoroutine(_gameManager.ExecuteMinimumMoveForAI(npc, square.Value, _gameManager.GetPlayerMoveSecondsPerStepForAI()));
    }

    /// <summary>The choice of <see cref="TryMinimumMoveTurn"/>: the square to go to, null for none.</summary>
    private Vector2Int? ChooseMinimumMoveSquare(CharacterController npc)
    {
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Movement, npc);
        CharacterController focus = SelectBestTarget(npc, KnowledgeService.KnownTo(npc));
        if (focus == null || AiAttackGuard.Passes(npc, focus) || ApproachCannotReach(npc, focus) || _gameManager.IsTurnedByForAI(focus, npc))
            return null;
        AIProfile profile = GetProfile(npc);
        bool neverProvokes = DND35.AI.Personality.AiBlend.AoOCost(npc, AvoidsAoOs(npc, profile)
            ? DND35.AI.Personality.AiBlend.AoOForbidPrice
            : DND35.AI.Personality.AiBlend.AoOForCeiling) >= DND35.AI.Personality.AiBlend.AoOForbidPrice;
        // It shuns only the threats it sees: one it does not see strikes all the same.
        List<CharacterController> seen = neverProvokes ? KnowledgeService.RulesRoster(npc) : null;
        return MinimumMoveRules.BestSquare(npc, c =>
            _gameManager.WouldBreakTurningAtForAI(npc, c)
                || (seen != null && _gameManager.CheckForAoO(npc, new List<Vector2Int> { c }).Exists(a => seen.Contains(a.Threatener)))
                ? float.NegativeInfinity
                : -KnownPlace.DistanceFrom(npc, c, npc.ElevationFeet, focus, chebyshev: false),
            -KnownPlace.Distance(npc, focus, chebyshev: false));
    }

    /// <summary>
    /// Opens the turn's decision-time record and decision-trace record (batch 14 step 1), keyed by the actor so re-entrant
    /// turns (CORE-012) do not mix. Reads only; a no-op outside the editor and development builds.
    /// </summary>
    private void BeginDecisionRecords(CharacterController npc)
    {
        if (!AiDecisionTimer.Enabled && !AiDecisionTrace.Enabled)
            return;
        string name = npc.Stats != null ? npc.Stats.CharacterName : npc.name;
        int round = _gameManager != null ? _gameManager.CurrentRound : 0;
        AiDecisionTimer.BeginTurn(npc, name, round);
        AIProfile profile = GetProfile(npc);
        AiDecisionTrace.BeginTurn(npc, name, round, profile != null ? profile.ProfileName : "none", string.Empty);
    }

    /// <summary>The trace's name for a chosen creature (batch 14 step 1).</summary>
    private static string TraceName(CharacterController c)
        => c == null ? "none" : c.Stats != null ? c.Stats.CharacterName : c.name;

    /// <summary>
    /// The creature whose turn-start prone choice (ChooseProneStartForAI) kept it down this turn (StayProne, or a crawl that
    /// was made), else null; reset at every AI turn's start. The move after the standard action reads it so a KeepDistance
    /// wish does not stand it up again (BuildAfterStandardActionContext, AfterStandardActionContext.StayingProne).
    /// </summary>
    private CharacterController _stayedProneThisTurn;

    private IEnumerator ExecuteNPCTurnBody(CharacterController npc, NPCAIBehavior behavior)
    {
        _stayedProneThisTurn = null;
        if (_gameManager == null || npc == null || npc.Stats == null || CombatEnded())
            yield break;

        // The turn-start effects, resets and perception already ran (GameManager.OnTurnStarted, SingleNPCTurnFromInitiative).

        bool isSummon = _gameManager.IsSummonedCreature(npc);
        string turnColor = isSummon ? "#66E8FF" : "#FF6666";
        string turnIcon = isSummon ? "✶" : "💀";

        string turnText = PartyView.TurnText(npc, _gameManager.GetSummonDisplayName(npc));
        if (turnText != null)
            _gameManager.CombatUI?.SetTurnIndicator(turnText);
        _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Summon("", $"<color={turnColor}>{turnIcon} {_gameManager.GetSummonDisplayName(npc)}'s turn begins</color>"));
        yield return CombatPacing.Wait(0.6f);
        if (CombatEnded())
            yield break;

        // The turn's compulsions were evaluated once at its start, for every actor (GameManager.TryRunCompulsionTurn, batch 12
        // step 7, decision D4): the branches below read them instead of rolling or building them again.
        TurnCompulsion compulsion = npc.CurrentTurnStart.Compulsion ?? new TurnCompulsion();

        ConfusedBehaviorController.ConfusedTurnDecision confusedDecision = compulsion.Confused;
        if (confusedDecision != null)
        {
            if (confusedDecision.Mode != ConfusedBehaviorController.ConfusedTurnMode.ActNormally)
            {
                yield return _gameManager.StartCoroutine(_gameManager.ExecuteConfusedTurnDecisionForAI(npc, confusedDecision));
                yield break;
            }

            _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🌀", $"{npc.Stats.CharacterName} is confused but acts normally."));
        }

        // Charm only restricts targets: a suggestion, fear or turning takes the turn over first, as on a PC's turn
        // (GameManager.TryRunCompulsionTurn; one precedence for both sides, batch 12 step 7).
        bool compelledBeyondCharm = compulsion.Suggested != null || compulsion.Fear != null || compulsion.Turned;
        if (!compelledBeyondCharm && _gameManager.TryGetCharmedTurnDecisionForAI(npc, out CharmedBehaviorController.CharmedTurnDecision charmedDecision))
        {
            // A charmed creature still acts on its own, so it stands up first like any other
            // prone NPC (CMB-074); a fascinated one takes no actions.
            if (npc.HasCondition(CombatConditionType.Prone) && !npc.IsGrappling() && !npc.HasCondition(CombatConditionType.Fascinated))
            {
                yield return _gameManager.StartCoroutine(_gameManager.TryStandUpFromProneForAI(npc));
                if (CombatEnded() || ThreatSystem.IsMoverIncapacitated(npc))
                    yield break;
            }

            yield return _gameManager.StartCoroutine(_gameManager.ExecuteCharmedTurnDecisionForAI(npc, charmedDecision));
            yield break;
        }

        // A fascinated creature takes no actions: the turn-skip gate skips it (decision D4), and a fascination whose source
        // is gone ends at its turn start for both sides (GameManager.BeginCombatantTurn), so this is only a safety net.
        if (_gameManager.TryGetFascinatedTurnDecisionForAI(npc, out FascinatedBehaviorController.FascinatedTurnDecision fascinatedDecision))
        {
            CharacterController source = fascinatedDecision != null ? fascinatedDecision.CasterSource : null;
            string sourceName = source != null && source.Stats != null ? source.Stats.CharacterName : "nothing";
            _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("👁", $"{npc.Stats.CharacterName} stares blankly at {sourceName} and takes no actions."));
            yield return CombatPacing.Wait(0.25f);
            yield break;
        }

        // A creature under a suggestion follows its course instead of acting (the bard's Suggestion, PHB p.29 and p.285;
        // the same behaviour as a suggested PC's forced turn, CHR-026).
        if (compulsion.Suggested != null)
        {
            yield return _gameManager.StartCoroutine(_gameManager.ExecuteSuggestedTurnDecisionForAI(npc, compulsion.Suggested));
            yield break;
        }

        // ── Scenario harness scripted turn (test instrumentation; null in normal play) ──
        // Runs after the turn-start rules and the HP, confused, charmed, fascinated and suggested gates. A
        // script replaces everything below: the automatic stand-up, the frightened, panicked and turned
        // flight, the Animate Rope escape, the no-target search, the grapple turn, the free spittle
        // and the Resilient Sphere restriction. The harness returns null for Frightened, Panicked or Turned
        // actors, so the forced kinds stay with the AI, and for any actor it wants the AI to run
        // (ScenarioHooks.ScriptedTurn).
        IEnumerator scripted = ScenarioHooks.ScriptedTurn?.Invoke(npc);
        if (scripted != null)
        {
            // A scripted turn makes no AI decision: it is not an AI turn sample (batch 14 step 1).
            AiDecisionTimer.CancelTurn(npc);
            AiDecisionTrace.CancelTurn(npc);
            yield return _gameManager.StartCoroutine(scripted);
            yield break;
        }

        // ── A stationary summon (Insect Plague's locust swarms, PHB p.244; batch 15 step 18 review, SPL-136) ──
        // It stays where it was summoned and pursues no one, so it neither searches nor picks a target: before the target
        // search below (which drops unseen, sanctuaried or sphere-enclosed foes and would send it searching), it only deals
        // its swarm damage and distraction to every creature in its space, automatically (MM p.316: no attack roll, so
        // concealment and invisibility do not matter). The shared movement legality refuses its voluntary movement too
        // (MovementService.CanStartMovement), for every controller.
        if (_gameManager.IsStationarySummon(npc) && GetProfile(npc) is SwarmAI stationarySwarm)
        {
            yield return _gameManager.StartCoroutine(ExecuteSwarmTurn(npc, stationarySwarm, stationarySwarm is IndiscriminateSwarmAI));
            yield break;
        }

        // ── Prone at the turn start (batch 14 step 13, D5, C8) ──
        // Standing up is a move action that provokes (PHB p.141, Table 8-2; CMB-074), crawling 5 feet a move action that
        // provokes (PHB p.142), and nothing makes a prone creature stand: the Role's AIProfile.ChooseProneStart decides. By
        // default it stands, through the same resolution as the PC Stand Up button, unless it is unthreatened, its planned
        // action works prone (a cast, or a crossbow or shuriken shot, PHB p.151) and a foe in view fights at range. Grappling creatures
        // stay down (grapple turn below); a frightened, panicked or turned creature stands for its flight, as before.
        if (npc.HasCondition(CombatConditionType.Prone) && !npc.IsGrappling())
        {
            Vector2Int? crawlSquare = null;
            ProneStartChoice proneChoice = compulsion.Fear == null && !compulsion.Turned
                ? ChooseProneStartForAI(npc, out crawlSquare)
                : ProneStartChoice.StandUp;
            if (proneChoice == ProneStartChoice.Crawl && crawlSquare.HasValue)
            {
                ActionContext crawlCtx = ActionContext.For(ActionIds.Crawl, npc, ActorSource.AI);
                crawlCtx.Cell = crawlSquare.Value;
                var crawl = new ActionOutcome();
                yield return _gameManager.StartCoroutine(_gameManager.RunAIAction(crawlCtx, crawl));
                if (CombatEnded())
                    yield break;
                if (ThreatSystem.IsMoverIncapacitated(npc))
                {
                    Debug.Log($"[AI] {npc.Stats.CharacterName} was dropped by an AoO while crawling — turn ended");
                    yield break;
                }
                if (crawl.Performed)
                {
                    _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{npc.Stats.CharacterName} crawls 5 feet and stays prone."));
                    _stayedProneThisTurn = npc;
                }
                else
                {
                    // A refused crawl spends nothing (ActionCore_Crawl: a barrier, an invalid square, a flight rule): the
                    // creature stands up instead, as before the step, so its move action is not left unused while prone.
                    Debug.Log($"[AI][ProneStart] {npc.Stats.CharacterName}: crawl refused ({crawl.Refusal.Reason}); stands up instead");
                    proneChoice = ProneStartChoice.StandUp;
                }
            }
            else if (proneChoice == ProneStartChoice.StayProne)
            {
                _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{npc.Stats.CharacterName} stays prone and fights from the ground."));
                _stayedProneThisTurn = npc;
            }
            if (proneChoice == ProneStartChoice.StandUp || (proneChoice == ProneStartChoice.Crawl && !crawlSquare.HasValue))
            {
                yield return _gameManager.StartCoroutine(_gameManager.TryStandUpFromProneForAI(npc));
                if (CombatEnded())
                    yield break;
                if (ThreatSystem.IsMoverIncapacitated(npc))
                {
                    Debug.Log($"[AI] {npc.Stats.CharacterName} was dropped by an AoO while standing up — turn ended");
                    yield break;
                }
            }
        }

        // The gaze stance (MM p.310, DR5, DC3; batch 16 step 13): a free choice on its own turn that holds until changed,
        // taken through the catalog's gaze-stance entry the PC's Gaze Stance button runs. Silent without a gazer near.
        // Before the flight branches, so a frightened or turned creature may avert its eyes as it flees (the compulsion
        // filter allows the stance to all but a panicked one, PHB p.311; batch 16 step 13 review).
        TryChooseGazeStanceForAI(npc);
        TryChooseGazeSwitchForAI(npc);

        // A frightened or panicked creature flees from the fear's source (PHB glossary p.310, p.311); the same controller
        // runs a PC's forced flight (GameManager.TryRunCompulsionTurn, owner decision 2026-10-23, Q1).
        if (compulsion.Fear != null)
        {
            yield return _gameManager.StartCoroutine(_gameManager.ExecuteFrightenedTurnDecisionForAI(npc, compulsion.Fear));
            yield break;
        }

        // A turned creature flees from the turner, or cowers when it cannot (PHB p.159; decision D4). Before the target
        // search, so a turned creature that sees no foe still flees instead of searching.
        if (compulsion.Turned)
        {
            yield return _gameManager.StartCoroutine(ExecuteTurnedTurn(npc));
            yield break;
        }
        _ownRoutineThisTurn = npc;

        // Rage (PHB p.25, D10): entering a rage takes no time but only on the barbarian's own turn, so a barbarian decides it
        // at the start of its turn (design choice C6, AI-079: a foe within reach or charge range), through the executor the
        // PC's Rage button runs; the turn goes on.
        _gameManager.TryNPCRageForAI(npc);

        // The Strength domain's feat of strength (PHB p.188, D7, C14): a free action that lasts the round. At the turn start
        // only for a grappling cleric, whose grapple checks use Strength (PHB p.156); every other turn decides it where the
        // melee attack is certain (the melee attack action, the first swing, the charge's attack; batch 14 step 14 review),
        // so a turn that then aids, defends, cures or retreats does not waste the day's use. Only a cleric with Strength,
        // Destruction or Death left gets this far into it.
        _gameManager.TryNPCDomainPowerForAI(npc, DomainPowerSite.TurnStart);

        // An Improved Grab hold with one body part (MM p.310; CMB-148, CMB-149): the AI keeps holding while another foe is
        // within reach to fight; otherwise it lets go (a free action on its turn, delegated RAW reading 2026-10-14, CMB-163)
        // and acts normally. When to let go is an AI design item (AI-064).
        if (npc.TryGetImprovedGrabHold(out CharacterController heldFoe, out _)
            && !AIProfile.HasOtherEnemyInReach(npc, heldFoe, KnowledgeService.KnownTo(npc)))
        {
            string released = npc.ReleaseImprovedGrabHold("no other foe within reach");
            if (!string.IsNullOrEmpty(released))
                _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("🪢", released));
        }

        // Still holding: the hold's Damage check (at -20) in place of its first attack, when it keeps even odds
        // (MM p.310; the same shared path as the PC's Grapple: Damage button, CMB-163).
        if (npc.IsHoldingWithImprovedGrab())
        {
            yield return _gameManager.StartCoroutine(_gameManager.AI_ImprovedGrabHoldDamageCheck(npc));
            if (CombatEnded())
                yield break;
        }

        if (_gameManager.TryExecuteAnimateRopeEscapeForNpc(npc))
        {
            yield return CombatPacing.Wait(0.35f);
            if (CombatEnded())
                yield break;
        }

        // A swarm picks its prey by its own rule (BuildSwarmTargetCandidates): Sanctuary does not keep it off (DR28), and
        // whatever it shares its space with takes its damage, noticed or not (MM p.316).
        if (GetProfile(npc) is SwarmAI swarmProfile && !ResilientSphereAreaEffect.IsCharacterInAnySphere(npc))
        {
            yield return _gameManager.StartCoroutine(ExecuteSwarmTurn(npc, swarmProfile, swarmProfile is IndiscriminateSwarmAI));
            yield break;
        }

        CharacterController targetPC = SelectBestTarget(npc, KnowledgeService.KnownTo(npc));
        if (targetPC == null)
        {
            yield return _gameManager.StartCoroutine(ExecuteSearchTurnWhenNoTargets(npc));
            if (CombatEnded())
                yield break;
            targetPC = SelectBestTarget(npc, KnowledgeService.KnownTo(npc));
            if (targetPC == null)
            {
                var groped = new ActionOutcome();
                yield return _gameManager.StartCoroutine(TryGropeForAI(npc, groped));
                if (CombatEnded() || !npc.CanTakeTurnActions() || groped.CoreOutcome is true)
                    yield break;
                string npcName = npc.Stats != null ? npc.Stats.CharacterName : npc.name;
                _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Failure("", $"{npcName} cannot find a target and keeps searching the battlefield."));
                yield break;
            }

            _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{npc.Stats.CharacterName} spots {targetPC.Stats.CharacterName} after searching."));
        }

        // The weapon fallback (batch 13 step 15, AI-073): a creature that holds no weapon it can fight with (empty hands
        // after a throw or a disarm, a bow with an empty quiver) draws one through the catalog's draw entry at its RAW cost,
        // before its routine reads the weapon in hand (AIProfile.EnsureWeapon).
        if (!npc.IsGrappling())
            AIProfile.EnsureWeapon(npc);

        // A full-round action started last turn is completed now, and a creature limited to one action starts a heavy
        // crossbow's load or a coup de grace (PHB p.142; combat basics step 22, StartedFullRoundRules).
        if (!npc.IsGrappling())
        {
            var startedTurn = new bool[1];
            yield return _gameManager.StartCoroutine(TryStartedFullRoundTurn(npc, targetPC, startedTurn));
            if (CombatEnded())
                yield break;
            if (startedTurn[0])
            {
                yield return CombatPacing.Wait(0.5f);
                if (!KeepsRoutineAfterAbility(npc))
                {
                    yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, targetPC, StyleWithoutProfile(behavior)));
                    yield break;
                }
            }
        }

        if (npc.IsGrappling())
        {
            // A grappling caster may keep its spell up (ConcentrationRules; delegated RAW reading 2026-10-15, PHB p.156,
            // p.176): the same choice as below, against a grapple attack as the other standard action.
            if (TryMaintainConcentrationTurn(npc, targetPC, grappling: true))
            {
                yield return CombatPacing.Wait(0.5f);
                if (!KeepsRoutineAfterAbility(npc))
                {
                    yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, targetPC, StyleWithoutProfile(behavior)));
                    yield break;
                }
            }
            // A grappler may cast a spell the grapple allows (PHB p.156; CMB-101): the cast candidates of the ordinary turn,
            // each through the shared cast legality (CheckLegalityForAI meets GrappleSpellcastRefusal), in place of its grapple
            // actions.
            if (TryGrappledSpellcastForAI(npc, targetPC))
            {
                if (_gameManager.ReadiedCastDeferred) yield return _gameManager.WaitForDeferredReadiedCast(); // a cast waiting for a readied-action answer (combat basics step 17)
                yield return CombatPacing.Wait(0.5f);
                if (!KeepsRoutineAfterAbility(npc))
                {
                    yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, targetPC, StyleWithoutProfile(behavior)));
                    yield break;
                }
            }
            yield return _gameManager.StartCoroutine(RunGrappleTurnForAI(npc));
            if (CombatEnded() || !CanContinueTurnAfterGrappleEnded(npc)) yield break; // free pin release (CMB-089)
        }

        // The supernatural aura (gibbering, babble, moan) fired at the start of this acting turn, for every bearer and every
        // turn, compelled ones included (GameManager.ProcessTurnStartAura from BeginActingTurn; batch 13 step 19, D13, AI-053).

        // ── Free-Action Ranged Special Attack (Spittle, etc.) ──
        // Per MM p.126, Gibbering Mouther's Spittle is a free action each round, at one opponent within its range.
        // This does NOT consume a standard or move action — the creature still acts normally. The spittle is a choice, so a
        // compelled turn (the branches above) never reaches it (delegated RAW reading 2026-10-29, D13).
        if (npc.HasRangedSpecialAttack)
        {
            RangedSpecialAttackDefinition freeAttack = npc.GetRangedSpecialAttackDefinition();
            // The spittle entry's legality first (batch 14 step 10, AI-080): a nauseated mouther is unable to attack (PHB
            // p.310; free actions remain, but the spittle is a ranged touch attack, MM p.126), so it picks no spittle its core
            // would refuse.
            if (freeAttack != null && freeAttack.IsFreeAction && npc.IsRangedSpecialAttackReady
                && AiLegal.CanUse(npc, ActionIds.Spittle, _gameManager))
            {
                CharacterController spittleTarget = FindClosestEnemyInRange(npc, freeAttack.RangeFeet);
                if (spittleTarget != null)
                {
                    Debug.Log($"[AI] {npc.Stats.CharacterName} fires free-action {freeAttack.Name} at {spittleTarget.Stats.CharacterName}");
                    TryExecuteRangedSpecialAttack(npc, spittleTarget);
                    if (CombatEnded()) // the core ran the combat-end check (batch 13 step 18 review)
                        yield break;
                    // No yield break — creature continues its turn with standard/move actions
                }
            }
        }

        // ── Resilient Sphere: NPC inside sphere can move within it but attacks/spells
        // cannot pass the boundary (PHB p.263). The sphere is now a stationary area effect.
        if (ResilientSphereAreaEffect.IsCharacterInAnySphere(npc))
        {
            _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.IceBlue("🔮", $"{npc.Stats.CharacterName} is enclosed in a Resilient Sphere — attacks and spells cannot pass through the boundary!"));
            // NPC skips offensive actions but could still move within sphere
            yield return CombatPacing.Wait(0.5f);
            yield break;
        }

        AIProfile profile = GetProfile(npc);

        // Lay on Hands (Su, PHB p.44): healing a hurt creature within touch, or destroying an undead foe the pool can
        // finish, with the standard action, through the rules the PC button calls (LayOnHandsRules, CHR-020). Its move
        // action follows (UseMoveAfterStandardAction, batch 14 step 11, AI-077: a standard and a move action, PHB p.138).
        if (!isSummon && _gameManager.TryNPCLayOnHandsTurnForAI(npc))
        {
            yield return CombatPacing.Wait(0.5f);
            if (!KeepsRoutineAfterAbility(npc))
            {
                yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, targetPC, StyleWithoutProfile(behavior)));
                yield break;
            }
        }

        // Turn undead (Su, PHB p.159): a cleric or paladin turns when a hostile turnable undead is within 60 ft with line of
        // effect and its best check could affect the nearest (design choice C6, AI-054), through the executor the PC's Turn
        // Undead button runs (D9). Its move action follows, as after lay on hands (batch 14 step 11, AI-077).
        if (!isSummon && _gameManager.TryNPCTurnUndeadTurnForAI(npc))
        {
            yield return CombatPacing.Wait(0.5f);
            if (!KeepsRoutineAfterAbility(npc))
            {
                yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, targetPC, StyleWithoutProfile(behavior)));
                yield break;
            }
        }

        if (isSummon)
        {
            yield return _gameManager.StartCoroutine(_gameManager.ExecuteSummonedCreatureTurnForAI(npc));
            yield break;
        }

        // A healing potion (batch 15 step 15, DC4, R13, Q6 default; AI-009 narrowed): AiConsumableChooser picks a drink (at
        // or below 40% of its maximum hit points, no castable self-heal, item use not barred, and the potion's healing net of
        // the attacks of opportunity worth more than its best attack and its best castable spell this turn, BestSpellValueThisTurn,
        // scored only when the drink beats the attack, valued by its outcome terms; batch 15 follow-up, AI-101), else an
        // administer to an adjacent unconscious ally when it has no castable cure (and worth more than the spell that kept
        // it from drinking, when one did); GameManager.TryNPCUseConsumableTurnForAI runs batch 13's use-item
        // entry, the PC's Use Item rule. Its move action follows a drink, as after the other standard-action abilities. A
        // retrieval alone (a stored potion to administer next turn) ends the turn there, so the routine cannot walk the
        // helper away from its patient (it gives up the standard action; AI-098). Not while grappling: RAW lets a grappler
        // drink (PHB p.156, activate a magic item), but the grapple branch above has already spent the grapple turn, and a
        // drink in a grapple must be one of that turn's options, as TryGrappledSpellcastForAI is (an AI limit, AI-098).
        if (!npc.IsGrappling())
        {
            AiConsumableChoice consumable = AiConsumableChooser.Choose(npc, _gameManager, KnowledgeService.KnownTo(npc), out string consumableWhy,
                (CharacterController self, out string spellName) => BestSpellValueThisTurn(self, targetPC, out spellName));
            AiConsumableChooser.Trace(npc, consumable, consumableWhy);
            if (consumable != null)
            {
                var used = new ActionOutcome();
                yield return _gameManager.StartCoroutine(_gameManager.TryNPCUseConsumableTurnForAI(npc, consumable, used));
                if (CombatEnded())
                    yield break;
                if (used.Performed)
                {
                    if (ThreatSystem.IsMoverIncapacitated(npc) || npc.Stats == null || !npc.CanTakeTurnActions())
                        yield break;
                    yield return CombatPacing.Wait(0.5f);
                    if (consumable.Use == AiConsumableUse.Administer && npc.IsHoldingRetrievedItem(consumable.Item))
                        yield break; // retrieved for next turn's administer: stay beside the patient
                    if (!KeepsRoutineAfterAbility(npc))
                    {
                        yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, targetPC, StyleWithoutProfile(behavior)));
                        yield break;
                    }
                }
            }
        }

        // A touch charge held from an earlier turn (PHB p.141: the caster may keep making touch attacks round after round;
        // batch 11 step 27, SPL-115): move into reach if needed and touch the best target, through the delivery the PC's
        // Discharge button runs. A missed touch keeps the charge. The delivery costs what the PC's does (batch 12 step 18,
        // SPL-156): an attack (the standard action) for a foe, a standard action for a friend; the turn goes on with what is left.
        if (npc.Spellcasting != null && npc.Spellcasting.HasHeldTouchCharge && !npc.IsGrappling())
        {
            yield return _gameManager.StartCoroutine(TryDeliverHeldChargeTurn(npc, targetPC));
            if (CombatEnded() || ThreatSystem.IsMoverIncapacitated(npc))
                yield break;
        }

        // Bardic music (PHB p.29-30): a song, its concentration or a suggestion with the standard action, through the rules
        // the PC Bardic Music button calls (BardicMusicRules, CHR-026), when AIProfile.ChooseBardicMusic picks one; its move
        // action follows (batch 14 step 11, AI-077). Stopping a song costs no action, and the
        // turn goes on (to cast while Inspire Courage lingers).
        if (_gameManager.TryNPCBardicMusicTurnForAI(npc))
        {
            yield return CombatPacing.Wait(0.5f);
            if (!KeepsRoutineAfterAbility(npc))
            {
                yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, targetPC, StyleWithoutProfile(behavior)));
                yield break;
            }
        }

        // A maintained spell (PHB p.176): keeping it going is this turn's standard action, through the rule the PC's
        // Maintain button calls (ConcentrationRules, decision D2, SPL-153), when AIProfile.ShouldMaintainConcentration
        // finds it worth more than the other standard action; its move action follows, as after a song (batch 14 step 11,
        // AI-077). Otherwise the turn goes on, and a cast or the end of the turn ends the spell.
        if (TryMaintainConcentrationTurn(npc, targetPC))
        {
            yield return CombatPacing.Wait(0.5f);
            if (!KeepsRoutineAfterAbility(npc))
            {
                yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, targetPC, StyleWithoutProfile(behavior)));
                yield break;
            }
        }

        // Wild Shape (Su, PHB p.37): the druid takes an animal form with its standard action, through the rules the PC
        // button calls (WildShapeRules, CHR-020), when AIProfile.ChooseWildShapeForm picks one; then it closes in with its
        // move action. In animal form it fights in melee with the form's natural attacks, whatever its usual shell (it
        // cannot cast without Natural Spell, and its gear is melded).
        if (_gameManager.TryNPCWildShapeTurnForAI(npc))
        {
            yield return _gameManager.StartCoroutine(MoveTowardTargetAfterStandardAction(npc));
            yield break;
        }
        if (WildShapeRules.IsWildShaped(npc.Stats))
        {
            yield return _gameManager.StartCoroutine(ExecuteAggressiveMeleeTurn(npc, targetPC));
            yield break;
        }

        if (profile != null)
        {
            if (profile is HealerAIProfile healerProfile)
            {
                List<CharacterController> allCombatants = KnowledgeService.KnownTo(npc);
                bool hasCastableSpells = HasCastablePreparedSpells(npc);
                // Healing only with a castable cure (batch 14 step 12, AI-063): without one the healer fights instead. An undead
                // ally is a patient of a healer with a castable inflict spell (PHB p.244; batch 15 step 13, AI-062).
                bool hasCastableCure = hasCastableSpells && HealerAIProfile.HasCastableCure(npc, _gameManager);
                bool hasCastableUndeadHeal = hasCastableSpells && HealerAIProfile.HasCastableUndeadHeal(npc, _gameManager);
                HealerActionType actionType = healerProfile.DetermineActionPriority(npc, allCombatants, hasCastableSpells, hasCastableCure, hasCastableUndeadHeal);
                // One decision-trace row (outside the hash): the priority, its legacy the one before AI-063 (no cure test).
                if (AiDecisionTrace.HasOpenTurn(npc))
                    AiDecisionTrace.Record(npc, "HealerPriority", actionType.ToString(),
                        healerProfile.DetermineActionPriority(npc, allCombatants, hasCastableSpells, hasCastableCure: true).ToString(), 0f,
                        $"castableSpells={hasCastableSpells} castableCure={hasCastableCure} castableUndeadHeal={hasCastableUndeadHeal}");

                Debug.Log($"[AI][Healer] {npc.Stats.CharacterName} action priority: {actionType}");

                // No castable cure: first aid on a dying ally beside it or one step or move away (PHB p.75-76; combat
                // basics step 12, CMB-224), before the turn the priority picked.
                if (!hasCastableCure)
                {
                    var firstAid = new HealerFirstAidOutcome();
                    yield return _gameManager.StartCoroutine(TryHealerFirstAid(npc, allCombatants, firstAid, tendBleeding: actionType == HealerActionType.PhysicalAttack));
                    if (firstAid.TurnDone || CombatEnded() || npc.Stats == null || !npc.CanTakeTurnActions())
                        yield break;
                    if (firstAid.Gave)
                    {
                        // The move action after the standard action (batch 14 step 11), when the approach did not spend it.
                        if (!firstAid.Moved)
                            yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, targetPC, CombatStyle.Ranged));
                        yield break;
                    }
                    if (firstAid.Moved)
                    {
                        // The approach spent the move and the first aid was then refused: the kiter uses the standard action.
                        yield return _gameManager.StartCoroutine(ExecuteRangedKiterTurn(npc));
                        yield break;
                    }
                }

                if (actionType == HealerActionType.PhysicalAttack)
                {
                    CombatStyle physicalStyle = healerProfile.DetermineCombatMode(npc);
                    if (physicalStyle == CombatStyle.Ranged)
                    {
                        yield return _gameManager.StartCoroutine(ExecuteRangedKiterTurn(npc));
                    }
                    else if (behavior == NPCAIBehavior.DefensiveMelee)
                    {
                        yield return _gameManager.StartCoroutine(ExecuteDefensiveMeleeTurn(npc, targetPC));
                    }
                    else
                    {
                        yield return _gameManager.StartCoroutine(ExecuteAggressiveMeleeTurn(npc, targetPC));
                    }

                    yield break;
                }

                if (actionType == HealerActionType.CriticalHealing || actionType == HealerActionType.Healing)
                {
                    CharacterController healTarget = healerProfile.GetPriorityHealTarget(npc, allCombatants,
                        livingPatients: hasCastableCure, undeadPatients: hasCastableUndeadHeal);
                    if (healTarget != null && healTarget.Stats != null)
                    {
                        Debug.Log($"[AI][Healer] {npc.Stats.CharacterName} targeting {healTarget.Stats.CharacterName} for healing.");
                        // The cure first (batch 14 step 12, AI-047): a spell that cures the patient (a cure, or an inflict
                        // spell for an undead patient, AI-062) on a hurt ally in reach.
                        bool healCasted = TryExecuteSpellcastAction(npc, healTarget, CuresPatient(healTarget));
                        if (_gameManager.ReadiedCastDeferred) yield return _gameManager.WaitForDeferredReadiedCast(); // a cast waiting for a readied-action answer (combat basics step 17)
                        if (!healCasted)
                        {
                            // No patient in reach: the Role's approach (AIProfile.ChooseHealerApproach, C8, Q8).
                            var approach = new HealerApproachOutcome();
                            yield return _gameManager.StartCoroutine(RunHealerApproach(npc, healerProfile, healTarget, approach));
                            if (approach.TurnDone || CombatEnded() || npc.Stats == null || !npc.CanTakeTurnActions())
                                yield break;
                            if (approach.Moved)
                            {
                                // The move is spent; the kiter uses the standard action that is left.
                                yield return _gameManager.StartCoroutine(ExecuteRangedKiterTurn(npc));
                                yield break;
                            }
                            // Today's turn: the spell walk over every castable spell.
                            healCasted = TryExecuteSpellcastAction(npc, healTarget);
                            if (_gameManager.ReadiedCastDeferred) yield return _gameManager.WaitForDeferredReadiedCast(); // a cast waiting for a readied-action answer (combat basics step 17)
                        }
                        if (healCasted)
                        {
                            Debug.Log($"[AI][Healer] {npc.Stats.CharacterName} successfully healed {healTarget.Stats.CharacterName}.");
                            yield return CombatPacing.Wait(0.5f);
                            // The move action after the cure (batch 14 step 11, AI-077); a quickened cure keeps the routine going.
                            if (!KeepsRoutineAfterAbility(npc))
                            {
                                yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, targetPC, CombatStyle.Ranged));
                                yield break;
                            }
                            Debug.Log($"[AI][Healer] {npc.Stats.CharacterName}: quickened or free cure, the routine continues with the ranged kiter.");
                        }
                        else
                        {
                            Debug.Log($"[AI][Healer] {npc.Stats.CharacterName} failed to heal — falling back to ranged kiter.");
                        }
                    }
                }

                if (actionType == HealerActionType.Buffing)
                {
                    // T1.1 FIX: Actually attempt to cast buff spell (ally targeting now works)
                    bool buffCasted = TryExecuteSpellcastAction(npc, null);
                    if (_gameManager.ReadiedCastDeferred) yield return _gameManager.WaitForDeferredReadiedCast(); // a cast waiting for a readied-action answer (combat basics step 17)
                    if (buffCasted)
                    {
                        Debug.Log($"[AI][Healer] {npc.Stats.CharacterName} successfully cast buff spell.");
                        yield return CombatPacing.Wait(0.5f);
                        // The move action after the buff (batch 14 step 11, AI-077).
                        if (!KeepsRoutineAfterAbility(npc))
                        {
                            yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, targetPC, CombatStyle.Ranged));
                            yield break;
                        }
                    }
                }

                // Spell execution handled by ranged kiter turn (includes offensive spells)
                yield return _gameManager.StartCoroutine(ExecuteRangedKiterTurn(npc));
                yield break;
            }

            // ── Dragon / breath-weapon tactical AI ──
            if (profile is DragonAIProfile dragonProfile)
            {
                yield return _gameManager.StartCoroutine(ExecuteDragonTurn(npc, targetPC, dragonProfile));
                yield break;
            }

            // Profile drives targeting/maneuvers, while NPCAIBehavior still selects tactical shell.
            if (behavior == NPCAIBehavior.DefensiveMelee)
            {
                yield return _gameManager.StartCoroutine(ExecuteDefensiveMeleeTurn(npc, targetPC));
            }
            else if (RunsRangedRoutine(npc, targetPC, behavior, profile))
            {
                yield return _gameManager.StartCoroutine(ExecuteRangedKiterTurn(npc));
            }
            else
            {
                yield return _gameManager.StartCoroutine(ExecuteAggressiveMeleeTurn(npc, targetPC));
            }

            yield break;
        }

        switch (behavior)
        {
            case NPCAIBehavior.AggressiveMelee:
                yield return _gameManager.StartCoroutine(ExecuteAggressiveMeleeTurn(npc, targetPC));
                break;
            case NPCAIBehavior.RangedKiter:
                yield return _gameManager.StartCoroutine(ExecuteRangedKiterTurn(npc));
                break;
            case NPCAIBehavior.Ranged: // prefers ranged attacks: the ranged routine when it has ranged means (AI-003; RunsRangedRoutine)
                if (RunsRangedRoutine(npc, targetPC, behavior, null))
                    yield return _gameManager.StartCoroutine(ExecuteRangedKiterTurn(npc));
                else
                    yield return _gameManager.StartCoroutine(ExecuteAggressiveMeleeTurn(npc, targetPC));
                break;
            case NPCAIBehavior.DefensiveMelee:
                yield return _gameManager.StartCoroutine(ExecuteDefensiveMeleeTurn(npc, targetPC));
                break;
            default:
                yield return _gameManager.StartCoroutine(ExecuteAggressiveMeleeTurn(npc, targetPC));
                break;
        }
    }

    /// <summary>
    /// The move action of a creature with no target: it looks or listens again for what it noticed, or walks off to search. The ordinary AI
    /// turn's, and an AI-run summon's (GameManager.AI_SummonedCreature).
    /// </summary>
    private IEnumerator ExecuteSearchTurnWhenNoTargets(CharacterController npc)
    {
        if (npc == null || npc.Stats == null || npc.Actions == null)
            yield break;

        string npcName = npc.Stats.CharacterName;
        _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{npcName} has no valid targets and starts searching."));

        // Needs no movement: an entangled or rooted creature listens as well as any (the entry's own gate tests the move action).
        if (TryLookAgainForAI(npc))
        {
            yield return CombatPacing.Wait(0.35f);
            yield break;
        }

        if (!npc.Actions.HasMoveAction || npc.Stats.MovementBlockedByCondition)
        {
            _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Failure("", $"{npcName} cannot move to search this turn."));
            yield break;
        }

        Vector2Int searchDestination;
        if (!TryFindSearchDestination(npc, out searchDestination) || searchDestination == npc.GridPosition)
        {
            _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{npcName} scans the area but finds no better position."));
            yield break;
        }

        Debug.Log($"[AI][Search] {npcName} moving from {npc.GridPosition} to {searchDestination}");

        var searchMove = new MoveAttempt();
        yield return _gameManager.StartCoroutine(
            _gameManager.MoveCharacterAlongComputedPathForAI(MoveRequest.ForAI(npc, searchDestination, _gameManager.GetPlayerMoveSecondsPerStepForAI(), MoveSpend.MoveAction, searchMove)));
        if (CombatEnded()) yield break; // victory or defeat already declared (CORE-011)
        if (!npc.CanTakeTurnActions())
            yield break; // dropped by an AoO or area damage while moving (CMB-073)
        if (searchMove.Refused)
            yield break; // refused before the first step (no path, or the shared legality): nothing spent (D3)
        // The move executor spent the move action before the first step (D3).

        _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{npcName} moves to search for enemies."));
        yield return CombatPacing.Wait(0.35f);
    }

    /// <summary>
    /// The move action of a creature with no target that noticed a foe since its last turn but cannot tell from where (batch 17 step 9; AI
    /// tuning): it looks, listens or smells again, by the sense that serves it best, instead of walking off anywhere.
    /// </summary>
    private bool TryLookAgainForAI(CharacterController npc)
    {
        LastKnownPositionTracker tracker = npc.GetComponent<LastKnownPositionTracker>();
        List<CharacterController> all = KnowledgeService.KnownTo(npc);
        if (tracker == null || !GropeRules.TryFindPresence(npc, tracker, all, out Vector2Int? way, out _) || way.HasValue || !AiLegal.CanUse(npc, ActionIds.LookAgain, _gameManager))
            return false;
        bool spot = NoticeRules.TryAgainRefusal(npc, NoticeRules.SpotVariant) == null, listen = NoticeRules.TryAgainRefusal(npc, NoticeRules.ListenVariant) == null;
        ActionContext ctx = ActionContext.For(ActionIds.LookAgain, npc, ActorSource.AI);
        ctx.Variant = NoticeRules.TryAgainRefusal(npc, NoticeRules.SmellVariant) == null ? NoticeRules.SmellVariant
            : listen && (!spot || npc.Stats.GetSkillBonus("Listen") >= npc.Stats.GetSkillBonus("Spot")) ? NoticeRules.ListenVariant : NoticeRules.SpotVariant;
        AiDecisionTrace.Record(npc, "LookAgain", ctx.Variant, "none", 0f, "it noticed something and cannot tell from where");
        return _gameManager.RunAIActionNow(ctx).Performed;
    }

    /// <summary>
    /// The standard action left to a creature that has no target even after its search (batch 17 step 9, CMB-303; DMG p.295): it gropes for a foe it
    /// noticed since its last turn in the two squares nearest to where it noticed it (GropeRules.AimFor).
    /// </summary>
    private IEnumerator TryGropeForAI(CharacterController npc, ActionOutcome outcome = null)
    {
        if (npc == null || npc.Stats == null || !npc.CanTakeTurnActions() || !AiLegal.CanUse(npc, ActionIds.Grope, _gameManager))
            yield break;
        GropeRequest squares = GropeRules.AimFor(npc, KnowledgeService.KnownTo(npc));
        if (squares == null)
            yield break;
        ActionContext ctx = ActionContext.For(ActionIds.Grope, npc, ActorSource.AI);
        ctx.CoreRequest = squares;
        AiDecisionTrace.Record(npc, "Grope", squares.First.Coords + "+" + squares.Second.Coords, "none", 0f, "it noticed a foe and has no target");
        ActionOutcome done = _gameManager.RunAIActionNow(ctx);
        if (outcome != null)
            outcome.CoreOutcome = done.CoreOutcome;
        if (done.Performed)
            yield return CombatPacing.Wait(0.5f);
    }

    /// <summary>
    /// The search of an AI-run summon whose command leaves it no target (batch 17 step 9): with a foe noticed and not located, the look, the
    /// walk and the groping of the ordinary AI turn; otherwise it stands by, as before.
    /// </summary>
    internal IEnumerator SearchForSummon(CharacterController summon, System.Func<CharacterController> selectTarget)
    {
        LastKnownPositionTracker tracker = summon != null ? summon.GetComponent<LastKnownPositionTracker>() : null;
        if (tracker == null || !GropeRules.TryFindPresence(summon, tracker, KnowledgeService.KnownTo(summon), out _, out _))
            yield break;
        yield return _gameManager.StartCoroutine(ExecuteSearchTurnWhenNoTargets(summon));
        if (!CombatEnded() && summon.CanTakeTurnActions() && selectTarget() == null)
            yield return _gameManager.StartCoroutine(TryGropeForAI(summon));
    }

    /// <summary>How far away the AI looks for a foe of which it knows the direction only (AI tuning).</summary>
    private const int DirectionSearchSquares = 6;

    /// <summary>
    /// The best square on the way to a foe of which <paramref name="npc"/> knows only the direction, from a sound or a shot
    /// (NoticeRules; DR11: no more than a player would know): a point that way from where it noticed it. Null with none.
    /// </summary>
    private SquareCell SearchByDirection(CharacterController npc, LastKnownPositionTracker tracker, List<CharacterController> all, AIProfile profile)
    {
        for (int i = 0; tracker != null && all != null && i < all.Count; i++)
        {
            CharacterController foe = all[i];
            if (foe == null || foe.Stats == null || foe.Stats.IsDead || !TeamUtility.IsEnemy(npc, foe) || AiTargetFilter.IsFrightenedOf(npc, foe)
                || !tracker.TryGetPresence(foe, out NoticedPresence presence) || !presence.Direction.HasValue || presence.Direction.Value == Vector2Int.zero)
                continue;
            Vector2Int toward = presence.From + presence.Direction.Value * DirectionSearchSquares;
            toward.x = Mathf.Clamp(toward.x, 0, _gameManager.Grid.Width - 1);
            toward.y = Mathf.Clamp(toward.y, 0, _gameManager.Grid.Height - 1);
            SquareCell cell = EvaluateMovementOptions(npc, toward, retreat: false, null, profile);
            if (cell != null && cell.Coords != npc.GridPosition)
                return cell;
        }
        return null;
    }

    private bool TryFindSearchDestination(CharacterController npc, out Vector2Int destination)
    {
        destination = npc != null ? npc.GridPosition : Vector2Int.zero;

        if (npc == null || npc.Stats == null || _gameManager == null || _gameManager.Grid == null)
            return false;

        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Movement, npc);
        LastKnownPositionTracker tracker = npc.GetComponent<LastKnownPositionTracker>();
        AIProfile profile = GetProfile(npc);
        List<CharacterController> allCombatants = KnowledgeService.KnownTo(npc);

        SquareCell bestTrackedCell = null;
        int bestTrackedDistance = int.MaxValue;

        if (tracker != null && allCombatants != null)
        {
            for (int i = 0; i < allCombatants.Count; i++)
            {
                CharacterController candidate = allCombatants[i];
                if (candidate == null || candidate.Stats == null || candidate.Stats.IsDead)
                    continue;
                if (!TeamUtility.IsEnemy(npc, candidate))
                    continue;
                if (!tracker.HasLastKnownPosition(candidate) || AiTargetFilter.IsFrightenedOf(npc, candidate))
                    continue;

                Vector2Int? knownPosition = tracker.GetLastKnownPosition(candidate);
                if (!knownPosition.HasValue)
                    continue;

                SquareCell candidateCell = EvaluateMovementOptions(npc, knownPosition.Value, retreat: false, candidate, profile);
                // A search moves toward a known position: a climb or dive in its own square finds no one (batch 16 step 8).
                if (candidateCell == null || candidateCell.Coords == npc.GridPosition)
                    continue;

                int distToKnown = SquareGridUtils.GetDistance(candidateCell.Coords, knownPosition.Value);
                if (distToKnown < bestTrackedDistance)
                {
                    bestTrackedDistance = distToKnown;
                    bestTrackedCell = candidateCell;
                }
            }
        }

        if (bestTrackedCell == null)
            bestTrackedCell = SearchByDirection(npc, tracker, allCombatants, profile);
        if (bestTrackedCell != null)
        {
            destination = bestTrackedCell.Coords;
            return true;
        }

        Vector2Int mapCenter = new Vector2Int(_gameManager.Grid.Width / 2, _gameManager.Grid.Height / 2);
        int npcMoveRange = _gameManager.GetCurrentMoveRangeSquares(npc);
        List<SquareCell> moveCells = _gameManager.Grid.GetCellsInRange(npc.GridPosition, npcMoveRange);

        SquareCell bestExplorationCell = null;
        float bestScore = float.NegativeInfinity;
        MoveSearch moves = _gameManager.OpenMoveSearch(npc, avoidThreats: false, maxRangeOverride: npcMoveRange);

        for (int i = 0; i < moveCells.Count; i++)
        {
            SquareCell cell = moveCells[i];
            if (cell == null || cell.Coords == npc.GridPosition)
                continue;

            if (!_gameManager.Grid.CanPlaceCreature(cell.Coords, npc.GetVisualSquaresOccupied(), npc))
                continue;

            AoOPathResult pathResult = moves.FindPath(cell.Coords);
            if (pathResult == null || pathResult.Path == null || pathResult.Path.Count == 0)
                continue;

            int distToCenter = SquareGridUtils.GetDistance(cell.Coords, mapCenter);
            float score = -distToCenter + UnityEngine.Random.Range(0f, 4f);

            if (score > bestScore)
            {
                bestScore = score;
                bestExplorationCell = cell;
            }
        }

        if (bestExplorationCell == null)
            return false;

        destination = bestExplorationCell.Coords;
        return true;
    }

    /// <summary>
    /// The turned creature's turn, PC or NPC (PHB p.159): it flees from the turner by the best and fastest means, through
    /// the one flight search (<see cref="FrightenedBehaviorController.Flee"/>: a grapple escape first, then withdraw, run
    /// or a move), and when it cannot flee it cowers (the Cowering condition until its next turn, decision D4; the
    /// glossary condition, Dex denial included, is the delegated reading recorded in RULES_COVERAGE 4.1). The AI turn
    /// calls it for an NPC, <c>GameManager.TryRunCompulsionTurn</c> for a PC's forced turn (owner decision 2026-10-23, Q1).
    /// </summary>
    public IEnumerator ExecuteTurnedTurn(CharacterController npc)
    {
        if (npc == null || npc.Stats == null)
            yield break;

        CharacterController source = _gameManager.GetTurnUndeadTurnerForAI(npc);

        if (source == null)
        {
            List<StatusEffect> activeConditions = npc.GetActiveConditions();
            for (int i = 0; i < activeConditions.Count; i++)
            {
                StatusEffect condition = activeConditions[i];
                if (condition == null || ConditionRules.Normalize(condition.Type) != CombatConditionType.Turned)
                    continue;

                if (string.IsNullOrWhiteSpace(condition.SourceName))
                    break;

                List<CharacterController> all = _gameManager.GetCombatantsForRules();
                for (int c = 0; c < all.Count; c++)
                {
                    CharacterController candidate = all[c];
                    if (candidate == null || candidate.Stats == null || candidate.Stats.IsDead)
                        continue;

                    if (string.Equals(candidate.Stats.CharacterName, condition.SourceName, StringComparison.Ordinal))
                    {
                        source = candidate;
                        _gameManager.RegisterTurnUndeadTrackerForAI(npc, source);
                        break;
                    }
                }
                break;
            }
        }

        if (source == null)
            source = FindClosestAliveEnemy(npc, _gameManager.GetCombatantsForRules()); // as FlightRules.Turner, which the turn's compulsion read

        var flight = new FrightenedBehaviorController.FlightResult();
        if (source != null)
            yield return _gameManager.StartCoroutine(FrightenedBehaviorController.Flee(_gameManager, npc, source, " (turned)", flight));
        if (CombatEnded()) yield break; // victory or defeat already declared (CORE-011)
        if (flight.Outcome == FrightenedBehaviorController.FlightOutcome.Fled)
            yield break;

        // Cornered: it cowers (PHB p.159; the glossary's cowering, p.307: no actions, -2 AC, no Dex bonus) until its next
        // turn, when the compulsion pass looks again.
        _gameManager.ApplyCondition(npc, CombatConditionType.Cowering, 1, source, sourceNameOverride: "Turned (cornered)", sourceCategory: "Turned");
        _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("↩", $"{npc.Stats.CharacterName} is turned and cannot flee: it cowers, unable to act."));
        yield return CombatPacing.Wait(0.35f);
    }

    /// <summary>
    /// After a standard action that is not an attack (a wild shape), the move action: toward the best target when it
    /// is out of reach, by the same movement choice as the aggressive melee turn. Nothing else this turn.
    /// </summary>
    private IEnumerator MoveTowardTargetAfterStandardAction(CharacterController npc)
    {
        if (CombatEnded() || npc == null || npc.Stats == null || !npc.CanTakeTurnActions() || npc.Actions == null || !AiLegal.CanMoveNow(npc, _gameManager))
            yield break;
        if (npc.Stats.MovementBlockedByCondition)
            yield break;

        CharacterController target = SelectBestTarget(npc, KnowledgeService.KnownTo(npc));
        if (target == null || target.Stats == null || SquareAttackRules.InWeaponRange(npc, target))
            yield break;

        SquareCell bestCell = EvaluateMovementOptions(npc, PlaceToGo(npc, target), retreat: false, target, GetProfile(npc));
        if (bestCell == null)
            yield break;

        var advanceMove = new MoveAttempt();
        yield return _gameManager.StartCoroutine(
            _gameManager.MoveCharacterAlongComputedPathForAI(MoveRequest.ForAI(npc, bestCell.Coords, _gameManager.GetPlayerMoveSecondsPerStepForAI(), MoveSpend.MoveAction, advanceMove)));
        if (CombatEnded() || !npc.CanTakeTurnActions() || advanceMove.Refused)
            yield break; // a refused move spends nothing (D3); the executor spent this one before the first step
        _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{npc.Stats.CharacterName} advances toward {target.Stats.CharacterName}!"));
        yield return CombatPacing.Wait(0.5f);
    }

    // ── The move left after a standard-action ability (batch 14 step 11, AI-077; decision D1, design choice C8) ──

    /// <summary>
    /// True when the routine goes on after a standard-action ability: the creature can still act and its standard action
    /// is left, because the cast was quickened or a free action (PHB p.98: a free action, one per round; D1). The routine
    /// then takes its next step as if nothing had been spent; otherwise the site runs <see cref="UseMoveAfterStandardAction"/>.
    /// A touch spell cast to hold its charge ends the routine even when quickened: the turn's delivery
    /// (TryDeliverHeldChargeTurn, SPL-115) needs the move and standard actions, and another cast would dissipate the
    /// charge (PHB p.176).
    /// </summary>
    private bool KeepsRoutineAfterAbility(CharacterController npc)
        => !CombatEnded() && npc != null && npc.Stats != null && npc.CanTakeTurnActions() && npc.Actions != null
           && npc.Actions.HasStandardAction && !_heldChargePlans.ContainsKey(npc);

    /// <summary>
    /// The pure reads of AIProfile.ChooseAfterStandardAction for <paramref name="npc"/> (batch 14 step 11, C8): whether it
    /// may move (AiLegal.CanMoveNow; a prone creature, not grappling, the stand-up entry with its move action left),
    /// whether <paramref name="focus"/> is out of the reach or range of the weapon in hand, whether a foe is within the
    /// keep-away distance (the kiter's 2 squares, AiBlend.KeepAwayDistance) or threatens its square, and whether it can
    /// still fight from range (AI-039). <paramref name="nearestFoe"/> is the closest living foe, whom a KeepDistance
    /// backs away from. <paramref name="styleWithoutProfile"/> is the routine's style for a creature with no profile.
    /// </summary>
    internal AfterStandardActionContext BuildAfterStandardActionContext(CharacterController npc, CharacterController focus,
        CombatStyle styleWithoutProfile, out CharacterController nearestFoe)
    {
        nearestFoe = null;
        var ctx = new AfterStandardActionContext();
        if (npc == null || npc.Stats == null || npc.Actions == null || _gameManager == null)
            return ctx;
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Action, npc);
        AIProfile profile = GetProfile(npc);
        ctx.Style = profile != null ? profile.CombatStyle : styleWithoutProfile;
        ctx.CastingRole = profile != null && profile.IsCastingProfile;
        ctx.Prone = npc.HasCondition(CombatConditionType.Prone) && !npc.IsGrappling();
        ctx.StayingProne = ctx.Prone && _stayedProneThisTurn == npc;
        ctx.CanMove = ctx.Prone
            ? npc.Actions.HasMoveAction && AiLegal.CanUse(npc, ActionIds.StandUp, _gameManager)
            : AiLegal.CanMoveNow(npc, _gameManager) && !npc.Stats.MovementBlockedByCondition;
        // Batch 15 step 14 (R12): the ram its own spell effect can make with the move action, whether or not it can move.
        ctx.DirectEffectValue = PlanDirectEffect(npc, out ctx.DirectEffectCell, out ctx.DirectEffectTarget);
        if (!ctx.CanMove)
        {
            if (ctx.CanDirectEffect)
                ctx.Threatened = ThreatSystem.IsSquareThreatened(npc.GridPosition, npc, KnowledgeService.RulesRoster(npc));
            return ctx;
        }

        List<CharacterController> all = KnowledgeService.KnownTo(npc);
        ctx.FocusOutOfReach = focus != null && focus.Stats != null && !focus.IsDead && !SquareAttackRules.InWeaponRange(npc, focus)
            // A focus the creature has turned is no approach target: approaching within 10 feet ends the turning (PHB p.159).
            && !_gameManager.IsTurnedByForAI(focus, npc);
        int keepAway = DND35.AI.Personality.AiBlend.KeepAwayDistance(npc, DND35.AI.Personality.AiBlend.LegacyKeepAwaySquares,
            DND35.AI.Personality.AiBlend.IsRangedOrCastingRole(profile));
        int nearest = int.MaxValue;
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController foe = all[i];
            if (foe == null || foe == npc || foe.Stats == null || foe.IsDead || !_gameManager.IsEnemyTeamForAI(npc, foe) || (KnownPlace.IsSeen(npc, foe) && !foe.CanTakeTurnActions()))
                continue;
            int d = KnownPlace.AnchorDistance(npc, foe);
            if (d < nearest)
            {
                nearest = d;
                nearestFoe = foe;
            }
        }
        ctx.FoeWithinKeepAway = nearestFoe != null && nearest <= keepAway;
        List<CharacterController> seen = KnowledgeService.RulesRoster(npc);
        ctx.Threatened = ThreatSystem.IsSquareThreatened(npc.GridPosition, npc, seen);
        if (ctx.FoeWithinKeepAway || ctx.Threatened)
            ctx.CanFightFromRange = CanFightFromRange(npc, focus != null && !focus.IsDead ? focus : nearestFoe, all);
        if (ctx.CanDirectEffect && ctx.Threatened)
            ctx.ThreatenedDamage = ThreatenersRoundDamage(npc, seen);
        return ctx;
    }

    /// <summary>
    /// The expected damage of the full attacks of the foes that threaten <paramref name="npc"/>'s square
    /// (AttackValue.ExpectedRoundDamage against its AC, after its mitigation; batch 15 step 14), what backing away
    /// denies them: AfterStandardActionContext.ThreatenedDamage.
    /// </summary>
    private float ThreatenersRoundDamage(CharacterController npc, List<CharacterController> all)
    {
        float total = 0f;
        int ac = DND35.AI.Valuation.TargetNumbers.ArmorClassOf(npc, npc);
        foreach (CharacterController foe in ThreatSystem.GetThreateningEnemies(npc.GridPosition, npc, all))
        {
            if (foe == null || foe.Stats == null || foe.IsDead || !foe.CanTakeTurnActions())
                continue;
            total += DND35.AI.Valuation.AttackValue.ExpectedRoundDamage(foe, ac, npc, npc);
        }
        return total;
    }

    /// <summary>
    /// The AI's best direction of <paramref name="npc"/>'s own spell effect now (batch 15 step 14, R12; AI choice, design
    /// choice C8): among the creatures its sphere can ram with one direction (GameManager.GetDirectSpellEffectRamsForAI, the
    /// shared rule's reach; empty when the direct-spell-effect entry is not legal now, AiLegal.CanUse), the foe whose ram is
    /// worth the most expected damage (SpellValue.DirectedRamValue), every creature in the square counted: a foe's share adds, an ally's
    /// subtracts, so a ram that burns an ally too is taken only when it is worth more than it costs. A ram that would leave
    /// the sphere beyond the spell's range is skipped (it would wink out, PHB p.232). Returns that value (0 when none) with the
    /// square to direct the sphere to and the foe; ties keep the field's order. Pure: no dice, no log, no state change.
    /// </summary>
    internal float PlanDirectEffect(CharacterController npc, out Vector2Int destination, out CharacterController foe)
    {
        destination = default;
        foe = null;
        if (_gameManager == null || npc == null || npc.Stats == null || !_gameManager.HasDirectableSpellEffect(npc))
            return 0f;
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Action, npc);
        if (!AiLegal.CanUse(npc, ActionIds.DirectSpellEffect, _gameManager))
            return 0f;
        return BestDirectedRam(_gameManager.GetDirectableEffectSpellForAI(npc), npc,
            _gameManager.GetDirectSpellEffectRamsForAI(npc), out destination, out foe);
    }

    /// <summary>The choice of <see cref="PlanDirectEffect"/> among <paramref name="rams"/> (AI choice; pure).</summary>
    internal static float BestDirectedRam(SpellData spell, CharacterController npc, List<GameManager.DirectEffectRam> rams,
        out Vector2Int destination, out CharacterController foe)
    {
        destination = default;
        foe = null;
        float best = 0f;
        foreach (GameManager.DirectEffectRam ram in rams)
        {
            if (!ram.StaysInRange || !TeamUtility.IsEnemy(npc, ram.Target))
                continue;
            // Every creature sharing the square burns (PHB p.232; delegated RAW reading 2026-12-23).
            float v = 0f;
            foreach (CharacterController victim in ram.Victims)
            {
                float share = DND35.AI.Valuation.SpellValue.DirectedRamValue(spell, npc, victim);
                if (TeamUtility.IsEnemy(npc, victim))
                    v += share;
                else if (TeamUtility.IsAlly(npc, victim))
                    v -= share;
            }
            if (v > best)
            {
                best = v;
                destination = ram.Destination;
                foe = ram.Target;
            }
        }
        return best;
    }

    /// <summary>
    /// The move action after a standard-action ability (batch 14 step 11, AI-077; D1, C8), which replaced the wait and the
    /// end of the turn after a cast, a song, a maintained spell, Lay on Hands, Turn Undead and the healer's cure and buff:
    /// the Role's AIProfile.ChooseAfterStandardAction (AIProfile.DefaultChooseAfterStandardAction without a profile),
    /// tilted by the traits (AiBlend.AfterStandardAction). Approach moves to the reach or range of the weapon in hand from
    /// <paramref name="focus"/> (AiOutOfReach.ApproachRangeSquares), KeepDistance away from the nearest foe, both chosen
    /// by EvaluateMovementOptions (its paths priced by AiBlend.AoOCost) and run through the catalog's move entry
    /// (RunAIAction), after AiLegal.CanMoveNow; StandUp runs the stand-up entry. A destination equal to the creature's own
    /// square is no move. Called only when the standard action is spent (<see cref="KeepsRoutineAfterAbility"/>).
    /// </summary>
    private IEnumerator UseMoveAfterStandardAction(CharacterController npc, CharacterController focus, CombatStyle styleWithoutProfile)
    {
        if (CombatEnded() || npc == null || npc.Stats == null || !npc.CanTakeTurnActions() || npc.Actions == null)
            yield break;
        // A touch spell cast to hold its charge this turn keeps the move for its delivery (ExecuteNPCTurn's
        // TryDeliverHeldChargeTurn moves into reach of the planned target and touches it, SPL-115).
        if (_heldChargePlans.ContainsKey(npc))
            yield break;

        // A sphere beyond the spell's range winks out before the choice (PHB p.232; the shared range rule).
        _gameManager.EndDirectableEffectBeyondRange(npc);
        AfterStandardActionContext ctx = BuildAfterStandardActionContext(npc, focus, styleWithoutProfile, out CharacterController nearestFoe);
        AIProfile profile = GetProfile(npc);
        AfterStandardActionChoice roleChoice = profile != null
            ? profile.ChooseAfterStandardAction(npc, ctx)
            : AIProfile.DefaultChooseAfterStandardAction(ctx);
        AfterStandardActionChoice choice = DND35.AI.Personality.AiBlend.AfterStandardAction(npc, roleChoice, ctx);
        // A ram worth something beats staying, approaching or standing up, which deal nothing this turn (batch 15 step 14
        // review): the traits' tilt of a kept distance into Stay or Approach does not throw an open ram away. Keeping
        // distance stays the one choice weighed against it (AIProfile.DirectEffectBeats; its 5-foot step keeps the ram open).
        if (ctx.CanDirectEffect && choice != AfterStandardActionChoice.KeepDistance && choice != AfterStandardActionChoice.DirectEffect)
            choice = AfterStandardActionChoice.DirectEffect;
        if (AiDecisionTrace.HasOpenTurn(npc))
            AiDecisionTrace.Record(npc, "AfterStandard", choice.ToString(), roleChoice.ToString(), 0f,
                (ctx.CanMove ? $"outOfReach={ctx.FocusOutOfReach} near={ctx.FoeWithinKeepAway} threatened={ctx.Threatened}" : "no move")
                + (ctx.CanDirectEffect ? $" direct={ctx.DirectEffectValue.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)} threat={ctx.ThreatenedDamage.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}" : string.Empty));
        string name = npc.Stats.CharacterName;
        Debug.Log($"[AI][AfterStandard] {name}: {choice} (Role {roleChoice}; move={ctx.CanMove} prone={ctx.Prone} outOfReach={ctx.FocusOutOfReach} near={ctx.FoeWithinKeepAway} threatened={ctx.Threatened} ranged={ctx.CanFightFromRange})");

        // Standing up from prone provokes from every threatener (PHB p.141, Table 8-2): a creature whose traits Forbid
        // provoking stays down rather than stand into the AoOs (C6, the move's price by AiBlend.AoOCost).
        if (choice == AfterStandardActionChoice.StandUp && ctx.Threatened
            && DND35.AI.Personality.AiBlend.AoOCost(npc, AvoidsAoOs(npc, profile)
                ? DND35.AI.Personality.AiBlend.AoOForbidPrice
                : DND35.AI.Personality.AiBlend.AoOForCeiling) >= DND35.AI.Personality.AiBlend.AoOForbidPrice)
        {
            Debug.Log($"[AI][AfterStandard] {name} stays prone: standing up would provoke and it never provokes.");
            yield break;
        }

        // Batch 16 step 8 (DC10): a flier that stays may still change its height in its square with the move left, when a
        // height there is worth more (the foes' melee damage it avoids) and the climb or dive provokes nothing.
        if (choice == AfterStandardActionChoice.Stay && ctx.CanMove && !ctx.Prone)
        {
            yield return TryHeightOnlyMove(npc);
            yield break;
        }

        switch (choice)
        {
            case AfterStandardActionChoice.DirectEffect:
            {
                // The catalog's direct-spell-effect entry (batch 15 step 14, R12): the same executor as the PC's Control
                // Flaming Sphere button; it spends the move action, so AiLegal.CanMoveNow is false for the rest of the turn.
                // The ram planned for the context (PlanDirectEffect), nothing having changed since.
                if (ctx.DirectEffectTarget == null)
                    yield break;
                yield return RunDirectEffect(npc, ctx.DirectEffectCell, ctx.DirectEffectTarget);
                yield break;
            }

            case AfterStandardActionChoice.StandUp:
            {
                var stand = new ActionOutcome();
                yield return _gameManager.StartCoroutine(_gameManager.RunAIAction(ActionContext.For(ActionIds.StandUp, npc, ActorSource.AI), stand));
                yield break;
            }

            case AfterStandardActionChoice.Approach:
            case AfterStandardActionChoice.KeepDistance:
            {
                bool approach = choice == AfterStandardActionChoice.Approach;
                CharacterController from = approach ? focus : nearestFoe;
                if (from == null || from.Stats == null || !AiLegal.CanMoveNow(npc, _gameManager))
                    yield break;
                // A move that ends within 10 feet of an undead this creature turned ends that turning (PHB p.159; the
                // move's proximity check, CMB-262): such a destination is refused, so the move never undoes the turning.
                Func<Vector2Int, bool> breaksTurning = c => _gameManager.WouldBreakTurningAtForAI(npc, c);
                // A threatened creature backing away first tries a 5-foot step out of every threat (PHB p.144: it has not
                // moved this round, and the step provokes no AoO), then the priced move (AI-088).
                if (!approach && ctx.Threatened && TryFiveFootStepOutOfThreat(npc, from, breaksTurning))
                {
                    _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{name} takes a 5-foot step away from {from.Stats.CharacterName} to keep its distance."));
                    yield return CombatPacing.Wait(0.35f);
                    // The step is no action (PHB p.144), so the move action is still there to direct its spell effect
                    // (batch 15 step 14 review), planned again from the new square.
                    if (!CombatEnded() && npc.CanTakeTurnActions()
                        && PlanDirectEffect(npc, out Vector2Int stepCell, out CharacterController stepFoe) > 0f && stepFoe != null)
                        yield return RunDirectEffect(npc, stepCell, stepFoe);
                    yield break;
                }
                SquareCell cell = approach
                    ? EvaluateMovementOptions(npc, KnownPlace.SquareOf(npc, from), retreat: false, from, profile, AiOutOfReach.ApproachRangeSquares(npc), breaksTurning)
                    : EvaluateMovementOptions(npc, KnownPlace.SquareOf(npc, from), retreat: true, profile: profile, rejectCell: breaksTurning);
                if (IsNoMove(npc, cell))
                    yield break;
                ActionContext moveCtx = ActionContext.For(ActionIds.Move, npc, ActorSource.AI);
                moveCtx.Cell = cell.Coords;
                var move = new ActionOutcome();
                yield return _gameManager.StartCoroutine(_gameManager.RunAIAction(moveCtx, move));
                if (CombatEnded() || !move.Performed || npc.Stats == null || !npc.CanTakeTurnActions())
                    yield break;
                _gameManager.CombatUI?.ShowCombatLog(approach
                    ? CombatLogHelper.Info("", $"{name} advances toward {from.Stats.CharacterName}.")
                    : CombatLogHelper.Info("", $"{name} backs away from {from.Stats.CharacterName} to keep its distance."));
                yield return CombatPacing.Wait(0.5f);
                yield break;
            }
        }
    }

    /// <summary>
    /// The move left after a standard action spent on a climb or dive in the flier's own square (batch 16 step 8, DC10;
    /// AIProfile.ChooseAfterStandardAction answered Stay): the heights of AiHeightChoice in its square with no focus (the
    /// foes' melee damage avoided, the falling risk), taken through the catalog's move entry when the best beats staying at
    /// its height by more than <see cref="HeightOnlyMargin"/> and the executor's flight search finds it provoking nothing.
    /// </summary>
    private IEnumerator TryHeightOnlyMove(CharacterController npc)
    {
        if (!AiHeightChoice.ConsidersHeight(npc) || !AiLegal.CanMoveNow(npc, _gameManager) || npc.Stats.MovementBlockedByCondition)
            yield break;
        AiHeightOption best;
        List<AiHeightOption> options;
        int budget = _gameManager.GetCurrentMoveRangeSquares(npc);
        using (AiDecision.Open(AiTimeBucket.Movement, npc))
        {
            var heights = new AiHeightChoice(npc, null, KnowledgeService.KnownTo(npc), true, budget);
            options = heights.Options(npc.GridPosition, null);
            best = heights.Best(options);
            if (best.Feet == npc.ElevationFeet || best.Value <= options[0].Value + HeightOnlyMargin)
                yield break;
            MovementService movement = _gameManager.GetComponent<MovementService>();
            AoOPathResult flight = movement != null
                ? movement.FindFlightPath(npc, npc.GridPosition, best.Feet, budget, avoidThreats: false, suppressFirstSquareAoO: false, out FlightPlan plan, KnowledgeService.RulesRoster(npc))
                : null;
            if (flight == null || flight.Path == null || flight.ProvokesAoOs)
                yield break;
            if (AiDecisionTrace.HasOpenTurn(npc))
                AiDecisionTrace.Record(npc, "Height", best.Feet.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    npc.ElevationFeet.ToString(System.Globalization.CultureInfo.InvariantCulture), best.Value - options[0].Value,
                    "after standard: " + AiHeightChoice.Describe(options));
        }
        ActionContext moveCtx = ActionContext.For(ActionIds.Move, npc, ActorSource.AI);
        moveCtx.Cell = npc.GridPosition;
        moveCtx.CoreRequest = MoveRequest.ForAI(npc, npc.GridPosition, _gameManager.GetPlayerMoveSecondsPerStepForAI(), MoveSpend.MoveAction).AtElevation(best.Feet);
        var move = new ActionOutcome();
        yield return _gameManager.StartCoroutine(_gameManager.RunAIAction(moveCtx, move));
        if (!CombatEnded() && move.Performed)
            yield return CombatPacing.Wait(0.35f);
    }

    /// <summary>The expected hit points a height-only move after a standard action must gain over staying (DC10; starter constant).</summary>
    internal const float HeightOnlyMargin = 0.5f;

    /// <summary>
    /// Directs <paramref name="npc"/>'s spell effect at <paramref name="foe"/> in <paramref name="cell"/> through the
    /// catalog's direct-spell-effect entry (batch 15 step 14, R12), the foe named as the context's target so the legal
    /// set's charm bar sees it.
    /// </summary>
    private IEnumerator RunDirectEffect(CharacterController npc, Vector2Int cell, CharacterController foe)
    {
        ActionContext directCtx = ActionContext.For(ActionIds.DirectSpellEffect, npc, ActorSource.AI);
        directCtx.Cell = cell;
        directCtx.Target = foe;
        var direct = new ActionOutcome();
        yield return _gameManager.StartCoroutine(_gameManager.RunAIAction(directCtx, direct));
        if (direct.Performed)
            yield return CombatPacing.Wait(0.5f);
    }

    /// <summary>
    /// The 5-foot step of a threatened creature that keeps its distance after a standard action (batch 14 step 11, AI-088):
    /// the adjacent square the step rule allows (CanTakeFiveFootStepToForAI: no move this round, PHB p.144), that no foe
    /// threatens and that <paramref name="rejectCell"/> does not refuse, farthest from <paramref name="from"/>; taken
    /// through the catalog's 5-foot step entry. False, and nothing spent, when there is none.
    /// </summary>
    private bool TryFiveFootStepOutOfThreat(CharacterController npc, CharacterController from, Func<Vector2Int, bool> rejectCell)
    {
        if (npc == null || from == null || _gameManager == null || _gameManager.Grid == null || !_gameManager.CanTakeFiveFootStepForAI(npc))
            return false;
        return ChooseFiveFootStepOutOfThreat(npc, from, rejectCell) is Vector2Int best && _gameManager.TryTakeFiveFootStepForAI(npc, best);
    }

    /// <summary>The choice of <see cref="TryFiveFootStepOutOfThreat"/>: the square to step to, null for none.</summary>
    private Vector2Int? ChooseFiveFootStepOutOfThreat(CharacterController npc, CharacterController from, Func<Vector2Int, bool> rejectCell)
    {
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Movement, npc);
        List<CharacterController> all = KnowledgeService.RulesRoster(npc);
        Vector2Int? best = null;
        int bestDist = int.MinValue;
        Vector2Int[] neighbors = SquareGridUtils.GetNeighbors(npc.GridPosition);
        for (int i = 0; i < neighbors.Length; i++)
        {
            Vector2Int candidate = neighbors[i];
            if (!_gameManager.CanTakeFiveFootStepToForAI(npc, candidate))
                continue;
            if (rejectCell != null && rejectCell(candidate))
                continue;
            if (ThreatSystem.IsSquareThreatened(candidate, npc, all))
                continue;
            int d = KnownPlace.AnchorDistance(npc, candidate, from);
            if (d > bestDist)
            {
                bestDist = d;
                best = candidate;
            }
        }
        return best;
    }

    // ── Aid another, total defense and posture (batch 14 step 13, AI-063, batch 13's C5; decisions D3-D5, design choice C8) ──

    /// <summary><paramref name="npc"/> and the living creatures of its side, and the reach of each living foe (TurnOptionValue.FoeReach).</summary>
    private void GatherSides(CharacterController npc, out List<CharacterController> side, out List<DND35.AI.Valuation.TurnOptionValue.FoeReach> foes)
    {
        side = new List<CharacterController>();
        foes = new List<DND35.AI.Valuation.TurnOptionValue.FoeReach>();
        List<CharacterController> all = KnowledgeService.KnownTo(npc);
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController c = all[i];
            if (c == null || c.Stats == null || c.Stats.IsDead)
                continue;
            if (c == npc || TeamUtility.IsAlly(npc, c))
                side.Add(c);
            else if (_gameManager.IsEnemyTeamForAI(npc, c))
                foes.Add(new DND35.AI.Valuation.TurnOptionValue.FoeReach(npc, c));
        }
    }

    /// <summary>
    /// Whether a living foe can attack <paramref name="npc"/> next round (TurnOptionValue.FoeReach.ReachOf: it threatens it,
    /// a ranged weapon in hand covers it, or one move or a charge brings it into reach). Total defense is taken only then (batch 14 step
    /// 13, AI-063): the melee turn's option and the out-of-reach list's entry (AiOutOfReach.Run).
    /// </summary>
    internal bool AnyFoeCanReach(CharacterController npc)
    {
        if (npc == null || npc.Stats == null || _gameManager == null)
            return false;
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Action, npc);
        List<CharacterController> all = KnowledgeService.KnownTo(npc);
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController c = all[i];
            if (c == null || c == npc || c.Stats == null || c.Stats.IsDead || !_gameManager.IsEnemyTeamForAI(npc, c))
                continue;
            if (new DND35.AI.Valuation.TurnOptionValue.FoeReach(npc, c).ReachOf(npc) != DND35.AI.Valuation.TurnOptionValue.ReachKind.None)
                return true;
        }
        return false;
    }

    /// <summary>
    /// The pure reads of AIProfile.ChooseMeleeTurnOption for <paramref name="npc"/> about to attack <paramref name="target"/>
    /// (batch 14 step 13, C8; the values of DND35.AI.Valuation.TurnOptionValue):
    /// <list type="bullet">
    /// <item>S: the full attack's expected damage on the target when the full-round action is free (AttackValue.ExpectedRoundDamage), else one attack's;</item>
    /// <item>aid offense and aid defense, when the aid-another entry is legal now: the best pair of a foe the creature
    /// threatens (it can make a melee attack on it) and an ally in melee with that foe (for aid offense, an ally that
    /// threatens it; for aid defense, either threatening the other, GameManager.IsEngagedInMelee), each checked by the
    /// entry's own target rule (GameManager.GetAidAnotherTargetRefusal, PHB p.154); the aid roll's modifier is the roll's own
    /// (GameManager.GetAidAnotherAttackModifier);</item>
    /// <item>total defense, when its entry is legal now: the foes' next-round damage it takes away (+4 AC), and whether any
    /// foe can reach the creature.</item>
    /// </list>
    /// Every foe hit in aid defense and total defense (the damage, the kept-off damage and the drop weight) is taken after
    /// the defending creature's resistance and damage reduction against that foe's attack (TurnOptionValue.AverageHitOn,
    /// FoeReach.DamageOn; AI-091); S and aid offense still read the raw hit (AI-093).
    /// A creature <paramref name="npc"/> has no view of adds nothing (batch 17 step 15b). Timed in the Action bucket; no dice, nothing changed.
    /// </summary>
    internal MeleeTurnOptionContext BuildMeleeTurnOptionContext(CharacterController npc, CharacterController target)
    {
        var ctx = new MeleeTurnOptionContext();
        if (npc == null || npc.Stats == null || npc.Actions == null || target == null || target.Stats == null || _gameManager == null)
            return ctx;
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Action, npc);
        GatherSides(npc, out List<CharacterController> side, out List<DND35.AI.Valuation.TurnOptionValue.FoeReach> foes);

        if (DND35.AI.Valuation.TargetNumbers.KnownArmorClass(npc, target) is int targetAC)
            ctx.AttackValue = npc.Actions.HasFullRoundAction
                ? DND35.AI.Valuation.AttackValue.ExpectedRoundDamage(npc, targetAC, observer: npc)
                : DND35.AI.Valuation.TurnOptionValue.SingleAttackDamage(npc, npc, targetAC);

        if (AiLegal.CanUse(npc, ActionIds.AidAnother, _gameManager))
        {
            int aidModifier = GameManager.GetAidAnotherAttackModifier(npc);
            float bestOffense = 0f;
            float bestDefense = 0f;
            for (int f = 0; f < foes.Count; f++)
            {
                DND35.AI.Valuation.TurnOptionValue.FoeReach reach = foes[f];
                CharacterController opponent = reach.Foe;
                if (!KnownPlace.IsSeen(npc, opponent) || !DND35.AI.Knowledge.KnowledgeFacts.ThreatensSpaceOf(npc, opponent))
                    continue;
                if (!(DND35.AI.Valuation.TargetNumbers.KnownArmorClass(npc, opponent) is int opponentAC))
                    continue;
                for (int a = 0; a < side.Count; a++)
                {
                    CharacterController ally = side[a];
                    if (ally == npc || !KnownPlace.IsSeen(npc, ally))
                        continue;
                    // The ally attacks the opponent only where it threatens it; the opponent's next attack on the ally needs
                    // only the opponent to threaten it (the shared rule's "engaging", GameManager.IsEngagedInMelee).
                    bool allyThreatens = DND35.AI.Knowledge.KnowledgeFacts.ThreatensSpaceOf(ally, opponent);
                    if (!allyThreatens && !DND35.AI.Knowledge.KnowledgeFacts.ThreatensSpaceOf(opponent, ally))
                        continue;
                    if (allyThreatens && DND35.AI.Knowledge.KnowledgeFacts.CanAttackThisRound(ally))
                    {
                        float offense = DND35.AI.Valuation.TurnOptionValue.AidOffense(aidModifier, DND35.AI.Valuation.TargetNumbers.MeleeModifierAgainst(npc, ally, opponent), opponentAC,
                            DND35.AI.Valuation.AttackValue.AverageMeleeDamage(ally, npc));
                        if (offense > bestOffense && _gameManager.GetAidAnotherTargetRefusal(npc, ally, opponent) == null)
                        {
                            bestOffense = offense;
                            ctx.CanAidOffense = true;
                            ctx.AidOffenseValue = offense;
                            ctx.AidOffenseAlly = ally;
                            ctx.AidOffenseOpponent = opponent;
                        }
                    }
                    float share = DND35.AI.Valuation.TurnOptionValue.Share(reach, ally, side);
                    if (share <= 0f)
                        continue;
                    // The opponent's hit on the ally, after the ally's resistance and damage reduction (AI-091).
                    float opponentHit = DND35.AI.Valuation.TurnOptionValue.AverageHitOn(npc, opponent, ally);
                    float defense = DND35.AI.Valuation.TurnOptionValue.AidDefense(aidModifier, DND35.AI.Valuation.TargetNumbers.MeleeModifierAgainst(npc, opponent, ally), ally.Stats.ArmorClass,
                        opponentHit, share, DND35.AI.Valuation.TurnOptionValue.DropWeightFor(opponentHit, ally.Stats.CurrentHP));
                    if (defense > bestDefense && _gameManager.GetAidAnotherTargetRefusal(npc, ally, opponent) == null)
                    {
                        bestDefense = defense;
                        ctx.CanAidDefense = true;
                        ctx.AidDefenseValue = defense;
                        ctx.AidDefenseAlly = ally;
                        ctx.AidDefenseOpponent = opponent;
                    }
                }
            }
        }

        ctx.CanTotalDefense = AiLegal.CanUse(npc, ActionIds.TotalDefense, _gameManager);
        if (ctx.CanTotalDefense)
        {
            int ac = npc.Stats.ArmorClass;
            float keptOff = 0f, incoming = 0f;
            for (int f = 0; f < foes.Count; f++)
            {
                DND35.AI.Valuation.TurnOptionValue.FoeReach reach = foes[f];
                if (reach.ReachOf(npc) == DND35.AI.Valuation.TurnOptionValue.ReachKind.None)
                    continue;
                ctx.FoeCanReach = true;
                float share = DND35.AI.Valuation.TurnOptionValue.Share(reach, npc, side);
                if (share <= 0f)
                    continue;
                // The foe's hits after the creature's own resistance and damage reduction (AI-091): a foe that cannot pass
                // it neither drops the creature nor deals the damage total defense would keep off.
                float hit = DND35.AI.Valuation.TurnOptionValue.AverageHitOn(npc, reach.Foe, npc);
                float atAC = reach.DamageOn(npc, ac);
                incoming += atAC * share;
                keptOff += DND35.AI.Valuation.TurnOptionValue.TotalDefensePart(atAC,
                    reach.DamageOn(npc, ac + DND35.AI.Valuation.TurnOptionValue.TotalDefenseBonus), share,
                    DND35.AI.Valuation.TurnOptionValue.DropWeightFor(hit, npc.Stats.CurrentHP));
            }
            ctx.TotalDefenseValue = DND35.AI.Valuation.TurnOptionValue.TotalDefense(keptOff, incoming, ctx.AttackValue);
        }
        return ctx;
    }

    /// <summary>
    /// The melee turn's option for <paramref name="npc"/> before it attacks <paramref name="target"/> (batch 14 step 13,
    /// AI-063, batch 13's C5; D3, D4, C8): the Role's AIProfile.ChooseMeleeTurnOption (the default without a profile),
    /// tilted by the traits (AiBlend.MeleeTurn). For an alternative, <paramref name="action"/> is its catalog context: the
    /// aid-another entry with its ally, opponent and variant, or the total-defense entry. One trace row "MeleeTurnOption"
    /// (legacy Attack, the turn before the step). Synchronous: the caller runs the chosen action.
    /// </summary>
    private MeleeTurnOption ChooseMeleeTurnOptionForAI(CharacterController npc, CharacterController target, AIProfile profile, out ActionContext action)
    {
        action = null;
        if (npc == null || npc.Stats == null || target == null || _gameManager == null || npc.IsGrappling())
            return MeleeTurnOption.Attack;
        MeleeTurnOptionContext ctx = BuildMeleeTurnOptionContext(npc, target);
        MeleeTurnOption roleChoice = profile != null ? profile.ChooseMeleeTurnOption(npc, ctx) : AIProfile.DefaultChooseMeleeTurnOption(ctx);
        MeleeTurnOption choice = DND35.AI.Personality.AiBlend.MeleeTurn(npc, roleChoice, ctx);
        if (!ctx.IsOpen(choice))
            choice = MeleeTurnOption.Attack;
        string values = string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "S={0:0.##} aidOffense={1:0.##} aidDefense={2:0.##} totalDefense={3:0.##} margin={4:0.##} reach={5}",
            ctx.AttackValue, ctx.CanAidOffense ? ctx.AidOffenseValue : 0f, ctx.CanAidDefense ? ctx.AidDefenseValue : 0f,
            ctx.CanTotalDefense ? ctx.ValueOf(MeleeTurnOption.TotalDefense) : 0f, ctx.Margin, ctx.FoeCanReach);
        if (AiDecisionTrace.HasOpenTurn(npc))
            AiDecisionTrace.Record(npc, "MeleeTurnOption", choice.ToString(), MeleeTurnOption.Attack.ToString(),
                ctx.ValueOf(choice) - ctx.AttackValue, values + (choice != roleChoice ? " (Role " + roleChoice + ")" : ""));
        Debug.Log($"[AI][MeleeTurnOption] {npc.Stats.CharacterName}: {choice} (Role {roleChoice}; {values})");

        switch (choice)
        {
            case MeleeTurnOption.AidOffense:
            case MeleeTurnOption.AidDefense:
            {
                bool offense = choice == MeleeTurnOption.AidOffense;
                action = ActionContext.For(ActionIds.AidAnother, npc, ActorSource.AI, offense ? ctx.AidOffenseAlly : ctx.AidDefenseAlly);
                action.Opponent = offense ? ctx.AidOffenseOpponent : ctx.AidDefenseOpponent;
                action.Variant = offense ? AidAnotherActionExecutor.OffenseVariant : AidAnotherActionExecutor.DefenseVariant;
                return choice;
            }
            case MeleeTurnOption.TotalDefense:
                action = ActionContext.For(ActionIds.TotalDefense, npc, ActorSource.AI);
                return choice;
            default:
                return MeleeTurnOption.Attack;
        }
    }

    /// <summary>
    /// The melee routines' alternative to the attack (batch 14 step 13): the aid another or total defense
    /// <see cref="ChooseMeleeTurnOptionForAI"/> chose, run through the catalog (RunAIAction); once performed, the move left
    /// follows (UseMoveAfterStandardAction, D1). <paramref name="outcome"/>.Performed tells the routine its standard action
    /// was used; a refused alternative leaves the attack.
    /// </summary>
    private IEnumerator RunMeleeTurnAlternative(CharacterController npc, CharacterController target, ActionContext action, ActionOutcome outcome)
    {
        yield return _gameManager.StartCoroutine(_gameManager.RunAIAction(action, outcome));
        if (!outcome.Performed || CombatEnded() || npc.Stats == null || !npc.CanTakeTurnActions())
            yield break;
        yield return CombatPacing.Wait(0.5f);
        if (!KeepsRoutineAfterAbility(npc))
            yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, target, CombatStyle.Melee));
    }

    // ── Domain powers (batch 14 step 14, batch 13's C5 leftover; decision D7, design choices C8 and C14) ──

    /// <summary>
    /// Whether the domain-power entry would take <paramref name="domain"/> for <paramref name="npc"/> now (on
    /// <paramref name="target"/> for the touch): the turn's compulsion filter (AiLegal.CanUse) and the executor's own check
    /// (DomainPowerActionExecutor.CanExecute: the day's use, the standard action of the touch, a living target in natural
    /// reach). Pure.
    /// </summary>
    private bool DomainPowerLegal(CharacterController npc, string domain, CharacterController target = null)
    {
        if (npc.Stats.ChosenDomains == null || !npc.Stats.ChosenDomains.Contains(domain) || !AiLegal.CanUse(npc, ActionIds.DomainPower, _gameManager))
            return false;
        ActionDefinition def = ActionCatalog.Get(ActionIds.DomainPower);
        if (def == null || def.Executor == null)
            return false;
        ActionContext probe = ActionContext.For(ActionIds.DomainPower, npc, ActorSource.AI, target);
        probe.Variant = domain;
        return def.Executor.CanExecute(probe).Ok;
    }

    /// <summary>
    /// The turn-start reading of "it will make melee attacks this turn" (C14, Strength): only a grappling creature, whose
    /// grapple checks use Strength (PHB p.156) and which has no melee attack site of its own. Every other turn decides the
    /// feat of strength where its melee attack is certain (DomainPowerSite.MeleeAttack, Smite, ChargeAttack; batch 14 step
    /// 14 review), so a turn that aids another, defends, cures, retreats or casts first does not spend the day's use.
    /// </summary>
    private static bool WillMakeMeleeAttacksFromTurnStart(CharacterController npc)
        => npc != null && npc.IsGrappling();

    /// <summary>
    /// The pure reads of AIProfile.ChooseDomainPower for <paramref name="npc"/> at <paramref name="site"/> (batch 14 step
    /// 14, C8, C14; the values of DND35.AI.Valuation.DomainPowerValue), <paramref name="target"/> the routine's attack target:
    /// <list type="bullet">
    /// <item>TurnStart: the feat of strength, for a grappling creature only (WillMakeMeleeAttacksFromTurnStart);</item>
    /// <item>MeleeAttack: the feat of strength (it is about to attack in melee), and the death touch on the foe with the
    /// best value among those the domain-power entry would take (DomainPowerLegal: the executor's own check, a living
    /// creature past every direct-attack gate, the same for the PC's button), with S the attack it would replace, only
    /// while the standard action is left and no attack has been made. P(touch) is the core's formula (TargetNumbers'
    /// touch modifier and touch AC, with the cleric as the observer) and the foe's current hit points are read true
    /// (TargetNumbers.CurrentHitPoints, until batch 17 hides them); an unrolled ward save and a death ward are not
    /// known, so such a foe is touched and the core rolls the save or finds the ward;</item>
    /// <item>Smite: the feat of strength and the smite, on the sequence's first swing with the target in the weapon's
    /// reach, the smite's gain from the swing's modifier (the shared attack terms), the known AC and the weapon's average
    /// hit;</item>
    /// <item>ChargeAttack (the AI's own charge, at its smite declaration): the feat of strength and the smite, as above.</item>
    /// </list>
    /// No dice, nothing changed; ChooseDomainPowerForAI times it.
    /// </summary>
    internal DomainPowerContext BuildDomainPowerContext(CharacterController npc, DomainPowerSite site, CharacterController target)
    {
        var ctx = new DomainPowerContext { Site = site };
        if (npc == null || npc.Stats == null || npc.Actions == null || npc.Stats.ChosenDomains == null || _gameManager == null)
            return ctx;
        bool targetInReach = target != null && target.Stats != null && !target.Stats.IsDead
                             && !npc.IsEquippedWeaponRanged() && KnownPlace.InWeaponRange(npc, target);
        int clericLevel = Mathf.Max(1, npc.Stats.GetClassLevel("Cleric"));

        switch (site)
        {
            case DomainPowerSite.TurnStart:
                ctx.StrengthOpen = DomainPowerLegal(npc, "Strength");
                ctx.WillMakeMeleeAttacks = ctx.StrengthOpen && WillMakeMeleeAttacksFromTurnStart(npc);
                break;

            case DomainPowerSite.MeleeAttack:
            {
                ctx.StrengthOpen = DomainPowerLegal(npc, "Strength");
                ctx.WillMakeMeleeAttacks = targetInReach;
                if (!targetInReach || !npc.Actions.HasStandardAction || npc.ProgressiveAttackPool.HasStartedAttacking
                    || !npc.Stats.ChosenDomains.Contains("Death")
                    || !(DND35.AI.Valuation.TargetNumbers.KnownArmorClass(npc, target) is int targetAC))
                    break;
                ctx.AttackValue = npc.Actions.HasFullRoundAction
                    ? DND35.AI.Valuation.AttackValue.ExpectedRoundDamage(npc, targetAC, observer: npc)
                    : DND35.AI.Valuation.TurnOptionValue.SingleAttackDamage(npc, npc, targetAC);
                List<CharacterController> all = KnowledgeService.KnownTo(npc);
                for (int i = 0; i < all.Count; i++)
                {
                    CharacterController foe = all[i];
                    if (foe == null || foe == npc || foe.Stats == null || foe.Stats.IsDead || TargetNumbers.CurrentHitPoints(npc, foe) <= 0 || !_gameManager.IsEnemyTeamForAI(npc, foe))
                        continue;
                    if (!DomainPowerLegal(npc, "Death", foe))
                        continue;
                    float touch = DND35.AI.Valuation.AttackValue.HitChance(
                        DND35.AI.Valuation.TargetNumbers.TouchAttackModifier(npc, npc, foe, null),
                        DND35.AI.Valuation.TargetNumbers.TouchArmorClass(npc, npc, foe))
                        * DND35.AI.Valuation.TargetNumbers.TouchNotConcealedChance(npc, npc, foe, false); // the touch meets concealment (combat basics step 7)
                    float value = DND35.AI.Valuation.DomainPowerValue.DeathTouch(touch, clericLevel,
                        DND35.AI.Valuation.TargetNumbers.CurrentHitPoints(npc, foe));
                    if (ctx.DeathTarget == null || value > ctx.DeathTouchValue)
                    {
                        ctx.DeathOpen = true;
                        ctx.DeathTouchValue = value;
                        ctx.DeathTarget = foe;
                    }
                }
                break;
            }

            case DomainPowerSite.Smite:
            case DomainPowerSite.ChargeAttack:
            {
                ctx.StrengthOpen = DomainPowerLegal(npc, "Strength");
                ctx.WillMakeMeleeAttacks = targetInReach;
                if (!targetInReach || npc.ProgressiveAttackPool.HasStartedAttacking || npc.Stats.DestructionSmiteActive
                    || !DomainPowerLegal(npc, "Destruction") || !(DND35.AI.Valuation.TargetNumbers.KnownArmorClass(npc, target) is int smiteAC))
                    break;
                ctx.DestructionOpen = true;
                ctx.SmiteGain = DND35.AI.Valuation.DomainPowerValue.SmiteGain(DND35.AI.Valuation.TargetNumbers.MeleeModifierAgainst(npc, npc, target), smiteAC,
                    DND35.AI.Valuation.AttackValue.AverageMeleeDamage(npc, npc), clericLevel);
                break;
            }
        }
        return ctx;
    }

    /// <summary>
    /// The domain power for <paramref name="npc"/> at <paramref name="site"/> (batch 14 step 14, D7, C14): the Role's
    /// AIProfile.ChooseDomainPower (the default without a profile) on <see cref="BuildDomainPowerContext"/>; no trait tilt
    /// (see the hook). For a power, <paramref name="action"/> is the domain-power entry with the domain as its Variant (and
    /// the touch's target). One trace row "DomainPower" when a power is open (legacy None: before the step no AI used one).
    /// The context and the choice are timed in the Action bucket (owner decision 2026-10-30), the trace text and the log
    /// outside it. Synchronous: GameManager.TryNPCDomainPowerForAI runs the action.
    /// </summary>
    internal DomainPowerChoice ChooseDomainPowerForAI(CharacterController npc, DomainPowerSite site, CharacterController target, out ActionContext action)
    {
        action = null;
        if (npc == null || npc.Stats == null || _gameManager == null)
            return DomainPowerChoice.None;
        DomainPowerContext ctx;
        DomainPowerChoice choice;
        using (AiDecision.Open(AiTimeBucket.Action, npc))
        {
            ctx = BuildDomainPowerContext(npc, site, target);
            if (!ctx.AnyOpen)
                return DomainPowerChoice.None;
            AIProfile profile = GetProfile(npc);
            choice = profile != null ? profile.ChooseDomainPower(npc, ctx) : AIProfile.DefaultChooseDomainPower(ctx);
            if (!ctx.IsOpen(choice))
                choice = DomainPowerChoice.None;
        }
        string values = string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "site={0} strength={1}/{2} smite={3}:{4:0.##} death={5}:{6:0.##} on {7} S={8:0.##}",
            site, ctx.StrengthOpen, ctx.WillMakeMeleeAttacks, ctx.DestructionOpen, ctx.SmiteGain,
            ctx.DeathOpen, ctx.DeathTouchValue, TraceName(ctx.DeathTarget), ctx.AttackValue);
        float bonus = choice == DomainPowerChoice.Death ? ctx.DeathTouchValue - ctx.AttackValue
            : choice == DomainPowerChoice.Destruction ? ctx.SmiteGain : 0f;
        if (AiDecisionTrace.HasOpenTurn(npc))
            AiDecisionTrace.Record(npc, "DomainPower", choice.ToString(), DomainPowerChoice.None.ToString(), bonus, values);
        Debug.Log($"[AI][DomainPower] {npc.Stats.CharacterName}: {choice} ({values})");
        if (choice == DomainPowerChoice.None)
            return choice;

        action = ActionContext.For(ActionIds.DomainPower, npc, ActorSource.AI, choice == DomainPowerChoice.Death ? ctx.DeathTarget : null);
        action.Variant = choice.ToString(); // "Strength", "Destruction" or "Death": the domain's name
        return choice;
    }

    /// <summary>
    /// The prone creature's choice at its turn start (batch 14 step 13, D5, C8): the Role's AIProfile.ChooseProneStart (the
    /// default without a profile) on <see cref="BuildProneStartContext"/>. <paramref name="crawlSquare"/> is the crawl's
    /// square. One trace row "ProneStart" (legacy StandUp, the turn before the step).
    /// </summary>
    internal ProneStartChoice ChooseProneStartForAI(CharacterController npc, out Vector2Int? crawlSquare)
    {
        crawlSquare = null;
        if (npc == null || npc.Stats == null || _gameManager == null)
            return ProneStartChoice.StandUp;
        ProneStartContext ctx = BuildProneStartContext(npc);
        AIProfile profile = GetProfile(npc);
        ProneStartChoice choice = profile != null ? profile.ChooseProneStart(npc, ctx) : AIProfile.DefaultChooseProneStart(ctx);
        if (choice == ProneStartChoice.Crawl)
        {
            if (ctx.CrawlSquare.HasValue && ctx.CanCrawl)
                crawlSquare = ctx.CrawlSquare;
            else
                choice = ProneStartChoice.StayProne;
        }
        string reason = $"threatened={ctx.Threatened} worksProne={ctx.PlannedActionWorksProne} rangedFoe={ctx.RangedFoeInView} reachable={ctx.SquareReachableNextTurn} crawl={(ctx.CrawlSquare.HasValue ? ctx.CrawlSquare.Value.ToString() : "none")}";
        if (AiDecisionTrace.HasOpenTurn(npc))
            AiDecisionTrace.Record(npc, "ProneStart", choice.ToString(), ProneStartChoice.StandUp.ToString(), 0f, reason);
        Debug.Log($"[AI][ProneStart] {npc.Stats.CharacterName}: {choice} ({reason})");
        return choice;
    }

    /// <summary>
    /// The pure reads of AIProfile.ChooseProneStart for the prone <paramref name="npc"/> (batch 14 step 13, D5, C8): whether
    /// a foe threatens any square of its space; whether a foe in view fights with a ranged weapon (the WieldsRanged fact);
    /// whether its planned action works prone (<see cref="PlannedActionWorksProne"/>); and, when all hold, whether a foe
    /// could threaten its space next turn (after a move or a charge) and the adjacent square a crawl reaches (the crawl
    /// entry's own destination rule) whose whole shifted space no foe threatens now or could next turn, farthest from the
    /// nearest foe. A read that cannot change the default answer is
    /// skipped. Timed in the Action bucket.
    /// </summary>
    internal ProneStartContext BuildProneStartContext(CharacterController npc)
    {
        var ctx = new ProneStartContext();
        if (npc == null || npc.Stats == null || _gameManager == null)
            return ctx;
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Action, npc);
        List<CharacterController> all = KnowledgeService.RulesRoster(npc);
        // Every square of its space: a Large creature threatened on any of them is threatened (PHB p.137).
        List<Vector2Int> mine = npc.GetOccupiedSquares();
        for (int s = 0; s < mine.Count && !ctx.Threatened; s++)
            ctx.Threatened = ThreatSystem.IsSquareThreatened(mine[s], npc, all);
        if (ctx.Threatened)
            return ctx;

        GatherSides(npc, out _, out List<DND35.AI.Valuation.TurnOptionValue.FoeReach> foes);
        CharacterController nearest = null;
        int nearestDistance = int.MaxValue;
        for (int i = 0; i < foes.Count; i++)
        {
            CharacterController foe = foes[i].Foe;
            int d = KnownPlace.Distance(npc, foe, chebyshev: false);
            if (d < nearestDistance)
            {
                nearestDistance = d;
                nearest = foe;
            }
            if (!ctx.RangedFoeInView && foes[i].CanAttack)
            {
                DND35.AI.Knowledge.ITargetView view = DND35.AI.Knowledge.KnowledgeService.ViewOf(npc, foe);
                DND35.AI.Knowledge.FactValue ranged = view != null ? view.Get(DND35.AI.Knowledge.FactKey.WieldsRanged) : DND35.AI.Knowledge.FactValue.Unknown;
                ctx.RangedFoeInView = ranged.IsKnown && ranged.Flag;
            }
        }
        if (!ctx.RangedFoeInView)
            return ctx;
        ctx.PlannedActionWorksProne = PlannedActionWorksProne(npc, nearest);
        if (!ctx.PlannedActionWorksProne)
            return ctx;

        for (int i = 0; i < foes.Count && !ctx.SquareReachableNextTurn; i++)
            for (int s = 0; s < mine.Count && !ctx.SquareReachableNextTurn; s++)
                ctx.SquareReachableNextTurn = foes[i].CouldThreatenNextTurn(mine[s]);
        ctx.CanCrawl = AiLegal.CanUse(npc, ActionIds.Crawl, _gameManager);
        if (!ctx.SquareReachableNextTurn || !ctx.CanCrawl)
            return ctx;

        int bestDistance = int.MinValue;
        Vector2Int[] neighbors = SquareGridUtils.GetNeighbors(npc.GridPosition);
        for (int n = 0; n < neighbors.Length; n++)
        {
            Vector2Int cell = neighbors[n];
            if (!_gameManager.IsValidCrawlDestinationForActions(npc, cell))
                continue;
            // The whole space after the crawl, each occupied square shifted by the step: no foe threatens any of it now (the
            // crawl provokes from a foe threatening the space it leaves or enters, PHB p.142) or could next turn.
            Vector2Int delta = cell - npc.GridPosition;
            bool safe = true;
            for (int i = 0; i < foes.Count && safe; i++)
                for (int s = 0; s < mine.Count && safe; s++)
                    safe = !foes[i].CouldThreatenNextTurn(mine[s] + delta);
            if (!safe)
                continue;
            int d = nearest != null ? KnownPlace.AnchorDistance(npc, cell, nearest) : 0;
            if (d > bestDistance)
            {
                bestDistance = d;
                ctx.CrawlSquare = cell;
            }
        }
        return ctx;
    }

    /// <summary>
    /// Whether <paramref name="npc"/>'s turn plan works prone (PHB p.151, Table 8-5 note 3: no ranged weapon but a crossbow
    /// or shuriken, R1, CharacterController.IsRangedWeaponUsableProne, the rule the attack itself applies since combat
    /// basics step 3, CMB-196; casting is not barred), read from what the turn will do rather than the Role alone (batch 14
    /// step 13 review):
    /// <list type="bullet">
    /// <item>a Ranged Role whose main weapon is a crossbow or shuriken it can use now: true;</item>
    /// <item>a Melee Role: false (its routine must move or 5-foot step, which a prone creature cannot, MovementService);</item>
    /// <item>a Healer Role: only on an OffensiveSpell turn (HealerAIProfile.DetermineActionPriority): a Healing turn's cure
    /// is a touch that may need step 12's approach, and a PhysicalAttack turn fights with its weapon;</item>
    /// <item>a casting Role: its turn's best spell (SelectSpell, the ScoreCastableSpells pick) reaches <paramref name="focus"/>
    /// from where it lies, and nothing in its main hand would send a turn whose spells find no target to a shot or a throw
    /// a prone attacker cannot make: a ranged weapon other than a crossbow or shuriken, or a throwable melee weapon the
    /// kiter would throw (AiOutOfReach.ApproachRangeSquares). The attack itself would be refused (CanAttackWithWeapon,
    /// the AI attack guard's AiAttackGuard.CheckProne), so such a creature stands up first instead of losing its turn.</item>
    /// </list>
    /// No profile: false (it stands, as before).
    /// </summary>
    private bool PlannedActionWorksProne(CharacterController npc, CharacterController focus)
    {
        AIProfile profile = GetProfile(npc);
        if (profile == null)
            return false;
        ItemData weapon = npc.GetEquippedMainWeapon();
        if (profile.CombatStyle == CombatStyle.Ranged && weapon != null && weapon.WeaponCat == WeaponCategory.Ranged
            && CharacterController.IsRangedWeaponUsableProne(weapon) && AIProfile.HasUsableRangedWeapon(npc))
            return true;
        if (!profile.IsCastingProfile || profile.CombatStyle == CombatStyle.Melee)
            return false;
        if (ConfusedBehaviorController.ProneBarsMainWeapon(npc)
            || (weapon != null && weapon.RangeIncrement > 0 && GameManager.IsThrowableWeapon(weapon, meleeOnly: true)))
            return false;
        if (profile is HealerAIProfile healer)
        {
            bool hasCastableSpells = HasCastablePreparedSpells(npc);
            bool hasCastableCure = hasCastableSpells && HealerAIProfile.HasCastableCure(npc, _gameManager);
            bool hasCastableUndeadHeal = hasCastableSpells && HealerAIProfile.HasCastableUndeadHeal(npc, _gameManager);
            if (healer.DetermineActionPriority(npc, KnowledgeService.KnownTo(npc), hasCastableSpells, hasCastableCure, hasCastableUndeadHeal) != HealerActionType.OffensiveSpell)
                return false;
        }
        if (focus == null || !HasCastableRangedSpell(npc, focus))
            return false;
        return GetBestAvailableSpellRangeInSquares(npc, focus) >= KnownPlace.Distance(npc, focus, chebyshev: false);
    }

    // ── The healer reaches its patient (batch 14 step 12, AI-047, AI-063; decision D1, design choice C8, owner question Q8) ──

    /// <summary>
    /// A spell that cures hit points (SpellDiceRules.CuresHitPoints: the cure ... wounds spells and Heal, PHB p.32), the
    /// filter of the healer's first spell walk and of its cast after the approach (batch 14 step 12, AI-063).
    /// </summary>
    private static bool IsHealingEffectSpell(SpellData spell) => SpellDiceRules.CuresHitPoints(spell);

    /// <summary>
    /// The healer's spell filter for <paramref name="patient"/> (batch 15 step 13, AI-062): a spell that restores its hit
    /// points (SpellDiceRules.RestoresHitPointsTo: a cure for a living patient, an inflict spell for an undead one, PHB
    /// p.215, p.244); without a patient, <see cref="IsHealingEffectSpell"/>.
    /// </summary>
    private static Func<SpellData, bool> CuresPatient(CharacterController patient)
    {
        if (patient == null || patient.Stats == null)
            return IsHealingEffectSpell;
        return spell => SpellDiceRules.RestoresHitPointsTo(spell, patient.Stats);
    }

    /// <summary>What <see cref="RunHealerApproach"/> did: whether it ended the healer's turn, or moved and left the standard action.</summary>
    private sealed class HealerApproachOutcome
    {
        public bool TurnDone;
        public bool Moved;
    }

    /// <summary>
    /// The pure reads of AIProfile.ChooseHealerApproach for <paramref name="npc"/> and its <paramref name="patient"/>
    /// (batch 14 step 12, C8):
    /// - the price per provoker of a path that provokes (Q8, owner default 2026-10-30): the Role's (1000 when it avoids
    ///   AoOs, as the Healer does; else 2), at most 6 (AiBlend.AoOAgainstFloor) when the patient is at or below the critical
    ///   threshold (HealerAIProfile.IsCriticallyWounded, 25%), then the traits' ProvokeAoO vote (AiBlend.AoOCost: a Forbid
    ///   is 1000 again, so a Cowardly healer that is hurt never provokes);
    /// - the provokers a touch path may have (<see cref="MaxTouchPathProvokers"/>, delegated reading of Q8, 2026-11-23):
    ///   the cure now is worth 6, so a path whose provokers times the price exceed 6 is refused;
    /// - a square beside the patient (a touch spell's reach, PHB p.175) that a 5-foot step reaches (PHB p.144: no move
    ///   this round, it provokes nothing), else that one move action reaches (GameManager.FindTouchApproachSquareForAI,
    ///   each provoker priced as that many squares). Casting there provokes from every foe that threatens it (PHB p.141)
    ///   unless the cure is cast defensively or quickened, and the AI declines a threatened cast it would not make
    ///   defensively (AISpellcastingStrategist.EvaluateDefensiveCasting): so when no castable cure would be cast
    ///   defensively (<see cref="CanCastCureWhileThreatened"/>) a threatened square is refused, else an unthreatened one
    ///   comes first;
    /// - else a move's destination closer to the patient (EvaluateMovementOptions toward a range of 1). That move touches
    ///   no one this turn, so it keeps the Healer's own price, not the critical one: no provoking destination when that
    ///   price forbids provoking.
    /// The healer's own footprint and reach are not read yet (a Large healer is measured from its anchor square; AI-047).
    /// </summary>
    internal HealerApproachContext BuildHealerApproachContext(CharacterController npc, HealerAIProfile healer, CharacterController patient)
    {
        var ctx = new HealerApproachContext();
        if (npc == null || npc.Stats == null || npc.Actions == null || _gameManager == null || _gameManager.Grid == null
            || patient == null || patient == npc || patient.Stats == null || patient.Stats.IsDead)
            return ctx;
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Movement, npc);
        if (!KnownPlace.IsSeen(npc, patient))
            return ctx; // it has no square to go to
        ctx.HasPatient = true;
        ctx.Distance = CasterLevelRules.DistanceToTarget(npc, patient);
        ctx.PatientCritical = healer != null && healer.IsCriticallyWounded(patient);
        AIProfile profile = GetProfile(npc);
        float rolePrice = AvoidsAoOs(npc, profile) ? DND35.AI.Personality.AiBlend.AoOForbidPrice : DND35.AI.Personality.AiBlend.AoOForCeiling;
        float touchRolePrice = ctx.PatientCritical ? Mathf.Min(rolePrice, DND35.AI.Personality.AiBlend.AoOAgainstFloor) : rolePrice;
        ctx.AoOPrice = DND35.AI.Personality.AiBlend.AoOCost(npc, touchRolePrice);
        if (ctx.Distance <= 1)
            return ctx; // in reach already: the cure's failure is not the distance

        List<CharacterController> all = KnowledgeService.RulesRoster(npc);
        bool castsWhenThreatened = CanCastCureWhileThreatened(npc, patient);
        Func<Vector2Int, bool> threatened = c => ThreatSystem.IsSquareThreatened(c, npc, all);

        // A 5-foot step beside the patient.
        if (_gameManager.CanTakeFiveFootStepForAI(npc))
        {
            Vector2Int[] neighbors = SquareGridUtils.GetNeighbors(npc.GridPosition);
            bool bestSafe = false;
            for (int i = 0; i < neighbors.Length; i++)
            {
                Vector2Int c = neighbors[i];
                if (TouchReachFrom(c, patient) > 1 || !_gameManager.CanTakeFiveFootStepToForAI(npc, c))
                    continue;
                bool safe = !threatened(c);
                if (!safe && !castsWhenThreatened)
                    continue;
                if (!ctx.TouchSquare.HasValue || (safe && !bestSafe))
                {
                    ctx.TouchSquare = c;
                    ctx.TouchByFiveFootStep = true;
                    bestSafe = safe;
                }
            }
            if (ctx.TouchSquare.HasValue)
                return ctx;
        }

        if (!AiLegal.CanMoveNow(npc, _gameManager) || npc.Stats.MovementBlockedByCondition)
            return ctx;
        int maxProvokers = MaxTouchPathProvokers(ctx.AoOPrice);
        float pricePerProvoker = maxProvokers == 0 ? 0f : ctx.AoOPrice;
        ctx.TouchSquare = _gameManager.FindTouchApproachSquareForAI(npc, patient, maxProvokers, pricePerProvoker,
            rejectSquare: castsWhenThreatened ? null : threatened,
            preferSquare: castsWhenThreatened ? (Func<Vector2Int, bool>)(c => !threatened(c)) : null);
        if (ctx.TouchSquare.HasValue)
            return ctx;

        // The partial approach touches no one this turn: the Healer's own price (the Role's, priced by the traits).
        float partialPrice = ctx.PatientCritical ? DND35.AI.Personality.AiBlend.AoOCost(npc, rolePrice) : ctx.AoOPrice;
        bool partialNeverProvokes = partialPrice >= DND35.AI.Personality.AiBlend.AoOForbidPrice;
        SquareCell cell = EvaluateMovementOptions(npc, patient.GridPosition, retreat: false, targetCharacter: null, profile: profile,
            preferredRangeOverride: 1, rejectProvokingPaths: partialNeverProvokes);
        if (cell != null && cell.Coords != npc.GridPosition
            && TouchReachFrom(cell.Coords, patient) < TouchReachFrom(npc.GridPosition, patient))
            ctx.PartialSquare = cell.Coords;
        return ctx;
    }

    /// <summary>
    /// The provokers a healer's touch path may have at <paramref name="pricePerProvoker"/> (batch 14 step 12, delegated
    /// reading of Q8, 2026-11-23): the cure now is worth AiBlend.AoOAgainstFloor (6), so provokers times the price may not
    /// exceed it: one provoker at the critical price 6, three at 2, none at 1000 or more, any at a price of 0 or less.
    /// </summary>
    internal static int MaxTouchPathProvokers(float pricePerProvoker)
    {
        if (pricePerProvoker <= 0f)
            return int.MaxValue;
        if (pricePerProvoker >= DND35.AI.Personality.AiBlend.AoOForbidPrice)
            return 0;
        return Mathf.FloorToInt(DND35.AI.Personality.AiBlend.AoOAgainstFloor / pricePerProvoker + 0.0001f);
    }

    /// <summary>
    /// Whether <paramref name="npc"/> would cast one of its castable cures (HealerAIProfile.CastableCures) in a threatened
    /// square without provoking (batch 14 step 12): a quickened cure (PHB p.98; CastActionRules.IsQuickened) or one the AI
    /// casts defensively (AISpellcastingStrategist.ShouldCastDefensively, PHB p.140), as EvaluateDefensiveCasting decides.
    /// </summary>
    private bool CanCastCureWhileThreatened(CharacterController npc, CharacterController patient)
    {
        // The spells that cure this patient: an undead one's are the inflict spells (batch 15 step 13, AI-062).
        List<SpellData> cures = HealerAIProfile.CastableHealsFor(npc, _gameManager, patient);
        for (int i = 0; i < cures.Count; i++)
        {
            SpellData cure = cures[i];
            if (CastActionRules.IsQuickened(SpellCastRequest.AiMetamagicFor(cure), SpellCastRequest.AiSourceFor(npc, cure))
                || AISpellcastingStrategist.ShouldCastDefensively(npc, cure))
                return true;
        }
        return false;
    }

    /// <summary>The distance in squares from <paramref name="cell"/> to the nearest square <paramref name="patient"/> occupies (1 is a touch's reach).</summary>
    private static int TouchReachFrom(Vector2Int cell, CharacterController patient)
    {
        List<Vector2Int> squares = patient.GetOccupiedSquares();
        if (squares == null || squares.Count == 0)
            return SquareGridUtils.GetDistance(cell, patient.GridPosition);
        int best = int.MaxValue;
        for (int i = 0; i < squares.Count; i++)
            best = Mathf.Min(best, SquareGridUtils.GetDistance(cell, squares[i]));
        return best;
    }

    /// <summary>
    /// The healer's approach after its cure found no patient in reach (batch 14 step 12, AI-047, AI-063; C8): the Role's
    /// AIProfile.ChooseHealerApproach on <see cref="BuildHealerApproachContext"/>, tilted by the traits
    /// (AiBlend.HealerApproach), one decision-trace row "HealerApproach". MoveAndCast takes the 5-foot step (through
    /// GameManager.TryTakeFiveFootStepForAI) or the move (the catalog's move entry, RunAIAction) beside the patient, then
    /// casts a cure in the same turn (PHB p.138, D1), which ends the turn; when the cure is then refused the kiter uses
    /// the standard action. PartialApproach moves toward the patient and leaves the standard action to the kiter. Kiter
    /// does nothing here: the caller runs today's turn.
    /// </summary>
    private IEnumerator RunHealerApproach(CharacterController npc, HealerAIProfile healer, CharacterController patient, HealerApproachOutcome outcome)
    {
        if (npc == null || npc.Stats == null || outcome == null)
            yield break;
        HealerApproachContext ctx = BuildHealerApproachContext(npc, healer, patient);
        AIProfile profile = GetProfile(npc);
        HealerApproachChoice roleChoice = profile != null
            ? profile.ChooseHealerApproach(npc, ctx)
            : AIProfile.DefaultChooseHealerApproach(ctx);
        HealerApproachChoice choice = DND35.AI.Personality.AiBlend.HealerApproach(npc, roleChoice, ctx);
        string name = npc.Stats.CharacterName;
        string patientName = patient != null && patient.Stats != null ? patient.Stats.CharacterName : "?";
        if (AiDecisionTrace.HasOpenTurn(npc))
            AiDecisionTrace.Record(npc, "HealerApproach", choice.ToString(), roleChoice.ToString(), 0f,
                ctx.HasPatient
                    ? $"distance={ctx.Distance} critical={ctx.PatientCritical} aooPrice={ctx.AoOPrice:0.##} touch={(ctx.TouchSquare.HasValue ? (ctx.TouchByFiveFootStep ? "step" : "move") : "none")} partial={ctx.PartialSquare.HasValue}"
                    : "no patient");
        Debug.Log($"[AI][Healer] {name}: approach {choice} (Role {roleChoice}) to {patientName}; distance={ctx.Distance} critical={ctx.PatientCritical} aooPrice={ctx.AoOPrice:0.##} touch={ctx.TouchSquare} step={ctx.TouchByFiveFootStep} partial={ctx.PartialSquare}");

        switch (choice)
        {
            case HealerApproachChoice.MoveAndCast:
            {
                if (!ctx.TouchSquare.HasValue)
                    yield break;
                if (ctx.TouchByFiveFootStep)
                {
                    if (!_gameManager.TryTakeFiveFootStepForAI(npc, ctx.TouchSquare.Value))
                        yield break;
                    _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{name} takes a 5-foot step to reach {patientName}."));
                    yield return CombatPacing.Wait(0.35f);
                }
                else
                {
                    ActionContext moveCtx = ActionContext.For(ActionIds.Move, npc, ActorSource.AI);
                    moveCtx.Cell = ctx.TouchSquare.Value;
                    var move = new ActionOutcome();
                    yield return _gameManager.StartCoroutine(_gameManager.RunAIAction(moveCtx, move));
                    if (CombatEnded() || npc.Stats == null || !npc.CanTakeTurnActions())
                    {
                        outcome.TurnDone = true;
                        yield break;
                    }
                    if (!move.Performed)
                        yield break; // refused, nothing spent: today's turn
                    _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{name} moves to reach {patientName}."));
                    yield return CombatPacing.Wait(0.5f);
                }
                outcome.Moved = true;
                if (CombatEnded() || npc.Stats == null || !npc.CanTakeTurnActions())
                {
                    outcome.TurnDone = true;
                    yield break;
                }
                if (TryExecuteSpellcastAction(npc, patient, CuresPatient(patient)))
                {
                    if (_gameManager.ReadiedCastDeferred) yield return _gameManager.WaitForDeferredReadiedCast(); // a cast waiting for a readied-action answer (combat basics step 17)
                    Debug.Log($"[AI][Healer] {name} moved and healed {patientName}.");
                    yield return CombatPacing.Wait(0.5f);
                    // A quickened cure keeps the standard action (PHB p.98): the kiter uses it.
                    outcome.TurnDone = !KeepsRoutineAfterAbility(npc);
                }
                yield break;
            }

            case HealerApproachChoice.PartialApproach:
            {
                if (!ctx.PartialSquare.HasValue || !AiLegal.CanMoveNow(npc, _gameManager))
                    yield break;
                ActionContext moveCtx = ActionContext.For(ActionIds.Move, npc, ActorSource.AI);
                moveCtx.Cell = ctx.PartialSquare.Value;
                var move = new ActionOutcome();
                yield return _gameManager.StartCoroutine(_gameManager.RunAIAction(moveCtx, move));
                if (CombatEnded() || npc.Stats == null || !npc.CanTakeTurnActions())
                {
                    outcome.TurnDone = true;
                    yield break;
                }
                if (!move.Performed)
                    yield break;
                outcome.Moved = true;
                _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{name} moves toward {patientName} to heal them."));
                yield return CombatPacing.Wait(0.5f);
                yield break;
            }
        }
    }

    /// <summary>What <see cref="TryHealerFirstAid"/> did.</summary>
    private sealed class HealerFirstAidOutcome
    {
        /// <summary>The first aid was given (the standard action spent; the Heal check made).</summary>
        public bool Gave;
        /// <summary>A 5-foot step or a move was taken toward the patient.</summary>
        public bool Moved;
        /// <summary>The healer can do nothing more this turn (it dropped, or the fight ended).</summary>
        public bool TurnDone;
    }

    /// <summary>
    /// A healer with no castable cure gives first aid to a dying ally (PHB p.75-76, p.145, Table 8-2: a DC 15 Heal check,
    /// a standard action that provokes; combat basics step 12, CMB-224), else to a bleeding one or itself (DC 10, MM p.238,
    /// CRE-352; <paramref name="tendBleeding"/>: only a healer with no spell to cast instead, and never while the swarm that
    /// wounds the patient still lies on it, BleedingRules.WoundWillReopen): the dying allies (HPState.Dying) before the bleeding, one already beside it first, then the nearest
    /// (CasterLevelRules.DistanceToTarget, 3D); for each, in place when the first-aid entry allows it now (its CanExecute: adjacent, GameManager.IsAdjacent), else a 5-foot step (no move this round, provokes
    /// nothing, PHB p.144) or one move action (GameManager.FindTouchApproachSquareForAI) to a square from which the patient
    /// is in touch reach. The attacks of opportunity are priced as the healer's touch approach prices them
    /// (<see cref="BuildHealerApproachContext"/>: the Role's price, at most AiBlend.AoOAgainstFloor for a patient this
    /// low, then the traits; <see cref="MaxTouchPathProvokers"/> provokers at most): the foes that threaten the square
    /// where it kneels (first aid provokes from each) and, apart, the path's provokers are each held to that limit. One
    /// decision-trace row "FirstAid" (outside the hash; legacy "none": no first aid before this step). An AI routine picks
    /// it only when the entry allows it (AiLegal.CanUse and the executor's CanExecute), so no pick runs outside the legal set.
    /// </summary>
    private IEnumerator TryHealerFirstAid(CharacterController npc, List<CharacterController> all, HealerFirstAidOutcome outcome, bool tendBleeding)
    {
        if (npc == null || npc.Stats == null || npc.Actions == null || outcome == null || _gameManager == null)
            yield break;
        ActionDefinition entry = ActionCatalog.Get(ActionIds.FirstAid);
        if (entry == null || entry.Executor == null || !npc.Actions.HasStandardAction || !npc.Stats.CanAttemptSkill("Heal")
            || GameManager.GetSupportActionGrappleRefusal(npc) != null)
            yield break;

        var patients = new List<CharacterController>();
        if (all != null)
            for (int i = 0; i < all.Count; i++)
            {
                CharacterController c = all[i];
                if (c == null || c.Stats == null || c.Stats.IsDead || c.IsDead)
                    continue;
                if (c != npc && !TeamUtility.IsAlly(npc, c))
                    continue;
                bool dying = c != npc && c.CurrentHPState == HPState.Dying;
                if (c != npc && !KnownPlace.IsSeen(npc, c))
                    continue; // no square to go to
                if (!dying && !(tendBleeding && BleedingRules.IsBleeding(c) && !BleedingRules.WoundWillReopen(c, all)))
                    continue;
                patients.Add(c);
            }
        if (patients.Count == 0)
            yield break;
        // Stable order: the dying before the bleeding, the nearest first (3D), then the combatant order.
        var order = new List<int>();
        for (int i = 0; i < patients.Count; i++) order.Add(i);
        order.Sort((x, y) =>
        {
            bool xDying = patients[x].CurrentHPState == HPState.Dying, yDying = patients[y].CurrentHPState == HPState.Dying;
            if (xDying != yDying)
                return xDying ? -1 : 1;
            int dx = CasterLevelRules.DistanceToTarget(npc, patients[x]);
            int dy = CasterLevelRules.DistanceToTarget(npc, patients[y]);
            return dx != dy ? dx.CompareTo(dy) : x.CompareTo(y);
        });

        AIProfile profile = GetProfile(npc);
        float rolePrice = AvoidsAoOs(npc, profile) ? DND35.AI.Personality.AiBlend.AoOForbidPrice : DND35.AI.Personality.AiBlend.AoOForCeiling;
        // A dying patient is past the critical threshold: the touch approach's critical price (Q8's default).
        float price = DND35.AI.Personality.AiBlend.AoOCost(npc, Mathf.Min(rolePrice, DND35.AI.Personality.AiBlend.AoOAgainstFloor));
        int maxProvokers = MaxTouchPathProvokers(price);
        float pricePerProvoker = maxProvokers == 0 ? 0f : price;
        Func<Vector2Int, int> kneelProvokers = c => ThreatSystem.GetThreateningEnemies(c, npc, KnowledgeService.SeenOf(npc, all)).Count;

        string name = npc.Stats.CharacterName;
        CharacterController patient = null;
        Vector2Int? square = null;
        bool byStep = false;
        string reason = "no patient in reach";
        using (AiDecision.Open(AiTimeBucket.Movement, npc))
        {
            for (int k = 0; k < order.Count && patient == null; k++)
            {
                CharacterController p = patients[order[k]];
                if (entry.Executor.CanExecute(ActionContext.For(ActionIds.FirstAid, npc, ActorSource.AI, p)).Ok)
                {
                    if (kneelProvokers(npc.GridPosition) <= maxProvokers)
                    {
                        patient = p;
                        break;
                    }
                    // Too threatened here: a less threatened square beside the same patient (the searches below reject
                    // this one by its provoker count).
                    reason = "too many foes threaten its square";
                }
                // Its own wound: treated where it stands or not at all.
                if (p == npc)
                    continue;
                // A 5-foot step beside the patient.
                if (_gameManager.CanTakeFiveFootStepForAI(npc))
                {
                    Vector2Int[] neighbors = SquareGridUtils.GetNeighbors(npc.GridPosition);
                    for (int i = 0; i < neighbors.Length; i++)
                    {
                        Vector2Int c = neighbors[i];
                        if (CasterLevelRules.DistanceToTargetFrom(npc, c, p) > 1 || !_gameManager.CanTakeFiveFootStepToForAI(npc, c))
                            continue;
                        if (kneelProvokers(c) > maxProvokers)
                            continue;
                        if (!square.HasValue || kneelProvokers(c) < kneelProvokers(square.Value))
                            square = c;
                    }
                    if (square.HasValue)
                    {
                        patient = p;
                        byStep = true;
                        break;
                    }
                }
                // One move action beside the patient, only when a standard action still follows it (not for a disabled,
                // staggered or slowed healer limited to one action, nor after its move action is spent).
                if (!npc.Actions.SingleActionOnly && !npc.Actions.MoveActionUsed
                    && AiLegal.CanMoveNow(npc, _gameManager) && !npc.Stats.MovementBlockedByCondition)
                {
                    square = _gameManager.FindTouchApproachSquareForAI(npc, p, maxProvokers, pricePerProvoker,
                        rejectSquare: c => kneelProvokers(c) > maxProvokers,
                        preferSquare: c => kneelProvokers(c) == 0);
                    if (square.HasValue)
                    {
                        patient = p;
                        break;
                    }
                }
            }
        }

        if (AiDecisionTrace.HasOpenTurn(npc))
            AiDecisionTrace.Record(npc, "FirstAid", patient == null ? "none" : (square.HasValue ? (byStep ? "step+FirstAid" : "move+FirstAid") : "FirstAid"),
                "none", 0f, patient == null
                    ? $"patients={patients.Count} {reason} aooPrice={price:0.##}"
                    : $"patient={patient.Stats.CharacterName} aooPrice={price:0.##} maxProvokers={maxProvokers}");
        if (patient == null)
            yield break;
        string patientName = patient.Stats.CharacterName;

        if (square.HasValue)
        {
            if (byStep)
            {
                if (!_gameManager.TryTakeFiveFootStepForAI(npc, square.Value))
                    yield break;
                _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{name} takes a 5-foot step to reach {patientName}."));
                yield return CombatPacing.Wait(0.35f);
            }
            else
            {
                ActionContext moveCtx = ActionContext.For(ActionIds.Move, npc, ActorSource.AI);
                moveCtx.Cell = square.Value;
                var move = new ActionOutcome();
                yield return _gameManager.StartCoroutine(_gameManager.RunAIAction(moveCtx, move));
                if (CombatEnded() || npc.Stats == null || !npc.CanTakeTurnActions())
                {
                    outcome.TurnDone = true;
                    yield break;
                }
                if (!move.Performed)
                    yield break; // refused, nothing spent: the turn the priority picked
                _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{name} moves to reach {patientName}."));
                yield return CombatPacing.Wait(0.5f);
            }
            outcome.Moved = true;
            if (CombatEnded() || npc.Stats == null || !npc.CanTakeTurnActions())
            {
                outcome.TurnDone = true;
                yield break;
            }
        }

        // The entry's own gates once more (the move's attacks of opportunity may have changed them).
        ActionContext aidCtx = ActionContext.For(ActionIds.FirstAid, npc, ActorSource.AI, patient);
        if (!AiLegal.CanUse(npc, ActionIds.FirstAid, _gameManager) || !entry.Executor.CanExecute(aidCtx).Ok)
            yield break;
        var aid = new ActionOutcome();
        yield return _gameManager.StartCoroutine(_gameManager.RunAIAction(aidCtx, aid));
        outcome.Gave = aid.Performed;
        if (CombatEnded() || npc.Stats == null || !npc.CanTakeTurnActions())
            outcome.TurnDone = true;
        if (aid.Performed)
            yield return CombatPacing.Wait(0.5f);
    }

    /// <summary>The Role's legacy AoO avoidance (Movement.AvoidAoOs, unless the profile ignores AoOs now), as EvaluateMovementOptions reads it.</summary>
    internal static bool AvoidsAoOs(CharacterController npc, AIProfile profile)
        => profile != null && profile.Movement != null && profile.Movement.AvoidAoOs && !profile.ShouldIgnoreAoO(npc);

    /// <summary>The routine style of a creature with no profile on the top-level sites (lay on hands, turn undead, bardic music, a maintained spell).</summary>
    private static CombatStyle StyleWithoutProfile(NPCAIBehavior behavior)
        => behavior == NPCAIBehavior.RangedKiter || behavior == NPCAIBehavior.Ranged ? CombatStyle.Ranged : CombatStyle.Melee;

    /// <summary>
    /// Whether a Spring Attack or Shot on the Run (combat basics step 18) ends the routine: it made its attack, or the
    /// creature has no standard action left. A split move whose first leg ran but made no attack (the target out of reach
    /// after a short leg, a readied action, the gate refused) leaves the standard action for the rest of the routine
    /// (step 18 review); a refused one spent nothing.
    /// </summary>
    private static bool SplitMoveEndsTurn(CharacterController npc, ActionOutcome outcome)
    {
        if (outcome == null || !outcome.Performed)
            return false;
        var req = outcome.CoreOutcome as MoveAttackMoveRequest;
        return (req != null && req.Attacked) || npc.Actions == null || !npc.Actions.HasStandardAction;
    }

    /// <summary>What <see cref="TrySecondApproach"/> did.</summary>
    internal sealed class SecondApproachOutcome
    {
        /// <summary>The creature gave up its standard action and moved again.</summary>
        public bool Moved;
        /// <summary>The standard action went to a spell, a breath, a gaze, a sonic attack or a readied attack instead.</summary>
        public bool ActedInstead;
    }

    /// <summary>
    /// The second half of a double move (PHB p.135-136: a creature may take two move actions in place of a standard and a
    /// move action), for a routine whose move action is spent and which found no legal attack (<paramref name="focus"/>:
    /// the foe it closes on). The standard action goes first to what the first move opened: a spell
    /// (<see cref="TryCastBeforeMelee"/>), a breath, gaze or sonic attack (<see cref="TryBreathOptionTurn"/>), or a weapon
    /// set against a likely charge (<see cref="AiReadyChoice.ChooseSetAgainstCharge"/>); the caller has already tried its
    /// own ranged special attack and the wall in its way. Otherwise the creature moves again when that ends nearer to the
    /// focus (its best square by <see cref="EvaluateMovementOptions"/>, with <paramref name="preferredRange"/> when the
    /// caller names one); one that never provokes takes no provoking route, and none moves again toward an undead it turned or
    /// to a square that would end a turning. Nothing is spent when no such square exists.
    /// Every AI-run creature uses it, an NPC, a summon and a party member. An AI choice, not a rule: the move itself is
    /// the shared executor's (<see cref="RunSecondMove"/>).
    /// </summary>
    internal IEnumerator TrySecondApproach(CharacterController npc, CharacterController focus, int? preferredRange = null, SecondApproachOutcome outcome = null)
    {
        if (outcome == null)
            outcome = new SecondApproachOutcome();
        if (CombatEnded() || npc == null || npc.Stats == null || !npc.CanTakeTurnActions() || !AiLegal.CanMoveAgainNow(npc, _gameManager))
            yield break;
        if (focus == null || focus.Stats == null || focus.Stats.IsDead || ApproachCannotReach(npc, focus))
            yield break;

        AIProfile profile = GetProfile(npc);
        if (TryCastBeforeMelee(npc, focus, profile))
        {
            outcome.ActedInstead = true;
            if (_gameManager.ReadiedCastDeferred) yield return _gameManager.WaitForDeferredReadiedCast(); // a cast waiting for a readied-action answer (combat basics step 17)
            yield return CombatPacing.Wait(0.8f);
            if (!KeepsRoutineAfterAbility(npc)) // a quickened cast leaves the standard action
                yield break;
        }

        var ability = new BreathTurnOutcome();
        yield return _gameManager.StartCoroutine(TryBreathOptionTurn(npc, focus, CombatStyle.Melee, ability));
        outcome.ActedInstead |= ability.UsedAbility;
        if (ability.TurnDone || CombatEnded() || !npc.CanTakeTurnActions() || !AiLegal.CanMoveAgainNow(npc, _gameManager))
            yield break;

        ReadiedAction setReady = AiReadyChoice.ChooseSetAgainstCharge(_gameManager, this, npc);
        if (setReady != null)
        {
            var ready = new ActionOutcome();
            yield return AiReadyChoice.Ready(_gameManager, npc, setReady, ready);
            if (ready.Performed)
            {
                outcome.ActedInstead = true;
                yield return CombatPacing.Wait(0.5f);
                yield break;
            }
        }

        if (focus == null || focus.Stats == null || focus.Stats.IsDead)
            yield break; // the quickened spell dropped it
        // Coming within 10 feet of an undead it turned ends the turning (PHB p.159): it never moves again after one, nor to a
        // square that close to another (as UseMoveAfterStandardAction).
        if (_gameManager.IsTurnedByForAI(focus, npc))
            yield break;
        bool neverProvokes = DND35.AI.Personality.AiBlend.AoOCost(npc, AvoidsAoOs(npc, profile)
            ? DND35.AI.Personality.AiBlend.AoOForbidPrice
            : DND35.AI.Personality.AiBlend.AoOForCeiling) >= DND35.AI.Personality.AiBlend.AoOForbidPrice;
        SquareCell cell = EvaluateMovementOptions(npc, PlaceToGo(npc, focus), retreat: false, focus, profile, preferredRange,
            rejectCell: c => _gameManager.WouldBreakTurningAtForAI(npc, c), rejectProvokingPaths: neverProvokes);
        if (IsNoMove(npc, cell))
            yield break;
        // The evaluator returns the best square to move to, even when staying is better: only a square nearer to the foe
        // (at the height the move ends at) is worth the standard action.
        int feet = _heightPlans.TryGetValue(npc, out HeightPlan plan) && plan.Cell == cell.Coords ? plan.Feet : npc.ElevationFeet;
        if (KnownPlace.DistanceFrom(npc, cell.Coords, feet, focus, chebyshev: false) >= KnownPlace.Distance(npc, focus, chebyshev: false))
        {
            Debug.Log($"[AI][SecondMove] {npc.Stats.CharacterName} keeps its place: no square nearer to {focus.Stats.CharacterName}");
            yield break;
        }

        var again = new MoveAttempt();
        yield return _gameManager.StartCoroutine(RunSecondMove(npc, cell.Coords, focus, again));
        outcome.Moved = again.Started;
    }

    /// <summary>
    /// Moves <paramref name="npc"/> again with its standard action given up for a second move action (PHB p.135-136),
    /// through the one move executor the PC's second move uses (MoveRequest.ConvertingStandard); the log line shows only
    /// once the move starts. A refused move spends nothing. The caller has asked <see cref="AiLegal.CanMoveAgainNow"/>.
    /// <paramref name="feet"/>: the height a flier ends at (null: its own).
    /// </summary>
    private IEnumerator RunSecondMove(CharacterController npc, Vector2Int destination, CharacterController focus, MoveAttempt attempt, int? feet = null)
    {
        yield return _gameManager.StartCoroutine(
            _gameManager.MoveCharacterAlongComputedPathForAI(MoveRequest.ForAI(npc, destination, _gameManager.GetPlayerMoveSecondsPerStepForAI(), MoveSpend.MoveAction, attempt)
                .ConvertingStandard()
                .AtElevation(feet)
                .LoggingOnStart(CombatLogHelper.Info("", $"{npc.Stats.CharacterName} gives up its standard action to move toward {focus.Stats.CharacterName}."))));
        if (attempt.Started && !CombatEnded())
            yield return CombatPacing.Wait(0.5f);
    }

    private IEnumerator ExecuteAggressiveMeleeTurn(CharacterController npc, CharacterController target)
    {
        if (npc == null || target == null || target.Stats == null || target.Stats.IsDead)
            yield break;

        // Death/disable check: NPC may have been killed by damage before this method runs
        if (CombatEnded()) yield break; // victory or defeat already declared (CORE-011)
        if (!npc.CanTakeTurnActions())
        {
            Debug.Log($"🔥 [AI] {npc.Stats.CharacterName} cannot act (HP={npc.Stats.CurrentHP}) at start of aggressive melee turn — turn ended");
            yield break;
        }

        AIProfile profile = GetProfile(npc);

        // ── Debug: log special ability status ──
        if (npc.HasRangedSpecialAttack || npc.HasAuraAbility || npc.HasEngulf || npc.HasTerrainManipulation)
        {
            Debug.Log($"[AI][SpecialAbilities] {npc.Stats.CharacterName}: " +
                $"RangedSpecial={npc.HasRangedSpecialAttack} (ready={npc.IsRangedSpecialAttackReady}), " +
                $"Aura={npc.HasAuraAbility}, Engulf={npc.HasEngulf}, Terrain={npc.HasTerrainManipulation}");
        }

        // ── Special ability priorities before movement ──
        // Standard-action ranged special attacks (NOT free-action ones like Spittle).
        // Free-action attacks are already fired at turn start in ExecuteNPCTurn.
        if (npc.HasRangedSpecialAttack)
        {
            RangedSpecialAttackDefinition preMovAttack = npc.GetRangedSpecialAttackDefinition();
            if (preMovAttack != null && !preMovAttack.IsFreeAction)
            {
                int distance = KnownPlace.Distance(npc, target, chebyshev: false);
                int rangeSquares = preMovAttack.RangeFeet / 5;
                
                if (distance <= rangeSquares)
                {
                    Debug.Log($"[AI] {npc.Stats.CharacterName} attempting ranged special attack (distance {distance} squares, range {rangeSquares} squares)");
                    if (TryExecuteRangedSpecialAttack(npc, target)) // the core ran the combat-end check
                    {
                        yield return CombatPacing.Wait(0.8f);
                        yield break;
                    }
                }
            }
        }

        // A melee caster casts first (batch 13 step 8, AI-002): the turn's spell through the catalog's cast entry, when
        // the profile asks for it (AIProfile.ShouldTryCastBeforeMelee: a castable spell with a combat effect). The move
        // action follows the cast (batch 14 step 11, AI-077: AIProfile.ChooseAfterStandardAction, a melee Role closing on
        // its target); a quickened cast keeps the melee turn going (PHB p.98); a held touch charge is delivered by
        // ExecuteNPCTurn. With no spell worth casting nothing is spent and the melee turn goes on.
        if (TryCastBeforeMelee(npc, target, profile))
        {
            if (_gameManager.ReadiedCastDeferred) yield return _gameManager.WaitForDeferredReadiedCast(); // a cast waiting for a readied-action answer (combat basics step 17)
            yield return CombatPacing.Wait(0.8f);
            if (!KeepsRoutineAfterAbility(npc))
            {
                yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, target, CombatStyle.Melee));
                yield break;
            }
        }

        // A ready breath weapon weighed against the melee (batch 16 step 11, AI-033): every breather breathes when its
        // breath is worth at least its attacks (TryBreathOptionTurn); its move action follows the breath.
        var breathTurn = new BreathTurnOutcome();
        yield return _gameManager.StartCoroutine(TryBreathOptionTurn(npc, target, CombatStyle.Melee, breathTurn));
        if (breathTurn.TurnDone || CombatEnded() || !npc.CanTakeTurnActions())
            yield break;
        if (breathTurn.UsedAbility && !npc.Actions.HasStandardAction)
            yield break;

        // An overrun is a move through the target's space (PHB p.157; batch 12 step 20, D11), planned before the move and
        // made through the one overrun the PC uses; the attack follows when the standard action is left (an avoided overrun
        // costs none). An AI stopgap (AIProfile.ShouldOverrun) until the batch 13 catalog.
        bool overran = false;
        if (profile != null && profile.ShouldOverrun(npc, target)
            && _gameManager.TryPlanOverrunPathForAI(npc, target, out List<Vector2Int> overrunPath))
        {
            var overrun = new OverrunMoveOutcome();
            yield return _gameManager.StartCoroutine(_gameManager.NPCExecuteOverrunForAI(npc, overrunPath, overrun));
            if (CombatEnded()) yield break; // victory or defeat already declared (CORE-011)
            if (!npc.CanTakeTurnActions() || !npc.Actions.HasStandardAction)
                yield break;
            overran = overrun.Started;
        }

        // Spring Attack (combat basics step 18, CMB-023, D3; PHB p.100): in, one attack, out again, when its worth in
        // expected hit points beats the full attack or the move and attack (a charge's ending too) by the margin
        // (AiMoveAttackMoveChoice); weighed before the charge, which would leave it beside its target.
        if (FeatManager.HasSpringAttack(npc.Stats))
        {
            AiMoveAttackMoveChoice.Choice spring = AiMoveAttackMoveChoice.Choose(_gameManager, npc, MoveAttackMoveKind.SpringAttack);
            if (spring != null)
            {
                var springOutcome = new ActionOutcome();
                yield return _gameManager.StartCoroutine(AiMoveAttackMoveChoice.Run(_gameManager, npc, spring, springOutcome));
                if (CombatEnded() || !npc.CanTakeTurnActions() || SplitMoveEndsTurn(npc, springOutcome))
                    yield break;
            }
        }

        AIActionType action = overran ? AIActionType.Attack : SelectBestAction(npc, target, preferAggression: true);
        if (action == AIActionType.Charge)
        {
            yield return _gameManager.StartCoroutine(_gameManager.NPCExecuteChargeForAI(npc, target, ShouldNPCChargeBullRush(npc, target)));
            yield break;
        }

        // A weapon set against a likely charge (combat basics step 17, D3; PHB p.116-121, p.160): ready instead of closing in.
        ReadiedAction setReady = AiReadyChoice.ChooseSetAgainstCharge(_gameManager, this, npc);
        if (setReady != null)
        {
            var readyOutcome = new ActionOutcome();
            yield return AiReadyChoice.Ready(_gameManager, npc, setReady, readyOutcome);
            if (readyOutcome.Performed)
            {
                yield return CombatPacing.Wait(0.5f);
                yield break;
            }
        }

        // This approach takes the move action (AI-034): after a search move it is skipped, and only the out-of-reach approach
        // below may still move the NPC, with its standard action (AiOutOfReach, TrySecondApproach).
        bool triedApproach = false;
        if (!SquareAttackRules.InWeaponRange(npc, target) && AiLegal.CanMoveNow(npc, _gameManager) && !ApproachCannotReach(npc, target))
        {
            triedApproach = true;
            SquareCell bestCell = EvaluateMovementOptions(npc, PlaceToGo(npc, target), retreat: false, target, profile);
            if (bestCell != null)
            {
                var advanceMove = new MoveAttempt();
                yield return _gameManager.StartCoroutine(
                    _gameManager.MoveCharacterAlongComputedPathForAI(MoveRequest.ForAI(npc, bestCell.Coords, _gameManager.GetPlayerMoveSecondsPerStepForAI(), MoveSpend.MoveAction, advanceMove)));

                // ── Death/disable check after movement ──
                // Creature may have been killed by area damage (Wall of Fire, etc.) during movement.
                if (CombatEnded()) yield break; // victory or defeat already declared (CORE-011)
                if (!npc.CanTakeTurnActions())
                {
                    Debug.Log($"🔥 [AI] {npc.Stats.CharacterName} dropped during movement (HP={npc.Stats.CurrentHP}) — turn ended");
                    yield break;
                }

                if (!advanceMove.Refused) // a refused move spends nothing and the routine goes on (D3; the executor spent this one first)
                {
                    // Activate terrain manipulation after moving closer
                    if (npc.HasTerrainManipulation)
                        ActivateTerrainManipulation(npc);

                    _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{npc.Stats.CharacterName} advances toward {target.Stats.CharacterName}!"));
                    yield return CombatPacing.Wait(0.5f);
                }
            }
        }

        // ── Death/disable re-check before attack phase ──
        if (CombatEnded()) yield break; // victory or defeat already declared (CORE-011)
        if (!npc.CanTakeTurnActions())
        {
            Debug.Log($"🔥 [AI] {npc.Stats.CharacterName} cannot act before attack phase (HP={npc.Stats.CurrentHP}) — turn ended");
            yield break;
        }

        // The attack target is chosen among the targets the attack guard allows (batch 13 step 5, D1): another foe in reach
        // when the one it closed on is out of reach; without one, the routine's other options, then the profile's (C1).
        List<CharacterController> attackPool = KnowledgeService.KnownTo(npc);
        CharacterController attackTarget = SelectGuardPassingTarget(npc, attackPool, allowThrow: false);
        target = attackTarget ?? SelectBestTarget(npc, attackPool);
        if (target == null)
            yield break;

        if (attackTarget != null && !target.Stats.IsDead)
        {
            // ── Try Engulf attack if adjacent and available ──
            if (npc.HasEngulf && EngulfActionExecutor.IsAdjacent(npc, target))
            {
                Debug.Log($"[AI] {npc.Stats.CharacterName} attempting engulf");
                if (TryExecuteEngulf(npc, target))
                {
                    yield return CombatPacing.Wait(0.8f);
                    yield break;
                }
            }

            // The standard action's alternatives to the attack (batch 14 step 13, AI-063, C8): aid another (PHB p.154, D3)
            // or total defense (PHB p.142, D4) where its value beats the attack's by the margin; the move left follows.
            if (ChooseMeleeTurnOptionForAI(npc, target, profile, out ActionContext alternative) != MeleeTurnOption.Attack)
            {
                var alternativeOutcome = new ActionOutcome();
                yield return _gameManager.StartCoroutine(RunMeleeTurnAlternative(npc, target, alternative, alternativeOutcome));
                if (alternativeOutcome.Performed || CombatEnded() || !npc.CanTakeTurnActions())
                    yield break;
            }

            // Fall back to normal melee attacks
            // Each melee attack step may be replaced by a maneuver (CMB-102).
            yield return _gameManager.StartCoroutine(PerformMeleeAttackActionWithManeuvers(npc, target, profile));
        }
        else
        {
            // ── Post-movement ranged special attack ──
            // If we moved but still can't reach melee range, try standard-action ranged special attack.
            // Free-action attacks (Spittle) were already fired at turn start — skip them here.
            if (npc.HasRangedSpecialAttack && npc.IsRangedSpecialAttackReady)
            {
                RangedSpecialAttackDefinition postMovAttack = npc.GetRangedSpecialAttackDefinition();
                if (postMovAttack != null && !postMovAttack.IsFreeAction)
                {
                    int postMoveDistance = KnownPlace.Distance(npc, target, chebyshev: false);
                    int rangeSquares = postMovAttack.RangeFeet / 5;
                    if (postMoveDistance <= rangeSquares)
                    {
                        Debug.Log($"[AI] {npc.Stats.CharacterName} attempting post-movement ranged special attack (distance {postMoveDistance} squares, range {rangeSquares} squares)");
                        if (TryExecuteRangedSpecialAttack(npc, target)) // the core ran the combat-end check
                        {
                            yield return CombatPacing.Wait(0.8f);
                            yield break;
                        }
                    }
                }
            }

            // ── AI: Wall of Ice interaction ──
            // If the NPC cannot reach the target but is adjacent to a Wall of Ice,
            // try to attack or break through the wall to clear the path.
            yield return _gameManager.StartCoroutine(TryAIWallInteraction(npc, target));

            // A routine that did not try to close in (it thought the target in reach, or had no move): the profile's
            // alternatives (C1). One that did and still reaches no foe moves again with the standard action left.
            if (!triedApproach && !CombatEnded() && npc.CanTakeTurnActions())
                yield return _gameManager.StartCoroutine(RunOutOfReachAlternatives(npc, target, CombatStyle.Melee, allowThrow: false));
            else if (triedApproach)
                yield return _gameManager.StartCoroutine(TrySecondApproach(npc, target));
        }
    }

    // ══════════════════════════════════════════════════════════════════
    //  Dragon Tactical Turn
    // ══════════════════════════════════════════════════════════════════

    /// <summary>
    /// A breather's three options of a turn (batch 15 step 14, AI-037, for the dragon; every AI breather since batch 16 step
    /// 11, AI-033): its best spell, its breath, its melee. Was DragonOption.
    /// </summary>
    internal enum BreathOption { Spell, Breath, Melee }

    /// <summary>
    /// A breather's choice among its options in expected hit points (batch 15 step 14, AI-037 narrowed, for the dragon;
    /// generalised by batch 16 step 11 for every AI routine that breathes, AI-033; was ChooseDragonOption; AI choice, design
    /// choice C8, game direction the owner may overrule): the spell only when it is worth more than both the breath and the
    /// melee; else the breath when it is worth something and at least the melee; else the melee (which closes on a foe out
    /// of reach). A spell, which spends a spell per day, never wins a tie. A routine without the dragon's spell comparison
    /// passes 0 for the spell. Pure.
    /// </summary>
    internal static BreathOption ChooseBreathOption(float spellValue, float breathValue, float meleeValue)
    {
        if (spellValue > 0f && spellValue > breathValue && spellValue > meleeValue)
            return BreathOption.Spell;
        if (breathValue > 0f && breathValue >= meleeValue)
            return BreathOption.Breath;
        return BreathOption.Melee;
    }

    private static string FormatValue(float v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// Whether <paramref name="npc"/> can make a breath plan's move and still breathe this turn: a move it may start now
    /// (AiLegal.CanMoveNow) and a turn not limited to a single action (ActionEconomy.SingleActionOnly: disabled, staggered,
    /// slowed, a zombie's single actions), where the move would spend the one action the breath needs (MM p.69: the breath
    /// is a standard action; batch 13 step 18 review, AI-102).
    /// </summary>
    internal static bool CanMoveBeforeBreath(GameManager gm, CharacterController npc)
        => npc != null && npc.Actions != null && !npc.Actions.SingleActionOnly && AiLegal.CanMoveNow(npc, gm);

    /// <summary>
    /// The trace note of a breath plan's mode: empty for a creature with one breath (the DragonChoice row as before batch
    /// 16 step 11), else ", mode N (label)".
    /// </summary>
    private static string BreathModeNote(CharacterController npc, int mode)
    {
        if (npc == null || npc.BreathModeCount <= 1)
            return string.Empty;
        BreathWeaponDefinition bw = npc.GetBreathMode(mode);
        return $", mode {mode} ({(bw != null ? bw.Label() : "?")})";
    }

    /// <summary>What <see cref="TryBreathOptionTurn"/> did (batch 16 step 11; the active gaze, step 13).</summary>
    internal sealed class BreathTurnOutcome
    {
        /// <summary>A use of the breath was spent.</summary>
        public bool Breathed;
        /// <summary>The creature used its active gaze (its standard action; batch 16 step 13).</summary>
        public bool Gazed;
        /// <summary>A summoned creature used a spell-like ability (<see cref="TrySummonSpellLikeTurn"/>; batch 16 step 17).</summary>
        public bool CastSpellLike;
        /// <summary>The creature used its sonic attack (the scare, the moan, the bay; its standard action; batch 16 step 18).</summary>
        public bool UsedSonic;
        /// <summary>The breath, the active gaze, the sonic attack or a summon's spell-like ability took the standard action.</summary>
        public bool UsedAbility => Breathed || Gazed || CastSpellLike || UsedSonic;
        /// <summary>The routine stops here: it breathed and ran the move after it, the combat ended, or the creature dropped.</summary>
        public bool TurnDone;
    }

    /// <summary>
    /// The breath option of every AI routine but the Dragon's (batch 16 step 11, AI-033; the Dragon routine weighs its
    /// spell too, ExecuteDragonTurn): the aggressive and defensive melee routines (the Grappler, Brute and Animal profiles
    /// run them), the ranged routine and a summoned creature's routine ask it before their melee branch (a summoned
    /// Dragon-profile creature, the Summon Monster III hell hound, too: a summon never runs ExecuteDragonTurn), and
    /// TrySecondApproach asks it again after an approach that reached no foe (the Dragon routine's included). Gated first,
    /// before any path search, by a ready breath (HasBreathWeapon, IsBreathWeaponReady) and the legal set
    /// (AiLegal.CanUse: the breath entry's CanStart, a standard action and an actor free to act, MM p.69, then the turn's
    /// compulsion filter). Then it weighs the breath (BreathValue.ThisTurn at BreathThresholds.Default, or a Dragon
    /// profile's thresholds: every mode, DC2)
    /// against its best attack this turn (AttackValueThisTurn) with <see cref="ChooseBreathOption"/> (no spell: the
    /// routine's own cast-first ran before), traced as a BreathChoice row; when the breath wins, moves to the plan's square
    /// when it can still breathe after the move (CanMoveBeforeBreath, AI-102), breathes the plan's mode at the best aim
    /// from where it stands (BreathValue.FindBestStandStill) through the catalog's breath entry, and spends its move
    /// action after the breath (<see cref="UseMoveAfterStandardAction"/>, with <paramref name="styleAfter"/> for a
    /// creature with no profile). A refused breath spends nothing and the routine goes on. AI choice, design choice C8.
    /// </summary>
    internal IEnumerator TryBreathOptionTurn(CharacterController npc, CharacterController focus, CombatStyle styleAfter, BreathTurnOutcome outcome)
    {
        if (outcome == null)
            outcome = new BreathTurnOutcome();
        // A gazer's active gaze first (batch 16 step 13, DC3): weighed against the same attacks.
        if (npc != null && GazeRules.GazeOf(npc) != null)
        {
            yield return _gameManager.StartCoroutine(TryActiveGazeOptionTurn(npc, focus, styleAfter, outcome));
            if (outcome.Gazed || outcome.TurnDone)
                yield break;
        }
        // A sonic attack next (batch 16 step 18, CRE-079): the krenshar's scare, the cloaker's moan, the shadow mastiff's bay.
        if (npc != null && AuraTriggerRules.ActionAuraOf(npc) != null)
        {
            yield return _gameManager.StartCoroutine(TrySonicAttackOptionTurn(npc, focus, styleAfter, outcome));
            if (outcome.UsedSonic || outcome.TurnDone)
                yield break;
        }
        if (npc == null || npc.Stats == null || !npc.HasBreathWeapon || !npc.IsBreathWeaponReady)
            yield break;
        if (CombatEnded() || !npc.CanTakeTurnActions() || !AiLegal.CanUse(npc, ActionIds.BreathWeapon, _gameManager))
            yield break;

        List<CharacterController> all = KnowledgeService.KnownTo(npc);
        // A Dragon-profile creature reaches this as a summon (the hell hound, Summon Monster III: a summon takes the
        // summoned creature's routine, never ExecuteDragonTurn) or from TrySecondApproach: it keeps its profile's thresholds
        // (batch 16 step 11 review).
        BreathThresholds limits = npc.aiProfile is DragonAIProfile dragonLimits ? dragonLimits.BreathThresholds : BreathThresholds.Default;
        BreathPlan? plan;
        string modeWhy;
        float breathValue;
        float meleeValue = 0f;
        string meleeWhy = "not weighed";
        using (AiDecision.Open(AiTimeBucket.Action, npc))
        {
            breathValue = BreathValue.ThisTurn(_gameManager, npc, limits, all, out plan, out modeWhy);
            if (breathValue > 0f)
                meleeValue = AttackValueThisTurn(_gameManager, npc, all, out meleeWhy, out CharacterController _, out bool _);
        }
        BreathOption choice = ChooseBreathOption(0f, breathValue, meleeValue);
        string why = $"breath {FormatValue(breathValue)}"
            + (plan.HasValue ? $" ({plan.Value.EnemyHits} foes{BreathModeNote(npc, plan.Value.Mode)})" : " (no aim)")
            + $" melee {FormatValue(meleeValue)} ({meleeWhy}); {modeWhy}";
        if (AiDecisionTrace.HasOpenTurn(npc))
            AiDecisionTrace.Record(npc, "BreathChoice", choice.ToString(), "Melee", breathValue, why);
        Debug.Log($"[AI][Breath] {npc.Stats.CharacterName} weighs {why}: {choice}");
        if (choice != BreathOption.Breath || !plan.HasValue)
            yield break;

        BreathPlan bp = plan.Value;
        if (bp.RequiresMove && CanMoveBeforeBreath(_gameManager, npc))
        {
            var breathMove = new MoveAttempt();
            yield return _gameManager.StartCoroutine(
                _gameManager.MoveCharacterAlongComputedPathForAI(MoveRequest.ForAI(npc, bp.Position, _gameManager.GetPlayerMoveSecondsPerStepForAI(), MoveSpend.MoveAction, breathMove)));
            if (CombatEnded() || !npc.CanTakeTurnActions())
            {
                outcome.TurnDone = true; // victory or defeat declared (CORE-011), or dropped while moving (CMB-073)
                yield break;
            }
            if (breathMove.Refused)
                Debug.Log($"[AI][Breath] {npc.Stats.CharacterName} cannot reach its breath position ({breathMove.Reason}) — breathing from where it stands");
            else
            {
                _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("🔥",
                    $"{npc.Stats.CharacterName} moves into position to use its breath weapon!"));
                yield return CombatPacing.Wait(0.4f);
            }
        }

        BreathPlan? fire = BreathValue.FindBestStandStill(npc, bp.Mode, limits, all, _gameManager);
        if (!fire.HasValue || fire.Value.AimTarget == null)
        {
            Debug.Log($"[AI][Breath] {npc.Stats.CharacterName} has no breath aim from {npc.GridPosition} (mode {bp.Mode}) — the routine goes on");
            yield break;
        }
        // Asked again after the move: an attack of opportunity on the way can leave it disabled (one action, PHB p.145), so
        // the move spent the breath's standard action; the pick stays inside the legal set (AI-080).
        if (!AiLegal.CanUse(npc, ActionIds.BreathWeapon, _gameManager))
        {
            Debug.Log($"[AI][Breath] {npc.Stats.CharacterName} may no longer breathe after its move — the routine goes on");
            yield break;
        }
        var breathOutcome = new ActionOutcome();
        yield return _gameManager.StartCoroutine(
            _gameManager.NPCExecuteBreathWeaponForAI(npc, fire.Value.AimTarget, breathOutcome, bp.Mode, fire.Value.Aim));
        outcome.Breathed = breathOutcome.Performed;
        if (CombatEnded() || npc.Stats == null || !npc.CanTakeTurnActions())
        {
            outcome.TurnDone = true;
            yield break;
        }
        if (!outcome.Breathed)
        {
            Debug.Log($"[AI][Breath] {npc.Stats.CharacterName}'s breath was refused ({breathOutcome.Refusal.Reason}) — the routine goes on");
            yield break;
        }
        yield return CombatPacing.Wait(0.8f);
        if (!KeepsRoutineAfterAbility(npc))
        {
            yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, focus, styleAfter));
            outcome.TurnDone = true;
        }
    }

    /// <summary>
    /// An AI-run summoned creature's spell-like abilities (batch 16 step 17, AI-108; asked by
    /// GameManager.AI_SummonedCreature after its breath option): a summon with a usable ability that has a modelled combat
    /// effect (<see cref="AiSpellLikeCandidates.HasUsableCombatAbility"/>) weighs its abilities as the melee routines'
    /// cast-first step does (<see cref="TryExecuteSpellcastAction"/> with <see cref="AIProfile.IsCastFirstCandidate"/>, a
    /// candidate scoring above doing nothing), so the same creature has the option set a Ui summon has in its spell menu.
    /// A summon's summoning, conjuring, teleportation and planar travel abilities are refused by the rules
    /// (SpellLikeAbilityRules.Refusal, PHB p.286) and never become candidates. After a cast the move action follows
    /// (<see cref="UseMoveAfterStandardAction"/>, melee style), unless the standard action is still left. True in
    /// <see cref="BreathTurnOutcome.CastSpellLike"/> when it cast; nothing spent otherwise. AI choice, design choice C8.
    /// </summary>
    internal IEnumerator TrySummonSpellLikeTurn(CharacterController summon, CharacterController focus, BreathTurnOutcome outcome)
    {
        if (outcome == null)
            outcome = new BreathTurnOutcome();
        if (CombatEnded() || summon == null || summon.Stats == null || summon.Actions == null || !summon.CanTakeTurnActions()
            || !summon.Actions.HasStandardAction || !AiSpellLikeCandidates.HasUsableCombatAbility(summon))
            yield break;
        Debug.Log($"[AI][Spell] {summon.Stats.CharacterName} (summoned) weighs its spell-like abilities (AI-108)");
        if (!TryExecuteSpellcastAction(summon, focus, AIProfile.IsCastFirstCandidate, minScore: 0f))
            yield break;
        if (_gameManager.ReadiedCastDeferred) yield return _gameManager.WaitForDeferredReadiedCast(); // a cast waiting for a readied-action answer (combat basics step 17)
        outcome.CastSpellLike = true;
        if (CombatEnded() || summon.Stats == null || !summon.CanTakeTurnActions())
        {
            outcome.TurnDone = true;
            yield break;
        }
        yield return CombatPacing.Wait(0.8f);
        if (!KeepsRoutineAfterAbility(summon))
        {
            yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(summon, focus, CombatStyle.Melee));
            outcome.TurnDone = true;
        }
    }

    /// <summary>
    /// The active gaze option (batch 16 step 13, MM p.310, DR5, DC3; asked first by <see cref="TryBreathOptionTurn"/>, so
    /// every routine that asks the breath asks it): a gazer whose eyes are open and whose gaze entry is in the legal set
    /// (AiLegal.CanUse: the entry's CanStart, a standard action, the turn's compulsion filter) values the gaze at each foe
    /// it could fix from where it stands (GazeRules.ActiveGazeRefusal: an opponent in range with line of effect) as
    /// GazeValue.ActiveValue, and uses it on the best foe when that beats its best attack this turn (AttackValueThisTurn),
    /// traced as a GazeChoice row. The gaze runs through the catalog's gaze entry; the move action follows it
    /// (<see cref="UseMoveAfterStandardAction"/>). No move toward a foe first: an AI simplification, recorded with DC3.
    /// </summary>
    internal IEnumerator TryActiveGazeOptionTurn(CharacterController npc, CharacterController focus, CombatStyle styleAfter, BreathTurnOutcome outcome)
    {
        if (npc == null || npc.Stats == null || GazeRules.GazeOf(npc) == null || npc.GazeStance == GazeStance.Shut)
            yield break;
        if (CombatEnded() || !npc.CanTakeTurnActions() || !AiLegal.CanUse(npc, ActionIds.Gaze, _gameManager))
            yield break;

        List<CharacterController> all = KnowledgeService.KnownTo(npc);
        CharacterController bestTarget = null;
        float gazeValue = 0f;
        float attackValue = 0f;
        string attackWhy = "not weighed";
        using (AiDecision.Open(AiTimeBucket.Action, npc))
        {
            for (int i = 0; i < all.Count; i++)
            {
                CharacterController foe = all[i];
                if (foe == null || foe == npc || GazeRules.ActiveGazeRefusal(npc, foe) != null)
                    continue;
                float v = GazeValue.ActiveValue(npc, foe);
                if (v > gazeValue)
                {
                    gazeValue = v;
                    bestTarget = foe;
                }
            }
            if (gazeValue > 0f)
                attackValue = AttackValueThisTurn(_gameManager, npc, all, out attackWhy, out CharacterController _, out bool _);
        }
        if (bestTarget == null)
            yield break;
        bool gaze = gazeValue > attackValue;
        string why = $"gaze {FormatValue(gazeValue)} at {bestTarget.Stats.CharacterName} attack {FormatValue(attackValue)} ({attackWhy})";
        if (AiDecisionTrace.HasOpenTurn(npc))
            AiDecisionTrace.Record(npc, "GazeChoice", gaze ? "Gaze" : "Attack", "Attack", gazeValue, why);
        Debug.Log($"[AI][Gaze] {npc.Stats.CharacterName} weighs {why}: {(gaze ? "gaze" : "attack")}");
        if (!gaze)
            yield break;

        var gazeOutcome = new ActionOutcome();
        yield return _gameManager.StartCoroutine(
            _gameManager.RunAIAction(ActionContext.For(ActionIds.Gaze, npc, ActorSource.AI, bestTarget), gazeOutcome));
        outcome.Gazed = gazeOutcome.Performed;
        if (CombatEnded() || npc.Stats == null || !npc.CanTakeTurnActions())
        {
            outcome.TurnDone = true;
            yield break;
        }
        if (!outcome.Gazed)
        {
            Debug.Log($"[AI][Gaze] {npc.Stats.CharacterName}'s gaze was refused ({gazeOutcome.Refusal.Reason}) — the routine goes on");
            yield break;
        }
        yield return CombatPacing.Wait(0.8f);
        if (!KeepsRoutineAfterAbility(npc))
        {
            yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, focus, styleAfter));
            outcome.TurnDone = true;
        }
    }

    /// <summary>
    /// The sonic attack option (batch 16 step 18, CRE-079; asked by <see cref="TryBreathOptionTurn"/> after the active
    /// gaze, so every routine that asks the breath asks it): a creature whose ability is used as a standard action
    /// (AuraTriggerRules.ActionAuraOf: the krenshar's scare, the cloaker's moan, the shadow mastiff's bay) and whose
    /// sonic-attack entry is in the legal set (AiLegal.CanUse: the entry's CanStart, a standard action, the turn's
    /// compulsion filter) values each effect and aim from where it stands (SonicAttackValue.Best: foes in the area add,
    /// allies subtract) and uses the best when it beats its best attack this turn (AttackValueThisTurn), traced as a
    /// SonicChoice row. It runs through the catalog's sonic-attack entry (RunAIAction, ActionContext.Variant the effect);
    /// the move action follows it (<see cref="UseMoveAfterStandardAction"/>). No move into a better aim first: an AI
    /// simplification, as the active gaze's (DC3). A creature without the ability is never asked, so its trace is unchanged.
    /// </summary>
    internal IEnumerator TrySonicAttackOptionTurn(CharacterController npc, CharacterController focus, CombatStyle styleAfter, BreathTurnOutcome outcome)
    {
        if (npc == null || npc.Stats == null || AuraTriggerRules.ActionAuraOf(npc) == null)
            yield break;
        if (CombatEnded() || !npc.CanTakeTurnActions() || !AiLegal.CanUse(npc, ActionIds.SonicAttack, _gameManager))
            yield break;

        List<CharacterController> all = KnowledgeService.KnownTo(npc);
        SonicAttackPlan? plan;
        float attackValue = 0f;
        string attackWhy = "not weighed";
        using (AiDecision.Open(AiTimeBucket.Action, npc))
        {
            plan = SonicAttackValue.Best(_gameManager, npc, all);
            if (plan.HasValue)
                attackValue = AttackValueThisTurn(_gameManager, npc, all, out attackWhy, out CharacterController _, out bool _);
        }
        if (!plan.HasValue)
            yield break;
        SonicAttackPlan p = plan.Value;
        bool use = p.Value > attackValue;
        string what = p.Mode.FullName + (p.Aim != null && p.Aim.Stats != null ? " at " + p.Aim.Stats.CharacterName : string.Empty);
        string why = $"{what} {FormatValue(p.Value)} ({p.Foes} foes, {p.Allies} others) attack {FormatValue(attackValue)} ({attackWhy})";
        if (AiDecisionTrace.HasOpenTurn(npc))
            AiDecisionTrace.Record(npc, "SonicChoice", use ? "Sonic" : "Attack", "Attack", p.Value, why);
        Debug.Log($"[AI][Sonic] {npc.Stats.CharacterName} weighs {why}: {(use ? "sonic attack" : "attack")}");
        if (!use)
            yield break;

        ActionContext ctx = ActionContext.For(ActionIds.SonicAttack, npc, ActorSource.AI, p.Aim);
        ctx.Variant = p.Variant;
        ctx.Aim = p.Cone;
        var sonicOutcome = new ActionOutcome();
        yield return _gameManager.StartCoroutine(_gameManager.RunAIAction(ctx, sonicOutcome));
        outcome.UsedSonic = sonicOutcome.Performed;
        if (CombatEnded() || npc.Stats == null || !npc.CanTakeTurnActions())
        {
            outcome.TurnDone = true;
            yield break;
        }
        if (!outcome.UsedSonic)
        {
            Debug.Log($"[AI][Sonic] {npc.Stats.CharacterName}'s sonic attack was refused ({sonicOutcome.Refusal.Reason}) — the routine goes on");
            yield break;
        }
        yield return CombatPacing.Wait(0.8f);
        if (!KeepsRoutineAfterAbility(npc))
        {
            yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, focus, styleAfter));
            outcome.TurnDone = true;
        }
    }

    /// <summary>
    /// The AI's gaze stance at its turn start (batch 16 step 13, MM p.310, DR5, DC3; AI choices the owner may overrule):
    /// the expected loss of one save against each opposing gazer it sees within the gaze's range plus the gazer's move
    /// (GazeValue.SelfLossPerSave: its fail chance times DC2's effect weight, against its current hit points) is weighed
    /// against the stance's cost. Averting halves the loss (50% to need no save) and costs 20% of its best attack this turn
    /// when that attack is at a gazer (AttackValueThisTurn's best foe); it averts when the half it saves is greater. It shuts
    /// its eyes only when it needs no sight this turn: no attack in reach, no move (blind, it moves at half speed and
    /// cannot see where to go) and no spells (a caster aims at others, a healer at allies); a looser stance it wants comes only
    /// at its next turn start (DR38 of batch 17), so shut eyes also cost it the sight of its next turn, which a creature that
    /// can do nothing gives up. A gazer that is blinded or invisible has no gaze (GazeRules.NoGazeReason) and is not counted; one that
    /// turned its gaze off is, for it may turn it on again for free. The stance is taken through
    /// the catalog's gaze-stance entry (RunAIActionNow) and traced as a GazeStance row; nothing is traced or logged while
    /// no gazer is near and the stance stays normal, so fights without a gazer keep their hashes.
    /// </summary>
    internal void TryChooseGazeStanceForAI(CharacterController npc)
    {
        if (npc == null || npc.Stats == null || npc.IsDead || !npc.CanTakeTurnActions())
            return;
        GazeStance current = npc.GazeStance;
        bool shut = current == GazeStance.Shut;
        // Blinded by anything else, it meets no gaze: nothing to weigh.
        bool blindOtherwise = !shut && npc.HasCondition(CombatConditionType.Blinded);
        float loss = 0f;
        var gazers = new List<string>();
        GazeStance want = GazeStance.Normal;
        float attackValue = 0f;
        string attackWhy = "not weighed";
        float cost = 0f;
        using (AiDecision.Open(AiTimeBucket.Action, npc))
        {
            List<CharacterController> all = KnowledgeService.KnownTo(npc);
            for (int i = 0; !blindOtherwise && i < all.Count; i++)
            {
                CharacterController g = all[i];
                AuraAbilityDefinition gaze = GazeRules.GazeOf(g);
                if (gaze == null || g == npc || g.Stats == null || TargetNumbers.OutOfFight(npc, g) || !TeamUtility.IsEnemy(g, npc))
                    continue;
                // That one out of its sight has turned invisible since, it cannot tell.
                if (TargetNumbers.GazeStanceOf(npc, g) == GazeStance.Shut || TargetNumbers.Suffers(npc, g, CombatConditionType.Blinded)
                    || (KnownPlace.IsSeen(npc, g) && SightRules.IsInvisibleTo(null, g)))
                    continue;
                if (!shut && !SightRules.SeesWithEyes(npc, g))
                    continue;
                int reach = Mathf.Max(1, gaze.RangeFeet / 5) + Mathf.Max(0, TargetNumbers.MoveSquares(npc, g));
                if (KnownPlace.Distance(npc, g, chebyshev: false) > reach)
                    continue;
                float l = GazeValue.SelfLossPerSave(npc, g);
                if (l <= 0f)
                    continue;
                loss += l;
                gazers.Add(g.Stats.CharacterName);
            }
            if (loss <= 0f && current == GazeStance.Normal)
                return;

            if (loss > 0f)
            {
                attackValue = AttackValueThisTurn(_gameManager, npc, all, out attackWhy, out CharacterController bestFoe, out bool _);
                cost = bestFoe != null && GazeRules.GazeOf(bestFoe) != null ? GazeRules.AvertedMissChancePercent / 100f * attackValue : 0f;
                float avertSaves = loss * (GazeRules.AllyAvertChancePercent / 100f);
                bool needsNoSight = attackValue <= 0f && !AiLegal.CanMoveNow(npc, _gameManager) && npc.Spellcasting == null
                                    && !AiSpellLikeCandidates.HasUsableCombatAbility(npc); // an SLA-only caster still needs sight (batch 16 step 16 review)
                if (needsNoSight)
                    want = GazeStance.Shut;
                else if (avertSaves > cost)
                    want = GazeStance.Averted;
            }
        }
        string why = $"gaze loss {FormatValue(loss)} ({(gazers.Count > 0 ? string.Join(", ", gazers) : "no gazer near")}),"
            + $" averting saves {FormatValue(loss * GazeRules.AllyAvertChancePercent / 100f)}, costs {FormatValue(cost)} (attack {FormatValue(attackValue)}: {attackWhy})";
        if (AiDecisionTrace.HasOpenTurn(npc))
            AiDecisionTrace.Record(npc, "GazeStance", GazeRules.VariantOf(want), GazeRules.VariantOf(current), loss, why);
        Debug.Log($"[AI][Gaze] {npc.Stats.CharacterName} stance {GazeRules.VariantOf(current)} -> {GazeRules.VariantOf(want)}: {why}");
        if (want == current)
            return;
        ActionContext ctx = ActionContext.For(ActionIds.GazeStance, npc, ActorSource.AI);
        ctx.Variant = GazeRules.VariantOf(want);
        if (!AiLegal.CanUse(npc, ActionIds.GazeStance, _gameManager))
        {
            Debug.Log($"[AI][Gaze] {npc.Stats.CharacterName} may not change its gaze stance now");
            return;
        }
        ActionOutcome o = _gameManager.RunAIActionNow(ctx);
        if (o != null && !o.Performed)
            Debug.Log($"[AI][Gaze] {npc.Stats.CharacterName}'s stance change was refused ({o.Refusal.Reason})");
    }

    /// <summary>
    /// The AI gazer's choice to turn its gaze off or on at its turn start (DMG p.294; batch 17 step 3, CRE-470; an AI choice the
    /// owner may overrule), through the catalog's gaze-stance entry the PC's button runs: off while the saves of the creatures it
    /// does not fight, within the gaze's range now and averting (50% to need no save, MM p.310), would cost more expected hit
    /// points (GazeValue.PassiveValue) than the saves of the foes it sees within the gaze's range plus its own move; on
    /// otherwise. A foe that averts its eyes counts half. A gazer that is blinded, invisible (R18) or has its eyes shut
    /// has no gaze to switch (DR39) and chooses nothing. Traced as a GazeSwitch row only when an ally is at risk or the gaze is off, so other fights keep their hashes.
    /// </summary>
    internal void TryChooseGazeSwitchForAI(CharacterController npc)
    {
        AuraAbilityDefinition gaze = GazeRules.GazeOf(npc);
        if (gaze == null || npc.Stats == null || npc.IsDead || !npc.CanTakeTurnActions()
            || npc.GazeStance == GazeStance.Shut || npc.HasCondition(CombatConditionType.Blinded) || SightRules.IsInvisibleTo(null, npc))
            return;
        float allies = 0f, foes = 0f;
        using (AiDecision.Open(AiTimeBucket.Action, npc))
        {
            List<CharacterController> all = KnowledgeService.KnownTo(npc);
            int range = Mathf.Max(1, gaze.RangeFeet / 5);
            for (int i = 0; i < all.Count; i++)
            {
                CharacterController c = all[i];
                if (c == null || c == npc || c.Stats == null || TargetNumbers.OutOfFight(npc, c))
                    continue;
                bool foe = TeamUtility.IsEnemy(npc, c);
                int distance = KnownPlace.Distance(npc, c, chebyshev: false);
                if (distance > range + (foe ? Mathf.Max(0, npc.Stats.MoveRange) : 0) || (foe && !npc.CanVisuallyPerceive(c)))
                    continue;
                float v = GazeValue.PassiveValue(npc, c);
                if (foe)
                    foes += TargetNumbers.GazeStanceOf(npc, c) == GazeStance.Averted ? v * (1f - GazeRules.AllyAvertChancePercent / 100f) : v;
                else
                    allies += v * (1f - GazeRules.AllyAvertChancePercent / 100f);
            }
        }
        if (allies <= 0f && !npc.GazeTurnedOff)
            return;
        bool off = allies > foes;
        string want = off ? GazeRules.GazeOffVariant : GazeRules.GazeOnVariant;
        string why = $"allies would lose {FormatValue(allies)}, foes {FormatValue(foes)}";
        if (AiDecisionTrace.HasOpenTurn(npc))
            AiDecisionTrace.Record(npc, "GazeSwitch", want, npc.GazeTurnedOff ? GazeRules.GazeOffVariant : GazeRules.GazeOnVariant, foes - allies, why);
        Debug.Log($"[AI][Gaze] {npc.Stats.CharacterName} {want}: {why}");
        if (off == npc.GazeTurnedOff || !AiLegal.CanUse(npc, ActionIds.GazeStance, _gameManager))
            return;
        ActionContext ctx = ActionContext.For(ActionIds.GazeStance, npc, ActorSource.AI);
        ctx.Variant = want;
        ActionOutcome o = _gameManager.RunAIActionNow(ctx);
        if (o != null && !o.Performed)
            Debug.Log($"[AI][Gaze] {npc.Stats.CharacterName}'s gaze switch was refused ({o.Refusal.Reason})");
    }

    /// <summary>
    /// The best attack <paramref name="npc"/> can make this turn in expected hit points (batch 15 step 14 for the dragon's
    /// melee, shared since step 15 with the potion trigger, AiConsumableChooser, DC4, so the AI has one value scale): the
    /// best over its living foes of a full attack (AttackValue.ExpectedRoundDamage) on a foe the attack guard lets it
    /// attack from where it stands, with its full-round action left; else one attack (AttackValue.ExpectedSingleAttackDamage)
    /// on a foe it may attack now, or on a foe within one move plus its reach (GameManager.GetCurrentMoveRangeSquares, its
    /// natural reach; the distance between the nearest squares of the two spaces, CharacterController.GetMinimumDistanceToTarget)
    /// when it may move (AiLegal.CanMoveNow). A creature limited to a single action (ActionEconomy.SingleActionOnly) cannot
    /// move and then attack, since the move spends its only action (PHB p.141); it may still make a partial charge, a
    /// standard action that moves up to its speed (PHB p.154), so when no foe passes the attack guard from where it stands a
    /// foe is valued only when the charge core's legality allows that charge (GameManager.CanChargeTarget, ChargeCore's
    /// CanCharge), as one attack with the charge's +2 (an AC two lower); when a foe does pass the guard only the foes it
    /// already threatens count, since a charge away would provoke from them and cost it 2 AC, neither counted (AI-102). Each
    /// against the foe's
    /// AC, after its mitigation. 0 when no foe is within reach this turn (a move alone deals nothing), or without a
    /// GameManager. An AI estimate: the path and the attacks of opportunity are not counted. Pure.
    /// </summary>
    internal static float AttackValueThisTurn(GameManager gm, CharacterController npc, List<CharacterController> allCombatants, out string why)
        => AttackValueThisTurn(gm, npc, allCombatants, out why, out _, out _);

    /// <summary>
    /// <see cref="AttackValueThisTurn(GameManager, CharacterController, List{CharacterController}, out string)"/>, with the
    /// foe of the best value and whether that value is a partial charge (the dragon turn makes that charge, AI-102).
    /// </summary>
    internal static float AttackValueThisTurn(GameManager gm, CharacterController npc, List<CharacterController> allCombatants,
        out string why, out CharacterController bestFoe, out bool partialCharge)
    {
        why = "nothing in reach";
        bestFoe = null;
        partialCharge = false;
        if (gm == null || npc == null || npc.Stats == null || allCombatants == null || !AiLegal.CanAttackNow(npc, gm))
            return 0f;
        bool fullRound = npc.Actions != null && npc.Actions.HasFullRoundAction;
        bool singleAction = npc.Actions != null && npc.Actions.SingleActionOnly;
        bool canMove = !singleAction && AiLegal.CanMoveNow(npc, gm) && !npc.Stats.MovementBlockedByCondition;
        int moveReach = canMove ? gm.GetCurrentMoveRangeSquares(npc) + Mathf.Max(1, npc.GetCurrentNaturalReachSquares()) : 0;
        float best = 0f;
        // A single-action creature values a partial charge only when it threatens no foe it may attack (AI-102 review).
        bool threatensFoe = false;
        if (singleAction)
        {
            for (int i = 0; i < allCombatants.Count && !threatensFoe; i++)
            {
                CharacterController foe = allCombatants[i];
                threatensFoe = foe != null && foe != npc && foe.Stats != null && !foe.IsDead && gm.IsEnemyTeamForAI(npc, foe)
                    && AiAttackGuard.Passes(npc, foe, allowThrow: false);
            }
        }
        for (int i = 0; i < allCombatants.Count; i++)
        {
            CharacterController foe = allCombatants[i];
            if (foe == null || foe == npc || foe.Stats == null || foe.IsDead || !gm.IsEnemyTeamForAI(npc, foe))
                continue;
            int ac = DND35.AI.Valuation.TargetNumbers.ArmorClassOf(npc, foe);
            float v;
            string how;
            bool charge = false;
            if (AiAttackGuard.Passes(npc, foe, allowThrow: false))
            {
                v = fullRound
                    ? DND35.AI.Valuation.AttackValue.ExpectedRoundDamage(npc, ac, foe, npc)
                    : DND35.AI.Valuation.AttackValue.ExpectedSingleAttackDamage(npc, ac, foe, npc);
                how = fullRound ? "full attack" : "one attack";
            }
            else if (canMove && KnownPlace.Distance(npc, foe, chebyshev: false) <= moveReach)
            {
                v = DND35.AI.Valuation.AttackValue.ExpectedSingleAttackDamage(npc, ac, foe, npc);
                how = "move and attack";
            }
            else if (singleAction && !threatensFoe && KnownPlace.IsSeen(npc, foe) && gm.CanChargeTarget(npc, foe, logFailures: false))
            {
                v = DND35.AI.Valuation.AttackValue.ExpectedSingleAttackDamage(npc, ac - 2, foe, npc);
                how = "partial charge";
                charge = true;
            }
            else
            {
                continue;
            }
            if (v > best)
            {
                best = v;
                why = how + " on " + foe.Stats.CharacterName;
                bestFoe = foe;
                partialCharge = charge;
            }
        }
        return best;
    }

    /// <summary>
    /// The AI's choice to keep its concentration spell going this turn (AIProfile.ShouldMaintainConcentration), and the
    /// shared executor when it does (GameManager.TryMaintainConcentrationForAI). True when the standard action was spent.
    /// </summary>
    /// <param name="grappling">The caster is grappling: its other standard action is a grapple attack, not a spell or a
    /// weapon attack (the grapple turn's own choices, RunGrappleTurnForAI).</param>
    private bool TryMaintainConcentrationTurn(CharacterController npc, CharacterController target, bool grappling = false)
    {
        if (npc == null || _gameManager == null || !ConcentrationRules.CanMaintain(npc, out _))
            return false;
        List<CharacterController> all = KnowledgeService.KnownTo(npc);
        int otherSpellLevel = -1;
        bool canAttackNow = true;
        if (!grappling)
        {
            SpellData otherSpell = SelectSpell(npc, target);
            otherSpellLevel = otherSpell != null ? DND35.AI.Valuation.SpellValue.CastingLevel(npc, otherSpell) : -1; // R5; a spell-like candidate's MM p.315 level (batch 16 step 16)
            canAttackNow = false;
            for (int i = 0; i < all.Count && !canAttackNow; i++)
            {
                CharacterController foe = all[i];
                canAttackNow = foe != null && foe != npc && foe.Stats != null && !foe.IsDead && _gameManager.IsEnemyTeamForAI(npc, foe)
                    && AiAttackGuard.Passes(npc, foe, allowThrow: false); // the attack guard the attack branches ask (D1): reach, range, ammunition
            }
        }
        bool holdsSummon = _gameManager.HasConcentrationSummonForAI(npc);
        AIProfile profile = GetProfile(npc);
        bool maintain = profile != null
            ? profile.ShouldMaintainConcentration(npc, all, otherSpellLevel, canAttackNow, holdsSummon)
            : AIProfile.DefaultShouldMaintainConcentration(npc, all, otherSpellLevel, canAttackNow, holdsSummon);
        Debug.Log($"[AI][Concentration] {npc.Stats.CharacterName} on {npc.Concentration.ConcentrationSpellName}: otherSpellLevel={otherSpellLevel} attackNow={canAttackNow} summon={holdsSummon} grappling={grappling} -> {(maintain ? "maintain" : "let it lapse")}");
        // Through the catalog's maintain-concentration entry (batch 13 step 6).
        return maintain && _gameManager.RunAIActionNow(ActionContext.For(ActionIds.MaintainConcentration, npc, ActorSource.AI)).Performed;
    }

    /// <summary>
    /// Executes a full dragon tactical turn (the Dragon profile: dragons and the hell hound): it weighs its best spell, its
    /// breath (every mode, BreathValue.ThisTurn at the profile's thresholds) and its melee in expected hit points
    /// (<see cref="ChooseBreathOption"/>, traced as a DragonChoice row), then casts, moves to its breath position and
    /// breathes the chosen mode, or closes and attacks.
    /// </summary>
    private IEnumerator ExecuteDragonTurn(CharacterController npc, CharacterController target, DragonAIProfile dragonProfile)
    {
        if (npc == null || target == null || target.Stats == null || target.Stats.IsDead)
            yield break;

        if (CombatEnded()) yield break; // victory or defeat already declared (CORE-011)
        if (!npc.CanTakeTurnActions())
        {
            Debug.Log($"🔥 [AI][Dragon] {npc.Stats.CharacterName} cannot act (HP={npc.Stats.CurrentHP}) — turn ended");
            yield break;
        }

        List<CharacterController> allCombatants = KnowledgeService.KnownTo(npc);

        // ── The comparison (batch 15 step 14, AI-037 narrowed; every breath mode since batch 16 step 11, AI-008) ──
        // The dragon weighs its best spell, its breath and its melee in expected hit points, AttackValue's unit (AI choice,
        // design choice C8): the breath's value over the foes its best aim reaches, mode by mode (BreathValue.ThisTurn at the
        // profile's thresholds: from the position FindBestPosition picks, a move included, or, when it cannot move and still
        // breathe, at the best aim from where it stands, AI-102; damage and DC2's effect weights; the mode worth the most),
        // the melee's (a full attack on a foe in reach, else one attack on a foe one move reaches, or a partial charge for a
        // creature limited to a single action; AttackValueThisTurn) and the best castable spell's score
        // (ScoreCastableSpells: expected hit points since batch 15 step 12). It casts only a spell that scores above both
        // others (TryExecuteSpellcastAction's floor), breathes when the breath is worth at least the melee, and otherwise
        // closes and attacks. The breath entry's start gate (ready, an actor free to act, and a standard action to spend:
        // MM p.69, p.315; batch 13 step 18, D11, AI-040) decides whether the breath is an option at all.
        // The same gate as every other routine's breath (TryBreathOptionTurn; batch 16 step 11 review): the catalog entry's
        // start gate and the turn's compulsion filter (AiLegal.CanUse), so a breath the dragon may not take is never weighed.
        bool breathOpen = npc.HasBreathWeapon && npc.IsBreathWeaponReady && AiLegal.CanUse(npc, ActionIds.BreathWeapon, _gameManager);
        BreathThresholds breathLimits = dragonProfile.BreathThresholds;
        BreathPlan? breathPlan = null;
        float breathValue = 0f;
        string modeWhy = null;
        if (breathOpen)
            breathValue = BreathValue.ThisTurn(_gameManager, npc, breathLimits, allCombatants, out breathPlan, out modeWhy);
        float meleeValue = AttackValueThisTurn(_gameManager, npc, allCombatants, out string meleeWhy,
            out CharacterController meleeFoe, out bool meleeIsPartialCharge);
        float spellValue = 0f;
        string spellName = "none";
        if (AiSpellLikeCandidates.CanCastAnything(npc) && !dragonProfile.IsTooCloseForCasting(npc, allCombatants, _gameManager))
        {
            List<AiScoredSpell> scoredSpells = ScoreCastableSpells(npc, target, null, float.NegativeInfinity);
            if (scoredSpells.Count > 0)
            {
                spellValue = scoredSpells[0].Score;
                spellName = scoredSpells[0].Spell.Name;
            }
        }
        BreathOption dragonChoice = ChooseBreathOption(spellValue, breathValue, meleeValue);
        string dragonWhy = $"spell {FormatValue(spellValue)} ({spellName}) breath {FormatValue(breathValue)}"
            + (breathPlan.HasValue ? $" ({breathPlan.Value.EnemyHits} foes{BreathModeNote(npc, breathPlan.Value.Mode)})" : breathOpen ? " (no aim)" : " (not ready)")
            + $" melee {FormatValue(meleeValue)} ({meleeWhy})";
        if (AiDecisionTrace.HasOpenTurn(npc))
        {
            AiDecisionTrace.Record(npc, "DragonChoice", dragonChoice.ToString(), dragonChoice.ToString(), 0f, dragonWhy);
            if (breathOpen && npc.BreathModeCount > 1)
                AiDecisionTrace.Record(npc, "BreathMode", breathPlan.HasValue ? "mode " + breathPlan.Value.Mode : "none",
                    breathPlan.HasValue ? "mode " + breathPlan.Value.Mode : "none", breathValue, modeWhy);
        }
        Debug.Log($"[AI][Dragon] {npc.Stats.CharacterName} weighs {dragonWhy}: {dragonChoice}");

        if (dragonChoice == BreathOption.Spell)
        {
            if (TryExecuteSpellcastAction(npc, target, null, Mathf.Max(breathValue, meleeValue)))
            {
                if (_gameManager.ReadiedCastDeferred) yield return _gameManager.WaitForDeferredReadiedCast(); // a cast waiting for a readied-action answer (combat basics step 17)
                Debug.Log($"[AI][Dragon] {npc.Stats.CharacterName} cast a spell worth more than its breath and its melee.");
                yield return CombatPacing.Wait(0.8f);
                // The move action after the cast (batch 14 step 11, AI-077); a quickened cast keeps the routine going.
                if (!KeepsRoutineAfterAbility(npc))
                {
                    yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, target, CombatStyle.Melee));
                    yield break;
                }
            }
        }

        // ── Priority 5: Tactical Breath Weapon Positioning ──
        // When breath weapon is available and worth at least the melee, move to the spot that maximizes enemy hits (the
        // plan weighed above), then fire the plan's mode. A breath worth more than 0 always has a plan (BreathValue.ThisTurn).
        if (breathOpen && breathValue > 0f && breathValue >= meleeValue && breathPlan.HasValue
            && AiLegal.CanUse(npc, ActionIds.BreathWeapon, _gameManager))
        {
            Debug.Log($"🐉 [AI][Dragon] {npc.Stats.CharacterName} — breath weapon READY, initiating tactical positioning...");

            BreathPlan bp = breathPlan.Value;

            // ── Step 1: Move to optimal position if needed ──
            // Only when the standard action is left after the move: a creature limited to a single action (disabled,
            // staggered, slowed; ActionEconomy.SingleActionOnly) would spend its turn on the move and could not
            // breathe (batch 13 step 18 review), so it weighs the breath from where it stands: the plan weighed above is
            // then already the stand-still one (BreathValue.ModeThisTurn, AI-102).
            if (bp.RequiresMove && CanMoveBeforeBreath(_gameManager, npc))
            {
                Debug.Log($"🐉 [AI][DragonBreath] {npc.Stats.CharacterName} moving from {npc.GridPosition} → {bp.Position} " +
                          $"for breath weapon ({bp.EnemyHits} targets)");

                var breathMove = new MoveAttempt();
                yield return _gameManager.StartCoroutine(
                    _gameManager.MoveCharacterAlongComputedPathForAI(MoveRequest.ForAI(npc, bp.Position, _gameManager.GetPlayerMoveSecondsPerStepForAI(), MoveSpend.MoveAction, breathMove)));

                if (CombatEnded()) yield break; // victory or defeat already declared (CORE-011)
                if (!npc.CanTakeTurnActions())
                {
                    Debug.Log($"🔥 [AI][Dragon] {npc.Stats.CharacterName} killed during breath positioning move — turn ended");
                    yield break;
                }
                if (breathMove.Refused)
                {
                    // Refused before the first step (no path, or the shared legality): nothing spent (D3); the breath
                    // is weighed again from where it stands, as with no move action.
                    Debug.Log($"🐉 [AI][DragonBreath] {npc.Stats.CharacterName} cannot reach the breath position ({breathMove.Reason}) — using current position");
                }
                else
                {
                    // The executor spent the move action before the first step.
                    _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("🐉",
                        $"{npc.Stats.CharacterName} maneuvers into optimal breath weapon position!"));
                    yield return CombatPacing.Wait(0.4f);
                }
            }
            // A plan needing a move it cannot make before breathing never gets here: BreathValue.ModeThisTurn has already
            // replaced it with the stand-still plan (AI-102).

            // ── Step 2: Fire breath weapon ──
            // Re-evaluate from actual current position (may have moved or stayed). When the plan was to stay, this is the
            // stand-still search (BreathValue.FindBestStandStill) that valued it, so the aim weighed is the aim fired
            // (AI-102); after a refused move it is the best aim from where it stands. The mode is the plan's.
            BreathPlan? fire = BreathValue.FindBestStandStill(npc, bp.Mode, breathLimits, allCombatants, _gameManager);
            // Asked again after the move (an attack of opportunity can leave it disabled, PHB p.145): the pick stays inside
            // the legal set (AI-080); otherwise the turn goes on to the melee priorities, as after a refused breath.
            if (fire.HasValue && fire.Value.AimTarget != null && !AiLegal.CanUse(npc, ActionIds.BreathWeapon, _gameManager))
            {
                Debug.Log($"🐉 [AI][DragonBreath] {npc.Stats.CharacterName} may no longer breathe after its move — proceeding to melee");
                fire = null;
            }
            if (fire.HasValue && fire.Value.AimTarget != null)
            {
                Debug.Log($"🐉 [AI][Dragon] {npc.Stats.CharacterName} FIRES breath weapon (mode {bp.Mode}) from {npc.GridPosition} " +
                          $"aimed at {fire.Value.AimTarget.Stats.CharacterName} " +
                          $"(hits {fire.Value.EnemyHits} enemies)!");

                var breathOutcome = new ActionOutcome();
                yield return _gameManager.StartCoroutine(
                    _gameManager.NPCExecuteBreathWeaponForAI(npc, fire.Value.AimTarget, breathOutcome, bp.Mode, fire.Value.Aim));
                if (CombatEnded()) yield break; // the breath ran the combat-end check
                // A refused breath spends nothing: the turn goes on to the melee priorities (batch 13 step 18 review).
                bool breathed = breathOutcome.Performed;
                if (!breathed)
                    Debug.Log($"🐉 [AI][DragonBreath] {npc.Stats.CharacterName}'s breath was refused ({breathOutcome.Refusal.Reason}) — proceeding to melee");

                // After breath weapon, dragon may still have move action for repositioning
                if (breathed && npc.CanTakeTurnActions() && npc.Actions.HasMoveAction)
                {
                    CharacterController closestEnemy = SelectBestTarget(npc, allCombatants);
                    if (closestEnemy != null)
                    {
                        int dist = KnownPlace.AnchorDistance(npc, closestEnemy);
                        if (dist <= 1)
                        {
                            SquareCell retreatCell = EvaluateMovementOptions(npc, KnownPlace.SquareOf(npc, closestEnemy), retreat: true, profile: dragonProfile);
                            if (!IsNoMove(npc, retreatCell))
                            {
                                var repositionMove = new MoveAttempt();
                                yield return _gameManager.StartCoroutine(
                                    _gameManager.MoveCharacterAlongComputedPathForAI(MoveRequest.ForAI(npc, retreatCell.Coords, _gameManager.GetPlayerMoveSecondsPerStepForAI(), MoveSpend.MoveAction, repositionMove)));
                                if (CombatEnded()) yield break; // victory or defeat already declared (CORE-011)
                                if (!npc.CanTakeTurnActions() || repositionMove.Refused)
                                    yield break; // dropped while moving (CMB-073), or refused before the first step: nothing spent (D3)
                                // The executor spent the move action before the first step.
                                _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("🐉",
                                    $"{npc.Stats.CharacterName} repositions after breath weapon."));
                                yield return CombatPacing.Wait(0.3f);
                            }
                        }
                    }
                }

                if (breathed)
                    yield break;
            }
            else
            {
                Debug.Log($"🐉 [AI][DragonBreath] {npc.Stats.CharacterName} — breath evaluation failed after move " +
                          $"(mode {bp.Mode}, no aim from {npc.GridPosition})");
                // Fall through to melee — the move was already used for positioning
            }

            Debug.Log($"🐉 [AI][Dragon] {npc.Stats.CharacterName} — breath weapon available but no viable targets. Proceeding to melee.");
        }

        // ── Priority 3 & 4 & 6: Movement + melee attack ──
        // A creature limited to a single action whose melee was valued as a partial charge (AttackValueThisTurn; PHB
        // p.154) makes that charge: a plain move would spend its only action and leave no attack (AI-102). The charge
        // core checks it again (CanCharge) and refuses it at no cost.
        if (meleeIsPartialCharge && meleeFoe != null && !meleeFoe.IsDead && npc.Actions != null && npc.Actions.SingleActionOnly
            && KnownPlace.IsSeen(npc, meleeFoe) && _gameManager.CanChargeTarget(npc, meleeFoe, logFailures: false))
        {
            yield return _gameManager.StartCoroutine(_gameManager.NPCExecuteChargeForAI(npc, meleeFoe, false));
            yield break;
        }
        // One whose melee was valued as one attack on a foe it threatens attacks that foe from where it stands: a charge at
        // or a move toward the turn's other target would spend its only action elsewhere (AI-102 review).
        if (!meleeIsPartialCharge && meleeFoe != null && !meleeFoe.IsDead && npc.Actions != null && npc.Actions.SingleActionOnly
            && AiAttackGuard.Passes(npc, meleeFoe, allowThrow: false))
        {
            yield return _gameManager.StartCoroutine(PerformMeleeAttackActionWithManeuvers(npc, meleeFoe, dragonProfile));
            yield break;
        }

        // Check for charge opportunity first
        AIActionType action = SelectBestAction(npc, target, preferAggression: true);
        if (action == AIActionType.Charge)
        {
            yield return _gameManager.StartCoroutine(_gameManager.NPCExecuteChargeForAI(npc, target, ShouldNPCChargeBullRush(npc, target)));
            yield break;
        }

        // Move toward target if not in range (priority 3: movement evaluator respects AoO avoidance).
        // Needs the move action (AI-034): a breath-positioning move already spent it.
        if (!SquareAttackRules.InWeaponRange(npc, target) && AiLegal.CanMoveNow(npc, _gameManager))
        {
            SquareCell bestCell = EvaluateMovementOptions(npc, PlaceToGo(npc, target), retreat: false, target, dragonProfile);
            if (bestCell != null)
            {
                var advanceMove = new MoveAttempt();
                yield return _gameManager.StartCoroutine(
                    _gameManager.MoveCharacterAlongComputedPathForAI(MoveRequest.ForAI(npc, bestCell.Coords, _gameManager.GetPlayerMoveSecondsPerStepForAI(), MoveSpend.MoveAction, advanceMove)));

                if (CombatEnded()) yield break; // victory or defeat already declared (CORE-011)
                if (!npc.CanTakeTurnActions())
                {
                    Debug.Log($"🔥 [AI][Dragon] {npc.Stats.CharacterName} killed during movement — turn ended");
                    yield break;
                }

                if (!advanceMove.Refused) // a refused move spends nothing and the routine goes on (D3; the executor spent this one first)
                {
                    _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{npc.Stats.CharacterName} advances toward {target.Stats.CharacterName}!"));
                    yield return CombatPacing.Wait(0.5f);
                }
            }
        }

        if (CombatEnded()) yield break; // victory or defeat already declared (CORE-011)
        if (!npc.CanTakeTurnActions())
            yield break;

        // Re-evaluate target after movement (priority 4: profile ScoreTarget already weights healers/mages), among the
        // targets the attack guard allows (batch 13 step 5, D1).
        CharacterController attackTarget = SelectGuardPassingTarget(npc, allCombatants, allowThrow: false);
        target = attackTarget ?? SelectBestTarget(npc, allCombatants);
        if (target == null)
            yield break;

        // ── Priority 6: Full melee attack ──
        if (attackTarget != null && !target.Stats.IsDead)
        {
            // Each melee attack step may be replaced by a maneuver (CMB-102).
            yield return _gameManager.StartCoroutine(PerformMeleeAttackActionWithManeuvers(npc, target, dragonProfile));
        }
        else
        {
            yield return _gameManager.StartCoroutine(TryAIWallInteraction(npc, target));
            // Its move action spent and no foe in reach: it moves again with the standard action left.
            yield return _gameManager.StartCoroutine(TrySecondApproach(npc, target));
        }
    }

    private IEnumerator ExecuteRangedKiterTurn(CharacterController npc)
    {
        // Death/disable check: NPC may have been killed by damage before this method runs
        if (npc == null || npc.Stats == null || !npc.CanTakeTurnActions())
        {
            if (npc != null && npc.Stats != null)
                Debug.Log($"🔥 [AI] {npc.Stats.CharacterName} cannot act (HP={npc.Stats.CurrentHP}) at start of ranged kiter turn — turn ended");
            yield break;
        }

        AIProfile profile = GetProfile(npc);
        List<CharacterController> allCombatants = KnowledgeService.KnownTo(npc);

        CharacterController closestPC = SelectBestTarget(npc, allCombatants);
        if (closestPC == null)
            yield break;

        LastKnownPositionTracker tracker = LastKnownPositionTracker.Ensure(npc);

        // A foe it does not see. A shooter that sees nobody (blinded, or in the dark) goes on with the routine, whose attack goes to a
        // square or in a random direction just the same (batch 17 step 8).
        if (!SightRules.Sees(npc, closestPC) && !SightRules.IsBlindOrInTheDark(npc))
        {
            // A ray needs no sight of its target (PHB p.175; batch 17 step 9): it goes to the square where the caster believes the foe to be,
            // and comes before the weapon, as the casts below do; the move toward the square follows either way. The spells that need sight are not tried.
            if (TryExecuteSpellcastAction(npc, closestPC, SpellAimRules.IsRay))
            {
                if (_gameManager.ReadiedCastDeferred) yield return _gameManager.WaitForDeferredReadiedCast();
                yield return CombatPacing.Wait(0.8f);
                if (CombatEnded() || !npc.CanTakeTurnActions())
                    yield break;
                // The ray felled the foe, or was the miss that made the caster give its square up (batch 17 step 9): another target, or a
                // search as with none. Never a move toward where the foe really is (DR11).
                if (closestPC == null || closestPC.Stats == null || closestPC.Stats.IsDead || !SightRules.Sees(npc, closestPC) && !tracker.HasLastKnownPosition(closestPC))
                {
                    closestPC = SelectBestTarget(npc, KnowledgeService.KnownTo(npc));
                    if (closestPC == null)
                        yield return _gameManager.StartCoroutine(ExecuteSearchTurnWhenNoTargets(npc));
                    else if (SightRules.Sees(npc, closestPC))
                        yield return _gameManager.StartCoroutine(KeepsRoutineAfterAbility(npc) ? ExecuteRangedKiterTurn(npc) : UseMoveAfterStandardAction(npc, closestPC, CombatStyle.Ranged));
                    // Another foe it remembers: on with it below, where it believes it to be.
                    if (closestPC == null || SightRules.Sees(npc, closestPC))
                        yield break;
                }
            }

            // What it knows of the square it learned from its turn-start checks, a blow or an earlier sight (NoticeRules,
            // SightRecorder; DMG p.295, AI-007): it rolls nothing here.
            // The blind attack is declared only when the attack guard allows it (D1: reach, range, ammunition); otherwise the
            // routine searches by moving, below.
            Vector2Int? lastKnown = tracker.GetLastKnownPosition(closestPC);
            // And only with an attack left to declare (AiLegal.CanAttackNow; batch 14 step 10, AI-080).
            bool blindAttackAllowed = AiLegal.CanAttackNow(npc, _gameManager) && AiAttackGuard.Passes(npc, closestPC);
            if (blindAttackAllowed && tracker.IsPinpointedThisRound(closestPC))
                _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{npc.Stats.CharacterName} cannot see {closestPC.Stats.CharacterName} and attacks the square it has pinpointed."));
            else if (blindAttackAllowed && lastKnown.HasValue)
                _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Failure("", $"{npc.Stats.CharacterName} cannot see {closestPC.Stats.CharacterName} clearly and fires at the last known position."));

            if (blindAttackAllowed && (tracker.IsPinpointedThisRound(closestPC) || lastKnown.HasValue))
            {
                yield return _gameManager.StartCoroutine(_gameManager.NPCPerformAttackForAI(npc, closestPC));
                yield return CombatPacing.Wait(0.45f);
                yield break;
            }

            if (npc.Actions.HasMoveAction && MovementService.CanStartMovement(npc, MoveKind.Move).Ok)
            {
                SquareCell blindSearchCell = EvaluateMovementOptions(npc, PlaceToGo(npc, closestPC), retreat: false, closestPC, profile);
                // A search moves toward a known position: a climb or dive in its own square finds no one (batch 16 step 8 review).
                if (blindSearchCell != null && blindSearchCell.Coords != npc.GridPosition)
                {
                    var blindMove = new MoveAttempt();
                    yield return _gameManager.StartCoroutine(
                        _gameManager.MoveCharacterAlongComputedPathForAI(MoveRequest.ForAI(npc, blindSearchCell.Coords, _gameManager.GetPlayerMoveSecondsPerStepForAI(), MoveSpend.MoveAction, blindMove)));
                    if (CombatEnded()) yield break; // victory or defeat already declared (CORE-011)
                    if (!npc.CanTakeTurnActions() || blindMove.Refused)
                        yield break; // dropped while moving (CMB-073), or refused before the first step: nothing spent (D3)
                    // The executor spent the move action before the first step.
                    _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{npc.Stats.CharacterName} advances, trying to reacquire line of sight through concealment."));
                    yield return CombatPacing.Wait(0.4f);
                }
            }

            yield break;
        }

        // The move action after the cast (batch 14 step 11, AI-077: a Ranged or casting Role keeps its distance); a
        // quickened cast keeps the routine going (PHB p.98).
        if (TryExecuteSpellcastAction(npc, closestPC))
        {
            if (_gameManager.ReadiedCastDeferred) yield return _gameManager.WaitForDeferredReadiedCast(); // a cast waiting for a readied-action answer (combat basics step 17)
            yield return CombatPacing.Wait(0.8f);
            if (!KeepsRoutineAfterAbility(npc))
            {
                yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, closestPC, CombatStyle.Ranged));
                yield break;
            }
        }

        // A ready breath weapon weighed against the attacks (batch 16 step 11, AI-033, TryBreathOptionTurn); the move
        // action follows the breath.
        var breathTurn = new BreathTurnOutcome();
        yield return _gameManager.StartCoroutine(TryBreathOptionTurn(npc, closestPC, CombatStyle.Ranged, breathTurn));
        if (breathTurn.TurnDone || CombatEnded() || !npc.CanTakeTurnActions())
            yield break;
        if (breathTurn.UsedAbility && !npc.Actions.HasStandardAction)
            yield break;

        // Shot on the Run (combat basics step 18, CMB-023, D3; PHB p.100): a move, one shot and a move on, when its worth in
        // expected hit points beats the full attack or the move and shot by the margin (AiMoveAttackMoveChoice).
        if (FeatManager.HasShotOnTheRun(npc.Stats))
        {
            AiMoveAttackMoveChoice.Choice shot = AiMoveAttackMoveChoice.Choose(_gameManager, npc, MoveAttackMoveKind.ShotOnTheRun);
            if (shot != null)
            {
                var shotOutcome = new ActionOutcome();
                yield return _gameManager.StartCoroutine(AiMoveAttackMoveChoice.Run(_gameManager, npc, shot, shotOutcome));
                if (CombatEnded() || !npc.CanTakeTurnActions() || SplitMoveEndsTurn(npc, shotOutcome))
                    yield break;
            }
        }

        // A ranged weapon that cannot shoot (no ammunition, a crossbow it cannot reload in time; the attack guard, D1) fires
        // nothing that could provoke, so no tactical step for it (AI-039, AI-073).
        bool avoidAoORisk = npc.IsEquippedWeaponRanged() && AiAttackGuard.CheckWeapon(npc, null).Ok;
        bool riskIsTooHigh = false;
        bool tookTacticalStep = false;

        if (avoidAoORisk)
        {
            RangedAoORiskAssessment riskAssessment = AssessRangedAoORisk(npc, closestPC, profile, allCombatants);
            riskIsTooHigh = riskAssessment.IsThreatened && riskAssessment.ExpectedDamage > riskAssessment.RiskTolerance;

            if (riskAssessment.IsThreatened)
            {
                if (riskIsTooHigh && TryTakeTacticalFiveFootStep(npc, closestPC, profile, allCombatants, out Vector2Int stepDestination))
                {
                    tookTacticalStep = true;
                    riskIsTooHigh = false;
                    _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Damage("", $"{npc.Stats.CharacterName} takes a tactical 5-foot step to avoid incoming attacks before firing."));
                    Debug.Log($"[AI][RangedAoO] {npc.Stats.CharacterName} 5-foot steps to {stepDestination} (expected={riskAssessment.ExpectedDamage:F1}, tolerance={riskAssessment.RiskTolerance:F1})");
                    yield return CombatPacing.Wait(0.35f);
                }
                else
                {
                    string riskLabel = riskIsTooHigh ? "high" : "acceptable";
                    Debug.Log($"[AI][RangedAoO] {npc.Stats.CharacterName} threat risk is {riskLabel} (expected={riskAssessment.ExpectedDamage:F1}, tolerance={riskAssessment.RiskTolerance:F1}, threats={riskAssessment.ThreatCount})");
                }
            }
        }

        int distToClosestPC = KnownPlace.AnchorDistance(npc, closestPC);
        // No movement after a 5-foot step (PHB p.144): the shared legality refuses it (MovementService.CanStartMovement).
        bool canMoveNow = npc.Actions.HasMoveAction && MovementService.CanStartMovement(npc, MoveKind.Move).Ok;
        // The keep-away distance (2 squares), widened by the traits' range adjust (batch 14 step 6, C3: Cowardly +2); the
        // Ranged-or-casting-only adjust applies only when the creature's Role is one (a melee Role reaches the kiter too).
        int keepAway = DND35.AI.Personality.AiBlend.KeepAwayDistance(npc, DND35.AI.Personality.AiBlend.LegacyKeepAwaySquares,
            DND35.AI.Personality.AiBlend.IsRangedOrCastingRole(profile));
        bool shouldRetreatForDistance = distToClosestPC <= keepAway && canMoveNow && !tookTacticalStep;
        bool shouldRetreatForRisk = avoidAoORisk && riskIsTooHigh && canMoveNow && !tookTacticalStep;
        // AI-039 (batch 13 step 5): a kiter backs off only when it can still fight from range: a ranged attack the guard
        // allows on some enemy (a bow with arrows, a thrown weapon), or a castable spell with range beyond touch. Without
        // either it stays and fights with what it has (the attack phase below, or its profile's alternatives).
        if ((shouldRetreatForDistance || shouldRetreatForRisk) && !CanFightFromRange(npc, closestPC, allCombatants))
        {
            Debug.Log($"[AI][Kiter] {npc.Stats.CharacterName} does not retreat: no ranged attack or ranged spell it can use (AI-039)");
            shouldRetreatForDistance = false;
            shouldRetreatForRisk = false;
        }

        if (shouldRetreatForDistance || shouldRetreatForRisk)
        {
            SquareCell retreatCell = EvaluateMovementOptions(npc, KnownPlace.SquareOf(npc, closestPC), retreat: true, profile: profile);
            if (retreatCell != null)
            {
                var retreatMove = new MoveAttempt();
                yield return _gameManager.StartCoroutine(
                    _gameManager.MoveCharacterAlongComputedPathForAI(MoveRequest.ForAI(npc, retreatCell.Coords, _gameManager.GetPlayerMoveSecondsPerStepForAI(), MoveSpend.MoveAction, retreatMove)));

                // ── Death/disable check after retreat movement ──
                if (CombatEnded()) yield break; // victory or defeat already declared (CORE-011)
                if (!npc.CanTakeTurnActions())
                {
                    Debug.Log($"🔥 [AI] {npc.Stats.CharacterName} dropped during retreat movement (HP={npc.Stats.CurrentHP}) — turn ended");
                    yield break;
                }

                if (!retreatMove.Refused) // a refused move spends nothing and the routine goes on (D3; the executor spent this one first)
                {
                    if (shouldRetreatForRisk)
                        _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{npc.Stats.CharacterName} repositions to avoid provoking attacks of opportunity."));
                    else
                        _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{npc.Stats.CharacterName} retreats to maintain distance!"));

                    yield return CombatPacing.Wait(0.5f);
                }
            }
        }

        // ── Death/disable re-check before attack phase ──
        if (CombatEnded()) yield break; // victory or defeat already declared (CORE-011)
        if (!npc.CanTakeTurnActions())
        {
            Debug.Log($"🔥 [AI] {npc.Stats.CharacterName} cannot act before ranged attack phase (HP={npc.Stats.CurrentHP}) — turn ended");
            yield break;
        }

        List<CharacterController> attackPool = KnowledgeService.KnownTo(npc);
        CharacterController rangedTarget = SelectBestTarget(npc, attackPool);
        if (rangedTarget == null)
            yield break;

        // After the move above, the move action is used only when it is still left (the routine's move was refused or
        // not wanted), and a quickened cast keeps the routine going (batch 14 step 11, AI-077).
        if (TryExecuteSpellcastAction(npc, rangedTarget))
        {
            if (_gameManager.ReadiedCastDeferred) yield return _gameManager.WaitForDeferredReadiedCast(); // a cast waiting for a readied-action answer (combat basics step 17)
            yield return CombatPacing.Wait(0.8f);
            if (!KeepsRoutineAfterAbility(npc))
            {
                yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, rangedTarget, CombatStyle.Ranged));
                yield break;
            }
        }

        // The weapon attack goes only to a target the attack guard allows (batch 13 step 5, D1; AI-075): the reach or range
        // of the weapon in hand, its ammunition and load. A spell's range no longer widens the weapon's (the AI-075 cause:
        // GetBestAvailableSpellRangeInSquares let a staff "reach" the spell's range, and the attack then stopped with
        // "target is out of reach" while a foe stood next to the caster).
        CharacterController attackTarget = SelectGuardPassingTarget(npc, attackPool);
        if (attackTarget != null)
        {
            // Manyshot (combat basics step 19, CMB-022, D3; PHB p.97): two or more arrows on one roll at a foe within 30 ft.,
            // when their worth beats the full attack or one shot by the margin (AiFeatAttackChoice).
            AiFeatAttackChoice.Choice manyshot = AiFeatAttackChoice.ChooseManyshot(_gameManager, npc, attackTarget);
            if (manyshot != null)
            {
                var manyshotOutcome = new ActionOutcome();
                yield return _gameManager.StartCoroutine(AiFeatAttackChoice.Run(_gameManager, npc, manyshot, manyshotOutcome));
                if (manyshotOutcome.Performed || CombatEnded() || !npc.CanTakeTurnActions())
                    yield break;
            }

            // The one maneuver try in place of the whole attack (batch 14 step 9: the scorer decides it against the attack).
            bool usedSpecial = TryExecuteChosenManeuver(npc, attackTarget, profile, wholeAttack: true);
            if (!usedSpecial)
                yield return _gameManager.StartCoroutine(_gameManager.NPCPerformAttackForAI(npc, attackTarget));
            else
            {
                // A failed trip may be waiting on a controllable defender's counter-trip choice (CMB-079).
                while (_gameManager.IsAwaitingCounterTripChoice)
                    yield return null;
                yield return CombatPacing.Wait(0.8f);
            }
            yield break;
        }

        // No target in reach or range: the profile's alternatives (C1) through the catalog: another target, the preferred
        // range or an approach (then the attack with the standard action left, AI-045), or total defense.
        yield return _gameManager.StartCoroutine(RunOutOfReachAlternatives(npc, rangedTarget, CombatStyle.Ranged, allowThrow: true));
        yield return CombatPacing.Wait(0.3f);
    }

    /// <summary>
    /// AI-039: whether a kiter can still fight from range after backing off: a ranged attack the attack guard allows on
    /// some enemy (AiAttackGuard.HasRangedAttackOnAnyEnemy: a bow with arrows, a loaded or reloadable crossbow, a thrown
    /// weapon), or a castable spell whose range is beyond touch (the AI's spell pick for <paramref name="target"/>).
    /// </summary>
    internal bool CanFightFromRange(CharacterController npc, CharacterController target, List<CharacterController> allCombatants)
    {
        if (AiAttackGuard.HasRangedAttackOnAnyEnemy(npc, allCombatants))
            return true;
        return HasCastableRangedSpell(npc, target);
    }

    /// <summary>
    /// Whether <paramref name="npc"/> has any ranged means at all, wherever its foes stand: a ranged weapon in hand that can
    /// shoot (ammunition, a loaded or reloadable crossbow: AiAttackGuard.CheckWeapon), a throwable melee weapon (PHB
    /// p.113), or a castable spell with range beyond touch. AiOutOfReach asks it before a move to the preferred range: a
    /// creature with no ranged means does not back off or walk to a range it cannot use (AI-039, AI-073).
    /// </summary>
    internal bool HasRangedMeans(CharacterController npc, CharacterController target)
    {
        if (npc == null || npc.Stats == null)
            return false;
        if (AIProfile.HasUsableRangedWeapon(npc))
            return true;
        return HasCastableRangedSpell(npc, target);
    }

    private bool HasCastableRangedSpell(CharacterController npc, CharacterController target)
        => npc.Stats != null && AiSpellLikeCandidates.CanCastAnything(npc) && GetBestAvailableSpellRangeInSquares(npc, target) > 1;

    private struct RangedAoORiskAssessment
    {
        public bool IsThreatened;
        public int ThreatCount;
        public float ExpectedDamage;
        public float RiskTolerance;
    }

    private RangedAoORiskAssessment AssessRangedAoORisk(
        CharacterController npc,
        CharacterController target,
        AIProfile profile,
        List<CharacterController> allCombatants)
    {
        var assessment = new RangedAoORiskAssessment();
        if (npc == null || npc.Stats == null)
            return assessment;

        List<CharacterController> threateningEnemies = ThreatSystem.GetThreateningEnemies(npc.GridPosition, npc, KnowledgeService.SeenOf(npc, allCombatants));
        threateningEnemies.RemoveAll(enemy => !ThreatSystem.CanMakeAoOAgainst(enemy, npc));

        assessment.ThreatCount = threateningEnemies.Count;
        assessment.IsThreatened = assessment.ThreatCount > 0;

        if (!assessment.IsThreatened)
            return assessment;

        assessment.ExpectedDamage = ThreatSystem.CalculateExpectedAoODamageForRangedAttack(npc, threateningEnemies, alreadyFiltered: true);
        assessment.RiskTolerance = CalculateRangedRiskTolerance(npc, target, profile);
        return assessment;
    }

    private float CalculateRangedRiskTolerance(CharacterController npc, CharacterController target, AIProfile profile)
    {
        if (npc == null || npc.Stats == null)
            return 0f;

        float maxHP = Mathf.Max(1f, npc.Stats.TotalMaxHP);
        float hpPercent = Mathf.Clamp01((float)npc.Stats.CurrentHP / maxHP);

        float tolerancePercent;
        if (hpPercent > 0.75f)
            tolerancePercent = 0.25f;
        else if (hpPercent > 0.5f)
            tolerancePercent = 0.10f;
        else
            tolerancePercent = 0.05f;

        // The Role's multiplier, times 2 - rho for a creature with traits (batch 14 step 6, C7); the clamp stays. A creature
        // with neither a Role nor traits keeps the base tolerance.
        if (profile != null || npc.Personality != null)
        {
            float roleMultiplier = profile != null ? profile.GetRangedAoORiskToleranceMultiplier() : 1f;
            tolerancePercent *= Mathf.Clamp(DND35.AI.Personality.AiBlend.RiskToleranceFactor(npc, roleMultiplier), 0.25f, 2f);
        }

        // Accept slightly higher risk for kill opportunities/high-value enemy casters.
        if (target != null && target.Stats != null)
        {
            bool targetNearDefeat = TargetNumbers.HitPointFraction(npc, target) <= 0.25f;
            bool highValueTarget = TargetNumbers.KnownAs(npc, target, "Wizard") || TargetNumbers.KnownAs(npc, target, "Cleric");

            if (targetNearDefeat || highValueTarget)
                tolerancePercent += 0.05f;
        }

        return maxHP * Mathf.Clamp(tolerancePercent, 0.02f, 0.35f);
    }

    private bool TryTakeTacticalFiveFootStep(
        CharacterController npc,
        CharacterController target,
        AIProfile profile,
        List<CharacterController> allCombatants,
        out Vector2Int destination)
    {
        destination = npc != null ? npc.GridPosition : Vector2Int.zero;

        if (npc == null || target == null || _gameManager == null || _gameManager.Grid == null)
            return false;

        if (!_gameManager.CanTakeFiveFootStepForAI(npc))
            return false;

        // The Role's preferred range through AiRangeRules (batch 15 step 2, AI-038).
        int preferredRange = profile != null && profile.Movement != null
            ? Mathf.Max(1, AiRangeRules.ProfilePreferredRange(npc, profile))
            : 4;
        int maxRange = GetMaximumAttackRangeInSquares(npc);
        List<CharacterController> seen = KnowledgeService.SeenOf(npc, allCombatants);
        Sighting targetAt = KnownPlace.Of(npc, target);
        if (!targetAt.HasSquare)
            return false;

        Vector2Int bestCell = npc.GridPosition;
        float bestScore = float.NegativeInfinity;
        bool found = false;

        Vector2Int[] neighbors = SquareGridUtils.GetNeighbors(npc.GridPosition);
        for (int i = 0; i < neighbors.Length; i++)
        {
            Vector2Int candidate = neighbors[i];
            if (!_gameManager.CanTakeFiveFootStepToForAI(npc, candidate))
                continue;

            int distToTarget = SquareGridUtils.GetDistance(candidate, targetAt.Square);
            if (distToTarget > maxRange)
                continue;

            // The AoO test at the candidate square: cover is judged where the NPC would stand (combat basics step 10).
            List<CharacterController> threatsAfterStep = ThreatSystem.GetThreateningEnemies(candidate, npc, seen);
            int bottomFeet = npc.ElevationFeet;
            threatsAfterStep.RemoveAll(enemy => !ThreatSystem.CanMakeAoOAgainstAt(enemy, npc, candidate, bottomFeet, seen));

            float expectedAfterStep = ThreatSystem.CalculateExpectedAoODamageForRangedAttack(npc, threatsAfterStep, alreadyFiltered: true);
            float rangeScore = -Mathf.Abs(distToTarget - preferredRange);
            float threatScore = -expectedAfterStep * 3f;
            float totalScore = threatScore + rangeScore;

            if (threatsAfterStep.Count == 0)
                totalScore += 6f;

            if (totalScore > bestScore)
            {
                bestScore = totalScore;
                bestCell = candidate;
                found = true;
            }
        }

        if (!found)
            return false;

        if (_gameManager.TryTakeFiveFootStepForAI(npc, bestCell))
        {
            destination = bestCell;
            return true;
        }

        return false;
    }

    private IEnumerator ExecuteDefensiveMeleeTurn(CharacterController npc, CharacterController preferredTarget)
    {
        CharacterController weakerPC = SelectLowestHPEnemy(npc);
        CharacterController target = weakerPC != null ? weakerPC : preferredTarget;

        if (npc == null || target == null || target.Stats == null || target.Stats.IsDead)
            yield break;

        // Death/disable check: NPC may have been killed by damage before this method runs
        if (CombatEnded()) yield break; // victory or defeat already declared (CORE-011)
        if (!npc.CanTakeTurnActions())
        {
            Debug.Log($"🔥 [AI] {npc.Stats.CharacterName} cannot act (HP={npc.Stats.CurrentHP}) at start of defensive melee turn — turn ended");
            yield break;
        }

        AIProfile profile = GetProfile(npc);

        float hpPercent = npc.Stats.TotalMaxHP > 0 ? (float)npc.Stats.CurrentHP / npc.Stats.TotalMaxHP : 1f;
        // The withdraw it may take: a full-round withdraw, or a Restricted Withdraw (a standard action at speed) when it is
        // limited to a single action, never blinded or after a 5-foot step (PHB p.143-144; the shared legality, GRID-022).
        Legality withdrawLegality = hpPercent < 0.30f
            ? MovementService.CanStartMovement(npc, MovementService.WithdrawKindFor(npc))
            : Legality.Refused("not hurt enough");

        // A melee caster casts first, as in the aggressive melee turn (batch 13 step 8, AI-002; C4), but not when it is
        // badly hurt and may withdraw: the routine's withdraw (below 30% HP) comes first, and the cast is tried after a
        // withdraw that did not start.
        bool castFirstTried = false;
        if (!withdrawLegality.Ok)
        {
            castFirstTried = true;
            if (TryCastBeforeMelee(npc, target, profile))
            {
                if (_gameManager.ReadiedCastDeferred) yield return _gameManager.WaitForDeferredReadiedCast(); // a cast waiting for a readied-action answer (combat basics step 17)
                yield return CombatPacing.Wait(0.8f);
                // The move action after the cast (batch 14 step 11, AI-077); a quickened cast keeps the routine going.
                if (!KeepsRoutineAfterAbility(npc))
                {
                    yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, target, CombatStyle.Melee));
                    yield break;
                }
            }
        }

        // A ready breath weapon weighed against the melee (batch 16 step 11, AI-033, TryBreathOptionTurn), after the
        // cast-first step and, like it, after a withdraw that did not start when the creature is badly hurt.
        bool breathTried = false;
        if (!withdrawLegality.Ok)
        {
            breathTried = true;
            var breathTurn = new BreathTurnOutcome();
            yield return _gameManager.StartCoroutine(TryBreathOptionTurn(npc, target, CombatStyle.Melee, breathTurn));
            if (breathTurn.TurnDone || CombatEnded() || !npc.CanTakeTurnActions())
                yield break;
            if (breathTurn.UsedAbility && !npc.Actions.HasStandardAction)
                yield break;
        }

        AIActionType action = SelectBestAction(npc, target, preferAggression: false);
        if (action == AIActionType.Charge)
        {
            yield return _gameManager.StartCoroutine(_gameManager.NPCExecuteChargeForAI(npc, target, ShouldNPCChargeBullRush(npc, target)));
            yield break;
        }

        if (hpPercent < 0.30f && !withdrawLegality.Ok)
            Debug.Log($"[AI] {npc.Stats.CharacterName} withdraw refused: {withdrawLegality.Reason}");
        if (withdrawLegality.Ok)
        {
            SquareCell withdrawCell = EvaluateWithdrawRetreatDestination(npc, KnownPlace.SquareOf(npc, target));
            if (withdrawCell != null && withdrawCell.Coords != npc.GridPosition)
            {
                var withdrawAttempt = new MoveAttempt();
                yield return _gameManager.StartCoroutine(
                    _gameManager.ExecuteWithdrawMovementForAI(npc, withdrawCell.Coords, _gameManager.GetPlayerMoveSecondsPerStepForAI(), withdrawAttempt));

                // ── Death/disable check after withdraw movement ──
                if (CombatEnded()) yield break; // victory or defeat already declared (CORE-011)
                if (!npc.CanTakeTurnActions())
                {
                    Debug.Log($"🔥 [AI] {npc.Stats.CharacterName} dropped during withdraw (HP={npc.Stats.CurrentHP}) — turn ended");
                    yield break;
                }

                // A withdraw the executor refused (no path, or the shared legality) leaves the turn to the rest of the routine.
                if (withdrawAttempt.Started)
                {
                    _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{npc.Stats.CharacterName} withdraws from {target.Stats.CharacterName}."));
                    yield return CombatPacing.Wait(0.45f);
                    yield break;
                }
            }
        }

        // No withdraw was made: the cast-first step the withdraw test held back.
        if (!castFirstTried && TryCastBeforeMelee(npc, target, profile))
        {
            if (_gameManager.ReadiedCastDeferred) yield return _gameManager.WaitForDeferredReadiedCast(); // a cast waiting for a readied-action answer (combat basics step 17)
            yield return CombatPacing.Wait(0.8f);
            if (!KeepsRoutineAfterAbility(npc))
            {
                yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, target, CombatStyle.Melee));
                yield break;
            }
        }
        if (!breathTried)
        {
            var breathTurn = new BreathTurnOutcome();
            yield return _gameManager.StartCoroutine(TryBreathOptionTurn(npc, target, CombatStyle.Melee, breathTurn));
            if (breathTurn.TurnDone || CombatEnded() || !npc.CanTakeTurnActions())
                yield break;
            if (breathTurn.UsedAbility && !npc.Actions.HasStandardAction)
                yield break;
        }

        // A weapon set against a likely charge (combat basics step 17, D3; PHB p.116-121, p.160): ready instead of closing in.
        ReadiedAction setReady = AiReadyChoice.ChooseSetAgainstCharge(_gameManager, this, npc);
        if (setReady != null)
        {
            var readyOutcome = new ActionOutcome();
            yield return AiReadyChoice.Ready(_gameManager, npc, setReady, readyOutcome);
            if (readyOutcome.Performed)
            {
                yield return CombatPacing.Wait(0.5f);
                yield break;
            }
        }

        // Moving needs the move action (AI-034).
        bool triedApproach = false;
        if (!SquareAttackRules.InWeaponRange(npc, target) && AiLegal.CanMoveNow(npc, _gameManager) && !ApproachCannotReach(npc, target))
        {
            triedApproach = true;
            SquareCell bestCell = EvaluateMovementOptions(npc, PlaceToGo(npc, target), retreat: false, target, profile);
            if (bestCell != null)
            {
                var advanceMove = new MoveAttempt();
                yield return _gameManager.StartCoroutine(
                    _gameManager.MoveCharacterAlongComputedPathForAI(MoveRequest.ForAI(npc, bestCell.Coords, _gameManager.GetPlayerMoveSecondsPerStepForAI(), MoveSpend.MoveAction, advanceMove)));

                // ── Death/disable check after movement ──
                if (CombatEnded()) yield break; // victory or defeat already declared (CORE-011)
                if (!npc.CanTakeTurnActions())
                {
                    Debug.Log($"🔥 [AI] {npc.Stats.CharacterName} dropped during movement (HP={npc.Stats.CurrentHP}) — turn ended");
                    yield break;
                }

                if (!advanceMove.Refused) // a refused move spends nothing and the routine goes on (D3; the executor spent this one first)
                {
                    _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{npc.Stats.CharacterName} advances methodically toward {target.Stats.CharacterName}."));
                    yield return CombatPacing.Wait(0.5f);
                }
            }
        }

        // ── Death/disable re-check before attack phase ──
        if (CombatEnded()) yield break; // victory or defeat already declared (CORE-011)
        if (!npc.CanTakeTurnActions())
        {
            Debug.Log($"🔥 [AI] {npc.Stats.CharacterName} cannot act before attack phase (HP={npc.Stats.CurrentHP}) — turn ended");
            yield break;
        }

        // The attack target among the targets the attack guard allows (batch 13 step 5, D1).
        List<CharacterController> attackPool = KnowledgeService.KnownTo(npc);
        CharacterController attackTarget = SelectGuardPassingTarget(npc, attackPool, allowThrow: false);
        target = attackTarget ?? SelectBestTarget(npc, attackPool);
        if (target == null)
            yield break;

        if (attackTarget != null && !target.Stats.IsDead)
        {
            // Aid another or total defense where it beats the attack (batch 14 step 13, AI-063, C8), as in the aggressive turn.
            if (ChooseMeleeTurnOptionForAI(npc, target, profile, out ActionContext alternative) != MeleeTurnOption.Attack)
            {
                var alternativeOutcome = new ActionOutcome();
                yield return _gameManager.StartCoroutine(RunMeleeTurnAlternative(npc, target, alternative, alternativeOutcome));
                if (alternativeOutcome.Performed || CombatEnded() || !npc.CanTakeTurnActions())
                    yield break;
            }

            // Each melee attack step may be replaced by a maneuver (CMB-102).
            yield return _gameManager.StartCoroutine(PerformMeleeAttackActionWithManeuvers(npc, target, profile));
        }
        else
        {
            // ── AI: Wall of Ice interaction (defensive variant) ──
            yield return _gameManager.StartCoroutine(TryAIWallInteraction(npc, target));

            // A routine that did not try to close in: the profile's alternatives (C1). One that did and still reaches no
            // foe moves again with the standard action left, as in the aggressive turn.
            if (!triedApproach && !CombatEnded() && npc.CanTakeTurnActions())
                yield return _gameManager.StartCoroutine(RunOutOfReachAlternatives(npc, target, CombatStyle.Melee, allowThrow: false));
            else if (triedApproach)
                yield return _gameManager.StartCoroutine(TrySecondApproach(npc, target));
        }
    }

    private IEnumerator ExecuteSwarmTurn(CharacterController swarm, SwarmAI profile, bool indiscriminate)
    {
        if (_gameManager == null || swarm == null || swarm.Stats == null || profile == null)
            yield break;

        // An Insect Plague swarm stays where it was summoned and pursues no one (PHB p.244; batch 15 step 18, SPL-136): it
        // only deals its damage and distraction to the creatures in its square, as every swarm does at the end of its move.
        if (_gameManager.IsStationarySummon(swarm))
        {
            if (CombatEnded() || !swarm.CanTakeTurnActions())
                yield break;
            _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{swarm.Stats.CharacterName} stays where it was summoned and swarms over its square."));
            yield return CombatPacing.Wait(0.3f);
            yield return _gameManager.StartCoroutine(ApplySwarmDamageToOccupants(swarm));
            yield break;
        }

        List<CharacterController> candidates = BuildSwarmTargetCandidates(swarm, indiscriminate, out bool unnoticed);
        CharacterController target = profile.ResolveTarget(swarm, candidates);

        // Prey it has not noticed: it looks for it as every creature does, and goes on if it finds some.
        if (target == null && unnoticed)
        {
            yield return _gameManager.StartCoroutine(ExecuteSearchTurnWhenNoTargets(swarm));
            if (CombatEnded() || !swarm.CanTakeTurnActions())
                yield break;
            candidates = BuildSwarmTargetCandidates(swarm, indiscriminate, out _);
            target = profile.ResolveTarget(swarm, candidates);
        }

        if (target == null)
        {
            _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{swarm.Stats.CharacterName} finds no living creatures to swarm."));
            yield return CombatPacing.Wait(0.3f);
            yield return _gameManager.StartCoroutine(ApplySwarmDamageToOccupants(swarm));
            yield break;
        }

        _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{swarm.Stats.CharacterName} scans for nearest creature: {target.Stats.CharacterName}."));

        // Indiscriminate swarms (Summon Swarm) attack nearest creature regardless of team
        if (indiscriminate && TeamUtility.IsAlly(swarm, target))
        {
            CharacterController summonCaster = _gameManager.GetSummonCasterForAI(swarm);
            if (summonCaster != null && target == summonCaster)
                _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{swarm.Stats.CharacterName} is uncontrolled and attacks its summoner {target.Stats.CharacterName}!"));
            else
                _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{swarm.Stats.CharacterName} is uncontrolled and attacks ally {target.Stats.CharacterName}!"));
        }

        if (AiLegal.CanMoveNow(swarm, _gameManager) && SwarmMoveSquare(swarm, target, indiscriminate, out int? moveFeet) is Vector2Int moveSquare)
        {
            var swarmMove = new MoveAttempt();
            yield return _gameManager.StartCoroutine(
                _gameManager.MoveCharacterAlongComputedPathForAI(MoveRequest.ForAI(swarm, moveSquare, _gameManager.GetPlayerMoveSecondsPerStepForAI(), MoveSpend.MoveAction, swarmMove).AtElevation(moveFeet)));

            // ── Death/disable check after swarm movement ──
            if (CombatEnded()) yield break; // victory or defeat already declared (CORE-011)
            if (!swarm.CanTakeTurnActions())
            {
                Debug.Log($"🔥 [AI] {swarm.Stats.CharacterName} dropped during swarm movement (HP={swarm.Stats.CurrentHP}) — turn ended");
                yield break;
            }

            if (!swarmMove.Refused) // a refused move spends nothing (D3; the executor spent this one first)
                yield return CombatPacing.Wait(0.35f);
        }

        // ── Death/disable re-check before swarm attack phase ──
        if (CombatEnded()) yield break; // victory or defeat already declared (CORE-011)
        if (!swarm.CanTakeTurnActions())
        {
            Debug.Log($"🔥 [AI] {swarm.Stats.CharacterName} cannot act before swarm attack phase (HP={swarm.Stats.CurrentHP}) — turn ended");
            yield break;
        }

        // What it knows may have changed on the way: prey that is not where it was remembered, or that came into view.
        candidates = BuildSwarmTargetCandidates(swarm, indiscriminate, out _);
        target = profile.ResolveTarget(swarm, candidates);

        // Still over no creature it hunts (its first target or another its move ended on): it moves again with its standard
        // action (PHB p.135-136), which a swarm needs for nothing else, since its damage takes no action and falls on
        // whatever it covers at the end of its move (MM p.316).
        bool coversOne = candidates.Exists(c => SwarmRules.Covers(swarm, c));
        if (target != null && !coversOne && AiLegal.CanMoveAgainNow(swarm, _gameManager) && SwarmMoveSquare(swarm, target, indiscriminate, out int? againFeet) is Vector2Int againSquare)
        {
            yield return _gameManager.StartCoroutine(RunSecondMove(swarm, againSquare, target, new MoveAttempt(), againFeet));
            if (CombatEnded() || !swarm.CanTakeTurnActions())
                yield break;
            candidates = BuildSwarmTargetCandidates(swarm, indiscriminate, out _);
            target = profile.ResolveTarget(swarm, candidates);
        }

        if (target == null)
        {
            _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{swarm.Stats.CharacterName} finds nothing where it went."));
        }
        else if (SwarmKnowsPlaceOf(swarm, target) && swarm.IsTargetInCurrentWeaponRange(target))
        {
            _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{swarm.Stats.CharacterName} occupies {target.Stats.CharacterName}'s space and continues swarming."));
        }
        else
        {
            _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"{swarm.Stats.CharacterName} shuffles toward {target.Stats.CharacterName}."));
        }

        yield return CombatPacing.Wait(0.3f);

        // ── Swarm automatic damage (MM p.316): at the end of the swarm's move every creature whose space it shares takes its
        // damage (no attack roll), then the distraction save and the riders.
        yield return _gameManager.StartCoroutine(ApplySwarmDamageToOccupants(swarm));
    }

    /// <summary>
    /// The square <paramref name="swarm"/> moves to for <paramref name="target"/>, null to stay, with the height in feet it
    /// flies to (null: its own). It may lie on the target with any of its squares and harms everyone it covers (MM p.316), so
    /// among the spaces over the target it takes one that harms the fewest of its own side
    /// (<see cref="SwarmFriendsHarmed"/>; an <paramref name="indiscriminate"/> swarm spares nobody), the target's own square
    /// on a tie, then the nearest; a space it has no way to (a wall) is passed over; a swarm already over the target stays
    /// unless another space harms fewer. When the move stops short, a swarm that spares its friends stops where it harms none. A flying swarm goes to the target's height when one
    /// move reaches it. A target it only remembers is looked for in the square, and at the height, where it noticed it last
    /// (TargetNumbers.BelievedSquareOf; batch 17 step 6b).
    /// </summary>
    private Vector2Int? SwarmMoveSquare(CharacterController swarm, CharacterController target, bool indiscriminate, out int? feet)
    {
        feet = null;
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Movement, swarm);
        Sighting place = KnownPlace.Of(swarm, target);
        Vector2Int at = place.Square;
        int targetFeet = place.ElevationFeet;
        bool located = SwarmKnowsPlaceOf(swarm, target);
        if (located)
        {
            at = target.GridPosition;
            targetFeet = target.ElevationFeet;
        }
        else if (TargetNumbers.BelievedSquareOf(swarm, target) is Vector2Int believed)
        {
            at = believed;
            targetFeet = TargetNumbers.BelievedElevationOf(swarm, target) ?? targetFeet;
        }
        else if (!place.HasSquare)
            return null;
        List<Vector2Int> targetSquares = target.GetOccupiedSquaresAt(at);
        bool sameHeight = VerticalGeometry.VerticalGapSquares(swarm.ElevationFeet, VerticalGeometry.HeightFeet(swarm), targetFeet, VerticalGeometry.HeightFeet(target)) == 0;
        bool covers = located ? swarm.IsTargetInCurrentWeaponRange(target) : sameHeight && swarm.GetOccupiedSquares().Exists(targetSquares.Contains);
        MovementService movement = _gameManager.GetComponent<MovementService>();
        if (movement == null)
            return covers ? (Vector2Int?)null : at;

        // On the target at the swarm's height, or at the height a flying swarm would go to.
        int level = swarm.ElevationFeet;
        int height = level;
        if (!sameHeight && AerialMovementRules.CanFly(swarm.Stats))
            height = Mathf.Min(targetFeet, AerialMovementRules.MaxElevationFeet(swarm));
        int harmedHere = covers ? SwarmFriendsHarmed(swarm, swarm.GridPosition, height, indiscriminate) : int.MaxValue;
        if (harmedHere == 0)
            return null;
        int budget = _gameManager.GetCurrentMoveRangeSquares(swarm);

        // The spaces over the target, the fewest friends harmed first, then the nearest (the target's own square before all).
        var spaces = new List<(Vector2Int Anchor, int Harmed, int Distance)>();
        foreach (Vector2Int square in targetSquares)
            foreach (Vector2Int offset in swarm.GetOccupiedSquaresAt(Vector2Int.zero))
            {
                Vector2Int anchor = square - offset;
                if (anchor == swarm.GridPosition || spaces.Exists(s => s.Anchor == anchor)
                    || !movement.IsValidMoveDestination(swarm, anchor, height) || SquareGridUtils.IsCellBlockedByWall(swarm, anchor))
                    continue;
                int harmed = SwarmFriendsHarmed(swarm, anchor, height, indiscriminate);
                if (harmed < harmedHere)
                    spaces.Add((anchor, harmed, anchor == at ? 0 : 1 + swarm.GetMinimumHorizontalDistanceToCell(anchor)));
            }
        spaces = spaces.OrderBy(s => s.Harmed).ThenBy(s => s.Distance).ToList();

        if (height != level)
            foreach (var space in spaces)
                if (FlightReachable(swarm, space.Anchor, height, budget, int.MaxValue))
                {
                    feet = height;
                    return space.Anchor;
                }

        // At its own height: the first of them it can get to, in this move or a later one (a wall may bar the best). A way
        // longer than this move is followed as far as the move goes: the search within the budget would only try the straight line.
        // Nothing changes while the spaces are weighed, so one search serves this move's ways and one the longer ways (MoveSearch).
        MoveSearch thisMove = movement.OpenMoveSearch(swarm, avoidThreats: false, maxRangeOverride: budget);
        MoveSearch anyWay = movement.OpenMoveSearch(swarm, avoidThreats: false, maxRangeOverride: UnlimitedRouteSquares);
        List<Vector2Int> path = null;
        foreach (var space in spaces)
        {
            List<Vector2Int> way = thisMove.FindPath(space.Anchor).Path;
            if (way.Count > 0 && way[way.Count - 1] == space.Anchor)
            {
                // On the target when it gets there, whoever else it harms; under or over it, only the friends count.
                if (height == level)
                    return space.Anchor;
                path = way;
                break;
            }
            if (covers)
                continue;
            way = anyWay.FindPath(space.Anchor).Path;
            if (way.Count == 0 || way[way.Count - 1] != space.Anchor)
                continue;
            while (way.Count > 0 && (SquareGridUtils.CalculatePathCost(swarm, swarm.GridPosition, way) > budget
                || !movement.IsValidMoveDestination(swarm, way[way.Count - 1])))
                way.RemoveAt(way.Count - 1);
            path = way;
            break;
        }
        if (path == null)
        {
            if (covers)
                return null;
            path = thisMove.FindPath(at).Path; // no way to any space over it: as near as the line toward it leads
        }

        // The move stops short of the target: at the path's last square where it harms no friend.
        for (int i = path.Count - 1; i >= 0; i--)
            if (movement.IsValidMoveDestination(swarm, path[i]) && SwarmFriendsHarmed(swarm, path[i], level, indiscriminate) == 0)
                return path[i];
        return null;
    }

    /// <summary>A path budget no way across the grid exceeds, to ask whether a square can be reached at all.</summary>
    private const int UnlimitedRouteSquares = 1000;

    /// <summary>
    /// The living creatures of <paramref name="swarm"/>'s own side its damage would hurt with its space at
    /// <paramref name="anchor"/>, <paramref name="feet"/> up (MM p.316; SwarmRules.CanHarm); 0 for an <paramref name="indiscriminate"/> swarm.
    /// </summary>
    private int SwarmFriendsHarmed(CharacterController swarm, Vector2Int anchor, int feet, bool indiscriminate)
    {
        if (indiscriminate)
            return 0;
        int harmed = 0;
        List<Vector2Int> squares = swarm.GetOccupiedSquaresAt(anchor);
        foreach (CharacterController c in KnowledgeService.RulesRoster(swarm))
        {
            if (c == null || c == swarm || c.Stats == null || c.Stats.IsDead || TeamUtility.IsEnemy(swarm, c) || !SwarmRules.CanHarm(swarm, c))
                continue;
            if (SquareGrid.SpacesMeetInHeight(swarm, feet, c) && c.GetOccupiedSquares().Exists(squares.Contains))
                harmed++;
        }
        return harmed;
    }

    /// <summary>
    /// Swarm damage (MM p.316): every living creature whose space the swarm shares when its move ends, friend, foe or another
    /// swarm (SwarmRules.Covers, CanHurt), takes its damage with no attack roll; then its distraction (a Fortitude save or
    /// nauseated for 1 round, SwarmRules.CanDistract) and, when it dealt damage, its poison, disease or wounding
    /// (SwarmRules.ApplyRiders).
    /// </summary>
    private IEnumerator ApplySwarmDamageToOccupants(CharacterController swarm)
    {
        if (swarm == null || swarm.Stats == null || !swarm.Stats.IsSwarm)
            yield break;

        SwarmTraits traits = swarm.Stats.SwarmTraits;
        if (traits == null || !traits.IsSwarm)
            yield break;

        List<CharacterController> allChars = _gameManager.GetCombatantsForRules();
        if (allChars == null)
            yield break;

        // The swarm's damage resolves for every creature in its space first: a reaction to it (the acid spray, D1) comes
        // once all of it has resolved.
        _gameManager.DeferAttackedReactions();
        try
        {
            for (int i = 0; i < allChars.Count; i++)
            {
                CharacterController victim = allChars[i];
                if (!SwarmRules.Covers(swarm, victim))
                    continue;
                OutcomeRecorder.OnSwarmAttack(swarm, victim, failed: !SwarmRules.CanHarm(swarm, victim));
                if (!SwarmRules.CanHurt(victim))
                    continue;

                // A ward against summoned creatures keeps a summoned swarm's attack off: no damage, distraction or rider
                // (PHB p.266; SwarmRules.CanHarm).
                if (!SwarmRules.CanHarm(swarm, victim))
                {
                    _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("🛡", AlignmentProtectionRules.SummonedContactRefusal(swarm, victim) + "."));
                    continue;
                }

                // ── Roll swarm damage: the dice of the swarm's Hit Dice (MM p.316; SwarmRules, CRE-007) ──
                int damage = SwarmRules.RollDamage(swarm.Stats);
                if (damage <= 0)
                    continue;

                // A swarm attack is a natural attack: damage reduction applies unless the swarm's damage type or its entry
                // (SwarmTraits.AttackBypassTags) bypasses it (MM p.316), and so do immunity and resistance; then the shared concentration and death
                // checks (SPL-004, AI-006).
                string dmgTypeStr = traits.SwarmDamageType.ToString();
                DamageResolutionResult dealt = _gameManager.DealDamage(victim, damage, SwarmRules.AttackPacket(swarm));
                _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Interrupted("", $"🐝 {swarm.Stats.CharacterName} swarm damage: {dealt.FinalDamage} {dmgTypeStr} damage to {victim.Stats.CharacterName}! (no attack roll){GameManager.DescribeMitigation(dealt)}"));
                NoticeRules.Attacked(swarm);
                NoticeRules.OnStruck(victim, swarm, ranged: false, _gameManager);

                yield return CombatPacing.Wait(0.25f);

                // Check if victim died from swarm damage
                if (victim.Stats.IsDead)
                {
                    _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Death("💀", $"{victim.Stats.CharacterName} is killed by the swarm!"));
                    continue;
                }

                // ── Distraction: Fort save or nauseated 1 round (MM p.316), only a living creature its damage could hurt ──
                if (traits.DistractionDC > 0 && SwarmRules.CanDistract(swarm, victim))
                {
                    var saveResult = SavingThrowResolver.ResolveFortitudeSave(
                        victim.Stats, traits.DistractionDC, $"{swarm.Stats.CharacterName} distraction",
                        SaveContext.CreatureAbility($"{swarm.Stats.CharacterName} distraction", swarm));

                    if (saveResult.Succeeded)
                    {
                        _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Success("💪", $"{victim.Stats.CharacterName} resists distraction (Fort {saveResult.Total} vs DC {traits.DistractionDC})."));
                    }
                    else
                    {
                        _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"🤢 {victim.Stats.CharacterName} fails distraction save (Fort {saveResult.Total} vs DC {traits.DistractionDC}) — nauseated for 1 round!"));
                        victim.ApplyNauseatedCondition(1, $"{swarm.Stats.CharacterName} Distraction");
                    }
                    yield return CombatPacing.Wait(0.2f);
                }

                // ── Poison, disease, wounding: with the damage, so only when some got through ──
                if (dealt.FinalDamage > 0)
                    SwarmRules.ApplyRiders(swarm, victim, _gameManager);
            }
        }
        finally
        {
            _gameManager.ResumeAttackedReactions();
        }

        _gameManager.EvaluateCombatEnd("AI.SwarmDamage");
    }

    /// <summary>
    /// The living creatures <paramref name="swarm"/> may go after: those it lies on or has noticed (AiTargetFilter.Notices; AI-050)
    /// and can get at. Wards against attacks do not count, since its damage is none (DR28). The source of its own fear is none
    /// (AiTargetFilter.IsFrightenedOf). <paramref name="unnoticed"/>: there is prey it has not noticed, so it goes looking. That is why
    /// the whole fight is walked here: of a creature it does not know of (<see cref="KnowledgeService.KnownTo"/>) it learns only that
    /// the fight is not over, not who or where it is; one it lies on it feels.
    /// </summary>
    private List<CharacterController> BuildSwarmTargetCandidates(CharacterController swarm, bool indiscriminate, out bool unnoticed)
    {
        unnoticed = false;
        List<CharacterController> allCombatants = _gameManager != null
            ? _gameManager.GetCombatantsForRules()
            : null;

        var candidates = new List<CharacterController>();
        if (allCombatants == null)
            return candidates;
        List<CharacterController> known = KnowledgeService.KnownTo(swarm);

        for (int i = 0; i < allCombatants.Count; i++)
        {
            CharacterController candidate = allCombatants[i];
            if (candidate == null || candidate == swarm || candidate.Stats == null || candidate.Stats.IsDead)
                continue;

            // Indiscriminate swarms (Summon Swarm) attack ALL creatures including caster
            // No friend/foe distinction - purely distance-based targeting
            if (!indiscriminate && !TeamUtility.IsEnemy(swarm, candidate))
                continue;

            if (!known.Contains(candidate) && !SwarmRules.Covers(swarm, candidate))
            {
                unnoticed = true;
                continue;
            }

            // One it knows its attack cannot harm (SwarmRules.CanHarm) is no prey: it would lie on it for nothing. Summon Swarm's swarm
            // goes for the nearest creature whatever it is (PHB p.289).
            if (!indiscriminate && !TargetNumbers.HarmedBySwarm(swarm, swarm, candidate))
                continue;

            // One aloft that a swarm on the ground can never share space with is no prey (MM p.316; CRE-441).
            if (!SquareGrid.SpacesMeetInHeight(swarm, null, candidate) && !AerialMovementRules.CanFly(swarm.Stats))
                continue;

            // Nothing passes a Resilient Sphere (PHB p.258).
            if (ResilientSphereAreaEffect.DoesSphereBlockInteraction(swarm, candidate) || AiTargetFilter.IsFrightenedOf(swarm, candidate))
                continue;

            if (SwarmRules.Covers(swarm, candidate) || AiTargetFilter.Notices(swarm, candidate))
                candidates.Add(candidate);
            else
                unnoticed = true;
        }

        return candidates;
    }

    /// <summary>Whether <paramref name="swarm"/> knows where <paramref name="target"/> stands: it sees it, or it lies on it.</summary>
    private static bool SwarmKnowsPlaceOf(CharacterController swarm, CharacterController target)
        => CanSeeTarget(swarm, target) || SwarmRules.Covers(swarm, target);

    private static AIProfile GetProfile(CharacterController npc)
    {
        return npc != null ? npc.aiProfile : null;
    }

    /// <summary>
    /// The melee routines' cast-first step (batch 13 step 8, AI-002): when <paramref name="profile"/> (or, without one,
    /// <see cref="AIProfile.DefaultShouldTryCastBeforeMelee"/>) asks for it, the turn's spell through
    /// <see cref="TryExecuteSpellcastAction"/> (the catalog's cast entry), aimed by default at <paramref name="target"/>.
    /// The cast takes only the spells the gate counts (<see cref="AIProfile.IsCastFirstCandidate"/>: no Utility,
    /// Divination or out-of-combat spell, AI-069) and only one scoring above 0, so a melee caster never trades its attack
    /// for a spell that does nothing (an interim AI choice that batch 14's personalities and batch 22's evaluator
    /// replace). True when a spell was cast; false spends nothing.
    /// </summary>
    private bool TryCastBeforeMelee(CharacterController npc, CharacterController target, AIProfile profile)
    {
        if (npc == null || npc.Stats == null || npc.Actions == null || !npc.Actions.HasStandardAction)
            return false;
        bool wants = profile != null ? profile.ShouldTryCastBeforeMelee(npc) : AIProfile.DefaultShouldTryCastBeforeMelee(npc);
        if (!wants)
            return false;
        Debug.Log($"[AI][Spell] {npc.Stats.CharacterName} tries a spell before melee (AI-002)");
        return TryExecuteSpellcastAction(npc, target, AIProfile.IsCastFirstCandidate, minScore: 0f);
    }

    /// <summary>
    /// The AI's target among the living enemies of <paramref name="npc"/> in <paramref name="allCombatants"/> (visible
    /// ones first, then pinpointed and tracked ones), scored by its profile. <paramref name="filter"/>, when given, keeps
    /// only the candidates it accepts (batch 13 step 5, D1: <see cref="SelectGuardPassingTarget"/> passes the attack guard,
    /// so an attack target is chosen among the targets the creature can reach or hit); it is applied after the
    /// last-known-position updates, so a filtered call tracks the same targets as an unfiltered one.
    /// </summary>
    public CharacterController SelectBestTarget(CharacterController npc, List<CharacterController> allCombatants, Func<CharacterController, bool> filter = null)
    {
        // Decision time and trace (batch 14 step 1): timed and recorded only, the choice is unchanged.
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Target, npc);
        CharacterController chosen = SelectBestTargetBody(npc, allCombatants, filter);
        if (npc != null && AiDecisionTrace.Enabled)
        {
            string name = TraceName(chosen);
            AiDecisionTrace.Record(npc, "Target", name, name, 0f, filter != null ? "filtered" : null);
        }
        return chosen;
    }

    private CharacterController SelectBestTargetBody(CharacterController npc, List<CharacterController> allCombatants, Func<CharacterController, bool> filter)
    {
        if (npc == null || allCombatants == null)
            return null;

        LastKnownPositionTracker tracker = LastKnownPositionTracker.Ensure(npc);

        var visibleTargets = new List<CharacterController>();
        var concealedTrackedTargets = new List<CharacterController>();
        // In the dark, foes in reach of whose squares it has no idea: it strikes about it at random (DMG p.302). One farther off
        // it does not know of at all, and it searches instead of walking up to it.
        var flailedAt = new List<CharacterController>();

        for (int i = 0; i < allCombatants.Count; i++)
        {
            CharacterController candidate = allCombatants[i];
            if (candidate == null || candidate.Stats == null || candidate.Stats.IsDead)
                continue;
            if (!TeamUtility.IsEnemy(npc, candidate))
                continue;

            // Charm, fear, wards and barriers (AiTargetFilter); what it knows of the candidate is asked below.
            if (!AiTargetFilter.MayAttack(npc, candidate))
                continue;

            if (CanSeeTarget(npc, candidate))
            {
                if (filter == null || filter(candidate))
                    visibleTargets.Add(candidate);
            }
            else if (tracker.HasLastKnownPosition(candidate) && (filter == null || filter(candidate)))
            {
                concealedTrackedTargets.Add(candidate);
            }
            else if (SquareAttackRules.StrikesAtRandom(npc, candidate) && npc.IsTargetInCurrentWeaponRange(candidate) && (filter == null || filter(candidate)))
            {
                flailedAt.Add(candidate);
            }
        }

        // Batch 16 step 8 (DC10): a creature with no attack that works from below prefers a foe its melee can reach to a flier
        // held above its reach from every square, when it has one.
        PreferReachableTargets(npc, visibleTargets);

        // D&D 3.5e priority: visible enemies first, concealed enemies second (only if tracked).
        // Note: forgotten targets are not permanently excluded: one seen or located again is tracked again (SightRecorder,
        // NoticeRules).
        CharacterController visibleTarget = SelectBestTargetFromCandidates(npc, visibleTargets);
        if (visibleTarget != null)
            return visibleTarget;

        if (concealedTrackedTargets.Count > 0)
        {
            // Those located at this turn's start (NoticeRules, DMG p.295; AI-007) come before those only remembered, a square
            // that a blow told since its last turn among the latter: target choice reads what is known and rolls nothing.
            var pinpointedTargets = new List<CharacterController>();
            for (int i = 0; i < concealedTrackedTargets.Count; i++)
            {
                CharacterController candidate = concealedTrackedTargets[i];
                if (tracker.IsPinpointedThisRound(candidate))
                    pinpointedTargets.Add(candidate);
            }

            CharacterController pinpointedTarget = SelectBestTargetFromCandidates(npc, pinpointedTargets);
            if (pinpointedTarget != null)
                return pinpointedTarget;

            CharacterController trackedTarget = SelectBestTargetFromCandidates(npc, concealedTrackedTargets);
            if (trackedTarget != null)
                return trackedTarget;
        }

        return flailedAt.Count > 0 ? SelectBestTargetFromCandidates(npc, flailedAt) : null;
    }

    /// <summary>
    /// Batch 16 step 8 (design choice DC10, an AI choice): drops from <paramref name="candidates"/> each flier
    /// <paramref name="npc"/>'s melee can reach from no square (AiHeightChoice.CanEverReachInMelee) when the creature has no
    /// attack that works from below (<see cref="HasHeightIndependentAttack"/>) and at least one candidate stays. Nothing
    /// changes while every candidate is within its reach (every fight on the ground).
    /// </summary>
    private void PreferReachableTargets(CharacterController npc, List<CharacterController> candidates)
    {
        if (npc == null || candidates == null || candidates.Count < 2)
            return;
        int unreachable = 0;
        for (int i = 0; i < candidates.Count; i++)
            if (!AiHeightChoice.CanEverReachInMelee(npc, candidates[i]))
                unreachable++;
        if (unreachable == 0 || unreachable == candidates.Count || HasHeightIndependentAttack(npc, null))
            return;
        candidates.RemoveAll(c => !AiHeightChoice.CanEverReachInMelee(npc, c));
        LogHeightOnce(npc, null, "prefer:" + unreachable, $"[AI][Height] {npc.Stats.CharacterName} leaves {unreachable} flier(s) out of its reach for the foes it can reach.");
    }

    /// <summary>
    /// Whether an approach by <paramref name="npc"/> toward <paramref name="target"/> cannot help (batch 16 step 8, DC10):
    /// the target is a flier its melee reaches from no square, and it has no attack that works from below. The routines
    /// then go to their out-of-reach alternatives instead of walking under the flier.
    /// </summary>
    internal bool ApproachCannotReach(CharacterController npc, CharacterController target)
    {
        if (npc == null || target == null)
            return false;
        Sighting at = KnownPlace.Of(npc, target);
        if (!at.HasSquare || at.ElevationFeet == 0 || AiHeightChoice.CanEverReachInMelee(npc, target))
            return false;
        if (HasHeightIndependentAttack(npc, target))
            return false;
        LogHeightOnce(npc, target, "approach", $"[AI][Height] {npc.Stats.CharacterName} does not approach {target.Stats.CharacterName}: {at.ElevationFeet} ft. up, out of its reach from every square.");
        return true;
    }

    /// <summary>
    /// The best target <paramref name="npc"/> may declare a weapon attack on now (batch 13 step 5; D1, AI-075): the
    /// profile's choice (<see cref="SelectBestTarget"/>) among the enemies that pass the attack guard (AiAttackGuard: the
    /// direct-attack legality with reach and range, ammunition, a loaded or reloadable crossbow), or null when none does.
    /// With <paramref name="allowThrow"/> false (the melee routines, C1) a throwable melee weapon counts its melee reach
    /// only (AiAttackGuard.IntentFor), so a melee creature never picks a far foe to throw its weapon at. Null as well when
    /// the creature may declare no attack now (AiLegal.CanAttackNow: no attack action left, a nauseated or slowed turn;
    /// batch 14 step 10, AI-080), so the routine goes on to its out-of-reach alternatives instead of a refused attack.
    /// </summary>
    public CharacterController SelectGuardPassingTarget(CharacterController npc, List<CharacterController> allCombatants = null, bool allowThrow = true)
    {
        if (npc == null || _gameManager == null)
            return null;
        if (!AiLegal.CanAttackNow(npc, _gameManager))
            return null;
        return SelectBestTarget(npc, allCombatants ?? KnowledgeService.KnownTo(npc), c => AiAttackGuard.Passes(npc, c, allowThrow));
    }

    /// <summary>
    /// The out-of-reach alternatives of <paramref name="npc"/>'s profile (AIProfile.GetOutOfReachAlternatives, C1) through
    /// the action catalog (<see cref="AiOutOfReach.Run"/>), when no target passes its attack guard; <paramref name="focus"/>
    /// is the target the routine chose for its moves; <paramref name="styleWithoutProfile"/> picks the default list for a
    /// creature without a profile; <paramref name="allowThrow"/> is the routine's guard (false for the melee routines).
    /// </summary>
    internal IEnumerator RunOutOfReachAlternatives(CharacterController npc, CharacterController focus, CombatStyle styleWithoutProfile, bool allowThrow, AiOutOfReachOutcome outcome = null)
        => AiOutOfReach.Run(_gameManager, this, npc, focus, styleWithoutProfile, allowThrow, outcome);

    private CharacterController SelectBestTargetFromCandidates(CharacterController npc, List<CharacterController> candidateTargets)
    {
        if (npc == null || candidateTargets == null || candidateTargets.Count == 0)
            return null;

        if (!string.IsNullOrWhiteSpace(npc.PriorityTargetName))
        {
            for (int i = 0; i < candidateTargets.Count; i++)
            {
                CharacterController candidate = candidateTargets[i];
                if (candidate == null || candidate.Stats == null || candidate.Stats.IsDead)
                    continue;
                if (candidate.Stats.CharacterName != npc.PriorityTargetName)
                    continue;

                Debug.Log($"[AI][PriorityTarget] {npc.Stats.CharacterName} prioritizes {candidate.Stats.CharacterName}");
                return candidate;
            }
        }

        // The armor-priority switch comes before the profile (AI-053, batch 13 step 7): the only creatures that have it
        // (the armor-targeting test preset's skeleton archers) also have a profile, which made it unreachable.
        if (UsesArmorPriorityTargeting(npc))
        {
            CharacterController prioritized = SelectBestArmorPriorityTarget(npc, candidateTargets);
            if (prioritized != null)
                return prioritized;
        }

        AIProfile profile = GetProfile(npc);
        if (profile != null)
        {
            CharacterController profiled = SelectBestTargetFromProfile(npc, candidateTargets, profile);
            if (profiled != null)
                return profiled;
        }

        return SelectBestTargetDefault(npc, candidateTargets);
    }

    /// <summary>Whether target choice takes <paramref name="target"/> as a creature it sees; an unseen one is chosen by the square it is believed in (batch 17 step 8).</summary>
    private static bool CanSeeTarget(CharacterController npc, CharacterController target) => SightRules.Sees(npc, target);

    /// <summary>
    /// Where <paramref name="npc"/> goes to fight <paramref name="foe"/>: to the foe it sees, and for an unseen one to the square it will
    /// attack, where it believes it to be (batch 17 step 8). Null, nowhere, when it has none in mind; under open information
    /// the foe's true square.
    /// </summary>
    internal static Vector2Int? PlaceToGo(CharacterController npc, CharacterController foe) => TargetNumbers.BelievedSquareOf(npc, foe) ?? KnownPlace.SquareOf(npc, foe);

    private CharacterController SelectBestTargetFromProfile(CharacterController npc, List<CharacterController> allCombatants, AIProfile profile)
    {
        CharacterController best = null;
        float bestScore = float.NegativeInfinity;

        var enemyCandidates = new List<CharacterController>();
        bool hasConsciousEnemy = false;

        for (int i = 0; i < allCombatants.Count; i++)
        {
            CharacterController candidate = allCombatants[i];
            if (candidate == null || candidate.Stats == null || candidate.Stats.IsDead)
                continue;
            if (!TeamUtility.IsEnemy(npc, candidate))
                continue;

            enemyCandidates.Add(candidate);
            if (!TargetNumbers.LiesUnconscious(npc, candidate))
                hasConsciousEnemy = true;
        }

        // The Role's ignore-downed answer through the personality blend (batch 14 step 5): the traits may overrule it.
        bool ignoreUnconscious = hasConsciousEnemy
            && DND35.AI.Personality.AiBlend.IgnoresUnconscious(npc, profile.ShouldIgnoreUnconsciousTargets(npc));

        // With a personality, the trait term is added to the Role's score (C4) and the legacy choice is kept for the
        // trace's summary row; without one, the score is the Role's alone.
        bool tracePersonality = DND35.AI.Personality.AiBlend.TracesTargets(npc);
        CharacterController legacyBest = null;
        float legacyBestScore = float.NegativeInfinity;
        float bestTerm = 0f;
        for (int i = 0; i < enemyCandidates.Count; i++)
        {
            CharacterController candidate = enemyCandidates[i];
            if (ignoreUnconscious && TargetNumbers.LiesUnconscious(npc, candidate))
                continue;

            float roleScore = profile.ScoreTarget(candidate, npc);
            float perception = GetPerceptionTargetingAdjustment(npc, candidate, profile);
            float score = DND35.AI.Personality.AiBlend.ScoreTarget(npc, candidate, roleScore) + perception;
            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
                bestTerm = score - (roleScore + perception);
            }
            if (tracePersonality && roleScore + perception > legacyBestScore)
            {
                legacyBestScore = roleScore + perception;
                legacyBest = candidate;
            }
        }
        if (tracePersonality)
            DND35.AI.Personality.AiBlend.TraceTarget(npc, "Target", TraceName(best), TraceName(legacyBest), bestTerm);

        if (best != null)
        {
            bool incomingIsRanged = npc.IsEquippedWeaponRanged();
            int missChance = TargetNumbers.MissChanceAgainst(npc, npc, best, incomingIsRanged);
            bool canSee = SightRules.Sees(npc, best);
            Debug.Log($"[AI][Profile:{profile.ProfileName}] {npc.Stats.CharacterName} targets {best.Stats.CharacterName} score={bestScore:F1} concealment={missChance}% ({GetConcealmentPriorityLabel(missChance, canSee)})");
        }

        return best;
    }

    private CharacterController SelectBestTargetDefault(CharacterController npc, List<CharacterController> allCombatants)
    {
        CharacterController best = null;
        float bestScore = float.NegativeInfinity;
        bool tracePersonality = DND35.AI.Personality.AiBlend.TracesTargets(npc);
        CharacterController legacyBest = null;
        float legacyBestScore = float.NegativeInfinity;
        float bestTerm = 0f;

        for (int i = 0; i < allCombatants.Count; i++)
        {
            CharacterController candidate = allCombatants[i];
            if (candidate == null || candidate.Stats == null || candidate.Stats.IsDead)
                continue;
            if (!TeamUtility.IsEnemy(npc, candidate))
                continue;

            float rolePriority = GetTargetPriority(npc, candidate);
            float perception = GetPerceptionTargetingAdjustment(npc, candidate);
            // The trait term on the no-profile path too (batch 14 step 5, C4); the priority alone without a personality.
            float score = DND35.AI.Personality.AiBlend.ScoreTarget(npc, candidate, rolePriority) + perception;
            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
                bestTerm = score - (rolePriority + perception);
            }
            if (tracePersonality && rolePriority + perception > legacyBestScore)
            {
                legacyBestScore = rolePriority + perception;
                legacyBest = candidate;
            }
        }
        if (tracePersonality)
            DND35.AI.Personality.AiBlend.TraceTarget(npc, "Target", TraceName(best), TraceName(legacyBest), bestTerm);

        if (best != null)
        {
            bool incomingIsRanged = npc.IsEquippedWeaponRanged();
            int missChance = TargetNumbers.MissChanceAgainst(npc, npc, best, incomingIsRanged);
            bool canSee = SightRules.Sees(npc, best);
            Debug.Log($"[AI][Default] {npc.Stats.CharacterName} targets {best.Stats.CharacterName} score={bestScore:F1} concealment={missChance}% ({GetConcealmentPriorityLabel(missChance, canSee)})");
        }

        return best;
    }

    private CharacterController SelectBestArmorPriorityTarget(CharacterController npc, List<CharacterController> allCombatants)
    {
        CharacterController best = null;
        float bestScore = float.NegativeInfinity;

        int maxRange = GetMaximumAttackRangeInSquares(npc);

        for (int i = 0; i < allCombatants.Count; i++)
        {
            CharacterController candidate = allCombatants[i];
            if (candidate == null || candidate.Stats == null || candidate.Stats.IsDead)
                continue;
            if (!TeamUtility.IsEnemy(npc, candidate))
                continue;

            // In reach or range: the attack guard (D1; reach, footprint, range, ammunition), not an anchor-to-anchor distance
            // against 1 square for every melee weapon, which dropped a Large target's adjacent footprint and a reach
            // weapon's 10-ft targets. The distance bonus measures footprint to footprint.
            if (!AiAttackGuard.Passes(npc, candidate))
                continue;
            int distance = KnownPlace.Distance(npc, candidate, chebyshev: false);

            float armorScore = GetArmorPriorityScore(npc, candidate);
            float distanceBonus = Mathf.Max(0f, maxRange - distance) * 2f;
            float woundedBonus = Mathf.Clamp01(1f - ((float)TargetNumbers.CurrentHitPoints(npc, candidate) / Mathf.Max(1f, TargetNumbers.MaxHitPoints(npc, candidate)))) * 1.5f;
            float totalScore = armorScore + distanceBonus + woundedBonus;
            totalScore += GetPerceptionTargetingAdjustment(npc, candidate);

            if (totalScore > bestScore)
            {
                bestScore = totalScore;
                best = candidate;
            }
        }

        if (best != null)
        {
            Debug.Log($"[AI][ArmorPriority] {npc.Stats.CharacterName} targets {best.Stats.CharacterName} ({best.GetArmorTag()}) score={bestScore:F1}");
        }

        return best;
    }

    /// <summary>The "Uses Armor-Based Targeting" switch, translated from the control tag at spawn (CharacterController.AIControl; batch 13 step 7).</summary>
    private static bool UsesArmorPriorityTargeting(CharacterController npc)
        => npc != null && (npc.AIControl & DND35.AI.Knowledge.AIControlFlags.ArmorPriorityTargeting) != 0;

    /// <summary>
    /// The armor-priority score of <paramref name="target"/> as <paramref name="npc"/> knows it (the ArmorCategory fact
    /// through the knowledge provider; batch 13 step 7): unarmored 100, light 75, medium 50, heavy 25, anything else 10.
    /// </summary>
    private static float GetArmorPriorityScore(CharacterController npc, CharacterController target)
    {
        if (target == null)
            return 0f;

        DND35.AI.Knowledge.FactValue armor = DND35.AI.Knowledge.KnowledgeService.ViewOf(npc, target).Get(DND35.AI.Knowledge.FactKey.ArmorCategory);
        if (!armor.IsKnown)
            return 10f;
        switch ((DND35.AI.Knowledge.WornArmor)armor.Number)
        {
            case DND35.AI.Knowledge.WornArmor.Unarmored: return 100f;
            case DND35.AI.Knowledge.WornArmor.Light: return 75f;
            case DND35.AI.Knowledge.WornArmor.Medium: return 50f;
            case DND35.AI.Knowledge.WornArmor.Heavy: return 25f;
            default: return 10f;
        }
    }

    private float GetPerceptionTargetingAdjustment(CharacterController npc, CharacterController target, AIProfile profile = null)
    {
        if (npc == null || target == null || target.Stats == null)
            return 0f;

        // A ward this attacker has not saved against yet (Sanctuary, Hide from Undead): the commit may lose the attack, so
        // the target ranks lower (AI-005, D6).
        float adjustment = AttackLegality.WardTargetScoreAdjustment(npc, target);

        bool incomingIsRanged = npc.IsEquippedWeaponRanged();
        // The one position store (AI-021): a target seen or pinpointed before is tracked.
        LastKnownPositionTracker tracker = npc.GetComponent<LastKnownPositionTracker>();

        int missChance = TargetNumbers.MissChanceAgainst(npc, npc, target, incomingIsRanged);
        bool canSeeTarget = CanSeeTarget(npc, target);
        bool hasLastKnownPosition = tracker != null && tracker.HasLastKnownPosition(target);

        if (!canSeeTarget)
        {
            // Keep baseline visibility awareness so non-concealment blind spots still receive a penalty.
            adjustment += -12f;
            if (hasLastKnownPosition)
                adjustment += 4f;
        }

        if (profile == null || profile.PrioritizeVisibleTargets)
        {
            float concealmentMultiplier = profile != null ? Mathf.Max(0f, profile.ConcealmentPenaltyMultiplier) : 1f;
            adjustment += GetConcealmentTargetingAdjustment(missChance, canSeeTarget, hasLastKnownPosition, concealmentMultiplier);
        }

        return adjustment;
    }

    internal static float GetConcealmentTargetingAdjustment(int missChance, bool canSeeTarget, bool hasLastKnownPosition, float penaltyMultiplier = 1f)
    {
        float multiplier = Mathf.Max(0f, penaltyMultiplier);
        if (multiplier <= 0f)
            return 0f;

        int normalizedMissChance = Mathf.Clamp(missChance, 0, 100);

        if (normalizedMissChance <= 0)
            return 50f * multiplier; // Highest priority: clean line of attack.

        if (normalizedMissChance < 50)
            return -30f * multiplier; // Medium priority: partial concealment.

        float totalConcealmentPenalty = -80f * multiplier; // Low priority by default.
        if (!canSeeTarget)
            totalConcealmentPenalty -= 40f * multiplier; // Lowest priority when target cannot be seen.

        if (hasLastKnownPosition)
            totalConcealmentPenalty += 20f * multiplier; // Slight recovery when a trackable position exists.

        return totalConcealmentPenalty;
    }

    private static string GetConcealmentPriorityLabel(int missChance, bool canSeeTarget)
    {
        int normalizedMissChance = Mathf.Clamp(missChance, 0, 100);
        if (normalizedMissChance <= 0)
            return "visible";
        if (normalizedMissChance < 50)
            return "partially concealed";
        if (canSeeTarget)
            return "totally concealed";

        return "unknown position";
    }

    public float GetTargetPriority(CharacterController npc, CharacterController target)
    {
        if (npc == null || target == null || target.Stats == null)
            return float.MinValue;

        int distance = KnownPlace.AnchorDistance(npc, target);
        float distanceScore = Mathf.Max(0f, 12f - distance) * 1.8f; // proximity

        float threatScore = CalculateThreat(npc, target) * 2.0f; // healers/casters/high offense

        float hpRatio = Mathf.Clamp01(TargetNumbers.HitPointFraction(npc, target));
        float woundedBonus = (1f - hpRatio) * 8f; // finish wounded enemies

        float armorEase = Mathf.Clamp(26f - TargetNumbers.ArmorClassOf(npc, target), -6f, 8f) * 0.7f; // easier AC is better

        // Flanking (PHB p.153): the creature and an ally threaten the target from opposite sides, where it stands now
        // (CombatUtils.IsAttackerFlanking, the attack's own test). Until batch 13 step 7 this term only tested threat (AI-053).
        // Of a target it does not see it cannot tell (FactKey.FlankingNow).
        bool flanking = KnownPlace.IsSeen(npc, target) && CombatUtils.IsAttackerFlanking(npc, target, KnowledgeService.RulesRoster(npc), out _);
        float flankingBonus = flanking ? 2.5f : 0f;

        // The CreatureType fact through the knowledge provider (batch 13 step 7).
        DND35.AI.Knowledge.ITargetView view = DND35.AI.Knowledge.KnowledgeService.ViewOf(npc, target);
        bool vulnerableType = view.Has(DND35.AI.Knowledge.FactKey.CreatureType, "Undead")
            || view.Has(DND35.AI.Knowledge.FactKey.CreatureType, "Outsider");
        float vulnerabilityBonus = vulnerableType ? 1.5f : 0f;

        return distanceScore + threatScore + woundedBonus + armorEase + flankingBonus + vulnerabilityBonus;
    }

    public float CalculateThreat(CharacterController observer, CharacterController target)
    {
        if (target == null || target.Stats == null)
            return 0f;

        float score = 0f;

        if (TargetNumbers.KnownAs(observer, target, "Cleric") || TargetNumbers.KnownAs(observer, target, "Wizard"))
            score += 3f;
        if (TargetNumbers.KnownAs(observer, target, "Rogue"))
            score += 2f;

        score += Mathf.Clamp(TargetNumbers.LevelOf(observer, target) * 0.35f, 0f, 4f);
        score += Mathf.Clamp(TargetNumbers.StrengthModifierOf(observer, target) + TargetNumbers.DexterityModifierOf(observer, target), -2f, 6f) * 0.35f;

        if (TargetNumbers.Suffers(observer, target, CombatConditionType.Prone))
            score -= 0.75f;

        return score;
    }

    /// <summary>
    /// The best square within one move of <paramref name="mover"/>: farthest from <paramref name="targetPos"/> on a
    /// retreat, else closest to the preferred range (the profile's, AiRangeRules.ProfilePreferredRange, or
    /// <paramref name="preferredRangeOverride"/>: the approach to the weapon's reach or range, AiOutOfReach), with a bonus
    /// for threatening and flanking <paramref name="targetCharacter"/>, when the mover sees it, and a penalty for paths that
    /// provoke from the creatures it sees (batch 17 step 18): one it does not see still strikes when it moves.
    /// <paramref name="rejectCell"/>, when given, rules a destination out (the move after a standard action refuses a
    /// square that would end a turning, batch 14 step 11). <paramref name="rejectProvokingPaths"/> rules out a destination
    /// whose path provokes (the healer's partial approach when its price forbids provoking, batch 14 step 12, Q8), tested
    /// on the path the search computes anyway. Null too without a <paramref name="targetPos"/>: a creature that has no idea
    /// where the other is moves neither toward it nor away from it.
    /// </summary>
    public SquareCell EvaluateMovementOptions(CharacterController mover, Vector2Int? targetPos, bool retreat, CharacterController targetCharacter = null, AIProfile profile = null, int? preferredRangeOverride = null, Func<Vector2Int, bool> rejectCell = null, bool rejectProvokingPaths = false)
    {
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Movement, mover);
        if (mover == null || mover.Stats == null || _gameManager.Grid == null)
            return null;
        if (!(targetPos is Vector2Int goal))
        {
            _heightPlans.Remove(mover);
            return null;
        }

        if (profile == null)
            profile = GetProfile(mover);

        int moverMoveRange = _gameManager.GetCurrentMoveRangeSquares(mover);
        List<SquareCell> moveCells = _gameManager.Grid.GetCellsInRange(mover.GridPosition, moverMoveRange);
        List<CharacterController> seen = KnowledgeService.RulesRoster(mover);
        bool seesTarget = targetCharacter != null && KnownPlace.IsSeen(mover, targetCharacter);

        SquareCell bestCell = null;
        float bestScore = float.NegativeInfinity;

        // The Role's preferred range (AiRangeRules.ProfilePreferredRange, batch 15 step 2, AI-038: a fixed-range casting profile
        // on a melee routine reports its reach), adjusted by the traits (batch 14 step 6, C3: Cowardly +2 on a Ranged, Mixed or
        // casting Role); an override (the approach to the weapon's reach or range) is the caller's and stays as given.
        int preferredRange = preferredRangeOverride.HasValue
            ? Mathf.Max(0, preferredRangeOverride.Value)
            : profile != null && profile.Movement != null
                ? Mathf.Max(0, DND35.AI.Personality.AiBlend.PreferredRange(mover, AiRangeRules.ProfilePreferredRange(mover, profile),
                    DND35.AI.Personality.AiBlend.IsRangedOrCastingRole(profile)))
                : 1;

        bool avoidAoOs = profile != null
            && profile.Movement != null
            && profile.Movement.AvoidAoOs
            && !profile.ShouldIgnoreAoO(mover);
        // The price per provoker of a path that provokes (C6): the Role's (1000, a flat cost, when it avoids AoOs; else 2),
        // priced by the traits' ProvokeAoO vote (batch 14 step 6); AiBlend.AoOPenalty turns it into the path's penalty.
        float aooPrice = DND35.AI.Personality.AiBlend.AoOCost(mover,
            avoidAoOs ? DND35.AI.Personality.AiBlend.AoOForbidPrice : DND35.AI.Personality.AiBlend.AoOForCeiling);
        bool seekFlanking = profile == null || profile.Movement == null || profile.Movement.SeekFlanking;
        // A creature that may tumble prices a route it would tumble (D3; combat basics step 14) by the checks it expects to
        // fail, not by its provokers (TumbleAwareAoOPenalty).
        bool mayTumble = TumbleRules.CanTumble(mover);

        // Batch 16 step 8 (DC10): a creature that can fly weighs up to four heights in each square, valued in expected hit
        // points (AiHeightChoice); the best one is planned for the move that follows (ApplyPlannedHeight).
        _heightPlans.Remove(mover);
        AiHeightChoice heights = AiHeightChoice.ConsidersHeight(mover)
            ? new AiHeightChoice(mover, retreat ? null : targetCharacter, KnowledgeService.KnownTo(mover),
                HasHeightIndependentAttack(mover, targetCharacter), moverMoveRange)
            : null;
        AiHeightOption bestHeight = default;
        List<AiHeightOption> bestHeightOptions = null;
        // Its own square is somewhere to go when a height there is worth more (a climb or dive in place).
        if (heights != null && (rejectCell == null || !rejectCell(mover.GridPosition))
            && !moveCells.Exists(c => c != null && c.Coords == mover.GridPosition))
        {
            SquareCell own = _gameManager.Grid.GetCell(mover.GridPosition);
            if (own != null)
                moveCells.Add(own);
        }

        // One search answers every square: nothing changes while the squares are weighed (MoveSearch).
        MoveSearch moves = _gameManager.OpenMoveSearch(mover, avoidThreats: false, maxRangeOverride: moverMoveRange, attackers: seen);
        for (int i = 0; i < moveCells.Count; i++)
        {
            SquareCell cell = moveCells[i];
            if (cell == null)
                continue;

            bool ownSquare = cell.Coords == mover.GridPosition;
            if (!(ownSquare && heights != null) && !_gameManager.Grid.CanPlaceCreature(cell.Coords, mover.GetVisualSquaresOccupied(), mover))
                continue;
            if (rejectCell != null && rejectCell(cell.Coords))
                continue;

            AiHeightOption cellHeight = default;
            List<AiHeightOption> cellOptions = null;
            AoOPathResult pathResult;
            if (ownSquare && heights != null)
            {
                // Its own square counts only as a height change (GetCellsInRange leaves it out otherwise), priced by the move
                // executor's own flight search: a climb or dive in place leaves the squares it held at its old height, so
                // the creatures that threatened it there provoke (ThreatSystem.AnalyzePathForAoOs; batch 16 step 8 review).
                cellOptions = heights.Options(cell.Coords, new List<Vector2Int>());
                cellHeight = heights.Best(cellOptions);
                if (cellHeight.Feet == mover.ElevationFeet)
                    continue;
                pathResult = InPlaceFlight(mover, cellHeight.Feet, moverMoveRange, seen);
            }
            else
                pathResult = moves.FindPath(cell.Coords);
            if (pathResult == null || pathResult.Path == null)
                continue;
            // No step toward the square ends where the mover may stop (PHB p.148): choosing it would waste the move.
            if (pathResult.Path.Count == 0 && !ownSquare)
                continue;
            if (rejectProvokingPaths && pathResult.ProvokesAoOs)
                continue;

            int dist = SquareGridUtils.GetDistance(cell.Coords, goal);
            bool canThreatenFromCell = false;
            bool wouldFlankFromCell = false;
            if (seesTarget)
            {
                canThreatenFromCell = CombatUtils.CanThreatenTargetFromPosition(mover, cell.Coords, targetCharacter);
                if (canThreatenFromCell)
                {
                    CharacterController flankPartner;
                    wouldFlankFromCell = CombatUtils.IsAttackerFlankingFromPosition(
                        mover,
                        cell.Coords,
                        targetCharacter,
                        seen,
                        out flankPartner);
                }
            }

            float score;
            if (retreat)
            {
                score = dist * 2f;
            }
            else
            {
                int distanceToPreferred = Mathf.Abs(dist - preferredRange);
                score = -distanceToPreferred * 2f;
                if (canThreatenFromCell)
                    score += 2f;
                if (seekFlanking && wouldFlankFromCell)
                    score += 3f;
            }

            float pathAoOPenalty = pathResult.ProvokesAoOs ? TumbleAwareAoOPenalty(mover, mayTumble, pathResult, moverMoveRange, aooPrice) : 0f;
            score -= pathAoOPenalty;

            if (heights != null)
            {
                if (!ownSquare)
                {
                    cellOptions = heights.Options(cell.Coords, pathResult.Path);
                    cellHeight = heights.Best(cellOptions);
                }
                // The square's score with the height it allows (HeightAdjustedScore). A height that would make the square the
                // best is checked against the move executor's flight search first (batch 16 step 8 review): a square never
                // wins on a height its move cannot reach, or reaches only by provoking more than its scored path; it is then
                // scored at its current height.
                float aooPenalty = pathAoOPenalty;
                bool strikeGain = !retreat && seesTarget && !canThreatenFromCell;
                float withHeight = HeightAdjustedScore(score, retreat, heights, cellHeight, cellOptions[0], aooPenalty, strikeGain);
                if (!ownSquare && withHeight > bestScore && cellHeight.Feet != mover.ElevationFeet
                    && !FlightReachable(mover, cell.Coords, cellHeight.Feet, moverMoveRange, pathResult.ProvokesAoOs ? pathResult.ProvokedAoOs.Count : 0, seen))
                {
                    cellHeight = cellOptions[0];
                    withHeight = HeightAdjustedScore(score, retreat, heights, cellHeight, cellOptions[0], aooPenalty, strikeGain);
                }
                score = withHeight;
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestCell = cell;
                bestHeight = cellHeight;
                bestHeightOptions = cellOptions;
            }
        }

        if (heights != null && bestCell != null && bestHeightOptions != null)
            PlanHeight(mover, bestCell.Coords, bestHeight, bestHeightOptions, heights);

        return bestCell;
    }

    /// <summary>
    /// The price of a provoking route (C6) for a creature that may tumble (combat basics step 14, D3): when the move executor
    /// would tumble along it (AiTumbleChoice.Choose: every check at least even, the route within half speed or the checks
    /// still even at -10), the price per provoker times the checks it expects to fail (AiTumbleChoice.Evaluate);
    /// a forbidding price still forbids any route with a chance of provoking. Otherwise the plain price of its provokers.
    /// </summary>
    private static float TumbleAwareAoOPenalty(CharacterController mover, bool mayTumble, AoOPathResult pathResult, int moveBudgetSquares, float price)
    {
        int provokers = pathResult.ProvokedAoOs != null ? pathResult.ProvokedAoOs.Count : 0;
        float plain = DND35.AI.Personality.AiBlend.AoOPenalty(price, provokers);
        if (!mayTumble || provokers == 0 || pathResult.Path == null || pathResult.Path.Count == 0)
            return plain;
        int cost = SquareGridUtils.CalculatePathCost(mover, mover.GridPosition, pathResult.Path);
        // One pass over the route's checks gives the choice and its expected failures (AiTumbleChoice.Evaluate).
        TumbleMode mode = AiTumbleChoice.Evaluate(mover, pathResult.Path, null, pathResult.ProvokedAoOs, moveBudgetSquares, cost, out float expected);
        if (mode == TumbleMode.None)
            return plain;
        if (price >= DND35.AI.Personality.AiBlend.AoOForbidPrice)
            return expected > 0.0001f ? DND35.AI.Personality.AiBlend.AoOForbidPrice : 0f;
        return price * expected;
    }

    /// <summary>The expected hit points a retreating flier gives up per square of flight (DC10 tie-break; starter constant).</summary>
    internal const float RetreatFlightCostWeight = 0.05f;

    /// <summary>
    /// The height plan of an AI move (batch 16 step 8, DC10): made by EvaluateMovementOptions, read once by the move. A plan
    /// lives only within the AI turn that made it (batch 16 step 8 review): ExecuteNPCTurn drops the actor's plan when its
    /// turn starts and ends, ClearHeightPlans drops every plan at the encounter reset, and ApplyPlannedHeight reads only a
    /// plan of the current round.
    /// </summary>
    private sealed class HeightPlan
    {
        public Vector2Int From;
        public int FromFeet;
        public Vector2Int Cell;
        public int Feet;
        public int Round;
    }

    private readonly Dictionary<CharacterController, HeightPlan> _heightPlans = new Dictionary<CharacterController, HeightPlan>();

    /// <summary>The (actor, other creature, kind) keys of the "[AI][Height]" target lines already logged this turn (once per turn).</summary>
    private readonly HashSet<(CharacterController, CharacterController, string)> _heightLogOnce = new HashSet<(CharacterController, CharacterController, string)>();

    /// <summary>Drops every height plan (the encounter reset; the pooled controllers are reused, CRE-046).</summary>
    internal void ClearHeightPlans()
    {
        _heightPlans.Clear();
        _heightLogOnce.Clear();
    }

    /// <summary>Logs a "[AI][Height]" line once per actor and turn (the target choices run many times a turn).</summary>
    private void LogHeightOnce(CharacterController npc, CharacterController other, string kind, string message)
    {
        if (npc == null || !_heightLogOnce.Add((npc, other, kind)))
            return;
        Debug.Log(message);
    }

    /// <summary>
    /// The square's move score with the height <paramref name="h"/> it allows (DC10): a retreating flier with a ranged attack
    /// and a height out of every foe's reach values the square by that height's value less its flight's cost and the path's
    /// attacks of opportunity (<paramref name="aooPenalty"/>); a flier that attacks from any height and a retreating one add
    /// the height's gain over the current one (<paramref name="current"/>); a melee-only flier approaching chooses the square
    /// as before and gains the threat bonus when it strikes from a height it changes to (<paramref name="strikeGain"/>: it
    /// threatens its focus from the square at no height it holds now).
    /// </summary>
    private static float HeightAdjustedScore(float score, bool retreat, AiHeightChoice heights, AiHeightOption h, AiHeightOption current, float aooPenalty, bool strikeGain)
    {
        if (retreat && !heights.MeleeOnly && heights.OutOfReachFeet >= 0)
            return h.Value - RetreatFlightCostWeight * h.CostSquares - aooPenalty;
        if (retreat || !heights.MeleeOnly)
            score += Mathf.Max(0f, h.Value - current.Value);
        if (strikeGain && h.AttackInReach && h.Feet != current.Feet)
            score += 2f;
        return score;
    }

    /// <summary>
    /// The move executor's own flight search for a climb or dive in <paramref name="mover"/>'s square to <paramref name="feet"/>
    /// (MovementService.FindFlightPath, batch 16 step 8 review): its empty path and the attacks of opportunity it provokes
    /// (leaving the squares it held at its old height), or null when the height cannot be reached within
    /// <paramref name="budget"/>. <paramref name="seen"/>: the creatures whose attacks count, those the mover sees.
    /// </summary>
    private AoOPathResult InPlaceFlight(CharacterController mover, int feet, int budget, List<CharacterController> seen)
    {
        MovementService movement = _gameManager != null ? _gameManager.GetComponent<MovementService>() : null;
        if (movement == null || budget <= 0)
            return null;
        AoOPathResult flight = movement.FindFlightPath(mover, mover.GridPosition, feet, budget, avoidThreats: false, suppressFirstSquareAoO: false, out FlightPlan plan, seen);
        return flight != null && flight.Path != null && plan != null && plan.Ok ? flight : null;
    }

    /// <summary>
    /// Whether <paramref name="npc"/> has an attack that works from a height its melee cannot strike from (DC10): a ranged
    /// weapon it can use or a castable ranged spell (<see cref="HasRangedMeans"/>), a ready breath weapon the AI uses or a
    /// ready ranged special attack. Every ready breath counts: since batch 16 step 11 (AI-033) every AI routine weighs it
    /// (the Dragon routine, and TryBreathOptionTurn in the others).
    /// </summary>
    private bool HasHeightIndependentAttack(CharacterController npc, CharacterController target)
        => npc != null && ((npc.HasBreathWeapon && npc.IsBreathWeaponReady)
                           || (npc.HasRangedSpecialAttack && npc.IsRangedSpecialAttackReady)
                           || HasRangedMeans(npc, target));

    /// <summary>
    /// Records the height <paramref name="mover"/>'s move to <paramref name="cell"/> ends at (DC10), traced as a "Height" row
    /// (AiDecisionTrace, outside the hashed trace): <paramref name="chosen"/>, which the move scorer has already checked
    /// against the move executor's own flight search (FlightReachable, or InPlaceFlight for its own square); nothing is
    /// planned when that is the current height.
    /// </summary>
    private void PlanHeight(CharacterController mover, Vector2Int cell, AiHeightOption chosen, List<AiHeightOption> options, AiHeightChoice heights)
    {
        int current = mover.ElevationFeet;
        if (AiDecisionTrace.HasOpenTurn(mover))
            AiDecisionTrace.Record(mover, "Height", chosen.Feet.ToString(System.Globalization.CultureInfo.InvariantCulture),
                current.ToString(System.Globalization.CultureInfo.InvariantCulture), chosen.Value - options[0].Value,
                "(" + cell.x + "," + cell.y + ") " + AiHeightChoice.Describe(options)
                + (heights.MeleeOnly ? " melee-only" : string.Empty) + (heights.OutOfReachFeet >= 0 ? " clear=" + heights.OutOfReachFeet : string.Empty));
        if (chosen.Feet == current)
            return;
        _heightPlans[mover] = new HeightPlan { From = mover.GridPosition, FromFeet = current, Cell = cell, Feet = chosen.Feet, Round = _gameManager != null ? _gameManager.CurrentRound : 0 };
        Debug.Log($"[AI][Height] {mover.Stats.CharacterName} plans to end its move at ({cell.x},{cell.y}) {chosen.Feet} ft. ({chosen.Kind}; from {current} ft.): {AiHeightChoice.Describe(options)}");
    }

    /// <summary>
    /// Whether the move executor's flight search reaches <paramref name="cell"/> at <paramref name="feet"/> within
    /// <paramref name="budget"/>, provoking no more attacks of opportunity than the path the square was scored by
    /// (<paramref name="maxAoOs"/>): a climb into a foe's reach on the way is not priced by that path, so it is not taken. Of the
    /// creatures in <paramref name="seen"/>, or of everybody without it.
    /// </summary>
    private bool FlightReachable(CharacterController mover, Vector2Int cell, int feet, int budget, int maxAoOs, List<CharacterController> seen = null)
    {
        MovementService movement = _gameManager != null ? _gameManager.GetComponent<MovementService>() : null;
        if (movement == null)
            return false;
        AoOPathResult flight = movement.FindFlightPath(mover, cell, feet, budget, avoidThreats: false, suppressFirstSquareAoO: false, out FlightPlan plan, seen);
        return flight != null && flight.Path != null && plan != null && plan.Ok
            && (!flight.ProvokesAoOs || flight.ProvokedAoOs.Count <= maxAoOs);
    }

    /// <summary>
    /// Sets the height an AI move ends at from the plan its move choice made (batch 16 step 8, DC10): only for a move of the
    /// mover that made the plan, from where it stood then, to the square it chose, with no height of its own. The plan is
    /// read once. The PC's moves never come here (the AI move wrappers call it).
    /// </summary>
    internal void ApplyPlannedHeight(MoveRequest request)
    {
        if (request == null || request.Mover == null || request.DestinationElevationFeet.HasValue || !request.Destination.HasValue
            || request.IsWithdraw)
            return;
        if (!_heightPlans.TryGetValue(request.Mover, out HeightPlan plan))
            return;
        _heightPlans.Remove(request.Mover);
        if (_gameManager != null && plan.Round != _gameManager.CurrentRound)
            return;
        if (plan.From != request.Mover.GridPosition || plan.FromFeet != request.Mover.ElevationFeet || plan.Cell != request.Destination.Value)
            return;
        request.AtElevation(plan.Feet);
    }

    /// <summary>
    /// Whether a move of <paramref name="npc"/> to <paramref name="cell"/> is no move: no square, or its own square with no
    /// height change planned (a climb or dive in place is a move, batch 16 step 8).
    /// </summary>
    internal bool IsNoMove(CharacterController npc, SquareCell cell)
    {
        if (cell == null || npc == null)
            return true;
        if (cell.Coords != npc.GridPosition)
            return false;
        return !(_heightPlans.TryGetValue(npc, out HeightPlan plan) && plan.Cell == cell.Coords && plan.From == npc.GridPosition
                 && plan.FromFeet == npc.ElevationFeet && plan.Feet != npc.ElevationFeet);
    }

    /// <summary>The best square to withdraw to, away from <paramref name="dangerSource"/>; null too when the mover has no idea where the danger is.</summary>
    internal SquareCell EvaluateWithdrawRetreatDestination(CharacterController mover, Vector2Int? dangerSource)
    {
        if (mover == null || mover.Stats == null || _gameManager.Grid == null || !(dangerSource is Vector2Int danger))
            return null;

        int withdrawRange = Mathf.Max(0, _gameManager.GetWithdrawMoveRangeSquares(mover)); // speed for a Restricted Withdraw (PHB p.144)
        List<SquareCell> moveCells = _gameManager.Grid.GetCellsInRange(mover.GridPosition, withdrawRange);
        MoveSearch moves = _gameManager.OpenMoveSearch(mover, avoidThreats: false, maxRangeOverride: withdrawRange, suppressFirstSquareAoO: true, attackers: KnowledgeService.RulesRoster(mover));

        SquareCell bestCell = null;
        float bestScore = float.NegativeInfinity;

        for (int i = 0; i < moveCells.Count; i++)
        {
            SquareCell cell = moveCells[i];
            if (cell == null)
                continue;

            if (!_gameManager.Grid.CanPlaceCreature(cell.Coords, mover.GetVisualSquaresOccupied(), mover))
                continue;

            AoOPathResult pathResult = moves.FindPath(cell.Coords);

            if (pathResult == null || pathResult.Path == null || pathResult.Path.Count == 0)
                continue;

            int distance = SquareGridUtils.GetDistance(cell.Coords, danger);
            int provokes = pathResult.ProvokedAoOs != null ? pathResult.ProvokedAoOs.Count : 0;

            float score = distance * 3f;
            score -= provokes * 4f;
            score -= Mathf.Max(0, pathResult.Path.Count - withdrawRange) * 2f;

            if (score > bestScore)
            {
                bestScore = score;
                bestCell = cell;
            }
        }

        return bestCell;
    }

    /// <summary>
    /// The defender's choice after a failed trip against an AI-run <paramref name="defender"/> (PHB p.158,
    /// CMB-079): its profile's <see cref="AIProfile.ShouldCounterTrip"/>, or
    /// <see cref="AIProfile.DefaultShouldCounterTrip"/> without a profile. Asked by
    /// GameManager.HandleTripAftermath only when the rule allows the counter-trip.
    /// </summary>
    public bool ShouldCounterTrip(CharacterController defender, CharacterController tripper)
    {
        AIProfile profile = GetProfile(defender);
        bool tripBack = profile != null
            ? profile.ShouldCounterTrip(defender, tripper)
            : AIProfile.DefaultShouldCounterTrip(defender, tripper);
        Debug.Log($"[AI][CounterTrip] {defender?.Stats?.CharacterName ?? "<null>"} {(tripBack ? "trips back" : "declines to trip back")} against {tripper?.Stats?.CharacterName ?? "<null>"}.");
        return tripBack;
    }

    /// <summary>
    /// Whether the AI would replace <paramref name="npc"/>'s next attack step on <paramref name="target"/> with a maneuver
    /// or a coup de grace: DND35.AI.AiManeuverChooser.Decide (batch 14 step 9: the Role proposes, the scorer decides against
    /// the attack). A thin wrapper for the static suites; it executes nothing.
    /// </summary>
    public bool ShouldUseManeuver(CharacterController npc, CharacterController target)
        => DND35.AI.AiManeuverChooser.Decide(npc, target, GetProfile(npc)).UsesManeuver;

    /// <summary>
    /// Attack action whose melee steps the AI may each replace with a maneuver (CMB-102): before every
    /// step the maneuver choice runs (<see cref="CreateMeleeStepManeuverEvaluator"/>: a coup de grace,
    /// else the Role's proposal when its odds and value beat the attack it replaces, batch 14 step 9;
    /// AI-035, AI-060). Trip, disarm, sunder and grapple use that step at its BAB
    /// (ManeuverActionCost.ReplacesMeleeAttack); other maneuvers spend their own action and end it.
    /// </summary>
    private IEnumerator PerformMeleeAttackActionWithManeuvers(CharacterController npc, CharacterController target, AIProfile profile)
    {
        // A cleric's domain powers before the attack (batch 14 step 14, D7, C14; AIProfile.ChooseDomainPower): the feat of
        // strength (free) when not yet used, and the Death domain's touch, which takes the standard action in place of the
        // attack (a supernatural ability, PHB p.142, p.186) when its value beats the attack's. After the touch the move left
        // follows (D1), as after aid another.
        DomainPowerChoice domainPower = _gameManager.TryNPCDomainPowerForAI(npc, DomainPowerSite.MeleeAttack, target);
        if (domainPower == DomainPowerChoice.Death)
        {
            if (CombatEnded() || npc.Stats == null || !npc.CanTakeTurnActions())
                yield break;
            yield return CombatPacing.Wait(0.5f);
            if (!KeepsRoutineAfterAbility(npc))
                yield return _gameManager.StartCoroutine(UseMoveAfterStandardAction(npc, target, CombatStyle.Melee));
            yield break;
        }
        if (domainPower != DomainPowerChoice.None && (CombatEnded() || npc.Stats == null || !npc.CanTakeTurnActions()))
            yield break;

        // A feint before the attack (PHB p.155; a move action with Improved Feint, PHB p.95; CMB-102): an AI stopgap, by the
        // profile (AIProfile.ShouldFeint; by default a rogue with Improved Feint that makes one attack anyway). The feint is
        // the NPC row of the maneuver core (TryNPCSpecialAttackByTypeForAI, the PC's cost table).
        bool feint = profile != null ? profile.ShouldFeint(npc, target) : AIProfile.DefaultShouldFeint(npc, target);
        if (feint && _gameManager.TryNPCSpecialAttackByTypeForAI(npc, target, SpecialAttackType.Feint))
        {
            if (CombatEnded() || npc.IsDead || !npc.CanTakeTurnActions())
                yield break;
            yield return CombatPacing.Wait(0.3f);
        }

        // Whirlwind Attack (combat basics step 19, CMB-022, D3; PHB p.102): one attack on each opponent within reach, when
        // the sum beats the full attack by the margin (AiFeatAttackChoice), in place of the attack or full attack.
        AiFeatAttackChoice.Choice whirlwind = AiFeatAttackChoice.ChooseWhirlwind(_gameManager, npc);
        if (whirlwind != null)
        {
            var whirlwindOutcome = new ActionOutcome();
            yield return _gameManager.StartCoroutine(AiFeatAttackChoice.Run(_gameManager, npc, whirlwind, whirlwindOutcome));
            if (whirlwindOutcome.Performed || CombatEnded() || npc.Stats == null || !npc.CanTakeTurnActions())
                yield break;
        }

        yield return _gameManager.StartCoroutine(_gameManager.NPCPerformAttackForAI(
            npc,
            target,
            CreateMeleeStepManeuverEvaluator(profile)));
    }

    /// <summary>
    /// The per-step maneuver evaluation PerformMeleeAttackActionWithManeuvers hands to the NPC melee sequence
    /// (GameManager.RunAttackSequence through NPCPerformAttack): DND35.AI.AiManeuverChooser.Decide, then the chosen maneuver
    /// through the NPC executor. Inside the sequence's step hook (GameManager.ManeuverStepIntentForAI set) a maneuver
    /// replaces one step; called outside it (NPCPerformAttack's one try before a ranged or thrown sequence) it replaces the
    /// whole attack. Internal so the static suites can run the real evaluation through the loop.
    /// </summary>
    internal System.Func<CharacterController, CharacterController, bool> CreateMeleeStepManeuverEvaluator(AIProfile profile)
        => (actor, stepTarget) => TryExecuteChosenManeuver(actor, stepTarget, profile,
            wholeAttack: _gameManager == null || _gameManager.ManeuverStepIntentForAI == null);

    /// <summary>
    /// Batch 14 step 9 (AI-035, AI-060, AI-058, AI-025): the step's maneuver choice (DND35.AI.AiManeuverChooser.Decide: a
    /// coup de grace, else the Role's proposal when it beats the attack it replaces by its odds and value) and its execution
    /// (GameManager.TryNPCSpecialAttackByTypeForAI). True when a maneuver was made (its cost spent); false leaves the step an
    /// attack. No per-turn memory: the AI-060 stopgap (AIManeuverTurnMemory) is gone, so each step is decided again.
    /// </summary>
    private bool TryExecuteChosenManeuver(CharacterController npc, CharacterController target, AIProfile profile, bool wholeAttack)
    {
        if (npc == null || target == null || _gameManager == null)
            return false;

        // Only the choice is timed (inside Decide); the maneuver's execution stays outside every timing scope.
        DND35.AI.ManeuverDecision decision = DND35.AI.AiManeuverChooser.Decide(npc, target, profile, wholeAttack);
        SpecialAttackType? chosen = decision.Chosen;
        if (!chosen.HasValue)
            return false;
        if (_gameManager.TryNPCSpecialAttackByTypeForAI(npc, target, chosen.Value))
            return true;
        // The executor refused the decided maneuver (its cost, reach or own gate): the step stays an attack, and the decision
        // trace says so after the Decide row.
        DND35.AI.AiManeuverChooser.TraceRefused(npc, chosen.Value);
        return false;
    }

    /// <summary>
    /// Start/Complete Full-Round Action for an AI-run creature (combat basics step 22, CMB-278; PHB p.142;
    /// StartedFullRoundRules), on the same rules as the PC: a full-round action started last turn is completed with the
    /// action itself (the reload entry, the coup de grace maneuver on its foe, or the started spell among the creature's
    /// cast candidates, which the cast core charges a standard action); otherwise a creature limited to a single action
    /// (ActionEconomy.SingleActionOnly) starts, through the catalog's start entry, a coup de grace on an adjacent helpless
    /// foe when it takes coups de grace (<see cref="UsesCoupDeGrace"/>: the focus first) or the load of an unloaded heavy
    /// crossbow. The AI never starts a casting (AI-112), so the casting-completion branch below is not reachable yet: it
    /// serves a started casting once AI-112 lets the AI start one (no test drives it today). Sets <paramref name="acted"/>[0]
    /// when an action was taken; the caller paces the turn after it.
    /// </summary>
    private IEnumerator TryStartedFullRoundTurn(CharacterController npc, CharacterController focus, bool[] acted)
    {
        if (npc == null || npc.Actions == null || _gameManager == null || !npc.CanTakeTurnActions())
            yield break;

        StartedFullRoundAction pending = npc.StartedFullRound;
        if (pending != null)
        {
            if (!pending.CompletionTurnReached || !npc.Actions.HasStandardAction)
                yield break;
            switch (pending.Kind)
            {
                case StartedFullRoundKind.Reload:
                    if (StartedFullRoundRules.CompletesReload(npc, npc.GetEquippedMainWeapon()))
                    {
                        var reload = new ActionOutcome();
                        yield return _gameManager.StartCoroutine(_gameManager.RunAIAction(ActionContext.For(ActionIds.Reload, npc, ActorSource.AI), reload));
                        acted[0] = reload.Performed || reload.Spent != ActionCostType.NotAnAction;
                    }
                    break;
                case StartedFullRoundKind.CoupDeGrace:
                {
                    CharacterController on = StartedFullRoundRules.CompletableCoupDeGraceTarget(npc);
                    if (on != null && _gameManager.CanUseCoupDeGraceAttackOption(npc))
                        acted[0] = _gameManager.TryNPCSpecialAttackByTypeForAI(npc, on, SpecialAttackType.CoupDeGrace);
                    break;
                }
                default:
                {
                    string spellId = pending.Spell != null ? pending.Spell.SpellId : null;
                    acted[0] = spellId != null && TryExecuteSpellcastAction(npc, focus, s => s != null && s.SpellId == spellId);
                    if (acted[0] && _gameManager.ReadiedCastDeferred)
                        yield return _gameManager.WaitForDeferredReadiedCast();
                    break;
                }
            }
            yield break;
        }

        if (!npc.Actions.SingleActionOnly || !npc.Actions.HasStandardAction)
            yield break;
        StartFullRoundActionExecutor executor = ActionCatalog.Get(ActionIds.StartFullRound)?.Executor as StartFullRoundActionExecutor;
        if (executor == null || !executor.CanStart(npc).Ok)
            yield break;

        List<StartedFullRoundAction> candidates = StartedFullRoundRules.Candidates(npc);
        StartedFullRoundAction pick = null;
        if (UsesCoupDeGrace(npc))
        {
            List<CharacterController> known = _gameManager.CoupDeGraceTargetsForAI(npc);
            candidates.RemoveAll(c => c.Kind == StartedFullRoundKind.CoupDeGrace && !known.Contains(c.Target));
            pick = candidates.Find(c => c.Kind == StartedFullRoundKind.CoupDeGrace && c.Target == focus)
                ?? candidates.Find(c => c.Kind == StartedFullRoundKind.CoupDeGrace);
        }
        if (pick == null)
            pick = candidates.Find(c => c.Kind == StartedFullRoundKind.Reload);
        if (pick == null)
            yield break;

        ActionContext ctx = ActionContext.For(ActionIds.StartFullRound, npc, ActorSource.AI, pick.Target);
        ctx.Variant = pick.Variant;
        ctx.CoreRequest = pick;
        var start = new ActionOutcome();
        yield return _gameManager.StartCoroutine(_gameManager.RunAIAction(ctx, start));
        acted[0] = start.Performed;
    }

    /// <summary>
    /// Whether the AI-run <paramref name="npc"/> takes a coup de grace (PHB p.153) when the rules allow one: the one copy
    /// of the choice (batch 14 step 5 merged AIService.ShouldNPCUseCoupDeGrace and the test in
    /// GameManager.HasNPCCoupDeGraceOption). The definition's data override (CharacterController.EnemyUseCoupDeGraceOverride)
    /// wins, then the traits' vote (DND35.AI.Personality.AiBlend.UsesCoupDeGrace: a sadist insists at Normal difficulty
    /// and above, never on Easy, owner 2026-10-30), then the Role (AIProfile.ShouldUseCoupDeGrace; no profile: no). A
    /// choice only: the legality is the caller's (GameManager.CanUseCoupDeGraceAttackOption, or the adjacent helpless foes
    /// and the full-round action).
    /// </summary>
    internal static bool UsesCoupDeGrace(CharacterController npc)
    {
        if (npc == null)
            return false;

        bool? dataOverride = npc.EnemyUseCoupDeGraceOverride;
        AIProfile profile = GetProfile(npc);
        bool roleLegacy = !dataOverride.HasValue && profile != null && profile.ShouldUseCoupDeGrace(npc);
        return DND35.AI.Personality.AiBlend.UsesCoupDeGrace(npc, roleLegacy, dataOverride);
    }

    private static bool HasCastablePreparedSpells(CharacterController caster)
    {
        if (caster == null)
            return false;

        SpellcastingComponent spellcasting = caster.Spellcasting;
        return spellcasting != null && spellcasting.CanCastSpells && spellcasting.HasAnyCastablePreparedSpell();
    }

    private int GetBestAvailableSpellRangeInSquares(CharacterController caster, CharacterController target)
    {
        if (caster == null || caster.Stats == null)
            return 0;

        SpellData bestSpell = SelectSpell(caster, target);
        if (bestSpell == null)
            return 0;

        int rangeSquares = AiMetamagicPlanner.RangeSquaresFor(caster, bestSpell);
        return Mathf.Max(1, rangeSquares);
    }

    /// <summary>
    /// The turn's spell (batch 11 step 22): the castable spells ranked by score (<see cref="ScoreCastableSpells"/>, the
    /// order <see cref="SelectSpell"/> picks from), each with its best target among the casts the cast core would let
    /// through (<see cref="SelectBestSpellTarget"/>, GameManager.CheckLegalityForAI), are tried best first; a cast the
    /// NPC cast path refuses (TryNPCPerformSpellCastForAI false: nothing spent) passes to the next candidate, at most
    /// <see cref="AiSpellCandidates.MaxTries"/> tries (AI-063, single-target part). A spell too risky to cast while
    /// threatened (AISpellcastingStrategist.EvaluateDefensiveCasting) or with no legal target is skipped and costs no try.
    /// Since batch 11 step 25 (AI-001 area half) an area spell is a candidate too, aimed at the best placement its aim
    /// search found (AreaAimSearch, through the profile's ally sparing) and cast through the area resolve
    /// (GameManager.TryNPCPerformAreaSpellCastForAI), within the same cap; one with no legal, worthwhile placement is not
    /// a candidate. Since batch 11 step 27 a Summon Monster or Summon Nature's Ally is a candidate too, cast as a summon
    /// whose creature and square the AI decider picks (GameManager.TryNPCPerformSummonSpellCastForAI; SPL-091), Dimension
    /// Door is cast to escape when the caster is in danger, and a hostile melee touch spell whose foes are out of reach is
    /// cast and held when a foe can be reached this turn (GameManager.TryNPCHoldTouchChargeForAI; the move and the touch
    /// close the turn, ExecuteNPCTurn; SPL-115). Imbue with Spell Ability stays out (AISpellcastingStrategist.NeedsCasterChoiceAiCannotGive).
    /// Since batch 11 step 28 (AI-001) a candidate may carry the metamagic a spontaneous caster chose
    /// (AiMetamagicPlanner; SpellData.AiChosenMetamagic), which its legality probes and its cast take with it; the cap is
    /// the same.
    /// </summary>
    /// <param name="allow">Optional filter on the candidate spells (the melee routines' cast-first gate, AIProfile.IsCastFirstCandidate; a healer's patient); null allows all.</param>
    /// <param name="minScore">A candidate must score above this to be chosen; never below doing nothing (0, AISpellcastingStrategist.DoingNothingScore; batch 15 step 12, AI-069).</param>
    private bool TryExecuteSpellcastAction(CharacterController caster, CharacterController fallbackTarget,
        Func<SpellData, bool> allow = null, float minScore = float.NegativeInfinity)
    {
        if (_gameManager == null || caster == null || caster.Stats == null)
            return false;

        if (!caster.Actions.HasStandardAction)
            return false;

        // A casting class or a usable spell-like ability (batch 16 step 16, F3).
        if (!AiSpellLikeCandidates.CanCastAnything(caster))
            return false;

        SpellcastingComponent spellcasting = caster.Spellcasting;
        List<SpellData> castableSpells = spellcasting != null ? spellcasting.GetCastablePreparedSpells() : null;
        int castableCount = castableSpells != null ? castableSpells.Count : 0;

        // The terms of each score (the turn's general cast only), so the readied counterspell is weighed on the outcome scale.
        var terms = allow == null ? new Dictionary<SpellData, SpellScoreTerms>() : null;
        List<AiScoredSpell> scored = ScoreCastableSpells(caster, fallbackTarget, allow, minScore, logAreaSkips: true, collectTerms: terms);

        // A readied counterspell worth more than the creature's best alternative (combat basics step 17, D3, SPL-047): the
        // turn's general cast only (no candidate filter), never while grappling (PHB p.156: Ready is no grapple action). The
        // alternative is in expected hit points (AI-101's scale): the first cast the walk would try, by its outcome terms
        // (SpellScoreTerms.OutcomeValue, as BestSpellValueThisTurn), the caller's floor, and one weapon attack on the target
        // when it is in reach or range now; scored only once a counterspell has any worth.
        if (allow == null && !caster.IsGrappling()
            && TryAIReadyCounterspell(caster, () => CounterspellAlternativeValue(caster, fallbackTarget, scored, terms, minScore)))
            return true;

        if (scored.Count == 0)
        {
            Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} has no castable spell choice. castablePrepared={castableCount}");
            return false;
        }

        bool casted = AiSpellCandidates.TryInOrder(RankedSpellCandidates(caster, fallbackTarget, scored), AiSpellCandidates.MaxTries, candidate =>
        {
            SpellData spell = candidate.Spell;
            if (AiItemCastCandidates.IsItemCandidate(spell))
            {
                // A scroll or wand (batch 15 step 16, AI-009; R13): the catalog's use-item entry, the PC's Use Item rule,
                // at the target or the area's aim (GameManager.TryNPCUseItemCastForAI).
                ItemData item = spell.AiItemSource.Item;
                string at = candidate.Placement != null ? candidate.Placement.ToString()
                    : candidate.Target != null && candidate.Target.Stats != null ? candidate.Target.Stats.CharacterName : "itself";
                Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} evaluating {spell.Name} from {item.Name} at {at}, castablePrepared={castableCount}");
                if (!_gameManager.TryNPCUseItemCastForAI(caster, spell, candidate.Target, candidate.Placement, out bool drawSpent))
                {
                    Debug.Log(drawSpent
                        ? $"[AI][Spell] {caster.Stats.CharacterName} failed to use {item.Name} (refused; the move action that drew or retrieved it is spent); trying the next candidate."
                        : $"[AI][Spell] {caster.Stats.CharacterName} failed to use {item.Name} (refused, nothing spent); trying the next candidate.");
                    return false;
                }
                Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} uses {item.Name} ({spell.Name}) at {at}");
                return true;
            }
            if (candidate.Kind == AiSpellCastKind.Summon)
            {
                // A summon (batch 11 step 27, SPL-091): the AI decider picks the creature and its square; the same Summon
                // resolve as a PC's.
                Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} evaluating {spell.Name} as a summon, castablePrepared={castableCount}");
                if (!_gameManager.WithReadiedCastDeferral(() => _gameManager.TryNPCPerformSummonSpellCastForAI(caster, spell)))
                {
                    Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} failed to cast {spell.Name} (refused, nothing spent); trying the next candidate.");
                    return false;
                }
                Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} casts {spell.Name}");
                return true;
            }

            if (candidate.Kind == AiSpellCastKind.HoldCharge)
            {
                // A melee touch spell at a foe out of reach (batch 11 step 27, SPL-115): cast it and hold the charge, then
                // move into reach and touch at the turn's end (ExecuteNPCTurn), when the foe can be reached this turn.
                CharacterController holdTarget = candidate.Target;
                if (AiCastDecider.TouchDeliveryFor(_gameManager, caster, holdTarget, spell) != CastTouchDelivery.HoldCharge)
                    return false;
                Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} evaluating {spell.Name} to hold its charge for {holdTarget.Stats.CharacterName}, castablePrepared={castableCount}");
                if (!_gameManager.TryNPCHoldTouchChargeForAI(caster, spell))
                {
                    Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} failed to hold {spell.Name} (refused, nothing spent); trying the next candidate.");
                    return false;
                }
                if (caster.Spellcasting != null && caster.Spellcasting.HasHeldTouchCharge)
                    _heldChargePlans[caster] = holdTarget;
                Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} holds the charge of {spell.Name} to touch {holdTarget.Stats.CharacterName}");
                return true;
            }

            if (candidate.Placement != null)
            {
                // An area the AI aimed (batch 11 step 25): the same cast core as a PC's area cast.
                AreaPlacement aim = candidate.Placement;
                Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} evaluating {AiMetamagicPlanner.Describe(spell)} as an area at {aim}, castablePrepared={castableCount}");
                if (!_gameManager.WithReadiedCastDeferral(() => _gameManager.TryNPCPerformAreaSpellCastForAI(caster, spell, aim)))
                {
                    Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} failed to cast {spell.Name} at {aim} (refused, nothing spent); trying the next candidate.");
                    return false;
                }
                Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} casts {AiMetamagicPlanner.Describe(spell)} at {aim}");
                return true;
            }

            CharacterController spellTarget = candidate.Target;
            if (AiSpellLikeCandidates.IsSpellLikeCandidate(spell))
                Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} weighs its spell-like ability {AiSpellLikeCandidates.Describe(caster, spell)}");
            int targetDistance = CasterLevelRules.DistanceToTarget(caster, spellTarget);
            int spellRange = Mathf.Max(1, AiMetamagicPlanner.RangeSquaresFor(caster, spell));
            bool isAllyTargeted = AISpellcastingStrategist.IsAllyTargetedSpell(spell);
            string targetRelation = isAllyTargeted ? "ally" : "enemy";
            Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} evaluating {AiMetamagicPlanner.Describe(spell)}: target={spellTarget.Stats.CharacterName} ({targetRelation}), distance={targetDistance}, range={spellRange}, castablePrepared={castableCount}");

            if (!_gameManager.WithReadiedCastDeferral(() => _gameManager.TryNPCPerformSpellCastForAI(caster, spellTarget, spell)))
            {
                Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} failed to cast {spell.Name} on {spellTarget.Stats.CharacterName} (refused, nothing spent); trying the next candidate.");
                return false;
            }

            Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} casts {AiMetamagicPlanner.Describe(spell)} on {spellTarget.Stats.CharacterName}");
            return true;
        }, out int tries);

        if (!casted)
            Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} cast no spell ({tries} tried of {scored.Count} scored).");
        return casted;
    }

    /// <summary>
    /// The (spell, target) candidates of <paramref name="scored"/> in rank order, built as the walk asks for them: a spell
    /// too risky to cast while threatened, or with no legal target, is left out (with a log line).
    /// </summary>
    private IEnumerable<AiSpellCandidate> RankedSpellCandidates(CharacterController caster, CharacterController fallbackTarget, List<AiScoredSpell> scored)
        // Each step of the walk is timed (batch 14 step 1); the consumer's cast between two candidates is not.
        => AiDecisionTimer.Timed(RankedSpellCandidatesBody(caster, fallbackTarget, scored), AiTimeBucket.Spell, caster);

    private IEnumerable<AiSpellCandidate> RankedSpellCandidatesBody(CharacterController caster, CharacterController fallbackTarget, List<AiScoredSpell> scored)
    {
        List<CharacterController> allCombatants = KnowledgeService.KnownTo(caster);
        for (int i = 0; i < scored.Count; i++)
        {
            SpellData spell = scored[i].Spell;

            // ── T1.3: Defensive casting awareness ──
            int defensiveResult = AISpellcastingStrategist.EvaluateDefensiveCasting(caster, spell, allCombatants);
            if (defensiveResult == 0)
            {
                Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} can't safely cast {spell.Name} while threatened; it looks further down its list.");
                continue;
            }
            if (defensiveResult == 1)
                Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} will cast {spell.Name} defensively (threatened in melee).");

            // An area spell carries the placement its search found (ScoreCastableSpells; batch 11 step 25).
            if (scored[i].Placement != null)
            {
                yield return new AiSpellCandidate(spell, null, scored[i].Score, scored[i].Placement);
                continue;
            }

            // A summon has no target: the AI decider places its creature (batch 11 step 27).
            if (scored[i].Summon)
            {
                yield return new AiSpellCandidate(spell, null, scored[i].Score, null, AiSpellCastKind.Summon);
                continue;
            }

            // A spell-like ability that affects only its user ("self only") is aimed at the user alone: the cast core refuses
            // any other target for every caster (SpellLikeAbilityRules.TargetRefusal, SPL-364), so the AI only chooses inside
            // that rule; when the core refuses the self-cast too it is no candidate this turn (batch 16 step 16).
            CharacterController spellTarget = AiSpellLikeCandidates.IsSelfOnly(caster, spell)
                ? (_gameManager.CheckLegalityForAI(caster, caster, spell).Kind != CastOutcomeKind.Refused ? caster : null)
                : SelectBestSpellTarget(caster, spell, fallbackTarget);
            if (spellTarget == null && AiSpellLikeCandidates.IsSelfOnly(caster, spell))
            {
                Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} selected its self-only {spell.Name} but cannot cast it on itself now.");
                continue;
            }
            if (spellTarget == null && AiItemCastCandidates.IsItemCandidate(spell))
            {
                // An item's spell is cast at a target in reach now; its charge is not held (batch 15 step 16).
                Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} selected {spell.Name} from {spell.AiItemSource.Item.Name} but found no legal target.");
                continue;
            }
            if (spellTarget == null)
            {
                // A hostile melee touch spell with every foe out of reach (batch 11 step 27, SPL-115): cast it and hold the
                // charge when a foe can be reached with a move this turn (AiCastDecider.TouchDeliveryFor).
                CharacterController holdTarget = SelectHoldChargeTarget(caster, spell, fallbackTarget);
                if (holdTarget != null)
                {
                    yield return new AiSpellCandidate(spell, holdTarget, scored[i].Score, null, AiSpellCastKind.HoldCharge);
                    continue;
                }

                int rangeSquares = Mathf.Max(1, AiMetamagicPlanner.RangeSquaresFor(caster, spell));
                Debug.Log($"[AI][Spell] {caster.Stats.CharacterName} selected {spell.Name} but found no legal target ({rangeSquares} squares).");
                continue;
            }

            yield return new AiSpellCandidate(spell, spellTarget, scored[i].Score);
        }
    }

    /// <summary>
    /// The foe a hostile melee touch spell would be held for (batch 11 step 27, SPL-115): a living foe (team allegiance)
    /// the spell may touch but that is out of reach now (the cast core's legality on the NPC cast refuses it only as
    /// "out-of-range"), that the caster can reach with a move this turn (AiCastDecider.TouchDeliveryFor answers
    /// HoldCharge), and for which the hold itself is legal (GameManager.CheckHoldLegalityForAI): <paramref name="preferred"/>
    /// when it qualifies, else the nearest. Null otherwise, and null for a cast that takes the full round (a spontaneous
    /// metamagic candidate, PHB p.88), which leaves no move to approach with.
    /// </summary>
    private CharacterController SelectHoldChargeTarget(CharacterController caster, SpellData spell, CharacterController preferred)
    {
        if (_gameManager == null || caster == null || spell == null || !spell.IsMeleeTouchSpell()
            || !AISpellcastingStrategist.IsEnemyTargetedSpell(spell) || AISpellcastingStrategist.IsAllyTargetedSpell(spell))
            return null;
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Spell, caster);
        if (!AiLegal.CanMoveNow(caster, _gameManager))
            return null;
        // An inflict spell meant for the healer's undead patient (AISpellcastingStrategist.SelectBestSpellTarget; batch 15
        // step 13, AI-062) is not held for a foe: the healer's approach reaches the patient instead.
        if (preferred != null && preferred.Stats != null && !TeamUtility.IsEnemy(caster, preferred)
            && SpellDiceRules.RestoresHitPointsTo(spell, preferred.Stats))
            return null;
        // The cast must leave the move that approaches (PHB p.141: the move comes before, between or after the cast and
        // the touch): a spontaneous metamagic cast takes the full round (PHB p.88), so no hold is planned for it (batch 11
        // step 28 review); the plain spell's candidate still is.
        if (CastActionRules.CastingAction(spell, SpellCastRequest.AiMetamagicFor(spell), SpellCastRequest.AiSourceFor(caster, spell)) == CastActionCost.FullRound)
            return null;
        if (_gameManager.CheckHoldLegalityForAI(caster, spell).Kind == CastOutcomeKind.Refused)
            return null;

        CharacterController best = null;
        int bestDistance = int.MaxValue;
        foreach (CharacterController c in KnowledgeService.KnownTo(caster))
        {
            if (c == null || c == caster || c.Stats == null || c.Stats.IsDead || !TeamUtility.IsEnemy(caster, c))
                continue;
            // A foe the spell is worth landing on (not an undead an inflict spell would heal; IsWorthwhileSpellTarget) and
            // whose square the caster knows (batch 17 step 3).
            if (!AISpellcastingStrategist.IsWorthwhileSpellTarget(caster, spell, c, _gameManager)
                || !AISpellcastingStrategist.CanFindSpellTarget(caster, c, spell))
                continue;
            CastOutcome legality = _gameManager.CheckLegalityForAI(caster, c, spell);
            if (legality.Kind != CastOutcomeKind.Refused || legality.Reason != "out-of-range")
                continue;
            if (AiCastDecider.TouchDeliveryFor(_gameManager, caster, c, spell) != CastTouchDelivery.HoldCharge)
                continue;
            if (c == preferred)
                return c;
            int distance = KnownPlace.CastDistance(caster, c);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = c;
            }
        }
        return best;
    }

    /// <summary>
    /// Delivers <paramref name="npc"/>'s held touch charge (batch 11 step 27, SPL-115; PHB p.141), at the PC's cost (batch 12
    /// step 18, SPL-156: the delivery's legality refuses a touch the creature has no attack or standard action left for);
    /// the target is the creature the charge may touch (the delivery's legality, GameManager.CheckDeliveryLegalityForAI)
    /// within reach, <paramref name="preferred"/> first, else the one with the fewest hit points (a hostile spell's foes, a
    /// helpful spell's hurt allies); with none in reach and a move action left, the first such creature (preferred, then
    /// nearest) a move reaches (GameManager.FindTouchApproachSquareForAI), after moving beside it. Then the delivery
    /// request (GameManager.TryNPCDeliverHeldChargeForAI), the PC's Discharge path with the AI decider. A miss keeps the charge.
    /// </summary>
    private IEnumerator TryDeliverHeldChargeTurn(CharacterController npc, CharacterController preferred)
    {
        SpellcastingComponent sc = npc != null ? npc.Spellcasting : null;
        if (_gameManager == null || sc == null || !sc.HasHeldTouchCharge || sc.HeldTouchSpell == null || CombatEnded())
            yield break;
        SpellData held = sc.HeldTouchSpell;
        bool hostile = !AISpellcastingStrategist.IsAllyTargetedSpell(held);
        CharacterController target = null;
        int bestHp = int.MaxValue;
        var reachable = new List<CharacterController>();
        foreach (CharacterController c in KnowledgeService.KnownTo(npc))
        {
            if (c == null || c.Stats == null || c.Stats.IsDead)
                continue;
            bool sideOk = hostile ? TeamUtility.IsEnemy(npc, c) : (c == npc || TeamUtility.IsAlly(npc, c)) && TargetNumbers.CurrentHitPoints(npc, c) < TargetNumbers.MaxHitPoints(npc, c);
            if (!sideOk)
                continue;
            // Only a creature the spell is worth landing on (an inflict spell not on an undead foe, a cure not on an undead
            // ally; AISpellcastingStrategist.IsWorthwhileSpellTarget, the single-target choice's tests).
            if (!AISpellcastingStrategist.IsWorthwhileSpellTarget(npc, held, c, _gameManager))
                continue;
            // A foe whose square it knows (batch 17 step 3: the rule lets a touch land on a creature the caster does not see).
            if (hostile && !AISpellcastingStrategist.CanFindSpellTarget(npc, c, held))
                continue;
            CastOutcome legality = _gameManager.CheckDeliveryLegalityForAI(npc, c);
            if (legality.Kind != CastOutcomeKind.Refused)
            {
                if (c == preferred)
                {
                    target = c;
                    bestHp = int.MinValue;
                }
                else if (TargetNumbers.CurrentHitPoints(npc, c) < bestHp)
                {
                    target = c;
                    bestHp = TargetNumbers.CurrentHitPoints(npc, c);
                }
            }
            else if (legality.Reason == "out-of-range")
            {
                reachable.Add(c);
            }
        }

        if (target == null && AiLegal.CanMoveNow(npc, _gameManager) && reachable.Count > 0)
        {
            reachable.Sort((a, b) =>
            {
                if (a == preferred) return -1;
                if (b == preferred) return 1;
                return KnownPlace.CastDistance(npc, a).CompareTo(KnownPlace.CastDistance(npc, b));
            });
            for (int i = 0; i < reachable.Count && target == null; i++)
            {
                Vector2Int? approach = _gameManager.FindTouchApproachSquareForAI(npc, reachable[i]);
                if (!approach.HasValue)
                    continue;
                CharacterController candidate = reachable[i];
                // The executor spends the move before the first step (D3, batch 13 step 10) and shows the line only then.
                var touchMove = new MoveAttempt();
                yield return _gameManager.StartCoroutine(
                    _gameManager.MoveCharacterAlongComputedPathForAI(MoveRequest.ForAI(npc, approach.Value, _gameManager.GetPlayerMoveSecondsPerStepForAI(), MoveSpend.MoveAction, touchMove)
                        .LoggingOnStart(CombatLogHelper.Info("✋", $"{npc.Stats.CharacterName} moves to touch {candidate.Stats.CharacterName} with the held {held.Name}."))));
                if (CombatEnded() || ThreatSystem.IsMoverIncapacitated(npc))
                    yield break; // dropped by an attack of opportunity on the way (CMB-073)
                if (touchMove.Refused)
                {
                    // Refused before the first step, nothing spent (D3): with no path the next creature in reach is tried;
                    // a legality refusal (logged) refuses every move this turn.
                    if (touchMove.NoPath)
                        continue;
                    yield break;
                }
                target = candidate;
            }
        }

        if (target == null)
        {
            Debug.Log($"[AI][Spell] {npc.Stats.CharacterName} holds {held.Name} but has no creature to touch this turn.");
            yield break;
        }
        if (!sc.HasHeldTouchCharge || target.Stats == null || target.Stats.IsDead
            || _gameManager.CheckDeliveryLegalityForAI(npc, target).Kind == CastOutcomeKind.Refused)
            yield break;

        Debug.Log($"[AI][Spell] {npc.Stats.CharacterName} delivers the held {held.Name} to {target.Stats.CharacterName}");
        // Through the catalog's deliver-held-charge entry (batch 13 step 6), whose executor runs TryNPCDeliverHeldChargeForAI.
        _gameManager.RunAIActionNow(ActionContext.For(ActionIds.DeliverHeldCharge, npc, ActorSource.AI, target));
        yield return CombatPacing.Wait(0.5f);
    }

    private CharacterController SelectBestSpellTarget(CharacterController caster, SpellData spell, CharacterController fallbackTarget)
    {
        if (_gameManager == null || caster == null || spell == null)
            return fallbackTarget;

        List<CharacterController> allCombatants = KnowledgeService.KnownTo(caster);
        if (allCombatants == null || allCombatants.Count == 0)
            return fallbackTarget;

        // ── T1.1: Use comprehensive target selection (supports allies AND enemies) ──
        return AISpellcastingStrategist.SelectBestSpellTarget(
            caster, spell, fallbackTarget, allCombatants, _gameManager);
    }

    /// <summary>The "AI:MagicMissileOnly" switch, translated from the creature's control tag at spawn (CharacterController.AIControl; batch 13 step 7).</summary>
    private static bool IsMagicMissileOnlyCaster(CharacterController caster)
        => caster != null && (caster.AIControl & DND35.AI.Knowledge.AIControlFlags.MagicMissileOnly) != 0;

    /// <summary>
    /// A castable spell and its score (<see cref="ScoreCastableSpells"/>), with the aim of an area spell (batch 11 step 25).
    /// </summary>
    private readonly struct AiScoredSpell
    {
        public readonly SpellData Spell;
        public readonly float Score;
        public readonly AreaPlacement Placement;

        /// <summary>A Summon Monster or Summon Nature's Ally the AI can place (batch 11 step 27).</summary>
        public readonly bool Summon;

        public AiScoredSpell(SpellData spell, float score, AreaPlacement placement = null, bool summon = false)
        {
            Spell = spell;
            Score = score;
            Placement = placement;
            Summon = summon;
        }
    }

    /// <summary>
    /// The aim the AI would cast area spell <paramref name="spell"/> at (batch 11 step 25, AI-001 area half), or null, and
    /// then the spell is no candidate (no fallback): a choice the AI decider cannot make (a wall's ends, a swarm's square;
    /// ICastDecider.CanFill), no worthwhile placement (AreaAimSearch, through <paramref name="profile"/>'s ally sparing
    /// when it has one, SpellcasterAIProfile.FindAreaPlacement), or a placement the cast core's Legality refuses
    /// (GameManager.CheckAreaLegalityForAI: the origin's range and line of effect, the NPC caster tests, the metamagic,
    /// the casting action, Silence and the components). The search runs on the clone the cast will use (its metamagic
    /// applied), which comes back in <paramref name="castSpell"/> so the spell is scored on the same footprint (batch 11
    /// step 25 review). The skip lines are logged only when <paramref name="log"/> (the cast's own walk, not every planning
    /// call of SelectSpell).
    /// </summary>
    private AreaPlacement FindAreaPlacementForAI(CharacterController caster, SpellData spell, SpellcasterAIProfile profile,
        List<CharacterController> allCombatants, bool log, out SpellData castSpell)
    {
        castSpell = null;
        if (_gameManager == null || caster == null || spell == null)
            return null;
        SpellCastRequest probe = _gameManager.BuildAiAreaRequest(caster, spell, null, null);
        castSpell = probe.Spell;
        // A scroll's or wand's area (batch 15 step 16): the probe's clone is scored, so it keeps the item's source.
        if (castSpell != null && AiItemCastCandidates.IsItemCandidate(spell))
        {
            castSpell.AiItemSource = spell.AiItemSource;
            castSpell.AiItemMetamagic = spell.AiItemMetamagic;
        }
        // A spell-like ability's area (batch 16 step 16): the probe's clone keeps the ability's source, so the search, the
        // scoring and the aim's range read its caster level.
        if (castSpell != null && AiSpellLikeCandidates.IsSpellLikeCandidate(spell))
            castSpell.AiSpellLikeSource = spell.AiSpellLikeSource;
        if (probe.Decider != null && !probe.Decider.CanFill(probe))
        {
            if (log)
                Debug.Log($"[AI][Spell] {caster.Stats.CharacterName}: skips {spell.Name}, whose choices the AI cannot make yet (choices-incomplete).");
            return null;
        }
        AreaPlacement placement = profile != null
            ? profile.FindAreaPlacement(probe.Spell, caster, allCombatants, _gameManager)
            : AreaAimSearch.FindBest(probe.Spell, caster, allCombatants, _gameManager.Grid);
        if (placement == null)
        {
            if (log)
                Debug.Log($"[AI][Spell] {caster.Stats.CharacterName}: no worthwhile aim for {spell.Name}; it is not a candidate.");
            return null;
        }
        CastOutcome legality = _gameManager.CheckAreaLegalityForAI(caster, spell, placement);
        if (legality.Kind == CastOutcomeKind.Refused)
        {
            if (log)
                Debug.Log($"[AI][Spell] {caster.Stats.CharacterName}: the aim of {spell.Name} at {placement} is refused ({legality.Reason}).");
            return null;
        }
        return placement;
    }

    /// <summary>
    /// The highest-scoring castable spell, or null: the first of <see cref="ScoreCastableSpells"/>. The AI's planning reads
    /// it (the spell it would cast, also to size an approach before the caster is in range), so it tests no target or
    /// range; the cast itself picks among legal (spell, target) pairs (<see cref="TryExecuteSpellcastAction"/>).
    /// <paramref name="allow"/> filters the candidates and a candidate must score above <paramref name="minScore"/>
    /// (the dragon passes the larger of its breath and melee values as the floor, batch 15 step 14, AI-037); every
    /// candidate must score above doing nothing (0) in
    /// any case (batch 15 step 12, AI-069).
    /// </summary>
    public SpellData SelectSpell(CharacterController caster, CharacterController target,
        Func<SpellData, bool> allow = null, float minScore = float.NegativeInfinity)
    {
        List<AiScoredSpell> scored = ScoreCastableSpells(caster, target, allow, minScore);
        return scored.Count > 0 ? scored[0].Spell : null;
    }

    /// <summary>
    /// The value of <paramref name="caster"/>'s best castable spell this turn in expected hit points, aimed by default at
    /// <paramref name="target"/>, and its name; 0 and null when it has no standard action, no castable spell with a legal
    /// target or aim, or none worth more than doing nothing. The spell is the first candidate of the cast walk
    /// (<see cref="RankedSpellCandidates"/> over <see cref="ScoreCastableSpells"/>, ranked by the full score as the walk
    /// ranks it), among those every routine's cast step takes (AIProfile.IsCastFirstCandidate: no Utility, Divination or
    /// out-of-combat spell, the melee routines' gate, which the ranged and caster routines' wider walk includes). Its value
    /// is its outcome terms only (SpellScoreTerms.OutcomeValue: the effect, finish, escape, threatened and the other
    /// hit-point terms, without the profile's and the strategist's preference terms such as school and single), so it is
    /// on the same footing as a potion's healing. The potion trigger weighs its drink against it
    /// (AiConsumableChooser.ChooseDrink, batch 15 follow-up, AI-101: the wizard in danger casts Dimension Door, valued by
    /// AISpellcastingStrategist.GetEscapeScore, rather than drink; a 1d3 Ray of Frost does not outweigh a potion).
    /// <para>The probe approximates the routine's cast step; it does not run the routine. A dragon too close to cast
    /// (DragonAIProfile.IsTooCloseForCasting) has no spell here, as in ExecuteDragonTurn. Known gaps (AI-098): the branches
    /// that run between the potion branch and the cast step (a held charge's delivery, bardic music, maintaining
    /// concentration, wild shape), the defensive melee routine's withdrawal below 30% before its cast step, a ranged
    /// routine whose target is not visible, and a routine that aims at another foe than <paramref name="target"/> can still
    /// leave a creature that declined the drink without the spell. An AI choice, no rule.</para>
    /// </summary>
    internal float BestSpellValueThisTurn(CharacterController caster, CharacterController target, out string spellName)
    {
        spellName = null;
        // A casting class or a usable spell-like ability (batch 16 step 16): the potion trigger weighs an SLA too.
        if (_gameManager == null || caster == null || caster.Stats == null || !AiSpellLikeCandidates.CanCastAnything(caster)
            || caster.Actions == null || !caster.Actions.HasStandardAction)
            return 0f;
        List<CharacterController> allCombatants = KnowledgeService.KnownTo(caster);
        // The dragon routine casts nothing while too close (ExecuteDragonTurn's gate), so no spell outweighs its drink then.
        if (GetProfile(caster) is DragonAIProfile dragon && dragon.IsTooCloseForCasting(caster, allCombatants, _gameManager))
            return 0f;
        var terms = new Dictionary<SpellData, SpellScoreTerms>();
        List<AiScoredSpell> scored = ScoreCastableSpells(caster, target, AIProfile.IsCastFirstCandidate, 0f, false, terms);
        if (scored.Count == 0)
            return 0f;
        // The first candidate the cast walk would try (RankedSpellCandidates: a legal target, an aim, a summon or a held
        // charge, and not too risky to cast while threatened), so a spell with nobody to cast it at outweighs nothing.
        foreach (AiSpellCandidate candidate in RankedSpellCandidates(caster, target, scored))
        {
            if (candidate.Spell == null)
                continue;
            spellName = candidate.Spell.Name;
            terms.TryGetValue(candidate.Spell, out SpellScoreTerms t);
            return SpellScoreTerms.OutcomeValue(candidate.Score, t);
        }
        return 0f;
    }

    /// <summary>
    /// The castable spells the AI would consider, each with its score (the profile's ScoreSpell, else
    /// AISpellcastingStrategist.ScoreSpellComprehensive), best first; equal scores keep the spell list's order, so the
    /// first is the spell the old single pick chose. Left out: a spell <paramref name="allow"/> refuses, one scoring
    /// <paramref name="minScore"/> or less or not above doing nothing (0 expected hit points, AISpellcastingStrategist.DoingNothingScore;
    /// batch 15 step 12, AI-069: every score is in expected hit points, AttackValue's unit), one with no modelled
    /// combat effect (AISpellcastingStrategist.HasNoModelledCombatEffect: placeholders, Light, Detect Magic
    /// and the like; SPL-135, AI-069) or a choice the AI cannot give
    /// (Imbue with Spell Ability, AI-071), Dimension Door out of danger (batch 11 step 27), a summon the AI cannot place
    /// (GameManager.CheckSummonLegalityForAI; Summon Swarm, AI-071), a buff already running, one the cast core's caster tests refuse
    /// (GameManager.CheckCasterLegalityForAI: the metamagic, the casting action, Silence, the components; batch 11
    /// step 22, the same CheckLegality the cast runs), and an area spell with no legal, worthwhile aim
    /// (<see cref="FindAreaPlacementForAI"/>, batch 11 step 25), whose aim is kept with its score. An area spell is scored
    /// on the clone its cast uses (a prepared metamagic slot's metamagic applied), the one its aim was searched on.
    /// Since batch 11 step 28 (AI-001) the candidates also include a spontaneous caster's metamagic choices
    /// (AiMetamagicPlanner.SpontaneousCandidates: each known spell with each metamagic feat the rules let it apply now),
    /// and every candidate's metamagic, chosen or prepared, adds AiMetamagicPlanner.Value to its score (what Empower,
    /// Maximize, Extend, Heighten or Quicken gains, less a spontaneous choice's higher spell per day and full-round action).
    /// <paramref name="logAreaSkips"/>: log why an area spell is no candidate (the cast's walk only).
    /// </summary>
    private List<AiScoredSpell> ScoreCastableSpells(CharacterController caster, CharacterController target,
        Func<SpellData, bool> allow, float minScore, bool logAreaSkips = false, Dictionary<SpellData, SpellScoreTerms> collectTerms = null)
    {
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Spell, caster);
        var result = new List<AiScoredSpell>();
        if (caster == null || caster.Stats == null)
            return result;

        // A creature with no spellcasting may still use its spell-like abilities (batch 16 step 16, F3: an SLA-only creature
        // such as an imp has no SpellcastingComponent); the slots' and the items' candidates need a caster that can cast.
        SpellcastingComponent spellcasting = caster.Spellcasting;
        bool slotsUsable = spellcasting != null && spellcasting.CanCastSpells;
        if (!slotsUsable && !SpellLikeAbilityRules.HasUsable(caster))
            return result;

        // No plain spell left can still leave a spontaneous metamagic one (a 1st-level spell known, only 3rd-level spells
        // per day left: an empowered cast spends one, PHB p.88), so an empty list does not end the choice here.
        List<SpellData> castable = slotsUsable ? spellcasting.GetCastablePreparedSpells() ?? new List<SpellData>() : new List<SpellData>();

        if (slotsUsable && IsMagicMissileOnlyCaster(caster))
        {
            for (int i = 0; i < castable.Count; i++)
            {
                SpellData spell = castable[i];
                if (spell != null && string.Equals(spell.SpellId, SpellNames.MAGIC_MISSILE, StringComparison.OrdinalIgnoreCase))
                {
                    result.Add(new AiScoredSpell(spell, 0f));
                    break;
                }
            }

            return result;
        }

        AIProfile profile = GetProfile(caster);
        SpellcasterAIProfile spellcasterProfile = profile as SpellcasterAIProfile;

        List<CharacterController> allCombatants = _gameManager != null
            ? KnowledgeService.KnownTo(caster)
            : new List<CharacterController>();
        bool traceTerms = logAreaSkips && AiDecisionTrace.Enabled && AiDecisionTrace.HasOpenTurn(caster);
        var termsBySpell = new Dictionary<SpellData, SpellScoreTerms>();

        // The metamagic dimension (batch 11 step 28, AI-001): a spontaneous caster's known spells with each metamagic feat
        // it may apply now (AiMetamagicPlanner.SpontaneousCandidates, each a clone carrying its choice), after the plain
        // and prepared candidates, so an equal score keeps the plain spell first. Each passes the same tests below.
        var candidates = new List<SpellData>(castable);
        candidates.AddRange(AiMetamagicPlanner.SpontaneousCandidates(caster, allCombatants));
        // A cleric's spontaneous conversion (PHB p.32; CHR-070, batch 12 step 24): a cure or inflict spell it has not
        // prepared, cast by giving up a prepared spell (AiConversionPlanner), after the prepared and metamagic candidates;
        // a druid's summon nature's ally the same way (PHB p.35; batch 15 step 7, SPL-108).
        candidates.AddRange(AiConversionPlanner.Candidates(caster, castable));
        // The scrolls and wands it can use now (batch 15 step 16, AI-009; R13): each a clone of the item's spell at the
        // item's caster level carrying the item's source (SpellData.AiItemSource), at most AiItemCastCandidates.MaxItemCandidates,
        // after the slots' candidates, so an equal score keeps the slot's spell first. They pass the same tests below; the
        // legality probes test the item cast (SpellCastRequest.ForAI), and the cast is the use-item entry's.
        if (_gameManager != null && slotsUsable)
            candidates.AddRange(AiItemCastCandidates.Candidates(caster, _gameManager, allCombatants, logAreaSkips, out _));
        // The spell-like abilities it may use now (batch 16 step 16, DC5): each the ability's clone carrying its source
        // (SpellData.AiSpellLikeSource; the MM p.315 DC, level and caster level), at most
        // AiSpellLikeCandidates.MaxSpellLikeCandidates, after the slots' and the items' candidates, so an equal score keeps
        // the slot's spell first. They pass the same tests below; the legality probes and the cast spend a use, not a slot.
        candidates.AddRange(AiSpellLikeCandidates.Candidates(caster, logAreaSkips, out _));
        if (candidates.Count == 0)
            return result;

        for (int i = 0; i < candidates.Count; i++)
        {
            SpellData spell = candidates[i];
            if (spell == null)
                continue;
            if (allow != null && !allow(spell))
                continue; // AI-037

            // A cast with no modelled effect wastes the action (a placeholder, Light; AI-069).
            if (AISpellcastingStrategist.HasNoModelledCombatEffect(spell))
                continue;

            // A handler that needs a choice the AI cannot give yet (Imbue's slot picker; AI-071).
            if (AISpellcastingStrategist.NeedsCasterChoiceAiCannotGive(spell))
                continue;

            // Dimension Door (PHB p.221; batch 11 step 27, SPL-091): an escape the AI casts only in danger
            // (AISpellcastingStrategist.GetEscapeScore) and with a free escape square (GameManager.ChooseDimensionDoorDestination,
            // the square the AI decider then fills in).
            if (spell.SpellId == SpellNames.DIMENSION_DOOR
                && (_gameManager == null || AISpellcastingStrategist.GetEscapeScore(caster, spell, allCombatants) <= 0f
                    || !_gameManager.ChooseDimensionDoorDestination(caster, spell).HasValue))
                continue;

            // The cast core's caster tests (batch 11 step 22): a prepared metamagic spell's metamagic the rules refuse
            // (MetamagicSystem, batch 11 step 21), a casting action the caster cannot take now (a 1-round casting time
            // without a full-round action left, a second quickened spell this round; CastActionRules, batch 11 step 12,
            // PHB p.174, p.98, p.229), a verbal spell inside a Silence (PHB p.279; batch 11 step 13, SPL-092) and a
            // missing component (PHB p.174; batch 11 step 17), with the metamagic the NPC cast carries.
            if (_gameManager != null)
            {
                if (_gameManager.CheckCasterLegalityForAI(caster, spell) != null)
                    continue;
            }
            else if (CastActionRules.Refusal(caster, spell, SpellCastRequest.AiMetamagicFor(spell), SpellCastRequest.AiSourceFor(caster, spell)) != null
                     || CastComponentRules.SilenceBlocks(caster, spell, SpellCastRequest.AiMetamagicFor(spell), SpellCastRequest.AiSourceFor(caster, spell)))
                continue;

            // A summon (batch 11 step 27, SPL-091): a candidate only when the cast core would let the summon request
            // through and the AI decider finds a creature to call and a square for it (GameManager.CheckSummonLegalityForAI).
            // A Summon Swarm's square is a choice the AI cannot make yet (AiCastDecider.CanFill). Without a GameManager (a
            // static test) summons are no candidates.
            bool isSummon = false;
            if (SummoningService.IsSummonMonsterSpell(spell) || SummoningService.IsSummonSwarmSpell(spell))
            {
                if (_gameManager == null || SummoningService.IsSummonSwarmSpell(spell))
                    continue;
                CastOutcome summonLegality = _gameManager.CheckSummonLegalityForAI(caster, spell);
                if (summonLegality.Kind == CastOutcomeKind.Refused)
                {
                    if (logAreaSkips)
                        Debug.Log($"[AI][Spell] {caster.Stats.CharacterName}: skips {spell.Name}, which it cannot summon now ({summonLegality.Reason}).");
                    continue;
                }
                isSummon = true;
            }

            // An area spell (batch 11 step 25, AI-001 area half): a candidate only with a legal, worthwhile aim, which it
            // keeps for the cast. Without a GameManager (a static test) area spells are no candidates.
            AreaPlacement placement = null;
            SpellData scoredSpell = spell;
            if (AreaAimSearch.IsAreaCastForAI(spell))
            {
                placement = FindAreaPlacementForAI(caster, spell, spellcasterProfile, allCombatants, logAreaSkips, out SpellData castSpell);
                if (placement == null)
                    continue;
                if (castSpell != null)
                    scoredSpell = castSpell;
            }

            // ── Buff-already-active check ──
            // D&D 3.5e: Same spell doesn't stack — skip buff/illusion spells already active on the caster.
            // This prevents AI from wasting actions and spell slots recasting Mage Armor, Shield,
            // Mirror Image, etc. when they're already providing their benefit.
            // Recasting is allowed when about to expire (1 round or less), useful in long fights
            // (AISpellcastingStrategist.IsBuffStillActive; the item candidates test it before their cap too).
            if (AISpellcastingStrategist.IsBuffStillActive(caster, spell, out int remaining))
            {
                Debug.Log($"[AI][Spell] {caster.Stats.CharacterName}: Skipping {spell.Name} — already active ({remaining} rounds remaining)");
                continue;
            }

            // A "self only" spell-like ability can be cast only on its user (SpellLikeAbilityRules.TargetRefusal, SPL-364):
            // scored on the caster, the target it will be cast on (RankedSpellCandidatesBody), and no candidate when the cast
            // core refuses that self-cast (batch 16 step 16 review).
            CharacterController scoreTarget = target;
            if (AiSpellLikeCandidates.IsSelfOnly(caster, spell))
            {
                if (_gameManager != null && _gameManager.CheckLegalityForAI(caster, caster, spell).Kind == CastOutcomeKind.Refused)
                {
                    if (logAreaSkips)
                        Debug.Log($"[AI][Spell] {caster.Stats.CharacterName}: skips its self-only {spell.Name}, which it cannot cast on itself now.");
                    continue;
                }
                scoreTarget = caster;
            }

            float score;

            // The score's terms, each with its value and reason, for the decision trace (batch 15 step 12): collected only
            // in the cast walk of a turn the trace records.
            // collectTerms (BestSpellValueThisTurn, AI-101) collects them too, to value a candidate without its preferences.
            SpellScoreTerms terms = traceTerms || collectTerms != null ? SpellScoreTerms.Begin() : null;
            try
            {
                if (spellcasterProfile != null)
                {
                    score = spellcasterProfile.ScoreSpell(scoredSpell, caster, scoreTarget, allCombatants, _gameManager);
                }
                else
                {
                    // ── Comprehensive scoring for non-profile casters (Tiers 1–4) ──
                    score = AISpellcastingStrategist.ScoreSpellComprehensive(
                        scoredSpell, caster, scoreTarget, allCombatants, _gameManager);
                }
            }
            finally
            {
                if (terms != null)
                    SpellScoreTerms.End();
            }
            // Every term notes itself (the Healer, Lich and Vampire profiles their "role" term since the step 12 review); a
            // gap between the score and its noted terms is a term someone forgot to note, shown as "untraced" so the trace
            // reveals it instead of absorbing it.
            if (terms != null && Mathf.Abs(score - terms.Total) > 0.001f && score > -100000f)
                terms.Add("untraced", score - terms.Total, profile != null ? profile.GetType().Name + " term not noted" : "term not noted");

            // The metamagic the candidate carries, a prepared slot's or a spontaneous choice (batch 11 step 28, AI-001):
            // what it adds less what a spontaneous choice costs (AiMetamagicPlanner.Value, on the candidate as listed).
            // An item's own metamagic is already in its clone's effect (batch 15 step 16): no planner value for it.
            float metamagicValue = AiItemCastCandidates.IsItemCandidate(spell) || AiSpellLikeCandidates.IsSpellLikeCandidate(spell)
                ? 0f // an item's metamagic is in its clone; a spell-like ability takes none (DR2)
                : AiMetamagicPlanner.Value(caster, spell, target, allCombatants, placement);
            if (metamagicValue != 0f)
            {
                score += metamagicValue;
                terms?.Add("metamagic", metamagicValue, AiMetamagicPlanner.Describe(spell));
                if (logAreaSkips)
                    Debug.Log($"[AI][Spell] {caster.Stats.CharacterName}: {AiMetamagicPlanner.Describe(spell)} scores {score:F1} (metamagic {metamagicValue:+0.0;-0.0}).");
            }

            // A spell must be worth more than doing nothing (batch 15 step 12, AI-069): every score is in expected hit
            // points, and a caller's floor can only raise the bar.
            if (score > Mathf.Max(minScore, AISpellcastingStrategist.DoingNothingScore))
                result.Add(new AiScoredSpell(spell, score, placement, isSummon));
            if (terms != null)
            {
                termsBySpell[spell] = terms;
                if (collectTerms != null)
                    collectTerms[spell] = terms;
            }
        }

        // Best first; a stable sort keeps the list order among equal scores (the old pick took the first best).
        var ordered = new List<AiScoredSpell>(result.Count);
        for (int i = 0; i < result.Count; i++)
        {
            int at = ordered.Count;
            while (at > 0 && ordered[at - 1].Score < result[i].Score)
                at--;
            ordered.Insert(at, result[i]);
        }

        // The trace (batch 15 step 12): the best candidates, each one row with every term's value and reason.
        if (traceTerms)
        {
            int rows = 0;
            for (int i = 0; i < ordered.Count && rows < MaxSpellScoreRows; i++, rows++)
            {
                // A spell-like candidate's row names its use count and caster level (batch 16 step 16).
                string name = AiSpellLikeCandidates.Describe(caster, ordered[i].Spell);
                termsBySpell.TryGetValue(ordered[i].Spell, out SpellScoreTerms t);
                AiDecisionTrace.Record(caster, "SpellScore", name, name, ordered[i].Score, t != null ? t.Describe() : null);
            }
        }
        return ordered;
    }

    /// <summary>The ranked spell candidates a cast walk writes to the decision trace (batch 15 step 12), best first.</summary>
    public const int MaxSpellScoreRows = 4;

    public AIActionType SelectBestAction(CharacterController npc, CharacterController target, bool preferAggression)
    {
        // Decision time and trace (batch 14 step 1): timed and recorded only, the choice is unchanged.
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Action, npc);
        AIActionType chosen = SelectBestActionBody(npc, target, preferAggression);
        if (npc != null && AiDecisionTrace.Enabled)
        {
            string name = chosen.ToString();
            AiDecisionTrace.Record(npc, "Action", name, name, 0f, preferAggression ? "aggressive" : null);
        }
        return chosen;
    }

    private AIActionType SelectBestActionBody(CharacterController npc, CharacterController target, bool preferAggression)
    {
        if (npc == null || target == null)
            return AIActionType.Wait;

        float hpPercent = npc.Stats.TotalMaxHP > 0 ? (float)npc.Stats.CurrentHP / npc.Stats.TotalMaxHP : 1f;
        int distance = KnownPlace.AnchorDistance(npc, target);
        bool canCharge = _gameManager.ShouldNPCUseChargeForAI(npc, target);

        AIProfile profile = GetProfile(npc);
        bool profilePrefersCharge = profile == null || profile.ShouldPreferCharge(npc, target, distance, preferAggression);
        // The traits vote on a legal charge only (batch 14 step 6, C5: the rules gate first): Cowardly and Caster forbid
        // it, a Healer is against it, a Berserker insists; with no traits the Role's answer stands.
        bool prefersCharge = canCharge ? DND35.AI.Personality.AiBlend.PrefersCharge(npc, profilePrefersCharge) : profilePrefersCharge;

        Debug.Log($"[AI SelectBestAction] {npc.Stats.CharacterName} → {target.Stats.CharacterName}: dist={distance}, canCharge={canCharge}, profilePrefersCharge={profilePrefersCharge}, prefersCharge={prefersCharge}, hpPct={hpPercent:F2}");

        if (!preferAggression && hpPercent < 0.30f && npc.Actions.HasMoveAction)
            return AIActionType.Retreat;

        if (canCharge && prefersCharge)
            return AIActionType.Charge;

        // In reach: an attack. Whether a step becomes a maneuver is decided per step by the attack sequence's evaluator
        // (AiManeuverChooser, batch 14 step 9); no caller reads SpecialManeuver, so the choice is not made twice here.
        if (SquareAttackRules.InWeaponRange(npc, target))
            return AIActionType.Attack;

        if (distance > 1 && npc.Actions.HasMoveAction)
            return AIActionType.Move;

        return AIActionType.Wait;
    }

    /// <summary>
    /// The enemy with the fewest hit points among those <paramref name="npc"/> may target (AiTargetFilter; AI-049): of those it
    /// sees, else of those it only remembers, as <see cref="SelectBestTarget"/> has it; one that still stands before one that is
    /// down. Null with none.
    /// </summary>
    private CharacterController SelectLowestHPEnemy(CharacterController npc)
    {
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Target, npc);
        List<CharacterController> all = KnowledgeService.KnownTo(npc);
        CharacterController weakest = null;
        (int Class, int HP) lowest = (int.MaxValue, int.MaxValue);

        for (int i = 0; i < all.Count; i++)
        {
            CharacterController candidate = all[i];
            if (candidate == null || candidate.Stats == null || candidate.Stats.IsDead)
                continue;
            if (!TeamUtility.IsEnemy(npc, candidate) || !AiTargetFilter.MayTarget(npc, candidate))
                continue;

            var rank = ((CanSeeTarget(npc, candidate) ? 0 : 2) + (TargetNumbers.LiesUnconscious(npc, candidate) ? 1 : 0), TargetNumbers.CurrentHitPoints(npc, candidate));
            if (rank.CompareTo(lowest) < 0)
            {
                lowest = rank;
                weakest = candidate;
            }
        }

        return weakest;
    }

    private int GetMaximumAttackRangeInSquares(CharacterController npc)
    {
        ItemData weapon = npc.GetEquippedMainWeapon();
        if (weapon == null)
            return 1;

        if (weapon.WeaponCat == WeaponCategory.Ranged || weapon.RangeIncrement > 0)
            return RangeCalculator.GetMaxRangeSquares(weapon.RangeIncrement, weapon.IsThrown);

        return 1;
    }

    // ==================== AI COUNTERSPELL SUPPORT ====================

    /// <summary>
    /// The readied counterspell of D3 (combat basics step 17, SPL-047; PHB p.170): when the counterspell's expected worth
    /// against an enemy caster in range (AiReadyChoice.ChooseCounterspell: batch 15's spell values, the 3D distance, no
    /// dice roll) is above <paramref name="ownBestValue"/>, the caster readies it through the catalog's ready entry (T2
    /// naming that caster). Called by <see cref="TryExecuteSpellcastAction"/> for the turn's general cast. True when readied
    /// (the standard action is spent).
    /// </summary>
    public bool TryAIReadyCounterspell(CharacterController npc, Func<float> ownBestValue)
    {
        if (_gameManager == null || npc == null || npc.Stats == null || npc.Stats.IsDead)
            return false;
        ReadiedAction counter = AiReadyChoice.ChooseCounterspell(_gameManager, npc, ownBestValue, out float _);
        if (counter == null)
            return false;
        ActionOutcome o = AiReadyChoice.ReadyNow(_gameManager, npc, counter);
        if (!o.Performed)
            Debug.Log($"[AI][Ready] {npc.Stats.CharacterName}'s readied counterspell was refused: {o.Refusal.Reason}");
        return o.Performed;
    }

    /// <summary>
    /// What <paramref name="caster"/> gives up to ready a counterspell, in expected hit points (combat basics step 17
    /// review; AI-101's scale): the larger of the first candidate the cast walk would try (<see cref="RankedSpellCandidates"/>
    /// over <paramref name="scored"/>, valued by its outcome terms, SpellScoreTerms.OutcomeValue, as
    /// <see cref="BestSpellValueThisTurn"/>), the caller's <paramref name="floor"/> (the dragon's breath and melee) and one
    /// weapon attack on <paramref name="target"/> when it is an enemy in reach or range now (AttackValue.ExpectedSingleAttackDamage:
    /// readying is a standard action, so the attack action is its alternative). Never below doing nothing (0).
    /// </summary>
    private float CounterspellAlternativeValue(CharacterController caster, CharacterController target, List<AiScoredSpell> scored,
        Dictionary<SpellData, SpellScoreTerms> terms, float floor)
    {
        float best = Mathf.Max(0f, floor);
        if (scored != null && scored.Count > 0)
        {
            foreach (AiSpellCandidate candidate in RankedSpellCandidates(caster, target, scored))
            {
                if (candidate.Spell == null)
                    continue;
                SpellScoreTerms t = null;
                if (terms != null)
                    terms.TryGetValue(candidate.Spell, out t);
                best = Mathf.Max(best, SpellScoreTerms.OutcomeValue(candidate.Score, t));
                break;
            }
        }
        if (target != null && target.Stats != null && !target.Stats.IsDead && TeamUtility.IsEnemy(caster, target)
            && KnownPlace.InWeaponRange(caster, target))
            best = Mathf.Max(best, AttackValue.ExpectedSingleAttackDamage(caster, TargetNumbers.ArmorClassOf(caster, target), target, caster));
        return best;
    }

    // ═══════════════════════════════════════════════════════════════════
    //  AI WALL OF ICE INTERACTION
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>
    /// If the NPC is adjacent to an intact Wall of Ice, decides whether to attack it
    /// with a weapon (auto-hit, Hardness 0) or attempt a Strength check (DC 15 + CL).
    /// Prefers weapon attack if equipped; falls back to STR check for unarmed NPCs.
    /// If not adjacent to any wall, yields a short delay and returns.
    /// </summary>
    private IEnumerator TryAIWallInteraction(CharacterController npc, CharacterController target)
    {
        if (npc == null || !npc.CanTakeTurnActions() || !npc.Actions.HasStandardAction)
        {
            yield return CombatPacing.Wait(0.3f);
            yield break;
        }

        Vector2Int targetPos = KnownPlace.SquareOf(npc, target) ?? npc.GridPosition;
        Vector2Int? bestWallCell = _gameManager.FindBestAdjacentWallCellForAI(npc, targetPos);

        if (!bestWallCell.HasValue)
        {
            yield return CombatPacing.Wait(0.3f);
            yield break;
        }

        WallOfIceAreaEffect wall = WallOfIceAreaEffect.GetWallAtCell(bestWallCell.Value);
        if (wall == null || wall.IsBreached(bestWallCell.Value))
        {
            yield return CombatPacing.Wait(0.3f);
            yield break;
        }

        // Decide: weapon attack vs Strength check
        // Weapon attacks auto-hit and deal full damage (Hardness 0), so prefer weapon.
        // STR check is a backup if STR bonus is high enough for reasonable success.
        bool hasWeapon = npc.GetEquippedMainWeapon() != null || npc.Stats.GetPrimaryNaturalAttack() != null;
        int strMod = CharacterStats.GetModifier(npc.Stats.STR);
        int dc = wall.GetStrengthCheckDC();
        bool strCheckLikely = (strMod + 10) >= dc; // Rough: ~50%+ chance on d20

        if (hasWeapon)
        {
            Debug.Log($"[AI] {npc.Stats.CharacterName} attacks Wall of Ice at ({bestWallCell.Value.x},{bestWallCell.Value.y}) with weapon.");
            yield return _gameManager.StartCoroutine(_gameManager.NPCAttackWallForAI(npc, wall, bestWallCell.Value));
        }
        else if (strCheckLikely)
        {
            Debug.Log($"[AI] {npc.Stats.CharacterName} attempts STR check (DC {dc}) on Wall of Ice at ({bestWallCell.Value.x},{bestWallCell.Value.y}).");
            yield return _gameManager.StartCoroutine(_gameManager.NPCBreakWallForAI(npc, wall, bestWallCell.Value));
        }
        else
        {
            Debug.Log($"[AI] {npc.Stats.CharacterName} is adjacent to Wall of Ice but STR check DC {dc} too high (STR mod {strMod}), skipping.");
            yield return CombatPacing.Wait(0.3f);
        }
    }

    // ═══════════════════════════════════════════════════════════════════
    //  PHASE 6A: EXTRACTED AI DECISION METHODS
    //  Centralized from GameManager to reduce coupling and improve reuse.
    // ═══════════════════════════════════════════════════════════════════

    /// <summary>
    /// Finds the closest alive enemy to the given character using Chebyshev distance.
    /// Pure decision method — no side effects.
    /// </summary>
    /// <param name="source">The character to measure from.</param>
    /// <param name="allCharacters">All characters currently in combat.</param>
    /// <returns>The closest alive enemy, or null if none found.</returns>
    public static CharacterController FindClosestAliveEnemy(CharacterController source, List<CharacterController> allCharacters)
    {
        if (source == null || allCharacters == null) return null;

        CharacterController closest = null;
        int closestDist = int.MaxValue;

        for (int i = 0; i < allCharacters.Count; i++)
        {
            CharacterController candidate = allCharacters[i];
            if (candidate == null || candidate == source || candidate.Stats == null || candidate.Stats.IsDead)
                continue;
            if (!TeamUtility.IsEnemy(source, candidate))
                continue;

            int dist = SquareGridUtils.GetDistance(source.GridPosition, candidate.GridPosition);
            if (dist < closestDist)
            {
                closestDist = dist;
                closest = candidate;
            }
        }

        return closest;
    }

    /// <summary>
    /// Finds the closest alive enemy within a specified range (in feet).
    /// Used for free-action ranged special attacks (e.g., Spittle) that need a target in range.
    /// </summary>
    private CharacterController FindClosestEnemyInRange(CharacterController source, int rangeFeet)
    {
        if (source == null || _gameManager == null) return null;

        List<CharacterController> allCharacters = KnowledgeService.KnownTo(source);
        if (allCharacters == null) return null;

        int rangeSquares = rangeFeet / 5;
        CharacterController closest = null;
        int closestDist = int.MaxValue;

        for (int i = 0; i < allCharacters.Count; i++)
        {
            CharacterController candidate = allCharacters[i];
            if (candidate == null || candidate == source || candidate.Stats == null || candidate.Stats.IsDead)
                continue;
            if (!TeamUtility.IsEnemy(source, candidate))
                continue;
            // A creature holding with one body part attacks only other opponents (MM p.310; delegated RAW reading
            // 2026-10-14, CMB-163), so a free Spittle goes to another foe in range; nor across a Resilient Sphere or at a
            // foe whose ward it failed to overcome (AttackLegality, read only; CMB-092, D6).
            if (!AttackLegality.Check(source, candidate, DirectAttackKind.Touch, null, AttackLegalityChecks.Sphere | AttackLegalityChecks.HoldBar | AttackLegalityChecks.Ward | AttackLegalityChecks.Charm | AttackLegalityChecks.LineOfEffect).Ok)
                continue;

            int dist = KnownPlace.AnchorDistance(source, candidate);
            if (dist <= rangeSquares && dist < closestDist)
            {
                closestDist = dist;
                closest = candidate;
            }
        }

        return closest;
    }

    /// <summary>
    /// Selects the best target for a summoned creature based on its current command.
    /// Supports AttackNearest (targets closest to summon) and ProtectCaster (targets closest to caster): of the foes it sees,
    /// else of those it only remembers, each where the summon believes it to be (batch 17 step 6b).
    /// </summary>
    /// <param name="summon">The summoned creature selecting a target.</param>
    /// <param name="caster">The caster who summoned the creature (used for ProtectCaster command).</param>
    /// <param name="commandType">The current summon command type.</param>
    /// <param name="allCharacters">All characters currently in combat.</param>
    /// <returns>The best target for the summon, or null if no enemies found.</returns>
    public static CharacterController SelectSummonTarget(
        CharacterController summon,
        CharacterController caster,
        SummonCommandType commandType,
        List<CharacterController> allCharacters)
    {
        if (summon == null || allCharacters == null) return null;

        CharacterController from = commandType == SummonCommandType.ProtectCaster && caster != null ? caster : summon;
        CharacterController nearest = null;
        (int Class, int Distance) best = (int.MaxValue, int.MaxValue);
        for (int i = 0; i < allCharacters.Count; i++)
        {
            CharacterController candidate = allCharacters[i];
            if (candidate == null || candidate == summon || candidate.Stats == null || candidate.Stats.IsDead)
                continue;
            if (!TeamUtility.IsEnemy(summon, candidate))
                continue;
            // Only a foe it has noticed and may attack (AiTargetFilter; CMB-092, D6, AI-050); a summon holding with one body part
            // attacks only other opponents (MM p.310; delegated RAW reading 2026-10-14, CMB-163).
            if (!AiTargetFilter.MayTarget(summon, candidate) || !AttackLegality.Check(summon, candidate, DirectAttackKind.Weapon, null, AttackLegalityChecks.HoldBar).Ok)
                continue;

            var rank = (CanSeeTarget(summon, candidate) ? 0 : 1, TargetNumbers.BelievedDistanceSquares(summon, candidate, from));
            if (rank.CompareTo(best) < 0)
            {
                best = rank;
                nearest = candidate;
            }
        }
        return nearest;
    }

    /// <summary>
    /// True when the NPC's profile asks for bull rushes and a bull rush charge at this target is
    /// legal (PHB p.154-155, CMB-102). Asked only after ShouldNPCCharge has chosen a weapon charge, so
    /// an NPC with no melee weapon, or whose only legal charge is a bull rush, never considers one
    /// (AI-014). No shipped profile sets AttemptBullRush yet.
    /// </summary>
    public bool ShouldNPCChargeBullRush(CharacterController npc, CharacterController target)
    {
        AIProfile profile = GetProfile(npc);
        return profile?.Maneuvers?.AttemptBullRush == true
            && _gameManager != null
            && _gameManager.CanChargeTargetForAI(npc, target, true);
    }

    /// <summary>
    /// The push decision after a successful bull rush by a non-controllable attacker (PHB p.154,
    /// CMB-098): stay and push 5 ft (returns 1, follow false), or move with the defender and push
    /// 1 to <paramref name="maxIfFollowing"/> squares. The attacker's AI profile decides
    /// (AIProfile.ChooseBullRushPush); without a profile the attacker follows for the maximum.
    /// Called by GameManager.ResolveBullRushPushAndFollow, the resolver the PC prompt also feeds.
    /// </summary>
    public int ChooseBullRushPush(CharacterController attacker, CharacterController target, int maxIfFollowing, out bool follow)
    {
        int max = Mathf.Max(1, maxIfFollowing);
        AIProfile profile = GetProfile(attacker);
        int squares;
        if (profile != null)
        {
            squares = profile.ChooseBullRushPush(attacker, target, max, out follow);
        }
        else
        {
            follow = true;
            squares = max;
        }

        return follow ? Mathf.Clamp(squares, 1, max) : 1;
    }

    /// <summary>
    /// Determines whether an NPC should use a charge action to reach a target.
    /// D&D 3.5e PHB p.154: Charge is a full-round action when target is beyond melee reach
    /// but reachable via a valid straight-line charge path; a creature limited to one action makes a partial charge
    /// (a standard action, up to its speed; D2, CMB-108), which the charge core's legality admits.
    /// </summary>
    /// <param name="npc">The NPC considering a charge.</param>
    /// <param name="target">The intended charge target.</param>
    /// <returns>True if the NPC should charge; false if melee is already possible or charge is invalid.</returns>
    public bool ShouldNPCCharge(CharacterController npc, CharacterController target)
    {
        if (npc == null || target == null) return false;
        // A full-round action, or a partial charge for a creature limited to one action (PHB p.154, D2; CMB-108).
        if (!ChargeRules.HasChargeAction(npc, out bool partialCharge, out string chargeActionReason))
        {
            Debug.Log($"[AI Charge] {npc?.Stats?.CharacterName}: {chargeActionReason} Skipping charge.");
            return false;
        }
        if (!npc.HasMeleeWeaponEquipped())
        {
            Debug.Log($"[AI Charge] {npc?.Stats?.CharacterName}: no melee weapon equipped, skipping charge.");
            return false;
        }
        // A charge needs a view of its target (PHB p.155).
        if (target.Stats == null || target.Stats.IsDead || !KnownPlace.IsSeen(npc, target)) return false;

        int dist = npc.GetMinimumDistanceToTarget(target, chebyshev: true);
        // Already in melee range — charge not needed
        if (npc.CanMeleeAttackDistance(dist))
        {
            Debug.Log($"[AI Charge] {npc.Stats.CharacterName}: already in melee range (dist={dist}), no charge needed.");
            return false;
        }

        bool canCharge = _gameManager.CanChargeTargetForAI(npc, target);
        Debug.Log($"[AI Charge] {npc.Stats.CharacterName} → {target.Stats.CharacterName}: dist={dist}, canCharge={canCharge}, partial={partialCharge}");
        return canCharge;
    }

    /// <summary>
    /// Selects the best target during an adaptive full-attack sequence.
    /// When the current target dies or becomes invalid mid-attack, this method finds the next-best
    /// in-range target using profile scoring and AIService target selection.
    /// </summary>
    /// <param name="attacker">The attacking NPC.</param>
    /// <param name="profile">The NPC's AI profile for target scoring.</param>
    /// <param name="allCharacters">All characters in combat.</param>
    /// <param name="requireInRange">If true, only considers targets within current weapon range.</param>
    /// <returns>The best adaptive target, or null if none available.</returns>
    public CharacterController SelectAdaptiveFullAttackTarget(
        CharacterController attacker,
        AIProfile profile,
        List<CharacterController> allCharacters,
        bool requireInRange,
        Func<CharacterController, bool> inRange = null)
    {
        using AiDecision.Scope timing = AiDecision.Open(AiTimeBucket.Target, attacker);
        if (attacker == null || attacker.Stats == null)
            return null;

        var enemies = new List<CharacterController>();
        bool hasConsciousEnemy = false;

        for (int i = 0; i < allCharacters.Count; i++)
        {
            CharacterController candidate = allCharacters[i];
            if (candidate == null || candidate == attacker || candidate.Stats == null || candidate.Stats.IsDead)
                continue;
            if (!TeamUtility.IsEnemy(attacker, candidate))
                continue;
            // A creature holding with one body part attacks only other opponents (MM p.310, CMB-149); the sphere and a
            // known failed ward save (CMB-092, AI-005), read only.
            if (!AttackLegality.Check(attacker, candidate, DirectAttackKind.Weapon, null,
                    AttackLegalityChecks.Sphere | AttackLegalityChecks.HoldBar | AttackLegalityChecks.Ward | AttackLegalityChecks.Charm).Ok)
                continue;

            enemies.Add(candidate);
            if (!TargetNumbers.LiesUnconscious(attacker, candidate))
                hasConsciousEnemy = true;
        }

        bool ignoreUnconscious = hasConsciousEnemy
            && DND35.AI.Personality.AiBlend.IgnoresUnconscious(attacker, profile != null && profile.ShouldIgnoreUnconsciousTargets(attacker));

        var candidates = new List<CharacterController>();
        for (int i = 0; i < enemies.Count; i++)
        {
            CharacterController candidate = enemies[i];
            if (ignoreUnconscious && TargetNumbers.LiesUnconscious(attacker, candidate))
                continue;

            // In reach or range for the step's mode (a throw's thrown range; batch 12 step 17), else the weapon's reach or range.
            if (requireInRange && !(inRange != null ? inRange(candidate) : AiAttackGuard.CheckTarget(attacker, candidate, null).Ok))
                continue;

            candidates.Add(candidate);
        }

        if (candidates.Count == 0)
            return null;

        // Use full AIService target selection first
        CharacterController profiled = SelectBestTarget(attacker, candidates);
        if (profiled != null)
            return profiled;

        // Fallback: profile-based scoring
        CharacterController best = null;
        float bestScore = float.NegativeInfinity;
        // The trait term (batch 14 step 5, C4) and, with a personality, one Personality.AdaptiveTarget summary row.
        bool tracePersonality = DND35.AI.Personality.AiBlend.TracesTargets(attacker);
        CharacterController legacyBest = null;
        float legacyBestScore = float.NegativeInfinity;
        float bestTerm = 0f;
        for (int i = 0; i < candidates.Count; i++)
        {
            CharacterController candidate = candidates[i];
            float roleScore = profile != null ? profile.ScoreTarget(candidate, attacker) : 0f;
            float score = DND35.AI.Personality.AiBlend.ScoreTarget(attacker, candidate, roleScore);
            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
                bestTerm = score - roleScore;
            }
            if (tracePersonality && roleScore > legacyBestScore)
            {
                legacyBestScore = roleScore;
                legacyBest = candidate;
            }
        }
        if (tracePersonality)
            DND35.AI.Personality.AiBlend.TraceTarget(attacker, "AdaptiveTarget", best, legacyBest, bestTerm);

        return best;
    }

    /// <summary>
    /// Determines if a creature is a Giant Bombardier Beetle by NPC definition ID.
    /// Used to trigger special acid spray attacks during AI turns.
    /// </summary>
    /// <param name="npc">The NPC to check.</param>
    /// <returns>True if the NPC is a Giant Bombardier Beetle.</returns>
    public static bool IsGiantBombardierBeetle(CharacterController npc)
    {
        if (npc?.Stats == null) return false;
        return string.Equals(npc.Stats.SourceNpcDefinitionId, "giant_bombardier_beetle", System.StringComparison.OrdinalIgnoreCase);
    }

    // ══════════════════════════════════════════════════════════════════
    //  Special Ability Execution Methods
    // ══════════════════════════════════════════════════════════════════

    /// <summary>
    /// Attempt to execute a ranged special attack (Spittle, Web, Acid Spray).
    /// Returns true if the attack was performed, false otherwise.
    /// </summary>
    public bool TryExecuteRangedSpecialAttack(CharacterController npc, CharacterController target)
    {
        if (_gameManager == null || npc == null || target == null || npc.Stats == null)
            return false;
        // Through the catalog's ranged special or spittle entry (batch 13 step 6), whose executor runs the core below.
        RangedSpecialAttackDefinition definition = npc.GetRangedSpecialAttackDefinition();
        string id = definition != null && definition.IsFreeAction ? ActionIds.Spittle : ActionIds.RangedSpecial;
        // The entry's legality first (batch 14 step 10, AI-080), for every caller (the turn-start spittle and the ranged
        // special before or after the move): a pick its core would refuse is no pick.
        if (!AiLegal.CanUse(npc, id, _gameManager))
            return false;
        return _gameManager.RunAIActionNow(ActionContext.For(id, npc, ActorSource.AI, target)).Performed;
    }

    /// <summary>The ranged special attack core (the catalog's executor, GameManager.ActionCore_RangedSpecial).</summary>
    internal bool ExecuteRangedSpecialAttackCore(CharacterController npc, CharacterController target)
    {
        if (_gameManager == null || npc == null || target == null || npc.Stats == null)
            return false;

        if (!npc.IsRangedSpecialAttackReady)
        {
            Debug.Log($"[AI] {npc.Stats.CharacterName}'s ranged special attack not ready (cooldown remaining).");
            return false;
        }

        RangedSpecialAttackDefinition attack = npc.GetRangedSpecialAttackDefinition();
        if (attack == null)
            return false;

        // The spittle is a free action every round (MM p.126): once per round (batch 13 step 18, D11).
        if (attack.IsFreeAction && npc.FreeRangedSpecialUsedThisRound)
        {
            Debug.Log($"[AI] {npc.Stats.CharacterName}'s {attack.Name} was already used this round.");
            return false;
        }

        // A creature that cannot attack (nauseated, PHB p.311), has no further action, or is grappling makes no ranged
        // touch attack, free or not: the executors' shared bar, repeated so the core cannot be reached around them.
        Legality? actorBar = MonsterAbilityRules.ActorRefusal(npc, attack.Name);
        if (actorBar.HasValue)
        {
            Debug.Log($"[AI] {npc.Stats.CharacterName} cannot use {attack.Name}: {actorBar.Value.Reason}");
            return false;
        }

        // A ranged touch attack is an attack, so a holder may not make it against the creature it holds with one body
        // part (MM p.310; delegated RAW reading 2026-10-14, CMB-163).
        if (npc.IsBarredFromOrdinaryAttackOn(target, out string holdReason))
        {
            Debug.Log($"[AI] {npc.Stats.CharacterName} cannot use {attack.Name} on {target.Stats.CharacterName}: {holdReason}");
            return false;
        }

        // Space to space, the PHB p.147 count (a Large creature measures from its nearest square; batch 13 step 18 review).
        if (!RangedSpecialActionExecutor.IsInRange(npc, target, attack))
        {
            Debug.Log($"[AI] {npc.Stats.CharacterName}'s target is out of range of {attack.Name} ({attack.RangeFeet} ft).");
            return false;
        }

        // Nothing passes a Resilient Sphere (CMB-092), and a known failed ward save bars the target (D6); read only.
        Legality specialLegality = AttackLegality.Check(npc, target, DirectAttackKind.Touch, null,
            AttackLegalityChecks.Sphere | AttackLegalityChecks.Ward | AttackLegalityChecks.Charm | AttackLegalityChecks.LineOfEffect);
        if (!specialLegality.Ok)
        {
            Debug.Log($"[AI] {npc.Stats.CharacterName} cannot use {attack.Name} on {target.Stats.CharacterName}: {specialLegality.Reason}");
            return false;
        }

        // The spittle's round is spent once it is fired, a ward's failure included (it loses the attack, as below).
        if (attack.IsFreeAction)
            npc.SetFreeRangedSpecialUsedThisRound(true);

        // A ranged touch attack is a direct attack: its attempt rolls the attacker's one Sanctuary save (PHB p.274; D6); a
        // failure loses the attack and its action but not the ability's use, which never happened, as a spell keeps its
        // slot (delegated RAW reading 2026-10-28, D6).
        if (AttackLegality.CommitWard(npc, target, DirectAttackKind.Touch) == WardVerdict.Failed)
        {
            if (!attack.IsFreeAction)
                npc.CommitStandardAction();
            return true;
        }

        // A ranged special that is not a free action is a standard action; it pays through CommitStandardAction, so a
        // disabled creature takes its strenuous 1 hp (PHB p.145; batch 12 D5, AI-053).
        if (!attack.IsFreeAction && !npc.CommitStandardAction())
        {
            Debug.Log($"[AI] {npc.Stats.CharacterName} has no standard action left for {attack.Name}.");
            return false;
        }

        // Log the attack
        _gameManager.CombatUI?.ShowCombatLog(
            CombatLogHelper.Info("", $"{npc.Stats.CharacterName} uses {attack.Name} against {target.Stats.CharacterName}!"));

        // Apply cooldown
        npc.ApplyRangedSpecialAttackCooldown();

        // A ranged touch attack into a grapple strikes a random grappling combatant (PHB p.151, Table 8-6 note 3; the shared
        // rule of combat basics step 21, CMB-297; step 21 review): the roll, the damage and the on-hit effect go to the one
        // struck. Not a ranged weapon, so Improved Precise Shot does not aim it.
        CharacterController struck = _gameManager.PickGrapplerStruckByRangedAttack(npc, target, out string intoGrappleLog);
        if (!string.IsNullOrEmpty(intoGrappleLog))
            _gameManager.CombatUI?.ShowCombatLog(CombatLogHelper.Info("🎯", intoGrappleLog));
        if (struck != null)
            target = struck;

        // Determine hit/miss and apply damage. The ranged touch attack attacks the target (the acid spray's trigger, D1),
        // whose reaction comes once the attack and its on-hit effect have resolved.
        _gameManager.DeferAttackedReactions();
        try
        {
            _gameManager.NotifyAttackedOrDisturbed(target, npc);
            NoticeRules.FoughtOrSpoke(npc);
            bool isHit = RollRangedTouchAttack(npc, target);
            HidingRules.AfterAttack(npc);
            if (isHit)
                NoticeRules.OnStruck(target, npc, ranged: true, _gameManager);

            if (isHit)
            {
                // Energy damage (spittle acid) ignores damage reduction, physical damage takes it as a natural attack
                // (MM p.307); immunity and resistance apply either way; then the shared concentration and death checks
                // (SPL-004, AI-006).
                int damage = RollDamage(attack.DamageDice, attack.DamageCount);
                DamagePacket specialPacket = DamagePackets.CreatureAttack($"{npc.Stats.CharacterName}'s {attack.Name}", attack.DamageType, true);
                specialPacket.SourceCreature = npc;
                DamageResolutionResult dealt = _gameManager.DealDamage(target, damage, specialPacket);
                _gameManager.CombatUI?.ShowCombatLog(
                    CombatLogHelper.Damage("💥", $"{npc.Stats.CharacterName}'s {attack.Name} hits for {dealt.FinalDamage} {attack.DamageType} damage{GameManager.DescribeMitigation(dealt)}!"));

                // Check for on-hit effects (blinding on crit, etc.)
                if (!string.IsNullOrEmpty(attack.OnHitStatusEffectType) && !attack.OnHitOnCritOnly)
                {
                    ApplyStatusEffectFromSpecialAttack(target, attack, npc);
                }
            }
            else
            {
                _gameManager.CombatUI?.ShowCombatLog(
                    CombatLogHelper.Failure("❌", $"{npc.Stats.CharacterName}'s {attack.Name} misses!"));
            }
        }
        finally
        {
            _gameManager.ResumeAttackedReactions();
        }

        // An attack on a creature charmed by the attacker or its apparent allies ends the charm (PHB p.209; batch 12 D15),
        // as the weapon attacks do; then the one combat-end check for both sides, so a spittle that drops the last foe
        // ends the fight on the PC's turn as on the AI's (batch 13 step 18 review).
        _gameManager.BreakCharmOnHostileAction(npc, target);
        _gameManager.EvaluateCombatEnd("RangedSpecial");

        return true;
    }

    /// <summary>
    /// Attempt to execute an Engulf attack. Returns true if engulf was attempted.
    /// </summary>
    public bool TryExecuteEngulf(CharacterController npc, CharacterController target)
    {
        if (_gameManager == null || npc == null || target == null || npc.Stats == null)
            return false;
        // The engulf entry's legality first (batch 14 step 10, AI-080): no standard action (a nauseated engulfer has a
        // single move action only, PHB p.310), no pick.
        if (!AiLegal.CanUse(npc, ActionIds.Engulf, _gameManager))
            return false;
        // Through the catalog's engulf entry (batch 13 step 6), whose executor runs the core below.
        return _gameManager.RunAIActionNow(ActionContext.For(ActionIds.Engulf, npc, ActorSource.AI, target)).Performed;
    }

    /// <summary>The engulf core (the catalog's executor, GameManager.ActionCore_Engulf).</summary>
    internal bool ExecuteEngulfCore(CharacterController npc, CharacterController target)
    {
        if (_gameManager == null || npc == null || target == null || npc.Stats == null)
            return false;

        EngulfDefinition engulf = npc.GetEngulfDefinition();
        if (engulf == null)
            return false;

        // A Large or smaller creature adjacent to the engulfer's space (MM p.202; EngulfActionExecutor.TargetRefusal), and an
        // engulfer free to act (the executors' shared bar).
        Legality? engulfBar = MonsterAbilityRules.ActorRefusal(npc, "Engulf");
        Legality engulfTarget = EngulfActionExecutor.TargetRefusal(npc, target);
        if (engulfBar.HasValue || !engulfTarget.Ok)
        {
            Debug.Log($"[AI] {npc.Stats.CharacterName} cannot engulf {target.Stats.CharacterName}: {(engulfBar.HasValue ? engulfBar.Value.Reason : engulfTarget.Reason)}");
            return false;
        }

        // Engulf is a standard action (MM p.202, gelatinous cube), paid through CommitStandardAction (PHB p.145; AI-053).
        if (!npc.CommitStandardAction())
        {
            Debug.Log($"[AI] {npc.Stats.CharacterName} has no standard action left to engulf.");
            return false;
        }

        _gameManager.CombatUI?.ShowCombatLog(
            CombatLogHelper.Info("", $"{npc.Stats.CharacterName} attempts to engulf {target.Stats.CharacterName}!"));

        // Target makes Reflex save to avoid
        var saveResult = SavingThrowResolver.ResolveReflexSave(target.Stats, engulf.ReflexSaveDC, "Engulf",
            SaveContext.CreatureAbility("Engulf", npc));
        
        // A threatening act: it ends a charm the engulfer or its apparent allies hold on the target (PHB p.209; D15).
        _gameManager.BreakCharmOnHostileAction(npc, target);
        HidingRules.AfterAttack(npc);
        HidingRules.Touched(target, npc); // the cube came at it, whether or not it got away

        if (saveResult.Succeeded)
        {
            _gameManager.CombatUI?.ShowCombatLog(
                CombatLogHelper.Success("💨", $"{target.Stats.CharacterName} evades engulf (Reflex {saveResult.Total} vs DC {engulf.ReflexSaveDC})!"));
            return true;
        }

        _gameManager.CombatUI?.ShowCombatLog(
            CombatLogHelper.Damage("⚠", $"{target.Stats.CharacterName} is engulfed (Reflex {saveResult.Total} vs DC {engulf.ReflexSaveDC})!"));
        
        // Apply engulfed condition
        target.ApplyEngulfedCondition(npc, engulf);

        return true;
    }

    /// <summary>
    /// Activate terrain manipulation (Ground Manipulation bog, etc.).
    /// This creates difficult terrain around the NPC.
    /// </summary>
    public void ActivateTerrainManipulation(CharacterController npc)
    {
        if (npc == null || npc.Stats == null || !npc.HasTerrainManipulation)
            return;

        TerrainManipulationDefinition terrain = npc.GetTerrainManipulationDefinition();
        if (terrain == null)
            return;

        _gameManager.CombatUI?.ShowCombatLog(
            CombatLogHelper.Info("", $"{npc.Stats.CharacterName} activates {terrain.Name} in a {terrain.RadiusFeet}-ft radius!"));

        // Mark terrain as difficult in the area around the NPC
        // This would typically interact with the GridSystem to mark affected cells
        // For now, we just log it and track the state
        Debug.Log($"[AI] {npc.Stats.CharacterName} activates {terrain.Name} around {npc.GridPosition} (radius {terrain.RadiusFeet} ft)");
    }

    // ── Aura Save Immunity Tracking ──
    // Per MM rules (e.g., Gibbering, MM p.126): successful save = 24-hour immunity (GameManager.ProcessTurnStartAura, and
    // the gaze rule, GazeRules.SaveAtTurnStart, since batch 16 step 12).
    // Frightful presence keeps its own ledger (FrightfulPresenceLedger, batch 13 step 19).
    // Key format: "AuraImmunity_{targetInstanceId}_{sourceInstanceId}_{auraName}"
    // We track this as a simple HashSet since combat encounters don't last 24 hours;
    // immunity persists for the remainder of the encounter.

    private static readonly HashSet<string> _auraSaveImmunities = new HashSet<string>();

    private static string GetAuraImmunityKey(CharacterController target, CharacterController source, string auraName)
    {
        return $"AuraImmunity_{target.GetInstanceID()}_{source.GetInstanceID()}_{auraName}";
    }

    internal static bool HasAuraSaveImmunity(CharacterController target, CharacterController source, string auraName)
    {
        return _auraSaveImmunities.Contains(GetAuraImmunityKey(target, source, auraName));
    }

    internal static void GrantAuraSaveImmunity(CharacterController target, CharacterController source, string auraName)
    {
        _auraSaveImmunities.Add(GetAuraImmunityKey(target, source, auraName));
        OutcomeRecorder.OnLeftImmune(target, source, auraName);
        Debug.Log($"[AI][Aura] Granted 24-hr immunity: {target.Stats.CharacterName} vs {source.Stats.CharacterName}'s {auraName}");
    }

    /// <summary>Call at encounter end or scene load to clear aura immunities.</summary>
    public static void ClearAuraSaveImmunities()
    {
        _auraSaveImmunities.Clear();
        StenchRules.ClearAll(); // the stench's per-bearer sickness ledger (batch 16 step 14, CRE-031)
    }

    /// <summary>
    /// Drops every aura save immunity in which <paramref name="character"/> is the aura's source or the target
    /// (MM: a creature that saves is immune to that one creature's aura for 24 hours). Used when the controller is
    /// reused for a different creature, which is not the creature that was saved against (CRE-046).
    /// </summary>
    public static void ForgetAuraSaveImmunities(CharacterController character)
    {
        StenchRules.Forget(character); // the stench's per-bearer sickness ledger (batch 16 step 14, CRE-031, CRE-046)
        if (character == null || _auraSaveImmunities.Count == 0)
            return;

#pragma warning disable CS0618 // the immunity keys are built from GetInstanceID (GetAuraImmunityKey)
        string id = character.GetInstanceID().ToString();
#pragma warning restore CS0618
        _auraSaveImmunities.RemoveWhere(key =>
        {
            // Key: AuraImmunity_<targetId>_<sourceId>_<auraName>
            string[] parts = key.Split('_');
            return parts.Length >= 3 && (parts[1] == id || parts[2] == id);
        });
    }

    /// <summary>The d20 context of a monster's ranged special attack roll (the scenario harness forces it by this label).</summary>
    public const string SpecialRangedTouchContext = "Special attack ranged touch";

    /// <summary>
    /// A monster's ranged touch attack (spittle, MM p.126) with the terms of a spell's ranged touch attack (AI-006):
    /// SpellCaster.SpellTouchAttack's bonus (the shared touch attack terms, TouchAttackRules.Attack, combat basics step 7),
    /// SpellCaster.TouchAttackAC (the one per-attacker touch AC, TouchAttackRules.ArmorClass: a prone target's +4 against
    /// a ranged touch included), a natural 20 always hits and a natural 1 always misses (PHB p.134), then the target's
    /// concealment miss chance (PHB p.152) and a blinking attacker's own 20% (PHB p.206). Returns true if the attack hits.
    /// </summary>
    private bool RollRangedTouchAttack(CharacterController attacker, CharacterController target)
    {
        if (attacker?.Stats == null || target?.Stats == null)
            return false;

        SpellCaster.SpellTouchAttackTerms terms = SpellCaster.SpellTouchAttack(null, attacker, attacker.Stats, target, target.Stats,
            isRanged: true, againstImage: false);
        AlignmentProtectionBenefits protection = AlignmentProtectionRules.GetBenefitsAgainst(target, attacker.Stats.CharacterAlignment);
        int targetAC = SpellCaster.TouchAttackAC(target, target.Stats, attacker, attacker.Stats, true, protection, out _, out _);

        int roll = DiceService.D20(SpecialRangedTouchContext); // DiceService, so the scenario harness can force it
        int total = roll + terms.Total;
        bool hit = CombatCalculationService.IsHit(roll, total, targetAC);
        string natural = roll == 20 ? " (natural 20)" : roll == 1 ? " (natural 1)" : string.Empty;

        Debug.Log($"[AI] Ranged touch attack: d20({roll}) + {terms.Total} = {total} vs touch AC {targetAC}{natural} → {(hit ? "hit" : "miss")}");

        if (hit && SpellCaster.TouchAttackMissesByConcealment(attacker, target, true, out int missRoll, out int missChance))
        {
            Debug.Log($"[AI] Ranged touch attack misses due to concealment ({missRoll} ≤ {missChance}).");
            _gameManager?.CombatUI?.ShowCombatLog(CombatLogHelper.Failure("🌫", $"{attacker.Stats.CharacterName}'s ranged touch attack misses {target.Stats.CharacterName} due to concealment ({missRoll} ≤ {missChance}%)."));
            return false;
        }

        // A blinking monster's own 20% (PHB p.206; a natural attack, not a spell; combat basics step 7 review).
        if (hit && TouchAttackRules.MissesByAttackerBlink(attacker, out int blinkRoll, out int blinkChance))
        {
            _gameManager?.CombatUI?.ShowCombatLog(CombatLogHelper.Failure("🌀", $"{attacker.Stats.CharacterName}'s ranged touch attack hits {target.Stats.CharacterName}{TouchAttackRules.BlinkMissNote(blinkRoll, blinkChance)}."));
            return false;
        }

        return hit;
    }

    /// <summary>
    /// Roll damage for a special attack based on dice type and count.
    /// </summary>
    private int RollDamage(int damageDice, int damageCount)
    {
        // DiceService, so the scenario harness can force the dice (docs/TESTING.md 3.3)
        int total = damageCount > 0
            ? DiceService.RollMultiple(damageCount, Mathf.Max(2, damageDice), "Special attack damage")
            : 0;
        return Mathf.Max(1, total);
    }

    /// <summary>
    /// Apply a status effect from a special attack (blinding, sickening, etc.).
    /// Uses Fortitude or Will save depending on attack definition.
    /// Supports random duration via OnHitDurationDice.
    /// </summary>
    private void ApplyStatusEffectFromSpecialAttack(CharacterController target, RangedSpecialAttackDefinition attack,
        CharacterController source = null)
    {
        if (target == null || string.IsNullOrEmpty(attack.OnHitStatusEffectType))
            return;

        // Only apply if target fails a save (if DC > 0)
        if (attack.OnHitSaveDC > 0)
        {
            SavingThrowResolver.SaveResult saveResult;
            string saveTypeName;

            if (attack.OnHitSaveIsFortitude)
            {
                saveResult = SavingThrowResolver.ResolveFortitudeSave(target.Stats, attack.OnHitSaveDC, attack.OnHitStatusEffectType,
                    SaveContext.CreatureAbility(attack.OnHitStatusEffectType, source));
                saveTypeName = "Fort";
            }
            else
            {
                saveResult = SavingThrowResolver.ResolveWillSave(target.Stats, attack.OnHitSaveDC, attack.OnHitStatusEffectType,
                    SaveContext.CreatureAbility(attack.OnHitStatusEffectType, source));
                saveTypeName = "Will";
            }

            if (saveResult.Succeeded)
            {
                _gameManager.CombatUI?.ShowCombatLog(
                    CombatLogHelper.Success("💪", $"{target.Stats.CharacterName} resists {attack.OnHitStatusEffectType} ({saveTypeName} {saveResult.Total} vs DC {attack.OnHitSaveDC})!"));
                return;
            }
        }

        // Determine duration: random 1d(OnHitDurationDice) if set, otherwise fixed OnHitDurationRounds
        int duration = attack.OnHitDurationDice > 0
            ? Random.Range(1, attack.OnHitDurationDice + 1)
            : attack.OnHitDurationRounds;

        // Apply the effect
        switch (attack.OnHitStatusEffectType.ToLower())
        {
            case "blinded":
                target.ApplyBlindedCondition(duration, "Special Attack");
                _gameManager.CombatUI?.ShowCombatLog(
                    CombatLogHelper.Debuff("🌑", $"{target.Stats.CharacterName} is blinded for {duration} round(s)!"));
                break;
            
            case "sickened":
                target.ApplySickenedCondition(duration, "Special Attack");
                _gameManager.CombatUI?.ShowCombatLog(
                    CombatLogHelper.Debuff("🤢", $"{target.Stats.CharacterName} is sickened for {duration} round(s)!"));
                break;
            
            default:
                Debug.LogWarning($"[AI] Unknown status effect type: {attack.OnHitStatusEffectType}");
                break;
        }
    }

    /// <summary>
    /// The cast option of a grappling NPC's turn (PHB p.156; CMB-101, batch 12 step 19): a grappler may cast a spell of one
    /// standard action or less with no somatic component (no verbal one while pinned, CMB-080) and makes a Concentration
    /// check; the cast core's legality refuses every other cast (GameManager.CheckCastGrappleLegality, through
    /// CheckLegalityForAI, which ranks the candidates of <see cref="TryExecuteSpellcastAction"/>). AI stopgap (batch 13
    /// catalog): a spellcaster casts instead of grappling when it is the weaker grappler (its grapple modifier below the
    /// opponent's) or is pinned; otherwise it keeps grappling. The grapple opponent is the fallback target.
    /// </summary>
    private bool TryGrappledSpellcastForAI(CharacterController npc, CharacterController fallbackTarget)
    {
        // A spellcaster, or a creature with a usable spell-like ability with a combat effect (no somatic component, so a
        // grappler may use it; PHB p.156, p.180; batch 16 step 16).
        if (npc == null || npc.Stats == null
            || !((npc.Stats.IsSpellcaster && npc.Spellcasting != null) || AiSpellLikeCandidates.HasUsableCombatAbility(npc)))
            return false;
        if (!npc.TryGetGrappleState(out CharacterController opponent, out _, out bool pinned, out _) || opponent == null)
            return false;
        bool weaker = npc.GetGrappleModifier() < TargetNumbers.GrappleModifierOf(npc, opponent);
        if (!weaker && !pinned)
            return false;
        // No score floor: a floor of 0 (as the melee routines' cast-first step has) refused the only legal cast, Blindness/Deafness
        // on the grappler, on every seed of rules/grappled-npc-casts-legal-only (batch 12 step 19 review), so the strategist's
        // scores are not calibrated to 0 for a grappled caster; any legal candidate replaces the grapple actions (AI stopgap).
        bool cast = TryExecuteSpellcastAction(npc, opponent ?? fallbackTarget);
        Debug.Log($"[AI][Grapple] {npc.Stats.CharacterName} {(cast ? "casts" : "finds no legal cast")} while grappling (weaker={weaker}, pinned={pinned}).");
        // No legal cast for want of a component in hand: take one in hand for the next turn (PHB p.156: Retrieve a Spell
        // Component, a full-round action; combat basics step 21, CMB-033). Not while pinned (only escapes then).
        if (!cast && !pinned && npc.Stats.IsSpellcaster)
        {
            string retrieveId = PickGrappleComponentToRetrieve(npc, opponent ?? fallbackTarget);
            if (retrieveId != null && _gameManager.TryRetrieveGrappleSpellComponentForAI(npc, retrieveId))
            {
                Debug.Log($"[AI][Grapple] {npc.Stats.CharacterName} retrieves a spell component while grappling (its full-round action).");
                return true;
            }
        }
        return cast;
    }

    /// <summary>
    /// The spell whose components a grappled AI caster takes in hand (combat basics step 21 review; an AI choice, AI.md): of
    /// the spells the grapple would then allow (GameManager.GetGrappleRetrievableSpells), the one the cast chooser scores
    /// highest with its component assumed in hand (ScoreCastableSpells, the same tests as the turn's cast: an active buff, an
    /// area with no aim or a spell with no target is no candidate), so the caster retrieves only for a spell it would cast.
    /// Null when none would be cast, or while it still holds the components of a spell it can cast (no swapping them each
    /// turn, which would spend every full-round action retrieving).
    /// </summary>
    private string PickGrappleComponentToRetrieve(CharacterController npc, CharacterController target)
    {
        if (_gameManager == null || npc == null || npc.Stats == null)
            return null;
        string held = npc.ComponentInHandSpellId;
        if (!string.IsNullOrEmpty(held) && npc.Spellcasting != null)
        {
            List<SpellData> castable = npc.Spellcasting.GetCastablePreparedSpells();
            if (castable != null)
                foreach (SpellData spell in castable)
                    if (spell != null && string.Equals(spell.SpellId, held, StringComparison.OrdinalIgnoreCase))
                        return null;
        }

        string bestId = null;
        float bestScore = float.NegativeInfinity;
        foreach (SpellData candidate in _gameManager.GetGrappleRetrievableSpells(npc))
        {
            string id = candidate.SpellId;
            List<AiScoredSpell> scored;
            npc.RestoreComponentInHand(id);
            try
            {
                scored = ScoreCastableSpells(npc, target, s => s != null && string.Equals(s.SpellId, id, StringComparison.OrdinalIgnoreCase), float.NegativeInfinity);
            }
            finally
            {
                npc.RestoreComponentInHand(held);
            }
            foreach (AiScoredSpell s in scored)
            {
                // The walk's defensive-casting gate (RankedSpellCandidatesBody): a spell it would not cast while threatened.
                if (AISpellcastingStrategist.EvaluateDefensiveCasting(npc, s.Spell, KnowledgeService.KnownTo(npc)) == 0)
                    continue;
                if (bestId == null || s.Score > bestScore)
                {
                    bestId = id;
                    bestScore = s.Score;
                }
            }
        }
        return bestId;
    }

    /// <summary>
    /// Runs the grapple-restricted turn. If the NPC ended the grapple without spending its standard action
    /// (releasing a pin is a free action that ends the grapple, PHB p.157, CMB-089) and is prone, it stands
    /// up here, because the stand-up gate in ExecuteNPCTurn skips grappling creatures (CMB-074).
    /// </summary>
    private IEnumerator RunGrappleTurnForAI(CharacterController npc)
    {
        yield return _gameManager.StartCoroutine(_gameManager.ExecuteGrappleRestrictedTurnForAI(npc));

        if (CanContinueTurnAfterGrappleEnded(npc) && npc.HasCondition(CombatConditionType.Prone))
            yield return _gameManager.StartCoroutine(_gameManager.TryStandUpFromProneForAI(npc));

        if (CanContinueTurnAfterGrappleEnded(npc))
            Debug.Log($"[AI][Grapple] {npc.Stats.CharacterName} is no longer grappling and still has its standard action; continuing the turn.");
    }

    /// <summary>
    /// Releasing a pin is a free action that ends the grapple (PHB p.157, CMB-089). A PC keeps its
    /// standard and move actions afterwards, so an NPC whose grapple ended this turn without spending
    /// its standard action carries on with the normal turn instead of ending it.
    /// </summary>
    private bool CanContinueTurnAfterGrappleEnded(CharacterController npc)
    {
        return npc != null
            && !npc.IsGrappling()
            && !ThreatSystem.IsMoverIncapacitated(npc)
            && npc.Actions != null
            && npc.Actions.HasStandardAction
            && _gameManager.CurrentPhase != GameManager.TurnPhase.CombatOver;
    }
}
