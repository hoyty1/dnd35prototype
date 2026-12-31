using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// GameManager partial class: the end of combat, for both sides (CORE-011, CORE-034, CORE-037, CORE-001;
/// docs/systems/PC_NPC_PARITY.md, plan step 12).
///
/// <see cref="EvaluateCombatEnd"/> is the one check. It applies <see cref="CombatEndRules"/> per team over every
/// active combatant and ends the combat in victory or defeat. Rules code calls it after anything that can drop a
/// creature: each attack, spell, maneuver and AoO resolution that already checked, the PC action menu
/// (<c>ShowActionChoices</c>, reached after every PC action), the start of a turn after ongoing damage, the end of
/// every NPC turn and every turn boundary (<c>NextInitiativeTurn</c>). So whoever drops the last creature, a PC, an
/// AI-run party member, a summon or an enemy, the combat ends no later than the end of that turn.
/// Defeat opens the defeat screen; its New Party button returns to the start menu, and from there to character creation.
/// Owner interpretations 2026-10-11 (CORE-038): a hostile creature charmed by or under the control of the party side is
/// out of the hostile side, and when both sides are out at once the dying PCs roll their stabilization checks first
/// (PHB p.145) and the party wins if any PC survives. Delegated RAW readings 2026-10-14 (CORE-038): the same predicate
/// applies to the party side (a PC, ally or summon charmed by or under the control of the hostile side is out of the
/// party side), Suggestion and Mass Suggestion are not control on either side, and "survives" means stable or better
/// when the PHB p.145 roll-out ends; the PHB p.146 recovery of an untended stable character is post-combat recovery
/// (CORE-015), not part of deciding the fight.
/// </summary>
public partial class GameManager
{
    /// <summary>True while the defeat screen waits for the player's choice; blocks world input.</summary>
    public bool WaitingForDefeatChoice { get; private set; }

