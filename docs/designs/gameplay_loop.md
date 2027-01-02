# The main gameplay loop

## 1. Status

> Status (2026-12-27): **being built. Launched by the owner on 2026-12-27; re-anchored on 15a8ba42 the same day; steps 1 to 14 are built and step 15, the midpoint regression, closed block 1 on 2026-12-28 (everything passes, no old hash moved, baseline B equal; `docs/TESTING.md` 3.2); of block 2 steps 16 to 25 are built (2026-12-28), and step 25 closed the block with the full set (0 Fail, no old hash moved since step 21; the owner's day with the mouse is open); of block 3 steps 26 and 27 are built (2026-12-30; part 2 of step 27 ran the full set for both, 0 Fail), and so is step 28 (part 1 on 2026-12-30, part 2, the curse, on 2026-12-31, with the full set for both, 0 Fail), step 29 and step 30 (all 2026-12-31; part 2 of step 30, the store wands, ran the full set for both, 0 Fail, no old hash moved), steps 31 and 32 (2027-01-01, light steps) and step 33 (the same day, with the full set for all three, 0 Fail, no old hash moved), which closes block 3; of block 4 steps 34 and 35 are built (2027-01-02, light steps); the others are not built.** The code was read on master 92865c31, and since then only documents changed (this plan and the lines that point to it), so the line numbers still hold: every file, line, member and issue named here was looked up again at 15a8ba42 (that it is there, not every statement about it). Corrected in the re-anchoring: the reflection list and the input pin (8.0), the counter list of step 29, the callers in step 36, the death sites of step 45, and the launch baseline (section 10). The compile check gives 0 errors and 464 warnings. Nothing here is verified in Play mode until its step is built. The loop is the owner's definition of 2026-12-27. The plan joins several step plans that were written separately; section 11 lists what the merge decided.

58 steps in six blocks. When they are built, the loop can be played as the owner defined it: a 1st-level party of four, days of three or four hidden fights with up to two hours between them, and a day off in town where everything costs what the books say.

**Amended on 2026-12-28, between blocks 1 and 2,** by the owner's decisions of 2026-12-27 on the open choices (4.1, W4 and W10 to W17). Two of them change what is built: the two hours are a limit and the party may set out early (steps 24, 25, 28, 29, 32 and 34), and a recruit is always offered (steps 48 and 54). The party's level is rounded down (R30, step 22). No built step is touched.

What the plan delivers:

1. After a fight everything carries on: hit points, spells, daily uses, conditions, harm and death. The free automatic rest goes, in two halves (steps 33 and 57).
2. One clock counts rounds, minutes, hours and days, and every duration follows it.
3. Between the fights of a day the party has a break of up to two hours; after the day's last fight it is in town for a day or more. In both it acts by the rules, and each act costs its time and its money.
4. Healing, spells, daily powers, disease, negative levels and lost levels follow the PHB and DMG by the day.
5. A campaign starts at 1st level with the PHB's kits or rolled gold, one purse and nothing for free. The dice choose a day's fights ahead, and nobody sees them.
6. The dead stay dead until magic brings them back. The party can hire that magic, take in a recruit, and grow above four members.
7. A test plays many fights in a row with one party, so all of this is measured. Three level-up faults are fixed on the way.

Lines drift: look for the member, not the line. Paths are under `Assets/Scripts/` unless they start with `docs/` or `tools/`. Books are cited by printed page and never quoted.

| Short | File | Short | File |
|---|---|---|---|
| GM | `_Core/GameManager.cs` | CCUI | `UI/CharacterCreation/CharacterCreationUI.cs` |
| End | `_Core/GameManager.CombatEnd.cs` | CCD | `UI/CharacterCreation/CharacterCreationData.cs` |
| Loot | `_Core/GameManager.LootCollection.cs` | CCM | `UI/CharacterCreation/CharacterCreationManager.cs` |
| Treas | `_Core/GameManager.TreasureGeneration.cs` | LUI | `UI/CharacterSheet/LevelUpUI.cs` |
| Harn | `_Core/GameManager.ScenarioHarness.cs` | Calc | `Character/Progression/LevelUpCalculator.cs` |
| Cfg, Presets | `_Core/GameManager.TestConfigs.cs` | Tables | `Encounters/DungeonEncounterTableManager.cs` |
| Setup | `_Core/GameManager.NPCSetup.cs` | Spawner | `Encounters/DungeonEncounterSpawner.cs` |
| Run | `Tests/Scenarios/ScenarioRunner.cs` | DungGM | `Encounters/GameManager.DungeonEncounters.cs` |
| CS | `Character/Stats/CharacterStats.cs` | Cast | `Spell/Resolution/GameManager.SpellCasting.cs` |
| CC | `Character/Controller/CharacterController.cs` | Core | `Spell/Resolution/GameManager.CastCore.cs` |
| SC | `Spell/Components/SpellcastingComponent.cs` | Ph2 | `Spell/Resolution/GameManager_Spells_Phase2.cs` |
| Inv | `Equipment/Store/StoreInventory.cs` | Comp | `Spell/Casting/Core/SpellComponentRules.cs` |

**Words used here.** *Fight day*: the day with three or four fights. *Break*: the time between two of its fights, two hours at most. *Morning*: the hour before the first fight. *Day off*: the time in town between two fight days. *Members*: everybody who belongs to the party. *Fighters*: the up to four of them who fight that day. *Skirmish*: the old menu of single fights and test presets, kept as a mode of its own. *Hero*: any party member. *Fresh*, *Day* and *CarryOn* are the three modes of the many-fights test (step 4).

## 2. The loop, and why

**As the owner defined it on 2026-12-27, in own words:**

1. The player makes a party of four at 1st level: race, class, feats, spells and a starting kit.
2. He gets it ready: he buys, equips and prepares spells.
3. The party fights three random encounters from the list for its level.
4. After each fight the loot is shared out and the party has two hours of game time to get ready for the next: potions, buffs, other gear, shopping.
5. After the third fight it has a full day to recover: lodging at the books' prices, crafting, earning money, asking around about the next fights, scouting and sabotage, making magic items, long spells, shopping. The next day's fights are fixed beforehand, so that what is learned about them is true.
6. The next day it goes on with three fights, in the same way.
7. From 3rd level on a day has four fights, the time off can be stretched to a week, and the player decides whether to go on earlier.

What the game is played for in the end comes later.

**The day this plan assumes** (R2, R3, R10):

| Clock | What |
|---|---|
| 6:00 | Dawn: the night's rest ends, daily powers return, prayer and study begin |
| 7:00 | The main sessions are done; the morning hour (shop, equip, cast long spells). A campaign starts here |
| 8:00 | First fight, then one minute, then a break of up to two hours, and so on. Three fights end soon after 12:00 at the latest, four soon after 14:00; earlier when the party sets out early (W10) |
| to 22:00 | The rest of the fight day, in town |
| 22:00-6:00 | First night |
| Day off | One day; from 3rd level one to seven. Each has a dawn, a day and a night |
| 6:00 | Dawn of the next fight day |

So the shortest day off gives **two nights and two dawns**.

**Why the game needs it.** Today the loop is a menu and a free reset: pick a fight, win, take loot and XP, level up, and the game rests the party at once, the dead included.

| Topic | Today | By the books, and by the owner |
|---|---|---|
| Start | 3rd level, 1,000 gp, 1,000 gp of component gold for each hero, a stash with 30 cure potions | 1st level, class package or rolled gold (PHB p.24-58, 111) |
| The next fight | The player picks it, sees the whole enemy list and may roll again | The dice pick a day's fights ahead; hidden (owner) |
| Rest | Automatic, free, cannot be refused; full hit points, all slots, all daily powers | 8 hours; 1 hit point per level a night (PHB p.146); spells by each class's rule (PHB p.177-180) |
| Uses per day | In effect per fight | Per day. The owner's day has three fights at levels 1 and 2 and four from 3; the DMG expects about four at party level between two rests (DMG p.49) |
| Death | Undone by the rest | Dead at -10 (PHB p.145); only magic brings anyone back (PHB p.171, DMG p.41) |
| Time | None. Between fights nothing can be cast or drunk | Durations are real time (PHB p.176); casting needs no fight |
| Ability damage, disease | Never heal and never progress, because the daily step never runs | 1 point a day (PHB p.146); a save each day (DMG p.292) |
| Negative levels | Gone with the fight | A save after 24 hours, or a real level is lost (DMG p.293) |
| Preparing spells | Free, after seeing the enemy; choosing a spell even refills a spent slot | An hour after a rest; a spent slot waits for the next day (PHB p.178) |
| Level-up | Several levels in one award; bonus feats at the wrong class levels | One level per award (PHB p.58); feats at the printed levels (PHB p.38, 41, 57) |
| Money | Two pools that never mix; items sell at a wrong estimate | One purse; half price, trade goods in full (PHB p.112) |
| Tests | One fight per job; nothing covers loot, XP, level-up and rest | |

What already follows the books and stays: the XP table, the dungeon tables for levels 1 to 8, awareness and the surprise round, selling at half price, crafting's gold and XP cost, most level-up steps.

## 3. Scope

**In.** Six blocks.

| Block | Steps | What |
|---|---|---|
| 1 Groundwork | 1-15 | 1st-level characters as data, safety nets, the test of many fights, the after-fight flow without windows, three level-up faults, one campaign state, one clock |
| 2 The frame | 16-25 | One purse, campaign and skirmish, the 1st-level start, kits, the day's fights rolled and hidden, the screen between fights, the chain |
| 3 The fight day | 26-33 | What lasts and what ends, time for every duration, actions between fights, the minute after a fight, the two hours; the free rest leaves the fight day |
| 4 The day off by the rules | 34-42 | Armor and care, nights, preparing, daily powers, disease, negative levels, lost levels, the day plan and its screen |
| 5 Death and the town | 43-56 | The store, the list of the dead, more than four members, recruits, raising, hired spells, lodging |
| 6 The switch | 57-58 | The free day off goes; final regression |

**Out: later work, named only.**

- **Usable loot.** Rolled magic items are still for sale only (ITM-016).
- **Treasure by the monster's own entry**, and the DMG's encounter level (ITM-170, ENC-030 to ENC-032).
- **The day off's activities:** Craft and Profession with their income, making mundane and magic items over days (ITM-017), copying spells into a spellbook (CHR-126), Gather Information and Knowledge about the next fights, scouting magic, stealth and sabotage. Their places are ready: one line in the list of day activities (step 41), what the party knows and what was changed in the record of a held fight (step 22).
- **Long-term magic** such as Permanency and Animate Dead. Long spells that exist last through the fight day since step 29.
- **Saving the game.** The state is collected in one object so that saving can follow; step 13 lists what it would need.
- Leaving a fight (ENC-050); foes that act against the party on its day off.
- Paladin and ranger spells (SPL-039). Giving them slots would also arm every enemy paladin and ranger and move soak hashes. Preparation takes its table by class name, so they fit in later.
- Light and other supplies beyond lodging and meals.

**What a player will notice.**

- *After block 1:* fighters, wizards and monks get bonus feats at the right levels; one level per award at most; the multiclass penalty works. A new party no longer inherits the old party's ring counters. Nothing about the level the game starts at.
- *After block 2:* a start menu with "New campaign" and "Skirmish". The campaign starts at 1st level with an honest kit and one small purse; its fights come in days of three or four, hidden, one after another, with a screen between them. Everything is still healed for free after every fight.
- *After block 3 (**the first point worth playing**):* fights follow each other with a real break of up to two hours in which the party casts, drinks, tends and shops, and which it ends when it chooses. Wounds, spent spells and deaths last through the fight day. The day off still restores everything, the dead included, for free.
- *After block 4:* the day off can be planned by the part of the day: bed, care, prayer at two dawns. The free day off still hides what it gives.
- *After block 5:* a store by the book, the list of the dead with the days left for each spell, recruits, a party that can grow above four, hired spells, an inn to pay.
- *After block 6:* nothing is free. A night gives a little back, a cleric gives more. A death costs money or a recruit. Fights are more dangerous in a row than anyone has seen in this game.

## 4. The owner's decisions and the open choices

### 4.1 Decided by the owner, 2026-12-27

| # | Decision | Built in |
|---|---|---|
| W1 | The loop itself, as in section 2: four characters of 1st level; three fights a day, four from level 3; two hours after each fight; a full day off, up to a week from level 3; the next fights fixed ahead | the whole plan |
| W2 | Death is permanent. It is undone only by raise dead, reincarnate, resurrection and the like | 33, 45, 50 to 52, 57 |
| W3 | Spellcasting can be hired at the books' prices | 53, 54 |
| W4 | For each death the party may take in a recruit one level below the dead character, whether or not it could pay for a raise (first "Yes, allow it" for a party that cannot pay, then "Yes, always"; it was open choice O8) | 48, 54 |
| W5 | A 1st-level recruit gets full starting gear; nothing is taken off for what the dead character leaves | 49 |
| W6 | The dead are listed and can be raised later, within each spell's own time limit; Gentle Repose extends it by its rule | 45, 51 |
| W7 | When a dead character is raised after a recruit took its place, the party keeps both | 46, 47, 50 |
| W8 | Sabotage may do only what the books print | later work |
| W9 | A scout who is noticed escapes for now (that the foes are then warned is a reading) | later work |
| W10 | The two hours after a fight are a limit, not a length: the party may set out for the next fight earlier ("May set out early"; it was open choice O2, and the plan had recommended the other answer) | 24, 25, 28, 29, 32, 34 |
| W11 | When the party sets out, the fight begins in the very next round ("Yes, next round"; O4) | 32 |
| W12 | The day off has two nights with a whole free day between them ("Two nights"; O1) | 24, 35, 41, 42 |
| W13 | When all four fighters fall while members are in town, the campaign goes on with those members; it ends only when nobody alive is left ("Yes, go on"; O6) | 47, 57 |
| W14 | Money a recruit does not spend on gear goes to the party's purse ("Yes, to the purse"; O9) | 49 |
| W15 | Starting a practice fight ends the running campaign, after a warning ("Yes, end it"; O7) | 17 |
| W16 | Asking around: each character has one Gather Information check an evening against each of the next day's fights; 15 tells the kind of creature, 20 their number as well, 25 what stands out as well ("the gather information ladder is fine") | later work |
| W17 | The foes leave the party alone on its day off, for now ("Yes, for now") | later work |

**Readings of the owner's words that were told to them,** and that they can overrule: the "list for its level" is the DMG's dungeon encounter table of the party's level; "reaches level 3" is the party's average; the next fights are rolled when the day off begins; the kit is the class package or rolled gold, the player's choice; the town is one metropolis; the game should one day keep the party between sessions; a total defeat ends the campaign.

### 4.2 Open choices

**None stops a step before the one named.** The plan runs on the recommended option; the last column says what another answer would change. Two are left. O1, O2, O4 and O6 to O9 were decided by the owner on 2026-12-27 and are W4 and W10 to W15 above. O5 and O10 ask what the books say, which the owner has delegated: they are settled as the readings R30 (the party's level is rounded down) and R47 (what reincarnate changes), told to the owner on 2026-12-27, who may overrule them.

| # | Question | Options, recommended first | Step | Another answer changes |
|---|---|---|---|---|
| O3 | May a fight day be stopped after one or two fights? | (a) No, as the loop says; asked again with the numbers of step 31. (b) Yes | 24, 33 | (b) adds a button to the break. With permanent death at 1st level, a forced third fight with two heroes down is the likeliest end of a campaign |
| O11 | When does the day off stop healing for free? | (a) At the switch, all at once, after a death has an answer. (b) Already at step 42; only the dead still come back free until step 57 | 42, 57 | (b) one small commit in step 42. The day off would then be real to play one block earlier |

P1, P4 and P11 are the older names of three readings; in section 5 they are R37, R40 and R47.

## 5. The rules applied and the readings

Each step confirms the pages it names in the book before it builds.

### The rules

| Topic | The rule, in own words | Page | Step |
|---|---|---|---|
| Pace | About four fights at party level between rests, each using about a fifth of the party's means; about 13 per level gained. The owner's day has three at levels 1 and 2 and four from 3 | DMG 41, 49 | 9, 22, 58 |
| XP | Each character's own level against each monster's rating, divided by the party's size | DMG 37-38 | unchanged |
| One level per award | What would carry a character past the next level stops 1 XP short of the one after; the rest is lost | PHB 58 | 11 |
| Multiclass penalty | The favored class is left out (for a human or half-elf, the highest). Each other class two or more levels below the highest remaining one costs 20%, added up | PHB 60 | 12 |
| Bonus feats | Fighter 1, 2 and every even level; monk 1, 2, 6; wizard 5, 10, 15, 20 | PHB 38, 41, 57 | 10 |
| Skill points | Fourfold at 1st character level only; by the lasting Intelligence, the level's own increase included | PHB 58-59 | 10 |
| Duration | Real time; a spell ends when its time is up. A dispelled one ends as if its time had run out | PHB 176, 223 | 27, 29 |
| Rounds | 6 seconds: 10 a minute, 600 an hour, 14,400 a day | PHB 138 | 14, 29 |
| Rage's fatigue | Ends with the encounter | PHB 25 | 28 |
| Petrified | Until reversed | PHB 311 | 28 |
| A curse | Until removed by the spells that remove it; an ability penalty, not ability damage, and never below 1 | PHB 203, DMG 290 | 28 |
| Wild shape | Hours by druid level | PHB 37 | 29 |
| Nonlethal damage | Heals 1 per character level each hour | PHB 146 | 29 |
| Casting outside a fight | Same slot, components and casting time | PHB 169-176 | 30 |
| Magic items | A standard action unless the item says otherwise; a potion for an unconscious creature takes a full round | PHB 142, DMG 229 | 30 |
| Dying | Each round 10% to become stable, else 1 hit point lost; dead at -10. First aid, Heal DC 15, may be tried again | PHB 145 | 31 |
| Stable, tended | Each hour 10% to wake, then disabled; heals naturally even while out | PHB 146 | 31 |
| Stable, untended | Each hour 10% to wake, else 1 hit point lost, and no natural healing. Once awake, each day 10% to start healing, else 1 hit point lost | PHB 146 | 31 |
| Donning armor | Table 7-7; see step 34 | PHB 123 | 34 |
| Taking 10 | Allowed when nobody threatens or distracts | PHB 65 | 34 |
| Long-term care | Heal DC 15, 8 hours of light work, up to six patients, never oneself; doubles natural healing | PHB 75-76 | 34, 35 |
| Treating disease and poison | The healer's check replaces the save if higher. For a disease it takes 10 minutes, after 8 hours of rest | PHB 75-76, DMG 293 | 34, 38 |
| Night's rest | 8 hours: 1 hit point per level and 1 point for each damaged ability. A whole day and night in bed: double. Drain never returns | PHB 146, 76, 304 | 35 |
| Fatigue, exhaustion | Fatigue ends after 8 hours of complete rest; exhaustion becomes fatigue after 1 | PHB 308 | 35 |
| Wizard | 8 hours of rest; then 1 hour for all spells, at least 15 minutes for a part | PHB 177-178 | 36 |
| Sorcerer, bard | The same rest, then 15 minutes | PHB 179 | 36 |
| Cleric, druid, adept | No rest; 1 hour at one fixed hour each day, dawn in this game | PHB 179-180 | 36 |
| The 8-hour rule | Spells cast in the last 8 hours count against the new day, for every caster. Cannot arise here: nobody acts in the night | PHB 178-180 | 36, not built |
| Open and spent slots | A slot left open can be filled later that day; a spent one waits for the next day | PHB 178 | 36 |
| Uses per day | Rage, turning, smite, bardic music, wild shape, lay on hands, Stunning Fist, domain powers | PHB 25, 29, 33, 35-37, 42, 44, 101, 185-189 | 37 |
| Disease | A save on exposure; damage after the incubation; then one save a day. Two successes in a row end it, three for devil chills; mummy rot never ends by saves | DMG 292-293 | 38 |
| Negative levels | One slot less at the highest level at the next preparation. After 24 hours one Fortitude save each; a failure costs a level. As many as levels is death. Enervation's go after caster-level hours, at most 15, with no save | DMG 293, PHB 226 | 39 |
| Losing a level | Hit Die, attack, saves, class abilities, and that level's ability increase, ranks and feat. If unknown: 1 point of the highest score and ranks of the highest skills. XP to the middle of the new level. Below 1st: death, for a drain | DMG 293, 296 | 40 |
| Death and XP | Who dies in the fight has a share, paid only after returning and after the level loss | DMG 37, 41 | 33, 50 |
| Encounters | The dungeon table that fits the party's level; a row the game cannot fill is rolled again (R35, a delegated reading) | DMG 77-80 | 21, 22 |
| Starting packages | Feats, skills, spells, gear and a little gold for each class, as suggestions; 4 ranks in each chosen skill | PHB 24-58 | 1, 19 |
| Rolled gold | Dice by class instead of a package; one outfit free | PHB 111 | 19, 20 |
| Buying at creation, in town | Buying takes no printed time; at creation no town is needed | PHB 111, DMG 98 | 20, 43 |
| Coins | 10 cp to the sp, 10 sp to the gp; a costly component must be owned | PHB 112, 174 | 16 |
| Coming back | One level less, XP midway through the new level; at 1st level 2 Constitution less instead. No mortal magic mends either; a level is earned again, Constitution only by a level's ability increase. The soul may refuse | PHB 171, DMG 41 | 50 |
| Raise dead | Clr 5, 1 minute, touch, 5,000 gp. Dead at most 1 day per caster level. Hit points equal to Hit Dice; scores at 0 become 1; ordinary poison and disease end, curses and magical disease stay; each spell still prepared, or unused spontaneous slot, is lost half the time. Body whole. Not after a death effect, not if turned undead, not of old age | PHB 268 | 45, 51 |
| Reincarnate | Drd 4, 10 minutes and 1 hour, 1,000 gp, within one week. New young body from a d% table; all bodily ills gone. Old racial adjustments out, the table's Strength, Dexterity and Constitution in. Class, attack, saves, hit points, feats, ranks stay; then one level less, or 2 off the new Constitution. The form's own abilities, not its language. Same bars as raise dead; the body need not be whole | PHB 270 | 45, 52 |
| Resurrection | Clr 7, 10 minutes, 10,000 gp, 10 years per caster level. Full hit points, health and spells; same level loss. Works after a death effect and on any remains | PHB 272 | 45, 50 |
| Gentle repose | Clr 2, Sor/Wiz 3, touch, 1 day per level. Days under it do not count toward the limit | PHB 235 | 45, 51 |
| Replacement | Normally the start of the level below the dead character's. Table 5-1's wealth, less what the dead one leaves; changed by the party's own percentage when that is over 20% off the table. At most half on one item, a quarter on consumables | DMG 42, 135, 199 | 48, 49 |
| Table 5-1 | 900, 2,700, 5,400, 9,000, 13,000, 19,000, 27,000 gp at levels 2 to 8. No row for 1st | DMG 135 | 49 |
| Selling | Half the listed price; gems, jewelry and art at full value | PHB 112 | 43 |
| Town | Metropolis: nothing above 100,000 gp; ready cash 125 million gp and more, so never a limit here | DMG 137 | 43 |
| Scroll and wand price | Base price plus the component's cost for each charge, plus 5 gp per XP | DMG 285 | 44 |
| Hired spell | Caster level x spell level x 10 gp (0-level: x 5 gp), plus the material, a tenth of a focus (not a divine one), 5 gp per XP. At the caster's place, generally a day later or more. Raise dead at caster level 9: 5,450 gp; reincarnate at 7: 1,280 gp | PHB 129, 132; DMG 41, 107 | 53 |
| Casters in a metropolis | Highest cleric, druid, bard: 1d6 + 12; wizard, sorcerer: 1d4 + 12; paladin, ranger: 1d3 + 12; four rolls each. So 13th level is certain for all of them | DMG 139 | 53 |
| Lodging | Inn 2 sp, 5 sp, 2 gp a day; meals 1, 3, 5 sp. Quality has no rule effect | PHB 129, 131 | 55 |
| Going without food | 3 days without harm, then a daily Constitution check | DMG 304 | 55 |

### Readings of the books' silences

These are delegated RAW readings unless the row says that the words are the owner's. When its step is built, each goes into `docs/systems/RULES_COVERAGE.md` 4.1 with its date, and the owner can overrule it. **Rows marked with an asterisk are the ones the owner should hear before the build.**

| # | Reading | Support | Step |
|---|---|---|---|
| R1 | Daily powers renew once each calendar day at a fixed hour, without rest | Uses are counted by the day and nothing ties them to sleep | 37 |
| R2 | The day turns at dawn, 6:00, for powers, items' daily uses and prepared spells alike | DMG p.281 (the rest of a day lasts until the next sunrise), DMG p.219 (an item's daily power), PHB p.179 (every divine caster prays at a chosen part of the day, dawn first among the common ones; a deity may set the time), PHB p.32 (a cleric's usual hours: dawn or noon for good ones, dusk or midnight for evil ones); looked up in step 14 | 14, 36, 37 |
| R3 | A campaign starts at 7:00 of a fight day with spells prepared. Fights begin at 8:00; the night is 22:00 to 6:00 | None but R2; it leaves an hour to prepare, and gives day 1 the shape of every later fight day | 14, 24, 35 |
| R4 | XP is credited after each encounter, as today | DMG p.36 allows any moment; the owner's loop shares the loot after each fight | unchanged |
| R5 | A level gained between fights raises maximum and current hit points at once; its new spell slots open at the next main preparation, so at the next dawn | PHB p.58 (gained at once), p.178 (slots are filled by preparing) | 36 |
| R6 | A character who dies in the fight is counted in the division and its share is held; it is paid after a return, and lost if there is none. One who was dead before is not counted | DMG p.37, 41 | 33, 50 |
| R7 | Every divine caster prays at dawn; the hour cannot be set | PHB p.32, 179-180. Fights begin at 8:00, so prayer is never missed | 36 |
| R8* | One main preparation a day, however often a character sleeps. The shortest day off has two dawns, so two | PHB p.178-179 speaks of daily limits. It changes how the game feels | 36 |
| R9 | One night's natural healing in 24 hours. A whole day in bed replaces that night's healing, it does not add to it | PHB p.76, 146, DMG p.289 | 35 |
| R10 | A full day off is a whole calendar day after the fight day, so there are two nights and two dawns before the next fight. **Decided by the owner on 2026-12-27 (W12)** | The owner's words "a full day" and "the next day", and the answer "Two nights". It decides the balance | 24, 35, 41 |
| R11 | One minute passes after every fight before anyone loots | Already recorded for poison, 2026-11-16 | 31 |
| R12 | Summoned creatures are gone when the fight ends; one with a duration of hours will need an exception when it is built. **One rare case is not by the book since W10 and is not built:** an extended summons of a caster of 6th level or higher can have a few rounds left after the minute, and a party that sets out at once would still have the creature for those rounds. Step 28 files it as an issue and records it as not built | At these levels they last rounds (PHB p.173, 285); the minute outlasts all but an extended one (PHB p.94) | 28 |
| R13 | A dominated or charmed hero whose master is dead or gone acts for himself; the spell runs on | PHB p.224: the orders come from the caster | 28 |
| R14 | A caster stops concentrating when the fight ends unless the player keeps it up; the effect then runs its tail, which ends in the break | PHB p.176 | 28 |
| R15 | The two hours begin when the minute after the fight is over and somebody can act | The owner's "after each fight" | 31 |
| R16 | A carrier exposed again to the same disease rolls, but a failure adds nothing | DMG p.292: one save and one damage entry a day | 38 |
| R17 | Several negative levels are saved against in the order gained, each at its own time | DMG p.293 | 39 |
| R18 | A lost level whose gain was not recorded costs the class die's average plus the Constitution modifier | None; a fallback only, and rare | 40 |
| R19 | Whenever the party sets out, the fight begins in the round after its last action, so a spell of rounds or of a minute cast just before is still running. **Decided by the owner on 2026-12-27 (W11)** | The party knows when the next fight comes and no rule gives a gap. It makes round-long buffs useful, for the party only | 32 |
| R20 | A week is seven dawns, counted from the campaign's first. A long day off can renew weekly uses | None; the simplest count | 37 |
| R21 | Long tasks of several members (armor, preparing, long castings, treating a disease) run side by side and cost the longest time, not the sum. Short actions run one after another | None | 30, 34, 36 |
| R22 | A disease's day is 24 hours from the exposure, not the next dawn | DMG p.292 | 38 |
| R23 | What is not taken when the loot window closes is lost, for good; the party's own dropped or disarmed gear comes along by itself | None; the owner's loop never returns to a field | 28 |
| R24 | The two hours are the longest a break may last. The party may start the next fight at any moment of it, and whatever is still running then is running in the fight: its own spells, and what the foes did to it. **Decided by the owner on 2026-12-27 (W10)** | The owner's answer "May set out early"; before it the plan had read the two hours as a length. Durations are real time (PHB p.176) | 24, 25, 28, 29, 32 |
| R25 | The rest of a fight day after its last fight is town time: healing, shopping, ordering spells, and eight hours of care if eight hours are left before 22:00. It holds no other day's work | None | 34, 41 |
| R26 | Buying and selling take no time and no part of the day, in the break too | No time is printed; DMG p.98 speaks only of quick shopping in a city; the owner wants buying in the break | 32, 41, 43 |
| R27 | A living member who cannot act when the break ends stays behind and has no XP share | DMG p.37: shares go to those who take part | 31 |
| R28 | Care given for eight hours of a day doubles the healing of that day's bed rest and of the following night | PHB p.75-76 | 34, 35 |
| R29 | The number of a day's fights and their contents are fixed when the day is rolled. A level gained later adds no fight, and stretching the day off changes nothing | Follows from the owner's "fixed beforehand" | 22, 41 |
| R30 | Party level is the average of the living members (from step 47 on, of the last line-up), rounded down. The same number picks the table and decides three or four fights. Levels 3, 3, 3 and 2 are party level 2: table 2 and three fights. Told to the owner on 2026-12-27 | PHB p.304: a fraction is rounded down, also at a half or more, unless a rule says otherwise; DMG p.48 makes the party's level the average of all its members' levels, p.77 matches the dungeon's level to it, and neither says how to round (corrected 2026-12-28, step 22; it said that the DMG gives no formula). One number for both avoids a party on table 3 with three fights. The game rounded to the nearest until step 22 (`Mathf.RoundToInt`) | 22, 33, 47 |
| R31 | A player may take any package of the class, whatever the character's race | PHB p.24: packages are linked to a race but are suggestions, and parts may be taken | 19 |
| R32 | Starting gold, rolled or from a package, goes into the party's one purse | PHB p.167-168 suggests a party fund | 20 |
| R33 | With rolled gold nothing is free but one outfit, and a wizard's spellbook; the component pouch and holy symbol are bought; a druid's holly and mistletoe cost nothing, but he takes them from the store (0 gp) | PHB p.111; p.57 for the book; p.130 for the sprigs | 19 |
| R34 | At creation the store sells its goods without regard to a town, magic items too (*corrected 2026-12-28 in step 20; it said "mundane goods"*) | PHB p.111: buying at creation is an abstraction; p.112: what the chapter does not describe can be bought up to 3,000 gp as a general rule, and nothing excepts a new character | 20 |
| R35 | A row that names a creature the game lacks is rolled again | The books are silent on a creature the game lacks. By analogy with DMG p.77, where a result that does not suit a wandering roll is rerolled; DMG p.78 rolls again only where the row itself points to a neighbouring level's table (corrected 2026-12-28, step 21) | 22 |
| R36 | The day off can be ended on any morning at every level; stretching it past one day needs party level 3 | Owner, point 7 of the loop | 41 |
| R37 | (P1) A recruit is offered for each dead character, whether or not the party could pay for a raise, with both prices shown; one recruit for each death. **Decided by the owner on 2026-12-27 (W4)** | The owner; the DMG leaves the way a new character joins to the Dungeon Master (p.42) | 48, 54 |
| R38* | The recruit joins at the next dawn in town | **None in the books.** It keeps a fight day a fight day, and matches the usual day's wait for a hired caster (PHB p.132) | 48 |
| R39 | What the dead character leaves is counted once, at the moment of death: carried gear at what it would sell for, coins and trade goods in full. Selling, stripping or keeping it afterwards changes nothing. The shared purse and stash are nobody's estate | DMG p.42's own example counts the sale proceeds | 45, 49 |
| R40 | (P4) A recruit's unspent allowance goes to the party's purse as coin. **Decided by the owner on 2026-12-27 (W14)** | Not said in the books. Any other rule would need a second purse again | 49 |
| R41 | The 20% test compares all living members' gear, the stash and the purse with the sum of Table 5-1 for their levels. A 1st-level member counts with 0 on both sides | The table has no 1st-level row (DMG p.135) | 49 |
| R42 | Negative levels end with death and do not come back with the character | Raise dead lists what stays, and they are not on it; returning with them could kill at once | 50 |
| R43 | Running spells on a character end when it is entered in the list of the dead | A dead creature is no longer the legal target they were cast on. Needed because spell bonuses sit in the raw scores (fact D3) | 45 |
| R44 | Drain to 0 is treated like damage to 0: the score returns as 1 | Raise dead speaks of damage; a character with Constitution drained to 0 could else never be raised | 50 |
| R45 | A lost prepared spell leaves a used slot | PHB p.268 says this for spontaneous slots; the prepared case follows it | 51 |
| R46 | A new body does not change hit points; the later loss of a level or 2 Constitution does | Reincarnate says hit points are unchanged and names those losses separately (PHB p.270). The general rule (Constitution moves hit points, PHB p.10) yields to the spell | 52 |
| R47 | (P11) Only Strength, Dexterity and Constitution change; Intelligence, Wisdom and Charisma keep the old race's adjustment. The form gives its traits but no racial Hit Dice, their skills or feats, and no level adjustment. A d% of 100 is rolled again. Told to the owner on 2026-12-27 | PHB p.270 speaks of the three scores and says class, attack, saves, hit points, feats and ranks stay. "Other" is the Dungeon Master's choice | 52 |
| R48 | Native outsiders may be raised, reincarnated, resurrected | MM p.313 against PHB p.272; SPL-528 proposes it | 50 |
| R49 | The town has a caster of every spellcasting class up to 13th level; nobody rolls for a higher one | The lowest possible result of DMG p.139 | 53 |
| R50 | Spells above 3,000 gp in all are for sale | PHB p.129 leaves it to the Dungeon Master; the owner's ruling is that leave | 53 |
| R51 | A hired spell is paid when ordered and cast 24 hours later. If it cannot be cast then, all money comes back | PHB p.132 gives the wait, not the payment | 53 |
| R52 | Everyone in town pays for a calendar day once, when the day turns. The dead pay nothing | Prices are per day (PHB p.129) | 55 |
| R53 | **Cannot pay: the books are silent.** Each character falls to the best quality the purse still covers; under 3 sp a head, meals come before the bed; a night without a bed has no effect. Days without a meal are counted, and from the fourth DMG p.304 applies | Sleeping rough has no printed penalty; hunger has | 55 |
| R54 | Characters who stay behind on a fight day are in town and do nothing the game rolls for | DMG p.37 gives XP to those who took part | 47 |
| R55 | When all four fighters fall while members are in town, the campaign goes on with those members (**decided by the owner on 2026-12-27, W13**). All four count as dead at that moment, those who were down but alive included, and their bodies and gear come back to town: that part is the plan's reading, told to the owner and not objected to | None in the books. Nobody is left to help the helpless, and the plan has no other place where a body could lie | 47 |
| R56 | A recruit for a 1st-level death is 1st level | The books give no level below it | 48 |

"Willing" (PHB p.171) is the player's yes for a party member and always no for a raise by an enemy.

## 6. Step classes and how each is proven

| Class | Meaning | Proof |
|---|---|---|
| TESTS | Tests or harness only; no game file but the harness partial and editor-only accessors | Every existing hash equal; static verdicts unchanged |
| PURE | No behaviour change | Every hash of `rules/*`, `smoke/*` and the three soaks equal, **and** the nets below |
| NEUTRAL | Adds what the default does not use | As PURE |
| BETWEEN | Changes the game between fights only | Every single-fight hash equal; its own tests; campaign legs move only where the step says so |
| NARROW | Changes named situations, in fights or at level-ups | Targeted tests; every moved hash placed on the named change |
| REGRESSION | Runs only | Section 10 |

**What "no rule change" means here.** Two facts about the harness decide it.

1. *The trace closes before the loot step.* `CurrentPhase`'s setter decides the job (`Decide`, Run:470) and sets `Trace.Closed`. The treasure is rolled later in the same call (End:308). So an equal hash proves nothing about loot, XP, level-ups or rest. **That proof comes only from the nets.**
2. *The last snapshot is taken after that.* `Finalize` emits the "end" event with every creature's hit points, nonlethal damage, position, conditions and state (Run:2024, `ScenarioTrace.cs:438`), and that event is in the hash. It runs a frame after the victory. So **anything done to a creature between the victory and that snapshot moves nearly every hash**, although the trace is closed. In a single-fight job nothing may touch a creature after the victory but what touches it today.

**The nets.**

| Net | Step | Shows |
|---|---|---|
| Behaviour tests for rest, reset and fight end | 2 | What the methods do, in place of pins on their source text |
| Golden record of level-ups through today's windows | 3 | Every class, every level, to the letter |
| Many-fights legs through today's windows | 4 | The whole chain from loot to the next fight |

In each split step, break one line on purpose and see a net turn red.

**Baseline A** is the many-fights test on today's rules (step 9). **Baseline B** is the same after the three level-up faults (step 12). Steps 13 and 14 must leave B equal, and so must every later step but those that say otherwise: `campaign/dmg-dungeon` stays in the skirmish and in **Fresh** mode (the full rest after every fight) to the end. The new rules are measured on `campaign/owner-day` (step 25), in campaign mode: in **Day** mode from step 29 (nothing is given between the fights of a day; the full rest stands in for the day off) and in **CarryOn** mode from step 36 (nothing is given at all). From step 33 on Day mode is what the game does, from step 57 on CarryOn is.

**The full set** means `rules/*` and `smoke/*` at seeds 1-5 and the three soaks, each soak as its own batch with `perSession=10`: `soak/dmg-random-encounters` 1-50, `soak/dmg-casters` 1-49, `soak/dmg-specials` 1-48. Never `soak/*` or `soak/dmg-*`. The campaign soak is always its own batch too.

**Light steps** (the owner, 2026-12-28, who asked for fewer test runs between the steps; in block 1 they took most of a step's time). A light step runs both static passes, its own tests and scenarios, `smoke/*` at seeds 1-5, `rules/*` at seed 1, and seeds 1-3 of the campaign yardstick (A1 and A3). It leaves the full set, the fair-information runs, the whole campaign runs and the decision time to the next step that runs the full set, and that step places every moved hash on the step that moved it. In a light step the proof of its class is read with these runs. NARROW steps, regressions and the last step of a block always run the full set. In block 2 the light steps are 17 to 20 and 22 to 24; steps 21 and 25 run the full set. In block 3 the light passes are step 26, step 27 part 1, step 28 part 1, step 29, step 30 part 1, step 31 and step 32; step 27 part 2, step 28 part 2, step 30 part 2 and step 33 run the full set. Each step's row in `docs/TESTING.md` 3.2 says which runs were made.

**Two modes of play protect the old hashes.** Since step 17 the game knows the skirmish and the campaign. The harness, the static suites and the test presets run in the skirmish, which keeps its preset fights and its free rest for good. A BETWEEN step after step 17 that moves a hash of `rules/*`, `smoke/*` or a soak has reached into the skirmish by mistake.

**Every step:** `bash tools/compile_check.sh` with 0 errors and the warning baseline of the launch day; docs and issues true in the same commit; Unity-made `.meta` files; a new static suite gets its entry in `tools/tests/static-suites.json`; grep `Tests` before renaming a member (TST-006); no scenario in a Play session that ran static suites; "not verified in Play mode" in the commit body where true. New state on a creature is cleared in `ResetForNewCreature` or `ResetCharacterSlotForSpawn`. A rule never reads `IsControllable`.

## 7. The step table

"Slug" is the step's short key; it never changes when a step moves. "Old hashes" means `rules/*`, `smoke/*` and the three soaks. The owner's open choices are listed by step in section 4.2.

| # | Name | Slug | Block | Class | Depends on | Old hashes that may move |
|---|---|---|---|---|---|---|
| 1 | Ready-made characters of 1st level | `frame-ready-1st` | 1 | NEUTRAL | - | none |
| 2 | Behaviour tests for rest, reset and fight end | `gl-net` | 1 | TESTS | - | none |
| 3 | Level-up golden record | `gl-levelup-golden` | 1 | TESTS | 1 | none |
| 4 | Legs: one party, several fights | `gl-legs` | 1 | TESTS | 1, 2 | none |
| 5 | Treasure, loot and XP without windows | `gl-spoils` | 1 | PURE | 2, 4 | none |
| 6 | Level-up rules out of the windows | `gl-levelup-core` | 1 | PURE | 3 | none |
| 7 | The level-up decider and the test's policy | `gl-levelup-policy` | 1 | NEUTRAL | 5, 6 | none |
| 8 | The rest in named parts | `gl-rest` | 1 | PURE | 2, 5 | none |
| 9 | The campaign soak and baseline A | `gl-soak` | 1 | TESTS | 1, 7, 8 | none |
| 10 | Bonus feats and skill points at the right level | `gl-chr133` | 1 | NARROW | 9 | none |
| 11 | One level for each award | `gl-chr080` | 1 | NARROW | 9 | none |
| 12 | The multiclass penalty, and baseline B | `gl-chr058` | 1 | NARROW | 10, 11 | none |
| 13 | One campaign state | `gl-state` | 1 | PURE but one named leak | 8, 12 | none |
| 14 | One clock | `gl-clock` | 1 | NEUTRAL | 13 | none |
| 15 | Midpoint regression | `gl-close` | 1 | REGRESSION | 1-14 | none |
| 16 | One purse | `town-purse` | 2 | NARROW | 13, 15 | jobs where two party members pay for components in one fight, or one pays more than the party has |
| 17 | Campaign and skirmish | `frame-mode` | 2 | BETWEEN | 13, 15, 16 | none |
| 18 | A campaign starts at 1st level | `frame-start-1st` | 2 | BETWEEN | 1, 10, 11, 17 | none |
| 19 | Starting kits as data | `frame-kit-rules` | 2 | NEUTRAL | 1 | none |
| 20 | The kit choice, and the free riches go | `frame-kit-choice` | 2 | BETWEEN | 13, 16, 18, 19 | none |
| 21 | Faults of the encounter tables | `frame-tables` | 2 | NARROW, two commits | 15 | a rare seed of `soak/dmg-random-encounters` |
| 22 | The day's fights, rolled and held | `frame-day-list` | 2 | NEUTRAL; the rounding of the party's level NARROW (own commit) | 13, 14, 21 | none: the rounding moves nothing while a party's levels are even |
| 23 | The screen between fights, as a frame | `frame-camp` | 2 | NEUTRAL | 14, 17 | none |
| 24 | The chain | `frame-chain` | 2 | BETWEEN | 5, 8, 13, 14, 20, 22, 23 | none |
| 25 | The test plays the owner's day | `frame-day-test` | 2 | TESTS | 4, 7, 9, 14, 24 | none |
| 26 | Battlefield cleanup and full restore apart | `day-split` | 3 | BETWEEN (one fault) | 8, 15 | none |
| 27 | A spell's end ends all of it | `day-effect-ends` | 3 | NARROW | 26 | a few: Divine Power, Death Ward and the like, or a dispel, ending in a fight |
| 28 | What ends with the fight, what lasts | `day-conditions` | 3 | NARROW | 27 | petrification jobs (the logged rounds); Bestow Curse jobs (own commit) |
| 29 | Time passes for a creature | `day-time`, `gl-elapse` | 3 | BETWEEN | 14, 25, 27, 28 | none |
| 30 | One action, outside a fight | `day-actions-core` | 3 | BETWEEN, one NARROW commit | 29 | none in the step; jobs with the store wands in the commit after it (ITM-442, ITM-445) |
| 31 | The minute after the fight | `day-minute` | 3 | BETWEEN | 5, 28, 29, 30 | none |
| 32 | The break and morning panel | `day-break` (was `day-camp`) | 3 | BETWEEN | 14, 23, 24, 30, 31 | none |
| 33 | The fallen, and the free rest moves to the day off | `day-fallen` (from `day-switch`) | 3 | BETWEEN | 22, 24, 26-32 | none |
| 34 | Armor, gear and the Heal skill | `day-gear-care` | 4 | BETWEEN | 30, 32 | none |
| 35 | A night's rest | `day-rest` | 4 | BETWEEN | 14, 29, 31, 34 | none |
| 36 | Preparing spells takes time | `day-prepare` | 4 | BETWEEN | 32, 35 | none |
| 37 | Daily powers by the day | `day-powers` | 4 | BETWEEN | 29 | none |
| 38 | Disease by the day | `day-disease` | 4 | NARROW | 34, 35 | a few: a second infection by the same disease |
| 39 | Negative levels last a day | `day-negative-levels` | 4 | NARROW | 29, 36 | energy drain jobs (CRE-463, own commit) |
| 40 | Losing a level | `day-level-loss` | 4 | BETWEEN | 6, 39 | none |
| 41 | The day plan | `frame-day-plan` | 4 | BETWEEN | 14, 29, 34, 35, 36 | none |
| 42 | The day off as a screen | `frame-day-off` | 4 | BETWEEN | 32, 35, 36, 41 | none |
| 43 | The store by the rules | `town-store` | 5 | BETWEEN | 16, 32 | none |
| 44 | Scrolls and wands at their full price | `town-scroll-price` | 5 | BETWEEN | 16 | none expected |
| 45 | The list of the dead | `dead-list` | 5 | BETWEEN | 27, 33, 43 | none |
| 46 | Members off the field | `roster-bench` | 5 | PURE | 29, 45 | none |
| 47 | Four for a fight day | `roster-lineup` | 5 | BETWEEN | 22, 46 | none |
| 48 | A recruit | `recruit-make` | 5 | BETWEEN | 7, 11, 18, 45, 46 | none |
| 49 | The recruit's gear | `recruit-gear` | 5 | BETWEEN | 19, 20, 43, 45, 48 | none |
| 50 | Coming back: the rules | `dead-return` | 5 | BETWEEN | 30, 39, 40, 45, 46 | none |
| 51 | Raise Dead and Gentle Repose | `dead-raise` | 5 | BETWEEN | 44, 47, 50 | none if the fill rule holds |
| 52 | Reincarnate | `dead-reincarnate` | 5 | BETWEEN | 51 | none if the fill rule holds |
| 53 | Hired spells: rules and orders | `town-spells` | 5 | BETWEEN | 14, 16, 30, 48, 51, 52 | none |
| 54 | Hired spells: the screen | `town-spells-ui` | 5 | BETWEEN | 42, 45, 53 | none |
| 55 | Lodging and meals | `town-lodging` | 5 | BETWEEN | 14, 16, 42, 46 | none |
| 56 | Regression of the town | `town-close` | 5 | REGRESSION | 16-55 | none new |
| 57 | The free rest goes | `day-switch` | 6 | BETWEEN | 34-42, 45-50, 53, 56 | none |
| 58 | Final regression, and the owner's day | `day-regression` | 6 | REGRESSION | all | none |

## 8. The steps

### 8.0 Facts every step must know

#### Traps in the after-fight flow and the harness

1. **Caller names are part of the trace hash.** On the change to `CombatOver` the harness writes the three nearest `GameManager` frames into the job's reason (`Tests/Scenarios/ScenarioChecks.cs:621`, `:638`; frames from `ScenarioTrace.cs`, `CallerFrames`), and `Decide` emits it in the hashed "decision" event (Run:479). `DeclaredOutcome` reads the names too (`ScenarioChecks.cs:646`). Renaming `HandleCombatVictoryDetected`, `HandleCombatDefeatDetected` or `EvaluateCombatEnd`, or putting a new `GameManager` method between them and the phase change, moves the hash of **every won or lost job**. No step touches End:37-74, or End:284-333 above the call at End:308.
2. **The trace closes before the loot step, but the last snapshot comes after it** (section 6). An equal hash proves nothing about loot, XP or rest; and nothing new may touch a creature between the victory and that snapshot.
3. **The harness ignores errors after the fight.** The log handler returns when `job.Halting` is set (Run:1807). Every between-fights stage needs its own error count.
4. **The fourfold skill points hide behind the bonus feat fault** (step 10).
5. **The rest counts.** `RingUseTracker.OnRest` adds one to the rest count and renews weekly uses at seven (`Equipment/Rings/RingUseTracker.cs:176-180`). Two rests for one night would be a rule change until step 37 removes the counter. The harness rests the party after every job (Run:2221), so a campaign leg must skip that rest.
6. **A clean world is not what the game leaves.** After a rest, `NPCs` still holds the destroyed summons (GM:882-896 never removes them; `EnsureNPCPoolSize` does at the next spawn, `_Core/GameManager.NPCSetup.cs:65-83`). `CleanCheck` calls that a dirty session (Run:1465). Legs need a milder check.
7. **A new file with `Time.frameCount` in a log line fails `CombatPacingTests`** (exact allowlist).

#### Every pin on the methods the plan moves

| Suite, line | What it pins | Plan |
|---|---|---|
| *Gone since step 8:* the pins of `ActionLimitRulesTests` and `SummonDespawnTimingTests` on the text of `RestorePartyAfterCombat` | `rules/gl-rest-started-casting`, `rules/gl-rest-summon-links` | |
| `SummonDespawnTimingTests.cs:730-733`, `:734-737` | The same order in `StartNewPartyAfterDefeat` and `Harness_ResetWorld` | Kept true: both methods stay, each with its own loop |
| `Tests/Character/NpcSlotReuseTests.cs:676-680`, `:750-754`, `:790-794` | `ResetCombatStateForNextEncounter` contains `c?.Memory.Clear()`, `PCs[i].Memory.Clear()`, `PCs[i].SetElevation(0,` and `PCs[i].AerialFlight.Clear()` | Step 2 writes the behaviour test; a pin goes only with the step that moves its code |
| `Tests/Combat/PoisonTimingTests.cs:374-398` | Order in `HandleCombatVictoryDetected`, `HandleCombatDefeatDetected` and `OnCombatEnded`: phase, poison, recheck, then `BeginPostCombatLootCollection();` | Kept true for the whole plan |
| `Tests/Encounters/PostCombatTreasureTests.cs:235-241` | `OnCombatEnded` captures the enemies before the cleanup, then calls `BeginPostCombatLootCollection();` | Kept true |
| `Tests/Combat/CombatPacingTests.cs:483-487` | `TurnControl.CombatEnded();` right after the phase in both handlers; present in `OnCombatEnded` and the reset | Kept true |
| `CombatPacingTests.cs:546-552` | One clock read each in `OnCombatEnded`, `HandleCombatVictoryDetected`, `HandleCombatDefeatDetected`, `ResetPostCombatLootCollectionState`, `BeginPostCombatLootCollection` | The `frame=` log line stays in each |
| `Tests/UI/PresentationHoldTests.cs:79-82`, `:83-86` | The loot file contains `CombatPresentation.WhenDrained(`; the reset, the halt and `Harness_ResetWorld` clear the presentation | Step 5 points the first at the UI decider's file in the same commit |

**Reflection by name** that must keep working:

- `CaptureDefeatedEnemiesSnapshotForXP`, `GatherPostCombatLootEntries`, `TryTransferLootItemInstanceToStash` (`Tests/Inventory/PostCombatLootCollectionTests.cs:107-118`).
- `ClearDefeatedEnemies`, `SetupEnemyEncounter`, `CaptureDefeatedEnemiesSnapshotForXP`, `GatherLootFromDefeatedEnemies` (`PostCombatTreasureTests.cs:85-102`), and the type `List<LootCollectionUI.LootStackEntry>`, so the nested types stay where they are.
- `_activeSummons` (`ControlWardTests.cs:397`, `MagicCircleRulesTests.cs:704`, `ProtectionFromAlignmentTests.cs:375`), `_summonedAllies`, `_summonedEnemies`, `TickSummonDurations` (`SummonDespawnTimingTests.cs:437`, `:438`, `:560`).
- `_currentPhase`, `_turnService` (`GrappleDamageRulesTests.cs:2365`, `CombatPresentationTests.cs:927`, `PartyViewTests.cs:645`, `:849`).
- `CharacterCreationManager._featSelectionUI`, `SpellSelectionUI._confirmButton` (`Tests/UI/LevelUpPickerTests.cs:148`, `:158`).
- Found in the re-anchoring: `CharacterCreationUI.StartFeatSelection` (`LevelUpPickerTests.cs:417`; steps 18, 48), `SetPCActiveState` (`Tests/Encounters/EncounterPoolTests.cs:140`; steps 33, 46), `TryApplySpellConsumableEffect` (`Tests/Combat/MirrorImageRulesTests.cs:563`; step 30), `InitializeNPCFromDefinition` (`GrappleDamageRulesTests.cs:5816`), `CanProcessWorldInput` (`Tests/UI/PresentationHoldTests.cs:102`), `_conditionService` (five spell suites in `Tests/Combat`), `GameManager.ProcessEndOfTurnHPState` with its two parameters (character, `rollOut`; `PostCombatTreasureTests.cs:193`; step 31) and `FeatSelectionUI._stats` (`LevelUpPickerTests.cs:419`; steps 18, 48).

**One more pin on source text:** `CanProcessWorldInput` must begin with its `CombatPresentation.BlocksInput` test (`PresentationHoldTests.cs:60`). The flags of steps 23 and 31 go into the test in `Update` (GM:2285); if one is also needed here, it goes after that first line.

**Lints over whole files:** `DistanceLintTests` counts sites per file (GM has 3, `DistanceLintTests.cs:81`), `OmniscienceLintTests` lists GM (`:198`), `CombatPacingTests` scans every file outside `UI/` and `Tests/` for clock reads.

#### Facts about starting a game, the encounter list and the windows

- **S1.** **`SetupCreatedCharacters` (GM:1942) is shared by play and by the harness** (`Harness_SetupPartyFromCreation`, Harn:53). It gives the class kit through `SetupStartingEquipment` (GM:2251). The smoke jobs and the soaks play the ready-made fighter with his two cure potions, longspear and gauntlets. Changing that kit, or the 3rd-level characters, moves their hashes.
- **S2.** **The harness boots through character creation.** The runner calls `CompleteWithParty(data, "ScenarioHarness")` and waits for `WaitingForEncounterSelection` (Run:1141-1156). A campaign that opens another screen there fails every job at setup.
- **S3.** **The stash fills itself.** `EconomyService.EnsurePartyStashInitialized` (`Services/EconomyService.cs:141`) seeds it on the first call, and GM calls it from eight places, Loot and End from one each. An empty campaign stash must be marked as seeded before the first of them.
- **S4.** **`PromptEncounterSelection` (GM:786) is reached from six places:** GM:682 (no creation screen), :774 and :782 (after creation), :1348 (after a fight), :1510 (the hub's Back) and End:495.
- **S5.** **Three windows have their own start button.** The store ("Start Encounter", `Equipment/Store/StoreUI.cs:224`) and the inventory ("Start Combat", `UI/Inventory/PreCombatInventoryUI.cs:1094`) always show it; pressed without a callback they close and nothing opens again: a soft lock. Spell preparation already hides its button when it has no callback (`UI/Spells/SpellPreparationUI.cs:503`). **Since step 23 (2026-12-28) this is mended:** the store and the inventory hide the button too when they get no callback, `GameManager.StartFrom` hands one only to the hub's windows, and the X in the inventory's corner, a soft lock of its own, leads back (UI-078).
- **S6.** **A row's text is not what spawns.** `EncounterDefinition.Name` is the table row's text (`Encounters/DungeonEncounterTableEntry.cs:74`): "1d4 dire rats" even when three were rolled, "1 six-headed hydra" when five heads spawn. The truth is in the entries' counts and the prepared stat blocks.
- **S7.** **Preparing an encounter rolls nothing.** I searched `Encounters/`, `Character/CreatureClass`, `Character/Templates` and `Character/Creatures` for random calls: the only ones are the table roll, the counts, the mixed kinds, `RandomEncounterSystem`, the unused `NPCTemplateDatabase` and swarm damage. At the spawn the only dice I found are the charges of an enemy's wand (`_Core/GameManager.NPCSetup.cs:1038`).
- **S8.** **Setup and start may follow each other in one frame.** The runner does it for every job (Run:1194-1207).

#### Facts about death, the party's objects and spells

- **D1.** **Setting hit points to -10 runs the whole death inside the setter.** `CurrentHP` (CS:4094) fires `CurrentHPChanged`, then `OnCurrentHPChanged` (CC:6594), `SetHPState`, `OnDeath` (CC:14762). A cause noted after the assignment comes too late.
- **D2.** **Dying wipes the conditions.** `ConditionService.CleanupOnDeath` (`Services/ConditionService.cs:366`) calls `RemoveAllConditions`; callers End:88, GM:4092, `Combat/Special/GameManager.MonsterTriggers.cs:396`. So a curse kept as a condition is already gone when raise dead wants to leave it in place. `CurseTracker` and `_activeDiseases` survive.
- **D3.** **Spell bonuses change the raw scores.** Enhancement spells add to `CharacterStats.CON` itself (`Spell/Components/StatusEffectManager.cs:1254`, Cast:6357). Removing a race or 2 Constitution under a running spell corrupts the score.
- **D4.** **Hit points do not follow Constitution** (CHR-012): `MaxHP` has a private setter (CS:4078) and moves only through `AdjustMaxHP` (CS:4081).
- **D5.** **Two gates refuse the dead:** `IsValidTargetForSpell` (Cast:1293) and, before it, `CheckCastCasterLegality` with "target-dead" (Core:419).
- **D6.** **`SpellActionType` has no long casting time** (`Spell/Data/SpellData.cs:861`; SPL-167). Resurrection is stored as a standard action. Step 30 adds the field.
- **D7.** **Every spell that is no placeholder becomes a scroll in the store and in crafting** (`Equipment/Inventory/ScrollFactory.cs:48-72`), at spell level x caster level x 25 (:133), without its component. Resurrection stands in the store for 2,275 gp today; the DMG's price is 12,275 (ITM-223). Harmless only while the dead cannot be targeted.
- **D8.** **New spells reach enemies.** Clerics, druids and adepts know their whole list (`Spell/Components/SpellcastingComponent.cs:906`, :946, :976), and empty slots are filled from the functional spells first (`PreferenceCandidates`, :1436). A new or no longer placeholder spell can change what an enemy prepares, and with it soak hashes.
- **D9.** **`PCs` is a list of exactly four objects** made in `_Core/SceneBootstrap.cs:102`, handed over at :1117-1124, and named again as `PC1` to `PC4` (GM:40-43, :1969; End:485; Harn:62, :960; Cfg:1889; `Tests/Scenarios/ScenarioRunner.cs:1607`). The panels go by position in the list (`GetPCIndex`, GM:714).
- **D10.** **Inactive objects are skipped by the clock.** `TickCharacterSpellDurations` returns when `IsActiveCombatant` is false (Cast:6569), and that asks `activeInHierarchy` (`Combat/Core/CombatEndRules.cs:72`). A member who stays behind would have frozen spells; step 29 lifts the test outside a fight.
- **D11.** **The combat log is part of the hash** (`Tests/Scenarios/ScenarioTrace.cs`, `OnLog`, :903-911). A changed word in a log line of a fight moves that job.
- **D12.** The party's average level counts every slot with stats, dead or hidden (`GetCurrentPartyAverageLevel`, GM:1728; `GetCurrentPartyLevels`, GM:1751), until step 33.
- **D13.** `AliveSprite` is set back only in `Init` (CC:4810); `OnDeath` puts the dead sprite on. A raised character would stay a corpse on the map.

#### What is mixed today

| Method | Rule in it | Window in it |
|---|---|---|
| `BeginPostCombatLootCollection` Loot:25-181 | Rolls the treasure (:42), adds the coins (:62), appraises (:84), gathers the loot (:126) | Log lines, `EnsureLootCollectionUIInitialized` (:116), opening the window (:155-180). If the window cannot be built the method returns and the loop never goes on (:117-123) |
| `ShowPostCombatXPFlow` Loot:183-238 | Session numbers (:186), captures again (:188), awards XP (:202) | Finds or builds the XP window (:205), continues in its callback |
| `CheckAndShowLevelUps`, `ShowLevelUpUISequence` Loot:314, :362 | Who levelled up | `LevelUpUI` |
| `ContinueToRestAndNextCombat` Loot:308 | The rest | `ReturnToEncounterSelection` (GM:1333) resets and opens the encounter list |
| `HandleCombatVictoryDetected` End:284 | Phase, XP list, poison | Turn indicator, buttons. Not touched (trap 1) |
| `GeneratePostCombatTreasure` Treas:29 | **Clean already**, public | None. `ShowTreasureUI`, `GenerateAndShowTreasure` (Treas:68, :95) have no caller in the flow |
| `RestorePartyAfterCombat` GM:869-1078 | All of the rest, the end of spells, the party's squares | Log lines, turn indicator (:1072-1077) |
| `LevelUpUI` (this row and the four below: the rules are in `LevelUpRules` since step 6) | Which class levels are applied (:43-60, :152-170), the class list (:713-), `ApplySelectedClassLevelUp` (:278), `ApplyAbilityIncrease` (:627) | The rest |
| `CharacterCreationManager` | The order of the choices (:67-185, :256-302, :421-479), `ApplySelectedFeats` with the Toughness rule (:233), wizard and familiar defaults (:348-385), domains (:387), `EnsureSpellcastingComponentForLevelUp` (:514), `ApplyLevelUpSpellSelection` (:481), the slot refresh (:572) | Finding and opening six panels |
| `SkillsUIPanel` | Session counters swapped into the character's totals (:286-295), pool written on Confirm (:681-693) | The rows |
| `SpellSelectionUI` | How many spells, of which levels, from which list (:522-590, :627-, :739-800) | The rows |
| `FeatSelectionUI` | Prerequisites with the feats already picked (:1016-1047), a feat's weapon choice (`FeatManager.GetFeatChoiceOptions`, called at :1070) | The rows |

#### The shared design

**One rules path.** The mechanics live in actor-agnostic classes that take a `CharacterController` or `CharacterStats`. Who decides is a decider: windows for the player, a policy for tests and later for NPCs. The pattern is `ICastDecider` (`Spell/Casting/Core/ICastDecider.cs:53`): a question takes an `Action<T> answer`, called once, at once or later. `ScenarioHooks` stays null outside the harness (`_Core/ScenarioHooks.cs:266`, `ClearAll`).

**One folder, `Assets/Scripts/Campaign/`,** for everything new outside a fight (decision c1):

```
CampaignState, CampaignMember, CampaignClock                 steps 13, 14
PostFight/  PostFightContext, IPostFightDecider, UiPostFightDecider    step 5
PostFight/  FightAftermath, LastingEffects, IAftermathDecider          steps 28, 31
Purse                                                        step 16
Start/      StartingKits, StartingPackage                    step 19
Day/        FightDay, HeldEncounter, PartyIntel, FightDayRoller        step 22
Day/        CampaignLoop, IDayDecider                        step 24
Day/        IDayActivity, DayAssignment, DayActivities, DayOffRunner   step 41
TimePassage, RoundCounters (with RoundCounter)               step 29
OutOfFightAction, CampCastDecider, SpellCampRules, CampTasks step 30
CampPicker, PartyCards                                       step 32
RestRules, RestRequest, RestGain                             step 35
DailyUses                                                    step 37
LevelLossRules, LevelRecord                                  step 40
TownRules                                                    step 43
DeadRules                                                    step 45
PartyLineup, LineupRules                                     step 47
RecruitRules, RaisePrice, GearAllowance                      steps 48, 49
RaiseRules, ReincarnationRules                               steps 50, 52
SpellServiceRules, ServiceOrder, HiredCaster                 step 53
LodgingRules                                                 step 55
```

`PreparationSession` lives beside the spellcasting component; `LevelUpRules` in `Character/Progression/`; `DonArmorRules` in `Combat/Actions/`. GameManager partials: `GameManager.PostFight.cs`, `GameManager.Rest.cs`, `GameManager.CampActions.cs`, `GameManager.CampaignLoop.cs`, `GameManager.Roster.cs`, `GameManager.Services.cs`, and one for the private ticks of step 29.

**The after-fight flow at the end of the plan.** Step 5 builds the frame; the steps in brackets fill it.

| # | Stage | What | Single-fight job |
|---|---|---|---|
| 1 | Victory handler | Phase, XP list, poison secondaries (unchanged) | as today |
| 2 | Spoils | Treasure, coins, appraisal, in today's dice order (5) | as today |
| 3 | **The gate** | The decider is asked whether the aftermath runs (5) | answers no: stage 4 is skipped |
| 4 | Aftermath | The clock reports what the fight crossed (29); the minute (31); states of the fight end, links are cut (28); nobody left alive: the defeat flow (31); the two hours begin | skipped |
| 5 | Loot | The loot list and window (5) | the window opens as today, and there the job ends |
| 6 | XP, level-ups | (5, 7) | never reached |
| 7 | Rest | The full restore (8): after every fight in the skirmish; in a campaign after every fight until step 33, then for the day off only, from step 57 on never | never reached |
| 8 | Cleanup and what comes next | Battlefield cleared, combat state reset (26); the dead enter their list (step 33); in a campaign the chain (step 24): the break (32) and the next held fight, or the day off (step 42); in the skirmish the encounter list | never reached |

**Block 1: groundwork (steps 1 to 15)**

### 1. Ready-made characters of 1st level (`frame-ready-1st`)

> **Built 2026-12-27** as written. Every package was read again (PHB p.26-58) and every name of the table checked in the game. What to know: the wizard's book holds every cantrip, so also the placeholders among them (Detect Magic, Read Magic); none is prepared. The scenario is in `Tests/Scenarios/Catalog/ReadyMadeScenarios.cs`. A static suite builds a created character with `GameManager.Harness_BuildCreatedCharacter` (editor only), which leaves the party slots alone. Runs: `docs/TESTING.md` 3.2.

**Goal.** Eleven 1st-level ready-made characters exist as data, beside the 3rd-level ones. Play and tests can ask for either.

**Rule.** PHB p.24-58: the starting packages suggest feats, skills and spells and assume 4 ranks in each chosen skill. Feats at 1st level: one, a human one more, a fighter one bonus feat, a monk one of two (PHB p.13, 22, 38, 41).

**Code today.** Each class file has `GetQuickStartCharacter()` with 3rd-level lists (`Character/Classes/FighterClass.cs:83`, `RogueClass.cs:97`, `ClericClass.cs:92`, `WizardClass.cs:103`, `MonkClass.cs:93`, `BarbarianClass.cs:76`, `SorcererClass.cs:79`, `Bard/BardClass.cs:110`, `Druid/DruidClass.cs:91`, `Paladin/PaladinClass.cs:85`, `Ranger/RangerClass.cs:88`). None sets a level; it is the default 3 of CCD:25-26. `ClassProgressionTests` pins level 3, hit points and skill points (`Tests/Character/ClassProgressionTests.cs:311-357`). `SetupCreatedCharacters` tests no feat prerequisite and cuts ranks silently in list order (`CS.AddSkillRank`, CS:7584).

**Change.** New static class `Character/Classes/ReadyMadeCharacters.cs`:

```csharp
public static class ReadyMadeCharacters {
    public static readonly string[] Classes;                              // the 11
    public static CharacterCreationData Get(string className, int level); // 1 or 3; 3 returns GetQuickStartCharacter()
}
```

The 1st-level record copies name, race, scores, alignment, deity and domains of the 3rd-level one, sets `CharacterLevel = TargetLevel = 1`, and takes these choices. Rows follow the package; **bold** is my own choice where the package says nothing or names something the game cannot do.

| Class (race here) | Feats | Skills, 4 ranks each | Spells |
|---|---|---|---|
| Fighter (dwarf) | Weapon Focus (**longsword**), bonus Power Attack | Climb, Jump | |
| Rogue (elf) | Improved Initiative | Climb, Disable Device, Hide, Listen, Move Silently, Open Lock, Search, Sleight of Hand, Spot, Use Magic Device | |
| Cleric (human) | Scribe Scroll, Alertness | Spellcraft, Concentration, Heal | Prepared **Cure Minor Wounds, Guidance, Light; Bless, Shield of Faith; domain slot Cure Light Wounds** |
| Wizard (elf) | Toughness (Scribe Scroll comes with the class) | Spellcraft, Concentration, Knowledge (arcana), Decipher Script, **Knowledge (dungeoneering)** | Book: all cantrips; Charm Person, Summon Monster I, Sleep, Cause Fear, Color Spray, Magic Missile. Prepared **Daze, Ray of Frost, Acid Splash; Sleep, Color Spray** |
| Monk (human) | Dodge, Mobility, bonus **Stunning Fist** | Listen, Climb, Move Silently, Tumble, Jump | |
| Barbarian (half-orc) | Weapon Focus (greataxe) | Climb, Survival | |
| Sorcerer (human) | Toughness, Combat Casting | Spellcraft, Concentration, Knowledge (arcana) | Knows Ghost Sound, Light, **Daze, Ray of Frost**; Magic Missile, Sleep |
| Ranger (human) | Point Blank Shot, **Precise Shot**; favored enemy magical beast | Climb, Hide, Knowledge (nature), Listen, Move Silently, Spot, Survival | No combat style before 2nd level |
| Paladin (human) | Weapon Focus (longsword), Improved Initiative | Heal, Ride, Diplomacy | |
| Bard (half-elf) | Dodge | Perform, Spellcraft, Use Magic Device, Gather Information, Listen, Decipher Script, Diplomacy | Knows Ghost Sound, Light, **Daze, Resistance**; none of 1st level |
| Druid (human) | Scribe Scroll, **Combat Casting** | Spellcraft, Concentration, Survival, Heal, Handle Animal | Prepared **Resistance twice, Light; Entangle, Cure Light Wounds** |

- The packages give the sorcerer and bard Detect Magic and Read Magic, and offer the wizard Silent Image. All three are `IsPlaceholder` in the game, so they are swapped.
- Bard and druid spells have ids of their own ("daze_brd", "entangle_drd"). Flare is on neither list in the game, and the druid also lacks Guidance and Cure Minor Wounds, so they are not used here.
- The dwarf's package names the dwarven waraxe, which is no item (CRE-052). Longsword until it is.
- **The cleric's `SelectedSpellIds` stays empty.** A filled list limits the orisons he can prepare (SPL-533; `Spell/Components/SpellcastingComponent.cs:880-898`). The druid the same (`:926-944`).
- Slots at these scores: wizard 3 and 1+1; cleric 3 and 1+1 plus the domain slot; druid 3 and 1+1 (`Spell/Components/Slots/SpellSlotTables.cs:34`, `:62`).
- `ActorSource.CreateQuickStart(className)` (`Tests/Scenarios/ScenarioModel.cs:109`) gets an overload with a level. The old one stays at 3.

**Must not change.** `GetQuickStartCharacter()` and the default 3 in CCD. `ActorSource.CreateQuickStart` (`Tests/Scenarios/ScenarioModel.cs:109-124`) builds the parties of `rules/*`, of the smoke set and of the soaks from it; if the 3rd-level character changes, every soak hash moves.

**Tests.** New `Tests/Classes/ReadyMadeCharactersTests.cs`: for each class, built through the real setup, exactly the feats, ranks and spells of the table arrive, no skill point is left, every feat's prerequisites hold, no spell is a placeholder, every slot is filled, hit points are the full first die plus Constitution, 0 XP, nobody has a pending level. New `rules/ready-made-1st-level`: the four of Play Now against one goblin, once. All old hashes equal.

**Docs.** `docs/TESTING.md` 2.2, 3.4; `docs/architecture/characters-and-creatures.md`.

**Issues.** None closed. CHR-097's half about the ready-made fighter stays for the 3rd-level one.

**Risks.** Weapon choices are matched by name ("Greataxe", "Longsword"); a wrong one is silently ignored. The test checks the attack bonus, not only the feat's name.

**Needs.** Nothing. It stands first because steps 3, 4 and 9 use its data.

### 2. Behaviour tests for rest, reset and fight end (`gl-net`)

> **Built 2026-12-27.** The five scenarios as in the table; the static suite checks the rest value by value, outside a fight. What to know: `gl-reset-party` first ends the fight through `EvaluateCombatEnd`, as play does. A reset in a fight still running ends that fight itself (`EndAttackSequence` calls the combat-end check), and the hero in the air falls. The five `ExpectKnown` rows of `gl-rest-restores` name CORE-015 (the dead stand up) and CORE-036 (negative levels end) beside CORE-035 and SPL-058; the step that changes one of them rewrites its row and the assertion of the same name in `BetweenFightsTests`. The `curse` row pins today's behaviour too (step 26). Proof that the nets hold: with the lines taken out, every row that ends or renews something turned red but one, the fatigue row, which the suite covers. **What step 8 cannot lean on**, because neither the suite nor the scenarios see it: the stash's first filling, the summons' side lists and AI profiles, one of the two condition clears without the other, the visual size, the recalculation of the gear's bonuses, the ring of regeneration's healing (everybody has all his hit points by then), the log lines and the panels. Runs: `docs/TESTING.md` 3.2.

**Goal.** Say in tests what the pinned lines are for, so that the methods can be cut up later. No game code changes.

**Rule.** None.

**Code today.** The pins of 8.0. A pattern for resting a real party inside a scenario exists: `rules/combat-end-domination-cleared-by-rest` calls `Harness_RestorePartyAfterCombat` in a step (`Catalog/RulesScenarios.cs:6008-6030`).

**Change.** New `Tests/Encounters/BetweenFightsTests.cs` (static, needs Play mode and the scene's GameManager, as `PostCombatTreasureTests` does) and scenarios in a new `Catalog/BetweenFightsScenarios.cs`:

| Test | Proves | Replaces |
|---|---|---|
| `rules/gl-rest-started-casting` | A caster with a started full-round casting and one spent slot rests: every slot is full, nothing is started. Rests twice, to catch a slot spent by `StartNewTurn` | ActionLimitRules pin |
| `rules/gl-rest-summon-links` | A summon holds a hero in a grapple and a feint window. In the frame of the rest, before any `OnDestroy`, the hero is free of both | SummonDespawnTiming rest pin |
| `rules/gl-reset-party` | A hero aloft, landed, remembering a foe, hiding, with a readied action and a total defense. After the reset all are gone and he stands on the ground | The three NpcSlotReuse pins |
| `rules/gl-rest-restores` | One line for each row of the table in step 8: spent before, restored after; ability damage, disease and Haste's bonus **kept**, as `ExpectKnown` pins on CORE-035 and SPL-058 | new |
| `rules/gl-poison-turns-victory` | A pending secondary that drops the last hero ends in the defeat screen, not the loot window | backs up the PoisonTiming pins |

- The old pins stay in this step. The step that moves the code deletes them.
- `ResetCombatStateForNextEncounter` is private (GM:1116) and halts the job's own turn order. Call it at the end of the job through a new `Harness_ResetForNextEncounter()` in Harn, in one step with its asserts, so no combat-end check runs in between.

**Must not change.** Any game file except Harn. No existing scenario.

**Tests.** The table. Full set hash-equal.

**Docs.** `docs/TESTING.md` 2.2 and 3.4, `static-suites.json`.

**Issues.** None closed; TST-006 is narrowed at step 8.

**Risks.** The reset inside a running job stops coroutines (CORE-013), so the job must end right after it. If the trace flags the phase change, assert in `OnSetup` instead, before the fight starts.

### 3. Level-up golden record (`gl-levelup-golden`)

> **Built 2026-12-27.** The suite is `Tests.UI.LevelUpGoldenTests`, the dump `Tests.Utilities.CharacterDump` (`Of(character)`, `Line()`, `Changes(before, after)`). What to know:
>
> - *Four lines for each level* in place of one: what the summary shows, what each list offered, what the windows asked in their order with the answer, and what changed on the character. A step that mends one level so moves that level's lines and, where a later choice depends on it, those after it. The first line of a character is its whole dump.
> - *The "offered" line* has for each list (classes, abilities, feats and their weapons, skills with their cost, spells by level, the classes' own choices) its rows, how many can be picked, and a checksum of both, read before the first pick. **A step that adds a feat, a skill or a spell moves these lines** (and the picks of the wizard who takes the last spells); renew them then, and compare `level-up-offers.txt` of a run before and after to see that only the new rows came.
> - *One level at a time*, as a fight awards it. With all seven queued at once the skill cap reads the queued levels (CHR-216), which no party of this game meets after 1st level. One row, a ranger with two levels at once, keeps the queue as character creation makes it.
> - *Five rows more than planned*, for windows and picks the 13 others never have: fighter 1 / cleric (the domains), rogue 1 / monk (a new monk's bonus feat), sorcerer 1 / bard (two classes with spells known; his points of 2nd level are saved, so the class pool is in the record), that ranger, and a wizard who takes the last spells offered instead of the first, so spells of 2nd to 4th level go into the book and the slots. The cleric / wizard is a specialist with a toad.
> - *Two editor-only accessors* give the windows panels of the test's own: `LevelUpUI.Harness_UseManager` and `CharacterCreationManager.Harness_BuildPanels`. Step 6 keeps both. The test's canvas is switched off as a whole, because every button that opens or closes starts a color fade and the whole record runs in one frame (seven minutes with the fades, 11 seconds without); the record on an active canvas was the same to the letter.
> - *The net turns red*, shown in two runs with lines of the flow broken (`docs/TESTING.md` 3.2 names the lines and what failed): the ranger's choices, the cleared slots, the domains and the pool; and the upper spell levels missing from the wizard's list, which only the "offered" lines and the wizard of the last spells catch. `LevelUpPickerTests` stayed green in both.
> - *An exception in a window* fails that character with the level and the answers so far; the others still run.
> - *It does not see*: the weapon feats beyond Exotic Weapon Proficiency and the feats that name a skill or a school, Toughness at a level-up (`LevelUpPickerTests` has it), rolled hit points, and the texts of any window but the summary.
> - *To renew named lines*: run the suite; on a difference it writes the whole record to `Logs/TestRunner/level-up-golden.txt`, and the lists offered to `level-up-offers.txt` beside it. Both are deleted when a run starts.
> - *Filed*: SPL-578 (the ready-made 1st-level bard could not cast his cantrips; mended in step 18), SPL-579, SPL-580.

**Goal.** Record what today's level-up windows produce for every class, before anything moves. The record includes today's faults; later steps change named lines of it.

**Rule.** None.

**Code today.** `LevelUpPickerTests` clicks the real feat and spell pickers on its own canvas (`Tests/UI/LevelUpPickerTests.cs:141-164`). `LevelUpUI.ShowForCharacter` (LUI:29) starts the whole flow.

**Change.** New `Tests/UI/LevelUpGoldenTests.cs` (needs Play). For each of the 11 classes, starting at **1st** level with the ready-made data of step 1, and for two mixed ones (fighter 1 who adds wizard at 2nd; cleric 2 who adds wizard at 3rd). So the record holds the level-ups to 2nd and 3rd that every party of this game goes through:

1. Set `GameSettings.hpCalculationMode` to Average and restore it afterwards, as the runner does (Run:1558).
2. Queue level-ups to 8th through `PendingLevelUps` and drive the windows by one fixed rule: keep the class; raise the class's main ability; take the first feat that can be picked and its first weapon; fill skills from the top of the list; take the first spells offered. The record must show the ranger's combat style (2nd), the spells the sorcerer and bard know at each level, and the bard's first 1st-level spell.
3. Dump the character after each level as one line: class levels, hit points, six scores, feats with their weapons, ranks per skill, pool, known spells per class, slots per level.
4. Compare with a stored text in the test file.

The dump goes into `Tests/Utilities/CharacterDump.cs`; step 4 uses it for the party snapshot, and saving could use it later.

**Must not change.** Game code. `GetQuickStartCharacter()` without an argument stays the 3rd-level character: `ScenarioModel.cs:114-124` builds the party of `rules/*` (31 uses of `ActorSource.QuickStart` in `RulesScenarios.cs`), of the smoke set and of the soaks from it, and `ClassProgressionTests.cs:311-357` pins its numbers. If a button cannot be reached without reflection, add an editor-only `internal` accessor, not a new reflection by name (TST-006).

**Tests.** The suite itself, run twice in one pass to show that it is stable.

**Docs.** `docs/TESTING.md` 2.2.

**Issues.** Faults seen while recording are filed, not fixed.

**Risks.** The pickers rebuild rows with `Destroy`, so old rows live to the frame's end (`LevelUpPickerTests.cs:136`): take the newest button. If 13 characters by 7 levels is too slow, keep every class to 5th and four classes to 8th; never start above 1st. Forcing a 3rd-level record down to 1 does not work: setup tests no feat prerequisite and cuts the 3rd-level skill lists in list order.

### 4. Legs: one party, several fights (`gl-legs`)

> **Built 2026-12-27,** whole, without the split. How to write and run one is in `docs/TESTING.md` 3.4 ("Campaign jobs") and `docs/DEVELOPMENT_RECIPES.md`; the runs, the trial among them, in `docs/TESTING.md` 3.2. What to know:
>
> - *An equal hash is half the proof.* Each leg writes `leg.txt` (gold, stash, loot, each hero at five moments). **Steps 5 to 8 compare the hash and the `leg.txt` of every campaign job** with batch 20261227-115551, run with the same options (the calls and a compare command are in `docs/TESTING.md` 3.2 and 3.4); `repeat=N` compares both by itself.
> - *The trace has a new event, `leg`,* in campaign jobs only: number, day, fight, party level, gold and stash at the start. So a change of loot or coins between two fights already moves the next leg's hash; XP and slots are only in `leg.txt` until step 9 adds its "party" event, which moves every campaign hash once.
> - *A new option, `legs=N`,* in place of a trial scenario. With another number than `MaxLegs` it skips the campaign's own checks (`CampaignSpec.Check`, new too: checks of the whole record, run at its end).
> - *`Day` and `CarryOn` were refused* by the validation until step 8, which honors them.
> - *The harness checks itself:* the party, the purse and the stash at the start of a leg must be what the last leg handed over (after `Break` or `DayOff`), or the leg fails.
> - *Errors count from the decision of the fight to the start of the next one,* the treasure roll in the frame of the last blow and the next leg's setup included. A step that takes a window away changes `RunBetweenLegs` too: a missing loot or XP window is an error there.
> - *The leg check found nothing* in 23 dungeon campaigns: no loose items stay on the map, because Loot All takes them. Step 28 has none to close.
> - *Beside the smoke's text:* the rogue strikes the goblin (the fighter's Attack button asks about his second weapon first), and a dog is summoned in each fight, so that a destroyed summon stands in the list between two fights.
> - *Twelve fights in one campaign* do not slow it down: a leg takes 2 to 3 seconds, the last as long as the first. Whether objects pile up was not counted.
> - *At 1st level the AI-run party loses often:* of 23 campaigns of at most 12 fights 10 were lost, 3 stuck at the round cap, and 2 reached 2nd level, both at the twelfth fight.
> - The line numbers of `ScenarioRunner.cs` (Run) in this plan are older than this step; look for the names.

**Goal.** A harness job that carries one party through several fights, in the shape of the owner's day, and writes down the party between them. In this step it clicks the windows the player sees, so the whole chain of today runs in a test for the first time.

**Rule.** None.

**Code today.**

- `RunAll` walks `Jobs` by index (Run:983). `RunJob` (Run:1123) resets the world (:1166), sets up (:1194), starts (:1207), watches, halts (:1255), finalizes, then cleans up with a full reset and a rest (Run:2193-2222).
- Setup builds the party every time (Run:1618-1623) and seeds with the job's seed (Run:1557), then with `Seed * 7919 + 17` at the start (Run:1204).
- A real victory already opens the loot window; the runner then ignores it.

**Change: the job shape.**

```csharp
// ScenarioModel.cs
public enum LegCarry { Fresh, Day, CarryOn }
// Fresh: the game's full rest after every leg (today's game).
// Day: carry on between the fights of one day; the full rest stands in for the day off. Useful from step 29.
// CarryOn: nothing is given; breaks and days off run the real rules. Useful from step 36.
public sealed class CampaignSpec {
    public int StartLevel = 1;                             // 3: the old ready-made party
    public int MaxLegs = 12;
    public Func<int, int> FightsPerDay = lvl => lvl >= 3 ? 4 : 3;   // from step 22 it asks FightDayRoller.FightsFor
    public LegCarry Carry = LegCarry.Fresh;
    public bool KeepStartingStash = true;                  // false: an empty stash (a campaign has one anyway from step 20)
    public Func<CampaignLeg, GeneratedActors> Encounter;   // the enemies of one leg
    public Action<CampaignLeg> Break;                      // after a leg is recorded, when another fight follows today
    public Action<CampaignLeg> DayOff;                     // after the last fight of the day
}
public sealed class CampaignLeg {
    public int Number, Day, FightOfDay, FightsToday, Seed, PartyLevel; public GameManager Gm;
}
// ScenarioDef: public CampaignSpec Campaign;  null for every existing scenario
// ScenarioContext: public CampaignLeg Leg { get; internal set; }

// new Tests/Scenarios/CampaignRun.cs, one for each (scenario, seed, repetition)
internal sealed class CampaignRun {
    public int Seed; public int Leg; public string StopReason;
    public List<LegRecord> Legs; public List<string> Errors;
}
```

- `FightsToday` is fixed at the first leg of a day, so a level gained at noon does not add a fight. In this step the day is only a label and both hooks are empty.

- `Carry`, `KeepStartingStash`, `Break` and `DayOff` exist from this step. `Day` and `CarryOn` are honored from step 8, where the rest becomes a stage that can be left out, and mean something from step 29, when time passes. Before that they would only measure frozen durations, so no soak uses them.
- `Break` and `DayOff` are where later steps run actions, a rest or a preparation (steps 30 to 36).
- **A leg is a job.** After a won leg the runner inserts the next one at `JobIndex + 1`. `Results.Count < Jobs.Count` marks a run as ERROR (Run:2741), so legs that are never played must never be in the list. Each leg gets a copy of the definition with the id `<id>/leg-03`, which keeps trace files, repeat checks and results apart (TST-050 was a clash of such names).
- **The id is `campaign/dmg-dungeon`, not `soak/...`:** `soak/*` and `soak/dmg-*` are globs people type, and its own tag "campaign" keeps it out of `soak-rows.tsv`.

**What a leg keeps and what it resets.**

| | Leg 1 | Later legs |
|---|---|---|
| Party (`Harness_SetupPartyFromCreation`, Harn:53) | Built | **Not touched** |
| `Harness_ResetWorld` (Harn:259) | Runs | Skipped: it sets the gold back (Harn:359) and drops loose items (Harn:346) |
| World check | `CleanCheck` | `LegCheck`: the same tests, but destroyed entries in `NPCs` are allowed (trap 6), and a finding is a note and a column. Leftover grapple links are recorded, then released, so one fault does not end the run |
| Party squares, AI control, profiles, trace, checks, hooks | Set | Set again |
| Cleanup after a leg | Hooks, control, profiles, settings, generated ids | The same, but no world reset and no rest unless the campaign is over (trap 5) |
| Party stash | A new one at the campaign's start and end. `Harness_ResetWorld` does not reset the stash, which did not matter while no job took loot | Kept |

**Between two legs** (`ScenarioRunner.RunBetweenLegs`, after `Finalize` and before the cleanup, only on `Outcome.Victory`):

1. Record the party: end of the fight.
2. Press Loot All. `OnLootAllPressed` is private (`UI/Inventory/LootCollectionUI.cs:817`), so add an editor-only `Harness_PressLootAll`. The window closes itself when something was moved, else call `Close()`.
3. The XP is now credited (Loot:202) and the XP window is open. **If anybody has `PendingLevelUps` > 0, stop here** with the reason "level reached". Close the window; nothing in the reset closes it today.
4. Else press Continue (`UI/Combat/CombatEndXPUI.cs:62`, the same kind of accessor). The game rests, resets and opens the encounter list by itself.
5. Wait in one method of its own, `WaitForGameAfterFight()`: today it waits for `WaitingForEncounterSelection`, at most `PhaseFrameTimeout` frames. Jobs that run in campaign mode get another answer in step 24, in this one method. Record the party: after the rest. Call `Break`, or `DayOff` after the day's last fight.
6. Count errors and exceptions of this stage with a log handler of its own (trap 3). Any one fails the leg.

**Seeds.** Leg seed = `unchecked(campaignSeed * 1000003 + leg)`. It replaces `job.Seed` in the two `InitState` calls for campaign jobs only. The runner seeds once more when the outcome is decided: `PhaseChanged` fires before the treasure roll, so the loot of a leg does not depend on how many dice the fight used. That keeps later comparisons readable.

**Encounters.** Dungeon level = the party's average level, rounded down since step 22 (to the nearest before), 1 to 8. `DungeonEncounterTableManager.GenerateRandomEncounter`, `DungeonEncounterSpawner.PrepareEncounter` and `SoakScenarios.Place`, as in `GenerateDmgEncounter` (`Catalog/SoakScenarios.cs:432`). Take the shared part out of that method, with the same dice in the same order. This job keeps "one leg, one roll" for good, because baselines A and B are measured with it; the jobs of step 25 play the day's list that the game itself rolls and holds.

**Policies here.** Loot: everything. Buy: nothing. Rest: the game's own. Level-up: stop. A defeat ends the campaign and its record says at which leg. A stalemate (the round cap) ends it too, counted apart, because the game has no draw. Both are normal results, not failures. At 1st level a lost campaign is an expected, frequent result: it is counted, never failed.

**Must not change.** Any job without a `CampaignSpec`: every new branch tests `job.Campaign != null`. In particular the two `InitState` values, the setup order and the event list.

**Tests.**

- `campaign/smoke`: 1st-level heroes (step 1), four legs against one goblin each with `FightsPerDay = 3`: legs 1 to 3 are day 1, leg 4 is day 2, fight 1; `Break` ran twice and `DayOff` once. A spent item stays spent, gold and XP add up, a slot is back after the rest, the next fight starts.
- `campaign/smoke` with `repeat=2`: the same hash for each leg.
- The full set of old scenarios, hash-equal.
- `campaign/dmg-dungeon` seeds 1-3, six legs, as a trial.

**Docs.** `docs/TESTING.md` 3.4 (a new "Campaign jobs" part) and 3.5; `docs/DEVELOPMENT_RECIPES.md` ("Add a campaign scenario").

**Issues.** ITM-042 narrowed (the store is still not played). File what `LegCheck` finds; expected: loose items that stay on the map (CMB-038 has the grapple links).

**Risks.** The largest harness change of the stage. If it grows, split it: (a) legs with the party kept and the rest called directly, (b) the windows.

**Needs.** The data of step 1.

### 5. Treasure, loot and XP without windows (`gl-spoils`)

> **Built 2026-12-27,** whole. The runs are in `docs/TESTING.md` 3.2: no hash moved, and the campaigns give the same `leg.txt` with windows and without. What to know:
>
> - *Where things are now.* `GameManager.PostFight.cs`: `RunPostFight` and the stages `RollSpoils`, `AppraiseTreasure`, `RunAftermath` (empty), `AwardExperience`, `FinishPostFight` (the rest, `EndPostFight`, `OnFinished`); `TakeLoot`. `ContinueToRestAndNextCombat`, `ShowPostCombatXPFlow`, `CheckAndShowLevelUps` and `ShowLevelUpUISequence` are gone. `ReturnToEncounterSelection` is `EndPostFight` and private: it resets, and no longer opens the encounter list. The gathering and the transfer of loot stayed in `GameManager.LootCollection.cs`. Lines "Loot:nnn" in this plan are older than this step.
> - *A new stage asks through `AskPostFight`.* It ignores a second answer, and logs an error when a decider that calls itself synchronous has not answered.
> - *The fighters* are taken in `StartCombat` (`_fightersThisCombat`, from `GetPartyForXP`). Appraisal still looks at every party member (ITM-559).
> - *`PostFightContext.AftermathRan`* is an addition: without it nobody could see an empty stage run.
> - *`FullRest` is there and nothing reads it* until step 8.
> - *The option `postfight=policy`* plays a campaign without windows; the windows stay the default. Until step 7 both stopped at a level-up.
> - *Open: CLAUDE.md* was not edited by the step's agents. It still needs the code map row for `Campaign/` (`PostFight/`; the stages are in `_Core/GameManager.PostFight.cs`), 85 instead of 84 GameManager files and 22 instead of 21 partials in `_Core/`.
> - *Character creation* shows its level-ups through `UiPostFightDecider.ShowLevelUps`; step 7 replaced both (`LevelUpFlow`).
> - *Two differences, both only when a window cannot be built:* without a loot window the game goes on with nothing looted (named below); without an XP window it now asks for the level-ups before the rest, where it left them out. Neither happens while there is a canvas.

**Goal.** Make the way from the last blow to the rest a list of plain steps with a decider: windows answer in play, a policy answers in the test. The player sees no difference.

**Rule.** None.

**Code today.** 8.0, "What is mixed today", first four rows.

**Change.** New folder `Campaign/PostFight/`:

```csharp
public sealed class PostFightContext {
    public List<CharacterController> Fighters;                // who took part; filled at the fight's start
    public TreasureResult Treasure;
    public TreasureItemConverter.ConversionResult Converted;
    public List<LootCollectionUI.LootStackEntry> Loot;
    public int CoinsGp, LootedCount;
    public ExperienceCalculator.CombatXPResult Experience;   // null: nobody or nothing to award
    public List<CharacterController> LevelledUp;
    public bool FullRest = true;                             // step 8 reads it; from step 33 the mode and the place in the day set it
}
public interface IPostFightDecider {
    bool IsSynchronous { get; }
    void AskAftermath(GameManager gm, PostFightContext ctx, Action<bool> run);   // the gate
    void ChooseLoot(GameManager gm, PostFightContext ctx, Action done);
    void ShowExperience(GameManager gm, PostFightContext ctx, Action done);
    void RunLevelUps(GameManager gm, PostFightContext ctx, Action done);
    void OnFinished(GameManager gm, PostFightContext ctx);      // UI: the encounter list; from step 24 on, in a campaign, the break or the day off
}
```

- `UiPostFightDecider` holds the window code of Loot:113-180, :205-237, :262-306, :362-459. It answers the gate with yes, at once.
- `GameManager.PostFight.cs` (new partial) has the rules: `RollSpoils(ctx)` (Loot:42-110 without the window), `AwardExperience(ctx)` (Loot:186-203), `TakeLoot(ctx, instance)` over the existing `TryTransferLootItemInstanceToStash`, and `RunPostFight(ctx, decider)`, the ordered list of stages in 8.0. The aftermath stage is **empty** in this step.
- **XP goes to the fighters.** `AwardExperience` uses `ctx.Fighters`. Today `GetPartyForXP` counts whoever is active in a slot (Loot:244-260). In this step the two lists are equal, so nothing moves; a member who stays in town (step 47) or behind (step 31) then needs no change here.
- **`OnFinished` is the seam of the chain** (step 24): `ContinueToRestAndNextCombat` (Loot:308) and the call of `PromptEncounterSelection` at GM:1348 are the two places it replaces.
- **The gate keeps the hashes still** (section 6, fact 2). The runner sets the decider for every job:
  - a single-fight job gets the UI decider with one change: it answers the gate with no. The loot window opens as today and the job ends there. `rules/poison-secondary-pending-at-combat-end` reads whether that window is open (`Catalog/GroupedTurnScenarios.cs:1869`), so it must keep opening;
  - a campaign leg gets a decider that **keeps** the gate's callback. `RunBetweenLegs` answers it with yes after `Finalize`. So neither the policy nor the minute can touch the party before the leg's last snapshot.
- `PolicyPostFightDecider` lives with the harness.
- The decider in force: `ScenarioHooks.PostFightDecider ?? UiPostFightDecider.Instance`. The hook is new and joins `ClearAll` and `DescribeSet`.
- `BeginPostCombatLootCollection` keeps its name, its once-only flag and its `frame=` line, and becomes: guard, new context, `RunPostFight`. The pins that read it stay true.
- **One difference, named:** if the loot window cannot be built, the flow goes on with nothing looted instead of stopping for ever (Loot:117-123).

**Must not change.** The order of dice: treasure, then appraisal. The second capture before the XP (Loot:188): it reads the live list and can add an enemy that died of poison in between. The coins before the window. The names of 8.0. Log lines, word for word.

**Tests.** `PostCombatTreasureTests`, `PostCombatLootCollectionTests`, `ExperienceCalculatorTests`, `PoisonTimingTests`, `CombatPacingTests`, `PresentationHoldTests`. New `Tests/Encounters/PostFightFlowTests.cs`: the stages run in order with a fake decider; a decider that answers later works; a gate answered no skips the aftermath only; no enemy means no XP stage but still a rest. The proof of PURE: `campaign/dmg-dungeon` seeds 1-3 with windows and with the policy decider give the same leg records and hashes, and the same as step 4 recorded. Then the full set.

**Docs.** `docs/ARCHITECTURE.md` (new folder), `docs/systems/PARTY_MANAGEMENT.md` 2.1 and 2.4 (line numbers there are stale), CLAUDE.md's code map (one row).

**Issues.** None closed. CORE-041 gets one place to fix it (step 33).

**Risks.** `WhenDrained` must stay around the window only: the dice, the gold and `WaitingForLootCollection` stay at rules time (comment at Loot:152).

### 6. Level-up rules out of the windows (`gl-levelup-core`)

> **Built 2026-12-27,** whole, spells and domains included. The runs are in `docs/TESTING.md` 3.2: the golden record is equal to the letter, no hash moved. What to know:
>
> - *Where things are now.* `Character/Progression/LevelUpRules.cs` (every offer and every choice) and `LevelUpSession.cs` (`LevelUpSession`, `LevelUpFeatSource`, `LevelUpFeatState`, `LevelUpSkillPoints`, `LevelUpSpellOffer`). `CharacterCreationManager.StartLevelUpFlow` takes a `LevelUpSession`; `LevelUpUI.ShowLevelUps` is private. References "LUI:nnn", "CCM:nnn", and lines of `SkillsUIPanel`, `SpellSelectionUI` and `FeatSelectionUI` in this plan are older than this step.
> - *Beside the methods listed below:* `LevelPending`, `ChooseClass` (looks at a class before it is applied), `HasNothingToPick` (the monk's list, asked when its turn comes: a general feat of the same level may empty it), `FeatList`, `FeatOptions` (the weapons, skills or schools a feat may name), `FeatStateOf`, `FindUnmetPick`, `FormatPicks`, `OpenSkills` and `CloseSkills`, `NeedsWizardChoices`, `NeedsDomains`, `DomainChoices`, `NeedsSpellStep`. The ranger's choices stay in `RangerRules`.
> - *Skills.* The window buys and gives back ranks on the character while it is open, so it uses `OpenSkills` (lends the points to the character's counters) and `CloseSkills` (pool, counters). `ApplySkills` is the same pair around a list of ranks, for a decider without a window. **Step 40 records skills in `CloseSkills`**, or the window's ranks are missed.
> - *`FeatChoices`* takes the picks as `ApplyFeats` does ("Weapon Focus (Longsword)") and does not know how many are left: ask it once for each pick that `FeatOffers` counts.
> - *The rows of the feat list at character creation* come from the same `FeatStateOf`; the counts and lists of creation's own steps were not touched.
> - *Four lines that did nothing were left out:* a second sync of the prepared spells after each learned spell (`LearnSpellForClass` does it), the fallback to another class's spells known (`EnsureSpellcasting` has made the class's own), the removal of a wizard's top spell level without any spell in the game (each has one), and the end of the window for an empty queue.
> - *The nets turn red.* 45 lines were broken one at a time with a temporary switch (taken out again, files equal by checksum). Six were not seen at first: three are among the lines above, and three got a test: the slots at the end of a level (a wizard who takes a fighter level and raises Intelligence), a list with fewer new spells than open places, and Confirm after a prerequisite was put back (`LevelUpPickerTests`). `docs/TESTING.md` 3.2 has the list, and the run ids of the four that were repeated with their output kept. The behaviour tests of step 2 and the legs do not reach this code (a leg stops at a new level until step 7).

**Goal.** Put every rule of a level-up into one class that knows no window. The windows ask it what to show and hand it what was picked. Faults included, nothing changes.

**Rule.** None.

**Code today.** 8.0, rows `LevelUpUI` to `FeatSelectionUI`. The order of today, which must stay: class (the die is rolled here, CS:5066, :5102), ability score, ranger choices, general feat, fighter, monk, wizard feat, skills, wizard school and familiar at wizard 1, spells (domains first for a new cleric), slot refresh.

**Change.** New `Character/Progression/LevelUpRules.cs`:

```csharp
public sealed class LevelUpSession { public CharacterController Character; public LevelUpData Data; public string ClassName; }
public enum LevelUpFeatSource { General, FighterBonus, MonkBonus, WizardBonus }

public static class LevelUpRules {
    public static LevelUpSession Open(CharacterController c);                    // LUI:43-60, :152-170 (twice today)
    public static List<string> ClassChoices(LevelUpSession s);                   // LUI:713-
    public static void ApplyClass(LevelUpSession s, string className);           // LUI:278-294
    public static void ApplyAbility(LevelUpSession s, AbilityType ability);      // LUI:627-646
    public static List<(LevelUpFeatSource source, int count)> FeatOffers(LevelUpSession s);   // CCM:94-185
    public static List<FeatDefinition> FeatChoices(CharacterStats st, LevelUpFeatSource source, int monkLevel, IList<string> picked);
    public static void ApplyFeats(CharacterStats st, IList<string> feats);       // CCM:233-254
    public static int  SkillPoints(LevelUpSession s);
    public static void ApplySkills(LevelUpSession s, IDictionary<string,int> ranks);          // SkillsUIPanel:681-693
    public static void ApplySpecialization(...); public static void ApplyFamiliar(...); public static void ApplyDomains(...);
    public static SpellcastingComponent EnsureSpellcasting(LevelUpSession s);    // CCM:514-558
    public static LevelUpSpellOffer SpellOffer(LevelUpSession s);                // SpellSelectionUI:522-590, :627-, :739-800
    public static void ApplySpells(LevelUpSession s, IList<string> spellIds);    // CCM:481-512
    public static bool Finish(LevelUpSession s);                                 // CCM:572-588; true: another level is pending
}
```

`LevelUpUI`, `CharacterCreationManager` and the panels keep their look and call these. The panels also serve character creation; those modes are not touched. The `Apply...` methods are also where step 40 records what a level gave.

**Must not change.** The order above. `_featSelectionUI` and `_confirmButton` by name. A monk who has both feats of a list goes on without a pick (CCM:212-219, a recorded reading).

**Tests.** The golden record of step 3, equal to the letter. `LevelUpPickerTests`, `ClassLevelFeatureProgressionTests`, `ClassProgressionTests`, `MulticlassSkillRulesTests`, `RacialTraitRulesTests`, `RangerClassRulesTests`, `ClericSpellcastingRulesTests`, `WizardSpellProgressionTests`. New `LevelUpRulesTests`: each offer without any window. The full set, hash-equal (no scenario runs this code; `rules/class-progression` uses `ApplyPendingLevelUp` only).

**Docs.** `PARTY_MANAGEMENT.md` 2.3, `docs/architecture/characters-and-creatures.md`.

**Issues.** None. Entries whose evidence names a moved method (CHR-133, CHR-155, CHR-195, CHR-197, CHR-245) get the new place.

**Risks.** `FeatSelectionUI` tests prerequisites by swapping the character's feat list for a moment (:1028-1047). Move that trick as it is. If the step is too long, split it after skills: spells and domains become 5b.

### 7. The level-up decider and the test's policy (`gl-levelup-policy`)

> **Built 2026-12-27,** whole. The runs are in `docs/TESTING.md` 3.2: the golden record is equal to the letter, no hash moved. The policy's table is in `docs/TESTING.md` 3.4. What to know:
>
> - *The order of a level-up is in one place now,* `Character/Progression/LevelUpFlow.cs`: `Run(characters, done)` (after a fight and after character creation), `Run(character, decider, done)`, `RunChoices` (what comes after class and ability score). It asks an `ILevelUpDecider` and applies each answer through `LevelUpRules`. A second answer is ignored; a missing one of a synchronous decider is an error in the log, and so is a level that still waits at its end: the flow then stops and leaves the rest pending, instead of asking for ever (step 11 changes how levels are queued). `LevelUpUI` keeps the class and the ability score, `CharacterCreationManager` one method for each panel; `LevelUpUI.ShowForCharacter`, `CharacterCreationManager.StartLevelUpFlow` and `UiPostFightDecider.ShowLevelUps` are gone.
> - *One question more than step 6 has choices:* `PrepareSpells`, asked at the end of a level of a caster who prepares. The windows answer with nothing, as before. **Step 36 takes the policy's answer out there** (`CampaignPolicy.PrepareSpells`).
> - *The hook* is `ScenarioHooks.LevelUpDecider`, set for campaign jobs only, with the windows and with `postfight=policy` alike: the level-up windows are not pressed in a campaign.
> - *The end "level reached" is gone.* A campaign that ended with it goes on; the hash of its last leg is the same, its record is longer. `leg.txt` has a line `level-up | ...` for each choice, only in legs with a new level.
> - *`multiclass=<class>`* is built and played for a new wizard and a new cleric: each hero without the class takes his next level in it, then goes on in the class he began with, so from 4th level on the two are two levels apart, which step 12 needs. It takes one of the eleven classes.
> - *The policy is stricter than the table below in one thing:* a list names a feat once, so nobody takes a second Weapon Focus for a weapon he does not use; Toughness may repeat. A wizard's new spells, which the game itself puts into open slots, stay there. A slot spent today stays spent (it matters from step 29).
> - *Step 10 moves these legs* (feats at the printed level): the policy's lists hold enough feats for both.
> - *A 1st-level party that reaches 2nd level* does so at its 12th to 14th fight; of the four that were played on, none lived longer than eight fights more.

**Goal.** A level-up can be answered without a window. The many-fights test plays on past the first new level.

**Rule.** None.

**Code today.** `IPostFightDecider.RunLevelUps` (step 5) and the path after character creation (`ProcessCreationLevelUpsThenPromptEncounterSelection`, GM:754) both open `LevelUpUI`.

**Change.**

- `ILevelUpDecider` with one question for each choice of step 6, answers by callback. `UiLevelUpDecider` wraps `LevelUpUI`. Both paths above use it.
- `Tests/Scenarios/CampaignPolicy.cs` answers in the test:

| Choice | Policy | Reason |
|---|---|---|
| Class | The present class | No multiclassing by itself; an option `multiclass=` exists for step 12 |
| Ability score | The class's main score (fighter Str, rogue Dex, cleric Wis, wizard Int, ...) | |
| Feats | A short list for each class, first one that `FeatChoices` offers; else the first by name | Feats must be ones the AI uses, or the baseline measures nothing |
| Weapon of a feat | The weapon in hand if offered, else the first | |
| Skills | Raise the class skills that already have ranks, highest first, then the next class skill, until no point can be spent | Leaves no pool (CHR-155) |
| Ranger choices | As `RangerRules.ApplyNpcChoices` (`Character/Classes/Ranger/RangerRules.cs:448`). It builds the data anew, so check that a favored enemy chosen earlier is kept. The combat style at 2nd follows his weapons: archery with a bow in hand, else two weapons | The level-up to 2nd is now part of every run |
| Spells learned | One fixed preference for each class and level, else the first by name; the bard's first spells of 1st level at 2nd included | |
| Preparation | The spells prepared before, plus the new slots by preference: `PreparationPlan.Apply(sc, entries, FillRule.FillByPreference)` (`Spell/Components/Preparation/PreparationPlan.cs:102`). It clears all slots first, so the old list must be passed in. Step 36 takes this out of the level-up: new slots then wait for the next session | Without it new slots stay empty |

- After a level-up the leg's setup picks the AI profile again. It does so already, since profiles are made for each job (Run:1710).

**Must not change.** The player's windows. No hash: the hook is null outside campaign jobs.

**Tests.** `CampaignPolicyTests` (static): every ready-made class from **1st** to 8th by the policy: no choice left open, no unspent point, every slot filled, the same result twice. `campaign/smoke-levelup`: a party 1 XP short of **2nd** level wins and fights on at 2nd. `LevelUpGoldenTests` again. Then the full set.

**Docs.** `docs/TESTING.md` 3.4 (the policies, as a table), `docs/systems/PC_NPC_PARITY.md` (one rules path, two deciders).

**Issues.** None.

**Risks.** The policy is test code and stays there. It is no rule and no advice for the player. An AI-run ally that levels up some day needs a real one.

### 8. The rest in named parts (`gl-rest`)

> **Built 2026-12-27,** whole. The runs are in `docs/TESTING.md` 3.2: no hash and no leg record moved. A comparison of the statements before and after shows the same lines in the same order. What to know:
>
> - *The parts are finer than the table below,* because its rows would have changed the order, or because step 26 takes half of one: `ReleasePartySquares` (the whole party, before the members), `DropStartedAction`, `EndEffects` and `EndSpellRecords` with `RenewSpellSlots` between them, `ClearPoisons` and `EndItemSpells`. The list, in order, is in `docs/systems/PARTY_MANAGEMENT.md` 2.7. The lines "GM:nnn" of this section are those before the step.
> - *Without a rest* (`ctx.FullRest` false) `LeaveFieldWithoutRest` runs the parts that are no rest: field effects, summons, squares, started action, poisons, start square and fresh turn. They are the parts of step 26's `EndBattlefield` and `ReadyForNextFight`; step 26 can take its groups from there. Images, melee reactions and curse records stay without a rest.
> - *The harness:* `CampaignRun.RestsAfter` answers for each leg, its decider writes `FullRest` at the gate. `campaign/smoke-day` plays the `Day` mode. The rage of a fight is not ended without a rest; that is step 28's.
> - *Two cells of the reset table were wrong and are corrected:* the reset before the next fight and `OnCombatEnded` clear areas, winds and difficult terrain too (`ClearAllActiveGreaseEffects`).
> - *Every line was broken once* (127, by a temporary switch). What no net can see, because another line does the same: one of the two condition clears, Stunning Fist's two flags and the last look at the hit points' state (`StartNewTurn` does them again), and without a rest the field effects and the hidden members' squares (the reset that follows does them again). Step 26 must know this when it moves `StartNewTurn` or the reset.
> - *The rest does not destroy the AI profiles of the summons it sends away:* `NPCs` still holds them in that frame. They go with a later reset; only those of summons that left during the fight go at once. Harmless, and pinned in `rules/gl-rest-summon-lists`.
> - *Filed:* ITM-561 (loose items), SPL-581 (Remove Curse after the rest), CORE-042 (the false log line).

**Goal.** Cut `RestorePartyAfterCombat` into named parts that the rules of the day (blocks 3 and 4) can call one at a time. The parts run in the same order, so the result is the same.

**Rule.** None.

**Code today.** GM:869-1078, one method of 210 lines. Callers: `ContinueToRestAndNextCombat` (Loot:310) and `Harness_RestorePartyAfterCombat` (Harn:387), which the runner calls after the result and hash are recorded (Run:2221) and one scenario calls inside a fight (`Catalog/RulesScenarios.cs:6026`).

**Change.** New partial `GameManager.Rest.cs`. `RestorePartyAfterCombat` stays as the public name and calls:

| Part | Lines today | What blocks 3 and 4 do with it |
|---|---|---|
| `ClearFieldEffects` | 873-879 | Stays: the party leaves the field |
| `DismissSummons` | 881-897 | Stays (R12) |
| `ClearFightRecords` (mirror images, reactions, curses) | 898-900 | Images end with their effect; curses stay on the party |
| `EndEffects(pc)` | 933-980 | By the clock |
| `RenewDailyUses(pc)` | 951 (slots), 981-1018 | At dawn; slots by class |
| `ClearPoisonsAndItemSpells(pc)` | 1020-1048 | Poisons stay cleared; item spells by the clock |
| `RestoreHitPoints(pc)` | 1050-1054 | Natural healing instead |
| `PlaceForNextFight(pc)` | 905-921, 1056-1063 | Moves to the cleanup |
| `RenewItemUses` | 1066-1070 | At dawn |

The lines are interleaved today: slots (951) sit inside the block that ends effects. The first cut keeps every statement in its place, with `EndEffects` in two halves if needed. Reordering is a rule change and belongs to the later blocks.

**The rest becomes a stage** of `RunPostFight`, after the level-ups. It asks no question of the player, but it reads `ctx.FullRest`, and the test's decider sets that to false for a `CarryOn` campaign, and in `Day` mode for every fight but the day's last.

**What each line does, and its fate.** This is the specification for steps 26 to 57.

| Lines | What | Verdict |
|---|---|---|
| 873-879 | Areas, wind, holy areas, spheres, difficult terrain | **Stays**: battlefield cleanup |
| 882-895 | Summons sent away, lists emptied, their AI profiles destroyed | **Stays** (R12) |
| 898-899 | Mirror images, melee reactions | **Stops** as a wipe. Images end with their effect (27, 29) |
| 900 | `CurseTracker.ClearAll` | **Stops** (done in step 26: `LiftCurses` lifts the party's curses, penalty and record). This loses the Bestow Curse record. Enemy slots clear their own curses at reuse (`GameManager.NPCSetup.cs`, `ResetCharacterSlotForSpawn`) |
| 905-924, 1056-1061 | Party back to its four start squares | **Stays, and is easy to miss.** Nothing else puts a continuing party member back: without it the next fight starts wherever the last one ended |
| 933 | A started full-round action dropped | **Stays** |
| 935-936 | Rage ends | **Stays for the rage of the fight** (its rounds are over within the minute, 20) |
| 940 | `WildShapeRules.RefreshForRest`: own form, uses back | **Stops.** Hours per level (PHB p.37) |
| 943-945 | Every tracked spell effect | **Stops** |
| 950-955 | Held charge, all slots, `ActiveBuffs`, the Mage Armor fields | **Stops.** The Mage Armor fields must then end with the effect (27) |
| 957-958 | Every condition | **Stops.** Replaced by the table of step 28 |
| 963 | Hostile domination | **Stops**, with the special case of R13 |
| 965-980 | Twelve single-spell clears, resist and protection lists, size | **Stops.** Each ends with its spell |
| 981-1016 | Per-day counters (list in step 37) | **Stops**, moves to the day |
| 1017 | `TemporarySTRBonus = 0` | **Stops**, ends with the Strength domain's rounds |
| 1018 | `IsFatigued = false` | **Stays for rage's fatigue only** (PHB p.25). Every other fatigue is a condition |
| 1020-1021 | Poisons | **Stays**: their secondaries were rolled at the fight's end already |
| 1026-1045 | Spells on carried items | **Stops** |
| 1050-1054 | Nonlethal, temporary hit points, `BonusMaxHP`, full hit points | **Stops.** This is what revives the dead |
| 1063 | `StartNewTurn` | **Stays**: fresh action economy |
| 1067, 1070 | Rings, wondrous items | **Stops**, moves to the day |
| 1072-1075 | Log lines, one of them false | **Goes** |

**What each reset touches.** Nothing is evened out in this step.

| State | R: rest GM:869 | N: next encounter GM:1116 | H: `Harness_ResetWorld` Harn:259 | P: new party End:435 | E: `OnCombatEnded` GM:4012 (not run after an ordinary victory) |
|---|---|---|---|---|---|
| Areas, winds | yes | yes | by N | by N | yes |
| Holy areas, spheres | yes | yes | by N | by N | no |
| Difficult terrain of areas | yes | yes | by N | by N | yes |
| Grease | no | yes | yes | by N | yes |
| Summons | destroyed, still listed in `NPCs` | no | removed from the list too | destroyed, still listed | no |
| Grapple links | only those of summons | no | all released | all released | no |
| Mirror images, melee reactions, curses | yes; since step 26 it lifts the party's curses and forgets nobody's | no | images only | yes | yes; since step 26 not the curses |
| Emanations (`EffectService.ClearAll`) | **no** | **no** | **no** | **no** | yes |
| Aura and fear immunities | no | no | yes | yes | yes |
| Readied actions, runs, memory, light, party's view, awareness, open casts, coroutines | started action only | yes | by N | by N | no |
| Enemy slots off the map | no | yes | yes | by N | no |
| Items on the ground | **no** | **no** | yes | **no** | no |
| List of defeated enemies | no | no (cleared at the next start, GM:3646) | yes | yes | no |
| Gold | no | no | yes | yes | no |
| Stash | no | no | **no** | yes | no |
| Crafting days, rest count | count + 1 | no | no | **no** | no |
| Session numbers (fights, loot, XP) | no | no | no | yes | no |

`ResetCombatStateForNextEncounter` is almost all real cleanup and stays. It never touches hit points, slots or conditions, so it needs no split. Two points for later: it clears the combat log (GM:1300), and besides the "no" rows above it leaves aid another bonuses (CMB-417) and an unloaded crossbow (CMB-343).

**Must not change.** Any order. The return with no party (GM:902). The log lines, the false one included (GM:1074): filing it is enough.

**Tests.** The five scenarios of step 2, `rules/combat-end-domination-cleared-by-rest`, `FatigueExhaustionTests`, the rests in scenarios. `campaign/dmg-dungeon` seeds 1-3 hash-equal to step 7. The full set, because the runner rests after every job. The ActionLimitRules pin and the SummonDespawnTiming rest pin are deleted in this commit.

**Docs.** `PARTY_MANAGEMENT.md` 2.7 (its table was corrected in step 2), `docs/ARCHITECTURE.md`.

**Issues.** File at the next free IDs: loose items stay into later fights (closed at step 28); Remove Curse cannot find a curse after the rest (closed at step 26); the false log line (closed at step 57). TST-006 narrowed.

**Risks.** `WildShapeRules.RefreshForRest` must run before the effects are removed (comment at GM:938), and hit points last.

### 9. The campaign soak and baseline A (`gl-soak`)

> **Built 2026-12-27,** whole. Baseline A, its numbers and its weaknesses are in `docs/TESTING.md` 3.2, how to run and read the soak in 3.5. What to know:
>
> - *A3 is a scenario of its own,* `campaign/dmg-dungeon-3rd`; A1 and A-long are `campaign/dmg-dungeon`, the second with `legs=40`. **Later steps repeat the three calls of 3.5** and compare the hashes of trace and record of every leg (command in 3.5). The event `party` moved every campaign hash once, the records are equal to step 8's.
> - *The three runs take about 12 minutes.* No seed was cut.
> - *A-long does not cross the change from three to four fights:* no campaign from 1st level reaches 3rd, one of the four reaches 2nd. A long run from 3rd level (`campaign/dmg-dungeon-3rd` 1-4, `legs=40`) reaches 4th; it is recorded beside the baseline and is not part of it.
> - *The treasure is above the DMG's at 1st level and below it at 3rd.* The table below expected it higher everywhere.
> - *XP each* is the share of the fight: a hero from 3rd level is lifted from 0 to 3,000 XP by his first award (step 11 ends that), which would have stood in the number.
> - Columns beyond the list below, at the end: scenario, stop, heroes, the treasure roll alone, objects in the scene, a level-up with another Constitution modifier, the most fights, the hashes of trace and record, numbers that could not be read; in the party file scenario, state, Constitution modifier now and at each level-up. `EventColumns` keeps the trace's event apart from later columns of the file.

**Goal.** The many-fights test at full size, in days of three and four fights, with the numbers to hold against the DMG. Its first run is the baseline of today's rules.

**Rule.** The expectations in the table below.

**Code today.** `ScenarioBatchDriver` merges only `soak-rows.tsv` (`ScenarioBatchDriver.cs:277`), so it needs a second call.

**Change.** New `Tests/Scenarios/CampaignStats.cs`. It writes `campaign-legs.tsv` and `campaign-party.tsv` to the run folder and a "campaign" part to `summary.json`, and merges several runs. Columns can only be added at the end. `soak-rows.tsv` is not touched.

| File | Columns |
|---|---|
| `campaign-legs.tsv`, one line per fight | campaign seed, rep, leg, party level, dungeon level, encounter, enemies, encounter level of the table, encounter level the code computed, outcome, rounds, hit points lost %, spell levels spent %, daily uses spent, heroes down, heroes dead, XP each, levels gained, coins, items taken, their list value, gold after, notes of `LegCheck`, errors between fights, rests so far, clock (empty until step 14), day, fight of the day, fights that day, start level of the job |
| `campaign-party.tsv`, three lines per hero and fight (start, fight end, next start) | hit points and maximum, nonlethal, slots left per level, each daily use left, conditions, tracked spells with rounds left, ability damage and drain, diseases, poisons, XP, class levels, consumables held |

The start-of-leg party line also goes into the leg's trace as one "party" event, so a change between fights moves the next leg's hash. No other job emits that event.

**The numbers to report against the DMG.**

| Number | By the book | Page | Today's likely value |
|---|---|---|---|
| Fights a day | 3 at average level 1 and 2, 4 from 3 on, by the owner's rule; about 4 at encounter level = party level in the DMG | DMG 49 | in Fresh mode a label only: the party rests after each |
| Means used per such fight | about 20% | DMG 49 | The measure that means something now: the higher of hit points lost and spell levels spent |
| Fights per level gained | 13.3 | DMG 41 | near it, moved by the wrong encounter mix |
| XP each per fight at par, four heroes | 75 x level (derived) | DMG 37-38 | equal: the table is right |
| Treasure per fight at encounter level 1 to 8 | 300, 600, 900, 1,200, 1,600, 2,000, 2,600, 3,400 gp | DMG 51 | higher: the encounter level is overstated (ENC-030) and enemies' gear comes on top |
| Wealth per hero on reaching 2nd to 8th | 900, 2,700, 5,400, 9,000, 13,000, 19,000, 27,000 gp | DMG 135 | report only |
| Campaigns lost, by party level and by fight of the day | none | | report only |
| Heroes dead, by party level and by fight of the day | none | | report only |

**Size.** Quick Start fighter, rogue, cleric and wizard, `perSession=5`, `Carry = Fresh`:

| Run | Start | Legs | Seeds | Purpose |
|---|---|---|---|---|
| A1 | 1st level | 12 (four fight days) | 1-20 | The start of the game |
| A3 | 3rd level | 12 (three fight days of four) | 1-20 | Comparable with the old soaks |
| A-long | 1st level | 40 | 1-4 | Crosses the change from three to four fights and reaches 4th |

**Run time, an estimate.** The three soaks of 2026-12-26 took 1.6, 3.2 and 2.8 seconds per job. At 2.5 to 3 seconds per leg, the 640 legs of the three runs are 27 to 32 minutes at most, less for campaigns that end early. The random soak's third of that day lost 1 of 17 fights on tables 1 to 3, but with a 3rd-level party; it says nothing about the 1st-level runs. **Measure it in the first run.** If it passes 20 minutes, cut A1 and A3 to 12 seeds, not A-long.

**What fails the soak.** An exception, a broken invariant, an error between fights, a soft lock. Not a defeat. No limit is set on the numbers in block 1.

**Known weaknesses of the baseline,** to be written beside it:

- In Fresh mode a day is only a label. The baseline says nothing about attrition; that begins with Day mode (step 29).
- The party buys nothing and uses none of its loot (ITM-016 makes most of it unusable). It gets stronger only by level.
- The heroes are run by the enemy AI. It measures the AI's play, not a player's.
- Level-ups happen while the fight's spells still run (CHR-195). A hero under Bear's Endurance keeps the extra hit points for good (`ApplyPendingLevelUp` reads `CONMod` live, CS:5102). Record the Constitution modifier used, so such a hero can be found.

**Must not change.** Existing soak reports. `SoakScenarios.QuickStartLevel = 3` (`SoakScenarios.cs:41`) and `DungeonLevelForSeed` serve the old soaks only.

**Tests.** `CampaignStatsTests`: columns, merge, a campaign lost at leg 1, one that stops at the cap. `campaign/dmg-dungeon` twice on seeds 1-3: equal.

**Docs.** `docs/TESTING.md` 3.2 (baseline A), 3.5 (how to run it: always its own batch).

**Issues.** ITM-042: closed for combat, loot, XP and level-up; the store part stays, so narrow it.

**Risks.** Whether the encounter list can be opened and closed 12 times in one session without piling up objects is not known; the first run shows it.

### 10. Bonus feats and skill points at the right level (`gl-chr133`)

> **Built 2026-12-27,** whole; the runs are in `docs/TESTING.md` 3.2. What to know:
>
> - *The lasting Intelligence* is `CharacterStats.LastingAbilityScore(AbilityType.INT)` (11.4, point 2). Creation counts its points by it too (`InitializeSkills`); nothing temporary is there yet, so nothing changes.
> - *The points are counted twice in a level:* with the class (`ForReachedLevel`) and again when the ability score is raised (`UpdateSkillPoints`, called by `LevelUpRules.ApplyAbility`). The summary cannot know the raise and shows the points without it.
> - *Closed too:* ITM-401 (the headband, fox's cunning and ability damage changed the points).
> - *A new monk's list* holds Improved Grapple and Stunning Fist only (PHB p.41). Improved Unarmed Strike was marked as a choice too, which nobody saw while the list was never asked after 1st level. She does not get it from the class yet (CHR-007).
> - *A curse on Intelligence* counts among the points since step 28 (CRE-291); until then it was stored as ability damage.
> - *The campaigns:* baseline A keeps its numbers. One hash moved in A-long, none in A1 and A3.

**Goal.** Fighters, wizards and monks get their bonus feat at the printed level, and skill points follow the book.

**Rule.** PHB p.38, p.41, p.57 (bonus feats); p.58-59 (skill points).

**Code today.** `LevelUpRules.ApplyClass` (step 6) applies the level and then recalculates. `RecalculateForSelectedClass` adds 1 to the class level again (Calc:69). So the test at Calc:109-111 runs one level too high. `FeatDefinitions.GetsFighterBonusFeatAtLevel` and `GetsWizardBonusFeatAtLevel` themselves are right (`Character/Feats/FeatDefinitions.cs:1252`, `:1277`).

**The trap.** Skill points are fourfold when the projected class level is 1 (Calc:81). After the level is applied, the wrong "+1" makes that 2, so the grant comes out right by accident (the display does not). **Fix the "+1" alone and every new class grants four times its points.**

**Change.**

1. Two entry points instead of one: `LevelUpCalculator.Preview(data, className)` (class level = present + 1, for the summary) and `ForReachedLevel(data, className)` (the class level just reached), over one shared body that takes the class level. `LevelUpRules.ApplyClass` calls the second.
2. The fourfold grant goes: a level-up never reaches character level 1.
3. Skill points are computed after the ability step, from the lasting Intelligence. *Which field that is was not confirmed (answered in 11.4, point 2):* `INTMod` reads `EffectiveINTScore` (CS:4063); `BaseINT` is set from the constructor's argument (CS:4883) and raised by the ability step (LUI:640). **It does not hold the racial adjustment** (seen in step 3's record: a half-orc with Int 6 has `BaseINT` 8), so the race's part must be added, and drain taken off.

**Must not change.** Creation's own 1st-level feats. General feats at 3, 6, ... go by character level.

**Tests.** New golden lines for exactly these: (the lines for 2nd and 3rd exist since step 3) fighter bonus feat on reaching 2, 4, 6, 8 and not 3, 5, 7; wizard at 5, not 4; monk 1, 2 and 6; a fighter 1 who adds rogue sees and gets 8 points with Int 10; a wizard who raises Int to an even number at 4th gets the new point at once. `ClassLevelFeatureProgressionTests` calls the calculator before the level is applied (`:87`), so it stays green through the fault: add the applied case. **Every other golden line stays equal.**

**Hashes.** None of the old ones: no scenario runs the calculator. Campaign legs move from the first leg after a level where the fighter (from 2nd on), or the wizard at 4th and 5th, takes a feat.

**Docs.** `PARTY_MANAGEMENT.md` 2.3, `KNOWN_ISSUES.md` counts.

**Issues.** Closes CHR-133. CHR-155 (points can be saved) stays.

**Risks.** Until step 18 custom characters are levelled from 1st to 3rd by the same code (GM:2143-2147), so creation changes too: a custom fighter picks his feat on reaching 2nd, not 3rd; the number of feats at 3rd is the same. In a skirmish that stays so. From step 18 on nobody is levelled at the creation of a campaign, and this code runs first after a fight. So this step must stand **before** Step 18, or every new fighter misses his feat at 2nd in play.

### 11. One level for each award (`gl-chr080`)

> **Built 2026-12-27,** whole; the runs are in `docs/TESTING.md` 3.2. What to know:
>
> - *What was lost* stands in the new `CombatXPResult.CharacterXPLost`, and the XP window names it (`CombatEndXPUI.AwardLine`); without that the window would have called the difference a multiclass penalty. **Step 12 changes the penalty and keeps the two apart.**
> - *`CharacterXPGained` counts from the level's floor,* not from the total before: a hero below the floor (a test party made without `SetupCreatedCharacters`) is lifted first, which is no gain. An award of 0 gains 0.
> - *Each fight is one award* (delegated RAW reading, 2026-12-27, `docs/systems/RULES_COVERAGE.md` 4.1): PHB p.58 speaks of the reward of one adventure, DMG p.36 lets the DM choose when to award. So a hero can gain a level after each fight of a day.
> - *The campaigns:* the first leg of A3 moved in all 20 seeds, only by the XP in the `party` event. No award of the runs is cut.

**Goal.** An award raises a character by one level at most; what goes beyond is lost.

**Rule.** PHB p.58; Table 3-2 on p.22 for the totals.

**Code today.** `AddExperience` lifts the total to the level's floor (CS:5033-5037), adds the award, sets `Level` to whatever the total reaches and queues all of them (CS:5042-5049). `SetupCreatedCharacters` never sets `ExperiencePoints`, so a 3rd-level hero starts at 0 XP (CHR-199).

**Change.**

1. In `AddExperience`, after the floor: cap the new total at `GetXPForLevel(oldLevel + 2) - 1`. Log the XP lost. `CombatXPResult.CharacterXPGained` takes the amount really added, read from the total before and after, because `CalculateXPForCombat` computes it apart today (`Character/Progression/ExperienceCalculator.cs:100`, `:113`).
2. `SetupCreatedCharacters` sets `ExperiencePoints` to `GetXPForLevel(targetLevel)`; the floor stays as a guard. A 1st-level party rightly starts at 0 XP; the line is kept because a recruit who starts above 1st stands at the start of his level (DMG p.42, step 48, which makes him through the same method), and because test parties and the skirmish start at 3rd.
3. A character who still has a pending level-up when the next award comes: `Level` already counts the pending one, so the cap works from there. No path in play leaves one pending; test it once.

**Must not change.** Several level-ups queued by character creation (GM:2145), which writes `PendingLevelUps` itself.

**Tests.** `ExperienceCalculatorTests`: a 1st-level hero with 0 XP and an award of 5,000 ends at 2nd level with 2,999; one at 999 XP and an award of 3,000 ends at 2nd with 2,999 as well; a new 3rd-level hero has 3,000. **`RangerClassRulesTests.cs:481-482` expects three levels from one `AddExperience`**: it is a test of ranger feats, so let it queue the levels by `PendingLevelUps` instead.

**Hashes.** None of the old ones. Campaign legs only if one fight gave two levels, which should not happen at 3rd level and up and is possible at 1st; the party file's XP column moves with point 2, and so does the "party" event of leg 1.

**Docs.** `PARTY_MANAGEMENT.md` 2.2, `KNOWN_ISSUES.md`.

**Issues.** Closes CHR-080 and CHR-199.

**Risks.** Low.

### 12. The multiclass penalty, and baseline B (`gl-chr058`)

> **Built 2026-12-28,** whole; baseline B and the runs are in `docs/TESTING.md` 3.2. What to know:
>
> - *Baseline B:* batches 20261228-002826 (A1), -003458 (A3) and -004009 (A-long). Its legs are those of step 11, hash and record; **later steps compare with these.**
> - *Nothing is stored:* `CharacterStats.XpPenaltyPercent` counts from the present class levels at each read, and `HasXPPenalty` is "above 0". `RecalculateXPPenaltyStatus` is gone. So step 40 (losing a level) has nothing to update for it.
> - *The two details:* of two classes tied for highest, a human leaves out one, whichever; NPC classes count like any other (delegated RAW reading, 2026-12-28, `docs/systems/RULES_COVERAGE.md` 4.1).
> - *No class levels:* the levels that stand for racial Hit Dice (MM p.309) and an innate caster level.
> - *`multiclass=cleric` from 3rd level shows the penalty* on the elven rogue alone. With `wizard` nobody of the four pays one: it is the elves' favored class, the fighter is a dwarf, the cleric a human.

**Goal.** 20% less XP for each class that is two or more levels below the highest, without the favored class. Then record the baseline that the rest of the plan is measured against.

**Rule.** PHB p.60 (section 5).

**Code today.** `RecalculateXPPenaltyStatus` (CS:5138-5174) drops every class at the highest level first, so two classes can never be penalized (`relevant.Count <= 1`, CS:5165). "Any" returns with no penalty at all (CS:5156). `GetEffectiveXpGain` takes a flat 20% (CS:4967).

**Change.** New `XpPenaltyPercent` (int) computed by one pure function `MulticlassXpRules.PenaltyPercent(classLevels, favoredClass)` in `Character/Progression/`. `HasXPPenalty` stays as "percent > 0". The two places that print "-20%" show the number (LUI:217, `CharacterSheetUI.cs:741`).

**Two details to settle in the PHB:** two classes tied for highest with favored class "Any" (leave out one of them; the result is the same), and whether NPC classes count (no player has one).

**Must not change.** Single-class characters. Racial Hit Dice are not classes.

**Tests.** New `MulticlassXpRulesTests`: gnome fighter 5/wizard 1 pays 20%; human fighter 5/wizard 1 pays nothing; three classes with two far behind pay 40%; dwarf fighter 1/cleric 5 pays nothing; levels within one pay nothing; the penalty ends when the classes are even again. One campaign with the `multiclass=` option.

**Hashes.** None outside multiclass campaigns.

**Then baseline B:** runs A1, A3 and A-long as in step 9, in `docs/TESTING.md` 3.2, with every moved leg placed at steps 10, 11 or 12.

**Docs.** `PARTY_MANAGEMENT.md` 2.2, `KNOWN_ISSUES.md`.

**Issues.** Closes CHR-058.

**Risks.** Low.

### 13. One campaign state (`gl-state`)

**Goal.** One object holds what a campaign is: purse, stash, day, numbers, and who belongs to the party, by identity, more than four if need be. The screens and services read it, and saving later means writing that object out.

**Rule.** None.

**Code today.** Gold lives in `EconomyService._partyGold`, with a second copy in `GameManager.partyGold` that is the starting amount and the fallback (GM:152-175). The stash is held twice, `GameManager.PartyStash` (GM:93) and `EconomyService._partyStash`, and copied between them (GM:555-557, :853). The session numbers are three properties (GM:197-199). Crafting days and ring rests are static (`Crafting/CraftingTimeTracker.cs:16`, `RingUseTracker.cs:30`). A party member is only a slot, and there are exactly four (`PC1` to `PC4`, GM:40-43).

**Change.**

```csharp
// Campaign/CampaignState.cs: plain data, no MonoBehaviour, no controller references in the saved part
public sealed class CampaignState {
    public int StartingGold = 1000;
    public int Gold;                      // the party pool; step 16 turns it into the one purse, component gold included
    public PartyStash Stash;
    public bool StashSeeded;
    public int FightsWon, LootItems, RestsTaken; public long XpDefeated;
    public CampaignClock Clock;           // step 14
    public long LastDawn = -1;            // the last dawn that was handled (steps 29, 37)
    public List<CampaignMember> Members;  // living and dead, any number
    public IEnumerable<CampaignMember> Living();  public IEnumerable<CampaignMember> Fighters();  public IEnumerable<CampaignMember> Dead();
    // Added later, each field by the step that first fills it:
    // SessionMode Mode (17), FightDay NextDay (22), LoopStage Stage (24), PartyLineup Lineup (47), List<ServiceOrder> Orders (53)
}
public sealed class CampaignMember {
    public string Id;                     // made once at creation; survives a change of slot
    public string Name;
    public int Slot;                      // 0-3 while the member has one of the four places; -1 without one, or dead
    public Dictionary<string, int> PrayerHour;   // by divine class; always dawn in this plan (step 36), with no screen for it
    public Fallen Fallen;                 // null while alive; step 33, widened in step 45
    [NonSerialized] public CharacterController Controller;   // the member's own object for life (step 46)
}
public sealed class Fallen { public long DiedAt; public string Cause; public int HeldXp; public int Level; }
```

- There is one town and no other place, so no field for a place. A scouting trip (later work) may add one.
- **More than four members is a limit this step must respect.** Nothing in it may assume `Members.Count <= 4`, or that a living member has a slot or an active object. How a member without a place is kept is step 46. Steps 29, 31, 35, 36, 37, 38 and 39 ask `Living()`, never `PCs`. `Fighters()` are the members with a slot.

- `GameManager.Campaign` owns it. `EconomyService` keeps its API and its `OnGoldChanged` event and reads the state. `GameManager.PartyGold` and `PartyStash` become properties over it; `PostCombatLootCollectionTests` sets `gm.PartyStash`, so it needs a setter. The scene file holds neither name (0 hits in `MainScene.unity`).
- Members are entered where the party is made: `SetupCreatedCharacters`, `Harness_SetupPartyFromCreation`, and the test presets that replace party members (CORE-004). A single recruit joins the same way in step 48. `Campaign.MemberOf(controller)` finds one.
- `GameManager.BeginNewCampaign(int gold)` is the one place that starts over: at game start, in `StartNewPartyAfterDefeat` (End:478-482), and at the start and end of a campaign job. It clears the clock, the members, the fallen, the last dawn, the ring and crafting counters. Step 17 has given it the kind of game to start and dropped the parameter: it is `BeginSession(SessionMode mode)` now.
- **The one named change:** a new party also clears `RingUseTracker` and `CraftingTimeTracker`. Today the old party's rest count would renew the new party's weekly ring uses too early.
- `Harness_ResetWorld` keeps setting the gold of ordinary jobs (Harn:359), now through the state, and starts a fresh clock for them, so no ordinary job sees the time of the one before.

**What saving would need** (later work; a list, not work for this step):

| Data | Today | To save it |
|---|---|---|
| `CampaignState` | new | Plain data |
| Characters | `CharacterStats`: class levels, feats, instances, skills, pools, many public fields, dictionaries (CS:325, :7431), references to controllers marked NonSerialized (CS:3249, :3410, :4499-4613) | A separate `CharacterRecord` with an explicit list of fields. Unity's own serializer drops dictionaries |
| Spell slots | `SpellSlot.PreparedSpell` is a whole `SpellData` (`Spell/Data/SpellSlot.cs`) | Spell id, metamagic, used, kind of slot |
| Items | `ItemData` with everything in it; clones by id | Id plus what changed: stack, charges (stored twice, ITM-034), enhancement (twice, ITM-035), spells on it (`ItemData.cs:332`), appraised value. Treasure placeholders have no database id, so they need their own fields |
| Rings' daily uses | Keyed by `RingInstanceId`, a random id made at cloning (`ItemDatabase.cs:2087`) | Save the id with the item |
| Conditions and spells still running | Objects with an anchor controller | Between fights the anchor is empty; save type, rounds, source by name |
| Held encounters | `EncounterDefinition` is plain data (`Encounters/EncounterDefinition.cs`) | Save the definition, never the prepared stat block (step 22) |
| Enemies, areas, turn order | | Nothing: save only between fights |

The first save step can use the dump of step 3 as its test: load, dump, compare.

**Must not change.** The starting numbers. Hashes: baseline B and the full set equal.

**Tests.** `EconomyServiceTests`, `StoreSellingRulesTests`, `PostCombatLootCollectionTests`. New `CampaignStateTests`: gold and stash are one thing from every door; a new campaign starts clean, the counters included; a won fight keeps everything; a member is found by controller and by id after its slot is hidden; a fifth member with slot -1 is found by id, is in `Living()` and not in `Fighters()`.

**Docs.** `docs/ARCHITECTURE.md`, `PARTY_MANAGEMENT.md` 2.4 and 2.6.

**Issues.** File and fix the counters that survive a new party. CORE-023 narrowed if the unused copy of the session numbers in `EncounterService` goes.

**Risks.** `GameManager.Awake` runs before the scene's references are set (CORE-009). Create the state in the field initializer.

> **Built 2026-12-28,** whole; the runs are in `docs/TESTING.md` 3.2: no hash moved, baseline B is equal. What to know:
>
> - *Where:* `Campaign/CampaignState.cs` (`CampaignState`, `CampaignMember`, `Fallen`) and `_Core/GameManager.Campaign.cs` (`Campaign`, `BeginNewCampaign`, `EnterPartyMember`, `EnterTestPartyMembers`). The state is one object for the whole session: `BeginNewCampaign` empties it and does not replace it, so `EconomyService` may hold it.
> - *Not there yet:* `Clock` (step 14 adds the field, starts it over in `BeginNewCampaign`, and gives ordinary jobs a fresh one in `Harness_ResetWorld`). `LastDawn`, `PrayerHour` and `Fallen` exist and nothing fills them.
> - *Joining and leaving:* `EnterPartyMember` runs when a party slot has got its new character, and `ResetPCSlotForNewCharacter`, which wipes a slot before that, takes the old member off the list. Hiding a slot changes nothing. A slot's object is the member's object today; steps 46 and 47 change that, and then `Leave(controller)` must not run for a member who only gives up his place. A slot that a harness job does not use has no member.
> - *An empty stash that stays empty* is `Campaign.NewStash(stayEmpty: true)` (fact S3; steps 17 and 18). `EconomyService.ResetForNewParty` and `Harness_UseEmptyStash` are gone.
> - *The leak:* CORE-043, filed and closed here. `RingUseTracker.Reset` gives every use back and keeps the powers registered, because a ring registers only when it is put on: cleared, a worn ring would have no uses at all. Step 37 must keep that in mind.
> - *Left-over heroes are no members:* a party smaller than four, made after a defeat, leaves heroes of the lost party in the other slots, and the next preset shows them again (step 17 ends that). Of the presets only a test preset adds members, and only the characters it has just made (`EnterTestPartyMembers`).
> - *`CraftingTimeTracker.Reset`* clears the two counters only; whoever listens to `OnDaysAdvanced` stays (nobody does today).
> - *`RestsTaken`* counts every full rest (`RestorePartyAfterCombat`); nothing shows it.
> - *For tests:* `Harness_OnPartySlots` lends a suite the four party slots and an empty enemy pool. Every campaign leg checks that the members are its heroes and the same as in the leg before.

### 14. One clock (`gl-clock`)

**Goal.** One count of time: rounds, minutes, hours, days. Fights add their rounds. Nothing asks it yet, so no rule changes.

**Rule.** PHB p.138 for the units; R2 and R3 for dawn and the start.

**Code today.** 1 round = 6 seconds and the round factors are in `SpellDurationRules` (`Spell/Casting/SpellDurationRules.cs:21-23`); GM has its own copy of the day (GM:207). `OnNewRound` fires once for each round, the surprise round 0 included (`Services/TurnService.cs:286`, `:473`; GM:3920). `ProcessDailyEffects` hangs on round 14,400 of a single fight (GM:3955), which never comes.

| Counter | Counts | Who changes it | Who reads it |
|---|---|---|---|
| `CraftingTimeTracker` | Days crafted in total, and since the last long rest | `CraftingExecutor.cs:488` only. `OnLongRest` has no caller | Nobody. `OnDaysAdvanced` has no subscriber |
| `RingUseTracker` | Uses per ring power, and rests | `OnRest`, by the rest (GM:1067) | Ring activation. Daily means per rest, weekly per seven rests |

**Change.**

```csharp
// Campaign/CampaignClock.cs
public sealed class CampaignClock {
    public const int StartHour = 7, DawnHour = 6, FirstFightHour = 8, NightHour = 22;
    public long Now { get; private set; }               // whole rounds since the campaign began; the only stored number
    public int Day { get; }  public int HourOfDay { get; }  public int MinuteOfHour { get; }   // Now = 0 is day 1, 7:00
    public void AddCombatRound();                       // counts; raises nothing
    public void Advance(long rounds, TimeReason reason);   // Rest, Preparation, Action, Aftermath, Gear, Care, Break, Shopping (always 0 for now), DayOff, Night
    public void AdvanceTo(int hour, TimeReason reason);    // to the next time the clock shows that hour
    public long RoundsUntil(int hour);
    public void ReportFightTime();                      // after a fight: raises the hours and dawns the fight crossed
    public event Action<long, TimeReason> Advanced;     // a stretch of time outside a fight
    public event Action<long> HourPassed;               // the value of Now at the full hour
    public event Action<long> DawnPassed;               // the value of Now at 6:00
}
```

- **A campaign starts at 7:00**, in the hour before the first fight, with spells prepared, so day 1 has the same shape as every later fight day (R3).
- **A long advance is cut at every full hour.** For each stretch it moves `Now`, raises `Advanced` for that stretch, then `HourPassed`, then `DawnPassed` when the hour is dawn. So every hour and dawn is reported, in order, and the rounds before it have already passed. `AdvanceTo` goes through `Advance`, so it is cut the same way.
- **Who ticks.** `OnNewRound` calls `AddCombatRound` first; a fight of n started rounds adds n. That raises nothing, because the fight ticks its own durations. The hours and dawns it crossed are kept and raised by `ReportFightTime`, which the aftermath stage calls from step 29 on. `Advanced` is never raised for combat rounds, so nothing can tick twice.
- `CraftingTimeTracker` keeps its own count and does **not** move the clock (decision c8).
- `RingUseTracker` stays. It moves to calendar days in step 37. To move it now would freeze every daily ring power, since no day passes.
- The rest adds no time, neither here nor while it still runs after every fight. Once it is only the stand-in for the day off (step 33), the day off passes its time on the clock (decision c9).
- GM:207 uses `SpellDurationRules.RoundsPerDay`. The step 9 column "clock" is filled.

**Must not change.** The branch at GM:3955. It goes in step 29.

**Tests.** `CampaignClockTests`: day 1, 7:00 at the start; carry from rounds to days; a surprise round counts; one advance of three days reports 72 hours and 3 dawns in order; a fight across dawn reports it once, at `ReportFightTime`; a new campaign starts at 0; a fight day of three fights with two breaks of two hours ends between 12:00 and 12:15; `AdvanceTo(6)` from 22:00 raises eight hours and one dawn; crafting leaves the clock alone. In `campaign/smoke`: the clock equals the sum of the rounds. Full set and baseline B equal; the clock is a column, not a trace event.

**Docs.** `PARTY_MANAGEMENT.md` 2.5 and 2.7, `docs/ARCHITECTURE.md`.

**Issues.** CORE-035 narrowed (a clock exists).

**Risks.** Low.

> **Built 2026-12-28,** whole; the runs are in `docs/TESTING.md` 3.2: no hash moved, baseline B is equal. What to know:
>
> - *Where:* `Campaign/CampaignClock.cs` (`CampaignClock`, `TimeReason`), held by `GameManager.Campaign.Clock`; the one line in play is the first of `GameManager.OnNewRound`. The clock is started over (`StartOver`) and never replaced, so a listener subscribes once (step 29). `CampaignState.StartClockOver` starts it over together with `LastDawn`; `ClearHistory` and `Harness_ResetWorld` call it.
> - *`AdvanceTo(hour)` and `RoundsUntil(hour)` always go forward:* at exactly 6:00 the next 6:00 is tomorrow's, 14,400 rounds away. Two dawns are therefore two calls of `AdvanceTo(6)`. A step that wants "until 8:00, if it is not 8:00 yet" (24, 32, 36) compares with a stored time, as `NextFightAt - Clock.Now` does, or it loses a day.
> - *Fight time that nobody reported* is reported first when `Advance` is called, so no hour is lost, comes twice or comes late if a stage forgets `ReportFightTime`. Besides `Now` the clock keeps the number of hours it has reported; the two differ only between a fight and its report, so a field-based save writes both, and one that keeps `Now` alone must set the other to `Now / RoundsPerHour`, or every hour and dawn since day 1 is raised again. The events are not serialized: who listens subscribes again after a load.
> - *A listener may advance the clock itself:* that time comes on top and passes as soon as everybody has heard the running stretch, its hour and its dawn, before the rest of the running advance. So hours and dawns stay in order for every listener, whoever subscribed first; but inside a listener `Advance` returns before the time has passed. It must not start the clock over: the rest of a running `Advance` would then count for the new campaign. Step 33, where a defeat may follow from passing time, begins the new campaign only after `Advance` has returned.
> - *`Day` is the calendar day, from midnight;* daily powers and prayers follow `DawnPassed` (R2).
> - *The column "clock"* of `campaign-legs.tsv` is `Now` at the fight's end, before anything of the aftermath; step 25 adds the clock at the start. It is in neither the trace nor `leg.txt`. Every won leg also fails if the clock did not count exactly the rounds its trace shows, the surprise round included.

### 15. Midpoint regression (`gl-close`)

> **Run 2026-12-28** on 1f9172de, whole; the runs are in `docs/TESTING.md` 3.2 ("Midpoint regression of the gameplay loop"). Everything passes: both static passes OK, 0 Fail, every old hash equal to the launch baseline, all 412 campaign fights equal to baseline B, and against baseline A only the legs that steps 10 and 11 name moved. Decision times within 25% of the launch, the legal-set counts unchanged. **Nothing blocks step 16.** Filed: TST-063 (Low, tooling: the editor crashed once between two runs), nothing in the game. Open: the owner's hand check of section 10.

**Goal.** Show that block 1 changed only what steps 10 to 13 name. It blocks everything after it.

**Runs, docs, hand check.** Section 10, with the campaign runs A1, A3 and A-long of step 9.

**Issues.** What the run finds is filed and fixed in a follow-up before step 26.

**Risks.** None of its own. A safe place to stop. The hand check is still a 3rd-level game: the 1st-level start comes at step 18.

**Block 2: the frame (steps 16 to 25)**

### 16. One purse (`town-purse`)

**Goal.** The party has one purse, and store, crafting, spell components, lodging and services pay from it. It counts copper, so an inn can be paid exactly.

**Rule.** 10 cp to the sp, 10 sp to the gp (PHB p.112). A costly component must be owned (PHB p.174). The shared purse itself is a convenience: PHB p.167-168 suggests a party fund and even shares.

**Code today.**
- Purse: `CampaignState.Gold` (since step 13 the one place), whole gp, changed through `EconomyService.PartyGold`. Paid in at Loot:62 and `StoreUI.cs:2293`, out at `StoreUI.cs:2059`.
- `CharacterStats.ComponentGold = 1000` for everyone (CS:344), 0 for NPCs (Setup:1082). Read and written by Comp:177, :306-307, :325; `Crafting/CraftingExecutor.cs:60`, :76, :84, :112; `Crafting/CraftingValidator.cs:280`; `UI/Crafting/CraftingWorkshopUI.cs:1037`, :1040, :1281, :1300; `SpendComponentGold` (CS:5004); the refund at Cast:7309.

**Change.**

```csharp
// Campaign/Purse.cs
public sealed class Purse {
    public long Copper { get; private set; }
    public int WholeGp { get; }                    // rounded down, what the old API returns
    public bool TrySpend(long cp); public void Add(long cp); public event Action Changed;
    public static string Format(long cp);          // "3 gp 2 sp"
}
public static class PurseOf { public static Purse Of(CharacterStats s); }   // the party's for a member, else the creature's own
```

- `CampaignState.Purse` replaces `CampaignState.Gold`. `EconomyService` keeps its API and event; `SpendGold(n)` spends n x 100.
- `CharacterStats.ComponentGold` becomes the creature's `OwnPurse`, **0 by default**. `PurseOf.Of` asks `Campaign.MemberOf`, never `IsControllable`: an NPC with money pays by the same line of code (parity). It answers with the creature's own purse when there is no campaign, so static tests keep their explicit amounts.
- All readers above go through `PurseOf`. The refunds go back where they came from.
- **Starting money.** The 1,000 gp of component gold for each hero is gone. The party's 1,000 gp stay; step 20 replaces them in a campaign with package or rolled gold.
- The harness sets 1,000 gp for each job as today (Harn:359).

**Must not change.** What a component costs and when it is spent. The words of the log line at Comp:316, which prints the gold left: it is hashed. With 1,000 gp in both pools the number is the same for the first payer.

**Hashes.** Expected to move: jobs in which two heroes pay for components in one fight (the second line prints a smaller number) or in which the party runs out. List the jobs by searching the traces for "of components left" before the change.

**Tests.** `PurseTests`: copper carry; spending more than is there changes nothing; a member and the store see one purse; an NPC pays from its own; a refund returns to the same purse. `EconomyServiceTests`, `StoreSellingRulesTests` unchanged. `CraftingSystemTests` (:345-387) and `SpellComponentRulesTests` (:241-275) set own money explicitly; fixtures that rely on the default 1,000 need it set. Campaign job: money found in leg 1 pays for a component in leg 2.

**Docs.** `PARTY_MANAGEMENT.md` 2.4, `docs/architecture/items-and-economy.md`, `docs/architecture/spells.md`.

**Issues.** Closes ITM-029. Narrows ITM-489 (the component gold is gone) and ITM-155, ITM-124 (the purse can hold copper; item prices stay whole gp).

**Risks.** Until loot arrives, a party can no longer afford what four times 1,000 gp paid for. That is the point, but tell the owner. The skirmish mode of step 17 inherits the one purse too.

**Where.** Right after the midpoint, with its own hash baseline: the steps after it can then claim equal hashes against it, and no campaign ever has two pools (decision M8). Run the caster soak before the commit.

> **Built 2026-12-28,** whole; the runs are in `docs/TESTING.md` 3.2. Five hashes moved, `rules/holy-area-overlap` seeds 1-5 (the second payer's line shows 850 gp in place of 950); baseline B is equal. What to know:
>
> - *Where:* `Campaign/Purse.cs` (`Purse`, `PurseOf`). The party's purse is `CampaignState.Purse`; it is set and never replaced, as the clock is, so a listener subscribes once. `CharacterStats.SpendComponentGold` is gone; `CraftingExecutor` spends and refunds through one `Purse` it looks up once.
> - *Exact amounts* go through `TrySpend` and `Add`, in copper. `EconomyService.PartyGold` reads whole gp, and **setting it drops silver and copper**: `PartyGold += n` loses them, `AddGold(n)` does not. `Purse.SetTo` is for a new game and tests. Lodging (step 55) must use `TrySpend`.
> - *`OnGoldChanged` follows the purse,* so it also comes when a member pays for a component or crafts, and when only silver changed (then with the same number).
> - *Whose purse pays* depends on membership alone: a dominated member still pays from the party's purse, a creature that fights for the party without belonging to it from its own. A left-over hero of a smaller party is no member and has no money.
> - *No fixture needed the old 1,000 gp:* the suites that pay set the money themselves.
> - *Coins of a treasure* are still rounded to whole gp when they are rolled (`TreasureResult.CoinsGPValue`), and so are sales (ITM-155).
> - *Tests:* `CampaignStateTests.WithParty` lends other suites of the folder a party of four members. `campaign/smoke-purse` is the campaign job.

### 17. Campaign and skirmish (`frame-mode`)

**Goal.** Two separate ways to play. The skirmish is the game as it is before this step, unchanged; the campaign is where all later steps work.

**Rule.** None.

**Code today.** One loop. Most of the 22 test presets re-`Init` the party's slots (GM:1888-1931, CORE-004). There is no start screen: the first thing shown is "Roll Stats" (CCUI:248). `StartNewPartyAfterDefeat` (End:435) reopens creation.

**Change.**

- `enum SessionMode { Skirmish, Campaign }` on `CampaignState` (step 13), read through `GameManager.Mode`. **The default is Skirmish**, so the harness, the static suites and every code path that knows nothing of it behave as today.
- `BeginNewCampaign(int gold)` of step 13 becomes `BeginSession(SessionMode mode)`. Skirmish: 1,000 gp, seeded stash. Campaign: the same **in this step**; step 20 changes it.
- New `UI/Start/StartMenuUI.cs`, built in code: "New campaign", "Skirmish (practice and test fights)", "Quit". It lies over the creation screen and sets the mode; creation follows. `WaitingForCharacterCreation` stays true meanwhile, so the runner's preflight sees what it sees today.
- `CompleteWithParty` closes the start menu if it is open. The harness never presses a button, so it stays in Skirmish.
- `StartNewPartyAfterDefeat` ends at the start menu instead of "Roll Stats".
- **How the campaign party stays safe:** there is one set of four slots, so the two modes never run side by side. The start menu is the only door to the skirmish, and it is reached at program start, after a defeat, or by giving up the campaign (with a question). A campaign put aside and taken up again needs saving, which is later work; until then a practice fight ends the running campaign after a warning (the owner's decision W15).
- **Fixed on the way:** `SetupCreatedCharacters` fills only as many slots as there are records, and `StartNewPartyAfterDefeat` switches all four on (End:485-491). By reading, a Quick Start of two after a defeat keeps heroes 3 and 4 of the lost party. Slots beyond the data are reset and hidden, as the harness does itself (Harn:67). Quick Start's sizes 5 and 6 go: the extra heroes are dropped today without a word (GM:1969).

**Must not change.** `EncounterSelectionUI`, the hub, the presets. The order of dice in `SetupCreatedCharacters`.

**Tests.** `Tests/Campaign/SessionModeTests.cs`: the default is Skirmish; `CompleteWithParty` leaves it so; a new session clears the old state; a party of two after a party of four has two members, by slot, by `GetCurrentPartyAverageLevel` and on the grid. Full set hash-equal; one job that boots in a fresh Play session.

**Docs.** `README.md` (controls), `docs/TESTING.md` 4.1 and 4.2, `docs/systems/ENCOUNTERS.md` 1, `UI.md`.

**Issues.** CORE-004 narrowed: a preset still replaces the skirmish party. CORE-006 narrowed (a start menu exists). File and fix: left-over heroes; sizes 5 and 6.

**Risks.** Until step 24 the campaign still ends each fight at the old menu, so CORE-004 can still hit it. That is today's state, not a new fault.

**Needs.** Steps 13 (the state) and 15.

> **Built 2026-12-28,** whole, the first light step (section 6); the runs are in `docs/TESTING.md` 3.2. No hash moved. What to know:
>
> - *Where:* `SessionMode` and `CampaignState.Mode`; `Mode`, `BeginSession`, `GiveUpCampaign`, `EmptyPartySlotsBeyond` and `PartySlots` in `_Core/GameManager.Campaign.cs`; `UI/Start/StartMenuUI.cs`. `StartingGold` is still one number for both modes; step 20 splits it in `BeginSession`.
> - *Giving up a campaign* (W15) is a button of `StartMenuUI`, "End campaign", shown while a campaign waits at the encounter list, so that list itself is untouched. It asks, then takes the way of New Party after a defeat. When the chain replaces the list (step 24), `RefreshEndCampaignButton` needs the new place: it asks `WaitingForEncounterSelection`.
> - *The slots of a smaller party* are emptied, not only hidden: no stats and no inventory, as at game start. Hiding at creation would not have been enough, because `RestoreStandardPartyLayout` showed all four at every normal encounter; it now shows the slots that hold a member (`Campaign.MemberOf`). Steps 33 and 46 change that question.
> - *Only the two ways out of creation empty slots* (`OnCharacterCreationComplete4` and the old one for two). `Harness_SetupPartyFromCreation` hides them and leaves their stats, as before.
> - *The menu has no canvas of its own,* and no later screen should: `EncounterSelectionUI` takes the first canvas it finds.
> - *A suite that presses New Party or makes a party* runs inside `Harness_KeepScreens`, around `Harness_KeepSession`: it puts creation, start menu and encounter list back.
> - *The harness:* `CompleteWithParty` closes the menu; `Harness_ResetWorld` sets the mode back to the skirmish for each job, and `Harness_BeginCampaign` begins one. Step 25 needs a way to a campaign there. The menu's 12 objects are in the column `objects` of `campaign-legs.tsv`, which is in no hash.
> - *Issues:* CORE-044 (left-over heroes) and CORE-045 (Quick Start's sizes 5 and 6) were filed and fixed in this step, and so was CORE-046, found in review: the encounter list was always opened for four characters, so a smaller party got the level and the size of a full one in the generators. None has an entry.

### 18. A campaign starts at 1st level (`frame-start-1st`)

**Goal.** Every way of making a campaign party gives four 1st-level characters. The skirmish keeps 3rd level.

**Rule.** PHB p.22, Table 3-2: 1st level at 0 XP.

**Code today.** `TargetLevel = 3` at CCUI:182, :823 and :3521. The step-by-step hero is built at 1st level and gets two pending level-ups (CCUI:2369, GM:1983-1990, :2143). The screens already ask for 1st-level amounts, because they read `CharacterLevel` (CCUI:1461, :1536, :1586, :1649). Ready-made characters come from `InitializeQuickStartCharacters` (CCUI:2868). Quick Start's list shows 6 of the 11 classes (`ShowClassSelectionDropdown`).

**Change.**

- One value, `CharacterCreationUI.StartingLevel`, set by the session (campaign 1, skirmish 3), read at the three places and by `InitializeQuickStartCharacters`, which calls `ReadyMadeCharacters.Get(cls, StartingLevel)`.
- `BuildUI` runs before the mode is known, so the four empty records are made again when the start menu closes.
- A campaign party has four members (the owner's loop). Quick Start skips its size question there and offers all 11 classes in both modes.
- Texts: the human feat subtitle (CCUI:1549) is built from the number; saves in the preview (CCUI:3329-3332) come from the class progression; the cleric's line about "1st & 2nd level" from his slots; the classes' `InfoText` loses its 3rd-level numbers ("BAB: +3", "Sneak Attack +2d6").
- Two ready-made heroes of the same class get different names, and each slot its own record: today both slots share one object.

**Must not change.** The path of queued level-ups: the skirmish uses it, and recruits will (step 48).

**Tests.** `Tests/UI/CampaignCreationTests.cs`: Play Now, Quick Start and a mixed party in campaign mode give four characters of 1st level, no pending level-up, 0 XP; in skirmish mode today's result, field by field. Full set equal.

**Docs.** `PARTY_MANAGEMENT.md` 1 (row 0) and 2.3, `README.md` lines 82-83.

**Issues.** Closes UI-070. CHR-199 no longer shows in a campaign (step 11 fixed it for all). CHR-194 (free rerolls of the scores) stays open: a small, separate fix that now matters more.

**Risks.** `OnConfirmClass` sets the level again (CCUI:822-823). A missed place gives one 3rd-level hero in a 1st-level party.

**Needs.** Step 1, step 17, and steps 10 and 11: the first level-ups of every campaign now run in play.

> **Built 2026-12-28,** whole, a light step; the runs are in `docs/TESTING.md` 3.2. No hash moved. What to know:
>
> - *Where:* the number is `CampaignState.StartingLevel`, by the mode; `CharacterCreationUI.StartingLevel` only reads it, so there is nothing to set or forget. `StartMenuUI.Choose` calls `CharacterCreationUI.MakeEmptyRecords` after `BeginSession`. A choice does it, not every closing of the menu: `CompleteWithParty` closes the menu too, when the records are already the party.
> - *Step 48* asks for a level of its own. `StartingLevel` is read in `MakeEmptyRecords`, `OnConfirmClass`, `InitializeQuickStartCharacters`, `OnClassSelectedForSlot` and `OnPremadeCharacterSelected`.
> - *Names:* `ReadyMadeCharacters.FreeName` gives "Aldric II". The ready-made sorcerer and ranger are both called Kael and are told apart the same way, and so is the name the last screen suggests for a hero built step by step. A name the player types stays as it is.
> - *Records:* `_qsAvailableCharacters` is only for the lists; each slot gets a new record from `ReadyMadeCharacters.Get`.
> - *Texts beyond the plan:* the druid's sheet has the line about the whole spell list too, and it follows Wisdom as well as the level. A 1st-level cleric or druid picks no spells at creation, so without the line his sheet would have no word on spells.
> - *Beyond the plan, from step 3's note:* SPL-578 is closed. `SpellcastingComponent.LearnSpontaneousAtInit` keeps a known spell by its own id, also when a class alias names it, so the ready-made 1st-level bard can cast his four cantrips and no level-up offers him one of them again. Five lines of the golden record of level-ups moved, all of "Bard 1" (its start, "to 2 offered", and three lines of "to 3").
> - *The suite* `Tests/UI/CampaignCreationTests.cs` builds one hero step by step in each mode, not more: the feat picker's old rows stay to the frame's end, and each further list took twice as long.

### 19. Starting kits as data (`frame-kit-rules`)

**Goal.** The PHB's packages and rolled gold exist as rules that can be tested. Nothing in play uses them yet.

**Rule.** PHB p.24-58 (packages), p.111 (rolled gold, free outfit, swaps).

The twelve packages (the armor, weapons, ammunition and gold dice of each class, with two for the fighter) and each class's rolled starting gold are entered as data from those pages by this step, which checks every line against the book first.

Three torches (bard, cleric, druid, monk, ranger), a hooded lantern (paladin, rogue, sorcerer), ten candles (wizard) and the pouch and focus belong to it. All are items today, the lantern and candle since batch 17 (`Equipment/Items/ItemIDs.cs:287-295`); comments in the class files still say they are not.

**Code today.** `ICharacterClass.SetupStartingEquipment(inv)` per class; `SpellComponentKit.Give` after it (GM:2266). No code rolls gold.

**Change.** `Campaign/Start/StartingKits.cs`:

```csharp
public enum KitKind { Legacy, Package, RolledGold }
public sealed class StartingPackage { public string Id, ClassName, Label; public List<KitItem> Items; public int GoldDice, GoldSides; }
public static class StartingKits {
    public static IReadOnlyList<StartingPackage> For(string className);
    public static int RollGold(string className);                // DiceService, with a context
    public static void GivePackage(string id, InventoryComponent inv);
}
// CharacterCreationData: public KitKind Kit = KitKind.Legacy; public string PackageId; public int StartingGold;
```

- `SetupStartingEquipment(inv, className)` (GM:2251) is called for `Legacy` only, exactly as today; the other kinds go to `StartingKits`. **Legacy is the default and must stay** for the harness, the presets (Presets:66 adds a greatsword to the fighter's kit) and the skirmish.
- With rolled gold neither kit nor `SpellComponentKit.Give` runs (R33).
- The dwarven waraxe: ship fighter A with the longsword and note it. Adding the axe is CRE-052's work and moves fights: the dwarf warrior (level 1 table, 17-20) spawns without a weapon today (`Character/Creatures/NPCDatabase_D.cs:825`).
- **Own commit, can be cut:** backpack, waterskin, rations, bedroll, sack, flint and steel, oil, thieves' tools, lute, map case, parchment, ink, pen as plain goods. No rule reads them, they fill part of the 20 visible pack slots (`Equipment/Inventory/Inventory.cs:13`), and their weight counts: the ready-made wizard has Strength 8.

**Must not change.** Any class's `SetupStartingEquipment`.

**Tests.** `Tests/Campaign/StartingKitsTests.cs`: each package item by item; every id exists; dice and factor per class (forced dice); a package's wearer is proficient with all of it; Legacy gives today's list, item by item (that is what guards the hashes).

**Docs.** `MAGIC_ITEMS.md` or the items doc, RULES_COVERAGE ch.7 and 4.1 (R31, R33).

**Issues.** With the goods: narrows ITM-455 and ITM-492.

**Risks.** Low.

**Needs.** Nothing beyond step 1.

> **Part 1 built 2026-12-28,** the kits as data, without the plain goods (the bullet "Own commit, can be cut" is part 2); a light step, its runs are in `docs/TESTING.md` 3.2. No hash moved. What to know:
>
> - *Where:* `StartingKits` with `For`, `Get`, `RollGold`, `RollPackageGold` and `GivePackage`; `GameManager.GiveStartingKit` chooses by `CharacterCreationData.Kit`. An unknown package id or class throws, and so does a package of another class. **Step 20** has to set `Kit`, `PackageId` and `StartingGold`: a record of kind Package without an id is an error, a change of class has to clear `PackageId` and `StartingGold`, and nothing puts `StartingGold` in the purse yet.
> - *Rolled gold* gives no item, but works the character's numbers out again: his stats are made with his class's default armor, shield and weapon die.
> - *The pouch:* the book's cleric and druid packages name none. `GivePackage` ends with `SpellComponentKit.Give`, so both get one, as every caster does (decision D3 of the cast core). The lists themselves hold only what the book names.
> - *The symbol:* an evil cleric gets a wooden unholy symbol in place of the holy one (PHB p.111, a swap of equal value).
> - *Fighter A* has the longsword for the dwarven waraxe (CRE-052).
> - *The monk's* sling stones (PHB p.42) are read as bullets (PHB p.121 makes stones worse; the game has none).
> - *For step 20's screen:* `CharacterCreationUI.BuildClassKit` still shows the class's own kit; `GivePackage` works on such a scratch inventory without an owner too, but then adds no pouch.
> - *For part 2:* candles do not stack, so the wizard's ten fill ten of the 20 visible pack slots, and with the plain goods his package needs more than 20.

> **Part 2 built 2026-12-28,** the plain goods (the bullet "Own commit, can be cut"); a light step, its runs are in `docs/TESTING.md` 3.2. No hash moved. What to know:
>
> - *Where:* thirteen items in `ItemDatabase.RegisterPlainGoods`, sold by the store under "Gear", and in the packages: `StartingKits.TravelGear` (backpack, waterskin, rations, bedroll, sack, flint and steel) is in all twelve; the lute, the oil, the thieves' tools and the writing things stand in the packages that name them. The class kits (`Legacy`) are as they were.
> - *Prices* are whole gp like all others (ITM-155): bedroll, sack, oil, parchment and inkpen cost nothing in the store, a day's rations 1 gp.
> - *Small characters:* the goods that Table 7-8 marks weigh a quarter for a Small owner (`ItemData.WeightFor`, PHB p.129). His normal size counts, not that of an Alter Self form (`AlterSelfRules.NormalSize`). The sizes of weapons and armor are still not counted (ITM-222).
> - *The loads,* with the ready-made characters of 1st level: the wizard (Strength 8) stays lightly loaded, 25 lb. of 26; his spellbook (3 lb.) will change that once it is an item (SPL-324). The bard, the cleric and the druid have a medium load, with or without the goods. **The sorcerer (Strength 8) has a medium load because of them** (30.5 lb., 17.5 of them goods, where 26 is the limit): slower, Dexterity bonus at most +3, and a check penalty of 3. Both weigh 1 lb. more than by the book, because ten bolts weigh as a whole bundle of twenty (ITM-013, ITM-154); the bard, the cleric and the rogue carry that pound too. No class of load above changes by it for the sorcerer and the wizard. **Step 20** should show the load beside the package (as the game counts it, with that pound), so that the player can leave the bedroll or the oil in the stash.
> - *The pack window of a fight* shows 20 slots (UI-077). The wizard's package fills 25; what is hidden are five of his ten candles.
> - *Left out:* the wizard's spellbook, which is no item (SPL-324), and the free outfit (ITM-492).

### 20. The kit choice, and the free riches go (`frame-kit-choice`)

**Goal.** Each campaign character takes a package or rolls gold; the purse holds what the dice gave. The stocked stash and the 1,000 gp are gone from the campaign.

**Rule.** PHB p.111. R32, R34.

**Code today.** `CampaignState.StartingGold = 1000` (since step 13; `partyGold` in GM before), one purse since step 16 (which also took the 1,000 gp of component gold for each hero, CS:344, away); the seeded stash (`Equipment/Inventory/PartyStash.cs:125-144`). The creation steps end with spells, then review (CCUI:16).

**Change.**

- New creation step "Starting equipment" before the review, in campaign mode only: the class's packages with their lists, or "Roll gold". The roll is made once, when chosen, and kept on the record; going back does not roll again. The outfit is a line of text.
- Ready-made heroes take their class's package (the fighter A). Their package gold is rolled when the campaign begins.
- `BeginSession(Campaign)`: gold 0, stash empty and marked as seeded (fact S3). `SetupCreatedCharacters` adds each member's gold to the purse.
- Shopping before the first fight goes through the existing store; bought goods land in the stash. A caster who rolled gold and has no pouch is named on the screen before the first fight, and so is a cleric without a holy symbol and a druid without holly and mistletoe (free in the store). A change of class clears the package and the rolled gold from the record.
- Swapping parts of a package is left out: selling at half price is not the book's swap. Noted, not built.

**Must not change.** Skirmish and harness: 1,000 gp in the purse and the seeded stash. `Harness_ResetWorld` sets the gold back to the skirmish amount (Harn:359).

**Tests.** `CampaignStartTests`: purse equals the sum of the forced dice; stash empty after every door that calls `EnsurePartyStashInitialized`; no 1,000 anywhere; a skirmish party has today's riches; a party of packages can fight (weapon in hand, armor on).

**Docs.** `PARTY_MANAGEMENT.md` 2.4 and 3, RULES_COVERAGE 4.1.

**Issues.** ITM-489 narrowed to parties above 1st level; ITM-529 stays (step 49).

**Risks.** A new campaign has a few dozen gold pieces, and costly components come out of them. At 1st and 2nd level that costs little: item creation needs XP to spend, and at 0 XP there is none. Silver prices do not exist (ITM-155), so torches and sling bullets stay free.

**Needs.** Step 18, step 19, and steps 13 and 16.

> **Built 2026-12-28,** whole, a light step; the runs are in `docs/TESTING.md` 3.2. No hash moved. What to know:
>
> - *Where:* the record's three ways are `CharacterCreationData.TakePackage`, `TakeRolledGold` and `ForgetKit` (another class; what the dice gave him as the old one stays in `RolledGold`, so that a way through another class rolls nothing again); the screen is `Step.StartingEquipment` of `CharacterCreationUI`, shown when `ChoosesKit` (the campaign) is true; ready-made heroes come from its `ReadyMade(className)`. `GameManager.GiveStartingGold` fills the purse when a character joins. `CampaignState.StartingGold` is read from the mode, like the level: 0 in a campaign.
> - *The gold on the record* (`StartingGold`) is the rolled gold until the party is made, also while a package is chosen, so that asking again rolls nothing. A package's own gold is rolled in `GiveStartingGold` and replaces it. **Step 49:** a recruit who gets a package goes through the same method, and his gold then lands in the purse.
> - *A record of kind Legacy* in a campaign gets the class's kit and no gold. No button makes one, but `CompleteWithParty` takes it: tests and the harness may.
> - *The hub's lines* come from `BuildSpellPreparationStatusLines`; the line about the kit (`SpellComponentKit.Missing`) has no question of the mode in it, so it also comes in a skirmish and later in a campaign, when a caster has lost his pouch or a ranger has just learned to cast. **Step 23** should take these lines over.
> - *Back from the review* did nothing for a class that picks no spells: the spell step went straight on again. `BackToLastPick` leads to the feats now, in the skirmish too.
> - *The load* is shown beside the kit as the game counts it, with what a medium one adds to the worn armor, for the worse of the two counts (PHB p.162): the ready-made sorcerer and bard are slower, the cleric loses nothing by it.
> - *Tests:* the feat list's old rows stay to the frame's end and make each further list slower; `CampaignCreationTests.DropFeatRows` removes them at once. The suite still takes about 50 s, 27 more than before.
> - *Owner's hand check:* a campaign with one hero built step by step who rolls gold, buys his gear and moves it from the stash into his pack.

### 21. Faults of the encounter tables (`frame-tables`)

**Goal.** Fix what would break a held list, and nothing more. Each fix is its own commit.

**Rule.** DMG p.78-80.

| Fault | Does it break holding a day? | Here |
|---|---|---|
| ENC-004: prepared creatures stay in the creature lists | Yes: a hidden foe would show among the forms of Wild Shape and Alter Self (`WildShapeRules.cs:211`, `AlterSelfRules.cs:211`) and in the custom builder | Not a commit here. Step 22 prepares, looks and cleans up at once; step 24 cleans after the fight; the skirmish path gets the same call |
| ENC-005: half-dragon fighter (table 6, 53-54) spawns nothing | Yes: `ApplyRandomEncounter` with an empty list loads three goblinoids (GM:1784-1789) | Step 22 rolls again (R35). **Commit 1:** the fallback becomes an error and an unstarted fight |
| ENC-007: the third "other table" result in a row takes a fixed row (Tables:415-420, :485) | No, but it is wrong for every party | **Commit 2:** roll on, up to 50 times, then a random plain row. The missing 9th table stays open: only parties of 8th level meet it |
| ENC-025, 028: six- and eight-headed hydras spawn one head short | No. The held truth is the stat block (fact S6) | Left to the later rules fixes: tables 5 and 7 |
| ENC-026, 029: fire and cold hydras spawn plain | No, but when built, the kind must be drawn **at the roll**, or it would be a die left for later | Left; one line added to both entries |

**Must not change.** The dice order of a roll without three redirects in a row.

**Tests.** `EncounterRowTests`: with forced rolls a fourth redirect rolls on; no result ever comes from the fallback in 10,000 rolls per table.

**Hashes.** `soak/dmg-random-encounters` only (tables 1 to 3): by my estimate under one seed in fifty reaches a third redirect. `rules/*` that force a row do not cascade. The other two soaks pick rows by number.

**Docs.** `ENCOUNTERS.md` 3.7. **Issues.** ENC-005 and ENC-007 narrowed. **Risks.** Low.

**Needs.** Nothing; take the new soak hash into the baseline.

> **Commit 1 built 2026-12-28** (ENC-005); its runs, the full set that the light steps 17 to 20 left to this step, are in `docs/TESTING.md` 3.2. No hash moved. What to know:
>
> - `ApplyRandomEncounter`, `StartDungeonEncounter`, `StartDungeonEncounterFromStrings` and `StartDungeonEncounterFromResult` answer whether there is anybody to fight. On a no there is an error in the console and nothing on the field changed. **Step 24** asks `StartDungeonEncounterFromResult` before it starts the held fight; a no there is a fault of the roll (step 22), not a won fight.
> - In the skirmish the player is back at the encounter list, which says that the game lacks the encounter's creature. The table screen's row already led back there, but silently; the goblinoids came only through the other ways in.
> - An encounter of which some creatures are unknown starts without them, as before; step 22 refuses such a roll (as many creatures as the entries say).
> - `ApplyEncounterPreset` keeps its three goblinoids for a preset without creatures. No preset is without, and an unknown id gives the first preset (ENC-012).
>
> **Commit 2 built 2026-12-28** (ENC-007); its runs, the full set, are in `docs/TESTING.md` 3.2 and are the hash baseline from here on. What to know:
>
> - `RollWithCascade` is one loop for the rolled and the given first d%. The dice are the same as before up to the third result in a row that points to another table; from there on it rolls.
> - **The campaigns moved too, which this step did not foresee:** they roll on the same tables. Besides seed 29 of the random soak, A1 seed 18 from leg 8 on, A3 seed 12 from leg 11 on and A3 seed 18 from leg 8 on have new values in baseline B. No outcome changed.
> - The guard's draw is one die with as many sides as the table's creature rows cover (80 or 90). Step 22 needs no care for it.
> - Step 25 compares its fair runs with part 1's: seed 29 of the random soak will differ there for the same reason.

### 22. The day's fights, rolled and held (`frame-day-list`)

**Goal.** A fight day is rolled whole and kept as plain data in the campaign state. Whatever is learned about it later is true when the fight begins.

**Rule.** DMG p.77-80: the table of the dungeon level that fits the party. Three fights, four from level 3 on: owner.

**Code today.** `GenerateRandomEncounter` (Tables:340) returns an `EncounterDefinition` with fixed counts and kinds, or null when the tables are not loaded. `PrepareEncounter` (Spawner:73) builds the stat blocks and registers them. `PrepareDungeonEncounter` and `StartDungeonEncounterFromResult` keep one result and unregister the one before (DungGM:105, :136).

**Change.** `Campaign/Day/`:

```csharp
public sealed class FightDay {                    // CampaignState.NextDay
    public int Number, PartyLevelAtRoll;
    public List<HeldEncounter> Fights;            // in the order they come
    public int Fought;                            // index of the next one
    public long NextFightAt;                      // clock round at which the next fight begins: 8:00 on a morning, else the end of the break
}
public sealed class HeldEncounter {
    public string Id;                             // "day-3/fight-2"
    public int TableLevel;
    public EncounterDefinition Definition;        // counts fixed, dice expressions removed
    public int SpawnSeed;
    public PartyIntel Known = new PartyIntel();   // later work writes it (asking around, scouting), the screen reads it
    public EncounterChanges Changes;              // null; later work (sabotage)
}
public sealed class PartyIntel { public List<IntelFact> Facts; }   // empty in this plan
public static class FightDayRoller {
    public static int PartyLevel(IEnumerable<CharacterStats> living);   // from step 47 on: of the line-up
    public static int FightsFor(int partyLevel);  // >= 3 ? 4 : 3
    public static FightDay Roll(int number, int partyLevel);
}
public static class HeldEncounterTruth { public static SpawnResult Look(HeldEncounter e); }  // prepare, copy, clean up
```

- `Roll` loads the tables if needed, rolls, prepares once to check (no warning, as many creatures as the entries say), cleans up at once, and rolls again up to 20 times.
- **It holds the definition, not the stat blocks.** The definition is small, can be saved later, and registers nothing. Preparing it twice gives the same creatures (fact S7).
- `CountExpression` is set to null on the held copy, so nothing can roll the count again.
- **The wand charges** are fixed by `SpawnSeed`: the spawn runs with the random state set from it and then restored. That covers any other spawn die nobody listed.
- What stays open on purpose: awareness, hiding, initiative.
- The number of fights is fixed when the day is rolled (R29). A level gained at noon does not add a fight, and the fights do not change when the day off is stretched. The many-fights test drops its own copy of the rule (step 4) and asks `FightsFor`.
- **The party's level is rounded down (R30, PHB p.304).** `PartyLevel` is the one place that computes it: the sum of the levels divided by their number, as a whole number, at least 1. `GetCurrentPartyAverageLevel` (GM) rounds to the nearest today (`Mathf.RoundToInt`: 2.75 becomes 3, and a half goes to the even number); it calls `PartyLevel` from this step on, so the skirmish's random encounters roll on the same table, and the many-fights test's copy of the rounding (`CampaignRun`) goes too. **This is a commit of its own, of class NARROW,** because it reaches the skirmish: a party of uneven levels rolls on a lower table than before. The parties of the three soaks are all of 3rd level, and the heroes of baseline B gain the same XP and stay level with each other, so no old hash and no leg of B should move; the step checks both and places any move it finds.
- `Known` is the clean place for "what the party knows". The screen will read only this; **`Definition.Name` must never be shown** (fact S6).

**Must not change.** The spawner and the skirmish's DMG screen.

**Tests.** `Tests/Campaign/FightDayTests.cs`: three fights at average 1, 2, 2.5 and 2.75 (levels 3, 3, 3 and 2 are party level 2 and table 2), four at 3 and at 3.75; a day rolled at every level 1 to 8 on 200 seeds has no empty or short fight; `Look` twice gives equal stat blocks and leaves `NPCDatabase.AllNPCs` as it was; the same seed gives the same wand charges; the outer random state is untouched by a spawn; a level-up after the roll changes nothing.

**Docs.** `docs/ARCHITECTURE.md` (folder), `ENCOUNTERS.md` 3.8, RULES_COVERAGE 4.1 (R30, R35).

**Issues.** ENC-035: file the correction that in play the party size passed is always 4 (GM:845). `PartyLevel` does not use `CalculateAPL`. The old rounding of the party's level is filed as an encounter issue and closed in the same commit.

**Risks.** A future change that makes preparing random would silently break the promise. The "twice" test is the guard.

**Needs.** Step 21, and steps 13 (where it lives) and 14 (`NextFightAt`).

> **Part 1 built 2026-12-28** (all but the rounding in the skirmish); its runs, those of a light step, are in `docs/TESTING.md` 3.2. No hash moved. What to know:
>
> - Nothing in play rolls a day yet. **Step 24** calls `FightDayRoller.Roll`, sets `NextFightAt` (the roller leaves it at 0) and raises `Fought`.
> - The spawn runs inside `HeldEncounter.WithSpawnDice(() => ...)`, which sets the random state from `SpawnSeed` and puts the old one back. Preparing stays outside it: it rolls nothing, and `FightDayTests` holds that for all 238 rows.
> - `HeldEncounterTruth.Look` gives a `SpawnResult` without a `Source`, because its name is the row's text, and with ids that start no fight. For the fight itself step 24 prepares the definition again. **`StartDungeonEncounterFromResult` still writes the row's text into the combat log** (fact S6); step 24 must not let it.
> - After 20 rolls without a whole encounter `Roll` throws. Only broken tables can do that: one row of 238 has no creature (level 6, d% 53-54).
> - `IntelFact` and `EncounterChanges` are empty types for later work.
> - The correction to ENC-035 that this step's text asks for was out of date: since step 17 the size passed is the party's own (CORE-046), so a skirmish party of one to three is still counted one level lower. The entry says so now.
>
> **Part 2 built 2026-12-28:** the party's level is rounded down everywhere (R30; the old rounding was filed as ENC-067 and closed with it). Runs in `docs/TESTING.md` 3.2; no hash and no leg of the yardstick moved, and in the 1,006 party records of the campaign runs of steps 21 and 22 no party was ever of uneven levels.
>
> - The text above names only `GetCurrentPartyAverageLevel`, which changes nothing a player sees: `EncounterSelectionUI.Open` replaces its value with that of `ChallengeRatingUtils.CalculateAPL`, which rounded to the nearest on its own and sets the level that the DMG tables' screen opens with. So `CalculateAPL` asks `PartyLevel` too; its shift by the party's size is left as it was (ENC-035). The preset cards' difficulty and the random generator's target follow.
> - `PartyLevel` also takes plain levels (`IEnumerable<int>`), for the callers that have no stats at hand. The caller still names who counts, so step 33 (item 7) has only `GetCurrentPartyLevels` left to change: `GetCurrentPartyAverageLevel` reads that list.

### 23. The screen between fights, as a frame (`frame-camp`)

**Goal.** Build the shell of the screen between fights now: party, clock, time left, and a list of entries. Step 32 then only adds entries.

**Rule.** None.

**Code today.** `PreCombatHubUI` has six fixed buttons (`UI/Encounter/PreCombatHubUI.cs:150-156`). Its sub-windows return by `ReturnToPreCombatHubFromSubWindow` (GM:1614) and each can start the fight (fact S5).

**Change.**

```csharp
// UI/Encounter/CampUI.cs, embeddable panel
public enum CampKind { Morning, Break, DayOff }
public sealed class CampContext { public CampKind Kind; public long EndsAt; public PartyIntel NextFight; public int FightNumber, FightsToday; }
public interface ICampEntry { string Id { get; } string Label(CampContext c); string Refusal(CampContext c); void Open(CampContext c, Action back); }
```

- First entries: inventory, store, prepare spells, and crafting on the day off only (an item takes at least a day, DMG p.283). They call today's `Open...FromPreCombat` methods, (GM:1559, :1578, :1599) whose return goes to a new field `_subWindowHome` instead of always to the hub.
- `StoreUI` and `PreCombatInventoryUI` hide their start button when they get no callback.
- "Go on" is not an entry but the screen's one fixed button; it runs the unprepared-caster question, taken out of `StartEncounterFromPreCombat` (GM:1626) as `ConfirmUnpreparedCasters(Action proceed)`.
- **Time left is a fact, not a counter:** `EndsAt - Clock.Now`. An entry that costs more than that is refused with its reason. In this step nothing costs time.
- "The next fight" shows what `PartyIntel` holds: nothing yet, so the words "Nothing is known", beside "fight 2 of 3".
- `WaitingForCamp` joins the flags at GM:2285, `InputService`'s menu mode and `Harness_DumpState`.
- The crafting entry says why it is closed when nobody can craft.

**Must not change.** The hub in the skirmish.

**Tests.** `Tests/UI/CampFrameTests.cs`: entries by kind; a refused entry shows its reason; each sub-window comes back to the screen that opened it; no window opened from this screen shows a start button. The look is the owner's check.

**Docs.** `UI.md`, `PARTY_MANAGEMENT.md` extension points.

**Issues.** Narrows UI-008. UI-051 (no small hero can put on armor in that inventory window) should be fixed here or before: a campaign gnome who rolled gold could never wear what he buys.

**Risks.** Layout only by eye.

**Needs.** Step 17, and step 14 for the clock line.

> **Built 2026-12-28.** No hash moved; its runs, those of a light step, are in `docs/TESTING.md` 3.2. What to know:
>
> - *Where:* `UI/Encounter/CampUI.cs` (`CampKind`, `CampContext`, `ICampEntry`, `CampUI`) and `_Core/GameManager.Camp.cs` (`OpenCamp`, `CampEntries`, `WaitingForCamp`, `_subWindowHome`). Nothing in play calls `OpenCamp` yet; **step 24** does, from its `UiDayDecider`.
> - `CampContext` takes the clock in its constructor and has the time left (`TimeLeft`), the reason of an entry that would take longer (`RefusalForTime`) and the texts. `goOn` is called once, after the screen is shut.
> - **For step 24:** the fixed button reads "Go on" for every kind and its question's second button "Go On Anyway"; step 24 gives the first its words and adds "Wait". The question about unprepared casters is asked on the day off too, where step 24 may leave it out. "End campaign" (W15) is offered on this screen as at the encounter list, `GameManager.CanGiveUpCampaign`, but not while one of its windows is open. `OpenCamp` lifts its button above the screen each time, so step 24 may open the next screen from `goOn` in the same frame.
> - The four windows stay the hub's. A window gets its start callback from `StartFrom`, which gives none when `_subWindowHome` is set; without one the store and the inventory hide their start button, and the inventory's "Back to Hub" reads "Back". The crafting workshop's button reads "Back" from both.
> - **A second soft lock was found and fixed (UI-078, filed and closed):** the X in the corner of the inventory window called nobody back, from the hub too. It now leads back to the screen that opened the window. That is the one thing that changed in the skirmish, beside UI-051 and the words on the workshop's button.
> - UI-051 is fixed by deleting the size test: items have no size of their own (ITM-071). Weapons of any size can be put on there too, as everywhere else in the game.
> - What `StoreUI` does when another window than the hub opens it (section 12) is answered: it needs nothing of the hub.

### 24. The chain (`frame-chain`)

**Goal.** The campaign plays as the owner described: morning, fight, loot, up to two hours, fight, until the day's last, then the day off. Fights are hidden until they begin.

**Rule.** R3, R24, R29. DMG p.49 for the pace.

**Code today.** `ContinueToRestAndNextCombat` (Loot:308) rests and calls `ReturnToEncounterSelection` (GM:1333), which resets and opens the list. Enemies are placed when the encounter is chosen (GM:1828), before the hub (GM:1482), and `StartDungeonEncounterFromResult` writes the row's text into the log (DungGM:124).

**Change.**

1. **One plain class decides what comes next:** `Campaign/Day/CampaignLoop.cs`.

```csharp
public enum LoopStage { Morning, Fight, Break, DayOff, Over }
public static LoopStage Next(LoopStage done, FightDay day);   // Fight -> Break while fights are left, else DayOff
public interface IDayDecider {                                 // the pattern of IPostFightDecider (step 5)
    void Morning(GameManager gm, CampContext c, Action goOn);
    void Break(GameManager gm, CampContext c, Action goOn);
    void DayOff(GameManager gm, CampContext c, Action goOn);
}
```

2. The partial `GameManager.CampaignLoop.cs` carries it out. In force is `ScenarioHooks.DayDecider ?? UiDayDecider`; the hook joins `ClearAll` and `DescribeSet`.
3. **Where it is joined.** GM:774 and :782 (after creation) and :1348 (after a fight, once the reset has run) ask the mode: Skirmish calls `PromptEncounterSelection` as today, Campaign calls the loop. The other three calls stay.
4. **Campaign begins:** `NextDay = Roll(1, level)`, then the morning screen at 7:00. The first fight begins at 8:00; "Go on" passes the rest of the hour. Shopping and equipping cost no time.
5. **A fight begins** (`StartHeldFight`), all in one frame: prepare the held definition; spawn under its seed through `StartDungeonEncounterFromResult`; the place where later work applies `Changes`; `ForceStartEncounterFromPreCombat`. The log says only that the next fight begins. Nothing of the foes exists on the map or in the creature lists before that.
6. **After the fight:** the after-fight stages of step 5, the reset, then `CleanupSpawnEntries` for this fight. `Fought` goes up by one.
7. **Break (R24, W10):** `NextFightAt = Now + 1,200` rounds is the latest start, not the start. The screen's fixed button reads **"To the fight"** in a break and starts the next fight now, wherever the clock stands. A second button, **"Wait"**, lets time pass: 10 minutes, an hour, or all but the last minute (M13). When no time is left, "Wait" is off and only "To the fight" is offered. Waiting has no use until time does something to the party (step 29) and the party can act in the break (step 30). From step 32 on "Wait" first lists the party's running effects that would end in the time to pass (moved there from step 29: until step 33 the free rest leaves almost nothing to list). From step 31 on the two hours begin when the minute after the fight is over (R15); until then, when the fight ends.
8. **Day off, a stand-in until step 42:** `NextDay` is rolled when it opens. One button, "Rest until the next fight day", advances the clock to 7:00 of the day after the free day, over two nights and two dawns (R10). The next morning screen opens there.
9. **Defeat** ends the campaign: `Over`, the defeat screen, the start menu.
10. The free full rest still runs inside the after-fight stages: after every fight until step 33, then for the day off only, until step 57.

**The harness.** The runner boots in the skirmish and still finds the encounter list there (Run:1150). `WaitForGameAfterFight()` of step 4 gets its answer for jobs in campaign mode in this commit.

**Must not change.** The victory and defeat handlers (8.0, trap 1). Everything in the skirmish. The six callers' order of log lines there.

**Tests.** `CampaignLoopTests` (static): the stages of a three- and a four-fight day; the day is rolled once, at the day off, before any screen shows. `campaign/chain-smoke` (Play, campaign mode, policy decider): two days; between fights no enemy slot is active, `AllNPCs` holds no `spawn_` id and the log no creature name; two cases of the policy decider, one that sets out at once (the next fight starts in the round after the break opens) and one that waits first (1,200 rounds less the last minute), and never more than 1,200 rounds between the end of one fight and the start of the next; what spawned equals `Look` taken at the roll. Full set equal. By hand, the owner's: one day with the mouse.

**Docs.** `ENCOUNTERS.md` 1 and 5, `PARTY_MANAGEMENT.md` 1, CLAUDE.md (current state, trap: campaign and skirmish), `README.md`.

**Issues.** ENC-004 closed once the skirmish path cleans up too. ENC-015 narrowed: the file has a caller; delete its unused rest (`OpenDungeonEncounterGenerator` and what hangs on it). CORE-004 closed for the campaign.

**Risks.** A stage whose window closes without calling back stops the game. Every `goOn` is called once; a second call is an error in the log, and the smoke test runs into a missing one.

**Needs.** Step 20, step 22, step 23, and steps 5, 8, 13 and 14.

> **Built 2026-12-28.** No hash moved; its runs, those of a light step, are in `docs/TESTING.md` 3.2. What to know:
>
> - *Where:* `_Core/GameManager.CampaignLoop.cs`: `BeginPlay` and `GoOnAfterFight` are the two places where campaign and skirmish part, `EnterStage` runs a stage, `CampaignState.Stage` keeps it, `StartHeldFight` begins a fight. `Fought` goes up in `GoOnAfterFight`, so after the loot, the XP and the rest.
> - **Point 6 is done earlier than it says:** the `spawn_` entries go as soon as the creatures stand on the field (`StartDungeonEncounterFromResult`, and `EncounterSelectionUI.StartFromTables` in the skirmish), not after the fight. Nothing looks a creature's stat block up by its id once it is placed; that was one of section 12's open points. So the druid is not offered the animals he is fighting either, and nothing has to be remembered for a cleanup.
> - **Point 5's log line** cannot come before the fight, because `StartCombat` empties the log. `AnnounceHeldFight` writes "Fight 2 of 3 of the day begins." as its first line.
> - ENC-015 is closed, not narrowed: `StartDungeonEncounter`, `StartDungeonEncounterFromStrings` and `PrepareDungeonEncounter` hung on the deleted screen as well, and `StartDungeonEncounterFromResult`, all that is left of the file, has its caller.
> - **For steps 25 and later:** a campaign job plays the campaign with `CampaignSpec.Mode`, answered by `DayPolicy` (`docs/TESTING.md` 3.4, "Campaign mode"). The hard failures that step 25 names are in it already, but the days are rolled from the dice as they stand after the fight before, not yet from a seed of their own. A second hook was needed beside `DayDecider`: `ScenarioHooks.HeldFightPlaced`, for the harness has to register the foes between the placing and the start.
> - **For step 29:** the morning passes as `TimeReason.Preparation`, a wait as `Break`, the day off in one stretch as `DayOff`, its two nights included. **For step 31:** the break's two hours are set in `EnterStage(Break)`, from the clock as it stands then. **For step 32:** the second button is `CampUI`'s own, and "Wait" goes through `GameManager.WaitInBreak`.
> - The day off does not ask about unprepared casters: the morning after it does.
> - An enemy without an icon of its own (every held one: a `spawn_` id has none) no longer keeps that of the creature which had its panel before (`SetupNPCIcons`).
> - **For step 25, a question of the harness:** a job that brings its own enemies keeps their `spawn_` entries until it ends (`GeneratedActors.Cleanup`), while play drops them before the fight, so a druid or an Alter Self caster may choose among other forms in a soak than in the game. Cleaning up right after `Harness_SpawnEnemies` would close the gap. It may move hashes of the soaks, which a light step does not run: decide it where the full set runs, and place what moves.

### 25. The test plays the owner's day (`frame-day-test`)

**Goal.** The many-fights test runs the real loop: a 1st-level party, days of three fights with breaks of up to two hours, days off. A second job starts at 3rd level and has four.

**Rule.** DMG p.41, 49 for the numbers.

**Change.**

| Job | Party | Days | Seeds |
|---|---|---|---|
| `campaign/owner-day` | Ready-made fighter, rogue, cleric, wizard of 1st level | up to 5 (15 fights) | 1-20 |
| `campaign/owner-day-3` | The same at 3rd level | 2 (8 fights) | 1-10 |
| `campaign/dmg-dungeon` | as in step 9 | as in step 9 | as in step 9 |

- **Which job measures what from here on.** `campaign/dmg-dungeon` stays in the skirmish and in Fresh mode, with a roll for each leg: it is the yardstick that shows that nothing old moved. The two new jobs play the real loop in campaign mode; `Carry = Day` (step 29) and `Carry = CarryOn` (step 36) are run on them. From step 33 on Day mode is what the game itself does, from step 57 on CarryOn is.
- The runner starts these in campaign mode and answers with a `DayPolicy : IDayDecider`: it buys nothing and sets out at once. From step 30 on its breaks run the `Break` actions and it sets out as soon as they are done; from step 42 its day off runs a day plan. The harness option `break=full` makes it wait to the last minute of every break before it sets out (W10): the two ends of what the player may choose.
- Seeds: the day is rolled from `unchecked(campaignSeed * 1000003 + 500 + day)`, apart from the legs' seeds, so what a fight does with its dice never changes tomorrow's list.
- A leg takes its enemies from the held list. Creatures stand where the game puts them (`GamePlaced`), not by the soak's own placement.
- New columns at the end of `campaign-legs.tsv`: fight day, fight of the day, fights planned, party level at the roll, clock at the start, days off so far.
- **Hard failures:** spawned foes differ from the held list; an enemy slot active in a break; a break longer than 1,200 rounds (from step 31 on counted from the end of the minute), or a negative one; three fights where four belong, or the reverse.
- Findings only: fights won per day, heroes down per fight, defeats per table row at 1st level.

**Must not change.** `campaign/dmg-dungeon` and baseline B.

**Tests.** The jobs themselves, twice on seeds 1-3: equal.

**A short check closes the block:** the full set, baseline B, and `campaign/owner-day`; its numbers are recorded beside baseline B. `campaign/owner-day` runs once more with `break=full`. Here every fight of the two runs must be equal, since nothing lasts from one fight to the next yet; only the clock differs. From step 29 on the same pair is run wherever `campaign/owner-day` is, and the two sets of numbers side by side show the owner what setting out early is worth at 1st and at 3rd level (steps 31 and 33, section 10).

**Docs.** `docs/TESTING.md` 3.2, 3.4, 3.5.

**Issues.** Whatever the runs find.

**Risks.** A 1st-level party dies easily (four wizard hit points), a defeat ends the campaign, and few seeds will reach 3rd level: about 27 fights by DMG p.41. That is why the second job exists.

**Needs.** Step 24, and steps 4, 7, 9 and 14.

> **Built 2026-12-28.** No old hash moved, and baseline B stands as step 21 left it; the runs and the numbers are in `docs/TESTING.md` 3.2, how to run the two jobs in 3.5. What to know:
>
> - *Where:* `CampaignScenarios.OwnerDay`; `CampaignRun.DaySeed` and `DayPolicy.WithDayDice` (the dice of a day: around the way on from a day's last fight, and around the campaign's beginning); `RunOptions.FullBreaks`; `DayPolicy.ProblemsAtTheStart`. The game's own code is untouched. Most of the hard failures were in step 24 already; new are a day of three fights where four belong, a day rolled for another level than the party has, and one that is not what its seed gives.
> - *The heroes of 1st level begin with the PHB packages and their gold,* as Play Now! gives them, in every campaign job from 1st level that plays the campaign mode; from 3rd level they have the classes' own kits and an empty purse, for no campaign begins there. So `campaign/owner-day` and A1 differ in the kit and in where everybody stands.
> - *The old columns "day" and "fightOfDay" stay the harness's labels;* the new ones at the end are the game's (`gameDay`, `gameFight`, `fightsPlanned`, `levelAtRoll`, `clockStart`, `daysOff`).
> - **Findings.** 16 of the 20 campaigns from 1st level are lost, 3 end at the round cap and one plays all 15 fights; one party reaches 2nd level. From 3rd level 7 of 10 play their two days. 13 of these 19 lost campaigns end at a swarm that weapons cannot hurt, the party losing each such fight (AI-059, now Med). This is with a full rest after every fight: before the runs of steps 29 and 31 are read as what a day's wear costs, take these swarms out of the count, or mend AI-059 first.
> - *The question of step 24 about the `spawn_` entries* of a job that brings its own enemies is decided: they stay, because the old hashes had to stay equal here. The difference is at most a second copy of a plain creature among the forms of Wild Shape and Alter Self; filed as TST-064.
> - **For step 29:** there is no run option for `Carry` yet, and `campaign/owner-day` is Fresh; it needs one to be run in both modes. From then on the two ends of `break=` no longer give equal fights. Dice rolled in a break come from the leg that was just played, never from a day's seed (`HarnessPostFightDecider.OnFinished`), so two breaks of a day do not repeat each other; a day off and the morning after it run on the rest of the next day's dice.
> - **For step 30:** with `break=full` the policy waits inside its answer to the break (`DayPolicy.Break`), before the runner calls `CampaignSpec.Break`. Actions that are to come first have to move in front of the wait. Their dice are the leg's, as step 29's note says; keep it so. **For step 31:** the same holds for the hourly rolls inside `WaitInBreak`.

**Block 3: the fight day (steps 26 to 33)**

### 26. Battlefield cleanup and full restore apart (`day-split`)

> **Built 2026-12-30,** whole, as a light step. The runs are in `docs/TESTING.md` 3.2: no hash and no campaign fight moved. SPL-581 is closed. Where it differs from the text below, and what the later steps need:
>
> - *The whole rest does not call the three groups in a row.* It calls `EndBattlefield` and then `MakePartyFresh(readyEach: true)`, which makes each member ready right after his own restore, as the rest always did. With the groups in a row every member is restored before the first one moves, and `rules/gl-rest-restores`, which rests inside a running fight, shows that order in its trace: its hash moves (run 20261230-184001). `MakePartyFresh()` without the argument, followed by `ReadyForNextFight()`, is for the later steps; `AftermathSplitTests` runs both ways and expects the same squares, sizes and turns.
> - *`ReadyForNextFight` frees the party's squares a second time.* When `MakePartyFresh` ends an enlargement, the smaller body takes its old square again, and a start square among those would be refused to its owner. The suite has the case.
> - *`OnCombatEnded` no longer calls `CurseTracker.ClearAll` either.* This way out of a fight (the turn order runs dry) forgot the record as well, and the rest after it would have found nothing to lift. The one `ClearAll` left is that of the new party after a defeat; `ResetCharacterSlotForSpawn` drops the record of a slot that is used again. On this way out the record of the ability curse stays with its penalty; the other two curses are conditions, which the next line there (`ConditionService.CleanupOnCombatEnd`) still ends for everybody, while their records now stay until the rest drops them.
> - *One way to lift a curse:* `CurseTracker.LiftAll`, for the rest (`LiftCurses`) and for Remove Curse. **Until step 28** both share a fault of CRE-291: the penalty is ability damage, so if something else healed it first, up to 6 points of other damage to that ability are healed instead. Mended there: the penalty is the record's own effect and goes with it.
> - *Whose curses stay:* those of a member who is not on the field, and an enemy's until its slot is used again. Before, the rest dropped everybody's record.
> - *For steps 33 and 57:* mirror images and melee reactions (`ClearFightRecords`) belong to `MakePartyFresh`, so they stay when the party does not rest, as before.
> - *For steps 28 and 33:* `CleanupOnCombatEnd` in `OnCombatEnded` must spare the two curse conditions once a fight can end without the full rest. Until then a hero who leaves such a fight unrested would count as cursed with no effect left, and Remove Curse would report a curse that did nothing.
> - *Owed to step 27 part 2,* beside the full set: `campaign/owner-day` and `campaign/owner-day-3` at seeds 1-3 (Fresh), against step 25's batches. No scenario run of this step played the campaign mode.

**Goal.** Group the named parts of step 8 into the battlefield cleanup, which stays for ever, and the full restore, which later steps replace piece by piece. Behaviour does not change, apart from one fault that is fixed on the way.

**Rule.** PHB p.203 for the fault: a curse is lifted, not forgotten.

**Code today.** The parts of `GameManager.Rest.cs` after step 8.

**Change.** `RestorePartyAfterCombat()` calls three groups, in this order:

| Group | Parts | Lines before step 8 |
|---|---|---|
| `EndBattlefield()` | Field effects, summons, the party's old squares released, a started action dropped, poisons cleared | 873-895, 905-921, 933, 1020 |
| `MakePartyFresh()` | Everything that restores | the rest |
| `ReadyForNextFight()` | The four start squares, then `StartNewTurn` | 1056-1063 |

- **`StartNewTurn` and the squares come last, after the restore, as today.** `StartNewTurn` (CC:14853) syncs the hit point state, refreshes the action limits and handles a started action. Called before the conditions and hit points are restored, it would answer for a wounded, conditioned creature (decision c2).
- `Harness_RestorePartyAfterCombat` keeps its name and calls all three. **It must keep the full restore for ever:** it is what makes the next job of a session start fresh.
- `CurseTracker.ClearAll` leaves the rest. `MakePartyFresh` lifts the party's curses properly instead: heal the penalty, then drop the record. Mind that the penalty is stored as ability damage until step 28.
- What becomes of `MakePartyFresh`: from step 33 on it stands in for the day off, from step 57 on only the skirmish and the harness call it.

**Must not change.** Summons released before their destroy; the started action cleared before slots return.

**Tests.** Static `AftermathSplitTests`: after `EndBattlefield` alone, a wounded, hasted, half-spent caster keeps all three; after `ReadyForNextFight` it stands on its start square with a fresh turn; after `MakePartyFresh` a cursed one has its score back and no record. `rules/combat-end-domination-cleared-by-rest` stays green. Full set hash-equal; campaign legs in Fresh mode equal but for cursed heroes.

**Docs.** `PARTY_MANAGEMENT.md` 2.7, `docs/ARCHITECTURE.md`.

**Issues.** Closes the curse record fault filed at step 8 (SPL-581).

**Risks.** Low. Step 8 already owns the pins.

### 27. A spell's end ends all of it (`day-effect-ends`)

> **Part 1 (points 1 and 4) built 2026-12-30,** as a light step. The runs are in `docs/TESTING.md` 3.2: one hash moved, `rules/gl-rest-restores`, whose Haste row now says the rule; no fight of the campaign yardstick moved. SPL-439 (a dispelled Magic Circle kept its ward) is closed on the way; SPL-058 is narrowed to points 2 and 3. Where it differs from the text below, and what the later steps need:
>
> - *The table has 44 rows,* not only the spells named below: also the rows `RemoveEffect` had already, Magic Vestment (its bonus never ended), Spiritual Weapon, Spectral Hand (the hand and its hit points now go at its end by time and in the rest too, PHB p.282; SPL-468 narrowed), Alter Self and the emanations.
> - *A dispelled Death Ward, Divine Power, Freedom of Movement, Spell Immunity, Repel Vermin, Neutralize Poison or Prayer loses its flag already in part 1:* that is point 1. Their counters still run for themselves, and in a fight they fall first, at the round boundary, so the end by time is as before. An effect with no anchor in the turn order ends at the same boundary, just before its counter: there the counter's own line in the log is no longer written. **For part 2.**
> - *Handlers add the tracked effect first and set their fields after it.* A new copy that replaces a running one ends the old one's fields inside `AddEffect`. Nine handlers were turned round. For Divine Power this is most of point 3: a new copy that replaces the running one no longer adds up. **Left for part 2:** the case in which `AddEffect` keeps the running copy and returns null.
> - *A potion, a staff, and a scroll or wand used outside the cast core add the tracked effect without the handler (ITM-080).* They pass `sideStateGoesOn` to `AddEffect`, so a hasted drinker of a potion of Haste keeps his +1s and his extra attack (found in the review). An unhasted drinker still gets the speed alone.
> - *False Life's row asks whose record it is:* Vampiric Touch keeps its points in the same place, for an hour of their own (PHB p.298).
> - *Without a row, on purpose:* Mirror Image (its figures end with a log line of their own), Imbue with Spell Ability (its link lasts until its spells are cast, PHB p.243, so the rest leaves it and its locked slots), Bestow Curse, Ghoul Touch and the other records that stand for a condition (CMB-034). `SpellEffectEndingsTests` has the list with the reasons.
> - *Mage Armor's fields* followed the best copy already; only their end moved to the table.
> - *Vampiric Touch's record* ends in the rest (`EndSpellRecords`); its counter is step 29's (SPL-484).
> - *The scan* covers all of `Assets/Scripts/Spell`, and the controller's `Active...Effect` records: a new field without a row or a reason fails the suite. Step 28 will meet it when Bestow Curse gets a penalty of its own.
> - *Emanations* (the open point 3 of 11.4): all three kinds have a tracked effect on their centre creature and end with it. None needs a counter of its own in step 29 but for the round boundary tick they have.

> **Part 2 (points 2 and 3) built 2026-12-30,** with the full set that step 26 and part 1 had left to it. The runs are in `docs/TESTING.md` 3.2: **no old hash moved by this part.** The plan expected a few seeds of the caster soak; no fight of the three soaks or of the campaign runs has one of the seven spells in its trace. SPL-058 is closed. What the later steps need:
>
> - *The tracked effect owns the duration;* the counter shows its rounds (`EffectService.FlagCopy`, `TrackedRoundsLeft`, `TickClericFlag`). So step 29 has only the flags without a tracked effect to count. The handlers add the effect wherever the creature has a `StatusEffectManager`; Prayer's adds the component too.
> - *One log line fewer in a fight:* the counter's own line ("fades") came at the round boundary, beside the effect's line at the caster's count. The effect's line stays, where it was; the counter's is written only for a flag that has no tracked effect. Death Knell, Silence and Align Weapon were like that already.
> - *A flag without a count does not run out:* a worn ring of freedom of movement sets the flag and no rounds.
> - *Divine Power over a running copy that lasts as long or longer* adds nothing, no fresh temporary hit points either, and the log says so (a delegated reading, `docs/systems/RULES_COVERAGE.md` 4.1). A second casting of the other six over such a copy shows the running copy's rounds in the counter; their own log line still names the second casting's (SPL-582).
> - *SPL-371* (who owns which temporary hit points) is left, and marked in its entry as the next of the rules fixes.

**Goal.** Whatever ends a tracked spell effect (time, a dispel, death, a rest) also ends its side fields. After this no bonus can stay behind with nothing left to end it.

**Rule.** PHB p.176 and p.223.

**Code today.** `StatusEffectManager.RemoveEffect` (`Spell/Components/StatusEffectManager.cs:351`) already ends some side states (Sanctuary, Stoneskin, Entropic Shield, Magic Stone, Shield Other, Death Knell, Silence, Align Weapon). Others end only in the expiry branch of `TickCharacterSpellDurations` (`Spell/Resolution/GameManager.SpellCasting.cs:6567`; the Haste branch at 6636): Haste, Slow, Fire Shield, Expeditious Retreat, See Invisibility, Glitterdust, Dimensional Anchor, detection. `Services/DispelMagicService.cs:568-584` repeats the Haste and Slow part. Divine Power (`GameManager_Spells_D.cs:79`) adds a tracked effect **and** its own counter.

**Leftovers of today, and the step that ends each.**

| Leftover | Cause in code | Step |
|---|---|---|
| Haste, Slow, Fire Shield | Stat fields cleared only in the expiry branch | 27 |
| Death Ward, Divine Power, Freedom of Movement, Spell Immunity, Repel Vermin, Neutralize Poison, Prayer | Counters of their own on `CharacterStats`, counted down once a combat round (`EffectService.TickClericSpell3Durations`, `TickClericSpell4Durations`) | 27, 29 |
| Emanations | `EffectService.ClearAll` runs only in `OnCombatEnded` | 27 (end with the effect), 29 (clock) |
| False Life, Vampiric Touch's record (SPL-484) | `RemoveFalseLifeEffect` (CC:4004) is not in the rest; Vampiric Touch's record has no counter | 27, 29 |
| Bestow Curse record | GM:900 | 26, 28 |
| Ability score still at 0 but no longer helpless (CHR-236) | The rest removes the condition and leaves the two flags that `CheckAbilityScoreZeroEffects` reads (CC:6393) | 28 |
| Ground items | `GroundItems` is cleared only by the harness | 28 |

**Change.**

1. New `Spell/Components/SpellEffectEndings.cs`: one table, spell id to `Action<CharacterController>`. `RemoveEffect` calls it. The expiry branch keeps only its log lines; the copy in `DispelMagicService` goes.
2. The seven cleric counters of the table: their tracked effect owns the duration and the counter mirrors it, as `EffectService.TickUntrackedFlag` (`:340`) already does for Death Knell, Silence and Align Weapon. A flag with no tracked effect still counts down alone.
3. Divine Power cast again while it runs refreshes and never adds (SPL-058 part 3).
4. The Mage Armor fields and False Life end from the same table. An emanation ends when its caster's tracked effect does, where it has one. Not confirmed: which emanations add a tracked effect.

**Must not change.** Log lines, their order, and the initiative count at which an effect ends.

**Tests.** New `SpellEffectEndingsTests`: for every spell in the table, apply, call `RemoveEffect`, compare the subject's stats with a snapshot from before; plus a scan that every flag field on `CharacterStats` set by a spell handler has a row. Scenario: a hasted fighter is dispelled and loses the +1, for a PC and an NPC.

**Hashes.** Point 2 can move a job in which Divine Power, Death Ward or a similar spell ends **inside** the fight: today the flag falls at the round boundary, then at the caster's count. Expect a few caster-soak seeds. Commit points 1 and 4 first (hash-equal), points 2 and 3 as a second commit. A dispel of a spell that today leaves its bonus behind belongs to point 1: if it moves a job, name it.

**Docs.** `docs/architecture/spells.md`, the recipe "Add a spell".

**Issues.** Closes SPL-058 (parts 1 to 3; part 4 through the table). Leaves SPL-371 (who owns which temporary hit points): it matters more once temporary hit points last, so put it next in the list of rules fixes.

**Risks.** Double subtraction where a tracked effect also carries the bonus as an applied stat, as Death Knell does.

### 28. What ends with the fight, what lasts (`day-conditions`)

> **Part 1 (all but the Bestow Curse bullet) built 2026-12-30,** as a light step. The runs are in `docs/TESTING.md` 3.2: in the short check eight hashes moved, seven jobs that petrify and the rewritten domination scenario; no fight of the campaign yardstick moved. CMB-343, CHR-236 and ITM-561 are closed. Where it differs from the text below, and what the later steps need:
>
> - *The table* has two lines more for what goes with the fight, Disarmed (a marker of two rounds) and Suggested: the spell's one course in the game, to leave the fight, is completed then (PHB p.285), and the bronze dragon's gas has no dragon left to drive anybody from (both delegated readings). Mass Suggestion, a charm in the game (SPL-139), ends like the suggestion it is. A web and an Entangle go like the tentacles, rounds left or not, because the area stays behind. Bleeding and fatigue without an end stay until cured.
> - *`LastingEffects.FateOf(creature, condition)`* is the question; the table's kinds say what becomes of a condition without an end. Helpless is judged by its reasons, not by its source's name, which the last one to make the creature helpless overwrites (CMB-327).
> - *A scan of the source files* fails when code gives a condition with -1 rounds that the table calls timed: the net for the risk below.
> - *Aid another* is cleared in the reset between two encounters, not by `EndFightStates`, so the defeat's way out has it too.
> - *Control links:* the slot's reuse did end them already (`ResetForNewCreature`), but by ending the spell. Now the link loses its master and runs on; `ActiveController` answers nobody. A charm does the same by `ActiveCondition.SourceGone`. While a fight still runs, a dead master holds his subject as before (AI-123). **For step 29:** it is a counter like the others.
> - *Names.* Conditions find their source by its name too (CORE-017), so a new "Goblin Adept" would have been the old one. `ConditionService.CutSources` marks the name of a source that is gone with " (gone)". A fear so loses the creature it flees from and ends at the hero's next turn, whatever rounds it had (CMB-178): **for step 29,** where such a fear comes with him into a fight. Not covered: a spell effect's caster name, by which `DispelMagicService` lets a caster's own spells be dispelled without a check.
> - *The party's own gear* is told by a note of what each fighter has with him when the fight starts (`NoteGearAtStart`), so a weapon that a foe took into his own hand comes back too. It goes into the pack, not back into the hand.
> - *What nobody took* is cleared in `EndBattlefield`, with a rest or without one, and by New Party.
> - *Crossbows* are loaded for a hero who is down too; a comrade does it.
> - *CHR-236:* the rest puts the helplessness of a score of 0 back, but not the death by Constitution 0: the free rest raises the dead until steps 33 and 57. Until step 35 heals ability damage, a hero with a score of 0 stays helpless in play until a spell restores him.
> - *`OnCombatEnded`* (the turn order runs dry) spares the party's conditions now, as step 26 asked; the table decides there too.
> - *Concentration (R14)* ends without the question whether the player keeps it up. **For steps 30 and 31.**
> - *Areas still lie on the field* until the rest stage, so the aftermath ends their hold itself. **For step 31,** which clears them first.
> - *CHR-195* is narrowed: a rage no longer runs through the level-ups.
> - *Filed:* SPL-583, the extended summons (R12).
>
> **Part 2 (the Bestow Curse bullet) built 2026-12-31,** with the full set for both parts. CRE-291 is closed. What to know:
>
> - *The penalty belongs to the record.* `CurseTracker` sets `CharacterStats.GetCursePenalty` anew whenever a creature's records change, so neither outlives the other, and a slot that is used again loses both. For step 57: a new campaign has no penalty to clear beside the records, which go with the slot (`ResetPCSlotForNewCharacter`). New Party (`StartNewPartyAfterDefeat`) ends both for everyone on the field before a new character is made; `CurseTracker.ClearAll` alone drops only the records. A curse on Constitution costs no hit points yet, like damage and drain (CHR-012).
> - *No order between curse and damage is printed.* The reading: damage and drain count against the creature's own score, the curse lowers what is left to 1 at the least (RULES_COVERAGE 4.1). The minimum is that of the whole score with an item's bonus.
> - *Who lifts it:* Remove Curse, Wish (it healed the penalty as ability damage before) and the free rest. Restoration, Greater Restoration and Heal no longer do. Break Enchantment should and does not yet (SPL-381).
> - *Curses on the same score* count once. Two different ones both count, against PHB p.172: SPL-584, filed.
> - *Hashes:* the plan expected caster soak seeds and rules jobs to move. None did: nobody casts Bestow Curse in any fight of the soaks, the campaigns or the older rules jobs. So the new `rules/cast-pair-bestow-curse` is the only fight that shows it.
> - *What moved is part 1's.* Beside the petrified ones, `campaign/owner-day` at seed 1: a wizard whose Strength the poison of small spiders took whole lies helpless after the free rest too, to the end of the campaign four fights later (CHR-236). Until step 35 heals ability damage, such a hero is lost to a campaign unless a spell restores him.
> - *For the campaign test:* its record of a hero names ability damage and drain (`abilityHarm`) but no curse penalty, because no hero had one. A step that lets a curse last from fight to fight in play adds it.

**Goal.** Every condition gets one of three fates after a fight: gone with the fight, running by its own time, or there until cured. A curse is a penalty that only the right spell lifts. Links to defeated enemies are cut, so an enemy slot reused later cannot inherit them.

**Rule.** Durations are real time (PHB p.176); nothing ends with the encounter unless its text says so (rage's fatigue, PHB p.25). Petrified until reversed (PHB p.311). A curse until removed (PHB p.203, DMG p.290).

**Code today.**

- The rest wipes every condition (GM:957-958).
- Three durations are written wrongly for a world with time: `ApplyPetrification` gives **999 rounds** (CC:5503), which a clock would end after 100 minutes; the Sunburst blindness 9,999 (`GameManager_Spells_Phase2.cs:207`); and `GameManager_DomainAreaSpells.cs:99` uses 999 on purpose for the rest of the combat.
- **Bestow Curse stores its -6 as ordinary ability damage** (`Spell/Resolution/GameManager_Spells_B.cs:145-175`, `ApplyAbilityDamage`). The night's rest of step 35 would heal the curse point by point (CRE-291).

**Change.** `LastingEffects.KindOf`, one entry for each `CombatConditionType`, with a test that fails on an unsorted new one (the pattern of `ConditionVisibility`):

| Fate | Conditions |
|---|---|
| Ends with the fight | FlatFooted, Flanked, Feinted, ChargePenalty, Running, LostShieldAC, Grappled, Grappling, Pinned, KnockedDown, Checked, BlownAway, Prone (they stand up), Blinded from shut eyes (`GazeRules.cs:878`), and what an area or a creature that is gone kept up: Entangled by Black Tentacles, Nauseated by Stinking Cloud, Helpless by an engulf |
| Until cured | Petrified, EnergyDrained, both BestowCurse conditions, Blinded and Deafened with no end, Helpless and Unconscious from an ability score of 0 |
| Follows the hit points | Disabled, Staggered, Dying, Stable, Unconscious from the hit point state |
| By its own time | Everything with a positive count. Whatever time passed before the next fight ends what was shorter, by the clock; no row of its own is needed for the break. **No rule of this step or of step 29 may assume that two hours lie between two fights** (W10): when the party sets out early, a spell, a harmful condition or a poison's second save with rounds left reaches the next fight |

- `FightAftermath.EndFightStates(creature)` applies the first row, ends rage and its fatigue, clears declared smites, feints, aid another bonuses, concentration (R14) and bard songs, and **releases every grapple link** (`ReleaseGrappleState`): neither reset does that today (step 8's table).
- It runs for the party in the aftermath stage, behind the gate, so no single-fight job sees it. While the old rest still runs in play, its effect is mostly hidden; the campaign test in CarryOn mode shows it.
- `ApplyPetrification` writes -1. Sunburst's 9,999 becomes -1.
- **Bestow Curse becomes a penalty of its own** (a field per ability that `GetEffectiveAbilityScore` subtracts, never below 1), not ability damage. `CharacterStats.LastingAbilityScore` subtracts it too, never below 1: the spell is permanent, so it counts for the skill points of a level-up (PHB p.58; step 10). Only the spells that lift a curse remove it. Second commit, because it can move fights. The rest of CRE-291 that concerns fights (a score of 0 through the curse) goes with it.
- **Cut the links.** For each party member: a control link or charm whose master is dead or leaves play, every `DurationAnchor` and condition source that points at an NPC slot (`TurnDurations.Reanchor(party, npc, null)`), and spell effects whose `SourceAreaEffect` is gone. `ForgetCreature`, which runs when a slot is reused, drops feint, memory and readied links but **not** control links, sources or anchors. Without this a goblin in the old vampire's slot could command the hero, and `CombatEndRules.IsControlledByTeam` would count him out of his own party (R13).
- **Loot and ground items (R23).** What is not taken when the loot window closes is gone; the party does not come back. The window does list items on the ground (`GatherLootFromGround`, Loot:563). The party's **own** ground items, dropped or disarmed in the fight, go back to their owner or the stash without being asked for: losing a sword because a row was not clicked is no rule.
- Every crossbow of the party is loaded, if bolts are at hand (CMB-343).

**Summons (R12).** They are gone when the fight ends. The minute after the fight (R11) outlasts every summons of these levels but one: an extended summons of a caster of 6th level or higher (12 to 16 rounds) cast late in a short fight can have a few rounds left when the break opens, and since the party may set out at once (W10) the book would let it fight on for those rounds. That case is **not built**: file it as an issue of its own and record it in RULES_COVERAGE as not built; it comes back with summons of hours. A summons with a duration of hours (Mount, 2 hours per level, a placeholder at `SpellDatabase_M.cs:446`) must become an exception when it is built, or it would end with the fight.

**Must not change.** The enemies' conditions before the loot is gathered: a petrified enemy's gear is no loot (`NoteEnemyTurnedToStone`, End:263). Nothing here touches enemies.

**Tests.** Static: `LastingEffectsTests` (every type sorted; each row applied and checked; an anchor to a reused slot is gone; a grapple link is gone; a hero's own dropped sword is back in his pack and an untaken enemy item is not on the map); a cursed hero whose ability damage heals keeps the -6 until Remove Curse; a wizard with Int 16 under the curse on Intelligence gets the skill points of Int 10 at a level-up. Scenario: `rules/day-petrified-stays-stone`. `rules/combat-end-domination-cleared-by-rest` is rewritten: its rule changes from "the rest ends it" to "nobody commands him".

**Hashes.** Condition events carry their rounds (`ScenarioTrace.cs`, `OnCondition`), so jobs that petrify log -1 instead of 999: the gorgon, basilisk, medusa and cockatrice jobs. The curse commit moves jobs where Bestow Curse lands with the ability penalty: caster soak seeds and rules jobs of clerics, adepts and arcane casters who have it.

**Docs.** RULES_COVERAGE 4.1 (R12, R13, R14, R23), `docs/architecture/combat-and-grid.md`.

**Issues.** Closes CMB-343, CHR-236, CRE-291 and the loose items filed at step 8 (ITM-561). Narrows CMB-417 (its between-fights half), CMB-038 (mounts stay), CORE-015, CMB-024, SPL-473.

**Risks.** A condition set by an odd source with -1 that nobody meant to last; the test's table is the net.

### 29. Time passes for a creature (`day-time`, with `gl-elapse`)

> **Built 2026-12-31,** whole, as a light step. The runs are in `docs/TESTING.md` 3.2: no old hash and no fight of the campaign yardstick moved. SPL-484 is closed. Where it differs from the text below, and what the later steps need:
>
> - *Where:* `Campaign/TimePassage.cs` (`PassRounds`, `PassHour`, `PassDawn`), `Campaign/RoundCounters.cs` (what can run on a creature, on items, around a creature), `_Core/GameManager.TimePassage.cs` (`ListenToClock`, once at game start, and `TickRoundOutsideFight`, one round without a turn order). There is one class `RoundCounter` and no interface: nothing needed a second kind.
> - *A new count of rounds* needs its line in `RoundCounters`, its tick in `TickRoundOutsideFight` and a case in `TimePassageTests`. `RoundCounterLintTests` finds every countdown in the code by its text and fails on one that nobody has sorted.
> - *Not in the table below, found in the new search:* True Strike, a component without a tracked effect. A round that passes ends it; what is left of its fault is SPL-585.
> - *Two counts now run in a fight too:* Vampiric Touch's hour and a wild shape's hours. Nothing counted them, and the rounds of a fight are part of both. They stand in `TickCharacterSpellDurations`, which a fight's round boundary and the time outside share. No scenario's fight is long enough to end either. The older reading that a wild shape's hour is not counted in a fight is amended (RULES_COVERAGE 4.1).
> - *Scare's and Ghoul Touch's records* end with their condition by the hook that the blindness record has (`ConditionManager.OnConditionRemoved`).
> - *Nonlethal damage* heals at the clock's full hours, not an hour after the blow, and a petrified hero heals none. A ring of regeneration heals nonlethal damage twelve times as fast (DMG p.232); its eight hours at the rest are gone, for the rest fills the hit points before it. It counts Hit Dice, as the nonlethal healing does, heals no petrified wearer and does not stop a bleeding wound.
> - *An item has one round in a round:* gear that comes back from a wild shape in the round that ends it is not ticked a second time as a loose thing.
> - *Not built here, left to step 32:* the list of what would end before "Wait" lets time pass (step 24, point 7). `RoundCounters.Of` and `OfItems` give each count with its rounds, but `RoundCounter.Name` is a name for tests and records, not for the screen.
> - *Detections* act each round, so each round of theirs is played. Their count is lowered twice a round, as in a fight (SPL-174).
> - *`EffectService.ProcessDailyEffects`* is gone. **For steps 35 and 38:** `HealAbilityDamageDaily` and `ProcessDiseaseEffectsDaily` on the controller have no caller until then. **For step 37:** `PassDawn` is empty and called; `CampaignState.LastDawn` is set at each dawn.
> - *For step 31:* a dying hero does nothing yet while time passes, no roll and no loss; a bleeding one loses his hit point in each round and dies of it in a long break, because nobody tends him. The aftermath reports the fight's hours first, before the states of the fight end.
> - *For step 46:* in a fight only those on the field are ticked. Whoever stays in town, and the spells on the stash's things, miss the fight's rounds (SPL-586).
> - *Left, though step 28 named it here:* a fear whose creature is gone still ends at the hero's first turn of the next fight (CMB-178). Its mending changes fights and moves hashes, which this step may not.
> - *The harness* has the run option `carry=fresh|day|carryon` over the scenario's own. In a campaign that does not rest after every fight, `leg.txt` lists what runs on each hero before and after the break, and a count that did not follow the clock fails the leg (`CounterRecord`). `campaign/smoke-day` now lets two hours pass in its break.
> - *Findings of the owner's day in Day mode* are in `docs/TESTING.md` 3.2: from 1st level the second fight of a day is where campaigns end. Waiting out the breaks or not changes no outcome yet, because nothing is done in a break before step 30.

**Goal.** When the clock moves by rounds, hours or days outside a fight, every duration on the party moves with it. One method does it. Called with one round it does what a round does today.

**Rule.** PHB p.176, p.138. Nonlethal damage heals 1 per character level each hour (PHB p.146).

**Why here.** It needs step 27 (seven counters then follow their tracked effect) and step 28 (a petrified hero must not come back after 100 minutes). In block 1 it would only have been called with 0 rounds.

**Code today.** Durations tick at an initiative count or at the round boundary (`Combat/Core/TurnDurations.cs`; `OnNewRound`, GM:3920; `OnInitiativeCountReached`). With no turn order every anchor counts as at the round boundary (`TicksAtRoundBoundary`, GM:4009). About 30 places count rounds down. **This is the check list of the step:**

| Kind | Where | Ticked today by |
|---|---|---|
| Tracked spells | `Spell/StatusEffects/ActiveSpellEffect.cs:155`; `StatusEffectManager.TickEffects` | The anchor's count or the round boundary |
| Conditions | `Combat/StatusEffects/StatusEffect.cs:1015` | `ConditionService.OnRoundBoundary` and the anchor's count |
| Resist Energy, Protection from Energy | `EffectService.cs:700`, `:734` | Round boundary |
| Enfeeblement, Touch of Idiocy | `EffectService` | Round boundary |
| Spells on items | `Equipment/Items/ItemSpellEffect.cs:58` | `TickCharacterItemSpellDurations`; carried items only, **stash items never** |
| Cleric counters: Prayer, Death Ward, Divine Power, Freedom of Movement, Spell Immunity, Repel Vermin, Neutralize Poison, Death Knell, Silence, Align Weapon | `EffectService.cs:544-662`, and for Death Knell, Silence and Align Weapon the shared helper `TickUntrackedFlag` (`:340-353`, called at `:314`, `:321`, `:328`); `TickClericSpell2/3/4Durations` | Round boundary (after step 27: with their effect) |
| Spiritual Weapon | `GameManager_Spells_S.cs:786` | Its own code |
| Emanations | `EmanationEffectData.cs:144`; `EffectService.TickEmanations` | Round boundary |
| Control links | `CommandUndeadEffectData.cs:147` (`TickRound`, called from `Combat/Core/ControlWardRules.cs:140`) | `TickControlLinkDurations` |
| Scare, Ghoul Touch | `ScareEffectData.cs:101`, `GhoulTouchEffectData.cs:82` | **Nothing:** only tests call `TickRound`. The condition set beside the record carries the duration, and only tests read the record. It needs no counter, but it stays on the creature; end it with its condition |
| Domain power rounds | `TickDomainPowerDurations` (GM:3900) | The creature's turn start |
| Rage | `GameManager.TurnStart.cs:352` | The creature's count |
| Bardic music | `BardicMusicData.cs:341` | The creature's count |
| Alignment detection | `TickAllAlignmentDetectionDurations` | Round boundary |
| Boots of Speed | `WondrousItemActivation.cs:466` (`TickHasteRound`) | **Nothing:** no caller. Their activation cannot be reached either (ITM-019, ITM-021) |
| Winged Boots | `ItemData.WondrousFlightRoundsRemaining` | **Nothing:** it is only ever set to 0 (ITM-021). No ring grants haste |
| Armor of speed, animated and winged shields | `OnRoundStart` in `MithralFullPlateOfSpeedBehavior.cs:70`, `AnimatedShieldBehavior.cs:115`, `WingedShieldBehavior.cs:74` | **Nothing:** no caller; these items do not enter play (ITM-025) |
| Recharge of a breath or a ranged special attack, a terrain power | CC:6053, CC:6022, CC:6040 | The creature's turn. No party member has one; list them for parity |
| Suppressed regeneration | CC:6085 | The creature's turn |
| Vampiric Touch's record (SPL-484) | | **Nothing** |
| Wild shape's hours | `WildShapeData.TickRound` (`WildShapeData.cs:154`) has no caller, and the live `WildShapeState.DurationRounds` (`WildShapeRules.cs:15`) is written at `:428` and read by nothing | **Nothing:** the shape ends by the change back, death or the rest |
| On the map: areas (`PersistentAreaEffect.cs:860`), winds, grease, web fire, summons (`GameManager.SpellCasting.cs:448`) | | Round boundary. Gone once the battlefield is cleared |
| A poison due in some rounds | `PoisonTiming` | Settled at the fight's end already |

**Change.**

```csharp
// Campaign/TimePassage.cs, with a GameManager partial for the private ticks
public static class TimePassage {
    public static ElapseReport PassRounds(GameManager gm, IReadOnlyList<CampaignMember> living, long rounds);
    static void PassHour(IReadOnlyList<CampaignMember> living);
    static void PassDawn(IReadOnlyList<CampaignMember> living);   // empty here; step 37 fills it
}
public interface IRoundCounter { int RoundsLeft { get; } void Skip(int rounds); }   // RoundCounters.Of(character) lists them
```

- **For every living member, with or without a place.** The three methods take `Campaign.Living()`, not the four slots, plus the items of the stash and those carried by the dead. So **their ticks must not ask `IsActiveCombatant`**: `TickCharacterSpellDurations` returns when it is false (`GameManager.SpellCasting.cs:6569`), and it is false for every inactive object (`Combat/Core/CombatEndRules.cs:72`), so a member who stays in town would have frozen spells. In a fight the test stays.
- **Jump, then tick.** A break is up to 1,200 rounds and an 8-hour rest is 4,800; both are ordinary cases; running the round tick that often would write thousands of log lines and refresh the panels each time (`GameManager.SpellCasting.cs:6506-6533`). So, repeatedly: find the smallest number of rounds left on anybody, capped at what is left to pass; take all but one of those rounds off every counter at once; run the ordinary round-boundary tick for the last one, with no anchor, which ends what is due. Each effect ends in its one existing place, with its own message and teardown, and effects that end at different times end in their order.
- Effects that act each round (Acid Arrow, bleeding) count as due next round, so they are never jumped over. While a party member is dying the rounds go one by one (step 31).
- Creature-turn counters get a boundary tick here, since no turn comes.
- A permanent (-1) or concentration (-2) value is never skipped. The dead are skipped (`TickCharacterSpellDurations` does that already).
- **The clock's events are the only callers.** `TimePassage` subscribes to `Advanced` (`PassRounds`), `HourPassed` (`PassHour`) and `DawnPassed` (`PassDawn`). A rest, an action between fights or a preparation only advances the clock and never calls `PassHour` itself. The clock never learns what a spell is.
- `PassHour`: nonlethal healing (`GetHitDice()` points), the hourly heal of a ring of regeneration (`RegenerationEffect.ApplyHourlyRegeneration`, today 8 hours at once in `RingActivationManager.ProcessRingOnRest`, `Equipment/Rings/RingActivationManager.cs:837`), and later the stable character's roll (step 31).
- The aftermath stage calls `Clock.ReportFightTime()` first, so an hour or a dawn that fell inside the fight is worked off right after it.
- Wild shape gets an end, hours by druid level.
- `EffectService.ProcessDailyEffects` and the round-14,400 test in `OnNewRound` (GM:3955) go. The daily ability point moves to the rest (step 35), so it can never be healed twice; the disease check to step 38.
- The stash's items tick with the party's.
- **Harness.** From this step `campaign/owner-day` also runs in Day mode, seeds 1-20 from 1st level. That measures a fight day without any healing between the fights. Step 30 fills the `Break` hook (cures, potions), and the run after step 31 is the first fair measurement of the owner's fight day. Both are recorded beside baseline B; no limit on the numbers.

**Must not change.** In-fight ticking: `OnInitiativeCountReached` and `OnNewRound` stay as they are and do not call `TimePassage`. The old rest adds no time (decision c9).

**Tests.** `TimePassageTests`. For each kind above, 10 rounds one by one equals `PassRounds(10)`, final state and expiry log lines, for the values 1, 9, 10, 11, 1,200 and 4,800; a counter with n left ends by `PassRounds(n)` and still runs after `PassRounds(n - 1)`; two effects with different ends finish in order. Mage Armor from a 3rd-level caster (3 hours) survives 2 h 59 min and not 3 h: cast at 8:00 it is up at 10:00 and gone at 12:00, about the times of the second and third fights when every break is used in full. At caster level 5 it lasts through three fights. A spell of 10 minutes per level at level 5 is gone after a full break and still up 49 minutes after its casting, so it reaches the next fight when the party sets out early (W10). A harmful condition with rounds left on a hero is still there after `PassRounds` of fewer rounds. A member on an inactive object loses the same rounds. Permanent and concentration values never move. A 5th-level fighter loses 5 nonlethal damage an hour. Two nets against a forgotten counter: a lint that every decrement in game code of a name that contains `rounds` in upper or lower case (`RoundsRemaining--` and `RemainingRounds--`, but also `StrengthDomainBonusRounds--`, `TravelDomainFreedomRounds--`, `RoundsUntilSecondary--`, `_roundsRemaining--` at `MithralFullPlateOfSpeedBehavior.cs:70` and the parameter `roundsRemaining--` at `EffectService.cs:351`) or ends in `CooldownRemaining` or `DurationRemaining` (`_breathWeaponCooldownRemaining--` CC:6053, `_terrainManipulationDurationRemaining--` CC:6040) belongs to a listed counter, and a reflection test over `CharacterStats` for fields named `*RoundsRemaining`, `*Rounds` and `*DurationRounds` (16 public `*Rounds*` fields; a 17th in the same file belongs to `NaturalAttackDefinition`), each sorted by hand once. Harness: the campaign test in Day mode records the same counters between the legs.

**Hashes.** None. The full set and Fresh campaign legs must be equal.

**Docs.** `docs/architecture/spells.md` (one table of all counters), `docs/ARCHITECTURE.md`, recipe "Add a spell": a new counter needs a line in `RoundCounters`.

**Issues.** Closes SPL-484. Narrows CORE-002 (what is left: `CombatEndedEvent` is not published at an ordinary end, and nobody listens), CORE-035, SPL-234, CHR-243 (its minute roll can use the same clock).

**Risks.** A counter nobody listed. The list comes from a text search for `--` and `-=` on names with "rounds" (upper or lower case) or ending in `CooldownRemaining` or `DurationRemaining`, and from reading; the two nets are there for the rest.

### 30. One action, outside a fight (`day-actions-core`)

> **Part 1 built 2026-12-31,** a light step: everything but the store wands (ITM-442, ITM-445), which are part 2, with the full set for both. The runs are in `docs/TESTING.md` 3.2: no old hash moved.
>
> **Part 2 built 2026-12-31,** the store wands, with the full set for steps 29 and 30: no old hash and no campaign record moved. Every wand is a `SpellEffect` and goes to `TryUseWand`, so a store wand casts its spell on whom it is pointed at, in a fight and outside one. Two things differ from the plan. Of the four wands of ITM-445 only Remove Disease and Restoration did nothing. And ITM-541 had to go too: the cast core sent away everybody without spellcasting, so a rogue would have lost the one wand that worked for her. No job of the soaks uses a store wand, so none moved: the lizardfolk druid carries one and never takes it out (AI-099). The review added a third: the spell menu refused an enclosed player character every spell but a Self one, so he could no longer have cured himself with a store wand inside a Resilient Sphere; ally and touch spells now go on to their targets there (CMB-092 narrowed).
>
> Where part 1 differs from the text below, and what the later steps need:
>
> - *Where:* `_Core/GameManager.CampActions.cs` (`RunOutOfFight`, `LongCasting`, `RefusalBetweenFights`); `Campaign/OutOfFightAction.cs`, `CampCastDecider.cs`, `SpellCampRules.cs`, `CampTasks.cs`; `SpellCastRequest.ForCamp`; `SpellData.CastingTimeRounds` (Restoration 3 rounds, Break Enchantment a minute, Greater Restoration and Resurrection ten).
> - *Change 4:* the three tests are gone and nothing replaced them. Only a player's use in a fight comes without prepared choices, so "in a fight" no longer matters: an aimed scroll or wand goes through the cast core everywhere, by the player's targeting or by a request made beforehand.
> - *`OutOfFight`* is a function of the context, not a flag, because one entry holds all domain powers and only Travel's protects. Wild shape is allowed too: it heals and lasts for hours.
> - *The row on `CombatOver` below holds only after a fight.* A game starts in the phase of a turn (CORE-018), and there the check at a cast's end declares a victory over whatever foe was last on the field, loot and all. The whole Play pass showed it. The runner therefore puts the phase to `CombatOver` for its round and puts it back.
> - *A long casting takes its time first and works at its end* (PHB p.174), so none of the spell's own time is lost. A casting of up to a round stays as in a fight (SPL-162): the effect comes at once and the round passes after it.
> - *What cannot be ended is lost* (PHB p.171, p.174): a caster who can no longer act when the time is over, or a target who has died, costs the slot, scroll or charge (`LoseCast`). It is looked at once, at the end: a condition that comes and goes during the casting is not noticed, and no Concentration check is rolled on the way (SPL-167).
> - *Who may act:* the test that skips a turn in a fight (`ConditionRules.DeniesAllActions`), for actors and helpers. The runner has no turn loop, so it asks this itself (`WhyCannotAct`).
> - *What was in hand is stowed* after every action, a wand too: the next fight begins with it put away (decision D7 of batch 13).
> - *Nobody steps up when the range reaches.* Else Mass Enlarge Person would have no room to let caster and friend grow. Whoever stepped is put back, because the next fight begins on these squares.
> - *The sweep* found three spells that a screen must not offer although their data look like help: Passwall and Shrink Item only write a line in the log, a globe of invulnerability does not move. Not offered besides what the text names: spells held by concentration and buffs that leave nothing (Create Water, True Strike). Nor Resurrection before steps 50 to 52: the cast core refuses a dead target.
> - *Refused with a reason:* a staff (its spell has no picker here, ITM-087), a potion for somebody who is awake, a scroll or wand of Grease (its square, object or armor has no picker), and a scroll or wand of a spell on its caster alone (Shield) for anybody but its user; `PrepareItem` holds that test.
> - *The harness:* `DayPolicy.Tend` cures whoever is below half his hit points in a break, by spells, then by potions, before it waits. `campaign/smoke-camp` is new.
> - **For step 31:** `RunOutOfFight` moves the clock by a round for each action. In the minute after the fight several members act in the same round, so that step needs `PlayOneRound`, which passes no time, and one `Advance` for all. No time limit holds there: the stage is still `Fight`.
> - **For step 32:** a new `ActionContext` for each action. `SpellCampRules.WhyNotOffered` and `MissingChoice` say what to offer and what to ask; a conversion, metamagic or a spell-like ability comes as `CoreRequest` (`SpellCastRequest.ForCamp`); `RefusalBetweenFights(rounds)` is the time test. Nobody drinks from another's pack yet.
> - **For steps 34 and 36:** a `CampTask` has an actor, helpers, rounds, `Begin` (why not, spends nothing), `Finish` and `Lost` (somebody in it can no longer act at its end; null: only the time is lost); `CampTasks.Start` takes the clock's reason.
> - **For step 53:** the caster need not be a member, and one who stands off the field is brought beside the target and taken away again. That last part is written and not tested.

**Goal.** A cast, a potion, a scroll, a wand, first aid and lay on hands run through the same catalog executors and the same cast core as in a fight, with no turn, initiative or combat phase. Each reports how many rounds it took, and the clock moves.

**Rule.** PHB p.169-176, p.142; DMG p.229 for a potion given to an unconscious creature.

**Code today: what the path assumes.**

| Assumption | Where | Effect outside a fight |
|---|---|---|
| Actions left this turn | `CastActionRules.StandardActionRefusal`, `CheckItemUse`, `PayItemUse`, first aid's `HasStandardAction` | Refused once the last turn's actions are spent. Each action needs a fresh round |
| One quickened spell a round | `HasCastQuickenedSpellThisRound`, reset by `OnNewRound` | Must be reset too |
| `CurrentPhase == CombatOver` means stop | `EvaluateCombatEnd` returns true at once (End:39), so `RunCastCombatEndCheck` marks every cast `CombatEnded` | **Harmless after a fight:** the cast is resolved by then. The runner must ignore the flag. Not before the first one (see the note above) |
| The UI decider | `UiOnCastFinished`, `ShowActionChoices`, `AfterAttackDelay` | Would open the combat menu. Must not be used |
| `IsCombatEncounterRunning()` (GM:4558) | `ItemUseOpensCast` (`GameManager.ItemActions.cs:372`), `TryUseScroll` (GM:6313), `TryUseWand` (GM:6712) | **The real fork.** Outside a fight every scroll and wand skips the cast core and goes to `TryApplySpellConsumableEffect`, which knows only the user. A scroll of Remove Disease read for a friend would act on the reader |
| Reach and range from the grid | `CheckCastRangeLegality`, `IsAdjacent`, `GetMinimumDistanceToTarget` | The party stands 3 squares apart: every touch is refused |
| Threatening foes | `ResolveActionProvocation` | None there. The enemy slots are parked at (-1000, -1000) and inactive |
| Turn-based deciders | `DelayRules`, `ReadyRules`, `StartedFullRoundRules` | Not offered |

**Change.**

1. `GameManager.RunOutOfFight(ActionContext ctx, CastChoices choices)` in the new partial `GameManager.CampActions.cs`. It refuses while a fight runs; gives the actor a fresh round (`StartNewTurn`, `ResetQuickenedSpellTracking`); moves the actor beside the target, or the target beside the actor, on free grid squares, so **the existing range code stays the only one**; runs the entry's executor synchronously as `RunAIActionNow` does, without the AI's shadow check; and repeats with a new round when the outcome says only the first half was done (a scroll retrieved, then a 1-round reading). Then it advances the clock by the rounds taken, or by the casting time where that is longer. **The casting time is data:** `SpellActionType` has no long casting (`Spell/Data/SpellData.cs:861`, SPL-167), so `SpellData` gets `CastingTimeRounds` (copied by `Clone()`), filled for the spells offered here; the rest stays with SPL-167. Its result is `OutOfFightAction { ActionContext Ctx; int RoundsTaken; string Refusal }`.
   **Time left is a limit.** The runner knows the rounds left in the break or the morning (`NextFightAt - Clock.Now`; no limit on the day off). An action that needs longer is refused before anything is spent, with the time it needs.
2. A third cast decider, `CampCastDecider`: synchronous, the choices filled in **before** the cast, `CanFill` true only when the choice the spell needs is there, saves and provocation answered as the AI's decider does. It sits beside `UiCastDecider` and `AiCastDecider` and holds no rule.
3. Builder `SpellCastRequest.ForCamp(caster, target, spell, metamagic, source, choices)`, a sibling of `ForAIPrebuilt` (`SpellCastRequest.cs:181`). It must not require that the caster is a member of the party: step 53 uses it for a hired one. Conversions and spontaneous slots go through the same `CastSource` values the spell menu uses.
4. The three `IsCombatEncounterRunning` tests become "does this use go through the cast core" (`_itemCastForAI || fight running || camp`). The direct branch then serves self-only spells, in and out of a fight.
5. `TryUseConsumableFromInventory`'s own branch for outside a fight (GM:4643) goes; it calls the runner. That removes a path which costs no time and no action.
6. An allow list, `ActionDefinition.OutOfFight` (a flag on the catalog entry): cast, use item, first aid, lay on hands, and the domain and class powers that heal or protect. Attacks, maneuvers, moves and posture are off.
7. The campaign test's `Break` and `DayOff` hooks can call the runner.

**Two kinds of time.**

- *Short actions* (up to a minute: casts, potions, first aid, a shield) run one after another, each moving the clock. At most a few rounds are lost to order.
- *Long tasks* (armor, a preparation session, a casting of 10 minutes or an hour, treating a disease) are given to members first and then started together: `CampTasks.Start(list)` runs them side by side and moves the clock once, by the longest (R21). One member has one task at a time; a helper counts as busy. The armor of step 34 and the sessions of step 36 use the same call.

**Not offered yet, with a reason shown:** summons, walls, area damage, and spells whose choice has no picker. The allow list by spell is `SpellCampRules.IsUseful(spell)`, taken from data (healing, buff, cure, protection, utility on a party member). It decides what a screen offers and never what the rules allow. A spell bought from a hired caster does not take this path in the break: the usual wait is about a day (PHB p.132, step 53).

**Must not change.** The cast core's stages. `rules/*` hash-equal. No stage asks whether a fight is running.

**Tests.** Static `CampActionTests`. A cleric cures a friend three squares away; a slot is spent, the clock moves 1 round. A potion costs one round (the move action retrieves it, the standard action drinks it). A scroll on a friend acts on the friend. A 1-minute casting costs a minute. A refused cast costs nothing. A 10-minute casting with nine minutes left is refused and costs nothing. Two long tasks of different members cost the longer one. An NPC as actor gives the same result, which is the parity check. A sweep casts every offered spell once outside a fight and checks for exceptions and for a changed state. Harness: the campaign test casts Mage Armor before its second leg, and the armor class is there.

**Docs.** `docs/architecture/combat-actions.md`, `PC_NPC_PARITY.md`.

**Issues.** Narrows SPL-567 (rules half). The wands that heal only their user (ITM-442) and the four that do nothing (ITM-445) become a daily annoyance between fights: fix them right after this step, as their own commit, since they change fights.

**Risks.** A spell handler that quietly needs a turn: the handlers were written for combat. The sweep is the net.

### 31. The minute after the fight (`day-minute`)

> **Built 2027-01-01,** whole, as a light step (begun on 2026-12-31). The runs are in `docs/TESTING.md` 3.2: no old hash of a single fight and no fight of the campaign yardstick moved. Where it differs from the text below, and what the later steps need:
>
> - *Where:* `_Core/GameManager.Aftermath.cs` (`PassMinute`, `ActInAftermath`, `WaitForSomebody`, `LoseWithoutFight`, `StaysBehind`, `RejoinParty`), not `FightAftermath.RunMinute`, because it needs the private parts of step 30's runner; `Campaign/RecoveryRules.cs` (the rolls by the hour and the day, who needs first aid, who cannot fight); `IAftermathDecider` with `AftermathRound`, `AftermathPolicy`, `UiAftermathDecider`; `UI/Encounter/AftermathUI.cs`.
> - *The hour is the creature's own.* PHB p.146 puts the first roll an hour after the creature became stable. The text below rolls it for each full hour that passes, which by the clock could come after minutes. `CharacterController.WakingRollRounds` counts it, a fight's rounds included; `TimePassage.PassHour` has no part in it.
> - *The states of the fight end before the minute,* not after it: a hero who falls when his rage ends is helped then, and nobody helps out of a grapple.
> - *The minute goes on past the tenth round while somebody is dying,* so nobody is dying when the loot window opens. A dying hero, a bleeding one, and one who is stable without help count as in need; the window opens for a dying one only.
> - *Campaign mode only.* The skirmish has its free rest at once, and `campaign/dmg-dungeon`, which plays the skirmish, keeps its yardstick.
> - *No flag `WaitingForAftermath`:* the game waits for the loot since the victory, and that flag stops the map's input already.
> - *First aid is for the stable and the awake too* who still lose hit points (PHB p.75), in a fight as well. The AI healer still goes to the dying only.
> - *A foe who was overcome and still stands* (a charmed one) does not strike at the helpers in the minute.
> - *When nobody can act,* `WaitForSomebody` waits minute by minute, after the minute and at the end of the morning, the break and the day off. Who is petrified or has a score drained to 0 is not waited for: when nobody else is left, that is the defeat. A score at 0 from ability damage is waited for, and `WaitForSomebody` itself heals the damage at the dawns that pass meanwhile (`RecoveryRules.HealAbilitiesAtDawn`), because no rest does yet.
> - *Who is confused or panicked* helps nobody and takes no action outside a fight until it is over (`WhyCannotChoose`); what the confused do meanwhile is not played (CMB-451).
> - *Open technical point 1* (11.4) is built as (a): the recorded reading stays.
> - **For step 32:** the two hours begin after the minute, and `CampContext.TimeLeft` is the whole of them then. `RecoveryRules.NeedsFirstAid` says whom to offer first aid for; `RoundCounter.Recurs` marks the one count that starts anew.
> - **For step 33:** who stays behind is hidden by `RestoreStandardPartyLayout` already; the dead are not, and are still on the field. Who died in the minute, or in the hours after it, is dead before the loot stage begins. An ability score of 0 takes a hero out of a whole campaign until step 35, as long as somebody else can act.
> - **For step 35:** natural healing asks `RecoveryRules.IsUntended`: who has had no help does not heal by rest (PHB p.146), by a ring of regeneration neither (`TimePassage.PassHour`). Put the night's healing of ability damage in place of `HealAbilitiesAtDawn` in `WaitForSomebody`, or a wait heals twice; `RecoveryRules.ComesRoundAlone` already counts such a hero as one who comes round.
> - **For step 46:** a member who stays behind misses the rounds of the fight, his hour included (SPL-586).
> - *For the owner before step 33:* the numbers of the owner's day in Day mode, seeds 1-20, are in `docs/TESTING.md` 3.2: 2 of 20 campaigns play all 15 fights, 16 are lost, 9 of them in a day's second fight, and 63 heroes die in 130 fights. Nobody who lay dying after a won fight was lost.

**Goal.** Before anyone loots, one minute passes round by round: the dying roll, those standing help them, bleeding and short effects run out. Whoever nobody can help follows the book's lonely track.

**Rule.** PHB p.145-146 (section 5). R11: the minute is already recorded for poison; this step applies the same minute to everything else.

**Code today.** Nothing: the rest heals all. The dying roll is `CharacterController.ProcessEndOfTurnHPState` (CC:6851). First aid is `ActionCore_FirstAid` (`Combat/Actions/Executors/GameManager.ActionCores.cs:628`). When both sides fall, `ResolvePartyDyingAfterBothSidesOut` (End:114) rolls the dying out and the party wins with nobody standing: the lonely track is real, not theory.

**Change.**

- `FightAftermath.RunMinute(gm, decider)` in the aftermath stage, behind the gate of step 5: up to 10 rounds. In each, every standing member may act through step 30; then the dying roll, the bleeding bleed, ongoing damage falls, and the clock advances one round for all. With nobody dying, bleeding or burning, the ten rounds pass in one call. Then `EndFightStates` (step 28).
- `IAftermathDecider`, handed over by the post-fight decider. The default policy: the best healer next to a dying friend gives first aid, else casts or administers a cure. The player gets a short panel only when somebody is dying: first aid, cast, potion, or "help until stable".
- **In play** the minute starts inside `CombatPresentation.WhenDrained`, so the panel never opens over a playback. A `WaitingForAftermath` flag blocks world input meanwhile (GM:2285).
- **Areas still lie on the field.** The party steps out of them: `ClearFieldEffects` runs at the start of the aftermath instead of after the level-ups. A web or a cloud must not work on the party for ten more rounds. The step confirms that no scenario reads the areas after the end.
- `HPState` gets no new value. Two fields on `CharacterStats`: `StabilizedWithHelp` and `NaturalHealingStarted`, set by first aid, healing magic and the d% roll. Both are cleared in `ResetForNewCreature`.
- `TimePassage.PassHour` rolls the hourly d%. **Trap:** a stable creature that loses 1 hit point turns Dying again, because `DetermineStateFromHPTransition` (CC:6637) calls any lower negative total dying. The hourly loss must put the state back to Stable.
- Awake below 0 hit points has no state today except through Diehard. Waking sets `Disabled`; the sync code turns it back into Dying at the next refresh. `DetermineStateFromHPTransition` needs one more test beside Diehard's.
- Nobody standing: hours pass until someone wakes or all are dead. All dead is the defeat flow. The next fight is then at most two hours after somebody can act.
- **When the two hours start (R15):** at the end of the aftermath stage. The minute, and any hours of the lonely track, come before the break and do not use it up; `NextFightAt` is set there.
- **Members who cannot fight (R27).** A member who is dying, stable, unconscious, helpless or petrified when the break ends is left out of the next fight: no square and no share of XP, because he takes no part. He is a member and time passes for him. If nobody can act, the break goes on by the hour until somebody can. The chain does not wait for the wounded.
- A stable member rolls his hourly d% once for each full hour that passes in a break, through `PassHour`: twice when the break is used in full, not at all when the party sets out within the hour (W10).

**Must not change.** The victory and defeat handlers (trap 1). A victory that a late poison save turns into a defeat stays one: that is a recorded reading of 2026-11-24 (see OPEN 1).

**Hashes.** None, because single-fight jobs answer the gate with no, and a campaign leg takes its last snapshot first.

**Tests.** Static `StableTrackTests` with forced d%: tended and untended, by hour and by day; the state after an hourly loss. Campaign test in Day mode: a hero at -5 with a cleric standing lives; with the whole party down but alive after a mutual knockout, the hours decide. A stable hero stays behind, gets nothing for the next fight, and is there again when he wakes; the break counts from the end of the minute.

**Docs.** `PARTY_MANAGEMENT.md` 2.1, `UI.md` (the panel), RULES_COVERAGE (R11 widened).

**Issues.** Narrows CORE-015; SPL-473 and other leftovers of a few rounds end here.

**Risks.** The policy's first aid uses dice; legs are seeded one by one, so the next leg's stream does not move. Total defeat means nobody is left alive after the lonely track, or all fighters down with enemies standing; it ends the campaign. From step 47 on the members in town carry on (the owner's decision W13).

### 32. The break and morning panel (`day-break`, first `day-camp`)

> **Built 2027-01-01,** whole, as a light step. The runs are in `docs/TESTING.md` 3.2: no old hash of a single fight and no fight of a campaign moved. SPL-567 is closed. Where it differs from the text below, and what the later steps need:
>
> - *Where:* `Campaign/CampPicker.cs` (the rows: who, what, on whom), `Campaign/PartyCards.cs` (the cards, and what ends within a time), `GameManager.Camp.cs` (`CampEntries`, `ConfirmWhatEnds`, `WhoCanPrepare`), `CampUI` (`OpenPicker`, `Ask`). How the screen looks and what it offers when: `docs/systems/UI.md`.
> - *The rule is asked, not repeated:* `GameManager.RefusalOutOfFight` asks all that `RunOutOfFight` asks and spends nothing; every last row is asked with it.
> - *Three clicks at most.* An energy and the spell a cleric gives up are part of the second row, a weapon, a form, a race and Fire Shield's kind of the third. A spell for its caster or the whole party needs two.
> - *`RoundCounter.Label`* is the player's name of a count; a new count gives one, or null when nothing should be shown.
> - *`WaitInBreak` is `WaitInCamp` now,* for a morning waits too. A morning's "Wait" goes to the last minute at once, without the three lengths.
> - *The way on asks about unprepared casters on a morning only,* and only about those who can still prepare: in a break nothing could be done about it.
> - *Preparing on a morning is closed to whoever has spent a slot.* The text below closes the break alone, but a morning with casting in it has the same hole: cast, prepare the same slot again, cast. This is stricter than the rule: whoever has cast may still fill the slots he left open, and those of his other classes (PHB p.178). **For step 36:** `WhoCanPrepare` is that test, by the caster; the sessions replace it and go by the slot. A level gained in a break leaves its new slots empty until the next morning, as R5 has it.
> - *The question before time passes* is the screen's own, because the dialog of the fight's windows has room for about five lines. It also names who loses hit points meanwhile, or may (`LossWithin`): the bleeding, the dying, and who has had no help when his next roll falls in that time.
> - *A spell of one minute cast in the last minute of a morning is just over at 8:00,* for the casting takes a round and the hour must be full. The card and the question say so.
> - *The day off* offers what it did; **for step 42:** `CampEntries` leaves out the three action entries there, and nothing else stands in their way.
> - *Not offered (UI-079):* metamagic that a sorcerer or bard adds as he casts, wild shape, the Travel domain's power; and a scroll or wand that would lose the choice its spell needs (Fire Shield, Alter Self, Disguise Self, a summoning: `GameManager.WhyChoiceIsLost`, ITM-487). **For step 34:** armor and the Heal tasks are `PickEntry`s, or rows in `CampPicker.CareOf`.
> - **For step 33:** a member who cannot fight is told on his card that he stays behind; a dead one has a card of one line and is no target. The take-gear button goes on the card's side of the screen, which is one scrolling text so far.
> - *Open for the owner:* the look and the clicks, above all of a break.

**Goal.** Between two fights of a day the player has up to two hours and decides when to go on. He sees the party, the clock, **the time left**, how many fights are still to come, and what can be done: cast, use an item, tend, change gear, shop, go on. The same panel serves the morning before the first fight.

**Rule.** R3, R15, R19, R24, R26. It replaces a deviation: today spells are prepared after seeing the exact enemy list, free of time (PHB p.178).

**Code today.** Since step 23 `CampUI` exists as a frame with inventory, store, prepare spells and crafting, and since step 24 the chain opens it after the reset. That place matters: an action in the old hub (`OpenPreCombatHubPhase`, GM:1482) would meet enemies **already standing on the grid**, with threatened squares and enemies in range. Here the enemy slots are parked and the held fight is neither on the grid nor in the log. There is no character sheet and no log on the frame yet, and nothing on it costs time.

**Change.**

- **New entries** in the list of step 23, over the runner of step 30: cast, use item, tend (first aid, lay on hands). Step 34 adds changing armor and the Heal tasks, step 36 the preparation sessions.
- **Party cards:** hit points, nonlethal damage, conditions, ability damage, slots left, daily uses left, running effects with their time; and the log. A picker in three clicks: who, what, on whom, with the choices the spell needs filled beforehand (energy type, shield type, weapon).

| Stage | Opens | Time | Offers |
|---|---|---|---|
| Morning | After creation on day 1; after the main sessions on every later fight day | 7:00 to 8:00 | Cast, use item, gear, store, open slots (step 36), to the fight |
| Break | After loot, XP and level-ups, if a fight is left today | Up to 2 hours | The same, tend, wait |
| Day off | After the last fight | Town time | Until step 42 only the stand-in's "Rest until the next fight day", with inventory, store and crafting |

- **Never in the break:** crafting (a day at least for each item, DMG p.283), a night's rest, a main preparation, ordering a hired spell, asking around in town.
- **The store in the break.** Buying and selling take no time (R26). The store's and the inventory's own start buttons stay hidden (step 23): in a campaign a fight starts only from the panel.
- **Preparing spells stays closed in the break until step 36.** Choosing a spell refills a spent slot today (step 36, "Code today"); in a real break that would be endless spells. Until then the panel shows the slots and offers no preparation between two fights.
- **Setting out (R19, R24; the owner's decisions W10 and W11).** In a break "To the fight" starts the next fight in the round after the party's last action, at any moment: what is running then, a spell of the party or a harm done to it, is running in the fight. "Wait" lets time pass (10 minutes, an hour, or all but the last minute, M13) and first lists the party's running effects that would end in that time; when the two hours are used up it is off. The panel shows the time left and, on each running effect, whether it would still be up if the party left now. **The morning keeps its hour (R3):** the first fight is at 8:00, "Wait" moves the clock to its last minute, and "To the fight" pressed earlier first lists the running effects that will end in the time left, then passes it.
- **The old hub** (`PreCombatHubUI`) is not part of the campaign. It serves the skirmish as it is.
- **What is known about the next fight:** "fight 2 of 3", and the line for what the party has learned, empty in this plan. The panel never shows the held encounter.
- The combat log is not cleared on the way to the panel (GM:1300), but at the next `StartCombat`.
- The automatic rest still runs after every fight, before the panel opens. Step 33 ends that.

**Must not change.** The harness path of ordinary jobs: `Harness_StartCombat` calls `ForceStartEncounterFromPreCombat` directly, the runner boots in the skirmish (Run:1148-1155) and never sees the panel. Campaign jobs answer through `IDayDecider` (step 24), so no hook is needed to skip the panel. The skirmish.

**Tests.** Static `CampUiTests`: the entries by stage and state, the picker offers only legal targets, a dead or unconscious member is no actor, an entry that needs more than the time left names its reason, no preparation in the break. Setting out: a Shield of 1 minute per level cast by a 1st-level wizard in the break is up when the fight starts, whether the party waited first or not; a spell of 10 minutes per level cast by a 3rd-level caster in the last minute of the morning is up in the second fight when the party sets out at once after the first, and gone when it waits to the last minute; a hero's harmful condition with rounds left is still on him in the next fight when the party sets out at once; "Wait" is off when no time is left; the time between two fights is never more than two hours after the minute. By hand, the owner's: the look and the clicks.

**Docs.** `UI.md`, `ENCOUNTERS.md` (the hub), `PARTY_MANAGEMENT.md` section 1, RULES_COVERAGE 4.1 (R19, R24, R26).

**Issues.** Closes SPL-567 with step 30; narrows UI-008.

**Risks.** A large UI step with no automatic check of its look; keep the rules out of it, so its faults are only faults of looks. The two buttons follow the owner's decisions W10 and W11.

### 33. The fallen, and the free rest moves to the day off (`day-fallen`)

> **Built 2027-01-01,** whole, with the full set for steps 31 to 33. The runs are in `docs/TESTING.md` 3.2, with the numbers of a fight day for the owner: no old hash of a single fight and no fight of the yardstick moved. CORE-041, ITM-559 and CHR-195 are closed. Where it differs from the text below, and what the later steps need:
>
> - *Where:* `_Core/GameManager.Fallen.cs` (`EnterTheFallen`, `TakeFallenOffField`, `PutFallenBack`, `WelcomeBack`, `GearOf`, `TakeGearOf`), `CampaignState.EnterFallen`, `GameManager.NewPostFightContext` (which fight is the day's last one).
> - *Who dies in a break is entered too,* not only who is dead at the end of the minute: the clock's events call `EnterTheFallen`, and so does the placing of the next fight. Between the stages he leaves the field at once; after a fight only when the XP is shared out. **For step 45:** `DiedAt` is the end of the fight, or the round or stretch of the clock in which he died.
> - *The cause* is `CharacterStats.DeathCause`, words written by whoever kills: Constitution 0, negative levels, "a death effect" (`SlayByDeathEffect`, the Death domain touch, Death Knell); null is "wounds". It goes when the creature lives again. Circle of Death and the slaying arrow do not write it (CRE-467).
> - *The held XP* is the share before the multiclass penalty. It is paid after the rest has raised him, and a level that it gives is gone through then, in a second level-up stage (`PostFightContext.LevelledUp` is filled anew). **For step 50:** `WelcomeBack` is where the level loss goes, before the award.
> - *"Take the gear of the dead"* is an entry in the list on the right, with a row for each dead member, for the cards are one text. **For step 34:** it takes no time; armor gets its own. **For step 45:** the grey card is `PartyCards.OfFallen`.
> - *The appraisers* are chosen by their state in the skirmish too (`GameManager.Appraisers`): it is a rule, not the rest. No fight of the yardstick moved by it.
> - *Level-ups:* `CharacterStats.OwnAbilityScore` and `OwnRace` are those of the druid's own body; `LastingAbilityScore` leaves the form out now, and the new level's hit points go by it (a delegated reading, RULES_COVERAGE 4.1). The prerequisites of feats still read the scores of the moment (CHR-084).
> - *A level gained in the field gives back no spell that was cast:* `RefreshSpontaneousSlots` refilled a sorcerer or bard at every level-up, which the rest after each fight had hidden; what he has cast stays cast now, as a prepared caster's slots did. **For step 36, point 6:** the slots that the level adds are still ready at once for them.
> - *The harness* decides over the rest itself, by the leg's `carry=`, as before; `FallenTests` and a look in Play mode cover the game's own decision.
> - *Open for the owner:* a whole fight day with the mouse, and O3 with the numbers.

**Goal.** The dead stay dead for the rest of the fight day and the party goes on without them. The automatic rest no longer runs between two fights of a day; it still stands in for the day off. From this commit on the owner can play real fight days.

**Rule.** PHB p.145; DMG p.37, p.41; R6.

**Code today.** The dead character's object stays active, and `RestoreStandardPartyLayout` (`_Core/GameManager.TestConfigs.cs:1889`, called at GM:1835 and :1933) switches all four slots on for every encounter. `GetPartyForXP` (Loot:244) counts whoever is active. `StartCombat` leaves the dead out of the initiative (GM:3690). The appraiser list takes every PC with stats, active or not (Loot:72-81), and `FindBestAppraiser` asks nothing about their state (ITM-559). `GetCurrentPartyAverageLevel` (GM:1728) and `GetCurrentPartyLevels` (GM:1751) count every slot with stats, the dead included. The dead sprite is put on by `OnDeath` (CC:14762) and taken off only by `Init` (CC:4810).

**Change.**

1. **The fallen.** When a member is dead at the end of the minute (step 31), one method, `Campaign.EnterFallen(member)`, fills its `CampaignMember.Fallen` (time, cause as text, held XP, level) before anyone can take its gear. Step 45 widens this record and this method. The member loses its place (`Slot = -1`) after the XP stage and its slot is hidden through `SetPCActiveState(false)`; step 46 replaces the hidden slot by a spare object. `RestoreStandardPartyLayout` shows exactly the `Fighters()` who can act (step 31). `CombatEndRules.IsActiveCombatant` is then false for the others, so in later fights they have no XP share, no square and are no target.
2. **The appraisers need their own test.** Hiding the slot does not take a member out of that list. `RollSpoils` (step 5) passes only members who can act: not dead, dying, stable, unconscious or helpless. That covers the hero who fell in this very fight too.
3. The share of the fight in which it died is computed with it in the divisor and kept in `HeldXp`. No level-up.
4. The cause is noted where it is easy: hit points, Constitution 0, negative levels, death effect. Step 45 makes it exact (CRE-467).
5. Its gear can be taken between the fights. Its body goes with the party.
6. **What the player sees.** The card turns grey with the day of death, the combat panel is hidden, one log line names it. The card has a "Take gear" button. It says nothing yet about ways back; step 45 does.
7. `GetCurrentPartyAverageLevel`, `GetCurrentPartyLevels` and `FightDayRoller.PartyLevel` (step 22) read the living only, or a dead 4th-level hero would still pull the encounter table up.
8. **Level-ups now run under spells that go on.** `ShowAbilityIncrease` shows the character's own score, not the enhanced one, and a druid in animal form levels up with her own race (CHR-195). The Constitution modifier of the hit points gained is the lasting one, not that of a running spell (CS:5102).
9. **The first half of the switch.** In a campaign `RunPostFight` runs `MakePartyFresh` only after the **last** fight of the day (`NextDay.Fought == NextDay.Fights.Count`, through `ctx.FullRest`). Between fights the party gets `EndBattlefield` and `ReadyForNextFight` (step 26). The skirmish keeps the full rest after every fight.
10. **The stand-in on the day off** still heals everybody, renews everything and revives the dead, as the rest does today, and its log line says that it is a stand-in. Reviving also clears `Fallen`, gives the place back, pays the held XP and puts the living sprite back on. It ends every running effect first and then passes the time of the day off on the clock, so nothing is given twice.

**Why in two halves.** If the free rest went as a whole and first, nothing would bring back a hit point, a spell or a life. If it went as a whole and last, nobody could play a real fight day before the end of the plan. The day off is the natural border: this step is the first half, step 57 the second.

**Must not change.** Single fights: all of it follows the loot window, and the harness makes its party fresh between jobs. The skirmish.

**Tests.** Static: the XP divisor in three cases; the appraiser list; the party level without the dead; a level-up under Bull's Strength and in wolf form. Campaign test in Day mode: a hero dies in the first fight, the second is fought by three, XP by thirds, no slot of his active; a spent slot stays spent in the break and is back after the day off; the dead hero is back after the day off. The full set equal; baseline B equal (that job stays in the skirmish); `LevelUpGoldenTests` equal.

**Docs.** `PARTY_MANAGEMENT.md` section 1, 2.1 and 2.7 rewritten; CLAUDE.md "Current state" and trap list; RULES_COVERAGE.

**Issues.** Closes CORE-041, ITM-559 and CHR-195. Narrows CORE-015 (nothing is free within a fight day; step 57 closes it).

**Risks.** Balance. Four heroes of 1st level have 4 to 15 hit points each and three fights in a row without a rest between them. That is the owner's loop, but the owner should see the numbers of the Day mode runs of steps 30 and 31 before he plays it, each beside its `break=full` twin (W10: setting out at once against waiting to the last minute), and open choice O3 (stopping a fight day early) belongs beside them. The first difference in a hash of an ordinary job here would mean that something touches a creature before the last snapshot (section 6, fact 2).

**Needs.** Steps 22, 24 and 26 to 32.

**Block 4: the day off by the rules (steps 34 to 42)**

### 34. Armor, gear and the Heal skill (`day-gear-care`)

> **Built 2027-01-02,** whole, as a light step. The runs are in `docs/TESTING.md` 3.2: no old hash of a single fight and no fight of a campaign moved. ITM-458 is closed, ITM-095, ITM-557 and CHR-190 are narrowed. Where it differs from the text below, and what the later steps need:
>
> - *Where:* `DonArmorRules`, `_Core/GameManager.WornItems.cs` (`ChangeWornItem`, `ArmorTask`, `ChangeArmorTogether`, `FreeHelpers`), `Campaign/HealSkillRules.cs`. The data are `ItemData.DonGroup` (`ItemBuilder.Dons`) and `DonnedHastily`. The screen has "Change armor", several members at once, and "Treat a disease"; the inventory window asks how an armor goes on.
> - *Plate's removal* is tested against its longest time and rolled only then. *A helper* is chosen by the game and serves two (`CampTask.HelperServes`).
> - *The time of a change* is the old armor off and the new one on. In the skirmish the same rules run and nothing limits the time.
> - **For step 35:** who passed is in `CharacterController.LongTermCareDay`, the day of the clock on which the eight hours began; that day's bed rest and the night after it heal double (R28). It is not cleared, only compared. The night must end the harm of haste too (`ItemData.DonnedHastily` of the worn armor): the full rest does it in `EndItemSpells`, and whatever takes its place has to.
> - **For step 38:** `ProcessDiseaseEffectsDaily` reads `ActiveDisease.Treated` and `HealCheck` and clears the first at each save; nothing in the game calls that method yet, so until then a treatment is kept and changes nothing. Call it once a day, or the one-treatment-a-save rule counts wrong.
> - **For step 41:** care is `RunTask(HealSkillRules.CareTask(gm, healer, patients), TimeReason.Care)`; `CareRefusal(clock)` says why not. It has no button yet.
> - **First aid** outside a fight still rolls and never takes 10 (CHR-270): left out because it changes the dice of campaign fights; for a step with the full set.
> - **For step 42:** treating a disease is offered on a morning only, for the screen of the day off opens before anybody has slept; add it to the day's entries after a night. The day off changes armor in the inventory.
> - **FOR THE MERGE** (steps 43 to 49 are built beside these): shared places touched are `GameManager.CampEntries` (two entries before "gear"), `CampPicker`, `CampUI.Pick` (an action that returns null was only written down), `CampFrameTests.TestEntries` (the list of entries), `ItemDatabase.RegisterGoods` (a new argument `uses`), `StoreInventory`, `ItemID` 6023, and the counts in `KNOWN_ISSUES.md`, `ARCHITECTURE.md` (94 partials) and `TESTING.md` (273 suites). IDs used: UI-080, CHR-270.
> - *Open for the owner:* changing armor and gear with the mouse in a break.

**Goal.** Changing armor costs its time and needs its helper; other worn gear costs a round. The Heal skill gets its remaining uses.

**Rule.** PHB p.123, Table 7-7:

| Armor | On | Off |
|---|---|---|
| Shield | a move action | a move action |
| Padded, leather, hide, studded leather, chain shirt | 1 minute | 1 minute |
| Breastplate, scale, chainmail, banded, splint | 4 minutes | 1 minute |
| Half-plate, full plate | 4 minutes **with a helper** | 1d4+1 minutes |

The table also has hasty times, at the price of an armor bonus and check penalty 1 worse each: 5 rounds for the first group, 1 minute for the second, 4 minutes for half-plate and full plate. **They are built in this step.** The first plan left them out because nobody needed haste in a break that always lasted two hours; since the party may set out early (W10), a minute saved can keep a spell running. A wearer of half-plate or full plate without anybody to help can put it on hastily only, as the table's note says; he is not refused. Help halves the times that the table marks; one helper serves one or two adjacent wearers. **Hide is medium armor in the 1-minute group**, so the armor category alone does not give the time. Heal skill: section 5 (PHB p.75-76, DMG p.293).

**Code today.** Outside a fight `Inventory.EquipFromInventory` (`Equipment/Inventory/Inventory.cs:287`) and `Unequip` (`:312`) are instant; `PreCombatInventoryUI` calls them at ten places. The catalog's `don-armor` entry is OutOfScope (`Combat/Actions/ActionCatalog.cs:457`), and in a fight armor stays locked (`EquipmentActionRules.WornSlotLockedReason`). No healer's kit exists (ITM-458).

**Change.**

- `Combat/Actions/DonArmorRules.cs`: `Group(ItemData)`, `Rounds(item, helped, hasty)`, `NeedsHelper(item)`, `HastyOnly(item, helped)`. **Hasty donning:** the player chooses it for each change of armor, and plate without a helper has no other way. Armor put on hastily has its armor bonus 1 lower and its armor check penalty 1 worse (one flag on the worn item, read where the armor's bonus and penalty are read) until it is put on again at the ordinary time; that it lasts until then is a reading for RULES_COVERAGE 4.1, since the table gives no end. The AI of the many-fights test never chooses haste. The group is data on the armor entry, by item id; a new `ItemData` field also goes into `ItemDatabase.CloneItem` and `ItemBuilder.CopyBaseProperties`.
- `don-armor` becomes a real entry, executor included, out of fights only. The inventory screens go through one method, `ChangeWornItem(actor, slot, item, helper)`, that asks the rules and hands a long task to `CampTasks` (step 30). Several members changing at once cost the longest time (R21); a helper is busy. The time counts against the break: an armor that does not fit in the time left is refused.
- Heal tasks: `HealSkillRules` with `LongTermCare` and `TreatDisease`. Taking 10 is allowed when nobody threatens. `RollSkillCheck` has no such mode, and Appraise wants it too (ITM-557): add `CharacterStats.TakeTen(skill)`. Steps 35 and 38 read the results.
- **Long-term care is a task of the day, not of the night.** It is eight hours of the healer's day (light work, PHB p.75-76): on a day off, or on the rest of a fight day while eight hours are left before 22:00 (after a day of three fights, not after four). It doubles the natural healing of the night that follows, and of the same day's bed rest (R28). `HealSkillRules.LongTermCare(healer, patients)` returns who passed; step 35 reads it, step 41 offers it.
- **Treating a disease** needs a patient who has rested eight hours: offered in the morning and on the day off, not in the break.
- Caltrops and spike growth wounds: left out. Whether the lasting speed penalty exists at all is not confirmed.

**Must not change.** Equipping in a fight. A new character's starting kit stays instant.

**Tests.** `DonArmorRulesTests`: every armor id in the database has a group; full plate alone is offered hastily only, takes 4 minutes and leaves the armor bonus and the check penalty 1 worse each; chainmail put on hastily takes 1 minute instead of 4; armor put on again at the ordinary time has its full values; two in plate cannot help each other at the same time; the clock moves by the longest; four minutes of plate with three minutes left are refused; care after a day of four fights is refused.

**Docs.** RULES_COVERAGE ch.7, `MAGIC_ITEMS.md`.

**Issues.** Narrows ITM-095 (its between-fights half is done). ITM-458 can come along (item, store row, +2, ten uses).

**Risks.** Light and other supplies stay out of this plan.

### 35. A night's rest (`day-rest`)

> **Built 2027-01-02,** whole, as a light step. The runs are in `docs/TESTING.md` 3.2: no old hash moved. CORE-035, CRE-292 and CORE-015 are narrowed. Where it differs from the text below, and what the later steps need:
>
> - *Where:* `Campaign/RestRules.cs`. `Night(gm, request)` takes the GameManager in place of the living and the clock (it asks `gm.Campaign` for both and writes the log) and returns a `RestGain` by member; whoever died in the night is not in it. `Heal` and `AfterHours` are its two halves, for a caller that passes the time itself.
> - *`WaitForSomebody` rests too:* at a dawn after eight hours or more it gives a night's healing, after a whole day that of a day in bed, hit points included, with the care of the day before; `RecoveryRules.HealAbilitiesAtDawn` is gone. Nothing else in play calls the night yet.
> - *Negative levels* count against what heals by the hour as well (nonlethal damage, the ring of regeneration): `CharacterStats.NaturalHealingLevel`. The ring's wearer has its hourly healing in place of the night's (DMG p.232).
> - *Care is tending:* `HealSkillRules.CareTask` marks a patient whom nobody had tended as helped (`CharacterController.Stabilize`) when its check succeeds. `RestRules.Heal` asks `RecoveryRules.IsUntended` and not `Tended`, so one who was cared for and fell anew later that day is untended again.
> - **For step 36:** `RestGain.CanPrepareArcane` says who has had the eight hours, not whether he can act or what he has cast in them.
> - **For steps 41 and 42:** `RestRequest.Tonight(campaign)` is the ordinary night with whoever had care that day; set `Kind[member] = RestKind.BedRest` for whoever has been in bed since the dawn before it, and call `Night` at 22:00. The request is not checked: that a member in bed did no work and tended nobody is the day plan's to see to. The days are the caller's to pass.
> - **For steps 41 and 57:** an hour that the whole party waits in a break is rest as well (M13) and would turn exhaustion into fatigue; `WaitInCamp` does not call `RestRules.AfterHours` yet, and no step names it.
> - **For step 57:** the night ends the harm of armor put on in haste, but for plate without a helper (`GameManager.FreeHelperOf`) and for stone, and counts `Campaign.RestsTaken`, as the full rest does in `EndItemSpells` and `MakePartyFresh`. It touches no spell, slot, daily use, curse or dead member.
> - **FOR THE MERGE** (steps 43 to 49 are built beside these): shared places touched are `GameManager.UpdateAllStatsUI` (internal now), `CampaignScenarios.All`, `static-suites.json`, `scenario-baseline.txt`, and the suite count in `TESTING.md` (274). No issue ID is used.

**Goal.** The party sleeps in town. Each member gets what the book gives for a night, or for a whole day in bed.

**Rule.** Section 5: natural healing, long-term care, fatigue. Never above the maximum; drain never returns.

**Code today.** `CharacterStats.ApplyCompleteRest(hours)` (CS:2237) has no caller outside `FatigueExhaustionTests`.

**Change.** `Campaign/RestRules.cs`:

```csharp
RestRequest { IReadOnlyDictionary<CampaignMember, RestKind> Kind; ISet<CampaignMember> Tended; }   // RestKind: Night | BedRest
RestResult Night(IReadOnlyList<CampaignMember> living, RestRequest request, CampaignClock clock)    // 22:00 to 6:00
  // per member: HealedHp, HealedAbility, CanPrepareArcane
```

- Hour by hour: `clock.Advance(one hour)`, which makes everything hourly happen by itself (step 29). Nothing disturbs a night in town. Armor comes off for the night without cost.
- Healing = Hit Dice, minus negative levels, since the level counts in a calculation (DMG p.293), times 1, 2 or 4. The total stops at the maximum. Natural healing touches lethal damage only; nonlethal has its own hourly rate.
- **Bed rest is a choice for each member and each day off.** One day in bed is 24 hours, from dawn to dawn, and excludes work, study and care for others. It replaces, not adds to, that night's healing (R9).
- `Tended` holds the members whose care passed (step 34); the healer herself is never in it.
- Untended stable characters get no natural healing (step 31).
- Ability damage: 1 point for each damaged ability, doubled as hit points are. A curse's penalty is no ability damage since step 28 and never heals here.
- Fatigue and exhaustion follow the hours rested: fatigue ends after eight, exhaustion becomes fatigue after the first (PHB p.308).
- `ApplyCompleteRest` is replaced by calls for each part and its test rewritten.
- The quality of the lodging has no effect on any of it (PHB p.129); step 55 takes the money.
- `Campaign.RestsTaken` counts finished rests.

**The check table of the step,** by level L, without care (with care in brackets):

| | First night | Day off up and about, night | Day off in bed | Shortest day off in all |
|---|---|---|---|---|
| Hit points | L (2L) | L (2L) | 2L (4L) | 2L up and about, 3L in bed (4L, 6L) |
| Each damaged score | 1 (2) | 1 (2) | 2 (4) | 2 or 3 (4 or 6) |

The first night's bracket needs care on the rest of the fight day, which only a day of three fights leaves time for (step 34).

**Not built, because it cannot arise while the night is not played:** interrupted nights, watches, sleeping in armor (PHB p.122, CHR-168), the short trance of the elves. RULES_COVERAGE names them.

Readings: R9, R10, R28.

**Must not change.** Fights. The stand-in of step 33, which still runs in play on the day off until step 57. CMB-009 (fatigue on fatigue in the live path) is not needed here, since nothing in this step fatigues a fatigued creature; it stays in the list of rules fixes, and so this step moves no hash.

**Tests.** `RestRulesTests`: the table above over kind, care, level and negative level; bed rest per member in one party; a tended and an untended member; a member without a place; a 5th-level fighter gets 5, or 10 in bed; a rest changes the hourly things exactly once an hour. Campaign test in CarryOn mode: evening, night, day, night in the `DayOff` hook, then the next fight day; once with the shortest day off and once with seven days.

**Docs.** `PARTY_MANAGEMENT.md` 2.1, RULES_COVERAGE 4.1.

**Issues.** Narrows CORE-035 (its ability half is done), CRE-292 (bed rest), CORE-015.

**Risks.** Healing ability damage twice (the old daily step must be gone, step 29). The last column counts the two nights of the owner's decision (W12).

**Needs.** Steps 14, 29, 31 and 34.

### 36. Preparing spells takes time (`day-prepare`)

**Goal.** Spells come back by each class's own rule, in a session with a length. Open slots can be filled later; spent ones stay spent until the next day.

**Rule.**

| Class | Needs | Session |
|---|---|---|
| Wizard | 8 hours of rest (PHB p.178); nights in town are never disturbed | 1 hour for all, less for a part, at least 15 minutes |
| Sorcerer, bard | The same rest (PHB p.179) | 15 minutes |
| Cleric, druid, adept (later paladin, ranger) | No rest. A fixed hour each day; kept from it, as soon as possible (PHB p.179-180) | 1 hour, shorter for a part as for a wizard |

Only the first session of a day may drop yesterday's spells for others. Later sessions fill open slots only. A slot emptied by casting, or by dropping a spell after the main session, waits for the next day (PHB p.178).

**Code today.** `SpellPreparationUI.OnSlotChanged` works on the slot directly, any number of times. **`SpellSlot.Prepare` (:149), `PrepareWithMetamagic` (:164) and `Clear` (:140) all set `IsUsed = false`:** choosing a spell in the hub refills a spent slot for nothing. The automatic rest hid this; since step 33 it would be an endless supply of spells, which is why the break offers no preparation until this step. `RestoreAllSlots` (SC:4039) renews every class at once. `AutoPrepareClass` (SC:1357 ff.) writes slots as well. `ApplyPendingLevelUp` calls `RefreshSpellSlots` at once (CS, end of the method). Creation has a mode of its own, which stays free.

**Change.**

1. `PreparationSession` (new, `Spell/Components/Preparation/`): `Open(component, class, clock)` decides main or later; `CanFill(slot)`, `Fill(slot, spell, metamagic)`, `Drop(slot)`, `AutoFill()`, `Minutes`, `Commit()`. The slot rule stays `SlotRefusal` (SC:1552); the session only adds whether this slot may be touched now.
2. `SpellSlot`: `Prepare`, `PrepareWithMetamagic` and `Clear` no longer touch `IsUsed`; a new `Renew()` does. Dropping a spell outside the main session marks the slot used and empty. Creation, creation's level-ups and the harness call `Renew` and `Prepare`. **Grep every caller first.** Direct ones: `PreparationPlan.cs:117`, SC (1471, 1476, 1644, 1662, 1686, 1853, 1905, 1916 in the public `ClearPreparedSpells`, 1929), `SpellPreparationUI.cs` (688, 835, 1673-1699, 1784), the F12 panel, `GameManager.TestConfigs.cs:1801`, and several test and scenario files.
3. A main session renews that class's slots. Unused prepared spells stay. **The 8-hour rule is not built:** spells cast in the last eight hours before the session count against the new day (PHB p.178-180), but the sessions begin at 6:00, the night begins at 22:00 and nobody acts in it, so such a cast cannot arise. RULES_COVERAGE records it. The first thing that would need it is a scouting trip at night (later work); see section 11.3.
4. `RestoreAllSlots` stays for `MakePartyFresh` and tests only.
5. Slot maximums are rebuilt at the session, not only at level-up: a new headband, or a drained score, counts from then on (CHR-214). `RefreshSpellSlots` drops metamagic and imbue locks when it rebuilds (SPL-013), so **SPL-013 must be fixed first**, here.
6. **A level gained in the field** adds its new slots as used, for prepared and spontaneous classes alike, until the next main session (R5). A level taken in character creation gives full slots. The policy of step 7 stops preparing at a level-up and prepares in the next session instead.
7. Time: minutes = 60 x slots filled / slots of the class, at least 15. A session is a long task of step 30: members prepare side by side and the clock moves by the longest (R21). In the break it is refused if it does not fit in the time left.
8. **Main sessions run at 6:00 of every dawn**, days off included. The last list is offered; the player changes it or takes it. Every divine caster prays at dawn (R7): fights begin at 8:00 and end before dusk, so prayer is never missed or late. `CampaignMember.PrayerHour` (step 13) stays for later, with no screen. The shortest day off has two dawns, so a cleric's spells of the first can go into healing.
9. The UI opens a session instead of a component, shows "main" or "open slots only", spent slots greyed, and the time it will cost. In a campaign it opens from the break panel and the day off; from this step on the break shows its Prepare entry (step 32). The skirmish hub keeps free preparation, through `Renew`.
10. **Open slots are the main case of the fight day.** Leaving a slot open at dawn and filling it in the break is the one way the choice of spells can react within a fight day. So the main session lets the player leave a slot open on purpose and tells him so.
11. A readable list for tests and NPCs: `PreparationPlan` (exists, batch 15) fills a session by policy.

Readings: R2, R5, R7, R8.

**Paladins and rangers (SPL-039) stay out.** They get no slots because `InitPartialCaster` (SC:710) builds only `PartialCasterData`. It matters from 4th level; a good filler between blocks.

**Must not change.** How an NPC's spells are prepared at spawn (batch 15's golden tests); creation and Quick Start.

**Tests.** `PreparationSessionTests`: every rule above, each class, multiclass. A wizard leaves one 1st-level slot open, fills it in the first break for at least 15 minutes and casts it in the second fight; a session of an hour is refused with 40 minutes left; a slot spent in the first fight cannot be filled in the break. Two dawns in the shortest day off give two main sessions, a day off of seven days gives eight. **A spent slot cannot be refilled through any public method:** a sweep over the component's methods, a ring of wizardry put on and off, a level-up. `SpellRoutingGoldenTests` and `MulticlassCastingTests` stay green. The golden record of step 3 may change only in its slots, and only where a level counts as gained in the field; name each line.

**Hashes.** None of the old ones. Campaign legs after a level-up move (point 6). From this step on the campaign test means something in CarryOn mode.

**Docs.** `SPELLS_AND_METAMAGIC.md`, `PARTY_MANAGEMENT.md` 2.2, `UI.md`.

**Issues.** Closes SPL-013, CHR-214 and the spell part of CORE-015. CHR-191's half about damaged scores is decided here: a rebuild at a session reads the score of that moment, which is what PHB p.180 describes.

**Needs.** Steps 32 and 35.

**Risks.** The largest rules step of the block. Split it if needed: first the session and the slot states, then time and UI. R8 changes how the game feels: point it out to the owner.

### 37. Daily powers by the day (`day-powers`)

**Goal.** Each per-day use returns when the day turns, not when a fight ends. One list holds them all.

**Rule.** Uses per day by their pages (section 5). When a day starts is silent: R1, R2.

**Code today: every counter.**

| Counter | Where | Reset today |
|---|---|---|
| Rages | `CharacterStats.RagesUsedToday` (CS:1439) | Rest |
| Once per encounter | `RagedThisEncounter` | Rest and `StartCombat`: keep only the second |
| Turn or rebuke undead; the elemental and plant turnings share it | `TurnUndeadAttemptsUsedToday` (CS:1465) | Rest |
| Strength, Destruction, Death, Sun, Travel, Luck | `*DomainUsesToday` (CS:1469-1488) | Rest |
| Smite evil, lay on hands | `RefreshPaladinDailyUses` (CS:1002) | Rest |
| Template smite | `TemplateSmiteUsed` (CS:3420) | Rest |
| Stunning Fist | `StunningFistUsesRemaining` (CS:3218), -1 = count anew | Rest |
| Bardic music, and who resisted today | `BardicMusicData.RefreshUses` (:402) | Rest. **It also ends every song:** split it |
| Wild shape | `WildShapeUsesToday` (CS:864), inside `RefreshForRest`, **which also turns her back:** split it | Rest |
| Spell-like abilities | `SpellLikeAbilityState.ResetForRest` (`SpellLikeAbility.cs:166`), after `GrantSpellLikeAbilities` | Rest. Some are **per hour** (`PerHour`, mephits), so hourly on the clock |
| Breath per day | `_breathWeaponUsesToday` (CC:706) | Never but on a new creature. No party member has one; add it for parity |
| Paladin's remove disease per week | `RemoveDiseasePerWeek` (CS:1055) | No counter and no action (CHR-083). Not here |
| Monk's wholeness of body | Not built (part of CHR-104) | Not here |
| Rings: daily, weekly, X-ray | `RingUseTracker` (:158), seven rests are a week | Rest. X-ray's limit is per rest |
| Ring of spell turning, djinni flag | `ProcessRingOnRest` (`RingActivationManager.cs:837`) | Rest |
| Ring of the Ram | `RingChargesPerDay` | 1d10 a rest; the DMG's ring does not recharge (ITM-064): fix here |
| Wondrous items per day | `ResetSingleItem` | Rest, equipped, slotless and carried |
| Wondrous per week and month | `OnWeeklyReset`, `OnMonthlyReset` (`WondrousItemActivation.cs:304`, `:324`) | **No caller:** a weekly item works once for ever |
| Rods per day and week | `RodDatabase.ResetDailyUses`, `ResetWeeklyUses` | Tests only |
| Specific weapons and armor (frost brand, oathbow, lion's shield, banded mail of luck and others, 14 files) | `SpecificItemBehavior.OnLongRest` | **No caller at all.** They do not enter play today (ITM-025), but a later magic items batch brings them in |
| Aura and fear immunities of 24 hours | `AIService.ClearAuraSaveImmunities`, `FrightfulPresenceLedger` | At some fight ends and per slot. Leave per fight: the creature they name is gone |

**Change.** `Campaign/DailyUses.cs` with `Renew(creature)`, `RenewHourly(creature)`, `RenewWeekly(creature)`, called by `TimePassage` at the dawn and hour events. A week: R20; `Campaign.LastDawn` keeps a dawn from being handled twice. `RingUseTracker` loses its rest counter (trap 5 ends here). The stash gets the item part too. `MakePartyFresh` calls the same `Renew`, so the list exists once.

**Must not change.** A spawned NPC starts with full uses (`NPCSetup.cs:976` and the grant of spell-like abilities).

**Tests.** `DailyUsesTests`: spend everything, a fight ends, nothing returns; dawn passes, everything per day returns; seven dawns, the weekly ones do. A day off of the shortest kind passes two dawns and one of seven days passes eight; nothing renews twice for one dawn. A reflection test over fields named `*Today`, `*UsesRemaining`, `*ThisWeek`: each must be in the list or on an exception list with a reason.

**Docs.** `PARTY_MANAGEMENT.md` 2.2, `MAGIC_ITEMS.md`, RULES_COVERAGE 4.1.

**Issues.** Closes ITM-064; narrows CHR-020 and ITM-018. File: weekly and monthly wondrous uses never return (closed here); specific items' `OnLongRest` has no caller (check against ITM-025 first).

**Risks.** Low.

### 38. Disease by the day (`day-disease`)

**Goal.** A disease does its incubation, its daily save and its damage as time passes, and ends by saves or by a cure.

**Rule.** DMG p.292-293 (section 5). Ability points return meanwhile.

**Code today.** `ExposeToDisease` (CC:5602) and `ProcessDiseaseEffectsDaily` (CC:6199) are complete enough to build on. Faults that show as soon as it runs: the first damage comes a day late and only on a failed save; the exposure's own DC is lost; two successes for every disease; no check for immunity gained since; a second copy of the same disease can be caught (CRE-272, CRE-276, CRE-294, CRE-437).

**Change.** `ActiveDisease` gets `SaveDC`, `NextCheckRound` (exact clock time, R22), `SavesNeeded` (0 = never), and an incubation unit. `TimePassage` processes every check whose time has come, in order. The first check deals damage with no save. Treating the disease, a task of the morning or the day off (step 34), passes the healer's result. A carrier exposed again still rolls, and a failure adds nothing (R16). Contagion uses the same record. The extra saves (blindness, drain) come last; cut them first.

**Out.** Mummy rot as a curse that blocks healing (CRE-401) changes spells in fights and stays with the other rules fixes.

**Must not change.** The save on exposure in a fight, and its dice.

**Hashes.** The DC and first-damage changes act outside fights. Jobs where one victim catches the same disease twice lose a log line: a few dire rat seeds at most.

**Tests.** `DiseaseDailyTests` with forced dice: each disease in the database against DMG Table 8-2; filth fever with and without a healer; devil chills three saves; immunity put on later. Harness: two fight days with a day off of three days between them, and once with the shortest. Several daily checks then fall into one advance and must be worked off one by one.

**Docs.** `CREATURES.md`, RULES_COVERAGE.

**Issues.** Closes CORE-035, CRE-276 (the later saves), CRE-294 (unless the extra saves are cut), CRE-437; narrows CRE-272.

**Risks.** Ability damage at 0 with a day-long jump: process check by check, never in bulk.

### 39. Negative levels last a day (`day-negative-levels`)

**Goal.** A negative level stays through the night and the next fights. After 24 hours each one gets its own save, and a failure takes a real level.

**Rule.** DMG p.293, PHB p.226 (section 5). The DC is in the attacker's entry.

**Code today.** Stacks of the condition `EnergyDrained` with only a source name (CS:2033, `ApplyNegativeLevels` at CC:5444). **The save DC is already in the monster data and nothing reads it:** `NaturalAttackDefinition.EnergyDrainRemovalDC` (CS:111; the wight 14, and others). Two faults become serious once negative levels last: one that changes the hit point state costs 10 to 20 hit points instead of 5 (CRE-463), and the wrong slot is lost, or none (CRE-295).

**Change.**

1. **First, as its own commit:** CRE-463 (`RefreshNegativeLevelState`, CS:2136: store the new count before lowering the hit points). It changes fights: the jobs with wights, wraiths, vampires, spectres and Enervation move, and only those.
2. `StatusEffect.Drain` (null for any other condition): `SaveDC`, `GainedRound`, `EndsRound` (Enervation), `CanCostLevel`, `KillerKind`. Set by `ApplyNegativeLevels(count, source, dc)`; the attack passes the entry's DC, or 10 + half the Hit Dice + Charisma when it has none.
3. `TimePassage`: at 24 hours one Fortitude save each through `SaveRollRules.Roll`, in the order gained (R17); success removes it, failure removes it and calls `LevelLossRules.LoseLevel` (step 40; until then it logs and keeps the negative level).
4. Demon armor's penalty (`DemonArmorBehavior.cs:46`) stays while the armor is worn and never saves.
5. At a main preparation, one slot less at the highest level for each. CRE-295's in-fight half stays with the other rules fixes: it moves hashes.

**Must not change.** What a negative level does inside a fight, apart from point 1.

**Tests.** `NegativeLevelDayTests`: 23 h 59 min and 24 h; two with different DCs; Enervation without a save; Restoration in between. With the owner's day the 24 hours fall on the day off by themselves: a drain at 10:00 on a fight day is saved against at 10:00 on the day off, once with the shortest day off and once in the middle of seven days.

**Docs.** RULES_COVERAGE 4.1.

**Issues.** Closes CRE-463 and SPL-234; narrows CORE-036 (half done) and CRE-295 (the slot lost at the next preparation).

**Risks.** `ConditionService` mirrors conditions in its own list; check that `Drain` survives its sync. Steps 39 and 40 belong together.

### 40. Losing a level (`day-level-loss`)

**Goal.** A character can lose a level for real and is afterwards what the book says a lower-level character is. Built once, for energy drain now and for coming back from the dead in step 50.

**Rule.** DMG p.293, p.296 (section 5). From 5th to 4th the XP becomes 8,000; from 2nd to 1st, 500.

**Code today.** Nothing removes a level. `ApplyPendingLevelUp` (CS:5066) records class, die, Constitution bonus and total in `HitPointGainsByClassLevel` (CS:327), one entry for each level **gained by the level-up path**. A ready-made 3rd-level hero has no entries for levels 1 to 3. Ability increases, feats, skill ranks and spells learned are recorded nowhere.

**Change.**

- `LevelRecord` (class, hit points, ability raised, feats, ranks by skill, spells learned) in a list on `CharacterStats`. Since step 6 the choices of a level-up go through one class, so the record is written there: `LevelUpRules.ApplyClass`, `ApplyAbility`, `ApplyFeats`, `ApplySkills`, `ApplySpells`. `ClassHitPointEntry` stays; the record points at it.
- `LevelLossRules.LoseLevel(creature, reason)`: last record undone; with none, the book's fallback. It returns a result, lost or `BelowFirst`, and **never kills the character itself**: the caller decides what "below 1st" means. For energy drain it is death (DMG p.293); for a raise it is 2 points of Constitution instead of a level (PHB p.171, 268), which step 50 builds. The reasons are `Drain` and `Death`; for `Death` no lost record is kept for Restoration. The hit points for an unrecorded level: R18. Then class level, `HitDice`, `Level`, `PendingLevelUps`, `InvalidateClassLevelCache`, spontaneous and prepared slots, turn attempts, smites, familiar, feats whose prerequisites are gone (suspended, PHB p.87).
- XP: the midpoint between the new level's minimum and the next. Step 50 pays held XP after it.
- Since step 18 every hero of a campaign is levelled by the real path, so every level has a record; the fallback (R18) is left for test parties and the skirmish. A recruit's levels are gained through `LevelUpRules` too (step 48).
- Restoration gives back a level lost to drain within its time (PHB p.272), never one lost to death: keep the lost record with a clock time. Restoration can be bought from step 53 on, a day after it is ordered, so the save at 24 hours usually comes first; giving back a lost level is worth keeping. It is the second item of the cut line.
- The Resurrection handler's stand-in (`GameManager_Spells_Phase2.cs:620`) and Wish's (`WishExecutor.cs:584`) call `LoseLevel`.
- Only class levels. A monster's racial Hit Dice are refused with a log line: no monster outlives its fight.

**Must not change.** What a level-up gives (the golden record stays equal).

**Tests.** `LevelLossTests`: for each class, level a character from 1 to 5 by the real path, lose one, and compare every derived number with one that stopped at 4; the same with no records; XP by the two examples. This comparison is the whole value of the step.

**Docs.** `docs/architecture/characters-and-creatures.md`, recipe "Add a level-up step": write it to the record.

**Issues.** Closes CORE-036.

**Risks.** High. State hangs on the level in many places, and CHR-012 (hit points do not follow Constitution) is underneath it. The fallback alone is a way out only in need: with lasting death and hired raises, losing a level is ordinary play. Steps 50 to 53 rest on it.

### 41. The day plan (`frame-day-plan`)

**Goal.** Rules for a day off without a screen: each member has an entry for each part of the day, and the clock carries them out together.

**Rule.** 8 hours of sleep or rest heal 1 hit point per level, a whole day and night in bed twice that (PHB p.146). Long-term care is 8 hours of light work for up to six patients (PHB p.75). Item creation and work take 8 hours (DMG p.282-283, PHB p.70, 80); Gather Information an evening (PHB p.74).

**The parts** (R10, R3), from dawn at 6:00 and the first fight at 8:00:

| Part | Hours | Fight day | Each day off |
|---|---|---|---|
| Work | 8:00-16:00 | the fights | yes |
| Evening | 16:00-22:00 (on the fight day: from the last fight on, R25) | yes | yes |
| Night | 22:00-6:00 | yes | yes |
| Dawn | 6:00-8:00: main sessions (step 36), daily powers (step 37), then the free morning hour | yes | yes |

One day off therefore holds two nights: a wounded 1st-level hero gets 1 hit point from the first and 1, or 2 in bed all day, from the second; twice that where long-term care reaches (the table of step 35).

**Code today.** Nothing.

**Change.** `Campaign/Day/`:

```csharp
[Flags] public enum DayPart { Work = 1, Evening = 2, Night = 4 }
public interface IDayActivity {
    string Id { get; }
    DayPart Parts { get; }             // where it can stand
    bool WholeDay { get; }             // bed rest
    string Refusal(DayOffContext ctx, CampaignMember who);           // null: allowed
    void Run(DayOffContext ctx, IReadOnlyList<DayAssignment> group); // at the end of the part
}
public sealed class DayAssignment { public CampaignMember Who; public DayPart Part; public IDayActivity What; public object Choice; }
public static class DayActivities { /* the registry: one line per activity */ }
public static class DayOffRunner { public static DayPartReport RunPart(DayOffContext ctx, DayPart part); }
```

- `RunPart` checks the plan, moves the clock hour by hour once for all, then runs each activity. Hourly and daily things happen by themselves (steps 29, 37).
- **Entries of this step:** sleep (night, the default), bed rest (whole day), tend the wounded (work; on a fight day also from the last fight on, if eight hours are left before the night, step 34), free time (the default), shopping (no part, R26). Preparing spells is not an entry: it is the morning's session of step 36.
- Later work adds one line and one class each: craft and income, asking around, the scouting trip. **Lodging and hired spells are not activities:** lodging is a standing choice of each member that is paid at dawn (step 55), and a hired spell is an order that comes due by the clock (step 53); neither takes a part of anybody's day.
- Members without a place (step 46) have a row like everyone else, on fight days too.
- `DayOffContext.DaysAllowed`: 1, or 7 when the party's level was 3 at the roll. After each morning: another day, or on to the fights. The held fights never change (R29).
- Work that needs several days in a row reads `DaysInARow` for its member.
- Rules take a `CampaignMember` with its controller and never ask who plays it.

**Must not change.** `RestRules` (step 35): they do the healing, this step only calls them.

**Tests.** `Tests/Campaign/DayPlanTests.cs`: hit points after one day off by level, with bed rest, with care, both, equal to the table of step 35; the healer who tends all day is not in bed; the clock moves 8 hours for four members, not 32; exactly two dawns; an eighth day is refused; a plan with one member in two places is refused; a dummy activity registered by the test appears without any other change.

**Docs.** `PARTY_MANAGEMENT.md` (new part "The day off"), RULES_COVERAGE 4.1 (R10, R26, R36), `DEVELOPMENT_RECIPES.md` ("Add a day-off activity").

**Issues.** None closed; CORE-015 closes at step 57.

**Risks.** Healing twice: once by the hour, once by the part. Only `RestRules` heals.

**Needs.** Steps 14, 29, 34 (care), 35 (rest, a kind and a tended flag for each member) and 36 (the morning).

### 42. The day off as a screen (`frame-day-off`)

**Goal.** The player plans and lives the day off. It replaces the stand-in of step 24.

**Rule.** As step 41.

**Code today.** Step 24's stand-in inside `CampUI`.

**Change.**

- `UI/Encounter/DayOffUI.cs`, a panel inside `CampUI` (kind `DayOff`): a row per member, a column per part, a list of activities in each cell with refusals greyed and explained. Above: day and hour, purse, days left. Below: the other entries (inventory, store, crafting and what steps 32, 34 and 36 added).
- "Live this part" runs `RunPart` and shows its report. The next part can then be planned anew, so an evening's news can change the next day.
- On a morning: "Another day" (while days are left) and "To the fights".
- **What the player sees until step 57:** the stand-in of step 33 has already restored everybody when the screen opens, so nights, beds and care show their numbers and give nothing. It moves into the runner here: it no longer passes the time, because the parts do (decision M4; open choice O11 would end the free healing already at this step).
- The next day's fights are rolled when the screen opens, after the last level-up, before any choice.
- A line for each coming fight shows its `PartyIntel`: empty now.
- The numbers with real rests come from the campaign test in CarryOn mode. `DayPolicy` of the test plans: bed rest for whoever is under half, the best healer tends, everyone else is free.

**Must not change.** The rolled day. Skirmish.

**Tests.** `DayOffUiTests`: rows, columns, refusals, the buttons by level and day. `campaign/owner-day` with real days off. By hand: one day off with the mouse.

**Docs.** `UI.md`, `PARTY_MANAGEMENT.md` 1.

**Issues.** None.

**Risks.** The largest screen of the group. Keep every rule in step 41.

**Needs.** Step 41 and steps 32, 35 and 36; and it must stand before step 57.

**Block 5: death and the town (steps 43 to 56)**

### 43. The store by the rules (`town-store`)

**Goal.** The store sells what a metropolis sells and pays what the book says. It is open between the fights and on the day off.

**Rule.** DMG p.137 (limit, cash), PHB p.112 (half price; trade goods in full), PHB p.67 (a wrong estimate does not change the worth), DMG p.98 (buying in a city is quick).

**Code today.** `InitializeStore` (Inv:49) lists everything; an entry has id, category, price (Inv:12-16). Ten test items come from `Equipment/Wondrous/WondrousItemDatabase.cs:268-277`, marked `WondrousItemType == "test"` (`WondrousItemFactory.cs:1063`, :1075), and crafting offers them too (`Crafting/CraftableItemRegistry.cs:170`). `ResolveBaseValue` (Inv:498-509) returns the estimate and `StoreSelling.SellValue` halves it; `EconomyService.GetSellValue` (:217) does the same a second time. `Add` writes a price into a database template when it has none (Inv:381).

**Change.**
- `TownRules { GpLimit = 100000; bool IsForSale(int priceGp); }`, one record for the one town. `InitializeStore` skips what is dearer. The cash limit is recorded in the doc and not coded: nothing in levels 1 to 8 reaches it.
- `StoreInventory.IsTestItem(item)` filters the store and the crafting registry. The items stay in the database, because tests use them.
- `ItemData.IsTradeGood`, set by `ConvertGem` and `ConvertArtObject` (`TreasureGenerator/TreasureItemConverter.cs`) and on the focus diamond and the platinum rings. New field: also in `ItemDatabase.CloneItem(string)` and `ItemBuilder.CopyBaseProperties`. **`IsTreasureItem` is the wrong test:** rolled mundane and magic items carry it too (:329, :424) and sell at half.
- One `StoreSelling.SellValue(item, listed)` for both callers: a trade good brings `TrueValueGp`, or its price, in full.
- The sell list shows the estimate until the sale, then the true sum: "sold for 500 gp; you had guessed 700". The unit value is also part of the row key (`BuildStackKey`) and the row's price: both must use the estimate for display, or the list gives the true worth away.
- `ShowStore` is called from the panels of steps 32 and 42 (its start button is hidden there since step 23). It costs no time (R26, DMG p.98).
- `Add` stops writing to templates: the price is kept in the entry.

**Must not change.** Prices of what stays; wand proration; one rounding per lot.

**Hashes.** None: nothing in a fight reads the store. The treasure is converted after the trace closes.

**Tests.** `StoreSellingRulesTests` extended: a 500 gp gem guessed at 200 or 700 sells for 500 and its row shows the guess; a rolled magic item still sells at half; the bought diamond sells back for 1,000. New `TownStoreTests`: no entry above 100,000 gp, no test item in store or crafting, templates unchanged after `InitializeStore`.

**Docs.** `PARTY_MANAGEMENT.md` 2.4, `items-and-economy.md`, RULES_COVERAGE.

**Issues.** Closes ITM-082, ITM-014, ITM-495 (with the cash limit recorded).

**Risks.** `BasePriceGp` of an enhanced copy may depend on the template write; compare the whole price list before and after.

### 44. Scrolls and wands at their full price (`town-scroll-price`)

**Goal.** A scroll or wand costs its spell's costly component too, in the store, in treasure and in crafting.

**Rule.** DMG p.285, Table 7-33: base price plus component cost for each charge, plus 5 gp per XP. The maker pays half the base price and 1/25 in XP, and the component in full (DMG p.283, 287-288).

**Code today.** `ScrollFactory.CalculateScrollPrice` (:133), `WandFactory.CalculateWandPrice` (:117), `CraftingCostCalculator.ScrollMarketPrice` and `WandMarketPrice` (:63, :115). `SpellComponentRequirements.TotalConsumedGpCost` (`Spell/Casting/SpellComponentSystem.cs:72`) has the number and no price code reads it.

**Change.** `ItemPriceRules.ComponentCost(spellId)`, and prices split in base and component: `ScrollPrice(spell, level, cl)`, `WandPrice(...)` with 50 components. The factories, the crafting calculator, the registry and the workshop texts call it. Days and XP stay on the base price.

**Must not change.** Prices of spells without costly components.

**Hashes.** None expected. **To confirm:** that no enemy's gear is chosen by scroll or wand price.

**Tests.** `CraftingSystemTests` keeps its rows; new rows: stoneskin scroll 950, restoration scroll 800, resurrection scroll 12,275, restoration wand 26,000.

**Docs.** `items-and-economy.md`. **Issues.** Closes ITM-223's price half; a focus the maker must own stays open. ITM-224 (treasure generator) narrowed if it calls the same function.

**Risks.** Low.

**Where.** Any time after step 16, **before step 51**: without it a scroll of raise dead would stand in the store at 1,125 gp instead of 6,125.

### 45. The list of the dead (`dead-list`)

**Goal.** Every dead member has an entry that says when and how it died and what can still bring it back. The player sees the days left for each spell.

**Rule.** Time limits and bars: PHB p.235, 268, 270, 272. Held XP: DMG p.41. R39, R43.

**Code today.** Step 33 fills `Fallen { DiedAt, Cause, HeldXp, Level }` through `Campaign.EnterFallen` and takes the place away. The cause is a text, and exact only where it was easy (CRE-467). Death effects kill in their own code: `SlayByDeathEffect` (`GameManager.MonsterTriggers.cs:388`), the Death domain's touch (`Spell/Domain/GameManager_DomainPowers.cs:375`), Death Knell (`GameManager_Spells_D.cs:361`), Circle of Death (`GameManager_Spells_Phase1.cs:292`), the slaying arrow (`SlayingArrowBehavior.cs:49`), the nine lives stealer (`NineLivesStealerBehavior.cs:87`). Disintegrate (Ph2:114) leaves dust. Plane Shift is modelled as death (Ph2:814, SPL-131). Five more sites were found in the re-anchoring: a poison's or disease's Death effect (CC:6325), a vorpal beheading (CC:9971), a failed save against a coup de grace (CC:17615), the mace of smiting on a construct (`MaceOfSmitingBehavior.cs:66`) and an elemental destroyed by turning (`GameManager_DomainPowers.cs:999`). Two more kill through `TakeDamage`, with damage sized to the hit points left, and would be recorded as `HitPoints` if nobody named them: Dismissal (`GameManager_Spells_D.cs:167`), which stands for being sent to the home plane and so is `LeftThePlane` like Plane Shift, and undead destroyed by turning (`Combat/Actions/Executors/GameManager.ClassAbilityActions.cs:117`), which gets the same kind as the elemental. Both keep their `TakeDamage` call; only the kind is set before it. The step decides each one's kind from its page.

**Change.**

```csharp
public enum DeathKind { HitPoints, ConstitutionZero, NegativeLevels, DeathEffect, Disintegrated, LeftThePlane }
public sealed class Fallen {                    // replaces the four fields of step 13
    public long DiedAt; public DeathKind Kind; public string CauseText;
    public int HeldXp, LevelAtDeath;
    public long EstateCp;                       // R39, counted once
    public List<RoundSpan> Preserved;           // Gentle Repose: from, to
    public string RecruitId;                    // step 48
}
public static class DeadRules {                 // pure
    public static long RoundsDead(Fallen f, long now);          // now - DiedAt - the union of Preserved
    public static long LimitRounds(string spellId, int casterLevel);   // raise dead, reincarnate, resurrection
    public static string Refusal(CharacterStats dead, Fallen f, string spellId, int casterLevel, long atTime);  // null = can be done
    public static long RoundsLeft(Fallen f, string spellId, int casterLevel, long now);
}
```

- `CharacterStats.DeathKind`, set **before** the hit points drop (fact D1) by a helper all the sites above call: `DeathEffects.Slay(target, kind, text)` (the two `TakeDamage` sites only set the kind). Constitution 0 (CC:6439) and negative levels (`EnforceNegativeLevelDeathThreshold`, CS:2152) set theirs. Cleared on return and in `ResetForNewCreature`. It is recorded for every creature, not only for the party.
- Overlapping castings of Gentle Repose count once: spans are merged. A casting after the limit has passed is allowed and does not help. A span may end in the future.
- `Campaign.EnterFallen(member)` stays the one writer. It is called at the end of the minute after a fight and, from here on, for a death at any other time (disease, a failed save on the day off). It ends all tracked spells (R43) through each effect's own end (step 27), reads the level, counts the estate, and only then allows "Take gear".
- The estate: backpack and worn items through step 43's sell value.
- **Where the player sees it.** The break panel and the day-off screen get a part "The dead" (it takes the place of the grey card of step 33): name, day and cause, held XP, and one row for each of the three spells: "Raise dead, caster level 9: 6 days 4 hours left", "not possible: killed by a death effect". The caster level shown is the best one at hand, a member's or the town's.
- **Until step 57** the stand-in still revives the dead on the day off, so in play an entry lives for one fight day at most. The campaign test in CarryOn mode keeps them. Nothing has to be reconstructed later, because every entry is made by this step's code.

**Must not change.** Who dies and when; every line in a fight's log.

**Hashes.** None. The helper must keep the order of assignment, sync and `OnDeath` at each site. `NineLivesStealer` and the arrow set -100: keep it.

**Tests.** `DeadRulesTests`: 9 days to the round at caster level 9; reincarnate 7 days at every caster level; two overlapping reposes; one cast on day 8, one after the limit; the death effect bars two spells and not the third. `DeathKindTests`: each site records its kind, forced once each. An estate is the same before and after stripping. Campaign job: a hero dies in leg 1; two days later the entry shows two days less.

**Docs.** `PARTY_MANAGEMENT.md` 2.1, `UI.md`, recipe "Add a monster ability" (a death effect goes through the helper).

**Issues.** Closes CRE-467. File: Plane Shift on a party member counts as death (part of SPL-131): the entry says the character left the plane and no raise spell applies.

**Risks.** A death site nobody listed. Lint: every write of -10 or less to `CurrentHP` in game code is on a list (15 found by text search, all named above; two more, CS:1973 and `ArmorOfRageBehavior.cs:151`, only stop the total at -10, and `Mathf.Max(-10, ...)` damage paths need none). The lint also lists every `TakeDamage(` whose argument is built from `CurrentHP +`, directly or through a local (`lethalDamage` at the turning site): the two named above at HEAD.

### 46. Members off the field (`roster-bench`)

**Goal.** A member keeps its own object for life, whether it stands in one of the four places or not. Nothing changes for a party of four.

**Rule.** None.

**Code today.** Fact D9. A place that gets another character is emptied with `ResetPCSlotForNewCharacter` (Setup:800), which destroys the old character's components (CC:5795 onwards). **So a character cannot be moved between objects; the objects must move between places.** The enemy pool already makes objects at run time (`CreateNPCPoolSlot`, Setup:36), with the random state saved around it.

**Change.** `GameManager.Roster.cs`:

```csharp
CharacterController CreateMemberObject(string name);          // SpriteRenderer, CharacterController, player team; Random.state saved
void AssignPlaces(IReadOnlyList<CampaignMember> four);        // refuses while a fight runs
```

- `AssignPlaces` sets `PC1` to `PC4`, rewrites the **same** `PCs` list in place (others may hold it), `CampaignMember.Slot`, start squares, panels, icons (`SetPCIcon`) and the active flags through `SetPCActiveState` (Cfg:1902). Members without a place are inactive, hold no square and get `ReadyForNextFight` (step 26).
- `PCs` always has four entries. With fewer than four fighters the free places hold **spare empty objects**, not null and not a dead member: `Harn:62`, `End:485` and `Cfg:1889` expect objects. The dead leave their place here, which replaces the "hidden slot" of step 33.
- **Links of those off the field.** `ResetCharacterSlotForSpawn` clears links in `PCs`, `NPCs` and summons only (Setup:745). Add every campaign member, or a bard at home keeps a link to a reused goblin.
- `ResetPCSlotForNewCharacter` is then called only for an object that really gets a new character: creation after a total defeat, test presets, the harness.
- `BeginSession` (step 17), and the harness after a campaign job, destroy the extra objects and put the four original ones back: `ScenarioRunner`'s clean check counts inactive controllers too (:1481, :1873).
- `RestoreStandardPartyLayout` (Cfg:1889) shows the current line-up (since step 33 it asks `Fighters()`).
- A list "who asks for the party": fights and XP use `PCs`; time, rest, lodging, inventory, store and the screens between fights use the campaign's living members. The step sorts every reader of `PCs` in GM, Loot and UI by hand once.

**Must not change.** Object names and the order of the four in a normal party: the trace names slots.

**Tests.** `RosterTests` (Play): five members; the fifth takes place 2 and gives it back, and a full dump of the character (the one of step 3) is equal; a spell of hours runs down off the field (step 29's amendment); a reused enemy object leaves no link; a new campaign leaves no extra object. Full set and campaign baseline equal.

**Docs.** `docs/ARCHITECTURE.md`, CLAUDE.md trap on slots, `PARTY_MANAGEMENT.md` 2.6.

**Issues.** Narrows CORE-004: a preset can now put the party aside and bring it back.

**Risks.** High for hidden references: anything that stored `PC2` at the start. `GetComponent` caches are safe, because components stay with their object.

### 47. Four for a fight day (`roster-lineup`)

**Goal.** With more than four living members the player chooses four on the morning of a fight day. Only they fight and earn XP.

**Rule.** DMG p.37: XP goes to those who took part. Four is the owner's ruling. R54, R55.

**Code today.** `GetPartyForXP` (Loot:244) takes active members of `PCs`: right as soon as step 46 keeps the others inactive.

**Change.**
- `PartyLineup { List<string> MemberIds; long ChosenFor; }` on `CampaignState` is the one record of who is chosen; `CampaignMember.Slot` follows from it; `LineupRules.Refusal(ids)`: one to four, living, none twice.
- The choice opens when the day's first fight is started and more than four are alive. The default is the last line-up. **It stands for the whole fight day.** One exception: when a chosen member is dead or cannot act, a member from town may take the place in a break. The party is in town then (store open, DMG p.98). A member who cannot act and is not replaced stays behind (step 31).
- The order of the four is the order of the start squares (GM:1951-1957), so the choice also sets who stands at which end (ENC-061, half).
- Those in town can cast on, tend and trade with the others in the break. During the fights' hours they rest or do nothing; the day-off screen gives them a row of their own (step 41).
- Party level for the encounter table: the average of the four chosen, not of the whole roster. Before the choice is made (the day's fights are rolled ahead, step 22) the living of the last line-up count.
- **The four fall while others are in town (the owner's decision W13: the campaign goes on).** The day ends at once and its remaining fights are dropped. All four are entered in the list of the dead at that moment, those who were down but alive included, since nobody is there to help them; their bodies and gear come back to town as after any other fight (R55). Then the day off begins. The campaign ends only when nobody alive is left in town.

**Must not change.** With four or fewer living members nothing opens.

**Tests.** `PartyLineupTests`: refusals; the default; the swap in a break. XP: five members, four fight, the fifth gets nothing and the divisor is four; one of the four dies, the divisor stays four and his share is held (R6). Defeat: with one member in town the campaign goes on and the list has four entries; with none it ends. Harness: the policy keeps the last line-up; a campaign job with five members and a change between days.

**Docs.** `PARTY_MANAGEMENT.md` 2.6, `UI.md`, `ENCOUNTERS.md`. **Issues.** Narrows ENC-061.

**Risks.** Low once step 46 holds. A bench healer with full spells makes the break stronger than the book's four-member party; an owner's matter if it feels wrong.

### 48. A recruit (`recruit-make`)

**Goal.** For each dead member the party can take in one new character, one level below, made like any other. The dead stay on the list.

**Rule.** DMG p.42, p.199 (XP of that level's start). The owner's rulings: a recruit for each death, one level lower, whether or not a raise could be paid (W4, R37). A recruit for a 1st-level death is 1st level (R56). R38.

**Code today.** `CharacterCreationUI` makes four or nothing: `TotalPCs = 4` (:24), "next hero" at :2378 and :2848, `CreatedCharacters` by index, `ReopenForNewParty` (:3513). `SetupCreatedCharacters` (GM:1942) loops over the four slots and holds the whole build of a character in one loop body (GM:1971-2189). A custom character is built at 1st level and gets level-ups queued up to `TargetLevel` (GM:1983-1990, :2143). A ready-made one cannot go below its `CharacterLevel` of 3 (`CharacterCreationData.cs:25`; GM:1980).

**Change.**
1. Cut the loop body out as `BuildCharacter(CharacterController target, CharacterCreationData data, int place)`. `SetupCreatedCharacters` calls it. PURE; its own commit.
2. `CharacterCreationUI.OpenForOne(int level, string defaultName, Action<CharacterCreationData> done, Action cancel)`: the number of heroes becomes a field, 1 here. `OnConfirmClass` reads the level (since step 18 `StartingLevel`; here the recruit's own). Quick Start's party size and Play Now are hidden in this mode; one ready-made character can be picked.
3. `RecruitRules`: `LevelFor(Fallen f)` = max(1, `LevelAtDeath` - 1); `Refusal(f, now)`: a recruit was already taken for this death, or the dead one was raised meanwhile; the purse is not asked (W4); `StartingXp(level)` = `ExperienceCalculator.GetXPForLevel`.
4. **Both prices side by side (R37).** `RaisePrice.CheapestCp(fallen, now)` is the price of the cheapest raise that could bring this character back: of raise dead, reincarnate and resurrection those that `DeadRules.Refusal` (step 45) still allows and that the party can really get at that moment, each at what it would cost the purse (a hired spell at the town's price, a scroll from the store, a member's own casting at its material). It refuses nothing and is only shown: beside the recruit stands "a raise costs 1,280 gp and the party has 1,900", or "no spell can bring this character back any more". Until steps 50 to 53 exist no raise can be had, so the list is empty and the line says so; each of those steps adds its line here.
5. The flow: order between the fights or on the day off; create at once; the level-ups run through the usual windows (steps 6, 7), with full spell slots since these are creation levels (step 36, point 6); the member object of step 46 is made; it enters the living members **at the next dawn** (R38).
6. The recruit takes the free place. If the dead one returns later, there are five and step 47 asks.
7. No undo after the last confirm. Before that, cancel leaves nothing behind.

**Must not change.** The four-hero creation, step by step.

**Tests.** `RecruitTests`: death at 5 gives 4th level, 6,000 XP; at 2 gives 1st; at 1 gives 1st. One recruit for each death. A recruit is offered at any purse; the price shown beside him is the cheapest way back on the price list set by the test (reincarnate at 1,280 gp), and "no way back" when time has closed every way. For each class: a recruit of 4th level equals a hero levelled from 1 to 4 (step 3's dump). Cancel leaves no object. A cleric recruit has slots at once. Campaign policy: recruits when somebody died, and a 20-day run never ends for want of heroes unless all fall in one fight.

**Docs.** `PARTY_MANAGEMENT.md` 2.6, `UI.md`. **Issues.** Closes CHR-196. File: Quick Start offers 5 and 6 characters and drops them without a word (loop bound GM:1971; fixed for Quick Start in step 17).

**Risks.** The creation window keeps state between uses (`ResetForNewCharacter`); open it twice in one session. Ready-made characters exist at 1st and 3rd level only (step 1): for another level the ready-made one starts at 1st and is levelled by the same windows.

### 49. The recruit's gear (`recruit-gear`)

**Goal.** A 1st-level recruit gets full starting gear. A higher one gets the table's wealth less the estate, spent within the DMG's limits.

**Rule.** DMG p.42, 135, 199; PHB p.111; the owner's ruling for 1st level. R39, R40, R41.

**Code today.** Every new character gets its class kit (`SetupStartingEquipment`, GM:2251) and the component kit (GM:2266), at any level. No allowance exists (ITM-529). The store spends from the one purse and buys into the stash (`StoreUI.cs:2047-2075`).

**Change.**

```csharp
public sealed class GearAllowance {
    public long TotalCp, SpentCp, SpentOnConsumablesCp;
    public string Refusal(ItemData item, int priceGp);   // over what is left; over half the total; over a quarter for consumables
}
long RecruitRules.AllowanceCp(int level, long estateCp, long partyWealthCp, long tableWealthCp);
```

- 1st level: package or rolled gold, by the code of steps 19 and 20. No limits, no estate: nothing is taken off for what the dead character leaves (owner).
- 2nd and up: `Table 5-1 x factor - estate`, never below 0. The factor is party wealth / table wealth when it is off by more than 20%, else 1. Then the class kit is **not** given; it lies in the basket as a suggestion at list price and can be removed. A free outfit has no item today (ITM-492).
- `StoreUI.ShowStore` gets a buyer (`IStorePurse`: the purse or an allowance) and a target (stash or this character's pack). Refusals name the limit.
- "Total" for the half and the quarter is the wealth **before** the estate is taken off: the rule speaks of the character's total wealth.
- Consumables: potions, scrolls, wands, ammunition, alchemical items.
- Leaving the store puts the rest into the purse (R40; the owner's decision W14).

**Example.** A 5th-level hero dies with gear that would sell for 1,500 gp. The recruit is 4th: 5,400 - 1,500 = 3,900 gp to spend, no item above 2,700 gp, consumables up to 1,350 gp.

**Must not change.** The store for the party.

**Tests.** `GearAllowanceTests`: the example; the DMG's own two cases (99,000 gp for a party 50% above the table; 1,700 gp after a 1,000 gp sale); an estate above the table gives 0; the limits at the exact borders; party 19% and 21% off. The estate counts once, whatever was sold before.

**Docs.** `PARTY_MANAGEMENT.md` 2.4, RULES_COVERAGE. **Issues.** Narrows ITM-529 (partly used wands stay open), ITM-489.

**Risks.** The kit as a suggestion needs a price for each kit item; two extras of the old fighter's kit are not in his package (step 19).

### 50. Coming back: the rules (`dead-return`)

**Goal.** One rules class brings a dead creature back and says why not. Resurrection is its first user and works on the dead, outside a fight.

**Rule.** PHB p.171, 268, 272. R42, R44, R48.

**Code today.** Fact D5 (two gates). `ApplyResurrectionEffect` (Ph2:573) sets full hit points and a negative level as a stand-in, or 2 off `CON` but never below 1 (Ph2:628), where the book says the character cannot come back. `BaseCON`, hit points and sprite are untouched. Wish has a second copy (`Spell/Special/WishExecutor.cs:555-597`).

**Change.**

```csharp
public enum ReturnKind { RaiseDead, Reincarnate, Resurrection }
public static class RaiseRules {
    public static string Refusal(CharacterController dead, ReturnKind kind, int casterLevel, long atTime, bool willing);
    public static ReturnReport Return(CharacterController dead, ReturnKind kind, IDiceSource dice);
}
```

`Refusal`: is dead; `DeadRules.Refusal` (time, kind of death); creature type with the native exception; at 1 Hit Die, Constitution after the loss above 0, read without damage; willing.

`Return`, in this order:
1. (step 52: the new body.)
2. The loss: `LevelLossRules.LoseLevel(creature, Death)` (step 40), or at 1st level `BaseCON -= 2`, `CON -= 2`, and `AdjustMaxHP` by the change of the modifier, at least 1 hit point for the die. By hand, because of CHR-012.
3. Ability scores at 0: damage, then drain, lowered until the score is 1. Resurrection: all damage healed; drain stays.
4. Conditions: gone since death (fact D2). Raise dead puts the curses back from `CurseTracker` and leaves magical diseases; ordinary diseases and poison are cleared. Resurrection clears poison and disease; curses stay, because the spell does not name them.
5. Hit points: raise dead = Hit Dice, at most the maximum; resurrection = full. Nonlethal damage 0. Setting them clears `_hasProcessedDeath` by itself (CC:6723).
6. Spells: step 51. Slots of the lost level go with `LoseLevel`.
7. Held XP is paid after the loss. It can bring the level back.
8. `DeathKind`, `Fallen` cleared; sprite back to `AliveSprite` (fact D13); step 46 gives a free place or none. **The party keeps both** the raised character and the recruit who came for him (owner).

The casting side:
- `SpellData.TargetsDead` on the three spells and Gentle Repose. Both gates ask `target.Stats.IsDead != spell.TargetsDead`. A living target of such a spell is refused, which costs nothing, instead of fizzling.
- `SpellData.CastingTimeRounds` (step 30): 10 for raise dead, 100 for the two others. **A casting of more than one round is refused while a fight runs**, for PCs and NPCs, for these spells now; the others stay with SPL-167.
- The target outside a fight is the body: `RunOutOfFight` places it beside the caster, active, for the length of the casting. It holds no square of its own later.
- The AI never picks them: a `TargetsDead` spell is no candidate.
- Both old copies call `Return`. Wish's stays reachable only in a fight; it is 9th level and out of scope.

**Must not change.** Every other spell's refusal of dead targets. `SpellRoutingGoldenTests` mirrors the refusals (Core:762 region): change both together.

**Hashes.** None: no job casts these spells. Confirm that no job casts Resurrection from a staff.

**Tests.** `RaiseRulesTests`, Play: a 5th-level fighter returns at 4th with 8,000 XP and then gets 750 held XP; a wizard 1 with Constitution 3 returns with 1, one with 2 does not; Constitution drained to 0 returns as 1; a curse is still there and Remove Curse lifts it; a second death and return; the same for an NPC with class levels (parity). Refused casts cost no slot and no diamonds. Bull's Strength at death leaves no trace in the score after the return.

**Docs.** `docs/architecture/spells.md`, RULES_COVERAGE, `PARTY_MANAGEMENT.md` 2.1. **Issues.** Closes SPL-528. Narrows SPL-167, SPL-131. The stand-in in CORE-036 is gone since step 40.

**Risks.** Highest of the plan together with step 40: a character with leftover state. The test's dump compares "raised at level 4" with "levelled to 4".

### 51. Raise Dead and Gentle Repose (`dead-raise`)

**Goal.** Raise Dead exists and Gentle Repose works. A member with the slot, a scroll or later a hired caster can cast them.

**Rule.** PHB p.235, 268; DMG p.238 (scroll use). R45.

**Code today.** `raise_dead` is a name in `Character/Classes/NPC/AdeptSpellList.cs:117` only. Gentle Repose is a placeholder with target Self (`Spell/Database/SpellDatabase_G.cs:13-34`). Costly components are registered in `SpellComponentSystem.cs` (Resurrection at :342).

**Change.**
- `SpellNames.RAISE_DEAD`; the entry in `SpellDatabase_R.cs`: Clr 5, 10 rounds, touch, `TargetsDead`; components "V, S, M, DF", diamonds 5,000 gp; a handler line in `BuildSingleTargetHandlers` with its manifest row; `SpellEffectRouting` as `HealingResolvedByHandler`. The adept list picks it up by its id.
- Gentle Repose: target touch and dead, effect type Utility, no longer a placeholder. Its handler adds a span of caster-level days to `Fallen.Preserved`. No tracked effect: the subject has no turn and no controller time.
- Lost spells: for each unused prepared slot, and each unused spontaneous slot, one even chance; lost means `SpellSlot.Cast()`.
- **Scrolls** come by themselves from the factory, at the price of step 44: raise dead 6,125 gp. A caster below the scroll's level needs the usual check. Neither spell may become a potion (`IsEligibleForPotion`, `PotionFactory.cs:137`) or, for Gentle Repose, a wand that touches the living: add the `TargetsDead` test for potions.
- **Fact D8.** `PreferenceCandidates` leaves out `TargetsDead` spells: filling empty slots is a policy, and an enemy gains nothing from them. A player can still prepare them by hand.
- Take Gentle Repose out of the placeholder counts in the docs.

**Must not change.** What any NPC prepares: `NpcSpellLoadoutTests` and the batch 15 golden tests equal.

**Tests.** Cast by a cleric 9, from a scroll by a cleric 5 (with its check), and by an NPC. Gentle Repose by a cleric 3 on day 1 moves the limit by 3 days. 1,000 returns lose about half the spells, and used slots are never counted. `AdeptCastingTests` (:42) lists `raise_dead` as missing: change it. Store has one raise dead scroll at 6,125 gp.

**Docs.** `SPELLS_AND_METAMAGIC.md`, RULES_COVERAGE (spell counts). **Issues.** Narrows SPL-510, SPL-347. Closes nothing else; ITM-305 (staff of life) can now name raise dead.

**Risks.** Hash movement through fact D8. Run the caster soak before the commit.

**Needs.** Step 44, step 47 (the first raise after a recruit makes a fifth member) and step 50.

### 52. Reincarnate (`dead-reincarnate`)

**Goal.** Reincarnate brings a member back in a rolled body with that body's traits.

**Rule.** PHB p.270 and its table; MM pages of the forms. R46, R47.

The spell's table (fourteen forms, each with its range of the roll and its Strength, Dexterity and Constitution adjustments) is entered as data from that page by this step, which checks every line against the book first. Seven of the forms are PHB races the code has. Seven exist only as creatures today: bugbear, gnoll, goblin, kobold, lizardfolk, orc and troglodyte. A roll of 100 is rolled again (R47).

**Code today.** `RaceDatabase` has the seven PHB races and three subraces marked `IsMonsterSubrace`, which keeps them out of creation, Alter Self and Disguise Self (`RaceDatabase.cs:55`, :92). `RaceData` has no natural armor, natural attacks or stench; its senses, saves, skills and speed are there. The seven forms exist as creatures (`NPCDatabase_B.cs:133`, `_G.cs:300`, :342, `_K.cs:86`, `_L.cs:518`, `_O.cs:315`, `_T.cs:25`).

**Change.**
- Seven `RaceData` entries with `IsMonsterSubrace = true` (rename the flag `NotForCreation` if it reads badly). No creature entry names them as `RaceName`, so `ResolveNpcRace` gives them to nobody and no fight changes. New `RaceData` fields: `NaturalArmor`, `NaturalAttacks`, `Stench`. Values from the MM's "as characters" passages and stat blocks (p.29, 130, 133, 161, 169, 203, 246), each checked in the book.
- `ReincarnationRules.Roll(dice)` and `Apply(creature, race)`: takes the old race's three adjustments out of the final scores, puts the table's in (not the race entry's: they agree for all PHB races, but the spell's table is the rule), sets `Race`, base and current size, land speed, natural armor and attacks, stench, senses, the race's spell-like abilities (`RacialTraitRules.GrantSpellLikeAbilities`), favored class and the multiclass penalty. Hit points stay (R46).
- **Order:** body first, then the loss (point 2 of step 50): the 2 points come off the new Constitution. The refusal must therefore test the worst roll late: the body is rolled, and if the new Constitution would be 0 or less the spell fails. Its materials are spent.
- Gear is taken off into the pack: a halfling's armor does not fit an orc (as the books have it; in the game armor has no size of its own, ITM-071, and since step 23 the inventory window no longer tests it, so this step has to say what fits).
- The spell: Drd 4, 100 rounds, then 600 more until the body is ready; 1,000 gp. All ability damage, drain, poison, disease and bodily curses go ("all physical ills"); a curse of Bestow Curse stays unless it lowers a bodily score.
- The sheet shows the race; the token stays the class token.

**Must not change.** The seven names of `GetAllRaceNames` (`RacialTraitRulesTests.cs:159` pins them). What druids among the enemies prepare (step 51's rule).

**Tests.** `ReincarnateTests`: the table's borders (1, 2, 13, 14, 99, 100); a dwarf fighter 4 to an elf: scores by hand; a human wizard 1 to a kobold with Constitution 4: fails; elf sleep immunity comes and goes; a new body of another size takes its gear off; a second reincarnation returns to the right base scores.

**Docs.** `characters-and-creatures.md`, RULES_COVERAGE. **Issues.** Narrows SPL-344.

**Risks.** Race is read in many places; `WildShapeRules` sets `stats.Race = null` for a while (:507), but a dead druid has already changed back (CC:14762). Cut line: without the seven monster forms the table cannot be used, so the step stands or falls whole. If the owner overrules R47, the change is which scores `Apply` touches, or the forms' racial Hit Dice.

### 53. Hired spells: rules and orders (`town-spells`)

**Goal.** The party can order a spell in town for the book's price. A day later it is cast on the chosen member, living or dead, by the same cast core as any other.

**Rule.** PHB p.129, 132; DMG p.107, 139. R49, R50, R51.

**Code today.** Nothing (ITM-493). The core needs a caster that is a `CharacterController`.

**Change.**

```csharp
public static class SpellServiceRules {
    public static IReadOnlyList<ServiceOffer> Offers();                       // spell, class, level, lowest caster level, highest (13)
    public static long PriceCp(SpellData s, string castingClass, int casterLevel);
    public static string Refusal(ServiceOrder o, long now);
}
public sealed class ServiceOrder { string SpellId, CastingClass, TargetId; int CasterLevel; CastChoices Choices; long OrderedAt, DueAt, PaidCp; }
```

- **What is for sale.** No placeholder; an effect that works outside a fight (`SpellCampRules.IsUseful`, step 30) or on the dead; a spell level the town's casters reach. The list is built from data, so a spell appears when it is built. Today that means the cures, Restoration, Remove Curse, Disease, Blindness and Paralysis, Neutralize Poison, long buffs, and after step 51 and step 52 the raises. **Lesser Restoration is a placeholder** (`SpellDatabase_L.cs:15`), though the books make it the commonest purchase (60 gp): building it is later work; name it to the owner.
- **Price.** `SpellComponentRegistry` gives material (`TotalConsumedGpCost`), focus (a tenth, divine ones not) and XP. The cheapest class that has the spell is offered first. A higher caster level can be bought: for raise dead it is one more day for each level, for a remove spell a better check.
- **The caster.** `HiredCaster.Make(offer)`: a temporary creature with the class, caster level and a key score of 10 + spell level at least, one prepared slot with this spell, the material's price in its own purse (step 16) and the focus in its pack. Never in `PCs` or `NPCs`. The cast is `SpellCastRequest.ForCamp` through `RunOutOfFight`. So slots, components, saves and caster level checks follow the one path. Destroyed after, through the enemy pool's clean-up so that no link stays.
- **Ordering.** On the day off, and in the town time after the last fight of a day; not in the break and not in the morning hour. The result may well come due in a break.
- **Waiting.** Orders sit in `CampaignState.Orders`. The clock's `HourPassed` runs those that are due; one that falls due during a fight runs after `ReportFightTime`. The client goes to the caster: the target must be in town and not in a fight.
- **Time counts on.** For raise dead the 24 hours count against the limit, so an order is refused at once when the limit would be over at `DueAt`. If the target died, came back or left meanwhile: refused, all money back, one log line.
- Short buffs can be bought and are over before the next fight. The offer shows the duration.

**Must not change.** The clock never knows what an order is: it raises the hour, the service listens.

**Tests.** `SpellServiceTests`: the printed formula for common spells (10, 60, 150, 280, 380, 450 gp) and 1,280, 5,450, 10,910 gp; a cleric's and a bard's price of the same cure; an order for a raise on day 8 of 9 is taken, on day 9 refused at caster level 9 and taken at 10. An order due in a fight; a refund; no temporary creature left. Every offer is cast once on a wounded, poisoned, cursed member without an exception. Campaign policy: raises when it can pay, else recruits. `RaisePrice.CheapestCp` (step 48) now counts the town's casters.

**Docs.** `PARTY_MANAGEMENT.md` 2.4, `spells.md`. **Issues.** Closes ITM-493 with step 54.

**Risks.** A handler that reads its caster later, for instance as the anchor of a duration: a destroyed caster then stands in the effect. Effects of a hired spell get no anchor (step 29's boundary tick).

### 54. Hired spells: the screen (`town-spells-ui`)

**Goal.** The player finds the right spell in three clicks: who, what is wrong, which spell.

**Code today.** `StoreUI` is built around items (`StoreItemEntry`), so a service does not fit into it.

**Change.** `UI/Encounter/SpellServiceUI.cs`, in code, embeddable, opened from the day-off screen (step 42). Left the members and the dead; middle the offers that would do something for the selected one ("Restoration: negative levels, 380 gp"), then all others by class and level; right the caster level, price with its parts, "ready on day 5, 14:00", and Order. Below the open orders. From "The dead" (step 45) one button leads here with the raise preselected, and one to the recruit (step 48): the two ways stand side by side with their prices. Both buttons are on whatever the purse holds (W4); the price of the cheapest raise stands beside the recruit (step 48). `WaitingForCamp` covers its input.

**Must not change.** No rule in the window: it asks `SpellServiceRules`.

**Tests.** `SpellServiceUiTests`: offers by state, a refused order names its reason, the button is off without money. By hand, the owner's: look and clicks.

**Docs.** `UI.md`. **Issues.** ITM-493 closed.

**Risks.** The list is long; without "would help" first, nobody finds anything.

### 55. Lodging and meals (`town-lodging`)

**Goal.** Every living member pays for a bed and meals each day in town, at a quality the player chooses. Quality changes nothing else.

**Rule.** PHB p.129, 131; DMG p.304 for hunger. R52, R53.

**Code today.** Nothing.

**Change.**

```csharp
public enum Lodging { None, Poor, Common, Good }
public static class LodgingRules {
    public static int CostCp(Lodging q);             // 30, 80, 250
    public static List<LodgingBill> Settle(IReadOnlyList<CampaignMember> living, Purse purse);
}
```

- `CampaignMember.LodgingChoice` (default Common), `DaysWithoutMeal`. One control on the day-off screen sets all. It is a standing choice, not an activity of the day plan (step 41).
- Charged when the clock crosses dawn, for the day that ends, members in and out of the line-up alike. The first day starts at 7:00 and is charged at the first dawn. A week off is seven charges.
- One log line for the party: "Lodging and meals: 3 gp 2 sp". A step down is said once for each member.
- Too little money: R53. From the fourth day without a meal, once a day a Constitution check, DC 10 + 1 for each earlier check, 1d6 nonlethal damage on a failure, which nothing heals before the character eats, not even a cure spell; whoever has taken any is fatigued (DMG p.304).
- No effect on rest: `RestRules` never asks for the lodging.

**Must not change.** Healing and preparation.

**Tests.** `LodgingTests`: four at common 3 gp 2 sp; five days; a purse of 1 gp steps down; an empty purse, day 1 to 4; the dead cost nothing; a member in town while four fight pays.

**Docs.** `PARTY_MANAGEMENT.md` 2.4, 2.6. **Issues.** None to close.

**Risks.** None in the rules. Cut line: hunger can wait; then the log only says that nobody ate.

### 56. Regression of the town (`town-close`)

**Goal.** Prove that single fights did not change but where named, and that a campaign can go on through deaths. It is the gate for the switch of step 57: the free day off goes only when this run shows that a death has an answer.

**Runs.** Static edit and Play passes; `rules/*`, `smoke/*` at seeds 1-5; the three soaks, each its own batch, `perSession=10`; `group=pair` on `smoke/*`; `campaign/owner-day` in CarryOn mode, 20 seeds, 30 days, the policy extended by recruit, raise, line-up and lodging.

| Measure | Expectation |
|---|---|
| Money: found, spent, in the purse | the sum is exact to the copper (hard) |
| Extra member objects after a job | 0 (hard) |
| Members whose dump changes by being off the field for a fight | 0 but for time (hard) |
| Deaths, recruits, raises for each level | a finding for the owner |
| Level spread in the party | a finding; DMG p.42 warns from four levels on |

**Owner's hand check.** Let a hero die; look at the list; recruit; order a raise from loot money; choose four of five; one night at the inn. In play the stand-in still revives the dead on the day off, so for this check the hero must be recruited for in the same fight day.

**Docs.** `docs/TESTING.md` 3.2, CLAUDE.md "Current state" and code map, `KNOWN_ISSUES.md`.

**Block 6: the switch (steps 57 and 58)**

### 57. The free rest goes (`day-switch`)

**Goal.** The last free thing goes: the stand-in for the day off. From this commit on every hit point, slot, use and life of a campaign comes from a rule. The loop is playable as the owner defined it.

**Rule.** PHB p.145-146, 171, 177-180; DMG p.41-42.

**Code today.** Since step 33 `RunPostFight` calls `MakePartyFresh` in a campaign after the day's last fight only; step 42 lets the player live through the day off behind it. Everything it hands out for free has a rule by now:

| Given by the stand-in | Comes from | Step |
|---|---|---|
| Hit points, ability damage, fatigue | Nights, bed rest, care, spells | 34, 35, 41 |
| Spell slots | The main session at dawn | 36 |
| Daily and weekly uses | Dawn | 37 |
| Disease, negative levels, curses gone | Saves by the day, hired and own spells | 28, 38, 39, 53 |
| Life | A raise or a recruit | 48 to 53 |

**Change.**

1. **The switch.** In a campaign `RunPostFight` loses its rest stage; what stays is `EndBattlefield` and `ReadyForNextFight` (step 26), the reset and the chain. `PostFightContext.FullRest` is then true only in a skirmish. `MakePartyFresh` keeps two callers: the harness and the skirmish, which keeps its free rest after every fight. The campaign test's Fresh mode calls it through the harness.
2. The day-off screen loses the line about the stand-in.
3. **The end of a campaign.** A total defeat with nobody alive in town ends it, and so does the death of the last living member after a won fight (step 47, the owner's decision W13). The defeat screen leads to the start menu. There is no "disband" button: a death has a raise or a recruit as its answer.
4. `BeginSession` also clears the curses' penalties of step 28, beside the clock, the dead, the rings and the crafting days.
5. The false log line about recovered abilities (GM:1074) goes, or says what is true in a skirmish.

**Must not change.** Single fights. The skirmish. The harness between jobs.

**Tests.** Static: in a campaign no path calls `MakePartyFresh` (a search over its callers); in a skirmish it runs after each fight. Campaign test: the game's own loop and CarryOn mode give the same leg records, seeds 1-3. Hit points, slots and uses before and after a day off without any action differ only by nights, sessions and dawns. A hero who dies stays dead over the day off, stands in the list, and is there again after a hired raise. The full set and baseline B equal; `LevelUpGoldenTests` equal.

**Docs.** `PARTY_MANAGEMENT.md` section 1, 2.1 and 2.7; CLAUDE.md "Current state"; `README.md`; RULES_COVERAGE.

**Issues.** Closes CORE-015 and the false log line filed at step 8 (CORE-042).

**Risks.** Balance. 1st-level heroes have 4 to 15 hit points and three fights a day, and a night gives them one back. Give the owner the numbers of the Day and CarryOn runs before the game is played by hand. Never let this step land before steps 37, 42, 48 and 53: daily powers would never return, there would be no night's rest, and a death would have no answer.

**Needs.** Steps 34 to 42, 45 to 50, 53 and 56.

### 58. Final regression, and the owner's day (`day-regression`)

**Goal.** Prove that single fights did not change but where named, and measure how the owner's day plays.

**Rule.** DMG p.41, p.49; PHB p.146.

**Runs.** Section 10.

**Change (test code only).** `Tests/Scenarios/CampPolicy.cs`, the half between fights beside `CampaignPolicy`. It is also the seed of any later "auto" button. One rule for each stage:

| Stage | Policy |
|---|---|
| Break | Cure the worst wounded with spells, keeping one highest slot for the fight; then potions; fill open slots; one buff each if a slot is left, then set out. With `break=full`: wait to the last minute first, then the buff |
| Day off | Healers spend all slots at the first dawn; whoever is under three quarters of his hit points stays in bed; the healer tends if she is up; prepare at both dawns |
| Longer days off (level 3 up) | Another day while anybody is under nine tenths or has ability damage, at most seven |
| Death | Raise if the purse allows, else a recruit |

**The many-fights test.** `campaign/owner-day` and `campaign/owner-day-3` in CarryOn mode, from 1st and from 3rd level, 20 seeds each, five fight days each (15 fights at 1st level, more once the party reaches 3rd; 20 at 3rd). The campaign's stash starts empty, so no free potions decide the result. A start at 5th level stays an option of the job. Each job is run as it is and with `break=full`: setting out at once against waiting to the last minute (W10).

| Measure | Expectation | Kind |
|---|---|---|
| Share of fight days survived without a death, by party level | none; the owner's number | Finding |
| Total defeats, by level and fight of the day | none | Finding |
| Means left at the start of fights 1, 2, 3, 4 | about 100, 80, 60, 40% (derived from DMG p.49) | Finding |
| Fights per level gained | about 13 (DMG p.41); about four and a half fight days at levels 1 and 2 | Finding |
| Hit points at the next fight day after the shortest day off | not always full (PHB p.146) | Finding |
| Days off taken from level 3 | 1 to 7 | Finding |
| Fights a day: 3 while the party's level is 1 or 2, 4 from 3 | exact | **Hard** |
| What setting out early is worth: defeats and means left at each fight, the two runs side by side | none; the owner's number | Finding |
| Time between two fights of a day | at most two hours after the minute | **Hard** |
| Spawned foes equal the held list | always | **Hard** |
| Conditions, effects and links left from a dead enemy | 0 (step 28) | **Hard** |
| Durations longer after a fight than before it | 0 (step 29) | **Hard** |
| Hit points, slots or uses gained in a break without an action, except nonlethal healing and items that heal by the hour | 0 | **Hard** |
| Money: found, spent, in the purse | exact to the copper (step 56) | **Hard** |

The findings are no pass or fail: the AI plays the party, and the encounter level formula is not the DMG's yet (ENC-030 to ENC-032). `CampaignStats` (step 9) gets the columns it lacks, at the end.

**Owner's hand check.** One whole loop: make a 1st-level party, the morning, three fights with two breaks (buy something, change armor, buff and set out early once, wait once), a death, the day off (bed rest, a dawn's healing, a purchase, a raise or a recruit), the next morning.

**Docs.** `docs/TESTING.md` 3.2 and the campaign part; `KNOWN_ISSUES.md`; CLAUDE.md "Current state".

**Issues.** What the run finds.

**Risks.** Section 12.

## 9. Order, safe places to stop, cut line

```
Block 1   1 -> 3 -> 6 --------.
          1, 2 -> 4 -> 5 ------+-> 7 -> 9 -> 10, 11 -> 12 -> 13 -> 14 -> 15
                  2, 5 -> 8 ---------'
Block 2   15 -> 16 -> 17 -> 18 --------> 20 --.
          19 (any time after 1) --------'      |
          21 -> 22 ----------------------------+-> 24 -> 25
          17 -> 23 ----------------------------'
Block 3   25 -> 26 -> 27 -> 28 -> 29 -> 30 -> 31 -> 32 -> 33
Block 4   33 -> 34 -> 35 -> 36 -> 38 -> 39 -> 40 -> 41 -> 42      37: any time after 29
Block 5   42 -> 43 -> 44 -> 45 -> 46 -> 47 -> 48 -> 49 -> 50 -> 51 -> 52 -> 53 -> 54 -> 55 -> 56
Block 6   56 -> 57 -> 58
```

- Step 2 does not depend on step 1, and steps 10 and 11 do not depend on each other. Steps 18, 19, 21 and 23 do not depend on each other.
- Steps 26 to 31 need nothing from block 2 but the jobs of step 25. If the queue has to choose, they can go on while a question about the frame is open; the player sees nothing of them before step 32.
- Step 44 can stand anywhere between steps 16 and 51, step 55 anywhere after step 46.
- Steps 48 and 49 (recruits) do not need steps 50 to 54, and the other way round. Recruits come first, because a party of level 1 to 4 can hardly pay for a raise.
- Steps 39 and 40 belong together, and so do steps 46 and 47, and steps 50 and 51.

**Safe places to stop:**

| After step | State |
|---|---|
| 1 | Data and one test; nobody sees a change |
| 9 | Baseline A exists; nothing changed for the player |
| 12 | Baseline B; the level-up faults are fixed |
| 15 | Groundwork done and tested |
| 20 | A 1st-level campaign with honest kits, still on the old menu with the free rest |
| 25 | The loop has its shape: hidden fights, breaks, a stand-in day off. The free rest hides every cost |
| **33** | **The first point worth playing: real fight days with real breaks of up to two hours, and a free day off** |
| 42 | The day off can be planned, but its free restore still hides what nights and beds give |
| 44 | A store by the book. Useful without anything else |
| 49 | The dead can be replaced |
| 56 | Everything of the town works; only the free day off is left |
| 58 | Done: the loop is playable as defined |

**Do not stop for long** between steps 36 and 57: preparing then takes time that a free day off makes pointless. Not at all between steps 46 and 47 with a recruit already possible, or between steps 50 and 51. Steps 22 and 23 alone are harmless and useless.

**Never earlier than its guard:** step 33 not before steps 29 (time passes) and 31; step 44 before step 51; step 57 not before steps 37 (or daily powers never return), 42 (or there is no night's rest), 48 and 53 (or a death has no answer).

**Split if too long:** step 4 (legs, then windows); step 6 (class to skills, then spells and domains); step 36 (sessions and slot states, then time and UI); step 48 (the cut of the creation loop is its own commit already).

**Cut line, in drop order:**

1. The plain goods of step 19 (backpack, rations and the like).
2. The extra-effect saves of diseases (step 38). CRE-294 then stays open for them.
3. Hunger (step 55): the log then only says that nobody ate.
4. Buying a higher caster level (step 53).
5. The swap of a member during a break (step 47).
6. The 20% adjustment of a recruit's wealth (step 49).
7. The return of a drained level through Restoration (step 40).
8. The second commit of step 21 (rolling on after the third redirect).
9. Step 12's penalty rule (CHR-058). No ready-made party multiclasses. Baseline B is then recorded at the end of step 11.
10. Step 52, whole.

"Another day" up to seven (step 41) is the owner's own point and is not on this list. Neither is the long run A-long of step 9: it is needed to reach 3rd level.

**Never cut:** steps 2 to 4, because they are the only proof of steps 5 to 8; step 27 or 28 once step 29 is in; the sweep test of step 36; step 37 once step 57 is in; step 44 before step 51; the estate count at death (step 45); the refusal of long castings in a fight (step 50).

**Left out on purpose:** a "never rest" option for the soak in block 1 (it would measure frozen durations, not a day); CRE-401, CRE-295's in-fight half, CMB-009 and SPL-371 (rules fixes that change fights); swapping parts of a package (ITM-528).

## 10. The regressions

**The full set** is defined in section 6. Four points need more than the proof of their own step.

| | Midpoint (step 15) | End of the frame (inside step 25) | Town (step 56) | Final (step 58) |
|---|---|---|---|---|
| Static suites | Edit and Play passes | The same | The same | The same |
| Scenarios | `rules/*`, `smoke/*`, seeds 1-5 | The same | The same | The same |
| Soaks | The three, each its own batch, `perSession=10` | The same | The same | The same |
| Pairs | `group=pair` on `smoke/*` | - | `group=pair` on `smoke/*` | `group=pair` and `info=pair` on `smoke/*` |
| `campaign/dmg-dungeon`, Fresh | A1, A3, A-long | A1, A3, A-long | A1, A3, A-long | A1, A3, A-long; a leak check after 50 legs in one session |
| `campaign/owner-day` | - | Fresh, seeds 1-20 at 1st level and 1-10 at 3rd | CarryOn, 20 seeds, 30 days | CarryOn from 1st and from 3rd level, 20 seeds, five fight days each; the time one night takes (it should be instant) |
| AI | Decision time within batch 17's budget; legal-set counts unchanged | - | The same | The same |
| Expected | 0 Fail; every old hash equal to the launch baseline; campaign legs moved only at steps 10 to 13 | 0 Fail; moved old hashes placed at step 16 or 21; baseline B equal; the hard checks of step 25 at 0 | 0 Fail; every moved old hash placed at step 27, 28, 38 or 39, or at the wand commit after step 30; the three hard rows of step 56 | 0 Fail; no old hash moved since step 56; the hard rows of step 58 |
| Owner's hand check | One real fight, loot window, XP window, one level-up of the wizard, rest, next encounter. Then a defeat and New Party | One day with the mouse | Step 56 | Step 58: one whole loop |
| Records | `docs/TESTING.md` 3.2; CLAUDE.md "Current state" and code map | `docs/TESTING.md` 3.2 | The same | The same; issue counts; `docs/README.md` |

Between these points two runs are findings for the owner, not proofs: `campaign/owner-day` in Day mode after steps 29 and 31 (how a fight day plays before and after the party can help itself). The owner should have the second one before playing step 33.

**Launch.** The launch baseline is the row "Launch baseline of the gameplay loop" in `docs/TESTING.md` 3.2: the closing run of 2026-12-26 on ba54d0bc, still valid at 15a8ba42 because nothing under `Assets/` or `tools/` changed in between. "Old hashes" and "launch baseline" in this plan mean its runs, and the decision times are compared with its table.

## 11. Decisions of the merge

### 11.1 The order and the numbers

58 steps: 31 of the first plan, less one that was dropped (the record of what a cast costs the next day) and plus one because the switch was split in two; 12 of the frame; 15 of death and the town. They run from 1 to 58 without gaps, and a number always means this plan's numbering. Each kept its slug: `gl-` groundwork, `day-` the rules of the day, `frame-` the frame, `town-`, `dead-`, `roster-` and `recruit-` the town plan. The break panel changed its slug from `day-camp` to `day-break`, and the first half of the switch is `day-fallen`.

| # | Where the sources disagreed | Decision | Reason |
|---|---|---|---|
| M1 | The list of the dead: a step of its own, or part of the step that makes death last | Both, in two parts. Step 33 writes a small record (time, cause as text, level, held XP) through one method; step 45 widens record and method (kind of death, estate, Gentle Repose, the panel). The first plan's "grey card" and "hidden slot" are replaced by steps 45 and 46 | Until step 57 the day off revives the dead in play, so no entry outlives a fight day and nothing has to be reconstructed. One writer from the start |
| M2 | Party state: `ChosenToFight` on each member, a `PartyLineup` on the campaign, or only a slot; `CampaignMember.Controller` a link to a slot's object, or the member's own | `PartyLineup` (step 47) is the one record of who is chosen, `Slot` says who has a place, the controller is the member's own for life (step 46). `ChosenToFight` is dropped | Two records of one fact would drift apart. A character cannot move between objects, because emptying a slot destroys its components |
| M3 | The day: a `DayPlan` with stage and held fights created empty in step 13, or a `FightDay` of the frame | `FightDay` (step 22) and `LoopStage` (step 24), each added by the step that first fills it. Step 13 creates neither. The end of a break is one value, `FightDay.NextFightAt` | No empty types; and "day plan" is the name of the members' plan for the day off (step 41) |
| M4 | The free rest: one switch at the very end, or two halves; before or after the day-off screen | Two halves. Step 33: the rest leaves the fight day and stands in for the day off. Step 57: the stand-in goes. The day-off screen (step 42) comes before the second half, and from it on the stand-in no longer passes the time | The day off is what can carry the free rest for a while, so real fight days can be played 24 steps before the end. Without step 42 there would be no night's rest. Ending the free healing already at step 42 is open choice O11 |
| M5 | The many-fights test: the old job learns the game's day, or new jobs do | `campaign/dmg-dungeon` stays in Fresh mode, with a roll for each leg, and carries baselines A and B. Its days are labels, with the hooks `Break` and `DayOff`. `campaign/owner-day` and `-3` (step 25) play the real loop and carry the Day and CarryOn modes | A yardstick must not change with what it measures. The seeds of the day's list are apart from the legs' seeds, so a fight's dice never change tomorrow's list |
| M6 | Baseline A: one 3rd-level run and a long one, plus either a short plain chain at 1st level or full days | Three runs: A1 from 1st level, A3 from 3rd, A-long over 40 legs, all in labelled days | One shape for all; it costs nothing, since the label changes no fight |
| M7 | The day-off screen (frame) stands after the rest, or after the whole town | Before the town (steps 41, 42) | The town's windows hang on it, and the CarryOn test needs a day plan |
| M8 | One purse: right after the midpoint, after the kits, or in the town block | Right after the midpoint, step 16 | It moves old hashes, so it gets its own baseline before the steps that claim equal ones. The kits then have one pool to fill, and no campaign ever has heroes who cannot pay a component |
| M9 | Lodging, hired spells, long-term care: activities of the day plan, or things of their own | Care is an activity (eight hours of work). Lodging is a standing choice paid at dawn. A hired spell is an order that comes due by the clock | Only care takes somebody's time. A bed that filled the night's cell would compete with sleeping in it |
| M10 | Care on the rest of a fight day: allowed, or only on a day off | Allowed when eight hours are left before 22:00, so after three fights and not after four | The book asks for eight hours of light work and nothing else. R25 |
| M11 | Bed rest and healer: one kind for the party, or for each member | For each member: a kind and a tended flag (step 35); the day plan fills them | A party with one wounded member would else lie in bed together |
| M12 | The screen between fights was planned twice | Step 23 builds the shell, step 24 opens it, step 32 fills it with actions and the two buttons, "To the fight" and "Wait" | The chain needs a screen before there is anything to do on it |
| M13 | "Wait": to a chosen number of minutes, or to the last minute | It offers 10 minutes, an hour, or all but the last minute. Changed on 2026-12-28 with the owner's decision W10; before, only to one minute before the end | Since the party may set out early, a middle mark has a use: an hour of rest turns exhaustion into fatigue (PHB p.308) and heals nonlethal damage (PHB p.146), while a spell of hours is kept. The marks are the plan's choice; any set satisfies the decision. A break's length is checked as an upper limit |
| M14 | Morning: without a limit, or the hour before the first fight; the start at 8:00 or 7:00 | A campaign and every fight day open at 7:00, the first fight is at 8:00 | Day 1 then has the shape of all others, and a long spell cast in the morning has a known age |
| M15 | Whether the harness needs a hook that skips the break panel | No | It runs in the skirmish; campaign jobs answer through `IDayDecider` |
| M16 | Preparing spells in the break before step 36: offered, or closed | Closed from step 32 on | Choosing a spell refills a spent slot today |
| M17 | Crafting: an entry of every panel, or the day off only | The day off only | At least a day for each item (DMG p.283). It still takes no time on the clock (c8) |
| M18 | Party level: the living members, or the four chosen | The living, and from step 47 on the living of the last line-up | A healer at home should not decide which table the four meet. The day is rolled before the four are chosen |
| M19 | The recruit: when the party cannot pay for a raise, or always | Always, by the owner's decision of 2026-12-27 (W4). The test of the purse is not built; both prices are shown | The owner first allowed it for a party that cannot pay, then for every death |
| M20 | Total defeat: ends the campaign, or not while others live in town | It ends the campaign until step 47; from there on only when nobody alive is left in town (the owner's decision W13) | More than four members exist from step 46 on. R55 says what becomes of the four |
| M21 | Two regressions near the end | Both stay. Step 56 is the gate of the switch, step 58 the proof of the whole | If the town moves a fight, it should be found before the free day off goes |
| M22 | A casting time longer than a round | A field in the spell data, added in step 30 and used by step 50 | A sentence about it cannot be tested |
| M23 | Who earns XP: active slots, or a list | `PostFightContext.Fighters` from step 5 on | Members in town, left behind or dead then need no special case |
| M24 | The store by the rules: before the first point worth playing, or in the town block | In the town block | Its faults are old and known; the owner can play real fight days two steps earlier |

### 11.2 Decisions kept from the first plan

They are cited in the steps as "decision c1" and so on.

| # | Point | Decision | Reason |
|---|---|---|---|
| c1 | Two new folders | `Campaign/` for both | One home for everything outside a fight |
| c2 | The cleanup half was to include `StartNewTurn`, but claimed today's order | Three groups; the squares and `StartNewTurn` run last | `StartNewTurn` (CC:14853) reads the hit point state and refreshes action limits, so it must follow the restore as it does today |
| c3 | Two steps cut up the rest (steps 8 and 26) | Both steps stay. Step 8 makes the named parts and removes the pins; step 26 only groups them and fixes the curse record | Step 26 is small, but it is the first commit that changes behaviour and belongs after the midpoint |
| c4 | Whether a change after End:308 can move a hash | It moves nearly every one if it touches a creature | `Finalize` snapshots every creature into the hashed "end" event (Run:2024) after the victory call has returned |
| c5 | A policy that answers at once would run loot, level-ups and the rest before a leg's last snapshot, yet the step claimed equal hashes with and without windows | The campaign decider keeps the gate's callback until the leg is finalized | The same fact |
| c6 | Two algorithms for passing time: jump to the next end, or bring all counters down and tick once | Jump to the next end, repeated | The other ends everything at the same moment, in no order, and skips harm that comes each round |
| c7 | Hourly things were called both by the clock's event and by the rest | Only by the clock's event | Else every resting hour heals nonlethal damage twice |
| c8 | Crafting days were to move the clock | They do not, in this plan. Crafting is offered on the day off only (step 23) | Once durations follow the clock, a 10-day enhancement would pass 10 dawns and disease saves in one click, without rest. Crafting that takes its days is later work (CORE-035, ITM-017) |
| c9 | Whether the automatic rest moves the clock while it still runs | After a fight it does not. As the stand-in for the day off (step 33) it does pass the day off's time, else the date is wrong | Its restore ends the running effects first, so time and rest are not given twice; from step 42 on the parts of the day pass the time instead |
| c10 | The name `RunBetweenFights` for the harness stage and for the action runner between fights | `RunBetweenLegs` and `RunOutOfFight` | Two different things |
| c11 | The after-fight decider and the minute's decider | Both stay; the first hands over the second | The minute asks each round, the other once a stage |
| c12 | The level record was to be written in the windows' code | In `LevelUpRules` | Step 6 moves that code |
| c13 | The break panel must not open at the harness's boot, nor between two legs of an ordinary job | The harness runs in the skirmish; campaign jobs answer through `IDayDecider` | Step 4 waits for the encounter list too; step 24 gives campaign jobs their own wait |
| c14 | Hiding a fallen member's slot was to keep it out of the appraisal | The appraiser list gets its own test | Loot:72-81 takes every PC with stats, active or not |
| c15 | CHR-236 was given to two steps | Closed at step 28 | Conditions stay from there on |
| c16 | Grapple links that outlive a fight | `EndFightStates` releases them (28); the harness records and releases what is left | Neither the rest nor the encounter reset does (only `Harness_ResetWorld` and the new party) |
| c17 | How a wild shape ends by time | Nothing counts it today; step 29 adds the end | `WildShapeState.DurationRounds` is written and never read |
| c18 | **Curses that stay until lifted** (CRE-291) were in no step | Added to step 28 as its own commit | Bestow Curse is stored as ability damage (`GameManager_Spells_B.cs:145-175`), so the night's rest would heal it |
| c19 | CMB-009 was put in the rest step | Left out of this plan | Nothing fatigues a fatigued creature between fights any more; the fix moves fights (Ray of Exhaustion) and stays in the list of rules fixes |
| c20 | Whether CORE-002 closes in step 29 | Narrowed | The unpublished `CombatEndedEvent` is left |
| c21 | CHR-199: a step of its own or not | Taken in step 11 | A plain fault against PHB p.22; the XP column needs it |
| c22 | Where the level-up under running spells (CHR-195) is fixed | In step 33, with the lasting Constitution modifier | From then on spells run through every level-up |
| c23 | A new level's slots: filled at once by the test's policy, or at the next session | At once until step 36, then at the next main session | R5; the golden record names the lines that change |
| c24 | The round in which something happened (a cast, a drain, a death): fight start plus round number, or the clock | `Clock.Now` | The clock counts combat rounds since step 14 |
| c25 | Areas still on the map during the minute | Cleared at the start of the aftermath | The party steps out of them |

One more: time passes for running effects in **one** step, number 29 (it carries two slugs). It stands after steps 27 and 28 because it needs them: seven counters must first follow their spell, and a petrified hero must first stop having a duration.

### 11.3 Dropped, with the reason

| What | Why | Comes back with |
|---|---|---|
| The record of what a cast costs the next day (the 8-hour rule, PHB p.178-180), first `day-cast-record` | Sessions are at 6:00, the night starts at 22:00 and nobody acts in it, so the record would always be empty when it is read | A scouting trip at night. It would be a list of class, slot level and clock round on the spellcasting component, with one writer where a slot is marked used: `CastSpellFromSlot` (SC:2257), `SpendSpontaneous` (SC:2493), `SpontaneousCastFromSlot` (SC:2671), `SpontaneousCastFromSpecificSpell` (SC:2713), `CastWizardSpellWithMetamagic` (SC:3082). A refunded cast is taken out again; scrolls, wands and spell-like abilities do not count, a counterspell does. As many slots of a level then stay used at the main session as were cast from it in the last eight hours |
| Interrupted nights, sleeping in armor, the elves' trance | Nights are spent in town, undisturbed | A night outside the town |
| Prayer hours that can be set | Every divine caster prays at dawn | The same; the field exists (step 13) |
| A field for the party's place, with a level of depth | There is one town | A scouting trip |
| "Disband and start a new party" | A death has a raise or a recruit as its answer | - |

### 11.4 Open technical points

They are the builder's, not the owner's, except that the first would change a recorded reading.

1. **A late poison save that drops the last hero after the last foe has fallen.** Today that victory becomes a defeat (`TurnVictoryIntoDefeatIfPartyOut`, End:394; reading of 2026-11-24), while two sides that fall at once are a victory if any hero survives (End:114). With the lonely track of step 31 a hero knocked out by poison could wake.
   - (a) Keep the recorded reading. No handler changes, no hash moves. *The plan is written this way, and step 31 built it so (2027-01-01).*
   - (b) Treat it as the tie: the party wins if anybody is alive. That changes End:394 and a recorded reading.
2. **Which field holds the lasting Intelligence** (step 10).
   - (a) `BaseINT`, raised by the ability step, less drain, if it holds the racial adjustment.
   - (b) `INTMod` with every temporary and item bonus taken off.
   The step decides after checking a character with a racial adjustment.
   **Decided in step 10 (2026-12-27): neither field as it stands, but what both describe.** `BaseINT` holds neither the race nor an inherent bonus (a half-orc made with 14 has `BaseINT` 14 and `INT` 12). The field `INT` holds the race, the increases and the inherent bonuses, and besides them only the ledger's spell bonuses, which `NaturalAbilityScore` takes off again; an item's enhancement and ability damage are never in it. So the lasting score is `CharacterStats.LastingAbilityScore(ability)`: `NaturalAbilityScore` less drain.
3. **Which emanations add a tracked effect** (step 27).
   - (a) Those that do end with it.
   - (b) Those that do not get a tracked effect, or stay a counter of their own in step 29.
   The step lists them.
   **Answered in step 27 (2026-12-30): (a) for all of them.** Magic Circle on the touched creature, Invisibility Sphere on its recipient, Invisibility Purge on the caster; Globe of Invulnerability, an area effect, has one on its caster too. Lesser Globe of Invulnerability has none: it is an area with a count of its own.

## 12. What is most likely to go wrong, and what was not confirmed

1. **A PURE claim that nothing tests.** The code after a victory is invisible to every hash of today. If step 3 or 4 is skipped or thinned out, the split of steps 5 to 8 can break loot, XP or a class's level-up unseen. The check: break one line on purpose in each split step and see a net turn red.
2. **All hashes move at once.** Four ways: an innocent rename or a wrapper around the victory handler (the first difference is then the "decision" event); anything done to a creature before the last snapshot (the first difference is the "end" event); a start menu, a mode or a panel that reaches the harness's boot (every job fails at setup); a changed kit of the ready-made party. Undo it; never accept new hashes for it. The default mode is the skirmish and the default kit is Legacy. Check it above all at steps 5, 17, 19, 20, 24, 26, 31 and 33.
3. **Fights change through the back door.** A raise spell that enemies prepare in an empty slot, a printed gold total in a hashed log line, a death helper that changes the order of a death. Each can move hundreds of hashes for no rule reason. Run the caster soak at steps 16, 45 and 51 before their commits.
4. **The loop stops.** Windows call each other by callbacks; one that closes without calling back leaves an empty map. Guards: hidden start buttons (step 23), one `goOn` for each stage, `campaign/chain-smoke` (step 24).
5. **What the party learns is not what it meets.** The row's text, a second roll of a count, a changed stat block. Guards: only `HeldEncounterTruth.Look` may answer, `Definition.Name` is never shown, and the test compares held and spawned in every fight.
6. **A counter or link nobody listed.** Durations sit in more than a dozen places and creature links in more. A missed one means a bonus for ever, or a hero commanded by a goblin that inherited a vampire's slot. The nets: the lint and the reflection tests of steps 29 and 37, the sorted table of step 28, and the hard rows of step 58.
7. **Free spells through the back door.** Slots are plain objects with public setters that also refill them. One missed caller of `Prepare` or `Clear`, a ring of wizardry put on and off, a level-up, and a caster has endless slots. The sweep test of step 36 is the most important test of block 4.
8. **The party carries something from leg to leg that the game would not, or loses something it would keep.** Candidates: a second rest, the stash, grapple links, AI profiles, spells prepared after a level-up. Then the baseline measures the harness. Compare "after the rest" of one leg with "start" of the next, hero by hero; they must be equal but for the square.
9. **A character that comes back wrong.** Losing a level (step 40) and coming back (step 50) touch more state than any other step: spell bonuses in the raw scores, hit points that do not follow Constitution, conditions wiped at death. The net is one comparison: the full dump of a raised or drained character against one that never was, for every class.
10. **An object left behind or mixed up.** More than four member objects, spare ones, a temporary hired caster, and enemy objects that are reused. Also any code that kept `PC2` from the start. The nets: the full dump before and after a stay off the field, and the count of objects after each job (steps 46, 56).
11. **Balance.** Not a fault but certain: 1st level is deadly. Table 1 holds a spider swarm and up to six kobolds, and one result in ten comes from table 2. A wizard has four hit points. From step 33 on wounds last through three fights, from step 57 on a death costs a recruit or a sum that a low-level party does not have. The owner should see the numbers of the Day and CarryOn runs before he plays each of these two steps.

### Not confirmed

- Nothing was compiled, run or played. Run times are estimates from the soaks of 2026-12-26. How often a 1st-level party survives three fights a day is known since step 31 (2027-01-01: 30 of 48 fight days won whole, `docs/TESTING.md` 3.2); whether that is fun is the owner's to say; the old soaks play a 3rd-level party (`SoakScenarios.cs:41`) and say nothing about it.
- For the merge every `path:line` of the sources was looked up: the files exist and the line numbers lie inside them, and most of the lines were compared with what the text says about them. Hash statements are from reading.
- The rules pages: each step looks up the pages it names before it builds. They were not looked up again for the merge.
- That every offered spell works outside a fight (step 30's sweep), and that every handler accepts a caster who is destroyed afterwards (step 53).
- That the list of round counters is complete (step 29). The boots, the armor of speed and the two shields were traced in the re-anchoring: nothing in play ticks them.
- Whether a grapple link really survives into the next fight in play (CMB-038); `LegCheck` will show it.
- *Answered in step 9:* the encounter list can be opened and closed 60 times in one session. The objects in the scene go from 2,278 to at most 3,021, in single jumps of 100 to 450 that also come late in a session, and no fight gets slower. What they are was not looked up: step 58 checks for a leak.
- That specific magic weapons and armor never enter play (ITM-025, from the docs).
- How many soak seeds steps 16, 21, 27, 28, 38 and 39 move, and which jobs pay for components (step 16). The jobs named are the ones whose creatures or spells fit.
- That the list of suites that read source files is complete: it comes from a search for `ReadAllText`; a pin written in another way could be missing.
- That the spawn has no dice but the wand charges: a text search, not a trace. `SpawnSeed` covers a miss.
- *Answered in step 24:* nothing needs a prepared creature's database entry once it stands on the field. The enemy panels of the fight before may still lie under the screen between fights, which covers them whole; they never belong to a fight to come.
- Scores and hit points of the ready-made heroes are the game's own, not the book's.
- *Answered in step 19:* the weights of the plain goods against a weak hero's load. The wizard stays lightly loaded, the sorcerer gets a medium load.
- That a dozen activities fit in one cell of the day-off screen (step 42).
- That no enemy gear is chosen by a scroll or wand price (step 44), and that the list of death sites is complete (step 45: a search for writes of -10 and lower, and for damage built from `CurrentHP +`).
- That no other code keeps a reference to one of the four party objects from the start (step 46). The search covered `PC1` to `PC4` and `PCs`, not copies in fields of other names.
- The MM values of the seven new forms (step 52): only bugbear, gnoll and lizardfolk were looked up in part.
- DMG p.238, 283 and 285-288 were not checked for this plan; the steps that use them (steps 44 and 51) do so.
- *Answered in step 23:* `StoreUI` needs nothing of the hub and works from another screen.
