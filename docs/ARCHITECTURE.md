> Verified against commit f29d07f (2026-11-16) on 2026-11-16 (every claim re-checked in the code; not verified in Play mode).

# Architecture

This document explains how the D&D 3.5e tactical combat prototype under `Assets/Scripts` is put together: one Unity scene built entirely at runtime by `SceneBootstrap`, driven by the `GameManager` partial class and the services on its GameObject. Its primary reader is an AI coding agent maintaining the code, its secondary reader the human owner, and the sections follow the main subsystems in the order a session runs through them: runtime loop, combat and grid, spells, characters and creatures, items and economy, then AI, encounters and UI. Paths are relative to `Assets/Scripts/` unless they start with `Assets/`, a bare file name is meant to be unique (Glob `**/<name>`), `GameManager.cs` means `_Core/GameManager.cs`, and line numbers are as of the commit above and drift quickly, so grep the member name first. Statements marked **[KI]** or "tracked in KNOWN_ISSUES.md" are known bugs or rules deviations detailed in [KNOWN_ISSUES.md](KNOWN_ISSUES.md), and behaviour that was not verified in Play mode is marked as such. Step-by-step change procedures are in [DEVELOPMENT_RECIPES.md](DEVELOPMENT_RECIPES.md) and test practice in [TESTING.md](TESTING.md).

## Parts

This file covers the runtime loop, composition, services and cross-cutting conventions. Each subsystem has its own part:

| Part | Covers |
|---|---|
| [Combat & grid](architecture/combat-and-grid.md) | Grid, movement, turns, attack resolution, damage, AoO, conditions, maneuvers, reactions, combat log |
| [Combat actions](architecture/combat-actions.md) | The action catalog (batch 13): one entry per combat action with its Table 8-2 cost and provocation, its status and its shared executor; the PC and AI runners |
| [Spells](architecture/spells.md) | Spell data and IDs, casting resources, the cast pipelines, handlers, saves/DC/CL, durations, areas, metamagic, domains, summoning |
| [Characters & creatures](architecture/characters-and-creatures.md) | CharacterController vs CharacterStats, derived stats, feats, skills, classes, XP, NPC database, templates, dragons |
| [Items & economy](architecture/items-and-economy.md) | ItemData/ItemDatabase, inventory, consumables, enchantments, rings/rods/wondrous/staves, store, crafting, treasure |
| [AI, encounters & UI](architecture/ai-encounters-ui.md) | NPC AI pipeline and profiles, encounter sources and spawning, UI construction, debug tools |

