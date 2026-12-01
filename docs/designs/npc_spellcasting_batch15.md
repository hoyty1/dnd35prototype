# Batch 15: NPC spellcasting depth

> Status (2026-11-30): step 1 built (commit 1221abb3) and verified in Play mode (TESTING 3.2); step 2 built (commit 10f512d5) and verified through the harness (TESTING 3.2); step 3 built (commit 40716bc1) and verified through the harness (TESTING 3.2); step 4 built (commit 8f81418f) and verified through the harness (TESTING 3.2); step 5 built (commit a994be39) and verified through the harness (TESTING 3.2); step 6 built (commit f3e10906) and verified through the harness (TESTING 3.2); step 7 built (commit f3d88d33) and verified through the harness (TESTING 3.2); step 8 built (commit 2a6f1b8c) and verified through the harness (TESTING 3.2); step 9 built (commit 943d011e) and verified through the harness (TESTING 3.2); step 10 built (commit c695b367) and verified through the harness (TESTING 3.2); step 11, the midpoint regression, run on c695b367 (2026-11-30, TESTING 3.2: no Fail, no new AI-080 kind, no regression, so step 12 is not blocked; filed only TST-051, a harness report fault; not committed); step 12 built (commit afc4c495) and verified through the harness (TESTING 3.2: AI-022, AI-082 and AI-069 fixed, AI-011 narrowed, AI-096 and TST-052 filed); step 13 built (commit 8bb26097) and verified through the harness, its review fixes too (TESTING 3.2: CRE-007, AI-062, SPL-121 and SPL-128 fixed, AI-059 and ITM-442 narrowed, CRE-314 and CRE-315 filed; the review added `rules/healer-cure-not-at-undead-foe`; one suite and three scenarios, not the planned two and four: the Ui and AI swarm scenarios and the zombie one, the suite covering the stage, the AI tests and the potion); step 14 built (commit 6ced1863) and verified through the harness (TESTING 3.2: AI-029's sphere hook removed, AI-037 narrowed to Low, AI-097 filed; two delegated RAW readings in RULES_COVERAGE 4.1; the encounter reset now clears every sphere); step 15 built (commit 1783f378) and verified through the harness (TESTING 3.2: AI-009 narrowed to scrolls, wands and buff potions, ITM-090 narrowed, AI-098 filed; one delegated RAW reading in RULES_COVERAGE 4.1); step 16 built (commit ac78ec5e) and verified through the harness (TESTING 3.2: AI-009 narrowed to summon and wall items and buff potions, AI-099 filed; the wand-charge rule is RAW, DMG p.110 and p.214, recorded in RULES_COVERAGE 4.1 with R13's application); step 17 built (commit ec9fffe4) and verified through the harness (TESTING 3.2: SPL-137 and SPL-140 fixed; SPL-349 (DC5's team switching), SPL-350, SPL-351 and AI-100 filed; R15 recorded in RULES_COVERAGE 4.1 as explicit RAW, with two delegated readings: the mirrored wards' summoned-contact block and the set of spells that grant ongoing control); step 18 built (commit 92ba480f) and verified through the harness (TESTING 3.2: SPL-136 fixed, SPL-239 narrowed, SPL-353 and CRE-316 filed; R16 recorded in RULES_COVERAGE 4.1 as RAW with one delegated reading, the swarms acting on their own turns); step 19 built (commit 0a3ead09) and verified through the harness (TESTING 3.2: SPL-135 fixed, SPL-354 and TST-053 filed; R16's Alter Self recorded in RULES_COVERAGE 4.1 as RAW with delegated readings); step 20 run (2026-11-30, the final regression on 0a3ead09, TESTING 3.2): static edit and Play passes OK, smoke OK, both soaks 50 and 49 Pass with every moved seed classified, the AI-080 record unchanged, but `rules/*` FAIL with 10 Fail jobs, two regressions filed as AI-101 (step 15's potion trigger preempts Dimension Door) and AI-102 (step 14's breath value for a single-action dragon), so batch 15 is not closed until a follow-up does this: fix AI-101 and AI-102, then rerun the full regression: the static edit and Play passes, QueueFresh("rules/*,smoke/*","1-5",""), then the two soaks as separate batches (soak/dmg-random-encounters 1-50 and soak/dmg-casters 1-49, perSession=10; never soak/*), with every moved seed classified against this run's soaks; the follow-up fixed AI-101 (2026-11-30, commit 9b40697c; TESTING 3.2: the potion trigger weighs the best castable spell too) and AI-102 (2026-11-30, commit 6e0f9658; TESTING 3.2: the stand-still breath value and the single-action partial charge); **batch 15 is closed** by the follow-up regression of 2026-11-30 on 6e0f9658 (TESTING 3.2; batches 20261130-205817, -210858 and -211107): static edit and Play passes OK, `rules/*` 0 Fail (3479 Pass, 5 Known, 6 Inconclusive; `rules/npc-dimension-door` and `rules/breath-single-action-dragon-ai` pass on seeds 1-5), smoke 15 Pass, both soaks Pass (50 and 49), every moved hash at the AI-101 or AI-102 fix (the final's 10 Fail jobs; caster soak seed 22), the AI-080 record unchanged, the decision time within the batch 14 step 1 baseline; filed TST-054 and ITM-450 (Low, older faults the run showed). Next is batch 16 (MM specials as data, outlined under "Batch 16" in `docs/designs/action_catalog_batch13.md`; no plan written yet). Plan of 2026-11-16. The queue `_work/queue_b15_workflow.js` was launched and stopped after step 1 (the Unity MCP moved to another project's editor); the continuation `_work/queue_b15_cont1_workflow.js` (step 1's verification, then step 2 onward) ran through step 20 and the follow-up by 2026-11-30. It runs after batch 14 (weighted personalities) and the grouped AI turns. Read-only design pass on master (code unchanged since 5176586): seven mappers (code and books), two competing designs, a judge that checked the key claims in the code and the books, and two adversarial checks. Nothing here was compiled, run or verified in Play mode. Anchor on member names: batches 14 and the grouped turns move lines. Paths are under `Assets/Scripts/` unless they start with `docs/`.

Line numbers, written "l.N", are anchors from 78ff67e only; they drift. Abbreviations: SCC = `Spell/Components/SpellcastingComponent.cs`, DES = `Encounters/DungeonEncounterSpawner.cs`, ASS = `AI/AISpellcastingStrategist.cs`, AIS = `Services/AIService.cs`, NPS = `_Core/GameManager.NPCSetup.cs`. Books are cited by printed page and never quoted.

## Summary

Batch 15 makes the spellcasters of the levels 1-8 DMG encounters cast the way RAW says they do, through the same rules a PC uses. It takes the work that `docs/designs/action_catalog_batch13.md` ("Not in scope: Batch 15"), `docs/designs/personalities_batch14.md` ("Not in scope") and section 7 of `docs/designs/enemy_ai_knowledge_and_personalities.md` hand on.

Four results:

1. **Real casters.** Every DMG class-levelled caster (kobold sorcerer 5, lizardfolk druid 5, troglodyte cleric 5) and every in-scope MM caster (drider, dark naga, the dragons, the adept) spawns with RAW slots and a RAW list.
2. **One rule each.** There is one slot table, one bonus-spell rule, one per-class spell level and one preparation matcher, for PCs and NPCs alike.
3. **One value scale.** The AI weighs spells, potions, scrolls and wands in expected hit points, the same unit as batch 14's `AttackValue`. It also directs a Flaming Sphere and compares a dragon's spells with its breath and full attack.
4. **The rules gaps these casters hit are fixed:** swarms, undead targets, wards against control, Sleep, the summon spell flags and Insect Plague.

There are 20 steps: 18 build steps and two full regressions (steps 11 and 20).
- **Steps 1-10 build the foundation:** the caster soak, the profile range fix, the tables, the per-class spell levels, the spell data, the preparation matcher, multiclass casting, then the DMG, MM and adept lists.
- **Step 11** is the midpoint regression. It is never cut.
- **Steps 12-19 make the AI use what it has:** the spell scale, swarms and undead, the sphere and the dragon, potions, item casts, wards, Insect Plague and Alter Self.

**Why this shape.** This plan is the judged synthesis of design A (foundation-first) and design B (encounter-value-first). A's order is kept: the casters get correct tables and lists before the AI is retuned, so each soak move has one cause. B's single value scale is kept: spells, items and attacks are compared in one unit, which batch 22's evaluator reuses.

**Launch prerequisites.**
1. Batch 14 and the grouped AI turns are built and their final regressions recorded in `docs/TESTING.md` 3.2.
2. A clean master, Unity 6000.4.0f1 open on this project, `Library/Bee` present, and the Unity MCP attached here.
3. **Hash baseline:** the grouped-turns final regression's `rules/*`, `smoke/*` and soak runs. Step 1 names their run ids in its TESTING 3.2 row.
4. Weekly usage below 62% at the start of each step (the queue's gate).

**Anchors.** Every batch 14 and grouped-turn member named here was unbuilt when this plan was written: `AiBlend` with `PreferredRange`, `AoOCost`, `KeepAwayDistance` and `RiskToleranceFactor`; `ChooseAfterStandardAction`; `ChooseHealerApproach`; `AiLegal.CanMoveNow`; `AiDecisionTimer`; `AiDecisionTrace`; `PersonalityValidator`; `AI/Valuation/AttackValue`; the `goblin_adept` fixture; the Destruction smite; `CombatPacing`. Built since (2026-11-23): `AiDecisionTimer` and `AiDecisionTrace` (batch 14 step 1, `AI/Debug/`) and `AttackValue` (step 2, `AI/Valuation/AttackValue.cs`: `HitChance`, `AverageWeaponDamage`, `AverageMeleeDamage`, `AverageNaturalDamage`, `ExpectedRoundDamage`); `PersonalityValidator` and `AiBlend` with `AoOCost` and `RiskToleranceFactor` (step 3, `AI/Personality/`); `AiBlend.PreferredRange`, `KeepAwayDistance`, `PrefersCharge`, `OrderOutOfReach`, `IsRangedOrCastingRole` and the creature overloads of `AoOCost` and `RiskToleranceFactor`, with `PersonalityProfile.RangeAdjust` (step 6, `AI/Personality/AiBlend.cs`). Each step greps its anchors before it starts, adapts to the names as built, and records any rename in this doc.

### Findings (verified 2026-11-16 at 78ff67e)

- **F1. DMG casters cast nothing (ENC-021).** `DungeonEncounterSpawner.UpdateAIForClass` (DES l.227) gives class-levelled spawns a caster profile. `CreatureClassEngine.ApplyEncounterClassLevel` (called at DES l.171) fills no lists, so `DefinitionGivesSpells` is false and no `SpellcastingComponent` is added.
- **F2. The baseline soak cannot see F1.** `soak/dmg-random-encounters` uses dungeon levels 1-3 (`SoakScenarios.DungeonLevelForSeed`, l.58); the Quick Start party is 3rd level. The DMG caster rows are on levels 5, 6 and 8 (`dungeon_encounters.csv` rows 5/89-90, 6/89-90, 8/89-90). The drider, the young copper dragon and the dark naga are on levels 7, 7 and 8.
- **F3. The drider and the dark naga are Warriors with a Spellcaster archetype.** Their casting exists only as `SpecialAbilities` text (`NPCDatabase_D` l.627, l.321). They hang back at six squares (AI-038) and cast nothing.
- **F4. Slot tables stop short (SPL-041).**
  - The wizard stops at 4/3/2 from level 4 (`GetWizardSlotsForLevel`, SCC l.954).
  - The druid stops at 2/1 for 1st and 2nd level from level 3, with no 3rd-level slot (`GetDruidSlotsForLevel`, SCC l.1129).
  - Bonus spells are capped at +1 per level (`baseX > 0 && mod >= n ? 1 : 0`), against PHB Table 1-1 p.8.
  - The cleric tables are correct to 9th level (SCC l.1065-1127).
- **F5. Spontaneous casters can use the wrong key ability.** `InitSpontaneousCaster` (SCC l.530) uses `CharacterStats.GetPrimaryCastingModifier` (l.1038-1049). That returns WIS for any `IsCleric` character and the highest mental modifier for an unlisted class (CHR-117).
- **F6. Bard "0" entries get no bonus spell.** `SpontaneousCastingData` grants a bonus spell only where the base is above 0 (l.88). In PHB Table 3-4 p.27 a "0" means bonus spells only (CHR-181).
- **F7. Paladins get spells too early.** `PartialCasterData.SpellsPerDay` (l.37-60) runs ahead of the paladin table (PHB p.43). The ranger (PHB p.46) is re-checked at step 3 (both in CHR-129).
- **F8. No minimum key score.** Nothing enforces a key score of 10 + the spell level to prepare or cast that level (CHR-116).
- **F9. Prepared ids are matched to slots by index (SPL-015).** `ApplyPreparedSpellSlotIds` (SCC l.1295) works by index. An id at a domain-slot index that is not a domain spell is refused; the Quick Start cleric loses Shield of Faith and Flame Strike this way (`ClericClass` l.84-123). Explicit lists are used only for a single prepared class (`Init`, SCC l.470).
- **F10. A lower spell cannot fill a higher slot.** `IsValidSpellForSlot` (SCC l.1486) requires an exact level match. PHB p.178 allows a lower spell in a higher slot.
- **F11. Spell levels ignore the casting class (SPL-008, SPL-099, SPL-100, SPL-105).** About 250 reads use `SpellData.SpellLevel` instead of `GetSpellLevelFor(class)`. The code gives Flame Strike and Acid Fog spell level 2. The Quick Start wizard's book (`WizardClass` l.140) holds Acid Fog.
- **F12. The adept (CHR-024).**
  - The adept is in neither caster set (`CharacterStats` l.450-458).
  - `AdeptSpellList` lacks 7 of the DMG p.108 1st-level spells: cause fear, command, comprehend languages, detect chaos, detect evil, detect good and detect law (CHR-110).
  - `AdeptClass` (l.121) grants the familiar at 1st level; DMG p.108 gives it at 2nd (CHR-054).
- **F13. Dragons (CRE-016).** `DragonData.GetSpellsForCasterLevel` (l.1337) takes the first 6, 9, 13 or 16 entries of a flat list, and its comment table disagrees with PHB Table 3-17 p.54. The young copper dragon is caster level 1 (MM p.83-84: Copper Dragon Abilities by Age on p.83, the young copper sample's spells on p.84).
- **F14. The vampire (CRE-030).** The vampire is a Fighter with spell lists (`NPCDatabase_V` l.298, l.314). The MM p.250 sample is a 5th-level fighter with no spells.
- **F15. AI scoring.**
  - School priority is multiplied by 10 (AI-022), and buffs get a doubled setup bonus (AI-011).
  - `AISpellcastingStrategist.GetResourceManagementScore` (ASS l.789-824) counts distinct castable spells, not slots, and reads `SpellLevel` and `Stats.Level`. A caster with two copies of its only 2nd-level spell gets the last-slot penalty on its first cast (AI-082).
  - Spells with no combat effect are still cast (AI-069).
- **F16. Missing AI uses and rules gaps.**
  - The AI never moves a Flaming Sphere: `GameManager.TryControlFlamingSphereForAI` has no caller and is a kept hook in AI-029.
  - The AI never chooses consumables (AI-009). Item casts aim at one creature only (`RunItemCastForAI`), and `SpellCastRequest.ForAIArea` has no `CastSource`.
  - Swarms are targeted by single-target spells (AI-059), and swarm damage is a flat 6 (CRE-007).
  - Undead allies and enemies are ignored by cure and inflict choices (AI-062).
  - Dragons compare no spell with breath or full attack (AI-037).

## Rules decisions (explicit RAW; checked in the PHB, DMG and MM on 2026-11-16)

Pages are printed pages. Rules are stated in our own words. Each reading is recorded in `docs/systems/RULES_COVERAGE.md` 4.1 by the step that applies it.

- **R1. Spells per day and spells known** come from the class tables:
  - wizard PHB Table 3-18 p.55;
  - cleric Table 3-6 p.31;
  - druid Table 3-8 p.35;
  - sorcerer Tables 3-16 p.52 (per day) and 3-17 p.54 (known);
  - bard p.27-28;
  - paladin p.43 and ranger p.46;
  - adept DMG Table 4-2 p.107.

  A dash entry means the class cannot cast that level. A "0" means bonus spells only.
- **R2. Bonus spells** follow PHB Table 1-1 p.8 for the class's key ability, at every level the class can cast. A caster needs a key score of at least 10 + the spell level to prepare or cast a spell of that level (PHB p.8 and each caster class entry).
- **R3. Key ability by class:**
  - wizard: INT;
  - cleric, druid, paladin, ranger and adept: WIS (adept DMG p.108);
  - sorcerer and bard: CHA.

  In a multiclass character, each class uses its own table, key ability, list and caster level (PHB p.59).
- **R4. Higher slots.** A prepared caster may put a lower-level spell in a higher slot (PHB p.178). Metamagic slots use the same rule.
- **R5. Spell levels** are the spell's level on the casting class's list, read through `GetSpellLevelFor(class)`. This applies to slots, preparation, permission to cast and the AI's slot accounting.
- **R6. Clerics (PHB p.32).**
  - One domain slot per spell level from 1st, holding a spell of either domain.
  - A cleric may take an alignment domain only if its alignment matches that domain, and may not cast a spell whose alignment descriptor opposes its own alignment or its deity's.
  - Good clerics convert prepared non-domain spells into cure spells; evil clerics into inflict spells; neutral clerics choose one at creation.
  - Domain slots never convert.
- **R7. Druids** may convert any prepared spell into a Summon Nature's Ally of the same level or lower (PHB p.35); an orison never converts, since no 0-level one exists. Step 7 builds the same level; the lower one is SPL-340.
- **R8. The adept** is a WIS prepared divine caster with the DMG p.108 list and the DMG p.107 table. It gains a familiar at 2nd level, not 1st (DMG p.108).
- **R9. MM casters.**
  - Dragons cast as sorcerers of their age's caster level (MM p.69), with the PHB Table 3-17 spells-known counts.
  - The drider casts as a 6th-level sorcerer (MM p.89-90; the MM's typical one).
  - The dark naga casts as a 7th-level sorcerer (MM p.191).
  - Troglodyte clerics take two of Chaos, Death, Destruction and Evil (MM p.247).
  - The sample vampire casts no spells (MM p.250).
- **R10. Swarms** are immune to spells that target a specific number of creatures. The exception is mind-affecting effects on a swarm that has an Intelligence score and a hive mind (the hellwasp swarm). Area spells and effects affect swarms and deal them half again as much damage (MM p.316).
- **R11. Cures and inflicts on undead.** A cure harms an undead creature and an inflict spell heals one. This applies to potions too (the cure spell entries, PHB p.215; inflict, PHB p.244).
- **R12. Flaming Sphere.** Directing the sphere is a move action of the caster (PHB p.232).
- **R13. Items.**
  - Drinking a potion is a standard action that provokes (DMG p.229). Administering one to an unconscious creature is a full-round action (DMG p.229); that it provokes too is the delegated RAW reading of 2026-10-29 (D7, RULES_COVERAGE 4.1 "Using items"), not explicit RAW.
  - A scroll needs the spell on the user's class list, and a caster level check if the scroll's caster level is higher than the user's (DMG p.238).
  - A wand needs the spell on the user's class list (spell trigger activation, DMG p.213; wands, DMG p.245).

  Batch 13's use-item executor already prices these actions.
- **R14. Sleep** affects 4 HD, lowest first; ties go by distance from the point of origin (PHB p.280).
- **R15. Protection from Evil** blocks possession and control effects that grant ongoing control. It suppresses such an effect without ending it. If the ward ends before the control effect does, the controller can command the creature again (PHB p.266, stated explicitly). The mirrored spells are re-read at step 17.
- **R16. Insect Plague** (PHB p.244-245) and **Alter Self** (PHB p.197; owner ruling of 2026-10-11, SPL-037) follow their entries as SPL-136 and SPL-135 state them.

### Delegated RAW readings

Each one is recorded in `docs/systems/RULES_COVERAGE.md` 4.1, dated, at the step that applies it, and labelled "delegated RAW reading" in code. They are reported so the owner can overrule them; they are not owner questions.

- **DR1. Which spells a DMG NPC caster has.** The books say the DM picks them. The DMG's own NPC samples are the strongest text. In order:
  - (a) the DMG Chapter 4 sample of the same class and level, used verbatim when the race matches;
  - (b) the same sample for another race, adjusted only where RAW forces a change (DR3, DR4); racial ability changes alter bonus spells and DCs, not the list;
  - (c) an MM monster's printed typical list (drider, dark naga, a dragon's sample stat block);
  - (d) otherwise the class preference order (DC1).

  Applied at steps 8-10.
- **DR2. Troglodyte cleric domains.** The MM gives the set of four and leaves the pick open. The game picks Evil + Destruction for every troglodyte cleric (DC6 gives the reasons). Step 8.
- **DR3. Barred alignment spells.** A sample spell that an evil or chaotic NPC cannot cast under PHB p.32 is replaced by its opposite-alignment counterpart of the same level (protection from evil becomes protection from good; magic circle the same way). With no counterpart, it is replaced by the next DC1 spell of that level. Step 8.
- **DR4. Missing spells.** A sample spell that `SpellDatabase` lacks is replaced by the next DC1 spell of the same level that the NPC does not already have. The swap is logged and listed in the loadout manifest, and the missing spell is filed. A spell flagged as a placeholder stays prepared, because the sample is verbatim; the AI skips it (step 12). Steps 8-10; Q4.
- **DR5. Domain slots and lower spells.** A domain slot may hold a lower-level spell of its domains: PHB p.178 is general, and PHB p.32 restricts only the list. Step 6.
- **DR6 (withdrawn 2026-11-16).** A suppressed control effect resuming when the ward ends is explicit RAW (R15, PHB p.266), not a delegated reading. Step 17 records it as an R-reading.

### Deferred

- **Ready and readied counterspells** (PHB p.160, p.170-171; CMB-029, SPL-047) are deferred (Q1). `AIService.TryAIReadyCounterspell` stays a kept hook.
- **Casting before combat** (buffs while the party approaches, DMG p.22) is not modelled before batch 17 adds awareness (fair sight). It is listed under Not in scope.

## Design choices (game direction the owner may overrule)

- **DC1. Class preference orders.** Data in `NpcSpellLoadouts`: per class and spell level, an ordered list of spell ids. They are built from the spells the DMG samples of that class choose at any level, then by combat value (damage and control, then defense, then healing). They feed DR1(d), the DR4 substitutions and `FillByPreference`, including the PC Auto-prepare button. A manifest test pins them.
- **DC2. `goblin_adept` and the adept order.** The fixture's prepared list is the adept preference order, filled to the slots its actual Wisdom gives through `BonusSpellRules`. The 1st-level order is cure light wounds, bless, sleep, burning hands, cause fear, command; at 2nd level, cure moderate wounds and scorching ray come first.
- **DC3. The caster soak party** is the AI-run Quick Start party (3rd level), the same as the baseline soak's. The soak measures the casters' behaviour (casts, slots used, refused picks, first-cast round, casts with no effect, item uses), not who wins. Fallback: if more than a third of the jobs end before the casters' second turn, step 1 adds a party-level option if `ActorSource.QuickStart` can take one; otherwise it records the limit.
- **DC4. The AI potion trigger.** A creature drinks a healing potion when all of these hold:
  - it is at or below 40% of its maximum HP;
  - it has no castable self-heal;
  - it is not incorporeal;
  - the potion's expected healing, net of its `AoOCost`, is worth more than the best attack's `AttackValue` this turn;
  - (added 2026-11-30 by the batch 15 follow-up, AI-101) and more than the best castable spell this turn, valued by its outcome terms on step 12's scale without the profile's preference terms (`AIService.BestSpellValueThisTurn`, `SpellScoreTerms.OutcomeValue`); an administer must then also beat that spell.

  It administers a potion only to an adjacent unconscious ally, and only when it has no castable cure. The threshold is fixed at 40% (Q6).
- **DC5. Dominated creatures keep their side.** Team switching is out of batch and filed at step 17. A dominated creature only refuses to act against its controller.
- **DC6. Troglodyte clerics take Evil + Destruction** (DR2). Chaos + Evil and Chaos + Destruction are also complete in `DomainDatabase`; Death is not. Batch 14's Destruction smite gives the most combat value at 5th level.
- **DC7. Alter Self's form** is the form the caster names on `CastChoices`. The AI picks the form whose natural attacks have the highest `AttackValue` against its current target.
- **DC8. The lizardfolk druid's crocodile** spawns as a plain `crocodile` beside the druid. At druid level 5 a crocodile companion counts as effective level 2 (PHB p.36), which gives no stat changes. Link and share spells are not built; step 8 files that gap. Step 8 also checks the companion page and how the row parses.
- **DC9. Quick Start list fixes** (step 4).
  - The cleric's Flame Strike entry becomes Aid. Flame Strike is a 5th-level cleric spell; Aid is PHB p.196.
  - The wizard's Acid Fog (Sor/Wiz 6) is replaced in the book by the first 2nd-level spell of the DMG wizard 5 sample that the book lacks.

## Architecture

### New types (static or plain C# 9 classes; Unity generates the metas)

- **`Spell/Components/Slots/SpellSlotTables.cs`**
  - Spells per day for wizard, cleric, druid, sorcerer, bard, paladin, ranger and adept, levels 1-20. -1 encodes a dash entry, and 0 encodes "bonus spells only".
  - Spells known for sorcerer and bard.
  - Members: `PerDay(className, classLevel, spellLevel)` and `Known(className, classLevel, spellLevel)`.
- **`Spell/Components/Slots/BonusSpellRules.cs`**
  - `BonusSpells(keyScore, spellLevel)` follows PHB Table 1-1.
  - `CanUseLevel(keyScore, spellLevel)` is true when the score is at least 10 + the spell level.
  - `SlotsFor(className, classLevel, spellLevel, keyScore)` combines the table, the bonus spells and the dash and "0" rules.
- **`Character/Classes/CasterClassRegistry.cs`**
  - `CasterClassInfo`: `ClassName`, `Kind` (Prepared, Spontaneous or Partial), `KeyAbility`, `HasDomains`, `HasSpecialistSlots`, `Conversion` (None, CureInflict or SummonNatureAlly) and `CasterLevelFor(classLevel)`.
  - `CharacterStats`' class sets, `GetSpellcastingKind` and a new `GetCastingModifierFor(className)` delegate to it.
  - A test ties it to `ClassRegistry` and `ICharacterClass.IsSpellcaster`.
- **`Spell/Components/Preparation/PreparedSpellEntry.cs`:** `SpellId`, `ClassName`, an optional `SlotLevel` (for a metamagic or higher-slot pick) and `Metamagic` (`MetamagicData`, may be null).
- **`Spell/Components/Preparation/PreparationPlan.cs`**
  - `Apply(SpellcastingComponent, IList<PreparedSpellEntry>, FillRule)`.
  - Placement is a maximum bipartite matching (augmenting paths; at most about 40 entries) between entries and slots. A slot accepts an entry when the spell is on the slot's list (regular, domain or specialist) at a level no higher than the slot (R4, DR5), and R2 and R6 allow it.
  - Ties break in this order: domain-only entries, regular-only entries, flexible entries, lower spells in higher slots. Within each group, entries keep their order.
  - `FillRule.LeaveOpen` (PC creation and level-up) leaves unplaced slots empty (PHB p.177-178 lets a caster leave slots open). `FillRule.FillByPreference` (NPCs and the PC Auto-prepare button) fills the rest from DC1.
  - It returns a `PreparationReport` (placed, refused with a reason, filled).
- **`Encounters/Loadouts/NpcSpellLoadouts.cs`** (data):
  - the DMG sample lists for cleric 5, druid 5 and sorcerer 5, with their sample gear ids;
  - the MM lists for the drider, the dark naga and the printed dragon samples;
  - the DC1 orders;
  - the DR4 Missing list.
- **`Encounters/Loadouts/NpcSpellLoadoutBuilder.cs`**
  - `Apply(NPCDefinition spawnClone, string className, int classLevel, string raceId)` applies DR1 to DR4 and writes `KnownSpellIds` or `PreparedSpellEntries`, the domains and the conversion.
  - It is called from `DungeonEncounterSpawner.BuildSpawnDefinition` on the spawn clone only, never on a template.
- **`AI/Consumables/AiConsumableChooser.cs`** replaces `AIConsumableManager`. It returns one candidate (item, inventory index, variant, target, value) or none.
- **`Combat/Actions/Executors/DirectSpellEffectExecutor.cs`** with **`ActionIds.DirectSpellEffect`:** directing a controllable spell effect (Flaming Sphere first) as its RAW action. One core is used by the PC button and the AI.
- **`Spell/Special/AlterSelfRules.cs`:** the form's natural attacks, speeds and size from the chosen form (step 19).
- **Tests:**
  - static: `SpellSlotTableTests`, `BonusSpellRulesTests`, `CasterClassRegistryTests`, `PreparationPlanTests`, `NpcSpellLoadoutTests`, `AiSpellScaleTests`, `AiConsumableChooserTests`, `DirectSpellEffectTests`;
  - scenarios under `rules/` (per step) and `soak/dmg-casters`.

### Changed members

- **`SpellcastingComponent`:** `Get*SlotsForLevel`, `AppendSpellSlotsForClass`, `InitSpontaneousCaster`, `IsValidSpellForSlot`, `ApplyPreparedSpellSlotIds` (replaced by `PreparationPlan`), `CanCastSpell`, `CanCast` and `CollectCastablePreparedSpells` (slot counts).
- **Slot data:** `SpontaneousCastingData` and `PartialCasterData` become views over `SpellSlotTables`.
- **Spawn:** `GameManager.NPCSetup` (`DefinitionGivesSpells`, the innate casting path `InnateSpellcastingClass` and `InnateCasterLevel`, `ClericDomainMatchesAlignment`).
- **AI scoring:** `AISpellcastingStrategist` (`GetResourceManagementScore`, the score scale, `HasNoModelledCombatEffect`) and `SpellcasterAIProfile.ScoreSpell`.
- **`AIService.ExecuteNPCTurn`:** a new `TryNPCUseConsumableTurnForAI` after the summon branch.
- **The cast core:** a new `GameManager.CastStageSwarmImmunity` after `CastStageGlobe` (`GameManager.CastCore.cs`).
- **`ActionCatalog`** entries. Batch 13's `ActorActionSet` legal set gains every new AI action, so AI-080 gets no new disagreement kinds.
- **New `NPCDefinition` fields** (`PreparedSpellEntries`, `SpellLoadoutId`) go into `NPCDefinition.Clone` and every template's `CopyDefinitionFields` (CRE-023).
- **New per-creature state** (chooser memory, effect control links) is cleared in `ResetForNewCreature` and `GameManager.ResetCharacterSlotForSpawn` (CRE-046).

### Parity rule

Slots, bonus spells, minimum scores, spell levels, preparation, conversion, swarm immunity, undead cures and the direction of a spell effect are each one function, called by the PC UI and by the AI. The only actor-specific inputs are the UI's picks and the NPC loadout or AI choice. Every behaviour step has at least one `Ui`-actor scenario next to its `AI`-actor scenario, unless the step says no PC rule changes.

### Composition with batch 14 and the grouped turns

- **`AiBlend.PreferredRange`.** Step 2 changes only the legacy profile input the blend reads: a casting profile on a melee routine reports its reach. The blend's personality term is unchanged.
- **`ChooseAfterStandardAction`.** Step 14 adds a `DirectEffect` outcome, which uses the move action. `AiLegal.CanMoveNow` is then false for that turn.
- **`ChooseHealerApproach`.** Adepts (step 10) and evil clerics healing undead allies (step 13) use it unchanged.
- **`AttackValue` and `AoOCost`.** The potion trigger (DC4), item casts (step 16) and the dragon comparison (step 14) use them, so the AI has one value scale. Step 12 maps spell scores onto the same expected-HP units.
- **`AiDecisionTrace`.** Every new term (school priority, resource, item, direct effect) records its value and reason, so `ScenarioTraceDiff.FirstDivergence` can classify the seeds that move.
- **`AiDecisionTimer`.** Item candidates are capped at 4 per turn. As built, step 16 reports the budget on `soak/dmg-casters` (`aiTiming` p50/p95/max per fight) and `AiItemCastTests` logs the candidates' build time against `AiDecisionTimer.WarnMs`, a warning only (the owner's decision: never a Fail).
- **`goblin_adept`.** Step 10 gives it lists. Batch 14's `rules/ai-healer-no-spell-no-approach` is rewritten so the adept's slots are spent through `Tweak`; the assertion is kept. Three step-6 scenarios also assume the adept has no castable spell: `rules/ai-adept-keeps-distance` (it shoots its sling in round 1), `rules/ai-cowardly-caster-defends-before-approach` (it reaches `AiOutOfReach.Run` only because `HasRangedMeans` finds no castable spell beyond touch) and `rules/ai-adept-never-charges` (it runs the kiter routine); each carries a precondition check that the adept casts no spell, so step 10 sees which one its lists break and spends the slots there the same way.
- **The Destruction smite** is available to the troglodyte clerics (DC6).
- **`PersonalityValidator`.** No new personality field.
- **Grouped turns (`CombatPacing`).** No change to pacing. Each new decision happens inside one creature's own turn: the sphere move, a drink, an administer (full-round). A grouped turn still runs each member's decision in order.

## Owner questions (the plan applies the default unless the owner answers before the named step)

Numbered within batch 15.

- **Q1. Ready actions and readied counterspells (CMB-029, SPL-047); before step 20.** Default: not in batch 15; propose them for a later batch (18 suggested). `AIService.TryAIReadyCounterspell` stays a kept hook.
- **Q2. CRE-016 (dragon spells by PHB Table 3-17) in step 9; before step 9.** This reverses batch 12's Q3 deferral of 2026-10-23. Default: yes, confirmed at plan approval.
- **Q3. Delete the vampire's spell lists (CRE-030); before step 9.** The MM sample is a fighter without spells, and the lists may have been deliberate. Default: delete.
- **Q4. Flame Blade and any other DMG-sample spell the game lacks; before step 8.** Default: substitute by DR4 and file the missing spells; building them is later work.
- **Q5. Alter Self in batch 15; before step 19.** Default: keep it as the last, droppable step.
- **Q6. The potion trigger and administering (DC4); before step 15.** Default: on as specified, fixed at 40%. The owner may ask for the threshold to follow batch 14's `RiskToleranceFactor` instead.
- **Q7. Do uncontrolled stationary summons (Insect Plague's swarms) count for a side in the combat-end check (SPL-353, Med); raised by the step 18 review, 2026-11-30.** Today they do, like every summon, so a fallen party whose caster's swarms live waits up to 10 rounds per caster level for its defeat (the enemies cannot hurt the swarms). Default: unchanged (they count) until the owner answers.

## Steps

Every C# step runs `bash tools/compile_check.sh` and expects exit=0, errors=0 and the warning baseline; a jump is a regression.

Each step keeps the docs true in the same commit:
- **Issues.** Delete fixed entries in `docs/issues/<PREFIX>.md`; update the counts and Top issues in `docs/KNOWN_ISSUES.md`. File new issues at the next free ID: another workflow may have taken IDs since this plan.
- **System docs.** Update `docs/systems/AI.md`, `docs/systems/AI_ACTION_COVERAGE.md`, `docs/systems/RULES_COVERAGE.md` and the spell, creature and encounter system docs where an entry lands.
- **Rules.** Record each R-reading, DR-reading and design choice in RULES_COVERAGE 4.1, dated at the step that applies it.
- **Recipes.** Update "Add a spell" and "Add a monster" in `docs/DEVELOPMENT_RECIPES.md` when the loadout or slot path changes (steps 3, 6, 8).

House rules for every step:
- New `.cs` files get their Unity-generated `.meta`; never hand-write one.
- Grep `Assets/Scripts/Tests` before renaming or deleting a member (TST-006).
- Write "not verified in Play mode" in commit bodies for anything only read.
- Never mutate a database template: loadouts write to the spawn clone only.

### Step classes and how they are proven

- **PURE:** a refactor with no behaviour change. Proven when the static suites match and every hash is equal on `rules/*`, `smoke/*` and both soaks.
- **NEUTRAL:** adds tests, scenarios, data or docs with no game path change. Proven by `soak/dmg-random-encounters` seeds 1-50 hash-equal and unchanged static verdicts.
- **Behaviour narrow:** changes named creatures, classes or spells only. Proven by targeted tests, and by the baseline soak being hash-equal or every moved seed's `FirstDivergence` landing on the named change.
- **Behaviour broad:** changes the shared AI or the party. Proven by targeted tests, a new soak baseline, and every moved seed of both soaks classified by `FirstDivergence` in the step's TESTING 3.2 row.

**TEST BUDGET rule for every step.** Run the new and touched scenarios and the touched subsystem's at seeds 1-3 in a fresh Play session (`QueueFresh`), plus the static suites covering the touched code. Unlike batch 14, each step also runs the soaks its own TEST BUDGET names, because the caster soak is the only place the DMG casters fight. Never run scenarios in a Play session that ran static suites.

### Step table

| # | Key | IDs | Class |
|---|---|---|---|
| 1 | `b15-caster-soak` | updates CRE-016, CRE-090 (the plan's filings were made with it on 2026-11-16) | NEUTRAL |
| 2 | `b15-caster-profile-range` | AI-038 | Behaviour broad |
| 3 | `b15-slot-tables` | SPL-041, CHR-116, CHR-117, CHR-129, CHR-181; CHR-159 (narrowed) | Behaviour narrow |
| 4 | `b15-class-spell-levels` | SPL-008 (narrowed), SPL-099, SPL-100, SPL-105 | Behaviour broad |
| 5 | `b15-spell-data` | SPL-021, SPL-266, SPL-267, SPL-178, SPL-196, SPL-035, SPL-044 (narrowed) | Behaviour broad |
| 6 | `b15-prepare-by-entry` | SPL-015, CHR-078 (narrowed) | Behaviour broad |
| 7 | `b15-multiclass-and-conversions` | SPL-011, SPL-159, SPL-108 | Behaviour narrow |
| 8 | `b15-dmg-caster-lists` | ENC-021, ENC-002 (narrowed); files the companion gap | Behaviour narrow |
| 9 | `b15-mm-innate-casters` | CRE-135 and CRE-090 (narrowed), CRE-016, CRE-030 | Behaviour narrow |
| 10 | `b15-adept` | CHR-024 (narrowed), CHR-110, CHR-054 (narrowed), TST-008 (reviewed) | Behaviour narrow |
| 11 | `regression-midpoint` | | Regression |
| 12 | `b15-ai-spell-scale` | AI-022, AI-082, AI-069 (narrowed or closed), AI-011 (narrowed) | Behaviour broad |
| 13 | `b15-swarm-undead-targets` | AI-059, AI-062, CRE-007 | Behaviour broad |
| 14 | `b15-sphere-and-dragon` | AI-029 (kept hook), AI-037 (narrowed) | Behaviour narrow |
| 15 | `b15-potions` | AI-009 (narrowed) | Behaviour broad |
| 16 | `b15-item-casts` | AI-009 (narrowed to summon and wall items) | Behaviour narrow |
| 17 | `b15-wards-and-control` | SPL-137, SPL-140; files the dominated-side issue | Behaviour broad |
| 18 | `b15-insect-plague-swarms` | SPL-136 | Behaviour narrow |
| 19 | `b15-alter-self` | SPL-135 | Behaviour narrow (cut line) |
| 20 | `regression-final` | | Regression |

**Cut line, in drop order:**
1. Step 19 (Alter Self).
2. The area-item half of step 16 (AI-009 then stays narrowed to area, summon and wall items).
3. Step 18.

The midpoint regression and steps 1-10 are never cut.

### 1. The caster soak (`b15-caster-soak`)

IDs: updates CRE-016 and CRE-090. NEUTRAL.

1. Add `soak/dmg-casters` to `SoakScenarios`. Seeds 1-49 cycle 7 groups, group = ((seed - 1) mod 7) + 1:
   1. the 5th-level kobold sorcerer (row 5/89-90);
   2. the 5th-level lizardfolk druid with crocodile (6/89-90);
   3. 1d3 5th-level troglodyte clerics (8/89-90);
   4. the drider (7/29-31);
   5. the young copper dragon (7/26-28);
   6. the dark naga (8/59-60);
   7. batch 14's `goblin_adept` with 2 goblin warriors (a fixture, not a DMG row).
2. The row is forced by seed and spawned through the same `DungeonEncounterSpawner` path as the baseline soak. The party follows DC3.
3. Append-only `SoakStats` columns: `npcCasts`, `npcCastsByLevel`, `npcSlotsLeftAtEnd`, `npcFirstCastRound`, `npcRefusedPicks`, `npcNoEffectCasts`, `npcItemUses`, `npcDirectEffects`. The existing summary hash leaves them out, so old hashes compare equal. `soak-rows.tsv` gains columns only at its end (`SoakStats.MergeRuns` reads by index).
4. Add `rules/npc-caster-spawn-has-spells`: every DMG caster row spawns with a `SpellcastingComponent` and at least one castable spell. It is marked `ExpectKnown("ENC-021")`.
5. **Doc-only commit, separate.** Add `DragonData`'s wrong comment table to CRE-016, and the drider's missing casting to CRE-090.

   The plan's other findings were filed with the plan on 2026-11-16, reconciled with the PHB and DMG table audit of the same day (which had filed most of them):
   - AI-082 (filed with the plan): the resource score counts spells, not slots (F15);
   - CHR-117 (widened to the bard): a spontaneous caster's bonus spells use the wrong key ability in a multiclass character (F5);
   - CHR-181: bard "0" entries give no bonus spell (F6);
   - CHR-129: the paladin and ranger table data (F7);
   - CHR-116: no minimum key score, for every casting class (F8; CHR-159 repeats the cleric part);
   - CHR-110: the 7 missing adept 1st-level spells, and CHR-054 (widened): `AdeptClass.HasFamiliar` grants the familiar at 1st level (F12).

Tests: new `SoakStatsColumnsTests` (the hash ignores the appended columns); the new rules scenario; the caster soak recorded as the batch's caster baseline.

*Built (2026-11-25, commit 1221abb3) and verified (2026-11-30):* `SoakScenarios.DmgCasters`, `CasterGroupForSeed`, `GenerateCasterEncounter`; `SoakStats.NpcColumns`, `NpcRecord`, `NpcAggregate`, the live reads `SlotsLeft` and `ItemUsesHeld` (start and end, `ScenarioRunner.SoakNpcLive`); `ScenarioTrace.CastStageRecords`; `Tests/Scenarios/Catalog/NpcCasterScenarios.cs`; `SoakStatsColumnsTests` (27 asserts before the review fixes, 30 after; static edit passes OK). Found while building: the kobold sorcerer row resolves its race to the id "kobold", which `NPCDatabase` lacks (ENC-002), so it prepared no creature (`rules/npc-caster-spawn-has-spells` run 20261125-164641, 3 Error); until step 8 maps it, both caster scenarios stand it in with `kobold_warrior` in the harness only (`SoakScenarios.ApplyMissingBaseStandIns`). The lizardfolk row's crocodile is dropped by `NpcPattern` (ENC-005, DC8, step 8). Review fixes (2026-11-25): `npcNoEffectCasts` counts casts (split at each caster's `begin` stage), not buff steps; `npcDirectEffects` matches the mover's whole name; a not-yet-keyed `name:` caster with an Enemy name counts; the live reads cannot fail a job (a note instead); `SoakStats.Aggregate` names the scenario ids (`byScenario`, `mixedScenarios`, the id per seed row), because `soak/*` now matches both soaks: every like-for-like comparison must name `soak/dmg-random-encounters` or `soak/dmg-casters` (TESTING 3.5 changed accordingly); the DC3 measure is `npc.dc3.endedBeforeNpcSecondTurn` in each run's summary.json (TESTING 3.5); each DMG caster group checks its row's name (`SoakScenarios.RequireDmgRow`). **Verified (2026-11-30, on 1221abb3 with no code change):** `SoakStatsColumnsTests` 30/30 (static edit pass 20261130T060211Z-edit; the Play pass 20261130T060826Z-play OK, 0 regressions); `rules/npc-caster-spawn-has-spells` 3 Known, its ENC-021 pin, on seeds 1-3 (run 20261130-010249); `soak/dmg-random-encounters` 1-50 hash-equal to the launch baseline on all 50 seeds (runs 20261130-010314 to -010433); `soak/dmg-casters` 1-49 recorded as the caster baseline (runs 20261130-010515 to -010641: 49 Pass, `npcCasts` 0 in every job, `npcSlotsLeftAtEnd` 28, all the young copper dragon's unspent 1st-level slots); DC3: 4 of 49 jobs ended before an Enemy actor's second turn, below a third, so the party stays the Quick Start party. Figures in TESTING 3.2 (the step's row) and 3.5 (Caster baseline). Follow-up for the next step that touches `SoakStats` or slot code (step 3 or 4): the code comments on `npcSlotsLeftAtEnd` (the `SoakStats.NpcColumns` item and the `SlotsLeft` summary) still say "slots still castable"; the measured column, as TESTING 3.5 now says, also counts a spontaneous caster's slots left at a level where it knows no spell (the young copper dragon's 4), so reword both comments to match (kept out of this doc-only verification).

TEST BUDGET: 1 static suite (about 10 asserts), 2 scenarios. Run `QueueFresh("soak/dmg-random-encounters", "1-50", "perSession=10")` (must be hash-equal with the launch baseline), `QueueFresh("soak/dmg-casters", "1-49", "perSession=10")` and `QueueFresh("rules/npc-caster-*", "1-3", "")`.

### 2. Casting profiles on a melee routine close in (`b15-caster-profile-range`)

IDs: AI-038. Behaviour, *broad*.

1. Add a shared helper `AiRangeRules.ProfilePreferredRange(actor, profile)`. A profile with a fixed preferred range (`SpellcasterAIProfile` and its subclass `VampireAIProfile`, both casting profiles; `DragonAIProfile`, a plain `AIProfile`) on a melee routine, or with no castable spell, reports its reach in squares instead of its fixed range (6 for `SpellcasterAIProfile`, 2 for the vampire and dragon profiles, AI-038).
2. The profiles' `PreferredRangeSquares` reads go through the helper (anchors l.20/l.38, l.32/l.42, l.67/l.78 of the three profiles).
3. Batch 14's `AiBlend.PreferredRange` reads the helper as its legacy input. Party members run by the AI use the same helper.

Tests:
- new static `AiRangeRulesTests`: a caster with spells keeps its range; Warrior-class casters without spells, the ogre mage (Spellcaster archetype, melee routine, spell-like abilities only, so no spells in this batch), the vampire and dragons report reach; the drider is not used (a RangedKiter that gains spells at step 9);
- `rules/caster-profile-melee-closes` (AI): the ogre mage closes to melee by round 2 (the drider is not used: it is a RangedKiter and gains spells at step 9);
- no Ui twin: no PC rule changes.

TEST BUDGET: 1 suite (about 15 asserts), 1 scenario. Run the touched rules at seeds 1-3, and both soaks with every moved seed classified.

*Built (2026-11-30, uncommitted on aae9e272) and verified in the harness:* `Assets/Scripts/AI/AiRangeRules.cs` (global namespace): `ProfilePreferredRange(actor, profile)` (the behaviour from `GameManager.GetNPCBehaviorForAI`, AggressiveMelee for a party member) and its overload with an explicit `NPCAIBehavior`, `HasFixedPreferredRange` (exactly `SpellcasterAIProfile`, not its Ranged-Role subclasses; `VampireAIProfile`; `DragonAIProfile`), `RunsMeleeRoutine` (the dragon's routine, or `AIService.RoutesToRangedTurn` false), `UsesReach`, `HasRangedMeans` (the turn's own routing test, `AIService.HasRangedMeans`: a ranged weapon that can shoot or throw, or a castable combat spell with a range beyond touch) and `ReachSquares` (the melee loop `AiOutOfReach.ApproachRangeSquares` had, which now calls it). The three profiles' `ApplyRuntimeDefaults` are unchanged (they set the fixed ranges; the profile has no actor there): every *read* goes through the helper instead: `AIService.EvaluateMovementOptions` (as `AiBlend.PreferredRange`'s legacy input, the personality term unchanged), `AIService.TryTakeTacticalFiveFootStep`, `AiOutOfReach.ApproachRangeSquares` (as the input of its `AiBlend.PreferredRange` cap, asked lazily by its two ranged branches only, and only when the weapon cannot attack now: a ranged weapon that can shoot or a throwable one keeps the profile's own range on any routine) and the Ranged branch of `AIProfile.ScoreTarget` (routed for uniformity only: it runs for the Ranged combat style, and no fixed-range profile has it today, so it changes nothing; `AiRangeRulesTests` pins that). One decision-trace row `Range.ProfilePreferred` per turn when the reach replaces the fixed range (`AiDecisionTrace.HasDecision`, new, reads a per-turn site set kept apart from the 64-row cap, so a long turn still records once). **Adaptation (recorded in RULES_COVERAGE 4.1 as an AI choice):** item 1's "or with no castable spell" is built as "on the ranged routine with no ranged means" (`AiRangeRules.HasRangedMeans`: neither a ranged weapon that can shoot or throw nor a castable combat spell beyond touch; touch and personal spells do not count, as in the turn's own routing): a kiter with a bow or a ranged spell keeps its fixed range, which is a distance it can attack from (reporting a reach of 1 or 2 would walk an archer into melee); the drider (a RangedKiter with a shortbow) therefore keeps 6 squares now as after step 9. **Anchors as built (re-grepped 2026-11-30):** `AiBlend.PreferredRange(self, legacy, rangedOrCastingRole)`, `AiBlend.KeepAwayDistance(self, legacy, rangedOrCastingRole)` with `AiBlend.LegacyKeepAwaySquares` (2; the kiter's keep-away is not a profile range and is unchanged) and `AiOutOfReach.ApproachRangeSquares(npc, allowThrow)`: no renames. Tests: `AiRangeRulesTests` 32/32 (28 before the step's review added the touch-only caster and the combat-style pin); `rules/caster-profile-melee-closes` (in `NpcCasterScenarios`) fatigues the ogre mage so it cannot charge (PHB p.308): a charge had hidden the hold (run 20261130-012853 passed before the fix by a round-1 charge; with the fatigue, run 20261130-013039 failed before the fix: it stopped with its anchor 6 squares from the fighter's, its old fixed range by `SquareGridUtils.GetDistance`, distance 4 by the scenario's `r2.distance` fact, `GetMinimumDistanceToTarget` from its Large 2x2 footprint, with no attack). Results: the touched rules and `smoke/*` seeds 1-3 OK, 3 moved hashes (`rules/npc-caster-spawn-has-spells`: the wild-shaped lizardfolk druid now closes); `soak/dmg-random-encounters` hash-equal on all 50 seeds; `soak/dmg-casters` 16 seeds moved, all on a fixed-range caster's move (the druid's and the dragon's groups on every seed, the naga on two), each with the new trace row (TESTING 3.2, the step's row); after the step's review (`HasRangedMeans`, the lazy approach read, the per-turn trace site set) the touched rules, `smoke/*` and both soaks are hash-equal to those runs. Not verified by hand in Play mode.

### 3. Slot tables, bonus spells and the caster registry (`b15-slot-tables`)

IDs: SPL-041, CHR-116, CHR-117, CHR-129, CHR-181; CHR-159 (narrowed). Behaviour, narrow.

1. Add `SpellSlotTables`, `BonusSpellRules` and `CasterClassRegistry`.
2. `Get*SlotsForLevel`, `AppendSpellSlotsForClass`, `InitSpontaneousCaster`, `SpontaneousCastingData` and `PartialCasterData` read from them.
3. Each class uses its own key ability (R3; CHR-117).
4. Bard "0" entries give bonus spells (CHR-181), with the -1/0 encoding.
5. Paladin and ranger data are corrected (CHR-129).
6. `CanCastSpell` and `CanCast` enforce the minimum score (CHR-116, and its cleric part in CHR-159).
7. `CharacterStats`' class sets and `GetSpellcastingKind` delegate to the registry.
8. Both `AddWizardSlot` test helpers move onto `Harness_WidenClassSlotTable` and the new tables: `CastPipelineScenarios` and `PostAttackScenarios`, which adds a 4th-level Fire Shield slot.
9. Closes SPL-041, CHR-117, CHR-129 and CHR-181. Closes CHR-116, or narrows it to what is left (such as learning a spell above the score); narrows CHR-159 to what is left.

Tests:
- `SpellSlotTableTests`: golden rows for every class at levels 1-8 and 20 against the PHB tables; known counts for sorcerer and bard;
- `BonusSpellRulesTests`: Table 1-1 at scores 10-25, including the dash and "0" rules;
- `CasterClassRegistryTests`: the registry agrees with `ICharacterClass.IsSpellcaster`;
- `rules/slots-druid5-has-third` and `rules/slots-min-score-refuses` (Ui and AI twins).

TEST BUDGET: 3 suites (about 120 asserts), 4 scenarios. Run `rules/*slot*` and `rules/*cast*` at seeds 1-3, and both soaks. The baseline soak is expected hash-equal: the Quick Start wizard and cleric are 3rd level, where the old and new tables agree for bonuses from +1 to +4 (not verified: the party's ability scores). If seeds move, each is classified. The caster soak moves (druid and sorcerer slots).

*Built (2026-11-30, uncommitted on 10f512d5) and verified in the harness:* `Spell/Components/Slots/SpellSlotTables.cs` (per-day tables of every casting class to 20th level, -1 a dash, 0 bonus spells only; sorcerer and bard known tables; `PerDay`, `Known`, `HighestSpellLevel`, `MaxSpellLevelFor`), `Spell/Components/Slots/BonusSpellRules.cs` (`Modifier`, `BonusSpells`, `CanUseLevel`, `SlotsFor`, `CanCastLevel`, `KnownFor` with Table 3-5's footnote) and `Character/Classes/CasterClassRegistry.cs` (`CasterKind`, `CasterConversion`, `CasterClassInfo` with `CasterLevelFor`; `Get`, `IsCasterClass`, `IsKind`, `KeyScore`, `KeyModifier`, `KeyScoreAllows`). Readers: `SpellcastingComponent.BuildPreparedClassSlots` behind `GetWizardSlotsForLevel`, `GetClericSlotsForLevel` (its old `GetClericBaseRegularSlotsForCasterLevel` deleted) and `GetDruidSlotsForLevel` (the array runs to the class level's highest spell level; the domain or specialist slot only where a regular slot exists); `AppendSpellSlotsForClass` (specialist slots from the registry); `InitSpontaneousCaster` and `RefreshSpontaneousSlots` (the class's own Charisma, `GetSpontaneousCasterClass`); `InitPartialCaster`; `InitDruid`'s known list for every level of the table; `SpontaneousCastingData.Initialize(className, classLevel, keyAbilityScore)` and `PartialCasterData.Initialize(className, classLevel, wisScore)` (their own tables deleted). `CharacterStats`: the two class sets and `GetPrimaryCastingModifier` deleted, `GetCastingModifierFor`, `GetCastingScoreFor`, `GetSpellcastingKind` from the registry (the adept is divine). The minimum score: `KeyScoreAllowsSlot` and `KeyScoreAllowsSpontaneous` in every cast test (`CanCastSpell`, `CanCast`, `CanCastWithMetamagic`, `HasSlotAtLevel`, `CountAvailablePreparedSpell`, `CollectCastablePreparedSpells`, `HasAnyCastablePreparedSpell`, `HasAnySpellWithSlotLeft`, `IsConvertibleClericSlot`), tested against the slot's level (delegated RAW reading, RULES_COVERAGE 4.1), and `KeyScoreRefusal` behind the cast core's Legality reason `key-score-too-low` with its own log line. Test helpers: `CastPipelineScenarios.AddWizardSlot` (internal, used by `PostAttackScenarios`) fills an empty slot of the table first and widens the class table only for a slot above it, and returns the slot; `WidenNpcSlotTable` deleted. Also closed by the step: CHR-159 (the cleric table to 20th level and its Wisdom minimum; nothing was left) and SPL-034 (prepared casters' flat +1 bonus slot); CHR-116 narrowed to learning and preparing above the score; the domain spell gaps of SPL-041 moved to CHR-023. **Results** (TESTING 3.2): static edit and Play passes OK (one `ClericSpellcastingRulesTests` assertion inverted: a cleric 5 no longer knows 4th-level spells); `rules/*slot*` and `rules/*cast*` seeds 1-3 OK, 39 moved hashes, all the wizard 5's recorded slot summary gaining its 3rd-level slots; `soak/dmg-random-encounters` hash-equal on all 50 seeds; `soak/dmg-casters` hash-equal on all 49 seeds, not moved as this step expected, because no DMG class caster gets slots at spawn before ENC-021 (step 8, `b15-dmg-caster-lists`) and the dragon's spells per day are unchanged. **Review fixes** (2026-11-30): a level-up keeps a cleric's or druid's whole list (`RefreshSpellSlots` merges the rebuilt known list with the old one for every class but the wizard; a replace had left a levelled cleric no 2nd-level spell to prepare); every spend takes only a slot the key score allows, as the tests count (`CastSpellFromSlot`, `CastWizardSpellWithMetamagic`, `ConsumeSlot`, `GetPreferredCastingClassForSpell`); `CanCastSpell` reads the slots before the primary class's legacy array (a Wizard 1/Cleric 3's 2nd-level cleric spells); `KeyScoreRefusal` looks at the slots the spend would take (a prepared metamagic slot, a cleric conversion's convertible slots); `SpellSaveDCRules`, `AdeptClass` and the ring of wizardry read the registry and the tables; the Heighten options of `AiMetamagicPlanner` skip levels the score bars; the metamagic reading weighs both halves of PHB p.88; filed CHR-191, SPL-338, SPL-339. Not verified by hand in Play mode.

### 4. Spell levels by casting class (`b15-class-spell-levels`)

IDs: SPL-008 (narrowed), SPL-099, SPL-100, SPL-105. Behaviour, *broad*.

1. Slots, preparation, permission to cast and the AI's slot accounting read `GetSpellLevelFor(class)` (R5).
2. Fix the class levels of Flame Strike and Acid Fog (SPL-099), and of Plane Shift, Heal, True Seeing and Mislead (SPL-100).
3. Put the domain-only spells back on their domain lists, with the druid and arcane entries (SPL-105).
4. `IsValidSpellForSlot` accepts a lower spell in a higher slot (R4).
5. Quick Start list fixes (DC9).
6. SPL-008 is narrowed to the log line and the Concentration DCs, which the issue keeps listing (the review of 2026-11-30 found more than the two first named: the damaged-while-casting DC and those of a maintained or held spell).

Tests:
- `SpellLevelForClassTests`: Bard See Invisibility at 3, Sorcerer Bestow Curse at 4, the cleric list without the SPL-105 spells;
- `rules/lower-spell-higher-slot` (Ui and AI);
- an update to `SpellRoutingGoldenTests` if the levels touch routing.

TEST BUDGET: 1 suite (about 40 asserts), 2 scenarios. Run `rules/*` and `smoke/*` at seeds 1-3, and both soaks. A new baseline is expected: the Quick Start cleric and wizard lists change.

*Built (2026-11-30, uncommitted on 40716bc1) and verified in the harness:* `SpellcastingComponent.SpellLevelForClass(spell, class)` (over `SpellSaveDCRules.GetClassSpellLevel`: the class-list level, Sor/Wiz shared, else the lowest domain level, else `SpellLevel`), `IsOnClassList`, `GetCastingSpellLevel(spell)` (a spontaneous caster's known level; a prepared caster's level for the class `GetPreferredCastingClassForSpell` or `SpellSaveDCRules.ResolveCastingClass` picks) and `CanPrepareInSlot`. Readers: `InitWizard` (any Sor/Wiz spell at its wizard level), `InitCleric` and `InitDruid` (each spell at its class level, so Blindness/Deafness, Clr 3, is known), the three auto-preparations and `PrepareAnyEmptySlotsAfterRefresh`, `IsValidSpellForSlot` (R4: a regular or specialist slot takes its class's spells of its level or lower; a domain slot stays exact until step 6, DR5), `PrepareSpellInSlotWithMetamagic` (the adjusted level at most the slot's; the slot records the spell's own level), `CastWizardSpellWithMetamagic`, `CanCastWithMetamagic` and `KeyScoreRefusal` (the lowest slot of the adjusted level or higher), the spontaneous paths (`CastSpellFromSlot`, `CanCast`, `KeyScoreRefusal`), the conversion (`ConversionSlotLevel`, the cast core's `HasCastResource` and `ConsumePendingSpellSlot`, the cure spell's cleric level), the cast core's Cost stage, `GetResourceManagementScore`, `TryMaintainConcentrationTurn`, `SpellcasterAIProfile`'s conservation check, `AiMetamagicPlanner` (Heighten options and value from the known level), the PC preparation screen (`SpellPreparationUI.LevelFor`; in-game lists by `CanPrepareInSlot`, the slot's level first; metamagic options still exact fits), the combat metamagic panel (`CombatUI.MetamagicPanelBaseLevel`), `SpellSelectionUI` and the character sheet. Data (PHB chapter 11, pages in the code comments): Flame Strike Clr 5, Drd 4 and Acid Fog Sor/Wiz 6 (SPL-099); Plane Shift Clr 5, Sor/Wiz 7, Heal Clr 6, Drd 7, True Seeing Clr 5, Drd 7, Sor/Wiz 6, Mislead Brd 5, Sor/Wiz 6 (SPL-100); Calm Animals, Detect Secret Doors, Longstrider, Magic Stone, Entangle, Heat Metal, Hold Animal, Produce Flame (`SpellLevel` 1) and Soften Earth and Stone with explicit `AvailableFor` lists and no general Cleric entry except Magic Stone's (SPL-105, SPL-014). DC9: the Quick Start cleric's Flame Strike became Aid (Good 2, its 2nd-level domain slot), the wizard's Acid Fog became Blur (the first 2nd-level spell of the DMG p.125 sample). Tests: `SpellLevelForClassTests` (88 assertions; 99 after the review), `rules/lower-spell-higher-slot` and `-ai`, `ClericSpellcastingRulesTests` reading the cleric level; `SpellRoutingGoldenTests` unchanged (its golden file records no levels). SPL-008 narrowed to the defensive and grappled Concentration DCs and the log line; R4 and R5 recorded in RULES_COVERAGE 4.1. Runs: TESTING 3.2 (a new soak baseline: every moved seed first diverges at the Quick Start cleric's Aid). *Review fixes (2026-11-30):* the key score is tested against the level the slot's spell is prepared as (`PreparedAsLevel`: its own level even in a higher slot, a metamagic spell's adjusted level), so a lower spell in a higher slot still casts after the score drops (PHB p.178; the step 3 delegated reading revised; the slot-level test stays only for `HasSlotAtLevel` and `ConsumeSlot`); a cleric's conversion gives up a spell for a cure of the level it is prepared as, one rule for the Convert button and the AI (`ConvertibleSlotFor`; delegated RAW reading, `rules/convert-lower-spell-higher-slot` and `-ai`); a spontaneous caster never spends a higher spell per day on a lower spell (delegated RAW reading); `PrepareAnyEmptySlotsAfterRefresh` (no caller) fills each slot by its own class and the slot rule; the positional loader warns on a lower spell in a higher slot; the combat metamagic panel's title shows the class level. Filed: CHR-192 (PHB p.178's "still gets the slots"), SPL-340 (a lower cure from a higher spell, step 7); SPL-320 narrowed to the domain and specialist lists, the metamagic options and auto-preparation.

### 5. Spell data: summons, Sleep and Magic Circle (`b15-spell-data`)

IDs: SPL-021, SPL-266, SPL-267, SPL-178, SPL-196, SPL-035, SPL-044 (narrowed). Behaviour, *broad*.

1. Summon Monster I and II: unflag the placeholder, Close range, dismissible; add Bard entries for Summon Monster I-IV (SPL-021 covers only the placeholder flag; the Summon Monster III and IV Bard entries are SPL-266 and SPL-267, which this step also closes). SPL-044 goes from 47 to 45 flagged spells.
2. Sleep affects 4 HD, with ties by distance from the point of origin (R14; SPL-178, SPL-196).
3. Magic Circle ids get their alignment descriptors (SPL-035; step 6's preparation ban needs them).

Tests:
- `SleepRulesTests` (the HD cap and the tie order);
- `rules/summon-monster-1-close-range` and `rules/sleep-four-hd` (Ui and AI).

TEST BUDGET: 1 suite (about 25 asserts), 4 scenarios. Run `rules/*summon*`, `rules/*sleep*` and `smoke/*` at seeds 1-3, and both soaks. A new baseline is expected: the party wizard's Sleep and Summon Monster II change.

*Built (2026-11-30, uncommitted on 8f81418f) and verified in the harness:* (1) Summon Monster I and II re-registered from PHB p.285-286: Conjuration (Summoning), `RangeCategory = Close` (6 squares at caster level 3, 7 at 5; was a fixed 5), `IsDismissible`, no save, no spell resistance, V and S, not placeholders; Summon Monster I-IV each gain a Bard entry at their level (`SpellDatabase_S.cs`). 45 spells keep the placeholder flag (SPL-044 narrowed). (2) `SleepRules` (`Spell/Special/SleepRules.cs`): a fixed pool of 4 HD for Sleep and 10 for Deep Slumber, `PoolCost` (at least 1, CRE-066), `CountFromOrigin` (the least `AoESystem.CountToFarCorner` from the cast's `Aim.AreaOrigin` over the creature's squares, the caster's square only when no origin is recorded), `Order` (Hit Dice, then count, then the area's order: the exact-tie order is a delegated RAW reading, RULES_COVERAGE 4.1), `Taken`, `InPoolOrder`, `TakenByPool`; `ResolveSleepSpell` and `ResolveDeepSlumberSpell` read it (no 4d4 roll; a creature over the pool is left out before the order), and `AreaAimSearch.ScorePlacement` counts only the creatures the pool takes (`PoolTaken`), so the AI's aim and the cast agree for PCs and NPCs. (3) The Magic Circle descriptors use the `SpellNames.MAGIC_CIRCLE_AGAINST_*` constants ([Good], [Evil], [Lawful], [Chaotic]); `SetDescriptor` resolves aliases and lists the ids that resolve to no spell (`SpellDatabase.UnregisteredDescriptorIds`, one log line; spells not in the database yet, such as Dispel Evil and Holy Word). Tests: `SleepRulesTests` (64), `MagicCircleRulesTests` (+6), `rules/summon-monster-1-close-range`, `rules/sleep-four-hd` and their AI twins; the forced 4d4 left `cast-ui-sleep`, `-quickened` and `sleep-spell-penetration`. Results: every run OK; 4 baseline soak seeds and 11 caster soak seeds moved, all at the party wizard 5's Summon Monster II placement (Close range), no Sleep in any soak job (TESTING 3.2). Found and filed: SPL-341 (the pool still takes unconscious creatures). Not verified by hand in Play mode. *Review fixes (2026-11-30):* one candidate test, `SleepRules.IsPoolCandidate` (alive, not immune to sleep effects, of no more Hit Dice than the pool), read by both resolvers and by `AreaAimSearch.WouldAffect` and `PoolTaken`, so an elf in the burst is neither charged nor counted by the AI as by the cast (the `>= 5` Sleep literal gone); exact ties go by the creature's square (lower row, then column), not the area's set order, so the cast and the AI pick alike; delegated RAW readings (RULES_COVERAGE 4.1, 2026-11-30): the far-corner count as the distance measure, the square tie key, and an immune creature left out before the pool (PHB p.280 names constructs and undead as not targeted) while a saving one still spends; `AreaAimSearchTests` +2 (a pool-aware aim and an elf), `SleepRulesTests` 75; `rules/summon-monster-1-close-range`'s refused click moved to the free square (12,11); filed SPL-342 (Sleep not on the bard list, no Compulsion subschool).

### 6. Preparation by entry (`b15-prepare-by-entry`)

IDs: SPL-015, CHR-078 (narrowed). Behaviour, *broad*.

1. Add `PreparedSpellEntry` and `PreparationPlan` (architecture, DR5).
2. PC creation and level-up use `LeaveOpen`. NPCs and the PC Auto-prepare button use `FillByPreference`. Legacy `PreparedSpellSlotIds` are parsed into entries by id, not by index (SPL-015).
3. Preparation refuses spells whose alignment descriptor opposes the cleric's alignment (R6). CHR-078 is narrowed to the domain-choice half, which step 8 uses through `ClericDomainMatchesAlignment`.
4. The metamagic field maps the existing metamagic-slot path.
5. The new `NPCDefinition` fields go into `Clone` and `CopyDefinitionFields` (CRE-023).

Tests:
- `PreparationPlanTests`: a maximum-placement proof on adversarial inputs; domain-only, regular-only and flexible entries; lower spells in higher slots; the alignment ban; `LeaveOpen` against `FillByPreference`;
- a Quick Start manifest of each prepared caster's slots before and after;
- `rules/prepare-domain-by-id` (Ui and AI).

TEST BUDGET: 1 suite (about 60 asserts), 2 scenarios. Run `rules/*` and `smoke/*` at seeds 1-3, and both soaks. A new baseline is expected: Shield of Faith and Aid are now placed.

*Built (2026-11-30, uncommitted on a994be39) and verified in the harness:* `Spell/Components/Preparation/`: `PreparedSpellEntry` (spell id, optional class, optional slot level, optional `MetamagicData`; `Clone`), `PreparationPlan` (`Apply(sc, entries, rule, onlyClass)`, `EntriesFromIds`, the public matcher `Match`; `FillRule`, `PreparationReport`, `PreparationPlacement`, `PreparationRefusal`) and `SpellAlignmentRules` (R6: [Good] against evil, [Evil] against good, [Lawful] against chaotic, [Chaotic] against lawful, the caster's then the deity's alignment, cleric and druid). The matching is Kuhn's augmenting paths with a free slot tried first, in two phases: every entry on its same-level slots, then every entry still unplaced on the full search, so a spell goes up a level only after every entry has had its own level (the last tie-break; two phases since the step's review); the groups order the entries (domain-only, regular-only, flexible, the rest) and a stable reorder keeps the list order within interchangeable slots. `SpellcastingComponent`: `PreparedEntries`, `PreparationFillRule`, `LastPreparationReport`; `Init` places the entries, or the legacy `PreparedSpellSlotIds` read by id (`ApplyPreparedSpellSlotIds` deleted), or fills by preference with no list; one slot rule, `SlotRefusal` (DR5 through `DomainSpellLevelFor`, R4, the specialist school, the class list, R6, R2 at the level prepared as) and `PreparationRefusal` for metamagic (the old metamagic-slot path's rule: no domain or specialist slot, an owner question since the step's review, SPL-343; the adjusted level at most the slot's); `AutoPrepare*Slots` go through `AutoPrepareClass` (`FillByPreference`); `PreferenceCandidates` keeps the old auto-prepare order until step 8's DC1. PC creation sets `LeaveOpen` (`SetupCreatedCharacters`), every NPC spawn `FillByPreference` with its definition's entries (`NPCDefinition.PreparedSpellEntries`, in `Clone` and the skeleton, zombie and lycanthrope `CopyDefinitionFields`, CRE-023; `DefinitionGivesSpells` counts them); the preparation screen's domain rows list the domain spells of the slot's level and lower. The ban needed the PHB descriptors: Bless and Aid lose [Good] and gain [Mind-Affecting] (PHB p.205, p.196), Flame Strike loses [Good] (p.231), Deathwatch gains [Evil] (p.217); without that an evil cleric could not prepare Bless or Aid (SPL-191, SPL-107 fixed; SPL-228 narrowed to its temporary hit points). Readings: DR5 and R6 at preparation recorded in RULES_COVERAGE 4.1 as delegated RAW readings (2026-11-30). Tests: `PreparationPlanTests` (76: the matcher against an exhaustive search on 400 seeded graphs, placement on real data, DR5, the ban and the descriptors, LeaveOpen and the Auto-prepare button, metamagic, refusals, the key score, the clone, the Quick Start cleric and wizard manifests), `CasterLevelRulesTests` (the Good domain's +1 now shown on Protection from Evil, not Bless), `rules/prepare-domain-by-id` and `-ai`; `rules/spell-buff-dispatch`'s `ReplacePrepared` overwrites a filled slot when the NPC has no empty one. Results: the Quick Start cleric now prepares Shield of Faith (the positional loader put it in the 1st-level domain slot and lost it), Cure Light Wounds in the 1st-level domain slot and Aid in the 2nd; a Play-mode probe of every definition with a prepared list: the lich fills all 30 slots (16 listed, 14 by preference), evil_acolyte_test 5 of 9 (its Daze refused, CRE-059 narrowed), arcane_missile_adept 7 Magic Missiles. Narrowed: CHR-078 (the domain choice and the creation lists), CHR-116 (learning), SPL-320 (the creation screen's domain rows). Not verified by hand in Play mode: the preparation screen and the Auto-prepare button.

### 7. Multiclass casting and conversions (`b15-multiclass-and-conversions`)

IDs: SPL-011, SPL-159, SPL-108. Behaviour, narrow.

1. Each class casts from its own slots with its own key ability (R3). Two spontaneous classes are supported (SPL-011). A spell's source is chosen by the spell and the class lists, not by the order of the classes (SPL-159).
2. Druid spontaneous Summon Nature's Ally (R7, SPL-108).
3. The AI casts a prepared slot that already holds the spell before converting another slot.

Tests:
- `MulticlassCastingTests` (cleric/sorcerer and bard/sorcerer);
- `rules/druid-convert-sna` and `rules/multiclass-prepared-and-spontaneous` (Ui and AI).

TEST BUDGET: 1 suite (about 30 asserts), 4 scenarios. Run the touched rules and both soaks. The baseline is expected hash-equal; the cleric's choice of slot is checked and any moved seed is classified.

*Built (2026-11-30, uncommitted on f3e10906) and verified in the harness:* one rule, `SpellcastingComponent.CastingClassFor(spell, metamagic, requestedClass)`, picks the class a cast is cast as (PHB p.59): the class the PC's spell menu entry names, if it can cast the spell now; else a prepared class with an unspent slot holding it; else a spontaneous class that knows it with a spell per day left (the higher caster level, then more left, then the sorcerer). The spend (`CastSpellFromSlot(spell, class)`, `CastWizardSpellWithMetamagic(..., class)`), the cast tests (`CanCast`, `CanCastWithMetamagic(..., class)`), `GetCastingSpellLevel(spell, class)`, `KeyScoreRefusal` and the source (`CastSource.CastingClass`, `ForSlot`, `SlotKindFor`; `MetamagicSystem.IsBardSpell` reads it) follow it, so a Wizard/Sorcerer's prepared spell is a prepared source (SPL-159). Each spontaneous class has its own `SpontaneousCastingData` (`SpontaneousClasses`, `GetSpontaneousData(class)`; the flat creation list goes to the class whose list has the spell, a shared one to the class with more room; SPL-011), read by the AI's metamagic planner, `KnowledgeFacts`, `SoakStats`, the F12 panel and `SpellSelectionUI`; the cast snapshot restores every class (`CastResourceSnapshot.OtherSpontaneousSlotsRemaining`). The PC spell menu shows a multiclass caster one block per source (`CombatUI.BuildSpellMenuLevels`, `BeginClassCast`, `SelectedCastingClass`; `GameManager.BuildSpellMenuCastSource`). R7: the conversion region is per class (`HasConversion`, `ConversionClassOf`, `ConversionClassForSacrifice`, `GetSpontaneousSpell(level, class)`, `SpontaneousCastingHelper.GetSummonNaturesAllySpellId`), so a druid converts a prepared spell into Summon Nature's Ally I-IV of the same level from the Convert button ("Convert to SNA") and the AI (`AiConversionPlanner` over Cleric and Druid, which skips a conversion spell already prepared: the AI casts the prepared slot first; SPL-108). Readings and AI choices recorded in RULES_COVERAGE 4.1 (2026-11-30): the prepared slot first and the spontaneous tie-break (AI and default choices), the flat creation list (delegated RAW reading), the druid conversion by the cleric's rule (delegated RAW reading; the lower-level half stays SPL-340). Tests: `MulticlassCastingTests` (44), `rules/multiclass-prepared-and-spontaneous`, `-ai`, `rules/druid-convert-sna`, `-ai`, `rules/druid-prepared-sna-first-ai`; harness `Step.CastAs`, `Step.ConvertAt`. Results: `rules/*` moves only `slots-druid5-has-third-ai` (its druid now converts Call Lightning into Summon Nature's Ally III; expectation widened), smoke and the baseline soak hash-equal; the caster soak is hash-equal too, since its lizardfolk druid has no spells before step 8 (ENC-021). Filed UI-059 (the character sheet shows the first spontaneous class only). Not verified by hand in Play mode: the multiclass spell menu and the druid's Convert button. *Review follow-up (2026-11-30):* the caster level, save DC and entangled check of an open cast read the class its source names before the spend (`CasterLevelRules.RequestCastingClass`; PHB p.59); a conversion is refused in an animal form without Natural Spell (PHB p.37) inside the shared rule (`CanSpontaneousCast`, `CanConvertSpellToSpontaneous`); the AI's "prepared first" skip counts only unspent prepared slots; an AI metamagic candidate carries the class it was tested as (`SpellData.AiCastingClass`); the PC menu gives one Convert button per converting class and names each prepared row's slot class; the menu's class choice is cleared on every cancel; R7 and the 4.1 druid row corrected (PHB p.35 allows a lower summon; SPL-340 is a RAW gap, not a reading); SPL-322 and SPL-096 updated.

### 8. DMG caster lists (`b15-dmg-caster-lists`)

IDs: ENC-021, ENC-002 (narrowed); files the companion gap; Q4 default. Behaviour, narrow.

1. Add `NpcSpellLoadouts` and `NpcSpellLoadoutBuilder`, hooked into `BuildSpawnDefinition` on the spawn clone (DR1-DR4).
2. The kobold sorcerer 5 and the lizardfolk druid 5 use their DMG samples. The troglodyte cleric 5 uses the DMG cleric 5 sample with Evil + Destruction domains (DR2, DC6), inflict conversion (R6) and barred spells swapped (DR3).
3. The samples' gear is created through `ItemDatabase.CloneItem` ids (the cleric 5 sample: 2 scrolls of cure light wounds). The AI uses this gear from steps 15-16.
4. The crocodile spawns with the druid (DC8).
5. The spawn warning that `InitializeNPCFromDefinition` logs for a caster class without lists becomes a failing check for every DMG caster row.
6. Close ENC-021. Narrow ENC-002 (the three caster rows spawn whole). File the missing companion link and share spells (CHR, next free).
7. `rules/npc-caster-spawn-has-spells` drops its `ExpectKnown`.

Tests:
- `NpcSpellLoadoutTests`: each row's list against its sample; the DR3 and DR4 swaps listed; the template unchanged after a spawn (`NPCDatabase.Get` compared before and after); the pool reset (`ResetForNewCreature`);
- `rules/troglodyte-cleric-inflict-conversion`.

TEST BUDGET: 1 suite (about 50 asserts), 2 scenarios. Run `rules/npc-*` at seeds 1-3, and both soaks. The baseline is expected hash-equal (no DMG caster on levels 1-3). The caster soak moves for groups 1-3.

*Built (2026-11-30, uncommitted on f3d88d33) and verified in the harness:* `Encounters/Loadouts/NpcSpellLoadouts.cs` (the DMG cleric 5, druid 5 and sorcerer 5 samples, DMG p.114-117 and p.124, as ids with their consumable gear and `GearNotGiven`; the DC1 orders for Cleric, Druid, Sorcerer and Wizard at levels 0-3; `RaceDomains`, the troglodyte's Evil and Destruction; the domain slot order; the alignment counterparts; the DR4 `Missing` list) and `NpcSpellLoadoutBuilder.Apply(spawnClone, className, classLevel, raceId)`, called from `DungeonEncounterSpawner.BuildSpawnDefinition` after `UpdateAIForClass` on the spawn clone only: the sample, else DC1 (DR1); the race's domains and the domain slot order (DR2, DC6); the counterpart or the next DC1 spell for a barred spell (DR3); the next DC1 spell for a spell the game cannot prepare as printed, widened to a spell missing from the class's list in the game data (DR4: the druid's Guidance, SPL-251, and Flame Blade, SPL-344); the conversion (good cure, evil inflict, neutral cure as the sample); the gear through `ItemDatabase` ids; every swap logged as `[NpcSpellLoadout]` and returned in an `NpcLoadoutReport`. `NPCDefinition.SpellLoadoutId` (cloned, copied by the skeleton, zombie and lycanthrope templates, CRE-023). "kobold" maps to `kobold_warrior` (ENC-002 narrowed); `DungeonEncounterTableData.CompanionName` and `EncounterCreatureEntry.CompanionOfEntry` spawn the druid's crocodile, one per druid (DC8; ENC-005 narrowed). The spawn warning for a caster class without lists stays in `InitializeNPCFromDefinition` for other definitions; for the DMG rows it is a failing check in `NpcSpellLoadoutTests` (every DMG caster row of levels 1-8 spawns with a list). Readings recorded in RULES_COVERAGE 4.1 (2026-11-30): DR1 to DR4, DC6, DC8, the neutral cleric's conversion, the gear scope. Left for later, as this step's items do not list it: DC1 does not yet drive `FillRule.FillByPreference` or the PC Auto-prepare button (`SpellcastingComponent.PreferenceCandidates` keeps its order). Book check (pdftotext, PHB p.36): an animal companion is treated as a magical beast for type-dependent effects, which the plain crocodile is not; filed with the missing link and share spells as CHR-193. Filed: ENC-037 (the samples' weapons, armor and permanent items not given), CHR-193 (the companion bond, the kobold's viper familiar), SPL-344 (Flame Blade and Speak with Plants missing). Closed: ENC-021. Tests: `NpcSpellLoadoutTests` (121 in the edit pass, 133 in Play), `rules/npc-caster-spawn-has-spells` (its `ExpectKnown` replaced by two expectations: every caster has a castable spell, and the druid row spawns its crocodile), `rules/troglodyte-cleric-inflict-conversion` (the cleric is pre-blessed: an unblessed one cast its only Bless on itself rather than convert it, an AI choice). Results: `rules/npc-*` 105 Pass, the new scenario 3 Pass; the baseline soak hash-equal; the caster soak moves exactly groups 1-3 (21 seeds; 161 NPC casts against 0), the lizardfolk druid wild-shaping instead of casting in 4 of its 7 jobs (AI-066). Re-grep of batch 14's Destruction smite: the AI's domain power choice (`AIProfile`, `DomainPowerChoice.Destruction`, `GameManager.GetDestructionSmiteAttackBonus`) now reaches the troglodyte clerics. Not verified by hand in Play mode.

*Review follow-up (2026-11-30, uncommitted on f3d88d33):* the druid's crocodile is part of the druid's CR 6 (DMG p.116-117: its companion block reads CR "--"): `NPCDefinition.CompanionOfNpc` (cloned and copied by the three in-place templates, CRE-023), set by `DungeonEncounterSpawner.BuildSpawnDefinition` for a `CompanionOfEntry` spawn and carried to `CharacterStats.CompanionOfNpc`, keeps it out of `ExperienceCalculator.PreviewXPForCombat`, `GameManager.RegisterCombatLoopCompletion`, `ChallengeRatingUtils.CalculateEncounterDifficulty` and the dormant `EncounterService` sums (a delegated RAW reading in RULES_COVERAGE 4.1). The race's domains pass PHB p.32's alignment restriction (`NpcSpellLoadouts.DomainOptionsForRace`, DC6's order Evil, Destruction, Chaos, Death, filtered by `GameManager.ClericDomainMatchesAlignment`; CHR-078's domain half now used). The builder's class-list and domain tests call the slot rule's own (`SpellcastingComponent.IsOnClassList`, `SpellLevelForClass`, and the new shared `SpellcastingComponent.IsDomainSpellOf`). A DC1 wizard gets its spellbook (`KnownSpellIds`: every cantrip and each chosen spell, PHB p.57). `Apply` writes the domains, conversion and gear only once a list resolves. The dead unresolved-companion branch in `BuildEntryFromParsed` is gone. DR4 is narrowed to spells the game lacks; the druid's Guidance swap is recorded as a workaround for the game's data (SPL-251), not a RAW reading. The neutral cleric's conversion row now ties cure to turning (PHB p.32-33, CMB-026). DC8's row and CHR-193 name the companion's bonus trick. Filed SPL-345: DC1 does not drive `FillRule.FillByPreference` or the PC Auto-prepare button yet (`PreferenceCandidates` keeps its order). Bard and Adept class levels still get no list (no sample, no DC1 order; no DMG row of levels 1-8 produces one; the adept is DC2, CHR-024). (Since step 10 the Adept has its DC2 order in `NpcSpellLoadouts`, so an adept class level now gets a DR1 d list; still no DMG row of levels 1-8 has one.) Docs that still said ENC-021 was open (AI.md, tactics SPELLS_0-2 and SPELLS_3-5, AI_PLAYBOOKS) are refreshed. Results: compile 0 errors, 505 warnings; `NpcSpellLoadoutTests` 130/130 in the edit pass (all=true, 20261130T135356Z-edit) and 147/147 in the Play pass (20261130T135411Z-play, verdict OK, 0 regressions); `rules/npc-*` 105 Pass (run 20261130-085456) and `rules/troglodyte-*` 3 Pass (run 20261130-085515), seeds 1-3; the baseline soak (batch 20261130-090519) and the caster soak (batch 20261130-090645) hash-equal to this step's soaks (the XP skip touches no hashed content). Not verified by hand in Play mode.

### 9. MM innate casters (`b15-mm-innate-casters`)

IDs: CRE-135 and CRE-090 (narrowed), CRE-016, CRE-030; Q2 and Q3 defaults. Behaviour, narrow.

1. The drider becomes an innate 6th-level sorcerer with the MM p.89-90 list (CRE-090 narrowed).
2. The dark naga becomes an innate 7th-level sorcerer (MM p.191) with the MM p.192 list (CRE-135 narrowed).
3. Dragons use the PHB Table 3-17 spells-known counts at their age's caster level, with the color's printed MM sample list where one exists, otherwise DC1. This closes CRE-016 and fixes the comment table (Q2).
4. Delete the vampire's lists (CRE-030, Q3).
5. The dragon's cast-first guard stays until step 14.

Tests:
- `InnateCasterTests` (counts by caster level, lists and caster levels);
- `rules/drider-casts` and `rules/dark-naga-casts` (AI).

TEST BUDGET: 1 suite (about 35 asserts), 2 scenarios. Run `rules/dragon-*` and the new scenarios at seeds 1-3, and both soaks. The baseline is expected hash-equal: the brass wyrmling on dungeon level 3 casts nothing at its age. Moved seeds are classified.

*Built (2026-11-30, uncommitted on 2a6f1b8c) and verified in the harness:* `NpcSpellLoadouts` holds the ten MM innate samples (`InnateSamples`, `InnateSampleFor`, `DragonSampleId`, `DragonSampleFor`: the drider, MM p.89-90; the dark naga, p.192; the black, blue, green, red (levels 0-3 of the very old sample), bronze, copper, gold and silver dragon samples; white and brass cast nothing) and `InnateMissing` (14 rows: the cleric spells some colours cast as arcane, CRE-313, and Suggestion and Deeper Darkness, SPL-346). `NpcSpellLoadoutBuilder.InnateKnownSpells(sample, casterLevel, report)` gives PHB Table 3-17's count per spell level: the sample's usable spells (ranked by DC1, then printed order, when they exceed the count), then DC1 (`NextPreference`), each replacement a DR4 or DR1 d swap in the report. `DragonData.GetSpellsForCasterLevel(type, casterLevel)` calls it for the colour's sample (the old flat list `GetThematicSpellsForDragonType` and its first-N slice deleted; the comment table now gives Table 3-17's counts), and `NPCDatabase_Dragons` sets `SpellLoadoutId`. The drider (`InnateSpellcastingClass` Sorcerer, `InnateCasterLevel` 6) and the dark naga (7) in `NPCDatabase_D.cs` get the sample lists as `KnownSpellIds`; the vampire's `KnownSpellIds` and `PreparedSpellSlotIds` are deleted (`NPCDatabase_V.cs`, Q3), and the tier4_vampire_hunt description says it casts nothing. Delegated RAW readings (RULES_COVERAGE 4.1, 2026-11-30): DR1 c for the MM innate lists (a dragon of another age ranks its colour's sample by DC1), and the DR4 swap as a workaround for the cleric spells (CRE-313). Tests: `InnateCasterTests` (102 edit, 116 Play assertions), `rules/drider-casts` and `rules/dark-naga-casts`; `rules/breath-costs-standard-ai` and `rules/breath-single-action-dragon-ai` spend the young red's 1st-level spells (`MonsterAbilityScenarios.SpendSpellsAboveZero`), since it now knows Shield and the guard (kept until step 14) lets it raise a buff first. Verification (TESTING 3.2): the baseline soak hash-equal; the caster soak moved 17 seeds, all in groups 4-6, each at the group creature's first cast; no refused pick. Not verified by hand in Play mode.

*Review follow-up (2026-11-30, uncommitted on 2a6f1b8c):* the very old red sample's caster level is 13 (MM p.76 age table, p.77 "as 13th-level sorcerer"; was 15; no game age reaches it). The cleric-spell swap is no longer labelled DR4: `InnateKnownSpells` reports it as "CRE-313 workaround" (a known deviation, not a RAW or delegated reading), keeping "DR4 missing" for Suggestion and Deeper Darkness (SPL-346); RULES_COVERAGE 4.1 splits the row in two. `InnateKnownSpells` warns when a sample's printed count at its own caster level differs from Table 3-17 (`InnateCasterTests` already pins that it never does) and reports "DR1 d short" with a warning when DC1 cannot fill a level. `NPCDefinition.SpellLoadoutId`'s comment names the template use; the skeleton and zombie templates clear it. `rules/drider-casts` and `rules/dark-naga-casts` count only non-placeholder casts. The young red's `rules/dragon-ai-breath-young` summary says it now raises Shield before breathing (the 2-round limit has no margin), and AI-037 says so. Stale vampire and dragon-carrier claims refreshed (AI.md, ai-encounters-ui.md, CREATURES.md backlog, PC_NPC_PARITY step 11, the tactics README, SPELLS_0-2 and SPELLS_3-5, with a dated note on their old `DragonData` carriers). Results in TESTING 3.2 (the step 9 row). Not verified by hand in Play mode.

### 10. The adept (`b15-adept`)

IDs: CHR-024 (narrowed), CHR-110, CHR-054 (narrowed), TST-008 (reviewed). Behaviour, narrow.

1. The adept joins the divine prepared casters through `CasterClassRegistry` (CHR-024 narrowed to the other NPC-class shells).
2. The DMG p.107 table goes into `SpellSlotTables`. The 7 missing 1st-level spells are added to `AdeptSpellList` (R8; closes CHR-110).
3. The familiar comes at 2nd level, and `AdeptClass`'s info text says so (CHR-054 narrowed to the sorcerer strings).
4. `goblin_adept`'s lists follow DC2.
5. Rewrite batch 14's `rules/ai-healer-no-spell-no-approach`. Review TST-008's adept and NPC-template cases and update `tools/tests/static-suites.json` if entries change.

Tests:
- `AdeptCastingTests`;
- `rules/adept-heals-ally` (AI) and its Ui twin with an adept PC.

TEST BUDGET: 1 suite (about 30 asserts), 3 scenarios. Run `rules/ai-healer-*` and `rules/adept-*` at seeds 1-3, and both soaks. Caster soak group 7 moves.

*Built (2026-11-30, uncommitted on 943d011e) and verified in the harness:* the adept is a prepared divine caster: `SpellcastingComponent.PreparedClassOrder` (and `HasPreparedCastingClass`) come from `CasterClassRegistry`'s prepared classes, so the Adept joins the slot system (`InitAdept`, `GetAdeptSlotsForLevel` through `BuildPreparedClassSlots`: DMG Table 4-2 in `SpellSlotTables`, Wisdom bonus spells and the minimum score), `ClassKnowsAllSpells` and `PreferenceCandidates`; the combat menu and character sheet test `HasPreparedSlots` instead of a class list. `AdeptSpellList` holds the DMG p.108 list (67 ids, the 7 missing 1st-level spells added, R8, CHR-110 fixed) and `AnnotateSpellDatabase` gives each spell the game has its Adept level at `SpellDatabase.Init`, so the class-list rules (R5's `SpellLevelForClass`, preparation, the save DC) need no adept code; 11 ids are not in the game (SPL-347, logged once). `AdeptClass.HasFamiliar` starts at 2nd level and its info text says "Prepared divine spells" and "Summon familiar at 2nd level" (CHR-054 narrowed to the sorcerer strings); no familiar path exists for an adept (CHR-024, narrowed to that and the other NPC-class shells, Med to Low). `NpcSpellLoadouts` has the "Adept" DC2 order for levels 0-3 (this step extended DC2's 1st- and 2nd-level heads to whole orders and added levels 0 and 3; RULES_COVERAGE 4.1, design choice) and `PreferenceFill(class, level, keyScore)`; `goblin_adept` prepares cure minor wounds, touch of fatigue, guidance; cure light wounds, bless. Batch 14's goblin_adept scenarios spend its slots by Tweak (`PersonalityScenarios.SpendAllSlots`), their assertions kept; `rules/ai-healer-no-spell-no-approach` is retitled. TST-008 narrowed: `NPCTemplateSystemTests`' adept lookups use the `SpellNames` ids (143/12). New suite `AdeptCastingTests` (59), new scenarios `rules/adept-heals-ally` (AI) and `-ui`. Both soaks hash-equal: group 7 did not move, as the party wizard's round-1 Magic Missile drops the 4-hp adept before it acts in all seven jobs. Results in TESTING 3.2 (the step 10 row). Not verified by hand in Play mode.

*Review follow-up (2026-11-30, uncommitted on 943d011e):* one rule per case for an adept with no list, as the code has it: `goblin_adept`'s definition is filled at registration by `PreferenceFill` (the DC2 order to the slots its Wisdom gives); an adept class level on a DMG spawn gets DR1 d's list from `NpcSpellLoadoutBuilder` like every prepared class (the DC2 order to Table 4-2's base counts, the Wisdom bonus slot filled at spawn by preference, SPL-345; no DMG row of levels 1-8 has one; `NpcSpellLoadoutTests` pins adept 1); any other definition without a list spawns without spellcasting (CRE-062). The docs that said every adept with no list fills by DC2 were narrowed. The PC preparation gates (`SpellPreparationUI.DoesPrepareSpells`, `GameManager.IsPreparedCaster`) read `HasPreparedCastingClass`; the scroll, wand and staff rules still leave the adept out (ITM-449; step 16 did not take it, and its AI item candidates read the same validators). The Adept 1 NPC template lost its familiar (TST-008). Test budget note: the caster soak's group 7 does not exercise the adept (the party wizard's round-1 Magic Missile drops it before it acts in all seven jobs), so the adept's live casting is covered by `rules/adept-heals-ally` (-ui) and the new `rules/adept-keeps-distance-with-slots` (the cowardly kiter with its slots keeps its distance and casts no touch spell on the fighter). A probe with the slots left live (TESTING 3.2, the follow-up row) showed every batch 14 goblin_adept scenario needs `SpendAllSlots`: each fails at least its no-cast precondition (bless or guidance), and `ai-healer-no-spell-no-approach`, `ai-adept-keeps-distance` and `ai-cowardly-caster-defends-before-approach` also fail behaviour checks.

### 11. Midpoint full regression (`regression-midpoint`)

Kind regression. Run, through the Unity MCP:
1. the static runner in edit mode, then the Play pass in its own Play session; both verdicts OK;
2. `QueueFresh("rules/*,smoke/*", "1-5", "")`;
3. `QueueFresh("soak/dmg-random-encounters", "1-50", "perSession=10")` and `QueueFresh("soak/dmg-casters", "1-49", "perSession=10")`.

Record the figures, the caster columns against step 1's caster baseline, and the AI-080 disagreement counts in TESTING 3.2. Since step 1, `rules/*` has one more Known per seed (`rules/npc-caster-spawn-has-spells`, ENC-021, until step 8 turns it into an expectation), and `soak/*` matches both soaks, so run the two soak filters as separate calls, as listed. A new Fail, or a new kind of AI-080 disagreement, blocks step 12. Change no game code; file any regression as a new issue.

### 12. Spell scores on the attack scale (`b15-ai-spell-scale`)

IDs: AI-022, AI-082, AI-069 (narrowed or closed), AI-011 (narrowed). Behaviour, *broad*.

1. Spell scores are expressed in expected HP-equivalent units, the same as `AttackValue`.
2. School priority becomes a bounded 0-12 term (AI-022). The flat `SETUP_SPELL_BONUS` is dropped for plain buffs (AI-011 narrowed; `RegisterPlan` and the Record methods stay filed).
3. The resource score counts real slots per class level and uses the caster level (AI-082).
4. A spell must score above doing nothing (0). `HasNoModelledCombatEffect` also skips placeholder spells and orisons with no combat effect. AI-069 closes if the caster soak shows no such casts; otherwise it is narrowed.
5. Every term goes to `AiDecisionTrace`.

Tests:
- `AiSpellScaleTests`: term ranges; the two-copies resource case; placeholders skipped;
- `rules/ai-no-light-in-combat`.

TEST BUDGET: 1 suite (about 40 asserts), 1 scenario. Run `rules/ai-*` at seeds 1-3, and both soaks with every moved seed classified.

### 13. Swarms and undead targets (`b15-swarm-undead-targets`)

IDs: AI-059, AI-062, CRE-007. Behaviour, *broad*.

1. Add `CastStageSwarmImmunity` after `CastStageGlobe`. A spell that targets a specific number of creatures has no effect on a swarm (R10), for PC and NPC casts alike.
2. The AI's chooser skips such spells against swarms and prefers areas (AI-059).
3. Swarm damage dice follow MM p.316 (CRE-007).
4. The AI casts inflict spells on undead allies through `ChooseHealerApproach`, and cures on undead enemies (AI-062). A cure potion harms an undead drinker (R11).

Tests:
- `SwarmImmunityStageTests`;
- `rules/swarm-immune-single-target` (Ui and AI);
- `rules/cleric-inflict-heals-zombie`.

TEST BUDGET: 2 suites (about 40 asserts), 4 scenarios. Run `rules/*swarm*`, `rules/*undead*` and `smoke/*`, and both soaks. A new baseline is expected: the baseline soak's dungeon levels 1-3 hold spider (1), bat and rat (2) and locust (3) swarms.

### 14. Directing the sphere and the dragon's choice (`b15-sphere-and-dragon`)

IDs: AI-029 (kept hook), AI-037 (narrowed). Behaviour, narrow.

1. Add `ActionIds.DirectSpellEffect` and `DirectSpellEffectExecutor` (a move action, R12). The PC sphere path (`GameManager_FlamingSphere`, anchor l.344) and the AI path both call it.
2. Batch 14's `ChooseAfterStandardAction` gains a `DirectEffect` outcome, valued by the sphere's expected damage.
3. Remove `TryControlFlamingSphereForAI` from AI-029's kept hooks.
4. The dragon compares its best spell, breath and full attack in expected HP through `AttackValue`. This replaces the cast-first guard (AI-037 narrowed to the full tactics).
5. Add the action to the legal set.

Tests:
- `DirectSpellEffectTests`;
- `rules/sphere-directed-ai` and its Ui twin;
- `rules/dragon-ai-breath-young` updated to the comparison.

TEST BUDGET: 1 suite (about 25 asserts), 3 scenarios. Run `rules/*sphere*` and `rules/dragon-*`, and both soaks.

*Built (2026-11-30, uncommitted on 8bb26097) and verified in the harness:* `ActionIds.DirectSpellEffect` (`direct-spell-effect`, Move, No, Extracted, Cell, available to a creature with its own sphere) and `Combat/Actions/Executors/DirectSpellEffectExecutor.cs` over `GameManager.CheckDirectSpellEffect` and `TryDirectSpellEffect` (`Spell/Special/GameManager_FlamingSphere.cs`), which the PC's Control Flaming Sphere click (`HandleFlamingSphereControlClick` through `RunPlayerAction`) and the AI (`RunAIAction`) both run; `TryControlFlamingSphereForAI` is deleted. `AfterStandardActionChoice.DirectEffect` with `AfterStandardActionContext.DirectEffectValue` and `ThreatenedDamage` (`AIService.PlanDirectEffect`, `SpellValue.DirectedRamValue`, `AIProfile.DirectEffectBeats`; the traits keep it). The dragon: `AIService.ChooseDragonOption` over the best spell's score, `DragonAIProfile.ExpectedBreathDamage` and `DragonMeleeValue` (`AttackValue.ExpectedRoundDamage`, new `AttackValue.ExpectedSingleAttackDamage`), traced as `DragonChoice`; `IsDragonCastFirstCandidate` is deleted. The legal set takes the entry through the catalog (`ActionCatalog.AvailableTo`). Delegated RAW readings (RULES_COVERAGE 4.1, 2026-11-30): the sphere's creation on a creature stops it for the round; a grappler cannot direct it. Found on the way and fixed: no sphere was cleared at the end of an encounter, so a reused creature slot kept a sphere it never cast (`ClearAllFlamingSpheres`). Filed AI-097 (the AI directs only after a non-attack standard action). Tests: `DirectSpellEffectTests`, `FlamingSphereRulesTests` (the creation rule), `SpontaneousCastAvailabilityTests.TestDragonCastFirstFilter` (now `ChooseDragonOption`), `ActionCatalogTests` (the golden row), `rules/sphere-directed-ui` and `-ai`, `rules/dragon-ai-breath-young` and `-juvenile` (the comparison's trace). The step's review (2026-11-30) added the ram gate (`CheckRamTarget`: no ram on the caster's charmer or into a Resilient Sphere, PC and AI, the context naming the rammed creature as its target), the end of the caster's Invisibility after a ram, the nauseated bar and the labelled grappling bar (delegated RAW readings, RULES_COVERAGE 4.1), the wink-out of a sphere found beyond range (`EndDirectableEffectBeyondRange`; the walk-out-and-back case filed as SPL-348), every square of a Large foe as a ram destination, a distance prefilter and the planned ram carried on the context, an open ram replacing a Stay, Approach or stand-up the traits leave and following a 5-foot step, the breath's own save type and Evasion in its value, the footprint distance in the dragon's melee estimate, and ram expectations in both sphere scenarios. Not verified by hand in Play mode.

### 15. Potions (`b15-potions`)

IDs: AI-009 (narrowed); Q6 default. Behaviour, *broad*.

1. `AiConsumableChooser` replaces `AIConsumableManager`. `NPCTemplateSystemTests` is rewritten.
2. A new `TryNPCUseConsumableTurnForAI` is called in `AIService.ExecuteNPCTurn` after the summon branch and runs batch 13's `UseItemActionExecutor` through `RunAIAction` (DC4, R13).
3. An incorporeal creature cannot use a corporeal item (DMG p.295: it cannot manipulate objects). This is a rule, not an AI choice, so the refusal goes in the shared gate `GameManager.ItemManipulationConditionRefusal`, which the PC use-item button and the chooser both read. Whether the creature's own incorporeal gear is exempt is recorded as a delegated RAW reading. A Ui twin `rules/incorporeal-cannot-drink` sits beside the AI test.
4. `CharmedBehaviorController.AdministerHealingPotion` uses the chooser.
5. AI-009 is narrowed to scrolls and wands.

Tests:
- `AiConsumableChooserTests` (the threshold, `AoOCost`, administer, incorporeal);
- `rules/npc-drinks-potion` and `rules/npc-administers-potion`.

TEST BUDGET: 1 suite (about 30 asserts), 2 scenarios. Run `rules/*potion*` and `smoke/*`, and both soaks. Moves are expected if the party carries potions.

*Built (2026-11-30, uncommitted on 6ced1863) and verified in the harness:* `AI/Consumables/AiConsumableChooser.cs` (global namespace, stateless, so nothing for CRE-046 to clear) replaces `AIConsumableManager`, which is deleted. It returns one `AiConsumableChoice` (drink or administer, item, inventory index, recipient, useful healing, AoO cost, attack value) or none: a drink (DC4) at or below 40% of maximum hit points (`AtOrBelowThreshold`, whole numbers), with no castable self-heal (`HealerAIProfile.CastableCures`, or `CastableUndeadHeals` for an undead), item use allowed (`UseRefusal`: the condition gate, `AiLegal.CanUse(UseItem)`, `GameManager.CheckItemUse` with `aiCast`, and the actions the use needs, a stored potion's move to retrieve it included; a creature limited to a single action, disabled or staggered, picks no stored potion, since the retrieval would be its whole turn, and never administers), and the best potion's useful healing (`BestHealingPotion`: a HealHP, spell or flat healing potion, at the item's caster level, capped at the hit points lacking plus the nonlethal damage, which healing also removes, PHB p.146; 0 when positive energy does not heal the recipient, R11) less the attacks of opportunity (`ProvocationCost`: each threatening foe's `AttackValue.ExpectedSingleAttackDamage` scaled by batch 14's `AiBlend.AoOCost` price over the neutral 2, a flat 1000 at the Forbid price) above `AIService.AttackValueThisTurn` (the dragon's estimate, now shared; `DragonMeleeValue` delegated to it until the AI-102 fix folded it in). Otherwise an administer to an ally beside it that is unconscious by its hit points (dying, stable, or knocked out by nonlethal damage; not one only asleep by a spell, which healing does not wake; DMG p.229) when it has no castable cure and the healing outweighs the AoOs. `AIService.ExecuteNPCTurn` asks it after the summon branch (not while grappling: RAW allows a grappler to drink, PHB p.156, but the grapple branch has already spent that turn; AI-098), traces it (`Consumable`) and runs `GameManager.TryNPCUseConsumableTurnForAI`, the use-item entry through `RunAIAction`; after a drink the move after a standard action follows, and a stored potion retrieved for an administer ends the turn there, the helper staying beside its patient to give it next turn (it gives up its standard action; AI-098). `CharmedBehaviorController.AdministerHealingPotion` picks its potion through `BestHealingPotion` (its own lookups deleted). The incorporeal bar is in `GameManager.ItemManipulationConditionRefusal`, which `GetUseItemDisabledReason` (the PC's Use Item button, the use-item and retrieve-item entries), the draw, sheathe, ready-shield and pick-up entries, `AiWeaponFallback` and the chooser read; dropping an item does not read it (delegated RAW reading 2026-11-30, RULES_COVERAGE 4.1: the creature's own gear is not exempt; DMG p.229 bars potions and oils, DMG p.295 manipulating objects, and MM p.310 speaks only of an opponent's equipment; the ghost template's ghostly equipment is the only exception in the books, and the game has none). `NPCTemplateSystemTests` tests the chooser where it tested the manager (`TestConsumableChooser*`, unreachable behind its earlier TST-008 throw; `AiConsumableChooserTests` runs the same asserts). Tests: `AiConsumableChooserTests` (36 pure asserts, 75 in Play mode after the review), `rules/npc-drinks-potion`, `rules/npc-administers-potion`, `rules/incorporeal-cannot-drink-ui` and `-ai` (`Catalog/PotionScenarios.cs`). Choices: the AoO cost counts one attack per threatening foe, not the retrieval's own provocation or the chance that a hit spoils the drink; the drink compares against attacks only, as DC4 says; no drink while grappling or with no visible foe; filed AI-098 for these. The step's review (2026-11-30) added the nonlethal damage, the spell-sleep exclusion, the single-action refusal and the end of turn after an administer's retrieval. Re-verified after the review (TESTING 3.2): the static passes, `rules/*potion*`, `rules/incorporeal-cannot-drink-*` and `smoke/*` (hash-equal), and both soaks (baseline seed 3 and caster seeds 10, 26 and 39 moved, each at a review fix). Not verified by hand in Play mode.

### 16. Scrolls and wands (`b15-item-casts`)

IDs: AI-009 (narrowed to summon and wall items). Behaviour, narrow.

1. Scrolls and wands in the inventory become candidates in the spell chooser, scored on step 12's scale with a `CastSource` of Scroll or Wand.
2. Add a `SpellCastRequest.ForAIArea` overload with a `CastSource`, so area items work. `CheckItemUse` admits area items and still refuses summon and wall items.
3. Wand charges in NPC gear follow the DMG rule, read at this step; record a delegated RAW reading if the DMG is silent.
4. At most 4 item candidates per turn; the `AiDecisionTimer` budget is asserted.
5. AI-009 is narrowed to summon and wall items.

Tests:
- `AiItemCastTests`;
- `rules/npc-reads-scroll` and `rules/npc-wand-area` (AI), with the Ui reference.

TEST BUDGET: 1 suite (about 25 asserts), 2 scenarios. Run `rules/*item*` and `rules/*scroll*`, and both soaks. The step states whether the Quick Start inventory moves the baseline.

*Built (2026-11-30, uncommitted on 1783f378) and verified in the harness:* `AI/Spellcasting/AiItemCastCandidates.cs` (global namespace, stateless) builds one candidate per scroll or wand id the caster can use (the validators: class list, ability score, caster level check, the Magic domain; no Use Magic Device), with charges, not a summon or wall spell, not a scroll while a foe threatens the reader (an AI choice: no defensive reading), a hostile single-target spell only with a foe in the field, and the actions the use needs (`AiConsumableChooser.UseRefusal`); each is a clone of the item's pipeline spell (`GameManager.BuildScrollPipelineSpell`, `BuildWandPipelineSpell`, the item's caster level and DC) carrying two new `SpellData` fields, `AiItemSource` (a `CastSource` of Scroll or Wand with the item, slot, caster level and DC) and `AiItemMetamagic`, which `Clone` clears; at most `MaxItemCandidates` (4), the highest spell levels first. `AIService.ScoreCastableSpells` adds them after the conversions; scoring: resource term 0 (`GetResourceManagementScore`, no slot spent), no metamagic planner term, an "item" term for a scroll's caster level check (`ActivationChance`, the engine's check), a wand never cast defensively (`EvaluateDefensiveCasting`). `FindAreaPlacementForAI` keeps the item source on its probe. The chosen item runs `GameManager.TryNPCUseItemCastForAI`: the use-item entry through `RunAIActionNow`, its `CoreRequest` the area aim (`UseItemActionExecutor` passes it to `ActionCore_UseItem` and `UseItemNow`). `SpellCastRequest.AiSourceFor`, `AiMetamagicFor` and `ForAI` build an item candidate's request from its source; the new `ForAIArea` overload takes a `CastSource` (step 2), and `GameManager.BuildAiAreaRequest` has an item-source overload (Grease as the area mode) that `RunItemCastForAI` uses for an area item at the chooser's aim or its own `AreaAimSearch.FindBest`. `CheckItemUse` with `aiCast` admits area items and refuses summon and wall items (`GameManager.IsAiUnaimableItemSpell`: the Summon and Wall effect types, the Summon Monster and Summon Swarm spells and the four wall spells, Wall of Fire's data being a Damage effect). Wand charges (step 3): the DMG is not silent: DMG p.110 rolls a charged item in an NPC's gear as a random magic item, DMG p.214 gives d% / 2, at least 1, so no delegated reading; `Equipment/Inventory/WandChargeRules.cs` rolls it at spawn on the clone and sets both charge fields (ITM-034); recorded in RULES_COVERAGE 4.1 as RAW. `GameManager.ResolveScrollSpell` and `ResolveWandSpell` became internal. Tests: `AiItemCastTests` (27 pure asserts, 79 in Play mode, including the 4-candidate cap within `AiDecisionTimer.WarnMs`), `rules/npc-reads-scroll` and `rules/npc-wand-area` (AI, mist_wizard) with the Ui references `-ui` (`Catalog/CastPipelineScenarios.ItemCasts.cs`). The Quick Start inventory does not move the baseline (class kits carry potions only: every baseline soak hash equal); the caster soak moved 6 seeds, each at an enemy caster's first item use (the kobold sorcerer's scroll of web, the lizardfolk druid's scroll of cure moderate wounds), and its decision time stayed within the step 12 figures (p95 24 ms against 22). Gaps filed as AI-099: a healer out of cure slots takes no healing turn with a cure item; no defensive reading; no Use Magic Device; no worth for the item spent; the cap ranks by spell level. Not verified by hand in Play mode.

*Review follow-up (2026-11-30, uncommitted on 1783f378):* the AI values and aims an item candidate at the item's caster level, as the cast core resolves it (DMG p.238, p.245): `AiItemCastCandidates.CasterLevelFor` and `RangeSquaresFor` feed the spell resistance and duration terms, the area search's range (and its cache key) and the metamagic planner's range; a scroll read above the reader's caster level also weighs the mishap's expected damage (`ExpectedMishapDamage`, the engine's 1d6 per spell level after a failed DC 5 Wisdom check). `Candidates` takes the first copy of an id that is a candidate (a spent wand no longer hides a charged one); `Build` runs the chooser's cheap tests before the cap (no modelled effect, a caster choice the AI cannot give, a buff still active, `AISpellcastingStrategist.IsBuffStillActive`); the use-item entry finds an area item's aim before anything is spent (`GameManager.FindAiItemAreaAim`; a Scripted user's target is covered as a PC's click covers it) and refuses with nothing spent without one; a refused use whose draw was spent is logged as such. The decision-time budget is reported on `soak/dmg-casters` (`aiTiming`) and the suite's build time is a logged warning, never a Fail (the line in Composition above was corrected). `AiItemCastTests` 96 in Play mode; `rules/npc-wand-area`'s area expectation now counts the activation line's placement. Gaps added to AI-099 (the cap's ranking after the cheap tests; no item use by a creature with no castable slot); ITM-449 was not taken by this step. Every scenario and soak hash equal to the step's runs (TESTING 3.2, the review follow-up row). Not verified by hand in Play mode.

