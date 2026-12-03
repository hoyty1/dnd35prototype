> Verified against commit f29d07f (2026-11-16) on 2026-11-16 (every claim re-checked in the code; not verified in Play mode).

# AI, encounters & UI

This part covers how non-player combatants choose actions, how an encounter's enemies are picked and placed, and how the code-built UI is organised. Grid geometry and the combat rules that the AI calls into are described in [Combat & grid](combat-and-grid.md#combat--grid). Behaviour here was checked by reading code; none of it was re-checked in Play mode.

This part is an overview. The deep references are [systems/AI.md](../systems/AI.md) for enemy AI (full turn pipeline, every routine and hook, the combat options the AI can and cannot use, rules deviations, extension playbooks) and [systems/ENCOUNTERS.md](../systems/ENCOUNTERS.md) for encounter generation (DMG tables, CR/EL/XP math, treasure, DMG coverage).

## NPC AI: two-axis configuration

Detail, status and backlog for every NPC AI section below: [systems/AI.md](../systems/AI.md).

Each NPC's AI is set by two independent fields on `NPCDefinition` (Assets/Scripts/Character/Creatures/NPCDatabase.cs:895-896):

| Field | Enum | Selects | Where it is consumed |
|---|---|---|---|
| `AIBehavior` (default `AggressiveMelee`) | `NPCAIBehavior`: AggressiveMelee, RangedKiter, DefensiveMelee, Ranged (NPCDatabase.cs:1118) | The tactical routine in AIService | `GameManager.SetupEnemyEncounter` appends it to the parallel list `GameManager._npcAIBehaviors` (GameManager.NPCSetup.cs:306). `GameManager.GetNPCBehaviorForAI` reads it back by `NPCs.IndexOf(npc)` |
| `AIProfileArchetype` (default `None`) | `NPCAIProfileArchetype`, 23 values (NPCDatabase.cs:1087) | The `AIProfile` subclass that scores targets, maneuvers, charges and spells | `GameManager.BuildRuntimeAIProfile` (GameManager.NPCSetup.cs:1218), called from `InitializeNPCFromDefinition`, sets `CharacterController.aiProfile` |
| `AIPersonality` (default null) | A trait spec string, e.g. `"Sadistic:0.7,Berserker:0.3"` (batch 14 step 4; three test creatures carry one) | The weighted personality that biases the AI's choices (read since batch 14 step 5 at the target and coup de grace sites, since step 6 at the charge, movement and out-of-reach sites; AI.md 6.9, 6.10) | `InitializeNPCFromDefinition` builds `CharacterController.Personality` with `PersonalityFactory.Create` right after the AIControl flags (validated against the cognition tier, alignment and whether the creature has spells; a dropped trait logs one warning); `ResetForNewCreature` clears it. `NPCDefinition.Clone` and the zombie, skeleton and lycanthrope `CopyDefinitionFields` copy it. See `docs/systems/AI.md` 6.8 |

In short, the profile decides whom to attack and with what, and the behavior decides whether the NPC closes to melee, kites or holds back. Some profiles bypass the behavior entirely (see the routing table below).

Check these before changing either axis:

- Profiles are never loaded from assets. `BuildRuntimeAIProfile` creates one for every NPC at every spawn from the type `GameManager.RuntimeAIProfileTypeFor` picks (batch 13 step 8), tracked as `CreateRuntimeAIProfile<T>()` tracks it: `AIProfile.CreateRuntime(type)` (or `CreateRuntime<T>()`) creates the instance and its virtual `ApplyRuntimeDefaults` writes the tuning (not `OnEnable`, so an `.asset` would keep its Inspector values; there are none, so tune profiles in code). The GameManager tracks each instance and destroys it when it is replaced, when its pool slot is reused, when a non-pool NPC is evicted, and for a summon once it is despawned (after each despawn loop and at the combat reset; batch 13 step 2, AI-017). A bare `ScriptableObject.CreateInstance` of a subclass, and an `.asset` made from its Create menu entry, start from the base `AIProfile` defaults, not the type's tuning.
- A new profile class needs a new `NPCAIProfileArchetype` value, a `case` in `RuntimeAIProfileTypeFor` (`AIProfileFrameworkTests` checks that every value but None maps to a profile), and the archetype set on the NPC definitions. Assigning `aiProfile` by hand is overwritten at spawn. `AI/Custom/CustomAIExample.cs` is not wired to any archetype.
- `None` becomes `Animal` only when `CreatureType` is "Animal"; otherwise it is the only archetype with a null profile (the profile-less path). Since batch 13 step 8 (AI-004, owner question Q4's default) `Brute` (29 definitions) gets `BruteAIProfile`, and `Caster` (2) gets `SpellcasterAIProfile` only when the creature spawns with spells (`GameManager.DefinitionGivesSpells`), else `BruteAIProfile`.
- `NPCAIBehavior.Ranged` runs the RangedKiter routine like `RangedKiter`, with or without a profile (`AIService.RoutesToRangedTurn`, batch 13 step 8, AI-003). It is used by the gauth, beholder, rakshasa and the skeleton archer template.
- Other code also writes these fields: `DungeonEncounterSpawner.UpdateAIForClass` (DMG spawns with class levels), and the Skeleton, Zombie and Lycanthrope templates. The armor-targeting and shield-bash test encounters bypass both fields and replace `npc.aiProfile` directly after spawn (GameManager.NPCSetup.cs:311-323); Summon Swarm also assigns `SwarmAI`/`IndiscriminateSwarmAI` directly (Spell/Resolution/GameManager.SpellCasting.cs:634, 774). `NPCTemplateAIConfigurator.ConfigureDefinition` is reached only through `QuickSpawnSystem`, and only tests call that.
- `_npcAIBehaviors` must stay index-aligned with `GameManager.NPCs`. `SetupEnemyEncounter` adds a placeholder entry when an ID is unknown (ENC-001). Summons keep the lists aligned: `SpawnSummonedCreature` adds to both and `DespawnSummonWithEffect` removes from both (GameManager.SpellCasting.cs); the Greater Lion's Shield's lion spawns through the same path since batch 12 step 24 (`SpawnItemSummon`, CRE-005). A missing index falls back to AggressiveMelee.

## NPC AI: the turn, end to end

```
TurnService.StartTurnAtCurrentIndex -> OnTurnStarted
  GameManager.OnTurnStarted (_Core/GameManager.cs)
    ConditionService.OnTurnStart (CMB-006), TurnStartedEvent, domain powers
    BeginCombatantTurn(actor), every creature (_Core/GameManager.TurnStart.cs; batch 12 step 6, D3):
                           Flaming Sphere, Melf's Acid Arrow, regeneration, TickTurnCooldowns,
                           once-per-round flags, Aid Another expiry, StartNewTurn,
                           the gaze saves (GazeRules.SaveAtTurnStart, batch 16 step 12, MM p.309:
                           also for a creature that cannot act; the skip gate then takes the turn
                           of a looker the gaze disabled), combat-end check (ended -> stop)
    non-PC branch: StartCoroutine(SingleNPCTurnFromInitiative)  _Core/GameManager.NPCTurns.cs:35
      ShouldSkipTurnDueToHPState (ConditionRules.DeniesAllActions, D4) -> NextInitiativeTurn, stop
                           (a disabled NPC acts, PHB p.145; nauseated, pinned, panicked, turned act)
      BeginActingTurn(npc): perception (PerceptionRules.ProcessTurnStart, every actor, batch 12
                           step 8), Turn Undead proximity, the bearer's aura (ProcessTurnStartAura, batch 13 step 19), compulsion pass (TryRunCompulsionTurn ->
                           npc.CurrentTurnStart.Compulsion; batch 12 step 7)
      behavior = GetNPCBehaviorForAI(npc)                  _Core/GameManager.cs
      yield AIService.ExecuteNPCTurn(npc, behavior)        Services/AIService.cs
        Confused / Charmed / Fascinated / Suggested / Frightened-Panicked / Turned (the stored
        compulsions; the Turned flight is ExecuteTurnedTurn; may end the turn)
        Animate Rope escape attempt
        SelectBestTarget; none -> ExecuteSearchTurnWhenNoTargets, reselect, else stop
        grappling -> keep a concentration spell (TryMaintainConcentrationTurn) or cast (TryGrappledSpellcastForAI), else AIService.RunGrappleTurnForAI -> GameManager.ExecuteGrappleRestrictedTurnForAI -> GameManager.AI_GrappleRestrictedTurn
                     (a GameManager partial inside Combat/Maneuvers/GrappleSystem.cs)
        free-action ranged special such as Spittle
        inside a Resilient Sphere -> stop
        routing (table below)
      EvaluateCombatEnd (either side out -> victory or defeat), else NextInitiativeTurn
```

Routing, checked in this order (`AIService.ExecuteNPCTurnBody`, from the swarm test on; between the swarm test and the summon test a non-summon first tries Lay on Hands and Turn Undead, and after the summon test come a held touch charge, bardic music, keeping a concentration spell up and Wild Shape (an NPC already wild-shaped then runs `ExecuteAggressiveMeleeTurn`), each of which can end the turn; `ExecuteNPCTurn` wraps the body and then delivers a touch charge the AI cast and held this turn):

| Condition | Routine |
|---|---|
| Profile is `SwarmAI` or `IndiscriminateSwarmAI` | `ExecuteSwarmTurn` |
| `GameManager.IsSummonedCreature(npc)` | `ExecuteSummonedCreatureTurnForAI` -> `GameManager.AI_SummonedCreature` (GameManager.NPCTurns.cs:86): follows the `SummonCommand` (AttackNearest/ProtectCaster), retreats at 30% HP, then attacks via `NPCPerformAttack` (trips as a sequence step; a templated summon's smite is declared there, `TryNPCDeclareSmite`, CHR-020). It never casts; the profile is not used for routing or targeting (only the hooks inside `NPCPerformAttack` see it) |
| Profile is `HealerAIProfile` | Healer branch. `DetermineActionPriority` returns CriticalHealing, Healing, Buffing, OffensiveSpell or PhysicalAttack. PhysicalAttack runs RangedKiter if `DetermineCombatMode` is Ranged, else DefensiveMelee or AggressiveMelee per behavior. Healing (only with a castable cure, `HasCastableCure`) casts a cure through `TryExecuteSpellcastAction` on `GetPriorityHealTarget`; when none reaches a patient, `RunHealerApproach` (`AIProfile.ChooseHealerApproach`, batch 14 step 12) steps or moves beside it and cures, or moves toward it, else today's walk over every castable spell runs; Buffing casts with no fallback target. OffensiveSpell, and a heal or buff that fails, fall through to RangedKiter |
| Profile is `DragonAIProfile` | `ExecuteDragonTurn`: weighs its best spell, its breath (every mode, `BreathValue.ThisTurn`, batch 16 step 11) and its melee in expected hit points (`ChooseBreathOption`, was `ChooseDragonOption`, batch 15 step 14), then casts, positions and breathes, or charges and melees |
| Any other profile, behavior DefensiveMelee | `ExecuteDefensiveMeleeTurn`: targets `SelectLowestHPEnemy` and withdraws below 30% HP |
| Any other profile, behavior RangedKiter, behavior Ranged when the NPC has ranged means (`AIService.RunsRangedRoutine`), or `profile.CombatStyle == Ranged` | `ExecuteRangedKiterTurn` |
| Any other profile | `ExecuteAggressiveMeleeTurn` |
| No profile | `switch (behavior)`; `Ranged` runs RangedKiter when the NPC has ranged means (`RunsRangedRoutine`), else AggressiveMelee; the default case goes to AggressiveMelee |

`CombatStyle.Mixed` (Abjurer, Dragon) counts as melee for routing.

Conventions for this code:

- **The `*ForAI` wrappers.** AIService reaches GameManager only through public members: mainly the 40 `*ForAI` wrappers (locations and the add-a-wrapper rule under [Cross-cutting conventions](../ARCHITECTURE.md#cross-cutting-conventions)), plus `CombatUI` and `StartCoroutine`. GameManager performs the actions: `NPCPerformAttack` (GameManager.NPCTurns.cs:1034), `TryNPCPerformSpellCast` (GameManager.NPCTurns.cs; the shared cast core through `RunCastSync` since batch 11 step 8), `NPCExecuteBreathWeaponForAI` (GameManager.NPCTurns.cs:1368), and `NPCExecuteCharge` (Combat/Maneuvers/SupportActions.cs:1736).
- **Coroutines.** AIService is a MonoBehaviour on the GameManager object (GameManager.cs:514), but it starts nested coroutines with `_gameManager.StartCoroutine`. Pacing waits keep their seconds at each site but go through `CombatPacing.Wait` (`Combat/Pacing/CombatPacing.cs`, grouped AI turns step 1; divided by the AI speed factor `GameSettings.aiTurnSpeed` on AI-decided turns since step 6; [combat-and-grid.md](combat-and-grid.md#turn-structure)). After every movement yield the routines re-check `npc.Stats.CurrentHP <= 0`, because area damage during movement can kill; new routines must do the same.
- **Target selection.** `AIService.SelectBestTarget` works in this order (the Mirror Image priority target that used to win outright was removed in batch 11 step 26 with the image tokens, AI-036). (1) Candidates are living enemies per `TeamUtility.IsEnemy`, which pairs only Player with Enemy, so a `CharacterTeam.Neutral` character is never a candidate. The charm source, the fear source, a target behind a Resilient Sphere and a Sanctuary target this NPC already failed to save against (or, for a mindless undead, any Hide from Undead target) are removed; nothing is rolled (`WardSaveLedger.Predict`, batch 12 step 12), and an unrolled Sanctuary scores lower. A Hide from Undead target an intelligent undead has not seen through is concealed from it (`WardSaveLedger.IsHiddenFromUndead`), so it falls in the concealed groups below. (2) Visible targets come first, then Listen-pinpointed concealed targets, then tracked concealed ones. (3) Within a group, `SelectBestTargetFromCandidates` tries `PriorityTargetName` (from `NPCDefinition.AITargetPriority`), then armor-priority targeting (the `AIControlFlags.ArmorPriorityTargeting` flag on `CharacterController.AIControl`, set from the "Uses Armor-Based Targeting" control tag at spawn; before the profile since batch 13 step 7, AI-053), then `profile.ScoreTarget`, then a default heuristic. Every score term about the target reads typed facts through `KnowledgeService.ViewOf(observer, subject)` (`Assets/Scripts/AI/Knowledge/`, batch 13 step 7: the omniscient provider until batch 17; a profile's `TagPriority` strings parse into `FactQuery` and match whole, AI-078; `docs/systems/AI.md` 6.6). The function runs several times per turn, so it rolls nothing: the ward saves are rolled once per attacker and casting at the attack's commit (`AttackLegality.CommitWard`; AI-005 fixed in batch 12 step 12).

- **The attack guard** (batch 13 step 5, decision D1): `SelectBestTarget` takes an optional filter, and the routines pick their weapon-attack target with `SelectGuardPassingTarget` (the filter `AiAttackGuard.Passes`: reach and a reach weapon's dead zone, range, ammunition, a loaded or reloadable crossbow, the shared legality). With no such target the profile's out-of-reach alternatives run through `RunAIAction` (`AiOutOfReach.Run`, design choice C1); `GameManager.NPCPerformAttack` refuses an attack the guard would refuse before anything is spent. Details: [docs/systems/AI.md 5.10](../systems/AI.md#510-the-attack-guard-and-the-out-of-reach-alternatives-batch-13-step-5).

## NPC AI: profiles

The base class is `AIProfile` (AI/AIProfile.cs, namespace `DND35.AI`). There are 20 concrete subclasses in AI/Profiles (namespace `DND35.AI.Profiles`). AIService, the strategist and the tracker are in the global namespace.

| Archetype | Class | CombatStyle | Notes |
|---|---|---|---|
| Animal (or None with CreatureType "Animal") | AnimalAIProfile | Melee | Picks a specialty (Grappler/Tripper/PackHunter) from the creature's abilities. The GameManager grapple code in Combat/Maneuvers/GrappleSystem.cs also checks for this profile |
| Humanoid | HumanoidAIProfile | Melee | Disciplined melee |
| Berserk | BerserkAIProfile | Melee | Prefers wounded targets, low caution |
| Grappler | GrapplerAIProfile | Melee | Trip and disarm also enabled; the base maneuver order is Trip > Disarm > Sunder > BullRush > Grapple (an overrun is a planned move, `ShouldOverrun`) |
| Ranged | RangedAIProfile | Ranged | Keeps distance, prefers lightly armored targets |
| Healer | HealerAIProfile : SpellcasterAIProfile | Ranged | Has its own routing branch |
| Spellcaster | SpellcasterAIProfile | Melee (inherited default) | Casts on RangedKiter, and first on the melee routines when it has a combat spell (batch 13 step 8) |
| Evoker, Necromancer | EvokerAIProfile, NecromancerAIProfile : SpellcasterAIProfile | Ranged | School priority 10 for its own school |
| Abjurer | AbjurerAIProfile : SpellcasterAIProfile | Mixed | Routed as melee, which casts first |
| UndeadMindless | UndeadMindlessAIProfile | Melee | Attacks the nearest enemy, no maneuvers |
| Undead, UndeadTactical | UndeadTacticalAIProfile | Melee | Spreads paralysis, coup de grace |
| UndeadBrute | UndeadBruteAIProfile | Melee | Ignores AoOs |
| UndeadIncorporeal | UndeadIncorporealAIProfile | Melee | Prefers targets with low touch AC |
| Vampire | VampireAIProfile : SpellcasterAIProfile | Melee | Its melee routine casts first, but the vampire has no spells (the MM p.250 sample is a fighter 5; its old lists were deleted in batch 15 step 9, Q3), so it never casts |
| Lich | LichAIProfile : SpellcasterAIProfile | Ranged | Routed to RangedKiter; prepares its listed spells and fills its other slots since batch 15 step 6 (SPL-015 fixed), not yet watched casting in a fight |
| Swarm, IndiscriminateSwarm | SwarmAI, IndiscriminateSwarmAI | Melee | Own routine; the indiscriminate variant ignores teams |
| Dragon | DragonAIProfile | Mixed | Own routine. Per-turn state lives on the instance, so never share one instance between NPCs |
| Brute (and Caster without spells) | BruteAIProfile | Melee | Plain melee, no maneuver flags, no aggressive grapple, no forced coup de grace (Q4's default, batch 13 step 8) |
| None (not an Animal) | none | n/a | `RuntimeAIProfileTypeFor` returns null |

The live virtual hooks on `AIProfile` are `ShouldTryCastBeforeMelee`, `GetOutOfReachAlternatives`, `ShouldDeclareSmite`, `ChooseBardicMusic`, `ChooseLayOnHandsTarget`, `ShouldTurnUndead`, `ShouldRage`, `ChooseWildShapeForm`, `ShouldUseFlurryOfBlows`, `ShouldHoldWithImprovedGrab`, `ShouldSkipImprovedGrab`, `ShouldCounterTrip`, `ShouldFeint`, `ChooseManeuverItem`, `ChooseGrappleMoveDestination`, `ChooseGrappleEscapeSquare`, `ShouldOpposeGrappleEscape`, `ShouldBlockOverrun`, `ShouldOverrun`, `ScoreTarget`, `ShouldPreferCharge`, `ShouldIgnoreUnconsciousTargets`, `ShouldSwitchTargetsMidFullAttack`, `ShouldTakeFiveFootStepToContinueFullAttack`, `ShouldUseCoupDeGrace`, `ShouldIgnoreAoO`, `TryEnsureWeaponFallback`, `ShouldInitiateGrapple`, `GetPreferredManeuver`, `ChooseBullRushPush` (stay or follow after a successful bull rush, called through `AIService.ChooseBullRushPush`; default: follow for the maximum), `ChooseHasteNaturalAttackIndex` and `ScoreHasteNaturalAttack` (which natural attack Haste's extra attack uses, called through `GameManager.ChooseHasteNaturalAttackIndexForAI` by the NPC melee sequence and the NPC pounce; default: the static scoring in `AI/NaturalAttackChoice.cs`, also used for an NPC without a profile), `ShouldMaintainConcentration` (keep a concentration spell up with the standard action, called through `AIService.TryMaintainConcentrationTurn`, also for a grappling caster; default `DefaultShouldMaintainConcentration`, batch 11 step 16) and `GetRangedAoORiskToleranceMultiplier`, plus the virtual properties `PrioritizeVisibleTargets` and `ConcealmentPenaltyMultiplier` (read by AIService target scoring). `ShouldEscapeGrapple` is never called. Several fields are assigned but never read: `Aggression`, `SwitchTargetsOften`, `Movement.MaintainDistance`, `Movement.UseCover`, `Maneuvers.UsePowerAttack/UseAidAnother/UseCombatExpertise`, `SpellcasterAIProfile.FleeHealthThreshold` and `HealerAIProfile.StayNearWoundedAllies`. No profile can make an NPC flee (AI-010). The only retreats are hard-coded: the DefensiveMelee withdraw below 30% HP (`AIService.ExecuteDefensiveMeleeTurn`), the non-controllable summon retreat at 30% HP (GameManager.NPCTurns.cs:108), the animal grapple escape below 25% HP (AnimalAIProfile.cs:199), the dragon's step away after breathing (`AIService.ExecuteDragonTurn`), the RangedKiter's distance keeping, and condition-forced fleeing (Confused and Frightened). See [Morale and fleeing](../systems/AI.md#89-morale-and-fleeing) in systems/AI.md. The AI never toggles Power Attack or Combat Expertise.

## NPC AI: spellcasting

```
AIService.TryExecuteSpellcastAction              requires a standard action and Stats.IsSpellcaster
  ScoreCastableSpells (behind SelectSpell)       castable prepared spells plus spontaneous metamagic (AiMetamagicPlanner) and cleric and druid conversion (AiConversionPlanner) candidates, best score first;
                                                 the cast core's caster tests (CheckCasterLegalityForAI)
    AIControlFlags.MagicMissileOnly (from the "AI:MagicMissileOnly" tag at spawn) -> Magic Missile or nothing
    skip Buff/Illusion spells already active with > 1 round left (or indefinite)
    score = SpellcasterAIProfile.ScoreSpell      bounded school term (0-12) + EvaluateAOECast + strategist
         or AISpellcastingStrategist.ScoreSpellComprehensive (no caster profile)
                                                 in expected hit points (SpellValue.Effect + terms, batch 15 step 12);
                                                 a candidate scoring 0 or less (doing nothing) is dropped
  per candidate, best first (RankedSpellCandidates; batch 11 step 22):
  AISpellcastingStrategist.EvaluateDefensiveCasting  0 = skip the spell,
                                                     1 = "cast defensively" (logged; rolled at cast time)
  AISpellcastingStrategist.SelectBestSpellTarget     self / ally (lowest HP, frontliner) / enemy, only targets
                                                     GameManager.CheckLegalityForAI accepts; none = skip
  AiSpellCandidates.TryInOrder                       a refused cast passes to the next, at most 5 tries; an area candidate (with its AreaAimSearch aim) and a summon skip SelectBestSpellTarget and go to TryNPCPerformAreaSpellCastForAI and TryNPCPerformSummonSpellCastForAI; a melee touch spell that SelectBestSpellTarget finds no target for is cast and held (TryNPCHoldTouchChargeForAI) when a foe can be reached this turn
  GameManager.TryNPCPerformSpellCastForAI -> TryNPCPerformSpellCast (_Core/GameManager.NPCTurns.cs) -> RunAICastAction (the action catalog's CastSpell entry, through RunAIActionNow) -> RunCastSync -> ExecuteCast (Spell/Resolution/GameManager.CastCore.cs, AI decider)
    ResolveNPCSpellcastProvocation                 if threatened: ShouldCastDefensively -> defensive roll or AoOs
```

`TryExecuteSpellcastAction` is called from the Healer branch of `ExecuteNPCTurnBody` (AIService.cs:484, 498), `ExecuteDragonTurn` (1060), `ExecuteRangedKiterTurn` (1352, 1444), `TryCastBeforeMelee` (2054, used by the aggressive and defensive melee routines) and `TryGrappledSpellcastForAI` (4525). Another NPC cast path is a charmed NPC healing its charmer (Combat/Behaviors/CharmedBehaviorController.cs:96).

- **`AISpellcastingStrategist`** (AI/AISpellcastingStrategist.cs) is a static class of about 1.7K lines. Its header lists tiers T1-T4. `ScoreSpellComprehensive` adds up its terms in expected hit points since batch 15 step 12 (AI-022): the effect (`AI/Valuation/SpellValue.Effect`: damage after saves, resistance and SR, healing up to what was lost, the damage a buff prevents or adds, the foes' damage a control spell denies, a summon's damage), then the pre-buff and outnumbered-control shares, the threatened-cast loss, the slot reserve counted in real slots (AI-082), dispel value, summons, combos, walls, domain and class tweaks; each is reported to `SpellScoreTerms` for the decision trace, and a spell must score above 0 (AI-069). Some preference terms are still fixed points (AI-096). Its static per-combat dictionaries are cleared by `ResetCombatState`, which runs at combat start (GameManager.cs:3665) and when a new party starts after defeat (GameManager.CombatEnd.cs:340). `RegisterPlan`, `RecordIneffectiveDamage` and `RecordSpellSaveSuccess` have no callers, so the multi-round planning and "pattern learning" features do nothing. The school-priority term in `SpellcasterAIProfile.ScoreSpell` is a bounded 0-12 since batch 15 step 12 (it was 0-100 and usually outweighed the strategist's terms).
- **`SpellCategoryClassifier.ReclassifyAll`** (AI/SpellCategoryClassifier.cs) lives with the AI but runs once from `SpellDatabase.Init` (Spell/Database/SpellDatabase.cs:80) and permanently rewrites `SpellData.EffectType` for all gameplay code; see [Spell data model](spells.md#spell-data-model).

## NPC AI: perception

- `LastKnownPositionTracker` (AI/LastKnownPositionTracker.cs) is a MonoBehaviour every combatant, PC or NPC, gets in `CharacterController.Init` (batch 12 step 8, CMB-094; `LastKnownPositionTracker.Ensure` is the null-safe fallback the AI calls). A reused slot keeps it and `ResetForNewCreature` clears it. It stores last-known enemy squares, runs Listen DC 20 checks (`AttemptListenChecks`) to pinpoint concealed targets (the DMG p.295 DC table is CMB-182; a deafened creature fails automatically, PHB p.307), and runs a Spot-vs-Hide check for See Invisibility. A pinpoint (`Pinpoint`) records the square, makes it the last-known square and lapses once the creature leaves it (`IsPinpointedThisRound`, DMG p.295). `CharacterController.HasPinpointed` and `CanLocateForRangedAttack` read it; the PC ranged target list uses the latter.
- The turn-start check is `PerceptionRules.ProcessTurnStart` (`Combat/Core/PerceptionRules.cs`), called by `GameManager.BeginActingTurn` for every acting creature: it records the squares of the enemies the creature sees, then rolls one Listen check against the tracked unseen ones, or drops last turn's pinpoints when there are none. Only tracked unseen enemies are checked (CMB-183). The Invisibility casts record the recipient's square for the enemies that see it vanish, before the effect applies (`GameManager.UpdateEnemyLastKnownPositionForInvisibility`).
- "Visible" means `CharacterController.CanSee` (total concealment only); there is no geometric line of sight (see [Grid](combat-and-grid.md#grid)).
- `AttemptListenChecks` is called only from `PerceptionRules.ProcessTurnStart`: one Listen check per turn for PCs and NPCs alike (DMG p.295). `SelectBestTarget` and `ExecuteRangedKiterTurn` read its pinpoints and roll nothing (AI-007 fixed in batch 12 step 8).
- The tracker is the only position store since batch 13 step 7 (AI-021; `CharacterController._lastKnownTargetPositions` was removed). Its writers record only real observations: a sighting while the owner sees the creature (`RecordSighting`: `AIService.GetPerceptionTargetingAdjustment` and an attack at a seen target), a pinpoint, and the vanishing square of an invisibility recipient. A reused slot clears it (CRE-046), `ResetCombatStateForNextEncounter` clears it for continuing party members, and the respawn of an enemy slot drops that slot from every other tracker (`ForgetCreature`).

## NPC AI: what it cannot do

The full option-by-option list (PHB ch.8 actions, maneuvers, spells, items, monster specials) is the [action coverage matrix](../systems/AI.md#9-action-coverage-matrix) in systems/AI.md.

- **Place some areas.** Since batch 11 step 25 (2026-10-16) NPCs cast area spells: `AreaAimSearch` (AI/Spellcasting) aims the area and `GameManager.TryNPCPerformAreaSpellCastForAI` runs `SpellCastRequest.ForAIArea` (or `ForAIGrease`) through the cast core's area resolve (systems/AI.md 7.8). The AI decider cannot place a wall's ends, grease a held object or worn armor, or place a summoned swarm (`AiCastDecider.CanFill`; the core refuses such a request, "choices-incomplete"), the search gives no value to obscurement, light or terrain areas, and the caster never moves to a better square to cast one (AI-071).
- **Cast from the melee routines.** Since batch 13 step 8 (AI-002) `ExecuteAggressiveMeleeTurn` and `ExecuteDefensiveMeleeTurn` try `TryExecuteSpellcastAction` first when `AIProfile.ShouldTryCastBeforeMelee` asks for it (a castable spell that `AIProfile.IsCastFirstCandidate` accepts: not Utility or Divination, not Light, Prestidigitation, Read Magic or another out-of-combat spell, AI-069; the cast takes only such spells, scoring above 0; the defensive routine withdraws first when badly hurt); after a cast the move left follows (`AIService.UseMoveAfterStandardAction`, `AIProfile.ChooseAfterStandardAction`, batch 14 step 11, docs/systems/AI.md 6.12), then the turn ends, and a quickened cast (a free action) lets the routine go on. Spellcaster-archetype monsters such as mind_flayer still cast nothing: they have no spells (CRE-015, CRE-017); the vampire has no spells by its MM entry (MM p.250, a fighter 5; its stray lists deleted in batch 15 step 9, CRE-030 fixed), while the drider, the dark naga and the dragons cast as innate sorcerers from their MM lists since that step (not verified in Play mode). The Lich reaches RangedKiter because its profile sets `CombatStyle.Ranged`, and since batch 15 step 6 (SPL-015 fixed) it prepares its list by id and fills its other slots, so it has spells to cast (not yet watched in a fight). See [Who can cast](../systems/AI.md#71-who-can-cast) in systems/AI.md.
- **Counterspell.** `AIService.TryAIReadyCounterspell` (3639) has no callers, and no player UI calls `CharacterController.ReadyCounterspell` (CharacterController.cs:16237); only tests do. `DispelMagicService.TryResolveCounterspell` therefore never finds a readied caster in normal play.
- **Rules deviations.** The NPC cast path casts a prepared metamagic slot with its metamagic (batch 11 step 21) and, since batch 11 step 28, metamagic the AI chose for a spontaneous cast (`AiMetamagicPlanner`, systems/AI.md 7.10), under the same `MetamagicSystem` rules as a PC (see the `TryNPCPerformSpellCast` row in [Cast pipelines](spells.md#cast-pipelines)); it does provoke and roll Concentration like the PC path, makes the same component test and carries the same kit (batch 11 step 17, `SpellComponentRules`, `SpellComponentKit`), and its concentration spells are tracked, end when it casts and cost a standard action to maintain, as a PC's (batch 11 steps 15 and 16). Monster special attacks (Spittle, swarm damage) bypass the normal attack and damage math. These and the other AI rules gaps are tracked in [KNOWN_ISSUES.md](../KNOWN_ISSUES.md).
- **Consumables.** Since batch 13 step 14 the action catalog's use-item entry (`UseItemActionExecutor`; scroll and wand casts through `RunItemCastForAI`) runs for the AI. Since batch 15 step 15 `AI/Consumables/AiConsumableChooser.cs` (global namespace, stateless; it replaced `AIConsumableManager`) chooses a healing potion to drink or to give an unconscious ally beside the creature, which `AIService.ExecuteNPCTurn` runs after the summon branch through `GameManager.TryNPCUseConsumableTurnForAI`; the charmed creature's potion for its charmer (`CharmedBehaviorController.AdministerHealingPotion`) picks it through the same chooser. Since batch 15 step 16 `AI/Spellcasting/AiItemCastCandidates.cs` (global namespace, stateless) adds the caster's usable scrolls and wands to `AIService.ScoreCastableSpells` as spell clones carrying `SpellData.AiItemSource` (a `CastSource`) and `AiItemMetamagic`, at most `MaxItemCandidates` (4); `SpellCastRequest.ForAI`/`AiSourceFor` build the item's request from them, and the chosen candidate runs through `GameManager.TryNPCUseItemCastForAI` (the use-item entry through `RunAIActionNow`, its `CoreRequest` the area aim; `RunItemCastForAI` builds the area request with `BuildAiAreaRequest` and the `SpellCastRequest.ForAIArea` overload; an AI-run or Scripted area item's aim is found before anything is spent, `GameManager.FindAiItemAreaAim`); the AI values and measures an item candidate at the item's caster level (`AiItemCastCandidates.CasterLevelFor`, `RangeSquaresFor`). Summon and wall items and buff potions are not chosen (AI-009). `WandChargeRules` rolls an NPC gear wand's charges at spawn (DMG p.110, p.214).

## Encounters: the four sources

Detail, status and backlog for both Encounters sections: [systems/ENCOUNTERS.md](../systems/ENCOUNTERS.md).

All four sources end in a `List<string>` of NPC IDs. `GameManager.PromptEncounterSelection` (GameManager.cs:761) passes three callbacks to `EncounterSelectionUI.Open`: `onSelect` receives a preset ID (an empty ID becomes `goblin_raiders`) that `ApplyEncounterPreset` resolves to its ID list, `onStartRandomEncounter` receives the ID list directly, and `onCancel` applies `goblin_raiders`.

| Source | Code | Path into GameManager |
|---|---|---|
| Preset cards | `NPCDatabase.ListEncounterPresets` (NPCDatabase.cs:86) has 55 presets, extended by `GetDragonEncounterPresets`, `GetSkeletonEncounterPresets`, `GetZombieEncounterPresets` and `GetLycanthropeEncounterPresets` (about 87 in total; breakdown under [Creatures](characters-and-creatures.md#creatures)) | `onSelect` -> `GameManager.ApplyEncounterPreset` (GameManager.cs:1769) |
| Random CR/EL generator | Encounters/RandomEncounterSystem.cs, UI in RandomEncounterGeneratorUI | `onStartRandomEncounter(ids, generated)` -> `ApplyRandomEncounter` (1690) |
| DMG dungeon d% tables | Encounters/DungeonEncounterTableManager.cs + DungeonEncounterSpawner.cs, UI in DungeonEncounterGeneratorUI | `EncounterSelectionUI.OnDMGTablesPressed` opens the generator; its `onStartCombat` callback calls `DungeonEncounterSpawner.PrepareEncounter`, then `onStartRandomEncounter(result.EnemyIds, null)` |
| Custom Encounter Builder | UI/Encounter/CustomEncounterBuilderUI.cs | `onStartRandomEncounter(ids, new GeneratedRandomEncounter { IsCustomEncounter = true })` |

- **Test presets.** 22 preset IDs (ids and flags declared at `_Core/GameManager.cs:100-144`, presets in `NPCDatabase`) set a test-scenario flag in `ApplyEncounterPreset` (`_isGrappleTestEncounter` through `_isMirrorImageTestEncounter`). Each flag selects a `Configure*TestParty` party layout; 17 of them also select a fixed spawn rule or array in `SetupEnemyEncounter`, and some add AI overrides. `test_2_goblins` and `xp_levelup_test` are also test presets but set no flag. An unknown preset ID resolves to the first preset (`NPCDatabase.GetEncounterPreset`). An empty ID list (preset or random) falls back to goblin_warchief, hobgoblin_sergeant and skeleton_archer. `ApplyRandomEncounter` clears all 22 flags.
- **RandomEncounterSystem.Generate.** It computes APL with `ChallengeRatingUtils.CalculateAPL` and the target EL with `GetTargetELForDifficulty`. Candidates are every NPC with a parseable CR, minus summons, after the type and environment filters. It shuffles the four strategies (SingleBoss, EliteSquad, Swarm with 5-8 creatures by default and at most 15, MixedGroup with 3-7 by default and at most 12) and runs up to 220 attempts per strategy (`MaxGenerationAttempts`). It returns the first result within 0.75 EL of the target, otherwise the closest one.
- **DMG tables.** `DungeonEncounterTableManager.LoadTables` reads Assets/StreamingAssets/dungeon_encounters.csv through `System.IO`. The file has 253 rows for dungeon levels 1-8 (`MaxLevel = 8`) and 15 "Roll on Nth-level table" cascade rows. If the file is missing, throws, or yields no tables, the manager uses the hard-coded `DungeonEncounterTableData.BuildAllTables`, whose contents differ from the CSV. While the CSV exists, edits to the hard-coded tables have no effect. `EncounterDescriptionParser` turns each description into dice counts, class levels and templates. `GenerateRandomEncounter` rolls d%, and a cascade re-rolls one level up or down, at most 3 deep. Plural CSV names that are missing from the name map (for example "1d3 stirges") resolve to NPC IDs that do not exist and are skipped by `DungeonEncounterSpawner.PrepareEncounter` with only a warning (DungeonEncounterSpawner.cs:100-106); this is tracked in [KNOWN_ISSUES.md](../KNOWN_ISSUES.md). `GameManager.StartDungeonEncounter`, `OpenDungeonEncounterGenerator` and the other entry points in Encounters/GameManager.DungeonEncounters.cs have no external callers.
- **Custom builder.** It lists `NPCDatabase.AllNPCs` minus IDs that look like test creatures (`IsTestCreature`: "_test", "test_", "_drill", "pinata", "target_dummy"), caps the total at `min(8, NPC slots)` (`MaxTotalCreatures`), and shows a live EL.

## Encounters: spawning onto the grid

```
ApplyEncounterPreset / ApplyRandomEncounter           _Core/GameManager.cs:1769 / 1690
  (custom only) CustomEncounterBuilderUI.CalculateSpawnPositions  x 11-18, y 2-18, >= 2 squares apart
  RestoreStandardPartyLayout or Configure*TestParty
  SetupEnemyEncounter(ids)                             _Core/GameManager.NPCSetup.cs:128
    EnsureNPCPoolSize(ids.Count): non-pool entries removed, pool grows past 15 (ENC-001); every slot's grid occupancy cleared
    spawnCount = ids.Count; unused slots SetActive(false)
    def = BuildEncounterDefinitionForSpawn(id, NPCDatabase.Get(id), i)
    preferred square: test-scenario rule/array -> custom positions (negative = none) -> none
    TryResolveSpawnSquare -> EncounterSpawnPlacement.TryFindSpawnSquare (Encounters/EncounterSpawnPlacement.cs):
      preferred square if the footprint fits, else the nearest that does; no preferred square:
      DefaultFormation[k] (the old 5 squares), then spread out from (15,10) with a free square around each
    token: IconLoader.DetermineMonsterType + GetToken, else tinted Sprites/npc_enemy_alive
    InitializeNPCFromDefinition (stats, aiProfile), _npcAIBehaviors.Add
  SetupNPCIcons, UpdateAllStatsUI
```

- **Enemy pool.** `SceneBootstrap.CreateCharacters` creates 15 enemy controllers through `GameManager.CreateNPCPoolSlot` (marked `CharacterController.IsEncounterPoolSlot`); `SetupEnemyEncounter` calls `EnsureNPCPoolSize`, which removes every entry that is not a pool slot (a destroyed controller, or a leftover creature such as the Lion's Shield lion, CRE-005, which is taken off the grid and the summon trackers and destroyed) and adds slots until every enemy ID has one (ENC-001, fixed 2026-10-08). Added slots stay for the session and are reset per spawn like the rest (CRE-046). `CreateNPCPoolSlot` restores `UnityEngine.Random.state`, since a controller's Awake draws from it. Only 3 NPC stat panels exist on the HUD (`CreateNPCPanelsRight(..., 3)`, SceneBootstrap.cs:174), so the 4th and later enemy shows only in the hover tooltip (ENC-023).
- **Spawn squares.** Every spawn path ends in `GameManager.TryResolveSpawnSquare`, which asks `EncounterSpawnPlacement` for the base square: the creature's whole footprint (`SizeCategory.GetSpaceWidthSquares`, PHB p.149) must lie on the grid on squares free by the grid's own rule, `SquareGrid.CanPlaceCreature` (dead creatures hold no square), the rule movement and summon placement use; a hidden party slot holds no square (`SetPCActiveState` clears its occupancy and restores it when shown); a preset or custom square that does not fit gives way to the nearest one that does, and creatures without one take the old five squares, then spread out from (15,10). Before placing, `SetupEnemyEncounter` clears every pool slot's grid occupancy, so last fight's creatures and unused slots hold no square. If a footprint fits nowhere the creature is not spawned and an error is logged. Custom encounters still precompute size-blind squares with `CustomEncounterBuilderUI.CalculateSpawnPositions`; the placement corrects any that do not fit. Placement is a layout, not the DMG's encounter distance.
- **`spawn_*` temporary IDs.** `DungeonEncounterSpawner.PrepareEncounter` clones the base definition, applies class levels (`CreatureClassEngine.ApplyClassToDefinition`), `UpdateAIForClass`, a full casting class's spells and consumables (`NpcSpellLoadoutBuilder.Apply`, `Encounters/Loadouts/`, the DMG samples or the DC1 orders; batch 15 step 8, ENC-021) and templates, marks an NPC row's companion (`EncounterCreatureEntry.CompanionOfEntry`) `NPCDefinition.CompanionOfNpc` so the XP award and the EL skip it (part of its NPC's CR, DMG p.116-117), then registers the result with `NPCDatabase.RegisterExternal` as `spawn_{baseId}_{counter}` or `spawn_{baseId}_{class}_{level}_{counter}` (DungeonEncounterSpawner.cs:294-307). The live DMG path never calls `CleanupSpawnEntries`. These entries stay in `NPCDatabase.AllNPCs` for the whole session, appear in the Custom Encounter Builder list, and can become RandomEncounterSystem candidates.

## UI: built entirely in code

There are no `.prefab` files under Assets, no serialized scene UI and no UI Toolkit. The scene contents and the `SceneBootstrap.Awake` steps are described under [Composition](../ARCHITECTURE.md#composition); the fresh-clone missing-script problem under [MainScene](../ARCHITECTURE.md#mainscene). UI-specific points: the single ScreenSpaceOverlay Canvas has sortingOrder 100 and a CanvasScaler at 1920x1080 (`CreateUI`, _Core/SceneBootstrap.cs:142). `SetupGameManager` (:997) attaches most panels to the canvas and calls database `Init` methods in between; some panels' `BuildUI` reads those databases, so keep the order. The `WireButtons` coroutine (:1101) binds every action button to `GameManager.OnXxxButtonPressed`.

Two hosting styles are in use:

- **Eager.** `canvas.gameObject.AddComponent<X>()` in `SceneBootstrap.SetupGameManager`, then a stored reference on GameManager.
- **Lazy.** Two `if (x == null)` steps, `FindObjectOfType<X>()` and then `gameObject.AddComponent<X>()`, on the GameManager object (or on EncounterSelectionUI's object, which is the same GameObject); for example `PromptEncounterSelection` and `OpenPreCombatHubPhase`. `FindObjectOfType` is deprecated in Unity 6. Such a panel has no parent canvas, so its `EnsureBuilt` ends up calling `FindObjectOfType<Canvas>()`. A variant (Domain, Wizard school and Familiar selection, `CombatEndXPUI`, `LevelUpUI`) creates a new child GameObject under a canvas found the same way. Unity does not define which canvas that returns once a nested canvas exists, and only the Random and DMG generator screens add one (`overrideSorting`).

Panels expose `Open(..., callbacks)`, `Close()` and `IsOpen`. They never advance game state themselves; GameManager passes lambdas. Modals call `transform.SetAsLastSibling()` to draw on top.

Shared helpers in Assets/Scripts/UI/Common are `UIFactory` (buttons, labels, panels, scroll panels; used by only 7 files), `UITheme` (constants used only by UIFactory), `ScrollbarHelper.CreateVerticalScrollbar` (10 files), `DraggableWindow` and `ResizableWindow` (PlayerPrefs keys `ui_window_combat_log`, `ui_window_action_panel` and `ui_window_precombat_inventory`), `IconLoader` (real token and portrait loader), `IconManager` (overlapping icon cache) and `HoverMarker`. Most panels still carry private `CreateText`/`CreatePanel` copies and their own colour constants.

To add an action button you need: a public `Button` field on `CombatUI`, a `CreateGridButton` call in `SceneBootstrap.CreateActionButtonsSection` (654), a listener in `WireButtons`, a proxy property and state rule in `ActionButtonPanel`, and a `GameManager.OnXxxButtonPressed` handler. A `CombatUI` field that SceneBootstrap never assigns stays null and does nothing. `StunningFistPanel` and `ManyshotPanel` are examples. Recipes: "Add a combat action button" and "Add a UI panel" in [DEVELOPMENT_RECIPES.md](../DEVELOPMENT_RECIPES.md).

## UI: screens and panels

| Screen | Owning class (Assets/Scripts/...) | Hosting | Opened by |
|---|---|---|---|
| Character creation wizard (4 PCs, Quick Start, premades) | UI/CharacterCreation/CharacterCreationUI.cs | Eager | At boot; `GameManager.Start` assigns `OnCreationComplete4 = OnCharacterCreationComplete4` (GameManager.cs:646) |
| Feats, skills, spells, preparation | UI/Spells/FeatSelectionUI.cs, UI/CharacterSheet/SkillsUIPanel.cs, UI/Spells/SpellSelectionUI.cs, UI/Spells/SpellPreparationUI.cs | Eager | Creation steps; level-up through `CharacterCreationManager.StartLevelUpFlow` |
| Domains, wizard school, familiar, ranger favored enemy and combat style | UI/CharacterCreation/DomainSelectionUI.cs, WizardSpecializationUI.cs, FamiliarSelectionUI.cs, RangerFeatureSelectionUI.cs (CHR-020, 2026-10-14: the choices due by ranger level, validated by `RangerRules`) | Lazy | CharacterCreationUI (the `SelectRangerFeatures` step, after skills and before feats) and CharacterCreationManager (`ShowRangerChoices`, first in the level-up flow, before feats) |
| Encounter selection | UI/Encounter/EncounterSelectionUI.cs | Lazy (GameManager object) | `GameManager.PromptEncounterSelection` |
| Random / DMG / custom generators | RandomEncounterGeneratorUI, DungeonEncounterGeneratorUI, CustomEncounterBuilderUI | Lazy (EncounterSelectionUI object) | Footer buttons "Random Encounter", "DMG Tables", "Custom Encounter" |
| Pre-combat hub | UI/Encounter/PreCombatHubUI.cs | Lazy | `GameManager.OpenPreCombatHubPhase` (GameManager.cs:1403) |
| Store | Equipment/Store/StoreUI.cs | Lazy | `OpenStoreFromPreCombat` (1499) |
| Party stash inventory | UI/Inventory/PreCombatInventoryUI.cs | Lazy | `OpenInventoryFromPreCombat` (1480) |
| Crafting workshop | UI/Crafting/CraftingWorkshopUI.cs | Lazy | `OpenCraftingWorkshopFromPreCombat` (1439); does nothing unless a party member has an item creation feat |
| Combat HUD (turn, initiative, party, 3 NPC panels, Combat Log and Action windows) | UI/Combat/CombatUI.cs with presenters CombatLogPanel, ActionButtonPanel, InitiativePanel, TargetSelectionPanel (UI/Combat) and CharacterInfoPanel (UI/CharacterSheet) | Eager | Always present |
| In-combat modals (spell + metamagic, AoO confirm, cast defensively, touch spell, summon choice and menu, confirmation, pick-up/drop/disarm/sunder, special attack, bull rush push (`ShowBullRushExtraPushChoice`: "Push 5 ft, stay" or "N x 5 ft and follow"; not shown when the attacker cannot move), character choice, Disguise Self race) | `CombatUI.Show*` methods | Rebuilt per call under the canvas | GameManager and Combat/Maneuvers code |
| Use Item | UI/Combat/QuickItemUsePanel.cs | Eager | `GameManager.OnUseItemButtonPressed` (4590) |
| Staff spell choice | UI/Combat/StaffSpellSelectionPanel.cs | Eager | GameManager.cs:6537 |
| Wish | UI/Wish/WishUI.cs | Eager | Spell/Resolution/GameManager_Spells_W.cs:1101, 1159 |
| Character sheet with embedded inventory | UI/CharacterSheet/CharacterSheetUI.cs + UI/Inventory/InventoryUI.cs | Eager | C key |
| Token views (the drawn token, status icons, summon visuals) | UI/Presentation/TokenView.cs (world-space mirror of each token, grouped AI turns step 3; [combat-and-grid.md](combat-and-grid.md) "Token views") | Per character, per Flaming Sphere | `CharacterController.Awake`; `FlamingSphereEntity.EnsureVisuals` |
| Presentation facade (the gate every AI-revealed visual passes; Passthrough only) | UI/Presentation/CombatPresentation.cs, PresentationBeat.cs, PresentationTrace.cs (grouped AI turns step 8; [combat-and-grid.md](combat-and-grid.md) "Presentation facade") | One, on its own root `CombatPresentation` | Lazily, by `CombatPresentation.Instance` in Play mode |
| Status badges and tooltips | UI/Combat/StatusEffectIndicator.cs (world-space sprites on the token's view), StatusEffectTooltipUI.cs, UI/CharacterSheet/CharacterHoverTooltipUI.cs | Per character / singleton | CharacterController.cs:2426; GameManager.cs:621 |
| Loot, XP, level-up | UI/Inventory/LootCollectionUI.cs, UI/Combat/CombatEndXPUI.cs, UI/CharacterSheet/LevelUpUI.cs | Eager / lazy / lazy | _Core/GameManager.LootCollection.cs: `BeginPostCombatLootCollection` (25), `ShowPostCombatXPFlow` (175), `ShowLevelUpUISequence` (354) |
| Defeat screen | UI/Combat/CombatUI.cs (`ShowDefeatPanel`, `HideDefeatPanel`; built like `ShowConfirmationDialog`) | On defeat | _Core/GameManager.CombatEnd.cs: `ShowDefeatScreen`, `StartNewPartyAfterDefeat` (New Party -> `CharacterCreationUI.ReopenForNewParty`), `QuitAfterDefeat` |

Dead UI: `EncounterPreviewPanel` and `SpellStorageUI` are never opened. `TreasureGenerator/TreasureUI.cs` is dead (see [Treasure generation and post-combat loot](items-and-economy.md#treasure-generation-and-post-combat-loot)), and the empty `UI/Panels` folder was removed on 2026-10-03 (see [Folder map](../ARCHITECTURE.md#folder-map-of-assetsscripts)).

## UI: debug and test tools

- **F12 Spell Testing panel** (UI/Spells/SpellTestingPanel.cs, attached unconditionally at SceneBootstrap.cs:186 with no editor or development-build guard). It offers spell search, a level filter, a Cast button per spell and a metamagic toggle grid (Empower, Maximize, Extend, Enlarge, Quicken, Silent, Still, Widen, Heighten with a level stepper; `BuildMetamagicSection` 726). The grid is the "metamagic debug panel" from commit 8758492. Casting uses `GameManager.ActivePC`, so it only works on a PC's turn. Non-casters temporarily become a Wizard 10, and the caster gets +4 to their casting ability. Update polls `GameManager.GetTestPanelCaster()` and restores both once it returns null, that is once the panel's cast has ended. Bypasses (batch 11 step 4, 2026-10-15): `TestCastSpellFromPanel` opens the cast's own context with a `TestPanel` `CastSource` whose `TestPanelBypass` flags are `Components` and `ArcaneFailure` (and `Slots` when infinite slots are asked, which nothing reads, UI-046). Through the whole cast, single-target casts included, `GameManager.TryRollArcaneSpellFailure` skips arcane spell failure, and the cast core's Legality stage (`CheckCastComponentLegality` -> `SpellComponentRules.Refusal`, exempted by `SpellComponentRules.IsExempt`) skips the component test for every cast path, the spell component pouch and Stoneskin's diamond dust included; the flags end with the cast, so they never reach another caster, and ending the cast forgets the panel's caster (SPL-036, fixed). The backend `GameManager.TestCastSpellFromPanel` (_Core/GameManager.TestPanel.cs:43) forces `CurrentPhase = PCTurn` and never restores the previous phase. The damage/save/SR counters never change.
- **Crafting debug toggle.** The DEBUG button in CraftingWorkshopUI flips the static `_debugMode`, which is copied into `CraftingValidator.DebugMode`. That skips the feat, spell, caster level and cost checks, and `CraftingExecutor` (`CraftingExecutor.Execute`, Crafting/CraftingExecutor.cs:38) skips the cost deduction. The setting is session-wide, and the workshop opens only if someone already has a crafting feat.
- **Test encounter presets.** See [Encounters: the four sources](#encounters-the-four-sources). The `Configure*TestParty` methods (_Core/GameManager.TestConfigs.cs) replace the created party for the scenario.
- How to use these tools for manual testing: [TESTING.md](../TESTING.md).
- **Left Ctrl+H** (Utilities/DebugCommands.cs, created by `RuntimeInitializeOnLoadMethod`) cycles `GameSettings.hpCalculationMode` between Roll, Average and Maximum. Right Ctrl does not work, and it works only with the legacy input manager enabled (no Input System branch). **Left Ctrl+J** (same component, same limits) cycles `GameSettings.aiTurnSpeed` 1, 1.5, 2, 3, 4x (`DebugCommands.CycleAiTurnSpeed`, which the combat log's "AI speed" button also calls; grouped AI turns step 6).

## UI: hotkeys

| Key | Effect | Code |
|---|---|---|
| C | Toggle character sheet; opens only on a PC turn with an ActivePC | InputService -> `GameManager.HandleCharacterSheetInput` |
| K | Toggle skills panel; same PC-turn rule | `GameManager.HandleSkillsInput` |
| I | Does nothing in the shipped scene, because InventoryUI is embedded (`IsEmbedded`, CharacterSheetUI.cs:369) | `GameManager.HandleInventoryInput` |
| Esc or right click | Cancel the current targeting mode | `InputService.HandleCancelInput` |
| Esc | Close the crafting workshop or loot window; in the bull rush chooser it pushes 5 ft and stays | CraftingWorkshopUI, LootCollectionUI, CombatUI |
| Enter / keypad Enter | Loot All | LootCollectionUI |
| 0-9 (top row or keypad) | Bull rush chooser: 0 pushes 5 ft and stays, N moves with the defender and pushes it N squares (up to the offered maximum) | CombatUI |
| F12, Left Ctrl+H, Left Ctrl+J | Debug tools above | SpellTestingPanel, DebugCommands |
| WASD / arrows, wheel or + / - / =, R, left-drag | Pan, zoom, reset, drag-pan (drag is off during targeting sub-phases) | Utilities/CameraController.cs |

Esc has no modal stack, so a single press can reach several handlers. SpellTestingPanel, CraftingWorkshopUI and LootCollectionUI poll the legacy `Input.GetKeyDown` without the `#if ENABLE_LEGACY_INPUT_MANAGER` guard that InputService and CombatUI use. That works only because ProjectSettings sets `activeInputHandler: 2` (Both).

## UI: TextMeshPro vs legacy Text

Almost all UI uses legacy `UnityEngine.UI.Text`. `LegacyRuntime.ttf` is referenced on 63 lines in 35 files; the full fallback chain `LegacyRuntime.ttf` -> `Arial.ttf` -> `Font.CreateDynamicFontFromOSFont` (e.g. `CombatLogPanel.InitializeLogMessagePool`) is present in roughly 23 of them, and the rest use a shorter chain. Only LevelUpUI, ActionButtonPanel, CombatEndXPUI and LootCollectionUI use TMP. Each has its own copy of a resolver that tries `TMP_Settings.defaultFontAsset`, then `Resources.Load("Fonts & Materials/LiberationSans SDF")`, then a runtime `TMP_FontAsset.CreateFontAsset` built from the legacy font (e.g. ActionButtonPanel.cs:1473-1488).

The TMP GUIDs are broken (REPO-002). Assets/TextMesh Pro (33 files) was committed in 0089af1 without `.meta` files; the metas committed on 2026-10-03 were generated locally, so references inside the TMP assets still do not resolve. For example, TMP Settings.asset:27 points `m_defaultFontAsset` at the canonical GUID 8f586378..., but the committed LiberationSans SDF.asset.meta is 005e11d8.... The expected effect is a null default font and an SDF material without a shader, which the resolvers then work around (not verified in Play mode). New UI should use legacy `Text` with the font fallback chain until the TMP folder is re-imported with its canonical metas.

## UI: recurring bug patterns

The history contains many fixes for the same few problems. Avoid them as follows:

| Symptom | Cause (example fix) | How to avoid |
|---|---|---|
| Panel shows but text is invisible | `Text.font` is null when the only font tried is missing (d5ec5cb, 350fe6a) | Always use the 3-step font fallback |
| Whole panel blank after confirming | The callback re-opened the same panel, then `Close()` hid it (bc0c100) | Call `Close()` before invoking the callback |
| Scroll list empty or not clipped | `UIFactory.CreateScrollPanel` sets no size and adds no `LayoutElement`, so the panel had no usable height inside a LayoutGroup (2306bc1); a fully transparent viewport Image broke Mask clipping (b77b66a). `UIFactory.CreateScrollPanel` itself still creates its viewport Image with alpha 0 (UIFactory.cs:330) | Give scroll panels a `LayoutElement.preferredHeight` or an explicit size; give the viewport Image a non-zero alpha (opaque white in SceneBootstrap, 0.004 in SpellTestingPanel) and set `Mask.showMaskGraphic = false` |
| Blank band at the top of a list | Children anchored at (0.5, 0.5) inside content pivoted at (0.5, 1) (48106c2, 6e542ef; see the `yOffset = contentH / 2` workaround at CharacterCreationUI.cs:735) | Anchor rows to the top, or use VerticalLayoutGroup + ContentSizeFitter |
| Overlapping cards, buttons or footers | Absolute pixel layout with fixed heights (a1f1242, ebf2bd9, f632d63, cbe85d0, fafa38e) | Prefer layout groups; budget widths for every footer button |
| Rows or buttons not clickable | Decorative Text with `raycastTarget = true` on top (56edba2); a control created before the panels that cover it (25387d2) | Set `raycastTarget = false` on labels; create top controls last or call `SetAsLastSibling` |
| Targeting mode cancelled by a UI callback | `GameManager.ShowActionChoices()` resets `CurrentSubPhase` (de5c5c7; the Quick Use Item callback in `OnUseItemButtonPressed`, GameManager.cs:4611-4629, now calls it only when the use never started, and `ShowActionChoices` itself, GameManager.cs:4108, has no targeting guard, UI-012) | Do not call `ShowActionChoices` while a pending scroll, wand or spell targeting is active |

The combat log keeps one line pool for the session. `CombatUI.EnsureCombatLogPanel` calls `CombatLogPanel.Initialize` before every log call so references assigned late are picked up, but `Initialize` builds the `ObjectPool<Text>` (50 prewarmed `PooledLogMsg` lines) only on the first call. Free lines wait, inactive, under the panel's inactive `CombatLogPool` child object, never at the scene root; the visible log keeps at most 500 lines and hands the oldest back to the pool. The pool creates a line only when it has no free one, so the panel never holds more than `CombatLogPanel.MaxLineObjects` (501) line objects; `CountLineObjects` reports them and the holder count for leak checks. Until 2026-10-08 the pool was rebuilt on every call and each log line orphaned 50 inactive root objects, which slowed long sessions below 1 frame per second (UI-001, fixed). The scenario harness still sweeps stray inactive `PooledLogMsg` roots and checks the panel's counts, and reports any leak it finds (docs/TESTING.md 3.5). The fix was checked through object and child counts in the harness only: on-screen rendering, scrolling and `ClearLog` between encounters are not verified in Play mode.

## Creature token art (unused)

Assets/StreamingAssets/CreatureTokens holds 278 PNG tokens (256x256, about 29 MB), `creature_manifest.json` and a README. They were extracted from the Monster Manual PDF in d17fd90 (2026-05-27). No code reads this folder. The loader (`CreatureTokenLoader.cs`) and `NPCDefinition.TokenPath` were reverted in 281dab7 the next day, yet the folder's README still documents them. The only use of `Application.streamingAssetsPath` in the scripts is the dungeon CSV. StreamingAssets ships verbatim in builds, so the art is dead weight with a licensing risk. A spot check by the auditors found several filenames that do not match their art (for example, skeleton.png shows a shocker lizard).

The tokens actually used come from `IconLoader.GetToken` (UI/Common/IconLoader.cs). It loads Resources/Icons/Tokens/{type}_token (11 PNGs: barbarian, cleric, fighter, goblin, monk, orc, rogue, skeleton, wizard, wolf, zombie) with Resources/Sprites/Icons as a fallback. For NPCs the type comes from `IconLoader.DetermineMonsterType`, a substring match on the name: "orc" also matches "Sorcerer", and the "hobgoblin" branch is unreachable. Every other monster gets Resources/Sprites/npc_enemy_alive tinted with `NPCDefinition.SpriteColor`.
