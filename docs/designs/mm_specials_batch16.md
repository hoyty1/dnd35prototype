# Batch 16: MM specials as data

> Status (2026-12-09): **Batch 16 is closed** by the test-only follow-up regression of 2026-12-09 on 17e9d14f (TESTING 3.2, run 20261209-090934: `rules/*` 0 Fail, only the five jobs of `rules/ranged-behaviour-melee-only-approaches-ai` moved, whose gauth now has its gaze taken away in the scenario, TST-056 fixed; game code unchanged since 5aa38425, so step 20's other sets stand). Before it: **Step 20 ran** (the final regression on 5aa38425, TESTING 3.2: both static passes OK, smoke, the `group=pair` flier run and the three soaks all Pass, every soak hash equal to step 18's review soaks and every seed moved against the midpoint classified at its step, no new AI-080 kind, the decision time within the batch 14 step 1 baseline; but `rules/*` FAIL by one stale job, `rules/ranged-behaviour-melee-only-approaches-ai` seed 3, whose gauth uses step 13's active gaze instead of closing to bite: TST-056 filed, test only; committed as ebb8359f). Before it (2026-12-08): **Step 19 is built** (Q2's default: the couatl and the spirit naga as innate sorcerers, the naga's charming gaze, the lich's fear aura; CRE-076 closed, AI-010 narrowed, CRE-331 to CRE-333 filed; its budget 335 of 335 Pass, both static passes OK, TESTING 3.2; not committed by its run; step 20 is not built). Before it: **Step 18 is built and reviewed** (2026-12-03, reviewed 2026-12-08; the sight and fear auras, CRE-079: `AuraTrigger` and `AuraTriggerRules`, the mummy's despair saved by each viewer at its own turn start, the krenshar's scare, the cloaker's moan with its four effects and the shadow mastiff's bay as the standard-action catalog entry `sonic-attack` for the PC panel and the AI (`SonicAttackValue`), the allip's babble on every sane creature with its 2d4 rounds and immunity; CRE-079 closed, CRE-161 narrowed, CRE-330 filed; behaviour broad as planned: the turned mummy pin, `rules/slot-reuse-traits`, the baseline soak's allip and krenshar seeds and the specials soak's group 5 moved, the caster soak hash-equal; both static passes OK; TESTING 3.2; not committed by its run; steps 19-20 are not built). Before it: **Step 17 is built** (the creatures' spell-like abilities as MM data: `MonsterSpellLikeData` for the 36 in-scope entries and the dragons by age (CRE-015, CRE-099, CRE-320 closed; CRE-017 narrowed to mephit fast healing, its last open half), the text printed from the data, the PHB p.286 summon refusal and an AI-run summon's spell-like turn (AI-108 closed), the missing spells filed as SPL-365, the summon rule's slot and item gap as SPL-366; behaviour broad as planned: the budget's moved jobs are the turned pins and the new SLA casts (`rules/specials-spawn-*`), the stale `rules/caster-profile-melee-closes` (fixed: it takes the ogre mage's new abilities away), the caster soak's drider seeds (its spell-like dispel magic) and the specials soak's groups 9-11; the baseline soak hash-equal (its two spell-like spawns fall before their turn); both static passes OK; CRE-329 filed (the archon's light rays); TESTING 3.2; not committed by its run; steps 18-20 are not built). Before it: **Step 16 is built** (spell-like abilities in the AI, DC5: `AI/Spellcasting/AiSpellLikeCandidates` joined to `AIService.ScoreCastableSpells` after the item candidates, at most 6 usable abilities with a modelled combat effect per decision, valued at the ability's caster level with no slot cost; an SLA-only creature casts through the same walk (F3); `DefinitionGivesSpells` counts a combat SLA for the Caster archetype; the potion trigger weighs an ability (AI-101); every spell-like term traced with its use count; AI-106 (the healer's cure lists miss spell-like cures) filed; the step's review moved the "self only" rule into the cast core (`SpellLikeAbilityRules.TargetRefusal`, SPL-364 filed and fixed); behaviour narrow as planned: every budget scenario, smoke and soak hash equal to step 15's, before and after the review (re-verified 2026-12-03 after the review: the budget with `rules/cast-*` and `rules/held-*` added for the review's cast-core and PC-aim change, 1,115 jobs hash-equal and the 15 new self-only jobs Pass, the three soaks 147 jobs hash-equal, both static passes OK); TESTING 3.2; not committed by its run; steps 17-20 are not built). Before it: **Step 15 is built** (the spell-like ability core: `SpellLikeAbility` and `SpellLikeAbilityState` (`Character/Creatures/SpellLike/`), `CastSourceKind.SpellLike` through the one cast core for PCs and NPCs (uses, not slots; no components, silence, deafness or arcane failure; no counterspell either way; the SLA's caster level or Hit Dice; the MM p.315 DC; no metamagic), `SpellCastRequest.ForUiSpellLike` and the AI tag `SpellData.AiSpellLikeSource`, the PC spell menu's "Spell-like abilities" block, the gnome's three PHB p.17 abilities on `RaceData`; SPL-114 closed, SPL-319 narrowed, SPL-362 and SPL-363 filed; behaviour narrow as planned: every soak, smoke and non-SLA budget hash equal; TESTING 3.2; not committed by its run; steps 16-20 are not built). Before it: **Step 14 is built** (the stench and the blood drain on a pin: `StenchDefinition` and `Combat/Special/StenchRules.cs`, the save at the bearer's acting turn start for every living creature in range, PC or NPC, allies included, 24-hour immunity on the aura ledger, own kind and poison immunity exempt; `BloodDrainRules.ApplyOnPin` in the shared Pin Opponent resolution for the vampire and the vampire spawn; CRE-031 fixed, CRE-327 (the nightmare's smoke) and CRE-328 (the mouther's swallowed drain) filed; behaviour broad as planned: the caster soak moved exactly group 3 and the specials soak group 4, the baseline soak hash-equal; TESTING 3.2; not committed by its run; steps 15-20 are not built). Before it: **Step 13 is built** (gaze stances and the active gaze: `GazeStance` with the catalog entry `gaze-stance` for the PC panel and the AI's turn start, shut eyes as blindness, the 20% and 50% concealment at a gazer, the active gaze as a standard action with no AoO, the AI's DC3 choices in expected hit points, `AI/Valuation/GazeValue.cs`; CRE-076 narrowed to the spirit naga's data; behaviour broad as planned; TESTING 3.2; not committed by its run; steps 14-20 are not built). Before it: **Step 12 is built** (the gaze rule: `Combat/Special/GazeRules.cs`; each looker saves at the start of its own turn, PC or NPC, whether or not it can act, against every gaze it looks at, own kind immune, a blind creature safe, the gazer's allies averting 50% each round; the effects by id through `GameManager.ApplyAuraEffect`; CRE-112 and CRE-220 fixed, CRE-076 and CRE-174 narrowed; its review moved the save before the turn-skip gate (CRE-326 fixed), shared the effect ids' immunities with the auras and filed GRID-037; behaviour broad as planned: the specials soak moved exactly groups 1-3, the other soaks hash-equal; TESTING 3.2; not committed by its run; steps 13-20 are not built). Before it: **Step 11 is built** (breath for every breather: `AI/Valuation/BreathValue.cs` values every mode in expected hit points, damage plus DC2's effect weights; the Dragon routine weighs spell, breath and melee through `AIService.ChooseBreathOption` (was `ChooseDragonOption`) and every other routine its breath against its attacks before its melee branch (`AIService.TryBreathOptionTurn`); AI-033 and AI-008 fixed, AI-037 rewritten; behaviour broad as planned in the specials soak (16 seeds moved, exactly groups 6-9, each at the breather's first breath), the baseline and caster soaks hash-equal; the search's exact bounds keep the decision time near the baseline; TESTING 3.2; not committed by its run). Before it: **Step 10 is built** (breath modes and their failed-save effects: `NPCDefinition.BreathModes` replaces `SecondaryBreathWeaponDefinition`, one executor and one core for every mode, the gorgon, the metallic gases, the digester's stream and the ten mephits as data, the PC's one Monster Abilities entry per mode; CRE-077, CRE-282, CRE-318 and CRE-319 fixed, CRE-017, CRE-074 and AI-008 narrowed, CRE-324 filed; behaviour narrow as planned: every smoke, slot-reuse, area-origin and soak hash equal to the midpoint's (baseline soak 50, caster soak 49, specials soak 48, 0 moved); the moved budget hashes are the twelve `rules/specials-spawn-*` scenarios (their `generated` facts and three expectations' text), `rules/dragon-breath-recharges` (one added audit note) while `rules/breath-costs-standard-ui` moved in the first run only at the harness's refusal note and is equal since the note's text was restored, each placed by `ScenarioTraceDiff.FirstDivergence`; TESTING 3.2; not committed by its run; steps 11-20 are not built). Before it: **Step 9 ran** (the midpoint full regression on 010fe270: both static passes OK, `rules/*` 0 Fail, smoke, `group=pair` smoke and the three soaks all Pass and hash-equal to step 8c's review soaks, every moved hash placed at a step's named change by `ScenarioTraceDiff.FirstDivergence`, AI-080 unchanged, nothing filed; step 10 is not blocked; TESTING 3.2; not committed by its run; steps 10-20 are not built). Before it: **Q3 answered by the owner: steps 8b and 8c build faerie fire, deeper darkness and suggestion before the midpoint regression.** **Step 8c is built** (the Suggestion spell on the bard's `Suggested` condition; the language-dependent rule for every spell with the descriptor and the bard's Suggestion, one helper `LanguageDependentRules`; the countersong reads any stored Suggested DC; the AI never aims a language-dependent spell at a target the rule refuses, nor Suggestion at a foe it already suggested; SPL-346 closed, SPL-334 narrowed to the missing languages; behaviour broad in the rules, narrow in play: every budget, smoke and soak hash equal to step 8b's review, no soak creature casts Suggestion, a PC suggested 0 times; TESTING 3.2; not committed by its run; steps 9-20 were not built at its run). Before it the same day: **step 8b is built** (faerie fire, deeper darkness and the light-against-darkness overlap rule; see its Built note). **Step 8 is built** (the AI's use of height, DC10: a flier weighs up to four heights per cell in expected hit points (`AI/AiHeightChoice.cs`) and its move takes the planned height; a melee-only flier comes down to strike, one with an attack from a height holds a height out of reach, a retreating one climbs out of reach; a climb or dive in place after a standard action; a creature that cannot reach a flier prefers a foe it can reach and does not walk under it; the Flyby Attack half cut and filed (CMB-309), AI-104 filed; an incidental fix lets the executed charge pass under a flier (PCs and NPCs alike); behaviour narrow in the soaks: the baseline soak's hashes equal, 3 caster and 1 specials seeds moved by DC10, no Stalemate count changed; its review prices the climb in place and checks a square's height before it wins, keeps a height plan within its turn, reads the PC's flight predicate and pins the charge fix for both sides (caster seed 12 and `rules/elevation-badge-flier-ui` moved again by it); TESTING 3.2; not committed by its run; steps 9-20 are not built). Before it the same day: **step 7 is built** (climbing, diving and shared squares: DMG p.20 Table 2-1 as data (`AerialMovementRules.Table21`), fly moves in three dimensions (`PlanFlight`: the climb double, the dive half, the angles, the level flight owed after a dive; the PC's PageUp and PageDown in move mode, DC9), the minimum forward speed (an average or worse flier lands at the turn end, or stalls above the ground; perfect and good fliers hover; taking off is part of a fly move; Q4's ceiling caps a climb), shared squares by height (DR7, DC8's highest pick, the charge's 3D end space), every creature still starts on the ground (6b); behaviour broad: every average or worse flier lands, and a creature of more than one square may now take a 5-foot step onto its own squares (an incidental fix), which moves 31 soak seeds and the caster soak's outcomes; GRID-027 and GRID-033 fixed; GRID-034, GRID-035 (the turn limits, cut) and UI-061 filed; its review lands an average flier aloft that misses its minimum when its unspent movement covers a dive in its square, takes the minimum before conditions, prices a landed flier's own move as a flier's, filters DC8's PC picks by reach, and fixes GRID-036 (a 5-foot step blocked by the stepper or a body), re-verified: every soak hash equal to the step's run but caster seeds 5 and 12 (GRID-036's dead body), `rules/gust-of-wind-flier*` moved by the minimum before conditions; TESTING 3.2; not committed by its run; steps 8-20 are not built). Before it the same day: **step 6 is built** (falling and the Fly spell: `FallingRules` resolves falls (DMG p.303's dice, no damage reduction), stalls (DMG p.20) and the Fly spell's descent (PHB p.232) at the shared checks, DR8 and DR13; a fallen creature does not land prone; the Fly spell is in the game (60 ft. good, 40 ft. encumbered or armored); Levitate's subject moves up or down 20 ft. a round through the catalog entry `levitate-move`; behaviour narrow: every soak hash equal to step 5's, the one moved rules scenario moved by R13 itself; GRID-027 narrowed, SPL-359, SPL-360 and GRID-033 filed; TESTING 3.2; not committed by its run; steps 7-20 are not built). Before it the same day: **step 5 is built** (areas in three dimensions: `AreaVolume` with spheres, cylinders with `SpellData.AreaHeightFeet`, cubes, cones and lines level or tilted, a raised origin by the PC (PageUp, PageDown) and the AI (`AreaAimSearch.HeightCandidates`), DR11; the surface effects skip a flier even at 0 ft, DR12; the zones and the walls have heights and line of effect passes over them, R16; PURE in play but for DR12: every soak and smoke hash equal to step 4 except caster soak seed 44, moved by DR12 (a summoned eagle that stops flying in an Entangle zone now enters it); GRID-027 narrowed, SPL-356, SPL-357, GRID-032 and UI-060 filed; TESTING 3.2; its review moved a true cylinder's origin to its top circle (PHB p.175) and put the PC aim, Legality and the AI on one 3D range count, re-verified with the same hashes; not committed by its run; steps 6-20 are not built). Before it the same day: **step 4 is built** (reach, threat, flanking, range, the auras and emanations and higher ground read the height, DR10, DR14, DR15 and R14; every F21 distance site in rules code is on the grid's primitives, pinned by `DistanceLintTests`; PURE in play; CMB-232 fixed for weapon attacks, GRID-027 narrowed, GRID-008's vertical half fixed and its horizontal half left open, SPL-355 and AI-103 filed by the review; TESTING 3.2; not committed by its run). Before it the same day: **step 3 is built** (every creature has an elevation, written only by `CharacterController.SetElevation`; `Grid/VerticalGeometry` adds DR10's vertical term to the creature distance; each token shows its flight and elevation, live and in held playback (DC7); `SquareGrid.CeilingFeet` holds Q4's 20 ft; PURE in play, every hash equal; GRID-027 narrowed; TESTING 3.2; not committed by its run). Before it the same day: **step 2 is built** (flight as a movement mode: fly speeds and maneuverability as data, `AerialMovementRules.IsFlying`, fliers free of difficult terrain and the ground zones, one mode-aware speed accessor; GRID-027 narrowed to altitude, CRE-240 and SPL-252 fixed, CMB-111 narrowed; verified through the scenario harness and the static suites, TESTING 3.2; not committed by its run). Earlier the same day: **step 1b is built** (CRE-044 fixed: the undead, constructs and incorporeal creatures have no score where the MM prints a dash, and live and fight; verified through the scenario harness and the static suites, TESTING 3.2; not committed by its run). Earlier the same day: step 1b added for finding F27 (CRE-044), and the missing-spell list of F6 and Q3 corrected. The owner chose Opus for the steps after step 1 (step 1 was built by Fable). Before that (2026-12-01): launched by the owner (the queue `_work/queue_b16_workflow.js`); **step 1 is built** and verified through the scenario harness (the specials soak, the soak's special columns, `rules/specials-spawn-*`; TESTING 3.2), and it found that the plan's undead spawn dead (finding F27, CRE-044). Steps 2-20 are not built: nothing of them was compiled, run or verified in Play mode. Before that (2026-11-30): plan written as a read-only design pass on master f086a985, after batch 15 (closed 2026-11-30 by its follow-up regression on 6e0f9658). **Revised the same day:** the owner answered Q1 with altitude, shown on the tokens ("let's add flight and elevation measurements that can be visible on a character/npc icon"), so flight became steps 2-8 and the batch has 20 steps; a sixth mapper mapped the elevation-sensitive code (F20-F26). Five mappers covered spell-like infrastructure, spell-like creatures, gaze, aura and stench, breath, and flight. Each read the code and the MM, PHB and DMG pages it cites, and the plan was written from their reports. Anchor on member names, not line numbers. Paths are under `Assets/Scripts/` unless they start with `docs/`.

Books are cited by printed page (pdf page = printed + 1) and never quoted. Where a mapper read a page from a two-column extraction it could not trust, the plan says "verify at step"; that step re-reads the page before it builds.

## Summary

Batch 16 turns the Monster Manual special abilities that the levels 1-8 encounters use into data with one rule each. PCs and NPCs use the same rules. The batch takes the outline under "Batch 16" in `docs/designs/action_catalog_batch13.md` ("Not in scope") and re-scopes it to the code as it stands.

Five results:

1. **Breath weapons for every breather.** One executor runs every breath mode: damage, a failed-save effect (petrification, sleep, slow, paralysis, weakness, repulsion, penalties) or both. Every AI routine weighs a ready breath against its attacks on the batch 14/15 expected-hit-point scale. The gorgon, behir, digester, mephits and metallic dragons breathe (AI-033, AI-008, CRE-077, CRE-017 breath half).
2. **Gaze, stench and sight auras with their RAW timing.** A gaze is tested at the start of each looker's own turn, through a looking test. Both sides can avert or shut their eyes, and the gazer can actively gaze as a standard action (CRE-076). Stench sickens living creatures, with 24-hour immunity after a save (CRE-031). The CRE-079 auras get their own triggers and effects.
3. **Spell-like abilities as a cast source.** A new `CastSourceKind.SpellLike` runs through the one cast core. It has no components, no arcane spell failure, no counterspell and no slot, but it provokes, can be disrupted, and is subject to spell resistance and dispel (PHB p.180, MM p.315). The PC menu, the AI chooser and the in-scope creatures' MM lists use it, the dragons included (CRE-015, CRE-017 spell-like half, SPL-114).
4. **Flight with altitude (owner, 2026-11-30).** Fly speed and maneuverability are data, and a flier is free of difficult terrain and ground effects (PHB p.148). Every creature has an elevation in feet, and its token shows its flight state and elevation (DC7). Distance, reach, threat, range and areas are measured in three dimensions. Climbing, diving, hovering, stalling and falling follow DMG p.20 and p.303. A flier may hold a square above another creature, and the AI chooses its height (GRID-027, CMB-111).
5. **A specials soak.** `soak/dmg-specials` forces the levels 4-8 rows that carry these abilities, so each step measures its own effect. Batch 15's caster soak did the same for casters.

**Re-scoped from the outline:**
- **AI-032 is closed.** Batch 12 step 6 built `CharacterController.TickTurnCooldowns`, called at every combatant's turn start (`GameManager.TurnStart.cs`), and no AI-032 entry remains.
- **The couatl, the spirit naga and the lich are outside the levels 1-8 tables** (none is in `_work/creature_scope.json`; CR 10, 9 and 13). Their data is the last, first-to-cut step (Q2).
- **CRE-079 is added** (the allip, cloaker, shadow mastiff, mummy and krenshar auras), as a cut-line step. Its own fix names "batch 16 or 18 with the gaze rules", and four of its creatures are in scope with two rows each.
- **Flight grew into altitude** on the owner's answer to Q1 (2026-11-30): steps 2-8 replace the plan's first two flight steps.

There are 23 steps: 21 build steps and two full regressions (steps 9 and 20). Steps 8b and 8c were added on 2026-12-02 on the owner's answer to Q3. Step 1b was added on 2026-12-02: step 1 found that the plan's undead spawn dead (F27, CRE-044), and steps 14 and 18 need them alive.
- **Steps 1-8 build the soak and flight.** Step 3 adds the elevation and the token display. Steps 4 and 5 make reach, threat, range and areas three-dimensional while every creature is still on the ground, so they are proven hash-equal. Step 6 adds falling and the Fly spell, step 7 lets fliers climb and dive, and step 8 teaches the AI to use height.
- **Step 9 is the midpoint regression.** It is never cut.
- **Steps 10-14 build breath, gaze and stench.**
- **Steps 15-17 build spell-like abilities:** the core, the AI, then the creatures.
- **Steps 18-19 are the cut-line steps:** the CRE-079 auras, then the out-of-scope creatures.

**Launch prerequisites:**
1. Batch 15 closed (done 2026-11-30).
2. A clean master equal to origin/master.
3. Unity 6000.4.0f1 open on this project only, with the Unity MCP reporting `Application.dataPath` = `F:/DNDPrototype/Assets`.
4. `Library/Bee` present, and the compile check at 0 errors and 504 warnings.
5. Weekly usage below the queue's gate at the start of each step. The standing gate is 62/64; the owner sets it week by week.

**Hash baseline.** Batch 15's follow-up regression on 6e0f9658 (TESTING 3.2):
- `rules/*` run 20261130-205827 and `smoke/*` run 20261130-210839;
- the baseline soak, batch 20261130-210858;
- the caster soak, batch 20261130-211107.

Step 1 names them in its TESTING 3.2 row and records the specials soak's first baseline.

### Findings (verified 2026-11-30 at f086a985)

**Spell-like abilities**
- **F1. No spell-like cast path exists for any actor.** `CastSourceKind` (`Spell/Casting/Core/CastSource.cs`) has no spell-like kind. `SpellSaveDCRules.ExplainSpellLikeAbility`, `ComputeSpellLikeAbility` and `GetSpellLikeAbilityLevel` are correct, but only `SpellSaveDCRulesTests` calls them. `DragonData.SpellLikeAbilityIds` is filled by age and read by nothing (CRE-015). `ItemData.WondrousSpellLikeAbilities` is a string no code casts.
- **F2. The cast core already does most of what an SLA needs.**
  - `CastStageDistraction` (entangled and grappled Concentration) and `CastStageProvocation` (AoO) apply to any source but a held-charge delivery or a wand.
  - `ConcentrationRules.CastEndsConcentration` ends a maintained spell and dissipates a held charge for any such source.
  - `CasterLevelRules.For` falls back to Hit Dice.
  - `SpellSaveDCRules.Explain` honours a preset `SaveDC` on the cloned spell, as items do.
  - What is missing is a branch at each source-specific point: `CheckCastCasterLegality` (the item early exit), the component, silence, deafened and arcane-failure gates (`CastComponentRules`, `SpellComponentRules.IsExempt`), `ConsumePendingSpellSlot` (the item branches), `CastResourceSnapshot`, `CastStageCounterspell` (it calls `DispelMagicService.TryResolveCounterspell` without its existing `isSpellLikeAbility` flag) and `MetamagicModifier`.
- **F3. A creature with no `SpellcastingComponent` fails at Cost.** `CastStageCost` ends the cast with `ReasonNoSpellcasting` when `caster.Spellcasting == null`. `AIService.ScoreCastableSpells` returns early without `CanCastSpells`, and `TryExecuteSpellcastAction` needs `Stats.IsSpellcaster`. An SLA-only creature (imp, lantern archon) can neither be scored nor cast.
- **F4. PCs have no SLA entry.** `ActionButtonPanel` gates the cast button on `pc.Spellcasting`, and `CombatUI.BuildSpellMenuLevels` lists slot spells only. The gnome (`RaceDatabase.RegisterGnome`) has a comment instead of its PHB p.17 SLAs; `speak_with_animals` is not in `SpellDatabase`.
- **F5. SPL-114's SLA half needs no special code**, once SLAs run through the core (F2). SPL-319 (dispel of bardic SLAs, the Animal domain's SLA) and SPL-203 (Imbue with Spell Ability, built on a `PreparedSlot` source) stay open; the new source is their future path.
- **F6. In-scope SLA creatures are text only.** Ranked by encounter rows in `_work/creature_scope.json`:
  - lantern archon (3 rows);
  - barghest and greater barghest, drow, hound archon, janni, yuan-ti pureblood and halfblood, doppelganger (2 each);
  - imp, quasit, dretch, green hag, annis, mind flayer, ogre mage, succubus, erinyes, babau, derro, svirfneblin, duergar, djinni, efreeti, fire mephit (1 each);
  - the nine summon-only mephits and the unicorn (SNA IV);
  - the dragons (CRE-015).

  Several lists differ from the MM (quasit, annis, dretch, yuan-ti pureblood). Spells missing from `SpellDatabase`: suggestion and deeper darkness (SPL-346), faerie fire, misdirection, gaseous form, speak with animals, tongues, pass without trace, water breathing, ethereal jaunt, greater teleport, create food and water, chill metal. **Corrected 2026-12-02:** soften earth and stone is not missing (`SpellNames.SOFTEN_EARTH`, `SoftenEarthAreaEffect`; its RAW gaps are SPL-207 and SPL-296), and polymorph is not needed, because the MM gives no in-scope creature polymorph as a spell-like ability (the ogre mage, the efreeti and the succubus have Change Shape, a supernatural ability; verify at step 17). A `SpellNames` check after the plan (2026-11-30) adds animal trance (yuan-ti), commune (imp, quasit), major creation, permanent image, wind walk and create wine (genies), and fly (step 6 builds it).

**Breath weapons**
- **F7. Only `DragonAIProfile` creatures breathe (AI-033).** The only AI caller of `NPCExecuteBreathWeaponForAI` is `AIService.ExecuteDragonTurn`, through the catalog's `BreathWeaponActionExecutor` and `ActionCore_BreathWeapon`. The behir (Grappler), the gorgon (Brute), the digester (Animal) and, out of scope, the ankheg and the chimera (Brute) never breathe. The PC breath button works for any controllable breather (`ActionButtonPanel.ComputeMonsterAbilityState`).
- **F8. A breath can only deal damage (CRE-077).** `BreathWeaponDefinition` (`Character/Creatures/NPCDatabase.cs`) has no failed-save effect, so the gorgon's petrifying breath (`DamageDice = 0`) spends its action for nothing. A precedent exists: the cockatrice's petrification applies `CombatConditionType.Petrified` after a `SaveRollRules` Fortitude save.
- **F9. Metallic secondary breaths never fire (AI-008).**
  - `ConfigureSecondaryBreathWeapon` runs at spawn, but no AI routine or catalog entry calls `UseSecondaryBreathWeapon`; `DragonAIProfile.EvaluateSecondaryBreathWeapon` has no caller.
  - `BuildSecondaryBreathWeapon` copies the primary's shape (a line where the MM gives cones; CRE-282).
  - The gold weakening gas uses 1/2/3/4/6/12 Strength and "2d4 rounds", where MM p.85-86 gives 1 point of Strength damage per age category.
  - The `SecondaryBreathType` comment calls bronze repulsion Fortitude; the MM and the builder say Will.
- **F10. Mephit breaths are text only (CRE-017).** `MephitBase` (`NPCDatabase_M`) sets no `BreathWeapon`.
- **F11. The dragon valuation is reusable.** `DragonAIProfile.ExpectedBreathDamage` already prices a no-damage breath as the foe's current hit points times its chance to fail the save. It handles Evasion and energy resistance, and `FindBestBreathPosition` and `FindBestStandStillBreath` depend only on two dragon thresholds. The batch 15 AI-102 fix (`AIService.DragonBreathValueThisTurn`, the stand-still plan, `ChooseDragonOption`) is pinned by `rules/breath-single-action-dragon-*` and `AttackValueTests.TestDragonSingleActionValuation`.

**Gaze, auras and stench**
- **F12. Gazes run as turn-start auras (CRE-076).** `GameManager.ProcessTurnStartAura` (`Combat/Special/GameManager.MonsterTriggers.cs`) fires once at the bearer's acting turn. It saves every opponent in range, with:
  - no looking test (`CanVisuallyPerceive` is not called);
  - no line of effect;
  - no save at the looker's own turn;
  - no avert or shut-eyes state;
  - no own-kind immunity.

  `ActionIds.Gaze` is a placeholder (`ImplStatus.OutOfScope`, cost Free, pinned in `ActionCatalogTests`).
- **F13. In-scope gaze data is partly wrong.**
  - The basilisk and the medusa match MM p.24 and p.180.
  - The chain devil sickens for 10 rounds (MM p.54: a -2 attack penalty for 1d3 rounds; CRE-174).
  - The umber hulk confuses for 1 round (MM p.250: as the spell at caster level 8; CRE-220).
  - The gauth's stunning gaze is text only, with DC 16 (MM p.26: DC 14; CRE-147).
  - The bodak's death gaze has no mechanic (MM p.29; CRE-112).
  - The spirit naga's gaze frightens (MM p.193: charm person, DC 19), but the naga is out of scope.
- **F14. Stench is configured and never read (CRE-031).** `ConfigureStenchAura` stores a DC and range for the ghast (3 rows), the troglodyte (1 row, and the troglodyte clerics of the caster soak) and the nightmare (out of scope). `HasStenchAura` has no production reader. The grapple blood drain (`GetBloodDrainDefinition`) has no reader either.
- **F15. The lich's fear aura runs as a frightful presence (AI-010 part).** It fires on attacks, panics creatures of 5 HD and frightens stronger ones, for 2d6 rounds. MM p.167 sets three limits: fewer than 5 HD, only creatures that look at the lich, and the fear spell at the lich's caster level. The lich is out of scope.
- **F16. The CRE-079 auras fire as generic turn-start auras with simplified effects.**
  - The krenshar's scare: 2 rows, and seen in the baseline soak.
  - The mummy's despair, which is sight-triggered: 2 rows.
  - The shadow mastiff's bay: 2 rows.
  - The allip's babble and the cloaker's moan: 1 row each.

**Flight**
- **F17. Flight is not modelled (GRID-027).**
  - Speed is one number (`CharacterStats.BaseSpeed`), and a flier's fly speed is folded into it.
  - Modes live in strings: `BaseSpeed` comments, `SpecialAbilities`, and `Fly`/`FlyNN` creature tags. Only the bare `Fly` tag is read, by `GustOfWindEffect.IsFlyingTarget`; `SkeletonTemplate` strips `Fly*` tags.
  - `MovementTerrain.IgnoresDifficultTerrain` (incorporeal only) is the one seam that every terrain, ground-effect and charge-path test reads.
  - No altitude, falling, hover or higher-ground code exists. `MountData.CanFly` is false everywhere.
  - The Fly spell (PHB p.232) is not in `SpellDatabase`.
- **F18. In-scope fliers, by rows.**
  - Lantern archon (3).
  - Stirge, darkmantle, shadow, locust swarm, cockatrice, manticore, janni, harpy, gargoyle, gauth, bralani, dire bat (2 each).
  - About twenty with one row, the incorporeal undead among them.
  - The young dragons, which have no fly data at all (CRE-261, CRE-263).
  - The Summon Monster and Summon Nature's Ally birds, bats, wasps, archons and air elementals.

**Soak coverage**
- **F19. The baseline soak sees few of these creatures.** It uses dungeon levels 1-3, where the hell hound, the brass wyrmling, ghasts, stirges, darkmantles, dire bats, the shadow and the locust swarm appear. The gazers, the non-dragon breathers, the barghests and most spell-like creatures sit on levels 4-8. The caster soak covers the troglodyte clerics' stench and the young copper dragon only. Without a specials soak, a step's behaviour change would show only in its own scenarios (batch 15's F2 lesson).

**Elevation** (a sixth mapper, 2026-11-30, after the owner's answer to Q1; grep counts outside `Tests/`)
- **F20. Positions are 2D.** `CharacterController.GridPosition` is a `Vector2Int`. No elevation, altitude or flying state exists; a comment in `CharacterController` says flying and climbing are not tracked (CMB-111). Each `SquareCell` keeps a list of occupants, but `SquareGrid.CanPlaceCreature` refuses any overlap.
- **F21. Distance runs through a few functions.**
  - `SquareGridUtils.GetDistance` (the 5-10-5 rule, about 120 callers), `GetChebyshevDistance` and `ChebyshevDistance` (about 28), and `IsAdjacent` (12).
  - `CharacterController.GetMinimumDistanceToTarget` (footprint-aware, about 53 callers), and the private `CalculateDistance` behind `ThreatsWith`.
  - Reach: `GetMeleeMaxAttackDistance`, `GetMeleeMinAttackDistance` and `CanMeleeAttackDistance` (18 callers). Threat: `ThreatSystem`, a Chebyshev ring per footprint (about 38 callers with `CombatUtils`). Flanking: `CombatUtils.IsFlanking`, a 2D dot product.
  - Range: `RangeCalculator` takes a distance, so its callers supply it (`IsTargetInWeaponRange`, the thrown checks, `AttackLegality`, `CombatFlowService`, the AI range helpers). Spell range is `AoESystem.IsWithinCastingRange` (21 callers) and `IsOriginWithinRange`.
  - About 20-25 rules sites compute distance by hand: `SaveRules.DistanceSquares`, `BardicMusicRules.Distance`, `TurnUndeadSystem.TurnUndeadDistance`, `GameManager.WallCellDistance`, and inline sums in `GameManager_Spells_H`, the domain powers, `EmanationEffectData`, `AlignmentDetectionEffectData`, `InsectPlagueRules`, the Flaming Sphere and `GameManager.SpellCasting`.
- **F22. Areas are flat cell sets.** `AoESystem` has Burst, Cone, Line, Ring and Cube; cylinders, spheres and emanations are all bursts. `GetTargetsInArea` is the one place that turns cells into creatures. Persistent zones hold their own cells (`PersistentAreaEffect.IsCellInArea`). Wall of Force, Wall of Ice and Wall of Fire block line of effect in 2D and have no height. Line of sight is not a grid concept, and cover is not implemented.
- **F23. The battle map is an open field.** `SquareGrid` is 20 by 20 identical cells with no walls, rooms, terrain types or ceiling, so nothing would limit altitude (Q4).
- **F24. The token.** `UI/Presentation/TokenView` mirrors the model: live through `SyncFromModel`, and in held playback (the grouped AI turns) through `ApplyPicture(TokenPicture)`. Badges are children of `View.Body`: `StatusEffectIndicator`'s icons with `TextMesh` labels, and `SummonedCreatureVisual`'s "[S]". Hit points and names sit in `CombatUI` panels, not on tokens. An elevation read live would run ahead of a held move, so `TokenPicture` needs the elevation (`Capture`, `ApplyPicture`), and `CombatPresentation`'s keyframe diff must then record a height-only change.
- **F25. No falling and no higher ground.** The only falling damage is a rider's failed Soft Fall (`MountSystem`, 1d6), and the only higher-ground term is the mounted +1 (PHB p.157). The Feather Falling ring is a flag. Levitate is in `SpellNames`; the Fly spell is missing (F17).
- **F26. Flyby Attack** (MM p.303) appears in the MM entries of in-scope fliers, by a text search: the manticore (the specials soak's group 12), the harpy, the gauth and the dragons. Step 8 verifies each.

**Found at step 1** (2026-12-01, in Play mode)
- **F27. The plan's undead spawn dead (CRE-044).** The ghast and the mummy are stored with `CON = 0`, which `CharacterController.Init` reads as Constitution drained to 0: they start at -10 hp, and the fight ends as a Victory before any turn (`rules/specials-spawn-ghasts` and `-mummy`, run 20261201-230854; the specials soak's groups 4 and 5 on every seed).
  - CRE-044 lists 15 such definitions: allip, bodak, flesh golem, ghast, ghoul, greater shadow, ghost, lich, mohrg, mummy, shadow, spectre, vampire spawn, vampire and wraith. The six incorporeal ones also store `STR = 0` and spawn Helpless.
  - So F19's ghasts and shadow never act in the baseline soak, and four parts of this plan have no live creature to run on: step 14's ghast stench, step 18's mummy despair and allip babble, step 19's lich, and the incorporeal fliers of steps 2-8 (the shadow, F18).
  - The living bearers are not affected: the troglodyte (stench), the krenshar, the shadow mastiff and the cloaker (CRE-079).
  - CRE-044 is in no step of this plan. Its fix (those scores to `CharacterStats.NO_SCORE`) is behaviour broad: every soak fight with undead changes. It needs its own step before step 14, or steps 14 and 18 are built and measured on the living bearers only. Until then `rules/specials-spawn-ghasts` and `-mummy` hold a second pin on CRE-044.
  - **Resolved by step 1b (2026-12-02):** CRE-044 is fixed; the ghasts, the mummy, the allip, the shadow and the lich spawn alive, and the two pins' CRE-044 half is an expectation that every spawned creature lives and acts.

## Rules decisions (explicit RAW; checked by the mappers on 2026-11-30)

Rules are stated in our own words. Each reading is recorded in `docs/systems/RULES_COVERAGE.md` 4.1 by the step that applies it.

- **R1. Spell-like abilities** (PHB p.180, MM p.315). An SLA works like the spell of that name. It differs in these ways:
  - no verbal, somatic or material component, no focus and no XP cost;
  - no arcane spell failure; silence and deafness do not hinder it;
  - it cannot counterspell and cannot be counterspelled;
  - it uses no slot and no metamagic (DR2).

  Like a spell, it is a standard action unless noted. It provokes attacks of opportunity, can be cast defensively with a Concentration check, and can be disrupted. It is subject to spell resistance where the spell is, and to dispel magic. An antimagic field suppresses it.
- **R2. SLA numbers** (MM p.315).
  - Uses are at will or a stated number per day (or per hour).
  - The caster level is the one stated, else the creature's Hit Dice.
  - The save DC is 10 + the spell's level + the creature's Charisma modifier. The level is the sorcerer/wizard version's, else cleric, druid, bard, paladin, ranger (`SpellSaveDCRules.ExplainSpellLikeAbility`, unchanged).
- **R3. Racial SLAs for PCs.** A gnome with Charisma 10 or more has dancing lights, ghost sound and prestidigitation 1/day, and every gnome has speak with animals (burrowing mammals) 1/day, at caster level 1 (PHB p.17).
- **R4. Breath weapons** (MM p.306 glossary; dragons MM p.69-70).
  - A breath is a supernatural standard action that does not provoke.
  - A damaging breath allows a save for half (usually Reflex); a breath that deals no damage allows a save to negate.
  - A breather is immune to its own breath. The recharge is the entry's.
  - A dragon with two breaths still breathes once per 1d4 rounds, whichever it uses.
  - Cone and line sizes follow the dragon's size table.
  - Dragons are immune to sleep and paralysis.
- **R5. Metallic gases** (MM p.80-91, each entry), all cones:
  - brass sleep (Will, 1d6 + age category rounds);
  - bronze repulsion (Will, a mind-affecting compulsion to move away for 1d6 + age category rounds);
  - copper slow (Fortitude, 1d6 + age category rounds);
  - gold weakening (Fortitude, 1 point of Strength damage per age category);
  - silver paralysis (Fortitude, 1d6 + age category rounds).
- **R6. Non-dragon breaths**, by entry:
  - gorgon (MM p.138): a 60-ft cone, Fortitude DC 19 or turned to stone permanently, 1d4 rounds, 5 per day;
  - behir (MM p.25): a 20-ft line, 7d6 electricity, Reflex DC 19, once per 10 rounds;
  - digester (MM p.59): a 20-ft cone, 4d8 acid, DC 17, 1d4 rounds; its 8d8 stream is a second mode (CRE-074);
  - hell hound (MM p.151): unchanged;
  - mephits (MM p.181-184): per kind; the recharge and the penalty effects are verified at step 10.
- **R7. Gaze** (MM p.309-310).
  - Each opponent within range saves at the start of its own turn, but only if it looks at the gazer.
  - Averting the eyes gives a 50% chance each round of needing no save, and gives the gazer concealment against that opponent.
  - Shutting the eyes or turning away means no save, and gives the gazer total concealment against it.
  - The gazer can actively gaze at one creature in range as an attack action, so a creature can face two saves in a round.
  - The gazer's allies count as averting and may be affected.
  - A creature is immune to the gaze of its own kind unless noted.
  - A blind creature is safe.
- **R8. Stench** (ghast MM p.119; troglodyte MM p.247). Living creatures within range save (Fortitude) or are sickened: the ghast 1d6+4 minutes, the troglodyte 10 rounds. A creature that saves is immune to that bearer's stench for 24 hours. Creatures of the bearer's kind are unaffected; for the ghast, immunity or resistance to poison applies. Verify each clause at step 14.
- **R9. Fear auras** (MM p.309; lich MM p.167; PHB p.229 fear).
  - A fear aura is a free, mind-affecting fear effect.
  - The mummy's despair (MM p.190) paralyzes with fear for 1d4 rounds those who see it, and grants 24-hour immunity whether or not they save.
  - The lich's aura affects creatures of fewer than 5 HD within 60 ft that look at it, as fear at its caster level, with 24-hour immunity after a save.
- **R10. Flight** (PHB p.148; MM p.312; DMG p.20).
  - Flying creatures are not hampered by difficult terrain; a wall still blocks them.
  - A fly speed holds up to a light load.
  - Maneuverability is perfect, good, average, poor or clumsy.
  - Average and worse fliers have a minimum forward speed; a flier that fails it lands at the end of its move.
  - Only perfect and good fliers hover.
  - DMG Table 2-1's columns are verified at step 7; the extraction was garbled.
- **R11. The CRE-079 creatures** follow their entries as CRE-079 states them: allip MM p.10, cloaker p.36, shadow mastiff p.222, mummy p.190, krenshar p.163.
- **R12. Climbing, diving and turning** (DMG p.20, Table 2-1; step 7 verifies every column, because the extraction was garbled).
  - Climbing is at half speed for all but perfect fliers; diving is at double speed.
  - The up angle is limited for average and worse fliers, and these must fly level for a set distance after a dive before they climb.
  - Average and worse fliers have a minimum forward speed of half their fly speed; perfect and good fliers can hover.
  - Good and worse fliers turn through limited angles per distance and cannot always move backward or reverse.
- **R13. Stalling and falling** (DMG p.20 and p.303).
  - A flier that misses its minimum forward speed lands at the end of its move. If it is too high to land, it falls 150 ft that round; on its next turn it needs a DC 20 Reflex save to recover, or it falls 300 ft more, and so on.
  - Falling deals 1d6 per 10 ft fallen, at most 20d6.
  - A paralyzed winged flier falls (PHB p.311).
  - When the Fly spell ends aloft, its subject descends 60 ft per round for 1d6 rounds and falls the rest if it has not landed (PHB p.232; verify at step 6).
- **R14. Higher ground** (PHB p.151): +1 on melee attack rolls.
- **R15. Flyby Attack** (MM p.303): a flier with the feat may take a move action and another standard action at any point during that move, but no second move action that round. Verify at step 8.
- **R16. Walls and fliers.** A floor-to-ceiling wall blocks a flier (PHB p.148). The wall spells have heights: Wall of Fire and Wind Wall state theirs, and the caster shapes Wall of Ice and Wall of Force. Verify each at step 5.

### Delegated RAW readings

Each one is recorded in `docs/systems/RULES_COVERAGE.md` 4.1, dated, at the step that applies it, and labelled "delegated RAW reading" in code. They are reported so the owner can overrule them; they are not owner questions.

- **DR1. SLA use periods.**
  - An NPC's per-day uses reset at spawn: each encounter is a new creature.
  - A PC's per-day uses reset at a full rest, as domain powers do.
  - A per-hour use is once per encounter: the game has no clock between encounters, and every encounter is shorter than an hour.
  - Step 15.
- **DR2. No metamagic on SLAs.** The metamagic feats change spells a caster prepares or knows; an SLA is neither. Quicken Spell-Like Ability is not a core feat. Step 15.
- **DR3. Breath origin.** Batch 13's D5 reading for dragons (any adjacent intersection) applies to every breather. Step 10.
- **DR4. Missing SLA spells.** An SLA whose spell `SpellDatabase` lacks is left out (an SLA "works like the spell", so without the spell there is no ability). It is logged and listed in the manifest, and the missing spells are filed. Unlike batch 15's DR4, nothing is substituted, because a substitute would change the creature's power. Q3 is answered (2026-12-02): steps 8b and 8c build faerie fire, deeper darkness and suggestion, so DR4 leaves out only the other missing spells. Step 17.
- **DR5. Gaze details.**
  - Concealment is 20% and total concealment 50% with the pinpoint rule (PHB p.152).
  - The avert and shut stances are free choices on the creature's own turn and persist until changed. The save at its next turn start reads the current stance.
  - Shut eyes treats the creature as blinded (it cannot see anything, DMG p.300) until it opens them.
  - The gazer's allies roll the 50% each round.
  - "Own kind" is the same base creature id.
  - The active gaze is a standard action (supernatural default, MM p.315) that does not provoke.
  - Steps 12-13.
- **DR6. Stench timing.** Stench fires at the start of the bearer's acting turn, the D13 timing of every aura since batch 13 step 19. The troglodyte's "when angry or frightened" is read as always in combat. Durations in minutes are 10 rounds per minute. Step 14.
- **DR7. Elevation and a creature's height.**
  - A creature's elevation is the height in feet of the bottom of its space above the ground, in 5-ft steps. Its space is a cube as tall as it is wide (PHB p.149 Table 8-4), so a Medium creature on the ground fills 0-5 ft and a Large one 0-10 ft.
  - Two creatures may share a square when their spaces do not overlap in height: the space rules describe the volume a creature fills.
  - A flying creature at elevation 0 flies low: it is still flying, so it ignores ground effects and difficult terrain (R10), but Web, Solid Fog and walls still hinder or block it.
  - Amended 2026-12-02 (step 3's review): the faster-mode choice of step 2 (a creature moves in the faster of its land and fly speeds) holds at elevation 0 only; above the ground a creature that can fly is flying (DMG p.20, MM p.311-312), and one that cannot falls (DR13). Long creatures (PHB p.149 Table 8-4's horse, bulette) are cubes too; the alternative, a long creature one size category shorter, was weighed and rejected.
  - Steps 2, 3 and 7.
- **DR8. Tripping a flier.** No core rule bars it: PHB p.158-159 is silent, and PHB p.15's dwarf stability clause contemplates trips against creatures off the ground. A tripped flier on the ground lands prone; one above the ground falls (DR13). Step 6 re-reads the pages before applying this.
- **DR9. "Looks at" for the lich and the mummy** uses the gaze looking test of step 12. Steps 18-19.
- **DR10. Distance in three dimensions.** No core rule measures it, so the PHB's diagonal rule (p.147) is extended by analogy.
  - The horizontal distance H is today's count between the nearest squares of the two spaces.
  - The vertical distance V is 0 when the spaces overlap in height. Otherwise it is the gap in feet divided by 5, plus 1, so spaces stacked one on another are adjacent.
  - The distance is the larger of H and V plus half the smaller, rounded down: the 5-10-5 rule again. With V = 0 it is today's distance exactly.
  - So a Medium creature on the ground (reach 5 ft) reaches a flier at elevation 5 ft but not one at 10 ft, and a 10-ft reach weapon reaches 10 ft.
  - Steps 3-5.
- **DR11. Area shapes in three dimensions** (PHB p.175-176).
  - A burst, spread or emanation is a sphere around its origin, and the origin may be in the air.
  - A cylinder is its circle with its stated height, shooting down from its point of origin at the centre of its top circle (PHB p.175).
  - A cone is the PHB's quarter circle (p.175): a 45-degree half-angle in every direction around its axis, so its width is twice its distance, and the axis may point up or down.
  - A line runs in any direction.
  - A creature is in an area when its space meets it, measured by DR10.
  - Step 5 re-reads the pages and records each shape's test.
- **DR12. Ground effects and fliers.**
  - An effect that works on the ground's surface (Grease, Entangle, Spike Growth, Soften Earth and Stone, caltrops, difficult terrain) affects only a creature standing on it, never a flier, even at elevation 0.
  - An effect that fills a volume (Web, the fog family, Solid Fog, Stinking Cloud) affects a creature whose space meets the volume. The fogs are 20 ft high where their spells say so.
  - Step 5 checks each spell's text.
- **DR13. Who falls.**
  - A flier falls when it cannot fly: when it is dead, unconscious, helpless, paralyzed (PHB p.311 says so for winged fliers), petrified or stalled (DMG p.20), or when its magical flight ends (the Fly spell has its own descent, PHB p.232).
  - A stunned or dazed flier of perfect or good maneuverability hovers; an average or worse one stalls at the end of its turn.
  - A grappled flier that cannot make its minimum forward move stalls.
  - Step 6 re-reads the condition texts, records each clause, and records whether a fallen creature lands prone (DMG p.303 is silent).
- **DR14. Higher ground for fliers.** A melee attacker the bottom of whose space is above the bottom of its target's space is on higher ground (PHB p.151) and gets the +1. Step 4.
- **DR15. Flanking in three dimensions.** Two attackers flank when the line between the centres of their spaces passes through opposite faces of the target's space (PHB p.153, by analogy). Above and below count; two attackers on the same side do not. Step 4.

### Deferred

- **Cover** (PHB p.150-152) is not implemented (F22), so a line to or from a flier is not checked for cover. Batch 17 (fair sight) is its place.
- **Fast healing as its own field** (CRE-017's last clause). `RegenerationAmount` already behaves as fast healing for mephits.
- **The gauth's eye rays** (CRE-147). Only its stunning gaze is built.
- **Summon (Sp)** abilities (summon mephit, summon tanar'ri, summon baatezu).

## Design choices (game direction the owner may overrule)

- **DC1. The specials soak.**
  - `soak/dmg-specials`, seeds 1-48, cycles 12 groups: group = ((seed - 1) mod 12) + 1.
  - The groups are basilisk, medusa, umber hulk, ghasts, mummy, behir, gorgon, brass wyrmling, fire mephit, barghest, lantern archons and manticore. Each is the creature's own DMG row of levels 2-8, forced by seed and spawned through `DungeonEncounterSpawner` as in the caster soak.
  - The party is the AI-run 3rd-level Quick Start party: the soak measures whether the specials fire, not who wins.
  - Fallback: if more than a third of the jobs end before the monster's second turn, step 1 records the limit, as the caster soak's DC3 did.
  - **Built at step 1 (2026-12-01).** The rows (`SoakScenarios.SpecialGroups`): basilisk 5/11-12, medusa 7/54-56, umber hulk 7/77-80, 1d3+1 ghasts 6/43-45, mummy 5/52-53, behir 8/15-17, gorgon 8/47-48, brass wyrmling 3/22-23 (its only row, so the soak spans levels 3-8), 1d3+1 mephits 6/64-65 ("mixed types", mapped to fire mephits), barghest 4/11-12, 1d3 lantern archons 4/13-14, manticore 5/50-51. Where a creature has several rows, the one with the creature alone on levels 4-8 was taken.
  - **The fallback measure at step 1:** 12 of 48 jobs ended before an Enemy actor's second turn, below a third (16), so no limit is recorded. Eight of them are the ghast and mummy jobs, which never fight (F27).
- **DC2. The AI's value for a breath effect.** The value is the foe's current hit points times its chance to fail the save, times an effect weight:
  - 1.0 for death, petrification and paralysis;
  - 0.8 for sleep;
  - 0.5 for slow and repulsion;
  - 0.3 per point of Strength damage per 10 hit points;
  - 0.2 for a penalty.

  These are AI choices in one table (`BreathValue.EffectWeight`), traced and pinned by a test.
- **DC3. The AI's gaze stance.**
  - A creature averts when the gaze's expected loss is greater than the cost. The loss is its chance to fail the save times the effect's weight from DC2, against its own value. The cost is the 20% miss chance on its attacks at the gazer.
  - It shuts its eyes only when it neither attacks the gazer nor needs sight this turn (a caster aiming at others, a healer).
  - The PC chooses the same stances from catalog entries.
- **DC4. The PC's gaze stance is a persistent toggle** (the `gaze-stance` catalog entry with variants Normal, Averted and Shut), not a prompt at each turn start. The trace and the combat log name the stance at each gaze save.
- **DC5. SLA candidates per turn.** Every SLA with uses left joins the turn's spell candidates. At most 6 are scored per turn, ordered by spell level and then by uses left, with the `AiDecisionTimer` budget reported on the specials soak. A no-combat-effect SLA (detect evil, continual flame) is skipped by batch 15's `HasNoModelledCombatEffect`.
- **DC6. One mode-aware speed accessor.** `CharacterStats.SpeedFeetFor(mode)` (land or fly) is read by every movement, charge and withdraw budget, so no caller reads `BaseSpeed` for a flier.
- **DC7. The token display (the owner's request, 2026-11-30).**
  - A flying creature's token shows a flight marker and its elevation in feet; a flier at the ground shows "0 ft". A creature above the ground that is not flying (falling, levitating, the Fly spell's descent) shows its elevation without the marker. A creature that walks or has landed shows nothing.
  - The badge is a `TextMesh` child of `TokenView.Body`, in the style of the summon's "[S]" badge. Held playback reads it from `TokenPicture`, so it never runs ahead of the token's movement.
  - Where `CombatUI` shows a creature's details (the PC panels, the hover and target texts), it adds the fly speed, the maneuverability and the elevation.
- **DC8. Shared squares on screen.** Tokens in one square at different heights are drawn with the higher one raised and on top, each with its badge. A click on a shared square picks the highest creature the current action can target; a second click picks the next. The target lists name each creature's elevation.
- **DC9. The PC's height controls.** In move mode, Up and Down buttons on the action panel (and two keys) set the destination's height in 5-ft steps, within the mover's limits. The path preview shows the climb and dive costs and the movement left. Area aiming uses the same control for the origin's height and for a cone's or a line's tilt. Each choice is a parameter of the same catalog action that the AI uses.
- **DC10. The AI's choice of height (step 8).**
  - For a flier, the move scorer adds a few candidate heights per cell: the current height, the ground, the lowest height out of every foe's melee reach, and the height that puts its best attack in reach.
  - Each is valued in expected hit points, on the batch 14/15 scale: the foes' melee damage it avoids, minus the value its own attacks lose there. A poor flier near a stall counts the falling risk.
  - So a melee-only flier comes down to strike, and a flier with ranged attacks, breath or spells may hold its height.
  - A ground creature whose foe is out of its reach weighs its ranged attacks, a readied attack and moving away; the unreachable melee attack is not in its legal set.
  - Every term is traced and timed (`AiDecisionTimer`).

## Architecture

### New types (static or plain C# 9 classes; Unity generates the metas)

- **`Combat/Special/SpecialTrace.cs`** (built at step 1): `Mark(kind, actor, detail)` with the kinds `Breath`, `BreathEffect`, `GazeSave`, `GazeAvert`, `StenchSave`, `AuraSave`, `SpellLike`, `FlightMove`, `ElevationChange`, `Fall` and `FlybyAttack`. It raises the inert hook `ScenarioHooks.Special`; the harness keeps each mark outside the hashed trace (`ScenarioTrace.SpecialRecords`), the soak's special columns count them (`SoakStats.SpecialColumns`), a job that has marks writes them to `Logs/Scenarios/<runId>/<jobId>/special-marks.jsonl` (kind, actor, detail, the seq of the trace event before it, round), and a rules scenario reads them with `TraceView.Specials(kind, by)`, so a step can expect that its mark fired once for the right actor. **Each step marks the ability it builds**, one constant-string call at the point the rule resolves: breath and its failed-save effects (steps 10-11), gaze saves and averted saves (12-13), stench saves (14), spell-like casts (15-17), the other aura saves (18), flying moves, elevation changes, falls and Flyby Attacks (steps 2-8). Until a step adds its marks, its columns read 0.
- **`Character/Creatures/SpellLike/SpellLikeAbility.cs`**: `SpellId`, `UsesPerDay` (0 = at will), `PerHour`, `CasterLevel` (0 = Hit Dice), `SelfOnly`, `MinCharisma` (the gnome's 10), `Notes`. `SpellLikeAbilityState` on `CharacterStats` holds uses left by spell id, with `Grant`, `CanUse`, `Spend`, `Refund` and `ResetForRest`.
- **`Spell/Casting/Core/CastSource.cs`**: `CastSourceKind.SpellLike`, `CastSource.SpellLikeId`, `SpellLikeCasterLevel` and `IsSpellLike`. Request builders `SpellCastRequest.ForUiSpellLike` and an `AiSpellLikeSource` tag on the cloned `SpellData`, cleared by `Clone` as `AiItemSource` is.
- **`AI/Spellcasting/AiSpellLikeCandidates.cs`**, modelled on `AiItemCastCandidates`: stateless, capped by DC5.
- **`Combat/Special/Breath/BreathEffect.cs`**: `BreathEffectKind` (None, Petrify, Condition, Slowed, AbilityDamage, Repel, AttackAcPenalty), the condition, duration dice and bonus, amount and ability. `BreathWeaponDefinition.FailedSaveEffect` holds it. `NPCDefinition.BreathModes` is a list (the primary is index 0) and replaces `SecondaryBreathWeaponDefinition`. `ActionContext.BreathMode` is 0 by default.
- **`AI/Valuation/BreathValue.cs`**: `ThisTurn` (the per-mode value, moved from `DragonAIProfile` and `AIService.DragonBreathValueThisTurn`) and `EffectWeight` (DC2). `AIService.ChooseBreathOption` is the general form of `ChooseDragonOption`: same logic, same `DragonChoice` trace row for dragons.
- **`Combat/Special/GazeRules.cs`**: `IsLooking(looker, gazer)` (alive, not blinded, `CanVisuallyPerceive`, line of effect through `AoESystem.HasLineOfEffectToSpace`, range), `SaveAtTurnStart(looker)`, `ActiveGaze(gazer, target)`, `StanceMissChance`. `GazeStance { Normal, Averted, Shut }` on `CharacterController`, cleared in `ResetForNewCreature`. `AuraAbilityDefinition` gains `IsGaze`, `OwnKindImmune`, `HdCap`, `ImmuneAfterAnySave` and an effect id (petrify, confusion at a caster level, charm person, attack penalty, stun, death, paralysis, fear spell) in place of the enum mapping.
- **`Combat/Special/StenchRules.cs`** and `StenchDefinition` (DC, range, save, condition, duration, living-only, own-kind exempt, poison immunity). The 24-hour ledger sits beside the aura ledger and is cleared in `AIService.ForgetAuraSaveImmunities`.
- **`Grid/AerialMovementRules.cs`** (the name `FlightRules` is taken by the fear-flight file): `FlyManeuverability` and `IsFlying(mover)`, which is state, since a flier may land. Also `MinimumForwardSquares`, `CanHover` and `LandIfStalled`. `NPCDefinition` and `CharacterStats` gain `FlySpeedFeet` and `FlyManeuverability`, and `BaseSpeed` becomes the land speed. From step 7 it also holds Table 2-1's climb and dive costs, the up angle, the level distance between a dive and a climb, and the turn limits with a heading (R12).
- **`Grid/VerticalGeometry.cs`** (static): `HeightSquares(creature)` (its space, DR7), `VerticalGapSquares(a, b)`, `Distance3D(h, v)` (DR10), and the creature-to-creature distance that `CharacterController.GetMinimumDistanceToTarget` and `CalculateDistance` call. `CharacterController.ElevationFeet` has one writer, `SetElevation(feet, reason)`, which traces and notifies the presentation. `SquareGrid.CeilingFeet` holds Q4's ceiling.
- **`Combat/Core/FallingRules.cs`**: `ShouldFall(creature)` (DR13), `Fall(creature, feet, cause)` (DMG p.303's dice through `GameManager.DealDamage` with a new `DamagePackets.Falling`: falling is not a weapon, so damage reduction does not apply) and the stall sequence (DMG p.20).
- **`UI/Presentation/ElevationBadge.cs`** on `TokenView.Body` (DC7). `TokenPicture` gains `ElevationFeet` and `IsFlying`.
- **Tests:**
  - static: `SoakStatsSpecialColumnsTests`, `AerialMovementRulesTests`, `BreathModeTests`, `BreathValueTests`, `GazeRulesTests`, `StenchRulesTests`, `SpellLikeAbilityTests`, `AiSpellLikeCandidatesTests`, `SpellLikeDataTests`, `VerticalGeometryTests`, `TokenPictureElevationTests`, `ReachThreat3DTests`, `DistanceLintTests`, `Area3DTests`, `FallingRulesTests`, `AerialAiTests`;
  - scenarios under `rules/` (per step) and `soak/dmg-specials`.

### Changed members

- **The cast core** (`GameManager.CastCore.cs`):
  - `CheckCastCasterLegality`, `CheckCastGrappleLegality`, `CastStageCost` (no `Spellcasting` needed for an SLA), `CastStageFailure`, `CastStageCounterspell`;
  - `CastComponentRules` and `SpellComponentRules.IsExempt`;
  - `ConsumePendingSpellSlot` and `CastResourceSnapshot`;
  - `CasterLevelRules.For` and `MetamagicModifier`.
- **The AI.**
  - `AIService.ScoreCastableSpells` and `TryExecuteSpellcastAction` (an SLA counts as castable).
  - `GameManager.NPCSetup` (`DefinitionGivesSpells` counts SLAs, so a Caster archetype with SLAs gets `SpellcasterAIProfile`).
  - `AIService.BestSpellValueThisTurn` (the AI-101 fix) reads SLA candidates too.
- **The PC.** `ActionButtonPanel` (the cast gate), `CastActionExecutor.CanStart`, the `ActionIds.CastSpell` `.For` predicate, and `CombatUI.BuildSpellMenuLevels` (a "Spell-like abilities" block with uses left).
- **Breath.**
  - `GameManager.NPCExecuteBreathWeaponForAI`: keep the name, because `ScenarioTrace.CallerFrames` records it. Keep its log text, so existing breath hashes hold.
  - `BreathWeaponActionExecutor`: `Performed` from a returned flag, not from `BreathWeaponUsesToday`.
  - `AIService` routines: Dragon, AggressiveMelee, DefensiveMelee, Grappler, Animal and the ranged routine.
  - `DragonAIProfile` keeps its thresholds as inputs to `BreathValue`.
- **Auras.** `ProcessTurnStartAura` skips gazes; `GameManager.BeginActingTurn` calls `GazeRules.SaveAtTurnStart` for the creature whose turn starts, and the stench pass. `AIService.AuraEffectToCondition` gives way to effect ids.
- **Movement.**
  - `MovementTerrain.IgnoresDifficultTerrain` (or `IsFlying`).
  - `GustOfWindEffect.IsFlyingTarget` (reads `IsFlying`; its size table checked against SPL-252).
  - `SkeletonTemplate` (data instead of tag stripping) and `ZombieTemplate` (MM p.266: a zombie flies clumsily).
  - Every `BaseSpeed` and `EffectiveSpeedFeet` reader that budgets movement goes through DC6.
- **Geometry (steps 3-5).** The choke points of F21:
  - `SquareGridUtils` stays 2D and gains 3D overloads;
  - `GetMinimumDistanceToTarget`, and reach: `GetMeleeMaxAttackDistance`, `CanMeleeAttackDistance`, `ThreatsWith`;
  - `ThreatSystem`: threatened squares at a height, `AnalyzePathForAoOs`, `CrawlArrivalThreateners`; `CombatUtils` flanking;
  - the callers of `RangeCalculator`, `AoESystem.IsWithinCastingRange` and `GetTargetsInArea`;
  - the persistent zones' `IsCellInArea`, the wall effects, and the hand-rolled sites of F21.
- **Occupancy and paths (step 7).** `SquareGrid.CanPlaceCreature` and the cell occupants read heights. `MoveAlongPath`, `MoveToCell`, `FindPathAoOAware` and the charge path carry a height, and `MovementService.CalculateMovementRange` prices climbs and dives.
- **Presentation (step 3).** `TokenView.SyncFromModel` and `ApplyPicture`, `TokenPicture.Capture`, and the keyframe diff in `CombatPresentation`.
- **Data.** New `NPCDefinition` fields (`SpellLikeAbilities`, `BreathModes`, `FlySpeedFeet`, `FlyManeuverability`, `Stench`) go into `NPCDefinition.Clone` and every template's `CopyDefinitionFields` (CRE-023). New per-creature state (SLA uses, gaze stance, stench ledger, flying state, elevation, heading and stall state) is cleared in `ResetForNewCreature` and `GameManager.ResetCharacterSlotForSpawn` (CRE-046).

### Parity rule

Each of these is one function that the PC UI and the AI both call:
- the SLA cast, its uses and its menu entry;
- each breath mode;
- the gaze save, the stance and the active gaze;
- the stench save;
- flight, climbing, diving, landing and falling, and the height a creature holds.

The only actor-specific inputs are the UI's picks and the AI's choice. Every behaviour step has a `Ui`-actor scenario next to its `AI`-actor scenario, unless the step says no PC rule changes. A PC gnome (step 15), a PC-controlled summoned mephit (step 10), a PC with the Fly spell (step 6) and a PC-controlled summoned flier (step 7) are the PC cases.

### Composition with batches 14 and 15

- **`AttackValue`, `AIService.AttackValueThisTurn` and `BestSpellValueThisTurn`.** Breath (step 11), gaze stances (step 13) and SLAs (step 16) are valued in expected hit points on the same scale. The potion trigger of batch 15's DC4 then weighs SLAs through `BestSpellValueThisTurn`.
- **`ChooseAfterStandardAction`.** A breath, an active gaze and an SLA are standard actions; the move after them is unchanged. A flier's move after a standard action may change its height (step 8), and a Flyby Attack splits its move around the standard action (R15).
- **`AiLegal` and `ActorActionSet`.** Each new AI action (breath for every routine, the gaze stance, the active gaze, an SLA cast) joins the legal set in its step, so AI-080 gets no new disagreement kind. The midpoint and the final regression block on a new kind.
- **`AiDecisionTrace` and `AiDecisionTimer`.** Every new term records its value and reason.
  - `FindBestBreathPosition` runs a path search per cell, so step 11 gates it by `HasBreathWeapon`, `IsBreathWeaponReady` and `CanStart` before any search.
  - The specials soak reports `aiTiming` (p50, p95, max per fight; a warning over 50 ms, never a Fail).
- **Grouped turns (`CombatPacing`).** No change. The gaze save at a looker's turn start happens inside that creature's turn start, and grouping never changes a rules outcome.

## Owner questions (the plan applies the default unless the owner answers before the named step)

Numbered within batch 16.

- **Q1. Flight model: answered by the owner on 2026-11-30.** Altitude, with flight and elevation shown on each creature's token ("let's add flight and elevation measurements that can be visible on a character/npc icon"). Steps 2-8 build it, and Q4 asks for the ceiling.
- **Q2. The couatl, the spirit naga and the lich (outside the levels 1-8 tables); before step 19.**
  - **Default:** step 19, last and first to cut, gives them their data through the paths steps 12 and 15-17 build: the couatl's and the naga's innate sorcerer samples and SLAs, the naga's charming gaze, and the lich's fear aura in place of its frightful presence.
  - **Answer "drop"** to leave them for the levels 9+ work.
- **Q3. Spells missing for in-scope SLAs; before step 17. Answered by the owner on 2026-12-02:** "Yes, build three": faerie fire, deeper darkness and suggestion, built at steps 8b and 8c before the midpoint regression. Every other missing spell stays out by the default (DR4).
  - **Default:** leave each such SLA out (DR4) and file the spells: suggestion and deeper darkness (SPL-346), faerie fire, misdirection, gaseous form, speak with animals and others.
  - **The owner may ask step 17 to build suggestion and faerie fire first:** they are the most used (imp, mind flayer, yuan-ti, succubus, drow, the dragons' samples).
  - **The owner asked on 2026-11-30** ("what spells are missing that you need?"); the answer was given in that session, and the owner's choice is pending. The missing spells, from `SpellNames`:
    - with a combat effect: suggestion, deeper darkness, faerie fire, chill metal, gaseous form (a fly speed, now that flight exists) and animal trance;
    - escapes above the spell scope (7th level): greater teleport and ethereal jaunt;
    - no combat effect (the AI would skip them, DC5): misdirection, speak with animals, tongues, pass without trace, water breathing, create food and water, commune, major creation, permanent image, wind walk and create wine.
  - **Corrected and sized on 2026-12-02** (one read-only research pass per spell, in the code and the books; nothing built, and the owner's choice is still pending):
    - soften earth and stone is already in the game, and polymorph is not needed (F6);
    - small: faerie fire (modelled on Glitterdust) and deeper darkness (modelled on Darkness; how Daylight and magical darkness overlap is an owner decision);
    - medium: suggestion (on the bard's `Suggested` condition; needs the language-dependent gate, SPL-334), animal trance (needs concentration on several subjects, SPL-028; only the yuan-ti have it) and chill metal (built with Heat Metal, which deals no damage today, SPL-109; the full rule lacks metal flags and creature weights);
    - large: gaseous form (needs the flight of steps 2-8 and a gate on supernatural abilities) and ethereal jaunt (the game has no ethereal state);
    - greater teleport is small to medium as a reposition; as an escape it is blocked, because no creature but a summon can leave an encounter, and the XP for a foe that escapes needs the owner's ruling.
- **Q4. The battle map's ceiling; before step 7.** The map is an open field with no ceiling (F23), and the DMG leaves ceiling heights to the DM (DMG p.59, the dungeon's default elements).
  - **Default: a 20-ft ceiling for the dungeon encounter tables.** The DMG's own sample chambers are 15 and 20 ft high (DMG p.10 and p.83). It is stored as `SquareGrid.CeilingFeet`, so a later outdoor map can lift it. A Medium flier can then rise to 15 ft, out of reach of Medium foes with 5-ft or 10-ft reach.
  - **Alternative: no ceiling** (open sky). A flier with ranged attacks can then stay far out of every foe's reach.

## Steps

Every C# step runs `bash tools/compile_check.sh` and expects exit=0, errors=0 and the warning baseline (504); a jump is a regression.

Each step keeps the docs true in the same commit:
- **Issues.** Delete fixed entries in `docs/issues/<PREFIX>.md`; update the counts and Top issues in `docs/KNOWN_ISSUES.md`. File new issues at the next free ID: another workflow may have taken IDs since this plan.
- **System docs.** Update `docs/systems/AI.md` (the profile table's couatl and naga row; the breath and SLA sections), `AI_ACTION_COVERAGE.md`, `RULES_COVERAGE.md`, `CREATURES.md`, and the architecture part of each touched subsystem.
- **Rules.** Record each R-reading, DR-reading and design choice in RULES_COVERAGE 4.1, dated at the step that applies it.
- **Recipes.** Update "Add a monster" in `docs/DEVELOPMENT_RECIPES.md` (SLAs, breath modes, gaze, stench, fly speed) at the step that adds the field.

House rules for every step:
- New `.cs` files get their Unity-generated `.meta`; never hand-write one.
- Grep `Assets/Scripts/Tests` before renaming or deleting a member (TST-006). `ChooseDragonOption` is pinned by `SpontaneousCastAvailabilityTests.TestDragonCastFirstFilter`, `ActionIds.Gaze` by `ActionCatalogTests`, the couatl and the naga as Brute by `AIProfileFrameworkTests` and `rules/caster-archetype-without-spells-fights-ai`.
- Write "not verified in Play mode" in commit bodies for anything only read.
- Never mutate a database template.

### Step classes and how they are proven

- **PURE:** no behaviour change. Proven when the static suites match and every hash is equal on `rules/*`, `smoke/*` and the three soaks.
- **NEUTRAL:** adds tests, scenarios, data or docs with no game path change. Proven by the baseline and caster soaks hash-equal and unchanged static verdicts.
- **Behaviour narrow:** changes named creatures or abilities only. Proven by targeted tests, and by each soak being hash-equal or every moved seed's `ScenarioTraceDiff.FirstDivergence` landing on the named change.
- **Behaviour broad:** changes the shared AI, movement or every turn. Proven by targeted tests and every moved seed of the three soaks classified in the step's TESTING 3.2 row.

**TEST BUDGET rule for every step (batch 15's lesson).** Batch 15's final regression found AI-101 and AI-102 in scenarios that the narrow budgets of steps 14 and 15 skipped. So every step runs, in a fresh Play session (`QueueFresh`), at **seeds 1-5**:
1. the new and changed scenarios;
2. **every existing scenario of each subsystem the step touches**, by the globs its TEST BUDGET names;
3. the static suites covering the touched code;
4. the soaks the step names, each as its own batch with `perSession=10`;
5. `rules/specials-spawn-*` (added at step 1: 60 jobs at seeds 1-5, about 8 s). Each of its twelve scenarios holds a known-behaviour pin on an issue this batch closes (CRE-076, CRE-077, AI-033, AI-008, CRE-031, CRE-079, CRE-017, GRID-027; the ghast and mummy ones also pinned CRE-044 until step 1b turned that half into an expectation that every spawned creature lives and the first acts in round 1). The step that closes a pinned issue turns that pin into an expectation of the rule (each such step's Tests list names its pin and what the pin watches); a pin that fails at another step is a regression. The filter needs its `-*`: the bare id `rules/specials-spawn` matches no scenario (`ScenarioCatalog.Find` anchors the id), and `QueueFresh` then refuses the whole call with "no scenario matches", so nothing is queued. The queue script's task text (`_work/queue_b16_workflow.js`, which a step may not edit) names the bare id for step 1 and does not carry this item in its shared TEST BUDGET text: follow this rule, not that text, until the owner or the orchestrator corrects the script. A pin cannot outlive its issue unseen: `SoakStatsSpecialColumnsTests` fails the static pass when a pin names an issue that has no entry in `docs/issues/<PREFIX>.md`.

The soaks are `soak/dmg-random-encounters` 1-50, `soak/dmg-casters` 1-49 and `soak/dmg-specials` 1-48. Never use `soak/*` (it matches all three) or `soak/dmg-*`.

A step whose budget cannot run (Unity unavailable or attached to another project) returns blocked and keeps its edits. Never run scenarios in a Play session that ran static suites.

### Step table

| # | Key | IDs | Class |
|---|---|---|---|
| 1 | `b16-specials-soak` | files F9's gas faults and F6's text faults | NEUTRAL |
| 1b | `b16-nonabilities` | CRE-044 (finding F27; added 2026-12-02; built 2026-12-02) | Behaviour broad |
| 2 | `b16-flight-mode` | GRID-027 (narrowed), CRE-240, CRE-211 (speed parts), SPL-252, CMB-111 (flying part) | Behaviour broad |
| 3 | `b16-elevation-and-token` | GRID-027 (narrowed) | PURE (adds the token display) |
| 4 | `b16-reach-and-threat-3d` | | PURE in play |
| 5 | `b16-areas-3d` | | PURE in play |
| 6 | `b16-falling-and-fly-spell` | the Fly spell | Behaviour narrow |
| 7 | `b16-climb-and-dive` | GRID-027 (closed) | Behaviour broad |
| 8 | `b16-aerial-ai` | | Behaviour broad |
| 8b | `b16-light-and-darkness-spells` | SPL-346 (deeper darkness half), SPL-347 (narrowed), SPL-213, AI-071 (narrowed: the darkness spells); Q3 answered | Behaviour broad |
| 8c | `b16-suggestion-spell` | SPL-346 (closed), SPL-334; Q3 answered | Behaviour broad |
| 10 | `b16-breath-modes` | CRE-077, CRE-282, CRE-017 (breath half), AI-008 (data half), CRE-074 (digester stream) | Behaviour narrow |
| 11 | `b16-breath-for-every-breather` | AI-033, AI-008, AI-037 (text) | Behaviour broad |
| 12 | `b16-gaze-rule` | CRE-076 (narrowed), CRE-174, CRE-220, CRE-112, CRE-147 (gaze parts) | Behaviour broad |
| 13 | `b16-gaze-choices` | CRE-076 (closed but the naga) | Behaviour broad |
| 14 | `b16-stench` | CRE-031 | Behaviour broad |
| 9 | `regression-midpoint` | | Regression |
| 15 | `b16-spell-like-core` | SPL-114, SPL-319 (narrowed), gnome SLAs | Behaviour narrow |
| 16 | `b16-spell-like-ai` | (AI candidates; the Caster archetype rule) | Behaviour narrow |
| 17 | `b16-spell-like-creatures` | CRE-015, CRE-017 (closed), CRE-195, CRE-176, CRE-205 (SLA parts); Q3 answered (the three spells exist since steps 8b and 8c) | Behaviour broad |
| 18 | `b16-sight-and-fear-auras` | CRE-079 | Behaviour broad (cut line) |
| 19 | `b16-out-of-scope-specials` | AI-010 (lich part), CRE-076 (naga part); Q2 default | Behaviour narrow (first to cut) |
| 20 | `regression-final` | | Regression |

**Cut line, in drop order:**
1. Step 19.
2. Step 18.
3. The Flyby Attack half of step 8 (filed if cut).
4. The turn-limit half of step 7 (Table 2-1's turn, backward and reverse columns; filed if cut).
5. The blood-drain half of step 14 (CRE-031 then narrows to blood drain).

The midpoint regression and the rest of steps 1-17, steps 1b, 8b and 8c included, are never cut (the owner ordered 8b and 8c). Steps 3-5 land before step 7: no creature leaves the ground until reach, threat, range and areas are three-dimensional.

### 1. The specials soak (`b16-specials-soak`)

NEUTRAL. Files F9's gas faults (the gold gas, the bronze comment) and F6's SLA text faults where no CRE entry covers them.

1. Add `soak/dmg-specials` to `SoakScenarios`, following DC1. For each group, `SoakScenarios.RequireDmgRow` checks the row exists and names its creature. If a group's row does not exist at the planned level, take the creature's nearest row and record it.
2. Add append-only `SoakStats` columns: `npcBreaths`, `npcBreathEffects`, `gazeSaves`, `gazeAverts`, `stenchSaves`, `auraSaves`, `npcSpellLikes`, `flightMoves`, `elevationChanges`, `falls`, `flybyAttacks`. They are read from trace records the later steps add; until then they are 0. The summary hash leaves them out, and `soak-rows.tsv` gains columns only at its end.
3. Add `rules/specials-spawn-<slug>` (one scenario per group, so one job per group and seed; filter `rules/specials-spawn-*`): each group spawns its creature with its special configured, and its expectations are `ExpectKnown` on the issue each later step closes.
4. File the F9 gas data faults (CRE, next free) and any F6 SLA list fault that no CRE entry covers. (The plan asked for a separate doc-only commit; the queue commits once per step, so they are in the step's commit.)

**Built 2026-12-01** (TESTING 3.2 and 3.5; not committed at writing).
- **The soak and its columns** are as items 1-2 say. The columns count marks (`SpecialTrace.Mark`, Architecture), and no rules code marks one yet.
- **The scenarios** are in `Tests/Scenarios/Catalog/SpecialsScenarios.cs`. The spawn's facts are read in `OnSetup` and carried by the trace's `generated` event, so they exist even when no turn is taken.
- **The pins and the step that flips each:** basilisk, medusa and umber hulk, CRE-076 (the gaze's line comes from the generic aura at the gazer's own turn; step 12); ghasts, CRE-031 (no stench save; step 14) and CRE-044; mummy, CRE-079 (Frightened for 4 rounds; step 18) and CRE-044; behir, AI-033 (does not breathe; step 11); gorgon, CRE-077 (no damage and no failed-save effect; step 10); brass wyrmling, AI-008 (does not breathe against fire-immune foes; step 11); fire mephits, CRE-017 (no breath weapon; step 10); barghest, CRE-017 (nothing to cast; step 17); lantern archons and manticore, GRID-027 (no fly speed; step 2).
- **Three pins watch a member by the name this plan gives it,** because no such member exists yet: the gorgon's fails when `BreathWeaponDefinition` gains a public member whose name contains "Effect" (`FailedSaveEffect`), and the two fliers' fail when `CharacterStats` gains `FlySpeedFeet`. A step that names its member differently flips the pin by hand.
- **Filed:** CRE-318 (the gold weakening gas data), CRE-319 (the `SecondaryBreathType` comments) and CRE-320 (the spell-like ability text of the quasit, the yuan-ti pureblood, the barghest, the lantern archon and the fire mephit; the annis and the dretch were already covered by CRE-154 and CRE-089). The other F6 creatures' texts were not re-read; step 17 re-reads each MM entry.
- **Found:** F27 (the undead spawn dead, CRE-044).
- **Added by the step's review (2026-12-01):**
  - The marks are data a step can read, not only counts: a job with marks writes `special-marks.jsonl` beside `caststages.jsonl`, `TraceView.Specials(kind, by)` gives them to expectations, and a mark no column counts as meant (an unknown kind, or an "npc" kind by a creature the trace had not keyed) is a note on the job (`SoakStats.SpecialMarkNote`).
  - Every pin also requires that the job holds no mark of its ability's kind, so the step that adds the marks fails the pin whatever its member or log line is called. The gazers' pin now asserts that the aura line falls in the gazer's own turn (the last `turn_start` before it is `e1`).
  - `SoakScenarios.PrepareSpecialGroup` fails setup when the row needs a stand-in or spawns anything but the group's creature, so the soak cannot measure another creature unseen.
  - `soak-rows.tsv` gains `npcMaxTurns` after the special columns (column 32), so a merged report's `npc.dc3` gives the DC1 fallback measure; a row from before it is counted as `jobsNotMeasured` (TST-051 fixed). The eleven special columns are fixed by index: a later column goes after `npcMaxTurns`.
  - `SoakStatsSpecialColumnsTests` checks that every pin names an open issue.

Tests: `SoakStatsSpecialColumnsTests` (the hash ignores the new columns); the new scenario; the specials soak recorded as the batch's specials baseline.

TEST BUDGET: `rules/specials-spawn-*` and `rules/npc-caster-spawn-has-spells` at seeds 1-5; `SoakStatsColumnsTests` and the new suite; `soak/dmg-random-encounters` 1-50 and `soak/dmg-casters` 1-49 (both hash-equal with the hash baseline); `soak/dmg-specials` 1-48 recorded.

### 1b. Creatures without a Constitution or Strength score (`b16-nonabilities`)

Added 2026-12-02 after step 1's finding F27. IDs: CRE-044. Behaviour, *broad*: fifteen undead and constructs that spawned dead now live and fight. Never cut: steps 14 and 18 need a live ghast, mummy and allip.

1. Re-read the MM's rule for a missing ability score before building: the glossary entry on nonabilities, the undead type (p.317), the construct type (p.307) and the incorporeal subtype (p.311). Record in RULES_COVERAGE what a creature with no Constitution and one with no Strength has by RAW: the modifier that applies, the immunities the book gives with it, and which modifier an incorporeal creature with no Strength adds to its attacks.
2. Store the missing scores as `CharacterStats.NO_SCORE` in the fifteen definitions CRE-044 lists: CON for all of them, and STR for the six incorporeal ones. Grep `CON = 0` and `STR = 0` in the `NPCDatabase_*` files for any other creature whose MM entry prints a dash. Check `NPCDefinition.Clone`, the templates' `CopyDefinitionFields` and the summoned copies.
3. One reading of "no score" for every reader, for PCs and NPCs alike:
   - `CharacterStats.GetModifier` and `IsAbilityReducedToZero`, and `CharacterController.CheckAbilityScoreZeroEffects`: a missing score is not a score of 0, so nothing dies or falls helpless from it;
   - ability damage, drain and penalties aimed at a missing score do nothing;
   - grep every reader of CON and STR that could misread `NO_SCORE`: Fortitude saves, Concentration, the hit point formula (`ClassProgression.HitPointConstitutionModifier` already treats it, CHR-001), carrying capacity and load, the grapple, trip and bull rush modifiers, and the melee attack and damage of an incorporeal creature.
4. Turn the CRE-044 half of the pins `rules/specials-spawn-ghasts` and `rules/specials-spawn-mummy` into an expectation that the creature is alive at its first turn. Their CRE-031 and CRE-079 halves stay as pins for steps 14 and 18.
5. Re-record the specials soak: groups 4 and 5 now fight, so their rows become the baseline for the later steps, and step 1's fallback measure (12 of 48 jobs ended before an Enemy actor's second turn) is measured again.
6. Delete CRE-044 and update the entries that name it (the incorporeal deflection entry says the fault hides its gap). File, do not fix, the other faults that show once these creatures live (CRE-051, undead and constructs at 0 hit points, is the known one).

Tests:
- `NonabilityRulesTests`: each of the fifteen definitions spawns alive, not helpless, with the MM's hit points and a Fortitude save computed without a Constitution penalty; a missing score takes no ability damage or drain;
- `rules/undead-spawns-alive-ghast`, `-mummy`, `-allip` and `-wraith`, each fighting at least one full round.

TEST BUDGET:
- scenarios at seeds 1-5: `rules/specials-spawn-*`, `rules/*undead*`, `rules/*turn*`, `rules/*incorporeal*`, `rules/*drain*`, `rules/*ability-damage*`, `rules/*poison*`, `smoke/*`, and the new scenarios;
- static: the new suite, `NpcSlotReuseTests`, and the suites that read NPC ability scores;
- the three soaks, every moved seed classified. The undead rows of the baseline soak fought nothing before this step, so their outcomes are new: record the Victory, Defeat and Stalemate counts beside step 1's.

**Built 2026-12-02** (TESTING 3.2 and 3.5, RULES_COVERAGE 4.1; not committed at writing).
- **Rules:** MM p.312, p.317, p.307 and p.311 re-read and recorded in RULES_COVERAGE 4.1 ("Nonabilities"): a missing score is not a score of 0, its modifier is +0, and a creature without Strength adds its Dexterity modifier to its melee attacks. Delegated RAW readings: the ghost keeps the base creature's Strength (MM p.117: the sample's 16, so the ghost is not one of the "six incorporeal" STR rows; its touch is CMB-218); the wight and the four custom undead (`skeleton_warrior`, `skeleton_archer`, `zombie_shambler`, `wight_dreadwalker`), which stored Constitution 10, have none either; a bonus or penalty to a missing score is not applied at all.
- **Data:** CON `NO_SCORE` in the fifteen entries and the five above; STR `NO_SCORE` in the allip, greater shadow, shadow, spectre and wraith. No definition stores a Strength or Constitution of 0. `NPCDefinition.Clone` and `CopyDefinitionFields` copy the fields as they are; `CreatureTemplateFramework.ApplyStatAdjustments` leaves a missing score missing.
- **Readers:** `CharacterStats.SyncAbilityScoreWithBonuses`, `NaturalAbilityScore`, `GrantInherentBonus` and `SetEnfeeblementStrengthPenalty` leave a missing score alone; `StatusEffectManager.ApplyStatBonus` and `GameManager.ApplyStatBuff` skip a buff to one; Death Knell's +2 and Divine Power's +6 Strength need a Strength score; the new `CharacterStats.MeleeAttackAbilityModifier` (Strength, or Dexterity without one) feeds `AttackCalculator.GetAttackAbilityModifier`, the melee touch attacks (`CombatCalculationService.MeleeTouchAttackBonus`, `SpellcastingComponent.GetMeleeTouchAttackBonus`, the touch spell attack) and `GetManeuverMeleeTouchAttackModifier`; since the step's review the attack estimates and labels read it too (`CharacterStats.AttackBonus`, `GetMeleeAttackBonus`, `GetNaturalAttackBonus`, `AIProfile.ExpectedWeaponDamage`'s attack term, `CharacterInfoPanel`). Hit points (`ClassProgression.HitPointConstitutionModifier`), the Fortitude save, ability damage and drain (`CharacterController.ApplyAbilityDamage`/`ApplyAbilityDrain`) and `IsAbilityReducedToZero` already read `NO_SCORE` as no score.
- **Tests:** `NonabilityRulesTests` (148 assertions since the review, Play mode); `rules/undead-spawns-alive-ghast`, `-mummy`, `-allip`, `-wraith` and the Ui twin `-ghast-ui` (`Tests/Scenarios/Catalog/NonabilityScenarios.cs`, 25 Pass at seeds 1-5); `rules/specials-spawn-ghasts` and `-mummy` expect every spawned creature alive with the first acting in round 1, their CRE-031 and CRE-079 pins kept.
- **Soaks:** the baseline soak's seeds 24 and 36 (allip) and the specials soak's groups 4 and 5 moved, each first at the undead's spawn (CRE-044); the caster soak is hash-equal. The specials baseline is now 30 Victory, 14 Defeat, 4 Stalemate (step 1: 35, 9, 4), groups 4 and 5 fight, and DC1's fallback measure is 4 of 48 (step 1: 12). The baseline soak is 47 Victory, 3 Stalemate (49, 1).
- **Found:** CRE-321 filed (no immunity to Fortitude-save effects or energy drain without a Constitution score; widened by the review to ability damage and drain to the scores the creature has); the review filed CRE-322 (a nonability's automatic check and Reflex failures; the shrieker keeps Str 1 and Dex 1, a delegated RAW reading) and CRE-323 (an undead's Charisma for Concentration); CMB-078 seen (the AI party never targets the allip: two baseline soak Stalemates; relevant to step 18's allip babble), CRE-051 seen (a ghast at -3 hp is Dying, not destroyed), CRE-079 seen (the despair and the babble fire again every turn). The task's `rules/*drain*` and `rules/*ability-damage*` match no scenario.

### 2. Flight as a movement mode (`b16-flight-mode`)

IDs: GRID-027 (narrowed), CRE-240, CRE-211 (speed parts), SPL-252, CMB-111 (its flying part). Behaviour, *broad*. Q1 answered (altitude); every creature is still at elevation 0 in this step.

1. Add `FlySpeedFeet` and `FlyManeuverability` to `NPCDefinition` (Clone and `CopyDefinitionFields`) and to `CharacterStats`, and set them from the MM for every in-scope flier (F18). Re-read each MM entry: the stored comments were never checked against it. `BaseSpeed` becomes the land speed, and a flier with no land speed gets 0.
2. Add `AerialMovementRules.IsFlying`. A creature with a fly speed is flying unless it has landed, is prone or helpless, or carries more than a light load (R10). At elevation 0 a flier flies low (DR7).
3. `MovementTerrain.IgnoresDifficultTerrain` is true for a flying mover, so every ground effect, difficult-terrain test and charge-path test frees it (R10, DR7). Web, Solid Fog and walls still hold it.
4. DC6: `SpeedFeetFor(mode)` is read by every movement, charge, withdraw and run budget.
5. `GustOfWindEffect` reads `IsFlying`; the size table is checked against SPL-252. The skeleton and zombie templates use the data (MM p.225 and p.266).
6. Delete every `Fly`/`FlyNN` tag reader and the comment-only speed claims.
7. CMB-111's flying part: `GetManeuverStabilityBonus` returns 0 while the creature flies (PHB p.15).
8. Record R10 and DR7 in RULES_COVERAGE 4.1.

Tests:
- `AerialMovementRulesTests`: the data matches the MM for every in-scope flier; `IsFlying` by load and state;
- `rules/flier-ignores-grease-ai` and its Ui twin;
- `rules/flier-charges-over-entangle`;
- `rules/gust-of-wind-flier`;
- `rules/stability-lost-while-flying`.
- **Pins to turn** (step 1, TEST BUDGET rule item 5): `rules/specials-spawn-lantern-archons` and `-manticore` (GRID-027). Each pins the land `BaseSpeed` (12 and 6 squares), the manticore's unread `Fly50` tag, that `CharacterStats` has no public member named `FlySpeedFeet` (read by reflection) and that the job holds no `SpecialTrace.FlightMove` mark. If the fly speed gets another name or sits on another type, the reflection half does not fail by itself, and a flier that does not move in round 1 marks nothing: turn both pins by hand into expectations of the fly speed and maneuverability (60 ft. perfect, 50 ft. clumsy).

TEST BUDGET:
- scenarios at seeds 1-5: `rules/movement-*`, `rules/charge-*`, `rules/*grease*`, `rules/*web*`, `rules/*entangle*`, `rules/zone-*`, `rules/maneuver-trip*`, `rules/stability-trip*`, `rules/*wild-shape*`, `rules/alter-self-*`, `rules/breath-single-action-dragon-*`, `rules/flier-*`, `rules/gust-*`, `rules/stability-*`, `smoke/*`;
- static: `MovementLegalityTests`, `GustOfWindRulesTests`, `FlankingReachRulesTests`, `ActionPanelParityTests`, `NpcSlotReuseTests`, the new suite;
- the three soaks, every moved seed classified.

**Built 2026-12-02** (TESTING 3.2 and 3.4, RULES_COVERAGE 4.1; not committed at writing).
- **Renames against this plan:** the rules class is `Grid/AerialMovementRules.cs` (`FlightRules` is taken by the fear-flight file, `Combat/Behaviors/FlightRules.cs`), with the enums `FlyManeuverability` (None, Clumsy to Perfect) and `MovementMode` (Land, Fly) beside it; DC6's accessor is `CharacterStats.SpeedFeetFor(MovementMode)`, which `EffectiveSpeedFeet` (and so `MoveRange` and every movement, charge, withdraw and run budget) reads for `AerialMovementRules.CurrentMode`; Haste's all-modes bonus is `CharacterStats.AllModesSpeedEnhancementFeet`; Gust of Wind's flying table is `GustOfWindEffect.IsFlyingTarget` and `FlyingBlowback`, and the spell gained the Air descriptor (`SpellDescriptor.Air`, needed by its own text and the tests).
- **Item 2 changed:** "unless it has landed" has no state yet (landing by choice is step 7), so `IsFlying` reads: it can fly (a fly speed, no more than a light load, not prone, helpless, unconscious or dead) and its fly speed is at least its land speed (a creature moves in its faster mode, flight on a tie). A janni (fly 20, land 30) therefore walks. Recorded with DR7 and DR12 in RULES_COVERAGE 4.1 as delegated RAW readings, with armor and load slowing a fly speed as any speed (PHB p.123, p.162), Haste on every mode capped at the mode's speed (PHB p.239; the land cap is SPL-282) and Longstrider on land only.
- **Data:** `NPCDefinition.FlySpeedFeet` (feet) and `FlyManeuverability`, in `Clone` and every template's `CopyDefinitionFields`, copied to `CharacterStats` by `GameManager.NPCSetup`; 50 entries set from their MM speed lines with a `// MM p.N` comment, `BaseSpeed` now the land speed (0 for the allip, juvenile arrowhawk, small and medium air elementals, greater shadow, lantern archon, shadow, vargouille, wraith and will-o'-wisp); the ten mephits through `MephitBase` (MM p.181-185); the dragons through `DragonData.GetFlySpeedFeet` and `GetLandSpeedSquares` (MM p.70-87, every colour's printed table; `DragonAgeStats.BaseSpeed` is no longer read). Wild shape and Alter Self give a form's fly speed, at most 120 ft (PHB p.197, p.263), and restore it on reverting; the lycanthrope template copies it. The skeleton template drops a winged base creature's fly speed (MM p.225); the zombie keeps it at clumsy (MM p.265; this plan said p.266). No "Fly" or "FlyNN" tag and no reader of one remains.
- **Rules:** `MovementTerrain.IgnoresDifficultTerrain` is true for a flier, so the path cost, the 5-foot step, the charge line and the ground zones' own effects (`ZoneHindersMovement`, read by `GreaseStepHook` and `EntangleAreaEffect`) free it; a Web still holds it and Solid Fog still hinders it. `GetManeuverStabilityBonus` returns 0 while flying. `SpecialTrace.FlightMove` is marked at the end of `CharacterController.MoveAlongPath` (the step executor of a creature's own movement), not in `NotifyCharacterMovement`, whose `markAsMoved` filter missed the PC move and the charge.
- **Tests:** `AerialMovementRulesTests` (101, Play mode), `MovementLegalityTests` (+1, a flier's square question), `GustOfWindRulesTests` (+6, the flying table by size); `Catalog/FlightScenarios.cs` with `rules/flier-ignores-grease-ai`, `-ui`, `rules/flier-charges-over-entangle`, `rules/gust-of-wind-flier`, `rules/stability-lost-while-flying` (25 Pass at seeds 1-5); the `-lantern-archons` and `-manticore` pins turned into expectations (`Pin.KnownIsRule`), and the specials-spawn facts carry `flySpeed`, `flying` and `moveRange`.
- **Soaks:** every moved hash is a flier's spawn speed (baseline 5, caster 10, specials 12). The baseline soak is 47 Victory, 1 Defeat, 2 Stalemate (the locust swarm's Stalemate became a Defeat); the caster soak 37 Victory, 12 Defeat; the specials soak 31 Victory, 14 Defeat, 3 Stalemate. The caster soak's decision time rose with the fliers' move ranges (p95 22.6 to 39.6 ms; AI-019 updated).
- **Not built here, for later steps or filed:** altitude and everything three-dimensional (GRID-027, steps 3-8); the Fly spell is not in the game and the flying items set no fly speed (`CharacterStats.WondrousHasFlight` and `WondrousFlightSpeed` are written by `Inventory` and read by nothing that moves; GRID-027); Wind Wall's Tiny-flier clause is text only; the zombie template's -10 ft (CRE-283) and Haste's land cap (SPL-282) stay open; `AnimalCompanionTemplate.BaseSpeed` holds folded fly speeds (the eagle's 16) but is not read by a spawn.
- **Review (2026-12-02):** `IsFlying` compares the modes' speeds before the condition, Slow and Solid Fog multipliers (`CharacterStats.ModeSpeedBeforeConditionsFeet`), so a condition never switches the mode (a dazed janni stayed "flying" on a 0-0 tie); `AllModesSpeedEnhancementFeet` reads Haste without allocating (`BonusLedger.BestOfTypeFromSource`); `JumpSpeedModifier` reads the land speed (PHB p.77); new `NPCDefinition.FliesWithoutWings` (21 MM entries: the genies, archons, bralani, air elementals, incorporeal undead, will-o'-wisp, invisible stalker, nightmare, ogre mage, yeth hound, beholder and gauth) decides the skeleton's flight on every path (the caller's `hasWings` is no longer read, so the registry path agrees; MM p.225) and gates a polymorph form's flight (PHB p.197); a zombie of a creature with no land speed keeps none; the stability-while-flying rule for non-dwarves and the monk's fast movement on land only are delegated RAW readings in RULES_COVERAGE 4.1. New scenarios `rules/flier-charges-over-entangle-ui`, `rules/gust-of-wind-flier-cast`, `rules/stability-lost-while-flying-ui`; `AerialMovementRulesTests` 110. Every soak hash unchanged by the review; the caster soak's p95 38.0 ms (39.6 before the review).


### 3. Elevation and the token display (`b16-elevation-and-token`)

IDs: GRID-027 (narrowed). PURE, with a new display: every creature stays at elevation 0 in play, so every hash is equal; fliers' tokens gain the badge (DC7).

1. `CharacterController.ElevationFeet`, written only by `SetElevation(feet, reason)`, which traces the change and notifies the presentation. It is cleared in `ResetForNewCreature` and `GameManager.ResetCharacterSlotForSpawn` (CRE-046). `SquareGrid.CeilingFeet` (Q4) is added here and read from step 7 on.
2. `Grid/VerticalGeometry` (DR7, DR10): heights from the space, the vertical gap and the 3D distance. `GetMinimumDistanceToTarget` and `CalculateDistance` add the vertical term, which is 0 when both creatures are on the ground.
3. The badge (DC7): `ElevationBadge` on `TokenView.Body`, in the style of the summon's "[S]" badge. `TokenPicture` gains `ElevationFeet` and `IsFlying`, set in `Capture` and shown by `ApplyPicture`, and `CombatPresentation`'s keyframe diff records a height-only change. Live and held playback show the same values. The `CombatUI` texts that show a creature's details add its fly speed, maneuverability and elevation.
4. A scenario seam places a creature at a height (`ScenarioBuilder` and `Tweak`; `ScenarioHooks` stays null outside the harness), for the tests of steps 4-6.
5. Record DR7 and DR10 in RULES_COVERAGE 4.1.

Tests:
- `VerticalGeometryTests`: heights by size; the gap; DR10's table; with both creatures on the ground, equal to today's distance for every pair of squares on a 10-by-10 board;
- `TokenPictureElevationTests`: the capture and apply round trip; a height-only change makes a keyframe;
- `rules/elevation-badge-flier` (Ui and AI actors): the token picture shows the flight marker and "0 ft" for a lantern archon, and a placed height for a scripted flier.

TEST BUDGET:
- scenarios at seeds 1-5: `rules/flier-*`, `rules/slot-reuse-*`, `rules/summon-*`, `rules/combat-end-*`, `rules/elevation-*`, `smoke/*`, and `smoke/*` again with the option `group=pair` (grouping on and off stay equal in hash and presentation);
- static: `NpcSlotReuseTests`, the presentation suites (find them by grepping `Assets/Scripts/Tests` for `TokenView` and `CombatPresentation`), the new suites;
- the three soaks, hash-equal.

**Built 2026-12-02** (TESTING 3.2 and 3.4, RULES_COVERAGE 4.1; not committed at writing).
- **Names:** no renames against this plan. `CharacterController.ElevationFeet` (private setter) and `SetElevation(feet, reason)`: it normalizes to 5-ft steps and never below 0, returns when unchanged, marks `SpecialTrace.ElevationChange` (only while `ScenarioHooks.Special` is set) and refreshes the token (`TokenView.RefreshElevationBadge`). `ResetForNewCreature` clears it, and `GameManager.ResetCharacterSlotForSpawn` calls that, so one clearing site serves both. `SquareGrid.CeilingFeet` defaults to `DefaultDungeonCeilingFeet` (20) and is not read yet. `Grid/VerticalGeometry.cs`: `SpaceHeightFeet`, `HeightFeet`, `HeightSquares`, `NormalizeElevationFeet`, `VerticalGapSquares`, `Distance3D`, `Chebyshev3D`, `CreatureDistanceSquares`; `GetMinimumDistanceToTargetSquares` ends in `CreatureDistanceSquares`, so `GetMinimumDistanceToTarget` and the private `CalculateDistance` (which calls it) both add the vertical term, and two creatures on the ground get the old horizontal value back unchanged.
- **Reading:** DR10's Chebyshev count (adjacency and reach) is the larger of H and V, the 5-10-5 distance the larger plus half the smaller; recorded in RULES_COVERAGE 4.1 with DR7.
- **Display:** `UI/Presentation/ElevationBadge.cs` is a component on `TokenView.Body` owning a `TextMesh` child below the token, added on first use (a walker never gets one): "FLY n ft" for a flier, "n ft" for a creature off the ground, nothing otherwise. `TokenPicture` and `TokenKeyframe` carry `ElevationFeet` and `IsFlying` (`SameAs` and `DiffersOnlyInPosition` compare them; `Encode` appends `|el=` only when a badge shows). `ElevationBadge.DetailText` feeds the panels' speed line (`CharacterInfoPanel`), the character sheet's speed line (`CharacterSheetUI`) and the hover tooltip's Movement line (`CharacterHoverTooltipUI`).
- **Seam:** `ScenarioBuilder.Elevation(key, feet)` (`ActorSpec.ElevationFeet`), applied by `ScenarioRunner` right after the actor's Tweak; the special-mark hook is installed after setup, so a setup height leaves no mark.
- **Tests:** `VerticalGeometryTests` (294, the math in either mode, the controller checks in Play mode), `TokenPictureElevationTests` (43, Play mode), `NpcSlotReuseTests` +5 (`TestElevationClearedOnRespawn`), `Catalog/ElevationScenarios.cs` with `rules/elevation-badge-flier`, `-ui` (10 Pass at seeds 1-5).
- **Review fixes (2026-12-02):** `AerialMovementRules.IsFlying` reads the height (aloft, a creature that can fly is flying; DR7 amended), so a janni placed at 10 ft shows "FLY 10 ft"; `ResetCombatStateForNextEncounter` grounds every continuing party member (`NpcSlotReuseTests.TestElevationClearedAtEncounterReset`); `DetailText` shows the effective fly speed with the base when they differ ("fly 90 ft. (good; base 60)") and says "on the ground" only at elevation 0; the character sheet's speed line adds it too; `rules/elevation-badge-flier` adds the janni, `-ui` a slow-flier check and a required panel check (`panelChecked`); DR10's Chebyshev count is RAW-backed only up to 10-ft reach (GRID-008 extended; step 4 applies the fix).
- **Not built here:** no rules code raises a creature (steps 6-7), nothing reads `CeilingFeet` (step 7). The creature-to-creature checks (`ThreatensWith`, weapon reach and range, `AttackLegality`, unarmed reach, fog concealment) already read a scenario-placed height through `GetMinimumDistanceToTarget`; the square-based ones (`ThreatSystem.GetThreatenedSquares`/`IsSquareThreatened`, `AnalyzePathForAoOs`, `CombatUtils` flanking, areas, spell ranges) do not until steps 4-5, so a placed height gets mixed answers until then. Not checked by hand: the badge's look.

### 4. Reach, threat and range in three dimensions (`b16-reach-and-threat-3d`)

IDs: none closed (part of GRID-027's altitude). PURE in play: every creature is still on the ground, so every hash is equal; the new behaviour shows only for creatures that scenarios place at a height.

1. Reach and threat by DR10. `GetMeleeMaxAttackDistance`, `CanMeleeAttackDistance` and `ThreatsWith` read the 3D creature distance. `ThreatSystem` threatens a square at a height (`GetThreatenedSquares`, `IsSquareThreatened`, `GetThreateningEnemies`), and `AnalyzePathForAoOs` and `CrawlArrivalThreateners` read the mover's heights along its path. `CombatUtils` flanking follows DR15.
2. Higher ground (R14, DR14): one term in `CharacterController.BuildAttackBonus` (CMB-043), traced.
3. Range by DR10:
   - weapon range and range increments: `IsTargetInWeaponRange`, `IsTargetInThrownWeaponRange`, `AttackLegality`, `CombatFlowService` and the off-hand thrown path;
   - spell range to a creature: `AoESystem.IsWithinCastingRange` gains a creature overload;
   - auras and emanations measured by distance: the aura of courage, bardic music, turn undead, `EmanationEffectData` and the domain powers.
4. Every hand-rolled rules site of F21 moves onto the primitives. `DistanceLintTests`, modelled on `OmniscienceLintTests`, fails on new hand-rolled distance math in rules code.
5. Charge: the end square must put the target in reach in 3D. The line rule is unchanged until step 7 lets the charger change height.
6. The AI reads the same functions, so an AI-run attacker never declares a melee attack on a creature out of its reach in 3D (owner rule, 2026-10-29), and the legal set agrees (AI-080: no new disagreement kind).
7. Record R14, DR14 and DR15 in RULES_COVERAGE 4.1.

Tests:
- `ReachThreat3DTests`: reach 5 and 10 ft against heights 0-20 ft; threatened squares at a height; flanking from above and below; higher ground;
- `DistanceLintTests`;
- `rules/reach-flier-above-ui` and `-ai` (a flier placed at 10 ft: a Medium foe's sword cannot reach it, a longspear can);
- `rules/aoo-flier-passes-over`;
- `rules/higher-ground-plus-one`.

TEST BUDGET:
- scenarios at seeds 1-5: `rules/movement-aoo*`, `rules/aoo-*`, `rules/reach-*`, `rules/*flank*`, `rules/charge-*`, `rules/ranged-*`, `rules/thrown-*`, `rules/rapid-shot*`, `rules/reload-*`, `rules/bard-*`, `rules/turn-undead*`, `rules/aura-*`, `rules/aid-another*`, `rules/ai-*`, `rules/shared-square*`, `rules/elevation-*`, `smoke/*`;
- static: `FlankingReachRulesTests`, `AttackValueTests`, `ActionPanelParityTests`, `OmniscienceLintTests`, step 3's suites, the new suites;
- the three soaks, hash-equal.

**Built 2026-12-02** (TESTING 3.2 and 3.4, RULES_COVERAGE 4.1; not committed at writing). CMB-232 fixed for weapon attacks (higher ground had no attack term; melee touch attacks are listed in CMB-235 and CMB-172); GRID-027 narrowed; GRID-008's vertical half fixed, its horizontal half left open (below). The step's review (2026-12-02) put five sites back on the anchor measure, made DR15 literal, fixed GRID-008's vertical half and filed SPL-355 and AI-103 (below).
- **Names (additions; the plan's `ThreatsWith` is `CharacterController.ThreatensWith`):** `VerticalGeometry.VerticalGapToBandSquares` (`GroundBandHeightFeet`), `SpaceDistanceSquares`, `AnchorDistanceSquares`, `AnchorToCellDistanceSquares`, `IsOnHigherGround`, `MeleeHigherGroundBonus` (`HigherGroundMeleeBonus` = 1); `SquareGridUtils.MinDistanceBetween`; `CharacterController.GetMinimumDistanceToTargetFrom(anchor, target, chebyshev)` (a creature as if its anchor stood elsewhere, at its own height), `GetMinimumDistanceToCell(cell, cellElevationFeet, chebyshev)` (a 5-ft cube) and `GetMinimumHorizontalDistanceToCell`; `ThreatSystem.GetThreatenedSquaresAgainst(threatener, mover)`, `GetThreatenedSquaresAt(threatener, bottomFeet, heightFeet)` and `GetThreatenedSquaresAtGap(threatener, v, log)` (`GetThreatenedSquares` is now the set against a Medium creature on the ground); `AnalyzePathForAoOs(..., pathElevationsFeet = null)`; `CombatUtils.IsFlankingAcrossHeights(squares1, bottom1Feet, height1Feet, squares2, bottom2Feet, height2Feet, targetSquares, targetBottomFeet, targetHeightFeet)`; `CasterLevelRules.DistanceToTargetFrom(caster, casterSquare, target)`; `VerticalGeometry.Combine` changed (below); `AoESystem.IsWithinCastingRange(caster, target, rangeSquares)`; `AttackBonusBreakdown.HigherGroundBonus`.
- **Item 1:** `GetMeleeMaxAttackDistance`, `CanMeleeAttackDistance` and `ThreatensWith` (the plan's `ThreatsWith`) already read the 3D distance through `GetMinimumDistanceToTargetSquares` (step 3); the threatened squares are built per vertical gap (V does not depend on the horizontal square), `IsSquareThreatened`, `GetThreateningEnemies`, `GetSquaresThreatenedByEnemies` and `CrawlArrivalThreateners` ask the set against the mover, and the AoO path keeps a set per gap with the mover's heights along the path (none changes height yet). The AI's threat facts (`KnowledgeFacts.ThreatensSpaceOf`, `ThreatensAllyInNeed`) and `TurnOptionValue.FoeReach` use the same sets. Flanking: when either flanker's space is above or below the target's, `IsAttackerFlankingFromPosition` applies DR15 literally (`IsFlankingAcrossHeights`: each space a box, the line between the centres of any 5-ft cubes of the two flankers' spaces must enter and leave the target's box through opposite faces, an edge or corner counting for each face it lies on, PHB p.153); when both are level with the target the 2D tolerant test stands (CMB-231). A flier above and to the west therefore does not flank with a foe to the east, one straight above flanks with one straight below. The same-square exclusion applies at the same height only. GRID-008's vertical half: `VerticalGeometry.Combine` with the Chebyshev metric across a height takes the larger of H and V only up to 2 squares (PHB p.137, p.149: the 10-ft exception) and the 5-10-5 count beyond, so the threat sets and the creature distance no longer let a 15-ft reach reach H 3, V 3 (PURE: V is 0 on the ground).
- **Item 2:** one term, `HigherGroundBonus` in `BuildAttackBonus` (melee only), shown as "higher ground" in the attack breakdown only when it is not 0, so a fight on the ground logs nothing new.
- **Item 3:** weapon and thrown range, `AttackLegality`, `CombatFlowService.CalculateRangeInfo`, the off-hand thrown path, bardic music and turn undead were already 3D since step 3 (they call `GetMinimumDistanceToTarget`); `CasterLevelRules.DistanceToTarget` (spell range to a creature), the aura of courage (`SaveRules`), the domain turnings, Halt Undead, the ghoul touch's stench, `EmanationEffectData`, `AlignmentDetectionEffectData`, the Flaming Sphere, the counterspell range, `TeamUtility.GetClosestEnemy`, `SpellTargetingService` and Animate Rope now measure through the primitives, each in the metric and from the squares it used on the ground (the review, 2026-12-02: the emanations, alignment detection, the domain turnings, Halt Undead and the stench had moved to the creature's nearest square, which changes a Large creature's membership on the ground; they are back on the anchor square with the vertical term, `AnchorToCellDistanceSquares` and `AnchorDistanceSquares`, in the Chebyshev count, and the move to the space and the 5-10-5 count is SPL-355, with step 5's DR11). The PC target highlight's creature test and the AI's touch approach square read the cast core's measure (`DistanceToTarget`, `DistanceToTargetFrom`), so neither offers or walks to a flier the range test refuses; confusion's and charm's nearest creature add the vertical term to their anchor counts; Whirlwind Attack's targets and the dwarven thrower's melee use need a vertical gap of at most 1.
- **Item 4:** the F21 sites in rules code moved; the ones left are the AI's own estimates and preferences (step 8), the compulsion moves' 2D destination choices (GRID-030), the grapple move's direction priority, the spawn layout and the Insect Plague cell connectivity, each counted per file with its reason in `DistanceLintTests.Allowed`: the lint fails over or under a count. The review widened its forms to any grid count, `Vector2(Int).Distance` or `IsAdjacent` with a creature's anchor square as an argument (a cell-to-creature count such as the NPC 5-foot step's), which brought in the moves and placements on the ground (step 7), the cell targets and areas (step 5), the 2D adjacency prefilters followed by the height test, the AI's Dimension Door escape and Spiritual Weapon's retarget: 76 sites in 37 files. It is a ratchet on textual forms, not a guarantee (a difference held in a local is not seen). A wall cell stays a horizontal distance (`GetMinimumHorizontalDistanceToCell`) until step 5.
- **Item 5:** the charge's end square is checked by `CombatUtils.CanThreatenTargetFromPosition` (3D); the bull rush charge's end check by `GetMinimumDistanceToTargetFrom`. Two parts of the end-space search stay 2D for step 7 (recorded in GRID-027): `GetChargeEndpointCandidates` drops any end space that overlaps the target's squares in 2D (the grid's occupancy has no heights, so a charger cannot yet end under a flier), and `IsBetterChargeEndpoint` picks the closest space (PHB p.154) by the 2D count to the target's anchor.
- **Item 6:** the AI's estimates (`AiRangeRules.ReachSquares`, `AiOutOfReach`, the profiles) stay 2D; every attack it declares passes `AttackLegality`/`AiAttackGuard`, which read the 3D distance, so it declares no melee attack out of reach (`rules/reach-flier-above-ai`); the legal set reads the same guard (no new AI-080 disagreement kind in `rules/ai-*` and the soaks). The NPC 5-foot step's reach estimate (5-10-5, anchor to anchor) disagrees with the legality's Chebyshev footprint count; it is conservative and changes ground choices if fixed, so it is filed as AI-103 for step 8.
- **Not done here: GRID-008's horizontal half.** Step 3's review planned GRID-008 for this step; its vertical half is fixed (above), its horizontal half stays open because its fix replaces the Chebyshev count with a creature-level reach test (the 10-ft exception and the 1-2-1 count beyond) at about 20 call sites of `CanMeleeAttackDistance` and in the threat sets, and that changes play on the ground (a Huge creature's 15-ft reach on a diagonal), which this PURE step must not. It fits a step allowed to move hashes (step 8, or its own step).
- **Tests:** `ReachThreat3DTests` (Play mode; the review added DR15's face pairs, GRID-008's vertical cases and a Large creature's anchor measures on the ground), `DistanceLintTests` (either mode), `Catalog/ReachThreat3DScenarios.cs` with `rules/reach-flier-above-ai`, `-ui`, `rules/aoo-flier-passes-over`, `-ui`, `rules/higher-ground-plus-one`, `-ui` (a Ui twin beside each).

### 5. Areas in three dimensions (`b16-areas-3d`)

IDs: none closed. PURE in play, as step 4.

1. Re-read PHB p.175-176 (areas) and each wall and fog spell's text (R16, DR11, DR12), and record each shape's test.
2. `AoESystem.GetTargetsInArea` keeps a creature when its space meets the area in 3D (DR11):
   - bursts, spreads and emanations are spheres;
   - cylinders take a height from new `SpellData` data, set for every in-scope cylinder and height-capped spread;
   - cones and lines take a tilt.

   An area's origin has a height: the ground by default, a creature-centred effect at the creature's height.
3. Aiming: PC area aiming gets DC9's height control for the origin and the tilt. The AI's `AreaAimSearch` also tries the heights its targets occupy, bounded and timed.
4. Ground effects (DR12): Grease, Entangle, Spike Growth, Soften Earth and Stone, caltrops and difficult terrain test whether a creature stands on the ground, not only its cell. Persistent zones (`PersistentAreaEffect.IsCellInArea`) take a height: the fogs' 20 ft, Web's volume, Solid Fog and Stinking Cloud.
5. Walls (R16): each wall spell has a height (Wall of Fire and Wind Wall as their texts state; Wall of Ice and Wall of Force as shaped, the ceiling by default), and line of effect between two points at heights reads it.
6. Breath cones and lines and frightful presence measure by DR10 and DR11; so do the gaze and stench ranges when steps 12 and 14 build them.

Tests:
- `Area3DTests`: each shape against creatures at heights;
- `rules/fireball-flier-above-radius-ui`;
- `rules/grease-flier-unaffected` (a flier at 0 ft, flying);
- `rules/breath-cone-hits-flier-above`;
- `rules/wall-of-fire-flier-over`.

TEST BUDGET:
- scenarios at seeds 1-5: `rules/area-*`, `rules/aoe-*`, `rules/sphere-*`, `rules/*breath*`, `rules/*grease*`, `rules/*web*`, `rules/*entangle*`, `rules/*fog*`, `rules/*wall*`, `rules/zone-*`, `rules/insect-plague*`, `rules/cast-*`, `rules/npc-cast-*`, `rules/frightful-presence-*`, `rules/elevation-*`, `smoke/*`;
- static: `AreaOriginTests`, `SpellRoutingGoldenTests`, `SpellHandlerRegistryTests`, the `AreaAimSearch` suites (by grep), `DistanceLintTests`, the new suite;
- the three soaks, hash-equal.

**Built 2026-12-02** (TESTING 3.2 and 3.4, RULES_COVERAGE 4.1; not committed at writing). PURE in play but for the named change DR12: every soak and smoke hash is equal to step 4's except caster soak seed 44, which DR12 moves (a summoned eagle flying at 0 ft in an Entangle zone is not in it; when it drops to -6 hit points and stops flying it enters it, so its save is logged as an entry save where the old tracking rolled the same d20 as a silent re-check; same dice and outcome); the rules hashes that moved against their last run (the batch 15 follow-up's, 2026-11-30) first diverge at steps 1b and 2 (TESTING 3.2). GRID-027 narrowed; SPL-355 considered and left open (it changes which Large creatures an emanation takes on the ground); SPL-356, SPL-357, GRID-032 and UI-060 filed for what is left.
- **Names:** `Spell/AreaEffects/AreaVolume.cs` (`AreaVolumeKind` Sphere, Cylinder, Cube, Cone, Line, Ground, Column; `AreaVolume.MeetsSpace`, `MeetsBandAt`, `ContainsLayer`, `Footprint`, `StandsOnGround`, `ForPlacedSpell`, `DefaultForCast`, `ForWallSpell`, `CurrentCeilingFeet`, `ConeTiltToward`, `LineAimFeetAt`); `SpellData.AreaHeightFeet` and `AreaOnGround`; `CastAim.Volume`, `AreaAim.Volume`, `AreaPlacement.Volume`/`Toward`; `AoESystem.IsCreatureInArea(cells, volume, creature)`, `GetTargetsInArea(..., volume)`, `GetDirectedAimsAt3D`, `TraceLineSegments`, `IsOriginWithinRange(caster, point, pointFeet, range)`, `FilterTargetsByLineOfEffect(..., originFeet)`, `IsLineOfEffectBlockedAtHeights`; `GameManager.FilterAreaAimByVolume` and the refusal "origin-above-ceiling"; `AreaAimSearch.HeightCandidates` (`MaxHeightCandidates` 60, `MaxOriginHeights` 3); `PersistentAreaEffect.Vertical`, `VerticalExtent`, `DefaultVerticalFor`, `MeetsHeightOf`, `IsCellInArea(cell, creature)`, `IsCellInArea(cell, bottomFeet, heightFeet)`; `LineOfEffectService.IsBlocked(from, to, fromFeet, toFeet)`.
- **Item 1:** PHB p.175-176 and the wall, fog and cloud spells re-read; each shape's test is in RULES_COVERAGE 4.1 ("Areas in three dimensions"), with DR11, DR12 and R16 and the new delegated readings (the origin of an effect centred on a creature or of a breath is the bottom of its space; a cone is the quarter circle level or tilted 45 degrees; a cube stands on its origin's level; a line on a layer boundary touches both layers; Black Tentacles a 10-ft column; Web, Darkness, Daylight and Glitterdust a sphere on the ground; Widen doubles a height; a vertical line crosses no other square).
- **Item 2:** a true cylinder (`SpellData.AreaIsCylinder`: Flame Strike, Ice Storm, Sleet Storm) has its point of origin at its top circle and fills down (PHB p.175; the review corrected a first build that filled up from a base), its default top its height or the ceiling, lowered until in range (`AreaVolume.TryDefaultCylinderTop`); the fogs and Black Tentacles fill up from their origin. A creature is in an area when a 5-ft cube of its space is in the volume (the square-and-layer form of PHB p.175's far-corner rule, counted by DR10). The fast path keeps a level volume on the ground and creatures on the ground on the flat test, so ground play is unchanged. The plan's "Spike Growth" is Spike Stones in the game (Spike Growth is not in `SpellDatabase`), and "Soften Earth and Stone" is `SoftenEarthAreaEffect`; Plant Growth is added to the surface effects.
- **Item 3:** the PC aim reads PageUp and PageDown (DC9: the origin's height for a placed area, the tilt of a cone, the height a line is aimed at; shown on the turn indicator; forgotten when the aim ends); DC9's panel buttons are left for step 7's move-mode buttons (UI-060). The AI's search adds, for a placed area, origins raised to each wanted creature's height above the ground (a true cylinder: tops above its default top, highest first), and for a cone or line tilts toward a creature off the caster's level, so on the ground its candidates, scores and choice are unchanged; the board key mixes in every elevation. The review (2026-12-02) made one range count for every builder: a placed point of origin, Grease's square and a one-square effect are counted in three dimensions from the caster's space by the PC's aim and highlight, the AI's search and the Legality stage (`AoESystem.IsOriginWithinRange(casterBase, casterSize, caster, point, pointFeet, range)`, `IsSquareWithinCastingRange`); the cast core records the default volume before Legality and line of effect (`EnsureAreaAimVolume`); the PC's height is cleared wherever an aim starts and at the battlefield reset, walls ignore PageUp and PageDown, and a refused click says why on the turn indicator.
- **Item 4:** Grease (its cast, its zone's Balance check and the step hook), Entangle, Spike Stones, Soften Earth and Plant Growth skip a creature that is flying, even at 0 ft (DR12; at elevation 0 a flier is one whose fly speed is at least its land speed, DR7, so this is the step's one named change on the ground; it moved caster soak seed 44, above). Caltrops have no rule in the game (`TerrainManipulationDefinition` has no movement reader), and difficult terrain is only the zones'. Zones ask the creature's height (`IsCellInArea(cell, creature)`, `IsCharacterInArea`) in the movement terrain, the grease step hook, the fog concealment and the zone ticks; a zone made during its cast takes the cast's volume (`PersistentAreaEffect.CreatingCastVolume`: the fogs' band, Widen's height, a sphere's real origin; review 2026-12-02); the globes and Resilient Sphere get a sphere or band at their bearer's height; Web's anchor rule and Consecrate's height are left (SPL-356, SPL-358); `MovementTerrain.IsDifficultTerrain` no longer treats a square whose zone the mover is above as zoneless terrain; the web cover check and the charge line's area tier ask the creature's height.
- **Item 5:** Wall of Fire 20 ft (both forms), Wind Wall its height, Wall of Ice and Wall of Force to the ceiling (SPL-357: the hemisphere); line of effect between two heights passes over a wall or zone column it clears; a raised origin on a wall's face is blocked by it unless it clears its top (`LineOfEffectService.ClearsBlockersAt`, review). `WallCellDistance` stays horizontal, since the walls that can be attacked stand floor to ceiling.
- **Item 6:** the breath's cone or line starts at the breather's height and tilts toward a target above or below (`GetDirectedAimsAt3D`), read by `DragonAIProfile`, the NPC breath and the scripted aims; frightful presence already reads the 3D creature distance (step 3, `GameManager.MonsterTriggers.cs`), so it needed no change.
- **Tests:** `Area3DTests` (52 checks); `Catalog/CastPipelineScenarios.Area3D.cs` with `rules/fireball-flier-above-radius-ui`, `-ai`, `rules/grease-flier-unaffected`, `-ui`, `rules/fireball-flier-raised-origin-ui` (the PC's raised origin, review), `rules/breath-cone-hits-flier-above`, `-ui` (the review's Ui twin: a controllable creature's Monster Abilities breath), `rules/wall-of-fire-flier-over`, `-ui` (the wall is made by its component: no AI casts a wall and the PC's line wall takes three clicks the harness does not drive; the harness's world reset puts the ceiling and the aim height back). The plan's `rules/aoe-*` filter matches no scenario and was not queued (QueueFresh refuses an empty filter).

### 6. Falling and the Fly spell (`b16-falling-and-fly-spell`)

IDs: the Fly spell (F17, F25). Behaviour, narrow: Fly users, and the creatures that fall, which in play are only Fly users until step 7.

1. Re-read DMG p.20 and p.303, PHB p.232 (fly), p.248 (levitate), p.311 (the conditions), p.15 and p.158-159 (DR8). Record whether a fallen creature lands prone (DMG p.303 does not say).
2. `FallingRules` (R13, DR13):
   - `ShouldFall` is checked after any change of condition, hit points or flight;
   - the fall deals DMG p.303's dice through `GameManager.DealDamage` with a new `DamagePackets.Falling` (not a weapon, so damage reduction does not apply), then `GameManager.EvaluateCombatEnd`;
   - the stall sequence: 150 ft, then a DC 20 Reflex save on each of the creature's turns or 300 ft more.
3. DR8: a tripped flier on the ground lands prone; one above the ground falls.
4. The Fly spell (PHB p.232), through the "Add a spell" recipe (handler, manifest row, routing entry): fly speed 60 ft (40 ft in medium or heavy armor or with a medium or heavy load), good maneuverability, 1 minute per level. When it ends aloft, the subject descends 60 ft per round for 1d6 rounds and falls the rest. If Levitate has a handler, its subject moves up or down 20 ft as a move action (PHB p.248); if not, file it.
5. Check whether a batch 15 NPC spell loadout can now take Fly, and classify the caster soak's moves.
6. Record R13, DR8 and DR13 in RULES_COVERAGE 4.1.

Tests:
- `FallingRulesTests`: the dice by height, the 20d6 cap, no damage reduction, the stall sequence, who falls;
- `rules/paralyzed-flier-falls` (placed at 20 ft; Ui and AI);
- `rules/fly-spell-pc-crosses-grease-ui`;
- `rules/fly-spell-ends-aloft-descends`;
- `rules/trip-flier-lands-prone`.

TEST BUDGET:
- scenarios at seeds 1-5: step 2's globs, `rules/spell-buff-dispatch`, `rules/cast-ui-*`, `rules/*paraly*`, `rules/hold-*`, `rules/*sleep*`, `rules/combat-end-*`, `rules/elevation-*`, `smoke/*`;
- static: `SpellHandlerRegistryTests`, `SpellRoutingGoldenTests`, `DamagePacketRulesTests`, `NpcSpellLoadoutTests`, the new suite;
- the three soaks, every moved seed classified.

**Built 2026-12-02** (TESTING 3.2, 3.4, RULES_COVERAGE 4.1; not committed at writing). Behaviour narrow as planned: every soak hash equal to step 5's (no creature is aloft in play, and no batch 15 loadout takes Fly: the DC1 orders name it nowhere, no MM innate list has it, no NPC or quick-start cleric has the Travel domain); the one moved rules scenario, `rules/elevation-badge-flier`, moved by R13 itself (its orc, placed at 10 ft. without a fly speed, now falls; the fixture's orc levitates). GRID-027 narrowed; SPL-359 (no PC button and no AI choice for Levitate's move), SPL-360 (the subject, not the caster, directs a Levitate; the levitating attacker's penalty) and GRID-033 (a fall into an occupied square, step 7) filed.
- **Re-read (2026-12-02):** DMG p.20 (minimum forward speed, the stall: 150 ft., then DC 20 Reflex each turn or 300 ft. more), p.303 (1d6 per 10 ft., at most 20d6; the jump and water clauses have no terrain here); PHB p.232 (Fly: 60 ft., 40 ft. in medium or heavy armor or with a medium or heavy load, good, the maximum load aloft, the 60 ft. a round descent for 1d6 rounds when it ends aloft), p.248 (Levitate: the caster directs the recipient up or down 20 ft. a round as a move action; the unstable attacker), p.311 (a paralyzed winged flier falls), p.15 and p.158-159 (no flight clause on a trip). **A fallen creature does not land prone** (delegated RAW reading: DMG p.20 and p.303 name only the damage).
- **Names:** `Combat/Core/FallingRules.cs` (`FallingRules.ShouldFall`, `StallsAtTurnEnd`, `FeetLeftAfterDescent`, `CanLevitateMove`, `ResolveAll`, `AtTurnStart`, `AtTurnEnd`, `OnFlySpellEnded`, `Fall(c, feet, cause, damageFeet)`, `DiceFor`, `IsLevitating`, `LandsSafely`; `AerialFallState` with `DescentPending`, `Descending`, `DescentRounds`, `DescentRoundsDone`, `Stalled`, `StallFeetFallen`, `LevitateFeetThisTurn`); `CharacterController.AerialFall` (cleared by `SetElevation` to 0); `DamagePackets.Falling(cause)`; the hooks in `GameManager.EvaluateCombatEnd` (`ResolveAll` before the fight is decided), `BeginCombatantTurn` (`AtTurnStart`) and `NextInitiativeTurn` (`AtTurnEnd`); `SpellNames.FLY` (Sor/Wiz 3, Travel 3 in `DomainDatabase`), its `SpellDatabase_F` entry and component line, `GameManager.TryResolveFlySpellEffect` (registry row, manifest row; a Buff, so no `SpellEffectRouting` entry), `CharacterStats.FlySpellActive` (written only by `StatusEffectManager.ApplySpellSpecificAdjustments`; Fly is a single-copy spell), `AerialMovementRules.FlySpellSpeedFeet`, `EffectiveManeuverability` (the speed accessor and the elevation badge read them); `ActionIds.LevitateMove`, its catalog entry, `LevitateMoveActionExecutor`, `GameManager.ActionCore_LevitateMove`.
- **Delegated RAW readings** (RULES_COVERAGE 4.1): the fall is resolved at the shared checks, not inside the damage or condition writer (the step text's "after any change": every such change is followed by `EvaluateCombatEnd`); a fall under 10 ft. deals nothing; a body falls with no roll; feather fall lands safely; two fly speeds: the faster flight and its maneuverability; the spell's 40 and 60 ft. are not changed by the armor table; the descent's first 60 ft. at the next check, later rounds at the subject's turn starts, the 1d6 rolled only when still aloft; a recast starts no descent; a stall's damage counts the whole fall; Levitate's move is the subject's own move action (SPL-360), 20 ft. a round, provoking as movement; a lost Levitate aloft is a plain fall.
- **Tests:** `FallingRulesTests` (70 checks, 86 after the review); `Catalog/CastPipelineScenarios.Falling.cs` with `rules/paralyzed-flier-falls-ai`, `-ui`, `rules/fly-spell-pc-crosses-grease-ui`, `rules/fly-spell-ends-aloft-descends`, `-falls`, `rules/trip-flier-lands-prone`, `-ui` (DR8's Ui twin), `rules/levitate-move-ai`, `-ui`; `SpellSaveAndResistanceRulesTests` lists Fly as harmless; the routing golden regenerated (293 spells). The plan's `rules/hold-*` matches no scenario; `rules/*hold*` ran instead.
- **Review fixes (2026-12-02):** a stalled creature spends its recovery turn whatever the save gives (DMG p.20; `FallingRules.AtTurnStart` sets `ActionEconomy.NoFurtherActions` with its new `NoFurtherActionsReason`); the fly speed and the maneuverability come from one comparison (`AerialMovementRules.OwnFlySpeedUsableFeet`, `FlySpellUsableFeet`, `FliesByFlySpell`; an average flier in medium armor under Fly ties at 40 ft. and is good); a fly spell's subject cannot run (PHB p.232, `AerialMovementRules.CanRunInCurrentMode` in `MovementService.CanStartMovement`); no creature above the ground drops prone (`GameManager.GetDropProneDisabledReason`, PHB p.311); a creature above the ground that is not flying has no lateral move (PHB p.248, `MovementService.CanStartMovement`; SPL-360 widened); a stalled creature that comes down because it cannot fly takes the whole fall's damage (`FallingRules.Fall`); a fly spell cast on a descending subject ends the descent (`AerialFallState.ClearDescent`, from `StatusEffectManager`). New scenarios `rules/fly-spell-crosses-grease-ai`, `rules/fly-spell-ends-aloft-descends-ui`, `rules/stall-recovery-spends-turn`, `-ui`; `FallingRulesTests` grew (TESTING 3.2).
- **Not built, left to later steps or filed:** the minimum forward move itself and voluntary landing (step 7; a stall comes today only from stunned, dazed or grappling), the Levitate and height controls for the PC (SPL-359, DC9's panel) and the AI (step 8), the caster-directed Levitate and its attack penalty (SPL-360), a fall onto a creature (GRID-033), the flying items, Feather Fall as a cast (its effect is honoured if present).

### 7. Climbing, diving and shared squares (`b16-climb-and-dive`)

IDs: GRID-027 (closed). Behaviour, *broad*: every flier's landing and minimum forward speed, and the height of PC-controlled fliers.

1. Re-read DMG p.20 and Table 2-1 column by column (R12), and record each value by maneuverability.
2. Fly moves in three dimensions (R12):
   - a climb costs double for all but perfect fliers, and a dive half;
   - the up angle limits the climb per square of forward travel;
   - average and worse fliers fly level for Table 2-1's distance after a dive before they climb.

   A path stays a 2D route with heights along it (DC9). `MoveAlongPath`, `MoveToCell`, `FindPathAoOAware`, `MovementService.CalculateMovementRange` and the charge path carry the height and price it.
3. Minimum forward speed (R12, R13): an average or worse flier that moves less than half its fly speed lands at the end of its move if it can reach the ground; otherwise it stalls (step 6). Perfect and good fliers hover. Taking off is part of a fly move. The ceiling (Q4) caps the height.
4. Shared squares (DR7, DC8): `SquareGrid.CanPlaceCreature` and the occupant lists read heights, so a flier may end its move above another creature. A click picks by DC8. The charge's end-space search goes with them (left 2D by step 4's review, GRID-027): `GameManager.GetChargeEndpointCandidates` drops an end space that overlaps the target's squares only when the spaces meet in height (`VerticalGeometry.VerticalGapSquares(charger, target) == 0`), and `IsBetterChargeEndpoint` picks the closest space (PHB p.154) by the 3D count to the target's space, not the 2D count to its anchor.
5. The PC (DC9): Up and Down controls in move mode, and the path preview shows the cost; area aiming already has step 5's height control.
6. The AI: its fliers keep their current height in this step (step 8 chooses heights), but obey minimum forward speed, landing and stalls.
6b. Encounter start (added by step 3's review, 2026-12-02): every combatant starts on the ground today (spawn through `ResetForNewCreature`, a continuing party member through `ResetCombatStateForNextEncounter`, both `SetElevation(0, ...)`). Whether a flier may start an encounter aloft (the DMG's encounter distance gives no height) is this step's call: decide it as a delegated reading or leave it on the ground, and say so.
7. Second half, on the cut line: the turn limits (Table 2-1's turn, turn-in-place, maximum-turn, backward and reverse columns), with a heading per flier set by its last move and applied in the path search for good and worse fliers. If cut, file it.

Tests:
- `AerialMovementRulesTests` extended: Table 2-1's costs and limits by maneuverability;
- `rules/flier-lands-when-stalled` (AI and Ui);
- `rules/flier-climbs-out-of-reach-ui`;
- `rules/flier-holds-square-above-ui` and `rules/shared-square-flier-above-ai`;
- `rules/ceiling-caps-climb`;
- `rules/flier-turn-limit`, if the second half is built.

TEST BUDGET:
- scenarios at seeds 1-5: step 2's globs, the new scenarios of steps 4-6, `rules/shared-square*`, `rules/restricted-withdraw*`, `rules/ai-kiter*`, `rules/ai-*`, `rules/summon-*`, `rules/elevation-*`, `smoke/*`, and `smoke/*` with `group=pair`;
- static: `MovementLegalityTests`, `AerialMovementRulesTests`, `ActionPanelParityTests`, `NpcSlotReuseTests`, `VerticalGeometryTests`;
- the three soaks, every moved seed classified.

**Built 2026-12-02** (TESTING 3.2 and 3.4, RULES_COVERAGE 4.1; not committed at writing). Behaviour broad as planned: every average, poor or clumsy flier now lands at the end of a turn in which it flew less than half its fly speed (DMG p.20), so the eagles, mephits, wyrmlings, the manticore and the summoned birds of the soaks and of 10 rules scenarios log a landing and stand until their next fly move (the eagle placed aloft in `rules/elevation-badge-flier` stalls); shared squares by height let a flier pass over and end above a creature, and an AI walker approach under a flier. The soaks: the baseline soak's outcomes are unchanged (3 seeds moved, each at a landing: the locust swarm, the giant praying mantis), the specials soak's too (12 seeds, each at a landing: the brass wyrmling, the fire mephits, the manticore); the caster soak moved 16 seeds and its outcomes (37 Victory, 12 Defeat before; 33 and 16 now): 9 at a landing (the young copper dragon, the summoned eagle; a landed dragon stands and has its stability bonus against a trip again, so in seed 26 the fighter no longer trips it) and 7 at an incidental fix, a creature of more than one square that may now take a 5-foot step whose new anchor square lies in its own space (the drider, the dark naga; the old `CharacterController.FiveFootStep` refused any step onto an occupied anchor square, itself included, though the step's legality, `MovementService.IsValidAdjacentStepDestination`, already checks the whole new space; the check is now `IsCellOccupiedAtMyHeight`, which skips the stepper), which turns seeds 11, 27 and 39 from Victory to Defeat (TESTING 3.2). GRID-027 and GRID-033 fixed; GRID-034 (no diving or climbing charge), GRID-035 (the turn limits, cut) and UI-061 (keys only, no DC8 second click) filed; UI-060 and GRID-032 updated.
- **Review (2026-12-02, TESTING 3.2):** an average flier aloft that missed its minimum lands when a dive in its own square fits the movement its last move left unspent (`AerialFlightState.UnspentMoveSquares`, `GameManager.RecordUnspentFlight`; the dive provokes nothing), otherwise it stalls; the minimum is half the fly speed before the condition, Slow and Solid Fog multipliers, so a slowed, dazed or stunned flier misses it; a landed flier's own movement is priced free of difficult terrain (`MovementTerrain.MovesFreeOfDifficultTerrain`) while the zones' standing effects reach it; DC8's attack, special-attack and off-hand picks pass their reach or range test (`IsSpecialAttackCandidate`, `IsOffHandTargetInRange`); `CanLevitateMove` refuses another creature's space; `SettleAfterLanding` skips walls and the far side of a Resilient Sphere; bull rush and overrun follow steps count forward; `IsBetterChargeEndpoint` keeps the anchor order on one level; GRID-036 (the 5-foot step's check counted the stepper and dead bodies) fixed and pinned by `rules/five-foot-step-large-own-space-ai`, `-ui`; `LevelFeetOwedAfter` deleted. New scenarios `rules/flier-lands-from-height-ai`, `-ui`, `rules/shared-square-pc-targets-reachable-ui`. Re-verified: every soak and smoke hash equal to the step's runs but caster soak seeds 5 and 12 (the dragon's 5-foot step into a dead foe's square, GRID-036), and `rules/gust-of-wind-flier`, `-cast` (the fascinated hippogriff lands, the minimum before conditions).
- **Re-read (2026-12-02):** DMG p.20 and Table 2-1 column by column (R12; the values by maneuverability are in RULES_COVERAGE 4.1 and `AerialMovementRules.Table21`), p.303 (falling onto a creature: silent), PHB p.147-148 (ending a move in an occupied space) and p.154 (the charge's closest space).
- **Names:** `AerialMovementRules.Table21(maneuverability)` returning a `ManeuverabilityRow` (every column; `CanHover`), `FlightCostSquares`, `MaxClimbSquaresAfter`, `MaxDiveSquaresOver`, `PlanFlight(mover, start, path, startFeet, endFeet)` returning a `FlightPlan` (`ElevationsFeet`, `HorizontalCumulative`, `CumulativeCostSquares`, `CostSquares`, `ClimbSquares`, `DiveSquares`, `Refusal`, `Describe`), `MinimumForwardFeet`, `MissesMinimumForwardSpeed`, `MaxElevationFeet` (Q4's ceiling less the creature's height), `TakeOff`, `Reland`, `MovesByFlying` (the movement question; `IsFlying` stays the standing one); `AerialFlightState` (`Landed`, `ForwardSquaresThisTurn`, `ForwardDiagonalsThisTurn`, `LevelFeetOwedBeforeClimb`, `RecoveringThisTurn`, `UnspentMoveSquares` (the review's); `CharacterController.AerialFlight`, reset at the turn start, cleared with the slot, CRE-046), `CharacterController.TrackFlightStep`, `FlyInPlace`, `MoveAlongPath(..., elevationsFeet)`; `MovementService.FindFlightPath`, `CalculateMovementRange(..., destinationElevationFeet)`; `SquareGrid.SpacesMeetInHeight`, `CanPlaceCreature(..., bottomFeet)`, `CanTraversePathNode(..., moverBottomFeet)`, `FindPathAoOAware(..., moverBottomFeet, destinationBottomFeet)`; `ThreatSystem.AnalyzePathForAoOs` with the plan's heights; `FallingRules.LandsAtTurnEnd`, `SettleAfterLanding`; `MoveRequest.AtElevation(feet)`, `Plan`, `ChangesHeight`; `SquareCell.GetOccupantOtherThan` (highest first, DC8); `GameManager.AdjustUiMoveElevation`, `UiMoveElevationFeet`, `HandleUiMoveHeightKeys` (PageUp, PageDown), `HandleFlightMovementClick`, `UpdateFlightPathPreview`, `MoveIndicatorText`; the charge's `GetChargeEndpointCandidates` and `IsBetterChargeEndpoint(charger, target, candidate, currentBest, targetPos)`, `DescribeChargeEndSpaceBlocker`, `DescribeChargeSquareBlocker`; the harness's `Step.Fly(x, y, feet)` and the height-aware grid invariant in `ScenarioChecks`. No renames of earlier names.
- **Delegated RAW readings** (RULES_COVERAGE 4.1, 2026-12-02): the climb counts double (once for a perfect flier) and the dive half, combined with the horizontal count as the larger plus half the smaller, rounded up (DR10's distance rounds down; review 2026-12-02); the angles apply along the cumulative horizontal count; a climb as early and a dive as late as allowed; the minimum forward speed is half the flier's own fly speed before conditions, judged at the turn end on the squares flown that turn; above the ground the flier lands when a dive in place fits the movement its last move left, else it stalls (review 2026-12-02); a landed flier stands (not flying) until its next fly move takes it off, put back if the move is refused; the recovery turn of a stalled flier is exempt; a landed flier's own movement (path, preview, AI plans, 5-foot step, charge line) is priced as a flier's, `MovementTerrain.MovesFreeOfDifficultTerrain` (review 2026-12-02); shared squares when the spaces do not meet in height; a creature that comes down onto another settles in the nearest free square (GRID-033); DC8 picks the highest occupant the action can target, an enemy first; the charge keeps the charger's height (GRID-034); item 6b: every creature starts an encounter on the ground.
- **Tests:** `AerialMovementRulesTests` 154 checks (110 before: `TestTable21`, `TestFlightCostAndAngles` and, in Play mode, `TestPlanFlight`, `TestMinimumForwardSpeedAndLanding`, `TestSpacesShareSquareByHeight`); `Catalog/FlightScenarios.cs` adds `rules/flier-lands-when-stalled-ai`, `-ui`, `rules/flier-climbs-out-of-reach-ui`, `rules/flier-holds-square-above-ui`, `rules/shared-square-flier-above-ai`, `rules/ceiling-caps-climb`. `rules/flier-turn-limit` is not written (the second half was cut).
- **Not built, filed or left to later steps:** the turn limits (Table 2-1's turn, turn-in-place, maximum-turn, backward and reverse columns; GRID-035, the cut line), a diving or climbing charge (GRID-034), the AI's choice of height (step 8: its fliers keep their height here, but land and stall), DC9's panel buttons and DC8's second click (UI-061).

### 8. The AI's use of height, and Flyby Attack (`b16-aerial-ai`)

IDs: none closed (Flyby Attack has no entry; file it if the second half is cut). Behaviour, *broad*: every AI flier, and every AI creature facing one.

1. DC10: the move scorer's candidate heights for a flier, valued in expected hit points, traced and timed. `ChooseAfterStandardAction` may change height.
2. A ground creature whose foes are out of its reach weighs its ranged attacks, a readied attack and moving away. Unreachable melee attacks are not in its legal set (AI-080: no new disagreement kind).
3. Breath, spells and ranged attacks from a height reuse the geometry of steps 4 and 5; `FindBestBreathPosition` and `AreaAimSearch` stay within the timer.
4. Second half, on the cut line: Flyby Attack (R15) as a catalog option for both sides. The PC splits its move around the standard action; the AI scores it as a move, an attack and the rest of the move. If cut, file it.

Tests:
- `AerialAiTests`: the height scores for a melee flier, a ranged flier and a breather;
- `rules/manticore-spikes-from-height-ai`;
- `rules/stirge-dives-to-attach-ai`;
- `rules/fighter-readies-vs-flier-ai`;
- `rules/flyby-attack-ui` and `-ai`, if built.

TEST BUDGET:
- scenarios at seeds 1-5: `rules/ai-*`, `rules/*breath*`, `rules/dragon-*`, `rules/ranged-*`, `rules/charge-*`, `rules/flier-*`, `rules/elevation-*`, `rules/npc-dimension-door`, `rules/*potion*`, `smoke/*`;
- static: `AIProfileFrameworkTests`, `AttackValueTests`, `OmniscienceLintTests`, the new suite;
- the three soaks, every moved seed classified; the specials soak's `aiTiming` against the batch 14 step 1 baseline, and each soak's Stalemate count against step 7.

**Built 2026-12-02** (TESTING 3.2 and 3.4, AI.md 4.4 "Heights", AI_ACTION_COVERAGE, RULES_COVERAGE 4.1; not committed at writing). The first half (DC10, items 1-3); the second half, Flyby Attack, is cut and filed (CMB-309). Behaviour broad as planned but narrow in the soaks: the baseline soak's hashes are all equal to step 7's review; the caster soak moved 3 seeds (12, 19, 26: the young copper dragon's retreat, now valued by the height it keeps rather than the distance; seed 12 turns from Defeat to Victory) and the specials soak 1 (seed 47: the lantern archon at 2 hit points retreats and climbs out of reach), each first diverging at a DC10 choice; no Stalemate count changed (2, 0, 3). Caster seed 12's dragon climbs 15 ft. at a priced stall risk and stalls and falls in round 3 (the soak's one `falls`). The budget filters' only other moves (25 jobs of `rules/breath-costs-standard-ai`, `rules/dragon-ai-breath-young`, `-juvenile` and `rules/dragon-breath-recharges`, last run at step 2) first diverge at step 7's landing log, not here. `aiTiming`: the specials soak p95 13.16 ms (batch 14 step 1: 12.13), max 109.8 ms (step 7: 94.3); the caster soak's slowest turn 188.4 ms (step 7: 206.8). Final runs: budget batch 20261202-153730, soaks 20261202-153320, -152340 and -152826, static Play pass 20261202T204735Z-play.
- **Built:** `AI/AiHeightChoice.cs` (new): the heights a flier weighs in a cell (`Options`: the current height, the ground, `OutOfReachFeet` (the lowest height in 5-ft. steps under Q4's ceiling where no walking foe reaches by DR10), and the height nearest the current one from which its melee reaches its focus; at most `MaxCandidates` = 4, each placeable at that height and reachable along the cell's path within the move by `AerialMovementRules.PlanFlight`), valued in expected hit points (`AiHeightOption.Value` = `Own` - `Exposure` - `FallRisk`: its expected single attack on the focus when it reaches from there or has an attack from a height; the foes' expected melee damage there, a full round from a foe already in reach, a single attack from one a charge can bring there, only from foes that fly or reach that height; the falling dice's average when it misses its minimum forward speed and cannot dive to land with the movement left, and at any held height for a poor or clumsy flier, which cannot dive in place to land: DMG p.20 Table 2-1's 45-degree down angle), `Best` (a melee-only flier with a focus keeps its in-reach heights; ties keep the current height, then the lower), `CanEverReachInMelee`, `ConsidersHeight`. A cell where no foe reaches the current height, with no fall risk and the focus struck from there (or no reach needed), weighs only the current height: no other can be worth more, so the climb plans are skipped (hash-neutral; it cut the caster soak's slowest dragon turn from 373 ms to 106 ms). `AIService.EvaluateMovementOptions` builds one per call for a flier, adds the flier's own square as a candidate (a climb or dive in place), adds the best height's gain to the cell's score for a flier with an attack from a height, values a retreating one's cells by that height's value less 0.05 per square of flight (`RetreatFlightCostWeight`) when it has a clear height, gives a melee-only flier +2 where the height change puts its focus in reach, and plans the winning height (`PlanHeight`: a `Height` decision-trace row, `[AI][Height]`; `FlightReachable` checks the executor's flight search finds it within the move and provoking no more attacks of opportunity than the scored path); `ApplyPlannedHeight` (through `GameManager.ApplyAiPlannedHeight` from `MoveCharacterAlongComputedPathForAI` and the catalog move entry's `DefaultAiRequest`) gives the move its height, once, never to a withdraw; `IsNoMove` replaces the own-cell checks of the moves that may climb in place (the after-standard move, the dragon's two retreats, `AiOutOfReach`, and since the review a summon's low-HP retreat; the search moves keep their own-cell check). `UseMoveAfterStandardAction`: when `ChooseAfterStandardAction` answers Stay, `TryHeightOnlyMove` climbs or dives in the flier's square if that gains more than 0.5 (`HeightOnlyMargin`) and provokes nothing. Item 2: `PreferReachableTargets` (in `SelectBestTargetBody`) drops fliers the creature's melee reaches from no square when it has no attack from a height and a reachable foe remains; `ApproachCannotReach` keeps both melee routines and `AiOutOfReach`'s Approach from walking under such a flier; `HasHeightIndependentAttack` (a ready breath, a ranged special, `HasRangedMeans`). AI-080: no new disagreement kind (`rules/ai-*` the same two probe kinds). Item 3: the breath and area aims add no heights (they aim from the current height with steps 4-5's geometry), so `FindBestBreathPosition` and `AreaAimSearch` cost what they did; the height work is in the Movement bucket (`AiDecisionTimer`).
- **Incidental fix:** `ChargeCore.ChargeStepCanPass` (the executed charge) now skips a creature whose space does not meet the charger's in height, as the planner's `DescribeChargeSquareBlocker` has since step 7 (DR7): a charge planned under a flier stopped at the flier's square ("stopped on the way"). Found by `rules/flier-out-of-reach-melee-picks-ground-foe-ai`; no soak or budget hash moved by it.
- **Deviations from the plan:** `rules/manticore-spikes-from-height-ai` became `rules/flier-ranged-holds-height-ai` (an archer given fly 60 ft. good): the manticore has no spikes (CRE-199). `rules/fighter-readies-vs-flier-ai` became `rules/flier-out-of-reach-melee-picks-ground-foe-ai` and `-holds-ai`: there is no Ready action (CMB-029), and a ground creature facing only unreachable fliers neither readies, swaps to a carried ranged weapon nor moves away (AI-104). The exposure counts a foe that a charge (double speed, the line not checked) can bring into reach, where the plan said only "the foes' melee damage avoided". `AerialAiTests` has no breather height case (`HasHeightIndependentAttack` covers the breath). AI-103 and GRID-008's horizontal half are not addressed (they change play on the ground). `DistanceLintTests.Allowed` counts step 7's fly-move forward count in `MovementService.FindFlightPath` (2 sites, was 1; it failed at step 7's commit).
- **Re-read (2026-12-02):** MM p.303 (Flyby Attack, R15: a move action, a dive included, with a standard action at any point during it, and no second move action that round) and the in-game holders (the dragons in `DragonData`; `beholder`, `giant_eagle`, `medium_air_elemental`, `gauth`, `harpy`, `manticore`, `wyvern_poison`), filed in CMB-309; MM p.236 (the stirge).
- **Names:** `AiHeightChoice` (`MaxCandidates`, `ConsidersHeight`, `Options`, `Best`, `Describe`, `OutOfReachFeet`, `MeleeOnly`, `AttackReachesFrom`, `CanEverReachInMelee`), `AiHeightOption` (`Feet`, `Kind`, `Value`, `Own`, `Exposure`, `FallRisk`, `AttackInReach`, `Lands`, `CostSquares`); `AIService.HasHeightIndependentAttack`, `PlanHeight`, `FlightReachable`, `ApplyPlannedHeight`, `IsNoMove`, `PreferReachableTargets`, `ApproachCannotReach`, `TryHeightOnlyMove`, `HeightOnlyMargin`, `RetreatFlightCostWeight`; `GameManager.ApplyAiPlannedHeight`. No renames.
- **Tests:** `Tests.AI.AerialAiTests` (26 checks, Play only); `Catalog/AerialAiScenarios.cs`: `rules/stirge-dives-to-attach-ai`, `rules/flier-ranged-holds-height-ai`, `rules/flier-out-of-reach-melee-picks-ground-foe-ai`, `-holds-ai`. `rules/flyby-attack-ui` and `-ai` are not written (cut).
- **Not built, filed:** Flyby Attack (CMB-309, the cut line); a readied attack, a weapon swap or a retreat for a creature on the ground facing only unreachable fliers (AI-104, CMB-029); heights for a levitating creature (SPL-359) and for the breath and area aims.
- **Review (2026-12-02):** the own square's climb or dive is priced by the executor's flight search (`AIService.InPlaceFlight`, its attacks of opportunity counted), and a height that would make any square the best is checked by `FlightReachable` inside the scoring loop (a square whose height fails is scored at its current height; `HeightAdjustedScore`), so a square never wins on a height its move cannot take and `PlanHeight` only records; a height plan carries its round and lives only within the AI turn that made it (`ExecuteNPCTurn` drops it at the turn's start and end, `ClearHeightPlans` at the encounter reset); `ConsidersHeight` reads `AerialMovementRules.MovesByFlying` (the PC's predicate) and the move executor refuses a height change for a flier that moves on land (DR7), one rule for both sides; the exposure counts a full round only within the shared 3D reach; the `[AI][Height]` target lines log once per turn. The incidental charge fix is a PC rule change too: `rules/charge-under-flier-ui`, `-ai` and `rules/charge-blocked-by-low-flier-ui` pin it. New: `rules/flier-kites-from-threatening-fighter-ai`; `AerialAiTests` 38 checks (a land-faster flier, the 3D exposure, a height plan's lifetime by reflection). `MovementLegalityTests` now pins 13 executor-paid AI moves in AIService.cs. Moved by the review: `rules/elevation-badge-flier-ui` (the lantern archon no longer flies past the hero for a height it cannot take) and caster seed 12 (the young copper dragon lands in round 3 instead of stalling and falling); every other budget and soak hash equal to the step's run (TESTING 3.2). Not pinned by a scenario: `TryHeightOnlyMove` (the climb in place after a standard action), covered only by `IsNoMove` and the plan tests. New names: `AIService.InPlaceFlight`, `HeightAdjustedScore`, `ClearHeightPlans`, `LogHeightOnce`; `PlanHeight` lost its budget and AoO parameters.

### 8b. Faerie fire and deeper darkness (`b16-light-and-darkness-spells`)

Added 2026-12-02 on the owner's answer to Q3. IDs: SPL-346 (its deeper darkness half), SPL-347 (narrowed: deeper darkness leaves the adept's missing list), SPL-213 (Daylight's Light descriptor), AI-071 (narrowed: the darkness spells get an AI value). Behaviour, *broad*: the AI starts to value Darkness and Daylight, and Daylight stops ending a whole Darkness zone on contact. Never cut.

Research aid, not authority: `_work/q3_spells/faerie_fire.md` and `_work/q3_spells/deeper_darkness.md` (local, read at 53d2e443 on 2026-12-01; re-check every code claim by grep, the code has moved since).

1. Re-read PHB p.229 (faerie fire), p.216-217 (darkness, daylight, deeper darkness), p.152 (concealment), p.170-171 (counterspells), p.248 (light) and the invisible entry of the glossary (p.309).
2. **Faerie fire** (Drd 1; Evocation [Light]; V, S, DF; long range; creatures and objects in a 5-ft.-radius burst; 1 min./level (D); no save; spell resistance applies):
   - data and an area handler modelled on Glitterdust (`TryResolveGlitterdustSpell`), one `Add(...)` in `BuildAreaHandlers` and its `AreaManifest` row;
   - an outline state beside Glitterdust's and one shared question (for example `IsVisiblyOutlined`), read wherever the Glitterdust outline is read for invisibility today; Glitterdust's Hide penalty stays its own;
   - an outlined creature has no concealment from any invisibility effect (Invisibility Sphere included: its id is missing from `IsInvisibilityConcealmentEffect`, so Glitterdust misses it too; fix both), Blur, Displacement or a cloak of displacement; magical darkness of 2nd level or higher still conceals it; Blink, fog and mist keep their miss chances;
   - the state ends on expiry, on a dispel and on slot reuse (`ResetForNewCreature`, CRE-046).
   - Delegated readings to record: an outlined invisible creature also loses invisibility's attack bonus, the denial of its target's Dexterity bonus and its Hide bonus (it is no longer visually undetectable, PHB p.309); fog and mist still conceal (they block sight physically, unlike the listed effects); Blink is not concealment.
3. **Deeper darkness** (Clr 3, Adept 3 through `AdeptSpellList`; Evocation [Darkness]; V, M/DF, no somatic component; touch; 60-ft. radius; one day/level (D); no save, no spell resistance):
   - data; a `DeeperDarknessAreaEffect : DarknessAreaEffect` with its own name and radius text (make the hard-coded "20-ft" text a virtual member); the id joins the concealment handler's registry line and manifest row.
4. **Light against darkness, one helper for Darkness, Deeper Darkness and Daylight** (delegated RAW reading, the research pack's reading 1; record it):
   - where a light area and a magical darkness area overlap, the PHB's overlap sentences apply: Daylight brought into magical darkness, or the reverse, leaves the otherwise prevailing light in the shared squares, so the darkness gives no concealment there; Deeper Darkness and Daylight suppress each other only in the overlap; both zones stay;
   - "counters and dispels" is the counterspell use, or the spell cast on the object that radiates the opposed effect, which the engine cannot target (no object anchor): say so in the code and file it;
   - `DaylightAreaEffect.DispelOverlappingDarkness` ends a whole Darkness zone on any overlap. It cites the counter sentence and no owner decision records it, so it is replaced by the overlap rule; report the change in the step's summary.
   - Daylight gets its [Light] descriptor (SPL-213).
5. **AI values, in expected hit points** (`AI/Valuation/SpellValue.cs`, the batch 15 horizon):
   - faerie fire: for each enemy in the burst, the allies' expected round damage against it without the miss chance the spell negates, minus the same with it, over the horizon, times the chance to beat its spell resistance; 0 when no enemy has a concealment the spell negates. The AI aims only where it believes an invisible creature is (`LastKnownPositionTracker`; `OmniscienceLintTests` must stay green).
   - darkness spells (Darkness and Deeper Darkness; AI-071's "areas that neither harm nor help" for these spells): gain = the miss chance times the expected damage of enemy attacks the area would conceal (targets inside, lines crossing it); cost = the same for the caster's side, with Blind-Fight's reroll; cast only when the value is above 0. Daylight is valued as the removal of an enemy darkness, if the same term covers it; otherwise file it.
6. Retire the stand-ins: deeper darkness leaves `NpcSpellLoadouts.InnateMissing` (the red dragon's sample casts it as arcane by the CRE-313 workaround) and `AdeptCastingTests`' missing list; delete SPL-346's deeper darkness half and narrow SPL-347. Do not add faerie fire to the DMG druid sample (batch 15 DC1). No creature gets an SLA here: step 17 gives the drow, the drider and the yuan-ti theirs.

Tests:
- `FaerieFireRulesTests`: one assertion per concealment source (negated or kept), the outline's end, slot reuse;
- deeper darkness and the overlap rule in `ConcealmentRulesTests` (or a new suite): the 60-ft radius, the day-per-level duration, Daylight against Darkness and against Deeper Darkness in both orders;
- the AI value terms (the AI value suite that holds `ControlValue`, or a new one);
- scenarios: `rules/faerie-fire-strips-concealment-ui` and `-ai`, `rules/faerie-fire-darkness-stays`, `rules/deeper-darkness-area-and-duration`, `rules/deeper-darkness-meets-daylight`, `rules/daylight-meets-darkness`, `rules/darkness-cast-by-ai`;
- the recipe's rows: `SpellHandlerRegistryTests`, `SpellRoutingGoldenTests` (regenerate on purpose, raise `passed` in `tools/tests/static-suites.json`), `SpellComponentRulesTests`, `AreaRoutingTests`, `SpellLevelForClassTests`, `AdeptCastingTests`, `InnateCasterTests`.

TEST BUDGET:
- scenarios at seeds 1-5: the new scenarios (`rules/faerie-fire-*`, `rules/*darkness*`, `rules/*daylight*`), `rules/*invisib*`, `rules/*fog*`, `rules/cast-*`, `rules/npc-cast-*`, `rules/ai-*`, `rules/caster-*`, `rules/specials-spawn-*`, `smoke/*`. Check each glob against the catalog first: a filter that matches no scenario makes `QueueFresh` refuse the whole call;
- static: the suites above, `ConcealmentRulesTests`, `OmniscienceLintTests`, `AiSpellScaleTests`, `AttackValueTests`, `NpcSlotReuseTests`, the new suites;
- the three soaks, every moved seed classified (expected in the caster soak where a loadout has Darkness or Daylight).

**Built 2026-12-02** (TESTING 3.2 and 3.4, RULES_COVERAGE 4.1, AI.md 7.8 and 8.8, AI_ACTION_COVERAGE; not committed at writing). Behaviour broad in the rules as planned (Daylight no longer ends a whole Darkness zone on contact: the overlap rule `LightAgainstDarkness` replaces `DaylightAreaEffect.DispelOverlappingDarkness`), narrow in play: every soak and smoke hash is equal to step 8's (no soak caster finds Darkness, Daylight or Faerie Fire worth casting), and the budget's only moved hashes first diverge at steps 2 and 7. SPL-213 fixed; SPL-346 (left: Suggestion), SPL-347 (ten spells left) and AI-071 narrowed; SPL-361 (no object anchor: no carried, covered or counter-by-object light and darkness) and TST-055 (`FallingRulesTests` stale since step 7) filed. **Review (2026-12-02):** TST-055 fixed (test fixtures only: the stall fixture flies its minimum, the levitate fixture stands on a free square; its 7 known failures removed); a zone's level is its cast's (Heighten Spell, PHB p.95: `PersistentAreaEffect.CastSpellLevel`, `LightAgainstDarkness.CastLevelOf`); the level test of the overlap rule kept, its basis (Darkness's own text, PHB p.216) recorded in RULES_COVERAGE 4.1; SPL-361 corrected (the counterspell use is not built either: no light-against-darkness pair in `CounterspellData.DesignatedCounterPairs`, SPL-047); the Daylight description, cast log and comments now state the overlap rule; the AI's zone and outline values read believed squares (`TargetNumbers.BelievedSquareOf`, `LocatesTruly`), keep the concealment a light leaves (`MissChanceWithoutMagicalDarknessAgainst`, `CharacterController.GetMissChanceWithoutMagicalDarkness`), and Faerie Fire's believed aim tests the height a foe was last seen at (`LastKnownPositionTracker.GetLastKnownElevation`, `TargetNumbers.BelievedElevationOf`); AI-105 filed (no Faerie Fire aim at a height); `TargetNumbers.SquareOf` removed; a light zone's registration also marks the dark squares dirty (`AreaEffectManager`).
- **Names as built:** `SpellNames.FAERIE_FIRE`, `DEEPER_DARKNESS`; `GameManager.TryResolveFaerieFireSpell` (an area handler, spell resistance per creature) and `CreateDeeperDarknessArea`; `CharacterController.IsOutlinedByFaerieFire`, `IsVisiblyOutlined` (the shared question, read where Glitterdust's outline was), `FaerieFireNegatesConcealment`, `GetMissChanceIfOutlined`; `DeeperDarknessAreaEffect : DarknessAreaEffect` (`RadiusText` is the virtual member); `Spell/AreaEffects/LightAgainstDarkness.cs`; `AI/Valuation/ConcealmentValue.cs` (`ZoneValue`, `OutlineValue`, `MissShare`); `AreaAimPolarity.Zone`; `TargetNumbers.BelievedSquareOf` and its siblings (`LocatesTruly`, `BelievedElevationOf`, `MissChanceWithoutMagicalDarknessAgainst`, added by the review); `PersistentAreaEffect.CastSpellLevel`, `LightAgainstDarkness.CastLevelOf` (review).
- **Deviation from item 6:** Deeper Darkness stays in `NpcSpellLoadouts.InnateMissing`, re-labelled from SPL-346 to CRE-313: it is a cleric spell, not on the game's sorcerer list, and `InnateCasterTests` pins the list to what the builder computes, so the red dragon's sample cannot know it until CRE-313's extra class list is built. It left `AdeptCastingTests`' missing list as planned.
- **Found by the scenarios:** an outlined ally counted as a casualty of Faerie Fire's burst, so a profile that spares allies refused every aim beside its fighter; an outline now harms no one (`SpellcasterAIProfile.GetPlacementCasualties`; its cost is already in `OutlineValue`). An AI caster in a foe's reach does not cast Darkness when its defensive cast is unlikely (the existing `EvaluateDefensiveCasting`), so `rules/darkness-cast-by-ai` stands three squares off.
- **Anticipation:** `ConcealmentValue.MissShare` counts Blind-Fight's melee reroll, which the attack does not roll yet (CHR-021).

### 8c. Suggestion and the language-dependent rule (`b16-suggestion-spell`)

Added 2026-12-02 on the owner's answer to Q3. IDs: SPL-346 (closed with its suggestion half), SPL-334 (the language-dependent descriptor). Behaviour, *broad*: Command, Enthrall and Mass Suggestion stop working on creatures that cannot understand or hear the caster, and casters with Suggestion start to cast it. Never cut.

Research aid, not authority: `_work/q3_spells/suggestion.md` (local, read at 53d2e443; re-check every code claim).

1. Re-read PHB p.285 (suggestion), p.173-174 (compulsion, mind-affecting, language-dependent), p.29 (countersong), p.266 (protection from evil), p.180 and MM p.315 (spell-like abilities).
2. **Suggestion** (Brd 2, Sor/Wiz 3; Enchantment (Compulsion) [Language-Dependent, Mind-Affecting]; V, M, no somatic component; close range; one living creature; 1 hour/level or until completed; Will negates; spell resistance applies; not blocked by protection from alignment, the 2026-10-14 reading of CORE-038):
   - data; a single-target handler in the SpellId registry (`HandlerGate.SuccessNotNegated`) and its manifest row; the "living creature" target test;
   - it applies the bard's `Suggested` condition (`SuggestedConditionData`: the one course, leave the fight; the cast's DC; the spell's duration), so the PC's forced turn and the NPC's turn run the existing `TurnCompulsion.Suggested` path.
3. **The language-dependent rule, in the shared cast path for every spell with the descriptor** (Command, Enthrall, Mass Suggestion, Suggestion) **and the bard's Suggestion** (SPL-334): no effect on a target of Intelligence 2 or less or none (the 2026-10-14 reading, CHR-026), a deafened target or one in a Silence. The bard's own Intelligence test moves onto the same helper. Record a delegated reading for step 17: a telepathic creature's language-dependent spell-like ability needs no sound, so deafness and Silence do not stop it (MM p.187 telepathy; it matters for the mind flayer and the succubus).
4. Countersong: `BardicMusicRules.OngoingSonicOrLanguageEffectDC` reads the stored `SaveDC` of any `Suggested` condition, not only the bard's.
5. The AI prices it with `SpellValue.ControlValue`; the legality test refuses a target the rule or the target line refuses (mind-affecting immune, not living, Intelligence 2 or less, deafened, silenced, already suggested by this caster), so the AI never picks one. A suggested PC walks out of the fight for hours: that is the rule; count how often it happens in the soaks and report it.
6. Retire the stand-ins: suggestion leaves `NpcSpellLoadouts.InnateMissing` (`InnateCasterTests`); the Staff of Enchantment's stub casts the real spell if the staff path can, otherwise note it. Delete SPL-346. The dragons' `charm_person` stand-ins stay for step 17 (CRE-015). Mass Suggestion still charms (SPL-139: its courses are the owner's open question).

Tests:
- `SuggestionRulesTests`: the data, the DC as a spell and as a spell-like ability (10 + 3 + Charisma), each case of the language helper;
- scenarios: `rules/suggestion-leaves-fight-ui`, `rules/suggestion-npc-on-pc` (an AI-run caster; the PC's next turn is forced), `rules/suggestion-language-gate` (a wolf, a deafened fighter and an ordinary fighter; Command at the wolf), `rules/suggestion-countersong`;
- the recipe's rows: `SpellHandlerRegistryTests`, `SpellRoutingGoldenTests` (regenerate on purpose, raise `passed`), `SpellComponentRulesTests`, `SpellLevelForClassTests`, `InnateCasterTests`; `BardClassRulesTests` keeps its verdict.

TEST BUDGET:
- scenarios at seeds 1-5: the new scenarios (`rules/suggestion-*`), `rules/bard-*`, `rules/*suggest*`, `rules/*charm*`, `rules/*silence*`, `rules/*deaf*`, `rules/cast-*`, `rules/npc-cast-*`, `rules/ai-*`, `rules/caster-*`, `rules/specials-spawn-*`, `smoke/*`. Check each glob against the catalog first;
- static: the suites above, `OmniscienceLintTests`, `AiSpellScaleTests`, `SaveRulesTests` if it exists, the new suite;
- the three soaks, every moved seed classified (Command against animals and deafened targets; NPC bards and sorcerers with Suggestion).

**Built 2026-12-02** (TESTING 3.2 and 3.4, RULES_COVERAGE 4.1, AI.md 3.3 and 7.4, AI_ACTION_COVERAGE, PC_NPC_PARITY, CREATURES, SPELLS_AND_METAMAGIC, the spells architecture doc, DEVELOPMENT_RECIPES; not committed at writing). Behaviour broad in the rules as planned (Command and Mass Suggestion now fail against a creature of Intelligence 2 or less, a deafened one or one in a Silence; the bard's Suggestion adds the deafened and Silence cases to its Intelligence test), narrow in play: every budget, smoke and soak hash is equal to step 8b's review (no soak creature has Suggestion or meets the gate; a PC was suggested 0 times in 147 soak fights). SPL-346 deleted; SPL-334 narrowed to Low (the game stores no languages, so a creature of Intelligence 3 or more always understands; Enthrall is a self-targeted placeholder the gate cannot reach); SPL-139 updated. Four delegated readings in RULES_COVERAGE 4.1: the language rule for every spell (Intelligence 2 or less or none, a deafened target, a target or speaker inside a Silence), telepathy for step 17, Suggestion's target line, and the course and its end.
- **Names as built:** `SpellNames.SUGGESTION`; `Spell/Casting/Core/LanguageDependentRules.cs` (`IsLanguageDependent`, `Problem` for controllers and for stats with a `telepathic` flag, `SpellProblem`, `HasLanguage`, `MinimumIntelligence`, the four `Reason*` texts); `SpellResult.LanguageNotUnderstood`; `GameManager.TryResolveSuggestionSpellEffect` (`GameManager_Spells_S.cs`, registry gate `OkKept`); the Suggestion line in `IsValidTargetForSpell` (`SpellTargetingService.IsValidLivingTarget`); `BardicMusicRules.OngoingSonicOrLanguageEffectDC` now `internal` and reads any `SuggestedConditionData.SaveDC`; `TargetNumbers.LanguageProblem` and `SuggestedBy`; tests `Tests.Combat.SuggestionRulesTests` and `Catalog/CastPipelineScenarios.Suggestion.cs`.
- **Item 2's target test:** only the target line (one living creature) refuses a PC's aim; a living target immune to mind-affecting effects or unable to understand is a legal target, the spell is cast and has no effect (the slot is spent). The AI refuses both through `ScoreEnemyTarget` and `ControlValue`, not through the core's legality test, so the PC and the AI share the rule and differ only in the choice.
- **Item 3:** the speaker's own Silence also stops the words (PHB p.279), unless the speaker is telepathic. Enthrall is a self-targeted placeholder, so the shared gate (which skips a spell aimed at the caster) never runs for it yet.
- **Item 6:** the Staff of Enchantment keeps Suggestion as a stub (`StaffDatabase`, now `SpellNames.SUGGESTION`): the staff path applies Debuff and Control effects to the wielder and cannot aim at a creature (ITM-087). The gold dragon's sample knows the real Suggestion; `NpcSpellLoadouts.InnateMissing` has no DR4 row left (no MM sample spell is missing from `SpellDatabase`); its 13 rows are CRE-313 cleric spells cast as arcane, Deeper Darkness among them.
- **Mass Suggestion:** still charms (SPL-139); its handler now refuses a target the language rule refuses, per target, with a log line.
- **Review (2026-12-02):** `LanguageDependentRules.HasLanguage` reads the creature's own Intelligence (`GetBaseAbilityScore`), not one lowered by ability damage, as the bard's test did (delegated RAW reading, RULES_COVERAGE 4.1); the AI also skips a foe already suggested by an ally of the caster (`BardicMusicRules.IsSuggestedBySideOf`, read through `TargetNumbers.SuggestedBySide`, which replaces `SuggestedBy`; `AISpellcastingStrategist.IsRefusedLanguageOrSuggestionTarget` holds both refusals, and the target choice's fallback no longer returns such a foe); a single-target spell is valued at the nearest foe the aim would take when the turn's foe is refused (`SpellValue.FoeFor`, the AI-059 swarm fallback widened to both refusals), so a wizard whose nearest foe is deafened still suggests another; `AreaAimSearch.WouldAffect` takes the caster (an optional third parameter) so a silenced speaker counts as the cast counts it. Tests: `SuggestionRulesTests` gained the AI's refusals (`ControlValue`, `IsWorthwhileSpellTarget`, `WouldAffect`) and the damaged-Intelligence case; `rules/suggestion-language-gate-ai` is the AI twin of the language gate (two AI wizards: the first suggests to the one foe that can understand, the second casts none because that foe already follows its ally's).

### 9. Midpoint full regression (`regression-midpoint`)

Kind: regression. Run through the Unity MCP:
1. the static runner in edit mode, then the Play pass in its own Play session; both verdicts OK;
2. `QueueFresh("rules/*,smoke/*", "1-5", "")`;
3. `QueueFresh("soak/dmg-random-encounters", "1-50", "perSession=10")`, `QueueFresh("soak/dmg-casters", "1-49", "perSession=10")` and `QueueFresh("soak/dmg-specials", "1-48", "perSession=10")`, as separate batches.
4. `QueueFresh("smoke/*", "1-5", "group=pair")`: grouping on and off stay equal with the new height state.

Record in TESTING 3.2:
- the figures;
- the special columns against step 1's specials baseline, the flight columns (`flightMoves`, `elevationChanges`, `falls`, `flybyAttacks`) among them;
- each soak's Stalemate count against step 1 (fliers out of reach can stall fights);
- the caster columns against batch 15's follow-up;
- the AI-080 disagreement counts;
- the decision time.

A new Fail, or a new kind of AI-080 disagreement, blocks step 10. Change no game code; file any regression as a new issue.

**Run 2026-12-02** on 010fe270 (TESTING 3.2 and 3.5; not committed at writing). Both static passes OK; `rules/*` 3920 jobs, 0 Fail (55 Known: SPL-155 and the ten open `rules/specials-spawn-*` pins; batch 15's 6 Inconclusive); smoke and `group=pair` all Pass; the three soaks all Pass and hash-equal to step 8c's review soaks. The 85 rules jobs and the 7, 17 and 21 soak seeds that moved against the batch 15 follow-up and step 1's specials baseline are each placed by `ScenarioTraceDiff.FirstDivergence` at step 1b (creatures without a Constitution score alive), 2 (the fly speed in the creature's record), 5, 7 (the landing of a flier at 0 ft. that misses its minimum forward speed; the Large creature's 5-foot step) or 8 (DC10). Special columns: only the flight columns count (`flightMoves` 83, `elevationChanges` 33 in the specials soak; `falls` and `flybyAttacks` 0). Stalemates 2, 0 and 3 against step 1's 1, 0 and 4, none from a flier out of reach. AI-080: the batch 15 follow-up's 11 kinds, `aiRun` 0. Decision time: the baseline soak's p95 14.72 ms, max 68.7 ms, no jump. Nothing filed; step 10 is not blocked. The `group=pair` smoke run holds no flier, so grouping with the height state is still unchecked; step 20 adds a `group=pair` run over the flier scenarios for it.

### 10. Breath modes and failed-save effects (`b16-breath-modes`)

IDs: CRE-077, CRE-282, CRE-017 (breath half), AI-008 (data half), CRE-074 (the digester's stream). Behaviour, narrow.

1. Add `BreathEffect` and `BreathWeaponDefinition.FailedSaveEffect`. `NPCDefinition.BreathModes` replaces `SecondaryBreathWeaponDefinition`. The recharge stays one counter, rolled from mode 0's dice (R4).
2. One executor and one core for every mode. `ActionContext.BreathMode` selects the mode.
   - A damaging mode saves for half, with Evasion only on Reflex half; an effect mode saves to negate.
   - The effect is applied in the same per-target loop and log, through the shared appliers: `Petrified` as the cockatrice applies it (CRE-274 unchanged), conditions through `GameManager.ApplyCondition`, slow through the Slow spell's effect, Strength damage through the ability-damage path, and repulsion as a compulsion behaviour.
   - Each applier checks immunity: dragons against sleep and paralysis (R4), and the breather against its own breath.
3. Data:
   - the gorgon (R6);
   - every metallic gas by MM p.80-91, cones at the size table's length, with the gold gas fixed (R5, F9);
   - the digester's stream as a second mode (a target within 5 ft);
   - the ten mephits' breaths (R6; recharge and penalties verified at this step).
4. The PC panel lists one breath entry per mode, through the same `CanStart` and executor.
5. Keep the private name `NPCExecuteBreathWeaponForAI` and its log text, so existing breath hashes hold. `Performed` comes from a returned flag.

Tests:
- `BreathModeTests`: every mode's shape, save and effect; immunity; the shared recharge; the template unchanged after a spawn;
- `rules/breath-gorgon-petrifies-ui` (a PC-controlled gorgon);
- `rules/breath-brass-sleep-gas-ui`;
- `rules/breath-mephit-summoned-ui`.
- **Pins to turn** (step 1, TEST BUDGET rule item 5): `rules/specials-spawn-gorgon` (CRE-077) pins a breath of `0d0` damage, no public member of `BreathWeaponDefinition` whose name contains "Effect" (read by reflection) and no `SpecialTrace.BreathEffect` mark. The AI-run gorgon does not breathe before step 11, so nothing in that job fails by behaviour: if the failed-save effect is not a public `*Effect*` member of `BreathWeaponDefinition` (a breath-mode type, say), turn the pin by hand into an expectation of the gorgon's petrifying mode. `rules/specials-spawn-fire-mephits` (CRE-017) pins that no spawned mephit has a breath weapon and that the job holds no `SpecialTrace.Breath` mark; it fails when the mephits get theirs. CRE-017 stays open for the spell-like half (step 17), so rewrite the pin for what is still text.

TEST BUDGET:
- scenarios at seeds 1-5: `rules/*breath*`, `rules/dragon-*`, `rules/area-origin-*`, `rules/*charge*`, `rules/slot-reuse-*`, `smoke/*`;
- static: `ActionCatalogTests`, `ActionPanelParityTests`, `AttackValueTests`, `SpontaneousCastAvailabilityTests`, `AreaOriginTests`, `DamagePacketRulesTests`, `NpcSlotReuseTests`, `NpcFeatDataTests`, the new suite;
- the three soaks. They are expected hash-equal: no AI uses a new mode before step 11. Classify any move.

**Built 2026-12-02** (TESTING 3.2 and 3.4, RULES_COVERAGE 4.1 and the breath row, AI.md, AI_ACTION_COVERAGE, CREATURES, DEVELOPMENT_RECIPES "Add a monster", ARCHITECTURE; not committed at writing). Behaviour narrow as planned: a controllable breather breathes any mode with its effect; no AI uses a new mode. every smoke, slot-reuse, area-origin and soak hash equal to the midpoint's (baseline soak 50, caster soak 49, specials soak 48, 0 moved); the moved budget hashes are the twelve `rules/specials-spawn-*` scenarios (their `generated` facts and three expectations' text), `rules/dragon-breath-recharges` (one added audit note) while `rules/breath-costs-standard-ui` moved in the first run only at the harness's refusal note and is equal since the note's text was restored, each placed by `ScenarioTraceDiff.FirstDivergence`. CRE-077, CRE-282, CRE-318 and CRE-319 deleted; CRE-017 narrowed to the spell-like abilities and fast healing, CRE-074 to the ankheg, AI-008 to the AI half (step 11); CRE-321 and CRE-284 annotated; CRE-324 filed (the copper slow gas is the Slow spell's effect: dispellable, ends Haste). Seven delegated readings in RULES_COVERAGE 4.1.
- **Names as built (the renames step 11 builds on):** `SecondaryBreathWeaponDefinition` and `NPCDefinition.SecondaryBreathWeapon` are gone; `NPCDefinition.BreathModes` (a list of `BreathWeaponDefinition`, mode 0 the primary; `BreathWeapon` reads and sets mode 0, null clears every mode; `NPCDefinition.CloneBreathModes` for `Clone` and the templates' copies); `BreathWeaponShape.Stream`; `BreathWeaponDefinition.ModeName`, `FailedSaveEffect`, `DealsDamage`, `Label()`, `Clone()`; `Combat/Special/Breath/BreathEffect.cs` (`BreathEffectKind` None, Petrify, Condition, Slowed, AbilityDamage, Repel, AttackAcPenalty; the builders `Petrification`, `ConditionFor`, `Slow`, `Weakening`, `Repulsion`, `Torment`; `BreathEffectRules.Immunity` and `RollDurationRounds`); `DragonData.BreathConeFeet(size)` and `NPCDatabase.BuildMetallicGasMode` (replacing `BuildSecondaryBreathWeapon`); `NPCDatabase.MephitBreath`; `CharacterController.ConfigureBreathModes`, `BreathModeCount`, `GetBreathMode(int)`, `UseBreathWeapon(int mode = 0)` (one cooldown from mode 0's dice and uses), `ApplyPetrification` (the cockatrice's applier, now shared); the secondary API (`ConfigureSecondaryBreathWeapon`, `UseSecondaryBreathWeapon` and the rest) removed; `ActionContext.BreathMode`; `GameManager.ActionCore_BreathWeapon(actor, aimTarget, mode, result)`; `GameManager.AimBreathWeapon(npc, target, mode)` (a stream aims the target's squares within its range); the private `NPCExecuteBreathWeaponForAI(npc, aimTarget, mode, result)` keeps its name and its damaging log text, an effect mode's header reads "unleashes a N-ft {shape} of {label}!", and `ActionOutcome.Performed` is set after `UseBreathWeapon`; `GameManager.ApplyBreathEffect` (the shared appliers: `ApplyPetrification`, `ApplySleepState` with a breath source, `ApplyCondition` plus Helpless for Paralyzed, `ApplySlowedState` with a Slow clone at the breather's Hit Dice, `ApplyAbilityDamage`, `Suggested` with `SuggestedCourse.CompelledAway`, the new `Tormented` condition); `GameManager.MonsterAbilityLabel(pc, def, mode, modeCount)` and `ChooseMonsterAbilityTarget(pc, def, breathMode)`; `MonsterAbilityExecutors`' `ModeRefusal`; `Step.MonsterAbility(actionId, target, breathMode)` in the harness. `DragonAIProfile.EvaluateSecondaryBreathWeapon` still has no caller (step 11 deletes it).
- **`AIService.HasHeightIndependentAttack`** counts a breath weapon only for a creature with the Dragon profile, the only routine that breathes before step 11: the mephits' new breaths would otherwise have let a flying Animal-profile mephit hold its height for a breath it never takes. Step 11 widens it with the breathers.
- **Hash-neutral by design:** the dragons' and the hell hound's breaths, log lines and dice are unchanged; `rules/breath-costs-standard-ui` keeps its refusal note for a creature with one mode; `rules/dragon-breath-recharges` gained one note (`audit.mephits`, every mephit 1d4, MM p.181-184) and nothing else; the twelve `rules/specials-spawn-*` jobs moved only at their `generated` facts and their expectations' text.
- **Review fixes (2026-12-02):** `BreathEffect.IsEnchantment` (set by `Repulsion`) and `BreathEffectRules.SaveContextFor` (the core's save context: the bronze gas is an enchantment, MM p.82, so the bonuses against enchantments apply); `BreathEffectRules.Immunity` honours freedom of movement against the paralyzing and slow gases (PHB p.233); `AimBreathWeapon`'s stream needs line of effect to its target's space (PHB p.176); `CharacterController.ApplyPetrification(source, sourceName, sourceCategory, sourceId)` (was `ApplyPetrification(string)`) goes through `GameManager.ApplyCondition`; `rules/breath-brass-sleep-gas-ui` proves the shared recharge in rounds 2 and 3; new `rules/breath-digester-stream-ui` and `rules/breath-digester-stream-scripted`. Filed CRE-325 (the duergar's paralysis immunity) and CMB-310 (a gas's Suggested replaces a Suggestion); the shared type-trait sleep and paralysis helper is left to CRE-287 (it changes spell outcomes). The `HasHeightIndependentAttack` gate changes an AI-run chimera's (and gorgon's and mephit's) height choice, unverified by any scenario (AI-104, AI.md). Every budget hash and all three soaks equal after the review (TESTING 3.2).
- **Not built (by plan or found):** the AI's choice of mode and every non-dragon breather's turn (step 11); the ankheg's acid supply (CRE-074); the slow gas as a supernatural effect (CRE-324). Not verified by hand in Play mode (the PC's Monster Abilities list with two modes is covered by the `-ui` scenarios only).

### 11. Breath for every breather (`b16-breath-for-every-breather`)

IDs: AI-033, AI-008, AI-037 (its text). Behaviour, *broad*.

1. Add `BreathValue.ThisTurn`, moved out of `DragonAIProfile` and `DragonBreathValueThisTurn`. Each mode is valued: damage by `ExpectedBreathDamage`, an effect by DC2. `DragonAIProfile`'s thresholds become inputs, and a non-dragon defaults to 1 foe and 0 allies hit.
2. `AIService.ChooseBreathOption` generalises `ChooseDragonOption` (same logic, the dragon's trace row unchanged). The Dragon, AggressiveMelee, DefensiveMelee, Grappler, Animal and ranged routines ask it before their melee branch. It is gated cheaply before any path search.
3. The choice between modes is the highest value; `EvaluateSecondaryBreathWeapon` and `WantsToUseSecondaryBreath` are deleted.
4. Keep the AI-102 results: a single-action creature values the stand-still breath and its legal partial charge (the batch 15 follow-up). Keep the hell hound's preference through the comparison.
5. Record in AI.md and AI_ACTION_COVERAGE.md that every breather breathes. AI-037's text keeps only the multi-turn tactics.

Tests:
- `BreathValueTests`: an effect mode's value; mode choice; a non-dragon breath against its full attack; the single-action cases of AI-102;
- `rules/behir-breathes-ai`, `rules/gorgon-breathes-ai`, `rules/copper-dragon-slow-gas-ai`, `rules/mephit-breathes-ai`.
- **Pins to turn** (step 1, TEST BUDGET rule item 5): `rules/specials-spawn-behir` (AI-033) and `-brass-wyrmling` (AI-008) pin "no breath in round 1" twice: no combat log line matching `unleashes a N-ft (cone|line) of` (`SpecialsScenarios.BreathLine`, the line of `GameManager.NPCExecuteBreathWeaponForAI`) and no `SpecialTrace.Breath` mark. A reworded breath line hides a breath from the first half only, so step 10's `Breath` mark must be in place; turn both pins into expectations that the creature breathes (the wyrmling its sleep gas at the fire-immune party), and add the gorgon's and the mephits' breath to their scenarios.

TEST BUDGET:
- scenarios at seeds 1-5: `rules/*breath*`, `rules/dragon-*`, `rules/area-origin-*`, `rules/*charge*`, `rules/ai-*`, `rules/*grapple*`, `rules/npc-dimension-door`, `rules/*potion*`, `smoke/*`;
- static: step 10's suites, `AIProfileFrameworkTests` and `AttackValueTests`;
- the three soaks, every moved seed classified. The baseline soak moves where the brass wyrmling or a summoned mephit breathes; the specials soak moves for groups 6-9; the caster soak moves for the copper dragon.

**Built 2026-12-02** (TESTING 3.2 and 3.4, AI.md 5.1-5.4, 5.7, 5.11 and 8.2, AI_ACTION_COVERAGE, AI_PLAYBOOKS, CREATURES, RULES_COVERAGE, SPELLS_AND_METAMAGIC, the tactics inventory, the AI architecture doc; not committed at writing). Behaviour broad as planned: every AI-run breather breathes, every mode valued. The specials soak moved 16 seeds, exactly groups 6-9 (the behir, the gorgon, the brass wyrmling and the fire mephits), each first diverging (`ScenarioTraceDiff.FirstDivergence`) within a few events of the breather's first breath line (the wyrmling at its move to the square of its sleep gas, where it breathed its fire line before); the gorgon's petrifying breath turns group 7 from 4 Victory to 3 Defeat; `npcBreaths` 4 to 52, `npcBreathEffects` 0 to 34. The baseline soak moved nothing (no brass wyrmling or summoned mephit breathes in its fifty fights) and the caster soak nothing (its young copper dragons weigh the slow gas each turn, the `BreathMode` trace row, and the acid line is worth more every time, e.g. 27.3 against 9.7). The twelve `rules/specials-spawn-*` scenarios: the behir, gorgon, brass wyrmling and fire mephits jobs moved at the breath, as their turned pins expect. AI-033 and AI-008 deleted; AI-037 rewritten to the multi-turn tactics and the gaps below; AI-020 and AI-104 updated. **Review (2026-12-03):** `BreathValue` reads foes through `TargetNumbers` only (the omniscience lint); an effect-only mode's search counts only foes it can still affect (the gorgon no longer aims at statues, the brass wyrmling's gas no longer at an elf: specials soak seeds 7, 19, 31 and 8, 20, 32, 44 moved, nothing else); damage on a sleeping foe costs DC2's sleep value; a summoned hell hound (Dragon profile, SM III) breathes through `TryBreathOptionTurn` at its profile's thresholds; the Dragon routine's breath is gated by `AiLegal.CanUse`. Added `rules/summoned-hell-hound-breathes-ai`, `rules/defensive-breather-breathes-ai` and `rules/ranged-breather-breathes-ai` (TESTING 3.2).
- **Names as built:** `DND35.AI.Valuation.BreathValue` (`EffectWeight`, `AlreadyAffected`, `AimFrom`, `ExpectedValue`, `FindBestStandStill`, `FindBestPosition`, `ModeThisTurn`, `ThisTurn`), `BreathThresholds` (`Default` one foe and no ally; `DragonAIProfile.BreathThresholds` from `MinEnemiesForBreath` and `MaxAcceptableAllyHits`) and `BreathPlan` (with its `Mode`); `AIService.ChooseBreathOption` and `BreathOption` (renamed from `ChooseDragonOption` and `DragonOption`, same logic; the `DragonChoice` row keeps its format, the plan's mode added for a creature with more than one, and a `BreathMode` row lists each mode's value); `AIService.TryBreathOptionTurn(npc, focus, styleAfter, BreathTurnOutcome)` for the aggressive and defensive melee routines, the ranged routine and a summoned creature's routine (`GameManager.AI_SummonedCreature`, added to the plan's list: an SM IV mephit and the SM III hell hound breathe, the hell hound, a Dragon-profile summon, at its profile's thresholds since the step's review); `GameManager.NPCExecuteBreathWeaponForAI(npc, aim, outcome, mode)`, the public overload with a mode. Deleted: `AIService.DragonBreathValueThisTurn`, `DragonAIProfile.FindBestBreathPosition`, `FindBestStandStillBreath`, `ExpectedBreathDamage`, `EvaluateSecondaryBreathWeapon`, `WantsToUseSecondaryBreath` and the profile's per-turn breath fields. `AIService.HasHeightIndependentAttack` counts every ready breath again.
- **DC2 as built:** an effect's value is the foe's current hit points times its chance to fail times the weight (1.0 petrification and paralysis, 0.8 sleep, 0.5 slow, repulsion and other conditions, 0.2 the mephits' torment); ability damage weighs 0.3 per point per 10 hit points, at most 1.0 (the plan named no scale; this is the reading built); nothing for a foe immune (`BreathEffectRules.Immunity`, the core's own test) or already affected; the highest value wins, a tie keeping the lower mode.
- **Decision time:** the first specials soak on the step's code measured p95 34.6 ms and max 200.8 ms (the gorgon's 60-ft cone searched from every square of its move: the Action bucket 1,910 ms against 260), a jump over twice the batch 14 step 1 baseline. Fixed in the step by exact bounds in `FindBestPosition` (a square with too few foes within the breath's length to beat the best plan so far is skipped before its path search, and the search stops at a plan that takes every foe and no ally): every hash equal with and without them; the specials soak then p95 20.3 ms, Action bucket 700 ms, the gorgon 128 ms over its 18 turns (827 before). A third bound tried, a square's path search only when one of its aims would win (p95 17.1 ms), doubled a young copper dragon's turn in the caster soak (seed 26, round 5: 112 to 204 ms; its unreachable squares then had their aims computed) and was taken out.
- **Legal set (AI-080):** the first soak also recorded one new AI-run disagreement kind, `breath-weapon: Action` (specials seeds 21 and 45: a fire mephit at 1 hit point moved toward its breath square, an attack of opportunity left it disabled, and the move had spent its one action). Both fire points now ask `AiLegal.CanUse` again after the move; every hash equal, `aiRun` 0 in every run since.
- **Scenarios:** `Catalog/BreathAiScenarios.cs` (`rules/behir-breathes-ai`, `-gorgon-`, `-mephit-` and `rules/copper-dragon-slow-gas-ai`) seat three sturdy heroes and a scripted watcher, within the harness's four PC slots (the plan's layouts named more).
- **Not built (by plan or found), AI-037:** one turn's comparison only; a non-dragon weighs its breath only against its attacks, after its own cast-first step; an effect's value grows with the foe's hit points; the move to a breath square ignores the attacks of opportunity it provokes (`rules/specials-spawn-fire-mephits` seeds 3 and 5); an average flier that breathes in place stalls and falls (specials seed 21; DMG p.20). Not verified by hand in Play mode.

### 12. The gaze rule (`b16-gaze-rule`)

IDs: CRE-076 (narrowed to the stances, the active gaze and the naga), CRE-174, CRE-220, CRE-112 and CRE-147 (their gaze parts). Behaviour, *broad*.

1. Add `GazeRules` and the `AuraAbilityDefinition` fields.
   - `ProcessTurnStartAura` no longer fires gazes.
   - At each creature's acting turn start, `GameManager.BeginActingTurn` calls `GazeRules.SaveAtTurnStart`. This happens before the IsControllable fork, so PCs and NPCs are treated alike.
   - For each gazer in range that it is looking at (R7, DR5), the creature saves through `SaveRollRules`. The gazer's allies roll the 50%. Own kind is immune. A blinded creature is safe.
2. Effects by id. In-scope data from the MM:
   - basilisk and medusa: petrified;
   - umber hulk: confusion as the spell at caster level 8;
   - chain devil: -2 on attacks for 1d3 rounds;
   - gauth: stunned 1 round, Will DC 14;
   - bodak: death, Fortitude DC 15.
3. The grimlock's immunity to gaze becomes data.
4. Every gaze save is traced, with the looking test's result.

Tests:
- `GazeRulesTests`: looking, line of effect, blind, own kind, allies, each effect;
- `rules/gaze-saves-at-looker-turn` (Ui and AI);
- `rules/gaze-blind-looker-safe`;
- `rules/gaze-own-kind-immune`.
- **Pins to turn** (step 1, TEST BUDGET rule item 5): `rules/specials-spawn-basilisk`, `-medusa` and `-umber-hulk` (CRE-076) pin the generic aura's line ("'s <gaze name> echoes across the battlefield", `GameManager.ProcessTurnStartAura`) exactly once, in the gazer's own turn (the last `turn_start` before it is `e1`), and no `SpecialTrace.GazeSave` mark. Turn them into expectations of a save at the start of each looker's turn.

TEST BUDGET:
- scenarios at seeds 1-5: `rules/aura-*`, `rules/gibbering-*`, `rules/frightful-presence-*`, `rules/slot-reuse-*`, `rules/save-bonuses`, `rules/blinded-*`, `rules/*confus*`, `rules/gaze-*`, `smoke/*`;
- static: `ActionCatalogTests`, `NpcSlotReuseTests`, `SaveBonusRulesTests`, `AIProfileFrameworkTests`, `CombatLogHelperTests`, the new suite;
- the three soaks, every moved seed classified. The specials soak's groups 1-3 move.

**Built 2026-12-03** (TESTING 3.2 and 3.4, RULES_COVERAGE 4.1 and the Gaze row, AI.md, AI_ACTION_COVERAGE, PC_NPC_PARITY, CREATURES, the tactics inventory, DEVELOPMENT_RECIPES "Add a monster", ARCHITECTURE and the combat and AI architecture docs; not committed at writing). Behaviour broad as planned: the specials soak moved 12 seeds, exactly groups 1-3 (the basilisk, the medusa, the umber hulk), each first diverging at the gazer's first turn, where the generic aura's line is gone (outcomes 29/17/2 -> 28/19/1 Victory/Defeat/Stalemate; `gazeSaves` 0 -> 55); the baseline and caster soaks, smoke and every budget filter but the three gaze pins hash-equal. CRE-112 and CRE-220 deleted; CRE-076 narrowed to the stances, the active gaze and the naga; CRE-174's gaze part fixed; CRE-147 had no gaze part (the gauth's gaze was text only and is now data, its DC corrected from 16 to 14); CRE-326 filed (a creature that cannot act makes no save) and fixed by the review; AI-013 updated.
- **Review fixes (2026-12-03):** the save moved from `BeginActingTurn` (where step 1 above placed it) to `GameManager.BeginCombatantTurn`, before the turn-skip gate, so a creature that cannot act still saves (MM p.309: each opponent saves at the beginning of its turn; CRE-326 fixed); the skip gate takes the turn of a looker the gaze disabled, so `LoseTurnAfterGaze` is gone. The immunities that go with an effect id moved to `AuraEffectRules.Immunity`, read by `GazeRules.Immunity` (after its own-kind test) and by `ProcessTurnStartAura` (which now also spares a creature with no Constitution score from a Fortitude aura, MM p.312), and the aura passes its bearer as the save's source (an alignment ward applies, PHB p.266). The destrachan is immune to gaze attacks (MM p.49, `immuneToGaze`), and `GazeRules.IsSightless` also reads the Sightless tag. GRID-037 filed (the looking test's line of effect is flat). Tests: `rules/gaze-disabled-looker-saves-ui` and `-ai`; `GazeRulesTests` checks for the destrachan, the tag and the shared immunities. Verified (TESTING 3.2, the review row): every budget filter hash-equal but the gaze scenarios and pins (first diverging at the earlier save) and the gauth's `rules/ranged-behaviour-melee-only-approaches-ai` (the foe's stunning-gaze save, step 12's own change); baseline and caster soaks 0 moved; specials soak 3 moved, only the defeat's call site.
- **Built:** `Combat/Special/GazeRules.cs` (new): `AuraEffectRules` (`ConditionFor`, `RollDurationRounds`, `SaveTypeOf`; replaces `AIService.AuraEffectToCondition`) and `GazeRules` (`LookingTest` returning a `Look` with its reason, `IsLooking`, `IsSightless`, `KindOf`, `SameKind`, `Immunity`, `SaveAtTurnStart`; dice contexts "Gaze save" and "Gaze avert"; marks `SpecialTrace.GazeSave` and `GazeAvert`). `AuraAbilityDefinition`: `IsGaze`, `OwnKindImmune`, `HdCap`, `ImmuneAfterAnySave`, `EffectCasterLevel` (the plan's "effect id" is the existing `AuraEffectType`, extended with `AttackPenalty`, `Stunned`, `Death`, `Paralyzed`). `GameManager.ApplyAuraEffect` (one applier for the aura and the gaze) and `SlayByDeathEffect`; `ProcessTurnStartAura` skips gazes and reads `HdCap` and `ImmuneAfterAnySave`. `GameManager.BeginActingTurn` runs the gaze saves after the Turn Undead check and before the bearer's aura; a looker the gaze disables loses the turn (`LoseTurnAfterGaze`), and `SingleNPCTurnFromInitiative` stops when `BeginActingTurn` returns true. Own kind: `NPCDefinition.BaseCreatureId` (set by `DungeonEncounterSpawner` on its spawn clones) and `CharacterStats.BaseCreatureId` (set by `InitializeNPCFromDefinition`). The `Unnerved` condition (-2 on attack rolls, Refresh). `CreatureImmunities.immuneToGaze` (the grimlock). Data: basilisk and medusa `IsGaze`; umber hulk caster level 8, 8 rounds, mind-affecting enchantment; chain devil `AttackPenalty` for 1d3 rounds; gauth stunning gaze (Will DC 14, 1 round); bodak death gaze (Fort DC 15) and its text; spirit naga `IsGaze` (its charm is step 19).
- **Tests:** `GazeRulesTests` (57; 27 in edit mode); `Catalog/GazeScenarios.cs`: `rules/gaze-saves-at-looker-turn-ai`, `-ui` (the plan's one scenario split by controller), `rules/gaze-blind-looker-safe`, `rules/gaze-own-kind-immune`; the three `rules/specials-spawn-*` gaze pins turned into the rule (`SpecialsScenarios.GazeSavedAtEachLookerTurn`, gaze saves forced to 20).
- **Not built:** the stances and the active gaze (step 13); line of effect is tested on flat squares (a wall's height is not read, GRID-037); no ethereal creatures exist, so the gaze against ethereal opponents is moot. Not verified by hand in Play mode.

### 13. Gaze stances and the active gaze (`b16-gaze-choices`)

IDs: CRE-076 (closed but for the naga's data, step 19). Behaviour, *broad*.

1. Add `GazeStance` and the catalog entry `gaze-stance` (a free choice on the creature's own turn, variants Normal, Averted and Shut, DR5, DC4).
   - The PC panel shows it while a gazer is in sight.
   - Shut treats the creature as blinded.
   - `GetMissChance` adds 20% (Averted) or 50% (Shut) against attacks at the gazer by that creature.
2. `ActionIds.Gaze` becomes a standard-action entry with no AoO and a creature target, run by a new executor through `GazeRules.ActiveGaze`. It replaces the placeholder and its `ActionCatalogTests` pin.
3. The AI (DC3): `AIService` sets the stance at its turn start and uses the active gaze when its value on the expected-hit-point scale beats its other standard actions. Both join `ActorActionSet`.

Tests:
- `GazeRulesTests` (extended: stances, concealment, the active gaze);
- `rules/gaze-avert-50-ui` and `-ai`;
- `rules/gaze-shut-eyes-ui`;
- `rules/gaze-active-standard-action-ai`.

TEST BUDGET:
- scenarios at seeds 1-5: step 12's filters, `rules/total-defense-*`, `rules/*conceal*`, `rules/ai-*`, `smoke/*`;
- static: step 12's suites and `ActionPanelParityTests`;
- the three soaks, every moved seed classified.

- **Built (2026-12-03):** `GazeStance` (Normal, Averted, Shut; a top-level enum in `Combat/Special/GazeRules.cs`) on `CharacterController` (`GazeStance`, cleared in `ResetForNewCreature` and by `GameManager.ResetCombatStateForNextEncounter` through `GazeRules.ClearStance`). `GazeRules`: `SetStance` (the one writer; shut eyes apply Blinded with no end and the source `ShutEyesSource`, unless already blinded; opening them removes only that blindness), `ClearStance`, `TryParseStance`, `VariantOf`, `StanceLabel`, `GazerInSight`, `StanceMissChance` (20% averted, 50% shut, at any creature with a gaze; read by `CharacterController.GetMissChanceCore` and named by `GetConcealmentDescription`), `ActiveGazeRefusal`, `ActiveGaze`; `SaveAtTurnStart` and the active gaze share `ResolveGazeSave` (an averting opponent rolls the 50% as an ally does; a shut-eyed looker or gazer meets no gaze in `LookingTest`, MM p.310's veiled eyes; the marks add the stance and, for an active gaze, "|active"; the Normal-stance log text and dice are unchanged). The catalog entry `gaze-stance` (`ActionIds.GazeStance`, Free, no AoO, Self, New; `GazeStanceActionExecutor` in `DefenseExecutors.cs`: refused off the creature's own turn and, while normal, with no gazer in sight; allowed by `ActorActionSet.CompulsionFilter`); the `gaze` entry is Standard, no AoO, a creature target, New (`ActiveGazeActionExecutor` in `MonsterAbilityExecutors.cs`, for any creature with a gaze), its OutOfScope pin replaced. The PC: the Gaze Stance button (`CombatUI.GazeStanceButton`, `SceneBootstrap`, `GameManager.OnGazeStanceButtonPressed`, its state in `ActionButtonPanel`: shown while a gazer is in sight or the stance is not normal) and "Gaze (Std)" in the Monster Abilities list. The AI (DC3): `AI/Valuation/GazeValue.cs` (`EffectWeight`, `FailChance`, `ActiveValue`, `SelfLossPerSave`; foes read through the new `TargetNumbers.GazeStanceOf` and `MeetsGaze`), `AIService.TryChooseGazeStanceForAI` (since the review before the flight branches and the rage check; a `GazeStance` trace row only with a gazer near or a stance held) and `TryActiveGazeOptionTurn` (asked first by `TryBreathOptionTurn`; a `GazeChoice` row; the move after the standard action), `BreathTurnOutcome.Gazed` and `UsedAbility` (the five call sites, the summon's in `GameManager.NPCTurns.cs` included). Renames: none of the plan's names; the plan's "averted 50%" for opponents reuses the allies' `AllyAvertChancePercent`. Harness: `Step.GazeStance(variant)` (`StepKind.GazeStance`; the step fingerprint reads the stance); `SpecialsScenarios.GazeSavedAtEachLookerTurn` ignores an active gaze's save; `rules/gaze-saves-at-looker-turn-ai` forces the avert d% to 100 (its AI-run looker now averts). Readings: RULES_COVERAGE 4.1 "Gaze stances and the active gaze" (2026-12-03).
- **Review (2026-12-03):** the stance is the authority for the shut eyes' blindness (`ConditionManager.ApplyCondition` lets another source's blindness stand in for it for its own rounds, `ReassertShutEyesBlindness` puts it back when a blindness ends or is cured while the eyes are shut, `GazeRules.EnsureShutEyesBlindness` at each turn start in `GameManager.BeginCombatantTurn`; `ClearStance` sets the stance before it removes the blindness); the sneak attack's concealment gate reads the attacker's stance (`GazeRules.StanceMissChance`; the gate's other attacker-specific concealment filed as CMB-311); a gazer may veil its eyes with no other gazer in sight (`GazeStanceActionExecutor.StartGate`, the PC button shown to a gazer); the active gaze needs a target the gazer sees (`ActiveGazeRefusal`, a Target refusal); the AI chooses its stance before its flight branches and a panicked creature keeps its stance (`ActorActionSet.CompulsionFilter`, PHB p.311); `ActionButtonPanel.HideAllActionButtons` hides the Gaze Stance button; `NpcSlotReuseTests` dirties and checks the stance. Readings: RULES_COVERAGE 4.1 "Gaze stances and the active gaze" (2), (5)-(8).
- **Tests:** `GazeRulesTests` (33 new at the build; the review adds the start gate's bars, the veil, the shut eyes' blindness against Glitterdust, an expiry and a cure, the blinded gazer's refusal and the averting rogue's sneak attack); `ActionCatalogTests` 466 (the gaze and gaze-stance golden rows, four monster-ability start gates); `ActionPanelParityTests` 93 (the Gaze Stance button mapped); `NpcSlotReuseTests` (the stance); `Catalog/GazeScenarios.cs`: `rules/gaze-avert-50-ui`, `-ai`, `rules/gaze-shut-eyes-ui`, `rules/gaze-active-standard-action-ai` and, since the review, `rules/gaze-active-standard-action-ui` (the Monster Abilities list's Gaze (Std) on the Ui path).
- **Not built:** the AI does not move to bring a foe into its gaze's range before an active gaze (it gazes from where it stands); the spirit naga's charm (step 19). Not verified by hand in Play mode (the Gaze Stance button and the Monster Abilities entry are driven by the harness's Ui path only).

### 14. Stench, and blood drain (`b16-stench`)

IDs: CRE-031. Behaviour, *broad*.

**Prerequisite (F27, found at step 1):** the ghast spawned dead (CRE-044). Met by step 1b (2026-12-02): the ghasts live and fight, so the stench is built and measured on the ghast and the troglodyte.

1. Add `StenchDefinition` and `StenchRules`, read at the bearer's acting turn start (DR6) for living creatures in range.
   - The bearer's kind is exempt; for the ghast, poison immunity applies (R8; verify each clause in MM p.119 and p.247).
   - Data: the ghast is sickened 1d6+4 minutes, the troglodyte 10 rounds. The nightmare's entry is corrected at step 19 or filed: MM gives it smoke, not stench.
   - The 24-hour ledger is cleared with the aura ledger.
2. Blood drain (cut-line half): the grapple blood drain of the vampire (MM p.251) and of the other in-scope `BloodDrainDefinition` users. It is applied in the shared grapple maintenance as each MM entry states (verify at step).

Tests:
- `StenchRulesTests`;
- `rules/stench-ghast-sickens` (Ui and AI), `rules/stench-immune-after-save`, `rules/stench-troglodyte-own-kind`;
- `rules/blood-drain-pin` (if built).
- **Pin to turn** (step 1, TEST BUDGET rule item 5): `rules/specials-spawn-ghasts` (CRE-031) pins no log line containing "stench", nobody Sickened and no `SpecialTrace.StenchSave` mark. It passed trivially while the ghasts spawned dead (CRE-044, finding F27); since step 1b the ghasts live and take turns (run 20261202-042041) and it still passes, so it fails when the stench is built: turn it into an expectation of the stench save.

TEST BUDGET:
- scenarios at seeds 1-5: `rules/*nause*`, `rules/*sicken*`, `rules/troglodyte-*`, `rules/npc-caster-spawn-has-spells`, `rules/aura-*`, `rules/slot-reuse-*`, `rules/save-bonuses`, `rules/*grapple*`, `rules/ai-nauseated-*`, `rules/stench-*`, `smoke/*`;
- static: `GhoulTouchRulesTests`, `NpcSlotReuseTests`, `SaveBonusRulesTests`, the new suite;
- the three soaks. The baseline soak moves where ghasts fight; the caster soak moves for group 3 (the troglodyte clerics).

- **Built (2026-12-03):** `StenchDefinition` (`Character/Creatures/NPCDatabase.cs`: `SaveDC`, `RangeFeet`, `Save`, `Condition`, the duration `DurationDiceCount`d`DurationDieSides` + `DurationBonus` in units of `RoundsPerUnit` rounds, `LivingOnly`, `OwnKindExempt`, `PoisonEffect`; `Clone`) replaces `NPCDefinition.StenchAuraDC/Range` with `NPCDefinition.Stench`; the ghast DC 15, 10 ft., 1d6+4 minutes (MM p.119), the troglodyte DC 13, 30 ft., 10 rounds, own kind exempt (MM p.247); the nightmare's stench data removed, since its MM ability is smoke (MM p.194-195; CRE-327 filed rather than modelled at step 19). `CharacterController.ConfigureStench` (cleared in `ResetForNewCreature`), `HasStenchAura`, `GetStenchDefinition`; `GameManager.InitializeNPCFromDefinition` configures it. `Combat/Special/StenchRules.cs`: `Immunity` (the bearer; not alive; own kind by `GazeRules.SameKind`; poison immunity or neutralize poison's; no Constitution against Fortitude; the 24-hour ledger, `AIService.HasAuraSaveImmunity` under "Stench", cleared with the aura ledger and forgotten for a reused slot, CRE-046; already sickened by this bearer's stench), `SaveAtBearerTurnStart` (from `GameManager.BeginActingTurn` after the aura, before the IsControllable fork: `SaveRollRules.Roll` with the poison context and the bearer as source, a `SpecialTrace.StenchSave` mark per save, `GameManager.ApplyCondition` Sickened with the `SourceCategory` "Stench" on a failure, the ledger on a success, a header line only when someone saves) and `RemoveStenchSickness` (neutralize poison, `GameManager_Spells_N.cs`). The blood drain: `BloodDrainDefinition.OnPin`, `TempHitPoints`, `IsAbilityDamage`; the vampire's (MM p.251) and, new, the vampire spawn's (MM p.253) 1d4 Constitution drain with 5 temporary hit points on a pin; `Combat/Special/BloodDrainRules.ApplyOnPin` from the Pin Opponent case of `CharacterController` (a first pin and each successful renewal, PHB p.156), for every pinner; the gibbering mouther's drain is Constitution damage on a swallowed creature (MM p.126) and stays unread until swallow whole exists (CRE-328 filed). `NPCDefinition.Clone` and the skeleton, zombie and lycanthrope adapters (`CopyDefinitionFields`) deep-copy `Stench` and `BloodDrain`; `SkeletonTemplate` and `ZombieTemplate` clear both (MM p.226, p.266), `LycanthropeTemplate` the stench. Readings: RULES_COVERAGE 4.1 "Stench and the blood drain on a pin" (DR6, the already-sickened rule, poison context, allies, the ledger, temporary hit points). R8 named the ghast only for the poison clauses; both MM entries carry them, so both bearers apply them.
- **Tests:** `StenchRulesTests` (61 after the review, `play`); `NpcSlotReuseTests` (the ghast's stench through the new field); `Catalog/StenchScenarios.cs`: `rules/stench-ghast-sickens-ai`, `-ui`, `rules/stench-immune-after-save`, `rules/stench-troglodyte-own-kind`, `rules/blood-drain-pin-ui`, `rules/blood-drain-pin-spawn` (the vampire spawn's own data under the Ui callbacks) and `rules/blood-drain-pin-ai` (the scripted spawn through the AI grapple turn's executor, added by the review); `rules/specials-spawn-ghasts` turned into an expectation of the rule (`SpecialsScenarios.StenchSavedAtBearerTurns`). The run also lowered `DistanceLintTests`' allowance for `Services/AIService.cs` to 14 (step 13's commit had moved one site onto the primitives).
- **Review fixes (2026-12-03):** the stench DC is figured at read time (`StenchDefinition.DcAbility`, `StenchRules.SaveDC`: 10 + half the racial Hit Dice + the ghast's Charisma or the troglodyte's Constitution modifier, MM p.7), so the caster soak's troglodyte clerics roll against their own DC; the still-sickened test is a per-(creature, bearer) ledger in `StenchRules` (`IsUnderStenchOf`, cleared by `StenchRules.ClearAll`/`Forget` from `AIService.ClearAuraSaveImmunities`/`ForgetAuraSaveImmunities`, CRE-046), not the condition's tracked source, which a second bearer or a Ghoul Touch overwrote; `RemoveStenchSickness` ends only the stench's sickness (another source's stays or is put back for its rounds); unconscious, dying and asleep creatures save too, only the dead do not; the blood drain is left pending on the pin's result (`SpecialAttackResult.BloodDrainVictim`) and drunk by `BloodDrainRules.ResolvePending` after the pin's log, from the PC flow and the AI grapple turn alike, reporting a Constitution-0 kill (`TargetKilled`); the scenario harness's NPC path runs `GrappleAction("Pin")` through `RunGrappleActionForAI`, and `rules/blood-drain-pin-ai` covers the AI side; `rules/stench-troglodyte-own-kind` runs 2 rounds.
- **Not built:** the AI does not value a stench (no creature moves into or out of one for it) or seek a pin for the blood drain (the vampire's AI grapple is refused, AI.md); Delay Poison is a placeholder spell, so only Neutralize Poison ends the sickness; the stirge's drain is unchanged (CRE-273). Not verified by hand in Play mode (the log lines and a PC's Pin with a blood drain are driven only by the harness).

### 15. The spell-like ability core (`b16-spell-like-core`)

IDs: SPL-114, SPL-319 (narrowed: the gnome's SLAs are the PC case; the bard's and the Animal domain's SLAs stay), the gnome's SLAs (R3). Behaviour, narrow.

1. Add `SpellLikeAbility`, `SpellLikeAbilityState`, `CastSourceKind.SpellLike` and the request builders (architecture).
2. The cast core branches at each point F2 lists (R1, R2, DR2):
   - legality tests uses left, not slots;
   - no components, silence, deafness or arcane failure;
   - no counterspell either way (pass `isSpellLikeAbility`);
   - the spend and the snapshot refund a use;
   - the caster level is the SLA's or the Hit Dice;
   - the DC comes from `ExplainSpellLikeAbility`, preset on the clone;
   - no metamagic.

   The Cost stage no longer needs a `SpellcastingComponent` for an SLA (F3).
3. The PC: the cast button and `CastActionExecutor.CanStart` accept an SLA; the spell menu gains a "Spell-like abilities" block with uses left.
4. The gnome's R3 SLAs, on `RaceData` and granted by `RacialTraitRules`, at caster level 1, with the Charisma gate. Speak with animals is left out and filed (DR4).
5. DR1 and DR2 recorded. Close SPL-114 if the scenario proves it.

Tests:
- `SpellLikeAbilityTests`: each R1 difference, uses and refund, DC, caster level, the gnome's Charisma gate;
- `rules/sla-gnome-ui`, `rules/sla-silenced-casts`, `rules/sla-not-counterspelled`, `rules/sla-uses-per-day`, `rules/sla-ends-concentration-npc`;
- a fixture NPC with SLAs (Scripted).

TEST BUDGET:
- scenarios at seeds 1-5: `rules/cast-*`, `rules/concentration-*`, `rules/held-charge-*`, `rules/npc-cast-*`, `rules/grappled-npc-casts-legal-only`, `rules/*counterspell*`, `rules/*dispel*`, `rules/npc-reads-scroll*`, `rules/npc-wand-area*`, `rules/sla-*`, `smoke/*`;
- static: `CastCoreStageOrderTests`, `SpellHandlerRegistryTests`, `SpellRoutingGoldenTests`, `SpellSaveDCRulesTests`, `CasterLevelRulesTests`, `SpellComponentRulesTests`, `AiItemCastTests`, `MetamagicSystemTests`, `ConcentrationServiceTests`, `CounterspellRulesTests`, `CastRequestContextTests`, `MulticlassCastingTests`, `NpcSlotReuseTests`, the racial trait suite, the new suite;
- the baseline and caster soaks. Both are expected hash-equal unless the Quick Start party has a gnome.

- **Built (2026-12-03):** `Character/Creatures/SpellLike/SpellLikeAbility.cs` (`SpellLikeAbility`: the spell id, at will or uses per day or per hour, the stated caster level, the Charisma gate, the source; `SpellLikeAbilityState` on `CharacterStats.SpellLikeAbilities`: grant, spend, refund, rest, snapshot and restore, remove by source) and `SpellLikeAbilityRules.cs` (`Refusal`, `HasUsable`, `Listed`, `CasterLevel`, `SourceFor`, `BuildSpell`: a clone with the MM p.315 DC preset from `SpellSaveDCRules.ExplainSpellLikeAbility`; `AiCandidate`, `GrantAll` with DR4's warning, `ResetForRest`). `CastSourceKind.SpellLike` (`CastSource.SpellLikeId`, `SpellLikeCasterLevel`); `SpellCastRequest.ForUiSpellLike`, and `ForAI`/`AiSourceFor` read `SpellData.AiSpellLikeSource` (cleared by `SpellData.Clone`). The cast core's branches: Legality (`SpellLikeAbilityRules.Refusal`; no hold-the-charge for an SLA, `cannot-hold-charge`, SPL-362); Cost (no `SpellcastingComponent` needed, F3; the use spent and marked `SpecialTrace.SpellLike`); components, silence, deafness and arcane failure skipped (`CastComponentRules`, `SpellComponentRules`); `CasterLevelRules.For` reads the source; `MetamagicModifier.RefusalSpellLike` (DR2); Counterspell passes `isSpellLikeAbility` and skips the ring of counterspells; `ConsumePendingSpellSlot` and `CastResourceSnapshot` spend and refund a use; the grapple's cast test (`GrappleSystem`) and the catalog's cast action (`ActionCatalog`, `DelegatingExecutors`) accept an SLA. The PC: `OnCastSpellButtonPressed` and `ActionButtonPanel` accept a creature with only SLAs; `CombatUI.ShowSpellSelection(caster, spellComp, ...)` builds the "Spell-like abilities" block (uses left, caster level; a used-up ability disabled) and `BeginSpellLikeCast`; an unusable ability is refused before the cast starts. The gnome's dancing lights, ghost sound and prestidigitation (caster level 1, Charisma 10, 1/day, PHB p.17) on `RaceData`, granted by `RacialTraitRules.GrantSpellLikeAbilities` at `CharacterController.Init` and again at the party's rest (`RestorePartyAfterCombat`, with the uses reset, DR1); the svirfneblin's placeholder list cleared (its SLAs are not in the PHB race); speak with animals left out and filed (SPL-363, DR4). `NPCDefinition.SpellLikeAbilities` (cloned in `Clone` and the lycanthrope, skeleton and zombie creature templates' `CopyDefinitionFields`; the skeleton and zombie templates drop it, MM p.226, p.266) is granted at spawn by `InitializeNPCFromDefinition` (no entry fills it until step 17); `ResetForNewCreature` clears the state (CRE-046). Eleven delegated readings in RULES_COVERAGE 4.1 (DR1, DR2, DR4, silence and deafness, the grapple, the ring of counterspells, no gnome illusion +1 on an SLA, negative levels, the Charisma gate at use, the casting time, concentration and the held charge). SPL-114 deleted; SPL-319 narrowed (the bard's and the Animal domain's SLAs stay); CHR-019 updated; SPL-362 (an SLA cannot hold a touch charge) and SPL-363 (speak with animals missing) filed.
- **Tests:** `SpellLikeAbilityTests` (55, `play`: each R1 difference, uses and refund, the DC, the caster level, the gnome's Charisma gate, DR2); `Catalog/CastPipelineScenarios.SpellLike.cs`: `rules/sla-gnome-ui`, `rules/sla-silenced-casts`, `rules/sla-not-counterspelled`, `rules/sla-uses-per-day`, `rules/sla-ends-concentration-npc`, with the Scripted fixture (a goblin or the neutral mage granted magic missile 1/day and ray of frost at will by a `Tweak`, not a database entry, so no suite that walks every NPC entry changes) and the new typed step `Step.CastSpellLike(spellId, target)` (Ui: the cast button and the menu's SLA block through `Harness_SelectSpellLike`; Scripted: `SpellLikeAbilityRules.AiCandidate`). `CombatPresentationTests` classes `BeginSpellLikeCast` as Live, and the forwarding `ShowSpellSelection` overload calls `CatchUpBeforePrompt` first.
- **Results (TESTING 3.2):** compile 0 errors, 504 warnings; static edit and Play passes OK (Play 20261203T094102Z-play, 0 regressions, after the first pass's `CombatPresentationTests` regression was fixed); every budget filter at seeds 1-5 OK, 0 non-SLA hash moved; `rules/sla-*` 25/25 Pass (run 20261203-045016, after a fix to two of its expectations); the three soaks Pass and hash-equal (50, 49, 48; the Quick Start party has no gnome; `npcSpellLikes` 0).
- **Review fixes (2026-12-03):** `SpellLikeAbilityRules.BuildSpell` also sets the clone's `SpellLevel` to the MM p.315 level (so the defensive, grappled, damage and globe checks read it; `GetEntangledCastingSpellLevel` returns it for an open SLA cast instead of a class list's level) and fixes its dice at the ability's caster level (`SpellDiceRules.BakeForCasterLevel`); a held spell-like charge keeps its caster level for the delivery (`SpellcastingComponent.HeldTouchSpellLikeCasterLevel`, `CastSource.SpellLikeCasterLevel` on both delivery builders, read by `CasterLevelRules.For`); `SpellLikeAbilityRules.CasterLevel` adds a worn item's caster level bonus to a stated level too; the lost-cast log and the spend errors name a use, not a slot. RULES_COVERAGE 4.1 readings 12 and 13. `SpellLikeAbilityTests` 71; new Ui scenarios `rules/sla-ends-concentration-ui` and `rules/sla-provokes-ui`.
- **Not built:** the AI does not choose an SLA yet (step 16; only a Scripted step casts one); no MM entry has a list (step 17); a creature with only SLAs cannot hold a touch charge (SPL-362). Not verified by hand in Play mode (the menu block and the cast button's state).

### 16. SLAs in the AI (`b16-spell-like-ai`)

Behaviour, narrow (the fixture only, until step 17 gives creatures their lists).

1. Add `AiSpellLikeCandidates` (DC5), joining `ScoreCastableSpells` after the item candidates. `ScoreCastableSpells` and `TryExecuteSpellcastAction` accept an SLA-only caster (F3).
2. `DefinitionGivesSpells` counts SLAs, so a Caster archetype with SLAs gets `SpellcasterAIProfile`. Batch 13's rule otherwise stands.
3. `BestSpellValueThisTurn` (AI-101) reads SLA candidates, so the potion trigger weighs them.
4. The SLA cast joins `ActorActionSet`. Every term is traced, with the use count.

Tests:
- `AiSpellLikeCandidatesTests`: the cap, no-effect skips, uses left, at will;
- `rules/sla-fixture-casts-ai`;
- `rules/sla-fixture-potion-weighs-sla`.

TEST BUDGET:
- scenarios at seeds 1-5: `rules/ai-*`, `rules/npc-*`, `rules/caster-*`, `rules/drider-casts`, `rules/dark-naga-casts`, `rules/npc-dimension-door`, `rules/*potion*`, `rules/sla-*`, `smoke/*`;
- static: `AiItemCastTests`, `AiSpellScaleTests`, `AiConsumableChooserTests`, `AIProfileFrameworkTests`, `InnateCasterTests`, the new suite;
- the three soaks. They are expected hash-equal: no spawned creature has SLAs yet. Classify any move.

- **Built (2026-12-03):** `AI/Spellcasting/AiSpellLikeCandidates.cs` (global namespace, stateless): `MaxSpellLikeCandidates` (6), `IsSpellLikeCandidate`, `CanCastAnything` (a casting class or a usable ability with a modelled combat effect, `HasUsableCombatAbility`, since the review; the rules' and the catalog's gates keep `SpellLikeAbilityRules.HasUsable`), `Candidates` (DC5's order: spell level, then uses left with at will first, then the grant order; the per-spell skips run before the cap), `Build` (`SpellLikeAbilityRules.Refusal`, `AISpellcastingStrategist.HasNoModelledCombatEffect`, `NeedsCasterChoiceAiCannotGive`, `IsBuffStillActive`, then `SpellLikeAbilityRules.AiCandidate`), `DefinitionHasCombatAbility`, `CasterLevelFor`, `IsSelfOnly`, `Describe` ("Magic Missile (spell-like, 1/1 today, CL 9)"). `AIService.ScoreCastableSpells` takes the slots, the Magic-Missile-only filter and the item candidates only with a usable `SpellcastingComponent`, then adds the spell-like candidates; their metamagic value is 0 and their trace row name is `Describe`; `TryExecuteSpellcastAction`, `BestSpellValueThisTurn`, `HasCastableRangedSpell` and the Dragon routine gate on `CanCastAnything`, `TryGrappledSpellcastForAI` on a casting class with a component or a usable ability; `FindAreaPlacementForAI` keeps the source on its cast clone; `RankedSpellCandidatesBody` aims a self-only ability at the caster (skipped if the core refuses that). The ability's caster level feeds `AiItemCastCandidates.CasterLevelFor` and `RangeSquaresFor` (and `AiMetamagicPlanner.RangeSquaresFor`), `SpellValue.LastingRounds` and `CastingLevel`; `AreaAimSearch`'s cache key adds the ability's caster level for an SLA candidate only (other keys unchanged); `AISpellcastingStrategist.GetResourceManagementScore` gives 0 ("spell-like: a use, no slot spent"). `AIProfile.HasCastFirstSpellLikeAbility` (read first by `DefaultShouldTryCastBeforeMelee`) and `AiRangeRules.HasRangedMeans` count a usable cast-first ability. `GameManager.DefinitionGivesSpells` = `DefinitionGivesSpellList` (the old body, which alone still decides the spawn's `SpellcastingComponent`, so an SLA-only creature gets none, F3) or `AiSpellLikeCandidates.DefinitionHasCombatAbility`; `HasCastableSpellForPersonality` reads the same. Deviations from the plan's wording: the profile test counts only an ability whose spell is in the game and has a modelled combat effect (a creature with only detect evil or light keeps the Brute profile, AI-038's lesson), recorded in RULES_COVERAGE 4.1 "Spell-like abilities in the AI"; item 4 needed no code, since step 15 already put the SLA cast in `ActorActionSet` (`CastSpell` `.For` and `CastActionExecutor.CanStart`), and the new suite pins it. No renames. Filed: SPL-364 (`SpellLikeAbility.SelfOnly` read only by the AI's aim), fixed by the step's review (2026-12-03: the cast core's Legality stage refuses another target, `SpellLikeAbilityRules.TargetRefusal`; the PC aim casts it on its user; the AI scores it on itself; `rules/sla-self-only-scripted`, `rules/sla-self-only-ui`, `rules/sla-fixture-self-only-ai`), and AI-106 (`HealerAIProfile.CastableCures` and `AiConsumableChooser.HasCastableSelfHeal` do not see a spell-like cure). Tests: `Tests.AI.AiSpellLikeCandidatesTests`, `rules/sla-fixture-casts-ai`, `rules/sla-fixture-potion-weighs-sla` and the review's three self-only scenarios (`Catalog/CastPipelineScenarios.SpellLikeAi.cs`); results in TESTING 3.2 (the review's fixes verified 2026-12-03 by a continuation run: the budget, `rules/cast-*`, `rules/held-*`, smoke and the three soaks hash-equal, both static passes OK). Second review (2026-12-03): a spell-like candidate's dice, Magic Missile's count and Barkskin's bonus valued at the ability's caster level (`SpellValue.DiceCasterLevel`; items keep theirs, AI-107 filed); the hold of a self-only ability's touch charge refused by the core (`CheckHoldChargeLegality`); the gaze stance's eyes-shut choice not taken by a creature with a usable combat SLA; `rules/sla-fixture-potion-weighs-sla` made discriminating (its "strong" goblin has 15 maximum hit points); the 4.1 row given its code and source columns (MM p.56, p.315; PHB p.180); AI-108 filed (summons and the PHB p.286 refusal, step 17's item 5). Verified the same day: the budget with `rules/cast-*`, `rules/held-*` and `rules/*gaze*`, only the changed potion scenario's 5 jobs moved; the three soaks hash-equal; both static passes OK (TESTING 3.2).

### 17. The creatures' SLAs (`b16-spell-like-creatures`)

IDs: CRE-015, CRE-017 (closed with step 10), the SLA parts of CRE-195 (quasit), CRE-176 (ogre mage) and CRE-205 (mind flayer); Q3 answered on 2026-12-02 (faerie fire, deeper darkness and suggestion exist since steps 8b and 8c, so the drow, the drider, the imp, the yuan-ti, the succubus and the mind flayer get them; step 8c's telepathy reading applies to the mind flayer and the succubus). Behaviour, *broad*.

1. `NPCDefinition.SpellLikeAbilities` gets data from the MM, in F6's order, for every in-scope creature. Each spell must exist; a missing one is left out by DR4.
   - The lantern archon, hound archon, barghest and greater barghest.
   - The drow, derro, doppelganger, svirfneblin and duergar.
   - The imp, quasit and dretch.
   - The green hag and annis, the mind flayer, the ogre mage and the yuan-ti.
   - The janni, succubus, erinyes, babau, djinni and efreeti.
   - The ten mephits and the unicorn.
   - The drider's SLAs (MM p.89-90).
2. The dragons' SLAs (CRE-015): `DragonData.SpellLikeAbilityIds` maps by age into uses and caster levels as the MM's age tables give them. Fix the stand-ins CRE-015 names, or leave them out by DR4, and delete the template-level lists.
3. Fix the text faults of F6 and keep `SpecialAbilities` text in step with the data.
4. File the missing spells (one SPL entry, next free; SPL-346 keeps its own).
5. Summons (AI-108, added by the step 16 review, 2026-12-03): an AI-run summon's routine (`GameManager.AI_SummonedCreature`) weighs its spell-like abilities (`TryExecuteSpellcastAction`, gated on `AiSpellLikeCandidates.HasUsableCombatAbility`), as a Ui summon uses them from the spell menu; and `SpellLikeAbilityRules.Refusal` refuses a summoned creature's summoning, conjuring, teleportation and planar travel abilities (PHB p.286), PC- or AI-run. Pin with `rules/summoned-sla-ai` and a Ui twin.

Tests:
- `SpellLikeDataTests`: every in-scope creature's list against the MM, with the left-out ones listed; the template unchanged after a spawn; the pool reset;
- `rules/lantern-archon-aids-ai`, `rules/barghest-sla-ai`, `rules/imp-invisible-ai`, `rules/dragon-sla-ai`.
- **Pins to turn** (step 1, TEST BUDGET rule item 5): `rules/specials-spawn-barghest` (CRE-017) pins that the spawn gives the barghest nothing to cast (`GameManager.HasCastableSpellForPersonality` false), no `cast` event by it in round 1 and no `SpecialTrace.SpellLike` mark; its plain expectation counts six "(Sp)" text lines (the MM gives seven, CRE-320). Turn it into an expectation of the barghest's list, and give `rules/specials-spawn-fire-mephits` and `-lantern-archons` their spell-like halves.

TEST BUDGET:
- scenarios at seeds 1-5: `rules/sla-*`, `rules/ai-*`, `rules/npc-*`, `rules/caster-*`, `rules/dragon-*`, `rules/breath-*`, `rules/npc-dimension-door`, `rules/*potion*`, `smoke/*`;
- static: `InnateCasterTests`, `NpcSpellLoadoutTests`, step 16's suite, the new suite;
- the three soaks, every moved seed classified. The baseline soak moves for the SLA creatures of levels 1-3 (lantern archons, imps, quasits, dretches, the drow and the brass wyrmling); the specials soak moves for groups 9-11.
- **Built (2026-12-03):** `Character/Creatures/SpellLike/MonsterSpellLikeData.cs`: the MM lists of the 36 in-scope entries (`For(id)`, a fresh copy each call; `Text(id)` prints the `SpecialAbilities` line from the data, the (Sp) abilities that are no spell named as having no effect in play; `MissingSpellIds`; the missing-spell id constants), and `ForDragon(type, age, sorcererCasterLevel)` (every colour's abilities of its age and the earlier ages, caster level the higher of the age category and the sorcerer caster level, MM p.69), set per age by `DragonData` (its `SpellLikeAbilityIds` and the template-level lists and stand-ins deleted, CRE-015) and copied by `NPCDatabase_Dragons` into the definition and its text. Every in-scope `NPCDatabase_*` entry sets `SpellLikeAbilities = MonsterSpellLikeData.For(id)` and prints `MonsterSpellLikeData.Text(id)`, the old hand-written lines removed (`MephitBase` takes the id; F6's text faults fixed: the quasit, annis, dretch (both entries), yuan-ti, barghest, lantern archon (Aura of Menace DC 12), fire mephit; the efreeti, ogre mage and succubus gained their Change Shape lines, the mind flayer its at-will psionics). The doppelganger has none (its detect thoughts is (Su)). `SpellLikeAbility.DcBonus` (the svirfneblin's +4, read by `SpellLikeAbilityRules.BuildSpell`), `SpellData.SpellLikeTelepathic` (set by `BuildSpell` from a creature tag starting "Telepathy", read by `LanguageDependentRules`). Item 5 (AI-108): `SpellLikeAbilityRules.Refusal` refuses a summoned creature's summoning, conjuring, teleportation and planar travel abilities (`RefusalSummonedTravel` "spell-like-summoned-travel", `SummonForbiddenSpellIds`, `IsSummonedTravelOrConjuring`; blink allowed), for PC and AI summons alike; `AIService.TrySummonSpellLikeTurn` (after the breath branch of `GameManager.AI_SummonedCreature`, gated on `HasUsableCombatAbility`, through `TryExecuteSpellcastAction` with the cast-first filter; `BreathTurnOutcome.CastSpellLike`). Pins turned: `rules/specials-spawn-barghest` (its list and text, the one barghest able to cast), `-fire-mephits` (scorching ray 1/hour at CL 3, heat metal 1/day at CL 6) and `-lantern-archons` (aid, detect evil and continual flame at will, CL 3); every specials-spawn job gained the facts `withSla`, `slaText` and `sla`. Missing spells filed as SPL-365 (twenty spells, plus the quasit's burst variant and the black dragon's darkness radius). A stale scenario fixed: `rules/caster-profile-melee-closes` takes away the ogre mage's new abilities (its rule is a casting profile with nothing to cast). Tests: `Tests.Magic.SpellLikeDataTests` (48 in edit mode, 52 in Play), `rules/lantern-archon-aids-ai`, `rules/barghest-sla-ai`, `rules/imp-invisible-ai`, `rules/dragon-sla-ai`, `rules/summoned-sla-ai`, `rules/summoned-sla-ui` (`Catalog/CastPipelineScenarios.SpellLikeCreatures.cs`); `AiRangeRulesTests`' ogre mage pin now expects spells (CRE-176). The Ui path of a spell-like cast is pinned by step 15's `rules/sla-gnome-ui` and this step's `rules/summoned-sla-ui`. Readings: RULES_COVERAGE 4.1 "The creatures' spell-like abilities" (twelve delegated RAW readings). Results: TESTING 3.2. CRE-015, CRE-017, CRE-320 and AI-108 deleted; CRE-087, CRE-089, CRE-090, CRE-124, CRE-154, CRE-205, CRE-214, CRE-216 and CRE-227 narrowed.
- **Review (2026-12-03):** the summon rule's set adds blink (a shift to the Ethereal Plane, PHB p.206, as ethereal jaunt) and insect plague (a Conjuration (Summoning), PHB p.244), RULES_COVERAGE 4.1 reading (7); a summon's slot and item casts are not gated yet (SPL-366). Change size (the janni, the efreeti, the earth mephit) is a spell variant left out under `MonsterSpellLikeData.ChangeSize`, as the quasit's burst, not a non-spell (readings (3) and (11)); a use that only scales an area (the black dragon's darkness, the brass dragon's endure elements) stays the plain spell (reading (6)). The hand-written (Sp) lines that repeated the data's line are gone (the genies, the yuan-ti, the mephits' summon line, the earth mephit's change size), CRE-099 is closed, CRE-017 is kept for mephit fast healing, and SPL-125 notes the efreeti's one ray. `SpellLikeDataTests` adds the built-spell checks (the svirfneblin's +4 DC, a telepathic suggestion through deafness) and the one-name check. Re-verified with the summon and elevation scenarios the budget had missed (TESTING 3.2).

### 18. Sight and fear auras (`b16-sight-and-fear-auras`)

IDs: CRE-079. Behaviour, *broad* (second to cut).

**Prerequisite (F27, found at step 1):** the mummy and the allip spawned dead (CRE-044). Met by step 1b (2026-12-02): both live and fight, so all five bearers can be run on a live creature. Note for this step: the AI cannot target an incorporeal creature (CMB-078), so an allip fight against the AI-run party is a Stalemate at the cap (baseline soak seeds 24 and 36 since step 1b).

1. Rebuild each creature as CRE-079 states it (R11), on step 12's effect ids and looking test:
   - **The mummy's despair** is a sight-triggered aura (DR9): paralyzed with fear for 1d4 rounds, with immunity whether or not the creature saves.
   - **The shadow mastiff's bay** affects all creatures but evil outsiders: panicked for 2d4 rounds, immune after any save.
   - **The allip's babble**: hypnotism for 2d4 rounds on all sane creatures.
   - **The krenshar's scare and the cloaker's moan** become standard-action catalog entries. The PC panel and the AI use them; the moan has its effect choice.
2. Every trigger joins `ActorActionSet`.

Tests:
- `AuraTriggerTests`;
- `rules/mummy-despair-sight` (Ui and AI);
- `rules/krenshar-scare-standard-action-ai`;
- `rules/shadow-mastiff-bay`.
- **Pin to turn** (step 1, TEST BUDGET rule item 5): `rules/specials-spawn-mummy` (CRE-079) pins the despair's data as the spawn configures it (`Despair|Will|16|30|Frightened|4`: a Will DC 16 aura of 30 ft. that frightens for 4 rounds) and no `SpecialTrace.AuraSave` mark. The mummy spawned dead until step 1b (CRE-044, finding F27); it now lives and acts, so both halves can fail: turn it when the despair becomes paralysis for 1d4 rounds on sight.

TEST BUDGET:
- scenarios at seeds 1-5: `rules/aura-*`, `rules/frightened-*`, `rules/panicked-*`, `rules/*fear*`, `rules/*frighten*`, `rules/*fascinat*`, `rules/slot-reuse-*`, `rules/total-defense-cornered-*`, `rules/gaze-*`, `smoke/*`;
- static: `ActionCatalogTests`, `NpcSlotReuseTests`, `GazeRulesTests`, the new suite;
- the three soaks, every moved seed classified.

- **Built (2026-12-03):** `AuraAbilityDefinition` (`Character/Creatures/NPCDatabase.cs`) gains `Trigger` (`AuraTrigger`: `BearerTurnStart`, the default, `Sight`, `StandardAction`), `Area` (`AuraArea`: `Spread`, `Cone`, `Single`), `Modes` with `ModeLabel` (`FullName` is the 24-hour ledger's key, "Moan (fear)"), `IsFear`, `ExemptEvilOutsiders`, `LivingOnly`, `NoSave`, `AffectsAllCreatures`, `DurationDiceCount` and `DurationBonus`, and a partial effect on a save (`HasPartialEffect`, `PartialEffect`, `PartialRounds`); `Clone` copies the modes. `Combat/Special/AuraTriggerRules.cs` (new): `SightAuraOf`, `ActionAuraOf`, `ModesOf`, `ModeOf`, `NeedsTarget`, `RangeSquares`, `SightSaveAtTurnStart` (from `GameManager.BeginCombatantTurn` after the gaze saves, for every viewer, PC or NPC, on `GazeRules.SightTest`), `AimRefusal`, `CreaturesInArea`, `Subjects` and `Use` (the save through `SpellSaveResolver.RollSave` with `AIService.AuraSaveContext`, the ledger, the partial effect, prone only on the ground, then `GameManager.ApplyAuraEffect`); marks `SpecialTrace.AuraSave` with "|sight|" or "|action|", and the turn-start aura's too. `ProcessTurnStartAura` skips any aura whose trigger is not `BearerTurnStart`. `AuraEffectRules` (`GazeRules.cs`): `ConditionFor` for the new effects, `RollDurationRounds` (NdS + bonus), `DescribeDuration`, the fear and evil-outsider immunities, `ScopeRefusal`. The `UnnervedByMoan` condition (-2 on attack and weapon damage rolls). The catalog entry `sonic-attack` (`ActionIds.SonicAttack`, Standard, no AoO, a creature target or none for a spread, New; `SonicAttackActionExecutor` in `MonsterAbilityExecutors.cs`, `ActionContext.Variant` the moan's effect), so every trigger a creature uses on its turn is in `ActorActionSet` (AI-080: the despair and the babble are no actions). The PC: Monster Abilities entries "Scare (Std)", "Bay (Std)" and one per moan effect (`GameManager.MonsterAbilityName`, `MonsterAbilityModeCount`; a spread runs at once, no target). The AI: `AIService.TrySonicAttackOptionTurn`, asked by `TryBreathOptionTurn` after the active gaze (`BreathTurnOutcome.UsedSonic`), with `AI/Valuation/SonicAttackValue.cs` (each subject's hit points times its chance to fail times `GazeValue.EffectWeight`, scaled by the effect's expected rounds against three, allies subtracting; `SonicAttackPlan`, `Best` over every effect and aim from where it stands) against its attacks this turn, a `SonicChoice` row; subjects read through `TargetNumbers.SonicAttackSubjects` (the omniscience lint). Data: the mummy's despair (`Sight`, no range, Paralyzed 1d4, immune either way), the allip's babble (every creature, Fascinated 2d4, immune after a save), the shadow mastiff's bay (`StandardAction`, a 300-ft. spread, Panicked 2d4, immune either way, evil outsiders exempt), the krenshar's scare (DC 13, one living creature of fewer than 6 HD within 130 ft., Frightened 3 rounds, shaken 1 round on a save) and the cloaker's moan (unnerve, fear, nausea, stupor). Harness: `Step.SonicAttack(target, variant)`; `SpecialsScenarios.SightSavedAtEachViewerTurn`. Readings: RULES_COVERAGE 4.1 "Sight and fear auras" (nine delegated RAW readings, 2026-12-03). CRE-079 deleted, CRE-161 narrowed (the scare's DC), CRE-330 filed (the unnerve moan's trance after 6 consecutive rounds, MM p.36, is not modelled). Tests: `Tests.Combat.AuraTriggerTests` (65 in Play), `rules/mummy-despair-sight-ui`, `-ai`, `rules/krenshar-scare-standard-action-ai`, `-ui`, `rules/shadow-mastiff-bay`, `rules/cloaker-moan-ui`, `-ai`, `rules/allip-babble` (`Catalog/AuraTriggerScenarios.cs`); `rules/specials-spawn-mummy` turned. Results: TESTING 3.2 (behaviour broad as planned: the budget's moved jobs are the turned mummy pin and `rules/slot-reuse-traits` at the babble reaching the allip's allies; the baseline soak's allip and krenshar seeds 24, 36 and 43 and the specials soak's group 5 moved, each at its creature's new trigger; the caster soak hash-equal; both static passes OK). Not committed by its run; steps 19-20 are not built.
- **Review (2026-12-08):** silence and deafness against every sonic aura and attack (`AuraEffectRules.SonicRefusal`; a silenced user is refused in `SonicAttackActionExecutor.CanStart` and in `ProcessTurnStartAura`), freedom of movement and the Travel domain against the despair's and the stupor's paralysis, the sonic spread counted round walls and stopped by a sealed barrier (`AuraTriggerRules.SpreadSquares`, `SpreadReaches`; only while a barrier stands), the charm and control link on an aimed sonic attack (`AimRefusal`; the spread and the active gaze added to CMB-211), no AI value in a foe already worse off (`SonicAttackValue.AlreadyAffected`), and the effect's name in the PC's target list. `AuraTriggerTests` 95; new `rules/cloaker-moan-then-attack-ai` and `rules/cloaker-silenced-ai`. Both static passes OK, the budget and the three soaks Pass with no hash moved (TESTING 3.2, 2026-12-08).

### 19. The out-of-scope creatures the outline named (`b16-out-of-scope-specials`)

IDs: AI-010 (the lich part), CRE-076 (the naga part); Q2 default. Behaviour, narrow (first to cut).

**Prerequisite (F27, found at step 1):** the lich spawned dead (CRE-044); met by step 1b (2026-12-02), the lich spawns alive (`NonabilityRulesTests`).

1. **The couatl** (MM p.37) and **the spirit naga** (MM p.193) become innate sorcerers through batch 15's `NpcSpellLoadouts.InnateSamples`. Their cleric-list spells take the CRE-313 workaround, and gaseous form is left out (DR4).
   - The couatl's at-will psionics are SLAs (step 15).
   - The naga's gaze charms (charm person, Will DC 19).
   - Both leave Brute, so `rules/caster-archetype-without-spells-fights-ai` moves to another spell-less Caster or uses `Tweak`, and `AIProfileFrameworkTests` changes.
2. **The lich's fear aura** (R9, DR9) replaces its frightful presence. AI-010 narrows to its flee thresholds.
3. File the stat faults the mappers saw: the couatl's ability scores, natural armor, constrict and poison; the spirit naga's Dexterity, natural armor and poison.

Tests: `rules/couatl-casts-ai`, `rules/spirit-naga-gaze-charms`, `rules/lich-fear-aura-hd-cap`.

TEST BUDGET:
- scenarios at seeds 1-5: `rules/caster-*`, `rules/frightful-presence-*`, `rules/aura-*`, `rules/gaze-*`, `rules/sla-*`, the new scenarios;
- static: `AIProfileFrameworkTests`, `InnateCasterTests`, `NpcSpellLoadoutTests`, `GazeRulesTests`;
- no soak: none of the three spawns in a soak. The final regression runs them.

- **Built (2026-12-08):** `NpcSpellLoadouts.SpiritNagaId` and `CouatlId` (caster levels 7 and 9) with their `InnateMissing` rows and the builder's "MM level" swap; the couatl's `MonsterSpellLikeData` entry; `AuraEffectType.CharmPerson` (`AuraEffectRules`, `GameManager.ApplyAuraEffect` through `ApplyCharmPersonCondition`, shared with the spell; the +5 in `AIService.AuraSaveContext` and `GazeValue`); `AuraEffectRules.AlreadyHeldBy` (no new save while held); the lich's `AuraAbility` (`AuraTrigger.Sight`, `HdCap` 5, caster level 11) in place of its `FrightfulPresence`. Readings: RULES_COVERAGE 4.1. Scenarios: `Catalog/OutOfScopeSpecialsScenarios.cs`. Review (2026-12-09): a charm from the creature's own side (the naga's gaze on an ally) no longer takes its AI turn (`CharmedBehaviorController.TryBuildDecision`); the AI's charm-gaze value asks the rule's test (`TargetNumbers.HeldByAura`); `rules/spirit-naga-gaze-charms` pins AI-042 as an XFail; `rules/frightful-presence-hd-limit` uses the dragon's RAW split (panicked at 4 HD or less, 4d6 rounds); CRE-331 names the couatl's change shape and ethereal jaunt.
- **Left:** the couatl's 4th level is one spell short (CRE-313); the three stat blocks (CRE-331, CRE-332, CRE-333).

### 20. Final full regression (`regression-final`)

Kind: regression. Run the same set as step 9 on a clean tree. Then:
- **Specials.** Record the special columns against the midpoint and step 1's specials baseline, and the caster columns against the midpoint.
- **Legal set.** Record the AI-080 counts against the midpoint; no new disagreement kind.
- **Hashes.** Every soak seed that moved has a classified first divergence.
- **Grouping with fliers.** Also run `QueueFresh("rules/flier-*,rules/reach-flier-*,rules/elevation-*", "1-5", "group=pair")`: grouping on and off stay equal over fights that hold a flier, which step 9's `smoke/*` check cannot show (no smoke fight holds one).
- **Issues.** Close or narrow the ledger's issues where the run proves them.
- **CLAUDE.md "Current state":** batch 16 done; next is batch 17 (fair sight).

Batch 16 closes when there are 0 Fail, the static verdicts are OK, and every moved soak seed is classified. If it does not close, a follow-up fixes what the run filed and reruns the same set, as batch 15's did.

**Run 2026-12-09** on 5aa38425 (TESTING 3.2 and 3.5; not committed at writing). Both static passes OK (edit 13 suites, Play 206, 0 regressions); `rules/*` 4225 results: 4208 Pass, 5 Known (SPL-155), 5 XFail (AI-042), batch 15's 6 Inconclusive and **1 Fail**, `ranged-behaviour-melee-only-approaches-ai` seed 3 (TST-056: the AI-run gauth uses its active stunning gaze, step 13, instead of biting by round 2; the gauth still takes the melee routine, but that routine now prefers the gaze, so the scenario's expectation of a bite by round 2 is stale); smoke 15 Pass; the `group=pair` run over `rules/flier-*`, `rules/reach-flier-*` and `rules/elevation-*` 180 Pass with no grouping difference, every repetition hash-equal to the plain run. The 35 moved rules jobs are each placed by `ScenarioTraceDiff.FirstDivergence` at step 13, 14, 17 (through step 16's range test) or 18 (TESTING 3.2). Soaks: baseline 50 Pass (47 / 1 / 2), caster 49 Pass (32 / 17), specials 48 Pass (27 / 21 / 0), every hash equal to step 18's review soaks; against the midpoint 3, 12 and 43 seeds moved, each classified at the step that built its creature's ability (steps 10-14, 17, 18). Special columns of the specials soak: `npcBreaths` 67, `npcBreathEffects` 30, `gazeSaves` 56, `gazeAverts` 53, `stenchSaves` 24, `auraSaves` 16, `npcSpellLikes` 24, `flightMoves` 49, `elevationChanges` 47, `falls` 1, `flybyAttacks` 0 (step 1: all 0; the midpoint: only the flight columns, 83 and 33). Stalemates 2, 0 and 0 (the midpoint 2, 0, 3). AI-080: the midpoint's 11 kinds, `aiRun` 0. Decision time: the baseline soak's p95 13.43 ms, max 76.3 ms, no jump. The ledger's closures and narrowings were all made by their steps; the run proves nothing further, and corrects CRE-074's text (an AI-run ankheg can spit since step 11). **Batch 16 does not close on this run;** the follow-up fixes TST-056 (test only) and reruns this set.

**Follow-up 2026-12-09** on 17e9d14f (TESTING 3.2): the scenario's gauth has its stunning gaze taken away in its `Tweak` (`ConfigureAuraAbility(null)`), so it pins AI-003 again; `rules/*` seeds 1-5 (run 20261209-090934) 4225 results: 4209 Pass, 5 Known (SPL-155), 5 XFail (AI-042), the same 6 Inconclusive, **0 Fail**; against step 20's run only the scenario's five jobs moved (index 14: the gauth moves where it gazed), each hash-equal to the midpoint run 20261202-191901; AI-080 unchanged. Game code is unchanged since 5aa38425, so the static passes, smoke, the `group=pair` flier run and the soaks above stand. **Batch 16 is closed by this follow-up.**

## Behaviour changes

| Step | Who changes | baseline soak | caster soak | specials soak |
|---|---|---|---|---|
| 1 | nobody | equal | equal | baseline |
| 1b | the fifteen undead and constructs stored with CON 0 (they now live and fight) | moves (ghoul, ghast, shadow, wraith, allip, mummy and vampire spawn rows) | moves where a row has one | groups 4 and 5 move (re-recorded as their baseline) |
| 2 | fliers over ground effects; speed budgets | moves (stirges, bats, archons) | small moves | moves |
| 3 | nobody (the token display only) | equal | equal | equal |
| 4 | nobody in play (placed heights only) | equal | equal | equal |
| 5 | nobody in play (placed heights only) | equal | equal | equal |
| 6 | Fly users; falling creatures | equal expected | moves if a loadout takes Fly | equal expected |
| 7 | fliers' landing and stalls; PC-controlled heights | moves (stirges, bats, archons) | small moves | moves (manticore, archons) |
| 8 | every AI flier and its foes | moves | moves (dragon) | moves (groups 8, 11, 12) |
| 8b | casters with Darkness or Daylight (the AI now values them), Daylight against Darkness, outlined creatures | equal expected | moves where a loadout has Darkness or Daylight | equal expected |
| 8c | Command, Enthrall and Mass Suggestion against creatures of Intelligence 2 or less, deafened or silenced; casters with Suggestion | small moves | moves (bards, sorcerers, wizards) | equal expected |
| 10 | PC-controlled breathers only | equal | equal | equal expected |
| 11 | every AI breather | moves (brass wyrmling, hell hound, summoned mephits) | moves (copper dragon) | moves (groups 6-9) |
| 12 | lookers at gazers | equal expected | equal | moves (groups 1-3) |
| 13 | gaze stances, active gaze | equal expected | equal | moves (groups 1-3) |
| 14 | stench in range; blood drain | moves (ghasts) | moves (troglodytes) | moves (group 4) |
| 15 | gnome PCs, the fixture | equal expected | equal | equal |
| 16 | the fixture | equal | equal | equal |
| 17 | every SLA creature, dragons | moves | moves (dragon, drider) | moves (groups 9-11) |
| 18 | the CRE-079 creatures | moves (krenshar) | equal | moves (group 5) |
| 19 | couatl, spirit naga, lich | equal | equal | equal |

Since step 1b (2026-12-02, CRE-044 fixed) the undead of the baseline soak and groups 4 and 5 of the specials soak (ghasts, mummy) live and fight, so step 14's ghast rows and step 18's group 5 move with those steps; the specials soak recorded at step 1b is their baseline.

### Issue ledger

- **Closed by the plan's re-scope:** AI-032 (closed by batch 12 step 6; no entry).
- **Closed:**
  - CRE: CRE-077, CRE-282, CRE-017, CRE-015, CRE-031 (or narrowed to blood drain), CRE-076, CRE-079 (if built).
  - AI: AI-008, AI-033.
  - SPL: SPL-114, SPL-252 (if step 2 settles it).
  - GRID: GRID-027.
  - TST: TST-051 (closed at step 1: `npcMaxTurns` is a `soak-rows.tsv` column, so a merged soak report measures `npc.dc3`).
- **Narrowed:**
  - CRE-074 and the stat-block entries whose gaze or SLA parts are fixed: CRE-112, CRE-147, CRE-174, CRE-176, CRE-195, CRE-205, CRE-211, CRE-220, CRE-240.
  - SPL-319 and AI-037 (its text); AI-010 (if step 19 is built).
  - CMB-111, to climbing (its flying part is fixed in step 2).
- **Filed:** F9's gas faults and F6's text faults (step 1: CRE-318, CRE-319, CRE-320); step 6: SPL-359 (Levitate's move has no PC button or AI choice), SPL-360 (the caster should direct another creature's Levitate; the levitating attacker's penalty), GRID-033 (a fall into an occupied square); the missing SLA spells (steps 15 and 17); any stat faults step 19 finds; the turn limits and Flyby Attack if their halves are cut; Levitate's vertical move if it has no handler (step 6); step 16: AI-106 (the AI's healing tests miss spell-like cures; SPL-364 was fixed by the step's review). Each takes the next free ID at filing.
- **As filed (step 20, 2026-12-09):** the issue files differ from the ledger above in four places. CRE-017 is narrowed, not closed (mephit fast healing is still stored as regeneration; the `FastHealing` field is deferred). CRE-112 and CRE-220 (step 12, their gaze parts) and CRE-240 (step 2, flight) are closed, not narrowed. CRE-031 is closed outright (step 14 built the blood drain too). Every other ID ends as listed; TESTING 3.2's step 20 record gives the full outcome.

## Risks

- **Flight changes speeds for every flier at once (step 2).** Mitigations:
  - one speed accessor (DC6);
  - MM-checked data per flier;
  - the three soaks with every moved seed classified.
- **Three-dimensional geometry touches every distance (steps 3-5).** Mitigations:
  - the vertical term is 0 for creatures on the ground, so steps 3-5 must be hash-equal on every scenario and soak (PURE);
  - the hand-rolled sites move onto the primitives, and `DistanceLintTests` fails on new hand-rolled distance math.
- **Shared squares (step 7).** The grid and the UI assume one creature per square. Mitigations: the existing `rules/shared-square*` scenarios, new stacked-square scenarios for Ui and AI actors, and DC8's click order.
- **Height candidates can slow AI turns (step 8).** Mitigations: at most four heights per cell (DC10), the timer, and the specials soak's `aiTiming` against the batch 14 step 1 baseline.
- **Fliers out of reach can stall fights.** A ranged flier facing a melee-only party may never come down. Mitigations: each soak's Stalemate count, compared at steps 7, 8 and the midpoint; Q4's ceiling.
- **Breath for every routine can slow AI turns.** The per-cell path search is costly. Mitigations: the cheap gates before any search, and the specials soak's `aiTiming` against the batch 14 step 1 baseline.
- **The batch 15 dragon fixes (AI-102) can regress.** Mitigations:
  - `ChooseBreathOption` keeps `ChooseDragonOption`'s logic and trace row;
  - steps 10 and 11 run every `rules/*breath*`, `rules/dragon-*` and `rules/*charge*` scenario at seeds 1-5;
  - `rules/npc-dimension-door` and `rules/*potion*` run wherever the spell value changes (AI-101).
- **Gaze saves at every turn start touch every creature's turn.** Mitigations: the save runs only when a gazer is in range; PC saves stay automatic, with no prompt (DC4).
- **Basilisk and medusa fights can end in a round.** Petrified has no immunity path (CRE-274), and the specials soak may end early. Mitigation: DC1's fallback.
- **New AI actions may fall outside the legal set (AI-080).** Mitigation: each joins `ActorActionSet` in its step; the midpoint blocks.
- **Templates and pooled slots.** The new fields can leak through templates (CRE-023) and reused slots (CRE-046). Mitigations: `Clone` and `CopyDefinitionFields` tests, and the `rules/slot-reuse-*` scenarios in every step that adds state.
- **Renames break reflection tests (TST-006).** Mitigation: grep `Assets/Scripts/Tests` first.
- **Concurrent issue edits.** Another workflow may file issues. Mitigation: file at the next free ID.
- **The weekly usage cap.** Mitigation: the cut line, with the midpoint protected.

### Not verified

- **Mapper extractions to re-read at their steps:**
  - the mephit breath recharges and penalties (step 10);
  - DMG Table 2-1's columns (step 7; the extraction is garbled);
  - the trip pages and the conditions' flying clauses (step 6);
  - whether a fallen creature lands prone (step 6; DMG p.303 is silent);
  - the wall spells' and the fogs' heights (step 5);
  - the in-scope Flyby Attack users (step 8; found by a text search);
  - the elevation mapper's call-site counts (grep counts, 2026-11-30);
  - the stench clauses (step 14);
  - the blood drain entries (step 14);
  - the red and blue slaadi's SLAs (step 17; the mapper could not read them).
- **The DMG rows of DC1's groups:** verified at step 1 (DC1 lists them).
- **Every count and rows figure** comes from `_work/creature_scope.json` (2026-10) and the mappers' greps. It was not re-run in Unity.
- **Hand play-testing in Play mode.** Nothing in this plan was run.

## Not in scope

- Climbing creatures and CMB-111's climbing part: the map has no walls to climb.
- Swimming, burrowing and mounted flight (`MountData.CanFly`; mounts are unreachable in play, CMB-031).
- Cover (PHB p.150-152), for fliers or anyone.
- Summon (Sp) abilities.
- The gauth's eye rays; the beholder's antimagic cone (CRE-012).
- Fast healing as its own field.
- The nightmare's smoke (filed at step 19 or 14).
- Building the spells that SLAs lack (Q3), except faerie fire, deeper darkness and suggestion (the owner's answer, steps 8b and 8c); the bard's and the Animal domain's SLAs (SPL-319's rest).
- Imbue with Spell Ability on the SLA source (SPL-203).
- Antimagic fields.
- Levels 9-20 content beyond step 19's data.
- Batch 17 (fair sight) and batch 18 (stances: run, withdraw, AI-010's flee thresholds, AI-044, AI-047).