    /// <summary>
    /// The shared combat-end check. Returns true when no combat is running any more: either the phase was already
    /// <see cref="TurnPhase.CombatOver"/>, or one side is now out of the fight and this call ended the combat (only the
    /// party side out is a defeat, only the hostile side out a victory). When both sides are out at once, the dying PCs
    /// first roll their stabilization checks until each is stable or dead (PHB p.145), and the party wins if any PC
    /// survives (stable or better), else it is a defeat (owner interpretation 2026-10-11; delegated RAW reading
    /// 2026-10-14 for "survives", CORE-038).
    /// Callers stop their resolution when it returns true.
    /// </summary>
    public bool EvaluateCombatEnd(string sourceContext)
    {
        if (CurrentPhase == TurnPhase.CombatOver)
            return true;

        // A creature aloft that can no longer fly falls, and a fly spell that ended aloft starts its descent, before the
        // fight is decided (batch 16 step 6, FallingRules, DR13): every creature on the ground is skipped at once.
        FallingRules.ResolveAll(GetAllCharacters());

        CombatEndRules.SideCounts sides = GetCombatEndSides();
        // The act that put a side out is complete, so a disabled creature's strenuous 1 hp for it is dealt before the
        // fight is decided (PHB p.145): a disabled last PC that drops the last foe is then at -1 and dying, and both
        // sides are out (CORE-038). Elsewhere the turn end deals it (NextInitiativeTurn).
        if ((sides.PlayersOut || sides.EnemiesOut) && SettleAllStrenuousDamage())
            sides = GetCombatEndSides();
        if (sides.PlayersOut && sides.EnemiesOut)
        {
            if (ResolvePartyDyingAfterBothSidesOut(sourceContext))
                HandleCombatVictoryDetected(sourceContext);
            else
                HandleCombatDefeatDetected(sourceContext, GetCombatEndSides());
            return true;
        }

        if (sides.PlayersOut)
        {
            HandleCombatDefeatDetected(sourceContext, sides);
            return true;
        }

        if (sides.EnemiesOut)
        {
            HandleCombatVictoryDetected(sourceContext);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Deals the 1 hp a disabled creature owes for a strenuous act (PHB p.145; CharacterController.MarkStrenuousAction),
    /// with the death cleanup when it dies of it. True when damage was dealt.
    /// </summary>
    private bool SettleStrenuousDamage(CharacterController c)
    {
        if (c == null || !c.ResolvePendingStrenuousDamage())
            return false;

        if (c.CurrentHPState == HPState.Dead)
        {
            NoteEnemyTurnedToStone(c);
            _conditionService?.CleanupOnDeath(c);
            HandleSummonDeathCleanup(c);
        }
        UpdateAllStatsUI();
        return true;
    }

    /// <summary>Settles every combatant's owed strenuous damage (<see cref="SettleStrenuousDamage"/>); true when any was dealt.</summary>
    private bool SettleAllStrenuousDamage()
    {
        bool dealt = false;
        foreach (CharacterController c in GetAllCharacters())
            if (c != null && c.StrenuousDamagePending)
                dealt |= SettleStrenuousDamage(c);
        return dealt;
    }

    /// <summary>
    /// Both sides are out at once (owner interpretation 2026-10-11, CORE-038): every dying PC rolls its stabilization
    /// check round after round (PHB p.145: 10% on d% to become stable, else it loses 1 hit point; dead at -10) until it
    /// is stable or dead, as the fight would play out with nobody left standing. Returns whether any PC survives (is not
    /// dead): a stable, unconscious, asleep or petrified PC survives, and so does a PC the hostile side has charmed or
    /// controls (it is alive). Only the party's PCs count; allies and summons do not decide the fight. Delegated RAW
    /// reading 2026-10-14 (CORE-038): the decision ends with the PHB p.145 roll-out; the PHB p.146 hourly and daily
    /// recovery rolls of an untended stable PC come afterwards, as post-combat recovery (CORE-015).
    /// </summary>
    private bool ResolvePartyDyingAfterBothSidesOut(string sourceContext)
    {
        Debug.Log($"[CombatEnd] Both sides out at once | source={sourceContext}: resolving the PCs' dying rolls before deciding (CORE-038).");
        CombatUI?.ShowCombatLog(CombatLogHelper.Info("⚖", "Both sides are down at once: the dying heroes roll to stabilize before the fight is decided."));

        bool anySurvivor = false;
        if (PCs == null)
            return false;

        for (int i = 0; i < PCs.Count; i++)
        {
            CharacterController pc = PCs[i];
            if (!CombatEndRules.IsActiveCombatant(pc) || pc.Team != CharacterTeam.Player)
                continue;

            // A dying character loses at most 9 more hit points before -10, so 10 checks always settle it.
            for (int roll = 0; roll < 10 && pc.CurrentHPState == HPState.Dying && !pc.IsDead && !pc.Stats.IsDead; roll++)
                ProcessEndOfTurnHPState(pc, rollOut: true);

            if (!pc.IsDead && !pc.Stats.IsDead)
                anySurvivor = true;
        }

        Debug.Log($"[CombatEnd] Dying rolls resolved | source={sourceContext} | survivor={anySurvivor}");
        return anySurvivor;
    }

    /// <summary>
    /// A hostile creature charmed by or under the control of a party-side creature counts as out of the hostile side
    /// (owner interpretation 2026-10-11, CORE-038; <see cref="CombatEndRules.IsControlledByTeam"/>).
    /// </summary>
    private bool IsOutOfHostileSideByPartyControl(CharacterController c)
        => CombatEndRules.IsControlledByTeam(c, CharacterTeam.Player, GetActiveConditions(c));

    /// <summary>
    /// The same predicate for the party side: a PC, ally or summon charmed by or under the control of a hostile-side
    /// creature counts as out of the party side (delegated RAW reading 2026-10-14, CORE-038; PCs and NPCs follow
    /// identical rules, owner 2026-10-07).
    /// </summary>
    private bool IsOutOfPartySideByHostileControl(CharacterController c)
        => CombatEndRules.IsControlledByTeam(c, CharacterTeam.Enemy, GetActiveConditions(c));

    // Whether each side had an active member at some point in this combat: a side whose last creature was trapped,
    // destroyed or removed has no active member left but is still out (CombatEndRules.SideCounts).
    private bool _combatPartySideSeen;
    private bool _combatEnemySideSeen;

    /// <summary>Records which sides are present when a combat starts (called from StartCombat).</summary>
    private void RecordCombatSidesAtStart()
    {
        CombatEndRules.SideCounts sides = CombatEndRules.Count(GetAllCharacters());
        _combatPartySideSeen = sides.PlayersAll > 0;
        _combatEnemySideSeen = sides.EnemiesAll > 0;
    }

    /// <summary>Forgets the sides of the last combat (combat reset, new party).</summary>
    private void ClearCombatSidesSeen()
    {
        _combatPartySideSeen = false;
        _combatEnemySideSeen = false;
    }

    /// <summary>
    /// The per-side counts that <see cref="EvaluateCombatEnd"/> applies: <see cref="CombatEndRules.Count"/> over every
    /// combatant, plus whether each side had members earlier in this combat. Also read by the scenario harness.
    /// </summary>
    public CombatEndRules.SideCounts GetCombatEndSides()
    {
        CombatEndRules.SideCounts sides = CombatEndRules.Count(GetAllCharacters(), IsOutOfHostileSideByPartyControl, IsOutOfPartySideByHostileControl);
        if (CurrentPhase != TurnPhase.CombatOver)
        {
            _combatPartySideSeen |= sides.PlayersAll > 0;
            _combatEnemySideSeen |= sides.EnemiesAll > 0;
        }
        sides.PlayersHadMembers = _combatPartySideSeen;
        sides.EnemiesHadMembers = _combatEnemySideSeen;
        return sides;
    }

    /// <summary>
    /// Registers <paramref name="defeatedTarget"/> for XP when it is out of the fight, then runs
    /// <see cref="EvaluateCombatEnd"/>. Kept for the callers that name the creature they dropped.
    /// </summary>
    private bool CheckCombatVictory(string sourceContext, CharacterController defeatedTarget = null)
    {
        RegisterDefeatedEnemyForXP(defeatedTarget, sourceContext);
        return EvaluateCombatEnd(sourceContext);
    }

    /// <summary>Hostile-side combatants still in the fight (for the "N enemies remain" log lines).</summary>
    private int GetAliveNPCCount()
        => GetCombatEndSides().EnemiesIn;

    /// <summary>
    /// Tracks <paramref name="character"/> for the encounter's XP when it is a hostile creature out of the fight. With
    /// <paramref name="countPartyControlled"/> (the victory snapshot only), a hostile creature charmed by or under the
    /// control of the party side counts too: the victory treats it as out of the hostile side (owner interpretation
    /// 2026-10-11, CORE-038), so the party overcame it in that battle (DMG p.36-37: XP for a challenge overcome, and a
    /// monster defeated in battle is one). It is not tracked during the fight, since the charm can still end.
    /// </summary>
    private void RegisterDefeatedEnemyForXP(CharacterController character, string sourceContext, bool countPartyControlled = false)
    {
        if (character == null || character.Stats == null)
            return;

        if (character.Team != CharacterTeam.Enemy)
            return;

        // DMG p.37: no XP for creatures enemies summon or otherwise add to their forces with magic; the summoner's CR
        // already covers them. Read from the creature's own flag, which outlives the summon trackers.
        if (character.WasSummoned)
            return;

        bool outOfFight = CombatEndRules.IsOutOfFight(character);
        if (!outOfFight && !(countPartyControlled && CombatEndRules.IsActiveCombatant(character) && IsOutOfHostileSideByPartyControl(character)))
            return;

        if (_defeatedEnemiesThisCombat.Contains(character))
            return;

        _defeatedEnemiesThisCombat.Add(character);
        string enemyName = string.IsNullOrWhiteSpace(character.Stats.CharacterName) ? "Unknown Enemy" : character.Stats.CharacterName;
        string cr = string.IsNullOrWhiteSpace(character.Stats.ChallengeRating) ? "—" : character.Stats.ChallengeRatingDisplay;
        Debug.Log($"[Combat] Enemy defeated tracked: {enemyName} (CR {cr}) | source={sourceContext}");
    }

    private void CaptureDefeatedEnemiesSnapshotForXP(string sourceContext, bool countPartyControlled = false)
    {
        if (NPCs == null)
            return;

        // Only creatures of this combat: a pool slot this encounter left unused is inactive but keeps the stats of the
        // creature it held before, which may be dead or dying, and would otherwise count for XP again.
        for (int i = 0; i < NPCs.Count; i++)
        {
            if (!CombatEndRules.IsActiveCombatant(NPCs[i]))
                continue;
            RegisterDefeatedEnemyForXP(NPCs[i], sourceContext, countPartyControlled);
            NoteEnemyTurnedToStone(NPCs[i]);
        }

        Debug.Log($"[XP] Defeated enemy snapshot captured | source={sourceContext} | tracked={_defeatedEnemiesThisCombat.Count}");
    }

    /// <summary>
    /// Notes an enemy that is petrified now, so that its gear, stone too, is no loot (PHB p.232). Called wherever its
    /// conditions are about to go while its body stays stone: before a death cleanup, and at the victory snapshot, since
    /// OnCombatEnded clears every condition before the loot is gathered.
    /// </summary>
    private void NoteEnemyTurnedToStone(CharacterController c)
    {
        if (c != null && c.Team == CharacterTeam.Enemy && c.HasConditionDirect(CombatConditionType.Petrified))
            _defeatedEnemiesTurnedToStone.Add(c);
    }

    /// <summary>
    /// The enemies overcome in this combat, once each: the one list for the XP award, the treasure's Encounter Level, the
    /// gear offered as loot and the session statistic.
    /// </summary>
    public List<CharacterController> GetDefeatedEnemiesForXP()
    {
        return new List<CharacterController>(_defeatedEnemiesThisCombat);
    }

    private void ClearDefeatedEnemies()
    {
        _defeatedEnemiesThisCombat.Clear();
        _defeatedEnemiesTurnedToStone.Clear();
    }

    private void HandleCombatVictoryDetected(string sourceContext)
    {
        // Idempotent: only a fight still running is won. EvaluateCombatEnd, its only caller, already returns at once once
        // the combat is over, and every cast, attack and turn boundary may call it (batch 12 step 9, CORE-039).
        if (CurrentPhase == TurnPhase.CombatOver)
            return;
        Debug.Log($"[CombatEnd] Victory detected | source={sourceContext} | frame={Time.frameCount} | phaseBefore={CurrentPhase} | waitingLootBefore={WaitingForLootCollection}");

        CurrentPhase = TurnPhase.CombatOver;
        TurnControl.CombatEnded(); // presentation only (grouped AI turns): the pacing kind
        TurnDurations.ClearCurrentAnchor(); // effects created after the fight have no initiative count (CMB-006)
        CombatUI?.SetTurnIndicator("VICTORY! All enemies defeated!");
        CombatUI?.SetActionButtonsVisible(false);

        if (LootCollectionUI == null)
            Debug.LogWarning("[LootUI] LootCollectionUI reference is null before BeginPostCombatLootCollection. Initialization will be attempted.");
        if (PartyStash == null)
            Debug.LogWarning("[LootFlow] PartyStash is null before BeginPostCombatLootCollection. Initialization will be attempted.");

        CaptureDefeatedEnemiesSnapshotForXP($"{sourceContext}.Victory", countPartyControlled: true);
        // A combat-end poison secondary can still drop the last PC: the victory then becomes a defeat (CMB-007).
        if (ResolvePendingPoisonSecondariesAtCombatEnd($"{sourceContext}.Victory") > 0
            && TurnVictoryIntoDefeatIfPartyOut($"{sourceContext}.Victory"))
            return;
        BeginPostCombatLootCollection();
        Debug.Log($"[CombatEnd] Post-combat loot collection invoked | source={sourceContext} | waitingAfter={WaitingForLootCollection} | phaseAfter={CurrentPhase}");
    }

    /// <summary>
    /// Every party-side combatant is dead, dying or unconscious, or charmed by or under the control of the hostile side
    /// (and, when both sides went out at once, no PC survived its dying rolls; CORE-038): end the combat and open the
    /// defeat screen (CORE-001).
    /// </summary>
    private void HandleCombatDefeatDetected(string sourceContext, CombatEndRules.SideCounts sides)
    {
        // Idempotent, as HandleCombatVictoryDetected: only a fight still running is lost.
        if (CurrentPhase == TurnPhase.CombatOver)
            return;
        Debug.Log($"[CombatEnd] Defeat detected | source={sourceContext} | frame={Time.frameCount} | phaseBefore={CurrentPhase} | party={sides.PlayersIn}/{sides.PlayersAll} in | enemies={sides.EnemiesIn}/{sides.EnemiesAll} in");

        CombatUI?.ShowCombatLog(CombatLogHelper.CriticalFailure("☠", "DEFEAT! Every hero is dead, dying or unconscious, or under the enemy's control."));
        CurrentPhase = TurnPhase.CombatOver;
        TurnControl.CombatEnded(); // presentation only (grouped AI turns): the pacing kind
        TurnDurations.ClearCurrentAnchor(); // effects created after the fight have no initiative count (CMB-006)
        CombatUI?.SetTurnIndicator("DEFEAT! All heroes have fallen!");
        CombatUI?.SetActionButtonsVisible(false);

        ResolvePendingPoisonSecondariesAtCombatEnd($"{sourceContext}.Defeat");
        ShowDefeatScreen();
    }

    /// <summary>
    /// The fight is over (the phase is already <see cref="TurnPhase.CombatOver"/>): every poison secondary still pending
    /// resolves now, victim by victim in initiative order, before the loot window or the defeat screen opens (CMB-007).
    /// Delegated RAW reading, 2026-11-16 (docs/systems/RULES_COVERAGE.md 4.1): DMG p.296 times the secondary 1 minute after
    /// exposure, and that minute passes before the party can loot, rest or start another fight, so it is not dropped and
    /// not carried into the next encounter. Called from <see cref="HandleCombatVictoryDetected"/>,
    /// <see cref="HandleCombatDefeatDetected"/> and OnCombatEnded; a second call finds nothing left. Creatures of the
    /// fight's initiative order come first, in that order (TurnService.OrderAtLastCombatEnd once the order is cleared),
    /// then any other active creature with a pending secondary. Returns how many secondary saves were rolled. A victory
    /// route re-checks the party side afterwards (<see cref="TurnVictoryIntoDefeatIfPartyOut"/>): a secondary that drops the
    /// last PC turns the victory into a defeat (delegated RAW reading, 2026-11-24, RULES_COVERAGE 4.1).
    /// </summary>
    private int ResolvePendingPoisonSecondariesAtCombatEnd(string sourceContext)
    {
        List<CharacterController> all = GetAllCharacters();
        bool anyPending = false;
        foreach (CharacterController c in all)
        {
            if (PoisonTiming.HasPending(c))
            {
                anyPending = true;
                break;
            }
        }
        if (!anyPending)
            return 0;

        var order = new List<CharacterController>();
        if (_turnService != null)
        {
            if (_turnService.InitiativeOrder != null && _turnService.InitiativeOrder.Count > 0)
            {
                foreach (TurnService.InitiativeEntry entry in _turnService.InitiativeOrder)
                    if (entry != null && entry.Character != null)
                        order.Add(entry.Character);
            }
            else if (_turnService.OrderAtLastCombatEnd != null)
            {
                order.AddRange(_turnService.OrderAtLastCombatEnd);
            }
        }
        order.RemoveAll(c => c == null || !all.Contains(c));
        foreach (CharacterController c in all)
            if (!order.Contains(c))
                order.Add(c);

        int resolved = PoisonTiming.ResolvePendingAtCombatEnd(order);
        Debug.Log($"[Poison] {resolved} pending secondary save(s) resolved at combat end | source={sourceContext}");
        UpdateAllStatsUI();
        return resolved;
    }

    /// <summary>
    /// After the combat-end poison secondaries of a victory route: when the party side is now out of the fight (every PC
    /// dead, dying, unconscious or under the enemy's control, <see cref="CombatEndRules"/>), the fight is lost after all:
    /// the defeat screen opens instead of the loot window, and this returns true (delegated RAW reading, 2026-11-24,
    /// docs/systems/RULES_COVERAGE.md 4.1, CMB-007). The phase is already CombatOver, so the defeat route itself is not
    /// re-entered.
    /// </summary>
    private bool TurnVictoryIntoDefeatIfPartyOut(string sourceContext)
    {
        CombatEndRules.SideCounts sides = GetCombatEndSides();
        if (!sides.PlayersOut)
            return false;
        Debug.Log($"[CombatEnd] Defeat after the combat-end poison secondaries | source={sourceContext} | party={sides.PlayersIn}/{sides.PlayersAll} in");
        CombatUI?.ShowCombatLog(CombatLogHelper.CriticalFailure("☠", "DEFEAT! Poison has felled the last hero standing."));
        CombatUI?.SetTurnIndicator("DEFEAT! All heroes have fallen!");
        CombatUI?.SetActionButtonsVisible(false);
        ShowDefeatScreen();
        return true;
    }

    private void ShowDefeatScreen()
    {
        if (Mode == SessionMode.Campaign)
            Campaign.Stage = LoopStage.Over;
        if (CombatUI == null)
        {
            Debug.LogWarning("[CombatEnd] CombatUI is null; the defeat screen cannot be shown.");
            return;
        }

        WaitingForDefeatChoice = true;
        CombatUI.ShowDefeatPanel(
            "DEFEAT",
            "Every hero is dead, dying or unconscious, or under the enemy's control.\nThe adventure is over for this party.",
            StartNewPartyAfterDefeat,
            QuitAfterDefeat);
    }

    /// <summary>Closes the defeat screen without acting on it (a world reset, a new combat).</summary>
    private void CloseDefeatScreen()
    {
        WaitingForDefeatChoice = false;
        CombatUI?.HideDefeatPanel();
    }

    /// <summary>
    /// The defeat screen's New Party button, and the end of a campaign the player gives up (<see cref="GiveUpCampaign"/>):
    /// clears the last fight (combat state, enemies, summons, grapples, loot state), gives the new party fresh gold and a
    /// fresh stash, reactivates all four party slots as at game start and reopens character creation with the start menu
    /// over it. The choice made there begins its own session; the completion of the creation runs the normal path
    /// (level-ups, then the encounter list or a campaign's first morning).
    /// </summary>
    public void StartNewPartyAfterDefeat()
    {
        const string context = "Defeat.NewParty";
        Debug.Log("[CombatEnd] New party requested after defeat.");

        CloseDefeatScreen();
        ResetCombatStateForNextEncounter(context);
        LootCollectionUI?.Close(invokeClosedCallback: false);
        ResetPostCombatLootCollectionState(context);
        AIService.ClearAuraSaveImmunities();
        FrightfulPresenceLedger.Clear();
        ClearAllMirrorImageEffects(context);
        MeleeReactionService.ClearAll();
        ClearDefeatedEnemies();
        ClearGroundItems(); // the last party's field (ITM-561)

        // Grapple links are static and keyed by controller (CMB-038); end them before the summons go.
        var everyone = new List<CharacterController>();
        if (PCs != null) everyone.AddRange(PCs);
        if (NPCs != null) everyone.AddRange(NPCs);
        for (int i = 0; i < _activeSummons.Count; i++)
            if (_activeSummons[i]?.Controller != null)
                everyone.Add(_activeSummons[i].Controller);
        foreach (CharacterController cc in everyone)
        {
            if (cc == null)
                continue;
            cc.ReleaseGrappleState("new party after defeat");
            CurseTracker.ClearForCharacter(cc); // the ability penalties with the records (CRE-291)
        }
        CurseTracker.ClearAll(); // what creatures that are gone left behind

        // Despawn summons as the post-combat rest does.
        for (int i = _activeSummons.Count - 1; i >= 0; i--)
        {
            CharacterController summon = _activeSummons[i]?.Controller;
            if (summon == null)
                continue;
            summon.ReleaseLinksOnLeavingPlay("new party after defeat"); // its feint links end now too, not at OnDestroy (CRE-311)
            Grid?.ClearCreatureOccupancy(summon);
            Destroy(summon.gameObject);
        }
        _activeSummons.Clear();
        _summonedAllies.Clear();
        _summonedEnemies.Clear();
        DestroyUnusedSummonAIProfiles(); // the despawned summons' AI profiles (AI-017)

        // A new party starts with the starting gold, the default stash and empty loop statistics.
        BeginSession(SessionMode.Skirmish);
        EnsurePartyStashInitialized();

        // All four slots are active at game start; a test preset may have deactivated some.
        foreach ((CharacterController pc, GameObject panel) in PartySlots())
            SetPCActiveState(pc, true, panel);

        if (CharacterCreationUI == null)
        {
            Debug.LogWarning("[CombatEnd] No character creation UI; keeping the current characters and opening encounter selection.");
            EnterPartyMembers();
            PromptEncounterSelection();
            return;
        }

        WaitingForCharacterCreation = true;
        CharacterCreationUI.OnCreationComplete = OnCharacterCreationComplete;
        CharacterCreationUI.OnCreationComplete4 = OnCharacterCreationComplete4;
        CharacterCreationUI.ReopenForNewParty();
        StartMenuUI?.Show();
    }

    /// <summary>The defeat screen's Quit button: the same exit as the loot screen's (stops Play mode or quits).</summary>
    private void QuitAfterDefeat()
    {
        CloseDefeatScreen();
        ExitCombatLoopToMenu();
    }
}
