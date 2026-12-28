> Status (2026-12-26): written for batch 17 step 22b, brought up to step 22d; covers what the combat log tells of a creature (its numbers, its name and what a check found) and, since gameplay loop step 17 (2026-12-28), the start menu. How the screen as a whole works: [architecture/ai-encounters-ui.md](../architecture/ai-encounters-ui.md); what the party may see on it: [architecture/combat-and-grid.md](../architecture/combat-and-grid.md#combat-log) and "The party's view" there. Lines read in the code, not in Play mode, except the tagged ones, which `Tests.UI.PartyLogTests` covers in part.

# UI

## The start menu

`StartMenuUI` (`UI/Start/StartMenuUI.cs`, gameplay loop step 17) is the first screen: "New campaign", "Skirmish (practice and test fights)" and "Quit". It lies over character creation, which follows the choice, and opens at program start, after a defeat (New Party) and when a campaign is given up. A choice calls `GameManager.BeginSession(mode)`, which clears everything of the last party, and has the creation screen make its four empty records again, because the mode decides the new party's level (`CharacterCreationUI.StartingLevel`, step 18: 1st in a campaign, 3rd in the skirmish). `CharacterCreationUI.CompleteWithParty` closes the menu if it is still open, and the mode stays the skirmish: so the scenario harness never meets it. Nothing else may open at the harness's boot.

It is the only door from a campaign to a skirmish. In a campaign the encounter list has an "End campaign" button at the top right; it asks first, because the party, its gold and its stash are gone afterwards (the owner's decision W15 of [designs/gameplay_loop.md](../designs/gameplay_loop.md)). The skirmish has no such button; back to the menu there leads only through a defeat or a new start of the program. In a campaign Quick Start does not ask for the party's size: it is four. A hero built step by step has one step more there, "Starting Equipment" before the review (step 20): the packages of his class and "Roll gold" as buttons, with the chosen one's armor, weapon, pack, gold and load below; the load line names only what the load adds to the worn armor (PHB p.162). The gold is rolled once, whatever he does afterwards; another class has dice of its own, and he who comes back to the first finds his old result. The screen before the first fight (`PreCombatHubUI`) names a caster who does not carry his pouch, holy symbol or holly and mistletoe. Two ready-made heroes with one name are told apart by a number ("Aldric II", `ReadyMadeCharacters.FreeName`). Covered by `Tests.Campaign.SessionModeTests`, `Tests.Campaign.CampaignStartTests` and `Tests.UI.CampaignCreationTests`, and looked at in Play mode on 2026-12-28 (menu, encounter list, question, the equipment step, the hub).

## Numbers in the combat log

The owner's rule (Q4 of [designs/fair_sight_batch17.md](../designs/fair_sight_batch17.md)): under fair information the player is **not** told an enemy's armor class, hit points, save bonuses, resistances and special abilities that nobody has seen; he **is** told roll totals, hit or miss, the damage dealt, whether the enemy is wounded or down, and the names of monsters in view. The party's own side (`PartyView.IsOwn`) keeps its numbers. Under open information, the default, the log prints everything.

**How:** whoever writes the line wraps the part with `PartyLog` (`UI/Combat/PartyLog.cs`); `CombatUI.ShowCombatLog` sends every line through `PartyLog.Filter` after the harness hook. Recipe: [DEVELOPMENT_RECIPES.md](../DEVELOPMENT_RECIPES.md#add-a-combat-log-message).

**What each number is worth,** the rule by which the list below was made:

| Printed | Fair information | Why |
|---|---|---|
| Armor class, touch AC, image AC, and what a feat, a ward or a lost Dexterity bonus adds to it | hidden | Q4 |
| Hit points, before and after; temporary hit points; a hit point pool; what a healing really restored | hidden; the healing's roll stays | Q4; the points restored tell how many were missing |
| Hit Dice | hidden | they stand for hit points and saves; the screen does not show them either (step 16) |
| A save's, an opposed check's or a check's bonus **and its die** | hidden; the total stays. When a natural 1 or 20 decided the save, the total goes too, and the line says so where its open text does (see the known limits) | total less die is the bonus |
| Spell resistance and what it is rolled against | the number hidden; the caster's own check and the outcome stay | Q4: a resistance; the caster sees the spell fail |
| Damage reduction, energy resistance, an immunity, a ward against damage | "partly prevented" or "no effect" in place of its name and amount; nothing if it did not count. The coup de grace's line leaves the note out, since its two totals ("= 30; mitigated to 25") say it already | DMG p.292: a blow that does not bite shows; the kind and the amount do not |
| Why an effect did nothing: an immunity to disease, poison, mind-affecting effects, a gaze, a breath's effect | "unaffected" in its place, or the reason is left out. A reason that follows from the plain type of the creature ("not a living creature", "not a humanoid", constructs, undead, a swarm) stays | Q4: that nothing happened shows, the ability behind it does not |
| What a ward or a spell gives: Mage Armor's +4, Shield of Faith's bonus, Resist Energy's amount, the spell named by Spell Immunity | the number hidden; that the spell was cast shows | it is a part of the armor class, a save or a resistance (step 22b's rule for a feat's bonus) |
| Cover's bonus, a DC, a caster level, an attack bonus, damage dice, the number of rounds | shown | the ground, the party's own numbers, or what a roll total already tells |
| Hit points and hardness of a wall, a web section or an object | shown | no creature |
| A creature's fall, death, or how wounded it looks | shown | Q4 |

Known limits: the damage dice and the damage that got through both stay in the line (Q4 shows them), so a player who subtracts them finds what was held back. A line of the "Stays" table that prints a save's total alone and never names the natural roll (a poison's or the Resilient Sphere's save, say) can show a total below the DC next to a success, which tells that a natural 20 fell. "DISABLED" is exactly 0 hit points.

The other way round, some lines drop the total beside a deciding natural roll without giving the reason, because their open text never named the roll: the reader sees "Goblin: Will ≥ DC 15 — Shaken". They are Fear (two), Gust of Wind, Calm Animals and Calm Emotions, the mass size changes, Phantasmal Killer, Rainbow Pattern, Slow, Shout, Glitterdust (two), Flaming Sphere (two), Grease's save when it is cast, Wall of Ice (four), being trapped (`CreatureTrapSystem`), and Demon Armor, Nine Lives Stealer, the slaying and sleep arrows and the Sun Blade. Printing the roll there changes the open text and moves hashes, so it waits for a step that may (UI-054).

### The list

Every line that prints an armor class, a save bonus, spell resistance, a resistance, hit points or Hit Dice (F19), 755 candidates read on 5edd4ec0. **Done** means tagged, by the step named.

| Done | Lines |
|---|---|
| 22b | `CombatResult`: the compact attack formula, `GetDetailedSummary`, `GetAttackBreakdown` (vs AC, vs image AC, the confirmation, Combat Expertise, Fighting Defensively, Target Aided, the defender's stance, aid, feint, grapple and Protection terms, the immunity to a critical hit that was not confirmed, Mitigation, hit points); `FullAttackResult.GetFullSummary` |
| 22b | `CharacterController`, notes and damage lines: feint, brilliant energy, denied Dexterity, dodge lost and racial dodge, Snatch Arrows' counter-attack, the immunity to a critical hit; the grapple's weapon, unarmed, rake and hold damage; the coup de grace's damage line; the percentage of Fortification (three notes: that it turned the critical hit stays) |
| 22b | `FeatAttackRules`: why a creature is immune to Stunning Fist (that it is stays) |
| 22b | `GameManager.DescribeMitigation` and with it all its callers, about 30 (spells, breaths, walls, areas, Fire Shield, Demon Armor, the acid spray, engulf, swarms, the scroll mishap) |
| 22b | `SpellResult`: Mitigation, the target's hit points (damage, healing, Shield against Magic Missile) and what a healing really restored; `GameManager.SpellCasting` (the area loop's "Healed"); `GameManager_Spells_Phase2` (Heal's "actual") |
| 22b | hit points or AC on a damage line of their own: `ConfusedBehaviorController` (self-harm), `MountedCombatSystem` (hooves and the mount's attacks), `LionsShieldBehavior` (bite), `BleedingRules`, `BlackTentaclesAreaEffect`, `SpikeStoneAreaEffect`, `GameManager_DomainSpells` (Produce Flame; Heat Metal, never reached: SPL-109), `GameManager.SpellCasting` (the area loops), `GameManager_Spells_I` (Ice Storm), `_P` (Phantasmal Killer), `_Phase1` (Cone of Cold, Chain Lightning, Wall of Thorns), `_Phase2` (Disintegrate, Sunburst, Heal), `_S` (Shout, Sound Burst, Spiritual Weapon), `_Shared` (the alignment and scaled bursts), `_V` (Vampiric Touch), `GameManager_FlamingSphere`, `GameManager.NPCTurns` (breath), `MirrorImageRules` (weapon attacks) |
| 22c | touch AC: `SpellResult` ("vs Touch AC", "Defender stance", "Defender ward", "Touch AC incl."), `SpellCaster` ("The touch lands", two), `LayOnHandsRules`, `GameManager_DomainPowers` (Death Touch), `GameManager_DomainSpells` (the ranged touch), `GameManager_MirrorImage` (image AC, two), `CharacterController` (the trip's and the grapple's touch) |
| 22c | saves through a helper: `SpellSaveResolver` (`AppendToLog`, `AppendHalfDamageLog`), `SpellResult`, `CombatLogger.FormatSavingThrow` (from `SavingThrowResolver`) |
| 22c | saves printed by hand: `GameManager.SpellCasting` (the generic area spell, Bane, Fear), `GameManager_Spells_M`, `_P` (Phantasmal Killer), `_R` (Rainbow Pattern), `_S` (Slow, Shout, Sound Burst), `_W` (Wall of Ice, four), `GameManager_ConcealmentAreas` (Glitterdust), `GameManager_FlamingSphere`, `GameManager_Grease`, `GameManager_DomainSpells`; the areas Entangle, Fireball, Grease, Gust of Wind, Stinking Cloud, Web, Spike Stones; `AuraTriggerRules`, `GameManager.MonsterTriggers`, `GazeRules`, `StenchRules`, `GameManager.NPCTurns` (breath), `GameManager.AttackedReactions` (acid spray), `CharacterController` (disease, poison, coup de grace); `DemonArmorBehavior`, `NineLivesStealerBehavior`, `SlayingArrowBehavior`, `SleepArrowBehavior`, `SunBladeBehavior`, `CreatureTrapSystem`; and the total beside a natural 1 or 20 in `WardSaveLedger`, `FeatAttackRules`, `JavelinOfLightningBehavior`, Entangle's save of a later round and the countersong's line (`BardicMusicRules.TryCountersong`) |
| 22c | opposed checks: `CharacterController` (grapple, Escape Artist, trip and counter-trip, disarm, sunder, bull rush breakdowns, feint), `BlackTentaclesAreaEffect`, `GameManager_Spells_Phase1` (Telekinesis) |
| 22c | checks against a DC: `SleetStormAreaEffect` (Balance), `EntangleAreaEffect`, `WallOfIceAreaEffect` and `GameManager.ActionCores` (Strength), `GameManager.cs` (escaping a rope or a web), `RunRules` (Constitution), Concentration in `ConcentrationManager`, `GrappleSystem`, `GameManager.SpellCasting` and `GameManager.ItemActions`; the turning and rebuking checks' Charisma and level |
| 22c | spell resistance: `SpellResult`, `SpellSaveResolver`, `GameManager.SpellCasting`, `GameManager_Spells_M`, `_S`, `GustOfWindEffect`, `BardicMusicRules`, `HolyAvengerBehavior` (the aura's number) |
| 22c | Hit Dice and what is left of a pool: `GameManager.MonsterTriggers`, `GameManager.ClassAbilityActions` (Turn Undead), `GameManager_DomainPowers`, `GameManager_DomainSpells`, `GameManager.SpellCasting` (Hypnotism, Sleep, Deep Slumber, Color Spray, Scare), `GameManager_Spells_Phase1` (Circle of Death), `_R` (Rainbow Pattern), `SpellCaster.Cast` ("Immune (7+ HD)"), the detect spells' report with its names. A pool's remainder has no owner, so it is hidden for everybody |
| 22c | hit points: `CharacterController` (regeneration, the state lines, stabilizing, acting while disabled), `GameManager_DomainPowers`, `NineLivesStealerBehavior`, `GameManager_Spells_D`, `_V`, `_Phase2`, `BloodDrainRules`, `SwordOfLifeStealingBehavior`, `RegenerationEffect`, `WildShapeRules` (its Constitution too), `LayOnHandsRules`, the healing lines of potions, wands, staffs and scrolls (`GameManager.cs`), `GameManager.SpellCasting` (False Life, Spectral Hand, Bear's Endurance) |
| 22c | armor class outside an attack: `CharacterEquipment` (shield bash, two; the third, "keeps shield AC", has no number), `SupportActions` (aid another), `WildShapeRules`, `AlterSelfRules`, `WingedShieldBehavior`, `SpellCaster` (Mage Armor), `GameManager.SpellCasting` (Shield of Faith, Spectral Hand), `GameManager_Spells_Phase1` (Barkskin), `_M` (Magic Vestment), `_S` (Shield Other), `_Phase2` (Shield of Law; Protection from Spells) |
| 22c | resistances and immunities outside a damage line: Resist Energy, Protection from Arrows, Stoneskin and Spell Immunity (which spell), the reasons in `SpellResult.NoEffectReason` that name an ability (`SpellCaster`, `GameManager.CastCore`), `GameManager_Spells_C`, `_P`, `_R`, `_Phase1`, `StinkingCloudAreaEffect`, `AuraTriggerRules`, `GazeRules`, `GameManager.NPCTurns` (a breath's effect), `CharacterController` (disease, poison), `NineLivesStealerBehavior`, `SwordOfLifeStealingBehavior` |

| Stays | Why |
|---|---|
| `CoverRules` (+N AC), charge, rage and Fighting Defensively declarations, Total Defense; what Haste (`GameManager_Spells_H`, its start and its end), Rage (`_R`) and Slow (`_S`) do: "+1 dodge AC", "-2 AC", "-1 AC" | printed rules of an act or a spell in view, the same for every creature and every caster, not a creature's armor class |
| `AIService`, `WardSaveLedger`, `FeatAttackRules` (these two but beside a natural roll), `MaceOfTerrorBehavior`, `HidingRules`, `FallingRules`, `BardicMusicRules` (Will; its countersong line is tagged), `GreaseAreaEffect` (Balance), `TumbleRules`, `GameManager.ApplyPositiveEnergyToDrinker`, `GameManager_Spells_P` (Poison), `GameManager_Spells_W` (Resilient Sphere), bull rush and overrun (`StandardManeuvers`, `CharacterController`) | print a save's or a check's total and the DC or the other total only |
| "resists ... via Spell Resistance!" | the caster sees the spell fail, and its own check stands above it; only the number is a secret |
| Touch attack rolls with their die and bonus, a natural 1 or 20 on an attack | the attacker's roll, shown for every attack (step 22b) |
| Ride (`MountedCombatSystem`, `MountSystem`), Use Magic Device and the scroll's caster level check (`ScrollValidator`, `WandValidator`, `StaffValidator`), a dispel check, initiative | skill, caster level and initiative bonuses are none of Q4's numbers |
| The first line of a pool spell ("HD Pool: 4 HD"), and what an attempt to turn can affect at most | the caster's own roll |
| "is immune to X's gaze for 24 hours" after a save | the rule of the ability that was just resisted |
| `CritEffectsOnly`, that Fortification turned a critical hit or a sneak attack (its percentage is hidden), Improved Evasion, "is immune to critical hits" on a confirmed threat | the ability has just been seen to work |
| Walls, webs, objects, ropes (`WallOfIceAreaEffect`, `WebAreaEffect`, the "Wall HP" lines, sunder's durability) | no creature |
| `EncounterAwareness`, `HidingRules`, `NoticeRules` | the total of the party's own successful check shows (Q4); the rest is under "Names in the combat log" |
| `GameManager.NPCSetup` ("Test Mode - Easy to Hit") | a test preset's line |
| Dialogs, tooltips, the character sheet, item texts, the store, the F12 panel | not the log. The detect spells' report also stands in the status icon's tooltip, which goes through `PartyLog.Filter` since 22c; the squares that `RefreshDetectionHighlights` marks are SPL-393's |

**Never reached,** so left alone: `CombatLogHelper.DamageWithHP`, `Healing` and `SaveResult`, `CombatLogger`'s other `Format*` builders (CMB-049), `CombatLogPanel.LogAttack`, `LogSavingThrow` and `LogSkillCheck`, `CombatUI.LogAttack`; Heat Metal's round lines (SPL-109, tagged anyway); the detect spells' report until SPL-174 is fixed; `WishExecutor` (9th level, out of scope).

## Names in the combat log

Batch 17 step 22d. Under fair information a creature that the map does not draw (`PartyView`) is "something" in the log, "Something" where a line begins with it, and its square is left out with it. The party's own side is always named. Under open information nothing changes.

| Line | Written with | Fair information |
|---|---|---|
| Attacks, spells, damage, conditions, movement, maneuvers, grapples, items, class abilities, special abilities, areas | `Who(c)`, `Who(c, text)` | named when the creature is drawn as the line is written or as it is shown |
| A square or a height: put back in a legal space, a crawl, a 5-foot step, a grapple that moves or drags, a fall beside a creature, a climb, a dive, a stall, levitation, what an unseen creature felt about for and found, an item dropped, thrown or picked up, a swarm that appears | `Place(c, text)` | left out with the name |
| A readied action, a started full-round action: a phrase that another member worded | `Naming(c, phrase)` | as `Who` |
| Dimension Door | `Who` and `Because(c, text)` before the leap, `Place` after it | each end by whether the caster was seen there |
| A creature vanishes (Invisibility, Greater Invisibility, Invisibility Sphere, the ring, Plane Shift) or a summon ends | `Who`, asked before it goes | named, if it was in view |
| Who a Spot check, a second look or blindsight found | `Found(c, name)` | named, though the map draws it only afterwards |
| Heard, smelled or felt at the battle start | `Someone(c, name)` | "something", in view or not |
| What a creature noticed, was struck by or was told without words | `Noticed(observer, line)` | the party's own side only; a foe's line leaves no row |
| A Move Silently or Hide result, a DC, a distance that a sound gave, a favored enemy's bonus, a failed check | `Secret(text)` | left out for everybody |
| Casting or shooting while threatened | `Because(threats, line)` | no line when nobody in view threatens |
| How many: threats, targets of an area, a breath or a dispel, Prayer's allies and enemies, those who hear Inspire Courage | `Count(creatures)` | how many of them are in view, whether or not there are more |
| That nothing befell a creature: no line of effect, too powerful or already turned (Turn Undead), unaffected by a sonic attack | `Because(c, line)` | no line when it is not in view |
| The surprise round | `List(creatures)`, `AboutList`, `Secret` (`GameManager.SurpriseRoundLine`) | those of the initiative strip: "something" for one that the party knows of without seeing it, nothing of one it does not know of, and no word that tells one from several |
| What a searching foe finds ("reacquires visual contact", "continues searching") | `Noticed(searcher, line)` | the party's own side only; of a foe that sets out only that it rushes |

**A name without a tag** is replaced only when no creature in view bears it, as a whole word and the longest name first ("Orc Warrior #2" is no "Orc Warrior"). Still plain, and left to that rule: mounts and riders (`MountSystem`, `MountedCombatSystem`), `SpellStorageManager`, some notes under an attack (vorpal, Improved Trip, critical immunity, the flanking partner), the targets in Whirlwind Attack's opening line (UI-076), the source that stabilized a creature, refusals that a dialog shows too, and what a condition or a spell effect keeps as its source.

**The check:** `PartyLog.NamesLeft` finds an untagged name that a creature in view shares with an unseen one. The scenario harness asks it for every line of a fair job and reports `namesLeft` and `names-left.tsv` ([TESTING.md](../TESTING.md) 3.4).

Known limits (UI-076): "Something moves" tells that something is there; a word that is also a name is replaced with it ("something Rot" for the disease of an unseen Mummy); lines of a check in the fight give no total; what an attempt to turn says as a whole (its damage is rolled only when it can affect somebody) may tell of undead that nobody sees.
