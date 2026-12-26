using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// GameManager partial class: the start of a combatant's turn (batch 12 steps 5-6, docs/designs/pc_npc_parity_batch12.md;
/// docs/systems/PC_NPC_PARITY.md section 5).
///
/// Two routines hold the rules work of a turn start, the same for a PC and an NPC:
/// - <see cref="BeginCombatantTurn"/> runs once per turn from <c>OnTurnStarted</c>, before the turn routine's turn-skip
///   gate (<c>ShouldSkipTurnDueToHPState</c>), whether or not the creature can act: the ongoing effects, the cooldowns,
///   the per-turn resets, the creature's saves against the gazes it looks at (<see cref="GazeRules.SaveAtTurnStart"/>,
///   batch 16 step 12, MM p.309; CRE-326) and the turn-start combat-end check (decision D3).
/// - <see cref="BeginActingTurn"/> runs after the gate, only for a creature that acts: the perception check
///   (<see cref="PerceptionRules.ProcessTurnStart"/>, batch 12 step 8), the Turn Undead proximity check, the
///   bearer's aura (<see cref="ProcessTurnStartAura"/>, batch 13 step 19, D13), its stench
///   (<see cref="StenchRules.SaveAtBearerTurnStart"/>, batch 16 step 14, DR6) and the compulsion pass
///   (<see cref="TryRunCompulsionTurn"/>, batch 12 step 7), which stores the turn's compulsions on
///   <c>CurrentTurnStart</c> for both sides and starts a PC's forced turn.
///
/// The gate itself is <see cref="ConditionRules.DeniesAllActions(CharacterController)"/> (decision D4): only a creature
/// that can take no action at all loses its turn.
///
/// Barbarian rage passes at the barbarian's initiative count (<c>OnInitiativeCountReached</c>, <see cref="TickRageAtCount"/>),
/// like bardic music. <see cref="BeginCombatantTurn"/> never yields: the skip gate advances the turn synchronously
/// (CORE-012).
/// </summary>
public partial class GameManager
{
    /// <summary>
    /// The turn-start work of every creature, before the turn-skip gate (delegated RAW reading 2026-10-23, decision D3,
    /// docs/systems/RULES_COVERAGE.md 4.1: MM p.314, regeneration works every
    /// round; PHB p.138, durations run on the creature's own initiative count; PHB p.142, fighting defensively lasts until
    /// the creature's next turn). Returns true when the combat is over, in which case <c>OnTurnStarted</c> starts no turn
    /// routine. Concentration on a skipped turn keeps its own rule (<c>MaintainConcentrationOnSkippedTurn</c>).
    /// </summary>
    private bool BeginCombatantTurn(CharacterController actor)
    {
        if (actor == null || actor.Stats == null)
            return false;

        // The creature-to-creature lines are cached per pair of spaces for one turn (combat basics step 9; a blocker change
        // drops them at once). Pure memo: no rules effect.
        CreatureLineOfEffect.ClearCache();

        // What it pinpointed last turn is a remembered square from now on, also on a turn it loses (batch 17 step 6).
        LastKnownPositionTracker.Ensure(actor)?.BeginTurn();

        // Ongoing damage and healing at the start of the turn. A reaction to that damage (the bombardier beetle's acid
        // spray, D1) waits until the once-per-round flags are cleared, so it belongs to the new round.
        DeferAttackedReactions();
        try
        {
            HandleFlamingSphereTurnStart(actor);
            ApplyMelfsAcidArrowTurnStartDamage(actor);
            // A bleeding wound's hit point (the bat swarm's wounding, MM p.238; CRE-352).
            BleedingRules.AtTurnStart(actor, this);
            // Grease's repeated Reflex save for the creatures in the caster's areas, on the caster's turn (PHB p.237, D12).
            ApplyGreaseCasterTurnSaves(actor);
            actor.ApplyRegenerationAtTurnStart();

            // Breath weapon, ranged special and terrain manipulation cooldowns (AI-032), and the once-per-round flags
            // (the acid spray, MM p.285, D1; Cleave, PHB p.92, D7).
            actor.TickTurnCooldowns();
            actor.ClearOncePerRoundFlags();
            // Its melee attacks since its last turn start (PHB p.140's "actually being attacked"; combat basics step 10).
            ForgetMeleeAttacksBy(actor);
        }
        finally
        {
            ResumeAttackedReactions();
        }

        // The aid bonuses this creature granted end unused at the start of its next turn (PHB p.154), also on a skipped turn.
        ExpireAidBonusesAtTurnStart(actor);

        // The per-turn resets: actions, attacks of opportunity, fighting defensively and total defense (both last until
        // the creature's next turn, PHB p.142; CMB-179, also on a skipped turn), a readied counterspell, movement.
        actor.StartNewTurn();
        // Last turn's compulsions are gone; an acting turn evaluates its own (TryRunCompulsionTurn).
        actor.CurrentTurnStart.Clear();

        // A bard's fascination whose bard is gone or dead ends before the skip gate, so the creature acts this turn, PC or
        // NPC (batch 12 step 7; before, only the AI branch released it, and the gate made that branch unreachable).
        ReleaseFascinationWithoutSource(actor);

        // A stalled flier's recovery save and a fly spell's descent go on at the start of the creature's turn, also on a
        // skipped turn (DMG p.20, PHB p.232; batch 16 step 6, FallingRules). Nothing for a creature on the ground.
        FallingRules.AtTurnStart(actor);

        // The gazes this creature looks at (MM p.309: each opponent in range saves at the beginning of its turn, whatever it
        // can do on that turn): PC or NPC, before the skip gate (batch 16 step 12; CRE-326). The gate below then takes the
        // turn of a creature the gaze petrified, stunned or slew, and a gaze that ends the fight ends it in the check below.
        // First a looser stance chosen on an earlier turn takes effect (a stance holds for the round, DR38; batch 17 step 3).
        string stanceLine = GazeRules.ApplyPendingStance(actor, this);
        if (stanceLine != null)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("👁", stanceLine));
            UpdateAllStatsUI();
        }
        // Shut eyes stay blind while the stance holds, whatever cure or expiry ended a blindness (batch 16 step 13 review).
        if (GazeRules.EnsureShutEyesBlindness(actor, this))
            UpdateAllStatsUI();
        if (GazeRules.SaveAtTurnStart(actor, GetAllCharacters(), this))
            UpdateAllStatsUI();
        // The sight-triggered auras (the mummy's despair, MM p.190): the creature saves against each bearer it sees, as a
        // gaze's looker (batch 16 step 18, DR9, CRE-079).
        if (AuraTriggerRules.SightSaveAtTurnStart(actor, GetAllCharacters(), this))
            UpdateAllStatsUI();

        // Ongoing damage or a gaze at the start of the turn can drop the last creature of a side: one check for both sides (CORE-003).
        return EvaluateCombatEnd("TurnStart");
    }

    /// <summary>
    /// The turn-start rules work that runs after the turn-skip gate, only for a creature that acts this turn, PC or NPC:
    /// the perception check (<see cref="PerceptionRules.ProcessTurnStart"/>: the squares of the enemies it sees, then one
    /// Listen and one Spot check for the unseen ones, DMG p.295; CMB-094, batch 12 step 8, batch 17 step 6), the Turn Undead tracker
    /// prune and proximity check, the bearer's supernatural aura (<see cref="ProcessTurnStartAura"/>: once per round, for
    /// every bearer, AI-run, controllable or compelled; batch 13 step 19, delegated RAW reading 2026-10-29, decision D13;
    /// AI-053, CRE-039), the bearer's stench (<see cref="StenchRules.SaveAtBearerTurnStart"/>, batch 16 step 14, DR6),
    /// then the compulsion pass (<see cref="TryRunCompulsionTurn"/>).
    /// Returns true when a compulsion took a PC's turn over as a forced turn, or when the aura ended the combat (the caller
    /// then starts nothing). The PC path calls it once the turn's phase and sub-phase are set; its UI resets (off-hand and
    /// dual-wield fields, the attack sequence, the logs) stay in <c>StartPCTurn</c>. The gaze saves run before the skip
    /// gate, in <see cref="BeginCombatantTurn"/> (batch 16 step 12; CRE-326).
    /// </summary>
    private bool BeginActingTurn(CharacterController actor)
    {
        if (actor == null)
            return false;

        PerceptionRules.ProcessTurnStart(actor, GetAllCharacters(), this);
        PruneTurnUndeadTrackers();
        CheckTurnUndeadProximityBreakingForCleric(actor);

        // An aura that takes the last creature of a side out of the fight (a petrifying gaze) ends the combat here.
        if (actor.HasAuraAbility && ProcessTurnStartAura(actor) && EvaluateCombatEnd("TurnStart.Aura"))
            return true;

        // The bearer's stench, once per round at the start of its acting turn, for every bearer, PC or NPC (StenchRules;
        // batch 16 step 14, delegated RAW reading DR6, CRE-031). Sickened takes nobody out of the fight.
        if (actor.HasStenchAura && StenchRules.SaveAtBearerTurnStart(actor, GetAllCharacters(), this))
            UpdateAllStatsUI();

        return TryRunCompulsionTurn(actor);
    }

    /// <summary>
    /// The per-action part of <see cref="BeginActingTurn"/> on a delayed turn resumed in the round of the delay (combat
    /// basics step 15 review, R3), PC or NPC: the perception check (the enemies may have moved or vanished while it
    /// waited; the free Listen and Spot checks are one a round, so none is rolled again) and the compulsion pass (a fear, confusion, suggestion or turning that began while it waited decides the
    /// delayed turn: PHB p.160 delays the action, glossary p.310-311, PHB p.212). The once-a-round parts (the Turn Undead
    /// proximity check, the aura, the stench) ran at its own count. Its compulsion at that count was none (DelayRules
    /// refuses a delay to a compelled creature), so the confusion roll here is the turn's only one. Returns true when a
    /// compulsion took a PC's turn over as a forced turn.
    /// </summary>
    private bool ResumeActingTurn(CharacterController actor)
    {
        if (actor == null)
            return false;
        PerceptionRules.ProcessTurnStart(actor, GetAllCharacters(), this);
        return TryRunCompulsionTurn(actor);
    }

    /// <summary>
    /// The compulsion pass of an acting turn, the same for every actor (batch 12 step 7; delegated RAW reading 2026-10-23,
    /// decision D4, PHB p.159 turned, glossary p.310 frightened, p.311 panicked; owner decision 2026-10-23, Q1). It
    /// evaluates Confused (the d% roll, once), Suggested, Frightened or Panicked, and Turned from the shared controllers
    /// and stores the result in <c>actor.CurrentTurnStart.Compulsion</c>; the AI branches read it instead of rolling
    /// again. For a PC (the UI-controlled turn routine) a compulsion that takes the turn over starts a forced turn on the
    /// Confusion pattern: the sub-phase is Animating, the action buttons are hidden, the shared controller acts, then
    /// <c>EndCurrentTurn</c>. Returns true when it started one. An NPC's compulsions run in its AI turn, where the
    /// scenario hook still comes after the forced kinds. A frightened (not panicked) or turned PC that is not cornered and
    /// not grappling chooses its flight from the restricted menu instead (batch 13 step 20, D15, inherited owner decision
    /// Q1): <see cref="TurnCompulsion.ChoosesFlight"/> is set, the turn opens as a normal PC turn, and the action panel
    /// and the PC's handlers read the legal set's compulsion filter (ActorActionSet.CompulsionFilter); a panicked PC
    /// (PHB p.311: no other action), a cornered one and a grappling one keep the forced flight. The IsControllable fork
    /// (<c>IsPC</c>) only chooses between the two. Charmed is no turn compulsion: the charm link is a legality bit of every
    /// attack and hostile cast, both sides (AttackLegalityChecks.Charm, D14).
    /// </summary>
    private bool TryRunCompulsionTurn(CharacterController actor)
    {
        if (actor == null || actor.Stats == null)
            return false;

        TurnCompulsion compulsion = EvaluateTurnCompulsion(actor);
        actor.CurrentTurnStart.Compulsion = compulsion;

        if (!IsPC(actor))
            return false;

        if (compulsion.Confused != null)
        {
            if (compulsion.ConfusionForcesTurn)
                return BeginForcedPCTurn(actor, ExecuteConfusedForcedPCTurn(actor, compulsion.Confused));
            CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("🌀", $"{actor.Stats.CharacterName} is confused but acts normally this turn."));
        }

        // A creature under a suggestion follows its course (the bard's Suggestion, PHB p.29; CHR-026).
        if (compulsion.Suggested != null)
            return BeginForcedPCTurn(actor, ExecuteSuggestedForcedPCTurn(actor, compulsion.Suggested));

        if (compulsion.CompelsFlight)
        {
            // A frightened or turned PC with a way to flee chooses it from the restricted menu (D15, Q1; batch 13 step 20).
            if (!actor.HasCondition(CombatConditionType.Panicked) && !compulsion.Cornered && !actor.IsGrappling()
                && compulsion.FlightSources.Count > 0)
            {
                compulsion.ChoosesFlight = true;
                CharacterController source = compulsion.FlightSources[0];
                CombatUI?.ShowCombatLog(CombatLogHelper.Debuff("😱",
                    $"{actor.Stats.CharacterName} must flee from {source.Stats.CharacterName}: only flight is possible this turn ({FlightRules.Why(compulsion)})."));
                return false;
            }

            // A panicked PC (PHB p.311: it takes no other action), a cornered one and a grappling one (its escape attempt is
            // its flight; CMB-210) flee through the shared flee controller, a turned one through the shared turned flight.
            return BeginForcedPCTurn(actor, ExecuteFleeingForcedPCTurn(actor, compulsion));
        }

        return false;
    }

    /// <summary>The compulsions <paramref name="actor"/> is under now, from the shared controllers (rolls confusion once).</summary>
    private TurnCompulsion EvaluateTurnCompulsion(CharacterController actor)
    {
        var compulsion = new TurnCompulsion();

        if (TryGetConfusedTurnDecisionForAI(actor, out ConfusedBehaviorController.ConfusedTurnDecision confused))
            compulsion.Confused = confused;

        // A fascinated creature takes no actions at all, so its suggestion waits (the skip gate holds it anyway).
        if (!actor.HasCondition(CombatConditionType.Fascinated)
            && TryGetSuggestedTurnDecisionForAI(actor, out SuggestedBehaviorController.SuggestedTurnDecision suggested))
            compulsion.Suggested = suggested;

        if (TryGetFrightenedTurnDecisionForAI(actor, out FrightenedBehaviorController.FrightenedTurnDecision fear))
        {
            // A fear whose source is gone, dead or never resolved to a creature (a Mace of Terror's, CMB-178) ends here,
            // before the turn is decided, so the creature gets its normal turn instead of a flight that does nothing.
            CharacterController fearSource = fear.CasterSource;
            if (fearSource == null || fearSource.Stats == null || fearSource.Stats.IsDead)
                FrightenedBehaviorController.EndFearWithoutSource(this, actor);
            else if (FlightRules.IsFearAtRest(actor, fearSource))
                CombatUI?.ShowCombatLog(CombatLogHelper.Info("😰", $"{actor.Stats.CharacterName} neither sees nor hears {fearSource.Stats.CharacterName} any more: still shaken, it may act as it wants (DMG p.294)."));
            else
                compulsion.Fear = fear;
        }

        // Any turned creature flees (PHB p.159), whatever turned it; before batch 12 step 7 the AI branch also asked for
        // an undead, and the skip gate took every turned creature's turn.
        compulsion.Turned = actor.HasCondition(CombatConditionType.Turned);

        // What it flees from, and whether it is cornered (no flight option at the turn start), for every actor (D15; batch
        // 13 step 20): the restricted menu, the move destinations of a chosen flight and the legal set read them.
        if (compulsion.CompelsFlight)
        {
            compulsion.FlightSources = FlightRules.Sources(this, actor, compulsion);
            compulsion.Cornered = !FlightRules.HasFlightOption(this, actor, compulsion.FlightSources);
        }

        return compulsion;
    }

    /// <summary>Starts a PC's forced turn on the Confusion pattern: Animating, no action buttons, the controller acts.</summary>
    private bool BeginForcedPCTurn(CharacterController pc, IEnumerator forcedTurn)
    {
        CurrentSubPhase = PlayerSubPhase.Animating;
        CombatUI?.SetActionButtonsVisible(false);
        TurnControl.AiTurnStarting(pc); // presentation only (grouped AI turns): the pacing kind
        StartCoroutine(forcedTurn);
        return true;
    }

    /// <summary>
    /// A PC's forced flight (owner decision 2026-10-23, Q1; since batch 13 step 20, D15, only for a panicked PC, a grappling
    /// one (CMB-210) and one with no flight option at its turn start: any other frightened or turned PC chooses its flight
    /// from the restricted menu, <see cref="TurnCompulsion.ChoosesFlight"/>): a prone PC stands up first, as the AI does before its own
    /// fear branch (PHB p.143, CMB-074); then the shared flee controller (Frightened, Panicked) or the shared turned
    /// flight (<see cref="AIService.ExecuteTurnedTurn"/>), and the turn ends. A frightened (not panicked) PC that could
    /// not flee gets its action menu back instead, fear penalties and fighting defensively in force: a cornered
    /// frightened creature may fight (PHB glossary p.310).
    /// </summary>
    private IEnumerator ExecuteFleeingForcedPCTurn(CharacterController pc, TurnCompulsion compulsion)
    {
        if (pc.HasCondition(CombatConditionType.Prone) && !pc.IsGrappling())
        {
            yield return StartCoroutine(TryStandUpFromProneForAI(pc));
            if (CurrentPhase == TurnPhase.CombatOver || ThreatSystem.IsMoverIncapacitated(pc))
            {
                if (CurrentPhase == TurnPhase.PCTurn && IsCurrentTurnOf(pc))
                    EndCurrentTurn();
                yield break;
            }
        }

        if (compulsion.Fear != null)
        {
            bool panicked = pc.HasCondition(CombatConditionType.Panicked);
            var flight = new FrightenedBehaviorController.FlightResult();
            yield return StartCoroutine(ExecuteFrightenedTurnDecisionForAI(pc, compulsion.Fear, flight));
            if (!panicked && flight.Outcome == FrightenedBehaviorController.FlightOutcome.Cornered
                && CurrentPhase == TurnPhase.PCTurn && ReferenceEquals(CurrentCharacter, pc)) // the menu only for a creature still in the order (CRE-312)
            {
                CurrentSubPhase = PlayerSubPhase.ChoosingAction;
                CombatUI?.SetActionButtonsVisible(true);
                ShowActionChoices();
                yield break;
            }
        }
        else if (compulsion.Turned && _aiService != null)
            yield return StartCoroutine(_aiService.ExecuteTurnedTurn(pc));

        if (CurrentPhase == TurnPhase.PCTurn && IsCurrentTurnOf(pc))
            EndCurrentTurn();
    }

    /// <summary>
    /// A creature fascinated by a bard's Fascinate whose bard is gone or dead is no longer fascinated: the performance
    /// ends with the bard (PHB p.29). Moved from the AI turn in batch 12 step 7 so that it applies to PCs and NPCs alike,
    /// before the skip gate. Only the bard's Fascinate: a spell's fascination (Hypnotism, Rainbow Pattern, Calm Animals,
    /// Calm Emotions) lasts its duration whether or not its caster resolves to a living creature (Rainbow Pattern records
    /// only the spell's name as its source).
    /// </summary>
    private void ReleaseFascinationWithoutSource(CharacterController actor)
    {
        if (!actor.HasCondition(CombatConditionType.Fascinated))
            return;
        if (!TryGetFascinatedTurnDecisionForAI(actor, out FascinatedBehaviorController.FascinatedTurnDecision decision))
            return;
        if (decision?.Condition == null || decision.Condition.SourceId != BardicMusicRules.FascinateSourceId)
            return;

        CharacterController source = decision != null ? decision.CasterSource : null;
        if (source != null && source.Stats != null && !source.Stats.IsDead)
            return;

        RemoveCondition(actor, CombatConditionType.Fascinated);
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("👁", $"{actor.Stats.CharacterName} is no longer fascinated."));
    }

    /// <summary>
    /// A round of a raging barbarian's rage passes at its initiative count, PC or NPC, whether or not it can act (PHB p.25,
    /// rage lasts a number of rounds; decision D3; CHR-069). Called from <c>OnInitiativeCountReached</c>.
    /// </summary>
    private void TickRageAtCount(CharacterController count)
    {
        if (count == null || count.Stats == null || !count.Stats.IsBarbarian || !count.Stats.IsRaging)
            return;

        count.Stats.TickRage();
        LogRageTick(count);
    }

    // ── Delay (combat basics step 15, CMB-029; PHB p.160, design choice D2, reading R3) ─────────────────────────────────

    /// <summary>The initiative order (TurnService): the delay rule and its executor read it (DelayRules).</summary>
    internal TurnService TurnOrder => _turnService;

    /// <summary>Whether <paramref name="creature"/> is delaying now (it delayed and has not taken its delayed turn).</summary>
    public bool IsDelaying(CharacterController creature) => _turnService != null && _turnService.IsDelaying(creature);

    /// <summary>The running turn is a delayed turn (combat basics step 15).</summary>
    public bool CurrentTurnIsDelayed => _turnService != null && _turnService.CurrentTurnIsDelayed;

    /// <summary>
    /// A creature that delayed this round takes its delayed turn (TurnService.OnDelayedTurnResumed): the rest of the turn it
    /// began at its own count, PC or NPC alike. Its turn-start effects, resets and acting-turn checks ran there, so none runs
    /// again (R3: nothing at the start of its turn happens twice in a round); its actions are still unspent (it took none).
    /// The turn routines then run as for any turn: a PC's action panel (inside grouped AI turns its return is the stop
    /// point, TurnControl.PlayerControlReturned) or the NPC turn.
    /// </summary>
    private void OnDelayedTurnResumed(CharacterController character)
    {
        if (character == null || character.Stats == null)
            return;
        if (CurrentPhase == TurnPhase.CombatOver)
        {
            TurnDurations.ClearCurrentAnchor();
            return;
        }

        // Conditions may have changed while it waited (staggered, nauseated): its action limits follow them.
        character.RefreshActionLimits();
        // It made no attack on its own turn before it delayed (DelayRules), so an attack it made meanwhile was an attack of
        // opportunity, no attack of this turn (PHB p.137; step 15 review): it may still delay again or fight defensively.
        character.HasAttackedThisTurn = false;
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("⏳", $"{character.Stats.CharacterName} acts on its delayed turn (initiative {_turnService?.GetInitiative(character)?.Total})."));
        GameEventSystem.Instance.Publish(new TurnStartedEvent
        {
            Character = character,
            IsPC = IsPC(character),
            RoundNumber = CurrentRoundNumber,
            DelayedTurn = true,
            ResumesDelayedTurn = true,
        });

        if (IsPC(character))
            StartPCTurn(character, resumesDelayedTurn: true);
        else
        {
            TurnControl.AiTurnStarting(character); // presentation only (grouped AI turns): the pacing kind
            StartCoroutine(SingleNPCTurnFromInitiative(character, resumesDelayedTurn: true));
        }
    }

    /// <summary>A delaying creature's own count came up first (TurnService.OnDelayLost): the delayed action is lost (PHB p.160).</summary>
    private void OnDelayLost(CharacterController character)
    {
        if (character == null || character.Stats == null)
            return;
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("⏳", $"{character.Stats.CharacterName}'s own initiative count comes up before it acted: its delayed action is lost (it takes its regular turn and may delay again)."));
    }

    /// <summary>
    /// A turn suspended by a delay in round <paramref name="suspendedRound"/> ends before <paramref name="character"/>'s
    /// next turn starts (TurnService.OnSuspendedTurnClosing: a lost delay, or a delayed turn taken in the next round;
    /// combat basics step 15 review, delegated RAW reading (4), PHB p.160): its end-of-turn effects run now, before that
    /// count is reached, so a spell it did not concentrate on lapses (PHB p.176), True Strike and a smite expire, the
    /// conditions that end at its turn's end end, and an average or worse flier that kept no forward speed stalls or lands
    /// (DMG p.20). The dying roll waits for the end of its next turn (<see cref="RunEndOfTurnEffects"/>).
    /// </summary>
    private void OnSuspendedTurnClosing(CharacterController character, int suspendedRound)
    {
        if (character == null || character.Stats == null || character.Stats.IsDead || character.IsRemovedFromPlay)
            return;
        if (CurrentPhase == TurnPhase.CombatOver)
            return;
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("⏳", $"{character.Stats.CharacterName}'s turn of round {suspendedRound}, suspended by its delay, ends."));
        RunEndOfTurnEffects(character, suspendedRound, closingSuspendedTurn: true);
        EvaluateCombatEnd("SuspendedTurnClosing");
        UpdateAllStatsUI();
    }

    /// <summary>
    /// The Delay button (combat basics step 15, D2; PHB p.160): the creatures in initiative order to act after (this round,
    /// then next round), and "until my next turn"; the pick runs the catalog's delay entry through
    /// <see cref="RunPlayerAction"/>, whose EndTurn follow-up ends the turn without its end-of-turn effects.
    /// </summary>
    public void OnDelayButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null || pc.Stats == null)
            return;
        ActionDefinition def = ActionCatalog.Get(ActionIds.Delay);
        Legality start = def != null && def.Executor != null ? def.Executor.CanStart(pc) : Legality.Refused(LegalityBar.Other, "no executor");
        if (!start.Ok)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{pc.Stats.CharacterName} cannot delay now ({start.Reason})."));
            ShowActionChoices();
            return;
        }

        List<CharacterController> choices = DelayChoices(pc);
        var labels = new List<string>();
        foreach (CharacterController c in choices)
            labels.Add(DelayLabel(pc, c));
        choices.Add(pc);
        labels.Add(DelayUntilNextTurnLabel);

        CombatUI?.ShowPickUpItemSelection(
            actorName: pc.Stats.CharacterName,
            itemOptions: labels,
            onSelect: index =>
            {
                if (index < 0 || index >= choices.Count)
                {
                    ShowActionChoices();
                    return;
                }
                // The entry's UiAfter EndTurn ends the turn at once (EndActivePCTurn): no other action may start meanwhile
                // (a refusal returns the action panel through ShowActionChoices).
                CurrentSubPhase = PlayerSubPhase.Animating;
                RunPlayerAction(ActionContext.For(ActionIds.Delay, pc, ActorSource.Ui, choices[index]));
            },
            onCancel: () => ShowActionChoices(),
            titleOverride: "Delay",
            bodyOverride: $"{pc.Stats.CharacterName} takes no action now and acts right after the creature you pick (PHB p.160):");
    }

    /// <summary>
    /// The creatures the Delay list offers: DelayRules.Choices, under fair information as the initiative strip has them
    /// (PartyView.StripName, batch 17 step 22): one the party does not know of is left out, one that died unseen is not, since its
    /// entry going would tell.
    /// </summary>
    internal List<CharacterController> DelayChoices(CharacterController pc)
        => DelayRules.Choices(pc, _turnService, evenDead: PartyView.InForce).FindAll(c => PartyView.StripName(c) != null);

    /// <summary>The Delay list's label of <paramref name="c"/>: its name on the strip, its count unless it is unseen (the strip shows where in the order it is, no number), and the round.</summary>
    internal string DelayLabel(CharacterController pc, CharacterController c)
    {
        string name = PartyView.StripName(c);
        TurnService.InitiativeEntry entry = _turnService.GetInitiative(c);
        string count = entry == null ? "surprised, no initiative yet, " // it rolls after the surprise round
            : name == PartyView.UnseenName ? string.Empty : "initiative " + entry.Total + ", ";
        return $"Act after {name} ({count}{(DelayRules.ActsNextRound(pc, c, _turnService) ? "next round" : "this round")})";
    }

    /// <summary>The Delay list's last option: wait until its own next count (the delayed action is then lost).</summary>
    public const string DelayUntilNextTurnLabel = "Until my next turn (the delayed action is lost at my own count)";

    /// <summary>
    /// The Start Full-Round button (combat basics step 22, CMB-278; PHB p.142): the full-round actions the PC could start
    /// (StartedFullRoundRules.Candidates: its heavy crossbow's load, a coup de grace on each adjacent helpless foe, each
    /// 1-round spell it can cast); the pick runs the catalog's start entry through <see cref="RunPlayerAction"/>. Next turn
    /// the PC completes it with the action's own button (Reload, the Special Attack menu, Cast Spell) for a standard action.
    /// </summary>
    public void OnStartFullRoundButtonPressed()
    {
        CharacterController pc = ActivePC;
        if (pc == null || pc.Stats == null)
            return;
        ActionDefinition def = ActionCatalog.Get(ActionIds.StartFullRound);
        Legality start = def != null && def.Executor != null ? def.Executor.CanStart(pc) : Legality.Refused(LegalityBar.Other, "no executor");
        if (!start.Ok)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Warning("⚠", $"{pc.Stats.CharacterName} cannot start a full-round action now ({start.Reason})."));
            ShowActionChoices();
            return;
        }

        List<StartedFullRoundAction> choices = StartFullRoundChoices(pc);
        var labels = new List<string>();
        foreach (StartedFullRoundAction c in choices)
            labels.Add(StartFullRoundLabel(c));

        CombatUI?.ShowPickUpItemSelection(
            actorName: pc.Stats.CharacterName,
            itemOptions: labels,
            onSelect: index =>
            {
                if (index < 0 || index >= choices.Count)
                {
                    ShowActionChoices();
                    return;
                }
                StartedFullRoundAction pick = choices[index];
                ActionContext ctx = ActionContext.For(ActionIds.StartFullRound, pc, ActorSource.Ui, pick.Target);
                ctx.Variant = pick.Variant;
                ctx.Spell = pick.Spell;
                ctx.CoreRequest = pick;
                CurrentSubPhase = PlayerSubPhase.Animating;
                RunPlayerAction(ctx);
            },
            onCancel: () => ShowActionChoices(),
            titleOverride: "Start Full-Round Action",
            bodyOverride: $"{pc.Stats.CharacterName} spends a standard action to start a full-round action and completes it next round with another standard action (PHB p.142):");
    }

    /// <summary>What the Start Full-Round list offers: StartedFullRoundRules.Candidates, with no coup de grace on a foe the character does not see (PartyView.CanPick, batch 17 step 22).</summary>
    internal static List<StartedFullRoundAction> StartFullRoundChoices(CharacterController pc)
        => StartedFullRoundRules.Candidates(pc).FindAll(c => c.Kind != StartedFullRoundKind.CoupDeGrace || PartyView.CanPick(pc, c.Target));

    /// <summary>The Start Full-Round list's label of <paramref name="c"/>: "Load ...", "Coup de grace: ..." or "Cast ...".</summary>
    public static string StartFullRoundLabel(StartedFullRoundAction c)
    {
        if (c == null)
            return "";
        switch (c.Kind)
        {
            case StartedFullRoundKind.Reload:
                return "Load " + (c.Weapon != null ? c.Weapon.Name : "weapon");
            case StartedFullRoundKind.CoupDeGrace:
                return "Coup de grace: " + (c.Target != null && c.Target.Stats != null ? c.Target.Stats.CharacterName : "?");
            default:
                return "Cast " + (c.Spell != null ? c.Spell.Name : "?") + (string.IsNullOrEmpty(c.CastingClass) ? "" : " (" + c.CastingClass + ")");
        }
    }

    /// <summary>The combat log line of a rage tick: the rounds left, or the end of the rage and the fatigue.</summary>
    private void LogRageTick(CharacterController barbarian)
    {
        CharacterStats s = barbarian.Stats;
        if (!s.IsRaging)
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Info("", $"😫 {s.CharacterName}'s rage has ended! Now fatigued."));
            UpdateAllStatsUI();
        }
        else
        {
            CombatUI?.ShowCombatLog(CombatLogHelper.Damage("⚡", $"{s.CharacterName}: Rage - {s.RageRoundsRemaining} rounds remaining"));
        }
    }
}
