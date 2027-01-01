> Verified against commit 78ff67e (2026-11-16) on 2026-11-16 (every code claim re-checked by an independent pass, each correction confirmed by a second agent; rules claims not re-compared with the books; not verified in Play mode).

# Encounters

Random encounters are the core game mode: the party fights an encounter, collects treasure and XP, rests and goes on to the next one, which the player picks in the skirmish and the dice have chosen ahead in a campaign. This guide covers where encounters come from, how a DMG table row becomes creatures on the grid, the CR/EL/XP/treasure math, and how far the code is from the DMG random-encounter rules. The aim is to help you extend the system toward DMG fidelity. Known bugs are cited by issue ID (see [../issues/ENC.md](../issues/ENC.md) and [../issues/CRE.md](../issues/CRE.md)) rather than re-described.

Everything here was checked by reading code. None of it was re-checked in Play mode. Counts marked "static" come from a script that re-implements the C# parsing and lookup rules against the ID literals in the source (see [Content coverage](#7-content-coverage)).

Related docs: [../architecture/ai-encounters-ui.md](../architecture/ai-encounters-ui.md) (overview of the same code), [../DEVELOPMENT_RECIPES.md](../DEVELOPMENT_RECIPES.md#change-dungeon-random-or-custom-encounters) (step-by-step changes), [PARTY_MANAGEMENT.md](PARTY_MANAGEMENT.md) (the between-battle loop). Enemy AI (routines, profiles, spellcasting, its known issues) is covered in [AI.md](AI.md); this guide only covers how spawned enemies get their AI settings.

## 1. The loop at a glance

```
StartMenuUI: "New campaign" | "Skirmish"                   UI/Start/StartMenuUI.cs -> GameManager.BeginSession(mode)
  character creation -> OnCharacterCreationComplete4 -> level-ups -> BeginPlay
    a campaign: FightDayRoller.Roll, then its own stages (below, "The campaign's days")
    the skirmish:
GameManager.PromptEncounterSelection                       _Core/GameManager.cs
  EncounterSelectionUI.Open(presets, onSelect, onStartRandomEncounter, onCancel, party levels)
    preset card        -> onSelect(presetId)       -> ApplyEncounterPreset       GameManager.cs:1772
    "Random Encounter" -> RandomEncounterGeneratorUI -> RandomEncounterSystem.Generate
    "DMG Tables"       -> DungeonEncounterGeneratorUI -> DungeonEncounterTableManager.GenerateRandomEncounter
                          -> DungeonEncounterSpawner.PrepareEncounter (spawn_* ids, taken out again once the enemies stand)
    "Custom Encounter" -> CustomEncounterBuilderUI
                       (the last three) -> onStartRandomEncounter(ids, generated) -> ApplyRandomEncounter   GameManager.cs:1693
  SetupEnemyEncounter(ids)                                  _Core/GameManager.NPCSetup.cs:129
  OpenPreCombatHubPhase (stash, store, spell prep, crafting, Start Encounter)   GameManager.cs:1406
  ... combat ...
  BeginPostCombatLootCollection -> RunPostFight             _Core/GameManager.PostFight.cs
    RollSpoils: GeneratePostCombatTreasure (EL -> DMG Table 3-5), coins auto-collected, loot list -> loot window
    RunAftermath (before the loot window): states of the fight end, links are cut, own gear comes back
      a campaign: PassMinute, the minute in which the party helps its dying (gameplay loop step 31)
    AwardExperience -> ExperienceCalculator.CalculateXPForCombat -> XP window -> level-ups
    the rest stage (full rest, CORE-015; between two fights of a campaign's day only the way off the field) -> EndPostFight
      -> IPostFightDecider.OnFinished -> GoOnAfterFight: the skirmish PromptEncounterSelection, a campaign its next stage
```

Since gameplay loop step 17 (2026-12-28) a session is a *skirmish* (the list above, with the test presets; the default, and what the harness and the static suites play) or a *campaign* (`GameManager.Mode`). In the skirmish the player picks each encounter by hand, and the enemies are spawned when it is chosen, before the pre-combat hub opens. A campaign starts with four characters of 1st level instead of one to four of 3rd (`CampaignState.StartingLevel`, step 18), with their starting packages or rolled gold in place of the 1,000 gp and the stocked stash (step 20). There is no overworld, dungeon map, travel clock or wandering-monster check.

**The campaign's days** (gameplay loop step 24, 2026-12-28; [designs/gameplay_loop.md](../designs/gameplay_loop.md)). A campaign never sees the encounter list, the hub or a preset:

```
BeginPlay -> FightDayRoller.Roll(1, party level) -> EnterStage(Morning)     _Core/GameManager.CampaignLoop.cs
  Morning  7:00; "To the fight" passes the rest of the hour           -> Fight at 8:00
  Fight    StartHeldFight: prepare, place under its seed, StartCombat, all in one call
           ... combat, RunPostFight, reset -> GoOnAfterFight      -> Break while the day has fights left, else DayOff
  Break    two hours at most; "To the fight" at any moment, "Wait" 10 minutes, an hour or all but the last minute  -> Fight
  DayOff   the next day is rolled first; two nights and the free day between them pass                             -> Morning
```

- `CampaignLoop.Next` (`Campaign/Day/CampaignLoop.cs`) says what follows a stage, `GameManager.EnterStage` carries it out and keeps it in `CampaignState.Stage`. An `IDayDecider` answers when the party goes on: `UiDayDecider` with the screen `CampUI` ([UI.md](UI.md)), or `ScenarioHooks.DayDecider`. Its `goOn` leads out of a stage once; a second call is an error in the log.
- Until a held fight begins nothing of its foes is on the map, in `NPCDatabase` or in the combat log. Between two fights the log still shows the fight just won (step 32); it is emptied when the next one begins, and its first line then says only which fight of the day begins (`AnnounceHeldFight`). The fight's time runs from the end of the last one: a party that sets out at once fights again in the next round (the owner's decision W10).
- A lost fight ends the campaign (`LoopStage.Over`): the defeat screen, then the start menu. "End campaign" on the screen between fights goes there after a question.
- The time that passes is lived through since step 29 (2026-12-31): every spell, condition and other count of rounds on the party runs by the clock (`TimePassage`, [PARTY_MANAGEMENT.md](PARTY_MANAGEMENT.md) 2.6). Since step 33 (2027-01-01) the full rest follows only the last fight of a day, so what runs reaches the next fight or runs out on the way. What a member does between two fights takes its rounds since step 30 (the same day; `GameManager.RunOutOfFight`) and is refused when it does not fit in the time left of the morning or the break; the screen offers it since step 32 (2027-01-01).
- Since step 31 (2027-01-01) the two hours of a break begin when the minute after the fight is over. A member who is down, asleep, petrified or helpless when a fight begins stays behind: no square, no turn, no XP; he is with the party again after it. If nobody can act at the end of a stage, the next one waits until somebody can (`GameManager.WaitForSomebody`), and the campaign is lost when nobody ever will. Since step 33 (the same day) no free rest hides it, and a dead member has no place in the fights that follow on his day ([PARTY_MANAGEMENT.md](PARTY_MANAGEMENT.md) 2.1). The day's level is that of the living.

## 2. The four encounter sources

All four end in a `List<string>` of NPC IDs handed to `GameManager.ApplyEncounterPreset` or `GameManager.ApplyRandomEncounter`.

