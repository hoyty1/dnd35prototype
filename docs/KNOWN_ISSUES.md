> Verified against commit 0dd8e76 (2026-06-01) on 2026-10-02.

# Known issues

Open defects, rules deviations, unreachable features, development traps and tech debt in the DNDPrototype codebase (Unity 6000.4.0f1, D&D 3.5e tactical combat). Each entry was found by static reading of the code and git history and checked against the code; unless an entry says otherwise, nothing here was reproduced in Play mode.

## How to use these files

- **IDs are stable.** Each entry has an ID made of a section prefix and a number (`CMB-004`). IDs are never reused or renumbered; refer to issues by ID in commits, comments and other docs.
- **Re-verify before fixing.** Line numbers drift with every commit. Treat `path:line` references as hints: grep for the named class or method, confirm the issue still exists, then fix it.
- **When you fix an issue,** delete its entry from `issues/<PREFIX>.md` in the same commit (and its Top issues row, if any) and cite the ID in the commit message (for example `Fix flanking AC double count (CMB-001)`). If you fix only part of it, rewrite the entry to describe what is left.
- **When you find a new issue,** add it to the matching section and group with the next free number for that prefix (the highest ID ever used in that section plus one, not a gap left by a deleted entry). State the evidence (paths, Class.Method), the player-visible effect if any, a suggested fix, and anything you could not verify.
- **Keep the "Entries per section" table below current.** When you add an entry, use the Next ID shown for its section, then bump Next ID and the counts; when you fix (delete) an entry, lower the counts but leave Next ID unchanged.
- **Cross-references** use IDs ("see CORE-012"). When you delete a fixed entry, grep `docs/` for its ID and update the entries and docs that point to it.
- **Player-visible** in an entry means a player can notice the effect in normal play. Entries without it affect only developers.

Severity:

| Severity | Meaning |
|---|---|
| **High** | Breaks the build, the repo or a fresh clone; soft-locks or corrupts a session; or is a rules error that affects most fights or every character of a kind. Fix first. |
| **Med** | Wrong behavior in a specific feature, rule or code path; a selectable feature that does nothing; or a trap likely to cause the next bug. |
| **Low** | Edge cases, latent issues, cosmetic or log-only problems, dead code and stale comments. |

Groups inside each section: *Bugs and rules deviations* (code does the wrong thing), *Unreachable or stubbed features* (code or data exists but cannot be used in play), *Development traps* (things that mislead or break the next change), *Performance*, *Dead code, duplication and tech debt*, and *Misleading code comments and strings*.

Entries per section:

| Section | Prefix | High | Med | Low | Total | Next ID |
|---|---|---|---|---|---|---|
| [Build, repo and tooling](issues/REPO.md) | REPO | 0 | 4 | 8 | 12 | REPO-019 |
| [Runtime loop and core](issues/CORE.md) | CORE | 0 | 5 | 28 | 33 | CORE-047 |
| [Combat](issues/CMB.md) | CMB | 0 | 52 | 218 | 270 | CMB-451 |
| [Grid and movement](issues/GRID.md) | GRID | 0 | 12 | 30 | 42 | GRID-063 |
| [Spells and metamagic](issues/SPL.md) | SPL | 0 | 129 | 318 | 447 | SPL-583 |
| [Characters, feats and classes](issues/CHR.md) | CHR | 0 | 58 | 140 | 198 | CHR-270 |
| [Creatures, templates and summoning](issues/CRE.md) | CRE | 0 | 224 | 168 | 392 | CRE-487 |
| [Encounters](issues/ENC.md) | ENC | 0 | 16 | 40 | 56 | ENC-068 |
| [Items, store, crafting and treasure](issues/ITM.md) | ITM | 0 | 110 | 332 | 442 | ITM-562 |
| [AI](issues/AI.md) | AI | 0 | 6 | 74 | 80 | AI-134 |
| [UI](issues/UI.md) | UI | 0 | 3 | 68 | 71 | UI-079 |
| [Tests](issues/TST.md) | TST | 0 | 1 | 40 | 41 | TST-065 |
| **All** | | 0 | 620 | 1464 | 2084 | |

## Top issues

The entries that matter most in fights of levels 1-8, at most 25: the High ones first (soft-locks and errors that spoil every session), then the Med ones that change the most fights, plus any regression from the latest batch whatever its severity.

| ID | Severity | Area | Summary | Player-visible |
|---|---|---|---|---|
| [CORE-015](issues/CORE.md) | Med | CORE | Every victory gives a free full rest that revives the dead and renews every spell | Yes |
| [ENC-061](issues/ENC.md) | Med | ENC | No marching order: every fight starts with the party in the same four squares, the wizard as exposed as the fighter | Yes |
| [AI-124](issues/AI.md) | Med | AI | AI-run creatures never wake a comrade put to sleep | Yes |
| [AI-059](issues/AI.md) | Med | AI | AI-run creatures neither leave a swarm that weapons cannot hurt nor take up a torch: the campaign soaks lost all 21 such fights | Yes |
| [CRE-051](issues/CRE.md) | Med | CRE | Undead, constructs and swarms are not destroyed at 0 hit points | Yes |
| [CRE-009](issues/CRE.md) | Med | CRE | Undead of 3 or more Hit Dice attack 1 to 3 points too well | Yes |
| [CMB-250](issues/CMB.md) | Med | CMB | Incorporeal creatures are not immune to nonmagical attacks | Yes |
| [CMB-215](issues/CMB.md) | Med | CMB | Natural touch attacks are rolled against full AC, and those without damage are never made | Yes |
| [CRE-018](issues/CRE.md) | Med | CRE | Constrict, swallow whole and trample are not implemented | Yes |
| [CRE-280](issues/CRE.md) | Med | CRE | Rend is not implemented | Yes |
| [CMB-342](issues/CMB.md) | Med | CMB | Every battle is fully lit, so the light rules and every light source decide nothing in play | Yes |
| [CHR-256](issues/CHR.md) | Med | CHR | No creature can choose to hide, snipe or create a diversion during a fight | Yes |
| [SPL-110](issues/SPL.md) | Med | SPL | Hold Person and its kin never allow the new save each round | Yes |
| [SPL-473](issues/SPL.md) | Med | SPL | Stinking Cloud's nausea never ends after one failed save | Yes |
| [SPL-162](issues/SPL.md) | Med | SPL | Sleep, the summons and other 1-round spells take effect at once | Yes |
| [SPL-282](issues/SPL.md) | Med | SPL | Haste affects one creature instead of one per caster level | Yes |
| [SPL-132](issues/SPL.md) | Med | SPL | Rays and touch spells never score critical hits | Yes |
| [SPL-195](issues/SPL.md) | Med | SPL | Eight area spells spare the caster's own side | Yes |
| [SPL-315](issues/SPL.md) | Med | SPL | More than 20 spells ignore spell resistance, and 12 ignore immunity to mind-affecting effects | Yes |
| [CHR-085](issues/CHR.md) | Med | CHR | Concentration checks for casting ignore the Concentration skill | Yes |
| [CHR-012](issues/CHR.md) | Med | CHR | Hit points do not follow the Constitution modifier | Yes |
| [ITM-538](issues/ITM.md) | Med | ITM | No working weapon, armor or shield above +2 or with a special ability can be had | Yes |
| [ITM-442](issues/ITM.md) | Med | ITM | Store-bought cure wands heal only their user | Yes |
| [SPL-039](issues/SPL.md) | Med | SPL | Rangers and paladins cannot prepare or cast spells | Yes |
| [CHR-020](issues/CHR.md) | Med | CHR | Druids and rangers have no animal companion | Yes |