### 17. Wards against control (`b15-wards-and-control`)

IDs: SPL-137, SPL-140; files the dominated-side issue. Behaviour, *broad*.

1. Protection from Evil and Magic Circle block control from any source, as SPL-137 states after this step's re-read of PHB p.266 and the mirrored spells (R15). They also block bodily contact by every summoned creature the ward does not exempt (for Protection from Evil, every summon that is not good), and only the deflection and resistance bonuses keep the alignment match (SPL-137's second half; PHB p.266, p.249). `ProtectionFromAlignmentTests` and `MagicCircleRulesTests`, which assert `HasMatch` is false against neutral sources, are updated to test the bonuses separately from the two blocks. Correct SPL-137's wording about the mirrored spells.
2. Audit the "grants ongoing control" flag:
   - Sleep, Hold Person, Hold Monster, Deep Slumber and Hypnotism lose it (the flag is `SpellData.BlockedByProtectionFromAlignment`, true today on those five and on Charm Person, Charm Monster and Dominate Person);
   - Dominate Animal and Command Undead gain it.
3. Suppression follows R15: a suppressed effect resumes when the ward ends if its own duration has not run out (explicit RAW, PHB p.266).
4. Command Undead and Dominate Person run on a tracked clock through `TurnDurations` (SPL-140).
5. File the dominated-side issue (DC5).

