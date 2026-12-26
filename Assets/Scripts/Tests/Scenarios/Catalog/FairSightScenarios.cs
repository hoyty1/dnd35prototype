#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using SpellNames = DND35e.Identifiers.SpellNames;

namespace Tests.Scenarios
{
    /// <summary>
    /// Batch 17 (docs/designs/fair_sight_batch17.md): who sees whom, and what sight allows. Steps 3 and 3b
    /// (3b: the items from fs-sneak-through-darkness-refused on, what being unseen and concealment do to an attack; step 4: from
    /// fs-fog-between on, what areas and walls between two creatures do; step 4b: from fs-fog-slows on, moving and shooting in
    /// fog; step 5: from fs-low-light-doubles on, light and darkness, each scenario with its own pinned light; step 5b: from fs-torch-radius on, who bears which light;
    /// step 6: from fs-hear-presence on, noticing the unseen; step 6b: from fs-phantom-fungus on, the monsters that are hard to see and who may be attacked;
    /// step 7: from fs-blindsight on, the other senses, true seeing and daylight; step 7b: from fs-call-square on, calling out a square; step 8: from fs-attack-square-ai on, attacks at a square, readied actions and Whirlwind Attack at the unseen;
    /// step 8b: from fs-attack-square-ui on, the player's click on a square; step 9: from fs-grope-ui on, groping, looking again, rays and maneuvers at a square; step 10: from fs-start-hidden-goblins on, the battle start: scent, Hide against Spot, creatures that wait):
    /// <list type="bullet">
    /// <item>rules/fs-incorporeal-seen-ui and -ai: a wizard aims magic missile at an allip, incorporeal but in plain view
    /// (R2, DR16; CMB-078).</item>
    /// <item>rules/fs-displaced-takes-aoo: a displaced creature that leaves a threatened square is seen, so it provokes
    /// (PHB p.223, p.137).</item>
    /// <item>rules/fs-blind-caster-ui and -ai: a blinded caster cannot aim magic missile (PHB p.175), but may touch.</item>
    /// <item>rules/fs-blinded-no-charge-ui and -ai: no charge without line of sight at the start of the turn (PHB p.155, R15).</item>
    /// <item>rules/fs-unseen-ally-ranged-heal-refused: an invisible ally is no target of a ranged ally spell (R14, SPL-185). The
    /// game has no ranged healing spell, so the spell is Remove Fear (close range, PHB p.271).</item>
    /// <item>rules/fs-blinded-true-strike: True Strike takes away a blinded attacker's own 50% (PHB p.296, DR40).</item>
    /// <item>rules/fs-blink-ray-one-roll: a ray at a blinking creature rolls Blink's 50% once (PHB p.206, SPL-329's half).</item>
    /// <item>rules/fs-gazer-spares-allies-ui: a gazer turns its gaze off and on (DMG p.294, CRE-470).</item>
    /// <item>rules/fs-gazer-spares-allies-ai: an AI gazer turns its gaze off beside an ally with no foe in sight, and on again
    /// when a foe that would lose more is in sight; a blinded one switches nothing (DR39).</item>
    /// <item>rules/fs-invisible-gazer-no-avert-ai: an AI fighter that sees the invisible does not avert its eyes from an
    /// invisible basilisk, which has no gaze, and does once the invisibility is over (DMG p.294, CRE-471).</item>
    /// <item>rules/fs-sphere-members-see: two members of one Invisibility Sphere see each other and aim spells at each other; an
    /// outsider sees neither (PHB p.245, SPL-431).</item>
    /// <item>rules/fs-sphere-left: a member that leaves the sphere is visible and stays so when it comes back in the same turn,
    /// a pushed one too, and one the recipient leaves behind; the others have the 50% miss chance (SPL-429, SPL-430).</item>
    /// <item>rules/fs-purge-reveals-ui and -ai: Invisibility Purge shows an invisible foe, wherever its invisibility comes from,
    /// for as long as it stands in the area, which moves with the caster (PHB p.245, SPL-428).</item>
    /// <item>rules/fs-touch-hides-unseen-foe: a touch spell's target squares leave out an invisible foe nobody noticed.</item>
    /// <item>rules/fs-blinded-no-halt-undead: a blinded wizard halts no undead (PHB p.238, p.175).</item>
    /// <item>rules/fs-stance-holds-ui and -ai: a looser gaze stance waits for the next turn (DR38, CRE-469).</item>
    /// <item>rules/fs-blinded-no-scroll-ui and -ai: a blinded creature cannot read a scroll (DMG p.238, ITM-512).</item>
    /// <item>rules/fs-sneak-through-darkness-refused, fs-blinded-rogue-no-sneak, fs-displaced-no-sneak: no sneak attack on a
    /// concealed target, by a rogue that sees nothing, or on a displaced one without True Seeing (R13; CMB-302).</item>
    /// <item>rules/fs-invisible-rogue-sneaks: an invisible rogue denies the Dexterity bonus and sneak attacks (CMB-167).</item>
    /// <item>rules/fs-see-invisible-rogue-sneaks: See Invisibility allows a sneak attack on an invisible foe (DR26, CMB-311).</item>
    /// <item>rules/fs-disarm-miss-chance-ui and -ai: a disarm that wins its rolls is lost to the miss chance (CMB-382).</item>
    /// <item>rules/fs-deflect-unseen-arrow: Deflect Arrows does not stop the arrow of an unseen archer (DR42, CHR-212).</item>
    /// <item>rules/fs-blind-fight-reroll-ui and -ai: Blind-Fight rerolls a concealment miss once (PHB p.89, CMB-059).</item>
    /// <item>rules/fs-fog-between-ui and -ai: a fog cloud hides the foe behind it, and the spell goes to the one in view (PHB
    /// p.232, DR4; GRID-009, CMB-281).</item>
    /// <item>rules/fs-solid-fog-hides: solid fog hides beyond 5 ft, into it and out of it, and conceals a neighbour (R6).</item>
    /// <item>rules/fs-sleet-hides-adjacent: in a sleet storm nobody sees even a neighbour, so it provokes nothing (PHB p.280).</item>
    /// <item>rules/fs-sleet-moved-neighbour-ui and -ai: a foe that walked up unseen in the sleet is struck at only once it is
    /// located; until then the blow goes to the square where it was last seen (PHB p.152, DMG p.295).</item>
    /// <item>rules/fs-wall-of-fire-hides: no shot at a foe behind a wall of fire until its sections are out (PHB p.298).</item>
    /// <item>rules/fs-darkness-attacker-at-edge: an archer at the edge of a darkness shoots out of it freely, one deeper in does
    /// not; a creature that sees in magical darkness always does (DR3, CMB-374, MM p.51).</item>
    /// <item>rules/fs-flier-above-mist: two fliers see each other over a mist, neither sees the creature in it.</item>
    /// <item>rules/fs-wall-end-blocks-ui and -ai: a wall whose last section stands between two creatures blocks (GRID-055).</item>
    /// <item>rules/fs-flier-past-wall-end: a flier past a wall's end is reached, with cover (PHB p.151, GRID-056).</item>
    /// <item>rules/fs-gaze-in-mist-ui and -ai: through the mist a gaze is met without a save 20% of the time, and not at all
    /// farther than 5 ft (DMG p.294, DR41, CRE-468).</item>
    /// <item>rules/fs-fog-slows-ui and -ai: 15 ft. of fog take a whole move of 30 ft., 20 ft. are too far (PHB p.163).</item>
    /// <item>rules/fs-too-slow-full-round-ui and -ai: a creature too slow for one square moves 5 ft. as a full-round action and
    /// provokes (PHB p.163); the AI one closes in on a foe it cannot reach.</item>
    /// <item>rules/fs-freedom-in-fog: Freedom of Movement gives full speed and the 5-foot step in Solid Fog and in a Fog Cloud,
    /// but no way for an arrow (PHB p.233, DR29).</item>
    /// <item>rules/fs-five-foot-in-fog-ui and -ai: no 5-foot step in fog, but with Freedom of Movement (PHB p.144, DR22).</item>
    /// <item>rules/fs-solid-fog-stops-arrow-ui and -ai: no arrow at a neighbour in Solid Fog, but a ray (PHB p.281, SPL-469).</item>
    /// <item>rules/fs-solid-fog-stops-throw-ui: nor a dagger thrown at a neighbour, from either hand; the refused throw ends no
    /// Sanctuary, and the same daggers still stab (PHB p.281, p.274).</item>
    /// <item>rules/fs-fall-through-solid-fog: 10 ft. of the fog take 1d6 off a fall (PHB p.281, SPL-470).</item>
    /// <item>rules/fs-blinded-wraith-full-speed: a blinded wraith flies 60 ft., and 5 ft. in Solid Fog (MM p.311, CHR-249).</item>
    /// <item>rules/fs-blind-fight-fog-speed: Blind-Fight in fog: three quarters of the speed (PHB p.89).</item>
    /// <item>rules/fs-no-charge-across-fog: a foe in view, a fog on the line: no charge (PHB p.154, CMB-411).</item>
    /// <item>rules/fs-low-light-doubles: a torch reaches twice as far for an elf as for a human (PHB p.165).</item>
    /// <item>rules/fs-darkvision-edge: a dwarf shoots at 60 ft. in the dark and has no target at 65 (PHB p.164).</item>
    /// <item>rules/fs-dark-blinds-ui and -ai: a human in the dark strikes at 50%, loses its Dexterity bonus and 2 AC, pays double
    /// for each square, and neither runs, withdraws nor takes a 5-foot step (DMG p.302).</item>
    /// <item>rules/fs-dark-archer-sees-lit-foe: an archer in the dark shoots a lit foe that does not see it (DR1).</item>
    /// <item>rules/fs-gaze-in-dim-light: a gazer in dim light is met without a save 20% of the time, not by a dwarf (DMG p.294).</item>
    /// <item>rules/fs-torch-radius: a torch in a hand lights 20 ft. brightly and 40 ft. dimly, and goes along (PHB p.165).</item>
    /// <item>rules/fs-light-spell-ui and -ai: the Light spell lights the dark; in magical darkness it gives nothing, and outside
    /// it shines again (PHB p.248).</item>
    /// <item>rules/fs-dropped-torch-burns: a dropped torch goes on burning, until sleet puts it out (DR18, PHB p.280).</item>
    /// <item>rules/fs-archon-lights-dark: a lantern archon lights a dark room, also while invisible (MM p.16, CRE-481).</item>
    /// <item>rules/fs-hear-presence-ui and -ai: a Listen check that meets the DC tells that an unseen foe is there, never seen
    /// before or not (DMG p.295, CMB-182).</item>
    /// <item>rules/fs-hear-direction-by-10: beaten by 10, also the direction, and an AI creature searches that way (DR11).</item>
    /// <item>rules/fs-pinpoint-by-20: beaten by 20, the square, which an archer can shoot at.</item>
    /// <item>rules/fs-struck-knows-square: who is struck by an unseen neighbour knows its square and strikes back (R12).</item>
    /// <item>rules/fs-shot-gives-direction: an arrow out of the dark tells its direction only (DR9).</item>
    /// <item>rules/fs-spell-touch-tells: a ray that hits tells its direction, a touch the caster's square (R12, DR9).</item>
    /// <item>rules/fs-spot-needs-new-chance: a free Spot check against an invisible foe only after it did something (R10).</item>
    /// <item>rules/fs-no-spot-into-fog: and none where fog would hide it anyway (DR7).</item>
    /// <item>rules/fs-unseen-flier-climbs-away: a flier that climbs unseen in its own column is not where it is believed to be
    /// (DR8, CMB-430).</item>
    /// <item>rules/fs-attack-reveals-square: an attack ends the goblin's invisibility, and fog that falls afterwards does not take
    /// the square from who saw it (DR8).</item>
    /// <item>rules/fs-death-touch-tells: a death touch, and a swarm's bites, tell a blinded victim where the foe is (R12).</item>
    /// <item>rules/fs-spring-attack-pace: the two legs of a Spring Attack are one move, as loud as both together (PHB p.79).</item>
    /// <item>rules/fs-phantom-fungus: it is unseen before, during and after its attack, and an Invisibility Purge does not show it
    /// (MM p.207, CRE-397).</item>
    /// <item>rules/fs-hellcat-in-light: a torch hides one hellcat, and the dark shows the outline of another (MM p.55, DR27).</item>
    /// <item>rules/fs-shadow-mastiff-daylight: unseen in a lit room, in plain view in a Daylight (MM p.222, DR14, CRE-212).</item>
    /// <item>rules/fs-swarm-hunts-by-senses: a rat swarm goes for the foe it sees past a nearer one it has not noticed, then for the
    /// square where it saw it last (DR28, AI-050).</item>
    /// <item>rules/fs-confused-nearest-noticed-ui and -ai: a confused creature attacks the nearest creature it has noticed (DR37).</item>
    /// <item>rules/fs-swarm-keeps-covered-prey: a swarm stays on an invisible fighter it lies on, noticed or not (MM p.316).</item>
    /// <item>rules/fs-swarm-passes-sphere: it goes past a nearer foe in a Resilient Sphere, which nothing passes (PHB p.258).</item>
    /// <item>rules/fs-confused-tie-prefers-seen: of two creatures as near, a confused one takes the one it sees before the one it
    /// only remembers.</item>
    /// <item>rules/fs-confused-warded-babbles and -prone-babbles: it never passes over a warded one for the next, but babbles, and
    /// does not stand up for it (PHB p.212, DR37).</item>
    /// <item>rules/fs-defensive-weakest-noticed: the defensive routine goes for the weakest foe it has noticed (AI-049).</item>
    /// <item>rules/fs-charmed-nearest-noticed: a charmed creature that fights for its charmer goes for the nearest foe it has noticed
    /// (AI-050).</item>
    /// <item>rules/fs-fear-pauses-out-of-sight-ui and -ai: a frightened creature that neither sees nor hears the source acts as it
    /// wants, and flees again once it sees it (DMG p.294, CRE-297).</item>
    /// <item>rules/fs-fear-heard-then-lost-ai: heard but not seen, the source is fled from; the turn after, silent, it is not.</item>
    /// <item>rules/fs-fear-at-rest-keeps-away-ai: an AI creature does not go looking for the only foe, the one it fears (an AI choice).</item>
    /// <item>rules/fs-blindsight: an AI-run grimlock strikes an invisible, blurred fighter plainly, whose blow gains nothing; a
    /// blinded darkmantle fights as if it saw (R17, DMG p.290).</item>
    /// <item>rules/fs-blindsight-silenced: a silence ends the darkmantle's blindsight and in effect blinds it (MM p.38).</item>
    /// <item>rules/fs-blindsight-crosses-fog: a grimlock charges through a fog cloud that stops a goblin (MM p.306).</item>
    /// <item>rules/fs-eyeless-approach-ai: an AI-run grimlock and an ochre jelly start beyond their blindsight, come on and attack
    /// (MM p.140, p.202).</item>
    /// <item>rules/fs-erinyes-sees-invisible: she strikes an invisible, blurred fighter plainly (MM p.54, CRE-357).</item>
    /// <item>rules/fs-tremorsense-flier: a spider feels the unseen fighter that walks, not the one in the air (MM p.316, DR15).</item>
    /// <item>rules/fs-wolf-scent: a deaf wolf smells an unseen fighter, and beside it knows the square (MM p.314).</item>
    /// <item>rules/fs-grimlock-beyond-40: an archer 45 ft. off has total concealment from a grimlock (MM p.140).</item>
    /// <item>rules/fs-true-seeing-fog: true seeing in the dark shows an invisible, displaced goblin, not one behind fog, and ends
    /// with the spell (PHB p.296, SPL-131, SPL-485).</item>
    /// <item>rules/fs-orc-in-daylight: a Daylight dazzles an orc and blinds a drow for a round (MM p.203, p.103, R20).</item>
    /// <item>rules/fs-call-square-ui and -ai: a creature that sees the invisible calls out a square, and its friend strikes there (DR12).</item>
    /// <item>rules/fs-call-in-surprise-round: the aware call in round 0, the surprised first in round 1 (DR34).</item>
    /// <item>rules/fs-attack-square-ui: the player attacks any square in reach or range, by guess, twice in a full attack, and as the
    /// new target after a foe fell; the squares it remembers are marked, the true one is not (DMG p.295, CMB-376, CMB-429).</item>
    /// <item>rules/fs-ai-loses-invisible-pc and -open (step 17; pinned to fair and to open information): whom an AI-run creature has lost
    /// is not among those it chooses by, until it sees it again.</item>
    /// <item>rules/fs-ai-swarm-costs-spell-once (step 17b; pinned to fair information): an AI wizard learns a swarm's immunity from one lost
    /// spell (R22, MM p.316).</item>
    /// <item>rules/fs-ai-language-costs-spell-once (step 17b; pinned to fair information): the same for a wolf that understands no Suggestion
    /// (PHB p.174).</item>
    /// <item>rules/fs-ai-breath-learns-immunity and -open (step 20b; pinned): an AI dragon learns from one breath that fire does not harm its
    /// foe; under open information it knows and breathes none.</item>
    /// <item>rules/fs-ai-fireball-immune-once and -open (step 20; pinned): an AI wizard learns from one lost Fireball that fire does not harm
    /// a foe; under open information it knows and casts none.</item>
    /// <item>rules/fs-ai-burst-at-believed-square and -open (step 21; pinned): one of two orcs vanishes and walks round the other; an AI wizard throws
    /// its Fireball so that it takes the one in view and the square where the other was, and under open information where that one is.</item>
    /// <item>rules/fs-ai-counterspell-after-cast and -before-cast (step 20; pinned to fair): a mage readies a counterspell only against a wizard it saw cast.</item>
    /// <item>rules/fs-ai-goes-to-last-square (step 18; pinned to fair information): an AI creature walks to where it last saw a foe.</item>
    /// <item>rules/fs-ai-no-flank-on-unseen and -open (step 18; pinned to fair and to open information): it takes no flanking square
    /// against a foe it does not see.</item>
    /// <item>rules/fs-ai-walks-past-unseen and -open (step 18; pinned): it plans no way round a foe it has not noticed, which strikes at it.</item>
    /// <item>rules/fs-ai-spring-attack-past-unseen and -open (step 18; pinned): the same for the legs of its Spring Attack.</item>
    /// <item>rules/fs-ai-picks-without-hp and -open (step 19; pinned): of two wounded foes that look alike it does not know which is nearer
    /// to its end.</item>
    /// <item>rules/fs-ai-learns-ac and -open (step 19; pinned): it finds out by a miss that a foe is hard to hit, and takes the other.</item>
    /// <item>rules/fs-ai-swarm-learns-prey (step 19; pinned to fair): a swarm lies on prey it cannot harm once, and then goes for the other.</item>
    /// <item>rules/fs-dark-random-square-ui: blinded by the dark, a click goes astray, but at a square where it believes a foe to be
    /// (DMG p.302, CMB-094).</item>
    /// <item>rules/fs-spring-attack-at-square-ui: a Spring Attack at an unseen foe goes to the square the character believes it to be in.</item>
    /// <item>rules/fs-attack-big-foe-square-ui: of the space of a big foe that vanished, the square clicked is attacked, not the nearest.</item>
    /// <item>rules/fs-dark-full-attack-finds-ui: a full attack gone astray in the dark finds a goblin, and its next blow is aimed.</item>
    /// <item>rules/fs-held-touch-flier-ui: a blinded mage's held touch reaches the height of a foe it has pinpointed in the air; one it has not is not offered.</item>
    /// <item>rules/fs-grope-ui and -ai: a creature gropes in two squares and finds the unseen foe, or not, in the same words (DMG p.295, CMB-303).</item>
    /// <item>rules/fs-look-again-ui and -ai: a move action listens or looks again (PHB p.79, p.83, CMB-183).</item>
    /// <item>rules/fs-ray-at-square: a ray goes to the square where the caster believes the foe to be, a player's and the AI's (PHB p.175, SPL-329).</item>
    /// <item>rules/fs-trip-at-square-ui and -ai: a trip goes to that square too (CMB-447).</item>
    /// <item>rules/fs-call-silenced and rules/fs-call-no-language: who tells nothing, and who understands nothing.</item>
    /// <item>rules/fs-warning-names-known-ui, rules/fs-walks-past-unseen-ui, rules/fs-spring-attack-past-unseen-ui and
    /// rules/fs-area-takes-unlisted-ui, each with -open-ui (step 22; pinned): the player's warning, routes and previews tell nothing of a foe
    /// the character has not noticed, which strikes, and burns, all the same.</item>
    /// <item>rules/fs-delay-after-unseen-dead-ui (step 22; pinned to fair): the Delay list does not tell that an unseen foe has died.</item>
    /// <item>rules/fs-start-hidden-goblins: in dim light two goblins win Hide against a human's Spot and are not seen when the fight begins; the
    /// one that moves is found, the other stays hidden (R19, DR7, PHB p.76).</item>
    /// <item>rules/fs-start-bright-no-roll: in a lit room nobody hides, and no Hide or Spot is rolled.</item>
    /// <item>rules/fs-start-gelatinous-cube: one of two finds the cube at DC 15 and warns the other, which sees it only once it is struck
    /// (DR35, MM p.202).</item>
    /// <item>rules/fs-start-cloaker-waits: a cloaker that nobody notices acts alone in the surprise round, and its first step gives it away
    /// (MM p.36).</item>
    /// <item>rules/fs-start-cloaker-moans: its moan from where it lies gives it away as well: a special attack (MM p.36).</item>
    /// <item>rules/fs-start-scent-aware-ui and -ai: a deafened wolf smells the quiet foe 25 ft. off (DR30, MM p.314).</item>
    /// <item>rules/fs-start-scent-warns-side: and warns its pack, but not the unconscious one (DR34).</item>
    /// <item>rules/fs-start-grimlock-underground: a grimlock's +10 on Hide underground hides it (MM p.140, CHR-256).</item>
    /// </list>
    /// </summary>
    public static class FairSightScenarios
    {
        private const string NotePrefix = "b17s3 ";

        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return S("fs-incorporeal-seen-ui", () => IncorporealSeen(ui: true));
            yield return S("fs-incorporeal-seen-ai", () => IncorporealSeen(ui: false));
            yield return S("fs-displaced-takes-aoo", DisplacedTakesAoO);
            yield return S("fs-blind-caster-ui", BlindCasterUi);
            yield return S("fs-blind-caster-ai", BlindCasterAi);
            yield return S("fs-blinded-no-charge-ui", () => BlindedNoCharge(ui: true));
            yield return S("fs-blinded-no-charge-ai", () => BlindedNoCharge(ui: false));
            yield return S("fs-unseen-ally-ranged-heal-refused", UnseenAllyRefused);
            yield return S("fs-blinded-true-strike", BlindedTrueStrike);
            yield return S("fs-blink-ray-one-roll", BlinkRayOneRoll);
            yield return S("fs-gazer-spares-allies-ui", GazerSparesAlliesUi);
            yield return S("fs-gazer-spares-allies-ai", GazerSparesAlliesAi);
            yield return S("fs-invisible-gazer-no-avert-ai", InvisibleGazerNoAvertAi);
            yield return S("fs-sphere-members-see", SphereMembersSee);
            yield return S("fs-sphere-left", SphereLeft);
            yield return S("fs-purge-reveals-ui", PurgeRevealsUi);
            yield return S("fs-purge-reveals-ai", PurgeRevealsAi);
            yield return S("fs-touch-hides-unseen-foe", TouchHidesUnseenFoe);
            yield return S("fs-blinded-no-halt-undead", BlindedNoHaltUndead);
            yield return S("fs-stance-holds-ui", () => StanceHolds(ui: true));
            yield return S("fs-stance-holds-ai", () => StanceHolds(ui: false));
            yield return S("fs-blinded-no-scroll-ui", BlindedNoScrollUi);
            yield return S("fs-blinded-no-scroll-ai", BlindedNoScrollAi);
            yield return S("fs-sneak-through-darkness-refused", SneakThroughDarkness);
            yield return S("fs-invisible-rogue-sneaks", InvisibleRogueSneaks);
            yield return S("fs-see-invisible-rogue-sneaks", SeeInvisibleRogueSneaks);
            yield return S("fs-blinded-rogue-no-sneak", BlindedRogueNoSneak);
            yield return S("fs-displaced-no-sneak", DisplacedNoSneak);
            yield return S("fs-disarm-miss-chance-ui", () => DisarmMissChance(ui: true));
            yield return S("fs-disarm-miss-chance-ai", () => DisarmMissChance(ui: false));
            yield return S("fs-deflect-unseen-arrow", DeflectUnseenArrow);
            yield return S("fs-blind-fight-reroll-ui", () => BlindFightReroll(ui: true));
            yield return S("fs-blind-fight-reroll-ai", () => BlindFightReroll(ui: false));
            yield return S("fs-fog-between-ui", () => FogBetween(ui: true));
            yield return S("fs-fog-between-ai", () => FogBetween(ui: false));
            yield return S("fs-solid-fog-hides", SolidFogHides);
            yield return S("fs-sleet-hides-adjacent", SleetHidesAdjacent);
            yield return S("fs-sleet-moved-neighbour-ui", () => SleetMovedNeighbour(ui: true));
            yield return S("fs-sleet-moved-neighbour-ai", () => SleetMovedNeighbour(ui: false));
            yield return S("fs-wall-of-fire-hides", WallOfFireHides);
            yield return S("fs-darkness-attacker-at-edge", DarknessAttackerAtEdge);
            yield return S("fs-flier-above-mist", FlierAboveMist);
            yield return S("fs-wall-end-blocks-ui", () => WallEndBlocks(ui: true));
            yield return S("fs-wall-end-blocks-ai", () => WallEndBlocks(ui: false));
            yield return S("fs-flier-past-wall-end", FlierPastWallEnd);
            yield return S("fs-gaze-in-mist-ui", () => GazeInMist(ui: true));
            yield return S("fs-gaze-in-mist-ai", () => GazeInMist(ui: false));
            yield return S("fs-fog-slows-ui", () => FogSlows(ui: true));
            yield return S("fs-fog-slows-ai", () => FogSlows(ui: false));
            yield return S("fs-too-slow-full-round-ui", TooSlowFullRoundUi);
            yield return S("fs-too-slow-full-round-ai", TooSlowFullRoundAi);
            yield return S("fs-freedom-in-fog", FreedomInFog);
            yield return S("fs-five-foot-in-fog-ui", () => FiveFootInFog(ui: true));
            yield return S("fs-five-foot-in-fog-ai", () => FiveFootInFog(ui: false));
            yield return S("fs-solid-fog-stops-arrow-ui", () => SolidFogStopsArrow(ui: true));
            yield return S("fs-solid-fog-stops-arrow-ai", () => SolidFogStopsArrow(ui: false));
            yield return S("fs-solid-fog-stops-throw-ui", SolidFogStopsThrowUi);
            yield return S("fs-fall-through-solid-fog", FallThroughSolidFog);
            yield return S("fs-blinded-wraith-full-speed", BlindedWraithFullSpeed);
            yield return S("fs-blind-fight-fog-speed", BlindFightFogSpeed);
            yield return S("fs-no-charge-across-fog", NoChargeAcrossFog);
            yield return S("fs-low-light-doubles", LowLightDoubles);
            yield return S("fs-darkvision-edge", DarkvisionEdge);
            yield return S("fs-dark-blinds-ui", () => DarkBlinds(ui: true));
            yield return S("fs-dark-blinds-ai", () => DarkBlinds(ui: false));
            yield return S("fs-dark-archer-sees-lit-foe", DarkArcherSeesLitFoe);
            yield return S("fs-gaze-in-dim-light", GazeInDimLight);
            yield return S("fs-torch-radius", TorchRadius);
            yield return S("fs-light-spell-ui", () => LightSpell(ui: true));
            yield return S("fs-light-spell-ai", () => LightSpell(ui: false));
            yield return S("fs-dropped-torch-burns", DroppedTorchBurns);
            yield return S("fs-archon-lights-dark", ArchonLightsDark);
            yield return S("fs-hear-presence-ui", () => HearPresence(ui: true));
            yield return S("fs-hear-presence-ai", () => HearPresence(ui: false));
            yield return S("fs-hear-direction-by-10", HearDirectionBy10);
            yield return S("fs-pinpoint-by-20", PinpointBy20);
            yield return S("fs-struck-knows-square", StruckKnowsSquare);
            yield return S("fs-shot-gives-direction", ShotGivesDirection);
            yield return S("fs-spell-touch-tells", SpellTouchTells);
            yield return S("fs-spot-needs-new-chance", SpotNeedsNewChance);
            yield return S("fs-no-spot-into-fog", NoSpotIntoFog);
            yield return S("fs-unseen-flier-climbs-away", UnseenFlierClimbsAway);
            yield return S("fs-attack-reveals-square", AttackRevealsSquare);
            yield return S("fs-death-touch-tells", DeathTouchTells);
            yield return S("fs-spring-attack-pace", SpringAttackPace);
            yield return S("fs-phantom-fungus", PhantomFungus);
            yield return S("fs-hellcat-in-light", HellcatInLight);
            yield return S("fs-shadow-mastiff-daylight", ShadowMastiffDaylight);
            yield return S("fs-swarm-hunts-by-senses", SwarmHuntsBySenses);
            yield return S("fs-confused-nearest-noticed-ui", () => ConfusedNearestNoticed(ui: true));
            yield return S("fs-confused-nearest-noticed-ai", () => ConfusedNearestNoticed(ui: false));
            yield return S("fs-swarm-keeps-covered-prey", SwarmKeepsCoveredPrey);
            yield return S("fs-swarm-passes-sphere", SwarmPassesSphere);
            yield return S("fs-confused-tie-prefers-seen", ConfusedTiePrefersSeen);
            yield return S("fs-confused-warded-babbles", () => ConfusedWardedBabbles(prone: false));
            yield return S("fs-confused-warded-prone-babbles", () => ConfusedWardedBabbles(prone: true));
            yield return S("fs-defensive-weakest-noticed", DefensiveWeakestNoticed);
            yield return S("fs-charmed-nearest-noticed", CharmedNearestNoticed);
            yield return S("fs-fear-pauses-out-of-sight-ui", FearPausesUi);
            yield return S("fs-fear-pauses-out-of-sight-ai", FearPausesAi);
            yield return S("fs-fear-heard-then-lost-ai", FearHeardThenLost);
            yield return S("fs-fear-at-rest-keeps-away-ai", FearAtRestKeepsAway);
            yield return S("fs-blindsight", Blindsight);
            yield return S("fs-blindsight-silenced", BlindsightSilenced);
            yield return S("fs-blindsight-crosses-fog", BlindsightCrossesFog);
            yield return S("fs-eyeless-approach-ai", EyelessApproach);
            yield return S("fs-erinyes-sees-invisible", ErinyesSeesInvisible);
            yield return S("fs-tremorsense-flier", TremorsenseFlier);
            yield return S("fs-wolf-scent", WolfScent);
            yield return S("fs-grimlock-beyond-40", GrimlockBeyond40);
            yield return S("fs-true-seeing-fog", TrueSeeingFog);
            yield return S("fs-orc-in-daylight", OrcInDaylight);
            yield return S("fs-call-square-ui", () => CallSquare(ui: true));
            yield return S("fs-call-square-ai", () => CallSquare(ui: false));
            yield return S("fs-call-in-surprise-round", CallInSurpriseRound);
            yield return S("fs-call-silenced", CallSilenced);
            yield return S("fs-call-no-language", CallNoLanguage);
            yield return S("fs-attack-square-ai", AttackSquareAi);
            yield return S("fs-attack-empty-same-text", AttackEmptySameText);
            yield return S("fs-dark-random-square", DarkRandomSquare);
            yield return S("fs-ai-gives-up-square", GivesUpSquare);
            yield return S("fs-ai-loses-invisible-pc", () => LosesInvisiblePc(fair: true));
            yield return S("fs-ai-loses-invisible-pc-open", () => LosesInvisiblePc(fair: false));
            yield return S("fs-ai-swarm-costs-spell-once", SwarmCostsSpellOnce);
            yield return S("fs-ai-language-costs-spell-once", LanguageCostsSpellOnce);
            yield return S("fs-ai-breath-learns-immunity", () => BreathLearnsImmunity(fair: true));
            yield return S("fs-ai-breath-learns-immunity-open", () => BreathLearnsImmunity(fair: false));
            yield return S("fs-ai-fireball-immune-once", () => FireballImmuneOnce(fair: true));
            yield return S("fs-ai-fireball-immune-once-open", () => FireballImmuneOnce(fair: false));
            yield return S("fs-ai-burst-at-believed-square", () => BurstAtBelievedSquare(fair: true));
            yield return S("fs-ai-burst-at-believed-square-open", () => BurstAtBelievedSquare(fair: false));
            yield return S("fs-ai-counterspell-after-cast", () => CounterspellAfterCast(cast: true));
            yield return S("fs-ai-counterspell-before-cast", () => CounterspellAfterCast(cast: false));
            yield return S("fs-ai-goes-to-last-square", GoesToLastSquare);
            yield return S("fs-ai-no-flank-on-unseen", () => FlankOnUnseen(fair: true));
            yield return S("fs-ai-no-flank-on-unseen-open", () => FlankOnUnseen(fair: false));
            yield return S("fs-ai-walks-past-unseen", () => WalksPastUnseen(fair: true));
            yield return S("fs-ai-walks-past-unseen-open", () => WalksPastUnseen(fair: false));
            yield return S("fs-ai-spring-attack-past-unseen", () => SpringsPastUnseen(fair: true));
            yield return S("fs-ai-spring-attack-past-unseen-open", () => SpringsPastUnseen(fair: false));
            yield return S("fs-ai-picks-without-hp", () => PicksWithoutHitPoints(fair: true));
            yield return S("fs-ai-picks-without-hp-open", () => PicksWithoutHitPoints(fair: false));
            yield return S("fs-ai-learns-ac", () => LearnsArmorClass(fair: true));
            yield return S("fs-ai-learns-ac-open", () => LearnsArmorClass(fair: false));
            yield return S("fs-ai-swarm-learns-prey", SwarmLearnsPrey);
            yield return S("fs-ready-ignores-unseen-mover-ui", () => ReadyIgnoresUnseen(ui: true));
            yield return S("fs-ready-ignores-unseen-mover-ai", () => ReadyIgnoresUnseen(ui: false));
            yield return S("fs-counterspell-needs-sight-ui", CounterspellNeedsSightUi);
            yield return S("fs-counterspell-needs-sight-ai", CounterspellNeedsSightAi);
            yield return S("fs-counterspell-needs-components", CounterspellNeedsComponents);
            yield return S("fs-whirlwind-skips-unnoticed", WhirlwindSkipsUnnoticed);
            yield return S("fs-cleave-at-square", CleaveAtSquare);
            yield return S("fs-click-refused-at-far-square-ui", ClickRefusedAtFarSquare);
            yield return S("fs-held-touch-same-text-ui", () => HeldTouchSameText(ui: true));
            yield return S("fs-held-touch-same-text-ai", () => HeldTouchSameText(ui: false));
            yield return S("fs-no-grab-of-friend-ai", NoGrabOfFriend);
            yield return S("fs-attack-square-ui", AttackSquareUi);
            yield return S("fs-warning-names-known-ui", () => WarningNamesKnownUi(fair: true));
            yield return S("fs-warning-names-known-open-ui", () => WarningNamesKnownUi(fair: false));
            yield return S("fs-walks-past-unseen-ui", () => WalksPastUnseenUi(fair: true));
            yield return S("fs-walks-past-unseen-open-ui", () => WalksPastUnseenUi(fair: false));
            yield return S("fs-spring-attack-past-unseen-ui", () => SpringsPastUnseenUi(fair: true));
            yield return S("fs-spring-attack-past-unseen-open-ui", () => SpringsPastUnseenUi(fair: false));
            yield return S("fs-area-takes-unlisted-ui", () => AreaTakesUnlistedUi(fair: true));
            yield return S("fs-area-takes-unlisted-open-ui", () => AreaTakesUnlistedUi(fair: false));
            yield return S("fs-delay-after-unseen-dead-ui", DelayAfterUnseenDeadUi);
            yield return S("fs-dark-random-square-ui", DarkRandomSquareUi);
            yield return S("fs-spring-attack-at-square-ui", SpringAttackAtSquareUi);
            yield return S("fs-attack-big-foe-square-ui", AttackBigFoeSquareUi);
            yield return S("fs-dark-full-attack-finds-ui", DarkFullAttackFindsUi);
            yield return S("fs-held-touch-flier-ui", HeldTouchFlierUi);
            yield return S("fs-grope-ui", GropeUi);
            yield return S("fs-grope-ai", GropeAi);
            yield return S("fs-look-again-ui", LookAgainUi);
            yield return S("fs-look-again-ai", LookAgainAi);
            yield return S("fs-ray-at-square", RayAtSquare);
            yield return S("fs-trip-at-square-ui", () => TripAtSquare(ui: true));
            yield return S("fs-trip-at-square-ai", () => TripAtSquare(ui: false));
            yield return S("fs-grope-unarmed-ui", GropeUnarmedUi);
            yield return S("fs-grope-cancel-ui", GropeCancelUi);
            yield return S("fs-grope-summon-ai", GropeSummonAi);
            yield return S("fs-friend-at-square-trip", () => FriendAtSquare("trip"));
            yield return S("fs-friend-at-square-ray", () => FriendAtSquare("ray"));
            yield return S("fs-friend-at-square-touch", () => FriendAtSquare("touch"));
            yield return S("fs-ray-last-miss-ai", () => RayThenNoTarget(kills: false));
            yield return S("fs-ray-kills-next-ai", () => RayThenNoTarget(kills: true));
            yield return S("fs-cure-at-undead-ui", CureAtUndeadUi);
            yield return S("fs-start-hidden-goblins", StartHiddenGoblins);
            yield return S("fs-start-bright-no-roll", StartBrightNoRoll);
            yield return S("fs-start-gelatinous-cube", StartGelatinousCube);
            yield return S("fs-start-cloaker-waits", StartCloakerWaits);
            yield return S("fs-start-cloaker-moans", StartCloakerMoans);
            yield return S("fs-start-scent-aware-ui", () => StartScentAware(ui: true));
            yield return S("fs-start-scent-aware-ai", () => StartScentAware(ui: false));
            yield return S("fs-start-scent-warns-side", StartScentWarnsSide);
            yield return S("fs-start-grimlock-underground", StartGrimlockUnderground);
        }

        private static ScenarioDef S(string name, Func<ScenarioDef> build) => ScenarioCatalog.Safe("FairSightScenarios rules/" + name, build);

        private static ScenarioBuilder Rules(string id, string title, params string[] covers)
            => Scenario.Define(id, title).Tags("rules", "fair-sight").Covers("batch 17 step 3", "PC_NPC_PARITY").Covers(covers);

        // ── Helpers ─────────────────────────────────────────────────────

        private static void Sturdy(CharacterController c)
        {
            c.Stats.AdjustMaxHP(300);
            c.Stats.CurrentHP += 300;
        }

        private static ActorSource Fighter(string name, int level = 3) => ActorSource.Stats(() => RulesScenarios.Fighter(name, level));

        private static ActorSource Wizard(string name) => ActorSource.Stats(() => CastPipelineScenarios.Wizard(name, 5));

        /// <summary>One prepared <paramref name="spellId"/> (its slot of <paramref name="level"/>) and every other slot spent.</summary>
        private static void Only(CharacterController c, int level, string spellId)
        {
            CastPipelineScenarios.Prepare(c, level, spellId);
            CastPipelineScenarios.SpendAllBut(c, spellId);
        }

        /// <summary>A tracked spell on <paramref name="c"/>, as a cast would add it.</summary>
        private static void AddSpell(CharacterController c, string spellId)
            => c.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(spellId).Clone(), c.Stats.CharacterName, 10);

        private static void Note(ScenarioContext ctx, string key, object value) => ctx.Note(NotePrefix + key + "=" + value);

        private static Step Notes(string name, Action<ScenarioContext> write) => Step.Assert(name, ctx => { write(ctx); return true; });

        private static Func<TraceView, ExpectResult> Fact(string key, object want)
            => v =>
            {
                string prefix = NotePrefix + key + "=";
                TraceEvent n = v.Of("note").LastOrDefault(e => (e.Str("text") ?? "").StartsWith(prefix, StringComparison.Ordinal));
                if (n == null)
                    return ExpectResult.Inconclusive("no note " + key);
                string got = n.Str("text").Substring(prefix.Length);
                return got == want.ToString() ? ExpectResult.Pass(key + "=" + got, n.Seq) : ExpectResult.Fail(key + "=" + got + ", expected " + want, n.Seq);
            };

        private static Func<TraceView, ExpectResult> Casts(string by, string spellId, string target, int count)
            => v =>
            {
                List<TraceEvent> casts = v.Of("cast").Where(e => e.Str("by") == by && e.Str("spell") == spellId && (target == null || e.Str("target") == target)).ToList();
                string got = casts.Count + " cast(s) of " + spellId + " by " + by + (target != null ? " at " + target : "");
                return casts.Count == count ? ExpectResult.Pass(got) : ExpectResult.Fail(got + ", expected " + count);
            };

        private static Func<TraceView, ExpectResult> LogCount(string regex, int count)
            => v =>
            {
                int n = v.Log(regex).Count;
                return n == count ? ExpectResult.Pass(n + " line(s)") : ExpectResult.Fail(n + " line(s) matching " + regex + ", expected " + count);
            };

        private static Func<TraceView, ExpectResult> Marks(string kind, string key, int count)
            => v =>
            {
                int n = v.Specials(kind, key).Count;
                return n == count ? ExpectResult.Pass(key + ": " + n + " " + kind) : ExpectResult.Fail(key + ": " + n + " " + kind + " mark(s), expected " + count);
            };

        // ── rules/fs-incorporeal-seen-* ─────────────────────────────────

        /// <summary>
        /// An allip 25 ft. away is incorporeal: 50% of a weapon's hits pass through it, but it is no less visible for that (MM
        /// p.310-311), and a force spell always takes effect. The wizard's one spell is magic missile. Before step 3 the miss
        /// chance made the allip "unseen" and the spell was refused (CMB-078).
        /// </summary>
        private static ScenarioDef IncorporealSeen(bool ui)
        {
            ScenarioBuilder b = Rules(ui ? "rules/fs-incorporeal-seen-ui" : "rules/fs-incorporeal-seen-ai",
                    (ui ? "A Ui" : "An AI-run") + " wizard sees an incorporeal allip and aims magic missile at it (MM p.310-311, PHB p.175)", "CMB-078", "DR16")
                .MaxRounds(1)
                .Pc("mage", Wizard("Seeing Mage"), 5, 10, ui ? Control.Ui : Control.Ai)
                .Tweak("mage", c => { Only(c, 1, SpellNames.MAGIC_MISSILE); Sturdy(c); })
                .Pc("witness", Fighter("Witness"), 2, 14, Control.Ui)
                .Tweak("witness", Sturdy)
                .Npc("allip", "allip", 10, 10, Control.Idle)
                .Tweak("allip", Sturdy)
                .Initiative("witness", "mage", "allip")
                .Turn("witness", 1, Notes("sight", ctx =>
                {
                    CharacterController m = ctx.Get("mage"), a = ctx.Get("allip");
                    Note(ctx, "sees", m.CanVisuallyPerceive(a));
                    Note(ctx, "miss", a.GetMissChance(m));
                    Note(ctx, "concealment", a.GetConcealmentMissChance(m));
                }));
            if (ui)
                b = b.Turn("mage", 1, Step.Cast(SpellNames.MAGIC_MISSILE, "allip"));
            return b
                .Expect("The mage's turn is " + (ui ? "a Ui" : "an AI") + " turn", Expect.Controller("mage", ui ? "ui" : "ai"))
                .Expect("The allip is seen, with a 50% miss chance that is no concealment", Expect.All(Fact("sees", true), Fact("miss", 50), Fact("concealment", 0)))
                .Expect("Magic missile is cast at it", Casts("mage", SpellNames.MAGIC_MISSILE, "allip", 1))
                .Build();
        }

        // ── rules/fs-displaced-takes-aoo ────────────────────────────────

        /// <summary>
        /// A displaced goblin walks away from a fighter. Displacement's 50% is not total concealment (PHB p.223: it does not
        /// prevent being targeted), so the fighter gets its attack of opportunity; an invisible goblin beside it gives none
        /// (PHB p.152). Before step 3 both escaped it.
        /// </summary>
        private static ScenarioDef DisplacedTakesAoO()
        {
            return Rules("rules/fs-displaced-takes-aoo", "A displaced creature is seen and provokes; an invisible one does not (PHB p.223, p.152, p.137)", "CMB-078", "DR16")
                .MaxRounds(1)
                .Pc("guard", Fighter("Guard"), 10, 10, Control.Idle)
                .Tweak("guard", Sturdy)
                .Npc("displaced", "goblin_warrior", 11, 10, Control.Scripted)
                .Tweak("displaced", c => { Sturdy(c); AddSpell(c, SpellNames.DISPLACEMENT); })
                .Npc("invisible", "goblin_warrior", 9, 10, Control.Scripted)
                .Tweak("invisible", c =>
                {
                    Sturdy(c);
                    AddSpell(c, SpellNames.INVISIBILITY);
                    c.ApplyInvisibilityEffect(10, c, isMoving: false);
                })
                .Initiative("guard", "invisible", "displaced") // the guard first: a flat-footed creature makes no attack of opportunity
                .Turn("invisible", 1, Step.Move(6, 10))
                .Turn("displaced", 1, Step.Move(14, 10))
                .Expect("Both moves are made", Expect.All(Expect.StepStatus("invisible", 1, "Move", 0, "done"), Expect.StepStatus("displaced", 1, "Move", 0, "done")))
                .Expect("The guard takes its one attack of opportunity against the displaced goblin, none against the invisible one",
                    v => v.AoOs("guard", "displaced").Count == 1 && v.AoOs("guard", "invisible").Count == 0
                        ? ExpectResult.Pass("one, at the displaced goblin") : ExpectResult.Fail(v.AoOs("guard", "displaced").Count + " and " + v.AoOs("guard", "invisible").Count))
                .Build();
        }

        // ── rules/fs-blind-caster-* ─────────────────────────────────────

        private static ScenarioDef BlindCasterUi()
        {
            return Rules("rules/fs-blind-caster-ui", "A blinded controllable wizard cannot aim magic missile, but may touch a foe (PHB p.175, p.152)", "SPL-185", "PHB p.175")
                .MaxRounds(1)
                .Pc("mage", Wizard("Blind Mage"), 10, 10, Control.Ui)
                .Tweak("mage", c =>
                {
                    CastPipelineScenarios.Prepare(c, 1, SpellNames.MAGIC_MISSILE);
                    CastPipelineScenarios.AddWizardSlot(c, 1, SpellNames.SHOCKING_GRASP);
                    Sturdy(c);
                })
                .StartCondition("mage", CombatConditionType.Blinded, 10)
                .Npc("near", "goblin_warrior", 11, 10, Control.Idle)
                .Tweak("near", Sturdy)
                .StartCondition("near", CombatConditionType.Stunned, 10)
                .Npc("far", "goblin_warrior", 15, 10, Control.Idle)
                .Tweak("far", Sturdy)
                .Initiative("mage", "near", "far")
                .Force(20, 19, null, -1)
                .Force(100, 100, null, -1)
                .Turn("mage", 1, Step.Cast(SpellNames.MAGIC_MISSILE, "far"), Step.Cast(SpellNames.SHOCKING_GRASP, "near"))
                .Expect("The mage's turn is a Ui turn", Expect.Controller("mage", "ui"))
                .Expect("Magic missile is refused: the blinded mage sees no target", Expect.All(
                    Expect.StepStatus("mage", 1, "Cast", 0, "refused"), Casts("mage", SpellNames.MAGIC_MISSILE, null, 0)))
                .Expect("A touch needs no sight: shocking grasp is cast", Casts("mage", SpellNames.SHOCKING_GRASP, "near", 1))
                .Build();
        }

        private static ScenarioDef BlindCasterAi()
        {
            return Rules("rules/fs-blind-caster-ai", "A blinded AI wizard whose one spell is magic missile casts nothing (PHB p.175); a sighted one casts it", "SPL-185", "PHB p.175")
                .MaxRounds(1)
                .Npc("blind", "goblin_warrior", 15, 6, Control.Idle)
                .Tweak("blind", Sturdy)
                .Pc("mage", Wizard("Blind Mage"), 10, 10, Control.Ai)
                .Tweak("mage", c => { Only(c, 1, SpellNames.MAGIC_MISSILE); Sturdy(c); })
                .StartCondition("mage", CombatConditionType.Blinded, 10)
                .Pc("seer", Wizard("Seeing Mage"), 10, 4, Control.Ai)
                .Tweak("seer", c => { Only(c, 1, SpellNames.MAGIC_MISSILE); Sturdy(c); })
                .Initiative("mage", "seer", "blind")
                .Expect("Both mages' turns are AI turns", Expect.All(Expect.Controller("mage", "ai"), Expect.Controller("seer", "ai")))
                .Expect("The blinded mage casts nothing", Expect.None("cast", e => e.Str("by") == "mage"))
                .Expect("The sighted one casts magic missile", Casts("seer", SpellNames.MAGIC_MISSILE, "blind", 1))
                .Build();
        }

        // ── rules/fs-blinded-no-charge-* ────────────────────────────────

        private static ScenarioDef BlindedNoCharge(bool ui)
        {
            ScenarioBuilder b = Rules(ui ? "rules/fs-blinded-no-charge-ui" : "rules/fs-blinded-no-charge-ai",
                    (ui ? "A Ui" : "An AI-run") + " blinded fighter cannot charge; with its sight back it could (PHB p.155, R15)", "PHB p.155", "R15")
                .MaxRounds(1)
                .Pc("charger", Fighter("Charger"), 5, 10, ui ? Control.Ui : Control.Ai)
                .Tweak("charger", c => { Sturdy(c); RulesScenarios.StripArmor(c); })
                .StartCondition("charger", CombatConditionType.Blinded, 10)
                .Pc("witness", Fighter("Witness"), 2, 14, Control.Ui)
                .Tweak("witness", Sturdy)
                .Npc("goblin", "goblin_warrior", 9, 10, Control.Idle)
                .Tweak("goblin", Sturdy)
                .Initiative("witness", "charger", "goblin")
                .Turn("witness", 1, Notes("legality", ctx =>
                {
                    CharacterController c = ctx.Get("charger"), g = ctx.Get("goblin");
                    Note(ctx, "blinded", ctx.Gm.CanChargeTargetForAI(c, g));
                    c.RemoveCondition(CombatConditionType.Blinded);
                    Note(ctx, "sighted", ctx.Gm.CanChargeTargetForAI(c, g));
                    c.ApplyCondition(CombatConditionType.Blinded, 10, "Scenario");
                }));
            if (ui)
                b = b.Turn("charger", 1, Step.Charge("goblin")).Expect("The Charge step is refused", Expect.StepStatus("charger", 1, "Charge", 0, "refused"));
            return b
                .Expect("The charger's turn is " + (ui ? "a Ui" : "an AI") + " turn", Expect.Controller("charger", ui ? "ui" : "ai"))
                .Expect("The same charge is legal seeing and illegal blinded", Expect.All(Fact("blinded", false), Fact("sighted", true)))
                .Expect("No charge is made", LogCount("Charger (charges|makes a partial charge)", 0))
                .Build();
        }

        // ── rules/fs-unseen-ally-ranged-heal-refused ────────────────────

        private static ScenarioDef UnseenAllyRefused()
        {
            return Rules("rules/fs-unseen-ally-ranged-heal-refused", "A cleric cannot aim a ranged ally spell at an invisible ally it does not see; a touch spell reaches it (PHB p.175, p.245)", "SPL-185", "R14")
                .MaxRounds(2)
                .Pc("cleric", ActorSource.Stats(() => CastPipelineScenarios.Cleric("Cleric", 5)), 10, 10, Control.Ui)
                .Tweak("cleric", c =>
                {
                    CastPipelineScenarios.Prepare(c, 1, SpellNames.REMOVE_FEAR, 2);
                    CastPipelineScenarios.Prepare(c, 2, SpellNames.CURE_MODERATE_WOUNDS);
                    Sturdy(c);
                })
                .Pc("unseen", Fighter("Unseen"), 11, 10, Control.Idle)
                .Tweak("unseen", c =>
                {
                    Sturdy(c);
                    c.Stats.CurrentHP -= 50;
                    AddSpell(c, SpellNames.INVISIBILITY);
                    c.ApplyInvisibilityEffect(10, c, isMoving: false);
                })
                .Pc("seen", Fighter("Seen"), 13, 10, Control.Idle)
                .Tweak("seen", Sturdy)
                .Npc("goblin", "goblin_warrior", 19, 3, Control.Idle)
                .Initiative("cleric", "unseen", "seen", "goblin")
                .Turn("cleric", 1, Step.Cast(SpellNames.REMOVE_FEAR, "unseen"), Step.Cast(SpellNames.REMOVE_FEAR, "seen"))
                .Turn("cleric", 2, Step.Cast(SpellNames.CURE_MODERATE_WOUNDS, "unseen"))
                .Expect("Remove Fear at the invisible ally is refused and spends nothing; at the visible one it is cast", Expect.All(
                    Expect.StepStatus("cleric", 1, "Cast", 0, "refused"), Casts("cleric", SpellNames.REMOVE_FEAR, "unseen", 0), Casts("cleric", SpellNames.REMOVE_FEAR, "seen", 1)))
                .Expect("A touch spell needs no sight of it", Casts("cleric", SpellNames.CURE_MODERATE_WOUNDS, "unseen", 1))
                .Build();
        }

        // ── rules/fs-blinded-true-strike ────────────────────────────────

        private static ScenarioDef BlindedTrueStrike()
        {
            return Rules("rules/fs-blinded-true-strike", "True Strike takes away the 50% miss chance of a blinded attacker's own blindness (PHB p.296, p.152)", "CMB-337", "DR40")
                .MaxRounds(2)
                .Pc("striker", Fighter("Striker"), 10, 10, Control.Ui)
                .Tweak("striker", c => { Sturdy(c); RulesScenarios.StripOffHand(c); })
                .StartCondition("striker", CombatConditionType.Blinded, 10)
                .Npc("goblin", "goblin_warrior", 11, 10, Control.Idle)
                .Tweak("goblin", Sturdy)
                .Initiative("striker", "goblin")
                .Force(20, 18, null, -1)
                .Force(100, 1, null, -1)
                .Turn("striker", 1,
                    Notes("True Strike", ctx =>
                    {
                        CharacterController c = ctx.Get("striker");
                        c.gameObject.AddComponent<TrueStrikeEffect>().Initialize(c, ctx.Gm, ctx.Gm.CurrentRound);
                    }),
                    Step.Attack("goblin"))
                .Turn("striker", 2, Step.Attack("goblin"))
                .Expect("With True Strike the attack hits though the d% shows 1", v =>
                    v.Attacks("striker", "goblin", false, 1).Count == 1 && v.Attacks("striker", "goblin", false, 1)[0].Bool("hit")
                        ? ExpectResult.Pass("hit") : ExpectResult.Fail("no hit in round 1"))
                .Expect("Without it the next hit is lost to the attacker's own blindness", v =>
                    v.Attacks("striker", "goblin", false, 2).Count == 1 && v.Attacks("striker", "goblin", false, 2)[0].Bool("conceal")
                        ? ExpectResult.Pass("missed by concealment") : ExpectResult.Fail("round 2 was not lost to the miss chance"))
                .Build();
        }

        // ── rules/fs-blink-ray-one-roll ─────────────────────────────────

        private static ScenarioDef BlinkRayOneRoll()
        {
            return Rules("rules/fs-blink-ray-one-roll", "A ray at a blinking creature rolls Blink's 50% once, for the spell, not again for the touch (PHB p.206)", "CMB-078", "SPL-379", "PHB p.206")
                .MaxRounds(1)
                .RecordDice()
                .Pc("mage", Wizard("Ray Mage"), 5, 10, Control.Ui)
                .Tweak("mage", c => { Only(c, 1, SpellNames.RAY_OF_ENFEEBLEMENT); Sturdy(c); })
                .Npc("blinker", "goblin_warrior", 9, 10, Control.Idle)
                .Tweak("blinker", c => { Sturdy(c); AddSpell(c, SpellNames.BLINK); })
                .Initiative("mage", "blinker")
                .Force(20, 19, null, -1)
                .Force(100, 60, BlinkCastRules.TargetDiceContext, -1)
                .Force(100, 1, null, -1)
                .Turn("mage", 1, Step.Cast(SpellNames.RAY_OF_ENFEEBLEMENT, "blinker"))
                .Expect("The ray is cast at the blinking goblin", Casts("mage", SpellNames.RAY_OF_ENFEEBLEMENT, "blinker", 1))
                .Expect("One d% is rolled, the spell's own", v =>
                {
                    List<TraceEvent> dice = v.Of("dice").Where(e => e.Int("sides") == 100).ToList();
                    return dice.Count == 1 && (dice[0].Str("ctx") ?? "").Contains(BlinkCastRules.TargetDiceContext)
                        ? ExpectResult.Pass("one, " + dice[0].Str("ctx")) : ExpectResult.Fail(dice.Count + " d%: " + string.Join(", ", dice.Select(d => d.Str("ctx"))));
                })
                .Expect("The ray strikes", LogCount("is enfeebled by Ray Mage", 1))
                .Build();
        }

        // ── rules/fs-gazer-spares-allies-ui ─────────────────────────────

        private static ScenarioDef GazerSparesAlliesUi()
        {
            return Rules("rules/fs-gazer-spares-allies-ui", "A controllable gazer turns its gaze off, and nobody saves; on again, foe and ally do (DMG p.294, MM p.310)", "CRE-470", "DMG p.294")
                .MaxRounds(2)
                .Pc("gazer", Fighter("Gazer", 5), 12, 9, Control.Ui)
                .Tweak("gazer", c => { Sturdy(c); c.ConfigureAuraAbility(NPCDatabase.Get("basilisk").AuraAbility); })
                .Pc("ally", Fighter("Ally"), 12, 11, Control.Idle)
                .Tweak("ally", Sturdy)
                .Npc("foe", "goblin_warrior", 9, 9, Control.Idle)
                .Tweak("foe", Sturdy)
                .Initiative("gazer", "ally", "foe")
                .Force(20, 20, GazeRules.SaveDiceContext, -1)
                .Force(100, 60, GazeRules.AvertDiceContext, -1)
                .Turn("gazer", 1, Step.GazeStance(GazeRules.GazeOffVariant), Notes("off", ctx =>
                {
                    CharacterController g = ctx.Get("gazer");
                    Note(ctx, "off", g.GazeTurnedOff);
                    Note(ctx, "off.sees", g.CanVisuallyPerceive(ctx.Get("foe")));
                    Note(ctx, "off.active", new ActiveGazeActionExecutor().CanStart(g).Ok);
                }))
                .Turn("gazer", 2, Notes("round 1", ctx => Note(ctx, "r1.off", ctx.Get("gazer").GazeTurnedOff)), Step.GazeStance(GazeRules.GazeOnVariant))
                .Expect("The gazer's turn is a Ui turn", Expect.Controller("gazer", "ui"))
                .Expect("Both choices are taken", Expect.All(Expect.StepStatus("gazer", 1, "GazeStance", 0, "done"), Expect.StepStatus("gazer", 2, "GazeStance", 0, "done")))
                .Expect("Off: the gazer still sees, has no active gaze, and it stays off to its next turn",
                    Expect.All(Fact("off", true), Fact("off.sees", true), Fact("off.active", false), Fact("r1.off", true)))
                .Expect("Ally and foe save once each, in round 2 only, after it is on again", Expect.All(
                    Marks(SpecialTrace.GazeSave, "ally", 1), Marks(SpecialTrace.GazeSave, "foe", 1),
                    v => v.Specials(SpecialTrace.GazeSave, "ally").Concat(v.Specials(SpecialTrace.GazeSave, "foe")).All(m => m.Round == 2)
                        ? ExpectResult.Pass("round 2") : ExpectResult.Fail("a save in round 1")))
                .Build();
        }

        /// <summary>
        /// Two AI gazers, one of them blinded. In round 1 the only foe is invisible: the seeing gazer turns its gaze off to spare
        /// its ally (AIService.TryChooseGazeSwitchForAI). At the start of round 2 the foe is in sight and would lose more than the
        /// averting ally, so the gaze comes back on. The blinded gazer has no gaze to switch (DR39).
        /// </summary>
        private static ScenarioDef GazerSparesAlliesAi()
        {
            void MakeGazer(CharacterController c) { Sturdy(c); c.ConfigureAuraAbility(NPCDatabase.Get("basilisk").AuraAbility); }
            return Rules("rules/fs-gazer-spares-allies-ai", "An AI gazer turns its gaze off while only an ally would meet it, and on for a foe; a blinded one switches nothing (DMG p.294, p.302)", "CRE-470", "CMB-428", "DR39")
                .Information(InformationMode.Open) // under fair information the hit points it guesses for its foes weigh less than the true ones of its own side (batch 17 step 20b)
                .MaxRounds(2)
                .Pc("witness", Fighter("Witness"), 19, 3, Control.Ui)
                .Tweak("witness", Sturdy)
                .Pc("gazer", Fighter("Sparing Gazer", 5), 12, 9, Control.Ai)
                .Tweak("gazer", MakeGazer)
                .Pc("blind", Fighter("Blind Gazer", 5), 14, 11, Control.Ai)
                .Tweak("blind", MakeGazer)
                .StartCondition("blind", CombatConditionType.Blinded, 10)
                .Pc("ally", Fighter("Ally"), 12, 11, Control.Idle)
                .Tweak("ally", Sturdy)
                .Npc("foe", "goblin_warrior", 9, 9, Control.Idle)
                .Tweak("foe", c =>
                {
                    Sturdy(c);
                    AddSpell(c, SpellNames.INVISIBILITY);
                    c.ApplyInvisibilityEffect(10, c, isMoving: false);
                })
                .Initiative("witness", "gazer", "blind", "ally", "foe")
                .Force(20, 20, GazeRules.SaveDiceContext, -1)
                .Force(100, 60, GazeRules.AvertDiceContext, -1)
                .Turn("witness", 2, Notes("the foe appears", ctx =>
                {
                    Note(ctx, "r1.off", ctx.Get("gazer").GazeTurnedOff);
                    CharacterController foe = ctx.Get("foe");
                    foe.StatusEffectManager.RemoveEffectsBySpellId(SpellNames.INVISIBILITY);
                    foe.ClearInvisibilityEffect();
                }))
                .Expect("The gazers' turns are AI turns", Expect.All(Expect.Controller("gazer", "ai"), Expect.Controller("blind", "ai")))
                .Expect("Round 1, no foe in sight: off", Expect.All(Fact("r1.off", true), LogCount("Sparing Gazer turns its .* off", 1)))
                .Expect("Round 2, a foe that would lose more: on again", LogCount("Sparing Gazer turns its .* on again", 1))
                .Expect("The blinded gazer switches nothing", LogCount("Blind Gazer turns its", 0))
                .Build();
        }

        // ── rules/fs-invisible-gazer-no-avert-ai ────────────────────────

        private static ScenarioDef InvisibleGazerNoAvertAi()
        {
            return Rules("rules/fs-invisible-gazer-no-avert-ai", "An AI fighter with See Invisibility keeps its eyes open before an invisible basilisk, which has no gaze, and averts them once it is visible (DMG p.294, MM p.310)", "CRE-471", "R18", "DMG p.294")
                .MaxRounds(2)
                .Pc("witness", Fighter("Witness"), 19, 3, Control.Ui)
                .Tweak("witness", Sturdy)
                .Pc("seer", Fighter("Seer"), 9, 9, Control.Ai)
                .Tweak("seer", c => { Sturdy(c); c.ApplySeeInvisibilityEffect(100, c); })
                .Npc("bas", "basilisk", 10, 9, Control.Idle)
                .Tweak("bas", c => { Sturdy(c); AddSpell(c, SpellNames.INVISIBILITY); })
                .Initiative("seer", "witness", "bas")
                .Force(20, 20, GazeRules.SaveDiceContext, -1)
                .Turn("witness", 1, Notes("round 1", ctx =>
                {
                    CharacterController s = ctx.Get("seer"), b = ctx.Get("bas");
                    Note(ctx, "r1.sees", s.CanVisuallyPerceive(b) && b.HasActiveInvisibilityEffect);
                    Note(ctx, "r1.stance", s.GazeStance);
                    b.StatusEffectManager.RemoveEffectsBySpellId(SpellNames.INVISIBILITY);
                }))
                .Turn("witness", 2, Notes("round 2", ctx => Note(ctx, "r2.stance", ctx.Get("seer").GazeStance)))
                .Expect("The seer's turns are AI turns", Expect.Controller("seer", "ai"))
                .Expect("Round 1: it sees the invisible basilisk and does not avert its eyes", Expect.All(Fact("r1.sees", true), Fact("r1.stance", "Normal")))
                .Expect("Round 2: the basilisk is visible, so the seer saves and then averts its eyes", Expect.All(Fact("r2.stance", "Averted"),
                    Marks(SpecialTrace.GazeSave, "seer", 1), v => v.Specials(SpecialTrace.GazeSave, "seer").All(m => m.Round == 2)
                        ? ExpectResult.Pass("round 2") : ExpectResult.Fail("a save in round 1")))
                .Build();
        }

        // ── rules/fs-sphere-members-see ─────────────────────────────────

        private static ScenarioDef SphereMembersSee()
        {
            return Rules("rules/fs-sphere-members-see", "Members of one Invisibility Sphere see each other and aim spells at each other; an outsider sees neither (PHB p.245)", "SPL-431", "R14")
                .MaxRounds(2)
                .Pc("mage", Wizard("Sphere Mage"), 5, 10, Control.Ui)
                .Tweak("mage", c => { Only(c, 3, SpellNames.INVISIBILITY_SPHERE); Sturdy(c); })
                .Pc("cleric", ActorSource.Stats(() => CastPipelineScenarios.Cleric("Sphere Cleric", 5)), 6, 10, Control.Ui)
                .Tweak("cleric", c => { Only(c, 1, SpellNames.REMOVE_FEAR); Sturdy(c); })
                .Npc("goblin", "goblin_warrior", 12, 10, Control.Idle)
                .Tweak("goblin", Sturdy)
                .Initiative("mage", "cleric", "goblin")
                .Turn("mage", 1, Step.Cast(SpellNames.INVISIBILITY_SPHERE, "mage"))
                .Turn("cleric", 1, Notes("sight", ctx =>
                {
                    CharacterController m = ctx.Get("mage"), c = ctx.Get("cleric"), g = ctx.Get("goblin");
                    Note(ctx, "invisible", m.HasActiveInvisibilityEffect && c.HasActiveInvisibilityEffect);
                    Note(ctx, "members", c.CanVisuallyPerceive(m) && m.CanVisuallyPerceive(c));
                    Note(ctx, "outsider", g.CanVisuallyPerceive(m) || g.CanVisuallyPerceive(c));
                }), Step.Cast(SpellNames.REMOVE_FEAR, "mage"))
                .Expect("Both are invisible; they see each other, the goblin sees neither", Expect.All(Fact("invisible", true), Fact("members", true), Fact("outsider", false)))
                .Expect("The cleric casts Remove Fear at the invisible mage", Casts("cleric", SpellNames.REMOVE_FEAR, "mage", 1))
                .Build();
        }

        // ── rules/fs-sphere-left ────────────────────────────────────────

        /// <summary>
        /// The mage's sphere takes in two fighters and an idle ally. The goblin sees none of them, and an attack of its own on a
        /// member would have the 50% miss chance (SPL-429). The walker steps out and back on its own turn: visible, and it stays so.
        /// The pushed one is moved out and back by force. In round 2 the mage walks off and leaves the last member visible.
        /// </summary>
        private static ScenarioDef SphereLeft()
        {
            void Record(ScenarioContext ctx, string key, string who)
            {
                CharacterController c = ctx.Get(who), g = ctx.Get("goblin");
                Note(ctx, key, (g.CanVisuallyPerceive(c) ? "seen" : "unseen") + " " + c.GetConcealmentMissChance(g) + " " + c.GetInvisibleAttackerBonus(g));
            }
            return Rules("rules/fs-sphere-left", "Whoever leaves an Invisibility Sphere is visible at once and stays so; the members inside have total concealment (PHB p.245, p.152)", "SPL-429", "SPL-430")
                .MaxRounds(2)
                .Pc("mage", Wizard("Sphere Mage"), 5, 10, Control.Ui)
                .Tweak("mage", c => { Only(c, 3, SpellNames.INVISIBILITY_SPHERE); Sturdy(c); })
                .Pc("walker", Fighter("Walker"), 6, 10, Control.Ui)
                .Tweak("walker", Sturdy)
                .Pc("pushed", Fighter("Pushed"), 5, 11, Control.Ui)
                .Tweak("pushed", Sturdy)
                .Pc("stayer", Fighter("Stayer"), 4, 10, Control.Idle)
                .Tweak("stayer", Sturdy)
                .Npc("goblin", "goblin_warrior", 18, 10, Control.Idle)
                .Tweak("goblin", Sturdy)
                .Initiative("mage", "walker", "pushed", "stayer", "goblin")
                .Turn("mage", 1, Step.Cast(SpellNames.INVISIBILITY_SPHERE, "mage"), Notes("inside", ctx =>
                {
                    Record(ctx, "in.walker", "walker");
                    Record(ctx, "in.pushed", "pushed");
                    Record(ctx, "in.stayer", "stayer");
                }))
                .Turn("walker", 1, Step.Move(9, 10), Step.Move(6, 10), Notes("back", ctx => Record(ctx, "back.walker", "walker")))
                .Turn("pushed", 1, Notes("pushed", ctx =>
                {
                    CharacterController p = ctx.Get("pushed");
                    p.MoveToCell(ctx.Gm.Grid.GetCell(5, 14), markAsMoved: false, forced: true);
                    p.MoveToCell(ctx.Gm.Grid.GetCell(5, 11), markAsMoved: false, forced: true);
                    Record(ctx, "back.pushed", "pushed");
                    Record(ctx, "back.stayer", "stayer");
                }))
                .Turn("mage", 2, Step.Move(5, 5), Notes("the mage is gone", ctx =>
                {
                    Record(ctx, "left.stayer", "stayer");
                    Record(ctx, "left.mage", "mage");
                }))
                .Expect("Inside, every member is unseen, with the 50% miss chance and the +2", Expect.All(
                    Fact("in.walker", "unseen 50 2"), Fact("in.pushed", "unseen 50 2"), Fact("in.stayer", "unseen 50 2")))
                .Expect("The walker's two moves are made", Expect.All(Expect.StepStatus("walker", 1, "Move", 0, "done"), Expect.StepStatus("walker", 1, "Move", 1, "done")))
                .Expect("Back in the area on the same turn, the walker and the pushed one are visible; the one that stayed is not", Expect.All(
                    Fact("back.walker", "seen 0 0"), Fact("back.pushed", "seen 0 0"), Fact("back.stayer", "unseen 50 2")))
                .Expect("The mage takes the sphere along: the member left behind is visible, the mage is not", Expect.All(
                    Fact("left.stayer", "seen 0 0"), Fact("left.mage", "unseen 50 2")))
                .Expect("Each loses its invisibility once", LogCount("Invisibility Sphere fades \\(stepped out of the sphere\\)", 3))
                .Build();
        }

        // ── rules/fs-purge-reveals-* ────────────────────────────────────

        /// <summary>
        /// A Ui cleric 5 casts Invisibility Purge (25 ft.) with a goblin under Invisibility 20 ft. away and one under Greater
        /// Invisibility beyond the area. The near one is seen and struck with no miss chance, but its spell runs on: when the
        /// cleric walks away it is unseen again. The cleric walks on until the area takes in the far one.
        /// </summary>
        private static ScenarioDef PurgeRevealsUi()
        {
            void Record(ScenarioContext ctx, string key)
            {
                CharacterController f = ctx.Get("fighter");
                foreach (string who in new[] { "near", "far" })
                {
                    CharacterController g = ctx.Get(who);
                    Note(ctx, key + "." + who, (f.CanVisuallyPerceive(g) ? "seen " : "unseen ") + g.GetConcealmentMissChance(f) + " " + g.GetInvisibleAttackerBonus(f) + " " + g.HasActiveInvisibilityEffect);
                }
            }
            return Rules("rules/fs-purge-reveals-ui", "Invisibility Purge shows the invisible inside its area, which moves with the caster, and ends no spell (PHB p.245)", "SPL-428", "SPL-192")
                .MaxRounds(2)
                .Pc("cleric", ActorSource.Stats(() => CastPipelineScenarios.Cleric("Purging Cleric", 5)), 5, 10, Control.Ui)
                .Tweak("cleric", c => { Only(c, 3, SpellNames.INVISIBILITY_PURGE); Sturdy(c); })
                .Pc("fighter", Fighter("Fighter"), 8, 10, Control.Ui)
                .Tweak("fighter", c => { Sturdy(c); RulesScenarios.StripOffHand(c); })
                .Npc("near", "goblin_warrior", 9, 10, Control.Idle)
                .Tweak("near", c => { Sturdy(c); AddSpell(c, SpellNames.INVISIBILITY); })
                .Npc("far", "goblin_warrior", 14, 4, Control.Idle)
                .Tweak("far", c => { Sturdy(c); AddSpell(c, SpellNames.GREATER_INVISIBILITY); })
                .Initiative("cleric", "fighter", "near", "far")
                .Force(20, 18, null, -1)
                .Force(100, 1, null, -1) // a miss chance would lose every hit
                .Turn("cleric", 1, Notes("before", ctx => Record(ctx, "before")), Step.Cast(SpellNames.INVISIBILITY_PURGE, "cleric"), Notes("after", ctx => Record(ctx, "after")))
                .Turn("fighter", 1, Step.Attack("near"))
                .Turn("cleric", 2, Step.Move(8, 7), Step.Move(11, 4), Notes("moved", ctx => Record(ctx, "moved")))
                .Expect("The cleric's turn is a Ui turn", Expect.Controller("cleric", "ui"))
                .Expect("Both are unseen before", Expect.All(Fact("before.near", "unseen 50 2 True"), Fact("before.far", "unseen 50 2 True")))
                .Expect("After the cast the near one is seen, its spell still on it; the far one is not", Expect.All(
                    Fact("after.near", "seen 0 0 True"), Fact("after.far", "unseen 50 2 True"), LogCount("1 creature\\(s\\) revealed", 1)))
                .Expect("The fighter hits the near one: no miss chance", v => v.Attacks("fighter", "near", false, 1).Count == 1 && v.Attacks("fighter", "near", false, 1)[0].Bool("hit")
                    ? ExpectResult.Pass("hit") : ExpectResult.Fail("no hit"))
                .Expect("The cleric walks: the near one is unseen again, the far one seen", Expect.All(Fact("moved.near", "unseen 50 2 True"), Fact("moved.far", "seen 0 0 True")))
                .Build();
        }

        /// <summary>
        /// The same rule without a player: a cleric on the NPC turn path purges, and the AI mage beside it, which had no target
        /// for its only spell, aims magic missile at the invisible goblin it now sees.
        /// </summary>
        private static ScenarioDef PurgeRevealsAi()
        {
            return Rules("rules/fs-purge-reveals-ai", "An Invisibility Purge cast on the NPC path shows an invisible foe to an AI mage, which casts at it (PHB p.245, p.175)", "SPL-428", "R14")
                .MaxRounds(2)
                .Pc("mage", Wizard("Purge Mage"), 4, 9, Control.Ai)
                .Tweak("mage", c => { Only(c, 1, SpellNames.MAGIC_MISSILE); Sturdy(c); })
                .Pc("cleric", ActorSource.Stats(() => CastPipelineScenarios.Cleric("Purge Cleric", 5)), 5, 10, Control.Scripted)
                .Tweak("cleric", c => { Only(c, 3, SpellNames.INVISIBILITY_PURGE); Sturdy(c); })
                .Npc("goblin", "goblin_warrior", 9, 10, Control.Idle)
                .Tweak("goblin", c => { Sturdy(c); AddSpell(c, SpellNames.INVISIBILITY); })
                .Initiative("mage", "cleric", "goblin")
                .Force(20, 1, null, -1) // no Listen check pinpoints the goblin
                .Turn("cleric", 1, Notes("before", ctx => Note(ctx, "before", ctx.Get("mage").CanVisuallyPerceive(ctx.Get("goblin")))),
                    Step.Cast(SpellNames.INVISIBILITY_PURGE, "cleric"), Notes("after", ctx => Note(ctx, "after", ctx.Get("mage").CanVisuallyPerceive(ctx.Get("goblin")))))
                .Expect("The mage's turns are AI turns, the cleric's go the NPC path", Expect.All(Expect.Controller("mage", "ai"), Expect.Controller("cleric", "scripted")))
                .Expect("The goblin is unseen before the purge and seen after it", Expect.All(Fact("before", false), Fact("after", true)))
                .Expect("The mage casts magic missile at it in round 2 only", v =>
                {
                    List<TraceEvent> casts = v.Of("cast").Where(e => e.Str("by") == "mage" && e.Str("spell") == SpellNames.MAGIC_MISSILE && e.Str("target") == "goblin").ToList();
                    return casts.Count == 1 && casts[0].Round == 2 ? ExpectResult.Pass("one, in round 2") : ExpectResult.Fail(string.Join(", ", casts.Select(c => "round " + c.Round)));
                })
                .Build();
        }

        // ── rules/fs-touch-hides-unseen-foe ─────────────────────────────

        private static ScenarioDef TouchHidesUnseenFoe()
        {
            bool Offered(ScenarioContext ctx, string who)
            {
                CharacterController m = ctx.Get("mage"), t = ctx.Get(who);
                return ctx.Gm.GetSpellTargetsInCell(m, ctx.Gm.Grid.GetCell(t.GridPosition), SpellDatabase.GetSpell(SpellNames.SHOCKING_GRASP)).Contains(t);
            }
            return Rules("rules/fs-touch-hides-unseen-foe", "The target squares of a touch spell leave out an adjacent invisible foe that nobody noticed (PHB p.175, DMG p.295)", "SPL-185", "R14")
                .MaxRounds(1)
                .Pc("mage", Wizard("Touch Mage"), 10, 10, Control.Ui)
                .Tweak("mage", c => { Only(c, 1, SpellNames.SHOCKING_GRASP); Sturdy(c); })
                .Npc("unseen", "goblin_warrior", 11, 10, Control.Idle)
                .Tweak("unseen", c =>
                {
                    Sturdy(c);
                    AddSpell(c, SpellNames.INVISIBILITY);
                    c.ApplyInvisibilityEffect(10, c, isMoving: false);
                })
                .Npc("seen", "goblin_warrior", 9, 10, Control.Idle)
                .Tweak("seen", Sturdy)
                .Initiative("mage", "unseen", "seen")
                .Force(20, 1, null, -1) // the unseen goblin does nothing anybody could notice
                .Turn("mage", 1, Notes("squares", ctx =>
                {
                    Note(ctx, "pinpointed", ctx.Get("mage").HasPinpointed(ctx.Get("unseen")));
                    Note(ctx, "unseen", Offered(ctx, "unseen"));
                    Note(ctx, "seen", Offered(ctx, "seen"));
                    Note(ctx, "legal", SpellTargetingService.CanSeeOrTouch(ctx.Get("mage"), ctx.Get("unseen"), SpellDatabase.GetSpell(SpellNames.SHOCKING_GRASP)));
                }))
                .Expect("The seen goblin's square is offered, the unnoticed one's is not, though a touch there is legal",
                    Expect.All(Fact("pinpointed", false), Fact("seen", true), Fact("unseen", false), Fact("legal", true)))
                .Build();
        }

        // ── rules/fs-blinded-no-halt-undead ─────────────────────────────

        private static ScenarioDef BlindedNoHaltUndead()
        {
            return Rules("rules/fs-blinded-no-halt-undead", "Halt Undead targets creatures, so a blinded wizard halts none; seeing again, it halts the skeleton (PHB p.238, p.175)", "SPL-185", "R14")
                .MaxRounds(2)
                .Pc("mage", Wizard("Halting Mage"), 5, 10, Control.Ui)
                .Tweak("mage", c => { CastPipelineScenarios.Prepare(c, 3, SpellNames.HALT_UNDEAD); CastPipelineScenarios.AddWizardSlot(c, 3, SpellNames.HALT_UNDEAD); Sturdy(c); })
                .StartCondition("mage", CombatConditionType.Blinded, 10)
                .Npc("skeleton", "skeleton_human_warrior", 12, 10, Control.Idle)
                .Tweak("skeleton", Sturdy)
                .Initiative("mage", "skeleton")
                .Turn("mage", 1, Step.Cast(SpellNames.HALT_UNDEAD, "skeleton"), Notes("blinded", ctx => Note(ctx, "blinded", ctx.Get("skeleton").HasCondition(CombatConditionType.Paralyzed))))
                .Turn("mage", 2, Notes("sight back", ctx => ctx.Get("mage").RemoveCondition(CombatConditionType.Blinded)),
                    Step.Cast(SpellNames.HALT_UNDEAD, "skeleton"), Notes("sighted", ctx => Note(ctx, "sighted", ctx.Get("skeleton").HasCondition(CombatConditionType.Paralyzed))))
                .Expect("Blinded it halts nothing, sighted the skeleton", Expect.All(Fact("blinded", false), Fact("sighted", true)))
                .Build();
        }

        // ── rules/fs-stance-holds-* ─────────────────────────────────────

        private static ScenarioDef StanceHolds(bool ui)
        {
            void Record(ScenarioContext ctx, string key)
            {
                CharacterController c = ctx.Get("averter");
                Note(ctx, key + ".stance", c.GazeStance);
                Note(ctx, key + ".pending", c.PendingGazeStance.HasValue ? c.PendingGazeStance.Value.ToString() : "none");
                Note(ctx, key + ".miss", ctx.Get("bas").GetMissChance(c));
            }
            return Rules(ui ? "rules/fs-stance-holds-ui" : "rules/fs-stance-holds-ai",
                    "A gaze stance holds for the round: a looser one, chosen on " + (ui ? "a Ui" : "an AI-path") + " turn, starts just before the next save (DMG p.294, MM p.310)", "CRE-469", "DR38")
                .MaxRounds(3)
                .Npc("bas", "basilisk", 12, 9, Control.Idle)
                .Tweak("bas", Sturdy)
                .Pc("averter", Fighter("Averter"), 9, 9, ui ? Control.Ui : Control.Scripted)
                .Tweak("averter", Sturdy)
                .Initiative("averter", "bas")
                .Force(20, 20, GazeRules.SaveDiceContext, -1)
                .Force(100, 50, GazeRules.AvertDiceContext, -1)
                .Turn("averter", 1, Step.GazeStance(GazeRules.AvertedVariant), Notes("r1", ctx => Record(ctx, "r1")))
                .Turn("averter", 2, Step.GazeStance(GazeRules.NormalVariant), Notes("r2", ctx => Record(ctx, "r2")))
                .Turn("averter", 3, Notes("r3", ctx => Record(ctx, "r3")))
                .Expect("The averter's turns take the expected path", Expect.Controller("averter", ui ? "ui" : "scripted"))
                .Expect("Averting, the stricter stance, takes effect at once", Expect.All(Fact("r1.stance", "Averted"), Fact("r1.pending", "none"), Fact("r1.miss", 20)))
                .Expect("After its round 2 save it chooses to look normally: the 20% holds for the round", Expect.All(
                    Expect.StepStatus("averter", 2, "GazeStance", 0, "done"), Fact("r2.stance", "Averted"), Fact("r2.pending", "Normal"), Fact("r2.miss", 20)))
                .Expect("From the start of round 3 it looks normally", Expect.All(Fact("r3.stance", "Normal"), Fact("r3.pending", "none"), Fact("r3.miss", 0)))
                .Expect("Round 1 a save, round 2 averted, round 3 a save: no save escaped, no stance dropped in between",
                    Expect.All(Marks(SpecialTrace.GazeSave, "averter", 2), Marks(SpecialTrace.GazeAvert, "averter", 1)))
                .Build();
        }

        // ── rules/fs-blinded-no-scroll-* ────────────────────────────────

        private static readonly string ArmorScroll = ScrollFactory.GenerateScrollId(SpellNames.MAGE_ARMOR, "Arcane");

        /// <summary>Every slot spent and one scroll of mage armor, a spell that needs no sight of its target.</summary>
        private static void OnlyTheScroll(CharacterController c)
        {
            CastPipelineScenarios.EmptyPack(c);
            foreach (SpellSlot slot in c.Spellcasting.SpellSlots)
                slot.IsUsed = true;
            c.Spellcasting.SyncPreparedSpellsFromSlots();
            CastPipelineScenarios.GiveItem(c, ArmorScroll);
            Sturdy(c);
        }

        private static ScenarioDef BlindedNoScrollUi()
        {
            return Rules("rules/fs-blinded-no-scroll-ui", "A blinded controllable wizard cannot read a scroll of mage armor; seeing again, it reads it (DMG p.238, p.300)", "ITM-512", "DMG p.238")
                .MaxRounds(2)
                .Pc("mage", Wizard("Scroll Mage"), 5, 10, Control.Ui)
                .Tweak("mage", OnlyTheScroll)
                .StartCondition("mage", CombatConditionType.Blinded, 10)
                .Npc("goblin", "goblin_warrior", 17, 10, Control.Idle)
                .Initiative("mage", "goblin")
                .Turn("mage", 1, Step.UseItem(ArmorScroll, "mage"))
                .Turn("mage", 2, Notes("sight back", ctx => ctx.Get("mage").RemoveCondition(CombatConditionType.Blinded)), Step.UseItem(ArmorScroll, "mage"))
                .Expect("Blinded: the scroll is refused, and nothing is cast", Expect.All(Expect.StepStatus("mage", 1, "UseItem", 0, "refused"),
                    v => v.Log("reads Scroll").Any(e => e.Round == 1) ? ExpectResult.Fail("read in round 1") : ExpectResult.Pass("not read in round 1")))
                .Expect("Seeing: the scroll is read", Expect.All(Expect.StepStatus("mage", 2, "UseItem", 0, "done"), LogCount("Scroll Mage reads Scroll of Mage Armor", 1)))
                .Build();
        }

        private static ScenarioDef BlindedNoScrollAi()
        {
            return Rules("rules/fs-blinded-no-scroll-ai", "On the AI path a blinded wizard cannot read a scroll of mage armor either; seeing again, it reads it (DMG p.238, p.300)", "ITM-512", "DMG p.238")
                .MaxRounds(2)
                .Pc("mage", Wizard("Scroll Mage"), 5, 10, Control.Scripted)
                .Tweak("mage", OnlyTheScroll)
                .StartCondition("mage", CombatConditionType.Blinded, 10)
                .Npc("goblin", "goblin_warrior", 17, 10, Control.Idle)
                .Initiative("mage", "goblin")
                .Turn("mage", 1, Notes("offers", ctx => Note(ctx, "offers.blind", OffersScroll(ctx.Get("mage")))), Step.ActionItem(ActionIds.UseItem, ArmorScroll, "mage"))
                .Turn("mage", 2, Notes("sight back", ctx =>
                {
                    ctx.Get("mage").RemoveCondition(CombatConditionType.Blinded);
                    Note(ctx, "offers.sighted", OffersScroll(ctx.Get("mage")));
                }), Step.ActionItem(ActionIds.UseItem, ArmorScroll, "mage"))
                .Expect("The validator the AI's item candidates ask refuses the blinded reader only", Expect.All(Fact("offers.blind", false), Fact("offers.sighted", true)))
                .Expect("Blinded: the use-item entry refuses the scroll", Expect.StepStatus("mage", 1, "Action", 0, "refused"))
                .Expect("Seeing: it is read, once", Expect.All(Expect.StepStatus("mage", 2, "Action", 0, "done"), LogCount("Scroll Mage reads Scroll of Mage Armor", 1)))
                .Build();
        }

        private static bool OffersScroll(CharacterController c)
        {
            ItemData scroll = c.InventoryComp.CharacterInventory.GeneralSlots.FirstOrDefault(i => i != null && i.IsScroll);
            return scroll != null && ScrollValidator.Validate(c, scroll).CanUse;
        }

        // ── Step 3b: sneak attack ───────────────────────────────────────

        /// <summary>
        /// A Scripted rogue 5 beside a goblin that acts first (so it is not flat-footed): every attack roll shows 18 and every
        /// miss chance 100, so only the precision rules decide.
        /// </summary>
        private static ScenarioBuilder RogueScene(string id, string title, bool stunned, params string[] covers)
        {
            ScenarioBuilder b = Rules(id, title, covers).Covers("batch 17 step 3b", "R13", "PHB p.50")
                .MaxRounds(2)
                .Pc("rogue", ActorSource.Stats(() => CombatBasicsScenarios.Rogue("Rogue", 5)), 10, 10, Control.Scripted)
                .Tweak("rogue", Sturdy)
                .Npc("goblin", "goblin_warrior", 11, 10, Control.Idle)
                .Tweak("goblin", Sturdy)
                .Force(20, 18, null, -1)
                .Force(100, 100, null, -1);
            return stunned ? b.StartCondition("goblin", CombatConditionType.Stunned, 10) : b;
        }

        /// <summary>The rogue's one attack of <paramref name="round"/> hits, with or without its sneak dice.</summary>
        private static Func<TraceView, ExpectResult> Sneak(int round, bool want)
            => v =>
            {
                List<TraceEvent> a = v.Attacks("rogue", "goblin", false, round);
                if (a.Count != 1 || !a[0].Bool("hit"))
                    return ExpectResult.Fail("round " + round + ": " + a.Count + " attack(s)" + (a.Count > 0 ? ", hit " + a[0].Bool("hit") : ""));
                bool got = a[0].Bool("sneak") && a[0].Int("sneakDmg") > 0;
                return got == want ? ExpectResult.Pass("round " + round + ": sneak damage " + a[0].Int("sneakDmg"), a[0].Seq)
                    : ExpectResult.Fail("round " + round + ": sneak " + a[0].Bool("sneak") + ", damage " + a[0].Int("sneakDmg"), a[0].Seq);
            };

        private static ScenarioDef SneakThroughDarkness()
        {
            return RogueScene("rules/fs-sneak-through-darkness-refused",
                    "A rogue sneak attacks a stunned goblin in the light, not inside a Darkness spell's 20% (PHB p.50, p.216)", true, "PHB p.216")
                .Pc("mage", Wizard("Dark Mage"), 11, 11, Control.Scripted) // beside it, not opposite the rogue: Darkness is a touch spell
                .Tweak("mage", c => { CastPipelineScenarios.AddWizardSlot(c, 2, SpellNames.DARKNESS); Sturdy(c); })
                .Initiative("goblin", "rogue", "mage")
                .Turn("rogue", 1, Step.Attack("goblin"))
                .Turn("mage", 1, Step.Cast(SpellNames.DARKNESS, "goblin"))
                .Turn("rogue", 2, Notes("miss chance", ctx => Note(ctx, "miss", ctx.Get("goblin").GetConcealmentMissChance(ctx.Get("rogue")))), Step.Attack("goblin"))
                .Expect("In the light the hit is a sneak attack", Sneak(1, true))
                .Expect("The darkness conceals the goblin", Expect.All(Casts("mage", SpellNames.DARKNESS, null, 1), Fact("miss", 20)))
                .Expect("In the darkness the hit carries no sneak dice", Sneak(2, false))
                .Build();
        }

        private static ScenarioDef InvisibleRogueSneaks()
        {
            return RogueScene("rules/fs-invisible-rogue-sneaks",
                    "An invisible rogue sneak attacks a goblin that cannot see it; once visible it does not (PHB p.50, Table 8-5 note 2)", false, "CMB-167", "DMG p.295")
                .Tweak("rogue", c => { Sturdy(c); c.ApplyInvisibilityEffect(10, c, isMoving: false); })
                .Initiative("goblin", "rogue")
                .Turn("rogue", 1, Step.Attack("goblin"))
                .Turn("rogue", 2, Step.Attack("goblin"))
                .Expect("Invisible: a sneak attack", Sneak(1, true))
                .Expect("Visible, face to face: none", Sneak(2, false))
                .Expect("The first attack has +2 and meets an AC without the Dexterity bonus", v =>
                {
                    TraceEvent a = v.Attacks("rogue", "goblin", false, 1).FirstOrDefault(), b = v.Attacks("rogue", "goblin", false, 2).FirstOrDefault();
                    if (a == null || b == null)
                        return ExpectResult.Fail("an attack is missing");
                    return a.Int("mod") == b.Int("mod") + 2 && a.Int("ac") < b.Int("ac")
                        ? ExpectResult.Pass("mod " + a.Int("mod") + "/" + b.Int("mod") + ", AC " + a.Int("ac") + "/" + b.Int("ac"), a.Seq, b.Seq)
                        : ExpectResult.Fail("mod " + a.Int("mod") + "/" + b.Int("mod") + ", AC " + a.Int("ac") + "/" + b.Int("ac"), a.Seq, b.Seq);
                })
                .Build();
        }

        private static ScenarioDef SeeInvisibleRogueSneaks()
        {
            return RogueScene("rules/fs-see-invisible-rogue-sneaks",
                    "A rogue under See Invisibility sneak attacks a stunned invisible goblin (PHB p.50, p.275)", true, "CMB-311", "DR26")
                .Tweak("rogue", c => { Sturdy(c); c.ApplySeeInvisibilityEffect(100, c); })
                .Tweak("goblin", c => { Sturdy(c); c.ApplyInvisibilityEffect(100, c, isMoving: false); })
                .Initiative("goblin", "rogue")
                .Turn("rogue", 1, Notes("unseen by others", ctx => Note(ctx, "invisible", ctx.Get("goblin").HasActiveInvisibilityEffect)), Step.Attack("goblin"))
                .Expect("The goblin is invisible", Fact("invisible", true))
                .Expect("The hit is a sneak attack", Sneak(1, true))
                .Build();
        }

        private static ScenarioDef BlindedRogueNoSneak()
        {
            return RogueScene("rules/fs-blinded-rogue-no-sneak",
                    "A blinded rogue's hit on a stunned goblin is no sneak attack; seeing again, it is (PHB p.50)", true, "CMB-302")
                .StartCondition("rogue", CombatConditionType.Blinded, 10)
                .Initiative("goblin", "rogue")
                .Turn("rogue", 1, Notes("knows its square", ctx => LastKnownPositionTracker.Ensure(ctx.Get("rogue")).Pinpoint(ctx.Get("goblin"))), Step.Attack("goblin"))
                .Turn("rogue", 2, Notes("sight back", ctx => ctx.Get("rogue").RemoveCondition(CombatConditionType.Blinded)), Step.Attack("goblin"))
                .Expect("Blinded: no sneak dice", Sneak(1, false))
                .Expect("Seeing: a sneak attack", Sneak(2, true))
                .Build();
        }

        private static ScenarioDef DisplacedNoSneak()
        {
            return RogueScene("rules/fs-displaced-no-sneak",
                    "No sneak attack on a displaced goblin, until True Seeing shows the rogue where it is (PHB p.50, p.223, p.296)", true, "PHB p.223", "DR16")
                .Tweak("goblin", c => { Sturdy(c); AddSpell(c, SpellNames.DISPLACEMENT); })
                .Initiative("goblin", "rogue")
                .Turn("rogue", 1, Step.Attack("goblin"))
                .Turn("rogue", 2, Notes("true seeing", ctx => AddSpell(ctx.Get("rogue"), SpellNames.TRUE_SEEING)), Step.Attack("goblin"))
                .Expect("Displaced: no sneak dice", Sneak(1, false))
                .Expect("Seen truly: a sneak attack", Sneak(2, true))
                .Build();
        }

        // ── Step 3b: miss chances ───────────────────────────────────────

        /// <summary>
        /// A fighter wins the opposed rolls of a disarm against a blurred orc (20 against 1) twice: the first is lost to a miss
        /// chance roll of 5, and the orc's one counter-disarm follows (it loses its rolls); the second, at 100, takes the axe.
        /// The orc makes no attack of opportunity here.
        /// </summary>
        private static ScenarioDef DisarmMissChance(bool ui)
        {
            return Rules(ui ? "rules/fs-disarm-miss-chance-ui" : "rules/fs-disarm-miss-chance-ai",
                    (ui ? "A Ui" : "An NPC-path") + " fighter's won disarm of a blurred orc still meets the 20% (PHB p.155, p.152)", "CMB-382", "batch 17 step 3b", "PHB p.155")
                .MaxRounds(2)
                .Pc("fighter", Fighter("Hero", 5), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Tweak("fighter", c => { RulesScenarios.StripOffHand(c); Sturdy(c); })
                .Npc("orc", "orc_berserker", 11, 10, Control.Idle)
                .Tweak("orc", c => { Sturdy(c); AddSpell(c, SpellNames.BLUR); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Initiative("orc", "fighter")
                .Force(20, 20, "Disarm attack roll").Force(20, 1, "Disarm defense roll")  // the first disarm
                .Force(20, 1, "Disarm attack roll").Force(20, 20, "Disarm defense roll")  // the orc's counter
                .Force(20, 20, "Disarm attack roll").Force(20, 1, "Disarm defense roll")  // the second disarm
                .Force(100, 5, "Concealment miss chance").Force(100, 100, "Concealment miss chance")
                .Turn("fighter", 1, Step.Maneuver(SpecialAttackType.Disarm, "orc"))
                .Turn("fighter", 2, Step.Maneuver(SpecialAttackType.Disarm, "orc"))
                .Expect("Both disarms win the opposed rolls; only the second succeeds", v =>
                {
                    List<TraceEvent> m = v.Maneuvers("fighter", SpecialAttackType.Disarm);
                    string got = string.Join("; ", m.Select(e => e.Int("check") + " vs " + e.Int("opposed") + " " + e.Bool("success")));
                    return m.Count == 2 && m.All(e => e.Int("check") > e.Int("opposed")) && !m[0].Bool("success") && m[1].Bool("success")
                        ? ExpectResult.Pass(got, m[0].Seq, m[1].Seq) : ExpectResult.Fail(m.Count + " disarm(s): " + got);
                })
                .Expect("The log names the miss chance, once", LogCount("misses due to concealment \\(5 ≤ 20%\\)", 1))
                .Expect("The lost attempt gives the orc its counter-disarm, once", LogCount("Immediate counter-disarm by", 1))
                .Build();
        }

        private static ScenarioDef DeflectUnseenArrow()
        {
            return Rules("rules/fs-deflect-unseen-arrow", "Deflect Arrows does not stop the arrow of an archer the monk cannot see, and stops the next (PHB p.93)",
                    "CHR-212", "DR42", "batch 17 step 3b", "PHB p.93")
                .MaxRounds(2)
                .Pc("monk", ActorSource.Stats(() => RulesScenarios.Fighter("Deflector", 3, "Deflect Arrows")), 10, 10, Control.Idle)
                .Tweak("monk", c => { RulesScenarios.StripOffHand(c); Sturdy(c); })
                .Npc("archer", "goblin_warrior", 14, 10, Control.Scripted)
                .Tweak("archer", c =>
                {
                    Sturdy(c);
                    CombatBasicsScenarios.Wield(c, DND35e.Identifiers.ItemID.WeaponShortbow, DND35e.Identifiers.ItemID.AmmoArrow, 20);
                    c.ApplyInvisibilityEffect(10, c, isMoving: false);
                })
                .Initiative("monk", "archer")
                .Force(20, 19, null, -1)
                .Turn("archer", 1, Step.Attack("monk"))
                .Turn("archer", 2, Step.Attack("monk"))
                .Expect("The invisible archer's arrow hits; the visible one's is deflected", v =>
                {
                    List<TraceEvent> a = v.Attacks("archer", "monk", false);
                    string got = string.Join("; ", a.Select(e => "hit " + e.Bool("hit") + ", deflected " + e.Bool("deflected")));
                    return a.Count == 2 && a[0].Bool("hit") && !a[0].Bool("deflected") && !a[1].Bool("hit") && a[1].Bool("deflected")
                        ? ExpectResult.Pass(got, a[0].Seq, a[1].Seq) : ExpectResult.Fail(a.Count + " attack(s): " + got);
                })
                .Build();
        }

        /// <summary>
        /// A fighter with Blind-Fight strikes a blurred orc twice. Round 1: the miss chance shows 5, the second roll 100, so the
        /// blow lands. Round 2: 5 and then 20, a miss; there is no third roll.
        /// </summary>
        private static ScenarioDef BlindFightReroll(bool ui)
        {
            return Rules(ui ? "rules/fs-blind-fight-reroll-ui" : "rules/fs-blind-fight-reroll-ai",
                    (ui ? "A Ui" : "An NPC-path") + " fighter with Blind-Fight rerolls a miss from concealment once (PHB p.89)", "CMB-059", "batch 17 step 3b", "PHB p.89")
                .MaxRounds(2)
                .RecordDice()
                .Pc("fighter", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3, "Blind-Fight")), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Tweak("fighter", c => { RulesScenarios.StripOffHand(c); Sturdy(c); })
                .Npc("orc", "orc_berserker", 11, 10, Control.Idle)
                .Tweak("orc", c => { Sturdy(c); AddSpell(c, SpellNames.BLUR); })
                .Initiative("orc", "fighter")
                .Force(20, 18, null, -1)
                .Force(100, 100, "Blind-Fight concealment reroll").Force(100, 20, "Blind-Fight concealment reroll")
                .Force(100, 5, "Concealment miss chance", -1)
                .Turn("fighter", 1, Step.Attack("orc"))
                .Turn("fighter", 2, Step.Attack("orc"))
                .Expect("The first blow lands on the second roll, the second is lost to it", v =>
                {
                    List<TraceEvent> a = v.Attacks("fighter", "orc", false);
                    string got = string.Join("; ", a.Select(e => "hit " + e.Bool("hit") + ", conceal " + e.Bool("conceal")));
                    return a.Count == 2 && a[0].Bool("hit") && !a[1].Bool("hit") && a[1].Bool("conceal")
                        ? ExpectResult.Pass(got, a[0].Seq, a[1].Seq) : ExpectResult.Fail(a.Count + " attack(s): " + got);
                })
                .Expect("Four d% are rolled, two an attack", v =>
                {
                    int n = v.Of("dice").Count(e => e.Int("sides") == 100);
                    return n == 4 ? ExpectResult.Pass("4 d%") : ExpectResult.Fail(n + " d%");
                })
                .Expect("Each reroll is logged", LogCount("Blind-Fight: Hero rerolls the miss chance", 2))
                .Build();
        }

        // ── Step 4: what stands between two creatures ───────────────────

        private static ScenarioBuilder Lines(string id, string title, params string[] covers)
            => Rules(id, title, covers).Covers("batch 17 step 4");

        private static HashSet<Vector2Int> Block(int x0, int x1, int y0, int y1)
        {
            var cells = new HashSet<Vector2Int>();
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    cells.Add(new Vector2Int(x, y));
            return cells;
        }

        private static Vector3 At(int x, int y) => SquareGridUtils.GridToWorld(new Vector2Int(x, y));

        /// <summary>The steps of a "reserve" far from the fight that lays an area before anybody else acts; in force a few frames later.</summary>
        private static Step[] Lays(string what, Action<ScenarioContext> lay)
            => new[] { Step.Assert(what, ctx => { lay(ctx); return true; }), Step.Wait(3), Step.Pass() };

        private static ScenarioBuilder WithReserve(ScenarioBuilder b)
            => b.Pc("reserve", Fighter("Reserve"), 1, 1, Control.Scripted).Tweak("reserve", Sturdy);

        /// <summary>Notes what <paramref name="viewer"/> has of <paramref name="subject"/>: "seen 20/20", the miss chance against melee and ranged attacks.</summary>
        private static void NoteView(ScenarioContext ctx, string key, string viewer, string subject)
        {
            CharacterController v = ctx.Get(viewer), s = ctx.Get(subject);
            Note(ctx, key, (v.CanVisuallyPerceive(s) ? "seen " : "unseen ") + s.GetConcealmentMissChance(v, false) + "/" + s.GetConcealmentMissChance(v, true));
        }

        /// <summary>The attack is not made: nothing the player may click (a Ui click that chooses nothing cancels the selection).</summary>
        private static Func<TraceView, ExpectResult> NoAttack(string by, string target, int round) => v =>
            v.Attacks(by, target, false, round).Count == 0 ? ExpectResult.Pass("no attack") : ExpectResult.Fail(v.Attacks(by, target, false, round).Count + " attack(s)");

        /// <summary>The one attack of the round would hit and is lost to the miss chance.</summary>
        private static Func<TraceView, ExpectResult> Lost(string by, string target) => v =>
        {
            TraceEvent a = v.Attacks(by, target, false, 1).FirstOrDefault();
            return a != null && !a.Bool("hit") && a.Bool("conceal") ? ExpectResult.Pass("lost", a.Seq) : ExpectResult.Fail(a == null ? "no attack" : "hit " + a.Bool("hit"));
        };

        private static void Longbow(CharacterController c)
        {
            Sturdy(c);
            CombatBasicsScenarios.Wield(c, DND35e.Identifiers.ItemID.WeaponLongbow, DND35e.Identifiers.ItemID.AmmoArrow, 20);
        }

        /// <summary>
        /// A wizard with one magic missile, a goblin behind a fog cloud 20 ft. deep and another, farther off, in the open. The
        /// Ui wizard is refused the first and casts at the second; the AI one picks the one it sees.
        /// </summary>
        private static ScenarioDef FogBetween(bool ui)
        {
            ScenarioBuilder b = WithReserve(Lines(ui ? "rules/fs-fog-between-ui" : "rules/fs-fog-between-ai",
                    (ui ? "A Ui" : "An AI-run") + " wizard has no line of sight through a fog cloud to a goblin behind it (PHB p.232, p.310)", "GRID-009", "CMB-281", "R6", "DR4"))
                .MaxRounds(1)
                .Pc("mage", Wizard("Fog Mage"), 5, 10, ui ? Control.Ui : Control.Ai)
                .Tweak("mage", c => { Only(c, 1, SpellNames.MAGIC_MISSILE); Sturdy(c); })
                .Npc("behind", "goblin_warrior", 13, 10, Control.Idle)
                .Tweak("behind", Sturdy)
                .Npc("open", "goblin_warrior", 13, 3, Control.Idle)
                .Tweak("open", Sturdy)
                .Initiative("reserve", "mage", "behind", "open")
                .Turn("reserve", 1, Lays("a fog cloud between", ctx =>
                    ctx.Gm.CreateFogCloudArea(At(9, 11), 10, 5, ctx.Get("reserve"), Block(8, 11, 8, 14))));
            if (ui)
                b = b.Turn("mage", 1, Notes("sight", ctx =>
                {
                    NoteView(ctx, "behind", "mage", "behind");
                    NoteView(ctx, "back", "behind", "mage");
                    NoteView(ctx, "open", "mage", "open");
                }), Step.Cast(SpellNames.MAGIC_MISSILE, "behind"), Step.Cast(SpellNames.MAGIC_MISSILE, "open"))
                    .Expect("The fog hides both ways, and nothing hides the other goblin",
                        Expect.All(Fact("behind", "unseen 50/50"), Fact("back", "unseen 50/50"), Fact("open", "seen 0/0")))
                    .Expect("At the hidden goblin the spell is refused", Expect.StepStatus("mage", 1, "Cast", 0, "refused"));
            return b
                .Expect("The mage's turn is " + (ui ? "a Ui" : "an AI") + " turn", Expect.Controller("mage", ui ? "ui" : "ai"))
                .Expect("Magic missile goes to the goblin in view", Expect.All(Casts("mage", SpellNames.MAGIC_MISSILE, "open", 1), Casts("mage", SpellNames.MAGIC_MISSILE, "behind", 0)))
                .Build();
        }

        /// <summary>
        /// A solid fog over a fighter and a goblin beside it; another goblin in the fog 15 ft. on, an archer outside. The blow at
        /// the neighbour meets 20% (a d% of 15 loses it), the archer has no target.
        /// </summary>
        private static ScenarioDef SolidFogHides()
        {
            return WithReserve(Lines("rules/fs-solid-fog-hides", "Solid fog hides what is farther than 5 ft, into it and out of it, and conceals a neighbour (PHB p.281, p.232)", "CMB-281", "R6", "PHB p.281"))
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Scripted)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Sturdy(c); })
                .Pc("archer", Fighter("Archer"), 3, 10, Control.Ui)
                .Tweak("archer", Longbow)
                .Npc("near", "goblin_warrior", 11, 10, Control.Idle)
                .Tweak("near", Sturdy)
                .Npc("far", "goblin_warrior", 13, 10, Control.Idle)
                .Tweak("far", Sturdy)
                .Initiative("reserve", "near", "far", "archer", "hero")
                .Force(20, 18, null, -1)
                .Force(100, 15, "Concealment miss chance", -1)
                .Turn("reserve", 1, Lays("a solid fog over them", ctx =>
                    ctx.Gm.CreateSolidFogArea(At(11, 10), 10, 7, ctx.Get("reserve"), Block(8, 15, 7, 14))))
                .Turn("archer", 1, Step.Attack("near"))
                .Turn("hero", 1, Notes("sight", ctx =>
                {
                    NoteView(ctx, "near", "hero", "near");
                    NoteView(ctx, "far", "hero", "far");
                    NoteView(ctx, "into", "archer", "near");
                    NoteView(ctx, "outof", "near", "archer");
                }), Step.Attack("near"))
                .Expect("Within 5 ft 20%, farther nothing is seen", Expect.All(Fact("near", "seen 20/20"), Fact("far", "unseen 50/50")))
                .Expect("From outside and to the outside too", Expect.All(Fact("into", "unseen 50/50"), Fact("outof", "unseen 50/50")))
                .Expect("The archer, a Ui turn, has no target to click", Expect.All(Expect.Controller("archer", "ui"), NoAttack("archer", "near", 1)))
                .Expect("The hero's blow is lost to the 20%", Lost("hero", "near"))
                .Build();
        }

        /// <summary>
        /// A fighter and two goblins beside it, one with it in a sleet storm. The fighter sees neither, and strikes the square of
        /// the one in the sleet at 50%; that one steps out of its reach and provokes nothing (PHB p.152: no attack of opportunity against total concealment).
        /// </summary>
        private static ScenarioDef SleetHidesAdjacent()
        {
            return WithReserve(Lines("rules/fs-sleet-hides-adjacent", "Driving sleet blocks all sight in it, even of a neighbour, which is struck at 50% (PHB p.280)", "CMB-281", "R6", "PHB p.280", "PHB p.152"))
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Ui)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Sturdy(c); })
                .Npc("inside", "goblin_warrior", 11, 10, Control.Scripted)
                .Tweak("inside", Sturdy)
                .Npc("outside", "goblin_warrior", 9, 10, Control.Idle)
                .Tweak("outside", Sturdy)
                .Initiative("reserve", "hero", "inside", "outside")
                .Force(20, 18, null, -1)
                .Force(100, 40, "Concealment miss chance", -1)
                .Turn("reserve", 1, Lays("sleet over the hero", ctx =>
                    ctx.Gm.CreateSleetStormArea(At(12, 10), 10, 5, ctx.Get("reserve"), Block(10, 15, 7, 14))))
                .Turn("hero", 1, Notes("sight", ctx =>
                {
                    NoteView(ctx, "inside", "hero", "inside");
                    NoteView(ctx, "outside", "hero", "outside");
                    NoteView(ctx, "in", "outside", "hero");
                }), Step.Attack("inside"))
                .Turn("inside", 1, Step.Move(13, 10))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("Nobody sees a neighbour in it, out of it or into it", Expect.All(Fact("inside", "unseen 50/50"), Fact("outside", "unseen 50/50"), Fact("in", "unseen 50/50")))
                .Expect("The blow at the goblin's square is lost to the 50% (a d% of 40)", Lost("hero", "inside"))
                .Expect("The goblin's move provokes nothing", Expect.All(Expect.StepStatus("inside", 1, "Move", 0, "done"), Expect.None("attack", e => e.Bool("aoo"))))
                .Build();
        }

        /// <summary>
        /// A fighter sees a goblin beside it; then sleet falls and the goblin steps to another square beside it. Round 2: its Listen check fails, so
        /// it does not know the goblin's square (no book says that a neighbour's square is known; DMG p.295 has it listen or grope),
        /// and its blow goes to the square where it last saw it: both dice are rolled, and nobody is there. Round 3: the goblin has
        /// struck at it, it hears where from (DC 0) and strikes at 50%, a d% of 60.
        /// </summary>
        private static ScenarioDef SleetMovedNeighbour(bool ui)
        {
            void Ears(ScenarioContext ctx, int bonus)
                => ctx.Get("hero").Stats.Bonuses.Set("scenario_listen", BonusTarget.Skill, BonusType.Circumstance, bonus, "Scenario fixture", "Listen");
            return WithReserve(Lines(ui ? "rules/fs-sleet-moved-neighbour-ui" : "rules/fs-sleet-moved-neighbour-ai",
                    (ui ? "A Ui" : "An NPC-path") + " fighter strikes a foe that stepped aside unseen in sleet only once it has located it (PHB p.152, DMG p.295)", "CMB-281", "R6", "PHB p.280", "PHB p.152", "DMG p.295"))
                .MaxRounds(3)
                .Pc("hero", Fighter("Hero", 5), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Sturdy(c); c.Stats.BaseSpeed = 0; }) // or the NPC turn path steps into the empty square to look
                .Npc("goblin", "goblin_warrior", 11, 11, Control.Scripted)
                .Tweak("goblin", Sturdy)
                .Initiative("reserve", "goblin", "hero")
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("hero", 1, Notes("sight", ctx => NoteView(ctx, "before", "hero", "goblin")), ui ? Step.EndTurn() : Step.Pass())
                .Turn("reserve", 2, Lays("sleet over them", ctx =>
                {
                    Ears(ctx, -30);
                    ctx.Gm.CreateSleetStormArea(At(12, 10), 10, 5, ctx.Get("reserve"), Block(8, 15, 7, 14));
                }))
                .Turn("goblin", 2, Step.Move(11, 10))
                .Turn("hero", 2, Notes("sight", ctx =>
                {
                    NoteView(ctx, "beside", "hero", "goblin");
                    Note(ctx, "located.r2", ctx.Get("hero").HasPinpointed(ctx.Get("goblin")));
                }), Step.Attack("goblin"))
                .Turn("reserve", 3, Step.Assert("the hero hears better", ctx => { Ears(ctx, 10); return true; }), Step.Pass())
                .Turn("goblin", 3, Step.Attack("hero"))
                .Turn("hero", 3, Notes("sight", ctx => Note(ctx, "located.r3", ctx.Get("hero").HasPinpointed(ctx.Get("goblin")))), Step.Attack("goblin"))
                .Expect("The hero's turn is " + (ui ? "a Ui" : "a scripted") + " turn", Expect.Controller("hero", ui ? "ui" : "scripted"))
                .Expect("Seen before the sleet, unseen beside the hero in it", Expect.All(Fact("before", "seen 0/0"), Fact("beside", "unseen 50/50")))
                .Expect("The failed Listen check locates nobody, the next one the goblin", Expect.All(Fact("located.r2", false), Fact("located.r3", true)))
                .Expect("Not located: the blow goes to the old square, where nobody is", AtSquare("hero", 2, "11, 11", empty: true, hit: false))
                .Expect("Located: a blow at the goblin's square, past the 50% on a 60", v =>
                {
                    TraceEvent a = v.Attacks("hero", "goblin", false, 3).FirstOrDefault();
                    return a != null && a.Bool("hit") && a.Int("die") == 18 ? ExpectResult.Pass("hit", a.Seq)
                        : ExpectResult.Fail(a == null ? "no attack" : "die " + a.Int("die") + ", hit " + a.Bool("hit"));
                })
                .Build();
        }

        /// <summary>A Ui archer and a goblin 40 ft. off behind a wall of fire; before round 2 a great cold puts the wall's sections out.</summary>
        private static ScenarioDef WallOfFireHides()
        {
            return WithReserve(Lines("rules/fs-wall-of-fire-hides", "A wall of fire hides the goblin behind it from an archer until its fire is out (PHB p.298, p.310)", "GRID-009", "R7", "PHB p.298"))
                .MaxRounds(2)
                .Pc("archer", Fighter("Archer", 5), 4, 10, Control.Ui)
                .Tweak("archer", Longbow)
                .Npc("goblin", "goblin_warrior", 14, 10, Control.Idle)
                .Tweak("goblin", Sturdy)
                .Initiative("reserve", "archer", "goblin")
                .Force(20, 18, null, -1)
                .Turn("reserve", 1, Lays("a wall of fire between", ctx =>
                {
                    HashSet<Vector2Int> cells = Block(10, 10, 6, 14);
                    var go = new GameObject("WallOfFire_FairSight_Test");
                    go.transform.position = At(10, 10);
                    WallOfFireAreaEffect wall = go.AddComponent<WallOfFireAreaEffect>();
                    wall.CenterPosition = go.transform.position;
                    wall.CenterCell = new Vector2Int(10, 10);
                    wall.WallDirection = new Vector2Int(0, 1);
                    wall.RoundsRemaining = 10;
                    wall.CasterLevel = 8;
                    wall.Caster = ctx.Get("reserve");
                    wall.LengthSquares = cells.Count;
                    wall.SetExplicitCells(cells);
                }))
                .Turn("archer", 1, Notes("sight", ctx =>
                {
                    NoteView(ctx, "wall", "archer", "goblin");
                    NoteView(ctx, "wall.back", "goblin", "archer");
                    Note(ctx, "offered", MarkOn(ctx, "goblin"));
                }))
                .Turn("reserve", 2, Step.Assert("the sections in between are put out", ctx =>
                {
                    WallOfFireAreaEffect wall = AreaEffectManager.Instance.GetEffectsOfType<WallOfFireAreaEffect>().First();
                    for (int y = 8; y <= 12; y++)
                        wall.ApplyColdDamageToCell(new Vector2Int(10, y), 20);
                    return true;
                }))
                .Turn("archer", 2, Notes("sight", ctx => { NoteView(ctx, "gap", "archer", "goblin"); Note(ctx, "offered now", MarkOn(ctx, "goblin")); }), Step.Attack("goblin"))
                .Expect("The archer's turn is a Ui turn", Expect.Controller("archer", "ui"))
                .Expect("Behind the fire: unseen, both ways", Expect.All(Fact("wall", "unseen 50/50"), Fact("wall.back", "unseen 50/50")))
                .Expect("It is no target: only the square it was last seen in is marked", Fact("offered", HighlightType.BelievedFoe))
                .Expect("Through the gap it is seen in the clear, a target, and shot at", Expect.All(Fact("gap", "seen 0/0"), Fact("offered now", HighlightType.Attack), Expect.StepStatus("archer", 2, "Attack", 0, "done")))
                .Build();
        }

        /// <summary>
        /// Three archers in a darkness and a goblin outside it, every d% at 1: from the edge the arrow meets no miss chance, from
        /// 15 ft. deeper it is lost to the 20%, and one that sees in magical darkness, as deep, has none.
        /// </summary>
        private static ScenarioDef DarknessAttackerAtEdge()
        {
            return WithReserve(Lines("rules/fs-darkness-attacker-at-edge", "Magical darkness conceals by the lines it covers, not by the archer's own square (PHB p.152, p.216, MM p.51)", "CMB-374", "CRE-357", "DR3", "PHB p.152", "MM p.51"))
                .MaxRounds(1)
                .Pc("edge", Fighter("Edge Archer", 5), 8, 10, Control.Ui)
                .Tweak("edge", Longbow)
                .Pc("deep", Fighter("Deep Archer", 5), 5, 12, Control.Scripted)
                .Tweak("deep", Longbow)
                .Pc("devil", Fighter("Dark Seer", 5), 5, 8, Control.Scripted)
                .Tweak("devil", c => { Longbow(c); c.Stats.Senses = new CreatureSenses { SeesInMagicalDarkness = true }; })
                .Npc("goblin", "goblin_warrior", 14, 10, Control.Idle)
                .Tweak("goblin", Sturdy)
                .Initiative("reserve", "goblin", "edge", "deep", "devil")
                .Force(20, 18, null, -1)
                .Force(100, 1, null, -1)
                .Turn("reserve", 1, Lays("a darkness over the archers", ctx =>
                    ctx.Gm.CreateDarknessArea(At(5, 10), 10, 5, ctx.Get("reserve"), Block(2, 8, 6, 14))))
                .Turn("edge", 1, Notes("sight", ctx =>
                {
                    NoteView(ctx, "edge", "edge", "goblin");
                    NoteView(ctx, "deep", "deep", "goblin");
                    NoteView(ctx, "devil", "devil", "goblin");
                    NoteView(ctx, "in", "goblin", "edge");
                    NoteView(ctx, "devil.in", "devil", "deep");
                }), Step.Attack("goblin"))
                .Turn("deep", 1, Step.Attack("goblin"))
                .Turn("devil", 1, Step.Attack("goblin"))
                .Expect("The edge archer's turn is a Ui turn", Expect.Controller("edge", "ui"))
                .Expect("Out of the darkness: clear from its edge, concealed from deeper in", Expect.All(Fact("edge", "seen 0/0"), Fact("deep", "seen 20/20")))
                .Expect("Into it: concealed", Fact("in", "seen 20/20"))
                .Expect("A creature that sees in magical darkness has clear sight, inside it too", Expect.All(Fact("devil", "seen 0/0"), Fact("devil.in", "seen 0/0")))
                .Expect("Only the deep archer's arrow is lost to the miss chance", v =>
                {
                    bool Lost(string by) { TraceEvent a = v.Attacks(by, "goblin", false, 1).FirstOrDefault(); return a != null && a.Bool("conceal"); }
                    int shots = v.Attacks("edge", "goblin", false, 1).Count + v.Attacks("deep", "goblin", false, 1).Count + v.Attacks("devil", "goblin", false, 1).Count;
                    return shots == 3 && !Lost("edge") && Lost("deep") && !Lost("devil") ? ExpectResult.Pass("edge hits, deep lost, devil hits")
                        : ExpectResult.Fail(shots + " shots, lost: edge " + Lost("edge") + ", deep " + Lost("deep") + ", devil " + Lost("devil"));
                })
                .Build();
        }

        /// <summary>
        /// Two fliers 30 ft. up on either side of a mist 20 ft. high, a goblin on the ground in it and one on the ground behind it:
        /// a line meets the mist only where the mist reaches.
        /// </summary>
        private static ScenarioDef FlierAboveMist()
        {
            Action<CharacterController> fly = c => { Longbow(c); c.Stats.FlySpeedFeet = 60; c.Stats.FlyManeuverability = FlyManeuverability.Good; };
            return WithReserve(Lines("rules/fs-flier-above-mist", "Fliers see each other over a mist, not what is in it (PHB p.258, p.310)", "CMB-281", "GRID-009", "R6", "PHB p.258"))
                .MaxRounds(1)
                .Pc("flier", Fighter("Flier", 5), 5, 10, Control.Ui)
                .Tweak("flier", fly)
                .Elevation("flier", 30)
                .Npc("other", "goblin_warrior", 15, 10, Control.Idle)
                .Tweak("other", fly)
                .Elevation("other", 30)
                .Npc("inside", "goblin_warrior", 10, 10, Control.Idle)
                .Tweak("inside", Sturdy)
                .Npc("behind", "goblin_warrior", 15, 12, Control.Idle)
                .Tweak("behind", Sturdy)
                .Pc("walker", Fighter("Walker", 5), 5, 12, Control.Scripted)
                .Tweak("walker", Sturdy)
                .Initiative("reserve", "flier", "walker", "other", "inside", "behind")
                .Force(20, 18, null, -1)
                .Turn("reserve", 1, Lays("open sky, and a mist between", ctx =>
                {
                    ctx.Gm.Grid.CeilingFeet = 60;
                    ctx.Gm.CreateObscuringMistArea(At(10, 10), 10, 5, ctx.Get("reserve"), Block(8, 12, 6, 14));
                }))
                .Turn("flier", 1, Notes("sight", ctx =>
                {
                    NoteView(ctx, "over", "flier", "other");
                    NoteView(ctx, "inside", "flier", "inside");
                    NoteView(ctx, "ground", "walker", "behind");
                    NoteView(ctx, "down", "flier", "walker");
                    Note(ctx, "offered inside", MarkOn(ctx, "inside"));
                    Note(ctx, "offered over", MarkOn(ctx, "other"));
                }), Step.Attack("other"),
                    Step.Assert("the ceiling as it was", ctx => { ctx.Gm.Grid.CeilingFeet = SquareGrid.DefaultDungeonCeilingFeet; return true; }))
                .Expect("Over the mist the two fliers see each other in the clear", Fact("over", "seen 0/0"))
                .Expect("The mist hides the goblin in it, and on the ground the one behind it", Expect.All(Fact("inside", "unseen 50/50"), Fact("ground", "unseen 50/50")))
                .Expect("Beside the mist nothing is in the way", Fact("down", "seen 0/0"))
                .Expect("The flier, a Ui turn, has no target in the mist but the square it remembers, and shoots over it", Expect.All(Expect.Controller("flier", "ui"),
                    Fact("offered inside", HighlightType.BelievedFoe), Fact("offered over", HighlightType.Attack), v => v.Attacks("flier", "other", false, 1).Count == 1 ? ExpectResult.Pass("one shot") : ExpectResult.Fail("no shot")))
                .Build();
        }

        /// <summary>
        /// A Wall of Force whose last section stands on the row between a wizard and a goblin; another goblin one row past its
        /// end. The wall hides neither, but only the second can be reached (PHB p.176, p.310).
        /// </summary>
        private static ScenarioDef WallEndBlocks(bool ui)
        {
            ScenarioBuilder b = WithReserve(Lines(ui ? "rules/fs-wall-end-blocks-ui" : "rules/fs-wall-end-blocks-ai",
                    (ui ? "A Ui" : "An AI-run") + " wizard's magic missile meets the last section of a wall of force (PHB p.176, p.310)", "GRID-055", "R2", "PHB p.310"))
                .MaxRounds(1)
                .Pc("mage", Wizard("Wall Mage"), 5, 10, ui ? Control.Ui : Control.Ai)
                .Tweak("mage", c => { Only(c, 1, SpellNames.MAGIC_MISSILE); Sturdy(c); })
                .Npc("behind", "goblin_warrior", 9, 10, Control.Idle)
                .Tweak("behind", Sturdy)
                .Npc("past", "goblin_warrior", 11, 7, Control.Idle)
                .Tweak("past", Sturdy)
                .Initiative("reserve", "mage", "behind", "past")
                .Turn("reserve", 1, Lays("a wall of force that ends between them", ctx =>
                    CombatBasicsScenarios.RaiseWallOfForce(Block(7, 7, 10, 19), 0)));
            if (ui)
                b = b.Turn("mage", 1, Notes("lines", ctx =>
                {
                    CharacterController m = ctx.Get("mage");
                    Note(ctx, "behind", CreatureLineOfEffect.HasLineOfEffect(m, ctx.Get("behind")) + " " + m.CanVisuallyPerceive(ctx.Get("behind")));
                    Note(ctx, "past", CreatureLineOfEffect.HasLineOfEffect(m, ctx.Get("past")) + " " + m.CanVisuallyPerceive(ctx.Get("past")));
                }), Step.Cast(SpellNames.MAGIC_MISSILE, "behind"), Step.Cast(SpellNames.MAGIC_MISSILE, "past"))
                    .Expect("On the wall's own row there is no line of effect, though the goblin is seen; past its end there is",
                        Expect.All(Fact("behind", "False True"), Fact("past", "True True")))
                    .Expect("The spell at the goblin behind the wall is refused", Expect.StepStatus("mage", 1, "Cast", 0, "refused"));
            return b
                .Expect("The mage's turn is " + (ui ? "a Ui" : "an AI") + " turn", Expect.Controller("mage", ui ? "ui" : "ai"))
                .Expect("Magic missile goes to the goblin past the wall", Expect.All(Casts("mage", SpellNames.MAGIC_MISSILE, "past", 1), Casts("mage", SpellNames.MAGIC_MISSILE, "behind", 0)))
                .Build();
        }

        /// <summary>
        /// An archer on the ground and a flier 15 ft. up one row past the end of a wall that stands on the line between their
        /// middles: before step 4 that one line decided for a flier, and the shot was refused. It has cover, as on the ground.
        /// </summary>
        private static ScenarioDef FlierPastWallEnd()
        {
            return WithReserve(Lines("rules/fs-flier-past-wall-end", "A flier past a wall's end can be shot, with the +4 of cover (PHB p.151, p.310)", "GRID-056", "R2", "PHB p.151"))
                .MaxRounds(1)
                .Pc("archer", Fighter("Archer", 5), 4, 11, Control.Scripted)
                .Tweak("archer", Longbow)
                .Npc("flier", "goblin_warrior", 10, 10, Control.Idle)
                .Tweak("flier", c => { Sturdy(c); c.Stats.FlySpeedFeet = 60; c.Stats.FlyManeuverability = FlyManeuverability.Good; })
                .Elevation("flier", 15)
                .Initiative("reserve", "flier", "archer")
                .Force(20, 18, null, -1)
                .Turn("reserve", 1, Lays("a wall of force that ends between them", ctx =>
                    CombatBasicsScenarios.RaiseWallOfForce(Block(7, 7, 2, 10), 0)))
                .Turn("archer", 1, Notes("lines", ctx =>
                {
                    CharacterController a = ctx.Get("archer"), f = ctx.Get("flier");
                    Note(ctx, "feet", f.ElevationFeet);
                    Note(ctx, "line", CreatureLineOfEffect.HasLineOfEffect(a, f));
                    Note(ctx, "cover", CoverRules.AgainstAttack(a, f, true) + " " + CoverRules.AttackArmorClassBonus(a, f, true));
                }), Step.Attack("flier"))
                .Expect("The flier is reached round the wall's end and has cover", Expect.All(Fact("feet", 15), Fact("line", true), Fact("cover", "Hard 4")))
                .Expect("The arrow is shot", Expect.StepStatus("archer", 1, "Attack", 0, "done"))
                .Build();
        }

        /// <summary>
        /// A gazer in a mist with a looker beside it and one 15 ft. off. The d% for the obscured gazer shows 20 in round 1 (no
        /// save) and 21 in round 2 (the save is made); the far looker sees no gazer and rolls nothing. -ui: a basilisk's gaze and
        /// Ui lookers; -ai: a party gazer and AI-run goblins.
        /// </summary>
        private static ScenarioDef GazeInMist(bool ui)
        {
            void MakeGazer(CharacterController c) { Sturdy(c); c.ConfigureAuraAbility(NPCDatabase.Get("basilisk").AuraAbility); c.Stats.CanMakeAttacksOfOpportunity = false; }
            ScenarioBuilder b = WithReserve(Lines(ui ? "rules/fs-gaze-in-mist-ui" : "rules/fs-gaze-in-mist-ai",
                    "A gaze through mist: " + (ui ? "Ui" : "AI-run") + " lookers beside it need no save 20% of the time, those farther than 5 ft meet none (DMG p.294, MM p.309)", "CRE-468", "DR41", "DMG p.294"))
                .MaxRounds(2);
            if (ui)
                b = b.Npc("gazer", "goblin_warrior", 10, 10, Control.Idle)
                    .Pc("near", Fighter("Near Looker"), 11, 10, Control.Ui).Pc("far", Fighter("Far Looker"), 13, 10, Control.Ui)
                    .Turn("near", 1, Step.Pass()).Turn("far", 1, Step.Pass()).Turn("near", 2, Step.Pass()).Turn("far", 2, Step.Pass());
            else
                b = b.Pc("gazer", Fighter("Gazer"), 10, 10, Control.Idle)
                    .Npc("near", "goblin_warrior", 11, 10, Control.Ai).Npc("far", "goblin_warrior", 13, 10, Control.Idle);
            return b
                .Tweak("gazer", MakeGazer)
                .Tweak("near", Sturdy)
                .Tweak("far", Sturdy)
                .Initiative("reserve", "gazer", "near", "far")
                .Force(20, 20, GazeRules.SaveDiceContext, -1)
                .Force(100, 20, GazeRules.ObscuredDiceContext).Force(100, 21, GazeRules.ObscuredDiceContext, -1)
                .Turn("reserve", 1, Lays("a mist over them", ctx =>
                    ctx.Gm.CreateObscuringMistArea(At(11, 10), 10, 5, ctx.Get("reserve"), Block(7, 15, 6, 14))))
                .Expect("The near looker's turn is " + (ui ? "a Ui" : "an AI") + " turn", Expect.Controller("near", ui ? "ui" : "ai"))
                .Expect("Beside the gazer: no save at 20 in round 1", v =>
                    v.Specials(SpecialTrace.GazeObscured, "near").Any(m => m.Round == 1) && !v.Specials(SpecialTrace.GazeSave, "near").Any(m => m.Round == 1)
                        ? ExpectResult.Pass("no save") : ExpectResult.Fail("a save in round 1"))
                .Expect("A save at 21", v =>
                    v.Specials(SpecialTrace.GazeSave, "near").Any(m => m.Round == 2) ? ExpectResult.Pass("saved in round 2") : ExpectResult.Fail("no save in round 2"))
                .Expect("15 ft off in the mist nothing is met or rolled", Expect.All(Marks(SpecialTrace.GazeSave, "far", 0), Marks(SpecialTrace.GazeObscured, "far", 0)))
                .Build();
        }

        // -- Step 4b: moving and shooting in fog (R6, R8; PHB p.144, p.163, p.281) --

        private static ScenarioBuilder Foggy(string id, string title, params string[] covers)
            => WithReserve(Rules(id, title, covers).Covers("batch 17 step 4b", "R6")).MaxRounds(1);

        /// <summary>A fighter with no armor (30 ft.), sturdy.</summary>
        private static void Unarmored(CharacterController c)
        {
            Sturdy(c);
            RulesScenarios.StripArmor(c);
        }

        private static void NotePlace(ScenarioContext ctx, string key, string who)
            => Note(ctx, key, ctx.Get(who).GridPosition.x + "," + ctx.Get(who).GridPosition.y);

        /// <summary>A fog cloud over the west half; an idle foe far off outside it.</summary>
        private static ScenarioDef FogSlows(bool ui)
        {
            return Foggy(ui ? "rules/fs-fog-slows-ui" : "rules/fs-fog-slows-ai",
                    (ui ? "A Ui" : "An NPC-path") + " fighter pays double for each fogged square, and no farther square is open to its move (PHB p.163)", "PHB p.163")
                .Pc("hero", Fighter("Hero"), 3, 10, ui ? Control.Ui : Control.Scripted)
                .Tweak("hero", Unarmored)
                .Npc("goblin", "goblin_warrior", 18, 18, Control.Idle)
                .Initiative("reserve", "hero", "goblin")
                .Turn("reserve", 1, Lays("a fog cloud over the west", ctx => ctx.Gm.CreateFogCloudArea(At(5, 10), 10, 5, ctx.Get("reserve"), Block(2, 10, 7, 13))))
                .Turn("hero", 1, Notes("costs", ctx =>
                    {
                        CharacterController h = ctx.Get("hero");
                        Note(ctx, "budget", MovementService.SingleMoveBudgetSquares(h));
                        Note(ctx, "three", ctx.Gm.FindPath(h, new Vector2Int(6, 10), maxRangeOverride: 6).Path?.Count ?? 0);
                        Note(ctx, "four", ctx.Gm.FindPath(h, new Vector2Int(7, 10), maxRangeOverride: 6).Path?.Count ?? 0);
                    }),
                    Step.Move(6, 10), Notes("after", ctx => NotePlace(ctx, "place", "hero")))
                .Expect("The hero's turn is " + (ui ? "a Ui" : "a scripted") + " turn", Expect.Controller("hero", ui ? "ui" : "scripted"))
                .Expect("A move of 30 ft. reaches 15 ft. into the fog; the way to 20 ft. stops there too", Expect.All(Fact("budget", 6), Fact("three", 3), Fact("four", 3)))
                .Expect("It walks the 15 ft.", Expect.All(Expect.StepStatus("hero", 1, "Move", 0, "done"), Fact("place", "6,10")))
                .Build();
        }

        /// <summary>A Ui fighter with a speed of 5 ft. in a fog cloud, a goblin beside it: every square costs 10 ft.</summary>
        private static ScenarioDef TooSlowFullRoundUi()
        {
            return Foggy("rules/fs-too-slow-full-round-ui", "A Ui fighter too slow for one fogged square moves 5 ft. as a full-round action, and provokes (PHB p.163, p.137)", "PHB p.163")
                .Pc("hero", Fighter("Hero"), 5, 10, Control.Ui)
                .Tweak("hero", c => { Unarmored(c); c.Stats.BaseSpeed = 1; })
                .Npc("goblin", "goblin_warrior", 5, 11, Control.Scripted)
                .Tweak("goblin", Sturdy)
                .Initiative("reserve", "goblin", "hero")
                .Turn("goblin", 1, Step.Pass())
                .Turn("reserve", 1, Lays("a fog cloud", ctx => ctx.Gm.CreateFogCloudArea(At(5, 10), 10, 5, ctx.Get("reserve"), Block(2, 10, 7, 13))))
                .Turn("hero", 1, Notes("legal", ctx =>
                    {
                        CharacterController h = ctx.Get("hero");
                        Note(ctx, "path", ctx.Gm.FindPath(h, new Vector2Int(6, 10), maxRangeOverride: 1).Path?.Count ?? 0);
                        Note(ctx, "slow", ActionCatalog.Get(ActionIds.MinimumMove).IsAvailableTo(h));
                        Note(ctx, "fast", ActionCatalog.Get(ActionIds.MinimumMove).IsAvailableTo(ctx.Get("goblin")));
                    }),
                    Step.MinimumMove(6, 10), Step.AnswerAoO(AoOAnswer.Proceed),
                    Notes("after", ctx => { NotePlace(ctx, "place", "hero"); Note(ctx, "actions", ctx.Get("hero").Actions.HasMoveAction || ctx.Get("hero").Actions.HasStandardAction); }))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("No move reaches the next square; the slow hero has the full-round move, the goblin does not", Expect.All(Fact("path", 0), Fact("slow", true), Fact("fast", false)))
                .Expect("It moves the 5 ft. and nothing is left of its turn", Expect.All(Expect.StepStatus("hero", 1, "MinimumMove", 0, "done"), Fact("place", "6,10"), Fact("actions", false)))
                .Expect("The goblin beside it takes its attack of opportunity", v => v.AoOs("goblin", "hero").Count == 1 ? ExpectResult.Pass("one") : ExpectResult.Fail(v.AoOs("goblin", "hero").Count + ""))
                .Build();
        }

        /// <summary>
        /// An AI goblin with a speed of 5 ft. and no weapon to throw stands in difficult terrain, 20 ft. from a fighter: no move
        /// takes it anywhere, so it spends its turn on 5 ft. toward the fighter; another, paralyzed, does not move at all; a third,
        /// frightened of the fighter and blinded, so that it may not withdraw (PHB p.143), takes the 5 ft. away from it.
        /// </summary>
        private static ScenarioDef TooSlowFullRoundAi()
        {
            return Foggy("rules/fs-too-slow-full-round-ai", "An AI goblin too slow for one square of difficult terrain closes in 5 ft. as a full-round action (PHB p.163)", "PHB p.163")
                .Pc("hero", Fighter("Hero"), 9, 10, Control.Scripted)
                .Tweak("hero", Sturdy)
                .Npc("goblin", "goblin_warrior", 5, 10, Control.Ai)
                .Tweak("goblin", c => { Sturdy(c); c.Stats.BaseSpeed = 1; CombatBasicsScenarios.WieldMelee(c, DND35e.Identifiers.ItemID.WeaponLongsword); })
                .Npc("held", "goblin_warrior", 5, 14, Control.Ai)
                .Tweak("held", c => { Sturdy(c); c.Stats.BaseSpeed = 1; })
                .StartCondition("held", CombatConditionType.Paralyzed, 5)
                .Npc("scared", "goblin_warrior", 5, 6, Control.Ai)
                .Tweak("scared", c => { Sturdy(c); c.Stats.BaseSpeed = 1; })
                .StartCondition("scared", CombatConditionType.Blinded, 5)
                .Initiative("reserve", "goblin", "held", "scared", "hero")
                .Turn("reserve", 1, Lays("difficult terrain round the goblins", ctx =>
                {
                    ctx.Gm.SetAreaDifficultTerrain(Block(2, 8, 3, 16), true);
                    // Panicked, not frightened: blind, it does not see the hero, and a frightened one would stop fleeing (DMG p.294, step 6b).
                    ctx.Gm.ApplyCondition(ctx.Get("scared"), CombatConditionType.Panicked, 3, ctx.Get("hero"), sourceCategory: "Harness");
                }))
                .Turn("hero", 1, Notes("after", ctx =>
                {
                    NotePlace(ctx, "goblin", "goblin");
                    NotePlace(ctx, "held", "held");
                    Note(ctx, "scared", ctx.Get("scared").GridPosition != new Vector2Int(5, 6)
                        && ctx.Get("scared").GetMinimumDistanceToTarget(ctx.Get("hero"), chebyshev: false) > MoveAttackMoveRules.DistanceFrom(ctx.Get("scared"), new Vector2Int(5, 6), 0, ctx.Get("hero"), chebyshev: false));
                    ctx.Gm.SetAreaDifficultTerrain(Block(2, 8, 3, 16), false);
                }), Step.Pass())
                .Expect("The goblin's turn is an AI turn", Expect.Controller("goblin", "ai"))
                .Expect("It takes the full-round action, and so does the panicked one", LogCount("too slow for a whole square", 2))
                .Expect("The panicked one is 5 ft. farther off", Fact("scared", true))
                .Expect("It is 5 ft. nearer; the paralyzed one has not moved", v =>
                {
                    ExpectResult still = Fact("held", "5,14")(v);
                    TraceEvent n = v.Of("note").LastOrDefault(e => (e.Str("text") ?? "").StartsWith(NotePrefix + "goblin=6,", StringComparison.Ordinal));
                    return n != null ? still : ExpectResult.Fail("the goblin is not on column 6");
                })
                .Build();
        }

        /// <summary>
        /// A free archer in a solid fog walks its 30 ft. there; a free fighter in a fog cloud does as well. The archer's arrow at
        /// the goblin beside it is still stopped, and a scripted 5-foot step in the solid fog is taken.
        /// </summary>
        private static ScenarioDef FreedomInFog()
        {
            return Foggy("rules/fs-freedom-in-fog", "Freedom of Movement: full speed and the 5-foot step in fog, but no way for an arrow through Solid Fog (PHB p.233, p.281)", "PHB p.233", "PHB p.281", "DR29", "ITM-331")
                .Pc("walker", Fighter("Walker"), 2, 10, Control.Ui)
                .Tweak("walker", c => { Unarmored(c); c.Stats.FreedomOfMovementActive = true; })
                .Pc("cloud", Fighter("Cloud Walker"), 2, 4, Control.Scripted)
                .Tweak("cloud", c => { Unarmored(c); c.Stats.FreedomOfMovementActive = true; })
                .Pc("archer", Fighter("Archer"), 5, 14, Control.Scripted)
                .Tweak("archer", c => { Longbow(c); c.Stats.FreedomOfMovementActive = true; })
                .Npc("goblin", "goblin_warrior", 6, 13, Control.Idle)
                .Tweak("goblin", Sturdy)
                .Initiative("reserve", "walker", "cloud", "archer", "goblin")
                .Turn("reserve", 1, Lays("a solid fog and a fog cloud", ctx =>
                {
                    ctx.Gm.CreateSolidFogArea(At(5, 11), 10, 7, ctx.Get("reserve"), Block(1, 10, 8, 16));
                    ctx.Gm.CreateFogCloudArea(At(5, 4), 10, 5, ctx.Get("reserve"), Block(2, 10, 3, 5));
                }))
                .Turn("walker", 1, Step.Move(8, 10), Notes("after", ctx => NotePlace(ctx, "walker", "walker")))
                .Turn("cloud", 1, Step.Move(8, 4), Notes("after", ctx => NotePlace(ctx, "cloud", "cloud")))
                .Turn("archer", 1, Notes("view", ctx => NoteView(ctx, "beside", "archer", "goblin")), Step.Attack("goblin"), Step.FiveFootStep(4, 14),
                    Notes("after", ctx => NotePlace(ctx, "archer", "archer")))
                .Expect("Both walk 30 ft. in one move", Expect.All(Fact("walker", "8,10"), Fact("cloud", "8,4")))
                .Expect("The goblin beside the archer is seen, but the arrow is refused", Expect.All(Fact("beside", "seen 20/20"), Expect.StepStatus("archer", 1, "Attack", 0, "refused"), NoAttack("archer", "goblin", 1)))
                .Expect("The 5-foot step is taken", Expect.All(Expect.StepStatus("archer", 1, "FiveFootStep", 0, "done"), Fact("archer", "4,14")))
                .Build();
        }

        private static ScenarioDef FiveFootInFog(bool ui)
        {
            return Foggy(ui ? "rules/fs-five-foot-in-fog-ui" : "rules/fs-five-foot-in-fog-ai",
                    (ui ? "A Ui" : "An NPC-path") + " fighter takes no 5-foot step in fog until it has Freedom of Movement (PHB p.144, p.163, p.233)", "PHB p.144", "DR22", "DR29")
                .Pc("hero", Fighter("Hero"), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Tweak("hero", Unarmored)
                .Npc("goblin", "goblin_warrior", 18, 18, Control.Idle)
                .Initiative("reserve", "hero", "goblin")
                .Turn("reserve", 1, Lays("a fog cloud", ctx => ctx.Gm.CreateFogCloudArea(At(5, 10), 10, 5, ctx.Get("reserve"), Block(2, 10, 7, 13))))
                .Turn("hero", 1, Step.FiveFootStep(6, 10),
                    Step.Assert("Freedom of Movement", ctx => { NotePlace(ctx, "first", "hero"); ctx.Get("hero").Stats.FreedomOfMovementActive = true; return true; }),
                    Step.FiveFootStep(6, 10), Notes("after", ctx => NotePlace(ctx, "second", "hero")))
                .Expect("The hero's turn is " + (ui ? "a Ui" : "a scripted") + " turn", Expect.Controller("hero", ui ? "ui" : "scripted"))
                .Expect("The first step is refused", Expect.All(Expect.StepStatus("hero", 1, "FiveFootStep", 0, "refused"), Fact("first", "5,10")))
                .Expect("With Freedom of Movement it is taken", Expect.All(Expect.StepStatus("hero", 1, "FiveFootStep", 1, "done"), Fact("second", "6,10")))
                .Build();
        }

        /// <summary>
        /// An archer and a wizard with one ray of frost in a solid fog, a goblin beside both. The goblin is seen, no arrow reaches
        /// it, and the ray is cast at it. The AI archer looks for another way than the bow.
        /// </summary>
        private static ScenarioDef SolidFogStopsArrow(bool ui)
        {
            ScenarioBuilder b = Foggy(ui ? "rules/fs-solid-fog-stops-arrow-ui" : "rules/fs-solid-fog-stops-arrow-ai",
                    (ui ? "A Ui" : "An AI-run") + " archer in Solid Fog cannot shoot the goblin beside it; a ray can be cast there (PHB p.281)", "SPL-469", "PHB p.281")
                .Pc("archer", Fighter("Archer"), 5, 10, ui ? Control.Ui : Control.Ai)
                .Tweak("archer", Longbow)
                .Pc("mage", Wizard("Ray Mage"), 7, 10, ui ? Control.Ui : Control.Ai)
                .Tweak("mage", c => { Only(c, 0, SpellNames.RAY_OF_FROST); Sturdy(c); })
                .Npc("goblin", "goblin_warrior", 6, 10, Control.Idle)
                .Tweak("goblin", Sturdy)
                .StartCondition("goblin", CombatConditionType.Stunned, 10)
                .Initiative("reserve", "archer", "mage", "goblin")
                .Turn("reserve", 1, Step.Assert("a solid fog over them", ctx => { ctx.Gm.CreateSolidFogArea(At(6, 10), 10, 7, ctx.Get("reserve"), Block(2, 10, 7, 13)); return true; }),
                    Step.Wait(3), Notes("shot", ctx =>
                    {
                        NoteView(ctx, "beside", "archer", "goblin");
                        Note(ctx, "legal", AttackLegality.Check(ctx.Get("archer"), ctx.Get("goblin"), DirectAttackKind.Weapon, null, AttackLegalityChecks.LineOfEffect).Ok);
                    }), Step.Pass());
            if (ui)
                b = b.Turn("archer", 1, Step.Attack("goblin")).Turn("mage", 1, Step.Cast(SpellNames.RAY_OF_FROST, "goblin"))
                    .Expect("The ray is cast at the goblin", Casts("mage", SpellNames.RAY_OF_FROST, "goblin", 1));
            return b
                .Expect("The archer's turn is " + (ui ? "a Ui" : "an AI") + " turn", Expect.Controller("archer", ui ? "ui" : "ai"))
                .Expect("The goblin is seen beside it, the shot is not legal", Expect.All(Fact("beside", "seen 20/20"), Fact("legal", false)))
                .Expect("No arrow is shot", Expect.None("attack", e => e.Str("attacker") == "archer" && e.Bool("ranged")))
                .Build();
        }

        /// <summary>
        /// Two Ui fighters in a solid fog, each with a goblin beside it. One has a dagger and Sanctuary: its throw is refused at
        /// the click and the ward stays; its stab with the same dagger is made and ends the ward. The other has a javelin in the
        /// main hand and a dagger in the off hand: the off-hand throw is refused, the off-hand stab is made.
        /// </summary>
        private static ScenarioDef SolidFogStopsThrowUi()
        {
            void Click(ScenarioContext ctx, string who) => ctx.Gm.OnCellClicked(ctx.Gm.Grid.GetCell(ctx.Get(who).GridPosition));
            return Foggy("rules/fs-solid-fog-stops-throw-ui", "Solid Fog stops a Ui fighter's throw at its neighbour before anything is lost, whichever hand throws, and no melee attack (PHB p.281)", "SPL-469", "PHB p.281", "PHB p.274")
                .Pc("thrower", Fighter("Thrower"), 5, 10, Control.Ui)
                .Tweak("thrower", c => { Sturdy(c); CombatBasicsScenarios.WieldMelee(c, DND35e.Identifiers.ItemID.WeaponDagger); })
                .Pc("twin", Fighter("Twin"), 5, 13, Control.Ui)
                .Tweak("twin", c =>
                {
                    Sturdy(c);
                    CombatBasicsScenarios.WieldMelee(c, DND35e.Identifiers.ItemID.WeaponJavelin);
                    global::Inventory inv = c.GetComponent<InventoryComponent>().CharacterInventory;
                    inv.LeftHandSlot = ItemDatabase.CloneItem(DND35e.Identifiers.ItemID.WeaponDagger);
                    inv.RecalculateStats();
                })
                .Npc("near", "goblin_warrior", 6, 10, Control.Idle)
                .Tweak("near", Sturdy)
                .StartCondition("near", CombatConditionType.Stunned, 10)
                .Npc("far", "goblin_warrior", 6, 13, Control.Idle)
                .Tweak("far", Sturdy)
                .StartCondition("far", CombatConditionType.Stunned, 10)
                .Initiative("reserve", "thrower", "twin", "near", "far")
                .Turn("reserve", 1, Lays("a solid fog over them", ctx => ctx.Gm.CreateSolidFogArea(At(6, 11), 10, 7, ctx.Get("reserve"), Block(2, 10, 7, 16))))
                .Turn("thrower", 1, Notes("throw", ctx =>
                    {
                        AttackLegalityScenarios.Ward(ctx.Get("thrower"), SpellNames.SANCTUARY, 15);
                        ctx.Gm.OnThrownAttackButtonPressed();
                        Note(ctx, "choosing", ctx.Gm.CurrentSubPhase);
                        Click(ctx, "near");
                        Note(ctx, "wardAfterThrow", ctx.Get("thrower").Stats.SanctuaryActive);
                        ctx.Gm.Harness_CancelToActionChoices();
                    }),
                    Step.Attack("near"), Notes("after", ctx => Note(ctx, "wardAfterStab", ctx.Get("thrower").Stats.SanctuaryActive)))
                .Turn("twin", 1, Notes("off-hand throw", ctx =>
                    {
                        ctx.Gm.OnOffHandThrownAttackButtonPressed();
                        Note(ctx, "offChoosing", ctx.Gm.CurrentSubPhase);
                        Click(ctx, "far");
                        Note(ctx, "offThrowSteps", ctx.Get("twin").ProgressiveAttackPool.OffHandStepsUsed);
                        ctx.Gm.Harness_CancelToActionChoices();
                    }),
                    Step.Wait(3), Notes("off-hand stab", ctx =>
                    {
                        ctx.Gm.OnOffHandAttackButtonPressed();
                        Click(ctx, "far");
                        Note(ctx, "offStabSteps", ctx.Get("twin").ProgressiveAttackPool.OffHandStepsUsed);
                    }),
                    Step.Wait(3))
                .Expect("Both turns are Ui turns", Expect.All(Expect.Controller("thrower", "ui"), Expect.Controller("twin", "ui")))
                .Expect("The throw is chosen, refused at the click, and Sanctuary stays", Expect.All(Fact("choosing", GameManager.PlayerSubPhase.SelectingAttackTarget), Fact("wardAfterThrow", true),
                    LogCount("solid fog stops Thrower's ranged weapon attack", 1)))
                .Expect("The stab is the one attack, and ends the ward", Expect.All(Fact("wardAfterStab", false), OneMelee("thrower", "near")))
                .Expect("The off-hand throw is refused, the off-hand stab made", Expect.All(Fact("offChoosing", GameManager.PlayerSubPhase.SelectingAttackTarget), Fact("offThrowSteps", 0), Fact("offStabSteps", 1),
                    LogCount("solid fog stops Twin's ranged weapon attack", 1), OneMelee("twin", "far")))
                .Build();
        }

        private static Func<TraceView, ExpectResult> OneMelee(string by, string target) => v =>
        {
            List<TraceEvent> made = v.Attacks(by, target, false, 1).ToList();
            return made.Count == 1 && !made[0].Bool("ranged") ? ExpectResult.Pass("one melee attack", made[0].Seq) : ExpectResult.Fail(made.Count + " attack(s)");
        };

        /// <summary>Two fighters lifted 20 ft. fall, every falling die a 6: 12 damage in the open; in a solid fog 20 ft. high none, and 6 from 30 ft.</summary>
        private static ScenarioDef FallThroughSolidFog()
        {
            return Foggy("rules/fs-fall-through-solid-fog", "Each 10 ft. of Solid Fog takes 1d6 off a fall (PHB p.281)", "SPL-470", "PHB p.281", "DMG p.303")
                .OnSetup(ctx => ctx.Gm.Grid.CeilingFeet = 60)
                .Pc("open", Fighter("Open Faller"), 12, 10, Control.Idle)
                .Tweak("open", Sturdy)
                .Pc("fogged", Fighter("Fog Faller"), 5, 10, Control.Scripted)
                .Tweak("fogged", Sturdy)
                .Npc("goblin", "goblin_warrior", 18, 18, Control.Idle)
                .Force(6, 6, FallingRules.FallDiceContext, -1)
                .Initiative("reserve", "fogged", "open", "goblin")
                .Turn("reserve", 1, Lays("a solid fog", ctx => ctx.Gm.CreateSolidFogArea(At(5, 10), 10, 7, ctx.Get("reserve"), Block(2, 8, 7, 13))))
                .Turn("fogged", 1, Notes("falls", ctx =>
                {
                    int Lost(string who, int feet)
                    {
                        CharacterController c = ctx.Get(who);
                        int hp = c.Stats.CurrentHP;
                        c.SetElevation(feet, "fixture");
                        ctx.Gm.EvaluateCombatEnd("fs-fall-through-solid-fog fixture");
                        return hp - c.Stats.CurrentHP;
                    }
                    Note(ctx, "open", Lost("open", 20));
                    Note(ctx, "fog20", Lost("fogged", 20));
                    Note(ctx, "fog30", Lost("fogged", 30));
                }), Step.Pass())
                .Expect("2d6 in the open", Fact("open", 12))
                .Expect("In the fog nothing from 20 ft., and 1d6 of 3d6 from 30 ft.", Expect.All(Fact("fog20", 0), Fact("fog30", 6)))
                .Build();
        }

        private static ScenarioDef BlindedWraithFullSpeed()
        {
            return Foggy("rules/fs-blinded-wraith-full-speed", "A blinded wraith flies at full speed; Solid Fog still holds it to 5 ft. a move (MM p.311, PHB p.281)", "CHR-249", "MM p.311", "PHB p.281")
                .Pc("hero", Fighter("Hero"), 18, 18, Control.Idle)
                .Npc("wraith", "wraith", 3, 10, Control.Scripted)
                .Tweak("wraith", Sturdy)
                .StartCondition("wraith", CombatConditionType.Blinded, 10)
                .Initiative("reserve", "wraith", "hero")
                .Turn("reserve", 1, Lays("a solid fog in the east", ctx => ctx.Gm.CreateSolidFogArea(At(17, 10), 10, 7, ctx.Get("reserve"), Block(15, 19, 7, 13))))
                .Turn("wraith", 1, Notes("speed", ctx =>
                    {
                        CharacterController w = ctx.Get("wraith");
                        Note(ctx, "budget", MovementService.SingleMoveBudgetSquares(w));
                        Note(ctx, "step", MovementService.CanStartMovement(w, MoveKind.FiveFootStep).Ok);
                    }),
                    Step.Move(14, 10), Step.Move(15, 10), Notes("after", ctx =>
                    {
                        CharacterController w = ctx.Get("wraith");
                        NotePlace(ctx, "place", "wraith");
                        Note(ctx, "fogStep", MovementTerrain.FogStepRefusal(w) == null);
                        Note(ctx, "next", SquareGridUtils.CalculatePathCost(w, w.GridPosition, new List<Vector2Int> { new Vector2Int(16, 10) }));
                    }))
                .Expect("Its move is 60 ft., and it could take a 5-foot step", Expect.All(Fact("budget", 12), Fact("step", true)))
                .Expect("It flies 55 ft., then one square into the fog", Expect.All(Expect.StepStatus("wraith", 1, "Move", 0, "done"), Expect.StepStatus("wraith", 1, "Move", 1, "done"), Fact("place", "15,10")))
                .Expect("In the fog each square takes a whole move, and there is no 5-foot step", Expect.All(Fact("next", 12), Fact("fogStep", false)))
                .Build();
        }

        private static ScenarioDef BlindFightFogSpeed()
        {
            return Foggy("rules/fs-blind-fight-fog-speed", "With Blind-Fight a creature in fog moves at three quarters of its speed: 20 ft. of a 30-ft. move (PHB p.89)", "R8", "PHB p.89", "CHR-021")
                .Pc("hero", Fighter("Hero"), 3, 10, Control.Ui)
                .Tweak("hero", c => { Unarmored(c); c.Stats.Feats.Add("Blind-Fight"); })
                .Npc("goblin", "goblin_warrior", 18, 18, Control.Idle)
                .Initiative("reserve", "hero", "goblin")
                .Turn("reserve", 1, Lays("a fog cloud", ctx => ctx.Gm.CreateFogCloudArea(At(6, 10), 10, 5, ctx.Get("reserve"), Block(2, 11, 7, 13))))
                .Turn("hero", 1, Notes("costs", ctx =>
                    {
                        CharacterController h = ctx.Get("hero");
                        Note(ctx, "five", ctx.Gm.FindPath(h, new Vector2Int(8, 10), maxRangeOverride: 6).Path?.Count ?? 0);
                        h.ApplyCondition(CombatConditionType.Blinded, 5, "Scenario");
                        Note(ctx, "blinded", h.Stats.ConditionMovementMultiplier);
                        h.RemoveCondition(CombatConditionType.Blinded);
                    }),
                    Step.Move(7, 10), Notes("after", ctx => NotePlace(ctx, "place", "hero")))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("It walks 20 ft.; the way to 25 ft. stops there (22 1/2 ft. is three quarters)", Expect.All(Fact("place", "7,10"), Fact("five", 4)))
                .Expect("Blinded it keeps three quarters too", Fact("blinded", 0.75f))
                .Build();
        }

        /// <summary>The geometry of rules/charge-through-solid-fog with a Fog Cloud: the hero sees the dummy past the fog's edge, every line crosses it.</summary>
        private static ScenarioDef NoChargeAcrossFog()
        {
            return Foggy("rules/fs-no-charge-across-fog", "A fighter that sees its foe past the edge of a fog cannot charge across the fog, with an incorporeal body it could (PHB p.154, p.163)", "CMB-411", "PHB p.154")
                .Pc("hero", Fighter("Hero", 4), 8, 10, Control.Ui)
                .Tweak("hero", c => { Sturdy(c); RulesScenarios.StripOffHand(c); })
                .Npc("dummy", "target_dummy", 14, 11, Control.Idle)
                .Tweak("dummy", Sturdy)
                .Initiative("reserve", "hero", "dummy")
                .Turn("hero", 1, Notes("before", ctx => Note(ctx, "clear", ctx.Gm.CanChargeTargetForAI(ctx.Get("hero"), ctx.Get("dummy")))),
                    Step.Assert("a fog cloud on the line", ctx => { ctx.Gm.CreateFogCloudArea(At(10, 10), 10, 5, ctx.Get("reserve"), Block(10, 11, 7, 10)); return true; }),
                    Step.Wait(3), Notes("fog", ctx =>
                    {
                        CharacterController h = ctx.Get("hero"), d = ctx.Get("dummy");
                        Note(ctx, "sees", h.CanVisuallyPerceive(d));
                        Note(ctx, "fog", ctx.Gm.CanChargeTargetForAI(h, d));
                        Note(ctx, "reason", ctx.Gm.CanCharge(ctx.Gm.ChargeRequestForUi(h, d, false)).Reason.Contains("Fog Cloud is in the way"));
                        h.ConfigureIncorporeal(true);
                        Note(ctx, "incorporeal", ctx.Gm.CanChargeTargetForAI(h, d));
                        h.ConfigureIncorporeal(false);
                    }),
                    Step.Charge("dummy"))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("Legal before the fog; after it the dummy is still seen and the charge refused for the fog", Expect.All(Fact("clear", true), Fact("sees", true), Fact("fog", false), Fact("reason", true)))
                .Expect("An incorporeal charger is not hampered by it (MM p.311)", Fact("incorporeal", true))
                .Expect("The Charge step is refused", Expect.StepStatus("hero", 1, "Charge", 0, "refused"))
                .Build();
        }

        // -- Step 5: light and darkness (R3, R4, DR1, DR2; PHB p.164-165, DMG p.302) --

        private static ScenarioBuilder Lit(LightLevel light, string id, string title, params string[] covers)
            => Rules(id, title, covers).Covers("batch 17 step 5", "CMB-342").Light(light);

        private static void OfRace(CharacterController c, string race) => c.Stats.Race = RaceDatabase.GetRace(race);

        /// <summary>The one attack of the round hits and no miss chance was rolled for it.</summary>
        private static Func<TraceView, ExpectResult> HitsPlainly(string by, string target) => v =>
        {
            TraceEvent a = v.Attacks(by, target, false, 1).FirstOrDefault();
            return a != null && a.Bool("hit") && !a.Bool("conceal") ? ExpectResult.Pass("hit", a.Seq) : ExpectResult.Fail(a == null ? "no attack" : "hit " + a.Bool("hit") + ", conceal " + a.Bool("conceal"));
        };

        /// <summary>
        /// A torch on the ground in a dark room, a human and an elf archer beside it, goblins 30 ft. and 60 ft. from it. To the
        /// human the torch is bright to 20 ft. and dim to 40: 20% at the near goblin, the far one hidden. To the elf both reach
        /// twice as far: the near one is plain, the far one dim.
        /// </summary>
        private static ScenarioDef LowLightDoubles()
        {
            return Lit(LightLevel.Dark, "rules/fs-low-light-doubles", "A torch's light reaches twice as far for an elf's low-light vision (PHB p.165)", "CHR-019", "R3", "DR1", "PHB p.165")
                .MaxRounds(1)
                .Pc("human", Fighter("Human Archer"), 3, 11, Control.Ui)
                .Tweak("human", Longbow)
                .Pc("elf", Fighter("Elf Archer"), 3, 9, Control.Ui)
                .Tweak("elf", c => { Longbow(c); OfRace(c, "Elf"); })
                .Npc("near", "goblin_warrior", 9, 10, Control.Idle)
                .Tweak("near", Sturdy)
                .Npc("far", "goblin_warrior", 15, 10, Control.Idle)
                .Tweak("far", Sturdy)
                .OnSetup(ctx => LightField.Add(new LightSource("Torch", 20, 40).LyingAt(new Vector2Int(3, 10))))
                .Initiative("human", "elf", "near", "far")
                .Force(20, 18, null, -1)
                .Force(100, 15, "Concealment miss chance", -1)
                .Turn("human", 1, Notes("sight", ctx =>
                {
                    NoteView(ctx, "human near", "human", "near");
                    NoteView(ctx, "human far", "human", "far");
                    NoteView(ctx, "elf near", "elf", "near");
                    NoteView(ctx, "elf far", "elf", "far");
                }), Step.Attack("near"))
                .Turn("elf", 1, Step.Attack("near"))
                .Expect("The human has 20% at 30 ft. from the torch, nothing at 60", Expect.All(Fact("human near", "seen 20/20"), Fact("human far", "unseen 50/50")))
                .Expect("The elf sees plainly at 30 ft., with 20% at 60", Expect.All(Fact("elf near", "seen 0/0"), Fact("elf far", "seen 20/20")))
                .Expect("The human's arrow is lost to the dim light (a d% of 15), the elf's hits with none rolled", Expect.All(Lost("human", "near"), HitsPlainly("elf", "near")))
                .Build();
        }

        /// <summary>A dwarf archer and a goblin 60 ft. off in the dark. The dwarf shoots; the goblin steps back 5 ft., and nobody sees anybody.</summary>
        private static ScenarioDef DarkvisionEdge()
        {
            return Lit(LightLevel.Dark, "rules/fs-darkvision-edge", "Darkvision ends at 60 ft.: a target there, none at 65 (PHB p.164)", "CHR-019", "R3", "PHB p.164")
                .MaxRounds(2)
                .Pc("dwarf", Fighter("Dwarf Archer"), 3, 10, Control.Ui)
                .Tweak("dwarf", c => { Longbow(c); OfRace(c, "Dwarf"); })
                .Npc("goblin", "goblin_warrior", 15, 10, Control.Scripted)
                .Tweak("goblin", Sturdy)
                .Initiative("dwarf", "goblin")
                .Force(20, 18, null, -1)
                .Turn("dwarf", 1, Notes("sight", ctx => { NoteView(ctx, "at 60", "dwarf", "goblin"); NoteView(ctx, "back at 60", "goblin", "dwarf"); }), Step.Attack("goblin"))
                .Turn("goblin", 1, Step.Move(16, 10))
                .Turn("dwarf", 2, Notes("sight", ctx => { NoteView(ctx, "at 65", "dwarf", "goblin"); NoteView(ctx, "back at 65", "goblin", "dwarf"); Note(ctx, "offered", MarkOn(ctx, "goblin")); }))
                .Expect("At 60 ft. both see, at 65 neither", Expect.All(Fact("at 60", "seen 0/0"), Fact("back at 60", "seen 0/0"), Fact("at 65", "unseen 50/50"), Fact("back at 65", "unseen 50/50")))
                .Expect("The dwarf shoots in round 1 and has no target in round 2", Expect.All(HitsPlainly("dwarf", "goblin"), Fact("offered", HighlightType.RangeClose)))
                .Build();
        }

        /// <summary>
        /// A human fighter in the dark with a goblin beside it (darkvision) that it hears. -ui: its blow is lost to a d% of 40 of
        /// 50; it is refused the run, the withdraw and the 5-foot step, and walks 15 ft. with its 30. -ai: the AI-run fighter
        /// strikes blind as well.
        /// </summary>
        private static ScenarioDef DarkBlinds(bool ui)
        {
            ScenarioBuilder b = Lit(LightLevel.Dark, ui ? "rules/fs-dark-blinds-ui" : "rules/fs-dark-blinds-ai",
                    (ui ? "A Ui" : "An AI-run") + " human fighter in the dark is in effect blinded (DMG p.302)", "CHR-183", "GRID-039", "R4", "DR2", "DMG p.302", "PHB p.144", "PHB p.163")
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero", 5), 10, 10, ui ? Control.Ui : Control.Ai)
                .Tweak("hero", c =>
                {
                    RulesScenarios.StripOffHand(c);
                    Unarmored(c);
                    c.Stats.Bonuses.Set("scenario_listen", BonusTarget.Skill, BonusType.Circumstance, 60, "Scenario fixture", "Listen");
                })
                .Npc("goblin", "goblin_warrior", 11, 10, Control.Scripted)
                .Tweak("goblin", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Initiative("goblin", "hero")
                .Force(20, 18, null, -1)
                .Force(100, 40, "Concealment miss chance", -1)
                .Turn("goblin", 1, Notes("sight", ctx =>
                {
                    CharacterController h = ctx.Get("hero");
                    NoteView(ctx, "hero", "hero", "goblin");
                    NoteView(ctx, "goblin", "goblin", "hero");
                    Note(ctx, "armor", h.Stats.ConditionACPenalty + " " + h.Stats.DeniedDexToAcByCondition);
                    Note(ctx, "goblin armor", ctx.Get("goblin").Stats.ConditionACPenalty);
                    LightField.Ambient = LightLevel.Bright;
                    Note(ctx, "lit armor", h.Stats.ConditionACPenalty);
                    LightField.Ambient = LightLevel.Dark;
                }), Step.Attack("hero"));
            if (ui)
                b = b.Turn("hero", 1, Notes("moves", ctx =>
                    {
                        CharacterController h = ctx.Get("hero");
                        Note(ctx, "three", ctx.Gm.FindPath(h, new Vector2Int(7, 10), maxRangeOverride: 6).Path?.Count ?? 0);
                        Note(ctx, "four", ctx.Gm.FindPath(h, new Vector2Int(6, 10), maxRangeOverride: 6).Path?.Count ?? 0);
                    }),
                    Step.Run(3, 10), Step.Withdraw(8, 10), Step.FiveFootStep(9, 10), Step.Attack("goblin"), Step.Move(7, 10), Notes("after", ctx => NotePlace(ctx, "place", "hero")))
                    .Expect("Run, withdraw and 5-foot step are refused", Expect.All(Expect.StepStatus("hero", 1, "Run", 0, "refused"),
                        Expect.StepStatus("hero", 1, "Withdraw", 0, "refused"), Expect.StepStatus("hero", 1, "FiveFootStep", 0, "refused")))
                    .Expect("A move of 30 ft. takes it 15 ft.", Expect.All(Fact("three", 3), Fact("four", 3), Expect.StepStatus("hero", 1, "Move", 0, "done"), Fact("place", "7,10")));
            return b
                .Expect("The hero's turn is " + (ui ? "a Ui" : "an AI") + " turn", Expect.Controller("hero", ui ? "ui" : "ai"))
                .Expect("The hero does not see the goblin, the goblin sees the hero", Expect.All(Fact("hero", "unseen 50/50"), Fact("goblin", "seen 0/0")))
                .Expect("-2 AC and no Dexterity bonus, for the hero and in the dark only", Expect.All(Fact("armor", "-2 True"), Fact("goblin armor", 0), Fact("lit armor", 0)))
                .Expect("The goblin strikes with no miss chance", HitsPlainly("goblin", "hero"))
                .Expect("The hero's blow is lost to the 50% (a d% of 40)", Lost("hero", "goblin"))
                .Build();
        }

        /// <summary>
        /// A human archer in the dark, 30 ft. from an AI-run goblin that carries a light, bright to 5 ft., and has lost its darkvision. The archer
        /// shoots with no miss chance and the goblin has no Dexterity bonus against it; the goblin finds nobody to attack.
        /// </summary>
        private static ScenarioDef DarkArcherSeesLitFoe()
        {
            return Lit(LightLevel.Dark, "rules/fs-dark-archer-sees-lit-foe", "An archer in the dark sees a lit foe that does not see it (DMG p.22, p.67)", "DR1", "R3", "DMG p.67")
                .MaxRounds(1)
                .Pc("archer", Fighter("Archer"), 5, 10, Control.Ui)
                .Tweak("archer", Longbow)
                .Npc("goblin", "goblin_warrior", 11, 10, Control.Ai)
                .Tweak("goblin", c => { Sturdy(c); c.Stats.Senses = new CreatureSenses(); })
                .OnSetup(ctx => LightField.Add(new LightSource("Ember", 5, 5).BorneBy(ctx.Get("goblin"))))
                .Initiative("archer", "goblin")
                .Force(20, 18, null, -1)
                .Turn("archer", 1, Notes("sight", ctx =>
                {
                    NoteView(ctx, "archer", "archer", "goblin");
                    NoteView(ctx, "goblin", "goblin", "archer");
                    Note(ctx, "dex", UnseenAttacker.Capture(ctx.Get("archer"), ctx.Get("goblin")).DeniesTargetDex(true));
                }), Step.Attack("goblin"))
                .Expect("The archer sees the goblin, the goblin not the archer", Expect.All(Fact("archer", "seen 0/0"), Fact("goblin", "unseen 50/50")))
                .Expect("The arrow hits with no miss chance, and the goblin has no Dexterity bonus against it", Expect.All(HitsPlainly("archer", "goblin"), Fact("dex", true)))
                .Expect("The goblin's turn is an AI turn; it goes where the arrow came from and attacks only once its ember shows the archer (batch 17 step 6, DR9, DR11)",
                    Expect.All(Expect.Controller("goblin", "ai"), LogCount("is struck by something unseen to the west", 1), v =>
                    {
                        TraceEvent a = v.Attacks("goblin", "archer", false, 1).FirstOrDefault(), seen = v.Log("spots Archer after searching").FirstOrDefault();
                        return a == null || seen != null && seen.Seq < a.Seq ? ExpectResult.Pass(a == null ? "no attack" : "after it saw the archer") : ExpectResult.Fail("attacks an archer it does not see", a.Seq);
                    }))
                .Build();
        }

        /// <summary>
        /// A basilisk's gaze in a dim room. The d% for the dimly lit gazer shows 20 in round 1 (the human saves not) and 21 in
        /// round 2 (it saves); the dwarf beside it, with darkvision, saves in both rounds and rolls no d%.
        /// </summary>
        private static ScenarioDef GazeInDimLight()
        {
            return Lit(LightLevel.Shadowy, "rules/fs-gaze-in-dim-light", "A gazer in dim light is met without a save 20% of the time, but as ever by darkvision (DMG p.294)", "CRE-468", "R3", "R4", "DMG p.294")
                .MaxRounds(2)
                .Npc("gazer", "goblin_warrior", 10, 10, Control.Idle)
                .Tweak("gazer", c => { Sturdy(c); c.ConfigureAuraAbility(NPCDatabase.Get("basilisk").AuraAbility); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Pc("human", Fighter("Human Looker"), 13, 10, Control.Ui)
                .Tweak("human", Sturdy)
                .Pc("dwarf", Fighter("Dwarf Looker"), 13, 12, Control.Ui)
                .Tweak("dwarf", c => { Sturdy(c); OfRace(c, "Dwarf"); })
                .Initiative("gazer", "human", "dwarf")
                .Force(20, 20, GazeRules.SaveDiceContext, -1)
                .Force(100, 20, GazeRules.ObscuredDiceContext).Force(100, 21, GazeRules.ObscuredDiceContext, -1)
                .Turn("human", 1, Notes("sight", ctx => { NoteView(ctx, "human", "human", "gazer"); NoteView(ctx, "dwarf", "dwarf", "gazer"); }), Step.Pass())
                .Turn("dwarf", 1, Step.Pass()).Turn("human", 2, Step.Pass()).Turn("dwarf", 2, Step.Pass())
                .Expect("The gazer is dim to the human and plain to the dwarf", Expect.All(Fact("human", "seen 20/20"), Fact("dwarf", "seen 0/0")))
                .Expect("The human needs no save at 20 in round 1, one at 21 in round 2", v =>
                    v.Specials(SpecialTrace.GazeObscured, "human").Count(m => m.Round == 1) == 1 && v.Specials(SpecialTrace.GazeSave, "human").All(m => m.Round == 2) && v.Specials(SpecialTrace.GazeSave, "human").Any()
                        ? ExpectResult.Pass("as rolled") : ExpectResult.Fail(v.Specials(SpecialTrace.GazeObscured, "human").Count + " obscured, " + v.Specials(SpecialTrace.GazeSave, "human").Count + " save(s)"))
                .Expect("The dwarf saves both times", Expect.All(Marks(SpecialTrace.GazeSave, "dwarf", 2), Marks(SpecialTrace.GazeObscured, "dwarf", 0)))
                .Build();
        }

        // -- Step 5b: who bears which light (R3, R6, DR18; PHB Table 9-7) --

        /// <summary>A sword in the right hand and <paramref name="light"/> in the left.</summary>
        private static void SwordAnd(CharacterController c, DND35e.Identifiers.ItemID light)
        {
            Sturdy(c);
            CombatBasicsScenarios.WieldMelee(c, DND35e.Identifiers.ItemID.WeaponLongsword);
            c.InventoryComp.CharacterInventory.LeftHandSlot = ItemDatabase.CloneItem(light);
            c.InventoryComp.CharacterInventory.RecalculateStats();
        }

        /// <summary>
        /// A human with a torch in the left hand, a human archer beside it, goblins at 20 ft., 40 ft. and 45 ft. from the torch. The
        /// archer has the first plain, the second at 20%, the third not at all, until the bearer has walked 10 ft. toward it.
        /// </summary>
        private static ScenarioDef TorchRadius()
        {
            return Lit(LightLevel.Dark, "rules/fs-torch-radius", "A torch in a hand is bright to 20 ft. and dim to 40, and goes along with its bearer (PHB p.165)", "ITM-492", "R3", "PHB p.165")
                .MaxRounds(1)
                .Pc("bearer", Fighter("Torch Bearer"), 5, 10, Control.Ui)
                .Tweak("bearer", c => SwordAnd(c, DND35e.Identifiers.ItemID.WeaponTorch))
                .Pc("archer", Fighter("Archer"), 5, 8, Control.Ui)
                .Tweak("archer", Longbow)
                .Npc("near", "goblin_warrior", 9, 10, Control.Idle)
                .Tweak("near", Sturdy)
                .Npc("dim", "goblin_warrior", 13, 10, Control.Idle)
                .Tweak("dim", Sturdy)
                .Npc("far", "goblin_warrior", 14, 10, Control.Idle)
                .Tweak("far", Sturdy)
                .Initiative("bearer", "archer", "near", "dim", "far")
                .Force(20, 18, null, -1)
                .Force(100, 100, "Concealment miss chance", -1)
                .Turn("bearer", 1, Notes("sight", ctx =>
                {
                    NoteView(ctx, "near", "archer", "near");
                    NoteView(ctx, "dim", "archer", "dim");
                    NoteView(ctx, "far", "archer", "far");
                }), Step.Move(6, 11), Notes("after", ctx => NoteView(ctx, "after", "archer", "far")))
                .Turn("archer", 1, Step.Attack("far"))
                .Expect("20 ft. plain, 40 ft. dim, 45 ft. hidden", Expect.All(Fact("near", "seen 0/0"), Fact("dim", "seen 20/20"), Fact("far", "unseen 50/50")))
                .Expect("The bearer 5 ft. nearer, the third is dim, and shot at", Expect.All(Fact("after", "seen 20/20"), v =>
                    v.Attacks("archer", "far", false, 1).Count == 1 ? ExpectResult.Pass("one shot") : ExpectResult.Fail(v.Attacks("archer", "far", false, 1).Count + " shot(s)")))
                .Build();
        }

        /// <summary>
        /// A human wizard and a goblin 20 ft. off in the dark. Light on itself shows the goblin; it steps into a magical darkness and
        /// the goblin is gone; it steps out of it and sees the goblin again: the spell never ended. -ai: the NPC path.
        /// </summary>
        private static ScenarioDef LightSpell(bool ui)
        {
            return WithReserve(Lit(LightLevel.Dark, ui ? "rules/fs-light-spell-ui" : "rules/fs-light-spell-ai",
                    (ui ? "A Ui" : "An NPC-path") + " wizard's Light spell lights the dark, gives nothing in magical darkness and shines again outside (PHB p.248)", "SPL-044", "SPL-131", "R3", "PHB p.248"))
                .MaxRounds(2)
                .Pc("mage", Wizard("Light Mage"), 6, 10, ui ? Control.Ui : Control.Scripted)
                .Tweak("mage", c => { Only(c, 0, SpellNames.LIGHT); Sturdy(c); })
                .Npc("goblin", "goblin_warrior", 10, 10, Control.Idle)
                .Tweak("goblin", Sturdy)
                .Initiative("reserve", "mage", "goblin")
                .Turn("reserve", 1, Lays("a darkness west of the mage", ctx =>
                    ctx.Gm.CreateDarknessArea(At(4, 10), 100, 5, ctx.Get("reserve"), Block(3, 5, 8, 12), 2)))
                .Turn("mage", 1, Notes("before", ctx => NoteView(ctx, "before", "mage", "goblin")),
                    Step.Cast(SpellNames.LIGHT, "mage"),
                    Notes("lit", ctx => NoteView(ctx, "lit", "mage", "goblin")),
                    Step.Move(5, 10),
                    Notes("in the darkness", ctx => { NoteView(ctx, "within", "mage", "goblin"); Note(ctx, "effect", ctx.Get("mage").StatusEffectManager.HasEffect(SpellNames.LIGHT)); }),
                    ui ? Step.EndTurn() : Step.Pass())
                .Turn("mage", 2, Step.Move(6, 10), Notes("out again", ctx => NoteView(ctx, "again", "mage", "goblin")), ui ? Step.EndTurn() : Step.Pass())
                .Expect("The mage's turn is " + (ui ? "a Ui" : "an NPC-path") + " turn", Expect.Controller("mage", ui ? "ui" : "scripted"))
                .Expect("Light is cast on the mage", Casts("mage", SpellNames.LIGHT, "mage", 1))
                .Expect("Hidden before, plain after", Expect.All(Fact("before", "unseen 50/50"), Fact("lit", "seen 0/0")))
                .Expect("No light from inside the darkness, but the spell lasts and shines again outside", Expect.All(Fact("within", "unseen 50/50"), Fact("effect", true), Fact("again", "seen 0/0")))
                .Build();
        }

        /// <summary>
        /// A human fighter drops its torch (a free action) and walks 30 ft. away: the goblin beside the torch stays in its light.
        /// Then sleet falls on the torch; once it is out, the dark hides the goblin after the sleet too.
        /// </summary>
        private static ScenarioDef DroppedTorchBurns()
        {
            return WithReserve(Lit(LightLevel.Dark, "rules/fs-dropped-torch-burns", "A dropped torch goes on burning where it lies, until driving sleet puts it out (PHB p.165, p.280)", "ITM-492", "DR18", "R6", "PHB p.280"))
                .MaxRounds(2)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Ui)
                .Tweak("hero", c => { SwordAnd(c, DND35e.Identifiers.ItemID.WeaponTorch); Unarmored(c); })
                .Npc("goblin", "goblin_warrior", 13, 10, Control.Idle)
                .Tweak("goblin", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Initiative("hero", "goblin", "reserve")
                .Turn("hero", 1, Step.ActionItem(ActionIds.DropItem, DND35e.Identifiers.ItemIDs.TORCH), Step.Move(4, 10),
                    Notes("sight", ctx =>
                    {
                        NoteView(ctx, "lit", "hero", "goblin");
                        Note(ctx, "sources", LightField.Sources.Count);
                        Note(ctx, "at the hero", LightField.At(ctx.Get("hero").GridPosition, 0, null));
                    }), Step.EndTurn())
                .Turn("reserve", 1, Lays("sleet over the torch", ctx =>
                    ctx.Gm.CreateSleetStormArea(At(10, 10), 1, 5, ctx.Get("reserve"), Block(9, 11, 9, 11))))
                .Turn("hero", 2, Notes("after", ctx => { NoteView(ctx, "out", "hero", "goblin"); Note(ctx, "left", LightField.Sources.Count); }), Step.EndTurn())
                .Expect("The drop is made, and the walk", Expect.All(Expect.StepStatus("hero", 1, "Action", 0, "done"), Expect.StepStatus("hero", 1, "Move", 0, "done")))
                .Expect("From 45 ft. the hero still sees the goblin by the torch, in its dim light itself", Expect.All(Fact("lit", "seen 0/0"), Fact("sources", 1), Fact("at the hero", LightLevel.Shadowy)))
                .Expect("The sleet puts it out and the goblin is hidden", Expect.All(LogCount("Torch on the ground goes out", 1), Fact("left", 0), Fact("out", "unseen 50/50")))
                .Build();
        }

        /// <summary>
        /// A lantern archon 15 ft. from a goblin, a human archer 35 ft. off in the dark. By the archon's glow the archer sees the
        /// goblin plainly and shoots it; the archon invisible, its light still shines and it is unseen itself.
        /// </summary>
        private static ScenarioDef ArchonLightsDark()
        {
            return Lit(LightLevel.Dark, "rules/fs-archon-lights-dark", "A lantern archon glows like a torch, also while invisible (MM p.16, PHB p.245)", "CRE-481", "R3", "MM p.16")
                .MaxRounds(1)
                .Pc("archer", Fighter("Archer"), 3, 10, Control.Ui)
                .Tweak("archer", Longbow)
                .Npc("goblin", "goblin_warrior", 10, 10, Control.Idle)
                .Tweak("goblin", Sturdy)
                .Npc("archon", "lantern_archon", 13, 10, Control.Idle)
                .Tweak("archon", Sturdy)
                .Initiative("archer", "goblin", "archon")
                .Force(20, 18, null, -1)
                .Turn("archer", 1, Notes("sight", ctx =>
                {
                    CharacterController a = ctx.Get("archon");
                    NoteView(ctx, "goblin", "archer", "goblin");
                    NoteView(ctx, "archon", "archer", "archon");
                    AddSpell(a, SpellNames.INVISIBILITY);
                    a.ApplyInvisibilityEffect(10, a, isMoving: false);
                    NoteView(ctx, "goblin still", "archer", "goblin");
                    Note(ctx, "archon hidden", !ctx.Get("archer").CanVisuallyPerceive(a));
                }), Step.Attack("goblin"))
                .Expect("Goblin and archon are plain to see", Expect.All(Fact("goblin", "seen 0/0"), Fact("archon", "seen 0/0")))
                .Expect("Invisible, the archon still lights the goblin", Expect.All(Fact("goblin still", "seen 0/0"), Fact("archon hidden", true)))
                .Expect("The arrow hits with no miss chance rolled", HitsPlainly("archer", "goblin"))
                .Build();
        }

        // ── Step 6: noticing the unseen ─────────────────────────────────

        private static ScenarioBuilder Unseen(string id, string title, params string[] covers)
            => Rules(id, title, covers).Covers("batch 17 step 6", "CMB-182", "DMG p.295");

        /// <summary>Invisible from the start, by a spell as a cast would leave it.</summary>
        private static void Invisible(CharacterController c)
        {
            Sturdy(c);
            AddSpell(c, SpellNames.INVISIBILITY);
            c.ApplyInvisibilityEffect(10, c, isMoving: false);
        }

        private static void Skill(CharacterController c, string skill, int bonus)
            => c.Stats.Bonuses.Set("scenario_" + skill, BonusTarget.Skill, BonusType.Circumstance, bonus, "Scenario fixture", skill);

        /// <summary>Notes what <paramref name="who"/> knows of a foe it does not see: "square", "direction 0,1", "presence", "remembered" or "nothing".</summary>
        private static void NoteKnown(ScenarioContext ctx, string key, string who, string foe)
        {
            LastKnownPositionTracker t = LastKnownPositionTracker.Ensure(ctx.Get(who));
            CharacterController f = ctx.Get(foe);
            string known = t.IsPinpointedThisRound(f) ? "square"
                : t.TryGetPresence(f, out NoticedPresence p) ? (p.Direction.HasValue ? "direction " + p.Direction.Value.x + "," + p.Direction.Value.y : "presence")
                : t.HasLastKnownPosition(f) ? "remembered" : "nothing";
            Note(ctx, key, known);
        }

        /// <summary>The number of forced d20s rolled in <paramref name="round"/> for <paramref name="context"/>.</summary>
        private static Func<TraceView, ExpectResult> Rolls(string context, int round, int count) => v =>
        {
            int n = v.Of("dice").Count(e => e.Round == round && (e.Str("ctx") ?? "").Contains(context));
            return n == count ? ExpectResult.Pass(n + " roll(s)") : ExpectResult.Fail(n + " roll(s) of '" + context + "' in round " + round + ", expected " + count);
        };

        /// <summary>
        /// An invisible goblin nobody has seen creeps 10 ft., 20 ft. off. Its Move Silently shows 10, the listener's d20 19: the DC
        /// is met, not beaten by 10. In round 1 it has done nothing yet, and nobody rolls.
        /// </summary>
        private static ScenarioDef HearPresence(bool ui)
        {
            ScenarioBuilder b = Unseen(ui ? "rules/fs-hear-presence-ui" : "rules/fs-hear-presence-ai",
                    (ui ? "A Ui" : "An AI") + " creature hears that something unseen is near, and no more (DMG p.32, p.295)", "R9", "DR21", "PHB p.78").MaxRounds(2);
            if (ui)
                b.Pc("listener", Fighter("Listener", 5), 10, 10, Control.Ui).Npc("sneak", "goblin_warrior", 14, 10, Control.Scripted);
            else
                b.Npc("listener", "goblin_warrior", 10, 10, Control.Ai).Pc("sneak", ActorSource.Stats(() => CastPipelineScenarios.Wizard("Sneak", 5)), 14, 10, Control.Scripted);
            return b.Tweak("listener", Sturdy).Tweak("sneak", Invisible)
                .Initiative("listener", "sneak")
                .Force(20, 10, NoticeRules.MoveSilentlyDiceContext, -1)
                .Force(20, 19, null, -1)
                .Turn("sneak", 1, Notes("before", ctx => NoteKnown(ctx, "r1", "listener", "sneak")), Step.Move(14, 12))
                .Turn("sneak", 2, Notes("after", ctx => NoteKnown(ctx, "r2", "listener", "sneak")), Step.Pass())
                .Expect("The listener's turn is " + (ui ? "a Ui" : "an AI") + " turn", Expect.Controller("listener", ui ? "ui" : "ai"))
                .Expect("Round 1: nothing made a sound, so nothing is rolled", Expect.All(Rolls(NoticeRules.ListenDiceContext, 1, 0), Fact("r1", "nothing")))
                .Expect("Round 2: one Listen and one Move Silently roll" + (ui ? "" : ", and the goblin, with nothing to go by, listens again"), Expect.All(Rolls(NoticeRules.ListenDiceContext, 2, ui ? 1 : 2), Rolls(NoticeRules.MoveSilentlyDiceContext, 2, 1)))
                .Expect("It hears that something is there, not where", Expect.All(Fact("r2", "presence"), LogCount("hears something unseen nearby", 1), LogCount("something unseen (at|to)", 0)))
                .Build();
        }

        /// <summary>
        /// An invisible wizard creeps along the north side, 35 ft. from an AI goblin that never saw it. The goblin beats the DC by
        /// 10 and learns the direction, and its search goes north.
        /// </summary>
        private static ScenarioDef HearDirectionBy10()
        {
            return Unseen("rules/fs-hear-direction-by-10", "An AI goblin hears where an unseen wizard is moving, and looks for it that way (DMG p.32, p.295)", "R9", "DR11")
                .MaxRounds(2)
                .Pc("sneak", Wizard("Sneak"), 10, 17, Control.Scripted)
                .Tweak("sneak", Invisible)
                .Npc("goblin", "goblin_warrior", 10, 10, Control.Ai)
                .Tweak("goblin", Sturdy)
                .Initiative("goblin", "sneak")
                .Force(20, 3, NoticeRules.MoveSilentlyDiceContext, -1)
                .Force(20, 19, null, -1)
                .Force(100, 40, "Concealment miss chance", -1)
                .Turn("sneak", 1, Step.Move(11, 17), Notes("start", ctx => Note(ctx, "north.r1", ctx.Get("goblin").GridPosition.y)))
                .Turn("sneak", 2, Notes("after", ctx =>
                {
                    NoteKnown(ctx, "r2", "goblin", "sneak");
                    Note(ctx, "went north", ctx.Get("goblin").GridPosition.y >= 13);
                }), Step.Pass())
                .Expect("The goblin's turn is an AI turn", Expect.Controller("goblin", "ai"))
                .Expect("It learns the direction, not the square", Expect.All(Fact("r2", "direction 0,1"), LogCount("hears something unseen to the north\\.", 1), LogCount("something unseen at", 0)))
                .Expect("and searches that way", Fact("went north", true))
                .Build();
        }

        /// <summary>
        /// A Ui archer with keen ears and an invisible goblin 25 ft. off, which it never saw. Beaten by 20, the check tells the
        /// square; the arrow is rolled at it, past the 50% on a d% of 60.
        /// </summary>
        private static ScenarioDef PinpointBy20()
        {
            return Unseen("rules/fs-pinpoint-by-20", "An archer that beats the Listen DC by 20 knows the square of an unseen goblin and shoots at it (DMG p.295)", "R9", "PHB p.152")
                .MaxRounds(2)
                .Pc("archer", Fighter("Archer", 5), 10, 10, Control.Ui)
                .Tweak("archer", c => { Longbow(c); Skill(c, "Listen", 20); })
                .Npc("goblin", "goblin_warrior", 15, 10, Control.Scripted)
                .Tweak("goblin", Invisible)
                .Initiative("archer", "goblin")
                .Force(20, 5, NoticeRules.MoveSilentlyDiceContext, -1)
                .Force(20, 19, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("goblin", 1, Step.Move(15, 11))
                .Turn("archer", 2, Notes("known", ctx => { NoteKnown(ctx, "r2", "archer", "goblin"); NoteView(ctx, "view", "archer", "goblin"); }), Step.Attack("goblin"))
                .Expect("The archer knows the square of a goblin it does not see", Expect.All(Fact("r2", "square"), Fact("view", "unseen 50/50"), LogCount("hears something unseen at \\(15, 11\\)", 1)))
                .Expect("Its arrow is rolled at that square and hits", v =>
                {
                    TraceEvent a = v.Attacks("archer", "goblin", false, 2).FirstOrDefault();
                    return a != null && a.Bool("hit") && a.Int("die") == 19 ? ExpectResult.Pass("hit", a.Seq) : ExpectResult.Fail(a == null ? "no attack" : "die " + a.Int("die") + ", hit " + a.Bool("hit"));
                })
                .Build();
        }

        /// <summary>
        /// Sleet falls between a deaf fighter and a goblin 15 ft. off; the goblin walks up unseen and strikes it. The blow tells the
        /// fighter its square, and its own blow is rolled there and not at the square where it last saw the goblin.
        /// </summary>
        private static ScenarioDef StruckKnowsSquare()
        {
            return WithReserve(Unseen("rules/fs-struck-knows-square", "A fighter struck by an unseen neighbour knows its square and strikes back (DMG p.295)", "R12", "PHB p.280"))
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Ui)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Sturdy(c); })
                .StartCondition("hero", CombatConditionType.Deafened, 10)
                .Npc("goblin", "goblin_warrior", 13, 10, Control.Scripted)
                .Tweak("goblin", Sturdy)
                .Initiative("reserve", "goblin", "hero")
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("reserve", 1, Lays("sleet over them", ctx =>
                    ctx.Gm.CreateSleetStormArea(At(12, 10), 10, 5, ctx.Get("reserve"), Block(8, 15, 7, 14))))
                .Turn("goblin", 1, Step.Move(11, 10), Notes("before", ctx => NoteKnown(ctx, "before", "hero", "goblin")),
                    Step.Attack("hero"), Notes("after", ctx => NoteKnown(ctx, "struck", "hero", "goblin")))
                .Turn("hero", 1, Notes("own turn", ctx => Note(ctx, "right", LastKnownPositionTracker.Ensure(ctx.Get("hero")).StandsWhereBelieved(ctx.Get("goblin")))), Step.Attack("goblin"))
                .Expect("Until the blow the hero remembers the old square; the blow tells it the new one", Expect.All(Fact("before", "remembered"), Fact("struck", "square"),
                    LogCount("is struck by something unseen at \\(11, 10\\)", 1)))
                .Expect("In its own turn it still knows", Fact("right", true))
                .Expect("Its blow is rolled there and hits", v =>
                {
                    TraceEvent a = v.Attacks("hero", "goblin", false, 1).FirstOrDefault();
                    return a != null && a.Bool("hit") && a.Int("die") == 18 ? ExpectResult.Pass("hit", a.Seq) : ExpectResult.Fail(a == null ? "no attack" : "die " + a.Int("die") + ", hit " + a.Bool("hit"));
                })
                .Build();
        }

        /// <summary>A deaf human with a torch in a dark room, and a goblin archer 55 ft. to the north, beyond its light.</summary>
        private static ScenarioDef ShotGivesDirection()
        {
            return Lit(LightLevel.Dark, "rules/fs-shot-gives-direction", "An arrow out of the dark tells the one it hits the direction, not the square (DMG p.295)", "DR9", "R12", "CMB-182")
                .Covers("batch 17 step 6")
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero", 5), 10, 3, Control.Scripted)
                .Tweak("hero", c => SwordAnd(c, DND35e.Identifiers.ItemID.WeaponTorch))
                .StartCondition("hero", CombatConditionType.Deafened, 10)
                .Npc("archer", "goblin_warrior", 10, 14, Control.Scripted)
                .Tweak("archer", Longbow)
                .Initiative("archer", "hero")
                .Force(20, 18, null, -1)
                .Turn("archer", 1, Notes("before", ctx => { NoteView(ctx, "view", "hero", "archer"); NoteKnown(ctx, "before", "hero", "archer"); }),
                    Step.Attack("hero"), Notes("after", ctx => NoteKnown(ctx, "after", "hero", "archer")))
                .Expect("The hero has not seen the archer", Expect.All(Fact("view", "unseen 50/50"), Fact("before", "nothing")))
                .Expect("The arrow hits", v => v.Attacks("archer", "hero", false, 1).Any(a => a.Bool("hit")) ? ExpectResult.Pass("hit") : ExpectResult.Fail("no hit"))
                .Expect("and tells the direction only", Expect.All(Fact("after", "direction 0,1"), LogCount("is struck by something unseen to the north", 1)))
                .Build();
        }

        /// <summary>
        /// A mage under Greater Invisibility hits a deaf goblin with a ray from 15 ft., walks up and touches it. The ray tells its
        /// direction, the touch the mage's square.
        /// </summary>
        private static ScenarioDef SpellTouchTells()
        {
            return Unseen("rules/fs-spell-touch-tells", "A ray from an unseen mage tells its direction, a touch the mage's square (DMG p.295)", "R12", "DR9", "CMB-303")
                .MaxRounds(2)
                .Pc("mage", Wizard("Mage"), 10, 13, Control.Scripted)
                .Tweak("mage", c =>
                {
                    CastPipelineScenarios.Prepare(c, 1, SpellNames.RAY_OF_ENFEEBLEMENT);
                    CastPipelineScenarios.AddWizardSlot(c, 1, SpellNames.SHOCKING_GRASP);
                    Sturdy(c);
                    AddSpell(c, SpellNames.GREATER_INVISIBILITY);
                })
                .Npc("goblin", "goblin_warrior", 10, 10, Control.Idle)
                .Tweak("goblin", c => { Sturdy(c); Skill(c, "Spot", -40); })
                .StartCondition("goblin", CombatConditionType.Deafened, 10)
                .Initiative("mage", "goblin")
                .Force(20, 18, null, -1)
                .Turn("mage", 1, Step.Cast(SpellNames.RAY_OF_ENFEEBLEMENT, "goblin"), Notes("ray", ctx => NoteKnown(ctx, "ray", "goblin", "mage")))
                .Turn("mage", 2, Step.Move(10, 11), Step.Cast(SpellNames.SHOCKING_GRASP, "goblin"), Notes("touch", ctx => { NoteKnown(ctx, "touch", "goblin", "mage"); NoteView(ctx, "view", "goblin", "mage"); }))
                .Expect("The goblin does not see the mage", Fact("view", "unseen 50/50"))
                .Expect("The ray tells the direction only", Expect.All(Fact("ray", "direction 0,1"), LogCount("is struck by something unseen to the north", 1)))
                .Expect("The touch tells the square", Expect.All(Fact("touch", "square"), LogCount("is struck by something unseen at \\(10, 11\\)", 1)))
                .Build();
        }

        /// <summary>
        /// A deaf fighter with sharp eyes and an invisible goblin 25 ft. off that does nothing in round 1 and moves in round 2: no
        /// Spot roll in rounds 1 and 2, one in round 3, which finds it.
        /// </summary>
        private static ScenarioDef SpotNeedsNewChance()
        {
            return Unseen("rules/fs-spot-needs-new-chance", "A free Spot check against an invisible goblin takes a new chance: the goblin's move (PHB p.83, DMG p.295)", "R10", "DR7", "PHB p.83")
                .MaxRounds(3)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Ui)
                .Tweak("hero", c => { Sturdy(c); Skill(c, "Spot", 30); })
                .StartCondition("hero", CombatConditionType.Deafened, 10)
                .Npc("goblin", "goblin_warrior", 15, 10, Control.Scripted)
                .Tweak("goblin", Invisible)
                .Initiative("hero", "goblin")
                .Force(20, 15, null, -1)
                .Turn("goblin", 1, Step.Pass())
                .Turn("hero", 2, Notes("known", ctx => NoteKnown(ctx, "r2", "hero", "goblin")))
                .Turn("goblin", 2, Step.Move(15, 11))
                .Turn("hero", 3, Notes("known", ctx => NoteKnown(ctx, "r3", "hero", "goblin")))
                .Expect("No roll while the goblin holds still", Expect.All(Rolls(NoticeRules.SpotDiceContext, 1, 0), Rolls(NoticeRules.SpotDiceContext, 2, 0), Fact("r2", "nothing")))
                .Expect("One roll after its move, which finds it", Expect.All(Rolls(NoticeRules.SpotDiceContext, 3, 1), Fact("r3", "square"), LogCount("spots something unseen at \\(15, 11\\)", 1)))
                .Expect("The deaf hero listens for nothing", Rolls(NoticeRules.ListenDiceContext, 3, 0))
                .Build();
        }

        /// <summary>The same with a fog cloud over the goblin, and one more goblin that the fog alone hides.</summary>
        private static ScenarioDef NoSpotIntoFog()
        {
            return WithReserve(Unseen("rules/fs-no-spot-into-fog", "No Spot check finds an invisible goblin in a fog cloud, nor one that only the fog hides (DMG p.295, PHB p.232)", "DR7", "PHB p.232"))
                .MaxRounds(2)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Ui)
                .Tweak("hero", c => { Sturdy(c); Skill(c, "Spot", 30); })
                .StartCondition("hero", CombatConditionType.Deafened, 10)
                .Npc("goblin", "goblin_warrior", 15, 10, Control.Scripted)
                .Tweak("goblin", Invisible)
                .Npc("other", "goblin_warrior", 15, 13, Control.Scripted)
                .Tweak("other", Sturdy)
                .Initiative("reserve", "goblin", "other", "hero")
                .Force(20, 15, null, -1)
                .Turn("reserve", 1, Lays("fog over them", ctx =>
                    ctx.Gm.CreateFogCloudArea(At(15, 12), 10, 5, ctx.Get("reserve"), Block(13, 17, 8, 15))))
                .Turn("goblin", 1, Step.Move(15, 11))
                .Turn("other", 1, Step.Move(15, 14))
                .Turn("hero", 1, Notes("known", ctx => { NoteKnown(ctx, "goblin", "hero", "goblin"); NoteKnown(ctx, "other", "hero", "other"); }))
                .Expect("Nothing is rolled", Expect.All(Rolls(NoticeRules.SpotDiceContext, 1, 0), LogCount("spots something", 0)))
                .Expect("The one was never seen, of the other the old square is remembered", Expect.All(Fact("goblin", "nothing"), Fact("other", "remembered")))
                .Build();
        }

        /// <summary>
        /// A Ui fighter with poor ears beside a goblin that it sees on the ground; the goblin vanishes and climbs 5 ft. in its own
        /// square. The fighter's blow goes to the ground there and finds nobody, both dice rolled (batch 17 step 8).
        /// </summary>
        private static ScenarioDef UnseenFlierClimbsAway()
        {
            return Unseen("rules/fs-unseen-flier-climbs-away", "A flier that climbs unseen in its own column is not where the fighter strikes (DMG p.295)", "DR8", "CMB-430", "PHB p.152")
                .MaxRounds(2)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Ui)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Sturdy(c); Skill(c, "Listen", -40); Skill(c, "Spot", -40); })
                .Npc("flier", "goblin_warrior", 11, 10, Control.Scripted)
                .Tweak("flier", c => { Sturdy(c); c.Stats.FlySpeedFeet = 60; c.Stats.FlyManeuverability = FlyManeuverability.Perfect; })
                .Initiative("hero", "flier")
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("flier", 1, Notes("vanishes", ctx =>
                {
                    CharacterController f = ctx.Get("flier");
                    SightRecorder.BeforeHiding(f);
                    AddSpell(f, SpellNames.INVISIBILITY);
                    f.ApplyInvisibilityEffect(10, f, isMoving: false);
                }), Step.Fly(11, 10, 5))
                .Turn("hero", 2, Notes("known", ctx =>
                {
                    NoteKnown(ctx, "known", "hero", "flier");
                    Note(ctx, "height", ctx.Get("flier").ElevationFeet);
                    Note(ctx, "right", LastKnownPositionTracker.Ensure(ctx.Get("hero")).StandsWhereBelieved(ctx.Get("flier")));
                }), Step.Attack("flier"))
                .Expect("The hero remembers the square and does not know of the climb", Expect.All(Fact("height", 5), Fact("known", "remembered"), Fact("right", false)))
                .Expect("Its blow is rolled at the ground there and finds nobody", AtSquare("hero", 2, "11, 10", empty: true, hit: false))
                .Build();
        }

        /// <summary>
        /// An invisible goblin walks beside a deaf fighter that saw it elsewhere, and strikes it: its invisibility ends with the
        /// attack and the fighter sees it. Then fog falls over both; the fighter still knows the square, and strikes there.
        /// </summary>
        private static ScenarioDef AttackRevealsSquare()
        {
            return WithReserve(Unseen("rules/fs-attack-reveals-square", "A goblin whose attack ends its invisibility is remembered where it stood when fog falls (DMG p.295, PHB p.245)", "DR8", "PHB p.245"))
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Ui)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Sturdy(c); })
                .StartCondition("hero", CombatConditionType.Deafened, 10)
                .Npc("goblin", "goblin_warrior", 14, 10, Control.Scripted)
                .Tweak("goblin", Sturdy)
                .Initiative("goblin", "reserve", "hero")
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("goblin", 1, Notes("vanishes", ctx =>
                {
                    CharacterController g = ctx.Get("goblin");
                    SightRecorder.BeforeHiding(g);
                    AddSpell(g, SpellNames.INVISIBILITY);
                    g.ApplyInvisibilityEffect(10, g, isMoving: false);
                }), Step.Move(11, 10), Notes("before", ctx => Note(ctx, "before", LastKnownPositionTracker.Ensure(ctx.Get("hero")).StandsWhereBelieved(ctx.Get("goblin")))),
                    Step.Attack("hero"), Notes("after", ctx => { NoteView(ctx, "view", "hero", "goblin"); Note(ctx, "after", LastKnownPositionTracker.Ensure(ctx.Get("hero")).StandsWhereBelieved(ctx.Get("goblin"))); }))
                .Turn("reserve", 1, Lays("fog over them", ctx =>
                    ctx.Gm.CreateFogCloudArea(At(11, 11), 10, 5, ctx.Get("reserve"), Block(8, 14, 7, 14))))
                .Turn("hero", 1, Notes("in the fog", ctx => { NoteKnown(ctx, "fog", "hero", "goblin"); Note(ctx, "right", LastKnownPositionTracker.Ensure(ctx.Get("hero")).StandsWhereBelieved(ctx.Get("goblin"))); }), Step.Attack("goblin"))
                .Expect("Before the blow the hero believes the goblin in the old square; the attack shows it", Expect.All(Fact("before", false), Fact("after", true), Fact("view", "seen 0/0")))
                .Expect("In the fog it remembers that square", Expect.All(Fact("fog", "remembered"), Fact("right", true)))
                .Expect("Its blow is rolled there", v =>
                {
                    TraceEvent a = v.Attacks("hero", "goblin", false, 1).FirstOrDefault();
                    return a != null && a.Int("die") == 18 ? ExpectResult.Pass("rolled", a.Seq) : ExpectResult.Fail(a == null ? "no attack" : "die " + a.Int("die"));
                })
                .Build();
        }

        /// <summary>
        /// A deaf and blinded fighter that nobody has shown anything: a cleric's Death Touch tells it the cleric's square, and a
        /// rat swarm that ends its move over it the swarm's.
        /// </summary>
        private static ScenarioDef DeathTouchTells()
        {
            return Unseen("rules/fs-death-touch-tells", "A death touch and a swarm tell a blinded victim the attacker's square (DMG p.295; PHB p.186, MM p.316)", "R12", "PHB p.186", "MM p.316")
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Scripted)
                .Tweak("hero", Sturdy)
                .StartCondition("hero", CombatConditionType.Deafened, 10)
                .StartCondition("hero", CombatConditionType.Blinded, 10)
                .Npc("cleric", "human_cleric", 11, 10, Control.Scripted)
                .Tweak("cleric", c => { Sturdy(c); c.Stats.ChosenDomains = new List<string> { "Death", "Evil" }; })
                .Npc("swarm", "rat_swarm", 6, 10, Control.Ai)
                .Tweak("swarm", Sturdy)
                .Initiative("cleric", "swarm", "hero")
                .Force(20, 18, null, -1)
                .Turn("cleric", 1, Notes("touch", ctx =>
                {
                    NoteKnown(ctx, "before", "hero", "cleric");
                    Note(ctx, "used", ctx.Gm.ActivateDeathTouch(ctx.Get("cleric"), ctx.Get("hero")));
                    NoteKnown(ctx, "touched", "hero", "cleric");
                    NoteKnown(ctx, "swarm-before", "hero", "swarm");
                }), Step.Pass())
                .Turn("hero", 1, Notes("swarm", ctx =>
                {
                    Note(ctx, "swarm-right", LastKnownPositionTracker.Ensure(ctx.Get("hero")).StandsWhereBelieved(ctx.Get("swarm")));
                }), Step.Pass())
                .Expect("Before the touch the hero knows nothing; the touch tells the square", Expect.All(Fact("before", "nothing"), Fact("used", true), Fact("touched", "square"),
                    LogCount("is struck by something unseen at \\(11, 10\\)", 1)))
                .Expect("The swarm is not known until it bites", Expect.All(Fact("swarm-before", "nothing"), Fact("swarm-right", true), LogCount("is struck by something unseen", 2)))
                .Build();
        }

        /// <summary>A Spring Attack of 15 ft. and 15 ft. at a speed of 30 is a full move; one of 5 and 10 is not.</summary>
        private static ScenarioDef SpringAttackPace()
        {
            void Pace(ScenarioContext ctx, string key) => Note(ctx, key, LastKnownPositionTracker.Ensure(ctx.Get("hero")).Activity.Pace);
            return Unseen("rules/fs-spring-attack-pace", "The two legs of a Spring Attack are one move, as loud as both together (PHB p.79, p.100; DMG p.295)", "R9", "PHB p.79", "PHB p.100")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => CombatBasicsScenarios.SpringFighter("Skirmisher")), 4, 10, Control.Scripted)
                .Tweak("hero", c => { Sturdy(c); RulesScenarios.StripArmor(c); })
                .Npc("orc", "orc_warrior", 8, 10, Control.Idle)
                .Tweak("orc", Sturdy)
                .Initiative("orc", "hero")
                .Turn("hero", 1, Step.SpringAttack("orc", 7, 10, 7, 13), Notes("pace", ctx => Pace(ctx, "long")))
                .Turn("hero", 2, Step.SpringAttack("orc", 7, 11, 7, 12), Notes("pace", ctx => Pace(ctx, "short")))
                .Expect("15 ft. and 15 ft.: a full move", Expect.All(Expect.StepStatus("hero", 1, "SpringAttack(orc,7,10->7,13)", 0, "done"), Fact("long", MovePace.Full)))
                .Expect("10 ft. and 5 ft.: half its speed", Expect.All(Expect.StepStatus("hero", 2, "SpringAttack(orc,7,11->7,12)", 0, "done"), Fact("short", MovePace.Half)))
                .Build();
        }

        // ── Step 6b: the hidden monsters, and who may be attacked ───────

        private static ScenarioBuilder Hidden(string id, string title, params string[] covers)
            => Rules(id, title, covers).Covers("batch 17 step 6b");

        private static readonly Func<TraceView, ExpectResult> Struck60 = v =>
        {
            TraceEvent a = v.Attacks("hero", "fungus", false, 1).FirstOrDefault();
            return a != null && a.Bool("hit") ? ExpectResult.Pass("hit", a.Seq) : ExpectResult.Fail(a == null ? "no attack" : "missed");
        };

        /// <summary>
        /// A lit room, a deaf AI fighter with a bow that finds no target, a cleric's Invisibility Purge that shows nothing, and the
        /// fungus's bite, which tells the Ui fighter beside it the square and nothing more: his blow goes there at 50%.
        /// </summary>
        private static ScenarioDef PhantomFungus()
        {
            return Hidden("rules/fs-phantom-fungus", "A phantom fungus stays invisible when it attacks and in an Invisibility Purge (MM p.207)", "CRE-397", "MM p.207", "PHB p.245")
                .MaxRounds(1)
                .Pc("archer", Fighter("Archer"), 4, 10, Control.Ai)
                .Tweak("archer", Longbow)
                .StartCondition("archer", CombatConditionType.Deafened, 10)
                .Pc("cleric", ActorSource.Stats(() => CastPipelineScenarios.Cleric("Purging Cleric", 5)), 8, 10, Control.Ui)
                .Tweak("cleric", c => { Only(c, 3, SpellNames.INVISIBILITY_PURGE); Sturdy(c); })
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Ui)
                .Tweak("hero", c => { Sturdy(c); RulesScenarios.StripOffHand(c); })
                .Npc("fungus", "phantom_fungus", 11, 10, Control.Scripted)
                .Tweak("fungus", Sturdy)
                .Initiative("archer", "cleric", "fungus", "hero")
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("cleric", 1, Notes("before", ctx => { NoteView(ctx, "start", "hero", "fungus"); NoteKnown(ctx, "known", "hero", "fungus"); }),
                    Step.Cast(SpellNames.INVISIBILITY_PURGE, "cleric"), Notes("purge", ctx => NoteView(ctx, "purge", "hero", "fungus")))
                .Turn("fungus", 1, Notes("bonus", ctx => Note(ctx, "bonus", ctx.Get("fungus").GetInvisibleAttackerBonus(ctx.Get("hero")))), Step.Attack("hero"),
                    Notes("after", ctx => { NoteView(ctx, "attacked", "hero", "fungus"); NoteKnown(ctx, "struck", "hero", "fungus"); }))
                .Turn("hero", 1, Step.Attack("fungus"))
                .Expect("It is unseen and unnoticed at the start", Expect.All(Fact("start", "unseen 50/50"), Fact("known", "nothing")))
                .Expect("The archer has nobody to shoot at", NoAttack("archer", "fungus", 1))
                .Expect("An Invisibility Purge does not show it", Fact("purge", "unseen 50/50"))
                .Expect("It attacks with +2 and is unseen still; the bite tells its square", Expect.All(Fact("bonus", 2), Fact("attacked", "unseen 50/50"), Fact("struck", "square")))
                .Expect("The hero strikes at the square, with one miss chance rolled", Expect.All(Struck60, Rolls("Concealment miss chance", 1, 1)))
                .Build();
        }

        /// <summary>
        /// A dark room with a torch in its corner. The hellcat in the torchlight is invisible; the other, in the dark 15 ft. from a
        /// human archer without any light, is an outline that she shoots with no miss chance.
        /// </summary>
        private static ScenarioDef HellcatInLight()
        {
            return Lit(LightLevel.Dark, "rules/fs-hellcat-in-light", "A hellcat is invisible in the light and an outline in the dark (MM p.55)", "CRE-390", "DR27", "MM p.55")
                .Covers("batch 17 step 6b")
                .MaxRounds(1)
                .Pc("archer", Fighter("Archer"), 12, 12, Control.Ui)
                .Tweak("archer", Longbow)
                .StartCondition("archer", CombatConditionType.Deafened, 10)
                .Npc("lit", "hellcat", 5, 3, Control.Idle)
                .Tweak("lit", Sturdy)
                .Npc("dark", "hellcat", 15, 12, Control.Idle)
                .Tweak("dark", Sturdy)
                .OnSetup(ctx => LightField.Add(new LightSource("Torch", 20, 40).LyingAt(new Vector2Int(2, 2))))
                .Initiative("archer", "lit", "dark")
                .Force(20, 19, null, -1)
                .Turn("archer", 1, Notes("sight", ctx =>
                {
                    NoteView(ctx, "lit", "archer", "lit");
                    NoteView(ctx, "dark", "archer", "dark");
                }), Step.Attack("dark"))
                .Expect("The one by the torch is unseen", Fact("lit", "unseen 50/50"))
                .Expect("The one in the dark is plain to see", Fact("dark", "seen 0/0"))
                .Expect("The arrow is rolled with no miss chance", Expect.All(Rolls("Concealment miss chance", 1, 0),
                    v => v.Attacks("archer", "dark", false, 1).Count == 1 ? ExpectResult.Pass("one attack") : ExpectResult.Fail("no attack")))
                .Build();
        }

        /// <summary>
        /// A mastiff in a lit room: a deaf AI fighter finds nobody. Then a Daylight falls on it: the Ui fighter strikes it plainly,
        /// and in round 2 the AI one goes for it.
        /// </summary>
        private static ScenarioDef ShadowMastiffDaylight()
        {
            return WithReserve(Hidden("rules/fs-shadow-mastiff-daylight", "A shadow mastiff has total concealment outside a Daylight spell, and none in it (MM p.222)", "CRE-212", "DR14", "R18", "MM p.222"))
                .MaxRounds(2)
                .Pc("guard", Fighter("Guard", 5), 10, 6, Control.Ai)
                .Tweak("guard", c => { Sturdy(c); RulesScenarios.StripOffHand(c); })
                .StartCondition("guard", CombatConditionType.Deafened, 10)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Ui)
                .Tweak("hero", c => { Sturdy(c); RulesScenarios.StripOffHand(c); })
                .Npc("mastiff", "shadow_mastiff", 11, 10, Control.Idle)
                .Tweak("mastiff", Sturdy)
                .Initiative("guard", "reserve", "hero", "mastiff")
                .Force(20, 18, null, -1)
                .Turn("reserve", 1, new[] { Notes("before", ctx => NoteView(ctx, "lit room", "hero", "mastiff")) }.Concat(Lays("a Daylight over the mastiff", ctx =>
                    ctx.Gm.CreateDaylightArea(At(12, 10), 10, 5, ctx.Get("reserve"), Block(8, 15, 7, 13)))).ToArray())
                .Turn("hero", 1, Notes("daylight", ctx => NoteView(ctx, "daylight", "hero", "mastiff")), Step.Attack("mastiff"))
                .Expect("In the lit room it is unseen, and the guard attacks nobody", Expect.All(Fact("lit room", "unseen 50/50"), NoAttack("guard", "mastiff", 1)))
                .Expect("In the Daylight it is in plain view and struck plainly", Expect.All(Fact("daylight", "seen 0/0"), HitsPlainly("hero", "mastiff")))
                .Expect("and the guard's AI turn goes for it", Expect.All(Expect.Controller("guard", "ai"),
                    v => v.Attacks("guard", "mastiff", false, 2).Count > 0 ? ExpectResult.Pass("attacks") : ExpectResult.Fail("no attack")))
                .Build();
        }

        /// <summary>
        /// A deaf rat swarm, an invisible fighter 35 ft. to the east that it cannot smell from there, and another in plain view 45 ft.
        /// to the north. It goes north. There the second one vanishes and walks off east; in round 2 the swarm goes on to where it
        /// saw it last.
        /// </summary>
        private static ScenarioDef SwarmHuntsBySenses()
        {
            return Hidden("rules/fs-swarm-hunts-by-senses", "A swarm goes for prey it has noticed, and for the square where it noticed it last (MM p.316)", "AI-050", "DR28", "MM p.316")
                .MaxRounds(2)
                .Pc("hidden", Fighter("Hidden"), 11, 8, Control.Idle)
                .Tweak("hidden", Invisible)
                .Pc("seen", Fighter("Seen"), 4, 17, Control.Scripted)
                .Tweak("seen", c => { Sturdy(c); RulesScenarios.StripArmor(c); })
                .Npc("swarm", "rat_swarm", 4, 8, Control.Ai)
                .Tweak("swarm", c => { Sturdy(c); Skill(c, "Spot", -40); })
                .StartCondition("swarm", CombatConditionType.Deafened, 10)
                .Initiative("swarm", "seen", "hidden")
                .Turn("seen", 1, Notes("r1", ctx =>
                {
                    CharacterController s = ctx.Get("swarm");
                    Note(ctx, "north", s.GridPosition.y >= 11 && s.GridPosition.x <= 6);
                    Invisible(ctx.Get("seen"));
                }), Step.Move(10, 17))
                .Turn("seen", 2, Notes("r2", ctx => Note(ctx, "last square", ctx.Get("swarm").GetOccupiedSquares().Contains(new Vector2Int(4, 17)))), Step.Pass())
                .Expect("The swarm's turn is an AI turn", Expect.Controller("swarm", "ai"))
                .Expect("It goes for the one it sees, past the nearer one it has not noticed", Fact("north", true))
                .Expect("then over the square where it saw it last", Fact("last square", true))
                .Expect("and harms nobody there", v => v.Log("Hidden takes|Seen takes").Count == 0 ? ExpectResult.Pass("no damage") : ExpectResult.Fail("damage"))
                .Build();
        }

        /// <summary>
        /// A confused creature that must attack the nearest creature (d% 90, forced), a deaf one. An invisible foe stands 10 ft. to
        /// the east and it has not noticed it; it goes for the one in plain view 15 ft. to the west.
        /// </summary>
        private static ScenarioDef ConfusedNearestNoticed(bool ui)
        {
            ScenarioBuilder b = Hidden(ui ? "rules/fs-confused-nearest-noticed-ui" : "rules/fs-confused-nearest-noticed-ai",
                    "A confused " + (ui ? "PC" : "NPC") + " attacks the nearest creature it has noticed (PHB p.212)", "AI-050", "DR37", "PHB p.212")
                .MaxRounds(1);
            if (ui)
                b.Pc("mad", Fighter("Mad"), 10, 10, Control.Ui).Tweak("mad", c => { Sturdy(c); RulesScenarios.StripOffHand(c); })
                    .Npc("near", "orc_warrior", 12, 10, Control.Idle).Npc("far", "orc_warrior", 7, 10, Control.Idle);
            else
                b.Npc("mad", "orc_warrior", 10, 10, Control.Ai).Tweak("mad", Sturdy)
                    .Pc("near", Fighter("Near"), 12, 10, Control.Idle).Pc("far", Fighter("Far"), 7, 10, Control.Idle);
            return b.Tweak("near", Invisible).Tweak("far", Sturdy)
                .StartCondition("mad", CombatConditionType.Deafened, 10)
                .StartCondition("mad", CombatConditionType.Confused, 3)
                .Initiative("mad", "near", "far")
                .Force(100, 90, null, 1)
                .Force(20, 15, null, -1)
                .Expect("It must attack the nearest creature", LogCount("d% 90", 1))
                .Expect("It attacks the one it sees", v => v.Attacks("mad", "far", false, 1).Count == 1 ? ExpectResult.Pass("far") : ExpectResult.Fail(v.Attacks("mad", "far", false, 1).Count + " attack(s) at far"))
                .Expect("and not the nearer one", NoAttack("mad", "near", 1))
                .Build();
        }

        /// <summary>
        /// A confused AI orc beside a priest under Sanctuary, and a fighter 10 ft. off. Round 1: its save against the ward fails (a
        /// 2) and the attack is lost. Round 2: the priest is still the nearest, so it babbles, and the fighter is not attacked. A
        /// prone one stays down: standing up would not lift the ward.
        /// </summary>
        private static ScenarioDef ConfusedWardedBabbles(bool prone)
        {
            ScenarioBuilder b = Hidden(prone ? "rules/fs-confused-warded-prone-babbles" : "rules/fs-confused-warded-babbles",
                "A confused " + (prone ? "prone " : "") + "orc whose nearest creature is warded only babbles" + (prone ? " and does not stand up" : "; it does not take the next one") + " (PHB p.212)", "AI-050", "DR37", "PHB p.212", "PHB p.274");
            b.Npc("mad", "orc_warrior", 10, 10, Control.Ai);
            if (prone)
                b.StartCondition("mad", CombatConditionType.Prone, -1);
            return b
                .MaxRounds(2)
                .Tweak("mad", Sturdy)
                .StartCondition("mad", CombatConditionType.Confused, 5)
                .Pc("priest", Fighter("Priest"), 11, 10, Control.Idle)
                .Tweak("priest", c => { Sturdy(c); AttackLegalityScenarios.Ward(c, SpellNames.SANCTUARY, 40); })
                .Pc("other", Fighter("Other"), 8, 10, Control.Idle)
                .Tweak("other", Sturdy)
                .Initiative("mad", "priest", "other")
                .Force(100, 90, null, -1)
                .Force(20, 2, null, -1)
                .Expect("The orc's turns are AI turns", Expect.Controller("mad", "ai"))
                .Expect("Round 2: it babbles", LogCount("cannot attack the nearest creature \\(Priest\\) and babbles", 1))
                .Expect("Nobody else is attacked", Expect.All(NoAttack("mad", "other", 1), NoAttack("mad", "other", 2)))
                .Expect("It does not stand up, and provokes nobody", Expect.All(LogCount("stands up", 0), v => v.Of("attack").Any(e => e.Bool("aoo"))
                    ? ExpectResult.Fail("an attack of opportunity") : ExpectResult.Pass("none")))
                .Build();
        }

        /// <summary>
        /// A deaf rat swarm lies on an invisible, idle fighter it has never noticed, with another fighter in plain view: it stays and
        /// damages the one under it in both rounds (MM p.316).
        /// </summary>
        private static ScenarioDef SwarmKeepsCoveredPrey()
        {
            return WithReserve(Hidden("rules/fs-swarm-keeps-covered-prey", "A swarm stays on a creature it lies on, though it has not noticed it (MM p.316)", "AI-050", "MM p.316"))
                .MaxRounds(2)
                .Pc("hidden", Fighter("Hidden"), 16, 16, Control.Idle)
                .Tweak("hidden", Invisible)
                .Npc("swarm", "rat_swarm", 8, 8, Control.Ai)
                .Tweak("swarm", c => { Sturdy(c); Skill(c, "Spot", -40); })
                .StartCondition("swarm", CombatConditionType.Deafened, 10)
                .Initiative("reserve", "swarm", "hidden")
                .Turn("reserve", 1, Step.Assert("the swarm lies on the hidden fighter", ctx =>
                {
                    SwarmScenarios.Put(ctx, "hidden", 8, 8);
                    SwarmScenarios.Put(ctx, "swarm", 8, 8);
                    NoteKnown(ctx, "known", "swarm", "hidden");
                    return SwarmRules.Covers(ctx.Get("swarm"), ctx.Get("hidden"));
                }), Step.Pass())
                .Turn("reserve", 2, Notes("after", ctx => Note(ctx, "at", ctx.Get("swarm").GridPosition)), Step.Pass())
                .Expect("The fixture holds, and the swarm's turn is an AI turn", Expect.All(Expect.AssertsPass(), Expect.Controller("swarm", "ai"), Fact("known", "nothing")))
                .Expect("It stays where it is", Fact("at", new Vector2Int(8, 8)))
                .Expect("and damages the fighter under it twice", LogCount("swarm damage: .* to Hidden", 2))
                .Build();
        }

        /// <summary>A rat swarm, a fighter 15 ft. off in a Resilient Sphere, and another 25 ft. off the other way: it goes for the second.</summary>
        private static ScenarioDef SwarmPassesSphere()
        {
            return WithReserve(Hidden("rules/fs-swarm-passes-sphere", "A swarm goes for prey it can get at, past a nearer foe in a Resilient Sphere (PHB p.258)", "PHB p.258", "MM p.316"))
                .MaxRounds(1)
                .Pc("enclosed", Fighter("Enclosed"), 11, 10, Control.Idle)
                .Tweak("enclosed", Sturdy)
                .Pc("open", Fighter("Open"), 3, 10, Control.Idle)
                .Tweak("open", Sturdy)
                .Npc("swarm", "rat_swarm", 8, 10, Control.Ai)
                .Tweak("swarm", Sturdy)
                .Initiative("reserve", "swarm", "enclosed", "open")
                .Turn("reserve", 1, Step.Assert("a sphere on the nearer fighter", ctx => AttackLegalityScenarios.PlaceSphere(new Vector2Int(11, 10))), Step.Pass())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("It swarms over the one outside the sphere", Expect.All(LogCount("swarm damage: .* to Open", 1), LogCount("swarm damage: .* to Enclosed", 0)))
                .Build();
        }

        /// <summary>
        /// A deaf confused orc between two fighters 10 ft. off. The first one vanishes and stays where it was, so it is remembered as
        /// near as the one in plain view: the orc takes the one it sees.
        /// </summary>
        private static ScenarioDef ConfusedTiePrefersSeen()
        {
            return WithReserve(Hidden("rules/fs-confused-tie-prefers-seen", "Of two creatures as near, a confused orc attacks the one it sees, not the one it remembers", "AI-050", "DR37", "GRID-030"))
                .MaxRounds(1)
                .Npc("mad", "orc_warrior", 10, 10, Control.Ai)
                .Tweak("mad", c => { Sturdy(c); Skill(c, "Spot", -40); })
                .StartCondition("mad", CombatConditionType.Deafened, 10)
                .StartCondition("mad", CombatConditionType.Confused, 3)
                .Pc("gone", Fighter("Gone"), 12, 10, Control.Idle)
                .Pc("seen", Fighter("Seen"), 8, 10, Control.Idle)
                .Tweak("seen", Sturdy)
                .Initiative("reserve", "mad", "gone", "seen")
                .Force(100, 90, null, 1)
                .Force(20, 15, null, -1)
                .Turn("reserve", 1, Notes("vanishes", ctx => { Invisible(ctx.Get("gone")); NoteKnown(ctx, "known", "mad", "gone"); }), Step.Pass())
                .Expect("The orc remembers the vanished one", Fact("known", "remembered"))
                .Expect("It attacks the one it sees", v => v.Attacks("mad", "seen", false, 1).Count == 1 ? ExpectResult.Pass("seen") : ExpectResult.Fail("no attack on the one in plain view"))
                .Expect("and not the other", NoAttack("mad", "gone", 1))
                .Build();
        }

        /// <summary>
        /// A deaf hobgoblin sergeant (DefensiveMelee: it goes for the foe with the fewest hit points). The weakest foe, invisible and
        /// not noticed, stands beside it, and a sturdy one in plain view on the other side: it attacks the one it sees.
        /// </summary>
        private static ScenarioDef DefensiveWeakestNoticed()
        {
            return Hidden("rules/fs-defensive-weakest-noticed", "The defensive routine goes for the weakest foe it has noticed", "AI-049")
                .MaxRounds(1)
                .Npc("hob", "hobgoblin_sergeant", 10, 10, Control.Ai)
                .Tweak("hob", Sturdy)
                .StartCondition("hob", CombatConditionType.Deafened, 10)
                .Pc("weak", Fighter("Weak"), 11, 10, Control.Idle)
                .Tweak("weak", Invisible)
                .Pc("seen", Fighter("Seen"), 9, 10, Control.Idle)
                .Tweak("seen", Sturdy)
                .Initiative("hob", "weak", "seen")
                .Expect("The hobgoblin's turn is an AI turn", Expect.Controller("hob", "ai"))
                .Expect("It attacks the one it sees", v => v.Of("attack").Any(e => e.Str("attacker") == "hob" && e.Str("target") == "seen")
                    ? ExpectResult.Pass("attacked") : ExpectResult.Fail("no attack on the foe in plain view"))
                .Expect("and not the weaker one it has not noticed", NoAttack("hob", "weak", 1))
                .Build();
        }

        /// <summary>
        /// A deaf orc charmed by the hero (the game has it fight for its charmer, AI-042). An invisible goblin it has not noticed
        /// stands beside it, another in plain view on the other side: it attacks the second.
        /// </summary>
        private static ScenarioDef CharmedNearestNoticed()
        {
            return Hidden("rules/fs-charmed-nearest-noticed", "A charmed creature that fights for its charmer goes for the nearest foe it has noticed", "AI-050")
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero"), 3, 3, Control.Scripted)
                .Tweak("hero", Sturdy)
                .Npc("orc", "orc_warrior", 10, 10, Control.Ai)
                .Tweak("orc", Sturdy)
                .StartCondition("orc", CombatConditionType.Deafened, 10)
                .Npc("near", "goblin_warrior", 10, 11, Control.Idle)
                .Tweak("near", c => { Sturdy(c); Invisible(c); })
                .Npc("far", "goblin_warrior", 10, 7, Control.Idle)
                .Tweak("far", Sturdy)
                .Initiative("hero", "orc", "near", "far")
                .Turn("hero", 1, Step.Assert("the hero charms the orc (fixture)", ctx => RestrictedMenuScenarios.Charm(ctx, "orc", "hero")), Step.Pass())
                .Expect("The fixture charms the orc", Expect.AssertsPass())
                .Expect("It goes for the goblin it sees", v => v.Of("attack").Any(e => e.Str("attacker") == "orc" && e.Str("target") == "far")
                    ? ExpectResult.Pass("attacked") : ExpectResult.Fail("no attack on the goblin in plain view"))
                .Expect("and not for the nearer one it has not noticed", NoAttack("orc", "near", 1))
                .Build();
        }

        /// <summary>Frightens <paramref name="who"/> of <paramref name="source"/> for 5 rounds, by a reserve that acts first.</summary>
        private static Step[] Frightens(string who, string source) => new[]
        {
            Step.Assert("frightened", ctx =>
            {
                ctx.Gm.ApplyCondition(ctx.Get(who), CombatConditionType.Frightened, 5, ctx.Get(source), sourceCategory: "Harness");
                return ctx.Get(who).HasCondition(CombatConditionType.Frightened);
            }),
            Step.Pass()
        };

        private static void NoteFear(ScenarioContext ctx, string key, string who)
            => Note(ctx, key, (ctx.Get(who).CurrentTurnStart.Compulsion?.CompelsFlight ?? false) + " " + ctx.Get(who).HasCondition(CombatConditionType.Frightened));

        private static void Appear(CharacterController c) => c.ForceEndInvisibility("fixture");

        /// <summary>
        /// A deaf Ui fighter frightened by an orc. Round 1: it must flee. The orc vanishes; round 2: it neither sees nor hears it, is
        /// frightened still, and attacks a goblin. The orc appears; round 3: it must flee again.
        /// </summary>
        private static ScenarioDef FearPausesUi()
        {
            return WithReserve(Hidden("rules/fs-fear-pauses-out-of-sight-ui", "A frightened PC acts as it wants while it neither sees nor hears the source, and flees again when it does (DMG p.294)", "CRE-297", "DMG p.294"))
                .MaxRounds(3)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Ui)
                .Tweak("hero", c => { Sturdy(c); RulesScenarios.StripOffHand(c); RulesScenarios.StripArmor(c); })
                .StartCondition("hero", CombatConditionType.Deafened, 10)
                .Npc("source", "orc_warrior", 13, 10, Control.Scripted)
                .Tweak("source", Sturdy)
                .Npc("goblin", "goblin_warrior", 3, 12, Control.Idle)
                .Tweak("goblin", Sturdy)
                .Initiative("reserve", "hero", "source", "goblin")
                .Force(20, 12, null, -1)
                .Turn("reserve", 1, Frightens("hero", "source"))
                .Turn("hero", 1, Notes("r1", ctx => NoteFear(ctx, "r1", "hero")), Step.Move(6, 10), Step.Move(3, 11))
                .Turn("source", 1, Notes("vanishes", ctx => Invisible(ctx.Get("source"))), Step.Pass())
                .Turn("hero", 2, Notes("r2", ctx => NoteFear(ctx, "r2", "hero")), Step.Attack("goblin"), Step.EndTurn())
                .Turn("source", 2, Notes("appears", ctx => Appear(ctx.Get("source"))), Step.Pass())
                .Turn("hero", 3, Notes("r3", ctx => NoteFear(ctx, "r3", "hero")), Step.Move(2, 14), Step.Move(1, 17))
                .Expect("Round 1: it must flee", Fact("r1", "True True"))
                .Expect("Round 2: frightened, it need not", Expect.All(Fact("r2", "False True"), LogCount("neither sees nor hears .* any more", 1)))
                .Expect("and attacks the goblin", v => v.Attacks("hero", "goblin", false, 2).Count > 0 ? ExpectResult.Pass("attacks") : ExpectResult.Fail("no attack"))
                .Expect("Round 3: it must flee again", Fact("r3", "True True"))
                .Build();
        }

        /// <summary>The same for an AI goblin on the NPC turn path: it attacks a fighter in round 2 only.</summary>
        private static ScenarioDef FearPausesAi()
        {
            return WithReserve(Hidden("rules/fs-fear-pauses-out-of-sight-ai", "A frightened goblin fights others while it neither sees nor hears the source, and flees again when it does (DMG p.294)", "CRE-297", "DMG p.294"))
                .MaxRounds(3)
                .Npc("scared", "goblin_warrior", 10, 10, Control.Ai)
                .Tweak("scared", Sturdy)
                .StartCondition("scared", CombatConditionType.Deafened, 10)
                .Pc("source", Fighter("Source"), 13, 10, Control.Scripted)
                .Tweak("source", Sturdy)
                .Pc("other", Fighter("Other"), 3, 10, Control.Idle)
                .Tweak("other", Sturdy)
                .Initiative("reserve", "scared", "source", "other")
                .Force(20, 12, null, -1)
                .Turn("reserve", 1, Frightens("scared", "source"))
                .Turn("source", 1, Notes("r1", ctx => { NoteFear(ctx, "r1", "scared"); Invisible(ctx.Get("source")); }), Step.Pass())
                .Turn("source", 2, Notes("r2", ctx => { NoteFear(ctx, "r2", "scared"); Appear(ctx.Get("source")); }), Step.Pass())
                .Turn("source", 3, Notes("r3", ctx => NoteFear(ctx, "r3", "scared")), Step.Pass())
                .Expect("The goblin's turns are AI turns", Expect.Controller("scared", "ai"))
                .Expect("Rounds 1 and 3: it flees and attacks nobody", Expect.All(Fact("r1", "True True"), Fact("r3", "True True"), NoAttack("scared", null, 1), NoAttack("scared", null, 3)))
                .Expect("Round 2: frightened, it need not flee", Expect.All(Fact("r2", "False True"), LogCount("neither sees nor hears Source any more", 1)))
                .Expect("and attacks a fighter it has reached", v => v.Attacks("scared", null, false, 2).Count > 0 ? ExpectResult.Pass("attacks") : ExpectResult.Fail("no attack"))
                .Build();
        }

        /// <summary>
        /// A goblin that hears. Round 1: its source, an invisible wizard it never saw, creeps 10 ft., and it flees from the sound.
        /// Round 2: the wizard is still and silent, and it need not flee; what it heard a turn ago does not bind it.
        /// </summary>
        private static ScenarioDef FearHeardThenLost()
        {
            return Hidden("rules/fs-fear-heard-then-lost-ai", "A frightened goblin flees from a source it hears, and no longer once the source is silent (DMG p.294)", "CRE-297", "DMG p.294")
                .MaxRounds(3)
                .Npc("scared", "goblin_warrior", 10, 10, Control.Ai)
                .Tweak("scared", Sturdy)
                .Pc("source", ActorSource.Stats(() => CastPipelineScenarios.Wizard("Source", 5)), 14, 10, Control.Scripted)
                .Tweak("source", Invisible)
                .Initiative("source", "scared")
                .Force(20, 10, NoticeRules.MoveSilentlyDiceContext, -1)
                .Force(20, 19, null, -1)
                .Turn("source", 1, Frightens("scared", "source")[0], Step.Move(14, 12))
                .Turn("source", 2, Notes("r1", ctx => { NoteFear(ctx, "r1", "scared"); NoteKnown(ctx, "heard", "scared", "source"); }), Step.Pass())
                .Turn("source", 3, Notes("r2", ctx => NoteFear(ctx, "r2", "scared")), Step.Pass())
                .Expect("The goblin's turns are AI turns", Expect.Controller("scared", "ai"))
                .Expect("Round 1: it hears something and flees", Expect.All(Fact("heard", "presence"), Fact("r1", "True True")))
                .Expect("Round 2: frightened, it need not flee", Expect.All(Fact("r2", "False True"), LogCount("runs from Source in terror", 1)))
                .Build();
        }

        /// <summary>
        /// A deaf AI goblin in the middle of the map, frightened by its only foe 30 ft. off, which then vanishes: its fear is at rest,
        /// but it does not go to the square where it remembers the source.
        /// </summary>
        private static ScenarioDef FearAtRestKeepsAway()
        {
            return Hidden("rules/fs-fear-at-rest-keeps-away-ai", "An AI goblin whose fear is at rest does not go looking for the source, its only foe (an AI choice)", "CRE-297", "DMG p.294")
                .MaxRounds(2)
                .Npc("scared", "goblin_warrior", 10, 10, Control.Ai)
                .Tweak("scared", c => { Sturdy(c); Skill(c, "Spot", -40); })
                .StartCondition("scared", CombatConditionType.Deafened, 10)
                .Pc("source", Fighter("Source"), 4, 10, Control.Scripted)
                .Tweak("source", Sturdy)
                .Initiative("source", "scared")
                .Turn("source", 1, Frightens("scared", "source")[0], Notes("vanishes", ctx => { Invisible(ctx.Get("source")); NoteKnown(ctx, "known", "scared", "source"); }), Step.Pass())
                .Turn("source", 2, Notes("r1", ctx =>
                {
                    NoteFear(ctx, "r1", "scared");
                    Note(ctx, "kept away", ctx.Get("scared").GetMinimumDistanceToTarget(ctx.Get("source")) >= 3);
                }), Step.Pass())
                .Expect("The goblin's turn is an AI turn, its fear at rest, the square remembered", Expect.All(Expect.Controller("scared", "ai"), Fact("r1", "False True"), Fact("known", "remembered")))
                .Expect("It has not gone to the source", Fact("kept away", true))
                .Build();
        }

        // ── Step 7: the other senses, true seeing and daylight ──────────

        private static ScenarioBuilder Sensing(string id, string title, params string[] covers)
            => Rules(id, title, covers).Covers("batch 17 step 7");

        /// <summary>Notes what the blow of <paramref name="attacker"/> gains from being unseen by <paramref name="target"/>: "2 True" is +2 and the Dexterity bonus denied.</summary>
        private static void NoteGain(ScenarioContext ctx, string key, string attacker, string target)
        {
            UnseenAttacker u = UnseenAttacker.Capture(ctx.Get(attacker), ctx.Get(target));
            Note(ctx, key, u.AttackBonus(false) + " " + u.DeniesTargetDex(false));
        }

        /// <summary>Notes the armor class term, the denied Dexterity bonus and the speed factor that blindness would change.</summary>
        private static void NoteState(ScenarioContext ctx, string key, string who)
        {
            CharacterStats s = ctx.Get(who).Stats;
            Note(ctx, key, s.ConditionACPenalty + " " + s.DeniedDexToAcByCondition + " " + (int)(s.ConditionMovementMultiplier * 100));
        }

        /// <summary>
        /// An AI-run grimlock beside a Ui fighter that is invisible and blurred: its blow meets no miss chance, and his gains
        /// neither the +2 nor the grimlock's Dexterity bonus. A blinded darkmantle 15 ft. off perceives him as well and suffers
        /// nothing of its blindness.
        /// </summary>
        private static ScenarioDef Blindsight()
        {
            return Sensing("rules/fs-blindsight", "Blindsight perceives an invisible, blurred foe, and makes up for blinded eyes (DMG p.290, MM p.306)", "CRE-292", "R17", "DMG p.290")
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero", 5), 11, 10, Control.Ui)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Invisible(c); AddSpell(c, SpellNames.BLUR); })
                .Npc("grim", "grimlock", 10, 10, Control.Ai)
                .Tweak("grim", Sturdy)
                .Npc("mantle", "darkmantle", 11, 13, Control.Idle)
                .Tweak("mantle", Sturdy)
                .StartCondition("mantle", CombatConditionType.Blinded, 10)
                .Initiative("grim", "mantle", "hero")
                .Force(20, 18, null, -1)
                .Turn("hero", 1, Notes("sight", ctx =>
                {
                    NoteView(ctx, "grim", "grim", "hero");
                    NoteView(ctx, "mantle", "mantle", "hero");
                    Note(ctx, "how", SightRules.Look(ctx.Get("grim"), ctx.Get("hero")).ByBlindsight);
                    NoteGain(ctx, "gain", "hero", "grim");
                    NoteState(ctx, "blinded", "mantle");
                }), Step.Attack("grim"))
                .Expect("The grimlock's turn is an AI turn", Expect.Controller("grim", "ai"))
                .Expect("It strikes the invisible, blurred hero with no miss chance", HitsPlainly("grim", "hero"))
                .Expect("Both perceive him without concealment, the grimlock by blindsight", Expect.All(Fact("grim", "seen 0/0"), Fact("mantle", "seen 0/0"), Fact("how", true)))
                .Expect("His blow gains nothing", Fact("gain", "0 False"))
                .Expect("The blinded darkmantle keeps its AC, its Dexterity bonus and its speed", Fact("blinded", "0 False 100"))
                .Build();
        }

        /// <summary>
        /// A darkmantle beside an invisible fighter strikes him plainly; then a silence falls on it. It is in effect blinded: a d%
        /// of 40 loses its next blow, it has -2 AC, no Dexterity bonus and half speed, and lacks its +4 on Listen.
        /// </summary>
        private static ScenarioDef BlindsightSilenced()
        {
            return WithReserve(Sensing("rules/fs-blindsight-silenced", "A silence ends the darkmantle's blindsight and in effect blinds it (MM p.38)", "CRE-292", "R17", "MM p.38"))
                .MaxRounds(2)
                .Pc("hero", Fighter("Hero", 5), 11, 10, Control.Idle)
                .Tweak("hero", Invisible)
                .Npc("mantle", "darkmantle", 10, 10, Control.Scripted)
                .Tweak("mantle", Sturdy)
                .Initiative("mantle", "reserve", "hero")
                .Force(20, 18, null, -1)
                .Force(100, 40, "Concealment miss chance", -1)
                .Turn("mantle", 1, Notes("before", ctx =>
                {
                    NoteView(ctx, "before", "mantle", "hero");
                    NoteState(ctx, "hears", "mantle");
                    Note(ctx, "listen", ctx.Get("mantle").Stats.GetSkillBonus("Listen"));
                }), Step.Attack("hero"))
                .Turn("reserve", 1, Notes("a silence on the darkmantle", ctx =>
                {
                    CharacterController m = ctx.Get("mantle");
                    int listen = m.Stats.GetSkillBonus("Listen");
                    EffectService.ApplySilence(m, SpellDatabase.GetSpell(SpellNames.SILENCE).Clone(), "Reserve", 5, 10);
                    Note(ctx, "lost", listen - m.Stats.GetSkillBonus("Listen"));
                }), Step.Pass())
                .Turn("mantle", 2, Notes("silenced", ctx => { NoteView(ctx, "silenced", "mantle", "hero"); NoteState(ctx, "blinded", "mantle"); }), Step.Attack("hero"))
                .Expect("It perceives the invisible hero and strikes plainly", Expect.All(Fact("before", "seen 0/0"), Fact("hears", "0 False 100"), HitsPlainly("mantle", "hero")))
                .Expect("Silenced it does not, and is in effect blinded", Expect.All(Fact("silenced", "unseen 50/50"), Fact("blinded", "-2 True 50"), Fact("lost", 4)))
                .Expect("Its second blow is lost to the 50%", v =>
                {
                    TraceEvent a = v.Attacks("mantle", "hero", false, 2).FirstOrDefault();
                    return a != null && !a.Bool("hit") && a.Bool("conceal") ? ExpectResult.Pass("lost", a.Seq) : ExpectResult.Fail(a == null ? "no attack" : "hit " + a.Bool("hit"));
                })
                .Build();
        }

        /// <summary>
        /// A fog cloud 10 ft. deep between a grimlock and a fighter 30 ft. off, and a goblin beside the grimlock. The grimlock,
        /// blinded for good measure, perceives him and charges through the fog; the goblin may not.
        /// </summary>
        private static ScenarioDef BlindsightCrossesFog()
        {
            return Foggy("rules/fs-blindsight-crosses-fog", "A creature with blindsight charges through fog, which costs it no movement (MM p.306)", "R17", "MM p.306", "PHB p.163")
                .Covers("batch 17 step 7", "CRE-292")
                .Pc("hero", Fighter("Hero", 5), 14, 10, Control.Idle)
                .Tweak("hero", Sturdy)
                .Npc("grim", "grimlock", 7, 10, Control.Scripted)
                .Tweak("grim", Sturdy)
                .StartCondition("grim", CombatConditionType.Blinded, 10)
                .Npc("goblin", "goblin_warrior", 7, 12, Control.Idle)
                .Tweak("goblin", Sturdy)
                .Initiative("reserve", "grim", "goblin", "hero")
                .Force(20, 18, null, -1)
                .Turn("reserve", 1, Lays("a fog cloud between", ctx =>
                    ctx.Gm.CreateFogCloudArea(At(10, 10), 10, 5, ctx.Get("reserve"), Block(9, 12, 7, 14))))
                .Turn("grim", 1, Notes("ways", ctx =>
                    {
                        CharacterController g = ctx.Get("grim"), other = ctx.Get("goblin"), h = ctx.Get("hero");
                        NoteView(ctx, "grim", "grim", "hero");
                        NoteView(ctx, "goblin", "goblin", "hero");
                        Note(ctx, "price", MoveCost.Into(g, new Vector2Int(10, 10)).Hampered + " " + MoveCost.Into(other, new Vector2Int(10, 10)).Hampered);
                        Note(ctx, "charge", ctx.Gm.CanChargeTargetForAI(g, h) + " " + ctx.Gm.CanChargeTargetForAI(other, h));
                        Note(ctx, "run", ctx.Gm.FindRunPath(g, new Vector2Int(13, 11), 24, out string _).Path.Count > 0);
                    }),
                    Step.Charge("hero"), Notes("after", ctx => NotePlace(ctx, "place", "grim")))
                .Expect("The grimlock perceives the hero behind the fog, the goblin does not", Expect.All(Fact("grim", "seen 0/0"), Fact("goblin", "unseen 50/50")))
                .Expect("Its squares cost the goblin more, not the grimlock", Fact("price", "False True"))
                .Expect("The grimlock may charge, the goblin may not", Fact("charge", "True False"))
                .Expect("It charges through and strikes plainly", Expect.All(Expect.StepStatus("grim", 1, "Charge", 0, "done"), Fact("place", "13,9"), HitsPlainly("grim", "hero")))
                .Build();
        }

        /// <summary>
        /// The only foe stands 50 ft. from an AI-run grimlock and 65 ft. from an ochre jelly, beyond the blindsight of both. They come
        /// on without attacking and strike once they reach him. Since step 8 they do not know where he is: they search, and go for
        /// him once their blindsight finds him.
        /// </summary>
        private static ScenarioDef EyelessApproach()
        {
            void Far(ScenarioContext ctx, string key)
                => Note(ctx, key, ctx.Get("grim").GetMinimumDistanceToTarget(ctx.Get("hero")) + " " + ctx.Get("jelly").GetMinimumDistanceToTarget(ctx.Get("hero")));
            return Sensing("rules/fs-eyeless-approach-ai", "AI-run creatures without eyes search when every foe is beyond their blindsight, and attack the one they find (MM p.140, p.202)", "CRE-292", "R17", "MM p.140", "MM p.202")
                .MaxRounds(6)
                .Pc("hero", Fighter("Hero", 5), 14, 9, Control.Scripted)
                .Tweak("hero", Sturdy)
                .Npc("grim", "grimlock", 14, 19, Control.Ai)
                .Tweak("grim", Sturdy)
                .Npc("jelly", "ochre_jelly", 0, 9, Control.Ai)
                .Tweak("jelly", Sturdy)
                .Initiative("hero", "grim", "jelly")
                .Turn("hero", 1, Notes("start", ctx =>
                {
                    Far(ctx, "start");
                    NoteView(ctx, "grim", "grim", "hero");
                    NoteView(ctx, "jelly", "jelly", "hero");
                }), Step.Pass())
                .Expect("Both turns are AI turns", Expect.All(Expect.Controller("grim", "ai"), Expect.Controller("jelly", "ai")))
                .Expect("At first neither perceives him", Expect.All(Fact("start", "10 13"), Fact("grim", "unseen 50/50"), Fact("jelly", "unseen 50/50")))
                .Expect("In round 1 both search and attack nobody", Expect.All(NoAttack("grim", "hero", 1), NoAttack("jelly", "hero", 1), v =>
                {
                    int n = v.Log("(Grimlock|Ochre Jelly) has no valid targets and starts searching").Count(e => e.Round == 1);
                    return n == 2 ? ExpectResult.Pass("both search") : ExpectResult.Fail(n + " search(es)");
                }))
                .Expect("The grimlock finds and strikes him by round 3, the jelly by round 6", v =>
                {
                    int First(string by) => v.Of("attack").Where(e => e.Str("attacker") == by).Select(e => e.Round).DefaultIfEmpty(99).Min();
                    int g = First("grim"), j = First("jelly");
                    return g <= 3 && j <= 6 ? ExpectResult.Pass("rounds " + g + " and " + j) : ExpectResult.Fail("first attacks in rounds " + g + " and " + j);
                })
                .Build();
        }

        /// <summary>An erinyes beside an invisible, blurred, displaced fighter; a bearded devil beside him too. She sees him, it does not.</summary>
        private static ScenarioDef ErinyesSeesInvisible()
        {
            return Sensing("rules/fs-erinyes-sees-invisible", "An erinyes has true seeing always: she sees an invisible, blurred, displaced foe as he is (MM p.54, PHB p.296)", "CRE-357", "R17", "MM p.54")
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero", 5), 11, 10, Control.Idle)
                .Tweak("hero", c => { Invisible(c); AddSpell(c, SpellNames.BLUR); AddSpell(c, SpellNames.DISPLACEMENT); })
                .Pc("far", Fighter("Far", 5), 19, 19, Control.Idle)
                .Tweak("far", Invisible)
                .Npc("erinyes", "erinyes", 10, 10, Control.Scripted)
                .Tweak("erinyes", Sturdy)
                .Npc("devil", "bearded_devil", 11, 11, Control.Idle)
                .Tweak("devil", Sturdy)
                .Initiative("erinyes", "devil", "hero", "far")
                .Force(20, 18, null, -1)
                .Turn("erinyes", 1, Notes("sight", ctx =>
                {
                    NoteView(ctx, "erinyes", "erinyes", "hero");
                    NoteView(ctx, "devil", "devil", "hero");
                    NoteView(ctx, "far", "erinyes", "far");
                    NoteGain(ctx, "gain", "hero", "erinyes");
                    Note(ctx, "how", SightRules.Look(ctx.Get("erinyes"), ctx.Get("hero")).ByBlindsight);
                }), Step.Attack("hero"))
                .Expect("She sees him as he is, near and far; the other devil does not", Expect.All(Fact("erinyes", "seen 0/0"), Fact("far", "seen 0/0"), Fact("devil", "unseen 50/50")))
                .Expect("With her eyes, and his blow gains nothing", Expect.All(Fact("how", false), Fact("gain", "0 False")))
                .Expect("She strikes him with no miss chance", HitsPlainly("erinyes", "hero"))
                .Build();
        }

        /// <summary>
        /// A deaf spider with poor eyes and two invisible fighters it never saw, one that walks and one that hovers 10 ft. up and
        /// flies as far. In round 2 it knows the square of the first; it still does not see him, and he strikes with his +2.
        /// </summary>
        private static ScenarioDef TremorsenseFlier()
        {
            return Sensing("rules/fs-tremorsense-flier", "Tremorsense tells the square of an unseen foe that walks, and nothing of one that flies (MM p.316, DMG p.299)", "CRE-308", "DR15", "MM p.316")
                .MaxRounds(2)
                .Pc("walker", Fighter("Walker"), 15, 10, Control.Scripted)
                .Tweak("walker", Invisible)
                .Pc("flier", Fighter("Flier"), 15, 14, Control.Scripted)
                .Tweak("flier", c => { Invisible(c); c.Stats.FlySpeedFeet = 60; c.Stats.FlyManeuverability = FlyManeuverability.Perfect; c.SetElevation(10, "scenario"); })
                .Npc("spider", "monstrous_spider_medium", 9, 10, Control.Scripted)
                .Tweak("spider", c => { Sturdy(c); Skill(c, "Spot", -40); })
                .StartCondition("spider", CombatConditionType.Deafened, 10)
                .Initiative("spider", "walker", "flier")
                .Turn("spider", 1, Notes("r1", ctx => NoteKnown(ctx, "still", "spider", "walker")), Step.Pass())
                .Turn("walker", 1, Step.Move(14, 10))
                .Turn("flier", 1, Step.Fly(14, 14, 10))
                .Turn("spider", 2, Notes("r2", ctx =>
                {
                    NoteKnown(ctx, "walker", "spider", "walker");
                    NoteKnown(ctx, "flier", "spider", "flier");
                    NoteView(ctx, "view", "spider", "walker");
                    NoteGain(ctx, "gain", "walker", "spider");
                }), Step.Pass())
                .Expect("While nobody moves it feels nothing", Fact("still", "nothing"))
                .Expect("Then the walker's square, and nothing of the flier", Expect.All(Fact("walker", "square"), Fact("flier", "nothing"), LogCount("feels something unseen at \\(14, 10\\)", 1)))
                .Expect("The walker stays unseen, with all that gives him", Expect.All(Fact("view", "unseen 50/50"), Fact("gain", "2 True")))
                .Build();
        }

        /// <summary>
        /// A deaf wolf with poor eyes, an invisible fighter 20 ft. off and another 45 ft. off. It smells the near one, and knows his
        /// square once he stands beside it; the far one it does not smell.
        /// </summary>
        private static ScenarioDef WolfScent()
        {
            return Sensing("rules/fs-wolf-scent", "Scent tells that a foe is within 30 ft., and its square within 5 ft. (MM p.314, DMG p.298)", "CRE-308", "R17", "MM p.314")
                .MaxRounds(2)
                .Pc("near", Fighter("Near"), 14, 10, Control.Scripted)
                .Tweak("near", Invisible)
                .Pc("far", Fighter("Far"), 10, 19, Control.Idle)
                .Tweak("far", Invisible)
                .Npc("wolf", "wolf", 10, 10, Control.Scripted)
                .Tweak("wolf", c => { Sturdy(c); Skill(c, "Spot", -40); })
                .StartCondition("wolf", CombatConditionType.Deafened, 10)
                .Initiative("wolf", "near", "far")
                .Turn("wolf", 1, Notes("r1", ctx => { NoteKnown(ctx, "r1", "wolf", "near"); NoteKnown(ctx, "far", "wolf", "far"); }), Step.Pass())
                .Turn("near", 1, Step.Move(11, 10), Notes("beside it", ctx => NoteKnown(ctx, "beside", "wolf", "near")))
                .Turn("wolf", 2, Notes("r2", ctx => { NoteKnown(ctx, "r2", "wolf", "near"); NoteView(ctx, "view", "wolf", "near"); }), Step.Pass())
                .Expect("At 20 ft. the wolf smells that something is there, at 45 ft. nothing", Expect.All(Fact("r1", "presence"), Fact("far", "nothing"), LogCount("smells something unseen nearby", 1)))
                .Expect("Beside it he is pinpointed at once, and in its next turn", Expect.All(Fact("beside", "square"), Fact("r2", "square"), LogCount("smells something unseen at \\(11, 10\\)", 1)))
                .Expect("He stays unseen", Fact("view", "unseen 50/50"))
                .Expect("No die is rolled for it", Expect.All(Rolls(NoticeRules.ListenDiceContext, 1, 0), Rolls(NoticeRules.ListenDiceContext, 2, 0)))
                .Build();
        }

        /// <summary>
        /// An archer in plain view 45 ft. from a grimlock, which does not perceive her: she takes its Dexterity bonus, with no +2 for
        /// that. A step nearer she is perceived.
        /// </summary>
        private static ScenarioDef GrimlockBeyond40()
        {
            return Sensing("rules/fs-grimlock-beyond-40", "To a grimlock whoever is more than 40 ft. off has total concealment (MM p.140)", "CRE-292", "R17", "MM p.140")
                .MaxRounds(2)
                .Pc("archer", Fighter("Archer", 5), 14, 10, Control.Ui)
                .Tweak("archer", Longbow)
                .Npc("grim", "grimlock", 5, 10, Control.Idle)
                .Tweak("grim", Sturdy)
                .Initiative("grim", "archer")
                .Force(20, 18, null, -1)
                .Turn("archer", 1, Notes("at 45", ctx => { NoteView(ctx, "at 45", "grim", "archer"); NoteGain(ctx, "gain 45", "archer", "grim"); NoteState(ctx, "state", "grim"); }), Step.Attack("grim"))
                .Turn("archer", 2, Step.FiveFootStep(13, 10), Notes("at 40", ctx => { NoteView(ctx, "at 40", "grim", "archer"); NoteGain(ctx, "gain 40", "archer", "grim"); }), Step.Attack("grim"))
                .Expect("At 45 ft. she is unperceived and denies it its Dexterity bonus", Expect.All(Fact("at 45", "unseen 50/50"), Fact("gain 45", "0 True")))
                .Expect("The grimlock is not blinded for that", Fact("state", "0 False 100"))
                .Expect("At 40 ft. she is perceived", Expect.All(Fact("at 40", "seen 0/0"), Fact("gain 40", "0 False")))
                .Build();
        }

        /// <summary>
        /// A dark room and a human archer with True Seeing: an invisible, displaced goblin 30 ft. off is plain to her, another behind
        /// a fog cloud is not. When the spell ends the dark closes on both.
        /// </summary>
        private static ScenarioDef TrueSeeingFog()
        {
            return WithReserve(Lit(LightLevel.Dark, "rules/fs-true-seeing-fog", "True Seeing shows the invisible and displaced in the dark, but not through fog, and only while it lasts (PHB p.296)", "SPL-131", "SPL-485", "R17", "PHB p.296"))
                .Covers("batch 17 step 7")
                .MaxRounds(1)
                .Pc("archer", Fighter("Archer", 5), 5, 10, Control.Ui)
                .Tweak("archer", c => { Longbow(c); AddSpell(c, SpellNames.TRUE_SEEING); })
                .Npc("hidden", "goblin_warrior", 11, 10, Control.Idle)
                .Tweak("hidden", c => { Invisible(c); AddSpell(c, SpellNames.DISPLACEMENT); })
                .Npc("fogged", "goblin_warrior", 5, 17, Control.Idle)
                .Tweak("fogged", Sturdy)
                .Initiative("reserve", "archer", "hidden", "fogged")
                .Force(20, 18, null, -1)
                .Turn("reserve", 1, Lays("a fog cloud to the north", ctx =>
                    ctx.Gm.CreateFogCloudArea(At(5, 14), 10, 5, ctx.Get("reserve"), Block(3, 7, 13, 15))))
                .Turn("archer", 1, Notes("sight", ctx =>
                    {
                        NoteView(ctx, "hidden", "archer", "hidden");
                        NoteView(ctx, "fogged", "archer", "fogged");
                        Note(ctx, "blinded", SightRules.IsBlindedByDarkness(ctx.Get("archer")));
                    }),
                    Step.Attack("hidden"),
                    Notes("ended", ctx =>
                    {
                        ctx.Get("archer").StatusEffectManager.RemoveEffectsBySpellId(SpellNames.TRUE_SEEING);
                        NoteView(ctx, "ended", "archer", "hidden");
                        Note(ctx, "sees invisible", ctx.Get("archer").CanSeeInvisible());
                    }))
                .Expect("The invisible, displaced goblin in the dark is plain to see", Expect.All(Fact("hidden", "seen 0/0"), Fact("blinded", false)))
                .Expect("The one behind the fog is not", Fact("fogged", "unseen 50/50"))
                .Expect("The arrow hits with no miss chance", HitsPlainly("archer", "hidden"))
                .Expect("Nothing of it outlasts the spell", Expect.All(Fact("ended", "unseen 50/50"), Fact("sees invisible", false)))
                .Build();
        }

        /// <summary>
        /// An orc and a drow in a lit room; a Daylight falls on both. The orc is dazzled (-1) until it walks out; the drow is
        /// blinded for a round, then dazzled.
        /// </summary>
        private static ScenarioDef OrcInDaylight()
        {
            return WithReserve(Sensing("rules/fs-orc-in-daylight", "A Daylight dazzles an orc while it stays in it, and blinds a drow for a round first (MM p.203, p.103)", "CHR-019", "CRE-012", "R20", "DR19"))
                .MaxRounds(3)
                .Pc("hero", Fighter("Hero", 5), 11, 10, Control.Idle)
                .Tweak("hero", Sturdy)
                .Pc("drow", Fighter("Drow", 5), 10, 13, Control.Scripted)
                .Tweak("drow", c => { Sturdy(c); OfRace(c, "Drow"); })
                .Npc("orc", "orc_warrior", 10, 10, Control.Scripted)
                .Tweak("orc", Sturdy)
                .Initiative("reserve", "orc", "drow", "hero")
                .Force(20, 18, null, -1)
                .Turn("reserve", 1, new[] { Notes("before", ctx => { NoteDazzled(ctx, "orc before", "orc"); NoteDazzled(ctx, "drow before", "drow"); }) }.Concat(Lays("a Daylight", ctx =>
                    ctx.Gm.CreateDaylightArea(At(10, 11), 10, 5, ctx.Get("reserve"), Block(8, 13, 8, 15)))).ToArray())
                .Turn("orc", 1, Notes("in it", ctx => { NoteDazzled(ctx, "orc in it", "orc"); NoteDazzled(ctx, "drow in it", "drow"); }), Step.Attack("hero"))
                .Turn("drow", 3, Notes("later", ctx => NoteDazzled(ctx, "drow later", "drow")), Step.Pass())
                .Turn("orc", 2, Step.Move(5, 10), Notes("out of it", ctx => NoteDazzled(ctx, "orc out", "orc")))
                .Expect("A lit room troubles neither (DR19)", Expect.All(Fact("orc before", "False 0"), Fact("drow before", "False 0")))
                .Expect("In the Daylight the orc is dazzled, the drow blinded", Expect.All(Fact("orc in it", "False -1"), Fact("drow in it", "True 0")))
                .Expect("The log tells both, once", Expect.All(LogCount("is dazzled by the daylight", 1), LogCount("is blinded by the daylight for 1 round", 1)))
                .Expect("Later the drow sees and is dazzled", Fact("drow later", "False -1"))
                .Expect("Out of the light the orc is well again", Fact("orc out", "False 0"))
                .Build();
        }

        /// <summary>Notes whether <paramref name="who"/> is blinded, and its conditions' term on attack rolls.</summary>
        private static void NoteDazzled(ScenarioContext ctx, string key, string who)
            => Note(ctx, key, ctx.Get(who).HasCondition(CombatConditionType.Blinded) + " " + ctx.Get(who).Stats.ConditionAttackPenalty);

        // ── Step 7b: calling out a square ───────────────────────────────

        private static ScenarioBuilder Calls(string id, string title, params string[] covers)
            => Rules(id, title, covers).Covers("batch 17 step 7b", "DR12", "PHB p.144");

        /// <summary>It sees the invisible.</summary>
        private static void Seer(CharacterController c)
        {
            Sturdy(c);
            c.ApplySeeInvisibilityEffect(100, c);
        }

        /// <summary>It hears and spots nothing by itself.</summary>
        private static void Dull(CharacterController c)
        {
            Sturdy(c);
            Skill(c, "Listen", -60);
            Skill(c, "Spot", -60);
        }

        /// <summary>
        /// A creature that sees the invisible and a dull friend; a foe that nobody else has seen steps beside the friend. The
        /// seer's turn ends with a call, and the friend strikes at that square, past the 50% on a d% of 60.
        /// </summary>
        private static ScenarioDef CallSquare(bool ui)
        {
            ScenarioBuilder b = Calls(ui ? "rules/fs-call-square-ui" : "rules/fs-call-square-ai",
                    (ui ? "A Ui" : "An AI") + " creature calls out the square of an invisible foe, and its friend strikes there (PHB p.144)", "R23", "DR8").MaxRounds(1);
            if (ui)
                b.Pc("seer", Fighter("Seer", 5), 10, 13, Control.Ui).Pc("friend", Fighter("Friend", 5), 10, 10, Control.Ui)
                    .Npc("sneak", "goblin_warrior", 13, 10, Control.Scripted)
                    .Turn("seer", 1, Step.EndTurn()).Turn("friend", 1, Step.Attack("sneak"));
            else
                b.Npc("seer", "goblin_warrior", 10, 13, Control.Ai).Npc("friend", "orc_warrior", 10, 10, Control.Ai)
                    .Pc("sneak", Fighter("Sneak", 5), 13, 10, Control.Scripted);
            return b.Tweak("seer", Seer).Tweak("friend", c => { Dull(c); if (ui) RulesScenarios.StripOffHand(c); }).Tweak("sneak", Invisible)
                .Initiative("sneak", "seer", "friend")
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("sneak", 1, Step.Move(11, 10), Notes("before", ctx => NoteKnown(ctx, "before", "friend", "sneak")))
                .Expect("Both turns are " + (ui ? "Ui" : "AI") + " turns", Expect.All(Expect.Controller("seer", ui ? "ui" : "ai"), Expect.Controller("friend", ui ? "ui" : "ai")))
                .Expect("The friend knows of nothing before the call", Fact("before", "nothing"))
                .Expect("One call names the square", Expect.All(LogCount("calls out where an unseen foe is: \\(11, 10\\)", 1), LogCount("calls out", 1)))
                .Expect("The friend's blow is rolled there and hits", v =>
                {
                    TraceEvent a = v.Attacks("friend", "sneak", false, 1).FirstOrDefault();
                    return a != null && a.Bool("hit") && a.Int("die") == 18 ? ExpectResult.Pass("hit", a.Seq) : ExpectResult.Fail(a == null ? "no attack" : "die " + a.Int("die") + ", hit " + a.Bool("hit"));
                })
                .Build();
        }

        /// <summary>
        /// The invisible scout alone is aware. It sees an invisible goblin and calls at the end of its surprise-round turn. The
        /// goblins' own seer sees the scout all along, but is surprised: its call comes at the end of its turn in round 1.
        /// </summary>
        private static ScenarioDef CallInSurpriseRound()
        {
            return Calls("rules/fs-call-in-surprise-round", "An aware creature calls at the end of its surprise-round turn, a surprised one first in round 1 (PHB p.133, p.137, p.144)", "DR34", "PHB p.137")
                .MaxRounds(1)
                .AwareOnly("scout")
                .Pc("scout", Fighter("Scout", 5), 10, 10, Control.Scripted)
                .Tweak("scout", c => { Invisible(c); c.ApplySeeInvisibilityEffect(100, c); })
                .Pc("mate", Fighter("Mate", 5), 10, 13, Control.Scripted)
                .Tweak("mate", Dull)
                .Npc("goblin", "goblin_warrior", 15, 10, Control.Scripted)
                .Tweak("goblin", c => { Dull(c); Invisible(c); })
                .Npc("seer", "goblin_warrior", 15, 13, Control.Scripted)
                .Tweak("seer", Seer)
                .Initiative("scout", "seer", "goblin", "mate")
                .Force(20, 10, null, -1)
                .Turn("scout", ScenarioBuilder.SurpriseRound, Notes("round 0", ctx => NoteKnown(ctx, "mate in round 0", "mate", "goblin")), Step.Pass())
                .Turn("scout", 1, Notes("round 1", ctx => { NoteKnown(ctx, "mate after", "mate", "goblin"); NoteKnown(ctx, "goblin at first", "goblin", "scout"); }), Step.Pass())
                .Turn("seer", 1, Notes("its first turn", ctx => NoteKnown(ctx, "goblin before", "goblin", "scout")), Step.Pass())
                .Turn("goblin", 1, Notes("after the call", ctx => NoteKnown(ctx, "goblin after", "goblin", "scout")), Step.Pass())
                .Turn("mate", 1, Step.Pass())
                .Expect("The aware scout's call comes in the surprise round", Expect.All(Fact("mate in round 0", "nothing"), Fact("mate after", "square"), LogCount("Scout calls out where an unseen foe is: \\(15, 10\\)", 1)))
                .Expect("The surprised seer calls at the end of its first turn", Expect.All(Fact("goblin at first", "nothing"), Fact("goblin before", "nothing"), Fact("goblin after", "remembered"),
                    LogCount("calls out where an unseen foe is: \\(10, 10\\)", 1)))
                .Build();
        }

        /// <summary>A silenced seer beside a dull fighter: no call in round 1. Out of the Silence in round 2 it calls.</summary>
        private static ScenarioDef CallSilenced()
        {
            return Calls("rules/fs-call-silenced", "A silenced creature calls out nothing (PHB p.279)", "PHB p.279")
                .MaxRounds(2)
                .Pc("seer", Fighter("Seer", 5), 10, 13, Control.Scripted)
                .Tweak("seer", Seer)
                .Pc("mate", Fighter("Mate", 5), 10, 10, Control.Scripted)
                .Tweak("mate", Dull)
                .Npc("goblin", "goblin_warrior", 15, 10, Control.Idle)
                .Tweak("goblin", Invisible)
                .Initiative("goblin", "seer", "mate")
                .Force(20, 10, null, -1)
                .Turn("seer", 1, Notes("a silence", ctx => ctx.Get("seer").Stats.SilenceActive = true), Step.Pass())
                .Turn("mate", 1, Notes("round 1", ctx => NoteKnown(ctx, "r1", "mate", "goblin")), Step.Pass())
                .Turn("seer", 2, Notes("the silence ends", ctx => ctx.Get("seer").Stats.SilenceActive = false), Step.Pass())
                .Turn("mate", 2, Notes("round 2", ctx => NoteKnown(ctx, "r2", "mate", "goblin")), Step.Pass())
                .Expect("Silenced, it tells nothing", Fact("r1", "nothing"))
                .Expect("Afterwards it does, once", Expect.All(Fact("r2", "remembered"), LogCount("calls out", 1)))
                .Build();
        }

        /// <summary>
        /// An eagle that sees an invisible fighter tells its goblin friend nothing; a goblin that sees it does, and a second eagle
        /// understands nothing of that.
        /// </summary>
        private static ScenarioDef CallNoLanguage()
        {
            return Calls("rules/fs-call-no-language", "An animal calls out nothing and understands no call (PHB p.174, MM p.6)", "PHB p.174", "MM p.6")
                .MaxRounds(1)
                .Pc("sneak", Fighter("Sneak", 5), 10, 10, Control.Idle)
                .Tweak("sneak", Invisible)
                .Npc("eagle", "eagle", 15, 10, Control.Scripted)
                .Tweak("eagle", Seer)
                .Npc("seer", "goblin_warrior", 15, 12, Control.Scripted)
                .Tweak("seer", Seer)
                .Npc("friend", "goblin_warrior", 15, 14, Control.Scripted)
                .Tweak("friend", Dull)
                .Npc("other", "eagle", 15, 16, Control.Scripted)
                .Tweak("other", Dull)
                .Initiative("sneak", "eagle", "seer", "friend", "other")
                .Force(20, 10, null, -1)
                .Turn("eagle", 1, Step.Pass())
                .Turn("seer", 1, Notes("after the eagle", ctx => { NoteKnown(ctx, "after eagle", "friend", "sneak"); NoteView(ctx, "eagle sees", "eagle", "sneak"); }), Step.Pass())
                .Turn("friend", 1, Notes("after the goblin", ctx => NoteKnown(ctx, "after goblin", "friend", "sneak")), Step.Pass())
                .Turn("other", 1, Notes("the other eagle", ctx => NoteKnown(ctx, "eagle knows", "other", "sneak")), Step.Pass())
                .Expect("The eagle sees the fighter and tells nobody", Expect.All(Fact("eagle sees", "seen 0/0"), Fact("after eagle", "nothing")))
                .Expect("The goblin does", Expect.All(Fact("after goblin", "remembered"), LogCount("calls out", 1)))
                .Expect("The other eagle understands nothing", Fact("eagle knows", "nothing"))
                .Build();
        }

        // ── Step 8: attacking a square ──────────────────────────────────

        private static ScenarioBuilder Squares(string id, string title, params string[] covers)
            => Rules(id, title, covers).Covers("batch 17 step 8", "R11", "DMG p.295", "PHB p.152");

        /// <summary>The first attack of <paramref name="by"/> in <paramref name="round"/> goes to that square, with both dice rolled.</summary>
        private static Func<TraceView, ExpectResult> AtSquare(string by, int round, string square, bool empty, bool hit) => v =>
        {
            TraceEvent a = v.Of("attack").FirstOrDefault(e => e.Str("attacker") == by && e.Round == round);
            if (a == null)
                return ExpectResult.Fail("no attack in round " + round);
            int percent = v.Of("dice").Count(e => e.Round == round && (e.Str("ctx") ?? "").Contains("Concealment miss chance"));
            bool ok = a.Str("square") == "the square (" + square + ")" && a.Bool("empty") == empty && a.Bool("hit") == hit && a.Int("die") > 0 && percent >= 1;
            string text = a.Str("square") + ", empty " + a.Bool("empty") + ", hit " + a.Bool("hit") + ", die " + a.Int("die") + ", d% " + percent;
            return ok ? ExpectResult.Pass(text, a.Seq) : ExpectResult.Fail(text, a.Seq);
        };

        private static Step[] Vanishes(string who) => new[]
        {
            Notes("vanishes", ctx =>
            {
                CharacterController c = ctx.Get(who);
                SightRecorder.BeforeHiding(c);
                AddSpell(c, SpellNames.INVISIBILITY);
                c.ApplyInvisibilityEffect(10, c, isMoving: false);
            })
        };

        /// <summary>
        /// A fighter vanishes beside a dull AI-run orc and stays in round 1, where the orc's blow finds it past the 50% on a d% of
        /// 60; that blow pinpoints it. In round 2 it slips away, and the orc strikes the same square, where nobody is.
        /// </summary>
        private static ScenarioDef AttackSquareAi()
        {
            return Squares("rules/fs-attack-square-ai", "An AI creature attacks the square where it believes an unseen foe to be, whoever is or is not there (DMG p.295)", "DR10", "CMB-429", "CMB-376")
                .MaxRounds(2)
                .Pc("sneak", Fighter("Sneak", 5), 11, 10, Control.Scripted)
                .Tweak("sneak", Sturdy)
                .Npc("orc", "orc_warrior", 10, 10, Control.Ai)
                .Tweak("orc", Dull)
                .Initiative("sneak", "orc")
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("sneak", 1, Vanishes("sneak"))
                .Turn("sneak", 2, Notes("struck", ctx => NoteKnown(ctx, "r2", "orc", "sneak")), Step.Move(13, 12))
                .Expect("The orc's turn is an AI turn", Expect.Controller("orc", "ai"))
                .Expect("Round 1: its blow finds the fighter in its square", AtSquare("orc", 1, "11, 10", empty: false, hit: true))
                .Expect("It remembers the square", v => Fact("r2", "remembered")(v).Status == "pass" ? ExpectResult.Pass("remembered") : Fact("r2", "square")(v))
                .Expect("Round 2: the same square, where nobody is", AtSquare("orc", 2, "11, 10", empty: true, hit: false))
                .Expect("The log names the square and tells no more", Expect.All(LogCount("Orc[^:]*attacks the square \\(11, 10\\) with [^:]+: miss\\.", 1), LogCount("EMPTY SQUARE|Current:", 0)))
                .Build();
        }

        /// <summary>
        /// A dull fighter strikes twice at the square where a goblin vanished: in round 1 the goblin is there and the d% of 40 saves
        /// it, in round 2 it has stepped to the next square. The log line and the dice are the same.
        /// </summary>
        private static ScenarioDef AttackEmptySameText()
        {
            return Squares("rules/fs-attack-empty-same-text", "A miss at an unseen foe and a blow at an empty square read the same and roll the same dice (DMG p.295)", "DR11")
                .MaxRounds(2)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Ui)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Dull(c); })
                .Npc("goblin", "goblin_warrior", 11, 10, Control.Scripted)
                .Tweak("goblin", Sturdy)
                .Initiative("goblin", "hero")
                .Force(20, 18, null, -1)
                .Force(100, 40, "Concealment miss chance", -1)
                .Turn("goblin", 1, Vanishes("goblin"))
                .Turn("hero", 1, Step.Attack("goblin"))
                .Turn("goblin", 2, Step.Move(11, 11))
                .Turn("hero", 2, Step.Attack("goblin"))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("Round 1: the goblin is there", AtSquare("hero", 1, "11, 10", empty: false, hit: false))
                .Expect("Round 2: it is not", AtSquare("hero", 2, "11, 10", empty: true, hit: false))
                .Expect("Both miss with one text", v =>
                {
                    List<string> lines = v.Log("Hero attacks the square \\(11, 10\\)").Select(e => (e.Str("text") ?? e.Str("line") ?? "").Trim()).ToList();
                    return lines.Count == 2 && lines[0] == lines[1] ? ExpectResult.Pass(lines[0]) : ExpectResult.Fail(lines.Count + " line(s): " + string.Join(" / ", lines));
                })
                .Expect("and nothing else tells them apart", LogCount("miss chance|concealment|nobody|empty", 0))
                .Expect("One d% each", Expect.All(Percentiles(1, 1), Percentiles(2, 1)))
                .Build();
        }

        private static Func<TraceView, ExpectResult> Percentiles(int round, int count) => v =>
        {
            int n = v.Of("dice").Count(e => e.Round == round && (e.Str("ctx") ?? "").Contains("Concealment miss chance"));
            return n == count ? ExpectResult.Pass(n + " d% in round " + round) : ExpectResult.Fail(n + " d% in round " + round + ", expected " + count);
        };

        /// <summary>
        /// A dull AI-run human in the dark, and a goblin beside it that it never noticed. It strikes one of the eight squares around it at
        /// random: the first in round 1, where nobody is, the fifth in round 2, where the goblin stands. Pinned to open information: under
        /// fair information it knows of no foe, so it has no cause to strike (step 17).
        /// </summary>
        private static ScenarioDef DarkRandomSquare()
        {
            return Lit(LightLevel.Dark, "rules/fs-dark-random-square", "An AI creature that the dark blinds strikes a random square when it has no idea where its foe is (DMG p.302)", "R4", "DR10", "CMB-429")
                .Covers("batch 17 step 8")
                .Information(InformationMode.Open)
                .MaxRounds(2)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Ai)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Dull(c); })
                .Npc("goblin", "goblin_warrior", 11, 10, Control.Scripted)
                .Tweak("goblin", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Initiative("goblin", "hero")
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Force(8, 1, "Random square in the dark", 1)
                .Force(8, 5, "Random square in the dark", -1)
                .Turn("goblin", 1, Notes("at first", ctx =>
                {
                    LastKnownPositionTracker.Ensure(ctx.Get("hero")).ForgetTarget(ctx.Get("goblin"));
                    NoteKnown(ctx, "r1", "hero", "goblin");
                }), Step.Pass())
                .Turn("goblin", 2, Notes("later", ctx => NoteKnown(ctx, "r2", "hero", "goblin")), Step.Pass())
                .Expect("The hero's turns are AI turns", Expect.Controller("hero", "ai"))
                .Expect("It has no idea of the goblin", Expect.All(Fact("r1", "nothing"), Fact("r2", "nothing")))
                .Expect("Round 1: the first square, and nobody there", AtSquare("hero", 1, "9, 9", empty: true, hit: false))
                .Expect("Round 2: the fifth, where the goblin is", AtSquare("hero", 2, "11, 10", empty: false, hit: true))
                .Build();
        }

        /// <summary>
        /// A dull AI-run orc strikes at the square where a fighter vanished, and which it has left, once in each of three rounds.
        /// Then it gives the foe up and strikes there no more. It cannot walk (a speed of 0), or it would step into the square and look.
        /// </summary>
        private static ScenarioDef GivesUpSquare()
        {
            return Squares("rules/fs-ai-gives-up-square", "An AI creature gives an unseen foe up after three misses at one square, counting its own attacks", "DR10")
                .MaxRounds(4)
                .Pc("sneak", Fighter("Sneak", 5), 11, 10, Control.Scripted)
                .Tweak("sneak", Sturdy)
                .Npc("orc", "orc_warrior", 10, 10, Control.Ai)
                .Tweak("orc", c => { Dull(c); c.Stats.BaseSpeed = 0; })
                .Initiative("sneak", "orc")
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("sneak", 1, Vanishes("sneak").Concat(new[] { Step.Move(16, 12) }).ToArray())
                .Turn("sneak", 2, Step.Pass()).Turn("sneak", 3, Step.Pass())
                .Turn("sneak", 4, Notes("given up", ctx => NoteKnown(ctx, "r4", "orc", "sneak")), Step.Pass())
                .Expect("The orc's turns are AI turns", Expect.Controller("orc", "ai"))
                .Expect("One blow at that square in each of three rounds", Expect.All(AtSquare("orc", 1, "11, 10", true, false), AtSquare("orc", 2, "11, 10", true, false), AtSquare("orc", 3, "11, 10", true, false)))
                .Expect("Then it gives up", Expect.All(Fact("r4", "nothing"), LogCount("loses track of", 1), Expect.None("attack", e => e.Str("attacker") == "orc" && e.Round == 4)))
                .Build();
        }

        /// <summary>
        /// A dull, slow AI-run barbarian strikes at the square where a fighter vanished, steps into it, finds nobody and gives him up; he
        /// stands 15 ft. off, within its charge. A fixture gives the barbarian its rage in round 2. Under fair information it knows of
        /// no foe then, and rages only in round 3, when the fighter shows himself; under open information it rages at nobody it can see.
        /// </summary>
        private static ScenarioDef LosesInvisiblePc(bool fair)
        {
            return Squares(fair ? "rules/fs-ai-loses-invisible-pc" : "rules/fs-ai-loses-invisible-pc-open",
                    fair ? "Under fair information a foe that an AI creature has lost is not among those it chooses by" : "Under open information a lost foe still is", "batch 17 step 17", "DC1")
                .Information(fair ? InformationMode.Fair : InformationMode.Open)
                .MaxRounds(3)
                .Pc("sneak", Fighter("Sneak", 5), 11, 10, Control.Scripted)
                .Tweak("sneak", Sturdy)
                .Npc("barb", "orc_berserker", 10, 10, Control.Ai)
                .Tweak("barb", c => { Dull(c); c.Stats.BaseSpeed = 0; c.Stats.RagesUsedToday = c.Stats.MaxRagesPerDay; })
                .Initiative("sneak", "barb")
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("sneak", 1, Vanishes("sneak").Concat(new[] { Step.Move(10, 13), Notes("vanished", ctx => NoteRoster(ctx, "r1")) }).ToArray())
                .Turn("sneak", 2, Notes("lost", ctx => { NoteRoster(ctx, "r2"); ctx.Get("barb").Stats.RagesUsedToday = 0; }), Step.Pass())
                .Turn("sneak", 3, Notes("seen again", ctx =>
                {
                    Note(ctx, "raging at r3", ctx.Get("barb").Stats.IsRaging);
                    ctx.Get("sneak").ForceEndInvisibility("scenario fixture");
                    NoteRoster(ctx, "r3");
                }), Step.Pass())
                .Expect("The barbarian's turns are AI turns", Expect.Controller("barb", "ai"))
                .Expect("It looks where he stood and does not find him", LogCount("continues searching for Sneak", 1))
                .Expect("It knows of him while it remembers a square, and again once it sees him", Expect.All(Fact("r1", true), Fact("r2", !fair), Fact("r3", true)))
                .Expect(fair ? "It rages in round 3, at a foe it sees" : "It rages in round 2, at a foe it has lost", Expect.All(Fact("raging at r3", !fair),
                    v => v.Log("enters a BARBARIAN RAGE").Any(e => e.Round == (fair ? 3 : 2)) ? ExpectResult.Pass("raged") : ExpectResult.Fail("no rage in that round")))
                .Build();
        }

        private static void NoteRoster(ScenarioContext ctx, string key)
            => Note(ctx, key, DND35.AI.Knowledge.KnowledgeService.KnownTo(ctx.Get("barb")).Contains(ctx.Get("sneak")));

        /// <summary>
        /// An AI-run wizard with two magic missiles and nothing else meets a locust swarm, which no targeted spell can hurt (MM p.316).
        /// Under fair information it does not know that: it casts the first one, sees it do nothing (R22) and keeps the second. Until step
        /// 17b its choice of a target knew better than its score of the spell, so it cast neither and walked to and fro.
        /// </summary>
        private static ScenarioDef SwarmCostsSpellOnce()
        {
            const string immune = "a swarm is immune to spells that target specific creatures";
            return Squares("rules/fs-ai-swarm-costs-spell-once", "Under fair information an AI wizard learns a swarm's immunity from one lost spell", "batch 17 step 17b", "R22", "MM p.316")
                .Information(InformationMode.Fair)
                .MaxRounds(3)
                .Pc("wizard", ActorSource.Stats(() => NpcCasterScenarios.SwarmWizard("Swarm-struck Wizard", 3)), 6, 10, Control.Ai)
                .Tweak("wizard", c => { NpcCasterScenarios.PrepareOnly(c, SpellNames.MAGIC_MISSILE, SpellNames.MAGIC_MISSILE); Sturdy(c); })
                .Npc("swarm", "locust_swarm", 10, 10, Control.Scripted)
                .Initiative("wizard", "swarm")
                .Turn("swarm", 1, Step.Pass()).Turn("swarm", 2, Step.Pass()).Turn("swarm", 3, Step.Pass())
                .Expect("The wizard's turns are AI turns", Expect.Controller("wizard", "ai"))
                .Expect("One magic missile, in round 1", Expect.All(Expect.Count("cast", e => e.Str("by") == "wizard", 1, 1),
                    Expect.Count("cast", e => e.Str("by") == "wizard" && e.Round == 1 && e.Str("spell") == SpellNames.MAGIC_MISSILE && e.Str("target") == "swarm", 1, 1)))
                .Expect("It does nothing to the swarm", LogCount(immune, 1))
                .Build();
        }

        /// <summary>An AI-run wizard with two Suggestions and nothing else meets a wolf, which has no language: it loses one and keeps the other.</summary>
        private static ScenarioDef LanguageCostsSpellOnce()
        {
            return Squares("rules/fs-ai-language-costs-spell-once", "Under fair information an AI wizard learns from one lost Suggestion that a wolf has no language", "batch 17 step 17b", "R22", "PHB p.174")
                .Information(InformationMode.Fair)
                .MaxRounds(3)
                .Pc("wizard", ActorSource.Stats(() => NpcCasterScenarios.SwarmWizard("Unheard Wizard", 5)), 6, 10, Control.Ai)
                .Tweak("wizard", c =>
                {
                    CastPipelineScenarios.AddWizardSlot(c, 3, SpellNames.SUGGESTION);
                    CastPipelineScenarios.AddWizardSlot(c, 3, SpellNames.SUGGESTION);
                    CastPipelineScenarios.SpendAllBut(c, SpellNames.SUGGESTION, SpellNames.SUGGESTION);
                    Sturdy(c);
                })
                .Npc("wolf", "wolf_pack_hunter", 10, 10, Control.Scripted)
                .Tweak("wolf", Sturdy)
                .Initiative("wizard", "wolf")
                .Turn("wolf", 1, Step.Pass()).Turn("wolf", 2, Step.Pass()).Turn("wolf", 3, Step.Pass())
                .Expect("The wizard's turns are AI turns", Expect.Controller("wizard", "ai"))
                .Expect("One Suggestion, in round 1", Expect.All(Expect.Count("cast", e => e.Str("by") == "wizard", 1, 1),
                    Expect.Count("cast", e => e.Str("by") == "wizard" && e.Round == 1 && e.Str("spell") == SpellNames.SUGGESTION && e.Str("target") == "wolf", 1, 1)))
                .Expect("The wolf does not understand it", LogCount("cannot understand the words", 1))
                .Build();
        }

        /// <summary>
        /// A young red dragon, its spells spent and limited to a single action, meets a fighter whom fire does not harm, which does not show
        /// (rules/breath-single-action-dragon-charges-ai under fair information). It breathes fire once, sees the flames do nothing,
        /// and fights with its claws and jaws although its breath comes back within 1d4 rounds (MM p.69).
        /// </summary>
        private static ScenarioDef BreathLearnsImmunity(bool fair)
        {
            return Rules("rules/fs-ai-breath-learns-immunity" + (fair ? "" : "-open"),
                    fair ? "Under fair information an AI dragon learns from one breath that fire does not harm its foe" : "Under open information it knows that and breathes none", "batch 17 step 20b", "R22", "MM p.69")
                .Information(fair ? InformationMode.Fair : InformationMode.Open)
                .MaxRounds(7)
                .Npc("dragon", "dragon_red_young", 14, 4, Control.Ai)
                .Tweak("dragon", c => { Sturdy(c); c.Stats.IsSingleActionsOnly = true; MonsterAbilityScenarios.SpendSpellsAboveZero(c); })
                .Pc("hero", Fighter("Hero", 5), 10, 4, Control.Idle)
                .Tweak("hero", c => { Sturdy(c); c.Stats.AddDamageImmunity(DamageType.Fire); })
                .Initiative("dragon", "hero")
                .Expect("The dragon's turns are AI turns", Expect.Controller("dragon", "ai"))
                .Expect(fair ? "One breath, in round 1" : "No breath", v =>
                {
                    List<TraceEvent> breaths = v.Log(@"unleashes a \d+-ft (cone|line) of");
                    return breaths.Count == (fair ? 1 : 0) && breaths.TrueForAll(e => e.Round == 1)
                        ? ExpectResult.Pass(breaths.Count + " breath(s)") : ExpectResult.Fail(breaths.Count + " breath(s), in rounds " + string.Join(", ", breaths.Select(e => e.Round)));
                })
                .Expect("It attacks the hero instead", Expect.Count("attack", e => e.Str("attacker") == "dragon" && e.Round >= 2, 3, 99))
                .Build();
        }

        /// <summary>
        /// An AI-run wizard with two Fireballs and nothing else meets an orc that fire does not harm, which does not show. It casts one, sees
        /// the flames do nothing, and keeps the other.
        /// </summary>
        private static ScenarioDef FireballImmuneOnce(bool fair)
        {
            return Squares("rules/fs-ai-fireball-immune-once" + (fair ? "" : "-open"),
                    fair ? "Under fair information an AI wizard learns from one lost Fireball that fire does not harm its foe" : "Under open information it knows that and casts none", "batch 17 step 20", "AI-011", "R22")
                .Information(fair ? InformationMode.Fair : InformationMode.Open)
                .MaxRounds(3)
                .Pc("wizard", ActorSource.Stats(() => NpcCasterScenarios.SwarmWizard("Fire Wizard", 5)), 3, 10, Control.Ai)
                .Tweak("wizard", c =>
                {
                    CastPipelineScenarios.AddWizardSlot(c, 3, SpellNames.FIREBALL);
                    CastPipelineScenarios.AddWizardSlot(c, 3, SpellNames.FIREBALL);
                    CastPipelineScenarios.SpendAllBut(c, SpellNames.FIREBALL, SpellNames.FIREBALL);
                    Sturdy(c);
                })
                .Npc("orc", "orc_warrior", 14, 10, Control.Scripted)
                .Tweak("orc", c => { Sturdy(c); c.Stats.DamageImmunities.Add(DamageType.Fire); })
                .Initiative("wizard", "orc")
                .Turn("orc", 1, Step.Pass()).Turn("orc", 2, Step.Pass()).Turn("orc", 3, Step.Pass())
                .Expect("The wizard's turns are AI turns", Expect.Controller("wizard", "ai"))
                .Expect(fair ? "One Fireball, in round 1" : "No Fireball", fair
                    ? Expect.All(Expect.Count("cast", e => e.Str("by") == "wizard", 1, 1), Expect.Count("cast", e => e.Str("by") == "wizard" && e.Round == 1 && e.Str("spell") == SpellNames.FIREBALL, 1, 1))
                    : Expect.Count("cast", e => e.Str("by") == "wizard", 0, 0))
                .Build();
        }

        /// <summary>
        /// An AI-run wizard with one Fireball and nothing else sees two orcs, of which one vanishes at (14, 5) and walks round the other to
        /// (14, 15) before the wizard's turn. No burst takes both places. Under fair information the Fireball takes the orc in view and the
        /// square where the wizard saw the other last, where nobody is; under open information it takes both orcs (PHB p.175: the point of origin needs line of effect, not a target in view).
        /// </summary>
        private static ScenarioDef BurstAtBelievedSquare(bool fair)
        {
            return Squares("rules/fs-ai-burst-at-believed-square" + (fair ? "" : "-open"),
                    fair ? "Under fair information an AI wizard's Fireball goes to where it last saw its foe" : "Under open information it goes to where the unseen foe is", "batch 17 step 21", "PHB p.175")
                .Information(fair ? InformationMode.Fair : InformationMode.Open)
                .MaxRounds(1)
                .Npc("orc", "orc_warrior", 14, 5, Control.Scripted)
                .Tweak("orc", Sturdy)
                .Npc("mark", "orc_warrior", 14, 10, Control.Idle)
                .Tweak("mark", Sturdy)
                .Pc("wizard", ActorSource.Stats(() => NpcCasterScenarios.SwarmWizard("Fire Wizard", 5)), 3, 10, Control.Ai)
                .Tweak("wizard", c =>
                {
                    CastPipelineScenarios.AddWizardSlot(c, 3, SpellNames.FIREBALL);
                    CastPipelineScenarios.SpendAllBut(c, SpellNames.FIREBALL);
                    Sturdy(c);
                })
                .Initiative("orc", "wizard", "mark")
                .Turn("orc", 1, Vanishes("orc").Concat(new[] { Step.Move(15, 10), Step.Move(14, 15) }).ToArray())
                .Expect("The wizard's turn is an AI turn", Expect.Controller("wizard", "ai"))
                .Expect("It casts its Fireball", Expect.Count("cast", e => e.Str("by") == "wizard" && e.Str("spell") == SpellNames.FIREBALL, 1, 1))
                .Expect("It burns the orc in view", Expect.Count("hp", e => e.Str("actor") == "mark", 1, 1))
                .Expect(fair ? "and not the one that walked off" : "and the other", Expect.Count("hp", e => e.Str("actor") == "orc", fair ? 0 : 1, fair ? 0 : 1))
                .Build();
        }

        /// <summary>
        /// The mage of rules/cb-ready-counterspell-ai under fair information, with a Fireball that its
        /// profile would not spend on one foe. It saw the hero cast his and readies a counterspell against the next. When he has done
        /// nothing yet he is a man in a robe, and it readies none, but does once he has cast.
        /// </summary>
        private static ScenarioDef CounterspellAfterCast(bool cast)
        {
            return Squares("rules/fs-ai-counterspell-" + (cast ? "after" : "before") + "-cast",
                    cast ? "Under fair information an AI mage readies a counterspell against a caster it saw cast" : "And none against one that has cast nothing yet", "batch 17 step 20", "PHB p.170")
                .Information(InformationMode.Fair)
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => CastPipelineScenarios.Wizard("Hero", 9)), 5, 10, Control.Scripted)
                .Tweak("hero", c => { Sturdy(c); Only(c, 3, SpellNames.FIREBALL); CastPipelineScenarios.AddWizardSlot(c, 3, SpellNames.FIREBALL); })
                .Npc("mage", "neutral_mage_test", 12, 10, Control.Ai)
                .Tweak("mage", c =>
                {
                    Sturdy(c);
                    foreach (SpellSlot slot in c.Spellcasting.SpellSlots)
                        if (slot != null)
                            slot.PreparedSpell = null;
                    CastPipelineScenarios.AddWizardSlot(c, 3, SpellNames.FIREBALL);
                    CombatBasicsScenarios.GiveSpellcraft(c, 10);
                })
                .Initiative("hero", "mage")
                .Force(20, 20, "Counterspell Spellcraft check", -1)
                .Turn("hero", 1, cast ? Step.Cast(SpellNames.FIREBALL, "mage") : Step.Pass(), Step.EndTurn())
                .Turn("hero", 2, Notes("readied", ctx => Note(ctx, "readied", ctx.Get("mage").ReadiedAction?.Kind.ToString())), Step.Cast(SpellNames.FIREBALL, "mage"), Step.EndTurn())
                .Expect("The mage's turns are AI turns", Expect.Controller("mage", "ai"))
                .Expect(cast ? "It readies a counterspell, which stops his second" : "It readies none in round 1, and one in round 2, after his Fireball", cast
                    ? Expect.All(Fact("readied", "Counterspell"), LogCount("readied counterspell triggers", 1))
                    : Expect.All(Fact("readied", ""), LogCount("readies an action: counterspell", 1)))
                .Build();
        }

        private static Func<TraceView, ExpectResult> EndsMoveAt(string who, int round, string what, Func<Vector2Int, bool> there) => v =>
        {
            TraceEvent move = v.Moves(who, round).LastOrDefault();
            if (move == null)
                return ExpectResult.Fail("no move in round " + round);
            Vector2Int to = move.Get("to") is Vector2Int cell ? cell : new Vector2Int(-1, -1);
            return there(to) ? ExpectResult.Pass(to + ": " + what, move.Seq) : ExpectResult.Fail(to + " is not " + what, move.Seq);
        };

        /// <summary>A fighter vanishes 30 ft. from a dull AI-run orc and walks off. The orc goes to where it saw him last, not to where he is.</summary>
        private static ScenarioDef GoesToLastSquare()
        {
            return Squares("rules/fs-ai-goes-to-last-square", "Under fair information an AI creature goes where it last saw its foe", "batch 17 step 18", "AI-051")
                .Information(InformationMode.Fair)
                .MaxRounds(1)
                .Pc("sneak", Fighter("Sneak", 5), 5, 10, Control.Scripted)
                .Tweak("sneak", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Npc("orc", "orc_warrior", 12, 10, Control.Ai)
                .Tweak("orc", Dull)
                .Initiative("sneak", "orc")
                .Turn("sneak", 1, Vanishes("sneak").Concat(new[] { Step.Move(7, 15) }).ToArray())
                .Expect("The orc's turn is an AI turn", Expect.Controller("orc", "ai"))
                .Expect("It walks to the square beside the one it remembers", EndsMoveAt("orc", 1, "beside (5, 10)", q => SquareGridUtils.GetChebyshevDistance(q, new Vector2Int(5, 10)) <= 1))
                .Build();
        }

        /// <summary>
        /// A dull AI-run orc walks up to a fighter who has vanished and stands where he stood, an ally of the orc beside him. Under open
        /// information it takes the square that flanks him; under fair information it does not count on flanking whom it cannot see.
        /// </summary>
        private static ScenarioDef FlankOnUnseen(bool fair)
        {
            return Squares(fair ? "rules/fs-ai-no-flank-on-unseen" : "rules/fs-ai-no-flank-on-unseen-open",
                    fair ? "Under fair information an AI creature takes no flanking square against an unseen foe" : "Under open information it does", "batch 17 step 18", "AI-051")
                .Information(fair ? InformationMode.Fair : InformationMode.Open)
                .MaxRounds(1)
                .Pc("sneak", Fighter("Sneak", 5), 10, 10, Control.Scripted)
                .Tweak("sneak", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Npc("friend", "orc_warrior", 9, 10, Control.Idle)
                .Tweak("friend", Dull)
                .Npc("orc", "orc_warrior", 10, 4, Control.Ai)
                .Tweak("orc", Dull)
                .Initiative("sneak", "orc", "friend")
                .Force(20, 5, null, -1)
                .Turn("sneak", 1, Vanishes("sneak"))
                .Expect("The orc's turn is an AI turn", Expect.Controller("orc", "ai"))
                .Expect("It walks up to him", EndsMoveAt("orc", 1, "beside him", q => SquareGridUtils.GetChebyshevDistance(q, new Vector2Int(10, 10)) == 1))
                .Expect(fair ? "from the near side" : "and flanks him", v => v.Attacks("orc", "sneak", false, 1).FirstOrDefault() is TraceEvent a
                    ? (a.Bool("flank") == !fair ? ExpectResult.Pass("flank " + a.Bool("flank"), a.Seq) : ExpectResult.Fail("flank " + a.Bool("flank"), a.Seq)) : ExpectResult.Fail("no attack"))
                .Build();
        }

        /// <summary>
        /// A dull AI-run orc makes for a fighter far off, past a second one that nobody has noticed. Under open information it goes round
        /// him; under fair information it walks past him and draws his attack of opportunity.
        /// </summary>
        private static ScenarioDef WalksPastUnseen(bool fair)
        {
            return Squares(fair ? "rules/fs-ai-walks-past-unseen" : "rules/fs-ai-walks-past-unseen-open",
                    fair ? "Under fair information an unnoticed foe strikes at the AI creature that walks past it" : "Under open information the AI creature goes round it", "batch 17 step 18", "AI-051", "PHB p.137")
                .Information(fair ? InformationMode.Fair : InformationMode.Open)
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero", 5), 18, 10, Control.Idle)
                .Tweak("hero", Sturdy)
                .Pc("sneak", Fighter("Sneak", 5), 5, 10, Control.Idle)
                .Tweak("sneak", Invisible)
                .Npc("orc", "orc_warrior", 3, 10, Control.Ai)
                .Tweak("orc", Dull)
                .Initiative("sneak", "orc", "hero") // no longer flat-footed when the orc walks
                .Force(20, 5, null, -1)
                .Expect("The orc's turn is an AI turn", Expect.Controller("orc", "ai"))
                .Expect("It walks", v => v.Moves("orc", 1).Count > 0 ? ExpectResult.Pass("moved") : ExpectResult.Fail("no move"))
                .Expect(fair ? "The unnoticed fighter strikes at it" : "Nobody strikes at it", v => (v.AoOs("sneak", "orc").Count > 0) == fair
                    ? ExpectResult.Pass(v.AoOs("sneak", "orc").Count + " attack(s)") : ExpectResult.Fail(v.AoOs("sneak", "orc").Count + " attack(s) of opportunity"))
                .Build();
        }

        /// <summary>
        /// A dull, fast AI-run orc with Spring Attack strikes at an entangled fighter and goes where he cannot follow. An unnoticed one stands
        /// in the way: under open information its legs go round his reach (PHB p.100: only the target may not strike), under fair they do not.
        /// </summary>
        private static ScenarioDef SpringsPastUnseen(bool fair)
        {
            return Squares(fair ? "rules/fs-ai-spring-attack-past-unseen" : "rules/fs-ai-spring-attack-past-unseen-open",
                    fair ? "Under fair information an unnoticed foe strikes at the AI creature that Spring Attacks past it" : "Under open information the AI creature's Spring Attack goes round it", "batch 17 step 18", "AI-051", "PHB p.100")
                .Information(fair ? InformationMode.Fair : InformationMode.Open)
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero", 5), 6, 10, Control.Idle)
                .Tweak("hero", c => { Sturdy(c); RulesScenarios.StripArmor(c); c.ApplyCondition(CombatConditionType.Entangled, 10, "Net"); })
                .Pc("sneak", Fighter("Sneak", 5), 9, 10, Control.Idle)
                .Tweak("sneak", Invisible)
                .Npc("orc", "orc_warrior", 12, 10, Control.Ai)
                .Tweak("orc", c =>
                {
                    Dull(c);
                    c.Stats.BaseSpeed = 12;
                    c.Stats.DEX = 13;
                    c.Stats.BaseAttackBonusOverride = 4;
                    foreach (string feat in new[] { "Dodge", "Mobility", "Spring Attack" })
                        c.Stats.AddFeat(feat);
                })
                .Initiative("sneak", "orc", "hero")
                .Force(20, 5, null, -1)
                .Expect("The orc's turn is an AI turn", Expect.Controller("orc", "ai"))
                .Expect("It strikes on the way and moves on", v => v.Attacks("orc", "hero", false, 1).FirstOrDefault() is TraceEvent blow
                    && v.Moves("orc", 1).Any(m => m.Seq < blow.Seq) && v.Moves("orc", 1).Any(m => m.Seq > blow.Seq) ? ExpectResult.Pass("moved, struck, moved", blow.Seq) : ExpectResult.Fail("no Spring Attack"))
                .Expect(fair ? "The unnoticed fighter strikes at it" : "Nobody strikes at it", v => (v.AoOs("sneak", "orc").Count > 0) == fair
                    ? ExpectResult.Pass(v.AoOs("sneak", "orc").Count + " attack(s)") : ExpectResult.Fail(v.AoOs("sneak", "orc").Count + " attack(s) of opportunity"))
                .Build();
        }

        private static Func<TraceView, ExpectResult> Strikes(int round, string whom) => Expect.All(
            Expect.Count("attack", e => e.Str("attacker") == "hero" && e.Round == round && e.Str("target") == whom, 1),
            Expect.None("attack", e => e.Str("attacker") == "hero" && e.Round == round && e.Str("target") != whom));

        /// <summary>
        /// An AI-run fighter between two wounded orcs. Both are bloodied; one has lost a tenth of its hit points and the other most of them.
        /// Under open information it goes for the one that is nearly down; under fair information they look alike (PHB p.145, R16), and it
        /// takes the first.
        /// </summary>
        private static ScenarioDef PicksWithoutHitPoints(bool fair)
        {
            return Squares(fair ? "rules/fs-ai-picks-without-hp" : "rules/fs-ai-picks-without-hp-open",
                    fair ? "Under fair information an AI creature does not know which of two wounded foes is nearer to its end" : "Under open information it does", "batch 17 step 19", "R16", "PHB p.145")
                .Information(fair ? InformationMode.Fair : InformationMode.Open)
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Ai)
                .Npc("fresh", "orc_warrior", 9, 10, Control.Idle)
                .Tweak("fresh", c => { Dull(c); c.Stats.CurrentHP -= c.Stats.TotalMaxHP / 10; })
                .Npc("spent", "orc_warrior", 11, 10, Control.Idle)
                .Tweak("spent", c => { Dull(c); c.Stats.CurrentHP = c.Stats.TotalMaxHP / 5; })
                .Initiative("hero", "fresh", "spent")
                .Force(20, 5, null, -1)
                .Expect("The hero's turn is an AI turn", Expect.Controller("hero", "ai"))
                .Expect(fair ? "It takes the first" : "It takes the one that is nearly down", Strikes(1, fair ? "fresh" : "spent"))
                .Build();
        }

        /// <summary>
        /// A rat swarm near a bat swarm, immune to weapon damage, and a fighter farther off. Under fair information it goes over the bats,
        /// its attack does nothing to them (MM p.316), and in round 2 it goes for the fighter. Under open information it never settles on
        /// the bats: rules/swarm-skips-immune-prey.
        /// </summary>
        private static ScenarioDef SwarmLearnsPrey()
        {
            return Squares("rules/fs-ai-swarm-learns-prey", "Under fair information a swarm learns by trying that its attack cannot harm a creature", "batch 17 step 19", "MM p.316")
                .Information(InformationMode.Fair)
                .MaxRounds(2)
                .Pc("foe", Fighter("Foe"), 13, 10, Control.Idle)
                .Tweak("foe", Sturdy)
                .Npc("bats", "bat_swarm", 8, 6, Control.Idle, CharacterTeam.Player)
                .Tweak("bats", Sturdy)
                .Npc("swarm", "rat_swarm", 7, 10, Control.Ai)
                .Tweak("swarm", Sturdy)
                .Initiative("swarm", "foe", "bats")
                .Expect("The swarm's turns are AI turns", Expect.Controller("swarm", "ai"))
                .Expect("It harms the fighter in round 2, nobody before", v =>
                {
                    List<TraceEvent> harm = v.Log("swarm damage: ");
                    return harm.Count == 1 && harm[0].Round == 2 && harm[0].Str("text").Contains("damage to Foe") ? ExpectResult.Pass("round 2", harm[0].Seq)
                        : ExpectResult.Fail(harm.Count + " line(s), the first in round " + (harm.Count > 0 ? harm[0].Round : 0));
                })
                .Build();
        }

        /// <summary>
        /// An AI-run fighter between two orcs that look alike, one of them with a hide of 20 points that does not show. Under open information
        /// it never strikes at that one; under fair information it does, misses with an 18 on the die, and turns to the other.
        /// </summary>
        private static ScenarioDef LearnsArmorClass(bool fair)
        {
            return Squares(fair ? "rules/fs-ai-learns-ac" : "rules/fs-ai-learns-ac-open",
                    fair ? "Under fair information an AI creature learns from a miss that a foe is hard to hit" : "Under open information it knows that before", "batch 17 step 19", "DC7")
                .Information(fair ? InformationMode.Fair : InformationMode.Open)
                .MaxRounds(2)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Ai)
                .Profile("hero", () => null) // the default choice of a target weighs the armor class (AIService.GetTargetPriority)
                .Npc("tough", "orc_warrior", 9, 10, Control.Idle)
                .Tweak("tough", c => { Dull(c); c.Stats.NaturalArmorBonus += 20; })
                .Npc("soft", "orc_warrior", 11, 10, Control.Idle)
                .Tweak("soft", Dull)
                .Initiative("hero", "tough", "soft")
                .Force(20, 18, null, -1)
                .Expect("The hero's turns are AI turns", Expect.Controller("hero", "ai"))
                .Expect(fair ? "Round 1: the hard one, and it misses" : "Round 1: the soft one", fair
                    ? Expect.All(Strikes(1, "tough"), Expect.None("attack", e => e.Str("attacker") == "hero" && e.Round == 1 && e.Bool("hit"))) : Strikes(1, "soft"))
                .Expect("Round 2: the soft one", Strikes(2, "soft"))
                .Build();
        }

        /// <summary>
        /// A dull creature readies a blow for an enemy that comes within reach. An invisible one steps up to it and sets nothing off, one
        /// in plain view then does.
        /// </summary>
        private static ScenarioDef ReadyIgnoresUnseen(bool ui)
        {
            ScenarioBuilder b = Squares(ui ? "rules/fs-ready-ignores-unseen-mover-ui" : "rules/fs-ready-ignores-unseen-mover-ai",
                    (ui ? "A Ui creature's" : "An NPC's") + " readied blow answers no foe it does not notice (PHB p.160)", "DR31", "CMB-347").MaxRounds(1);
            var ready = new[] { Step.Ready(global::ReadyTrigger.EnemyEntersThreatenedSquare, global::ReadiedActionKind.Attack), Step.EndTurn() };
            if (ui)
                b.Pc("guard", Fighter("Guard", 5), 10, 10, Control.Ui).Npc("sneak", "goblin_warrior", 13, 10, Control.Scripted).Npc("second", "goblin_warrior", 10, 14, Control.Scripted);
            else
                b.Npc("guard", "orc_warrior", 10, 10, Control.Scripted).Pc("sneak", Fighter("Sneak", 5), 13, 10, Control.Scripted).Pc("second", Fighter("Second", 5), 10, 14, Control.Scripted);
            return b.Tweak("guard", c => { Dull(c); if (ui) RulesScenarios.StripOffHand(c); }).Tweak("sneak", Invisible).Tweak("second", Sturdy)
                .Initiative("guard", "sneak", "second")
                .Force(20, 18, null, -1)
                .Turn("guard", 1, ready)
                .Turn("sneak", 1, Step.Move(11, 10), Notes("beside it", ctx =>
                {
                    NoteKnown(ctx, "known", "guard", "sneak");
                    Note(ctx, "readied", ctx.Get("guard").ReadiedAction != null);
                }))
                .Turn("second", 1, Step.Move(10, 11), Notes("then", ctx => Note(ctx, "after", ctx.Get("guard").ReadiedAction != null)))
                .Expect("The unnoticed foe sets nothing off", Expect.All(Fact("known", "nothing"), Fact("readied", true), Expect.None("attack", e => e.Str("attacker") == "guard" && e.Str("target") == "sneak")))
                .Expect("The second does", Expect.All(Fact("after", false), LogCount("readied action triggers", 1), Expect.Count("attack", e => e.Str("attacker") == "guard" && e.Str("target") == "second" && !e.Bool("aoo"), 1, 1)))
                .Build();
        }

        /// <summary>
        /// A Ui wizard readies a counterspell against an invisible mage, which casts magic missile at it. The player is asked nothing, the
        /// missiles land, and the counterspell stays readied.
        /// </summary>
        private static ScenarioDef CounterspellNeedsSightUi()
        {
            return Rules("rules/fs-counterspell-needs-sight-ui", "A readied counterspell needs a caster its counterspeller sees (PHB p.170, p.175)", "batch 17 step 8", "DR31", "SPL-171", "PHB p.175")
                .Information(InformationMode.Open) // under fair information the Ready list does not offer a mage nobody has noticed (step 22, PartyViewTests)
                .MaxRounds(1)
                .Pc("hero", Wizard("Hero"), 5, 10, Control.Ui)
                .Tweak("hero", c => { Sturdy(c); Only(c, 1, SpellNames.MAGIC_MISSILE); CombatBasicsScenarios.GiveSpellcraft(c, 6); })
                .Npc("hidden", "neutral_mage_test", 12, 10, Control.Scripted)
                .Tweak("hidden", c => { Sturdy(c); AddSpell(c, SpellNames.INVISIBILITY); CastPipelineScenarios.AddWizardSlot(c, 1, SpellNames.MAGIC_MISSILE); CastPipelineScenarios.AddWizardSlot(c, 1, SpellNames.MAGIC_MISSILE); c.ApplyInvisibilityEffect(10, c, isMoving: false); })
                .Initiative("hero", "hidden")
                .Force(20, 20, "Counterspell Spellcraft check", -1)
                .Turn("hero", 1, Step.Ready(global::ReadyTrigger.CreatureCasts, global::ReadiedActionKind.Counterspell, "hidden"), Step.EndTurn())
                .Turn("hidden", 1, Notes("before", ctx => { NoteView(ctx, "view", "hero", "hidden"); Note(ctx, "readied", ctx.Get("hero").ReadiedAction != null); }),
                    Step.Cast(SpellNames.MAGIC_MISSILE, "hero"),
                    Notes("after", ctx => { NoteView(ctx, "then", "hero", "hidden"); Note(ctx, "still", ctx.Get("hero").ReadiedAction != null); }))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The mage is unseen as it casts, and seen once it has attacked", Expect.All(Fact("view", "unseen 50/50"), Fact("readied", true), Fact("then", "seen 0/0")))
                .Expect("Nobody is asked, nothing is countered, the counterspell stays readied", Expect.All(LogCount("readied action can trigger|readied counterspell triggers", 0), Fact("still", true),
                    Casts("hidden", SpellNames.MAGIC_MISSILE, "hero", 1)))
                .Build();
        }

        /// <summary>
        /// The mage of rules/cb-ready-counterspell-ai, which readies a counterspell against a wizard in view, faces an invisible one: it
        /// readies none.
        /// </summary>
        private static ScenarioDef CounterspellNeedsSightAi()
        {
            return Rules("rules/fs-counterspell-needs-sight-ai", "An AI mage readies no counterspell against a caster it does not see (PHB p.170, p.175)", "batch 17 step 8", "DR31", "SPL-171", "SPL-047")
                .Information(InformationMode.Open) // under fair information it must have seen the hero cast first: rules/fs-ai-counterspell-after-cast
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => CastPipelineScenarios.Wizard("Hero", 9)), 5, 10, Control.Scripted)
                .Tweak("hero", c => { Only(c, 1, SpellNames.MAGIC_MISSILE); Invisible(c); })
                .Npc("mage", "neutral_mage_test", 12, 10, Control.Ai)
                .Tweak("mage", c =>
                {
                    Sturdy(c);
                    foreach (SpellSlot slot in c.Spellcasting.SpellSlots)
                        if (slot != null)
                            slot.PreparedSpell = null;
                    CastPipelineScenarios.AddWizardSlot(c, 1, SpellNames.MAGIC_MISSILE);
                    CombatBasicsScenarios.GiveSpellcraft(c, 10);
                })
                .Initiative("mage", "hero")
                .Turn("hero", 1, Notes("unseen", ctx => { NoteView(ctx, "r1", "mage", "hero"); Note(ctx, "readied r1", ctx.Get("mage").ReadiedAction != null); ctx.Get("hero").ForceEndInvisibility("fixture"); }), Step.Pass())
                .Turn("hero", 2, Notes("in view", ctx => { NoteView(ctx, "r2", "mage", "hero"); Note(ctx, "readied r2", ctx.Get("mage").ReadiedAction?.Kind.ToString()); }), Step.Pass())
                .Expect("The mage's turns are AI turns", Expect.Controller("mage", "ai"))
                .Expect("Unseen caster: it readies nothing", Expect.All(Fact("r1", "unseen 50/50"), Fact("readied r1", false)))
                .Expect("In view it does", Expect.All(Fact("r2", "seen 0/0"), Fact("readied r2", "Counterspell")))
                .Build();
        }

        /// <summary>
        /// A mage in plain view casts a silent and stilled magic missile. Its counterspeller has magic missile too, but no words and no
        /// gestures tell it which spell it is: it rolls no Spellcraft check and counters with dispel magic.
        /// </summary>
        private static ScenarioDef CounterspellNeedsComponents()
        {
            var quiet = new MetamagicData();
            quiet.Toggle(MetamagicFeatId.SilentSpell);
            quiet.Toggle(MetamagicFeatId.StillSpell);
            return Rules("rules/fs-counterspell-needs-components", "A silent, stilled spell cannot be identified; only dispel magic counters it (PHB p.82, p.171)", "batch 17 step 8", "DR31", "PHB p.82", "PHB p.171")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => CastPipelineScenarios.Sorcerer("Hero", 6, "Silent Spell", "Still Spell")), 5, 10, Control.Scripted)
                .Tweak("hero", c => { Sturdy(c); CastPipelineScenarios.KnowsMagicMissile(c); })
                .Npc("mage", "neutral_mage_test", 12, 10, Control.Scripted)
                .Tweak("mage", c =>
                {
                    Sturdy(c);
                    CastPipelineScenarios.AddWizardSlot(c, 1, SpellNames.MAGIC_MISSILE);
                    CastPipelineScenarios.AddWizardSlot(c, 3, SpellNames.DISPEL_MAGIC);
                    CombatBasicsScenarios.GiveSpellcraft(c, 20);
                })
                .Initiative("mage", "hero")
                .Force(20, 20, null, -1)
                .Turn("mage", 1, Step.Ready(global::ReadyTrigger.CreatureCasts, global::ReadiedActionKind.Counterspell, "hero"), Step.EndTurn())
                .Turn("hero", 1, Step.Cast(SpellNames.MAGIC_MISSILE, "mage", quiet), Notes("after", ctx => NoteView(ctx, "view", "mage", "hero")))
                .Expect("The mage sees the caster", Fact("view", "seen 0/0"))
                .Expect("It cannot identify the spell and rolls nothing for it", Expect.All(LogCount("hears no words and sees no gestures", 1), LogCount("identifies Magic Missile", 0), Rolls("Counterspell Spellcraft check", 1, 0)))
                .Expect("Dispel magic counters it", Expect.All(LogCount("readied counterspell triggers", 1), LogCount("with Dispel Magic", 1)))
                .Build();
        }

        /// <summary>
        /// A dull fighter with three orcs beside it: one in view, one invisible whose square it knows, one invisible that it has not noticed. Its
        /// Whirlwind Attack strikes the first two, the second past its 50% on a d% of 60.
        /// </summary>
        private static ScenarioDef WhirlwindSkipsUnnoticed()
        {
            return Squares("rules/fs-whirlwind-skips-unnoticed", "A Whirlwind Attack strikes the foes its attacker sees or has pinpointed (PHB p.102)", "DR32", "PHB p.102")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => CombatBasicsScenarios.WhirlwindFighter("Hero")), 10, 10, Control.Ui)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); RulesScenarios.StripArmor(c); Dull(c); })
                .Npc("plain", "orc_warrior", 11, 10, Control.Scripted)
                .Tweak("plain", Sturdy)
                .Npc("known", "orc_warrior", 9, 10, Control.Scripted)
                .Tweak("known", Invisible)
                .Npc("unknown", "orc_warrior", 10, 11, Control.Scripted)
                .Tweak("unknown", Invisible)
                .Initiative("plain", "known", "unknown", "hero")
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("plain", 1, Step.Pass()).Turn("known", 1, Step.Pass()).Turn("unknown", 1, Step.Pass())
                .Turn("hero", 1, Notes("knows one", ctx =>
                {
                    LastKnownPositionTracker.Ensure(ctx.Get("hero")).Pinpoint(ctx.Get("known"));
                    NoteKnown(ctx, "one", "hero", "known");
                    NoteKnown(ctx, "other", "hero", "unknown");
                }), Step.WhirlwindAttack())
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("One is pinpointed, one unnoticed", Expect.All(Fact("one", "square"), Fact("other", "nothing")))
                .Expect("It attacks the foe in view and the pinpointed one, once each", Expect.All(HitsPlainly("hero", "plain"),
                    Expect.Count("attack", e => e.Str("attacker") == "hero" && e.Str("target") == "known" && e.Bool("hit") && e.Str("square") == "the square (9, 10)", 1, 1),
                    Expect.Count("attack", e => e.Str("attacker") == "hero", 2, 2)))
                .Build();
        }

        /// <summary>
        /// A dull fighter has pinpointed an unseen goblin at (11, 11), which slips along to (10, 11), still in his reach. His attack of
        /// opportunity drops another goblin, and his Cleave goes to (11, 11), where nobody is.
        /// </summary>
        private static ScenarioDef CleaveAtSquare()
        {
            return Squares("rules/fs-cleave-at-square", "A Cleave at a pinpointed foe goes to the square it was in, whoever is there now (PHB p.92, DMG p.295)", "DR10", "DR11", "PHB p.92")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 6, "Cleave")), 10, 10, Control.Ui)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Dull(c); })
                .Npc("sneak", "goblin_warrior", 11, 11, Control.Scripted)
                .Tweak("sneak", c => { Invisible(c); c.Stats.CharacterName = "Sneaking Goblin"; })
                .Npc("runner", "goblin_warrior", 11, 10, Control.Scripted)
                .Tweak("runner", c => { c.Stats.CurrentHP = 1; c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Initiative("hero", "sneak", "runner")
                .Force(20, 18, null, -1)
                .Force(8, 8, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("hero", 1, Notes("feels it", ctx =>
                {
                    LastKnownPositionTracker.Ensure(ctx.Get("hero")).Pinpoint(ctx.Get("sneak"));
                    NoteKnown(ctx, "at first", "hero", "sneak");
                }), Step.Pass())
                .Turn("sneak", 1, Step.Move(10, 11), Notes("slipped", ctx => { NoteKnown(ctx, "later", "hero", "sneak"); NoteView(ctx, "view", "hero", "sneak"); }))
                .Turn("runner", 1, Step.Move(15, 10))
                .Expect("The goblin is pinpointed, and still is once it has slipped along", Expect.All(Fact("at first", "square"), Fact("later", "square"), Fact("view", "unseen 50/50")))
                .Expect("The attack of opportunity drops the runner", Expect.Count("attack", e => e.Str("attacker") == "hero" && e.Str("target") == "runner" && e.Bool("hit"), 1, 1))
                .Expect("The Cleave goes to the square, and finds nobody", Expect.All(
                    Expect.Count("attack", e => e.Str("attacker") == "hero" && e.Str("square") == "the square (11, 11)" && e.Bool("empty") && !e.Bool("hit"), 1, 1),
                    Expect.Count("attack", e => e.Str("attacker") == "hero", 2, 2)))
                .Expect("The log names the square and no foe", Expect.All(LogCount("Cleave! .*strikes at the square \\(11, 11\\)", 1),
                    LogCount("attacks the square \\(11, 11\\) with [^:]+: miss\\.", 1), LogCount("(strikes|attacks|hits) Sneaking Goblin", 0)))
                .Build();
        }

        /// <summary>Presses <paramref name="button"/> for its highlight and prompt, notes them, and cancels.</summary>
        private static void Peek(ScenarioContext ctx, Action<GameManager> button, Action<GameManager, string> look)
        {
            button(ctx.Gm);
            look(ctx.Gm, ctx.Gm.CombatUI.TurnIndicatorText != null ? ctx.Gm.CombatUI.TurnIndicatorText.text : "");
            ctx.Gm.Harness_CancelToActionChoices();
        }

        /// <summary>How the acting player's Attack button marks the square <paramref name="key"/> stands in.</summary>
        private static HighlightType MarkOn(ScenarioContext ctx, string key)
        {
            HighlightType mark = HighlightType.None;
            Peek(ctx, gm => gm.OnAttackButtonPressed(), (gm, text) => mark = gm.Grid.GetCell(ctx.Get(key).GridPosition).Highlight);
            return mark;
        }

        // ── Step 22: what the player is offered ─────────────────────────

        /// <summary>
        /// A dull fighter between two goblins, one of which nobody has noticed, walks off. The warning names the goblin he sees (under open
        /// information both), and both strike.
        /// </summary>
        private static ScenarioDef WarningNamesKnownUi(bool fair)
        {
            return Squares("rules/fs-warning-names-known" + (fair ? "" : "-open") + "-ui",
                    fair ? "Under fair information the warning before a move names the threat the character sees, and an unknown one strikes too" : "Under open information the warning names both threats", "batch 17 step 22", "CMB-094", "PHB p.137")
                .Information(fair ? InformationMode.Fair : InformationMode.Open)
                .MaxRounds(1)
                .Npc("guard", "goblin_warrior", 4, 10, Control.Idle)
                .Tweak("guard", c => { Sturdy(c); c.Stats.CharacterName = "Guard Goblin"; })
                .Npc("sneak", "goblin_warrior", 5, 11, Control.Idle)
                .Tweak("sneak", c => { Invisible(c); c.Stats.CharacterName = "Sneak Goblin"; })
                .Pc("hero", Fighter("Hero", 5), 5, 10, Control.Ui)
                .Tweak("hero", Dull)
                .Initiative("guard", "sneak", "hero") // no longer flat-footed when he walks
                .Force(20, 5, null, -1)
                .Turn("hero", 1, Notes("warned of", ctx => Peek(ctx, gm => { gm.OnMoveButtonPressed(); gm.OnCellClicked(gm.Grid.GetCell(7, 8)); }, (gm, text) =>
                {
                    AoOProvokingActionInfo asked = gm.Harness_PendingAoO;
                    Note(ctx, "named", asked == null ? "nobody asked" : string.Join(", ", asked.ThreateningEnemies.Select(c => c.Stats.CharacterName)));
                    gm.Harness_AnswerAoO((int)AoOAnswer.Cancel);
                })), Step.Move(7, 8), Step.EndTurn())
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The warning names " + (fair ? "one" : "both"), Fact("named", fair ? "Guard Goblin" : "Guard Goblin, Sneak Goblin"))
                .Expect("Both strike", v => v.AoOs("guard", "hero").Count == 1 && v.AoOs("sneak", "hero").Count == 1
                    ? ExpectResult.Pass("one attack of opportunity each") : ExpectResult.Fail(v.AoOs("guard", "hero").Count + " by the guard, " + v.AoOs("sneak", "hero").Count + " by the sneak"))
                .Build();
        }

        /// <summary>
        /// The player's twin of rules/fs-ai-walks-past-unseen: a click on a square past a goblin nobody has noticed. Under open information the
        /// route goes round it; under fair information it goes past, nobody is asked, and the goblin strikes.
        /// </summary>
        private static ScenarioDef WalksPastUnseenUi(bool fair)
        {
            return Squares("rules/fs-walks-past-unseen" + (fair ? "" : "-open") + "-ui",
                    fair ? "Under fair information a player's route goes past an unnoticed foe with no warning, and it strikes" : "Under open information the player's route goes round it", "batch 17 step 22", "CMB-094", "GRID-001", "PHB p.137")
                .Information(fair ? InformationMode.Fair : InformationMode.Open)
                .MaxRounds(1)
                .Npc("sneak", "goblin_warrior", 5, 11, Control.Idle)
                .Tweak("sneak", Invisible)
                .Npc("far", "goblin_warrior", 18, 18, Control.Idle)
                .Tweak("far", Sturdy)
                .Pc("hero", Fighter("Hero", 5), 3, 10, Control.Ui)
                .Tweak("hero", c => { Dull(c); RulesScenarios.StripArmor(c); })
                .Initiative("sneak", "far", "hero")
                .Force(20, 5, null, -1)
                .Turn("hero", 1, Step.Move(8, 10), Step.EndTurn())
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("He gets there and nobody was asked", v => v.Of("step").FirstOrDefault(e => e.Str("actor") == "hero" && e.Str("kind") == "Move") is TraceEvent s
                    && s.Str("status") == "done" && !(s.Str("note") ?? "").Contains("AoO confirmation") ? ExpectResult.Pass("done", s.Seq) : ExpectResult.Fail("not done, or warned"))
                .Expect("He stands at (8, 10)", EndsMoveAt("hero", 1, "(8, 10)", q => q == new Vector2Int(8, 10)))
                .Expect(fair ? "The unnoticed goblin strikes at him" : "Nobody strikes at him", v => (v.AoOs("sneak", "hero").Count > 0) == fair
                    ? ExpectResult.Pass(v.AoOs("sneak", "hero").Count + " attack(s)") : ExpectResult.Fail(v.AoOs("sneak", "hero").Count + " attack(s) of opportunity"))
                .Build();
        }

        /// <summary>The same for the legs of the player's Spring Attack, the twin of rules/fs-ai-spring-attack-past-unseen.</summary>
        private static ScenarioDef SpringsPastUnseenUi(bool fair)
        {
            return Squares("rules/fs-spring-attack-past-unseen" + (fair ? "" : "-open") + "-ui",
                    fair ? "Under fair information a player's Spring Attack goes past an unnoticed foe with no warning, and it strikes" : "Under open information the player's Spring Attack goes round it", "batch 17 step 22", "CMB-094", "CMB-023", "PHB p.100")
                .Information(fair ? InformationMode.Fair : InformationMode.Open)
                .MaxRounds(1)
                .Npc("sneak", "goblin_warrior", 5, 11, Control.Idle)
                .Tweak("sneak", Invisible)
                .Npc("orc", "orc_warrior", 8, 10, Control.Idle)
                .Tweak("orc", Sturdy)
                .Pc("hero", ActorSource.Stats(() => CombatBasicsScenarios.SpringFighter("Hero")), 3, 10, Control.Ui)
                .Tweak("hero", c => { Dull(c); RulesScenarios.StripArmor(c); })
                .Initiative("sneak", "orc", "hero")
                .Force(20, 5, null, -1)
                .Turn("hero", 1, Step.SpringAttack("orc", 7, 10, 7, 9), Step.EndTurn())
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("He strikes and moves on, and nobody was asked", v => v.Of("step").FirstOrDefault(e => e.Str("actor") == "hero") is TraceEvent s
                    && s.Str("status") == "done" && !(s.Str("note") ?? "").Contains("AoO confirmation") && v.Attacks("hero", "orc", false, 1).Count == 1
                    ? ExpectResult.Pass("done", s.Seq) : ExpectResult.Fail("not done, or warned"))
                .Expect("He stands at (7, 9)", EndsMoveAt("hero", 1, "(7, 9)", q => q == new Vector2Int(7, 9)))
                .Expect(fair ? "The unnoticed goblin strikes at him" : "Nobody strikes at him", v => (v.AoOs("sneak", "hero").Count > 0) == fair && v.AoOs("orc", "hero").Count == 0
                    ? ExpectResult.Pass(v.AoOs("sneak", "hero").Count + " attack(s)") : ExpectResult.Fail(v.AoOs("sneak", "hero").Count + " by the goblin, " + v.AoOs("orc", "hero").Count + " by the orc"))
                .Build();
        }

        /// <summary>
        /// A Ui wizard's Fireball on an orc in view with an unnoticed one beside it. The unseen one is neither offered as a target nor
        /// coloured in the preview, and burns all the same (PHB p.176).
        /// </summary>
        private static ScenarioDef AreaTakesUnlistedUi(bool fair)
        {
            return Squares("rules/fs-area-takes-unlisted" + (fair ? "" : "-open") + "-ui",
                    fair ? "Under fair information a preview leaves an unseen creature out, and the area takes it in" : "Under open information the preview colours it", "batch 17 step 22", "CMB-094", "GRID-032", "PHB p.176")
                .Information(fair ? InformationMode.Fair : InformationMode.Open)
                .MaxRounds(1)
                .Pc("wizard", ActorSource.Stats(() => NpcCasterScenarios.SwarmWizard("Fire Wizard", 5)), 3, 10, Control.Ui)
                .Tweak("wizard", c =>
                {
                    CastPipelineScenarios.AddWizardSlot(c, 3, SpellNames.FIREBALL);
                    CastPipelineScenarios.SpendAllBut(c, SpellNames.FIREBALL);
                    Dull(c);
                })
                .Npc("orc", "orc_warrior", 14, 10, Control.Idle)
                .Tweak("orc", Sturdy)
                .Npc("hidden", "orc_warrior", 15, 10, Control.Idle)
                .Tweak("hidden", Invisible)
                .Initiative("wizard", "orc", "hidden")
                .Force(20, 5, null, -1)
                .Turn("wizard", 1, Notes("offered", ctx =>
                {
                    CharacterController w = ctx.Get("wizard");
                    HighlightType Colour(string who) => GameManager.AreaPreviewHighlight(w, ctx.Gm.Grid.GetCell(ctx.Get(who).GridPosition), AoETargetFilter.All, GameManager.KnownOccupantsFor(w));
                    Note(ctx, "orc", Colour("orc"));
                    Note(ctx, "hidden", Colour("hidden"));
                }), Step.Cast(SpellNames.FIREBALL, "orc"), Step.EndTurn())
                .Expect("The wizard's turn is a Ui turn", Expect.Controller("wizard", "ui"))
                .Expect("The orc's square is red, the hidden one's " + (fair ? "is not" : "too"), Expect.All(Fact("orc", HighlightType.AoETarget), Fact("hidden", fair ? HighlightType.AoEPreview : HighlightType.AoETarget)))
                .Expect("Both burn", Expect.All(Expect.Count("hp", e => e.Str("actor") == "orc", 1, 1), Expect.Count("hp", e => e.Str("actor") == "hidden", 1, 1)))
                .Build();
        }

        /// <summary>
        /// A Ui fighter delays after an unseen goblin that he has heard and that has died unseen since. The list still has the two unseen
        /// creatures, nothing refuses the pick, and he acts when the dead one's count has passed.
        /// </summary>
        private static ScenarioDef DelayAfterUnseenDeadUi()
        {
            return Squares("rules/fs-delay-after-unseen-dead-ui", "The Delay list does not tell that an unseen foe has died, and the delayer acts at its count (PHB p.160)", "batch 17 step 22", "CMB-347", "PHB p.160")
                .Information(InformationMode.Fair)
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero", 5), 5, 10, Control.Ui)
                .Tweak("hero", Dull)
                .Npc("orc", "orc_warrior", 8, 10, Control.Scripted)
                .Tweak("orc", c => { Sturdy(c); c.Stats.CharacterName = "Orc"; })
                .Npc("ghost", "goblin_warrior", 14, 10, Control.Idle)
                .Tweak("ghost", c => { Invisible(c); c.Stats.CharacterName = "Ghost"; })
                .Npc("lurker", "goblin_warrior", 14, 16, Control.Idle)
                .Tweak("lurker", c => { Invisible(c); c.Stats.CharacterName = "Lurker"; })
                .Initiative("hero", "orc", "ghost", "lurker")
                .Force(20, 5, null, -1)
                .Turn("hero", 1, Notes("the list", ctx =>
                {
                    CharacterController hero = ctx.Get("hero"), ghost = ctx.Get("ghost");
                    LastKnownPositionTracker.Ensure(hero).Pinpoint(ghost);
                    string List() => System.Text.RegularExpressions.Regex.Replace(string.Join("; ", ctx.Gm.DelayChoices(hero).Select(c => ctx.Gm.DelayLabel(hero, c))), "initiative \\d+", "initiative N");
                    Note(ctx, "alive", List());
                    ctx.Gm.DealDamage(ghost, 5000, DamagePackets.Spell("Scenario blast", DamageType.Untyped));
                    Note(ctx, "dead", ghost.Stats.IsDead);
                    Note(ctx, "then", List());
                }), Step.Delay("ghost"), Notes("acts", ctx => Note(ctx, "delayed", ctx.Gm.CurrentRound)), Step.Pass(), Step.EndTurn())
                .Turn("orc", 1, Step.Pass())
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The list has the orc and one unseen creature, and stays as it is when that one dies", Expect.All(Fact("dead", true),
                    Fact("alive", "Act after Orc (initiative N, this round); Act after Unseen creature (this round)"), Fact("then", "Act after Orc (initiative N, this round); Act after Unseen creature (this round)")))
                .Expect("The delay is taken", Expect.StepStatus("hero", 1, "Delay", 0, "done"))
                .Expect("He acts in round 1, after the orc", Expect.All(Fact("delayed", 1), v =>
                {
                    List<TraceEvent> turns = v.Of("turn_start").Where(e => e.Round == 1).ToList();
                    int orc = turns.FindIndex(e => e.Str("actor") == "orc"), last = turns.FindLastIndex(e => e.Str("actor") == "hero"), lurker = turns.FindIndex(e => e.Str("actor") == "lurker");
                    string order = string.Join(" ", turns.Select(e => e.Str("actor")));
                    return orc >= 0 && last > orc && (lurker < 0 || last < lurker) ? ExpectResult.Pass(order) : ExpectResult.Fail(order);
                }))
                .Build();
        }

        /// <summary>
        /// A dull fighter saw a goblin vanish at (11, 10); it slipped to (11, 11). The old square is marked, the true one is not. Round 1: he
        /// guesses (11, 11) and hits, past the 50% on a d% of 60. Round 2: it is at (9, 9), and both blows of his full attack go to (9, 10),
        /// where nobody is. Round 3: his first blow drops a weak goblin and the second, at a square of his choice, finds the unseen one. An
        /// archer shoots at an empty square.
        /// </summary>
        private static ScenarioDef AttackSquareUi()
        {
            return Squares("rules/fs-attack-square-ui", "The player may attack any square in reach or range, whoever is or is not there (DMG p.295)", "batch 17 step 8b", "CMB-376", "CMB-429", "CMB-094")
                .MaxRounds(3)
                .Pc("hero", Fighter("Hero", 6), 10, 10, Control.Ui)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Dull(c); })
                .Pc("archer", Fighter("Archer", 5), 5, 10, Control.Ui)
                .Tweak("archer", c => { Longbow(c); Dull(c); })
                .Npc("goblin", "goblin_warrior", 11, 10, Control.Scripted)
                .Tweak("goblin", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Npc("weak", "goblin_warrior", 10, 11, Control.Idle)
                .Tweak("weak", c => { c.Stats.CurrentHP = 1; c.Stats.CharacterName = "Weak Goblin"; c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Initiative("goblin", "weak", "hero", "archer")
                .Force(20, 18, null, -1)
                .Force(8, 8, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("goblin", 1, Vanishes("goblin").Concat(new[] { Step.Move(11, 11) }).ToArray())
                .Turn("hero", 1, Notes("looks", ctx =>
                {
                    NoteKnown(ctx, "known", "hero", "goblin");
                    Peek(ctx, gm => gm.OnAttackButtonPressed(), (gm, text) =>
                    {
                        Note(ctx, "believed", gm.Grid.GetCell(11, 10).Highlight);
                        Note(ctx, "true", gm.Grid.GetCell(11, 11).Highlight);
                        Note(ctx, "plain", gm.Grid.GetCell(9, 11).Highlight);
                        Note(ctx, "told", text.Contains("Marked: where you believe") && !text.Contains("Too dark"));
                        gm.OnCellClicked(gm.Grid.GetCell(14, 14));
                        Note(ctx, "out of reach", gm.CurrentSubPhase != GameManager.PlayerSubPhase.SelectingAttackTarget);
                    });
                }), Step.AttackSquare(11, 11))
                .Turn("archer", 1, Step.AttackSquare(5, 15))
                .Turn("goblin", 2, Step.Move(9, 9))
                .Turn("hero", 2, Step.FullAttackSquare(9, 10))
                .Turn("goblin", 3, Step.Pass())
                .Turn("hero", 3, Step.FullAttack("weak"), Step.AnswerRetarget(9, 9))
                .Expect("The turns are Ui turns", Expect.All(Expect.Controller("hero", "ui"), Expect.Controller("archer", "ui")))
                .Expect("The square it remembers is marked, the true one is like any other", Expect.All(Fact("known", "remembered"), Fact("believed", HighlightType.BelievedFoe),
                    Fact("true", HighlightType.AttackRange), Fact("plain", HighlightType.AttackRange), Fact("told", true)))
                .Expect("A click out of reach only closes the choice", Fact("out of reach", true))
                .Expect("Round 1: the blow at the guessed square finds the goblin", AtSquare("hero", 1, "11, 11", empty: false, hit: true))
                .Expect("The arrow finds nobody", AtSquare("archer", 1, "5, 15", empty: true, hit: false))
                .Expect("Round 2: both blows go to the square, where nobody is", Expect.Count("attack",
                    e => e.Str("attacker") == "hero" && e.Round == 2 && e.Str("square") == "the square (9, 10)" && e.Bool("empty") && !e.Bool("hit"), 2, 2))
                .Expect("Round 3: the first drops the weak goblin, the second goes to the chosen square and finds the other", Expect.All(
                    Expect.Count("attack", e => e.Str("attacker") == "hero" && e.Round == 3 && e.Str("target") == "weak" && e.Bool("hit"), 1, 1),
                    Expect.Count("attack", e => e.Str("attacker") == "hero" && e.Round == 3 && e.Str("target") == "goblin" && e.Bool("hit") && e.Str("square") == "the square (9, 9)", 1, 1)))
                .Expect("The log names squares, not who might be there", Expect.All(LogCount("switches to the square \\(9, 9\\)", 1), LogCount("attacks the square \\(9, 10\\) with [^:]+: miss\\.", 2),
                    LogCount("nobody|empty", 0)))
                .Build();
        }

        /// <summary>
        /// A dull fighter with Spring Attack saw a goblin vanish at (8, 10); it slipped to (9, 12). The target choice marks (8, 10) and not the
        /// true square, and his blow on the way goes there, where nobody is.
        /// </summary>
        private static ScenarioDef SpringAttackAtSquareUi()
        {
            return Squares("rules/fs-spring-attack-at-square-ui", "A Spring Attack at an unseen foe goes to the square it is believed to be in (PHB p.100, p.152)", "batch 17 step 8b", "CMB-094", "PHB p.100")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => CombatBasicsScenarios.SpringFighter("Hero")), 4, 10, Control.Ui)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); RulesScenarios.StripArmor(c); Dull(c); })
                .Npc("goblin", "goblin_warrior", 8, 10, Control.Scripted)
                .Tweak("goblin", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Initiative("goblin", "hero")
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("goblin", 1, Vanishes("goblin").Concat(new[] { Step.Move(9, 12) }).ToArray())
                .Turn("hero", 1, Notes("looks", ctx =>
                {
                    NoteKnown(ctx, "known", "hero", "goblin");
                    ctx.Gm.OnMoveAttackMoveButtonPressed(MoveAttackMoveKind.SpringAttack);
                    Note(ctx, "from beside the true square", ctx.Gm.Grid.GetCell(10, 12).Highlight);
                    ctx.Gm.OnCellClicked(ctx.Gm.Grid.GetCell(7, 10));
                    Note(ctx, "believed", ctx.Gm.Grid.GetCell(8, 10).Highlight);
                    Note(ctx, "true", ctx.Gm.Grid.GetCell(9, 12).Highlight);
                    ctx.Gm.Harness_CancelToActionChoices();
                }), Step.SpringAttack("goblin", 7, 10, 5, 10))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The square it remembers is offered, the true one is not", Expect.All(Fact("known", "remembered"), Fact("believed", HighlightType.BelievedFoe),
                    Fact("true", HighlightType.None), Fact("from beside the true square", HighlightType.None)))
                .Expect("The blow goes to the square, and finds nobody", AtSquare("hero", 1, "8, 10", empty: true, hit: false))
                .Expect("Once", Expect.Count("attack", e => e.Str("attacker") == "hero", 1, 1))
                .Build();
        }

        /// <summary>
        /// An ogre at (11, 10) to (12, 11) vanishes between a dull swordsman at (10, 10) and a dull pikeman at (14, 10). Round 1: both click a
        /// square of its space that is not the nearest, and hit; the pikeman's click on a square beyond his longspear is refused. Round 2: it
        /// has slipped north by a square. The swordsman's (11, 11) finds it, the pikeman's (12, 10) does not.
        /// </summary>
        private static ScenarioDef AttackBigFoeSquareUi()
        {
            return Squares("rules/fs-attack-big-foe-square-ui", "Of a big foe's believed space the square clicked is attacked, not the nearest (DMG p.295)", "batch 17 step 8b", "CMB-376", "PHB p.113")
                .MaxRounds(2)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Ui)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Dull(c); })
                .Pc("pike", Fighter("Pike", 5), 14, 10, Control.Ui)
                .Tweak("pike", c => { CombatBasicsScenarios.WieldLongspear(c); Dull(c); })
                .Npc("ogre", "ogre", 11, 10, Control.Scripted)
                .Tweak("ogre", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Initiative("ogre", "hero", "pike")
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("ogre", 1, Vanishes("ogre"))
                .Turn("hero", 1, Notes("looks", ctx => Peek(ctx, gm => gm.OnAttackButtonPressed(), (gm, text) =>
                {
                    Note(ctx, "in reach", gm.Grid.GetCell(11, 10).Highlight + ", " + gm.Grid.GetCell(11, 11).Highlight);
                    Note(ctx, "far one marked", gm.Grid.GetCell(12, 11).Highlight == HighlightType.BelievedFoe);
                })), Step.AttackSquare(11, 11))
                .Turn("pike", 1, Notes("too far", ctx => Peek(ctx, gm => gm.OnAttackButtonPressed(), (gm, text) =>
                {
                    Note(ctx, "pike marks", gm.Grid.GetCell(12, 11).Highlight);
                    gm.OnCellClicked(gm.Grid.GetCell(11, 10));
                    Note(ctx, "pike still choosing", gm.CurrentSubPhase);
                })), Step.AttackSquare(12, 11))
                .Turn("ogre", 2, Step.Move(11, 11))
                .Turn("hero", 2, Notes("remembers", ctx => NoteKnown(ctx, "hero knows", "hero", "ogre")), Step.AttackSquare(11, 11))
                .Turn("pike", 2, Notes("remembers", ctx => NoteKnown(ctx, "pike knows", "pike", "ogre")), Step.AttackSquare(12, 10))
                .Expect("The turns are Ui turns", Expect.All(Expect.Controller("hero", "ui"), Expect.Controller("pike", "ui")))
                .Expect("The squares of its space that he can strike are marked", Expect.All(Fact("in reach", HighlightType.BelievedFoe + ", " + HighlightType.BelievedFoe), Fact("pike marks", HighlightType.BelievedFoe)))
                .Expect("The far one is not", Fact("far one marked", false))
                .Expect("A longspear does not reach the far one, and the choice stays open", Expect.All(Fact("pike still choosing", GameManager.PlayerSubPhase.SelectingAttackTarget),
                    LogCount("\\(11, 10\\) is out of Pike's reach", 1)))
                .Expect("Round 1: each blow goes to the square clicked, and hits", Expect.All(AtSquare("hero", 1, "11, 11", empty: false, hit: true), AtSquare("pike", 1, "12, 11", empty: false, hit: true)))
                .Expect("Round 2: they remember where it stood", Expect.All(Fact("hero knows", "remembered"), Fact("pike knows", "remembered")))
                .Expect("The swordsman's square finds it, the pikeman's does not", Expect.All(AtSquare("hero", 2, "11, 11", empty: false, hit: true), AtSquare("pike", 2, "12, 10", empty: true, hit: false)))
                .Build();
        }

        /// <summary>
        /// A dull fighter with two attacks in the dark, and a goblin beside him that he has not noticed; every draw gives its square. Round 1:
        /// he clicks an empty square; the first blow goes astray and finds the goblin, he is asked again, and the second is aimed. Round 2: he
        /// has forgotten it and clicks its very square; the first blow is drawn, the second goes on there without a question or a draw.
        /// </summary>
        private static ScenarioDef DarkFullAttackFindsUi()
        {
            Func<int, Func<TraceView, ExpectResult>> both = round => Expect.Count("attack",
                e => e.Str("attacker") == "hero" && e.Round == round && e.Str("target") == "goblin" && e.Bool("hit") && e.Str("square") == "the square (11, 10)", 2, 2);
            return Lit(LightLevel.Dark, "rules/fs-dark-full-attack-finds-ui", "Once a blow gone astray in the dark has found a foe, the rest of the full attack is aimed (DMG p.302)", "R4", "DR10", "CMB-429")
                .Covers("batch 17 step 8b")
                .MaxRounds(2)
                .Pc("hero", Fighter("Hero", 6), 10, 10, Control.Ui)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Dull(c); })
                .Npc("goblin", "goblin_warrior", 11, 10, Control.Scripted)
                .Tweak("goblin", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Initiative("goblin", "hero")
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Force(8, 5, "Random square in the dark", -1)
                .Turn("goblin", 1, Step.Pass())
                .Turn("hero", 1, Notes("knows nothing", ctx => LastKnownPositionTracker.Ensure(ctx.Get("hero")).ForgetTarget(ctx.Get("goblin"))),
                    Step.FullAttackSquare(9, 11), Step.AnswerRetarget(11, 10))
                .Turn("goblin", 2, Step.Pass())
                .Turn("hero", 2, Notes("forgets it", ctx => LastKnownPositionTracker.Ensure(ctx.Get("hero")).ForgetTarget(ctx.Get("goblin"))), Step.FullAttackSquare(11, 10))
                .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                .Expect("Round 1: the first blow is drawn, the second aimed, and both find the goblin", Expect.All(both(1), Rolls("Random square in the dark", 1, 1)))
                .Expect("He was asked where the second should go", Expect.StepStatus("hero", 1, "AnswerRetarget", 0, "done"))
                .Expect("Round 2: the same at its own square, with no question", Expect.All(both(2), Rolls("Random square in the dark", 2, 1), LogCount("Select a new melee target", 1)))
                .Build();
        }

        /// <summary>
        /// A dull blinded mage on the ground holds a shocking grasp; a flying goblin hovers 5 ft. up beside it. Not located, it is not marked for
        /// the player. Pinpointed, it is, and the touch goes to its height: past the 50% on a d% of 60 it finds the goblin.
        /// </summary>
        private static ScenarioDef HeldTouchFlierUi()
        {
            return Squares("rules/fs-held-touch-flier-ui", "A blinded caster's held touch reaches for the height of the foe the player clicked (PHB p.141, p.152)", "batch 17 step 8b", "SPL-329", "SPL-156")
                .MaxRounds(1)
                .Pc("mage", Wizard("Mage"), 10, 10, Control.Ui)
                .Tweak("mage", c =>
                {
                    Dull(c);
                    foreach (SpellSlot slot in c.Spellcasting.SpellSlots)
                        slot.IsUsed = true;
                    c.Spellcasting.SyncPreparedSpellsFromSlots();
                    c.Spellcasting.SetHeldTouchCharge(SpellDatabase.GetSpell(SpellNames.SHOCKING_GRASP).Clone(), null);
                    c.ApplyCondition(CombatConditionType.Blinded, 10, "scenario");
                })
                .Npc("flier", "goblin_warrior", 11, 10, Control.Idle)
                .Tweak("flier", c => { Sturdy(c); c.Stats.FlySpeedFeet = 60; c.Stats.FlyManeuverability = FlyManeuverability.Good; c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Elevation("flier", 5)
                .Initiative("flier", "mage")
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("mage", 1, Notes("knows nothing", ctx =>
                {
                    LastKnownPositionTracker.Ensure(ctx.Get("mage")).ForgetTarget(ctx.Get("flier"));
                    NoteKnown(ctx, "known", "mage", "flier");
                    Peek(ctx, gm => gm.OnDischargeHeldTouchButtonPressed(), (gm, text) => Note(ctx, "marked like an empty square", gm.Grid.GetCell(11, 10).Highlight == gm.Grid.GetCell(9, 10).Highlight));
                    LastKnownPositionTracker.Ensure(ctx.Get("mage")).Pinpoint(ctx.Get("flier"));
                    Peek(ctx, gm => gm.OnDischargeHeldTouchButtonPressed(), (gm, text) => Note(ctx, "mark then", gm.Grid.GetCell(11, 10).Highlight));
                    Note(ctx, "height", ctx.Get("flier").ElevationFeet);
                }), Step.DeliverHeld("flier"), Notes("after", ctx => Note(ctx, "held", ctx.Get("mage").Spellcasting.HasHeldTouchCharge)))
                .Expect("The mage's turn is a Ui turn", Expect.Controller("mage", "ui"))
                .Expect("It has no idea of the flier, 5 ft. up", Expect.All(Fact("known", "nothing"), Fact("height", 5)))
                .Expect("Its square is marked only once it is pinpointed", Expect.All(Fact("marked like an empty square", true), Fact("mark then", HighlightType.BelievedFoe)))
                .Expect("The touch finds it and the charge is spent", Expect.All(Fact("held", "False"), LogCount("reaches for the square", 0)))
                .Build();
        }

        /// <summary>
        /// A dull fighter gropes at (11, 10) and (11, 11). Round 1: an unnoticed goblin stands at (11, 10), and the d% of 40 saves it. Round 2: the
        /// d% of 60 finds it. Round 3: it has gone. Rounds 1 and 3 read the same.
        /// </summary>
        private static ScenarioDef GropeUi()
        {
            Step after(string key) => Notes(key, ctx =>
            {
                NoteKnown(ctx, key, "hero", "goblin");
                CharacterController hero = ctx.Get("hero");
                Note(ctx, key + " left", hero.Actions.HasStandardAction + "/" + hero.Actions.HasMoveAction);
            });
            return Squares("rules/fs-grope-ui", "The player gropes for an unseen foe in two adjacent squares (DMG p.295)", "batch 17 step 9", "CMB-303")
                .MaxRounds(3)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Ui)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Dull(c); })
                .Npc("goblin", "goblin_warrior", 11, 10, Control.Scripted)
                .Tweak("goblin", Invisible)
                .Initiative("goblin", "hero")
                .Force(20, 18, null, -1)
                .Force(100, 40, "Concealment miss chance", 2)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("goblin", 1, Step.Pass())
                .Turn("hero", 1, Notes("looks", ctx =>
                {
                    NoteKnown(ctx, "r0", "hero", "goblin");
                    Peek(ctx, gm => gm.OnGropeButtonPressed(), (gm, text) =>
                    {
                        Note(ctx, "its square", gm.Grid.GetCell(11, 10).Highlight);
                        Note(ctx, "another", gm.Grid.GetCell(9, 9).Highlight);
                        gm.OnCellClicked(gm.Grid.GetCell(11, 10));
                        Note(ctx, "adjacent to it", gm.Grid.GetCell(11, 9).Highlight);
                        Note(ctx, "not adjacent", gm.Grid.GetCell(9, 9).Highlight);
                    });
                }), Step.Grope(11, 10, 11, 11), after("r1"))
                .Turn("goblin", 2, Step.Pass())
                .Turn("hero", 2, Step.Grope(11, 10, 11, 11), after("r2"))
                .Turn("goblin", 3, Step.Move(15, 13))
                .Turn("hero", 3, Step.Grope(11, 10, 11, 11), after("r3"))
                .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                .Expect("The squares in reach are marked alike", Expect.All(Fact("r0", "nothing"), Fact("its square", HighlightType.AttackRange), Fact("another", HighlightType.AttackRange),
                    Fact("adjacent to it", HighlightType.AttackRange), Fact("not adjacent", HighlightType.None)))
                .Expect("Round 1: nothing found, for a standard action", Expect.All(Fact("r1", "nothing"), Fact("r1 left", "False/True")))
                .Expect("Round 2: the goblin's square is found", Expect.All(Fact("r2", "square"), LogCount("gropes in the squares .*: something unseen is at \\(11, 10\\)\\.", 1)))
                .Expect("A miss and nobody there read the same", LogCount("gropes in the squares \\(11, 10\\) and \\(11, 11\\): nothing found\\.", 2))
                .Expect("Two touches a turn, each with both dice", Expect.All(Rolls(GropeRules.TouchDiceContext, 1, 2), Percentiles(1, 2), Rolls(GropeRules.TouchDiceContext, 3, 2), Percentiles(3, 2)))
                .Expect("No damage and no attack of opportunity", Expect.All(Expect.None("damage", e => true), Expect.None("attack", e => true)))
                .Build();
        }

        /// <summary>
        /// A goblin rooted to the spot hears an invisible wizard come up on its north side, and only from which way. With nobody to attack it gropes
        /// there, finds the wizard on a d% of 60, and knows its square.
        /// </summary>
        private static ScenarioDef GropeAi()
        {
            return Squares("rules/fs-grope-ai", "An AI creature gropes for the foe it heard and has no other use for its action (DMG p.295)", "batch 17 step 9", "CMB-303", "DR11")
                .MaxRounds(2)
                .Pc("sneak", Wizard("Sneak"), 10, 16, Control.Scripted)
                .Tweak("sneak", Invisible)
                .Npc("goblin", "goblin_warrior", 10, 10, Control.Ai)
                .Tweak("goblin", c => { Sturdy(c); c.Stats.BaseSpeed = 0; })
                .Initiative("goblin", "sneak")
                .Force(20, 5, NoticeRules.MoveSilentlyDiceContext, -1)
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("sneak", 1, Notes("before", ctx => NoteKnown(ctx, "r1", "goblin", "sneak")), Step.Move(10, 11))
                .Turn("sneak", 2, Notes("after", ctx => NoteKnown(ctx, "r2", "goblin", "sneak")), Step.Pass())
                .Expect("The goblin's turn is an AI turn", Expect.Controller("goblin", "ai"))
                .Expect("Round 1: it has noticed nothing and does not grope", Expect.All(Fact("r1", "nothing"), Rolls(GropeRules.TouchDiceContext, 1, 0)))
                .Expect("Round 2: it gropes to the north and finds the wizard", Expect.All(Rolls(GropeRules.TouchDiceContext, 2, 2), Fact("r2", "square"),
                    LogCount("gropes in the squares .*: something unseen is at \\(10, 11\\)\\.", 1)))
                .Build();
        }

        /// <summary>
        /// A fighter's ears miss the goblin that crept along (a 1), and a move action spent on listening again hears it (a 20). In round 3 it
        /// has held still, and listening again tells nothing.
        /// </summary>
        private static ScenarioDef LookAgainUi()
        {
            return Unseen("rules/fs-look-again-ui", "The player spends a move action to listen again (PHB p.79)", "batch 17 step 9", "CMB-183", "R10")
                .MaxRounds(3)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Ui)
                .Tweak("hero", Sturdy)
                .Npc("sneak", "goblin_warrior", 14, 10, Control.Scripted)
                .Tweak("sneak", Invisible)
                .Initiative("hero", "sneak")
                .Force(20, 5, NoticeRules.MoveSilentlyDiceContext, -1)
                .Force(20, 1, NoticeRules.ListenDiceContext, 1)
                .Force(20, 19, null, -1)
                .Turn("sneak", 1, Step.Move(14, 12))
                .Turn("hero", 2, Notes("first", ctx => NoteKnown(ctx, "first", "hero", "sneak")), Step.LookAgain("listen"), Notes("again", ctx =>
                {
                    LastKnownPositionTracker t = LastKnownPositionTracker.Ensure(ctx.Get("hero"));
                    CharacterController s = ctx.Get("sneak");
                    Note(ctx, "again", t.IsPinpointedThisRound(s) || t.TryGetPresence(s, out _));
                    Note(ctx, "left", ctx.Get("hero").Actions.HasStandardAction + "/" + ctx.Get("hero").Actions.HasMoveAction);
                }))
                .Turn("sneak", 2, Step.Pass())
                .Turn("hero", 3, Step.LookAgain("listen"))
                .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                .Expect("At first it hears nothing, then it does, for a move action", Expect.All(Fact("first", "nothing"), Fact("again", true), Fact("left", "True/False")))
                .Expect("Two Listen rolls in round 2", Rolls(NoticeRules.ListenDiceContext, 2, 2))
                .Expect("Silence tells nothing", LogCount("Hero listens again and notices nothing new", 1))
                .Build();
        }

        /// <summary>
        /// An AI goblin hears that something unseen is near, but not from where, and spends its move action to listen again instead of walking off.
        /// </summary>
        private static ScenarioDef LookAgainAi()
        {
            return Unseen("rules/fs-look-again-ai", "An AI creature that noticed something unseen tries again to learn from where (PHB p.79)", "batch 17 step 9", "CMB-183", "R10")
                .MaxRounds(2)
                .Pc("sneak", Wizard("Sneak"), 14, 10, Control.Scripted)
                .Tweak("sneak", Invisible)
                .Npc("goblin", "goblin_warrior", 10, 10, Control.Ai)
                .Tweak("goblin", Sturdy)
                .Initiative("goblin", "sneak")
                .Force(20, 10, NoticeRules.MoveSilentlyDiceContext, -1)
                .Force(20, 19, null, -1)
                .Turn("sneak", 1, Step.Move(14, 12))
                .Turn("sneak", 2, Notes("after", ctx => Note(ctx, "at", ctx.Get("goblin").GridPosition)), Step.Pass())
                .Expect("The goblin's turn is an AI turn", Expect.Controller("goblin", "ai"))
                .Expect("It listens again", Expect.All(LogCount("listens again and notices something unseen", 1), Rolls(NoticeRules.ListenDiceContext, 2, 2)))
                .Build();
        }

        /// <summary>
        /// A goblin vanishes at (14, 10) before a player's mage and an AI mage, both dull, and slips to (14, 12). Each one's ray of frost goes to the
        /// square where it last saw the goblin, and misses. In round 2 it is back there, and the player's second ray, past the 50% on a d% of 60, strikes it.
        /// </summary>
        private static ScenarioDef RayAtSquare()
        {
            void Rays(CharacterController c)
            {
                Dull(c);
                CastPipelineScenarios.Prepare(c, 0, SpellNames.RAY_OF_FROST, 2);
                CastPipelineScenarios.SpendAllBut(c, SpellNames.RAY_OF_FROST, SpellNames.RAY_OF_FROST);
            }
            return Squares("rules/fs-ray-at-square", "A ray may be fired at the square where the caster believes an unseen foe to be (PHB p.175)", "batch 17 step 9", "SPL-329", "R14", "PHB p.175")
                .MaxRounds(2)
                .Pc("mage", Wizard("Mage"), 10, 10, Control.Ui)
                .Tweak("mage", Rays)
                .Pc("other", Wizard("Other"), 10, 8, Control.Ai)
                .Tweak("other", Rays)
                .Npc("goblin", "goblin_warrior", 14, 10, Control.Scripted)
                .Tweak("goblin", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Initiative("goblin", "mage", "other")
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("goblin", 1, Vanishes("goblin").Concat(new[] { Step.Move(14, 12) }).ToArray())
                .Turn("mage", 1, Notes("knows", ctx =>
                {
                    NoteKnown(ctx, "known", "mage", "goblin");
                    Note(ctx, "hp", ctx.Get("goblin").Stats.CurrentHP);
                }), Step.Cast(SpellNames.RAY_OF_FROST, "goblin"))
                .Turn("goblin", 2, Notes("unharmed", ctx => Note(ctx, "hp after 1", ctx.Get("goblin").Stats.CurrentHP)), Step.Move(14, 10))
                .Turn("mage", 2, Step.Cast(SpellNames.RAY_OF_FROST, "goblin"), Notes("struck", ctx => Note(ctx, "harmed", ctx.Get("goblin").Stats.CurrentHP < ctx.Get("goblin").Stats.MaxHP)))
                .Expect("One player, one AI", Expect.All(Expect.Controller("mage", "ui"), Expect.Controller("other", "ai")))
                .Expect("The mage remembers the square", Fact("known", "remembered"))
                .Expect("Both rays go to the square and miss", LogCount("the square \\(14, 10\\)[^\\n]*miss", 2))
                .Expect("Nothing tells that nobody was there", LogCount("nobody|empty", 0))
                .Expect("The second ray finds the goblin there", Fact("harmed", true))
                .Build();
        }

        /// <summary>
        /// A goblin vanishes beside a dull fighter at (11, 10) and slips to (11, 11). Round 1: his trip goes to (11, 10) and finds nobody. Round 2: he has
        /// pinpointed it, and the trip, past the 50% on a d% of 60, fells it.
        /// </summary>
        private static ScenarioDef TripAtSquare(bool ui)
        {
            ScenarioBuilder b = Squares(ui ? "rules/fs-trip-at-square-ui" : "rules/fs-trip-at-square-ai",
                (ui ? "A player's" : "An AI creature's") + " trip goes to the square where it believes the unseen foe to be (PHB p.152, p.158, DMG p.295)", "batch 17 step 9", "CMB-447", "PHB p.158").MaxRounds(2);
            return b.Pc("hero", Fighter("Hero", 5), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Dull(c); c.Stats.Feats.Add("Improved Trip"); })
                .Npc("goblin", "goblin_warrior", 11, 10, Control.Scripted)
                .Tweak("goblin", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Initiative("goblin", "hero")
                .Force(20, 2, "Trip defense check", -1)
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("goblin", 1, Vanishes("goblin").Concat(new[] { Step.Move(11, 11) }).ToArray())
                .Turn("hero", 1, Notes("knows", ctx => NoteKnown(ctx, "known", "hero", "goblin")), Step.Maneuver(SpecialAttackType.Trip, "goblin"),
                    Notes("after", ctx => Note(ctx, "standing", !ctx.Get("goblin").Stats.IsProne)))
                .Turn("goblin", 2, Step.Pass())
                .Turn("hero", 2, Notes("feels it", ctx => LastKnownPositionTracker.Ensure(ctx.Get("hero")).Pinpoint(ctx.Get("goblin"))), Step.Maneuver(SpecialAttackType.Trip, "goblin"),
                    Notes("felled", ctx => Note(ctx, "prone", ctx.Get("goblin").Stats.IsProne)))
                .Expect("The hero's turns are " + (ui ? "Ui" : "scripted") + " turns", Expect.Controller("hero", ui ? "ui" : "scripted"))
                .Expect("Round 1: the trip goes to the square he remembers, and misses", Expect.All(Fact("known", "remembered"), Fact("standing", true),
                    LogCount("Hero tries a trip at the square \\(11, 10\\): miss\\.", 1), Percentiles(1, 1)))
                .Expect("Round 2: it finds the goblin and fells it", Fact("prone", true))
                .Build();
        }

        /// <summary>
        /// A dull empty-handed fighter gropes at (11, 10) and (11, 11). Round 1: nobody is there, and nobody strikes at him. Round 2: an invisible orc
        /// with a falchion is, and strikes first; his touch still finds its square. Round 3: with Improved Unarmed Strike he provokes nothing.
        /// </summary>
        private static ScenarioDef GropeUnarmedUi()
        {
            Step gropes() => Step.Grope(11, 10, 11, 11);
            Func<TraceView, ExpectResult> provoked(int round, int want) => v =>
            {
                int n = v.AoOs("orc", "hero", "unarmed").Count(e => e.Round == round);
                return n == want ? ExpectResult.Pass(n + " in round " + round) : ExpectResult.Fail(n + " in round " + round + ", not " + want);
            };
            return Squares("rules/fs-grope-unarmed-ui", "Groping with bare hands provokes from an armed foe that is there, and from nobody else (PHB p.139, DMG p.295)", "batch 17 step 9", "CMB-303", "PHB p.139")
                .MaxRounds(3)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Ui)
                .Tweak("hero", c =>
                {
                    Dull(c);
                    global::Inventory inv = c.InventoryComp.CharacterInventory;
                    inv.RightHandSlot = inv.LeftHandSlot = inv.HandsSlot = null;
                    inv.RecalculateStats();
                })
                .Npc("orc", "orc_warrior", 14, 13, Control.Scripted)
                .Tweak("orc", c => { Sturdy(c); c.ApplyInvisibilityEffectData(InvisibilityEffectData.CreateGreaterInvisibility(10, c)); })
                .Initiative("orc", "hero")
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("orc", 1, Step.Pass())
                .Turn("hero", 1, Notes("bare hands", ctx => Note(ctx, "armed", ctx.Get("hero").IsArmedAgainstUnarmedAttacks())), gropes())
                .Turn("orc", 2, Step.Move(11, 10))
                .Turn("hero", 2, Notes("not known", ctx => LastKnownPositionTracker.Ensure(ctx.Get("hero")).ForgetTarget(ctx.Get("orc"))), gropes(), Notes("found", ctx => NoteKnown(ctx, "r2", "hero", "orc")))
                .Turn("orc", 3, Step.Pass())
                .Turn("hero", 3, Notes("a feat", ctx =>
                {
                    ctx.Get("hero").Stats.Feats.Add("Improved Unarmed Strike");
                    LastKnownPositionTracker.Ensure(ctx.Get("hero")).ForgetTarget(ctx.Get("orc"));
                }), gropes())
                .Expect("The hero is a Ui turn, with bare hands", Expect.All(Expect.Controller("hero", "ui"), Fact("armed", "False")))
                .Expect("Round 1: empty squares provoke nothing", provoked(1, 0))
                .Expect("Round 2: the orc strikes first, once, and is found all the same", Expect.All(provoked(2, 1), Fact("r2", "square"), Rolls(GropeRules.TouchDiceContext, 2, 2)))
                .Expect("Round 3: not with Improved Unarmed Strike", Expect.All(provoked(3, 0), Rolls(GropeRules.TouchDiceContext, 3, 2)))
                .Build();
        }

        /// <summary>A player backs out of groping between the two squares: nothing is spent, and the next attack is an ordinary one.</summary>
        private static ScenarioDef GropeCancelUi()
        {
            return Squares("rules/fs-grope-cancel-ui", "A right-click between the two squares of a grope takes it back (DMG p.295)", "batch 17 step 9", "CMB-303")
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Ui)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Sturdy(c); })
                .Npc("goblin", "goblin_warrior", 11, 10, Control.Idle)
                .Tweak("goblin", Sturdy)
                .Initiative("goblin", "hero")
                .Force(20, 18, null, -1)
                .Turn("hero", 1, Notes("backs out", ctx =>
                {
                    CharacterController hero = ctx.Get("hero");
                    ctx.Gm.OnGropeButtonPressed();
                    ctx.Gm.OnCellClicked(ctx.Gm.Grid.GetCell(9, 9));
                    Note(ctx, "halfway", ctx.Gm.CurrentSubPhase);
                    Note(ctx, "cancelled", ctx.Gm.Harness_CancelSelection() + ", " + ctx.Gm.CurrentSubPhase + ", " + hero.Actions.HasStandardAction);
                    Peek(ctx, gm => gm.OnGropeButtonPressed(), (gm, text) => Note(ctx, "starts over", text.Contains("the first of two")));
                }), Step.Attack("goblin"))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The right-click takes it back, and nothing is spent", Expect.All(Fact("halfway", GameManager.PlayerSubPhase.SelectingAttackTarget),
                    Fact("cancelled", "True, " + GameManager.PlayerSubPhase.ChoosingAction + ", True")))
                .Expect("The next grope starts with its first square", Fact("starts over", true))
                .Expect("No touch was made, and the attack is an ordinary one", Expect.All(Rolls(GropeRules.TouchDiceContext, 1, 0),
                    Expect.Count("attack", e => e.Str("attacker") == "hero" && e.Str("target") == "goblin" && e.Bool("hit"), 1, 1)))
                .Build();
        }

        /// <summary>An enemy's summoned goblin, rooted to the spot, hears an invisible wizard come up on its north side and gropes there, as any AI-run creature would.</summary>
        private static ScenarioDef GropeSummonAi()
        {
            return Squares("rules/fs-grope-summon-ai", "An AI-run summon with no target searches for the foe it heard (DMG p.295)", "batch 17 step 9", "CMB-303", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Npc("orc", "orc_warrior", 18, 2, Control.Scripted)
                .Tweak("orc", Dull)
                .Adopted("goblin", Control.Scripted, CharacterTeam.Enemy)
                .AiWhenUnscripted("goblin")
                .Pc("sneak", Wizard("Sneak"), 10, 16, Control.Scripted)
                .Tweak("sneak", Invisible)
                .Initiative("orc", "sneak")
                .Force(20, 5, NoticeRules.MoveSilentlyDiceContext, -1)
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("orc", 1, Step.Assert("a goblin is summoned", ctx =>
                {
                    CharacterController g = ctx.Gm.Harness_SummonIntoFight(ctx.Get("orc"), new Vector2Int(10, 10), new SummonMonsterOption { DisplayName = "Goblin", NpcDefinitionId = "goblin_warrior" }, 10);
                    if (g == null || !ctx.Adopt("goblin", g))
                        return false;
                    Sturdy(g);
                    g.Stats.BaseSpeed = 0;
                    return true;
                }), Step.Pass())
                .Turn("orc", 2, Step.Pass())
                .Turn("sneak", 1, Step.Move(10, 11))
                .Turn("sneak", 2, Notes("after", ctx => NoteKnown(ctx, "r2", "goblin", "sneak")), Step.Pass())
                .Expect("The summon joined, and its turn is an AI turn", Expect.All(Expect.AssertsPass(), Expect.Controller("goblin", "ai")))
                .Expect("Round 1: it noticed nothing and stands by", Expect.All(Rolls(GropeRules.TouchDiceContext, 1, 0), LogCount("starts searching", 2), LogCount("keeps searching", 1)))
                .Expect("Round 2: it gropes to the north and finds the wizard", Expect.All(Rolls(GropeRules.TouchDiceContext, 2, 2), Fact("r2", "square")))
                .Build();
        }

        /// <summary>
        /// A dull invisible attacker remembers a goblin at (11, 10); it has gone, and an invisible friend stands there now. The trip, the ray or the
        /// held charge meets the friend: an attack roll and an attack like any other, so the attacker appears.
        /// </summary>
        private static ScenarioDef FriendAtSquare(string kind)
        {
            bool trip = kind == "trip", ray = kind == "ray";
            return Squares("rules/fs-friend-at-square-" + kind, "A " + (trip ? "trip" : ray ? "ray" : "held charge") + " at an unseen foe's square meets a friend: an attack all the same (PHB p.245, DMG p.295)",
                    "batch 17 step 9", "SPL-329", "CMB-447", "PHB p.245")
                .MaxRounds(1)
                .Pc("mage", trip ? Fighter("Mage", 5) : Wizard("Mage"), 10, 10, Control.Scripted)
                .Tweak("mage", c =>
                {
                    Dull(c);
                    if (trip)
                    {
                        RulesScenarios.StripOffHand(c);
                        c.Stats.Feats.Add("Improved Trip");
                    }
                    else if (ray)
                        CastPipelineScenarios.Prepare(c, 0, SpellNames.RAY_OF_FROST, 1);
                    else
                    {
                        foreach (SpellSlot slot in c.Spellcasting.SpellSlots)
                            slot.IsUsed = true;
                        c.Spellcasting.SyncPreparedSpellsFromSlots();
                        c.Spellcasting.SetHeldTouchCharge(SpellDatabase.GetSpell(SpellNames.SHOCKING_GRASP).Clone(), null);
                    }
                })
                .Pc("friend", Fighter("Friend", 5), 11, 11, Control.Scripted)
                .Tweak("friend", c => { RulesScenarios.StripArmor(c); Invisible(c); })
                .Npc("goblin", "goblin_warrior", 11, 10, Control.Scripted)
                .Tweak("goblin", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Initiative("goblin", "friend", "mage")
                .Force(20, 2, "Trip defense check", -1)
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("goblin", 1, Vanishes("goblin").Concat(new[] { Step.Move(15, 13) }).ToArray())
                .Turn("friend", 1, Step.Move(11, 10))
                .Turn("mage", 1, Notes("knows", ctx =>
                    {
                        CharacterController mage = ctx.Get("mage");
                        AddSpell(mage, SpellNames.INVISIBILITY);
                        mage.ApplyInvisibilityEffect(10, mage, isMoving: false);
                        NoteKnown(ctx, "known", "mage", "goblin");
                        Note(ctx, "hidden", mage.HasActiveInvisibilityEffect);
                    }),
                    trip ? Step.Maneuver(SpecialAttackType.Trip, "goblin") : ray ? Step.Cast(SpellNames.RAY_OF_FROST, "goblin") : Notes("the touch", ctx => Note(ctx, "delivered", ctx.Gm.TryNPCDeliverHeldChargeForAI(ctx.Get("mage"), ctx.Get("goblin")))),
                    Notes("after", ctx =>
                    {
                        CharacterStats friend = ctx.Get("friend").Stats;
                        Note(ctx, "struck", trip ? friend.IsProne : friend.CurrentHP < friend.MaxHP);
                        Note(ctx, "goblin unharmed", ctx.Get("goblin").Stats.CurrentHP == ctx.Get("goblin").Stats.MaxHP);
                        Note(ctx, "appears", !ctx.Get("mage").HasActiveInvisibilityEffect);
                    }))
                .Expect("The attacker is unseen and remembers the square", Expect.All(Fact("known", "remembered"), Fact("hidden", true)))
                .Expect("The friend there is met, not the goblin", Expect.All(Fact("struck", true), Fact("goblin unharmed", true)))
                .Expect("An attack roll with its 50% is made" + (trip ? ", and Improved Trip's extra attack with its own" : ""), Percentiles(1, trip ? 2 : 1))
                .Expect("The attacker's invisibility ends", Expect.All(Fact("appears", true), LogCount("ends \\([^)]*against", 0)))
                .Build();
        }

        /// <summary>
        /// A dull AI mage remembers two goblins that vanished, one near at (14, 10), one far at (10, 19). It has already missed twice at the near one's
        /// square. Its ray misses there once more and it gives that foe up, or finds the foe there and kills it. Either way it goes on with what it
        /// knows: toward the far square, not where a goblin really is.
        /// </summary>
        private static ScenarioDef RayThenNoTarget(bool kills)
        {
            return Squares(kills ? "rules/fs-ray-kills-next-ai" : "rules/fs-ray-last-miss-ai", "After a ray " + (kills ? "that kills an unseen foe" : "that makes it give an unseen foe up") + " an AI caster goes on with what it knows (DR11)",
                    "batch 17 step 9", "DR11", "SPL-329", "PHB p.175")
                .MaxRounds(2)
                .Pc("mage", Wizard("Mage"), 10, 10, Control.Ai)
                .Tweak("mage", c =>
                {
                    Dull(c);
                    string ray = kills ? SpellNames.SCORCHING_RAY : SpellNames.RAY_OF_FROST;
                    CastPipelineScenarios.Prepare(c, kills ? 2 : 0, ray, 1);
                    CastPipelineScenarios.SpendAllBut(c, ray);
                })
                .Npc("near", "goblin_warrior", 14, 10, Control.Scripted)
                .Tweak("near", c => { if (kills) c.Stats.CurrentHP = 1; else Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Npc("far", "goblin_warrior", 10, 19, Control.Scripted)
                .Tweak("far", c => { Sturdy(c); c.Stats.CharacterName = "Far Goblin"; c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Initiative("far", "near", "mage")
                .Force(20, 18, null, -1)
                .Force(6, 6, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("far", 1, Vanishes("far").Concat(new[] { Step.Move(5, 19) }).ToArray())
                .Turn("near", 1, Vanishes("near").Concat(new[] { kills ? Step.Pass() : Step.Move(18, 6), Notes("missed twice", ctx =>
                {
                    LastKnownPositionTracker t = LastKnownPositionTracker.Ensure(ctx.Get("mage"));
                    for (int i = 0; i < 2 && !kills; i++)
                        t.RegisterLastKnownAutoMiss(ctx.Get("near"));
                    NoteKnown(ctx, "near before", "mage", "near");
                    NoteKnown(ctx, "far before", "mage", "far");
                }) }).ToArray())
                .Turn("far", 2, Notes("where", ctx =>
                {
                    Vector2Int at = ctx.Get("mage").GridPosition;
                    Note(ctx, "toward the far square", at.y > 10 && Mathf.Abs(at.x - 10) <= 1);
                    Note(ctx, "near killed", ctx.Get("near").Stats.IsDead);
                }), Step.Pass())
                .Expect("The mage's turn is an AI turn, and it remembers both", Expect.All(Expect.Controller("mage", "ai"), Fact("near before", "remembered"), Fact("far before", "remembered")))
                .Expect("Its ray goes to the near square", kills ? Fact("near killed", true) : LogCount("the square \\(14, 10\\)[^\\n]*miss", 1))
                .Expect("It gives the foe up only for the misses", LogCount("loses track of", kills ? 0 : 1))
                .Expect("It moves on toward the far foe's remembered square", Fact("toward the far square", true))
                .Build();
        }

        /// <summary>
        /// A dull cleric's held cure is a weapon against the undead: a skeleton that vanished beside it is marked for the touch, and the click
        /// harms it, past the 50% on a d% of 60. A bare square is not offered for a cure.
        /// </summary>
        private static ScenarioDef CureAtUndeadUi()
        {
            return Squares("rules/fs-cure-at-undead-ui", "The player's cure goes to the square of an unseen undead foe (PHB p.215, p.141, DMG p.295)", "batch 17 step 9", "SPL-329", "PHB p.215")
                .MaxRounds(1)
                .Pc("cleric", ActorSource.Stats(() => CastPipelineScenarios.Cleric("Cleric", 5)), 10, 10, Control.Ui)
                .Tweak("cleric", c =>
                {
                    Dull(c);
                    foreach (SpellSlot slot in c.Spellcasting.SpellSlots)
                        slot.IsUsed = true;
                    c.Spellcasting.SyncPreparedSpellsFromSlots();
                    c.Spellcasting.SetHeldTouchCharge(SpellDatabase.GetSpell(SpellNames.CURE_LIGHT_WOUNDS).Clone(), null);
                })
                .Npc("bones", "skeleton_human_warrior", 11, 10, Control.Scripted)
                .Tweak("bones", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Initiative("bones", "cleric")
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("bones", 1, Vanishes("bones"))
                .Turn("cleric", 1, Notes("looks", ctx =>
                {
                    Peek(ctx, gm => gm.OnDischargeHeldTouchButtonPressed(), (gm, text) =>
                    {
                        Note(ctx, "its square", gm.Grid.GetCell(11, 10).Highlight);
                        Note(ctx, "bare squares", text.Contains("name a square"));
                    });
                    Note(ctx, "hp", ctx.Get("bones").Stats.CurrentHP);
                }), Step.DeliverHeld("bones"), Notes("after", ctx =>
                {
                    Note(ctx, "harmed", ctx.Get("bones").Stats.CurrentHP < ctx.Get("bones").Stats.MaxHP);
                    Note(ctx, "held", ctx.Get("cleric").Spellcasting.HasHeldTouchCharge);
                }))
                .Expect("The cleric's turn is a Ui turn", Expect.Controller("cleric", "ui"))
                .Expect("The believed square is marked, and no bare one is offered", Expect.All(Fact("its square", HighlightType.BelievedFoe), Fact("bare squares", "False")))
                .Expect("The cure harms the skeleton and is spent", Expect.All(Fact("harmed", true), Fact("held", "False")))
                .Build();
        }

        /// <summary>
        /// A dull fighter in the dark, and a goblin beside him that he has not noticed. Round 1: his click on the goblin's square goes astray to
        /// the first of the eight around him. Round 2: he knows its square, and strikes there. Round 3: it slips along, and his click on its new
        /// square goes astray again. An archer in the dark shoots north, whatever it clicks, and the arrow finds the goblin there.
        /// </summary>
        private static ScenarioDef DarkRandomSquareUi()
        {
            return Lit(LightLevel.Dark, "rules/fs-dark-random-square-ui", "A character that the dark blinds chooses only a square where it believes a foe to be; any other click goes astray (DMG p.302)", "R4", "DR10", "CMB-429", "CMB-094")
                .Covers("batch 17 step 8b")
                .MaxRounds(3)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Ui)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Dull(c); })
                .Pc("archer", Fighter("Archer", 5), 3, 10, Control.Ui)
                .Tweak("archer", c => { Longbow(c); Dull(c); })
                .Npc("goblin", "goblin_warrior", 11, 10, Control.Scripted)
                .Tweak("goblin", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Npc("north", "goblin_warrior", 3, 14, Control.Idle)
                .Tweak("north", c => { Sturdy(c); c.Stats.CharacterName = "Far Goblin"; })
                .Initiative("goblin", "north", "hero", "archer")
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Force(8, 1, "Random square in the dark", -1)
                .Force(8, 1, "Random direction in the dark", -1)
                .Turn("goblin", 1, Step.Pass())
                .Turn("hero", 1, Notes("looks", ctx =>
                {
                    LastKnownPositionTracker.Ensure(ctx.Get("hero")).ForgetTarget(ctx.Get("goblin"));
                    NoteKnown(ctx, "r1", "hero", "goblin");
                    CharacterController hero = ctx.Get("hero");
                    Peek(ctx, gm => gm.OnAttackDefensivelyButtonPressed(), (gm, text) =>
                    {
                        Note(ctx, "defensive told", hero.IsFightingDefensively && text.StartsWith("FIGHTING DEFENSIVELY") && text.Contains("any other click strikes a random square in reach"));
                        gm.OnCellClicked(gm.Grid.GetCell(14, 14));
                        Note(ctx, "defensive after", hero.IsFightingDefensively + ", " + gm.CurrentSubPhase);
                    });
                    Peek(ctx, gm => gm.OnAttackButtonPressed(), (gm, text) =>
                    {
                        Note(ctx, "dark", gm.Grid.GetCell(11, 10).Highlight);
                        Note(ctx, "told", text.Contains("any other click strikes a random square in reach") && !text.Contains("Marked"));
                    });
                }), Step.AttackSquare(11, 10))
                .Turn("archer", 1, Notes("aims", ctx =>
                {
                    LastKnownPositionTracker.Ensure(ctx.Get("archer")).ForgetTarget(ctx.Get("north"));
                    Peek(ctx, gm => gm.OnAttackButtonPressed(), (gm, text) => Note(ctx, "archer told", text.Contains("any other click shoots in a random direction")));
                }), Step.AttackSquare(3, 5))
                .Turn("goblin", 2, Step.Pass())
                .Turn("hero", 2, Notes("feels it", ctx =>
                {
                    LastKnownPositionTracker.Ensure(ctx.Get("hero")).Pinpoint(ctx.Get("goblin"));
                    Peek(ctx, gm => gm.OnAttackButtonPressed(), (gm, text) =>
                    {
                        Note(ctx, "marked", gm.Grid.GetCell(11, 10).Highlight);
                        Note(ctx, "beside it", gm.Grid.GetCell(11, 11).Highlight);
                    });
                }), Step.AttackSquare(11, 10))
                .Turn("goblin", 3, Step.Move(11, 11))
                .Turn("hero", 3, Step.AttackSquare(11, 11))
                .Expect("The turns are Ui turns", Expect.All(Expect.Controller("hero", "ui"), Expect.Controller("archer", "ui")))
                .Expect("The highlight and the prompt say that he cannot choose", Expect.All(Fact("r1", "nothing"), Fact("dark", HighlightType.BlindStrike), Fact("told", true), Fact("archer told", true)))
                .Expect("So does the prompt of Fighting Defensively, and a click out of reach takes that declaration back (PHB p.140)", Expect.All(Fact("defensive told", true),
                    Fact("defensive after", "False, " + GameManager.PlayerSubPhase.ChoosingAction)))
                .Expect("Round 1: the click on the goblin's square goes to the first square, where nobody is", AtSquare("hero", 1, "9, 9", empty: true, hit: false))
                .Expect("The arrow goes north and finds the goblin there", Expect.Count("attack", e => e.Str("attacker") == "archer" && e.Round == 1 && e.Str("target") == "north" && e.Bool("hit"), 1, 1))
                .Expect("Round 2: the square he knows is marked, and struck", Expect.All(Fact("marked", HighlightType.BelievedFoe), Fact("beside it", HighlightType.BlindStrike),
                    AtSquare("hero", 2, "11, 10", empty: false, hit: true)))
                .Expect("Round 3: a click elsewhere goes astray", AtSquare("hero", 3, "9, 9", empty: true, hit: false))
                .Expect("Nothing tells of the goblin he did not find", LogCount("\\(11, 11\\)|nobody|empty", 0))
                .Build();
        }

        /// <summary>
        /// A dull fighter under Sanctuary remembers a goblin at (13, 10), out of his reach; it has come beside him unseen. A click there with
        /// the Full Attack button and with the Attack button is refused before his ward ends, and the first spends nothing.
        /// </summary>
        private static ScenarioDef ClickRefusedAtFarSquare()
        {
            void Press(ScenarioContext ctx, string key, Action<GameManager> button)
            {
                CharacterController hero = ctx.Get("hero");
                button(ctx.Gm);
                Note(ctx, key + " choosing", ctx.Gm.CurrentSubPhase);
                ctx.Gm.OnCellClicked(ctx.Gm.Grid.GetCell(13, 10));
                Note(ctx, key + " after", ctx.Gm.CurrentSubPhase);
                Note(ctx, key + " ward", hero.Stats.SanctuaryActive);
                Note(ctx, key + " actions", hero.Actions.HasStandardAction + "/" + hero.Actions.HasMoveAction);
                ctx.Gm.Harness_CancelToActionChoices();
            }
            return Squares("rules/fs-click-refused-at-far-square-ui", "The player's attack at a remembered square out of reach is refused at the click, before a ward ends or an action is spent", "CMB-206", "PHB p.274")
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero", 5), 10, 10, Control.Ui)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Dull(c); })
                .Npc("goblin", "goblin_warrior", 13, 10, Control.Scripted)
                .Tweak("goblin", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Initiative("goblin", "hero")
                .Force(20, 18, null, -1)
                .Turn("goblin", 1, Vanishes("goblin").Concat(new[] { Step.Move(11, 10) }).ToArray())
                .Turn("hero", 1, Notes("clicks", ctx =>
                {
                    AttackLegalityScenarios.Ward(ctx.Get("hero"), SpellNames.SANCTUARY, 15);
                    NoteKnown(ctx, "known", "hero", "goblin");
                    Press(ctx, "full", gm => gm.OnFullAttackButtonPressed());
                    Press(ctx, "single", gm => gm.OnAttackButtonPressed());
                }))
                .Expect("The hero remembers where the goblin was", Fact("known", "remembered"))
                .Expect("The Full Attack click is refused and the choice stays open", Expect.All(
                    Fact("full choosing", GameManager.PlayerSubPhase.SelectingAttackTarget), Fact("full after", GameManager.PlayerSubPhase.SelectingAttackTarget)))
                .Expect("Nothing is spent and the ward holds", Expect.All(Fact("full actions", "True/True"), Fact("full ward", "True")))
                .Expect("So is the Attack click", Expect.All(Fact("single after", GameManager.PlayerSubPhase.SelectingAttackTarget), Fact("single ward", "True")))
                .Expect("The refusal names the square", LogCount("\\(13, 10\\) is out of Hero's reach", 2))
                .Expect("No attack is made", Expect.None("attack", e => e.Str("attacker") == "hero"))
                .Build();
        }

        /// <summary>
        /// A dull wizard holds a shocking grasp and pinpoints a goblin that has vanished beside it. In round 1 it touches that square, and the
        /// d% of 40 saves the goblin; in round 2 the goblin slips off first, and the touch finds nobody. Both read the same, the charge is
        /// kept, and the player's turn goes on.
        /// </summary>
        private static ScenarioDef HeldTouchSameText(bool ui)
        {
            ScenarioBuilder b = Squares(ui ? "rules/fs-held-touch-same-text-ui" : "rules/fs-held-touch-same-text-ai",
                    (ui ? "A player's" : "An AI creature's") + " held charge reaches for a square: a miss and nobody there read the same (PHB p.141, DMG p.295)", "DR11", "SPL-156", "PHB p.141").MaxRounds(2);
            if (ui)
                b.Pc("mage", Wizard("Mage"), 10, 10, Control.Ui).Npc("sneak", "goblin_warrior", 11, 10, Control.Scripted);
            else
                b.Pc("mage", Wizard("Mage"), 10, 10, Control.Scripted).Npc("sneak", "goblin_warrior", 11, 10, Control.Scripted);
            b.Tweak("mage", c =>
                {
                    Dull(c);
                    foreach (SpellSlot slot in c.Spellcasting.SpellSlots)
                        slot.IsUsed = true;
                    c.Spellcasting.SyncPreparedSpellsFromSlots();
                    c.Spellcasting.SetHeldTouchCharge(SpellDatabase.GetSpell(SpellNames.SHOCKING_GRASP).Clone(), null);
                })
                .Tweak("sneak", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Initiative("sneak", "mage")
                .Force(20, 18, null, -1)
                .Force(100, 40, "Concealment miss chance", -1)
                .Turn("sneak", 1, Vanishes("sneak"))
                .Turn("sneak", 2, Notes("round 2", ctx => Note(ctx, "held after 1", ctx.Get("mage").Spellcasting.HasHeldTouchCharge)), Step.Pass());
            Step finds = Notes("finds it", ctx => LastKnownPositionTracker.Ensure(ctx.Get("mage")).Pinpoint(ctx.Get("sneak")));
            Step slips = Notes("it slips off", ctx => ctx.Get("sneak").MoveToCell(ctx.Gm.Grid.GetCell(11, 11), markAsMoved: false, forced: true));
            Step reaches = Notes("the touch", ctx => ctx.Gm.TryNPCDeliverHeldChargeForAI(ctx.Get("mage"), ctx.Get("sneak")));
            if (!ui)
                b.Turn("mage", 1, finds, reaches).Turn("mage", 2, finds, slips, reaches, Notes("after", ctx => Note(ctx, "held after 2", ctx.Get("mage").Spellcasting.HasHeldTouchCharge)))
                    .Expect("The charge is still held", Fact("held after 2", "True"));
            else
                b.Turn("mage", 1, finds, Step.DeliverHeld("sneak"))
                    .Turn("mage", 2, finds, slips, Step.DeliverHeld("sneak"), Notes("the menu is back", ctx =>
                    {
                        Note(ctx, "menu", ctx.Gm.CurrentSubPhase);
                        Note(ctx, "held after 2", ctx.Get("mage").Spellcasting.HasHeldTouchCharge);
                        Note(ctx, "standard left", ctx.Get("mage").Actions.HasStandardAction);
                    }), Step.Move(8, 10), Notes("moved", ctx => Note(ctx, "moved to", ctx.Get("mage").GridPosition)))
                    .Expect("The turn goes on after the touch at nobody", Expect.All(Fact("menu", GameManager.PlayerSubPhase.ChoosingAction), Fact("standard left", "False"), Fact("moved to", "(8, 10)")))
                    .Expect("and the charge is still held", Fact("held after 2", "True"));
            return b
                .Expect("The mage's turn is " + (ui ? "a Ui" : "a scripted") + " turn", Expect.Controller("mage", ui ? "ui" : "scripted"))
                .Expect("The charge survives the first miss", Fact("held after 1", "True"))
                .Expect("Two touches at the square, one text", v =>
                {
                    List<string> lines = v.Log("Mage reaches for the square \\(11, 10\\)").Select(e => (e.Str("text") ?? "").Trim()).ToList();
                    return lines.Count == 2 && lines[0] == lines[1] ? ExpectResult.Pass(lines[0]) : ExpectResult.Fail(lines.Count + " line(s): " + string.Join(" / ", lines));
                })
                .Expect("and nothing else tells them apart", LogCount("miss chance|concealment|nobody|Target: |retains", 0))
                .Expect("The same dice", Expect.All(Percentiles(1, 1), Percentiles(2, 1), Rolls("ouch attack", 1, 1), Rolls("ouch attack", 2, 1)))
                .Build();
        }

        /// <summary>
        /// A dull AI-run choker remembers the square of a fighter that vanished and left it. An invisible goblin of the choker's own side now
        /// stands there. The tentacle finds the goblin; the choker does not go on to grab it.
        /// </summary>
        private static ScenarioDef NoGrabOfFriend()
        {
            return Squares("rules/fs-no-grab-of-friend-ai", "A blow at an unseen foe's square can hit a friend; the AI does not go on to grab it (MM p.34, p.310, DMG p.295)", "DR10", "MM p.310")
                .MaxRounds(1)
                .Pc("sneak", Fighter("Sneak", 5), 11, 10, Control.Scripted)
                .Tweak("sneak", c => { RulesScenarios.StripArmor(c); Sturdy(c); })
                .Npc("friend", "goblin_warrior", 11, 11, Control.Scripted)
                .Tweak("friend", Invisible)
                .Npc("choker", "choker", 10, 10, Control.Ai)
                .Tweak("choker", c => { Dull(c); c.Stats.BaseSpeed = 0; })
                .Initiative("sneak", "friend", "choker")
                .Force(20, 18, null, -1)
                .Force(100, 60, "Concealment miss chance", -1)
                .Turn("sneak", 1, Vanishes("sneak").Concat(new[] { Step.Move(17, 10) }).ToArray())
                .Turn("friend", 1, Step.Move(11, 10))
                .Expect("The choker's turn is an AI turn", Expect.Controller("choker", "ai"))
                .Expect("Its blow at the square finds the goblin", v => v.Of("attack").Any(e => e.Str("attacker") == "choker" && e.Str("target") == "friend" && e.Bool("hit") && e.Str("square") == "the square (11, 10)")
                    ? ExpectResult.Pass("it hit its friend") : ExpectResult.Fail("no such hit"))
                .Expect("It does not grab it", v => v.Log("declines to start a grapple").Count > 0 && v.Log("Improved Grab \\(").Count == 0
                    ? ExpectResult.Pass("declined") : ExpectResult.Fail(v.Log("declines to start a grapple").Count + " declined, " + v.Log("Improved Grab \\(").Count + " tried"))
                .Build();
        }

        // -- Step 10: the battle start (R19, DR7, DR30, DR34, DR35; PHB p.64, p.76, p.83) --

        private const string SpotAtStart = "Spot at the battle start", HideAtStart = "Hide at the battle start";

        private static ScenarioBuilder Contact(string id, string title, params string[] covers)
            => Rules(id, title, covers).Covers("batch 17 step 10", "CMB-028").Awareness(AwarenessMode.Rule).RecordDice();

        /// <summary>How often a d20 of that context was rolled.</summary>
        private static Func<TraceView, ExpectResult> D20s(string context, int count) => v =>
        {
            int n = v.Of("dice").Count(e => (e.Str("ctx") ?? "").Contains(context));
            return n == count ? ExpectResult.Pass(n + " x " + context) : ExpectResult.Fail(n + " x " + context + ", expected " + count);
        };

        private static void NoteReason(ScenarioContext ctx, params string[] keys)
        {
            foreach (string key in keys)
            {
                AwarenessEntry e = ctx.Gm.BattleStartAwareness?.EntryOf(ctx.Get(key));
                Note(ctx, "reason " + key, e != null ? e.Reason + (e.Aware ? " aware" : " unaware") : "none");
            }
        }

        /// <summary>
        /// A dim room: 20% for a human, nothing for goblins, which have darkvision. Both goblins win their Hide checks against his one Spot check,
        /// so he sees neither and remembers no square, while both see him. One walks up to him at more than half its speed; that calls for a new
        /// Hide check at -5 against a new Spot check, and he finds it. The other has stayed where it is, hidden.
        /// </summary>
        private static ScenarioDef StartHiddenGoblins()
        {
            return Contact("rules/fs-start-hidden-goblins", "Goblins hide in dim light at the battle start; the one that moves is looked for again (PHB p.76)", "R19", "DR7", "PHB p.76", "PHB p.83")
                .Light(LightLevel.Shadowy)
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero", 5), 5, 10, Control.Ui)
                .Tweak("hero", c => { Sturdy(c); RulesScenarios.StripOffHand(c); Skill(c, "Listen", -60); })
                .Npc("near", "goblin_warrior", 10, 10, Control.Scripted)
                .Tweak("near", c => { Sturdy(c); c.Stats.CharacterName = "Near Goblin"; })
                .Npc("far", "goblin_warrior", 12, 13, Control.Idle)
                .Tweak("far", c => { Sturdy(c); c.Stats.CharacterName = "Far Goblin"; })
                .Initiative("near", "hero", "far")
                .Force(20, 15, HidingRules.HideDiceContext, -1)
                .Force(20, 5, HidingRules.SpotDiceContext, 1)
                .Force(20, 20, HidingRules.SpotDiceContext, -1)
                .Turn("near", 1, Notes("start", ctx =>
                {
                    NoteView(ctx, "near", "hero", "near");
                    NoteView(ctx, "far", "hero", "far");
                    NoteView(ctx, "back", "near", "hero");
                    NoteKnown(ctx, "known", "hero", "near");
                }), Step.Move(6, 10))
                .Turn("hero", 1, Notes("found", ctx => { NoteView(ctx, "near later", "hero", "near"); NoteView(ctx, "far later", "hero", "far"); }), Step.Attack("near"))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("He sees neither goblin, both see him", Expect.All(Fact("near", "unseen 50/50"), Fact("far", "unseen 50/50"), Fact("back", "seen 0/0"), Fact("known", "nothing")))
                .Expect("One Hide check for each goblin, one Spot check for the hero; one more of each for the move", Expect.All(D20s(HidingRules.HideDiceContext, 3), D20s(HidingRules.SpotDiceContext, 2)))
                .Expect("The one that moved is found, with a line", Expect.All(Fact("near later", "seen 20/20"), LogCount("Hero spots Near Goblin: Spot", 1)))
                .Expect("The other stays hidden, and nothing tells of it", Expect.All(Fact("far later", "unseen 50/50"), LogCount("spots Far Goblin", 0)))
                .Expect("He can strike the one he sees", Expect.Count("attack", e => e.Str("attacker") == "hero" && e.Str("target") == "near", 1, 1))
                .Build();
        }

        private static ScenarioDef StartBrightNoRoll()
        {
            return Contact("rules/fs-start-bright-no-roll", "In a lit room without cover nobody hides and nothing is rolled (PHB p.76)", "R19", "PHB p.76")
                .Light(LightLevel.Bright)
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero", 5), 5, 10, Control.Idle)
                .Tweak("hero", Sturdy)
                .Npc("goblin", "goblin_warrior", 10, 10, Control.Scripted)
                .Tweak("goblin", Sturdy)
                .Initiative("goblin", "hero")
                .Turn("goblin", 1, Notes("start", ctx => { NoteView(ctx, "view", "hero", "goblin"); NoteView(ctx, "back", "goblin", "hero"); }), Step.Move(7, 10))
                .Expect("Both see each other", Expect.All(Fact("view", "seen 0/0"), Fact("back", "seen 0/0")))
                .Expect("No Hide, no Spot, no line", Expect.All(D20s("Hide", 0), D20s("Spot", 0), LogCount(" spots ", 0)))
                .Build();
        }

        /// <summary>
        /// A gelatinous cube 15 ft. off in a lit room, never heard. The scout's Spot meets DC 15, the hero's does not: she sees it and warns him,
        /// but he does not see it for that. It creeps up beside him; he fails again. Its blow tells him what is there.
        /// </summary>
        private static ScenarioDef StartGelatinousCube()
        {
            return Contact("rules/fs-start-gelatinous-cube", "A gelatinous cube is noticed by Spot at DC 15, not by hearing (MM p.202)", "DR34", "DR35", "CHR-256", "MM p.202")
                .Light(LightLevel.Bright)
                .MaxRounds(2)
                .Pc("hero", Fighter("Hero", 5), 8, 10, Control.Idle)
                .Tweak("hero", c => { Sturdy(c); Skill(c, "Spot", -60); Skill(c, "Listen", 60); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Pc("scout", Fighter("Scout", 5), 4, 13, Control.Idle)
                .Tweak("scout", c => { Sturdy(c); Skill(c, "Spot", 60); Skill(c, "Listen", 60); })
                .Npc("cube", "gelatinous_cube", 11, 10, Control.Scripted)
                .Tweak("cube", Sturdy)
                .Initiative("cube", "hero", "scout")
                .Force(20, 19, null, -1)
                .Turn("cube", 1, Notes("start", ctx =>
                {
                    NoteReason(ctx, "hero", "scout");
                    NoteView(ctx, "hero view", "hero", "cube");
                    NoteView(ctx, "scout view", "scout", "cube");
                }), Step.Move(9, 10))
                .Turn("cube", 2, Notes("beside him", ctx => NoteView(ctx, "beside", "hero", "cube")), Step.Attack("hero"),
                    Notes("struck", ctx => NoteView(ctx, "struck", "hero", "cube")))
                .Expect("The scout spots it, the hero is warned", Expect.All(Fact("reason scout", "Spotted aware"), Fact("reason hero", "Warned aware"), LogCount("Awareness: Scout spots .*against DC 15", 1)))
                .Expect("She sees it, he does not", Expect.All(Fact("scout view", "seen 0/0"), Fact("hero view", "unseen 50/50")))
                .Expect("Nobody rolls Listen against it, nor it Move Silently", D20s("Move Silently at the battle start", 2))
                .Expect("He fails again when it comes beside him, and when it strikes", Expect.All(D20s(HidingRules.SpotDiceContext, 2), Fact("beside", "unseen 50/50")))
                .Expect("Its blow lands, and he sees it", v => v.Attacks("cube", "hero", false, 2).Any(a => a.Bool("hit")) ? Fact("struck", "seen 0/0")(v) : ExpectResult.Fail("no hit"))
                .Build();
        }

        /// <summary>A cloaker lies in a lit room like a cloak. The hero fails to notice it and is surprised; its first step in round 0 gives it away.</summary>
        private static ScenarioDef StartCloakerWaits()
        {
            return Contact("rules/fs-start-cloaker-waits", "A cloaker that nobody notices has the surprise round, and its move gives it away (MM p.36)", "DR35", "MM p.36", "PHB p.137")
                .Light(LightLevel.Bright)
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero", 5), 5, 10, Control.Idle)
                .Tweak("hero", c => { Sturdy(c); Skill(c, "Listen", 60); })
                .Npc("cloaker", "cloaker", 11, 10, Control.Scripted)
                .Tweak("cloaker", c => { Sturdy(c); Skill(c, "Listen", 60); })
                .Initiative("cloaker", "hero")
                .Force(20, 15, HideAtStart, -1)
                .Force(20, 10, SpotAtStart, -1)
                .Turn("cloaker", ScenarioBuilder.SurpriseRound, Notes("start", ctx => { NoteReason(ctx, "hero", "cloaker"); NoteView(ctx, "view", "hero", "cloaker"); }), Step.Move(8, 10),
                    Notes("moved", ctx => NoteView(ctx, "after", "hero", "cloaker")))
                .Expect("The cloaker heard him, he noticed nothing for all his ears", Expect.All(Fact("reason cloaker", "Heard aware"), Fact("reason hero", "NoOpponentAudible unaware")))
                .Expect("One Hide check, one Spot check", Expect.All(D20s(HideAtStart, 1), D20s(SpotAtStart, 1)))
                .Expect("The log tells him nothing of it", Expect.All(LogCount("Awareness: Hero hears no one\\.", 1), LogCount("Awareness: Hero.*[Cc]loaker", 0)))
                .Expect("He does not see it until it moves", Expect.All(Fact("view", "unseen 50/50"), Fact("after", "seen 0/0"), LogCount("no longer holds still", 1)))
                .Build();
        }

        /// <summary>The same cloaker does not stir, but moans in the surprise round: the hero, unnerved, now sees what it is.</summary>
        private static ScenarioDef StartCloakerMoans()
        {
            return Contact("rules/fs-start-cloaker-moans", "A cloaker that nobody notices gives itself away by its moan, a special attack (MM p.36)", "DR35", "MM p.36", "MM p.315")
                .Light(LightLevel.Bright)
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero", 5), 5, 10, Control.Idle)
                .Tweak("hero", c => { Sturdy(c); Skill(c, "Listen", 60); })
                .Npc("cloaker", "cloaker", 11, 10, Control.Scripted)
                .Tweak("cloaker", c => { Sturdy(c); Skill(c, "Listen", 60); })
                .Initiative("cloaker", "hero")
                .Force(20, 15, HideAtStart, -1)
                .Force(20, 10, SpotAtStart, -1)
                .Turn("cloaker", ScenarioBuilder.SurpriseRound, Notes("start", ctx => NoteView(ctx, "view", "hero", "cloaker")), Step.SonicAttack(null, "unnerve"),
                    Notes("moaned", ctx => { NoteView(ctx, "after", "hero", "cloaker"); Note(ctx, "square", ctx.Get("cloaker").GridPosition); }))
                .Expect("He does not see it at first", Fact("view", "unseen 50/50"))
                .Expect("It moans once, and he is unnerved", Expect.All(LogCount(@"Cloaker uses its Moan \(unnerve\)!", 1), v => v.Conds("hero", CombatConditionType.UnnervedByMoan).Any(e => e.Bool("added"))
                    ? ExpectResult.Pass("unnerved") : ExpectResult.Fail("not unnerved")))
                .Expect("Then he sees it, where it lay", Expect.All(Fact("after", "seen 0/0"), Fact("square", new Vector2Int(11, 10)), LogCount("no longer holds still", 1)))
                .Build();
        }

        /// <summary>A deafened wolf, on either side, 25 ft. from a foe that nobody could hear.</summary>
        private static ScenarioDef StartScentAware(bool ui)
        {
            ScenarioBuilder b = Contact(ui ? "rules/fs-start-scent-aware-ui" : "rules/fs-start-scent-aware-ai",
                    (ui ? "A player's" : "An AI-run") + " wolf smells a foe within 30 ft. at the battle start (MM p.314)", "DR30", "CRE-308", "MM p.314")
                .Light(LightLevel.Bright)
                .MaxRounds(1);
            if (ui)
                b.Pc("wolf", ActorSource.Npc("wolf_pack_hunter"), 5, 10, Control.Ui).Npc("quiet", "goblin_warrior", 10, 10, Control.Scripted);
            else
                b.Pc("quiet", Fighter("Quiet"), 5, 10, Control.Scripted).Npc("wolf", "wolf_pack_hunter", 10, 10, Control.Ai);
            return b
                .Tweak("wolf", Sturdy)
                .Tweak("quiet", c => { Sturdy(c); Skill(c, "Move Silently", 90); Skill(c, "Listen", -60); })
                .StartCondition("wolf", CombatConditionType.Deafened, -1)
                .Initiative("wolf", "quiet")
                .Turn("quiet", 1, Notes("reasons", ctx => NoteReason(ctx, "wolf", "quiet")))
                .Expect("The wolf's turn is " + (ui ? "a Ui" : "an AI") + " turn", Expect.Controller("wolf", ui ? "ui" : "ai"))
                .Expect("It smells its foe, which hears nothing", Expect.All(Fact("reason wolf", "Smelled aware"), Fact("reason quiet", "Unheard unaware")))
                .Expect("One Listen check: the wolf rolls none", D20s("Listen at the battle start", 1))
                .Expect("The line names the sense", LogCount("Awareness: .* smells .*, 25 ft away\\.", 1))
                .Build();
        }

        private static ScenarioDef StartScentWarnsSide()
        {
            return Contact("rules/fs-start-scent-warns-side", "A wolf that smells the party warns its pack, but not the unconscious one (DMG p.23, MM p.314)", "DR30", "DR34", "DMG p.23")
                .Light(LightLevel.Bright)
                .MaxRounds(1)
                .Pc("quiet", Fighter("Quiet"), 5, 10, Control.Scripted)
                .Tweak("quiet", c => { Sturdy(c); Skill(c, "Move Silently", 90); Skill(c, "Listen", -60); })
                .Npc("w1", "wolf_pack_hunter", 15, 12, Control.Idle)
                .Tweak("w1", c => { Sturdy(c); c.Stats.CharacterName = "Far Wolf"; })
                .Npc("w2", "wolf_pack_hunter", 10, 10, Control.Idle)
                .Tweak("w2", c => { Sturdy(c); c.Stats.CharacterName = "Near Wolf"; })
                .Npc("w3", "wolf_pack_hunter", 16, 8, Control.Idle)
                .Tweak("w3", c => { Sturdy(c); c.Stats.CharacterName = "Fallen Wolf"; })
                .StartCondition("w3", CombatConditionType.Unconscious, -1)
                .Initiative("w1", "w2", "quiet", "w3")
                .Turn("quiet", 1, Notes("reasons", ctx => NoteReason(ctx, "w1", "w2", "w3")))
                .Expect("The near wolf smells him", Fact("reason w2", "Smelled aware"))
                .Expect("The far one, 50 ft. off, is warned", Expect.All(Fact("reason w1", "Warned aware"), LogCount("Awareness: Far Wolf .*warned by its ally Near Wolf", 1)))
                .Expect("The unconscious one is not", Fact("reason w3", "Unconscious unaware"))
                .Build();
        }

        /// <summary>
        /// A grimlock 40 ft. off in a dim room underground. Its Hide check of 2 on the die beats the Spot check of 10 with the +10 its entry gives
        /// it there, and would not without.
        /// </summary>
        private static ScenarioDef StartGrimlockUnderground()
        {
            return Contact("rules/fs-start-grimlock-underground", "A grimlock's +10 on Hide underground hides it at the battle start (MM p.140)", "CHR-256", "R19", "MM p.140")
                .Light(LightLevel.Shadowy)
                .MaxRounds(1)
                .Pc("hero", Fighter("Hero", 5), 5, 10, Control.Idle)
                .Tweak("hero", c => { Sturdy(c); Skill(c, "Spot", 6 - c.Stats.GetSkillBonus("Spot")); })
                .Npc("grimlock", "grimlock", 13, 10, Control.Scripted)
                .Tweak("grimlock", Sturdy)
                .Initiative("grimlock", "hero")
                .Force(20, 2, HidingRules.HideDiceContext, -1)
                .Force(20, 10, HidingRules.SpotDiceContext, -1)
                .Turn("grimlock", 1, Notes("start", ctx =>
                {
                    CharacterController g = ctx.Get("grimlock");
                    Note(ctx, "setting", SkillSettingRules.Modifier(g, "Hide"));
                    Note(ctx, "loses without", 2 + g.Stats.GetSkillBonus("Hide") < 10 + 6 - 4);
                    Note(ctx, "wins with", 2 + SkillSettingRules.Bonus(g, "Hide") > 10 + 6 - 4);
                    NoteView(ctx, "view", "hero", "grimlock");
                }))
                .Expect("+10 underground, which decides the check", Expect.All(Fact("setting", 10), Fact("loses without", true), Fact("wins with", true)))
                .Expect("He does not see it", Fact("view", "unseen 50/50"))
                .Build();
        }
    }
}
#endif