The parts describe how the code is built. For content inventories, status against the 3.5e rules and backlogs, see the systems docs in [systems/](systems/): [AI](systems/AI.md), [rules coverage](systems/RULES_COVERAGE.md), [encounters](systems/ENCOUNTERS.md), [party management](systems/PARTY_MANAGEMENT.md), [spells and metamagic](systems/SPELLS_AND_METAMAGIC.md), [creatures](systems/CREATURES.md), [magic items](systems/MAGIC_ITEMS.md). The index with when to read each is in [README.md](README.md#systems-docs).

## Overview & runtime loop

### What the game is and the runtime loop

A single-scene Unity 6000.4.0f1 prototype of D&D 3.5e tactical combat. A party of up to 4 PCs fights an enemy pool that starts at 15 slots and grows to fit the encounter (ENC-001) on a 20x20 square grid (1 square = 5 ft), using initiative, the 3.5e action economy, spells, items and maneuvers. The program is an endless loop of encounters. It has a start menu (campaign or skirmish, gameplay loop step 17), no save/load and no scene changes: `grep SceneManager` finds nothing outside the editor-only test code (`Tests/Runner/StaticSuiteRunner.cs`, `Tests/Scenarios`).

```
Play -> SceneBootstrap.Awake builds everything
     -> StartMenuUI (campaign / skirmish / quit) -> CharacterCreationUI -> creation level-ups (LevelUpFlow, LevelUpUI)
     -> skirmish: PromptEncounterSelection -> OpenPreCombatHubPhase ---------+
        (store / stash / spell prep / crafting)                              |
        campaign: EnterStage, morning / break / day off on CampUI,           |
        then the next fight of the rolled day (step 24) ---------------------+
     -> StartCombat -> TurnService rounds -> PC turns / NPC turns            |
          |-- EvaluateCombatEnd: enemy side out -> HandleCombatVictoryDetected
          |      -> loot window -> XP -> level-ups -> full rest, in a        |
          |         campaign only after a day's last fight (step 33) -> -----+
          |      -> (loot window "exit") -> ExitCombatLoopToMenu = quit
          '-- EvaluateCombatEnd: party side out -> defeat screen
                 -> New Party -> StartMenuUI again (or Quit)
```

| Step | What happens | Where to look |
|---|---|---|
| Scene load | Unity loads `Assets/Scenes/MainScene.unity`. `SceneBootstrap.Awake` builds the camera, grid, characters, UI and `GameManager`. | `_Core/SceneBootstrap.cs:24` |
| Start | `GameManager.Start` generates the grid and hooks the creation callbacks, because `CharacterCreationUI` is always present, and opens `StartMenuUI` over it (gameplay loop step 17). Its choice calls `BeginSession(mode)`; a party handed over without a choice, as the scenario harness does, closes the menu and plays the skirmish. The `else` branch (`SetupCharacters` + `PromptEncounterSelection`) is unreachable in this scene. | `_Core/GameManager.cs:599` |
| Character creation | Step-by-step creation, Quick Start (premade selection or party builder), or "Play Now!" (Fighter/Rogue/Cleric/Wizard). All paths (four call sites, flow sources `StandardFlow`, `PremadeSelection`, `VeryQuickStart`, `QuickStartPartyBuilder`) end in `CharacterCreationUI.NotifyCreationComplete`, which calls `OnCreationComplete4`. That runs `GameManager.OnCharacterCreationComplete4` -> `SetupCreatedCharacters` -> `ProcessCreationLevelUpsThenBegin` -> `BeginPlay`, which opens the encounter list in the skirmish and the first morning in a campaign (gameplay loop step 24). A new party starts at `CharacterCreationUI.StartingLevel` (`CampaignState.StartingLevel`: 1st in a campaign, 3rd in the skirmish; gameplay loop step 18), in a campaign with a starting package or rolled gold (step 20): ready-made characters are of that level (`ReadyMadeCharacters.Get`), and one built step by step is made at 1st level with `TargetLevel` set to it, so only in the skirmish does the level-up UI run before the first fight. | `UI/CharacterCreation/CharacterCreationUI.cs` (`NotifyCreationComplete`); `GameManager.cs` (`OnCharacterCreationComplete4`, `SetupCreatedCharacters`) |
| Encounter selection (skirmish) | `PromptEncounterSelection` opens `EncounterSelectionUI`, which offers presets, a random generator, DMG tables and a custom builder. A preset leads to `ApplyEncounterPreset`; a generated or custom encounter leads to `ApplyRandomEncounter`; Cancel falls back to `goblin_raiders`. All of them then call `SetupEnemyEncounter` and `OpenPreCombatHubPhase`; a random, table or custom encounter without a registered creature leads back to the list instead (ENC-005). | `GameManager.cs:774, 1544, 1620`; `_Core/GameManager.NPCSetup.cs:130` |
| Pre-combat hub (skirmish) | `PreCombatHubUI` offers Store, Inventory/Stash, Spell Prep, Crafting, Start Encounter and Back. `StartEncounterFromPreCombat` warns if a prepared caster has not prepared spells, then `ForceStartEncounterFromPreCombat` locks the stash and calls `StartCombat`. | `GameManager.cs:1406-1616` |
| A campaign's stages | In place of the two rows above (gameplay loop step 24): `EnterStage` runs morning, fight, break and day off in the order of `CampaignLoop.Next`; an `IDayDecider` (`UiDayDecider` with the screen `CampUI`, or `ScenarioHooks.DayDecider`) says when the party goes on; `StartHeldFight` prepares the next encounter of `CampaignState.NextDay`, places it and starts the combat in one call. | `_Core/GameManager.CampaignLoop.cs`; `Campaign/Day/` |
| Combat | `StartCombat` calls `TurnService.StartCombat` (`GameManager.cs:3659`), which rolls initiative and raises `OnNewRound(1)`, `OnInitiativeCountReached` (each initiative count, where turn-relative durations tick, CMB-006) and `OnTurnStarted`. `GameManager.OnTurnStarted` routes a controllable character to `StartPCTurn` and anything else to the coroutine `SingleNPCTurnFromInitiative` (AI). `NextInitiativeTurn` advances. | `GameManager.cs:3550, 3700, 3750, 3788, 3932, 3984`; `_Core/GameManager.NPCTurns.cs:35` |
| Combat end | One check for both sides, `GameManager.EvaluateCombatEnd` (`_Core/GameManager.CombatEnd.cs`), with the predicate `CombatEndRules.IsOutOfFight` (`Combat/Core/CombatEndRules.cs`): dead, dying or unconscious is out (unconscious includes stable, nonlethal knockout, asleep and petrified), a disabled creature is in, regeneration makes no exception; a side (team) is out when every active member is out and it has or had a member in this combat (owner definition 2026-10-07). Owner interpretations 2026-10-11 (CORE-038): when both sides are out at once, the dying PCs roll their stabilization checks first (PHB p.145, `ResolvePartyDyingAfterBothSidesOut`) and the party wins if any PC survives; a hostile creature charmed by or under the control of the party side counts as out of the hostile side (`CombatEndRules.IsControlledByTeam`) and, at a victory, for the encounter's XP. Delegated RAW readings 2026-10-14 (CORE-038): the same predicate applies to the party side (a PC, ally or summon charmed by or under the control of the hostile side is out of the party side, `IsOutOfPartySideByHostileControl`), a creature under Mass Suggestion (Charmed in the game, SPL-139) is control on neither side, and "survives" after a tie is stable or better when the PHB p.145 rolls end (the PHB p.146 recovery belongs to the post-combat recovery, CORE-015). `GameManager.OnCombatEnded`, the turn service's fallback end, applies the same tie rule. It runs after each attack, spell, maneuver and AoO resolution that checked before (PC and NPC attack sites whenever the target is out, of either team), after every cast, PC or NPC (the cast core's `RunCastCombatEndCheck` in `Spell/Resolution/GameManager.CastCore.cs`; `CheckCombatVictory` wraps the check with the XP registration for the callers that name the creature they dropped: the attack flow in `CombatFlowService`, charge and bull rush), in the PC menu after every PC action (`ShowActionChoices`), at turn start after the turn-start effects, after every NPC turn and at every turn boundary (`NextInitiativeTurn`, which then starts no further turn). Victory calls `HandleCombatVictoryDetected` -> `BeginPostCombatLootCollection`. | `_Core/GameManager.CombatEnd.cs`; `_Core/GameManager.LootCollection.cs:25` |
| Loot / XP / level-up | `BeginPostCombatLootCollection` runs `RunPostFight` (gameplay loop step 5): a list of stages, spoils (treasure, coins, appraisal, the loot list), gate, aftermath (the hours that fell inside the fight are worked off, step 29; step 28: the states of the fight end, links to its creatures are cut, the party's own gear comes back; step 31: in a campaign the minute after the fight, `_Core/GameManager.Aftermath.cs`), loot, XP, level-ups, rest, reset, what comes next. The rules are GameManager's; the questions go to an `IPostFightDecider` (`Campaign/PostFight/`): the player's windows (`UiPostFightDecider`: `LootCollectionUI`, `CombatEndXPUI`, `LevelUpUI`, then `GoOnAfterFight`) or, in the scenario harness, `ScenarioHooks.PostFightDecider`. The choices of a level-up have a flow and a decider of their own (`LevelUpFlow`, `ILevelUpDecider`; step 7): `UiLevelUpDecider`, or `ScenarioHooks.LevelUpDecider` in a campaign job. | `_Core/GameManager.PostFight.cs` |
| Auto full rest | After every victory in the skirmish, in a campaign after the last fight of a day only, in place of the day off (gameplay loop step 33). `RestorePartyAfterCombat` restores HP (no `IsDead` skip, so dead but active PCs stand up again, CORE-015), spell slots and daily uses, clears effects and summons, and moves PCs to (3,6)/(3,9)/(3,12)/(3,15). It is a list of named parts in three groups, `EndBattlefield`, `MakePartyFresh` and `ReadyForNextFight` (gameplay loop steps 8 and 26; [Party management](systems/PARTY_MANAGEMENT.md) 2.7). It is the rest stage of `RunPostFight` and runs when `PostFightContext.FullRest` is true (`NewPostFightContext` sets it); else `LeaveFieldWithoutRest` clears the field and puts the party back only. A campaign's dead lose their places before it and get them back for the full rest (`_Core/GameManager.Fallen.cs`). Then `EndPostFight` -> `ResetCombatStateForNextEncounter`, and the decider's `OnFinished` -> `GoOnAfterFight`: `PromptEncounterSelection`, or a campaign's next stage. | `_Core/GameManager.Rest.cs`; `EndPostFight` and the reset in `_Core/GameManager.cs` |
| Exit | The loot window's exit button calls `ExitCombatLoopToMenu`. Despite its name it stops Play mode (editor) or calls `Application.Quit()`. | `GameManager.cs:1274` |
| Defeat | `HandleCombatDefeatDetected` sets `CombatOver` and opens the code-built defeat screen (`CombatUI.ShowDefeatPanel`; `WaitingForDefeatChoice` blocks world input). New Party (`StartNewPartyAfterDefeat`) clears the fight, summons and grapples, starts a new session (`BeginSession`: mode, gold, stash, clock, numbers, members, ring and crafting counters), reactivates the four party slots and reopens character creation (`CharacterCreationUI.ReopenForNewParty`) with the start menu over it. `GiveUpCampaign`, the "End campaign" button of a campaign's screen between fights, goes the same way after a question; Quit calls `ExitCombatLoopToMenu`. | `_Core/GameManager.CombatEnd.cs` |

One behaviour looks like a bug and is tracked in [KNOWN_ISSUES.md](KNOWN_ISSUES.md) (CORE-002): `TurnService` raises `OnCombatEnded` only when no living combatant is left, so an ordinary victory never runs `GameManager.OnCombatEnded` (`GameManager.cs:3826`), and its cleanup is skipped: `EffectService.ClearAll`, `AIService.ClearAuraSaveImmunities`, `FrightfulPresenceLedger.Clear`, `ConditionService.CleanupOnCombatEnd`, the bardic-music stop and the `CombatEndedEvent` publish. (`RestorePartyAfterCombat` separately clears area/wind effects, holy areas, Mirror Image and `MeleeReactionService`, lifts the party's curses and ends its bardic songs; `ResetCombatStateForNextEncounter` clears grease through `ClearBattlefieldForEncounterLoopReset`.) Turn-start ticks (Flaming Sphere, Melf's Acid Arrow, grease's repeated save, regeneration, Wall of Fire's heat wave) are now followed by the one turn-start combat-end check in `BeginCombatantTurn` (`_Core/GameManager.TurnStart.cs`; CORE-003 is fixed), and both turn starters return when the phase is already `CombatOver` (not verified in Play mode).

Developer shortcuts (22 hard-wired test encounter presets, the F12 Spell Testing panel, Left Ctrl+H) are described in [UI: debug and test tools](architecture/ai-encounters-ui.md#ui-debug-and-test-tools). The I/K/C/Esc keys are handled by `InputService`; see [UI: hotkeys](architecture/ai-encounters-ui.md#ui-hotkeys).

### Composition

#### MainScene

`Assets/Scenes/MainScene.unity` has exactly two root objects:

- `Main Camera`: orthographic, size 10, position (8,7,-10).
- `GameBootstrap`: a Transform plus one MonoBehaviour, `SceneBootstrap`, referenced by script GUID at line 255.

The project has no prefabs (0 `.prefab` files) and no project-authored ScriptableObject assets (the only `.asset` ScriptableObjects are TextMesh Pro's own font/settings files under `Assets/TextMesh Pro/`). Everything else is created at runtime.

The scene references `SceneBootstrap` by the GUID in `Assets/Scripts/_Core/SceneBootstrap.cs.meta`. `.meta` files have been committed since 2026-10-03, so the reference resolves on any clone; keep each `.meta` next to its asset when moving or renaming files.

#### SceneBootstrap (`_Core/SceneBootstrap.cs`)

`Awake` runs these steps in order:

1. `SetupCamera`: reuses `Camera.main` and adds `CameraController` with zoom 0.5-2.0.
2. `CreateSquareGrid`: a `SquareGrid` GameObject with a procedurally drawn cell sprite.
3. `CreateCharacters`: `PC_Hero1..4` (Player team, controllable) and `NPC_Enemy_0..14` (Enemy team, not controllable). Each is a `SpriteRenderer` plus a `CharacterController` with no stats yet; the enemy slots come from `GameManager.CreateNPCPoolSlot` (`initialEnemySlots = 15`), and `SetupEnemyEncounter` adds more for a larger encounter (ENC-001).
4. `CreateUI`: Canvas (ScreenSpaceOverlay, `CanvasScaler` 1920x1080), an `EventSystem` if missing, `CombatUI` and its panels (initiative, party, 3 NPC panels, combat log, action buttons, feat toggles) and `SpellTestingPanel`.
5. `SetupGameManager` (:998):
   - `gameObject.AddComponent<GameManager>()` (:1002).
   - Assigns `Grid`, `PC1..4`, `NPC`, `PCs`, `NPCs` and `CombatUI`.
   - Adds the other UI components to the Canvas and calls their `BuildUI`: Inventory, CharacterSheet, QuickItemUse, StaffSpellSelection, Wish, CharacterCreation, Skills, FeatSelection, SpellSelection, SpellPreparation. Adds `LootCollectionUI`.
   - Calls `Init()` on the Ring, Wondrous, Rod, Staff, Race, Item, Feat, Spell and CraftableItem databases.
   - Starts the `WireButtons` coroutine. After one frame it binds the `CombatUI` action buttons to `GameManager.Instance.On*ButtonPressed` (`WireButtons`, :1102).

Other GameObjects created at runtime:

- In `GameManager.Start`: `PathPreview`, `HoverMarker`, `CharacterHoverTooltipUI` (via `EnsureInstance`, parented to the Canvas), `PlanarTravelSystem`, `CreatureTrapSystem`.
- On first use, added to the GameManager's GameObject when no existing instance is found (`FindObjectOfType`, or `StoreInventory.Instance` via `EconomyService.EnsureStoreInventoryInitialized`): `EncounterSelectionUI`, `PreCombatHubUI`, `CampUI` (a campaign's first morning), `StoreInventory`, `PreCombatInventoryUI`, `StoreUI`, `CraftingWorkshopUI`.
- On first use, on new GameObjects under the Canvas: `CombatEndXPUI` (`Campaign/PostFight/UiPostFightDecider.cs`) and `LevelUpUI` (`UI/CharacterSheet/UiLevelUpDecider.cs`).
- Self-creating singletons: `AreaEffectManager`, `WindEffectManager`, `ExperienceCalculator`, `GameSettings`.
- `DebugCommands`, created by `[RuntimeInitializeOnLoadMethod]` with `DontDestroyOnLoad`.

#### GameManager singleton and lifecycle

`GameManager` (`_Core/GameManager.cs:23`) is a MonoBehaviour on the `GameBootstrap` GameObject. It is a partial class split over 94 files (about 63,500 lines, re-counted 2026-10-30; 94 files since gameplay loop step 34 added `_Core/GameManager.WornItems.cs`, 2027-01-02, 93 since step 33 added `_Core/GameManager.Fallen.cs`, 2027-01-01, 92 since gameplay loop step 31 added `_Core/GameManager.Aftermath.cs`, 2027-01-01, 91 since gameplay loop step 30 added `_Core/GameManager.CampActions.cs`, 2026-12-31, 90 since gameplay loop step 29 added `_Core/GameManager.TimePassage.cs`, 2026-12-31, 89 since gameplay loop step 24 added `_Core/GameManager.CampaignLoop.cs`, 2026-12-28, 88 since gameplay loop step 23 added `_Core/GameManager.Camp.cs`, 2026-12-28, 87 since gameplay loop step 13 added `_Core/GameManager.Campaign.cs`, 2026-12-28, 86 since gameplay loop step 8 added `_Core/GameManager.Rest.cs`, 2026-12-27, 85 since gameplay loop step 5 added `_Core/GameManager.PostFight.cs`, 2026-12-27, 84 since batch 17 step 9 added `_Core/GameManager.GropeAndLook.cs`, 2026-12-25, 83 since batch 17 step 8b added `_Core/GameManager.AttackSquareClick.cs`, 2026-12-24, 81 since combat basics step 19 added `Combat/Actions/Executors/GameManager.FeatAttacks.cs` and `_Core/GameManager.FeatAttackPanel.cs`, 2026-12-20, 79 since step 18 added `Combat/Actions/Executors/GameManager.MoveAttackMove.cs` and `_Core/GameManager.MoveAttackMovePanel.cs`; `_Core/GameManager.ScenarioHarness.cs` is editor-only), and it owns all session state:

- the party and enemy lists;
- `CurrentPhase` (`TurnPhase {PCTurn, NPCTurn, CombatOver}`; a backing field whose setter raises the inert `ScenarioHooks.PhaseChanged` on a change) and `CurrentSubPhase` (13-value `PlayerSubPhase`), both at :207-241;
- the pending-action and targeting fields;
- summons, test flags and loop statistics.

`GameManager.Instance` is assigned in `Awake` (:471-478). A second instance destroys its own GameObject. There is no `DontDestroyOnLoad`. `CurrentPhase` defaults to `PCTurn` (enum value 0) before the first combat, so a raw `CurrentPhase == PCTurn` check is true out of combat, and `EvaluateCombatEnd` could end a fight that nobody fights (CORE-018).

Awake-before-wiring caveat: `AddComponent<GameManager>()` runs `GameManager.Awake` immediately, before `SceneBootstrap` assigns `Grid`, `PCs`, `NPCs` and `CombatUI`. Consequences:

- In Awake, `MovementService.Initialize` receives a null `Grid`, and `InputService` receives a null camera. `Start` initializes both again (:601-609).
- `BaseCombatManeuver.Initialize` caches `combatUI = null`.
- Services read `CombatUI` through lambdas (`() => CombatUI`) for this reason.
- New code that needs scene references must read them in `Start` or later, or take a provider.

`Update` does two things (poison secondaries are counted in rounds at initiative counts since 2026-11-24, `PoisonTiming`, CMB-007, not here):

- It returns early (after hiding the hover tooltip) while `ScenarioHooks.SuppressPlayerInput` is set (scenario harness runs) or while any of `WaitingForCharacterCreation`, `WaitingForEncounterSelection`, `WaitingForPreCombatInventory`, `WaitingForLootCollection` or `WaitingForDefeatChoice` is set. These flags are how modal phases block world input.
- Otherwise it feeds `InputService` and updates the hover previews.

`OnDestroy` unsubscribes events and calls `Cleanup` on the AI, CombatFlow and maneuver components.

#### How services are created

`GameManager.Awake` (:471-564) first calls `InitializeDiseaseAndPoisonDatabases`, then adds each MonoBehaviour service to the GameManager's own GameObject (not a separate one) with `_x ??= gameObject.GetComponent<T>() ?? gameObject.AddComponent<T>()`, then calls `Initialize(...)`. The `Initialize` signatures differ:

- `AIService` and `CombatFlowService` take `(this)`.
- `EconomyService` takes `(this, () => CombatUI, Campaign.StartingGold)` (1000 in the skirmish, 0 in a campaign, whose characters bring their gold) and changes the purse and stash of `GameManager.Campaign`; its `OnGoldChanged` follows the purse, whoever pays from it; without a GameManager (unit tests) it keeps a `CampaignState` of its own. `Awake` then calls `BeginSession(SessionMode.Skirmish)` (gameplay loop steps 13 and 17).
- `SummoningService` and `EncounterService` take `(this, () => CombatUI)` (`SpellApplicationService`, which took `_conditionService` too, was deleted by batch 11 step 29, SPL-056).
- `MovementService` takes `(Grid, GetAllCharacters)`; `ConditionService` takes `Func<List<CharacterController>>` only.
- `InputService` takes a camera plus four callbacks, then `RegisterClickHandler` is called for five `InputMode` values.
- `DispelMagicService` takes five `Func`/`Action` callbacks.

`TurnService` has no `Initialize`. `GameManager` subscribes to its `OnTurnStarted`, `OnNewRound`, `OnInitiativeCountReached`, `OnInitiativeCountRemoved` (re-anchors the durations of a creature that leaves the order or moves in it, CMB-006), `OnDelayedTurnResumed`, `OnDelayLost` and `OnSuspendedTurnClosing` (Delay, combat basics step 15) and `OnCombatEnded` events. ConditionService has no subscription of its own (`BindTurnService` was removed on 2026-10-09, CMB-006); GameManager calls it once per turn, per initiative count and per round boundary.

Awake also creates:

- 4 plain C# behavior controllers: Confused, Charmed, Fascinated, Frightened.
- 5 empty maneuver components (see [Dormant and unused infrastructure](#dormant-and-unused-infrastructure)).
- `CommandProcessor` (assigned with plain `=`, not `??=`).

None of these exist in the scene file. The `??` operator bypasses Unity's overloaded null check, which is harmless here only because the fields start null.

### GameManager partial files

There are 94 files (gameplay loop step 34, 2027-01-02, added `_Core/GameManager.WornItems.cs`; step 33, 2027-01-01, added `_Core/GameManager.Fallen.cs`; step 31, the same day, added `_Core/GameManager.Aftermath.cs`; step 30, 2026-12-31, added `_Core/GameManager.CampActions.cs`; step 29, the same day, added `_Core/GameManager.TimePassage.cs`; step 24, 2026-12-28, added `_Core/GameManager.CampaignLoop.cs`; step 23, the same day, added `_Core/GameManager.Camp.cs`; step 13, 2026-12-28, added `_Core/GameManager.Campaign.cs`; step 8, 2026-12-27, added `_Core/GameManager.Rest.cs`; step 5, 2026-12-27, added `_Core/GameManager.PostFight.cs`; batch 17 step 9, 2026-12-25, added `_Core/GameManager.GropeAndLook.cs`; step 8b, 2026-12-24, added `_Core/GameManager.AttackSquareClick.cs`; combat basics step 22, 2026-12-20, added `Combat/Actions/Executors/GameManager.StartFullRound.cs`; step 19, 2026-12-20, added `Combat/Actions/Executors/GameManager.FeatAttacks.cs` and `_Core/GameManager.FeatAttackPanel.cs`; step 18 added `Combat/Actions/Executors/GameManager.MoveAttackMove.cs` and `_Core/GameManager.MoveAttackMovePanel.cs`; step 17 added `_Core/GameManager.ReadyPanel.cs`; step 16 added `Combat/Actions/Executors/GameManager.ReadyAction.cs`; batch 13 step 19 added `Combat/Special/GameManager.MonsterTriggers.cs`, step 16 added `Combat/Actions/Executors/GameManager.ClassAbilityActions.cs`, step 15 `GameManager.EquipmentActions.cs` and step 14 `GameManager.ItemActions.cs` in the same folder; step 9 added `Combat/Actions/Executors/GameManager.MoveAction.cs`; step 3 added `_Core/GameManager.ActionRunner.cs` and `Combat/Actions/Executors/GameManager.ActionCores.cs`; batch 12 step 21 added `Combat/Maneuvers/ChargeCore.cs`, step 19 `Combat/Maneuvers/GameManager.ManeuverCore.cs`, step 17 `GameManager.AttackCore.cs`, steps 13 and 15 `GameManager.AttackResolved.cs` and `GameManager.AttackedReactions.cs`, step 5 `GameManager.TurnStart.cs`; batch 11 step 7 added `GameManager.CastCore.cs` and `GameManager.CastDeciders.cs`), found with `grep -rlE '^\s*public partial class GameManager\b' Assets/Scripts`. Both naming styles occur: `GameManager.X.cs` and `GameManager_X.cs`. Nine files with system-sounding names are also partials.

| Folder / file | Lines | Responsibility |
|---|---|---|
| **_Core/** (24) | | |
| GameManager.cs | 12,772 | Main partial: singleton, state and enums, Awake/Start wiring, creation callbacks, encounter selection, hub, preset/random setup, the reset before the next encounter, `Update`/input routing, `StartCombat`, turn callbacks, `StartPCTurn`/`ShowActionChoices`, item/scroll/wand/staff use, 32 of the 55 GameManager `On*ButtonPressed` handlers, `*ForAI` wrappers (~11133-11397), path and hover previews. |
| GameManager.CombatActions.cs | 2,603 | `OnCellClicked` routing by sub-phase; movement with AoO (the PC's click path and `ExecuteMovement`, which runs the move entry since batch 13 step 9; the shared AoO helpers and the segment walker `ExecutePathWithMovementAoOs`); attack target clicks; off-hand, full attack and special-attack execution; hand-off to `CombatFlowService`; `EndActivePCTurn`. |
| GameManager.AttackCore.cs | 772 | The one attack-sequence executor (batch 12 step 17; CMB-091, CMB-045, CMB-096, CMB-173, D9): `RunAttackSequence` runs an `AttackSequenceRequest` (`Combat/Core/AttackSequence.cs`: the PC Attack button's click, the Full Attack button, an NPC attack, an AoO) step by step through the same stages for PCs and NPCs (`AttackSequenceStage`), `RunAttackSequenceSync` for synchronous callers, the natural-attack pick, `IsTargetInStepRange` and the Rapid Shot declaration `TryDeclareRapidShotForAttack`. |
| GameManager.AttackResolved.cs | 550 | The one post-attack hook `OnAttackResolved` (batch 12 steps 13-15): the stages every resolved attack step runs (thrown drop and ammunition, Concentration, reactions, the target's reaction, free trip, Improved Grab, Cleave, summon cleanup, combat end, `AttackResolvedEvent`), `RunAttackResolved`/`RunAttackResolvedSync`, the Cleave and Improved Grab prompts. |
| GameManager.AttackedReactions.cs | 399 | Reactions to being attacked or disturbed (batch 12 step 15, D1): `NotifyAttackedOrDisturbed`, the deferred queue, the bombardier beetle's acid spray. |
| GameManager.Camp.cs | 228 | The screen between the fights of a campaign (gameplay loop steps 23 and 32): `OpenCamp`, `WaitingForCamp`, its entries (`CampEntries`), the question before time passes (`ConfirmWhatEnds`), who can still prepare spells, the party's cards and the log, and `_subWindowHome`, where the store, inventory, spell and crafting windows lead back to. |
| GameManager.CampaignLoop.cs | 136 | The campaign from fight to fight (gameplay loop step 24): `BeginPlay` and `GoOnAfterFight`, where campaign and skirmish part; `EnterStage` (morning, fight, break, day off), `GoOnOnce`, `WaitInCamp`, `StartHeldFight`. |
| GameManager.Campaign.cs | 129 | The campaign in play (gameplay loop steps 13 and 17): `Campaign` (`CampaignState`), `Mode`, `BeginSession`, the one place that starts it over, `GiveUpCampaign`, `EnterPartyMember`, by which a character in a party slot becomes a member, and `EmptyPartySlotsBeyond`, which clears and hides the slots a smaller party does not fill. |
| GameManager.CombatEnd.cs | 363 | The shared combat-end check `EvaluateCombatEnd` (both sides, by team, through `CombatEndRules`; `GetCombatEndSides` remembers which sides had members this combat and counts a creature the opposing side controls as out of its own side, `IsOutOfHostileSideByPartyControl` and `IsOutOfPartySideByHostileControl`; a tie rolls the dying PCs' stabilization first, `ResolvePartyDyingAfterBothSidesOut`, CORE-038), `CheckCombatVictory`, XP registration of defeated enemies (active creatures only, so an unused pool slot's old creature gives none; at a victory also the foes the party controls), victory and defeat handling, the defeat screen and `StartNewPartyAfterDefeat` (CORE-011, CORE-037, CORE-034, CORE-001). |
| GameManager.Damage.cs | 102 | The shared damage path for everything but weapon hits (SPL-004): `DealDamage` (`ApplyIncomingDamage` with a `DamagePackets` packet, then `AfterDamageTaken`: concentration and death), `ApplyDamagePacket` (mitigation only, for pipelines that read `SpellResult`), `DescribeMitigation` (log suffix). The combat-end check stays with the caller. |
| GameManager.CombatFlowAccessors.cs | 107 | `Combat_*` getters, setters and forwarders over private state. |
| GameManager.LootCollection.cs | 403 | Post-combat loot: the once-only start of the after-fight stages (`BeginPostCombatLootCollection`), who shares the XP (`GetPartyForXP`, asked at the fight's start), the gathering of the loot list and the transfer of an item into the stash. |
| GameManager.PostFight.cs | 338 | The stages after a won fight (gameplay loop step 5): `NewPostFightContext`, `RunPostFight` and its stages `RollSpoils` (treasure, coins, appraisal by who can act, loot list), `RunAftermath` (step 28, with `CutLinks` and `ReturnOwnGear`; the rules for one creature are in `FightAftermath`), `AwardExperience`, the rest (or the way off the field without one) and `EndPostFight`; `TakeLoot`. `AskPostFight` asks the decider and ignores a second answer. |
| GameManager.Rest.cs | 424 | The way off the battlefield after a won fight, in named parts (gameplay loop step 8) and three groups (step 26): `EndBattlefield` (field effects, items on the ground, summons, squares, a started action, poisons), `MakePartyFresh` (the full restore) and `ReadyForNextFight` (start squares, a fresh turn). `RestorePartyAfterCombat` is the whole rest, `LeaveFieldWithoutRest` the first and the last group; `PartyStartSquares`. |
| GameManager.CampActions.cs | 455 | One action outside a fight (gameplay loop step 30): `RunOutOfFight` runs a catalog entry for anybody, in reach of the target and in fresh rounds, and moves the campaign's clock; `RefusalOutOfFight` says beforehand why it would not (step 32); `LongCasting` makes a casting of more than a round a `CampTask`; `RefusalBetweenFights` is the test of the time left. [combat-actions.md](architecture/combat-actions.md), "Outside a fight". |
| GameManager.TimePassage.cs | 95 | Time outside a fight (gameplay loop step 29): `ListenToClock` lets the party live through what the campaign's clock passes (`TimePassage`), `TickRoundOutsideFight` is one round without a turn order. |
| GameManager.Aftermath.cs | 197 | The minute after a won fight in a campaign (gameplay loop step 31): `PassMinute` plays it round by round with an `IAftermathDecider`, `ActInAftermath` is one action of it; `WaitForSomebody` passes time while nobody can act, `LoseWithoutFight` is the defeat when nobody comes round; who cannot fight stays behind (`StaysBehind`, `RejoinParty`). [combat-and-grid.md](architecture/combat-and-grid.md), "After a won fight" |
| GameManager.Fallen.cs | 100 | The dead of a campaign (gameplay loop step 33): `EnterTheFallen` enters whoever has died in the list (`CampaignState.EnterFallen`), `TakeFallenOffField` takes places, panels and squares away, `PutFallenBack` and `WelcomeBack` go around the full rest that stands in for the day off; `GearOf` and `TakeGearOf`. |
| GameManager.WornItems.cs | 148 | What a creature wears and holds, changed outside a fight (gameplay loop step 34): `ChangeWornItem`, the one way for both inventory windows; `ArmorTask` and `ChangeArmorTogether` by `DonArmorRules` (`Combat/Actions/DonArmorRules.cs`); who is free to help (`FreeHelpers`). |
| GameManager.NPCSetup.cs | 1,319 | `SetupEnemyEncounter` (pool growth `EnsureNPCPoolSize` and `CreateNPCPoolSlot`, spawn squares through `EncounterSpawnPlacement`, ENC-001), `ResetCharacterSlotForSpawn` and `ResetPCSlotForNewCharacter` (CRE-046), `InitializeNPCFromDefinition`, `BuildRuntimeAIProfile`, spawn overrides. |
| GameManager.NPCTurns.cs | 1,563 | `SingleNPCTurnFromInitiative`; summon AI; NPC attacks, full attacks and spellcasting (`TryNPCPerformSpellCast`, which runs the cast core through `RunCastSync` since batch 11 step 8); breath weapon; grab/trip helpers. |
| GameManager.TestConfigs.cs | 1,875 | 22 `Configure*TestParty` methods, `RestoreStandardPartyLayout` (shows the slots that hold a member). |
| GameManager.TestPanel.cs | 110 | F12 panel bridge: `TestCastSpellFromPanel`, `CleanupTestPanelCast`. |
| GameManager.ScenarioHarness.cs | 1,340 | Editor-only (`#if UNITY_EDITOR`) `Harness_*` entry points for the scenario harness: build the party from creation data or exact `CharacterStats`, spawn enemies at exact squares, start, halt and reset combat (the reset also releases grapple links, CMB-038), begin and end a campaign (gold, stash, counters, windows), dump turn state and the open prompt, call the PC menu callbacks (open the Special Attack menu and click a maneuver button as a player would, pick a spell, cancel a selection) and answer the AoO prompt. No game code calls it. |
| GameManager.TurnStart.cs | 585 | The turn-start routines (batch 12 steps 5-6): `BeginCombatantTurn` (every creature, from `OnTurnStarted`, before the turn-skip gate: ongoing effects, regeneration, cooldowns, once-per-round flags, Aid Another expiry, `StartNewTurn`, the gaze saves, `GazeRules.SaveAtTurnStart`, batch 16 step 12, the turn-start combat-end check; decision D3), `BeginActingTurn` (after the gate: the Turn Undead proximity check, the bearer's aura and, since batch 16 step 14, its stench, `StenchRules.SaveAtBearerTurnStart`) and `TickRageAtCount` (rage at the barbarian's initiative count). |
| GameManager.TreasureGeneration.cs | 152 | `GeneratePostCombatTreasure` (EL of `GetDefeatedEnemiesForXP` -> `TreasureGenerator.Generate`). Its `ShowTreasureUI` path has no external callers. |
| GameManager.ActionRunner.cs | 400 | The action catalog's runners (batch 13 step 3): `RunPlayerAction` (the executor, then the entry's `UiAfter`; nothing after an entry or core that owns its UI) and its inlined form `RunPlayerActionInline` (step 9, the PC's move and withdraw), `RunAIAction` (a nested enumerator; pre-checks Extracted and New entries; since step 6 the legal set in shadow mode, `ActorActionSet.Check`, a `[ActionSet]` `Debug.Log` line on a pick outside it), `RunAIActionInline` and `RunAIActionNow` (the pure-move forms for the AI wrappers: frame-identical and synchronous), `ResolveActionProvocation` (the one non-movement AoO loop, never ends a turn), `ConfirmActionProvocation` (its prompt alone) and `TryShowActionAoOConfirmation` ([Combat actions](architecture/combat-actions.md)). Total defense (batch 13 step 4) is their first live caller (the PC button, the cornered panicked creature); since step 6 every AI action call runs `RunAIAction`. |
| GameManager.ReadyPanel.cs | 251 | The PC's Ready button and panel (combat basics step 17, 2026-12-20, D1, PHB p.160): `OnReadyButtonPressed` (the action: an attack, a spell the PC can ready, a counterspell), `ShowReadyTriggerChoice` (T1-T4; T1 only when the PC threatens a square), `ShowReadyWatchedChoice` (the creature, or any enemy for T2 and T3), then `RunPlayerReady` (the catalog's ready entry through `RunPlayerAction`); the option labels `Ready*Label` that the harness's Ui `Step.Ready` picks. Under fair information the creatures are those of the initiative strip (`ReadyWatchChoices`, batch 17 step 22). |
| GameManager.MoveAttackMovePanel.cs | 318 | The PC's Spring Attack and Shot on the Run buttons (combat basics step 18, 2026-12-20, CMB-023, PHB p.100): `OnSpringAttackButtonPressed`, `OnShotOnTheRunButtonPressed` (the flight block `IsActionBlockedByFlight`, the start gate `MoveAttackMoveRules.StartRefusal`), then three clicks in the move mode (`HandleMoveAttackMoveClick`: the attack square, the target, the end square, each highlight and click checked by `PlanMoveAttackMove`; the end squares through `MoveAttackMoveAcceptedEndSquares`), the attack-of-opportunity confirmation when the move provokes (`MoveAttackMoveThreateners`), then the entry through `RunPlayerActionInline` with a `MoveAttackMoveRequest` (`UiMoveAttackMoveRequest`; level legs). |
| GameManager.AttackSquareClick.cs | 162 | What a player's attack click means (batch 17 step 8b, 2026-12-24, CMB-376, CMB-429, CMB-094; PHB p.152, DMG p.295, p.302): `PickAttackAt` turns the clicked square into an `AttackPick` (a creature the character sees, the unseen foe it believes to be there, else the square), `ShowUnseenAttackSquares` marks the believed squares and those that the dark makes random, `AttackedText` names what the player is told is attacked. |
| GameManager.FeatAttackPanel.cs | 114 | The PC's Whirlwind Attack, Manyshot and Stunning Fist buttons (combat basics step 19, 2026-12-20, CMB-022, PHB p.97, p.101, p.102): `OnWhirlwindAttackButtonPressed`, `OnManyshotButtonPressed` (the target list within 30 ft., then the arrow count when more than two may be fired, `RunManyshot`), `OnStunningFistButtonPressed`; each through `RunPlayerAction` with the flight block. |
| **Spell/Resolution/** (29) | | |
| GameManager.CastContext.cs | 274 | The per-cast context (batch 11 step 4): the cast stack (`BeginCast`, `EndCast`, `EndPendingCast`, `EndAllCasts`; a misuse raises `ScenarioHooks.CastStackViolation`) and the old `_pending*` names as read-only views of the current cast's `SpellCastRequest` (batch 11 step 29), plus `UiCastChoicesForAnswer`, through which the UI's choice dialogs answer ([Spells: per-cast context](architecture/spells.md)). |
| GameManager.SpellHandlerRegistry.cs | 555 | The single-target spell handler registry (batch 11 step 5): one `SpellHandlerEntry` per `TryResolve*SpellEffect` handler (spell ids, gate, ContinueToBuff), `RunSingleTargetHandlers`, the handler step of both `PerformSpellCast` and `TryNPCPerformSpellCast` (step 6; the cast core's Handlers stage since steps 7 and 8) ([Spells: handler chains](architecture/spells.md)). |
| GameManager.CastCore.cs | 2,392 | The staged cast core (batch 11 steps 7 to 10, its rules unified in steps 11 to 15): `ExecuteCast` runs a cast through one method per stage (`CastStage`: Legality, Cost, Ward (since batch 12 step 12: a spell aimed at a warded opponent rolls the caster's one Sanctuary or Hide from Undead save; a failure loses the action, keeps the slot), Distraction, Failure, Spend, ConcentrationOnCast, Provocation, Counterspell, InvisibilityBreak, RingCounterspell, MirrorImage, TargetBlink, Globe, SwarmImmunity (since batch 15 step 13: a targeted spell has no effect on a swarm, MM p.316), Resolve, Handlers, Buff, PostCast, CombatEnd) to the single exit `FinishCast`; `CheckLegality`; `RunCastSync` (the synchronous run for the AI decider); `CastOutcome`; the legacy quirk bits it read are all gone (batch 12 step 18). The PC (step 7) and NPC (step 8) single-target casts run on it, the PC area casts (step 9) and the summon, Grease and held-charge casts (step 10) too, through the Area, Summon, Grease and HoldCharge resolve variants. Since step 13 the Legality stage refuses a silenced verbal cast and the Distraction and Failure stages (entangled Concentration, arcane spell failure, Blink and deafness) are one rule on every path (`CastComponentRules`, `BlinkCastRules`). |
| GameManager.CastDeciders.cs | 307 | The deciders' side of the cast core: the UI decider's choice dialogs and pickers (`UiFillCastChoices`), AoO prompt (`UiChooseCastProvocation`) and UI follow-up before the combat-end check and of a finished cast (`UiBeforeCastCombatEndCheck`, `UiOnCastFinished`); the AI decider's provocation (`AiResolveCastProvocation`) and follow-up (`AiOnCastFinished`). |
| GameManager.SpellCasting.cs | 6,903 | Spell targeting and casting orchestration (`BeginPendingSpellTargeting`; the request builders `PerformSpellCast`, `PerformAoESpellCast`, `PerformSummonMonsterCast`, `PerformSummonSwarmCast` and `BeginHoldTouchCharge`, which hand the open cast to the cast core; the summon resolves `ResolveSummonMonsterCast` and `ResolveSummonSwarmCast`), summon spawn and despawn, `TickSummonDurations`, `TickAllSpellDurations`. |
| GameManager.DispelCounterspell.cs | 86 | `_dispelMagicService` field plus thin delegates to `DispelMagicService`. |
| GameManager_Spells_A/B/C/E/L/N/V.cs | 60-234 each | One or two spells each: Align Weapon; Blink, Bestow Curse; Contagion; Enervation; Lesser Globe; Neutralize Poison; Vampiric Touch. |
| GameManager_Spells_D.cs | 780 | Death Ward, Divine Power, Dismissal, Daylight, Displacement, Death Knell, Dimension Door, Dimensional Anchor, Black Tentacles. |
| GameManager_Spells_F/G/H/K/M/P.cs | 189-325 each | Freedom of Movement, Flame Arrow, Fire Shield; Greater Magic Weapon, Greater Invisibility; Hold Person, Halt Undead, Haste; Keen Edge; Mass Enlarge/Reduce, Magic Vestment; Prayer, Poison, Phantasmal Killer. |
| GameManager_Spells_I.cs | 898 | Imbue with Spell Ability (also `OnUseImbuedSpellButtonPressed`), Invisibility Purge/Sphere, Ice Storm. |
| GameManager_Spells_R.cs / _S.cs | 603 / 760 | Remove Disease/Curse/Blindness, Repel Vermin, Rage, Ray of Exhaustion, Rainbow Pattern / Searing Light, Spell Immunity, Slow, Shout, Silence, Sound Burst, Spiritual Weapon, Shield Other. |
| GameManager_Spells_W.cs | 1,160 | Wind Wall, Wall of Fire/Ice resolution, Resilient Sphere, Wish (`HandleWishSpellCast`, `HandleItemWishCast`). |
| GameManager_Spells_Cantrips.cs | 350 | Utility cantrips (Ghost Sound, Create Water, Message, Prestidigitation, Mending, ...). |
| GameManager_Spells_MagicFang.cs | 112 | Magic Fang. |
| GameManager_Spells_Phase1.cs / _Phase2.cs | 1,165 / 803 | Higher-level spells added for staves (Cone of Cold, Chain Lightning, Hold/Charm Monster ... / Disintegrate, Sunburst, Earthquake, Heal, Resurrection, Plane Shift ...). |
| GameManager_Spells_Shared.cs | 399 | Fireball, Lightning Bolt, Call Lightning; the alignment bursts (Chaos Hammer, Holy Smite, Order's Wrath, Unholy Blight); cleric spell duration ticks. |
| **Spell/Special/** (8) | | |
| GameManager_ConcealmentAreas.cs | 479 | Obscuring Mist, Fog Cloud, Darkness, Sleet Storm, Stinking Cloud, Solid Fog, Glitterdust and Web areas. |
| GameManager_FlamingSphere.cs | 675 | Flaming Sphere control (`OnControlFlamingSphereButtonPressed`), turn-start damage, AI control. |
| GameManager_Grease.cs | 750 | Grease area/object/armor modes (the mode prompt, the request builder `PerformGreaseCast` and the cast core's Grease resolve `ResolveGreaseCast`), ticking, clearing. |
| GameManager_HolyAreas.cs | 379 | Consecrate / Desecrate. |
| GameManager_MirrorImage.cs | 324 | Mirror Image's cast handler (the image count), the cast core's figure pick for a spell, the caster's movement confounding its foes, cleanup; the rule itself is `Spell/Special/MirrorImageRules.cs` (batch 11 step 26). |
| GameManager_WallOfFire/Ice/Force.cs | 681 / 315 / 208 | Wall placement modes and targeting. |
| **Spell/Domain/** (3) | | |
| GameManager_DomainPowers.cs | 987 | Cleric granted powers (`OnDomainPowerButtonPressed`, `TickDomainPowerDurations`). |
| GameManager_DomainSpells.cs / _DomainAreaSpells.cs | 569 / 256 | Domain spells (Hold Animal, Heat Metal, ...) and domain area spells (Entangle, Spike Stones, ...). |
| **Combat/Maneuvers/** (6) | | |
| ChargeCore.cs | 826 | The one charge core for PCs and NPCs (batch 12 step 21): `ChargeRequest`, `ChargeOutcome`, `ChargeRules.HasChargeAction` (the full-round action or the partial charge, D2), the request builders `ChargeRequestForUi`/`ChargeRequestForAI`, `CanCharge` (pure legality), `ExecuteCharge(ChargeRequest, ChargeOutcome)` (pay, the step loop with its AoOs, the end, the -2 AC, the combat-end check), `ResolveChargeEnd` (flanking, ward, smite, Spirited Charge, the bull rush or `AttackSequenceRequest.ForCharge`), the pounce step and rakes. |
| GameManager.ManeuverCore.cs | 565 | The maneuver core's legality and executor for PCs and NPCs (batch 12 step 19): `CanStartManeuver`, `TryPayManeuver` (the cost table `ManeuverActionCost.For`), `ExecuteManeuver` (pay, ward, initiation AoOs, resolution, aftermath, post-attack hook), `CanAffordManeuverForUi` and the UI decider's prompts. Its types (`ManeuverRequest`, `IManeuverDecider` and the two deciders) are in `ManeuverCore.cs`. |
| GrappleSystem.cs | 2,846 | Grapple suite (`OnGrapple*ButtonPressed`), also `OnOverrunButtonPressed`. |
| OverrunSystem.cs | 897 | The one overrun for PCs and NPCs (`RunOverrunMove`): the PC destination selection, the AI plan, the defender's avoid-or-block prompt and the block. |
| StandardManeuvers.cs | 1,767 | Disarm and sunder, including dual-wield prompts; the shared bull rush push and follow (`ResolveBullRushPushAndFollow`, `ExecuteBullRushMovement`) and `TryPushTargetAway` (Gust of Wind's push); some trip/feint helpers. |
| SupportActions.cs | 1,621 | Aid Another; the charge mode (button, targeting, path, `CanChargeTarget` over `CanCharge`), the thin PC and NPC charge wrappers and the charge bull rush (`ResolveChargeBullRush`). |
| **Combat/Special/** (6) | | |
| GameManager.MonsterTriggers.cs | 372 | The monster triggers every bearer fires, PC or NPC (batch 13 step 19, D12, D13): `TriggerFrightfulPresence` (from `RunAttackSequence`, `ExecuteCharge` and the breath core; the HD, dragon, sight and immunity tests in `IsFrightfulPresenceWitness`; the per-bearer immunities in the static `FrightfulPresenceLedger`) and `ProcessTurnStartAura` (from `BeginActingTurn`, every acting turn, compelled ones included; gazes skipped since batch 16 step 12); `ApplyAuraEffect`, the one applier of an aura's or a gaze's effect by id, and `SlayByDeathEffect` (batch 16 step 12). |
| TurnUndeadSystem.cs | 640 | Turn undead: the legality (`CanUseTurnUndead`), the candidates (`GetTurnUndeadCandidates`), the PC targeting preview and skip question, the AI step `TryNPCTurnUndeadTurnForAI`, and the turned-state trackers; the rule is `ActionCore_TurnUndead` (batch 13 step 16). |
| TemplateSmiteSystem.cs | 118 | The PC Smite button and the AI smite declaration over `SmiteRules` (paladin and template smites; CHR-020). |
| LayOnHandsSystem.cs | 182 | The PC Lay on Hands button and the AI wrapper over `LayOnHandsRules` (CHR-020). |
| WildShapeSystem.cs | 186 | The PC Wild Shape button (form list or change back) and the AI wrappers over `WildShapeRules` (CHR-020). |
| BardicMusicSystem.cs | 404 | The PC Bardic Music button and its lists, the shared executors and AI wrappers over `BardicMusicRules`, the per-count and end-of-turn hooks of a performance, the record of hostile actions (fascinate's nearby combat), and the suggested creature's turn (CHR-026). |
| **Combat/Actions/Executors/** (9) | | |
| GameManager.ActionCores.cs | 743 | The cores of both sides that the catalog's executors call (`ActionCore_Reload`, `ActionCore_Crawl`, `ActionCore_DropProne`, `ActionCore_AidAnother`, `ActionCore_WakeAlly`, `ActionCore_AttackWall`, with their refusal helpers) and the forwarders to private cores, so an executor never calls a routed `*ForAI` wrapper: `ActionCore_StandUp` (the callers' gate, the player's StandFromProne prompt, then `ResolveStandUpFromProne`; batch 13 step 3) and, since step 6, `ActionCore_NpcAttack`, `ActionCore_FiveFootStep`, `ActionCore_BreathWeapon`, `ActionCore_RangedSpecial` and `ActionCore_Engulf` (the move and withdraw forwarders went with step 9; `ActionCore_IsCharmedBy` with step 20, replaced by `Combat/Core/CharmRules.cs`). |
| GameManager.MoveAction.cs | 318 | The one move executor of both sides (batch 13 step 9): `ExecuteMoveAction(MoveRequest)` (the shared movement legality, the path (none: refused, nothing spent), the spend before the first step for every mover (step 10, D3), the PC's per-step walk (a private `ExecuteMovement(MoveRequest, ...)` overload) or the segment walker under `MoveQuirk.AiSegmentLoop`), `RecordNoPath`, `RecordRefusedMovement`. No UI continuation ([Combat actions](architecture/combat-actions.md)). |
| GameManager.ItemActions.cs | 623 | The use-item and retrieve-item cores of both sides (batch 13 step 14, D7): `ActionCore_UseItem`, `ActionCore_RetrieveItem`, at the costs of `ItemUseRules`. |
| GameManager.EquipmentActions.cs | 512 | The equipment cores of both sides (batch 13 step 15, D8): `ActionCore_DrawWeapon`, `ActionCore_SheatheWeapon`, `ActionCore_ReadyShield`, `ActionCore_PickUpItem`, `ActionCore_DropItem`, at the costs of `EquipmentActionRules`. |
| GameManager.ClassAbilityActions.cs | 254 | The class-ability cores of both sides (batch 13 step 16, D9, D10): `ActionCore_TurnUndead` (pay first, closest first with line of effect, the pool stops at the first misfit), `ActionCore_Rage` (no action, own turn only), `ActionCore_DomainPower` (the activated domain powers; Sun's greater turning through the turning core). |
| GameManager.ReadyAction.cs | 757 | The Ready core and trigger points of both sides (combat basics steps 16 and 17, 2026-12-20, PHB p.160): `ActionCore_Ready` (stores the `ReadiedAction`, `Combat/Core/ReadyRules.cs`), the trigger points `FireReadiedOnMovement` (from `ResolveMovementAoOsBeforeStep`), `ResolveReadiedAtMoveEnd` (the end of each walk, climb or dive in place, charge and crawl), `FireReadiedOnCast` (the runner's pre-execute point, the AI's item cast and the UI cast's Legality stage; the readied counterspell through `TryResolveCounterspell`), `FireReadiedOnAttack` (`RunAttackSequence`, once the first attack passed its legality; `ExecuteManeuver`; the special attacks at the runner's pre-execute point), the stop of an interrupted creature that can no longer act (`ApplyReadiedMovementStop`, `StopAfterReadied`, `ReadyRules.TriggerActorStopped`), and the firing (`FireReadiedAction`: the initiative move `MoveReadierInInitiative`, then the readied attack `AttackSequenceRequest.ForReadied` or spell through `RunCastSync`); since step 17 the player's prompt (`AskReadiedReactions`: "Take the readied action?" for each player-run readier at the trigger points that can wait, `ReadiedPromptDue`, the decline stamp `PlayerDeclinedReadied`) and the deferred AI cast (`WithReadiedCastDeferral`, `TryDeferCastForReadiedPrompt`, `RunDeferredReadiedCast`, `ReadiedCastDeferred`). No UI calls here (ActionCatalogTests' executor scan): the PC panel is `_Core/GameManager.ReadyPanel.cs`. |
| GameManager.MoveAttackMove.cs | 592 | The split move of both sides (combat basics step 18, 2026-12-20, CMB-023, PHB p.100): `PlanMoveAttackMove` (the first leg and the gates, `PlanMoveAttackMoveFirstLeg`, then the second leg, `PlanMoveAttackMoveSecondLeg`; both legs' routes through `MoveAttackMoveRoute`, steered or direct; the static direct-attack gate and the attack from the attack square; the 5-ft. minimums and the total within the speed), `ActionCore_MoveAttackMove` (Spring Attack's suppression, leg 1 through `ExecuteMoveAction`, one `RunAttackSequence` step, leg 2 with `MoveRequest.BudgetSquares` and `ActionPaid`), `MoveAttackMoveAttackSquareCandidates`, `MoveAttackMoveAcceptedEndSquares`, and the catalog executor `MoveAttackMoveActionExecutor`. |
| GameManager.FeatAttacks.cs | 272 | The feat attacks of both sides (combat basics step 19, 2026-12-20, CMB-022, PHB p.97, p.101, p.102): `FeatAttackRequest`, `ActionCore_WhirlwindAttack` (the opponents fixed at the start, the full-round action, `RunAttackSequence` with `AttackSequenceRequest.ForWhirlwind`) and `ActionCore_Manyshot` (the target and arrow count, the standard action, `ForManyshot`), and the executors `WhirlwindAttackActionExecutor`, `ManyshotActionExecutor`, `StunningFistActionExecutor` (rules in `Combat/Core/FeatAttackRules.cs`). |
| GameManager.StartFullRound.cs | 62 | The start of a full-round action by either side (combat basics step 22, 2026-12-20, CMB-278, PHB p.142): `ActionCore_StartFullRound` (pays the standard action and stores the `StartedFullRoundAction` of `Combat/Core/StartedFullRoundRules.cs` on `CharacterController.StartedFullRound`) and `CheckStartedCastingOnDamage` (a started casting takes the damage Concentration check, PHB p.174, called by `CheckConcentrationOnDamage`). |
| **Encounters/** (1) | | |
| GameManager.DungeonEncounters.cs | 25 | `StartDungeonEncounterFromResult`: a prepared encounter takes the field and its `spawn_*` entries leave `NPCDatabase`; a campaign's held fights use it, the DMG tables' screen has its own way (`EncounterSelectionUI.StartFromTables`). |

### Service layer

All MonoBehaviour services live on the GameManager GameObject and are created in `GameManager.Awake`. Status values: **live** means used in normal play; **partial** means live, but a significant part of its API has no production callers; **unused copy** means a parallel implementation of logic that actually runs elsewhere.

| Class | Path | Kind | Purpose | Status |
|---|---|---|---|---|
| TurnService | Services/TurnService.cs | MonoBehaviour | Initiative order, round counter, turn events. | live |
| InputService | Services/InputService.cs | MonoBehaviour | Per-frame mouse and key input, mode-keyed click handlers. | live (events `OnWorldClicked` and others have no subscribers) |
| MovementService | Services/MovementService.cs | MonoBehaviour | Movement range, pathfinding wrappers, AoO and 5-ft step rules; the one movement legality `CanStartMovement` (static, with `MoveKind`; batch 12 step 22). | live |
| ConditionService | Services/ConditionService.cs | MonoBehaviour | Mirrors CharacterController conditions; turn and round expiry; escape saves. | live |
| AIService | Services/AIService.cs | MonoBehaviour | NPC turn coroutine (`ExecuteNPCTurn`), targeting, tactical routines. | live |
| CombatFlowService | Services/CombatFlowService.cs | MonoBehaviour | The PC attack click (`PerformPlayerAttack`: the direct-attack gate, ward break, flanking, range info; a single attack is a step of `GameManager.RunAttackSequence` through `PerformIterativeSequenceAttack`, a full or two-weapon attack goes to GameManager), `CalculateRangeInfo`, the attack log, the ranged AoO, ammunition checks. | partial (the `ExecuteAttack`/`RollAttack` "contract" methods, Whirlwind and Manyshot have no callers) |
| EconomyService | Services/EconomyService.cs | MonoBehaviour | Changes the party's gold and stash, which are `GameManager.Campaign`'s, and tells it (`OnGoldChanged`); creates `StoreInventory`. | partial (buy/sell pricing unused; `StoreInventory`/`StoreUI` price items themselves) |
| DispelMagicService | Services/DispelMagicService.cs | MonoBehaviour | Dispel checks, targeted and area dispel, counterspell resolution. | live (nothing in normal play readies a counterspell) |
| SummoningService | Services/SummoningService.cs | MonoBehaviour | Summon registry and ticking. | unused copy (no caller registers into it since the Lion's Shield moved to `GameManager.SpawnItemSummon`, CRE-005; `TickDurations` is never called; the live tracker is `GameManager._activeSummons`; its static summon-spell tests and `ActiveSummonInstance` are live; CORE-023) |
| EncounterService | Services/EncounterService.cs | MonoBehaviour | Defeated-enemy tracking, XP, encounter level. Its copy of the session's numbers went with gameplay loop step 13. | unused copy (only the static `CalculateEncounterLevel` is used, by `GameManager.GeneratePostCombatTreasure`) |
| BlinkCastRules | Spell/Casting/Core/BlinkCastRules.cs | static | The Blink spell's 20% caster and 50% target spell-failure rolls (PHB p.206). | live: the cast core's Failure and TargetBlink stages for every caster and the direct item use; folded from `Services/SpellResolutionService` by batch 11 step 29 (SPL-056), whose SR wrapper and test-only `RunPreCastChecks` went (the one SR check is `SpellSaveResolver.RollSpellResistance`) |
| SavingThrowResolver | Services/SavingThrowResolver.cs | static | Fort/Ref/Will saves with the Luck-domain reroll. | live (item behaviours, AIService, `GameManager_Spells_P.cs`). Parallel to `Spell/Casting/SpellSaveResolver`, which has its own global `SaveType`/`SaveResult`. |
| ConcentrationService | Services/ConcentrationService.cs | static | Concentration DCs and success chance. | live |
| SpellTargetingService | Services/SpellTargetingService.cs | static | Creature-type, alignment, HD and range predicates for spells. | live (called from GameManager spell partials; many methods have no callers) |
| DiceService | Services/DiceService.cs | static | Dice with an optional context label and logging. | live |
| TeamUtility | Combat/Core/TeamUtility.cs | static | `IsEnemy`/`IsAlly`: Player vs Enemy only; Neutral is neither; no alive check. | live |
| CombatLogHelper | Combat/Logging/CombatLogHelper.cs | static | Builds rich-text combat-log strings (colour constants without `#`). | live |
| CombatCalculationService | Combat/Utilities/CombatCalculationService.cs | static | Small combat formulas (touch attack, damage clamp, crit range; the bare 10 + level + modifier, tests only). | live |
| SpellSaveDCRules | Spell/Casting/SpellSaveDCRules.cs | static | The one spell save DC rule (SPL-001): casting class, class spell level, key ability, Heighten, Spell Focus, gnome illusion; spell-like ability (MM p.315) and magic-item (DMG p.214) variants. | live |
| SpellUtilities | Spell/Casting/SpellUtilities.cs | static | Save DC and casting ability modifier (delegate to SpellSaveDCRules), immunity checks. | live |
| SpellCastingHelper | Spell/Casting/SpellCastingHelper.cs | static | Effective CL, duration, dice-count helpers. | live (SR and damage helpers have no callers) |
| EffectService | Spell/Effects/EffectService.cs | static, stateful | Emanations (static list), daily effects, effect ticking. | live. Expired emanations are removed one by one, and an emanation ends with the tracked effect of its centre creature (`SpellEffectEndings`); the bulk `ClearAll` is called only from `GameManager.OnCombatEnded`; see [the runtime loop](#what-the-game-is-and-the-runtime-loop). |
| DiceRoller | Utilities/DiceRoller.cs | static | `D4`..`D100`, `Roll(count, sides)`. | live |

Related static registries outside these folders: `MeleeReactionService` (Combat/Reactions), `CurseTracker` (Spell/StatusEffects; its records set the ability penalties on `CharacterStats`), `LineOfEffectService` (Spell/AreaEffects; its creature-to-creature test `CreatureLineOfEffect` beside it caches per pair of spaces, cleared at each turn start), `SightZones` (Combat/Core; what the zones in play do to sight, cached until a zone changes), `LightField` (Combat/Core; the ambient light and the light sources, batch 17 step 5, cleared between fights; `LightBearers` keeps the sources in step with what creatures bear and drop, step 5b). Self-creating MonoBehaviour singletons: `AreaEffectManager`, `WindEffectManager`.

### Dormant and unused infrastructure

These types compile and some are even instantiated, but they do not drive behaviour. Do not route new features through them expecting anything to happen.

| Item | Path | Status |
|---|---|---|
| GameEventSystem | _Core/GameEventSystem.cs | Lazy plain-C# pub/sub singleton with 20 event structs. Only 6 are published on live paths: from GameManager `CombatStartedEvent` (:3668), `TurnStartedEvent` (:3723), `NewRoundEvent` (:3755), `CombatEndedEvent` (:3846, rarely reached) and `TurnEndedEvent` (:3963, in `NextInitiativeTurn` after the end-of-turn HP state and the combat-end check and before `TurnService.EndTurn`; no subscriber in game code), and `AttackResolvedEvent` from `GameManager.FinishAttackResolved` (`_Core/GameManager.AttackResolved.cs:162`, one per resolved attack step; no subscriber). The only subscriber is `WallOfFireAreaEffect.cs:645` (heat-wave damage on `TurnStartedEvent`), so removing that publish breaks Wall of Fire. `Publish` catches and logs subscriber exceptions. |
| CommandProcessor, IGameCommand, IGameCommandAsync, 7 command classes | _Core/Commands/ | `CommandProcessor` is added in Awake (:563) into a field that is never read. No command is ever constructed, and every `Execute` only logs. |
| CombatStateMachine | Combat/Core/CombatStateMachine.cs | Instantiated as `GameManager.CombatState` (:30). Nothing transitions or reads it, so it stays Idle. Real state is `CurrentPhase`/`CurrentSubPhase` plus `InputService.InputMode`. |
| InitiativeSystem | Combat/Core/InitiativeSystem.cs | Static initiative roller with zero references. `TurnService` does this job. |
| GrappleSystem, OverrunSystem, StandardManeuvers, SupportActions, TurnUndeadSystem components | Combat/Maneuvers/, Combat/Special/ | Each is an empty `class X : BaseCombatManeuver { }`. All are added, `Initialize`d and `Cleanup`ed by GameManager, but nothing calls any member on them. The real code is the `partial class GameManager` in the same file. |
| SummoningService, EncounterService | Services/ | Parallel copies of logic that lives in GameManager (see the service table; CORE-023). Changing them does not change gameplay. `SpellApplicationService` was deleted and `SpellResolutionService` folded into the cast core as `BlinkCastRules` by batch 11 step 29 (SPL-056). |
| GameManager.SetupCharacters, StartPlayerTurn, OnCharacterCreationComplete (2-PC), OnDualWieldButtonPressed, OnFullAttackDefensivelyButtonPressed | _Core/GameManager.cs | Unreachable or without callers. `OnCharacterCreationComplete` is assigned to the legacy `OnCreationComplete` callback in `Start`, but `NotifyCreationComplete` always prefers `OnCreationComplete4`. |

### Folder map of Assets/Scripts

There are 877 `.cs` files (872 recounted 2026-11-16, about 417K lines; batch 14 step 1 added 5 on 2026-11-23). The layout comes from the Phase 5B reorganisation (commit 8a79a42, 2026-05-27), which was a pure directory move. An old path such as `Core/X.cs` or `Magic/X.cs` in a pre-2026-05-27 doc resolves by globbing `**/X.cs`. Counts below are `.cs` files.

```
Assets/Scripts/
  _Core/ (23)            GameManager.cs + 16 GameManager.*.cs partials (ScenarioHarness is editor-only),
                         SceneBootstrap, GameEventSystem, ScenarioHooks, GameSettings, GameConstants, PlaneType
    Commands/ (3)        dormant command pattern
  AI/ (15)               AISpellcastingStrategist, AiAttackGuard, AiLegal, AiMoveAttackMoveChoice (combat basics step 18), AiOutOfReach, AiRangeRules (batch 15 step 2: a fixed-range profile's preferred range, AI-038), AiWeaponFallback, LastKnownPositionTracker, SpellCategoryClassifier,
                         AIProfile base, NaturalAttackChoice, AiManeuverChooser (batch 14 step 9: the maneuver scorer), AiDamageMemory (batch 14 step 2: who hurt a creature since its previous turn started),
                         AIBehaviorData,
                         SpellcasterAIBehaviorData, NPCTemplateAIConfigurator
    Debug/ (5)           AiDecision (batch 17 step 15, global namespace): one decision's timing scope and its kept answers, in every build; AiDecisionTimer and AiDecisionTrace (batch 14 step 1, global namespace): the decision-time measurement and decision trace, editor and development builds only, outside every trace hash; TruthProbe (batch 17 step 13b, harness option probe=on): the lines of AI code that read a foe's true numbers or place in a decision; UnknownTargets (step 15b): AI actions aimed at a foe that the actor does not know of, for the harness
    Knowledge/ (16)      target facts for AI scoring (batch 13 step 7, namespace DND35.AI.Knowledge): KnowledgeTypes (FactKey, KnowledgeLevel, WoundBand, FactValue; batch 14 step 2 added 16 keys), KnowledgeService (ITargetView, IKnowledgeProvider, OmniscientKnowledgeProvider; since batch 17 step 13 also who is there, where (Sighting) and their numbers), SubjectNumbers (batch 17 step 13: SubjectNumbers and TrueNumbers), CreatureMemory (step 14: what a creature learned about the others by watching), KnowledgeFrame (step 15: the answers one AiDecision keeps, and FrameCheck, their check under probe=on), PerceivedKnowledgeProvider (step 15b: fair information, chosen by GameSettings.information, off by default) with EstimatedNumbers, EstimateTable (the guesses, AI tuning), SeenLook (what a foe looked like when last seen) and ConditionVisibility (which conditions show), KnownPlace (step 18: how far away a creature has another, for its choices; with KnownSpaces, step 21: the spaces it has them in, for the choice of an area), KnowledgeFacts, FactQuery, AIControlFlags, CognitionTier (batch 14 step 3: Mindless to Brilliant from Intelligence), KnowledgeLegacyAttribute (batch 14 step 8: marks code that still reads a creature's true state until batch 17; documentation only, unused since batch 17 step 18)
    Valuation/ (6)       namespace DND35.AI.Valuation: AttackValue (batch 14 step 2: the AI's hit chance and expected damage estimates); SpellValue (batch 15 step 12: a spell's effect in the same expected hit points); ManeuverOdds (batch 14 step 8: a trip's, grapple's, disarm's or sunder's odds from the terms the rolls add); TurnOptionValue (step 13: the melee turn's aid and total defense values, FoeReach); DomainPowerValue (step 14: the domain powers' values) and TargetNumbers (forwards to KnowledgeService.Numbers since batch 17 step 13, the observer its first parameter since step 13b; asked for a target's check modifiers, of the state behind a foe's reach, AI-089, and of a hit after a creature's immunity, damage reduction and resistance, `HitAfterMitigation`, AI-091, and since batch 15 step 12 of the numbers SpellValue reads: armor class, hit points lost, saves, spell resistance, energy resistance, distance)
    Personality/ (8)     weighted personality traits (batch 14 step 3, namespace DND35.AI.Personality; since step 4 `GameManager.InitializeNPCFromDefinition` and the scenario harness build personalities through PersonalityFactory; since step 5 the target, ignore-downed, adaptive retarget and coup de grace sites read them through AiBlend, since step 6 the charge, movement, ranged-risk, keep-away and out-of-reach sites): TraitDefinition, TraitDatabase (the seven starter traits), Considerations, PersonalityProfile, PersonalityValidator, PersonalityFactory, AiBlend, SelfFacts (the creature's own facts for the vote, step 5)
    Spellcasting/ (9)    AiConversionPlanner, AiMetamagicPlanner, AreaAimSearch, AiItemCastCandidates (scroll and wand candidates, batch 15 step 16), AiSpellLikeCandidates (spell-like candidates, batch 16 step 16, DC5), AiCastDecider (the NPC cast's choices, batch 11), AiCastChoiceHeuristics (its energy, shield and weapon picks, step 22), AiSpellCandidates (the ordered retries, step 22), SpellScoreTerms (batch 15 step 12: a spell score's named terms for the decision trace)
    Profiles/ (20)       AIProfile subclasses (namespace DND35.AI.Profiles)
    Custom/ (1)          unreferenced example profile
    Consumables/ (1)     AiConsumableChooser (batch 15 step 15, global namespace, stateless): the AI's healing-potion choice (DC4: drink at 40% or less, administer to an unconscious ally beside it), run through the use-item entry; it replaced AIConsumableManager
  Character/
    Controller/ (2)      CharacterController (16,387 lines, not partial), CharacterEquipment
    Stats/ (11)          CharacterStats, Alignment, HPState, conditions/tags
    Classes/ (10) + Bard, Druid, NPC, Paladin, Ranger, Shared   class definitions
    Creatures/ (37)      NPCDatabase + NPCDatabase_* partials (letters plus Dragons, Lycanthropes,
                         Skeletons, Zombies) and a few creature-data helpers; SpellLike/ (3): SpellLikeAbility,
                         SpellLikeAbilityRules (batch 16 step 15), MonsterSpellLikeData (the MM lists, step 17)
    Templates/ (14)      creature templates (skeleton, zombie, lycanthrope, NPC templates)
    CreatureClass/ (5), Familiar/ (1), Feats/ (3), Progression/ (7), Races/ (3),
    Religion/ (4), Skills/ (4; SkillSettingRules: the bonuses that hold in this setting, batch 17 step 10), Specialization/ (1)
  Combat/
    Core/ (54)           AttackCalculator, AttackSequence, AttackLegality, CleaveRules, TurnDurations, WardSaveLedger, ThreatSystem, RangeCalculator, SizeCategory, TeamUtility, CombatEndRules,
                         ControlWardRules (batch 15 step 17), DamageModel, BullRushRules, PerceptionRules (turn-start Listen check, every actor, CMB-094), ReadyRules (the readied action and its triggers, combat basics step 16), MoveAttackMoveRules (Spring Attack and Shot on the Run, combat basics step 18), StartedFullRoundRules (a started full-round action: a load, a coup de grace or a 1-round casting completed next turn, combat basics step 22),
                         SightRules (the one sight rule: who sees whom, and the visual concealment, batch 17 steps 2 and 3), SightZones (step 4), LightField (the light, step 5), LightEmission and LightBearers (what sheds it, step 5b), HidingRules (who has not spotted a creature that hides or waits, step 10), NoticeRules and SightRecorder (noticing the unseen, and what is seen, step 6) and CallRules (what allies tell each other, step 7b): the only writers of sightings, OutcomeRecorder (who saw which result; the only writer of CreatureMemory, step 14), NaturalHidingRules (the four monsters that are hard to see by nature, step 6b), OtherSenses and LightSensitivityRules (blindsight, true seeing, blindsense, tremorsense, scent; daylight, step 7), AttackAim with SquareAttackRules (attacks at a square, step 8), GropeRules (step 9; its fellows ManeuverAimRules in Maneuvers/ and SpellAimRules in Spell/Casting/Core/ aim maneuvers, rays and touches at a square),
                         dormant CombatStateMachine/InitiativeSystem
    Actions/ (26: the action catalog, ActionCatalog, ActionIds, ActionLegality and Executors/ with 14 files, batch 13; DirectSpellEffectExecutor since batch 15 step 14), Conditions/ (12), Behaviors/ (7), Maneuvers/ (9), Special/ (10: SpecialTrace, the inert mark channel of the soak's special columns, since batch 16 step 1; Breath/BreathEffect.cs, a breath mode's failed-save effect and its immunities, since batch 16 step 10), Reactions/ (3),
    Mounts/ (4), StatusEffects/ (1), Logging/ (2), Utilities/ (2)
  Spell/ (1: BonusType)
    Data/ (9)            SpellData, SpellID, SpellNames, SpellSlot, SpellSchool, ...
    Database/ (25)       SpellDatabase + 23 SpellDatabase_<letter> partials (A..Z, some letters
                         absent) + SpontaneousCastingType
    Casting/ (15) + Core/ (16: BlinkCastRules, ConcentrationRules, SpellComponentRules, SpellSaveRules, SpellCastRequest, CastContext, CastSource, CastChoices, CastAim, ICastDecider,
                         UiCastDecider, CastResourceSnapshot, CastStageTrace, CastActionRules (HeldChargeDeliveryRules),
                         CastComponentRules, CasterLevelRules), Components/ (8, SpellEffectEndings since gameplay loop step 27), Effects/ (1: EffectService)
    Resolution/ (29), Special/ (10), Domain/ (3)  mostly GameManager partials (Special/ also MirrorImageRules)
    AreaEffects/ (32), StatusEffects/ (29)
  Equipment/             Items/ (9), Inventory/ (10), Weapons/ (18), Armor/ (10), Rings/ (7),
                         Rods/ (5), Staves/ (3), Wondrous/ (4), SpecificItems/ (4), Enchantments/ (7),
                         Materials/ (1), SpellStorage/ (3), Effects/ (1), Store/ (3: StoreInventory, StoreUI, StoreSelling)
                         (no .md files remain under Assets/Scripts)
  UI/                    Common/ (8), Combat/ (12), CharacterCreation/ (7), CharacterSheet/ (6),
                         Inventory/ (3), Spells/ (6), Encounter/ (7), Crafting/ (1), Wish/ (1),
                         Start/ (1: StartMenuUI, the first screen, gameplay loop step 17)
  Services/ (15)         see Service layer
  Campaign/              what happens outside a fight (gameplay loop, docs/designs/gameplay_loop.md)
    CampaignState.cs     mode (SessionMode, step 17), purse, stash, numbers and members of the campaign (CampaignState,
                         CampaignMember, Fallen; step 13);
                         the one in play is GameManager.Campaign (_Core/GameManager.Campaign.cs)
    Start/StartingKits.cs  the PHB starting packages and the gold rolled by class (step 19); GameManager.GiveStartingKit gives
                         a created character the kit its record names, by default the class's own (KitKind.Legacy);
                         a campaign's characters take a package or rolled gold (step 20)
    Day/ (5)             a fight day rolled ahead (step 22): FightDay (CampaignState.NextDay) with its HeldEncounters,
                         FightDayRoller (the party's level, how many fights, the roll), HeldEncounterTruth (who waits there,
                         the only one to ask); CampaignLoop (what follows a stage, how long the party can wait) with
                         IDayDecider, and UiDayDecider, the player's (step 24)
    CampaignClock.cs     the campaign's time, GameManager.Campaign.Clock (step 14): rounds since day 1, 7:00. OnNewRound adds
                         each round of a fight, which raises nothing; Advance and AdvanceTo pass time outside a fight, cut at
                         every full hour (Advanced, HourPassed, DawnPassed). The campaign's stages (step 24) and actions (30) advance it
    TimePassage.cs       what that time does to the party (step 29): PassRounds, PassHour, PassDawn, called by the clock's
                         events alone (GameManager.ListenToClock); jumps to the next round in which something is due
    RoundCounters.cs     every count of rounds that can run on a member, his gear or around him: a new one needs its line here
    RecoveryRules.cs     how a creature below 0 hit points comes round by the hour and the day (step 31; PHB p.146), who
                         still needs first aid, who cannot fight
    OutOfFightAction.cs  what became of one action outside a fight (step 30, GameManager.RunOutOfFight): rounds, refusal
    CampCastDecider.cs   the cast core's decider there: every choice was made before the cast
    SpellCampRules.cs    which spells a screen between fights offers, and which choice a spell still lacks
    CampPicker.cs        what the party can do between fights as rows to choose from: who, what, on whom (step 32)
    PartyCards.cs        a member's card on that screen: state, slots, uses, what runs on him and for how long (step 32);
                         the grey one of a dead member (step 33)
    CampTasks.cs         tasks of more than a round, side by side: the clock moves once, by the longest (R21)
    HealSkillRules.cs    the Heal check with its kit, long-term care and treating a disease (step 34)
    RestRules.cs         natural healing: a night or a day in bed, with care or without (Night, Heal), and fatigue by the
                         hours rested (AfterHours); step 35. Only the wait for a party in which nobody can act uses it in
                         play until the day off does (steps 41, 42)
    Purse.cs             money in copper (Purse), and whose purse pays (PurseOf: the party's one, Campaign.Purse, for a
                         member, else CharacterStats.OwnPurse; step 16)
    PostFight/ (8)       PostFightContext, IPostFightDecider, UiPostFightDecider (step 5: the after-fight stages' data and
                         who answers them; the stages are _Core/GameManager.PostFight.cs); LastingEffects (what becomes
                         of each condition after a fight) and FightAftermath (ends what ends with it; step 28);
                         IAftermathDecider with AftermathRound, and its two answers, AftermathPolicy (helps without a
                         question) and UiAftermathDecider (the player's window; step 31)
  Encounters/ (14)       DMG dungeon tables, CSV parser, spawner, random encounter system,
                         EncounterSpawnPlacement (spawn squares, ENC-001), GameManager.DungeonEncounters partial;
                         Loadouts/ (2: NpcSpellLoadouts, NpcSpellLoadoutBuilder; the DMG caster spell lists, batch 15 step 8; the MM innate casters' lists, step 9)
  Crafting/ (10)         item creation feats and workshop logic
  TreasureGenerator/ (7) DMG treasure (5 files in namespace DND35e.Treasure) + global TreasureItemConverter, TreasureUI
  Effects/ (5)           diseases and poisons (not spell effects)
  Grid/ (6)              SquareGrid, SquareCell, SquareGridUtils, PathPreview, MovementTerrain, PathSearch (with MoveSearch)
  World/ (2)             PlanarTravelSystem, CreatureTrapSystem (mostly inert)
  Utilities/ (12)        DiceRoller, CameraController, DebugCommands, IdentifierExtensions, ...
  Identifiers/ (2)       two editor-only ContextMenu smoke tests (the real ID types live elsewhere)
  Tests/ (203)           static RunAll() suites in 14 domain subfolders, shared test helpers in Utilities/, plus Runner/ (StaticSuiteRunner)
                         and Scenarios/ (the editor-only scenario harness: model, runner, trace, checks, steps,
                         expectations, fast mode, session guard, fresh-session batch driver, soak statistics,
                         Catalog/ of smoke, rules and soak definitions); ScenarioHooks (in _Core/) is null in
                         normal play and rules code must never read it
```

The empty legacy folders left by the reorganization (`Core/`, `Magic/`, `CombatSystems/`, `Classes/`, `Store/`, `Inventory/`, `UI/Panels/`) were removed on 2026-10-03. Resolve an old doc path such as `Magic/X.cs` by file name (`**/X.cs`).

### Cross-cutting conventions

**Namespaces.** Almost all code is in the global namespace. The exceptions are:

- `DND35e.Identifiers` (13 files): `SpellNames`, `SpellID`, `ItemIDs`, `ItemID`, `RingNames`, `WondrousItemNames`, `GameConstants`, `IdentifierExtensions` and a few enums. 302 files import it.
- `DND35.AI`, `DND35.AI.Profiles`, `DND35.AI.Custom` and `DND35.AI.Knowledge` (33 files; `Knowledge` is the 6 files in `AI/Knowledge/`), `DND35.AI.Valuation` (1 file) and `DND35.AI.Personality` (7 files, `AI/Personality/`).
- `DND35e.Treasure` (5 files).
- `DND35.Magic` (`CounterspellData`).
- `System.Runtime.CompilerServices.IsExternalInit` (`_Core/IsExternalInit.cs`, batch 14 step 3): the internal marker type C# 9 `init` accessors need, which Unity's .NET Standard 2.1 profile lacks; the read-only trait rows of `AI/Personality/` use it.
- `Tests.*` (209 files).

Name clashes to know about: `CharacterController` shadows `UnityEngine.CharacterController` (it resolves only because global-namespace types win over `using UnityEngine`); the global `SaveType` clashes with `SavingThrowResolver.SaveType`; the global `DamageType` and `DND35e.Identifiers.DamageType` have different ordinals.

**String IDs.** Spells, items and NPCs are keyed by snake_case strings:

- Spells: `SpellNames.FIREBALL == "fireball"`, looked up with `SpellDatabase.GetSpell(id)`.
- Items: `ItemIDs.LONGSWORD`, looked up with `ItemDatabase.CloneItem(id)`. The string overloads are marked `[Obsolete]` (warning only), but `CloneItem(ItemIDs.X)` is still the dominant call style.
- NPCs and encounter presets: plain literals such as `"goblin_warchief"` and `"goblin_raiders"`, looked up with `NPCDatabase.Get(id)`, an exact match.

The enums `SpellID` and `ItemID` exist but are rarely used.

**Static databases with lazy `Init()`.** `ItemDatabase`, `SpellDatabase`, `NPCDatabase`, `RaceDatabase`, `FeatDefinitions`, `RingDatabase`, `WondrousItemDatabase`, `RodDatabase`, `StaffDatabase` and `CraftableItemRegistry` hold static dictionaries guarded by `_initialized`. Getters call `Init()` themselves, so call order rarely matters. `SceneBootstrap.SetupGameManager` warms most of them up. Tests that touch static state must reset it themselves.

**Never mutate templates.** Database entries are shared reference objects. Clone before you modify:

- items: `ItemDatabase.CloneItem`;
- spells: `SpellData.Clone()`, as used by `SpellCastRequest.CloneForCast` and `AiMetamagicPlanner`;
- NPC definitions: `NPCDefinition.Clone()`, as used by templates and `DungeonEncounterSpawner`.

There is one deliberate exception. `SpellCategoryClassifier.ReclassifyAll`, called from `SpellDatabase.cs:80`, rewrites `SpellData.EffectType` globally when the spell database initialises; see [Spell data model](architecture/spells.md#spell-data-model).

**UI built in code.** There are no prefabs. Each UI class builds itself through `BuildUI(canvas)`, `EnsureBuilt()` or `UIFactory` helpers. Phase transitions are callback-driven: `Open(onSelect, onBack, onStart, onClosed, ...)`. How panels are hosted (eager vs lazy) is described in [UI: built entirely in code](architecture/ai-encounters-ui.md#ui-built-entirely-in-code).

**Logging.** Player-visible text uses `CombatUI?.ShowCombatLog(CombatLogHelper.<Semantic>(emoji, text))` (details in [Combat log](architecture/combat-and-grid.md#combat-log)). About 1,300 of the roughly 1,500 `ShowCombatLog` calls follow this pattern. Do not hand-write `<color>` tags. `CombatLogger` is an older formatter with one user (`FormatSavingThrow`, from `SavingThrowResolver`). Diagnostics use `Debug.Log` with bracketed tags; grep a tag to trace a flow in the Console:

- `[PlayNow]`
- `[CombatStart]`
- `[CombatPhase]`
- `[Initiative]`
- `[TurnService][Flow]`
- `[CombatEnd]`
- `[LootFlow]`
- `[CombatReset]`
- `[TestPanel]`
- `[AI][Spell]`

**Dice.** Three random sources coexist, all backed by `UnityEngine.Random`, with no seeding hook in game code (some tests call `Random.InitState`). Every `DiceRoller` die and every `DiceService` die (min 1) is drawn first and then passed through the inert test filter `ScenarioHooks.FilterRoll`, which returns it unchanged in normal play; raw `Random.Range` sites bypass it (TST-033):

- `DiceRoller` (Utilities): about 77 referencing lines, none in test code (one comment).
- `DiceService` (Services): about 150 referencing lines (about 130 outside tests), adds an optional context label.
- Raw `Random.Range`: about 45 non-test lines outside the two dice helpers (`AttackCalculator` weapon damage dice are filtered through `ScenarioHooks.FilterRoll` too).

The two `Roll` methods mean different things. `DiceRoller.Roll(2, 6)` is 2d6, while `DiceService.Roll(2, 6)` is one roll in the range 2..6; use `DiceService.RollMultiple(count, sides)` for NdS.

**Accessor wrapper families.** Services reach private GameManager state through public wrappers instead of direct field access:

- `Combat_*` (45 members in `_Core/GameManager.CombatFlowAccessors.cs`), used by `CombatFlowService`, `ActionButtonPanel`, `AttackSequence`, `AttackIntent`, the action-catalog executors (`DefenseExecutors`, `GameManager.ActionCores`) and a few spell partials.
- Public `*ForAI` methods, used mainly by `AIService`, also by the `AIProfile` subclasses and the Confused/Charmed/Fascinated/Frightened behavior controllers. 42 are in `GameManager.cs` (re-counted 2026-11-16, after batch 13 step 2 deleted three uncalled ones, AI-053), most in one block near the end of the file; the others are in the partials (CombatActions, NPCTurns, FlamingSphere, the Maneuvers and Special systems and more).
- One-line delegates kept for backward compatibility, e.g. `GameManager.DispelCounterspell.cs` and `IsEnemyTeam`/`IsAllyTeam` (`GameManager.cs:666-671`).

A new AI need normally means adding a new `*ForAI` wrapper.

**Identity.** `IsPC(c)` means `c.IsControllable` (`GameManager.cs:659`), not team membership. Use `TeamUtility.IsEnemy`/`IsAlly` for sides.

**How to find things.**

- GameManager members: `grep -rn "void MethodName" Assets/Scripts`. Never assume a method is missing because `GameManager.cs` lacks it; 74 other files declare the class.
- Button handlers: `grep -rn "On.*ButtonPressed" Assets/Scripts`. Most are bound in `SceneBootstrap.WireButtons`; a few are called from `ActionButtonPanel` and `CombatUI`.
- Before renaming a private GameManager method, grep `Assets/Scripts/Tests`. Tests reach private members by name through reflection: 42 test files make about 150 GetMethod/GetField/GetProperty calls (recount before relying on it: `grep -rE "\.(GetMethod|GetField|GetProperty)\(" Assets/Scripts/Tests`). A rename breaks them with no compile error.
- Tests are static classes with `RunAll()`, except three MonoBehaviour suites (`FlankingReachRulesTests`, `RangeCalculatorTests`, `ReachWeaponRulesTests`) that run from `Start` but are attached to no scene. There is no NUnit, no Unity Test Framework package and no asmdef, so they compile into the game assembly. No game code calls `RunAll()`; the editor-only `Tests.Runner.StaticSuiteRunner` (Tools > DND Tests, or `RunFromCommand` through the Unity MCP) runs them against `tools/tests/static-suites.json`. See [TESTING.md](TESTING.md).