Tests:
- `ControlWardTests`;
- `rules/prot-evil-suppresses-dominate` (Ui and AI).

TEST BUDGET: 1 suite (about 30 asserts), 2 scenarios. Run `rules/*ward*`, `rules/*control*` and `smoke/*`, and both soaks.

*Built (2026-11-30, commit ec9fffe4) and verified in the harness:* `Combat/Core/ControlWardRules.cs` (the ward test, the suppression of a control link or charm, the link's clock, the refusal and the suppression note); `AlignmentProtectionRules.BlocksSummonedContactFrom` and the rewritten `GetBenefitsAgainst` and `EffectService.GetMagicCircleBenefitsAgainst` (control blocked by any ward, contact by the summons the ward names, the bonuses on an alignment match); `SpellCaster.Cast` flags `ControlSuppressedByWard` instead of failing the spell; the readers `CharmRules` (`RefusesToHarm`, the DC5 refusal), `CharmedBehaviorController`, `CombatEndRules`; `GameManager.TickControlLinkDurations` and `CommandUndeadEffectData.DurationAnchor` (SPL-140). Tests: `ControlWardTests` (51 asserts), `rules/prot-evil-suppresses-dominate-ui` and `-ai`; both soaks hash-equal. Filed: SPL-349 (DC5's team switching), SPL-350 (Command Undead's threatening-act break also ends the dominations), SPL-351 (the barrier's spell resistance and end), AI-100 (the AI does not know a ward suppresses its control spells). TESTING 3.2.

