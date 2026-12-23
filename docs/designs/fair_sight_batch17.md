# Batch 17: fair sight

> Status (2026-12-21): **proposed, not built. Every owner question is answered** (2026-12-19: every default applies). **Anchored on a786226c** (2026-12-21), where the combat basics batch (`docs/designs/combat_basics.md`) is closed: its final regression (step 23) and the test-only follow-up ran, and the owner's answer of 2026-12-21 to its surprise-round question, "share awareness", is built as its step 22d. The plan uses its steps 1, 2, 7, 9, 10, 10b, 10c, 13, 16-19 and 22b-22d, named below by their built members. The other code claims were read at f4ab1af5 (2026-12-18 and 2026-12-19) and checked by a second reader, as were the rules claims; their counts were taken again at ee55bdb1, and what step 22d and the follow-up changed was read at a786226c. Nothing was compiled, run or verified in Play mode. The battle-start places (step 10, step 7b's round 0, the hash baselines) were settled against step 22d on 2026-12-21, with one new reading, DR34; see "The battle start under combat basics' shared rule".

Books are cited by printed page (PDF page = printed + 1) and never quoted at length. Paths are under `Assets/Scripts/` unless they start with `docs/`. "CB 9" means step 9 of the combat basics plan.

## Summary

**Goal.** A creature acts on what it can perceive, remember and work out, and on nothing else. The same rules serve player characters and monsters. Today the AI already respects sight when it picks a target, but it reads every creature's true hit points, armor class and saves, and often its true square. The player's screen shows the same facts about enemies.

**Results, in two stages:**

- **Stage 1 (steps 1-10, midpoint regression 12): the rules of sight.** They change play for everyone, whatever the later setting says.
  1. One sight rule answers "does A see B?" for attacks, spells, gazes, sneak attacks and the AI.
  2. Fog, sleet, magical darkness and Wall of Fire hide creatures by the book, and fog slows movement.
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
- **Hiding during a fight is out** (CHR-190 keeps it): sneaking, sniping and the Bluff diversion need a party button, AI use and the stances of batch 18. Spot against Hide and the special senses at the start of a battle are in (step 10), because CB's D8 and CMB-028 hand them to this batch.
- **Nothing CB builds is built again:** line of effect and cover (CB 9-10), the monsters' Listen, Spot, Hide and Move Silently (CB 10b-10c), and awareness by hearing, shared within a side, with the surprise round (CB 22b-22d).

**Launch prerequisites:**

1. The combat basics batch closed, with its final regression (CB 23) recorded in `docs/TESTING.md` 3.2. Met on 2026-12-21 (a786226c).
2. This plan checked again against the launch commit if master has moved past a786226c (see "What this batch takes from combat basics").
3. A clean master equal to origin/master.
4. Unity 6000.4.0f1 open on this project only, with the Unity MCP reporting `Application.dataPath` = `F:/DNDPrototype/Assets`.
5. `Library/Bee` present, and the compile check at 0 errors and the warning baseline of that day (504 at 9b1cedfb).
6. The owner's go-ahead. The questions are answered (Q1-Q5).

**Hash baseline.** The runs that closed combat basics (`docs/TESTING.md` 3.2, 2026-12-21): `rules/*` seeds 1-5 (run 20261221-093255) and `smoke/*` (run 20261221-094555) from the test-only follow-up a786226c; the three soaks (batches 20261221-090244, -090447 and -090725) and the `group=pair` flier run (batch 20261221-090958) from CB 23 on b67ab746, which the follow-up did not rerun because it changed tests only. Smoke and the soaks pin `awareness=rule`, which since CB 22d is the shared rule. Decision time: see "Step classes".

### What this batch takes from combat basics

| CB step | What was built (ee55bdb1; 22d and the follow-up at a786226c) | Used by |
|---|---|---|
| 1 | A blinded creature still threatens and flanks, and makes no attack of opportunity: the Blinded row keeps `PreventsAoO` (R1; corrected at the step, RULES_COVERAGE 4.1, 2026-12-19). One "can threaten" predicate, `ThreatSystem.CanThreatenAnything` and `ConditionsPreventThreatening`. Invisibility gives no AC bonus. | 3, 3b, 8 |
| 2 | The final weapon terms. | 8, 20b |
| 7 | One touch attack rule, `Combat/Core/TouchAttackRules.cs`: `Attack`, `ArmorClass`, `MissesByConcealment` (the target's concealment or a blinded attacker's 50%, whichever is higher) and `MissesByAttackerBlink`. `UnseenAttacker.Capture` keeps an unseen attacker's +2 and the defender's lost Dexterity when its invisibility ends at the touch. `SpellCaster.TouchAttackMissesByConcealment` forwards to the rule. | 3, 3b, 9, 20b |
| 9 | `Spell/AreaEffects/CreatureLineOfEffect.cs`: corner lines on the ground, the middle line aloft, a touched edge passes, answers cached and cleared at every turn start. The line walk `IsLineBlocked` and the `Space` struct are public. `HasGazeLine` lets a gaze pass a Wall of Force (`IGazeTransparentBlocker`). Wall of Fire blocks nothing and keeps its flat 20% miss chance. | 4, 8 |
| 10 | `Combat/Core/CoverRules.cs` (`CoverKind`, `AgainstAttack`, `HasReflexCover`, `BlocksAttackOfOpportunity`), `ShootingIntoMeleeRules`, and the AI fact `FactKey.CoverFromObserver`. | 4, 10, 19 |
| 10b, 10c | `NPCDefinition.SkillRanks`, `RacialSkillBonuses` and `ConditionalSkillBonuses`, filled from `Character/Creatures/MonsterSkillData.cs` for every in-scope creature and dragon by `NpcSkillRules.ApplyFromDefinition`. A conditional bonus carries a tag from `SkillBonusConditions` and sits on `CharacterStats.ConditionalSkillBonuses`, which no total reads yet; a check that knows its condition applies it under `NpcSkillRules.ConditionalLedgerSource`. | 1, 6, 10 |
| 13 | The run, `Combat/Core/RunRules.cs`: refused while blinded (`StartRefusal`) and on or across the four fog and cloud zones and Sleet Storm (`IsSightObscuredAt`, over its own list in `ObscuresSight`). | 4, 4b, 5, 7 |
| 16, 17 | Ready, `Combat/Core/ReadyRules.cs` and `Combat/Actions/Executors/GameManager.ReadyAction.cs`: four triggers matched on true positions and actions, and a readied counterspell whose Spellcraft check is made in `DispelMagicService.TryResolveCounterspell`. The AI's choice is `AI/AiReadyChoice.cs`. | 8, 17, 23 |
| 18, 19 | Spring Attack and Shot on the Run (`MoveAttackMoveRules`, `AI/AiMoveAttackMoveChoice.cs`); Whirlwind Attack and Manyshot (`Combat/Core/FeatAttackRules.cs`, `AI/AiFeatAttackChoice.cs`). Whirlwind attacks every enemy in reach (`WhirlwindAttackRules.Targets`). | 8, 17 |
| 22b | `Combat/Core/EncounterAwareness.cs`: `Decide(combatants, check)`, called once by `GameManager.StartCombat` (`DecideBattleStartAwareness`), the result kept in `GameManager.BattleStartAwareness`. Its hearing helpers: `CannotHear`, `InaudibleReason`, `MovesQuietly`, `DistanceFeet`, `DistanceDcModifier`. The harness option `awareness=` (`all` or `rule`). The special senses are left out (CMB-028). | 6, 7b, 10 |
| 22c | The surprise round as round 0: `TurnService.StartCombat` with an `isAware` predicate, `IsSurprised`, `IsSurpriseRound`, `GameManager.IsSurpriseRoundTurnOf`. Every combatant is flat-footed until its first turn, a surprise-round turn included, and the unaware roll initiative when the surprise round ends (both since 2026-12-23). The soaks count surprise rounds (`surpriseParty`, `surpriseEnemy`). | 7b, 10, 17b, 24 |
| 22d | Awareness shared within a side, step 4 of `EncounterAwareness.Decide` (`ShareWithinSides`): after each creature's own hearing and the formian hive mind, a creature aware by its own hearing (`AwarenessReason.Heard`, found by `FirstAwareAlly`, which only accepts that reason) warns every other creature of its side that `CanBeWarned` (not unconscious or magically asleep; no sense condition bars a warning). A warned creature's reason is `AwarenessReason.Warned`, and `AwarenessEntry.OwnReason` keeps its own hearing's. The warning rolls no dice, gives the other side no Listen check and names no square. A scripted list (`FromList`) is not shared. A surprise round now comes only when exactly one side heard the other. | 7b, 10, 17b, 24 |
| Follow-up | `TestHelpers.ReleaseFromGrid`, used by `TestHelpers.Cleanup` and the new `TestHelpers.DestroyCharacters`, frees a destroyed test creature's grid cells (the TST-058 fix); the runner-level sweep is not built (TST-061). | every new static suite destroys its creatures through `TestHelpers` |

Combat basics is closed. Of its last commits only step 22d changed game code (`EncounterAwareness.cs`); the follow-up changed tests only. Steps 6 and 10 cannot run without CB 10b-10c and 22b-22d.

### The battle start under combat basics' shared rule

