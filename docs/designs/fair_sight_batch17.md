# Batch 17: fair sight

> Status (2026-12-26): **PAUSED after step 22d by the owner's word of 2026-12-26, at the second safe place to stop; not closed. Steps 23, 24 and 25 are parked. Open information stays the default; the "Info" button or Ctrl+L shows the fair view as a preview. The next work is the main gameplay loop.** The closing run of 2026-12-26 on ba54d0bc (`docs/TESTING.md` 3.2) passed whole: 0 Fail, no hash moved. **To resume:** start at step 23, or at step 24 with step 23 cut on the owner's word; take that run, or the last full set after it, as the hash baseline; check first what later work changed in the members this plan names. **Stage 1, the rules of sight, is built and its midpoint regression (step 12, on c903f7c5) passed whole; of stage 2, steps 13 to 22d are built. Built: steps 1 (senses as data), 2 (one sight rule), 3 (who is seen, in two parts, the second its item 6, invisibility), 3b (precision, lost Dexterity and Blind-Fight), 4 (what blocks the view), 4b (moving in fog), 5 (light, and the dark), 5b (torches and light spells), 6 (noticing the unseen), 6b (four hidden monsters, and who may be attacked), 7 (the other senses, true seeing and daylight), 7b (calling out a square), 8 (attacking a square: the rules and the AI), 8b (attacking a square: the player's click), 9 (groping, a second look, and rays and maneuvers at a square), 10 (the battle start), 13 (the provider learns to answer), 13b (every number has an observer, and the truth probe's first work list for steps 17 to 21), 14 (memory and witnesses), 15 (one decision, one set of answers), 15b (the fair provider; the default is still open information) 16 (the party's map: the owner can switch fair information on with the Info button or Ctrl+L, as a preview), 17 (who is there: every AI choice goes by the creatures its own creature knows of), 17b (the first fair fights and their baseline), 18 (where to go: every move, range and height goes by the square where its creature has the other), 19 (whom to fight: every target score goes by what its creature knows of the other), 20 (which spell: every choice of a spell goes by what its caster knows of its target), 20b (maneuvers, breaths, gazes and sounds go by what their creature knows of the other), 21 (where to aim: every area, breath and ram is aimed at the squares where its creature has the others), 22 (what the player can pick: under fair information lists, highlights, previews and warnings show what the acting character knows), 22b and 22c (the numbers in the combat log) and 22d (the names in it).** Re-anchored on **d1b711af** (2026-12-23) by the launch check. What moved since the last anchor b9926266: one commit of game code, d1b711af (one path search answers every square of a move choice, AI-019), which steps 3, 4, 4b, 5, 7 and 18 now name; and one commit of issue entries, 9f0628c0, which split CHR-190 and showed gaps in steps 6, 9, 10, 22d and 23 ("Not verified" lists every part that the launch check changed). Every member, file, issue id, suite and scenario filter that the plan names was looked up at d1b711af, and the counts marked "at b9926266" are the same there. Earlier on that day the plan was corrected against the books and the twelve groups of rules fixes built since a786226c; its other code claims are from f4ab1af5 (2026-12-18 and 2026-12-19). Every owner question is answered (2026-12-19: every default applies). Combat basics (`docs/designs/combat_basics.md`) is closed; the plan uses its steps 1, 2, 7, 9, 10, 10b, 10c, 13, 16-19 and 22b-22d, named below by their built members. No other rules fix is assumed: where a step builds part of an open issue, it names the issue.

Books are cited by printed page (PDF page = printed + 1) and never quoted at length. Paths are under `Assets/Scripts/` unless they start with `docs/`. "CB 9" means step 9 of the combat basics plan.

## Summary

**Goal.** A creature acts on what it can perceive, remember and work out, and on nothing else. The same rules serve player characters and monsters. Today the AI already respects sight when it picks a target, but it reads every creature's true hit points, armor class and saves, and often its true square. The player's screen shows the same facts about enemies.

**Results, in two stages:**

- **Stage 1 (steps 1-10, midpoint regression 12): the rules of sight.** They change play for everyone, whatever the later setting says.
  1. One sight rule answers "does A see B?" for attacks, spells, gazes, sneak attacks and the AI.
  2. Fog, sleet, magical darkness and Wall of Fire hide creatures by the book, and fog slows movement and bars the 5-foot step.
  3. Every creature has its senses as data: darkvision, low-light vision, blindsight, blindsense, tremorsense and scent.
  4. Light exists as a rule. Random fights stay lit, as today (Q1).
  5. Unseen creatures are found by Listen, Spot, being struck, groping, scent or an ally's call. You attack a square, not a creature you cannot see.
  6. Four monsters that the books make hard to see become so: the phantom fungus, the invisible stalker, the hellcat and the shadow mastiff.
- **Stage 2 (steps 13-24, final regression 25): knowledge.** A new setting, **fair information**, limits the AI and the party's screen to what each side knows. Earlier plans called it "Rules mode".
  1. The AI asks one provider what its creature knows: who is there, where, and how tough they seem.
  2. The party's screen shows what the party perceives. Hidden numbers disappear from panels, tooltips and the log.
  3. A button and Ctrl+L switch between fair and open information. Open shows and tells everything, as the game does today.

**The one knowledge rule.** The setting chooses what a creature (or the player) is *told*. It never changes a die roll, a legality check, a modifier or a duration. A fair fight and an open fight in which everyone makes the same choices produce the same results.

**Re-scoped from earlier outlines:**

- **Monster Knowledge, Spellcraft and Sense Motive ranks stay in batch 19**, with the other MM skills (CHR-067). Every tracked document already says so. Step 23 uses the ranks that player characters and the sample NPCs have.
- **Hiding during a fight is out** (CHR-256 keeps it): sneaking, sniping and the Bluff diversion need a party button, AI use and the stances of batch 18. Spot against Hide and the special senses at the start of a battle are in (step 10), because CB's D8 and CMB-028 hand them to this batch.
- **Nothing CB builds is built again:** line of effect and cover (CB 9-10), the monsters' Listen, Spot, Hide and Move Silently (CB 10b-10c), and awareness by hearing, shared within a side, with the surprise round (CB 22b-22d). Two parts of it are corrected: the line walk under line of effect (GRID-055, GRID-056; step 4), and creatures that wait without a sound are no longer heard at the start (DR35; step 10).

**Launch prerequisites:**

1. The combat basics batch closed, with its final regression (CB 23) recorded in `docs/TESTING.md` 3.2. Met on 2026-12-21 (a786226c).
2. This plan checked against the launch commit. Done on 2026-12-23 at d1b711af.
3. A clean master equal to origin/master.
4. Unity 6000.4.0f1 open on this project only, with the Unity MCP reporting `Application.dataPath` = `F:/DNDPrototype/Assets`.
5. `Library/Bee` present, and the compile check at 0 errors and the warning baseline of that day (467 at d1b711af).
6. The owner's go-ahead. The questions are answered (Q1-Q5).

**Hash baseline.** The runs on the code of d1b711af of 2026-12-23 (`docs/TESTING.md` 3.2, "Launch baseline of batch 17"):

- `rules/*` seeds 1-5: run 20261223-221341, 5870 jobs, 0 Fail; `smoke/*`: run 20261223-223036, 15 Pass;
- the random soak: batch 20261223-225510; the caster soak: batch 20261223-225846; the specials soak: batch 20261223-230314. They replay the soaks taken with that commit (20261223-223055, -223409 and -223823) on a quiet machine, every hash equal;
- the `group=pair` flier run: batch 20261223-224817, 1040 jobs, 0 Fail, grouping on and off equal in every pair;
- static passes: 20261224T031128Z-edit and 20261224T031223Z-play, both OK.

All of these hashes equal those of the full run on b9926266. Smoke and the soaks pin `awareness=rule`, the shared rule of CB 22d. Decision time: see "Step classes".

### What this batch takes from combat basics

| CB step | What was built (members checked at b9926266) | Used by |
|---|---|---|
| 1 | A blinded creature still threatens and flanks, and makes no attack of opportunity: the Blinded row keeps `PreventsAoO` (R1; corrected at the step, RULES_COVERAGE 4.1, 2026-12-19). One "can threaten" predicate, `ThreatSystem.CanThreatenAnything` and `ConditionsPreventThreatening`. Invisibility gives no AC bonus. | 3, 3b, 8 |
| 2 | The final weapon terms. | 8, 20b |
| 7 | One touch attack rule, `Combat/Core/TouchAttackRules.cs`: `Attack`, `ArmorClass`, `MissesByConcealment` (the target's concealment or a blinded attacker's 50%, whichever is higher) and `MissesByAttackerBlink`. `UnseenAttacker.Capture` keeps an unseen attacker's +2 and the defender's lost Dexterity when its invisibility ends at the touch. `SpellCaster.TouchAttackMissesByConcealment` forwards to the rule. | 3, 3b, 9, 20b |
| 9 | `Spell/AreaEffects/CreatureLineOfEffect.cs`: corner lines on the ground, the middle line aloft, a touched edge passes, answers cached and cleared at every turn start. Step 4 corrected the touched edge (GRID-055) and the single middle line (GRID-056), for effect and sight alike. The line walk `IsLineBlocked` and the `Space` struct are public. `HasGazeLine` lets a gaze pass a Wall of Force (`IGazeTransparentBlocker`). Wall of Fire blocks nothing and kept its flat 20% miss chance until step 4. | 4, 8 |
| 10 | `Combat/Core/CoverRules.cs` (`CoverKind`, `AgainstAttack`, `HasReflexCover`, `BlocksAttackOfOpportunity`), `ShootingIntoMeleeRules`, and the AI fact `FactKey.CoverFromObserver`. `CoverRules.WallCover` gave an aloft pair no cover from a wall at all (GRID-056, fixed at step 4). | 4, 10, 19 |
| 10b, 10c | `NPCDefinition.SkillRanks`, `RacialSkillBonuses` and `ConditionalSkillBonuses`, filled from `Character/Creatures/MonsterSkillData.cs` for every in-scope creature and dragon by `NpcSkillRules.ApplyFromDefinition` (but not for the human commoner and the human and half-orc warriors: CRE-485). A conditional bonus carries a tag from `SkillBonusConditions` and sits on `CharacterStats.ConditionalSkillBonuses`, which no total reads yet; a check that knows its condition applies it under `NpcSkillRules.ConditionalLedgerSource`. | 1, 6, 10 |
| 13 | The run, `Combat/Core/RunRules.cs`: refused while blinded (`StartRefusal`) and on or across the four fog and cloud zones and Sleet Storm (`IsSightObscuredAt`, over the zones' `SightEffect` since step 4). | 4, 4b, 5, 7 |
| 16, 17 | Ready, `Combat/Core/ReadyRules.cs` and `Combat/Actions/Executors/GameManager.ReadyAction.cs`: four triggers matched on true positions and actions, and a readied counterspell whose Spellcraft check is made in `DispelMagicService.TryResolveCounterspell`. The AI's choice is `AI/AiReadyChoice.cs`. | 8, 17, 23 |
| 18, 19 | Spring Attack and Shot on the Run (`MoveAttackMoveRules`, `AI/AiMoveAttackMoveChoice.cs`); Whirlwind Attack and Manyshot (`Combat/Core/FeatAttackRules.cs`, `AI/AiFeatAttackChoice.cs`). Whirlwind attacks every enemy in reach (`WhirlwindAttackRules.Targets`). | 8, 17 |
| 22b | `Combat/Core/EncounterAwareness.cs`: `Decide(combatants, check)`, called once by `GameManager.StartCombat` (`DecideBattleStartAwareness`), the result kept in `GameManager.BattleStartAwareness`. Its hearing helpers: `CannotHear`, `InaudibleReason`, `MovesQuietly`, `DistanceFeet`, `DistanceDcModifier`. The harness option `awareness=` (`all` or `rule`). The special senses are left out (CMB-028). | 6, 7b, 10 |
| 22c | The surprise round as round 0: `TurnService.StartCombat` with an `isAware` predicate, `IsSurprised`, `IsSurpriseRound`, `GameManager.IsSurpriseRoundTurnOf`. Every combatant is flat-footed until its first turn, a surprise-round turn included, and the unaware roll initiative when the surprise round ends (both since 2026-12-23). The soaks count surprise rounds (`surpriseParty`, `surpriseEnemy`). | 7b, 10, 17b, 24 |
| 22d | Awareness shared within a side, step 4 of `EncounterAwareness.Decide` (`ShareWithinSides`): after each creature's own hearing and the formian hive mind, a creature aware by its own hearing (`AwarenessReason.Heard`, found by `FirstAwareAlly`, which only accepts that reason) warns every other creature of its side that `CanBeWarned` (not unconscious or magically asleep; no sense condition bars a warning). A warned creature's reason is `AwarenessReason.Warned`, and `AwarenessEntry.OwnReason` keeps its own hearing's. The warning rolls no dice, gives the other side no Listen check and names no square. A scripted list (`FromList`) is not shared. A surprise round now comes only when exactly one side heard the other. | 7b, 10, 17b, 24 |
| Follow-up | `TestHelpers.ReleaseFromGrid`, used by `TestHelpers.Cleanup` and the new `TestHelpers.DestroyCharacters`, frees a destroyed test creature's grid cells (the TST-058 fix); the runner-level sweep is not built (TST-061). | every new static suite destroys its creatures through `TestHelpers` |

Combat basics is closed. Steps 6 and 10 cannot run without CB 10b-10c and 22b-22d. The rules fixes of 2026-12-23 changed these members that the plan touches:

- **The surprise round:** its turn ends the flat-footed state (`ConditionService.OnTurnStart`), and the unaware roll initiative after it (`TurnService.RollInitiativeForSurprised`).
- **Zones:** a zone holds a creature by any square of its space (`PersistentAreaEffect.IsCharacterInArea`). `IsWholeSpaceInArea` and `SightObscuringMissChance`, the clouds' one distance test (F12), are gone since step 4: `SightZones` answers both.
- **Areas and moves:** cones and lines take the squares the books draw, a stopped move ends in a legal space (`GameManager.EndMoveInLegalSpace`), and a swarm harms everyone in its space (`SwarmRules`).
- **The AI's second move** (`AIService.TrySecondApproach`): one more AI choice that must ask what its creature knows.

**The faster choice of moves (d1b711af, no result changed).** One search now answers every square that a decision weighs:

- `Grid/PathSearch.cs`: `PathSearch` (the path search over one mover's board) and `MoveSearch` (paths with their opportunity attacks), opened by `GameManager.OpenMoveSearch` or `MovementService.OpenMoveSearch`. `MovementService.FindPath` opens one for a single path. `PathSearch` keeps "costs double" as one bit for each square, and `SquareGridUtils.StepCost` takes it as a yes or no (step 4b makes it a factor).
- `ThreatSystem.PathThreats`: what the mover's enemies threaten along its paths, with three kept answers for each enemy: its threatened squares, whether the mover sees it (`Seen`, for a withdraw), and whether line of effect or cover stops its strike (`IsStopped`). `ThreatSystem.AnalyzePathForAoOs` is one use of it.
- `PersistentAreaEffect.BarsSteps`: the one test whether a zone can bar a step at all (`MovementTerrain.AnyStepBarrier`).
- **The rule for every step:** open one search inside one decision that runs without a pause, and drop it before any move, action or coroutine step, because its answers are true only while nothing on the board changes. Sight follows the same pattern: one answer for each decision, never a path search or a sight walk for every candidate square where one serves.
- `Tests.Grid.PathSearchTests` compares it with a copy of the plain search and of the plain threat analysis. Both sides ask the live barrier, sight, line of effect and cover tests, so a change inside those (steps 3, 4, 7) needs no change of the copy, and none may be made to silence a difference. The copy changes only with the search's own arithmetic (step 4b's cost) or with the rule for what provokes.

### The battle start under combat basics' shared rule

The owner answered combat basics' surprise-round question on 2026-12-21: "share awareness". CB 22d builds it: each creature's hearing is rolled as in CB 22b, then a creature that heard the other side warns every conscious ally. A surprise round now comes only when exactly one side heard the other: at the launch that is 20 of 50 random soak battles, 17 of 49 caster battles and 16 of 48 specials battles, never with both sides acting. What this means for the plan:

| Place | Settled |
|---|---|
| Hash baseline | the launch runs of 2026-12-23, with `awareness=rule` the shared rule (see "Hash baseline") |
| Step 7b and DR12 | every creature is flat-footed until its first turn, and an aware one's surprise-round turn ends the state (PHB p.133; changed 2026-12-23), so an aware creature may call at the end of that turn; the unaware cannot call before their turn in round 1; the start warning tells allies that the other side is there, not where it stands (DR34) |
| Step 10, item 1 | scent and tremorsense add awareness (DR30), and that awareness is shared within the side like hearing (DR34): the warner test of CB 22d (`FirstAwareAlly` with `AwarenessReason.Heard`) and the hive mind's test widen to any reason from the creature's own senses |
| Step 10, item 2 | Spot against Hide at contact decides who is seen when the fight begins, not who is aware (CB D6). Sight at contact adds no awareness, so there is nothing to share; a square seen at contact reaches allies only by a call (DR12), an aware creature's surprise-round turn at the earliest. The one exception is DR35: a creature that waits without a sound is noticed by Spot, and that does give awareness |
| Steps 17b and 24 | fair and open fights are compared under the shared rule; the first fair baseline is taken once, at step 17b |

Where the books speak: DMG p.22 lets Spot checks, Listen checks, sight ranges "and so on" decide awareness, which supports scent and tremorsense (DR30) and the Spot checks of DR35; the lookout of DMG p.23 sees the party and warns his comrades, and a formian aware of a danger makes its group aware (MM p.108), so a warning does not depend on the sense that noticed. How a warning is given and what it carries is not in the books: CB 22d's delegated details (RULES_COVERAGE 4.1, 2026-12-21) and DR34 cover it. Step 6 reuses CB 22b's hearing helpers, not its rule; 22d left them unchanged.

### Findings (verified 2026-12-18 and 2026-12-19 at 9b1cedfb)

Counts are greps or scripts over the source with comments removed, so treat them as close, not exact. Those marked "at b9926266" were taken again on 2026-12-23, and are the same at the launch commit d1b711af.

**The knowledge layer**

- **F1. The seam exists and always tells the truth.** `AI/Knowledge/KnowledgeService.cs` holds a settable static `Provider`; the only one is `OmniscientKnowledgeProvider`. `ViewOf(observer, subject)` returns an `ITargetView` of facts (`FactKey`), each with a `KnowledgeLevel`. The personality considerations read only this view and score an unknown fact as 0, so they already work with a provider that hides facts.
- **F2. `AI/Valuation/TargetNumbers.cs` is the second half of the seam** (450 lines). Batches 14-16 routed most number reads of the AI's valuation code through it: 143 calls in 14 files at b9926266. Most of its members take only the target, not the observer.
- **F3. About 300 reads bypass both.** A script over the AI's core files counted 307 direct reads (at f4ab1af5, not taken again) of another creature: 108 positions, 63 hit point and wound reads, 10 armor classes, 20 saves and defenses, 46 class, feat or gear reads, 54 conditions and 6 types. The largest are `Services/AIService.cs` (82), the 20 profile files (76) and `AI/AISpellcastingStrategist.cs` (43).
- **F4. The AI gets its list of creatures mostly in one place.** `GameManager.GetAllCharactersForAI` is called 93 times from 41 files outside the tests at b9926266. At least sixteen AI choices take the full list another way, through `GetAllCharacters()`:

  | Choice | Place |
  |---|---|
  | the summon's target, the adaptive full attack's next target and its 5-foot step, Improved Grab, coup de grace | `_Core/GameManager.NPCTurns.cs` (the last one's targets: `Combat/Maneuvers/StandardManeuvers.cs`) |
  | Cleave's target | `_Core/GameManager.AttackResolved.cs` |
  | the creature to flee from (`GetClosestAliveEnemyToForAI`), rage | `_Core/GameManager.cs` |
  | renewing a pin | `Combat/Maneuvers/GrappleSystem.cs` |
  | wild shape form, lay on hands, bardic music, turn undead | `Combat/Special/` (`WildShapeSystem`, `LayOnHandsSystem`, `BardicMusicSystem`, `TurnUndeadSystem`) |
  | the directed sphere's target | `Spell/Special/GameManager_FlamingSphere.cs` |
  | the square of a summoned creature, the Dimension Door escape | `Spell/Resolution/GameManager.CastDeciders.cs`, `GameManager_Spells_D.cs` |

  The bombardier beetle's spray aim (`_Core/GameManager.AttackedReactions.cs`) is one more, if it counts as a choice.
- **F5. Decisions are already timed, unevenly.** `AiDecisionTimer.Open` is called at 39 places outside the tests at b9926266. 14 of them time single terms inside `AI/Personality/AiBlend.cs`, the choices of F4 have none, and the timer does nothing in a release build.
- **F6. A lint guards the layer, over two folders.** `Tests/AI/OmniscienceLintTests.cs` reads `AI/Personality` and `AI/Valuation` only, and only for variables named like a target. It misses the rest of the AI, and a foe passed as `attacker` (AI-092). *(Widened at step 13; AI-092 closed at step 13b.)*
- **F7. Handing over a "known creature" type instead would cost far more.** A scan of the same AI files finds about 960 calls that pass a creature to another function, through about 490 function names (a textual upper bound). Each would need a decision. This is why the plan widens the provider instead (DC1).

**What the AI already respects**

- **F8. Target choice is almost fair about sight today.** `AIService.SelectBestTarget` puts seen enemies first, then those with a last-known square, and drops the rest. With nobody left, the creature searches last-known squares. `TargetNumbers.BelievedSquareOf` (batch 16 step 8b) does the same for aiming. These reads stay in both settings, with one repair: `LastKnownPositionTracker.IsPinpointedThisRound` goes false as soon as the unseen creature leaves the square, which tells the AI and the player that it moved (step 6, done). What is not fair is everything after the choice: movement, numbers, areas and the choices of F4.

**Sight rules today**

- **F9. Two different tests answer "can A see B?"** Both are in `Character/Controller/CharacterController.cs`.
  - `CanSee` asks whether the miss chance is under 50%. So incorporeal, displaced and blinking creatures count as unseen: the AI treats them as hidden and spells cannot target them (CMB-078). A blinded creature still "sees" everyone. It has 17 production callers.
  - `CanVisuallyPerceive` is a real sight test, written for withdraw (batch 12) and used since by gazes, auras, Cleave and bardic music. It knows blindness, invisibility, outlines, fog and Hide from Undead.
- **F10. The miss chance is computed with options.** `GetMissChanceCore` takes ranged or melee, "if outlined by Faerie Fire", "without magical darkness", and may have no attacker at all. It counts a blinded attacker's own 50% elsewhere, in the attack. Any one sight rule must carry those options.
- **F11. The sneak attack gate tests concealment without naming the attacker** (CMB-311). It ignores a blinded rogue (CMB-302) and darkness between the two, and refuses a rogue with See Invisibility. Favored enemy damage ignores invisibility and incorporeality (CRE-300). Fixed in step 3b.
- **F12. Obscuring zones disagree with the book.** Its first three points are fixed in step 4, its fog and Solid Fog movement in step 4b.
  - The five cloud effects share one distance test, `PersistentAreaEffect.SightObscuringMissChance`: 20% within 5 feet or when only part of the target is inside, otherwise 50%. But an attack asks it only for Obscuring Mist and Fog Cloud (`EvaluateEffectMissChanceAgainstAttacker`). Solid Fog, Stinking Cloud and Sleet Storm give a flat 20% at any distance.
  - Wall of Fire gives 20%, where the book makes it opaque.
  - `DarknessAreaEffect.GetAttackConcealmentMissChance` also gives 20% when only the attacker's own square is dark, and measures from anchor square to anchor square (CMB-374).
  - (Fixed in step 4b.) No fog slows movement (CHR-183) or bars the 5-foot step (GRID-039). Solid Fog halves the speed instead of setting 5 feet (SPL-208), and its bar on ranged weapon attacks (`SolidFogAreaEffect.BlocksRangedAttack`) has no caller (SPL-469). Solid Fog and Sleet Storm bar a charge line.
- **F13. Ordinary light does not exist.** `provides_light` on the torch is read by nothing. The only light rules are the Darkness, Deeper Darkness and Daylight zones (batch 16 step 8b).
- **F14. Senses are scattered.** Darkvision and scent have fields on `CharacterStats`, fed by race, goggles and templates; a monster's own darkvision and low-light vision are text only (CRE-480). Blindsight, blindsense, tremorsense and the mastiff's and hellcat's abilities are text or unread tags (CRE-292, CRE-308). Compared with the MM type rules, 27 creatures lacked darkvision and 60 lacked low-light vision before the creature data was corrected on 2026-12-23. Recounted at step 1 from the entries' text and tags, 2 of the in-scope creatures still lacked darkvision (the darkmantle and the lemure) and 19 low-light vision (snakes, bears and bats among them); as data every one of them lacked both, and since step 1 none does. True Seeing grants only the sight of invisible creatures (SPL-131). The erinyes' constant true seeing and the devils' sight in darkness do nothing (CRE-357).
- **F15. Finding the unseen is thin.** `PerceptionRules.ProcessTurnStart` rolls one Listen check at DC 20, and only for creatures the observer had already seen (CMB-182, CMB-183). Success always gives the exact square. Spot is rolled in one case only: by a creature with See Invisibility, against Hide. Being struck, groping and calls between allies do not exist (CMB-303). *Done at steps 6 and 7b but for groping (step 9).*
- **F16. The one position store has many writers.** `AI/LastKnownPositionTracker.cs` is a component on every creature. It is written at turn start, from three places inside AI choice code, by the attack itself (`TryResolveLastKnownPositionAutoMiss`), when a caster vanishes (`_Core/GameManager.cs`), and by the AI's miss counter (`GameManager.NPCTurns.cs`). The attack reads the store to decide an automatic miss, so a rule depends on what the AI happened to ask. *Fixed at step 6.*
- **F17. An attack on an unseen creature prints its true square** in the combat log, and the AI recognises that miss by its wording.

**The player's side**

- **F18. The screen shows the truth.** The hover tooltip prints any creature's state, conditions, challenge rating and special abilities (UI-054). Enemy panels show hit points. Invisible enemies keep a token.
- **F19. Numbers leak from many lines.** Outside the tests, about 261 lines in 92 files print an AC, a DC or spell resistance, and about 76 print hit points. About 1,617 calls in 119 files write to the log (at b9926266). Creature names are not unique: three celestial dogs from one summon share a name.
- **F20. One funnel carries the combat log.** `CombatUI.ShowCombatLog` first calls the harness hook `ScenarioHooks.CombatLog`, then queues or applies the line. `Tests/UI/CombatPresentationTests.cs` pins that first statement. The harness hashes the text with `<...>` tags stripped (`ScenarioTrace.TagRegex`). A filter placed after the hook therefore cannot move a hash. The log draws rich text (`CombatLogPanel`, `supportRichText`): it knows colour and bold tags, but not `<link>`. So a filter must remove the link tags, and only those, before the line is drawn.
- **F21. Grouped AI turns play back later than they resolve.** Everything the screen shows must be decided when the rules run, as the token pictures already are, and never when the picture is drawn.
- **F22. Settings live in `_Core/GameSettings.cs`** and last for the session. "Group AI turns" is the pattern to copy: a field, a button on the log's title bar, a hotkey in `Utilities/DebugCommands.cs`, and a harness option in `ScenarioRunner`. Ctrl+I is not free: `Services/InputService.cs` opens the inventory on I without checking Ctrl. L is unused.

**Encounters and method**

- **F23. Most random fights need no light.** From `Assets/StreamingAssets/dungeon_encounters.csv`, weighted by the d% roll, the share of encounters with at least one enemy that cannot see in the dark is 18%, 29%, 18%, 5%, 19%, 19%, 12% and 8% at dungeon levels 1 to 8. The average is about 16%. The sort used type rules and spot-checked MM entries. The encounter rows and the creature data were corrected since, and the sort took dungeon animals as blind in the dark, which DR36 changes. **Recounted from the data at step 1 (2026-12-23, `CreatureSensesTests`): 2%, 10%, 11%, 2%, 8%, 12%, 10% and 8%, about 8% on average.** Without the dungeon animals' darkvision the data gives this finding's first numbers again (18, 29, 18, 5, 19, 19, 12, 8). The first numbers were the ground for Q1: a rule that lights a fight only when an enemy needs light would leave about 5 of 6 random fights dark (by the recount, more than 9 of 10).
- **F24. The harness can prove a refactor.** A job's hash covers its whole event trace, including the log text. One random stream is seeded per job. So a step that changes no choice, no die and no line gives equal hashes, and one that does shows where.

## Rules decisions (explicit RAW)

Rules are in our own words. The step that applies a reading records it in `docs/systems/RULES_COVERAGE.md` 4.1.

- **R1. Concealment** (PHB p.152).
  - Concealment gives a 20% miss chance. Total concealment means the attacker cannot see the target: it may attack a square it thinks the target occupies, at a 50% miss chance.
  - Ranged attack: the attacker picks a corner of its square. The target has concealment if any line from that corner to a corner of the target's square passes through a concealing square or edge.
  - Melee against an adjacent target: concealment only if the target's whole space is inside the concealing effect. Melee at longer reach uses the ranged rule.
  - Concealment sources do not add up. Nobody makes an attack of opportunity against a creature with total concealment, even knowing its square. To a blinded creature every opponent has total concealment (DMG p.300), so it makes none. It still threatens.
  - Darkness and shadow give no concealment against a creature with darkvision.
  - What cancels a miss chance: True Strike cancels that of a concealed target (PHB p.296), and with it that of total concealment and of the attacker's own blindness (PHB p.152, DMG p.300). Improved Precise Shot ignores anything less than total concealment (PHB p.96).
  - The sources that do not hide the creature (DR16, DR40) answer two separate questions. If several apply, the highest one left is rolled.

    | Source | Bars a sneak attack | Cancelled by True Strike |
    |---|---|---|
    | Displacement, the cloak of displacement | yes, unless seen through or outlined (R13) | yes (PHB p.152) |
    | Blink | yes, 50% | no, the target is ethereal (PHB p.206; CMB-337) |
    | Blink, the attacker sees the invisible | no | no: its 20% stays (PHB p.206) |
    | Blink, the attacker can only strike the ethereal | yes, 20% | yes: the page calls this 20% concealment (PHB p.206) |
    | Blink, the attacker both sees the invisible and strikes the ethereal | no | no miss chance at all (PHB p.206; a ghost should count as such an attacker: CMB-436) |
    | Entropic Shield | no (DR40) | no (DR40) |
    | Incorporeal | its own immunity does (DMG p.295) | no (MM p.310; CMB-337) |

  - A gazer that has concealment (20%) from a looker is met without a save that often. This is rolled apart from averting the eyes (DMG p.294). A looker from which the gazer has total concealment meets no gaze and rolls nothing (DR41).
- **R2. Line of sight and line of effect** (PHB p.310, p.176). A has line of sight to B if any line from any point of A's space to any point of B's is clear. A line that touches a blocking square is not clear. It works both ways. A blind viewer has none, nor does anyone to an invisible target. Line of effect is the same test without the limits of vision: a solid barrier stops it, fog, darkness and invisibility do not. The shared line walk passed a touched edge and used one line aloft; step 4 corrected it once for both (GRID-055, GRID-056). Cover keeps its own corner test (PHB p.150-151). This test and R1's are opposites: one clear line is enough to see, and one crossed line is enough to conceal. They need separate code.
- **R3. Light** (PHB p.164-165).
  - Bright light: everyone sees. Shadowy illumination: concealment, and a creature may hide. Darkness: creatures without darkvision are in effect blinded.
  - Low-light vision doubles the radius of light sources. Dragons see twice as well as humans in normal light and four times as well in shadowy light, and have darkvision 120 feet (MM p.69). A giant owl sees five times as far as a human in dim light (MM p.205).
  - A light carried by an invisible creature still shines (PHB p.245, DMG p.296). Its bearer stays unseen.
- **R4. Blinded by darkness** (DMG p.302). Such a creature:
  - loses precision damage (sneak attack, favored enemy);
  - pays double for each square it moves into, and cannot run or charge; nor can it take a 5-foot step (PHB p.144, p.304) or withdraw (PHB p.143);
  - has a 50% miss chance. If it has not pinpointed a foe, a melee attack goes to a random square in reach, and a ranged attack or spell goes in a random direction, at the closest target that way;
  - loses its Dexterity bonus to AC and takes -2 AC;
  - takes -4 on Search and on most Strength and Dexterity skills, and fails anything that needs sight;
  - can neither use nor suffer a gaze;
  - may listen for foes each round as a free action.
- **R5. Magical darkness** (PHB p.216). It sheds shadowy light, so nobody is blinded inside it. Creatures in the area have concealment (20%), against darkvision too. Baatezu see through it (MM p.51, p.306). The sense comes from each creature's entry, not from the `Baatezu` tag, which the chain devil wrongly carries (CRE-174, CRE-357).
- **R6. Clouds.**
  - Obscuring mist and fog cloud block all sight beyond 5 feet, darkvision included, and give 20% within 5 feet (PHB p.232, p.258). Solid fog and stinking cloud are banks like fog cloud (PHB p.281, p.284). Sleet storm blocks all sight inside it, even at 5 feet, and puts out torches (PHB p.280).
  - Fog, like darkness, doubles the cost of movement, and several hampering conditions multiply (PHB p.163, Table 9-4; CHR-183). A creature cannot run (PHB p.163) or charge (PHB p.154) through a square that slows movement, nor take a 5-foot step into or out of one, and a blinded creature takes none at all (PHB p.304; DR22, GRID-039). Blind-Fight halves the speed lost to fog, darkness or blindness (PHB p.89) and lifts none of these bars, since the creature is still slowed. Freedom of Movement lifts them in a spell's fog (DR29). An incorporeal creature moves at full speed even when it cannot see (MM p.311).
  - Solid fog sets its own speed of 5 feet, whatever the normal speed, and allows no 5-foot step (PHB p.281). That replaces the doubling (DR33). It also gives -2 on melee attack and damage rolls, as built, and stops ranged weapon attacks, though not rays (PHB p.281; SPL-469).
  - A creature left with too little speed for one square may move 5 feet as a full-round action. It provokes as normal movement does (PHB p.144, p.163).
- **R7. Walls.** Wall of Fire is opaque (PHB p.298). A Wall of Force is invisible and gazes pass through it (PHB p.298-299). A melted Wall of Ice leaves steamy fog for 10 minutes (PHB p.299).
- **R8. Unseen attackers.**
  - An attacker that the target cannot see denies it the Dexterity bonus to AC (PHB p.136; DMG p.291). An invisible one also gets +2 to hit (PHB p.151, Table 8-5). Invisibility gives neither against a blinded or sightless target (PHB p.151 note 2, p.309); a blinded one has lost its Dexterity bonus already.
  - Uncanny dodge keeps the Dexterity bonus against an invisible attacker (PHB p.26, p.50). DR25 covers other unseen attackers.
  - Blind-Fight (PHB p.89): in melee it keeps the Dexterity bonus, removes the attacker's +2 and rerolls a concealment miss once. It also halves the speed lost to darkness or poor visibility. It does nothing against an attacker under Blink, or an invisible incorporeal one (DMG p.296).
- **R9. Finding an invisible creature** (DMG p.295).

  | Skill | When | DC to notice that something is there |
  |---|---|---|
  | Listen, free, each round | it fights or speaks | 0 |
  | | it moves at half speed | its Move Silently result |
  | | it moves at full speed | that result -4 |
  | | it runs or charges | that result -20 |
  | | each 10 feet of distance | +1 |
  | | behind a door, behind stone | +5, +15 |
  | Spot, within 30 feet | it is active | 20 |
  | | it holds still | 30 |
  | | it is completely immobile, an object, or an undead or construct that holds still | 40 |

  The Spot rows are for invisible creatures only (DR7). Beating the DC by 20 gives the square. By the degrees of success (DMG p.32, whose example is a Listen check against an invisible creature), beating it by 10 also tells roughly what was heard and from which direction (CMB-182). An incorporeal creature never has a scent, and makes a sound only when it chooses to; an allip mutters all the time and should be heard (MM p.10; CRE-486). A sleeping listener takes -10 (PHB p.79); no creature sleeps naturally in the game, and a magical sleeper hears nothing (CMB-441). A fascinated one takes -4 on reactive checks (DMG p.301). Lullaby gives -5 on Listen and Spot (PHB p.249; SPL-241 keeps its area), and an ice storm -4 on Listen inside it (PHB p.243).
- **R10. A free check needs a new chance.** The DMG gives the Listen check every round. Looking or listening again for something already missed is a move action (PHB p.79, p.83).
- **R11. Attacking an unseen creature's square.** The attacker chooses the square. If nobody is there, the miss chance is rolled anyway, its result stays hidden, and the attacker is told only that it missed (DMG p.295).
- **R12. Being struck and groping** (DMG p.295, p.302-303). A struck creature knows its attacker's square. If the attacker's reach is over 5 feet, it knows only the general location. Groping is a standard action: touch attacks into two adjacent squares, 50% miss chance, no damage, and a hit gives the square. The knowledge is good until the unseen creature moves.
- **R13. Precision damage.** A sneak attack needs a target the rogue can see, and never works against concealment (PHB p.50). So a blinded rogue has none (CMB-302). Displacement counts as concealment here unless the attacker has True Seeing (PHB p.223), and Blink unless it sees the invisible (PHB p.206), although neither hides the creature (DR16). Favored enemy damage has no such bar (PHB p.47). It is lost against an incorporeal creature, against an invisible one (DR26 makes an exception), and while the ranger is blinded by darkness (DMG p.295, p.302).
- **R14. Aiming a spell** (PHB p.175-176). The caster must see or touch a target. An ally made invisible is as unseen as anyone (PHB p.245). A ray may be fired at a creature the caster cannot see, as a ranged attack can. Turning undead needs line of effect, not sight (PHB p.159), so no step adds a sight test to it.
- **R15. A charge needs line of sight** to the opponent at the start of the turn (PHB p.155).
- **R16. Wounds show, but do not slow** (PHB p.145). Anyone who sees a creature can tell unhurt from wounded. How close to death it is takes the Deathwatch spell (PHB p.217). DR23 covers disabled, dying and dead.
- **R17. Other senses.**
  - **Blindsight** makes invisibility, darkness, blur, displacement and most concealment irrelevant in its range. It needs line of effect, does not expose its bearer to gazes, and fails when a bearer that relies on hearing is deafened or in a silence: the destrachan (MM p.50) and the darkmantle, which then also loses its +4 on Listen and Spot (MM p.38). See DMG p.290 and MM p.306. Inside its range its bearer maneuvers as a sighted creature does (MM p.306): fog and darkness cost it no extra movement, it may run, charge and take a 5-foot step through them, and blindness gives it no miss chance (DMG p.290). An invisible attacker inside the range gets no +2 and denies no Dexterity bonus. Invisible incorporeal or ethereal creatures escape it (DMG p.296).
  - **Blindsense** gives the square. The foe keeps total concealment and still denies the Dexterity bonus (DMG p.291, MM p.306). The dire bat's works by echoes (MM p.63).
  - **Tremorsense** locates anything that touches the ground and moves or acts. Its bearer must touch the ground too (DMG p.299, MM p.316).
  - **Scent** notices a creature within 30 feet, 60 for a strong smell and 90 for an overpowering one such as a troglodyte's stench. Noting the direction is a move action. Within 5 feet it gives the square (DMG p.298, MM p.314).
  - **Sightless creatures.** A grimlock has blindsight 40 feet; beyond that everything has total concealment from it (MM p.140). A destrachan has blindsight 100 feet, by hearing (MM p.50). Oozes are blind (MM p.313) and have blindsight 60 feet (MM p.201-202). All are immune to gazes and to effects that need sight, such as Flare (PHB p.232), Rainbow Pattern (PHB p.268) and being blinded by Glitterdust or Blindness (SPL-525).
  - **Darkvision** does not reveal the invisible (DMG p.292). **True Seeing** sees through darkness, invisibility, blur and displacement within 120 feet. It does not remove concealment in general, fog included (PHB p.296). An erinyes has it always (MM p.54; CRE-357). Animals met in a dungeon have darkvision (DMG p.76; DR36).
- **R18. Monsters that are hard to see by nature.**
  - Always invisible: the phantom fungus (MM p.207) and the invisible stalker (MM p.161). Invisibility Purge does not reveal these two.
  - The hellcat is invisible wherever a human could see. In the dark it is a faint outline, seen up to 30 feet, or 60 with low-light vision; magical darkness hides even that (MM p.55; DR27).
  - The shadow mastiff can take total concealment in any light but full daylight. Torches and the Light spell do not stop it; a Daylight spell does (MM p.222).
  - An invisible creature cannot use a gaze at all, not even on a viewer that sees it (DMG p.294, p.296; CRE-471). While it is outlined by Glitterdust or Faerie Fire (PHB p.229), or an Invisibility Purge suppresses its invisibility (PHB p.245), it counts as visible and its gaze works.
- **R19. Hide and Spot** (PHB p.76, p.83). Hiding needs cover or concealment and fails while observed. Soft cover is not enough (PHB p.151). Within 60 feet of a viewer with darkvision, shadow and darkness do not help (PHB p.165); cover, invisibility, fog and foliage do (PHB p.153). Hide takes -5 when the creature moves faster than half speed, and -20 when it attacks, runs or charges (PHB p.76). Spot takes -1 per 10 feet and -5 when distracted. One Spot check by each observer covers a group that works together, and an observer has +2 against a creature that it knows is there (DMG p.32). On a tied opposed check the higher modifier wins, and equal modifiers roll again (PHB p.64).
  - **Monsters with their own Spot DC.** Gelatinous cube and gray ooze: 15 to notice one at any time, moving or not (MM p.202). Gargoyle: 20 while it holds still (MM p.113). Assassin vine: 20 at rest (MM p.20); the game has it only as a wild shape form. A cloaker or darkmantle that lies still has no printed DC: Spot is opposed by its Hide, +8 and +10 (MM p.36, p.38). DR35 uses this list at the battle start.
  - A creature that walks into an unnoticed cube is engulfed, and one that walks into an unnoticed gray ooze is hit automatically (MM p.202).
- **R20. Light sensitivity.** Orcs (MM p.203), kobolds (MM p.161), duergar and deep dwarves (MM p.92) are dazzled in bright sunlight or in the radius of a Daylight spell. Drow are blinded for 1 round, then dazzled (MM p.103).
- **R21. Knowledge and Spellcraft.**
  - Identifying a monster and its special powers or vulnerabilities is a Knowledge check, DC 10 + its Hit Dice. The field goes by creature type: arcana for constructs, dragons and magical beasts; dungeoneering for aberrations and oozes; local for humanoids; nature for animals, fey, giants, monstrous humanoids, plants and vermin; religion for undead; the planes for outsiders and elementals. Each 5 points over gives one more useful fact. Untrained checks stop at DC 10. No second try (PHB p.78).
  - Naming a spell while it is cast, from its words or gestures, is Spellcraft, DC 15 + spell level; a spell already in place, 20 + level; a spell aimed at you, right after your save, 25 + level. Trained only, no second try (PHB p.82).
- **R22. Feeling a spell fail** (PHB p.177). A creature that saves against a spell with no visible effect feels a hostile force. A caster knows when a creature saved against its targeted spell (one target or several), but not who saved against an area or an effect.
- **R23. Speaking** is free and possible outside one's turn, a few sentences at most (PHB p.144).
- **R24. Dungeon light is the DM's choice** (DMG p.67). Monsters that need light carry it or light their home. Clever monsters that fear intruders stay dark. The DMG advises using fights in the dark sparingly, and suggests torches in sconces as a convention.

### Delegated RAW readings

Where the books are silent or unclear. Each is recorded as a "delegated RAW reading" and reported so the owner can overrule it. The strength says how well the text supports it.

- **DR1. The light on the subject decides whether it is seen,** together with the viewer's senses. A creature in the dark sees a lit foe; the lit foe does not see it. *Strong:* the DMG's kobold example (DMG p.22) and its guards in the dark (DMG p.67). Only PHB p.164 read alone points the other way.
- **DR2. R4 splits in two.** Miss chance, precision damage and gazes are judged for each pair of creatures: can A see B? Movement, AC and skill penalties follow the creature itself: is it standing in, or moving into, darkness it cannot see through? *Medium:* it follows from DR1.
- **DR3. Magical darkness gives concealment** when the subject stands in it, or, for ranged and reach attacks, when R1's line passes through it. The attacker's own dark square counts only if the line has to cross more dark squares. Ordinary darkness works by DR1 instead, because the DMG's examples settle it and no page does so for the spell. *Medium.* This narrows a batch 16 behaviour.
- **DR4. Fog.** If either creature stands in the cloud, the distance between them decides, as the spells say (R6). If neither does, the cloud blocks sight when every line between them crosses more than 5 feet of it. *Medium.* The spells do not cover the second case. A creature with part of its space outside the cloud is seen by that part: 20%, never total.
- **DR5. Wall of Ice and Resilient Sphere do not block sight.** Their entries do not say (PHB p.258, p.299). *Medium.*
- **DR6. The DMG's DCs for invisible creatures are followed** over the PHB glossary, which gives the *square* at Spot DC 20 or 40 (PHB p.309-310) and contradicts both the DMG and PHB p.83. PHB p.153 also leans toward the glossary. "Fights" in R9 means the creature attacked, or cast a spell with words, since the observer's last turn. "Active" for Spot means it moved or acted in that time. *Medium.*
- **DR7. One Listen roll per observer and round,** at the start of its turn, against all unseen foes together. A free Spot roll comes only when an unseen foe within 30 feet has moved or acted since the observer's last one. No unseen foe in range means no roll. *Listen strong, Spot medium.*
  - The Spot roll is for an **invisible** foe only, and only if the observer could see that place. Fog, sleet, an opaque wall and darkness leave nothing to spot (PHB p.232, p.258, p.280; DMG p.302).
  - One Spot die for each observer covers all the foes that work together, with +2 against a foe whose last square the observer remembers (DMG p.32; CMB-028).
  - A blinded or sightless observer never gets a Spot roll. Hearing, touch, scent and calls still work for it.
- **DR8. A remembered square stays remembered until the observer learns better:** it notices the creature elsewhere, would see it there and does not, or enters the square. The square includes its height, so a flier that climbs above it has left it. The observer is **not** told that an unseen creature has left. The attack itself is resolved by where the creature really is. *Medium, with a counter-text:* the DMG says the location is unknown again once the creature moves (R12). Saying so to the observer would reveal the move, against the spirit of R11.
- **DR9. A ranged attack from an unseen foe gives only its direction.** The DMG says so for blinded victims (p.303). For an invisible archer, p.295 read by its letter gives the square, since its only exception is a long reach. *Medium, against the letter of DMG p.295.*
- **DR10. The random square of R4 is for darkness only.** A creature blinded by anything else, or facing an invisible or fogged foe, chooses its square (PHB p.152, DMG p.295). *Medium:* the DMG limits its list to darkness.
  - A remembered square counts as pinpointed here. By the letter it stops counting once the foe moves (R12), but a sudden random strike would then tell the attacker that it has. CMB-429 is built by this reading (steps 8 and 8b).
- **DR11. The AI is told no more than the player** about a miss at a square (R11). *Strong,* by the parity rule.
- **DR12. One call per round.** At the end of its turn a creature tells allies who hear and understand it the square of an unseen foe that they lack. A creature that is silenced, unconscious, paralyzed or without a language calls nothing. A caller has just had its turn, so it is never flat-footed; the optional bar on speaking while flat-footed (PHB p.144) is not used. This adopts one limit that PHB p.144 leaves to the DM: speaking on one's own turn only. *Medium to weak.*
- **DR13. The +2 to hit belongs to an invisible attacker,** as Table 8-5 words it, and to a blinking one, which strikes as if invisible (PHB p.206). An attacker that is both gets it once, and a blinded target gives it to neither (CMB-372). Other ways of being unseen deny the Dexterity bonus only. *Strong.*
- **DR14. Shadow Blend takes no action and does not end when the mastiff attacks.** The entry is silent. *Medium.*
  - It is concealment, not invisibility. So See Invisibility, Invisibility Purge, darkvision, low-light vision and True Seeing do not help against it.
  - The mastiff is found by Listen and scent like any unseen creature. For Spot it uses the DCs of R9, although those are written for invisible creatures. *Medium.*
- **DR15. A foe found by tremorsense keeps total concealment,** as with blindsense. Only blindsight's text removes it. *Medium.* The DMG's condition that the foe moves or acts is followed over the MM's silence.
- **DR16. Displaced, blinking and incorporeal creatures are seen,** so they can be targeted and provoke attacks of opportunity.
  - Displacement allows normal targeting (PHB p.223). An individually targeted spell fails half the time against a blinking creature, unless the caster can target creatures that are both invisible and ethereal (PHB p.206). Nothing makes incorporeal creatures invisible by nature (MM p.310), though the DMG notes that they often are invisible (DMG p.296).
  - *Medium to strong;* neither Displacement nor p.152 names the attack of opportunity.
- **DR17. Useful facts from a Knowledge check come in a fixed order:** immunities and damage reduction, weaknesses, special attacks, then special qualities. The book gives no order. "Hit Dice" means the creature's total. *Medium.*
- **DR18. A dropped torch keeps burning** for the rest of the fight, unless sleet puts it out. The PHB gives only its hour (p.127). *Medium to strong.*
- **DR19. A lit room is not bright sunlight.** R20 applies inside a Daylight spell, never in an ordinarily lit fight. *Strong for light sensitivity* ("bright sunlight"); *medium for the drow,* whose entry says bright light and names sunlight and Daylight as examples (MM p.103).
- **DR20. The Darkness spell's dim light does not slow movement,** so it bars no 5-foot step either. Nobody is blinded in it, and the DMG ties the cost to being blinded. *Medium.* Against it: Table 9-4 slows movement for poor visibility, without asking for blindness (PHB p.163).
- **DR21. Every unseen foe is heard by one rule.** The PHB's Listen rules hold for any sound: the check opposed by Move Silently, +1 per 10 feet, doors and walls (PHB p.78-79), and DMG p.302 uses the same check in darkness. The reading is the extension: the DMG's rows for an invisible creature that fights or speaks (p.295) serve for any unseen foe, as PHB p.78's rows for talking and a battle suggest. *Strong for the PHB part, medium for the extension.*
- **DR22. Ordinary fog bars the 5-foot step,** into or out of an obscured square, as difficult terrain does in the game. The step is barred whenever movement is hampered (PHB p.304), and Table 9-4 counts fog, like darkness, as poor visibility that hampers it (PHB p.163). Freedom of Movement lifts the bar in a spell's fog (DR29). *Strong.* Against it: PHB p.144 names only difficult terrain and darkness, and Solid Fog repeats the bar in its own text (PHB p.281). The same page bars it for the blinded. Step 4b builds the bar for fog and for the blinded, step 5 for darkness. Creatures held to half speed stay with GRID-039.
- **DR23. Anyone who sees a creature can tell whether it is disabled, down or dead.** PHB p.145 supports only that wounds show. Deathwatch, which tells the dead from the dying (PHB p.217), speaks against it. *Medium.*
- **DR24. Against an invisible creature the DMG's -4 and -20 for speed replace the PHB's -5 and -20** on the Move Silently roll (PHB p.79); they are never added together. Against other unseen foes (fog, darkness) the PHB's penalties stand. *Medium:* against the letter, the DMG's DC is the check result, which already carries the PHB's penalty (DMG p.295).
- **DR25. Uncanny dodge and Blind-Fight also keep the Dexterity bonus against an attacker hidden by fog or Shadow Blend,** not only against an invisible one. *Medium to strong.* Neither helps a creature that is itself blinded, by the condition or by darkness: those take the Dexterity bonus themselves (DMG p.300, p.302).
- **DR26. A creature that can see the invisible may deal precision damage to an invisible foe.** The DMG's immunity is written without exception (p.295); See Invisibility lets its user see such creatures as if they were visible (PHB p.275). *Medium to strong.*
- **DR27. The hellcat's outline in the dark** is seen without concealment inside its range. Darkvision does not extend that range. *Medium:* the entry says neither (MM p.55); against it, in the dark the hellcat is not invisible, and darkvision sees normally there (DMG p.302).
- **DR28. Sanctuary does not stop a swarm's damage.** It falls on everyone in the swarm's space without an attack roll (MM p.316), and Sanctuary leaves area effects alone (PHB p.274). *Medium:* the stat blocks do list it as the swarm's attack. This keeps today's behaviour, and so does the one exception: a ward against summoned creatures keeps a summoned swarm off (`SwarmRules.CanHarm`).
- **DR29. Freedom of Movement lifts everything in a spell's fog that hampers movement.** The spell lets its subject move and attack normally under magic that impedes movement, and names solid fog (PHB p.233). So in Solid Fog, Fog Cloud, Obscuring Mist, Stinking Cloud and Sleet Storm its subject pays no doubled cost, keeps its speed and may take a 5-foot step; in Solid Fog the -2 on melee attack and damage rolls goes too. This extends the exemption that RULES_COVERAGE 4.1 already gives for Solid Fog and Sleet Storm. The spell gives no sight. So concealment stays, a run is still refused where the runner cannot see (PHB p.144), and a charge still needs a target in view (R15). Solid Fog still stops ranged weapon attacks: the vapors stop the missile and do not hold the subject. Ordinary darkness is no magic, so its cost and its bar stay. *Medium to strong:* against it, Blind-Fight treats fog's cost as a penalty for not seeing (PHB p.89), and "attack normally" could be read to free the arrows too.
- **DR30. Scent and tremorsense decide awareness at the start, with no check.** A creature whose scent or tremorsense reaches an opponent at the start layout is aware of it: each notices a creature in range without sight (MM p.314, p.316). The start layout stands for the approach, which happens off the map and out of sight (CB D6). Blindsight and blindsense need line of effect (MM p.306), which that approach does not give, so like sight they add no awareness at contact (DR35 has the one exception). Tremorsense needs the opponent in contact with the ground and moving (DMG p.299), as one that approaches is, scent its range by strength of smell (R17). *Medium.*
- **DR31. A readied action fires only on a trigger its creature perceives.** A move or an attack needs the creature seen or its square pinpointed; a cast also counts when its verbal component is heard. The readier names a condition and may act in response to it (PHB p.160); a condition it cannot perceive gives it nothing to respond to. A readied attack at an unseen creature attacks a square the readier chooses (step 8), and a readied counterspell still needs to see its target (PHB p.175). *Medium to strong.*
- **DR32. Whirlwind Attack strikes only the opponents its attacker sees or has pinpointed.** The feat attacks "each opponent within reach" (PHB p.102), but the attacker makes each attack and cannot aim at a creature it does not know is there. *Medium:* the text names no exception, and an attacker could swing at every square in reach instead.
- **DR33. Solid Fog's 5-foot speed replaces fog's doubled cost; the two do not stack.** The spell sets the rate at 5 feet whatever the normal speed (PHB p.281), which reads as the net rate. Today the code halves the speed instead (SPL-208). *Medium to strong:* against it, the spell works like fog cloud and fog doubles costs (PHB p.163, Table 9-4); stacked, a move action could not cover one square.
  - It binds an incorporeal creature too, because the spell says any creature (PHB p.281; the zone row of RULES_COVERAGE 4.1, 2026-10-29). The full speed of MM p.311 covers only what poor sight costs.
  - Sleet Storm works the same way: its text sets half speed (PHB p.280), and the doubled cost for poor sight is that half speed, not a second one. The half is the ice's, so Blind-Fight does not ease it, and it comes on top of a blinded walker's own half speed (PHB p.304; corrected by step 4b's review, 2026-12-24). *Medium.*
- **DR34. Awareness from scent or tremorsense is shared within a side, and the start warning names no square.** The owner's decision of 2026-12-21 shares awareness at the battle start within a side; CB 22d built it for hearing. The books tie a warning to being aware, not to the sense that noticed: the DMG's orc lookout sees the party through a peephole and warns his comrades, and the surprise round is stated per side (DMG p.22-23); a formian aware of a danger makes its group aware, whatever noticed it (MM p.108). So a creature aware by its own scent or tremorsense warns its side as a hearer does, under CB 22d's delegated details (every conscious creature of the side is warned; no sense condition bars it; the unconscious and the magically asleep are not warned). The books give a warning no content. It is given before contact (CB D6), when no square exists yet, so it tells allies that the other side is there, not where each foe stands at contact: a square passes only by a call (DR12). An unconscious creature smells and feels nothing, as it hears nothing (CB 22b's reading of DMG p.301). *Strong* for the sharing, which applies the owner's decision to two more senses; *medium* for the warning without squares, since a word could name a direction.
- **DR35. A creature that waits without a sound is noticed by Spot at the start.** This holds for the gelatinous cube, the gray ooze, the gargoyle, the cloaker and the darkmantle. The gray ooze, the gargoyle, the cloaker and the darkmantle lie still and look like something else (MM p.202, p.113, p.36, p.38), so nobody hears them. The cube is different: it moves slowly along the corridors (MM p.202). For it the book gives only the Spot check to notice one, and treating it as unheard at the start is the reading. Each opponent rolls Spot against the DC of R19, -1 per 10 feet, or notices them by scent (DR30) or by blindsight. Tremorsense feels only what moves (DMG p.299, DR15), so of the five it finds the cube alone, which is on the move; the other four hold still (corrected 2026-12-25 by step 10's review). Success gives awareness and sight, and the awareness is shared within the side (DR34). Their own look stands in for the cover that hiding needs. *Medium:* the books give the checks, not that every such creature is waiting when a fight starts, and the cube's travelling speaks against its silence.
- **DR36. Animals met in a dungeon have darkvision 60 feet.** The DMG says that dungeon animals have developed darkvision and prints no range (DMG p.76); 60 feet is the usual one. It belongs to the spawned copy of a dungeon encounter (`DungeonEncounterSpawner.BuildSpawnDefinition`), not to summoned animals, animal companions or mounts. So it is never set in `GameManager.InitializeNPCFromDefinition`, which summoned creatures use too. *Strong* for the sense, *medium* for the range (CRE-338).
- **DR37. A confused creature attacks the nearest creature it has noticed.** The table says the nearest creature and nothing about noticing (PHB p.212). It cannot attack one it does not know is there. It passes over no other creature: a warded, charming or friendly one counts if it is the nearest, and its familiar counts as itself. If it cannot attack that one, it babbles. *Medium* (AI-050).
- **DR38. A gaze stance holds for the round.** The stance that met the save at the start of a creature's turn stays until its next turn starts, so it also counts for its attacks of opportunity and readied attacks. A looser stance chosen meanwhile takes effect just before the next save. A stricter one takes effect at once and then holds the same way. The books tie the averting chance and the gazer's concealment to the same round (DMG p.294, MM p.309-310), but do not say when a stance may change. Without this, a creature shuts its eyes for the save and opens them to attack. *Medium to strong* (CRE-469; step 3).
- **DR39. A gazer blinded by anything has no gaze.** The DMG says so of a creature blinded by darkness (p.302), and the MM lets a gazer end its gaze by veiling its eyes (p.310). *Medium to strong* (CMB-428; step 3).
- **DR40. Entropic Shield is not concealment.** Its field deflects the shot, and its text only calls the 20% similar to concealment (PHB p.227). So it bars no sneak attack, and neither True Strike nor Improved Precise Shot removes it. *Medium:* "similar" could also mean that it works as concealment does (CMB-337; steps 3 and 3b).
- **DR41. Whoever cannot see the gazer meets no gaze.** The DMG's chance to need no save (p.294) is rolled while the looker still sees the gazer, at 20%. When fog, sleet or a Wall of Fire gives the gazer total concealment, the looker has no line of sight (PHB p.152). Only one who looks at the gazer is at risk (MM p.309), and a creature blinded by darkness is immune (DMG p.302). *Medium to strong:* against it, DMG p.294 speaks of the miss chance for "that degree of concealment", which would give 50% (CRE-468; steps 4 and 5).
- **DR42. Deflect Arrows needs an attacker that its user perceives.** The feat asks that the user is aware of the attack and not flat-footed (PHB p.93). Here that means: `Look` sees the attacker when the shot is made, by blindsight too. *Medium:* the page asks for awareness of the attack, not sight of the attacker, so a user that has pinpointed the archer by ear might also count (CHR-212; step 3b).

### Deferred

- **Dark random fights** (Q1's other answers; CMB-342 keeps them). The light rules of steps 5 and 5b are ready for them. What would still be missing:
  - one function that sets the ambient light and gives each side the light it needs, before awareness is rolled: a Light spell cast beforehand with its slot spent (10 minutes a level, PHB p.248), or a torch in a free hand (PHB p.127);
  - the action that lights a torch (PHB p.126; ITM-504);
  - an AI that goes toward light when it is blind, and shoots from the dark.
- **Hide, sniping and the Bluff diversion during a fight** (CHR-256): batch 18 or later.
- **Monster ranks in the remaining skills** (CHR-067): batch 19.
- **Silence as an area** (SPL-166): the hearing rules use today's "silenced" state.
- **Detection spells used to find invisible creatures** (DMG p.296): with SPL-174, SPL-223 and CHR-083. What the detect spells may report by the rules (PHB p.218): SPL-393; step 22c only tags the text.
- **Paths that bend around unseen creatures.** Movement may not end in or pass a square that an unseen creature holds, and the path itself gives it away, as does being put back from its square at the end of a move (`GameManager.EndMoveInLegalSpace`; PHB p.148). Filed at step 18 as AI-128, with today's behaviour kept.
- **A foe's remaining attacks of opportunity** stay visible to the AI. Filed at step 18 as AI-129.
- **Lights and scent.** Covering a light: SPL-361. Dousing a light by hand: CMB-444 (filed at step 5b). Wind on torches: CMB-300. The will-o'-wisp putting out its glow (MM p.256): CRE-192. Upwind and downwind scent: CRE-308.
- **The fog left by a melted Wall of Ice** (SPL-496) **and the smoke of Pyrotechnics,** which blocks all sight (PHB p.267; SPL-044). Neither zone exists in the game.
- **A coup de grace on a target with total concealment** takes two full-round actions in a row (PHB p.154). Kept in CMB-282, which combat basics narrowed to this.
- **Walking into an unnoticed gelatinous cube or gray ooze** (R19). It needs movement into squares that look empty. Kept in CMB-028.
- **A grimlock that loses smell or hearing** (MM p.140: either one gone leaves only Blind-Fight, both gone blinds it): filed in CRE-292; its data says 40 feet and not `SensesByHearing`, so step 7 must not read that as untouched by silence. **Spiders that feel movement in their webs** at any range (MM p.289): CRE-308.
- **The distance at which an encounter begins, and Spot's range by terrain** (DMG p.87-92). Kept in CMB-028. Step 10 rolls at the start layout.
- **The 5-foot step of creatures held to half speed** by slow, entanglement or exhaustion: GRID-039 keeps this part (DR22).
- **True Strike on touch, ray, disarm and sunder rolls:** SPL-312.
- **What else ends Invisibility** (turning, a breath, a feint, other special attacks): SPL-432. **Invisibility Purge's dismissal:** SPL-240; the exact squares of its moving area: SPL-192. **The scroll and wand of See Invisibility,** which give no sight today: ITM-487.
- **Effects that need sight, on creatures without it:** Flare (SPL-413), Rainbow Pattern (SPL-455), Glitterdust and Blindness (SPL-525), Color Spray (SPL-551). Step 1 gives the data (`CreatureSenses.Sightless`); no step edits these handlers.
- **Two spells' areas:** Lullaby as a burst (SPL-241 keeps it), and Ice Storm as a zone with its -4 on Listen (SPL-206).
- **A displacer beast's own miss chance:** CRE-086. When it is built it asks step 7's test, because True Seeing and the senses that are not sight beat it (MM p.67).
- **The mimic's disguise** (MM p.186): CRE-399. It needs the Disguise check that DR35's creatures do not.
- **What gives an invisible creature's square away:** an item it picks up, and flour (DMG p.295): CMB-431.
- **Spike Stones stay in plain sight** although a Search check should find them (PHB p.283): SPL-472.
- **The cloud a hovering creature raises** (MM p.304): CRE-444. **The darkmantle's darkness** (MM p.38): CRE-117. **Fire that burns away Obscuring Mist** (PHB p.258): SPL-444.
- **Emanations through walls** (PHB p.175-176): SPL-557. **A Spiritual Weapon against cover and concealment:** CMB-319.

- **Checks and senses that later fixes correct:** a specialist's +2 and -5 on Spellcraft (CHR-264); untrained Knowledge checks (CHR-268; they stop at DC 10, so a creature of 1 or more Hit Dice is out of their reach); terrain and floors in Listen and Move Silently checks (CMB-434, CMB-435); the ghost against a blinking creature (CMB-436); natural sleep (CMB-441); a feint against a creature that is not aware (CMB-442); an incorporeal creature inside a solid object (CMB-366); improved cover's +10 on Hide (CMB-375); the allip's muttering (CRE-486).

## Design choices (game direction the owner may overrule)

- **DC1. Widen the provider; do not add a second creature type.** The AI keeps its `CharacterController` and asks `KnowledgeService` about it. F7 gives the cost of the alternative. The price is discipline: new AI code can still read the truth and compile. The nets catch that (Architecture, "Nets").
- **DC2. Sight rules first, knowledge second.** Stage 1 is useful alone, and the batch can stop after step 12.
- **DC3. The setting never reaches a rule.** Questions about knowledge write nothing. Sightings, witnessed results and identification rolls happen in both settings.
- **DC4. Open information stays available for good.** It is today's game plus the sight rules of stage 1, the test baseline and a fallback. The AI's target choice and its search already respect sight today; they keep doing so in both settings (F8).
- **DC5. The party's screen shows the union of the party's knowledge; each character targets with its own** (Q3). The party's own tokens are always drawn, because the player controls them. That is display only: a ranged spell still cannot target an ally its caster cannot see (R14).
- **DC6. Guesses, not blanks.** When a creature does not know an enemy's AC or hit points, the AI uses an estimate from what it sees: size, armor, its own side's strength. Estimates are AI tuning, never rules, never shown, never rolled, and never computed from the hidden value.
- **DC7. Watching rolls teaches an enemy's AC.** A hit with a total of 19 means AC 19 or less. A natural 1 or 20, a concealment miss, a mirror image and an attack on a square teach nothing. No page gives or forbids this, so it is a choice, and it feeds AI decisions only (Q2).
- **DC8. Intelligence limits reasoning, not senses** (`AI/Knowledge/CognitionTier.cs`; `docs/designs/enemy_ai_knowledge_and_personalities.md` 3.3). Any creature that sees a spell cast knows who cast it; the DMG's own example is a phase spider of Intelligence 7 (DMG p.25). Working out an AC from rolls takes Intelligence 8 or more.
- **DC9. A monster's name and type are plain to see** (Q4). PHB p.78 asks for a check in many cases, and leaves the split between player and character knowledge to the table. Special abilities stay behind the check.
- **DC10. A creature knows its own side's abilities and numbers,** for AI decisions. Where an unseen ally stands follows the normal rules.
- **DC11. Random fights are always lit** (Q1, the owner's answer). A dark fight exists only where a scenario pins one.
- **DC12. Nothing is remembered between fights.** Batch 19's "intel" work may add that.
- **DC13. The four monsters of R18 become hard to see right after unseen creatures can be found** (step 6b, after step 6). Earlier, those fights would stall.

## Architecture

### New types

```csharp
// Combat/Core/SightRules.cs (step 2): the one sight rule. Built so far: Look in both forms and its halves Sees and Concealment, SightLook without ByBlindsight,
// SightQuery, IsInvisibleTo (step 3), HasLineOfSight, ObscuredPercent and MeetsMagicalDarkness (step 4), and the causes that exist today. The step that first needs another member or cause adds it.
public enum SightCause { None, NotInPlay, Blinded, Sightless, Warded, Invisible, Hidden, Opaque, Obscured, Dark,
                         Shadowy, MagicalDarkness, Averted, Blur }
public readonly struct SightLook {
    public readonly bool Sees;          // a sight test, not a miss chance: the two are independent
    public readonly int Concealment;    // 0, 20 or 50, from visual sources only
    public readonly SightCause Cause;
    public readonly bool ByBlindsight;  // Sees only by blindsight: no gaze reaches the viewer (R17)
    public readonly string Why;         // the log's wording
}
internal struct SightQuery {            // the options GetMissChanceCore has today (F10)
    public CharacterController Viewer;  // may be null: "against anybody"
    public bool Ranged, Outlined, IgnoreMagicalDarkness;
}
public static class SightRules {
    public static SightLook Look(CharacterController viewer, CharacterController subject);
    internal static SightLook Look(CharacterController subject, SightQuery query);
    public static SightLook LookFrom(CharacterController viewer, Vector2Int square, int feet, CharacterController subject);
    public static bool SeesSquare(CharacterController viewer, Vector2Int square, int feet);
    public static bool IsInvisibleTo(CharacterController viewer, CharacterController subject);  // every source
    public static bool HasLineOfSight(CharacterController a, CharacterController b);            // R2 (step 4)
    public static bool IsBlindedByDarkness(CharacterController creature);                       // R4, DR2: the creature itself (step 5)
    public static bool IsHiddenByDarkness(CharacterController viewer, CharacterController subject);  // DR1, DR2: the pair (step 5)
    public static bool IsClearField(IList<CharacterController> all);    // nothing on the map can hide anyone
}

// Spell/AreaEffects/PersistentAreaEffect.cs (step 4)
public enum SightEffect { None, Cloud, Blocking, Opaque, MagicalDarkness }   // Blocking = sleet storm
// and on the zone: SightEffect, SightCells and SightCellCount (a Wall of Fire's burning squares only)

// Combat/Core/SightZones.cs (step 4): the geometry under Look, over two CreatureLineOfEffect.Space values
internal static class SightZones {
    internal static bool Any { get; }                                     // false on a clear field: nothing is walked
    internal static bool HasLineOfSight(Space from, Space to, out SightCause cause, out string why);                             // R2: one clear line
    internal static bool IsConcealed(Space from, Space to, bool ranged, bool darkness, out SightCause cause, out string why);    // R1: one crossed line
    internal static bool IsPartlyBehindOpaque(Space from, Space to, bool ranged, out string why);
    internal static bool Conceals(Space from, Space to, bool ranged, List<Area> areas, bool standingInCounts = true);            // on any areas: the AI's darkness
}

// Character/Stats/CreatureSenses.cs (step 1): replaces the scattered fields of F14
public enum NaturalHiding { None, Invisible, InvisibleInLight, ShadowBlend }  // R18
public sealed class CreatureSenses {
    public int DarkvisionFeet, BlindsightFeet, BlindsenseFeet, TremorsenseFeet, ScentFeet;
    public int LowLightBright, LowLightShadowy;   // 1 and 1; 2 and 2 for low-light vision; 2 and 4 for dragons; 2 and 5 for the giant owl
    public int SmellStrength;            // 1, 2 strong, 3 overpowering: how far others smell it
    public int OwnSpotDc;                // 0, or the DC to notice a monster that is hard to see (R19)
    public bool OwnSpotDcOnlyWhenStill;  // gargoyle, assassin vine; not the cube or the gray ooze
    public bool PurgeProof;              // Invisibility Purge does not reveal it (R18)
    public bool Sightless, LightSensitive, LightBlind;
    public bool SeesInMagicalDarkness;   // set by the MM entry, not by the Baatezu tag (R5)
    public bool SensesByHearing;         // its blindsight or blindsense ends when it is deafened or silenced (R17)
    public bool TrueSeeing;              // always on: the erinyes
    public int SeeInvisibleFeet;         // 0 none; int.MaxValue for the spell; 120 for the robe of eyes
    public NaturalHiding Hiding;
}
// As built: also Clone, Merge (the best of each sense), ScentRangeFeet = 30. A creature's own Spot DC, true seeing and so on by id: MonsterSenseData.
public static class SenseRules {
    public static CreatureSenses TypeDefault(string creatureType);
    public static CreatureSenses TypeAndEntry(NPCDefinition def);   // what a spawn stores in CharacterStats.Senses
    public static CreatureSenses OfDefinition(NPCDefinition def);   // with the race
    public static CreatureSenses Of(CharacterStats s);              // with race and items (CharacterStats.ItemSenses); in a wild shape only the supernatural part of its own
    public static CreatureSenses Of(CharacterController c);         // and See Invisibility and True Seeing (its SeeInvisibleFeet has no limit until step 7, SPL-485)
}

// Combat/Core/LightField.cs (step 5)
public enum LightLevel { Dark, Shadowy, Bright }
public sealed class LightSource { /* bearer, item or square; bright and shadowy feet; spell level; magical; name */ }
public static class LightField {
    public static LightLevel Ambient { get; set; }                         // Bright by default
    public static LightLevel At(Vector2Int square, int feet, CreatureSenses viewer);
    /* Add, Remove, Clear */
}

// Combat/Core/NoticeRules.cs and SightRecorder.cs (step 6), CallRules.cs (step 7b): the only writers of sightings
public static class NoticeRules { /* AtTurnStart(observer, ...), OnStruck(victim, striker, ranged); pure DC functions */ }
public static class SightRecorder { /* OnMoved(mover), BeforeHiding(creature) */ }
public static class CallRules { /* AtTurnEnd(speaker) */ }

// AI/Knowledge/KnowledgeService.cs (step 13)
public enum LocationKind { None, Presence, Remembered, Pinpointed, Seen }
public readonly struct Sighting {
    public readonly LocationKind Kind; public readonly Vector2Int Square;
    public readonly int ElevationFeet, Round, Concealment;                  // as built also HasSquare (Remembered or better) and Sighting.None
}
public interface IKnowledgeProvider {                                      // none of these writes anything
    ITargetView GetView(CharacterController observer, CharacterController subject);   // exists today
    List<CharacterController> Roster(CharacterController observer);
    Sighting Where(CharacterController observer, CharacterController subject);
    SubjectNumbers Numbers(CharacterController observer, CharacterController subject);
}
// KnowledgeService gets the matching static calls: KnownTo(observer) = Roster; RulesRoster(observer) = only those it sees; Where; Numbers.
// AI/Knowledge/SubjectNumbers.cs: hit points, Hit Dice, AC, saves, spell resistance, resistances, evasion, speed,
// maneuver modifiers and the damage it deals as an attacker. TrueNumbers at step 13; EstimatedNumbers at step 15b.

// Step 14: AI/Knowledge/CreatureMemory.cs (what one creature learned), Combat/Core/OutcomeRecorder.cs (who saw which result)
// Step 15: AiDecision.Open(bucket, actor) = the timing scope plus one decision's cached answers (KnowledgeFrame)
// Step 15b: PerceivedKnowledgeProvider(bool trueNumbers), EstimateTable, ConditionVisibility
//           GameSettings: enum InformationMode { Open, Sight, Fair }      // Sight exists for the harness only
// Step 16: UI/Presentation/PartyView.cs    Step 22b: UI/Combat/PartyLog.cs, static string Filter(string message)
```

### Changed members

| Member | After |
|---|---|
| `CharacterController.CanVisuallyPerceive` | `SightRules.Sees(this, target)`, the sight half of `Look` (step 2) |
| `CharacterController.CanSee` | gone since step 3: each caller asks its own question (see that step's "Built") |
| `CharacterController.GetMissChanceCore` | the higher of the visual part (`SightRules.Concealment`, the concealment half of `Look`, with a `SightQuery`) and the part that is not about sight: Blink, Entropic Shield, incorporeal, Displacement and the cloak (step 2). The second part needs the "outlined" option too, because Faerie Fire removes Displacement and the cloak, and it gives two answers for each source, as in R1's table: does it bar a sneak attack, and does True Strike cancel it. One flag is not enough, because Blink does the first and not the second (CMB-337). Built at step 2 as `GetNonVisualMissChance`, one number as today; the two answers come with their first readers, True Strike at step 3 and the sneak attack at step 3b |
| `CharacterController.GetConcealmentDescription` | keeps its text at step 2; from step 3 the visual part prints `SightLook.Why` |
| the blinded attacker's own 50% (the attack core, `SpellCaster.TouchAttackMissesByConcealment`) | moves into `Look` (step 3) |
| `LastKnownPositionTracker.IsPinpointedThisRound` | stops reading the live square (step 6) |
| `CharacterStats` darkvision and scent fields, the goggles, the templates' edits | feed `CreatureSenses`; one source per sense stays (step 1). The scroll and wand of See Invisibility add only a tracked effect today, so nothing reaches the sense from them (ITM-487) |
| `CharacterController.TryResolveLastKnownPositionAutoMiss`, and the AI's `IsLastKnownPositionAutoMiss` | gone (step 8, done): an attack names a square (`AttackAim`, `SquareAttackRules`), and the AI counts its own misses there (`GameManager.CountMissAtSquare`) |
| `TargetNumbers.*` | the observer is the first parameter (step 13b, done). Under fair information `BelievedSquareOf` and `BelievedElevationOf` ask `Where`, for allies too (step 21, done); a rule asks `SquareAttackRules.NoticedSquareOf` and its kin |
| `AttackValue.ExpectedRoundDamage`, `ExpectedSingleAttackDamage` | an optional `observer` at the end; without one, the truth, for rules and tests (step 13b, done; `AverageMeleeDamage`, `MainHitDice` and `ExpectedNaturalAttacksBesideWeapon` too) |
| `CreatureLineOfEffect.Compute` | one test of nine points for effect and sight, on the ground and aloft; `CoverRules` keeps the old line walk for its own rules (step 4, done: `AnyClearLine` with an `ILineTest`) |
| `ActionContext` | carries the breath aim that was chosen, so the start gate and the core do not aim again (step 21, done: `Aim`) |
| `GameManager.GetAllCharactersForAI` | deleted: rules call `GetCombatantsForRules`, AI choices call `KnowledgeService.KnownTo(observer)` (step 17) |

### What `Where` answers

**Under fair information:**

1. Itself: seen, true square.
2. `Look` sees the subject: seen, true square, with the concealment.
3. Its square was learned since the observer's last turn began: pinpointed, that square.
4. An older square the observer has not learned better about (DR8): remembered, that square.
5. Noticed but not placed: presence, no square.
6. Otherwise: none. An enemy is then not on the observer's roster. An ally stays on it without a square.

Answers 3 and 4 depend on when the observer learned the square. They never depend on whether the subject has left it: that would tell the observer something it cannot know (R11).

**Under open information** the answer is always "seen, true square". `Where` replaces only reads that take the true position today. The reads that respect sight today (F8) keep their own code, `Look` and the sighting store, in both settings. Otherwise open information would start to find invisible creatures.

**The geometry rule.** Reach, flanking and threat functions read live positions. AI code may ask them only about a subject it sees. For a pinpointed or remembered one it measures from the believed square. `KnowledgeService.RulesRoster(observer)` returns exactly the creatures it sees.

### What each side knows, fact by fact (fair information)

The same table serves the AI's creature and the player's screen. The last column says whether the books say so or the plan chooses it.

| Fact about an enemy | Known when | Basis |
|---|---|---|
| Square, height, size, shape, worn gear | it is seen | rule |
| Name and creature type | it is seen | choice (DC9) |
| Unhurt or wounded | it is seen | rule (R16) |
| Disabled, dying or dead | it is seen | delegated reading (DR23) |
| Conditions with a visible sign (prone, stunned, held, grappled, fleeing) | it is seen | choice |
| Conditions without one (charmed, shaken, buff spells) | the creature saw or cast the cause, or named the spell | choice |
| Caster or healer | it was seen casting | choice, after DMG p.25 (DC8) |
| AC | never as a number; creatures of Intelligence 8 or more bound it by rolls they saw | choice (DC7) |
| Hit points, save bonuses | never; the AI uses an estimate | choice, after R16; the estimate is tuning |
| Damage reduction | it was seen to work, or a Knowledge check told it | rule (DMG p.292; R21) |
| Spell resistance, immunity, evasion | it was seen to work, or a Knowledge check told it | rule for the check (R21); the rest is a choice, after R22 |
| Special abilities | seen in use, or a Knowledge check (step 23) | rule (R21) |
| Alignment | never by sight; a detect spell shows auras, their power and their place, and only a direction when there is no line of sight | rule for the spell (PHB p.218; SPL-393: today it prints names and Hit Dice, in both settings); the rest is a choice: no rule makes it visible |

### Parity rule

`Look`, `NoticeRules`, `CallRules`, `Where` and the memory take any creature. None reads `IsControllable`. The player's screen is the union of the party members' answers; an AI turn uses its own creature's answers. A charmed or summoned creature answers for itself.

### The party's screen under fair information

| What the party knows | Token | Initiative strip |
|---|---|---|
| The acting character sees it | normal | name |
| Only another character sees it | normal with a dim ring | name |
| Square learned this round, not seen | a bright "?" on the square | "Unseen creature" |
| Square learned earlier | a faded "?" with the round | "Unseen creature" |
| Noticed, not placed | nothing; one log line | "Unseen creature" |
| Unknown | nothing | nothing |

- The party's own characters are always drawn (DC5).
- The "?" fades with time only, as `Where` does.
- The state is captured when the rules run (F21), on a flag of its own. Models are never deactivated.
- **An attack at a target the attacker cannot see** prints one line in both settings (step 8). A miss names the square and says "miss": no name, no AC and no reason, whether the square was empty, the armor held or the miss chance failed. Both dice are always rolled, in the same order. The DMG hides the reason for a miss only when the square is not pinpointed (p.295); one text for every unseen target is a choice, because a pinpointed foe may have moved since.
- **The log keeps its text for the harness.** Hidden numbers, and names that may be unseen, are wrapped in a tag that gives the creature's number, for example `<link="n:17:ac">`, when the line is built. `PartyLog.Filter` runs after the harness hook and before the presentation queue. It removes hidden numbers, turns unseen names into "something", and removes the link tags. Colour and bold tags stay. Where a line carries no tag, a name is replaced only if no creature the party sees has the same name. That leaves a small leak, which step 22d measures.
- New Listen and Spot lines appear only on success, in line with the DMG's advice on secret rolls (DMG p.18). A failed roll would betray that someone is there.

### Estimates (AI tuning, in one file)

| Number | Starting value |
|---|---|
| Hit Dice | the average of the observer's own side; +2 if Large, +4 if Huge or more, -1 if Small or less |
| Hit points | 5.5 per Hit Die, and at least 1.25 times the damage seen; current = that minus the damage seen, at least 1 |
| AC | 10 + visible armor and shield + size + 1; natural armor by Hit Dice if it wears none; kept inside the witnessed bounds |
| Saves | 1 + half the Hit Dice; +2 Fortitude in heavy armor; +2 Reflex in light or none |
| Spell resistance, resistances, immunity, damage reduction, evasion | none until seen to work |
| Attack | three quarters of the Hit Dice + size; damage from the weapon in hand |

### Nets

1. **The lint** widens to all of `AI/`, `AIService.cs` and the rules partials that hold AI choices (F4, F6). It gets a count per file that may only fall, with separate tables for numbers, positions, class and feat reads, literal `null` observers, and reads of the setting itself. Only the provider choice, `PartyView`, `PartyLog` and the button may read the setting.
2. **`TruthProbe`** (harness option `probe=on`) reports every read of a foe's true hit points, AC, saves, class or feats made inside a decision. *(Built at step 13b; its first work list stands there.)*
3. **Twin tests** (`FairTwinTests`): two boards that differ only in a hidden fact must give the same choice.
4. **A job fails** under fair information when an AI acts on a creature it does not know.
5. **The frame check:** with `probe=on`, one decision's cached answers are recomputed at its end and compared.
6. **The pair run** (`info=pair`, like today's `group=pair`): a scenario in which every actor is scripted runs in both settings and must give the same trace (DC3).

### Composition with other batches

- **Batch 14 (personalities).** Considerations read `ITargetView` only. They score unknown facts as 0 and need no change.
- **Batch 15 (spell values).** `SpellValue` reads every number through `TargetNumbers`, so step 13b covers it.
- **Batch 16.** Distances use the 3D helpers. Gaze stances stay a source of concealment for one observer. Faerie Fire's aim already uses believed squares and keeps doing so.
- **Grouped AI turns.** A group's screen changes are captured as they resolve. `group=pair` runs prove it at steps 16, 22d and 25.
- **Batch 18 (stances)** inherits `Where` for fleeing and hiding, and the search move. **Batch 19** adds the monsters' other skills, which step 23's checks then use.
- **Rules fixes planned after this batch** start from the issue entries as this batch leaves them. The issue ledger names each entry that a step closes or narrows. Do not build those parts elsewhere, before or after.

## Owner questions (all answered by the owner on 2026-12-19)

Numbered within batch 17. The owner's words: "use the defaults for the batch 17 questions". So each default below is the decision. The other answers stay listed, so that a later change of mind has its context.

- **Q1. How bright are random fights?** The game has no light today, and the DMG leaves it to the DM.
  - **Answered: always lit, as today.** Lit means torchlight, not sunlight. Sight then matters against invisibility, fog, sleet, darkness spells, Wall of Fire and the four monsters of step 6b. The DMG advises dark fights sparingly, because players spend them guessing squares (DMG p.67).
  - Not chosen: (b) lit only when an enemy needs light, which would leave about 5 of 6 random fights dark (F23); (c) always dark, with each side carrying the light it needs.
  - Consequence: the step for dark rooms, number 11, is gone from the plan, and its number stays empty. The light rules are built either way (steps 5 and 5b), so dark fights can still come later (see "Deferred").
- **Q2. How much do enemies work out during a fight?** Used by steps 14, 15b, 19, 20 and 20b.
  - **Answered:** every creature remembers where it last saw or heard a foe, who cast spells, who hurt it, and which of its own spells failed. Creatures of Intelligence 8 or more also judge how hard you are to hit from the rolls they see. They tell each other squares by speaking. Nothing carries over to the next fight.
  - Not chosen: squares and casters only (simpler); every enemy judges AC whatever its Intelligence, and allies share what they learned (harder).
- **Q3. If only one of your characters sees an enemy, is it on the map?** Used by step 16.
  - **Answered: yes,** marked when the acting character does not see it. The acting character can attack only what it perceives itself, or a square.
  - Not chosen: show only what the acting character perceives.
- **Q4. What does fair information hide about enemies from you?** Used by steps 16 and 22b-22d.
  - **Answered: hidden** are armor class, hit points, save bonuses, resistances and special abilities you have not seen. **Shown** are roll totals, hit or miss, the damage you deal, whether the enemy is wounded, and the names of monsters you see. Against a target you cannot see, a miss is only a miss.
  - Not chosen: monster names behind a Knowledge check as well (stricter; PHB p.78 asks for one in many cases); hit points shown as a band (looser, and beyond the rules: telling how close to death a creature is takes a spell, PHB p.217).
- **Q5. Is fair information the normal way to play?** Used by step 24.
  - **Answered: yes,** for both sides, once step 24 shows that fair fights run without stalls or wild swings in difficulty. A button and Ctrl+L switch back to open information. If step 24's limits fail, the step reports and asks.
  - Not chosen: open information stays the default and fair is an option.

**Stated, not asked:** monsters get Knowledge, Spellcraft and Sense Motive ranks in batch 19, as the tracked documents already say. Until then only characters and NPCs with those skills use step 23.

## Steps

Every C# step runs `bash tools/compile_check.sh` and expects exit=0, errors=0 and the warning baseline of the launch commit. A jump is a regression.

Each step keeps the docs true in the same commit:

- **Issues.** Delete fixed entries in `docs/issues/<PREFIX>.md`; update the counts and Top issues in `docs/KNOWN_ISSUES.md`. File new issues at the next free ID of that day.
- **System docs.** `docs/systems/AI.md`, `UI.md`, `AI_ACTION_COVERAGE.md`, `RULES_COVERAGE.md`, `CREATURES.md` and the architecture part of each touched subsystem.
- **Rules.** Each R and DR goes into RULES_COVERAGE 4.1, dated, at the step that applies it. The rows listed under "Documents to change" are amended, not duplicated.
- **Recipes.** `docs/DEVELOPMENT_RECIPES.md`: "Add a monster" (senses, step 1), "Add a spell" (a zone's `SightEffect`, step 4), and a new "Write a fair scorer" (step 19).

House rules for every step:

- New `.cs` files get their Unity-generated `.meta`; never hand-write one. The same holds for renamed or moved files.
- Grep `Assets/Scripts/Tests` before renaming or deleting a member (TST-006). `GetEnemyTypeScore` is found by reflection in `Tests/AI/KnowledgeFactsTests.cs`, and `GetAttackTargetInCell` in `FlightScenarios.cs`.
- New scenarios go in `Tests/Scenarios/Catalog/FairSightScenarios.cs` (new in step 3). A behaviour change that a player can choose, or that the two turn paths could handle differently, has one scenario with a player-controlled actor (`-ui`) and one with an AI actor (`-ai`). A rule that one shared function decides needs one scenario.
- New state on a creature is cleared in `ResetForNewCreature` or `GameManager.ResetCharacterSlotForSpawn` (CRE-046).
- Distances between creatures use batch 16's 3D helpers.
- New `NPCDefinition` fields go in `Clone` and the templates' `CopyDefinitionFields` (CRE-023); new `ItemData` fields in `ItemDatabase.CloneItem` and `ItemBuilder.CopyBaseProperties`.
- Write "not verified in Play mode" in commit bodies for anything only read.

### Step classes and how they are proven

- **PURE:** no behaviour change. Every hash is equal on `rules/*`, `smoke/*` and the three soaks, and the static verdicts are unchanged.
- **NEUTRAL:** adds tests, data, an option or a display that the default setting does not use. Same proof as PURE.
- **Behaviour narrow:** changes named situations only. Targeted tests, and each soak hash-equal or every moved seed's `ScenarioTraceDiff.FirstDivergence` landing on the named change.
- **Behaviour broad:** changes shared rules. Targeted tests, and every moved seed of the three soaks classified in the step's `docs/TESTING.md` 3.2 row.

**TEST BUDGET rule for every step.** Each step runs, in fresh Play sessions (`QueueFresh`), at seeds 1-5:

1. the new and changed scenarios;
2. every existing scenario of each subsystem it touches, by the globs its budget names;
3. the static suites covering the touched code, edit and Play passes;
4. the soaks it names, each as its own batch with `perSession=10`: `soak/dmg-random-encounters` 1-50, `soak/dmg-casters` 1-49, `soak/dmg-specials` 1-48. Never `soak/*` or `soak/dmg-*`.

A filter that matches no scenario makes `QueueFresh` refuse the whole call, so check each glob first.

Where a budget names scenarios and then the full set, read the named ones first. **"The full set"** means `rules/*`, `smoke/*` and all three soaks: about 30 minutes of Unity at the launch (17 for `rules/*`, half a minute for smoke, 12 for the soaks), two to three times that on a busy machine. **"The fair third"**, from step 17b to step 22d, also plays a third of each soak's seeds with `info=fair`: no exception, no unknown target, no pick outside the legal set, decision time within budget.

**Decision time budget.** It is measured on each soak's whole-run `aiTiming`, with no agent workflow or other heavy program running: a busy machine doubles the figures.

- **At the launch** (code of d1b711af, 2026-12-23; the soaks on a quiet machine, the rules run on a shared one), beside the figures that combat basics closed with, all in ms:

  | Run | Turns | p50 | p95 | Maximum | Combat basics' p95 | Its maximum |
  |---|---|---|---|---|---|---|
  | random soak 20261223-225510 | 727 | 1.43 | 4.67 | 23.1 | 16 | 105 |
  | caster soak 20261223-225846 | 1,250 | 1.83 | 13.98 | 89.6 | 29 | 328 |
  | specials soak 20261223-230314 | 1,200 | 1.41 | 5.16 | 53.4 | 16 | 163 |
  | `rules/*` 20261223-221341 | 3,608 | 0.91 | 5.08 | 95.8 | 15 | 212 |

- **While a run stays at or under combat basics' figures,** more than 25% over the launch in its p95 or maximum, counted over the whole batch, is a warning: the step reports it with its cause. The launch commit is about five times faster than this plan first assumed, so 25% is within the noise.
- **Above combat basics' figures** the limit is 25% over the launch, and a step that passes it stops. For the random soak the goal is a p95 of 16 ms, and **the stop** is 24 ms.
- **Keep the saving:** one search or one cached answer for each decision (see "The faster choice of moves"). The caster soak's time is mostly the choice of spells (2.9 of 4.6 seconds).

A step whose budget cannot run (Unity unavailable or attached to another project) returns blocked and keeps its edits. Never run scenarios in a Play session that ran static suites.

### Step table

A "b", "c" or "d" step is a part split off so that one agent can build and review it in one sitting. Number 11 is empty: it was the step for dark rooms, which Q1 took out. An ID marked "narrowed" or with a part in brackets stays open after its step; the issue ledger says what is left.

| # | Key | IDs | Class | Hash under open information |
|---|---|---|---|---|
| 1 | `fs-senses` | CRE-338, CRE-480; CRE-308, CRE-292, CRE-357, CHR-019 (data parts) | NEUTRAL | equal |
| 2 | `fs-look` | | PURE | equal |
| 3 | `fs-seen` | CMB-078, CMB-258, CMB-337, CMB-428, CRE-469, CRE-470, CRE-471, ITM-512, SPL-185, SPL-418, SPL-428, SPL-429, SPL-430, SPL-431, SPL-523; CMB-376, SPL-058, SPL-192, SPL-312 (narrowed) | Behaviour broad | moves |
| 3b | `fs-precision` | CMB-059, CMB-167, CMB-302, CMB-311, CMB-349, CMB-350, CMB-372, CMB-382, CHR-210, CHR-212, CRE-300; CHR-021, CMB-282 (narrowed) | Behaviour broad | moves |
| 4 | `fs-lines` | CMB-281, CMB-374, CRE-468, GRID-009, GRID-055, GRID-056, SPL-065; CRE-357 (narrowed) | Behaviour broad | moves |
| 4b | `fs-fog-moves` | CHR-249, CMB-411, SPL-208, SPL-469, SPL-470; CHR-021, CHR-183, GRID-039, ITM-331, SPL-206 (narrowed) | Behaviour narrow | moves |
| 5 | `fs-light` | CHR-019, CHR-183, CMB-342, GRID-039 (darkness parts) | NEUTRAL in bright light | equal |
| 5b | `fs-light-sources` | CRE-481; CMB-342, ITM-492, SPL-044, SPL-131, SPL-361 (narrowed) | NEUTRAL in bright light | equal |
| 6 | `fs-notice` | CMB-182, CMB-228, CMB-341, CMB-427; CMB-183, CMB-303, SPL-241, UI-072 (narrowed) | Behaviour broad | moves |
| 6b | `fs-hidden-monsters` | AI-049, AI-050, CRE-297, CRE-390, CRE-397; CRE-212 (narrowed) | Behaviour broad | moves |
| 7 | `fs-other-senses` | CRE-357, SPL-485; CHR-019, CRE-012, CRE-292, CRE-308, ITM-022, SPL-131 (narrowed) | Behaviour narrow | moves |
| 7b | `fs-calls` | | Behaviour narrow | moves |
| 8 | `fs-square-attack` | CMB-365, SPL-171; CMB-347, CMB-376, CMB-429 (narrowed) | Behaviour narrow | moves |
| 8b | `fs-square-click` | CMB-376, CMB-429; CMB-094 (attack half) | Behaviour narrow | moves |
| 9 | `fs-grope` | CMB-183, CMB-303, CMB-447, SPL-329 | Behaviour narrow | moves |
| 10 | `fs-contact` | CMB-028, CHR-256 (both narrowed) | Behaviour broad | moves |
| 12 | `fs-midpoint` | | Regression | |
| 13 | `fs-seam` | | PURE | equal |
| 13b | `fs-observer` | AI-092 | PURE | equal |
| 14 | `fs-memory` | | PURE | equal |
| 15 | `fs-frame` | | PURE | equal |
| 15b | `fs-provider` | | NEUTRAL | equal |
| 16 | `fs-view-board` | UI-054 (narrowed) | NEUTRAL | equal |
| 17 | `fs-roster` | | PURE | equal |
| 17b | `fs-first-fair` | | NEUTRAL | equal |
| 18 | `fs-moves` | AI-051 (narrowed) | PURE | equal |
| 19 | `fs-numbers-targets` | | PURE | equal |
| 20 | `fs-numbers-spells` | AI-011 | PURE | equal |
| 20b | `fs-numbers-maneuvers` | | PURE | equal |
| 21 | `fs-areas` | | PURE | equal |
| 22 | `fs-view-targets` | CMB-094, CMB-347 (narrowed) | NEUTRAL | equal |
| 22b | `fs-log-numbers` | UI-054 (narrowed) | NEUTRAL | equal |
| 22c | `fs-log-rest` | UI-054 (narrowed) | NEUTRAL | equal |
| 22d | `fs-log-names` | UI-072 (narrowed) | NEUTRAL | equal |
| 23 | `fs-lore` | CHR-257; SPL-507 (narrowed) | Behaviour narrow (first to cut) | moves with `lore=rule` only |
| 24 | `fs-fair` | AI-051, UI-054, CMB-094, CMB-347 | NEUTRAL in open; the default changes | equal |
| 25 | `fs-final` | | Regression | |

**Cut line, in drop order:**

1. Step 23. CHR-257 then stays open, and SPL-507 whole.
2. Step 10. CMB-028 then keeps sight, the special senses and DR35's waiting creatures at the start, and the MM's conditional skill bonuses stay unread.
3. The blindsense, tremorsense and light-sensitivity parts of step 7. CRE-308 then keeps tremorsense, and CRE-012 light sensitivity.
4. Step 9. CMB-183 (its second look), CMB-303, CMB-447 and SPL-329 then stay open, and the AI's only way to find a silent, still foe is to wait.

**Never cut:** every other step. In particular:

- Step 6 cannot go once step 3 is in, nor step 6b before step 6.
- Step 21 cannot go, because an AI that aims bursts at true squares is not fair.
- Steps 16 and 22-22d cannot go, because fair information is to become the default (Q5).

**Safe places to stop:** after step 12 (correct sight, open information), and after step 22d with open information left as the default. The batch stopped at the second on 2026-12-26.

### Stage 1: the rules of sight, the same for both settings

### 1. Senses as data (`fs-senses`)

IDs: closes CRE-338 and CRE-480; the data parts of CRE-308, CRE-292, CRE-357 and CHR-019. NEUTRAL: the new senses have no reader yet, and darkvision and scent keep their readers with the same answers.

Files: new `Character/Stats/CreatureSenses.cs`; `Character/Stats/CharacterStats.cs` (`HasDarkvision`, `DarkvisionRange`, `HasScent`); `Character/Creatures/NPCDatabase*.cs`; `NPCDefinition.Clone` and the templates' `CopyDefinitionFields`; `SkeletonTemplate`, `ZombieTemplate`, `LycanthropeTemplate`, `LycanthropeTemplateBase`; `RaceData.cs`, `RaceDatabase.cs`; `_Core/GameManager.NPCSetup.cs`; `Encounters/DungeonEncounterSpawner.cs`; the goggles and the robe of eyes (`WondrousItemFactory`, `Inventory`); the summon builder in `Spell/Resolution/GameManager.SpellCasting.cs`.

1. `SenseRules.TypeDefault` gives each creature type its senses (MM p.305-317). Each stat block states only its exceptions. This closes the darkvision and low-light gaps of F14 (27 and 60 before the creature data was corrected; F14 has the recount).
   - An animal from a dungeon encounter table also has darkvision: the DMG says that dungeon animals have developed it and prints no range (DMG p.76). It gets 60 feet (DR36), set in `DungeonEncounterSpawner.BuildSpawnDefinition` on the spawned copy only, and not for an entry with `CompanionOfEntry >= 0` (`CompanionOfNpc`). Summoned animals, companions and mounts keep the MM's senses (CRE-338). Do not set it in `GameManager.InitializeNPCFromDefinition`: summons go through it too.
2. Blindsight, blindsense, tremorsense, scent, sightlessness, light sensitivity, smell strength and own Spot DCs by MM entry (R17-R20).
   - `SeesInMagicalDarkness` goes by entry: bearded devil, erinyes and lemure (MM p.51, p.306; CRE-357). Never read it from the `Baatezu` tag: the chain devil carries the tag and the ability's text, and the MM gives it neither (MM p.53; CRE-174). The hellcat's entry does not give it.
   - The destrachan is sightless too. The darkmantle has blindsight 90 feet. Both perceive by hearing (MM p.38, p.50), and so do the dire bat and, by the same reading, the bat swarm with their blindsense (MM p.63, p.238): `SensesByHearing`, which step 7 reads for silence and deafness.
   - The record also holds constant true seeing (erinyes, MM p.54), a range for seeing the invisible (robe of eyes, 120 feet, DMG p.265) and the giant owl's sight, five times a human's in dim light (`LowLightShadowy` 5, MM p.205; `LowLightBright` 2, the low-light vision of a magical beast, MM p.311).
3. `NaturalHiding` for the four monsters of R18. Nothing reads it until step 6b.
4. Races, goggles, items that show the invisible, and templates feed the same record. No sense keeps two sources. A scroll or wand of See Invisibility does nothing today (ITM-487), so it feeds no sense until that is fixed.
5. `BaseCreatureId` is set for summoned creatures too. Gazes and stench read it already; no summon option has either today, so nothing changes. The suite asserts that.
6. The suite prints the light census of F23, computed from the data. Darkvision for dungeon animals should bring it below F23, which only strengthens Q1's answer. If it comes out higher, tell the owner.

Tests: `CreatureSensesTests`: every in-scope creature against its MM line, a dungeon rat with darkvision 60 beside a summoned one and an encounter row's companion without it, the chain devil without sight in magical darkness, templates, clones, summons, the census.

**Built 2026-12-23.** As planned, with these choices:

- The exceptions stand in one table by creature id, `Character/Creatures/MonsterSenseData.cs`, each line with its MM page; `NPCDatabase.Register` merges a line into `NPCDefinition.Senses`. A usual scent stays `HasScent = true` in the entry (now a view of the record), a race's senses stand in `RaceData.Senses`, the dragons' in `BuildDragonDefinition`. The sense tags that no rule read (`Darkvision60`, `Tremorsense30` and the like) are gone; `Sightless` stays, and the record reads it.
- Data corrected on the way: the giant crocodile and the monitor lizard have no scent (CRE-208 closed), the phasm, the yuan-ti halfblood and the brown bear do; wrong lines of text went (tremorsense of the phase spider and the phantom fungus, blindsight of the svirfneblin, darkvision of the ettin, 90 feet for the ogre mage's 60, see in darkness of the chain devil), and the robe of eyes has its darkvision.
- Delegated readings: the bat swarm's blindsense works by hearing, and the ghast's smell is overpowering (`docs/systems/RULES_COVERAGE.md` 4.1).
- A wild shape takes the druid's own extraordinary senses whether its race or its entry gave them (PHB p.197); `CreatureSenses.SupernaturalPart` is what stays. Alter Self does not take them yet (SPL-354).
- Not changed, because they would give another answer than today: `MirrorImageRules.IsSightless` and `HasTrueSeeing`, `GazeRules.IsSightless`, `CanSeeInvisible`.
- **One reader is not inert:** the AI's scent term (`AIService.GetPerceptionTargetingAdjustment`) keeps its code but answers differently against an invisible target for the five creatures whose scent was corrected: the giant crocodile and the monitor lizard (lost), the phasm, the yuan-ti halfblood and the brown bear (gained). No job of the rules, smoke or soak runs reaches it, so every hash is equal; a later hash move with one of the five and an invisible foe belongs to step 1.
- The rod of alertness's senses are an activated power that is not built.

TEST BUDGET: static `CreatureTemplateOnceTests`, `NPCTemplateSystemTests`, `NpcSlotReuseTests`, `SummonCreatureEntryTests`, `MirrorImageRulesTests`, `RacialTraitRulesTests`, `EncounterRowTests`, the new suite; the full set, hash-equal.

### 2. One sight rule (`fs-look`)

PURE. Files: new `Combat/Core/SightRules.cs`; `CharacterController.cs` (`CanVisuallyPerceive`, `GetMissChanceCore`).

1. `Look` reproduces `CanVisuallyPerceive`, its gaps included.
2. `GetMissChanceCore` splits into a visual part, with the options of F10, and the rest. A blinded attacker's 50% stays where it is until step 3. True Strike's exception stays as it is, errors included, until step 3. The whole-space test for an adjacent melee attacker (`PersistentAreaEffect.IsWholeSpaceInArea`) goes into the visual part.
3. `CanSee` keeps its body (F9).
4. `SightRulesGoldenTests` keeps a private copy of the old methods and compares old and new over generated cases: every effect, condition and zone, with and without an attacker, melee and ranged, outlined, without darkness. A later step changes a golden row only with its named cause.

**Built 2026-12-24.** As planned, with these choices:

- `Look` answers both questions. `SightRules.Sees` and `SightRules.Concealment` (internal) answer one of them each, so a caller that needs one half does not pay for both (a darkness line walk, a Wall of Fire lookup): `CanVisuallyPerceive` asks the first, `GetMissChanceCore` the second. A later step sends a yes-or-no sight question to `Sees`. `Sees` never depends on the query's `Ranged` option: it judges a cloud as the old sight test did, for a melee attack.
- The test for one tracked effect, with the whole-space test of an adjacent melee attacker, is `SightRules.EffectMissChance`. `CharacterController.EvaluateEffectMissChanceAgainstAttacker` stays for Blink and for `GetConcealmentDescription`, and forwards the rest to it. `SightRules.IsVisual` says which tracked effects hide a creature.
- `SightLook.Why` holds the name of the source ("Obscuring Mist"), not a sentence. Step 3 writes the log's wording around it.
- Not built, because nothing reads them yet: `LookFrom`, `SeesSquare`, `IsInvisibleTo` (built in step 3), `HasLineOfSight`, `IsBlindedByDarkness`, `IsClearField`, `ByBlindsight` and the causes `Sightless`, `Hidden`, `Dark` and `Shadowy`.
- **How a later step moves a golden row:** it adds a `NamedChange` to the suite's `Changes` list (its cause, the cases it covers, their new answer) and never edits the copy of the old code. A difference without a named change fails, and so does a change that moves no case. The copy holds its own bodies of `CanSeeInvisible`, `HasActiveInvisibilityEffect`, `IsOutlinedByGlitterdust`, `IsOutlinedByFaerieFire`, `GetBlinkMissChanceAgainst` and `HasGhostTouchWeapon`, so an edit of the live ones (steps 3 and 7) shows as a difference. It still asks the live game for the rest, and there both answers would move together: a step that changes or deletes one of those moves the old body into the copy first. They are `GazeRules.StanceMissChance` (step 3), `WardSaveLedger.IsHiddenFromUndead`, the zones' `GetConcealmentMissChance` and `IsWholeSpaceInArea`, Wall of Fire's and the darkness's `GetAttackConcealmentMissChance` (step 4), `HasCondition`, `IsIncorporeal`, and the data all of these read: a step that reshapes the invisibility or See Invisibility record (3, 7) also keeps the old reading of it in the copy.

TEST BUDGET: static `ConcealmentRulesTests`, `ConcealmentValueTests`, `InvisibilityRulesTests`, `SeeInvisibleRulesTests`, `BlurRulesTests`, `FaerieFireRulesTests`, `GazeRulesTests`, `MirrorImageRulesTests`, the golden suite; the full set, hash-equal.

### 3. Who is seen, and who can be targeted (`fs-seen`)

IDs: closes CMB-078, CMB-258, CMB-337, CMB-428, CRE-469, CRE-470, CRE-471, ITM-512, SPL-185, SPL-418, SPL-428, SPL-429, SPL-430, SPL-431 and SPL-523; narrows CMB-376 (all but the blinded creature's attacks), SPL-058 (Greater Invisibility), SPL-192 (the purge's lasting area) and SPL-312 (a blinded attacker's miss chance). Behaviour, *broad*. The largest step: build items 1 to 5 and see them green before item 6.

Files: `CharacterController.cs`; `Services/AIService.cs`; `AI/LastKnownPositionTracker.cs`; `Combat/Core/ThreatSystem.cs`, `PerceptionRules.cs` and `TouchAttackRules.cs`; `Combat/Maneuvers/SupportActions.cs` and `ChargeCore.cs`; `Spell/Resolution/GameManager.SpellCasting.cs` (`IsValidTargetForSpell`, Hypnotism) and `GameManager.CastCore.cs` (`CastStageTargetBlink`); `Spell/Casting/SpellCaster.cs` and `Spell/Casting/Core/BlinkCastRules.cs`; `AI/Valuation/TargetNumbers.cs` (`TouchNotConcealedChance`); `AI/AISpellcastingStrategist.cs` (`CanSeeSpellTarget`); `AI/Spellcasting/AiCastChoiceHeuristics.cs`; `_Core/GameManager.cs` and `GameManager.NPCTurns.cs`; `Combat/Special/GazeRules.cs`, `Combat/Actions/Executors/DefenseExecutors.cs` (the stance entry); `Equipment/Inventory/ScrollValidator.cs`; `GameManager_Spells_I.cs`, `Spell/StatusEffects/InvisibilitySphereEffect.cs`, `Spell/Effects/EffectService.cs` and `Services/DispelMagicService.cs` (invisibility and its end).

1. Each of the 17 `CanSee` calls gets its own question: does it see the creature, does it know the square, or what is the miss chance. `CanSee` goes. `ThreatSystem.PathThreats` keeps one sight answer for each enemy (`Seen`, for a withdraw's first square); it asks `Look`.
2. Incorporeal, blinking and displaced creatures are seen, can be targeted and provoke attacks of opportunity (DR16). A spell aimed at one blinking creature now reaches its 50% failure roll (`CastStageTargetBlink`, `BlinkCastRules`), and rolls it once: after that stage the touch roll of a ray or touch spell (`TouchAttackRules.MissesByConcealment`) leaves Blink out. A touch that did not pass the stage keeps it there (PHB p.206).
3. A blinded creature, or one with shut eyes, sees nobody. Until steps 8 and 8b a blinded attacker, melee or ranged, keeps today's target list, so it is not left without a target.
   - It still threatens, so it still flanks. But it makes no attack of opportunity (R1).
   - CB 1 built exactly this (the Blinded row keeps `PreventsAoO`; RULES_COVERAGE 4.1, 2026-12-19). This step keeps it when `CanSee` goes.
   - Its own 50% moves into `Look`, and both readers go: the attack core and `TouchAttackRules.MissesByConcealment` (CB 7; `SpellCaster.TouchAttackMissesByConcealment` forwards to it). The AI's `TargetNumbers.TouchNotConcealedChance` reads it too and asks `Look` instead. Improved Precise Shot still does not remove it (PHB p.96: less than total concealment only).
   - True Strike removes it on a weapon attack: it ignores the miss chance of a concealed target (PHB p.296), and from a blinded attacker everyone has total concealment (PHB p.152). It no longer removes what is not concealment (R1's table; CMB-337): the 50% of a blinking target, or 20% if the attacker sees the invisible (PHB p.206), the 50% of an incorporeal one, and Entropic Shield's 20% (DR40). `SightRulesGoldenTests` gets one case for each line of that table. Touch attacks and rays still do not read the spell (SPL-312).
   - Do this first: `IsBlind`, `IsDeaf` and `GetDeafnessSpellFailureChance` ask the conditions, not the Blindness/Deafness record, which outlives a cure (SPL-523). Step 6 builds on `IsDeaf`.
   - A blinded creature cannot read a scroll (DMG p.238, p.300): `ScrollValidator.Validate` refuses it, for the player and the AI (ITM-512).
   - **Gazers.** A blinded gazer has no gaze (DR39; CMB-428): `GazeRules.LookingTest`, `ActiveGazeRefusal`, `GazerInSight` and the AI's stance choice. A gazer may turn its gaze off and on as a free choice on its turn, eyes open (DMG p.294; CRE-470), through the gaze-stance entry.
   - **A stance holds for the round** (DMG p.294, MM p.309-310; CRE-469). The stance that met the turn-start save holds until the creature's next turn starts, its attacks of opportunity included. A looser one chosen meanwhile takes effect just before the next save; a stricter one at once, and it then holds the same way (DR38). So nobody shuts its eyes for the save and opens them to attack.
4. **Spells** (R14): the caster must see or touch the target, ally or enemy. A touch spell needs touch, not sight. A ray needs no sight either (PHB p.175): this test leaves it out, and it keeps today's answer until step 9 lets it name a square (SPL-329). The early returns that skip the test today go (Daze, the Charm, Dominate and Hold spells, Touch of Idiocy, the spells that change a person's shape).
5. A charge needs line of sight to its target at the start of the turn (R15).
6. **Invisibility.** From a ring, an Invisibility Sphere or Mislead it counts wherever Invisibility does (no ring can be activated in play yet: ITM-019). Every member of a sphere has the full benefit against those outside it (SPL-429), and members see each other (PHB p.245; SPL-431). An invisible creature cannot use a gaze, not even on a viewer that sees it (R18; CRE-471). Ask whether it is still invisible after outlines (Glitterdust, Faerie Fire) and an Invisibility Purge, not whether it carries a record of invisibility: outlined or purged, it counts as visible and its gaze works.
   - `IsInvisibleTo` reads one record for each source, and the record ends with its spell, however that ends (expiry, dispel, rest, leaving the sphere). Today a dispelled Greater Invisibility keeps its +2 (SPL-058), Invisibility under Greater Invisibility outlives an attack (SPL-418), and one who leaves a sphere stays invisible until the round ends (SPL-430).
   - Invisibility Purge works: nothing invisible stays unseen inside its radius while it is there, except a `PurgeProof` creature. The invisibility is suppressed, not ended (PHB p.245; SPL-428). The radius moves with the caster (SPL-192). Step 6b relies on it.
   - What ends Invisibility besides attacks and hostile spells (turning, breath, a feint) stays with SPL-432.

New scenarios: `rules/fs-incorporeal-seen-ui`, `-ai`; `rules/fs-displaced-takes-aoo`; `rules/fs-blind-caster-ui`, `-ai`; `rules/fs-blinded-no-charge-ui`, `-ai`; `rules/fs-unseen-ally-ranged-heal-refused`; `rules/fs-blinded-true-strike`; `rules/fs-blink-ray-one-roll`; `rules/fs-gazer-spares-allies-ui`; `rules/fs-stance-holds-ui`, `-ai`; `rules/fs-purge-reveals-ui`, `-ai`; `rules/fs-sphere-left`; `rules/fs-blinded-no-scroll-ui`, `-ai`.

TEST BUDGET:
- scenarios: `rules/*invisib*`, `rules/faerie-fire-*`, `rules/blinded-*`, `rules/charge-*`, `rules/incorporeal-*`, `rules/hide-from-undead-*`, `rules/gaze-*`, `rules/*scroll*`, `rules/cleave-*`, `rules/mirror-image-*`, `rules/cb-*`, `smoke/*`;
- static: the suites of step 2, plus `AttackLegalityTests`, `BlinkCastRulesTests`, `BlindnessDeafnessRulesTests`, `AuraTriggerTests`, `DispelMagicRulesTests`, `DispelMagicServiceTests`, `SpellTargetingServiceTests`, `AIProfileFrameworkTests` (its spell sight checks), `LastKnownPositionTrackerTests`, `FlankingReachRulesTests`, `HypnotismRulesTests`, `PathSearchTests`;
- the full set; every moved seed names one of the causes above.

**Built 2026-12-24 in two parts: items 1 to 5, then item 6** (its scenarios `rules/fs-purge-reveals-ui`, `-ai` and `rules/fs-sphere-left` with it; its notes are at the end of this list). Three small parts of item 6 were brought forward by the step's review, because items 1 to 5 alone would have made them worse: SPL-431 (members of one sphere see each other), the end of Greater Invisibility's record with its spell (its part of SPL-058), and a member outside its sphere is visible (SPL-430; the second part built the end of its record on movement). As planned, with these choices:

- The callers of `CanSee` ask one of four questions. *Sees it* (`SightRules.Sees`): `LastKnownPositionTracker.RecordSighting` and `AttemptListenChecks`, `AiCastChoiceHeuristics.VisibleEnemyEnergyThreat`, `PerceptionRules.ProcessTurnStart`, `DescribeChargeBlockingCreature`, the kiter's record of a square, two debug labels, Hypnotism, `UpdateEnemyLastKnownPositionForInvisibility` and the look after a move. *May aim an attack at it* (`SightRules.SeesOrStrikesBlind`): `CanLocateForRangedAttack` (or a pinpointed foe), the kiter's blind attack, `AIService.CanSeeTarget` and `GetPerceptionTargetingAdjustment`. *May aim this spell at it* (`SpellTargetingService.CanSeeOrTouch`): `IsValidTargetForSpell` and the AI's `CanFindSpellTarget`. *The miss chance*: `GetMissChance`.
- **The stopgap is one method,** `SightRules.SeesOrStrikesBlind`. Steps 8, 8b and 9 deleted it (done). It leaves out what Hide from Undead hides and, for shut eyes, the gazers they are shut against, as before.
- The miss chance has two public parts, `GetConcealmentMissChance` (what True Strike cancels and Improved Precise Shot weakens) and `GetNonConcealmentMissChance`; the attack core rolls the higher one left. `HasTotalConcealment` asks what hides a creature from view and nothing else. Step 3b's question, whether a source bars a sneak attack, is not answered yet.
- Thrown Produce Flame (range 0, a ranged touch attack) is aimed as a ray is. A ray or ranged touch spell at an unseen ally stays allowed, as before (step 9).
- A gazer's switch: the variants `gaze-off` and `gaze-on` of the gaze-stance entry, at once. The AI switches off while its allies in range stand to lose more hit points by the gaze than the foes it sees (`AIService.TryChooseGazeSwitchForAI`).
- A looser stance waits in `CharacterController.PendingGazeStance`; the stance button shows it.
- SPL-379 (Blink rolled twice for a ray) was closed by item 2 besides the listed issues.
- `rules/fs-unseen-ally-ranged-heal-refused` casts Remove Fear: the game has no ranged healing spell.
- `SightRules.SeesPastInvisibility(viewer, subject)` is the one test of what invisibility hides from whom, outlines aside; the attack bonus, the denied Dexterity and the Hide bonus read it. The second part replaced it with `IsInvisibleTo`. Blink keeps `CanSeeInvisible`: a shared sphere does not pierce it.
- The PC's target squares (`GameManager.GetSpellTargetsInCell`) leave out an enemy that a touch spell may legally reach but whose square the caster does not know, as the AI's choice does (`CanFindSpellTarget`); without it the highlight pointed out invisible foes. Stage 2's highlight filter keeps this test.
- Halt Undead is an area in the game but targets creatures (PHB p.238): its handler, and the AI's count of whom it would affect, skip an undead the caster does not see.
- Added by the review: `rules/fs-sphere-members-see`, `rules/fs-touch-hides-unseen-foe`, `rules/fs-blinded-no-halt-undead`, and `rules/fs-gazer-spares-allies-ai` beside its `-ui`.
- Golden rows moved under one named change, "step 3, R1 (a blinded viewer's own 50%)".

The second part (item 6, invisibility), as planned, with these choices:

- `SightRules.IsInvisibleTo(viewer, subject)` asks for a record that hides the subject from this viewer, and then that neither an outline nor a purge shows it. A null viewer asks "at all": Mirror Image and the gazer's bar use that form.
- The records are a list, `CharacterController.InvisibilityRecords`, one for each source; `ActiveInvisibilityEffect` is the latest. `StatusEffectManager` makes and ends the record of Invisibility, Greater Invisibility and Mislead with the tracked effect, so no handler sets one. The dismiss button ends the latest source only.
- A sphere's member is tested after every step (`InvisibilitySphereStepHook`), forced move, teleport and change of height (`InvisibilitySphereEffect.OnCreatureMoved`), and so are the members when the recipient moves.
- **A step that makes a creature invisible by nature (6b)** adds a record with no spell behind it, through `ApplyInvisibilityEffectData`; `PurgeProof` is read already.
- The purge is `InvisibilityPurgeEffect`, an emanation counted from the first corner of its caster's space, with line of effect. It no longer aims (`BestCreatureCentredOrigin` keeps Prayer as its one caller). The flag `CharacterStats.InvisibilityPurgeActive` is gone. The AI does not weigh the purge yet. Its caster's death does not end it (PHB p.176; the other emanations: SPL-577).
- A sphere and a ring now tell the enemies' memory where the creature vanished, as Invisibility did.
- The AI's stance and gaze-switch choices leave out an invisible gazer (`rules/fs-invisible-gazer-no-avert-ai`, added by the review); `StatusEffectIndicator` shows one icon for each record.
- Golden rows moved under "step 3 item 6, SPL-429 (a record of invisibility conceals)".

### 3b. Precision, lost Dexterity and Blind-Fight (`fs-precision`)

IDs: closes CMB-302, CMB-311, CMB-167, CMB-059, CMB-349, CMB-350, CMB-372, CMB-382, CHR-210, CHR-212 and CRE-300; closes the reroll and defense parts of Blind-Fight in CHR-021 (step 4b takes the speed); narrows CMB-282 (its sneak dice). Behaviour, *broad*.

Files: `CharacterController.cs` (the attack core, `ShouldDenyTargetDexToAC`, `BlinkDeniesDexToAC`, `IsTargetDeniedDexForSneakAttack`, grapple damage, `ResolveCoupDeGrace`, `ResolveDisarm`, `ResolveSunder`); `Combat/Core/TouchAttackRules.cs` (`UnseenAttacker.Capture`, `ArmorClass`, `MissesByConcealment`); `Combat/Core/AttackCalculator.cs` (`ShouldDenyDexToAC` has no caller in play: delete it or make it forward, with its tests); `Character/Classes/Ranger/RangerRules.cs`; `Character/Feats/FeatManager.cs` (`CanDeflectArrow`, `ShouldIgnoreConcealment`); `AI/Valuation/ManeuverOdds.cs`.

1. A sneak attack needs a target the attacker sees without concealment (R13). A rogue with See Invisibility may sneak attack an invisible foe (DR26). Three traps:
   - A blinded rogue gets none. Today every visual source returns 0 for a blinded attacker, so passing the attacker to the old gate would let it through; `Look` gives it 50%.
   - `Look.Concealment` is not enough. Displacement, the cloak of displacement and Blink stand outside it (DR16), yet they bar a sneak attack (PHB p.50, p.152, p.206, p.223), unless the attacker has True Seeing or the target is outlined (displacement), or the attacker sees the invisible (Blink). Entropic Shield is no concealment (DR40) and stops barring it. Ask the "bars a sneak attack" answer of R1's table, never the True Strike one.
   - A coup de grace adds sneak dice by the same test (DMG p.295; `sneakEligible` in `ResolveCoupDeGrace`).
2. Favored enemy damage is lost against an incorporeal target, against an invisible one the ranger cannot see (DR26), and while the ranger is blinded by darkness. Plain concealment does not stop it (R13).
3. A creature that cannot see its attacker, one in fog included (CMB-350), loses its Dexterity bonus to AC, and so can be sneak attacked, unless it has uncanny dodge, or Blind-Fight in melee (R8, DR25). Neither helps a creature that is itself blinded. Uncanny dodge also keeps the bonus against a blinking attacker, on weapon and touch attacks alike: the two shared predicates feed `UnseenAttacker.Capture` too (CMB-167, which CB 7 widened to touch attacks). The +2 to hit stays with invisibility and Blink (DR13).
   - It is one +2, not one for each, and none against a blinded or sightless target (PHB p.151, Table 8-5; CMB-372): `GetInvisibleAttackerBonus` and `GetBlinkAttackerBonus` become one answer.
   - The Dexterity bonus is lost once, however many reasons deny it, a grapple included (CMB-349: `deniedDexFromInvisibility`, `deniedDexFromBlink`, `totalDexDenied`).
   - Deflect Arrows fails against an attacker its user does not perceive (`Look`; PHB p.93, DR42; CHR-212).
4. Blind-Fight rerolls a concealment miss once in melee, with its two exceptions (R8). Every melee touch attack gets the reroll too: spells, trip, grapple, the Death domain touch, Lay on Hands (`TouchAttackRules.MissesByConcealment`, CB 7). The mislabelled die of CMB-059 gets its right name. Disarm, its counter and sunder roll the miss chance too, after a won opposed roll, as trip and grapple do (PHB p.152; `NonspellTouchMissesAfterHit`; CMB-382), and `ManeuverOdds` counts it. In the same method Improved Precise Shot drops a ray's concealment short of total (PHB p.96; CHR-210).

New scenarios: `rules/fs-sneak-through-darkness-refused`; `rules/fs-invisible-rogue-sneaks`; `rules/fs-see-invisible-rogue-sneaks`; `rules/fs-blinded-rogue-no-sneak`; `rules/fs-displaced-no-sneak`; `rules/fs-disarm-miss-chance-ui`, `-ai`; `rules/fs-deflect-unseen-arrow`; `rules/fs-blind-fight-reroll-ui`, `-ai`.

TEST BUDGET: static `RangerClassRulesTests`, `FlatFootedRulesTests`, `FlankingReachRulesTests`, `AttackCalculatorTests`, `CriticalDamageRulesTests`, `ConcealmentRulesTests`, `Phase1CombatFeatTests`, `CoupDeGraceRulesTests`, `ManeuverOddsTests`, `ManeuverChooserTests`; `rules/*invisib*`, `rules/*darkness*`, `rules/blinded-*`, `rules/incorporeal-*`, `rules/maneuver-*`, `rules/*sunder*`, `rules/*disarm*`, `rules/*coup-de-grace*`, `rules/cb-*`, `smoke/*`; the full set.

**Built 2026-12-24**, as planned, with these choices:

- `UnseenAttacker` (`Combat/Core/TouchAttackRules.cs`) is the one answer about an attacker its target does not see. `GetInvisibleAttackerBonus` and `ShouldDenyTargetDexToAC` forward to it and take the kind of attack, for the tests only (no attack calls them); `GetBlinkAttackerBonus`, `BlinkDeniesDexToAC` and `AttackCalculator.ShouldDenyDexToAC` are gone (CMB-048 with the last). It is captured once for a Manyshot volley.
- The sneak attack gate is `PrecisionRules.WhyNoSneakAttack` (`Combat/Core/PrecisionRules.cs`); both `HasConcealment` overloads are gone. An incorporeal body is an immunity (`IsTargetImmuneToSneakAttackDamage`), not concealment.
- The roll is `MissChanceRoll` (`Combat/Core/MissChanceRoll.cs`). Blind-Fight rerolls only when the concealment part is higher than the part that is none, so never for an incorporeal body's 50%.
- A disarm lost to the miss chance has failed, so the counter-disarm follows.
- **Step 5** fills two answers that say no today (DR2). `SightRules.IsBlindedByDarkness(creature)` is the creature's own: the lost Dexterity bonus and the +2 ask it already. `SightRules.IsHiddenByDarkness(viewer, subject)` is the pair's: favored enemy damage asks it already. The sneak attack asks neither: it follows `Look`, once `Look` knows the dark.
- The AI prices a counter-disarm against the disarmer as it is after its attack: `GetConcealmentMissChanceAfterAttacking` leaves out the invisibility that an attack ends (`InvisibilityEffectData.EndsByAttack`).
- **Step 7** gives True Seeing its answer on the miss chance of Blur and Displacement; the sneak attack gate has it already (`SightQuery.IgnoreBlur`, PHB p.206, p.223), without the 120 feet. It also replaces the sightless test in `UnseenAttacker.Capture` (`MirrorImageRules.IsSightless`: no +2 and no lost Dexterity bonus at any distance) by the range of blindsight.
- **Step 4** changes what hides an attacker in fog; `UnseenAttacker` follows `Look` by itself.

### 4. What blocks the view (`fs-lines`)

IDs: closes CMB-281, CMB-374, SPL-065, GRID-055, GRID-056, CRE-468 and GRID-009, whose line-of-effect half CB 9 built; narrows CRE-357 (magical darkness). Behaviour, *broad*: item 1 corrects line of effect as well as sight, so near walls it moves attacks, threat, flanking, charge ends, spells, gazes, auras and turning.

Files: `Spell/AreaEffects/CreatureLineOfEffect.cs`, `Combat/Core/CoverRules.cs`; `PersistentAreaEffect.cs`, the five cloud effects, `DarknessAreaEffect.cs`; `WallOfFireAreaEffect.cs`, `WallOfForceAreaEffect.cs`, `WallOfIceAreaEffect.cs`, `AoESystem.cs` (item 6 only); `SightRules.cs`; `CharacterController.cs` (`EvaluateEffectMissChanceAgainstAttacker`); `Combat/Core/RunRules.cs`; `Combat/Special/GazeRules.cs`, `AI/Valuation/GazeValue.cs`; the line of effect row of `docs/systems/RULES_COVERAGE.md` 4.1.

1. **One line test for effect and for sight** (R2). Line of effect is line of sight without the limits of vision (PHB p.176, p.310). It exists if any one line between the two spaces is clear, and a line that touches a blocking square is not clear. Today `CreatureLineOfEffect` lets a line pass along a wall's outer edge (GRID-055) and tries only the middle line when either creature is aloft (GRID-056). Correct `Compute` itself: no flag, and no second walk in `SightRules`.
   - Try the lines between nine points of each square: its corners drawn in by a hair, the middles of its edges and its centre. So a creature beside a wall is not cut off by its own corner. A blocking square counts with its edges. A wall one square wide then blocks two creatures on either side of it in the same row; today they see past it.
   - The same lines serve aloft. Each runs between the two creatures' middle heights, and a wall counts only below its top (RULES_COVERAGE 4.1).
   - `CoverRules` keeps the open-interior test (`IsLineBlocked`) for its corner and adjacent rules only (PHB p.150-151). `WallCover` answers for an aloft pair too: +4 AC and +2 on Reflex saves.
   - Sight is the same walk with other blockers: Wall of Fire and the zones' `SightEffect`. A Wall of Force hides nothing (`IGazeTransparentBlocker`), nor do a Wall of Ice and a Resilient Sphere (DR5).
   - The answers stay cached, and the walk stays free while nothing blocks (`LineOfEffectService.HasBlockers`). `ThreatSystem.PathThreats` keeps its line of effect and cover answers for one decision (`IsStopped`) and follows the corrected test by itself. Areas keep `AoESystem`'s own test.
   - **Concealment by squares** (R1) is a separate function: one crossed corner line is enough. It works aloft as on the ground.
2. Each zone states its `SightEffect`: the clouds of R6, sleet storm, Wall of Fire, magical darkness. The shared distance test (`PersistentAreaEffect.SightObscuringMissChance`) and the per-spell checks that call it go. Solid Fog, Stinking Cloud and Sleet Storm stop giving a flat 20% (F12: `EvaluateEffectMissChanceAgainstAttacker` asks only the mist and the fog cloud). An adjacent melee attacker still needs the target's whole space inside (`IsWholeSpaceInArea`). The run's test (`RunRules.ObscuresSight`, CB 13) reads `SightEffect` instead of its own list: `Cloud` and `Blocking` count, as today, `Opaque` and `MagicalDarkness` do not (DR20).
3. Wall of Fire hides what is behind it. The flat 20% miss chance that CB 9 kept goes.
4. Magical darkness follows DR3 (CMB-374). Creatures with `SeesInMagicalDarkness` ignore it, their own space inside it included (step 1, item 2).
5. A charge through fog now lacks sight of its target, even with Freedom of Movement (DR29). `rules/charge-through-solid-fog` pins today's answer: its Freedom of Movement half needs a target in view.
6. The unused wall statics of SPL-065 are deleted.
7. **Gazes in fog and magical darkness.** While the looker still sees the gazer, but with concealment, it has a 20% chance to need no save, rolled apart from the 50% for averted eyes (DMG p.294; CRE-468). With total concealment (more than 5 feet deep in fog, or in sleet) it sees no gazer: `LookingTest` says so, as today, and nothing is rolled (DR41). `rules/fs-gaze-in-mist` pins both distances. `GazeRules.ResolveGazeSave` rolls it for the turn-start gaze and the active gaze, and `GazeValue` counts it. Blur, displacement, Blink and the stance give no such chance. Step 5 adds dim light.

New scenarios: `rules/fs-fog-between-ui`, `-ai`; `rules/fs-solid-fog-hides`; `rules/fs-sleet-hides-adjacent`; `rules/fs-wall-of-fire-hides`; `rules/fs-darkness-attacker-at-edge`; `rules/fs-flier-above-mist`; `rules/fs-wall-end-blocks-ui`, `-ai`; `rules/fs-flier-past-wall-end`; `rules/fs-gaze-in-mist-ui`, `-ai`.

TEST BUDGET:
- scenarios: `rules/*darkness*`, `rules/daylight-*`, `rules/*wall*`, `rules/sphere-*`, `rules/turn-undead-*`, `rules/breath-*`, `rules/charge-through-*`, `rules/faerie-fire-*`, `rules/flier-*`, `rules/gaze-*`, `rules/cb-*`, `smoke/*`;
- static: `ConcealmentRulesTests`, `Area3DTests`, `AreaControlSpellsTests`, `ConcealmentValueTests`, `MovementLegalityTests`, `AttackLegalityTests`, `GazeRulesTests`, `AuraTriggerTests`, `BreathModeTests`, `FlankingReachRulesTests`, `PathSearchTests`, the golden suite with its named changes. In `AttackLegalityTests` the rows that pin the old lines change, each with its reason: `TestLineOfEffectGroundCorners`, `TestLineOfEffectAloftUsesMiddles`, `TestLineOfEffectCacheFollowsBlockers`, and the wall-end row of the cover tests;
- the full set; every moved seed names its item. Item 1 can move a fight only while a wall or sphere stands.

**Built 2026-12-24**, as planned, with these choices:

- The zones' geometry is a new file, `Combat/Core/SightZones.cs`; `SightRules.Look` asks it, and so does the AI for a darkness it thinks of casting (`SightZones.Conceals`, with the believed spaces). It reads the zones again when a stamp of them changes, so no zone has to announce anything; a test that changes squares in place calls `Invalidate`.
- `CreatureLineOfEffect.AnyClearLine` takes the test as a struct (`ILineTest`), so effect and sight walk the same lines and nothing is allocated. A square that either creature stands in never blocks it.
- The spells still leave their mark (an `ActiveSpellEffect` with a miss chance) on the creatures inside. It speaks only for the query without a viewer; with one, the lines decide.
- **Readings of the step** (RULES_COVERAGE 4.1): fog one square deep hides nothing straight across, but is more than 5 ft. on a slant; between two creatures on the ground its depth is counted flat; a creature in the area by any of its squares is concealed at range; a target partly past the end of a Wall of Fire is concealed (20%) at range; a creature in the wall's own square neither hides nor is hidden by it.
- **Unseen neighbours** (corrected in the step's review). Standing next to an unseen creature does not tell its square: the DMG has one grope or listen for it (p.295, R9, R12). In sleet a neighbour is struck at 50% in the square where it was last seen or has been pinpointed; one that walked up unseen is missed without a roll, as an invisible one is today, until step 6 lets a struck creature learn its attacker's square (CMB-303) and step 8 lets an attack name a square. Cleave offers no neighbour that is neither seen nor pinpointed. `rules/fs-sleet-moved-neighbour-ui` and `-ai` pin it. The player is offered no ranged target that is unseen and not pinpointed. Attacks at a believed square stay with step 8.
- The gaze's d% has its own dice context, "Gaze obscured", and its own mark, `SpecialTrace.GazeObscured`; it is rolled before the 50% for averted eyes.
- `rules/charge-through-solid-fog` and `rules/charge-through-sleet-storm` were laid out anew (DR29): first the zone leaves the dummy in view, and Freedom of Movement (and an incorporeal body, for sleet) lifts the bar on the terrain; then a second zone hides the dummy, and neither helps.
- The soaks hold one cloud and one darkness that touch sight, and no wall or sphere, so item 1 is proved by the scenarios and suites alone.
- **Step 5** adds dim light to `SightRules.ObscuredPercent`; **step 7** gives `SightZones`' callers blindsight and true seeing.

### 4b. Moving in fog (`fs-fog-moves`)

IDs: closes SPL-208, SPL-469, SPL-470, CHR-249 and CMB-411; narrows CHR-183, GRID-039, ITM-331 (the fogs' part), SPL-206 (Sleet Storm's half speed) and CHR-021 (Blind-Fight's speed). Behaviour, *narrow*: only creatures in or next to fog, and blinded ones.

Files: `Grid/MovementTerrain.cs`, `SquareGridUtils` (`StepCost`), `Grid/PathSearch.cs` (`IsSlow`, `Search`, `PathCost`), `Grid/AerialMovementRules.cs`; `Services/MovementService.cs`; `Combat/Maneuvers/ChargeCore.cs`; `Spell/AreaEffects/SolidFogAreaEffect.cs`, `Character/Stats/CharacterStats.cs` (`EffectiveSpeedFeet`, `ConditionMovementMultiplier`); `Combat/Core/AttackLegality.cs`, `FallingRules.cs`; `Combat/Actions/ActionIds.cs`, `ActionCatalog.cs`, the legal action set and the move executor (`Combat/Actions/Executors/GameManager.MoveAction.cs`); `UI/Combat/ActionButtonPanel.cs`; `GameManager.CombatActions.cs`; `AIService.cs`.

1. Fog doubles the cost of movement, several hampering conditions multiply, and nobody runs or charges through it (R6). CB 13 already refuses the run (`RunRules.IsSightObscuredAt`), and Solid Fog and Sleet Storm already bar a charge line (`MovementTerrain.ZoneHindersMovement`); the charge refusal is new for the other clouds (CMB-411) and for darkness.
   - **The step cost takes a factor.** Today `StepCost` takes "difficult terrain" as a yes or no, and `PathSearch` keeps it as one bit for each square, so fog on bad ground could not cost four times. The model:
     - The factor of a square for a mover is the product of the conditions that hamper it there, with no cap (PHB p.163): difficult terrain 2, poor visibility 2. Table 9-4 has darkness and fog as one condition, so a dark square in fog counts poor visibility once. Obstacles stay with CHR-183.
     - An orthogonal step costs the factor. A diagonal step into a hampered square costs one and a half times the factor: 3 at x2, exactly as today (PHB p.148, GRID-013), and 6 at x4. It still counts in the 1-2-1 alternation, which only unhampered diagonals pay.
     - Blind-Fight makes the poor-visibility factor 4/3, which is three quarters of the speed (PHB p.89). So costs add up in thirds of a square: 4 thirds orthogonal and 6 diagonal in fog, 8 and 12 in fog on bad ground. The running total is rounded up to whole squares where it is compared with the speed or spent, so every other mover's costs stay the whole numbers of today. If the search's weights need thirds, all of them scale together (the threat penalty and the heuristic too), or its choice of path changes.
     - One answer for each square and mover serves the search's weights, its path cost, `CalculatePathCost`, the executor's step and `AerialMovementRules.PlanFlight`, through which a flier in fog pays. `CharacterController.TrackFlightStep` keeps the plain 5-10-5 distance: it measures the forward and level flight covered, not the movement spent (DMG p.20). `PathSearch` asks for each square once in a search, as now.
     - Record in RULES_COVERAGE 4.1 the diagonal at x4, darkness and fog as one condition, and the rounding.
   - The doubled cost asks the same test as the run and the step (`RunRules.IsSightObscuredAt`), so Sleet Storm counts. That is the half speed its own text sets (PHB p.280; DR33), so the two are never multiplied. (As built, the half is the ice's: see the review's correction below.) The Balance check and the fall stay with SPL-206.
   - **No 5-foot step** into or out of a fogged square, nor by a blinded creature (PHB p.144, p.163, p.304; DR22). `MovementService.IsValidAdjacentStepDestination` asks `RunRules.IsSightObscuredAt`, for the step only and not for a crawl. Creatures held to half speed by other causes stay with GRID-039.
   - Blind-Fight halves the loss, to three quarters of the speed (R8), for fog and for the Blinded condition alike (PHB p.89): for fog in the step cost above, for the Blinded condition on the speed (`ConditionMovementMultiplier`, 0.75 for 0.5).
   - An incorporeal creature moves at full speed even when it cannot see (MM p.311): fog and blindness neither slow it (CHR-249) nor bar its step. Solid Fog's own rule (item 2) does bind it.
2. Solid Fog gets its own rule, which the game lacks: 5 feet of progress whatever the speed, and no 5-foot step in it, for an incorporeal creature too (R6, DR33). Before the step it halved the speed (`SolidFogAreaEffect.SpeedMultiplier`, gone; SPL-208).
   - **Freedom of Movement** (DR29; ITM-331) lifts, in every spell's fog and in Sleet Storm, the doubled cost and item 1's bar on the 5-foot step, and in Solid Fog the speed of 5 feet and the -2 on melee attack and damage rolls too (PHB p.233, p.281; `MovementTerrain.IgnoresMagicalImpediment`, `GetMeleeAttackPenaltyFor`, `GetMeleeDamagePenaltyFor`). It gives no sight: concealment stays, a run is refused, a charge needs its target in view, and Solid Fog still stops ranged weapon attacks.
   - No ranged or thrown weapon attack works when the attacker, the target or every line between them is in the fog; rays and the like do (PHB p.281; SPL-469). `AttackLegality.Check` refuses it for the player and the AI alike. `SolidFogAreaEffect.BlocksRangedAttack` has no caller today. Step 8 repeats the bar for an attack at a square.
   - A fall loses 1d6 of damage for each 10 feet of fog it passes through (PHB p.281; SPL-470; `FallingRules.Fall`).
3. A creature too slow for one square may move 5 feet as a full-round action that provokes (R6). It is a catalog action, so both the player and the AI get it. It cannot cross impassable terrain, and a creature that may not move at all (paralyzed, held) cannot take it (PHB p.163). Without it, a slow creature in fog on bad ground could not move at all.

New scenarios: `rules/fs-fog-slows-ui`, `-ai`; `rules/fs-too-slow-full-round-ui`, `-ai`; `rules/fs-freedom-in-fog` (full speed in Solid Fog and Fog Cloud, the arrow still stopped); `rules/fs-five-foot-in-fog-ui`, `-ai` (refused, but allowed with Freedom of Movement); `rules/fs-solid-fog-stops-arrow-ui`, `-ai`; `rules/fs-fall-through-solid-fog`; `rules/fs-blinded-wraith-full-speed` (and 5 feet in Solid Fog); `rules/fs-blind-fight-fog-speed`; `rules/fs-no-charge-across-fog` (the target in view, the line through fog).

TEST BUDGET: `MovementLegalityTests` (new rows: the x2 diagonal still costs 3, x4 costs 4 and 6, four squares of fog with Blind-Fight cost 6 squares), `PathSearchTests` (its plain search learns the new cost), `CoreConditionRulesTests` (it pins the Blinded row's half speed), `Phase1CombatFeatTests`, `AerialMovementRulesTests`, `ActionCatalogTests`, `ActionPanelParityTests`, `AttackLegalityTests`, `FallingRulesTests`, `WeaponDamageModifierTests`; `rules/charge-through-*`, `rules/movement-aoo-withdraw*`, `rules/five-foot-*`, `rules/flier-*`, `rules/blinded-*`, `rules/incorporeal-*`, `rules/*falls*`, `rules/cb-*`; the full set.

**Built 2026-12-24**, as planned, with these choices:

- The price of a square is a new file, `Grid/MoveCost.cs`: `MoveCost.Into` answers a `SquareCost` in thirds of a square, and `MoveCount` adds up a route and rounds it. `SquareGridUtils`, `PathSearch`, `PlanFlight`, the executor's step, a stalling flier's dive and the AI's choice of height all ask it. What the fogs do to a mover is `MovementTerrain.FogAt` (none, poor visibility, Solid Fog), tested over its whole space at its height, and it answers at once while no fog stands.
- **Solid Fog as a price, not a speed.** One square costs one whole move at the mover's speed, a diagonal too. So the 5 ft. hold on any route in and out, and for fliers up and down, and the speed itself is untouched.
- **A blinded creature pays once** for not seeing, with its speed; fog costs it nothing more.
- **Sleet's half speed is the ice's** (review, 2026-12-24): a walker pays double there with Blind-Fight and while blinded too (`MovementTerrain.WalksOnSleetIce`), and its sleet costs nothing on top; a flier is over the ice and pays as in fog. The first build priced sleet as fog alone, so Blind-Fight and blindness eased it.
- **The player's gates judge the attack chosen** (review, 2026-12-24): the click, the retarget, the off-hand click and the attack entry pass the UI's own intent to `AttackLegality.Check`, as the executor does. So Solid Fog refuses a throw at a neighbour before Sanctuary ends, and a javelin in the main hand does not bar the off-hand dagger's stab (`rules/fs-solid-fog-stops-throw-ui`).
- **The charge** needed no change of its own: `MovementTerrain.Classify` names every fog as a hindrance, and the charge asks it. Sleet's reason reads "a sleet storm" now, for its ice hinders nobody that its sleet does not.
- **The 5-foot full-round move** is the catalog's `minimum-move` (`Combat/Core/MinimumMoveRules.cs`), which shares the run's request, payment and square selection (`MoveRequest.ForUiFullRound`, `TrySpendFullRoundMove`). The PC's button shows only while the creature is too slow. The AI takes it at the end of its own routine, toward its best foe out of weapon range (`AIService.TryMinimumMoveTurn`), and a fleeing creature away from its fear.
- **Ranged attacks:** the bar sits in the legality test's line of effect part, so it needs no new flag. It has a throw of a melee weapon in it too, when the target is out of reach.
- A levitating creature moves only 5 ft. at a time through Solid Fog (`FallingRules.CanLevitateMove`), which the plan did not name.
- **The random soak's seed 23 is a Stalemate now:** the slower way out of a Stinking Cloud lets everybody fail its save, and the nausea never ends (SPL-473, not this step's).
- **Step 5** adds darkness to `MovementTerrain.FogAt` as the same poor visibility, never counted twice.

### 5. Light, and the dark (`fs-light`)

IDs: narrows CHR-019, CHR-183, CMB-342 and GRID-039 (its darkness half). NEUTRAL: every fight is bright, so nothing changes in play.

Files: new `Combat/Core/LightField.cs`; `Spell/AreaEffects/LightAgainstDarkness.cs`, `DaylightAreaEffect.cs`; `SightRules.cs`; `Services/MovementService.cs`, `Grid/MovementTerrain.cs`, `Grid/PathSearch.cs`, `Combat/Core/RunRules.cs`; `GazeRules.cs`, `AI/Valuation/GazeValue.cs`; `ScrollValidator.cs`; the tile tint; `Tests/Scenarios/ScenarioRunner.cs`.

1. The field, its sources (a creature, an item or a square) and its resets between fights. `Look` reads the light at the subject's square (DR1), with the viewer's low-light vision and darkvision.
2. **Blinded by darkness** (R4, DR2). Per pair: miss chance, precision damage, gazes. Per creature: double cost for each dark square entered (step 4b's poor-visibility factor; a dark square in fog counts it once), no run (`RunRules.IsSightObscuredAt` also counts dark squares), charge, 5-foot step (the same test, step 4b) or withdraw, -2 AC and no Dexterity bonus, the skill penalties, and no reading of scrolls (step 3's test). Blind-Fight halves the speed loss and an incorporeal creature has none, as in fog (step 4b).
   - A gazer in shadowy light has concealment, so the looker gets step 4's chance to need no save (DMG p.294).
3. The harness option `light=bright|shadowy|dark`, and a pin a scenario can set. Dark squares get a dim tint.

New scenarios, each pinned to dark: `rules/fs-low-light-doubles`; `rules/fs-darkvision-edge`; `rules/fs-dark-blinds-ui`, `-ai`; `rules/fs-dark-archer-sees-lit-foe`; and, pinned to shadowy, `rules/fs-gaze-in-dim-light`.

TEST BUDGET: `LightFieldTests` (new), `MovementLegalityTests`, `PathSearchTests`, `GazeRulesTests`, `ConcealmentRulesTests`; `rules/*darkness*`, `rules/daylight-*`, `rules/movement-aoo-withdraw*`, `rules/five-foot-*`; the full set, hash-equal.

**Built 2026-12-24**, as planned, with these choices:

- **`LightField`** answers for a square (`At`), for a pair of spaces (`For`, darkvision included) and for a creature (`IsDarkFor`, a square it enters; `StandsInTheDark`, its whole space). `CanHide` is false while the ambient light is bright, and then nothing else is asked: that is why no bright fight can change. Light goes through walls, as the plan says nothing of shadows. Sources carry a spell level, so step 5b's Light and Continual Flame go out inside a Darkness and shine again outside of themselves.
- **`IsHiddenByDarkness`** is the pair's question and `IsBlindedByDarkness` the creature's. `CannotUseEyesOn` joins the first with the Blinded condition, for Blink, the invisible attacker's +2, the last-known squares.
- **Darkness is `MovementTerrain.FogAt`'s poor visibility**, so the step cost, the flier's climb, the 5-foot step, the run, the charge line and the 5-foot full-round move all read it with no change of their own; `PathSearch.cs` needed none. `DaylightAreaEffect.cs` changes in step 5b (its dim ring).
- **Readings of the step** (RULES_COVERAGE 4.1): a dimly lit room is bright to low-light vision; a creature half in the light is seen at 20%; darkness and a Sleet Storm's ice multiply; Freedom of Movement does not help; Faerie Fire's outline shows its bearer in ordinary darkness; a gaze needs both sights.
- **A creature that the dark blinds still strikes a foe's true square** (`SightRules.SeesOrStrikesBlind`), as a blinded one does (CMB-376): **steps 8 and 8b** must take both, and there DR10's random square belongs (done). A creature in the light gets no such help against a foe in the dark.
- **For step 7:** blindsight and true seeing do not help in the dark yet; `LightField.For` and `IsDarkFor` are the places. Done.
- **The tint** (`UI/Presentation/LightTint.cs`) shows ordinary eyes' light on the ground, one picture for the whole party, not what each member sees. It is a beat of `CombatPresentation`. **Step 5b** must also call `LightField.Changed()` when a creature that bears a light has moved.
- **A light spell in magical darkness** (added in the step's review): `LightField.ShinesInDarkness` alone decides whether a source keeps a square of a Darkness lit, for the light of the square and for the concealment (`SightZones.Area`, `LightAgainstDarkness.IsMagicallyDark`), at every height, in a bright room too, and farther for low-light vision. SightZones notices a bearer that walks by itself, through its stamp. Until step 5b no source is in play.
- **Known gap of the AI's estimate in dark fights only:** `ConcealmentValue.ZoneValue` takes the higher of the present miss chance and 20% for a Darkness it might cast, so it does not see that the spell's dim light helps whoever stands in a dark room. It stays with the dark random fights (CMB-342).
- **-4 on Search** came with the skill penalties, for the Blinded condition too (CMB-228 narrowed; nothing in play rolls Search). The automatic failure of checks that need sight is step 6's, and has to cover a creature that darkness blinds.
- The harness clears the light after each job, and `TestHelpers.InLight` does so after a test body.

### 5b. Torches and light spells (`fs-light-sources`)

IDs: closes CRE-481; narrows SPL-361, SPL-131, SPL-044 (Light), CMB-342 and ITM-492 (the light sources). NEUTRAL in bright light.

Files: the light spells' registry lines and manifest rows; `ItemData.cs`, `ItemDatabase.cs`, `ItemIDs`; a light field on `NPCDefinition`, cloned everywhere (CRE-023); `Grid/SquareCell.cs` (items on the ground).

1. Light, Continual Flame, Dancing Lights, Daylight and the Darkvision spell act on the field or the senses. Light is cast on a touched object. It gives no light while it is inside magical darkness and shines again outside, so entering never ends the spell (PHB p.248); today it is a Self spell without effect. Daylight is bright to 60 feet and dim for 60 more (PHB p.216). Their handlers keep the tracked effect and print today's line, or the hashes move.
2. Every source of PHB Table 9-7 (p.165) gets its radii: torch, candle, common lamp, bullseye lantern (a cone), hooded lantern, sunrod, everburning torch. Only the torch has an item today; the others get item rows, outside every random table, so that no treasure roll moves. A torch in hand burns, as today: the action to light it (PHB p.126) would change bright fights and stays with ITM-504.
3. Light sources can be carried, dropped and seen. A light on an invisible creature still shines (R3). The lantern archon and the will-o'-wisp glow like a torch (MM p.16, p.256; CRE-481), and a creature outlined by Faerie Fire like a candle (PHB p.229). Sleet Storm puts out torches (R6), through a lit state on the torch and one shared helper that puts out flames, which Gust of Wind (CMB-300) and a hovering creature's cloud (CRE-444) can call later. A dropped torch keeps burning (DR18).

New scenarios, pinned to dark: `rules/fs-torch-radius`; `rules/fs-light-spell-ui`, `-ai`; `rules/fs-dropped-torch-burns`; `rules/fs-archon-lights-dark`.

TEST BUDGET: `LightFieldTests`, `SpellHandlerRegistryTests`, `SpellRoutingGoldenTests`, `AreaRoutingTests`, `SpellBuffDispatchTests` (it pins how Continual Flame and Dancing Lights apply today), `SpellDurationRulesTests`; `rules/ai-no-light-in-combat`, `rules/*darkness*`, `rules/daylight-*`; the full set, hash-equal.

**Built 2026-12-24**, as planned, with these choices:

- **One rule finds what shines.** `LightBearers.Sync(creature)` makes the sources in `LightField` match what the creature bears now: its glow, the lights in its hands, its tracked light spells. It is called where those change (`Inventory.RecalculateStats`, `StatusEffectManager` when a light spell starts or ends, the spawn, the start of a battle), so a light from a ring, a staff or a scroll shines too. **So no spell handler was added** and the registry and its manifest rows are as before; the four light spells keep their tracked effect and their log line. `LightEmission` is the table.
- **The Darkvision spell** is read by `SenseRules.Of(controller)`. `DaylightAreaEffect` adds one source for its ring from 60 to 120 ft.
- **Data that moved, on purpose:** Light is a touch spell on an ally or oneself (it was Self; one row of `spell-routing-golden.json`), Light and Dancing Lights have the Light descriptor and are dismissible (SPL-212), and Light and Darkvision are no placeholders. The last has two effects outside of fights: scrolls and wands of both and a potion of Darkvision are now sold and can be crafted, and a cleric, druid or adept whose orisons the game chooses may prepare Light.
- **Everything new is outside the random tables.** The everburning torch that a hoard may hold was a row already; now it can be held.
- **Readings** (RULES_COVERAGE 4.1): which flames sleet puts out and for how long, where a bullseye lantern points, Light on something worn, Dancing Lights at the caster, a light spell inside a darkness, the glow of the dead.
- **After the review** (2026-12-24): the giant fire beetle glows too (MM p.285, 10 ft, also when dead), and Fire Shield (PHB p.230) and Flaming Sphere (PHB p.232) shed light; a cleric's Continual Flame counts as 3rd level (`ActiveSpellEffect.CastSpellLevel`); Light and Continual Flame go dark with the gear that melds into a wild shape; a pushed or dragged bearer's lantern does not turn, one that uses a maneuver or a spell on a foe does; every change of a bearer's place, height or life refreshes the tint. Of the light spells only Light gives no light beyond a darkness it lies in (PHB p.248).
- **For step 7:** the Darkvision spell comes in `SenseRules.Of(controller)`, not in the record of the creature.
- **Left open:** a torch that is out still deals its fire damage (ITM-504), since the lit state of a weapon would change bright fights after a Sleet Storm.

### 6. Noticing the unseen (`fs-notice`)

IDs: closes CMB-182, CMB-228, CMB-341 and CMB-427; narrows CMB-183 (step 9 builds the second look), CMB-303, SPL-241 (the Listen and Spot penalty) and UI-072 (the turn-start rolls). Behaviour, *broad*. The hardest step of the batch.

Files: new `Combat/Core/NoticeRules.cs` and `SightRecorder.cs`; `Combat/Core/PerceptionRules.cs`; `AI/LastKnownPositionTracker.cs`; `_Core/GameManager.AttackResolved.cs`, `GameManager.cs` (the vanishing caster), `GameManager.NPCTurns.cs`; `Services/AIService.cs`; `Character/Stats/CharacterStats.cs` (skill checks while blinded).

1. The DCs of R9 over CB's skill totals (CB 10b-10c) and its hearing helpers (`EncounterAwareness.CannotHear`, `InaudibleReason`, `DistanceFeet`, `DistanceDcModifier`). One Listen roll per observer and round, and a Spot roll only on a new chance and only for an invisible foe, one die for all foes that work together and +2 against a remembered one (DR7). A listener for which `CannotHear` holds rolls nothing, and a foe for which `CannotBeHeard` holds is left out, so the DC of 0 never applies to one that makes no sound. The Listen table serves for every unseen foe (DR21). Against an invisible foe the DMG's -4 and -20 for speed replace the PHB's -5 and -20 on the Move Silently roll that this step adds (DR24); against other unseen foes the PHB's penalties stand. One Move Silently roll per moving creature and round, shared by all listeners. Today's Spot roll against Hide for creatures with See Invisibility goes: they see the invisible, and fog hides it from them like anyone else (PHB p.275; CMB-341). A foe that is also displaced or incorporeal is plainly seen since step 3 and needs no roll. Listen against Move Silently still succeeds on a tie, because the listener has to meet the result (PHB p.64, DMG p.295).
2. A check has three results (R9): something is there; beaten by 10, also the direction; beaten by 20, the square. The step at 10 is a reading for RULES_COVERAGE 4.1, and the direction is kept as in item 4. A foe never seen before can be noticed.
3. `SightRecorder`, `NoticeRules` and (step 7b) `CallRules` become the only writers of sightings. The writes inside AI choice code and inside the attack go (F16). On a field where nothing can hide, the recorder notes squares without calling `Look`. A sighting or pinpoint is a square and a height, so a flier that climbs or dives in its own column has left the believed place (DMG p.295; CMB-430, closed in step 8): the tracker stores the height already, but no test reads it. A pinpoint lasts until the observer's next turn begins or it learns better, never because the creature left (F8, DR8); `LastKnownPositionTrackerTests` pins the old answer and changes with it.
4. A struck creature learns its attacker's square, or the general area if the reach was over 5 feet, or only a direction from a ranged attack (R12, DR9). A direction is a log line and a presence, never a square, and the AI's search may use it as the player can (DR11). A creature that sees another vanish knows its last square.
5. Penalties: fascinated, dazzled and blinded creatures (R9, DMG p.300), as far as CB's totals do not carry them (`CharacterStats.GetConditionSkillModifier` has the fascinated and dazzled ones); -4 on Search while blinded; -5 on Listen and Spot under Lullaby, whose tracked effect only the sleep saves read today (PHB p.249, SPL-241). Ice Storm's -4 on Listen (PHB p.243) waits for the spell's zone (SPL-206). The -10 of a sleeper waits for natural sleep (CMB-441).
6. Movement that skips `NotifyCharacterMovement` gets the call: teleports, a wall's push, a change of height.

New scenarios: `rules/fs-hear-presence-ui`, `-ai`; `rules/fs-hear-direction-by-10`; `rules/fs-pinpoint-by-20`; `rules/fs-struck-knows-square`; `rules/fs-shot-gives-direction`; `rules/fs-spot-needs-new-chance`; `rules/fs-no-spot-into-fog`; `rules/fs-unseen-flier-climbs-away`.

TEST BUDGET: `NoticeRulesTests` (new), `LastKnownPositionTrackerTests`, `NpcSkillFallbackTests`, `SeeInvisibleRulesTests`, `AIProfileFrameworkTests`; `rules/*invisib*`, `rules/hide-from-undead-*`, `rules/imp-*`, `rules/specials-spawn-*`, `smoke/*`; the full set. Report stalemates before and after.

**Built 2026-12-24**, as planned, with these choices:

- **What can be noticed is reported, not guessed.** Each creature's tracker holds what it did lately (`NoticeableActivity`: fought or spoke, moved and how fast, acted). The action code calls `NoticeRules.FoughtOrSpoke` and `Moved`; the end of a turn marks who acted. "Since the observer's last turn" is read from a counter, not from rounds, so delayed and lost turns count right.
- **A first look at the battle start.** `SightRecorder.StartOfBattle` notes where every combatant sees the others, and forgets what they did before the fight. So a foe that vanishes before an observer's first turn leaves a remembered square, and a creature warded by Hide from Undead in the first round too.
- **`SightRecorder` hangs on `NotifyCharacterMovement`** and looks at each step of a move. Teleports, a wall's push and a change of height call it now (item 6); a creature moved by others makes no noise of its own.
- **CMB-430 is closed here:** both tests of a believed place compare the height, and the log names it. Step 8 has the attack at a square left.
- **Being struck** covers weapon attacks, the maneuvers in melee (a trip or grapple as soon as its touch hits, though the check after it is lost), a touch spell or ray that hits, Produce Flame, Death Touch, Lay on Hands on an undead, a counter-trip and a swarm's damage. A second arrow from the same side prints no second line. `rules/fs-spell-touch-tells` and `rules/fs-death-touch-tells` were added for them.
- **Command words are heard:** rings, wondrous items, staves and wands, and scrolls resolved outside the cast core.
- **What is seen is kept up to date** between turns too: everybody looks at the end of every turn, when an invisibility ends and at a visible striker (`rules/fs-attack-reveals-square`), so a foe that attacks, shows itself and vanishes again leaves the square it was seen in.
- **Pace over both legs:** Spring Attack and Shot on the Run count their whole path (`rules/fs-spring-attack-pace`), and an overrun reports its noise once, by the squares walked.
- **A teleport out of reach ends an Improved Grab hold;** until then the held creature stayed bound across the map.
- **The AI searches a direction** it was told, up to 30 ft that way (`AIService.SearchByDirection`), when it has nobody to attack and no square to look at.
- **UI-072:** the log says what was noticed, without a name, a die or a DC, and says nothing of a failure; the numbers go to `Debug.Log`.
- **Readings** beyond the plan's (RULES_COVERAGE 4.1): anything that blocks line of effect counts as a door (+5); a hostile cast without words counts as fighting; bardic music is speech.
- **For step 9:** `NoticeRules.SpotDc` has the DCs of 30 and 40 for a foe that holds still; no free check uses them (R10).
- **For steps 8 and 8b:** `StandsWhereBelieved` is what an attack at a believed square may ask, and nobody else. A square that a blow told is pinpointed only until the victim's next turn begins, then remembered (DR8). Until step 8b that left a struck PC archer without a target on its own turn, while an AI archer shot at any last-known square; both shoot at it now.

### 6b. Four hidden monsters, and who may be attacked (`fs-hidden-monsters`)

IDs: closes AI-049, AI-050, CRE-297, CRE-390 and CRE-397; narrows CRE-212 (Shadow Blend). Behaviour, *broad*.

Files: `SightRules.cs`; `Services/AIService.cs`; `Combat/Behaviors/` (charmed, confused); `_Core/GameManager.TurnStart.cs` (`EvaluateTurnCompulsion`), `GameManager.NPCTurns.cs`.

1. The phantom fungus and the invisible stalker are invisible, attacking does not end it, and Invisibility Purge does not reveal them (`PurgeProof`; MM p.161, p.207). The hellcat is invisible in light, and an outline in the dark (DR27). The shadow mastiff has total concealment outside a Daylight spell (R18, DR14). In a lit room all four start unseen.
2. `AiTargetFilter.MayTarget`, taken out of `AIService.SelectBestTarget`'s body, serves the choosers that skip sight, wards and charm today: defensive melee (`SelectLowestHPEnemy`), charmed creatures (`CharmedBehaviorController.FindNearestEnemyOfCaster`) and the summon's target (`SelectSummonTarget`; it checks wards and charm already). For two others it filters by the senses only:
   - **A confused creature** (`ConfusedBehaviorController.FindNearestCreature`) attacks the nearest creature it has noticed (PHB p.212, DR37). A warded or charming one is never skipped for the next: if the attack cannot be carried out, the creature only babbles.
   - **A swarm** (`AIService.BuildSwarmTargetCandidates`), because Sanctuary does not stop its damage (DR28). The filter comes on top of the list's own tests, height and `SwarmRules.CanHarm` (creatures the swarm cannot hurt, and a ward against summoned creatures). Toward a foe it only remembers, `SwarmMoveSquare` heads for the remembered square. `ApplySwarmDamageToOccupants` does not change: every living creature in the swarm's whole space, its own side included, takes the damage without an attack roll, concealment or not (MM p.316).
3. A frightened creature stops fleeing once it can neither see nor hear the source. It stays shaken, and flees again if it notices the source while the fear lasts (DMG p.294). A panicked one keeps fleeing (DMG p.301), and so does a turned one (PHB p.159). The book says "sight (or hearing)"; needing both lost is the plan's reading.

New scenarios: `rules/fs-phantom-fungus`; `rules/fs-hellcat-in-light`; `rules/fs-shadow-mastiff-daylight`; `rules/fs-swarm-hunts-by-senses`; `rules/fs-confused-nearest-noticed`; `rules/fs-fear-pauses-out-of-sight`.

TEST BUDGET: `NoticeRulesTests`, `CharmPersonRulesTests`, `SwarmImmunityStageTests`, `CauseFearRulesTests`; `rules/sanctuary-*`, `rules/swarm-*`, `rules/ai-second-move-swarm*`, `rules/insect-plague-*`, `rules/charm*`, `rules/confus*`, `rules/*fright*`, `rules/*summon*`, `rules/specials-spawn-*`, `smoke/*`; the full set. Report stalemates before and after.

**Built 2026-12-24**, as planned, with these choices:

- **The hiding is data and one file.** `NaturalHidingRules` (new, `Combat/Core/`) reads `CreatureSenses.Hiding`; `SightRules` and `NoticeRules` ask it. The three invisible monsters carry an `InvisibilityEffectData` record marked `IsNatural`, so everything that pierces, outlines or purges invisibility works on them as on any other; attacking, a dispel or a reset does not take it. Shadow Blend is no invisibility: the mastiff has total concealment and no +2 to hit.
- **What takes Shadow Blend away:** a Daylight spell that no darkness cancels, and Faerie Fire (PHB p.229). Glitterdust, See Invisibility, True Seeing and a purge do not.
- **The hellcat** is invisible only while every square it fills is lit, dimly or brightly. In the dark its outline is seen without concealment to 30 ft (60 with low-light vision) and not beyond, darkvision or not. A purge shows it: the MM spares only the fungus and the stalker.
- **`AiTargetFilter`** (new, `AI/`): `Notices` (seen, or its square remembered) and `MayTarget` (that, no charm, no known failed ward, no sphere). `SelectBestTarget` calls it too. The defensive routine and a summon prefer a foe it sees to one it remembers, the defensive routine also a standing one to one that is down. The nearest foe of a summon, a charmed or a confused creature and a swarm is measured to where the chooser believes it is (`TargetNumbers.BelievedDistanceSquares`); a charmed and a confused creature also walk there. A summon still walks to the true square, as the other routines do (step 18, item 4).
- **A swarm's turn** now comes before `SelectBestTarget`, so a ward does not take its prey away. With prey only that it has not noticed it searches as every creature does. A creature it lies on counts as noticed, so it does not leave prey it is damaging; one in a Resilient Sphere is no prey (PHB p.258).
- **A confused creature** heads for the square where it believes the nearest creature is, and when it cannot attack that one it babbles, as the table says; a prone one does not stand up first for a creature that a ward, a charm or a sphere bars. Of two as near it takes one it sees or has located since its last turn before one it only remembers; other ties are GRID-030.
- **Fear** pauses by `FlightRules.IsFearAtRest`, judged once at the start of the turn for PC and AI alike: not seen, and not noticed by the Listen and Spot checks of this turn. A remembered square, a sound of an earlier turn, a blow, a shot and (step 7) a smell or a tremor do not count: the book names sight and hearing only. The condition and its penalties stay. Meanwhile an AI creature neither attacks the source nor goes looking for it; that is the AI's choice, no rule, and a PC may attack it.
- **Readings** (RULES_COVERAGE 4.1): these and DR14, DR27, DR28 and DR37 in one row.
- **More scenarios than planned:** `rules/fs-confused-warded-babbles`, `rules/fs-defensive-weakest-noticed`, `rules/fs-charmed-nearest-noticed`, `rules/fs-swarm-keeps-covered-prey`, `rules/fs-swarm-passes-sphere`, `rules/fs-confused-tie-prefers-seen`, `rules/fs-confused-warded-prone-babbles`, `rules/fs-fear-heard-then-lost-ai`, `rules/fs-fear-at-rest-keeps-away-ai`, and `-ui` and `-ai` twins of the confused and the fear scenario.
- **A swarm that is held by an Improved Grab** (it cannot be, CRE-336) swarms on instead of making grapple attacks, since its turn comes first.
- **Only cosmetic, left open (UI-073):** a hellcat's token does not fade in and out with the light, a mastiff's never fades, and a dead invisible monster keeps its faded token. The will-o'-wisp's own invisibility is CRE-192.
- **Filed:** CMB-445 (a creature grabbed in the middle of its move) and TST-062 (the harness and a healed creature in a shared square), both older faults that the trial fights showed; UI-073 (the tokens above).

**The encounter rows that hold them** (the risk of section "Risks"; a trial of 2026-12-24, run 20261224-160702, not kept in the code: an AI-run Quick Start party of level 3, 20 seeds a row; "before" is the same code with the hiding taken away; no stalemate anywhere). The party is under level for the rows of level 5 and 7, so read the differences, not the absolute numbers:

| Row (DMG table level, d%) | Before: victories, mean rounds | After: victories, mean rounds |
|---|---|---|
| 3, 66-67: 1 phantom fungus | 20 of 20, 1.5 | 20 of 20, 7.65 |
| 5, 63-64: 1 shadow mastiff | 20 of 20, 5.25 | 6 of 20, 16.6 |
| 7, 22-23: 1 hellcat | 2 of 20, 8.95 | 0 of 20, 6.4 |
| 7, 48-49: 1 invisible stalker | 20 of 20, 4.8 | 0 of 20, 5.7 |
| 7, 68-69: 1d3 shadow mastiffs | 10 of 20, 7.25 | 1 of 20, 11.05 |

No row was taken out: that is the owner's choice.

### 7. The other senses (`fs-other-senses`)

IDs: closes SPL-485 and CRE-357 (the erinyes; step 4 built the rest); narrows CRE-308, SPL-131, CHR-019, CRE-012 (light sensitivity only; its other parts are not this batch's), CRE-292 (its blindsight part goes) and ITM-022 (the robe of eyes). Behaviour, *narrow*.

Files: `SightRules.cs`, `NoticeRules.cs`; `CharacterController.cs`, `Combat/Core/TouchAttackRules.cs` (`UnseenAttacker.Capture`); `CharacterStats.cs` (`ConditionMovementMultiplier`, `GetSkillBonus`); `Combat/Core/RunRules.cs`, `Services/MovementService.cs`; `AIService.cs`; `Spell/Resolution/GameManager_Spells_Phase2.cs` (True Seeing); the Daylight zone; the condition rules for dazzled.

1. The senses of R17: blindsight, blindsense, tremorsense, scent with its range by strength of smell, and sightless creatures. Incorporeal creatures never have a scent and are silent unless they choose to sound.
   - **In a fight, inside blindsight range,** an unseen attacker gets no +2 against the bearer and does not take its Dexterity bonus (`GetInvisibleAttackerBonus`, `ShouldDenyTargetDexToAC`, `UnseenAttacker.Capture`), and a blinded bearer has neither the 50% miss chance nor the other Blinded penalties (DMG p.290, MM p.306). Blindsense gives none of this. `SightLook.ByBlindsight` marks a foe perceived in no other way, and the gaze tests and reading ask it, or gazes would reach the bearer.
   - **Senses that work by hearing** (`SensesByHearing`, step 1): the darkmantle's and the destrachan's blindsight and the dire bat's blindsense (MM p.38, p.50, p.63), and the bat swarm's by the same reading. Deafness or a silence ends them. The darkmantle and the destrachan then count as blinded, and the darkmantle, the dire bat and the bat swarm lose their +4 on Listen and Spot (MM p.38, p.63, p.238; `MonsterSkillData` gives it as a plain racial bonus).
2. True Seeing sees through darkness, blur, displacement and invisibility within 120 feet, not through fog. The tests read its tracked effect, and the See Invisibility record that `ApplyTrueSeeingEffect` copies goes, because it outlives the spell (SPL-485). The same test serves the erinyes, which has the sense always (`CreatureSenses.TrueSeeing`, MM p.54), and `SeeInvisibleFeet` gives the robe of eyes its 120 feet (DMG p.265).
3. Light sensitivity and light blindness (R20), inside Daylight only (DR19).
4. The AI's old scent score goes. It reads a condition that nothing applies in play.
5. Inside its blindsight range a creature pays no fog or darkness movement cost and may run and charge through them (R17, MM p.306): the step cost, `RunRules.IsSightObscuredAt` and the charge ask `Look`. A blinded creature inside its blindsight range is not hampered by the blindness either (DMG p.290): `RunRules.StartRefusal`, the Blinded row's half speed in `ConditionMovementMultiplier` and step 4b's bar on its 5-foot step spare it. Blindsense does not do this. Scent and tremorsense at the start are step 10's.

New scenarios: `rules/fs-blindsight`; `rules/fs-blindsight-silenced` (a darkmantle); `rules/fs-blindsight-crosses-fog`; `rules/fs-erinyes-sees-invisible`; `rules/fs-tremorsense-flier`; `rules/fs-wolf-scent`; `rules/fs-grimlock-beyond-40`; `rules/fs-true-seeing-fog`; `rules/fs-orc-in-daylight`.

TEST BUDGET: `NoticeRulesTests`, `MirrorImageRulesTests`, `SeeInvisibleRulesTests`, `CoreConditionRulesTests`, `StenchRulesTests`, `MovementLegalityTests`, `PathSearchTests`, `MmSkillTotalsTests`; `rules/mirror-image-*`, `rules/*invisib*`, `rules/daylight-*`, `rules/stench-*`, `rules/blinded-*`; the full set.

**Built 2026-12-24** (`docs/TESTING.md` 3.2). What later steps must know:

- **`Combat/Core/OtherSenses.cs`** holds all of item 1 and 2: `BlindsightFeetOf`, `PerceivesByBlindsight`, `LacksSight`, `HasTrueSeeing`, `SeesTruly`, `SeesInvisible`, and `Feel` with `FeltBy` for the senses that tell a square or a presence. `CreatureSenses.HearingSkillBonus` is new data: the +4 that goes with a lost hearing.
- **Four questions in `SightRules`:** `Sees` (by any sense that counts as sight: the fight), `SeesWithEyes` (gazes, figments), `HasNoEyes` (blinded, or without sight) and `IsBlind` (no eyes and no working blindsight: the Blinded row). `SightQuery.IgnoreBlur` became `EyesOnly`. A new test for blindness asks `IsBlind`, not the condition.
- **A creature without eyes** sees nothing beyond its blindsight (cause `Sightless`). `SeesOrStrikesBlind` still lets it go for such a foe's true square, as a blinded one does: **steps 8 and 8b** take that too (done).
- **Steps 8 and 9:** blindsense, tremorsense and a smell within 5 feet pinpoint through `LastKnownPositionTracker.Pinpoint`, at the turn start and whenever the foe or the observer moves; tremorsense only a foe that has moved or acted. The direction of a smell is the move action of step 9.
- **Step 10** asks `OtherSenses` for the senses at the start; `Feel` needs "moved or acted" for tremorsense, which at the start is DR30's.
- **Light sensitivity** (`Combat/Core/LightSensitivityRules.cs`) is no condition but follows from the place, as the dark does; only the drow's round of blindness is one.
- **Fear and the other senses** (the step's review): what a frightened creature smells or feels of its fear's source does not make it flee (`LastKnownPositionTracker.HasHeardOrSpotted`, written only by the Listen and Spot checks); it makes those checks against that source even when a sense gives the square. Frightful presence asks `SeesWithEyes`.
- **One scenario more than planned:** `rules/fs-eyeless-approach-ai`, an AI-run grimlock and an ochre jelly that start beyond their blindsight. They still know where to go by the stopgap of step 3, so **steps 8 and 8b** will change it.
- **Readings of the step** (RULES_COVERAGE 4.1): one row, nine readings, and a line each in the rows of step 6b (fear) and of frightful presence.
- The AI has no new choice: it neither seeks nor avoids a Daylight, and it does not know that a foe has blindsight.

### 7b. Calling out a square (`fs-calls`)

Behaviour, *narrow*. Files: new `Combat/Core/CallRules.cs`; `_Core/GameManager.cs` (`RunEndOfTurnEffects`).

1. `CallRules.AtTurnEnd` (DR12), called from `GameManager.RunEndOfTurnEffects`, which ends every PC's and NPC's turn, using `BardicMusicRules.CanHear` and `LanguageDependentRules`. One log line when a call is made, none otherwise.
2. What is called is a square. Numbers are not called out in this batch.
3. A creature may call from its first turn on, the surprise round included: that turn has ended its flat-footed state (PHB p.133; `ConditionService.OnTurnStart`), so `CallRules` needs no flat-footed test. The surprised (`TurnService.Surprised`) have no turn in that round and first call at the end of their turn in round 1. The start warning of CB 22d is not a call: it names no square (DR34).

New scenarios: `rules/fs-call-square-ui`, `-ai`; `rules/fs-call-in-surprise-round`; `rules/fs-call-silenced`; `rules/fs-call-no-language`.

TEST BUDGET: `CallRulesTests` (new), `BardClassRulesTests`; `rules/bard*`, `rules/cb-surprise*`, `rules/*invisib*`; the full set.

**Built 2026-12-24** (`docs/TESTING.md` 3.2). It also closes CRE-452 and narrows CRE-331 (telepathy tags). What later steps must know:

- **`Combat/Core/CallRules.cs`**: `AtTurnEnd` runs after `SightRecorder.EverybodyLooks`, so what an ally sees by then is no news. A square is news (`LastKnownPositionTracker.IsNewsFrom`) when the caller learned it later than the last square the ally knew, it is another place than the ally believes in, and the ally has not found that place wrong since. For that the tracker keeps two facts: when it learned its last square (`LearnedAt`, a reading of `NoticeRules`' clock, kept when the square is forgotten), and which places it found empty or gave up (`LoseTrackOf`), and when. So an ally is not sent back to an empty square by older news, but is told another one. A charmed or controlled creature does not give away its charmer or master.
- **`LearnFrom`** gives the ally the caller's belief, right or wrong, as fresh as the caller's own knowledge, and leaves it a direction it noticed later (`NoticedPresence.At`): `IsPinpointedThisRound` only when that is younger than the ally's last turn. **Steps 8, 8b and 14** read it like any remembered square; nothing marks it as told.
- **Three ways to tell:** speech, telepathy (`SpellLikeAbilityRules.TelepathyFeet`) and the formians' hive mind. Speech is noise (`NoticeRules.CalledOut`), so a creature that calls is heard, an incorporeal one too; the other two are silent.
- **`CanHear`:** the rule asks `EncounterAwareness` and `LanguageDependentRules`, which hold the same tests as `BardicMusicRules.CanHear` and sleep besides.
- **`CharacterStats.NoSpeechTag`** is new data: creatures of Intelligence 3 or more that do not speak, fifteen because their MM entry says so, seven because it names no language and their Intelligence gives no bonus (MM p.7), and every animal or magical beast that the celestial or fiendish template raises to Intelligence 3 (`OutsiderTemplateBase.ApplyStatAdjustments`).
- **The log line** names the square, never the foe, and counts from the board's corner. It is printed for both sides; **step 22d** decides what the player's screen shows of an enemy's call.
- A PC archer shoots at a square it was told since step 8b, as it could strike there in melee.
- **Readings of the step** (RULES_COVERAGE 4.1): one row, eleven readings.

### 8. Attacking a square: the rules and the AI (`fs-square-attack`)

IDs: closes SPL-171 and CMB-365 (CMB-430 closed at step 6); narrows CMB-347 (the trigger; the panel's list is step 22's), CMB-429 and CMB-376 (the AI's half of both). Behaviour, *narrow*. The player kept its old target list until step 8b.

Files: `Combat/Core/AttackIntent`, `AttackLegality` (a new `CheckSquare`), `AttackSequence.cs`, `CombatResult.cs`; `_Core/GameManager.AttackCore.cs`, `GameManager.AttackResolved.cs`, `GameManager.NPCTurns.cs` (the miss counter); `Services/CombatFlowService.cs`, `AIService.cs` (the kiter's blind attack); `CharacterController.cs`; `SpellCaster.cs`; the attack executors in `Combat/Actions/Executors/`; `Combat/Core/ReadyRules.cs`, `Combat/Actions/Executors/GameManager.ReadyAction.cs`, `AI/AiReadyChoice.cs`, `Services/DispelMagicService.cs`; `Combat/Core/FeatAttackRules.cs`. Several of these stop when there is no target creature today.

1. An attack may name a square, always with its height: a foe that has climbed or dived in its own column is not there (DMG p.295, CMB-430). Whoever is there is attacked, with its concealment. If nobody is there, the attack is spent. `CheckSquare` refuses what the creature test refuses for range, reach, line of effect and zones, so naming a square never gets round a bar.
2. **One text for every miss at an unseen target** (R11, DR11), in both settings: the square and "miss". The attack die and the percentile are both rolled every time, in that order. Today the percentile follows only a hit, and the line names the target and its AC.
3. This replaces the automatic miss and its log line with the true square (F16, F17).
4. **Who picks the square** (DR10, CMB-429). The attacker chooses. Only one that is blinded by darkness and has not pinpointed its foe strikes a random square in reach, or shoots in a random direction. "Pinpointed" here means what the attacker believes: a square learned this round or remembered. If the truth decided, a sudden random strike would tell the player that the foe has left.
5. The AI names the square it believes in. Its rule of giving up after three misses stays as AI tuning, but counts its own attacks at a square instead of reading the log's wording.
6. **Ready** (CB 16-17, DR31): `ReadyRules.MatchesMovement`, `MatchesCast` and `MatchesAttack` fire only for a trigger creature the readier sees or has pinpointed (a cast also when its verbal component is heard). A readied attack at an unseen creature attacks a square the readier chooses, its believed square (R11). A readied counterspell targets the caster, so it needs a caster it can see (PHB p.170, p.175; SPL-171), and identifies the spell only if it sees or hears the verbal or somatic components (PHB p.82), in `DispelMagicService.TryResolveCounterspell`; without that only a readied dispel magic counters (PHB p.171). One shared test of sight and line of effect serves `TryResolveCounterspell`, the prompt (`GameManager.ReadiedTakeableNow`) and the AI's choice (`AiReadyChoice.ChooseCounterspell`), so nobody is offered a counterspell that will be refused.
7. **Whirlwind Attack** (CB 19, DR32): `WhirlwindAttackRules.Targets` lists only the opponents the attacker sees or has pinpointed, each attacked with its concealment.

New scenarios: `rules/fs-attack-square-ai`; `rules/fs-attack-empty-same-text`; `rules/fs-dark-random-square`; `rules/fs-ai-gives-up-square`; `rules/fs-ready-ignores-unseen-mover-ui`, `-ai`; `rules/fs-counterspell-needs-sight-ui`, `-ai`; `rules/fs-counterspell-needs-components`; `rules/fs-whirlwind-skips-unnoticed`.

TEST BUDGET: `AttackLegalityTests`, `AttackSequenceStepTests`, `LastKnownPositionTrackerTests`, `ConcealmentRulesTests`, `ReadyRulesTests`; `rules/cb-ready*`, `rules/cb-readied-*`, `rules/sla-not-counterspelled`, `rules/*invisib*`, `rules/blinded-*`, `rules/cleave-*`, `rules/ranged-*`, `rules/reach-*`, `rules/shared-square-*`, `rules/flier-*`, `rules/cb-*`; the full set.

**Built 2026-12-24** (`docs/TESTING.md` 3.2). What later steps must know:

- **`Combat/Core/AttackAim.cs`** (new): `AttackAim` is where one step goes (square, height, drawn at random or not, the foe that is `Meant`, the creature that is `Struck` or null), and `SquareAttackRules` the rule. `Check` stands before `AttackLegality.Check` for every step of `GameManager.RunAttackSequence`, for the AI's guard (`AiAttackGuard`), for a readied attack and for Whirlwind Attack. Its aim is null for a foe the attacker sees, which is tested as before.
- **The switch for step 8b was the parameter `believes`** (gone since that step): true for the AI, a readied attack and a Whirlwind Attack. A player's click passes false: it goes to the believed square when the character has one in mind (as the automatic miss did), and otherwise to the clicked creature's own place. Step 8b hands in a square instead and deletes that branch with `SightRules.SeesOrStrikesBlind`'s player half.
- **`StepAim`** on the attacker holds the aim during one step's roll and is null outside it. `CombatResult` carries `AtUnseenSquare`, `StruckEmptySquare` and `AimedAt`; `IsPlainMiss` is the text of R11 and also hides the sneak attack, damage and AC lines (**step 22b** reads it). The scenario trace shows `square` and `empty`.
- **A click is refused** when the believed square is out of reach, though the foe stands nearer; before, it was an automatic miss at any distance. Every click gate asks `GameManager.ClickLegality`, the executor's own test of the same step, before a ward ends or the attack is made; step 8b gave it the clicked square.
- **A Cleave at a pinpointed square goes at the square** (`CleaveRules.AimAt`), whoever stands there, like every other step; one at a foe that nobody notices is not offered.
- **A held touch goes the same way** (`TouchAttackRules.MissedHeldTouchText`): a miss reads the same whether the foe or nobody was in the square, the charge is kept, and the reach ends the toucher's own invisibility either way. The menu comes back after a touch at nobody.
- **A blow at an empty square is heard** (`NoticeRules.FoughtOrSpoke`), like any other blow.
- **The AI does not follow up on a friend it struck by mistake:** no free trip and no grab (`GameManager.AiStruckOwnSideByMistake`).
- **An AI that the dark blinds and that has no square in mind strikes at random only at a foe in its reach** (`AIService.SelectBestTarget`); with none there it searches and does not walk to the true square.
- **The AI sees with `SightRules.Sees` only** (`AIService.CanSeeTarget`). A blinded creature, or one without eyes whose foes are beyond its blindsight, no longer walks straight to a foe it never noticed: it searches (`rules/fs-eyeless-approach-ai`).
- **Parts of step 18 came along**, marked there: a creature that attacks a believed square must judge reach and walk by it.
- **Two dice on every attack at an unseen foe** move the hash of any fight that has one.
- **Left:** maneuvers and touch attacks by maneuver, the AI's Spring Attack and Shot on the Run plans, and the range tests named at step 18 still use the true place; rays and maneuvers (CMB-447) are step 9's.
- **Readings of the step** (RULES_COVERAGE 4.1): one row, thirteen readings. The review added five scenarios (`rules/fs-cleave-at-square`, `rules/fs-click-refused-at-far-square-ui`, `rules/fs-held-touch-same-text-ui`, `-ai`, `rules/fs-no-grab-of-friend-ai`) and filed CMB-446: the Attack button pays before the click, so a refused click keeps the payment; step 8b left that as it is (see its note).

### 8b. Attacking a square: the player's click (`fs-square-click`)

IDs: closes CMB-376 and CMB-429; narrows CMB-094 (its attack half). Behaviour, *narrow*.

Files: `GameManager.CombatActions.cs`; `CharacterController.cs` (`CanLocateForRangedAttack`); the square highlight; the harness's `UiTurnDriver`.

1. The player can click any square in reach, or in range for a ranged attack. The attack goes to the height the character believes its foe is at in that square, else to its own height. Known and remembered squares get a simple highlight of their own; step 16 may replace it.
2. A character that is blinded by darkness may click only a square where it believes a pinpointed foe stands. Any other click strikes a random square in reach, or at range shoots in a random direction at the closest creature that way, and the highlight says so (DR10, DMG p.302). This is step 8's rule for the AI, foe by foe.
3. The rule "a blinded attacker keeps today's target list" (step 3) ends here for the player. For the AI it ended at step 8.

New scenarios: `rules/fs-attack-square-ui`; `rules/fs-dark-random-square-ui`.

TEST BUDGET: `AttackLegalityTests`, `ActionPanelParityTests`; `rules/*invisib*`, `rules/blinded-*`, `rules/*-ui`; the full set.

**Built 2026-12-24, reviewed and finished 2026-12-25** (TESTING 3.2 and 3.4, RULES_COVERAGE 4.1). CMB-376 and CMB-429 are closed; CMB-094 keeps the token of an unseen creature (steps 22 and 24). What later steps need:

- **One method reads a click:** `GameManager.PickAttackAt` (`_Core/GameManager.AttackSquareClick.cs`) for the Attack, Full Attack, Dual Wield, off-hand, natural-attack, Flurry, Smite and Fighting Defensively buttons and for the new target of a full attack. In this order: a foe the character sees in range; the unseen foe it believes to be in that square; anybody else it sees; the square itself. A creature it sees out of reach is no square to strike at.
- **An attack at a chosen square** carries `AttackSequenceRequest.InitialSquare`, then `AttackStepChoice.Square`, both an `AttackSquare?` (`Combat/Core/AttackSequence.cs`): `AttackSquare.Free(square, feet)` is a square and its height with no foe of the character's own in mind there; `AttackSquare.OfBelievedFoe(square)` is the square clicked in the space where it believes its `Target` to be, which matters for a foe of more than one square. A free square's `Target` is only a stand-in (`SquareAttackRules.StandIn`, the nearest living foe) that gives the roll a creature when nobody is there. **No text may name it:** ask `GameManager.AttackedText`.
- **`believes` is gone:** `SquareAttackRules.Check` goes by belief for everybody, `CheckSquare` judges a chosen square. A full attack goes on at its square until it fells somebody there, then asks again; it also asks when nobody is in sight, as long as the character has cause to strike at what it does not see (`SuspectsAnUnseenFoe`). Before each later step it reads its free square again, as a click on it would be read now, and it asks anew after a step that the dark sent astray (`AttackSequenceStep.Aim`) and that hit a foe.
- **Big foes:** each square of a believed space is judged and marked by itself, and one out of reach is refused with the choice left open. A creature that also fills an adjacent square is too near for a reach weapon at every one of its squares, for the AI's blows too (`SquareAttackRules.StruckIn`, `NearestIsTooNear`; PHB p.113).
- **The buttons with their own prompt** (natural attack, Fighting Defensively, Dual Wield) add `_unseenAttackText` to it. **A click that chooses nothing** closes the choice through `CancelPendingAttackTargeting`, which takes back a Fighting Defensively declaration with which nothing was attacked.
- **Highlights:** `HighlightType.BelievedFoe` and `BlindStrike`, set by `ShowUnseenAttackSquares`, which also gives the prompt its words. **Step 16** may replace them. With nobody in sight the Attack button now waits for a square; before, it said so and closed.
- **A square that the character can see into is struck as chosen,** also from the dark (`StrikesAtRandom` asks `LightField.IsDarkFor`).
- **Spring Attack, Shot on the Run and Manyshot** judge an unseen target by the square it is believed to be in (`SquareAttackRules.KnownSpaceOf`), for the player and the AI alike, and need such a square: no Manyshot goes in a random direction (`rules/fs-spring-attack-at-square-ui`). The 5-foot step offered inside a full attack does the same. Maneuvers do not yet (CMB-447, step 9 item 4).
- **Left for step 9:** `SeesOrStrikesBlind` serves rays and the player's held touch. A held touch at a foe the character has no idea of reaches for the square that was clicked, at the height that was aimed at (`rules/fs-held-touch-flier-ui`), and in the dark for a random one.
- **CMB-446 stays open** (step 8's note wanted it here): the Rapid Shot declaration, the wall attack and a pinned scenario build on the payment at the button.
- **Harness:** `Step.AttackSquare(x, y)`, `FullAttackSquare(x, y)` and `AnswerRetarget(x, y)`. A Ui attack step that names a creature its actor does not see clicks the square the actor believes it to be in, else its true one, as a lucky guess. A new target that no step answers is cancelled.

### 9. Groping, a second look, and rays at a square (`fs-grope`)

IDs: closes CMB-183 (narrowed by step 6), CMB-303, SPL-329 and CMB-447. Behaviour, *narrow*.

Files: `Combat/Actions/ActionIds.cs`, `ActionCatalog.cs`, the legal action set and new executors; `UI/Combat/CombatUI.cs`, `ActionButtonPanel.cs`, `_Core/SceneBootstrap.cs`; `AIService.cs`, `AI/AISpellcastingStrategist.cs` (`CanSeeSpellTarget`); `GameManager.SpellCasting.cs`; the cast core's target test.

1. Grope (R12): a standard action, a button for the player, and an AI choice when it knows a foe is near and has nothing better. The player's buttons for this and for item 2 are offered at any time in a fight, because a button that appears only near an unseen foe gives it away.
2. Look or listen again (R10): a move action that rolls Spot or Listen once more, as the actor chooses, with no penalty (PHB p.79, p.83; CMB-183). No Spot while it is blinded or its sight is blocked. Squares it has already pinpointed stay; since step 10 Spot still looks there for a creature that hides, whose sight is missing. For both sides. Drop this half first if the step is too large; CMB-183 then stays open.
3. Rays may name a square, and need no sight of the target (R14, PHB p.175): `GameManager.IsValidTargetForSpell`, `CheckCastTargetLegality` and the AI's `CanSeeSpellTarget` let a ray through as they do a ranged attack. Creatures and obstacles in the line still count. A caster that is blinded by darkness and has not pinpointed its foe fires in a random direction (R4).
4. A maneuver at an unseen foe goes to a square too (CMB-447, filed at step 8b's review; PHB p.152, DMG p.295), for the player and the AI: the touch, or the attack roll of a disarm or sunder, is aimed with `SquareAttackRules` in the shared maneuver core, and `ShowSpecialAttackTargets` marks believed squares, not true ones. Drop this one too if the step is too large; CMB-447 then stays open.

New scenarios: `rules/fs-grope-ui`, `-ai`; `rules/fs-look-again-ui`, `-ai`; `rules/fs-ray-at-square`; `rules/fs-trip-at-square-ui`, `-ai`.

TEST BUDGET: `ActionCatalogTests`, `ActionPanelParityTests`, `SpellTargetingServiceTests`; `rules/*invisib*`, `rules/ai-ranged-touch-natural-one`, `rules/cast-pair-*`, `rules/ui-touch-miss-holds-charge`, `rules/held-charge-*`, `rules/cb-*`; the full set.

**Built 2026-12-25**, all four items (TESTING 3.2 and 3.4, RULES_COVERAGE 4.1). CMB-183, CMB-303, CMB-447 and SPL-329 are closed, and CMB-156 with them, CRE-308 keeps no direction of a smell, and CMB-448 (a monster's ranged touch special) and CMB-449 (the height a player gropes at) are filed. What later steps need:

- **Two catalog entries,** `grope` (`GropeRules`, a `GropeRequest` of two `AttackSquare`s) and `look-again` (`NoticeRules.TryAgain`, variant `listen`, `spot` or `smell`). Their buttons stand on the panel in every fight and grey out only for reasons the character knows (`StartRefusal`, `TryAgainRefusal`), so they tell nothing. **Step 16 and the log steps 22b-22d** must keep that, and the one text of a grope that found nothing.
- **A foe's true square has one reader less:** `SightRules.SeesOrStrikesBlind` is gone. `SpellAimRules` answers for rays, thrown flames, touch spells and held charges; `ManeuverAimRules` for the maneuvers. Both have the shape of `SquareAttackRules`: `Check` before the payment gives the `AttackAim`, `FindStruck` after it says who is there. The square a player picks travels in `CastAim.Square` and `ManeuverRequest.Square`; without one it is the square the actor believes its target to be in.
- **What may be told of a maneuver** is `ManeuverAimRules.AsTold`: a miss, nobody there and a creature it cannot be tried on read alike. `ManeuverOutcome.MissedAtSquare` tells callers. A maneuver that is legal by what the attacker knows may turn out impossible: that shows only after the payment.
- **`BreakInvisibilityOnHostileSpellCast` names nobody** when the cast went at a square; it told the caster whom its ray had been meant for.
- **The AI** looks or listens again only when it noticed somebody and has no direction, gropes only when it has no target after its search, a summon included, and its ranged routine tries a ray before it moves blindly; when the ray kills the foe or makes it give the foe up, it goes on with another foe or searches (`TryLookAgainForAI`, `TryGropeForAI`, `SearchForSummon`, `ExecuteRangedKiterTurn`). `GropeRules.TryFindPresence` reads the tracker alone, and that stays so: step 14's memory holds no squares.
- **Each touch and each maneuver at a square is an attack,** whoever is there: wards are rolled first, then bare hands provoke from an armed creature that is there, then the dice; a friend that is met ends the attacker's invisibility. A cast that waited for an answer or a concentration check goes to the square accepted before the payment (`CastContext.AcceptedAim`).
- **The first presence with a direction wins** in `TryFindPresence`; with two unseen foes the AI feels for one of them.
- **Step 22** still owns the target list of the Ready panel; the disarm and sunder item menu is not shown for an unseen foe, since it would describe it.
- **Harness:** `Step.Grope(x, y, x2, y2)` and `Step.LookAgain(how)`; a Ui step that casts, delivers a held charge or tries a maneuver at an unseen creature clicks the square its actor believes it to be in, else its true one, as `Step.Attack` does.

### 10. The battle start: senses, Spot against Hide, conditional bonuses (`fs-contact`)

IDs: narrows CMB-028 and CHR-256. Behaviour, *broad*: creatures with scent are common, so awareness and surprise rounds change in many soak battles. CB's D8 and CMB-028 assign this here. Built on CB 22b-22d as closed (see "The battle start under combat basics' shared rule").

Files: `Combat/Core/EncounterAwareness.cs` (`Decide`, its hive-mind step, `ShareWithinSides`, `FirstAwareAlly`); `_Core/GameManager.cs` (`StartCombat`, `DecideBattleStartAwareness`); `SightRules.cs` (`Hidden`); `NoticeRules.cs`; `Character/Skills/NpcSkillRules.cs` (`ConditionalBonusesFor`, `ConditionalLedgerSource`); `Character/Stats/CharacterStats.cs` (`ConditionalSkillBonuses`, `GetSkillBonus`).

1. **Scent and tremorsense at the start** (DR30). A creature whose scent or tremorsense reaches an opponent at the start layout is aware of it, with no check. Blindsight and blindsense need line of effect, which the out-of-sight approach does not give, so like sight they add no awareness at contact. `EncounterAwareness.Decide` gets a new `AwarenessReason` for each sense (on `AwarenessEntry.Reason`, kept in `OwnReason`), and its log line names the sense. A creature aware by its scent or tremorsense warns its side like a hearer (DR34): `ShareWithinSides` (through `FirstAwareAlly`) and the hive mind accept any reason from the creature's own senses, not only `AwarenessReason.Heard`. An unconscious creature notices nothing by either sense. A wolf is then aware of every foe within 30 feet, more for a strong smell, and so is its whole pack.
2. **Spot against Hide at contact.** A creature with cover (not soft cover) or concealment from an observer at the start rolls Hide against that observer's Spot, with -1 per 10 feet (R19). Each observer rolls one Spot die for the whole opposing side (DR7), and each hider one Hide die. The Hide total comes from `CharacterStats.GetHideSkillBonusAgainstObserver`, so invisibility's +20 or +40 is worth nothing against an observer that sees the invisible. Ties go through `CharacterController.DoesAttackerWinOpposedCheck` (PHB p.64), never to the spotter by default (CMB-341). Success: the observer does not see it when the fight begins. Under CB's rule this decides who is seen, not who is aware: awareness was settled before contact, by hearing, item 1's senses and item 4's exception, and shared within each side (CB D6, 22d). Sight at contact adds no awareness, so nothing is shared; a square seen at contact reaches allies only by a call (DR12), an aware creature's surprise-round turn at the earliest. CMB-028's fix puts Spot into awareness; the step records in RULES_COVERAGE 4.1 that under D6 sight gives no awareness at contact (PHB p.137's armory example, a spotting at contact with no time to warn, stays reachable only by a scripted list, as CB 22d recorded), then narrows the entry to what is left: the encounter distance by terrain (DMG p.87-92; ENCOUNTERS 9 item 10) and walking into an unnoticed cube or ooze (MM p.202).
   - It rolls Hide again when it moves (-5 above half speed) and when it attacks, runs or charges (-20), against a new Spot roll (PHB p.76).
   - It is seen at once when it has neither cover nor concealment from that observer.
3. **The MM's conditional skill bonuses** (CB 10b-10c). A skill check that knows its setting adds each bonus on `CharacterStats.ConditionalSkillBonuses` whose condition holds, under `NpcSkillRules.ConditionalLedgerSource`. It serves this step's Hide and Spot rolls, step 6's Listen, Spot and Move Silently rolls, and the Move Silently and Listen checks of `EncounterAwareness`. The conditions (`SkillBonusConditions`):
   - always true: `Underground`, `MountainsOrUnderground`, `RockyOrUnderground` and `RockyArea`, because every random fight is a DMG dungeon encounter (the reading CB recorded in the batch 17 outline, 2026-12-19, for the grimlock's Hide, MM p.140, and in RULES_COVERAGE 4.1 reading (4) for the grick's, MM p.139);
   - from step 5's light at the creature's square: `BrightLight` and `ShadowyIllumination` (with every fight lit, a shadow's -4 on Hide in bright light always applies, MM p.222);
   - from the creature itself: `InFlight` (batch 16's altitude); from the map: `StoneBackground` for a creature next to a wall square (the gargoyle, MM p.113; a delegated reading the step records);
   - false until the game models them, each listed in RULES_COVERAGE 4.1: `TallGrassOrUndergrowth`, `NaturalSetting`, `Foliage`, `InWater`, `InLair`, `UsingOwnWebs`, `ChameleonPower`, and `WolfForm` and `CanineForm` (no Change Shape is modelled for the barghest or the hound archon).
4. **Creatures that wait or are transparent** are found by Spot, not by hearing.
   - The DC: gelatinous cube and gray ooze 15 (MM p.202), until the observer has noticed them, also when they move. Gargoyle 20 (MM p.113), and cloaker and darkmantle their Hide roll (MM p.36, p.38), until they move or attack. A noticed one is seen like any other creature.
   - **At the start they are not audible** in `EncounterAwareness.Decide`. They count as unheard (DR35); today the two oozes' Listen DC of 0 makes them nearly always heard. The test is `Decide`'s own and not part of `InaudibleReason`, which step 6 uses for creatures that move.
   - For them alone a Spot check decides awareness: one per observer that can see, at the start distance with -1 per 10 feet, against each such opponent's DC. Success makes the observer aware, with an `AwarenessReason` of its own, and it warns its side as in item 1. Item 1's senses find these creatures too, and so does blindsight in its range (DR35).
5. If nobody qualifies for item 2, no die is rolled and no line printed. In a lit open field only the monsters of item 4 do.

New scenarios: `rules/fs-start-hidden-goblins` (pinned to shadowy light); `rules/fs-start-bright-no-roll`; `rules/fs-start-gelatinous-cube`; `rules/fs-start-cloaker-waits`; `rules/fs-start-scent-aware-ui`, `-ai`; `rules/fs-start-scent-warns-side` (a wolf's scent makes its pack aware, an unconscious packmate excepted); `rules/fs-start-grimlock-underground`.

TEST BUDGET: `EncounterAwarenessTests`, `MmSkillTotalsTests`, `NoticeRulesTests`; `rules/cb-awareness-*`, `rules/cb-surprise*`, `rules/cb-goblin-skills-from-mm`, `rules/engulf-*`; the full set. `EncounterAwarenessTests` gains a warner aware by scent and one aware by Spot of a waiting creature. Report the surprise-round counts before (the launch runs: 20, 17 and 16 of 50, 49 and 48 soak battles) and after.

**Built 2026-12-25**, all five items (TESTING 3.2 and 3.4, RULES_COVERAGE 4.1). CMB-028 and CHR-256 are narrowed; nothing is filed. The surprise rounds of the soaks did not change (20, 17 and 16): the sides start 25 to 65 feet apart, so few noses reach, and the creatures that did smell or feel the party had heard it too. What later steps need:

- **`HidingRules` owns `CharacterController.Hiding`,** one state on the hider: from whom it is hidden, or, for the cube, the ooze and the creatures that hold still, who has noticed it. `SightRules` reads it as its last test (`SightCause.Hidden`), so everything that asks for sight follows. **Batch 18's** hide, snipe and diversion actions set the same state (CHR-256).
- **`HidingState.Who` lists who has noticed the creature,** for all three kinds, and `Checked` whose Spot check has met its present result. A foe that had no chance at the start (it came later, was unconscious, or could not see the place) is owed one free check, made when a turn of its own begins (`HidingRules.OwesCheck`, `NoticeRules.AtTurnStart`). A hider ends when every living foe has noticed it, or when it falls unconscious.
- **An attack reports to `NoticeRules.Attacked`,** no longer to `FoughtOrSpoke`, which is left to what is only heard. A cloaker's moan, a krenshar's scare and a shadow mastiff's bay are attacks (`AuraTriggerRules.Use`). It is called once the attack has read who saw its attacker, so a blow from hiding is still one.
- **A clear field has no hider** (`SightRules.IsClearField`), so the short cuts of `SightRecorder` stay right.
- **Every Hide, Spot, Listen and Move Silently roll of a fight** goes through `SkillSettingRules.Roll`. `StoneBackground` is false for ever: the map has no wall squares, which the plan had assumed.
- **What the log tells:** a creature that spots a hider, and a still one that gives itself away to somebody who had not noticed it. Failures, and a waiting creature that nobody noticed, go to `Debug.Log` only. Under open information the player still sees the token (CMB-094), and **steps 16 and 22b-22d** must hide the name in both lines from a side that has not noticed the creature.
- **A memory of a hider's square** gives +2 on a later Spot check (DMG p.32), read from the tracker, and that stays so: step 14's memory holds no squares.
- **With a scripted awareness** (`all`, `AwareOnly`) nobody rolls, and who is aware has noticed the creatures that wait, so the old scenarios did not move.

### 12. Midpoint regression (`fs-midpoint`)

Kind: regression, on a clean tree. Static edit and Play passes; `rules/*` 1-5; `smoke/*`; the three soaks; the `group=pair` flier run; AI-080's legal-set counts; decision time. Also report stalemates, and the share of rounds in which one side knows no foe's square.

It blocks stage 2. A safe place to stop.

**Run (2026-12-25, on c903f7c5; `docs/TESTING.md` 3.2).** Everything passed and stage 2 may start: both static passes OK, 0 Fail in every run, no hash moved against step 10, every move since the launch placed at its step, `aiRun` 0, every p95 within 25% of the launch's. Stalemates: 0, 0 and 1 in the random, caster and specials soak (1, 0 and 1 at the launch). Nothing filed.

- **Rounds in which one side knows no foe's square.** The traces did not hold it, so the harness counts it now, unhashed: `FoeSquareCount`, the `foeSquares` block of a soak report (`docs/TESTING.md` 3.5). A side was without any right square for a whole round in 1 of 862 regular rounds, and at some moment in 17 (2 random, 15 caster, 0 specials); it was always the party.
- **For step 24:** the same block compares fair with open information. The count reads `LastKnownPositionTracker`; a step that keeps believed squares anywhere else must change `FoeSquareCount` too. Its turn-start sample is taken before the acting creature's look and its Listen and Spot checks, its turn-end sample after everybody's last look and the call-outs. If step 24 needs what a creature knows when it decides, take the first sample after `PerceptionRules.ProcessTurnStart` instead and record new soak figures for the block. Its surprise rounds measure sight, not awareness.

### Stage 2: knowledge

From here only step 23 may move a hash under open information. `rules/*invisib*` and `rules/faerie-fire-*` are the guards: they fail first if open information starts to find invisible creatures (F8).

### 13. The provider learns to answer (`fs-seam`)

PURE. Files: `AI/Knowledge/KnowledgeService.cs`; new `SubjectNumbers.cs`; `AI/Valuation/TargetNumbers.cs`; `Tests/AI/OmniscienceLintTests.cs`, `KnowledgeFactsTests.cs` (its stub provider).

1. The interface gets `Roster`, `Where` and `Numbers`. The omniscient provider answers with the truth, and the roster keeps today's list and order, because ties go to the first best.
2. The bodies of `TargetNumbers` move unchanged into `TrueNumbers`. The old signatures stay and forward, so no caller changes. `BelievedSquareOf`, `LocatesTruly` and `BelievedElevationOf` stay as they are (F8).
3. The lint widens (Nets, 1). Its tables start at today's counts.

TEST BUDGET: `OmniscienceLintTests`, `KnowledgeFactsTests`, `AttackValueTests`, `ConcealmentValueTests`, `AreaAimSearchTests`; the full set, hash-equal.

**Built 2026-12-25** (`docs/TESTING.md` 3.2). What later steps must know:

- **`SubjectNumbers`** (abstract; `AI/Knowledge/SubjectNumbers.cs`) has one member for each number of `TargetNumbers`, without the creature it is about: `TargetNumbers.ArmorClassOf(foe)` is `Numbers(observer, foe).ArmorClass`. The subject is the creature whose secret it is: the target of a spell, an attack or a maneuver, but the provoker of an attack of opportunity, the owner of Blind-Fight and the source of a sonic attack. `Numbers` is never null, also without a subject.
- **No observer means the truth,** from every provider (rules and tests). `TargetNumbers` asked that way in one place; since step 13b it names its observer.
- **`SquareOf` asks `Where`.** `SquaresApart`, `BelievedDistanceSquares` and `BelievedSpaceOf` stay beside the three that the plan names: they are about places, not numbers.
- **`Where` works out the concealment** with `SightRules.Look`, also under open information, so ask it once per decision. `RulesRoster` asks it for every creature: call it once too, and if its time shows (step 17), give the provider its own answer. *(Done at step 17: `SeenOf`, which under open information looks at nobody.)*
- **The lint's tables** (`OmniscienceLintTests`) start at 169 number reads in 27 files, 127 positions in 30 (occupied squares included), 43 classes and feats in 10 and 2 null observers in 1. A file under its count fails as well, so lower it in the same change; `OmniscienceLintTests.Census()` prints the tables. The rules partials are read by method (`ChoiceMethods`), so rules fixes in the rest of those files never touch the tables; `Combat/Behaviors/` is read whole, and there a `caster` is the charmer or the source of the confusion, so it counts. The setting check knows the names planned for step 15b (`InformationMode`, `GameSettings`' `Information...`), an assignment to `KnowledgeService.Provider` and a type test of a provider; that step adds its files to `MayReadSetting`.
- **Not counted:** distances measured to a creature's true place (`GetMinimumDistanceToTarget`, `VerticalGeometry.AnchorDistanceSquares`: about 24 lines in `AI/` and `AIService`), flanking and threat calls, and conditions. Steps 18 and 19 find those by grep and with `TruthProbe` (its first list: step 13b).

### 13b. Every number has an observer (`fs-observer`)

IDs: closes AI-092. PURE. Wide but mechanical.

Files: `TargetNumbers.cs` and its 14 calling files; `AttackValue.cs`, `TurnOptionValue.cs`; new `AI/Debug/TruthProbe.cs`.

1. The members of `TargetNumbers` take the observer first: 143 calls in 14 files at b9926266, plus 31 in nine test files. This can be done member by member.
2. A foe seen as an *attacker* also goes through its numbers (AI-092).
3. `TruthProbe`, with its harness option `probe=on`, prints the first work list for steps 17-21.

TEST BUDGET: the suites of step 13, plus `ManeuverOddsTests`, `BreathValueTests`, `AiSpellScaleTests`, `AerialAiTests`; the full set, hash-equal.

**Built 2026-12-25** (`docs/TESTING.md` 3.2). At HEAD the calls were 145 outside the tests and 30 in eleven test files. What later steps must know:

- **The observer.** `TargetNumbers.X(observer, ...)` takes it first, `AttackValue`'s estimates last and optional (null is the truth), `TurnOptionValue` first (`FoeReach.Observer` keeps it). `SubjectNumbers` has new members for a creature as the attacker: `MainWeapon`, `BaseAttackBonus`, `MeleeAttackBonus`, `RangedAttackBonus`, `MeleeModifierAgainst`, `MainHitDice`, `NaturalAttacks` and its three kin, `NaturalHitDice`, `MeleeReachSquares`, `ShotRangeSquares`, and `CurrentMoveSquares` (one move action now, 0 while it grapples; `MoveSquares` is its bare speed). `AIService.EstimatedMeleeModifier` became `TargetNumbers.MeleeModifierAgainst`. `ThreatSystem.CalculateExpectedAoODamageForRangedAttack`, which decides whether an archer shoots or steps back, asks as the archer; `EstimateExpectedAoODamage` and `EstimateAoOHitChance` are the truth, for the provider only. Step 15b's provider must answer all of them.
- **Left at the truth.** `ExpectedRoundDamage` with a subject measures the true distance between the two, to know which natural attacks reach (steps 18 and 20b). `TargetNumbers.SquaresApart` measures true places too and alone keeps the `[KnowledgeLegacy]` mark (step 18). The omniscient view's own `ThreatPerRound` asks without an observer, since it is the provider.
- **`SquareOf(observer, foe)` walks a sight line** (`Where`), so it is asked once per foe before a loop over squares (`BreathValue.FindBestPosition`).
- **The lint** counts 164 number reads in 27 files: 155 of step 13's kind (from 169), and 9 of a kind it did not see before, the weapon in hand, the melee reach and the move of this turn (`AiAttackGuard` 4, `AiCastChoiceHeuristics` 2, `AiHeightChoice.CanEverReachInMelee`, `AiReadyChoice` and `GameManager.NPCTurns` 1 each; step 19). It finds no null observer; a call of an `AttackValue` estimate without its observer, or of `ThreatSystem`'s two true estimates, counts as one. Positions (127) and classes (43) did not move.

#### TruthProbe's first work list

`TruthProbe` (`AI/Debug/TruthProbe.cs`, harness option `probe=on`) notes every read of a foe's true hit points, armor class, saves, classes, feats, attack numbers, defenses or place inside a timed decision, and names the first line of AI code on the stack. The provider's own answers are only counted. Each run directory gets `truth-probe.tsv` (file, line, method, kind, via, legalSet, reads), so take the line numbers from a new run: queue a soak with `perSession=10;probe=on`. It is slow (a decision takes about 20 times as long) and moves no hash.

The list comes from all three soaks and `rules/*` seed 1 (2026-12-25): 1,825,174 reads at 286 lines in 155 methods of 35 files, beside 189,931 answers by the provider. 8,666 reads had no AI file on their stack. This line took them for F4's choices; step 15 showed that they are the legal set's check, run for an action whose coroutine had no AI code under it (the same 8,666 are left now that every choice names its file). A line that stands in two rows needs both. The runs were made before the step's review, which sent one more read through the provider (a foe's move of this turn in `AiHeightChoice`).

| Step | What the lines ask | Where |
|---|---|---|
| 17 | Is this creature dead (`Stats.IsDead`), while going through a list. A list of known creatures and `TargetNumbers.Alive` answer it | `AIProfile`: `CountAdjacentAllies`, `ScoreTarget`. `AISpellcastingStrategist`: `CountAdjacentEnemies`, `CountAllies`, `CountEnemies`, `CountRangedAllies`, `GetCounterspellScore`, `GetNearestEnemyDistance`, `GetSummonScore`, `HasAdjacentEnemy`, `IsUndeadPatient`, `IsWorthwhileSpellTarget`, `SelectBestAllyTarget`, `SelectBestEnemyTarget`. `AiAttackGuard`: `CheckTarget`, `HasRangedAttackOnAnyEnemy`. `AiManeuverChooser.AlliesThreatening`, `AiMoveAttackMoveChoice`, `AiTargetFilter.IsInPlay`, `SelfFacts.JudgeContextOf`, `BreathValue.SplitSides`. Profiles: `AnimalAIProfile.CanPackThreatenFlank`, `HealerAIProfile.IsAliveAlly`, `SpellcasterAIProfile.GetPlacementCasualties`, and the `ScoreTarget` and neighbour counts of the four undead ones. `AreaAimSearch`: `AimSquares`, `HeightCandidates`, `ScoreConcealmentPlacement`, `ScorePlacement`. `AIService`: `AnyFoeCanReach`, `BuildDomainPowerContext`, `GatherSides`, the five `SelectBest...Target...` members, `SelectAdaptiveFullAttackTarget`, `SelectHoldChargeTarget`, `SelectLowestHPEnemy`, `ShouldNPCCharge` |
| 18 | Distance, reach, threat, flanking, paths, a charge's lane, all measured to the true place | `AIService`: `ShouldNPCCharge` (`CanChargeTargetForAI`, 40% of all reads), `EvaluateMovementOptions` (threat, flanking, path), `TumbleAwareAoOPenalty`, `SelectBestActionBody`, `BuildAfterStandardActionContext`, `BuildMeleeTurnOptionContext`, `AttackValueThisTurn`, `FlightReachable`, `InPlaceFlight`, `TryHeightOnlyMove`, `TrySecondApproach` and `UseMoveAfterStandardAction` (`WouldBreakTurningAtForAI`), `BuildHealerApproachContext`, `TryHealerFirstAid`, `BuildProneStartContext`, `PlannedActionWorksProne`, `BuildDomainPowerContext`, `SelectBestTargetBody`, `SelectBestArmorPriorityTarget`. `AiAttackGuard`: `CheckTarget`, `IntentFor`. `AiHeightChoice`, `AiMoveAttackMoveChoice`, `AiConsumableChooser.ProvocationCost`, `AiItemCastCandidates.Build` and `AiCastDecider.TouchDeliveryFor` (who may strike), `SelfFacts.JudgeContextOf`, `BreathValue.IsReachable` |
| 19 | Hit points, armor class, classes and concealment of a target | `ScoreTarget` of `AIProfile`, `DragonAIProfile` (and `IsCasterOrHealer`), `SpellcasterAIProfile`, `UndeadBruteAIProfile`, `UndeadIncorporealAIProfile`, `UndeadTacticalAIProfile` (a Fortitude save too); `AIProfile.DefaultShouldUseTwoWeaponFighting`. `AIService`: `CalculateThreat`, `GetTargetPriority` (flanking too), `SelectBestArmorPriorityTarget`, `SelectLowestHPEnemy`, `BuildDomainPowerContext`, `GetPerceptionTargetingAdjustment` and the miss chance in `SelectBestTargetDefault` and `SelectBestTargetFromProfile`. `AiFeatAttackChoice` |
| 20 | Saves, classes and hit points for a spell; whether the spell is legal at this target | `AISpellcastingStrategist`: `GetSaveExploitScore`, `ScoreEnemyTarget`, `ScoreSpellComprehensive`, `GetCounterspellScore`, `GetComponentSituationScore`, `IsLegalSpellTarget`. `SpellcasterAIProfile.ScoreSpell`, `AiMetamagicPlanner.DiceValue`. `SpellValue`: `BuffValue`, `ControlValue`, `IllusionValue`, `AlterSelfValue` (only the true distance inside `ExpectedRoundDamage`). `AIService`: `ScoreCastableSpells`, `SelectHoldChargeTarget` |
| 20b (done) | A maneuver's, a gaze's, a sound's refusal; a foe's reach next round | `AiManeuverChooser`: `DecideCore`, `ProposeCore`; `AIProfile.IsValidTripTarget`; `TurnOptionValue.FoeReach` (constructor, `ReachOf`, `DamageOn`: its threatened squares and distance); `SonicAttackValue.Best`; `AIService.TryActiveGazeOptionTurn` |
| 21 | An area over true squares and hit points | `AreaAimSearch`: `BoardKey`, `ScorePlacement`, `WouldAffect`; `BreathValue.AimFrom`; `ConcealmentValue`: `ZoneValue`, `OutlineValue`; `AIService`: `FindAreaPlacementForAI`, `PlanDirectEffect` |

Three groups in the file are no work by themselves. **Rule questions** (`CheckLegalityForAI`, `ActorActionSet.AllowsNow`, `CanPlaceCreature`, `CanExecute`) stay true; what counts is whom and which square the choice asks about. **Questions of sight** (`SightRules.Sees`, `SquareAttackRules.StrikesAtRandom`, `BelievedSquareOf` and its kin) read the true place to find out whether it is known. **Actions carried out** (a `StartCoroutine`, a `TryNPC...`: 108,415 reads, nearly all in the `Execute...Turn` and `Try...Turn` members) are the rules at work: they come from the legal set's check at the start of an action (`ActionSetShadowCheck`, `legalSet` 1 in the file), not from a decision left open around it, as this line said until step 15.

The probe does not see a choice that opens no `AiDecision` (step 15 gave those of F4 one, and lists what has none), a plain field (spell resistance, a grid position, the feat list) or a condition. The lint counts most of those. A line that no fight reached is missing from the list and still in the lint's tables.

### 14. Memory and witnesses (`fs-memory`)

PURE: nothing reads the memory yet.

Files: new `AI/Knowledge/CreatureMemory.cs` and `Combat/Core/OutcomeRecorder.cs`; `CharacterController.cs`; `Character/Stats/CharacterStats.cs` (`ApplyIncomingDamage`); `SaveRollRules.cs`; the spell resistance roll (`SpellSaveResolver.RollSpellResistance`, and `SpellCaster.Cast`, whose call gives it no creature); the cast core's `FinishCast`; the slot resets (`CharacterController.ResetForNewCreature`, `GameManager.ResetCharacterSlotForSpawn`).

1. Every creature put into a slot gets a running number (`EncounterEntityId`), so a reused slot is a new creature. Its memory is cleared by both slot resets (CRE-046) and between fights.
2. The recorder notes attack results, damage that was reduced or ignored, spell resistance, and spells that went off, for the creatures that see the subject. It rolls no die, prints no line, and no rule reads it. It wraps `ApplyIncomingDamage` from outside, because that method returns early in three places. A swarm's automatic damage passes there too, with the swarm as its packet's `SourceCreature`.
3. Saves follow R22: the caster of a targeted spell learns that it failed; after an area or an effect it does not learn who saved.
4. The existing `DamageMemory` (who hurt me) stays; `CreatureMemory` reads it.

TEST BUDGET: `CreatureMemoryTests` (new), `NpcSlotReuseTests`, `DamagePacketRulesTests`, `SaveRollRulesTests`; `rules/slot-reuse-*`; the full set, hash-equal, with wall time compared.

**Built 2026-12-25** (`docs/TESTING.md` 3.2). What later steps must know:

- **How to ask.** `creature.Memory.About(other)` is null for a stranger, else a `SubjectMemory`: `ArmorClassAtMost` and `ArmorClassAtLeast`, `DamageSeen`, `ImmuneTo(type)`, `ImmuneToWeapons`, `ReductionSeenAgainst(type)`, `DamageReductionSeenAgainst(attackTags)`, `SpellResistanceAtLeast`, `EvasionSeen`, `ImprovedEvasionSeen`, `SpellsSeen` and `TimesOwnSpellFailed(spellId)`. `Memory.SawSpellAt(other, spellId)` asks whether anybody was seen to cast a spell at a creature (step 15b's conditions whose cause was seen); `Memory.HurtBy(other)` reads `DamageMemory`, which also names a foe that the creature never saw strike it, so a fair reader first asks the provider whether it knows that foe. A question writes nothing.
- **For step 15b.** The memory holds what was there to see, for every creature: the Intelligence of 8 that an armor class estimate asks for (DC8) is the reader's test. The bounds are for the whole armor class, cover taken off; a hit on a flat-footed creature lowers the upper one until a miss proves it too low, and newer evidence always beats older. `DamageSeen` is damage alone: healing is not taken off, so an unhurt creature's (visible) state must win over it. Damage reduction is kept by what the weapon counted as (`OutcomeRecorder.TagsOf`), so ask with the tags of the attack in question. A resistance stopped the whole hit if only small hits were seen: the amount is then a lower bound.
- **Who learns.** Every living, conscious creature that sees the one it happens to (`SightRules.Sees`), friend or foe, in either setting of the switch; nobody outside a fight. A caster is seen casting by whoever sees it when the casting ends, or right after an attack spell has ended its invisibility (`OnInvisibilityBreak`), so an Invisibility and a spell from invisibility both have witnesses; a caster that Dimension Door carries into view has none. A spell stopped by a counterspell or a Ring of Counterspells shows a caster and no target; a spell lost before it (concentration, arcane failure) shows nothing. A scroll or a wand is recorded as such (`SpellSeen.Source`), since it is no sign of a caster.
- **Its own spell failed** (`TimesOwnSpellFailed`): the target of a targeted spell saved in the casting itself (`SwarmRules.TargetsSpecificNumberOfCreatures` tells targeted from area), or the spell reached it and visibly did nothing (spell resistance, an immunity, a language, silence, a globe, Shield against missiles). No reason is kept, except that the words of a language-dependent spell did not reach the target (`OwnWordsFailed`, step 17b). It counts once for each cast and target. A missed touch or ray is no failure, by concealment included, nor is a touch that a ward keeps off or a spell that was countered, by a ring too, and an unseen creature at a square tells nothing, also when a held charge finds it (`CastContext.WentToSquare`). A save against half damage counts too: PHB p.177 does not except it.
- **Added beyond the list above:** evasion, seen where it changes the damage (`SpellSaveResolver.ApplyEvasion`), because the fact table asks for it. **Not recorded:** a potion drunk (it is no cast of the core), a Wish, breaths, gazes and other special abilities (step 23 says which of them show what), and an attack at an unseen foe's square, also for an onlooker who sees both.
- **`EncounterEntityId`** counts on for the whole Play session and is never reset, so it must not enter a trace, a log line or anything that is hashed. It may stand in a link tag of `PartyLog` (step 22b): the filter takes the tag off before the line is drawn, and the harness before it hashes the line.
- **Tests** set `OutcomeRecorder.TestField` to their own creatures; without a running fight the recorder is silent.

### 15. One decision, one set of answers (`fs-frame`)

PURE. Files: new `AI/Debug/AiDecision.cs`; the 39 timing scopes; the choices of F4 that have none.

1. `AiDecision.Open` keeps one decision's answers, so an option list asks once. Scopes opened inside another share the outermost one's answers. It works with the timer off, so release builds have it too. The answers live as long as a `MoveSearch` may: one decision that runs without a pause.
2. The choices that have no scope today get one, a swarm's square (`AIService.SwarmMoveSquare`) included. `AiDecisionTimer.Timed`, which runs across casts, keeps no answers.
3. The frame check (Nets, 5), run under `probe=on`.

TEST BUDGET: `AiDecisionTimerTests`, `AiDecisionTraceTests`, `AiBlendPassThroughTests`; the full set, hash-equal, with the frame check clean.

**Built 2026-12-25** (`docs/TESTING.md` 3.2). What later steps must know:

- **How it works.** `using AiDecision.Scope timing = AiDecision.Open(bucket, actor);` is the timing scope plus the decision's kept answers (`KnowledgeFrame`, `AI/Knowledge/KnowledgeFrame.cs`). `KnowledgeService` asks through it, so no caller changes: `KnownTo`, `RulesRoster` and `Where` are answered once, `ViewOf` gives a view that keeps each fact it was asked for, and `Numbers` gives one object for each pair. The members of that object are **not** kept: they are live under open information, so step 15b's provider must keep its own estimates if they cost much. `Has` is passed on too.
- **The rule for a decision:** it reads and chooses, without a pause, and changes nothing on the board. Close it before the action; `AiDecisionTests` fails on a decision held across a `yield return` or opened without `using`. An action begun inside one all the same makes it forget its answers and keep none after that (`AiDecision.StopKeeping`, called by `RunAIAction`). Code that tries out a square or a height by moving the creature there must call it as well; no choice does so today.
- **The frame check** (`FrameCheck`, on with `probe=on`) asks every kept question again when its answer is used and when the decision ends. A difference is a line in `frame-check.tsv` (decision, question, both answers) and makes the run STALE-ANSWERS. For the numbers it compares every member of `SubjectNumbers` that takes no argument, from the first ask to the end. **It sees only what was asked through `KnowledgeService`**, and today most reads still go past it, so each of steps 17 to 21 must run it again.
- **Who has a decision now.** The 38 scopes that were decisions (all but the legal set's check), all of F4 with the beetle's spray, the swarm's square, and the AI's own picks beside them: the flurry, the smite, Haste's extra attack, the natural attack in a grapple, the walk to a touch target, whom to hold a charge for, and the three readied actions of `AiReadyChoice`. Where a method chose and then acted, only the choosing part is inside; the adaptive 5-foot step's is now `ChooseFiveFootStepForAdaptiveFullAttack`.
- **Who has none yet:** `AIService.TryChooseGazeSwitchForAI`, `TryFindSearchDestination`, `TryFiveFootStepOutOfThreat` and `TryMinimumMoveTurn` (their inner choices have one); the grapple's action and escape, the overrun's path, the breath's aim, an item's area and Alter Self's form in the rules partials; and `Combat/Behaviors/`. The step that converts one opens it there.
- **Bare timing scopes** are left in two places: `AiDecisionTimer.Timed`, whose consumer casts between two steps, and the legal set's check, which is a rule.
- **`TruthProbe`** charges a read in a rules partial to the file that opened the decision, so a choice in one has lines in `truth-probe.tsv`. Over the three soaks and `rules/*` seed 1 only three read a foe's truth in their own code: `AimAcidSpray` (24 reads), `ChooseFiveFootStepForAdaptiveFullAttack` (16) and `ChooseCleaveTargetForAI` (12). The others hand the list to a profile, which is AI code and was on the list already, or read what the probe does not see (a grid position): steps 17 and 21 still find those by grep.

### 15b. The fair provider (`fs-provider`)

NEUTRAL: the option exists, and the default stays open. Builds Q2's answer.

Files: new `PerceivedKnowledgeProvider.cs`, `EstimateTable.cs`, `ConditionVisibility.cs`; `GameSettings.cs`; `AIService.Initialize` and `Cleanup`; `ScenarioRunner.cs`; `StaticSuiteRunner.cs`; new `Tests/AI/FairTwinTests.cs`.

1. The provider of "What `Where` answers" and the fact table. It writes nothing.
2. Intelligence tiers filter the view (DC8): an animal does not weigh armor, and only Intelligence 8 or more uses AC bounds.
3. The setting and the harness option `info=open|sight|fair|pair`. `sight` uses perceived squares with true numbers, so a problem can be traced to one half. The harness and the static suite runner pin `open` unless told otherwise.
4. Four places fall back to the target's true AC when the view does not give it: `KnownAC` in `AIService`, `AiFeatAttackChoice` and `AiMoveAttackMoveChoice`, and `AiManeuverChooser`. They become "no view, no term".
5. The decision trace says where each square and number came from: seen, heard, told, remembered, estimated.

Tests: `PerceivedProviderTests`, `EstimateTests`; the pair run over scenarios in which every actor is scripted (Nets, 6).

TEST BUDGET: the new suites, `AiDecisionTraceTests`, `ConsiderationTests`, `PersonalityBlendTests`; the full set, hash-equal; one run of `smoke/*` at seed 1 with `info=fair`, which must raise no exception, because the owner can switch fair information on from step 16.

**Built 2026-12-25** (`docs/TESTING.md` 3.2). What later steps must know:

- **How it is chosen.** `GameSettings.information` (`InformationMode`: Open, Sight, Fair; `DefaultInformation` is Open, and outside Play mode it is always Open) reaches `KnowledgeService` through `InformationSource`, which `AIService.Initialize` sets and `Cleanup` removes. `KnowledgeService.Provider` gives `OmniscientKnowledgeProvider.Instance`, `PerceivedKnowledgeProvider.Sight` or `.Fair`. A test's assignment to `Provider` goes before the setting; null, or what the setting gives anyway, ends that. Step 16's button writes `GameSettings.Instance.information`, and step 24 changes the constant.
- **Files beyond the plan's list:** `AI/Knowledge/EstimatedNumbers.cs` (the `SubjectNumbers` of a stranger; it alone reads `EstimateTable`), `AI/Knowledge/SeenLook.cs` (what a foe looked like), `AI/Debug/UnknownTargets.cs` (net 4), `Tests/Utilities/FairBoard.cs` (a small board under fair information, for the suites of steps 17 to 21).
- **`Where`** follows the list above. The square of a foe out of sight comes from `LastKnownPositionTracker` with the round it was learned in, and 50% concealment. It is Pinpointed when it was learned, by whatever sense or from an ally, since the observer's last turn began (`LearnedAt` against `TurnBeganAt`), else Remembered. A creature that died or left play is not answered for, even if nobody saw it die (a choice, as `SquareAttackRules` does; the tracker does not record who witnessed a death): `SightRules` does not see the dead, so a corpse has no square and no facts, while `TargetNumbers.Alive` says that it is dead. **Step 16 must draw corpses itself** (DR23); `Where` does not give them. It must also not let the "?" of a foe vanish when the foe dies unseen, which would tell the player.
- **Its own side** (DC10): itself and its allies, with the true facts and `OwnSideNumbers`: the true numbers, but where a question takes in a stranger as well, that stranger is what the observer knows of it (a foe's weapon hits without its magic, alignment or metal; the opportunity attack goes against the estimated armor class; a sonic attack counts whom the observer sees, not who is secretly immune); an ally it does not see has no square and none of the facts that depend on one. A neutral creature is a stranger.
- **The view.** The look is Apparent while the foe is seen and Inferred from the memory of it. Wounds, state, flight, conditions and the threat it poses are known only while it is seen. Caster and Healer are known once a spell of its own, or a healing, was seen; the look shows Mindless for oozes, vermin and constructs only. Of the creature tags only those that name a type, a race or a shape of body show (`KnowledgeFacts.IsKindTag`; a new tag of that sort goes there), and none under a disguise or in another shape. The tier test is on armor and shield (animals and the mindless do not weigh them), and on the armor class bounds (Intelligence 8 or more).
- **The tracker** keeps how a square was learned (`HowLearned`: seen, heard, told; `RoundLearned`) and the look (`LookOf`), written with the square by the same writers and cleared with it. The look (`SeenLook`) holds the size, the natural reach, the natural attacks, the worn armor, what was in hand, the race, the type and the tags, and the reach, the natural attacks and the harm of a cure or inflict spell are answered from it, so a change made out of sight does not show. The look outlives a square that was given up, and ends with the creature's slot or the fight. A square told by an ally brings no look. No rule reads any of it.
- **Conditions** (`ConditionVisibility`). Every `CombatConditionType` is sorted into one that shows and one that does not, and `PerceivedProviderTests` fails on a new one that nobody sorted. A stable foe looks to be dying. A question here reads `HasConditionDirect` and `PeekCondition`: `HasCondition` and `GetActiveConditions` rebuild the condition records. One that does not show is known to whoever imposed it or saw the spell cast. `KnowsSpellOn(observer, subject, spellId)` answers the same for a spell effect; it has no caller yet (steps 16 and 19).
- **Additions to the estimates' table:** touch armor class 10 + size + 1; no natural armor for an unarmored humanoid, and at most 10 for the rest; Strength by size from the steps of MM p.291, for trips, grapples and holds on a weapon; a move of 6 squares, 4 for Small creatures and in medium or heavy armor, 8 for Large creatures that are not humanoid; an unseen weapon does 1d8. An unhurt foe is taken to be whole whatever damage was seen.
- **"No view, no term"** is `TargetNumbers.KnownArmorClass(observer, target)`, an `int?`. It replaces the three `KnownAC` helpers and the maneuver chooser's fallback.
- **The harness.** `info=open|sight|fair|pair`, and `.Information(mode)` pins a scenario over the option. Under `info=pair` every scenario without an AI-run actor plays twice, open and then fair, and a different hash makes the run INFORMATION-DIFFERS; the others are left out by name. A scripted step in which the AI still decides something (a monk's Stunning Fist) is marked `.AiDecidesInStep()` and left out. Net 4 fails a job under sight or fair information; scripted steps do not count.
- **What fair information does today.** `rules/*` at seed 1 with `info=fair`: 19 of 1,337 jobs fail, none by an exception. Eighteen are scenarios whose expectation needs true numbers (the wound band priority, the softest target, the death touch, the trip scorer, aid another, total defense against damage reduction, a dragon that knows of a fire immunity): steps 18 to 19b pin them open or give them a fair twin. The other one is net 4's only entry: in `rules/fs-dark-random-square` the AI strikes at random for a goblin that it does not know of, because its target list is still everybody; step 17 owns it *(done: it knows of nobody, so it does not strike; the scenario is pinned to open information)*. The three soaks with `info=fair` pass whole, without an entry of net 4, and the frame check under `probe=on` finds no stale answer.
- **For steps 17 to 19b:** each converted choice gets a line in `FairTwinTests.ReadAll` and its hidden fact a `Twin(...)`. Today the suite covers the facts, the numbers of a foe, the considerations, the maneuver scores and the observer's own opportunity attack, hit taken and sonic attack against that foe. Not covered, and still read from the truth: the miss chance of an own-side attacker against a foe (`MissChanceFrom`, `MissChanceIfOutlinedFrom` and `MissChanceWithoutMagicalDarknessFrom` read the foe's senses) and the +2 of an unseen attacker *(corrected at step 20: that +2 is in the touch attack modifier, `TouchAttackModifierOf`; `MeleeModifierAgainst` never had it)*; **step 20 converted both**. What a creature is known to be immune to, beyond what shows or was witnessed, waits for step 20b.

### 16. The party's map (`fs-view-board`)

IDs: narrows UI-054. NEUTRAL. Builds Q3's answer. **The first step where the owner can switch fair information on.**

Files: new `UI/Presentation/PartyView.cs`; `PresentationBeat.cs`, `TokenView.cs`, `ElevationBadge`, `StatusEffectIndicator`; `CharacterHoverTooltipUI.cs`, `CharacterInfoPanel`, the NPC panels; `Services/TurnService.cs` (the initiative strip); `_Core/SceneBootstrap.cs`, `Utilities/DebugCommands.cs`.

1. The screen table above, captured when the rules run. The strip's "Surprised" list (`TurnService.GetInitiativeDisplayString`) follows it too.
2. The tooltip and panels ask `PartyView` before they read the square's occupant.
3. The button and Ctrl+L. Until step 24 the label says "preview", because the AI still knows more than it should.

TEST BUDGET: `PartyViewTests` (new), `CombatPresentationTests`, `TokenViewTests`, `TokenPictureElevationTests`, `PresentationHoldTests`, `PlaybackSchedulerTests`; the full set and `group=pair` over `smoke/*`, hash-equal. The look is the owner's check in Play mode.

**Built 2026-12-25** (`docs/TESTING.md` 3.2). What later steps must know:

- **`PartyView`** (`UI/Presentation/PartyView.cs`) is the one answer to what the player may be shown; how it works and who asks it: `docs/architecture/combat-and-grid.md` "The party's view". Steps 22 to 22d ask it too: `Of` for a creature, `UnseenName` for its name, `At` for a square (the highest living creature, then a "?", then a body), `Knows` and `KnowsSpellOn` for a condition or a spell (never of a creature that nobody sees). `TurnText` is null for a creature the party does not know of: the indicator then stays as it is.
- **Files beyond the plan's list:** `UI/Presentation/PartyMarker.cs` (the ring and the "?"), `SummonedCreatureVisual.cs` (a stranger's summon shows no duration), `SightRules.SeesBody` (a corpse is looked at as if it lived; no rule asks it), `SightRecorder.FindsNobodyAt` (the test that ends a remembered square, one for the living and the dead; `WouldSeeAt` and `OtherSenses.Reaches` answer for a place even when the foe has died), `CombatPresentation.cs`, `CombatUI.cs`, `AIService.cs` (the turn indicator), `GameManager.cs` and `GameManager.NPCTurns.cs`, and the two runners, which refresh the button's label.
- **Who counts.** The party's characters that are alive and conscious, and whoever acts under the player's control. A summoned or charmed ally is always drawn, but what it alone sees shows only on its own turn. If every party member is unconscious, no foe is drawn. The ring needs an acting character, so it does not show while an AI-run creature acts.
- **Choices, not rules** (the owner may overrule): a stranger's panel gives its name, its kind and "Unhurt", "Wounded" or the state it is visibly in; "Wounded" looks the same at every depth. Its weapon and armor are named without their enhancement. Its panel is veiled in place, never closed up, since the panels are bound to slots. The Info button switches between open and fair; the `sight` setting is the harness's alone.
- **Left as it is:** the light on the map is still what a human sees from the ground (`LightTint`), not what the acting character sees; the area pictures and the Flaming Sphere are always drawn. The playback can take one step into the unseen before the token goes. The limits of the narrowed UI-054 list the rest.
- **What to look at in Play mode** (the owner's check): switch Info to Fair in a fight with an invisible or a fogged foe. The foe's token goes, a "?" stands where it was last seen and fades by the round; the panel, the tooltip and the strip say "Unseen creature"; a foe that only another character sees has a thin blue ring.

### 17. Who is there (`fs-roster`)

PURE under open information. Files: `_Core/GameManager.cs` and the 41 files that call `GetAllCharactersForAI`; the files of F4's table; `Combat/Behaviors/FlightRules.cs`.

1. `GetAllCharactersForAI` goes, so the compiler stops at each of the 93 calls (and eight in the tests), combat basics' new AI choices (`AiReadyChoice`, `AiFeatAttackChoice`, `AiMoveAttackMoveChoice`) and the swarm's two lists (`BuildSwarmTargetCandidates`, `SwarmFriendsHarmed`) among them. Each becomes "everyone, because this is a rule" or "those this creature knows". The list of decisions goes into the commit body.
2. **The choices that take the list another way (F4, sixteen known) are converted by hand.** The compiler does not stop at them. First grep every `GetAllCharacters()` and `Combat_GetAllCharacters()` call, about 105 outside the tests at b9926266, and write "rule" or "choice" beside each.
3. `RulesRoster` serves the flanking and threat tests used inside AI estimates.

New scenario, pinned to fair: `rules/fs-ai-loses-invisible-pc`.

TEST BUDGET: `OmniscienceLintTests`, `TeamUtilityTests`, `FlankingReachRulesTests`, `BardClassRulesTests`; `rules/cleave-*`, `rules/*fright*`, `rules/*summon*`, `rules/rage-*`, `rules/improved-grab-*`, `rules/pin-*`, `rules/*wild-shape*`, `rules/*lay-on-hands*`, `rules/bard-*`, `rules/turn-undead-*`, `rules/sphere-directed-*`, `rules/swarm-*`; the full set, hash-equal.

**Built 2026-12-25** (`docs/TESTING.md` 3.2). What later steps must know:

- **The names.** `GetAllCharactersForAI` and `GetClosestAliveEnemyToForAI` are gone. A rule calls `GameManager.GetCombatantsForRules()` (inside `GameManager` the private `GetAllCharacters()`, the same list), a choice `KnowledgeService.KnownTo(chooser)`, a flanking or threat test in an estimate `RulesRoster(chooser)`, and `SeenOf(chooser, list)` where a method is handed its creatures. `SeenOf` is a member of the provider: open information returns the list as it is, without a look at anyone, and it may be the same list, so nobody changes it.
- **The lint counts it.** `OmniscienceLintTests` has a fifth table, calls that ask for everybody: 12 in 6 files, each a rule. A new one in the AI's files fails.
- **Rules that stay in the AI's files,** and read everybody: the source of a condition found by name (charm, confusion, fascination, fear, a turning); the nearest creature a confused one goes for (`ConfusedBehaviorController.FindNearestCreature`: PHB p.212 and DR37 decide it, for a PC too, and what it has not noticed is passed over by the sight rule in both settings); whom a swarm harms where it lies.
- **A deviation from F4's table: the creature to flee from** is a rule here. It is asked only when the turned condition names nobody, `FlightRules.Turner` feeds the legal set and the forced flight of a PC as well, and the setting may not reach a rule (DC3). `AIService` asks the same question the same way.
- **Choices on a rule's list.** Coup de grace, turn undead and a started coup de grace take the rule's list. A coup de grace, begun or whole, leaves out whom the creature does not see (`GameManager.CoupDeGraceTargetsForAI`), because the list goes by a foe's true place and state; turning leaves out whom it does not know of (`AIProfile.DefaultShouldTurnUndead`). Cleave needed nothing: `CleaveRules.Candidates` offers only what the attacker sees or has pinpointed. The directed sphere and the acid spray count only victims that the chooser sees. The Dimension Door escape answers for the player's caster too, so it goes by the foes which that caster knows, at the squares where it has them (`Where`). The AI's Wish (`WishExecutor.DecideAIWish`, out of scope, its own side only) asks `KnownTo` and is on the lint's list. Spiritual Weapon's own next target (`GameManager_Spells_S.cs`) stays a rule.
- **A swarm** still walks the whole fight in `BuildSwarmTargetCandidates`: prey it does not know of only tells it that the fight is not over, so it goes looking, as in open play.
- **More decisions** (`AiDecision.Open`): the gaze switch, the search destination, the 5-foot step out of a threat, the minimum move, both grapple squares, the scroll and wand aim and the charmed creature's foe. Two of them are new methods, `ChooseMinimumMoveSquare` and `ChooseFiveFootStepOutOfThreat`, because they acted in the same method.
- **For step 18,** still read at the true place, though only of known creatures: `AIProfile.DefaultShouldRage`, the wild shape and lay on hands distances, the heights (`AiHeightChoice`), the target in `AiManeuverChooser.AlliesThreatening`, the gaze switch's allies, the adaptive full attack's next foe; the summoned creature's square (`GameManager.FindAiSummonSquare`); in `AIService` the nearest foe of `BuildAfterStandardActionContext`, the foe that `ChooseFiveFootStepOutOfThreat` steps away from and the range of `FindClosestEnemyInRange`; the distance and height in `AiReadyChoice.ChooseSetAgainstCharge`; the ally's distance in `GrappleSystem.ShouldNPCRenewDuePin`; the order by distance in `AIProfile.DefaultShouldTurnUndead`; the creatures that a flight's Dimension Door must lead away from (`FlightRules.EndsFartherFromAll`). `ChooseMinimumMoveSquare` counts only the threats it sees already.
- **For later steps,** true numbers of creatures that may be unseen: the class of the pinned creature (`ShouldNPCRenewDuePin`), the Hit Dice of the undead to turn (`DefaultShouldTurnUndead`) and the weapon and speed of the charger (`ChooseSetAgainstCharge`) at step 19; the caster's class, level and prepared spells in `AiReadyChoice.ChooseCounterspell` at step 20; the acid spray at step 21 (`GameManager.AimAcidSpray` aims at the trigger's and a remembered foe's true place, and the player's prompt appears by it).
- **Under fair information** (`rules/*` seed 1): 18 failures, for steps 18 to 19b (run 20261225-194016): those of step 15b but for `rules/fs-dark-random-square`, which is pinned to open information now. Net 4 is empty.
- **Scenarios:** `rules/fs-ai-loses-invisible-pc`, pinned to fair, and its control `-open`: a barbarian that has lost its foe does not rage at it; under open information it does.

### 17b. The first fair fights (`fs-first-fair`)

NEUTRAL under open information. The first time the whole AI runs on what it knows.

1. Run the fair third of the three soaks and smoke with `info=sight`, then `info=fair`.
2. Fix every exception, every action at an unknown creature and every AI turn that does nothing because it has no view. No tuning.
3. Record outcomes, rounds and stalemates as the first fair baseline.

TEST BUDGET: the twin and provider suites; the full set, hash-equal; the fair third.

**Built 2026-12-25** (`docs/TESTING.md` 3.2, "The first fair baseline"). What later steps must know:

- **No exception, no action at an unknown creature,** no pick outside the legal set, and decision times like open play's.
- **`info=sight` plays like open information** in the whole fair third: no hash differs. So every difference of the fair runs comes from the numbers.
- **One fault, fixed: the score asked the provider and the choice of a target read the truth.** A wizard before a locust swarm found its spells worth casting (it cannot know the immunity), was then refused the swarm as a target, and only walked to and fro, 22 rounds long (random soak, seed 3). `AISpellcastingStrategist.IsWastedOnSwarm` (it takes the caster now) and `IsRefusedLanguageOrSuggestionTarget` ask `TargetNumbers`, as `SpellValue` does. This is a piece of step 20's item 2: the immunity of a swarm and a missing language cost a caster each spell once. **Of a language it knows more, and less** (the step's review; `EstimatedNumbers.LanguageProblem`): it knows without a try its own silence, and a deafness or a Silence whose cause it made or saw; and only a spell that failed for its words teaches that they do not carry (`SubjectMemory.OwnWordsFailed`), never a save, or a foe that had saved once would betray that it has gone deaf since. **Steps 18 to 21 must convert a score and the choice that follows it together,** or a creature is left with a plan it may not carry out.
- **A lesson learned is per spell** (`EstimatedNumbers.LearnedByFailure`): the wizard of seed 3 loses a magic missile, a scorching ray, a ray of frost and an acid splash before it stops. Whether one failure should teach it about all such spells is a tuning question for step 20 or 24.
- **Turns that do nothing in open play too,** so not touched here: AI-063 (a caster with nothing worth casting stands still) and AI-126 (filed: a medusa shoots at a foe she has turned to stone, the stalemate of the specials soak's seed 14; under fair information that fight goes another way) and AI-127 (filed: a caster that walks to its preferred range never casts with the standard action left; the wizard of the same seed, rounds 3 to 9, in both settings).
- **Scenarios:** `rules/fs-ai-swarm-costs-spell-once` and `rules/fs-ai-language-costs-spell-once`, pinned to fair. `rules/swarm-immune-single-target-ai` and `rules/suggestion-language-gate-ai` are pinned to open information: they show that the AI never makes a mistake that it now makes once.
- **`rules/*` under fair information** (seed 1): the 18 failures that step 17 names, for steps 18 to 19b.

### 18. Where to go (`fs-moves`)

IDs: narrows AI-051 (closed at step 24). PURE under open information.

Files: `AIService.EvaluateMovementOptions` and its 17 calls in 3 files; `Services/MovementService.cs`, `_Core/GameManager.cs` and `Grid/PathSearch.cs` (`OpenMoveSearch`, `MoveSearch`), `Combat/Core/ThreatSystem.cs` (`PathThreats`); the rest of `AIService`'s movement (`TrySecondApproach`, `ApproachCannotReach`, `SwarmMoveSquare`, `SwarmFriendsHarmed`); `AI/AIProfile.cs`, `AI/Profiles/SwarmAI.cs`; `AI/AiHeightChoice.cs`, `AiOutOfReach.cs`, `AiAttackGuard.cs`, `AiReadyChoice.cs` (`ChooseSetAgainstCharge`); `Combat/Maneuvers/GrappleSystem.cs` (`ShouldNPCRenewDuePin`); `GameManager.NPCTurns.cs`; `Spell/Resolution/GameManager.CastDeciders.cs`; `Combat/Behaviors/` (frightened, suggested).

1. Movement scoring asks `Where` once, before its loop over squares, beside the one `MoveSearch` it opens there. Threat and flank terms count only for a creature it sees.
2. The price of a path counts opportunity attacks only from creatures it sees. `MovementService.FindPath` and `MoveSearch` report them all, for the rules; the places where the AI reads `ProvokesAoOs` and `ProvokedAoOs` (about seven in `AIService`, a caster's walk to its touch target in `GameManager.CastDeciders`, the frightened and the suggested creature) filter them first. Two ways do it without a second search: `ThreatSystem.PathThreats` already takes `excludedThreateners`, which `OpenMoveSearch` can pass on for an AI's search, or a filter where the list is read. An AI move hands the executor a destination, and the executor searches again for itself, so what the AI left out still strikes. Where a move carries its own list of provokers (a split move, `GameManager.MoveAttackMove.cs`), that list stays complete. The square to escape a grapple to (`AIProfile.DefaultChooseGrappleEscapeSquare`) analyses the path itself, with `ThreatSystem`, and gets the same filter. An unknown threat still strikes when the creature moves.
3. The attack guard asks about the believed square when the target is not seen. *(Done at step 8, but for a strike at a random square, which keeps the test of the foe's true place.)*
4. Where a routine walks to the target's true square today, it walks to the believed one, at the believed height. *(Step 8 did it with `AIService.PlaceToGo` for the melee approaches, the second move of a turn, the kiter's advance and a summoned creature's approach, because a creature that attacks a believed square has to get there.)* What is left is the rest of a summoned creature's moves, the range tests that still measure to the true place (`AIProfile`, two in `AIService`), and a swarm's choice of prey and of the square that harms the fewest friends. The search itself is already fair and stays (F8). A second move after a search that found nobody would change open play, so it stays with AI-122.
5. Which squares are legal to enter or end in stays true for everyone, because it is a rule (PHB p.148): `SquareGrid.CanPlaceCreature`, `MovementService.IsValidMoveDestination`, `GameManager.EndMoveInLegalSpace`.

Twins: an unseen rogue here or there. New scenarios, pinned to fair: `rules/fs-ai-goes-to-last-square`; `rules/fs-ai-no-flank-on-unseen`; `rules/fs-ai-walks-past-unseen`.

TEST BUDGET: `MovementLegalityTests`, `PathSearchTests`, `AerialAiTests`, `AerialMovementRulesTests`, `FairTwinTests`; `rules/flier-*`, `rules/ranged-*`, `rules/*charge*`, `rules/ai-second-move-*`, `rules/swarm-*`, `rules/illegal-end-*`; the full set, hash-equal; the fair third.

**Built 2026-12-25** (`docs/TESTING.md` 3.2). What later steps must know:

- **`KnownPlace`** (`AI/Knowledge/KnownPlace.cs`) is what a choice asks for a place: `Distance`, `DistanceFrom` (a square the chooser would stand in), `DistanceBetween`, `CastDistance`, `AnchorDistance` (the ground plan count), `InWeaponRange`, `SquareOf` (where to walk; null when it has no idea, and a move choice given null makes no move: nobody walks toward or flees from a place it cannot name), `TrySpace` and `IsSeen`. Under open information it is the true place, free of a sight walk. Under fair information a creature in sight is measured where it stands, one out of sight at the square and height last known, with the size it was seen to have; without a square the distance is `KnownPlace.NoIdea`, which is out of every reach: do not add to it or multiply it. `TargetNumbers.SquaresApart` is gone, and with it the last `[KnowledgeLegacy]` mark.
- **`KnowledgeService.ShowsTruePlaces`** serves `KnownPlace` alone *(and since step 21 `KnownSpaces`, in the same file)*; the lint counts any other reader as a read of the setting.
- **A path's opportunity attacks.** `GameManager.OpenMoveSearch`, `FindFlightPath` and `FindRunPath` take `attackers`, the creatures whose attacks the path reports (null: everybody, the rule). A choice hands over `RulesRoster(mover)`; the executor searches again for everybody, so whoever was left out still strikes. The frightened, the suggested and the withdrawing creature do the same, and `AiTumbleChoice` tumbles only for a creature it sees. A split move does so too: `AiMoveAttackMoveChoice` weighs only the foes it sees for its legs, its shot and its end square, and `MoveAttackMoveRequest.Attackers` tells the shared plan whose reach the legs go round (null, the player's: every enemy's); the attacks that the legs provoke are everybody's.
- **An unseen patient, ward or ally** has no square under fair information, so a healer neither walks to it nor gives it first aid, and lay on hands leaves it out. A charge needs a target in sight anyway (PHB p.155); the charge estimates ask that first now.
- **Heights.** `AiHeightChoice` takes a foe out of sight to be where it was last known, at the height last known and able to fight.
- **A creature walks past a foe that it has pinpointed but does not see** as if it could not strike, by item 2's words ("only from creatures it sees"). In `rules/invisible-pinpoint-ai` the goblin therefore walks past the wizard it hears, whose opportunity attack ends the invisibility; the scenario is pinned to open information. Step 24 may count a pinpointed foe's reach too, if the fair fights show that it costs too much.
- **No square, no move.** A charmed or confused creature walks by `AIService.PlaceToGo` too, and stays where it is when that is null.
- **Left at the truth.** A strike at a random square in the dark, whose test of reach keeps the foe's true place (`SquareAttackRules`, `AiAttackGuard`; step 8); the *size* of an unseen foe at its believed square, in `SquareAttackRules` and `TargetNumbers.BelievedSpaceOf`, which both sides share since step 8; the caster to guard in `BelievedDistanceSquares`; the place of whoever a compulsion flees from or obeys, a rule; what a foe out of sight can do in `TurnOptionValue.FoeReach` and the breath and gaze aims (step 20b); the spell ranges in `AIService` (step 20); whether an undead is still within 60 ft. and in line of effect of a turning (`GetTurnUndeadCandidates`, step 19 item 5); `GetTargetPriority` and the distances in the profiles' `ScoreTarget` (step 19).
- **Scenarios.** `rules/fs-ai-goes-to-last-square`; `rules/fs-ai-no-flank-on-unseen`, `rules/fs-ai-walks-past-unseen` and `rules/fs-ai-spring-attack-past-unseen`, each with an `-open` control.
- **Under fair information** (`rules/*` seed 1): the 18 failures of step 17b, for steps 19 and 19b, and no other.

### 19. Whom to fight (`fs-numbers-targets`)

PURE under open information.

Files: `AI/AIProfile.cs`, the 10 `ScoreTarget` overrides in `AI/Profiles/`, `AI/Custom/CustomAIExample.cs`; `AIService.cs` (target priority, `CalculateThreat`); the choices of F4 that call `ScoreTarget` (the summon, the adaptive full attack, Cleave); `AI/AiReadyChoice.cs` (`ChooseSetAgainstCharge`); `Combat/Maneuvers/GrappleSystem.cs` (`ShouldNPCRenewDuePin`); `Combat/Special/TurnUndeadSystem.cs` and `AIProfile` (the choice to turn undead).

1. Hit points, AC and saves come from the provider's `Numbers`; class and caster status from what was seen; conditions through `ConditionVisibility`.
2. The score for an unrolled ward (Sanctuary) applies only once the creature has seen a save against it. A swarm's choice of prey asks `SwarmRules.CanHarm` today, the rule itself; it then skips only a creature whose immunity or ward it knows. The damage keeps the rule.
3. A paladin's smite goes by what it saw of the target, not the target's alignment.
4. The recipe "Write a fair scorer".
5. Turning (added at step 18): the choice starts from `GetTurnUndeadCandidates`, the rule's own test of range and line of effect, so an undead out of sight drops out of it when it walks off. The choice goes by where the undead is believed to be; the turning itself keeps the rule.

Twins: hit points, AC, class, a feat. New scenarios, pinned to fair: `rules/fs-ai-picks-without-hp`; `rules/fs-ai-learns-ac`.

TEST BUDGET: `AIProfileFrameworkTests`, `ManeuverChooserTests`, `PersonalityBlendTests`, `FairTwinTests`; `rules/sanctuary-*`, `rules/ai-*`, `rules/swarm-*`, `rules/ranged-behaviour-*`, `rules/caster-archetype-*`; the full set, hash-equal; the fair third.

**Built 2026-12-26** (`docs/TESTING.md` 3.2). What later steps must know:

- **`SubjectNumbers` grew by what a target score asks:** `MaxHitPoints`, `HitPointFraction`, `LiesUnconscious`, `Level`, `TouchArmorClass`, `StrengthModifier`, `DexterityModifier`, `AbilityDrain`, `ActsCharmed`, `Spellcaster`, `HasClass`, `WithoutMind`, `AnimalMind`, `SmittenBy`, `ImmuneToPoison`, `ImmuneToDisease`, `ImmuneToStunningFist`, `WardSaveAwaits`, `HarmedBySwarm`, `FeintResistModifier`, `Humanoid`, `OutOfFight`, `HeldByTurning`, each with a facade in `TargetNumbers` (`LevelOf`, `KnownAs`, `TouchArmorClassOf`, ...). The recipe "Write a fair scorer" (`docs/DEVELOPMENT_RECIPES.md`) says how to add one.
- **A class** is known from spells cast from a creature's own slots (`EstimatedNumbers.SawCast`; not a scroll, a wand or a spell-like ability): Cleric once one healed or is on no wizard's list, else Wizard. No other class is guessed. Step 20 can use the same test for its caster scores.
- **An alignment** never shows. Under fair information a paladin smites an undead or a creature seen to cast an evil spell, and nobody else: it keeps its smite from an orc until step 23 brings lore (AI-065).
- **Learned by failure.** `CreatureMemory` keeps two more facts, written by `OutcomeRecorder`: that a Sanctuary stopped somebody (`OnSanctuaryHeld`, from the failed save in `WardSaveLedger`; a save that succeeds shows nothing), and that a swarm lay on a creature for nothing (`OnSwarmAttack`). The fair answer is "learned it, and it still holds": the end of a ward is not hidden. Step 20's immunities can follow this.
- **Turning.** `AIProfile.UndeadToTurn`: of the undead it sees, the rule's candidates; of those out of sight, whoever looked undead and is believed within 60 ft. and in line of effect. The turning takes whoever is there. One out of sight is skipped as turned already when it was fleeing at the last sight of it (`SeenLook.Turned`) or while the cleric's own turning holds it (`EstimatedNumbers.HeldByTurning`).
- **The choices of F4** (the summon, the adaptive full attack, Cleave) call `ScoreTarget` or `GetTargetPriority` and came along. Whether a foe is out of the fight (Cleave, the readied action, Whirlwind Attack, the move after an attack) is `TargetNumbers.OutOfFight`: of a foe out of sight only its death is told.
- **Flanking in `GetTargetPriority`** counts only for a target it sees, as `FactKey.FlankingNow` does.
- **Left at the truth.** Grapple modifiers, trips and feints as maneuvers (step 20b); every spell choice, the counterspell, the target of a held charge, the class reads of the lich's and the spellcaster's cast rules (step 20); what `BuildAttackBonus(target, ...)` takes from the target's state in the flurry, Rapid Shot and two-weapon choices, and `IsFlatFootedCondition` in the feint choice (step 20b; no lint counts them); a creature's own side, which it knows. `CombatEndRules.IsOutOfFight` is still asked directly in Manyshot and the gaze switch, which take only foes that the creature sees.
- **The lint** counts 102 number reads in 16 files (162 before), 78 positions (93) and 25 classes (43). `DistanceLintTests` lost six profiles.
- **Scenarios.** `rules/fs-ai-picks-without-hp` and `rules/fs-ai-learns-ac`, each with an `-open` control, and `rules/fs-ai-swarm-learns-prey`. The armor class one gives its hero no profile (`.Profile("hero", () => null)`): only the default priority weighs armor class. The scenarios whose choice needs a true number are pinned to open information, each with its reason: the wound bands, the two paladin smites, the personality fights that count hit points, the immune prey of a swarm and the set spear.
- **Under fair information** (`rules/*` seed 1): 10 failures, from 18 (run 20261226-012518), no other than expected and all for step 20b: `rules/ai-maneuver-trip-when-odds-good`, `rules/ai-maneuver-trip-fail-redecided`, `rules/maneuver-trip-counter-ui-ai` and `-decline`, `rules/breath-single-action-dragon-charges-ai` and `-attacks-adjacent-ai`, `rules/fs-gazer-spares-allies-ai`, `rules/shadow-mastiff-bay`, `rules/cb-spring-attack-ai` and `-ai-ui`.

### 20. Which spell (`fs-numbers-spells`)

IDs: closes AI-011. PURE under open information.

Files: `AI/AISpellcastingStrategist.cs`; `AI/Valuation/SpellValue.cs`; `AI/AiReadyChoice.cs` (`ChooseCounterspell`).

1. The strategist's direct reads of saves, resistances, immunities and class.
2. An immunity, a language or a spell resistance that the creature does not know costs it the spell once. Then it remembers, as far as R22 lets it notice. *(Done at step 17b for a swarm's immunity and for language.)*
3. The strategist's own stores that nothing fills (`RegisterPlan`, `RecordIneffectiveDamage`, `RecordSpellSaveSuccess`) are deleted; `CreatureMemory` takes their place.
4. `GetEnemyTypeScore` and the test that finds it by reflection change together.

Twins: a Will bonus, fire immunity, spell resistance, language. New scenario, pinned to fair: `rules/fs-ai-fireball-immune-once`.

TEST BUDGET: `AiSpellScaleTests`, `SwarmImmunityStageTests`, `NpcSpellLoadoutTests`, `AdeptCastingTests`, `AiSpellLikeCandidatesTests`, `KnowledgeFactsTests`, `FairTwinTests`; `rules/caster-*`, `rules/npc-*`; the caster soak first, then the full set, hash-equal; the fair third.

**Built 2026-12-26** (`docs/TESTING.md` 3.2). What later steps must know:

- **`SubjectNumbers` grew by what a spell choice asks:** `OfCreatureType`, `ListedResistance`, `Withstood`, `SpellEffectCount`, `HasSpellEffect`, `SpellsToExpect()`, `CasterLevel()`, `WorthOfItsSpell()`, `EnergyAttacks()`, each with a facade in `TargetNumbers`. An answer that is a list or takes long to find is a method, not a property: `FrameCheck` asks every property of a kept object.
- **Learned by failure.** A resistance or immunity to energy and spell resistance were remembered since step 14 and are read now. New: a mind-affecting spell that was lost on a foe because nothing touches its mind teaches its caster so (`SubjectMemory.MindImmunitySeen`, written by `OutcomeRecorder.NoteWhyItFailed` where the caster is told that its spell failed, R22), for every spell of that kind. The swarm's immunity and the missing language of step 17b stay lessons for the one spell: step 24 may level the two. An area teaches nothing about minds, as R22 has it. The kinds that have no such mind (undead, constructs, oozes, plants, vermin) show, so nobody tries those.
- **The counterspell.** `ChooseCounterspell` waits for the spells the mage has seen the foe cast from its own slots (`SpellsToExpect`) and for no others: against one that has cast nothing it readies none. Their caster level is the guessed Hit Dice, or what the highest of them asks if that is more; the number of missiles or dice seen is not used.
- **The energy to guard against** is that of a weapon that burns, freezes or sparks (it shows, DMG p.224-225), else the energy the caster was last hurt by. A breath or a burning bite is not counted, not even once it was seen: the fact table wants it known then, but no memory keeps which energy a creature dealt (AI-131). Lore (step 23) is another way to it.
- **The senses of a stranger** are not told: `MissChanceFrom`, `MissChanceIfOutlinedFrom`, `MissChanceWithoutMagicalDarknessFrom` and the touch modifier take a foe to have ordinary eyes, and 50% against it when it is seen to be blinded. An own-side creature's number against a stranger goes the same way (`OwnSideNumbers.Against`), the counter-disarm chance too. That holds even for a foe that the observer saw put under True Seeing or See Invisibility: the rules would answer with its darkvision and its blindsight as well.
- **A globe of invulnerability** around a foe out of sight is asked of the square the caster has for that foe, not of its true one (`AISpellcastingStrategist.GlobeStops`, for the choice of a target, an area and Heighten Spell); without a square there is none.
- **The stores are gone** (item 3), and with them `ResetCombatState`, `ForgetCharacter`, the "plan" term and two statics that nobody called (AI-028).
- **Left at the truth:** `OwnSideNumbers.TouchAttackModifierOf` against a stranger and the maneuver reads (step 20b); the squares of an area and who is in a pool (step 21); the lich's count of enemies in range, which goes by the creatures it sees. `ListedResistance` keeps a gap of today's code, so that no hash moved (AI-130).
- **Legality still tells.** `IsLegalSpellTarget` asks the rule, as step 13b decided, so a Daze is never aimed at a creature with too many Hit Dice, nor a Hold Monster at an immune mind; a player learns the same from a refused click. RAW lets the spell be cast and wasted (PHB p.171): SPL-326, not this batch.
- **The lint** counts 72 number reads (102 before), 77 positions (78) and 9 classes (25).
- **Scenarios.** `rules/fs-ai-fireball-immune-once` with its `-open` control, and `rules/fs-ai-counterspell-after-cast` and `-before-cast`. Pinned to open information, because the choice needs a true number: `rules/fs-counterspell-needs-sight-ai`, `rules/cb-ready-counterspell-ai` and `-ui`, `rules/cast-pair-resist-energy` and the `rules/npc-resist-energy-choice-*` scenarios.
- **Under fair information** (`rules/*` seed 1): the ten failures of step 19's list and no other; step 20b owns them.

### 20b. Maneuvers, breath, gaze and sound (`fs-numbers-maneuvers`)

PURE under open information.

Files: `AI/Valuation/` (`BreathValue`, `ManeuverOdds`, `TurnOptionValue`); `AI/Maneuvers`; the gaze and sonic values.

1. Maneuver odds use the estimate of the target's size, strength and grapple, not its true modifier. The plain grapple modifier (`GetGrappleModifier`) of the creature in the grapple is compared in four choices outside the odds, and `SubjectNumbers` has no member for it yet: `AIProfile` (the Improved Grab hold, and the check it cannot win), `AIService.TryGrappledSpellcastForAI` and `GameManager.AI_ImprovedGrabHoldDamageCheck`. Add one here.
2. Breath, gaze and sonic values use estimated saves and known immunities.

Twins: a grapple modifier, evasion, gaze immunity.

TEST BUDGET: `ManeuverOddsTests`, `ManeuverChooserTests`, `BreathValueTests`, `GazeRulesTests`, `FairTwinTests`; `rules/*breath*`, `rules/dragon-*`, `rules/gaze-*`; the specials soak first, then the full set, hash-equal; the fair third.

**Built 2026-12-26** (`docs/TESTING.md` 3.2). What later steps must know:

- **`SubjectNumbers` grew by** `AbleToAttack`, `GrappleModifier`, `InAGrapple`, `HoldsDisarmableItem`, `WearsSunderableItem`, `EnhancementOf(item)` and `ImmuneToBreathEffect(...)`, each with a facade in `TargetNumbers`. The grapple modifier is the guess of its attack bonus, size and strength, with the -20 of a hold by one limb, which shows (MM p.310); the four comparisons of item 1 ask it. A trip counts the +4 of more than two legs or a dwarf's build (PHB p.158) while no disguise hides the body, and not for one that flies or rides (`SeenLook.StabilityBonus`, taken at the last look).
- **What an immunity to a breath, a gaze or a sound is known by:** the creature's kind (`BreathEffectRules.KindIsImmune`, `AuraEffectRules.KindIsImmune`: the part of the rule that every creature of the type has; no rule reads them), a mind seen to be out of reach, a Death Ward, Freedom of Movement or Silence seen cast, the guessed Hit Dice against a Hit Dice cap, and an earlier use that left it immune for the day, unless a save alone did that and nothing showed it (R22). Only those who saw the creature when it happened know of such a use: `OutcomeRecorder.OnLeftImmune` writes `SubjectMemory.SawLeftImmune`, and the rule keeps its own ledger in `AIService`. A breath teaches nothing about its own effect. An elf's immunity to magic sleep does not show, nor any other trait of one race or one entry: a dragon counts an elf among those its gas may put to sleep, every time. Lore (step 23) is the way to these.
- **A stranger's eyes are ordinary eyes** in what a gaze is worth, against it or by it: `GazeRules.LookingTest(..., asItShows: true)` and the `ordinaryEyes` parameter of `SightRules.SeesWithEyes` and `ObscuredPercent` leave out its darkvision, true seeing and See Invisibility. A rule never passes them. A gazer in sight is reckoned with in the dark, whether or not it can see there.
- **A question ends no hold.** `CharacterController.PeekHoldsWithImprovedGrab` answers without tidying a link whose victim is gone; the grapple modifier uses it. `IsHoldingWithImprovedGrab`, which tidies, is for rules.
- **The gaze stance** (`AIService.TryChooseGazeStanceForAI`) opens one `AiDecision` around the list, the loop and the weighing, and closes it before the action. It asks whether a gazer is invisible only of one it sees.
- **`KnownPlace.InView(observer, subject)`** hands a creature on to `BuildAttackBonus` or another rule function that reads its state, or null while it is out of sight. The flurry, Rapid Shot, two-weapon and Spring Attack choices use it.
- **A foe's reach next round** (`TurnOptionValue.FoeReach`) is measured between the spaces the creature believes in when it does not see one of the two, on foot, with the guessed reach and move; a foe without a square is not counted. A foe seen held or down moves 0 squares (`EstimatedNumbers.MoveSquares`); the rule's own number keeps the speed of a grappled creature that is not pinned.
- **Left at the truth:** the squares a foe in sight threatens (`ThreatSystem.GetThreatenedSquares`, which knows of Improved Unarmed Strike); rule questions (`StartRefusal`, `CanTrip`, `ActiveGazeRefusal` and their kin); that a foe has a gaze, and its save DC, before it was used (step 23); every aim and its count of creatures, a breath's and a sound's too (step 21).
- **The lint** counts 65 number reads (72 before); 77 positions and 9 classes, as before.
- **Scenarios.** `rules/fs-ai-breath-learns-immunity` with its `-open` control. Pinned to open information, because the choice needs a true number: the ten of step 19's list and `rules/improved-grab-hold-ai` (nobody sees that the halfling has Strength 1). `rules/*` seed 1 has no failure under fair information since then.

### 21. Where to aim (`fs-areas`)

PURE under open information.

Files: `AI/Spellcasting/AreaAimSearch.cs`; `AI/Valuation/BreathValue.cs` (`AimFrom`, and the squares it breathes from, which share one `MoveSearch`); `AoESystem` (`BestDirectedAimAt`, `BestCreatureCentredOrigin`); `GameManager.NPCTurns.cs` (`AimBreathWeapon`, the breath core) with its executor and `ActionContext`; `Combat/Special/AuraTriggerRules.cs`; `GameManager.AttackedReactions.cs` (the acid spray); the directed sphere (`GetDirectSpellEffectRamsForAI`, `AIService.PlanDirectEffect`); `AI/Consumables/AiConsumableChooser.cs`; the Alter Self choice.

1. Bursts, cones and lines are scored on believed squares, for harmful and helpful spells alike. Under fair information `BelievedSquareOf` and `BelievedElevationOf` ask `Where`, for allies too; today they know every ally's true square. An area takes a creature by any square of its space (PHB p.175-176), so a believed creature counts with its whole space once the observer has seen its size, else with one square. Faerie Fire's one-square test for an unseen foe stays under open information, so no hash moves.
2. **Choosing an aim and resolving it part ways.** The best aim of a cone, a line, the directed sphere or a burst around its caster (Prayer) counts only creatures its source knows, at their believed squares, a player character's breath included. Who is hit stays the rule and never asks `Where`: `AoESystem.GetTargetsInArea`, `IsCreatureInArea`, `PersistentAreaEffect.IsCharacterInArea`.
3. A breath is fired along the aim that was chosen: the aim travels in the `ActionContext`, and the start gate checks that aim. Today the gate and the core each aim again at the target's true square.
4. In `AreaAimSearch`, `AimSquares`, `HeightCandidates` and `ScorePlacement` read true squares; `WouldAffect`, `AlreadyUnder` and `PoolTaken` read immunities, buffs, hit points and Hit Dice, which come from `Numbers` and `ConditionVisibility`. *(Step 20 moved the immunities, language, energy, kind and globe of `WouldAffect`; the squares, the hit points and Hit Dice of a pool, the sleep immunity, `AlreadyUnder`, `PoolTaken` and the board key are left.)*
5. The cached board key uses what the observer knows.

Twins: an unseen creature inside a burst. New scenario, pinned to fair: `rules/fs-ai-burst-at-believed-square`.

TEST BUDGET: `AreaAimSearchTests`, `AreaOriginTests`, `Area3DTests`, `BreathValueTests`, `BreathModeTests`, `AiConsumableChooserTests`, `AlterSelfRulesTests`, `FairTwinTests`; `rules/ai-area-*`, `rules/area-*`, `rules/*breath*`, `rules/bombardier-*`, `rules/sphere-directed-*`, `rules/*potion*`, `rules/faerie-fire-*`; the caster and specials soaks, then the full set, hash-equal; the fair third.

**Built 2026-12-26** (`docs/TESTING.md` 3.2). What later steps must know:

- **`KnownSpaces(observer)`** (`AI/Knowledge/KnownPlace.cs`) answers for one choice that tries many areas: `TryGet` (the space the observer has a creature in), `SquaresOf`, `InArea`, `CreaturesIn`. Make one for the choice and drop it with it; it looks each creature up once. A seen creature is tested by the rule itself (`AoESystem.IsCreatureInArea`); one out of sight fills the space it was last known in, its size counted once it was seen; one without a square is in no area. Under open information it is the truth.
- **What a creature noticed is a rule, where it believes a creature to be is a choice.** `TargetNumbers.BelievedSquareOf`, `BelievedElevationOf` and `BelievedSpaceOf` ask `KnowledgeService.Where` now, allies included, and may only be read by a choice or the screen. The attack rules (`Combat/Core/AttackAim.cs`, the player's click at a square) ask `SquareAttackRules.NoticedSquareOf`, `NoticedElevationOf` and `NoticedSpaceOf`, which are the same under every setting.
- **An aim is chosen by knowledge and resolved by the truth.** `AoESystem.GetDirectedAimsAt3D`, `BestDirectedAimAt` and `BestCreatureCentredOrigin` count the creatures their source knows of, a player character's breath and Prayer included. `GetTargetsInArea`, `IsCreatureInArea` and `PersistentAreaEffect.IsCharacterInArea` stay the rule.
- **A breath is fired along the plan's aim:** `BreathPlan.Aim` travels as `ActionContext.Aim`; the start gate asks `GameManager.BreathAimRefusal` (does this aim start here, is it this mode's shape and length, for a stream is the space it was aimed at, `AreaAim.StreamSpace`, in range and in line of effect), which says nothing about who is there. Without an aim the entry aims by itself (`AimBreathWeapon`). A stream strikes its target while that is in the stream's squares, else whoever is there, else nobody.
- **A sonic attack's cone** (the cloaker's nausea moan) does the same: `AuraTriggerRules.ConeAim` chooses it, `ActionContext.Aim` carries it, and the gate checks it with `AoESystem.DirectedAimRefusal`, the geometry it shares with the breath. Without an aim either entry aims by itself, so whether it is refused then follows the information setting: a chooser always hands its aim on.
- **The acid spray and the directed sphere** go to believed squares too. A spray at a square where nobody is any more is spent; a sphere goes for the remembered square of a foe out of sight and burns whoever is there. That ram is the same whether the foe stayed or left (`GameManager.TryGetFlamingSphereWayAtUnseen`): the square beside it, and the roll into it, must both be within the sphere's move. Unseen creatures elsewhere on its way still bend it (AI-128).
- **`AreaAimSearch`** keeps one `Subjects` for a search, so that each creature's immunities are asked once. The board key is the board as the caster knows it: a change it cannot know of changes neither the key nor the aim.
- **`SubjectNumbers` grew by** `ImmuneToSleep` and `KeepsSpellEffect(spellId)`. That an elf cannot be put to sleep does not show (step 20b's reading), so a wizard counts an elf among those its Sleep may take.
- **Nothing was left to change** in `AI/Consumables/AiConsumableChooser.cs` and the Alter Self choice: steps 18 to 20 had moved them.
- **Left as it is:** the routine for a foe out of sight tries rays only, so a caster that sees no foe at all throws no area spell at a remembered square, under either setting (AI-132, filed; it would move open fights). Faerie Fire tries no height (AI-105).
- **The lint** counts 63 number reads (65 before), 56 positions (77) and 9 classes.
- **Scenarios.** `rules/fs-ai-burst-at-believed-square` with its `-open` control. No scenario had to be pinned.

### 22. What the player can pick (`fs-view-targets`)

IDs: narrows CMB-094 and CMB-347 (the Ready panel's list). NEUTRAL.

Files: `GameManager.CombatActions.cs`; `GameManager.SpellCasting.cs` (`GetSpellTargetsInCell`, which serves the highlight, the click and the list for a shared square; `AreaPreviewHighlight`); `GameManager.ReadyPanel.cs` and `GameManager.TurnStart.cs` (the creatures listed for Ready and Delay); the path and opportunity-attack previews.

1. Highlights, target lists and previews show what the acting character knows. An unseen creature in a shared square is neither listed nor coloured, but an area still affects it. The Ready and Delay lists follow the initiative strip: "Unseen creature", or no entry for one it does not know of. The filter is in the lists, not in `DelayRules` or `ReadyRules`.
2. The opportunity-attack warning names only threats it knows. An unknown threat still strikes.

TEST BUDGET: `PartyViewTests`, `SpellTargetingServiceTests`, `ActionPanelParityTests`; `rules/*-ui`, `smoke/*`; the full set and `group=pair`, hash-equal; the fair third.

**Built 2026-12-26** (`docs/TESTING.md` 3.2 and 3.4, `docs/systems/RULES_COVERAGE.md` 4.1). What later steps must know:

- **`PartyView.CanPick(chooser, c)`** decides whether a list, a highlight or a warning may hold a creature: the party's own, one the chooser sees itself, a body on the map. `Picks` filters a list, `NameOf` names a creature in a list or a prompt, `Told` puts that name into a finished text. Under open information all four pass everything through. New menus of the player ask them.
- **Seen, not merely noticed.** A creature that was only heard or is remembered is offered as a square (steps 8b and 9), never by itself: the lists and the warning follow the true legality, so an entry that comes and goes would tell whether it is still there.
- **The filter is in the lists.** The warning filters a copy (`ShowAoOActionConfirmation`); with no threat in view nobody is asked. A route is chosen, and drawn, by the threats in view (`KnownAttackersOf`, as an AI mover's), and priced again for everybody before it is walked (`PriceForEverybody`).
- **An area's preview** reads `KnownOccupantsFor(caster)`: the party where the map draws it, a seen stranger where it is, an unseen one where the caster has it.
- **Ready and Delay** list what the strip lists (`StripName`), an unseen creature without its count. One that died unseen stays, so `DelayRules.TargetRefusal` and `ReadyRules.TemplateRefusal` no longer refuse a dead creature, under every setting (a rule, not a filter: the refusal itself told of the death; delegated RAW reading, PHB p.160). The lists of open information still leave the dead out.
- **Routes of the player** come from `FindUiMovePath` (a move, a tumble, a withdrawal; the harness's catalog move too) and, for Spring Attack and Shot on the Run, from `UiMoveAttackMoveRequest` (`Attackers`). The threatened squares of the preview are kept until a move opens (`ShowMovementRange`, `CollectGrappleMoveDestinations`), since whom the character sees can change without a move.
- **The Cleave list** (`CleaveTargetLabel`) tells how a stranger looks in place of its hit points (Q4), and gives a foe that is only pinpointed as a square.
- **A click for a charge** in a shared square means a creature that may be charged, whoever came there first (`ChargeTargetAt`), under every setting.
- **For step 22d, log lines that still name an unseen creature:** casting while threatened, with the number of threats (`ResolveSpellcastProvocation`); the lines after a pick from the lists that no longer name it, "delays to act after" (`ActionCore_Delay`) and "readies an action" (`ActionCore_Ready`, `ReadiedAction.Describe`), and the readied action's "can trigger"; the start and the lapse of a full-round action (`StartedFullRoundAction.Describe`); "Waiting for ...'s decision" of a trip back and an overrun. The dialogs and buttons beside them do not. The lines stay as they are here, because the name must be tagged at its source and hidden after the harness's hook, or `info=pair` would differ.
- **Left as it is:** highlights that follow who stands where (moves, summons, Flaming Sphere, overrun; AI-128); the player's breath takes no square (CMB-450, filed); the mark on a remembered square goes out when the foe dies unseen (UI-075, filed).
- **Harness.** `Step.Ready` and `Step.Delay` of a Ui actor pick by the label the list shows; of several unseen creatures they take the first. `rules/fs-counterspell-needs-sight-ui` is pinned to open information.

### 22b. Numbers in the log: attacks and damage (`fs-log-numbers`)

IDs: narrows UI-054. NEUTRAL. Builds Q4's answer.

Files: new `UI/Combat/PartyLog.cs`; `CombatUI.cs`; `CombatResult.cs`; `GameManager.Damage.cs`, `GameManager.CombatActions.cs`.

1. List every line that prints an AC, a save bonus, spell resistance, a resistance or hit points (F19), and say for each: hidden, shown or never reached. The list goes into the commit and is the work list of step 22c. It includes the detect spells' report, which gives names and Hit Dice (`AlignmentDetectionEffectData.GetDetectionSummary`), its copy in the status icon's tooltip, and the squares it marks (`RefreshDetectionHighlights`).
2. `PartyLog.Filter`, after the harness hook. Both settings remove the link tags before the line is drawn, and keep every other tag.
3. Tag the attack and damage lines at the place that formats them: every line formatted in `CombatResult` or `GameManager.Damage.cs`, spell damage and its resistance notes included. Most pass through a few helpers.

TEST BUDGET: `PartyLogTests` (new: under open information the drawn line equals today's string, colours included), `CombatPresentationTests`, `CombatLogHelperTests`, and the suites that read such text (`CriticalDamageRulesTests`, `MirrorImageRulesTests`, `UnarmedDamageModeTests`, `WeaponDamageModifierTests`, `GrappleDamageRulesTests`); the full set and `group=pair`, hash-equal; the fair third.

**Built 2026-12-26** (`docs/TESTING.md` 3.2, `docs/systems/RULES_COVERAGE.md` 4.1). **The list of item 1 stands in [systems/UI.md](../systems/UI.md) "Numbers in the combat log"**, with what each kind of number is worth, what is done, step 22c's rows, what stays and what is never reached. What later steps must know:

- **`PartyLog`** (`UI/Combat/PartyLog.cs`). A line is written with `Ac(owner, text)`, `Hp(owner, text)`, `HpChange(owner, name, before, after)`, `Prevented(owner, summary, final)`, `Mitigation(owner, summary, raw, final)` or `Hide(owner, kind, text)`; step 22c adds kinds to `Kind` (and their code to `KindCodes`), step 22d one for names. The tag is `<link="n:17:ac">`, 17 being the owner's `EncounterEntityId`. Wrap a phrase with its joining word ("` vs AC 15`"), so that the rest reads well without it, and keep a tag inside one line.
- **Whose number it is** decides `PartyView.IsOwn`, when the line is written, so a line that is played back later shows what was known then. A tag without an owner, or of a creature that has left its slot, is hidden: a line that cannot say whose number it prints must not leak it.
- **An emptied line goes.** A line that held only hidden parts, or a label before them ("Special:"), is taken out with its line break; colour, bold, italic and size tags always stay.
- **Never let the text depend on the setting.** The harness reads the line with its tags and strips them (`ScenarioTrace`), so the hash is the same under both settings, and `info=pair` proves it.
- **`PartyLog.Plain`** strips the tags for a test or a Console line that needs the text: every `Debug.Log` of a log text goes through it.
- **`DamageResolutionResult.Target`** (set by `GameManager.ApplyDamagePacket`) and **`SpellResult.Target`** (set by `SpellCaster.Cast`) say who was hurt. `GetMitigationSummary` itself has no tag: `DescribeMitigation`, `CombatResult` and `SpellResult` add it.
- **`GameManager.CombatActions.cs`** prints no such number itself; only the Console copies of its attacks of opportunity go through `Plain`.
- **Known limit:** the dice and the damage that got through both show (Q4), so their difference can be worked out.

### 22c. Numbers in the log: everything else (`fs-log-rest`)

IDs: narrows UI-054. NEUTRAL.

Files: `SpellResult.cs` and every other file on the list of step 22b ([systems/UI.md](../systems/UI.md) "Numbers in the combat log", the rows marked 22c).

1. Tag the remaining lines: spells (their damage aside, step 22b), saves, resistances outside a damage line, maneuvers, areas, special abilities.
2. The detect spells' report gets tags for its names and Hit Dice, and the tooltip runs through `PartyLog.Filter` as well. The rule that an aura out of the caster's line of sight gives only a direction (PHB p.218) stays with SPL-393; play does not reach that report before SPL-174 is fixed.
3. Tick off the list. A line that stays untagged says why.

TEST BUDGET: `PartyLogTests`, `AreaDamageOneRollTests`, `CastCoreStageOrderTests`; the full set and `group=pair`, hash-equal; the fair third.

**Built 2026-12-26** (`docs/TESTING.md` 3.2, `docs/systems/RULES_COVERAGE.md` 4.1, readings 7 to 13 of the row of step 22b). Every row of the list is ticked off in [systems/UI.md](../systems/UI.md); the lines that stay say why there. What later steps must know:

- **New helpers of `PartyLog`:** `Save(owner, dieAndBonus, total, naturalSuffix)` (brings its leading space; hides the total too beside a natural 1 or 20; an overload with its own lead and total text for a line worded another way), `Bonus` (a check's die and bonus), `Defense`, `Hd`, `Unaffected(owner, why)` (drawn as "unaffected") and `Name(owner, text)`. **`Kind.Name` exists already**, for the detect spells' report, where a stranger's name is always hidden; step 22d, which shows the name of a creature in view, needs a rule of its own for it.
- **Whose number:** `SaveRoll.Owner`, `SaveResult.Owner` (of `SpellSaveResolver` and of `SavingThrowResolver`), `SRResult.Target`, `GrappleCheckResult.Creature`, `BullRushCheckResult.Creature`. A save rolled on bare `CharacterStats` finds its creature through `CharacterStats.OwnerCharacter`; without one the number is hidden for everybody.
- **A new save or check line** uses these helpers (recipe "Add a combat-log message"). A line with only the total needs a tag only if it also prints `NaturalSuffix`.
- **The tooltip of a condition icon** goes through `PartyLog.Filter` when it is drawn (`StatusEffectIndicator.UpdateTooltip`).
- **A message that told only hidden numbers leaves no row** (`PartyLog.TookAll`, asked by `CombatUI.ShowCombatLog`): step 22d's hidden lines can use the same way out.
- **The harness takes `PartyLog`'s tags off by name first** (`ScenarioTrace.OnLog`, `PartyLog.Plain`), then every other tag as before: a "<" in a line's text ("16 < 350 HP") would otherwise take the text up to the next tag with it and move the hash. A scenario that listens to `ScenarioHooks.CombatLog` itself reads `PartyLog.Plain(text)`.
- **The special columns** (`SpecialTrace.Mark`) get the plain text: a `roll` string that goes into both the log and a mark is stripped for the mark.

### 22d. Names in the log (`fs-log-names`)

IDs: narrows UI-072. NEUTRAL.

1. The main lines (awareness at the start, attacks, spells, damage, conditions, movement) tag the names they print. Unseen ones become "something". The line that puts a stopped mover back in a legal space also prints its square, which is hidden with the name.
2. For untagged lines the filter replaces a name only when no creature the party sees has it, longest name first.
3. Under fair information the hearing checks at the battle start, and step 6's checks in the fight, print only what a party member notices: its own successful check with its total, as Q4 shows roll totals. An enemy's check, a failed check and the DC (the foe's Move Silently result) are not printed, because they would betray a creature that nobody noticed (DMG p.18 leaves secret rolls to the DM, so record the choice in RULES_COVERAGE 4.1). UI-072's proposed fix hides the member's own die too; Q4 decides otherwise. The full lines stay in `Debug.Log`.
4. Count what is left: run the fair third with a check that reports each drawn line that names an unseen creature. File what remains.

TEST BUDGET: `PartyLogTests` (every in-scope name, names inside names, two creatures with one name), `CombatPresentationTests`; the full set and `group=pair`, hash-equal; the fair third.

**Built 2026-12-26** (`docs/TESTING.md` 3.2, `docs/systems/RULES_COVERAGE.md` 4.1; which line does what: [systems/UI.md](../systems/UI.md) "Names in the combat log"). Not verified by hand in Play mode. What later steps must know:

- **A log line writes a creature's name with `PartyLog.Who(c)`** (`Who(c, text)` when the line has its own words for it) and its square with `Place(c, " at (3,4)")`, joining word included. About 1,700 places do. A name that is stored, compared or shown in a dialog stays plain. `Naming(c, phrase)` does it for a phrase written elsewhere, as `ReadiedAction.Describe`.
- **A name shows if the map draws the creature when the line is written or when it is shown;** one is enough, so a creature that vanishes, or that a spell just hid, keeps its name in that line. A line that is written after the effect takes the name before it (Invisibility, Greater Invisibility, Invisibility Sphere, the ring, the end of a summon).
- **What a check told** goes through `Found` (who was found: always named), `Someone` (heard, smelled or felt: a stranger has no name, in view or not), `Noticed(observer, line)` (the whole line, for the party's own side only) and `Secret` (what the check was rolled against, or a failure). `NoticeRules.Show` takes the observer. A silent call among foes is one of these lines; a shout stays.
- **Lines whose number or whole sense comes from unseen creatures:** `Count(creatures)` writes how many of them are in view, never a gap (a missing number would betray the others), in every "Targets: N" header too; `Because` leaves a line out when nobody it is about is in view, and is asked once, when the line is written, so it also fits a place that somebody left unseen (Dimension Door's origin). `List` and `AboutList` write the surprise round's lists as the initiative strip has them (`GameManager.SurpriseRoundLine`).
- **After the review (2026-12-26)** heights go with the square, what a searching foe found is not told, and the names still untagged in condition, turn-start, grapple, ward, fall, aid, shield, bardic, lay on hands and confusion lines are tagged.
- **Untagged names** are left to `PartyLog.WithoutUnseenNames`: whole words, the longest first, and only when nobody in view bears the name.
- **Item 4** is `PartyLog.NamesLeft`, asked for each line of a fair job by `ScenarioTrace.NoteNamesLeft`: `namesLeft` in summary.json and `names-left.tsv`, a report and never a verdict. It found one kind of line, "X's turn begins" where two creatures share a name (15 jobs of `rules/*`), tagged since. The generated enemies are numbered ("Orc Warrior #2"), so in the soaks only two summons of one kind can share a name.
- **A refusal, a note or any text that is kept, compared or put in a dialog is written plain** and tagged where it is logged (`Naming`): a tag inside a step's note moves the hash, and the fight's numbering of its creatures is in the tag.
- **The battle start's full lines** go to `Debug.Log` too (`DecideBattleStartAwareness`); only their count did before.

Deviations: (1) the lines of a check in the fight tell no total, in either setting. The open text never had it (step 6, DR11's reading 13), and adding it would move hashes, which a NEUTRAL step may not. The battle start's lines show it. (2) A sound at the battle start stays "something" although the creature is in view a moment later: the line tells what the ear told. (3) An unseen creature's act is still a line ("Something moves back"), so the player learns that something acted: UI-076.

### 23. Knowing what you face (`fs-lore`), first to be cut

**Parked on 2026-12-26 by the owner's word, as are steps 24 and 25.**

IDs: closes CHR-257; narrows SPL-507 (spells as they are cast, and after one's own save). Behaviour, *narrow*.

Files: new `Combat/Core/CreatureLoreRules.cs`; CB 16's Spellcraft check; `CreatureMemory.cs`.

1. On first clear sight of a kind of creature, a creature with ranks in the Knowledge field for its type (R21 has the map) rolls once, player character or not (R21, DR17). The result is stored for that observer and that kind, and never rolled again in the fight. What it learns goes into its memory (`CreatureMemory`, step 14) and, for the party, the tooltip.
   - **Open point.** The book allows no second try at all (PHB p.78), but nothing carries over to the next fight (Q2, DC12), so a party member rolls again there. Keeping the results of party members between fights would need the owner's word and a store of its own; until then the step records the difference in RULES_COVERAGE 4.1 and leaves it to batch 19.
2. Spellcraft names a spell as it is cast, if the words or gestures are heard or seen; or after one's own save against a spell aimed at oneself. It is the same roll as CB 16's, never a second one.
3. Both settings roll (DC3). The harness option `lore=off|rule` keeps older scenarios still; smoke and the soaks use `rule`.

New scenarios: `rules/fs-lore-troll-ui`, `-ai`; `rules/fs-spellcraft-names`.

TEST BUDGET: `CreatureLoreTests` (new), `NpcSkillFallbackTests`, `CounterspellRulesTests`; `rules/cb-read*`, `smoke/*`; the full set: with `lore=off` equal, with `lore=rule` moved at one named line.

### 24. Fair fights, measured and tuned (`fs-fair`)

**Parked (2026-12-26).** The closing run after step 22d played item 1 as information, with no limit applied: every seed of smoke and the three soaks, fair beside open, in `docs/TESTING.md` 3.2. One figure is past the limits of item 2: the party won 28 of the 48 fights of the specials soak, against 22 under open information (58% against 46%). The caster soak has one stalemate more, a healer's standoff (AI-063).

IDs: closes AI-051, UI-054, CMB-094 and CMB-347, if the limits hold and the default changes. NEUTRAL under open information. Builds Q5's answer.

1. Smoke and the three soaks, all seeds, fair against open.
2. **Limits:** no failure and no action at an unknown creature; at most 2 more stalemates per soak; average rounds within 20%; party wins within 10 percentage points; decision time within budget. The numbers are a first guess. If a limit fails after tuning, the step reports and asks; it does not change the default.
3. Tune only `EstimateTable` and the search.
4. If the limits hold: fair becomes the game's default and "preview" goes. The harness and the static runner keep pinning `open`; smoke and the soaks get a fair run of their own from here on.

TEST BUDGET: static edit and Play passes; `rules/*` 1-5, open; `smoke/*` and the three soaks in both settings; the pair run.

### 25. Final full regression (`fs-final`)

**Parked (2026-12-26).** The closing run of 2026-12-26 played most of this step's runs after step 22d (`docs/TESTING.md` 3.2, with the probe's remaining reads by file). It does not replace the step: no reason stands beside each read, and the ledger's last issues are open.

Kind: regression, on a clean tree.

- Static edit and Play passes; `rules/*` 1-5; `smoke/*`; the three soaks, in both settings. Open must equal step 23, or step 22d if step 23 was cut.
- `group=pair` over `smoke/*` and the flier scenarios, in fair.
- The probe's remaining reads, listed with a reason for each. The AI-080 counts; no new kind.
- Decision time in both settings.
- Issues closed or narrowed by the ledger; CLAUDE.md "Current state"; the documents below.

Batch 17 closes with 0 Fail, OK static verdicts and every moved seed classified. Otherwise a follow-up fixes what the run filed and reruns the same set.

## Behaviour changes

| Step | Who changes | baseline soak | caster soak | specials soak |
|---|---|---|---|---|
| 1, 2 | nobody | equal | equal | equal |
| 3 | incorporeal, displaced and blinking creatures; the blinded, scroll readers included; casters aiming at allies they cannot see; gazers and those who meet a gaze; the invisible, and those near an Invisibility Purge | moves (shadow, wraith rows) | moves | moves (allip, gazers) |
| 3b | rogues and rangers; targets of unseen attackers; Blind-Fight holders; those who disarm or sunder a concealed foe | moves | moves | moves |
| 4 | creatures near fog, sleet, darkness, any wall or a Resilient Sphere; those who meet a gaze in fog or magical darkness | equal expected | moves where a loadout has one | moves (darkness users) |
| 4b | creatures that move, step, shoot or fall in fog; the blinded; creatures too slow for one square | equal expected | moves where a loadout has fog | small moves |
| 5, 5b | nobody in bright light | equal | equal | equal |
| 6 | anyone facing an unseen foe | moves | moves (Invisibility) | moves (imp) |
| 6b | the four hidden monsters and their foes; what swarms, charmed, confused and frightened creatures choose | moves | small moves | moves (shadow mastiffs) |
| 7 | scent, blindsight, blindsense and tremorsense bearers; the erinyes; orcs and kobolds in Daylight | small moves | small moves | moves |
| 7b | allies of a creature that knows an unseen square | small moves | small moves | moves |
| 8 | attackers of unseen foes; readied actions and whirlwind attacks near an unseen creature | moves | moves | moves |
| 8b | the player's clicks | equal expected | equal expected | equal expected |
| 9 | creatures with an unseen foe near and nothing better to do | small moves | small moves | small moves |
| 10 | fights that start with cover, concealment, a cube, a gray ooze, a gargoyle, a cloaker, a darkmantle, or a creature whose scent or tremorsense reaches a foe (its whole side is aware, so surprise rounds come and go both ways) | moves | moves | moves |
| 13-22d | nobody under open information; every AI creature and the player's screen under fair | equal | equal | equal |
| 23 | creatures with Knowledge or Spellcraft (`lore=rule`) | moves | moves | moves |
| 24 | the game's default setting | open equal | open equal | open equal |

What a player will notice after stage 1: rogues cannot sneak attack through darkness; shadows and wraiths can be targeted by spells; fog hides things, slows you and allows no 5-foot step; a gaze cannot be dodged by blinking at the right moment; an invisible foe is a sound, then a square, then a guess; shadow mastiffs and hellcats are much nastier. After step 24: enemy numbers are gone from the screen, and enemies chase the place where they last saw you.

### Issue ledger

- **Closed** (each at the step in brackets):
  - CRE-338, CRE-480, CRE-208 (1, done);
  - CMB-078, CMB-258, CMB-337, CMB-428, CRE-469, CRE-470, ITM-512, SPL-185, SPL-379, SPL-431, SPL-523, CRE-471, SPL-418, SPL-428, SPL-429, SPL-430 (3, done);
  - CHR-210, CHR-212, CMB-059, CMB-167, CMB-302, CMB-311, CMB-349, CMB-350, CMB-372, CMB-382, CRE-300 (3b, done; CMB-048 with them);
  - CMB-281, CMB-374, CRE-468, GRID-009, GRID-055, GRID-056, SPL-065 (4, done); CHR-249, CMB-411, SPL-208, SPL-469, SPL-470 (4b, done); CRE-481 (5b, done; SPL-212 with it);
  - CMB-182, CMB-228, CMB-341, CMB-427, CMB-430 (6, done; CMB-430 ahead of step 8); AI-049, AI-050, CRE-297, CRE-390, CRE-397 (6b, done); CRE-357, SPL-485 (7, done); CRE-452 (7b, done);
  - CMB-365, SPL-171 (8, done); CMB-376, CMB-429 (8b, done); CMB-183, CMB-303, CMB-447, SPL-329 (9, done);
  - AI-092 (13b, done); AI-011 (20, done; AI-028 with it); CHR-257 (23, if it is not cut); AI-051, CMB-094, CMB-347, UI-054 (24).
- **Narrowed (the part that stays open):**

  | Issue | What stays open |
  |---|---|
  | CHR-019 (1, 5 and 7, done) | the racial traits that are not senses |
  | CHR-021 (3b, 4b and 5, done) | every feat but Blind-Fight |
  | CHR-183 (4b and 5, done) | obstacles, lifting |
  | CHR-256 (10, done) | hiding, sniping and the Bluff diversion during a fight |
  | CMB-028 (10, done) | the encounter distance by terrain, and walking into an unnoticed cube or ooze |
  | CMB-282 (3b, done) | the two full-round actions against total concealment |
  | CMB-342 (5 and 5b, done) | dark random fights, and how long a light burns |
  | CRE-012 (7, done) | every ability in it but light sensitivity |
  | CRE-212 (6b, done) | the mastiff's Dexterity, natural armor and Track |
  | CRE-292 (1 and 7, done) | faster recovery of ability damage with full rest, giving orders under a charm or a compulsion, and the grimlock that loses smell or hearing |
  | CRE-308 (1, 7 and 9, done) | wind, tracking, masked odors, webs |
  | GRID-039 (4b and 5, done) | the 5-foot step of a creature held to half speed |
  | ITM-022 (7, done) | every property in it but the robe of eyes' sight |
  | ITM-331 (4b, done) | Freedom of Movement everywhere but in a spell's fog and Sleet Storm |
  | ITM-492 (5b, done) | every item in it but the light sources |
  | SPL-044 (5b, done) | every spell in it but Light and Darkvision |
  | SPL-058 (3, done) | every spell in it but Greater Invisibility |
  | SPL-131 (5b and 7, done) | every spell in it but Continual Flame, Dancing Lights and True Seeing; True Seeing against illusions and polymorph |
  | SPL-192 (3, done) | the exact squares of moving areas |
  | SPL-206 (4b, done) | Sleet Storm's Balance check and fall; all of Ice Storm |
  | SPL-241 (6, done) | Lullaby's burst and its dismissal |
  | SPL-312 (3, done) | True Strike on touch, ray, disarm and sunder rolls |
  | SPL-361 (5b, done) | covering a light or darkness object, countering a spell through its object, zones that do not move with their object |
  | SPL-507 (23, if it is not cut) | naming a spell already in effect, unidentified potions |
  | UI-072 (6, done; 22d) | the battle start's hearing lines under open information |

- **Left on purpose:** SPL-166 (Silence as an area), CHR-067 (batch 19), AI-105 (Faerie Fire's height aim, which changes open play), AI-122 (a second move after a search that found nobody), SPL-174 and SPL-393 (the detect spells), SPL-570 and SPL-571 (what the log tells after a save, R22: Q4 shows roll totals, so step 22c hides only the save bonus; step 23 gives SPL-571 the check it needs), CRE-174 (the chain devil's tag), CRE-086 (the displacer beast), CRE-453 (the bombardier beetle's exact-id test), CRE-485 (warriors and a commoner without skill ranks), CHR-190 (the skills that are neither hiding nor lore) and CRE-296, which has no sight part left. "Deferred" names the rest.
- **To file** (each at the step that meets it): the items under "Deferred" without an ID; any MM sense fault step 1 finds; name leaks left by step 22d.

Every listed ID has an entry at d1b711af. No new ID is reserved: a new issue takes the next free ID of its prefix on the day it is filed.

### Documents to change

Each at the step that makes the old sentence wrong, the rest at step 25.

- `docs/designs/action_catalog_batch13.md`, `personalities_batch14.md`, `mm_specials_batch16.md`, `npc_spellcasting_batch15.md`: their batch 17 outlines get a pointer to this plan. "Batch 17 swaps the provider" becomes "adds a second provider, chosen by a setting". "Rules mode" is now called fair information.
- `docs/designs/enemy_ai_knowledge_and_personalities.md`: Increment 2 is this plan; Phase 4 (monster knowledge rolls, intel between fights) stays in batch 19.
- `docs/systems/AI.md`: the attack guard, `TargetNumbers`, the provider, the tiers, and section 8.8 "Perception and wards".
- `docs/systems/RULES_COVERAGE.md`: 3.2's three sense and light rows. In 4.1, the rows on withdraw, the Listen check that shares a die, fascination, Inspire Competence's skill list, Sound Burst's known Silence, Cleave, Hide from Undead, the attack guard, the maneuver odds, line of effect between two creatures (step 4), the exemption for zones that hinder movement (step 4b), darkness concealment, gazes, awareness at the battle start (step 10), the surprise round's 5-foot step (step 4b), the run's sight list (steps 4 and 5), gaze stances (step 3), and sight auras.
- `docs/ARCHITECTURE.md`, `docs/architecture/ai-encounters-ui.md`, `docs/systems/PC_NPC_PARITY.md`, `docs/systems/tactics/README.md`.
- Code comments that say "until batch 17": `AISpellcastingStrategist`, `AiAttackGuard`, `CognitionTier`, `KnowledgeLegacyAttribute`, `KnowledgeService`, `ManeuverOdds`, `TargetNumbers`, `AIService`, and one assertion text in `KnowledgeFactsTests`.

## Size

37 steps: 34 build steps that are not first to be cut (steps 9, 10 and parts of 7 can still go, see the cut line), step 23, which is, and two full regressions. The numbers run from 1 to 25 without 11, plus thirteen "b", "c" and "d" parts. Stage 1 has 16 of the firm steps, stage 2 has 18.

The largest are step 3 (17 calls, more than 20 files, gazes and invisibility), step 4 (the line test and the zones), step 6 (noticing), step 13b (143 calls), step 17 (about 105 decisions), step 21 (every aim) and steps 22b and 22c (together about 340 lines in more than 90 files). Split one further if its agent finds it too long. In step 3, item 6 is the part that splits off cleanly.

**Estimate: 35 to 50 hours.** This is worked out from other queues, not measured on this batch. The step after 3b should correct it from what the first five steps used.

- **What was measured:** the queues of batches 12 to 15 and the rules fixes of 2026-12-23 used 1.05 to 1.2 million agent tokens and 0.9 to 1.1 hours a step. Batch 13 took 21.1 million tokens and 17.9 hours for 20 steps. The twelve rules-fix groups took about 1.2 million tokens and 35 to 45 minutes each, without the soaks.
- **What follows:** 37 such steps are 39 to 44 million tokens and 33 to 41 hours. The estimate is higher because many steps here are larger, ten also play the fair third, and a regression can need a follow-up.
- **Unity is the bottleneck.** There is one editor, so the steps run one at a time. The full set takes about 27 to 30 minutes, and 34 of the 37 steps run it; steps 12, 24 and 25 run the same scenarios and more. That is at least 17 hours of tests.

If time is short, a cheaper test scheme exists. It saves time, hardly any tokens: let PURE and narrow steps run `rules/*`, `smoke/*` and soak seeds 1-10, and run all three soaks at steps 3b, 6b, 10, 15b, 17b and 21 besides 12, 24 and 25. The soaks are only 7 to 12 of those minutes, so it saves about 3 hours in all. The price is that a moved seed may have several causes.

## Risks

- **Fairness rests on discipline (DC1).** New AI code can read the truth and still compile. Mitigation: the nets, which must exist before step 17.
- **Steps 6 and 6b can stall fights.** They change what every side remembers and hide four monsters. Mitigation: the ways to find them land first; stalemates are compared at both steps.
- **The hidden monsters may be too strong.** A hellcat or a pair of shadow mastiffs keeps a 50% miss chance through a whole lit fight. That is the rule. Mitigation: report wins and rounds for those rows at step 6b; the owner can still take a row out of the tables.
- **Fair enemies may play worse, or search forever.** The first evidence comes at step 17b. Mitigation: the fair third from then on; `info=sight` separates position faults from number faults; step 24's limits; open information stays.
- **A cached answer can go stale** if a decision changes state while it runs. Step 15 checked the scopes with the frame check (28,722 decisions, 70,292 answers compared, 0 stale), and `GameManager.RunAIAction` drops the kept answers before each action. What is left: the check sees only what is asked through `KnowledgeService`. Mitigation: steps 17 to 21, which move more reads over to it, rerun `probe=on`.
- **The log leaks by default.** Only marked lines hide numbers. Mitigation: the list in step 22b, the count in step 22d, and an issue for any leak found later.
- **Two settings cost test time.** Mitigation: a third of the seeds under fair in steps 17b-22d, all seeds at 24 and 25.
- **Decision time.** Sight lines for every candidate square could undo what d1b711af saved (the random soak's p95 fell from 25.7 ms to 4.7), and the caster soak is the slowest. Mitigation: one search and one sight answer for each decision, the limits of the decision time budget, the clear-field shortcut, and the timer at every step.
- **Step 4 corrects line of effect for everything that uses it.** Attacks, threat, spells and gazes near walls change together. Mitigation: it can move a fight only while a wall or sphere stands, and every moved seed must name it.
- **Step 3 is long.** Mitigation: items 1 to 5 are green before item 6 starts, and item 6 can be split off.
- **The battle start rests on combat basics' shared rule and its delegated details** (RULES_COVERAGE 4.1, 2026-12-21), which the owner may still overrule. Mitigation: step 10 is the only step that changes that rule, and it records DR30, DR34 and DR35 at the step.
- **Reflection and pinned tests** (TST-006). Mitigation: grep the tests first; step 22b keeps the hook's first statement.
- **Concurrent issue edits.** Mitigation: file at the next free ID of the day.

### Not verified

- **Who read this plan.** Four rounds of readers checked it between 2026-12-18 and 2026-12-21, against the books and the code, and their High and Medium findings were worked in. On 2026-12-23 four agents corrected the parts against the books and b9926266, and a fifth merged them. Readers then checked the merged text, and their findings were worked in on the same day; **those last corrections had no reader.** New since 2026-12-21, or changed: R1, R2, R6, R17, R18, DR10, DR12, DR13, DR22, DR28, DR29, DR33, DR35-DR42, and the item lists of steps 1, 3, 3b, 4, 4b, 5b, 7, 8, 10 and 21.
- **Which commit the claims were read at.** Names, issue ids, scenario filters and counts: d1b711af. The launch check's own corrections had one reader, whose findings were worked in on the same day; those last repairs (DC12, steps 4b, 5, 22d and 23) had none. The parts it changed: R1, R9, R19, R21, DR7, "Deferred", the launch figures and budgets, the ledger, and steps 3, 4, 4b, 5, 5b, 6, 7, 9, 10, 15, 18, 21, 22d and 23. The members of CB 22d and its follow-up: a786226c. The other code claims: f4ab1af5 or ee55bdb1.
- **The diagram of PHB p.139** could not be read. R2 rests on the text of PHB p.176 and p.310. The nine-point line test of step 4 was checked by a script on random wall layouts, not in the game.
- **The rules run's decision time** at the launch was taken on a shared machine; the three soaks' on a quiet one.
- Nothing of this plan was compiled, run or timed. "Hash-equal" claims are reasoning: same choices, same dice, same lines.
- The parts of F3, and F7, come from scripts and were counted once, before the rules fixes. The 27 and 60 creatures of F14 were counted before the creature data was corrected; step 1 counted again (F14).
- F23's census was first sorted by hand from type rules and spot checks; step 1 computed it from the data (F23).
- The AI choices inside rules partials (about a dozen `TryNPC...ForAI` methods) were listed, not read line by line.
- Rules the books leave open, where this plan took a reading: the square of an invisible archer (DR9), what tremorsense leaves concealed (DR15), what Shadow Blend costs and how the mastiff is spotted (DR14), whether one can see through a Wall of Ice (DR5), what counts as fighting for the Listen table (DR6), whether a swarm's damage needs a save against Sanctuary (DR28), who notices a creature that waits without a sound (DR35), how far a dungeon animal sees in the dark (DR36), what a confused creature does near a foe it has not noticed (DR37), when a gaze stance may change (DR38), whether Entropic Shield is concealment (DR40), whether an unseen gazer can be met (DR41), what Freedom of Movement lifts in fog (DR29), and who is aware of an arrow (DR42).
- The limits of step 24 and the estimates are first guesses.

## Not in scope

- Hiding, sniping and Bluff diversions during a fight; stances, fleeing and retreat (batch 18).
- Monster ranks in Knowledge, Spellcraft and Sense Motive; what enemies remember between fights (batch 19).
- Casting before combat, which batch 15 left to "batch 17's awareness". Awareness comes with CB 22b-22d, but time before contact does not exist yet (ENC-039).
- The xorn's all-around vision, which is about flanking.
- An "enemy view" overlay that shows what a monster knows (an idea in the knowledge design). The decision trace gives the same facts.
- Disguise, illusions other than the ones the game has, and lip reading.
- Walls, doors and rooms on the battle map, and light outside battles.
- Ethereal creatures and the Ethereal Plane.
- Silence as an area (SPL-166), wind, and scent trails.
- Levels 9-20 content.