### 18. Insect Plague swarms (`b15-insect-plague-swarms`)

IDs: SPL-136. Behaviour, narrow (third to cut).

1. Insect Plague creates persistent locust swarms as SPL-136 states (R16; PHB p.244-245; MM p.239).

Tests: `rules/insect-plague-swarms-persist`.

TEST BUDGET: 1 scenario and about 15 asserts. Run the touched rules and the caster soak.

*Built (2026-11-30, uncommitted on ec9fffe4) and verified in the harness:* `Spell/Special/InsectPlagueRules.cs` (global, stateless: `SwarmCount`, one swarm per three caster levels, at most six; `SwarmSquares`, the aimed square then the open squares nearest it that the caster's side does not hold, ties by row then column, always contiguous; `IsStationarySwarmSpell`); `GameManager.TryResolveInsectPlagueSpell` replaces the one-time 2d6 burst: it spawns each locust swarm with the indiscriminate swarm profile, uncontrollable, in the initiative right after its caster, registered as a summon of the spell for 1 min./level; `GameManager.IsStationarySummonForAI` and `AIService.ExecuteSwarmTurn` keep an Insect Plague swarm in place and deal its swarm damage (which DR reduces) and distraction on its own turn. Insect Plague is a one-square placement (`AoESizeSquares = 0`), still Area, Burst, Damage, so the routing golden is unchanged. R16 is RAW plus one delegated reading (RULES_COVERAGE 4.1: the swarms act on their own turns after the caster, Augment Summoning applies). Tests: `rules/insect-plague-swarms-persist` (14 expectations) and `-npc` (4, the NPC area path); `rules/spell-damage-mitigation` lost its Insect Plague reflection check. Every touched rule scenario hash-equal but the mitigation one (its test changed); the caster soak hash-equal. SPL-239 narrowed (one square per swarm, GRID-028); filed SPL-353 (the fixed arrangement, the swarms holding their side in the combat-end check) and CRE-316 (no entering a swarm's square, no casting check inside one). Review fixes (2026-11-30): a stationary swarm's turn runs before any target search (an unseen foe in its square is still hit, it never searches or moves) and the shared movement legality refuses its movement (`GameManager.IsStationarySummon`, `MovementService.CanStartMovement`); a swarm hits a creature through any square of its space; an aimed square holding a swarm is refused at the Legality stage before the slot is spent, for the PC's click and the AI's aim (`InsectPlagueSquareRefusal`, `CheckSummonPlacementLegality`); casting it no longer ends the caster's invisibility (PHB p.245); `Tests.Magic.InsectPlagueRulesTests` (19 asserts) and `rules/insect-plague-hidden-large`; SPL-353 raised to Med and asked as Q7; CRE-317 filed (distraction at the victim's turn start); CHR-176 lists Insect Plague's no-op Widen. TESTING 3.2.

### 19. Alter Self (`b15-alter-self`)

IDs: SPL-135; Q5 default. Behaviour, narrow (first to cut).

1. Add `AlterSelfRules` and a `CastChoices` form field filled by both deciders (DC7, R16). Closes SPL-135.

Tests: `AlterSelfRulesTests`; `rules/alter-self-natural-attacks` (Ui and AI).

TEST BUDGET: 1 suite (about 20 asserts), 2 scenarios. Run the touched rules.

*Built (2026-11-30, uncommitted on 92ba480f) and verified in the harness:* `Spell/Special/AlterSelfRules.cs` (global, stateless; `AlterSelfState` on `CharacterStats.ActiveAlterSelf`): the form limits (`IsLegalForm`: the caster's type without subtypes, within one size of its normal size, at most the caster level and 5 HD, an MM35 kind with no template, no class sample or fixture), `GetAvailableForms`, `NaturalWeaponsOf` (by name, never a weapon stand-in or an unarmed strike), `FormAttackValue` and `ChooseFormForAI` (DC7: the best natural attacks against the foe, the caster's own melee bonus with the form's size, secondaries at -5, ties by natural armor), `Apply` (natural armor, natural weapons, size, land speed at most 60 ft., body flags and racial bonus feats; own ability scores, BAB, HP and saves kept) and `End`, `Refusal`. `CastChoices.AlterSelfFormId` (and the `_pendingAlterSelfFormId` view), filled by the PC's form list (`GameManager.ShowAlterSelfFormSelection` from `BeginPendingSpellTargeting`) and by `AiCastDecider.FillAiChoices` (refused with no legal form, so the AI needs no `NeedsCasterChoiceAiCannotGive` entry); checked at the cast core's Legality stage (`CheckAlterSelfFormLegality`); applied in `ApplyAlterSelfEffect`; reverted by `StatusEffectManager.ApplySpellSpecificAdjustments` on any removal (Alter Self keeps one copy). `SpellValue.AlterSelfValue` (the natural attacks' gain over the caster's own round, only with no main weapon, plus the AC change, over the lasting rounds) and Alter Self out of `HasNoModelledCombatEffect`; `WildShapeRules.CanAssume` refuses an altered creature and `Refusal` a wild-shaped one. Tests: `Tests.Magic.AlterSelfRulesTests` (28 asserts) and `rules/alter-self-natural-attacks-ui`, `-ai`; `AiSpellScaleTests`, `AIProfileFrameworkTests`, `SpellBuffDispatchTests` and `SpellRoutingGoldenTests` updated. Filed SPL-354 (other movement modes, racial skill bonuses, the loss of the caster's racial Ex qualities, Disguise +10, natural weapons with a weapon in hand) and TST-053 (the trace names natural attacks "Unarmed strike"). The soaks were not run (no soak NPC knows Alter Self). *Review fixes (2026-11-30):* the troglodyte's racial bonus feat Multiattack (MM p.246) in its `BonusFeats`, gained in the form and counted by `FormAttackValue`, so the AI takes the troglodyte on value rather than a natural-armor tie; `PhysicalWeaponOf` (the form's natural weapons without their on-hit special attacks); `GetAvailableForms(actor, casterLevel)` for both deciders (only forms the Legality stage accepts); the item caster level in `AlterSelfValue`; a second casting always replaces the first; `AiItemCastTests` uses Disguise Self's scroll as its no-combat-effect example; SPL-354 widened (held weapon size, components in a form without speech or hands, the caster's racial special attacks); `AlterSelfRulesTests` 34 asserts. TESTING 3.2. Not verified by hand in Play mode.

