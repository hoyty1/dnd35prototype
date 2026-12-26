#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DND35e.Identifiers;

namespace Tests.Scenarios
{
    /// <summary>
    /// Combat basics batch step 1 (docs/designs/combat_basics.md: the condition terms; CMB-065, CMB-066, CMB-067, CMB-068,
    /// CMB-082, CMB-233, CMB-249). Each rule has an AI-actor scenario (the acting creature takes the NPC turn path, Scripted)
    /// and a Ui-actor one (a Ui PC acts through the PC callbacks), so PCs and NPCs are checked on the same rule.
    /// <list type="bullet">
    /// <item>rules/cb-blinded-still-threatens(-ui): a blinded creature takes no attack penalty of its own and gives its
    /// attackers no bonus (DMG p.300), and it still threatens, so it flanks with a partner (PHB p.137, p.153); it makes no
    /// attack of opportunity (every opponent has total concealment from it, PHB p.152).</item>
    /// <item>rules/cb-paralyzed-no-auto-crit(-ui): a hit on a paralyzed creature with a d20 of 10 is no critical hit (only a
    /// coup de grace is an automatic critical, PHB p.153; DMG p.301 gives a paralyzed creature no other crit rule).</item>
    /// <item>rules/cb-helpless-dex-zero(-ui): a helpless defender's Dexterity counts as 0 (-5) for AC and Reflex, and melee
    /// attacks against it get +4 (DMG p.301).</item>
    /// <item>rules/cb-fatigued-single-penalty(-ui): a fatigued attacker's attack falls by its lower Strength only, and a
    /// fatigued defender's AC by its lower Dexterity only (DMG p.301; no second penalty).</item>
    /// <item>rules/cb-coup-de-grace-adjacent-bow(-ui): a coup de grace with a longbow on an adjacent helpless foe is allowed
    /// (PHB p.153: a bow or crossbow if adjacent) and spends one arrow.</item>
    /// </list>
    /// Step 2 (the weapon terms; CMB-088, CMB-105, CMB-272, CMB-275, CMB-298, CHR-127):
    /// <list type="bullet">
    /// <item>rules/cb-range-exact-increment(-ui): a shortbow shot at exactly 60 ft (one full increment) takes -2, one at 55
    /// ft none (PHB p.114, p.134; CMB-298).</item>
    /// <item>rules/cb-dagger-melee-not-ranged(-ui): a dagger swung at an adjacent foe is a melee attack, not a ranged one
    /// (the mode comes from the attack, not the weapon's range increment; CMB-105).</item>
    /// <item>rules/cb-power-attack-light-weapon(-ui): Power Attack 2 with a dagger takes -2 on the attack and adds no
    /// damage (PHB p.98; CMB-088).</item>
    /// <item>rules/cb-longsword-two-hands(-ui): a longsword with the off hand empty is wielded in two hands: 1-1/2 x STR
    /// and Power Attack doubled; with a shield in the off hand, STR x1 and Power Attack x1 (PHB p.98, p.113; R6, CMB-272,
    /// CHR-127).</item>
    /// <item>rules/cb-gauntlet-two-weapon-one-hand(-ui): a longsword with the off hand empty and a spiked gauntlet in the
    /// Hands slot, in a two-weapon full attack: the main hand adds STR x1 and Power Attack x1, the gauntlet half STR and no
    /// Power Attack damage (PHB p.160, p.98, p.134; CMB-312).</item>
    /// </list>
    /// Step 3 (prone shooters; CMB-196, R1: PHB p.151 Table 8-5 note 3, a crossbow or shuriken only):
    /// <list type="bullet">
    /// <item>rules/cb-prone-archer-refused(-ui): a prone archer's longbow shot is refused before anything is spent (no
    /// attack, no arrow, the standard action left).</item>
    /// <item>rules/cb-prone-crossbow-allowed(-ui): a prone crossbowman shoots its loaded light crossbow and stays prone.</item>
    /// <item>rules/cb-prone-archer-stands-ai: a prone AI skeleton archer facing an archer stands up (its plan does not work
    /// prone), then shoots.</item>
    /// <item>rules/cb-prone-archer-tripped-by-aoo(-ui): an archer whose shot provokes a wolf's bite, which trips it, loses
    /// the shot: the sequence's re-check after the ranged attack of opportunity refuses the longbow.</item>
    /// <item>rules/cb-prone-confused-archer-caster(-ui): a prone, confused archer that rolls "attack the caster" (d% 05)
    /// stands up first, then shoots the confusion's source (D5; PHB p.212).</item>
    /// </list>
    /// Step 4 (feats with a parameter; CHR-008, CMB-010):
    /// <list type="bullet">
    /// <item>rules/cb-weapon-focus-other-weapon(-ui): a fighter with Weapon Focus (longsword) attacks with its longsword,
    /// then with a battleaxe: the battleaxe attack is 1 lower (PHB p.102: the feat applies with the named weapon only).</item>
    /// <item>rules/cb-improved-critical-keen-no-stack(-ui): a fighter with Improved Critical (longsword) and a +1 keen
    /// longsword threatens on 17-20, not 13-20: a d20 of 16 is no threat, a 17 is (PHB p.95, p.225).</item>
    /// <item>rules/cb-wolf-weapon-focus-bite(-ui): a wolf's bite attacks at +3, its Weapon Focus (bite) included (MM p.283).</item>
    /// <item>rules/cb-natural-full-attack-weapon-focus(-ui): a black bear's full attack with Weapon Focus (claw): claws +7,
    /// bite +1 (PHB p.102; MM p.269).</item>
    /// </list>
    /// Step 5 (proficiency feats; CHR-022):
    /// <list type="bullet">
    /// <item>rules/cb-exotic-proficiency-spiked-chain(-ui): a fighter's spiked chain attack takes -4 without Exotic Weapon
    /// Proficiency (spiked chain) and none with it (PHB p.94, p.113). The plan named a bastard sword; the game has none yet
    /// (ITM-125), so the spiked chain, an exotic weapon in ItemDatabase, stands in.</item>
    /// </list>
    /// Step 6 (natural attacks; CMB-077, CMB-140):
    /// <list type="bullet">
    /// <item>rules/cb-gore-with-greataxe(-ui): a minotaur's full attack is greataxe +9, greataxe +4, then its gore +4 as a
    /// secondary attack beside the weapon with half Strength (MM p.188-189, p.311-312).</item>
    /// <item>rules/cb-claw-vs-zombie-dr(-ui): a black bear's claws and bite get past a zombie's DR 5/slashing (MM p.312: a
    /// claw is piercing and slashing, a bite bludgeoning, piercing and slashing; MM p.266), so every hit deals its full
    /// damage.</item>
    /// <item>rules/cb-club-claw-troglodyte(-ui): a troglodyte's club in one hand (1x Strength), then a claw and the bite
    /// beside it (MM p.246, p.311-312; the step's review).</item>
    /// <item>rules/cb-xill-swords-claws: a xill's short swords, then both claws and the bite beside them, a claw's Improved
    /// Grab allowed to end the sequence (MM p.259, p.310-312).</item>
    /// </list>
    /// Step 7 (the touch attack terms; CMB-235, CMB-172, CMB-081):
    /// <list type="bullet">
    /// <item>rules/cb-ray-while-shaken(-ui): a shaken wizard's Ray of Enfeeblement rolls at -2 (DMG p.301; PHB p.151: the
    /// attack modifiers apply to every attack roll, a ray's included).</item>
    /// <item>rules/cb-trip-touch-with-bless(-ui): a blessed fighter's trip touch attack gets bless's +1 morale bonus
    /// (PHB p.205, p.158).</item>
    /// <item>rules/cb-touch-spell-flanking(-ui): a wizard holding only a light crossbow (which threatens nothing, so the
    /// weapon flank test fails) delivering Shocking Grasp to a dummy across from an ally flanks it, +2 (PHB p.153; the
    /// caster is armed by its touch, PHB p.141).</item>
    /// <item>rules/cb-invisible-touch-spell(-ui): an invisible wizard's Shocking Grasp at a goblin keeps the unseen
    /// attacker's +2 and the goblin's lost Dexterity bonus, both read before the cast ends the invisibility (PHB p.151
    /// Table 8-5, p.245; CastContext.UnseenAttackerAtBreak), and the invisibility ends.</item>
    /// </list>
    /// Step 8 (the one armed test, PHB p.139; CMB-135, CMB-268, CMB-279, CMB-194):
    /// <list type="bullet">
    /// <item>rules/cb-unarmed-provokes(-ui): an empty-handed fighter's unarmed attack on an armed orc provokes the orc's
    /// attack of opportunity, before the attack (PHB p.139; CMB-135).</item>
    /// <item>rules/cb-empty-hands-no-threat(-ui): an orc with empty hands (no Improved Unarmed Strike, no natural weapon)
    /// threatens nothing: a fighter leaving the square beside it provokes only the armed orc beside it too (PHB p.137,
    /// p.139; CMB-268).</item>
    /// <item>rules/cb-monk-unarmed-no-aoo(-ui): a monk's unarmed attack on an armed orc provokes nothing (Improved Unarmed
    /// Strike, PHB p.139, p.41).</item>
    /// <item>rules/cb-natural-weapon-aoo-not-bow(-ui): a lizardfolk holding a longbow threatens with its claws, and the
    /// attack of opportunity a fighter's move provokes is a claw, never the bow (PHB p.137, p.139; CMB-194).</item>
    /// <item>rules/cb-unarmed-rogue-flanks(-ui) (the step's review): an empty-handed rogue without Improved Unarmed Strike
    /// flanks an orc with an armed ally across it (PHB p.153: only the partner must threaten), so its punch gets +2 and
    /// sneak attack.</item>
    /// <item>rules/cb-held-charge-aoo(-ui) (the step's review): an empty-handed wizard holding Shocking Grasp threatens
    /// with it; an orc leaving its square takes the held charge's touch as the attack of opportunity (cost
    /// held-charge-delivery-aoo), and the hit discharges the spell (PHB p.139, p.141).</item>
    /// <item>rules/cb-held-charge-aoo-cast(-ui) (the step's review): a wizard casting beside an empty-handed goblin adept
    /// holding Shocking Grasp provokes its held-charge touch inside the wizard's own cast (a nested cast, no cast-stack
    /// violation); the touch misses, so the adept keeps the charge (PHB p.141).</item>
    /// <item>rules/cb-unarmed-sunder-provokes(-ui) (the step's review): an empty-handed fighter with Improved Sunder but
    /// no Improved Unarmed Strike sunders an armed orc's falchion: an unarmed attack, so it provokes the orc's attack of
    /// opportunity before the sunder (PHB p.139; CMB-279).</item>
    /// </list>
    /// Step 9 (line of effect between two creatures, R10; GRID-009, GRID-037; CreatureLineOfEffect):
    /// <list type="bullet">
    /// <item>rules/cb-wall-of-force-blocks-arrow(-ui): an archer cannot shoot a foe behind a Wall of Force across the field:
    /// total cover, no line of effect (PHB p.151, p.176, p.298); nothing is spent.</item>
    /// <item>rules/cb-wall-of-ice-blocks-ray-ai, -ui: a wizard's Ray of Enfeeblement cannot target an orc ringed by a Wall of
    /// Ice (PHB p.176, p.299). The AI-run wizard never aims at it and rays the orc in the open; the Ui wizard's click on the
    /// ringed orc is refused and its click on the open one casts.</item>
    /// <item>rules/cb-flier-over-wall-line-of-effect(-ui): over a 5-ft wall, an archer on the ground shoots a flier 15 ft
    /// up (the one line between the middles of the spaces passes over the wall's top), but has no line of effect to an orc on
    /// the ground behind the same wall (R10).</item>
    /// <item>rules/cb-charge-reach-behind-wall(-ui) (the step's review): a fighter with a longspear charges an orc standing
    /// just behind a Wall of Ice. The only squares in its reach lie across the wall, and no square from which it could
    /// attack has line of effect, so the charge is refused before anything is spent (PHB p.154, p.151).</item>
    /// <item>rules/cb-wall-blocks-arrow-ai-choice(-ui) (the step's review): an AI-run skeleton archer, with one foe ringed by
    /// a Wall of Force and one in the open, shoots only the one in the open (the owner rule of 2026-10-29: no AI attacker
    /// declares an attack it cannot make); the Ui archer's click on the ringed foe is refused, its click on the other one
    /// shoots.</item>
    /// </list>
    /// Step 10 (cover; CMB-237, CMB-238, CMB-269; R2, R10):
    /// <list type="bullet">
    /// <item>rules/cb-soft-cover-archer(-ui): a shot over an ally meets soft cover, +4 AC, against a shot in the open (PHB p.151; R2).</item>
    /// <item>rules/cb-reach-through-ally-cover(-ui): a longspear attack over an ally meets soft cover, +4 AC (PHB p.151: the
    /// ranged rule for a target not adjacent).</item>
    /// <item>rules/cb-cover-blocks-aoo(-ui): leaving a square where the mover has soft cover against a reacher provokes no
    /// attack of opportunity from it, only from a foe in the open (PHB p.151).</item>
    /// <item>rules/cb-into-melee-helpless-no-penalty(-ui): no -4 for a shot at a paralyzed orc beside an ally that nobody is
    /// attacking; -4 at an orc engaged with an ally (PHB p.140).</item>
    /// <item>rules/cb-flier-no-soft-cover(-ui): a flier hovering on the line gives no soft cover between two creatures on the
    /// ground (R10).</item>
    /// <item>rules/cb-breath-reflex-cover(-ui): a fire cone; the orc round a wall's corner gets +2 on its Reflex save, the
    /// one in the open none (PHB p.151).</item>
    /// <item>rules/cb-spell-cone-reflex-cover(-ui): the same layout with a wizard's Cone of Cold: the spell's open cast gives
    /// the cone's start, and the orc round the corner gets +2 on its Reflex save (PHB p.151).</item>
    /// <item>rules/cb-goblin-skills-from-mm (step 10b, CHR-067): an AI goblin's Listen +2 and Move Silently +5 are its MM
    /// p.133 totals from ranks plus a typed racial bonus, and its turn-start Listen check against an invisible wizard rolls
    /// d20 + 2: the forced 19 beats by 20 the DC of its words only with the +2, so the goblin pinpoints the wizard.</item>
    /// </list>
    /// Step 12 (standing up, first aid and the first stabilization roll; CMB-223, CMB-224, CMB-291):
    /// <list type="bullet">
    /// <item>rules/cb-stand-after-five-foot-step(-ui): a fighter takes a 5-foot step, drops prone (free) and stands up (a
    /// move action): a 5-foot step bars only movement over a distance, and standing moves none (PHB p.143-144; CMB-223).</item>
    /// <item>rules/cb-first-aid-stabilizes(-ui): a fighter gives first aid to its dying ally beside it, a standard action
    /// that provokes the orc beside it (Table 8-2): a forced Heal d20 of 1 fails (the ally stays dying), a forced 18 the
    /// next round succeeds and the ally is stable (PHB p.75-76, p.145; CMB-224).</item>
    /// <item>rules/cb-first-aid-ai-healer: an AI-run goblin adept with every slot spent (no castable cure) moves beside its
    /// dying goblin ally 3 squares off and gives it first aid, which stabilizes it (CMB-224).</item>
    /// <item>rules/cb-first-aid-ai-healer-ui: its Ui twin, a fighter that moves beside its dying ally and presses First
    /// Aid.</item>
    /// <item>rules/cb-first-aid-ai-healer-in-place, -step and -disabled (step 12 review): the same adept with its dying
    /// ally beside it (first aid in place, trace "FirstAid"), one square past touch reach (a 5-foot step, trace
    /// "step+FirstAid"), and, disabled at 0 hp (one action only), with the ally 3 squares off: no move to it, since no
    /// standard action would follow (trace "none").</item>
    /// <item>rules/cb-first-aid-patient-list(-ui): a fighter with two dying allies beside it gives first aid to the second
    /// one; the Ui turn picks it from the First Aid patient list.</item>
    /// <item>rules/cb-dying-first-roll-next-turn(-ui): a fighter that falls to -3 during its own turn makes no
    /// stabilization roll at the end of that turn; its first roll comes at the end of its next turn (PHB p.145;
    /// CMB-291).</item>
    /// </list>
    /// Step 13 (the run; CMB-202, AI-044; R5, R11; PHB p.144, p.99, MM p.312):
    /// <list type="bullet">
    /// <item>rules/cb-run-straight-line(-ui): a fighter (30 ft.) runs 95 ft. in a straight line, more than a double move;
    /// the line's own refusals: an orc in the row and a grease band (difficult terrain) on another line (Scripted: both
    /// runs are refused with nothing spent before the run that is done).</item>
    /// <item>rules/cb-run-loses-dex(-ui): two Dex 16 fighters run up to an orc each; the orc's attack meets the runner
    /// without the Run feat at an AC 3 lower (its Dexterity bonus lost, the Running condition) than the one with the feat;
    /// the condition ends when the runner's next turn starts.</item>
    /// <item>rules/cb-frightened-runs-ai: an AI goblin frightened by a fighter runs (four times its speed) rather than
    /// withdraws, since the run ends farther away (AI-044).</item>
    /// <item>rules/cb-frightened-runs-ui: a frightened Ui fighter picks Run from its restricted flight menu (D15).</item>
    /// <item>rules/cb-flier-runs(-ui): a fighter with a fly speed of 60 ft., 10 ft. up, runs level in a straight line
    /// diagonally across the map, 135 ft., more than a double fly move (MM p.312, R11).</item>
    /// <item>rules/cb-run-refused-in-fog(-ui): a Fog Cloud band hides where a runner is going: no run line across it, none
    /// for a creature standing in it, while a line clear of it runs (PHB p.144, p.232; step 13 review).</item>
    /// <item>rules/cb-delay-after-ally(-ui) (step 15, CMB-029, D2): a fighter delays to act after its ally: it acts right
    /// after the ally's turn in the same round (an attack: its actions are unspent), keeps its d20, takes the ally's count
    /// and holds that place next round (PHB p.160).</item>
    /// <item>rules/cb-delay-into-next-round(-ui): a fighter delays to act after the creature that acted first: no further
    /// turn this round; next round its delayed turn comes right after that creature, before the ally that had come first
    /// (the count rises; PHB p.160).</item>
    /// <item>rules/cb-delay-lost-at-own-count(-ui): a fighter waits until its own next count: the delayed action is lost
    /// there and it takes its regular turn, at the same count (PHB p.160).</item>
    /// <item>rules/cb-delay-ongoing-damage-moves(-ui): a fighter burning with Melf's Acid Arrow delays past the orc: the acid
    /// burns once in round 1 (not again on the delayed turn) and next round at its new count, after the orc's turn (R3).</item>
    /// <item>rules/cb-delay-lost-ends-concentration(-ui) (step 15 review): a wizard concentrating on Silent Image delays until
    /// its next count without concentrating: its suspended turn ends before that count and the image ends (PHB p.176).</item>
    /// <item>rules/cb-delay-flier-stalls(-ui) (step 15 review): an average flier 30 ft. up delays until its next count: its
    /// suspended turn ends before that count, it kept no forward speed and stalls (DMG p.20), once.</item>
    /// <item>rules/cb-delay-frightened-while-waiting(-ui) (step 15 review): a fighter frightened while it delays flees on its
    /// delayed turn (the compulsion pass runs again; PHB p.309): the AI's flight, or the Ui restricted menu.</item>
    /// </list>
    /// </summary>
    public static class CombatBasicsScenarios
    {
        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            yield return S("cb-blinded-still-threatens", () => BlindedStillThreatens(ui: false));
            yield return S("cb-blinded-still-threatens-ui", () => BlindedStillThreatens(ui: true));
            yield return S("cb-paralyzed-no-auto-crit", () => ParalyzedNoAutoCrit(ui: false));
            yield return S("cb-paralyzed-no-auto-crit-ui", () => ParalyzedNoAutoCrit(ui: true));
            yield return S("cb-helpless-dex-zero", () => HelplessDexZero(ui: false));
            yield return S("cb-helpless-dex-zero-ui", () => HelplessDexZero(ui: true));
            yield return S("cb-fatigued-single-penalty", () => FatiguedSinglePenalty(ui: false));
            yield return S("cb-fatigued-single-penalty-ui", () => FatiguedSinglePenalty(ui: true));
            yield return S("cb-coup-de-grace-adjacent-bow", () => CoupDeGraceAdjacentBow(ui: false));
            yield return S("cb-coup-de-grace-adjacent-bow-ui", () => CoupDeGraceAdjacentBow(ui: true));
            yield return S("cb-range-exact-increment", () => RangeExactIncrement(ui: false));
            yield return S("cb-range-exact-increment-ui", () => RangeExactIncrement(ui: true));
            yield return S("cb-dagger-melee-not-ranged", () => DaggerMeleeNotRanged(ui: false));
            yield return S("cb-dagger-melee-not-ranged-ui", () => DaggerMeleeNotRanged(ui: true));
            yield return S("cb-power-attack-light-weapon", () => PowerAttackLightWeapon(ui: false));
            yield return S("cb-power-attack-light-weapon-ui", () => PowerAttackLightWeapon(ui: true));
            yield return S("cb-longsword-two-hands", () => LongswordTwoHands(ui: false));
            yield return S("cb-longsword-two-hands-ui", () => LongswordTwoHands(ui: true));
            yield return S("cb-gauntlet-two-weapon-one-hand", () => GauntletTwoWeaponOneHand(ui: false));
            yield return S("cb-gauntlet-two-weapon-one-hand-ui", () => GauntletTwoWeaponOneHand(ui: true));
            yield return S("cb-prone-archer-refused", () => ProneArcherRefused(ui: false));
            yield return S("cb-prone-archer-refused-ui", () => ProneArcherRefused(ui: true));
            yield return S("cb-prone-crossbow-allowed", () => ProneCrossbowAllowed(ui: false));
            yield return S("cb-prone-crossbow-allowed-ui", () => ProneCrossbowAllowed(ui: true));
            yield return S("cb-prone-archer-stands-ai", ProneArcherStandsAi);
            yield return S("cb-prone-archer-tripped-by-aoo", () => ProneArcherTrippedByAoO(ui: false));
            yield return S("cb-prone-archer-tripped-by-aoo-ui", () => ProneArcherTrippedByAoO(ui: true));
            yield return S("cb-prone-confused-archer-caster", () => ProneConfusedArcherCaster(ui: false));
            yield return S("cb-prone-confused-archer-caster-ui", () => ProneConfusedArcherCaster(ui: true));
            yield return S("cb-weapon-focus-other-weapon", () => WeaponFocusOtherWeapon(ui: false));
            yield return S("cb-weapon-focus-other-weapon-ui", () => WeaponFocusOtherWeapon(ui: true));
            yield return S("cb-improved-critical-keen-no-stack", () => ImprovedCriticalKeenNoStack(ui: false));
            yield return S("cb-improved-critical-keen-no-stack-ui", () => ImprovedCriticalKeenNoStack(ui: true));
            yield return S("cb-wolf-weapon-focus-bite", () => WolfWeaponFocusBite(ui: false));
            yield return S("cb-wolf-weapon-focus-bite-ui", () => WolfWeaponFocusBite(ui: true));
            yield return S("cb-natural-full-attack-weapon-focus", () => NaturalFullAttackWeaponFocus(ui: false));
            yield return S("cb-natural-full-attack-weapon-focus-ui", () => NaturalFullAttackWeaponFocus(ui: true));
            yield return S("cb-exotic-proficiency-spiked-chain", () => ExoticProficiencySpikedChain(ui: false));
            yield return S("cb-exotic-proficiency-spiked-chain-ui", () => ExoticProficiencySpikedChain(ui: true));
            yield return S("cb-gore-with-greataxe", () => GoreWithGreataxe(ui: false));
            yield return S("cb-gore-with-greataxe-ui", () => GoreWithGreataxe(ui: true));
            yield return S("cb-claw-vs-zombie-dr", () => ClawVsZombieDr(ui: false));
            yield return S("cb-claw-vs-zombie-dr-ui", () => ClawVsZombieDr(ui: true));
            yield return S("cb-club-claw-troglodyte", () => ClubClawTroglodyte(ui: false));
            yield return S("cb-club-claw-troglodyte-ui", () => ClubClawTroglodyte(ui: true));
            yield return S("cb-xill-swords-claws", XillSwordsClaws);
            yield return S("cb-ray-while-shaken", () => RayWhileShaken(ui: false));
            yield return S("cb-ray-while-shaken-ui", () => RayWhileShaken(ui: true));
            yield return S("cb-trip-touch-with-bless", () => TripTouchWithBless(ui: false));
            yield return S("cb-trip-touch-with-bless-ui", () => TripTouchWithBless(ui: true));
            yield return S("cb-touch-spell-flanking", () => TouchSpellFlanking(ui: false));
            yield return S("cb-touch-spell-flanking-ui", () => TouchSpellFlanking(ui: true));
            yield return S("cb-invisible-touch-spell", () => InvisibleTouchSpell(ui: false));
            yield return S("cb-invisible-touch-spell-ui", () => InvisibleTouchSpell(ui: true));
            yield return S("cb-unarmed-provokes", () => UnarmedProvokes(ui: false));
            yield return S("cb-unarmed-provokes-ui", () => UnarmedProvokes(ui: true));
            yield return S("cb-empty-hands-no-threat", () => EmptyHandsNoThreat(ui: false));
            yield return S("cb-empty-hands-no-threat-ui", () => EmptyHandsNoThreat(ui: true));
            yield return S("cb-monk-unarmed-no-aoo", () => MonkUnarmedNoAoO(ui: false));
            yield return S("cb-monk-unarmed-no-aoo-ui", () => MonkUnarmedNoAoO(ui: true));
            yield return S("cb-natural-weapon-aoo-not-bow", () => NaturalWeaponAoONotBow(ui: false));
            yield return S("cb-natural-weapon-aoo-not-bow-ui", () => NaturalWeaponAoONotBow(ui: true));
            yield return S("cb-unarmed-rogue-flanks", () => UnarmedRogueFlanks(ui: false));
            yield return S("cb-unarmed-rogue-flanks-ui", () => UnarmedRogueFlanks(ui: true));
            yield return S("cb-held-charge-aoo", () => HeldChargeAoO(ui: false));
            yield return S("cb-held-charge-aoo-ui", () => HeldChargeAoO(ui: true));
            yield return S("cb-held-charge-aoo-cast", () => HeldChargeAoOCast(ui: false));
            yield return S("cb-held-charge-aoo-cast-ui", () => HeldChargeAoOCast(ui: true));
            yield return S("cb-unarmed-sunder-provokes", () => UnarmedSunderProvokes(ui: false));
            yield return S("cb-unarmed-sunder-provokes-ui", () => UnarmedSunderProvokes(ui: true));
            yield return S("cb-wall-of-force-blocks-arrow", () => WallOfForceBlocksArrow(ui: false));
            yield return S("cb-wall-of-force-blocks-arrow-ui", () => WallOfForceBlocksArrow(ui: true));
            yield return S("cb-wall-of-ice-blocks-ray-ai", () => WallOfIceBlocksRay(ui: false));
            yield return S("cb-wall-of-ice-blocks-ray-ui", () => WallOfIceBlocksRay(ui: true));
            yield return S("cb-flier-over-wall-line-of-effect", () => FlierOverWallLineOfEffect(ui: false));
            yield return S("cb-flier-over-wall-line-of-effect-ui", () => FlierOverWallLineOfEffect(ui: true));
            yield return S("cb-charge-reach-behind-wall", () => ChargeReachBehindWall(ui: false));
            yield return S("cb-charge-reach-behind-wall-ui", () => ChargeReachBehindWall(ui: true));
            yield return S("cb-wall-blocks-arrow-ai-choice", () => WallBlocksArrowChoice(ui: false));
            yield return S("cb-wall-blocks-arrow-ai-choice-ui", () => WallBlocksArrowChoice(ui: true));
            yield return S("cb-soft-cover-archer", () => SoftCoverArcher(ui: false));
            yield return S("cb-soft-cover-archer-ui", () => SoftCoverArcher(ui: true));
            yield return S("cb-reach-through-ally-cover", () => ReachThroughAllyCover(ui: false));
            yield return S("cb-reach-through-ally-cover-ui", () => ReachThroughAllyCover(ui: true));
            yield return S("cb-cover-blocks-aoo", () => CoverBlocksAoO(ui: false));
            yield return S("cb-cover-blocks-aoo-ui", () => CoverBlocksAoO(ui: true));
            yield return S("cb-into-melee-helpless-no-penalty", () => IntoMeleeHelplessNoPenalty(ui: false));
            yield return S("cb-into-melee-helpless-no-penalty-ui", () => IntoMeleeHelplessNoPenalty(ui: true));
            yield return S("cb-flier-no-soft-cover", () => FlierNoSoftCover(ui: false));
            yield return S("cb-flier-no-soft-cover-ui", () => FlierNoSoftCover(ui: true));
            yield return S("cb-breath-reflex-cover", () => BreathReflexCover(ui: false));
            yield return S("cb-breath-reflex-cover-ui", () => BreathReflexCover(ui: true));
            yield return S("cb-spell-cone-reflex-cover", () => SpellConeReflexCover(ui: false));
            yield return S("cb-spell-cone-reflex-cover-ui", () => SpellConeReflexCover(ui: true));
            yield return S("cb-goblin-skills-from-mm", GoblinSkillsFromMm);
            yield return S("cb-stand-after-five-foot-step", () => StandAfterFiveFootStep(ui: false));
            yield return S("cb-stand-after-five-foot-step-ui", () => StandAfterFiveFootStep(ui: true));
            yield return S("cb-first-aid-stabilizes", () => FirstAidStabilizes(ui: false));
            yield return S("cb-first-aid-stabilizes-ui", () => FirstAidStabilizes(ui: true));
            yield return S("cb-first-aid-ai-healer", FirstAidAiHealer);
            yield return S("cb-first-aid-ai-healer-ui", FirstAidAiHealerUi);
            yield return S("cb-first-aid-ai-healer-in-place", () => FirstAidAiHealerVariant("in-place", new Vector2Int(10, 9), false, "FirstAid"));
            yield return S("cb-first-aid-ai-healer-step", () => FirstAidAiHealerVariant("step", new Vector2Int(10, 8), false, "step+FirstAid"));
            yield return S("cb-first-aid-ai-healer-disabled", () => FirstAidAiHealerVariant("disabled", new Vector2Int(10, 7), true, "none"));
            yield return S("cb-first-aid-patient-list", () => FirstAidPatientList(ui: false));
            yield return S("cb-first-aid-patient-list-ui", () => FirstAidPatientList(ui: true));
            yield return S("cb-dying-first-roll-next-turn", () => DyingFirstRollNextTurn(ui: false));
            yield return S("cb-dying-first-roll-next-turn-ui", () => DyingFirstRollNextTurn(ui: true));
            yield return S("cb-run-straight-line", () => RunStraightLine(ui: false));
            yield return S("cb-run-straight-line-ui", () => RunStraightLine(ui: true));
            yield return S("cb-run-loses-dex", () => RunLosesDex(ui: false));
            yield return S("cb-run-loses-dex-ui", () => RunLosesDex(ui: true));
            yield return S("cb-frightened-runs-ai", FrightenedRunsAi);
            yield return S("cb-frightened-runs-ui", FrightenedRunsUi);
            yield return S("cb-flier-runs", () => FlierRuns(ui: false));
            yield return S("cb-flier-runs-ui", () => FlierRuns(ui: true));
            yield return S("cb-run-refused-in-fog", () => RunRefusedInFog(ui: false));
            yield return S("cb-run-refused-in-fog-ui", () => RunRefusedInFog(ui: true));
            yield return S("cb-tumble-past-two-threats", () => TumblePastTwoThreats(ui: false));
            yield return S("cb-tumble-past-two-threats-ui", () => TumblePastTwoThreats(ui: true));
            yield return S("cb-tumble-fail-provokes", () => TumbleFailProvokes(ui: false));
            yield return S("cb-tumble-fail-provokes-ui", () => TumbleFailProvokes(ui: true));
            yield return S("cb-tumble-through-enemy", () => TumbleThroughEnemy(ui: false));
            yield return S("cb-tumble-through-enemy-ui", () => TumbleThroughEnemy(ui: true));
            yield return S("cb-rogue-tumbles-ai", RogueTumblesAi);
            yield return S("cb-rogue-tumbles-ui", RogueTumblesUi);
            yield return S("cb-tumble-softens-fall", () => TumbleSoftensFall(ui: false));
            yield return S("cb-tumble-softens-fall-ui", () => TumbleSoftensFall(ui: true));
            yield return S("cb-flier-tumbles-no-surface", () => FlierTumblesNoSurface(ui: false));
            yield return S("cb-flier-tumbles-no-surface-ui", () => FlierTumblesNoSurface(ui: true));
            yield return S("cb-tumble-reach-then-through", () => TumbleReachThenThrough(ui: false));
            yield return S("cb-tumble-reach-then-through-ui", () => TumbleReachThenThrough(ui: true));
            yield return S("cb-tumble-through-two-second-fails", () => TumbleThroughTwoSecondFails(ui: false));
            yield return S("cb-tumble-through-two-second-fails-ui", () => TumbleThroughTwoSecondFails(ui: true));
            yield return S("cb-tumble-cube-blocks", TumbleCubeBlocks);
            yield return S("cb-delay-after-ally", () => DelayAfterAlly(ui: false));
            yield return S("cb-delay-after-ally-ui", () => DelayAfterAlly(ui: true));
            yield return S("cb-delay-into-next-round", () => DelayIntoNextRound(ui: false));
            yield return S("cb-delay-into-next-round-ui", () => DelayIntoNextRound(ui: true));
            yield return S("cb-delay-lost-at-own-count", () => DelayLostAtOwnCount(ui: false));
            yield return S("cb-delay-lost-at-own-count-ui", () => DelayLostAtOwnCount(ui: true));
            yield return S("cb-delay-ongoing-damage-moves", () => DelayOngoingDamageMoves(ui: false));
            yield return S("cb-delay-ongoing-damage-moves-ui", () => DelayOngoingDamageMoves(ui: true));
            yield return S("cb-delay-lost-ends-concentration", () => DelayLostEndsConcentration(ui: false));
            yield return S("cb-delay-lost-ends-concentration-ui", () => DelayLostEndsConcentration(ui: true));
            yield return S("cb-delay-flier-stalls", () => DelayFlierStalls(ui: false));
            yield return S("cb-delay-flier-stalls-ui", () => DelayFlierStalls(ui: true));
            yield return S("cb-delay-frightened-while-waiting", () => DelayFrightenedWhileWaiting(ui: false));
            yield return S("cb-delay-frightened-while-waiting-ui", () => DelayFrightenedWhileWaiting(ui: true));
            yield return S("cb-ready-attack-on-approach", () => ReadyAttackOnApproach(ui: false));
            yield return S("cb-ready-attack-on-approach-ui", () => ReadyAttackOnApproach(ui: true));
            yield return S("cb-ready-vs-charge-double", () => ReadyVsChargeDouble(ui: false));
            yield return S("cb-ready-vs-charge-double-ui", () => ReadyVsChargeDouble(ui: true));
            yield return S("cb-ready-disrupt-caster", () => ReadyDisruptCaster(ui: false));
            yield return S("cb-ready-disrupt-caster-ui", () => ReadyDisruptCaster(ui: true));
            yield return S("cb-readied-counterspell", () => ReadiedCounterspell(ui: false));
            yield return S("cb-readied-counterspell-ui", () => ReadiedCounterspell(ui: true));
            yield return S("cb-ready-on-attack", () => ReadyOnAttack(ui: false));
            yield return S("cb-ready-on-attack-ui", () => ReadyOnAttack(ui: true));
            yield return S("cb-ready-on-move", () => ReadyOnMove(ui: false));
            yield return S("cb-ready-on-move-ui", () => ReadyOnMove(ui: true));
            yield return S("cb-ready-next-round-lost-turn", () => ReadyNextRoundLostTurn(ui: false));
            yield return S("cb-ready-next-round-lost-turn-ui", () => ReadyNextRoundLostTurn(ui: true));
            yield return S("cb-ready-lapses", () => ReadyLapses(ui: false));
            yield return S("cb-ready-lapses-ui", () => ReadyLapses(ui: true));
            yield return S("cb-ready-kills-mover", () => ReadyKillsMover(ui: false));
            yield return S("cb-ready-kills-mover-ui", () => ReadyKillsMover(ui: true));
            yield return S("cb-ready-flier-dives-into-reach", () => ReadyFlierDivesIntoReach(ui: false));
            yield return S("cb-ready-flier-dives-into-reach-ui", () => ReadyFlierDivesIntoReach(ui: true));
            yield return S("cb-ready-spell-on-attack", () => ReadySpellOnAttack(ui: false));
            yield return S("cb-ready-spell-on-attack-ui", () => ReadySpellOnAttack(ui: true));
            yield return S("cb-ready-daze-on-cast", () => ReadyDazeOnCast(ui: false));
            yield return S("cb-ready-daze-on-cast-ui", () => ReadyDazeOnCast(ui: true));
            yield return S("cb-ready-daze-on-attack", () => ReadyDazeOnAttack(ui: false));
            yield return S("cb-ready-daze-on-attack-ui", () => ReadyDazeOnAttack(ui: true));
            yield return S("cb-ready-daze-stops-charge", () => ReadyDazeStopsCharge(ui: false));
            yield return S("cb-ready-daze-stops-charge-ui", () => ReadyDazeStopsCharge(ui: true));
            yield return S("cb-ready-drops-caster", () => ReadyDropsCaster(ui: false));
            yield return S("cb-ready-drops-caster-ui", () => ReadyDropsCaster(ui: true));
            yield return S("cb-ready-drops-attacker", () => ReadyDropsAttacker(ui: false));
            yield return S("cb-ready-drops-attacker-ui", () => ReadyDropsAttacker(ui: true));
            yield return S("cb-ready-drops-tripper", () => ReadyDropsTripper(ui: false));
            yield return S("cb-ready-drops-tripper-ui", () => ReadyDropsTripper(ui: true));
            yield return S("cb-ready-drops-stepper", () => ReadyDropsStepper(ui: false));
            yield return S("cb-ready-drops-stepper-ui", () => ReadyDropsStepper(ui: true));
            yield return S("cb-ready-readier-dies", () => ReadyReadierDies(ui: false));
            yield return S("cb-ready-readier-dies-ui", () => ReadyReadierDies(ui: true));
            // Step 17: the PC's Ready panel, the readied-action prompt, and the AI's choice (D1, D3).
            yield return S("cb-ground-fighter-readies-vs-flier-ai", () => GroundFighterReadiesVsFlier(ui: false));
            yield return S("cb-ground-fighter-readies-vs-flier-ui", () => GroundFighterReadiesVsFlier(ui: true));
            yield return S("cb-ready-vs-charge-ai", () => ReadyVsChargeAi(ui: false));
            yield return S("cb-ready-vs-charge-ai-ui", () => ReadyVsChargeAi(ui: true));
            yield return S("cb-ready-counterspell-ai", () => ReadyCounterspellAi(ui: false));
            yield return S("cb-ready-counterspell-ai-ui", () => ReadyCounterspellAi(ui: true));
            yield return S("cb-ready-panel-approach-ui", () => ReadyPanelApproach(take: true));
            yield return S("cb-ready-panel-decline-ui", () => ReadyPanelApproach(take: false));
            yield return S("cb-ready-panel-disrupt-caster-ui", () => ReadyPanelDisruptCaster());
            yield return S("cb-ready-panel-counterspell-ui", () => ReadyPanelCounterspell());
            yield return S("cb-ready-refused-while-grappling", () => ReadyRefusedWhileGrappling(ui: false));
            yield return S("cb-ready-refused-while-grappling-ui", () => ReadyRefusedWhileGrappling(ui: true));
            yield return S("cb-ready-decline-reasked-ui", () => ReadyDeclineReasked());
            // Step 18: Spring Attack and Shot on the Run (CMB-023).
            yield return S("cb-spring-attack-no-aoo-from-target", () => SpringAttackNoAoOFromTarget(ui: false));
            yield return S("cb-spring-attack-no-aoo-from-target-ui", () => SpringAttackNoAoOFromTarget(ui: true));
            yield return S("cb-spring-attack-heavy-armor-refused", () => SpringAttackHeavyArmorRefused(ui: false));
            yield return S("cb-spring-attack-heavy-armor-refused-ui", () => SpringAttackHeavyArmorRefused(ui: true));
            yield return S("cb-shot-on-the-run", () => ShotOnTheRun(ui: false));
            yield return S("cb-shot-on-the-run-ui", () => ShotOnTheRun(ui: true));
            yield return S("cb-spring-attack-ai", () => SpringAttackAi(ui: false));
            yield return S("cb-spring-attack-ai-ui", () => SpringAttackAi(ui: true));
            yield return S("cb-spring-attack-flier", () => SpringAttackFlier());
            yield return S("cb-spring-attack-sphere-ai", () => SpringAttackSphereAi(ui: false));
            yield return S("cb-spring-attack-sphere-ai-ui", () => SpringAttackSphereAi(ui: true));
            // Step 19: Whirlwind Attack, Manyshot and Stunning Fist (CMB-022).
            yield return S("cb-whirlwind-each-adjacent", () => WhirlwindEachAdjacent(ui: false));
            yield return S("cb-whirlwind-each-adjacent-ui", () => WhirlwindEachAdjacent(ui: true));
            yield return S("cb-manyshot-two-arrows", () => ManyshotTwoArrows(ui: false));
            yield return S("cb-manyshot-two-arrows-ui", () => ManyshotTwoArrows(ui: true));
            yield return S("cb-stunning-fist-save", () => StunningFistSave(ui: false));
            yield return S("cb-stunning-fist-save-ui", () => StunningFistSave(ui: true));
            yield return S("cb-monk-stunning-fist-ai", () => MonkStunningFistAi(ui: false));
            yield return S("cb-monk-stunning-fist-ai-ui", () => MonkStunningFistAi(ui: true));
            yield return S("cb-whirlwind-ai", () => WhirlwindAi(ui: false));
            yield return S("cb-whirlwind-ai-ui", () => WhirlwindAi(ui: true));
            yield return S("cb-manyshot-ai", () => ManyshotAi(ui: false));
            yield return S("cb-manyshot-ai-ui", () => ManyshotAi(ui: true));
            // Step 20: grapple entry (CMB-260, CMB-294, CMB-121).
            yield return S("cb-grapple-hold-damage", () => GrappleHoldDamage(ui: false));
            yield return S("cb-grapple-hold-damage-ui", () => GrappleHoldDamage(ui: true));
            yield return S("cb-grapple-entry-provokes-others", () => GrappleEntryProvokesOthers(ui: false));
            yield return S("cb-grapple-entry-provokes-others-ui", () => GrappleEntryProvokesOthers(ui: true));
            yield return S("cb-join-grapple", () => JoinGrapple(ui: false));
            yield return S("cb-join-grapple-ui", () => JoinGrapple(ui: true));
            // Step 21: attacks inside a grapple (CMB-145, CMB-189, CMB-297, CMB-295, CMB-033).
            yield return S("cb-grapple-attack-minus-four", () => GrappleAttackMinusFour(ui: false));
            yield return S("cb-grapple-attack-minus-four-ui", () => GrappleAttackMinusFour(ui: true));
            yield return S("cb-pc-pounce-grab-continues", () => PcPounceGrabContinues(ui: false));
            yield return S("cb-pc-pounce-grab-continues-ui", () => PcPounceGrabContinues(ui: true));
            yield return S("cb-arrow-into-grapple-random", () => ArrowIntoGrappleRandom(ui: false));
            yield return S("cb-arrow-into-grapple-random-ui", () => ArrowIntoGrappleRandom(ui: true));
            yield return S("cb-ray-into-grapple-random", () => RayIntoGrappleRandom(ui: false));
            yield return S("cb-ray-into-grapple-random-ui", () => RayIntoGrappleRandom(ui: true));
            yield return S("cb-grappled-caster-component", () => GrappledCasterComponent(ui: false));
            yield return S("cb-grappled-caster-component-ui", () => GrappledCasterComponent(ui: true));
            // Step 22: start/complete full-round action (CMB-278, SPL-168).
            yield return S("cb-staggered-reload-heavy-crossbow", () => StaggeredReloadHeavyCrossbow(ui: false));
            yield return S("cb-staggered-reload-heavy-crossbow-ui", () => StaggeredReloadHeavyCrossbow(ui: true));
            yield return S("cb-slowed-coup-de-grace", () => SlowedCoupDeGrace(ui: false));
            yield return S("cb-slowed-coup-de-grace-ui", () => SlowedCoupDeGrace(ui: true));
            yield return S("cb-slowed-start-cast", () => SlowedStartCast(ui: false));
            yield return S("cb-slowed-start-cast-ui", () => SlowedStartCast(ui: true));
            yield return S("cb-started-cast-lost-to-damage", () => StartedCastLostToDamage());
            // Step 22b: awareness at the battle start by hearing (CMB-028; R8, R9, D6-D8).
            yield return S("cb-awareness-goblins-unheard", () => AwarenessGoblinsUnheard(ui: false));
            yield return S("cb-awareness-goblins-unheard-ui", () => AwarenessGoblinsUnheard(ui: true));
            yield return S("cb-awareness-plate-party-heard", () => AwarenessPlatePartyHeard(ui: false));
            yield return S("cb-awareness-plate-party-heard-ui", () => AwarenessPlatePartyHeard(ui: true));
            yield return S("cb-awareness-deafened", () => AwarenessDeafened(ui: false));
            yield return S("cb-awareness-deafened-ui", () => AwarenessDeafened(ui: true));
            yield return S("cb-awareness-scripted-list", AwarenessScriptedList);
            yield return S("cb-awareness-negative-move-silently", () => AwarenessNegativeMoveSilently(ui: false));
            yield return S("cb-awareness-negative-move-silently-ui", () => AwarenessNegativeMoveSilently(ui: true));
            yield return S("cb-awareness-incorporeal-unheard", () => AwarenessIncorporealUnheard(ui: false));
            yield return S("cb-awareness-incorporeal-unheard-ui", () => AwarenessIncorporealUnheard(ui: true));
            // Step 22d: awareness shared within a side (CMB-028; the owner's answer of 2026-12-21, "share awareness").
            yield return S("cb-awareness-shared-one-hearer", () => AwarenessSharedOneHearer(ui: false));
            yield return S("cb-awareness-shared-one-hearer-ui", () => AwarenessSharedOneHearer(ui: true));
            yield return S("cb-awareness-shared-both-sides-no-surprise", () => AwarenessSharedBothSidesNoSurprise(ui: false));
            yield return S("cb-awareness-shared-both-sides-no-surprise-ui", () => AwarenessSharedBothSidesNoSurprise(ui: true));
            yield return S("cb-awareness-shared-unconscious-ally", () => AwarenessSharedUnconsciousAlly(ui: false));
            yield return S("cb-awareness-shared-unconscious-ally-ui", () => AwarenessSharedUnconsciousAlly(ui: true));
            // Step 22c: the surprise round (CMB-028; R7).
            yield return S("cb-surprise-aware-act-single-action", () => SurpriseAwareActSingleAction(ui: false));
            yield return S("cb-surprise-aware-act-single-action-ui", () => SurpriseAwareActSingleAction(ui: true));
            yield return S("cb-no-surprise-when-all-aware", () => NoSurpriseWhenAllAware(ui: false));
            yield return S("cb-no-surprise-when-all-aware-ui", () => NoSurpriseWhenAllAware(ui: true));
            yield return S("cb-surprised-flat-footed-until-turn", () => SurprisedFlatFootedUntilTurn(ui: false));
            yield return S("cb-surprised-flat-footed-until-turn-ui", () => SurprisedFlatFootedUntilTurn(ui: true));
            yield return S("cb-surprise-charge-at-speed", () => SurpriseChargeAtSpeed(ui: false));
            yield return S("cb-surprise-charge-at-speed-ui", () => SurpriseChargeAtSpeed(ui: true));
            yield return S("cb-surprise-ready-then-fire", () => SurpriseReadyThenFire(ui: false));
            yield return S("cb-surprise-ready-then-fire-ui", () => SurpriseReadyThenFire(ui: true));
            yield return S("cb-surprise-ready-names-unaware", () => SurpriseReadyNamesUnaware(ui: false));
            yield return S("cb-surprise-ready-names-unaware-ui", () => SurpriseReadyNamesUnaware(ui: true));
            yield return S("cb-surprise-delay-after-unaware", () => SurpriseDelayAfterUnaware(ui: false));
            yield return S("cb-surprise-delay-after-unaware-ui", () => SurpriseDelayAfterUnaware(ui: true));
            yield return S("cb-formian-hive-awareness", () => FormianHiveAwareness(ui: false));
            yield return S("cb-formian-hive-awareness-ui", () => FormianHiveAwareness(ui: true));
            yield return S("cb-minotaur-unaware-not-flat-footed", () => MinotaurUnawareNotFlatFooted(ui: false));
            yield return S("cb-minotaur-unaware-not-flat-footed-ui", () => MinotaurUnawareNotFlatFooted(ui: true));
        }

        private static ScenarioDef S(string name, Func<ScenarioDef> build) => ScenarioCatalog.Safe("CombatBasicsScenarios rules/" + name, build);

        // -- Helpers --

        private const string FactPrefix = "fact:";

        private static void Fact(ScenarioContext ctx, string key, object value)
            => ctx.Note(FactPrefix + key + "=" + Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture));

        private static string FactOf(TraceView v, string key)
        {
            string prefix = FactPrefix + key + "=";
            TraceEvent note = v.Of("note").LastOrDefault(e => (e.Str("text") ?? "").StartsWith(prefix, StringComparison.Ordinal));
            return note != null ? note.Str("text").Substring(prefix.Length) : null;
        }

        private static int FactInt(TraceView v, string key)
            => int.TryParse(FactOf(v, key), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int n) ? n : int.MinValue;

        private static Func<TraceView, ExpectResult> FactIs(string key, object want)
            => v =>
            {
                string got = FactOf(v, key);
                string w = Convert.ToString(want, System.Globalization.CultureInfo.InvariantCulture);
                if (got == null)
                    return ExpectResult.Inconclusive("no fact " + key);
                return got == w ? ExpectResult.Pass(key + "=" + got) : ExpectResult.Fail(key + "=" + got + ", expected " + w);
            };

        private static void Sturdy(CharacterController c)
        {
            c.Stats.AdjustMaxHP(200);
            c.Stats.CurrentHP += 200;
        }

        private static void Ready(CharacterController c)
        {
            RulesScenarios.StripOffHand(c);
            Sturdy(c);
        }

        private static global::Inventory Inv(CharacterController c)
        {
            InventoryComponent comp = c != null ? c.GetComponent<InventoryComponent>() : null;
            return comp != null ? comp.CharacterInventory : null;
        }

        /// <summary>Puts <paramref name="weapon"/> in the main hand (nothing in the off hand) and <paramref name="ammoCount"/> pieces of <paramref name="ammo"/> in the pack.</summary>
        internal static void Wield(CharacterController c, ItemID weapon, ItemID ammo, int ammoCount)
        {
            global::Inventory inv = Inv(c);
            if (inv == null)
                return;
            if (inv.GeneralSlots != null)
                for (int i = 0; i < inv.GeneralSlots.Length; i++)
                    if (inv.GeneralSlots[i] != null && (inv.GeneralSlots[i].IsWeapon || inv.GeneralSlots[i].IsAmmunition))
                        inv.GeneralSlots[i] = null;
            inv.RightHandSlot = ItemDatabase.CloneItem(weapon);
            inv.LeftHandSlot = null;
            inv.HandsSlot = null;
            ItemData pieces = ItemDatabase.CloneItem(ammo);
            pieces.Quantity = ammoCount;
            inv.AddItem(pieces);
            inv.RecalculateStats();
        }

        /// <summary>Puts <paramref name="weapon"/> in the main hand with nothing in the off hand and no other weapon in the pack.</summary>
        internal static void WieldMelee(CharacterController c, ItemID weapon)
        {
            global::Inventory inv = Inv(c);
            if (inv == null)
                return;
            if (inv.GeneralSlots != null)
                for (int i = 0; i < inv.GeneralSlots.Length; i++)
                    if (inv.GeneralSlots[i] != null && (inv.GeneralSlots[i].IsWeapon || inv.GeneralSlots[i].IsAmmunition))
                        inv.GeneralSlots[i] = null;
            inv.RightHandSlot = ItemDatabase.CloneItem(weapon);
            inv.LeftHandSlot = null;
            inv.HandsSlot = null;
            inv.RecalculateStats();
        }

        /// <summary>True when the "; "-joined damage terms of <paramref name="atk"/> list <paramref name="term"/> ("label:value").</summary>
        private static bool HasDamageTerm(TraceEvent atk, string term)
            => (atk.Str("dmgTerms") ?? string.Empty).Split(new[] { "; " }, StringSplitOptions.RemoveEmptyEntries).Contains(term);

        /// <summary>True when any damage term of <paramref name="atk"/> starts with <paramref name="label"/>.</summary>
        private static bool HasDamageLabel(TraceEvent atk, string label)
            => (atk.Str("dmgTerms") ?? string.Empty).Split(new[] { "; " }, StringSplitOptions.RemoveEmptyEntries).Any(t => t.StartsWith(label + ":", StringComparison.Ordinal));

        private static int Arrows(CharacterController c)
        {
            global::Inventory inv = Inv(c);
            return inv != null ? inv.GetTotalAmmoCount(AmmunitionType.Arrow) : -1;
        }

        private static TraceEvent FirstAttack(TraceView v, string by, string target, int? round = null)
            => v.Attacks(by, target, aoo: false, round: round).FirstOrDefault();

        /// <summary>The attack modifier net of the flanking bonus (the trace's mod is the roll's total less the die).</summary>
        private static int NetMod(TraceEvent atk) => atk.Int("mod") - atk.Int("flankBonus");

        // -- rules/cb-blinded-still-threatens, -ui (CMB-067, CMB-082) --

        /// <summary>
        /// AI: the hero (a sturdy fighter 2, idle) at (10,10); three Scripted orc warriors attack it: "blind" (blinded) at
        /// (11,10), "flanker" at (9,10) across from it, "sighted" at (10,11). The flanker flanks because the blinded orc
        /// threatens; the blinded orc's attack modifier, net of flanking, equals the sighted orc's (no -2); the blinded orc
        /// threatens the hero but can make no attack of opportunity. Ui: the Ui hero at (10,10) attacks the blinded orc at
        /// (11,10) in round 1, with a blinded ally (idle) at (12,10) across from it, and the sighted orc at (10,11) in round 2:
        /// the first attack flanks (the blinded ally threatens), and net of flanking the two modifiers are equal (no +2
        /// against a blinded defender).
        /// </summary>
        private static ScenarioDef BlindedStillThreatens(bool ui)
        {
            string id = ui ? "rules/cb-blinded-still-threatens-ui" : "rules/cb-blinded-still-threatens";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter flanks with a blinded ally and gets no bonus against a blinded orc"
                    : "A blinded orc threatens, flanks for its partner and attacks with no penalty") + " (DMG p.300; CMB-067, CMB-082)")
                .Tags("rules", "conditions", "combat-basics")
                .Covers("CMB-067", "CMB-082", "DMG p.300", "PHB p.137", "PHB p.152", "PHB p.153", "PC_NPC_PARITY")
                .MaxRounds(ui ? 2 : 1)
                .Npc("blind", "orc_warrior", 11, 10, ui ? Control.Idle : Control.Scripted)
                .Npc("sighted", "orc_warrior", 10, 11, ui ? Control.Idle : Control.Scripted)
                .Npc("watcher", "orc_warrior", 18, 18, Control.Idle)
                .StartCondition("blind", CombatConditionType.Blinded, -1)
                .Tweak("blind", Sturdy)
                .Tweak("sighted", Sturdy);
            if (ui)
            {
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, Control.Ui)
                    .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 2)), 12, 10, Control.Idle)
                    .Tweak("hero", Ready)
                    .Tweak("ally", Ready)
                    .StartCondition("ally", CombatConditionType.Blinded, -1)
                    .Initiative("hero", "ally", "blind", "sighted", "watcher")
                    .Turn("hero", 1,
                        Step.Assert("the blinded ally threatens the blinded orc (CMB-082)", ctx =>
                        {
                            bool threatens = CombatUtils.IsThreatening(ctx.Get("ally"), ctx.Get("blind"));
                            Fact(ctx, "allyThreatens", threatens);
                            return threatens;
                        }),
                        Step.Attack("blind"))
                    .Turn("hero", 2, Step.Attack("sighted"))
                    .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                    .Expect("The blinded ally threatens (PHB p.137, DMG p.300)", FactIs("allyThreatens", true))
                    .Expect("The hero flanks the blinded orc with its blinded ally (PHB p.153; CMB-082)", v =>
                    {
                        TraceEvent a = FirstAttack(v, "hero", "blind", 1);
                        if (a == null) return ExpectResult.Fail("no attack by the hero on the blinded orc in round 1");
                        return a.Bool("flank") && a.Int("flankBonus") == 2
                            ? ExpectResult.Pass("flank +2", a.Seq) : ExpectResult.Fail("flank=" + a.Bool("flank") + " bonus=" + a.Int("flankBonus"), a.Seq);
                    })
                    .Expect("No +2 against a blinded defender: net of flanking, the modifiers against both orcs are equal (CMB-067)", v =>
                    {
                        TraceEvent a = FirstAttack(v, "hero", "blind", 1), s = FirstAttack(v, "hero", "sighted", 2);
                        if (a == null || s == null) return ExpectResult.Fail("missing attack (blind " + (a != null) + ", sighted " + (s != null) + ")");
                        return NetMod(a) == NetMod(s)
                            ? ExpectResult.Pass("net mod " + NetMod(a), a.Seq) : ExpectResult.Fail("blind net " + NetMod(a) + ", sighted net " + NetMod(s), a.Seq);
                    });
            }
            else
            {
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, Control.Idle)
                    .Npc("flanker", "orc_warrior", 9, 10, Control.Scripted)
                    .Tweak("hero", Ready)
                    .Initiative("blind", "flanker", "sighted", "hero", "watcher")
                    .Turn("blind", 1,
                        // Blinded from the start, it has never noticed the hero; a creature attacks only a square it believes in (batch 17 step 8).
                        Step.Assert("the blinded orc knows the hero's square", ctx => { LastKnownPositionTracker.Ensure(ctx.Get("blind")).Pinpoint(ctx.Get("hero")); return true; }),
                        Step.Assert("the blinded orc threatens the hero and can make no attack of opportunity", ctx =>
                        {
                            CharacterController blind = ctx.Get("blind"), hero = ctx.Get("hero");
                            bool threatens = CombatUtils.IsThreatening(blind, hero);
                            bool squares = ThreatSystem.GetThreatenedSquares(blind, log: false).Count > 0;
                            bool aoo = ThreatSystem.CanMakeAoO(blind);
                            Fact(ctx, "blindThreatens", threatens && squares);
                            Fact(ctx, "blindCanAoO", aoo);
                            return threatens && squares && !aoo;
                        }),
                        Step.Attack("hero"))
                    .Turn("flanker", 1, Step.Attack("hero"))
                    .Turn("sighted", 1, Step.Attack("hero"))
                    .Expect("The blinded orc threatens the hero (PHB p.137; CMB-082)", FactIs("blindThreatens", true))
                    .Expect("The blinded orc makes no attack of opportunity (PHB p.152)", FactIs("blindCanAoO", false))
                    .Expect("The flanker flanks the hero with the blinded orc (PHB p.153; CMB-082)", v =>
                    {
                        TraceEvent a = FirstAttack(v, "flanker", "hero", 1);
                        if (a == null) return ExpectResult.Fail("no attack by the flanker");
                        return a.Bool("flank") && a.Int("flankBonus") == 2
                            ? ExpectResult.Pass("flank +2", a.Seq) : ExpectResult.Fail("flank=" + a.Bool("flank") + " bonus=" + a.Int("flankBonus"), a.Seq);
                    })
                    .Expect("No attack penalty for the blinded orc: net of flanking, its modifier equals the sighted orc's (CMB-067)", v =>
                    {
                        TraceEvent a = FirstAttack(v, "blind", "hero", 1), s = FirstAttack(v, "sighted", "hero", 1);
                        if (a == null || s == null) return ExpectResult.Fail("missing attack (blind " + (a != null) + ", sighted " + (s != null) + ")");
                        return NetMod(a) == NetMod(s)
                            ? ExpectResult.Pass("net mod " + NetMod(a), a.Seq) : ExpectResult.Fail("blind net " + NetMod(a) + ", sighted net " + NetMod(s), a.Seq);
                    });
            }
            return b.Build();
        }

        // -- rules/cb-paralyzed-no-auto-crit, -ui (CMB-065) --

        /// <summary>
        /// Every d20 is forced to 10 (a hit, no threat). AI: a Scripted orc warrior at (11,10) attacks the paralyzed hero
        /// (a fighter 2) at (10,10); a far idle PC keeps the party up. Ui: the Ui hero at (10,10) attacks a paralyzed orc at
        /// (11,10); a far idle orc keeps the fight going. The hit is no critical and no automatic-critical note is logged.
        /// </summary>
        private static ScenarioDef ParalyzedNoAutoCrit(bool ui)
        {
            string id = ui ? "rules/cb-paralyzed-no-auto-crit-ui" : "rules/cb-paralyzed-no-auto-crit";
            string attacker = ui ? "hero" : "orc", target = ui ? "orc" : "hero";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter's" : "A Scripted orc's") + " hit on a paralyzed creature with a d20 of 10 is no critical (PHB p.153, DMG p.301; CMB-065)")
                .Tags("rules", "conditions", "combat-basics")
                .Covers("CMB-065", "DMG p.301", "PHB p.153", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, ui ? Control.Ui : Control.Idle)
                .Pc("reserve", ActorSource.Stats(() => RulesScenarios.Fighter("Reserve", 2)), 2, 2, Control.Idle)
                .Npc("orc", "orc_warrior", 11, 10, ui ? Control.Idle : Control.Scripted)
                .Npc("watcher", "orc_warrior", 18, 18, Control.Idle)
                .Tweak("hero", Ready)
                .Tweak("orc", Sturdy)
                .StartCondition(target, CombatConditionType.Paralyzed, -1)
                .Force(20, 10, null, -1)
                .Initiative(attacker, target, "reserve", "watcher")
                .Turn(attacker, 1, Step.Attack(target));
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("The attack with a d20 of 10 hits the paralyzed " + target, v =>
                {
                    TraceEvent a = FirstAttack(v, attacker, target, 1);
                    if (a == null) return ExpectResult.Fail("no attack by " + attacker);
                    return a.Int("die") == 10 && a.Bool("hit") ? ExpectResult.Pass("die 10, hit", a.Seq) : ExpectResult.Fail("die " + a.Int("die") + ", hit " + a.Bool("hit"), a.Seq);
                })
                .Expect("It is no critical hit: no threat, no confirmation (CMB-065)", v =>
                {
                    TraceEvent a = FirstAttack(v, attacker, target, 1);
                    if (a == null) return ExpectResult.Fail("no attack by " + attacker);
                    return !a.Bool("threat") && !a.Bool("confirmed") ? ExpectResult.Pass("no crit", a.Seq) : ExpectResult.Fail("threat " + a.Bool("threat") + ", confirmed " + a.Bool("confirmed"), a.Seq);
                })
                .Expect("No automatic critical hit is logged", Expect.None("log", e => (e.Str("text") ?? "").IndexOf("automatic critical", StringComparison.OrdinalIgnoreCase) >= 0))
                .Build();
        }

        // -- rules/cb-helpless-dex-zero, -ui (CMB-233, CMB-249) --

        /// <summary>
        /// AI: a Scripted orc warrior at (10,10) attacks the helpless "sleeper" (a fighter 2) at (11,10) in round 1 and the
        /// awake "awake" (the same fighter 2, idle) at (10,11) in round 2. Ui: the Ui hero at (10,10) attacks a helpless orc
        /// at (11,10) in round 1 and an awake orc at (10,11) in round 2. The helpless target's AC is the awake one's less its
        /// Dexterity bonus and 5 more (Dex 0, -5), its Reflex likewise, and the melee modifier against it is 4 higher (DMG p.301).
        /// The AC and Reflex facts are noted in round 2, once the awake defender is no longer flat-footed.
        /// </summary>
        private static ScenarioDef HelplessDexZero(bool ui)
        {
            string id = ui ? "rules/cb-helpless-dex-zero-ui" : "rules/cb-helpless-dex-zero";
            string attacker = ui ? "hero" : "orc";
            string sleeper = ui ? "sleeperOrc" : "sleeper", awake = ui ? "awakeOrc" : "awake";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter" : "A Scripted orc") + " attacks a helpless defender whose Dexterity counts as 0, at +4 (DMG p.301; CMB-233, CMB-249)")
                .Tags("rules", "conditions", "combat-basics")
                .Covers("CMB-233", "CMB-249", "DMG p.301", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Npc("watcher", "orc_warrior", 18, 18, Control.Idle);
            if (ui)
            {
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, Control.Ui)
                    .Npc("sleeperOrc", "orc_warrior", 11, 10, Control.Idle)
                    .Npc("awakeOrc", "orc_warrior", 10, 11, Control.Idle)
                    .Tweak("hero", Ready)
                    .Tweak("sleeperOrc", Sturdy)
                    .Tweak("awakeOrc", Sturdy)
                    .StartCondition("sleeperOrc", CombatConditionType.Helpless, -1)
                    .Initiative("hero", "sleeperOrc", "awakeOrc", "watcher");
            }
            else
            {
                b = b.Pc("sleeper", ActorSource.Stats(() => RulesScenarios.Fighter("Sleeper", 2)), 11, 10, Control.Idle)
                    .Pc("awake", ActorSource.Stats(() => RulesScenarios.Fighter("Awake", 2)), 10, 11, Control.Idle)
                    .Npc("orc", "orc_warrior", 10, 10, Control.Scripted)
                    .Tweak("sleeper", Ready)
                    .Tweak("awake", Ready)
                    .StartCondition("sleeper", CombatConditionType.Helpless, -1)
                    .Initiative("orc", "sleeper", "awake", "watcher");
            }
            // The facts are taken in round 2, when the awake defender has had its first turn and is no longer flat-footed
            // (PHB p.137), so its Dexterity bonus counts in its AC as in the round-2 attack.
            b = b.Turn(attacker, 1, Step.Attack(sleeper))
                .Turn(attacker, 2,
                    Step.Assert("the helpless defender's Dexterity counts as 0 for AC and Reflex", ctx =>
                    {
                        CharacterStats h = ctx.Get(sleeper).Stats, w = ctx.Get(awake).Stats;
                        Fact(ctx, "dexMod", h.DEXMod);
                        Fact(ctx, "acGap", w.ArmorClass - h.ArmorClass);
                        Fact(ctx, "acWant", w.DexToArmorClass + 5);
                        Fact(ctx, "reflexGap", w.ReflexSave - h.ReflexSave);
                        Fact(ctx, "reflexWant", w.DEXMod + 5);
                        return h.DEXMod == -5 && w.ArmorClass - h.ArmorClass == w.DexToArmorClass + 5 && w.ReflexSave - h.ReflexSave == w.DEXMod + 5;
                    }),
                    Step.Attack(awake));
            if (ui)
                b = b.Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"));
            return b
                .Expect("A helpless defender's Dexterity modifier is -5 (Dex 0, DMG p.301; CMB-233)", FactIs("dexMod", -5))
                .Expect("Its AC falls by its Dexterity bonus and 5 more (CMB-233)", v =>
                {
                    int gap = FactInt(v, "acGap"), want = FactInt(v, "acWant");
                    if (gap == int.MinValue || want == int.MinValue) return ExpectResult.Inconclusive("no AC facts");
                    return gap == want ? ExpectResult.Pass("AC gap " + gap) : ExpectResult.Fail("AC gap " + gap + ", expected " + want);
                })
                .Expect("Its Reflex save falls by its Dexterity modifier and 5 more (CMB-233)", v =>
                {
                    int gap = FactInt(v, "reflexGap"), want = FactInt(v, "reflexWant");
                    if (gap == int.MinValue || want == int.MinValue) return ExpectResult.Inconclusive("no Reflex facts");
                    return gap == want ? ExpectResult.Pass("Reflex gap " + gap) : ExpectResult.Fail("Reflex gap " + gap + ", expected " + want);
                })
                .Expect("The attacks' AC terms differ by the same gap", v =>
                {
                    TraceEvent h = FirstAttack(v, attacker, sleeper, 1), w = FirstAttack(v, attacker, awake, 2);
                    int want = FactInt(v, "acWant");
                    if (h == null || w == null) return ExpectResult.Fail("missing attack (helpless " + (h != null) + ", awake " + (w != null) + ")");
                    return w.Int("ac") - h.Int("ac") == want ? ExpectResult.Pass("ac " + h.Int("ac") + " vs " + w.Int("ac"), h.Seq)
                        : ExpectResult.Fail("ac " + h.Int("ac") + " vs " + w.Int("ac") + ", expected gap " + want, h.Seq);
                })
                .Expect("The melee attack on the helpless defender is at +4 (DMG p.301; CMB-249)", v =>
                {
                    TraceEvent h = FirstAttack(v, attacker, sleeper, 1), w = FirstAttack(v, attacker, awake, 2);
                    if (h == null || w == null) return ExpectResult.Fail("missing attack (helpless " + (h != null) + ", awake " + (w != null) + ")");
                    return NetMod(h) - NetMod(w) == 4 ? ExpectResult.Pass("mod " + NetMod(h) + " vs " + NetMod(w), h.Seq)
                        : ExpectResult.Fail("mod " + NetMod(h) + " vs " + NetMod(w) + ", expected +4", h.Seq);
                })
                .Build();
        }

        // -- rules/cb-fatigued-single-penalty, -ui (CMB-066) --

        /// <summary>
        /// AI: two Scripted orc warriors attack the idle hero (a fighter 2) at (10,10): "tired" (fatigued) at (11,10) and
        /// "fresh" at (10,11). The tired orc's modifier is lower by its Strength modifier's drop only, and its AC by its
        /// Dexterity bonus's drop only. Ui: the fatigued Ui hero attacks an idle orc at (11,10) in round 1, is rested (the
        /// condition removed) at the start of round 2 and attacks again: the modifier rises by the Strength modifier's
        /// rise only.
        /// </summary>
        private static ScenarioDef FatiguedSinglePenalty(bool ui)
        {
            string id = ui ? "rules/cb-fatigued-single-penalty-ui" : "rules/cb-fatigued-single-penalty";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A fatigued Ui fighter's" : "A fatigued Scripted orc's") + " attack and AC fall by the lower Strength and Dexterity only (DMG p.301; CMB-066)")
                .Tags("rules", "conditions", "combat-basics")
                .Covers("CMB-066", "DMG p.301", "PC_NPC_PARITY")
                .Npc("watcher", "orc_warrior", 18, 18, Control.Idle);
            if (ui)
            {
                b = b.MaxRounds(2)
                    .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, Control.Ui)
                    .Npc("orc", "orc_warrior", 11, 10, Control.Idle)
                    .Tweak("hero", Ready)
                    .Tweak("orc", Sturdy)
                    .StartCondition("hero", CombatConditionType.Fatigued, -1)
                    .Initiative("hero", "orc", "watcher")
                    .Turn("hero", 1,
                        Step.Assert("the fatigued hero's Strength modifier is noted", ctx =>
                        {
                            CharacterStats s = ctx.Get("hero").Stats;
                            Fact(ctx, "tiredStr", s.STRMod);
                            Fact(ctx, "tiredAttackPenalty", s.ConditionAttackPenalty);
                            return s.IsFatiguedState;
                        }),
                        Step.Attack("orc"))
                    .Turn("hero", 2,
                        Step.Assert("rested, the hero's Strength modifier is noted", ctx =>
                        {
                            CharacterController hero = ctx.Get("hero");
                            hero.RemoveCondition(CombatConditionType.Fatigued);
                            hero.Stats.IsFatigued = false;
                            Fact(ctx, "freshStr", hero.Stats.STRMod);
                            return !hero.Stats.IsFatiguedState;
                        }),
                        Step.Attack("orc"))
                    .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                    .Expect("Fatigue adds no attack penalty of its own (CMB-066)", FactIs("tiredAttackPenalty", 0))
                    .Expect("Rested, the modifier rises by the Strength modifier's rise only (DMG p.301; CMB-066)", v =>
                    {
                        TraceEvent t = FirstAttack(v, "hero", "orc", 1), f = FirstAttack(v, "hero", "orc", 2);
                        int tired = FactInt(v, "tiredStr"), fresh = FactInt(v, "freshStr");
                        if (t == null || f == null) return ExpectResult.Fail("missing attack (round 1 " + (t != null) + ", round 2 " + (f != null) + ")");
                        if (tired == int.MinValue || fresh == int.MinValue) return ExpectResult.Inconclusive("no Strength facts");
                        return NetMod(f) - NetMod(t) == fresh - tired ? ExpectResult.Pass("mod " + NetMod(t) + " -> " + NetMod(f), t.Seq)
                            : ExpectResult.Fail("mod " + NetMod(t) + " -> " + NetMod(f) + ", Str mod " + tired + " -> " + fresh, t.Seq);
                    });
            }
            else
            {
                b = b.MaxRounds(1)
                    .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, Control.Idle)
                    .Npc("tired", "orc_warrior", 11, 10, Control.Scripted)
                    .Npc("fresh", "orc_warrior", 10, 11, Control.Scripted)
                    .Tweak("hero", Ready)
                    .StartCondition("tired", CombatConditionType.Fatigued, -1)
                    .Initiative("tired", "fresh", "hero", "watcher")
                    .Turn("tired", 1,
                        Step.Assert("the two orcs' Strength, Dexterity and AC terms are noted", ctx =>
                        {
                            CharacterStats t = ctx.Get("tired").Stats, f = ctx.Get("fresh").Stats;
                            Fact(ctx, "strGap", f.STRMod - t.STRMod);
                            Fact(ctx, "acGap", f.ArmorClass - t.ArmorClass);
                            Fact(ctx, "dexAcGap", f.DexToArmorClass - t.DexToArmorClass);
                            Fact(ctx, "tiredAttackPenalty", t.ConditionAttackPenalty);
                            return t.IsFatiguedState && !f.IsFatiguedState;
                        }),
                        Step.Attack("hero"))
                    .Turn("fresh", 1, Step.Attack("hero"))
                    .Expect("Fatigue adds no attack penalty of its own (CMB-066)", FactIs("tiredAttackPenalty", 0))
                    .Expect("The fatigued orc's modifier is lower by its Strength modifier's drop only (DMG p.301; CMB-066)", v =>
                    {
                        TraceEvent t = FirstAttack(v, "tired", "hero", 1), f = FirstAttack(v, "fresh", "hero", 1);
                        int gap = FactInt(v, "strGap");
                        if (t == null || f == null) return ExpectResult.Fail("missing attack (tired " + (t != null) + ", fresh " + (f != null) + ")");
                        if (gap == int.MinValue) return ExpectResult.Inconclusive("no Strength fact");
                        return NetMod(f) - NetMod(t) == gap ? ExpectResult.Pass("mod " + NetMod(t) + " vs " + NetMod(f), t.Seq)
                            : ExpectResult.Fail("mod " + NetMod(t) + " vs " + NetMod(f) + ", Str mod gap " + gap, t.Seq);
                    })
                    .Expect("The fatigued orc's AC is lower by its Dexterity bonus's drop only (DMG p.301; CMB-066)", v =>
                    {
                        int gap = FactInt(v, "acGap"), want = FactInt(v, "dexAcGap");
                        if (gap == int.MinValue || want == int.MinValue) return ExpectResult.Inconclusive("no AC facts");
                        return gap == want ? ExpectResult.Pass("AC gap " + gap) : ExpectResult.Fail("AC gap " + gap + ", Dex-to-AC gap " + want);
                    });
            }
            return b.Build();
        }

        // -- rules/cb-coup-de-grace-adjacent-bow, -ui (CMB-249, plan item 8) --

        /// <summary>
        /// AI: a Scripted orc warrior with a longbow and 20 arrows at (10,10) delivers a coup de grace on the helpless
        /// "sleeper" (a fighter 2) at (11,10). Ui: the Ui hero (a fighter 2) with a longbow and 20 arrows at (10,10) delivers
        /// one on a helpless orc at (11,10) through the special attack menu. The coup de grace is allowed (PHB p.153: a bow or
        /// crossbow if adjacent), succeeds and spends one arrow. A far idle creature on each side keeps the fight going.
        /// </summary>
        private static ScenarioDef CoupDeGraceAdjacentBow(bool ui)
        {
            string id = ui ? "rules/cb-coup-de-grace-adjacent-bow-ui" : "rules/cb-coup-de-grace-adjacent-bow";
            string attacker = ui ? "hero" : "archer", target = ui ? "orc" : "sleeper";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter" : "A Scripted orc") + " delivers a coup de grace with a longbow on an adjacent helpless foe (PHB p.153)")
                .Tags("rules", "maneuvers", "coup-de-grace", "combat-basics")
                .Covers("CMB-249", "combat basics step 1", "PHB p.153", "DMG p.301", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("reserve", ActorSource.Stats(() => RulesScenarios.Fighter("Reserve", 2)), 2, 2, Control.Idle)
                .Npc("watcher", "orc_warrior", 18, 18, Control.Idle);
            if (ui)
            {
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, Control.Ui)
                    .Npc("orc", "orc_warrior", 11, 10, Control.Idle)
                    .Tweak("hero", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                    .StartCondition("orc", CombatConditionType.Helpless, -1)
                    .Initiative("hero", "orc", "reserve", "watcher");
            }
            else
            {
                b = b.Pc("sleeper", ActorSource.Stats(() => RulesScenarios.Fighter("Sleeper", 2)), 11, 10, Control.Idle)
                    .Npc("archer", "orc_warrior", 10, 10, Control.Scripted)
                    .Tweak("archer", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                    .StartCondition("sleeper", CombatConditionType.Helpless, -1)
                    .Initiative("archer", "sleeper", "reserve", "watcher");
            }
            b = b.Turn(attacker, 1,
                    Step.Assert("the attacker holds a longbow and 20 arrows, and the coup de grace is offered", ctx =>
                    {
                        CharacterController a = ctx.Get(attacker);
                        ItemData w = a.GetEquippedMainWeapon();
                        Fact(ctx, "weapon", w != null ? w.Name : "none");
                        Fact(ctx, "arrowsBefore", Arrows(a));
                        bool offered = ctx.Gm.CanUseCoupDeGraceAttackOption(a);
                        Fact(ctx, "offered", offered);
                        return offered;
                    }),
                    Step.Maneuver(SpecialAttackType.CoupDeGrace, target),
                    Step.Assert("the arrows left are noted", ctx =>
                    {
                        Fact(ctx, "arrowsAfter", Arrows(ctx.Get(attacker)));
                        return true;
                    }));
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("The attacker starts with 20 arrows", FactIs("arrowsBefore", 20))
                .Expect("A coup de grace with an adjacent bow is offered (PHB p.153)", FactIs("offered", true))
                .Expect("The coup de grace step is done", Expect.StepStatus(attacker, 1, "Maneuver(CoupDeGrace", 0, "done"))
                .Expect("The coup de grace succeeds", v =>
                {
                    TraceEvent m = v.Maneuvers(attacker, SpecialAttackType.CoupDeGrace).FirstOrDefault(e => e.Str("target") == target);
                    if (m == null) return ExpectResult.Fail("no coup de grace by " + attacker);
                    return m.Bool("success") ? ExpectResult.Pass("coup de grace #" + m.Seq, m.Seq) : ExpectResult.Fail("the coup de grace was refused", m.Seq);
                })
                .Expect("It spends one arrow", FactIs("arrowsAfter", 19))
                .Expect("No refusal for a missing melee weapon", Expect.None("log", e => (e.Str("text") ?? "").IndexOf("melee weapon", StringComparison.OrdinalIgnoreCase) >= 0
                    && (e.Str("text") ?? "").IndexOf("Coup de Grace", StringComparison.OrdinalIgnoreCase) >= 0))
                .Build();
        }

        // -- rules/cb-range-exact-increment, -ui (CMB-298) --

        /// <summary>
        /// A shortbow (60-ft increment). AI: two Scripted orc warriors with shortbows and 20 arrows shoot the sturdy idle hero
        /// (a fighter 2) at (15,10): "nearArcher" from (4,10), 11 squares (55 ft, closer than one increment: no penalty), and
        /// "farArcher" from (3,11), 12 squares (exactly 60 ft, one full increment: -2). Ui: the Ui hero with a shortbow at
        /// (3,10) shoots "nearOrc" at (14,9) (11 squares) in round 1 and "farOrc" at (15,11) (12 squares) in round 2. The shot
        /// at 60 ft has a modifier 2 lower (PHB p.114, p.134: -2 per full increment; CMB-298). Before the fix it had none.
        /// </summary>
        private static ScenarioDef RangeExactIncrement(bool ui)
        {
            string id = ui ? "rules/cb-range-exact-increment-ui" : "rules/cb-range-exact-increment";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter's" : "A Scripted orc's") + " shortbow shot at exactly 60 ft takes -2, at 55 ft none (PHB p.114, p.134; CMB-298)")
                .Tags("rules", "ranged", "combat-basics")
                .Covers("CMB-298", "combat basics step 2", "PHB p.114", "PHB p.134", "PC_NPC_PARITY")
                .MaxRounds(ui ? 2 : 1)
                .Npc("watcher", "orc_warrior", 18, 18, Control.Idle);
            string nearShooter, farShooter, nearTarget, farTarget;
            if (ui)
            {
                nearShooter = farShooter = "hero";
                nearTarget = "nearOrc";
                farTarget = "farOrc";
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 3, 10, Control.Ui)
                    .Npc("nearOrc", "orc_warrior", 14, 9, Control.Idle)
                    .Npc("farOrc", "orc_warrior", 15, 11, Control.Idle)
                    .Tweak("hero", c => { Sturdy(c); Wield(c, ItemID.WeaponShortbow, ItemID.AmmoArrow, 20); })
                    .Tweak("nearOrc", Sturdy)
                    .Tweak("farOrc", Sturdy)
                    .Initiative("hero", "nearOrc", "farOrc", "watcher")
                    .Turn("hero", 1, Step.Assert("the near orc is 11 squares away", ctx => NoteDistance(ctx, "hero", "nearOrc", "nearDist", 11)), Step.Attack("nearOrc"))
                    .Turn("hero", 2, Step.Assert("the far orc is 12 squares away", ctx => NoteDistance(ctx, "hero", "farOrc", "farDist", 12)), Step.Attack("farOrc"))
                    .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"));
            }
            else
            {
                nearShooter = "nearArcher";
                farShooter = "farArcher";
                nearTarget = farTarget = "hero";
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 15, 10, Control.Idle)
                    .Npc("nearArcher", "orc_warrior", 4, 10, Control.Scripted)
                    .Npc("farArcher", "orc_warrior", 3, 11, Control.Scripted)
                    .Tweak("hero", Ready)
                    .Tweak("nearArcher", c => { Sturdy(c); Wield(c, ItemID.WeaponShortbow, ItemID.AmmoArrow, 20); })
                    .Tweak("farArcher", c => { Sturdy(c); Wield(c, ItemID.WeaponShortbow, ItemID.AmmoArrow, 20); })
                    .Initiative("nearArcher", "farArcher", "hero", "watcher")
                    .Turn("nearArcher", 1, Step.Assert("the hero is 11 squares from the near archer", ctx => NoteDistance(ctx, "nearArcher", "hero", "nearDist", 11)), Step.Attack("hero"))
                    .Turn("farArcher", 1, Step.Assert("the hero is 12 squares from the far archer", ctx => NoteDistance(ctx, "farArcher", "hero", "farDist", 12)), Step.Attack("hero"));
            }
            string ns = nearShooter, fs = farShooter, nt = nearTarget, ft = farTarget;
            return b
                .Expect("The near target is 11 squares (55 ft) away", FactIs("nearDist", 11))
                .Expect("The far target is 12 squares (60 ft) away", FactIs("farDist", 12))
                .Expect("Both are ranged shortbow attacks", v =>
                {
                    TraceEvent n = FirstAttack(v, ns, nt), f = FirstAttack(v, fs, ft);
                    if (n == null || f == null) return ExpectResult.Fail("missing shot (near " + (n != null) + ", far " + (f != null) + ")");
                    return n.Bool("ranged") && f.Bool("ranged") ? ExpectResult.Pass("two ranged shots", n.Seq, f.Seq) : ExpectResult.Fail("ranged " + n.Bool("ranged") + "/" + f.Bool("ranged"), n.Seq, f.Seq);
                })
                .Expect("The shot at exactly one increment is 2 lower: -2 per full increment (PHB p.134; CMB-298)", v =>
                {
                    TraceEvent n = FirstAttack(v, ns, nt), f = FirstAttack(v, fs, ft);
                    if (n == null || f == null) return ExpectResult.Fail("missing shot");
                    int gap = n.Int("mod") - f.Int("mod");
                    return gap == 2 ? ExpectResult.Pass("55 ft mod " + n.Int("mod") + ", 60 ft mod " + f.Int("mod"), n.Seq, f.Seq)
                        : ExpectResult.Fail("55 ft mod " + n.Int("mod") + ", 60 ft mod " + f.Int("mod") + ": gap " + gap + ", expected 2", n.Seq, f.Seq);
                })
                .Build();
        }

        private static bool NoteDistance(ScenarioContext ctx, string from, string to, string key, int want)
        {
            int d = ctx.Get(from).GetMinimumDistanceToTarget(ctx.Get(to), chebyshev: false);
            Fact(ctx, key, d);
            return d == want;
        }

        // -- rules/cb-dagger-melee-not-ranged, -ui (CMB-105) --

        /// <summary>
        /// A dagger has a range increment, but swung at an adjacent foe it is a melee attack: the attack's mode, not the
        /// weapon's range increment, says melee or ranged (CMB-105). AI: a Scripted orc warrior holding only a dagger at
        /// (11,10) attacks the sturdy idle hero (a fighter 2) at (10,10). Ui: the Ui hero holding only a dagger at (10,10)
        /// attacks an adjacent sturdy orc at (11,10). The attack is not ranged and adds the Strength modifier; the dagger stays
        /// in the hand (it was not thrown). Before the fix the hit was resolved and logged as a ranged attack.
        /// </summary>
        private static ScenarioDef DaggerMeleeNotRanged(bool ui)
        {
            string id = ui ? "rules/cb-dagger-melee-not-ranged-ui" : "rules/cb-dagger-melee-not-ranged";
            string attacker = ui ? "hero" : "orc", target = ui ? "orc" : "hero";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter's" : "A Scripted orc's") + " dagger swung at an adjacent foe is a melee attack (CMB-105)")
                .Tags("rules", "melee", "thrown", "combat-basics")
                .Covers("CMB-105", "combat basics step 2", "PHB p.113", "PHB p.134", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, ui ? Control.Ui : Control.Idle)
                .Pc("reserve", ActorSource.Stats(() => RulesScenarios.Fighter("Reserve", 2)), 2, 2, Control.Idle)
                .Npc("orc", "orc_warrior", 11, 10, ui ? Control.Idle : Control.Scripted)
                .Npc("watcher", "orc_warrior", 18, 18, Control.Idle)
                .Tweak("hero", c => { Sturdy(c); if (ui) WieldMelee(c, ItemID.WeaponDagger); else RulesScenarios.StripOffHand(c); })
                .Tweak("orc", c => { Sturdy(c); if (!ui) WieldMelee(c, ItemID.WeaponDagger); })
                .Force(20, 15, null, -1)
                .Initiative(attacker, target, "reserve", "watcher")
                .Turn(attacker, 1,
                    Step.Attack(target),
                    Step.Assert("the dagger is still in the attacker's hand", ctx =>
                    {
                        ItemData w = ctx.Get(attacker).GetEquippedMainWeapon();
                        Fact(ctx, "hand", w != null ? w.Name : "none");
                        return true;
                    }));
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("The dagger attack is a melee attack, not ranged (CMB-105)", v =>
                {
                    TraceEvent a = FirstAttack(v, attacker, target, 1);
                    if (a == null) return ExpectResult.Fail("no attack by " + attacker);
                    bool dagger = (a.Str("weapon") ?? "").IndexOf("Dagger", StringComparison.OrdinalIgnoreCase) >= 0;
                    return dagger && !a.Bool("ranged") ? ExpectResult.Pass(a.Str("weapon") + " in melee", a.Seq)
                        : ExpectResult.Fail("weapon " + a.Str("weapon") + ", ranged " + a.Bool("ranged"), a.Seq);
                })
                .Expect("It hits and adds the Strength modifier as a melee weapon (PHB p.134)", v =>
                {
                    TraceEvent a = FirstAttack(v, attacker, target, 1);
                    if (a == null) return ExpectResult.Fail("no attack by " + attacker);
                    return a.Bool("hit") && HasDamageLabel(a, "STR") ? ExpectResult.Pass("terms " + a.Str("dmgTerms"), a.Seq)
                        : ExpectResult.Fail("hit " + a.Bool("hit") + ", terms " + a.Str("dmgTerms"), a.Seq);
                })
                .Expect("The dagger was not thrown: it stays in the hand", FactIs("hand", "Dagger"))
                .Build();
        }

        // -- rules/cb-power-attack-light-weapon, -ui (CMB-088) --

        /// <summary>
        /// A fighter 4 with Power Attack holding only a dagger (a light weapon) attacks an adjacent sturdy orc warrior with
        /// every d20 forced to 15: Power Attack 2 in round 1, 0 in round 2. AI: "brute" is a Scripted fighter (the NPC turn
        /// path). Ui: the Ui hero (the PC Attack button). The round-1 attack's modifier is 2 lower than round 2's (the penalty
        /// applies) and its damage lists no Power Attack term (PHB p.98: no extra damage with a light weapon; CMB-088). Before
        /// the fix the PC and NPC attack paths added +2 damage.
        /// </summary>
        private static ScenarioDef PowerAttackLightWeapon(bool ui)
        {
            string id = ui ? "rules/cb-power-attack-light-weapon-ui" : "rules/cb-power-attack-light-weapon";
            string attacker = ui ? "hero" : "brute";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter's" : "A Scripted fighter's") + " Power Attack with a dagger takes the penalty but adds no damage (PHB p.98; CMB-088)")
                .Tags("rules", "feats", "power-attack", "combat-basics")
                .Covers("CMB-088", "combat basics step 2", "PHB p.98", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc(attacker, ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "Brute", 4, "Power Attack")), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 11, 10, Control.Idle)
                .Npc("watcher", "orc_warrior", 18, 18, Control.Idle)
                .Tweak(attacker, c => { Sturdy(c); WieldMelee(c, ItemID.WeaponDagger); })
                .Tweak("orc", Sturdy)
                .Force(20, 15, null, -1)
                .Initiative(attacker, "orc", "watcher")
                .Turn(attacker, 1,
                    Step.Assert("Power Attack 2 with a dagger", ctx =>
                    {
                        CharacterController c = ctx.Get(attacker);
                        c.SetPowerAttack(2);
                        Fact(ctx, "pa1", c.PowerAttackValue);
                        return c.PowerAttackValue == 2;
                    }),
                    Step.Attack("orc"))
                .Turn(attacker, 2,
                    Step.Assert("Power Attack off", ctx =>
                    {
                        CharacterController c = ctx.Get(attacker);
                        c.SetPowerAttack(0);
                        Fact(ctx, "pa2", c.PowerAttackValue);
                        return c.PowerAttackValue == 0;
                    }),
                    Step.Attack("orc"));
            if (ui)
                b = b.Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"));
            return b
                .Expect("Power Attack is 2 in round 1 and 0 in round 2", Expect.All(FactIs("pa1", 2), FactIs("pa2", 0)))
                .Expect("The Power Attack penalty applies with a dagger: round 1's modifier is 2 lower (PHB p.98)", v =>
                {
                    TraceEvent r1 = FirstAttack(v, attacker, "orc", 1), r2 = FirstAttack(v, attacker, "orc", 2);
                    if (r1 == null || r2 == null) return ExpectResult.Fail("missing attack (round 1 " + (r1 != null) + ", round 2 " + (r2 != null) + ")");
                    int gap = r2.Int("mod") - r1.Int("mod");
                    return gap == 2 ? ExpectResult.Pass("mods " + r1.Int("mod") + " / " + r2.Int("mod"), r1.Seq, r2.Seq)
                        : ExpectResult.Fail("mods " + r1.Int("mod") + " / " + r2.Int("mod") + ": gap " + gap + ", expected 2", r1.Seq, r2.Seq);
                })
                .Expect("No Power Attack damage with a light weapon: same damage modifier, no Power Attack term (PHB p.98; CMB-088)", v =>
                {
                    TraceEvent r1 = FirstAttack(v, attacker, "orc", 1), r2 = FirstAttack(v, attacker, "orc", 2);
                    if (r1 == null || r2 == null) return ExpectResult.Fail("missing attack");
                    if (!r1.Bool("hit")) return ExpectResult.Inconclusive("round 1 missed");
                    bool ok = !HasDamageLabel(r1, "Power Attack") && HasDamageTerm(r1, "STR:3") && r1.Int("dmgMod") == r2.Int("dmgMod");
                    return ok ? ExpectResult.Pass("terms " + r1.Str("dmgTerms"), r1.Seq)
                        : ExpectResult.Fail("round 1 dmgMod " + r1.Int("dmgMod") + " [" + r1.Str("dmgTerms") + "], round 2 dmgMod " + r2.Int("dmgMod"), r1.Seq, r2.Seq);
                })
                .Build();
        }

        // -- rules/cb-longsword-two-hands, -ui (CMB-272, CHR-127) --

        /// <summary>
        /// A fighter 4 (STR 16) with Power Attack 2 and a longsword attacks an adjacent sturdy orc warrior with every d20
        /// forced to 15. Round 1: the off hand is empty, so the longsword is wielded in two hands (R6, delegated RAW reading
        /// 2026-12-19): 1-1/2 x STR (+4, PHB p.113) and Power Attack doubled (+4, PHB p.98). Round 2: a tower shield goes on
        /// the off hand first (a tower shield cannot bash, so the PC Attack button offers no two-weapon prompt), so it is
        /// one-handed: STR +3 and Power Attack +2. AI: "brute", a Scripted fighter (the
        /// NPC turn path). Ui: the Ui hero (the PC Attack button). Before the fix round 1 added STR x1 and Power Attack x1.
        /// </summary>
        private static ScenarioDef LongswordTwoHands(bool ui)
        {
            string id = ui ? "rules/cb-longsword-two-hands-ui" : "rules/cb-longsword-two-hands";
            string attacker = ui ? "hero" : "brute";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter's" : "A Scripted fighter's") + " longsword in two hands adds 1-1/2 x STR and double Power Attack; with a shield, x1 (PHB p.98, p.113; CMB-272, CHR-127)")
                .Tags("rules", "melee", "power-attack", "combat-basics")
                .Covers("CMB-272", "CHR-127", "combat basics step 2", "R6", "PHB p.98", "PHB p.113", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc(attacker, ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "Brute", 4, "Power Attack")), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 11, 10, Control.Idle)
                .Npc("watcher", "orc_warrior", 18, 18, Control.Idle)
                .Tweak(attacker, c => { Sturdy(c); WieldMelee(c, ItemID.WeaponLongsword); })
                .Tweak("orc", Sturdy)
                .Force(20, 15, null, -1)
                .Initiative(attacker, "orc", "watcher")
                .Turn(attacker, 1,
                    Step.Assert("Power Attack 2; a longsword with the off hand empty", ctx =>
                    {
                        CharacterController c = ctx.Get(attacker);
                        c.SetPowerAttack(2);
                        bool twoHands = c.HoldsOneHandedWeaponInTwoHands(c.GetEquippedMainWeapon());
                        Fact(ctx, "twoHands1", twoHands);
                        return c.PowerAttackValue == 2 && twoHands;
                    }),
                    Step.Attack("orc"))
                .Turn(attacker, 2,
                    Step.Assert("a tower shield on the off hand", ctx =>
                    {
                        CharacterController c = ctx.Get(attacker);
                        global::Inventory inv = Inv(c);
                        inv.LeftHandSlot = ItemDatabase.CloneItem(ItemID.ShieldTower);
                        inv.RecalculateStats();
                        c.SetPowerAttack(2);
                        bool twoHands = c.HoldsOneHandedWeaponInTwoHands(c.GetEquippedMainWeapon());
                        Fact(ctx, "twoHands2", twoHands);
                        return c.PowerAttackValue == 2 && !twoHands;
                    }),
                    Step.Attack("orc"));
            if (ui)
                b = b.Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"));
            return b
                .Expect("Two hands in round 1, one hand in round 2 (R6)", Expect.All(FactIs("twoHands1", true), FactIs("twoHands2", false)))
                .Expect("Round 1, two hands: 1-1/2 x STR +4 and Power Attack +4 (PHB p.98, p.113; CMB-272, CHR-127)", v =>
                {
                    TraceEvent a = FirstAttack(v, attacker, "orc", 1);
                    if (a == null) return ExpectResult.Fail("no round-1 attack");
                    if (!a.Bool("hit")) return ExpectResult.Inconclusive("round 1 missed");
                    return HasDamageTerm(a, "1.5× STR (two hands):4") && HasDamageTerm(a, "Power Attack:4") && a.Int("dmgMod") == 8
                        ? ExpectResult.Pass("dmgMod 8 [" + a.Str("dmgTerms") + "]", a.Seq) : ExpectResult.Fail("dmgMod " + a.Int("dmgMod") + " [" + a.Str("dmgTerms") + "]", a.Seq);
                })
                .Expect("Round 2, a shield in the off hand: STR +3 and Power Attack +2", v =>
                {
                    TraceEvent a = FirstAttack(v, attacker, "orc", 2);
                    if (a == null) return ExpectResult.Fail("no round-2 attack");
                    if (!a.Bool("hit")) return ExpectResult.Inconclusive("round 2 missed");
                    return HasDamageTerm(a, "STR:3") && HasDamageTerm(a, "Power Attack:2") && a.Int("dmgMod") == 5
                        ? ExpectResult.Pass("dmgMod 5 [" + a.Str("dmgTerms") + "]", a.Seq) : ExpectResult.Fail("dmgMod " + a.Int("dmgMod") + " [" + a.Str("dmgTerms") + "]", a.Seq);
                })
                .Build();
        }

        // -- rules/cb-gauntlet-two-weapon-one-hand, -ui (CMB-312) --

        /// <summary>
        /// A fighter 4 (STR 16) with Power Attack and Two-Weapon Fighting holds a longsword with the off hand empty and wears
        /// the Fighter kit's spiked gauntlet in the Hands slot; every d20 is forced to 15. Outside a two-weapon turn the
        /// longsword counts as held in two hands (R6). In its two-weapon full attack the off hand strikes with the gauntlet, so
        /// the longsword is wielded in one hand (PHB p.160): the main-hand attack adds STR +3 and Power Attack +2 (not +4 and
        /// +4), and the gauntlet attack half STR (+1) and no Power Attack damage (a light weapon, PHB p.98). AI: "brute", an
        /// AI-run fighter whose expected-damage stopgap picks two-weapon fighting (AIProfile.DefaultShouldUseTwoWeaponFighting;
        /// the Scripted orc's earlier turn switches its maneuvers off and sets Power Attack 2, a fixture). Ui: the Ui hero's
        /// Dual Wield full attack. Before the fix the main-hand attack added 1-1/2 x STR and double Power Attack.
        /// </summary>
        private static ScenarioDef GauntletTwoWeaponOneHand(bool ui)
        {
            string id = ui ? "rules/cb-gauntlet-two-weapon-one-hand-ui" : "rules/cb-gauntlet-two-weapon-one-hand";
            string attacker = ui ? "hero" : "brute";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter's" : "An AI fighter's") + " longsword in a two-weapon attack with a spiked gauntlet is one-handed: STR x1, Power Attack x1 (PHB p.160; CMB-312)")
                .Tags("rules", "melee", "two-weapon", "power-attack", "combat-basics")
                .Covers("CMB-312", "combat basics step 2", "R6", "PHB p.160", "PHB p.98", "PHB p.134", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc(attacker, ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "Brute", 4, "Power Attack", "Two-Weapon Fighting")), 10, 10, ui ? Control.Ui : Control.Ai)
                .Npc("orc", "orc_warrior", 11, 10, ui ? Control.Idle : Control.Scripted)
                .Npc("watcher", "orc_warrior", 18, 18, Control.Idle)
                .Tweak(attacker, c =>
                {
                    Sturdy(c);
                    global::Inventory inv = Inv(c);
                    if (inv == null)
                        return;
                    if (inv.GeneralSlots != null)
                        for (int i = 0; i < inv.GeneralSlots.Length; i++)
                            if (inv.GeneralSlots[i] != null && (inv.GeneralSlots[i].IsWeapon || inv.GeneralSlots[i].IsAmmunition))
                                inv.GeneralSlots[i] = null;
                    inv.RightHandSlot = ItemDatabase.CloneItem(ItemID.WeaponLongsword);
                    inv.LeftHandSlot = null; // the kit's shield off; its spiked gauntlet stays in the Hands slot
                    inv.RecalculateStats();
                })
                .Tweak("orc", Sturdy)
                .Force(20, 15, null, -1);
            Func<ScenarioContext, bool> setUp = ctx =>
            {
                CharacterController c = ctx.Get(attacker);
                c.SetPowerAttack(2);
                if (!ui && c.aiProfile != null && c.aiProfile.Maneuvers != null)
                {
                    // Test fixture: no maneuver or grapple in place of an attack (AI-035), so the steps are weapon attacks.
                    c.aiProfile.Maneuvers.AttemptTrip = false;
                    c.aiProfile.Maneuvers.AttemptDisarm = false;
                    c.aiProfile.Maneuvers.AttemptSunder = false;
                    c.aiProfile.Maneuvers.AttemptBullRush = false;
                    c.aiProfile.Maneuvers.AttemptOverrun = false;
                    c.aiProfile.GrappleBehavior = DND35.AI.GrappleBehavior.Avoid;
                }
                global::Inventory inv = Inv(c);
                ItemData sword = c.GetEquippedMainWeapon();
                bool gauntlet = inv != null && CharacterEquipment.IsSpikedGauntletItem(inv.HandsSlot);
                bool twoHandsOutside = c.HoldsOneHandedWeaponInTwoHands(sword);
                bool oneHandInTwoWeaponTurn = !c.HoldsOneHandedWeaponInTwoHands(sword, twoWeaponTurn: true);
                Fact(ctx, "gauntlet", gauntlet);
                Fact(ctx, "twoHandsOutside", twoHandsOutside);
                Fact(ctx, "oneHandTwoWeapon", oneHandInTwoWeaponTurn);
                return c.PowerAttackValue == 2 && gauntlet && twoHandsOutside && oneHandInTwoWeaponTurn;
            };
            if (ui)
            {
                b = b.Initiative(attacker, "orc", "watcher")
                    .Turn(attacker, 1, Step.Assert("Power Attack 2; a longsword with the off hand empty and a spiked gauntlet", setUp), Step.DualWield("orc"))
                    .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"));
            }
            else
            {
                b = b.Initiative("orc", attacker, "watcher")
                    .Turn("orc", 1, Step.Assert("fixture: the brute's Power Attack 2, no maneuvers", setUp))
                    .Expect("The brute's turn is an AI turn", Expect.Controller("brute", "ai"));
            }
            return b
                .Expect("A spiked gauntlet in the Hands slot; two hands outside a two-weapon turn, one hand in it (R6, PHB p.160)",
                    Expect.All(FactIs("gauntlet", true), FactIs("twoHandsOutside", true), FactIs("oneHandTwoWeapon", true)))
                .Expect("The main-hand longsword attack in the two-weapon attack adds STR +3 and Power Attack +2 (PHB p.160, p.98; CMB-312)", v =>
                {
                    List<TraceEvent> attacks = v.Attacks(attacker, "orc", false, 1);
                    TraceEvent sword = attacks.FirstOrDefault(e => (e.Str("weapon") ?? "").IndexOf("Longsword", StringComparison.OrdinalIgnoreCase) >= 0);
                    TraceEvent gauntlet = attacks.FirstOrDefault(e => (e.Str("weapon") ?? "").IndexOf("Gauntlet", StringComparison.OrdinalIgnoreCase) >= 0);
                    if (sword == null) return ExpectResult.Fail("no longsword attack (" + attacks.Count + " attacks)");
                    if (gauntlet == null) return ExpectResult.Inconclusive("no gauntlet attack: not a two-weapon attack (" + attacks.Count + " attacks)");
                    if (!sword.Bool("hit")) return ExpectResult.Inconclusive("the longsword attack missed");
                    return HasDamageTerm(sword, "STR:3") && HasDamageTerm(sword, "Power Attack:2") && sword.Int("dmgMod") == 5
                        ? ExpectResult.Pass("dmgMod 5 [" + sword.Str("dmgTerms") + "]", sword.Seq)
                        : ExpectResult.Fail("dmgMod " + sword.Int("dmgMod") + " [" + sword.Str("dmgTerms") + "]", sword.Seq);
                })
                .Expect("The gauntlet attack adds half STR (+1) and no Power Attack damage (PHB p.134, p.98)", v =>
                {
                    TraceEvent gauntlet = v.Attacks(attacker, "orc", false, 1)
                        .FirstOrDefault(e => (e.Str("weapon") ?? "").IndexOf("Gauntlet", StringComparison.OrdinalIgnoreCase) >= 0);
                    if (gauntlet == null) return ExpectResult.Inconclusive("no gauntlet attack");
                    if (!gauntlet.Bool("hit")) return ExpectResult.Inconclusive("the gauntlet attack missed");
                    return HasDamageTerm(gauntlet, "0.5× STR:1") && !HasDamageLabel(gauntlet, "Power Attack")
                        ? ExpectResult.Pass("terms " + gauntlet.Str("dmgTerms"), gauntlet.Seq)
                        : ExpectResult.Fail("terms " + gauntlet.Str("dmgTerms"), gauntlet.Seq);
                })
                .Build();
        }

        // -- Step 3: prone shooters (CMB-196, R1) --

        private static bool IsProneRemoved(TraceEvent e, string actor)
            => e.Str("actor") == actor && e.Get("type") is CombatConditionType t && t == CombatConditionType.Prone && !e.Bool("added");

        /// <summary>Notes the shooter's arrows or bolts, its standard action and whether it is prone, under <paramref name="tag"/>.</summary>
        private static bool NoteShooter(ScenarioContext ctx, string key, string tag, AmmunitionType ammo)
        {
            CharacterController c = ctx.Get(key);
            global::Inventory inv = Inv(c);
            Fact(ctx, tag + ".ammo", inv != null ? inv.GetTotalAmmoCount(ammo) : -1);
            Fact(ctx, tag + ".standard", c.Actions.HasStandardAction);
            Fact(ctx, tag + ".prone", c.HasCondition(CombatConditionType.Prone));
            return true;
        }

        /// <summary>
        /// A prone archer cannot shoot its longbow (PHB p.151, Table 8-5 note 3: only a crossbow or shuriken; R1, CMB-196).
        /// AI: a prone Scripted orc warrior with a longbow and 20 arrows at (4,10) attacks the sturdy idle hero at (12,10).
        /// Ui: the prone Ui hero (a fighter 2) with a longbow and 20 arrows at (4,10) presses Attack on an orc at (12,10). The
        /// attack is refused with the prone reason before anything is spent: no attack, 20 arrows, the standard action left,
        /// still prone. Before the fix the shot was made, with no penalty (prone's -4 applies to melee attacks only).
        /// </summary>
        private static ScenarioDef ProneArcherRefused(bool ui)
        {
            string id = ui ? "rules/cb-prone-archer-refused-ui" : "rules/cb-prone-archer-refused";
            string shooter = ui ? "hero" : "archer", target = ui ? "orc" : "hero";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A prone Ui fighter" : "A prone Scripted orc") + " cannot shoot a longbow (PHB p.151; CMB-196)")
                .Tags("rules", "ranged", "prone", "combat-basics")
                .Covers("CMB-196", "combat basics step 3", "R1", "PHB p.151", "PHB p.311", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Npc("watcher", "orc_warrior", 18, 18, Control.Idle)
                .Pc("reserve", ActorSource.Stats(() => RulesScenarios.Fighter("Reserve", 2)), 2, 2, Control.Idle);
            if (ui)
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 4, 10, Control.Ui)
                    .Npc("orc", "orc_warrior", 12, 10, Control.Idle)
                    .Tweak("hero", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                    .Tweak("orc", Sturdy);
            else
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 12, 10, Control.Idle)
                    .Npc("archer", "orc_warrior", 4, 10, Control.Scripted)
                    .Tweak("hero", Ready)
                    .Tweak("archer", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); });
            b = b.StartCondition(shooter, CombatConditionType.Prone, -1)
                .Initiative(shooter, target, "reserve", "watcher")
                .Turn(shooter, 1,
                    Step.Assert("the shooter is prone with a longbow and 20 arrows", ctx =>
                    {
                        CharacterController c = ctx.Get(shooter);
                        ItemData w = c.GetEquippedMainWeapon();
                        Fact(ctx, "weapon", w != null ? w.Name : "none");
                        NoteShooter(ctx, shooter, "before", AmmunitionType.Arrow);
                        return c.HasCondition(CombatConditionType.Prone);
                    }),
                    Step.Attack(target),
                    Step.Assert("after the refused attack", ctx => NoteShooter(ctx, shooter, "after", AmmunitionType.Arrow)));
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("The shooter holds a longbow and starts with 20 arrows, prone", Expect.All(
                    FactIs("weapon", "Longbow"), FactIs("before.ammo", 20), FactIs("before.prone", true)))
                .Expect("No shot by the prone archer (PHB p.151; CMB-196)", v =>
                    v.Attacks(shooter, target, false, 1).Count == 0 ? ExpectResult.Pass("no shot") : ExpectResult.Fail("the prone archer shot"))
                .Expect("The refusal names the prone rule", v =>
                    v.Log("cannot use Longbow at range: only a crossbow or shuriken").Any() ? ExpectResult.Pass("prone refusal logged") : ExpectResult.Fail("no prone refusal line"))
                .Expect("Nothing spent: 20 arrows, the standard action left, still prone", Expect.All(
                    FactIs("after.ammo", 20), FactIs("after.standard", true), FactIs("after.prone", true)))
                .Build();
        }

        /// <summary>
        /// A prone crossbowman shoots (PHB p.151, Table 8-5 note 3; R1, CMB-196). AI: a prone Scripted orc warrior with a
        /// loaded light crossbow and 10 bolts at (4,10) attacks the sturdy idle hero at (12,10). Ui: the prone Ui hero (a
        /// fighter 2) with the same crossbow at (4,10) presses Attack on an orc at (12,10). The shot is made, ranged, spends one
        /// bolt, and the shooter is still prone.
        /// </summary>
        private static ScenarioDef ProneCrossbowAllowed(bool ui)
        {
            string id = ui ? "rules/cb-prone-crossbow-allowed-ui" : "rules/cb-prone-crossbow-allowed";
            string shooter = ui ? "hero" : "archer", target = ui ? "orc" : "hero";
            Action<CharacterController> arm = c =>
            {
                Sturdy(c);
                Wield(c, ItemID.WeaponCrossbowLight, ItemID.AmmoBolt, 10);
                ItemData xbow = c.GetEquippedMainWeapon();
                if (xbow != null)
                    xbow.IsLoaded = true;
            };
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A prone Ui fighter" : "A prone Scripted orc") + " shoots a light crossbow (PHB p.151; CMB-196)")
                .Tags("rules", "ranged", "prone", "crossbow", "combat-basics")
                .Covers("CMB-196", "combat basics step 3", "R1", "PHB p.151", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Npc("watcher", "orc_warrior", 18, 18, Control.Idle)
                .Pc("reserve", ActorSource.Stats(() => RulesScenarios.Fighter("Reserve", 2)), 2, 2, Control.Idle);
            if (ui)
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 4, 10, Control.Ui)
                    .Npc("orc", "orc_warrior", 12, 10, Control.Idle)
                    .Tweak("hero", arm)
                    .Tweak("orc", Sturdy);
            else
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 12, 10, Control.Idle)
                    .Npc("archer", "orc_warrior", 4, 10, Control.Scripted)
                    .Tweak("hero", Ready)
                    .Tweak("archer", arm);
            b = b.StartCondition(shooter, CombatConditionType.Prone, -1)
                .Initiative(shooter, target, "reserve", "watcher")
                .Turn(shooter, 1,
                    Step.Assert("the shooter is prone with a loaded light crossbow and 10 bolts", ctx =>
                    {
                        CharacterController c = ctx.Get(shooter);
                        ItemData w = c.GetEquippedMainWeapon();
                        Fact(ctx, "loaded", w != null && w.IsCrossbowWeapon && w.IsLoaded);
                        NoteShooter(ctx, shooter, "before", AmmunitionType.Bolt);
                        return c.HasCondition(CombatConditionType.Prone);
                    }),
                    Step.Attack(target),
                    Step.Assert("after the shot", ctx => NoteShooter(ctx, shooter, "after", AmmunitionType.Bolt)));
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("The shooter holds a loaded crossbow and 10 bolts, prone", Expect.All(FactIs("loaded", true), FactIs("before.ammo", 10), FactIs("before.prone", true)))
                .Expect("A prone attacker may shoot a crossbow: one ranged shot (PHB p.151)", v =>
                {
                    TraceEvent a = FirstAttack(v, shooter, target, 1);
                    if (a == null) return ExpectResult.Fail("no shot by " + shooter);
                    return a.Bool("ranged") ? ExpectResult.Pass("ranged shot with " + a.Str("weapon"), a.Seq) : ExpectResult.Fail("not ranged: " + a.Str("weapon"), a.Seq);
                })
                .Expect("One bolt spent, still prone (shooting does not stand it up)", Expect.All(FactIs("after.ammo", 9), FactIs("after.prone", true)))
                .Expect("No prone refusal", v => v.Log("only a crossbow or shuriken").Any() ? ExpectResult.Fail("a prone refusal line") : ExpectResult.Pass("none"))
                .Build();
        }

        /// <summary>
        /// The AI's prone start reads the same rule (AIService.PlannedActionWorksProne; CMB-196, R1): a prone skeleton archer
        /// (Ranged Role, shortbow) at (10,10), AI-run, faces an idle fighter with a longbow at (17,10), who threatens it
        /// neither now nor after a move. Its shot does not work prone, so the ProneStart row is StandUp with worksProne=False:
        /// it stands up with its move action, then shoots the fighter with its standard action.
        /// </summary>
        private static ScenarioDef ProneArcherStandsAi()
        {
            return Scenario.Define("rules/cb-prone-archer-stands-ai", "A prone AI archer stands up, then shoots (PHB p.151, p.141; CMB-196)")
                .Tags("rules", "ranged", "prone", "ai", "combat-basics")
                .Covers("CMB-196", "combat basics step 3", "R1", "PHB p.151", "PHB p.141", "batch 14 step 13")
                .MaxRounds(1)
                .Npc("archer", "skeleton_archer", 10, 10, Control.Ai)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 17, 10, Control.Idle)
                .StartCondition("archer", CombatConditionType.Prone, -1)
                .Tweak("archer", Sturdy)
                .Tweak("hero", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                .Initiative("archer", "hero")
                .Expect("The archer's turn is an AI turn", Expect.Controller("archer", "ai"))
                .Expect("The decision trace records StandUp: its shot does not work prone", v =>
                {
                    List<global::AiDecisionTrace.Decision> rows = global::AiDecisionTrace.Ring.Concat(global::AiDecisionTrace.OpenRecords)
                        .SelectMany(t => t.Decisions).Where(d => d.Site == "ProneStart").ToList();
                    global::AiDecisionTrace.Decision hit = rows.FirstOrDefault(d => d.Chosen == "StandUp" && (d.Reason ?? "").Contains("worksProne=False"));
                    return hit != null ? ExpectResult.Pass("ProneStart StandUp [" + hit.Reason + "]")
                        : ExpectResult.Fail(rows.Count + " ProneStart row(s): " + string.Join(", ", rows.Select(r => r.Chosen + " [" + r.Reason + "]")));
                })
                .Expect("It stands up in round 1", v =>
                    v.Of("cond").Any(e => IsProneRemoved(e, "archer") && e.Round == 1) ? ExpectResult.Pass("stood up") : ExpectResult.Fail("still prone"))
                .Expect("Then it shoots the fighter, standing", v =>
                {
                    TraceEvent shot = FirstAttack(v, "archer", "hero", 1);
                    TraceEvent stood = v.Of("cond").FirstOrDefault(e => IsProneRemoved(e, "archer"));
                    if (shot == null) return ExpectResult.Fail("no shot");
                    if (stood == null) return ExpectResult.Fail("it shot without standing", shot.Seq);
                    return stood.Seq < shot.Seq && shot.Bool("ranged") ? ExpectResult.Pass("stood, then shot", stood.Seq, shot.Seq)
                        : ExpectResult.Fail("order or mode wrong", stood.Seq, shot.Seq);
                })
                .Expect("No prone refusal", v => v.Log("only a crossbow or shuriken").Any() ? ExpectResult.Fail("a prone refusal line") : ExpectResult.Pass("none"))
                .Build();
        }

        /// <summary>
        /// The executor's re-check after a ranged attack of opportunity (RunAttackSequence stage 7; CMB-196, R1): an archer
        /// (a fighter 2 with a longbow and 20 arrows) at (10,10) next to a wolf at (11,10) shoots an orc at (17,10). The shot
        /// provokes; the wolf's bite attack of opportunity hits (every d20 19) and its free trip wins (the wolf's Strength
        /// check forced to 20, the archer's to 2; MM p.283), so the archer is prone when its shot comes and loses it: no
        /// shot, the arrow kept. AI: the archer is a Scripted PC (the NPC turn path). Ui: the Ui hero presses Attack. The
        /// wolf acts first (a Pass), so it is not flat-footed (PHB p.137).
        /// </summary>
        private static ScenarioDef ProneArcherTrippedByAoO(bool ui)
        {
            string id = ui ? "rules/cb-prone-archer-tripped-by-aoo-ui" : "rules/cb-prone-archer-tripped-by-aoo";
            string shooter = ui ? "hero" : "archer";
            return Scenario.Define(id, (ui ? "A Ui archer" : "A Scripted archer") + " tripped by the attack of opportunity its shot provoked loses the shot (PHB p.151; CMB-196)")
                .Tags("rules", "ranged", "prone", "aoo", "combat-basics")
                .Covers("CMB-196", "CMB-125", "combat basics step 3", "R1", "PHB p.151", "PHB p.141", "MM p.283", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc(shooter, ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "Archer", 2)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("wolf", "wolf", 11, 10, Control.Scripted)
                .Npc("orc", "orc_warrior", 17, 10, Control.Idle)
                .Tweak(shooter, c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                .Tweak("wolf", Sturdy)
                .Tweak("orc", Sturdy)
                .RecordDice()
                .Force(20, 20, "Trip Strength check", -1)
                .Force(20, 2, "Trip defense check", -1)
                .Force(20, 19, null, -1)
                .Initiative("wolf", shooter, "orc")
                .Turn("wolf", 0, Step.Pass())
                .Turn(shooter, 1,
                    Step.Assert("the archer stands with a longbow and 20 arrows next to the wolf", ctx =>
                    {
                        NoteShooter(ctx, shooter, "before", AmmunitionType.Arrow);
                        return !ctx.Get(shooter).HasCondition(CombatConditionType.Prone);
                    }),
                    Step.Attack("orc"),
                    Step.Assert("after the shot", ctx => NoteShooter(ctx, shooter, "after", AmmunitionType.Arrow)))
                .Expect(ui ? "The hero's turn is a Ui turn" : "The archer's turn is a scripted turn", Expect.Controller(shooter, ui ? "ui" : "scripted"))
                .Expect("The shot provokes the wolf's attack of opportunity (PHB p.141)", v =>
                    v.AoOs("wolf", shooter, "ranged").Count == 1 ? ExpectResult.Pass("one ranged-attack AoO") : ExpectResult.Fail(v.AoOs("wolf", shooter, "ranged").Count + " ranged-attack AoOs"))
                .Expect("The wolf's bite trips the archer (MM p.283)", v =>
                    v.Conds(shooter, CombatConditionType.Prone).Any(e => e.Bool("added")) ? ExpectResult.Pass("prone added") : ExpectResult.Fail("no prone"))
                .Expect("The prone archer loses the shot (PHB p.151; CMB-196)", Expect.All(
                    v => v.Attacks(shooter, "orc", false, 1).Count == 0 ? ExpectResult.Pass("no shot") : ExpectResult.Fail("the prone archer shot"),
                    v => v.Log("cannot shoot after the attack of opportunity: .*only a crossbow or shuriken").Any() ? ExpectResult.Pass("re-check line") : ExpectResult.Fail("no re-check line")))
                .Expect("It started with 20 arrows and kept them all; it is prone", Expect.All(
                    FactIs("before.ammo", 20), FactIs("after.ammo", 20), FactIs("after.prone", true)))
                .Build();
        }

        /// <summary>
        /// The confused turn's "attack the caster" branch reads the prone rule (ConfusedBehaviorController; CMB-196, R1, D5):
        /// a prone, confused archer (a longbow and 20 arrows) whose confusion came from a creature 8 squares away rolls d% 05
        /// (attack the caster, PHB p.212). Its longbow is barred prone (PHB p.151), so it stands up first with its move action
        /// (no foe adjacent, nothing provoked), then shoots the caster with its standard action: no "cannot attack" line, no
        /// self-attack. AI: an AI-run orc warrior confused by the hero. Ui: the Ui hero confused by an orc, its forced turn
        /// running the same controller.
        /// </summary>
        private static ScenarioDef ProneConfusedArcherCaster(bool ui)
        {
            string id = ui ? "rules/cb-prone-confused-archer-caster-ui" : "rules/cb-prone-confused-archer-caster";
            string shooter = ui ? "hero" : "archer", caster = ui ? "orc" : "hero";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A prone confused Ui fighter" : "A prone confused AI orc") + " told to attack the caster stands up, then shoots (PHB p.212, p.151; CMB-196)")
                .Tags("rules", "ranged", "prone", "confused", "combat-basics")
                .Covers("CMB-196", "CMB-074", "combat basics step 3", "R1", "D5", "PHB p.151", "PHB p.212", "PC_NPC_PARITY")
                .MaxRounds(1);
            if (ui)
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 4, 10, Control.Ui)
                    .Npc("orc", "orc_warrior", 12, 10, Control.Idle)
                    .Tweak("hero", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                    .Tweak("orc", Sturdy);
            else
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 12, 10, Control.Idle)
                    .Npc("archer", "orc_warrior", 4, 10, Control.Ai)
                    .Tweak("hero", Ready)
                    .Tweak("archer", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); });
            b = b.StartCondition(shooter, CombatConditionType.Prone, -1)
                .OnSetup(ctx => ctx.Gm.ApplyCondition(ctx.Get(shooter), CombatConditionType.Confused, 3, ctx.Get(caster), sourceCategory: "Harness"))
                .Force(100, 5, null, 1) // the confusion roll: attack the caster (PHB p.212)
                .Initiative(shooter, caster);
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"));
            else
                b = b.Expect("The archer's turn is an AI turn", Expect.Controller("archer", "ai"));
            return b
                .Expect("It rolled 'attack the caster' (d% 05)", v =>
                    v.Log("is confused \\(d% 05\\)").Any() ? ExpectResult.Pass("rolled 05") : ExpectResult.Fail("no roll of 05"))
                .Expect("It stands up, then shoots the caster (PHB p.151, p.212)", v =>
                {
                    TraceEvent shot = FirstAttack(v, shooter, caster, 1);
                    TraceEvent stood = v.Of("cond").FirstOrDefault(e => IsProneRemoved(e, shooter));
                    if (stood == null) return ExpectResult.Fail("still prone");
                    if (shot == null) return ExpectResult.Fail("no shot at the caster", stood.Seq);
                    return stood.Seq < shot.Seq && shot.Bool("ranged") ? ExpectResult.Pass("stood, then shot", stood.Seq, shot.Seq)
                        : ExpectResult.Fail("order or mode wrong", stood.Seq, shot.Seq);
                })
                .Expect("No 'cannot attack' line, no self-attack", v =>
                    v.Log("cannot attack|attacks itself").Any() ? ExpectResult.Fail("a no-attack or self-attack line") : ExpectResult.Pass("none"))
                .Build();
        }

        // -- rules/cb-weapon-focus-other-weapon, -ui (CHR-008) --

        /// <summary>
        /// A fighter 4 with Weapon Focus (longsword) attacks an adjacent sturdy orc warrior with every d20 forced to 15:
        /// with its longsword in round 1, with a battleaxe (also one-handed and martial, so the same Strength term) in
        /// round 2. The round-2 modifier is 1 lower: Weapon Focus applies with the weapon it names only (PHB p.102). AI:
        /// "brute", a Scripted fighter (the NPC turn path). Ui: the Ui hero (the PC Attack button). Before the fix a bare
        /// "Weapon Focus" of the PC picker shared one weapon list with every weapon feat, and a "Name (weapon)" entry did
        /// nothing.
        /// </summary>
        private static ScenarioDef WeaponFocusOtherWeapon(bool ui)
        {
            string id = ui ? "rules/cb-weapon-focus-other-weapon-ui" : "rules/cb-weapon-focus-other-weapon";
            string attacker = ui ? "hero" : "brute";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter's" : "A Scripted fighter's") + " Weapon Focus (longsword) adds +1 with the longsword and nothing with a battleaxe (PHB p.102; CHR-008)")
                .Tags("rules", "feats", "weapon-focus", "combat-basics")
                .Covers("CHR-008", "combat basics step 4", "PHB p.102", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc(attacker, ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "Brute", 4, "Weapon Focus (longsword)")), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 11, 10, Control.Idle)
                .Npc("watcher", "orc_warrior", 18, 18, Control.Idle)
                .Tweak(attacker, c => { Sturdy(c); WieldMelee(c, ItemID.WeaponLongsword); })
                .Tweak("orc", Sturdy)
                .Force(20, 15, null, -1)
                .Initiative(attacker, "orc", "watcher")
                .Turn(attacker, 1,
                    Step.Assert("the longsword in hand; Weapon Focus names it", ctx =>
                    {
                        CharacterController c = ctx.Get(attacker);
                        int wf = FeatManager.GetWeaponFocusBonus(c.Stats, c.GetEquippedMainWeapon());
                        Fact(ctx, "wfLongsword", wf);
                        return wf == 1;
                    }),
                    Step.Attack("orc"))
                .Turn(attacker, 2,
                    Step.Assert("a battleaxe in hand; Weapon Focus does not name it", ctx =>
                    {
                        CharacterController c = ctx.Get(attacker);
                        WieldMelee(c, ItemID.WeaponBattleaxe);
                        int wf = FeatManager.GetWeaponFocusBonus(c.Stats, c.GetEquippedMainWeapon());
                        Fact(ctx, "wfBattleaxe", wf);
                        return wf == 0;
                    }),
                    Step.Attack("orc"));
            if (ui)
                b = b.Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"));
            return b
                .Expect("Weapon Focus names the longsword (+1) and not the battleaxe (+0)", Expect.All(FactIs("wfLongsword", 1), FactIs("wfBattleaxe", 0)))
                .Expect("The battleaxe attack's modifier is 1 lower than the longsword's (PHB p.102; CHR-008)", v =>
                {
                    TraceEvent r1 = FirstAttack(v, attacker, "orc", 1), r2 = FirstAttack(v, attacker, "orc", 2);
                    if (r1 == null || r2 == null) return ExpectResult.Fail("missing attack (round 1 " + (r1 != null) + ", round 2 " + (r2 != null) + ")");
                    bool weapons = (r1.Str("weapon") ?? "").IndexOf("Longsword", StringComparison.OrdinalIgnoreCase) >= 0
                        && (r2.Str("weapon") ?? "").IndexOf("Battleaxe", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!weapons) return ExpectResult.Fail("weapons " + r1.Str("weapon") + " / " + r2.Str("weapon"), r1.Seq, r2.Seq);
                    int gap = r1.Int("mod") - r2.Int("mod");
                    return gap == 1 ? ExpectResult.Pass("mods " + r1.Int("mod") + " / " + r2.Int("mod"), r1.Seq, r2.Seq)
                        : ExpectResult.Fail("mods " + r1.Int("mod") + " / " + r2.Int("mod") + ": gap " + gap + ", expected 1", r1.Seq, r2.Seq);
                })
                .Build();
        }

        // -- rules/cb-improved-critical-keen-no-stack, -ui (CMB-010) --

        /// <summary>
        /// A fighter 8 with Improved Critical (longsword) and a +1 keen longsword (17-20) attacks an adjacent sturdy orc
        /// warrior: the first attack d20 (after the three initiative rolls) is forced to 16, every later one to 17. Improved Critical and keen do not stack (PHB p.95,
        /// p.225), so the threat range stays 17-20: round 1's 16 is no threat, round 2's 17 is. AI: "brute", a Scripted
        /// fighter (the NPC turn path). Ui: the Ui hero (the PC Attack button). Before the fix Improved Critical doubled the
        /// keen range to 13-20 (and applied to every weapon).
        /// </summary>
        private static ScenarioDef ImprovedCriticalKeenNoStack(bool ui)
        {
            string id = ui ? "rules/cb-improved-critical-keen-no-stack-ui" : "rules/cb-improved-critical-keen-no-stack";
            string attacker = ui ? "hero" : "brute";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter's" : "A Scripted fighter's") + " Improved Critical (longsword) does not stack with keen: 17-20 (PHB p.95; CMB-010)")
                .Tags("rules", "feats", "critical", "combat-basics")
                .Covers("CMB-010", "CHR-008", "combat basics step 4", "PHB p.95", "PHB p.225", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc(attacker, ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "Brute", 8, "Improved Critical (longsword)")), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 11, 10, Control.Idle)
                .Npc("watcher", "orc_warrior", 18, 18, Control.Idle)
                .Tweak(attacker, c =>
                {
                    Sturdy(c);
                    WieldMelee(c, ItemID.WeaponLongsword);
                    global::Inventory inv = Inv(c);
                    if (inv != null)
                    {
                        inv.RightHandSlot = EnchantmentFactory.CreateSimpleEnchantedWeapon(ItemIDs.LONGSWORD, 1, EnchantmentType.Keen);
                        inv.RecalculateStats();
                    }
                })
                .Tweak("orc", Sturdy)
                .Force(20, 17, null, 3) // the three initiative d20s at setup
                .Force(20, 16, null, 1) // round 1's attack
                .Force(20, 17, null, -1)
                .Initiative(attacker, "orc", "watcher")
                .Turn(attacker, 1,
                    Step.Assert("a keen longsword in hand; its threat range with Improved Critical", ctx =>
                    {
                        CharacterController c = ctx.Get(attacker);
                        ItemData sword = c.GetEquippedMainWeapon();
                        bool keen = sword != null && sword.HasEnchantment(EnchantmentType.Keen);
                        AttackBonusBreakdown bd = c.BuildAttackBonus(ctx.Get("orc"), sword, false, null, false, 0,
                            c.Stats.BaseAttackBonus, false);
                        Fact(ctx, "keen", keen);
                        Fact(ctx, "swordThreatMin", sword != null ? sword.CritThreatMin : 0);
                        Fact(ctx, "threatMin", bd.CritThreatMin);
                        return keen && bd.CritThreatMin == 17;
                    }),
                    Step.Attack("orc"))
                .Turn(attacker, 2, Step.Attack("orc"));
            if (ui)
                b = b.Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"));
            return b
                .Expect("The keen longsword threatens on 17-20, and Improved Critical leaves it there (PHB p.95)",
                    Expect.All(FactIs("keen", true), FactIs("swordThreatMin", 17), FactIs("threatMin", 17)))
                .Expect("A d20 of 16 is no threat; a 17 is (no 13-20 range; CMB-010)", v =>
                {
                    TraceEvent r1 = FirstAttack(v, attacker, "orc", 1), r2 = FirstAttack(v, attacker, "orc", 2);
                    if (r1 == null || r2 == null) return ExpectResult.Fail("missing attack (round 1 " + (r1 != null) + ", round 2 " + (r2 != null) + ")");
                    if (r1.Int("die") != 16 || r2.Int("die") != 17)
                        return ExpectResult.Inconclusive("dice " + r1.Int("die") + " / " + r2.Int("die"));
                    return !r1.Bool("threat") && r2.Bool("threat")
                        ? ExpectResult.Pass("16: no threat; 17: threat", r1.Seq, r2.Seq)
                        : ExpectResult.Fail("16 threat " + r1.Bool("threat") + ", 17 threat " + r2.Bool("threat"), r1.Seq, r2.Seq);
                })
                .Build();
        }

        // -- rules/cb-wolf-weapon-focus-bite, -ui (CHR-008) --

        /// <summary>
        /// A wolf (MM p.283: Bite +3 melee; BAB +1, Str +1, Weapon Focus (bite) +1) bites an adjacent sturdy fighter with
        /// every d20 forced to 15: the bite's modifier is +3, the Weapon Focus (bite) of its entry included. AI: the wolf is a
        /// Scripted enemy (the NPC turn path) biting the fighter. Ui: the wolf is a Ui creature on the party's side (the PC
        /// turn path) biting an orc warrior. Before the fix the attack math looked the feat up for an unarmed strike, so the
        /// bite was +2.
        /// </summary>
        private static ScenarioDef WolfWeaponFocusBite(bool ui)
        {
            string id = ui ? "rules/cb-wolf-weapon-focus-bite-ui" : "rules/cb-wolf-weapon-focus-bite";
            string target = ui ? "orc" : "hero";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui wolf's" : "A Scripted wolf's") + " bite attacks at +3 with its Weapon Focus (bite) (MM p.283; CHR-008)")
                .Tags("rules", "feats", "weapon-focus", "natural-attack", "combat-basics")
                .Covers("CHR-008", "combat basics step 4", "MM p.283", "MM p.304", "PC_NPC_PARITY")
                .MaxRounds(1);
            if (ui)
            {
                b = b.Npc("wolf", "wolf", 10, 10, Control.Ui, CharacterTeam.Player)
                    .Npc("orc", "orc_warrior", 11, 10, Control.Idle)
                    .Tweak("orc", Sturdy);
            }
            else
            {
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 11, 10, Control.Idle)
                    .Npc("wolf", "wolf", 10, 10, Control.Scripted)
                    .Tweak("hero", Ready);
            }
            b = b.Tweak("wolf", Sturdy)
                .Force(20, 15, null, -1)
                .Initiative("wolf", target)
                .Turn("wolf", 1,
                    Step.Assert("the wolf's bite and its Weapon Focus", ctx =>
                    {
                        CharacterController c = ctx.Get("wolf");
                        NaturalAttackDefinition bite = c.Stats.GetPrimaryNaturalAttack();
                        int preview = bite != null ? c.Stats.GetNaturalAttackBonus(bite) : int.MinValue;
                        Fact(ctx, "bitePreview", preview);
                        Fact(ctx, "wfBite", bite != null ? FeatManager.GetWeaponFocusBonus(c.Stats, bite.Name) : -1);
                        return preview == 3;
                    }),
                    Step.Attack(target));
            if (ui)
                b = b.Expect("The wolf's turn is a Ui turn", Expect.Controller("wolf", "ui"));
            return b
                .Expect("The bite's preview is +3 with Weapon Focus (bite) +1 (MM p.283)", Expect.All(FactIs("bitePreview", 3), FactIs("wfBite", 1)))
                .Expect("The bite attacks at +3 (MM p.283; CHR-008)", v =>
                {
                    TraceEvent a = FirstAttack(v, "wolf", target, 1);
                    if (a == null) return ExpectResult.Fail("no bite");
                    return a.Int("mod") == 3 ? ExpectResult.Pass("mod +3 (" + a.Str("weapon") + ")", a.Seq)
                        : ExpectResult.Fail("mod " + a.Int("mod") + " (" + a.Str("weapon") + "), expected +3", a.Seq);
                })
                .Build();
        }

        // -- rules/cb-natural-full-attack-weapon-focus, -ui (CHR-008) --

        /// <summary>
        /// A black bear (MM p.269: 2 claws +6 melee, bite +1 melee; BAB +2, Str +4, the bite secondary at -5) given a test
        /// stand-in Weapon Focus (claw) makes a full attack on an adjacent sturdy foe with every d20 forced to 15: each claw
        /// is +7 (Weapon Focus counts with the claw it names), the bite stays +1 (no Weapon Focus, still -5 secondary;
        /// PHB p.102, MM p.312). This is the full attack's natural sequence (CharacterController.WithNaturalAttackWeaponFeats),
        /// the path the single Attack scenarios above do not reach. The trace names a natural attack "Unarmed strike"
        /// (TST-053), so the sequence is read by its order and modifiers. AI: the bear is a Scripted enemy (the NPC turn path)
        /// against the fighter. Ui: the bear is a Ui creature on the party's side (the PC turn path) against an orc warrior.
        /// </summary>
        private static ScenarioDef NaturalFullAttackWeaponFocus(bool ui)
        {
            string id = ui ? "rules/cb-natural-full-attack-weapon-focus-ui" : "rules/cb-natural-full-attack-weapon-focus";
            string target = ui ? "orc" : "hero";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui black bear's" : "A Scripted black bear's") + " full attack: Weapon Focus (claw) on both claws, not the bite (PHB p.102; CHR-008)")
                .Tags("rules", "feats", "weapon-focus", "natural-attack", "full-attack", "combat-basics")
                .Covers("CHR-008", "combat basics step 4", "MM p.269", "MM p.312", "PHB p.102", "PC_NPC_PARITY")
                .MaxRounds(1);
            if (ui)
            {
                b = b.Npc("bear", "black_bear", 10, 10, Control.Ui, CharacterTeam.Player)
                    .Npc("orc", "orc_warrior", 11, 10, Control.Idle)
                    .Tweak("orc", Sturdy);
            }
            else
            {
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 11, 10, Control.Idle)
                    .Npc("bear", "black_bear", 10, 10, Control.Scripted)
                    .Tweak("hero", Ready);
            }
            b = b.Tweak("bear", c =>
                {
                    Sturdy(c);
                    c.Stats.AddFeat("Weapon Focus (claw)"); // test stand-in: the MM black bear has Endurance and Run
                })
                .Force(20, 15, null, -1)
                .Initiative("bear", target)
                .Turn("bear", 1, Step.FullAttack(target));
            if (ui)
                b = b.Expect("The bear's turn is a Ui turn", Expect.Controller("bear", "ui"));
            return b
                .Expect("Claw +7, claw +7, bite +1: Weapon Focus (claw) on the claws only, the bite still -5 secondary (PHB p.102; MM p.269)", v =>
                {
                    List<TraceEvent> hits = v.Attacks("bear", target, false, 1);
                    string detail = string.Join("; ", hits.Select(e => "mod " + e.Int("mod") + " " + e.Str("dice")));
                    if (hits.Count != 3)
                        return ExpectResult.Fail(hits.Count + " attacks: " + (detail.Length > 0 ? detail : "none"));
                    bool mods = hits[0].Int("mod") == 7 && hits[1].Int("mod") == 7 && hits[2].Int("mod") == 1;
                    return mods ? ExpectResult.Pass(detail, hits.Select(e => e.Seq).ToArray())
                        : ExpectResult.Fail(detail + ", expected +7, +7, +1", hits.Select(e => e.Seq).ToArray());
                })
                .Build();
        }

        // -- rules/cb-exotic-proficiency-spiked-chain, -ui (CHR-022) --

        /// <summary>
        /// A fighter 4 (simple and martial weapons, not exotic ones, PHB p.37) wields a spiked chain (exotic, two-handed,
        /// reach that also hits adjacent foes, PHB p.118) and attacks an adjacent sturdy orc warrior with every d20 forced
        /// to 15: in round 1 without Exotic Weapon Proficiency (spiked chain), so its breakdown carries the -4 (PHB p.113),
        /// in round 2 after the feat is added (CharacterStats.AddFeat, the path an NPC entry and the PC picker share), with
        /// no penalty: the round-2 modifier is 4 higher. AI: "brute", a Scripted fighter (the NPC turn path). Ui: the Ui hero
        /// (the PC Attack button). Before the fix the feat did not exist, and the "Name (weapon)" entry did nothing.
        /// </summary>
        private static ScenarioDef ExoticProficiencySpikedChain(bool ui)
        {
            string id = ui ? "rules/cb-exotic-proficiency-spiked-chain-ui" : "rules/cb-exotic-proficiency-spiked-chain";
            string attacker = ui ? "hero" : "brute";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter's" : "A Scripted fighter's") + " spiked chain: -4 without Exotic Weapon Proficiency (spiked chain), none with it (PHB p.94; CHR-022)")
                .Tags("rules", "feats", "proficiency", "combat-basics")
                .Covers("CHR-022", "combat basics step 5", "PHB p.94", "PHB p.113", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc(attacker, ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "Brute", 4)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 11, 10, Control.Idle)
                .Npc("watcher", "orc_warrior", 18, 18, Control.Idle)
                .Tweak(attacker, c => { Sturdy(c); WieldSpikedChain(c); })
                .Tweak("orc", Sturdy)
                .Force(20, 15, null, -1)
                .Initiative(attacker, "orc", "watcher")
                .Turn(attacker, 1,
                    Step.Assert("a spiked chain in hand, no Exotic Weapon Proficiency: -4", ctx =>
                    {
                        CharacterController c = ctx.Get(attacker);
                        ItemData chain = c.GetEquippedMainWeapon();
                        int penalty = c.Stats.GetWeaponNonProficiencyPenalty(chain);
                        Fact(ctx, "chain", chain != null ? chain.Id : "none");
                        Fact(ctx, "penaltyBefore", penalty);
                        return chain != null && chain.Id == ItemIDs.SPIKED_CHAIN && penalty == -4;
                    }),
                    Step.Attack("orc"))
                .Turn(attacker, 2,
                    Step.Assert("Exotic Weapon Proficiency (spiked chain) taken: no penalty", ctx =>
                    {
                        CharacterController c = ctx.Get(attacker);
                        c.Stats.AddFeat("Exotic Weapon Proficiency (spiked chain)");
                        int penalty = c.Stats.GetWeaponNonProficiencyPenalty(c.GetEquippedMainWeapon());
                        Fact(ctx, "penaltyAfter", penalty);
                        return penalty == 0;
                    }),
                    Step.Attack("orc"));
            if (ui)
                b = b.Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"));
            return b
                .Expect("The spiked chain is wielded; -4 without the feat, 0 with it (PHB p.94, p.113)",
                    Expect.All(FactIs("chain", ItemIDs.SPIKED_CHAIN), FactIs("penaltyBefore", -4), FactIs("penaltyAfter", 0)))
                .Expect("The round-2 attack's modifier is 4 higher than round 1's (CHR-022)", v =>
                {
                    TraceEvent r1 = FirstAttack(v, attacker, "orc", 1), r2 = FirstAttack(v, attacker, "orc", 2);
                    if (r1 == null || r2 == null) return ExpectResult.Fail("missing attack (round 1 " + (r1 != null) + ", round 2 " + (r2 != null) + ")");
                    bool weapons = (r1.Str("weapon") ?? "").IndexOf("Spiked Chain", StringComparison.OrdinalIgnoreCase) >= 0
                        && (r2.Str("weapon") ?? "").IndexOf("Spiked Chain", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!weapons) return ExpectResult.Fail("weapons " + r1.Str("weapon") + " / " + r2.Str("weapon"), r1.Seq, r2.Seq);
                    int gap = r2.Int("mod") - r1.Int("mod");
                    return gap == 4 ? ExpectResult.Pass("mods " + r1.Int("mod") + " / " + r2.Int("mod"), r1.Seq, r2.Seq)
                        : ExpectResult.Fail("mods " + r1.Int("mod") + " / " + r2.Int("mod") + ": gap " + gap + ", expected 4", r1.Seq, r2.Seq);
                })
                .Build();
        }

        // -- rules/cb-gore-with-greataxe, -ui (CMB-077) --

        /// <summary>
        /// A minotaur (MM p.188: BAB +6, Str 19, Large; greataxe +9/+4 and gore +4) full attacks an adjacent sturdy foe with
        /// every d20 forced to 15: the two greataxe steps (+9, +4), then the gore as a secondary natural attack beside the
        /// weapon at +4 (full BAB -5) with half Strength (MM p.311-312). It holds the greataxe its
        /// entry lists, and its Power Attack feat is taken away (a test stand-in) so no Power Attack choice moves the modifiers. AI: the minotaur is a Scripted enemy (the NPC turn path) against the
        /// fighter. Ui: a Ui minotaur on the party's side (the PC Full Attack button) against an orc warrior. Before the fix a
        /// creature holding a weapon never used its natural attacks, so it made two attacks. The trace names a natural attack
        /// "Unarmed strike" (TST-053), so the gore is read by its 1d8.
        /// </summary>
        private static ScenarioDef GoreWithGreataxe(bool ui)
        {
            string id = ui ? "rules/cb-gore-with-greataxe-ui" : "rules/cb-gore-with-greataxe";
            string target = ui ? "orc" : "hero";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui minotaur's" : "A Scripted minotaur's") + " full attack: greataxe +9/+4, then its gore +4 beside the weapon (MM p.311; CMB-077)")
                .Tags("rules", "natural-attack", "full-attack", "combat-basics")
                .Covers("CMB-077", "combat basics step 6", "MM p.188", "MM p.311", "MM p.312", "PC_NPC_PARITY")
                .MaxRounds(1);
            if (ui)
            {
                b = b.Npc("minotaur", "minotaur", 10, 10, Control.Ui, CharacterTeam.Player)
                    .Npc("orc", "orc_warrior", 12, 10, Control.Idle)
                    .Tweak("orc", Sturdy);
            }
            else
            {
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 12, 10, Control.Idle)
                    .Npc("minotaur", "minotaur", 10, 10, Control.Scripted)
                    .Tweak("hero", Ready);
            }
            b = b.Tweak("minotaur", c =>
                {
                    Sturdy(c);
                    c.Stats.Feats.Remove("Power Attack"); // test stand-in: no Power Attack choice moves the modifiers
                    c.SetPowerAttack(0);
                })
                .Force(20, 15, null, -1)
                .Initiative("minotaur", target)
                .Turn("minotaur", 1,
                    Step.Assert("a greataxe in hand and the gore beside it", ctx =>
                    {
                        CharacterController c = ctx.Get("minotaur");
                        ItemData axe = c.GetEquippedMainWeapon();
                        List<int> beside = c.GetNaturalAttackIndicesBesideWeapon();
                        Fact(ctx, "weapon", axe != null ? axe.Id : "none");
                        Fact(ctx, "beside", beside.Count);
                        return axe != null && beside.Count == 1;
                    }),
                    Step.FullAttack(target));
            if (ui)
                b = b.Expect("The minotaur's turn is a Ui turn", Expect.Controller("minotaur", "ui"));
            return b
                .Expect("The minotaur holds its greataxe, and one natural attack (the gore) is beside it",
                    Expect.All(FactIs("weapon", ItemIDs.GREATAXE), FactIs("beside", 1)))
                .Expect("Greataxe +9, greataxe +4, gore (1d8) +4 with half STR: the MM full attack (MM p.188, p.311-312; CMB-077)", v =>
                {
                    List<TraceEvent> hits = v.Attacks("minotaur", target, false, 1);
                    string detail = string.Join("; ", hits.Select(e => "mod " + NetMod(e) + " " + e.Str("dice") + " dmgMod " + e.Int("dmgMod")));
                    if (hits.Count != 3)
                        return ExpectResult.Fail(hits.Count + " attacks: " + (detail.Length > 0 ? detail : "none"));
                    bool ok = NetMod(hits[0]) == 9 && NetMod(hits[1]) == 4 && NetMod(hits[2]) == 4
                        && hits[2].Str("dice") == "1d8" && hits[0].Str("dice") != "1d8" && hits[2].Int("dmgMod") == 2;
                    return ok ? ExpectResult.Pass(detail, hits.Select(e => e.Seq).ToArray())
                        : ExpectResult.Fail(detail + ", expected +9, +4, then 1d8 at +4 with +2 damage", hits.Select(e => e.Seq).ToArray());
                })
                .Build();
        }

        // -- rules/cb-claw-vs-zombie-dr, -ui (CMB-140) --

        /// <summary>
        /// A black bear (MM p.269: 2 claws 1d4+4, bite 1d6+2) full attacks a sturdy human zombie (DR 5/slashing, MM p.266)
        /// with every d20 forced to 15, so every attack hits: a claw is piercing and slashing and a bite bludgeoning, piercing
        /// and slashing (MM p.312), so each hit's damage gets past the reduction whole (the trace's dmg equals its weaponDmg).
        /// Before the fix every natural attack hit was bludgeoning only, and each lost 5 to the reduction. AI: the bear is a
        /// Scripted enemy (the NPC turn path) against a zombie on the party's side. Ui: a Ui bear on the party's side (the PC
        /// Full Attack button) against an enemy zombie.
        /// </summary>
        private static ScenarioDef ClawVsZombieDr(bool ui)
        {
            string id = ui ? "rules/cb-claw-vs-zombie-dr-ui" : "rules/cb-claw-vs-zombie-dr";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui black bear's" : "A Scripted black bear's") + " claws and bite get past a zombie's DR 5/slashing (MM p.312; CMB-140)")
                .Tags("rules", "natural-attack", "damage-reduction", "full-attack", "combat-basics")
                .Covers("CMB-140", "combat basics step 6", "MM p.269", "MM p.312", "MM p.307", "PC_NPC_PARITY")
                .MaxRounds(1);
            b = ui
                ? b.Npc("bear", "black_bear", 10, 10, Control.Ui, CharacterTeam.Player)
                    .Npc("zombie", "zombie_shambler", 11, 10, Control.Idle)
                : b.Npc("bear", "black_bear", 10, 10, Control.Scripted)
                    .Npc("zombie", "zombie_shambler", 11, 10, Control.Idle, CharacterTeam.Player);
            b = b.Tweak("bear", Sturdy)
                .Tweak("zombie", Sturdy)
                .Force(20, 15, null, -1)
                .Initiative("bear", "zombie")
                .Turn("bear", 1,
                    Step.Assert("the zombie's DR 5/slashing", ctx =>
                    {
                        CharacterController z = ctx.Get("zombie");
                        bool dr = z.Stats.DamageReductions.Any(e => e != null && e.Amount == 5 && e.BypassAnyTag == DamageBypassTag.Slashing);
                        Fact(ctx, "zombieDr", dr);
                        return dr;
                    }),
                    Step.FullAttack("zombie"));
            if (ui)
                b = b.Expect("The bear's turn is a Ui turn", Expect.Controller("bear", "ui"));
            return b
                .Expect("The zombie has DR 5/slashing (MM p.266)", FactIs("zombieDr", true))
                .Expect("Claw, claw and bite all hit, each for its full damage through DR 5/slashing (MM p.312; CMB-140)", v =>
                {
                    List<TraceEvent> hits = v.Attacks("bear", "zombie", false, 1);
                    string detail = string.Join("; ", hits.Select(e => e.Str("dice") + " hit " + e.Bool("hit") + " dmg " + e.Int("dmg") + "/" + e.Int("weaponDmg")));
                    if (hits.Count != 3)
                        return ExpectResult.Fail(hits.Count + " attacks: " + (detail.Length > 0 ? detail : "none"));
                    bool ok = hits.All(e => e.Bool("hit") && e.Int("weaponDmg") > 0 && e.Int("dmg") == e.Int("weaponDmg"));
                    return ok ? ExpectResult.Pass(detail, hits.Select(e => e.Seq).ToArray())
                        : ExpectResult.Fail(detail + ", expected every hit's damage whole", hits.Select(e => e.Seq).ToArray());
                })
                .Build();
        }

        // -- rules/cb-club-claw-troglodyte, -ui (CMB-077; the step 6 review) --

        /// <summary>
        /// A troglodyte (MM p.246: BAB +1, Multiattack; club +1, claw -1, bite -1) handed a plain club with its off hand empty,
        /// its Str raised to 14 (a test stand-in, so the Strength shares show), full attacks an adjacent sturdy foe with every
        /// d20 forced to 15: club +3 with 1x Strength (+2: a creature with claws holds a one-handed weapon in one hand, not
        /// with step 2's R6 grip), then one claw +1 (1d4, half Strength +1) from the free hand and the bite +1 (1d4, +1) as
        /// secondary attacks beside the club (MM p.311-312). Before the review the club took the R6 grip (+3 damage) and only
        /// the bite joined. AI: a Scripted troglodyte (the NPC turn path) against the fighter. Ui: a Ui troglodyte on the
        /// party's side (the PC Full Attack button) against an orc warrior.
        /// </summary>
        private static ScenarioDef ClubClawTroglodyte(bool ui)
        {
            string id = ui ? "rules/cb-club-claw-troglodyte-ui" : "rules/cb-club-claw-troglodyte";
            string target = ui ? "orc" : "hero";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui troglodyte's" : "A Scripted troglodyte's") + " full attack: club in one hand, then a claw and the bite beside it (MM p.246, p.311)")
                .Tags("rules", "natural-attack", "full-attack", "combat-basics")
                .Covers("CMB-077", "combat basics step 6", "MM p.246", "MM p.311", "MM p.312", "PC_NPC_PARITY")
                .MaxRounds(1);
            if (ui)
            {
                b = b.Npc("trog", "troglodyte", 10, 10, Control.Ui, CharacterTeam.Player)
                    .Npc("orc", "orc_warrior", 11, 10, Control.Idle)
                    .Tweak("orc", Sturdy);
            }
            else
            {
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 11, 10, Control.Idle)
                    .Npc("trog", "troglodyte", 10, 10, Control.Scripted)
                    .Tweak("hero", Ready);
            }
            b = b.Tweak("trog", c =>
                {
                    Sturdy(c);
                    c.Stats.STR = 14; // test stand-in: the Strength shares show (MM: Str 10)
                    WieldMelee(c, ItemID.WeaponClub);
                })
                .Force(20, 15, null, -1)
                .Initiative("trog", target)
                .Turn("trog", 1,
                    Step.Assert("a club in one hand, a claw and the bite beside it", ctx =>
                    {
                        CharacterController c = ctx.Get("trog");
                        ItemData club = c.GetEquippedMainWeapon();
                        List<int> beside = c.GetNaturalAttackIndicesBesideWeapon();
                        Fact(ctx, "weapon", club != null ? club.Id : "none");
                        Fact(ctx, "beside", beside.Count);
                        Fact(ctx, "twoHands", club != null && c.HoldsOneHandedWeaponInTwoHands(club));
                        return club != null && beside.Count == 2;
                    }),
                    Step.FullAttack(target));
            if (ui)
                b = b.Expect("The troglodyte's turn is a Ui turn", Expect.Controller("trog", "ui"));
            return b
                .Expect("The troglodyte holds its club in one hand, with one claw and the bite beside it",
                    Expect.All(FactIs("weapon", ItemIDs.CLUB), FactIs("beside", 2), FactIs("twoHands", false)))
                .Expect("Club +3 (1d6, +2), claw +1 (1d4, +1), bite +1 (1d4, +1): the MM's club, claw and bite (MM p.246, p.311-312)", v =>
                {
                    List<TraceEvent> hits = v.Attacks("trog", target, false, 1);
                    string detail = string.Join("; ", hits.Select(e => "mod " + NetMod(e) + " " + e.Str("dice") + " dmgMod " + e.Int("dmgMod")));
                    if (hits.Count != 3)
                        return ExpectResult.Fail(hits.Count + " attacks: " + (detail.Length > 0 ? detail : "none"));
                    bool ok = NetMod(hits[0]) == 3 && hits[0].Str("dice") == "1d6" && hits[0].Int("dmgMod") == 2
                        && NetMod(hits[1]) == 1 && hits[1].Str("dice") == "1d4" && hits[1].Int("dmgMod") == 1
                        && NetMod(hits[2]) == 1 && hits[2].Str("dice") == "1d4" && hits[2].Int("dmgMod") == 1;
                    return ok ? ExpectResult.Pass(detail, hits.Select(e => e.Seq).ToArray())
                        : ExpectResult.Fail(detail + ", expected club +3 (1d6, +2), then 1d4 at +1 (+1) twice", hits.Select(e => e.Seq).ToArray());
                })
                .Build();
        }

        // -- rules/cb-xill-swords-claws (CMB-077; the step 6 review) --

        /// <summary>
        /// A xill (MM p.259: BAB +5, Str 14, Multiattack, Improved Grab on a claw; two short swords in its weapon hands, its
        /// claws on its second pair of arms, `UsesHand = false`) full attacks an adjacent sturdy fighter with every d20 forced
        /// to 15: its short-sword steps first, then its claws (+5: full BAB +7 less the -2 of Multiattack; half Strength +1) and
        /// the bite (1d3) beside the swords. A claw hit may start Improved Grab's grapple (MM p.310), which ends the sequence
        /// (PHB p.156): so either every natural attack is made, or the xill grapples or holds after its last one. The xill's
        /// data bite is not the MM's (CRE-254). Scripted xill (the NPC turn path); no PC rule beyond the pair above, so no
        /// -ui pair.
        /// </summary>
        private static ScenarioDef XillSwordsClaws()
        {
            return Scenario.Define("rules/cb-xill-swords-claws", "A Scripted xill's full attack: short swords, then claws and the bite beside them, Improved Grab on a claw (MM p.259, p.311)")
                .Tags("rules", "natural-attack", "full-attack", "improved-grab", "combat-basics")
                .Covers("CMB-077", "combat basics step 6", "MM p.259", "MM p.310", "MM p.311", "MM p.312")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 11, 10, Control.Idle)
                .Npc("xill", "xill", 10, 10, Control.Scripted)
                .Tweak("hero", Ready)
                .Tweak("xill", Sturdy)
                .Force(20, 15, null, -1)
                .Initiative("xill", "hero")
                .Turn("xill", 1,
                    Step.Assert("two short swords in hand, both claws and the bite beside them", ctx =>
                    {
                        CharacterController c = ctx.Get("xill");
                        ItemData main = c.GetEquippedMainWeapon();
                        List<int> beside = c.GetNaturalAttackIndicesBesideWeapon();
                        bool shortSword = main != null && main.Id == ItemIDs.SHORT_SWORD;
                        Fact(ctx, "shortSword", shortSword);
                        Fact(ctx, "beside", beside.Count);
                        return shortSword && beside.Count == 3;
                    }),
                    Step.FullAttack("hero"),
                    Step.Assert("after", ctx =>
                    {
                        CharacterController c = ctx.Get("xill");
                        Fact(ctx, "grabbed", c.IsGrappling() || c.IsHoldingWithImprovedGrab());
                        return true;
                    }))
                .Expect("The xill holds a short sword, and both claws and the bite are beside its weapons",
                    Expect.All(FactIs("shortSword", true), FactIs("beside", 3)))
                .Expect("The swords' steps, then the claws at +5 (+1 damage) and the bite; a claw's grab may end the sequence (MM p.259, p.310-312)", v =>
                {
                    List<TraceEvent> hits = v.Attacks("xill", "hero", false, 1);
                    string detail = string.Join("; ", hits.Select(e => "mod " + NetMod(e) + " " + e.Str("dice") + " dmgMod " + e.Int("dmgMod")));
                    int firstNatural = hits.FindIndex(e => e.Str("dice") != "1d6");
                    if (firstNatural < 1)
                        return ExpectResult.Fail("no sword step before a natural attack: " + (detail.Length > 0 ? detail : "none"));
                    List<TraceEvent> naturals = hits.Skip(firstNatural).ToList();
                    bool grabbed = FactOf(v, "grabbed") == "True";
                    bool ok = naturals.All(e => e.Str("dice") != "1d6")
                        && naturals[0].Str("dice") == "1d4" && NetMod(naturals[0]) == 5 && naturals[0].Int("dmgMod") == 1
                        && naturals.Count <= 3 && (naturals.Count == 3 || grabbed)
                        && (naturals.Count < 2 || naturals[1].Str("dice") == "1d4")
                        && (naturals.Count < 3 || naturals[2].Str("dice") == "1d3");
                    return ok ? ExpectResult.Pass(detail + (grabbed ? " (grabbed)" : string.Empty), hits.Select(e => e.Seq).ToArray())
                        : ExpectResult.Fail(detail + (grabbed ? " (grabbed)" : string.Empty) + ", expected the swords, then claw +5 (+1), claw, bite (1d3), or a grab after a claw", hits.Select(e => e.Seq).ToArray());
                })
                .Build();
        }

        // -- Step 7 helpers --

        /// <summary>A Human wizard: STR 10, DEX 12, CON 12, INT 16; BAB from the class table; Wizard kit.</summary>
        private static CharacterStats Wizard(string name, int level)
        {
            var s = new CharacterStats(
                name: name, level: level, characterClass: "Wizard",
                str: 10, dex: 12, con: 12, wis: 10, intelligence: 16, cha: 10,
                bab: 0, armorBonus: 0, shieldBonus: 0,
                damageDice: 6, damageCount: 1, bonusDamage: 0,
                baseSpeed: 6, atkRange: 1, baseHitDieHP: 6 * level, raceName: "Human");
            s.CharacterAlignment = Alignment.TrueNeutral;
            s.EnsureMulticlassDataInitialized();
            return s;
        }

        /// <summary>Puts a clone of <paramref name="spellId"/> into the first unused regular slot of <paramref name="level"/>; throws when there is none.</summary>
        private static void Prepare(CharacterController c, int level, string spellId)
        {
            SpellcastingComponent sc = c.Spellcasting;
            if (sc == null || sc.SpellSlots == null)
                throw new InvalidOperationException(c.Stats.CharacterName + " has no spellcasting to prepare " + spellId + " in");
            SpellSlot slot = sc.SpellSlots.FirstOrDefault(x => x != null && x.Level == level && !x.IsDomainSlot && !x.IsUsed);
            if (slot == null)
                throw new InvalidOperationException(c.Stats.CharacterName + " has no regular level-" + level + " slot for " + spellId);
            slot.PreparedSpell = SpellDatabase.GetSpell(spellId).Clone();
            sc.SyncPreparedSpellsFromSlots();
        }

        /// <summary>Empties every prepared slot of <paramref name="c"/>, then prepares <paramref name="spellId"/> alone (the AI then has one spell to weigh).</summary>
        private static void PrepareOnly(CharacterController c, int level, string spellId)
        {
            SpellcastingComponent sc = c.Spellcasting;
            if (sc != null && sc.SpellSlots != null)
                foreach (SpellSlot slot in sc.SpellSlots)
                    if (slot != null)
                        slot.PreparedSpell = null;
            Prepare(c, level, spellId);
        }

        /// <summary>Gives <paramref name="c"/> the effect of <paramref name="spellId"/> as if cast on it (5 rounds).</summary>
        private static void GiveSpellEffect(CharacterController c, string spellId)
        {
            StatusEffectManager sem = c.StatusEffectManager;
            if (sem == null)
            {
                sem = c.gameObject.AddComponent<StatusEffectManager>();
                sem.Init(c.Stats);
            }
            sem.AddEffect(SpellDatabase.GetSpell(spellId).Clone(), "Scenario", 5);
        }

        /// <summary>Every combat log text of the run, joined by new lines.</summary>
        private static string AllLog(TraceView v) => string.Join("\n", v.Of("log").Select(e => e.Str("text") ?? string.Empty));

        /// <summary>
        /// The spell's touch attack in the log: "Roll: d20 = <paramref name="die"/>", the modifier line naming
        /// <paramref name="note"/>, and the total (the die plus the noted fact <paramref name="modFact"/>).
        /// </summary>
        private static Func<TraceView, ExpectResult> SpellTouchLogShows(string header, int die, string modFact, string note)
            => v =>
            {
                int mod = FactInt(v, modFact);
                if (mod == int.MinValue)
                    return ExpectResult.Inconclusive("no fact " + modFact);
                string log = AllLog(v);
                string total = "= " + (die + mod) + " vs Touch AC";
                bool ok = log.Contains(header) && log.Contains("Roll: d20 = " + die) && log.Contains(note) && log.Contains(total);
                return ok ? ExpectResult.Pass(header + ": '" + note + "', " + total)
                    : ExpectResult.Fail("expected '" + header + "', 'Roll: d20 = " + die + "', '" + note + "' and '" + total + "' in the log");
            };

        // -- rules/cb-ray-while-shaken, -ui (CMB-235) --

        /// <summary>
        /// A shaken wizard 5 (Scripted: the NPC turn path; Ui: the PC callbacks) at (5,10) casts Ray of Enfeeblement at a
        /// sturdy target dummy at (8,10); the touch d20 is forced to 10. Before the cast the step notes the ray's modifier
        /// from the shared rule and the calm one (BAB + Dex + size); the shaken one is 2 lower (DMG p.301), and the log's
        /// ranged touch attack shows "conditions -2" and the total 10 + that modifier (PHB p.151).
        /// </summary>
        private static ScenarioDef RayWhileShaken(bool ui)
        {
            string id = ui ? "rules/cb-ray-while-shaken-ui" : "rules/cb-ray-while-shaken";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A shaken Ui wizard's" : "A shaken Scripted wizard's") + " Ray of Enfeeblement rolls at -2 (DMG p.301, PHB p.151; CMB-235)")
                .Tags("rules", "touch", "cast-pipeline", "combat-basics")
                .Covers("CMB-235", "combat basics step 7", "DMG p.301", "PHB p.151", "PHB p.269", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("wizard", ActorSource.Stats(() => Wizard("Shaken Wizard", 5)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("dummy", "target_dummy", 8, 10, Control.Idle)
                .Tweak("wizard", c => { Sturdy(c); Prepare(c, 1, SpellNames.RAY_OF_ENFEEBLEMENT); })
                .Tweak("dummy", Sturdy)
                .StartCondition("wizard", CombatConditionType.Shaken, -1)
                .Force(20, 10, SpellCaster.TouchAttackContext, 1)
                .Initiative("wizard", "dummy")
                .Turn("wizard", 1,
                    Step.Assert("the shaken ray's modifier is the calm one less 2", ctx =>
                    {
                        CharacterController w = ctx.Get("wizard"), d = ctx.Get("dummy");
                        SpellData ray = SpellDatabase.GetSpell(SpellNames.RAY_OF_ENFEEBLEMENT);
                        int shaken = SpellCaster.SpellTouchAttack(ray, w, w.Stats, d, d.Stats, true, false).Total;
                        int calm = w.Stats.BaseAttackBonus + w.Stats.DEXMod + w.Stats.SizeModifier;
                        Fact(ctx, "shakenMod", shaken);
                        Fact(ctx, "gap", calm - shaken);
                        return calm - shaken == 2;
                    }),
                    Step.Cast(SpellNames.RAY_OF_ENFEEBLEMENT, "dummy"));
            if (ui)
                b = b.Expect("The wizard's turn is a Ui turn", Expect.Controller("wizard", "ui"));
            return b
                .Expect("The shaken wizard casts the ray once", Expect.Count("cast", e => e.Str("by") == "wizard" && e.Str("spell") == SpellNames.RAY_OF_ENFEEBLEMENT, 1, 1))
                .Expect("The ray's modifier is 2 below the calm one (DMG p.301; CMB-235)", FactIs("gap", 2))
                .Expect("The ranged touch attack rolls with the -2 and names it (PHB p.151)",
                    SpellTouchLogShows("Ranged Touch Attack", 10, "shakenMod", "conditions -2"))
                .Build();
        }

        // -- rules/cb-trip-touch-with-bless, -ui (CMB-172) --

        /// <summary>
        /// A fighter 6 (Scripted or Ui) at (10,10) trips a sturdy orc berserker at (11,10), which acts first and passes so
        /// it can make its attack of opportunity (the Ui hero answers Proceed). At the start of the fighter's turn the step
        /// notes its trip touch modifier against the orc, gives it Bless (+1 morale on attack rolls, PHB p.205) and notes
        /// it again: 1 higher. The forced touch d20 of 10 is logged with the blessed modifier (PHB p.158: the trip's touch
        /// attack is an attack roll).
        /// </summary>
        private static ScenarioDef TripTouchWithBless(bool ui)
        {
            string id = ui ? "rules/cb-trip-touch-with-bless-ui" : "rules/cb-trip-touch-with-bless";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A blessed Ui fighter's" : "A blessed Scripted fighter's") + " trip touch attack gets bless's +1 (PHB p.205, p.158; CMB-172)")
                .Tags("rules", "touch", "maneuver", "combat-basics")
                .Covers("CMB-172", "combat basics step 7", "PHB p.158", "PHB p.205", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => RulesScenarios.Fighter("Bless Fighter", 6)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                .Tweak("fighter", Ready)
                .Tweak("orc", Sturdy)
                .Initiative("orc", "fighter") // the orc acts first, so it is not flat-footed and can make its AoO (PHB p.137)
                .Force(20, 10, "Trip touch attack")
                .Force(20, 18, "Trip Strength check")
                .Force(20, 2, "Trip defense check")
                .Turn("orc", 1, Step.Pass());
            Step bless = Step.Assert("bless raises the trip touch modifier by 1", ctx =>
            {
                CharacterController f = ctx.Get("fighter"), o = ctx.Get("orc");
                int calm = f.GetManeuverTouchAttackModifierAgainst(o);
                GiveSpellEffect(f, SpellNames.BLESS);
                int blessed = f.GetManeuverTouchAttackModifierAgainst(o);
                Fact(ctx, "blessedMod", blessed);
                Fact(ctx, "gain", blessed - calm);
                return blessed - calm == 1;
            });
            b = ui
                ? b.Turn("fighter", 1, bless, Step.Maneuver(SpecialAttackType.Trip, "orc"), Step.AnswerAoO(AoOAnswer.Proceed))
                    .Expect("The fighter's turn is a Ui turn", Expect.Controller("fighter", "ui"))
                : b.Turn("fighter", 1, bless, Step.Maneuver(SpecialAttackType.Trip, "orc"));
            return b
                .Expect("Bless adds 1 to the trip touch modifier (PHB p.205; CMB-172)", FactIs("gain", 1))
                .Expect("The trip's touch attack rolls d20 10 with the blessed modifier", v =>
                {
                    int mod = FactInt(v, "blessedMod");
                    if (mod == int.MinValue) return ExpectResult.Inconclusive("no fact blessedMod");
                    string want = "Touch attack: d20 10 " + CharacterStats.FormatMod(mod) + " = " + (10 + mod) + " vs touch AC";
                    return AllLog(v).Contains(want) ? ExpectResult.Pass(want) : ExpectResult.Fail("no '" + want + "' in the log");
                })
                .Expect("The trip lands and the orc is prone", v =>
                {
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.Trip).FirstOrDefault();
                    if (m == null) return ExpectResult.Fail("no trip");
                    return m.Bool("success") ? ExpectResult.Pass("trip succeeded", m.Seq) : ExpectResult.Fail("trip failed", m.Seq);
                })
                .Build();
        }

        // -- rules/cb-touch-spell-flanking, -ui (CMB-081) --

        /// <summary>
        /// A wizard 5 (Scripted or Ui) at (10,10) holding only a light crossbow (a ranged weapon threatens nothing, PHB
        /// p.137, so it neither threatens nor flanks by the weapon test; its kit's quarterstaff and dagger are taken away)
        /// casts Shocking Grasp at a sturdy target dummy at (11,10); an idle fighter ally at (12,10) threatens the dummy from
        /// across it. The touch d20 is forced to 10. Before the cast the step notes that the wizard does not threaten and
        /// does not flank by the weapon test, but flanks with its touch (PHB p.153; armed by the touch spell, PHB p.141: the
        /// delegated RAW reading of 2026-12-19), and that the melee touch modifier is BAB + Str + size + 2; the log's melee
        /// touch attack names "flanking with Flank Ally +2" and totals 10 + that modifier.
        /// </summary>
        private static ScenarioDef TouchSpellFlanking(bool ui)
        {
            string id = ui ? "rules/cb-touch-spell-flanking-ui" : "rules/cb-touch-spell-flanking";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui wizard's" : "A Scripted wizard's") + " Shocking Grasp flanks with an ally across the target, +2 (PHB p.153, p.141; CMB-081)")
                .Tags("rules", "touch", "flanking", "cast-pipeline", "combat-basics")
                .Covers("CMB-081", "combat basics step 7", "PHB p.141", "PHB p.153", "PHB p.279", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("wizard", ActorSource.Stats(() => Wizard("Flank Wizard", 5)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Flank Ally", 2)), 12, 10, Control.Idle)
                .Npc("dummy", "target_dummy", 11, 10, Control.Idle)
                .Tweak("wizard", c => { Sturdy(c); Wield(c, ItemID.WeaponCrossbowLight, ItemID.AmmoBolt, 10); Prepare(c, 1, SpellNames.SHOCKING_GRASP); })
                .Tweak("ally", Ready)
                .Tweak("dummy", Sturdy)
                .Force(20, 10, SpellCaster.TouchAttackContext, 1)
                .Initiative("wizard", "ally", "dummy")
                .Turn("wizard", 1,
                    Step.Assert("the wizard flanks the dummy with its touch, +2", ctx =>
                    {
                        CharacterController w = ctx.Get("wizard"), d = ctx.Get("dummy");
                        SpellData grasp = SpellDatabase.GetSpell(SpellNames.SHOCKING_GRASP);
                        List<CharacterController> all = GameManager.Instance.GetCombatantsForRules();
                        // The weapon test alone would give no flank: the crossbow threatens nothing (PHB p.137).
                        bool weaponThreatens = ThreatSystem.CanThreatenAnything(w);
                        bool weaponFlanks = CombatUtils.IsAttackerFlanking(w, d, all, out _);
                        bool flanks = CombatUtils.IsTouchAttackerFlanking(w, d, all, out CharacterController partner);
                        int mod = SpellCaster.SpellTouchAttack(grasp, w, w.Stats, d, d.Stats, false, false).Total;
                        int plain = w.Stats.BaseAttackBonus + w.Stats.STRMod + w.Stats.SizeModifier;
                        Fact(ctx, "weaponTestFails", !weaponThreatens && !weaponFlanks);
                        Fact(ctx, "flanks", flanks && partner == ctx.Get("ally"));
                        Fact(ctx, "touchMod", mod);
                        Fact(ctx, "gain", mod - plain);
                        return !weaponThreatens && !weaponFlanks && flanks && mod - plain == 2;
                    }),
                    Step.Cast(SpellNames.SHOCKING_GRASP, "dummy"));
            if (ui)
                b = b.Expect("The wizard's turn is a Ui turn", Expect.Controller("wizard", "ui"));
            return b
                .Expect("The wizard casts Shocking Grasp once", Expect.Count("cast", e => e.Str("by") == "wizard" && e.Str("spell") == SpellNames.SHOCKING_GRASP, 1, 1))
                .Expect("The crossbow wizard neither threatens nor flanks by the weapon test (PHB p.137)", FactIs("weaponTestFails", true))
                .Expect("The wizard flanks the dummy with the ally across it by its touch (PHB p.153, p.141; CMB-081)", FactIs("flanks", true))
                .Expect("The melee touch modifier is 2 higher for the flank", FactIs("gain", 2))
                .Expect("The melee touch attack rolls with the +2 and names the flank",
                    SpellTouchLogShows("Melee Touch Attack", 10, "touchMod", "flanking with Flank Ally +2"))
                .Build();
        }

        // -- rules/cb-invisible-touch-spell, -ui (CMB-235; the cast core's unseen capture) --

        /// <summary>
        /// An invisible wizard 5 (Scripted or Ui) at (10,10) casts Shocking Grasp at a sturdy goblin at (11,10) (Dex 13, +1 to
        /// AC), which acts first and passes, so it is not flat-footed (PHB p.137); the goblin holds only a shortbow, so it
        /// threatens nothing and the wizard need not cast defensively. The touch d20 is forced to 10. Before the cast the step notes the touch modifier (2 above BAB + Str +
        /// size: the unseen attacker, PHB p.151 Table 8-5) and the touch AC's lost Dexterity bonus (-1, Table 8-5 note 2).
        /// The cast ends the invisibility (PHB p.245) at the cast core's InvisibilityBreak stage, which first keeps the state
        /// on CastContext.UnseenAttackerAtBreak, so the log's melee touch attack still names "unseen attacker +2" and
        /// "DEX denied -1" and totals 10 + the noted modifier; after the cast the wizard is visible.
        /// </summary>
        private static ScenarioDef InvisibleTouchSpell(bool ui)
        {
            string id = ui ? "rules/cb-invisible-touch-spell-ui" : "rules/cb-invisible-touch-spell";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "An invisible Ui wizard's" : "An invisible Scripted wizard's") + " Shocking Grasp keeps the unseen +2 and the target's lost Dexterity bonus (PHB p.151, p.245; CMB-235)")
                .Tags("rules", "touch", "invisibility", "cast-pipeline", "combat-basics")
                .Covers("CMB-235", "combat basics step 7", "PHB p.151", "PHB p.245", "PHB p.279", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("wizard", ActorSource.Stats(() => Wizard("Unseen Wizard", 5)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("goblin", "goblin", 11, 10, Control.Scripted)
                .Tweak("wizard", c => { Sturdy(c); Prepare(c, 1, SpellNames.SHOCKING_GRASP); c.ApplyInvisibilityEffect(10, c); })
                .Tweak("goblin", c => { Sturdy(c); Wield(c, ItemID.WeaponShortbow, ItemID.AmmoArrow, 10); })
                .Force(20, 10, SpellCaster.TouchAttackContext, 1)
                .Initiative("goblin", "wizard") // the goblin acts first, so it is not flat-footed and has a Dexterity bonus to lose
                .Turn("goblin", 1, Step.Pass())
                .Turn("wizard", 1,
                    Step.Assert("the invisible wizard's touch has +2 and the goblin loses its Dexterity bonus", ctx =>
                    {
                        CharacterController w = ctx.Get("wizard"), g = ctx.Get("goblin");
                        SpellData grasp = SpellDatabase.GetSpell(SpellNames.SHOCKING_GRASP);
                        int mod = SpellCaster.SpellTouchAttack(grasp, w, w.Stats, g, g.Stats, false, false).Total;
                        int plain = w.Stats.BaseAttackBonus + w.Stats.STRMod + w.Stats.SizeModifier;
                        SpellCaster.TouchAttackAC(g, g.Stats, w, w.Stats, false, default, out _, out TouchArmorClassTerms ac);
                        Fact(ctx, "invisible", w.HasActiveInvisibilityEffect);
                        Fact(ctx, "touchMod", mod);
                        Fact(ctx, "gain", mod - plain);
                        Fact(ctx, "dexDenied", ac.DexDenied);
                        return w.HasActiveInvisibilityEffect && mod - plain == 2 && ac.DexDenied == -1;
                    }),
                    Step.Cast(SpellNames.SHOCKING_GRASP, "goblin"),
                    Step.Assert("the cast ended the invisibility", ctx =>
                    {
                        bool visible = !ctx.Get("wizard").HasActiveInvisibilityEffect;
                        Fact(ctx, "visibleAfter", visible);
                        return visible;
                    }));
            if (ui)
                b = b.Expect("The wizard's turn is a Ui turn", Expect.Controller("wizard", "ui"));
            return b
                .Expect("The wizard casts Shocking Grasp once", Expect.Count("cast", e => e.Str("by") == "wizard" && e.Str("spell") == SpellNames.SHOCKING_GRASP, 1, 1))
                .Expect("The wizard is invisible before the cast", FactIs("invisible", true))
                .Expect("The unseen touch is 2 higher (PHB p.151 Table 8-5)", FactIs("gain", 2))
                .Expect("The goblin loses its +1 Dexterity bonus to the touch (Table 8-5 note 2)", FactIs("dexDenied", -1))
                .Expect("The melee touch attack keeps the +2 captured before the break and names it",
                    SpellTouchLogShows("Melee Touch Attack", 10, "touchMod", "unseen attacker +2"))
                .Expect("The touch AC line names the lost Dexterity bonus", v =>
                    AllLog(v).Contains("Touch AC incl. DEX denied -1") ? ExpectResult.Pass("'Touch AC incl. DEX denied -1' in the log")
                        : ExpectResult.Fail("no 'Touch AC incl. DEX denied -1' in the log"))
                .Expect("The cast ends the wizard's invisibility (PHB p.245)", FactIs("visibleAfter", true))
                .Build();
        }

        // -- Step 8: the one armed test (PHB p.139; CMB-135, CMB-268, CMB-279, CMB-194) --

        /// <summary>Takes every weapon out of <paramref name="c"/>'s hands, Hands slot and pack: an empty-handed creature.</summary>
        private static void EmptyHands(CharacterController c)
        {
            global::Inventory inv = Inv(c);
            if (inv == null)
                return;
            if (inv.GeneralSlots != null)
                for (int i = 0; i < inv.GeneralSlots.Length; i++)
                    if (inv.GeneralSlots[i] != null && (inv.GeneralSlots[i].IsWeapon || inv.GeneralSlots[i].IsAmmunition))
                        inv.GeneralSlots[i] = null;
            inv.RightHandSlot = null;
            inv.LeftHandSlot = null;
            inv.HandsSlot = null;
            inv.RecalculateStats();
        }

        /// <summary>A Human monk 3 (STR 16, DEX 14, WIS 14): Improved Unarmed Strike from the class (PHB p.41).</summary>
        private static CharacterStats Monk(string name, int level)
        {
            var s = new CharacterStats(
                name: name, level: level, characterClass: "Monk",
                str: 16, dex: 14, con: 12, wis: 14, intelligence: 10, cha: 8,
                bab: 0, armorBonus: 0, shieldBonus: 0,
                damageDice: 6, damageCount: 1, bonusDamage: 0,
                baseSpeed: 6, atkRange: 1, baseHitDieHP: 8 * level, raceName: "Human");
            s.EnsureMulticlassDataInitialized();
            return s;
        }

        /// <summary>
        /// PHB p.139 (CMB-135): an empty-handed fighter 2 (Scripted or Ui; no Improved Unarmed Strike, every weapon taken
        /// away) at (10,10) attacks a sturdy orc warrior at (11,10), which holds its falchion and acts first (a Pass, so it is
        /// not flat-footed, PHB p.137). The unarmed attack provokes the orc's attack of opportunity (trigger "unarmed"), which
        /// comes before the fighter's attack; the fighter, sturdy, then makes its attack.
        /// </summary>
        private static ScenarioDef UnarmedProvokes(bool ui)
        {
            string id = ui ? "rules/cb-unarmed-provokes-ui" : "rules/cb-unarmed-provokes";
            string brawler = ui ? "hero" : "brawler";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter's" : "A Scripted fighter's") + " unarmed attack on an armed orc provokes its attack of opportunity first (PHB p.139; CMB-135)")
                .Tags("rules", "unarmed", "aoo", "combat-basics")
                .Covers("CMB-135", "combat basics step 8", "PHB p.139", "PHB p.137", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc(brawler, ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "Brawler", 2)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 11, 10, Control.Scripted)
                .Tweak(brawler, c => { Sturdy(c); EmptyHands(c); })
                .Tweak("orc", Sturdy)
                .Initiative("orc", brawler)
                .Turn("orc", 1, Step.Pass())
                .Turn(brawler, 1,
                    Step.Assert("the empty-handed fighter's attack on the armed orc would provoke", ctx =>
                    {
                        CharacterController f = ctx.Get(brawler), o = ctx.Get("orc");
                        bool provokes = ThreatSystem.GetUnarmedAttackAoOProvoker(f, o) == o;
                        Fact(ctx, "emptyHanded", f.GetEquippedMainWeapon() == null && !f.IsArmedAgainstUnarmedAttacks());
                        Fact(ctx, "provokes", provokes);
                        return provokes;
                    }),
                    Step.Attack("orc"));
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller(brawler, "ui"));
            return b
                .Expect("The fighter is empty-handed and not armed (PHB p.139)", FactIs("emptyHanded", true))
                .Expect("The unarmed attack provokes from the armed orc (PHB p.139; CMB-135)", FactIs("provokes", true))
                .Expect("The orc makes one attack of opportunity for the unarmed attack", v =>
                    v.AoOs("orc", brawler, "unarmed").Count == 1 ? ExpectResult.Pass("one unarmed-attack AoO")
                        : ExpectResult.Fail(v.AoOs("orc", brawler, "unarmed").Count + " unarmed-attack AoOs"))
                .Expect("The attack of opportunity comes before the unarmed attack, which is still made", v =>
                {
                    TraceEvent aoo = v.AoOs("orc", brawler, "unarmed").FirstOrDefault();
                    TraceEvent atk = FirstAttack(v, brawler, "orc", 1);
                    if (aoo == null) return ExpectResult.Fail("no AoO");
                    if (atk == null) return ExpectResult.Fail("the fighter made no attack", aoo.Seq);
                    return aoo.Seq < atk.Seq ? ExpectResult.Pass("AoO, then the attack", aoo.Seq, atk.Seq) : ExpectResult.Fail("the AoO came after the attack", aoo.Seq, atk.Seq);
                })
                .Build();
        }

        /// <summary>
        /// PHB p.137, p.139 (CMB-268): a fighter 2 (Scripted or Ui) with a longsword at (10,10) stands beside two sturdy orc
        /// warriors, one at (11,10) with empty hands (no Improved Unarmed Strike, no natural weapon) and one at (11,11) with
        /// its falchion; both act first (Passes, so neither is flat-footed). The empty-handed orc threatens no square. The
        /// fighter moves to (6,10), leaving the squares both orcs would threaten: only the armed orc makes an attack of
        /// opportunity.
        /// </summary>
        private static ScenarioDef EmptyHandsNoThreat(bool ui)
        {
            string id = ui ? "rules/cb-empty-hands-no-threat-ui" : "rules/cb-empty-hands-no-threat";
            string mover = ui ? "hero" : "fighter";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter" : "A Scripted fighter") + " leaving an empty-handed orc provokes nothing from it, only from the armed orc (PHB p.137, p.139; CMB-268)")
                .Tags("rules", "unarmed", "aoo", "threat", "combat-basics")
                .Covers("CMB-268", "combat basics step 8", "PHB p.137", "PHB p.139", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc(mover, ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "Mover", 2)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("unarmed", "orc_warrior", 11, 10, Control.Scripted)
                .Npc("armed", "orc_warrior", 11, 11, Control.Scripted)
                .Tweak(mover, c => { Ready(c); WieldMelee(c, ItemID.WeaponLongsword); })
                .Tweak("unarmed", c => { Sturdy(c); EmptyHands(c); })
                .Tweak("armed", Sturdy)
                .Initiative("unarmed", "armed", mover)
                .Turn("unarmed", 1, Step.Pass())
                .Turn("armed", 1, Step.Pass())
                .Turn(mover, 1,
                    Step.Assert("the empty-handed orc threatens nothing, the armed one threatens the fighter", ctx =>
                    {
                        CharacterController u = ctx.Get("unarmed"), a = ctx.Get("armed"), m = ctx.Get(mover);
                        bool unarmedThreatens = ThreatSystem.CanThreatenAnything(u) || ThreatSystem.GetThreatenedSquares(u, log: false).Count > 0;
                        bool armedThreatens = ThreatSystem.GetThreatenedSquares(a, log: false).Contains(m.GridPosition);
                        Fact(ctx, "unarmedThreatens", unarmedThreatens);
                        Fact(ctx, "armedThreatens", armedThreatens);
                        return !unarmedThreatens && armedThreatens;
                    }),
                    Step.Move(6, 10),
                    Step.Assert("the fighter reached (6,10)", ctx =>
                    {
                        bool there = ctx.Get(mover).GridPosition == new Vector2Int(6, 10);
                        Fact(ctx, "moved", there);
                        return there;
                    }));
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller(mover, "ui"));
            return b
                .Expect("The empty-handed orc threatens no square (PHB p.137, p.139; CMB-268)", FactIs("unarmedThreatens", false))
                .Expect("The armed orc threatens the fighter", FactIs("armedThreatens", true))
                .Expect("The fighter moves away", FactIs("moved", true))
                .Expect("No attack of opportunity from the empty-handed orc", v =>
                    v.AoOs("unarmed", mover).Count == 0 ? ExpectResult.Pass("none") : ExpectResult.Fail(v.AoOs("unarmed", mover).Count + " AoOs"))
                .Expect("One attack of opportunity from the armed orc (PHB p.137)", v =>
                    v.AoOs("armed", mover).Count == 1 ? ExpectResult.Pass("one") : ExpectResult.Fail(v.AoOs("armed", mover).Count + " AoOs"))
                .Build();
        }

        /// <summary>
        /// PHB p.139, p.41: a monk 3 (Scripted or Ui; Improved Unarmed Strike from the class, its kit's weapons taken away)
        /// at (10,10) attacks a sturdy orc warrior with its falchion at (11,10), which acts first (a Pass, so it is not
        /// flat-footed). The monk's unarmed attack is armed: the orc makes no attack of opportunity, and the monk's attack is
        /// made.
        /// </summary>
        private static ScenarioDef MonkUnarmedNoAoO(bool ui)
        {
            string id = ui ? "rules/cb-monk-unarmed-no-aoo-ui" : "rules/cb-monk-unarmed-no-aoo";
            string monk = ui ? "hero" : "monk";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui monk's" : "A Scripted monk's") + " unarmed attack on an armed orc provokes nothing (PHB p.139, p.41; CMB-135)")
                .Tags("rules", "unarmed", "aoo", "monk", "combat-basics")
                .Covers("CMB-135", "combat basics step 8", "PHB p.139", "PHB p.41", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc(monk, ActorSource.Stats(() => Monk(ui ? "Hero" : "Monk", 3)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 11, 10, Control.Scripted)
                .Tweak(monk, c => { Sturdy(c); EmptyHands(c); })
                .Tweak("orc", Sturdy)
                .Initiative("orc", monk)
                .Turn("orc", 1, Step.Pass())
                .Turn(monk, 1,
                    Step.Assert("the monk's unarmed attack is armed", ctx =>
                    {
                        CharacterController m = ctx.Get(monk), o = ctx.Get("orc");
                        bool ius = FeatManager.HasImprovedUnarmedStrike(m.Stats);
                        bool provokes = ThreatSystem.GetUnarmedAttackAoOProvoker(m, o) != null;
                        Fact(ctx, "ius", ius);
                        Fact(ctx, "provokes", provokes);
                        return ius && !provokes;
                    }),
                    Step.Attack("orc"));
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller(monk, "ui"));
            return b
                .Expect("The monk has Improved Unarmed Strike (PHB p.41)", FactIs("ius", true))
                .Expect("Its unarmed attack provokes nothing (PHB p.139)", FactIs("provokes", false))
                .Expect("No attack of opportunity from the orc", v =>
                    v.AoOs("orc", monk).Count == 0 ? ExpectResult.Pass("none") : ExpectResult.Fail(v.AoOs("orc", monk).Count + " AoOs"))
                .Expect("The monk's unarmed attack is made", v =>
                    FirstAttack(v, monk, "orc", 1) != null ? ExpectResult.Pass("attack made", FirstAttack(v, monk, "orc", 1).Seq) : ExpectResult.Fail("no attack"))
                .Build();
        }

        /// <summary>
        /// PHB p.137, p.139 (CMB-194, CMB-268): a sturdy lizardfolk at (11,10) holding a longbow (its club, shield and
        /// javelins taken away; 20 arrows in the pack) still threatens with its claws and bite, as its natural reach. It acts
        /// first (a Pass, so it is not flat-footed). A fighter 2 (Scripted or Ui) with a longsword at (10,10) moves to (6,10)
        /// and provokes: the lizardfolk's attack of opportunity is a melee claw (ThreatSystem.ResolveAoOAttack: Natural),
        /// never the bow.
        /// </summary>
        private static ScenarioDef NaturalWeaponAoONotBow(bool ui)
        {
            string id = ui ? "rules/cb-natural-weapon-aoo-not-bow-ui" : "rules/cb-natural-weapon-aoo-not-bow";
            string mover = ui ? "hero" : "fighter";
            ScenarioBuilder b = Scenario.Define(id, "A lizardfolk holding a longbow makes its attack of opportunity on " + (ui ? "a Ui fighter" : "a Scripted fighter") + " with a claw, never the bow (PHB p.137, p.139; CMB-194)")
                .Tags("rules", "natural", "aoo", "threat", "combat-basics")
                .Covers("CMB-194", "CMB-268", "combat basics step 8", "PHB p.137", "PHB p.139", "MM p.169", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc(mover, ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "Mover", 2)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("lizard", "lizardfolk", 11, 10, Control.Scripted)
                .Tweak(mover, c => { Ready(c); WieldMelee(c, ItemID.WeaponLongsword); })
                .Tweak("lizard", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                .Initiative("lizard", mover)
                .Turn("lizard", 1, Step.Pass())
                .Turn(mover, 1,
                    Step.Assert("the bow-holding lizardfolk threatens the fighter and would strike with a claw", ctx =>
                    {
                        CharacterController l = ctx.Get("lizard"), m = ctx.Get(mover);
                        ItemData main = l.GetEquippedMainWeapon();
                        bool holdsBow = main != null && main.WeaponCat == WeaponCategory.Ranged;
                        bool threatens = ThreatSystem.GetThreatenedSquares(l, log: false).Contains(m.GridPosition);
                        AoOAttackKind kind = ThreatSystem.ResolveAoOAttack(l, out _);
                        Fact(ctx, "holdsBow", holdsBow);
                        Fact(ctx, "threatens", threatens);
                        Fact(ctx, "aooKind", kind);
                        return holdsBow && threatens && kind == AoOAttackKind.Natural;
                    }),
                    Step.Move(6, 10));
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller(mover, "ui"));
            return b
                .Expect("The lizardfolk holds a longbow", FactIs("holdsBow", true))
                .Expect("It still threatens the fighter with its natural weapons (PHB p.139; CMB-268)", FactIs("threatens", true))
                .Expect("Its attack of opportunity would be a natural attack (CMB-194)", FactIs("aooKind", AoOAttackKind.Natural))
                .Expect("The move provokes one attack of opportunity, a melee claw, not the bow", v =>
                {
                    List<TraceEvent> aoos = v.AoOs("lizard", mover);
                    if (aoos.Count != 1) return ExpectResult.Fail(aoos.Count + " AoOs");
                    TraceEvent atk = v.Attacks("lizard", mover, aoo: true).FirstOrDefault();
                    if (atk == null) return ExpectResult.Fail("no AoO attack", aoos[0].Seq);
                    // The trace names every natural attack "Unarmed strike" (TST-053), so the claw is told by its dice
                    // (the lizardfolk's claw 1d4, MM p.169; its unarmed strike 1d3, the longbow 1d8) and the AoO log line.
                    string weapon = atk.Str("weapon") ?? string.Empty;
                    string dice = atk.Str("dice") ?? string.Empty;
                    bool clawLogged = v.Log("Lizardfolk attacks \\S+ with Claw").Count > 0;
                    return !atk.Bool("ranged") && dice == "1d4" && clawLogged && weapon.IndexOf("bow", StringComparison.OrdinalIgnoreCase) < 0
                        ? ExpectResult.Pass("melee claw, dice " + dice, atk.Seq)
                        : ExpectResult.Fail("weapon '" + weapon + "', dice " + dice + ", claw logged " + clawLogged + ", ranged " + atk.Bool("ranged"), atk.Seq);
                })
                .Build();
        }

        // -- Step 8 review: the attacker's flank, the held-charge attack of opportunity, the unarmed sunder --

        /// <summary>A Human rogue (STR 12, DEX 16, CHA 14) with BAB +3 and the given level; no Improved Unarmed Strike.</summary>
        internal static CharacterStats Rogue(string name, int level)
        {
            var s = new CharacterStats(
                name: name, level: level, characterClass: "Rogue",
                str: 12, dex: 16, con: 12, wis: 10, intelligence: 12, cha: 14,
                bab: 3, armorBonus: 0, shieldBonus: 0,
                damageDice: 6, damageCount: 1, bonusDamage: 0,
                baseSpeed: 6, atkRange: 1, baseHitDieHP: 6 * level, raceName: "Human");
            s.BaseAttackBonusOverride = 3;
            return s;
        }

        /// <summary>Gives <paramref name="c"/> a held Shocking Grasp charge (a clone, never the template), as a hold leaves it.</summary>
        private static void GiveHeldShockingGrasp(CharacterController c)
        {
            if (c.Spellcasting == null)
            {
                SpellcastingComponent sc = c.gameObject.AddComponent<SpellcastingComponent>();
                sc.Init(c.Stats);
            }
            c.Spellcasting.SetHeldTouchCharge(SpellDatabase.GetSpell(SpellNames.SHOCKING_GRASP).Clone(), null);
        }

        private static Action<CharacterController, SpellData, string, string> _heldAoOPreviousHook;
        private static readonly List<string> _heldAoOCosts = new List<string>();
        private static int _heldAoOOrcHpBefore;

        /// <summary>Records every cast-core Cost stage detail of <paramref name="caster"/> (chained after the trace's own hook) until <see cref="StopRecordingCosts"/>.</summary>
        private static void RecordCostsOf(CharacterController caster)
        {
            _heldAoOCosts.Clear();
            Action<CharacterController, SpellData, string, string> previous = ScenarioHooks.CastStage;
            _heldAoOPreviousHook = previous;
            ScenarioHooks.CastStage = ScenarioHooks.Safe<CharacterController, SpellData, string, string>("cb-held-charge-aoo", (c, s, stage, detail) =>
            {
                previous?.Invoke(c, s, stage, detail);
                if (c == caster && stage == CastStageTrace.Cost)
                    _heldAoOCosts.Add(detail ?? string.Empty);
            });
        }

        /// <summary>Puts back the cast-stage hook <see cref="RecordCostsOf"/> replaced and returns the "|"-joined costs recorded.</summary>
        private static string StopRecordingCosts()
        {
            ScenarioHooks.CastStage = _heldAoOPreviousHook;
            _heldAoOPreviousHook = null;
            return string.Join("|", _heldAoOCosts);
        }

        /// <summary>
        /// PHB p.153 (the step's review): an empty-handed rogue 3 (Scripted or Ui; no Improved Unarmed Strike, every weapon
        /// taken away) at (10,10) punches a sturdy orc warrior at (11,10), which holds its falchion and acts first (a Pass);
        /// a fighter 2 ally with its longsword stands idle at (12,10) across the orc. The rogue threatens nothing in general,
        /// but its punch arms it for its own attack, and only the partner must threaten the defender, so the punch flanks
        /// (+2) and a hit adds sneak attack. The orc's attack of opportunity for the unarmed attack comes first (PHB p.139).
        /// </summary>
        private static ScenarioDef UnarmedRogueFlanks(bool ui)
        {
            string id = ui ? "rules/cb-unarmed-rogue-flanks-ui" : "rules/cb-unarmed-rogue-flanks";
            string rogue = ui ? "hero" : "rogue";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui rogue's" : "A Scripted rogue's") + " punch flanks an orc with an armed ally across it: +2 and sneak attack (PHB p.153; combat basics step 8)")
                .Tags("rules", "unarmed", "flanking", "combat-basics")
                .Covers("CMB-135", "combat basics step 8", "PHB p.153", "PHB p.139", "PHB p.50", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc(rogue, ActorSource.Stats(() => Rogue(ui ? "Hero" : "Rogue", 3)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Flank Ally", 2)), 12, 10, Control.Idle)
                .Npc("orc", "orc_warrior", 11, 10, Control.Scripted)
                .Tweak(rogue, c => { Sturdy(c); EmptyHands(c); })
                .Tweak("ally", c => { Ready(c); WieldMelee(c, ItemID.WeaponLongsword); })
                .Tweak("orc", Sturdy)
                .Initiative("orc", rogue, "ally")
                .Turn("orc", 1, Step.Pass())
                .Turn(rogue, 1,
                    Step.Assert("the empty-handed rogue threatens nothing but flanks the orc with its punch", ctx =>
                    {
                        CharacterController r = ctx.Get(rogue), o = ctx.Get("orc");
                        bool flanks = CombatUtils.IsAttackerFlanking(r, o, GameManager.Instance.GetCombatantsForRules(), out CharacterController partner);
                        Fact(ctx, "notArmed", r.GetEquippedMainWeapon() == null && !r.IsArmedAgainstUnarmedAttacks() && !ThreatSystem.CanThreatenAnything(r));
                        Fact(ctx, "flanks", flanks && partner == ctx.Get("ally"));
                        return flanks;
                    }),
                    Step.Attack("orc"));
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller(rogue, "ui"));
            return b
                .Expect("The rogue is empty-handed and threatens nothing (PHB p.137, p.139)", FactIs("notArmed", true))
                .Expect("It flanks the orc with the armed ally across it (PHB p.153)", FactIs("flanks", true))
                .Expect("The orc makes its attack of opportunity for the unarmed attack (PHB p.139)", v =>
                    v.AoOs("orc", rogue, "unarmed").Count == 1 ? ExpectResult.Pass("one unarmed-attack AoO")
                        : ExpectResult.Fail(v.AoOs("orc", rogue, "unarmed").Count + " unarmed-attack AoOs"))
                .Expect("The punch is a flanking attack, +2, with sneak attack when it hits", v =>
                {
                    TraceEvent atk = FirstAttack(v, rogue, "orc", 1);
                    if (atk == null) return ExpectResult.Fail("the rogue made no attack");
                    bool flank = atk.Bool("flank") && atk.Int("flankBonus") == 2;
                    bool sneakOk = !atk.Bool("hit") || atk.Bool("sneak");
                    return flank && sneakOk
                        ? ExpectResult.Pass("flank +2" + (atk.Bool("hit") ? ", sneak " + atk.Int("sneakDmg") : ", missed"), atk.Seq)
                        : ExpectResult.Fail("flank " + atk.Bool("flank") + " bonus " + atk.Int("flankBonus") + ", hit " + atk.Bool("hit") + ", sneak " + atk.Bool("sneak"), atk.Seq);
                })
                .Build();
        }

        /// <summary>
        /// PHB p.139, p.141 (the step's review): an empty-handed wizard 5 (Scripted or Ui; its quarterstaff and dagger taken
        /// away) at (10,10) holds a Shocking Grasp charge, a touch attack spell, so it is armed and threatens. It acts first
        /// (a Pass, so it is not flat-footed); a sturdy orc warrior at (11,10) then moves to (14,10) and provokes. The wizard's
        /// attack of opportunity is the held charge's melee touch at its full BAB (the cast core's delivery, cost
        /// held-charge-delivery-aoo, no action of the wizard's spent); the touch d20 is forced to 18, so it hits, the orc takes
        /// the spell's damage and the charge is discharged.
        /// </summary>
        private static ScenarioDef HeldChargeAoO(bool ui)
        {
            string id = ui ? "rules/cb-held-charge-aoo-ui" : "rules/cb-held-charge-aoo";
            string wizard = ui ? "hero" : "wizard";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui wizard's" : "A Scripted wizard's") + " held Shocking Grasp is its attack of opportunity on an orc leaving its square, and a hit discharges it (PHB p.139, p.141)")
                .Tags("rules", "aoo", "held-charge", "touch", "cast-pipeline", "combat-basics")
                .Covers("CMB-194", "CMB-268", "combat basics step 8", "PHB p.139", "PHB p.141", "PHB p.279", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc(wizard, ActorSource.Stats(() => Wizard(ui ? "Hero" : "Holder", 5)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 11, 10, Control.Scripted)
                .Tweak(wizard, c => { Sturdy(c); EmptyHands(c); GiveHeldShockingGrasp(c); })
                .Tweak("orc", Sturdy)
                .Force(20, 18, SpellCaster.TouchAttackContext, 1)
                .Initiative(wizard, "orc")
                .Turn(wizard, 1, Step.Pass())
                .Turn("orc", 1,
                    Step.Assert("the empty-handed wizard is armed by its held charge and threatens the orc", ctx =>
                    {
                        CharacterController w = ctx.Get(wizard), o = ctx.Get("orc");
                        SpellData grasp = w.Spellcasting != null ? w.Spellcasting.HeldTouchSpell : null;
                        bool threatens = ThreatSystem.GetThreatenedSquares(w, log: false).Contains(o.GridPosition);
                        AoOAttackKind kind = ThreatSystem.ResolveAoOAttack(w, out _, o);
                        Fact(ctx, "armedByCharge", w.GetEquippedMainWeapon() == null && w.HeldChargeArms() && threatens);
                        Fact(ctx, "aooKind", kind);
                        Fact(ctx, "touchMod", grasp != null ? SpellCaster.SpellTouchAttack(grasp, w, w.Stats, o, o.Stats, false, false).Total : int.MinValue);
                        _heldAoOOrcHpBefore = o.Stats.CurrentHP;
                        RecordCostsOf(w);
                        return threatens && kind == AoOAttackKind.HeldCharge;
                    }),
                    Step.Move(14, 10),
                    Step.Assert("after the move: the charge is spent and the orc hurt", ctx =>
                    {
                        CharacterController w = ctx.Get(wizard), o = ctx.Get("orc");
                        Fact(ctx, "costs", StopRecordingCosts());
                        Fact(ctx, "chargeAfter", w.Spellcasting != null && w.Spellcasting.HasHeldTouchCharge);
                        Fact(ctx, "orcHurt", o.Stats.CurrentHP < _heldAoOOrcHpBefore);
                        return true;
                    }));
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller(wizard, "ui"));
            return b
                .Expect("The wizard is armed by its held charge and threatens the orc (PHB p.139)", FactIs("armedByCharge", true))
                .Expect("Its attack of opportunity would be the held charge's touch", FactIs("aooKind", AoOAttackKind.HeldCharge))
                .Expect("The orc's move provokes one attack of opportunity from the wizard", v =>
                    v.AoOs(wizard, "orc").Count == 1 ? ExpectResult.Pass("one AoO") : ExpectResult.Fail(v.AoOs(wizard, "orc").Count + " AoOs"))
                .Expect("The delivery's cost is the attack of opportunity (held-charge-delivery-aoo)", FactIs("costs", "held-charge-delivery-aoo"))
                .Expect("The touch rolls the forced 18 at the wizard's full touch modifier",
                    SpellTouchLogShows("Melee Touch Attack", 18, "touchMod", "Melee Touch Attack"))
                .Expect("The hit discharges the spell (PHB p.141)", FactIs("chargeAfter", false))
                .Expect("The orc takes the spell's damage", FactIs("orcHurt", true))
                .Build();
        }

        /// <summary>
        /// PHB p.141 (the step's review): a wizard 5 (Scripted or Ui; CON 3, so the Scripted one does not cast defensively)
        /// at (10,10) casts Magic Missile at a target dummy at (15,10) beside a sturdy goblin adept at (11,10), which has empty
        /// hands, holds a Shocking Grasp charge and acts first (a Pass). The cast provokes; the adept's attack of opportunity
        /// is its held charge's touch, a cast run inside the wizard's cast (a nested cast; the harness fails the job on a
        /// cast-stack violation). The touch d20 is forced to 2, so it misses: the adept keeps the charge (PHB p.141) and the
        /// wizard's Magic Missile goes on.
        /// </summary>
        private static ScenarioDef HeldChargeAoOCast(bool ui)
        {
            string id = ui ? "rules/cb-held-charge-aoo-cast-ui" : "rules/cb-held-charge-aoo-cast";
            string wizard = ui ? "hero" : "wizard";
            ScenarioBuilder b = Scenario.Define(id, "A goblin adept's held Shocking Grasp is its attack of opportunity on " + (ui ? "a Ui wizard's" : "a Scripted wizard's") + " cast, a nested cast; a miss keeps the charge (PHB p.141)")
                .Tags("rules", "aoo", "held-charge", "touch", "cast-pipeline", "combat-basics")
                .Covers("CMB-194", "combat basics step 8", "PHB p.139", "PHB p.140", "PHB p.141", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc(wizard, ActorSource.Stats(() => Wizard(ui ? "Hero" : "Caster", 5)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("adept", "goblin_adept", 11, 10, Control.Scripted)
                .Npc("dummy", "target_dummy", 15, 10, Control.Idle)
                .Tweak(wizard, c => { c.Stats.CON = 3; Sturdy(c); Prepare(c, 1, SpellNames.MAGIC_MISSILE); })
                .Tweak("adept", c => { Sturdy(c); EmptyHands(c); GiveHeldShockingGrasp(c); })
                .Tweak("dummy", Sturdy)
                .Force(20, 2, SpellCaster.TouchAttackContext, 1)
                .Initiative("adept", wizard, "dummy")
                .Turn("adept", 1, Step.Pass());
            var steps = new List<Step>
            {
                Step.Assert("the adept is armed by its held charge; the wizard casts normally", ctx =>
                {
                    CharacterController w = ctx.Get(wizard), a = ctx.Get("adept");
                    SpellData grasp = a.Spellcasting != null ? a.Spellcasting.HeldTouchSpell : null;
                    bool threatens = ThreatSystem.GetThreatenedSquares(a, log: false).Contains(w.GridPosition);
                    Fact(ctx, "adeptArmed", a.GetEquippedMainWeapon() == null && a.HeldChargeArms() && threatens
                        && ThreatSystem.ResolveAoOAttack(a, out _, w) == AoOAttackKind.HeldCharge);
                    Fact(ctx, "normalCast", ui || !AISpellcastingStrategist.ShouldCastDefensively(w, SpellDatabase.GetSpell(SpellNames.MAGIC_MISSILE)));
                    Fact(ctx, "touchMod", grasp != null ? SpellCaster.SpellTouchAttack(grasp, a, a.Stats, w, w.Stats, false, false).Total : int.MinValue);
                    RecordCostsOf(a);
                    return threatens;
                }),
                Step.Cast(SpellNames.MAGIC_MISSILE, "dummy"),
            };
            if (ui)
                steps.Add(Step.AnswerAoO(AoOAnswer.Proceed));
            steps.Add(Step.Assert("after the cast: the missed touch kept the charge", ctx =>
            {
                Fact(ctx, "costs", StopRecordingCosts());
                CharacterController a = ctx.Get("adept");
                Fact(ctx, "chargeAfter", a.Spellcasting != null && a.Spellcasting.HasHeldTouchCharge);
                return true;
            }));
            b = b.Turn(wizard, 1, steps.ToArray());
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller(wizard, "ui"));
            return b
                .Expect("The adept is armed by its held charge and threatens the wizard (PHB p.139)", FactIs("adeptArmed", true))
                .Expect("The wizard casts normally, not defensively (the branch this scenario exists for)", FactIs("normalCast", true))
                .Expect("The cast provokes one attack of opportunity from the adept", v =>
                    v.AoOs("adept", wizard, "spellcast").Count == 1 ? ExpectResult.Pass("one spellcast AoO")
                        : ExpectResult.Fail(v.AoOs("adept", wizard, "spellcast").Count + " spellcast AoOs"))
                .Expect("The adept's touch is a held-charge delivery paid by the attack of opportunity", FactIs("costs", "held-charge-delivery-aoo"))
                .Expect("The touch rolls the forced 2 at the adept's touch modifier",
                    SpellTouchLogShows("Melee Touch Attack", 2, "touchMod", "Melee Touch Attack"))
                .Expect("The missed touch keeps the charge (PHB p.141)", FactIs("chargeAfter", true))
                .Expect("The wizard's Magic Missile is cast", Expect.Count("cast", e => e.Str("by") == wizard && e.Str("spell") == SpellNames.MAGIC_MISSILE, 1, 1))
                .Build();
        }

        /// <summary>
        /// PHB p.139, p.158 (CMB-279; the step's review): an empty-handed fighter 6 (Scripted or Ui) with Improved Sunder but
        /// no Improved Unarmed Strike at (10,10) sunders the falchion of a sturdy orc warrior at (11,10) (its armor and off-hand
        /// item taken away, so the falchion is the one item to sunder), which acts first (a Pass). Improved Sunder removes only the maneuver's own attack of opportunity; the sunder is an unarmed attack, so it
        /// provokes the armed orc's attack of opportunity, before the sunder (trigger "maneuver").
        /// </summary>
        private static ScenarioDef UnarmedSunderProvokes(bool ui)
        {
            string id = ui ? "rules/cb-unarmed-sunder-provokes-ui" : "rules/cb-unarmed-sunder-provokes";
            string fighter = ui ? "hero" : "fighter";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter's" : "A Scripted fighter's") + " unarmed sunder with Improved Sunder provokes the armed orc (PHB p.139; CMB-279)")
                .Tags("rules", "unarmed", "aoo", "maneuver", "combat-basics")
                .Covers("CMB-279", "CMB-135", "combat basics step 8", "PHB p.139", "PHB p.158", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc(fighter, ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "Sunderer", 6, "Improved Sunder")), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 11, 10, Control.Scripted)
                .Tweak(fighter, c => { Sturdy(c); EmptyHands(c); })
                .Tweak("orc", c =>
                {
                    // Only the falchion can be sundered, so the PC's Sunder click needs no item choice (as rules/unarmed-sunder-ui).
                    Sturdy(c);
                    global::Inventory inv = Inv(c);
                    if (inv != null) { inv.LeftHandSlot = null; inv.ArmorRobeSlot = null; inv.RecalculateStats(); }
                })
                .Initiative("orc", fighter)
                .Turn("orc", 1, Step.Pass())
                .Turn(fighter, 1,
                    Step.Assert("the empty-handed sunder is an unarmed attack that provokes from the orc", ctx =>
                    {
                        CharacterController f = ctx.Get(fighter), o = ctx.Get("orc");
                        List<CharacterController> provokers = ThreatSystem.GetManeuverAoOProvokers(f, o, SpecialAttackType.Sunder,
                            GameManager.Instance.GetCombatantsForRules(), f.GetEquippedMainWeapon());
                        Fact(ctx, "setup", f.GetEquippedMainWeapon() == null && f.Stats.HasFeat("Improved Sunder") && !FeatManager.HasImprovedUnarmedStrike(f.Stats));
                        Fact(ctx, "provokes", provokers.Count == 1 && provokers[0] == o);
                        return provokers.Count == 1;
                    }),
                    Step.Maneuver(SpecialAttackType.Sunder, "orc"));
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller(fighter, "ui"));
            return b
                .Expect("The fighter is empty-handed, with Improved Sunder and no Improved Unarmed Strike", FactIs("setup", true))
                .Expect("The unarmed sunder provokes from the armed orc (PHB p.139; CMB-279)", FactIs("provokes", true))
                .Expect("The orc makes one attack of opportunity for the sunder, before it", v =>
                {
                    List<TraceEvent> aoos = v.AoOs("orc", fighter, "maneuver");
                    if (aoos.Count != 1) return ExpectResult.Fail(aoos.Count + " maneuver AoOs");
                    TraceEvent sunder = v.Maneuvers(fighter, SpecialAttackType.Sunder).FirstOrDefault();
                    if (sunder == null) return ExpectResult.Pass("the AoO was made; the sunder did not follow", aoos[0].Seq);
                    return aoos[0].Seq < sunder.Seq ? ExpectResult.Pass("AoO, then the sunder", aoos[0].Seq, sunder.Seq)
                        : ExpectResult.Fail("the AoO came after the sunder", aoos[0].Seq, sunder.Seq);
                })
                .Build();
        }

        /// <summary>Puts a spiked chain (two-handed) in the main hand with nothing in the off hand and no other weapon in the pack.</summary>
        private static void WieldSpikedChain(CharacterController c)
        {
            global::Inventory inv = Inv(c);
            if (inv == null)
                return;
            if (inv.GeneralSlots != null)
                for (int i = 0; i < inv.GeneralSlots.Length; i++)
                    if (inv.GeneralSlots[i] != null && (inv.GeneralSlots[i].IsWeapon || inv.GeneralSlots[i].IsAmmunition))
                        inv.GeneralSlots[i] = null;
#pragma warning disable CS0618 // the spiked chain has no ItemID
            inv.RightHandSlot = ItemDatabase.CloneItem(ItemIDs.SPIKED_CHAIN);
#pragma warning restore CS0618
            inv.LeftHandSlot = null;
            inv.HandsSlot = null;
            inv.RecalculateStats();
        }
        // -- Step 9: line of effect between two creatures (R10; GRID-009, GRID-037) --

        /// <summary>Raises a Wall of Force (PHB p.298) on <paramref name="cells"/>, <paramref name="heightFeet"/> tall (0: to the ceiling); in force once its Start has run.</summary>
        internal static void RaiseWallOfForce(IEnumerable<Vector2Int> cells, int heightFeet)
        {
            var set = new HashSet<Vector2Int>(cells);
            Vector2Int first = set.First();
            var go = new GameObject("WallOfForce_LoE_Test");
            go.transform.position = SquareGridUtils.GridToWorld(first);
            WallOfForceAreaEffect wall = go.AddComponent<WallOfForceAreaEffect>();
            wall.CenterPosition = go.transform.position;
            wall.CenterCell = first;
            wall.LengthSquares = Mathf.Max(2, set.Count);
            wall.RoundsRemaining = 10;
            wall.CasterLevel = 9;
            if (heightFeet > 0)
                wall.Vertical = AreaVolume.Column(0, heightFeet);
            wall.SetExplicitCells(set);
        }

        /// <summary>Raises a Wall of Ice (PHB p.299) on <paramref name="cells"/>, floor to ceiling; in force once its Start has run.</summary>
        private static void RaiseWallOfIce(IEnumerable<Vector2Int> cells)
        {
            var set = new HashSet<Vector2Int>(cells);
            Vector2Int first = set.First();
            var go = new GameObject("WallOfIce_LoE_Test");
            go.transform.position = SquareGridUtils.GridToWorld(first);
            WallOfIceAreaEffect wall = go.AddComponent<WallOfIceAreaEffect>();
            wall.CenterPosition = go.transform.position;
            wall.CenterCell = first;
            wall.LengthSquares = Mathf.Max(2, set.Count);
            wall.RoundsRemaining = 10;
            wall.CasterLevel = 9;
            wall.SetExplicitCells(set);
        }

        private static IEnumerable<Vector2Int> ColumnCells(int x, int y0, int y1)
        {
            for (int y = y0; y <= y1; y++)
                yield return new Vector2Int(x, y);
        }

        /// <summary>Notes the weapon attack legality of <paramref name="by"/> on <paramref name="target"/>: "ok" or its bar.</summary>
        private static void NoteAttackLegality(ScenarioContext ctx, string tag, string by, string target)
        {
            Legality l = AttackLegality.CanDirectlyAttack(ctx.Get(by), ctx.Get(target), DirectAttackKind.Weapon);
            Fact(ctx, tag, l.Ok ? "ok" : l.Bar.ToString());
            Fact(ctx, tag + ".loe", CreatureLineOfEffect.HasLineOfEffect(ctx.Get(by), ctx.Get(target)));
        }

        // -- rules/cb-wall-of-force-blocks-arrow, -ui --

        /// <summary>
        /// An archer cannot shoot through a Wall of Force (PHB p.298: nothing passes; PHB p.151, p.176: total cover, no line of
        /// effect, no attack; combat basics step 9, R10). A Scripted reserve at (2,2) raises a Wall of Force down column 8,
        /// y 1-19 (floor to ceiling). AI: a Scripted orc warrior with a longbow and 20 arrows at (4,10) attacks the sturdy idle
        /// hero at (12,10). Ui: the Ui hero (a fighter 2) with the same longbow at (4,10) presses Attack on an orc at (12,10).
        /// No shot is made and no arrow spent; the legality bar is Terrain.
        /// </summary>
        private static ScenarioDef WallOfForceBlocksArrow(bool ui)
        {
            string id = ui ? "rules/cb-wall-of-force-blocks-arrow-ui" : "rules/cb-wall-of-force-blocks-arrow";
            string shooter = ui ? "hero" : "archer", target = ui ? "orc" : "hero";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter" : "A Scripted orc") + " cannot shoot through a Wall of Force: no line of effect (PHB p.151, p.176; R10)")
                .Tags("rules", "ranged", "line-of-effect", "wall", "combat-basics")
                .Covers("GRID-009", "combat basics step 9", "R10", "PHB p.151", "PHB p.176", "PHB p.298", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("reserve", ActorSource.Stats(() => RulesScenarios.Fighter("Reserve", 2)), 2, 2, Control.Scripted)
                .Tweak("reserve", Sturdy);
            if (ui)
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 4, 10, Control.Ui)
                    .Npc("orc", "orc_warrior", 12, 10, Control.Idle)
                    .Tweak("hero", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                    .Tweak("orc", Sturdy);
            else
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 12, 10, Control.Idle)
                    .Npc("archer", "orc_warrior", 4, 10, Control.Scripted)
                    .Tweak("hero", Ready)
                    .Tweak("archer", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); });
            b = b.Initiative("reserve", shooter, target)
                .Turn("reserve", 1,
                    Step.Assert("the Wall of Force rises down column 8", ctx => { RaiseWallOfForce(ColumnCells(8, 1, 19), 0); return true; }),
                    Step.Wait(3),
                    Step.Assert("the wall stands", ctx => WallOfForceAreaEffect.DoesCellBlockMovement(new Vector2Int(8, 10))),
                    Step.Pass())
                .Turn(shooter, 1,
                    Step.Assert("before the shot", ctx =>
                    {
                        NoteAttackLegality(ctx, "legal", shooter, target);
                        return NoteShooter(ctx, shooter, "before", AmmunitionType.Arrow);
                    }),
                    Step.Attack(target),
                    Step.Assert("after the refused shot", ctx => NoteShooter(ctx, shooter, "after", AmmunitionType.Arrow)));
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("No line of effect across the wall: the attack is refused with the Terrain bar (PHB p.151)", Expect.All(
                    FactIs("legal", "Terrain"), FactIs("legal.loe", false)))
                .Expect("No shot through the Wall of Force", v =>
                    v.Attacks(shooter, target, null, 1).Count == 0 ? ExpectResult.Pass("no shot") : ExpectResult.Fail("the archer shot through the wall"))
                .Expect("Nothing spent: 20 arrows before and after", Expect.All(FactIs("before.ammo", 20), FactIs("after.ammo", 20)))
                .Build();
        }

        // -- rules/cb-wall-of-ice-blocks-ray-ai, -ui --

        /// <summary>
        /// A ray needs line of effect to its target (PHB p.176; R10): a Wall of Ice (PHB p.299) rings an orc warrior at (10,10)
        /// (the eight squares around it, floor to ceiling); a second orc warrior stands in the open at (10,15). A Scripted
        /// reserve at (2,2) raises the ring. AI: an AI-run wizard 5 at (5,12) with Ray of Enfeeblement prepared takes its turn:
        /// it never aims at the ringed orc (the cast core's legality, which the AI's target choice reads) and rays the open
        /// one. Ui: the Ui wizard casts the ray at the ringed orc (the click is refused, nothing spent), then at the open one.
        /// </summary>
        private static ScenarioDef WallOfIceBlocksRay(bool ui)
        {
            string id = ui ? "rules/cb-wall-of-ice-blocks-ray-ui" : "rules/cb-wall-of-ice-blocks-ray-ai";
            var ring = new List<Vector2Int>();
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (dx != 0 || dy != 0)
                        ring.Add(new Vector2Int(10 + dx, 10 + dy));
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui wizard's" : "An AI-run wizard's") + " ray cannot target an orc ringed by a Wall of Ice: no line of effect (PHB p.176; R10)")
                .Tags("rules", "touch", "cast-pipeline", "line-of-effect", "wall", "combat-basics")
                .Covers("GRID-009", "combat basics step 9", "R10", "PHB p.176", "PHB p.299", "PHB p.269", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("reserve", ActorSource.Stats(() => RulesScenarios.Fighter("Reserve", 2)), 2, 2, Control.Scripted)
                .Pc("wizard", ActorSource.Stats(() => Wizard("Ray Wizard", 5)), 5, 12, ui ? Control.Ui : Control.Ai)
                .Npc("walled", "orc_warrior", 10, 10, Control.Idle)
                .Npc("open", "orc_warrior", 10, 15, Control.Idle)
                .Tweak("reserve", Sturdy)
                .Tweak("wizard", c => { Sturdy(c); PrepareOnly(c, 1, SpellNames.RAY_OF_ENFEEBLEMENT); })
                .Tweak("walled", Sturdy)
                .Tweak("open", Sturdy)
                .Initiative("reserve", "wizard", "walled", "open")
                .Turn("reserve", 1,
                    Step.Assert("the Wall of Ice rings the orc", ctx => { RaiseWallOfIce(ring); return true; }),
                    Step.Wait(3),
                    Step.Assert("the ring stands; the cast legality of the ray at each orc", ctx =>
                    {
                        CharacterController w = ctx.Get("wizard");
                        SpellData ray = SpellDatabase.GetSpell(SpellNames.RAY_OF_ENFEEBLEMENT);
                        CastOutcome walled = ctx.Gm.CheckLegalityForAI(w, ctx.Get("walled"), ray);
                        CastOutcome open = ctx.Gm.CheckLegalityForAI(w, ctx.Get("open"), ray);
                        Fact(ctx, "walled.legal", walled.Kind == CastOutcomeKind.Refused ? walled.Reason : "ok");
                        Fact(ctx, "open.legal", open.Kind == CastOutcomeKind.Refused ? open.Reason : "ok");
                        return WallOfIceAreaEffect.DoesCellBlockMovement(new Vector2Int(11, 10));
                    }),
                    Step.Pass());
            if (ui)
                b = b.Turn("wizard", 1,
                        Step.Cast(SpellNames.RAY_OF_ENFEEBLEMENT, "walled"),
                        Step.Cast(SpellNames.RAY_OF_ENFEEBLEMENT, "open"))
                    .Expect("The wizard's turn is a Ui turn", Expect.Controller("wizard", "ui"));
            else
                b = b.Expect("The wizard's turn is an AI turn", Expect.Controller("wizard", "ai"));
            return b
                .Expect("The ray at the ringed orc is refused for no line of effect; the open orc is a legal target", Expect.All(
                    FactIs("walled.legal", "no-line-of-effect"), FactIs("open.legal", "ok")))
                .Expect("No spell or attack lands on the ringed orc", Expect.All(
                    Expect.None("cast", e => e.Str("by") == "wizard" && e.Str("target") == "walled"),
                    Expect.None("attack", e => e.Str("attacker") == "wizard" && e.Str("target") == "walled")))
                .Expect("The ray goes to the orc in the open", Expect.Count("cast", e => e.Str("by") == "wizard" && e.Str("target") == "open" && e.Str("spell") == SpellNames.RAY_OF_ENFEEBLEMENT, 1, 1))
                .Build();
        }

        // -- rules/cb-flier-over-wall-line-of-effect, -ui --

        /// <summary>
        /// A creature aloft is judged on one line between the middles of the two spaces, and a wall counts only at the line's
        /// height (R10). A Scripted reserve at (2,2) raises a Wall of Force 5 ft tall down column 8, y 1-19. A flying orc
        /// warrior (fly 60 ft, good) hovers 15 ft up at (12,10); an orc warrior stands on the ground at (12,13), behind the
        /// same wall. AI: a Scripted orc archer at (4,10) shoots the flier, the target the idle hero aloft. Ui: the Ui hero
        /// archer at (4,10) shoots the flying orc. The line from the archer's middle (2.5 ft) to the flier's (17.5 ft) passes
        /// over the wall at about 9 ft, so the shot is made; the orc on the ground behind the wall has no line of effect (the
        /// ground lines run at the two creatures' middle heights, 2.5 ft, below the wall's 5-ft top: a wall more than half a
        /// creature's height, not the low obstacle of PHB p.151; step 9 review).
        /// </summary>
        private static ScenarioDef FlierOverWallLineOfEffect(bool ui)
        {
            string id = ui ? "rules/cb-flier-over-wall-line-of-effect-ui" : "rules/cb-flier-over-wall-line-of-effect";
            string shooter = ui ? "hero" : "archer", flier = ui ? "orc" : "hero", ground = ui ? "grunt" : "squire";
            Action<CharacterController> fly = c => { Sturdy(c); c.Stats.FlySpeedFeet = 60; c.Stats.FlyManeuverability = FlyManeuverability.Good; };
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter" : "A Scripted orc") + " shoots a flier over a low wall, not a creature on the ground behind it (R10)")
                .Tags("rules", "ranged", "line-of-effect", "wall", "flight", "combat-basics")
                .Covers("GRID-009", "GRID-037", "combat basics step 9", "R10", "PHB p.151", "PHB p.176", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("reserve", ActorSource.Stats(() => RulesScenarios.Fighter("Reserve", 2)), 2, 2, Control.Scripted)
                .Tweak("reserve", Sturdy);
            if (ui)
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 4, 10, Control.Ui)
                    .Npc("orc", "orc_warrior", 12, 10, Control.Idle)
                    .Npc("grunt", "orc_warrior", 12, 13, Control.Idle)
                    .Tweak("hero", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                    .Tweak("orc", fly)
                    .Tweak("grunt", Sturdy);
            else
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 12, 10, Control.Idle)
                    .Pc("squire", ActorSource.Stats(() => RulesScenarios.Fighter("Squire", 2)), 12, 13, Control.Idle)
                    .Npc("archer", "orc_warrior", 4, 10, Control.Scripted)
                    .Tweak("hero", c => { Ready(c); fly(c); })
                    .Tweak("squire", Ready)
                    .Tweak("archer", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); });
            b = b.Elevation(flier, 15)
                .Initiative("reserve", shooter, flier, ground)
                .Turn("reserve", 1,
                    Step.Assert("a Wall of Force 5 ft tall rises down column 8", ctx => { RaiseWallOfForce(ColumnCells(8, 1, 19), 5); return true; }),
                    Step.Wait(3),
                    Step.Assert("the wall stands", ctx => WallOfForceAreaEffect.DoesCellBlockMovement(new Vector2Int(8, 10))),
                    Step.Pass())
                .Turn(shooter, 1,
                    Step.Assert("line of effect to the flier and to the creature on the ground", ctx =>
                    {
                        Fact(ctx, "flier.feet", ctx.Get(flier).ElevationFeet);
                        NoteAttackLegality(ctx, "flier.legal", shooter, flier);
                        NoteAttackLegality(ctx, "ground.legal", shooter, ground);
                        return NoteShooter(ctx, shooter, "before", AmmunitionType.Arrow);
                    }),
                    Step.Attack(flier),
                    Step.Assert("after the shot", ctx => NoteShooter(ctx, shooter, "after", AmmunitionType.Arrow)));
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("The flier is 15 ft up", FactIs("flier.feet", 15))
                .Expect("The middle line passes over the 5-ft wall: line of effect to the flier (R10)", Expect.All(
                    FactIs("flier.legal", "ok"), FactIs("flier.legal.loe", true)))
                .Expect("The creature on the ground behind the wall has total cover (PHB p.151)", Expect.All(
                    FactIs("ground.legal", "Terrain"), FactIs("ground.legal.loe", false)))
                .Expect("The archer shoots the flier once", v =>
                    v.Attacks(shooter, flier, false, 1).Count == 1 ? ExpectResult.Pass("one shot") : ExpectResult.Fail(v.Attacks(shooter, flier, false, 1).Count + " shots"))
                .Expect("One arrow spent", Expect.All(FactIs("before.ammo", 20), FactIs("after.ammo", 19)))
                .Build();
        }

        // -- rules/cb-charge-reach-behind-wall, -ui (step 9 review) --

        /// <summary>
        /// A charge ends in "the closest space from which you can attack the opponent" (PHB p.154), and a square with no line
        /// of effect to it is no such space (total cover, PHB p.151; R10). A Scripted reserve at (2,2) raises a Wall of Ice
        /// down column 11, y 1-19, floor to ceiling. A fighter 2 with a longspear (10-ft reach, no adjacent attack) at (4,10)
        /// charges an orc warrior at (12,10), just behind the wall. The square (10,10) puts the orc in its reach, but across
        /// the wall; every other square in reach is beyond the wall or off the straight line. AI: the fighter is Scripted
        /// (the NPC turn path). Ui: the Ui fighter presses Charge. The charge is refused before anything is spent: the
        /// fighter stays at (4,10) and makes no attack.
        /// </summary>
        private static ScenarioDef ChargeReachBehindWall(bool ui)
        {
            string id = ui ? "rules/cb-charge-reach-behind-wall-ui" : "rules/cb-charge-reach-behind-wall";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui" : "A Scripted") + " reach charger cannot charge a foe behind a Wall of Ice: no end square with line of effect (PHB p.154, p.151; R10)")
                .Tags("rules", "charge", "line-of-effect", "wall", "combat-basics")
                .Covers("GRID-009", "combat basics step 9", "R10", "PHB p.154", "PHB p.151", "PHB p.299", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("reserve", ActorSource.Stats(() => RulesScenarios.Fighter("Reserve", 2)), 2, 2, Control.Scripted)
                .Pc("fighter", ActorSource.Stats(() => RulesScenarios.Fighter("Spear Fighter", 2)), 4, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 12, 10, Control.Idle)
                .Tweak("reserve", Sturdy)
                .Tweak("fighter", c => { Ready(c); WieldLongspear(c); })
                .Tweak("orc", Sturdy)
                .Initiative("reserve", "fighter", "orc")
                .Turn("reserve", 1,
                    Step.Assert("the Wall of Ice rises down column 11", ctx => { RaiseWallOfIce(ColumnCells(11, 1, 19)); return true; }),
                    Step.Wait(3),
                    Step.Assert("the wall stands", ctx => WallOfIceAreaEffect.DoesCellBlockMovement(new Vector2Int(11, 10))),
                    Step.Pass())
                .Turn("fighter", 1,
                    Step.Assert("before the charge", ctx =>
                    {
                        CharacterController f = ctx.Get("fighter");
                        CharacterController orc = ctx.Get("orc");
                        Fact(ctx, "spear.reach", f.GetMinimumDistanceToTargetFrom(new Vector2Int(10, 10), orc, chebyshev: true));
                        Fact(ctx, "spear.threat", CombatUtils.CanThreatenTargetFromPosition(f, new Vector2Int(10, 10), orc));
                        return f.GetEquippedMainWeapon() != null && f.GetEquippedMainWeapon().IsReachWeapon;
                    }),
                    Step.Charge("orc"),
                    Step.Assert("after the refused charge", ctx =>
                    {
                        Vector2Int at = ctx.Get("fighter").GridPosition;
                        Fact(ctx, "after.pos", at.x + "," + at.y);
                        return true;
                    }));
            b = b.Expect(ui ? "The fighter's turn is a Ui turn" : "The fighter's turn is a Scripted turn", Expect.Controller("fighter", ui ? "ui" : "scripted"));
            return b
                .Expect("The square (10,10) has the orc in reach but no line of effect to it, so it threatens nothing there", Expect.All(
                    FactIs("spear.reach", 2), FactIs("spear.threat", false)))
                .Expect("The charge is refused (PHB p.154)", Expect.StepStatus("fighter", 1, "Charge", 0, "refused"))
                .Expect("Nothing spent: the fighter has not moved", FactIs("after.pos", "4,10"))
                .Expect("No attack on the orc", v =>
                    v.Attacks("fighter", "orc", null, 1).Count == 0 ? ExpectResult.Pass("no attack") : ExpectResult.Fail("the fighter attacked through the wall"))
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        /// <summary>Puts a longspear (10-ft reach, PHB p.113) in the hands, nothing in the off hand and no other weapon in the pack.</summary>
        internal static void WieldLongspear(CharacterController c)
        {
            global::Inventory inv = Inv(c);
            if (inv == null)
                return;
            if (inv.GeneralSlots != null)
                for (int i = 0; i < inv.GeneralSlots.Length; i++)
                    if (inv.GeneralSlots[i] != null && (inv.GeneralSlots[i].IsWeapon || inv.GeneralSlots[i].IsAmmunition))
                        inv.GeneralSlots[i] = null;
#pragma warning disable CS0618 // the longspear has no ItemID value; the string id is the only key
            inv.RightHandSlot = ItemDatabase.CloneItem(ItemIDs.LONGSPEAR);
#pragma warning restore CS0618
            inv.LeftHandSlot = null;
            inv.HandsSlot = null;
            inv.RecalculateStats();
        }

        // -- rules/cb-wall-blocks-arrow-ai-choice, -ui (step 9 review) --

        /// <summary>
        /// The AI's own weapon-target choice reads line of effect (AiAttackGuard, the guard-passing picks; the owner rule of
        /// 2026-10-29). A Scripted reserve at (2,2) raises a Wall of Force (floor to ceiling) on the eight squares round
        /// (12,10). AI: an AI-run skeleton archer at (4,10) (the reserve an orc on its side); a sturdy idle fighter is ringed
        /// at (12,10) and a second stands in the open at (12,18). It never shoots the ringed one and shoots the open one. Ui:
        /// the Ui fighter with a longbow and 20 arrows at (4,10) presses Attack on the ringed orc (the click chooses nothing:
        /// the highlight leaves it out), then on the orc in the open.
        /// </summary>
        private static ScenarioDef WallBlocksArrowChoice(bool ui)
        {
            string id = ui ? "rules/cb-wall-blocks-arrow-ai-choice-ui" : "rules/cb-wall-blocks-arrow-ai-choice";
            string shooter = ui ? "hero" : "archer";
            var ring = new List<Vector2Int>();
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (dx != 0 || dy != 0)
                        ring.Add(new Vector2Int(12 + dx, 10 + dy));
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui archer" : "An AI-run archer") + " shoots the foe in the open, never the one ringed by a Wall of Force (PHB p.151; R10)")
                .Tags("rules", "ranged", "line-of-effect", "wall", "combat-basics")
                .Covers("GRID-009", "combat basics step 9", "R10", "PHB p.151", "PHB p.298", "owner 2026-10-29", "PC_NPC_PARITY")
                .MaxRounds(1);
            // The reserve stands on the shooter's side, so the AI archer's only foes are the two fighters.
            b = ui
                ? b.Pc("reserve", ActorSource.Stats(() => RulesScenarios.Fighter("Reserve", 2)), 2, 2, Control.Scripted)
                : b.Npc("reserve", "orc_warrior", 2, 2, Control.Scripted);
            b = b.Tweak("reserve", Sturdy);
            if (ui)
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 4, 10, Control.Ui)
                    .Npc("walled", "orc_warrior", 12, 10, Control.Idle)
                    .Npc("open", "orc_warrior", 12, 18, Control.Idle)
                    .Tweak("hero", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                    .Tweak("walled", Sturdy)
                    .Tweak("open", Sturdy);
            else
                b = b.Npc("archer", "skeleton_archer", 4, 10, Control.Ai)
                    .Pc("walled", ActorSource.Stats(() => RulesScenarios.Fighter("Walled", 2)), 12, 10, Control.Idle)
                    .Pc("open", ActorSource.Stats(() => RulesScenarios.Fighter("Open", 2)), 12, 18, Control.Idle)
                    .Tweak("archer", Sturdy)
                    .Tweak("walled", Ready)
                    .Tweak("open", Ready);
            b = b.Initiative("reserve", shooter, "walled", "open")
                .Turn("reserve", 1,
                    Step.Assert("the Wall of Force rings (12,10)", ctx => { RaiseWallOfForce(ring, 0); return true; }),
                    Step.Wait(3),
                    Step.Assert("the ring stands; the shooter's legality on each foe", ctx =>
                    {
                        NoteAttackLegality(ctx, "walled.legal", shooter, "walled");
                        NoteAttackLegality(ctx, "open.legal", shooter, "open");
                        return WallOfForceAreaEffect.DoesCellBlockMovement(new Vector2Int(13, 10));
                    }),
                    Step.Pass());
            if (ui)
                b = b.Turn("hero", 1,
                        Step.Attack("walled"),
                        Step.Attack("open"))
                    .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"));
            else
                b = b.Expect("The archer's turn is an AI turn", Expect.Controller("archer", "ai"));
            return b
                .Expect("No line of effect to the ringed foe (Terrain); the foe in the open is a legal target", Expect.All(
                    FactIs("walled.legal", "Terrain"), FactIs("walled.legal.loe", false), FactIs("open.legal.loe", true)))
                .Expect("No attack on the ringed foe", v =>
                    v.Attacks(shooter, "walled", null, 1).Count == 0 ? ExpectResult.Pass("none") : ExpectResult.Fail("an attack through the Wall of Force"))
                .Expect("The shooter shoots the foe in the open", v =>
                {
                    List<TraceEvent> shots = v.Attacks(shooter, "open", false, 1);
                    return shots.Count >= 1 && shots.All(e => e.Bool("ranged"))
                        ? ExpectResult.Pass(shots.Count + " shot(s)", shots[0].Seq)
                        : ExpectResult.Fail(shots.Count + " shot(s) at the open foe");
                })
                .Build();
        }

        // ── Step 10: cover (CMB-237, CMB-238, CMB-269; R2, R10) ─────────────────────────────────────────────────

        /// <summary>The cover kind <paramref name="target"/> has against <paramref name="attacker"/>'s ranged or melee attack now (CoverRules).</summary>
        private static void NoteCover(ScenarioContext ctx, string key, string attacker, string target, bool ranged)
        {
            CharacterController a = ctx.Get(attacker), t = ctx.Get(target);
            Fact(ctx, key, CoverRules.AgainstAttack(a, t, ranged));
            Fact(ctx, key + ".ac", CoverRules.AttackArmorClassBonus(a, t, ranged));
        }

        /// <summary>
        /// The trace's AC of <paramref name="by"/>'s first attack on <paramref name="first"/> in round 1 less that of its first
        /// attack on <paramref name="second"/> in round 2 is <paramref name="want"/> (two creatures of one kind, so the only
        /// difference is the cover term).
        /// </summary>
        private static Func<TraceView, ExpectResult> AcDifference(string by, string first, string second, int want)
            => v =>
            {
                TraceEvent a = FirstAttack(v, by, first, 1), b = FirstAttack(v, by, second, 2);
                if (a == null || b == null)
                    return ExpectResult.Fail("missing attack (" + first + " " + (a != null) + ", " + second + " " + (b != null) + ")");
                int diff = a.Int("ac") - b.Int("ac");
                return diff == want ? ExpectResult.Pass("AC " + a.Int("ac") + " vs " + b.Int("ac"), a.Seq, b.Seq)
                    : ExpectResult.Fail("AC " + a.Int("ac") + " vs " + b.Int("ac") + ", difference " + diff + ", expected " + want, a.Seq, b.Seq);
            };

        /// <summary>As <see cref="AcDifference"/> for the attack modifier (the roll's total less the die).</summary>
        private static Func<TraceView, ExpectResult> ModDifference(string by, string first, string second, int want)
            => v =>
            {
                TraceEvent a = FirstAttack(v, by, first, 1), b = FirstAttack(v, by, second, 2);
                if (a == null || b == null)
                    return ExpectResult.Fail("missing attack (" + first + " " + (a != null) + ", " + second + " " + (b != null) + ")");
                int diff = a.Int("mod") - b.Int("mod");
                return diff == want ? ExpectResult.Pass("mod " + a.Int("mod") + " vs " + b.Int("mod"), a.Seq, b.Seq)
                    : ExpectResult.Fail("mod " + a.Int("mod") + " vs " + b.Int("mod") + ", difference " + diff + ", expected " + want, a.Seq, b.Seq);
            };

        // -- rules/cb-soft-cover-archer, -ui (CMB-238, R2) --

        /// <summary>
        /// Soft cover (PHB p.151; R2): a fighter 2 with a longbow (Scripted, the NPC turn path, or Ui) at (4,10) shoots an orc
        /// warrior at (12,10) in round 1 over an idle ally standing at (8,10) on the line, then a second orc at (12,14) in the
        /// open in round 2. Both orcs act first each round (Passes, not flat-footed). The first shot's AC is 4 higher.
        /// </summary>
        private static ScenarioDef SoftCoverArcher(bool ui)
        {
            string id = ui ? "rules/cb-soft-cover-archer-ui" : "rules/cb-soft-cover-archer";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui archer" : "A Scripted archer") + " shoots over an ally: the orc behind it has soft cover, +4 AC (PHB p.151; R2, CMB-238)")
                .Tags("rules", "ranged", "cover", "combat-basics")
                .Covers("CMB-238", "combat basics step 10", "R2", "PHB p.150", "PHB p.151", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 4, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 2)), 8, 10, Control.Idle)
                .Npc("behind", "orc_warrior", 12, 10, Control.Scripted)
                .Npc("open", "orc_warrior", 12, 14, Control.Scripted)
                .Tweak("hero", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                .Tweak("ally", Ready)
                .Tweak("behind", Sturdy)
                .Tweak("open", Sturdy)
                .Initiative("behind", "open", "ally", "hero")
                .Turn("behind", 1, Step.Pass())
                .Turn("open", 1, Step.Pass())
                .Turn("behind", 2, Step.Pass())
                .Turn("open", 2, Step.Pass())
                .Turn("hero", 1,
                    Step.Assert("the cover of each orc against the shot", ctx =>
                    {
                        NoteCover(ctx, "behind.cover", "hero", "behind", true);
                        NoteCover(ctx, "open.cover", "hero", "open", true);
                        return true;
                    }),
                    Step.Attack("behind"))
                .Turn("hero", 2, Step.Attack("open"));
            b = b.Expect(ui ? "The hero's turns are Ui turns" : "The hero's turns are Scripted turns", Expect.Controller("hero", ui ? "ui" : "scripted"));
            return b
                .Expect("The orc behind the ally has soft cover (+4); the one in the open none (PHB p.151; R2)", Expect.All(
                    FactIs("behind.cover", "Soft"), FactIs("behind.cover.ac", 4), FactIs("open.cover", "None"), FactIs("open.cover.ac", 0)))
                .Expect("The shot over the ally meets an AC 4 higher (PHB p.151 Table 8-6)", AcDifference("hero", "behind", "open", 4))
                .Build();
        }

        // -- rules/cb-reach-through-ally-cover, -ui (CMB-238, R2) --

        /// <summary>
        /// A melee attack on a target not adjacent uses the ranged attack's cover rule (PHB p.151), so a creature between gives
        /// soft cover. A fighter 2 with a longspear (Scripted or Ui) at (10,10) attacks an orc warrior at (12,10) over an idle
        /// ally at (11,10) in round 1, then an orc at (10,12) with nothing between in round 2. The first attack's AC is 4 higher.
        /// </summary>
        private static ScenarioDef ReachThroughAllyCover(bool ui)
        {
            string id = ui ? "rules/cb-reach-through-ally-cover-ui" : "rules/cb-reach-through-ally-cover";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui" : "A Scripted") + " fighter's longspear over an ally meets soft cover, +4 AC (PHB p.151; R2, CMB-238)")
                .Tags("rules", "reach", "cover", "combat-basics")
                .Covers("CMB-238", "combat basics step 10", "R2", "PHB p.151", "PHB p.113", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 2)), 11, 10, Control.Idle)
                .Npc("behind", "orc_warrior", 12, 10, Control.Scripted)
                .Npc("open", "orc_warrior", 10, 12, Control.Scripted)
                .Tweak("hero", c => { Ready(c); WieldLongspear(c); })
                .Tweak("ally", Ready)
                .Tweak("behind", Sturdy)
                .Tweak("open", Sturdy)
                .Initiative("behind", "open", "ally", "hero")
                .Turn("behind", 1, Step.Pass())
                .Turn("open", 1, Step.Pass())
                .Turn("behind", 2, Step.Pass())
                .Turn("open", 2, Step.Pass())
                .Turn("hero", 1,
                    Step.Assert("the cover of each orc against the spear", ctx =>
                    {
                        NoteCover(ctx, "behind.cover", "hero", "behind", false);
                        NoteCover(ctx, "open.cover", "hero", "open", false);
                        return true;
                    }),
                    Step.Attack("behind"))
                .Turn("hero", 2, Step.Attack("open"));
            b = b.Expect(ui ? "The hero's turns are Ui turns" : "The hero's turns are Scripted turns", Expect.Controller("hero", ui ? "ui" : "scripted"));
            return b
                .Expect("The orc beyond the ally has soft cover (+4); the other none (PHB p.151; R2)", Expect.All(
                    FactIs("behind.cover", "Soft"), FactIs("behind.cover.ac", 4), FactIs("open.cover", "None")))
                .Expect("The reach attack over the ally meets an AC 4 higher", AcDifference("hero", "behind", "open", 4))
                .Build();
        }

        // -- rules/cb-cover-blocks-aoo, -ui (CMB-237) --

        /// <summary>
        /// No attack of opportunity against an opponent with cover (PHB p.151). An orc warrior with a longspear at (10,10)
        /// threatens (10,12) over an idle ally of the mover at (10,11), so the mover there has soft cover against it; a second
        /// orc with its falchion stands at (11,13). Both orcs act first (Passes). The fighter 2 (Scripted or Ui) at (10,12)
        /// moves to (10,16): only the falchion orc makes an attack of opportunity.
        /// </summary>
        private static ScenarioDef CoverBlocksAoO(bool ui)
        {
            string id = ui ? "rules/cb-cover-blocks-aoo-ui" : "rules/cb-cover-blocks-aoo";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter" : "A Scripted fighter") + " leaving a square where it has cover provokes nothing from the reacher behind the cover (PHB p.151; CMB-237)")
                .Tags("rules", "aoo", "cover", "reach", "combat-basics")
                .Covers("CMB-237", "combat basics step 10", "PHB p.151", "PHB p.137", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 12, ui ? Control.Ui : Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 2)), 10, 11, Control.Idle)
                .Npc("reacher", "orc_warrior", 10, 10, Control.Scripted)
                .Npc("armed", "orc_warrior", 11, 13, Control.Scripted)
                .Tweak("hero", c => { Ready(c); WieldMelee(c, ItemID.WeaponLongsword); })
                .Tweak("ally", Ready)
                .Tweak("reacher", c => { Sturdy(c); WieldLongspear(c); })
                .Tweak("armed", Sturdy)
                .Initiative("reacher", "armed", "ally", "hero")
                .Turn("reacher", 1, Step.Pass())
                .Turn("armed", 1, Step.Pass())
                .Turn("hero", 1,
                    Step.Assert("both orcs threaten the fighter; the reacher's lines cross the ally", ctx =>
                    {
                        CharacterController h = ctx.Get("hero"), r = ctx.Get("reacher"), a = ctx.Get("armed");
                        Fact(ctx, "reacherThreatens", ThreatSystem.GetThreatenedSquares(r, log: false).Contains(h.GridPosition));
                        Fact(ctx, "armedThreatens", ThreatSystem.GetThreatenedSquares(a, log: false).Contains(h.GridPosition));
                        Fact(ctx, "reacherBlocked", CoverRules.BlocksAttackOfOpportunity(r, h));
                        Fact(ctx, "armedBlocked", CoverRules.BlocksAttackOfOpportunity(a, h));
                        return true;
                    }),
                    Step.Move(10, 16),
                    Step.Assert("the fighter reached (10,16)", ctx =>
                    {
                        bool there = ctx.Get("hero").GridPosition == new Vector2Int(10, 16);
                        Fact(ctx, "moved", there);
                        return there;
                    }));
            b = b.Expect(ui ? "The hero's turn is a Ui turn" : "The hero's turn is a Scripted turn", Expect.Controller("hero", ui ? "ui" : "scripted"));
            return b
                .Expect("Both orcs threaten the fighter's square", Expect.All(FactIs("reacherThreatens", true), FactIs("armedThreatens", true)))
                .Expect("The fighter has soft cover against the reacher, none against the falchion orc (PHB p.151)", Expect.All(
                    FactIs("reacherBlocked", true), FactIs("armedBlocked", false)))
                .Expect("The fighter moves away", FactIs("moved", true))
                .Expect("No attack of opportunity from the reacher (PHB p.151; CMB-237)", v =>
                    v.AoOs("reacher", "hero").Count == 0 ? ExpectResult.Pass("none") : ExpectResult.Fail(v.AoOs("reacher", "hero").Count + " AoOs"))
                .Expect("One attack of opportunity from the falchion orc (PHB p.137)", v =>
                    v.AoOs("armed", "hero").Count == 1 ? ExpectResult.Pass("one") : ExpectResult.Fail(v.AoOs("armed", "hero").Count + " AoOs"))
                .Build();
        }

        // -- rules/cb-into-melee-helpless-no-penalty, -ui (CMB-269) --

        /// <summary>
        /// Shooting into a melee (PHB p.140): an unconscious or immobilized creature is not engaged unless it is actually being
        /// attacked. A fighter 2 with a longbow (Scripted or Ui) at (4,10) shoots a paralyzed orc warrior at (12,10), an idle
        /// ally with a longsword beside it at (13,10) (nobody attacks the orc), in round 1, then an orc at (12,14) beside an idle
        /// ally at (13,14) in round 2 (Passes). The first shot takes no -4, the second does.
        /// </summary>
        private static ScenarioDef IntoMeleeHelplessNoPenalty(bool ui)
        {
            string id = ui ? "rules/cb-into-melee-helpless-no-penalty-ui" : "rules/cb-into-melee-helpless-no-penalty";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui archer" : "A Scripted archer") + " shoots a paralyzed orc beside an ally with no -4, an engaged one with it (PHB p.140; CMB-269)")
                .Tags("rules", "ranged", "into-melee", "combat-basics")
                .Covers("CMB-269", "combat basics step 10", "PHB p.140", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 4, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("squire", ActorSource.Stats(() => RulesScenarios.Fighter("Squire", 2)), 13, 10, Control.Idle)
                .Pc("page", ActorSource.Stats(() => RulesScenarios.Fighter("Page", 2)), 13, 14, Control.Idle)
                .Npc("helpless", "orc_warrior", 12, 10, Control.Idle)
                .Npc("engaged", "orc_warrior", 12, 14, Control.Scripted)
                .StartCondition("helpless", CombatConditionType.Paralyzed, -1)
                .Tweak("hero", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                .Tweak("squire", c => { Ready(c); WieldMelee(c, ItemID.WeaponLongsword); })
                .Tweak("page", c => { Ready(c); WieldMelee(c, ItemID.WeaponLongsword); })
                .Tweak("helpless", Sturdy)
                .Tweak("engaged", Sturdy)
                .Initiative("engaged", "helpless", "squire", "page", "hero")
                .Turn("engaged", 1, Step.Pass())
                .Turn("engaged", 2, Step.Pass())
                .Turn("hero", 1,
                    Step.Assert("the shooting-into-melee term on each orc", ctx =>
                    {
                        CharacterController h = ctx.Get("hero");
                        Fact(ctx, "helpless.term", ShootingIntoMeleeRules.Modifier(h, ctx.Get("helpless"), true, out _));
                        Fact(ctx, "engaged.term", ShootingIntoMeleeRules.Modifier(h, ctx.Get("engaged"), true, out _));
                        Fact(ctx, "helpless.cover", CoverRules.AgainstAttack(h, ctx.Get("helpless"), true));
                        Fact(ctx, "engaged.cover", CoverRules.AgainstAttack(h, ctx.Get("engaged"), true));
                        return true;
                    }),
                    Step.Attack("helpless"))
                .Turn("hero", 2, Step.Attack("engaged"));
            b = b.Expect(ui ? "The hero's turns are Ui turns" : "The hero's turns are Scripted turns", Expect.Controller("hero", ui ? "ui" : "scripted"));
            return b
                .Expect("No -4 at the paralyzed orc nobody is attacking; -4 at the orc engaged with the page (PHB p.140)", Expect.All(
                    FactIs("helpless.term", 0), FactIs("engaged.term", -4)))
                .Expect("Neither orc has cover (the allies stand beyond them)", Expect.All(FactIs("helpless.cover", "None"), FactIs("engaged.cover", "None")))
                .Expect("The shot at the paralyzed orc has a modifier 4 higher than the shot into the melee", ModDifference("hero", "helpless", "engaged", 4))
                .Build();
        }

        // -- rules/cb-flier-no-soft-cover, -ui (R10) --

        /// <summary>
        /// A creature aloft gives no soft cover between two creatures on the ground (R10). A fighter 2 with a longbow (Scripted
        /// or Ui) at (4,10) shoots an orc warrior at (12,10) in round 1 under an idle flying ally hovering 15 ft up at (8,10),
        /// then an orc at (12,14) in round 2 (Passes). The two shots meet the same AC.
        /// </summary>
        private static ScenarioDef FlierNoSoftCover(bool ui)
        {
            string id = ui ? "rules/cb-flier-no-soft-cover-ui" : "rules/cb-flier-no-soft-cover";
            Action<CharacterController> fly = c => { Ready(c); c.Stats.FlySpeedFeet = 60; c.Stats.FlyManeuverability = FlyManeuverability.Good; };
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui archer" : "A Scripted archer") + " shoots under a flying ally: no soft cover between two creatures on the ground (R10)")
                .Tags("rules", "ranged", "cover", "flight", "combat-basics")
                .Covers("CMB-238", "combat basics step 10", "R10", "R2", "PHB p.151", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 4, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("flier", ActorSource.Stats(() => RulesScenarios.Fighter("Flier", 2)), 8, 10, Control.Idle)
                .Npc("under", "orc_warrior", 12, 10, Control.Scripted)
                .Npc("open", "orc_warrior", 12, 14, Control.Scripted)
                .Tweak("hero", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                .Tweak("flier", fly)
                .Tweak("under", Sturdy)
                .Tweak("open", Sturdy)
                .Elevation("flier", 15)
                .Initiative("under", "open", "flier", "hero")
                .Turn("under", 1, Step.Pass())
                .Turn("open", 1, Step.Pass())
                .Turn("under", 2, Step.Pass())
                .Turn("open", 2, Step.Pass())
                .Turn("hero", 1,
                    Step.Assert("the flier is aloft; the cover of the orc on the line", ctx =>
                    {
                        Fact(ctx, "flier.feet", ctx.Get("flier").ElevationFeet);
                        NoteCover(ctx, "under.cover", "hero", "under", true);
                        return true;
                    }),
                    Step.Attack("under"))
                .Turn("hero", 2, Step.Attack("open"));
            b = b.Expect(ui ? "The hero's turns are Ui turns" : "The hero's turns are Scripted turns", Expect.Controller("hero", ui ? "ui" : "scripted"));
            return b
                .Expect("The flier is 15 ft up", FactIs("flier.feet", 15))
                .Expect("The flier aloft gives the orc on the ground no cover (R10)", Expect.All(FactIs("under.cover", "None"), FactIs("under.cover.ac", 0)))
                .Expect("Both shots meet the same AC", AcDifference("hero", "under", "open", 0))
                .Build();
        }

        // -- rules/cb-breath-reflex-cover, -ui (CMB-238, R10) --

        /// <summary>
        /// Cover gives +2 on Reflex saves against an attack that starts on its far side, a dragon's breath among them (PHB
        /// p.151). A Scripted reserve at (2,2) raises a Wall of Force (floor to ceiling) on (13,11). A fighter 5 given the red
        /// wyrmling's breath (Scripted, the NPC turn path, or Ui) at (10,10) breathes its fire cone at an orc warrior at
        /// (13,10) in the open; an orc at (13,12), round the wall's corner, is in the cone (the line from the cone's start to
        /// its square is clear) but a line to one of its corners crosses the wall. The save d20 is 10 for both: the covered
        /// orc's Reflex bonus is 2 higher.
        /// </summary>
        private static ScenarioDef BreathReflexCover(bool ui)
        {
            string id = ui ? "rules/cb-breath-reflex-cover-ui" : "rules/cb-breath-reflex-cover";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui" : "A Scripted") + " creature's fire breath: the orc round a wall's corner gets +2 on its Reflex save (PHB p.151; R10)")
                .Tags("rules", "breath", "cover", "save", "wall", "combat-basics")
                .Covers("CMB-238", "combat basics step 10", "R10", "PHB p.151", "MM p.69", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("reserve", ActorSource.Stats(() => RulesScenarios.Fighter("Reserve", 2)), 2, 2, Control.Scripted)
                .Pc("drake", ActorSource.Stats(() => RulesScenarios.Fighter("Drake", 5)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("open", "orc_warrior", 13, 10, Control.Idle)
                .Npc("covered", "orc_warrior", 13, 12, Control.Idle)
                .Tweak("reserve", Sturdy)
                .Tweak("drake", c =>
                {
                    Sturdy(c);
                    NPCDefinition def = NPCDatabase.Get("dragon_red_wyrmling");
                    c.ConfigureBreathModes(def != null ? def.BreathModes : null);
                })
                .Tweak("open", c => { Sturdy(c); c.Stats.CharacterName = "Open Orc"; })
                .Tweak("covered", c => { Sturdy(c); c.Stats.CharacterName = "Covered Orc"; })
                .Initiative("reserve", "drake", "open", "covered")
                .Force(20, 10, GameManager.BreathWeaponSaveContext, -1)
                .Turn("reserve", 1,
                    Step.Assert("a Wall of Force rises on (13,11)", ctx => { RaiseWallOfForce(new[] { new Vector2Int(13, 11) }, 0); return true; }),
                    Step.Wait(3),
                    Step.Assert("the wall stands", ctx => WallOfForceAreaEffect.DoesCellBlockMovement(new Vector2Int(13, 11))),
                    Step.Pass())
                .Turn("drake", 1,
                    Step.Assert("the cone's aim and each orc's Reflex cover from its start", ctx =>
                    {
                        CharacterController d = ctx.Get("drake");
                        AreaAim aim = ctx.Gm.AimBreathWeapon(d, ctx.Get("open"), 0);
                        CoverOrigin origin = aim != null ? CoverOrigin.Of(aim.Volume) : null;
                        foreach (string key in new[] { "open", "covered" })
                        {
                            CharacterController t = ctx.Get(key);
                            Fact(ctx, key + ".inArea", aim != null && AoESystem.IsCreatureInArea(aim.Cells, aim.Volume, t));
                            Fact(ctx, key + ".reflexCover", origin != null && CoverRules.HasReflexCover(origin, t));
                        }
                        return aim != null;
                    }),
                    Step.MonsterAbility(ActionIds.BreathWeapon, "open"));
            b = b.Expect(ui ? "The drake's turn is a Ui turn" : "The drake's turn is a Scripted turn", Expect.Controller("drake", ui ? "ui" : "scripted"));
            return b
                .Expect("Both orcs are in the cone", Expect.All(FactIs("open.inArea", true), FactIs("covered.inArea", true)))
                .Expect("The orc round the wall's corner has cover from the cone's start; the other none (PHB p.151)", Expect.All(
                    FactIs("covered.reflexCover", true), FactIs("open.reflexCover", false)))
                .Expect("The covered orc's Reflex save bonus is 2 higher (PHB p.151)", v =>
                {
                    int Bonus(string name)
                    {
                        var r = new System.Text.RegularExpressions.Regex("--- " + name + @" ---\s*\r?\n\s*Reflex save DC \d+: d20=\d+\+(-?\d+)=");
                        foreach (TraceEvent e in v.Of("log"))
                        {
                            System.Text.RegularExpressions.Match m = r.Match(e.Str("text") ?? "");
                            if (m.Success)
                                return int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                        }
                        return int.MinValue;
                    }
                    int open = Bonus("Open Orc"), covered = Bonus("Covered Orc");
                    if (open == int.MinValue || covered == int.MinValue)
                        return ExpectResult.Fail("missing save line (open " + open + ", covered " + covered + ")");
                    return covered - open == CoverRules.ReflexSaveBonus ? ExpectResult.Pass("Reflex +" + open + " vs +" + covered)
                        : ExpectResult.Fail("Reflex +" + open + " vs +" + covered);
                })
                .Build();
        }

        // -- rules/cb-spell-cone-reflex-cover, -ui (CMB-238, R10 (4)) --

        /// <summary>
        /// The spell half of the Reflex cover chain (SaveRules.SituationalBonus -> CoverRules.OriginOf -> the open cast's
        /// AreaVolume): the layout of <see cref="BreathReflexCover"/> with a wizard 9 (Scripted, the NPC turn path, or Ui) at
        /// (10,10) casting Cone of Cold (PHB p.212, a 60-ft cone, Reflex half) at an orc warrior at (13,10) in the open; an orc
        /// at (13,12) stands round the corner of a Wall of Force on (13,11). Every d20 is 10. Both orcs are in the cone and
        /// take cold damage; the covered orc's Reflex bonus in the cast's log is 2 higher (PHB p.151).
        /// </summary>
        private static ScenarioDef SpellConeReflexCover(bool ui)
        {
            string id = ui ? "rules/cb-spell-cone-reflex-cover-ui" : "rules/cb-spell-cone-reflex-cover";
            var hp0 = new int[2]; // the orcs' hit points before the cone (set at the wizard's turn of each run)
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui" : "A Scripted") + " wizard's Cone of Cold: the orc round a wall's corner gets +2 on its Reflex save (PHB p.151; R10)")
                .Tags("rules", "spell", "cover", "save", "wall", "combat-basics")
                .Covers("CMB-238", "combat basics step 10", "R10", "PHB p.151", "PHB p.212", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("reserve", ActorSource.Stats(() => RulesScenarios.Fighter("Reserve", 2)), 2, 2, Control.Scripted)
                .Pc("wizard", ActorSource.Stats(() => Wizard("Cone Wizard", 9)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("open", "orc_warrior", 13, 10, Control.Idle)
                .Npc("covered", "orc_warrior", 13, 12, Control.Idle)
                .Tweak("reserve", Sturdy)
                .Tweak("wizard", c => { Sturdy(c); Prepare(c, 5, SpellNames.CONE_OF_COLD); })
                .Tweak("open", c => { Sturdy(c); c.Stats.CharacterName = "Open Orc"; })
                .Tweak("covered", c => { Sturdy(c); c.Stats.CharacterName = "Covered Orc"; })
                .Initiative("reserve", "wizard", "open", "covered")
                .Force(20, 10, null, -1)
                .Turn("reserve", 1,
                    Step.Assert("a Wall of Force rises on (13,11)", ctx => { RaiseWallOfForce(new[] { new Vector2Int(13, 11) }, 0); return true; }),
                    Step.Wait(3),
                    Step.Assert("the wall stands", ctx => WallOfForceAreaEffect.DoesCellBlockMovement(new Vector2Int(13, 11))),
                    Step.Pass())
                .Turn("wizard", 1,
                    Step.Assert("record each orc's hit points", ctx =>
                    {
                        hp0[0] = ctx.Get("open").Stats.CurrentHP;
                        hp0[1] = ctx.Get("covered").Stats.CurrentHP;
                        return true;
                    }),
                    Step.Cast(SpellNames.CONE_OF_COLD, "open"),
                    Step.Assert("each orc's hit points after the cone", ctx =>
                    {
                        Fact(ctx, "open.hurt", ctx.Get("open").Stats.CurrentHP < hp0[0]);
                        Fact(ctx, "covered.hurt", ctx.Get("covered").Stats.CurrentHP < hp0[1]);
                        return true;
                    }));
            b = b.Expect(ui ? "The wizard's turn is a Ui turn" : "The wizard's turn is a Scripted turn", Expect.Controller("wizard", ui ? "ui" : "scripted"));
            return b
                .Expect("Cone of Cold is cast once", Expect.Count("cast", e => e.Str("by") == "wizard" && e.Str("spell") == SpellNames.CONE_OF_COLD, 1, 1))
                .Expect("Both orcs are in the cone and take damage", Expect.All(FactIs("open.hurt", true), FactIs("covered.hurt", true)))
                .Expect("The covered orc's Reflex save bonus is 2 higher (PHB p.151; the spell's open cast gives the cone's start)", v =>
                {
                    int Bonus(string name)
                    {
                        // The area spell's block: "--- Target N: <name> ---" then "Reflex save: d20(10) + 2 = 12 vs DC 18".
                        var r = new System.Text.RegularExpressions.Regex(name + @" ---(?:(?!--- Target)[\s\S])*?Reflex save: d20\(\d+\) ([+-]) (\d+)");
                        foreach (TraceEvent e in v.Of("log"))
                        {
                            System.Text.RegularExpressions.Match m = r.Match(e.Str("text") ?? "");
                            if (m.Success)
                            {
                                int n = int.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
                                return m.Groups[1].Value == "-" ? -n : n;
                            }
                        }
                        return int.MinValue;
                    }
                    int open = Bonus("Open Orc"), covered = Bonus("Covered Orc");
                    if (open == int.MinValue || covered == int.MinValue)
                        return ExpectResult.Fail("missing save line (open " + open + ", covered " + covered + ")");
                    return covered - open == CoverRules.ReflexSaveBonus ? ExpectResult.Pass("Reflex +" + open + " vs +" + covered)
                        : ExpectResult.Fail("Reflex +" + open + " vs +" + covered);
                })
                .Build();
        }

        // -- rules/cb-goblin-skills-from-mm (step 10b, CHR-067) --

        /// <summary>
        /// A goblin (MM p.133: Hide +5, Listen +2, Move Silently +5, Spot +2; warrior 1 with Alertness, racial +4 on Move
        /// Silently) spawns with its four skills as ranks plus a typed racial bonus (NPCDefinition.SkillRanks and
        /// RacialSkillBonuses, written at spawn by NpcSkillRules): Listen +2 is 1 rank, Wis -1 and Alertness +2; Move Silently
        /// +5 is 1 rank, Dex +1, the light wooden shield's -1 and the racial +4 (a Racial bonus in the ledger, never summed by
        /// hand). A Scripted wizard 3 casts Invisibility on itself and takes a 5-foot step; at the AI goblin's turn start the
        /// shared perception check (NoticeRules.AtTurnStart) rolls d20 + 2 against the DC of 0 for a caster's words, +1 for the
        /// 15 ft. (DMG p.295), the d20 forced to 19, so only the +2 beats it by 20 and the goblin pinpoints the wizard. Before
        /// step 10b an MM creature had no skill ranks, so the goblin rolled Listen at d20 + 1 (Wis and Alertness only). AI only: the
        /// step changes no PC rule.
        /// </summary>
        private static ScenarioDef GoblinSkillsFromMm()
        {
            return Scenario.Define("rules/cb-goblin-skills-from-mm", "An AI goblin's Listen +2 and Move Silently +5 come from its MM ranks and racial bonus, and its Listen check rolls d20 + 2 (MM p.133; CHR-067)")
                .Tags("rules", "skills", "perception", "combat-basics")
                .Covers("CHR-067", "combat basics step 10b", "MM p.133", "DMG p.295", "PHB p.152")
                .MaxRounds(1)
                .Pc("wizard", ActorSource.Stats(() => Wizard("Unseen Wizard", 3)), 5, 10, Control.Scripted)
                .Npc("goblin", "goblin", 8, 10, Control.Ai)
                .Tweak("wizard", c => { Prepare(c, 2, SpellNames.INVISIBILITY); Sturdy(c); })
                .Tweak("goblin", Sturdy)
                .Initiative("wizard", "goblin")
                .Force(20, 19, null, -1)
                .Force(100, 40, null, -1)
                .Turn("wizard", 1,
                    Step.Assert("the goblin's MM skills", ctx =>
                    {
                        CharacterStats g = ctx.Get("goblin").Stats;
                        Fact(ctx, "listen", g.GetSkillBonus("Listen"));
                        Fact(ctx, "moveSilently", g.GetSkillBonus("Move Silently"));
                        Fact(ctx, "hide", g.GetSkillBonus("Hide"));
                        Fact(ctx, "spot", g.GetSkillBonus("Spot"));
                        Fact(ctx, "listenRanks", RanksOf(g, "Listen"));
                        Fact(ctx, "moveSilentlyRanks", RanksOf(g, "Move Silently"));
                        Fact(ctx, "moveSilentlyRacial", g.Bonuses.BestOfType(BonusTarget.Skill, BonusType.Racial, "Move Silently"));
                        return true;
                    }),
                    Step.Cast(SpellNames.INVISIBILITY, "wizard"),
                    Step.FiveFootStep(5, 11),
                    Step.EndTurn())
                .Expect("The goblin's Listen is +2 and Move Silently +5 (MM p.133), from 1 rank each and a +4 Racial bonus on Move Silently",
                    Expect.All(FactIs("listen", 2), FactIs("moveSilently", 5), FactIs("listenRanks", 1), FactIs("moveSilentlyRanks", 1), FactIs("moveSilentlyRacial", 4)))
                .Expect("Its Hide is +5 and Spot +2 (MM p.133)", Expect.All(FactIs("hide", 5), FactIs("spot", 2)))
                .Expect("The wizard turns invisible", Expect.Count("cast", e => e.Str("by") == "wizard" && e.Str("spell") == SpellNames.INVISIBILITY, 1, 1))
                .Expect("The goblin makes one turn-start Listen check (DMG p.295; CHR-067)", v =>
                {
                    int n = v.Of("dice").Count(e => e.Round == 1 && (e.Str("ctx") ?? "").Contains(NoticeRules.ListenDiceContext));
                    return n == 1 ? ExpectResult.Pass("one Listen roll") : ExpectResult.Fail(n + " Listen rolls in round 1, expected 1");
                })
                .Expect("The forced 19 + 2 beats by 20 the DC of 1 for the wizard's words, so the goblin pinpoints it in round 1 (19 + 1 would not)", v =>
                {
                    List<TraceEvent> lines = v.Log(@"hears something unseen at \(5, 11\)").Where(e => e.Round == 1).ToList();
                    return lines.Count == 1 ? ExpectResult.Pass("the wizard's square is pinpointed", lines[0].Seq)
                        : ExpectResult.Fail(lines.Count + " pinpoint lines in round 1, expected 1");
                })
                .Build();
        }

        // -- Step 12: standing up after a 5-foot step, first aid, the first stabilization roll (CMB-223, CMB-224, CMB-291) --

        /// <summary>The number of forced dice whose context names the dying d% roll in <paramref name="round"/>.</summary>
        private static int StabilizationRolls(TraceView v, int round)
            => v.Of("dice").Count(e => e.Round == round && (e.Str("ctx") ?? "").Contains(CharacterController.StabilizationCheckContext));

        /// <summary>
        /// CMB-223 (PHB p.143-144): the fighter "hero" (sturdy) at (10,10), an idle orc far off. In round 1 it takes a 5-foot
        /// step to (11,10), drops prone (a free action) and stands up (a move action): standing up is legal after the step,
        /// since a 5-foot step bars only movement over a distance and standing moves none. Scripted: the catalog's entries
        /// through RunAIAction; Ui: the 5-Foot Step, Drop Prone and Stand Up buttons.
        /// </summary>
        private static ScenarioDef StandAfterFiveFootStep(bool ui)
        {
            string id = ui ? "rules/cb-stand-after-five-foot-step-ui" : "rules/cb-stand-after-five-foot-step";
            return Scenario.Define(id, (ui ? "A Ui" : "A Scripted") + " fighter stands up after a 5-foot step (PHB p.143-144; CMB-223)")
                .Tags("rules", "movement", "prone", "combat-basics")
                .Covers("CMB-223", "combat basics step 12", "PHB p.143", "PHB p.144", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Step Fighter", 2)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 18, 18, Control.Idle)
                .Tweak("hero", Ready)
                .Tweak("orc", Sturdy)
                .Initiative("hero", "orc")
                .Turn("hero", 1,
                    Step.FiveFootStep(11, 10),
                    Step.DropProne(),
                    Step.Assert("prone after the step", ctx =>
                    {
                        CharacterController h = ctx.Get("hero");
                        Fact(ctx, "stepped", h.HasTakenFiveFootStep && h.GridPosition == new Vector2Int(11, 10));
                        Fact(ctx, "proneBefore", h.HasCondition(CombatConditionType.Prone));
                        Fact(ctx, "standReason", ctx.Gm.GetStandUpDisabledReason(h));
                        return true;
                    }),
                    Step.StandUp(),
                    Step.Assert("standing", ctx =>
                    {
                        CharacterController h = ctx.Get("hero");
                        Fact(ctx, "proneAfter", h.HasCondition(CombatConditionType.Prone));
                        Fact(ctx, "move", h.Actions.HasMoveAction);
                        return true;
                    }),
                    Step.EndTurn())
                .Expect(ui ? "The hero's turn is a Ui turn" : "The hero's turn takes the NPC path", Expect.Controller("hero", ui ? "ui" : "scripted"))
                .Expect("The 5-foot step and the drop are taken", Expect.All(FactIs("stepped", true), FactIs("proneBefore", true)))
                .Expect("Standing up is not refused after the 5-foot step (CMB-223)", FactIs("standReason", ""))
                .Expect("The stand-up step is done", Expect.StepStatus("hero", 1, "StandUp", 0, "done"))
                .Expect("The hero stands, its move action spent (PHB p.143)", Expect.All(FactIs("proneAfter", false), FactIs("move", false)))
                .Build();
        }

        /// <summary>
        /// CMB-224 (PHB p.75-76, p.145, Table 8-2): the fighter "medic" (sturdy) at (10,10), its dying ally "down" (a fighter at
        /// -3 hp, idle) at (11,10), an orc (sturdy, idle) at (9,10) that threatens the medic and acts first (so it is not
        /// flat-footed and can make attacks of opportunity, PHB p.137). Round 1: first aid, the Heal d20
        /// forced to 1, fails; round 2: first aid, the d20 forced to 18, succeeds and the ally is stable. Each first aid is a
        /// standard action that provokes the orc. The ally's own d% rolls are forced to 50 (no stabilization of its own), so
        /// it loses 1 hp at the end of its round-1 turn and none after it is stable. Scripted: the first-aid entry through
        /// RunAIAction; Ui: the First Aid button and Proceed on the attack-of-opportunity prompt.
        /// </summary>
        private static ScenarioDef FirstAidStabilizes(bool ui)
        {
            string id = ui ? "rules/cb-first-aid-stabilizes-ui" : "rules/cb-first-aid-stabilizes";
            Step answer = Step.AnswerAoO(AoOAnswer.Proceed);
            return Scenario.Define(id, (ui ? "A Ui" : "A Scripted") + " fighter's first aid stabilizes its dying ally on a DC 15 Heal check, a standard action that provokes (PHB p.75-76, Table 8-2; CMB-224)")
                .Tags("rules", "dying", "skills", "combat-basics")
                .Covers("CMB-224", "combat basics step 12", "PHB p.75", "PHB p.76", "PHB p.141", "PHB p.145", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("medic", ActorSource.Stats(() => RulesScenarios.Fighter("Medic", 2)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("down", ActorSource.Stats(() => RulesScenarios.Fighter("Fallen Ally", 2)), 11, 10, Control.Idle)
                .Npc("orc", "orc_warrior", 9, 10, Control.Idle)
                .Hp("down", -3)
                .Tweak("medic", Ready)
                .Tweak("orc", Sturdy)
                .Force(20, 1, GameManager.FirstAidCheckContext, 1)
                .Force(20, 18, GameManager.FirstAidCheckContext, 1)
                .Force(100, 50, CharacterController.StabilizationCheckContext, -1)
                .Initiative("orc", "medic", "down")
                .Turn("medic", 1,
                    Step.FirstAid("down"), answer,
                    Step.Assert("after the first try", ctx =>
                    {
                        Fact(ctx, "r1.state", ctx.Get("down").CurrentHPState);
                        Fact(ctx, "r1.standard", ctx.Get("medic").Actions.HasStandardAction);
                        return true;
                    }),
                    Step.EndTurn())
                .Turn("medic", 2,
                    Step.Assert("before the second try", ctx => { Fact(ctx, "r2.hp", ctx.Get("down").Stats.CurrentHP); return true; }),
                    Step.FirstAid("down"), answer,
                    Step.Assert("after the second try", ctx =>
                    {
                        Fact(ctx, "r2.state", ctx.Get("down").CurrentHPState);
                        Fact(ctx, "r2.hp.after", ctx.Get("down").Stats.CurrentHP);
                        return true;
                    }),
                    Step.EndTurn())
                .Expect(ui ? "The medic's turns are Ui turns" : "The medic's turns take the NPC path", Expect.Controller("medic", ui ? "ui" : "scripted"))
                .Expect("Round 1: the Heal check fails, the ally is still dying, and the standard action is spent (PHB p.75-76)",
                    Expect.All(FactIs("r1.state", HPState.Dying), FactIs("r1.standard", false)))
                .Expect("The failure is logged", v => v.Log("Medic gives first aid to Fallen Ally: Heal -?\\d+ vs DC 15, failure").Count == 1
                    ? ExpectResult.Pass("one failure line") : ExpectResult.Fail(v.Log("Medic gives first aid").Count + " first-aid lines"))
                .Expect("The ally lost 1 hp at the end of its round-1 turn (d% 50, PHB p.145)", FactIs("r2.hp", -4))
                .Expect("Round 2: the Heal check succeeds and the ally is stable, its hit points unchanged (PHB p.145)",
                    Expect.All(FactIs("r2.state", HPState.Stable), FactIs("r2.hp.after", -4)))
                .Expect("Each first aid provokes the orc's attack of opportunity (Table 8-2)", v =>
                {
                    List<TraceEvent> aoos = v.AoOs("orc", "medic");
                    int firstAid = aoos.Count(e => (e.Str("trigger") ?? "").StartsWith("first aid on", StringComparison.Ordinal));
                    return aoos.Count == 2 && firstAid == 2 ? ExpectResult.Pass("2 AoOs for first aid", aoos.Select(e => e.Seq).ToArray())
                        : ExpectResult.Fail(aoos.Count + " AoO(s) (" + string.Join(",", aoos.Select(e => e.Str("trigger"))) + "), expected 2 for first aid");
                })
                .Build();
        }

        /// <summary>
        /// CMB-224: the layout of rules/ai-healer-no-spell-no-approach (the goblin adept, Healer Role, every slot spent, so no
        /// castable cure) with its goblin ally 3 squares off dying (-3 hp). The adept moves beside the ally (one move action,
        /// no foe near) and gives it first aid; the Heal d20 is forced to 18, so the ally is stable. The decision trace records
        /// "move+FirstAid". The ally's own d% rolls are forced to 50.
        /// </summary>
        private static ScenarioDef FirstAidAiHealer()
        {
            return Scenario.Define("rules/cb-first-aid-ai-healer", "An AI-run goblin adept with no castable cure moves beside its dying ally and stabilizes it with first aid (PHB p.75-76; CMB-224)")
                .Tags("rules", "dying", "ai", "healer", "combat-basics")
                .Covers("CMB-224", "combat basics step 12", "PHB p.75", "PHB p.76", "PHB p.145", "AI-063")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 10, 16, Control.Idle)
                .Npc("adept", "goblin_adept", 10, 10, Control.Ai)
                .Npc("gob", "goblin_warrior", 10, 7, Control.Idle)
                .Hp("gob", -3)
                .Tweak("adept", c => { Sturdy(c); SpendAllSlotsOf(c); })
                .Tweak("hero", Sturdy)
                .Force(20, 18, GameManager.FirstAidCheckContext, 1)
                .Force(100, 50, CharacterController.StabilizationCheckContext, -1)
                .Initiative("hero", "adept", "gob")
                .Expect("The decision trace records move+FirstAid", v =>
                {
                    List<global::AiDecisionTrace.Decision> rows = global::AiDecisionTrace.Ring.Concat(global::AiDecisionTrace.OpenRecords)
                        .SelectMany(t => t.Decisions).Where(d => d.Site == "FirstAid").ToList();
                    if (rows.Count == 0)
                        return ExpectResult.Fail("no FirstAid row");
                    return rows[0].Chosen == "move+FirstAid" && rows[0].Legacy == "none"
                        ? ExpectResult.Pass(rows[0].Chosen + " [" + rows[0].Reason + "]") : ExpectResult.Fail("chose " + rows[0].Chosen + " [" + rows[0].Reason + "]");
                })
                .Expect("It casts nothing", Expect.Count("cast", e => e.Str("by") == "adept", 0, 0))
                .Expect("The first aid succeeds and the goblin is stable (PHB p.145)", v =>
                    v.Log("gives first aid to .*: Heal \\d+ vs DC 15, success").Count == 1 && v.Log("is stabilized by .*first aid").Count == 1
                        ? ExpectResult.Pass("stabilized") : ExpectResult.Fail("no successful first aid"))
                .Build();
        }

        /// <summary>
        /// CMB-224, the step 12 review's branches of the AI healer's first aid: the layout of rules/cb-first-aid-ai-healer
        /// with the dying goblin at <paramref name="gob"/>. In place (10,9): first aid where it stands ("FirstAid"). Step
        /// (10,8): a 5-foot step into touch reach, then first aid ("step+FirstAid"). Disabled (the adept at 0 hp, one action
        /// only, PHB p.145; the goblin at (10,7)): a move action would leave no standard action, so it neither moves to the
        /// goblin nor gives first aid ("none"). The Heal d20 is forced to 18; the goblin's own d% rolls to 50.
        /// </summary>
        private static ScenarioDef FirstAidAiHealerVariant(string variant, Vector2Int gob, bool disabled, string expectChosen)
        {
            string id = "rules/cb-first-aid-ai-healer-" + variant;
            bool gives = expectChosen != "none";
            return Scenario.Define(id, "An AI-run goblin adept with no castable cure and a dying ally (" + variant + "): first aid trace " + expectChosen + " (PHB p.75-76, p.145; CMB-224)")
                .Tags("rules", "dying", "ai", "healer", "combat-basics")
                .Covers("CMB-224", "combat basics step 12", "PHB p.75", "PHB p.76", "PHB p.145", "AI-063")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 10, 16, Control.Idle)
                .Npc("adept", "goblin_adept", 10, 10, Control.Ai)
                .Npc("gob", "goblin_warrior", gob.x, gob.y, Control.Idle)
                .Hp("gob", -3)
                .Tweak("adept", c =>
                {
                    SpendAllSlotsOf(c);
                    if (disabled)
                    {
                        c.Stats.CurrentHP = 0;
                        c.SyncHPStateFromCurrentHP(emitLog: false);
                    }
                    else
                        Sturdy(c);
                })
                .Tweak("hero", Sturdy)
                .Force(20, 18, GameManager.FirstAidCheckContext, 1)
                .Force(100, 50, CharacterController.StabilizationCheckContext, -1)
                .Initiative("hero", "adept", "gob")
                .Expect("The decision trace records " + expectChosen, v =>
                {
                    List<global::AiDecisionTrace.Decision> rows = global::AiDecisionTrace.Ring.Concat(global::AiDecisionTrace.OpenRecords)
                        .SelectMany(t => t.Decisions).Where(d => d.Site == "FirstAid").ToList();
                    if (rows.Count == 0)
                        return ExpectResult.Fail("no FirstAid row");
                    return rows[0].Chosen == expectChosen && rows[0].Legacy == "none"
                        ? ExpectResult.Pass(rows[0].Chosen + " [" + rows[0].Reason + "]") : ExpectResult.Fail("chose " + rows[0].Chosen + " [" + rows[0].Reason + "]");
                })
                .Expect("It casts nothing", Expect.Count("cast", e => e.Str("by") == "adept", 0, 0))
                .Expect(gives ? "The first aid succeeds and the goblin is stable (PHB p.145)" : "No first aid is given", v =>
                {
                    int given = v.Log("gives first aid to").Count;
                    int stable = v.Log("gives first aid to .*: Heal -?\\d+ vs DC 15, success").Count;
                    if (gives)
                        return given == 1 && stable == 1 && v.Log("is stabilized by .*first aid").Count == 1
                            ? ExpectResult.Pass("stabilized") : ExpectResult.Fail(given + " first aid line(s), " + stable + " success(es)");
                    return given == 0 ? ExpectResult.Pass("none given") : ExpectResult.Fail(given + " first aid line(s)");
                })
                .Build();
        }

        /// <summary>
        /// CMB-224: the fighter "medic" (sturdy) at (10,10) with two dying allies beside it, "east" at (11,10) and "west" at
        /// (9,10), both at -3 hp; an idle orc far off. It gives first aid to "west", the second patient (the Heal d20 forced to
        /// 18): "west" is stable, "east" still dying. Scripted: the first-aid entry with "west" as the target; Ui: the First
        /// Aid button opens the patient list (two adjacent dying creatures) and the harness picks "Fallen West".
        /// </summary>
        private static ScenarioDef FirstAidPatientList(bool ui)
        {
            string id = ui ? "rules/cb-first-aid-patient-list-ui" : "rules/cb-first-aid-patient-list";
            return Scenario.Define(id, (ui ? "A Ui" : "A Scripted") + " fighter with two dying allies beside it stabilizes the one it picks (PHB p.75-76; CMB-224)")
                .Tags("rules", "dying", "skills", "combat-basics")
                .Covers("CMB-224", "combat basics step 12", "PHB p.75", "PHB p.76", "PHB p.145", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("medic", ActorSource.Stats(() => RulesScenarios.Fighter("Medic", 2)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("east", ActorSource.Stats(() => RulesScenarios.Fighter("Fallen East", 2)), 11, 10, Control.Idle)
                .Pc("west", ActorSource.Stats(() => RulesScenarios.Fighter("Fallen West", 2)), 9, 10, Control.Idle)
                .Npc("orc", "orc_warrior", 18, 18, Control.Idle)
                .Hp("east", -3)
                .Hp("west", -3)
                .Tweak("medic", Ready)
                .Tweak("orc", Sturdy)
                .Force(20, 18, GameManager.FirstAidCheckContext, 1)
                .Force(100, 50, CharacterController.StabilizationCheckContext, -1)
                .Initiative("medic", "east", "west", "orc")
                .Turn("medic", 1,
                    Step.Assert("two patients", ctx => { Fact(ctx, "patients", ctx.Gm.GetFirstAidPatients(ctx.Get("medic")).Count); return true; }),
                    Step.FirstAid("west"),
                    Step.Assert("after the first aid", ctx =>
                    {
                        Fact(ctx, "west", ctx.Get("west").CurrentHPState);
                        Fact(ctx, "east", ctx.Get("east").CurrentHPState);
                        return true;
                    }),
                    Step.EndTurn())
                .Expect(ui ? "The medic's turn is a Ui turn" : "The medic's turn takes the NPC path", Expect.Controller("medic", ui ? "ui" : "scripted"))
                .Expect("Two dying creatures are adjacent", FactIs("patients", 2))
                .Expect("The first-aid step is done", Expect.StepStatus("medic", 1, "FirstAid", 0, "done"))
                .Expect("The picked patient is stable, the other still dying (PHB p.145)", Expect.All(FactIs("west", HPState.Stable), FactIs("east", HPState.Dying)))
                .Build();
        }

        /// <summary>
        /// CMB-224, the Ui twin of rules/cb-first-aid-ai-healer: a Ui fighter at (10,10) moves beside its dying ally at
        /// (10,7) and presses First Aid; the Heal d20 is forced to 18, so the ally is stable. No foe is near (no attack of
        /// opportunity).
        /// </summary>
        private static ScenarioDef FirstAidAiHealerUi()
        {
            return Scenario.Define("rules/cb-first-aid-ai-healer-ui", "A Ui fighter moves beside its dying ally and stabilizes it with first aid (PHB p.75-76; CMB-224)")
                .Tags("rules", "dying", "skills", "combat-basics")
                .Covers("CMB-224", "combat basics step 12", "PHB p.75", "PHB p.76", "PHB p.145", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("medic", ActorSource.Stats(() => RulesScenarios.Fighter("Medic", 2)), 10, 10, Control.Ui)
                .Pc("down", ActorSource.Stats(() => RulesScenarios.Fighter("Fallen Ally", 2)), 10, 7, Control.Idle)
                .Npc("orc", "orc_warrior", 18, 18, Control.Idle)
                .Hp("down", -3)
                .Tweak("medic", Ready)
                .Tweak("orc", Sturdy)
                .Force(20, 18, GameManager.FirstAidCheckContext, 1)
                .Force(100, 50, CharacterController.StabilizationCheckContext, -1)
                .Initiative("medic", "down", "orc")
                .Turn("medic", 1,
                    Step.Move(10, 8),
                    Step.FirstAid("down"),
                    Step.Assert("after the first aid", ctx => { Fact(ctx, "state", ctx.Get("down").CurrentHPState); return true; }),
                    Step.EndTurn())
                .Expect("The medic's turn is a Ui turn", Expect.Controller("medic", "ui"))
                .Expect("The first-aid step is done", Expect.StepStatus("medic", 1, "FirstAid", 0, "done"))
                .Expect("The ally is stable (PHB p.145)", FactIs("state", HPState.Stable))
                .Build();
        }

        /// <summary>
        /// CMB-291 (PHB p.145: the d% roll starts on the next turn after the fall): the fighter "hero" drops to -3 hp during
        /// its own round-1 turn (a fixture Assert, as an attack of opportunity on its own move would). The end of that turn
        /// rolls nothing; its round-2 turn is skipped (dying) and its end rolls d% (forced to 50: 1 hp lost). An idle ally
        /// and a sturdy orc keep the fight open; "watch", a Scripted ally after the hero, records its hit points.
        /// </summary>
        private static ScenarioDef DyingFirstRollNextTurn(bool ui)
        {
            string id = ui ? "rules/cb-dying-first-roll-next-turn-ui" : "rules/cb-dying-first-roll-next-turn";
            return Scenario.Define(id, (ui ? "A Ui" : "A Scripted") + " fighter that falls on its own turn makes its first stabilization roll at the end of its next turn (PHB p.145; CMB-291)")
                .Tags("rules", "dying", "combat-basics")
                .Covers("CMB-291", "combat basics step 12", "PHB p.145", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Falling Hero", 2)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("watch", ActorSource.Stats(() => RulesScenarios.Fighter("Watcher", 2)), 4, 4, Control.Scripted)
                .Npc("orc", "orc_warrior", 18, 18, Control.Idle)
                .Tweak("watch", Ready)
                .Tweak("orc", Sturdy)
                .Force(100, 50, CharacterController.StabilizationCheckContext, -1)
                .Initiative("hero", "watch", "orc")
                .Turn("hero", 1,
                    Step.Assert("the hero falls to -3 on its own turn (fixture)", ctx =>
                    {
                        ctx.Get("hero").Stats.CurrentHP = -3;
                        return ctx.Get("hero").CurrentHPState == HPState.Dying;
                    }),
                    Step.EndTurn())
                .Turn("watch", 1, Step.Assert("round 1", ctx => { Fact(ctx, "r1.hp", ctx.Get("hero").Stats.CurrentHP); return true; }), Step.EndTurn())
                .Turn("watch", 2, Step.Assert("round 2", ctx => { Fact(ctx, "r2.hp", ctx.Get("hero").Stats.CurrentHP); return true; }), Step.EndTurn())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("No stabilization roll at the end of the turn on which the hero fell (PHB p.145; CMB-291)", v =>
                    StabilizationRolls(v, 1) == 0 ? ExpectResult.Pass("no roll in round 1") : ExpectResult.Fail(StabilizationRolls(v, 1) + " roll(s) in round 1"))
                .Expect("The skipped roll is logged once", v => v.Log("Falling Hero fell this turn: its first stabilization check comes at the end of its next turn").Count == 1
                    ? ExpectResult.Pass("logged") : ExpectResult.Fail("no log line"))
                .Expect("One roll at the end of its round-2 turn", v =>
                    StabilizationRolls(v, 2) == 1 ? ExpectResult.Pass("one roll in round 2") : ExpectResult.Fail(StabilizationRolls(v, 2) + " roll(s) in round 2"))
                .Expect("Its hit points: -3 after round 1, -4 after its round-2 turn (d% 50)", Expect.All(FactIs("r1.hp", -3), FactIs("r2.hp", -4)))
                .Build();
        }

        // -- Step 13: the run (CMB-202, AI-044) --

        private static Vector2Int? SnapPos(JsonObj snap) => snap != null && snap.Get("pos") is Vector2Int p ? p : (Vector2Int?)null;

        private static bool SnapHasCond(JsonObj snap, string cond) => snap != null && snap.Get("conds") is List<string> l && l.Contains(cond);

        private static string Cell(Vector2Int p) => p.x + "," + p.y;

        /// <summary>Whether a run of <paramref name="key"/> to <paramref name="to"/> is refused by its straight line now (MovementService.FindRunPath).</summary>
        private static bool RunLineRefused(ScenarioContext ctx, string key, Vector2Int to, string factKey)
        {
            CharacterController c = ctx.Get(key);
            AoOPathResult line = ctx.Gm.FindRunPath(c, to, ctx.Gm.GetRunMoveRangeSquares(c), out string why);
            Fact(ctx, factKey, why ?? "none");
            return line == null || line.Path == null || line.Path.Count == 0;
        }

        /// <summary>
        /// rules/cb-run-straight-line(-ui) (CMB-202, R5; PHB p.144, p.148): the hero, a fighter 2 with no armor (30 ft., a run
        /// of 120 ft.), at (1,4); an idle orc at (10,4) stands in row 4, and a grease band (x 14-15, y 9-16, difficult
        /// terrain) lies across the line to (17,13). The straight line to (18,4) is refused (the orc's space is on it; a move
        /// could go round it, a run cannot), and so is the one to (17,13) (the grease). The run to (18,8) is done: 19 squares
        /// (95 ft.) along the line, more than a double move (60 ft.), its full-round action spent and the Running condition
        /// on. Scripted: the two refused runs are tried first and spend nothing. Ui: the Run button and a click on (18,8)
        /// (a refused click leaves the run mode open, so the Ui twin checks the two refusals with the click's own rule).
        /// </summary>
        private static ScenarioDef RunStraightLine(bool ui)
        {
            string id = ui ? "rules/cb-run-straight-line-ui" : "rules/cb-run-straight-line";
            var steps = new List<Step>
            {
                Step.Assert("the grease band is laid", ctx =>
                {
                    var band = new HashSet<Vector2Int>();
                    for (int x = 14; x <= 15; x++)
                        for (int y = 9; y <= 16; y++)
                            band.Add(new Vector2Int(x, y));
                    ctx.Gm.CreateGreaseArea(SquareGridUtils.GridToWorld(new Vector2Int(14, 12)), 10, 11, ctx.Get("hero"), SpellDatabase.GetSpell(SpellNames.GREASE), band);
                    return true;
                }),
                Step.Wait(3),
                Step.Assert("the band is difficult terrain, the run budget is 24 squares and the line to (18,8) costs 19", ctx =>
                {
                    CharacterController h = ctx.Get("hero");
                    int budget = ctx.Gm.GetRunMoveRangeSquares(h);
                    List<Vector2Int> line = SquareGridUtils.GetStraightLinePath(h.GridPosition, new Vector2Int(18, 8));
                    Fact(ctx, "budget", budget);
                    Fact(ctx, "double", 2 * MovementService.SingleMoveBudgetSquares(h));
                    Fact(ctx, "cost", SquareGridUtils.CalculatePathCost(h, h.GridPosition, line));
                    return ctx.Gm.IsDifficultTerrain(new Vector2Int(14, 11));
                }),
                Step.Assert("the line to (18,4) is refused: the orc stands on it", ctx => RunLineRefused(ctx, "hero", new Vector2Int(18, 4), "refusal.orc")),
                Step.Assert("the line to (17,13) is refused: the grease is on it", ctx => RunLineRefused(ctx, "hero", new Vector2Int(17, 13), "refusal.grease")),
            };
            if (!ui)
            {
                steps.Add(Step.Run(18, 4));
                steps.Add(Step.Run(17, 13));
            }
            steps.Add(Step.Run(18, 8));
            steps.Add(Step.Assert("after the run", ctx =>
            {
                CharacterController h = ctx.Get("hero");
                Fact(ctx, "pos", Cell(h.GridPosition));
                Fact(ctx, "fullRound", h.Actions.FullRoundActionUsed);
                Fact(ctx, "running", h.HasCondition(CombatConditionType.Running));
                Fact(ctx, "rounds", h.RunTracker.RoundsInARow);
                return true;
            }));

            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter" : "A Scripted fighter") + " runs four times its speed in a straight line, never around a creature or across difficult terrain (PHB p.144; CMB-202, R5)")
                .Tags("rules", "movement", "combat-basics")
                .Covers("CMB-202", "PHB p.144", "PHB p.148", "R5", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 1, 4, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 10, 4, Control.Idle)
                .Tweak("hero", c => { Ready(c); RulesScenarios.StripArmor(c); })
                .Tweak("orc", Sturdy)
                .Initiative("hero", "orc")
                .Turn("hero", 1, steps.ToArray());
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"));
            else
                b = b.Expect("The runs into the orc's row and across the grease are refused, nothing spent", Expect.All(
                    Expect.StepStatus("hero", 1, "Run(18,4)", 0, "refused"),
                    Expect.StepStatus("hero", 1, "Run(17,13)", 0, "refused")));
            return b
                .Expect("The fixtures hold (the grease is difficult terrain; both lines are refused)", Expect.AssertsPass())
                .Expect("The run budget is four times the speed: 24 squares, against 12 for a double move (PHB p.144)", Expect.All(FactIs("budget", 24), FactIs("double", 12)))
                .Expect("The run to (18,8) is done", Expect.StepStatus("hero", 1, "Run(18,8)", 0, "done"))
                .Expect("It covers 19 squares (95 ft.) in a straight line to (18,8), more than a double move", Expect.All(FactIs("cost", 19), FactIs("pos", "18,8")))
                .Expect("Its full-round action is spent, it is Running and has run one round", Expect.All(FactIs("fullRound", true), FactIs("running", true), FactIs("rounds", 1)))
                .Expect("The orc's line names the creature, the grease's the terrain", v =>
                {
                    string orc = FactOf(v, "refusal.orc") ?? "", grease = FactOf(v, "refusal.grease") ?? "";
                    return orc.Contains("creature") && grease.Contains("straight line") && grease.Contains("PHB p.144")
                        ? ExpectResult.Pass(orc + " | " + grease) : ExpectResult.Fail(orc + " | " + grease);
                })
                .Build();
        }

        /// <summary>
        /// rules/cb-run-loses-dex(-ui) (CMB-202; PHB p.144, p.99): two fighters 2 with Dex 16 (+3) and no armor, "runner" at
        /// (2,5) and "feat" (with the Run feat) at (2,13), run to (15,5) and (15,13), beside an orc each at (16,5) and
        /// (16,13). Each orc attacks its runner in round 1: the attack on the runner without the feat meets an AC 3 lower
        /// (the Running condition denies its Dexterity bonus) than the attack on the one with the feat. In round 2 the
        /// runner's turn has begun and it is no longer Running. Ui: the runner is the Ui PC (the Run button and a click).
        /// </summary>
        private static ScenarioDef RunLosesDex(bool ui)
        {
            string id = ui ? "rules/cb-run-loses-dex-ui" : "rules/cb-run-loses-dex";
            Action<CharacterController> dexFighter = c => { Ready(c); RulesScenarios.StripArmor(c); c.Stats.DEX = 16; };
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter" : "A Scripted fighter") + " that runs loses its Dexterity bonus to AC until its next turn; the Run feat keeps it (PHB p.144, p.99; CMB-202)")
                .Tags("rules", "movement", "combat-basics")
                .Covers("CMB-202", "PHB p.144", "PHB p.99", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("runner", ActorSource.Stats(() => RulesScenarios.Fighter("Runner", 2)), 2, 5, ui ? Control.Ui : Control.Scripted)
                .Pc("feat", ActorSource.Stats(() => RulesScenarios.Fighter("Sprinter", 2, "Run")), 2, 13, Control.Scripted)
                .Npc("orc1", "orc_warrior", 16, 5, Control.Scripted)
                .Npc("orc2", "orc_warrior", 16, 13, Control.Scripted)
                .Tweak("runner", dexFighter)
                .Tweak("feat", dexFighter)
                .Tweak("orc1", Sturdy)
                .Tweak("orc2", Sturdy)
                .Initiative("runner", "feat", "orc1", "orc2")
                .Turn("runner", 1, Step.Run(15, 5))
                .Turn("feat", 1, Step.Run(15, 13))
                .Turn("orc1", 1,
                    Step.Assert("the runner is Running and denied its Dexterity bonus; the feat's runner is not", ctx =>
                    {
                        CharacterController r = ctx.Get("runner"), f = ctx.Get("feat");
                        Fact(ctx, "runner.running", r.HasCondition(CombatConditionType.Running));
                        Fact(ctx, "runner.denied", r.Stats.DeniedDexToAcByCondition);
                        Fact(ctx, "feat.running", f.HasCondition(CombatConditionType.Running));
                        Fact(ctx, "feat.denied", f.Stats.DeniedDexToAcByCondition);
                        Fact(ctx, "acGap", f.Stats.ArmorClass - r.Stats.ArmorClass);
                        return true;
                    }),
                    Step.Attack("runner"))
                .Turn("orc2", 1, Step.Attack("feat"))
                .Turn("runner", 2, Step.Assert("the runner's turn has begun: no longer Running", ctx =>
                {
                    Fact(ctx, "runner.r2.running", ctx.Get("runner").HasCondition(CombatConditionType.Running));
                    return true;
                }))
                .Turn("feat", 2, Step.Pass())
                .Turn("orc1", 2, Step.Pass())
                .Turn("orc2", 2, Step.Pass());
            if (ui)
                b = b.Expect("The runner's turns are Ui turns", Expect.Controller("runner", "ui"));
            return b
                .Expect("Both runs are done", Expect.All(Expect.StepStatus("runner", 1, "Run(15,5)", 0, "done"), Expect.StepStatus("feat", 1, "Run(15,13)", 0, "done")))
                .Expect("The runner without the Run feat is Running and denied its Dexterity bonus (PHB p.144)", Expect.All(FactIs("runner.running", true), FactIs("runner.denied", true)))
                .Expect("The runner with the Run feat keeps it (PHB p.99)", Expect.All(FactIs("feat.running", false), FactIs("feat.denied", false)))
                .Expect("Its AC is 3 lower (Dex 16)", FactIs("acGap", 3))
                .Expect("The orcs' attacks meet ACs 3 apart", v =>
                {
                    TraceEvent r = FirstAttack(v, "orc1", "runner", 1), f = FirstAttack(v, "orc2", "feat", 1);
                    if (r == null || f == null) return ExpectResult.Fail("missing attack (runner " + (r != null) + ", feat " + (f != null) + ")");
                    return f.Int("ac") - r.Int("ac") == 3 ? ExpectResult.Pass("ac " + r.Int("ac") + " vs " + f.Int("ac"), r.Seq)
                        : ExpectResult.Fail("ac " + r.Int("ac") + " vs " + f.Int("ac"), r.Seq);
                })
                .Expect("The Running condition ends when the runner's next turn starts", FactIs("runner.r2.running", false))
                .Build();
        }

        /// <summary>
        /// rules/cb-frightened-runs-ai (AI-044, CMB-202; PHB p.310, p.144): the Scripted hero (a fighter 2) at (1,1) frightens
        /// the AI goblin at (4,4) (a fixture for a failed save, the hero as the source). On its turn the goblin's flight
        /// runs: four times its speed (24 squares) takes it farther than a withdraw (12 squares) can, so it runs, not
        /// withdraws, and ends more than 16 squares (a withdraw's best) from the hero, Running.
        /// </summary>
        private static ScenarioDef FrightenedRunsAi()
        {
            return Scenario.Define("rules/cb-frightened-runs-ai", "A frightened AI goblin runs at four times its speed, farther than a withdraw (PHB p.310, p.144; AI-044, CMB-202)")
                .Tags("rules", "movement", "combat-basics", "ai")
                .Covers("AI-044", "CMB-202", "PHB p.310", "PHB p.144", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 1, 1, Control.Scripted)
                .Npc("gob", "goblin", 4, 4, Control.Ai)
                .Tweak("hero", Ready)
                .Initiative("hero", "gob")
                .Turn("hero", 1, Step.Assert("the hero frightens the goblin (fixture)", ctx =>
                {
                    ctx.Gm.ApplyCondition(ctx.Get("gob"), CombatConditionType.Frightened, 3, ctx.Get("hero"), sourceCategory: "Harness");
                    return ctx.Get("gob").HasCondition(CombatConditionType.Frightened);
                }), Step.Pass())
                .Expect("The fixture frightens the goblin", Expect.AssertsPass())
                .Expect("The goblin runs from the hero (no withdraw)", v =>
                {
                    bool ran = v.Log("Goblin runs from Hero|runs from Hero, provoking").Any(e => e.Round == 1);
                    bool withdrew = v.Log("flees in terror").Any(e => e.Round == 1);
                    return ran && !withdrew ? ExpectResult.Pass("ran") : ExpectResult.Fail("run line " + ran + ", withdraw line " + withdrew);
                })
                .Expect("It ends farther than any withdraw reaches (more than 16 squares by the 5-10-5 count)", v =>
                {
                    Vector2Int? g = SnapPos(v.Final("gob")), h = SnapPos(v.Final("hero"));
                    if (g == null || h == null) return ExpectResult.Inconclusive("no positions");
                    int d = SquareGridUtils.GetDistance(g.Value, h.Value);
                    return d > 16 ? ExpectResult.Pass("distance " + d + " at " + g.Value) : ExpectResult.Fail("distance " + d + " at " + g.Value);
                })
                .Expect("It is Running (no Run feat)", v => SnapHasCond(v.Final("gob"), "Running") ? ExpectResult.Pass("Running") : ExpectResult.Fail("not Running"))
                .Expect("No attack", Expect.None("attack", e => e.Str("attacker") == "gob"))
                .Build();
        }

        /// <summary>
        /// rules/cb-frightened-runs-ui (AI-044's Ui twin; D15): the Scripted goblin at (1,1) frightens the Ui hero (a fighter
        /// 2, no armor) at (4,4). The hero can flee, so it gets the restricted menu (no forced flight), and its Run to
        /// (19,19), farther from the goblin, is done (Run is a Retreat-role entry the menu offers). No forced flight line.
        /// </summary>
        private static ScenarioDef FrightenedRunsUi()
        {
            return Scenario.Define("rules/cb-frightened-runs-ui", "A frightened Ui fighter picks Run from its flight menu (PHB p.310, p.144; D15, AI-044, CMB-202)")
                .Tags("rules", "movement", "combat-basics")
                .Covers("AI-044", "CMB-202", "PHB p.310", "D15", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Npc("gob", "goblin", 1, 1, Control.Scripted)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 4, 4, Control.Ui)
                .Tweak("hero", c => { Ready(c); RulesScenarios.StripArmor(c); })
                .Tweak("gob", Sturdy)
                .Initiative("gob", "hero")
                .Turn("gob", 1, Step.Assert("the goblin frightens the hero (fixture)", ctx =>
                {
                    ctx.Gm.ApplyCondition(ctx.Get("hero"), CombatConditionType.Frightened, 3, ctx.Get("gob"), sourceCategory: "Harness");
                    return ctx.Get("hero").HasCondition(CombatConditionType.Frightened);
                }), Step.Pass())
                .Turn("hero", 1,
                    Step.Assert("the turn is a chosen flight and the menu offers Run", ctx =>
                    {
                        CharacterController h = ctx.Get("hero");
                        TurnCompulsion c = h.CurrentTurnStart.Compulsion;
                        bool offered = ActorActionSet.AllowsNow(ctx.Gm, h, ActionIds.Run);
                        Fact(ctx, "runOffered", offered);
                        return c != null && c.ChoosesFlight && !c.Cornered && offered;
                    }),
                    Step.Run(19, 19))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The fixtures hold: a chosen flight whose menu offers Run", Expect.AssertsPass())
                .Expect("The run away is done", Expect.StepStatus("hero", 1, "Run(19,19)", 0, "done"))
                .Expect("No forced flight (no controller flee line)", v =>
                    v.Log("flees in terror|runs from").Any(e => e.Round == 1) ? ExpectResult.Fail("forced flight line") : ExpectResult.Pass("chosen flight"))
                .Expect("The hero ends at (19,19)", v =>
                {
                    Vector2Int? h = SnapPos(v.Final("hero"));
                    return h == new Vector2Int(19, 19) ? ExpectResult.Pass("at (19,19)") : ExpectResult.Fail("at " + h);
                })
                .Expect("The hero makes no attack", Expect.None("attack", e => e.Str("attacker") == "hero"))
                .Build();
        }

        /// <summary>
        /// rules/cb-flier-runs(-ui) (MM p.312, R11; CMB-202): a fighter 2 given a fly speed of 60 ft. (good; its own flight,
        /// not a fly spell, which bars running, PHB p.232) and no armor, 10 ft. up at (1,1), runs level in a straight line to
        /// (19,19): 18 diagonal squares, 27 squares (135 ft.) by the 5-10-5 count, more than a double fly move (120 ft.) and
        /// within four times its fly speed (48 squares). It ends at (19,19), still 10 ft. up, Running, its move marked a
        /// flying move. Ui: the Run button and a click.
        /// </summary>
        private static ScenarioDef FlierRuns(bool ui)
        {
            string id = ui ? "rules/cb-flier-runs-ui" : "rules/cb-flier-runs";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui flier" : "A Scripted flier") + " runs level in a straight line at four times its fly speed (MM p.312; R11, CMB-202)")
                .Tags("rules", "movement", "flight", "combat-basics")
                .Covers("CMB-202", "MM p.312", "R11", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 1, 1, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 18, 2, Control.Idle)
                .Tweak("hero", c =>
                {
                    Ready(c);
                    RulesScenarios.StripArmor(c);
                    c.Stats.FlySpeedFeet = 60;
                    c.Stats.FlyManeuverability = FlyManeuverability.Good;
                })
                .Tweak("orc", Sturdy)
                .Elevation("hero", 10)
                .Initiative("hero", "orc")
                .Turn("hero", 1,
                    Step.Assert("the flier flies by its own flight, may run, and its run budget is 48 squares", ctx =>
                    {
                        CharacterController h = ctx.Get("hero");
                        Fact(ctx, "budget", ctx.Gm.GetRunMoveRangeSquares(h));
                        Fact(ctx, "double", 2 * MovementService.SingleMoveBudgetSquares(h));
                        Fact(ctx, "cost", SquareGridUtils.CalculatePathCost(h, h.GridPosition, SquareGridUtils.GetStraightLinePath(h.GridPosition, new Vector2Int(19, 19))));
                        return AerialMovementRules.IsFlying(h) && AerialMovementRules.CanRunInCurrentMode(h) && MovementService.CanStartMovement(h, MoveKind.Run).Ok;
                    }),
                    Step.Run(19, 19),
                    Step.Assert("after the run", ctx =>
                    {
                        CharacterController h = ctx.Get("hero");
                        Fact(ctx, "pos", Cell(h.GridPosition));
                        Fact(ctx, "feet", h.ElevationFeet);
                        Fact(ctx, "running", h.HasCondition(CombatConditionType.Running));
                        return true;
                    }));
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("The fixture holds: it flies by its own flight and may run", Expect.AssertsPass())
                .Expect("Its run budget is four times its fly speed (48 squares), its double move 24", Expect.All(FactIs("budget", 48), FactIs("double", 24)))
                .Expect("The run is done", Expect.StepStatus("hero", 1, "Run(19,19)", 0, "done"))
                .Expect("It covers 27 squares (135 ft.) to (19,19), still 10 ft. up, Running", Expect.All(FactIs("cost", 27), FactIs("pos", "19,19"), FactIs("feet", 10), FactIs("running", true)))
                .Expect("The run is marked a flying move", v =>
                {
                    List<ScenarioTrace.SpecialRecord> marks = v.Specials(SpecialTrace.FlightMove, "hero");
                    return marks.Count > 0 ? ExpectResult.Pass(marks.Count + " flight-move mark(s)") : ExpectResult.Fail("no flight-move mark");
                })
                .Build();
        }

        /// <summary>
        /// rules/cb-run-refused-in-fog(-ui) (CMB-202; PHB p.144 "if you can't see where you're going", p.232 Fog Cloud;
        /// delegated RAW reading 2026-12-20): the hero, a fighter 2 with no armor, at (1,4), and the Scripted "lost" fighter
        /// at (9,9); a Fog Cloud band at x 8-9, y 1-9 (lost stands in its bottom row). The hero's line to (18,4) crosses the
        /// fog and is refused, naming it; lost's line to (9,19) leaves the fog at once but starts in it, and is refused too;
        /// the hero's line to (1,19), clear of the fog, runs 15 squares (75 ft.), more than a double move. Scripted: the
        /// refused run is tried first and spends nothing. Ui: the Run button and a click on (1,19), the refusals by the
        /// click's own rule.
        /// </summary>
        private static ScenarioDef RunRefusedInFog(bool ui)
        {
            string id = ui ? "rules/cb-run-refused-in-fog-ui" : "rules/cb-run-refused-in-fog";
            var steps = new List<Step>
            {
                Step.Assert("the fog band is laid", ctx =>
                {
                    var band = new HashSet<Vector2Int>();
                    for (int x = 8; x <= 9; x++)
                        for (int y = 1; y <= 9; y++)
                            band.Add(new Vector2Int(x, y));
                    ctx.Gm.CreateFogCloudArea(SquareGridUtils.GridToWorld(new Vector2Int(8, 5)), 10, 5, ctx.Get("hero"), band);
                    return true;
                }),
                Step.Wait(3),
                Step.Assert("the fog holds lost's square and the line, not the hero's square", ctx =>
                {
                    List<PersistentAreaEffect> zones = AreaEffectManager.Instance.GetAllAreaEffects();
                    return RunRules.IsSightObscuredAt(ctx.Get("lost"), new Vector2Int(9, 9), zones, out _)
                        && RunRules.IsSightObscuredAt(ctx.Get("hero"), new Vector2Int(8, 4), zones, out _)
                        && !RunRules.IsSightObscuredAt(ctx.Get("hero"), new Vector2Int(1, 4), zones, out _);
                }),
                Step.Assert("the line to (18,4) is refused: the fog is on it", ctx => RunLineRefused(ctx, "hero", new Vector2Int(18, 4), "refusal.across")),
                Step.Assert("lost's line to (9,19) is refused: it starts in the fog", ctx => RunLineRefused(ctx, "lost", new Vector2Int(9, 19), "refusal.inside")),
                Step.Assert("a move into the fog stays legal (the fog bars only the run)", ctx =>
                {
                    CharacterController h = ctx.Get("hero");
                    AoOPathResult path = ctx.Gm.FindPath(h, new Vector2Int(8, 4), avoidThreats: false, maxRangeOverride: MovementService.SingleMoveBudgetSquares(h),
                        allowThroughAllies: true, allowThroughEnemies: false, suppressFirstSquareAoO: false);
                    return path != null && path.Path != null && path.Path.Count > 0;
                }),
            };
            if (!ui)
                steps.Add(Step.Run(18, 4));
            steps.Add(Step.Run(1, 19));
            steps.Add(Step.Assert("after the run", ctx =>
            {
                CharacterController h = ctx.Get("hero");
                Fact(ctx, "pos", Cell(h.GridPosition));
                Fact(ctx, "running", h.HasCondition(CombatConditionType.Running));
                return true;
            }));

            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter" : "A Scripted fighter") + " cannot run across or out of a fog that hides where it is going (PHB p.144, p.232; CMB-202)")
                .Tags("rules", "movement", "combat-basics")
                .Covers("CMB-202", "PHB p.144", "PHB p.232", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 1, 4, ui ? Control.Ui : Control.Scripted)
                .Pc("lost", ActorSource.Stats(() => RulesScenarios.Fighter("Lost", 2)), 9, 9, Control.Scripted)
                .Tweak("hero", c => { Ready(c); RulesScenarios.StripArmor(c); })
                .Tweak("lost", c => { Ready(c); RulesScenarios.StripArmor(c); })
                .Initiative("hero", "lost")
                .Turn("hero", 1, steps.ToArray())
                .Turn("lost", 1, Step.Pass());
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"));
            else
                b = b.Expect("The run across the fog is refused, nothing spent", Expect.StepStatus("hero", 1, "Run(18,4)", 0, "refused"));
            return b
                .Expect("The fixtures hold (the fog lies on the line and on lost's square; a move into it stays legal; both lines are refused)", Expect.AssertsPass())
                .Expect("Both refusals name the fog and PHB p.144", v =>
                {
                    string across = FactOf(v, "refusal.across") ?? "", inside = FactOf(v, "refusal.inside") ?? "";
                    return across.Contains("Fog Cloud") && inside.Contains("Fog Cloud") && across.Contains("PHB p.144")
                        ? ExpectResult.Pass(across + " | " + inside) : ExpectResult.Fail(across + " | " + inside);
                })
                .Expect("The run clear of the fog is done", Expect.StepStatus("hero", 1, "Run(1,19)", 0, "done"))
                .Expect("It ends at (1,19), Running", Expect.All(FactIs("pos", "1,19"), FactIs("running", true)))
                .Build();
        }

        // -- Step 14: Tumble (CMB-027, CMB-204, CMB-306; PHB p.84; D3, D5, R11) --

        /// <summary>Gives <paramref name="c"/> <paramref name="ranks"/> ranks in Tumble (a trained-only Dexterity skill).</summary>
        private static void GiveTumble(CharacterController c, int ranks)
        {
            if (c.Stats.Skills.TryGetValue("Tumble", out Skill tumble) && tumble != null)
                tumble.Ranks = ranks;
            else
                c.Stats.Skills["Tumble"] = new Skill("Tumble", AbilityType.DEX, true, trainedOnly: true) { Ranks = ranks };
        }

        /// <summary>A rogue 3 with no armor and 6 ranks in Tumble (DEX 16: Tumble +9), sturdy.</summary>
        private static void TumblingRogue(CharacterController c)
        {
            Ready(c);
            RulesScenarios.StripArmor(c);
            GiveTumble(c, 6);
        }

        /// <summary>The combat-log lines whose text matches <paramref name="regex"/>, in order.</summary>
        private static List<string> LogTexts(TraceView v, string regex)
            => v.Log(regex).Select(e => e.Str("text") ?? "").ToList();

        /// <summary>
        /// rules/cb-tumble-past-two-threats(-ui) (CMB-027; PHB p.84): a rogue 3 with Tumble +9 at (5,10), an orc at (6,11)
        /// and another at (8,9), both acting first and passing (a flat-footed creature makes no attack of opportunity,
        /// PHB p.137). It tumbles at half speed (6 squares halved: 3) to (8,10): leaving (5,10) provokes from the
        /// first orc and leaving (7,10) from the second, so it makes one check for each in the order passed, DC 15 and then
        /// DC 17 (+2 for the second enemy). Its d20s are forced to 20: both succeed and neither orc makes an attack of
        /// opportunity. Scripted: Step.Tumble (the catalog's move with MoveRequest.WithTumble). Ui: the Tumble button and a
        /// click (no attack-of-opportunity prompt for a tumble).
        /// </summary>
        private static ScenarioDef TumblePastTwoThreats(bool ui)
        {
            string id = ui ? "rules/cb-tumble-past-two-threats-ui" : "rules/cb-tumble-past-two-threats";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui rogue" : "A Scripted rogue") + " tumbles at half speed past two orcs: DC 15, then DC 17, no attack of opportunity (PHB p.84; CMB-027)")
                .Tags("rules", "movement", "aoo", "combat-basics")
                .Covers("CMB-027", "PHB p.84", "D5", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("rogue", ActorSource.Stats(() => Rogue(ui ? "Hero" : "Rogue", 3)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc1", "orc_warrior", 6, 11, Control.Scripted)
                .Npc("orc2", "orc_warrior", 8, 9, Control.Scripted)
                .Tweak("rogue", TumblingRogue)
                .Tweak("orc1", Sturdy)
                .Tweak("orc2", Sturdy)
                .Force(20, 20, "Tumble past", -1)
                .Initiative("orc1", "orc2", "rogue")
                .Turn("orc1", 1, Step.Pass())
                .Turn("orc2", 1, Step.Pass())
                .Turn("rogue", 1,
                    Step.Assert("the rogue may tumble; half speed is 3 squares", ctx =>
                    {
                        CharacterController r = ctx.Get("rogue");
                        Fact(ctx, "half", TumbleRules.BudgetSquares(ctx.Gm.GetCurrentMoveRangeSquares(r), TumbleMode.HalfSpeed));
                        Fact(ctx, "mod", TumbleRules.CheckModifier(r.Stats, TumbleMode.HalfSpeed));
                        return TumbleRules.CanTumble(r);
                    }),
                    Step.Tumble(8, 10),
                    Step.Assert("after the tumble", ctx =>
                    {
                        CharacterController r = ctx.Get("rogue");
                        Fact(ctx, "pos", Cell(r.GridPosition));
                        Fact(ctx, "moveUsed", r.Actions.MoveActionUsed);
                        Fact(ctx, "tumbleCleared", r.ActiveTumble == null);
                        return true;
                    }));
            if (ui)
                b = b.Expect("The rogue's turn is a Ui turn", Expect.Controller("rogue", "ui"));
            return b
                .Expect("The fixture holds: the rogue may tumble (trained, no armor)", Expect.AssertsPass())
                .Expect("Half speed is 3 squares; Tumble +9", Expect.All(FactIs("half", 3), FactIs("mod", 9)))
                .Expect("The tumble is done", Expect.StepStatus("rogue", 1, "Tumble(8,10)", 0, "done"))
                .Expect("It ends at (8,10) with its move action spent and the tumble record cleared", Expect.All(FactIs("pos", "8,10"), FactIs("moveUsed", true), FactIs("tumbleCleared", true)))
                .Expect("One check past each orc, in the order passed: DC 15, then DC 17, both successes", v =>
                {
                    List<string> lines = LogTexts(v, "tumbles past");
                    bool ok = lines.Count == 2 && lines[0].Contains("vs DC 15") && lines[1].Contains("vs DC 17") && lines.All(l => l.Contains("success"));
                    return ok ? ExpectResult.Pass(string.Join(" | ", lines)) : ExpectResult.Fail(lines.Count + ": " + string.Join(" | ", lines));
                })
                .Expect("The tumble is announced at half speed", v => LogTexts(v, "tumbles at half speed").Count == 1 ? ExpectResult.Pass("announced") : ExpectResult.Fail("no half-speed line"))
                .Expect("No attack of opportunity", Expect.None("aoo", null))
                .Build();
        }

        /// <summary>
        /// rules/cb-tumble-fail-provokes(-ui) (CMB-027; PHB p.84): the layout of -past-two-threats; the first check's d20 is
        /// forced to 1 (Tumble 10 vs DC 15, a failure) and the second's to 20 (29 vs DC 17). The first orc makes its attack of
        /// opportunity (a failure provokes normally), the second does not, and the sturdy rogue goes on to (8,10).
        /// </summary>
        private static ScenarioDef TumbleFailProvokes(bool ui)
        {
            string id = ui ? "rules/cb-tumble-fail-provokes-ui" : "rules/cb-tumble-fail-provokes";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui rogue" : "A Scripted rogue") + "'s failed Tumble check provokes from that orc only (PHB p.84; CMB-027)")
                .Tags("rules", "movement", "aoo", "combat-basics")
                .Covers("CMB-027", "PHB p.84", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("rogue", ActorSource.Stats(() => Rogue(ui ? "Hero" : "Rogue", 3)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc1", "orc_warrior", 6, 11, Control.Scripted)
                .Npc("orc2", "orc_warrior", 8, 9, Control.Scripted)
                .Tweak("rogue", TumblingRogue)
                .Tweak("orc1", Sturdy)
                .Tweak("orc2", Sturdy)
                .Force(20, 1, "Tumble past", 1)
                .Force(20, 20, "Tumble past", 1)
                .Initiative("orc1", "orc2", "rogue")
                .Turn("orc1", 1, Step.Pass())
                .Turn("orc2", 1, Step.Pass())
                .Turn("rogue", 1,
                    Step.Tumble(8, 10),
                    Step.Assert("after the tumble", ctx =>
                    {
                        Fact(ctx, "pos", Cell(ctx.Get("rogue").GridPosition));
                        return true;
                    }));
            if (ui)
                b = b.Expect("The rogue's turn is a Ui turn", Expect.Controller("rogue", "ui"));
            return b
                .Expect("The tumble is done", Expect.StepStatus("rogue", 1, "Tumble(8,10)", 0, "done"))
                .Expect("The first check fails (10 vs DC 15), the second succeeds (29 vs DC 17)", v =>
                {
                    List<string> lines = LogTexts(v, "tumbles past");
                    bool ok = lines.Count == 2 && lines[0].Contains("Tumble 10 vs DC 15") && lines[0].Contains("failure")
                        && lines[1].Contains("Tumble 29 vs DC 17") && lines[1].Contains("success");
                    return ok ? ExpectResult.Pass(string.Join(" | ", lines)) : ExpectResult.Fail(lines.Count + ": " + string.Join(" | ", lines));
                })
                .Expect("The first orc makes its attack of opportunity", Expect.Count("aoo", e => e.Str("by") == "orc1" && e.Str("target") == "rogue", 1, 1))
                .Expect("The second orc does not", Expect.None("aoo", e => e.Str("by") == "orc2"))
                .Expect("The sturdy rogue ends at (8,10)", FactIs("pos", "8,10"))
                .Build();
        }

        /// <summary>
        /// rules/cb-tumble-through-enemy(-ui) (CMB-027; PHB p.84, R11): two rogues 3 with DEX 18 (Tumble +10), each facing a
        /// wall of three orcs one square east (each acts first and passes, so none is flat-footed) (x 6, rows 9-11 and 3-5). "rogue" at (5,10) tumbles at half speed to (7,10):
        /// no route round the wall fits 3 squares, so it goes through the middle orc's square (MovementService.FindTumblePath).
        /// Its check through that orc is DC 25 (forced 20: 30, a success), then its checks past the other two orcs, which the
        /// first square provokes from, DC 17 and DC 19 (15, +2 for each enemy already counted; successes): no attack of opportunity, and it ends at (7,10).
        /// "acrobat" (Scripted) at (5,4) tumbles to (7,4) the same way; its check through the middle orc is forced to 1 (11 vs
        /// DC 25, a failure): it stops before the square, at (5,4), and only that orc makes an attack of opportunity.
        /// </summary>
        private static ScenarioDef TumbleThroughEnemy(bool ui)
        {
            string id = ui ? "rules/cb-tumble-through-enemy-ui" : "rules/cb-tumble-through-enemy";
            Action<CharacterController> agile = c => { TumblingRogue(c); c.Stats.DEX = 18; };
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui rogue" : "A Scripted rogue") + " tumbles through an orc's square (DC 25, +2 per enemy); a failure stops short and provokes from that orc (PHB p.84; CMB-027)")
                .Tags("rules", "movement", "aoo", "combat-basics")
                .Covers("CMB-027", "PHB p.84", "R11", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("rogue", ActorSource.Stats(() => Rogue(ui ? "Hero" : "Rogue", 3)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("acrobat", ActorSource.Stats(() => Rogue("Acrobat", 3)), 5, 4, Control.Scripted)
                .Npc("orcN", "orc_warrior", 6, 9, Control.Scripted)
                .Npc("orcM", "orc_warrior", 6, 10, Control.Scripted)
                .Npc("orcS", "orc_warrior", 6, 11, Control.Scripted)
                .Npc("orc3", "orc_warrior", 6, 3, Control.Scripted)
                .Npc("orc4", "orc_warrior", 6, 4, Control.Scripted)
                .Npc("orc5", "orc_warrior", 6, 5, Control.Scripted)
                .Tweak("rogue", agile)
                .Tweak("acrobat", agile)
                .Tweak("orcN", Sturdy).Tweak("orcM", Sturdy).Tweak("orcS", Sturdy)
                .Tweak("orc3", Sturdy).Tweak("orc4", Sturdy).Tweak("orc5", Sturdy)
                .Force(20, 20, "Tumble through", 1)
                .Force(20, 1, "Tumble through", 1)
                .Force(20, 20, "Tumble past", -1)
                .Initiative("orcN", "orcM", "orcS", "orc3", "orc4", "orc5", "rogue", "acrobat")
                .Turn("orcN", 1, Step.Pass()).Turn("orcM", 1, Step.Pass()).Turn("orcS", 1, Step.Pass())
                .Turn("orc3", 1, Step.Pass()).Turn("orc4", 1, Step.Pass()).Turn("orc5", 1, Step.Pass())
                .Turn("rogue", 1,
                    Step.Tumble(7, 10),
                    Step.Assert("after the rogue's tumble", ctx =>
                    {
                        Fact(ctx, "rogue.pos", Cell(ctx.Get("rogue").GridPosition));
                        return true;
                    }))
                .Turn("acrobat", 1,
                    Step.Tumble(7, 4),
                    Step.Assert("after the acrobat's tumble", ctx =>
                    {
                        CharacterController a = ctx.Get("acrobat");
                        Fact(ctx, "acrobat.pos", Cell(a.GridPosition));
                        Fact(ctx, "acrobat.moveUsed", a.Actions.MoveActionUsed);
                        return true;
                    }));
            if (ui)
                b = b.Expect("The rogue's turn is a Ui turn", Expect.Controller("rogue", "ui"));
            return b
                .Expect("The rogue's tumble is done and ends past the orc, at (7,10)", Expect.All(Expect.StepStatus("rogue", 1, "Tumble(7,10)", 0, "done"), FactIs("rogue.pos", "7,10")))
                .Expect("The rogue's check through the orc is DC 25, its checks past the other two DC 17 and DC 19 (15 + 2 per earlier enemy), all successes", v =>
                {
                    string name = ui ? "Hero" : "Rogue";
                    List<string> lines = LogTexts(v, name + " tumbles (through|past)");
                    bool ok = lines.Count == 3 && lines[0].Contains("through") && lines[0].Contains("vs DC 25")
                        && lines[1].Contains("vs DC 17") && lines[2].Contains("vs DC 19") && lines.All(l => l.Contains("success"));
                    return ok ? ExpectResult.Pass(string.Join(" | ", lines)) : ExpectResult.Fail(lines.Count + ": " + string.Join(" | ", lines));
                })
                .Expect("No attack of opportunity on the rogue", Expect.None("aoo", e => e.Str("target") == "rogue"))
                .Expect("The acrobat's check through the orc fails (11 vs DC 25)", v =>
                {
                    List<string> lines = LogTexts(v, "Acrobat tumbles (through|past)");
                    bool ok = lines.Count == 1 && lines[0].Contains("through") && lines[0].Contains("Tumble 11 vs DC 25") && lines[0].Contains("failure");
                    return ok ? ExpectResult.Pass(lines[0]) : ExpectResult.Fail(lines.Count + ": " + string.Join(" | ", lines));
                })
                .Expect("It stops before the square, at (5,4), its move action spent", Expect.All(FactIs("acrobat.pos", "5,4"), FactIs("acrobat.moveUsed", true)))
                .Expect("Only the orc whose square it tried to enter makes an attack of opportunity", Expect.All(
                    Expect.Count("aoo", e => e.Str("by") == "orc4" && e.Str("target") == "acrobat", 1, 1),
                    Expect.Count("aoo", e => e.Str("target") == "acrobat", 1, 1)))
                .Build();
        }

        /// <summary>
        /// rules/cb-rogue-tumbles-ai (CMB-027, D3; PHB p.84): an AI rogue 3 with Tumble +9 (the Berserk profile, which prices
        /// a provoker rather than forbidding it) at (5,10), three squares from an ogre (MM p.199: Large, reach 10 ft.) whose
        /// space starts at (8,10); the ogre acts first and passes, so it is not flat-footed. A Scripted ally fighter at (6,10)
        /// stands on the straight line, so no charge is open. To attack, the rogue must step from (6,10), inside the ogre's
        /// reach, to (7,10): one provoker, DC 15, 75% at +9, and the route (2 squares) fits half its speed, so it tumbles at
        /// half speed (D3). The check is forced to 20 and the ogre makes no attack of opportunity. It ends beside the ogre.
        /// </summary>
        private static ScenarioDef RogueTumblesAi()
        {
            return Scenario.Define("rules/cb-rogue-tumbles-ai", "An AI rogue tumbles at half speed through an ogre's reach when each check is at least even (PHB p.84; D3, CMB-027)")
                .Tags("rules", "movement", "aoo", "combat-basics", "ai")
                .Covers("CMB-027", "PHB p.84", "D3", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Npc("ogre", "ogre", 8, 10, Control.Scripted)
                .Pc("rogue", ActorSource.Stats(() => Rogue("Rogue", 3)), 5, 10, Control.Ai)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 2)), 6, 10, Control.Scripted)
                .Tweak("rogue", TumblingRogue)
                .Tweak("ally", Ready)
                .Tweak("ogre", Sturdy)
                .Profile("rogue", () => DND35.AI.AIProfile.CreateRuntime<DND35.AI.Profiles.BerserkAIProfile>())
                .Force(20, 20, "Tumble past", -1)
                .Initiative("ogre", "rogue", "ally")
                .Turn("ogre", 1, Step.Pass())
                .Turn("ally", 1, Step.Pass())
                .Expect("The AI rogue tumbles at half speed", v => LogTexts(v, "Rogue tumbles at half speed").Count == 1 ? ExpectResult.Pass("half speed") : ExpectResult.Fail("no half-speed tumble"))
                .Expect("Its check past the ogre is DC 15 and succeeds", v =>
                {
                    List<string> lines = LogTexts(v, "Rogue tumbles past");
                    return lines.Count == 1 && lines[0].Contains("vs DC 15") && lines[0].Contains("success")
                        ? ExpectResult.Pass(lines[0]) : ExpectResult.Fail(lines.Count + ": " + string.Join(" | ", lines));
                })
                .Expect("The ogre makes no attack of opportunity", Expect.None("aoo", e => e.Str("by") == "ogre"))
                .Expect("The rogue ends beside the ogre", v =>
                {
                    Vector2Int? r = SnapPos(v.Final("rogue"));
                    if (r == null) return ExpectResult.Inconclusive("no position");
                    // The ogre's 2x2 space starts at (8,10): beside it is x 7 or 10, y 9 to 12, or y 9 or 12, x 7 to 10.
                    bool beside = r.Value.x >= 7 && r.Value.x <= 10 && r.Value.y >= 9 && r.Value.y <= 12
                        && !(r.Value.x >= 8 && r.Value.x <= 9 && r.Value.y >= 10 && r.Value.y <= 11);
                    return beside ? ExpectResult.Pass("at " + r.Value) : ExpectResult.Fail("at " + r.Value);
                })
                .Build();
        }

        /// <summary>
        /// rules/cb-rogue-tumbles-ui (the Ui twin of -rogue-tumbles-ai): the same layout with a Ui rogue, whose Tumble button
        /// and click on (7,10) take it through its ally's square and inside the ogre's reach at half speed: one check, DC 15
        /// (forced 20), and no attack of opportunity.
        /// </summary>
        private static ScenarioDef RogueTumblesUi()
        {
            return Scenario.Define("rules/cb-rogue-tumbles-ui", "A Ui rogue tumbles at half speed through an ogre's reach, through its ally's square (PHB p.84, p.148; D5, CMB-027)")
                .Tags("rules", "movement", "aoo", "combat-basics")
                .Covers("CMB-027", "PHB p.84", "D5", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Npc("ogre", "ogre", 8, 10, Control.Scripted)
                .Pc("rogue", ActorSource.Stats(() => Rogue("Hero", 3)), 5, 10, Control.Ui)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 2)), 6, 10, Control.Scripted)
                .Tweak("rogue", TumblingRogue)
                .Tweak("ally", Ready)
                .Tweak("ogre", Sturdy)
                .Force(20, 20, "Tumble past", -1)
                .Initiative("ogre", "rogue", "ally")
                .Turn("ogre", 1, Step.Pass())
                .Turn("rogue", 1,
                    Step.Tumble(7, 10),
                    Step.Assert("after the tumble", ctx =>
                    {
                        Fact(ctx, "pos", Cell(ctx.Get("rogue").GridPosition));
                        return true;
                    }))
                .Turn("ally", 1, Step.Pass())
                .Expect("The rogue's turn is a Ui turn", Expect.Controller("rogue", "ui"))
                .Expect("The tumble is done and ends at (7,10)", Expect.All(Expect.StepStatus("rogue", 1, "Tumble(7,10)", 0, "done"), FactIs("pos", "7,10")))
                .Expect("Its check past the ogre is DC 15 and succeeds", v =>
                {
                    List<string> lines = LogTexts(v, "Hero tumbles past");
                    return lines.Count == 1 && lines[0].Contains("vs DC 15") && lines[0].Contains("success")
                        ? ExpectResult.Pass(lines[0]) : ExpectResult.Fail(lines.Count + ": " + string.Join(" | ", lines));
                })
                .Expect("No attack of opportunity", Expect.None("aoo", null))
                .Build();
        }

        /// <summary>
        /// rules/cb-tumble-reach-then-through(-ui) (CMB-027; PHB p.84; the step 14 review): an ogre (MM p.199: Large, reach
        /// 10 ft.) whose space starts at (8,0), on the grid's north edge, acts first and passes. A rogue 3 with Tumble +9 at
        /// (5,0) tumbles at full speed (-10) to (10,0): no route round the ogre fits 6 squares, so it goes through the ogre's
        /// space (MovementService.FindTumblePath). Leaving (6,0), inside the reach, takes a check past the ogre (DC 15, forced
        /// 20: 19, a success); the step into its space then takes the check through it at DC 25, not 27: the ogre is the same
        /// enemy, never its own additional one (TumbleMove.EnemiesBefore). 19 fails: the rogue stops before the space, at
        /// (7,0), and the ogre makes one attack of opportunity.
        /// </summary>
        private static ScenarioDef TumbleReachThenThrough(bool ui)
        {
            string id = ui ? "rules/cb-tumble-reach-then-through-ui" : "rules/cb-tumble-reach-then-through";
            string name = ui ? "Hero" : "Rogue";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui rogue" : "A Scripted rogue") + " tumbles past an ogre's reach (DC 15), then through its space at DC 25, not 27 (PHB p.84; CMB-027)")
                .Tags("rules", "movement", "aoo", "combat-basics")
                .Covers("CMB-027", "PHB p.84", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Npc("ogre", "ogre", 8, 0, Control.Scripted)
                .Pc("rogue", ActorSource.Stats(() => Rogue(name, 3)), 5, 0, ui ? Control.Ui : Control.Scripted)
                .Tweak("rogue", TumblingRogue)
                .Tweak("ogre", Sturdy)
                .Force(20, 20, "Tumble", -1)
                .Initiative("ogre", "rogue")
                .Turn("ogre", 1, Step.Pass())
                .Turn("rogue", 1,
                    Step.Tumble(10, 0, accelerated: true),
                    Step.Assert("after the tumble", ctx =>
                    {
                        Fact(ctx, "pos", Cell(ctx.Get("rogue").GridPosition));
                        return true;
                    }));
            if (ui)
                b = b.Expect("The rogue's turn is a Ui turn", Expect.Controller("rogue", "ui"));
            return b
                .Expect("The tumble is announced at full speed", v => LogTexts(v, name + " tumbles at full speed").Count == 1 ? ExpectResult.Pass("accelerated") : ExpectResult.Fail("no full-speed line"))
                .Expect("A check past the ogre at DC 15 (a success), then one through its space at DC 25 (a failure)", v =>
                {
                    List<string> lines = LogTexts(v, name + " tumbles (through|past)");
                    bool ok = lines.Count == 2 && lines[0].Contains("past") && lines[0].Contains("Tumble 19 vs DC 15") && lines[0].Contains("success")
                        && lines[1].Contains("through") && lines[1].Contains("Tumble 19 vs DC 25") && lines[1].Contains("failure");
                    return ok ? ExpectResult.Pass(string.Join(" | ", lines)) : ExpectResult.Fail(lines.Count + ": " + string.Join(" | ", lines));
                })
                .Expect("It stops before the ogre's space, at (7,0)", FactIs("pos", "7,0"))
                .Expect("The ogre makes one attack of opportunity, for the failed check through it", Expect.Count("aoo", e => e.Str("by") == "ogre" && e.Str("target") == "rogue", 1, 1))
                .Build();
        }

        /// <summary>
        /// rules/cb-tumble-through-two-second-fails(-ui) (CMB-027; PHB p.84, p.148; the step 14 review): two orcs in a row on
        /// the grid's north edge, at (6,0) and (7,0), act first and pass. A rogue 3 with Tumble +9 at (5,0) tumbles at half
        /// speed (3 squares) to (8,0): only the straight line through both fits. Its check through the first orc is DC 25
        /// (forced 20: 29, a success) and it steps into that orc's square; its check through the second is DC 27 (forced 1:
        /// 10, a failure), which stops it in the first orc's square and draws the second orc's attack of opportunity. A
        /// creature cannot end its movement in another's square (PHB p.148): it is put back in the last legal square it held,
        /// (5,0) (GameManager.EndMoveInLegalSpace), so no two creatures share a square.
        /// </summary>
        private static ScenarioDef TumbleThroughTwoSecondFails(bool ui)
        {
            string id = ui ? "rules/cb-tumble-through-two-second-fails-ui" : "rules/cb-tumble-through-two-second-fails";
            string name = ui ? "Hero" : "Rogue";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui rogue" : "A Scripted rogue") + " tumbles through one orc, fails through the second and is put back in its last legal square (PHB p.84, p.148; CMB-027)")
                .Tags("rules", "movement", "aoo", "combat-basics")
                .Covers("CMB-027", "PHB p.84", "PHB p.148", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("rogue", ActorSource.Stats(() => Rogue(name, 3)), 5, 0, ui ? Control.Ui : Control.Scripted)
                .Npc("orc1", "orc_warrior", 6, 0, Control.Scripted)
                .Npc("orc2", "orc_warrior", 7, 0, Control.Scripted)
                .Tweak("rogue", TumblingRogue)
                .Tweak("orc1", Sturdy)
                .Tweak("orc2", Sturdy)
                .Force(20, 20, "Tumble through", 1)
                .Force(20, 1, "Tumble through", 1)
                .Force(20, 20, "Tumble past", -1)
                .Initiative("orc1", "orc2", "rogue")
                .Turn("orc1", 1, Step.Pass())
                .Turn("orc2", 1, Step.Pass())
                .Turn("rogue", 1,
                    Step.Tumble(8, 0),
                    Step.Assert("after the tumble", ctx =>
                    {
                        CharacterController r = ctx.Get("rogue");
                        Fact(ctx, "pos", Cell(r.GridPosition));
                        int sharing = 0;
                        SquareCell cell = ctx.Gm.Grid.GetCell(r.GridPosition);
                        if (cell != null)
                            foreach (CharacterController o in cell.Occupants)
                                if (o != null && o != r && !o.IsDead)
                                    sharing++;
                        Fact(ctx, "sharing", sharing);
                        Fact(ctx, "tumbleCleared", r.ActiveTumble == null);
                        return true;
                    }));
            if (ui)
                b = b.Expect("The rogue's turn is a Ui turn", Expect.Controller("rogue", "ui"));
            return b
                .Expect("Through the first orc at DC 25 (a success), through the second at DC 27 (a failure)", v =>
                {
                    List<string> lines = LogTexts(v, name + " tumbles through");
                    bool ok = lines.Count == 2 && lines[0].Contains("Tumble 29 vs DC 25") && lines[0].Contains("success")
                        && lines[1].Contains("Tumble 10 vs DC 27") && lines[1].Contains("failure");
                    return ok ? ExpectResult.Pass(string.Join(" | ", lines)) : ExpectResult.Fail(lines.Count + ": " + string.Join(" | ", lines));
                })
                .Expect("Only the second orc makes an attack of opportunity", Expect.All(
                    Expect.Count("aoo", e => e.Str("by") == "orc2" && e.Str("target") == "rogue", 1, 1),
                    Expect.None("aoo", e => e.Str("by") == "orc1")))
                .Expect("It is put back at (5,0), sharing no square, the tumble record cleared", Expect.All(FactIs("pos", "5,0"), FactIs("sharing", 0), FactIs("tumbleCleared", true)))
                .Expect("The log says it is put back (PHB p.148)", v => LogTexts(v, name + " cannot end its movement in another creature's space").Count == 1 ? ExpectResult.Pass("put back") : ExpectResult.Fail("no put-back line"))
                .Build();
        }

        /// <summary>
        /// rules/cb-tumble-cube-blocks (CMB-027; PHB p.148, Designated Exceptions; the step 14 review): a gelatinous cube
        /// (MM p.201: Large, it fills its squares) whose space starts at (6,0), on the grid's north edge, acts first and
        /// passes. A Scripted rogue 3 with Tumble +9 at (5,0) tries to tumble at half speed (3 squares) to (8,0): the only
        /// route that fits goes through the cube, which no creature can be moved past even with Tumble
        /// (TumbleRules.CannotBeTumbledThrough; MovementService.FindTumblePath refuses the route). It never enters the cube's
        /// space and makes no check through it. The PC's click uses the same route search (FindTumblePath).
        /// </summary>
        private static ScenarioDef TumbleCubeBlocks()
        {
            return Scenario.Define("rules/cb-tumble-cube-blocks", "A rogue cannot tumble through a gelatinous cube, which fills its squares (PHB p.148; CMB-027)")
                .Tags("rules", "movement", "aoo", "combat-basics")
                .Covers("CMB-027", "PHB p.148")
                .MaxRounds(1)
                .Npc("cube", "gelatinous_cube", 6, 0, Control.Scripted)
                .Pc("rogue", ActorSource.Stats(() => Rogue("Rogue", 3)), 5, 0, Control.Scripted)
                .Tweak("rogue", TumblingRogue)
                .Tweak("cube", Sturdy)
                .Force(20, 20, "Tumble", -1)
                .Initiative("cube", "rogue")
                .Turn("cube", 1, Step.Pass())
                .Turn("rogue", 1,
                    Step.Assert("the cube fills its space", ctx => TumbleRules.CannotBeTumbledThrough(ctx.Get("cube"))),
                    Step.Tumble(8, 0),
                    Step.Assert("after the attempt", ctx =>
                    {
                        Vector2Int p = ctx.Get("rogue").GridPosition;
                        Fact(ctx, "pos", Cell(p));
                        Fact(ctx, "inCube", p.x >= 6 && p.x <= 7 && p.y >= 0 && p.y <= 1);
                        return true;
                    }))
                .Expect("The fixture holds: the cube fills its space", Expect.AssertsPass())
                .Expect("The rogue never ends in the cube's space", FactIs("inCube", false))
                .Expect("No check through the cube", v => LogTexts(v, "tumbles through").Count == 0 ? ExpectResult.Pass("none") : ExpectResult.Fail(string.Join(" | ", LogTexts(v, "tumbles through"))))
                .Expect("The rogue does not reach (8,0)", v => FactIs("pos", "8,0")(v).IsPass ? ExpectResult.Fail("it reached (8,0)") : ExpectResult.Pass("short"))
                .Build();
        }

        /// <summary>
        /// rules/cb-tumble-softens-fall(-ui) (CMB-306; PHB p.84, DMG p.303): a rogue 3 with Tumble +9 and a fighter 2 with no
        /// Tumble ranks, both sturdy, are lifted 20 ft. (a fixture: neither can fly) and the combat-end check drops them
        /// (FallingRules.ResolveAll). The rogue's DC 15 check (forced 20) treats its fall as 10 ft. (1d6), the fighter takes
        /// the whole 20 ft. (2d6); the falling dice are forced to 6, so 6 and 12. Ui: the rogue is the Ui PC (the check is an
        /// automatic reaction; nothing to press).
        /// </summary>
        private static ScenarioDef TumbleSoftensFall(bool ui)
        {
            string id = ui ? "rules/cb-tumble-softens-fall-ui" : "rules/cb-tumble-softens-fall";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui rogue" : "A Scripted rogue") + "'s DC 15 Tumble check treats a 20-ft. fall as 10 ft.; an untrained fighter takes it all (PHB p.84; CMB-306)")
                .Tags("rules", "falling", "combat-basics")
                .Covers("CMB-306", "PHB p.84", "DMG p.303", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("rogue", ActorSource.Stats(() => Rogue(ui ? "Hero" : "Rogue", 3)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("fighter", ActorSource.Stats(() => RulesScenarios.Fighter("Faller", 2)), 9, 10, Control.Scripted)
                .Npc("orc", "orc_warrior", 16, 16, Control.Idle)
                .Tweak("rogue", TumblingRogue)
                .Tweak("fighter", Ready)
                .Tweak("orc", Sturdy)
                .Force(20, 20, "Tumble to soften", -1)
                .Force(6, 6, FallingRules.FallDiceContext, -1)
                .Initiative("rogue", "fighter", "orc")
                .Turn("rogue", 1,
                    Step.Assert("both are lifted 20 ft. and fall at the combat-end check", ctx =>
                    {
                        CharacterController r = ctx.Get("rogue"), f = ctx.Get("fighter");
                        int rHp = r.Stats.CurrentHP, fHp = f.Stats.CurrentHP;
                        r.SetElevation(20, "fixture");
                        f.SetElevation(20, "fixture");
                        ctx.Gm.EvaluateCombatEnd("cb-tumble-softens-fall fixture");
                        Fact(ctx, "rogue.lost", rHp - r.Stats.CurrentHP);
                        Fact(ctx, "fighter.lost", fHp - f.Stats.CurrentHP);
                        Fact(ctx, "rogue.feet", r.ElevationFeet);
                        Fact(ctx, "fighter.feet", f.ElevationFeet);
                        return TumbleRules.CanTumble(r) && !TumbleRules.CanTumble(f);
                    }),
                    Step.Pass())
                .Turn("fighter", 1, Step.Pass());
            if (ui)
                b = b.Expect("The rogue's turn is a Ui turn", Expect.Controller("rogue", "ui"));
            return b
                .Expect("The fixture holds: the rogue may tumble, the fighter may not", Expect.AssertsPass())
                .Expect("Both land", Expect.All(FactIs("rogue.feet", 0), FactIs("fighter.feet", 0)))
                .Expect("The rogue makes one check to soften the fall and succeeds", v =>
                {
                    List<string> lines = LogTexts(v, "tumbles to soften the fall");
                    return lines.Count == 1 && lines[0].Contains("vs DC 15") && lines[0].Contains("success")
                        ? ExpectResult.Pass(lines[0]) : ExpectResult.Fail(lines.Count + ": " + string.Join(" | ", lines));
                })
                .Expect("The rogue takes 1d6 (6), the fighter 2d6 (12)", Expect.All(FactIs("rogue.lost", 6), FactIs("fighter.lost", 12)))
                .Build();
        }

        /// <summary>
        /// rules/cb-flier-tumbles-no-surface(-ui) (CMB-027, R11; PHB p.84): grease (PHB p.237) on x 6, rows 3-5 and 13-15 (a band no route round can skip). A
        /// rogue 3 with Tumble +9 on the ground at (5,4), a passing orc at (5,5) (the orcs act first, so neither is flat-footed);
        /// it tumbles to (7,4) (3 squares with the greased one, difficult terrain, within half speed) and its check past the orc,
        /// tumbling into the greased (6,4), is DC 20 (+5, severely slippery). A second rogue given a fly speed of 60 ft.
        /// (good), 5 ft. up at (5,14), an orc also flying 5 ft. up at (5,15); it tumbles level to (7,14) over the grease
        /// and its check is DC 15 (no surface off the ground, R11). The checks and the Balance check are forced to 20.
        /// Ui: the flier is the Ui PC (the Tumble button and a click at its own height).
        /// </summary>
        private static ScenarioDef FlierTumblesNoSurface(bool ui)
        {
            string id = ui ? "rules/cb-flier-tumbles-no-surface-ui" : "rules/cb-flier-tumbles-no-surface";
            Action<CharacterController> flyGood = c =>
            {
                c.Stats.FlySpeedFeet = 60;
                c.Stats.FlyManeuverability = FlyManeuverability.Good;
            };
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui flier" : "A Scripted flier") + " tumbles over grease with no surface modifier; a walker tumbling into it takes +5 (PHB p.84; R11, CMB-027)")
                .Tags("rules", "movement", "aoo", "flight", "combat-basics")
                .Covers("CMB-027", "PHB p.84", "PHB p.237", "R11", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("walker", ActorSource.Stats(() => Rogue("Walker", 3)), 5, 4, Control.Scripted)
                .Pc("flier", ActorSource.Stats(() => Rogue(ui ? "Hero" : "Flier", 3)), 5, 14, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 5, 5, Control.Scripted)
                .Npc("skyorc", "orc_warrior", 5, 15, Control.Scripted)
                .Tweak("walker", TumblingRogue)
                .Tweak("flier", c => { TumblingRogue(c); flyGood(c); })
                .Tweak("orc", Sturdy)
                .Tweak("skyorc", c => { Ready(c); flyGood(c); })
                .Elevation("flier", 5)
                .Elevation("skyorc", 5)
                .Force(20, 20, "Tumble past", -1)
                .Force(20, 20, GreaseAreaEffect.BalanceDiceContext, -1)
                .Initiative("orc", "skyorc", "walker", "flier")
                .Turn("orc", 1, Step.Pass())
                .Turn("skyorc", 1, Step.Pass())
                .Turn("walker", 1,
                    Step.Assert("the grease is laid under both routes", ctx =>
                    {
                        var band = new HashSet<Vector2Int> { new Vector2Int(6, 3), new Vector2Int(6, 4), new Vector2Int(6, 5) };
                        ctx.Gm.CreateGreaseArea(SquareGridUtils.GridToWorld(new Vector2Int(6, 4)), 10, 11, ctx.Get("walker"), SpellDatabase.GetSpell(SpellNames.GREASE), band);
                        var high = new HashSet<Vector2Int> { new Vector2Int(6, 13), new Vector2Int(6, 14), new Vector2Int(6, 15) };
                        ctx.Gm.CreateGreaseArea(SquareGridUtils.GridToWorld(new Vector2Int(6, 14)), 10, 11, ctx.Get("walker"), SpellDatabase.GetSpell(SpellNames.GREASE), high);
                        return true;
                    }),
                    Step.Wait(3),
                    Step.Assert("the walker's square ahead is severely slippery for it; the flier's is no surface", ctx =>
                    {
                        Fact(ctx, "walker.surface", TumbleRules.SurfaceModifier(ctx.Get("walker"), new Vector2Int(6, 4), 0, out _));
                        CharacterController f = ctx.Get("flier");
                        Fact(ctx, "flier.surface", TumbleRules.SurfaceModifier(f, new Vector2Int(6, 14), f.ElevationFeet, out _));
                        Fact(ctx, "flier.feet", f.ElevationFeet);
                        return AerialMovementRules.IsFlying(f);
                    }),
                    Step.Tumble(7, 4),
                    Step.Assert("after the walker's tumble", ctx =>
                    {
                        Fact(ctx, "walker.pos", Cell(ctx.Get("walker").GridPosition));
                        return true;
                    }))
                .Turn("flier", 1,
                    Step.Tumble(7, 14),
                    Step.Assert("after the flier's tumble", ctx =>
                    {
                        CharacterController f = ctx.Get("flier");
                        Fact(ctx, "flier.pos", Cell(f.GridPosition));
                        Fact(ctx, "flier.after", f.ElevationFeet);
                        return true;
                    }));
            if (ui)
                b = b.Expect("The flier's turn is a Ui turn", Expect.Controller("flier", "ui"));
            return b
                .Expect("The fixtures hold (grease laid; the flier is flying)", Expect.AssertsPass())
                .Expect("Grease is +5 for the walker on the ground and nothing for the flier 5 ft. up (R11)", Expect.All(FactIs("walker.surface", 5), FactIs("flier.surface", 0), FactIs("flier.feet", 5)))
                .Expect("Both tumbles are done", Expect.All(Expect.StepStatus("walker", 1, "Tumble(7,4)", 0, "done"), Expect.StepStatus("flier", 1, "Tumble(7,14)", 0, "done")))
                .Expect("The walker's check is DC 20 (grease), the flier's DC 15", v =>
                {
                    List<string> w = LogTexts(v, "Walker tumbles past"), f = LogTexts(v, (ui ? "Hero" : "Flier") + " tumbles past");
                    bool ok = w.Count == 1 && w[0].Contains("vs DC 20") && w[0].Contains("grease") && f.Count == 1 && f[0].Contains("vs DC 15") && !f[0].Contains("grease");
                    return ok ? ExpectResult.Pass(w[0] + " | " + f[0]) : ExpectResult.Fail(string.Join(" | ", w) + " || " + string.Join(" | ", f));
                })
                .Expect("No attack of opportunity", Expect.None("aoo", null))
                .Expect("The walker ends at (7,4); the flier at (7,14), still 5 ft. up", Expect.All(FactIs("walker.pos", "7,4"), FactIs("flier.pos", "7,14"), FactIs("flier.after", 5)))
                .Build();
        }

        // -- Step 15: delay (CMB-029, D2, R3; PHB p.160) --

        /// <summary>
        /// The turn starts of the fight in order, "r{round}:{actor}", with "*" for a delayed turn taken in a later round
        /// (TurnStartedEvent.DelayedTurn) and "+" for a delayed turn resumed in the round of the delay.
        /// </summary>
        private static string TurnSequence(TraceView v)
            => string.Join(" ", v.Of("turn_start").Select(e => "r" + e.Round + ":" + e.Str("actor") + (e.Bool("resumed") ? "+" : e.Bool("delayed") ? "*" : "")));

        private static Func<TraceView, ExpectResult> TurnsAre(string want)
            => v =>
            {
                string got = TurnSequence(v);
                return got == want ? ExpectResult.Pass(got) : ExpectResult.Fail(got + ", expected " + want);
            };

        /// <summary>Records <paramref name="key"/>'s initiative entry (d20 and count) under <paramref name="tag"/>.</summary>
        private static bool NoteInitiative(ScenarioContext ctx, string key, string tag)
        {
            TurnService.InitiativeEntry e = ctx.Gm.TurnOrder != null ? ctx.Gm.TurnOrder.GetInitiative(ctx.Get(key)) : null;
            Fact(ctx, key + "." + tag + ".roll", e != null ? e.Roll : -1);
            Fact(ctx, key + "." + tag + ".total", e != null ? e.Total : -1);
            return e != null;
        }

        /// <summary>
        /// rules/cb-delay-after-ally(-ui) (combat basics step 15, CMB-029, D2; PHB p.160): initiative hero, orc, ally. The
        /// hero (a fighter beside an idle orc) delays on its round-1 turn to act after its ally ("ally", Scripted, later in
        /// the order). Its delayed turn comes right after the ally's, in round 1 (a resumed turn: no second turn start), with
        /// its actions unspent: it attacks the orc. Its d20 is kept and its count becomes the ally's (PHB p.160: the new
        /// initiative result is the count it acted on); round 2 runs orc, ally, hero. Scripted: Step.Delay through the catalog
        /// entry. Ui: the Delay button, then "Act after Ally" in its list.
        /// </summary>
        private static ScenarioDef DelayAfterAlly(bool ui)
        {
            string id = ui ? "rules/cb-delay-after-ally-ui" : "rules/cb-delay-after-ally";
            return Scenario.Define(id, (ui ? "A Ui" : "A Scripted") + " fighter delays to act after its ally: it acts right after the ally this round and keeps that count (PHB p.160; CMB-029)")
                .Tags("rules", "delay", "combat-basics")
                .Covers("CMB-029", "combat basics step 15", "D2", "PHB p.160", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 2)), 4, 4, Control.Scripted)
                .Npc("orc", "orc_warrior", 11, 10, Control.Idle)
                .Tweak("hero", Ready)
                .Tweak("ally", Ready)
                .Tweak("orc", Sturdy)
                .Initiative("hero", "orc", "ally")
                .Turn("hero", 1,
                    Step.Assert("before the delay", ctx => NoteInitiative(ctx, "hero", "before") && NoteInitiative(ctx, "ally", "before")),
                    Step.Delay("ally"),
                    Step.Assert("on the delayed turn", ctx =>
                    {
                        Fact(ctx, "delayed.round", ctx.Gm.CurrentRound);
                        Fact(ctx, "delayed.standard", ctx.Get("hero").Actions.StandardActionUsed);
                        return NoteInitiative(ctx, "hero", "after");
                    }),
                    Step.Attack("orc"),
                    Step.EndTurn())
                .Turn("ally", 1, Step.Assert("the ally acts", ctx => { Fact(ctx, "ally.delaying.hero", ctx.Gm.IsDelaying(ctx.Get("hero"))); return true; }), Step.EndTurn())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The delay step is done", Expect.StepStatus("hero", 1, "Delay", 0, "done"))
                .Expect("Turns: hero, orc, ally, the hero's resumed turn; round 2 orc, ally, hero (PHB p.160)",
                    TurnsAre("r1:hero r1:orc r1:ally r1:hero+ r2:orc r2:ally r2:hero"))
                .Expect("The hero is still delaying on the ally's turn", FactIs("ally.delaying.hero", true))
                .Expect("The delayed turn is in round 1, its standard action unspent", Expect.All(FactIs("delayed.round", 1), FactIs("delayed.standard", false)))
                .Expect("The hero attacks on its delayed turn", Expect.StepStatus("hero", 1, "Attack", 0, "done"))
                .Expect("The hero keeps its d20 and takes the ally's count (PHB p.160)", v =>
                {
                    int rollBefore = FactInt(v, "hero.before.roll"), rollAfter = FactInt(v, "hero.after.roll");
                    int total = FactInt(v, "hero.after.total"), allyTotal = FactInt(v, "ally.before.total");
                    string text = "d20 " + rollBefore + " -> " + rollAfter + ", count " + total + " (ally " + allyTotal + ")";
                    return rollBefore == rollAfter && total == allyTotal ? ExpectResult.Pass(text) : ExpectResult.Fail(text);
                })
                .Build();
        }

        /// <summary>
        /// rules/cb-delay-into-next-round(-ui) (CMB-029; PHB p.160): initiative watch, ally, hero, orc. The hero delays to act
        /// after "watch", which already acted: it takes no further turn in round 1. In round 2 its delayed turn (a full turn
        /// start, marked delayed) comes right after watch's and before the ally's: it now acts before the ally, and its count
        /// is watch's (the scenario's forced order sets the order, not the d20 totals, so the totals are not compared with the
        /// ally's). The steps after the delay run on that turn.
        /// </summary>
        private static ScenarioDef DelayIntoNextRound(bool ui)
        {
            string id = ui ? "rules/cb-delay-into-next-round-ui" : "rules/cb-delay-into-next-round";
            return Scenario.Define(id, (ui ? "A Ui" : "A Scripted") + " fighter delays past the creatures that acted: its delayed turn is next round, at a higher count (PHB p.160; CMB-029)")
                .Tags("rules", "delay", "combat-basics")
                .Covers("CMB-029", "combat basics step 15", "D2", "PHB p.160", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("watch", ActorSource.Stats(() => RulesScenarios.Fighter("Watcher", 2)), 4, 4, Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 2)), 4, 8, Control.Scripted)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 16, 10, Control.Idle)
                .Tweak("watch", Ready)
                .Tweak("ally", Ready)
                .Tweak("hero", Ready)
                .Tweak("orc", Sturdy)
                .Initiative("watch", "ally", "hero", "orc")
                .Turn("hero", 1,
                    Step.Delay("watch"),
                    Step.Assert("on the delayed turn", ctx =>
                    {
                        Fact(ctx, "delayed.round", ctx.Gm.CurrentRound);
                        Fact(ctx, "delayed.flag", ctx.Gm.CurrentTurnIsDelayed);
                        NoteInitiative(ctx, "ally", "now");
                        NoteInitiative(ctx, "watch", "now");
                        return NoteInitiative(ctx, "hero", "now");
                    }),
                    Step.EndTurn())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The delay step is done", Expect.StepStatus("hero", 1, "Delay", 0, "done"))
                .Expect("Turns: round 1 watch, ally, hero, orc; round 2 watch, the hero's delayed turn, ally, orc (PHB p.160)",
                    TurnsAre("r1:watch r1:ally r1:hero r1:orc r2:watch r2:hero* r2:ally r2:orc"))
                .Expect("The delayed turn is round 2's, marked delayed", Expect.All(FactIs("delayed.round", 2), FactIs("delayed.flag", true)))
                .Expect("The hero keeps its d20 and its count is now watch's (the count it acts on; the forced order sets the order, not the totals)", v =>
                {
                    int hero = FactInt(v, "hero.now.total"), watch = FactInt(v, "watch.now.total"), ally = FactInt(v, "ally.now.total");
                    string text = "hero " + hero + ", watch " + watch + ", ally " + ally;
                    return hero == watch ? ExpectResult.Pass(text) : ExpectResult.Fail(text);
                })
                .Build();
        }

        /// <summary>
        /// rules/cb-delay-lost-at-own-count(-ui) (CMB-029; PHB p.160): initiative hero, orc, ally. The hero delays "until its
        /// next turn" (Step.Delay(null); the Ui list's last option): no creature's turn lets it act, so in round 2 its own
        /// count comes up first, the delayed action is lost (logged) and it takes its regular turn (its round-2 script) at
        /// its old count, not a delayed one.
        /// </summary>
        private static ScenarioDef DelayLostAtOwnCount(bool ui)
        {
            string id = ui ? "rules/cb-delay-lost-at-own-count-ui" : "rules/cb-delay-lost-at-own-count";
            return Scenario.Define(id, (ui ? "A Ui" : "A Scripted") + " fighter that delays until its own next count loses the delayed action there (PHB p.160; CMB-029)")
                .Tags("rules", "delay", "combat-basics")
                .Covers("CMB-029", "combat basics step 15", "D2", "PHB p.160", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 2)), 4, 4, Control.Scripted)
                .Npc("orc", "orc_warrior", 11, 10, Control.Idle)
                .Tweak("hero", Ready)
                .Tweak("ally", Ready)
                .Tweak("orc", Sturdy)
                .Initiative("hero", "orc", "ally")
                .Turn("hero", 1,
                    Step.Assert("before the delay", ctx => NoteInitiative(ctx, "hero", "before")),
                    Step.Delay(null))
                .Turn("hero", 2,
                    Step.Assert("the regular turn", ctx =>
                    {
                        Fact(ctx, "r2.delayed", ctx.Gm.CurrentTurnIsDelayed);
                        Fact(ctx, "r2.delaying", ctx.Gm.IsDelaying(ctx.Get("hero")));
                        return NoteInitiative(ctx, "hero", "after");
                    }),
                    Step.Attack("orc"),
                    Step.EndTurn())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The delay step is done", Expect.StepStatus("hero", 1, "Delay", 0, "done"))
                .Expect("Turns: hero, orc, ally in both rounds; no delayed turn (PHB p.160)", TurnsAre("r1:hero r1:orc r1:ally r2:hero r2:orc r2:ally"))
                .Expect("The lost delay is logged once", v => v.Log("its delayed action is lost").Count == 1
                    ? ExpectResult.Pass("logged") : ExpectResult.Fail(v.Log("its delayed action is lost").Count + " log line(s)"))
                .Expect("Its round-2 turn is its regular turn, the delay gone", Expect.All(FactIs("r2.delayed", false), FactIs("r2.delaying", false)))
                .Expect("It attacks on that turn", Expect.StepStatus("hero", 2, "Attack", 0, "done"))
                .Expect("Its count is unchanged", v => FactInt(v, "hero.before.total") == FactInt(v, "hero.after.total")
                    ? ExpectResult.Pass("count " + FactInt(v, "hero.after.total")) : ExpectResult.Fail(FactInt(v, "hero.before.total") + " -> " + FactInt(v, "hero.after.total")))
                .Build();
        }

        /// <summary>
        /// rules/cb-delay-ongoing-damage-moves(-ui) (CMB-029, R3; PHB p.160, p.253): initiative watch, hero, orc. Watch puts
        /// Melf's Acid Arrow (3 rounds of 2d4) on the hero; at the hero's round-1 turn start the acid burns, then the hero
        /// delays to act after the orc. Its delayed turn resumes the turn: the acid does not burn again. In round 2 its turn
        /// starts at its new count, after the orc's turn, and the acid burns there: an own turn-start event moves with the
        /// delayer (R3). Hit points are recorded on each turn.
        /// </summary>
        private static ScenarioDef DelayOngoingDamageMoves(bool ui)
        {
            string id = ui ? "rules/cb-delay-ongoing-damage-moves-ui" : "rules/cb-delay-ongoing-damage-moves";
            return Scenario.Define(id, (ui ? "A Ui" : "A Scripted") + " fighter's ongoing acid damage moves with its delayed count and is not dealt twice in the round (PHB p.160; CMB-029, R3)")
                .Tags("rules", "delay", "combat-basics")
                .Covers("CMB-029", "combat basics step 15", "R3", "PHB p.160", "PHB p.253", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("watch", ActorSource.Stats(() => RulesScenarios.Fighter("Watcher", 2)), 4, 4, Control.Scripted)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 16, 10, Control.Idle)
                .Tweak("watch", Ready)
                .Tweak("hero", Ready)
                .Tweak("orc", Sturdy)
                .Initiative("watch", "hero", "orc")
                .Turn("watch", 1,
                    Step.Assert("Melf's Acid Arrow (3 rounds) on the hero", ctx =>
                    {
                        CharacterController hero = ctx.Get("hero");
                        hero.ApplyMelfsAcidArrowEffect(3, ctx.Get("watch"));
                        Fact(ctx, "hp.start", hero.Stats.CurrentHP);
                        return hero.HasActiveMelfsAcidArrowEffect;
                    }),
                    Step.EndTurn())
                .Turn("hero", 1,
                    Step.Assert("after the acid burned", ctx => { Fact(ctx, "hp.r1", ctx.Get("hero").Stats.CurrentHP); return true; }),
                    Step.Delay("orc"),
                    Step.Assert("on the delayed turn", ctx => { Fact(ctx, "hp.delayed", ctx.Get("hero").Stats.CurrentHP); return true; }),
                    Step.EndTurn())
                .Turn("watch", 2, Step.Assert("round 2 starts", ctx => { Fact(ctx, "hp.watch2", ctx.Get("hero").Stats.CurrentHP); return true; }), Step.EndTurn())
                .Turn("hero", 2, Step.Assert("the round-2 turn", ctx => { Fact(ctx, "hp.r2", ctx.Get("hero").Stats.CurrentHP); return true; }), Step.EndTurn())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The delay step is done", Expect.StepStatus("hero", 1, "Delay", 0, "done"))
                .Expect("Turns: watch, hero, orc, the hero's resumed turn; round 2 watch, orc, hero", TurnsAre("r1:watch r1:hero r1:orc r1:hero+ r2:watch r2:orc r2:hero"))
                .Expect("The acid burns at the round-1 turn start, not again on the delayed turn nor before the hero's round-2 turn", v =>
                {
                    int start = FactInt(v, "hp.start"), r1 = FactInt(v, "hp.r1"), delayed = FactInt(v, "hp.delayed"), w2 = FactInt(v, "hp.watch2");
                    string text = "hp " + start + " -> " + r1 + " (turn start) -> " + delayed + " (delayed turn) -> " + w2 + " (watch, round 2)";
                    return r1 < start && delayed == r1 && w2 == r1 ? ExpectResult.Pass(text) : ExpectResult.Fail(text);
                })
                .Expect("In round 2 it burns at the hero's new count, after the orc's turn (R3)", v =>
                {
                    int w2 = FactInt(v, "hp.watch2"), r2 = FactInt(v, "hp.r2");
                    TraceEvent orc2 = v.TurnsOf("orc").FirstOrDefault(e => e.Round == 2);
                    List<TraceEvent> burns = v.Log("Acid continues to burn").Where(e => e.Round == 2).ToList();
                    bool after = orc2 != null && burns.Count == 1 && burns[0].Seq > orc2.Seq;
                    string text = "hp " + w2 + " -> " + r2 + ", " + burns.Count + " burn(s) in round 2" + (after ? ", after the orc's turn start" : "");
                    return r2 < w2 && after ? ExpectResult.Pass(text) : ExpectResult.Fail(text);
                })
                .Expect("One burn in round 1", v => v.Log("Acid continues to burn").Count(e => e.Round == 1) == 1
                    ? ExpectResult.Pass("one") : ExpectResult.Fail(v.Log("Acid continues to burn").Count(e => e.Round == 1) + " burn(s)"))
                .Build();
        }

        /// <summary>
        /// Whether the first log line containing <paramref name="text"/> in round <paramref name="round"/> comes before
        /// <paramref name="actor"/>'s turn start of that round (the suspended turn's close comes before the next turn).
        /// </summary>
        private static ExpectResult LogBeforeTurnStart(TraceView v, string text, string actor, int round)
        {
            TraceEvent line = v.Log(text).FirstOrDefault(e => e.Round == round);
            TraceEvent start = v.TurnsOf(actor).FirstOrDefault(e => e.Round == round);
            string detail = "'" + text + "' " + (line != null ? "#" + line.Seq : "missing") + ", " + actor + "'s round-" + round + " turn start " + (start != null ? "#" + start.Seq : "missing");
            return line != null && start != null && line.Seq < start.Seq ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
        }

        /// <summary>
        /// rules/cb-delay-lost-ends-concentration(-ui) (combat basics step 15 review, CMB-029, R3; PHB p.160, p.176, p.279):
        /// initiative wizard, dummy. Round 1 the wizard 3 casts Silent Image (Concentration). Round 2 it spends nothing on
        /// the image and delays until its next count (Step.Delay(null); the Ui list's last option). In round 3 its own count
        /// comes first: the suspended round-2 turn ends before that count (logged), and since no standard action kept the
        /// image up in that turn, the concentration ends there (PHB p.176), so at its round-3 turn the image is gone. Before
        /// the review the end-of-turn check of the suspended turn never ran and the round-3 count reset the obligation.
        /// </summary>
        private static ScenarioDef DelayLostEndsConcentration(bool ui)
        {
            string id = ui ? "rules/cb-delay-lost-ends-concentration-ui" : "rules/cb-delay-lost-ends-concentration";
            string name = ui ? "Hero" : "Caster";
            return Scenario.Define(id, (ui ? "A Ui" : "A Scripted") + " wizard that delays until its next count without concentrating loses Silent Image when the suspended turn ends (PHB p.160, p.176; CMB-029)")
                .Tags("rules", "delay", "concentration", "combat-basics")
                .Covers("CMB-029", "combat basics step 15", "R3", "PHB p.160", "PHB p.176", "SPL-153", "PC_NPC_PARITY")
                .MaxRounds(3)
                .Pc("wizard", ActorSource.Stats(() => Wizard(name, 3)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("dummy", "target_dummy", 16, 16, Control.Idle)
                .Tweak("wizard", c => { Sturdy(c); Prepare(c, 1, SpellNames.SILENT_IMAGE); })
                .Tweak("dummy", Sturdy)
                .Initiative("wizard", "dummy")
                .Turn("wizard", 1, Step.Cast(SpellNames.SILENT_IMAGE, "wizard"), Step.EndTurn())
                .Turn("wizard", 2,
                    Step.Assert("concentrating before the delay", ctx =>
                    {
                        CharacterController w = ctx.Get("wizard");
                        Fact(ctx, "r2.concentrating", w.Concentration != null && w.Concentration.IsConcentrating);
                        return true;
                    }),
                    Step.Delay(null))
                .Turn("wizard", 3,
                    Step.Assert("the round-3 turn", ctx =>
                    {
                        CharacterController w = ctx.Get("wizard");
                        Fact(ctx, "r3.concentrating", w.Concentration != null && w.Concentration.IsConcentrating);
                        Fact(ctx, "r3.effect", w.StatusEffectManager != null && w.StatusEffectManager.HasEffect(SpellNames.SILENT_IMAGE));
                        return true;
                    }),
                    Step.EndTurn())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The wizard casts Silent Image", Expect.Count("cast", e => e.Str("by") == "wizard" && e.Str("spell") == SpellNames.SILENT_IMAGE, 1, 1))
                .Expect("The delay step is done", Expect.StepStatus("wizard", 2, "Delay", 0, "done"))
                .Expect("Turns: wizard and dummy each round, no delayed turn (the delay is lost at the wizard's round-3 count)",
                    TurnsAre("r1:wizard r1:dummy r2:wizard r2:dummy r3:wizard r3:dummy"))
                .Expect("It concentrates on the image when it delays", FactIs("r2.concentrating", true))
                .Expect("The suspended round-2 turn ends before the wizard's round-3 turn", v => LogBeforeTurnStart(v, "suspended by its delay, ends", "wizard", 3))
                .Expect("The image ends there, once (PHB p.176): no standard action kept it up in that turn", v =>
                {
                    List<TraceEvent> lapse = v.Log("stops concentrating on Silent Image").ToList();
                    ExpectResult order = LogBeforeTurnStart(v, "stops concentrating on Silent Image", "wizard", 3);
                    return lapse.Count == 1 && order.IsPass ? ExpectResult.Pass(order.Detail) : ExpectResult.Fail(lapse.Count + " lapse line(s); " + order.Detail);
                })
                .Expect("At its round-3 turn the image is gone", Expect.All(FactIs("r3.concentrating", false), FactIs("r3.effect", false)))
                .Build();
        }

        /// <summary>
        /// rules/cb-delay-flier-stalls(-ui) (combat basics step 15 review, CMB-029, R3; DMG p.20, ELEVATION): initiative
        /// flier, dummy. An average flier (60 ft.) flies 30 ft. up under an open 500-ft. sky and delays until its next count.
        /// No end-of-turn effect runs when it delays (its turn is suspended). In round 2 its own count comes first: the
        /// suspended turn ends before it, the flier kept no forward speed in that turn and, with no movement left to dive in
        /// place, stalls (DMG p.20) and falls the 30 ft. to the ground. The stall comes once, before its round-2 turn starts.
        /// </summary>
        private static ScenarioDef DelayFlierStalls(bool ui)
        {
            string id = ui ? "rules/cb-delay-flier-stalls-ui" : "rules/cb-delay-flier-stalls";
            return Scenario.Define(id, (ui ? "A Ui" : "A Scripted") + " average flier that delays until its next count stalls when the suspended turn ends (DMG p.20, PHB p.160; CMB-029)")
                .Tags("rules", "delay", "elevation", "combat-basics")
                .Covers("CMB-029", "combat basics step 15", "R3", "PHB p.160", "DMG p.20", "DR13", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("flier", ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "Flier", 4)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("dummy", "target_dummy", 16, 16, Control.Scripted)
                .Tweak("flier", c =>
                {
                    c.Stats.FlySpeedFeet = 60;
                    c.Stats.FlyManeuverability = FlyManeuverability.Average;
                    c.Stats.AdjustMaxHP(200);
                    c.Stats.CurrentHP += 200;
                })
                .Tweak("dummy", Sturdy)
                .Initiative("flier", "dummy")
                .Turn("flier", 1,
                    Step.Assert("the average flier is 30 ft. up under an open 500-ft. sky", ctx =>
                    {
                        CharacterController c = ctx.Get("flier");
                        ctx.Gm.Grid.CeilingFeet = 500;
                        c.SetElevation(30, "scenario");
                        Fact(ctx, "before", c.ElevationFeet + "|" + AerialMovementRules.IsFlying(c) + "|" + AerialMovementRules.EffectiveManeuverability(c.Stats));
                        return true;
                    }),
                    Step.Delay(null))
                .Turn("dummy", 1, Step.Assert("aloft while it waits", ctx => { Fact(ctx, "waiting", ctx.Get("flier").ElevationFeet); return true; }), Step.Pass())
                .Turn("flier", 2,
                    Step.Assert("its round-2 turn", ctx => { Fact(ctx, "r2", ctx.Get("flier").ElevationFeet); return true; }),
                    Step.EndTurn())
                .Expect("The fixture holds: an average flier flying 30 ft. up", Expect.All(Expect.AssertsPass(), FactIs("before", "30|True|Average")))
                .Expect("The delay step is done", Expect.StepStatus("flier", 1, "Delay", 0, "done"))
                .Expect("No stall when it delays: it is still 30 ft. up on the dummy's turn", FactIs("waiting", 30))
                .Expect("The suspended turn ends before the flier's round-2 turn", v => LogBeforeTurnStart(v, "suspended by its delay, ends", "flier", 2))
                .Expect("It stalls there, once, before its round-2 turn (DMG p.20)", v =>
                {
                    int stalls = v.Log("cannot keep its minimum forward speed and stalls").Count;
                    ExpectResult order = LogBeforeTurnStart(v, "cannot keep its minimum forward speed and stalls", "flier", 2);
                    return stalls == 1 && order.IsPass ? ExpectResult.Pass(order.Detail) : ExpectResult.Fail(stalls + " stall line(s); " + order.Detail);
                })
                .Expect("It has fallen to the ground at its round-2 turn", FactIs("r2", 0))
                .Build();
        }

        /// <summary>
        /// rules/cb-delay-frightened-while-waiting(-ui) (combat basics step 15 review, CMB-029, R3; PHB p.160, p.309):
        /// initiative hero, goblin, ally. The hero (a fighter beside the goblin) delays to act after its ally. On the goblin's
        /// turn the goblin frightens it (a fixture, 3 rounds). On its delayed turn, resumed after the ally's, the compulsion
        /// pass runs again: the turn is a flight. Scripted: the AI's flight (the steps the Delay step kept are dropped, as for
        /// any feared Scripted actor); Ui: the restricted menu (the attack on the goblin is refused, the two moves away are
        /// done). On the goblin's round-2 turn the hero is no longer beside it; the fear is then removed (a fixture).
        /// </summary>
        private static ScenarioDef DelayFrightenedWhileWaiting(bool ui)
        {
            string id = ui ? "rules/cb-delay-frightened-while-waiting-ui" : "rules/cb-delay-frightened-while-waiting";
            Step[] heroTurn = ui
                ? new[]
                {
                    Step.Delay("ally"),
                    Step.Assert("the delayed turn is a chosen flight", ctx =>
                    {
                        TurnCompulsion c = ctx.Get("hero").CurrentTurnStart.Compulsion;
                        Fact(ctx, "delayed.flight", c != null && c.Fear != null && c.ChoosesFlight);
                        return c != null && c.ChoosesFlight;
                    }),
                    Step.Attack("gob"),
                    Step.Move(7, 10),
                    Step.Move(4, 10),
                }
                : new[] { Step.Delay("ally") };
            return Scenario.Define(id, (ui ? "A Ui" : "A Scripted") + " fighter frightened while it delays flees on its delayed turn (PHB p.160, p.309; CMB-029)")
                .Tags("rules", "delay", "fear", "combat-basics")
                .Covers("CMB-029", "combat basics step 15", "R3", "PHB p.160", "PHB p.309", "D15", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 2)), 4, 4, Control.Scripted)
                .Npc("gob", "goblin", 11, 10, Control.Scripted)
                .Tweak("hero", c => { RulesScenarios.StripOffHand(c); Sturdy(c); })
                .Tweak("ally", Ready)
                .Tweak("gob", Sturdy)
                .Initiative("hero", "gob", "ally")
                .Turn("hero", 1, heroTurn)
                .Turn("gob", 1, Step.Assert("the goblin frightens the delaying hero (fixture)", ctx =>
                {
                    CharacterController hero = ctx.Get("hero");
                    Fact(ctx, "gob.delaying.hero", ctx.Gm.IsDelaying(hero));
                    ctx.Gm.ApplyCondition(hero, CombatConditionType.Frightened, 3, ctx.Get("gob"), sourceCategory: "Harness");
                    return hero.HasCondition(CombatConditionType.Frightened);
                }), Step.Pass())
                .Turn("ally", 1, Step.EndTurn())
                .Turn("gob", 2, Step.Assert("after the hero's delayed turn", ctx =>
                {
                    CharacterController hero = ctx.Get("hero");
                    TurnCompulsion c = hero.CurrentTurnStart.Compulsion;
                    Fact(ctx, "r2.fear", c != null && c.Fear != null);
                    Fact(ctx, "r2.moved", hero.GridPosition != new Vector2Int(10, 10));
                    ctx.Gm.RemoveCondition(hero, CombatConditionType.Frightened);
                    return true;
                }), Step.Pass())
                .Expect("The hero's delayed turn is " + (ui ? "a Ui turn" : "decided by the fear (an AI turn)"), v =>
                {
                    TraceEvent resumed = v.Of("turn_start").FirstOrDefault(e => e.Str("actor") == "hero" && e.Bool("resumed"));
                    string want = ui ? "ui" : "ai";
                    string got = resumed != null ? resumed.Str("controller") : "no resumed turn";
                    return got == want ? ExpectResult.Pass(got) : ExpectResult.Fail(got + ", expected " + want);
                })
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The delay step is done", Expect.StepStatus("hero", 1, "Delay", 0, "done"))
                .Expect("The hero is still delaying when the goblin frightens it", FactIs("gob.delaying.hero", true))
                .Expect("Turns: hero, goblin, ally, the hero's resumed turn", v =>
                {
                    string got = TurnSequence(v);
                    return got.StartsWith("r1:hero r1:gob r1:ally r1:hero+") ? ExpectResult.Pass(got) : ExpectResult.Fail(got);
                })
                .Expect("The resumed turn evaluated the fear (the compulsion pass ran again)", FactIs("r2.fear", true))
                .Expect("The hero left its square on the delayed turn", FactIs("r2.moved", true))
                .Expect(ui ? "The restricted menu opened on the delayed turn: the attack is refused, the moves away are done"
                           : "The AI's flight ran on the delayed turn (a flight log line in round 1)",
                    ui
                        ? Expect.All(
                            FactIs("delayed.flight", true),
                            Expect.StepStatus("hero", 1, "Attack(gob)", 0, "refused"),
                            Expect.StepStatus("hero", 1, "Move(7,10)", 0, "done"))
                        : (v => v.Log("flees in terror|runs from").Any(e => e.Round == 1)
                            ? ExpectResult.Pass("flight logged") : ExpectResult.Fail("no flight line in round 1")))
                .Build();
        }

        /// <summary>Marks every spell slot of <paramref name="c"/> used (no castable spell left).</summary>
        private static void SpendAllSlotsOf(CharacterController c)
        {
            SpellcastingComponent sc = c.Spellcasting;
            if (sc == null || sc.SpellSlots == null)
                return;
            foreach (SpellSlot slot in sc.SpellSlots)
                if (slot != null)
                    slot.IsUsed = true;
            sc.SyncPreparedSpellsFromSlots();
        }

        /// <summary>The ranks <paramref name="s"/> holds in <paramref name="skill"/> (0 when it has no entry).</summary>
        private static int RanksOf(CharacterStats s, string skill)
            => s.Skills != null && s.Skills.TryGetValue(skill, out Skill k) && k != null ? k.Ranks : 0;

        // -- Step 16: Ready (combat basics step 16, CMB-029, CMB-273, SPL-047; PHB p.160) --
        //
        // Every scenario has an NPC readier (Scripted: Step.Ready runs the catalog's ready entry) and a hero that sets the
        // trigger off, Scripted (the AI path: RunAIAction, the AI walker, NPCPerformAttackForAI) or Ui (the PC path: the
        // PC walker, the spell menu's cast with the UI decider, the Attack button), so each trigger point is checked on
        // both paths (PC_NPC_PARITY).

        private static ScenarioBuilder Ready16(string id, bool ui, string desc)
            => Scenario.Define(id, (ui ? "A Ui hero: " : "A Scripted hero: ") + desc)
                .Tags("rules", "ready", "combat-basics")
                .Covers("CMB-029", "combat basics step 16", "D1", "Q3", "PHB p.160", "PC_NPC_PARITY");

        private static string ReadyId(string name, bool ui) => "rules/cb-" + name + (ui ? "-ui" : string.Empty);

        /// <summary>Exactly <paramref name="want"/> attacks of <paramref name="by"/> on <paramref name="target"/> that are not attacks of opportunity, in <paramref name="round"/>.</summary>
        private static Func<TraceView, ExpectResult> ReadiedAttackCount(string by, string target, int round, int want)
            => v =>
            {
                List<TraceEvent> atks = v.Attacks(by, target, aoo: false, round: round);
                return atks.Count == want ? ExpectResult.Pass(atks.Count + " attack(s)", atks.Select(e => e.Seq).ToArray())
                    : ExpectResult.Fail(atks.Count + " attack(s), expected " + want, atks.Select(e => e.Seq).ToArray());
            };

        private static Func<TraceView, ExpectResult> LogLines(string regex, int want)
            => v =>
            {
                int n = v.Log(regex).Count;
                return n == want ? ExpectResult.Pass(n + " line(s)") : ExpectResult.Fail(n + " line(s) of '" + regex + "', expected " + want);
            };

        private static string Pos(CharacterController c) => c.GridPosition.x + "," + c.GridPosition.y;

        /// <summary>Gives <paramref name="c"/> <paramref name="ranks"/> ranks in Spellcraft (trained only, PHB p.82; the counterspell's identification needs it).</summary>
        internal static void GiveSpellcraft(CharacterController c, int ranks)
        {
            if (c.Stats.Skills.TryGetValue("Spellcraft", out Skill sc) && sc != null)
                sc.Ranks = ranks;
            else
                c.Stats.Skills["Spellcraft"] = new Skill("Spellcraft", AbilityType.INT, true, trainedOnly: true) { Ranks = ranks };
        }

        private static int UnusedSlotsWith(CharacterController c, string spellId)
        {
            SpellcastingComponent sc = c.Spellcasting;
            return sc == null || sc.SpellSlots == null ? -1
                : sc.SpellSlots.Count(x => x != null && !x.IsUsed && x.PreparedSpell != null && x.PreparedSpell.SpellId == spellId);
        }

        private static bool NoteReadied(ScenarioContext ctx, string key, string tag)
        {
            Fact(ctx, key + "." + tag, ctx.Get(key).ReadiedAction != null);
            return true;
        }

        /// <summary>
        /// rules/cb-ready-attack-on-approach(-ui) (T1): an orc readies an attack for an enemy entering a square it threatens;
        /// the hero walks up to it (3 squares) and the readied attack is made as it enters the adjacent square, before the
        /// hero's own attack; the orc's readied action is spent (PHB p.160).
        /// </summary>
        private static ScenarioDef ReadyAttackOnApproach(bool ui)
        {
            return Ready16(ReadyId("ready-attack-on-approach", ui), ui, "an orc's readied attack fires as the hero enters a square it threatens (T1; PHB p.160)")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 14, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 10, 10, Control.Scripted)
                .Tweak("hero", Ready)
                .Tweak("orc", Sturdy)
                .Initiative("orc", "hero")
                .Turn("orc", 1,
                    Step.Ready(ReadyTrigger.EnemyEntersThreatenedSquare, ReadiedActionKind.Attack),
                    Step.Assert("readied", ctx => NoteReadied(ctx, "orc", "readied")),
                    Step.EndTurn())
                .Turn("hero", 1,
                    Step.Move(11, 10),
                    Step.Assert("after the move", ctx => { Fact(ctx, "after.pos", Pos(ctx.Get("hero"))); return NoteReadied(ctx, "orc", "after"); }),
                    Step.Attack("orc"),
                    Step.EndTurn())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The ready step is done and the action is readied", Expect.All(Expect.StepStatus("orc", 1, "Ready", 0, "done"), FactIs("orc.readied", true)))
                .Expect("One readied attack on the hero in round 1 (PHB p.160)", ReadiedAttackCount("orc", "hero", 1, 1))
                .Expect("One trigger line", LogLines("readied action triggers", 1))
                .Expect("The readied action is spent; the hero reaches the orc", Expect.All(FactIs("orc.after", false), FactIs("after.pos", "11,10")))
                .Expect("The readied attack comes before the hero's attack", v =>
                {
                    TraceEvent readied = v.Attacks("orc", "hero", false, 1).FirstOrDefault();
                    TraceEvent own = v.Attacks("hero", "orc", false, 1).FirstOrDefault();
                    return readied != null && own != null && readied.Seq < own.Seq ? ExpectResult.Pass("readied first") : ExpectResult.Fail("order wrong or missing");
                })
                .Build();
        }

        /// <summary>
        /// rules/cb-ready-vs-charge-double(-ui) (T1, CMB-273): an orc with a longspear (10-ft. reach) readies an attack; the
        /// hero charges it from 5 squares. As the hero enters the square 10 ft. away the readied attack hits (d20 forced to
        /// 15) with the weapon set against the charge: double damage, two weapon damage rolls (PHB p.113, p.116-119; the
        /// multiplier rule, PHB p.134). The orc's attack of opportunity as the hero leaves that square is a single roll.
        /// </summary>
        private static ScenarioDef ReadyVsChargeDouble(bool ui)
        {
            return Ready16(ReadyId("ready-vs-charge-double", ui), ui, "a longspear readied against the hero's charge deals double damage (CMB-273; PHB p.116-121)")
                .Covers("CMB-273", "PHB p.116-121", "PHB p.134")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 16, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 10, 10, Control.Scripted)
                .Tweak("hero", Ready)
                .Tweak("orc", c => { Sturdy(c); WieldLongspear(c); })
                .Initiative("orc", "hero")
                .Force(20, 15, null, -1)
                .Turn("orc", 1,
                    Step.Assert("the longspear can be set against a charge", ctx =>
                    {
                        ItemData w = ctx.Get("orc").GetEquippedMainWeapon();
                        Fact(ctx, "spear", w != null && w.CanBeSetAgainstCharge && w.IsReachWeapon);
                        return true;
                    }),
                    Step.Ready(ReadyTrigger.EnemyEntersThreatenedSquare, ReadiedActionKind.Attack),
                    Step.EndTurn())
                .Turn("hero", 1, Step.Charge("orc"), Step.Assert("after the charge", ctx => { Fact(ctx, "charging.after", ctx.Get("hero").ChargeInProgress); return true; }))
                .Expect("The fixture holds: the orc holds a longspear that can be set against a charge", Expect.All(Expect.AssertsPass(), FactIs("spear", true)))
                .Expect("The ready step is done", Expect.StepStatus("orc", 1, "Ready", 0, "done"))
                .Expect("One readied attack on the charging hero", ReadiedAttackCount("orc", "hero", 1, 1))
                .Expect("It hits with double damage: two weapon damage rolls (PHB p.116-121, p.134)", v =>
                {
                    TraceEvent atk = v.Attacks("orc", "hero", false, 1).FirstOrDefault();
                    if (atk == null) return ExpectResult.Fail("no readied attack");
                    return atk.Bool("hit") && atk.Int("dmgRolls") == 2 ? ExpectResult.Pass("hit, 2 rolls", atk.Seq)
                        : ExpectResult.Fail("hit " + atk.Bool("hit") + ", rolls " + atk.Int("dmgRolls"), atk.Seq);
                })
                .Expect("The orc's attack of opportunity on the charge, if any, is a single roll after the readied attack", v =>
                {
                    TraceEvent readied = v.Attacks("orc", "hero", false, 1).FirstOrDefault();
                    List<TraceEvent> aoos = v.Attacks("orc", "hero", true, 1);
                    bool ok = readied != null && aoos.All(a => a.Seq > readied.Seq && (!a.Bool("hit") || a.Int("dmgRolls") == 1));
                    return ok ? ExpectResult.Pass(aoos.Count + " AoO(s)") : ExpectResult.Fail("AoO before the readied attack or doubled");
                })
                .Expect("The charge marker is cleared once the charge is over", FactIs("charging.after", false))
                .Build();
        }

        /// <summary>
        /// rules/cb-ready-disrupt-caster(-ui) (T2): an orc archer readies a shot for when the hero (a wizard 3, magic missile
        /// prepared) casts. The hero casts at it from 7 squares; the readied arrow hits first (d20 15) and the wizard fails
        /// the Concentration check (DC 10 + damage + spell level, forced d20 1; PHB p.70, p.160): magic missile is lost, its
        /// slot spent, the orc unharmed.
        /// </summary>
        private static ScenarioDef ReadyDisruptCaster(bool ui)
        {
            return Ready16(ReadyId("ready-disrupt-caster", ui), ui, "an orc's readied arrow disrupts the hero's magic missile (T2; PHB p.70, p.160)")
                .Covers("PHB p.70")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Wizard("Hero", 3)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 12, 10, Control.Scripted)
                .Tweak("hero", c => { Sturdy(c); PrepareOnly(c, 1, SpellNames.MAGIC_MISSILE); })
                .Tweak("orc", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                .Initiative("orc", "hero")
                .Force(20, 1, "Readied damage Concentration", -1)
                .Force(20, 15, null, -1)
                .Turn("orc", 1, Step.Ready(ReadyTrigger.CreatureCasts, ReadiedActionKind.Attack, "hero"), Step.EndTurn())
                .Turn("hero", 1,
                    Step.Assert("before", ctx =>
                    {
                        Fact(ctx, "orc.hp.before", ctx.Get("orc").Stats.CurrentHP);
                        Fact(ctx, "mm.before", UnusedSlotsWith(ctx.Get("hero"), SpellNames.MAGIC_MISSILE));
                        return true;
                    }),
                    Step.Cast(SpellNames.MAGIC_MISSILE, "orc"),
                    Step.Assert("after", ctx =>
                    {
                        Fact(ctx, "orc.hp.after", ctx.Get("orc").Stats.CurrentHP);
                        Fact(ctx, "mm.after", UnusedSlotsWith(ctx.Get("hero"), SpellNames.MAGIC_MISSILE));
                        return true;
                    }),
                    Step.EndTurn())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The ready step is done", Expect.StepStatus("orc", 1, "Ready", 0, "done"))
                .Expect("One readied shot at the hero, a hit", v =>
                {
                    List<TraceEvent> atks = v.Attacks("orc", "hero", false, 1);
                    return atks.Count == 1 && atks[0].Bool("hit") && atks[0].Bool("ranged") ? ExpectResult.Pass("1 ranged hit", atks[0].Seq)
                        : ExpectResult.Fail(atks.Count + " attack(s)");
                })
                .Expect("The wizard fails the Concentration check for the readied damage (PHB p.70)", LogLines("fails the DC \\d+ concentration check while damaged by a readied action", 1))
                .Expect("Magic missile is lost: the orc is unharmed and the slot is spent", v =>
                {
                    int before = FactInt(v, "orc.hp.before"), after = FactInt(v, "orc.hp.after");
                    int mmBefore = FactInt(v, "mm.before"), mmAfter = FactInt(v, "mm.after");
                    string d = "orc hp " + before + " -> " + after + ", slots " + mmBefore + " -> " + mmAfter;
                    return before == after && mmBefore == 1 && mmAfter == 0 ? ExpectResult.Pass(d) : ExpectResult.Fail(d);
                })
                .Build();
        }

        /// <summary>
        /// rules/cb-readied-counterspell(-ui) (T2, SPL-047): a mage with magic missile in a slot and 6 ranks in Spellcraft readies a counterspell for
        /// the hero's casting; the hero casts magic missile at it. The counterspell resolves before the casting (the
        /// Spellcraft identification forced to 20, DC 16): the mage counters with its own magic missile (PHB p.170). Both
        /// slots are spent; the mage is unharmed.
        /// </summary>
        private static ScenarioDef ReadiedCounterspell(bool ui)
        {
            return Ready16(ReadyId("readied-counterspell", ui), ui, "a mage's readied counterspell counters the hero's magic missile (SPL-047; PHB p.170)")
                .Covers("SPL-047", "PHB p.170")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Wizard("Hero", 3)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("mage", "neutral_mage_test", 12, 10, Control.Scripted)
                .Tweak("hero", c => { Sturdy(c); PrepareOnly(c, 1, SpellNames.MAGIC_MISSILE); })
                .Tweak("mage", c => { Sturdy(c); CastPipelineScenarios.AddWizardSlot(c, 1, SpellNames.MAGIC_MISSILE); GiveSpellcraft(c, 6); })
                .Initiative("mage", "hero")
                .Force(20, 20, "Counterspell Spellcraft check", -1)
                .Turn("mage", 1, Step.Ready(ReadyTrigger.CreatureCasts, ReadiedActionKind.Counterspell, "hero"), Step.EndTurn())
                .Turn("hero", 1,
                    Step.Assert("before", ctx =>
                    {
                        Fact(ctx, "mage.hp.before", ctx.Get("mage").Stats.CurrentHP);
                        Fact(ctx, "mm.before", UnusedSlotsWith(ctx.Get("hero"), SpellNames.MAGIC_MISSILE) + "|" + UnusedSlotsWith(ctx.Get("mage"), SpellNames.MAGIC_MISSILE));
                        return NoteReadied(ctx, "mage", "before");
                    }),
                    Step.Cast(SpellNames.MAGIC_MISSILE, "mage"),
                    Step.Assert("after", ctx =>
                    {
                        Fact(ctx, "mage.hp.after", ctx.Get("mage").Stats.CurrentHP);
                        Fact(ctx, "mm.after", UnusedSlotsWith(ctx.Get("hero"), SpellNames.MAGIC_MISSILE) + "|" + UnusedSlotsWith(ctx.Get("mage"), SpellNames.MAGIC_MISSILE));
                        return NoteReadied(ctx, "mage", "after");
                    }),
                    Step.EndTurn())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The ready step is done and the counterspell readied", Expect.All(Expect.StepStatus("mage", 1, "Ready", 0, "done"), FactIs("mage.before", true)))
                .Expect("The readied counterspell triggers once and identifies the spell", Expect.All(LogLines("readied counterspell triggers", 1), LogLines("identifies Magic Missile", 1)))
                .Expect("The spell is countered: the mage is unharmed", v =>
                    FactInt(v, "mage.hp.before") == FactInt(v, "mage.hp.after") ? ExpectResult.Pass("unharmed") : ExpectResult.Fail("the magic missile landed"))
                .Expect("Both magic missile slots are spent (PHB p.170)", Expect.All(FactIs("mm.before", "1|1"), FactIs("mm.after", "0|0")))
                .Expect("The readied action is spent", FactIs("mage.after", false))
                .Build();
        }

        /// <summary>
        /// rules/cb-ready-on-attack(-ui) (T3): an orc readies an attack for when the hero attacks; the hero, adjacent,
        /// attacks it. The readied attack comes first, then the hero's (PHB p.160).
        /// </summary>
        private static ScenarioDef ReadyOnAttack(bool ui)
        {
            return Ready16(ReadyId("ready-on-attack", ui), ui, "an orc's readied attack fires just before the hero's attack (T3; PHB p.160)")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 11, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 10, 10, Control.Scripted)
                .Tweak("hero", Ready)
                .Tweak("orc", Sturdy)
                .Initiative("orc", "hero")
                .Turn("orc", 1, Step.Ready(ReadyTrigger.CreatureAttacks, ReadiedActionKind.Attack, "hero"), Step.EndTurn())
                .Turn("hero", 1, Step.Attack("orc"), Step.EndTurn())
                .Expect("The ready step is done", Expect.StepStatus("orc", 1, "Ready", 0, "done"))
                .Expect("One readied attack on the hero", ReadiedAttackCount("orc", "hero", 1, 1))
                .Expect("The hero's attack is made after it", v =>
                {
                    TraceEvent readied = v.Attacks("orc", "hero", false, 1).FirstOrDefault();
                    TraceEvent own = v.Attacks("hero", "orc", false, 1).FirstOrDefault();
                    return readied != null && own != null && readied.Seq < own.Seq ? ExpectResult.Pass("readied first") : ExpectResult.Fail("order wrong or missing");
                })
                .Expect("One trigger line", LogLines("readied action triggers", 1))
                .Build();
        }

        /// <summary>
        /// rules/cb-ready-on-move(-ui) (T4): an orc readies an attack for when the hero moves; the hero, adjacent, takes a
        /// 5-foot step away. The readied attack is made before the step, while the hero is in reach; the step then goes on.
        /// </summary>
        private static ScenarioDef ReadyOnMove(bool ui)
        {
            return Ready16(ReadyId("ready-on-move", ui), ui, "an orc's readied attack fires as the hero starts a 5-foot step (T4; PHB p.160)")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 11, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 10, 10, Control.Scripted)
                .Tweak("hero", Ready)
                .Tweak("orc", Sturdy)
                .Initiative("orc", "hero")
                .Turn("orc", 1, Step.Ready(ReadyTrigger.CreatureMoves, ReadiedActionKind.Attack, "hero"), Step.EndTurn())
                .Turn("hero", 1,
                    Step.FiveFootStep(12, 10),
                    Step.Assert("after the step", ctx => { Fact(ctx, "after.pos", Pos(ctx.Get("hero"))); return true; }),
                    Step.EndTurn())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The ready step is done", Expect.StepStatus("orc", 1, "Ready", 0, "done"))
                .Expect("One readied attack on the hero", ReadiedAttackCount("orc", "hero", 1, 1))
                .Expect("The step is taken after it", FactIs("after.pos", "12,10"))
                .Build();
        }

        /// <summary>
        /// rules/cb-ready-next-round-lost-turn(-ui): initiative hero, orc. In round 1 the hero does nothing and the orc
        /// readies an attack for the hero's move; in round 2 the hero steps and the readied attack fires on the hero's turn,
        /// before the orc's own round-2 turn: the orc moves to just before the hero and loses that turn; in round 3 it acts
        /// first (PHB p.160).
        /// </summary>
        private static ScenarioDef ReadyNextRoundLostTurn(bool ui)
        {
            return Ready16(ReadyId("ready-next-round-lost-turn", ui), ui, "a readied action that fires next round before the readier's turn costs it that turn (PHB p.160)")
                .MaxRounds(3)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 11, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 10, 10, Control.Scripted)
                .Tweak("hero", Ready)
                .Tweak("orc", Sturdy)
                .Initiative("hero", "orc")
                .Turn("hero", 1, Step.EndTurn())
                .Turn("orc", 1, Step.Ready(ReadyTrigger.CreatureMoves, ReadiedActionKind.Attack, "hero"), Step.EndTurn())
                .Turn("hero", 2, Step.FiveFootStep(12, 10), Step.EndTurn())
                .Turn("hero", 3, Step.EndTurn())
                .Turn("orc", 3, Step.EndTurn())
                .Expect("The ready step is done", Expect.StepStatus("orc", 1, "Ready", 0, "done"))
                .Expect("One readied attack on the hero, in round 2", Expect.All(ReadiedAttackCount("orc", "hero", 2, 1), ReadiedAttackCount("orc", "hero", 1, 0)))
                .Expect("Turns: hero, orc; round 2 the hero only; round 3 orc, hero (PHB p.160)", TurnsAre("r1:hero r1:orc r2:hero r3:orc r3:hero"))
                .Build();
        }

        /// <summary>
        /// rules/cb-ready-lapses(-ui): initiative orc, hero. The orc readies an attack for the hero's move; the hero does not
        /// move. At the orc's round-2 turn the readied action lapses, unfired (PHB p.160: until its next turn).
        /// </summary>
        private static ScenarioDef ReadyLapses(bool ui)
        {
            return Ready16(ReadyId("ready-lapses", ui), ui, "an unfired readied action lapses at the readier's next turn (PHB p.160)")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 14, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 10, 10, Control.Scripted)
                .Tweak("hero", Ready)
                .Tweak("orc", Sturdy)
                .Initiative("orc", "hero")
                .Turn("orc", 1, Step.Ready(ReadyTrigger.CreatureMoves, ReadiedActionKind.Attack, "hero"), Step.EndTurn())
                .Turn("hero", 1, Step.Assert("still readied", ctx => NoteReadied(ctx, "orc", "r1")), Step.EndTurn())
                .Turn("orc", 2, Step.Assert("lapsed", ctx => NoteReadied(ctx, "orc", "r2")), Step.EndTurn())
                .Turn("hero", 2, Step.EndTurn())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("Readied through the hero's turn, gone at the orc's next turn", Expect.All(FactIs("orc.r1", true), FactIs("orc.r2", false)))
                .Expect("One lapse line, no trigger, no attack", Expect.All(LogLines("readied action \\(.*\\) lapses", 1), LogLines("readied action triggers", 0), ReadiedAttackCount("orc", "hero", 1, 0)))
                .Build();
        }

        /// <summary>
        /// rules/cb-ready-kills-mover(-ui) (CORE-012): the orc readies an attack for an enemy entering a square it threatens;
        /// the hero, the only party member, is at 1 hit point. It walks up; the readied attack (d20 15) drops it as it
        /// arrives, the fight ends in defeat and the hero's scripted attack never runs.
        /// </summary>
        private static ScenarioDef ReadyKillsMover(bool ui)
        {
            return Ready16(ReadyId("ready-kills-mover", ui), ui, "a readied attack that drops the moving hero ends the fight inside the trigger (CORE-012)")
                .Covers("CORE-012")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 14, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 10, 10, Control.Scripted)
                .Tweak("hero", RulesScenarios.StripOffHand)
                .Tweak("orc", Sturdy)
                .Initiative("orc", "hero")
                .Force(20, 15, null, -1)
                .Turn("orc", 1,
                    Step.Assert("the hero is at 1 hp", ctx => { ctx.Get("hero").Stats.CurrentHP = 1; return true; }),
                    Step.Ready(ReadyTrigger.EnemyEntersThreatenedSquare, ReadiedActionKind.Attack),
                    Step.EndTurn())
                .Turn("hero", 1, Step.Move(11, 10), Step.Attack("orc"))
                .Expect("The ready step is done", Expect.StepStatus("orc", 1, "Ready", 0, "done"))
                .Expect("One readied attack, a hit", v =>
                {
                    List<TraceEvent> atks = v.Attacks("orc", "hero", false, 1);
                    return atks.Count == 1 && atks[0].Bool("hit") ? ExpectResult.Pass("hit", atks[0].Seq) : ExpectResult.Fail(atks.Count + " attack(s)");
                })
                .Expect("The fight ends in defeat", Expect.Outcome(Outcome.Defeat))
                .Expect("The hero makes no attack", v => v.Attacks("hero", null, null, null).Count == 0 ? ExpectResult.Pass("none") : ExpectResult.Fail("the hero attacked"))
                .Build();
        }

        /// <summary>
        /// rules/cb-ready-flier-dives-into-reach(-ui) (T1 in 3D, R11): the hero, a good flier, hovers 15 ft. above the square
        /// beside an orc, out of its reach; the orc readies an attack for an enemy entering a square it threatens. The hero
        /// dives in place to the ground, into the orc's reach, and the readied attack is made there.
        /// </summary>
        private static ScenarioDef ReadyFlierDivesIntoReach(bool ui)
        {
            return Ready16(ReadyId("ready-flier-dives-into-reach", ui), ui, "a flier that dives in place into an orc's reach sets off its readied attack (T1 in 3D; R11)")
                .Tags("elevation")
                .Covers("R11", "DC9")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 11, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 10, 10, Control.Scripted)
                .Tweak("hero", c =>
                {
                    Ready(c);
                    c.Stats.FlySpeedFeet = 60;
                    c.Stats.FlyManeuverability = FlyManeuverability.Good;
                })
                .Tweak("orc", Sturdy)
                .Initiative("orc", "hero")
                .Turn("orc", 1,
                    Step.Assert("the hero hovers 15 ft. up, out of reach", ctx =>
                    {
                        CharacterController h = ctx.Get("hero");
                        CharacterController orc = ctx.Get("orc");
                        h.SetElevation(15, "scenario");
                        Fact(ctx, "before", h.ElevationFeet + "|" + CombatUtils.CanThreatenTargetFromPosition(orc, orc.GridPosition, h));
                        return true;
                    }),
                    Step.Ready(ReadyTrigger.EnemyEntersThreatenedSquare, ReadiedActionKind.Attack),
                    Step.EndTurn())
                .Turn("hero", 1,
                    Step.Fly(11, 10, 0),
                    Step.Assert("after the dive", ctx => { Fact(ctx, "after", ctx.Get("hero").ElevationFeet + "|" + Pos(ctx.Get("hero"))); return true; }),
                    Step.EndTurn())
                .Expect("The fixture holds: 15 ft. up, not threatened", Expect.All(Expect.AssertsPass(), FactIs("before", "15|False")))
                .Expect("The ready step is done", Expect.StepStatus("orc", 1, "Ready", 0, "done"))
                .Expect("The hero dives to the ground in its square", FactIs("after", "0|11,10"))
                .Expect("One readied attack on the hero as it arrives in reach", ReadiedAttackCount("orc", "hero", 1, 1))
                .Build();
        }

        // -- Step 17: the PC's Ready panel, the readied-action prompt and the AI's choice (combat basics step 17; D1, D3;
        // PHB p.160, p.170). A Ui readier answers "Take the readied action?" through the runner (ReadiedActionAnswer; take by
        // default; the job's note records the answer); an AI readier is asked nothing. --

        private static ScenarioBuilder Ready17(string id, string desc)
            => Scenario.Define(id, desc)
                .Tags("rules", "ready", "combat-basics")
                .Covers("CMB-029", "combat basics step 17", "D1", "D3", "PHB p.160", "PC_NPC_PARITY");

        /// <summary>The runner's note that the readied-action prompt of <paramref name="key"/> was answered <paramref name="answer"/> (Take or Decline), <paramref name="want"/> times.</summary>
        private static Func<TraceView, ExpectResult> PromptAnswered(string key, string answer, int want)
            => Expect.Count("note", e => (e.Str("text") ?? "").StartsWith("readied-action prompt for " + key + " answered " + answer, StringComparison.Ordinal), want, want);

        /// <summary>No readied-action prompt was opened (an AI readier is asked nothing).</summary>
        private static Func<TraceView, ExpectResult> NoPrompt()
            => Expect.None("note", e => (e.Str("text") ?? "").StartsWith("readied-action prompt", StringComparison.Ordinal));

        /// <summary>
        /// rules/cb-ground-fighter-readies-vs-flier-ai (D3 (b), AI-104) and -ui: the hero, a fighter 3, faces only a goblin
        /// flier hovering 15 ft. above the square beside it, out of its reach from every square. The AI hero readies an attack
        /// for an enemy entering a square it threatens (AiReadyChoice.ChooseForUnreachableFoes; it does not walk); the Ui hero
        /// readies the same through the Ready panel (attack, the threatened-square trigger). The goblin dives in place into
        /// reach and the readied attack is made (the Ui hero takes it at the prompt).
        /// </summary>
        private static ScenarioDef GroundFighterReadiesVsFlier(bool ui)
        {
            ScenarioBuilder b = Ready17(ui ? "rules/cb-ground-fighter-readies-vs-flier-ui" : "rules/cb-ground-fighter-readies-vs-flier-ai",
                    (ui ? "A Ui fighter readies through the Ready panel" : "An AI fighter readies")
                    + " an attack against a flier out of its reach and makes it as the flier dives into reach (D3, AI-104; T1 in 3D)")
                .Tags("elevation")
                .Covers("AI-104", "R11", "DC10")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 3)), 4, 10, ui ? Control.Ui : Control.Ai)
                .Tweak("hero", Ready)
                .Npc("flyer", "goblin", 5, 10, Control.Scripted)
                .Elevation("flyer", 15)
                .Tweak("flyer", c => { Sturdy(c); c.Stats.FlySpeedFeet = 60; c.Stats.FlyManeuverability = FlyManeuverability.Good; })
                .Initiative("hero", "flyer");
            if (ui)
                b = b.Turn("hero", 1, Step.Ready(ReadyTrigger.EnemyEntersThreatenedSquare, ReadiedActionKind.Attack), Step.EndTurn());
            return b.Turn("flyer", 1,
                    Step.Assert("before the dive", ctx =>
                    {
                        CharacterController h = ctx.Get("hero");
                        Fact(ctx, "hero.readied", h.ReadiedAction != null && h.ReadiedAction.Kind == ReadiedActionKind.Attack
                                                  && h.ReadiedAction.Trigger == ReadyTrigger.EnemyEntersThreatenedSquare);
                        Fact(ctx, "hero.pos", Pos(h));
                        return true;
                    }),
                    Step.Fly(5, 10, 0),
                    Step.Assert("after the dive", ctx => { Fact(ctx, "flyer.after", ctx.Get("flyer").ElevationFeet); return NoteReadied(ctx, "hero", "after"); }),
                    Step.EndTurn())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The hero readied an attack for the threatened-square trigger and did not walk under the flier", Expect.All(FactIs("hero.readied", true), FactIs("hero.pos", "4,10")))
                .Expect("No attack on the flier before it dives", v => v.Attacks("hero", "flyer", null, 1).All(a => a.Seq > (v.Log("readied action triggers").FirstOrDefault()?.Seq ?? int.MaxValue))
                    ? ExpectResult.Pass("none before the trigger") : ExpectResult.Fail("an attack before the trigger"))
                .Expect("The flier dives to the ground", FactIs("flyer.after", 0))
                .Expect("One readied attack on the flier as it comes in reach; the readied action is spent", Expect.All(ReadiedAttackCount("hero", "flyer", 1, 1), LogLines("readied action triggers", 1), FactIs("hero.after", false)))
                .Expect(ui ? "The Ui hero took it at the prompt" : "The AI hero was asked nothing", ui ? PromptAnswered("hero", "Take", 1) : NoPrompt())
                .Build();
        }

        /// <summary>
        /// rules/cb-ready-vs-charge-ai (D3 (a), CMB-273) and -ui. AI: an orc with a longspear (10-ft. reach, can be set
        /// against a charge) faces the hero 17 squares away; the hero (speed 50 ft., no armor) could charge it, the orc can
        /// neither charge (12 squares at most, 15 needed with its 10-ft. reach) nor close and attack, so the AI orc readies an attack (AiReadyChoice.ChooseSetAgainstCharge). Ui: the hero holds the longspear and
        /// readies through the Ready panel; the orc charges it from 10 squares and the hero takes the readied attack at the
        /// prompt. The readied hit (d20 forced to 15) on the charging creature deals double damage (PHB p.116-121, p.134).
        /// </summary>
        private static ScenarioDef ReadyVsChargeAi(bool ui)
        {
            string readier = ui ? "hero" : "orc";
            string charger = ui ? "orc" : "hero";
            ScenarioBuilder b = Ready17(ui ? "rules/cb-ready-vs-charge-ai-ui" : "rules/cb-ready-vs-charge-ai",
                    ui ? "A Ui hero sets its longspear through the Ready panel and takes the readied hit on the charging orc: double damage (CMB-273)"
                       : "An AI orc with a longspear readies against the hero's likely charge; the readied hit deals double damage (D3, CMB-273)")
                .Covers("CMB-273", "PHB p.116-121", "PHB p.134")
                .MaxRounds(1)
                .Force(20, 15, null, -1);
            if (ui)
            {
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 5, 10, Control.Ui)
                    .Npc("orc", "orc_warrior", 15, 10, Control.Scripted)
                    .Tweak("hero", c => { Ready(c); WieldLongspear(c); })
                    .Tweak("orc", Sturdy)
                    .Initiative("hero", "orc")
                    .Turn("hero", 1, Step.Ready(ReadyTrigger.EnemyEntersThreatenedSquare, ReadiedActionKind.Attack), Step.EndTurn())
                    .Turn("orc", 1,
                        Step.Assert("the hero readied", ctx => NoteReadied(ctx, "hero", "readied")),
                        Step.Charge("hero"));
            }
            else
            {
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 18, 10, Control.Scripted)
                    .Npc("orc", "orc_warrior", 1, 10, Control.Ai)
                    .Information(InformationMode.Open) // under fair information nobody sees that a man can run 50 ft. (batch 17 step 19)
                    .Tweak("hero", c => { Ready(c); RulesScenarios.StripArmor(c); c.Stats.BaseSpeed = 10; })
                    .Tweak("orc", c => { Sturdy(c); WieldLongspear(c); })
                    .Initiative("orc", "hero")
                    .Turn("hero", 1,
                        Step.Assert("the orc stayed and readied", ctx =>
                        {
                            CharacterController o = ctx.Get("orc");
                            Fact(ctx, "orc.readied", o.ReadiedAction != null && o.ReadiedAction.Kind == ReadiedActionKind.Attack);
                            Fact(ctx, "orc.pos", Pos(o));
                            return true;
                        }),
                        Step.Charge("orc"));
            }
            b = b.Expect("The fixture holds", Expect.AssertsPass())
                .Expect("One readied attack on the charging creature", ReadiedAttackCount(readier, charger, 1, 1))
                .Expect("It hits with double damage: two weapon damage rolls (PHB p.116-121, p.134)", v =>
                {
                    TraceEvent atk = v.Attacks(readier, charger, false, 1).FirstOrDefault();
                    if (atk == null) return ExpectResult.Fail("no readied attack");
                    return atk.Bool("hit") && atk.Int("dmgRolls") == 2 ? ExpectResult.Pass("hit, 2 rolls", atk.Seq)
                        : ExpectResult.Fail("hit " + atk.Bool("hit") + ", rolls " + atk.Int("dmgRolls"), atk.Seq);
                });
            if (ui)
                b = b.Expect("The Ui hero took it at the prompt", PromptAnswered("hero", "Take", 1));
            else
                b = b.Expect("The AI orc readied and stayed in its square; it was asked nothing", Expect.All(FactIs("orc.readied", true), FactIs("orc.pos", "1,10"), NoPrompt()));
            return b.Build();
        }

        /// <summary>
        /// rules/cb-ready-counterspell-ai (D3 (c), SPL-047) and -ui: an AI mage (magic missile in a slot, 10 ranks in
        /// Spellcraft) faces the hero, a wizard 9 with magic missile (five missiles). The counterspell's worth (the hero's
        /// magic missile times the chance to identify it, PHB p.170) is above the mage's own magic missile, so the mage readies
        /// a counterspell naming the hero (AIService.TryAIReadyCounterspell through the ready entry). The hero casts magic
        /// missile at it (Scripted, or Ui through the spell menu): the Spellcraft identification (forced 20) and the mage's
        /// own magic missile counter it; the mage is unharmed.
        /// </summary>
        private static ScenarioDef ReadyCounterspellAi(bool ui)
        {
            return Ready17(ui ? "rules/cb-ready-counterspell-ai-ui" : "rules/cb-ready-counterspell-ai",
                    (ui ? "A Ui hero's" : "A Scripted hero's") + " magic missile is countered by the counterspell the AI mage readied (D3, SPL-047; PHB p.170)")
                .Covers("SPL-047", "PHB p.170")
                .Information(InformationMode.Open) // under fair information it must have seen the hero cast first: rules/fs-ai-counterspell-after-cast
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Wizard("Hero", 9)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("mage", "neutral_mage_test", 12, 10, Control.Ai)
                .Tweak("hero", c => { Sturdy(c); PrepareOnly(c, 1, SpellNames.MAGIC_MISSILE); })
                .Tweak("mage", c =>
                {
                    Sturdy(c);
                    SpellcastingComponent sc = c.Spellcasting;
                    if (sc != null && sc.SpellSlots != null)
                        foreach (SpellSlot slot in sc.SpellSlots)
                            if (slot != null)
                                slot.PreparedSpell = null;
                    CastPipelineScenarios.AddWizardSlot(c, 1, SpellNames.MAGIC_MISSILE);
                    GiveSpellcraft(c, 10);
                })
                .Initiative("mage", "hero")
                .Force(20, 20, "Counterspell Spellcraft check", -1)
                .Turn("hero", 1,
                    Step.Assert("before", ctx =>
                    {
                        CharacterController m = ctx.Get("mage");
                        Fact(ctx, "mage.counter", m.ReadiedAction != null && m.ReadiedAction.Kind == ReadiedActionKind.Counterspell
                                                  && ReferenceEquals(m.ReadiedAction.Watched, ctx.Get("hero")));
                        Fact(ctx, "mage.hp.before", m.Stats.CurrentHP);
                        return true;
                    }),
                    Step.Cast(SpellNames.MAGIC_MISSILE, "mage"),
                    Step.Assert("after", ctx => { Fact(ctx, "mage.hp.after", ctx.Get("mage").Stats.CurrentHP); return true; }),
                    Step.EndTurn())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The AI mage readied a counterspell naming the hero", Expect.All(FactIs("mage.counter", true), LogLines("readies an action: counterspell", 1)))
                .Expect("The readied counterspell triggers once and identifies the spell", Expect.All(LogLines("readied counterspell triggers", 1), LogLines("identifies Magic Missile", 1)))
                .Expect("The spell is countered: the mage is unharmed", v =>
                    FactInt(v, "mage.hp.before") == FactInt(v, "mage.hp.after") ? ExpectResult.Pass("unharmed") : ExpectResult.Fail("the magic missile landed"))
                .Build();
        }

        /// <summary>
        /// rules/cb-ready-panel-approach-ui and rules/cb-ready-panel-decline-ui (D1): the Ui hero readies an attack through the
        /// Ready panel (attack, the threatened-square trigger); the Scripted orc walks up and attacks it. Take: the readied
        /// attack is made as the orc arrives, before the orc's attack, and the action is spent. Decline: no readied attack, the
        /// prompt is not asked again in that turn, the action stays readied through the orc's turn and lapses at the hero's
        /// next turn (PHB p.160).
        /// </summary>
        private static ScenarioDef ReadyPanelApproach(bool take)
        {
            ScenarioBuilder b = Ready17(take ? "rules/cb-ready-panel-approach-ui" : "rules/cb-ready-panel-decline-ui",
                    take ? "A Ui hero readies through the Ready panel and takes its readied attack as the orc comes in reach (D1)"
                         : "A Ui hero declines its readied attack at the prompt: it stays readied, then lapses (D1; PHB p.160)")
                .MaxRounds(take ? 1 : 2)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, Control.Ui)
                .Npc("orc", "orc_warrior", 14, 10, Control.Scripted)
                .Tweak("hero", Ready)
                .Tweak("orc", Sturdy)
                .Initiative("hero", "orc")
                .Turn("hero", 1,
                    Step.Ready(ReadyTrigger.EnemyEntersThreatenedSquare, ReadiedActionKind.Attack),
                    Step.Assert("readied", ctx => NoteReadied(ctx, "hero", "readied")),
                    Step.EndTurn())
                .Turn("orc", 1,
                    Step.Move(11, 10),
                    Step.Assert("after the move", ctx => NoteReadied(ctx, "hero", "after")),
                    Step.Attack("hero"),
                    Step.EndTurn());
            if (!take)
                b = b.ReadiedActionAnswer("hero", false)
                    .Turn("hero", 2, Step.Assert("lapsed", ctx => NoteReadied(ctx, "hero", "r2")), Step.EndTurn())
                    .Turn("orc", 2, Step.EndTurn());
            b = b.Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The panel's ready step is done and the attack readied", Expect.All(Expect.StepStatus("hero", 1, "Ready", 0, "done"), FactIs("hero.readied", true)));
            if (take)
                return b.Expect("Taken at the prompt once", PromptAnswered("hero", "Take", 1))
                    .Expect("One readied attack on the orc, before the orc's attack; the action is spent", v =>
                    {
                        TraceEvent readied = v.Attacks("hero", "orc", false, 1).FirstOrDefault();
                        TraceEvent own = v.Attacks("orc", "hero", false, 1).FirstOrDefault();
                        bool ok = v.Attacks("hero", "orc", false, 1).Count == 1 && readied != null && (own == null || readied.Seq < own.Seq);
                        return ok ? ExpectResult.Pass("readied first") : ExpectResult.Fail("count or order wrong");
                    })
                    .Expect("The readied action is spent", FactIs("hero.after", false))
                    .Build();
            return b.Expect("Declined at the prompt once (not asked again that turn)", PromptAnswered("hero", "Decline", 1))
                .Expect("No readied attack; the action stays readied through the orc's turn", Expect.All(ReadiedAttackCount("hero", "orc", 1, 0), LogLines("readied action triggers", 0), FactIs("hero.after", true)))
                .Expect("It lapses at the hero's next turn", Expect.All(FactIs("hero.r2", false), LogLines("readied action \\(.*\\) lapses", 1)))
                .Build();
        }

        /// <summary>
        /// rules/cb-ready-panel-disrupt-caster-ui (D1, the deferred AI cast): the Ui hero, an archer, readies a shot through
        /// the Ready panel for when the mage casts (the cast trigger, the mage named). The Scripted mage casts magic missile at
        /// it: the cast waits for the prompt before it starts (GameManager.RunDeferredReadiedCast), the hero takes the shot
        /// (d20 15, a hit), the mage fails the Concentration check (forced 1; PHB p.70) and magic missile is lost.
        /// </summary>
        private static ScenarioDef ReadyPanelDisruptCaster()
        {
            return Ready17("rules/cb-ready-panel-disrupt-caster-ui", "A Ui archer's readied shot, taken at the prompt, disrupts the mage's magic missile before it starts (D1; PHB p.70)")
                .Covers("PHB p.70")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 5, 10, Control.Ui)
                .Npc("mage", "neutral_mage_test", 12, 10, Control.Scripted)
                .Tweak("hero", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                .Tweak("mage", c => { Sturdy(c); CastPipelineScenarios.AddWizardSlot(c, 1, SpellNames.MAGIC_MISSILE); })
                .Initiative("hero", "mage")
                .Force(20, 1, "Readied damage Concentration", -1)
                .Force(20, 15, null, -1)
                .Turn("hero", 1, Step.Ready(ReadyTrigger.CreatureCasts, ReadiedActionKind.Attack, "mage"), Step.EndTurn())
                .Turn("mage", 1,
                    Step.Assert("before", ctx =>
                    {
                        Fact(ctx, "hero.hp.before", ctx.Get("hero").Stats.CurrentHP);
                        Fact(ctx, "mm.before", UnusedSlotsWith(ctx.Get("mage"), SpellNames.MAGIC_MISSILE));
                        return true;
                    }),
                    Step.Cast(SpellNames.MAGIC_MISSILE, "hero"),
                    Step.Assert("after", ctx =>
                    {
                        Fact(ctx, "hero.hp.after", ctx.Get("hero").Stats.CurrentHP);
                        Fact(ctx, "mm.after", UnusedSlotsWith(ctx.Get("mage"), SpellNames.MAGIC_MISSILE));
                        return true;
                    }),
                    Step.EndTurn())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The panel's ready step is done", Expect.StepStatus("hero", 1, "Ready", 0, "done"))
                .Expect("Taken at the prompt once", PromptAnswered("hero", "Take", 1))
                .Expect("One readied shot at the mage, a hit", v =>
                {
                    List<TraceEvent> atks = v.Attacks("hero", "mage", false, 1);
                    return atks.Count == 1 && atks[0].Bool("hit") && atks[0].Bool("ranged") ? ExpectResult.Pass("1 ranged hit", atks[0].Seq)
                        : ExpectResult.Fail(atks.Count + " attack(s)");
                })
                .Expect("The mage fails the Concentration check for the readied damage (PHB p.70)", LogLines("fails the DC \\d+ concentration check while damaged by a readied action", 1))
                .Expect("Magic missile is lost: the hero is unharmed and the slot is spent", v =>
                {
                    int before = FactInt(v, "hero.hp.before"), after = FactInt(v, "hero.hp.after");
                    int mmBefore = FactInt(v, "mm.before"), mmAfter = FactInt(v, "mm.after");
                    string d = "hero hp " + before + " -> " + after + ", slots " + mmBefore + " -> " + mmAfter;
                    return before == after && mmBefore == 1 && mmAfter == 0 ? ExpectResult.Pass(d) : ExpectResult.Fail(d);
                })
                .Build();
        }

        /// <summary>
        /// rules/cb-ready-panel-counterspell-ui (D1, SPL-047): the Ui hero, a wizard 3 with magic missile and 6 ranks in
        /// Spellcraft, readies a counterspell through the Ready panel (counterspell, the mage named). The Scripted mage casts
        /// magic missile at it; the hero takes the counterspell at the prompt, identifies the spell (forced 20) and counters
        /// it with its own magic missile (PHB p.170): the hero is unharmed, both slots spent.
        /// </summary>
        private static ScenarioDef ReadyPanelCounterspell()
        {
            return Ready17("rules/cb-ready-panel-counterspell-ui", "A Ui wizard's readied counterspell, taken at the prompt, counters the mage's magic missile (D1, SPL-047; PHB p.170)")
                .Covers("SPL-047", "PHB p.170")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Wizard("Hero", 3)), 5, 10, Control.Ui)
                .Npc("mage", "neutral_mage_test", 12, 10, Control.Scripted)
                .Tweak("hero", c => { Sturdy(c); PrepareOnly(c, 1, SpellNames.MAGIC_MISSILE); GiveSpellcraft(c, 6); })
                .Tweak("mage", c => { Sturdy(c); CastPipelineScenarios.AddWizardSlot(c, 1, SpellNames.MAGIC_MISSILE); })
                .Initiative("hero", "mage")
                .Force(20, 20, "Counterspell Spellcraft check", -1)
                .Turn("hero", 1,
                    Step.Ready(ReadyTrigger.CreatureCasts, ReadiedActionKind.Counterspell, "mage"),
                    Step.Assert("readied", ctx => NoteReadied(ctx, "hero", "readied")),
                    Step.EndTurn())
                .Turn("mage", 1,
                    Step.Assert("before", ctx =>
                    {
                        Fact(ctx, "hero.hp.before", ctx.Get("hero").Stats.CurrentHP);
                        Fact(ctx, "mm.before", UnusedSlotsWith(ctx.Get("hero"), SpellNames.MAGIC_MISSILE) + "|" + UnusedSlotsWith(ctx.Get("mage"), SpellNames.MAGIC_MISSILE));
                        return true;
                    }),
                    Step.Cast(SpellNames.MAGIC_MISSILE, "hero"),
                    Step.Assert("after", ctx =>
                    {
                        Fact(ctx, "hero.hp.after", ctx.Get("hero").Stats.CurrentHP);
                        Fact(ctx, "mm.after", UnusedSlotsWith(ctx.Get("hero"), SpellNames.MAGIC_MISSILE) + "|" + UnusedSlotsWith(ctx.Get("mage"), SpellNames.MAGIC_MISSILE));
                        return true;
                    }),
                    Step.EndTurn())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The panel's ready step is done and the counterspell readied", Expect.All(Expect.StepStatus("hero", 1, "Ready", 0, "done"), FactIs("hero.readied", true)))
                .Expect("Taken at the prompt once", PromptAnswered("hero", "Take", 1))
                .Expect("The readied counterspell triggers once and identifies the spell", Expect.All(LogLines("readied counterspell triggers", 1), LogLines("identifies Magic Missile", 1)))
                .Expect("The spell is countered: the hero is unharmed", v =>
                    FactInt(v, "hero.hp.before") == FactInt(v, "hero.hp.after") ? ExpectResult.Pass("unharmed") : ExpectResult.Fail("the magic missile landed"))
                .Expect("Both magic missile slots are spent (PHB p.170)", Expect.All(FactIs("mm.before", "1|1"), FactIs("mm.after", "0|0")))
                .Build();
        }

        /// <summary>
        /// rules/cb-ready-decline-reasked-ui (step 17 review; PHB p.160; the decline's scope, delegated RAW reading 2026-12-20):
        /// the Ui hero readies an attack for an enemy entering a square it threatens; the Scripted orc walks straight down the
        /// column beside it, entering three threatened squares in one move. Each new square meets the trigger again, so the
        /// hero (who declines every time) is asked three times; no readied attack is made and the action stays readied.
        /// </summary>
        private static ScenarioDef ReadyDeclineReasked()
        {
            return Ready17("rules/cb-ready-decline-reasked-ui", "A Ui hero who declines its readied attack is asked again at each new threatened square the orc enters (PHB p.160)")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, Control.Ui)
                .Npc("orc", "orc_warrior", 11, 7, Control.Scripted)
                .Tweak("hero", Ready)
                .Tweak("orc", Sturdy)
                .Initiative("hero", "orc")
                .ReadiedActionAnswer("hero", false)
                .Turn("hero", 1, Step.Ready(ReadyTrigger.EnemyEntersThreatenedSquare, ReadiedActionKind.Attack), Step.EndTurn())
                .Turn("orc", 1,
                    Step.Move(11, 11),
                    Step.Assert("after the move", ctx => { Fact(ctx, "orc.pos", Pos(ctx.Get("orc"))); return NoteReadied(ctx, "hero", "after"); }),
                    Step.EndTurn())
                .Expect("The fixture holds: the orc walked down the column", Expect.All(Expect.AssertsPass(), FactIs("orc.pos", "11,11")))
                .Expect("Asked at each of the three threatened squares, declined each time", PromptAnswered("hero", "Decline", 3))
                .Expect("No readied attack; the action stays readied", Expect.All(LogLines("readied action triggers", 0), FactIs("hero.after", true)))
                .Build();
        }

        /// <summary>Starts a grapple of <paramref name="grappler"/> with <paramref name="held"/> (CharacterController.EstablishGrappleWith, the fixture's shortcut; TST-006).</summary>
        private static bool StartGrapple(ScenarioContext ctx, string grappler, string held)
        {
            System.Reflection.MethodInfo establish = typeof(CharacterController).GetMethod("EstablishGrappleWith",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (establish == null)
                return false;
            establish.Invoke(ctx.Get(grappler), new object[] { ctx.Get(held) });
            return ctx.Get(held).IsGrappling();
        }

        /// <summary>
        /// rules/cb-ready-refused-while-grappling (AI) and -ui (step 17 review; PHB p.156: a grappler's actions do not include
        /// Ready; ReadyRules.StartRefusal). AI: the hero, a wizard 9 with magic missile and a strong grip, grapples the AI
        /// mage (magic missile in a slot, 10 ranks in Spellcraft), which would ready a counterspell against it out of a
        /// grapple (rules/cb-ready-counterspell-ai); grappling, it readies nothing. Ui: an orc grapples the Ui hero, whose
        /// Ready button is refused, nothing spent.
        /// </summary>
        private static ScenarioDef ReadyRefusedWhileGrappling(bool ui)
        {
            ScenarioBuilder b = Ready17(ui ? "rules/cb-ready-refused-while-grappling-ui" : "rules/cb-ready-refused-while-grappling",
                    ui ? "A grappled Ui hero's Ready is refused (PHB p.156)" : "A grappled AI mage readies no counterspell (PHB p.156)")
                .Covers("PHB p.156")
                .MaxRounds(1);
            if (ui)
            {
                return b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 5, 10, Control.Ui)
                    .Npc("orc", "orc_warrior", 6, 10, Control.Scripted)
                    .Tweak("hero", Sturdy)
                    .Tweak("orc", Sturdy)
                    .Initiative("orc", "hero")
                    .Turn("orc", 1, Step.Assert("the orc grapples the hero", ctx => { Fact(ctx, "hero.grappling", StartGrapple(ctx, "orc", "hero")); return true; }), Step.EndTurn())
                    .Turn("hero", 1,
                        Step.Ready(ReadyTrigger.EnemyEntersThreatenedSquare, ReadiedActionKind.Attack),
                        Step.Assert("after", ctx =>
                        {
                            CharacterController h = ctx.Get("hero");
                            Fact(ctx, "hero.readied", h.ReadiedAction != null);
                            Fact(ctx, "hero.standard", h.Actions != null && h.Actions.HasStandardAction);
                            return true;
                        }),
                        Step.EndTurn())
                    .Expect("The fixture holds: the hero is grappling", Expect.All(Expect.AssertsPass(), FactIs("hero.grappling", true)))
                    .Expect("The Ready button is refused (PHB p.156)", Expect.All(Expect.StepStatus("hero", 1, "Ready", 0, "refused"), LogLines("cannot ready an action now", 1)))
                    .Expect("Nothing readied, the standard action kept", Expect.All(FactIs("hero.readied", false), FactIs("hero.standard", true), LogLines("readies an action", 0)))
                    .Build();
            }
            return b.Pc("hero", ActorSource.Stats(() => Wizard("Hero", 9)), 5, 10, Control.Scripted)
                .Npc("mage", "neutral_mage_test", 6, 10, Control.Ai)
                .Tweak("hero", c => { Sturdy(c); PrepareOnly(c, 1, SpellNames.MAGIC_MISSILE); c.Stats.STR = 30; })
                .Tweak("mage", c =>
                {
                    Sturdy(c);
                    SpellcastingComponent sc = c.Spellcasting;
                    if (sc != null && sc.SpellSlots != null)
                        foreach (SpellSlot slot in sc.SpellSlots)
                            if (slot != null)
                                slot.PreparedSpell = null;
                    CastPipelineScenarios.AddWizardSlot(c, 1, SpellNames.MAGIC_MISSILE);
                    GiveSpellcraft(c, 10);
                })
                .Initiative("hero", "mage")
                .Turn("hero", 1,
                    Step.Assert("the hero grapples the mage", ctx =>
                    {
                        Fact(ctx, "mage.grappling", StartGrapple(ctx, "hero", "mage"));
                        Fact(ctx, "mage.weaker", ctx.Get("mage").GetGrappleModifier() < ctx.Get("hero").GetGrappleModifier());
                        return true;
                    }),
                    Step.EndTurn())
                .Expect("The fixture holds: the mage is grappling and the weaker grappler", Expect.All(Expect.AssertsPass(), FactIs("mage.grappling", true), FactIs("mage.weaker", true)))
                .Expect("The mage's turn is taken", TurnsAre("r1:hero r1:mage"))
                .Expect("The grappling mage readies nothing (PHB p.156)", LogLines("readies an action", 0))
                .Build();
        }

        // -- Step 16 review: a readied action that stops the trigger's creature (PHB p.160: it goes on only if it still can;
        // ReadyRules.TriggerActorStopped) and the drops inside a trigger (CORE-012). A second party member ("ally", after
        // the hero in the order) keeps the fight going and records the hero's state on its turn, which shows the hero's turn
        // ended without a stall. --

        /// <summary>Every saving throw of <paramref name="c"/> fails (an untyped -30; a natural 20 is never forced).</summary>
        private static void SavesFail(CharacterController c)
            => c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, -30, "scenario save tweak");

        /// <summary>The ally's record of the hero (its turn comes after the hero's): out of the fight, dazed, square.</summary>
        private static bool NoteHeroAfter(ScenarioContext ctx)
        {
            CharacterController h = ctx.Get("hero");
            Fact(ctx, "hero.down", CombatEndRules.IsOutOfFight(h));
            Fact(ctx, "hero.dazed", h.HasCondition(CombatConditionType.Dazed));
            Fact(ctx, "hero.pos", Pos(h));
            return true;
        }

        private static ScenarioBuilder ReadyStop16(string name, bool ui, string desc)
            => Ready16(ReadyId(name, ui), ui, desc).Covers("CORE-012", "PHB p.160");

        /// <summary>
        /// rules/cb-ready-daze-on-cast(-ui) (T2): a mage readies Daze for when the hero (a wizard 3) casts; the hero casts magic
        /// missile at it. Daze (the hero's Will save fails) leaves the hero dazed, so the casting is not made: the slot is
        /// kept, the mage is unharmed and the hero's turn ends (PHB p.160, p.217).
        /// </summary>
        private static ScenarioDef ReadyDazeOnCast(bool ui)
        {
            return ReadyStop16("ready-daze-on-cast", ui, "a mage's readied Daze leaves the casting hero dazed: no casting, slot kept (T2; PHB p.160, p.217)")
                .Covers("PHB p.217")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Wizard("Hero", 3)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 2)), 3, 3, Control.Scripted)
                .Npc("mage", "neutral_mage_test", 10, 10, Control.Scripted)
                .Tweak("hero", c => { Sturdy(c); PrepareOnly(c, 1, SpellNames.MAGIC_MISSILE); SavesFail(c); })
                .Tweak("mage", Sturdy)
                .Initiative("mage", "hero", "ally")
                .Force(20, 2, null, -1)
                .Turn("mage", 1,
                    Step.Ready(ReadyTrigger.CreatureCasts, ReadiedActionKind.CastSpell, "hero", SpellNames.DAZE),
                    Step.Assert("before", ctx =>
                    {
                        Fact(ctx, "mage.hp.before", ctx.Get("mage").Stats.CurrentHP);
                        Fact(ctx, "mm.before", UnusedSlotsWith(ctx.Get("hero"), SpellNames.MAGIC_MISSILE));
                        return true;
                    }),
                    Step.EndTurn())
                .Turn("hero", 1, Step.Cast(SpellNames.MAGIC_MISSILE, "mage"))
                .Turn("ally", 1,
                    Step.Assert("after", ctx =>
                    {
                        Fact(ctx, "mage.hp.after", ctx.Get("mage").Stats.CurrentHP);
                        Fact(ctx, "mm.after", UnusedSlotsWith(ctx.Get("hero"), SpellNames.MAGIC_MISSILE));
                        return NoteHeroAfter(ctx);
                    }),
                    Step.Pass())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The ready step is done", Expect.StepStatus("mage", 1, "Ready", 0, "done"))
                .Expect("One trigger line", LogLines("readied action triggers", 1))
                .Expect("The hero is dazed (PHB p.217)", FactIs("hero.dazed", true))
                .Expect("Its casting is not made: the mage is unharmed and the slot kept", v =>
                {
                    string d = "mage hp " + FactOf(v, "mage.hp.before") + " -> " + FactOf(v, "mage.hp.after") + ", slots " + FactOf(v, "mm.before") + " -> " + FactOf(v, "mm.after");
                    return FactOf(v, "mage.hp.before") == FactOf(v, "mage.hp.after") && FactOf(v, "mm.before") == "1" && FactOf(v, "mm.after") == "1"
                        ? ExpectResult.Pass(d) : ExpectResult.Fail(d);
                })
                .Expect("The hero's turn ends; the ally's comes", TurnsAre("r1:mage r1:hero r1:ally"))
                .Build();
        }

        /// <summary>
        /// rules/cb-ready-daze-on-attack(-ui) (T3): a mage readies Daze for when the hero attacks; the hero attacks an idle
        /// orc beside it. Dazed (its Will save fails), the hero makes no attack and its turn ends (PHB p.160, p.217).
        /// </summary>
        private static ScenarioDef ReadyDazeOnAttack(bool ui)
        {
            return ReadyStop16("ready-daze-on-attack", ui, "a mage's readied Daze leaves the attacking hero dazed: no attack (T3; PHB p.160, p.217)")
                .Covers("PHB p.217")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 11, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 2)), 3, 3, Control.Scripted)
                .Npc("mage", "neutral_mage_test", 14, 12, Control.Scripted)
                .Npc("orc", "orc_warrior", 10, 10, Control.Idle)
                .Tweak("hero", c => { Ready(c); SavesFail(c); })
                .Tweak("mage", Sturdy)
                .Tweak("orc", Sturdy)
                .Initiative("mage", "hero", "ally", "orc")
                .Force(20, 2, null, -1)
                .Turn("mage", 1, Step.Ready(ReadyTrigger.CreatureAttacks, ReadiedActionKind.CastSpell, "hero", SpellNames.DAZE), Step.EndTurn())
                .Turn("hero", 1, Step.Attack("orc"))
                .Turn("ally", 1, Step.Assert("after", NoteHeroAfter), Step.Pass())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The ready step is done", Expect.StepStatus("mage", 1, "Ready", 0, "done"))
                .Expect("One trigger line", LogLines("readied action triggers", 1))
                .Expect("The hero is dazed and makes no attack (PHB p.160)", Expect.All(FactIs("hero.dazed", true), ReadiedAttackCount("hero", "orc", 1, 0)))
                .Expect("The hero's turn ends; the ally's comes", TurnsAre("r1:mage r1:hero r1:ally r1:orc"))
                .Build();
        }

        /// <summary>
        /// rules/cb-ready-daze-stops-charge(-ui) (T1 at the move's end): a mage with a quarterstaff readies Daze for an enemy
        /// entering a square it threatens; the hero charges it from 6 squares. In the charge's last square Daze (cast
        /// defensively beside the hero, the forced d20 making the Concentration check) leaves the hero dazed, so the charge is
        /// interrupted and makes no attack (PHB p.154, p.160).
        /// </summary>
        private static ScenarioDef ReadyDazeStopsCharge(bool ui)
        {
            return ReadyStop16("ready-daze-stops-charge", ui, "a readied Daze at the charge's last square stops the charge: no attack (T1; PHB p.154, p.160)")
                .Covers("PHB p.154", "PHB p.217")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 16, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 2)), 3, 3, Control.Scripted)
                .Npc("mage", "neutral_mage_test", 10, 10, Control.Scripted)
                .Tweak("hero", c => { Ready(c); SavesFail(c); })
                .Tweak("mage", c => { Sturdy(c); WieldMelee(c, ItemID.WeaponQuarterstaff); })
                .Initiative("mage", "hero", "ally")
                // Every d20 is 15: the mage's defensive casting beside the hero succeeds (15 + 4 against DC 15, PHB p.70,
                // p.140), the hero's Will save fails (SavesFail), and a charge attack, if one were made, would hit.
                .Force(20, 15, null, -1)
                .Turn("mage", 1,
                    Step.Ready(ReadyTrigger.EnemyEntersThreatenedSquare, ReadiedActionKind.CastSpell, null, SpellNames.DAZE),
                    Step.Assert("before", ctx => { Fact(ctx, "mage.hp.before", ctx.Get("mage").Stats.CurrentHP); return true; }),
                    Step.EndTurn())
                .Turn("hero", 1, Step.Charge("mage"))
                .Turn("ally", 1, Step.Assert("after", ctx => { Fact(ctx, "mage.hp.after", ctx.Get("mage").Stats.CurrentHP); return NoteHeroAfter(ctx); }), Step.Pass())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The ready step is done", Expect.StepStatus("mage", 1, "Ready", 0, "done"))
                .Expect("One trigger line", LogLines("readied action triggers", 1))
                .Expect("The hero is dazed beside the mage", Expect.All(FactIs("hero.dazed", true),
                    v => { string p = FactOf(v, "hero.pos"); return p != null && p.StartsWith("11,") ? ExpectResult.Pass(p) : ExpectResult.Fail("at " + p); }))
                .Expect("The charge is interrupted and makes no attack", Expect.All(LogLines("charge is interrupted", 1), ReadiedAttackCount("hero", "mage", 1, 0)))
                .Expect("The mage is unharmed", v => FactOf(v, "mage.hp.before") == FactOf(v, "mage.hp.after") ? ExpectResult.Pass("unharmed") : ExpectResult.Fail("hit"))
                .Expect("The hero's turn ends; the ally's comes", TurnsAre("r1:mage r1:hero r1:ally"))
                .Build();
        }

        /// <summary>
        /// rules/cb-ready-drops-caster(-ui) (T2, CORE-012): an orc archer readies a shot for when the hero (a wizard 3 at 1 hit
        /// point) casts; the hero casts magic missile. The arrow (d20 15, d8 8) drops the hero before the casting: no missile,
        /// the slot kept, the hero's turn ends and the ally's comes (the fight goes on).
        /// </summary>
        private static ScenarioDef ReadyDropsCaster(bool ui)
        {
            return ReadyStop16("ready-drops-caster", ui, "a readied arrow drops the casting hero: no casting, slot kept, the fight goes on (T2; CORE-012)")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Wizard("Hero", 3)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 2)), 3, 3, Control.Scripted)
                .Npc("orc", "orc_warrior", 12, 10, Control.Scripted)
                .Tweak("hero", c => PrepareOnly(c, 1, SpellNames.MAGIC_MISSILE))
                .Tweak("orc", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                .Initiative("orc", "hero", "ally")
                .Force(20, 15, null, -1)
                .Force(8, 8, null, -1)
                .Turn("orc", 1,
                    Step.Assert("the hero is at 1 hp", ctx =>
                    {
                        ctx.Get("hero").Stats.CurrentHP = 1;
                        Fact(ctx, "orc.hp.before", ctx.Get("orc").Stats.CurrentHP);
                        Fact(ctx, "mm.before", UnusedSlotsWith(ctx.Get("hero"), SpellNames.MAGIC_MISSILE));
                        return true;
                    }),
                    Step.Ready(ReadyTrigger.CreatureCasts, ReadiedActionKind.Attack, "hero"),
                    Step.EndTurn())
                .Turn("hero", 1, Step.Cast(SpellNames.MAGIC_MISSILE, "orc"))
                .Turn("ally", 1,
                    Step.Assert("after", ctx =>
                    {
                        Fact(ctx, "orc.hp.after", ctx.Get("orc").Stats.CurrentHP);
                        Fact(ctx, "mm.after", UnusedSlotsWith(ctx.Get("hero"), SpellNames.MAGIC_MISSILE));
                        return NoteHeroAfter(ctx);
                    }),
                    Step.Pass())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The ready step is done", Expect.StepStatus("orc", 1, "Ready", 0, "done"))
                .Expect("One readied shot at the hero", ReadiedAttackCount("orc", "hero", 1, 1))
                .Expect("The hero is down", FactIs("hero.down", true))
                .Expect("No missile: the orc is unharmed and the slot kept", v =>
                {
                    string d = "orc hp " + FactOf(v, "orc.hp.before") + " -> " + FactOf(v, "orc.hp.after") + ", slots " + FactOf(v, "mm.before") + " -> " + FactOf(v, "mm.after");
                    return FactOf(v, "orc.hp.before") == FactOf(v, "orc.hp.after") && FactOf(v, "mm.before") == "1" && FactOf(v, "mm.after") == "1"
                        ? ExpectResult.Pass(d) : ExpectResult.Fail(d);
                })
                .Expect("The hero's turn ends; the ally's comes; the fight goes on", Expect.All(TurnsAre("r1:orc r1:hero r1:ally"), Expect.Outcome(Outcome.Stalemate)))
                .Build();
        }

        /// <summary>
        /// rules/cb-ready-drops-attacker(-ui) (T3, CORE-012): an orc readies an attack for when the hero (1 hit point) attacks;
        /// the hero attacks it. The readied attack (d20 15) drops the hero first: no attack by the hero, its turn ends and the
        /// ally's comes.
        /// </summary>
        private static ScenarioDef ReadyDropsAttacker(bool ui)
        {
            return ReadyStop16("ready-drops-attacker", ui, "a readied attack drops the attacking hero: no attack, the fight goes on (T3; CORE-012)")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 11, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 2)), 3, 3, Control.Scripted)
                .Npc("orc", "orc_warrior", 10, 10, Control.Scripted)
                .Tweak("hero", RulesScenarios.StripOffHand)
                .Tweak("orc", Sturdy)
                .Initiative("orc", "hero", "ally")
                .Force(20, 15, null, -1)
                .Turn("orc", 1,
                    Step.Assert("the hero is at 1 hp", ctx => { ctx.Get("hero").Stats.CurrentHP = 1; return true; }),
                    Step.Ready(ReadyTrigger.CreatureAttacks, ReadiedActionKind.Attack, "hero"),
                    Step.EndTurn())
                .Turn("hero", 1, Step.Attack("orc"))
                .Turn("ally", 1, Step.Assert("after", NoteHeroAfter), Step.Pass())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("One readied attack on the hero; the hero is down and makes no attack", Expect.All(
                    ReadiedAttackCount("orc", "hero", 1, 1), FactIs("hero.down", true), ReadiedAttackCount("hero", "orc", 1, 0)))
                .Expect("The hero's turn ends; the ally's comes; the fight goes on", Expect.All(TurnsAre("r1:orc r1:hero r1:ally"), Expect.Outcome(Outcome.Stalemate)))
                .Build();
        }

        /// <summary>
        /// rules/cb-ready-drops-tripper(-ui) (T3 on a maneuver, CORE-012): as cb-ready-drops-attacker, but the hero tries to
        /// trip the orc. The readied attack drops it before the trip: no trip, its turn ends and the ally's comes.
        /// </summary>
        private static ScenarioDef ReadyDropsTripper(bool ui)
        {
            return ReadyStop16("ready-drops-tripper", ui, "a readied attack drops the hero before its trip: no trip, the fight goes on (T3; CORE-012)")
                .Covers("PHB p.158")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 11, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 2)), 3, 3, Control.Scripted)
                .Npc("orc", "orc_warrior", 10, 10, Control.Scripted)
                .Tweak("hero", RulesScenarios.StripOffHand)
                .Tweak("orc", Sturdy)
                .Initiative("orc", "hero", "ally")
                .Force(20, 15, null, -1)
                .Turn("orc", 1,
                    Step.Assert("the hero is at 1 hp", ctx => { ctx.Get("hero").Stats.CurrentHP = 1; return true; }),
                    Step.Ready(ReadyTrigger.CreatureAttacks, ReadiedActionKind.Attack, "hero"),
                    Step.EndTurn())
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Trip, "orc"))
                .Turn("ally", 1, Step.Assert("after", NoteHeroAfter), Step.Pass())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("One readied attack on the hero; the hero is down", Expect.All(ReadiedAttackCount("orc", "hero", 1, 1), FactIs("hero.down", true)))
                .Expect("No trip is made", v => v.Maneuvers("hero", SpecialAttackType.Trip).Count == 0 ? ExpectResult.Pass("none") : ExpectResult.Fail("the hero tripped"))
                .Expect("The hero's turn ends; the ally's comes; the fight goes on", Expect.All(TurnsAre("r1:orc r1:hero r1:ally"), Expect.Outcome(Outcome.Stalemate)))
                .Build();
        }

        /// <summary>
        /// rules/cb-ready-drops-stepper(-ui) (T4 on a 5-foot step, CORE-012): an orc readies an attack for when the hero (1 hit
        /// point) moves; the hero takes a 5-foot step away. The readied attack drops it first: the step is not taken, its
        /// turn ends and the ally's comes.
        /// </summary>
        private static ScenarioDef ReadyDropsStepper(bool ui)
        {
            return ReadyStop16("ready-drops-stepper", ui, "a readied attack drops the hero as it starts a 5-foot step: no step, the fight goes on (T4; CORE-012)")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 11, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 2)), 3, 3, Control.Scripted)
                .Npc("orc", "orc_warrior", 10, 10, Control.Scripted)
                .Tweak("hero", RulesScenarios.StripOffHand)
                .Tweak("orc", Sturdy)
                .Initiative("orc", "hero", "ally")
                .Force(20, 15, null, -1)
                .Turn("orc", 1,
                    Step.Assert("the hero is at 1 hp", ctx => { ctx.Get("hero").Stats.CurrentHP = 1; return true; }),
                    Step.Ready(ReadyTrigger.CreatureMoves, ReadiedActionKind.Attack, "hero"),
                    Step.EndTurn())
                .Turn("hero", 1, Step.FiveFootStep(12, 10))
                .Turn("ally", 1, Step.Assert("after", NoteHeroAfter), Step.Pass())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("One readied attack on the hero; the hero is down where it stood", Expect.All(
                    ReadiedAttackCount("orc", "hero", 1, 1), FactIs("hero.down", true), FactIs("hero.pos", "11,10")))
                .Expect("The hero's turn ends; the ally's comes; the fight goes on", Expect.All(TurnsAre("r1:orc r1:hero r1:ally"), Expect.Outcome(Outcome.Stalemate)))
                .Build();
        }

        /// <summary>
        /// rules/cb-ready-readier-dies(-ui) (CORE-012): an orc archer (1 hit point) beside the hero readies a shot for when the
        /// hero attacks. The hero attacks it: the readied shot provokes the hero's attack of opportunity (PHB p.141), which
        /// kills the archer (d20 15, d8 8) before it shoots; the hero's own attack is then not made (its target is dead) and
        /// the fight goes on against a second orc.
        /// </summary>
        private static ScenarioDef ReadyReadierDies(bool ui)
        {
            return ReadyStop16("ready-readier-dies", ui, "a readier killed by the attack of opportunity its readied shot provokes: no shot, the fight goes on (CORE-012; PHB p.141)")
                .Covers("PHB p.141")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 11, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("archer", "orc_warrior", 10, 10, Control.Scripted)
                .Npc("orc", "orc_warrior", 18, 18, Control.Idle)
                .Tweak("hero", Ready)
                .Tweak("archer", c => Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20))
                .Tweak("orc", Sturdy)
                .Initiative("archer", "hero", "orc")
                .Force(20, 15, null, -1)
                .Force(8, 8, null, -1)
                .Turn("archer", 1,
                    Step.Assert("the archer is at 1 hp", ctx => { ctx.Get("archer").Stats.CurrentHP = 1; return true; }),
                    Step.Ready(ReadyTrigger.CreatureAttacks, ReadiedActionKind.Attack, "hero"),
                    Step.EndTurn())
                .Turn("hero", 1,
                    Step.Attack("archer"),
                    Step.Assert("after", ctx => { Fact(ctx, "archer.dead", ctx.Get("archer").Stats.IsDead); return true; }),
                    Step.EndTurn())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The ready step is done", Expect.StepStatus("archer", 1, "Ready", 0, "done"))
                .Expect("The hero's attack of opportunity on the shooting archer kills it (PHB p.141)", Expect.All(
                    v => v.AoOs("hero", "archer").Count == 1 ? ExpectResult.Pass("1 AoO") : ExpectResult.Fail(v.AoOs("hero", "archer").Count + " AoOs"),
                    FactIs("archer.dead", true)))
                .Expect("The archer's readied shot is not made; the hero makes no attack of its own", Expect.All(
                    ReadiedAttackCount("archer", "hero", 1, 0), ReadiedAttackCount("hero", "archer", 1, 0)))
                .Expect("The fight goes on", Expect.Outcome(Outcome.Stalemate))
                .Build();
        }

        /// <summary>
        /// rules/cb-ready-spell-on-attack(-ui) (T3, a readied spell): a mage readies magic missile for when the hero attacks;
        /// the hero attacks an idle orc. The missiles (automatic hits, two of 1d4+1 at caster level 3) land on the hero before its attack; the mage's
        /// slot is spent (PHB p.160: the readied action is a standard action; the spell resolves at once).
        /// </summary>
        private static ScenarioDef ReadySpellOnAttack(bool ui)
        {
            return Ready16(ReadyId("ready-spell-on-attack", ui), ui, "a mage's readied magic missile lands on the hero just before its attack (T3; PHB p.160)")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 11, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("mage", "neutral_mage_test", 14, 12, Control.Scripted)
                .Npc("orc", "orc_warrior", 10, 10, Control.Idle)
                .Tweak("hero", Ready)
                .Tweak("mage", c => { Sturdy(c); CastPipelineScenarios.AddWizardSlot(c, 1, SpellNames.MAGIC_MISSILE); })
                .Tweak("orc", Sturdy)
                .Initiative("mage", "hero", "orc")
                .Turn("mage", 1,
                    Step.Ready(ReadyTrigger.CreatureAttacks, ReadiedActionKind.CastSpell, "hero", SpellNames.MAGIC_MISSILE),
                    Step.Assert("readied", ctx => { Fact(ctx, "mm.before", UnusedSlotsWith(ctx.Get("mage"), SpellNames.MAGIC_MISSILE)); return true; }),
                    Step.EndTurn())
                .Turn("hero", 1,
                    Step.Assert("before", ctx => { Fact(ctx, "hero.hp.before", ctx.Get("hero").Stats.CurrentHP); return true; }),
                    Step.Attack("orc"),
                    Step.Assert("after", ctx =>
                    {
                        Fact(ctx, "hero.hp.after", ctx.Get("hero").Stats.CurrentHP);
                        Fact(ctx, "mm.after", UnusedSlotsWith(ctx.Get("mage"), SpellNames.MAGIC_MISSILE));
                        return NoteReadied(ctx, "mage", "after");
                    }),
                    Step.EndTurn())
                .Expect("The fixture holds", Expect.AssertsPass())
                .Expect("The ready step is done", Expect.StepStatus("mage", 1, "Ready", 0, "done"))
                .Expect("One trigger line, before the hero's attack", v =>
                {
                    TraceEvent line = v.Log("readied action triggers").FirstOrDefault();
                    TraceEvent own = v.Attacks("hero", "orc", false, 1).FirstOrDefault();
                    return v.Log("readied action triggers").Count == 1 && line != null && own != null && line.Seq < own.Seq
                        ? ExpectResult.Pass("trigger first") : ExpectResult.Fail("missing or after the attack");
                })
                .Expect("The two missiles (caster level 3) hit the hero (4-10 damage) and spend the mage's slot", v =>
                {
                    int lost = FactInt(v, "hero.hp.before") - FactInt(v, "hero.hp.after");
                    string d = "lost " + lost + ", slots " + FactOf(v, "mm.before") + " -> " + FactOf(v, "mm.after");
                    return lost >= 4 && lost <= 10 && FactOf(v, "mm.before") == "1" && FactOf(v, "mm.after") == "0" ? ExpectResult.Pass(d) : ExpectResult.Fail(d);
                })
                .Expect("The readied action is spent", FactIs("mage.after", false))
                .Build();
        }

        // -- Step 18: Spring Attack and Shot on the Run (CMB-023; PHB p.100) --

        /// <summary>A fighter 4 with Dex 13, Dodge, Mobility and Spring Attack (BAB +4), unarmored (30 ft.).</summary>
        internal static CharacterStats SpringFighter(string name)
            => WithDex13(RulesScenarios.Fighter(name, 4, "Dodge", "Mobility", "Spring Attack"));

        /// <summary>A fighter 4 with Dex 13, Dodge, Mobility, Point Blank Shot and Shot on the Run (BAB +4), unarmored (30 ft.).</summary>
        private static CharacterStats RunningArcher(string name)
            => WithDex13(RulesScenarios.Fighter(name, 4, "Dodge", "Mobility", "Point Blank Shot", "Shot on the Run"));

        /// <summary>Raises the Dexterity to 13, the feats' prerequisite (PHB p.100; the scenario fighter has 12).</summary>
        private static CharacterStats WithDex13(CharacterStats s)
        {
            s.DEX = 13;
            return s;
        }

        /// <summary>Notes the mover's square and which of its actions are spent.</summary>
        private static bool SplitMoveFacts(ScenarioContext ctx, string key)
        {
            CharacterController h = ctx.Get(key);
            Fact(ctx, "pos", Cell(h.GridPosition));
            Fact(ctx, "standard", h.Actions.HasStandardAction);
            Fact(ctx, "move", h.Actions.HasMoveAction);
            return true;
        }

        /// <summary>
        /// rules/cb-spring-attack-no-aoo-from-target(-ui) (CMB-023; PHB p.100): a fighter 4 with Spring Attack at (4,10), a
        /// guard orc at (3,10) and the target orc at (8,10), both acting first and passing (a flat-footed creature makes no
        /// attack of opportunity, PHB p.137). The fighter moves to (7,10) (15 ft.), attacks the orc once, and moves on to
        /// (7,13) (15 ft.; 30 ft. in all, its speed). Leaving (4,10) provokes from the guard; leaving (7,10) and (7,11),
        /// squares the target threatens, provokes nothing from it. Both actions are spent. Ui: the Spring Attack button,
        /// then the attack square, the orc and the end square.
        /// </summary>
        private static ScenarioDef SpringAttackNoAoOFromTarget(bool ui)
        {
            string id = ui ? "rules/cb-spring-attack-no-aoo-from-target-ui" : "rules/cb-spring-attack-no-aoo-from-target";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter" : "A Scripted fighter") + "'s Spring Attack draws no attack of opportunity from its target, before or after the attack; the guard it leaves still gets one (PHB p.100; CMB-023)")
                .Tags("rules", "movement", "aoo", "combat-basics")
                .Covers("CMB-023", "PHB p.100", "PHB p.137", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => SpringFighter(ui ? "Hero" : "Skirmisher")), 4, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("guard", "orc_warrior", 3, 10, Control.Scripted)
                .Npc("orc", "orc_warrior", 8, 10, Control.Scripted)
                .Tweak("hero", c => { Ready(c); RulesScenarios.StripArmor(c); })
                .Tweak("guard", Sturdy)
                .Tweak("orc", Sturdy)
                .Initiative("guard", "orc", "hero")
                .Turn("guard", 1, Step.Pass())
                .Turn("orc", 1, Step.Pass())
                .Turn("hero", 1,
                    Step.Assert("a suppressed attack of opportunity is not spent (item 3)", ctx =>
                    {
                        // ThreatSystem.ExecuteAoO checks Spring Attack's suppression before UseAoO (CMB-023 item 3): with the
                        // suppression on it returns no attack and spends none of the target's attacks of opportunity.
                        CharacterController h = ctx.Get("hero"), o = ctx.Get("orc");
                        int before = o.Stats.AttacksOfOpportunityUsed;
                        MoveAttackMoveRules.BeginSuppression(h, MoveAttackMoveKind.SpringAttack, o);
                        CombatResult r;
                        try { r = ThreatSystem.ExecuteAoO(o, h, isFromMovement: true); }
                        finally { MoveAttackMoveRules.EndSuppression(h); }
                        Fact(ctx, "suppressed", (r == null) + "|" + (o.Stats.AttacksOfOpportunityUsed - before));
                        return true;
                    }),
                    Step.SpringAttack("orc", 7, 10, 7, 13),
                    Step.Assert("after the Spring Attack", ctx =>
                    {
                        Fact(ctx, "orc.aoo", ctx.Get("orc").Stats.AttacksOfOpportunityUsed);
                        return SplitMoveFacts(ctx, "hero");
                    }));
            if (ui)
                b = b.Expect("The fighter's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("A suppressed attack of opportunity makes no attack and spends none (item 3)", FactIs("suppressed", "True|0"))
                .Expect("The target has spent no attack of opportunity after the Spring Attack", FactIs("orc.aoo", 0))
                .Expect("The Spring Attack is done", Expect.StepStatus("hero", 1, "SpringAttack(orc,7,10->7,13)", 0, "done"))
                .Expect("The fighter attacks the orc once (not an attack of opportunity)", Expect.Count("attack", e => e.Str("attacker") == "hero" && e.Str("target") == "orc" && !e.Bool("aoo"), 1, 1))
                .Expect("The target makes no attack of opportunity", Expect.None("aoo", e => e.Str("by") == "orc"))
                .Expect("The guard the fighter leaves makes its attack of opportunity", Expect.Count("aoo", e => e.Str("by") == "guard" && e.Str("target") == "hero", 1, 1))
                .Expect("The fighter ends at (7,13) with its standard and move actions spent", Expect.All(FactIs("pos", "7,13"), FactIs("standard", false), FactIs("move", false)))
                .Build();
        }

        /// <summary>
        /// rules/cb-spring-attack-heavy-armor-refused(-ui) (CMB-023; PHB p.100): the fighter of -no-aoo-from-target in full
        /// plate (heavy armor; 20 ft.) at (4,10), the orc at (7,10). Its Spring Attack (to (6,10), the orc, then (6,12)) is
        /// refused: Spring Attack cannot be used in heavy armor. Nothing is spent and it stays at (4,10). The catalog's
        /// executor refuses it at the start (the Equipment bar, read by the PC button, the AI and the legal set). Ui: the
        /// Spring Attack button does not open the move mode.
        /// </summary>
        private static ScenarioDef SpringAttackHeavyArmorRefused(bool ui)
        {
            string id = ui ? "rules/cb-spring-attack-heavy-armor-refused-ui" : "rules/cb-spring-attack-heavy-armor-refused";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter" : "A Scripted fighter") + " in full plate cannot use Spring Attack (PHB p.100; CMB-023)")
                .Tags("rules", "movement", "combat-basics")
                .Covers("CMB-023", "PHB p.100", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => SpringFighter(ui ? "Hero" : "Skirmisher")), 4, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 7, 10, Control.Scripted)
                .Tweak("hero", c =>
                {
                    Ready(c);
                    global::Inventory inv = Inv(c);
                    if (inv != null)
                    {
                        inv.ArmorRobeSlot = ItemDatabase.CloneItem(ItemID.ArmorPlate);
                        inv.RecalculateStats();
                    }
                })
                .Tweak("orc", Sturdy)
                .Initiative("orc", "hero")
                .Turn("orc", 1, Step.Pass())
                .Turn("hero", 1,
                    Step.Assert("the fighter wears heavy armor and the entry refuses it at the start", ctx =>
                    {
                        CharacterController h = ctx.Get("hero");
                        Legality start = MoveAttackMoveRules.StartRefusal(h, MoveAttackMoveKind.SpringAttack);
                        ActionDefinition def = ActionCatalog.Get(ActionIds.SpringAttack);
                        Fact(ctx, "heavy", MoveAttackMoveRules.WearsHeavyArmor(h));
                        Fact(ctx, "bar", start.Bar);
                        Fact(ctx, "reason", start.Reason);
                        return !start.Ok && def != null && def.Executor != null && !def.Executor.CanStart(h).Ok;
                    }),
                    Step.SpringAttack("orc", 6, 10, 6, 12),
                    Step.Assert("after the refusal", ctx => SplitMoveFacts(ctx, "hero")));
            if (ui)
                b = b.Expect("The fighter's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("The fixtures hold (heavy armor; the executor refuses at the start)", Expect.AssertsPass())
                .Expect("The Spring Attack is refused", Expect.StepStatus("hero", 1, "SpringAttack(orc,6,10->6,12)", 0, "refused"))
                .Expect("The refusal is the Equipment bar: not in heavy armor", v =>
                {
                    string bar = FactOf(v, "bar") ?? "", reason = FactOf(v, "reason") ?? "";
                    return FactOf(v, "heavy") == "True" && bar == "Equipment" && reason.Contains("heavy armor")
                        ? ExpectResult.Pass(bar + ": " + reason) : ExpectResult.Fail(FactOf(v, "heavy") + " " + bar + ": " + reason);
                })
                .Expect("No attack is made", Expect.None("attack", e => e.Str("attacker") == "hero"))
                .Expect("Nothing is spent and the fighter stays at (4,10)", Expect.All(FactIs("pos", "4,10"), FactIs("standard", true), FactIs("move", true)))
                .Build();
        }

        /// <summary>
        /// rules/cb-shot-on-the-run(-ui) (CMB-023; PHB p.100): a fighter 4 with Shot on the Run and a longbow at (4,10), an
        /// orc beside it at (5,10) that acts first and passes. It moves to (4,7) (15 ft.), shoots the orc once, and moves on
        /// to (1,7) (15 ft.; 30 ft. in all). Shot on the Run keeps no creature's attack of opportunity off: leaving (4,10)
        /// provokes from the orc it then shoots. Both actions are spent. Ui: the Shot on the Run button, then the attack
        /// square, the orc and the end square.
        /// </summary>
        private static ScenarioDef ShotOnTheRun(bool ui)
        {
            string id = ui ? "rules/cb-shot-on-the-run-ui" : "rules/cb-shot-on-the-run";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui archer" : "A Scripted archer") + " moves, shoots once and moves on within its speed; its target still gets the attack of opportunity the movement provokes (PHB p.100; CMB-023)")
                .Tags("rules", "movement", "aoo", "ranged", "combat-basics")
                .Covers("CMB-023", "PHB p.100", "PHB p.137", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("archer", ActorSource.Stats(() => RunningArcher(ui ? "Hero" : "Archer")), 4, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 5, 10, Control.Scripted)
                .Tweak("archer", c => { Ready(c); RulesScenarios.StripArmor(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                .Tweak("orc", Sturdy)
                .Initiative("orc", "archer")
                .Turn("orc", 1, Step.Pass())
                .Turn("archer", 1,
                    Step.ShotOnTheRun("orc", 4, 7, 1, 7),
                    Step.Assert("after Shot on the Run", ctx => SplitMoveFacts(ctx, "archer")));
            if (ui)
                b = b.Expect("The archer's turn is a Ui turn", Expect.Controller("archer", "ui"));
            return b
                .Expect("Shot on the Run is done", Expect.StepStatus("archer", 1, "ShotOnTheRun(orc,4,7->1,7)", 0, "done"))
                .Expect("The archer shoots the orc once", Expect.Count("attack", e => e.Str("attacker") == "archer" && e.Str("target") == "orc" && e.Bool("ranged") && !e.Bool("aoo"), 1, 1))
                .Expect("The orc it leaves makes its attack of opportunity (no Spring Attack clause)", Expect.Count("aoo", e => e.Str("by") == "orc" && e.Str("target") == "archer", 1, 1))
                .Expect("The archer ends at (1,7) with its standard and move actions spent", Expect.All(FactIs("pos", "1,7"), FactIs("standard", false), FactIs("move", false)))
                .Build();
        }

        /// <summary>
        /// rules/cb-spring-attack-ai(-ui) (CMB-023, D3; PHB p.100): an AI-run orc given Dodge, Mobility and Spring Attack
        /// (BAB +4) at (11,10) and a fighter 8 (two attacks a round, +8/+3) at (5,10) that passes. Standing beside the fighter
        /// after a move and an attack would take its full attack next round; a Spring Attack ends out of its reach, so the
        /// fighter gets one attack after a move: the AI's split move is worth more by the second attack, above the margin. The
        /// orc attacks the fighter once and ends its turn not adjacent to it; the fighter makes no attack of opportunity.
        /// Ui: the fighter is the Ui PC.
        /// </summary>
        private static ScenarioDef SpringAttackAi(bool ui)
        {
            string id = ui ? "rules/cb-spring-attack-ai-ui" : "rules/cb-spring-attack-ai";
            ScenarioBuilder b = Scenario.Define(id, "An AI-run orc with Spring Attack attacks " + (ui ? "a Ui" : "a Scripted") + " fighter 8 and moves out of its reach rather than stand beside it (D3; PHB p.100; CMB-023)")
                .Information(InformationMode.Open) // under fair information a second attack a round does not show (batch 17 step 20b)
                .Tags("rules", "ai", "movement", "aoo", "combat-basics")
                .Covers("CMB-023", "PHB p.100", "D3", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "Veteran", 8)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 11, 10, Control.Ai)
                .Tweak("hero", c => { Ready(c); RulesScenarios.StripArmor(c); })
                .Tweak("orc", c =>
                {
                    Sturdy(c);
                    c.Stats.DEX = 13; // the feats' Dex 13 (PHB p.100; an orc warrior has 11)
                    c.Stats.AddFeat("Dodge");
                    c.Stats.AddFeat("Mobility");
                    c.Stats.AddFeat("Spring Attack");
                    c.Stats.BaseAttackBonusOverride = 4;
                })
                .Initiative("orc", "hero")
                .Turn("hero", 1,
                    Step.Assert("after the orc's turn", ctx =>
                    {
                        CharacterController o = ctx.Get("orc"), h = ctx.Get("hero");
                        Fact(ctx, "apart", o.GetMinimumDistanceToTarget(h) > 1);
                        Fact(ctx, "orc.pos", Cell(o.GridPosition));
                        return true;
                    }),
                    Step.Pass());
            if (ui)
                b = b.Expect("The fighter's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("The orc attacks the fighter once", Expect.Count("attack", e => e.Str("attacker") == "orc" && e.Str("target") == "hero" && !e.Bool("aoo"), 1, 1))
                .Expect("The fighter makes no attack of opportunity", Expect.None("aoo", e => e.Str("by") == "hero"))
                .Expect("The orc ends its turn out of the fighter's reach", FactIs("apart", true))
                .Expect("The log names the Spring Attack", v =>
                {
                    List<string> lines = LogTexts(v, "Spring Attack");
                    return lines.Count > 0 ? ExpectResult.Pass(lines[0]) : ExpectResult.Fail("no Spring Attack line");
                })
                .Build();
        }

        /// <summary>
        /// rules/cb-spring-attack-flier (CMB-023 item 4; PHB p.100, DMG p.20; step 18 review): the Spring Attack fighter of
        /// -no-aoo-from-target given fly 60 ft. (good), 10 ft. up at (5,10), and an orc on the ground at (8,10) that acts
        /// first and passes. A Scripted split move with heights: the first leg dives to the ground at (7,10) (a flight priced
        /// by AerialMovementRules.PlanFlight, MovementService.FindFlightPath), one attack on the orc, then the second leg
        /// climbs to 5 ft. at (7,11) (PlanFlight on the leg's route). The orc gets no attack of opportunity as the fighter
        /// leaves its threatened square; the fighter ends 5 ft. up at (7,11) with both actions spent and its flight's unspent
        /// movement the speed less both legs. Scripted only: the PC panel's split move is level (not built: its climb or dive).
        /// </summary>
        private static ScenarioDef SpringAttackFlier()
        {
            return Scenario.Define("rules/cb-spring-attack-flier", "A Scripted flier's Spring Attack dives to the attack, climbs after it, and draws no attack of opportunity from its target (PHB p.100; DMG p.20; CMB-023)")
                .Tags("rules", "movement", "aoo", "flight", "combat-basics")
                .Covers("CMB-023", "PHB p.100", "DMG p.20", "R12")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => SpringFighter("Skirmisher")), 5, 10, Control.Scripted)
                .Npc("orc", "orc_warrior", 8, 10, Control.Scripted)
                .Tweak("hero", c =>
                {
                    Ready(c);
                    RulesScenarios.StripOffHand(c);
                    RulesScenarios.StripArmor(c);
                    c.Stats.FlySpeedFeet = 60;
                    c.Stats.FlyManeuverability = FlyManeuverability.Good;
                })
                .Tweak("orc", Sturdy)
                .Elevation("hero", 10)
                .Initiative("orc", "hero")
                .Turn("orc", 1, Step.Pass())
                .Turn("hero", 1,
                    Step.Assert("before", ctx => { Fact(ctx, "start", Cell(ctx.Get("hero").GridPosition) + "|" + ctx.Get("hero").ElevationFeet); return true; }),
                    Step.SpringAttack("orc", 7, 10, 7, 11, attackFeet: 0, endFeet: 5),
                    Step.Assert("after the Spring Attack", ctx =>
                    {
                        CharacterController h = ctx.Get("hero");
                        Fact(ctx, "feet", h.ElevationFeet);
                        Fact(ctx, "unspent", h.AerialFlight.UnspentMoveSquares);
                        Fact(ctx, "orc.aoo", ctx.Get("orc").Stats.AttacksOfOpportunityUsed);
                        return SplitMoveFacts(ctx, "hero");
                    }))
                .Expect("Fixture: the flier starts 10 ft. up at (5,10)", FactIs("start", "5,10|10"))
                .Expect("The Spring Attack is done", Expect.StepStatus("hero", 1, "SpringAttack(orc,7,10,0ft->7,11,5ft)", 0, "done"))
                .Expect("The flier attacks the orc once", Expect.Count("attack", e => e.Str("attacker") == "hero" && e.Str("target") == "orc" && !e.Bool("aoo"), 1, 1))
                .Expect("The orc makes no attack of opportunity and spends none", Expect.All(FactIs("orc.aoo", 0), Expect.None("aoo", e => e.Str("by") == "orc")))
                .Expect("The flier ends 5 ft. up at (7,11) with both actions spent", Expect.All(FactIs("pos", "7,11"), FactIs("feet", 5), FactIs("standard", false), FactIs("move", false)))
                .Expect("Both legs are priced within the speed, each at least 5 ft. (the start line names them)", v =>
                {
                    System.Text.RegularExpressions.Match m = FlierCosts(v);
                    if (!m.Success)
                        return ExpectResult.Fail("no start line with the costs");
                    int before = int.Parse(m.Groups[1].Value), after = int.Parse(m.Groups[2].Value), speed = int.Parse(m.Groups[3].Value);
                    return before >= 5 && after >= 5 && before + after <= speed ? ExpectResult.Pass(m.Value) : ExpectResult.Fail(m.Value);
                })
                .Expect("The flight's unspent movement is the speed less both legs (not one leg's)", v =>
                {
                    System.Text.RegularExpressions.Match m = FlierCosts(v);
                    string unspent = FactOf(v, "unspent");
                    if (!m.Success || unspent == null)
                        return ExpectResult.Fail("no costs or no unspent fact: " + unspent);
                    int want = Math.Max(0, (int.Parse(m.Groups[3].Value) - int.Parse(m.Groups[1].Value) - int.Parse(m.Groups[2].Value)) / 5);
                    return unspent == want.ToString() ? ExpectResult.Pass("unspent " + unspent) : ExpectResult.Fail("unspent " + unspent + ", expected " + want);
                })
                .Expect("The checks pass", Expect.AssertsPass())
                .Build();
        }

        /// <summary>The split move's start line's costs: the feet before and after the attack and the speed.</summary>
        private static System.Text.RegularExpressions.Match FlierCosts(TraceView v)
        {
            List<string> lines = LogTexts(v, "before the attack");
            return lines.Count > 0
                ? System.Text.RegularExpressions.Regex.Match(lines[0], @"(\d+) ft\. before the attack, (\d+) ft\. after \(speed (\d+) ft\.")
                : System.Text.RegularExpressions.Match.Empty;
        }

        /// <summary>
        /// rules/cb-spring-attack-sphere-ai(-ui) (CMB-023, D3; the owner's 2026-10-29 rule; step 18 review): the AI-run Spring
        /// Attack orc of -ai at (11,10) and a fighter 8 at (5,10) that acts first, stands in a 5-ft Resilient Sphere (nothing
        /// passes its boundary, PHB p.258) and passes. The orc's only foe cannot be attacked, so its split move is never
        /// declared: the plan's direct-attack gate (MoveAttackMoveRules.AttackGateRefusal) leaves no candidate, no Spring
        /// Attack starts and the orc attacks nothing. Ui: the fighter is the Ui PC.
        /// </summary>
        private static ScenarioDef SpringAttackSphereAi(bool ui)
        {
            string id = ui ? "rules/cb-spring-attack-sphere-ai-ui" : "rules/cb-spring-attack-sphere-ai";
            ScenarioBuilder b = Scenario.Define(id, "An AI-run orc with Spring Attack declares no split move on " + (ui ? "a Ui" : "a Scripted") + " fighter inside a Resilient Sphere (PHB p.258, p.100; CMB-023)")
                .Tags("rules", "ai", "movement", "combat-basics")
                .Covers("CMB-023", "PHB p.100", "PHB p.258", "D3", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "Veteran", 8)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 11, 10, Control.Ai)
                .Tweak("hero", c => { Ready(c); RulesScenarios.StripArmor(c); })
                .Tweak("orc", c =>
                {
                    Sturdy(c);
                    c.Stats.DEX = 13;
                    c.Stats.AddFeat("Dodge");
                    c.Stats.AddFeat("Mobility");
                    c.Stats.AddFeat("Spring Attack");
                    c.Stats.BaseAttackBonusOverride = 4;
                })
                .Initiative("hero", "orc")
                .Turn("hero", 1,
                    Step.Assert("the sphere and the gate", ctx =>
                    {
                        bool placed = AttackLegalityScenarios.PlaceSphere(new Vector2Int(5, 10));
                        Fact(ctx, "sphere", placed);
                        Fact(ctx, "gate", MoveAttackMoveRules.AttackGateRefusal(ctx.Get("orc"), ctx.Get("hero")) != null);
                        return true;
                    }),
                    Step.Pass());
            if (ui)
                b = b.Expect("The fighter's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("Fixture: the sphere stands on the fighter and the gate refuses the orc's attack", Expect.All(FactIs("sphere", true), FactIs("gate", true)))
                .Expect("No Spring Attack starts", v =>
                {
                    List<string> lines = LogTexts(v, "Spring Attack");
                    return lines.Count == 0 ? ExpectResult.Pass("no Spring Attack line") : ExpectResult.Fail(lines[0]);
                })
                .Expect("The orc attacks nothing", Expect.None("attack", e => e.Str("attacker") == "orc"))
                .Build();
        }

        // -- Step 19: Whirlwind Attack, Manyshot and Stunning Fist (CMB-022; PHB p.102, p.97, p.101) --

        /// <summary>
        /// A fighter 4 with Dex 13, Int 13, Power Attack, Cleave, Combat Expertise, Dodge, Mobility, Spring Attack and
        /// Whirlwind Attack (BAB +4), unarmored, with its longsword.
        /// </summary>
        internal static CharacterStats WhirlwindFighter(string name)
        {
            CharacterStats s = RulesScenarios.Fighter(name, 4, "Power Attack", "Cleave", "Combat Expertise", "Dodge", "Mobility", "Spring Attack", "Whirlwind Attack");
            s.DEX = 13;
            s.INT = 13;
            return s;
        }

        /// <summary>
        /// rules/cb-whirlwind-each-adjacent(-ui) (CMB-022; PHB p.102): the Whirlwind fighter at (5,10); a 1-hp orc at (4,10)
        /// and two sturdy orcs at (6,10) and (5,11), all within its reach; a fourth orc at (8,10) out of reach. The orcs act
        /// first and pass. Every d20 is a 15, so each attack hits. The fighter's Whirlwind Attack makes one attack at its full
        /// BAB on each of the three orcs within reach and none on the far one; the 1-hp orc drops, and no Cleave follows
        /// (Whirlwind Attack forfeits it, PHB p.102). Its full-round action is spent. Ui: the Whirlwind Attack button.
        /// </summary>
        private static ScenarioDef WhirlwindEachAdjacent(bool ui)
        {
            string id = ui ? "rules/cb-whirlwind-each-adjacent-ui" : "rules/cb-whirlwind-each-adjacent";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter's" : "A Scripted fighter's") + " Whirlwind Attack makes one attack on each opponent within reach, none on one beyond it, and no Cleave (PHB p.102; CMB-022)")
                .Tags("rules", "attack", "feats", "combat-basics")
                .Covers("CMB-022", "PHB p.102", "PHB p.143", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => WhirlwindFighter(ui ? "Hero" : "Whirler")), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("weak", "orc_warrior", 4, 10, Control.Scripted)
                .Npc("east", "orc_warrior", 6, 10, Control.Scripted)
                .Npc("south", "orc_warrior", 5, 11, Control.Scripted)
                .Npc("far", "orc_warrior", 8, 10, Control.Scripted)
                .Tweak("hero", c => { Ready(c); RulesScenarios.StripArmor(c); })
                .Tweak("weak", c => { c.Stats.CurrentHP = 1; })
                .Tweak("east", Sturdy)
                .Tweak("south", Sturdy)
                .Tweak("far", Sturdy)
                .Force(20, 15, null, -1)
                .Initiative("weak", "east", "south", "far", "hero")
                .Turn("weak", 1, Step.Pass())
                .Turn("east", 1, Step.Pass())
                .Turn("south", 1, Step.Pass())
                .Turn("far", 1, Step.Pass())
                .Turn("hero", 1,
                    Step.Assert("the feat and its targets", ctx =>
                    {
                        CharacterController h = ctx.Get("hero");
                        Fact(ctx, "canUse", FeatManager.CanUseWhirlwindAttack(h.Stats));
                        List<CharacterController> targets = WhirlwindAttackRules.Targets(h, GameManager.Instance.GetCombatantsForRules());
                        Fact(ctx, "targets", targets.Count);
                        Fact(ctx, "farIn", targets.Contains(ctx.Get("far")));
                        return true;
                    }),
                    Step.WhirlwindAttack(),
                    Step.Assert("after the Whirlwind Attack", ctx =>
                    {
                        CharacterController h = ctx.Get("hero");
                        Fact(ctx, "standard", h.Actions.HasStandardAction);
                        Fact(ctx, "move", h.Actions.HasMoveAction);
                        Fact(ctx, "weakDown", CombatEndRules.IsOutOfFight(ctx.Get("weak")));
                        return true;
                    }));
            if (ui)
                b = b.Expect("The fighter's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("Fixture: the fighter may use Whirlwind Attack on the three orcs within reach (not the far one)",
                    Expect.All(FactIs("canUse", true), FactIs("targets", 3), FactIs("farIn", false)))
                .Expect("The Whirlwind Attack is done", Expect.StepStatus("hero", 1, "WhirlwindAttack", 0, "done"))
                .Expect("One attack on each orc within reach", Expect.All(
                    Expect.Count("attack", e => e.Str("attacker") == "hero" && e.Str("target") == "weak" && !e.Bool("aoo"), 1, 1),
                    Expect.Count("attack", e => e.Str("attacker") == "hero" && e.Str("target") == "east" && !e.Bool("aoo"), 1, 1),
                    Expect.Count("attack", e => e.Str("attacker") == "hero" && e.Str("target") == "south" && !e.Bool("aoo"), 1, 1)))
                .Expect("No attack on the orc beyond reach, and three attacks in all (no Cleave after the 1-hp orc drops)", Expect.All(
                    Expect.None("attack", e => e.Str("attacker") == "hero" && e.Str("target") == "far"),
                    Expect.Count("attack", e => e.Str("attacker") == "hero" && !e.Bool("aoo"), 3, 3)))
                .Expect("Each attack is at the fighter's full BAB (the same modifier on all three)", v =>
                {
                    List<TraceEvent> attacks = v.Of("attack").Where(e => e.Str("attacker") == "hero" && !e.Bool("aoo")).ToList();
                    if (attacks.Count != 3)
                        return ExpectResult.Fail(attacks.Count + " attacks");
                    int mod = attacks[0].Int("mod");
                    return attacks.All(e => e.Int("mod") == mod) ? ExpectResult.Pass("mod " + mod + " on all three") : ExpectResult.Fail(string.Join(",", attacks.Select(e => e.Int("mod"))));
                })
                .Expect("The 1-hp orc drops", FactIs("weakDown", true))
                .Expect("The full-round action is spent", Expect.All(FactIs("standard", false), FactIs("move", false)))
                .Build();
        }

        /// <summary>A fighter 6 with Dex 17, Point Blank Shot, Rapid Shot and Manyshot (BAB +6), unarmored.</summary>
        private static CharacterStats ManyshotArcher(string name)
        {
            CharacterStats s = RulesScenarios.Fighter(name, 6, "Point Blank Shot", "Rapid Shot", "Manyshot");
            s.DEX = 17;
            return s;
        }

        /// <summary>
        /// rules/cb-manyshot-two-arrows(-ui) (CMB-022; PHB p.97): the Manyshot archer (BAB +6: two arrows) with a longbow
        /// and 20 arrows at (5,10), an orc 20 ft. away at (9,10) and another 35 ft. away at (12,10), beyond Manyshot's 30
        /// ft. The orcs act first and pass. Every d20 is a 15. The archer's Manyshot at the near orc is one attack roll at
        /// -4 (with Point Blank Shot's +1) for two arrows: both hit with the same roll and each deals its own damage; only the
        /// first could threaten a critical. Both arrows are spent (20 to 18); the standard action is spent and the move action
        /// left. Ui: the Manyshot button, then the orc.
        /// </summary>
        private static ScenarioDef ManyshotTwoArrows(bool ui)
        {
            string id = ui ? "rules/cb-manyshot-two-arrows-ui" : "rules/cb-manyshot-two-arrows";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui archer's" : "A Scripted archer's") + " Manyshot fires two arrows on one attack roll at -4 at an orc within 30 ft. (PHB p.97; CMB-022)")
                .Tags("rules", "attack", "ranged", "feats", "combat-basics")
                .Covers("CMB-022", "PHB p.97", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("archer", ActorSource.Stats(() => ManyshotArcher(ui ? "Hero" : "Archer")), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 9, 10, Control.Scripted)
                .Npc("far", "orc_warrior", 12, 10, Control.Scripted)
                .Tweak("archer", c => { Ready(c); RulesScenarios.StripArmor(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                .Tweak("orc", Sturdy)
                .Tweak("far", Sturdy)
                .Force(20, 15, null, -1)
                .Initiative("orc", "far", "archer")
                .Turn("orc", 1, Step.Pass())
                .Turn("far", 1, Step.Pass())
                .Turn("archer", 1,
                    Step.Assert("the feat, the arrows and the 30-ft. limit", ctx =>
                    {
                        CharacterController a = ctx.Get("archer");
                        Fact(ctx, "start", ManyshotRules.StartRefusal(a).Ok);
                        Fact(ctx, "most", ManyshotRules.ArrowsToFire(a, 0));
                        Fact(ctx, "arrowsBefore", ManyshotRules.ArrowsCarried(a));
                        Fact(ctx, "farRefused", ManyshotRules.TargetRefusal(a, ctx.Get("far")) ?? "none");
                        return true;
                    }),
                    Step.Manyshot("orc"),
                    Step.Assert("after the Manyshot", ctx =>
                    {
                        CharacterController a = ctx.Get("archer");
                        Fact(ctx, "arrowsAfter", ManyshotRules.ArrowsCarried(a));
                        Fact(ctx, "standard", a.Actions.HasStandardAction);
                        Fact(ctx, "move", a.Actions.HasMoveAction);
                        return true;
                    }));
            if (ui)
                b = b.Expect("The archer's turn is a Ui turn", Expect.Controller("archer", "ui"));
            return b
                .Expect("Fixture: the archer may use Manyshot with two arrows (BAB +6) and 20 arrows", Expect.All(FactIs("start", true), FactIs("most", 2), FactIs("arrowsBefore", 20)))
                .Expect("The orc 35 ft. away is beyond Manyshot's 30 ft.", v =>
                {
                    string r = FactOf(v, "farRefused") ?? "";
                    return r.Contains("30 ft") ? ExpectResult.Pass(r) : ExpectResult.Fail(r);
                })
                .Expect("The Manyshot is done", Expect.StepStatus("archer", 1, "Manyshot(orc)", 0, "done"))
                .Expect("Two arrows hit the near orc on one roll (the same die and total)", v =>
                {
                    List<TraceEvent> arrows = v.Of("attack").Where(e => e.Str("attacker") == "archer" && e.Str("target") == "orc" && !e.Bool("aoo")).ToList();
                    if (arrows.Count != 2)
                        return ExpectResult.Fail(arrows.Count + " attack events");
                    bool same = arrows[0].Int("die") == arrows[1].Int("die") && arrows[0].Int("total") == arrows[1].Int("total");
                    return same && arrows.All(e => e.Bool("hit") && e.Bool("ranged"))
                        ? ExpectResult.Pass("die " + arrows[0].Int("die") + ", total " + arrows[0].Int("total") + ", damage " + arrows[0].Int("dmg") + " and " + arrows[1].Int("dmg"))
                        : ExpectResult.Fail(string.Join(" | ", arrows.Select(e => e.Int("die") + "/" + e.Int("total") + "/" + e.Bool("hit"))));
                })
                .Expect("The roll takes Manyshot's -4: the modifier is the archer's ranged bonus (+6 BAB, +3 Dex, +1 Point Blank Shot) less 4", v =>
                {
                    TraceEvent first = v.Of("attack").FirstOrDefault(e => e.Str("attacker") == "archer" && !e.Bool("aoo"));
                    return first == null ? ExpectResult.Fail("no attack") : first.Int("mod") == 6 ? ExpectResult.Pass("mod +6") : ExpectResult.Fail("mod " + first.Int("mod"));
                })
                .Expect("The second arrow threatens no critical", v =>
                {
                    List<TraceEvent> arrows = v.Of("attack").Where(e => e.Str("attacker") == "archer" && !e.Bool("aoo")).ToList();
                    return arrows.Count == 2 && !arrows[1].Bool("threat") ? ExpectResult.Pass("no threat") : ExpectResult.Fail(arrows.Count + " arrows");
                })
                .Expect("No arrow at the far orc", Expect.None("attack", e => e.Str("attacker") == "archer" && e.Str("target") == "far"))
                .Expect("Both arrows are spent (20 to 18)", FactIs("arrowsAfter", 18))
                .Expect("The standard action is spent, the move action left", Expect.All(FactIs("standard", false), FactIs("move", true)))
                .Build();
        }

        /// <summary>
        /// A fighter 8 with Improved Unarmed Strike and Stunning Fist (two attempts a day, PHB p.101), Wisdom 30 (DC 10 + 4
        /// + 10 = 24), base attack bonus +20 so its attack hits; no weapon.
        /// </summary>
        private static CharacterStats StunningFighter(string name)
        {
            CharacterStats s = RulesScenarios.Fighter(name, 8, "Improved Unarmed Strike", "Stunning Fist");
            s.DEX = 13; // the feat's Dexterity 13, checked as it is now (PHB p.101, p.87; step 19 review); the same +1
            s.WIS = 30;
            s.BaseAttackBonusOverride = 20;
            return s;
        }

        /// <summary>
        /// rules/cb-stunning-fist-save(-ui) (CMB-022; PHB p.101): the Stunning Fist fighter, empty-handed, at (5,10) and a
        /// sturdy orc at (6,10) that acts first and passes. Every attack d20 is a 15 and the orc's Fortitude d20 a 1. The
        /// fighter declares Stunning Fist (DC 24) and attacks (a Scripted Attack step is the full attack, a Ui Attack button
        /// one attack): the first unarmed attack hits and deals damage, carries the only attempt, and the orc fails its save
        /// and is stunned. The attempt is spent (two a day to one), the declaration used up, and a second declaration
        /// this round is refused (once per round). Ui: the Stunning Fist button, then the Attack button and the orc.
        /// </summary>
        private static ScenarioDef StunningFistSave(bool ui)
        {
            string id = ui ? "rules/cb-stunning-fist-save-ui" : "rules/cb-stunning-fist-save";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter's" : "A Scripted fighter's") + " declared Stunning Fist stuns the orc its unarmed attack damages when the orc fails its Fortitude save; once per round (PHB p.101; CMB-022)")
                .Tags("rules", "attack", "unarmed", "feats", "conditions", "combat-basics")
                .Covers("CMB-022", "PHB p.101", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => StunningFighter(ui ? "Hero" : "Brawler")), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 6, 10, Control.Scripted)
                .Tweak("hero", c => { Ready(c); RulesScenarios.StripArmor(c); EmptyHands(c); })
                .Tweak("orc", Sturdy)
                .Force(20, 1, "Stunning Fist Fort save", -1)
                .Force(20, 15, null, -1)
                .Initiative("orc", "hero")
                .Turn("orc", 1, Step.Pass())
                .Turn("hero", 1,
                    Step.Assert("before", ctx =>
                    {
                        CharacterController h = ctx.Get("hero");
                        Fact(ctx, "usesBefore", StunningFistRules.UsesLeft(h.Stats));
                        Fact(ctx, "dc", StunningFistRules.Dc(h.Stats));
                        return true;
                    }),
                    Step.StunningFist(),
                    Step.Assert("declared", ctx => { Fact(ctx, "declared", ctx.Get("hero").Stats.StunningFistDeclared); return true; }),
                    Step.Attack("orc"),
                    Step.Assert("after the attack", ctx =>
                    {
                        CharacterController h = ctx.Get("hero"), o = ctx.Get("orc");
                        Fact(ctx, "usesAfter", StunningFistRules.UsesLeft(h.Stats));
                        Fact(ctx, "declaredAfter", h.Stats.StunningFistDeclared);
                        Fact(ctx, "attempted", h.Stats.StunningFistAttemptedThisRound);
                        Fact(ctx, "stunned", o.HasCondition(CombatConditionType.Stunned));
                        ActionDefinition def = ActionCatalog.Get(ActionIds.StunningFist);
                        Legality again = def.Executor.CanStart(h);
                        Fact(ctx, "again", again.Ok ? "allowed" : again.Reason);
                        return true;
                    }));
            if (ui)
                b = b.Expect("The fighter's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("Fixture: two attempts a day, DC 24", Expect.All(FactIs("usesBefore", 2), FactIs("dc", 24)))
                .Expect("The declaration is done", Expect.All(Expect.StepStatus("hero", 1, "StunningFist", 0, "done"), FactIs("declared", true)))
                .Expect("The first unarmed attack hits the orc and deals damage", v =>
                {
                    TraceEvent first = v.Of("attack").FirstOrDefault(e => e.Str("attacker") == "hero" && e.Str("target") == "orc" && !e.Bool("aoo"));
                    if (first == null)
                        return ExpectResult.Fail("no attack");
                    return first.Bool("hit") && first.Int("dmg") > 0 ? ExpectResult.Pass("hit for " + first.Int("dmg")) : ExpectResult.Fail("hit " + first.Bool("hit") + ", dmg " + first.Int("dmg"));
                })
                .Expect("Only that attack carries the attempt (one Stunning Fist line)", v =>
                {
                    List<string> lines = LogTexts(v, "Stunning Fist: ");
                    return lines.Count == 1 ? ExpectResult.Pass(lines[0]) : ExpectResult.Fail(lines.Count + " Stunning Fist lines");
                })
                .Expect("The orc fails its Fortitude save and is stunned", Expect.All(FactIs("stunned", true), v =>
                {
                    List<string> lines = LogTexts(v, "Stunning Fist: .* fails its Fortitude save");
                    return lines.Count > 0 ? ExpectResult.Pass(lines[0]) : ExpectResult.Fail("no failed-save line");
                }))
                .Expect("The attempt is spent and the declaration used up", Expect.All(FactIs("usesAfter", 1), FactIs("declaredAfter", false), FactIs("attempted", true)))
                .Expect("A second declaration this round is refused (once per round)", v =>
                {
                    string r = FactOf(v, "again") ?? "";
                    return r.Contains("this round") ? ExpectResult.Pass(r) : ExpectResult.Fail(r);
                })
                .Build();
        }

        /// <summary>
        /// rules/cb-monk-stunning-fist-ai(-ui) (CMB-022, D3; PHB p.101): an AI-run human monk 3 (Stunning Fist, three
        /// attempts a day), empty-handed and sturdy, at (6,10) beside a fighter 8 (two attacks a round) at (5,10) that passes.
        /// The monk acts first. A stun would take the fighter's next round of attacks, worth well above the margin, so the
        /// monk declares Stunning Fist before its unarmed attack: the attempt is spent (three to two) and its first unarmed
        /// attack carries it (a hit that deals damage gets the fighter's Fortitude save). A Scripted orc far off on the monk's
        /// side records the facts on its turn (a stunned fighter's own turn may not run). Ui: the fighter is the Ui PC.
        /// </summary>
        private static ScenarioDef MonkStunningFistAi(bool ui)
        {
            string id = ui ? "rules/cb-monk-stunning-fist-ai-ui" : "rules/cb-monk-stunning-fist-ai";
            ScenarioBuilder b = Scenario.Define(id, "An AI-run monk declares Stunning Fist before its unarmed attack on " + (ui ? "a Ui" : "a Scripted") + " fighter 8 (D3; PHB p.101; CMB-022)")
                .Tags("rules", "ai", "attack", "unarmed", "feats", "combat-basics")
                .Covers("CMB-022", "PHB p.101", "D3", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "Veteran", 8)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("monk", "human_monk_3", 6, 10, Control.Ai)
                .Npc("watcher", "orc_warrior", 18, 18, Control.Scripted)
                .Tweak("hero", c => { Ready(c); RulesScenarios.StripArmor(c); })
                .Tweak("monk", c => { Sturdy(c); EmptyHands(c); })
                .Tweak("watcher", Sturdy)
                .Initiative("monk", "watcher", "hero")
                .Turn("watcher", 1,
                    Step.Assert("after the monk's turn", ctx =>
                    {
                        CharacterController m = ctx.Get("monk"), h = ctx.Get("hero");
                        Fact(ctx, "feat", FeatManager.HasStunningFist(m.Stats));
                        Fact(ctx, "perDay", m.Stats.StunningFistUsesPerDay);
                        Fact(ctx, "usesLeft", StunningFistRules.UsesLeft(m.Stats));
                        Fact(ctx, "declared", m.Stats.StunningFistDeclared);
                        Fact(ctx, "stunned", h.HasCondition(CombatConditionType.Stunned));
                        return true;
                    }),
                    Step.Pass())
                .Turn("hero", 1, Step.Pass());
            if (ui)
                b = b.Expect("The fighter is the Ui PC", Expect.Controller("hero", "ui"));
            return b
                .Expect("Fixture: the monk has Stunning Fist, three attempts a day", Expect.All(FactIs("feat", true), FactIs("perDay", 3)))
                .Expect("The monk declares Stunning Fist", v =>
                {
                    List<string> lines = LogTexts(v, "declares Stunning Fist");
                    return lines.Count > 0 ? ExpectResult.Pass(lines[0]) : ExpectResult.Fail("no declaration line");
                })
                .Expect("The monk attacks the fighter", Expect.Count("attack", e => e.Str("attacker") == "monk" && e.Str("target") == "hero" && !e.Bool("aoo"), 1, 10))
                .Expect("Its first unarmed attack spends the attempt (three to two) and uses up the declaration", Expect.All(FactIs("usesLeft", 2), FactIs("declared", false)))
                .Expect("A first attack that hits for damage gets the fighter's Fortitude save, and the stun follows a failed one", v =>
                {
                    TraceEvent first = v.Of("attack").FirstOrDefault(e => e.Str("attacker") == "monk" && !e.Bool("aoo"));
                    if (first == null)
                        return ExpectResult.Fail("no attack");
                    List<string> fist = LogTexts(v, "Stunning Fist: ");
                    bool failed = fist.Any(l => l.Contains("fails its Fortitude save"));
                    string stunned = FactOf(v, "stunned");
                    if (!first.Bool("hit") || first.Int("dmg") <= 0)
                        return fist.Count == 0 || fist.Any(l => l.Contains("wasted")) ? ExpectResult.Pass("the first attack missed or dealt no damage: no save") : ExpectResult.Fail(fist[0]);
                    if (fist.Count == 0)
                        return ExpectResult.Fail("a damaging hit with no Stunning Fist line");
                    return (failed && stunned == "True") || (!failed && stunned == "False")
                        ? ExpectResult.Pass(fist[0] + " (stunned " + stunned + ")") : ExpectResult.Fail(fist[0] + " but stunned " + stunned);
                })
                .Build();
        }

        /// <summary>The AI decision rows of <paramref name="site"/> recorded so far (the ring and the open turns).</summary>
        private static List<global::AiDecisionTrace.Decision> FeatAttackRows(string site)
            => global::AiDecisionTrace.Ring.Concat(global::AiDecisionTrace.OpenRecords)
                .SelectMany(t => t.Decisions).Where(d => d.Site == site).ToList();

        /// <summary>The expectation that a decision row of <paramref name="site"/> chose <paramref name="actionId"/>.</summary>
        private static Func<TraceView, ExpectResult> ChoseFeatAttack(string site, string actionId)
            => v =>
            {
                List<global::AiDecisionTrace.Decision> rows = FeatAttackRows(site);
                if (rows.Count == 0)
                    return global::AiDecisionTrace.Enabled ? ExpectResult.Fail("no " + site + " row") : ExpectResult.Inconclusive("the decision trace is off");
                global::AiDecisionTrace.Decision hit = rows.FirstOrDefault(d => d.Chosen == actionId);
                return hit != null ? ExpectResult.Pass(site + " " + hit.Chosen + " [" + hit.Reason + "]")
                    : ExpectResult.Fail(string.Join(", ", rows.Select(d => d.Chosen + " [" + d.Reason + "]")));
            };

        /// <summary>
        /// rules/cb-whirlwind-ai(-ui) (CMB-022, D3; PHB p.102; step 19 review): an AI-run orc warrior given Dex 13, Int 13,
        /// Power Attack, Cleave, Combat Expertise, Dodge, Mobility, Spring Attack and Whirlwind Attack (BAB +4: one attack a
        /// round) at (6,10), sturdy, with three fighter 1 PCs within its reach: a 1-hp one at (5,10) and two sturdy ones at
        /// (7,10) and (6,11) (the two others Idle). The orc acts first; every d20 is a 15. One attack on each of three opponents is worth well over
        /// its one-attack full attack, so the AI chooses Whirlwind Attack: one attack on each fighter, three in all, and no
        /// Cleave after the 1-hp fighter drops (PHB p.102). Ui: the fighter at (7,10) is the Ui PC.
        /// </summary>
        private static ScenarioDef WhirlwindAi(bool ui)
        {
            string id = ui ? "rules/cb-whirlwind-ai-ui" : "rules/cb-whirlwind-ai";
            ScenarioBuilder b = Scenario.Define(id, "An AI-run orc chooses Whirlwind Attack against three fighters within reach, " + (ui ? "one of them a Ui PC" : "all Scripted") + ": one attack on each, no Cleave (D3; PHB p.102; CMB-022)")
                .Tags("rules", "ai", "attack", "feats", "combat-basics")
                .Covers("CMB-022", "PHB p.102", "D3", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("weak", ActorSource.Stats(() => RulesScenarios.Fighter("Weak Fighter", 1)), 5, 10, Control.Idle)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "East Fighter", 1)), 7, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("south", ActorSource.Stats(() => RulesScenarios.Fighter("South Fighter", 1)), 6, 11, Control.Idle)
                .Npc("orc", "orc_warrior", 6, 10, Control.Ai)
                .Tweak("weak", c => { Ready(c); RulesScenarios.StripArmor(c); c.Stats.CurrentHP = 1; })
                .Tweak("hero", c => { Ready(c); RulesScenarios.StripArmor(c); Sturdy(c); })
                .Tweak("south", c => { Ready(c); RulesScenarios.StripArmor(c); Sturdy(c); })
                .Tweak("orc", c =>
                {
                    Sturdy(c);
                    c.Stats.DEX = 13; // Whirlwind Attack's Dex 13 and Int 13 (PHB p.102)
                    c.Stats.INT = 13;
                    foreach (string feat in new[] { "Power Attack", "Cleave", "Combat Expertise", "Dodge", "Mobility", "Spring Attack", "Whirlwind Attack" })
                        c.Stats.AddFeat(feat);
                    c.Stats.BaseAttackBonusOverride = 4;
                })
                .Force(20, 15, null, -1)
                .Initiative("orc", "hero", "south", "weak")
                .Turn("hero", 1, Step.Pass());
            if (ui)
                b = b.Expect("The fighter at (7,10) is the Ui PC", Expect.Controller("hero", "ui"));
            return b
                .Expect("The orc's turn is an AI turn", Expect.Controller("orc", "ai"))
                .Expect("The AI chooses Whirlwind Attack", ChoseFeatAttack("WhirlwindAttack", ActionIds.WhirlwindAttack))
                .Expect("One attack on each fighter within reach", Expect.All(
                    Expect.Count("attack", e => e.Str("attacker") == "orc" && e.Str("target") == "weak" && !e.Bool("aoo"), 1, 1),
                    Expect.Count("attack", e => e.Str("attacker") == "orc" && e.Str("target") == "hero" && !e.Bool("aoo"), 1, 1),
                    Expect.Count("attack", e => e.Str("attacker") == "orc" && e.Str("target") == "south" && !e.Bool("aoo"), 1, 1)))
                .Expect("Three attacks in all: no Cleave after the 1-hp fighter drops (PHB p.102)",
                    Expect.Count("attack", e => e.Str("attacker") == "orc" && !e.Bool("aoo"), 3, 3))
                .Build();
        }

        /// <summary>
        /// rules/cb-manyshot-ai(-ui) (CMB-022, D3; PHB p.97; step 19 review): an AI-run archer (the ranged-kiter ranger
        /// fixture) given Dex 17, Point Blank Shot, Rapid Shot and Manyshot (BAB +6: two arrows), a longbow and 20 arrows,
        /// starts prone at (5,10); a sturdy fighter 1 PC stands 20 ft. away at (9,10). The archer acts first; every d20 is a
        /// 15. Its longbow does not work prone (PHB p.151), so it stands up with its move action, and with only its standard
        /// action left two arrows at -4 are worth more than one shot by the margin: the AI chooses Manyshot at the fighter,
        /// two attack events on one roll (the same die and total), no further attack, and both arrows spent (20 to 18).
        /// Ui: the fighter is the Ui PC.
        /// </summary>
        private static ScenarioDef ManyshotAi(bool ui)
        {
            string id = ui ? "rules/cb-manyshot-ai-ui" : "rules/cb-manyshot-ai";
            ScenarioBuilder b = Scenario.Define(id, "An AI-run archer chooses Manyshot at " + (ui ? "a Ui" : "a Scripted") + " fighter 20 ft. away: two arrows on one roll (D3; PHB p.97; CMB-022)")
                .Tags("rules", "ai", "attack", "ranged", "feats", "combat-basics")
                .Covers("CMB-022", "PHB p.97", "D3", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "Target Fighter", 1)), 9, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("archer", "test_archer_gust", 5, 10, Control.Ai)
                .StartCondition("archer", CombatConditionType.Prone, -1)
                .Tweak("hero", c => { Ready(c); RulesScenarios.StripArmor(c); Sturdy(c); })
                .Tweak("archer", c =>
                {
                    Sturdy(c);
                    Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20);
                    c.Stats.DEX = 17; // Manyshot's Dex 17 (PHB p.97)
                    foreach (string feat in new[] { "Point Blank Shot", "Rapid Shot", "Manyshot" })
                        c.Stats.AddFeat(feat);
                    c.Stats.BaseAttackBonusOverride = 6;
                })
                .Force(20, 15, null, -1)
                .Initiative("archer", "hero")
                .Turn("hero", 1,
                    Step.Assert("after the archer's turn", ctx =>
                    {
                        Fact(ctx, "arrowsAfter", ManyshotRules.ArrowsCarried(ctx.Get("archer")));
                        return true;
                    }),
                    Step.Pass());
            if (ui)
                b = b.Expect("The fighter is the Ui PC", Expect.Controller("hero", "ui"));
            return b
                .Expect("The archer's turn is an AI turn", Expect.Controller("archer", "ai"))
                .Expect("The AI chooses Manyshot", ChoseFeatAttack("Manyshot", ActionIds.Manyshot))
                .Expect("Two arrows at the fighter on one roll (the same die and total), and no other attack", v =>
                {
                    List<TraceEvent> arrows = v.Of("attack").Where(e => e.Str("attacker") == "archer" && !e.Bool("aoo")).ToList();
                    if (arrows.Count != 2)
                        return ExpectResult.Fail(arrows.Count + " attack events");
                    bool same = arrows[0].Int("die") == arrows[1].Int("die") && arrows[0].Int("total") == arrows[1].Int("total");
                    return same && arrows.All(e => e.Str("target") == "hero" && e.Bool("ranged"))
                        ? ExpectResult.Pass("die " + arrows[0].Int("die") + ", total " + arrows[0].Int("total"))
                        : ExpectResult.Fail(string.Join(" | ", arrows.Select(e => e.Str("target") + " " + e.Int("die") + "/" + e.Int("total"))));
                })
                .Expect("Both arrows are spent (20 to 18)", FactIs("arrowsAfter", 18))
                .Build();
        }
        // -- Step 20: grapple entry (CMB-260, CMB-294, CMB-121; PHB p.156-157) --

        /// <summary>
        /// rules/cb-grapple-hold-damage(-ui) (CMB-260; PHB p.156 step 3): a fighter 2 at (5,10), empty-handed, grapples a
        /// sturdy orc at (6,10) that acts first and passes and makes no attack of opportunity. The touch attack is a 20, the
        /// fighter's grapple check a 20 and the orc's a 1, the unarmed strike's d3 a 2. The won hold deals the unarmed strike's
        /// damage, nonlethal for a fighter without Improved Unarmed Strike: one "Hold damage" line, the orc's nonlethal damage up
        /// and its hit points unchanged. The fighter then moves into the orc's square (step 4) and both are grappling. Ui: the
        /// Grapple button of the Special Attack menu, then the orc.
        /// </summary>
        private static ScenarioDef GrappleHoldDamage(bool ui)
        {
            string id = ui ? "rules/cb-grapple-hold-damage-ui" : "rules/cb-grapple-hold-damage";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter's" : "A Scripted fighter's") + " won grapple hold deals unarmed strike damage, nonlethal, and it moves into the orc's square (PHB p.156; CMB-260)")
                .Tags("rules", "grapple", "maneuver", "combat-basics")
                .Covers("CMB-260", "CMB-294", "PHB p.156", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "Grappler", 2)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 6, 10, Control.Scripted)
                .Tweak("hero", c => { Ready(c); EmptyHands(c); })
                .Tweak("orc", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", 1)
                .Force(20, 1, "Grapple check", 1)
                .Force(3, 2, "Grapple damage", 1)
                .Initiative("orc", "hero")
                .Turn("orc", 1, Step.Pass())
                .Turn("hero", 1,
                    Step.Assert("before", ctx =>
                    {
                        CharacterController o = ctx.Get("orc");
                        Fact(ctx, "nlBefore", o.Stats.NonlethalDamage);
                        Fact(ctx, "hpBefore", o.Stats.CurrentHP);
                        return true;
                    }),
                    Step.Maneuver(SpecialAttackType.Grapple, "orc"),
                    Step.Assert("after the grapple", ctx =>
                    {
                        CharacterController h = ctx.Get("hero"), o = ctx.Get("orc");
                        Fact(ctx, "nlAfter", o.Stats.NonlethalDamage);
                        Fact(ctx, "hpAfter", o.Stats.CurrentHP);
                        Fact(ctx, "heroPos", Pos(h));
                        Fact(ctx, "orcPos", Pos(o));
                        Fact(ctx, "grappling", h.IsGrapplingWith(o) && o.IsGrapplingWith(h));
                        return true;
                    }));
            if (ui)
                b = b.Expect("The fighter's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("The grapple succeeds", v =>
                {
                    TraceEvent m = v.Maneuvers("hero", SpecialAttackType.Grapple).FirstOrDefault();
                    return m != null && m.Bool("success") ? ExpectResult.Pass("grapple #" + m.Seq, m.Seq) : ExpectResult.Fail(m == null ? "no grapple" : "failed");
                })
                .Expect("One hold damage line (unarmed strike, PHB p.156)", LogLines("Hold damage \\(unarmed strike, PHB p\\.156\\)", 1))
                .Expect("The orc takes nonlethal damage and keeps its hit points", v =>
                {
                    int before = FactInt(v, "nlBefore"), after = FactInt(v, "nlAfter");
                    bool hpSame = FactOf(v, "hpBefore") == FactOf(v, "hpAfter");
                    return after > before && hpSame ? ExpectResult.Pass("nonlethal " + before + " -> " + after) : ExpectResult.Fail("nonlethal " + before + " -> " + after + ", hp " + FactOf(v, "hpBefore") + " -> " + FactOf(v, "hpAfter"));
                })
                .Expect("The fighter moved into the orc's square and both are grappling", Expect.All(FactIs("heroPos", "6,10"), FactIs("orcPos", "6,10"), FactIs("grappling", true)))
                .Build();
        }

        /// <summary>
        /// rules/cb-grapple-entry-provokes-others(-ui) (CMB-294; PHB p.156 step 4): a fighter 2 with Improved Grapple (no
        /// attack of opportunity at the grab, PHB p.95) at (5,10) grapples a sturdy orc at (6,10). A second orc at (4,11)
        /// threatens the fighter's square; a third at (7,11) threatens the orc's square only. The orcs act first and pass. The
        /// touch attack and both grapple checks are forced (20, 20 against 1). The won hold's move into the orc's square
        /// provokes from the orc at (4,11) only: one attack of opportunity, "grapple-entry"; none from the grappled orc (PHB
        /// p.156: not the target) and none from the orc at (7,11) (entering a square provokes nothing). The fighter, sturdy,
        /// ends in the orc's square, grappling. Ui: the Grapple button, then the orc.
        /// </summary>
        private static ScenarioDef GrappleEntryProvokesOthers(bool ui)
        {
            string id = ui ? "rules/cb-grapple-entry-provokes-others-ui" : "rules/cb-grapple-entry-provokes-others";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter's" : "A Scripted fighter's") + " move into the grappled orc's square provokes from the other orc threatening it, not from the target (PHB p.156; CMB-294)")
                .Tags("rules", "grapple", "maneuver", "aoo", "combat-basics")
                .Covers("CMB-294", "PHB p.156", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "Grappler", 2, "Improved Unarmed Strike", "Improved Grapple")), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 6, 10, Control.Scripted)
                .Npc("side", "orc_warrior", 4, 11, Control.Scripted)
                .Npc("far", "orc_warrior", 7, 11, Control.Scripted)
                .Tweak("hero", c => { Ready(c); EmptyHands(c); c.Stats.DEX = 13; c.Stats.INT = 13; })
                .Tweak("orc", Sturdy)
                .Tweak("side", Sturdy)
                .Tweak("far", Sturdy)
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", 1)
                .Force(20, 1, "Grapple check", 1)
                .Initiative("orc", "side", "far", "hero")
                .Turn("orc", 1, Step.Pass())
                .Turn("side", 1, Step.Pass())
                .Turn("far", 1, Step.Pass())
                .Turn("hero", 1,
                    Step.Maneuver(SpecialAttackType.Grapple, "orc"),
                    Step.Assert("after the grapple", ctx =>
                    {
                        CharacterController h = ctx.Get("hero"), o = ctx.Get("orc");
                        Fact(ctx, "heroPos", Pos(h));
                        Fact(ctx, "grappling", h.IsGrapplingWith(o));
                        return true;
                    }));
            if (ui)
                b = b.Expect("The fighter's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("The grapple succeeds", v =>
                {
                    TraceEvent m = v.Maneuvers("hero", SpecialAttackType.Grapple).FirstOrDefault();
                    return m != null && m.Bool("success") ? ExpectResult.Pass("grapple #" + m.Seq, m.Seq) : ExpectResult.Fail(m == null ? "no grapple" : "failed");
                })
                .Expect("One attack of opportunity on the move into the orc's square, by the orc at (4,11)",
                    Expect.Count("aoo", e => e.Str("by") == "side" && e.Str("target") == "hero" && e.Str("trigger") == "grapple-entry", 1, 1))
                .Expect("None from the grappled orc or from the orc that threatens only the square entered", Expect.All(
                    Expect.None("aoo", e => e.Str("by") == "orc"),
                    Expect.None("aoo", e => e.Str("by") == "far")))
                .Expect("No other attack of opportunity on the fighter (Improved Grapple: none at the grab)",
                    Expect.Count("aoo", e => e.Str("target") == "hero", 1, 1))
                .Expect("The fighter ends in the orc's square, grappling", Expect.All(FactIs("heroPos", "6,10"), FactIs("grappling", true)))
                .Build();
        }

        /// <summary>
        /// rules/cb-join-grapple(-ui) (CMB-121; PHB p.157 Joining a Grapple): a fighter ("ally") grapples a sturdy orc (set
        /// up on the orc's turn: the ally moves into the orc's square, (6,10)). The hero, a fighter 2 at (7,10), grapples the
        /// orc: the grab succeeds automatically (no touch attack roll), no attack of opportunity (here the grappling orc could
        /// make none anyway, PHB p.156, so the join's own no-AoO rule is not singled out), and the opposed check is
        /// still rolled (forced 20 against 1). The hero joins the grapple, moves into the orc's square, and the orc now has two
        /// grappling opponents (two of the four a Medium creature can have, PHB p.157). Ui: the Grapple button, then the orc.
        /// </summary>
        private static ScenarioDef JoinGrapple(bool ui)
        {
            string id = ui ? "rules/cb-join-grapple-ui" : "rules/cb-join-grapple";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter" : "A Scripted fighter") + " joins a grapple in progress: an automatic grab, no attack of opportunity, the opposed check still rolled (PHB p.157; CMB-121)")
                .Tags("rules", "grapple", "maneuver", "combat-basics")
                .Covers("CMB-121", "PHB p.157", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "Joiner", 2)), 7, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 2)), 5, 10, Control.Scripted)
                .Npc("orc", "orc_warrior", 6, 10, Control.Scripted)
                .Tweak("hero", c => { Ready(c); EmptyHands(c); })
                .Tweak("ally", c => { Ready(c); EmptyHands(c); })
                .Tweak("orc", Sturdy)
                .Force(20, 20, "Grapple check", 1)
                .Force(20, 1, "Grapple check", 1)
                .RecordDice()
                .Initiative("orc", "ally", "hero")
                .Turn("orc", 1, Step.Assert("the ally grapples the orc", ctx => { Fact(ctx, "setup", StartGrapple(ctx, "ally", "orc")); return true; }), Step.EndTurn())
                .Turn("ally", 1, Step.Pass())
                .Turn("hero", 1,
                    Step.Assert("before", ctx =>
                    {
                        Fact(ctx, "refusalBefore", GrappleEntryRules.StartRefusal(ctx.Get("hero"), ctx.Get("orc")) ?? "none");
                        return true;
                    }),
                    Step.Maneuver(SpecialAttackType.Grapple, "orc"),
                    Step.Assert("after the join", ctx =>
                    {
                        CharacterController h = ctx.Get("hero"), o = ctx.Get("orc"), a = ctx.Get("ally");
                        Fact(ctx, "heroGrappling", h.IsGrapplingWith(o));
                        Fact(ctx, "allyGrappling", a.IsGrapplingWith(o));
                        Fact(ctx, "opponents", o.GetDirectGrappleOpponents().Count);
                        Fact(ctx, "heroPos", Pos(h));
                        Fact(ctx, "orcPos", Pos(o));
                        return true;
                    }));
            if (ui)
                b = b.Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("Fixture: the ally grapples the orc, and the hero may join", Expect.All(Expect.AssertsPass(), FactIs("setup", true), FactIs("refusalBefore", "none")))
                .Expect("The hero's grapple succeeds with the forced opposed check (20 against 1)", v =>
                {
                    TraceEvent m = v.Maneuvers("hero", SpecialAttackType.Grapple).FirstOrDefault();
                    if (m == null)
                        return ExpectResult.Fail("no grapple");
                    return m.Bool("success") && m.Int("checkRoll") == 20 && m.Int("opposedRoll") == 1
                        ? ExpectResult.Pass("grapple #" + m.Seq, m.Seq) : ExpectResult.Fail("success " + m.Bool("success") + ", rolls " + m.Int("checkRoll") + "/" + m.Int("opposedRoll"), m.Seq);
                })
                .Expect("The grab succeeds automatically: no touch attack roll", Expect.All(
                    LogLines("succeeds automatically", 1),
                    v => v.Of("dice").Any(e => (e.Str("ctx") ?? "") == "Touch attack") ? ExpectResult.Fail("a touch attack was rolled") : ExpectResult.Pass("no touch attack roll")))
                .Expect("No attack of opportunity on the hero (the grappling orc threatens nothing, PHB p.156, so this cannot single out the join's own no-AoO rule in ThreatSystem.GetManeuverAoOProvokers)", Expect.None("aoo", e => e.Str("target") == "hero"))
                .Expect("The hero joins: the orc has two grappling opponents and the hero is in its square", Expect.All(
                    FactIs("heroGrappling", true), FactIs("allyGrappling", true), FactIs("opponents", 2), FactIs("heroPos", "6,10"), FactIs("orcPos", "6,10")))
                .Build();
        }

        // -- Step 21: grapple attacks inside it (CMB-145, CMB-189, CMB-297, CMB-295, CMB-033; PHB p.151, p.156) --

        /// <summary>
        /// rules/cb-grapple-attack-minus-four(-ui) (CMB-145; PHB p.156: a grapple attack takes -4): a fighter 4 with a dagger
        /// in hand at (5,10) is grappled by a sturdy orc at (6,10) (set up on the orc's turn). The fighter attacks the orc
        /// with its light weapon: the attack's modifier is BAB + STR + size + the condition terms, the Grappled row's one -4
        /// (no second -4 from the action: it was -8). Ui: the Grapple: Light Weapon button.
        /// </summary>
        private static ScenarioDef GrappleAttackMinusFour(bool ui)
        {
            string id = ui ? "rules/cb-grapple-attack-minus-four-ui" : "rules/cb-grapple-attack-minus-four";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui fighter's" : "A Scripted fighter's") + " light-weapon attack in a grapple takes one -4, not -8 (PHB p.156; CMB-145)")
                .Tags("rules", "grapple", "combat-basics")
                .Covers("CMB-145", "PHB p.156", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "Grappler", 4)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 6, 10, Control.Scripted)
                .Tweak("hero", c => { Ready(c); WieldMelee(c, ItemID.WeaponDagger); })
                .Tweak("orc", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Force(20, 10, null, -1)
                .Initiative("orc", "hero")
                .Turn("orc", 1, Step.Assert("the orc grapples the hero", ctx => { Fact(ctx, "setup", StartGrapple(ctx, "orc", "hero")); return true; }), Step.EndTurn())
                .Turn("hero", 1,
                    Step.Assert("before", ctx =>
                    {
                        CharacterStats s = ctx.Get("hero").Stats;
                        Fact(ctx, "base", s.BaseAttackBonus + s.STRMod + s.SizeModifier);
                        Fact(ctx, "cond", s.ConditionAttackPenalty);
                        return true;
                    }),
                    Step.GrappleAction("LightWeapon"),
                    Step.EndTurn());
            if (ui)
                b = b.Expect("The fighter's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("The fixture holds: both grappling, the Grappled row is -4", Expect.All(FactIs("setup", true), FactIs("cond", -4)))
                .Expect("One attack by the fighter, at BAB + STR + size - 4 (PHB p.156)", v =>
                {
                    List<TraceEvent> atks = v.Attacks("hero", "orc", false, 1);
                    int want = FactInt(v, "base") + FactInt(v, "cond");
                    if (atks.Count != 1)
                        return ExpectResult.Fail(atks.Count + " attack(s)", atks.Select(e => e.Seq).ToArray());
                    int mod = atks[0].Int("mod");
                    return mod == want ? ExpectResult.Pass("mod " + mod + " (" + atks[0].Str("weapon") + ")", atks[0].Seq)
                        : ExpectResult.Fail("mod " + mod + ", expected " + want, atks[0].Seq);
                })
                .Build();
        }

        /// <summary>A Human fighter 6 (BAB +6, STR 16, Improved Grapple) with Pounce, a claw (Improved Grab) and two bites, no weapons.</summary>
        private static CharacterStats PounceBeast(string name)
        {
            CharacterStats s = RulesScenarios.Fighter(name, 6, "Improved Grapple");
            s.NaturalAttacks.Clear();
            s.NaturalAttacks.Add(new NaturalAttackDefinition { Name = "Claw", DamageDice = 6, DamageCount = 1, Count = 1, IsPrimary = true, BonusDamageSource = DamageBonusSource.Strength });
            s.NaturalAttacks.Add(new NaturalAttackDefinition { Name = "Bite", DamageDice = 4, DamageCount = 1, Count = 2, IsPrimary = false, BonusDamageSource = DamageBonusSource.StrengthHalf });
            s.HasImprovedGrab = true;
            s.ImprovedGrabTriggerAttackName = "Claw";
            s.HasPounce = true;
            return s;
        }

        /// <summary>
        /// rules/cb-pc-pounce-grab-continues(-ui) (CMB-189; MM p.310, p.313, PHB p.156): a PC beast (fighter 6, BAB +6: two
        /// steps on its ladder) with Pounce, a claw with Improved Grab and two bites charges a weak goblin. The claw hits
        /// (every d20 19) and the grab holds (grapple checks 10: +13 against -9); the pounce's one step made is recorded, so
        /// the turn goes on with one grapple action (CMB-146: a natural attacker's grapple attacks follow its ladder). Scripted:
        /// the AI's grapple turn takes it at once (AI_GrappleRestrictedTurn after the charge). Ui: the action choices come
        /// back and the Grapple attack button makes a bite.
        /// </summary>
        private static ScenarioDef PcPounceGrabContinues(bool ui)
        {
            string id = ui ? "rules/cb-pc-pounce-grab-continues-ui" : "rules/cb-pc-pounce-grab-continues";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui PC's" : "A Scripted PC's") + " pounce grab leaves its remaining ladder step as a grapple action (MM p.310, PHB p.156; CMB-189)")
                .Tags("rules", "grapple", "charge", "combat-basics")
                .Covers("CMB-189", "CMB-146", "MM p.310", "MM p.313", "PHB p.156", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => PounceBeast(ui ? "Hero" : "Pouncer")), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("goblin", "goblin", 11, 10, Control.Scripted)
                .Tweak("hero", c => { Sturdy(c); RulesScenarios.StripAllWeapons(c); })
                .Tweak("goblin", c =>
                {
                    Sturdy(c);
                    c.Stats.AdjustMaxHP(100);
                    c.Stats.CurrentHP += 100;
                    c.Stats.CanMakeAttacksOfOpportunity = false;
                    c.Stats.STR = 1;
                    c.Stats.BaseAttackBonusOverride = 0;
                })
                .RecordDice()
                .Force(20, 10, "Grapple check", -1)
                .Force(20, 19, null, -1)
                .Initiative("goblin", "hero")
                .Turn("goblin", 1, Step.Pass());
            b = ui
                ? b.Turn("hero", 1, Step.Charge("goblin"), Step.AnswerImprovedGrab("grapple"), Step.GrappleAttack("Bite"), Step.EndTurn())
                   .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                   .Expect("The charge, the grab answer and the grapple attack are done", Expect.All(
                       Expect.StepStatus("hero", 1, "Charge", 0, "done"),
                       Expect.StepStatus("hero", 1, "AnswerImprovedGrab(grapple)", 0, "done")))
                   .Expect("The claw hits, then a bite as the grapple attack: two attacks in round 1 (PHB p.156)", v =>
                   {
                       // The trace's weapon field names a natural attack "Unarmed strike"; the attack logs name it.
                       List<TraceEvent> r1 = v.Attacks("hero", "goblin", false, 1);
                       int bites = v.Log("attacks Goblin with its Bite while grappling").Count(e => e.Round == 1);
                       return r1.Count == 2 && r1[0].Bool("hit") && bites == 1
                           ? ExpectResult.Pass("claw hit, then the grapple bite", r1.Select(e => e.Seq).ToArray())
                           : ExpectResult.Fail(r1.Count + " attacks, " + bites + " grapple bite line(s)", r1.Select(e => e.Seq).ToArray());
                   })
                : b.Turn("hero", 1, Step.Charge("goblin"))
                   .Expect("The charge is done", Expect.StepStatus("hero", 1, "Charge", 0, "done"))
                   .Expect("After the grab the hero takes a grapple action in round 1 (PHB p.156)", v =>
                   {
                       TraceEvent hit = v.Attacks("hero", "goblin").FirstOrDefault(e => e.Bool("hit"));
                       if (hit == null) return ExpectResult.Fail("the hero never hit");
                       List<TraceEvent> grab = v.Of("dice").Where(e => e.Seq > hit.Seq && e.Round == 1 && e.Str("ctx") == "Grapple check").ToList();
                       if (grab.Count < 2) return ExpectResult.Fail(grab.Count + " grapple checks after the claw");
                       int after = grab[1].Seq;
                       TraceEvent more = v.Attacks("hero", null, false, 1).FirstOrDefault(e => e.Seq > after);
                       if (more == null) more = grab.Skip(2).FirstOrDefault();
                       if (more == null) more = v.Log("GRAPPLE \\[").FirstOrDefault(e => e.Seq > after && e.Round == 1);
                       return more != null ? ExpectResult.Pass("grapple action #" + more.Seq, more.Seq) : ExpectResult.Fail("nothing after the grab #" + after, after);
                   });
            return b
                .Expect("One line: the pounce's remaining attack is a grapple action", LogLines("the pounce's 1 remaining attack\\(s\\) are grapple actions", 1))
                .Build();
        }

        /// <summary>
        /// rules/cb-arrow-into-grapple-random(-ui) (CMB-297; PHB p.151 Table 8-6 note 3: a ranged attack at a grappler strikes a
        /// random grappling combatant): an orc at (12,10) grapples the sturdy ally at (13,10) (set up on its turn); the archer,
        /// a fighter 4 with a longbow at (5,10), shoots at the orc. The random pick ("Ranged attack into a grapple", d2) is
        /// forced to 2: the arrow is rolled against the ally instead. Ui: the Attack button, then the orc.
        /// </summary>
        private static ScenarioDef ArrowIntoGrappleRandom(bool ui)
        {
            string id = ui ? "rules/cb-arrow-into-grapple-random-ui" : "rules/cb-arrow-into-grapple-random";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui archer's" : "A Scripted archer's") + " arrow at a grappler strikes a random grappling combatant (PHB p.151; CMB-297)")
                .Tags("rules", "grapple", "ranged", "combat-basics")
                .Covers("CMB-297", "PHB p.151", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter(ui ? "Hero" : "Archer", 4)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 4)), 13, 10, Control.Scripted)
                .Npc("orc", "orc_warrior", 12, 10, Control.Scripted)
                .Tweak("hero", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                .Tweak("ally", c => { Ready(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Tweak("orc", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .RecordDice()
                .Force(2, 2, "Ranged attack into a grapple", 1)
                .Initiative("orc", "ally", "hero")
                .Turn("orc", 1, Step.Assert("the orc grapples the ally", ctx => { Fact(ctx, "setup", StartGrapple(ctx, "orc", "ally")); return true; }), Step.EndTurn())
                .Turn("ally", 1, Step.Pass())
                .Turn("hero", 1, Step.Attack("orc"), Step.EndTurn());
            if (ui)
                b = b.Expect("The archer's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("The fixture holds", FactIs("setup", true))
                .Expect("One random pick among the two grapplers", v =>
                {
                    List<TraceEvent> d = v.Of("dice").Where(e => e.Str("ctx") == "Ranged attack into a grapple").ToList();
                    return d.Count == 1 && d[0].Int("sides") == 2 ? ExpectResult.Pass("d2 = " + d[0].Int("value"), d[0].Seq) : ExpectResult.Fail(d.Count + " pick(s)");
                })
                .Expect("The arrow is rolled against the ally, none against the orc (PHB p.151)", v =>
                {
                    List<TraceEvent> atAlly = v.Attacks("hero", "ally", false, 1), atOrc = v.Attacks("hero", "orc", false, 1);
                    return atAlly.Count == 1 && atAlly[0].Bool("ranged") && atOrc.Count == 0
                        ? ExpectResult.Pass("one ranged attack on the ally", atAlly[0].Seq)
                        : ExpectResult.Fail(atAlly.Count + " on the ally, " + atOrc.Count + " on the orc");
                })
                .Expect("One redirect line", LogLines("ranged attack into the grapple strikes Ally instead of", 1))
                .Build();
        }

        /// <summary>
        /// rules/cb-ray-into-grapple-random(-ui) (step 21 review; CMB-297; PHB p.175: a ray is a ranged attack; PHB p.151 Table
        /// 8-6 note 3): an orc at (12,10) grapples the sturdy ally at (13,10) (set up on its turn); a wizard 5 at (8,10) (in the ray's close range) casts
        /// Ray of Enfeeblement at the orc (the cast core's MirrorImage stage, PC and NPC alike). The random pick ("Ranged
        /// attack into a grapple", d2) is forced to 2 and the touch d20 to 20: the ray strikes the other grappler, which is enfeebled,
        /// and its aim is not. Scripted: aimed at the orc. Ui: aimed at the ally (the orc shares its square, where a click picks the ally).
        /// </summary>
        private static ScenarioDef RayIntoGrappleRandom(bool ui)
        {
            string id = ui ? "rules/cb-ray-into-grapple-random-ui" : "rules/cb-ray-into-grapple-random";
            // The grapple puts the orc in the ally's square, where a Ui click picks the ally: the Ui wizard aims at the ally
            // and the forced pick strikes the orc; the Scripted wizard aims at the orc and strikes the ally.
            string aim = ui ? "ally" : "orc", struck = ui ? "orc" : "ally";
            string aimName = ui ? "Ally" : "Orc Warrior", struckName = ui ? "Orc Warrior" : "Ally";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui wizard's" : "A Scripted wizard's") + " ray at a grappler strikes a random grappling combatant (PHB p.151, p.175; CMB-297)")
                .Tags("rules", "grapple", "ranged", "cast-pipeline", "combat-basics")
                .Covers("CMB-297", "PHB p.151", "PHB p.175", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Wizard(ui ? "Hero" : "Raycaster", 5)), 8, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally", 4)), 13, 10, Control.Scripted)
                .Npc("orc", "orc_warrior", 12, 10, Control.Scripted)
                .Tweak("hero", c => { Sturdy(c); PrepareOnly(c, 1, SpellNames.RAY_OF_ENFEEBLEMENT); })
                .Tweak("ally", c => { Ready(c); Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Tweak("orc", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .RecordDice()
                .Force(2, 2, "Ranged attack into a grapple", 1)
                .Force(20, 20, SpellCaster.TouchAttackContext, 1)
                .Initiative("orc", "hero", "ally")
                .Turn("orc", 1, Step.Assert("the orc grapples the ally", ctx => { Fact(ctx, "setup", StartGrapple(ctx, "orc", "ally")); return true; }), Step.EndTurn())
                .Turn("hero", 1, Step.Cast(SpellNames.RAY_OF_ENFEEBLEMENT, aim), Step.EndTurn())
                .Turn("ally", 1, Step.Assert("after the ray", ctx =>
                {
                    Fact(ctx, "ally.enfeebled", ctx.Get("ally").ActiveEnfeeblementEffect != null);
                    Fact(ctx, "orc.enfeebled", ctx.Get("orc").ActiveEnfeeblementEffect != null);
                    return true;
                }), Step.Pass());
            if (ui)
                b = b.Expect("The wizard's turn is a Ui turn", Expect.Controller("hero", "ui"));
            return b
                .Expect("The fixture holds", FactIs("setup", true))
                .Expect("One random pick among the two grapplers", v =>
                {
                    List<TraceEvent> d = v.Of("dice").Where(e => e.Str("ctx") == "Ranged attack into a grapple").ToList();
                    return d.Count == 1 && d[0].Int("sides") == 2 ? ExpectResult.Pass("d2 = " + d[0].Int("value"), d[0].Seq) : ExpectResult.Fail(d.Count + " pick(s)");
                })
                .Expect("One redirect line", LogLines("ranged attack into the grapple strikes " + struckName + " instead of " + aimName, 1))
                .Expect("The ray enfeebles the creature struck, not its aim (PHB p.151)", Expect.All(FactIs(struck + ".enfeebled", true), FactIs(aim + ".enfeebled", false)))
                .Build();
        }

        /// <summary>
        /// rules/cb-grappled-caster-component (AI) and -ui (CMB-295, CMB-033; PHB p.156: a grappled caster needs its material
        /// component or focus in hand; Retrieve a Spell Component is a full-round action with no grapple check): a wizard 5 at
        /// (5,10) with only Suggestion (V, M) prepared is grappled by a sturdy orc at (6,10) (set up on the orc's turn). AI: the
        /// wizard, the weaker grappler, finds no legal cast (the component is not in hand) and retrieves the component, for a
        /// spell its cast chooser would cast; next round it casts Suggestion (step 21 review).
        /// Ui: the Suggestion cast at an idle goblin at (8,10) (not the orc, which shares the wizard's square, so a click
        /// would not single it out) is refused, nothing spent; the Retrieve button takes the component in hand; next round
        /// the cast gets past the grapple rule (its grappled Concentration check is rolled).
        /// </summary>
        private static ScenarioDef GrappledCasterComponent(bool ui)
        {
            string id = ui ? "rules/cb-grappled-caster-component-ui" : "rules/cb-grappled-caster-component";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A Ui" : "An AI") + " grappled wizard needs Suggestion's component in hand and retrieves it (PHB p.156; CMB-295, CMB-033)")
                .Tags("rules", "grapple", "spell", "combat-basics")
                .Covers("CMB-295", "CMB-033", "PHB p.156", "PC_NPC_PARITY", "AI")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => Wizard(ui ? "Hero" : "Mage", 5)), 5, 10, ui ? Control.Ui : Control.Ai)
                .Npc("orc", "orc_warrior", 6, 10, Control.Scripted)
                .Npc("gob", "goblin", 8, 10, Control.Idle)
                .Tweak("hero", c => { Sturdy(c); PrepareOnly(c, 3, SpellNames.SUGGESTION); })
                .Tweak("gob", Sturdy)
                .Tweak("orc", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Initiative("orc", "hero", "gob")
                .Turn("orc", 1, Step.Assert("the orc grapples the hero", ctx =>
                {
                    Fact(ctx, "setup", StartGrapple(ctx, "orc", "hero"));
                    Fact(ctx, "weaker", ctx.Get("hero").GetGrappleModifier() < ctx.Get("orc").GetGrappleModifier());
                    Fact(ctx, "slots.before", UnusedSlotsWith(ctx.Get("hero"), SpellNames.SUGGESTION));
                    return true;
                }), Step.EndTurn())
                .Turn("orc", 2, Step.Assert("after the hero's first turn", ctx =>
                {
                    CharacterController h = ctx.Get("hero");
                    Fact(ctx, "inHand", h.ComponentInHandSpellId ?? "none");
                    Fact(ctx, "slots.r1", UnusedSlotsWith(h, SpellNames.SUGGESTION));
                    Fact(ctx, "grappling.r2", h.IsGrappling());
                    return true;
                }), Step.EndTurn());
            if (ui)
                b = b.Turn("hero", 1, Step.Cast(SpellNames.SUGGESTION, "gob"), Step.GrappleAction("Retrieve"), Step.EndTurn())
                     .Turn("hero", 2, Step.Cast(SpellNames.SUGGESTION, "gob"), Step.EndTurn())
                     .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                     .Expect("The first cast is refused for the component (PHB p.156)", v =>
                     {
                         int n = v.Log("must be in hand").Count(e => e.Round == 1);
                         return n >= 1 ? ExpectResult.Pass(n + " refusal line(s)") : ExpectResult.Fail("no refusal line in round 1");
                     })
                     .Expect("Round 2: the cast passes the grapple rule (its grappled Concentration check is rolled)", v =>
                     {
                         List<TraceEvent> l = v.Log("casting concentration \\([^,]+, Suggestion\\)");
                         return l.Count == 1 && l[0].Round == 2 ? ExpectResult.Pass("check in round 2", l[0].Seq) : ExpectResult.Fail(l.Count + " check line(s)");
                     });
            else
                b = b.Expect("The fixture holds: the wizard is the weaker grappler", FactIs("weaker", true))
                     .Expect("No cast passes the grapple rule in round 1", v =>
                     {
                         int n = v.Log("casting concentration \\([^,]+, Suggestion\\)").Count(e => e.Round == 1);
                         return n == 0 ? ExpectResult.Pass("none") : ExpectResult.Fail(n + " check line(s) in round 1");
                     })
                     // Step 21 review: the AI retrieves only for a spell its cast chooser would cast, and casts it next turn.
                     .Expect("Round 2: the AI casts Suggestion with the component in hand (its grappled Concentration check)", v =>
                     {
                         List<TraceEvent> l = v.Log("casting concentration \\([^,]+, Suggestion\\)");
                         return l.Count == 1 && l[0].Round == 2 ? ExpectResult.Pass("check in round 2", l[0].Seq) : ExpectResult.Fail(l.Count + " check line(s)");
                     });
            return b
                .Expect("The fixture holds", FactIs("setup", true))
                .Expect("One retrieve line in round 1 (a full-round action, no grapple check)", v =>
                {
                    List<TraceEvent> l = v.Log("produces the components of Suggestion");
                    return l.Count == 1 && l[0].Round == 1 ? ExpectResult.Pass("retrieve #" + l[0].Seq, l[0].Seq) : ExpectResult.Fail(l.Count + " retrieve line(s)");
                })
                .Expect("After round 1 the component is in hand and the slot unspent", Expect.All(FactIs("inHand", SpellNames.SUGGESTION), FactIs("slots.before", 1), FactIs("slots.r1", 1)))
                .Build();
        }

        // -- Step 22: start/complete full-round action (CMB-278, SPL-168; PHB p.142) --

        /// <summary>Staggered: nonlethal damage equal to the current hit points (PHB p.146, p.300), so one action a turn.</summary>
        private static void Stagger(CharacterController c)
        {
            c.Stats.ApplyNonlethalDamage(c.Stats.CurrentHP - c.Stats.NonlethalDamage);
            c.SyncHPStateFromCurrentHP(emitLog: false);
        }

        /// <summary>An unloaded heavy crossbow in the main hand, 10 bolts, no other weapon.</summary>
        private static void UnloadedHeavyCrossbow(CharacterController c)
        {
            Wield(c, ItemID.WeaponCrossbowHeavy, ItemID.AmmoBolt, 10);
            global::Inventory inv = Inv(c);
            if (inv != null && inv.RightHandSlot != null)
                inv.RightHandSlot.IsLoaded = false;
        }

        private static string StartedOf(CharacterController c) => c.StartedFullRound != null ? c.StartedFullRound.Describe() : "none";

        private static bool Loaded(CharacterController c)
        {
            ItemData w = c.GetEquippedMainWeapon();
            return w != null && w.IsLoaded;
        }

        /// <summary>The unused level-1 slots of <paramref name="c"/> holding <paramref name="spellId"/>.</summary>
        private static int ReadySlots(CharacterController c, string spellId)
        {
            SpellcastingComponent sc = c.Spellcasting;
            return sc == null || sc.SpellSlots == null ? -1
                : sc.SpellSlots.Count(x => x != null && !x.IsUsed && x.PreparedSpell != null && x.PreparedSpell.SpellId == spellId);
        }

        /// <summary>
        /// rules/cb-staggered-reload-heavy-crossbow(-ui) (CMB-278; PHB p.142: a creature limited to a standard action starts
        /// a heavy crossbow's full-round load with one standard action and completes it the next round with another, PHB
        /// p.114-115): a staggered crossbowman (nonlethal damage equal to its hit points, PHB p.146) with an unloaded heavy
        /// crossbow cannot load it outright; round 1 it starts the load (nothing loaded, the standard action spent), round 2
        /// it completes it (loaded, the standard action spent, no shot). AI: an AI-run staggered orc (TryStartedFullRoundTurn
        /// starts and completes it) against a distant fighter. Ui: a staggered fighter: the Start Full-Round button's "Load
        /// Crossbow, Heavy", then the Reload button.
        /// </summary>
        private static ScenarioDef StaggeredReloadHeavyCrossbow(bool ui)
        {
            string id = ui ? "rules/cb-staggered-reload-heavy-crossbow-ui" : "rules/cb-staggered-reload-heavy-crossbow";
            string shooter = ui ? "hero" : "orc", other = ui ? "orc" : "hero";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A staggered Ui fighter" : "A staggered AI orc") + " loads a heavy crossbow over two rounds with two standard actions (PHB p.142; CMB-278)")
                .Tags("rules", "start-full-round", "reload", "combat-basics")
                .Covers("CMB-278", "PHB p.142", "PHB p.114", "PHB p.146", "PC_NPC_PARITY")
                .MaxRounds(2);
            if (ui)
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 4)), 5, 10, Control.Ui)
                    .Npc("orc", "orc_warrior", 14, 10, Control.Scripted)
                    .Tweak("hero", c => { UnloadedHeavyCrossbow(c); Stagger(c); })
                    .Tweak("orc", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                    .Initiative("hero", "orc");
            else
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Target", 4)), 5, 10, Control.Scripted)
                    .Npc("orc", "orc_warrior", 14, 10, Control.Ai)
                    .Tweak("hero", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                    .Tweak("orc", c => { UnloadedHeavyCrossbow(c); Stagger(c); })
                    .Initiative("orc", "hero");
            Step Record(string tag) => Step.Assert(tag, ctx =>
            {
                CharacterController c = ctx.Get(shooter);
                Fact(ctx, tag + ".loaded", Loaded(c));
                Fact(ctx, tag + ".started", StartedOf(c));
                Fact(ctx, tag + ".std", c.Actions.HasStandardAction);
                return true;
            });
            Step Before = Step.Assert("before", ctx =>
            {
                CharacterController c = ctx.Get(shooter);
                Fact(ctx, "staggered", c.Actions.SingleActionOnly);
                Fact(ctx, "plainReload", ReloadRules.Check(c, out _, out _));
                return true;
            });
            if (ui)
                b = b.Turn("hero", 1, Before, Step.StartFullRound(StartedFullRoundRules.ReloadVariant), Record("r1"))
                    .Turn("hero", 2, Step.Reload(), Record("r2"))
                    .Turn("orc", 1, Step.Pass())
                    .Turn("orc", 2, Step.Pass())
                    .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                    .Expect("The start and the reload steps are done", Expect.All(
                        Expect.StepStatus("hero", 1, "StartFullRound(reload)", 0, "done"),
                        Expect.StepStatus("hero", 2, "Reload", 0, "done")));
            else
                b = b.Turn("hero", 1, Before, Record("r1"), Step.Pass())
                    .Turn("hero", 2, Record("r2"), Step.Pass());
            return b
                .Expect("The crossbowman is staggered and cannot load a heavy crossbow outright (a full-round action)", Expect.All(FactIs("staggered", true), FactIs("plainReload", false)))
                .Expect("Round 1: the load is started with the standard action; the crossbow is not loaded yet (PHB p.142)",
                    Expect.All(FactIs("r1.loaded", false), FactIs("r1.started", "loading Crossbow, Heavy"), FactIs("r1.std", false)))
                .Expect("Round 2: the load is completed with a standard action; the crossbow is loaded and the started action is gone",
                    Expect.All(FactIs("r2.loaded", true), FactIs("r2.started", "none"), FactIs("r2.std", false)))
                .Expect("One start line in round 1 and one completing reload line in round 2", v =>
                {
                    List<TraceEvent> starts = v.Log("starts loading Crossbow, Heavy"), done = v.Log("completing the load started last round");
                    return starts.Count == 1 && starts[0].Round == 1 && done.Count == 1 && done[0].Round == 2
                        ? ExpectResult.Pass("start #" + starts[0].Seq + ", load #" + done[0].Seq, starts[0].Seq, done[0].Seq)
                        : ExpectResult.Fail(starts.Count + " start line(s), " + done.Count + " completing line(s)");
                })
                .Expect("No attack by the crossbowman in rounds 1-2 (no standard action is left for a shot)", v =>
                {
                    int n = v.Attacks(shooter, other, false).Count;
                    return n == 0 ? ExpectResult.Pass("none") : ExpectResult.Fail(n + " attack(s)");
                })
                .Build();
        }

        /// <summary>
        /// rules/cb-slowed-coup-de-grace(-ui) (CMB-278; PHB p.142, p.153, p.280: a slowed creature has one standard action, so
        /// it starts a coup de grace in one round and delivers it the next): a slowed attacker adjacent to a helpless foe is
        /// not offered a coup de grace outright; round 1 it starts one on the foe (no blow, the standard action spent), round
        /// 2 it delivers it with a standard action (the maneuver succeeds). AI: an AI-run slowed orc that takes coups de grace
        /// (its data override) beside a helpless fighter. Ui: a slowed fighter with a longsword beside a helpless orc: the
        /// Start Full-Round button's "Coup de grace: Orc Warrior", then the Special Attack menu's coup de grace.
        /// </summary>
        private static ScenarioDef SlowedCoupDeGrace(bool ui)
        {
            string id = ui ? "rules/cb-slowed-coup-de-grace-ui" : "rules/cb-slowed-coup-de-grace";
            string attacker = ui ? "hero" : "orc", victim = ui ? "orc" : "sleeper";
            ScenarioBuilder b = Scenario.Define(id, (ui ? "A slowed Ui fighter" : "A slowed AI orc") + " delivers a coup de grace over two rounds with two standard actions (PHB p.142, p.153; CMB-278)")
                .Tags("rules", "start-full-round", "coup-de-grace", "combat-basics")
                .Covers("CMB-278", "PHB p.142", "PHB p.153", "PHB p.280", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("reserve", ActorSource.Stats(() => RulesScenarios.Fighter("Reserve", 2)), 2, 2, Control.Idle)
                .Npc("watcher", "orc_warrior", 18, 18, ui ? Control.Idle : Control.Scripted);
            if (ui)
                b = b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 4)), 10, 10, Control.Ui)
                    .Npc("orc", "orc_warrior", 11, 10, Control.Idle)
                    .Tweak("hero", c => { Sturdy(c); WieldMelee(c, ItemID.WeaponLongsword); c.ApplySlowEffect(10, null); })
                    .StartCondition("orc", CombatConditionType.Helpless, -1)
                    .Initiative("hero", "orc", "reserve", "watcher");
            else
                b = b.Pc("sleeper", ActorSource.Stats(() => RulesScenarios.Fighter("Sleeper", 2)), 11, 10, Control.Idle)
                    .Pc("clerk", ActorSource.Stats(() => RulesScenarios.Fighter("Clerk", 2)), 2, 18, Control.Scripted)
                    .Npc("orc", "orc_warrior", 10, 10, Control.Ai)
                    .Tweak("orc", c => { Sturdy(c); c.EnemyUseCoupDeGraceOverride = true; c.ApplySlowEffect(10, null); })
                    .Tweak("clerk", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                    .StartCondition("sleeper", CombatConditionType.Helpless, -1)
                    .Initiative("clerk", "orc", "sleeper", "reserve", "watcher");
            Step Before = Step.Assert("before", ctx =>
            {
                CharacterController c = ctx.Get(attacker);
                Fact(ctx, "slowed", c.Actions.SingleActionOnly);
                Fact(ctx, "offered", ctx.Gm.CanUseCoupDeGraceAttackOption(c));
                return true;
            });
            Step Record(string tag) => Step.Assert(tag, ctx =>
            {
                CharacterController c = ctx.Get(attacker);
                Fact(ctx, tag + ".started", StartedOf(c));
                Fact(ctx, tag + ".std", c.Actions.HasStandardAction);
                return true;
            });
            if (ui)
                b = b.Turn("hero", 1, Before, Step.StartFullRound(StartedFullRoundRules.CoupDeGraceVariant, "orc"), Record("r1"))
                    .Turn("hero", 2, Step.Assert("offered2", ctx => { Fact(ctx, "offered2", ctx.Gm.CanUseCoupDeGraceAttackOption(ctx.Get("hero"))); return true; }),
                        Step.Maneuver(SpecialAttackType.CoupDeGrace, "orc"))
                    .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                    .Expect("Round 2 offers the coup de grace again: a standard action completes the started one", FactIs("offered2", true))
                    .Expect("The start and the coup de grace steps are done", Expect.All(
                        Expect.StepStatus("hero", 1, "StartFullRound(coup-de-grace,orc)", 0, "done"),
                        Expect.StepStatus("hero", 2, "Maneuver(CoupDeGrace", 0, "done")));
            else
                b = b.Turn("clerk", 1, Before, Step.Pass())
                    .Turn("clerk", 2, Record("r1"), Step.Pass())
                    // The watcher acts last in round 2, after the orc's blow (the AI's maneuver log line names no cost).
                    .Turn("watcher", 2, Record("r2"), Step.Pass())
                    .Expect("Round 2: the blow completes the started coup de grace with the orc's one standard action (PHB p.142)",
                        Expect.All(FactIs("r2.started", "none"), FactIs("r2.std", false)));
            return b
                .Expect("The attacker is slowed and is not offered a coup de grace outright (a full-round action, PHB p.153, p.280)", Expect.All(FactIs("slowed", true), FactIs("offered", false)))
                .Expect("Round 1: the coup de grace is started with the standard action (PHB p.142)",
                    Expect.All(FactIs("r1.started", "a coup de grace on " + (ui ? "Orc Warrior" : "Sleeper")), FactIs("r1.std", false)))
                .Expect("No coup de grace in round 1; one, successful, in round 2", v =>
                {
                    List<TraceEvent> m = v.Maneuvers(attacker, SpecialAttackType.CoupDeGrace).Where(e => e.Str("target") == victim).ToList();
                    if (m.Count != 1) return ExpectResult.Fail(m.Count + " coup(s) de grace", m.Select(e => e.Seq).ToArray());
                    return m[0].Round == 2 && m[0].Bool("success") ? ExpectResult.Pass("coup de grace #" + m[0].Seq, m[0].Seq)
                        : ExpectResult.Fail("round " + m[0].Round + ", success " + m[0].Bool("success"), m[0].Seq);
                })
                .Expect(ui ? "One start line in round 1; the blow is paid with a standard action" : "One start line in round 1",
                    ui ? Expect.All(LogLines("starts a coup de grace on", 1), LogLines("completing the coup de grace started last round", 1))
                       : LogLines("starts a coup de grace on", 1))
                .Build();
        }

        /// <summary>
        /// rules/cb-slowed-start-cast(-ui) (SPL-168, CMB-278; PHB p.142, p.174: a 1-round casting started in one round and
        /// completed the next): a slowed wizard 1 with Sleep (1-round casting time) prepared is refused it outright (no
        /// full-round action); round 1 it starts the casting (the slot unspent, the standard action spent), round 2 it casts
        /// Sleep at the goblin, which completes the casting for a standard action and spends the slot. Scripted: the start
        /// entry, then the NPC cast path. Ui: the Start Full-Round button's "Cast Sleep", then the spell menu.
        /// </summary>
        private static ScenarioDef SlowedStartCast(bool ui)
        {
            string id = ui ? "rules/cb-slowed-start-cast-ui" : "rules/cb-slowed-start-cast";
            return Scenario.Define(id, (ui ? "A slowed Ui wizard" : "A slowed Scripted wizard") + " starts Sleep in one round and completes it the next (PHB p.142, p.174; SPL-168)")
                .Tags("rules", "start-full-round", "casting", "combat-basics")
                .Covers("SPL-168", "CMB-278", "PHB p.142", "PHB p.174", "PHB p.280", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("wizard", ActorSource.Stats(() => Wizard(ui ? "Slow Wizard" : "Slow Caster", 1)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("gob", "goblin", 9, 10, Control.Scripted)
                // A second foe far outside the burst keeps the fight going after Sleep, so the round 2 steps run to the end.
                .Npc("far", "goblin", 18, 18, Control.Idle)
                .Tweak("wizard", c => { Sturdy(c); PrepareOnly(c, 1, SpellNames.SLEEP); c.ApplySlowEffect(10, null); })
                .Tweak("gob", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Initiative("wizard", "gob", "far")
                .Turn("wizard", 1,
                    Step.Assert("before", ctx =>
                    {
                        CharacterController c = ctx.Get("wizard");
                        SpellData sleep = SpellDatabase.GetSpell(SpellNames.SLEEP);
                        Fact(ctx, "rule.before", CastActionRules.Refusal(c, sleep, null, CastSource.ForSlot(c.Spellcasting, sleep)) ?? "none");
                        Fact(ctx, "slots.before", ReadySlots(c, SpellNames.SLEEP));
                        return true;
                    }),
                    Step.StartFullRound(StartedFullRoundRules.CastVariant, null, SpellNames.SLEEP),
                    Step.Assert("r1", ctx =>
                    {
                        CharacterController c = ctx.Get("wizard");
                        Fact(ctx, "r1.started", StartedOf(c));
                        Fact(ctx, "r1.slots", ReadySlots(c, SpellNames.SLEEP));
                        Fact(ctx, "r1.std", c.Actions.HasStandardAction);
                        return true;
                    }))
                .Turn("gob", 1, Step.Pass())
                .Turn("wizard", 2,
                    Step.Assert("rule2", ctx =>
                    {
                        CharacterController c = ctx.Get("wizard");
                        SpellData sleep = SpellDatabase.GetSpell(SpellNames.SLEEP);
                        Fact(ctx, "rule.r2", CastActionRules.Refusal(c, sleep, null, CastSource.ForSlot(c.Spellcasting, sleep)) ?? "none");
                        return true;
                    }),
                    Step.Cast(SpellNames.SLEEP, "gob"),
                    Step.Assert("r2", ctx =>
                    {
                        CharacterController c = ctx.Get("wizard");
                        Fact(ctx, "r2.started", StartedOf(c));
                        Fact(ctx, "r2.slots", ReadySlots(c, SpellNames.SLEEP));
                        Fact(ctx, "r2.std", c.Actions.HasStandardAction);
                        return true;
                    }))
                .Turn("gob", 2, Step.Pass())
                .Expect("A slowed wizard is refused Sleep outright (a 1-round casting time is a full-round action, PHB p.174, p.280)",
                    Expect.All(FactIs("rule.before", CastActionRules.RefusalNoFullRoundAction), FactIs("slots.before", 1)))
                .Expect("Round 1: the casting is started with the standard action; the slot is not spent yet (PHB p.142)",
                    Expect.All(FactIs("r1.started", "casting Sleep"), FactIs("r1.slots", 1), FactIs("r1.std", false)))
                .Expect("Round 2: the rule allows Sleep as the completion; the cast spends the slot and the standard action",
                    Expect.All(FactIs("rule.r2", "none"), FactIs("r2.started", "none"), FactIs("r2.slots", 0), FactIs("r2.std", false)))
                .Expect("The cast step is done and one completing line is logged in round 2", v =>
                {
                    List<TraceEvent> l = v.Log("completes the casting of Sleep started last round");
                    return l.Count == 1 && l[0].Round == 2 ? ExpectResult.Pass("completion #" + l[0].Seq, l[0].Seq) : ExpectResult.Fail(l.Count + " completing line(s)");
                })
                .Expect("The cast step is done", Expect.StepStatus("wizard", 2, "Cast", 0, "done"))
                .Build();
        }

        /// <summary>
        /// rules/cb-started-cast-lost-to-damage (SPL-168, CMB-278; PHB p.174, p.70: damage while a casting goes on calls for a
        /// Concentration check, DC 10 + the damage + the spell's level, and a failure loses the spell): a slowed wizard 1
        /// starts Sleep; the adjacent goblin's attack hits (d20 forced 19); the Concentration check (d20 forced 1) fails, so the
        /// started casting is lost and its slot spent.
        /// </summary>
        private static ScenarioDef StartedCastLostToDamage()
        {
            return Scenario.Define("rules/cb-started-cast-lost-to-damage", "A started casting is lost to a failed Concentration check after damage, with its slot (PHB p.174, p.70; SPL-168)")
                .Tags("rules", "start-full-round", "casting", "combat-basics")
                .Covers("SPL-168", "CMB-278", "PHB p.142", "PHB p.174", "PHB p.70")
                .MaxRounds(1)
                .Pc("wizard", ActorSource.Stats(() => Wizard("Hit Wizard", 1)), 5, 10, Control.Scripted)
                .Npc("gob", "goblin", 6, 10, Control.Scripted)
                .Tweak("wizard", c => { Sturdy(c); PrepareOnly(c, 1, SpellNames.SLEEP); c.ApplySlowEffect(10, null); })
                .Tweak("gob", c => { c.Stats.CanMakeAttacksOfOpportunity = false; })
                .RecordDice()
                .Force(20, 10, null, 2) // the two initiative d20s at setup
                .Force(20, 19, null, 1) // the goblin's attack
                .Force(20, 1, "Started casting Concentration", 1)
                .Initiative("wizard", "gob")
                .Turn("wizard", 1, Step.StartFullRound(StartedFullRoundRules.CastVariant, null, SpellNames.SLEEP),
                    Step.Assert("r1", ctx => { Fact(ctx, "r1.slots", ReadySlots(ctx.Get("wizard"), SpellNames.SLEEP)); Fact(ctx, "r1.started", StartedOf(ctx.Get("wizard"))); return true; }))
                .Turn("gob", 1, Step.Attack("wizard"),
                    Step.Assert("after", ctx => { Fact(ctx, "lost.slots", ReadySlots(ctx.Get("wizard"), SpellNames.SLEEP)); Fact(ctx, "lost.started", StartedOf(ctx.Get("wizard"))); return true; }))
                .Expect("Round 1: the casting is started, the slot unspent", Expect.All(FactIs("r1.slots", 1), FactIs("r1.started", "casting Sleep")))
                .Expect("The goblin hits the wizard", v =>
                {
                    List<TraceEvent> a = v.Attacks("gob", "wizard", false, 1);
                    return a.Count == 1 && a[0].Bool("hit") ? ExpectResult.Pass("hit #" + a[0].Seq, a[0].Seq) : ExpectResult.Fail(a.Count + " attack(s)");
                })
                .Expect("One Concentration roll for the started casting", v =>
                {
                    List<TraceEvent> d = v.Of("dice").Where(e => e.Str("ctx") == "Started casting Concentration").ToList();
                    return d.Count == 1 ? ExpectResult.Pass("d20 = " + d[0].Int("value"), d[0].Seq) : ExpectResult.Fail(d.Count + " roll(s)");
                })
                .Expect("The started casting is lost and its slot spent (PHB p.174)", Expect.All(FactIs("lost.started", "none"), FactIs("lost.slots", 0),
                    LogLines("started casting of Sleep is lost", 1)))
                .Build();
        }
        // -- Step 22b: awareness at the battle start (CMB-028; R8, R9, D6-D8) --

        /// <summary>The awareness d20 context fragment (both EncounterAwareness contexts contain it).</summary>
        private const string AwarenessDice = "at the battle start (awareness)";

        /// <summary>Records each named actor's battle-start awareness ("aware.key"), the result's source and its SomeAware.</summary>
        private static Step AwarenessFacts(params string[] keys) => Step.Assert("awareness", ctx =>
        {
            EncounterAwarenessResult r = ctx.Gm.BattleStartAwareness;
            Fact(ctx, "source", r != null ? r.Source.ToString() : "none");
            Fact(ctx, "some", r != null && r.SomeAware);
            foreach (string k in keys)
                Fact(ctx, "aware." + k, r != null && r.IsAware(ctx.Get(k)));
            return true;
        });

        /// <summary>
        /// rules/cb-awareness-goblins-unheard(-ui) (CMB-028; R8, R9, D7; PHB p.78-79, MM p.133): three goblins (Move Silently
        /// +5) approach a party of two Human fighters (Listen +0) quietly; every awareness d20 is forced to 10. Each goblin's
        /// Move Silently is 15, so the nearest one, 45 ft away, needs Listen 19 (15 + 4): both fighters, at Listen 10, hear
        /// no one and are unaware. The goblins (Listen +2, 12) hear the fighters in their kit armor (scale mail and a heavy
        /// shield, -6: Move Silently 10 + 1 - 6 = 5, DC 9): aware. One log line per creature; the step changes no turn.
        /// AI: Scripted fighters (the NPC path); Ui: the first fighter is a Ui PC.
        /// </summary>
        private static ScenarioDef AwarenessGoblinsUnheard(bool ui)
        {
            string id = ui ? "rules/cb-awareness-goblins-unheard-ui" : "rules/cb-awareness-goblins-unheard";
            return Scenario.Define(id, "Quiet goblins are not heard by a party of fighters at the battle start, and hear them (PHB p.78-79; CMB-028)")
                .Tags("rules", "awareness", "skills", "combat-basics")
                .Covers("CMB-028", "combat basics step 22b", "PHB p.78", "PHB p.79", "MM p.133", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Awareness(AwarenessMode.Rule)
                .Pc("fighter", ActorSource.Stats(() => RulesScenarios.Fighter("Fighter", 2)), 3, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("scout", ActorSource.Stats(() => RulesScenarios.Fighter("Scout", 2)), 3, 12, Control.Idle)
                .Npc("g1", "goblin", 12, 10, Control.Idle)
                .Npc("g2", "goblin", 12, 12, Control.Idle)
                .Npc("g3", "goblin", 13, 11, Control.Idle)
                .Tweak("fighter", Sturdy)
                .Tweak("scout", Sturdy)
                .Force(20, 10, AwarenessDice, -1)
                .Initiative("fighter", "scout", "g1", "g2", "g3")
                .Turn("fighter", 1, AwarenessFacts("fighter", "scout", "g1", "g2", "g3"),
                    Step.Assert("skills", ctx =>
                    {
                        Fact(ctx, "goblinMS", ctx.Get("g1").Stats.GetSkillBonus("Move Silently"));
                        Fact(ctx, "fighterListen", ctx.Get("fighter").Stats.GetSkillBonus("Listen"));
                        Fact(ctx, "fighterMS", ctx.Get("fighter").Stats.GetSkillBonus("Move Silently"));
                        return true;
                    }))
                .Expect("The rule decided (awareness=rule), and some but not all are aware", Expect.All(FactIs("source", "Rule"), FactIs("some", true)))
                .Expect("Setup: the goblin's Move Silently is +5 (MM p.133), the fighter's Listen +0 and Move Silently -5 in kit armor",
                    Expect.All(FactIs("goblinMS", 5), FactIs("fighterListen", 0), FactIs("fighterMS", -5)))
                .Expect("Neither fighter hears a goblin: Listen 10 against Move Silently 15 + 4 at best (45 ft; PHB p.78)", Expect.All(
                    FactIs("aware.fighter", false), FactIs("aware.scout", false),
                    LogLines(@"Awareness: Fighter hears no one: Listen 10; the easiest to hear, Goblin[^,]*, needed Move Silently 15 \+ 4 \(45 ft\)\.", 1),
                    LogLines(@"Awareness: Scout hears no one: Listen 10;", 1)))
                .Expect("Every goblin hears the armored fighters (Listen 12 against Move Silently 5 + 4 or more)", Expect.All(
                    FactIs("aware.g1", true), FactIs("aware.g2", true), FactIs("aware.g3", true),
                    LogLines(@"Awareness: Goblin[^:]* hears (Fighter|Scout)( \(and 1 more\))?: Listen 12 against Move Silently 5 \+ \d \(\d+ ft\)\.", 3)))
                .Expect("One awareness line per creature, none for anything else", LogLines(@"^Awareness: ", 5))
                .Expect("The Move Silently and Listen d20s are the awareness rolls, all forced to 10",
                    v => v.Of("dice").Count(e => (e.Str("ctx") ?? "").Contains(AwarenessDice)) == 10
                        ? ExpectResult.Pass("10 awareness d20s")
                        : ExpectResult.Fail(v.Of("dice").Count(e => (e.Str("ctx") ?? "").Contains(AwarenessDice)) + " awareness d20s, expected 10 (5 Move Silently, 5 Listen)"))
                .RecordDice()
                .Build();
        }

        /// <summary>
        /// rules/cb-awareness-plate-party-heard(-ui) (CMB-028; R8, R9; PHB p.78-79, p.123, MM p.199): an ogre (Listen +2;
        /// Large, 45 ft from both PCs' spaces) listens for a Human fighter in full plate with no shield (Move Silently 10 + 1
        /// - 6 = 5) and a Human rogue with no armor (Move Silently 10 + 3 = 13); every awareness d20 is forced to 10. The
        /// ogre's Listen 12 meets the plate wearer's DC 9 (5 + 4) and misses the rogue's 17 (13 + 4): it is aware, its line
        /// names the fighter and counts no other. AI: Scripted PCs; Ui: the fighter is a Ui PC.
        /// </summary>
        private static ScenarioDef AwarenessPlatePartyHeard(bool ui)
        {
            string id = ui ? "rules/cb-awareness-plate-party-heard-ui" : "rules/cb-awareness-plate-party-heard";
            return Scenario.Define(id, "An ogre hears the fighter in full plate, not the unarmored rogue, at the battle start (PHB p.78-79, p.123; CMB-028)")
                .Tags("rules", "awareness", "skills", "combat-basics")
                .Covers("CMB-028", "combat basics step 22b", "PHB p.78", "PHB p.79", "PHB p.123", "MM p.199", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Awareness(AwarenessMode.Rule)
                .Pc("plate", ActorSource.Stats(() => RulesScenarios.Fighter("Plate Fighter", 2)), 3, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("rogue", ActorSource.Stats(() => Rogue("Quiet Rogue", 3)), 3, 12, Control.Idle)
                .Npc("ogre", "ogre", 12, 10, Control.Idle)
                .Tweak("plate", c =>
                {
                    Ready(c);
                    global::Inventory inv = Inv(c);
                    if (inv != null)
                    {
                        inv.ArmorRobeSlot = ItemDatabase.CloneItem(ItemID.ArmorPlate);
                        inv.RecalculateStats();
                    }
                })
                .Tweak("rogue", c => { RulesScenarios.StripArmor(c); Sturdy(c); })
                .Force(20, 10, AwarenessDice, -1)
                .Initiative("plate", "rogue", "ogre")
                .Turn("plate", 1, AwarenessFacts("plate", "rogue", "ogre"),
                    Step.Assert("skills", ctx =>
                    {
                        Fact(ctx, "plateMS", ctx.Get("plate").Stats.GetSkillBonus("Move Silently"));
                        Fact(ctx, "rogueMS", ctx.Get("rogue").Stats.GetSkillBonus("Move Silently"));
                        Fact(ctx, "ogreListen", ctx.Get("ogre").Stats.GetSkillBonus("Listen"));
                        Fact(ctx, "ogreHeard", ctx.Gm.BattleStartAwareness?.EntryOf(ctx.Get("ogre"))?.HeardCount ?? -1);
                        return true;
                    }))
                .Expect("Setup: Move Silently +1 - 6 in full plate (PHB p.123) and +3 unarmored; the ogre's Listen +2 (MM p.199)",
                    Expect.All(FactIs("plateMS", -5), FactIs("rogueMS", 3), FactIs("ogreListen", 2)))
                .Expect("The ogre hears the plate wearer and only it: Listen 12 against Move Silently 5 + 4 (45 ft; PHB p.78)", Expect.All(
                    FactIs("aware.ogre", true), FactIs("ogreHeard", 1),
                    LogLines(@"Awareness: Ogre[^:]* hears Plate Fighter: Listen 12 against Move Silently 5 \+ 4 \(45 ft\)\.", 1)))
                .Expect("One awareness line per creature", LogLines(@"^Awareness: ", 3))
                .RecordDice()
                .Build();
        }

        /// <summary>
        /// rules/cb-awareness-deafened(-ui) (CMB-028; R8, D7; PHB p.78, p.307): a deafened Human fighter and a hearing one face
        /// a human commoner zombie (mindless: it does not move quietly, DC 0 plus the distance, and makes no Move Silently
        /// check); every awareness d20 is forced to 20. The deafened fighter fails every Listen check (no Listen d20 is
        /// rolled for it); the other hears the zombie ("not moving quietly") and is aware, and since step 22d it warns the
        /// deafened fighter, who is aware too (no sense condition bars a warning; the owner's decision of 2026-12-21,
        /// delegated reading). AI: Scripted fighters; Ui: the deafened fighter is a Ui PC.
        /// </summary>
        private static ScenarioDef AwarenessDeafened(bool ui)
        {
            string id = ui ? "rules/cb-awareness-deafened-ui" : "rules/cb-awareness-deafened";
            return Scenario.Define(id, "A deafened fighter hears no one at the battle start, even a shambling zombie its ally hears (PHB p.78, p.307; CMB-028)")
                .Tags("rules", "awareness", "conditions", "combat-basics")
                .Covers("CMB-028", "combat basics step 22b", "PHB p.78", "PHB p.307", "MM p.266", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Awareness(AwarenessMode.Rule)
                .Pc("deaf", ActorSource.Stats(() => RulesScenarios.Fighter("Deaf Fighter", 2)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => RulesScenarios.Fighter("Ally Fighter", 2)), 5, 12, Control.Idle)
                .Npc("zombie", "zombie_human_commoner", 8, 10, Control.Idle)
                .Tweak("deaf", Sturdy)
                .Tweak("ally", Sturdy)
                .StartCondition("deaf", CombatConditionType.Deafened, -1)
                .Force(20, 20, AwarenessDice, -1)
                .Initiative("deaf", "ally", "zombie")
                .Turn("deaf", 1, AwarenessFacts("deaf", "ally", "zombie"), AwarenessReasons("deaf"),
                    Step.Assert("zombie", ctx => { Fact(ctx, "zombieQuiet", EncounterAwareness.MovesQuietly(ctx.Get("zombie"))); return true; }))
                .Expect("The zombie is mindless and does not move quietly (D7)", FactIs("zombieQuiet", false))
                .Expect("The deafened fighter hears no one itself (PHB p.307), and its ally warns it (step 22d)", Expect.All(FactIs("aware.deaf", true),
                    FactIs("reason.deaf", "Warned"), FactIs("own.deaf", "Deafened"),
                    LogLines(@"Awareness: Deaf Fighter is deafened and hears no one; warned by its ally Ally Fighter, it is aware\.", 1)))
                .Expect("The other fighter hears the zombie, which is not moving quietly (DC 0 plus the distance; PHB p.78)", Expect.All(FactIs("aware.ally", true),
                    LogLines(@"Awareness: Ally Fighter hears [^:]+: Listen 20 against DC 0 \+ \d \(\d+ ft\), not moving quietly\.", 1)))
                .Expect("No Listen d20 for the deafened fighter, none of Move Silently for the zombie: 2 Move Silently and 2 Listen",
                    v => v.Of("dice").Count(e => (e.Str("ctx") ?? "").Contains(AwarenessDice)) == 4
                        ? ExpectResult.Pass("4 awareness d20s")
                        : ExpectResult.Fail(v.Of("dice").Count(e => (e.Str("ctx") ?? "").Contains(AwarenessDice)) + " awareness d20s, expected 4"))
                .RecordDice()
                .Build();
        }

        /// <summary>
        /// rules/cb-awareness-scripted-list (combat basics step 22b; the harness seam): .AwareOnly("ogre") makes only the ogre
        /// aware, with no dice and no awareness line (ScenarioHooks.AwarenessOverride answers the list). Harness only: no rule
        /// is under test, so it has no Ui twin.
        /// </summary>
        private static ScenarioDef AwarenessScriptedList()
        {
            return Scenario.Define("rules/cb-awareness-scripted-list", "A scripted aware list sets the battle-start awareness with no dice and no log line (combat basics step 22b)")
                .Tags("rules", "awareness", "harness", "combat-basics")
                .Covers("CMB-028", "combat basics step 22b")
                .MaxRounds(1)
                .AwareOnly("ogre")
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 3, 10, Control.Scripted)
                .Npc("ogre", "ogre", 12, 10, Control.Idle)
                .Tweak("hero", Sturdy)
                .Initiative("hero", "ogre")
                .Turn("hero", 1, AwarenessFacts("hero", "ogre"))
                .Expect("Only the listed ogre is aware; the result is scripted",
                    Expect.All(FactIs("source", "Scripted"), FactIs("aware.ogre", true), FactIs("aware.hero", false), FactIs("some", true)))
                .Expect("No awareness line", LogLines(@"^Awareness: ", 0))
                .Expect("No awareness d20", v => v.Of("dice").Any(e => (e.Str("ctx") ?? "").Contains(AwarenessDice))
                    ? ExpectResult.Fail("an awareness d20 was rolled") : ExpectResult.Pass("no awareness d20"))
                .RecordDice()
                .Build();
        }

        /// <summary>Counts the awareness d20s of a run (both EncounterAwareness contexts).</summary>
        private static Func<TraceView, ExpectResult> AwarenessDiceCount(int expected, string what) => v =>
        {
            int n = v.Of("dice").Count(e => (e.Str("ctx") ?? "").Contains(AwarenessDice));
            return n == expected ? ExpectResult.Pass(n + " awareness d20s") : ExpectResult.Fail(n + " awareness d20s, expected " + expected + " (" + what + ")");
        };

        /// <summary>
        /// rules/cb-awareness-negative-move-silently(-ui) (CMB-028; R8, R9; PHB p.64, p.78-79, MM p.133): a Human fighter in
        /// kit armor (Move Silently -5) and a goblin (Move Silently +5, Listen +2) 45 ft apart; every awareness d20 is forced
        /// to 1. The fighter's Move Silently is -4, a real result that replaces the DC: the goblin's Listen 3 meets -4 + 4 = 0
        /// and it hears the fighter (a dropped negative result would leave DC 0 + 4 and the line "not moving quietly"). The
        /// fighter's Listen 1 misses the goblin's 6 + 4. AI: a Scripted fighter; Ui: the fighter is a Ui PC.
        /// </summary>
        private static ScenarioDef AwarenessNegativeMoveSilently(bool ui)
        {
            string id = ui ? "rules/cb-awareness-negative-move-silently-ui" : "rules/cb-awareness-negative-move-silently";
            return Scenario.Define(id, "A negative Move Silently result is a real DC at the battle start: a goblin hears a clumsy fighter (PHB p.64, p.78-79; CMB-028)")
                .Tags("rules", "awareness", "skills", "combat-basics")
                .Covers("CMB-028", "combat basics step 22b", "PHB p.64", "PHB p.78", "PHB p.79", "MM p.133", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Awareness(AwarenessMode.Rule)
                .Pc("fighter", ActorSource.Stats(() => RulesScenarios.Fighter("Fighter", 2)), 3, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("gob", "goblin", 12, 10, Control.Idle)
                .Tweak("fighter", Sturdy)
                .Force(20, 1, AwarenessDice, -1)
                .Initiative("fighter", "gob")
                .Turn("fighter", 1, AwarenessFacts("fighter", "gob"),
                    Step.Assert("skills", ctx => { Fact(ctx, "fighterMS", ctx.Get("fighter").Stats.GetSkillBonus("Move Silently")); return true; }))
                .Expect("Setup: the fighter's Move Silently is -5 in kit armor", FactIs("fighterMS", -5))
                .Expect("The goblin hears the fighter: Listen 3 against Move Silently -4 + 4 (45 ft; the tie hears, PHB p.64)", Expect.All(
                    FactIs("aware.gob", true),
                    LogLines(@"Awareness: Goblin[^:]* hears Fighter: Listen 3 against Move Silently -4 \+ 4 \(45 ft\)\.", 1)))
                .Expect("The fighter does not hear the goblin: Listen 1 against Move Silently 6 + 4", Expect.All(
                    FactIs("aware.fighter", false),
                    LogLines(@"Awareness: Fighter hears no one: Listen 1; the easiest to hear, Goblin[^,]*, needed Move Silently 6 \+ 4 \(45 ft\)\.", 1)))
                .Expect("No line calls the fighter 'not moving quietly'", LogLines("not moving quietly", 0))
                .Expect("2 Move Silently and 2 Listen d20s", AwarenessDiceCount(4, "2 Move Silently, 2 Listen"))
                .RecordDice()
                .Build();
        }

        /// <summary>
        /// rules/cb-awareness-incorporeal-unheard(-ui) (CMB-028; D7; MM p.311, MM p.221): two Human fighters face a shadow
        /// (incorporeal, Int 6) 15 ft away; every awareness d20 is forced to 20. An incorporeal creature that does not wish
        /// to be heard moves silently and cannot be heard (MM p.311): the shadow makes no Move Silently check, and neither
        /// fighter rolls Listen (no opponent can be heard), so both are unaware. The shadow's Listen 22 hears the fighters
        /// in kit armor (Move Silently 15 + 1): it is aware. AI: Scripted fighters; Ui: the first fighter is a Ui PC.
        /// </summary>
        private static ScenarioDef AwarenessIncorporealUnheard(bool ui)
        {
            string id = ui ? "rules/cb-awareness-incorporeal-unheard-ui" : "rules/cb-awareness-incorporeal-unheard";
            return Scenario.Define(id, "An incorporeal shadow cannot be heard at the battle start, and hears the fighters (MM p.311; CMB-028)")
                .Tags("rules", "awareness", "incorporeal", "combat-basics")
                .Covers("CMB-028", "combat basics step 22b", "MM p.311", "MM p.221", "PHB p.78", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Awareness(AwarenessMode.Rule)
                .Pc("fighter", ActorSource.Stats(() => RulesScenarios.Fighter("Fighter", 2)), 3, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("scout", ActorSource.Stats(() => RulesScenarios.Fighter("Scout", 2)), 3, 12, Control.Idle)
                .Npc("shadow", "shadow", 6, 10, Control.Idle)
                .Tweak("fighter", Sturdy)
                .Tweak("scout", Sturdy)
                .Force(20, 20, AwarenessDice, -1)
                .Initiative("fighter", "scout", "shadow")
                .Turn("fighter", 1, AwarenessFacts("fighter", "scout", "shadow"),
                    Step.Assert("shadow", ctx =>
                    {
                        Fact(ctx, "incorporeal", ctx.Get("shadow").IsIncorporeal);
                        Fact(ctx, "quiet", EncounterAwareness.MovesQuietly(ctx.Get("shadow")));
                        return true;
                    }))
                .Expect("Setup: the shadow is incorporeal and has an Intelligence score (it moves quietly, D7)",
                    Expect.All(FactIs("incorporeal", true), FactIs("quiet", true)))
                .Expect("Neither fighter can hear the shadow (MM p.311)", Expect.All(
                    FactIs("aware.fighter", false), FactIs("aware.scout", false),
                    LogLines(@"Awareness: (Fighter|Scout) hears no one: every opponent is incorporeal\.", 2)))
                .Expect("The shadow hears the fighters", Expect.All(FactIs("aware.shadow", true),
                    LogLines(@"Awareness: Shadow[^:]* hears (Fighter|Scout)( \(and 1 more\))?: Listen \d+ against Move Silently 15 \+ \d \(\d+ ft\)\.", 1)))
                .Expect("No Move Silently for the shadow, no Listen for the fighters: 2 Move Silently and 1 Listen",
                    AwarenessDiceCount(3, "the fighters' 2 Move Silently, the shadow's 1 Listen"))
                .RecordDice()
                .Build();
        }

        // -- Step 22d: awareness shared within a side (CMB-028; the owner's answer of 2026-12-21; DMG p.22-23, PHB p.137) --

        /// <summary>Records each named actor's awareness reason ("reason.key") and its own hearing's reason ("own.key").</summary>
        private static Step AwarenessReasons(params string[] keys) => Step.Assert("awareness reasons", ctx =>
        {
            EncounterAwarenessResult r = ctx.Gm.BattleStartAwareness;
            foreach (string k in keys)
            {
                AwarenessEntry e = r?.EntryOf(ctx.Get(k));
                Fact(ctx, "reason." + k, e != null ? e.Reason.ToString() : "none");
                Fact(ctx, "own." + k, e != null ? e.OwnReason.ToString() : "none");
            }
            return true;
        });

        /// <summary>The Move Silently awareness d20s all 10; then the Listen d20s in combatant order (PCs, then NPCs).</summary>
        private static ScenarioBuilder ListenDice(ScenarioBuilder b, params int[] listen)
        {
            b = b.Force(20, 10, EncounterAwareness.MoveSilentlyDiceContext, -1);
            for (int i = 0; i < listen.Length; i++)
                b = b.Force(20, listen[i], EncounterAwareness.ListenDiceContext, i == listen.Length - 1 ? -1 : 1);
            return b;
        }

        /// <summary>
        /// Two Human fighters in kit armor (Move Silently -5, Listen +0) at (3,10) and (3,12) and two goblins (Move Silently
        /// +5, Listen +2) at (12,10) and (12,12): 45 ft along each row. The Move Silently d20s are 10: a goblin needs Listen 9
        /// (5 + 4) to hear the nearest fighter, a fighter 19 (15 + 4) to hear the nearest goblin.
        /// </summary>
        private static ScenarioBuilder SharedParty(string id, string title, bool ui)
            => Scenario.Define(id, title)
                .Tags("rules", "awareness", "surprise", "combat-basics")
                .Covers("CMB-028", "combat basics step 22d", "DMG p.22", "DMG p.23", "PHB p.137", "PHB p.78", "MM p.133", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Awareness(AwarenessMode.Rule)
                .Pc("ear", ActorSource.Stats(() => RulesScenarios.Fighter("Ear Fighter", 2)), 3, 10, ui ? Control.Ui : Control.Scripted)
                .Pc("mate", ActorSource.Stats(() => RulesScenarios.Fighter("Mate Fighter", 2)), 3, 12, Control.Idle)
                .Tweak("ear", Sturdy)
                .Tweak("mate", Sturdy)
                .RecordDice();

        /// <summary>
        /// rules/cb-awareness-shared-one-hearer(-ui) (CMB-028, step 22d; the owner's decision of 2026-12-21; DMG p.22-23,
        /// PHB p.137): Listen d20s 20 for the first fighter, 10 for its mate, 1 for both goblins. The first fighter hears a
        /// goblin (20 against 15 + 4); its mate hears no one (10) but is warned and aware; the goblins hear no one (3
        /// against 5 + 4) and the warning, a silent signal, calls for no check: they stay unaware. So the party is aware and
        /// the goblins are not: a surprise round in which both fighters act (under step 22c's per-creature rule only the
        /// first would have). 8 awareness d20s (4 Move Silently, 4 Listen), none for the warning. AI: a Scripted fighter;
        /// Ui: the first fighter is a Ui PC.
        /// </summary>
        private static ScenarioDef AwarenessSharedOneHearer(bool ui)
        {
            string id = ui ? "rules/cb-awareness-shared-one-hearer-ui" : "rules/cb-awareness-shared-one-hearer";
            ScenarioBuilder b = SharedParty(id, "One fighter hears the goblins and warns its mate: the party acts in the surprise round (DMG p.22-23; CMB-028)", ui)
                .Npc("g1", "goblin", 12, 10, Control.Idle)
                .Npc("g2", "goblin", 12, 12, Control.Idle)
                .Tweak("g1", Sturdy)
                .Tweak("g2", Sturdy);
            return ListenDice(b, 20, 10, 1)
                .Initiative("ear", "mate", "g1", "g2")
                .Turn("ear", 0, AwarenessFacts("ear", "mate", "g1", "g2"), AwarenessReasons("ear", "mate", "g1", "g2"), Step.EndTurn())
                .Expect("The checks pass", Expect.AssertsPass())
                .Expect("The first fighter hears a goblin itself: Listen 20 against Move Silently 15 + 4 (45 ft)", Expect.All(
                    FactIs("aware.ear", true), FactIs("reason.ear", "Heard"),
                    LogLines(@"Awareness: Ear Fighter hears Goblin[^:]*: Listen 20 against Move Silently 15 \+ 4 \(45 ft\)\.", 1)))
                .Expect("Its mate hears no one but is warned by it and is aware (2026-12-21)", Expect.All(
                    FactIs("aware.mate", true), FactIs("reason.mate", "Warned"), FactIs("own.mate", "Unheard"),
                    LogLines(@"Awareness: Mate Fighter hears no one: Listen 10; .*; warned by its ally Ear Fighter, it is aware\.", 1)))
                .Expect("Neither goblin hears a fighter or the warning: both unaware", Expect.All(
                    FactIs("aware.g1", false), FactIs("aware.g2", false), FactIs("reason.g1", "Unheard"), FactIs("reason.g2", "Unheard")))
                .Expect("A surprise round in which both fighters act and neither goblin does", Expect.All(SurpriseRoundRan(), SurpriseTurns("ear", "mate")))
                .Expect("No dice for the warning: 4 Move Silently and 4 Listen d20s", AwarenessDiceCount(8, "4 Move Silently, 4 Listen"))
                .Build();
        }

        /// <summary>
        /// rules/cb-awareness-shared-both-sides-no-surprise(-ui) (CMB-028, step 22d; PHB p.137): Listen d20s 20 and 10 for the
        /// fighters, 10 and 1 for the goblins. The first fighter and the first goblin each hear the other side (20 against
        /// 15 + 4; 12 against 5 + 4); the second fighter and the second goblin hear no one and are warned by their own side.
        /// Everyone is aware, so there is no surprise round (PHB p.137; step 22c's per-creature rule would have run one).
        /// AI: a Scripted fighter; Ui: the first fighter is a Ui PC.
        /// </summary>
        private static ScenarioDef AwarenessSharedBothSidesNoSurprise(bool ui)
        {
            string id = ui ? "rules/cb-awareness-shared-both-sides-no-surprise-ui" : "rules/cb-awareness-shared-both-sides-no-surprise";
            ScenarioBuilder b = SharedParty(id, "A hearer on each side warns its own: everyone is aware and no surprise round runs (PHB p.137; CMB-028)", ui)
                .Npc("g1", "goblin", 12, 10, Control.Idle)
                .Npc("g2", "goblin", 12, 12, Control.Idle)
                .Tweak("g1", Sturdy)
                .Tweak("g2", Sturdy);
            return ListenDice(b, 20, 10, 10, 1)
                .Initiative("ear", "mate", "g1", "g2")
                .Turn("ear", 1, AwarenessFacts("ear", "mate", "g1", "g2"), AwarenessReasons("ear", "mate", "g1", "g2"),
                    Step.Assert("round 1 is the first round", ctx => !ctx.Gm.IsSurpriseRound && ctx.Gm.CurrentRound == 1), Step.EndTurn())
                .Expect("The checks pass", Expect.AssertsPass())
                .Expect("A hearer on each side, each warning its own side's other creature", Expect.All(
                    FactIs("reason.ear", "Heard"), FactIs("reason.g1", "Heard"),
                    FactIs("reason.mate", "Warned"), FactIs("reason.g2", "Warned"),
                    LogLines(@"warned by its ally Ear Fighter, it is aware\.", 1), LogLines(@"warned by its ally Goblin[^,]*, it is aware\.", 1)))
                .Expect("Everyone is aware: not the surprise case", Expect.All(FactIs("some", false),
                    FactIs("aware.ear", true), FactIs("aware.mate", true), FactIs("aware.g1", true), FactIs("aware.g2", true)))
                .Expect("No surprise round: no surprise event, no line, no round 0 turn", Expect.All(
                    Expect.None("surprise", null), LogLines(@"Surprise round: ", 0), Expect.None("turn_start", e => e.Round == 0)))
                .Expect("All four act in round 1", Expect.Count("turn_start", e => e.Round == 1, 4, 4))
                .Build();
        }

        /// <summary>
        /// rules/cb-awareness-shared-unconscious-ally(-ui) (CMB-028, step 22d; DMG p.301): the first fighter hears the goblin
        /// (Listen 20 against 15 + 4) and its mate is unconscious; the goblin's Listen 1 hears no one. An unconscious ally
        /// cannot be warned (delegated reading, 2026-12-21): it stays unaware, with step 22b's line and no warning. The
        /// fighter alone acts in the surprise round; the unconscious mate has no turn in it. 4 awareness d20s (the
        /// unconscious mate makes neither check). AI: a Scripted fighter; Ui: the first fighter is a Ui PC.
        /// </summary>
        private static ScenarioDef AwarenessSharedUnconsciousAlly(bool ui)
        {
            string id = ui ? "rules/cb-awareness-shared-unconscious-ally-ui" : "rules/cb-awareness-shared-unconscious-ally";
            ScenarioBuilder b = SharedParty(id, "An unconscious ally cannot be warned and stays unaware at the battle start (DMG p.301; CMB-028)", ui)
                .Npc("g1", "goblin", 12, 10, Control.Idle)
                .Tweak("g1", Sturdy)
                .StartCondition("mate", CombatConditionType.Unconscious, -1);
            return ListenDice(b, 20, 1)
                .Initiative("ear", "mate", "g1")
                .Turn("ear", 0, AwarenessFacts("ear", "mate", "g1"), AwarenessReasons("ear", "mate", "g1"), Step.EndTurn())
                .Expect("The checks pass", Expect.AssertsPass())
                .Expect("The fighter hears the goblin itself", Expect.All(FactIs("aware.ear", true), FactIs("reason.ear", "Heard")))
                .Expect("The unconscious mate is not warned: unaware, with its own line only", Expect.All(
                    FactIs("aware.mate", false), FactIs("reason.mate", "Unconscious"),
                    LogLines(@"Awareness: Mate Fighter is unconscious and hears no one\.", 1), LogLines(@"warned by its ally", 0)))
                .Expect("The goblin hears no one", Expect.All(FactIs("aware.g1", false), FactIs("reason.g1", "Unheard")))
                .Expect("A surprise round in which only the fighter acts", Expect.All(SurpriseRoundRan(), SurpriseTurns("ear")))
                .Expect("2 Move Silently and 2 Listen d20s", AwarenessDiceCount(4, "2 Move Silently, 2 Listen"))
                .Build();
        }

        // -- Step 22c: the surprise round (CMB-028; R7; PHB p.137-138) --

        private static bool FlatFooted(CharacterController c) => c != null && c.HasConditionDirect(CombatConditionType.FlatFooted);

        /// <summary>Records each named actor's flat-footed state as "ff.tag.key".</summary>
        private static Step FlatFootedFacts(string tag, params string[] keys) => Step.Assert("flat-footed " + tag, ctx =>
        {
            foreach (string k in keys)
                Fact(ctx, "ff." + tag + "." + k, FlatFooted(ctx.Get(k)));
            return true;
        });

        /// <summary>Exactly the named actors start turns in the surprise round (round 0), each once.</summary>
        private static Func<TraceView, ExpectResult> SurpriseTurns(params string[] keys) => v =>
        {
            List<string> got = v.Of("turn_start").Where(e => e.Round == 0).Select(e => e.Str("actor")).ToList();
            bool ok = got.Count == keys.Length && keys.All(k => got.Count(g => g == k) == 1);
            return ok ? ExpectResult.Pass("surprise-round turns: " + string.Join(", ", got))
                : ExpectResult.Fail("surprise-round turns: " + (got.Count == 0 ? "none" : string.Join(", ", got)) + ", expected " + string.Join(", ", keys));
        };

        /// <summary>One "surprise" trace event and one "Surprise round:" log line.</summary>
        private static Func<TraceView, ExpectResult> SurpriseRoundRan() => Expect.All(
            Expect.Count("surprise", null, 1, 1),
            Expect.Count("round", e => e.Int("n", -1) == 0, 1, 1),
            LogLines(@"Surprise round: .* acts?, each with one move or standard action \(PHB p\.137-138\); .* (is|are) surprised", 1));

        /// <summary>The econ of <paramref name="actor"/>'s turn end in <paramref name="round"/>: single-action limit, standard spent, no full-round.</summary>
        private static Func<TraceView, ExpectResult> SingleActionTurnEnd(string actor, int round) => v =>
        {
            TraceEvent te = v.Of("turn_end").FirstOrDefault(e => e.Str("actor") == actor && e.Round == round);
            if (te == null || !(te.Get("econ") is JsonObj econ))
                return ExpectResult.Fail("no turn end of " + actor + " in round " + round);
            bool single = econ.Get("single") is bool s && s;
            bool full = econ.Get("full") is bool fu && fu;
            return single && !full ? ExpectResult.Pass("single action, no full-round", te.Seq) : ExpectResult.Fail("single " + single + ", full " + full, te.Seq);
        };

        private static string SurpriseId(string name, bool ui) => "rules/cb-" + name + (ui ? "-ui" : string.Empty);

        private static ScenarioBuilder Surprise(string id, string title, params string[] covers)
            => Scenario.Define(id, title)
                .Tags("rules", "awareness", "surprise", "combat-basics")
                .Covers(new[] { "CMB-028", "combat basics step 22c", "PHB p.137", "PHB p.138", "PC_NPC_PARITY" }.Concat(covers).ToArray());

        /// <summary>
        /// rules/cb-surprise-aware-act-single-action(-ui) (CMB-028; R7; PHB p.137-138): only the aware act in the surprise
        /// round, each with one move or standard action. AI: an aware AI-run orc warrior four squares from an unaware idle
        /// fighter takes its surprise-round turn on the AI's own pick (batch 14's scorer inside the legal set): the turn
        /// ends under the single-action limit with no full-round action, and it makes at most one attack; the fighter has
        /// no turn in the surprise round. Ui: an aware Ui fighter next to an unaware goblin is limited to one action (no
        /// full attack) and attacks once, after which no move is left; in round 1 it has its full round again. Both: one
        /// surprise event and log line, round 0 before round 1.
        /// </summary>
        private static ScenarioDef SurpriseAwareActSingleAction(bool ui)
        {
            ScenarioBuilder b = Surprise(SurpriseId("surprise-aware-act-single-action", ui),
                "Only the aware act in the surprise round, each with one move or standard action (PHB p.137-138; CMB-028)")
                .MaxRounds(1);
            if (!ui)
            {
                return b.AwareOnly("orc")
                    .Npc("orc", "orc_warrior", 14, 10, Control.Ai)
                    .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, Control.Idle)
                    .Tweak("orc", Sturdy)
                    .Tweak("hero", Ready)
                    .Initiative("orc", "hero")
                    .Expect("The orc's turns are AI turns", Expect.Controller("orc", "ai"))
                    .Expect("A surprise round runs first (round 0)", SurpriseRoundRan())
                    .Expect("Only the aware orc has a surprise-round turn (PHB p.137)", SurpriseTurns("orc"))
                    .Expect("The orc's surprise turn is one action: the single-action limit, no full-round action (PHB p.138)", SingleActionTurnEnd("orc", 0))
                    .Expect("At most one attack by the orc in the surprise round", v =>
                    {
                        int n = v.Attacks("orc", "hero", false, 0).Count;
                        return n <= 1 ? ExpectResult.Pass(n + " attack(s)") : ExpectResult.Fail(n + " attacks");
                    })
                    .Expect("Both act in round 1", Expect.Count("turn_start", e => e.Round == 1, 2, 2))
                    .Build();
            }
            return b.AwareOnly("hero")
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 4)), 10, 10, Control.Ui)
                .Npc("gob", "goblin", 11, 10, Control.Idle)
                .Tweak("hero", Ready)
                .Tweak("gob", Sturdy)
                .Initiative("hero", "gob")
                .Turn("hero", ScenarioBuilder.SurpriseRound,
                    Step.Assert("one action only in the surprise round: no full-round action", ctx =>
                        ctx.Gm.IsSurpriseRound && ctx.Get("hero").Actions.SingleActionOnly && !ctx.Get("hero").Actions.HasFullRoundAction
                        && ctx.Get("hero").Actions.HasStandardAction && ctx.Get("hero").Actions.HasMoveAction),
                    Step.Attack("gob"),
                    Step.Assert("after the attack no move action is left", ctx => !ctx.Get("hero").Actions.HasMoveAction),
                    Step.EndTurn())
                .Turn("hero", 1,
                    Step.Assert("round 1: the full round again", ctx =>
                        !ctx.Gm.IsSurpriseRound && !ctx.Get("hero").Actions.SingleActionOnly && ctx.Get("hero").Actions.HasFullRoundAction),
                    Step.EndTurn())
                .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                .Expect("The checks pass", Expect.AssertsPass())
                .Expect("A surprise round runs first (round 0)", SurpriseRoundRan())
                .Expect("Only the aware hero has a surprise-round turn (PHB p.137)", SurpriseTurns("hero"))
                .Expect("One attack in the surprise round, under the single-action limit", Expect.All(ReadiedAttackCount("hero", "gob", 0, 1), SingleActionTurnEnd("hero", 0)))
                .Build();
        }

        /// <summary>
        /// rules/cb-no-surprise-when-all-aware(-ui) (CMB-028; R7; PHB p.137): with every combatant aware there is no surprise
        /// round: no surprise event or line, the first turn is in round 1 and the first actor has its full round. A second
        /// run of the same layout with no one aware (the Ui twin) has none either. AI: Scripted hero, everyone aware; Ui: a
        /// Ui hero, no one aware.
        /// </summary>
        private static ScenarioDef NoSurpriseWhenAllAware(bool ui)
        {
            ScenarioBuilder b = Surprise(SurpriseId("no-surprise-when-all-aware", ui),
                ui ? "No surprise round when no one is aware (PHB p.137; CMB-028)" : "No surprise round when everyone is aware (PHB p.137; CMB-028)")
                .MaxRounds(1);
            b = ui ? b.AwareOnly() : b.AwareOnly("hero", "gob");
            return b.Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("gob", "goblin", 14, 10, Control.Idle)
                .Tweak("hero", Ready)
                .Tweak("gob", Sturdy)
                .Initiative("hero", "gob")
                .Turn("hero", 1,
                    Step.Assert("round 1 is the first round and the hero has its full round", ctx =>
                        !ctx.Gm.IsSurpriseRound && ctx.Gm.CurrentRound == 1 && ctx.Get("hero").Actions.HasFullRoundAction),
                    Step.EndTurn())
                .Expect("The checks pass", Expect.AssertsPass())
                .Expect("No surprise round: no surprise event, no line, no round 0 turn", Expect.All(
                    Expect.None("surprise", null), LogLines(@"Surprise round: ", 0), Expect.None("turn_start", e => e.Round == 0)))
                .Expect("Both act in round 1", Expect.Count("turn_start", e => e.Round == 1, 2, 2))
                .Build();
        }

        /// <summary>
        /// rules/cb-surprised-flat-footed-until-turn(-ui) (CMB-028; R7; PHB p.137-138): goblin A (first in initiative) and
        /// goblin B (last) are unaware; the fighter between them is aware. In the surprise round only the fighter acts, and
        /// from that turn on it is no longer flat-footed (PHB p.133: once a combatant acts; p.135); both goblins stay
        /// flat-footed through it and have not rolled initiative (PHB p.133, DMG p.23). They roll before round 1, where
        /// goblin A's turn ends its state; at the fighter's round 1 turn goblin B is still flat-footed (its turn is later)
        /// and A is not. AI: Scripted fighter; Ui: a Ui fighter.
        /// </summary>
        private static ScenarioDef SurprisedFlatFootedUntilTurn(bool ui)
        {
            return Surprise(SurpriseId("surprised-flat-footed-until-turn", ui),
                    "The aware stop being flat-footed at their surprise-round turn, the unaware at their turn in round 1 (PHB p.133, p.137; CMB-028)")
                .MaxRounds(1)
                .AwareOnly("hero")
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("gobA", "goblin", 14, 9, Control.Idle)
                .Npc("gobB", "goblin", 14, 11, Control.Idle)
                .Tweak("hero", Ready)
                .Tweak("gobA", Sturdy)
                .Tweak("gobB", Sturdy)
                .Initiative("gobA", "hero", "gobB")
                .Turn("hero", ScenarioBuilder.SurpriseRound, FlatFootedFacts("r0", "hero", "gobA", "gobB"),
                    Step.Assert("only the hero has rolled initiative (PHB p.133)", ctx => ctx.Gm.TurnOrder.InitiativeOrder.Count == 1
                        && ctx.Gm.TurnOrder.GetInitiative(ctx.Get("hero")) != null),
                    Step.EndTurn())
                .Turn("hero", 1, FlatFootedFacts("r1", "hero", "gobA", "gobB"),
                    Step.Assert("the goblins have rolled too", ctx => ctx.Gm.TurnOrder.GetInitiative(ctx.Get("gobA")) != null
                        && ctx.Gm.TurnOrder.GetInitiative(ctx.Get("gobB")) != null),
                    Step.EndTurn())
                .Expect("The checks pass", Expect.AssertsPass())
                .Expect("A surprise round in which only the hero acts", Expect.All(SurpriseRoundRan(), SurpriseTurns("hero")))
                .Expect("At the hero's surprise turn the hero is no longer flat-footed, both goblins still are (PHB p.133, p.137)",
                    Expect.All(FactIs("ff.r0.hero", false), FactIs("ff.r0.gobA", true), FactIs("ff.r0.gobB", true)))
                .Expect("At the hero's round 1 turn: the hero and goblin A have had their first turns, goblin B has not",
                    Expect.All(FactIs("ff.r1.hero", false), FactIs("ff.r1.gobA", false), FactIs("ff.r1.gobB", true)))
                .Expect("All three act in round 1", Expect.Count("turn_start", e => e.Round == 1, 3, 3))
                .Build();
        }

        /// <summary>
        /// rules/cb-surprise-charge-at-speed(-ui) (CMB-028; R7; PHB p.137-138, p.154): an aware fighter 4 at full health
        /// charges in the surprise round. With one action it may only make a partial charge (a standard action): the near
        /// dummy (a 3-square path) can be charged, the far one (seven squares, beyond the speed of 6 but within a full
        /// charge's 12) cannot. The charge attack carries the +2 (every d20 a 19) and spends the standard action, not a
        /// full-round one. AI: a Scripted fighter (the NPC path); Ui: the Charge button of a Ui fighter.
        /// </summary>
        private static ScenarioDef SurpriseChargeAtSpeed(bool ui)
        {
            return Surprise(SurpriseId("surprise-charge-at-speed", ui),
                    "A charge in the surprise round is a partial charge at up to the speed (PHB p.137-138, p.154; CMB-028)", "PHB p.154", "CMB-108")
                .MaxRounds(1)
                .AwareOnly("hero")
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 4)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("dummy", "target_dummy", 14, 10, Control.Idle)
                .Npc("far", "target_dummy", 10, 18, Control.Idle)
                .Tweak("hero", Ready)
                .Tweak("dummy", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Tweak("far", c => { Sturdy(c); c.Stats.CanMakeAttacksOfOpportunity = false; })
                .Force(20, 19, null, -1)
                .Initiative("hero", "dummy", "far")
                .Turn("hero", ScenarioBuilder.SurpriseRound,
                    Step.Assert("in the surprise round the hero may only make a partial charge", ctx =>
                        ctx.Get("hero").Actions.SingleActionOnly && !ctx.Get("hero").Actions.HasFullRoundAction
                        && ChargeRules.HasChargeAction(ctx.Get("hero"), out bool partial, out _) && partial),
                    Step.Assert("the near dummy can be charged, the far one (beyond the speed) cannot", ctx =>
                        ctx.Gm.CanChargeTargetForAI(ctx.Get("hero"), ctx.Get("dummy"))
                        && !ctx.Gm.CanChargeTargetForAI(ctx.Get("hero"), ctx.Get("far"))),
                    Step.Charge("dummy"),
                    Step.Assert("after the charge", ctx => { Fact(ctx, "pos", Pos(ctx.Get("hero"))); return true; }))
                .Turn("hero", 1,
                    Step.Assert("round 1: a full charge is legal again", ctx =>
                        ChargeRules.HasChargeAction(ctx.Get("hero"), out bool partial, out _) && !partial),
                    Step.EndTurn())
                .Expect("The checks pass", Expect.AssertsPass())
                .Expect("A surprise round in which only the hero acts", Expect.All(SurpriseRoundRan(), SurpriseTurns("hero")))
                .Expect("The Charge step is done", Expect.StepStatus("hero", 0, "Charge", 0, "done"))
                .Expect("It is logged as a partial charge", LogLines("Hero makes a partial charge at", 1))
                .Expect("The hero ends next to the dummy (on its near side) and makes one charge attack with the +2 (BAB 4, Str 3, charge 2: at least +9)", v =>
                {
                    List<TraceEvent> attacks = v.Attacks("hero", "dummy", false, 0);
                    if (attacks.Count != 1)
                        return ExpectResult.Fail(attacks.Count + " attack(s)");
                    string pos = FactOf(v, "pos");
                    string[] xy = (pos ?? "").Split(',');
                    bool adjacent = xy.Length == 2 && int.TryParse(xy[0], out int x) && int.TryParse(xy[1], out int y)
                        && Math.Max(Math.Abs(x - 14), Math.Abs(y - 10)) == 1 && x < 14;
                    return adjacent && attacks[0].Int("mod") >= 9
                        ? ExpectResult.Pass("at " + pos + ", mod " + attacks[0].Int("mod"), attacks[0].Seq)
                        : ExpectResult.Fail("at " + pos + ", mod " + attacks[0].Int("mod"), attacks[0].Seq);
                })
                .Expect("The partial charge spent the standard action, not a full-round action", v =>
                {
                    TraceEvent te = v.Of("turn_end").FirstOrDefault(e => e.Str("actor") == "hero" && e.Round == 0);
                    if (te == null || !(te.Get("econ") is JsonObj econ))
                        return ExpectResult.Fail("no turn end");
                    bool std = econ.Get("std") is bool su && su;
                    bool full = econ.Get("full") is bool fu && fu;
                    return std && !full ? ExpectResult.Pass("standard spent, no full-round") : ExpectResult.Fail("std " + std + ", full " + full);
                })
                .Build();
        }

        /// <summary>
        /// rules/cb-surprise-ready-then-fire(-ui) (CMB-028; R7; PHB p.137-138, p.160): an aware fighter readies an attack in
        /// the surprise round (a standard action) for an enemy entering a square it threatens. The unaware orc acts before
        /// the fighter in round 1 (the forced order) and walks up to it; the readied attack fires as the
        /// orc enters the adjacent square, before the orc's own attack, and the readied action is spent. AI: a Scripted
        /// fighter; Ui: a Ui fighter's Ready.
        /// </summary>
        private static ScenarioDef SurpriseReadyThenFire(bool ui)
        {
            return Surprise(SurpriseId("surprise-ready-then-fire", ui),
                    "An attack readied in the surprise round fires in round 1 (PHB p.137-138, p.160; CMB-028)", "PHB p.160")
                .MaxRounds(1)
                .AwareOnly("hero")
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 14, 10, Control.Scripted)
                .Tweak("hero", Ready)
                .Tweak("orc", Sturdy)
                .Initiative("orc", "hero")
                .Turn("hero", ScenarioBuilder.SurpriseRound,
                    Step.Ready(ReadyTrigger.EnemyEntersThreatenedSquare, ReadiedActionKind.Attack),
                    Step.Assert("readied", ctx => NoteReadied(ctx, "hero", "readied")),
                    Step.EndTurn())
                .Turn("orc", 1,
                    Step.Move(11, 10),
                    Step.Assert("after the move", ctx => { Fact(ctx, "after.pos", Pos(ctx.Get("orc"))); return NoteReadied(ctx, "hero", "after"); }),
                    Step.Attack("hero"),
                    Step.EndTurn())
                .Turn("hero", 1, Step.EndTurn())
                .Expect("The checks pass", Expect.AssertsPass())
                .Expect("A surprise round in which only the hero acts", Expect.All(SurpriseRoundRan(), SurpriseTurns("hero")))
                .Expect("The ready step is done in the surprise round and the action is readied",
                    Expect.All(Expect.StepStatus("hero", 0, "Ready", 0, "done"), FactIs("hero.readied", true)))
                .Expect("One readied attack on the orc in round 1 (PHB p.160)", ReadiedAttackCount("hero", "orc", 1, 1))
                .Expect("The readied action is spent; the orc reaches the hero", Expect.All(FactIs("hero.after", false), FactIs("after.pos", "11,10")))
                .Expect("The readied attack comes before the orc's attack", v =>
                {
                    TraceEvent readied = v.Attacks("hero", "orc", false, 1).FirstOrDefault();
                    TraceEvent own = v.Attacks("orc", "hero", false, 1).FirstOrDefault();
                    return readied != null && own != null && readied.Seq < own.Seq ? ExpectResult.Pass("readied first") : ExpectResult.Fail("order wrong or missing");
                })
                .Build();
        }

        /// <summary>
        /// rules/cb-surprise-ready-names-unaware(-ui) (CMB-332; PHB p.133, p.160): in the surprise round an aware archer
        /// readies a shot at an unaware orc for when it moves, though the orc has not rolled initiative and is not in the
        /// order yet; the shot fires in round 1. AI: a Scripted archer; Ui: the Ready panel lists the orc.
        /// </summary>
        private static ScenarioDef SurpriseReadyNamesUnaware(bool ui)
        {
            return Surprise(SurpriseId("surprise-ready-names-unaware", ui),
                    "A readied action may watch an unaware creature that has not rolled initiative (PHB p.133, p.160; CMB-332)", "PHB p.133", "PHB p.160", "CMB-332")
                .MaxRounds(1)
                .AwareOnly("hero")
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 5, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 14, 10, Control.Scripted)
                .Tweak("hero", c => { Sturdy(c); Wield(c, ItemID.WeaponLongbow, ItemID.AmmoArrow, 20); })
                .Tweak("orc", Sturdy)
                .Initiative("orc", "hero")
                .Turn("hero", ScenarioBuilder.SurpriseRound,
                    Step.Assert("the orc has not rolled initiative", ctx => ctx.Gm.IsSurprised(ctx.Get("orc")) && ctx.Gm.TurnOrder.GetInitiative(ctx.Get("orc")) == null),
                    Step.Ready(ReadyTrigger.CreatureMoves, ReadiedActionKind.Attack, "orc"),
                    Step.Assert("readied", ctx => NoteReadied(ctx, "hero", "readied")),
                    Step.EndTurn())
                .Turn("orc", 1, Step.Move(12, 10), Step.EndTurn())
                .Turn("hero", 1, Step.EndTurn())
                .Expect("The checks pass", Expect.AssertsPass())
                .Expect("A surprise round in which only the hero acts", Expect.All(SurpriseRoundRan(), SurpriseTurns("hero")))
                .Expect("The shot is readied against the unaware orc", Expect.All(Expect.StepStatus("hero", 0, "Ready", 0, "done"), FactIs("hero.readied", true)))
                .Expect("One readied shot at the orc as it moves in round 1", ReadiedAttackCount("hero", "orc", 1, 1))
                .Build();
        }

        /// <summary>
        /// rules/cb-surprise-delay-after-unaware(-ui) (CMB-332; PHB p.133, p.160): the only aware creature, a fighter, delays
        /// in the surprise round to act after an unaware orc that has not rolled initiative. The orc comes first in round 1;
        /// the fighter's delayed turn follows it, a round 1 turn without the surprise round's single-action limit, at the
        /// orc's count. AI: a Scripted fighter; Ui: the Delay list offers the orc.
        /// </summary>
        private static ScenarioDef SurpriseDelayAfterUnaware(bool ui)
        {
            return Surprise(SurpriseId("surprise-delay-after-unaware", ui),
                    "A lone aware creature may delay past an unaware one into round 1 (PHB p.133, p.160; CMB-332)", "PHB p.133", "PHB p.160", "CMB-332")
                .MaxRounds(1)
                .AwareOnly("hero")
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_warrior", 11, 10, Control.Idle)
                .Tweak("hero", Ready)
                .Tweak("orc", Sturdy)
                .Initiative("orc", "hero")
                .Turn("hero", ScenarioBuilder.SurpriseRound,
                    Step.Delay("orc"),
                    Step.Assert("on the delayed turn", ctx =>
                    {
                        Fact(ctx, "delayed.round", ctx.Gm.CurrentRound);
                        Fact(ctx, "delayed.flag", ctx.Gm.CurrentTurnIsDelayed);
                        Fact(ctx, "delayed.single", ctx.Get("hero").Actions.SingleActionOnly);
                        return NoteInitiative(ctx, "orc", "now") && NoteInitiative(ctx, "hero", "now");
                    }),
                    Step.Attack("orc"),
                    Step.EndTurn())
                .Expect("The checks pass", Expect.AssertsPass())
                .Expect("The delay step is done in the surprise round", Expect.All(SurpriseRoundRan(), Expect.StepStatus("hero", 0, "Delay", 0, "done")))
                .Expect("Turns: the hero's surprise-round turn, then in round 1 the orc and the hero's delayed turn (PHB p.160)",
                    TurnsAre("r0:hero r1:orc r1:hero*"))
                .Expect("The delayed turn is round 1's, with no single-action limit",
                    Expect.All(FactIs("delayed.round", 1), FactIs("delayed.flag", true), FactIs("delayed.single", false)))
                .Expect("The hero attacks on it", v =>
                {
                    int n = v.Attacks("hero", "orc", false, 1).Count;
                    return n == 1 ? ExpectResult.Pass("one attack") : ExpectResult.Fail(n + " attacks");
                })
                .Expect("The hero's count is now the orc's", v =>
                {
                    int hero = FactInt(v, "hero.now.total"), orc = FactInt(v, "orc.now.total");
                    string text = "hero " + hero + ", orc " + orc;
                    return hero == orc ? ExpectResult.Pass(text) : ExpectResult.Fail(text);
                })
                .Build();
        }

        /// <summary>
        /// rules/cb-formian-hive-awareness(-ui) (CMB-028; R7; MM p.108-109, PHB p.78): a formian taskmaster (Listen +9) 15 ft
        /// from a fighter in kit armor hears it (every awareness d20 forced to 10: Listen 19 against Move Silently 5 + 1);
        /// two formian workers (Listen +4) about 140 ft away do not (14 against 5 + 14), yet the hive mind makes them aware
        /// (MM p.108), so all three formians act in the surprise round and the fighter, who hears none of them, does not.
        /// The taskmaster's surprise turn ends its own flat-footed state (PHB p.133) and, through the hive mind, the workers'
        /// too, though their own turns come later (one is not flat-footed, so none are); the fighter stays flat-footed until
        /// its turn in round 1. The taskmaster is Scripted (it only records the facts), the workers idle. AI: a Scripted
        /// fighter; Ui: a Ui fighter.
        /// </summary>
        private static ScenarioDef FormianHiveAwareness(bool ui)
        {
            return Surprise(SurpriseId("formian-hive-awareness", ui),
                    "The hive mind makes every formian aware, so all act in the surprise round (MM p.108; CMB-028)", "MM p.108", "MM p.109", "PHB p.78")
                .MaxRounds(1)
                .Awareness(AwarenessMode.Rule)
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 0, 0, ui ? Control.Ui : Control.Scripted)
                .Npc("master", "formian_taskmaster", 3, 0, Control.Scripted)
                .Npc("w1", "formian_worker", 19, 19, Control.Idle)
                .Npc("w2", "formian_worker", 18, 19, Control.Idle)
                .Tweak("hero", Ready)
                .Tweak("master", Sturdy)
                .Force(20, 10, AwarenessDice, -1)
                .Initiative("master", "w1", "w2", "hero")
                .Turn("master", ScenarioBuilder.SurpriseRound, FlatFootedFacts("master", "master", "w1", "w2", "hero"), Step.EndTurn())
                .Turn("master", 1, FlatFootedFacts("m1", "master", "w1", "w2"), Step.EndTurn())
                .Turn("hero", 1, AwarenessFacts("hero", "master", "w1", "w2"),
                    Step.Assert("reasons", ctx =>
                    {
                        Fact(ctx, "reason.w1", ctx.Gm.BattleStartAwareness?.EntryOf(ctx.Get("w1"))?.Reason.ToString() ?? "none");
                        Fact(ctx, "reason.master", ctx.Gm.BattleStartAwareness?.EntryOf(ctx.Get("master"))?.Reason.ToString() ?? "none");
                        return true;
                    }),
                    Step.EndTurn())
                .Expect("The taskmaster hears the fighter; the workers are aware through the hive mind; the fighter is unaware",
                    Expect.All(FactIs("aware.master", true), FactIs("reason.master", "Heard"), FactIs("aware.w1", true), FactIs("aware.w2", true),
                        FactIs("reason.w1", "HiveMind"), FactIs("aware.hero", false)))
                .Expect("A surprise round in which all three formians act and the fighter does not (MM p.108)",
                    Expect.All(SurpriseRoundRan(), SurpriseTurns("master", "w1", "w2")))
                .Expect("At the taskmaster's surprise turn no formian is flat-footed, the workers through the hive mind; the fighter is (PHB p.133, MM p.108)",
                    Expect.All(FactIs("ff.master.master", false), FactIs("ff.master.w1", false), FactIs("ff.master.w2", false), FactIs("ff.master.hero", true)))
                .Expect("At the taskmaster's round 1 turn no formian is flat-footed (MM p.108)",
                    Expect.All(FactIs("ff.m1.master", false), FactIs("ff.m1.w1", false), FactIs("ff.m1.w2", false)))
                .RecordDice()
                .Build();
        }

        /// <summary>
        /// rules/cb-minotaur-unaware-not-flat-footed(-ui) (CMB-028; R7; MM p.189, PHB p.137): an unaware minotaur has no turn
        /// in the surprise round, but its natural cunning means it is never flat-footed: when the aware fighter walks away
        /// from it in the surprise round the minotaur makes an attack of opportunity, while an unaware orc beside the fighter,
        /// flat-footed, makes none (PHB p.137). AI: a Scripted fighter; Ui: a Ui fighter.
        /// </summary>
        private static ScenarioDef MinotaurUnawareNotFlatFooted(bool ui)
        {
            return Surprise(SurpriseId("minotaur-unaware-not-flat-footed", ui),
                    "An unaware minotaur has no surprise-round turn but is never flat-footed (MM p.189; CMB-028)", "MM p.188", "MM p.189")
                .MaxRounds(1)
                .AwareOnly("hero")
                .Pc("hero", ActorSource.Stats(() => RulesScenarios.Fighter("Hero", 2)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("mino", "minotaur", 11, 10, Control.Idle)
                .Npc("orc", "orc_warrior", 9, 11, Control.Idle)
                .Tweak("hero", Ready)
                .Tweak("mino", Sturdy)
                .Tweak("orc", Sturdy)
                .Initiative("hero", "mino", "orc")
                .Turn("hero", ScenarioBuilder.SurpriseRound,
                    FlatFootedFacts("r0", "hero", "mino", "orc"),
                    Step.Assert("the minotaur is unaware", ctx => { Fact(ctx, "mino.surprised", ctx.Gm.IsSurprised(ctx.Get("mino"))); return true; }),
                    Step.Move(7, 8),
                    Step.EndTurn())
                .Turn("hero", 1, Step.EndTurn())
                .Expect("The checks pass", Expect.AssertsPass())
                .Expect("A surprise round in which only the hero acts", Expect.All(SurpriseRoundRan(), SurpriseTurns("hero")))
                .Expect("The minotaur is surprised but not flat-footed, the unaware orc is; the hero, which acts, no longer is (MM p.189, PHB p.133, p.137)",
                    Expect.All(FactIs("mino.surprised", true), FactIs("ff.r0.mino", false), FactIs("ff.r0.orc", true), FactIs("ff.r0.hero", false)))
                .Expect("The minotaur makes an attack of opportunity as the hero walks away in the surprise round; the flat-footed orc none",
                    Expect.All(
                        v => v.Attacks("mino", "hero", true, 0).Count >= 1 ? ExpectResult.Pass("minotaur AoO") : ExpectResult.Fail("no minotaur AoO"),
                        v => v.Attacks("orc", "hero", true, 0).Count == 0 ? ExpectResult.Pass("no orc AoO") : ExpectResult.Fail("the flat-footed orc made an AoO")))
                .Build();
        }
    }
}
#endif
