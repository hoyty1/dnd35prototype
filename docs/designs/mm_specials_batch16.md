# Batch 16: MM specials as data

> Status (2026-11-30): plan written; nothing built. The queue `_work/queue_b16_workflow.js` is written and waits for the owner to launch it. It runs after batch 15 (closed 2026-11-30 by its follow-up regression on 6e0f9658). This was a read-only design pass on master f086a985. Five mappers covered spell-like infrastructure, spell-like creatures, gaze, aura and stench, breath, and flight. Each read the code and the MM, PHB and DMG pages it cites, and the plan was written from their reports. Nothing here was compiled, run or verified in Play mode. Anchor on member names, not line numbers. Paths are under `Assets/Scripts/` unless they start with `docs/`.

Books are cited by printed page (pdf page = printed + 1) and never quoted. Where a mapper read a page from a two-column extraction it could not trust, the plan says "verify at step"; that step re-reads the page before it builds.

## Summary

Batch 16 turns the Monster Manual special abilities that the levels 1-8 encounters use into data with one rule each. PCs and NPCs use the same rules. The batch takes the outline under "Batch 16" in `docs/designs/action_catalog_batch13.md` ("Not in scope") and re-scopes it to the code as it stands.

Five results:

1. **Breath weapons for every breather.** One executor runs every breath mode: damage, a failed-save effect (petrification, sleep, slow, paralysis, weakness, repulsion, penalties) or both. Every AI routine weighs a ready breath against its attacks on the batch 14/15 expected-hit-point scale. The gorgon, behir, digester, mephits and metallic dragons breathe (AI-033, AI-008, CRE-077, CRE-017 breath half).
2. **Gaze, stench and sight auras with their RAW timing.** A gaze is tested at the start of each looker's own turn, through a looking test. Both sides can avert or shut their eyes, and the gazer can actively gaze as a standard action (CRE-076). Stench sickens living creatures, with 24-hour immunity after a save (CRE-031). The CRE-079 auras get their own triggers and effects.
3. **Spell-like abilities as a cast source.** A new `CastSourceKind.SpellLike` runs through the one cast core. It has no components, no arcane spell failure, no counterspell and no slot, but it provokes, can be disrupted, and is subject to spell resistance and dispel (PHB p.180, MM p.315). The PC menu, the AI chooser and the in-scope creatures' MM lists use it, the dragons included (CRE-015, CRE-017 spell-like half, SPL-114).
4. **Flight as a movement mode.** Fly speed and maneuverability are data, and a flier is free of difficult terrain and ground effects (PHB p.148). Minimum forward speed and hovering follow DMG p.20 on the 2D grid. There is no altitude (GRID-027; owner question Q1).
5. **A specials soak.** `soak/dmg-specials` forces the levels 4-8 rows that carry these abilities, so each step measures its own effect. Batch 15's caster soak did the same for casters.

**Re-scoped from the outline:**
- **AI-032 is closed.** Batch 12 step 6 built `CharacterController.TickTurnCooldowns`, called at every combatant's turn start (`GameManager.TurnStart.cs`), and no AI-032 entry remains.
- **The couatl, the spirit naga and the lich are outside the levels 1-8 tables** (none is in `_work/creature_scope.json`; CR 10, 9 and 13). Their data is the last, first-to-cut step (Q2).
- **CRE-079 is added** (the allip, cloaker, shadow mastiff, mummy and krenshar auras), as a cut-line step. Its own fix names "batch 16 or 18 with the gaze rules", and four of its creatures are in scope with two rows each.

There are 15 steps: 13 build steps and two full regressions (steps 9 and 15).
- **Steps 1-8 build the soak, flight, breath, gaze and stench.**
- **Step 9 is the midpoint regression.** It is never cut.
- **Steps 10-12 build spell-like abilities:** the core, the AI, then the creatures.
- **Steps 13-14 are the cut-line steps:** the CRE-079 auras, then the out-of-scope creatures.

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

  Several lists differ from the MM (quasit, annis, dretch, yuan-ti pureblood). Spells missing from `SpellDatabase`: suggestion and deeper darkness (SPL-346), faerie fire, misdirection, gaseous form, speak with animals, tongues, pass without trace, water breathing, ethereal jaunt, greater teleport, create food and water, chill metal, soften earth and stone.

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
  - mephits (MM p.181-184): per kind; the recharge and the penalty effects are verified at step 4.
- **R7. Gaze** (MM p.309-310).
  - Each opponent within range saves at the start of its own turn, but only if it looks at the gazer.
  - Averting the eyes gives a 50% chance each round of needing no save, and gives the gazer concealment against that opponent.
  - Shutting the eyes or turning away means no save, and gives the gazer total concealment against it.
  - The gazer can actively gaze at one creature in range as an attack action, so a creature can face two saves in a round.
  - The gazer's allies count as averting and may be affected.
  - A creature is immune to the gaze of its own kind unless noted.
  - A blind creature is safe.