| Source | Main code | Picks creatures by | Handoff |
|---|---|---|---|
| Preset cards | `NPCDatabase.ListEncounterPresets` (Character/Creatures/NPCDatabase.cs:86) | Fixed ID list | `onSelect(presetId)` -> `ApplyEncounterPreset` |
| Random CR/EL generator | Encounters/RandomEncounterSystem.cs, UI/Encounter/RandomEncounterGeneratorUI.cs | Party level, difficulty, CR bands | `onStartRandomEncounter(NpcIds, generated)` |
| DMG dungeon tables | Encounters/DungeonEncounterTableManager.cs and friends, UI/Encounter/DungeonEncounterGeneratorUI.cs | d% roll on a dungeon-level table | `EncounterSelectionUI.StartFromTables` runs `PrepareEncounter`, then `onStartRandomEncounter(result.EnemyIds, null)` |
| Custom builder | UI/Encounter/CustomEncounterBuilderUI.cs | Player picks creatures | `onStartRandomEncounter(ids, new GeneratedRandomEncounter { IsCustomEncounter = true })` |

### 2.1 Presets, including test presets

- `ListEncounterPresets` builds 55 presets inline and appends, in this order, `GetDragonEncounterPresets` (15), `GetSkeletonEncounterPresets` (5), `GetZombieEncounterPresets` (5) and `GetLycanthropeEncounterPresets` (7): 87 in total. The list is rebuilt on every call.
- 22 test preset IDs are constants in _Core/GameManager.cs:100-121 (`grapple_test` through `mirror_image_test`). `ApplyEncounterPreset` sets one `_is*TestEncounter` flag per ID. The flags pick a `Configure*TestParty` party layout and, for many, a fixed spawn array in `SetupEnemyEncounter` (CORE-004, CORE-025). `test_2_goblins` and `xp_levelup_test` (one CR 15 `xp_pinata_goblin`) are test presets with no flag.
- An unknown ID silently loads the first preset (ENC-012). Cancel, or an empty preset ID, loads `goblin_raiders`. A preset without creatures (there is none) would load goblin_warchief, hobgoblin_sergeant and skeleton_archer in `ApplyEncounterPreset`. A random, table or custom encounter without a creature the game knows does not start (section 8.2).
- Preset cards show `ChallengeRatingUtils.CalculateEncounterDifficulty`: sum of per-creature XP values, converted back to an equivalent CR, and compared to APL. The tiers are Easy (<= -2), Moderate, Challenging (within 0.5), Hard and Deadly (> +2). These are not DMG labels.

### 2.2 RandomEncounterSystem (CR/EL generator)

`RandomEncounterSystem.Generate(RandomEncounterRequest)`:

1. APL = `ChallengeRatingUtils.CalculateAPL` and target EL = `GetTargetELForDifficulty` (see [section 4](#4-cr-el-and-difficulty)).
2. Candidates (`BuildCandidates`) are every `NPCDatabase.AllNPCs` entry with a CR that `ChallengeRatingUtils.TryParse` accepts, minus summons (`SummonBase`, `SummonAlias` or `Summoned` tag, or "summon" in the ID). Test NPCs are not excluded, so `xp_pinata_goblin` (CR 15) and `mirror_image_test_goblin` (CR 1/3) are candidates (static), and so are the custom creatures that gained a CR on 2026-12-23 (orc_berserker, ogre_brute, human_cleric and others, CREATURES.md section 1).
3. The environment filter is a substring match (ENC-024). Environment (Any, Forest, Dungeon, Underground, Urban, Swamp, Desert, Mountain) is matched against `Description`, `CreatureTags`, `CreatureType` and `Name`, because `NPCDefinition` has no environment field. The creature type filter compares the MM creature type exactly since 2026-12-23, and the generator offers only types that a creature it may pick has (`RandomEncounterSystem.GetSelectableCreatureTypes`).
4. The four strategies are shuffled and each gets up to 220 attempts (`MaxGenerationAttempts`). The first result within 0.75 EL of the target wins; otherwise the closest result overall.

| Strategy | Count (default, hard cap) | Selection |
|---|---|---|
| SingleBoss | 1 | Any candidate with CR in target EL +/- 2 (any candidate if that band is empty) |
| EliteSquad | 2-4, max 8 | One NPC ID repeated n times, CR within 1 (then 2) of `targetEL - GroupElBonusForCount(n)` |
| Swarm | 5-8, max 15 | One NPC ID repeated n times, CR at most `max(0.5, targetEL - bonus + 0.5)` (fallback `max(1, targetEL - bonus + 1.5)`) |
| MixedGroup | 3-7, max 12 | One leader with CR in [L - 2, L + 1], L = max(1, target EL - 1), then minions with CR at most leader CR - 2 (fallback - 1); minions are independent random picks, so IDs can repeat |

The UI's Min/Max Creatures fields override the defaults within the caps (the minimum is still floored at 2, 5 and 3 respectively; SingleBoss is rejected when Min > 1). The generator ignores creature organization, environment data, alignment and treasure, so mixes are not ecologically plausible. Swarm and MixedGroup routinely have more than 5 creatures; since ENC-001 was fixed (2026-10-08) every one spawns on the grid (section 5).

### 2.3 DMG dungeon tables

The DMG-style random encounter path. Covered in detail in [section 3](#3-dmg-dungeon-table-system). The generator UI preselects the dungeon level equal to APL (clamped to 1-8) and shows a row of level buttons sized by `DungeonEncounterTableManager.MaxLevel`.

### 2.4 Custom Encounter Builder

Lists `NPCDatabase.AllNPCs` minus `IsTestCreature` matches ("_test", "test_", "_drill", "pinata", "target_dummy"). Total creatures are capped at `min(8, NPC slots)` (`MaxTotalCreatures = 8`). It shows a live EL from its own `CalculateEncounterLevel` ([section 4](#4-cr-el-and-difficulty)). It is the only source that gets computed spawn positions (`CustomEncounterBuilderUI.CalculateSpawnPositions`, [section 5](#5-spawning)).

### 2.5 Unwired alternatives

- `QuickSpawnSystem` and `NPCTemplateDatabase` (DMG NPC-by-level templates) are reached only from tests (CRE-020).

## 3. DMG dungeon table system

### 3.1 Files

| File (Assets/Scripts/...) | Role |
|---|---|
| StreamingAssets/dungeon_encounters.csv (under Assets/) | The live table data |
| Encounters/EncounterCSVParser.cs | `ParseCSV` -> `RawEncounterRow` list, `GroupByLevel`, `GetSummary` |
| Encounters/EncounterDescriptionParser.cs | Regex grammar for one description -> `ParsedEncounterDescription` / `ParsedCreatureGroup` |
| Encounters/DiceExpression.cs | Immutable `NdS+M` or fixed count; `Roll()` floors at 1 and uses `UnityEngine.Random` |
| Encounters/DungeonEncounterTableData.cs | `BuildFromCSV`, name resolution, `EstimateEL`, and the hard-coded fallback `BuildAllTables` / `BuildTable1`..`8` |
| Encounters/DungeonEncounterTable.cs, DungeonEncounterTableEntry.cs | One level's d% table (`RollEncounter` uses `DiceRoller.D100`), row type, `CascadeDirection`, `ToEncounterDefinition` |
| Encounters/DungeonEncounterTableManager.cs | Static facade: `LoadTables`, `GenerateRandomEncounter`, cascades, the CSV name map |
| Encounters/EncounterDefinition.cs | `EncounterDefinition` and `EncounterCreatureEntry` (base ID, class/level, template IDs, count or dice) |
| Encounters/DungeonEncounterSpawner.cs | `PrepareEncounter`: clone, class levels, templates, register `spawn_*` IDs |
| UI/Encounter/DungeonEncounterGeneratorUI.cs | Level buttons, roll, preview, Start Combat |

### 3.2 CSV format and content

Header `Dungeon_Level,Roll_Min,Roll_Max,Encounter`. The fourth field is quoted when it contains a comma (3 rows, e.g. `7,36,38,"1 ghost, 5th-level fighter"`). The parser accepts levels 1-20 and d% 1-100, and joins any extra fields back with commas.

| Level | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | Total |
|---|---|---|---|---|---|---|---|---|---|
| Rows | 19 | 25 | 33 | 32 | 38 | 35 | 36 | 35 | 253 |

15 rows are cascades ("Roll on Nth-level table"): levels 2-8 have 01-10 (easier) and 91-100 (harder); level 1 has only 91-100. The level-8 harder row reads "Roll on 8th-level table". That leaves 238 encounter rows with 249 creature groups.

### 3.3 Loading

`DungeonEncounterTableManager.LoadTables` builds the name map once, then reads `Path.Combine(Application.streamingAssetsPath, "dungeon_encounters.csv")` with `File.Exists` / `File.ReadAllLines`. If the file is missing, throws or yields no tables, it uses `DungeonEncounterTableData.BuildAllTables`, whose rows, ranges and counts differ from the CSV (ENC-014). Consequences:

- While the CSV exists, edits to `BuildTable1`..`8` do nothing. Change the CSV and/or the name map.
- `IsCSVLoaded` can be true when the fallback was used (ENC-010).
- The CSV path works only in the Editor and desktop builds (ENC-008).
- There is no per-level fallback. A level absent from the CSV has no table.
- `DungeonEncounterTable.Validate` warns on every load that level 1 lacks an easier cascade (ENC-007). Note that `Validate` sorts `Entries` in place.

### 3.4 Description grammar

`EncounterDescriptionParser.Parse` checks the cascade pattern first, then splits compound rows on `\s+and\s+(?=\d)` (so "1 ettercap and 1d3+1 Medium monstrous spiders" splits but "bugbear" does not). `ParseSingleGroup` tries the patterns in this order; the first match wins.

| # | Pattern | CSV example | Result |
|---|---|---|---|
| 0 | Cascade `Roll on Nth-level table` | `Roll on 3rd-level table` | `IsCascade`, target level (used only for direction) |
| 1 | Dominated NPC | `1 dominated 5th-level human barbarian NPC` | race, class, level, `Notes = "dominated"` |
| 2 | NPC `[count] Nth-level race class NPC[s] [...]` | `1d3 5th-level troglodyte cleric NPCs`; `5th-level lizardfolk druid NPC (with crocodile)` | race, class, level, `Notes = "with crocodile"` |
| 3 | Half-dragon | `1 half-dragon 4th-level fighter` | race "half-dragon", class, level; no such NPC entry or template yet, so the row spawns nothing (ENC-005) |
| 4 | Devils comma `N devils, X` | none in current CSV (the row is `1 hellcat (devil)`) | name X, annotation "devil" |
| 5 | Special comma + class | `1 ghost, 5th-level fighter` | base creature as "race", class, level |
| 6 | Special comma + level | `1 ogre barbarian, 4th level` | base creature, class, level |
| 7 | Standard `count name [(annotation)]` | `1d4+1 Large monstrous centipedes (vermin)` | dice, lowercased name, annotation; `(with X)` goes to `Notes` |
| 8 | Fallback | (none in current CSV, static) | count 1, whole text as name, warning logged |

Static tally of the 249 groups: 238 standard, 6 NPC, 2 special comma + class, 1 special comma + level, 1 dominated, 1 half-dragon.

Annotations are parsed, then dropped when `EncounterCreatureEntry` is built. Tags in the CSV: vermin 14, animal 8, lycanthrope 7, genie 5, ooze 4, devil 4, demon 4, ghoul 3, pyro- or cryo- 2, hag 2, fungus 2, eladrin 2, beholder 2, with crocodile 1, mixed types 1. So "pyro- or cryo-" hydras spawn as plain hydras (ENC-026, ENC-029) and dominated NPCs fight as ordinary enemies (ENC-005). The "(mixed types)" mephits are mixed since 2026-12-23: the name "mephit" is a key of `DungeonEncounterTableData.MixedKinds` (sets of kinds that share a locale, MM p.181), the row carries them in `EncounterCreatureEntry.MixedKindSets`, and `ToEncounterDefinition` picks one set and draws a kind of it for each creature of the rolled count, none twice before the whole set has come up (delegated RAW reading, RULES_COVERAGE 4.1). The one "with" note on an NPC row, "(with crocodile)", is read since batch 15 step 8 (2026-11-30, DC8): `DungeonEncounterTableData.CompanionName` takes the name and `BuildEntryFromParsed` adds a plain `crocodile` entry, one per NPC (`EncounterCreatureEntry.CompanionOfEntry`, read by `DungeonEncounterTableEntry.ToEncounterDefinition`); the companion's bond is CHR-193.

### 3.5 Name resolution

`DungeonEncounterTableData.ResolveCreatureName` (also behind `DungeonEncounterTableManager.ResolveCreatureName`) takes the candidates of `EncounterDescriptionParser.NameCandidates` in order: the name as it is, then its possible singulars ("-ies" to "-y", a final "s" removed, "-es" removed). For each it tries the name map (case-insensitive) and then the ID form (`NormalizeName`: lowercase, spaces and hyphens to "_", apostrophes removed), and keeps the first ID that `NPCDatabase.Contains` (since 2026-12-23).

- **Nothing registered:** it returns null. The row's group is logged at the load (`[EncounterTableData] ... no NPC entry for '...'; it will not spawn`), counted in the "unresolved" summary, and skipped at spawn.
- **Plurals** need no map entry when the singular resolves ("1d3 stirges", "1d3 mummies"). An irregular one does ("violet fungi").
- **NPC rows:** a row whose whole text is a map key spawns that complete sample without added class levels ("5th-level human monk NPC" is `human_monk_5`, the DMG p.118 sample); any other NPC row resolves its race and gets the class levels (section 3.6). "kobold" maps to `kobold_warrior` (batch 15 step 8, MM p.161) and "human" to `human_warrior` (2026-12-23).
- **Generic names** that stand for several kinds (`MixedKinds`: mephit) draw a kind per creature from one set (section 3.4).
- **The map** (`DungeonEncounterTableManager.InitializeTypoCorrections`) has 241 assignments over 222 keys. Four keys are assigned twice with different values and the later one wins ("kobold warrior", "orc warrior", "hobgoblin warrior", "small viper snake"; ENC-009). Six- and eight-headed hydras still map to the 5- and 7-headed ones because no 6/8-head IDs exist (ENC-025, ENC-028). Never add a stand-in: a creature without an entry stays unresolved and filed.

### 3.6 Class levels and templates

For NPC groups, `EncounterCreatureEntry.TemplateClass` / `TemplateLevel` come from the regex. `DungeonEncounterSpawner.BuildSpawnDefinition` clones the base definition, then calls `CreatureClassEngine.ApplyEncounterClassLevel` (which calls `ApplyClassToDefinition` for the missing levels) with `ClassRegistry.GetClass(TemplateClass)` and `EncounterCreatureEntry.Advancement`, and renames the creature "Base Class Level". Points to know:

- `ApplyClassToDefinition` adds class HD, HP and CR; at spawn BAB and base saves are the racial HD by the creature type plus the class levels by the class table (CRE-004, fixed 2026-10-08; MM p.290). Since 2026-10-14 it also sets the ability scores and the maximized Hit Die by `EncounterCreatureEntry.Advancement` (delegated RAW readings, CRE-058, RULES_COVERAGE 4.1): a row labelled "NPC" (`TryParseNpcEntry`, `TryParseDominatedNpc`) is an elite DMG chapter 4 NPC, a half-dragon or comma row (`TryParseHalfDragon`, `TryParseSpecialCommaClass`, `TryParseSpecialCommaLevel`) names an MM sample: a base that is the sample gets nothing added, any other base gets the levels by the MM p.294 rule the samples follow and keeps its alignment; the hard-coded fallback marks its hobgoblin fighter 5 and lizardfolk druid 5 rows elite and its ogre barbarian 4 row a sample, and its human monk 5 and paladin 5 rows spawn `human_monk_5` and `human_paladin_5`, the DMG p.118 samples. A humanoid base with 1 HD or less (goblin, orc, hobgoblin and kobold warriors, human commoner) exchanges its Hit Die for the class (MM p.290, p.310), so "orc barbarian 2" is 2 HD, not warrior 1 plus barbarian 2. A row names the creature's level in the class, so a base that already has levels in that class gets only the missing ones (`CreatureClassEngine.ApplyEncounterClassLevel`). No feats, skills, ability increases, spells or gear come with the class (CRE-058); NPC gear by level (DMG ch.4) is not modelled. Exception since batch 15 step 8 (2026-11-30, ENC-021 fixed): after `UpdateAIForClass`, `NpcSpellLoadoutBuilder.Apply` (`Encounters/Loadouts/`) gives a full casting class its spells on the spawn clone (DR1-DR4, RULES_COVERAGE 4.1): the DMG chapter 4 sample of that class and level (cleric 5, druid 5, sorcerer 5: the three DMG caster rows of levels 1-8), else the class preference order (DC1, `NpcSpellLoadouts.Preference`); the troglodyte cleric takes Evil and Destruction and converts into inflict spells; barred and missing spells are swapped and logged (`[NpcSpellLoadout]`); the sample's consumables go into `BackpackItemIds` (its weapons and armor do not, ENC-037). A definition that already lists spells keeps its own. A Bard or Adept class level still gets no list (no DMG sample and no DC1 order); no DMG table row of levels 1-8 produces one, and the adept order is DC2, a later batch 15 step (CHR-024). An NPC row's companion (the druid's crocodile) is part of its NPC's CR: `NPCDefinition.CompanionOfNpc` keeps it out of the XP award and the EL (delegated RAW reading, RULES_COVERAGE 4.1).
- `ghost` and `vampire` are the MM samples, human fighter 5s under the template (MM p.117, p.250: 5d12 HD, 32 hp, BAB +5, base saves +4/+1/+1), and the DMG p.97 rows "1 ghost, 5th-level fighter" and "1 vampire, 5th-level fighter" (CR 7) name exactly those, so they spawn them unchanged (fixed 2026-10-08 with CRE-004; before, the rows stacked fighter levels on the stat blocks, to about 10 and 12 HD). There are no ghost or vampire templates to put on other bases or class levels (plan item 7), and the vampire's other stats still differ from the MM (CRE-047, tactics/CREATURES_L5-8.md); its old spell lists were deleted in batch 15 step 9 (CRE-030, Q3), since the MM sample casts nothing.
- `UpdateAIForClass` overwrites `AIBehavior` / `AIProfileArchetype` by class: Wizard/Sorcerer -> RangedKiter + Evoker, Cleric -> RangedKiter + Healer, Druid/Bard/Adept -> RangedKiter + Spellcaster, Ranger -> RangedKiter + Ranged, Barbarian -> AggressiveMelee + Berserk, Fighter/Paladin/Warrior/Monk -> AggressiveMelee (+ Humanoid if None/Animal), Rogue -> DefensiveMelee (+ Humanoid).
- Template IDs are added to `AppliedTemplateIds` and applied with `CreatureTemplateRegistry.ApplyTemplatesClone`. The registry knows only skeleton, zombie, werewolf, wererat, wereboar, weretiger, werebear, celestial and fiendish (Character/Templates/CreatureTemplateFramework.cs). An unknown template ID is skipped silently (no CSV row carries one since 2026-12-23). `GameManager.BuildEncounterDefinitionForSpawn` then calls the registry again, which skips the templates already in `BakedTemplateIds`, so each is applied once (CRE-001, fixed 2026-10-14).

### 3.7 Rolling, cascades and the level cap

`GenerateRandomEncounter(dungeonLevel, partyLevel)` clamps the level to `[MinLevel = 1, EffectiveMaxLevel]` (the largest loaded table key), then `RollWithCascade`:

- `DungeonEncounterTable.RollEncounter` rolls d% and finds the row.
- A cascade row moves exactly one level: Easier -> level - 1, Harder -> level + 1, clamped. The number in the CSV text only sets the direction (Easier if it is below the row's level). At the edges the same table is re-rolled.
- It goes on until a creature row comes up, however many cascades come in a row (DMG p.78). `MaxCascadeDepth = 50` only guards against an endless loop: after 50 of them `DrawCreatureRow` draws a creature row of the current table, each by its share of the d%. Real dice never get there (10,000 rolls on each table in `EncounterRowTests`). Until 2026-12-28 the third cascade in a row took the first creature row of the table reached (ENC-007, gameplay loop step 21).
- `GenerateEncounterForRoll(level, roll)` takes the first d% as given; if that is a cascade row, the rolls after it are random.
- `partyLevel` is only logged (ENC-006).

`entry.ToEncounterDefinition()` clones the creature entries and calls `EncounterCreatureEntry.ResolveCount` on each, so dice are rolled once per generated encounter. The definition gets `TargetEL` = the row's EL (always the level of the table the row came from, from `EstimateEL`) and `Environment = "Underground"`. The spawner sees only an int `Count` (floored to 1).

`MaxLevel` and `HardcodedMaxLevel` are both the const 8. Level 9 was implemented and then removed (commit 6008d6f). Re-adding deeper levels needs CSV rows, a new target for the level-8 harder cascade, `MaxLevel` raised (it sizes the UI button arrays), the UI's hard-coded "(1-8)" text, and Phase5IntegrationTests fixed (it still asserts 9 levels, ENC-007).

### 3.8 Preparing the spawn

`DungeonEncounterSpawner.PrepareEncounter` (DungeonEncounterSpawner.cs:73) calls `NPCDatabase.Get(BaseCreatureId)` per entry. A missing ID adds a warning and skips the whole group. Each copy gets a temporary ID, `spawn_{baseId}_{counter}` or `spawn_{baseId}_{class}_{level}_{counter}`, "#n" appended to its name when there are several, and is registered with `NPCDatabase.RegisterExternal`. `SpawnResult.IsValid` needs at least one creature. If none resolves, `EncounterSelectionUI.StartFromTables` logs an error and reopens the selection panel, which says that the game lacks that encounter's creature (level 6, d% 53-54, ENC-005). A partly resolved row starts with fewer creatures and no message to the player. The entries are needed only until the enemies stand on the field: `StartFromTables` and `GameManager.StartDungeonEncounterFromResult` call `CleanupSpawnEntries` right after that, so no list of creatures (custom builder, random generator, forms of Wild Shape and Alter Self) ever shows one (ENC-004, closed 2026-12-28; they used to stay for the session).

**Held encounters** (gameplay loop step 22, 2026-12-28; `Campaign/Day/`). A campaign's fight day is rolled whole and ahead of time: `FightDayRoller.Roll(number, partyLevel)` gives a `FightDay` (its place is `CampaignState.NextDay`) with three `HeldEncounter`s, four from party level 3 on, from the table of the party's level (`PartyLevel`: the average, rounded down). A campaign rolls its first day when the party is ready and each later one as the day off before it begins (step 24, section 1).

- A held encounter keeps the `EncounterDefinition` with its counts and kinds rolled and `CountExpression` removed, not the stat blocks. Preparing it rolls no die, so it gives the same creatures each time; `FightDayTests` prepares every row twice and compares field by field. **A change that lets `PrepareEncounter` roll something breaks this promise:** roll it in `ToEncounterDefinition` instead, as the mixed kinds are.
- What is still rolled when the creatures are placed, a wand's charges, is fixed by `SpawnSeed`: place them inside `HeldEncounter.WithSpawnDice`.
- `Roll` prepares each encounter once and rolls again when a creature is missing (the half-dragon row, ENC-005).
- Who waits there is answered by `HeldEncounterTruth.Look` alone, which takes its spawn entries out of `NPCDatabase` at once. `Definition.Name` is the table row's text, with the row's dice in it, and naming a hydra of six heads where five come (ENC-025): never show it. A screen reads `Known`, which is empty so far.

## 4. CR, EL and difficulty

### 4.1 What the DMG does

DMG ch.3 ("Encounter Level"): a single creature's EL equals its CR; each doubling of the number of same-CR creatures adds 2 to the EL (two = CR + 2, four = CR + 4); mixed groups are combined by equivalent value. An encounter whose EL equals the party level is a challenging one, expected to use roughly a fifth of the party's resources, and the DMG recommends a mix of easier and harder encounters. The party's level is the plain average of its members' levels, whatever their number (DMG p.48, re-read 2026-12-28; the code's shift by size is ENC-035). Check the exact tables and thresholds in DMG ch.3 before encoding them; the rest was not re-checked for this doc.

### 4.2 What the code does

There are five EL calculations, and they disagree (ENC-013, CRE-027 for the CR parsers); the party's level is rounded in one place since gameplay loop step 22 (APL, below the table):

| Function | Used for | Formula |
|---|---|---|
| `ChallengeRatingUtils.GetELForSameCrGroup` / `CalculateEncounterEL` (NPCDatabase.cs) | RandomEncounterSystem `ActualEL` | Same CR: CR + 1 + ceil(log2 n) (2 -> +2, 3-4 -> +3, 5-8 -> +4, 9-16 -> +5). Mixed: sum `GetXpForCr`, then the smallest table CR whose value is at least the sum |
| `RandomEncounterSystem.GroupElBonusForCount` | Choosing CR bands per strategy | 1 + ceil(log2 n) |
| `CustomEncounterBuilderUI.CalculateEncounterLevel` | Builder EL display | Same step table per CR group (17+ -> +6), then, from the highest group down, +1 for each group within 1 EL of the running total, +0.5 within 2, nothing beyond |
| `EncounterService.CalculateEncounterLevel` (static) | Treasure EL | Highest CR + 2 * floor(log2 n) over the enemies defeated in this fight, each with the rating its XP award uses (`ExperienceCalculator.GetChallengeRating`); an NPC's companion is left out |
| `DungeonEncounterTableData.EstimateEL` | DMG table display | The dungeon level |

Deviations from the DMG: the 1 + ceil(log2 n) rule gives four creatures CR + 3 instead of + 4 and eight creatures CR + 4 instead of + 6, so large groups are under-rated. The treasure formula applies the count bonus to the highest CR, so one CR 7 leader with eight CR 1/2 minions is rated EL 13.

`ChallengeRatingUtils.CrToXp` is commented as the "DMG 3.5e XP table" but is not a DMG table (not re-checked against the book; it does not match the DMG ch.2 XP award table at any character level). It maps CR 1-3 to 300/600/900 and CR 4-20 to 1,200, 1,600, 2,400, 3,200, 4,800 ... 307,200 (doubling every two CRs), with fractions 1/10 to 1/2 at 15-150. It feeds the mixed-group EL above, the generator's "Total XP" line, preset-card tiers and the session XP statistic. It does not affect XP awards.

APL: one function rounds the party's level, `FightDayRoller.PartyLevel`: the average, rounded down (PHB p.304; ENC-067, gameplay loop step 22, 2026-12-28; before, the skirmish rounded to the nearest). `ChallengeRatingUtils.CalculateAPL` takes it, subtracts 1 for fewer than 4 PCs and adds 1 for more than 6 (ENC-035). `ExperienceCalculator` uses no APL since CHR-004 (2026-10-14): XP is looked up per character level. `EncounterService.CalculateAPL` (floor) has no callers. `GameManager.GetCurrentPartyAverageLevel` (the same level without the shift by size) is passed to `EncounterSelectionUI.Open`, which only uses it to fill default party levels and then replaces it with `ChallengeRatingUtils.CalculateAPL`. The party's size there is the number of characters with stats, so an empty slot does not count (CORE-046, 2026-12-28; before, it was always 4).

### 4.3 Difficulty bands

`RandomEncounterDifficulty` sets target EL = APL + offset, minimum 1: Easy -1, Average 0, Challenging +1, Hard +2, Epic +3. The generator UI defaults to Challenging, which is APL + 1, while the DMG calls EL = party level challenging. Nothing tracks the mix of difficulties across a session, and party resources (spells, HP) do not influence generation.

## 5. Spawning

`GameManager.SetupEnemyEncounter` (GameManager.NPCSetup.cs:128) handles every source:

- **Enemy pool.** `SceneBootstrap.CreateCharacters` makes 15 enemy controllers once through `GameManager.CreateNPCPoolSlot`; `SetupEnemyEncounter` first calls `EnsureNPCPoolSize`, which removes any entry that is not a pool slot (such as a leftover Lion's Shield lion, CRE-005) and adds slots until every ID has one, so no creature is dropped (ENC-001, fixed 2026-10-08). Unused slots are deactivated, and every slot's grid occupancy is cleared before placement. Only 3 NPC stat panels exist (SceneBootstrap.cs:174), so the 4th and later enemy shows only in the hover tooltip (ENC-023). The slots are created as `CharacterTeam.Enemy`, so every spawned creature is hostile unless a test-scenario override (`ApplyScenarioSpawnOverrides`, e.g. the celestial/fiendish template tests) moves it to the player's team.
- **Definition.** `NPCDatabase.Get(id)` -> `BuildEncounterDefinitionForSpawn` (template application, once per template since CRE-001) -> `InitializeNPCFromDefinition` (the definition's alignment, set on every entry since the CRE-056 data fix of 2026-10-14; BAB and base saves from racial HD plus class levels, CRE-004; MainHand, OffHand and Ranged gear, ITM-004). An unknown ID deactivates the slot and skips the AI-behavior entry, which shifts `_npcAIBehaviors` against `NPCs` (AI-015).
- **Position.** The preferred square, first match wins: a test-scenario rule or array; custom positions (a negative one means none, which the scenario harness uses for game-placed actors). Every path then goes through `GameManager.TryResolveSpawnSquare` and `EncounterSpawnPlacement` (Encounters/EncounterSpawnPlacement.cs, ENC-001): a preferred square is kept when the creature's whole footprint fits there on the grid on squares free by the grid's own rule (`SquareGrid.CanPlaceCreature`, as for movement and summons; dead creatures hold no square, and a hidden party slot holds none since `SetPCActiveState` clears it), otherwise the nearest square that fits is taken. Creatures without a preferred square take `EncounterSpawnPlacement.DefaultFormation` in order (the old five cells (16,6), (14,10), (16,14), (13,8), (13,12)), then spread out from (15,10) with one free square around each while there is room, then pack. Deterministic, no dice. A creature that fits nowhere is not spawned (logged as an error). 16 of the 238 CSV encounter rows can roll more than 5 creatures (largest: 13, "1d3+1 ghasts (ghoul) and 2d4+1 ghouls"; static); twenty goblins all land on the enemy half (x 11-19).
- **Size.** A creature's footprint extends +x/+y from its base cell (`SquareGrid.GetOccupiedSquares`; `SizeCategory.GetSpaceWidthSquares`, PHB p.149 Table 8-4). The placement checks bounds and overlap for the whole footprint. `CustomEncounterBuilderUI.CalculateSpawnPositions` still picks random size-blind cells with x 11-18 and y 2-18, at least 2 squares apart (relaxed if it runs out); the placement moves any that do not fit.
- **Distance.** PCs start at (3,6), (3,9), (3,12), (3,15). Each of the five default enemy cells is 10-13 squares (50-65 ft) from the nearest PC, and the spread-out cells for larger groups are 8-16 squares away, so every encounter starts at about the same range. No encounter-distance roll (CMB-028); everyone is flat-footed until its first turn (PHB p.137, since 2026-10-14). Since combat basics step 22b (2026-12-20) this layout is where the two groups meet (R9, D6): awareness is decided by hearing at the start, each creature's Listen against each opponent's Move Silently (every creature with an Intelligence score moves quietly, D7) + 1 per 10 ft between their starting spaces, so the 50-65 ft range adds +5 or +6 to every DC (`EncounterAwareness.Decide`, one log line per creature); since combat basics step 22c (2026-12-20) the result decides the surprise round (round 0), which runs when some but not all of the combatants that can act are aware. Since batch 17 step 10 (2026-12-25) the senses count at the same distances: scent and tremorsense give awareness without a check, and Spot (-1 per 10 ft) finds creatures that wait and decides who is seen (`HidingRules`).
- **AI.** Each NPC gets the `AIBehavior` and `AIProfileArchetype` from its definition (adjusted by `UpdateAIForClass` for DMG class-leveled spawns). There is no encounter-level AI: no group roles, leader/minion coordination, morale or retreat (AI-010), surrender or parley. How behaviours and archetypes become turn routines is in [AI.md](AI.md#6-profiles-and-archetypes); morale is in [AI.md](AI.md#89-morale-and-fleeing).
- **Tokens.** `IconLoader.DetermineMonsterType(def.Name)` keyword match, otherwise a tinted generic sprite.

## 6. After the fight: treasure, loot and XP

### 6.1 Treasure

`GameManager.GeneratePostCombatTreasure` (_Core/GameManager.TreasureGeneration.cs) runs once per victory:

1. Take the enemies defeated in this fight, `GetDefeatedEnemiesForXP()`, the list of the XP award ([section 6.2](#62-xp)): dead, dying, knocked out, asleep, petrified, or charmed or controlled by the party; no summoned creature and no pool slot left over from an earlier fight (ENC-042, fixed 2026-12-23). Both victory routes capture it before the loot step, `OnCombatEnded` before it clears the conditions.
2. EL = `EncounterService.CalculateEncounterLevel(enemies)`, clamped to 1-20 ([section 4.2](#42-what-the-code-does)).
3. `DND35e.Treasure.TreasureGenerator.Generate(el)` rolls coins, goods (gems/art) and items from `TreasureData.Table3_5` (EL 1-20, DMG ch.3 Table 3-5 and sub-tables).
4. `RollSpoils` (`_Core/GameManager.PostFight.cs`) adds coins to party gold automatically, converts gems, art, mundane and magic results to `ItemData` with Appraise checks (`TreasureItemConverter.ConvertAll`), and puts them into the loot list, which `LootCollectionUI` shows, together with the carried items of the same defeated enemies (not of a petrified one, whose gear is stone, PHB p.232; RULES_COVERAGE 4.1) and ground items.

Deviations: every encounter gets full Table 3-5 treasure, including animals and vermin that have no treasure in the MM, and nothing doubles it for "double standard" creatures. The enemies' own gear is looted on top and `monsterGearGP` is not passed, so the DMG rule that NPC gear counts against the encounter's treasure is not applied. Generated items are sell-only placeholders (ITM-016). There is no wealth-by-level check (DMG ch.5 character wealth by level).

### 6.2 XP

`AwardExperience` (`_Core/GameManager.PostFight.cs`) -> `ExperienceCalculator.CalculateXPForCombat(fighters, defeatedEnemies)`:

- Defeated enemies are those `RegisterDefeatedEnemyForXP` recorded: team Enemy, not summoned (`CharacterController.WasSummoned`, set by every summon registration path; DMG p.37: a creature an enemy summons is part of that enemy's CR), out of the fight (`CombatEndRules.IsOutOfFight`: dead, dying, unconscious, petrified or asleep, whatever regeneration it has); at a victory, also a hostile creature charmed or controlled by the party (CORE-038, owner interpretation 2026-10-11). Other enemies give nothing.
- The party is `PostFightContext.Fighters`, taken when the fight starts by `GameManager.GetPartyForXP()` (gameplay loop step 5, 2026-12-27; before that it was asked after the loot): every PC whose GameObject is active (`IsActiveCombatant` checks `activeInHierarchy` and `Stats`, not HP). A PC that dies in the fight stays active until it is over, so he counts toward the split. In a campaign his share is held until he lives again (`Fallen.HeldXp`, DMG p.41), and whoever was dead before the fight or stayed behind is hidden and has no share (DMG p.37; gameplay loop step 33, 2027-01-01). In the skirmish he receives it at once, for the rest right after the XP raises him (CORE-015).
- Per character (DMG p.37 steps 1-6, CHR-004 fixed 2026-10-14): `ExperienceCalculator.PreviewXPForCombat` looks up every defeated creature on Table 2-6 (`GetBaseXPAward`, DMG p.38) at that character's own level (`GetAwardLevel`, `EffectiveCharacterLevel`), with CR (fallback: level) below 1 as that fraction of the CR 1 award and above 20 as double the award two CRs lower, sums the awards and divides by the party size, rounding down once (PHB p.304). A 5th-level character earns 1,500 for a CR 5 creature, a 1st-level one 300 for CR 1. The table's blank cells (8 or more CRs apart) follow the delegated RAW reading of 2026-10-14 (DMG p.38-40; RULES_COVERAGE 4.1): 0 below, with no row-minimum floor, and above, each creature capped at the award for a CR 7 above the row's level; the DMG p.39 minimum and maximum fill only blank cells, so an encounter's awards are summed with no clamp. `CalculateXPForCombat` then awards each share through `CharacterStats.AddExperience` (the multiclass penalty, PHB p.60, since 2026-12-28; one level per award, PHB p.58, since 2026-12-27). `CombatEndXPUI` lists each character's level, base total and share. Verified in Play mode 2026-10-14 by scenarios `rules/xp-award-by-level` and `rules/xp-no-enemy-summons`; the XP panel itself was not.
- `ExperienceCalculator.GetXPForLevel` is the PHB level table (n(n-1)/2 x 1,000).
- `EncounterService` has its own `AwardXP` and defeated-enemy tracking that nothing calls (CORE-023).

### 6.3 Then

`RestorePartyAfterCombat` (automatic full rest that also revives dead PCs, CORE-015; in a campaign after the last fight of a day only, before that `LeaveFieldWithoutRest`) -> `EndPostFight` (the reset) -> the encounter list or the campaign's next stage. The between-battle loop is covered in [PARTY_MANAGEMENT.md](PARTY_MANAGEMENT.md).

## 7. Content coverage

Counted by `Tests.Encounters.EncounterRowTests` (2026-12-23), which prepares every non-cascade row of the live tables through `DungeonEncounterSpawner` and fails when a row spawns too few creatures or names an unknown one.

| Measure | Count |
|---|---|
| Encounter rows (non-cascade) | 238 |
| Rows whose every group resolves to an existing ID | 237 |
| Rows that spawn only some groups | 0 |
| Rows that spawn nothing (selection panel reopens) | 1 |
| Rows that spawn another variant than the row names | 4, all hydras (ENC-025, ENC-026, ENC-028, ENC-029) |

The one row that spawns nothing is "1 half-dragon 4th-level fighter" (level 6, d% 53-54): the sample has no NPC entry (ENC-005, CRE-069), so that fight does not start and the player chooses again. Until 2026-12-23 28 rows spawned nothing and 6 lost a group, nearly all because a plural name was missing from the map, and 6 vermin and zombie plurals gave a weaker or wrong creature.

How many monsters the database holds is known only at runtime (CRE-025): read the "[NPCDatabase] Initialized with N NPC types." log line.

## 8. DMG coverage

| DMG/PHB/MM rule | Status | Notes |
|---|---|---|
| Dungeon random encounter tables by dungeon level (DMG ch.3) | Partial | Levels 1-8 transcribed (253 rows); deeper levels missing; every row spawns its creatures since 2026-12-23 but the half-dragon fighter (ENC-005), and four hydra rows give a neighbouring plain hydra (ENC-025, ENC-026, ENC-028, ENC-029; section 7) |
| Easier/harder cascades between level tables | Implemented | Always one level, rolled on until a creature row comes up (section 3.7); at the ends the same table is rolled again, which is wrong only for the way from table 8 to 9 (ENC-007) |
| Wilderness and terrain encounter rules (DMG ch.3) | Missing | Only a text-substring "environment" filter in RandomEncounterSystem; no terrain on the map |
| Wandering monster checks (DMG ch.3) | Missing | No time, travel or rest interruption; the player picks every encounter |
| Encounter distance and noticing the enemy (DMG ch.3; Spot/Listen, PHB ch.4) | Missing | Fixed 50-65 ft start; no distance roll |
| Surprise and awareness (PHB ch.8) | Partial | Flat-footed until each combatant's first turn (2026-10-14); awareness by hearing at the battle start (Listen against Move Silently, combat basics step 22b, 2026-12-20), shared within a side (step 22d, 2026-12-21, the owner's decision: a creature that heard warns its whole side, the unconscious excepted); a surprise round (round 0) when some but not all are aware (combat basics step 22c, 2026-12-20: the aware act with one move or standard action, every combatant is flat-footed until its first turn, the unaware roll initiative after it, PHB p.133, p.137); scent, tremorsense and Spot for creatures that wait (cube, gray ooze, gargoyle, cloaker, darkmantle) also give awareness since batch 17 step 10 (2026-12-25); no encounter distance (CMB-028) |
| EL from multiple creatures (DMG ch.3) | Partial | Five formulas, none matching the doubling rule for large groups (ENC-013) |
| Party level and difficulty bands (DMG ch.3) | Partial | APL with size adjustment; difficulty offsets -1..+3; no session difficulty mix |
| XP awards (DMG ch.2) | Partial | Table 2-6 by each character's level and CR since 2026-10-14; blank cells by the delegated RAW reading of 2026-10-14; only creatures dropped or controlled by the party count, never an enemy's summons (DMG p.37); one level per award since 2026-12-27 (PHB p.58) |
| Treasure per encounter by EL (DMG ch.3 Table 3-5) | Partial | Rolled every encounter; EL formula inflated; MM treasure ratings and NPC gear offset ignored; items are placeholders (ITM-016) |
| Wealth by level (DMG ch.5) | Missing | No check or correction |
| NPC encounters with class levels (DMG ch.4) | Partial | Class HD, HP, CR, BAB and saves (CRE-004 done 2026-10-08); since 2026-10-14 rows labelled "NPC" are elite (elite array as the DMG chapter 4 class tables arrange it, racial adjustments, maximum first Hit Die; delegated RAW readings, CRE-058) and rows naming an MM sample follow it (CRE-058); no class feats, skills or gear (CRE-058); spells for the full casting classes since batch 15 step 8 (the DMG samples, ENC-021 fixed; the sample's consumables only, ENC-037); the ogre barbarian row is not the MM sample (CRE-069); the bases are the races' 1st-level warriors (kobold `kobold_warrior`, human `human_warrior`); DMG NPC templates unwired (CRE-020); no NPC gear by level |
| Monster templates in encounters (MM) | Partial | 9 registered templates, each applied once (CRE-001 fixed 2026-10-14); half-dragon, ghost and vampire templates missing; undead applied before inherited templates (CRE-064) |
| Monster advancement by HD/size (MM) | Missing | No advancement code |
| Creature organization and numbers (MM) | Missing | RandomEncounterSystem ignores organization; the DMG tables carry their own counts |
| Dominated creatures and companions in table rows | Partial | The NPC row's "(with crocodile)" spawns a plain crocodile per druid since batch 15 step 8 (no companion bond, CHR-193); "dominated" and other notes parsed, then dropped (ENC-005) |
| Alignment of spawned monsters (MM) | Mostly | Copied at spawn since 2026-10-08 (CRE-002); every definition sets its MM alignment since 2026-10-14 (CRE-056 data fix), which every individual takes; class NPCs from DMG rows take their race's (a human its class's typical one, PHB p.104 Table 6-1), never a Table 4-7 roll (delegated RAW readings 2026-10-14, RULES_COVERAGE 4.1) |
| Morale, fleeing, surrender | Missing | No morale model (AI-010) |
| Story and ad hoc XP awards (DMG ch.2) | Missing | Only defeated-enemy XP |

### 8.1 DMG wandering-monster check (rules summary)

This is a summary of the rules as written (DMG ch.3, with Spot and Listen from PHB ch.4 and surprise from PHB ch.8), not a description of the code. It was not re-checked against the book; confirm the per-area chances, intervals and distance dice in DMG ch.3 before encoding them.

- **The check.** At fixed intervals of game time (for example while the party explores, travels or rests) the DM rolls d% against a chance that depends on the area. Busy or dangerous areas get a higher chance or more frequent checks; quiet or civilized areas fewer. On a hit, the DM rolls on the area's encounter table (in a dungeon, the table for that dungeon level; outdoors, the terrain's table).
- **Encounter distance.** Each terrain type in DMG ch.3 gives a dice formula for the distance at which an encounter begins; dense cover (thick forest, marsh) gives short distances and open ground (plains, desert) long ones. In a dungeon, line of sight, light and walls limit the distance.
- **Noticing and surprise.** Each side makes Spot checks (sight; -1 per 10 ft of distance) and Listen checks (sound) to notice the other, opposed by Hide and Move Silently when the other side is trying to stay unnoticed. Combatants who are aware of their foes act in a surprise round; those who are not are flat-footed until they first act.

### 8.2 Entry points for a wandering-monster feature

What a feature that interrupts a rest or a journey with an encounter would call today. All verified by reading code.

| Step | Code | Notes |
|---|---|---|
| Roll an encounter | `DungeonEncounterTableManager.GenerateRandomEncounter(dungeonLevel, partyLevel)` (static, returns `EncounterDefinition`), or `RandomEncounterSystem.Generate` | Same paths as the manual sources (section 2) |
| Prepare and place it | `DungeonEncounterSpawner.PrepareEncounter`, then `GameManager.StartDungeonEncounterFromResult(SpawnResult)` (public, Encounters/GameManager.DungeonEncounters.cs) | What a campaign's held fight uses (`StartHeldFight`, section 1). It calls `ApplyRandomEncounter(ids, null)` and takes the `spawn_*` entries out of `NPCDatabase` again. It answers false, and places nobody, when there is no creature. It does not open the pre-combat hub and does not start combat |
| Load enemies | `GameManager.ApplyRandomEncounter(ids, generated)` (private, GameManager.cs:1544) | Answers false with an error, and changes nothing, when no ID is registered (ENC-005, since 2026-12-28; three goblinoids used to be put in their place). Else clears every test flag, calls `RestoreStandardPartyLayout` (GameManager.TestConfigs.cs:1893), then `SetupEnemyEncounter`, `SetupNPCIcons` and `UpdateAllStatsUI`. `RestoreStandardPartyLayout` shows the slots of PC1-PC4 that hold a member of the party, and their panels, and hides the others; it does not move them |
| Pre-combat hub | `OpenPreCombatHubPhase` (private, GameManager.cs:1253) | Opened by the `onStartRandomEncounter` callback in `PromptEncounterSelection` right after `ApplyRandomEncounter`, not by `ApplyRandomEncounter` itself; when that answers false, the callback opens the encounter list again with the reason instead. It unlocks the stash and offers the store, spell preparation and crafting, which is wrong for an ambush during a rest |
| Start combat | `ForceStartEncounterFromPreCombat` (private, GameManager.cs:1601; closes the hub UIs, locks the stash, calls `StartCombat`) or public `StartCombat()` (GameManager.cs:3550) | `StartEncounterFromPreCombat` adds the unprepared-caster warning |

Things that are wrong for an interrupted rest and need changing, not just calling:

- The rest itself is `RestorePartyAfterCombat` (`_Core/GameManager.Rest.cs`): an all-at-once full rest (CORE-015) that also moves the PCs back to the start squares (3,6), (3,9), (3,12), (3,15). It runs before the next encounter is chosen, in a campaign once a day before the day off, so there is no partly rested state to interrupt. A wandering-monster check needs the rest split into time steps, with the check between steps and the PCs left where they are.
- Enemies use the fixed default layout of `EncounterSpawnPlacement` (section 5), so there is no encounter distance; awareness is decided by hearing at that layout (combat basics step 22b) and shared within each side (step 22d, 2026-12-21), and a battle with some but not all aware, in practice one side heard by the other and not hearing it, opens with a surprise round (step 22c); scent, tremorsense and creatures that wait count since batch 17 step 10 (2026-12-25), and in cover or dim light Hide against Spot decides who is seen when the fight begins.
- `ApplyRandomEncounter` re-activates all four PCs, which overrides any party layout set before it.

## 9. Gaps and backlog toward DMG fidelity

Ordered by value for the "random DMG encounters" game mode. Each item names the code it touches.

1. **Make every CSV row spawn.** Done 2026-12-23 but for the half-dragon fighter (level 6, d% 53-54, ENC-005); `EncounterRowTests` holds it. Left: the six- and eight-headed hydras and the pyro- and cryohydras, which spawn a neighbouring plain hydra (ENC-025, ENC-026, ENC-028, ENC-029), and the name map as checked data (ENC-009).
2. **Encounter distance and stat panels.** Done 2026-10-08 (ENC-001): every spawn path places every creature, whatever its size, on free grid squares, and the enemy pool grows with the encounter. Left: a DMG encounter distance in place of the fixed layout (section 8), and enemy stat panels for more than three enemies (ENC-023).
3. **One CR/EL/APL module.** Consolidate into `ChallengeRatingUtils` with the DMG doubling rule and a DMG mixed-group method, and use it for the generator, the custom builder, DMG table rows (replace `EstimateEL`) and treasure (ENC-013, ENC-006).
4. **DMG XP.** Awards are indexed by each character's level and CR since 2026-10-14 (CHR-004; the blank cells by the delegated RAW reading of 2026-10-14). Award XP for enemies defeated by any means (fled, surrendered, captured) once morale exists (DMG p.36-37). Each award gives one level at most since 2026-12-27 (PHB p.58).
5. **Treasure by the book.** Add a treasure rating to `NPCDefinition` (none / standard / double / triple), scale or skip Table 3-5 by it, pass the defeated NPCs' gear value as `monsterGearGP`, and turn generated items into real items (ITM-016).
6. **NPC rows.** The races map to existing NPC IDs ("kobold" to `kobold_warrior`, "human" to `human_warrior` since 2026-12-23). Give class levels their feats, skills and spells (CRE-058; BAB and saves done, CRE-004; elite scores and Hit Dice for "NPC" rows done 2026-10-14); register the MM samples the rows name (ogre barbarian, half-dragon fighter; CRE-069); give NPCs gear by level (DMG ch.4); consider wiring `QuickSpawnSystem` (CRE-020).
7. **Templates in rows.** Add half-dragon, ghost and vampire templates to `CreatureTemplateRegistry`, warn on unknown template IDs, and apply them to the class-leveled base instead of stacking class levels on monster stat blocks (ENC-005).
8. **Use the parsed notes.** Spawn "(with X)" companions of non-NPC groups (the NPC row's crocodile spawns since batch 15 step 8), put the "dominated" NPC under its taskmaster's domination (ENC-005), honour "(pyro- or cryo-)" (ENC-026, ENC-029); "(mixed types)" is done (2026-12-23).
9. **Deeper dungeon levels.** Transcribe the remaining DMG dungeon tables, retarget the level-8 harder cascade, raise `MaxLevel` and drive the UI from `EffectiveMaxLevel` (ENC-007).
10. **Encounter context.** Encounter distance by terrain (CMB-028); scent, tremorsense and Spot at the start are built (batch 17 step 10, 2026-12-25); the Listen awareness step (step 22b) and the surprise round (step 22c) are built (2026-12-20), and awareness is shared within a side (step 22d, 2026-12-21). Terrain-aware maps belong to the grid work.
11. **Campaign-style generation.** A dungeon/wilderness session that rolls wandering-monster checks during travel and rest ([section 8.1](#81-dmg-wandering-monster-check-rules-summary), entry points in [section 8.2](#82-entry-points-for-a-wandering-monster-feature)), chooses the table by dungeon level or terrain, and tracks the session's difficulty mix. A campaign has its fights rolled by the day since gameplay loop step 24 (section 1); the automatic full rest is still there (CORE-015).
12. **Monster data needed by generation.** Environment, organization and advancement fields on `NPCDefinition`, so the CR/EL generator can filter by terrain and build MM-style groups.
13. **Encounter-level AI.** Group tactics, leaders, morale and retreat. Current limits, known issues and options are in [AI.md](AI.md) (sections 10 and 13).
14. **Clean-up.** Remove the example classes and dead helpers (ENC-016 to ENC-019); load the CSV through a TextAsset or `UnityWebRequest` (ENC-008); exclude test NPCs from RandomEncounterSystem candidates.

## 10. Testing hooks

- Assets/Scripts/Tests/Encounters/Phase5IntegrationTests.cs: static `RunAll()`; no code calls it, but `StaticSuiteRunner` finds it by reflection (a type named `*Tests` with a static `RunAll`) and runs it with the other static suites (`tools/tests/static-suites.json`, known failures ENC-007 and ENC-022). Covers CSV load, parser patterns, dice and cascades. Stale: asserts 9 levels (ENC-007), and its bulk check only tests for non-null definitions (ENC-011).
- Assets/Scripts/Tests/Character/RandomEncounterSystemTests.cs: APL, same-CR and mixed-CR EL, difficulty offsets, generation sweeps.
- Assets/Scripts/Tests/Encounters/EncounterSpawnPlacementTests.cs (pure placement of every creature's footprint, ENC-001), EncounterPoolTests.cs (the enemy pool grows with the encounter; Play pass) and PostCombatTreasureTests.cs (the treasure, loot and XP statistic count this fight's defeated enemies only, ENC-042; Play pass). BetweenFightsTests.cs checks the rest after a fight value by value (gameplay loop step 2; Play pass).
- Assets/Scripts/Tests/Encounters/EncounterRowTests.cs: every non-cascade CSV row of levels 1-8 spawns what it names (section 7), and cascades are rolled on (section 3.7); the scenarios `rules/dmg-row-*` (Catalog/EncounterRowScenarios.cs) spawn three of them in a real fight.
- Assets/Scripts/Tests/Character/ExperienceCalculatorTests.cs and Assets/Scripts/Tests/Inventory/PostCombatLootCollectionTests.cs cover the post-combat side.
- In Play mode, roll DMG tables and watch for `[DungeonEncounterSpawner]` "not found in NPCDatabase" warnings and `[EncounterTableData]` load warnings (the half-dragon row gives the only one). How to run the suites is in [../TESTING.md](../TESTING.md); compile-check with `bash tools/compile_check.sh`.
