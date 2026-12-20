# Combat basics

> Status (2026-12-20): **in progress: stage 1 (steps 1-10, 10b and 10c) is built and committed through 650890a8, and its midpoint full regression (step 11) ran on it; stage 2 (steps 12-23) is under way: step 12 is built and committed (d7906488), step 13 is built and committed (6dcb694e), step 14 is built (uncommitted on 6dcb694e at its writing), step 15 is built (uncommitted on 2c09cff1 at its writing), steps 16-23 are not built.** The midpoint (`docs/TESTING.md` 3.2, batches 20261219-231927, -233113, -233326 and -233603): both static passes OK, smoke and the three soaks Pass, every moved hash placed at a stage 1 step, no new AI-080 kind, decision time within the batch 14 step 1 baseline; `rules/*` FAIL only by one stale test-only scenario, TST-057 (`rules/concentration-lapse-unmaintained-npc`, stale since step 8's unarmed provocation; no game regression), whose test-only fix came first in step 12 (TST-057 fixed 2026-12-20). Anchored at 9b1cedfb (batch 16 closed): every code claim and issue ID below was checked there on 2026-12-18 and 2026-12-19. Not verified in Play mode. The owner approved the plan and its place before batch 17 on 2026-12-02, answered Q1 ("Build it now") and Q5 ("Yes, use hearing"), and left Q2, Q3 and Q4 open, so their defaults apply. Stage 2 runs under the owner's 2026-12-02 approval of the whole plan; the owner has not asked to stop at stage 1 (step 11's option) and may still do so.

Books are cited by printed page (pdf page = printed + 1) and never quoted at length. "Checked" means the page was read in the owner's PDFs between 2026-12-02 and 2026-12-19. "Verify at step" means the step re-reads it before it builds.

## Summary

**Goal.** Bring the basic PHB chapter 8 combat rules up to RAW for every creature, PC and NPC alike. Basic combat was estimated on 2026-12-02 at about 75%. The core loop works. The gaps are four missing actions (Ready, Delay, Run, Tumble), no surprise round, no cover, five combat feats that do nothing, and a set of deviations that come up in ordinary fights.

**Placement.** After batch 16 (MM specials) and before batch 17 (fair sight). Later batches keep their numbers, as with the grouped AI turns work. Batch 17 then extends the battle start with sight (light, concealment, Spot against Hide); batch 19 adds the rest of the MM skill lines.

**Shape.** 27 steps in two stages:
- **Stage 1 (steps 1-10c, midpoint regression 11): the numbers.** Attack and AC terms, conditions, weapon feats with a chosen weapon, natural attacks, touch attacks, unarmed threat, line of effect and cover; then the monsters' Listen, Spot, Hide and Move Silently from the MM (10b, 10c).
- **Stage 2 (steps 12-22c, final regression 23): the actions.** Stand up, first aid and dying; Run; Tumble; Delay; Ready (with set against a charge and readied counterspells); Spring Attack and Shot on the Run; Whirlwind Attack, Manyshot and Stunning Fist; grapple; starting a full-round action; then awareness at the battle start and the surprise round (22b, 22c).

Each stage is useful alone. Stage 1 changes numbers in nearly every fight; stage 2 adds choices.

**Launch prerequisites:**
1. Batch 16 closed (done 2026-12-09, 9b1cedfb).
2. A clean master equal to origin/master.
3. Unity 6000.4.0f1 open on this project only, with the Unity MCP reporting `Application.dataPath` = `F:/DNDPrototype/Assets`.
4. `Library/Bee` present, and the compile check at 0 errors and 504 warnings.
5. The owner's go-ahead.

**Hash baseline.** Batch 16's closing runs (`docs/TESTING.md` 3.2):
- `rules/*` run 20261209-090934 (on 17e9d14f) and `smoke/*` run 20261209-043758;
- the baseline soak, batch 20261209-043810;
- the caster soak, batch 20261209-044010;
- the specials soak, batch 20261209-044239;
- the `group=pair` flier run, batch 20261209-044518.

**Stage 2 hash baseline (the midpoint, 2026-12-19 on 650890a8, `docs/TESTING.md` 3.2).** Stage 2's steps and step 23 compare with these runs and their recorded moves, not with batch 16's:
- `rules/*` run 20261219-231933 (TST-057's four Fail jobs, `rules/concentration-lapse-unmaintained-npc` seeds 1, 3, 4 and 5, expected until its fix) and `smoke/*` run 20261219-233041;
- the baseline soak, batch 20261219-233113;
- the caster soak, batch 20261219-233326;
- the specials soak, batch 20261219-233603.

Decision time: the batch 14 step 1 baseline (p50 0.96 ms, p95 12.13, max 53.1); batch 16's final baseline soak gave 0.95, 13.43 and 76.3; the midpoint's baseline soak 0.95, 13.74 and 87.6.

### Changes since the 2026-12-02 draft

No step was dropped, split or renumbered, and no owner decision changed.

- **Two rules were wrong or incomplete in the draft.**
  - Tumble makes a separate check for each opponent passed, not one check for all (PHB p.84; step 14).
  - Spring Attack needs at least 5 feet of movement both before and after the attack (PHB p.100; step 18).
- **Batch 16's elevation is worked in.** Reading R10 says how line of effect and cover work when a creature is in the air. R11 does the same for running and tumbling. Steps 9, 10, 13-16, 18, 22b and 22c name the elevation code they use.
- **Seven issues joined the steps** because their code is the code the step changes: CMB-081 (step 7), CHR-127 (step 2), GRID-037 (step 9), CMB-194 (step 8), CMB-204 and the Tumble half of a fall in CMB-306 (step 14), and one grapple stub of CMB-033 (step 21).
- **Ten issues are narrowed, not closed.** Section 8 lists what each keeps.
- **Facts about the code corrected:**
  - Weapon Focus is already a list of weapons; the dependent feats and the `Name (param)` strings are the gap (step 4).
  - `TurnService.AddToInitiative` rolls a new d20, so Delay and Ready need a move operation that keeps the roll (step 15).
  - Gaze, aura and Turn Undead checks also read line of effect (step 9).
  - A test pins that the `PlayerReaction` stop has no caller (step 17).
  - Batch 13's plan put Run in batch 18; Q2's default here replaces that.

## 1. Request

On 2026-12-02 the owner asked how far along basic combat is. The answer was about 75%, with a list of what works, what is missing and the common deviations, and a proposal for a combat basics batch after batch 16. The owner answered "Yes, draft it". To Q1 (keep the surprise round out until the monsters have Spot and Listen data?) the owner answered "Build it now", so this batch also builds the data the surprise round needs.

## 2. What exists today (checked in code at 9b1cedfb)

- **Ready, Delay and Run** are catalog entries with `ImplStatus.Missing` (`Combat/Actions/ActionCatalog.cs`: `ready` and `delay` cite CMB-029, `run` cites CMB-202). `ActionIds` has no id for first aid, Spring Attack, Shot on the Run, Whirlwind Attack, Manyshot, Stunning Fist or Tumble.
- **Run's legality is half built.** `MoveKind.Run` and `MovementService.CanStartMovement` know the run, with a multiplier of 4, or 3 in heavy armor or under a heavy load. The Run feat is not read. A creature flying by the Fly spell is refused (`AerialMovementRules.CanRunInCurrentMode`, PHB p.232, batch 16).
- **The turn order.** `TurnService` holds `InitiativeOrder`.
  - `AddToInitiative(combatant, isPC, insertAfter)` makes a new `InitiativeEntry`, which rolls a new d20. Summons use it.
  - `RemoveFromInitiative` raises `OnInitiativeCountRemoved(removed, heir)`, which hands the count's durations and poison to a neighbouring count.
- **Reserved seams.**
  - `CombatPresentation.MarkStop(StopKind.PlayerReaction, actor)` was reserved by grouped AI turns step 10 for a player-run creature's readied trigger. It has no caller, and `Tests/UI/CombatPresentationTests.cs` asserts that.
  - `AIService.TryAIReadyCounterspell` and `CharacterController.ReadyCounterspell` exist and are never called (SPL-047). The AI method uses a 30% dice roll and a flat 2D distance, which D3 replaces.
- **Movement has one executor.** Every mover goes through `GameManager.ExecuteMoveAction` (`Combat/Actions/Executors/GameManager.MoveAction.cs`): the PC's walk, the AI's path (`ExecutePathWithMovementAoOs`, which splits a path only at squares with attacks of opportunity), and climbs and dives in place. `ResolveMovementAoOsBeforeStep` is the point that can yield. `MovementService.RegisterStepHook` hooks are synchronous and cannot.
- **No cover code at all** (as of the anchor; built in step 10, `CoverRules`). No member computed a cover bonus. Three leftovers had no effect: `FeatManager.ShouldIgnoreCover` (Improved Precise Shot, read only by tests; step 10 gives it its caller), `MountSystem.TryCover` (still no caller) and the AI's `Movement.UseCover` (deleted in step 10).
- **Line of effect** lives in `LineOfEffectService` (`Spell/AreaEffects/`) and `AoESystem`.
  - Readers: area spells, summon placement, `GazeRules`, `AuraTriggerRules`, `TurnUndeadSystem` and one NPC-turn check. Weapon attacks and single-target spells don't read it (GRID-009).
  - Its geometry is one line from centre to centre. Since batch 16 step 5 it has a height-aware form (`IsBlocked(from, to, fromFeet, toFeet)`, `AoESystem.IsLineOfEffectBlockedAtHeights`), but the gaze and Turn Undead checks still use the flat one (GRID-037).
  - `HasBlockers` is a free early exit when no wall stands.
- **Elevation (batch 16).** Every creature starts a battle at elevation 0. `VerticalGeometry` gives heights, gaps, 3D reach and the +1 for higher ground; `AerialMovementRules.PlanFlight` prices climbs and dives; `FallingRules` handles stalls and falls.
- **Tumble** exists only as skill ranks, class skill lists and the total defense bonus. No movement or attack of opportunity code reads it (CMB-027), and fighting defensively ignores it (CMB-204).
- **Feats are bare names** (`HashSet<string>`, CHR-008).
  - Weapon Focus has a list of weapons (`CharacterStats.WeaponFocusWeapons`; `WeaponFocusChoice` reads its first entry).
  - Weapon Specialization and the Greater feats apply to every weapon in that list. Improved Critical applies to every weapon.
  - NPC entries in the `Name (param)` form do nothing: about 25 `Weapon Focus (x)`, plus Improved Natural Attack, Skill Focus (Hide) and Exotic Weapon Proficiency (repeating crossbow). Another 20 entries have a bare "Weapon Focus".
- **Five combat feats have no working path.** `CombatFlowService.PerformWhirlwindAttack` and `PerformManyshotAttack`, and `FeatManager.CanUseSpringAttack` and `CanUseShotOnTheRun`, have no production caller. Stunning Fist's on-hit code exists, but nothing declares the attempt.
- **Combat Expertise is live.** `docs/systems/RULES_COVERAGE.md` section 2.1 still lists it as inert, which is stale.
- **The attack mode is known.** `AttackIntent.Mode` (`Combat/Core/AttackIntent.cs`) carries Melee, Ranged or Thrown, so CMB-105 can read it.
- **Monsters have no skill ranks** (at planning time; steps 10b and 10c, built 2026-12-19, give the in-scope MM creatures and the dragons their four skills). `NPCDefinition` has no skill field, so every NPC rolls every skill untrained (CHR-067). 22 entries in 12 files keep a skill line as text in `SpecialAbilities`. The size modifier on Hide is applied. `GetRacialSkillModifier` (creatures with a race) and `GetFeatSkillBonus` (Alertness, Skill Focus (Hide)) already add terms. There are 249 `NPCDatabase_*` entries, test presets included; 231 creatures are in scope (`docs/systems/CREATURES.md`).
- **The battle start.** `GameManager.StartCombat` records the sides, makes everyone flat-footed until its first turn (`ConditionService.ApplyCombatStartFlatFooted`), then calls `TurnService.StartCombat`, which sets round 1 and starts the first turn at once. The minotaur's natural cunning and the formians' hive mind are handled (`EndHiveMindFlatFootedIfAnyAware`). There is no surprise round and no awareness step (CMB-028). The arena is 20 by 20 squares with a 20-ft ceiling, no walls and no light level.
- **Unseen creatures.** `PerceptionRules.ProcessTurnStart` and `LastKnownPositionTracker` already roll Spot against Hide and Listen for creatures that are unseen during a fight.
- **The single-action limit exists.** `ActionEconomy.SingleActionOnly` is set at the creature's turn start from its state (staggered, disabled, single-actions-only creatures). The surprise round sets it at the same point.

## 3. Rules readings (delegated; each step records its reading in `docs/systems/RULES_COVERAGE.md` 4.1 with the date and reports it)

- **R1. Prone shooters (step 3).** Checked. Three places state the rule:
  - PHB Table 8-5 note 3 (p.151): most ranged weapons can't be used while prone, but a crossbow or shuriken can, at no penalty.
  - PHB glossary (p.311): no ranged weapon while prone, except a crossbow.
  - DMG condition summary (p.301): the same as the glossary.

  Reading: crossbows and shuriken. Table 8-5 is the combat chapter's own rule and the more specific one.
- **R2. Soft cover (step 10).** Checked, PHB p.150-151.
  - The ranged cover rule counts any square occupied by a creature on a corner-to-corner line, so creatures give +4 cover against ranged attacks.
  - A melee attack against a target that isn't adjacent (a reach attack) uses the ranged rule, so creatures give cover there too.
  - An adjacent melee attack takes cover only from walls.
  - The PDF's Soft Cover paragraph says "against melee attacks"; the SRD's says "against ranged attacks". The reading follows the ranged rule's own text, which covers both.
  - Soft cover gives no Reflex bonus.
- **R3. Delay and durations (step 15).** An effect anchored to an initiative count stays on that count (PHB p.138, `TurnDurations`). The delaying creature's own start-of-turn and end-of-turn events (ongoing damage, the dying roll, a fear's flight, a flier's stall check) move with its new count, because they happen on its turn.
- **R4. Where a readied action interrupts (step 16).** Checked, PHB p.160: the readied creature acts just before the creature whose action triggered it.
  - A movement trigger fires at the step where the condition is first met: the square entered for "enters a square I threaten" (T1), or the first step for "moves" (T4). The mover then goes on with what is left of its action, if it still can.
  - A cast or attack trigger fires at the action runner's pre-execute point, before any of that action resolves.
- **R5. A straight line on the grid (step 13).** PHB p.144 has the run go in a straight line. Reading: the run's squares are those a line from the start square's centre to the end square's centre passes through, the same line test the cover step uses. No turns.
  - As built (2026-12-20, step 13): the run uses the charge's line instead of the cover step's, so the two straight-line movements share one test. The steps walked are the Bresenham line (`SquareGridUtils.GetStraightLinePath`); every square the runner's space sweeps from its start space to its end space, the start space included (`GetSquaresCoveredBySweptSpace`), must neither block nor slow it (`MovementTerrain.Classify`, as for the charge, owner ruling 2026-10-29); a creature's space on a walked step refuses the line (an ally's square may be passed, not ended in). The cost is the 5-10-5 count of the walked steps at the runner's height (`AerialMovementRules.PlanFlight`), so a flier runs level (R11) and a climb or dive in a run is refused. Recorded in RULES_COVERAGE 4.1 (2026-12-20).
- **R6. Two hands on a one-handed weapon (step 2).** PHB p.113 and p.134 give 1-1/2 times Strength (and double Power Attack, PHB p.98) to a one-handed weapon wielded in two hands. Reading: a creature holding a one-handed melee weapon with nothing in its off hand (no shield, no off-hand weapon, no held item) wields it in two hands; it may let go with one hand as a free action to cast. This is the only state the game tracks, so no toggle is added (D4).
- **R7. What an aware creature does in the surprise round (step 22c).** Checked, PHB p.137-138 and DMG p.22-23.
  - Only creatures aware of their opponents act. If no one or everyone is surprised, there is no surprise round.
  - PHB p.137 gives each a standard action; PHB p.138 allows a single move action or standard action. Reading: one move action or one standard action, plus free actions. A charge is allowed as a standard action, at up to speed (PHB p.154; already built in `ChargeCore` for `SingleActionOnly`).
  - One initiative roll per creature serves the surprise round and the regular rounds.
  - Unaware creatures stay flat-footed until their first regular turn (already built).
  - The surprise round is a round for durations: an effect created in it is anchored at its creator's count (`TurnDurations`, R3).
  - An unaware creature has no turn in the surprise round, so nothing that happens at its turn start happens then. It makes no gaze or sight-aura save as a looker. An aware gazer's active gaze and an aware bearer's stench work as on any turn.
- **R8. Awareness by hearing (step 22b).** Checked, PHB p.137 and p.78 (Listen); verify at step p.79 (Move Silently).
  - Each creature rolls Listen once and compares it with each opponent's DC: that opponent's Move Silently result if it moves quietly (armor check penalty applies), or DC 0 if it does not. DC 0 is the nearest row of the PHB Listen table (people talking).
  - +1 to the DC per 10 ft between the two (PHB p.78). A deafened creature fails (the existing rule); a creature inside a silence area cannot be heard.
  - A creature that hears at least one opponent is aware of the opposing side. A formian group shares awareness (hive mind, MM p.108; the existing flat-footed rule).
- **R9. The distance at which a battle begins (step 22b).** The DMG gives spotting distances only for wilderness terrain (DMG p.87-92) and leaves the dungeon to the DM (DMG p.22). Reading: the arena's starting layout is where contact happens, and the Listen distance is the distance between the two creatures' starting spaces, by batch 16's 3D creature distance.
- **R10. Line of effect and cover with elevation (steps 9-10; new 2026-12-19).** The PHB's corner rule is flat, and no core rule covers creatures in the air. The reading extends batch 16's DR7 (heights) and R16 (areas above walls).
  - **Both creatures on the ground** (their spaces reach the ground band, `VerticalGeometry.GroundBandHeightFeet`): the PHB rule as written.
    - There is line of effect when at least one line from a corner of the attacker's space to a corner of the target's space is not blocked by a solid barrier (PHB p.151 total cover, p.176).
    - The target has cover when, even from the attacker's best corner, a line to some corner of the target's square passes through a square or border that blocks line of effect, or (R2) through a creature's square (PHB p.150).
  - **Either creature aloft:** one line between the middles of the two spaces. A wall counts only if it stands at the line's height there, and a creature gives soft cover only if the line meets its space at its height.
  - A creature aloft gives no soft cover between two creatures on the ground.
  - A line passes through a square when it meets the square's interior; touching an edge or a corner does not count (the charge lane's existing convention, RULES_COVERAGE 4.1).
  - A big creature, in melee: the attacker picks any square of its own space and of the target's (PHB p.151). A ranged attack on a big target may aim at any of its squares, as PHB p.140 does for shooting into a melee.
  - Areas keep their own centre-line test; batch 16 settled their rule.
- **R11. Running and tumbling in the air (steps 13-14; new 2026-12-19).**
  - A flier may run if it flies in a straight line (MM p.312), priced like any flight (`AerialMovementRules.PlanFlight`). The Fly spell still bars it (PHB p.232).
  - The Tumble skill names no movement mode. Reading: a flier that meets the skill's conditions may tumble. Surface modifiers to the DC apply only on the ground. Tumbling "through" an enemy means entering a square it occupies at an overlapping height; passing above its space is not a tumble through it.

## 4. Design choices (game direction the owner may overrule; D6 and D7 approved with Q5)

- **D1. The Ready triggers offered.** RAW allows any trigger, but a game has to offer a list. Default list:
  - T1: an enemy enters a square I threaten.
  - T2: a chosen creature begins to cast a spell.
  - T3: a chosen creature makes an attack.
  - T4: a chosen creature moves.

  Readied actions:
  - a single attack (melee, ranged or thrown) at the trigger's creature;
  - a spell with a standard-action casting time (the target chosen when it fires: the trigger's creature, or self);
  - a readied counterspell against T2;
  - a move action (move to a chosen square, stand up, draw a weapon);
  - a free action;
  - a 5-foot step with the action, if the creature has not moved this round (PHB p.160).
- **D2. Delay input.** The player picks a creature in the initiative strip to act after. RAW lets the creature name its new count (PHB p.160). The pick may wrap into the next round, up to the creature's own count:
  - Acting in the next round before its regular turn raises its count to that point, and it gets no regular action that round.
  - If its regular turn comes up first, the delayed action is lost, though it may delay again.

  Inside grouped AI turns, the delayed PC's count is a stop point.
- **D3. AI use of the new actions.** The AI readies only in clear cases:
  - a melee creature with a set-against-charge weapon facing a likely charger;
  - a creature that cannot reach any enemy (AI-104's ground creature facing fliers) readying an attack for when one comes in reach;
  - a readied counterspell, when batch 15's spell values make it worth more than its own cast.

  The AI never delays; this is recorded as "Never (D3)" in `docs/systems/AI_ACTION_COVERAGE.md`. The AI tumbles when its route passes threatened squares and each check on the route succeeds at least half the time. It runs when frightened (AI-044's 4x flight); the AI's choice to retreat stays in batch 18. It uses Spring Attack, Shot on the Run, Whirlwind Attack, Manyshot and Stunning Fist through batch 14's scorer, in expected hit points.
- **D4. No grip toggle** (R6).
- **D5. Tumble input.** The PC move panel gets a Tumble toggle (half speed, or full speed at -10), shown only to a creature that is trained in Tumble and not slowed by armor or load (checked, PHB p.84).
- **D6. How a battle opens (Q5).** A random encounter opens as the DMG's usual dungeon case (DMG p.22): the two groups approach out of sight, then come into view at the arena's starting layout. Awareness is decided before contact, by hearing (R8, R9). A creature that heard nothing is caught unaware at contact, even though it then sees its foes.
- **D7. Who moves quietly (Q5).** Moving quietly costs half speed (PHB p.79), which is off the map and so costs nothing in the arena. Every creature with an Intelligence score approaches moving quietly; a mindless creature does not (DC 0). No party toggle and no AI choice are needed.
- **D8. Spot is not rolled at the start.** RAW needs cover or concealment to Hide (PHB p.76), and the arena has neither and no light level. An invisible creature stays unseen through the existing perception rules. Batch 17 adds Spot against Hide at the start, with light and concealment.

## 5. Owner questions (the plan applies the default unless the owner answers before the named step)

- **Q1. The surprise round (CMB-028).** **Answered (owner, 2026-12-02): "Build it now."** Steps 10b and 10c add the MM data (Listen, Spot, Hide, Move Silently) for every in-scope creature; steps 22b and 22c build awareness and the surprise round. These four steps are the owner's request and are never cut.
- **Q2. Run (CMB-202), step 13.** Open; still unanswered at step 13 (2026-12-20), so the default was built.
  - **Default:** build the action here for both sides, including the frightened creature's 4x flight. Only the AI's choice to retreat stays in batch 18.
  - **Alternative:** leave all of Run in batch 18, as batch 13's plan had it. The plan then has 26 steps.
- **Q3. The Ready trigger list (D1), step 16.** Open.
  - **Default:** T1-T4.
  - **Alternative:** a longer list (for example, "an ally falls", "a creature comes into line of sight").
- **Q4. Declining an attack of opportunity (CMB-287).** Open.
  - **Default:** not in this batch. Every attack of opportunity stays automatic. RAW lets a creature decline one, which matters because a creature gets one a round; building that is a prompt design (grouped AI turns S3).
  - **Alternative:** a session option "Ask before attacks of opportunity", off by default, built after step 17.
- **Q5. How a battle opens (D6, D7), step 22b.** **Answered (owner, 2026-12-02): "Yes, use hearing"**, the default below. The alternatives are kept for the record.
  - **Default:** D6 and D7. Contact happens at the arena layout; awareness is decided by hearing before contact; every creature with an Intelligence score moves quietly. Large or noisy groups seldom surprise anyone, because a listener needs to hear only one opponent. A small group with good Move Silently scores (goblins, a lone rogue) often does. Step 22c counts how often each side gets a surprise round in the three soaks and reports it.
  - **Alternative A:** the party chooses before each battle whether to move quietly, and the AI chooses for monsters.
  - **Alternative B:** contact by sight only. A surprise round then happens only when a creature is invisible at the start.

## 6. Steps

Every C# step runs `bash tools/compile_check.sh` and expects exit=0, errors=0 and the warning baseline then in force (504 at the anchor); a jump is a regression.

**Before each step, re-check its issues at HEAD.** An issue that is gone is dropped from the step; one that is narrowed shrinks it. This plan gives no line numbers: anchor on member names.

Each step keeps the docs true in the same commit:
- **Issues.** Delete fixed entries in `docs/issues/<PREFIX>.md`, rewrite narrowed ones, and update counts and Top issues in `docs/KNOWN_ISSUES.md`. File new issues at the next free ID at the time.
- **Rules.** Record its readings (R1-R11) in `docs/systems/RULES_COVERAGE.md` 4.1 and refresh the chapter 8 rows it changes.
- **System docs.** `docs/architecture/combat-actions.md` (new catalog entries), `docs/architecture/combat-and-grid.md` (cover, line of effect, tumble, run), `docs/systems/AI_ACTION_COVERAGE.md` (each new action's AI column), `docs/systems/PC_NPC_PARITY.md`, `docs/TESTING.md` (scenario rows, run records), `docs/DEVELOPMENT_RECIPES.md` ("Add a combat action" if the recipe changes).

House rules for every step:
- New `.cs` files get their Unity-generated `.meta`; never hand-write one.
- Grep `Assets/Scripts/Tests` before renaming or deleting a member (TST-006).
- New scenarios go in `Tests/Scenarios/Catalog/CombatBasicsScenarios.cs` (new in step 1).
- Each rule is one actor-agnostic path that the PC UI and the AI both call. `IsControllable` only picks between UI input and AI choice.
- A new catalog entry updates the `ActionCatalogTests` rows and gets a typed harness step where scenarios script it.
- New per-creature state is cleared in `ResetForNewCreature` or `GameManager.ResetCharacterSlotForSpawn` (CRE-046).
- Distances, reach, threat and adjacency between creatures use batch 16's 3D helpers, never the flat grid distance.
- Write "not verified in Play mode" in commit bodies for anything only read.

**TEST BUDGET rule for every step** (batch 13's rule):
- Run the new and touched scenarios and the touched subsystem's in a fresh Play session (`QueueFresh`), plus the static suites covering the touched code, edit and Play passes.
- A *broad* step also runs `smoke/*` seeds 1-3 and `soak/dmg-random-encounters` seeds 1-10.
- A behaviour step explains each moved hash with `ScenarioTraceDiff` (`docs/TESTING.md` 3.4).
- The full sweep and all three soaks run only in the two regression steps. Queue each soak as its own batch with `perSession=10`, never `soak/*`.
- Never run scenarios in a Play session that ran static suites.

| Step | Key | Issues | Kind |
|---|---|---|---|
| 1 | `cb-condition-terms` | CMB-066, -067, -068, -082, -065, -233, -249 | broad |
| 2 | `cb-weapon-terms` | CMB-088, -272, -298, -105, -275, CHR-127 | broad |
| 3 | `cb-prone-ranged` | CMB-196 | narrow |
| 4 | `cb-feat-parameters` | CHR-008, CMB-010 | broad |
| 5 | `cb-proficiency-feats` | CHR-022 (narrowed) | narrow |
| 6 | `cb-natural-attacks` | CMB-077, -140 | broad |
| 7 | `cb-touch-terms` | CMB-235, -172, -081 | broad |
| 8 | `cb-unarmed-threat` | CMB-135, -268, -279, -194 | broad |
| 9 | `cb-line-of-effect` | GRID-009 (narrowed), GRID-037 | broad |
| 10 | `cb-cover` | CMB-238 (narrowed), -237, -269 | broad |
| 10b | `cb-mm-stealth-perception-1` | CHR-067 (narrowed) | broad |
| 10c | `cb-mm-stealth-perception-2` | CHR-067 (narrowed) | broad |
| 11 | `regression-midpoint` | | regression |
| 12 | `cb-stand-first-aid` | CMB-223, -224, -291 | narrow |
| 13 | `cb-run` | CMB-202, AI-044 (narrowed) | narrow |
| 14 | `cb-tumble` | CMB-027, -204, -306 (narrowed) | broad |
| 15 | `cb-delay` | CMB-029 (Delay part) | narrow |
| 16 | `cb-ready-core` | CMB-029 (Ready part), CMB-273, SPL-047 | narrow |
| 17 | `cb-ready-ui-ai` | CMB-029 (narrowed), AI-104 (narrowed), SPL-047 | broad |
| 18 | `cb-move-attack-move` | CMB-023 | narrow |
| 19 | `cb-feat-actions` | CMB-022 | narrow |
| 20 | `cb-grapple-entry` | CMB-260, -294, -121 | narrow |
| 21 | `cb-grapple-attacks` | CMB-145, -189, -297, -295, -033 (narrowed) | narrow |
| 22 | `cb-start-full-round` | CMB-278 (narrowed) | narrow |
| 22b | `cb-encounter-awareness` | CMB-028 (awareness part) | broad |
| 22c | `cb-surprise-round` | CMB-028 | broad |
| 23 | `regression-final` | | regression |

### Stage 1: the numbers

#### 1. Condition terms (`cb-condition-terms`)

IDs: CMB-066, CMB-067, CMB-068, CMB-082, CMB-065, CMB-233, CMB-249. Behaviour, *broad*.

1. Fatigued and exhausted keep only their Strength and Dexterity penalties; the rows' extra attack, AC, skill and ability check terms go (CMB-066, DMG p.301).
2. Blinded: -2 AC, Dexterity denied and a 50% miss chance on its own attacks; it still threatens and makes attacks of opportunity; no +2 for its attackers (CMB-067, DMG p.300-301).
3. Invisible: no AC bonus (`GetInvisibilityArmorClassBonusAgainst`). Its attacker bonus and its miss chance stay (CMB-068).
4. One "can threaten" predicate, shared by `ThreatSystem` and flanking (`CombatUtils.CanThreatenTargetFromPosition`), honouring the `PreventsThreatening` rows and batch 16's 3D reach (CMB-082).
5. No automatic critical on a paralyzed target (CMB-065).
6. A helpless defender's Dexterity counts as 0: a -5 modifier to AC and to its Reflex save. A paralyzed creature's Strength also counts as 0 for its opposed checks (CMB-233; PHB p.151 note 4, p.153; DMG p.301).
7. Attackers get +4 on melee attacks against a helpless defender, maneuver touch attacks included (CMB-249; the spell touch half is step 7).
8. Coup de grace: allowed with a bow or crossbow when adjacent, and by a prone attacker (CMB-249, `GameManager.CanUseCoupDeGraceAttackOption`; DMG p.301, PHB p.153).

Tests: the condition suites and `ConditionRules` rows updated to the book values. New scenarios: `rules/cb-blinded-still-threatens`, `rules/cb-paralyzed-no-auto-crit`, `rules/cb-helpless-dex-zero`, `rules/cb-fatigued-single-penalty`, `rules/cb-coup-de-grace-adjacent-bow`.

*Built 2026-12-19.* As built, with these differences from the text above:
- **Item 2, attacks of opportunity.** A blinded creature still threatens (it flanks and its squares provoke), but it makes **no** attack of opportunity: every opponent has total concealment from it (DMG p.300), and no attack of opportunity can be made against an opponent with total concealment (PHB p.152). This is explicit RAW, so the row keeps `PreventsAoO` and drops only `PreventsThreatening` and the -2 attack.
- **Members.** Deleted: `CharacterController.GetInvisibilityArmorClassBonusAgainst` (CMB-068) and the local terms `blindedTargetAttackBonus` and `autoCritOnParalyzed`. New: `ThreatSystem.CanThreatenAnything` and `ConditionsPreventThreatening` (the one predicate, which `CombatUtils.CanThreatenTargetFromPosition` now calls), `CharacterController.HelplessMeleeAttackBonusAgainst` and `IsCoupDeGraceRangedWeapon`, `CharacterStats.HasHelplessLikeCondition` and `StrengthTreatedAsZeroByParalysis`, `GameManager.CanDeliverCoupDeGraceWithWeapon` (`StandardManeuvers.cs`) and `SpendCoupDeGraceShot` (`GameManager.ManeuverCore.cs`). No member was renamed. The test `CoreConditionRulesTests.TestParalyzedAutoAppliesHelplessAndAdjacentAutoCrit` became `TestParalyzedAppliesHelplessWithoutAutoCrit`.
- **Paralyzed Strength** is applied in `CharacterStats.STRMod`, not in `EffectiveStrengthScore`, so carrying capacity keeps the real score (delegated RAW reading 2026-12-19, RULES_COVERAGE 4.1).
- **Item 8, a prone attacker** may deliver a coup de grace with a melee weapon or a crossbow, not with a bow: a prone attacker cannot use a ranged weapon other than a crossbow (PHB p.311, DMG p.301 Prone), checked in `CanDeliverCoupDeGraceWithWeapon` for the button, the AI and the maneuver core alike (delegated RAW reading 2026-12-19, qualified after review).
- **Combat Reflexes cap.** The helpless Dexterity 0 is not read by the Combat Reflexes cap, which is cached at the turn start (`CharacterStats.DEXModIgnoringHelpless`, new; `FeatManager.GetMaxAoOPerRound`), so a creature that wakes before its next turn keeps 1 + Dexterity attacks of opportunity (PHB p.92).
- **CMB-249** is narrowed, not closed: the melee touch spell attack's +4 is step 7's.
- Each scenario has a `-ui` pair (`Catalog/CombatBasicsScenarios.cs`).

#### 2. Weapon terms (`cb-weapon-terms`)

IDs: CMB-088, CMB-272, CMB-298, CMB-105, CMB-275, CHR-127. Behaviour, *broad*.

1. Power Attack adds no damage with a light weapon, unarmed strikes and natural weapons excepted (PHB p.98). Its damage is doubled with two hands (R6).
2. The number taken is capped at the base attack bonus, so 0 at base attack bonus +0: `SetPowerAttack` and the `CombatUI` slider both use `Max(1, BAB)` today (CHR-127).
3. A one-handed weapon in two hands adds 1-1/2 times Strength (R6, CMB-272).
4. The range penalty is -2 per full range increment to the target (CMB-298), through one rule in `RangeCalculator`. Animate Rope's copy in `SpellCaster.SpellTouchAttack` and the range-zone highlights read it too. `RangeCalculatorTests` pins the wrong values and is corrected.
5. Melee or thrown comes from `AttackIntent.Mode`, not the weapon's range increment (CMB-105).
6. No nonlethal damage at -4 with a ranged weapon (CMB-275, PHB p.146).

Tests: attack and damage suites; the AI damage estimate reads the same terms. New scenarios: `rules/cb-range-exact-increment`, `rules/cb-dagger-melee-not-ranged`, `rules/cb-power-attack-light-weapon`, `rules/cb-longsword-two-hands`.

*Built 2026-12-19.* As built, with these differences from the text above:
- **Rapier.** A rapier held with the off hand empty gets no 1-1/2 times Strength and no doubled Power Attack: "You can't wield a rapier in two hands" (PHB p.120) is read as barring the grip itself (delegated RAW reading 2026-12-19, RULES_COVERAGE 4.1; the other reading, that only the Strength multiplier is barred, is the owner's to choose). `CharacterController.HoldsOneHandedWeaponInTwoHands` excludes it (`IsRapier`, by id or name, as `FeatManager`'s Weapon Finesse check reads it).
- **R6 as built.** "Two hands" means a one-handed melee weapon (not light, not two-handed, not a rapier) in one hand slot with the other hand slot empty, outside a two-weapon turn: a main-hand step of a two-weapon attack (and its Cleave attack) is one-handed even when the off-hand weapon is a spiked gauntlet in the Hands slot (PHB p.160; CMB-312, found and fixed in this step after its review: `ResolveAttackSequenceStep(twoWeaponSequence)`, passed by `GameManager.RunAttackSequence` for a two-weapon request, sets `_resolvingTwoWeaponAttack`; `CombatResult.IsTwoWeaponMainHandAttack` carries it to the Cleave attack; `HoldsOneHandedWeaponInTwoHands(weapon, twoWeaponTurn)` and `AttackValue.AverageWeaponDamage(.., twoWeaponTurn)` for queries, which the AI's two-weapon stopgap `AIProfile.DefaultShouldUseTwoWeaponFighting` reads). A thrown or ranged use adds Strength x1 (PHB p.113, "for melee attacks"), a thrown spear included (`WeaponStrengthDamageShare`: a ranged use of a `StrengthOneAndHalf` weapon adds `STRMod`).
- **Item 6.** A thrown melee weapon is a ranged attack and deals lethal damage with no -4 (delegated RAW reading 2026-12-19, RULES_COVERAGE 4.1). The PC damage-mode toggle reads "Damage: Lethal (ranged)" and is locked while a projectile weapon is in the main hand (`CombatUI.UpdateDamageModeToggle`); a throw with a nonlethal choice logs a note ("Ranged attack: lethal damage only", `CharacterController.NoteRangedLethalOnly`).
- **Item 5.** `PerformSingleAttackWithCritCore` reads the attack's mode from `WeaponDamageBreakdown.IsRangedAttack`, which every caller builds from `IsRangedWeaponAttack(weapon, rangeInfo)` (the range info follows `AttackIntent.Mode`); the Strength label of a melee swing with a throwable weapon reads "STR", not "thrown, STR". The damage packet's Ranged reduction tag follows the attack too (`BuildWeaponHitPacket` passes its `isRangedAttack`; `ItemData.GetBypassTags` no longer adds Ranged for a weapon with a range increment).
- **Members.** Deleted: `CharacterController.WithoutLightWeaponPowerAttackDamage` (the grapple attacks' light-weapon filter; the shared rule now drops that damage). New: `RangeCalculator.GetFullIncrements` and `TryGetRangePenalty`, `AttackCalculator.MaxPowerAttack` and `PowerAttackDamageBonus`, `CharacterController.HoldsOneHandedWeaponInTwoHands`, `WieldsInTwoHands`, `WeaponStrengthDamageShare`, `IsRapier`, `NoteRangedLethalOnly` and the field `_resolvingTwoWeaponAttack`, `CombatResult.IsTwoWeaponMainHandAttack`, the optional parameters `ResolveAttackSequenceStep(.., twoWeaponSequence)` and `AttackValue.AverageWeaponDamage(.., twoWeaponTurn)`, and the overload `ResolveDamageModeAttackProfileCore(weapon, unarmedStrike, isRangedAttack)` (the one-parameter `ResolveDamageModeAttackProfile` stays, `UnarmedDamageModeTests` reflects on it). `AttackCalculator.CalculatePowerAttack` takes an optional weapon, which `CalculateAllFeatModifiers` passes on. No member was renamed. `RangeCalculator.GetRangeIncrement` keeps its name and now returns the 1-based band (full increments + 1).
- **The AI estimate.** `AttackValue.AverageWeaponDamage` reads `WeaponStrengthDamageShare`; `AttackValue.MainHitDice` still leaves out every two-handed Strength share (AI-094, extended). The AI never takes Power Attack (AI-026).
- **Stale scenarios updated** to the new rule: `rules/weapon-damage-modifier` and `rules/critical-damage` (StripOffHand fighters now wield their longswords in two hands) and `rules/cleave-disabled-target-no-trigger` (goblin a's hit points 6 for 5). Each new scenario has a `-ui` pair; the review added `rules/cb-gauntlet-two-weapon-one-hand` and its `-ui` pair (CMB-312).

#### 3. Prone shooters (`cb-prone-ranged`)

IDs: CMB-196. Behaviour, narrow.

1. `CanAttackWithWeapon` refuses a ranged or thrown attack while prone unless the weapon is a crossbow or shuriken (R1). This is one rule for both sides; the sequence's re-check after a ranged attack of opportunity stops a shooter tripped by it.
2. A prone AI shooter stands up (a move action that provokes) or switches to melee. `AIService.PlannedActionWorksProne` and `ProneBarsMainWeapon` read the same rule.

New scenarios: `rules/cb-prone-archer-refused`, `rules/cb-prone-crossbow-allowed`, `rules/cb-prone-archer-stands-ai`.

*Built 2026-12-19.* As built, with these differences from the text above:
- **Item 1, the rule.** `CharacterController.CanAttackWithWeapon(weapon, out reason, rangedAttack)` refuses, before the reload check, a ranged weapon (`WeaponCat` Ranged) or any weapon used for a ranged attack (the new optional `rangedAttack`, set by the shot and throw callers: `GameManager.CanShootWithWeapon`, the executor's re-check after its RangedAoO stage, the thrown and off-hand thrown paths, `Attack` and `FullAttack` from `IsRangedWeaponAttack`) while the attacker is prone, unless it is a crossbow (`ItemData.IsCrossbowWeapon`) or a shuriken (R1; the database has no shuriken, so it is matched by an id or name containing "shuriken"). A dagger swung in melee is allowed; thrown, it is refused. `GameManager.CanThrowWeapon` and `CanUseOffHandThrownAttackOption` read the same test, so the PC's thrown buttons are off; the Attack and Fighting Defensively labels say "Prone: crossbow or shuriken only" and the thrown label "Prone: no throw" (`ActionButtonPanel`).
- **The coup de grace.** `CanDeliverCoupDeGraceWithWeapon`'s own prone-bow block (step 1, item 8) is deleted: the equipped-weapon check it runs first (`CanAttackWithEquippedWeapon`) now refuses the bow, with the R1 reason.
- **The AI.** The AI attack guard refuses a prone ranged attack with the Condition bar (`AiAttackGuard.CheckProne`, called by `Check` between the target and weapon checks, and by the NPC attack prelude in `GameManager.NPCTurns.cs` before anything is spent: "makes no attack: ..."). It is kept out of `AiAttackGuard.CheckWeapon`, which `AiWeaponFallback.HoldsUsableWeapon` and `AIProfile.HasUsableRangedWeapon` also read: a prone archer must stand up, not drop its bow and draw. Item 2's stand-up already held for a Ranged Role with a bow (batch 14 step 13): `PlannedActionWorksProne` now admits a crossbow or shuriken through `CharacterController.IsRangedWeaponUsableProne`, and `ConfusedBehaviorController.ProneBarsMainWeapon` reads the same member. Switching to melee is not added: a prone shooter whose plan does not work prone stands up at its turn start, then shoots (`rules/cb-prone-archer-stands-ai`).
- **Members.** New: `CharacterController.IsRangedWeaponUsableProne` (static), `ProneBarsRangedAttack`, `ProneRangedRefusal` (static), the optional parameter `CanAttackWithWeapon(.., rangedAttack)`, `AiAttackGuard.CheckProne`, the `ActionButtonContext` fields `ProneBarsRangedWeapon` and `ProneBarsThrow`, and the test `AttackSequenceStepTests.TestProneShooterRule`. No member was deleted or renamed.
- **Scenarios.** Each new scenario but the AI one has a `-ui` pair; the step adds `rules/cb-prone-archer-tripped-by-aoo` and its `-ui` pair (a wolf's attack of opportunity trips the archer, and the re-check refuses the shot; MM p.283).
- **Review (2026-12-19).** Two more paths read the rule. The Wall of Ice weapon attack (`ActionIds.AttackWall`, shared by the PC Break Wall button and the AI): `GameManager.GetWallShotRefusal` passes `rangedAttack`, so a prone creature cannot throw a dagger at a wall square, and `ActionCore_AttackWall` re-checks after its ranged attack of opportunity as the executor's stage 7 does (grappled, or the weapon now unusable: the shot is lost, the standard action stays spent, no damage, no ammunition). The confused turn's "attack the caster" branch (`ConfusedBehaviorController`): a prone shooter whose guard refusal is the prone Condition bar stands up first (D5, as the nearest-creature branch), then attacks the caster with the standard action left, instead of losing the turn (`rules/cb-prone-confused-archer-caster` and its `-ui` pair).

#### 4. Feats with a parameter (`cb-feat-parameters`)

IDs: CHR-008, CMB-010. Behaviour, *broad*: NPC feats in the `Name (param)` form start working.

1. Feats as instances with a parameter and a count, beside the name set so `HasFeat(name)` keeps working. Parse `Name (param)` in NPC entries (`GameManager.NPCSetup.cs`). A bare "Weapon Focus" in an NPC entry gets the weapon its MM or DMG entry names.
2. Weapon Focus, Weapon Specialization, their Greater versions and Improved Critical each name one weapon per instance, natural weapons included (the wolf's Weapon Focus (bite) gives the MM's +3). Build on `CharacterStats.WeaponFocusWeapons`, which already holds several weapons. The PC picks the weapon at creation and level-up.
3. Improved Critical doubles that weapon's base threat range and does not stack with Keen (CMB-010, PHB p.95).
4. Toughness and Extra Turning stack (CHR-008).
5. Correct the stale Combat Expertise row in RULES_COVERAGE 2.1.

Tests: the feat suites, a parser test for every `Name (param)` string in the NPC data, the creation and level-up feat picker. New scenarios: `rules/cb-weapon-focus-other-weapon`, `rules/cb-improved-critical-keen-no-stack`, `rules/cb-wolf-weapon-focus-bite`.

*Built 2026-12-19.* As built, with these differences from the text above:
- **Item 1, the instances.** `FeatInstance` (name, parameter, count) and `FeatNameParser` (`TryParse`, `Canonical`, `Format`) are new in `Character/Feats/FeatInstance.cs`. `CharacterStats.FeatInstances` sits beside `Feats`; `CharacterStats.AddFeat(feat, parameter)` parses "Name (param)", keeps the bare name in `Feats` (so `HasFeat` and every test reading `Feats` are unchanged), adds a Weapon Focus weapon to `WeaponFocusWeapons`, and counts a second taking only for a feat that may be taken again and names no choice. `AddFeats` and `InitFeats` go through it. A whole defined name ("Rapid Reload (Light Crossbow)") is not split; the MM's 3.0 "Expertise" reads as Combat Expertise (delegated RAW reading (4), RULES_COVERAGE 4.1). Every feat source uses `AddFeat`: NPC entries (`GameManager.NPCSetup.cs`), creation, level-up (`CharacterCreationManager.ApplySelectedFeats`, which also fixes CHR-006), the War domain's Weapon Focus (`GameManager.GrantWarDomainFeats`, now an instance naming the favored weapon) and `RulesScenarios.Fighter`. The data: every bare weapon feat now names its weapon (the bugbear's morningstar, MM p.29; the hobgoblin captain's and sergeant's longsword; the Huge viper's, the dire wolf's and the wolf's bite, MM p.280, p.65, p.283; the werewolf lord's bastard sword and bite, MM p.176; the dragons' fourteen Weapon Focus entries the bite, delegated reading (3)), and those entries' `WeaponFocusChoice` is gone.
- **Item 2, one weapon each.** `FeatManager.GetWeaponChoices(stats, feat)` lists the weapons a feat names (a bare Weapon Specialization, Greater Weapon Focus or Greater Weapon Specialization takes the Weapon Focus weapons; a bare Weapon Focus or Improved Critical names none: delegated reading (2)); `HasWeaponFeatFor` and `WeaponNamesMatch` (delegated reading (1)) decide a match; `GetWeaponFocusBonus` and `GetWeaponSpecializationBonus` count each feat only with its own weapon. Natural weapons: `AttackCalculator.ApplyWeaponChoiceFeats` reads a natural attack's name when no weapon is held; `BuildAttackBonus` takes an optional `naturalAttack` (the single attack passes its primary natural attack, computed before the bonus now), the full attack's natural sequence sets each attack's terms with `CharacterController.WithNaturalAttackWeaponFeats`, and the preview `CharacterStats.GetNaturalAttackBonus` adds Weapon Focus. The rake keeps no Weapon Focus or Specialization (delegated reading of 2026-10-28). The picker: `FeatManager.GetWeaponChoiceOptions(stats, feat, sessionChoices)` gives each feat its own list (proficient weapons, the unarmed strike and natural attacks for Weapon Focus and Improved Critical; the Weapon Focus weapons for Weapon Specialization and Greater Weapon Focus; Greater Weapon Focus and Weapon Specialization together for Greater Weapon Specialization), and `FeatSelectionUI` confirms "Weapon Focus (Longsword)" strings (`FormatSelectedFeats`); creation no longer copies every picked weapon into the Weapon Focus list. The character sheet and `FeatManager.GetFeatSummary` list each feat's weapons and counts.
- **Item 3, Improved Critical.** `FeatManager.GetAdjustedCritThreatMin(stats, threatMin, weaponName, unexpandedThreatMin)` (the two-argument form is gone, as is its `AttackCalculator` wrapper's) doubles only the named weapon's range and takes the wider of the doubled base range and the keen or Keen Edge one (delegated reading (5)); `CharacterController.ResolveWeaponCritProfile` gains an overload with the weapon's own range before keen (`FeatManager.HalveThreatRange` of a keen item's `CritThreatMin`) and before Keen Edge. SPL-186 (Keen Edge on a keen weapon) stays open.
- **Item 4, stacking.** Toughness (3 hp per taking, `GetTotalHPBonus` and `HitPointBonusForFeats`) and Extra Turning (+4 per taking; `CanTakeMultiple` set) read `CharacterStats.GetFeatCount`; the picker lets both be selected again (`FeatSelectionUI.IsStackingFeat`). Skill Focus and Spell Focus also read their instances' skills and schools (an NPC's "Spell Focus (Evocation)"); since the review the PC picker names them too (below).
- **Item 5, Combat Expertise.** The summary's claim above that Combat Expertise is live is wrong: its attack penalty and the total defense bar read `CharacterStats.CombatExpertiseValue`, which nothing sets, and no AC bonus exists (re-checked 2026-12-19). RULES_COVERAGE 2.1's Ch.5 row keeps it inert, now with the reason, and no longer lists Spell Focus and Skill Focus as wholly inert.
- **Members.** New: `FeatInstance`, `FeatNameParser`, `CharacterStats.FeatInstances`, `AddFeat`, `FindFeatInstance`, `GetFeatCount`, `GetFeatParameters`; `FeatManager.WeaponChoiceFeats`, `WeaponChoiceName`, `DependsOnWeaponFocusWeapon`, `GetWeaponChoices`, `HasWeaponFeatFor`, `WeaponNamesMatch`, `GetWeaponChoiceOptions`, `DoubleThreatRange`, `HalveThreatRange`, `ToughnessHitPoints`; `AttackCalculator.ApplyWeaponChoiceFeats` and the optional `naturalAttack` and `unexpandedThreatMin` parameters of `CalculateAllFeatModifiers`; `CharacterController.WithNaturalAttackWeaponFeats`, the `BuildAttackBonus(.., naturalAttack)` parameter and the four-out `ResolveWeaponCritProfile`; `FeatSelectionUI.IsStackingFeat` and `FormatSelectedFeats`. Changed signature: `FeatManager.GetAdjustedCritThreatMin` and `AttackCalculator.GetAdjustedCritThreatMin` now take the weapon's name. No member was deleted; `FeatSelectionUI.GetAllSelectedWeapons` has no caller left.
- **Tests.** `NpcFeatDataTests` parses every feat string of `NPCDatabase.AllNPCs` and the DMG templates (`TestFeatParameterStringsParse`) and checks that each weapon feat names one of the creature's attacks (`TestWeaponFeatsNameAnAttack`); `Phase1CombatFeatTests` adds the weapon feats, the wolf's bite, Improved Critical with keen, stacking and the picker's options; `AttackCalculatorTests`' weapon feats name the unarmed strike (TST-030's five known failures gone); `NpcProficiencyTests` now requires the MM's feat term.
- **Review (2026-12-19).** The five-headed hydra's "Weapon Focus (bite)" is gone (MM p.156: it starts at six heads), so its bites stay +6 now that the feat counts (CRE-186 narrowed; `NpcFeatDataTests.TestHydraBitesMatchTheMM` pins the five- and seven-headed bites). PC parity for the other choice feats: the picker names a school for Spell Focus and Greater Spell Focus (Greater only in a school with Spell Focus, PHB p.94; no universal, PHB p.172) and a skill for Skill Focus, through the same overlay (`FeatManager.RequiresFeatChoice`, `GetFeatChoiceOptions`, `IsSchoolChoiceFeat`), so a PC's "Spell Focus (Evocation)" feeds the same `AddFeat` and rules as an NPC's. The picker's confirm re-checks each choice taking against its own prerequisite (`FeatSelectionUI.FindChoiceWithUnmetPrerequisite`: a Weapon Specialization (Greataxe) whose Weapon Focus (Greataxe) was removed is blocked), and a row reading "Add +" gets a "-" button that removes one taking (`OnRemoveOneClicked`). A natural coup de grace and a natural Wall of Ice attack add Weapon Specialization with that natural weapon (`CharacterController.NaturalDamageOnlyFeatModifiers`), and the AI's estimates for a natural fighter add its Weapon Focus (`AiManeuverChooser.StepAttack`'s natural branch, `AIService.EstimatedMeleeModifier`'s no-weapon branch). New scenario pair `rules/cb-natural-full-attack-weapon-focus` (-ui): a black bear with a stand-in Weapon Focus (claw) full-attacks at +7, +7, +1, the full attack's natural sequence (`WithNaturalAttackWeaponFeats`). New tests `Phase1CombatFeatTests.TestFeatPickerSchoolAndSkillOptions` and the orphan check in `TestFeatPickerWeaponOptions`.

#### 5. Proficiency feats (`cb-proficiency-feats`)

IDs: CHR-022 (Leadership and Improved Counterspell stay open). Behaviour, narrow.

1. Add Simple, Martial and Exotic Weapon Proficiency (with a weapon parameter for Martial and Exotic, from step 4) and Armor (light, medium, heavy), Shield and Tower Shield Proficiency (PHB p.89-102).
2. The `CharacterStats` proficiency checks also read the feats, for PCs and NPCs.

New scenario: `rules/cb-exotic-proficiency-bastard-sword`.

*Built 2026-12-19.* As built, with these differences from the text above:
- **The scenario.** The game has no bastard sword (nor dwarven waraxe or repeating crossbow; ITM-125, CRE-052), so the scenario is `rules/cb-exotic-proficiency-spiked-chain` and its `-ui` pair: a fighter 4's spiked chain attack is +3 without Exotic Weapon Proficiency (spiked chain) and +7 with it. The bastard sword's two-handed martial use (PHB p.113) stays with the weapon in ITM-125. Exotic Weapon Proficiency's Str 13 for a bastard sword or dwarven waraxe is checked against the weapon named in the picker (`FeatManager.NeedsStrength13ForExoticProficiency`).
- **Names.** The feats carry the PHB's names, "Armor Proficiency (light)" and so on, as `FeatDefinitions` constants (`ArmorProficiencyLight`, `ArmorProficiencyMedium`, `ArmorProficiencyHeavy`, `ShieldProficiency`, `TowerShieldProficiency`, `SimpleWeaponProficiency`, `MartialWeaponProficiency`, `ExoticWeaponProficiency`); `FeatNameParser` keeps a whole defined name whole, so "Armor Proficiency (light)" is not split.
- **Prerequisites** use `PrerequisiteType.Proficiency` ("light armor", "medium armor", "Shield"), not `Feat`, so a class that "automatically has" the proficiency meets them (`CharacterStats.IsProficientWithWeaponByName` gained the armor keys). Exotic Weapon Proficiency needs base attack bonus +1 and is a fighter bonus feat.
- **The checks.** `HasSimpleWeaponProficiency`, `HasLightArmorProficiency`, `HasMediumArmorProficiency`, `HasHeavyArmorProficiency`, `HasShieldProficiency` and `HasTowerShieldProficiency` also read their feat; `HasMartialWeaponProficiency` stays "all martial weapons" (class or type), and `IsProficientWithWeapon` reads Martial and Exotic Weapon Proficiency per weapon (`CharacterStats.HasWeaponProficiencyFeatFor`, matching by `FeatManager.WeaponNamesMatch`; a familiarity weapon counts as martial, PHB p.15).
- **The picker.** Martial and Exotic Weapon Proficiency ask for a weapon (`Benefit.RequiresWeaponChoice`; `FeatManager.ProficiencyChoiceFeats`, `GetProficiencyChoiceOptions`: a weapon of that kind not yet held); Weapon Focus and Improved Critical may name a weapon whose proficiency feat was picked in the same session (`SessionNamesProficiency`, PHB p.87). A proficiency the creature already has is shown as "Has" and left out of `FeatDefinitions.GetAvailableFeats` (`FeatManager.AlreadyHasProficiencyOf`, Martial Weapon Proficiency included for a creature with every martial weapon; delegated RAW reading 2026-12-19, RULES_COVERAGE 4.1), and `GetAvailableFeats` also leaves out a feat with no weapon, skill or school left to name. The review added the shield bash (PHB Table 7-5): Martial Weapon Proficiency may name a shield by its kind (`FeatManager.ShieldBashWeaponName`: "Light Shield", wood or steel alike), offered by the picker and read by `HasWeaponProficiencyFeatFor`; and `FeatNameParser.TryParse` takes the trailing parenthesised group by matching parentheses, so "Martial Weapon Proficiency (Shield, Heavy Steel (Spiked))" keeps its item name whole.
- **Members.** New: `FeatDefinitions.DefineProficiencyFeats` and the eight name constants, `CharacterStats.HasWeaponProficiencyFeatFor`, `FeatManager.ProficiencyChoiceFeats`, `SessionNamesProficiency` (private), `GetProficiencyChoiceOptions`, `ShieldBashWeaponName`, `NeedsStrength13ForExoticProficiency`, `AlreadyHasProficiencyOf`, `FeatNameParser.MatchingOpenParen` (private). No member was renamed or deleted. Tests: `ProficiencyAndAcpTests` (four new tests), `NpcProficiencyTests.TestNpcProficiencyFeats`; "Exotic Weapon Proficiency" left `NpcFeatDataTests.IsKnownUndefinedFeat`.
- **Hashes.** No existing job moved: no creature in the data holds a proficiency feat naming an existing item, and no PC fixture takes one.

#### 6. Natural attacks beside weapons (`cb-natural-attacks`)

IDs: CMB-077, CMB-140 (the review also fixed CMB-195 and filed CMB-313, UI-062 and AI-109). Behaviour, *broad*.

1. A creature with a manufactured weapon adds its natural attacks to a full attack as secondary attacks at -5 (-2 with Multiattack), each from a body part the weapon does not use (MM p.312). The gate today is `ShouldUseInnateNaturalAttackProfile`.
2. Each natural attack deals its own damage types against damage reduction (`NaturalAttackDefinition.GetPhysicalDamageTypes`).

New scenarios: `rules/cb-gore-with-greataxe`, `rules/cb-claw-vs-zombie-dr`.

*Built 2026-12-19.* As built, with these differences from the text above:
- **Where it runs.** The added attacks are a new step kind, `AttackStepKind.NaturalBesideWeapon`, in the one sequence (`GameManager.RunAttackSequence`): after the main weapon's iteratives (and any off-hand steps), `GameManager.UsesNaturalAttackBesideWeaponNext` turns the next main-hand step into a natural step for the AI and the PC Full Attack button alike; `AttackPool.RegisterAttack` counts it without moving either cursor; `CharacterController.CanCommitAttack` needs a main-hand step already made (the weapon's attacks first: delegated RAW reading (2) of 2026-12-19; MM p.311 only makes the weapon primary) and a natural attack left. `ShouldUseInnateNaturalAttackProfile` is unchanged: it still picks the natural sequence for a creature with no weapon.
- **Which natural attacks.** `CharacterController.GetNaturalAttackIndicesBesideWeapon`: every natural attack but a listed unarmed strike, none during a flurry or with no melee manufactured weapon; a claw or slam (`NaturalAttackDefinition.UsesWeaponHand`, by name through `DefaultUsesHand`, or the new `UsesHand` override) only while a hand is free (`FreeHandsBesideWeapon`: none with a two-handed weapon; a shield or held item takes one). A creature with such a claw or slam holds a one-handed weapon in one hand, not with step 2's R6 grip (`CharacterController.HasHandNaturalAttack`, read by `HoldsOneHandedWeaponInTwoHands`, so no 1-1/2 times Strength and no doubled Power Attack): the troglodyte's club +1, claw -1 and bite -1 (MM p.246; the step's review, 2026-12-19, replaced the first build's reading that the R6 grip leaves no hand). The harpy's and the xill's claws are flagged `UsesHand = false` (talons; a second pair of arms). Each joins as `AsSecondaryBesideWeapon` (secondary, half Strength), resolved by `ResolveNaturalAttackBesideWeaponStep` with its own natural reach (`IsTargetInUnarmedReach`, `AttackLegality.IsInReachOrRange`).
- **Only the full attack.** A single attack with the weapon adds no natural attack, a ranged full attack none, and a natural step beside a weapon cannot be replaced by a maneuver (delegated RAW readings 2026-12-19, RULES_COVERAGE 4.1). A weapon holder cannot use a natural attack alone as the attack action, when no weapon step reaches (the average salamander's longspear against an adjacent foe), or for a natural-only full attack (the bearded devil's glaive or claws): RAW options the game does not offer yet, filed as CMB-313 by the review.
- **Cleave (CMB-195, fixed by the review).** A Cleave attack after a natural attack beside the weapon dropped a foe repeats that natural attack at the same secondary bonus, spending no step (`GameManager.RunPostAttackCleave` passes `CharacterController.NaturalAttackBesideWeaponIndexOf` to `ResolveCleaveAttack`, which resolves it through `ResolveNaturalAttackBesideWeaponStep` without marking it used); PCs and NPCs alike.
- **Improved Trip.** The free attack after a trip takes, when the held weapon cannot attack the tripped foe, a natural attack the weapon leaves free before the unarmed strike (`ImprovedTripAttackSource.NaturalBesideWeapon`, `NaturalAttackBesideWeaponForImprovedTrip`; it does not use up the natural attack).
- **Damage types (CMB-140).** `BuildWeaponDamageBonus` puts the natural attack's types on the new `WeaponDamageBreakdown.NaturalDamageTypes`; `BuildWeaponHitPacket` and the coup de grace packet read them through the new `CharacterController.WeaponHitDamageTypes` (the physical types, else bludgeoning), so every natural hit (the full attack's sequence, attacks of opportunity, Cleave, the natural buttons) meets damage reduction and immunity with its own types. The AI's `TargetNumbers.HitAfterMitigation` takes the natural attack, so its estimate uses the same packet.
- **The AI.** `AttackValue.ExpectedRoundDamage` adds `ExpectedNaturalAttacksBesideWeapon` to a melee weapon's round (none against a subject the weapon reaches but the natural reach does not: a reach weapon's foe at 10 ft.), and the per-step decider (`ChooseNextAttackStepForAI`) probes the natural step with its natural reach. The full attack's step count (the PC summary, the turn indicator, `HasMoreAttacksAvailable`) includes the natural steps.
- **Members.** New: `AttackStepKind.NaturalBesideWeapon`, `NaturalAttackDefinition.UsesHand`, `UsesWeaponHand`, `DefaultUsesHand`, `AsSecondaryBesideWeapon`, `WeaponDamageBreakdown.NaturalDamageTypes`, `CharacterController.GetNaturalAttackIndicesBesideWeapon`, `FreeHandsBesideWeapon` (private), `NextNaturalAttackBesideWeaponIndex`, `GetRemainingNaturalAttacksBesideWeapon`, `GetNaturalAttackBesideWeapon`, `ResolveNaturalAttackBesideWeaponStep`, `WeaponHitDamageTypes`, `NaturalOrUnarmedTypeTags` (private), `NaturalAttackBesideWeaponForImprovedTrip` (private), `ImprovedTripAttackSource.NaturalBesideWeapon`, `GameManager.UsesNaturalAttackBesideWeaponNext`, `AttackValue.ExpectedNaturalAttacksBesideWeapon`; from the review `CharacterController.HasHandNaturalAttack`, `NaturalAttackBesideWeaponIndexOf`, `TryGetNextNaturalAttackBesideWeaponBab`, `GameManager.GetValidNaturalBesideWeaponTargets`, `GetRetargetStepTargetInCell` and the field `_retargetStepTargets`. Changed signatures (optional parameters added): `BuildWeaponHitPacket` and `GetWeaponAttackBypassTags` (`naturalDamageTypes`), `TargetNumbers.HitAfterMitigation` (`natural`), `ResolveCleaveAttack` (`besideWeaponIndex`), `WaitForFullAttackRetargetSelection` (`stepTargets`). No member was renamed or deleted. Tests: `AttackSequenceStepTests.TestNaturalAttacksBesideWeapon`; `AttackValueTests` (the CMB-140 asserts now pin RAW, a gore beside a greataxe in `TestExpectedRoundDamage`); one `GrappleDamageRulesTests` assertion that pinned the old rule.
- **The scenarios.** The minotaur is handed a plain greataxe (its spawn may roll a masterwork one) and loses Power Attack (a test stand-in), so the modifiers are the MM's +9/+4/+4. The black bear's target is the human zombie (`zombie_shambler`, DR 5/slashing). The review added `rules/cb-club-claw-troglodyte` and its `-ui` pair (club +3 in one hand, claw +1 and bite +1 beside it, the troglodyte's Str raised to 14 as a stand-in) and `rules/cb-xill-swords-claws` (short swords, then claws and bite; a grab may end it); a salamander scenario waits for CMB-313.
- **The PC prompts.** When the next step is a natural one, the Full Attack retarget lists, highlights and accepts only foes in natural reach (`GameManager.GetValidNaturalBesideWeaponTargets`; `WaitForFullAttackRetargetSelection`'s step targets), as the AI's step chooser probes it; the attack prompt and the turn indicator show that step's own BAB, full BAB -5 or -2 (`CharacterController.TryGetNextNaturalAttackBesideWeaponBab`).
- **Limits left.** The 5-foot step squares offered during a full attack read the weapon's reach, not a natural step's (UI-062). The AI's Alter Self value ignores the form's natural attacks for a caster holding a weapon (AI-109). The xill's data bite (CRE-254) now also joins its short-sword full attack. The minotaur's data gore is secondary, so as its only attack (no greataxe) it takes -5 where the MM gives +9 (CRE-334, filed).
- **Hashes.** Every moved trace in the budget's globs, smoke and soak seeds 1-10 differs only in a natural hit's damage types (its log line, or the DR and immunity they meet), except two `spell-damage-mitigation` jobs moved by step 1 (docs/TESTING.md 3.2). After the review's fixes every rerun job kept its hash but `weapon-damage-modifier` seeds 1-5 (a wolf's bite naming its own damage types, CMB-140; first run since step 5) and smoke seeds 4-5 (step 1's helpless Dexterity 0).

#### 7. One touch attack roll (`cb-touch-terms`)

IDs: CMB-235, CMB-172, CMB-081. Behaviour, *broad*.

1. Every touch attack (spell touch and ray, the Death domain's touch, Produce Flame, trip, grapple, Lay on Hands) builds its roll from the shared attack terms. That is `BuildAttackBonus` without the weapon terms: typed bonuses, conditions, prone, the invisible attacker, the helpless +4 and the higher-ground +1 in melee (`VerticalGeometry.MeleeHigherGroundBonus`).
2. A melee touch gets the flanking +2 (CMB-081). A caster with a held charge counts as armed for flanking; step 8 settles who threatens.
3. Every touch attack rolls against one per-attacker touch AC, with the defender's situational terms (prone, grappled, Dexterity denied), and meets the concealment miss chance.
4. The pinned penalty is applied twice on weapon attacks today (CMB-234, not in this batch). Apply it once here and leave the weapon path's entry open.

Tests: `PaladinClassRulesTests` with bless; spell touch tests. New scenarios: `rules/cb-ray-while-shaken`, `rules/cb-trip-touch-with-bless`, `rules/cb-touch-spell-flanking`.

*Built 2026-12-19.* As built, with these differences from the text above:

- **One rule.** `Combat/Core/TouchAttackRules.cs` holds it: `TouchAttackRules.Attack` (the terms, `TouchAttackTerms`), `ArmorClass` (the per-attacker touch AC, `TouchArmorClassTerms`), `MissesByConcealment` and `ConcealmentNote`. The spell touch and ray (`SpellCaster.SpellTouchAttack`, `TouchAttackAC`), the monster's ranged touch (`AIService.RollRangedTouchAttack`), the trip and grapple touch attacks (`CharacterController.ResolveTrip`, `ResolveGrapple`, and through `GetManeuverMeleeTouchAttackModifier`, `GetManeuverTouchAttackModifierAgainst` and `GetManeuverTouchArmorClassAgainst` the AI's `TargetNumbers` and `ManeuverOdds`), the Death domain touch (`GameManager.DeathTouchAttackModifier`, `DeathTouchArmorClass`), Produce Flame and Lay on Hands on an undead all call it. CMB-249's last half (the +4 on a melee touch against a helpless target) closed with it.
- **Point 2.** The attacker counts as armed by its own touch at the moment of the touch attack, so it flanks with a partner that threatens (`CombatUtils.IsTouchAttackerFlanking`, the `armedByTouch` overload of `CanThreatenTargetFromPosition`; delegated RAW reading 2026-12-19, RULES_COVERAGE 4.1). Whether a caster holding a charge threatens as a partner, or for attacks of opportunity, is left to step 8.
- **The unseen attacker.** Every path ends invisibility before its touch is rolled, so the +2 and the defender's Dexterity loss are captured first (`UnseenAttacker.Capture`): the cast core keeps it on `CastContext.UnseenAttackerAtBreak` at its invisibility stage, `ExecuteSpecialAttack`, `ActivateDeathTouch` and `LayOnHandsRules.Resolve` capture it themselves. Harming an undead with Lay on Hands now ends the paladin's invisibility (an attack, PHB p.245).
- **Point 4.** `CharacterStats.TouchArmorClass` already carries the Pinned row's -4 once; `TouchAttackRules.ArmorClass` adds no `PinnedACPenalty`, and its own grappled and pinned Dexterity denials exempt the grapple opponent (PHB p.156). The weapon path's double count and the Pinned row's denial against the pinner stay CMB-234's (a known deviation, not a delegated reading).
- **Members.** New: `TouchAttackRules`, `TouchAttackTerms`, `TouchArmorClassTerms`, `UnseenAttacker`, `CombatUtils.IsTouchAttackerFlanking` and the `armedByTouch` overloads of `CanThreatenTargetFromPosition` and `IsAttackerFlankingFromPosition` (private), `CharacterController.DexBonusAppliedToArmorClass`, `AppendTouchTerm` (private), `SpellCaster.ShootingIntoMeleePenalty`, `SpellTouchAttackTerms.Shared`, `SpellResult.AttackTermsNote` and `TouchACTermsNote` (logged only when not empty), `CastContext.UnseenAttackerAtBreak`, `TargetNumbers.TouchNotConcealedChance`. Changed signatures: `SpellCaster.TouchAttackAC` (now the target and attacker controllers, `isRanged`, the protection benefits, and out `TouchArmorClassTerms`), `SpellTouchAttack` and `Cast` (optional `UnseenAttacker?`), `ResolveTrip` and `ResolveGrapple` (optional `UnseenAttacker?`), `GameManager.DeathTouchAttackModifier` and `DeathTouchArmorClass` (optional `UnseenAttacker?`). No member was renamed or deleted. The AI's maneuver odds and death touch value now multiply by the chance the touch is not lost to concealment.
- **Logs.** A trip, Death domain touch, Lay on Hands or Produce Flame line keeps its format and shows the new numbers; the grapple breakdown adds a line for each new term that is not 0, a spell's touch block names the situational terms ("attack modifier, incl. flanking with X +2", "Defender: Touch AC incl. prone -4") only when there are some, and a hit lost to concealment says so.
- **Tests.** `ShockingGraspMetalBonusTests.TestTouchAttackUsesSharedTerms` (bless, shaken, prone attacker, prone and helpless target, the note in the log) and `PaladinClassRulesTests.TestLayOnHandsTouchTerms` (bless, a prone and a helpless undead); `GrappleDamageRulesTests`' reflective `ResolveGrapple` call passes the new argument. The three scenarios, each with its `-ui` pair, are in `Catalog/CombatBasicsScenarios.cs`.
- **Review fixes (2026-12-19).** A declared Power Attack number comes off every melee touch (`TouchAttackTerms.PowerAttackPenalty`, PHB p.98; a grapple breakdown line when it applies). A nonspell touch (trip, grapple, the Death domain touch, Lay on Hands, a monster's ranged touch) rolls a blinking attacker's own 20% after concealment (`TouchAttackRules.MissesByAttackerBlink`, `NonspellTouchMissesAfterHit`, PHB p.206), and the AI's `TargetNumbers.TouchNotConcealedChance` multiplies it in; a spell's touch or ray keeps only the cast core's 20% activation roll (delegated RAW reading 2026-12-19, RULES_COVERAGE 4.1). The maneuver, Death domain and Lay on Hands touch AC now takes a protection ward's excess deflection against an attacker of the warded alignment (`TouchArmorClassTerms.ProtectionDeflection`, PHB p.266; before, only spell touches and the monster's ranged touch had it), so the AI's `TargetNumbers.TouchArmorClass` does too. `rules/cb-touch-spell-flanking` gives the wizard only a light crossbow (its kit's quarterstaff threatened, so the old scenario never reached the touch branch) and asserts that the weapon test fails; `FlankingReachRulesTests.TestTouchAttackerFlanks`, `ManeuverOddsTests.TestTripTouchUnseenAndMissChances`, `PaladinClassRulesTests.TestLayOnHandsUnseenPowerAttackAndWard` and the new pair `rules/cb-invisible-touch-spell(-ui)` pin the touch flank, the unseen capture of a cast, a trip and Lay on Hands, the concealment and Blink misses, Power Attack and the ward.
- **Limits left.** A feint's Dexterity denial does not reach a touch attack (CMB-314, filed); Weapon Focus chosen for ray or grapple adds nothing (CMB-315, filed in the review); uncanny dodge does not keep the Dexterity bonus against an unseen touch attacker (CMB-167, widened); True Strike on a touch attack stays SPL-312's; the weapon path's pinned -4 counted twice stays CMB-234's.
- **Hashes.** See docs/TESTING.md 3.2: the only moves on this step's change are the Death domain touch of an invisible cleric (+2 and the hero's Dexterity bonus lost, `rules/ai-cleric-death-touch-ends-invisibility`) and Death Knell's melee touch on a dying target (+4, `rules/cast-pair-death-knell`); every other moved trace is steps 1, 2, 4 and 6's committed changes, first run since them.

#### 8. Unarmed attacks and threat (`cb-unarmed-threat`)

IDs: CMB-135, CMB-268, CMB-279, CMB-194. Behaviour, *broad*.

1. One "armed" test for threat and attacks of opportunity, built on `IsArmedAgainstUnarmedAttacks`: a melee weapon, Improved Unarmed Strike, a natural weapon or a held touch charge (PHB p.139). It replaces `HasMeleeWeaponEquipped`, which is wrong both ways: an empty-handed creature threatens, and a monk or a natural-weapon creature holding a bow does not.
2. An unarmed attack provokes from an armed target unless the attacker is armed by that test. This includes an unarmed sunder and an unarmed trip; the grapple's own attacks keep PHB p.156.
3. Creatures holding a bow that now threaten make their attack of opportunity with the unarmed strike or natural weapon that threatens, never with the bow (CMB-194: `ThreatSystem.ResolveBestAoOWeapon` returns null, and `Attack` reads null as the main weapon).
4. Aid another asks the same test, so an aider holding only a bow no longer aids (CMB-268).

New scenarios: `rules/cb-unarmed-provokes`, `rules/cb-empty-hands-no-threat`, `rules/cb-monk-unarmed-no-aoo`, `rules/cb-natural-weapon-aoo-not-bow`.

*Built 2026-12-19.* As built, with these differences from the text above:

- **Point 1.** `CharacterController.IsArmedAgainstUnarmedAttacks` is the one armed test: a held melee weapon (`GetHeldMeleeWeapon`, new on `CharacterController` and `CharacterEquipment`: the main weapon, a melee weapon in either hand, a spiked gauntlet, a shield bash; a plain gauntlet is an unarmed strike, PHB p.118), Improved Unarmed Strike, a natural weapon or a held touch charge. `ThreatSystem.CanThreatenAnything` and `CanMakeAoO` read it, and so `GetThreatenedSquares`, flanking, the charge end and `CharacterController.ThreatensWith` (aid another, point 4). `HasMeleeWeaponEquipped` is not replaced everywhere: it stays the melee loadout test of the charge, trip, disarm and sunder gates (CMB-317, filed), and no longer decides threat.
- **Point 2.** `ThreatSystem.GetUnarmedAttackAoOProvoker` (the target, when `DoesUnarmedAttackProvoke` and the target threatens the attacker and can make the AoO) runs at a new `RunAttackSequence` stage, `UnarmedAoO`, after the ranged one, for every unarmed step that is not an AoO or a natural attack beside a weapon (`GameManager.ResolveUnarmedAttackAoO`, trigger `unarmed`; an attacker dropped, out of the fight or grabbed loses the attack), and for an unarmed Cleave attack (`RunPostAttackCleave`). The maneuvers take their weapon (`GetManeuverAoOProvokers` gains a `maneuverWeapon` overload, `ThreatSystem.IsUnarmedManeuver`; `ResolveManeuverInitiationAoOs` passes `ManeuverPayment.Weapon`): a trip provokes only as an unarmed attack (and not with Improved Trip, PHB p.158), and a sunder or disarm with no melee weapon provokes as an unarmed attack even with its Improved feat (the disarm is beyond the plan's text; delegated RAW reading 2026-12-19, RULES_COVERAGE 4.1). The Improved Trip attack keeps its own check (`ResolveImprovedTripUnarmedAoO`); the grapple's own attacks keep PHB p.156. A PC gets no confirmation before an unarmed attack that provokes, as for a ranged attack (Q4's default: every AoO automatic).
- **Point 3.** `ThreatSystem.ResolveBestAoOWeapon` is replaced by `ResolveAoOAttack(threatener, out weapon)` and the new `AoOAttackKind` (Weapon, Natural, UnarmedStrike, HeldCharge): a held melee weapon first, then with no weapon in hand the creature's usual unarmed or natural attack, then the primary natural attack, an unarmed strike with Improved Unarmed Strike, and last a held touch charge (a game choice under Q4; delegated RAW reading 2026-12-19; RAW a natural or unarmed hit by a charge holder also discharges the spell, PHB p.141-142, which no attack does yet, CMB-318). `AttackSequenceRequest.ForAoO` carries the kind (`AoOKind`), and `CharacterController.Attack` gains `naturalWeapon`, so a creature holding a bow makes its AoO with the claw or fist, never the bow. A creature armed only by a held charge delivers the charge as its AoO through the cast core (`GameManager.DeliverHeldChargeAsAoO`, `CanDeliverHeldChargeAsAoO`, `SpellCastRequest.DeliveryAsAoO`: no action spent, the cost trace `held-charge-delivery-aoo`; PHB p.141; delegated RAW reading 2026-12-19).
- **Point 4.** As planned, through `ThreatensWith`; an empty-handed aider without Improved Unarmed Strike or a natural weapon no longer aids either.
- **Members.** New: `CharacterController.GetHeldMeleeWeapon`, `CharacterEquipment.GetHeldMeleeWeapon` and `IsHeldMeleeWeapon` (private), `AoOAttackKind`, `ThreatSystem.ResolveAoOAttack`, `GetUnarmedAttackAoOProvoker`, `IsUnarmedManeuver`, `ThreatensFootprint` (private), the five-argument `GetManeuverAoOProvokers`, `AttackSequenceStage.UnarmedAoO`, `AttackSequenceRequest.AoOKind`, `GameManager.ResolveUnarmedAttackAoO`, `CanDeliverHeldChargeAsAoO`, `DeliverHeldChargeAsAoO`, `SpellCastRequest.DeliveryAsAoO`, `TestHelpers.Arm`. Changed signatures: `CharacterController.Attack` (optional `naturalWeapon`), `AttackSequenceRequest.ForAoO` (optional `AoOAttackKind`), `GameManager.ResolveManeuverInitiationAoOs` (optional `maneuverWeapon`). Deleted: `ThreatSystem.ResolveBestAoOWeapon` (private).
- **Tests.** Fixtures that leaned on an empty-handed creature threatening are armed with a longsword (`TestHelpers.Arm`) in `FlankingReachRulesTests`, `CoreConditionRulesTests`, `AIProfileFrameworkTests`, `AttackValueTests`, `BardClassRulesTests`, `AttackLegalityTests`, `FlatFootedRulesTests`, `BullRushRulesTests`, `GrappleDamageRulesTests` and `ConcentrationServiceTests`; `NpcSlotReuseTests` asserts the armed test. New: `FlankingReachRulesTests.TestArmedTestDecidesThreat` and `TestUnarmedAttackProvocation` (both sides; 245 assertions, 209 before). The four scenarios, each with its `-ui` pair, are in `Catalog/CombatBasicsScenarios.cs`; `rules/cb-natural-weapon-aoo-not-bow` tells the claw by its dice and log line because the trace names every natural attack "Unarmed strike" (TST-053).
- **Limits left.** A creature with a reach weapon threatens no adjacent square even when armed by Improved Unarmed Strike or a natural weapon (CMB-316, filed); a creature holding only a ranged weapon cannot trip, disarm, sunder unarmed or charge (CMB-317, filed); the AI's attack value ignores the AoO its unarmed attack provokes (AI-110, filed); a trip weapon's trip still resolves as the unarmed trip (CMB-188, narrowed text).
- **Review fixes (2026-12-19).** Only a touch attack spell arms its holder (`CharacterController.HeldChargeArms`: a damage, debuff or control spell; a held Cure Light Wounds arms no one), and a held charge is an attack of opportunity only on a creature it harms (an inflict touch never heals an undead foe; `ThreatSystem.ResolveAoOAttack(.., target)`, `CanMakeAoOAgainst`, `GameManager.CanDeliverHeldChargeAsAoO`). The attacker's own side of flanking needs no threat: an attacker with no weapon in hand that the armed test does not arm is armed by its punch for its own attack, at its natural reach (`CombatUtils.IsAttackerFlankingFromPosition`, private `AttacksUnarmedWithoutBeingArmed`; PHB p.153), so a disarmed rogue still flanks and sneak attacks. Aid another's friend and opponent are engaged by reach, not threat (`CharacterController.ReachesInMelee`, the reach half of `ThreatensWith`, read by `GameManager.IsEngagedInMelee`), so a grappler and the friend it grapples, or two empty-handed brawlers, are in melee. `ThreatSystem.GetUnarmedAttackAoOProvoker` gives the attack of opportunity only to an enemy, not to one the attacker has total concealment from, and not for a held charge it could not deliver; `GameManager.ResolveUnarmedAttackAoO` stops the attack when the attack of opportunity left the attacker unable to attack (`CanAttackWithWeapon`), and the unarmed Cleave attack now commits its ward first, as the sequence does (a charge commits its ward before its sequence, so it already did). Each unarmed Whirlwind Attack attack provokes too (`CombatFlowService.PerformWhirlwindAttack`). Readings (5)-(9) in RULES_COVERAGE 4.1; CMB-318 filed (a natural or unarmed hit never discharges a held charge). New scenario pairs: `rules/cb-unarmed-rogue-flanks`, `rules/cb-held-charge-aoo` (a hit discharges), `rules/cb-held-charge-aoo-cast` (the touch inside the wizard's own cast, a nested cast; a miss keeps the charge) and `rules/cb-unarmed-sunder-provokes`, each with its `-ui` pair; `FlankingReachRulesTests` 259 assertions. Members: new `CharacterController.HeldChargeArms`, `ReachesInMelee`, `CombatUtils.AttacksUnarmedWithoutBeingArmed` (private); `ThreatSystem.ResolveAoOAttack` gains an optional `target`.
- **Hashes.** See docs/TESTING.md 3.2: the moves on this step's change are the target dummies (no weapon, no natural weapon) that no longer threaten, so a charger is no longer flanked by them (`rules/charge-incorporeal-over-entangle`, `-over-grease` and `-ui`, `charge-past-helpless`, `charge-under-flier-ui`) and a wizard next to one no longer casts threatened (`rules/cast-globe-held-touch`); every other moved trace is steps 2 and 6's committed changes, first run since them.

#### 9. Line of effect for attacks and single-target spells (`cb-line-of-effect`)

IDs: GRID-009 (its line-of-sight half goes to batch 17), GRID-037. Behaviour, *broad*.

1. One creature-to-creature line test by R10, next to `LineOfEffectService` and reading the same blockers and heights (`ClearsBlockersAt`). Step 10 uses the same lines for cover. Areas keep `AoESystem`'s centre-line test unchanged.
2. The test gates attack legality (`AttackLegality.CanDirectlyAttack`), the cast core's single-target legality (`CheckCastDirectAttackLegality`), the targeting highlight and the AI's target choice. A creature with no line of effect has total cover and cannot be attacked (PHB p.151).
3. Wall of Ice and Wall of Force block attacks and single-target spells. Wall of Fire blocks sight, not effect (PHB p.298); today it gives a 20% ranged miss chance, which batch 17's sight rule replaces.
4. `GazeRules.LookingTest` and the Turn Undead proximity check switch to this test (GRID-037).

Performance: the AI scores many candidates. Keep the `HasBlockers` early exit, cache the line per pair of spaces per turn, and compare the decision time with the baseline above.

New scenarios: `rules/cb-wall-of-force-blocks-arrow`, `rules/cb-wall-of-ice-blocks-ray-ai`, `rules/cb-flier-over-wall-line-of-effect`.

*Built 2026-12-19.* As built, with these differences from the text above:

- **Point 1.** The test is `CreatureLineOfEffect` (`Spell/AreaEffects/CreatureLineOfEffect.cs`, new): `HasLineOfEffect(a, b)` (both where they stand), `HasGazeLine(a, b)` (review), `HasLineOfEffect(a, b, sphereBoundaries)`, `HasLineOfEffectTo(a, b, bBase, bBottomFeet)` (a square the mover leaves or the AI weighs) and `HasLineOfEffect(Space, Space, sphereBoundaries)`, with the `Space` struct (base square, width, bottom and height in feet; `Of`, `At`, `OnGround`, `Middle`, `MiddleFeet`). On the ground every corner of the one space's squares is tried against every corner of the other's; aloft (either space off the ground band) the one middle-to-middle line, at heights rising evenly along it. The line walk is public for step 10: `IsLineBlocked(p, q, pFeet, qFeet, solid, pSpace, qSpace)` over the blocking squares in corner units. Its rules (delegated RAW readings 2026-12-19, RULES_COVERAGE 4.1): a line that only touches a blocking square's edge or corner passes; one through a square's interior, along the border between two blocking squares, or through the point where two meet corner to corner is blocked, a line out of a corner of the creature's own square between two such squares included (a diagonal wall is solid). A Resilient Sphere's squares block a line between two creatures outside it; a sphere that holds either creature is asked square to square by its own `BlocksLineOfEffect` (so a creature inside reaches only those inside the same sphere), or left out with `sphereBoundaries: false`. A blocker that names no squares (a test stub) blocks when its own test blocks every pair of squares. `LineOfEffectService` gains `Version` (bumped by `Register`, `Unregister`, `ClearAll` and the new `NotifyBlockersChanged`, which Wall of Ice's breach and both walls' late `SetExplicitCells` call), `LiveBlockers` and `TopFeetOf` (internal).
- **Point 2.** `AttackLegalityChecks.LineOfEffect` (new, part of `All`), refused with `LegalityBar.Terrain` (reason "... has no line of effect to ...: total cover (PHB p.151)"; `AttackLegality.HasLineOfEffect` and `NoLineOfEffectReason`). It calls the test with `sphereBoundaries: false`, because the Sphere check owns the boundary (and so a targeted dispel still reaches a sphere, PHB p.258). The flag is added at every attack-now gate: the attack sequence (`RunAttackSequence`, the held-charge touch included), `CombatFlowService.PerformPlayerAttack` and Whirlwind Attack, the PC highlights (`IsDirectlyAttackableNoReach`, the maneuver highlight and the other `GameManager.CombatActions` gates), the NPC attack (`NPCPerformAttack`), the AI's spittle and ranged special attacks, `DelegatingExecutors`' Ui attack gate and the monster ability executors; every `CanDirectlyAttack` caller (Cleave, the maneuver core, the domain and class touch powers) gets it through `All`. The AI's approach lists (`SelectBestTargetBody`, `SelectSummonTarget`, `SelectAdaptiveFullAttackTarget` without `requireInRange`) do not read it, so a melee creature still walks round a wall. `AiAttackGuard.CheckTarget` keeps the Terrain bar (since the review only for a target in reach or range). The cast core refuses with the reason `no-line-of-effect` (since the review its own stage after the range, `CheckCastLineOfEffectLegality`), which `ActionLegality.CastBar` reads as Terrain; the AI's spell targets read it through `CheckLegalityForAI`, and the PC spell highlight (`ShowSpellTargets`) asks `AttackLegality.HasLineOfEffect`. Beyond the text: `ThreatSystem` reads it too (no attack on a creature with total cover, PHB p.151): who threatens a mover's square (`GetThreateningEnemies`, at the square the AI weighs), the move's attacks of opportunity at the square left (`AnalyzePathForAoOs`), the crawl's arrival threateners, `ThreatensFootprint` and `ExecuteAoO`.
- **Point 3.** As planned; Wall of Fire keeps its 20% ranged miss chance and blocks nothing here.
- **Point 4.** `GazeRules.LookingTest`, `SightTest` and `ActiveGazeRefusal`, `TurnUndeadSystem.GetTurnUndeadCandidates`, `AuraTriggerRules`' single-target aim and the breath stream's aim (`AimBreathWeapon`) switch from `AoESystem.HasLineOfEffectToSpace` to the new test (GRID-037 fixed). Summon placement keeps the area rule (a space, not a creature).
- **Performance.** `HasBlockers` returns at once; each answer is cached per pair of spaces (and the sphere flag), dropped when `LineOfEffectService.Version` changes, when the table passes 4,096 entries and at every turn start (`GameManager.BeginCombatantTurn` calls `CreatureLineOfEffect.ClearCache`). The soak's decision time: p50 1.62, p95 16.57, max 86.5 ms against step 8's 1.65, 15.77, 56.2 on the same hash-equal fights with no wall in play (docs/TESTING.md 3.2).
- **Tests.** `AttackLegalityTests` (98 assertions): `TestLineOfEffectGroundCorners`, `TestLineOfEffectDiagonalWallAndPinch`, `TestLineOfEffectAloftUsesMiddles`, `TestLineOfEffectSphere`, `TestLineOfEffectCacheFollowsBlockers`, `TestLineOfEffectGatesAttack`. The three scenarios are built with their pairs: `rules/cb-wall-of-force-blocks-arrow` and `-ui`, `rules/cb-wall-of-ice-blocks-ray-ai` and `rules/cb-wall-of-ice-blocks-ray-ui` (the AI one has an AI-run wizard, the Ui one a Ui wizard), `rules/cb-flier-over-wall-line-of-effect` and `-ui` (a Wall of Force 5 ft tall). No XFail, waiver or known failure named GRID-009 or GRID-037.
- **Review fixes (2026-12-19).** (a) A creature threatens only what it can attack into (PHB p.137, p.151): `ThreatSystem.IsSquareThreatened` and `GetSquaresThreatenedByEnemies` (each square for the mover standing there, matching `AnalyzePathForAoOs`, GRID-001), `CombatUtils.CanThreatenTargetFromPosition` (flanking's partner, the AI's squares; Resilient Sphere boundaries included), `CharacterController.ThreatensWith` (aid another) and the AI's `KnowledgeFacts.ThreatensSpaceOf` read the line. (b) The charge's end squares (`SupportActions.GetChargeEndpointCandidates`, the bull rush's too) need line of effect to the target, so a reach charger behind a wall is refused before anything is spent (PHB p.154). (c) A gaze passes a Wall of Force (PHB p.299): the new marker `IGazeTransparentBlocker` (on `WallOfForceAreaEffect`) and `CreatureLineOfEffect.HasGazeLine`, read by `GazeRules.LookingTest`, `SightTest` and `ActiveGazeRefusal`. (d) The ground lines run at the two creatures' middle heights, as the aloft line does, so a wall with a top is read alike (a wall no higher than half a creature's height leaves line of effect; PHB p.151's low obstacle; delegated RAW reading, RULES_COVERAGE 4.1); walls cast in play reach the ceiling. (e) The cast core's line test is its own stage after the range, `CheckCastLineOfEffectLegality`, so a target out of range and behind a wall keeps `out-of-range` (the AI's held-charge approach reads it); `CheckCastDirectAttackLegality` leaves `LineOfEffect` out. (f) `AiAttackGuard.CheckTarget` returns the Terrain bar only for a target in reach or range; one also out of reach keeps its Reach or Range bar (the confused creature's out-of-reach branch and the out-of-reach alternatives read it). (g) Lay on Hands needs line of effect and no Resilient Sphere between (PHB p.44, p.258). (h) Whirlwind Attack logs the first refusal's own reason. (i) `LineOfEffectService` drops destroyed blockers in one helper, `PruneDestroyed`, which bumps `Version` (the line cache follows a wall destroyed other than by expiry). (j) Performance: the line walk reads a map of the blocking squares and their tops built once per cache miss (reused, no allocation per call), instead of asking `ClearsBlockersAt` per square; `IsLineBlocked` now takes that map. New scenario pairs: `rules/cb-charge-reach-behind-wall` and `-ui`, `rules/cb-wall-blocks-arrow-ai-choice` and `-ui` (an AI-run skeleton archer shoots the foe in the open and never the one ringed by a Wall of Force). `GazeRulesTests`: a gaze through a Wall of Force stand-in, not through a Wall of Ice one.
- **Limits left.** Line of sight is batch 17's (GRID-009): Wall of Fire, fog and darkness still hide nothing. The cover bonus is step 10's.
- **Hashes.** See docs/TESTING.md 3.2: no earlier trace moved on this step's change; the 12 moved traces are steps 2 and 6's committed changes, first run since them.

#### 10. Cover (`cb-cover`)

IDs: CMB-238 (cover part; squeezing, kneeling and the double weapon row stay open), CMB-237, CMB-269. Behaviour, *broad*.

1. Cover (+4 AC) from a wall square or a border that blocks line of effect, by R10.
2. Soft cover from creatures (R2, R10 for heights).
3. Reflex saves: cover gives +2 against an effect that starts on the cover's far side (breath, lightning bolt, a burst), but not against a spread such as fireball (PHB p.151). It goes in `SaveRules.SituationalBonus`, so batch 16's breath weapons get it for every breather.
4. No attack of opportunity against a creature that has cover against the threatener (PHB p.151).
5. A big creature picks its best square (R10).
6. Improved Precise Shot ignores anything short of total cover: `FeatManager.ShouldIgnoreCover` gets its caller.
7. Shooting into a melee: the -4 applies when the target and a friend of the shooter are engaged (either threatens the other), not against an unconscious or immobilized target that is not being attacked, and not when the target, or the aimed-at square of a big target, is at least 10 ft from the nearest friend (CMB-237, CMB-269; checked, PHB p.140). One predicate replaces the two `GetShootingIntoMeleePenalty` copies.
8. The AI's hit estimate reads the same cover term. The unread `Movement.UseCover` profile flag is deleted or read, not left inert.

New scenarios: `rules/cb-soft-cover-archer`, `rules/cb-reach-through-ally-cover`, `rules/cb-cover-blocks-aoo`, `rules/cb-into-melee-helpless-no-penalty`, `rules/cb-flier-no-soft-cover`, `rules/cb-breath-reflex-cover`.

*Built 2026-12-19.* As built, with these differences from the text above:

- **Points 1, 2 and 5.** `Combat/Core/CoverRules.cs` (new): `CoverKind` (None, Soft, Hard, Total), `AgainstAttack(attacker, target, isRanged, combatants)` and `AgainstAttackAt` (the square a mover leaves), `AttackArmorClassBonus` (+4, `ArmorClassBonus`), `Describe`. On the ground a wall gives Hard cover by the corner rule (ranged, or melee on a target not adjacent: from every corner of the attacker's space, every square of the target has a blocked corner line; a big attacker uses every lattice corner of its space and a big target is aimed at through its best square) or the adjacent melee rule (every square pair has a blocked corner-to-corner line); creatures on the ground in the two spaces' bounding box give Soft cover by the corner rule, ranged rule only (R2). Aloft, only Soft, when the middle line meets a creature's space at its height (R10); a creature aloft gives none between two on the ground. Step 9's line walk gains internal helpers (`CreatureLineOfEffect.CollectBlockingSquares`, `CollectBlockingSquaresFromPoint`, `SegmentEntersSquare`). The weapon attack core adds the bonus to `targetAC` after `GetSituationalTargetArmorClass` (`CombatResult.CoverBonusToAc`, the note "Soft cover: +4 AC (PHB p.151)." or "Cover: ..."), and the touch attack rule too (`TouchArmorClassTerms.CoverBonus` and `Cover`, "cover" or "soft cover" in `DescribeSituational`; beyond the text: Table 8-6's cover row covers touch attacks).
- **Point 3.** `CoverRules.HasReflexCover(CoverOrigin, saver)`, walls only: from an area's point of origin, cover when a line to some corner of each of the saver's squares crosses a wall; from a creature with no point of origin (a breath stream), the ranged rule from it. `SaveContext.EffectOrigin` (new, `WithEffectOrigin`) carries a breath's origin (`BreathEffectRules.SaveContextFor(mode, breather, volume)`, the breath core passes `breathAim.Volume`); a spell's origin is the open cast's `AreaVolume` (`CoverRules.OriginOf` reads `GameManager.OpenCastRequestFor`, as `SpellSaveDCRules` does): a sphere, cone or line, never a spread (`IsSpread`: Fireball, Entangle, Web), a cylinder, a cube or a surface. `SaveRules.SituationalBonus` adds +2 "cover" (`ReflexSaveBonus`) on a Reflex save.
- **Point 4.** `CoverRules.BlocksAttackOfOpportunity(At)`, any cover kind, read by `ThreatSystem.CanMakeAoOAgainst` (the provoker lists at the creature's current square), `AnalyzePathForAoOs` (at the square left), `CrawlArrivalThreateners` and `ExecuteAoO` (before the AoO is spent).
- **Point 6.** `CoverRules.AttackArmorClassBonus` calls `FeatManager.ShouldIgnoreCover` for a ranged attack; the log says "Improved Precise Shot ignores the target's (soft) cover."
- **Point 7.** `Combat/Core/ShootingIntoMeleeRules.cs` (new): `Modifier`, `IsShootingIntoMelee`, `AreEngagedInMelee`, `IsImmobilized` (helpless or pinned). `CharacterController.GetShootingIntoMeleePenalty` is now a one-line wrapper over it (its private `IsTargetEngagedInMeleeWithAttackerAllies` and snapshot helper are gone); `SpellCaster.ShootingIntoMeleePenalty` and its private copy are deleted, `TouchAttackRules.Attack` calls the rule directly. "Actually being attacked" is a GameManager ledger (`GameManager.AttackResolved.cs`: `HasMeleeAttackedSinceTurnStart`, `RecordMeleeAttack` at `OnAttackResolved` stage 5, `ForgetMeleeAttacksBy` at `BeginCombatantTurn`, cleared in `StartCombat`, `ForgetMeleeAttacksOf` in `ResetCharacterSlotForSpawn`). `ThreatSystem.ThreatensFootprint` is internal for it.
- **Point 8.** `FactKey.CoverFromObserver` (appended, `KnowledgeService`): the attack's own `AttackArmorClassBonus` against the observer's main weapon, 0 for a melee observer that cannot reach the subject from where it stands (it attacks from the square it moves to; the step's own fix after the first soak); `Considerations.MyExpectedDamage` adds it to the AC estimate. `Movement.UseCover` is deleted with its 15 profile assignments (AI-026 narrowed). Soft cover has no early exit; the soak's decision time is in docs/TESTING.md 3.2.
- **Tests.** `AttackLegalityTests`: `TestCoverFromWall`, `TestCoverAdjacentMelee`, `TestSoftCover` (with the AI fact), `TestSoftCoverAloft`, `TestCoverImprovedPreciseShotAndAoO`, `TestShootingIntoMelee`, `TestReflexCover`. The six scenarios are built, each with a Scripted actor (the NPC turn path) and a `-ui` pair: `rules/cb-soft-cover-archer`, `rules/cb-reach-through-ally-cover`, `rules/cb-cover-blocks-aoo`, `rules/cb-into-melee-helpless-no-penalty`, `rules/cb-flier-no-soft-cover`, `rules/cb-breath-reflex-cover`.
- **Review fixes (2026-12-19).** A ranged attack on a big target engaged in melee aims at the squares clear of the shooter's friends when some are, so its cover and its shooting-into-melee term come from one aimed square (`ShootingIntoMeleeRules.AimSquaresClearOfFriends`, read by `CoverRules.AttackArmorClassBonus`; RULES_COVERAGE 4.1 reading (3)). "Actually being attacked" is also recorded by a melee touch spell, the trip's and the grapple's touch attack, Lay on Hands on an undead, the Death domain touch and a melee coup de grace (`GameManager.RecordMeleeAttackRoll`; reading (6)). A blocked attack of opportunity uses up no movement opportunity (reading (8), as total cover). Mirror Image's figures share the caster's cover (`MirrorImageRules.TryStrikeImageWithAttack(..., coverBonus)`, `TryStrikeImageWithEffectAttack(..., coverBonus)` for Produce Flame, and the touch spell's image roll; reading (9)). The AI's 5-ft step judges the AoO cover at the candidate square (`ThreatSystem.CanMakeAoOAgainstAt`; `CalculateExpectedAoODamageForRangedAttack(..., alreadyFiltered)`), and `FactKey.CoverFromObserver` counts a thrown weapon out of reach as ranged. `AreEngagedInMelee` reads `IsDead` and `IsRemovedFromPlay`. `CoverRules` and `ShootingIntoMeleeRules` read the combatants through `GameManager.FillActiveCombatants` into a reused list (no allocation per pair). New scenario pair `rules/cb-spell-cone-reflex-cover(-ui)`: a wizard's Cone of Cold past a Wall of Force's corner, the spell half of the Reflex cover chain (`CoverRules.OriginOf`).
- **Limits left.** The low obstacle's 30-ft clause and kneeling are not modelled (CMB-238); no creature moves to gain or deny cover; `MountSystem.TryCover` keeps no caller.

#### 10b. Monster skills, part 1: the fields and creatures A-L (`cb-mm-stealth-perception-1`; Q1)

IDs: CHR-067 (the four skills). Behaviour, *broad*: the existing Listen and Spot checks against unseen creatures change odds.

1. `NPCDefinition.SkillRanks` (skill name to ranks) and `RacialSkillBonuses` (unconditional racial bonuses). Both are copied in `NPCDefinition.Clone` and the three `CopyDefinitionFields` (lycanthrope, skeleton, zombie; CRE-023). `GameManager.NPCSetup.cs` writes the ranks into the creature's skills. Racial bonuses go in `CharacterStats.Bonuses` as `BonusType.Racial`, never summed by hand.
2. Store ranks, not totals. `GetRacialSkillModifier` and `GetFeatSkillBonus` already add the race and feat terms for some creatures, so a bonus they give is never stored again.
3. Conditional bonuses (such as "+8 Hide in forests" or "+4 Hide in shadows") are recorded with a condition tag and stay off the base total. Batch 17 reads them with terrain and light.
4. Listen, Spot, Hide and Move Silently for the in-scope creatures A-L, from the MM entries (re-read in the PDF): ranks = printed total minus ability modifier, size modifier (Hide), racial and feat bonuses, and the armor check penalty. Creatures with class levels (the MM's warrior-1 humanoids, the DMG's NPC rows) take the DMG chapter 4 NPC tables' skill lines (DMG p.112-127).
5. A golden static suite, `MmSkillTotalsTests`: for each creature and skill, `CharacterStats.GetSkillBonus` equals the MM's printed total, each row citing its page. A difference the game explains (for example an armor the entry doesn't wear) is a listed exception with its reason.

Tests: the new suite; the perception and invisibility suites. New scenario: `rules/cb-goblin-skills-from-mm` (a goblin's Listen and Move Silently in the trace).

*Built 2026-12-19.* As built, with these differences from the text above:

- **Points 1 and 3.** `NPCDefinition.SkillRanks`, `RacialSkillBonuses` (both case-insensitive) and `ConditionalSkillBonuses` (a list of `ConditionalSkillBonus`: skill, value, bonus type, condition tag from `SkillBonusConditions`, MM page), deep-copied by `Clone` (`CloneSkillMap`) and the lycanthrope, skeleton-creature and zombie-creature `CopyDefinitionFields`; `SkeletonTemplate.Apply` and `ZombieTemplate.Apply` clear all three (MM p.226, p.266 print no skills). `Character/Skills/NpcSkillRules.cs` (new): `ApplyFromDefinition`, called by `InitializeNPCFromDefinition` right after `RacialTraitRules.AttachNpcRace`, writes each rank into `CharacterStats.Skills` (canonical names from `ClassSkillDefinitions`; a class skill when a class or the racial Hit Dice make it one, `NpcSkillRules.IsClassSkillOf`, PHB p.62, MM p.291), each racial bonus into the ledger (`BonusType.Racial`, owner `NpcSkillRules.RacialBonusOwner`, cleared first), and the conditional bonuses onto the new `CharacterStats.ConditionalSkillBonuses`, which no total reads (`ConditionalBonusesFor` lists them; a value adds to the unconditional terms and is applied under its own ledger source, `ConditionalLedgerSource`). A spawn builds a new `CharacterStats`, so slot reuse needs no reset.
- **Points 2 and 4.** `Character/Creatures/MonsterSkillData.cs` (new): one line per creature (`Add(id, page, hide, listen, moveSilently, spot)` with `.Racial(...)` and `.When(...)`), 123 in-scope entries A-L (120 MM blocks and the DMG tables' human monks 3, 5 and 7), ranks worked back from the printed totals with the game's own terms; `NPCDatabase.Register` fills a definition from it when its `SkillRanks` is empty. The race bonuses of the six definitions with a `RaceName` (elf, drow, duergar, dwarf, halfling, human) stay on the race (`GetRacialSkillModifier`). The MM's warrior-1 humanoids take their MM skill lines (the MM prints them; DMG chapter 4 has no level-1 sample). The DMG NPC rows take the class's level-5 DMG sample ranks (`MonsterSkillData.DmgNpcSampleRanks`, DMG p.112-124: barbarian, cleric, druid, fighter, monk, rogue, sorcerer) through `CreatureClassEngine.ApplyDmgNpcSampleSkillRanks` (replacing the humanoid's ranks when the class replaces its Hit Die, else added; each rank within HD + 3 for a class or racial skill and (HD + 3) / 2 for a cross-class one, PHB p.62, so the cleric sample's Listen +11 is read as +7; RULES_COVERAGE 4.1); a sampled class at another level scales the sample, rank x (level + 3) / 8 (the human monks 3 and 7: Hide 6 and 10); a class without a sample keeps the base's ranks and logs it. Thirteen in-scope entries have none of the four (the oozes, golem, beetles, ant, lemure, lizardfolk and the human paladins 3, 5 and 7) and carry none. Nineteen definitions lacked an MM skill feat; Alertness, Stealthy and Skill Focus (Hide) were added (the ape, salamanders, bat swarm, behir, bison, boar, bodak, choker, constrictor snake, crocodile, dire badger, dire bat, dire bear, dire weasel, eagle, greater shadow, hellwasp swarm, large shark; the CRE entries updated).
- **Point 5.** `Tests/Character/MmSkillTotalsTests.cs` (new, Play mode): 356 golden rows with pages; 39 rows are listed exceptions, each a definition field that differs from the MM block (Dex, Wis or armor; each filed in its creature's CRE entry), two with the 0-rank floor (duergar, ghost); plus the clone, the undead templates, the thirteen empty entries, a coverage check (every A-L id of the DMG tables and the summon lists has data or a listed reason), the DMG NPC rows with the cross-class cap and the class-skill flags, the greater shadow's two Hide conditions (MM p.222), and the lion's typed racial and conditional Hide (+11 when the conditional is applied under its own source).
- **Scenario.** `rules/cb-goblin-skills-from-mm`: AI only (the step changes no PC rule): an AI goblin's facts (Listen +2, Move Silently +5, Hide +5, Spot +2; 1 rank each, the racial +4 in the ledger) and its turn-start Listen check against an invisible Scripted wizard, "d20 + 2", the d20 forced to 18 so that only +2 reaches DC 20 and the goblin pinpoints the wizard.
- **Limits left.** M-Z, dragons and the M-Z summons (step 10c, built); nothing reads the conditional bonuses (batch 17, whose outline now names the terrain and light inputs and that a dungeon fight counts as underground); the bats' blindsense-dependent racial bonuses count always (RULES_COVERAGE 4.1). Added at review (2026-12-19): the carrion crawler, displacer beast and large viper (Alertness added, CRE-138), the human monks 3 and 7, the greater shadow's bright-light penalty, the cross-class cap and flags.

#### 10c. Monster skills, part 2: creatures M-Z, dragons and summons (`cb-mm-stealth-perception-2`; Q1)

IDs: CHR-067 (the four skills). Behaviour, *broad*.

1. The same data for the in-scope creatures M-Z, the dragons in `DragonData`, and the Summon Monster and Summon Nature's Ally I-IV creatures that 10b did not cover.
2. The celestial and fiendish templates leave skills alone (MM p.31, p.108); the suite checks one templated summon.
3. A coverage test: every in-scope creature has all four skills, or a listed reason (mindless creatures with no ranks, for example).
4. The 22 skill lines kept as text in `SpecialAbilities` lose the parts the data now holds.
5. `docs/systems/CREATURES.md` gets a Skills row; CHR-067 narrows to the other MM skills (batch 19).

Tests: `MmSkillTotalsTests` complete, the coverage test.

*Built 2026-12-19.* As built, with these differences from the text above:

- **Point 1.** `MonsterSkillData.BuildMToZ`: 77 MM blocks M-Z (the summon lists' mephits, Small and Medium elementals, monstrous vermin, vipers, owl, wolf and the rest, and the DMG tables' M-Z creatures; the shocker lizard, MM p.224, among them, found by the coverage test) and `wolf_pack_hunter` (the MM p.283 wolf under the id the presets, wild shape and `fiendish_wolf` use; added at review, the summon alias `wolf` has the same ranks), plus four A-L entries 10b had left (dire lion, dire tiger, goblin warrior, leopard: their text skill lines named them). `BuildDragons`: all 60 dragons of `DragonData`; the eight ages from wyrmling to adult with an MM sample block (`DragonSamples`, MM p.72-87) take its ranks, every other age Listen and Spot at HD + 3 and no Hide or Move Silently ranks (MM p.69; delegated RAW reading 2026-12-19, RULES_COVERAGE 4.1 (7)). New condition tags: `RockyOrUnderground` (troglodyte), `Underground` (svirfneblin), `InLair` (otyugh), `ChameleonPower` (yuan-ti halfblood) and `UsingOwnWebs` (the game's monstrous spiders are web-spinners, MM p.289, so they take its +8 Hide and Move Silently in their webs and not the hunter's +8 Spot; reading (10)). Missing MM skill feats added: Alertness to the phantom fungus, rat swarm, shadow, stirge, tiger, Large viper (`viper_large`) and wolverine (the stirge's Weapon Finesse marked as its MM p.237 bonus feat; the phantom fungus's second feat noted in CRE-179); the adult gold dragon keeps its own feats without the sample's Stealthy, which would be a ninth feat over its 23-HD allowance (MM p.69), and its Hide and Move Silently rows are listed under CRE-335 (CRE-229 fixed; CRE-179, CRE-190, CRE-193, CRE-196 and CRE-211 updated). The yeth hound's printed +11 Listen and Spot are capped at 6 ranks (reading (8)).
- **Point 2.** `TestTemplatedSummonKeepsItsSkills`: a celestial dog and a fiendish small monstrous spider through `CreatureTemplateRegistry.ApplyTemplatesClone` keep the base's ranks (in their own copy) and racial ledger bonuses; their totals move only by the game's template ability change (the fiendish Dex +2, CRE-008).
- **Point 3.** `TestEveryReferencedIdIsCovered` (all ids, no longer A-L), `TestEveryPrintedSkillHasDataAndARow` (each entry ranks exactly the skills its block prints) and `TestDragonsTakeTheMmRule`; `NoFourSkillLine` gains the ochre jelly, shrieker and violet fungus (sixteen in all).
- **Point 4.** The 22 text lines lose the four skills; a line left with none of its skills is removed (bugbear, giant praying mantis, hawk, dire lion, owl, raven).
- **Point 5.** The Skills row of `docs/systems/CREATURES.md` (added by 10b) now names the full coverage, and section 5 gains a Skills line; CHR-067 is narrowed to the other MM skills (batch 19). CRE-335 filed (five dragon sample ages differ from their block in Wis, feats or size).
- **Tests.** `MmSkillTotalsTests`: 617 golden rows (261 new), 72 listed exceptions (33 new: definition fields already filed in their CRE entries, CRE-335, three printed totals below their own terms and the yeth hound's cap), 265 entries; Play mode 2252/2252 after the review fixes. No new scenario: the plan names none, and no PC rule changed. Runs (static passes, 285 budget scenario jobs, smoke and the soak, every hash unchanged; after the review fixes 295 jobs with two log-only moves from step 6, smoke and the soak unchanged) in docs/TESTING.md 3.2.
- **Limits left.** Nothing reads the conditional bonuses (batch 17); every other MM skill (batch 19); the five dragon sample ages of CRE-335 and the definitions' other differences from the MM stay listed exceptions.

#### 11. Midpoint full regression (`regression-midpoint`)

Kind regression; no game code. Through the Unity MCP:
1. the static runner in edit mode, then in Play mode, against `tools/tests/static-suites.json`: verdict OK;
2. `QueueFresh("rules/*,smoke/*", "1-5", "")`, then each soak as its own batch (`soak/dmg-random-encounters` 1-50, `soak/dmg-casters` 1-49, `soak/dmg-specials` 1-48, each `perSession=10`). Every moved hash is explained by a step of this stage;
3. the AI decision time against the baseline above (steps 9 and 10 add line tests).

Record in `docs/TESTING.md` 3.2. If the owner takes stage 1 only, the work closes here with docs, including CLAUDE.md "Current state".

Ran 2026-12-19 on 650890a8 (`docs/TESTING.md` 3.2, batches 20261219-231927, -233113, -233326 and -233603): both static passes OK, smoke and the three soaks Pass, every moved hash placed at a stage 1 step, no new AI-080 kind; `rules/*` FAIL only by TST-057 (test only, stale since step 8), fixed first in step 12.

### Stage 2: the actions

#### 12. Stand up, first aid and the dying roll (`cb-stand-first-aid`)

IDs: CMB-223, CMB-224, CMB-291; first TST-057 (test only). Behaviour, narrow.

0. First, the TST-057 test-only fix: give `neutral_mage_test` a dagger or Improved Unarmed Strike in the Tweak of `LapseUnmaintained(ui: false)` (`CastPipelineScenarios.cs`) so its round-2 attack no longer provokes; run `rules/concentration-*` seeds 1-5 (expect 0 Fail); delete TST-057 and the exception note in `docs/TESTING.md` 3.4.
1. Standing up stays legal after a 5-foot step (`GetStandUpDisabledReason`; PHB p.143-144).
2. New catalog entry `first-aid`: Heal DC 15 on an adjacent dying creature. It is a standard action that provokes; success makes the creature stable (PHB p.75-76, verify at step; Table 8-2). Untrained use is allowed. `CharacterController.Stabilize` gets its caller. The AI healer uses it when it has no healing.
3. The first stabilization roll comes when PHB p.145 puts it (CMB-291).

New scenarios: `rules/cb-stand-after-five-foot-step`, `rules/cb-first-aid-stabilizes`, `rules/cb-first-aid-ai-healer`.

Built 2026-12-20 (uncommitted on d93ff297; `docs/TESTING.md` 3.2, run record of 2026-12-20; not verified by hand in Play mode). TST-057: the mage holds a dagger (`ArmWith`), `rules/concentration-*` 25 Pass. Stand up: the 5-foot-step bar left `GetStandUpDisabledReason` (crawling stays refused). First aid: catalog entry `first-aid` (`ActionIds.FirstAid`, a new `ActionCategory.Skill`, roles Heal and Support, status New; `FirstAidActionExecutor` in `SupportExecutors.cs` over `GameManager.ActionCore_FirstAid`, with `GetFirstAidDisabledReason`, `GetFirstAidTargetRefusal`, `GetAdjacentDyingCreatures`, `AoOProvokingAction.FirstAid`); the PC First Aid button (`OnFirstAidButtonPressed`, a patient list when two or more are adjacent) and the AI healer (`AIService.TryHealerFirstAid`, only with no castable cure, allies only, the Q8 touch approach's AoO price; trace site "FirstAid"); the harness step `Step.FirstAid(patient)` (`StepKind.FirstAid`). The dying roll: `CharacterController.FellDyingOnOwnTurn` (set on the change to Dying during the creature's own turn, which starts at its initiative count: `TurnDurations.CurrentAnchor` or `GameManager.CurrentCharacter`; cleared when its count next comes up, `GameManager.OnInitiativeCountReached` before that count's ticks, and in `ResetForNewCreature`) skips the first d% at the end of that turn; the CORE-038 roll-out passes `rollOut: true` and always rolls. Scenarios (each with its Ui twin): the three above plus `rules/cb-dying-first-roll-next-turn`; `rules/cb-first-aid-ai-healer-ui` is the healer's twin. Delegated RAW readings of 2026-12-20 in RULES_COVERAGE 4.1: adjacency in 3D, any dying creature as the patient, and the turn after the fall as "the next turn". Moved hashes: `rules/administer-potion-unconscious-charmer-ai` (the delayed first roll) and `rules/concentration-lapse-unmaintained-npc` (the dagger). Review fixes (2026-12-20): the own-turn test reads the initiative count, so a fall to a tick at the creature's own count also delays the roll; the AI healer moves for first aid only when a standard action still follows the move (not a disabled, staggered or slowed healer) and, too threatened beside a patient, looks for a safer square beside it; a negative Heal total is logged as a failed check; a creature that cannot make a Heal check is refused by the Condition bar, not the Target bar.

#### 13. Run (`cb-run`; Q2)

IDs: CMB-202, AI-044 (the 4x flight; the cornered attack stays in batch 18). Behaviour, narrow.

1. Catalog `run`: a full-round action with no 5-foot step, through `ExecuteMoveAction`. It moves four times speed (three in heavy armor or under a heavy load; one more with the Run feat) in a straight line (R5), not across difficult terrain and not when the runner cannot see where it is going (PHB p.144).
2. A flier may run by R11; the Fly spell still bars it.
3. The runner loses its Dexterity bonus to AC unless it has the Run feat.
4. A runner keeps going for rounds equal to its Constitution score, then makes a Constitution check each round (DC 10, +1 per check made). A failure ends the run, and it must rest a minute before running again (PHB p.144). A creature without a Constitution score never tires (MM p.312).
5. The PC move panel offers Run.
6. The frightened flight runs (AI-044). The AI's choice to retreat stays in batch 18.

New scenarios: `rules/cb-run-straight-line`, `rules/cb-run-loses-dex`, `rules/cb-frightened-runs-ai`, `rules/cb-flier-runs`.

Built 2026-12-20 (uncommitted on d7906488; `docs/TESTING.md` 3.2, run record of 2026-12-20, batch 20261220-012713; not verified by hand in Play mode). Catalog: `run` is New over `MoveActionExecutor(MoveKind.Run)` (a `MoveKind` constructor; `DefaultAiRunRequest`, `UiRunRequestFor`), through `GameManager.ExecuteMoveAction`'s run branch (`MoveRequest.IsRun`, `ForUiRun`, `ForAIRun`, `MoveSpend.ExecutorOwned`: the legality `CanStartMovement(Run)`, the straight line `MovementService.FindRunPath` (R5 as built), the Constitution check before the spend, `TrySpendRunAction`, then `RunRules.OnRunStarted`). Rules: the new `Combat/Core/RunRules.cs` (`Multiplier`: 4x, 3x in heavy armor or a heavy load, the Run feat 5x in light or no armor with a light load, else 4x; `BudgetSquares`; `StartRefusal`, blinded or resting; `IsSightObscuredAt`, a fog, cloud or sleet on the line; `TryKeepRunning`, the Constitution limit, the rest through round N + 9; `OnRunStarted`; `OnTurnStart`) and its per-creature record `CharacterController.RunTracker` (cleared in `ResetForNewCreature` and the encounter reset); the condition `CombatConditionType.Running` (`DeniesDexToAc`, until the runner's next turn starts) without the Run feat; `MovementService.RunMultiplier` delegates to `RunRules.Multiplier`. PC: the Run button (`CombatUI.RunButton`, `SceneBootstrap`, `ActionButtonPanel`: a flight control on a chosen flight) and `GameManager.OnRunButtonPressed`, `ShowRunRange`, `UpdateRunPathPreview`, `HandleRunMovementClick` and `ExecuteRunMovement` (the AoO confirmation names RUN). AI: the frightened, panicked or turned flight (`FrightenedBehaviorController.Flee`) runs through `GameManager.ExecuteRunMovementForAI` when the run's best square (`FindBestFleeCellScored`, the run's range and line) ends strictly farther from the sources than the best withdraw square, else withdraws, else moves; `FlightRules.ComputeMoveFlight` counts a run, so a creature that can only run is not cornered and a chosen flight's menu offers Run. The harness step `Step.Run(x, y)` (`StepKind.Run`). Scenarios (each with its Ui twin; the frightened pair is `-ai` and `-ui`): the four above and, from the review, `rules/cb-run-refused-in-fog`, 50 Pass on seeds 1-5. Delegated RAW readings of 2026-12-20 in RULES_COVERAGE 4.1: mithral and the overloaded creature in the multiplier, R5 as built, R11 (a run is level), blinded or a sight-hiding fog on the line as "cannot see where it is going", the Running condition's length, the Constitution count and the rest (only the run barred: "no faster than a normal move action" read as a rate, the reading most open to an overrule), the flight's choice between run and withdraw, a run as a flight option, and the Run feat's Normal line losing to p.144 and Tables 7-6 and 9-2 on medium armor and loads. Review fixes (2026-12-20): the fog test in `FindRunPath`, the rest's bar on the charge and withdraw dropped (so a resting frightened creature still withdraws at double speed), the rest one round shorter, the flight cache key (`FlightRules.BoardKey`) holding each move kind's legality and the height, the failed check's log line shown once, and the flight's run line no longer claiming attacks of opportunity (batch 20261220-015419, 410 Pass; `docs/TESTING.md` 3.2). Moved hashes: `rules/panicked-drops-held-ai`, `-pc`, `rules/panicked-pc-flees` and `rules/turned-undead-flees-ai` (the flight runs; after the review their run line and `rules/frightened-pc-chooses-flight-ui`'s short-move refusal moved again by text only), and `rules/charge-interrupted-on-helpless` and `-ai` seeds 1, 3 and 5 (step 12's delayed first stabilization roll, CMB-291; first run since step 12). Left for batch 18 (AI-044): the cornered frightened creature's attack and the AI's own choice to run or retreat.

#### 14. Tumble (`cb-tumble`; D5, R11)

IDs: CMB-027, CMB-204, CMB-306 (the Tumble half of a fall). Behaviour, *broad* (attacks of opportunity on movement).

1. A move with Tumble goes at half speed, or full speed at -10. It is trained only, takes the armor check penalty, and is barred when armor or load slows the creature (checked, PHB p.84).
2. Past an enemy: a separate check for each opponent, in the order it is passed, at DC 15, +2 for each enemy after the first. A success provokes no attack of opportunity from that opponent for the movement; a failure provokes normally (checked, PHB p.84).
3. Through an enemy's square: DC 25, with the same +2 for each enemy after the first. A failure stops the mover before the square and provokes from that enemy.
4. Surface modifiers: +2 or +5 for obstructed or slippery ground (checked, PHB p.84's table), read from the terrain zones that exist. The step lists which zone takes which row (for example Grease as severely slippery).
5. The checks run in the movement attack-of-opportunity path (`ResolveMovementAoOsBeforeStep`), for every mover, climbs and dives included. Through an enemy uses the overlapping heights of R11.
6. 5 or more ranks raise fighting defensively to +3 AC, through one helper beside `TotalDefenseRules.DodgeBonus` (CMB-204).
7. A DC 15 check treats a fall as 10 ft shorter, once per fall (`FallingRules.Fall`; CMB-306, PHB p.84).
8. The AI tumbles per D3.

New scenarios: `rules/cb-tumble-past-two-threats`, `rules/cb-tumble-fail-provokes`, `rules/cb-tumble-through-enemy`, `rules/cb-rogue-tumbles-ai`, `rules/cb-tumble-softens-fall`.

Built 2026-12-20 (uncommitted on 6dcb694e; `docs/TESTING.md` 3.2, run record of 2026-12-20 for step 14, batches 20261220-024011, -024613 and -024718; not verified by hand in Play mode). Rules: the new `Combat/Core/TumbleRules.cs`: `TumbleMode` (None, HalfSpeed, Accelerated, AiDecides), the per-move record `TumbleMove` on `CharacterController.ActiveTumble` (the enemies counted and those passed through; cleared at every walk exit, in `StartNewTurn`, `ResetForNewCreature` and the encounter reset), `TumbleRules` (`CanTumble`: trained, not slowed by armor or load; `MoveRefusal`: an ordinary move action only; `BudgetSquares`: half speed rounded down; `CheckModifier` with the -10 when accelerated; `CheckDC`: 15 past, 25 through, +2 for each enemy already counted, plus the surface; `SurfaceModifier` on the ground only, the rows in `docs/systems/RULES_COVERAGE.md` 4.1; `EnemiesEntered` by overlapping heights, R11; `RollCheck`; `SoftenFall`) and `AiTumbleChoice` (D3). Move: `MoveRequest.Tumble` (`WithTumble`; `ForAI` sets AiDecides); `GameManager.ExecuteMoveAction` refuses a named tumble the mover cannot make (nothing spent), halves the budget, finds a named tumble's path with `MovementService.FindTumblePath` (through enemies only when no other route reaches), turns AiDecides into a mode once the path is known and logs the tumble. Checks: `ResolveMovementAoOsBeforeStep` (now given the step's square and height by both walkers) makes the check through each enemy whose space the step enters first (a failure: that enemy's attack of opportunity and the move stops before the square), then the check past each opponent the step provokes from that could make the attack; a success records no movement opportunity. The segment walker stops before each step into an enemy's space. CMB-204: `TotalDefenseRules.FightingDefensivelyDodgeBonus` and `FightingDefensivelyACBonusOf` (+2, +3 with 5 ranks) at every fighting-defensively AC reader (`CharacterController`'s attack builders and AC, `TouchAttackRules`, `SpellCaster`, `CharacterInfoPanel`). CMB-306: `FallingRules.Fall` asks `TumbleRules.SoftenFall`. AI (D3): every AI move tumbles when its route provokes and each check is at least even, at half speed if the route fits half the move, else accelerated; `AIService.EvaluateMovementOptions` prices such a route by the checks it expects to fail (`TumbleAwareAoOPenalty`). PC (D5): the Tumble button (`CombatUI.TumbleButton`, `SceneBootstrap`, `ActionButtonPanel`, shown only to a creature that may tumble) and the T key (`CycleUiTumbleMode`: half speed, full speed at -10, off) halve the range highlight, the click and the previews (`UiMoveBudgetSquares`); a tumble skips the attack-of-opportunity prompt. Harness: `Step.Tumble(x, y, accelerated, feet)`; a plain `Move` step never tumbles. Scenarios: the five planned with their `-ui` pairs (the AI one has `rules/cb-rogue-tumbles-ui`) and the flier scenario `rules/cb-flier-tumbles-no-surface` (+`-ui`). Readings dated 2026-12-20 in `docs/systems/RULES_COVERAGE.md` 4.1 (delegated RAW readings). Not built: Jump's fall reduction (CMB-306) and Tumble ranks for MM creatures (CHR-067); the AI never routes through an enemy's square. Review fixes (2026-12-20): the +2 per additional enemy counts each enemy once in the order first checked (`TumbleMove.EnemiesBefore`: a reach enemy passed and then tumbled through is DC 25); a creature that fills its space (the gelatinous cube, `CharacterStats.FillsSpaceTag`, PHB p.148) cannot be tumbled through (`TumbleRules.CannotBeTumbledThrough`, `FindTumblePath`); a tumble that stops in a square it may not end in is put back in its last legal square or a strictly closer one (`GameManager.EndTumbleInLegalSpace`, PHB p.148); the fighting-defensively dodge bonus is lost while a condition denies the Dexterity bonus (CMB-320 filed for the per-attacker denial) and the stance's log label shows +3; a failed check that drew no attack of opportunity no longer says it did; the AI scorer evaluates a route's checks once (`AiTumbleChoice.Evaluate`). Review scenarios: `rules/cb-tumble-reach-then-through` (+`-ui`), `rules/cb-tumble-through-two-second-fails` (+`-ui`) and `rules/cb-tumble-cube-blocks`. No member named in this plan was renamed.

#### 15. Delay (`cb-delay`; D2)

IDs: CMB-029 (Delay part). Behaviour, narrow.

1. Catalog `delay`: no action. The creature leaves the order and re-enters at the count it picks. It cannot interrupt another creature's action (checked, PHB p.160).
2. `TurnService` gets a move operation that keeps the creature's entry and its roll. `RemoveFromInitiative` already hands the old count's durations to a neighbour, which is R3; `AddToInitiative` would roll a new d20 and must not be used.
3. Taken in the next round before its regular turn, the delayed action raises its count to that point, and it gets no regular action that round. If its regular turn comes first, the delayed action is lost, though it may delay again (PHB p.160).
4. The creature's own turn events move with it (R3), a flier's stall check at the turn end included (`FallingRules`).
5. The PC UI follows D2; inside grouped AI turns the chosen count is a stop point.
6. The AI never delays (D3).

New scenarios: `rules/cb-delay-after-ally`, `rules/cb-delay-into-next-round`, `rules/cb-delay-lost-at-own-count`, `rules/cb-delay-ongoing-damage-moves`.

Built 2026-12-20 (uncommitted on 2c09cff1; `docs/TESTING.md` 3.2, run record of 2026-12-20 for step 15, batches 20261220-040309 and -040852; not verified by hand in Play mode). Rule: the new `Combat/Core/DelayRules.cs` (`StartRefusal`: in a fight, its own turn, no action or movement yet (`HasActedThisTurn`), no compulsion deciding the turn, another creature in the order; `TargetRefusal`; `Choices`: the creatures in the order after it, then before it; `ActsNextRound`). Catalog: `delay` is New over `DelayActionExecutor` (new `Combat/Actions/Executors/TurnOrderExecutors.cs`; Target the creature to act after, the actor itself for "until my next turn"), no action, UiAfter EndTurn at once (`EndTurn` with seconds would go through `DelayedEndActivePCTurn`, which returns the panel while actions are left), over `GameManager.ActionCore_Delay`. Turn order (item 2): `TurnService.BeginDelay` records the wait (the entry and its d20 stay at the old count, so its own count coming first is the lost case, `OnDelayLost`); `MoveInInitiative(combatant, anchor, after)` moves an entry and keeps its roll, the total set to the anchor's, the old count's durations handed to the neighbour through `OnInitiativeCountRemoved` (R3); `FireDelaysAfter` moves the delayers right after the creature whose turn ends (`AdvanceToNextTurn`) or whose count passes because it cannot act, in the order they delayed; a creature that leaves the order hands those waiting for it the place they chose (just before the creature that followed it, or the end of its round when it was last; review fix below); each entry's count is reached once a round (`InitiativeEntry.LastReachedRound`). Turn events (items 3-4, R3): a delayed turn in the round of the delay resumes the turn (`OnDelayedTurnResumed`, then `GameManager.OnDelayedTurnResumed`: a `TurnStartedEvent` with `DelayedTurn` and `ResumesDelayedTurn`, then `StartPCTurn` or `SingleNPCTurnFromInitiative` with `resumesDelayedTurn`, no turn-start effect, reset or acting-turn check again; Wall of Fire's heat wave ignores it); one in the next round is a normal turn start at the new count (`CurrentTurnIsDelayed`); `GameManager.NextInitiativeTurn` skips the end-of-turn effects (`FallingRules.AtTurnEnd`'s stall check, the concentration checks) of a creature that is delaying (`TurnEndedEvent.Delayed`), so they come at the end of its delayed turn, or before its next turn when it takes none in the round of the delay (review fix below). PC (item 5, D2): the Delay button (`CombatUI.DelayButton`, `SceneBootstrap`, `ActionButtonPanel`, enabled by the executor's CanStart, kept while grappling) opens a list of the creatures in initiative order ("Act after X (initiative N, this round/next round)", then "Until my next turn", `GameManager.OnDelayButtonPressed`), a list rather than a click on the initiative strip, which is a text line; the strip marks "(delaying)". Inside grouped AI turns the delayed PC's turn is a stop point through the PC turn's own `TurnControl.PlayerControlReturned`. AI (item 6): never (D3, `docs/systems/AI_ACTION_COVERAGE.md`). Harness: `Step.Delay(actor)` (null: until the own count), the rest of the turn's steps kept for the delayed turn (`ScenarioJob.SetDelayedSteps`, `TakeTurnSteps`); the trace marks `turn_start` `delayed`/`resumed` and `turn_end` `delayed`; `ScenarioChecks` allows the resumed turn in the same round. Tests: `TurnDurationRulesTests.TestDelayMovesTheCreature`, `ActionCatalogTests.TestDelayEntry` and the golden row (Delay New; the Missing-entry runner check now uses Ready), the Delay button row in `ActionPanelParityTests`. Scenarios: the four planned, each with a `-ui` pair. Readings dated 2026-12-20 in `docs/systems/RULES_COVERAGE.md` 4.1 (delegated RAW readings). For step 16: `MoveInInitiative(..., after: false)` puts a readied creature just before the trigger's creature; the delay records are kept apart from it. Review fixes (2026-12-20): a turn suspended by a delay that is not taken in its round (a lost delay, or a delayed turn of the next round) ends before the creature's next turn starts (`InitiativeEntry.TurnEndPending`, `TurnService.OnSuspendedTurnClosing`, raised before the count is reached; `GameManager.RunEndOfTurnEffects`, the end-of-turn block of `NextInitiativeTurn` pulled out, with no dying roll at the close), so concentration, True Strike, a smite, the turn-end conditions and a flier's stall are judged for it (reading (4) revised); a resumed turn re-runs the perception check and the compulsion pass (`GameManager.ResumeActingTurn`; reading (6)); an attack of opportunity made while waiting no longer counts as an action of the turn (`OnDelayedTurnResumed` clears `HasAttackedThisTurn`), a quickened spell does (`DelayRules.HasActedThisTurn`); a named creature that leaves keeps the delayer's chosen place (`PendingDelay.ActBefore`/`ActAtRoundEnd`, `TurnService.FireDelaysBefore`, `FireDelaysAtRoundEnd`; reading (3) revised). Review scenarios: `rules/cb-delay-lost-ends-concentration`, `rules/cb-delay-flier-stalls` and `rules/cb-delay-frightened-while-waiting`, each with its `-ui` pair; `TurnDurationRulesTests` 51 assertions. No member named in this plan was renamed.

#### 16. Ready: the rule (`cb-ready-core`; D1, Q3)

IDs: CMB-029 (Ready part), CMB-273, SPL-047. Behaviour, narrow.

1. Catalog `ready`: a standard action that does not provoke. It stores a `ReadiedAction` on the creature (trigger, action template, 5-foot step allowed if it has not moved this round).
2. **Movement triggers (T1, T4).** They fire at the point that can yield, `ResolveMovementAoOsBeforeStep`, not in a step hook. The AI's path splits only at attack-of-opportunity squares today, so it must also split where a trigger fires. T1 uses the 3D threat test. Both see climbs and dives in place.
3. **Cast and attack triggers (T2, T3).** They fire at the action runner's pre-execute point.
4. Firing makes the creature act just before the trigger's creature (step 15's move operation). Fired in the next round before its own turn, it loses that round's regular turn. The readied action lapses at the creature's next turn (PHB p.160).
5. **Set against a charge** (CMB-273): an `ItemData` flag on the weapons whose PHB entries allow it (verify at step PHB p.116-119 and Table 7-5; spear, longspear, trident and halberd per CMB-273), copied in `ItemDatabase.CloneItem` and `ItemBuilder.CopyBaseProperties`. A readied hit with one against a charging creature deals double damage. `ChargeCore` says who charges; a flier's dive attack counts as a charge (MM p.312), but the game has no diving charge yet (GRID-034).
6. **Readied counterspell** (SPL-047): T2 with the counterspell action. It identifies the spell with Spellcraft (PHB p.170-171) and calls `TryResolveCounterspell`. Spell-like abilities can neither be countered nor used to counter (batch 16 step 15).
7. **Distracting a caster**: a readied attack on T2 resolves before the cast, and the cast core's concentration rule reads its damage.

Tests: a `ReadyRulesTests` suite (trigger matching, initiative moves, lapse, double damage).

#### 17. Ready: the PC menu and the AI (`cb-ready-ui-ai`)

IDs: CMB-029 (narrowed to a note on the swift slot), AI-104 (the readied attack; drawing a bow and retreating stay open), SPL-047 (the AI part). Behaviour, *broad*.

1. The PC Ready panel: pick the action, then the trigger from D1. When a trigger fires for a player-run creature, `CombatPresentation.MarkStop(StopKind.PlayerReaction, actor)` stops the group and the player is asked "Take the readied action?". RAW lets the creature decline. The `CombatPresentationTests` assertion that this stop has no caller is replaced.
2. A counterspell trigger inside the AI's synchronous cast (`RunCastSync`) is the case grouped AI turns S7 flagged. The step builds its wait at the runner's pre-execute point, before `RunCastSync` starts, so the cast core never waits.
3. The AI readies per D3. `TryAIReadyCounterspell` gets its caller; its 30% roll goes, batch 15's spell values decide, and its distance becomes the 3D one. NPCs have no Spellcraft ranks until batch 19 (CHR-067), so for now a monster counters reliably only with dispel magic; the step reports which casters use it.

New scenarios: `rules/cb-ready-attack-on-approach`, `rules/cb-ready-vs-charge-double`, `rules/cb-ready-disrupt-caster`, `rules/cb-readied-counterspell`, `rules/cb-ground-fighter-readies-vs-flier-ai`, `rules/cb-ready-lapses`.

#### 18. Spring Attack and Shot on the Run (`cb-move-attack-move`)

IDs: CMB-023. Behaviour, narrow.

1. Catalog entries `spring-attack` and `shot-on-the-run`: the attack action with movement before and after, the total within speed. Spring Attack needs at least 5 ft of movement both before and after the attack (checked, PHB p.100).
2. Spring Attack draws no attack of opportunity from its target and is barred in heavy armor (checked, PHB p.100).
3. Move the suppression check above `UseAoO` in `ThreatSystem.ExecuteAoO`, so a suppressed attack of opportunity is not spent.
4. Build the split move as one request that can also carry a fly move, priced by `PlanFlight`. Flyby Attack (CMB-309, not in this batch) can then reuse it.
5. The AI uses both per D3.

New scenarios: `rules/cb-spring-attack-no-aoo-from-target`, `rules/cb-spring-attack-heavy-armor-refused`, `rules/cb-shot-on-the-run`.

#### 19. Whirlwind Attack, Manyshot and Stunning Fist (`cb-feat-actions`)

IDs: CMB-022. Behaviour, narrow.

1. **Whirlwind Attack** (checked, PHB p.102): a full attack that gives up the regular attacks for one attack at full base attack bonus against each opponent within reach (3D reach), with no Cleave or haste extras.
2. **Manyshot** (PHB p.97, verify at step): a standard action, two arrows at -4 against one target within 30 ft. Precision damage applies once and only the first arrow can crit; the 3- and 4-arrow tiers (base attack bonus +11 and +16) are built but out of the level 1-8 scope.
3. **Stunning Fist** (checked, PHB p.101): declared before the roll, once a round. A damaged foe makes a Fortitude save (DC 10 + 1/2 character level + Wisdom modifier) or is stunned for 1 round. Uses per day: one per four levels; a monk has its monk level plus one per four other levels. Constructs, oozes, plants, undead, incorporeal creatures and creatures immune to critical hits are immune.
4. Each is a catalog entry for both sides (`PerformWhirlwindAttack` and `PerformManyshotAttack` are routed through them). The AI uses them per D3.

New scenarios: `rules/cb-whirlwind-each-adjacent`, `rules/cb-manyshot-two-arrows`, `rules/cb-stunning-fist-save`, `rules/cb-monk-stunning-fist-ai`.

#### 20. Grapple: starting and joining (`cb-grapple-entry`)

IDs: CMB-260, CMB-294, CMB-121. Behaviour, narrow.

1. A won hold deals unarmed strike damage (CMB-260, PHB p.156).
2. The move into the target's space draws attacks of opportunity from the other threateners. A grappler that cannot move into the space lets go at once (CMB-294).
3. Joining a grapple: the grab succeeds automatically and draws no attack of opportunity from the target; the opposed check remains (CMB-121, PHB p.157). Up to four creatures of the target's size can grapple it: a smaller one counts half, one a size larger counts double, and one two or more sizes larger counts four times.
4. Until joining works, a refused attempt no longer spends the attack, and the AI stops proposing it (the soak shows it every round).

New scenarios: `rules/cb-grapple-hold-damage`, `rules/cb-grapple-entry-provokes-others`, `rules/cb-join-grapple`.

#### 21. Grapple: attacks inside it (`cb-grapple-attacks`)

IDs: CMB-145, CMB-189, CMB-297, CMB-295, CMB-033 (narrowed). Behaviour, narrow.

1. Grapple attacks take -4, not -8 (`GrappleDamageRulesTests` pins -8 and is corrected). A creature holding a weapon can still use its natural weapons (CMB-145).
2. After an Improved Grab takes hold inside a full attack or a pounce, the remaining attacks become grapple attacks for every attacker, as the NPC sequence already does (CMB-189, a parity defect).
3. A ranged attack into a grapple strikes a random grappler (CMB-297, PHB p.151).
4. A grappled caster needs its material component or focus in hand, and cannot cast a spell that needs precise and careful action (Protection from Evil, Magic Circle) (CMB-295, PHB p.156). This needs the grapple's "retrieve a spell component" action, a stub today (CMB-033): the step builds that one action, or grappled casters would lose every spell with a component.

New scenarios: `rules/cb-grapple-attack-minus-four`, `rules/cb-pc-pounce-grab-continues`, `rules/cb-arrow-into-grapple-random`, `rules/cb-grappled-caster-component`.

#### 22. Starting a full-round action (`cb-start-full-round`)

IDs: CMB-278 (ceasing to concentrate as a free action stays open). Behaviour, narrow.

1. A creature limited to one standard action (disabled, staggered, slowed) may start a full-round action with a standard action and finish it the next round (PHB p.142). This covers the heavy crossbow's reload, a coup de grace and a full-round cast. Full attack, charge, run and withdraw are excluded.
2. The pending action is held on the creature, cleared by `ResetForNewCreature` (CRE-046), and is a legal-set entry for the AI.

New scenarios: `rules/cb-staggered-reload-heavy-crossbow`, `rules/cb-slowed-coup-de-grace`.

#### 22b. Awareness at the battle start (`cb-encounter-awareness`; R8, R9, D6-D8, Q5)

IDs: CMB-028 (awareness part). Behaviour, *broad*: no turn changes yet, but the start rolls dice.

1. `EncounterAwareness.Decide(combatants, startSquares)`: a pure, actor-agnostic rule that returns the aware set and one log line per creature (for example "Ogre hears Lidda: Listen 14 against Move Silently 9 + 4"). It reads the step 10b-10c skills, D7's quiet movers, deafness, silence areas, the formian hive mind and the 3D creature distance.
2. `GameManager.StartCombat` calls it once, after placement and before initiative. The result is stored for step 22c.
3. **Harness seam.** A scenario option sets awareness: `awareness=all` (the default for every scenario written before this step, so their hashes hold), `awareness=rule`, or a scripted aware list. Smoke and the soaks use `awareness=rule` from step 22c. The seam lives in `ScenarioHooks`, null outside the harness.

Tests: an `EncounterAwarenessTests` suite (DCs, distance, deafened, silence, hive mind, mindless movers). New scenarios: `rules/cb-awareness-goblins-unheard`, `rules/cb-awareness-plate-party-heard`, `rules/cb-awareness-deafened`.

#### 22c. The surprise round (`cb-surprise-round`; R7)

IDs: CMB-028. Behaviour, *broad*.

1. `TurnService` runs a surprise round when some but not all combatants are aware. Initiative is rolled for everyone at once; the aware creatures act in that order with `ActionEconomy.SingleActionOnly` (a move or standard action, plus free actions), set at the same turn-start point as today's cases; the unaware are skipped and stay flat-footed until their first regular turn. Then round 1 begins.
2. Keep the surprise round as round 0, so round 1 and the scripted `.Turn(actor, round)` numbers stay as they are. The step first checks every reader of the current round (durations, cooldowns, the round caps).
3. Skipped creatures have no turn start (R7): no gaze or aura save, no stall check, no dying roll.
4. Ready (step 16) and Delay (step 15) work in the surprise round under their own rules; so does the existing single-action charge (`ChargeCore`). The minotaur and creatures with uncanny dodge are still unaware, but not flat-footed.
5. The AI's legal set already respects the single-action budget; its pick uses batch 14's scorer. The PC UI shows a "Surprise round" banner and marks unaware PCs as surprised. Grouped AI turns treat the surprise round as a round.
6. Smoke and the three soaks switch to `awareness=rule`. The step reports how often each side gets a surprise round in each soak (Q5).

New scenarios: `rules/cb-surprise-aware-act-single-action`, `rules/cb-no-surprise-when-all-aware`, `rules/cb-surprised-flat-footed-until-turn`, `rules/cb-surprise-charge-at-speed`, `rules/cb-surprise-ready-then-fire`, `rules/cb-formian-hive-awareness`, `rules/cb-minotaur-unaware-not-flat-footed`.

#### 23. Final full regression (`regression-final`)

As step 11, plus:
1. every new action's AI column checked against `AI_ACTION_COVERAGE.md`, and no AI-run pick outside the legal set (batch 14's check);
2. a `group=pair` run over the flier scenarios and this batch's Delay, Ready and surprise scenarios, equal in hash and presentation with grouping on and off.

Smoke and the soaks run with `awareness=rule`, so step 22c sets their new baseline hashes, and every moved hash after it is explained. Record in `docs/TESTING.md` 3.2, including the surprise-round counts, and update CLAUDE.md "Current state".

## 7. Behaviour changes the owner will notice

- **Fights are less swingy.**
  - Paralysis no longer turns every adjacent hit into a critical.
  - Fatigue and blindness no longer double up.
  - Invisible defenders lose a non-RAW +2 AC.
  - Daggers and short swords lose Power Attack damage.
- **Helpless creatures are easier to hit and to catch in a fireball**: their Dexterity counts as 0 for AC and Reflex saves.
- **Ranged attacks get harder** in crowded fights: soft cover (+4) from any creature in between, and shooting into melee is judged by the PHB's engaged rule. A shooter in the air mostly avoids soft cover. Prone archers must stand or switch weapons.
- **Monsters hit closer to the MM.** NPC Weapon Focus and Improved Critical entries start working (the wolf bites at +3). Creatures that hold weapons add their gores and bites.
- **New choices for the player:** Ready, Delay, Run, Tumble, first aid, Spring Attack, Shot on the Run, Whirlwind Attack, Manyshot and Stunning Fist.
- **Empty-handed creatures stop threatening** unless they have Improved Unarmed Strike, a natural weapon or a held touch charge. Their unarmed attacks provoke from armed foes. Monks and natural-weapon creatures holding a bow start threatening.
- **Some battles open with a surprise round.** A small, quiet group (goblins, a lone rogue scout) can catch a noisy one; a party in heavy armor is heard more often. Only the creatures that heard the other side act, with one move or standard action each.
- **Monsters hear and sneak by the MM.** Their Listen, Spot, Hide and Move Silently come from their stat blocks, so finding invisible creatures by ear during a fight also changes odds.

## 8. Issue ledger

**Closed by this batch:**
- CMB: CMB-010, -022, -023, -027, -028, -065, -066, -067, -068, -077, -081, -082, -088, -105, -121, -135, -140, -145, -172, -189, -194, -196, -202 (Q2), -204, -223, -224, -233, -235, -237, -249, -260, -268, -269, -272, -273, -275, -279, -291, -294, -295, -297, -298.
- Other prefixes: GRID-037, CHR-008, CHR-127, SPL-047; TST-057 (filed by the midpoint, step 11; test only, fixed first in step 12).

**Narrowed (the part that stays open):**

| Issue | What stays open |
|---|---|
| CMB-029 | a note that the books define no swift action slot (section 10) |
| CMB-033 | the other two grapple stubs; step 21 builds "retrieve a spell component" |
| CMB-238 | squeezing, kneeling, the double weapon row |
| CMB-278 | ceasing to concentrate on a spell as a free action |
| CMB-306 | the other environment dangers (nonlethal first die, Jump, water, falling objects, heat and the rest) |
| GRID-009 | line of sight (batch 17), Wall of Fire's opacity included |
| CHR-022 | Leadership, Improved Counterspell |
| CHR-067 | the other MM skills (batch 19) |
| CHR-190 | the skill entries other than first aid (treat poison, treat disease, long-term care, Intimidate, Knowledge, Hide, Climb, Swim, Jump, Search); narrowed by step 12 |
| AI-044 | the cornered creature's attack and the choice to retreat (batch 18) |
| AI-104 | drawing a bow against a flier, retreating |

**Touched but left open on purpose:** CMB-234 (pinned counted twice on weapon attacks; step 7 must not copy it), GRID-034 (no diving charge), CMB-309 (Flyby Attack; step 18 leaves it a reusable request).

## 9. Risks

- **Re-entrancy.** A readied action fires inside another creature's action. Turns already advance re-entrantly (CORE-012), and run-ahead holds groups. Mitigation: every trigger fires at one yieldable point (R4) through the action runner, never from inside `RunCastSync`. Every readied action's resolution is a scenario.
- **Decision time.** Line and cover tests on every AI candidate (steps 9-10). Mitigation: the `HasBlockers` early exit, a per-turn cache, and the decision timer checked at each step. Soft cover has no such early exit, because any creature can give it.
- **Many moved hashes** in stage 1 (broad steps). Each is explained with `ScenarioTraceDiff`, as in earlier batches.
- **The feat refactor** (step 4) touches every `HasFeat` caller's assumptions about weapon feats. It keeps the name set, adds parameters beside it and greps the tests first (TST-006).
- **Elevation seams.** Batch 16's flat and 3D helpers exist side by side. A step that picks the flat one works on the ground and fails for fliers. Mitigation: the house rule in section 6, and flier scenarios in steps 9, 10, 13, 14 and 17.
- **The surprise round moves every scenario's round count.** Mitigation: the harness defaults to `awareness=all` for every scenario written before step 22b (their hashes hold). Smoke and the soaks switch to the rule once, in step 22c, which explains the moved hashes and sets the new baseline.
- **Data volume** (steps 10b-10c): four skills for 231 creatures, plus the dragons and the NPC rows. Mitigation: split in two, and a golden suite against the MM's printed totals, so a wrong rank shows as a failing row with its page.
- **Balance of the start.** If the soaks show surprise rounds far more or less often than expected, step 22c reports the counts and stops for the owner rather than tuning anything; Q5's alternatives are the fallback.

## 10. Not in scope

- **Sight at the battle start** (D8): Spot against Hide, light, darkvision and concealment at contact. Batch 17 adds them on top of step 22b.
- **The other MM skills** (CHR-067 rest): batch 19.
- **Declining an attack of opportunity** (Q4; CMB-287).
- **Mounted combat** (CMB-031): nobody can be mounted; it needs mounts, Ride and its own batch.
- **The swift action slot** (the rest of CMB-029). The PHB and DMG define no swift action; a quickened spell is a free action, once a round (checked, PHB p.98).
- **Squeezing and kneeling** (the rest of CMB-238): the arena has no narrow spaces, and kneeling is not used in levels 1-8.
- **Other maneuver detail:** charge (CMB-258), disarm (CMB-259, CMB-285), sunder (CMB-139, CMB-261), maneuver attacks of opportunity (CMB-083), trip weapons (CMB-188), feint (CMB-177, CMB-293), aid another (CMB-284). A follow-up maneuver batch.
- **Pinned penalties on weapon attacks** (CMB-234): the same maneuver batch.
- **MM-specific attack rules:** natural touch attacks (CMB-215), incorporeal attacks (CMB-217, CMB-218), natural weapons against DR/magic (CMB-220), reach beyond size (CMB-221), Flyby Attack (CMB-309). These belong with the MM specials work.
- **Two faults batch 16 filed:** a second source of a condition replacing the first (CMB-310), and sneak attack ignoring concealment that depends on the attacker (CMB-311; batch 17's sight rules are its natural place).
- **Two-weapon fighting with a double weapon** (ITM-152).

## 11. Size

27 steps: 25 build steps and two full regressions. The largest are steps 4 (feat parameters), 9-10 (line of effect and cover), 10b-10c (monster skill data), 16-17 (Ready), 20-21 (grapple) and 22c (the surprise round). By batch 13's rate, roughly 30-36% of a week's usage on Opus. This is an estimate; the three soaks at each regression add to it. The additions since the draft are small and stay inside it.

**Cut line**, if the batch must be smaller (steps 10b, 10c, 22b and 22c are the owner's request and are never cut):
1. Step 22 first.
2. Then steps 20-21 (grapple) to the maneuver batch.
3. Then step 19.

Stage 1 alone (steps 1-11) is about half.

## 12. Not verified

- Nothing here was run in Play mode. The code claims were read and grepped at 9b1cedfb.
- The pages marked "verify at step" were not re-read: PHB p.75-76 (first aid), p.79 (Move Silently), p.97 (Manyshot) and p.116-119 with Table 7-5 (weapons set against a charge).
- The size estimate uses batch 13's rate, not a measurement of this batch.