- **R8. Stench** (ghast MM p.119; troglodyte MM p.247). Living creatures within range save (Fortitude) or are sickened: the ghast 1d6+4 minutes, the troglodyte 10 rounds. A creature that saves is immune to that bearer's stench for 24 hours. Creatures of the bearer's kind are unaffected; for the ghast, immunity or resistance to poison applies. Verify each clause at step 8.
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
  - DMG Table 2-1's turn columns are verified at step 3; the mapper's extraction was garbled.
- **R11. The CRE-079 creatures** follow their entries as CRE-079 states them: allip MM p.10, cloaker p.36, shadow mastiff p.222, mummy p.190, krenshar p.163.

### Delegated RAW readings

Each one is recorded in `docs/systems/RULES_COVERAGE.md` 4.1, dated, at the step that applies it, and labelled "delegated RAW reading" in code. They are reported so the owner can overrule them; they are not owner questions.

- **DR1. SLA use periods.**
  - An NPC's per-day uses reset at spawn: each encounter is a new creature.
  - A PC's per-day uses reset at a full rest, as domain powers do.
  - A per-hour use is once per encounter: the game has no clock between encounters, and every encounter is shorter than an hour.
  - Step 10.
- **DR2. No metamagic on SLAs.** The metamagic feats change spells a caster prepares or knows; an SLA is neither. Quicken Spell-Like Ability is not a core feat. Step 10.
- **DR3. Breath origin.** Batch 13's D5 reading for dragons (any adjacent intersection) applies to every breather. Step 4.
- **DR4. Missing SLA spells.** An SLA whose spell `SpellDatabase` lacks is left out (an SLA "works like the spell", so without the spell there is no ability). It is logged and listed in the manifest, and the missing spells are filed. Unlike batch 15's DR4, nothing is substituted, because a substitute would change the creature's power. Q3 asks whether to build suggestion and faerie fire. Step 12.
- **DR5. Gaze details.**
  - Concealment is 20% and total concealment 50% with the pinpoint rule (PHB p.152).
  - The avert and shut stances are free choices on the creature's own turn and persist until changed. The save at its next turn start reads the current stance.
  - Shut eyes treats the creature as blinded (it cannot see anything, DMG p.300) until it opens them.
  - The gazer's allies roll the 50% each round.
  - "Own kind" is the same base creature id.
  - The active gaze is a standard action (supernatural default, MM p.315) that does not provoke.
  - Steps 6-7.
- **DR6. Stench timing.** Stench fires at the start of the bearer's acting turn, the D13 timing of every aura since batch 13 step 19. The troglodyte's "when angry or frightened" is read as always in combat. Durations in minutes are 10 rounds per minute. Step 8.
- **DR7. Flight on the 2D grid.**
  - A flying creature fights at the height of its foes (there is no altitude, Q1). It ignores ground effects and difficult terrain while flying, but Web, Solid Fog and walls still hinder or block it.
  - A flier of average or worse maneuverability that moves less than half its fly speed in a turn lands at the end of its move (DMG p.20). It is then a ground creature until it next moves by flight.
  - Perfect and good fliers may hover.
  - Steps 2-3.
- **DR8. Tripping a flier.** No core rule bars it: PHB p.158-159 is silent, and PHB p.15's dwarf stability clause contemplates trips against creatures off the ground. A tripped flier lands prone. Step 3 re-reads the pages before applying this.
- **DR9. "Looks at" for the lich and the mummy** uses the gaze looking test of step 6. Steps 13-14.

### Deferred