### 20. Final full regression (`regression-final`)

Kind regression. Run the same set as step 11 on a clean tree. Then:
- **Casters.** Record `npcCasts`, `npcRefusedPicks`, `npcNoEffectCasts` and `npcItemUses` against the midpoint and step 1's caster baseline.
- **Legal set.** Record the AI-080 counts against the midpoint; no new disagreement kind.
- **Hashes.** Every soak seed that moved has a classified first divergence.
- **Issues.** Close or narrow the ledger's issues where the run proves them.
- **CLAUDE.md "Current state":** batch 15 done; next is batch 16.

Batch 15 closes when there are 0 Fail, the static verdicts are OK, and every moved soak seed is classified.

*Run (2026-11-30, commit 0a3ead09 on a clean tree; TESTING 3.2, the final record):* static edit pass 20261201T003744Z-edit and Play pass 20261201T003756Z-play OK (0 regressions, 0 stale); `rules/*` 1-5 (run 20261130-193833) 3454 Pass, 5 Known, 6 Inconclusive, **10 Fail**: `rules/npc-dimension-door` and `rules/breath-single-action-dragon-ai` on every seed, regressions of steps 15 and 14 that their TEST BUDGETs did not run (filed AI-101 and AI-102); `smoke/*` 15 Pass. Baseline soak (runs 20261130-194951 to -195112) 50 Pass, hash-equal to step 17's, 41 seeds moved against the midpoint, each classified (steps 12, 13, 14). Caster soak (runs 20261130-195134 to -195328) 49 Pass, hash-equal to step 18's review, all 49 moved against the midpoint, each classified (steps 12, 15, 16); `npcCasts` 193 (midpoint 252, step 1 0), `npcRefusedPicks` 0 (0, 0), `npcNoEffectCasts` 7 (14, 0), `npcItemUses` 5 (0, 0). AI-080: the midpoint's 11 kinds and counts, no new kind. Decision time: no jump. Issues: the ledger's closings and narrowings were all made by their steps; this run proved nothing further (AI-059 stays narrowed to its torch and withdrawal half; CHR-116 narrowed). **Not closed:** 10 Fail jobs; a follow-up closes batch 15: fix AI-101 and AI-102, then rerun the full regression: the static edit and Play passes, QueueFresh("rules/*,smoke/*","1-5",""), then the two soaks as separate batches (soak/dmg-random-encounters 1-50 and soak/dmg-casters 1-49, perSession=10; never soak/*), with every moved seed classified against this run's soaks (both fixes touch shared AI code, `AIService` and `AiConsumableChooser`, which `AiConsumableChooserTests` pins).

*Follow-up run (2026-11-30, commit 6e0f9658 on a clean tree, after the AI-101 fix 9b40697c and the AI-102 fix 6e0f9658; TESTING 3.2, the follow-up record):* static edit pass 20261201T015728Z-edit and Play pass 20261201T015745Z-play OK (0 regressions, 0 stale; 14632 passed); `rules/*` 1-5 (run 20261130-205827) 3479 Pass, 5 Known, 6 Inconclusive, 0 Fail, every job hash-equal to its latest earlier run (against the final: the 10 former Fail jobs moved to their fixes' hashes, 15 new jobs of the follow-ups' three scenarios); `smoke/*` 15 Pass, all equal. Baseline soak (runs 20261130-210907 to -211043) 50 Pass, every hash equal to the final's. Caster soak (runs 20261130-211117 to -211330) 49 Pass, 48 equal, seed 22 moved at the AI-101 fix (`FirstDivergence` index 73: the kobold sorcerer's Magic Missile where it drank a potion); `npcCasts` 195, `npcRefusedPicks` 0, `npcNoEffectCasts` 7, `npcItemUses` 4 (the column undercounts stacks, TST-054). AI-080: the final's 11 kinds and counts. Decision time: p95 15.45 ms, max 59.1 ms, no jump. Filed TST-054 and ITM-450 (Low). **Batch 15 closed.** Not verified by hand in Play mode.

## Behaviour changes

| Step | Who changes | `soak/dmg-random-encounters` | `soak/dmg-casters` |
|---|---|---|---|
| 1 | nobody | equal | baseline |
| 2 | casting profiles on a melee routine, or with no castable spell | moves (reach) | moves (drider, dragon) |
| 3 | druids, sorcerers, bards, paladins, rangers; casters below the minimum score | equal expected | moves (druid, sorcerer) |
| 4 | every prepared caster; the Quick Start cleric and wizard | moves (Quick Start lists) | moves |
| 5 | Sleep and Summon Monster I-II users | moves (Sleep, Summon Monster II) | moves |
| 6 | every prepared caster (placement by id) | moves (cleric slots) | moves |
| 7 | multiclass casters and druids | equal expected | moves (druid) |
| 8 | the three DMG caster rows | equal | moves (groups 1-3) |
| 9 | drider, dark naga, dragons, vampire | equal expected | moves (groups 4-6) |
| 10 | adepts | equal | moves (group 7) |
| 12 | every AI caster | moves | moves |
| 13 | casters facing swarms or undead | moves (swarms, undead) | moves |
| 14 | Flaming Sphere casters, dragons | small moves | moves (dragon) |
| 15 | AI creatures with potions | moves if the party has potions | moves |
| 16 | AI creatures with scrolls or wands | small moves | moves |
| 17 | warded creatures; control spells | moves | moves |
| 18 | Insect Plague casters | equal | small moves |
| 19 | Alter Self casters | equal | equal |

### Issue ledger

- **Closed:**
  - SPL: SPL-015, SPL-021, SPL-266, SPL-267, SPL-034 (step 3), SPL-035, SPL-041, SPL-099, SPL-100, SPL-105, SPL-108, SPL-011, SPL-159, SPL-178, SPL-196, SPL-136, SPL-137, SPL-140 and SPL-135 (if step 19 is built).
  - ENC: ENC-021.
  - CRE: CRE-016, CRE-030, CRE-007.
  - CHR: CHR-110, CHR-116 (or narrowed; narrowed by step 3), CHR-117, CHR-129, CHR-159 (step 3: the table part fixed, the Wisdom part is CHR-116's), CHR-181.
  - AI: AI-022, AI-082, AI-038, AI-059, AI-062.
- **Narrowed:** SPL-008, SPL-044, CHR-078, CHR-024, CHR-054, CHR-116 (step 3), ENC-002, CRE-090, CRE-135, AI-009, AI-011, AI-029 (its kept-hook list), AI-037, AI-069 (or closed).
- **Filed:** AI-082 with the plan (2026-11-16; the table audit had already filed the plan's other findings, see step 1); during the batch, the companion gap (step 8), the dominated-side issue (step 17), and any missing sample spells (DR4). Each takes the next free ID at filing. Regressions found by step 20 (2026-11-30) that the follow-up must close before the batch closes: AI-101 (step 15's potion trigger preempts Dimension Door, `rules/npc-dimension-door`) and AI-102 (step 14's breath value for a single-action dragon, `rules/breath-single-action-dragon-ai`). **AI-101 fixed** by the batch 15 follow-up (2026-11-30, commit 9b40697c; TESTING 3.2): the potion trigger weighs the drink against the best castable spell this turn too (`AIService.BestSpellValueThisTurn`, step 12's expected hit points by the spell's outcome terms, `SpellScoreTerms.OutcomeValue`, without its preference terms; scored only when the drink beats the attack; an administer must then beat that spell too; DC4 gained that line), so the wizard in danger casts Dimension Door again (`rules/npc-dimension-door` Pass on seeds 1-5, its hashes equal to the last passing run's); AI-098 narrowed (the spell comparison done). **AI-102 fixed** by the batch 15 follow-up (2026-11-30, commit 6e0f9658; TESTING 3.2): when the best breath plan needs a move the dragon cannot make and still breathe (a single action, no move left), the breath is valued at the best aim from where it stands (`AIService.DragonBreathValueThisTurn`, `DragonAIProfile.FindBestStandStillBreath`, the aim it then fires), and a creature limited to a single action values only the foes it threatens, or, when it threatens none, the partial charge the charge core allows (`AIService.AttackValueThisTurn`, `GameManager.CanChargeTarget`, PHB p.154), which the dragon then makes (or the one attack on the threatened foe, whatever its turn's target); a stand-still plan is always the stand-still search's aim, so the aim valued is the aim fired; `rules/breath-single-action-dragon-ai` Pass on seeds 1-5 (hashes equal to the last passing run's), `rules/breath-single-action-dragon-charges-ai` and `-attacks-adjacent-ai` added, the valuation test in `AttackValueTests` (Play-only). The potion trigger's attack value changes with it for every creature limited to a single action. Closed by the follow-up regression of 2026-11-30 on 6e0f9658 (TESTING 3.2; batches 20261130-205817, -210858, -211107); the follow-up regression filed TST-054 and ITM-450 (Low, older faults the run showed).

## Risks

- **The preparation matcher (step 6) changes every prepared caster at once.** Mitigation: golden manifests per class and level, a maximum-placement proof test, the before-and-after Quick Start manifest, and a new soak baseline with classified seeds.
- **Batch 14 and grouped-turn names may differ as built.** Mitigation: each step re-greps its anchors and records any rename here.
- **Caster soak fights may end too fast to measure** against a 3rd-level party. Mitigation: the DC3 fallback.
- **Renames break reflection tests** (TST-006). Mitigation: grep `Assets/Scripts/Tests` before renaming slot members.
- **AI turns may slow down** with item and direct-effect candidates. Mitigation: candidate caps and `AiDecisionTimer` asserts.
- **New AI actions may fall outside the legal set** (AI-080). Mitigation: each action joins `ActorActionSet` in its step, and the midpoint blocks on new disagreement kinds.
- **The loadout builder may mutate templates.** Mitigation: it writes only to the spawn clone, and a test compares the template before and after.
- **Pool reuse may leak state** (CRE-046). Mitigation: reset tests for the new per-creature state.
- **Many steps move the soak, which can hide a regression.** Mitigation: every moved seed is classified by `FirstDivergence`.
- **Concurrent issue edits.** Another workflow edits `docs/issues/*`. Every step files issues at the next free ID.
- **The weekly usage cap.** Mitigation: the cut line, with the midpoint protected.

### Not verified

- Wand charges in NPC gear (step 16).
- The exact wording of Protection from Evil's mirrored spells (step 17). Answered by step 17's re-read of PHB p.266-267 and p.249-250 (2026-11-30): all four wards and their Magic Circles block control from any source; the mirrored spells' summoned-contact block names only the summoned creatures of the warded alignment (a delegated RAW reading, RULES_COVERAGE 4.1).
- Which baseline monsters run a Spellcaster profile on a melee routine (step 2).
- The Quick Start party's ability scores (step 3's expectation).
- Whether `ResolveCreatureName` parses the three caster rows and the crocodile (step 8). Partly answered by step 1 (2026-11-25, in code and one rules run): the kobold row resolves to the missing id "kobold" (ENC-002) and the crocodile is dropped (ENC-005). In Play mode (2026-11-30, run 20261130-010249 and the caster soak) the druid row spawns one lizardfolk druid 5 and the cleric row 1-3 troglodyte clerics 5, each without a castable spell (ENC-021).
- The DMG sample pages, checked on 2026-11-16 by sample header: Sample 5th-Level NPC Cleric (human, NG, Healing and Protection) p.114, Druid (lizardfolk) p.115, Sorcerer (kobold, with a viper familiar) p.124, Wizard (drow) p.125.
- The companion page (PHB p.36).
- Every batch 14 and grouped-turn member, which are unbuilt.
- Hand play-testing in Play mode. Every step's harness runs and the final regression (step 20) are recorded in TESTING 3.2; no UI flow was played by hand.

## Not in scope

- Ready actions and readied counterspells (Q1; CMB-029, SPL-047).
- Casting before combat (needs batch 17's awareness).
- Spell-like abilities of MM monsters: green hag, annis, mind flayer, imp, quasit, drow, doppelganger and lantern archon.
- Summon and wall items.
- Use Magic Device.
- Team switching of dominated creatures (DC5).
- Animal companion link and share spells (filed at step 8).
- The familiar's benefits beyond the 2nd-level gate.
- NPC metamagic choices beyond the existing ones (SPL-010, SPL-064).
- Spellbook acquisition and preparation between battles.
- Levels 9-20.
- The rest of SPL-008 (the log line and the Concentration DCs).