The owner answered combat basics' surprise-round question on 2026-12-21: "share awareness". CB 22d builds it: each creature's hearing is rolled as in CB 22b, then a creature that heard the other side warns every conscious ally. A surprise round now comes only when exactly one side heard the other: in CB 23 that was 21 of 50 baseline soak battles, 19 of 49 caster battles and 18 of 48 specials battles, never with both sides acting (CB 22c's per-creature rule gave 40, 41 and 46). The places this plan had marked as waiting for that answer are settled:

| Place | Settled |
|---|---|
| Hash baseline | the runs that closed combat basics, with `awareness=rule` the shared rule (see "Hash baseline") |
| Step 7b and DR12 | every creature is flat-footed until its first turn, and an aware one's surprise-round turn ends the state (PHB p.133; changed 2026-12-23), so an aware creature may call at the end of that turn; the unaware cannot call before their turn in round 1; the start warning tells allies that the other side is there, not where it stands (DR34) |
| Step 10, item 1 | scent and tremorsense add awareness (DR30), and that awareness is shared within the side like hearing (DR34): the warner test of CB 22d (`FirstAwareAlly` with `AwarenessReason.Heard`) and the hive mind's test widen to any reason from the creature's own senses |
| Step 10, item 2 | Spot against Hide at contact decides who is seen when the fight begins, not who is aware (CB D6). Sight at contact adds no awareness, so there is nothing to share; a square seen at contact reaches allies only by a call (DR12), an aware creature's surprise-round turn at the earliest |
| Steps 17b and 24 | fair and open fights are compared under the shared rule; the first fair baseline is taken once, at step 17b |

Where the books speak: DMG p.22 lets Spot checks, Listen checks, sight ranges "and so on" decide awareness, which supports scent and tremorsense (DR30); the lookout of DMG p.23 sees the party and warns his comrades, and a formian aware of a danger makes its group aware (MM p.108), so a warning does not depend on the sense that noticed. How a warning is given and what it carries is not in the books: CB 22d's delegated details (RULES_COVERAGE 4.1, 2026-12-21) and DR34 cover it. Step 6 reuses CB 22b's hearing helpers, not its rule; 22d left them unchanged.

### Findings (verified 2026-12-18 and 2026-12-19 at 9b1cedfb)

Counts are greps or scripts over the source with comments removed, so treat them as close, not exact.

**The knowledge layer**

- **F1. The seam exists and always tells the truth.** `AI/Knowledge/KnowledgeService.cs` holds a settable static `Provider`; the only one is `OmniscientKnowledgeProvider`. `ViewOf(observer, subject)` returns an `ITargetView` of facts (`FactKey`), each with a `KnowledgeLevel`. The personality considerations read only this view and score an unknown fact as 0, so they already work with a provider that hides facts.
- **F2. `AI/Valuation/TargetNumbers.cs` is the second half of the seam** (416 lines). Batches 14-16 routed most number reads of the AI's valuation code through it: 135 calls in 13 files. Most of its members take only the target, not the observer.
- **F3. About 300 reads bypass both.** A script over the AI's core files counts 307 direct reads of another creature: 108 positions, 63 hit point and wound reads, 10 armor classes, 20 saves and defenses, 46 class, feat or gear reads, 54 conditions and 6 types. The largest are `Services/AIService.cs` (82), the 20 profile files (76) and `AI/AISpellcastingStrategist.cs` (43).
- **F4. The AI gets its list of creatures mostly in one place.** `GameManager.GetAllCharactersForAI` is called 92 times from 41 files outside the tests at ee55bdb1 (82 from 34 at f4ab1af5; combat basics' new AI choices call it too). At least sixteen AI choices take the full list another way, through `GetAllCharacters()`:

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
- **F5. Decisions are already timed, unevenly.** `AiDecisionTimer.Open` is called at 39 places outside the tests at ee55bdb1 (34 at f4ab1af5; combat basics' feat-attack and move-attack-move choices added five). 14 of them time single terms inside `AI/Personality/AiBlend.cs`, the choices of F4 have none, and the timer does nothing in a release build.
- **F6. A lint guards the layer, over two folders.** `Tests/AI/OmniscienceLintTests.cs` reads `AI/Personality` and `AI/Valuation` only, and only for variables named like a target. It misses the rest of the AI, and a foe passed as `attacker` (AI-092).
- **F7. Handing over a "known creature" type instead would cost far more.** A scan of the same AI files finds about 960 calls that pass a creature to another function, through about 490 function names (a textual upper bound). Each would need a decision. This is why the plan widens the provider instead (DC1).

**What the AI already respects**

- **F8. Target choice is almost fair about sight today.** `AIService.SelectBestTarget` puts seen enemies first, then those with a last-known square, and drops the rest. With nobody left, the creature searches last-known squares. `TargetNumbers.BelievedSquareOf` (batch 16 step 8b) does the same for aiming. These reads stay in both settings, with one repair: `LastKnownPositionTracker.IsPinpointedThisRound` goes false as soon as the unseen creature leaves the square, which tells the AI and the player that it moved (step 6). What is not fair is everything after the choice: movement, numbers, areas and the choices of F4.

**Sight rules today**

- **F9. Two different tests answer "can A see B?"** Both are in `Character/Controller/CharacterController.cs`.
  - `CanSee` asks whether the miss chance is under 50%. So incorporeal, displaced and blinking creatures count as unseen: the AI treats them as hidden and spells cannot target them (CMB-078). A blinded creature still "sees" everyone. It has 17 production callers.
  - `CanVisuallyPerceive` is a real sight test, written for withdraw (batch 12) and used since by gazes, auras, Cleave and bardic music. It knows blindness, invisibility, outlines, fog and Hide from Undead.
- **F10. The miss chance is computed with options.** `GetMissChanceCore` takes ranged or melee, "if outlined by Faerie Fire", "without magical darkness", and may have no attacker at all. It counts a blinded attacker's own 50% elsewhere, in the attack. Any one sight rule must carry those options.
- **F11. The sneak attack gate tests concealment without naming the attacker** (CMB-311). It ignores a blinded rogue (CMB-302) and darkness between the two, and refuses a rogue with See Invisibility. Favored enemy damage ignores invisibility and incorporeality (CRE-300).
- **F12. Obscuring zones disagree with the book.**
  - Five cloud effects carry a copy of one distance test, but only Obscuring Mist and Fog Cloud call it. Solid Fog, Stinking Cloud and Sleet Storm give a flat 20% at any distance.
  - Wall of Fire gives 20%, where the book makes it opaque.
  - `DarknessAreaEffect.GetAttackConcealmentMissChance` also gives 20% when only the attacker's own square is dark.
  - No fog slows movement (CHR-183). Solid Fog halves the speed instead of setting 5 feet and does not bar the 5-foot step (SPL-208); Solid Fog and Sleet Storm bar a charge line.
- **F13. Ordinary light does not exist.** `provides_light` on the torch is read by nothing. The only light rules are the Darkness, Deeper Darkness and Daylight zones (batch 16 step 8b).
- **F14. Senses are scattered.** Darkvision and scent have fields on `CharacterStats`, fed by race, goggles and templates. Blindsight, blindsense, tremorsense and the mastiff's and hellcat's abilities are text or unread tags (CRE-292, CRE-308). Compared with the MM type rules, 27 creatures lack darkvision and 60 lack low-light vision. True Seeing grants only the sight of invisible creatures (SPL-131).
- **F15. Finding the unseen is thin.** `PerceptionRules.ProcessTurnStart` rolls one Listen check at DC 20, and only for creatures the observer had already seen (CMB-182, CMB-183). Success always gives the exact square. Spot is rolled in one case only: by a creature with See Invisibility, against Hide. Being struck, groping and calls between allies do not exist (CMB-303).
- **F16. The one position store has many writers.** `AI/LastKnownPositionTracker.cs` is a component on every creature. It is written at turn start, from three places inside AI choice code, by the attack itself (`TryResolveLastKnownPositionAutoMiss`), when a caster vanishes (`_Core/GameManager.cs`), and by the AI's miss counter (`GameManager.NPCTurns.cs`). The attack reads the store to decide an automatic miss, so a rule depends on what the AI happened to ask.
- **F17. An attack on an unseen creature prints its true square** in the combat log, and the AI recognises that miss by its wording.

**The player's side**

- **F18. The screen shows the truth.** The hover tooltip prints any creature's state, conditions, challenge rating and special abilities (UI-054). Enemy panels show hit points. Invisible enemies keep a token.
- **F19. Numbers leak from many lines.** Outside the tests, about 261 lines in 92 files print an AC, a DC or spell resistance, and about 76 print hit points. About 1,540 calls write to the log. Creature names are not unique: three celestial dogs from one summon share a name.
- **F20. One funnel carries the combat log.** `CombatUI.ShowCombatLog` first calls the harness hook `ScenarioHooks.CombatLog`, then queues or applies the line. `Tests/UI/CombatPresentationTests.cs` pins that first statement. The harness hashes the text with `<...>` tags stripped (`ScenarioTrace.TagRegex`). A filter placed after the hook therefore cannot move a hash. The log draws rich text (`CombatLogPanel`, `supportRichText`): it knows colour and bold tags, but not `<link>`. So a filter must remove the link tags, and only those, before the line is drawn.
- **F21. Grouped AI turns play back later than they resolve.** Everything the screen shows must be decided when the rules run, as the token pictures already are, and never when the picture is drawn.
- **F22. Settings live in `_Core/GameSettings.cs`** and last for the session. "Group AI turns" is the pattern to copy: a field, a button on the log's title bar, a hotkey in `Utilities/DebugCommands.cs`, and a harness option in `ScenarioRunner`. Ctrl+I is not free: `Services/InputService.cs` opens the inventory on I without checking Ctrl. L is unused.

**Encounters and method**

- **F23. Most random fights need no light.** From `Assets/StreamingAssets/dungeon_encounters.csv`, weighted by the d% roll, the share of encounters with at least one enemy that cannot see in the dark is 18%, 29%, 18%, 5%, 19%, 19%, 12% and 8% at dungeon levels 1 to 8. The average is about 16%. The sort used type rules and spot-checked MM entries. Step 1 recomputes it from data. It was the ground for Q1: a rule that lights a fight only when an enemy needs light would leave about 5 of 6 random fights dark.
- **F24. The harness can prove a refactor.** A job's hash covers its whole event trace, including the log text. One random stream is seeded per job. So a step that changes no choice, no die and no line gives equal hashes, and one that does shows where.

## Rules decisions (explicit RAW)

Rules are in our own words. The step that applies a reading records it in `docs/systems/RULES_COVERAGE.md` 4.1.

- **R1. Concealment** (PHB p.152).
  - Concealment gives a 20% miss chance. Total concealment means the attacker cannot see the target: it may attack a square it thinks the target occupies, at a 50% miss chance.
  - Ranged attack: the attacker picks a corner of its square. The target has concealment if any line from that corner to a corner of the target's square passes through a concealing square or edge.
  - Melee against an adjacent target: concealment only if the target's whole space is inside the concealing effect. Melee at longer reach uses the ranged rule.
  - Concealment sources do not add up. Nobody makes an attack of opportunity against a creature with total concealment, even knowing its square. To a blinded creature every opponent has total concealment (DMG p.300), so it makes none. It still threatens.
  - Darkness and shadow give no concealment against a creature with darkvision.
- **R2. Line of sight** (PHB p.310). A has line of sight to B if any line between their two spaces is clear. A line that only touches a blocking square is blocked. It works both ways. A blind viewer has none, nor does anyone to an invisible target. This test and R1's are opposites: one clear line is enough to see, and one crossed line is enough to conceal. They need separate code.
- **R3. Light** (PHB p.164-165).
  - Bright light: everyone sees. Shadowy illumination: concealment, and a creature may hide. Darkness: creatures without darkvision are in effect blinded.
  - Low-light vision doubles the radius of light sources. Dragons see twice as well as humans in normal light and four times as well in shadowy light, and have darkvision 120 feet (MM p.69).
  - A light carried by an invisible creature still shines (PHB p.245, DMG p.296). Its bearer stays unseen.
- **R4. Blinded by darkness** (DMG p.302). Such a creature:
  - loses precision damage (sneak attack, favored enemy);
  - pays double for each square it moves into, and cannot run or charge; nor can it take a 5-foot step (PHB p.144) or withdraw (PHB p.143);
  - has a 50% miss chance. If it has not pinpointed a foe, a melee attack goes to a random square in reach, and a ranged attack or spell goes in a random direction, at the closest target that way;
  - loses its Dexterity bonus to AC and takes -2 AC;
  - takes -4 on Search and on most Strength and Dexterity skills, and fails anything that needs sight;
  - can neither use nor suffer a gaze;
  - may listen for foes each round as a free action.
- **R5. Magical darkness** (PHB p.216). It sheds shadowy light, so nobody is blinded inside it. Creatures in the area have concealment (20%), against darkvision too. Baatezu see through it (MM p.306).
- **R6. Clouds.**
  - Obscuring mist and fog cloud block all sight beyond 5 feet, darkvision included, and give 20% within 5 feet (PHB p.232, p.258). Solid fog and stinking cloud are banks like fog cloud (PHB p.281, p.284). Sleet storm blocks all sight inside it, even at 5 feet, and puts out torches (PHB p.280).
  - Fog, like darkness, doubles the cost of movement, and several hampering conditions multiply (PHB p.163, Table 9-4; CHR-183). A creature cannot run (PHB p.163) or charge (PHB p.154) through a square that slows movement. Blind-Fight halves the loss (PHB p.89).
  - Solid fog sets its own speed of 5 feet, whatever the normal speed, and allows no 5-foot step (PHB p.281). That replaces the doubling (DR33).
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

  The Spot rows are for invisible creatures only (DR7). Beating the DC by 20 gives the square. An incorporeal creature never has a scent, and makes a sound only when it chooses to. A sleeping listener takes -10 (PHB p.79); a fascinated one -4 on reactive checks (DMG p.301).
- **R10. A free check needs a new chance.** The DMG gives the Listen check every round. Looking or listening again for something already missed is a move action (PHB p.79, p.83).
- **R11. Attacking an unseen creature's square.** The attacker chooses the square. If nobody is there, the miss chance is rolled anyway, its result stays hidden, and the attacker is told only that it missed (DMG p.295).
- **R12. Being struck and groping** (DMG p.295, p.302-303). A struck creature knows its attacker's square. If the attacker's reach is over 5 feet, it knows only the general location. Groping is a standard action: touch attacks into two adjacent squares, 50% miss chance, no damage, and a hit gives the square. The knowledge is good until the unseen creature moves.
- **R13. Precision damage.** A sneak attack needs a target the rogue can see, and never works against concealment (PHB p.50). Favored enemy damage has no such bar (PHB p.47). It is lost against an incorporeal creature, against an invisible one (DR26 makes an exception), and while the ranger is blinded by darkness (DMG p.295, p.302).
- **R14. Aiming a spell** (PHB p.175-176). The caster must see or touch a target. An ally made invisible is as unseen as anyone (PHB p.245). A ray may be fired at a creature the caster cannot see, as a ranged attack can.
- **R15. A charge needs line of sight** to the opponent at the start of the turn (PHB p.155).
- **R16. Wounds show, but do not slow** (PHB p.145). Anyone who sees a creature can tell unhurt from wounded. How close to death it is takes the Deathwatch spell (PHB p.217). DR23 covers disabled, dying and dead.
- **R17. Other senses.**
  - **Blindsight** makes invisibility, darkness, blur, displacement and most concealment irrelevant in its range. It needs line of effect, does not expose its bearer to gazes, and fails when a bearer that relies on hearing is deafened (DMG p.290, MM p.306). Inside its range its bearer maneuvers as a sighted creature does (MM p.306): fog and darkness cost it no extra movement, and it may run and charge through them. Invisible incorporeal or ethereal creatures escape it (DMG p.296).
  - **Blindsense** gives the square. The foe keeps total concealment and still denies the Dexterity bonus (DMG p.291, MM p.306).
  - **Tremorsense** locates anything that touches the ground and moves or acts. Its bearer must touch the ground too (DMG p.299, MM p.316).
  - **Scent** notices a creature within 30 feet, 60 for a strong smell and 90 for an overpowering one such as a troglodyte's stench. Noting the direction is a move action. Within 5 feet it gives the square (DMG p.298, MM p.314).
  - **Sightless creatures.** A grimlock has blindsight 40 feet; beyond that everything has total concealment from it (MM p.140). A destrachan has blindsight 100 feet, by hearing (MM p.50). Oozes are blind (MM p.313) and have blindsight 60 feet (MM p.201-202). All are immune to gazes and to effects that need sight.
  - **Darkvision** does not reveal the invisible (DMG p.292). **True Seeing** sees through darkness, invisibility, blur and displacement within 120 feet. It does not remove concealment in general, fog included (PHB p.296).
- **R18. Monsters that are hard to see by nature.**
  - Always invisible: the phantom fungus (MM p.207) and the invisible stalker (MM p.161). Invisibility Purge does not reveal these two.
  - The hellcat is invisible wherever a human could see. In the dark it is a faint outline, seen up to 30 feet, or 60 with low-light vision; magical darkness hides even that (MM p.55; DR27).
  - The shadow mastiff can take total concealment in any light but full daylight. Torches and the Light spell do not stop it; a Daylight spell does (MM p.222).
  - An invisible creature cannot use a gaze at all (DMG p.296).
- **R19. Hide and Spot** (PHB p.76, p.83). Hiding needs cover or concealment and fails while observed. Soft cover is not enough (PHB p.151). Within 60 feet of a viewer with darkvision, shadow and darkness do not help (PHB p.165); cover, invisibility, fog and foliage do (PHB p.153). Hide takes -5 when the creature moves faster than half speed, and -20 when it attacks, runs or charges (PHB p.76). Spot takes -1 per 10 feet and -5 when distracted.
  - **Monsters with their own Spot DC.** Gelatinous cube and gray ooze: 15 to notice one at any time, moving or not (MM p.202). Gargoyle: 20 while it holds still (MM p.113). Assassin vine: 20 at rest (MM p.20); the game has it only as a wild shape form.
  - A creature that walks into an unnoticed cube is engulfed, and one that walks into an unnoticed gray ooze is hit automatically (MM p.202).
- **R20. Light sensitivity.** Orcs (MM p.203), kobolds (MM p.161), duergar and deep dwarves (MM p.92) are dazzled in bright sunlight or in the radius of a Daylight spell. Drow are blinded for 1 round, then dazzled (MM p.103).
- **R21. Knowledge and Spellcraft.**
  - Identifying a monster and its special powers or vulnerabilities is a Knowledge check, DC 10 + its Hit Dice. Each 5 points over gives one more useful fact. Untrained checks stop at DC 10. No second try (PHB p.78).
  - Naming a spell while it is cast, from its words or gestures, is Spellcraft, DC 15 + spell level; a spell already in place, 20 + level; a spell aimed at you, right after your save, 25 + level. Trained only, no second try (PHB p.82).
- **R22. Feeling a spell fail** (PHB p.177). A creature that saves against a spell with no visible effect feels a hostile force. A caster knows when a spell aimed at one target failed, but not who saved against an area.
- **R23. Speaking** is free and possible outside one's turn, a few sentences at most (PHB p.144).
- **R24. Dungeon light is the DM's choice** (DMG p.67). Monsters that need light carry it or light their home. Clever monsters that fear intruders stay dark. The DMG advises using fights in the dark sparingly, and suggests torches in sconces as a convention.

### Delegated RAW readings

Where the books are silent or unclear. Each is recorded as a "delegated RAW reading" and reported so the owner can overrule it. The strength says how well the text supports it.

- **DR1. The light on the subject decides whether it is seen,** together with the viewer's senses. A creature in the dark sees a lit foe; the lit foe does not see it. *Strong:* the DMG's kobold example (DMG p.22) and its guards in the dark (DMG p.67). Only PHB p.164 read alone points the other way.
- **DR2. R4 splits in two.** Miss chance, precision damage and gazes are judged for each pair of creatures: can A see B? Movement, AC and skill penalties follow the creature itself: is it standing in, or moving into, darkness it cannot see through? *Medium:* it follows from DR1.
- **DR3. Magical darkness gives concealment** when the subject stands in it, or, for ranged and reach attacks, when R1's line passes through it. The attacker's own dark square counts only if the line has to cross more dark squares. Ordinary darkness works by DR1 instead, because the DMG's examples settle it and no page does so for the spell. *Medium.* This narrows a batch 16 behaviour.
- **DR4. Fog.** If either creature stands in the cloud, the distance between them decides, as the spells say (R6). If neither does, the cloud blocks sight when every line between them crosses more than 5 feet of it. *Medium.* The spells do not cover the second case.
- **DR5. Wall of Ice and Resilient Sphere do not block sight.** Their entries do not say (PHB p.258, p.299). *Medium.*
- **DR6. The DMG's DCs for invisible creatures are followed** over the PHB glossary, which gives the *square* at Spot DC 20 or 40 (PHB p.309-310) and contradicts both the DMG and PHB p.83. PHB p.153 also leans toward the glossary. "Fights" in R9 means the creature attacked, or cast a spell with words, since the observer's last turn. "Active" for Spot means it moved or acted in that time. *Medium.*
- **DR7. One Listen roll per observer and round,** at the start of its turn, against all unseen foes together. A free Spot roll comes only when an unseen foe within 30 feet has moved or acted since the observer's last one. No unseen foe in range means no roll. *Listen strong, Spot medium.*
  - The Spot roll is for an **invisible** foe only, and only if the observer could see that place. Fog, sleet, an opaque wall and darkness leave nothing to spot (PHB p.232, p.258, p.280; DMG p.302).
  - A blinded or sightless observer never gets a Spot roll. Hearing, touch, scent and calls still work for it.
- **DR8. A remembered square stays remembered until the observer learns better:** it notices the creature elsewhere, would see it there and does not, or enters the square. It is **not** told that an unseen creature has left. The attack itself is resolved by where the creature really is. *Medium, with a counter-text:* the DMG says the location is unknown again once the creature moves (R12). Saying so to the observer would reveal the move, against the spirit of R11.
- **DR9. A ranged attack from an unseen foe gives only its direction.** The DMG says so for blinded victims (p.303). For an invisible archer, p.295 read by its letter gives the square, since its only exception is a long reach. *Medium, against the letter of DMG p.295.*
- **DR10. The random square of R4 is for darkness only.** A creature blinded by anything else, or facing an invisible or fogged foe, chooses its square (PHB p.152, DMG p.295). *Medium:* the DMG limits its list to darkness.
  - A remembered square counts as pinpointed here. By the letter it stops counting once the foe moves (R12), but a sudden random strike would then tell the attacker that it has.
- **DR11. The AI is told no more than the player** about a miss at a square (R11). *Strong,* by the parity rule.
- **DR12. One call per round.** At the end of its turn a creature tells allies who hear and understand it the square of an unseen foe that they lack. A creature that is flat-footed, silenced, unconscious, paralyzed or without a language calls nothing. This adopts two limits that PHB p.144 leaves to the DM. *Medium to weak.*
- **DR13. The +2 to hit belongs to an invisible attacker,** as Table 8-5 words it, and to a blinking one, which strikes as if invisible (PHB p.206). Other ways of being unseen deny the Dexterity bonus only. *Strong.*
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
- **DR20. The Darkness spell's dim light does not slow movement.** Nobody is blinded in it, and the DMG ties the cost to being blinded. *Medium.* Against it: Table 9-4 slows movement for poor visibility, without asking for blindness (PHB p.163).
- **DR21. Every unseen foe is heard by one rule.** The PHB's Listen rules hold for any sound: the check opposed by Move Silently, +1 per 10 feet, doors and walls (PHB p.78-79), and DMG p.302 uses the same check in darkness. The reading is the extension: the DMG's rows for an invisible creature that fights or speaks (p.295) serve for any unseen foe, as PHB p.78's rows for talking and a battle suggest. *Strong for the PHB part, medium for the extension.*
- **DR22. Ordinary fog does not bar a 5-foot step.** PHB p.144 names difficult terrain and darkness only, and Solid Fog bars the step in its own text (PHB p.281), which a general bar would not need. *Medium:* Table 9-4 puts fog and darkness in one row.
- **DR23. Anyone who sees a creature can tell whether it is disabled, down or dead.** PHB p.145 supports only that wounds show. Deathwatch, which tells the dead from the dying (PHB p.217), speaks against it. *Medium.*
- **DR24. Against an invisible creature the DMG's -4 and -20 for speed replace the PHB's -5 and -20** on the Move Silently roll (PHB p.79); they are never added together. Against other unseen foes (fog, darkness) the PHB's penalties stand. *Medium:* against the letter, the DMG's DC is the check result, which already carries the PHB's penalty (DMG p.295).
- **DR25. Uncanny dodge and Blind-Fight also keep the Dexterity bonus against an attacker hidden by fog or Shadow Blend,** not only against an invisible one. *Medium to strong.* Neither helps a creature that is itself blinded, by the condition or by darkness: those take the Dexterity bonus themselves (DMG p.300, p.302).
- **DR26. A creature that can see the invisible may deal precision damage to an invisible foe.** The DMG's immunity is written without exception (p.295); See Invisibility lets its user see such creatures as if they were visible (PHB p.275). *Medium to strong.*
- **DR27. The hellcat's outline in the dark** is seen without concealment inside its range. Darkvision does not extend that range. *Medium:* the entry says neither (MM p.55); against it, in the dark the hellcat is not invisible, and darkvision sees normally there (DMG p.302).
- **DR28. Sanctuary does not stop a swarm's damage.** It falls on everyone in the swarm's space without an attack roll (MM p.316), and Sanctuary leaves area effects alone (PHB p.274). *Medium:* the stat blocks do list it as the swarm's attack. This keeps today's behaviour.
- **DR29. Freedom of Movement lifts Solid Fog's own rules and nothing else.** That Solid Fog no longer slows it to 5 feet or bars its 5-foot step is the spell's text, which names solid fog (PHB p.233). The reading is the rest: fog's doubled cost stays, because Blind-Fight calls it a penalty for not seeing (PHB p.89) and Freedom of Movement gives no sight; a natural fog and a Fog Cloud then cost the same. So in Solid Fog the creature moves as in a fog cloud, and a charge through fog still needs a target in view (R15). *Medium to strong.*
- **DR30. Scent and tremorsense decide awareness at the start, with no check.** A creature whose scent or tremorsense reaches an opponent at the start layout is aware of it: each notices a creature in range without sight (MM p.314, p.316). The start layout stands for the approach, which happens off the map and out of sight (CB D6). Blindsight and blindsense need line of effect (MM p.306), which that approach does not give, so like sight they add no awareness at contact. Tremorsense needs the opponent in contact with the ground, scent its range by strength of smell (R17). *Medium.*
- **DR31. A readied action fires only on a trigger its creature perceives.** A move or an attack needs the creature seen or its square pinpointed; a cast also counts when its verbal component is heard. The readier names a condition and may act in response to it (PHB p.160); a condition it cannot perceive gives it nothing to respond to. A readied attack at an unseen creature attacks a square the readier chooses (step 8), and a readied counterspell still needs to see its target (PHB p.175). *Medium to strong.*
- **DR32. Whirlwind Attack strikes only the opponents its attacker sees or has pinpointed.** The feat attacks "each opponent within reach" (PHB p.102), but the attacker makes each attack and cannot aim at a creature it does not know is there. *Medium:* the text names no exception, and an attacker could swing at every square in reach instead.
- **DR33. Solid Fog's 5-foot speed replaces fog's doubled cost; the two do not stack.** The spell sets the rate at 5 feet whatever the normal speed (PHB p.281), which reads as the net rate. Today the code halves the speed instead (SPL-208). *Medium to strong:* against it, the spell works like fog cloud and fog doubles costs (PHB p.163, Table 9-4); stacked, a move action could not cover one square.
- **DR34. Awareness from scent or tremorsense is shared within a side, and the start warning names no square.** The owner's decision of 2026-12-21 shares awareness at the battle start within a side; CB 22d built it for hearing. The books tie a warning to being aware, not to the sense that noticed: the DMG's orc lookout sees the party through a peephole and warns his comrades, and the surprise round is stated per side (DMG p.22-23); a formian aware of a danger makes its group aware, whatever noticed it (MM p.108). So a creature aware by its own scent or tremorsense warns its side as a hearer does, under CB 22d's delegated details (every conscious creature of the side is warned; no sense condition bars it; the unconscious and the magically asleep are not warned). The books give a warning no content. It is given before contact (CB D6), when no square exists yet, so it tells allies that the other side is there, not where each foe stands at contact: a square passes only by a call (DR12). An unconscious creature smells and feels nothing, as it hears nothing (CB 22b's reading of DMG p.301). *Strong* for the sharing, which applies the owner's decision to two more senses; *medium* for the warning without squares, since a word could name a direction.

### Deferred

- **Dark random fights** (Q1's other answers). The light rules of steps 5 and 5b are ready for them. What would still be missing:
  - one function that sets the ambient light and gives each side the light it needs, before awareness is rolled: a Light spell cast beforehand with its slot spent (10 minutes a level, PHB p.248), or a torch in a free hand (PHB p.127);
  - an AI that goes toward light when it is blind, and shoots from the dark.
- **Hide, sniping and the Bluff diversion during a fight** (CHR-190): batch 18 or later.
- **Monster ranks in the remaining skills** (CHR-067): batch 19.
- **Silence as an area** (SPL-166): the hearing rules use today's "silenced" state.
- **Detection spells used to find invisible creatures** (DMG p.296): with SPL-174, SPL-223 and CHR-083.
- **Paths that bend around unseen creatures.** Movement may not end in or pass a square that an unseen creature holds, and the path itself gives it away. Filed at step 18, with today's behaviour kept.
- **A foe's remaining attacks of opportunity** stay visible to the AI. Filed at step 18.
- **Covering or dousing lights, wind on torches, upwind and downwind scent.** Filed at step 5b or 7.
- **The will-o'-wisp putting out its glow** (MM p.256), and the fog left by a melted Wall of Ice. Filed at step 6b and step 4.
- **Turn Undead has no sight test.** Filed at step 3.
- **A coup de grace on a target with total concealment** takes two full-round actions in a row (PHB p.154). Kept in CMB-282, which combat basics narrowed to this.
- **Walking into an unnoticed gelatinous cube or gray ooze** (R19). It needs movement into squares that look empty. Filed at step 10.
- **The smoke of Pyrotechnics** blocks all sight (PHB p.267). The game has no smoke zone. Filed at step 4.
- **A grimlock that loses smell or hearing** (MM p.140), **and spiders that feel movement in their webs** at any range (MM p.289). Filed at step 7.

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
// Combat/Core/SightRules.cs (step 2): the one sight rule
public enum SightCause { None, NotInPlay, Blinded, Sightless, Warded, Invisible, Hidden, Opaque, Obscured, Dark,
                         Shadowy, MagicalDarkness, Averted, Blur }
public readonly struct SightLook {
    public readonly bool Sees;          // a sight test, not a miss chance: the two are independent
    public readonly int Concealment;    // 0, 20 or 50, from visual sources only
    public readonly SightCause Cause;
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
    public static bool IsBlindedByDarkness(CharacterController creature);                       // R4, DR2 (step 5)
    public static bool IsClearField(IList<CharacterController> all);    // nothing on the map can hide anyone
}

// Spell/AreaEffects/PersistentAreaEffect.cs (step 4)
public enum SightEffect { None, Cloud, Blocking, Opaque, MagicalDarkness }   // Blocking = sleet storm

// Character/Stats/CreatureSenses.cs (step 1): replaces the scattered fields of F14
public enum NaturalHiding { None, Invisible, InvisibleInLight, ShadowBlend }  // R18
public sealed class CreatureSenses {
    public int DarkvisionFeet, BlindsightFeet, BlindsenseFeet, TremorsenseFeet, ScentFeet;
    public int LowLightBright, LowLightShadowy;   // 1 and 1; 2 and 2 for low-light vision; 2 and 4 for dragons
    public int SmellStrength;            // 1, 2 strong, 3 overpowering: how far others smell it
    public int OwnSpotDc;                // 0, or the DC to notice a monster that is hard to see (R19)
    public bool OwnSpotDcOnlyWhenStill;  // gargoyle, assassin vine; not the cube or the gray ooze
    public bool PurgeProof;              // Invisibility Purge does not reveal it (R18)
    public bool Sightless, SeesInMagicalDarkness, LightSensitive, LightBlind;
    public NaturalHiding Hiding;
}
public static class SenseRules {
    public static CreatureSenses TypeDefault(string creatureType);
    public static CreatureSenses Of(CharacterController c);      // data, race, items, templates and spells together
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
    public readonly int ElevationFeet, Round, Concealment;
}
public interface IKnowledgeProvider {                                      // none of these writes anything
    ITargetView GetView(CharacterController observer, CharacterController subject);   // exists today
    List<CharacterController> Roster(CharacterController observer);
    Sighting Where(CharacterController observer, CharacterController subject);
    SubjectNumbers Numbers(CharacterController observer, CharacterController subject);
}
// KnowledgeService gets the matching static calls: KnownTo(observer) = Roster; RulesRoster(observer) = only those it sees.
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
| `CharacterController.CanVisuallyPerceive` | `SightRules.Look(this, target).Sees` (step 2) |
| `CharacterController.CanSee` | keeps its body at step 2, because it is a different test (F9). At step 3 each caller asks its own question: sees it, knows its square, or miss chance. Then it goes |
| `CharacterController.GetMissChanceCore` | the higher of the visual part (`Look` with a `SightQuery`) and the part that is not about sight: Blink, Entropic Shield, incorporeal, Displacement and the cloak (step 2). The second part needs the "outlined" option too, because Faerie Fire removes Displacement and the cloak |
| `CharacterController.GetConcealmentDescription` | keeps its text at step 2; from step 3 the visual part prints `SightLook.Why` |
| the blinded attacker's own 50% (the attack core, `SpellCaster.TouchAttackMissesByConcealment`) | moves into `Look` (step 3) |
| `LastKnownPositionTracker.IsPinpointedThisRound` | stops reading the live square (step 6) |
| `CharacterStats` darkvision and scent fields, the goggles, the templates' edits | feed `CreatureSenses`; one source per sense stays (step 1) |
| `CharacterController.TryResolveLastKnownPositionAutoMiss`, and the AI's `IsLastKnownPositionAutoMiss` | gone: an attack names a square (step 8) |
| `TargetNumbers.*` | the observer becomes the first parameter (step 13b). Under fair information `BelievedSquareOf` and `BelievedElevationOf` ask `Where`, for allies too (step 21) |
| `AttackValue.ExpectedRoundDamage`, `ExpectedSingleAttackDamage` | an optional `observer` at the end; without one, the truth, for rules and tests (step 13b) |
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
| Alignment | never by sight | choice: no rule makes it visible |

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
2. **`TruthProbe`** (harness option `probe=on`) reports every read of a foe's true hit points, AC, saves, class or feats made inside a decision.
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

Where a budget names scenarios and then the full set, read the named ones first. **"The full set"** means `rules/*`, `smoke/*` and all three soaks: about 10 minutes for `rules/*` and 7 for the soaks (queue stamps of batch 16's final). **"The fair third"**, from step 17b to step 22d, also plays a third of each soak's seeds with `info=fair`: no exception, no unknown target, no pick outside the legal set, decision time within budget.

**Decision time budget.** It is measured on the baseline soak's whole-run `aiTiming`: p95 at most 16 ms, never above 24 ms, maximum 100 ms. Batch 16's closing run gave 13.4 and 76; combat basics' closing run (CB 23, `soak-20261221-090244.json`) gave 15.68 and 104.9, so the launch commit already sits at the p95 limit and above the maximum. The maximum is therefore compared with the launch commit, at most 25% slower, and the p95 limit stays. The caster soak runs far above that (p95 about 29 ms, maximum 328 at CB 23), so the other runs are compared with the launch commit too: at most 25% slower.

A step whose budget cannot run (Unity unavailable or attached to another project) returns blocked and keeps its edits. Never run scenarios in a Play session that ran static suites.

### Step table

A "b", "c" or "d" step is a part split off so that one agent can build and review it in one sitting. Number 11 is empty: it was the step for dark rooms, which Q1 took out.

| # | Key | IDs | Class | Hash under open information |
|---|---|---|---|---|
| 1 | `fs-senses` | CRE-308, CRE-292, CHR-019 (data parts) | NEUTRAL | equal |
| 2 | `fs-look` | | PURE | equal |
| 3 | `fs-seen` | CMB-078, CMB-258, SPL-185 | Behaviour broad | moves |
| 3b | `fs-precision` | CMB-302, -311, -167, -059, CRE-300, CHR-021 (Blind-Fight part) | Behaviour broad | moves |
| 4 | `fs-lines` | CMB-281, GRID-009, SPL-065 | Behaviour narrow | moves |
| 4b | `fs-fog-moves` | SPL-208, CHR-183 (fog, minimum move) | Behaviour narrow | moves |
| 5 | `fs-light` | CHR-019, CHR-183 (darkness part) | NEUTRAL in bright light | equal |
| 5b | `fs-light-sources` | SPL-361, SPL-131 (both narrowed) | NEUTRAL in bright light | equal |
| 6 | `fs-notice` | CMB-182, -183, -228; CMB-303 (narrowed) | Behaviour broad | moves |
| 6b | `fs-hidden-monsters` | AI-049, AI-050, CRE-297 | Behaviour broad | moves |
| 7 | `fs-other-senses` | CRE-308, SPL-131, CRE-012 (narrowed), CRE-292 (blindsight part) | Behaviour narrow | moves |
| 7b | `fs-calls` | | Behaviour narrow | moves |
| 8 | `fs-square-attack` | SPL-171 | Behaviour narrow | moves |
| 8b | `fs-square-click` | CMB-094 (attack half) | Behaviour narrow | moves |
| 9 | `fs-grope` | CMB-303, SPL-329 | Behaviour narrow | moves |
| 10 | `fs-contact` | CMB-028, CHR-190 (narrowed) | Behaviour broad | moves |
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
| 22 | `fs-view-targets` | CMB-094 (narrowed) | NEUTRAL | equal |
| 22b | `fs-log-numbers` | UI-054 (narrowed) | NEUTRAL | equal |
| 22c | `fs-log-rest` | UI-054 (narrowed) | NEUTRAL | equal |
| 22d | `fs-log-names` | | NEUTRAL | equal |
| 23 | `fs-lore` | CHR-190 (narrowed) | Behaviour narrow (first to cut) | moves with `lore=rule` only |
| 24 | `fs-fair` | AI-051, UI-054, CMB-094 | NEUTRAL in open; the default changes | equal |
| 25 | `fs-final` | | Regression | |

**Cut line, in drop order:**

1. Step 23.
2. Step 10. CMB-028 then stays open (sight and the special senses at the start), and the MM's conditional skill bonuses stay unread.
3. The blindsense, tremorsense and light-sensitivity parts of step 7. CRE-308 then keeps tremorsense, and CRE-012 light sensitivity.
4. Step 9. CMB-303 and SPL-329 then stay open, and the AI's only way to find a silent, still foe is to wait.

**Never cut:** every other step. In particular:

- Step 6 cannot go once step 3 is in, nor step 6b before step 6.
- Step 21 cannot go, because an AI that aims bursts at true squares is not fair.
- Steps 16 and 22-22d cannot go, because fair information is to become the default (Q5).

**Safe places to stop:** after step 12 (correct sight, open information), and after step 22d with open information left as the default.

### Stage 1: the rules of sight, the same for both settings

### 1. Senses as data (`fs-senses`)

IDs: the data parts of CRE-308, CRE-292 and CHR-019. NEUTRAL: the new senses have no reader yet, and darkvision and scent keep their readers with the same answers.

Files: new `Character/Stats/CreatureSenses.cs`; `Character/Stats/CharacterStats.cs` (`HasDarkvision`, `DarkvisionRange`, `HasScent`); `Character/Creatures/NPCDatabase*.cs`; `NPCDefinition.Clone` and the templates' `CopyDefinitionFields`; `SkeletonTemplate`, `ZombieTemplate`, `LycanthropeTemplate`, `LycanthropeTemplateBase`; `RaceData.cs`, `RaceDatabase.cs`; `_Core/GameManager.NPCSetup.cs`; the goggles (`WondrousItemFactory`, `Inventory`); the summon builder in `Spell/Resolution/GameManager.SpellCasting.cs`.

1. `SenseRules.TypeDefault` gives each creature type its senses (MM p.305-317). Each stat block states only its exceptions. This closes the 27 darkvision and 60 low-light gaps (F14).
2. Blindsight, blindsense, tremorsense, scent, sightlessness, light sensitivity, smell strength and own Spot DCs by MM entry (R17-R20). `SeesInMagicalDarkness` for baatezu only; the hellcat's entry does not give it. The destrachan is sightless too.
3. `NaturalHiding` for the four monsters of R18. Nothing reads it until step 6b.
4. Races, goggles, items that show the invisible, and templates feed the same record. No sense keeps two sources.
5. `BaseCreatureId` is set for summoned creatures too. Gazes and stench read it already; no summon option has either today, so nothing changes. The suite asserts that.
6. The suite prints the light census of F23, computed from the data. If it differs much from F23, tell the owner, because Q1 was answered on F23's numbers.

Tests: `CreatureSensesTests`: every in-scope creature against its MM line, templates, clones, summons, the census.

TEST BUDGET: static `CreatureTemplateOnceTests`, `NPCTemplateSystemTests`, `NpcSlotReuseTests`, `SummonCreatureEntryTests`, `MirrorImageRulesTests`, `RacialTraitRulesTests`, the new suite; the full set, hash-equal.

### 2. One sight rule (`fs-look`)

PURE. Files: new `Combat/Core/SightRules.cs`; `CharacterController.cs` (`CanVisuallyPerceive`, `GetMissChanceCore`).

1. `Look` reproduces `CanVisuallyPerceive`, its gaps included.
2. `GetMissChanceCore` splits into a visual part, with the options of F10, and the rest. A blinded attacker's 50% stays where it is until step 3. True Strike's exception stays.
3. `CanSee` keeps its body (F9).
4. `SightRulesGoldenTests` keeps a private copy of the old methods and compares old and new over generated cases: every effect, condition and zone, with and without an attacker, melee and ranged, outlined, without darkness. A later step changes a golden row only with its named cause.

TEST BUDGET: static `ConcealmentRulesTests`, `ConcealmentValueTests`, `InvisibilityRulesTests`, `SeeInvisibleRulesTests`, `BlurRulesTests`, `FaerieFireRulesTests`, `GazeRulesTests`, `MirrorImageRulesTests`, the golden suite; the full set, hash-equal.

### 3. Who is seen, and who can be targeted (`fs-seen`)

IDs: closes CMB-078, CMB-258 and SPL-185. Behaviour, *broad*.

Files: `CharacterController.cs`; `Services/AIService.cs`; `AI/LastKnownPositionTracker.cs`; `Combat/Core/ThreatSystem.cs`, `PerceptionRules.cs` and `TouchAttackRules.cs`; `Combat/Maneuvers/SupportActions.cs` and `ChargeCore.cs`; `Spell/Resolution/GameManager.SpellCasting.cs` (`IsValidTargetForSpell`, Hypnotism); `Spell/Casting/SpellCaster.cs`; `AI/AISpellcastingStrategist.cs` (`CanSeeSpellTarget`); `AI/Spellcasting/AiCastChoiceHeuristics.cs`; `_Core/GameManager.cs` and `GameManager.NPCTurns.cs`; `Combat/Special/GazeRules.cs`.

1. Each of the 17 `CanSee` calls gets its own question: does it see the creature, does it know the square, or what is the miss chance. `CanSee` goes.
2. Incorporeal, blinking and displaced creatures are seen, can be targeted and provoke attacks of opportunity (DR16). A spell aimed at one blinking creature now reaches its 50% failure roll (`BlinkCastRules`).
3. A blinded creature, or one with shut eyes, sees nobody. Until steps 8 and 8b a blinded attacker, melee or ranged, keeps today's target list, so it is not left without a target.
   - It still threatens, so it still flanks. But it makes no attack of opportunity (R1).
   - CB 1 built exactly this (the Blinded row keeps `PreventsAoO`; RULES_COVERAGE 4.1, 2026-12-19). This step keeps it when `CanSee` goes.
   - Its own 50% moves into `Look`, and both readers go: the attack core and `TouchAttackRules.MissesByConcealment` (CB 7; `SpellCaster.TouchAttackMissesByConcealment` forwards to it). The AI's `TargetNumbers.TouchNotConcealedChance` reads it too and asks `Look` instead. True Strike and Improved Precise Shot still do not remove it.
4. **Spells** (R14): the caster must see or touch the target, ally or enemy. A touch spell needs touch, not sight. The early returns that skip the test today go (Daze, the Charm, Dominate and Hold spells, Touch of Idiocy, the spells that change a person's shape).
5. A charge needs line of sight to its target at the start of the turn (R15).
6. Invisibility from a ring, an Invisibility Sphere or Mislead counts wherever Invisibility does. Members of a sphere see each other (PHB p.245). An invisible creature cannot use a gaze (R18).

New scenarios: `rules/fs-incorporeal-seen-ui`, `-ai`; `rules/fs-displaced-takes-aoo`; `rules/fs-blind-caster-ui`, `-ai`; `rules/fs-blinded-no-charge-ui`, `-ai`; `rules/fs-unseen-ally-ranged-heal-refused`.

TEST BUDGET:
- scenarios: `rules/*invisib*`, `rules/faerie-fire-*`, `rules/blinded-*`, `rules/charge-*`, `rules/incorporeal-*`, `rules/hide-from-undead-*`, `rules/gaze-*`, `rules/cleave-*`, `rules/mirror-image-*`, `rules/cb-*`, `smoke/*`;
- static: the suites of step 2, plus `AttackLegalityTests`, `BlinkCastRulesTests`, `SpellTargetingServiceTests`, `AIProfileFrameworkTests` (its spell sight checks), `LastKnownPositionTrackerTests`, `FlankingReachRulesTests`, `HypnotismRulesTests`;
- the full set; every moved seed names one of the causes above.

### 3b. Precision, lost Dexterity and Blind-Fight (`fs-precision`)

IDs: closes CMB-302, CMB-311, CMB-167, CMB-059 and CRE-300; closes the Blind-Fight part of CHR-021. Behaviour, *broad*.

Files: `CharacterController.cs` (the attack core, `ShouldDenyTargetDexToAC`, `BlinkDeniesDexToAC`, `IsTargetDeniedDexForSneakAttack`, grapple damage, coup de grace); `Combat/Core/TouchAttackRules.cs` (`UnseenAttacker.Capture`, `ArmorClass`, `MissesByConcealment`); `Combat/Core/AttackCalculator.cs` (`ShouldDenyDexToAC` has no caller in play: delete it or make it forward, with its tests); `Character/Classes/Ranger/RangerRules.cs`; `Character/Feats/FeatManager.cs`.

1. A sneak attack needs a target the attacker sees without concealment (R13). A rogue with See Invisibility may sneak attack an invisible foe (DR26).
2. Favored enemy damage is lost against an incorporeal target, against an invisible one the ranger cannot see (DR26), and while the ranger is blinded by darkness. Plain concealment does not stop it (R13).
3. A creature that cannot see its attacker loses its Dexterity bonus to AC, and so can be sneak attacked, unless it has uncanny dodge, or Blind-Fight in melee (R8, DR25). Neither helps a creature that is itself blinded. Uncanny dodge also keeps the bonus against a blinking attacker, on weapon and touch attacks alike: the two shared predicates feed `UnseenAttacker.Capture` too (CMB-167, which CB 7 widened to touch attacks). The +2 to hit stays with invisibility and Blink (DR13).
4. Blind-Fight rerolls a concealment miss once in melee, with its two exceptions (R8). Every melee touch attack gets the reroll too: spells, trip, grapple, the Death domain touch, Lay on Hands (`TouchAttackRules.MissesByConcealment`, CB 7). The mislabelled die of CMB-059 gets its right name.

New scenarios: `rules/fs-sneak-through-darkness-refused`; `rules/fs-invisible-rogue-sneaks`; `rules/fs-see-invisible-rogue-sneaks`; `rules/fs-blind-fight-reroll-ui`, `-ai`.

TEST BUDGET: static `RangerClassRulesTests`, `FlatFootedRulesTests`, `FlankingReachRulesTests`, `AttackCalculatorTests`, `CriticalDamageRulesTests`, `ConcealmentRulesTests`, `Phase1CombatFeatTests`; `rules/*invisib*`, `rules/*darkness*`, `rules/blinded-*`, `rules/incorporeal-*`, `rules/cb-*`, `smoke/*`; the full set.

### 4. What blocks the view (`fs-lines`)

IDs: closes CMB-281, SPL-065 and GRID-009, which CB 9 left as its line-of-sight half. Behaviour, *narrow*.

Files: `Spell/AreaEffects/PersistentAreaEffect.cs`, the five cloud effects, `DarknessAreaEffect.cs`; `WallOfFireAreaEffect.cs`, `WallOfForceAreaEffect.cs`, `WallOfIceAreaEffect.cs`, `AoESystem.cs`; `SightRules.cs`; `CreatureLineOfEffect.cs` (a touch flag on `IsLineBlocked`, or read only); `Combat/Core/RunRules.cs`.

1. **Line of sight** (R2): any clear line is enough, and a touched blocking square blocks. **Concealment by squares** (R1): one crossed line is enough. These are two functions with CB 9's geometry (the `Space` struct, corner lines on the ground, the middle line aloft) and their own blockers, the zones' `SightEffect` and the opaque walls. `CreatureLineOfEffect.IsLineBlocked` lets a touched edge pass and has no switch for it, which is right for effect and wrong for sight: it gains a flag for a touched square that blocks (R2), or `SightRules` keeps a walk of its own. A Wall of Force hides nothing (`IGazeTransparentBlocker`, as for gazes).
2. Each zone states its `SightEffect`: the clouds of R6, sleet storm, Wall of Fire, magical darkness. The copies of the distance test go. Solid Fog, Stinking Cloud and Sleet Storm stop giving a flat 20% (F12). The run's test (`RunRules.ObscuresSight`, CB 13) reads `SightEffect` instead of its own list.
3. Wall of Fire hides what is behind it. The flat 20% miss chance that CB 9 kept goes.
4. Magical darkness follows DR3. Baatezu ignore it.
5. A charge through fog now lacks sight of its target, even with Freedom of Movement (DR29). `rules/charge-through-solid-fog` pins today's answer: its Freedom of Movement half needs a target in view.
6. The unused wall statics of SPL-065 are deleted.

New scenarios: `rules/fs-fog-between-ui`, `-ai`; `rules/fs-solid-fog-hides`; `rules/fs-sleet-hides-adjacent`; `rules/fs-wall-of-fire-hides`; `rules/fs-darkness-attacker-at-edge`; `rules/fs-flier-above-mist`.

TEST BUDGET: `rules/*darkness*`, `rules/daylight-*`, `rules/wall-of-*`, `rules/*-wall-of-*`, `rules/charge-through-*`, `rules/faerie-fire-*`, `rules/flier-*`, `rules/gaze-*`, `smoke/*`; static `ConcealmentRulesTests`, `Area3DTests`, `AreaControlSpellsTests`, `ConcealmentValueTests`, `MovementLegalityTests`, the golden suite with its named changes; `rules/cb-*`; the full set.

### 4b. Moving in fog (`fs-fog-moves`)

IDs: closes SPL-208; narrows CHR-183. Behaviour, *narrow*.

Files: `Grid/MovementTerrain.cs`, `SquareGridUtils` (`StepCost`); `Services/MovementService.cs`; `Combat/Maneuvers/ChargeCore.cs`; `Spell/AreaEffects/SolidFogAreaEffect.cs`, `Character/Stats/CharacterStats.cs` (`EffectiveSpeedFeet`); `Combat/Actions/ActionIds.cs`, `ActionCatalog.cs`, the legal action set and the move executor (`Combat/Actions/Executors/GameManager.MoveAction.cs`); `UI/Combat/ActionButtonPanel.cs`; `GameManager.CombatActions.cs`; `AIService.cs`.

1. Fog doubles the cost of movement, several hampering conditions multiply, and nobody runs or charges through it (R6). CB 13 already refuses the run (`RunRules.IsSightObscuredAt`), and Solid Fog and Sleet Storm already bar a charge line (`MovementTerrain.ZoneHindersMovement`); the charge refusal is new for the other clouds and for darkness. Blind-Fight halves the loss (R8). A 5-foot step stays possible in ordinary fog (DR22).
2. Solid Fog gets its own rule, which the game lacks: 5 feet of progress whatever the speed, and no 5-foot step in it (R6, DR33). Today it halves the speed (`SolidFogAreaEffect.SpeedMultiplier`, read by `CharacterStats.EffectiveSpeedFeet`; SPL-208). Freedom of Movement lifts that speed and its bar on the 5-foot step, but not fog's doubled cost (DR29).
3. A creature too slow for one square may move 5 feet as a full-round action that provokes (R6). It is a catalog action, so both the player and the AI get it. It cannot cross impassable terrain, and a creature that may not move at all (paralyzed, held) cannot take it (PHB p.163). Without it, a slow creature in fog on bad ground could not move at all.

New scenarios: `rules/fs-fog-slows-ui`, `-ai`; `rules/fs-too-slow-full-round-ui`, `-ai`; `rules/fs-freedom-in-fog`; `rules/fs-five-foot-in-fog`; `rules/fs-blind-fight-fog-speed`; `rules/fs-no-charge-across-fog` (the target in view, the line through fog).

TEST BUDGET: `MovementLegalityTests`, `AerialMovementRulesTests`, `ActionCatalogTests`, `ActionPanelParityTests`; `rules/charge-through-*`, `rules/movement-aoo-withdraw*`, `rules/five-foot-*`, `rules/flier-*`, `rules/cb-*`; the full set.

### 5. Light, and the dark (`fs-light`)

IDs: narrows CHR-019 and CHR-183. NEUTRAL: every fight is bright, so nothing changes in play.

Files: new `Combat/Core/LightField.cs`; `Spell/AreaEffects/LightAgainstDarkness.cs`, `DaylightAreaEffect.cs`; `SightRules.cs`; `Services/MovementService.cs`, `Grid/MovementTerrain.cs`, `Combat/Core/RunRules.cs`; `GazeRules.cs`; the tile tint; `Tests/Scenarios/ScenarioRunner.cs`.

1. The field, its sources (a creature, an item or a square) and its resets between fights. `Look` reads the light at the subject's square (DR1), with the viewer's low-light vision and darkvision.
2. **Blinded by darkness** (R4, DR2). Per pair: miss chance, precision damage, gazes. Per creature: double cost for each dark square entered, no run (`RunRules.IsSightObscuredAt` also counts dark squares), charge, 5-foot step or withdraw, -2 AC and no Dexterity bonus, the skill penalties. Blind-Fight halves the speed loss, as in fog (step 4b).
3. The harness option `light=bright|shadowy|dark`, and a pin a scenario can set. Dark squares get a dim tint.

New scenarios, each pinned to dark: `rules/fs-low-light-doubles`; `rules/fs-darkvision-edge`; `rules/fs-dark-blinds-ui`, `-ai`; `rules/fs-dark-archer-sees-lit-foe`.

TEST BUDGET: `LightFieldTests` (new), `MovementLegalityTests`, `GazeRulesTests`, `ConcealmentRulesTests`; `rules/*darkness*`, `rules/daylight-*`, `rules/movement-aoo-withdraw*`, `rules/five-foot-*`; the full set, hash-equal.

### 5b. Torches and light spells (`fs-light-sources`)

IDs: narrows SPL-361 and SPL-131. NEUTRAL in bright light.

Files: the light spells' registry lines and manifest rows; `ItemData.cs`, `ItemDatabase.cs`, `ItemIDs`; `Grid/SquareCell.cs` (items on the ground).

1. Light, Continual Flame, Dancing Lights, Daylight and the Darkvision spell act on the field or the senses. Their handlers keep the tracked effect and print today's line, or the hashes move.
2. The torch becomes a light source with the radii of PHB Table 9-7 (p.165). The sunrod and the everburning torch get item rows; they have none today.
3. Light sources can be carried, dropped and seen. A light on an invisible creature still shines (R3). Sleet Storm puts out torches (R6). A dropped torch keeps burning (DR18).

New scenarios, pinned to dark: `rules/fs-torch-radius`; `rules/fs-light-spell-ui`, `-ai`; `rules/fs-dropped-torch-burns`.

TEST BUDGET: `LightFieldTests`, `SpellHandlerRegistryTests`, `SpellRoutingGoldenTests`, `AreaRoutingTests`, `SpellBuffDispatchTests` (it pins how Continual Flame and Dancing Lights apply today), `SpellDurationRulesTests`; `rules/ai-no-light-in-combat`, `rules/*darkness*`, `rules/daylight-*`; the full set, hash-equal.

### 6. Noticing the unseen (`fs-notice`)

IDs: closes CMB-182, CMB-183 and CMB-228; narrows CMB-303. Behaviour, *broad*. The hardest step of the batch.

Files: new `Combat/Core/NoticeRules.cs` and `SightRecorder.cs`; `Combat/Core/PerceptionRules.cs`; `AI/LastKnownPositionTracker.cs`; `_Core/GameManager.AttackResolved.cs`, `GameManager.cs` (the vanishing caster), `GameManager.NPCTurns.cs`; `Services/AIService.cs`; `Character/Stats/CharacterStats.cs` (skill checks while blinded).

1. The DCs of R9 over CB's skill totals (CB 10b-10c) and its hearing helpers (`EncounterAwareness.CannotHear`, `InaudibleReason`, `DistanceFeet`, `DistanceDcModifier`). One Listen roll per observer and round, and a Spot roll only on a new chance and only for an invisible foe (DR7). The Listen table serves for every unseen foe (DR21). Against an invisible foe the DMG's -4 and -20 for speed replace the PHB's -5 and -20 on the Move Silently roll that this step adds (DR24); against other unseen foes the PHB's penalties stand. One Move Silently roll per moving creature and round, shared by all listeners. Today's Spot roll against Hide for creatures with See Invisibility goes: they see the invisible.
2. "Something is there" and "it is in that square" are two results. A foe never seen before can be noticed.
3. `SightRecorder`, `NoticeRules` and (step 7b) `CallRules` become the only writers of sightings. The writes inside AI choice code and inside the attack go (F16). On a field where nothing can hide, the recorder notes squares without calling `Look`. A pinpoint lasts until the observer's next turn begins or it learns better, never because the creature left (F8, DR8); `LastKnownPositionTrackerTests` pins the old answer and changes with it.
4. A struck creature learns its attacker's square, or the general area if the reach was over 5 feet, or only a direction from a ranged attack (R12, DR9). A direction is a log line and a presence, never a square. A creature that sees another vanish knows its last square.
5. Penalties: asleep, fascinated, dazzled and blinded creatures (R9, DMG p.300), as far as CB's totals do not carry them; -4 on Search while blinded.
6. Movement that skips `NotifyCharacterMovement` gets the call: teleports, a wall's push, a change of height.

New scenarios: `rules/fs-hear-presence-ui`, `-ai`; `rules/fs-pinpoint-by-20`; `rules/fs-struck-knows-square`; `rules/fs-shot-gives-direction`; `rules/fs-spot-needs-new-chance`; `rules/fs-no-spot-into-fog`.

TEST BUDGET: `NoticeRulesTests` (new), `LastKnownPositionTrackerTests`, `NpcSkillFallbackTests`, `SeeInvisibleRulesTests`, `AIProfileFrameworkTests`; `rules/*invisib*`, `rules/hide-from-undead-*`, `rules/imp-*`, `rules/specials-spawn-*`, `smoke/*`; the full set. Report stalemates before and after.

### 6b. Four hidden monsters, and who may be attacked (`fs-hidden-monsters`)

IDs: closes AI-049, AI-050 and CRE-297. Behaviour, *broad*.

Files: `SightRules.cs`; `Services/AIService.cs`; `Combat/Behaviors/` (charmed, confused); `_Core/GameManager.TurnStart.cs` (`EvaluateTurnCompulsion`), `GameManager.NPCTurns.cs`.

1. The phantom fungus and the invisible stalker are invisible, and Invisibility Purge does not reveal them. The hellcat is invisible in light, and an outline in the dark (DR27). The shadow mastiff has total concealment outside a Daylight spell (R18, DR14). In a lit room all four start unseen.
2. `AiTargetFilter.MayTarget`, taken out of `AIService.SelectBestTarget`'s body, serves the choosers that skip sight, wards and charm today: defensive melee, charmed creatures and the summon's target (`SelectSummonTarget`; it checks wards and charm already). For two others it filters by the senses only: a confused creature, because attacking the nearest creature is forced (DMG p.300), and a swarm, because Sanctuary does not stop its damage (DR28). The damage in a swarm's space stays automatic, concealment or not (MM p.316).
3. A frightened creature stops fleeing once it can neither see nor hear the source. It stays shaken, and flees again if it notices the source while the fear lasts (DMG p.294). A panicked one keeps fleeing (DMG p.301). The book says "sight (or hearing)"; needing both lost is the plan's reading.

New scenarios: `rules/fs-phantom-fungus`; `rules/fs-hellcat-in-light`; `rules/fs-shadow-mastiff-daylight`; `rules/fs-swarm-hunts-by-senses`; `rules/fs-fear-pauses-out-of-sight`.

TEST BUDGET: `NoticeRulesTests`, `CharmPersonRulesTests`, `SwarmImmunityStageTests`, `CauseFearRulesTests`; `rules/sanctuary-*`, `rules/swarm-*`, `rules/charm*`, `rules/confus*`, `rules/*fright*`, `rules/*summon*`, `rules/specials-spawn-*`, `smoke/*`; the full set. Report stalemates before and after.

### 7. The other senses (`fs-other-senses`)

IDs: narrows CRE-308, SPL-131 and CRE-012; closes the blindsight part of CRE-292. Behaviour, *narrow*.

Files: `SightRules.cs`, `NoticeRules.cs`; `AIService.cs`; `Spell/Resolution/GameManager_Spells_Phase2.cs` (True Seeing); the Daylight zone; the condition rules for dazzled.

1. The senses of R17: blindsight, blindsense, tremorsense, scent with its range by strength of smell, and sightless creatures. Incorporeal creatures never have a scent and are silent unless they choose to sound.
2. True Seeing sees through darkness, blur, displacement and invisibility within 120 feet, not through fog. It and the senses that are not sight also beat a displacer beast's miss chance (MM p.67).
3. Light sensitivity and light blindness (R20), inside Daylight only (DR19).
4. The AI's old scent score goes. It reads a condition that nothing applies in play.
5. Inside its blindsight range a creature pays no fog or darkness movement cost and may run and charge through them (R17, MM p.306): the step cost, `RunRules.IsSightObscuredAt` and the charge ask `Look`. A blinded creature inside its blindsight range is not hampered by the blindness either (DMG p.290): `RunRules.StartRefusal` and the Blinded row's half speed spare it. Blindsense does not do this. Scent and tremorsense at the start are step 10's.

New scenarios: `rules/fs-blindsight`; `rules/fs-blindsight-crosses-fog`; `rules/fs-tremorsense-flier`; `rules/fs-wolf-scent`; `rules/fs-grimlock-beyond-40`; `rules/fs-true-seeing-fog`; `rules/fs-orc-in-daylight`.

TEST BUDGET: `NoticeRulesTests`, `MirrorImageRulesTests`, `SeeInvisibleRulesTests`, `CoreConditionRulesTests`, `StenchRulesTests`; `rules/mirror-image-*`, `rules/*invisib*`, `rules/daylight-*`, `rules/stench-*`; the full set.

### 7b. Calling out a square (`fs-calls`)

Behaviour, *narrow*. Files: new `Combat/Core/CallRules.cs`; the turn-end path.

1. `CallRules.AtTurnEnd` (DR12), using `BardicMusicRules.CanHear` and `LanguageDependentRules`. One log line when a call is made, none otherwise.
2. What is called is a square. Numbers are not called out in this batch.
3. In the surprise round an aware creature stops being flat-footed at its own turn (PHB p.133; changed 2026-12-23), so it may call at that turn's end (DR12); the unaware have no turn and stay flat-footed, so they do not. The start warning of CB 22d is not a call: it names no square (DR34).

New scenarios: `rules/fs-call-square-ui`, `-ai`; `rules/fs-call-silenced`; `rules/fs-call-no-language`.

TEST BUDGET: `CallRulesTests` (new), `BardClassRulesTests`; `rules/bard*`, `rules/*invisib*`; the full set.

### 8. Attacking a square: the rules and the AI (`fs-square-attack`)

IDs: closes SPL-171. Behaviour, *narrow*. The player keeps today's target list until step 8b.

Files: `Combat/Core/AttackIntent`, `AttackLegality` (a new `CheckSquare`), `AttackSequence.cs`, `CombatResult.cs`; `_Core/GameManager.AttackCore.cs`, `GameManager.AttackResolved.cs`, `GameManager.NPCTurns.cs` (the miss counter); `Services/CombatFlowService.cs`, `AIService.cs` (the kiter's blind attack); `CharacterController.cs`; `SpellCaster.cs`; the attack executors in `Combat/Actions/Executors/`; `Combat/Core/ReadyRules.cs`, `Combat/Actions/Executors/GameManager.ReadyAction.cs`, `Services/DispelMagicService.cs`; `Combat/Core/FeatAttackRules.cs`. Several of these stop when there is no target creature today.

1. An attack may name a square. Whoever is there is attacked, with its concealment. If nobody is there, the attack is spent.
2. **One text for every miss at an unseen target** (R11, DR11), in both settings: the square and "miss". The attack die and the percentile are both rolled every time, in that order. Today the percentile follows only a hit, and the line names the target and its AC.
3. This replaces the automatic miss and its log line with the true square (F16, F17).
4. **Who picks the square** (DR10). The attacker chooses. Only one that is blinded by darkness and has not pinpointed its foe strikes a random square in reach, or shoots in a random direction. "Pinpointed" here means what the attacker believes: a square learned this round or remembered. If the truth decided, a sudden random strike would tell the player that the foe has left.
5. The AI names the square it believes in. Its rule of giving up after three misses stays as AI tuning, but counts its own attacks at a square instead of reading the log's wording.
6. **Ready** (CB 16-17, DR31): `ReadyRules.MatchesMovement`, `MatchesCast` and `MatchesAttack` fire only for a trigger creature the readier sees or has pinpointed (a cast also when its verbal component is heard). A readied attack at an unseen creature attacks a square the readier chooses, its believed square (R11). A readied counterspell targets the caster, so it needs a caster it can see (PHB p.170, p.175; SPL-171), and identifies the spell only if it sees or hears the verbal or somatic components (PHB p.82), both in `DispelMagicService.TryResolveCounterspell`.
7. **Whirlwind Attack** (CB 19, DR32): `WhirlwindAttackRules.Targets` lists only the opponents the attacker sees or has pinpointed, each attacked with its concealment.

New scenarios: `rules/fs-attack-square-ai`; `rules/fs-attack-empty-same-text`; `rules/fs-dark-random-square`; `rules/fs-ai-gives-up-square`; `rules/fs-ready-ignores-unseen-mover-ui`, `-ai`; `rules/fs-counterspell-needs-components`; `rules/fs-whirlwind-skips-unnoticed`.

TEST BUDGET: `AttackLegalityTests`, `AttackSequenceStepTests`, `LastKnownPositionTrackerTests`, `ConcealmentRulesTests`, `ReadyRulesTests`; `rules/cb-ready*`, `rules/cb-readied-*`, `rules/sla-not-counterspelled`, `rules/*invisib*`, `rules/blinded-*`, `rules/cleave-*`, `rules/ranged-*`, `rules/reach-*`, `rules/shared-square-*`, `rules/flier-*`, `rules/cb-*`; the full set.

### 8b. Attacking a square: the player's click (`fs-square-click`)

IDs: narrows CMB-094. Behaviour, *narrow*.

Files: `GameManager.CombatActions.cs`; `CharacterController.cs` (`CanLocateForRangedAttack`); the square highlight; the harness's `UiTurnDriver`.

1. The player can click any square in reach, or in range for a ranged attack. Known and remembered squares get a simple highlight of their own; step 16 may replace it.
2. A character that is blinded by darkness may click only a square where it believes a pinpointed foe stands. Any other click strikes a random square in reach, or at range shoots in a random direction at the closest creature that way, and the highlight says so (DR10, DMG p.302). This is step 8's rule for the AI, foe by foe.
3. The rule "a blinded attacker keeps today's target list" (step 3) ends here for the player. For the AI it ended at step 8.

New scenarios: `rules/fs-attack-square-ui`; `rules/fs-dark-random-square-ui`.

TEST BUDGET: `AttackLegalityTests`, `ActionPanelParityTests`; `rules/*invisib*`, `rules/blinded-*`, `rules/*-ui`; the full set.

### 9. Groping, a second look, and rays at a square (`fs-grope`)

IDs: closes CMB-303 and SPL-329. Behaviour, *narrow*.

Files: `Combat/Actions/ActionIds.cs`, `ActionCatalog.cs`, the legal action set and new executors; `UI/Combat/CombatUI.cs`, `ActionButtonPanel.cs`, `_Core/SceneBootstrap.cs`; `AIService.cs`, `AI/AISpellcastingStrategist.cs` (`CanSeeSpellTarget`); `GameManager.SpellCasting.cs`; the cast core's target test.

1. Grope (R12): a standard action, a button for the player, and an AI choice when it knows a foe is near and has nothing better.
2. Look or listen again (R10): a move action that rolls Spot or Listen once more. For both sides. Drop this half first if the step is too large.
3. Rays may name a square (R14). A caster that is blinded by darkness and has not pinpointed its foe fires in a random direction (R4).

New scenarios: `rules/fs-grope-ui`, `-ai`; `rules/fs-look-again-ui`, `-ai`; `rules/fs-ray-at-square`.

TEST BUDGET: `ActionCatalogTests`, `ActionPanelParityTests`, `SpellTargetingServiceTests`; `rules/*invisib*`, `rules/ai-ranged-touch-natural-one`, `rules/cast-pair-*`, `rules/ui-touch-miss-holds-charge`, `rules/held-charge-*`, `rules/cb-*`; the full set.

### 10. The battle start: senses, Spot against Hide, conditional bonuses (`fs-contact`)

IDs: closes CMB-028; narrows CHR-190. Behaviour, *broad*: creatures with scent are common, so awareness and surprise rounds change in many soak battles. CB's D8 and CMB-028 assign this here. Built on CB 22b-22d as closed (see "The battle start under combat basics' shared rule").

Files: `Combat/Core/EncounterAwareness.cs` (`Decide`, its hive-mind step, `ShareWithinSides`, `FirstAwareAlly`); `_Core/GameManager.cs` (`StartCombat`, `DecideBattleStartAwareness`); `SightRules.cs` (`Hidden`); `NoticeRules.cs`; `Character/Skills/NpcSkillRules.cs` (`ConditionalBonusesFor`, `ConditionalLedgerSource`); `Character/Stats/CharacterStats.cs` (`ConditionalSkillBonuses`, `GetSkillBonus`).

1. **Scent and tremorsense at the start** (DR30). A creature whose scent or tremorsense reaches an opponent at the start layout is aware of it, with no check. Blindsight and blindsense need line of effect, which the out-of-sight approach does not give, so like sight they add no awareness at contact. `EncounterAwareness.Decide` gets a new `AwarenessReason` for each sense (on `AwarenessEntry.Reason`, kept in `OwnReason`), and its log line names the sense. A creature aware by its scent or tremorsense warns its side like a hearer (DR34): `ShareWithinSides` (through `FirstAwareAlly`) and the hive mind accept any reason from the creature's own senses, not only `AwarenessReason.Heard`. An unconscious creature notices nothing by either sense. A wolf is then aware of every foe within 30 feet, more for a strong smell, and so is its whole pack.
2. **Spot against Hide at contact.** A creature with cover (not soft cover) or concealment from an observer at the start rolls Hide against that observer's Spot, with -1 per 10 feet (R19). Success: the observer does not see it when the fight begins. Under CB's rule this decides who is seen, not who is aware: awareness was settled before contact, by hearing and item 1's senses, and shared within each side (CB D6, 22d). Sight at contact adds no awareness, so nothing is shared; a square seen at contact reaches allies only by a call (DR12), an aware creature's surprise-round turn at the earliest. CMB-028's fix puts Spot into awareness; the step records in RULES_COVERAGE 4.1 that under D6 sight gives no awareness at contact (PHB p.137's armory example, a spotting at contact with no time to warn, stays reachable only by a scripted list, as CB 22d recorded), then closes the entry.
   - It rolls Hide again when it moves (-5 above half speed) and when it attacks, runs or charges (-20), against a new Spot roll (PHB p.76).
   - It is seen at once when it has neither cover nor concealment from that observer.
3. **The MM's conditional skill bonuses** (CB 10b-10c). A skill check that knows its setting adds each bonus on `CharacterStats.ConditionalSkillBonuses` whose condition holds, under `NpcSkillRules.ConditionalLedgerSource`. It serves this step's Hide and Spot rolls, step 6's Listen, Spot and Move Silently rolls, and the Move Silently and Listen checks of `EncounterAwareness`. The conditions (`SkillBonusConditions`):
   - always true: `Underground`, `MountainsOrUnderground`, `RockyOrUnderground` and `RockyArea`, because every random fight is a DMG dungeon encounter (the reading CB recorded in the batch 17 outline, 2026-12-19, for the grimlock's Hide, MM p.140, and in RULES_COVERAGE 4.1 reading (4) for the grick's, MM p.139);
   - from step 5's light at the creature's square: `BrightLight` and `ShadowyIllumination` (with every fight lit, a shadow's -4 on Hide in bright light always applies, MM p.222);
   - from the creature itself: `InFlight` (batch 16's altitude); from the map: `StoneBackground` for a creature next to a wall square (the gargoyle, MM p.113; a delegated reading the step records);
   - false until the game models them, each listed in RULES_COVERAGE 4.1: `TallGrassOrUndergrowth`, `NaturalSetting`, `Foliage`, `InWater`, `InLair`, `UsingOwnWebs`, `ChameleonPower`, and `WolfForm` and `CanineForm` (no Change Shape is modelled for the barghest or the hound archon).
4. A monster with its own Spot DC uses it. Gelatinous cube and gray ooze: until the observer has noticed them, also when they move. Gargoyle: until it moves or attacks.
5. If nobody qualifies for item 2, no die is rolled and no line printed. In a lit open field only the monsters of item 4 do.

New scenarios: `rules/fs-start-hidden-goblins` (pinned to shadowy light); `rules/fs-start-bright-no-roll`; `rules/fs-start-gelatinous-cube`; `rules/fs-start-scent-aware-ui`, `-ai`; `rules/fs-start-scent-warns-side` (a wolf's scent makes its pack aware, an unconscious packmate excepted); `rules/fs-start-grimlock-underground`.

TEST BUDGET: `EncounterAwarenessTests`, `MmSkillTotalsTests`, `NoticeRulesTests`; `rules/cb-awareness-*`, `rules/cb-surprise*`, `rules/cb-goblin-skills-from-mm`, `rules/engulf-*`; the full set. `EncounterAwarenessTests` gains a warner aware by scent. Report the surprise-round counts before (CB 23: 21, 19 and 18) and after.

### 12. Midpoint regression (`fs-midpoint`)

Kind: regression, on a clean tree. Static edit and Play passes; `rules/*` 1-5; `smoke/*`; the three soaks; the `group=pair` flier run; AI-080's legal-set counts; decision time. Also report stalemates, and the share of rounds in which one side knows no foe's square.

It blocks stage 2. A safe place to stop.

### Stage 2: knowledge

From here only step 23 may move a hash under open information. `rules/*invisib*` and `rules/faerie-fire-*` are the guards: they fail first if open information starts to find invisible creatures (F8).

### 13. The provider learns to answer (`fs-seam`)

PURE. Files: `AI/Knowledge/KnowledgeService.cs`; new `SubjectNumbers.cs`; `AI/Valuation/TargetNumbers.cs`; `Tests/AI/OmniscienceLintTests.cs`, `KnowledgeFactsTests.cs` (its stub provider).

1. The interface gets `Roster`, `Where` and `Numbers`. The omniscient provider answers with the truth, and the roster keeps today's list and order, because ties go to the first best.
2. The bodies of `TargetNumbers` move unchanged into `TrueNumbers`. The old signatures stay and forward, so no caller changes. `BelievedSquareOf`, `LocatesTruly` and `BelievedElevationOf` stay as they are (F8).
3. The lint widens (Nets, 1). Its tables start at today's counts.

TEST BUDGET: `OmniscienceLintTests`, `KnowledgeFactsTests`, `AttackValueTests`, `ConcealmentValueTests`, `AreaAimSearchTests`; the full set, hash-equal.

### 13b. Every number has an observer (`fs-observer`)

IDs: closes AI-092. PURE. Wide but mechanical.

Files: `TargetNumbers.cs` and its 14 calling files; `AttackValue.cs`, `TurnOptionValue.cs`; new `AI/Debug/TruthProbe.cs`.

1. The members of `TargetNumbers` take the observer first: 143 calls at ee55bdb1, plus the test calls. This can be done member by member.
2. A foe seen as an *attacker* also goes through its numbers (AI-092).
3. `TruthProbe`, with its harness option `probe=on`, prints the first work list for steps 17-21.

TEST BUDGET: the suites of step 13, plus `ManeuverOddsTests`, `BreathValueTests`, `AiSpellScaleTests`, `AerialAiTests`; the full set, hash-equal.

### 14. Memory and witnesses (`fs-memory`)

PURE: nothing reads the memory yet.

Files: new `AI/Knowledge/CreatureMemory.cs` and `Combat/Core/OutcomeRecorder.cs`; `CharacterController.cs`; `Character/Stats/CharacterStats.cs` (`ApplyIncomingDamage`); `SaveRollRules.cs`; the spell resistance roll; the cast core's `FinishCast`; the spawn and slot resets.

1. Every creature put into a slot gets a running number (`EncounterEntityId`), so a reused slot is a new creature. Its memory is cleared by both slot resets (CRE-046) and between fights.
2. The recorder notes attack results, damage that was reduced or ignored, spell resistance, and spells that went off, for the creatures that see the subject. It rolls no die, prints no line, and no rule reads it. It wraps `ApplyIncomingDamage` from outside, because that method returns early in three places.
3. Saves follow R22: the caster of a spell at one target learns that it failed; after an area it does not learn who saved.
4. The existing `DamageMemory` (who hurt me) stays; `CreatureMemory` reads it.

TEST BUDGET: `CreatureMemoryTests` (new), `NpcSlotReuseTests`, `DamagePacketRulesTests`, `SaveRollRulesTests`; `rules/slot-reuse-*`; the full set, hash-equal, with wall time compared.

### 15. One decision, one set of answers (`fs-frame`)

PURE. Files: new `AI/Debug/AiDecision.cs`; the 39 timing scopes; the choices of F4 that have none.

1. `AiDecision.Open` keeps one decision's answers, so an option list asks once. Scopes opened inside another share the outermost one's answers. It works with the timer off, so release builds have it too.
2. The choices that have no scope today get one. `AiDecisionTimer.Timed`, which runs across casts, keeps no answers.
3. The frame check (Nets, 5), run under `probe=on`.

TEST BUDGET: `AiDecisionTimerTests`, `AiDecisionTraceTests`, `AiBlendPassThroughTests`; the full set, hash-equal, with the frame check clean.

### 15b. The fair provider (`fs-provider`)

NEUTRAL: the option exists, and the default stays open. Builds Q2's answer.

Files: new `PerceivedKnowledgeProvider.cs`, `EstimateTable.cs`, `ConditionVisibility.cs`; `GameSettings.cs`; `AIService.Initialize` and `Cleanup`; `ScenarioRunner.cs`; `StaticSuiteRunner.cs`; new `Tests/AI/FairTwinTests.cs`.

1. The provider of "What `Where` answers" and the fact table. It writes nothing.
2. Intelligence tiers filter the view (DC8): an animal does not weigh armor, and only Intelligence 8 or more uses AC bounds.
3. The setting and the harness option `info=open|sight|fair|pair`. `sight` uses perceived squares with true numbers, so a problem can be traced to one half. The harness and the static suite runner pin `open` unless told otherwise.
4. Two places fall back to the truth when they have no view (`AIService`, `AiManeuverChooser`). They become "no view, no term".
5. The decision trace says where each square and number came from: seen, heard, told, remembered, estimated.

Tests: `PerceivedProviderTests`, `EstimateTests`; the pair run over scenarios in which every actor is scripted (Nets, 6).

TEST BUDGET: the new suites, `AiDecisionTraceTests`, `ConsiderationTests`, `PersonalityBlendTests`; the full set, hash-equal; one run of `smoke/*` at seed 1 with `info=fair`, which must raise no exception, because the owner can switch fair information on from step 16.

### 16. The party's map (`fs-view-board`)

IDs: narrows UI-054. NEUTRAL. Builds Q3's answer. **The first step where the owner can switch fair information on.**

Files: new `UI/Presentation/PartyView.cs`; `PresentationBeat.cs`, `TokenView.cs`, `ElevationBadge`, `StatusEffectIndicator`; `CharacterHoverTooltipUI.cs`, `CharacterInfoPanel`, the NPC panels; `Services/TurnService.cs` (the initiative strip); `_Core/SceneBootstrap.cs`, `Utilities/DebugCommands.cs`.

1. The screen table above, captured when the rules run.
2. The tooltip and panels ask `PartyView` before they read the square's occupant.
3. The button and Ctrl+L. Until step 24 the label says "preview", because the AI still knows more than it should.

TEST BUDGET: `PartyViewTests` (new), `CombatPresentationTests`, `TokenViewTests`, `TokenPictureElevationTests`, `PresentationHoldTests`, `PlaybackSchedulerTests`; the full set and `group=pair` over `smoke/*`, hash-equal. The look is the owner's check in Play mode.

### 17. Who is there (`fs-roster`)

PURE under open information. Files: `_Core/GameManager.cs` and the 41 files that call `GetAllCharactersForAI`; the files of F4's table; `Combat/Behaviors/FlightRules.cs`.

1. `GetAllCharactersForAI` goes, so the compiler stops at each of the 92 calls (and six in the tests), combat basics' new AI choices among them (`AiReadyChoice`, `AiFeatAttackChoice`, `AiMoveAttackMoveChoice`). Each becomes "everyone, because this is a rule" or "those this creature knows". The list of decisions goes into the commit body.
2. **The choices that take the list another way (F4, sixteen known) are converted by hand.** The compiler does not stop at them. First grep every `GetAllCharacters()` and `Combat_GetAllCharacters()` call, about 105 outside the tests at ee55bdb1, and write "rule" or "choice" beside each.
3. `RulesRoster` serves the flanking and threat tests used inside AI estimates.

New scenario, pinned to fair: `rules/fs-ai-loses-invisible-pc`.

TEST BUDGET: `OmniscienceLintTests`, `TeamUtilityTests`, `FlankingReachRulesTests`, `BardClassRulesTests`; `rules/cleave-*`, `rules/*fright*`, `rules/*summon*`, `rules/rage-*`, `rules/improved-grab-*`, `rules/pin-*`, `rules/*wild-shape*`, `rules/*lay-on-hands*`, `rules/bard-*`, `rules/turn-undead-*`, `rules/sphere-directed-*`; the full set, hash-equal.

### 17b. The first fair fights (`fs-first-fair`)

NEUTRAL under open information. The first time the whole AI runs on what it knows.

1. Run the fair third of the three soaks and smoke with `info=sight`, then `info=fair`.
2. Fix every exception, every action at an unknown creature and every AI turn that does nothing because it has no view. No tuning.
3. Record outcomes, rounds and stalemates as the first fair baseline.

TEST BUDGET: the twin and provider suites; the full set, hash-equal; the fair third.

### 18. Where to go (`fs-moves`)

IDs: narrows AI-051 (closed at step 24). PURE under open information.

Files: `AIService.EvaluateMovementOptions` and its 16 calls in 3 files; `AI/AIProfile.cs`; `AI/AiHeightChoice.cs`, `AiOutOfReach.cs`, `AiAttackGuard.cs`; `GameManager.NPCTurns.cs`; `Spell/Resolution/GameManager.CastDeciders.cs`; `Combat/Behaviors/` (frightened, suggested).

1. Movement scoring asks `Where` once, before its loop over squares. Threat and flank terms count only for a creature it sees.
2. The price of a path counts opportunity attacks only from creatures it sees. `MovementService.FindPath` reports them all, for the rules; the places where the AI reads `ProvokesAoOs` and `ProvokedAoOs` (about seven in `AIService`, one in `AIProfile`, a caster's walk to its touch target in `GameManager.CastDeciders`, the frightened and the suggested creature) filter them first. An unknown threat still strikes when the creature moves.
3. The attack guard asks about the believed square when the target is not seen.
4. Where a routine walks to the target's true square today, it walks to the believed one. The search itself is already fair and stays (F8).

Twins: an unseen rogue here or there. New scenarios, pinned to fair: `rules/fs-ai-goes-to-last-square`; `rules/fs-ai-no-flank-on-unseen`; `rules/fs-ai-walks-past-unseen`.

TEST BUDGET: `MovementLegalityTests`, `AerialAiTests`, `AerialMovementRulesTests`, `FairTwinTests`; `rules/flier-*`, `rules/ranged-*`, `rules/*charge*`; the full set, hash-equal; the fair third.

### 19. Whom to fight (`fs-numbers-targets`)

PURE under open information.

Files: `AI/AIProfile.cs`, the 10 `ScoreTarget` overrides in `AI/Profiles/`, `AI/Custom/CustomAIExample.cs`; `AIService.cs` (target priority, `CalculateThreat`); the choices of F4 that call `ScoreTarget` (the summon, the adaptive full attack, Cleave).

1. Hit points, AC and saves come from the provider's `Numbers`; class and caster status from what was seen; conditions through `ConditionVisibility`.
2. The score for an unrolled ward (Sanctuary) applies only once the creature has seen a save against it.
3. A paladin's smite goes by what it saw of the target, not the target's alignment.
4. The recipe "Write a fair scorer".

Twins: hit points, AC, class, a feat. New scenarios, pinned to fair: `rules/fs-ai-picks-without-hp`; `rules/fs-ai-learns-ac`.

TEST BUDGET: `AIProfileFrameworkTests`, `ManeuverChooserTests`, `PersonalityBlendTests`, `FairTwinTests`; `rules/sanctuary-*`, `rules/ai-*`, `rules/ranged-behaviour-*`, `rules/caster-archetype-*`; the full set, hash-equal; the fair third.

### 20. Which spell (`fs-numbers-spells`)

IDs: closes AI-011. PURE under open information.

Files: `AI/AISpellcastingStrategist.cs`; `AI/Valuation/SpellValue.cs`.

1. The strategist's direct reads of saves, resistances, immunities and class.
2. An immunity, a language or a spell resistance that the creature does not know costs it the spell once. Then it remembers, as far as R22 lets it notice.
3. The strategist's own stores that nothing fills (`RegisterPlan`, `RecordIneffectiveDamage`, `RecordSpellSaveSuccess`) are deleted; `CreatureMemory` takes their place.
4. `GetEnemyTypeScore` and the test that finds it by reflection change together.

Twins: a Will bonus, fire immunity, spell resistance, language. New scenario, pinned to fair: `rules/fs-ai-fireball-immune-once`.

TEST BUDGET: `AiSpellScaleTests`, `SwarmImmunityStageTests`, `NpcSpellLoadoutTests`, `AdeptCastingTests`, `AiSpellLikeCandidatesTests`, `KnowledgeFactsTests`, `FairTwinTests`; `rules/caster-*`, `rules/npc-*`; the caster soak first, then the full set, hash-equal; the fair third.

### 20b. Maneuvers, breath, gaze and sound (`fs-numbers-maneuvers`)

PURE under open information.

Files: `AI/Valuation/` (`BreathValue`, `ManeuverOdds`, `TurnOptionValue`); `AI/Maneuvers`; the gaze and sonic values.

1. Maneuver odds use the estimate of the target's size, strength and grapple, not its true modifier.
2. Breath, gaze and sonic values use estimated saves and known immunities.

Twins: a grapple modifier, evasion, gaze immunity.

TEST BUDGET: `ManeuverOddsTests`, `ManeuverChooserTests`, `BreathValueTests`, `GazeRulesTests`, `FairTwinTests`; `rules/*breath*`, `rules/dragon-*`, `rules/gaze-*`; the specials soak first, then the full set, hash-equal; the fair third.

### 21. Where to aim (`fs-areas`)

PURE under open information.

Files: `AI/Spellcasting/AreaAimSearch.cs`; `AI/Valuation/BreathValue.cs` (`AimFrom`); `AoESystem`; `AI/Consumables/AiConsumableChooser.cs`; the Alter Self choice.

1. Bursts, cones and lines are scored on believed squares, for harmful and helpful spells alike. Under fair information `BelievedSquareOf` and `BelievedElevationOf` ask `Where`, for allies too; today they know every ally's true square.
2. A breath is fired along the aim that was chosen, not re-aimed at a true square.
3. The cached board key uses what the observer knows.

Twins: an unseen creature inside a burst. New scenario, pinned to fair: `rules/fs-ai-burst-at-believed-square`.

TEST BUDGET: `AreaAimSearchTests`, `BreathValueTests`, `BreathModeTests`, `AiConsumableChooserTests`, `AlterSelfRulesTests`, `FairTwinTests`; `rules/ai-area-*`, `rules/area-*`, `rules/*breath*`, `rules/*potion*`, `rules/faerie-fire-*`; the caster and specials soaks, then the full set, hash-equal; the fair third.

### 22. What the player can pick (`fs-view-targets`)

IDs: narrows CMB-094. NEUTRAL.

Files: `GameManager.CombatActions.cs`; the spell target list; the area, path and opportunity-attack previews.

1. Highlights, target lists and previews show what the acting character knows.
2. The opportunity-attack warning names only threats it knows. An unknown threat still strikes.

TEST BUDGET: `PartyViewTests`, `SpellTargetingServiceTests`, `ActionPanelParityTests`; `rules/*-ui`, `smoke/*`; the full set and `group=pair`, hash-equal; the fair third.

### 22b. Numbers in the log: attacks and damage (`fs-log-numbers`)

IDs: narrows UI-054. NEUTRAL. Builds Q4's answer.

Files: new `UI/Combat/PartyLog.cs`; `CombatUI.cs`; `CombatResult.cs`; `GameManager.Damage.cs`, `GameManager.CombatActions.cs`.

1. List every line that prints an AC, a save bonus, spell resistance, a resistance or hit points (F19), and say for each: hidden, shown or never reached. The list goes into the commit and is the work list of step 22c.
2. `PartyLog.Filter`, after the harness hook. Both settings remove the link tags before the line is drawn, and keep every other tag.
3. Tag the attack and damage lines at the place that formats them: every line formatted in `CombatResult` or `GameManager.Damage.cs`, spell damage and its resistance notes included. Most pass through a few helpers.

TEST BUDGET: `PartyLogTests` (new: under open information the drawn line equals today's string, colours included), `CombatPresentationTests`, `CombatLogHelperTests`, and the suites that read such text (`CriticalDamageRulesTests`, `MirrorImageRulesTests`, `UnarmedDamageModeTests`, `WeaponDamageModifierTests`, `GrappleDamageRulesTests`); the full set and `group=pair`, hash-equal; the fair third.

### 22c. Numbers in the log: everything else (`fs-log-rest`)

IDs: narrows UI-054. NEUTRAL.

Files: `SpellResult.cs` and every other file on the list of step 22b.

1. Tag the remaining lines: spells (their damage aside, step 22b), saves, resistances outside a damage line, maneuvers, areas, special abilities.
2. Tick off the list. A line that stays untagged says why.

TEST BUDGET: `PartyLogTests`, `AreaDamageOneRollTests`, `CastCoreStageOrderTests`; the full set and `group=pair`, hash-equal; the fair third.

### 22d. Names in the log (`fs-log-names`)

NEUTRAL.

1. The main lines (attacks, spells, damage, conditions, movement) tag the names they print. Unseen ones become "something".
2. For untagged lines the filter replaces a name only when no creature the party sees has it, longest name first.
3. Count what is left: run the fair third with a check that reports each drawn line that names an unseen creature. File what remains.

TEST BUDGET: `PartyLogTests` (every in-scope name, names inside names, two creatures with one name), `CombatPresentationTests`; the full set and `group=pair`, hash-equal; the fair third.

### 23. Knowing what you face (`fs-lore`), first to be cut

IDs: narrows CHR-190. Behaviour, *narrow*.

Files: new `Combat/Core/CreatureLoreRules.cs`; CB 16's Spellcraft check; `CreatureMemory.cs`.

1. On first clear sight of a kind of creature, a character with the Knowledge skill for its type rolls once (R21, DR17). What it learns goes into its memory and, for the party, the tooltip.
2. Spellcraft names a spell as it is cast, if the words or gestures are heard or seen; or after one's own save against a spell aimed at oneself. It is the same roll as CB 16's, never a second one.
3. Both settings roll (DC3). The harness option `lore=off|rule` keeps older scenarios still; smoke and the soaks use `rule`.

New scenarios: `rules/fs-lore-troll-ui`, `-ai`; `rules/fs-spellcraft-names`.

TEST BUDGET: `CreatureLoreTests` (new), `NpcSkillFallbackTests`, `CounterspellRulesTests`; `rules/cb-read*`, `smoke/*`; the full set: with `lore=off` equal, with `lore=rule` moved at one named line.

### 24. Fair fights, measured and tuned (`fs-fair`)

IDs: closes AI-051, UI-054 and CMB-094, if the limits hold and the default changes. NEUTRAL under open information. Builds Q5's answer.

1. Smoke and the three soaks, all seeds, fair against open.
2. **Limits:** no failure and no action at an unknown creature; at most 2 more stalemates per soak; average rounds within 20%; party wins within 10 percentage points; decision time within budget. The numbers are a first guess. If a limit fails after tuning, the step reports and asks; it does not change the default.
3. Tune only `EstimateTable` and the search.
4. If the limits hold: fair becomes the game's default and "preview" goes. The harness and the static runner keep pinning `open`; smoke and the soaks get a fair run of their own from here on.

TEST BUDGET: static edit and Play passes; `rules/*` 1-5, open; `smoke/*` and the three soaks in both settings; the pair run.

### 25. Final full regression (`fs-final`)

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
| 3 | incorporeal, displaced and blinking creatures; the blinded; casters aiming at allies they cannot see | moves (shadow, wraith rows) | moves | moves (allip) |
| 3b | rogues and rangers; targets of unseen attackers; Blind-Fight holders | moves | moves | moves |
| 4 | creatures near fog, sleet, darkness or a Wall of Fire | equal expected | moves where a loadout has one | moves (darkness users) |
| 4b | creatures that move in fog, or are too slow for one square | equal expected | moves where a loadout has fog | small moves |
| 5, 5b | nobody in bright light | equal | equal | equal |
| 6 | anyone facing an unseen foe | moves | moves (Invisibility) | moves (imp) |
| 6b | the four hidden monsters and their foes; swarms, charmed, confused and frightened creatures | moves | small moves | moves (shadow mastiffs) |
| 7 | scent, blindsight and tremorsense bearers; orcs and kobolds in Daylight | small moves | small moves | moves |
| 7b | allies of a creature that knows an unseen square | small moves | small moves | moves |
| 8 | attackers of unseen foes; readied actions and whirlwind attacks near an unseen creature | moves | moves | moves |
| 8b | the player's clicks | equal expected | equal expected | equal expected |
| 9 | creatures with an unseen foe near and nothing better to do | small moves | small moves | small moves |
| 10 | fights that start with cover, concealment, a cube, an ooze, a gargoyle, or a creature whose scent or tremorsense reaches a foe (its whole side is aware, so surprise rounds come and go both ways) | moves | moves | moves |
| 13-22d | nobody under open information; every AI creature and the player's screen under fair | equal | equal | equal |
| 23 | creatures with Knowledge or Spellcraft (`lore=rule`) | moves | moves | moves |
| 24 | the game's default setting | open equal | open equal | open equal |

What a player will notice after stage 1: rogues cannot sneak attack through darkness; shadows and wraiths can be targeted by spells; fog hides things and slows you; an invisible foe is a sound, then a square, then a guess; shadow mastiffs and hellcats are much nastier. After step 24: enemy numbers are gone from the screen, and enemies chase the place where they last saw you.

### Issue ledger

- **Closed:**
  - CMB-078, CMB-258, SPL-185 (3); CMB-059, CMB-167, CMB-302, CMB-311, CRE-300 (3b); CMB-281, GRID-009, SPL-065 (4);
  - CMB-182, CMB-183, CMB-228 (6); AI-049, AI-050, CRE-297 (6b); CMB-303, SPL-329 (9); CMB-028 (10); SPL-208 (4b); SPL-171 (8);
  - AI-092 (13b); AI-011 (20); AI-051, UI-054, CMB-094 (24).
- **Narrowed (the part that stays open):**

  | Issue | What stays open |
  |---|---|
  | CHR-021 (3b) | every feat but Blind-Fight |
  | CHR-183 (4b, 5) | obstacles, lifting |
  | CHR-019 (1, 5) | the racial traits that are not senses |
  | SPL-361 (5b) | covering a light or darkness object, countering a spell through its object, zones that do not move with their object |
  | CRE-308 (1, 7) | wind, the direction of a scent as a move action, tracking, masked odors |
  | CRE-292 (1, 7) | faster recovery of ability damage with full rest, and giving orders under a charm or a compulsion |
  | SPL-131 (5b, 7) | every spell in it but Continual Flame, Dancing Lights and True Seeing; True Seeing against illusions and polymorph |
  | CRE-012 (7) | every ability in it but light sensitivity |
  | CHR-190 (10, 23) | Hide in a fight and the other skills |

- **Left on purpose:** SPL-166 (Silence as an area), CHR-067 (batch 19), CMB-282 (combat basics narrowed it to the coup de grace on a totally concealed target; see "Deferred"), AI-105 (Faerie Fire's height aim, which changes open play), and CRE-296, which has no sight part left.
- **To file** (each at the step that meets it): the items under "Deferred" without an ID; the bombardier beetle's exact-id test (`AIService` and `GameManager.AttackedReactions`), which misses summoned and templated beetles; any MM sense fault step 1 finds; name leaks left by step 22d.

All listed IDs exist at a786226c. Next free there: CMB-327, AI-113, UI-063, CRE-337, SPL-368, CHR-194, GRID-038, TST-062.

### Documents to change

Each at the step that makes the old sentence wrong, the rest at step 25.

- `docs/designs/action_catalog_batch13.md`, `personalities_batch14.md`, `mm_specials_batch16.md`, `npc_spellcasting_batch15.md`: their batch 17 outlines get a pointer to this plan. "Batch 17 swaps the provider" becomes "adds a second provider, chosen by a setting". "Rules mode" is now called fair information.
- `docs/designs/enemy_ai_knowledge_and_personalities.md`: Increment 2 is this plan; Phase 4 (monster knowledge rolls, intel between fights) stays in batch 19.
- `docs/systems/AI.md`: the attack guard, `TargetNumbers`, the provider, the tiers, and section 8.8 "Perception and wards".
- `docs/systems/RULES_COVERAGE.md`: 3.2's three sense and light rows. In 4.1, the rows on withdraw, the Listen check that shares a die, fascination, Inspire Competence's skill list, Sound Burst's known Silence, Cleave, Hide from Undead, the attack guard, the maneuver odds, darkness concealment, gazes, and sight auras.
- `docs/ARCHITECTURE.md`, `docs/architecture/ai-encounters-ui.md`, `docs/systems/PC_NPC_PARITY.md`, `docs/systems/tactics/README.md`.
- Code comments that say "until batch 17": `AISpellcastingStrategist`, `AiAttackGuard`, `CognitionTier`, `KnowledgeLegacyAttribute`, `KnowledgeService`, `ManeuverOdds`, `TargetNumbers`, `AIService`, and one assertion text in `KnowledgeFactsTests`.

## Size

37 steps: 34 build steps that are not first to be cut (steps 9, 10 and parts of 7 can still go, see the cut line), step 23, which is, and two full regressions. The numbers run from 1 to 25 without 11, plus thirteen "b", "c" and "d" parts. Stage 1 has 16 of the firm steps, stage 2 has 18.

The largest left are step 3 (17 calls, 14 files), step 4 (the zones), step 6 (noticing), step 13b (143 calls), step 17 (about 105 decisions) and steps 22b and 22c (together about 340 lines in more than 90 files). Split one further if its agent finds it too long.

**Estimate: 42-50% of a week's usage on Opus by the rate of the combat basics plan** (25 build steps, 30-36%), step 23 included. The regressions (steps 12 and 25) and step 24's runs in both settings come on top, as combat basics' regressions did on its figure; once combat basics records its measured usage, use that instead of its estimated rate. **That rate is probably too low here, so plan for more than half a week.** Most steps of this batch run the full set and explain every moved seed, which combat basics does only in its two regressions. Measure after step 3b and correct the figure. This is an estimate, not a measurement. Stage 1 alone is a little under half of it.

If that is too much, the cheapest saving is in the tests: let PURE and narrow steps run `rules/*`, `smoke/*` and soak seeds 1-10, and run all three soaks at steps 3b, 6b, 10, 15b, 17b and 21 besides 12, 24 and 25. The price is that a moved seed may have several causes.

## Risks

- **Fairness rests on discipline (DC1).** New AI code can read the truth and still compile. Mitigation: the nets, which must exist before step 17.
- **Steps 6 and 6b can stall fights.** They change what every side remembers and hide four monsters. Mitigation: the ways to find them land first; stalemates are compared at both steps.
- **The hidden monsters may be too strong.** A hellcat or a pair of shadow mastiffs keeps a 50% miss chance through a whole lit fight. That is the rule. Mitigation: report wins and rounds for those rows at step 6b; the owner can still take a row out of the tables.
- **Fair enemies may play worse, or search forever.** The first evidence comes at step 17b. Mitigation: the fair third from then on; `info=sight` separates position faults from number faults; step 24's limits; open information stays.
- **A cached answer can go stale** if a decision changes state while it runs. `SelectBestTarget` writes sightings inside its scope until step 6, and the other 38 scopes were not checked. Mitigation: the frame check at step 15.
- **The log leaks by default.** Only marked lines hide numbers. Mitigation: the list in step 22b, the count in step 22d, and an issue for any leak found later.
- **Two settings cost test time.** Mitigation: a third of the seeds under fair in steps 17b-22d, all seeds at 24 and 25.
- **Decision time.** Sight lines for every candidate square, the caster soak is slow already, and the baseline soak starts at the limit (p95 15.68 ms against 16, maximum 104.9 ms at CB 23). Mitigation: the clear-field shortcut, one answer per decision, and the timer at every step.
- **The battle start rests on combat basics' shared rule and its delegated details** (RULES_COVERAGE 4.1, 2026-12-21), which the owner may still overrule. Mitigation: step 10 is the only step that changes that rule, and it records DR30 and DR34 at the step.
- **Reflection and pinned tests** (TST-006). Mitigation: grep the tests first; step 22b keeps the hook's first statement.
- **Concurrent issue edits.** Mitigation: file at the next free ID of the day.

### Not verified

- **Three rounds of checks.** The first two readers read the first version. On 2026-12-19 two new readers read the corrected text, one against the books and one against f4ab1af5. On 2026-12-21 a third reader read DR21-DR29, the splits of steps 4, 8, 15 and 22b and the size estimate (`checks/third_read.md`), and a fourth read the re-anchored text against ee55bdb1 and the books (`checks/anchor_read.md`). Every High and Medium finding was worked in. What the last fixes wrote had no reader after them: the Solid Fog rule of step 4b and DR33, DR30 limited to scent and tremorsense, the conditional bonus tags of step 10, and SPL-171 in step 8. Left as found: the counter-readings of DR21 and DR29 that the fourth reader wanted named.
- **Anchored on a786226c after combat basics closed.** Its members were read in the code and in its step records (`docs/designs/combat_basics.md`, RULES_COVERAGE 4.1) at ee55bdb1; what step 22d and the test-only follow-up changed (`EncounterAwareness`, `TestHelpers`) was read at a786226c. The settling of the battle start against step 22d and DR34 (2026-12-21) had no reader after them.
- Nothing was compiled, run or timed. "Hash-equal" claims are reasoning: same choices, same dice, same lines.
- Whether all 39 timing scopes leave the game state alone (step 15).
- The parts of F3, and F7, come from scripts and were counted once. The 27 and 60 creatures of F14 were not re-derived from the MM entry by entry; step 1 does that.
- F23's census was sorted by hand from type rules and spot checks.
- The AI choices inside rules partials (about a dozen `TryNPC...ForAI` methods) were listed, not read line by line.
- Rules the books leave open, where this plan took a reading: the square of an invisible archer (DR9), what tremorsense leaves concealed (DR15), what Shadow Blend costs and how the mastiff is spotted (DR14), whether one can see through a Wall of Ice (DR5), what counts as fighting for the Listen table (DR6), and whether a swarm's damage needs a save against Sanctuary (DR28).
- The limits of step 24 and the estimates are first guesses.

## Not in scope

- Hiding, sniping and Bluff diversions during a fight; stances, fleeing and retreat (batch 18).
- Monster ranks in Knowledge, Spellcraft and Sense Motive; what enemies remember between fights (batch 19).
- Casting before combat, which batch 15 left to "batch 17's awareness". Awareness comes with CB 22b-22d, but time before contact does not exist yet.
- The xorn's all-around vision, which is about flanking.
- An "enemy view" overlay that shows what a monster knows (an idea in the knowledge design). The decision trace gives the same facts.
- Disguise, illusions other than the ones the game has, and lip reading.
- Walls, doors and rooms on the battle map, and light outside battles.
- Ethereal creatures and the Ethereal Plane.
- Silence as an area (SPL-166), wind, and scent trails.
- Levels 9-20 content.