- **Altitude** (DMG p.20 climb and dive, higher ground PHB p.151, reach to a flier, falling, dive attacks, Flyby Attack, turn arcs). Q1's default leaves it out.
- **Fast healing as its own field** (CRE-017's last clause). `RegenerationAmount` already behaves as fast healing for mephits.
- **The gauth's eye rays** (CRE-147). Only its stunning gaze is built.
- **Summon (Sp)** abilities (summon mephit, summon tanar'ri, summon baatezu).

## Design choices (game direction the owner may overrule)

- **DC1. The specials soak.**
  - `soak/dmg-specials`, seeds 1-48, cycles 12 groups: group = ((seed - 1) mod 12) + 1.
  - The groups are basilisk, medusa, umber hulk, ghasts, mummy, behir, gorgon, brass wyrmling, fire mephit, barghest, lantern archons and manticore. Each is the creature's own DMG row of levels 2-8, forced by seed and spawned through `DungeonEncounterSpawner` as in the caster soak.
  - The party is the AI-run 3rd-level Quick Start party: the soak measures whether the specials fire, not who wins.
  - Fallback: if more than a third of the jobs end before the monster's second turn, step 1 records the limit, as the caster soak's DC3 did.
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

## Architecture

### New types (static or plain C# 9 classes; Unity generates the metas)

- **`Character/Creatures/SpellLike/SpellLikeAbility.cs`**: `SpellId`, `UsesPerDay` (0 = at will), `PerHour`, `CasterLevel` (0 = Hit Dice), `SelfOnly`, `MinCharisma` (the gnome's 10), `Notes`. `SpellLikeAbilityState` on `CharacterStats` holds uses left by spell id, with `Grant`, `CanUse`, `Spend`, `Refund` and `ResetForRest`.
- **`Spell/Casting/Core/CastSource.cs`**: `CastSourceKind.SpellLike`, `CastSource.SpellLikeId`, `SpellLikeCasterLevel` and `IsSpellLike`. Request builders `SpellCastRequest.ForUiSpellLike` and an `AiSpellLikeSource` tag on the cloned `SpellData`, cleared by `Clone` as `AiItemSource` is.
- **`AI/Spellcasting/AiSpellLikeCandidates.cs`**, modelled on `AiItemCastCandidates`: stateless, capped by DC5.
- **`Combat/Special/Breath/BreathEffect.cs`**: `BreathEffectKind` (None, Petrify, Condition, Slowed, AbilityDamage, Repel, AttackAcPenalty), the condition, duration dice and bonus, amount and ability. `BreathWeaponDefinition.FailedSaveEffect` holds it. `NPCDefinition.BreathModes` is a list (the primary is index 0) and replaces `SecondaryBreathWeaponDefinition`. `ActionContext.BreathMode` is 0 by default.
- **`AI/Valuation/BreathValue.cs`**: `ThisTurn` (the per-mode value, moved from `DragonAIProfile` and `AIService.DragonBreathValueThisTurn`) and `EffectWeight` (DC2). `AIService.ChooseBreathOption` is the general form of `ChooseDragonOption`: same logic, same `DragonChoice` trace row for dragons.
- **`Combat/Special/GazeRules.cs`**: `IsLooking(looker, gazer)` (alive, not blinded, `CanVisuallyPerceive`, line of effect through `AoESystem.HasLineOfEffectToSpace`, range), `SaveAtTurnStart(looker)`, `ActiveGaze(gazer, target)`, `StanceMissChance`. `GazeStance { Normal, Averted, Shut }` on `CharacterController`, cleared in `ResetForNewCreature`. `AuraAbilityDefinition` gains `IsGaze`, `OwnKindImmune`, `HdCap`, `ImmuneAfterAnySave` and an effect id (petrify, confusion at a caster level, charm person, attack penalty, stun, death, paralysis, fear spell) in place of the enum mapping.
- **`Combat/Special/StenchRules.cs`** and `StenchDefinition` (DC, range, save, condition, duration, living-only, own-kind exempt, poison immunity). The 24-hour ledger sits beside the aura ledger and is cleared in `AIService.ForgetAuraSaveImmunities`.
- **`Grid/AerialMovementRules.cs`** (the name `FlightRules` is taken by the fear-flight file): `FlyManeuverability` and `IsFlying(mover)`, which is state, since a flier may land. Also `MinimumForwardSquares`, `CanHover` and `LandIfStalled`. `NPCDefinition` and `CharacterStats` gain `FlySpeedFeet` and `FlyManeuverability`, and `BaseSpeed` becomes the land speed.
- **Tests:**
  - static: `SoakStatsSpecialColumnsTests`, `AerialMovementRulesTests`, `BreathModeTests`, `BreathValueTests`, `GazeRulesTests`, `StenchRulesTests`, `SpellLikeAbilityTests`, `AiSpellLikeCandidatesTests`, `SpellLikeDataTests`;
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
- **Data.** New `NPCDefinition` fields (`SpellLikeAbilities`, `BreathModes`, `FlySpeedFeet`, `FlyManeuverability`, `Stench`) go into `NPCDefinition.Clone` and every template's `CopyDefinitionFields` (CRE-023). New per-creature state (SLA uses, gaze stance, stench ledger, flying state) is cleared in `ResetForNewCreature` and `GameManager.ResetCharacterSlotForSpawn` (CRE-046).

### Parity rule

Each of these is one function that the PC UI and the AI both call:
- the SLA cast, its uses and its menu entry;
- each breath mode;
- the gaze save, the stance and the active gaze;
- the stench save;
- flight and landing.

The only actor-specific inputs are the UI's picks and the AI's choice. Every behaviour step has a `Ui`-actor scenario next to its `AI`-actor scenario, unless the step says no PC rule changes. A PC gnome (step 10), a PC-controlled summoned mephit (step 4) and a PC with the Fly spell (step 3) are the PC cases.

### Composition with batches 14 and 15

- **`AttackValue`, `AIService.AttackValueThisTurn` and `BestSpellValueThisTurn`.** Breath (step 5), gaze stances (step 7) and SLAs (step 11) are valued in expected hit points on the same scale. The potion trigger of batch 15's DC4 then weighs SLAs through `BestSpellValueThisTurn`.
- **`ChooseAfterStandardAction`.** A breath, an active gaze and an SLA are standard actions; the move after them is unchanged. A landing flier (step 3) uses its move or stays landed.
- **`AiLegal` and `ActorActionSet`.** Each new AI action (breath for every routine, the gaze stance, the active gaze, an SLA cast) joins the legal set in its step, so AI-080 gets no new disagreement kind. The midpoint and the final regression block on a new kind.
- **`AiDecisionTrace` and `AiDecisionTimer`.** Every new term records its value and reason.
  - `FindBestBreathPosition` runs a path search per cell, so step 5 gates it by `HasBreathWeapon`, `IsBreathWeaponReady` and `CanStart` before any search.
  - The specials soak reports `aiTiming` (p50, p95, max per fight; a warning over 50 ms, never a Fail).
- **Grouped turns (`CombatPacing`).** No change. The gaze save at a looker's turn start happens inside that creature's turn start, and grouping never changes a rules outcome.

## Owner questions (the plan applies the default unless the owner answers before the named step)

Numbered within batch 16.

- **Q1. Flight model; before step 2.**
  - **Default: a 2D movement mode with no altitude (DR7).** It covers terrain, ground effects, charge paths, Gust of Wind, speeds, minimum forward speed and hovering.
  - **Alternative: real altitude bands.** These add higher ground, reach to a flier, falling, dive attacks and turn arcs. That is about 10 more steps across grid, threat, line of sight, AI and UI.
  - Under the default, a ground fighter can strike a flier, which RAW allows only within reach of the flier's height.
- **Q2. The couatl, the spirit naga and the lich (outside the levels 1-8 tables); before step 14.**
  - **Default:** step 14, last and first to cut, gives them their data through the paths steps 6 and 10-12 build: the couatl's and the naga's innate sorcerer samples and SLAs, the naga's charming gaze, and the lich's fear aura in place of its frightful presence.
  - **Answer "drop"** to leave them for the levels 9+ work.
- **Q3. Spells missing for in-scope SLAs; before step 12.**
  - **Default:** leave each such SLA out (DR4) and file the spells: suggestion and deeper darkness (SPL-346), faerie fire, misdirection, gaseous form, speak with animals and others.
  - **The owner may ask step 12 to build suggestion and faerie fire first:** they are the most used (imp, mind flayer, yuan-ti, succubus, drow, the dragons' samples).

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
4. the soaks the step names, each as its own batch with `perSession=10`.

The soaks are `soak/dmg-random-encounters` 1-50, `soak/dmg-casters` 1-49 and `soak/dmg-specials` 1-48. Never use `soak/*` (it matches all three) or `soak/dmg-*`.

A step whose budget cannot run (Unity unavailable or attached to another project) returns blocked and keeps its edits. Never run scenarios in a Play session that ran static suites.

### Step table

| # | Key | IDs | Class |
|---|---|---|---|
| 1 | `b16-specials-soak` | files F9's gas faults and F6's text faults | NEUTRAL |
| 2 | `b16-flight-mode` | GRID-027 (narrowed), CRE-240, CRE-211 (speed parts), SPL-252 | Behaviour broad |
| 3 | `b16-flight-maneuverability` | GRID-027 (closed or narrowed to altitude), Fly spell | Behaviour narrow (cut line) |
| 4 | `b16-breath-modes` | CRE-077, CRE-282, CRE-017 (breath half), AI-008 (data half), CRE-074 (digester stream) | Behaviour narrow |
| 5 | `b16-breath-for-every-breather` | AI-033, AI-008, AI-037 (text) | Behaviour broad |
| 6 | `b16-gaze-rule` | CRE-076 (narrowed), CRE-174, CRE-220, CRE-112, CRE-147 (gaze parts) | Behaviour broad |
| 7 | `b16-gaze-choices` | CRE-076 (closed but the naga) | Behaviour broad |
| 8 | `b16-stench` | CRE-031 | Behaviour broad |
| 9 | `regression-midpoint` | | Regression |
| 10 | `b16-spell-like-core` | SPL-114, SPL-319 (narrowed), gnome SLAs | Behaviour narrow |
| 11 | `b16-spell-like-ai` | (AI candidates; the Caster archetype rule) | Behaviour narrow |
| 12 | `b16-spell-like-creatures` | CRE-015, CRE-017 (closed), CRE-195, CRE-176, CRE-205 (SLA parts); Q3 default | Behaviour broad |
| 13 | `b16-sight-and-fear-auras` | CRE-079 | Behaviour broad (cut line) |
| 14 | `b16-out-of-scope-specials` | AI-010 (lich part), CRE-076 (naga part); Q2 default | Behaviour narrow (first to cut) |
| 15 | `regression-final` | | Regression |

**Cut line, in drop order:**
1. Step 14.
2. Step 13.
3. Step 3.
4. The blood-drain half of step 8 (CRE-031 then narrows to blood drain).

The midpoint regression and steps 1, 2, 4-8 and 10-12 are never cut.

### 1. The specials soak (`b16-specials-soak`)

NEUTRAL. Files F9's gas faults (the gold gas, the bronze comment) and F6's SLA text faults where no CRE entry covers them.

1. Add `soak/dmg-specials` to `SoakScenarios`, following DC1. For each group, `SoakScenarios.RequireDmgRow` checks the row exists and names its creature. If a group's row does not exist at the planned level, take the creature's nearest row and record it.
2. Add append-only `SoakStats` columns: `npcBreaths`, `npcBreathEffects`, `gazeSaves`, `gazeAverts`, `stenchSaves`, `auraSaves`, `npcSpellLikes`, `flightMoves`. They are read from trace records the later steps add; until then they are 0. The summary hash leaves them out, and `soak-rows.tsv` gains columns only at its end.
3. Add `rules/specials-spawn` (one job per group): each group spawns its creature with its special configured, and its expectations are `ExpectKnown` on the issue each later step closes.
4. **Doc-only commit, separate:** file the F9 gas data faults (CRE, next free) and any F6 SLA list fault that no CRE entry covers.

Tests: `SoakStatsSpecialColumnsTests` (the hash ignores the new columns); the new scenario; the specials soak recorded as the batch's specials baseline.

TEST BUDGET: `rules/specials-spawn` and `rules/npc-caster-spawn-has-spells` at seeds 1-5; `SoakStatsColumnsTests` and the new suite; `soak/dmg-random-encounters` 1-50 and `soak/dmg-casters` 1-49 (both hash-equal with the hash baseline); `soak/dmg-specials` 1-48 recorded.

### 2. Flight as a movement mode (`b16-flight-mode`)

IDs: GRID-027 (narrowed), CRE-240, CRE-211 (speed parts), SPL-252. Behaviour, *broad*. Q1 default.

1. Add `FlySpeedFeet` and `FlyManeuverability` to `NPCDefinition` (Clone and `CopyDefinitionFields`) and to `CharacterStats`, and set them from the MM for every in-scope flier (F18). Re-read each MM entry: the stored comments were never checked against it. `BaseSpeed` becomes the land speed, and a flier with no land speed gets 0.
2. Add `AerialMovementRules.IsFlying`. A creature with a fly speed is flying unless it has landed, is prone or helpless, or carries more than a light load (R10).
3. `MovementTerrain.IgnoresDifficultTerrain` is true for a flying mover, so every ground effect, difficult-terrain test and charge-path test frees it (DR7). Web, Solid Fog and walls still hold it.
4. DC6: `SpeedFeetFor(mode)` is read by every movement, charge, withdraw and run budget.
5. `GustOfWindEffect` reads `IsFlying`; the size table is checked against SPL-252. The skeleton and zombie templates use the data (MM p.225 and p.266).
6. Delete every `Fly`/`FlyNN` tag reader and the comment-only speed claims.
7. Record DR7 and Q1's default in RULES_COVERAGE 4.1.

Tests:
- `AerialMovementRulesTests`: the data matches the MM for every in-scope flier; `IsFlying` by load and state;
- `rules/flier-ignores-grease-ai` and its Ui twin;
- `rules/flier-charges-over-entangle`;
- `rules/gust-of-wind-flier`.

TEST BUDGET:
- scenarios at seeds 1-5: `rules/movement-*`, `rules/charge-*`, `rules/*grease*`, `rules/*web*`, `rules/*entangle*`, `rules/zone-*`, `rules/maneuver-trip*`, `rules/stability-trip*`, `rules/*wild-shape*`, `rules/alter-self-*`, `rules/breath-single-action-dragon-*`, `rules/flier-*`, `rules/gust-*`, `smoke/*`;
- static: `MovementLegalityTests`, `GustOfWindRulesTests`, `FlankingReachRulesTests`, `ActionPanelParityTests`, `NpcSlotReuseTests`, the new suite;
- the three soaks, every moved seed classified.

### 3. Maneuverability, landing and the Fly spell (`b16-flight-maneuverability`)

IDs: GRID-027 (closed, or narrowed to altitude under Q1's default). Behaviour, narrow (third to cut).

1. Re-read DMG p.20 and Table 2-1, PHB p.15 and p.158-159, MM p.312.
2. Minimum forward speed and landing (DR7): an average, poor or clumsy flier that moves less than half its fly speed lands at the end of its move. Taking off is part of its next fly move. Perfect and good fliers may hover.
3. DR8: a tripped flier lands prone.
4. The Fly spell (PHB p.232): a SpellId registry handler gives the target a fly speed of 60 ft (40 ft in medium or heavy armor or load), good maneuverability, for 1 minute per level. It follows the "Add a spell" recipe: a handler, a manifest row and a routing entry. When it ends, a flier that cannot fly descends safely. That is the PHB's descent: there is no altitude, so it simply lands.
5. The AI: a flier of average or worse maneuverability that wants to full-attack weighs the landing (its ground exposure) through `ChooseAfterStandardAction` and the move scoring. It is traced.

Tests:
- `AerialMovementRulesTests` (extended);
- `rules/flier-lands-when-stalled` (AI and Ui);
- `rules/fly-spell-pc-crosses-grease-ui`;
- `rules/trip-flier-lands-prone`.

TEST BUDGET: step 2's filters and `rules/spell-buff-dispatch`, `rules/cast-ui-*` at seeds 1-5; `SpellHandlerRegistryTests`, `SpellRoutingGoldenTests`, the step 2 suite; the baseline and specials soaks.

### 4. Breath modes and failed-save effects (`b16-breath-modes`)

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

TEST BUDGET:
- scenarios at seeds 1-5: `rules/*breath*`, `rules/dragon-*`, `rules/area-origin-*`, `rules/*charge*`, `rules/slot-reuse-*`, `smoke/*`;
- static: `ActionCatalogTests`, `ActionPanelParityTests`, `AttackValueTests`, `SpontaneousCastAvailabilityTests`, `AreaOriginTests`, `DamagePacketRulesTests`, `NpcSlotReuseTests`, `NpcFeatDataTests`, the new suite;
- the three soaks. They are expected hash-equal: no AI uses a new mode before step 5. Classify any move.

### 5. Breath for every breather (`b16-breath-for-every-breather`)

IDs: AI-033, AI-008, AI-037 (its text). Behaviour, *broad*.

1. Add `BreathValue.ThisTurn`, moved out of `DragonAIProfile` and `DragonBreathValueThisTurn`. Each mode is valued: damage by `ExpectedBreathDamage`, an effect by DC2. `DragonAIProfile`'s thresholds become inputs, and a non-dragon defaults to 1 foe and 0 allies hit.
2. `AIService.ChooseBreathOption` generalises `ChooseDragonOption` (same logic, the dragon's trace row unchanged). The Dragon, AggressiveMelee, DefensiveMelee, Grappler, Animal and ranged routines ask it before their melee branch. It is gated cheaply before any path search.
3. The choice between modes is the highest value; `EvaluateSecondaryBreathWeapon` and `WantsToUseSecondaryBreath` are deleted.
4. Keep the AI-102 results: a single-action creature values the stand-still breath and its legal partial charge (the batch 15 follow-up). Keep the hell hound's preference through the comparison.
5. Record in AI.md and AI_ACTION_COVERAGE.md that every breather breathes. AI-037's text keeps only the multi-turn tactics.

Tests:
- `BreathValueTests`: an effect mode's value; mode choice; a non-dragon breath against its full attack; the single-action cases of AI-102;
- `rules/behir-breathes-ai`, `rules/gorgon-breathes-ai`, `rules/copper-dragon-slow-gas-ai`, `rules/mephit-breathes-ai`.

TEST BUDGET:
- scenarios at seeds 1-5: `rules/*breath*`, `rules/dragon-*`, `rules/area-origin-*`, `rules/*charge*`, `rules/ai-*`, `rules/*grapple*`, `rules/npc-dimension-door`, `rules/*potion*`, `smoke/*`;
- static: step 4's suites, `AIProfileFrameworkTests` and `AttackValueTests`;
- the three soaks, every moved seed classified. The baseline soak moves where the brass wyrmling or a summoned mephit breathes; the specials soak moves for groups 6-9; the caster soak moves for the copper dragon.

### 6. The gaze rule (`b16-gaze-rule`)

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

TEST BUDGET:
- scenarios at seeds 1-5: `rules/aura-*`, `rules/gibbering-*`, `rules/frightful-presence-*`, `rules/slot-reuse-*`, `rules/save-bonuses`, `rules/blinded-*`, `rules/*confus*`, `rules/gaze-*`, `smoke/*`;
- static: `ActionCatalogTests`, `NpcSlotReuseTests`, `SaveBonusRulesTests`, `AIProfileFrameworkTests`, `CombatLogHelperTests`, the new suite;
- the three soaks, every moved seed classified. The specials soak's groups 1-3 move.

### 7. Gaze stances and the active gaze (`b16-gaze-choices`)

IDs: CRE-076 (closed but for the naga's data, step 14). Behaviour, *broad*.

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
- scenarios at seeds 1-5: step 6's filters, `rules/total-defense-*`, `rules/*conceal*`, `rules/ai-*`, `smoke/*`;
- static: step 6's suites and `ActionPanelParityTests`;
- the three soaks, every moved seed classified.

### 8. Stench, and blood drain (`b16-stench`)

IDs: CRE-031. Behaviour, *broad*.

1. Add `StenchDefinition` and `StenchRules`, read at the bearer's acting turn start (DR6) for living creatures in range.
   - The bearer's kind is exempt; for the ghast, poison immunity applies (R8; verify each clause in MM p.119 and p.247).
   - Data: the ghast is sickened 1d6+4 minutes, the troglodyte 10 rounds. The nightmare's entry is corrected at step 14 or filed: MM gives it smoke, not stench.
   - The 24-hour ledger is cleared with the aura ledger.
2. Blood drain (cut-line half): the grapple blood drain of the vampire (MM p.251) and of the other in-scope `BloodDrainDefinition` users. It is applied in the shared grapple maintenance as each MM entry states (verify at step).

Tests:
- `StenchRulesTests`;
- `rules/stench-ghast-sickens` (Ui and AI), `rules/stench-immune-after-save`, `rules/stench-troglodyte-own-kind`;
- `rules/blood-drain-pin` (if built).

TEST BUDGET:
- scenarios at seeds 1-5: `rules/*nause*`, `rules/*sicken*`, `rules/troglodyte-*`, `rules/npc-caster-spawn-has-spells`, `rules/aura-*`, `rules/slot-reuse-*`, `rules/save-bonuses`, `rules/*grapple*`, `rules/ai-nauseated-*`, `rules/stench-*`, `smoke/*`;
- static: `GhoulTouchRulesTests`, `NpcSlotReuseTests`, `SaveBonusRulesTests`, the new suite;
- the three soaks. The baseline soak moves where ghasts fight; the caster soak moves for group 3 (the troglodyte clerics).

### 9. Midpoint full regression (`regression-midpoint`)

Kind: regression. Run through the Unity MCP:
1. the static runner in edit mode, then the Play pass in its own Play session; both verdicts OK;
2. `QueueFresh("rules/*,smoke/*", "1-5", "")`;
3. `QueueFresh("soak/dmg-random-encounters", "1-50", "perSession=10")`, `QueueFresh("soak/dmg-casters", "1-49", "perSession=10")` and `QueueFresh("soak/dmg-specials", "1-48", "perSession=10")`, as separate batches.

Record in TESTING 3.2:
- the figures;
- the special columns against step 1's specials baseline;
- the caster columns against batch 15's follow-up;
- the AI-080 disagreement counts;
- the decision time.

A new Fail, or a new kind of AI-080 disagreement, blocks step 10. Change no game code; file any regression as a new issue.

### 10. The spell-like ability core (`b16-spell-like-core`)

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

### 11. SLAs in the AI (`b16-spell-like-ai`)

Behaviour, narrow (the fixture only, until step 12 gives creatures their lists).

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

### 12. The creatures' SLAs (`b16-spell-like-creatures`)

IDs: CRE-015, CRE-017 (closed with step 4), the SLA parts of CRE-195 (quasit), CRE-176 (ogre mage) and CRE-205 (mind flayer); Q3 default. Behaviour, *broad*.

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

Tests:
- `SpellLikeDataTests`: every in-scope creature's list against the MM, with the left-out ones listed; the template unchanged after a spawn; the pool reset;
- `rules/lantern-archon-aids-ai`, `rules/barghest-sla-ai`, `rules/imp-invisible-ai`, `rules/dragon-sla-ai`.

TEST BUDGET:
- scenarios at seeds 1-5: `rules/sla-*`, `rules/ai-*`, `rules/npc-*`, `rules/caster-*`, `rules/dragon-*`, `rules/breath-*`, `rules/npc-dimension-door`, `rules/*potion*`, `smoke/*`;
- static: `InnateCasterTests`, `NpcSpellLoadoutTests`, step 11's suite, the new suite;
- the three soaks, every moved seed classified. The baseline soak moves for the SLA creatures of levels 1-3 (lantern archons, imps, quasits, dretches, the drow and the brass wyrmling); the specials soak moves for groups 9-11.

### 13. Sight and fear auras (`b16-sight-and-fear-auras`)

IDs: CRE-079. Behaviour, *broad* (second to cut).

1. Rebuild each creature as CRE-079 states it (R11), on step 6's effect ids and looking test:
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

TEST BUDGET:
- scenarios at seeds 1-5: `rules/aura-*`, `rules/frightened-*`, `rules/panicked-*`, `rules/*fear*`, `rules/*frighten*`, `rules/*fascinat*`, `rules/slot-reuse-*`, `rules/total-defense-cornered-*`, `rules/gaze-*`, `smoke/*`;
- static: `ActionCatalogTests`, `NpcSlotReuseTests`, `GazeRulesTests`, the new suite;
- the three soaks, every moved seed classified.

### 14. The out-of-scope creatures the outline named (`b16-out-of-scope-specials`)

IDs: AI-010 (the lich part), CRE-076 (the naga part); Q2 default. Behaviour, narrow (first to cut).

1. **The couatl** (MM p.37) and **the spirit naga** (MM p.193) become innate sorcerers through batch 15's `NpcSpellLoadouts.InnateSamples`. Their cleric-list spells take the CRE-313 workaround, and gaseous form is left out (DR4).
   - The couatl's at-will psionics are SLAs (step 10).
   - The naga's gaze charms (charm person, Will DC 19).
   - Both leave Brute, so `rules/caster-archetype-without-spells-fights-ai` moves to another spell-less Caster or uses `Tweak`, and `AIProfileFrameworkTests` changes.
2. **The lich's fear aura** (R9, DR9) replaces its frightful presence. AI-010 narrows to its flee thresholds.
3. File the stat faults the mappers saw: the couatl's ability scores, natural armor, constrict and poison; the spirit naga's Dexterity, natural armor and poison.

Tests: `rules/couatl-casts-ai`, `rules/spirit-naga-gaze-charms`, `rules/lich-fear-aura-hd-cap`.

TEST BUDGET:
- scenarios at seeds 1-5: `rules/caster-*`, `rules/frightful-presence-*`, `rules/aura-*`, `rules/gaze-*`, `rules/sla-*`, the new scenarios;
- static: `AIProfileFrameworkTests`, `InnateCasterTests`, `NpcSpellLoadoutTests`, `GazeRulesTests`;
- no soak: none of the three spawns in a soak. The final regression runs them.

### 15. Final full regression (`regression-final`)

Kind: regression. Run the same set as step 9 on a clean tree. Then:
- **Specials.** Record the special columns against the midpoint and step 1's specials baseline, and the caster columns against the midpoint.
- **Legal set.** Record the AI-080 counts against the midpoint; no new disagreement kind.
- **Hashes.** Every soak seed that moved has a classified first divergence.
- **Issues.** Close or narrow the ledger's issues where the run proves them.
- **CLAUDE.md "Current state":** batch 16 done; next is batch 17 (fair sight).

Batch 16 closes when there are 0 Fail, the static verdicts are OK, and every moved soak seed is classified. If it does not close, a follow-up fixes what the run filed and reruns the same set, as batch 15's did.

## Behaviour changes

| Step | Who changes | baseline soak | caster soak | specials soak |
|---|---|---|---|---|
| 1 | nobody | equal | equal | baseline |
| 2 | fliers over ground effects; speed budgets | moves (stirges, bats, archons) | small moves | moves |
| 3 | stalled fliers; Fly users | small moves | equal | moves (manticore, archons) |
| 4 | PC-controlled breathers only | equal | equal | equal expected |
| 5 | every AI breather | moves (brass wyrmling, hell hound, summoned mephits) | moves (copper dragon) | moves (groups 6-9) |
| 6 | lookers at gazers | equal expected | equal | moves (groups 1-3) |
| 7 | gaze stances, active gaze | equal expected | equal | moves (groups 1-3) |
| 8 | stench in range; blood drain | moves (ghasts) | moves (troglodytes) | moves (group 4) |
| 10 | gnome PCs, the fixture | equal expected | equal | equal |
| 11 | the fixture | equal | equal | equal |
| 12 | every SLA creature, dragons | moves | moves (dragon, drider) | moves (groups 9-11) |
| 13 | the CRE-079 creatures | moves (krenshar) | equal | moves (group 5) |
| 14 | couatl, spirit naga, lich | equal | equal | equal |

### Issue ledger

- **Closed by the plan's re-scope:** AI-032 (closed by batch 12 step 6; no entry).
- **Closed:**
  - CRE: CRE-077, CRE-282, CRE-017, CRE-015, CRE-031 (or narrowed to blood drain), CRE-076, CRE-079 (if built).
  - AI: AI-008, AI-033.
  - SPL: SPL-114, SPL-252 (if step 2 settles it).
  - GRID: GRID-027 (or narrowed to altitude).
- **Narrowed:**
  - CRE-074 and the stat-block entries whose gaze or SLA parts are fixed: CRE-112, CRE-147, CRE-174, CRE-176, CRE-195, CRE-205, CRE-211, CRE-220, CRE-240.
  - SPL-319 and AI-037 (its text); AI-010 (if step 14 is built).
- **Filed:** F9's gas faults and F6's text faults (step 1); the missing SLA spells (steps 10 and 12); any stat faults step 14 finds. Each takes the next free ID at filing.

## Risks

- **Flight changes speeds for every flier at once (step 2).** Mitigations:
  - one speed accessor (DC6);
  - MM-checked data per flier;
  - the three soaks with every moved seed classified.
- **Breath for every routine can slow AI turns.** The per-cell path search is costly. Mitigations: the cheap gates before any search, and the specials soak's `aiTiming` against the batch 14 step 1 baseline.
- **The batch 15 dragon fixes (AI-102) can regress.** Mitigations:
  - `ChooseBreathOption` keeps `ChooseDragonOption`'s logic and trace row;
  - steps 4 and 5 run every `rules/*breath*`, `rules/dragon-*` and `rules/*charge*` scenario at seeds 1-5;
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
  - the mephit breath recharges and penalties (step 4);
  - DMG Table 2-1's turn columns (step 3);
  - the trip pages (step 3);
  - the stench clauses (step 8);
  - the blood drain entries (step 8);
  - the red and blue slaadi's SLAs (step 12; the mapper could not read them).
- **The DMG rows of DC1's groups** (step 1).
- **Every count and rows figure** comes from `_work/creature_scope.json` (2026-10) and the mappers' greps. It was not re-run in Unity.
- **Hand play-testing in Play mode.** Nothing in this plan was run.

## Not in scope

- Altitude, dive attacks, Flyby Attack and turn arcs (Q1).
- Summon (Sp) abilities.
- The gauth's eye rays; the beholder's antimagic cone (CRE-012).
- Fast healing as its own field.
- The nightmare's smoke (filed at step 14 or 8).
- Building the spells that SLAs lack (Q3), and the bard's and the Animal domain's SLAs (SPL-319's rest).
- Imbue with Spell Ability on the SLA source (SPL-203).
- Antimagic fields.
- Levels 9-20 content beyond step 14's data.
- Batch 17 (fair sight) and batch 18 (stances: run, withdraw, AI-010's flee thresholds, AI-044, AI-047).
