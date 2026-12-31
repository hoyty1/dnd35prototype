#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Tests.Scenarios
{
    /// <summary>
    /// Rules scenarios (docs/TESTING.md 3.4): attacks of opportunity from movement, flanking, prone, NPC casting
    /// while threatened, the four standard-action maneuvers plus the free trip, single vs full attack, pin release
    /// and the NPC maneuver that replaces an iterative attack (CMB-102).
    ///
    /// NPC data checked through NPCDatabase.Get on 2026-10-07 (edit mode):
    /// - orc_berserker: Barbarian 3, Medium, STR 19, DEX 14, BAB 3 (elite array, 2026-12-23), feats Power Attack and Cleave,
    ///   masterwork greataxe (+1 on attack rolls) and masterwork breastplate, AC 17 (DMG p.113 gear, 2026-12-23).
    /// - orc_grapple_drill: Warrior 3, Medium, STR 16, BAB 2, no feats, dagger.
    /// - arcane_missile_adept: Wizard 5, Medium, prepared Magic Missile x7, AI tag MagicMissileOnly, RangedKiter.
    /// - target_dummy: Commoner 1, Medium, base hit-die HP 50, natural armor -4, no feats, no weapon.
    /// - wolf: Animal 2, Medium, STR 13, BAB 1, HasTripAttack (MM p.283), Weapon Focus and Track.
    /// - goblin: the 1-HD MM goblin of the smoke scenarios.
    /// - orc_warrior (checked 2026-10-08 for CHR-072): Warrior 1, Medium, STR 17, scale mail and greataxe; since CRE-004
    ///   (2026-10-08) it spawns with the warrior's BAB +1 (MM p.203), and the goblin with BAB +1 too.
    /// - formian_taskmaster: Outsider 6 HD, Medium, STR 17, DEX 16, IsExceptionallyStable (four legs, MM p.108-110;
    ///   owner decision 2026-10-07, CMB-085).
    /// - barghest: Outsider 6 HD, Medium, STR 17, DEX 15, not stable (only its wolf form would be, and the game models
    ///   no wolf form; owner decision 2026-10-07, CMB-085).
    /// - ethereal_filcher: Aberration 5 HD, Medium, not stable (a single leg, MM p.104; corrected 2026-10-08, CRE-045).
    /// - green_slaad: Outsider 9 HD, Large, STR 23, BAB 9, claws primary and bite secondary, Multiattack (MM p.230;
    ///   checked 2026-12-23, CRE-045). rakshasa: Outsider 7 HD, Medium, STR 12, BAB 7, claws primary and bite
    ///   secondary, no Multiattack (MM p.211).
    /// Stats actors are Human fighters built with named arguments (CHR-032) and BAB set through
    /// BaseAttackBonusOverride (CHR-068); feat strings are the case-sensitive HasFeat names (CHR-030):
    /// "Improved Trip", "Improved Grapple", "Weapon Focus".
    /// Rules checked in the PHB (2026-10-07): p.137 and p.143-144 (movement AoOs, 5-foot step, withdraw, stand up,
    /// crawl), p.140 (casting provokes; casting defensively), p.153 (flanking +2), p.154 (bull rush), p.155 (disarm:
    /// an AoO that deals damage foils it), p.156 (grapple: likewise), p.158 (trip; the defender may trip back),
    /// p.141 Table 8-2 note (trip, disarm and grapple replace a melee attack).
    /// MM p.312 (primary natural attacks at full bonus, secondary at -5) and p.304 (Multiattack: -2) for the
    /// maneuvers that replace a natural attack (owner decision 2026-10-07).
    /// Natural weapons (owner rulings 2026-10-08, CMB-102): a natural attack may sunder when it deals slashing or
    /// bludgeoning damage (PHB p.158; MM p.312: bite B/P/S, claw P/S, gore P); on a disarm roll it is a one-handed weapon
    /// of the creature's own size (PHB p.155: no handedness modifier); a secondary natural attack's penalty applies to a
    /// grapple's touch attack only, not to the opposed grapple check (MM p.312 names the attack roll).
    /// PHB p.239 (Haste: one extra attack on a full attack) for the hasted natural-weapon creature: one extra
    /// natural attack at that attack's normal bonus (owner decision 2026-10-07, CMB-106).
    /// Bull rush AoOs (owner decision 2026-10-07): entering the defender's space is the bull rush's own provocation
    /// (PHB p.154), separate from movement; moving out of squares one opponent threatens counts as one opportunity for
    /// the whole round (PHB p.138, rechecked 2026-10-08: the rule is stated per round; owner ruling 2026-10-08, CMB-128:
    /// per round, across a double move or a move and a bull rush follow), and a creature makes one AoO a round, 1 + DEX
    /// modifier with Combat Reflexes (PHB p.92). The squares followed after a standard bull rush and the move action are
    /// independent in both directions (owner ruling 2026-10-08, CMB-129; PHB p.154 limits the follow only by the
    /// attacker's normal movement).
    /// Pin duration (owner decision 2026-10-07, CMB-120; PHB p.156): a pin holds the opponent for 1 round; on the
    /// pinner's next turn it may pin again (an opposed check in place of an attack) to hold it another round, and
    /// a pin not renewed that turn ends while the grapple goes on. The AI renews only when that pays (a grapple attack
    /// left for damage, or an able ally and a caster or adjacent ally); a lone one-attack pinner deals damage instead.
    /// Pin release (PHB p.157, CMB-089, CMB-122): the release ends the grapple and moves neither creature; either one
    /// then leaves the shared square with ordinary movement (PHB p.148 forbids only ending a move in an occupied
    /// square), and the one that stays is not moved until it moves itself.
    /// Trip (CMB-079; PHB p.158, p.96): only a creature at most one size category larger can be tripped; a trip lost at
    /// the opposed check lets the defender react at once with a Strength check against the tripper's better of
    /// Strength and Dexterity (the defender's choice: the AI decides for an AI-run defender, a controllable one gets a
    /// prompt, answered here by the runner as each scenario says); after a trip that lands, Improved Trip gives an
    /// immediate melee attack at the bonus of the attack the trip used, which spends no step of the sequence.
    /// Owner rulings 2026-10-08 (CMB-136; PHB p.158, p.145, p.96, p.139 rechecked): any defender may trip back, an ally
    /// of the tripper too (the AI default declines against an ally); a conscious defender at 0 HP or below (disabled)
    /// may trip back, since it is a reaction, not an action; the Improved Trip attack uses the main weapon when it can
    /// attack the tripped foe, else the off-hand weapon, else an unarmed strike, which provokes the armed foe's AoO
    /// first unless the tripper has Improved Unarmed Strike.
    /// Weapon damage by size (CMB-119): DMG Tables 2-2 and 2-3 (p.28) scale a Medium weapon's damage one row per
    /// size category; PHB Table 7-5 (p.116) gives a Small longsword 1d6; Enlarge Person (PHB p.226) and Reduce Person
    /// (p.269) resize the wielder's weapon with it; MM goblin (p.133, morningstar 1d6) and ogre (p.199, greatclub 2d8).
    /// The AI maneuver stopgap (owner decision 2026-10-07, AI-060) is an AI decision limit, not a rule: after a
    /// maneuver lands the AI attacks with its remaining steps, and it does not retry a failed maneuver type against
    /// the same target that turn.
    /// rules/combat-log-pool is not a rules check: it guards the combat log's line pool against the UI-001 leak.
    /// rules/slot-reuse-traits and rules/slot-reuse-plain are not rules checks either: run in that order in one Play
    /// session (filter rules/slot-reuse-*), they fight two encounters in the same enemy pool slots, the first with
    /// trait creatures and the second with plain orc warriors, and check that no orc keeps a trait (CRE-046). Data
    /// checked in the NPC database files on 2026-10-08: allip (incorporeal, Babble aura; spawned dead until CRE-044's fix),
    /// hell_hound (breath weapon), ghast (stench), gibbering_mouther (gibbering aura, spittle, ground manipulation,
    /// blood drain, engulf), troll (regeneration, Large), orc_warrior (Warrior, greataxe, no special trait).
    /// Improved Grab size (CMB-126; MM p.310): unless the creature's entry names another maximum, the free grapple works
    /// only against an opponent at least one size category smaller than the grabber's current size. Data checked in the
    /// NPC database files and the MM on 2026-10-08: crocodile (Medium Animal, bite trigger, no size clause, MM p.271) and
    /// lion (Large Animal, pounce, bite trigger, no size clause, MM p.275).
    /// Grapple attacks with natural weapons (CMB-127; PHB p.156 Attack Your Opponent, MM p.314 Rake): each grapple attack
    /// action is one attack with one natural weapon, the attacker's pick, in place of one natural attack of its sequence,
    /// at that attack's normal bonus -4 (the attacker's Grappled condition); grapple attacks and grapple checks (pin,
    /// damage, escape) share the BAB ladder, one per iterative step (PHB p.156; owner interpretation 2026-10-11,
    /// CMB-146). Rake (MM p.314; CMB-144): the creature must begin its turn grappling, the rake makes the turn a full
    /// attack (owner interpretation 2026-10-11), once a turn, and its claws are not subject to the -4. MM lion
    /// (p.274-275): 2 claws +7, bite +2, rake +7, BAB +3.
    /// Trip (Ex) trigger attack (CMB-125): every MM Trip (Ex) entry ties the free trip to one attack, a hit with the
    /// bite (wolf p.283, dire wolf p.66, worg p.257, hyena p.274, shadow mastiff p.222, yeth hound p.262, werewolf
    /// p.174) or, for the cheetah, the claw or bite (p.271): no touch attack, no AoO, and a failed attempt lets the
    /// opponent make no trip back. A hit with any other natural attack, a weapon or an unarmed strike starts no trip.
    /// Combat end (owner definition 2026-10-07; CORE-011, CORE-034, CORE-037, CORE-001): no RAW rule defines it. A
    /// creature is out when it is dead, dying or unconscious, a regenerating one too, and a petrified creature counts as
    /// unconscious (PHB p.311, DMG p.301); a disabled creature (0 HP, PHB p.145) is still in; a side is out when every
    /// active member of its team is out, allies and summons included. Owner interpretations 2026-10-11 (CORE-038): when both
    /// sides are out at once the dying PCs roll their stabilization checks (PHB p.145: 10% on d% each round, else 1 hit
    /// point) until each is stable or dead, and the party wins if a PC survives; a hostile creature charmed by or under
    /// the control of a party-side creature counts as out of the hostile side (Charm Person PHB p.209, Command Undead
    /// p.211, Dominate Person p.224).
    /// Class progression (CHR-001, CHR-002, CHR-071; checked 2026-10-08): PHB p.22 Table 3-1 (BAB good = level,
    /// average = 3/4, poor = 1/2) and the class tables (bard d6 and 3/4 BAB p.27-28, ranger d8 and full BAB p.46-47);
    /// p.9, p.23 and p.59 (each Hit Die adds its roll plus the CON modifier, minimum 1; maximum at 1st level; averaged
    /// dice use the MM pooled average, owner interpretation 2026-10-11, CRE-041); p.309 (HD =
    /// character level for a character, total HD for a creature); p.217 (Daze: one humanoid of 4 HD or less). MM owlbear
    /// skeleton 5 HD (p.226: racial HD kept) and bugbear zombie 6 HD (p.267: racial HD doubled). Data checked
    /// 2026-10-08: neutral_mage_test (Wizard 3, Daze prepared x4), skeleton_owlbear, zombie_bugbear; Quick Start bard
    /// (Half-Elf, CON 12) and ranger (Human, CON 12, no Toughness); ogre (MM p.199: 4d8+11 = 29, Toughness included), ghoul (MM p.119: 2d12 = 13,
    /// stored as CON 0) and orc_warrior (CON 12) for the NPC hit point checks.
    /// Critical damage (CMB-004, owner ruling 2026-10-08: RAW; checked 2026-10-09): PHB p.134 (multiplying damage: roll
    /// the damage with all modifiers that many times and total the rolls; extra dice such as sneak attack are never
    /// multiplied), p.140 (critical hits: the same rule, and a threat confirmed by a second roll that hits), p.116 (the
    /// longsword 19-20/x2 and greataxe x3 of Table 7-5), MM p.317 (undead: not subject to critical hits). Data:
    /// zombie_shambler is Undead with DR 5/slashing (a longsword bypasses it).
    /// Weapon damage modifier (CMB-003; checked 2026-10-09): PHB p.134 (Strength x1 one-handed, 1-1/2 two-handed,
    /// rounded down), p.98 (Power Attack), p.29 (Inspire Courage: morale bonus on weapon damage), p.224 (Divine Favor),
    /// p.250 (Magic Fang), DMG p.301 (Sickened: -2 on weapon damage rolls), MM p.283 (wolf bite 1d6+1: STR 13, 1-1/2 x
    /// +1). Data: orc_warrior STR 17 with a greataxe (two-handed, no enhancement), wolf_pack_hunter (alias wolf) STR 13
    /// with one bite of 1-1/2 x STR.
    /// Turn-relative durations (CMB-006; checked 2026-10-09): PHB p.138 (an effect of N rounds ends just before the
    /// initiative count it began on; the monk's 1-round stun example), DMG p.301 (Dazed: typically 1 round; Stunned).
    /// orc_grapple_drill as the two idle stun targets. Stunning Fist's own timing (PHB p.101) is in the static
    /// TurnDurationRulesTests, not here.
    /// Monster alignment data (CRE-056; checked 2026-10-14): MM p.7 (the alignment line), the entries' lines for the
    /// goblin p.133, gnoll p.130, lemure p.57, lantern archon p.16, red and gold dragons p.75 and p.84, elementals
    /// p.95-100, mephits p.181; animals p.268 and vermin p.284 always neutral; PHB p.266 (Protection from Evil).
    /// XP awards (CHR-004; checked 2026-10-14): DMG p.36-37 (steps 1-6, monsters below CR 1), Table 2-6 on p.38; MM
    /// p.29 (bugbear CR 2) and p.203 (orc warrior CR 1/2).
    /// </summary>
    public static class RulesScenarios
    {
        /// <summary>The number of definitions <see cref="All"/> yields (docs/TESTING.md 3.4); a short catalog is a load error.</summary>
        public const int Count = 159;

        [ScenarioSource]
        public static IEnumerable<ScenarioDef> All()
        {
            // Each definition is built through ScenarioCatalog.Safe, so an invalid one is a load error (run verdict
            // LOADERROR) and the others still load.
            yield return S("movement-aoo-move", () => MovementAoO("rules/movement-aoo-move", "Moving out of a threatened square provokes once (PHB p.137)", Step.Move(14, 10)));
            yield return S("movement-aoo-5ft", () => MovementAoO("rules/movement-aoo-5ft", "A 5-foot step provokes nothing (PHB p.144)", Step.FiveFootStep(12, 10)));
            yield return S("movement-aoo-withdraw", () => MovementAoO("rules/movement-aoo-withdraw", "Withdraw: the first square provokes nothing (PHB p.143)", Step.Withdraw(16, 10)));
            yield return S("movement-aoo-withdraw-far", () => WithdrawFar(false));
            yield return S("movement-aoo-withdraw-far-ui", () => WithdrawFar(true));
            yield return S("movement-aoo-withdraw-large", () => WithdrawLarge(false));
            yield return S("movement-aoo-withdraw-large-ui", () => WithdrawLarge(true));
            yield return S("movement-through-ally", () => MoveThroughAlly(false));
            yield return S("movement-through-ally-ui", () => MoveThroughAlly(true));
            yield return S("movement-aoo-double-move", () => DoubleMoveAoOs(false));
            yield return S("movement-aoo-double-move-ui", () => DoubleMoveAoOs(true));
            yield return S("flanking", () => Flanking(true));
            yield return S("flanking-control", () => Flanking(false));
            yield return S("prone-ai-stands", ProneAiStandsUp);
            yield return S("prone-ui-crawl", ProneUiCrawl);
            yield return S("prone-scripted-move", ProneScriptedMove);
            yield return S("npc-cast-threatened", () => NpcCast(true, false));
            yield return S("npc-cast-threatened-normal", () => NpcCast(true, true));
            yield return S("npc-cast-unthreatened", () => NpcCast(false, false));
            yield return S("maneuver-trip", () => Trip("rules/maneuver-trip", "Trip without Improved Trip: AoO first, defender prone (PHB p.158)", false, true));
            yield return S("maneuver-trip-improved", () => Trip("rules/maneuver-trip-improved", "Improved Trip: no AoO, prone, free attack (PHB p.96, p.158)", true, true));
            yield return S("maneuver-trip-fail", () => Trip("rules/maneuver-trip-fail", "A failed trip: the defender may trip back (PHB p.158)", true, false));
            yield return S("maneuver-trip-ui", TripUi);
            yield return S("maneuver-trip-counter-ui", () => CounterTripUi(true));
            yield return S("maneuver-trip-counter-ui-decline", () => CounterTripUi(false));
            yield return S("maneuver-trip-counter-ui-ai", () => CounterTripUiAi(true));
            yield return S("maneuver-trip-counter-ui-ai-decline", () => CounterTripUiAi(false));
            yield return S("maneuver-trip-size", TripSize);
            yield return S("maneuver-trip-counter-ally-ui", () => CounterTripAlly(true));
            yield return S("maneuver-trip-counter-ally-ai", () => CounterTripAlly(false));
            yield return S("maneuver-trip-counter-disabled", CounterTripDisabled);
            yield return S("maneuver-trip-counter-improved", () => CounterTripImproved(false));
            yield return S("maneuver-trip-counter-improved-ui", () => CounterTripImproved(true));
            yield return S("maneuver-trip-improved-unarmed", () => ImprovedTripFallback("unarmed"));
            yield return S("maneuver-trip-improved-unarmed-ius", () => ImprovedTripFallback("unarmed-ius"));
            yield return S("maneuver-trip-improved-offhand", () => ImprovedTripFallback("offhand"));
            yield return S("maneuver-trip-improved-unarmed-dropped-ui", ImprovedTripUnarmedDropsUi);
            yield return S("maneuver-disarm", Disarm);
            yield return S("maneuver-bullrush", BullRush);
            yield return S("maneuver-bullrush-charge-reflexes", () => BullRushWatcherAoOs(true, true));
            yield return S("maneuver-bullrush-charge-control", () => BullRushWatcherAoOs(true, false));
            yield return S("maneuver-bullrush-reflexes", () => BullRushWatcherAoOs(false, true));
            yield return S("maneuver-bullrush-after-move", BullRushAfterMove);
            yield return S("maneuver-bullrush-then-move", BullRushThenMove);
            yield return S("maneuver-bullrush-push-round-record", () => BullRushPushRoundRecord(true));
            yield return S("maneuver-bullrush-push-control", () => BullRushPushRoundRecord(false));
            yield return S("maneuver-grapple", Grapple);
            yield return S("maneuver-freetrip", FreeTrip);
            yield return S("freetrip-trigger", () => FreeTripTrigger(false));
            yield return S("freetrip-trigger-ui", () => FreeTripTrigger(true));
            yield return S("freetrip-trigger-aoo", FreeTripTriggerAoO);
            yield return S("single-vs-full-attack", () => SingleVsFull(false));
            yield return S("single-vs-full-attack-ui", () => SingleVsFull(true));
            yield return S("fight-defensively-then-full-attack-ui", FightDefensivelyThenFullAttackUi);
            yield return S("natural-attack-button-sequence-ui", NaturalAttackButtonSequenceUi);
            yield return S("slowed-no-full-attack-ui", () => SlowedNoFullAttack(true));
            yield return S("slowed-no-full-attack-ai", () => SlowedNoFullAttack(false));
            yield return S("disabled-npc-acts", DisabledNpcActs);
            yield return S("disabled-pc-acts-ui", () => DisabledPcActs(false));
            yield return S("disabled-pc-wins-ui", () => DisabledPcActs(true));
            yield return S("pin-release-ends-grapple", PinRelease);
            yield return S("pin-release-5ft", PinReleaseFiveFootStep);
            yield return S("pin-release-ui-withdraw", () => PinReleaseLeave(true, "withdraw"));
            yield return S("pin-release-ui-charge", () => PinReleaseLeave(true, "charge"));
            yield return S("pin-release-npc-move", () => PinReleaseLeave(false, "move"));
            yield return S("pin-release-npc-withdraw", () => PinReleaseLeave(false, "withdraw"));
            yield return S("pin-release-npc-charge", () => PinReleaseLeave(false, "charge"));
            yield return S("pin-release-ai-stayer", PinReleaseAiStayer);
            yield return S("shared-square-move-aoo", () => SharedSquareLeave(false));
            yield return S("shared-square-5ft-no-aoo", () => SharedSquareLeave(true));
            yield return S("shared-square-melee", SharedSquareMelee);
            yield return S("shared-square-coup-de-grace", SharedSquareCoupDeGrace);
            yield return S("shared-square-no-bullrush", SharedSquareNoBullRush);
            yield return S("grappler-feared-stays", GrapplerFearedStays);
            yield return S("pin-duration-ui", PinDurationUi);
            yield return S("pin-duration-ai", PinDurationAi);
            yield return S("pin-duration-ai-one-attack", PinDurationAiOneAttack);
            yield return S("npc-maneuver-replaces-iterative", NpcManeuverReplacesIterative);
            yield return S("maneuver-replaces-natural", () => ManeuverReplacesNatural(false));
            yield return S("maneuver-replaces-natural-multiattack", () => ManeuverReplacesNatural(true));
            yield return S("maneuver-replaces-natural-ui", ManeuverReplacesNaturalUi);
            yield return S("natural-weapon-maneuvers", NaturalWeaponManeuvers);
            yield return S("natural-sunder-gore-refused", NaturalSunderGoreRefused);
            yield return S("natural-sunder-ui", NaturalSunderUi);
            yield return S("unarmed-sunder", () => UnarmedSunder(false));
            yield return S("unarmed-sunder-ui", () => UnarmedSunder(true));
            yield return S("unarmed-sunder-monk", UnarmedSunderMonk);
            yield return S("natural-maneuvers-size", NaturalManeuversSize);
            yield return S("haste-natural-extra", () => HasteNaturalExtra(false));
            yield return S("haste-natural-extra-ui", () => HasteNaturalExtra(true));
            yield return S("haste-natural-moved", HasteNaturalMoved);
            yield return S("haste-natural-buttons-ui", HasteNaturalButtonsUi);
            yield return S("haste-natural-full-attack-ui", () => HasteNaturalChooserUi(pounce: false, hasteAttack: "Claw"));
            yield return S("haste-natural-full-attack-ui-default", () => HasteNaturalChooserUi(pounce: false, hasteAttack: null));
            yield return S("haste-natural-pounce-ui", () => HasteNaturalChooserUi(pounce: true, hasteAttack: "Claw"));
            yield return S("haste-weapon-full-attack-ui", HasteWeaponFullAttackUi);
            yield return S("charge-flanking-ui", ChargeFlankingUi);
            yield return S("bombardier-acid-spray", BombardierAcidSpray);
            yield return S("stability-trip", () => StabilityCheck("rules/stability-trip", "A four-legged formian taskmaster resists a trip with +4 stability (PHB p.158, CMB-085)", "formian_taskmaster", SpecialAttackType.Trip, true));
            yield return S("stability-bullrush", () => StabilityCheck("rules/stability-bullrush", "A four-legged formian taskmaster resists a bull rush with +4 stability (PHB p.154, CMB-085)", "formian_taskmaster", SpecialAttackType.BullRushAttack, true));
            yield return S("stability-trip-control", () => StabilityCheck("rules/stability-trip-control", "A barghest in its natural form (the only modelled form) gets no stability against a trip (PHB p.158, CMB-085)", "barghest", SpecialAttackType.Trip, false));
            yield return S("stability-trip-filcher", () => StabilityCheck("rules/stability-trip-filcher", "An ethereal filcher on its single leg gets no stability against a trip (MM p.104, PHB p.158, CRE-045)", "ethereal_filcher", SpecialAttackType.Trip, false));
            yield return S("mm-natural-sequence-multiattack", () => MmNaturalSequence("green_slaad", true, 14));
            yield return S("mm-natural-sequence-secondary", () => MmNaturalSequence("rakshasa", false, 8));
            yield return S("weapon-size-damage", WeaponSizeDamage);
            yield return S("combat-log-pool", CombatLogPool);
            yield return S("slot-reuse-traits", SlotReuseTraits);
            yield return S("slot-reuse-plain", SlotReusePlain);
            yield return S("improved-grab-size", ImprovedGrabSize);
            yield return S("improved-grab-size-charge", ImprovedGrabSizeCharge);
            yield return S("improved-grab-size-ui", ImprovedGrabSizeUi);
            yield return S("grapple-natural-attacks", GrappleNaturalAttacksAi);
            yield return S("grapple-natural-attacks-ui", GrappleNaturalAttacksUi);
            yield return S("grapple-natural-checks-ui", GrappleNaturalChecksUi);
            yield return S("improved-grab-mid-sequence", ImprovedGrabMidSequence);
            yield return S("grapple-rake-ui", GrappleRakeUi);
            yield return S("improved-grab-hold-ui", ImprovedGrabHoldUi);
            yield return S("improved-grab-hold-ai", ImprovedGrabHoldAi);
            yield return S("improved-grab-hold-damage-mode-ui", ImprovedGrabHoldDamageModeUi);
            yield return S("grapple-escape-move-aoo", () => GrappleEscapeMoveAoO(false));
            yield return S("grapple-escape-move-aoo-drop", () => GrappleEscapeMoveAoO(true));
            yield return S("grapple-drag-aoo-ui", GrappleDragAoOUi);
            yield return S("combat-end-victory-ai", () => CombatEndVictory(false));
            yield return S("combat-end-victory-ui", () => CombatEndVictory(true));
            yield return S("combat-end-defeat-ally", CombatEndDefeatAlly);
            yield return S("combat-end-petrified-victory", () => CombatEndPetrified(false));
            yield return S("combat-end-petrified-defeat", () => CombatEndPetrified(true));
            yield return S("combat-end-tie-victory", () => CombatEndTie(true));
            yield return S("combat-end-tie-defeat", () => CombatEndTie(false));
            yield return S("combat-end-charmed-victory", CombatEndCharmedVictory);
            yield return S("combat-end-charmed-defeat", CombatEndCharmedDefeat);
            yield return S("combat-end-tie-charmed-survivor", CombatEndTieCharmedSurvivor);
            yield return S("combat-end-domination-cleared-by-rest", CombatEndDominationClearedByRest);
            yield return S("xp-award-by-level", XPAwardByCharacterLevel);
            yield return S("xp-no-enemy-summons", XPNoEnemySummons);
            yield return S("large-encounter-goblins", LargeEncounterGoblins);
            yield return S("large-encounter-sizes", LargeEncounterSizes);
            yield return S("ring-deflection", RingDeflection);
            yield return S("npc-proficiency", NpcProficiency);
            yield return S("npc-spawn-alignment-gear", NpcSpawnAlignmentGear);
            yield return S("monster-alignment-data", MonsterAlignmentData);
            yield return S("class-progression", ClassProgressionHpBabHd);
            yield return S("creature-progression", CreatureProgression);
            yield return S("template-applied-once", TemplateAppliedOnce);
            yield return S("summon-creature-entries", SummonCreatureEntries);
            yield return S("spell-save-dc", SpellSaveDc);
            yield return S("npc-cast-spontaneous", NpcCastSpontaneous);
            yield return S("dragon-ai-breath-young", () => DragonAiBreathNotCantrip("rules/dragon-ai-breath-young", "dragon_red_young", 2));
            yield return S("dragon-ai-breath-juvenile", () => DragonAiBreathNotCantrip("rules/dragon-ai-breath-juvenile", "dragon_red_juvenile", 4));
            yield return S("zero-level-spells-per-day", ZeroLevelSpellsPerDay);
            yield return S("zero-level-spells-ai", ZeroLevelSpellsAi);
            yield return S("zero-level-spells-aoo-cancel", ZeroLevelSpellsAoOCancel);
            yield return S("save-bonuses", SaveBonuses);
            yield return S("save-natural-one", () => SaveNatural(1));
            yield return S("save-natural-twenty", () => SaveNatural(20));
            yield return S("ai-ranged-touch-natural-one", AiRangedTouchNaturalOne);
            yield return S("spell-durations", SpellDurations);
            yield return S("spell-damage-mitigation", SpellDamageMitigation);
            yield return S("spell-dice-undead", SpellDiceUndead);
            yield return S("spell-buff-dispatch", SpellBuffDispatch);
            yield return S("weapon-damage-modifier", WeaponDamageModifier);
            yield return S("critical-damage", CriticalDamage);
            yield return S("flat-footed-start", FlatFootedStart);
            yield return S("strength-penalty-damage", StrengthPenaltyDamage);
            yield return S("condition-duration-turn-relative", ConditionDurationTurnRelative);
            yield return S("racial-traits", RacialTraits);
            yield return S("bonus-stacking", BonusStackingScenario);
            yield return S("prayer-cast", PrayerCast);
        }

        private static ScenarioDef S(string name, Func<ScenarioDef> build) => ScenarioCatalog.Safe("RulesScenarios rules/" + name, build);

        // ── Builders ────────────────────────────────────────────────────

        /// <summary>A Human fighter: STR 16 (+3), DEX 12, CON 14; BAB through BaseAttackBonusOverride; Fighter kit.</summary>
        internal static CharacterStats Fighter(string name, int level, params string[] feats)
        {
            var s = new CharacterStats(
                name: name, level: level, characterClass: "Fighter",
                str: 16, dex: 12, con: 14, wis: 10, intelligence: 10, cha: 10,
                bab: level, armorBonus: 0, shieldBonus: 0,
                damageDice: 8, damageCount: 1, bonusDamage: 0,
                baseSpeed: 6, atkRange: 1, baseHitDieHP: 8 * level, raceName: "Human");
            s.BaseAttackBonusOverride = level;
            // "Weapon Focus (longsword)" names its weapon (CharacterStats.AddFeat; combat basics step 4, CHR-008)
            foreach (string f in feats)
                s.AddFeat(f);
            return s;
        }

        /// <summary>
        /// Takes off the class kit's armor (the Fighter kit's scale mail is medium armor, which slows a 30-ft creature to
        /// 20 ft, PHB p.123; ITM-010), for a scenario whose distances are set for an unarmored 30-ft speed and that does
        /// not test armor.
        /// </summary>
        internal static void StripArmor(CharacterController c)
        {
            InventoryComponent inv = c.GetComponent<InventoryComponent>();
            if (inv == null || inv.CharacterInventory == null)
                return;
            inv.CharacterInventory.ArmorRobeSlot = null;
            inv.CharacterInventory.RecalculateStats();
        }

        /// <summary>
        /// Takes the scrolls out of the pack (human_cleric carries two of Cure Light Wounds, DMG p.115), so an AI caster whose
        /// scenario leaves it one spell or none has no other to cast. The component kit and the holy symbol stay.
        /// </summary>
        internal static void StripScrolls(CharacterController c)
        {
            InventoryComponent inv = c.GetComponent<InventoryComponent>();
            if (inv == null || inv.CharacterInventory == null || inv.CharacterInventory.GeneralSlots == null)
                return;
            for (int i = 0; i < inv.CharacterInventory.GeneralSlots.Length; i++)
            {
                ItemData item = inv.CharacterInventory.GeneralSlots[i];
                if (item != null && item.IsScroll)
                    inv.CharacterInventory.GeneralSlots[i] = null;
            }
            inv.CharacterInventory.RecalculateStats();
        }

        /// <summary>Removes the shield and spiked gauntlet of the Fighter kit, so the PC menu shows no dual-wield prompt.</summary>
        internal static void StripOffHand(CharacterController c)
        {
            InventoryComponent inv = c.GetComponent<InventoryComponent>();
            if (inv == null || inv.CharacterInventory == null)
                return;
            inv.CharacterInventory.LeftHandSlot = null;
            inv.CharacterInventory.HandsSlot = null;
            inv.CharacterInventory.RecalculateStats();
        }

        private static ScenarioBuilder Rules(string id, string title) => Scenario.Define(id, title).Tags("rules");

        private static Vector2Int? Pos(JsonObj snap) => snap != null && snap.Get("pos") is Vector2Int p ? p : (Vector2Int?)null;

        private static bool HasCond(JsonObj snap, string cond) => snap != null && snap.Get("conds") is List<string> l && l.Contains(cond);

        private static int ActorInt(TraceView v, string key, string field)
        {
            TraceEvent a = v.Of("actor").FirstOrDefault(e => e.Str("key") == key);
            return a != null ? a.Int(field, int.MinValue) : int.MinValue;
        }

        /// <summary>The damage of the attack an 'aoo' event made (0 on a miss or when the attack line is missing).</summary>
        private static int AoODamage(TraceView v, TraceEvent aoo)
        {
            int seq = aoo.Int("attackSeq");
            TraceEvent atk = v.Of("attack").FirstOrDefault(e => e.Seq == seq);
            return atk != null && atk.Bool("hit") ? atk.Int("dmg") : 0;
        }

        // ── Movement AoOs (CMB-005, CMB-073, CMB-076) ──────────────────

        private static ScenarioDef MovementAoO(string id, string title, Step orcStep)
        {
            ScenarioBuilder b = Rules(id, title)
                .Covers("CMB-005", "CMB-073", "PHB p.137", "PHB p.143-144")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 4)), 10, 10, Control.Scripted)
                .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                .Initiative("fighter", "orc")
                .Turn("fighter", 1, Step.Pass())
                .Turn("orc", 1, orcStep);

            if (orcStep.Kind == StepKind.Move)
            {
                b.Expect("The orc's move is done", Expect.StepStatus("orc", 1, "Move", 0, "done"))
                 .Expect("Exactly one AoO by the fighter, for movement (PHB p.137)",
                     Expect.Count("aoo", e => e.Str("by") == "fighter" && e.Str("target") == "orc" && e.Str("trigger") == "movement", 1, 1))
                 .Expect("The AoO comes before the orc leaves its square (CMB-005)",
                     Expect.AoOBefore("fighter", "orc", e => e.Ev == "move" && e.Str("actor") == "orc"))
                 .Expect("No other AoO", Expect.Count("aoo", null, 1, 1));
            }
            else if (orcStep.Kind == StepKind.FiveFootStep)
            {
                b.Expect("The 5-foot step is done and ends at (12,10)", v =>
                    {
                        ExpectResult r = Expect.StepStatus("orc", 1, "FiveFootStep", 0, "done")(v);
                        if (!r.IsPass) return r;
                        Vector2Int? p = Pos(v.Final("orc"));
                        return p == new Vector2Int(12, 10) ? ExpectResult.Pass("orc at (12,10)") : ExpectResult.Fail("orc at " + p);
                    })
                 .Expect("A 5-foot step provokes no AoO (PHB p.144)", Expect.None("aoo", null));
            }
            else
            {
                b.Expect("The withdraw is done and ends at (16,10)", v =>
                    {
                        ExpectResult r = Expect.StepStatus("orc", 1, "Withdraw", 0, "done")(v);
                        if (!r.IsPass) return r;
                        Vector2Int? p = Pos(v.Final("orc"));
                        return p == new Vector2Int(16, 10) ? ExpectResult.Pass("orc at (16,10)") : ExpectResult.Fail("orc at " + p);
                    })
                 .Expect("Withdrawing from the only threatened square provokes nothing (PHB p.143)", Expect.None("aoo", null));
            }
            return b.Build();
        }

        /// <summary>
        /// GRID-001 (PHB p.143): a withdraw moves up to double speed, and leaving the start square provokes no AoO from
        /// a visible enemy. The mover at (10,10) withdraws 9 squares east, to (19,10), from the enemy at (9,10): beyond
        /// one move (30 ft for the hero, its kit's scale mail taken off; 30 ft for the barbarian orc, whose breastplate slows its 40 ft, PHB p.123, ITM-010; a fixture step checks the budget) and within the withdraw's double move, and only the start square
        /// is threatened. Scripted: an NPC orc through the NPC withdraw executor; Ui: a PC hero through the PC Withdraw
        /// button and click, which before the fix was cut to a single move and provoked on leaving the start square.
        /// </summary>
        private static ScenarioDef WithdrawFar(bool ui)
        {
            string mover = ui ? "hero" : "orc";
            string threat = ui ? "orc" : "fighter";
            var destination = new Vector2Int(19, 10);
            ScenarioBuilder b = Rules(ui ? "rules/movement-aoo-withdraw-far-ui" : "rules/movement-aoo-withdraw-far",
                    "Withdraw moves double speed and its first square provokes nothing (PHB p.143, GRID-001)"
                    + (ui ? ", through the PC buttons" : ""))
                .Covers("GRID-001", "PHB p.143", "PC_NPC_PARITY")
                .MaxRounds(1);
            if (ui)
                b.Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6)), 10, 10, Control.Ui)
                 .Npc("orc", "orc_berserker", 9, 10, Control.Scripted)
                 .Tweak("hero", c => { StripOffHand(c); StripArmor(c); SturdyDummy(c); });
            else
                b.Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 4)), 9, 10, Control.Scripted)
                 .Npc("orc", "orc_berserker", 10, 10, Control.Scripted)
                 .Tweak("orc", SturdyDummy);

            Step fixture = Step.Assert("fixture: 9 squares is beyond one move and within a withdraw, and the enemy has an AoO", ctx =>
            {
                int single = GameManager.Instance.GetCurrentMoveRangeSquares(ctx.Get(mover));
                CharacterController t = ctx.Get(threat);
                return single > 0 && single < 9 && single * 2 >= 9
                    && t.Stats.MaxAttacksOfOpportunity > t.Stats.AttacksOfOpportunityUsed;
            });
            b.Initiative(threat, mover)
             .Turn(threat, 1, Step.Pass())
             .Turn(mover, 1, fixture, Step.Withdraw(destination.x, destination.y));
            if (ui)
                b.Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"));

            b.Expect("The withdraw is done and ends at (19,10)", v =>
                {
                    ExpectResult r = Expect.All(Expect.StepStatus(mover, 1, "Withdraw", 0, "done"), Expect.AssertsPass())(v);
                    if (!r.IsPass) return r;
                    Vector2Int? p = Pos(v.Final(mover));
                    return p == destination ? ExpectResult.Pass("at (19,10)") : ExpectResult.Fail("at " + p);
                })
             .Expect("Withdrawing from the only threatened square provokes nothing (PHB p.143)", Expect.None("aoo", null));
            return b.Build();
        }

        /// <summary>
        /// GRID-021 (delegated RAW reading 2026-10-14; PHB p.143, DMG p.29): a Large withdrawer's whole starting space is
        /// "the square you start out in", not threatened by an enemy it can see for the whole withdraw. The Large mover
        /// based at (10,10) covers (10,10)-(11,11); the enemy at (11,9) threatens (10,10) and (11,10). Withdrawing 6
        /// squares west, the first step vacates (11,10) and the second (10,10): before the fix the second step provoked.
        /// Scripted: an NPC ogre (MM Large) through the NPC withdraw executor; Ui: a PC hero under Enlarge Person
        /// (PHB p.226) through the PC Withdraw button and click.
        /// </summary>
        private static ScenarioDef WithdrawLarge(bool ui)
        {
            string mover = ui ? "hero" : "ogre";
            string threat = ui ? "orc" : "fighter";
            var destination = new Vector2Int(4, 10);
            ScenarioBuilder b = Rules(ui ? "rules/movement-aoo-withdraw-large-ui" : "rules/movement-aoo-withdraw-large",
                    "A Large withdrawer's whole starting space provokes nothing from a visible enemy (PHB p.143, DMG p.29, GRID-021)"
                    + (ui ? ", through the PC buttons" : ""))
                .Covers("GRID-021", "PHB p.143", "DMG p.29", "PC_NPC_PARITY")
                .MaxRounds(1);
            if (ui)
                b.Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6)), 10, 10, Control.Ui)
                 .Npc("orc", "orc_berserker", 11, 9, Control.Scripted)
                 .Tweak("hero", c => { WithSizeSpell(DND35e.Identifiers.SpellNames.ENLARGE_PERSON)(c); SturdyDummy(c); });
            else
                b.Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 4)), 11, 9, Control.Scripted)
                 .Npc("ogre", "ogre", 10, 10, Control.Scripted)
                 .Tweak("ogre", SturdyDummy);

            Step fixture = Step.Assert("fixture: the mover is Large, the enemy threatens two starting-space squares and has an AoO", ctx =>
            {
                CharacterController m = ctx.Get(mover);
                CharacterController t = ctx.Get(threat);
                HashSet<Vector2Int> threatened = ThreatSystem.GetThreatenedSquares(t);
                return m.GetOccupiedSquares().Count == 4
                    && threatened.Contains(new Vector2Int(10, 10)) && threatened.Contains(new Vector2Int(11, 10))
                    && t.Stats.MaxAttacksOfOpportunity > t.Stats.AttacksOfOpportunityUsed
                    && m.CanVisuallyPerceive(t);
            });
            b.Initiative(threat, mover)
             .Turn(threat, 1, Step.Pass())
             .Turn(mover, 1, fixture, Step.Withdraw(destination.x, destination.y));
            if (ui)
                b.Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"));

            b.Expect("The mover is Large (fixture check)", ActorSize(mover, SizeCategory.Large))
             .Expect("The withdraw is done and ends at (4,10)", v =>
                {
                    ExpectResult r = Expect.All(Expect.StepStatus(mover, 1, "Withdraw", 0, "done"), Expect.AssertsPass())(v);
                    if (!r.IsPass) return r;
                    Vector2Int? p = Pos(v.Final(mover));
                    return p == destination ? ExpectResult.Pass("at (4,10)") : ExpectResult.Fail("at " + p);
                })
             .Expect("Leaving every square of the starting space provokes nothing from the visible enemy (GRID-021)", Expect.None("aoo", null));
            return b.Build();
        }

        /// <summary>
        /// GRID-001 review (PHB p.148): a mover may pass through an ally's square. The mover at (10,10) moves 3 squares
        /// east to (13,10); the straight path crosses its ally at (11,10), and the only enemy stands far away. The move
        /// ends at (13,10) one square at a time, and the ally stays put. Scripted: an NPC orc past a goblin through the NPC
        /// move executor; Ui: a PC hero past a fighter through the PC Move button and click, whose per-step executor
        /// treated every step as the destination, refused the ally's square and then jumped two squares.
        /// </summary>
        private static ScenarioDef MoveThroughAlly(bool ui)
        {
            string mover = ui ? "hero" : "orc";
            string ally = ui ? "ally" : "goblin";
            var destination = new Vector2Int(13, 10);
            var allySquare = new Vector2Int(11, 10);
            ScenarioBuilder b = Rules(ui ? "rules/movement-through-ally-ui" : "rules/movement-through-ally",
                    "A move passes through an ally's square (PHB p.148)" + (ui ? ", through the PC buttons" : ""))
                .Covers("GRID-001", "PHB p.148", "PC_NPC_PARITY")
                .MaxRounds(1);
            if (ui)
                b.Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6)), 10, 10, Control.Ui)
                 .Pc("ally", ActorSource.Stats(() => Fighter("Ally", 6)), allySquare.x, allySquare.y, Control.Idle)
                 .Npc("orc", "orc_berserker", 18, 3, Control.Scripted)
                 .Initiative("orc", "hero", "ally")
                 .Turn("orc", 1, Step.Pass())
                 .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"));
            else
                b.Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 4)), 18, 3, Control.Scripted)
                 .Npc("orc", "orc_berserker", 10, 10, Control.Scripted)
                 .Npc("goblin", "goblin", allySquare.x, allySquare.y, Control.Idle)
                 .Initiative("fighter", "orc", "goblin")
                 .Turn("fighter", 1, Step.Pass());

            b.Turn(mover, 1, Step.Move(destination.x, destination.y))
             .Expect("The move is done and ends at (13,10)", v =>
                {
                    ExpectResult r = Expect.StepStatus(mover, 1, "Move", 0, "done")(v);
                    if (!r.IsPass) return r;
                    Vector2Int? p = Pos(v.Final(mover));
                    return p == destination ? ExpectResult.Pass("at (13,10)") : ExpectResult.Fail("at " + p);
                })
             .Expect("The move is contiguous: each segment starts where the last ended, and the steps add up to 3 squares", v =>
                {
                    List<TraceEvent> moves = v.Moves(mover, 1);
                    if (moves.Count == 0) return ExpectResult.Fail("no move");
                    Vector2Int at = new Vector2Int(10, 10);
                    int squares = 0;
                    foreach (TraceEvent e in moves)
                    {
                        Vector2Int? from = e.Get("from") is Vector2Int f ? f : (Vector2Int?)null;
                        if (from != at) return ExpectResult.Fail("a segment starts at " + from + ", not " + at, e.Seq);
                        if (e.Get("to") is Vector2Int to) at = to;
                        squares += e.Int("sq");
                    }
                    if (ui && moves.Any(e => e.Int("sq") != 1))
                        return ExpectResult.Fail("the PC executor moves one square per step; a step of " + moves.First(e => e.Int("sq") != 1).Int("sq") + " squares is a jump",
                            moves.Select(e => e.Seq).ToArray());
                    return squares == 3 ? ExpectResult.Pass(moves.Count + " segment(s), 3 squares") : ExpectResult.Fail(squares + " squares in all");
                })
             .Expect("The ally stays in its square", v =>
                {
                    Vector2Int? p = Pos(v.Final(ally));
                    return p == allySquare ? ExpectResult.Pass("ally at (11,10)") : ExpectResult.Fail("ally at " + p);
                })
             .Expect("No AoO", Expect.None("aoo", null));
            return b.Build();
        }

        /// <summary>
        /// CMB-128 (owner ruling 2026-10-08; PHB p.138, p.92): moving out of more than one square threatened by the same
        /// opponent in the same round is one opportunity for that opponent, even across two move actions. The mover at
        /// (11,10) moves to (11,11), then on to (14,11) with its second move action. "reflexes" at (10,10) has Combat
        /// Reflexes (DEX 16: 4 AoOs a round) and threatens both (11,10) and (11,11): one movement AoO, in the first move,
        /// and none in the second. "guard" at (12,12) (no Combat Reflexes) threatens (11,11) but not (11,10): its first
        /// opportunity comes in the second move, so it takes one AoO there (the round record is per opponent). Scripted:
        /// an NPC orc through the NPC move executor; Ui: a PC hero through the PC Move button and the AoO prompt.
        /// </summary>
        private static ScenarioDef DoubleMoveAoOs(bool ui)
        {
            string mover = ui ? "hero" : "orc";
            ScenarioBuilder b = Rules(ui ? "rules/movement-aoo-double-move-ui" : "rules/movement-aoo-double-move",
                    "A double move out of one Combat Reflexes opponent's squares provokes it once a round (PHB p.138, CMB-128)"
                    + (ui ? ", through the PC buttons" : ""))
                .Covers("CMB-128", "PHB p.92", "PHB p.137", "PHB p.138", "PC_NPC_PARITY")
                .MaxRounds(1);
            if (ui)
                b.Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6)), 11, 10, Control.Ui)
                 .Npc("reflexes", "orc_berserker", 10, 10, Control.Scripted)
                 .Npc("guard", "orc_berserker", 12, 12, Control.Scripted)
                 .Tweak("hero", c => { StripOffHand(c); SturdyDummy(c); });
            else
                b.Pc("reflexes", ActorSource.Stats(() => Fighter("Reflexes", 4, "Combat Reflexes")), 10, 10, Control.Scripted)
                 .Pc("guard", ActorSource.Stats(() => Fighter("Guard", 4)), 12, 12, Control.Scripted)
                 .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                 .Tweak("orc", SturdyDummy);
            b.Tweak("reflexes", c =>
                {
                    c.Stats.DEX = 16;
                    if (!c.Stats.Feats.Contains("Combat Reflexes"))
                        c.Stats.Feats.Add("Combat Reflexes");
                })
             .Initiative("reflexes", "guard", mover)
             .Turn("reflexes", 1, Step.Pass())
             .Turn("guard", 1, Step.Pass());

            Step fixture = Step.Assert("fixture: the Combat Reflexes opponent has AoOs to spare this round", ctx =>
                ctx.Get("reflexes").Stats.MaxAttacksOfOpportunity >= 2 && ctx.Get("reflexes").Stats.AttacksOfOpportunityUsed == 0);
            if (ui)
                b.Turn("hero", 1, fixture, Step.Move(11, 11), Step.AnswerAoO(AoOAnswer.Proceed), Step.Move(14, 11), Step.AnswerAoO(AoOAnswer.Proceed))
                 .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"));
            else
                b.Turn("orc", 1, fixture, Step.Move(11, 11), Step.Move(14, 11));

            b.Expect("Both moves are done and the mover ends at (14,11)", v =>
                {
                    ExpectResult r = Expect.All(Expect.StepStatus(mover, 1, "Move", 0, "done"), Expect.StepStatus(mover, 1, "Move", 1, "done"), Expect.AssertsPass())(v);
                    if (!r.IsPass) return r;
                    if (ScenarioChecks.IsDownSnapshot(v.Final(mover))) return ExpectResult.Inconclusive("the mover was dropped");
                    Vector2Int? p = Pos(v.Final(mover));
                    return p == new Vector2Int(14, 11) ? ExpectResult.Pass("at (14,11)") : ExpectResult.Fail("at " + p);
                })
             .Expect("One movement AoO from the Combat Reflexes opponent, in the first move only (PHB p.138, CMB-128)", v =>
                {
                    List<TraceEvent> aoos = v.AoOs("reflexes", mover, "movement");
                    TraceEvent firstMove = v.Moves(mover).FirstOrDefault();
                    if (firstMove == null) return ExpectResult.Fail("no move by " + mover);
                    return aoos.Count == 1 && aoos[0].Seq < firstMove.Seq
                        ? ExpectResult.Pass("AoO #" + aoos[0].Seq + " before the first move #" + firstMove.Seq, aoos[0].Seq, firstMove.Seq)
                        : ExpectResult.Fail(aoos.Count + " movement AoOs", aoos.Select(e => e.Seq).Concat(new[] { firstMove.Seq }).ToArray());
                })
             .Expect("One movement AoO from the guard, in the second move: its own first opportunity this round", v =>
                {
                    List<TraceEvent> aoos = v.AoOs("guard", mover, "movement");
                    TraceEvent firstMove = v.Moves(mover).FirstOrDefault();
                    if (firstMove == null) return ExpectResult.Fail("no move by " + mover);
                    return aoos.Count == 1 && aoos[0].Seq > firstMove.Seq
                        ? ExpectResult.Pass("AoO #" + aoos[0].Seq + " after the first move #" + firstMove.Seq, aoos[0].Seq, firstMove.Seq)
                        : ExpectResult.Fail(aoos.Count + " movement AoOs", aoos.Select(e => e.Seq).Concat(new[] { firstMove.Seq }).ToArray());
                })
             .Expect("No other AoO", Expect.Count("aoo", null, 2, 2));
            return b.Build();
        }

        // ── Flanking (CMB-001) ──────────────────────────────────────────

        private static ScenarioDef Flanking(bool flanked)
        {
            string id = flanked ? "rules/flanking" : "rules/flanking-control";
            ScenarioBuilder b = Rules(id, flanked
                    ? "Opposite allies flank: +2 on attacks, AC unchanged, sneak attack (PHB p.153, p.50)"
                    : "Allies not opposite do not flank (control)")
                .Covers("CMB-001", "PHB p.153")
                .MaxRounds(1)
                .Pc("rogue", ActorSource.QuickStart("Rogue"), 8, 10, Control.Scripted)
                .Pc("fighter", ActorSource.QuickStart("Fighter"), flanked ? 10 : 9, flanked ? 10 : 11, Control.Scripted)
                .Npc("orc", "orc_berserker", 9, 10, Control.Scripted)
                // The orc acts first, so it is not flat-footed (no sneak attack from that).
                .Initiative("orc", "rogue", "fighter")
                .Turn("orc", 1, Step.Pass())
                .Turn("rogue", 1, Step.Attack("orc"))
                .Turn("fighter", 1, Step.Attack("orc"));

            b.Expect("Both attack the orc", v =>
            {
                bool rogue = v.Attacks("rogue", "orc", false).Count > 0, fighter = v.Attacks("fighter", "orc", false).Count > 0;
                return rogue && fighter ? ExpectResult.Pass("both attacked") : ExpectResult.Fail("rogue " + rogue + ", fighter " + fighter);
            });
            b.Expect("Every attack on the orc uses its setup AC (flanking changes no AC, CMB-001)", v =>
            {
                int ac = ActorInt(v, "orc", "ac");
                TraceEvent bad = v.Attacks(null, "orc", false).FirstOrDefault(e => e.Int("ac") != ac);
                return bad == null ? ExpectResult.Pass("AC " + ac) : ExpectResult.Fail("AC " + bad.Int("ac") + ", setup AC " + ac, bad.Seq);
            });
            if (flanked)
            {
                b.Expect("Every attack on the orc flanks with +2 (PHB p.153)", v =>
                {
                    List<TraceEvent> atk = v.Attacks(null, "orc", false);
                    TraceEvent bad = atk.FirstOrDefault(e => !e.Bool("flank") || e.Int("flankBonus") != 2);
                    return bad == null ? ExpectResult.Pass(atk.Count + " flanking attacks") : ExpectResult.Fail("flank " + bad.Get("flank") + " bonus " + bad.Get("flankBonus"), bad.Seq);
                });
                b.Expect("The rogue's hits add sneak attack (PHB p.50)", v =>
                {
                    List<TraceEvent> hits = v.Attacks("rogue", "orc", false).Where(e => e.Bool("hit")).ToList();
                    if (hits.Count == 0)
                        return ExpectResult.Inconclusive("the rogue did not hit");
                    TraceEvent bad = hits.FirstOrDefault(e => !e.Bool("sneak"));
                    return bad == null ? ExpectResult.Pass(hits.Count + " sneak hits") : ExpectResult.Fail("a hit without sneak attack", bad.Seq);
                });
            }
            else
            {
                b.Expect("No attack on the orc flanks", Expect.None("attack", e => e.Str("target") == "orc" && (e.Bool("flank") || e.Int("flankBonus") != 0)))
                 .Expect("No sneak attack without flanking or a flat-footed target", Expect.None("attack", e => e.Str("attacker") == "rogue" && e.Bool("sneak")));
            }
            return b.Build();
        }

        // ── Prone (CMB-074) ─────────────────────────────────────────────

        private static ScenarioDef ProneAiStandsUp()
        {
            return Rules("rules/prone-ai-stands", "A prone AI creature stands up as a move action and provokes (PHB p.144)")
                .Covers("CMB-074", "PHB p.144")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 4)), 10, 10, Control.Scripted)
                .Npc("orc", "orc_berserker", 11, 10, Control.Ai)
                .StartCondition("orc", CombatConditionType.Prone, -1)
                .Initiative("fighter", "orc")
                .Turn("fighter", 1, Step.Pass())
                .Expect("The orc's turn is an AI turn", Expect.Controller("orc", "ai"))
                .Expect("The fighter's AoO for standing up comes before Prone is removed (PHB p.144)", v =>
                {
                    TraceEvent aoo = v.AoOs("fighter", "orc", "standup").FirstOrDefault();
                    TraceEvent stand = v.Conds("orc", CombatConditionType.Prone).FirstOrDefault(e => !e.Bool("added"));
                    if (aoo == null)
                        return ExpectResult.Fail("no standup AoO by the fighter");
                    if (stand == null)
                        return ScenarioChecks.IsDownSnapshot(v.Final("orc")) ? ExpectResult.Inconclusive("the orc was dropped") : ExpectResult.Fail("the orc never stood up", aoo.Seq);
                    return aoo.Seq < stand.Seq ? ExpectResult.Pass("AoO #" + aoo.Seq + " before stand #" + stand.Seq, aoo.Seq, stand.Seq) : ExpectResult.Fail("AoO after the stand", aoo.Seq, stand.Seq);
                })
                .Build();
        }

        private static ScenarioDef ProneUiCrawl()
        {
            return Rules("rules/prone-ui-crawl", "A prone PC cannot move, crawls 5 ft as a move action and provokes (PHB p.143)")
                .Covers("CMB-074", "PHB p.143")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6)), 10, 10, Control.Ui)
                .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                .StartCondition("hero", CombatConditionType.Prone, -1)
                .Tweak("hero", StripOffHand)
                .Initiative("orc", "hero") // the orc acts first, so it is not flat-footed when the hero crawls (PHB p.137, CMB-028)
                .Turn("hero", 1, Step.Move(10, 13), Step.Crawl(9, 10), Step.AnswerAoO(AoOAnswer.Proceed))
                .Turn("orc", 1, Step.Pass())
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("Move while prone is refused", Expect.StepStatus("hero", 1, "Move", 0, "refused"))
                .Expect("The crawl is done", Expect.StepStatus("hero", 1, "Crawl", 0, "done"))
                .Expect("Exactly one move of 1 square by the hero", Expect.Count("move", e => e.Str("actor") == "hero" && e.Int("sq") == 1, 1, 1))
                .Expect("No other move by the hero", Expect.Count("move", e => e.Str("actor") == "hero", 1, 1))
                .Expect("The orc's movement AoO comes before the crawl (PHB p.143)",
                    v =>
                    {
                        TraceEvent aoo = v.AoOs("orc", "hero", "movement").FirstOrDefault();
                        TraceEvent mv = v.Moves("hero").FirstOrDefault();
                        if (aoo == null) return ExpectResult.Fail("no movement AoO by the orc");
                        if (mv == null) return ExpectResult.Inconclusive("no crawl move");
                        return aoo.Seq < mv.Seq ? ExpectResult.Pass("AoO before the crawl", aoo.Seq, mv.Seq) : ExpectResult.Fail("AoO after the crawl", aoo.Seq, mv.Seq);
                    })
                .Expect("The hero is still prone at the end of its turn, with the move action spent", v =>
                {
                    TraceEvent end = v.Of("turn_end").FirstOrDefault(e => e.Str("actor") == "hero");
                    if (end == null) return ExpectResult.Fail("no turn_end for the hero");
                    JsonObj econ = end.Get("econ") as JsonObj;
                    bool moveUsed = econ != null && econ.Get("move") is bool m && m;
                    JsonObj snap = (end.Get("diff") as List<JsonObj>)?.FirstOrDefault(o => o.Get("k") as string == "hero") ?? v.Final("hero");
                    if (!HasCond(snap, "Prone")) return ExpectResult.Fail("the hero is not prone", end.Seq);
                    return moveUsed ? ExpectResult.Pass("prone, move used", end.Seq) : ExpectResult.Fail("move action not spent", end.Seq);
                })
                .Build();
        }

        private static ScenarioDef ProneScriptedMove()
        {
            return Rules("rules/prone-scripted-move", "A prone creature that does not stand cannot take ordinary movement (PHB p.143)")
                .Covers("CMB-074", "PHB p.143")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 4)), 5, 10, Control.Scripted)
                .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                .StartCondition("orc", CombatConditionType.Prone, -1)
                .Initiative("fighter", "orc")
                .Turn("fighter", 1, Step.Pass())
                .Turn("orc", 1, Step.Move(15, 10))
                .Expect("The move is refused", Expect.StepStatus("orc", 1, "Move", 0, "refused"))
                .Expect("The orc does not move", Expect.None("move", e => e.Str("actor") == "orc"))
                .Expect("The orc is still prone", v => HasCond(v.Final("orc"), "Prone") ? ExpectResult.Pass("prone") : ExpectResult.Fail("not prone"))
                .Build();
        }

        // ── NPC casting while threatened (SPL-006) ──────────────────────

        /// <summary>
        /// The adept casting Magic Missile next to (or away from) a fighter. Without <paramref name="forceNormal"/> the
        /// AI runs it and (Concentration +5 against DC 16, 50%) casts defensively. <paramref name="forceNormal"/> lowers
        /// its CON to 6, so its Concentration (caster level + CON, CharacterStats.GetSpellcastingConcentrationBonus) is
        /// +3, a 40% chance, below the 50% AISpellcastingStrategist.ShouldCastDefensively wants, so the cast is a
        /// normal one and must provoke. Left to the AI that adept retreats first (Play mode 2026-10-07: it withdrew
        /// on every seed), so in that variant it is Scripted and casts in round 1 through the NPC cast executor
        /// (TryNPCPerformSpellCast, the same ResolveNPCSpellcastProvocation decision).
        /// </summary>
        private static ScenarioDef NpcCast(bool adjacent, bool forceNormal)
        {
            string id = !adjacent ? "rules/npc-cast-unthreatened" : forceNormal ? "rules/npc-cast-threatened-normal" : "rules/npc-cast-threatened";
            string title = !adjacent ? "An unthreatened NPC cast provokes nothing (control)"
                : forceNormal ? "An NPC that does not cast defensively provokes an AoO before its spell (PHB p.140)"
                : "An NPC casting while threatened provokes unless it casts defensively (PHB p.140)";
            ScenarioBuilder b = Rules(id, title)
                .Covers("SPL-006", "PHB p.140", "PHB p.69-70")
                .MaxRounds(2)
                .Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 4)), adjacent ? 10 : 4, 10, Control.Scripted)
                .Npc("adept", "arcane_missile_adept", 11, 10, forceNormal ? Control.Scripted : Control.Ai)
                .Initiative("fighter", "adept")
                .Turn("fighter", 0, Step.Pass());
            if (forceNormal)
                b.Tweak("adept", c => c.Stats.CON = 6)
                 .MaxRounds(1)
                 .Turn("adept", 1, Step.Cast(DND35e.Identifiers.SpellNames.MAGIC_MISSILE, "fighter"))
                 .Expect("The cast step ran", Expect.StepStatus("adept", 1, "Cast", 0, "done"));

            if (adjacent)
            {
                if (forceNormal)
                    b.Expect("A normal threatened cast happened (the branch this variant exists for)", v =>
                    {
                        TraceEvent normal = v.Casts("adept").FirstOrDefault(e => e.Int("threateners") >= 1 && !e.Bool("defensive"));
                        if (normal != null)
                            return ExpectResult.Pass("normal cast #" + normal.Seq, normal.Seq);
                        return v.Casts("adept").Any(e => e.Int("threateners") >= 1)
                            ? ExpectResult.Fail("every threatened cast was defensive (the CON tweak no longer forces the normal branch)")
                            : ExpectResult.Inconclusive("the adept never cast while threatened");
                    });
                b.Expect("Each threatened cast: an AoO for the spell before it unless cast defensively, none when defensive", v =>
                {
                    List<TraceEvent> casts = v.Casts("adept").Where(e => e.Int("threateners") >= 1).ToList();
                    if (casts.Count == 0)
                        return ExpectResult.Inconclusive("the adept never cast while threatened (it may have moved away first)");
                    var branches = new List<string>();
                    foreach (TraceEvent c in casts)
                    {
                        TraceEvent turn = v.Of("turn_start").LastOrDefault(e => e.Seq < c.Seq);
                        int from = turn != null ? turn.Seq : 0;
                        List<TraceEvent> aoos = v.AoOs("fighter", "adept", "spellcast").Where(e => e.Seq > from && e.Seq < c.Seq).ToList();
                        bool defensive = c.Bool("defensive");
                        branches.Add(defensive ? "defensive" : "normal");
                        if (defensive && aoos.Count > 0)
                            return ExpectResult.Fail("a defensive cast provoked", aoos[0].Seq, c.Seq);
                        if (!defensive && aoos.Count == 0)
                            return ExpectResult.Fail("a normal threatened cast provoked no spellcast AoO", c.Seq);
                    }
                    return ExpectResult.Pass(string.Join(",", branches));
                });
            }
            else
            {
                b.Expect("No threatened cast", Expect.None("threatened_cast", e => e.Int("threateners") >= 1))
                 .Expect("No spellcast AoO", Expect.None("aoo", e => e.Str("trigger") == "spellcast"));
            }
            return b.Build();
        }

        // ── Maneuvers (CMB-014, CMB-076, CMB-079, CMB-098, CMB-102) ─────

        /// <summary>
        /// A scripted fighter 6 (+6/+1) trips an orc berserker. Without Improved Trip the orc's AoO comes first (PHB
        /// p.158). <paramref name="improved"/> with <paramref name="succeed"/>: the trip is followed by the fighter's
        /// Attack step, so the Improved Trip attack (PHB p.96) must come right after the trip at the trip's bonus
        /// (+6), and the Attack step's one attack is the second iterative (+1): 2 attacks, 5 apart, so the follow-up
        /// spent no step. A failed trip (opposed check 2 against 18) lets the AI-run orc trip back; the forced
        /// counter-trip dice (18 against 2) make it land, so the fighter ends prone (CMB-079).
        /// </summary>
        private static ScenarioDef Trip(string id, string title, bool improved, bool succeed)
        {
            ScenarioBuilder b = Rules(id, title)
                .Covers("CMB-014", "CMB-076", "CMB-079", "PHB p.158")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => improved ? Fighter("Fighter", 6, "Improved Trip") : Fighter("Fighter", 6)), 10, 10, Control.Scripted)
                .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                .Tweak("orc", SturdyDummy)
                .Initiative("orc", "fighter") // the orc acts first, so it is not flat-footed and can make its AoO (PHB p.137, CMB-028)
                .Force(20, 20, "Trip touch attack")
                .Force(20, succeed ? 18 : 2, "Trip Strength check")
                .Force(20, succeed ? 2 : 18, "Trip defense check")
                .Force(20, 18, "Counter-trip check")
                .Force(20, 2, "Counter-trip resist check")
                .Turn("orc", 1, Step.Pass())
                .Expect("The trip step is done", Expect.StepStatus("fighter", 1, "Maneuver", 0, "done"));

            if (improved && succeed)
                b.Turn("fighter", 1, Step.Maneuver(SpecialAttackType.Trip, "orc"), Step.Attack("orc"));
            else
                b.Turn("fighter", 1, Step.Maneuver(SpecialAttackType.Trip, "orc"));

            if (improved)
                b.Expect("Improved Trip provokes no AoO (PHB p.96)", Expect.None("aoo", e => e.Str("trigger") == "maneuver"));
            else
                b.Expect("The trip provokes the orc's AoO first (PHB p.158, CMB-076)",
                    Expect.AoOBefore("orc", "fighter", e => e.Ev == "maneuver" && e.Str("by") == "fighter"));

            if (succeed)
            {
                b.Expect("The trip succeeds and the orc is prone", v =>
                {
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.Trip).FirstOrDefault();
                    if (m == null) return ExpectResult.Fail("no trip");
                    if (!m.Bool("success")) return ExpectResult.Fail("trip failed", m.Seq);
                    return HasCond(v.Final("orc"), "Prone") ? ExpectResult.Pass("orc prone", m.Seq) : ExpectResult.Fail("orc not prone", m.Seq);
                });
                b.Expect("No counter-trip after a trip that lands (PHB p.158)", Expect.None("maneuver", e => e.Bool("counter")));
                if (improved)
                {
                    b.Expect("Improved Trip: an immediate attack on the tripped orc at the trip's bonus, and the next iterative still follows (PHB p.96)", v =>
                    {
                        TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.Trip).FirstOrDefault();
                        if (m == null) return ExpectResult.Fail("no trip");
                        List<TraceEvent> attacks = v.Attacks("fighter", "orc", false, 1);
                        int[] seqs = attacks.Select(e => e.Seq).ToArray();
                        if (attacks.Count != 2) return ExpectResult.Fail(attacks.Count + " attacks (expected the follow-up and the +1 iterative)", seqs);
                        if (attacks[0].Seq < m.Seq) return ExpectResult.Fail("an attack came before the trip", seqs);
                        TraceEvent stepDone = v.Steps("fighter", "Attack", 1).FirstOrDefault();
                        if (stepDone != null && stepDone.Seq < attacks[0].Seq) return ExpectResult.Fail("the follow-up came after the Attack step", seqs);
                        int gap = attacks[0].Int("mod") - attacks[1].Int("mod");
                        return gap == 5
                            ? ExpectResult.Pass("follow-up mod " + attacks[0].Int("mod") + ", next iterative " + attacks[1].Int("mod"), seqs)
                            : ExpectResult.Fail("mods " + attacks[0].Int("mod") + ", " + attacks[1].Int("mod") + " (gap " + gap + ", expected 5)", seqs);
                    });
                    b.Expect("The Attack step after the trip is done", Expect.StepStatus("fighter", 1, "Attack", 0, "done"));
                }
                else
                {
                    b.Expect("Without Improved Trip no attack follows the trip", Expect.None("attack", e => e.Str("by") == "fighter"));
                }
            }
            else
            {
                b.Expect("The trip fails and the orc stays standing", v =>
                {
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.Trip).FirstOrDefault();
                    if (m == null) return ExpectResult.Fail("no trip");
                    return !m.Bool("success") && !HasCond(v.Final("orc"), "Prone") ? ExpectResult.Pass("failed", m.Seq) : ExpectResult.Fail("success " + m.Get("success"), m.Seq);
                });
                b.Expect("After the failed trip the AI-run orc trips the fighter back at once: no touch attack, no AoO, fighter prone (PHB p.158)", v =>
                {
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.Trip).FirstOrDefault();
                    TraceEvent counter = v.Maneuvers("orc", SpecialAttackType.Trip).FirstOrDefault(e => e.Bool("counter"));
                    if (m == null) return ExpectResult.Fail("no trip");
                    if (counter == null) return ExpectResult.Fail("no counter-trip by the orc", m.Seq);
                    if (counter.Seq < m.Seq) return ExpectResult.Fail("counter-trip before the trip", m.Seq, counter.Seq);
                    if (counter.Str("target") != "fighter") return ExpectResult.Fail("counter-trip target " + counter.Str("target"), counter.Seq);
                    if (counter.Bool("consumed")) return ExpectResult.Fail("the counter-trip spent an action", counter.Seq);
                    if (v.AoOs("fighter", "orc").Any(e => e.Seq > m.Seq)) return ExpectResult.Fail("the counter-trip provoked an AoO", counter.Seq);
                    if (v.Of("dice").Any(e => e.Str("ctx") == "Trip touch attack" && e.Seq > m.Seq)) return ExpectResult.Fail("the counter-trip rolled a touch attack", counter.Seq);
                    if (!counter.Bool("success")) return ExpectResult.Fail("counter-trip failed with forced dice", counter.Seq);
                    return HasCond(v.Final("fighter"), "Prone")
                        ? ExpectResult.Pass("orc trips back, fighter prone", m.Seq, counter.Seq)
                        : ExpectResult.Fail("fighter not prone", counter.Seq);
                });
                b.Expect("No Improved Trip attack after a failed trip", Expect.None("attack", e => e.Str("by") == "fighter"));
            }
            return b.Build();
        }

        /// <summary>
        /// The counter-trip prompt (PHB p.158, CMB-079): a scripted orc trips a Ui hero (controllable) and loses the opposed
        /// check, so the hero is asked whether it trips back. The runner answers as the scenario says (Trip Back, or
        /// Decline with <paramref name="tripBack"/> false); the orc's Maneuver step settles only after the answer. With
        /// Trip Back the forced dice make the hero's counter-trip land and the orc ends prone; with Decline nothing follows.
        /// </summary>
        internal static ScenarioDef CounterTripUi(bool tripBack)
        {
            ScenarioBuilder b = Rules(tripBack ? "rules/maneuver-trip-counter-ui" : "rules/maneuver-trip-counter-ui-decline",
                    tripBack
                        ? "A controllable defender is asked after a failed trip and trips back (PHB p.158, CMB-079)"
                        : "A controllable defender is asked after a failed trip and declines (PHB p.158, CMB-079)")
                .Covers("CMB-079", "PHB p.158", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6)), 10, 10, Control.Ui)
                .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                .Tweak("hero", StripOffHand)
                .Tweak("orc", SturdyDummy)
                .Initiative("orc", "hero")
                .CounterTripAnswer("hero", tripBack)
                .Force(20, 20, "Trip touch attack")
                .Force(20, 2, "Trip Strength check")
                .Force(20, 18, "Trip defense check")
                .Force(20, 18, "Counter-trip check")
                .Force(20, 2, "Counter-trip resist check")
                .Turn("orc", 1, Step.Maneuver(SpecialAttackType.Trip, "hero"))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The orc's trip step is done", Expect.StepStatus("orc", 1, "Maneuver", 0, "done"))
                .Expect("The orc's trip fails and the hero stays standing", v =>
                {
                    TraceEvent m = v.Maneuvers("orc", SpecialAttackType.Trip).FirstOrDefault(e => !e.Bool("counter"));
                    if (m == null) return ExpectResult.Fail("no trip by the orc");
                    return !m.Bool("success") && !HasCond(v.Final("hero"), "Prone") ? ExpectResult.Pass("trip failed", m.Seq) : ExpectResult.Fail("success " + m.Get("success"), m.Seq);
                })
                .Expect("The hero's counter-trip prompt was answered " + (tripBack ? "Trip Back" : "Decline"), v =>
                {
                    List<TraceEvent> notes = v.Of("note").Where(e => e.Str("text").StartsWith("counter-trip prompt for hero", StringComparison.Ordinal)).ToList();
                    if (notes.Count != 1) return ExpectResult.Fail(notes.Count + " counter-trip prompts for the hero", notes.Select(e => e.Seq).ToArray());
                    string expected = tripBack ? "answered TripBack" : "answered Decline";
                    return notes[0].Str("text").Contains(expected) ? ExpectResult.Pass(notes[0].Str("text"), notes[0].Seq) : ExpectResult.Fail(notes[0].Str("text"), notes[0].Seq);
                });

            if (tripBack)
                b.Expect("The hero trips the orc back before the orc's step settles: orc prone (PHB p.158)", v =>
                {
                    TraceEvent counter = v.Maneuvers("hero", SpecialAttackType.Trip).FirstOrDefault(e => e.Bool("counter"));
                    TraceEvent step = v.Steps("orc", "Maneuver", 1).FirstOrDefault();
                    if (counter == null) return ExpectResult.Fail("no counter-trip by the hero");
                    if (step != null && step.Seq < counter.Seq) return ExpectResult.Fail("the orc's step settled before the answer", step.Seq, counter.Seq);
                    if (!counter.Bool("success")) return ExpectResult.Fail("counter-trip failed with forced dice", counter.Seq);
                    return HasCond(v.Final("orc"), "Prone") ? ExpectResult.Pass("orc prone", counter.Seq) : ExpectResult.Fail("orc not prone", counter.Seq);
                });
            else
                b.Expect("Declined: no counter-trip, the orc stays standing", v =>
                {
                    if (v.Maneuvers("hero", SpecialAttackType.Trip).Any())
                        return ExpectResult.Fail("the hero tripped after declining");
                    return !HasCond(v.Final("orc"), "Prone") ? ExpectResult.Pass("no counter-trip") : ExpectResult.Fail("orc prone");
                });
            return b.Build();
        }

        /// <summary>
        /// The counter-trip prompt during an AI turn (PHB p.158, CMB-079): an AI-run orc (Humanoid profile, BAB raised to
        /// +6 so it has +6/+1 iteratives, no typed steps) trips a Ui hero who makes no attacks of opportunity, so the trip
        /// provokes nothing without Improved Trip. The trip loses the opposed check, the NPC attack loop suspends while the
        /// hero's prompt is open, and the runner answers it (Trip Back, or Decline with <paramref name="tripBack"/> false).
        /// The loop then resumes: the orc makes its remaining +1 iterative and its turn ends. Since batch 14 step 9 the
        /// maneuver scorer (AI-035) decides each step, so the hero is built for one trip and then a swing: natural armor +19
        /// (AC 33, touch AC 11) leaves the orc's first swing (+13 in all, its masterwork greataxe included) a natural 20 while a prone hero would be hit on a 16, so the first
        /// step's trip is worth more than its swing; Str 3 makes the hero's own threat small, so at the last step, where only
        /// that threat is left to gain, the swing wins (no turn memory decides it, AI-060).
        /// </summary>
        private static ScenarioDef CounterTripUiAi(bool tripBack)
        {
            ScenarioBuilder b = Rules(tripBack ? "rules/maneuver-trip-counter-ui-ai" : "rules/maneuver-trip-counter-ui-ai-decline",
                    tripBack
                        ? "An AI tripper's attack loop waits for the hero's counter-trip answer (Trip Back), then resumes (PHB p.158, CMB-079)"
                        : "An AI tripper's attack loop waits for the hero's counter-trip answer (Decline), then resumes (PHB p.158, CMB-079)")
                .Information(InformationMode.Open) // under fair information the odds go by what a fighter looks like, not by its true terms (batch 17 step 20b)
                .Covers("CMB-079", "PHB p.158", "PC_NPC_PARITY", "AI-035")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6)), 10, 10, Control.Ui)
                .Npc("orc", "orc_berserker", 11, 10, Control.Ai)
                .Profile("orc", () => DND35.AI.AIProfile.CreateRuntime<DND35.AI.Profiles.HumanoidAIProfile>())
                .Tweak("hero", c => { StripOffHand(c); SturdyDummyWithoutAoO(c); c.Stats.STR = 3; c.Stats.NaturalArmorBonus += 19; })
                .Tweak("orc", c => { SturdyDummy(c); c.Stats.BaseAttackBonusOverride = 6; })
                .Initiative("orc", "hero")
                .CounterTripAnswer("hero", tripBack)
                .Force(20, 20, "Trip touch attack")
                .Force(20, 2, "Trip Strength check")
                .Force(20, 18, "Trip defense check")
                .Force(20, 18, "Counter-trip check")
                .Force(20, 2, "Counter-trip resist check")
                .Expect("The orc's turn is an AI turn", Expect.Controller("orc", "ai"))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The hero makes no AoO, so the trip provokes nothing (fixture check)", Expect.None("aoo", e => e.Str("by") == "hero"))
                .Expect("The orc trips once and the trip fails; its last step is a swing (the scorer, AI-035)", v =>
                {
                    List<TraceEvent> ms = v.Maneuvers("orc").Where(e => e.Round == 1 && !e.Bool("counter")).ToList();
                    if (ms.Count != 1) return ExpectResult.Fail(ms.Count + " maneuvers by the orc", ms.Select(e => e.Seq).ToArray());
                    if (!(ms[0].Get("type") is SpecialAttackType t) || t != SpecialAttackType.Trip) return ExpectResult.Fail("maneuver " + ms[0].Get("type"), ms[0].Seq);
                    return !ms[0].Bool("success") ? ExpectResult.Pass("one failed trip", ms[0].Seq) : ExpectResult.Fail("the trip landed", ms[0].Seq);
                })
                .Expect("Exactly one counter-trip prompt, answered " + (tripBack ? "Trip Back" : "Decline"), v =>
                {
                    List<TraceEvent> notes = v.Of("note").Where(e => e.Str("text").StartsWith("counter-trip prompt for hero", StringComparison.Ordinal)).ToList();
                    if (notes.Count != 1) return ExpectResult.Fail(notes.Count + " counter-trip prompts for the hero", notes.Select(e => e.Seq).ToArray());
                    string expected = tripBack ? "answered TripBack" : "answered Decline";
                    return notes[0].Str("text").Contains(expected) ? ExpectResult.Pass(notes[0].Str("text"), notes[0].Seq) : ExpectResult.Fail(notes[0].Str("text"), notes[0].Seq);
                })
                .Expect("No orc attack while the prompt is open; after the answer the orc makes its remaining iterative, and its turn ends after that", v =>
                {
                    TraceEvent trip = v.Maneuvers("orc", SpecialAttackType.Trip).FirstOrDefault(e => !e.Bool("counter"));
                    TraceEvent note = v.Of("note").FirstOrDefault(e => e.Str("text").StartsWith("counter-trip prompt for hero", StringComparison.Ordinal));
                    if (trip == null || note == null) return ExpectResult.Fail("no trip or no prompt");
                    List<TraceEvent> attacks = v.Attacks("orc", "hero", false, 1);
                    int[] seqs = attacks.Select(e => e.Seq).ToArray();
                    if (attacks.Any(e => e.Seq > trip.Seq && e.Seq < note.Seq)) return ExpectResult.Fail("the orc attacked while the prompt was open", seqs);
                    List<TraceEvent> after = attacks.Where(e => e.Seq > note.Seq).ToList();
                    if (after.Count != 1) return ExpectResult.Fail(after.Count + " orc attacks after the answer (expected the +1 iterative)", seqs);
                    TraceEvent end = v.Of("turn_end").FirstOrDefault(e => e.Str("actor") == "orc" && e.Round == 1);
                    if (end == null) return ExpectResult.Fail("the orc's turn never ended", seqs);
                    return end.Seq > after[0].Seq
                        ? ExpectResult.Pass("trip " + trip.Seq + ", answer " + note.Seq + ", attack " + after[0].Seq + ", turn end " + end.Seq, trip.Seq, note.Seq, after[0].Seq, end.Seq)
                        : ExpectResult.Fail("the turn ended before the attack", after[0].Seq, end.Seq);
                })
                .Expect("The hero's own turn follows the orc's", v =>
                    v.Of("turn_start").Any(e => e.Str("actor") == "hero" && e.Round == 1)
                        ? ExpectResult.Pass("hero turn started")
                        : ExpectResult.Fail("no hero turn"));

            if (tripBack)
                b.Expect("The hero trips the orc back before the orc's next attack: orc prone (PHB p.158)", v =>
                {
                    List<TraceEvent> counters = v.Maneuvers("hero", SpecialAttackType.Trip).Where(e => e.Bool("counter")).ToList();
                    if (counters.Count != 1) return ExpectResult.Fail(counters.Count + " counter-trips by the hero", counters.Select(e => e.Seq).ToArray());
                    TraceEvent counter = counters[0];
                    if (!counter.Bool("success")) return ExpectResult.Fail("counter-trip failed with forced dice", counter.Seq);
                    if (v.Attacks("orc", "hero", false, 1).Any(e => e.Seq < counter.Seq && e.Seq > v.Maneuvers("orc", SpecialAttackType.Trip).First().Seq))
                        return ExpectResult.Fail("an orc attack came between its trip and the counter-trip", counter.Seq);
                    return HasCond(v.Final("orc"), "Prone") ? ExpectResult.Pass("orc prone", counter.Seq) : ExpectResult.Fail("orc not prone", counter.Seq);
                });
            else
                b.Expect("Declined: no counter-trip, the orc stays standing", v =>
                {
                    if (v.Maneuvers("hero", SpecialAttackType.Trip).Any())
                        return ExpectResult.Fail("the hero tripped after declining");
                    return !HasCond(v.Final("orc"), "Prone") ? ExpectResult.Pass("no counter-trip") : ExpectResult.Fail("orc prone");
                });
            return b.Build();
        }

        /// <summary>
        /// The trip size limit (PHB p.158, CMB-079): a Small halfling fighter cannot trip a Large ogre (two categories
        /// larger); the attempt is refused before any cost or AoO. The same fighter may trip a Medium orc (one larger);
        /// that touch attack is forced to a natural 1, so only the attempt is checked.
        /// </summary>
        private static ScenarioDef TripSize()
        {
            return Rules("rules/maneuver-trip-size", "Only a creature at most one size category larger can be tripped (PHB p.158, CMB-079)")
                .Covers("CMB-079", "PHB p.158")
                .MaxRounds(1)
                .Pc("halfling", ActorSource.Stats(() => FighterOfRace("Halfling", "Halfling")), 10, 10, Control.Scripted)
                .Npc("ogre", "ogre", 11, 10, Control.Scripted)
                .Npc("orc", "orc_berserker", 9, 10, Control.Scripted)
                .Tweak("ogre", SturdyDummy)
                .Tweak("orc", SturdyDummy)
                .Initiative("halfling", "ogre", "orc")
                .Force(20, 1, "Trip touch attack", -1)
                .Turn("halfling", 1, Step.Maneuver(SpecialAttackType.Trip, "ogre"), Step.Maneuver(SpecialAttackType.Trip, "orc"))
                .Turn("ogre", 1, Step.Pass())
                .Turn("orc", 1, Step.Pass())
                .Expect("The halfling is Small and the ogre Large (fixture check)", v =>
                    v.Of("actor").Any(e => e.Str("key") == "halfling" && Convert.ToString(e.Get("size")) == "Small")
                    && v.Of("actor").Any(e => e.Str("key") == "ogre" && Convert.ToString(e.Get("size")) == "Large")
                        ? ExpectResult.Pass("Small vs Large")
                        : ExpectResult.Fail("sizes " + string.Join(", ", v.Of("actor").Select(e => e.Str("key") + "=" + Convert.ToString(e.Get("size"))))))
                .Expect("The trip of the Large ogre is refused", Expect.StepStatus("halfling", 1, "Maneuver", 0, "refused"))
                .Expect("No trip of the ogre and no AoO by it", v =>
                    !v.Maneuvers("halfling").Any(e => e.Str("target") == "ogre") && !v.AoOs("ogre").Any()
                        ? ExpectResult.Pass("refused before any cost or AoO")
                        : ExpectResult.Fail("the ogre was tripped at or made an AoO"))
                .Expect("The trip of the Medium orc is attempted", Expect.StepStatus("halfling", 1, "Maneuver", 1, "done"))
                .Expect("The orc trip is the halfling's only maneuver, and it spent the standard action", v =>
                {
                    List<TraceEvent> ms = v.Maneuvers("halfling");
                    return ms.Count == 1 && ms[0].Str("target") == "orc"
                        ? ExpectResult.Pass("one trip, at the orc", ms[0].Seq)
                        : ExpectResult.Fail(ms.Count + " maneuvers", ms.Select(e => e.Seq).ToArray());
                })
                .Build();
        }

        /// <summary>
        /// Any defender may trip back after a failed trip, whatever its side (owner ruling 2026-10-08, CMB-136; PHB p.158
        /// names no side). <paramref name="ui"/>: a scripted fighter trips its controllable ally, the Ui hero, and loses the
        /// opposed check; the hero is asked like any defender, the runner answers Trip Back and the forced counter-trip
        /// lands. Otherwise a scripted orc trips its AI-run orc ally: the rule allows the counter-trip, and the AI default
        /// (AIProfile.DefaultShouldCounterTrip) declines it against an ally, so nothing follows but the decline line.
        /// </summary>
        private static ScenarioDef CounterTripAlly(bool ui)
        {
            ScenarioBuilder b = Rules(ui ? "rules/maneuver-trip-counter-ally-ui" : "rules/maneuver-trip-counter-ally-ai",
                    ui
                        ? "A controllable defender tripped by an ally is asked and trips back (PHB p.158, CMB-136)"
                        : "An AI-run defender tripped by an ally may trip back but declines (PHB p.158, CMB-136)")
                .Covers("CMB-136", "PHB p.158", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Force(20, 20, "Trip touch attack")
                .Force(20, 2, "Trip Strength check")
                .Force(20, 18, "Trip defense check")
                .Force(20, 18, "Counter-trip check")
                .Force(20, 2, "Counter-trip resist check");

            if (ui)
            {
                b.Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6)), 10, 10, Control.Ui)
                    .Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 6)), 11, 10, Control.Scripted)
                    .Npc("orc", "orc_berserker", 16, 16, Control.Scripted)
                    .Tweak("hero", StripOffHand)
                    .Tweak("fighter", SturdyDummy)
                    .Initiative("fighter", "hero", "orc")
                    .CounterTripAnswer("hero", true)
                    .Turn("fighter", 1, Step.Maneuver(SpecialAttackType.Trip, "hero"))
                    .Turn("orc", 1, Step.Pass())
                    .Expect("The fighter's trip of its ally is attempted", Expect.StepStatus("fighter", 1, "Maneuver", 0, "done"))
                    .Expect("The fighter's trip fails and the hero stays standing", v =>
                    {
                        TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.Trip).FirstOrDefault(e => !e.Bool("counter"));
                        if (m == null) return ExpectResult.Fail("no trip by the fighter");
                        return !m.Bool("success") && !HasCond(v.Final("hero"), "Prone") ? ExpectResult.Pass("trip failed", m.Seq) : ExpectResult.Fail("success " + m.Get("success"), m.Seq);
                    })
                    .Expect("The hero is asked although the tripper is its ally, once, answered Trip Back", v =>
                    {
                        List<TraceEvent> notes = v.Of("note").Where(e => e.Str("text").StartsWith("counter-trip prompt for hero", StringComparison.Ordinal)).ToList();
                        if (notes.Count != 1) return ExpectResult.Fail(notes.Count + " counter-trip prompts for the hero", notes.Select(e => e.Seq).ToArray());
                        return notes[0].Str("text").Contains("answered TripBack") ? ExpectResult.Pass(notes[0].Str("text"), notes[0].Seq) : ExpectResult.Fail(notes[0].Str("text"), notes[0].Seq);
                    })
                    .Expect("The hero trips its ally back: no touch attack, fighter prone (PHB p.158)", v =>
                    {
                        TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.Trip).FirstOrDefault(e => !e.Bool("counter"));
                        TraceEvent counter = v.Maneuvers("hero", SpecialAttackType.Trip).FirstOrDefault(e => e.Bool("counter"));
                        if (m == null || counter == null) return ExpectResult.Fail("no trip or no counter-trip");
                        if (counter.Str("target") != "fighter") return ExpectResult.Fail("counter-trip target " + counter.Str("target"), counter.Seq);
                        if (v.Of("dice").Count(e => e.Str("ctx") == "Trip touch attack") != 1) return ExpectResult.Fail("the counter-trip rolled a touch attack", counter.Seq);
                        if (!counter.Bool("success")) return ExpectResult.Fail("counter-trip failed with forced dice", counter.Seq);
                        return HasCond(v.Final("fighter"), "Prone") ? ExpectResult.Pass("fighter prone", m.Seq, counter.Seq) : ExpectResult.Fail("fighter not prone", counter.Seq);
                    });
            }
            else
            {
                b.Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 6)), 6, 10, Control.Scripted)
                    .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                    .Npc("orc2", "orc_berserker", 12, 10, Control.Scripted)
                    .Tweak("orc", SturdyDummy)
                    .Tweak("orc2", SturdyDummy)
                    .Initiative("orc", "orc2", "fighter")
                    .Turn("orc", 1, Step.Maneuver(SpecialAttackType.Trip, "orc2"))
                    .Turn("orc2", 1, Step.Pass())
                    .Turn("fighter", 1, Step.Pass())
                    .Expect("The orc's trip of its ally is attempted and fails", v =>
                    {
                        TraceEvent m = v.Maneuvers("orc", SpecialAttackType.Trip).FirstOrDefault(e => !e.Bool("counter"));
                        if (m == null) return ExpectResult.Fail("no trip by the orc");
                        if (m.Str("target") != "orc2") return ExpectResult.Fail("trip target " + m.Str("target"), m.Seq);
                        return !m.Bool("success") ? ExpectResult.Pass("trip failed", m.Seq) : ExpectResult.Fail("the trip landed", m.Seq);
                    })
                    .Expect("The ally is offered the counter-trip and declines it (AIProfile default against an ally, CMB-136)", v =>
                    {
                        List<TraceEvent> declines = v.Log("does not try to trip .* back");
                        if (declines.Count != 1) return ExpectResult.Fail(declines.Count + " decline lines", declines.Select(e => e.Seq).ToArray());
                        if (v.Maneuvers("orc2").Any()) return ExpectResult.Fail("orc2 tripped back");
                        return !HasCond(v.Final("orc"), "Prone") ? ExpectResult.Pass(declines[0].Str("text"), declines[0].Seq) : ExpectResult.Fail("orc prone");
                    });
            }
            return b.Build();
        }

        /// <summary>
        /// A disabled defender trips back (owner ruling 2026-10-08, CMB-136): the orc is at 0 HP (disabled, PHB p.145) and
        /// the fighter's Improved Trip (no initiation AoO) loses the opposed check. The counter-trip is a reaction, not an
        /// action, so the AI-run orc trips back, and it stays at 0 HP and disabled (no strenuous-action hit point).
        /// </summary>
        private static ScenarioDef CounterTripDisabled()
        {
            return Rules("rules/maneuver-trip-counter-disabled", "A disabled defender (0 HP) trips back after a failed trip (PHB p.145, p.158; CMB-136)")
                .Covers("CMB-136", "PHB p.145", "PHB p.158")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 6, "Improved Trip")), 10, 10, Control.Scripted)
                .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                .Tweak("fighter", SturdyDummy)
                .Tweak("orc", c => c.Stats.CurrentHP = 0)
                .Initiative("fighter", "orc")
                .Force(20, 20, "Trip touch attack")
                .Force(20, 2, "Trip Strength check")
                .Force(20, 18, "Trip defense check")
                .Force(20, 18, "Counter-trip check")
                .Force(20, 2, "Counter-trip resist check")
                .Turn("fighter", 1, Step.Maneuver(SpecialAttackType.Trip, "orc"))
                .Turn("orc", 1, Step.Pass())
                .Expect("The orc starts the fight disabled at 0 HP (fixture check)", v =>
                {
                    JsonObj snap = v.Snapshot("orc", 1);
                    return snap != null && snap.Get("st") is HPState st && st == HPState.Disabled
                        ? ExpectResult.Pass("orc disabled")
                        : ExpectResult.Fail("orc state " + (snap != null ? snap.Get("st") : "missing"));
                })
                .Expect("The fighter's trip fails", v =>
                {
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.Trip).FirstOrDefault();
                    if (m == null) return ExpectResult.Fail("no trip");
                    return !m.Bool("success") ? ExpectResult.Pass("failed", m.Seq) : ExpectResult.Fail("the trip landed", m.Seq);
                })
                .Expect("The disabled orc trips the fighter back and the fighter is prone (PHB p.158, CMB-136)", v =>
                {
                    TraceEvent counter = v.Maneuvers("orc", SpecialAttackType.Trip).FirstOrDefault(e => e.Bool("counter"));
                    if (counter == null) return ExpectResult.Fail("no counter-trip by the disabled orc");
                    if (!counter.Bool("success")) return ExpectResult.Fail("counter-trip failed with forced dice", counter.Seq);
                    return HasCond(v.Final("fighter"), "Prone") ? ExpectResult.Pass("fighter prone", counter.Seq) : ExpectResult.Fail("fighter not prone", counter.Seq);
                })
                .Expect("The counter-trip costs the disabled orc no hit point (a reaction, not a strenuous action)", v =>
                {
                    JsonObj fin = v.Final("orc");
                    object hp = fin != null ? fin.Get("hp") : null;
                    return fin != null && Convert.ToInt32(hp) == 0 && fin.Get("st") is HPState st && st == HPState.Disabled
                        ? ExpectResult.Pass("orc at 0 HP, disabled")
                        : ExpectResult.Fail("orc HP " + hp + ", state " + (fin != null ? fin.Get("st") : "missing"));
                })
                .Build();
        }

        /// <summary>
        /// Improved Trip's attack when the main weapon cannot attack the tripped foe (owner ruling 2026-10-08, CMB-136;
        /// PHB p.96 "a melee attack against that opponent", p.139). The fighter trips an adjacent orc with forced dice and
        /// no initiation AoO (Improved Trip). <paramref name="variant"/> "unarmed": a longspear (reach, cannot attack
        /// adjacent), so an unarmed strike at the trip's bonus, after the armed orc's AoO (no Improved Unarmed Strike);
        /// "unarmed-ius": the same with Improved Unarmed Strike, no AoO; "offhand": a sling (a ranged weapon, no melee
        /// attack) in the main hand and a dagger in the off hand, so the dagger, as an off-hand attack, no AoO.
        /// </summary>
        private static ScenarioDef ImprovedTripFallback(string variant)
        {
            bool offHand = variant == "offhand";
            bool ius = variant == "unarmed-ius";
            string weaponName = offHand ? "Dagger" : "Unarmed strike";
            string title = offHand
                ? "Improved Trip with a sling in hand, adjacent foe: the off-hand dagger attacks (PHB p.96, CMB-136)"
                : ius
                    ? "Improved Trip with a longspear, adjacent foe: an unarmed strike, no AoO with Improved Unarmed Strike (PHB p.96, p.139, CMB-136)"
                    : "Improved Trip with a longspear, adjacent foe: an unarmed strike after the foe's AoO (PHB p.96, p.139, CMB-136)";
            ScenarioBuilder b = Rules("rules/maneuver-trip-improved-" + variant, title)
                .Covers("CMB-136", "PHB p.96", "PHB p.139")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => ius ? Fighter("Fighter", 6, "Improved Trip", "Improved Unarmed Strike") : Fighter("Fighter", 6, "Improved Trip")), 10, 10, Control.Scripted)
                .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                .Tweak("fighter", c =>
                {
                    StripOffHand(c);
                    InventoryComponent inv = c.GetComponent<InventoryComponent>();
#pragma warning disable CS0618 // the longspear has no ItemID value
                    inv.CharacterInventory.DirectEquip(offHand
                        ? ItemDatabase.CloneItem(DND35e.Identifiers.ItemID.WeaponSling)
                        : ItemDatabase.CloneItem(DND35e.Identifiers.ItemIDs.LONGSPEAR), EquipSlot.RightHand);
#pragma warning restore CS0618
                    if (offHand)
                        inv.CharacterInventory.DirectEquip(ItemDatabase.CloneItem(DND35e.Identifiers.ItemID.WeaponDagger), EquipSlot.LeftHand);
                    inv.CharacterInventory.RecalculateStats();
                    SturdyDummy(c);
                })
                .Tweak("orc", SturdyDummy)
                .Initiative("orc", "fighter") // the orc acts first, so it is not flat-footed and can make its AoO (PHB p.137, CMB-028)
                .Force(20, 20, "Trip touch attack")
                .Force(20, 18, "Trip Strength check")
                .Force(20, 2, "Trip defense check")
                .Turn("fighter", 1, Step.Maneuver(SpecialAttackType.Trip, "orc"))
                .Turn("orc", 1, Step.Pass())
                .Expect("The trip step is done", Expect.StepStatus("fighter", 1, "Maneuver", 0, "done"))
                .Expect("Improved Trip provokes no AoO for the trip (PHB p.96)", Expect.None("aoo", e => e.Str("trigger") == "maneuver"))
                .Expect("The trip succeeds and the orc is prone", v =>
                {
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.Trip).FirstOrDefault();
                    if (m == null) return ExpectResult.Fail("no trip");
                    return m.Bool("success") && HasCond(v.Final("orc"), "Prone") ? ExpectResult.Pass("orc prone", m.Seq) : ExpectResult.Fail("success " + m.Get("success"), m.Seq);
                })
                .Expect("One Improved Trip attack, with the " + weaponName + ", at the trip's bonus (BAB +6, STR +3: mod 9)", v =>
                {
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.Trip).FirstOrDefault();
                    List<TraceEvent> attacks = v.Attacks("fighter", "orc", false, 1);
                    int[] seqs = attacks.Select(e => e.Seq).ToArray();
                    if (m == null) return ExpectResult.Fail("no trip");
                    if (attacks.Count != 1) return ExpectResult.Fail(attacks.Count + " attacks by the fighter", seqs);
                    if (attacks[0].Seq < m.Seq) return ExpectResult.Fail("the attack came before the trip", seqs);
                    if (attacks[0].Str("weapon") != weaponName) return ExpectResult.Fail("weapon " + attacks[0].Str("weapon"), seqs);
                    return attacks[0].Int("mod") == 9
                        ? ExpectResult.Pass(weaponName + ", mod 9", seqs)
                        : ExpectResult.Fail("mod " + attacks[0].Int("mod"), seqs);
                });

            if (offHand || ius)
                b.Expect("The " + weaponName.ToLowerInvariant() + " provokes no AoO (" + (ius ? "Improved Unarmed Strike, " : "a weapon, ") + "PHB p.139)",
                    Expect.None("aoo", e => e.Str("by") == "orc"));
            else
                b.Expect("The unarmed strike provokes the armed orc's AoO, which comes before it (PHB p.139)", v =>
                {
                    List<TraceEvent> aoos = v.AoOs("orc", "fighter");
                    TraceEvent strike = v.Attacks("fighter", "orc", false, 1).FirstOrDefault();
                    if (aoos.Count != 1) return ExpectResult.Fail(aoos.Count + " AoOs by the orc", aoos.Select(e => e.Seq).ToArray());
                    if (aoos[0].Str("trigger") != "unarmed") return ExpectResult.Fail("AoO trigger " + aoos[0].Str("trigger"), aoos[0].Seq);
                    if (strike == null) return ExpectResult.Fail("no unarmed strike", aoos[0].Seq);
                    return aoos[0].Seq < strike.Seq
                        ? ExpectResult.Pass("AoO " + aoos[0].Seq + " before the strike " + strike.Seq, aoos[0].Seq, strike.Seq)
                        : ExpectResult.Fail("the AoO came after the strike", aoos[0].Seq, strike.Seq);
                });
            return b.Build();
        }

        /// <summary>
        /// A Ui hero (Improved Trip, no Improved Unarmed Strike, 1 HP) holding a sling, with plain gauntlets on, trips the
        /// adjacent orc. The sling makes no melee attack and the hero has no off-hand weapon, so the Improved Trip attack is
        /// an unarmed strike (a gauntlet attack is an unarmed attack, PHB p.118), which provokes the armed orc's AoO first
        /// (PHB p.139). (The PC trip target list uses the main weapon's reach, so a Ui hero with a longspear cannot pick an
        /// adjacent foe, CMB-104.) The forced AoO hit drops the hero, who then makes no unarmed strike, and its turn ends at
        /// once instead of offering its remaining attack (GameManager.FinalizeSpecialAttackAttackerDropped, CMB-136 review).
        /// </summary>
        private static ScenarioDef ImprovedTripUnarmedDropsUi()
        {
            return Rules("rules/maneuver-trip-improved-unarmed-dropped-ui", "A Ui hero dropped by the AoO before its unarmed Improved Trip attack: no strike, its turn ends (PHB p.139, CMB-136)")
                .Covers("CMB-136", "PHB p.96", "PHB p.139", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6, "Improved Trip")), 10, 10, Control.Ui)
                // A second PC keeps the party fighting when the hero drops (combat ends when a whole side is down).
                .Pc("ally", ActorSource.Stats(() => Fighter("Ally", 6)), 3, 3, Control.Scripted)
                .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                .Tweak("hero", c =>
                {
                    StripOffHand(c);
                    InventoryComponent inv = c.GetComponent<InventoryComponent>();
                    inv.CharacterInventory.DirectEquip(ItemDatabase.CloneItem(DND35e.Identifiers.ItemID.WeaponSling), EquipSlot.RightHand);
#pragma warning disable CS0618 // the plain gauntlet has no ItemID value
                    inv.CharacterInventory.DirectEquip(ItemDatabase.CloneItem(DND35e.Identifiers.ItemIDs.GAUNTLET), EquipSlot.Hands);
#pragma warning restore CS0618
                    inv.CharacterInventory.RecalculateStats();
                    c.Stats.CurrentHP = 1;
                })
                .Tweak("orc", SturdyDummy)
                .Initiative("orc", "hero", "ally") // the orc acts first, so it is not flat-footed and can make its AoO (PHB p.137, CMB-028)
                .Force(20, 20, "Trip touch attack")
                .Force(20, 18, "Trip Strength check")
                .Force(20, 2, "Trip defense check")
                .Force(20, 19, null, -1) // every other d20 (initiative, the orc's AoO roll): a hit, no threat (greataxe 20/x3)
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Trip, "orc"))
                .Turn("orc", 1, Step.Pass())
                .Turn("ally", 1, Step.Pass())
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The trip step is done", Expect.StepStatus("hero", 1, "Maneuver", 0, "done"))
                .Expect("The trip succeeds and the orc is prone", v =>
                {
                    TraceEvent m = v.Maneuvers("hero", SpecialAttackType.Trip).FirstOrDefault();
                    if (m == null) return ExpectResult.Fail("no trip");
                    return m.Bool("success") && HasCond(v.Final("orc"), "Prone") ? ExpectResult.Pass("orc prone", m.Seq) : ExpectResult.Fail("success " + m.Get("success"), m.Seq);
                })
                .Expect("The orc's AoO for the unarmed strike drops the hero, who makes no strike (PHB p.139)", v =>
                {
                    List<TraceEvent> aoos = v.AoOs("orc", "hero");
                    if (aoos.Count != 1) return ExpectResult.Fail(aoos.Count + " AoOs by the orc", aoos.Select(e => e.Seq).ToArray());
                    if (aoos[0].Str("trigger") != "unarmed") return ExpectResult.Fail("AoO trigger " + aoos[0].Str("trigger"), aoos[0].Seq);
                    if (!ScenarioChecks.IsDownSnapshot(v.Final("hero"))) return ExpectResult.Fail("the hero is still up", aoos[0].Seq);
                    List<TraceEvent> strikes = v.Attacks("hero", "orc", false, 1);
                    return strikes.Count == 0
                        ? ExpectResult.Pass("hero down, no strike", aoos[0].Seq)
                        : ExpectResult.Fail(strikes.Count + " attacks by the dropped hero", strikes.Select(e => e.Seq).ToArray());
                })
                .Expect("The dropped hero's turn ends at once (no action menu for a downed PC)", v =>
                {
                    List<TraceEvent> lines = v.Log("Hero is incapacitated during the trip");
                    return lines.Count == 1
                        ? ExpectResult.Pass(lines[0].Str("text"), lines[0].Seq)
                        : ExpectResult.Fail(lines.Count + " incapacitation lines", lines.Select(e => e.Seq).ToArray());
                })
                .Build();
        }

        private static ScenarioDef TripUi()
        {
            return Rules("rules/maneuver-trip-ui", "A PC trip through the Special Attack menu: AoO first, defender prone (PHB p.158)")
                .Covers("CMB-014", "CMB-076", "PHB p.158", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6)), 10, 10, Control.Ui)
                .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                .Tweak("hero", StripOffHand)
                .Initiative("orc", "hero") // the orc acts first, so it is not flat-footed and can make its AoO (PHB p.137, CMB-028)
                .Force(20, 20, "Trip touch attack")
                .Force(20, 18, "Trip Strength check")
                .Force(20, 2, "Trip defense check")
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Trip, "orc"), Step.AnswerAoO(AoOAnswer.Proceed))
                .Turn("orc", 1, Step.Pass())
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The trip step is done", Expect.StepStatus("hero", 1, "Maneuver", 0, "done"))
                .Expect("The trip provokes the orc's AoO first (PHB p.158, CMB-076)",
                    Expect.AoOBefore("orc", "hero", e => e.Ev == "maneuver" && e.Str("by") == "hero"))
                .Expect("The trip succeeds and the orc is prone", v =>
                {
                    TraceEvent m = v.Maneuvers("hero", SpecialAttackType.Trip).FirstOrDefault();
                    if (m == null) return ExpectResult.Fail("no trip");
                    return m.Bool("success") && HasCond(v.Final("orc"), "Prone") ? ExpectResult.Pass("orc prone", m.Seq) : ExpectResult.Fail("success " + m.Get("success"), m.Seq);
                })
                .Build();
        }

        private static ScenarioDef Disarm()
        {
            return Rules("rules/maneuver-disarm", "Disarm: the defender's AoO comes first and foils it if it deals damage (PHB p.155)")
                .Covers("CMB-014", "CMB-076", "PHB p.155")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 6)), 10, 10, Control.Scripted)
                .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                .Initiative("orc", "fighter") // the orc acts first, so it is not flat-footed and can make its AoO (PHB p.137, CMB-028)
                .Force(20, 20, "Disarm attack roll")
                .Force(20, 1, "Disarm defense roll")
                .Turn("fighter", 1, Step.Maneuver(SpecialAttackType.Disarm, "orc"))
                .Turn("orc", 1, Step.Pass())
                .Expect("The disarm step is done", Expect.StepStatus("fighter", 1, "Maneuver", 0, "done"))
                .Expect("The orc's AoO comes first; a damaging AoO foils the disarm, otherwise the orc is disarmed", v =>
                {
                    TraceEvent aoo = v.AoOs("orc", "fighter", "maneuver").FirstOrDefault();
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.Disarm).FirstOrDefault();
                    if (aoo == null) return ExpectResult.Fail("no AoO by the orc");
                    int dmg = AoODamage(v, aoo);
                    if (dmg > 0)
                        return m == null || !m.Bool("success") ? ExpectResult.Pass("AoO dealt " + dmg + ": disarm foiled", aoo.Seq) : ExpectResult.Fail("disarm succeeded after a damaging AoO", aoo.Seq, m.Seq);
                    if (m == null) return ExpectResult.Fail("no disarm after a harmless AoO", aoo.Seq);
                    if (m.Seq < aoo.Seq) return ExpectResult.Fail("AoO after the disarm", aoo.Seq, m.Seq);
                    return m.Bool("success") && HasCond(v.Final("orc"), "Disarmed")
                        ? ExpectResult.Pass("harmless AoO, orc disarmed", aoo.Seq, m.Seq)
                        : ExpectResult.Fail("success " + m.Get("success") + ", disarmed " + HasCond(v.Final("orc"), "Disarmed"), m.Seq);
                })
                .Build();
        }

        private static ScenarioDef BullRush()
        {
            return Rules("rules/maneuver-bullrush", "Bull rush: AoOs from every threatener, push 5 ft + 5 ft per 5 points, a standard action (PHB p.154)")
                .Covers("CMB-098", "CMB-102", "CMB-109", "CMB-110", "PHB p.154")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 6)), 10, 10, Control.Scripted)
                .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                .Npc("goblin", "goblin", 10, 11, Control.Scripted)
                .Initiative("orc", "goblin", "fighter") // the threateners act first, so they are not flat-footed (PHB p.137, CMB-028)
                .Force(20, 20, "Bull rush check")
                .Force(20, 1, "Bull rush defense")
                .Turn("fighter", 1, Step.Maneuver(SpecialAttackType.BullRushAttack, "orc"), Step.Maneuver(SpecialAttackType.BullRushAttack, "orc"))
                .Turn("orc", 1, Step.Pass())
                .Turn("goblin", 1, Step.Pass())
                .Expect("The first bull rush is done", Expect.StepStatus("fighter", 1, "Maneuver", 0, "done"))
                .Expect("A second bull rush in the turn is refused (a standard action, CMB-102)", Expect.StepStatus("fighter", 1, "Maneuver", 1, "refused"))
                .Expect("The defender and the other threatener each make an AoO before the bull rush resolves (PHB p.154)", v =>
                {
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.BullRushAttack).FirstOrDefault();
                    if (m == null) return ExpectResult.Fail("no bull rush");
                    TraceEvent byOrc = v.AoOs("orc", null, "maneuver").FirstOrDefault(e => e.Seq < m.Seq);
                    TraceEvent byGoblin = v.AoOs("goblin", null, "maneuver").FirstOrDefault(e => e.Seq < m.Seq);
                    if (byOrc == null || byGoblin == null)
                        return ExpectResult.Fail("orc AoO " + (byOrc != null) + ", goblin AoO " + (byGoblin != null), m.Seq);
                    return ExpectResult.Pass("both AoOs before #" + m.Seq, byOrc.Seq, byGoblin.Seq, m.Seq);
                })
                .Expect("The push is 5 ft plus 5 ft per 5 points of margin at most, straight back, and the attacker follows or stays", v =>
                {
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.BullRushAttack).FirstOrDefault();
                    if (m == null) return ExpectResult.Fail("no bull rush");
                    if (!m.Bool("success")) return ExpectResult.Fail("bull rush failed with forced dice", m.Seq);
                    if (ScenarioChecks.IsDownSnapshot(v.Final("fighter"))) return ExpectResult.Inconclusive("the fighter was dropped");
                    Vector2Int? o = Pos(v.Final("orc")), f = Pos(v.Final("fighter"));
                    if (o == null || f == null) return ExpectResult.Fail("no final positions");
                    int margin = m.Int("check") - m.Int("opposed");
                    int d = o.Value.x - 11;
                    if (o.Value.y != 10 || d < 1 || d > 1 + margin / 5)
                        return ExpectResult.Fail("orc at " + o + " (margin " + margin + ")", m.Seq);
                    bool followed = f.Value == new Vector2Int(10 + d, 10);
                    bool stayed = f.Value == new Vector2Int(10, 10) && d == 1;
                    return followed || stayed
                        ? ExpectResult.Pass("pushed " + d + " (margin " + margin + "), attacker " + (followed ? "followed" : "stayed"), m.Seq)
                        : ExpectResult.Fail("fighter at " + f + " after a push of " + d, m.Seq);
                })
                .Build();
        }

        /// <summary>
        /// CRE-045 (MM p.312, p.304): a Monster Manual creature from the NPC database full-attacks a sturdy target dummy
        /// through the NPC executor. Its two primary claws roll at BAB + STR + size and its secondary bite 2 lower with
        /// Multiattack (green slaad, MM p.230) or 5 lower without (rakshasa, MM p.211). The order is the data's: claw,
        /// claw, bite. The expected numbers come from the data's BAB and STR, and <paramref name="mmPrimary"/>, when given, also
        /// pins the claw bonus to the MM value (green slaad: claws +14, bite +12; rakshasa: claws +8, bite +3).
        /// </summary>
        private static ScenarioDef MmNaturalSequence(string npcId, bool multiattack, int? mmPrimary)
        {
            string id = multiattack ? "rules/mm-natural-sequence-multiattack" : "rules/mm-natural-sequence-secondary";
            string title = multiattack
                ? "A green slaad's claws are primary and its bite secondary at -2 with Multiattack (MM p.230, p.304, CRE-045)"
                : "A rakshasa's claws are primary and its bite secondary at -5 (MM p.211, p.312, CRE-045)";
            return Rules(id, title)
                .Covers("CRE-045", "MM p.312", multiattack ? "MM p.304" : "MM p.211")
                .MaxRounds(1)
                .Pc("dummy", ActorSource.Stats(() => FighterOfRace("Dummy", "Human")), 10, 10, Control.Scripted)
                .Npc("beast", npcId, 11, 10, Control.Scripted)
                .Tweak("dummy", SturdyDummy)
                .Initiative("beast", "dummy")
                .Turn("beast", 1, Step.Attack("dummy"))
                .Turn("dummy", 0, Step.Pass())
                .Expect("The attack step is done", Expect.StepStatus("beast", 1, "Attack", 0, "done"))
                .Expect(multiattack ? "Claw, claw at BAB + STR + size, then the bite 2 lower (Multiattack)" : "Claw, claw at BAB + STR + size, then the bite 5 lower", v =>
                {
                    NPCDefinition def = NPCDatabase.Get(npcId);
                    if (def == null) return ExpectResult.Fail("no NPC entry " + npcId);
                    if (def.Feats.Contains("Multiattack") != multiattack)
                        return ExpectResult.Fail(npcId + " Multiattack is " + def.Feats.Contains("Multiattack"));
                    List<TraceEvent> attacks = v.Attacks("beast", "dummy", false, 1);
                    int[] m = attacks.Select(e => e.Int("mod")).ToArray();
                    int[] seqs = attacks.Select(e => e.Seq).ToArray();
                    string mods = "mods [" + string.Join(",", m) + "]";
                    int primary = def.BAB + Mathf.FloorToInt((def.STR - 10) / 2f) + def.SizeCategory.GetAttackAndAcModifier();
                    int gap = multiattack ? 2 : 5;
                    if (m.Length != 3) return ExpectResult.Fail(m.Length + " attacks, " + mods, seqs);
                    if (mmPrimary.HasValue && primary != mmPrimary.Value)
                        return ExpectResult.Fail(npcId + " data gives claws +" + primary + ", MM +" + mmPrimary.Value + "; " + mods, seqs);
                    return m[0] == primary && m[1] == primary && m[2] == primary - gap
                        ? ExpectResult.Pass(mods, seqs)
                        : ExpectResult.Fail(mods + ", expected [" + primary + "," + primary + "," + (primary - gap) + "]", seqs);
                })
                .Build();
        }

        /// <summary>
        /// CMB-085 (owner decision 2026-10-07): the stability flag from the NPC data reaches the defender's check in a
        /// played trip or bull rush. A 6th-level fighter with Improved Trip and Improved Bull Rush (no AoO from those)
        /// acts against <paramref name="npcId"/>, which makes no AoO either; forced dice (touch attack 20, attacker 20,
        /// defender 1) make the maneuver succeed. The defender's modifier in the trace (opposed total minus its d20)
        /// must be the PHB one: trip (p.158) the better of STR and DEX modifier, bull rush (p.154) the STR modifier,
        /// plus the special size modifier, plus 4 only when the creature is exceptionally stable. The expected
        /// numbers come from the shared database entry, read only (never mutated).
        /// </summary>
        private static ScenarioDef StabilityCheck(string id, string title, string npcId, SpecialAttackType type, bool expectStable)
        {
            bool trip = type == SpecialAttackType.Trip;
            return Rules(id, title)
                .Covers("CMB-085", trip ? "PHB p.158" : "PHB p.154")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 6, "Improved Trip", "Improved Bull Rush")), 10, 10, Control.Scripted)
                .Npc("foe", npcId, 11, 10, Control.Scripted)
                .Tweak("foe", SturdyDummyWithoutAoO)
                .Initiative("fighter", "foe")
                .Force(20, 20, "Trip touch attack")
                .Force(20, 20, trip ? "Trip Strength check" : "Bull rush check")
                .Force(20, 1, trip ? "Trip defense check" : "Bull rush defense")
                .Turn("fighter", 1, Step.Maneuver(type, "foe"))
                .Turn("foe", 1, Step.Pass())
                .Expect("The maneuver step is done", Expect.StepStatus("fighter", 1, "Maneuver", 0, "done"))
                .Expect(expectStable ? "The defender's check includes +4 stability" : "The defender's check has no stability bonus", v =>
                {
                    TraceEvent m = v.Maneuvers("fighter", type).FirstOrDefault();
                    if (m == null) return ExpectResult.Fail("no " + type);
                    NPCDefinition def = NPCDatabase.Get(npcId);
                    if (def == null) return ExpectResult.Fail("no NPC entry " + npcId);
                    if (def.IsExceptionallyStable != expectStable)
                        return ExpectResult.Fail(npcId + " IsExceptionallyStable is " + def.IsExceptionallyStable, m.Seq);
                    int strMod = Mathf.FloorToInt((def.STR - 10) / 2f);
                    int dexMod = Mathf.FloorToInt((def.DEX - 10) / 2f);
                    int expected = (trip ? Math.Max(strMod, dexMod) : strMod) + def.SizeCategory.GetGrappleModifier() + (expectStable ? 4 : 0);
                    int actual = m.Int("opposed") - m.Int("opposedRoll");
                    if (m.Int("opposedRoll") != 1)
                        return ExpectResult.Inconclusive("defender d20 " + m.Int("opposedRoll") + " (a tie reroll?)");
                    return actual == expected
                        ? ExpectResult.Pass("defender modifier " + actual + (expectStable ? " with +4 stability" : ", no stability"), m.Seq)
                        : ExpectResult.Fail("defender modifier " + actual + ", expected " + expected, m.Seq);
                })
                .Build();
        }

        /// <summary>
        /// A watching goblin's AoOs during a bull rush (PHB p.154, p.138, p.92; owner decision 2026-10-07). The goblin
        /// (DEX 16; with <paramref name="combatReflexes"/> 4 AoOs a round, else 1) stands at (10,9), so it threatens the
        /// squares (9,10), (10,10) and (11,10). The orc defender at (11,10) makes no AoO, to keep the count to the goblin.
        /// With <paramref name="charge"/> the fighter charges from (4,10) and leaves (9,10) on the way (one movement AoO),
        /// enters the orc's space from (10,10) (the bull rush's own provocation: a second AoO only with Combat Reflexes)
        /// and follows out of (10,10) and (11,10) (movement in the same round: no further AoO). Without a charge the
        /// fighter starts at (10,10): the entry provokes, and the follow is the round's first movement opportunity, so the
        /// goblin with Combat Reflexes takes one more. Forced dice give a margin of at least 15, so the push and follow
        /// run at least 3 squares east.
        /// </summary>
        private static ScenarioDef BullRushWatcherAoOs(bool charge, bool combatReflexes)
        {
            string id = charge
                ? (combatReflexes ? "rules/maneuver-bullrush-charge-reflexes" : "rules/maneuver-bullrush-charge-control")
                : "rules/maneuver-bullrush-reflexes";
            string title = charge
                ? (combatReflexes
                    ? "Charge bull rush: a Combat Reflexes watcher takes the charge-move AoO and the entry AoO, none on the follow (PHB p.154, p.138)"
                    : "Charge bull rush: a watcher without Combat Reflexes spends its one AoO on the charge move (PHB p.137, p.154)")
                : "Bull rush: a Combat Reflexes watcher takes the entry AoO and one follow AoO (PHB p.154, p.138)";

            ScenarioBuilder b = Rules(id, title)
                .Covers("CMB-113", "CMB-128", "PHB p.92", "PHB p.137", "PHB p.138", "PHB p.154")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 6)), charge ? 4 : 10, 10, Control.Scripted)
                .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                .Npc("goblin", "goblin", 10, 9, Control.Scripted)
                .Tweak("orc", SturdyDummyWithoutAoO)
                // Unarmored for the charge: its 6-square run and the follow of at least 3 squares fit the 12-square charge of
                // a 30-ft speed; the kit's scale mail makes it 20 ft (PHB p.123; ITM-010), and a bull rush follow may not
                // exceed the movement limit (PHB p.154), so the orc would stop 2 squares on (TST-045).
                .Tweak("fighter", c => { if (charge) StripArmor(c); })
                .Tweak("goblin", c =>
                {
                    c.Stats.DEX = 16;
                    if (combatReflexes)
                        c.Stats.Feats.Add("Combat Reflexes");
                })
                .Initiative("goblin", "orc", "fighter")
                .Force(20, 20, "Bull rush check")
                .Force(20, 1, "Bull rush defense")
                .Turn("goblin", 1, Step.Pass())
                .Turn("orc", 1, Step.Pass())
                .Turn("fighter", 1, charge ? Step.Charge("orc", bullRush: true) : Step.Maneuver(SpecialAttackType.BullRushAttack, "orc"))
                .Expect("The orc makes no AoO (fixture check)", Expect.None("aoo", e => e.Str("by") == "orc"))
                .Expect("The bull rush succeeds and the fighter moves with the orc (fixture check)", v =>
                {
                    SpecialAttackType type = charge ? SpecialAttackType.BullRushCharge : SpecialAttackType.BullRushAttack;
                    TraceEvent m = v.Maneuvers("fighter", type).FirstOrDefault();
                    if (m == null) return ExpectResult.Fail("no bull rush");
                    if (!m.Bool("success")) return ExpectResult.Fail("bull rush failed with forced dice", m.Seq);
                    if (ScenarioChecks.IsDownSnapshot(v.Final("fighter"))) return ExpectResult.Inconclusive("the fighter was dropped");
                    Vector2Int? o = Pos(v.Final("orc")), f = Pos(v.Final("fighter"));
                    if (o == null || f == null) return ExpectResult.Fail("no final positions");
                    return o.Value.y == 10 && o.Value.x >= 14 && f.Value == new Vector2Int(o.Value.x - 1, 10)
                        ? ExpectResult.Pass("orc at " + o + ", fighter at " + f, m.Seq)
                        : ExpectResult.Fail("orc at " + o + ", fighter at " + f, m.Seq);
                });

            if (charge)
            {
                b.Expect("The goblin makes one movement AoO during the charge, before the bull rush (PHB p.137)", v =>
                {
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.BullRushCharge).FirstOrDefault();
                    if (m == null) return ExpectResult.Fail("no bull rush");
                    List<TraceEvent> moveAoOs = v.AoOs("goblin", null, "movement");
                    return moveAoOs.Count == 1 && moveAoOs[0].Seq < m.Seq
                        ? ExpectResult.Pass("movement AoO #" + moveAoOs[0].Seq + " before #" + m.Seq, moveAoOs[0].Seq, m.Seq)
                        : ExpectResult.Fail(moveAoOs.Count + " movement AoOs", moveAoOs.Select(e => e.Seq).ToArray());
                });
                b.Expect(combatReflexes
                    ? "Entering the orc's space provokes a second AoO from the goblin with Combat Reflexes: the bull rush's own provocation (PHB p.154)"
                    : "Without Combat Reflexes the goblin has no AoO left for the entry (one AoO a round, PHB p.137)", v =>
                {
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.BullRushCharge).FirstOrDefault();
                    if (m == null) return ExpectResult.Fail("no bull rush");
                    List<TraceEvent> entry = v.AoOs("goblin", null, "maneuver");
                    if (!combatReflexes)
                        return entry.Count == 0
                            ? ExpectResult.Pass("no entry AoO", m.Seq)
                            : ExpectResult.Fail(entry.Count + " entry AoOs", entry.Select(e => e.Seq).ToArray());
                    return entry.Count == 1 && entry[0].Seq < m.Seq
                        ? ExpectResult.Pass("entry AoO #" + entry[0].Seq + " (at " + entry[0].Str("target") + ") before #" + m.Seq, entry[0].Seq, m.Seq)
                        : ExpectResult.Fail(entry.Count + " entry AoOs", entry.Select(e => e.Seq).ToArray());
                });
                b.Expect("No AoO from the goblin as the fighter follows: its movement opportunity this round went on the charge (PHB p.138)",
                    Expect.None("aoo", e => e.Str("by") == "goblin" && e.Str("trigger") == "bullrush-move"));
            }
            else
            {
                b.Expect("Entering the orc's space provokes the goblin's AoO before the bull rush resolves (PHB p.154)", v =>
                {
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.BullRushAttack).FirstOrDefault();
                    if (m == null) return ExpectResult.Fail("no bull rush");
                    List<TraceEvent> entry = v.AoOs("goblin", null, "maneuver");
                    return entry.Count == 1 && entry[0].Seq < m.Seq
                        ? ExpectResult.Pass("entry AoO #" + entry[0].Seq + " before #" + m.Seq, entry[0].Seq, m.Seq)
                        : ExpectResult.Fail(entry.Count + " entry AoOs", entry.Select(e => e.Seq).ToArray());
                });
                b.Expect("The follow out of the goblin's squares provokes one more AoO: the entry AoO is not a movement opportunity (PHB p.154, p.138)", v =>
                {
                    List<TraceEvent> follow = v.AoOs("goblin", null, "bullrush-move");
                    List<TraceEvent> entry = v.AoOs("goblin", null, "maneuver");
                    return follow.Count == 1 && entry.Count == 1 && follow[0].Seq > entry[0].Seq
                        ? ExpectResult.Pass("follow AoO #" + follow[0].Seq, follow[0].Seq)
                        : ExpectResult.Fail(follow.Count + " follow AoOs, " + entry.Count + " entry AoOs", follow.Concat(entry).Select(e => e.Seq).ToArray());
                });
            }

            return b.Build();
        }

        /// <summary>
        /// CMB-128 (owner ruling 2026-10-08; PHB p.138, p.154, p.92): a creature that moved earlier in the round and then
        /// follows a defender it bull rushed gets no second movement AoO from the same opponent. The goblin watcher at
        /// (10,9) (DEX 16, Combat Reflexes) threatens (9,9), (10,10) and (11,10). The fighter moves from (9,9) to (10,10)
        /// (one movement AoO), bull rushes the orc at (11,10) (entering its space provokes the goblin again: the bull
        /// rush's own provocation, CMB-113) and follows it out of (10,10) and (11,10): no AoO, because the goblin's
        /// movement opportunity this round came during the move. The orc makes no AoO; forced dice give a margin of at
        /// least 15. Before CMB-128 the follow drew a third AoO.
        /// </summary>
        private static ScenarioDef BullRushAfterMove()
        {
            return Rules("rules/maneuver-bullrush-after-move", "Move, then bull rush: one movement AoO from a Combat Reflexes watcher for the move and the follow together (PHB p.138, p.154, CMB-128)")
                .Covers("CMB-128", "CMB-113", "PHB p.92", "PHB p.138", "PHB p.154")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 6)), 9, 9, Control.Scripted)
                .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                .Npc("goblin", "goblin", 10, 9, Control.Scripted)
                .Tweak("fighter", SturdyDummy)
                .Tweak("orc", SturdyDummyWithoutAoO)
                .Tweak("goblin", c =>
                {
                    c.Stats.DEX = 16;
                    c.Stats.Feats.Add("Combat Reflexes");
                })
                .Initiative("goblin", "orc", "fighter")
                .Force(20, 20, "Bull rush check")
                .Force(20, 1, "Bull rush defense")
                .Turn("goblin", 1, Step.Pass())
                .Turn("orc", 1, Step.Pass())
                .Turn("fighter", 1,
                    Step.Assert("fixture: the goblin has AoOs to spare this round", ctx => ctx.Get("goblin").Stats.MaxAttacksOfOpportunity >= 3),
                    Step.Move(10, 10),
                    Step.Maneuver(SpecialAttackType.BullRushAttack, "orc"))
                .Expect("The move and the bull rush are done", Expect.All(
                    Expect.StepStatus("fighter", 1, "Move", 0, "done"),
                    Expect.StepStatus("fighter", 1, "Maneuver", 0, "done"),
                    Expect.AssertsPass()))
                .Expect("The orc makes no AoO (fixture check)", Expect.None("aoo", e => e.Str("by") == "orc"))
                .Expect("The bull rush succeeds and the fighter moves with the orc (fixture check)", v =>
                {
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.BullRushAttack).FirstOrDefault();
                    if (m == null) return ExpectResult.Fail("no bull rush");
                    if (!m.Bool("success")) return ExpectResult.Fail("bull rush failed with forced dice", m.Seq);
                    if (ScenarioChecks.IsDownSnapshot(v.Final("fighter"))) return ExpectResult.Inconclusive("the fighter was dropped");
                    Vector2Int? o = Pos(v.Final("orc")), f = Pos(v.Final("fighter"));
                    if (o == null || f == null) return ExpectResult.Fail("no final positions");
                    return o.Value.y == 10 && o.Value.x >= 14 && f.Value == new Vector2Int(o.Value.x - 1, 10)
                        ? ExpectResult.Pass("orc at " + o + ", fighter at " + f, m.Seq)
                        : ExpectResult.Fail("orc at " + o + ", fighter at " + f, m.Seq);
                })
                .Expect("The goblin makes one movement AoO during the move, before the bull rush (PHB p.137)", v =>
                {
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.BullRushAttack).FirstOrDefault();
                    if (m == null) return ExpectResult.Fail("no bull rush");
                    List<TraceEvent> moveAoOs = v.AoOs("goblin", null, "movement");
                    return moveAoOs.Count == 1 && moveAoOs[0].Seq < m.Seq
                        ? ExpectResult.Pass("movement AoO #" + moveAoOs[0].Seq + " before #" + m.Seq, moveAoOs[0].Seq, m.Seq)
                        : ExpectResult.Fail(moveAoOs.Count + " movement AoOs", moveAoOs.Select(e => e.Seq).ToArray());
                })
                .Expect("Entering the orc's space provokes the goblin again: the bull rush's own provocation (PHB p.154, CMB-113)", v =>
                {
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.BullRushAttack).FirstOrDefault();
                    if (m == null) return ExpectResult.Fail("no bull rush");
                    List<TraceEvent> entry = v.AoOs("goblin", null, "maneuver");
                    return entry.Count == 1 && entry[0].Seq < m.Seq
                        ? ExpectResult.Pass("entry AoO #" + entry[0].Seq + " before #" + m.Seq, entry[0].Seq, m.Seq)
                        : ExpectResult.Fail(entry.Count + " entry AoOs", entry.Select(e => e.Seq).ToArray());
                })
                .Expect("No AoO from the goblin as the fighter follows: its movement opportunity this round came during the move (PHB p.138, CMB-128)",
                    Expect.None("aoo", e => e.Str("by") == "goblin" && e.Str("trigger") == "bullrush-move"))
                .Build();
        }

        /// <summary>
        /// CMB-129 (owner ruling 2026-10-08; PHB p.154): the squares followed after a standard-action bull rush are
        /// independent of the move action, so the follow does not shrink a later move action. The fighter at (10,10) bull
        /// rushes the orc at (11,10) (forced dice: a margin of at least 15, so the fighter follows it 3 or more squares, to
        /// (13,10) or beyond), then still has its move action and its whole movement budget, and moves to (14,6): 4 squares,
        /// more than the budget would leave if the squares followed counted against the move (a budget of 4 to 6 squares,
        /// less 3 or more followed).
        /// The orc makes no AoO.
        /// </summary>
        private static ScenarioDef BullRushThenMove()
        {
            int budgetBefore = -1;
            return Rules("rules/maneuver-bullrush-then-move", "Standard bull rush, then a move action: the follow does not shrink the move (PHB p.154, CMB-129)")
                .Covers("CMB-129", "PHB p.154")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 6)), 10, 10, Control.Scripted)
                .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                .Tweak("orc", SturdyDummyWithoutAoO)
                .Initiative("orc", "fighter")
                .Force(20, 20, "Bull rush check")
                .Force(20, 1, "Bull rush defense")
                .Turn("orc", 1, Step.Pass())
                .Turn("fighter", 1,
                    Step.Assert("fixture: the fighter's movement budget is recorded before the bull rush (4 squares or more)", ctx =>
                    {
                        budgetBefore = GameManager.Instance.GetCurrentMoveRangeSquares(ctx.Get("fighter"));
                        return budgetBefore >= 4;
                    }),
                    Step.Maneuver(SpecialAttackType.BullRushAttack, "orc"),
                    Step.Assert("after following, the fighter still has its move action and the same movement budget", ctx =>
                    {
                        CharacterController f = ctx.Get("fighter");
                        return f.Actions.HasMoveAction && GameManager.Instance.GetCurrentMoveRangeSquares(f) == budgetBefore;
                    }),
                    Step.Move(14, 6))
                .Expect("The bull rush, the move and both checks are done", Expect.All(
                    Expect.StepStatus("fighter", 1, "Maneuver", 0, "done"),
                    Expect.StepStatus("fighter", 1, "Move", 0, "done"),
                    Expect.AssertsPass()))
                .Expect("The bull rush succeeds and the fighter follows the orc 3 squares or more (fixture check)", v =>
                {
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.BullRushAttack).FirstOrDefault();
                    if (m == null) return ExpectResult.Fail("no bull rush");
                    if (!m.Bool("success")) return ExpectResult.Fail("bull rush failed with forced dice", m.Seq);
                    Vector2Int? o = Pos(v.Final("orc"));
                    return o != null && o.Value.y == 10 && o.Value.x >= 14
                        ? ExpectResult.Pass("orc pushed to " + o, m.Seq)
                        : ExpectResult.Fail("orc at " + o + ", expected (14,10) or beyond", m.Seq);
                })
                .Expect("The later move action takes the fighter 4 squares north to (14,6)", v =>
                {
                    if (ScenarioChecks.IsDownSnapshot(v.Final("fighter"))) return ExpectResult.Inconclusive("the fighter was dropped");
                    Vector2Int? f = Pos(v.Final("fighter"));
                    return f == new Vector2Int(14, 6) ? ExpectResult.Pass("fighter at (14,6)") : ExpectResult.Fail("fighter at " + f);
                })
                .Build();
        }

        /// <summary>
        /// Owner interpretation 2026-10-11 (CMB-150; PHB p.138, p.154): a bull rush push shares the pushed defender's
        /// per-round movement record (CMB-128), so an opponent gets one movement opportunity against the defender per
        /// round, for its own moves and the pushes together. The watcher (a fighter ally of the bull rusher, Combat
        /// Reflexes, DEX 12: 2 AoOs a round, set only at its turn start, CMB-164, so it acts first) at (12,9) threatens (11..13, 8..10).
        /// With <paramref name="movedFirst"/> the
        /// orc starts at (13,10) and moves to (11,10) on its own turn, leaving the watcher's square (13,10): one movement
        /// AoO. The fighter at (10,10) then bull rushes it east (forced dice: a margin of 15 or more), out of (11,10),
        /// (12,10) and (13,10), all threatened by the watcher: no further AoO, though the watcher has one left. The
        /// control starts the orc at (11,10) and it passes: the push gives the watcher exactly one AoO. The orc makes
        /// no AoO.
        /// </summary>
        private static ScenarioDef BullRushPushRoundRecord(bool movedFirst)
        {
            string id = movedFirst ? "rules/maneuver-bullrush-push-round-record" : "rules/maneuver-bullrush-push-control";
            string title = movedFirst
                ? "A pushed defender that already provoked this round by moving provokes no more from the same opponent (PHB p.138, p.154; CMB-150)"
                : "A pushed defender provokes once from an opponent whose squares it is pushed out of (PHB p.138, p.154; CMB-150)";
            ScenarioBuilder b = Rules(id, title)
                .Covers("CMB-150", "CMB-128", "PHB p.92", "PHB p.138", "PHB p.154")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 6)), 10, 10, Control.Scripted)
                .Pc("watcher", ActorSource.Stats(() => Fighter("Watcher", 6, "Combat Reflexes")), 12, 9, Control.Scripted)
                .Npc("orc", "orc_berserker", movedFirst ? 13 : 11, 10, Control.Scripted)
                .Tweak("orc", SturdyDummyWithoutAoO)
                .Initiative("watcher", "orc", "fighter")
                .Force(20, 20, "Bull rush check")
                .Force(20, 1, "Bull rush defense")
                .Turn("watcher", 1, Step.Pass())
                .Turn("orc", 1, movedFirst ? Step.Move(11, 10) : Step.Pass())
                .Turn("fighter", 1,
                    Step.Assert("fixture: the orc is at (11,10) beside the fighter and the watcher has 2 AoOs a round", ctx =>
                        ctx.Get("orc").GridPosition == new Vector2Int(11, 10) && ctx.Get("watcher").Stats.MaxAttacksOfOpportunity >= 2),
                    Step.Maneuver(SpecialAttackType.BullRushAttack, "orc"))
                .Expect("The bull rush step and the fixture check are done", Expect.All(
                    Expect.StepStatus("fighter", 1, "Maneuver", 0, "done"),
                    Expect.AssertsPass()))
                .Expect("The orc makes no AoO (fixture check)", Expect.None("aoo", e => e.Str("by") == "orc"))
                .Expect("The bull rush succeeds and pushes the orc 3 squares or more east (fixture check)", v =>
                {
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.BullRushAttack).FirstOrDefault();
                    if (m == null) return ExpectResult.Fail("no bull rush");
                    if (!m.Bool("success")) return ExpectResult.Fail("bull rush failed with forced dice", m.Seq);
                    if (ScenarioChecks.IsDownSnapshot(v.Final("orc"))) return ExpectResult.Inconclusive("the orc went down");
                    Vector2Int? o = Pos(v.Final("orc"));
                    return o != null && o.Value.y == 10 && o.Value.x >= 14
                        ? ExpectResult.Pass("orc pushed to " + o, m.Seq)
                        : ExpectResult.Fail("orc at " + o, m.Seq);
                });

            if (movedFirst)
            {
                b.Expect("The orc's own move out of the watcher's square provokes one movement AoO (PHB p.137)", v =>
                {
                    List<TraceEvent> moveAoOs = v.AoOs("watcher", "orc", "movement");
                    return moveAoOs.Count == 1
                        ? ExpectResult.Pass("movement AoO #" + moveAoOs[0].Seq, moveAoOs[0].Seq)
                        : ExpectResult.Fail(moveAoOs.Count + " movement AoOs by the watcher", moveAoOs.Select(e => e.Seq).ToArray());
                });
                b.Expect("The push out of three watcher squares provokes no further AoO: the watcher's movement opportunity this round came on the orc's move (CMB-150)",
                    Expect.None("aoo", e => e.Str("by") == "watcher" && e.Str("trigger") == "bullrush-move"));
            }
            else
            {
                b.Expect("The orc did not move on its own turn (fixture check)", Expect.None("aoo", e => e.Str("by") == "watcher" && e.Str("trigger") == "movement"));
                b.Expect("The push out of three watcher squares provokes exactly one AoO from the watcher, though it has two a round (PHB p.138, CMB-150)", v =>
                {
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.BullRushAttack).FirstOrDefault();
                    List<TraceEvent> pushAoOs = v.AoOs("watcher", null, "bullrush-move");
                    if (m == null) return ExpectResult.Fail("no bull rush");
                    return pushAoOs.Count == 1
                        ? ExpectResult.Pass("push AoO #" + pushAoOs[0].Seq, pushAoOs[0].Seq)
                        : ExpectResult.Fail(pushAoOs.Count + " push AoOs by the watcher", pushAoOs.Select(e => e.Seq).ToArray());
                });
            }

            return b.Build();
        }

        /// <summary>
        /// Owner interpretation 2026-10-11 (CMB-154; PHB p.154, p.157): a creature cannot bull rush a creature that shares
        /// its square; bull rush moves into the defender's space and needs an adjacent defender. The Ui hero pins the orc in
        /// round 2 and releases it at the start of round 3, so both stand in one square (PHB p.157, CMB-089); its bull rush
        /// on the square-mate is refused through the PC wrapper, and it still attacks. The scripted orc's bull rush on the
        /// hero is refused on the NPC path, and its Attack step still runs.
        /// </summary>
        private static ScenarioDef SharedSquareNoBullRush()
        {
            return Rules("rules/shared-square-no-bullrush", "No bull rush of a creature sharing the square, for the Ui hero and the NPC orc (PHB p.154; CMB-154)")
                .Covers("CMB-154", "CMB-131", "PHB p.154", "PC_NPC_PARITY")
                .MaxRounds(3)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6, "Improved Grapple")), 10, 10, Control.Ui)
                .Npc("orc", "orc_grapple_drill", 11, 10, Control.Scripted)
                .Tweak("hero", StripOffHand)
                // Sturdy since TST-060: the won hold's unarmed strike damage (nonlethal, PHB p.156; combat basics step 20) and a
                // confirmed critical could knock the orc out before the later steps are checked (seed 4 did).
                .Tweak("orc", SturdyDummy)
                .Initiative("hero", "orc")
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", -1)
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Grapple, "orc"))
                .Turn("orc", 0, Step.Pass())
                .Turn("hero", 2, Step.GrappleAction("Pin"))
                .Turn("hero", 3, Step.GrappleAction("ReleasePin"), Step.Maneuver(SpecialAttackType.BullRushAttack, "orc"), Step.Attack("orc"))
                .Turn("orc", 3, Step.Maneuver(SpecialAttackType.BullRushAttack, "hero"), Step.Attack("hero"))
                .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                .Expect("The release is done; the hero's bull rush on its square-mate is refused and its attack is done", Expect.All(
                    Expect.StepStatus("hero", 3, "GrappleAction(ReleasePin)", 0, "done"),
                    Expect.StepStatus("hero", 3, "Maneuver", 0, "refused"),
                    Expect.StepStatus("hero", 3, "Attack", 0, "done")))
                .Expect("The orc's bull rush on its square-mate is refused on the NPC path and its attack is done", v =>
                {
                    TraceEvent t = v.TurnsOf("orc").FirstOrDefault(e => e.Round == 3);
                    if (t == null)
                        return ScenarioChecks.IsDownSnapshot(v.Final("orc")) ? ExpectResult.Inconclusive("the orc went down") : ExpectResult.Fail("no orc turn in round 3");
                    JsonObj o = v.Snapshot("orc", 3, "orc"), h = v.Snapshot("hero", 3, "orc");
                    if (Pos(o) != SharedSquare || Pos(h) != SharedSquare) return ExpectResult.Fail("orc at " + Pos(o) + ", hero at " + Pos(h) + " at the orc's turn start", t.Seq);
                    return Expect.All(
                        Expect.StepStatus("orc", 3, "Maneuver", 0, "refused"),
                        Expect.StepStatus("orc", 3, "Attack", 0, "done"))(v);
                })
                .Expect("No bull rush is resolved by either side", Expect.None("maneuver", e =>
                    e.Get("type") is SpecialAttackType t && (t == SpecialAttackType.BullRushAttack || t == SpecialAttackType.BullRushCharge)))
                .Build();
        }

        /// <summary>
        /// Owner interpretation 2026-10-11 (CMB-134; PHB p.96, p.158): a counter-trip that lands gives Improved Trip's attack
        /// at the counter-tripper's best melee bonus. Without <paramref name="ui"/>: a scripted fighter 6 without Improved
        /// Trip trips an orc berserker with Improved Trip, so the orc's AoO comes first (at its full BAB); the trip loses the
        /// opposed check (2 against 18), the AI-run orc trips back (18 against 2) and the fighter is prone; the orc then
        /// attacks it once more, at the same modifier as its AoO (full BAB, same greataxe). With <paramref name="ui"/>: the
        /// scripted orc (no Improved Trip) trips a Ui hero with Improved Trip; the hero's AoO comes first, the trip fails,
        /// the hero answers Trip Back, the counter-trip lands, and the hero attacks the prone orc at its AoO's modifier
        /// before the orc's step settles.
        /// </summary>
        private static ScenarioDef CounterTripImproved(bool ui)
        {
            string tripper = ui ? "orc" : "fighter";
            string defender = ui ? "hero" : "orc";
            ScenarioBuilder b = Rules(ui ? "rules/maneuver-trip-counter-improved-ui" : "rules/maneuver-trip-counter-improved",
                    ui
                        ? "A controllable defender with Improved Trip trips back and attacks the prone tripper at its best bonus (PHB p.96, p.158; CMB-134)"
                        : "An AI-run defender with Improved Trip trips back and attacks the prone tripper at its best bonus (PHB p.96, p.158; CMB-134)")
                .Covers("CMB-134", "CMB-079", "PHB p.96", "PHB p.158", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Force(20, 20, "Trip touch attack")
                .Force(20, 2, "Trip Strength check")
                .Force(20, 18, "Trip defense check")
                .Force(20, 18, "Counter-trip check")
                .Force(20, 2, "Counter-trip resist check");

            if (ui)
            {
                b.Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6, "Improved Trip")), 10, 10, Control.Ui)
                    .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                    .Tweak("hero", c => { StripOffHand(c); SturdyDummy(c); })
                    .Tweak("orc", SturdyDummy)
                    .Initiative("hero", "orc") // the hero acts first, so it is not flat-footed and can make its AoO (PHB p.137, CMB-028)
                    .CounterTripAnswer("hero", true)
                    .Turn("hero", 1, Step.Pass())
                    .Turn("orc", 1, Step.Maneuver(SpecialAttackType.Trip, "hero"))
                    .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                    .Expect("The orc's trip step is done", Expect.StepStatus("orc", 1, "Maneuver", 0, "done"));
            }
            else
            {
                b.Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 6)), 10, 10, Control.Scripted)
                    .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                    .Tweak("fighter", SturdyDummy)
                    .Tweak("orc", c => { SturdyDummy(c); c.Stats.Feats.Add("Improved Trip"); })
                    .Initiative("orc", "fighter") // the orc acts first, so it is not flat-footed and can make its AoO (PHB p.137, CMB-028)
                    .Turn("fighter", 1, Step.Maneuver(SpecialAttackType.Trip, "orc"))
                    .Turn("orc", 1, Step.Pass())
                    .Expect("The fighter's trip step is done", Expect.StepStatus("fighter", 1, "Maneuver", 0, "done"));
            }

            b.Expect("The trip fails; the " + defender + " trips back and the " + tripper + " is prone (PHB p.158)", v =>
            {
                TraceEvent m = v.Maneuvers(tripper, SpecialAttackType.Trip).FirstOrDefault(e => !e.Bool("counter"));
                TraceEvent counter = v.Maneuvers(defender, SpecialAttackType.Trip).FirstOrDefault(e => e.Bool("counter"));
                if (m == null) return ExpectResult.Fail("no trip by the " + tripper);
                if (m.Bool("success")) return ExpectResult.Fail("the trip landed with forced dice", m.Seq);
                if (counter == null) return ExpectResult.Fail("no counter-trip by the " + defender, m.Seq);
                if (!counter.Bool("success")) return ExpectResult.Fail("counter-trip failed with forced dice", counter.Seq);
                return HasCond(v.Final(tripper), "Prone")
                    ? ExpectResult.Pass(tripper + " prone", m.Seq, counter.Seq)
                    : ExpectResult.Fail(tripper + " not prone", counter.Seq);
            });
            b.Expect("Improved Trip: one attack on the prone " + tripper + " right after the counter-trip, at the " + defender + "'s best bonus: the modifier of its AoO, also made at full BAB with the same weapon (CMB-134)", v =>
            {
                TraceEvent counter = v.Maneuvers(defender, SpecialAttackType.Trip).FirstOrDefault(e => e.Bool("counter"));
                if (counter == null) return ExpectResult.Fail("no counter-trip");
                List<TraceEvent> aoos = v.Attacks(defender, tripper, true, 1);
                List<TraceEvent> after = v.Attacks(defender, tripper, false, 1).Where(e => e.Seq > counter.Seq).ToList();
                int[] seqs = aoos.Concat(after).Select(e => e.Seq).ToArray();
                if (aoos.Count != 1) return ExpectResult.Fail(aoos.Count + " AoOs by the " + defender + " (fixture: the trip provokes one)", seqs);
                if (after.Count != 1) return ExpectResult.Fail(after.Count + " attacks by the " + defender + " after the counter-trip", seqs);
                if (ui)
                {
                    TraceEvent step = v.Steps("orc", "Maneuver", 1).FirstOrDefault();
                    if (step != null && step.Seq < after[0].Seq) return ExpectResult.Fail("the orc's step settled before the hero's attack", step.Seq, after[0].Seq);
                }
                return after[0].Int("mod") == aoos[0].Int("mod") && after[0].Str("weapon") == aoos[0].Str("weapon")
                    ? ExpectResult.Pass("attack mod " + after[0].Int("mod") + " with " + after[0].Str("weapon") + " (AoO mod " + aoos[0].Int("mod") + ")", seqs)
                    : ExpectResult.Fail("attack mod " + after[0].Int("mod") + " with " + after[0].Str("weapon") + ", AoO mod " + aoos[0].Int("mod") + " with " + aoos[0].Str("weapon"), seqs);
            });
            return b.Build();
        }

        /// <summary>
        /// Owner interpretation 2026-10-11 (CMB-141; PHB p.116 Table 7-5, p.158): an unarmed strike is a bludgeoning light weapon, so
        /// an unarmed creature may sunder, at -4 on the opposed roll. A fighter 6 (STR 16) with Improved Sunder (no AoO) and
        /// Improved Unarmed Strike (lethal, so no -4 for lethal damage; PHB p.139), all weapons stripped, sunders the orc's
        /// greataxe; the roll is forced to fail so the modifier can be read: +6 BAB +3 STR +4 Improved Sunder -4 light = 9.
        /// <paramref name="ui"/> runs it through the PC Sunder button; otherwise the scripted fighter takes the NPC executor.
        /// </summary>
        private static ScenarioDef UnarmedSunder(bool ui)
        {
            string key = ui ? "hero" : "fighter";
            return Rules(ui ? "rules/unarmed-sunder-ui" : "rules/unarmed-sunder",
                    ui
                        ? "A Ui PC sunders with an unarmed strike at the light-weapon -4 (PHB p.158; CMB-141)"
                        : "An unarmed creature sunders at the light-weapon -4 on the NPC path (PHB p.158; CMB-141)")
                .Covers("CMB-141", "PHB p.116", "PHB p.139", "PHB p.158", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc(key, ActorSource.Stats(() => Fighter(ui ? "Hero" : "Fighter", 6, "Improved Sunder", "Improved Unarmed Strike")), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                .Tweak(key, StripAllWeapons)
                .Tweak("orc", SturdyArmedDummyWeaponOnly)
                .Initiative(key, "orc")
                .Force(20, 1, "Sunder attack roll")
                .Force(20, 20, "Sunder defense roll")
                .Turn("orc", 0, Step.Pass())
                .Turn(key, 1, Step.Maneuver(SpecialAttackType.Sunder, "orc"))
                .Expect("The unarmed sunder step is done", Expect.StepStatus(key, 1, "Maneuver", 0, "done"))
                .Expect("The unarmed sunder rolls +6 BAB +3 STR +4 Improved Sunder -4 light weapon = 9", v =>
                {
                    TraceEvent sunder = v.Maneuvers(key, SpecialAttackType.Sunder).FirstOrDefault(e => e.Round == 1);
                    if (sunder == null) return ExpectResult.Fail("no sunder by the " + key);
                    if (sunder.Int("checkRoll") != 1) return ExpectResult.Fail("the sunder roll was not the forced 1", sunder.Seq);
                    return CheckMod(sunder) == 9
                        ? ExpectResult.Pass("sunder mod 9", sunder.Seq)
                        : ExpectResult.Fail("sunder mod " + CheckMod(sunder), sunder.Seq);
                })
                .Build();
        }

        /// <summary>
        /// Owner interpretation 2026-10-11 (CMB-141): an NPC monk (human_monk_3: BAB +2, STR 14) sunders a dummy's longsword
        /// with its unarmed strike, on the NPC path, at the light-weapon -4: +2 +2 -4 = 0. Since CRE-042 (2026-10-14) the entry
        /// lists no natural "Unarmed Strike"; the monk strikes unarmed through the shared monk code, with the same result.
        /// The dummy makes no AoO; the roll is forced to fail.
        /// </summary>
        private static ScenarioDef UnarmedSunderMonk()
        {
            return Rules("rules/unarmed-sunder-monk", "An NPC monk sunders with its unarmed strike at the light-weapon -4 (PHB p.158; CMB-141, CRE-042)")
                .Covers("CMB-141", "PHB p.158", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("dummy", ActorSource.Stats(() => FighterOfRace("Dummy", "Human")), 10, 10, Control.Scripted)
                .Npc("monk", "human_monk_3", 11, 10, Control.Scripted)
                .Tweak("dummy", c =>
                {
                    InventoryComponent inv = c.GetComponent<InventoryComponent>();
                    inv.CharacterInventory.RightHandSlot = null;
                    inv.CharacterInventory.DirectEquip(ItemDatabase.CloneItem(DND35e.Identifiers.ItemID.WeaponLongsword), EquipSlot.RightHand);
                    SturdyArmedDummyWeaponOnly(c);
                })
                .Initiative("monk", "dummy")
                .Force(20, 1, "Sunder attack roll")
                .Force(20, 20, "Sunder defense roll")
                .Turn("monk", 1, Step.Maneuver(SpecialAttackType.Sunder, "dummy"))
                .Turn("dummy", 1, Step.Pass())
                .Expect("The monk's sunder step is done", Expect.StepStatus("monk", 1, "Maneuver", 0, "done"))
                .Expect("The monk's unarmed sunder rolls BAB + STR - 4 (light weapon) = 0", v =>
                {
                    NPCDefinition def = NPCDatabase.Get("human_monk_3");
                    if (def == null) return ExpectResult.Fail("no NPC entry human_monk_3");
                    int expected = def.BAB + Mathf.FloorToInt((def.STR - 10) / 2f) - 4;
                    TraceEvent sunder = v.Maneuvers("monk", SpecialAttackType.Sunder).FirstOrDefault(e => e.Round == 1);
                    if (sunder == null) return ExpectResult.Fail("no sunder by the monk");
                    if (sunder.Int("checkRoll") != 1) return ExpectResult.Fail("the sunder roll was not the forced 1", sunder.Seq);
                    return CheckMod(sunder) == expected
                        ? ExpectResult.Pass("sunder mod " + expected, sunder.Seq)
                        : ExpectResult.Fail("sunder mod " + CheckMod(sunder) + ", expected " + expected, sunder.Seq);
                })
                .Build();
        }

        private static ScenarioDef Grapple()
        {
            return Rules("rules/maneuver-grapple", "Grapple: AoO first (foiled if it deals damage), touch attack, opposed check, both grappled (PHB p.156)")
                .Covers("CMB-014", "CMB-076", "PHB p.156")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 6)), 10, 10, Control.Scripted)
                .Npc("orc", "orc_grapple_drill", 11, 10, Control.Scripted)
                .Initiative("orc", "fighter") // the orc acts first, so it is not flat-footed and can make its AoO (PHB p.137, CMB-028)
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", -1)
                .Turn("fighter", 1, Step.Maneuver(SpecialAttackType.Grapple, "orc"))
                .Turn("orc", 1, Step.Pass())
                .Expect("The grapple step is done", Expect.StepStatus("fighter", 1, "Maneuver", 0, "done"))
                .Expect("The orc's AoO comes first; a damaging AoO foils the grapple, otherwise both are grappled", v =>
                {
                    TraceEvent aoo = v.AoOs("orc", "fighter", "maneuver").FirstOrDefault();
                    TraceEvent m = v.Maneuvers("fighter", SpecialAttackType.Grapple).FirstOrDefault();
                    if (aoo == null) return ExpectResult.Fail("no AoO by the orc");
                    int dmg = AoODamage(v, aoo);
                    if (dmg > 0)
                        return m == null || !m.Bool("success") ? ExpectResult.Pass("AoO dealt " + dmg + ": grapple foiled", aoo.Seq) : ExpectResult.Fail("grapple succeeded after a damaging AoO", aoo.Seq, m.Seq);
                    if (m == null) return ExpectResult.Fail("no grapple after a harmless AoO", aoo.Seq);
                    if (m.Seq < aoo.Seq) return ExpectResult.Fail("AoO after the grapple", aoo.Seq, m.Seq);
                    bool both = HasCond(v.Final("fighter"), "Grappled") && HasCond(v.Final("orc"), "Grappled");
                    return m.Bool("success") && both ? ExpectResult.Pass("both grappled", aoo.Seq, m.Seq) : ExpectResult.Fail("success " + m.Get("success") + ", both grappled " + both, m.Seq);
                })
                .Build();
        }

        private static ScenarioDef FreeTrip()
        {
            return Rules("rules/maneuver-freetrip", "A wolf's bite that hits trips for free: no touch attack, no AoO (MM p.283, PHB p.158)")
                .Covers("CMB-014", "MM p.283")
                // The wolf's bite (+2 against AC 17 here) hits about one time in four, so give it four rounds and run a seed range.
                .MaxRounds(4)
                .RecordDice()
                .Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 6)), 10, 10, Control.Scripted)
                .Npc("wolf", "wolf", 11, 10, Control.Ai)
                .Initiative("wolf", "fighter")
                .Turn("fighter", 0, Step.Pass())
                .Expect("A hit is followed by a trip attempt with no touch attack and no AoO", v =>
                {
                    List<TraceEvent> hits = v.Attacks("wolf", "fighter", false).Where(e => e.Bool("hit")).ToList();
                    if (hits.Count == 0) return ExpectResult.Inconclusive("the wolf never hit");
                    if (v.Of("dice").Any(e => e.Str("ctx") == "Trip touch attack"))
                        return ExpectResult.Fail("a trip touch attack was rolled");
                    if (v.AoOs("fighter", "wolf", "maneuver").Count > 0)
                        return ExpectResult.Fail("the free trip provoked");
                    bool strengthRolled = v.Of("dice").Any(e => e.Str("ctx") == "Trip Strength check" && e.Seq > hits[0].Seq);
                    return strengthRolled ? ExpectResult.Pass(hits.Count + " hits, trip check rolled") : ExpectResult.Fail("no trip check after a hit", hits[0].Seq);
                })
                .Build();
        }

        // ── Trip (Ex) trigger attack (CMB-125) ─────────────────────────

        /// <summary>
        /// A Medium natural-weapon fighter (BAB 4) with Trip (Ex) and no trigger name, so the default bite applies:
        /// bite (primary), claw, claw (secondary). No Improved Trip, so a trip adds no attack.
        /// </summary>
        private static CharacterStats TripBeast(string name)
        {
            CharacterStats s = Fighter(name, 4);
            s.NaturalAttacks.Clear();
            s.NaturalAttacks.Add(new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, IsPrimary = true });
            s.NaturalAttacks.Add(new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, DamageCount = 1, Count = 2, IsPrimary = false, BonusDamageSource = DamageBonusSource.StrengthHalf });
            s.HasTripAttack = true;
            return s;
        }

        /// <summary>
        /// Every attack d20 forced to 19 (a hit, no threat for a natural weapon) and every free trip lost at the opposed
        /// check (2 against 18), so each hit leaves the target standing and the next hit can show whether it trips.
        /// </summary>
        private static ScenarioBuilder ForceLostFreeTrips(ScenarioBuilder b) => b
            .RecordDice()
            .Force(20, 2, "Trip Strength check", -1)
            .Force(20, 18, "Trip defense check", -1)
            .Force(20, 19, null, -1);

        /// <summary>
        /// The hits of <paramref name="attacker"/> on <paramref name="target"/> (AoOs only when <paramref name="aoo"/>) are the
        /// natural attacks <paramref name="weapons"/> in that order; each one is followed, before the next attack or turn, by
        /// exactly one free trip check when it is the bite and by none otherwise, and no trip touch attack or counter-trip is
        /// rolled anywhere (MM Trip (Ex), CMB-125). The trace's <c>weapon</c> field names every natural attack "Unarmed
        /// strike" (TST-034), so the attacks are told apart by their order, and <paramref name="modCheck"/> (null: none)
        /// checks their modifiers (a secondary claw 5 below the primary bite, MM p.312).
        /// </summary>
        private static Func<TraceView, ExpectResult> FreeTripOnlyAfterBite(string attacker, string target, bool? aoo, Func<int[], bool> modCheck, params string[] weapons)
        {
            return v =>
            {
                List<TraceEvent> attacks = v.Attacks(attacker, target, aoo);
                List<TraceEvent> hits = attacks.Where(e => e.Bool("hit")).ToList();
                int[] mods = hits.Select(e => e.Int("mod")).ToArray();
                string modText = "mods [" + string.Join(",", mods) + "]";
                if (hits.Count != weapons.Length || attacks.Count != weapons.Length)
                    return ExpectResult.Fail(hits.Count + " hits of " + attacks.Count + " attacks, expected " + weapons.Length + " hits (forced 19s), " + modText, attacks.Select(e => e.Seq).ToArray());
                if (modCheck != null && !modCheck(mods))
                    return ExpectResult.Fail(modText + " do not match " + string.Join(",", weapons), hits.Select(e => e.Seq).ToArray());
                if (v.Of("dice").Any(e => e.Str("ctx") == "Trip touch attack"))
                    return ExpectResult.Fail("a trip touch attack was rolled");
                TraceEvent counter = v.Of("dice").FirstOrDefault(e => e.Str("ctx") == "Counter-trip check");
                if (counter != null)
                    return ExpectResult.Fail("a counter-trip followed a free trip", counter.Seq);

                var parts = new List<string>();
                for (int i = 0; i < hits.Count; i++)
                {
                    TraceEvent hit = hits[i];
                    TraceEvent nextAttack = v.Of("attack").FirstOrDefault(e => e.Seq > hit.Seq);
                    TraceEvent nextTurn = v.Of("turn_start").FirstOrDefault(e => e.Seq > hit.Seq);
                    int to = Math.Min(nextAttack != null ? nextAttack.Seq : int.MaxValue, nextTurn != null ? nextTurn.Seq : int.MaxValue);
                    int trips = v.Of("dice").Count(e => e.Seq > hit.Seq && e.Seq < to && e.Str("ctx") == "Trip Strength check");
                    int expected = weapons[i] == "Bite" ? 1 : 0;
                    parts.Add(weapons[i] + ":" + trips);
                    if (trips != expected)
                        return ExpectResult.Fail(weapons[i] + " hit followed by " + trips + " trip checks, expected " + expected + " (" + string.Join(", ", parts) + ")", hit.Seq);
                }
                return ExpectResult.Pass("trip checks per hit " + string.Join(", ", parts) + ", " + modText, hits.Select(e => e.Seq).ToArray());
            };
        }

        /// <summary>
        /// CMB-125: a Trip (Ex) creature with a bite and two claws makes its whole natural attack (the NPC executor, or
        /// the PC natural-attack buttons, claws first) and every attack hits; only the bite hit starts the free trip.
        /// </summary>
        private static ScenarioDef FreeTripTrigger(bool ui)
        {
            string key = ui ? "hero" : "beast";
            ScenarioBuilder b = ForceLostFreeTrips(Rules(ui ? "rules/freetrip-trigger-ui" : "rules/freetrip-trigger",
                    ui ? "Trip (Ex) through the PC natural-attack buttons: claw, claw, bite all hit and only the bite starts the free trip (MM p.283, CMB-125)"
                       : "Trip (Ex) on the NPC natural full attack: bite, claw, claw all hit and only the bite starts the free trip (MM p.283, CMB-125)")
                .Covers("CMB-125", "MM p.283", ui ? "PC_NPC_PARITY" : "AI")
                .MaxRounds(1)
                .Pc(key, ActorSource.Stats(() => TripBeast(ui ? "Hero" : "Beast")), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("dummy", "target_dummy", 11, 10, Control.Scripted)
                .Tweak(key, StripAllWeapons)
                .Tweak("dummy", SturdyDummy)
                .Initiative(key, "dummy")
                .Turn("dummy", 0, Step.Pass()));

            Step fixture = Step.Assert("fixture: Trip (Ex), no trigger name (the bite by default), natural weapons only", ctx =>
            {
                CharacterStats s = ctx.Get(key).Stats;
                return s.HasTripAttack && string.IsNullOrEmpty(s.TripTriggerAttackName) && s.IsTripTriggerAttack("Bite") && !s.IsTripTriggerAttack("Claw");
            });
            if (ui)
                b.Turn(key, 1, fixture, Step.NaturalAttack("dummy", "Claw"), Step.NaturalAttack("dummy", "Claw"), Step.NaturalAttack("dummy", "Bite"))
                 .Expect("The hero's turn is a Ui turn", Expect.Controller(key, "ui"))
                 .Expect("Three natural-attack presses are done", Expect.All(
                     Expect.StepStatus(key, 1, "NaturalAttack", 0, "done"),
                     Expect.StepStatus(key, 1, "NaturalAttack", 1, "done"),
                     Expect.StepStatus(key, 1, "NaturalAttack", 2, "done"),
                     Expect.AssertsPass()))
                 .Expect("Claw, claw: no trip; bite: one free trip check (MM p.283, CMB-125)", FreeTripOnlyAfterBite(key, "dummy", false, m => m[0] == m[1] && m[2] - m[0] == 5, "Claw", "Claw", "Bite"));
            else
                b.Turn(key, 1, fixture, Step.Attack("dummy"))
                 .Expect("The beast's turn is a scripted turn", Expect.Controller(key, "scripted"))
                 .Expect("The attack step is done", Expect.All(Expect.StepStatus(key, 1, "Attack", 0, "done"), Expect.AssertsPass()))
                 .Expect("Bite: one free trip check; claw, claw: none (MM p.283, CMB-125)", FreeTripOnlyAfterBite(key, "dummy", false, m => m[1] == m[2] && m[0] - m[1] == 5, "Bite", "Claw", "Claw"));
            return b.Build();
        }

        /// <summary>
        /// CMB-125 on the AoO path (ThreatSystem.ExecuteAoO): the fighter walks away from two wolves. The MM wolf's AoO is
        /// a bite (its data names the bite) and starts the free trip; the second wolf's primary attack is a claw (a test
        /// fixture), so its AoO is a claw hit and starts none.
        /// </summary>
        private static ScenarioDef FreeTripTriggerAoO()
        {
            return ForceLostFreeTrips(Rules("rules/freetrip-trigger-aoo", "Trip (Ex) on an AoO: a wolf's bite AoO starts the free trip, a claw AoO does not (MM p.283, CMB-125)")
                .Covers("CMB-125", "MM p.283", "PHB p.137")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 6)), 10, 10, Control.Scripted)
                .Npc("wolf", "wolf", 11, 10, Control.Scripted)
                .Npc("clawwolf", "wolf", 11, 11, Control.Scripted)
                .Tweak("fighter", SturdyDummy)
                .Tweak("clawwolf", c =>
                {
                    c.Stats.NaturalAttacks.Clear();
                    c.Stats.NaturalAttacks.Add(new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, DamageCount = 1, Count = 1, IsPrimary = true });
                    c.Stats.NaturalAttacks.Add(new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, IsPrimary = false });
                })
                .Initiative("wolf", "clawwolf", "fighter")) // the wolves act first, so they are not flat-footed (PHB p.137, CMB-028)
                .Turn("fighter", 1,
                    Step.Assert("fixture: the MM wolf's data names the bite; both wolves have Trip (Ex); the second one's primary attack is a claw", ctx =>
                        ctx.Get("wolf").Stats.TripTriggerAttackName == "Bite" && ctx.Get("wolf").Stats.HasTripAttack
                        && ctx.Get("clawwolf").Stats.HasTripAttack && ctx.Get("clawwolf").Stats.GetPrimaryNaturalAttack().Name == "Claw"),
                    Step.Move(7, 10))
                .Turn("wolf", 0, Step.Pass())
                .Turn("clawwolf", 0, Step.Pass())
                .Expect("The move is done", Expect.All(Expect.StepStatus("fighter", 1, "Move", 0, "done"), Expect.AssertsPass()))
                .Expect("One movement AoO from each wolf (PHB p.137)", Expect.All(
                    Expect.Count("aoo", e => e.Str("by") == "wolf" && e.Str("target") == "fighter", 1, 1),
                    Expect.Count("aoo", e => e.Str("by") == "clawwolf" && e.Str("target") == "fighter", 1, 1)))
                .Expect("The wolf's bite AoO starts one free trip check (MM p.283)", FreeTripOnlyAfterBite("wolf", "fighter", true, null, "Bite"))
                .Expect("The claw AoO starts no free trip (CMB-125)", FreeTripOnlyAfterBite("clawwolf", "fighter", true, null, "Claw"))
                .Build();
        }

        // ── Single vs full attack (CMB-043, CMB-102) ────────────────────

        private static ScenarioDef SingleVsFull(bool ui)
        {
            Control c = ui ? Control.Ui : Control.Scripted;
            string key = ui ? "hero" : "fighter";
            ScenarioBuilder b = Rules(ui ? "rules/single-vs-full-attack-ui" : "rules/single-vs-full-attack",
                    "One attack after a move, two iteratives on a full attack: +10, then +10/+5 (PHB p.143, Table 8-2)" + (ui ? ", through the PC buttons" : ""))
                .Covers("CMB-043", "CMB-102", "PHB p.143", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc(key, ActorSource.Stats(() =>
                {
                    CharacterStats s = Fighter(ui ? "Hero" : "Fighter", 6, "Weapon Focus");
                    s.WeaponFocusChoice = "Longsword";
                    return s;
                }), 10, 10, c)
                .Npc("dummy", "target_dummy", 12, 10, Control.Scripted)
                .Tweak(key, StripOffHand)
                .Initiative(key, "dummy")
                .Turn("dummy", 0, Step.Pass());
            if (ui)
                b.Turn(key, 1, Step.Move(11, 10), Step.Attack("dummy"))
                 .Turn(key, 2, Step.Attack("dummy"), Step.AttackAgain("dummy"))
                 .Expect("The hero's turns are Ui turns", Expect.Controller(key, "ui"));
            else
                b.Turn(key, 1, Step.Move(11, 10), Step.Attack("dummy"))
                 .Turn(key, 2, Step.FullAttack("dummy"))
                 .Expect("The fighter's turns are scripted turns", Expect.Controller(key, "scripted"));
            // BAB 6 + STR 3 + Weapon Focus 1 = +10; the second iterative is 5 lower.
            b.Expect("Round 1, after a move: one attack at +10", Expect.ModSequence(key, 1, 10))
             .Expect("Round 2, full attack: +10 then +5", Expect.ModSequence(key, 2, 10, 5));
            return b.Build();
        }

        // ── Every PC single attack runs the attack sequence (batch 13 step 17, CMB-200, CMB-203) ──

        /// <summary>
        /// The Fighting Defensively (Std) button's click is a step of the PC's attack sequence (CMB-200), so after it the PC
        /// may go on into a full attack (PHB p.143, Deciding between an Attack or a Full Attack), and the round stays fought
        /// defensively: -4 on every attack of the round and +2 dodge AC (PHB p.140). The hero (BAB +6, STR 16, Weapon Focus:
        /// +10/+5) fights defensively at +6, then the Attack button makes the second iterative at +1 and spends the move
        /// action. Before step 17 the second attack dropped the stance (+5). A BAB +0 novice fights defensively too (PHB
        /// p.140 sets no base attack bonus requirement; CMB-203: the button used to refuse below BAB +1): +0 + STR 3 - 4.
        /// </summary>
        private static ScenarioDef FightDefensivelyThenFullAttackUi()
        {
            const string key = "hero";
            return Rules("rules/fight-defensively-then-full-attack-ui",
                    "A PC that fights defensively may go on into a full attack, every attack at -4 (PHB p.140, p.143; CMB-200), and needs no BAB +1 (CMB-203)")
                .Covers("CMB-200", "CMB-203", "PHB p.140", "PHB p.143", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc(key, ActorSource.Stats(() =>
                {
                    CharacterStats s = Fighter("Hero", 6, "Weapon Focus");
                    s.WeaponFocusChoice = "Longsword";
                    return s;
                }), 10, 10, Control.Ui)
                .Pc("novice", ActorSource.Stats(() =>
                {
                    CharacterStats s = Fighter("Novice", 1);
                    s.BaseAttackBonusOverride = 0;
                    return s;
                }), 13, 10, Control.Ui)
                .Npc("dummy", "target_dummy", 11, 10, Control.Scripted)
                .Npc("dummy2", "target_dummy", 14, 10, Control.Scripted)
                .Tweak(key, StripOffHand)
                .Tweak("novice", StripOffHand)
                .Tweak("dummy", SturdyDummy)
                .Tweak("dummy2", SturdyDummy)
                .Initiative(key, "novice", "dummy", "dummy2")
                .Turn("dummy", 0, Step.Pass())
                .Turn("dummy2", 0, Step.Pass())
                .Turn(key, 1,
                    Step.FightDefensively("dummy"),
                    Step.Assert("after the defensive attack the hero fights defensively and keeps its move action", ctx =>
                        ctx.Get(key).IsFightingDefensively && ctx.Get(key).Actions.HasMoveAction),
                    Step.AttackAgain("dummy"),
                    Step.Assert("the second attack made it a full attack (the move action is spent), still fighting defensively", ctx =>
                        ctx.Get(key).IsFightingDefensively && !ctx.Get(key).Actions.HasMoveAction))
                .Turn("novice", 1,
                    Step.FightDefensively("dummy2"),
                    Step.Assert("the BAB +0 novice fights defensively", ctx => ctx.Get("novice").IsFightingDefensively))
                .Expect("The PCs' turns are Ui turns", Expect.All(Expect.Controller(key, "ui"), Expect.Controller("novice", "ui")))
                .Expect("Both attack steps and the novice's defensive attack are done", Expect.All(
                    Expect.StepStatus(key, 1, "FightDefensively", 0, "done"),
                    Expect.StepStatus(key, 1, "AttackAgain", 0, "done"),
                    Expect.StepStatus("novice", 1, "FightDefensively", 0, "done"),
                    Expect.AssertsPass()))
                .Expect("Round 1: +10 - 4 = +6, then the second iterative +5 - 4 = +1 (PHB p.140, p.143)", Expect.ModSequence(key, 1, 6, 1))
                .Expect("The BAB +0 novice attacks defensively at +0 + 3 - 4 = -1 (PHB p.140; CMB-203)", Expect.ModSequence("novice", 1, -1))
                .Build();
        }

        /// <summary>
        /// A natural-attack button's click is a step of the PC's attack sequence (CMB-200) with the attack the button picked:
        /// the claw button makes a lone claw first (a secondary natural weapon used alone as the attack action keeps its -5,
        /// MM p.312), the move action unused; the Attack button then goes on into the full attack (PHB p.143) with the
        /// natural attacks left, the bite and the other claw, and finds none after them. The bite/claw/claw hero is a
        /// fighter 4 (STR 16): bite +7, claws +2. The click's log line is the sequence's ("Attack #1/3"), not the old lone
        /// attack's.
        /// </summary>
        private static ScenarioDef NaturalAttackButtonSequenceUi()
        {
            const string key = "hero";
            return Rules("rules/natural-attack-button-sequence-ui",
                    "A natural-attack button's attack is the first step of the attack sequence: claw, then the Attack button's bite and claw (PHB p.143, MM p.312; CMB-200)")
                .Covers("CMB-200", "PHB p.143", "MM p.312", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc(key, ActorSource.Stats(() => NaturalBeast("Hero", false)), 10, 10, Control.Ui)
                .Npc("dummy", "target_dummy", 11, 10, Control.Scripted)
                .Tweak(key, StripAllWeapons)
                .Tweak("dummy", SturdyDummy)
                .Initiative(key, "dummy")
                .Turn("dummy", 0, Step.Pass())
                .Turn(key, 1,
                    Step.NaturalAttack("dummy", "Claw"),
                    Step.Assert("the lone claw is the attack action: the move action is unused, the bite unused", ctx =>
                        ctx.Get(key).Actions.HasMoveAction && ctx.Get(key).ProgressiveAttackPool.MainHandStepsUsed == 1
                        && !ctx.Gm.IsNaturalAttackSequenceIndexUsed(ctx.Get(key), 0)),
                    Step.AttackAgain("dummy"),
                    Step.Assert("the Attack button went on into the full attack (the move action is spent) with the bite", ctx =>
                        !ctx.Get(key).Actions.HasMoveAction && ctx.Get(key).ProgressiveAttackPool.MainHandStepsUsed == 2
                        && ctx.Gm.IsNaturalAttackSequenceIndexUsed(ctx.Get(key), 0)),
                    Step.AttackAgain("dummy"),
                    Step.AttackAgain("dummy"))
                .Expect("The hero's turn is a Ui turn", Expect.Controller(key, "ui"))
                .Expect("The claw button and two Attack clicks are done; a third click finds no attack left", Expect.All(
                    Expect.StepStatus(key, 1, "NaturalAttack", 0, "done"),
                    Expect.StepStatus(key, 1, "AttackAgain", 0, "done"),
                    Expect.StepStatus(key, 1, "AttackAgain", 1, "done"),
                    Expect.StepStatus(key, 1, "AttackAgain", 2, "refused", "dropped"),
                    Expect.AssertsPass()))
                .Expect("Claw +2, bite +7, claw +2 (MM p.312: a secondary attack is -5 even alone)", Expect.ModSequence(key, 1, 2, 7, 2))
                .Expect("The claw button's click logs as step 1 of the attack sequence (CMB-200)", v =>
                {
                    List<TraceEvent> first = v.Log(@"Attack #1/3 \(Melee\)");
                    return first.Count == 1
                        ? ExpectResult.Pass(first[0].Str("text"), first[0].Seq)
                        : ExpectResult.Fail(first.Count + " 'Attack #1/3 (Melee)' log lines, expected 1");
                })
                .Build();
        }

        // ── Action limits: Slow and disabled (CMB-095, AI-053, batch 12 D5) ──

        /// <summary>
        /// A slowed fighter (BAB +6, two iteratives) next to a sturdy dummy takes one move or one standard action each
        /// turn and no full-round action (PHB p.280): one attack per round, never a full attack, and no move after the
        /// attack. The Ui hero's Full Attack button does nothing and its second Attack click is refused; the AI-run
        /// fighter's attack sequence stops after one step. Slow is set by the tweak through
        /// <see cref="CharacterController.ApplySlowEffect"/>, the spell's own apply site, which runs the one action-limit
        /// formula (<see cref="CharacterController.RefreshActionLimits"/>).
        /// </summary>
        private static ScenarioDef SlowedNoFullAttack(bool ui)
        {
            string key = ui ? "hero" : "fighter";
            ScenarioBuilder b = Rules(ui ? "rules/slowed-no-full-attack-ui" : "rules/slowed-no-full-attack-ai",
                    "A slowed creature takes one move or one standard action and no full attack (PHB p.280; CMB-095)" + (ui ? ", through the PC buttons" : ", on the AI path"))
                .Covers("CMB-095", "PHB p.280", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc(key, ActorSource.Stats(() => Fighter(ui ? "Hero" : "Fighter", 6)), 10, 10, ui ? Control.Ui : Control.Ai)
                .Npc("dummy", "target_dummy", 11, 10, Control.Idle)
                .Tweak(key, c => { StripOffHand(c); c.ApplySlowEffect(10, null); })
                .Tweak("dummy", SturdyDummy)
                .Initiative(key, "dummy");
            if (ui)
                b.Turn(key, 1,
                        Step.Assert("the slowed hero starts limited to a single action, with no full-round action", ctx =>
                            ctx.Get(key).Actions.SingleActionOnly && !ctx.Get(key).Actions.HasFullRoundAction),
                        Step.FullAttack("dummy"),
                        Step.Attack("dummy"),
                        Step.Assert("after the attack the hero has no move action left", ctx => !ctx.Get(key).Actions.HasMoveAction))
                 .Turn(key, 2, Step.Attack("dummy"), Step.AttackAgain("dummy"))
                 .Expect("The hero's turns are Ui turns", Expect.Controller(key, "ui"))
                 .Expect("The Full Attack button does nothing while slowed", Expect.StepStatus(key, 1, "FullAttack", 0, "refused"))
                 .Expect("Round 1: the single attack is made", Expect.StepStatus(key, 1, "Attack", 0, "done"))
                 .Expect("Round 2: a second attack (a full attack) is refused", Expect.StepStatus(key, 2, "AttackAgain", 0, "refused", "skipped"));
            else
                b.Expect("The fighter's turns are AI turns", Expect.Controller(key, "ai"));
            // One standard action a round: an attack, or a maneuver in its place (the AI fighter often trips or grapples;
            // a grapple lost to the dummy's AoO leaves no maneuver event, so a round may show none).
            b.Expect("At most one attack or maneuver in each round, and at least one in all: a slowed creature never full-attacks (PHB p.280)", v =>
                {
                    var parts = new List<string>();
                    bool ok = true;
                    int total = 0;
                    for (int round = 1; round <= 2; round++)
                    {
                        int attacks = v.Attacks(key, null, false, round).Count;
                        int maneuvers = v.Of("maneuver").Count(e => e.Round == round && e.Str("by") == key && !e.Bool("counter"));
                        parts.Add("round " + round + ": " + attacks + " attack(s), " + maneuvers + " maneuver(s)");
                        ok &= attacks + maneuvers <= 1;
                        if (ui) ok &= attacks + maneuvers == 1;
                        total += attacks + maneuvers;
                    }
                    ok &= total >= 1;
                    return ok ? ExpectResult.Pass(string.Join("; ", parts)) : ExpectResult.Fail(string.Join("; ", parts));
                })
             .Expect("Every turn ends under the single-action limit with its action spent (the AI does not skip a slowed turn)", v =>
                {
                    int turns = 0;
                    foreach (TraceEvent te in v.Of("turn_end").Where(e => e.Str("actor") == key))
                    {
                        turns++;
                        if (!(te.Get("econ") is JsonObj econ) || !(econ.Get("single") is bool single && single))
                            return ExpectResult.Fail("turn #" + te.Seq + " ended without the single-action limit", te.Seq);
                        if (!(econ.Get("std") is bool su && su) && !(econ.Get("move") is bool mu && mu) && !(econ.Get("full") is bool fu && fu))
                            return ExpectResult.Fail("turn #" + te.Seq + " spent no action", te.Seq);
                    }
                    return turns > 0 ? ExpectResult.Pass(turns + " turn(s), each limited and spent") : ExpectResult.Fail("no turn of " + key);
                })
             .Expect("No round has both an attack or maneuver and a move (a 5-ft step aside): one action only (PHB p.280)", v =>
                {
                    for (int round = 1; round <= 2; round++)
                    {
                        int acts = v.Attacks(key, null, false, round).Count
                            + v.Of("maneuver").Count(e => e.Round == round && e.Str("by") == key && !e.Bool("counter"));
                        int moved = v.Moves(key, round).Where(e => e.Str("type") == "move" || e.Str("type") == "path-move").Sum(e => e.Int("sq"));
                        if (acts > 0 && moved > 0)
                            return ExpectResult.Fail("round " + round + ": " + acts + " attack(s) or maneuver(s) and a move of " + moved + " square(s)");
                    }
                    return ExpectResult.Pass("no round with both");
                });
            if (ui)
                b.Expect("The checks pass", Expect.AssertsPass());
            return b.Build();
        }

        /// <summary>
        /// A disabled AI orc (0 hp) next to an idle hero still takes its turn (PHB p.145; batch 12 D5, AI-053): one
        /// standard action (an attack or a maneuver), which is strenuous, so after it the orc drops to -1 hp and is dying
        /// (the damage comes once the act is complete, at the turn end, so the act itself is made while disabled). The
        /// enemy side is then out and the game declares the victory (CORE-011). Before batch 12 the AI's HP gate ended a
        /// disabled creature's turn.
        /// </summary>
        private static ScenarioDef DisabledNpcActs()
        {
            return Rules("rules/disabled-npc-acts", "A disabled AI creature takes one standard action and drops to -1 hp (PHB p.145; AI-053, batch 12 D5)")
                .Covers("AI-053", "PHB p.145", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 4)), 10, 10, Control.Idle)
                .Npc("orc", "orc_warrior", 11, 10, Control.Ai)
                .Hp("orc", 0)
                .Tweak("hero", SturdyDummy)
                .Initiative("orc", "hero")
                .Expect("The orc's turn is an AI turn", Expect.Controller("orc", "ai"))
                .Expect("The disabled orc takes one standard action: one attack or maneuver in round 1", v =>
                {
                    int attacks = v.Attacks("orc", null, false, 1).Count;
                    int maneuvers = v.Of("maneuver").Count(e => e.Round == 1 && e.Str("by") == "orc");
                    return attacks + maneuvers == 1
                        ? ExpectResult.Pass(attacks + " attack(s), " + maneuvers + " maneuver(s)")
                        : ExpectResult.Fail(attacks + " attack(s), " + maneuvers + " maneuver(s)");
                })
                .Expect("The strenuous action drops it to -1 hp once it is complete (PHB p.145)", v =>
                    v.Log(@"takes 1 damage for acting while disabled \(0 → -1 HP\)").Count > 0
                        ? ExpectResult.Pass("logged")
                        : ExpectResult.Fail("no disabled standard-action log line"))
                .Expect("The orc ends dying at -1 hp, out of the fight", v =>
                {
                    JsonObj o = v.Final("orc");
                    int hp = o != null && o.Get("hp") is int h ? h : int.MinValue;
                    return hp == -1 && ScenarioChecks.IsDownSnapshot(o) ? ExpectResult.Pass("hp -1, down") : ExpectResult.Fail("hp " + hp);
                })
                .Expect("The game declares the victory itself", Expect.Outcome(Outcome.Victory))
                .Build();
        }

        /// <summary>
        /// A disabled Ui hero (0 hp) attacks an orc (every d20 a 19; PHB p.145, batch 12 D5, the PC side of
        /// <see cref="DisabledNpcActs"/>). The attack is strenuous: once it is complete the hero is at -1 hp and dying.
        /// <paramref name="killsLastFoe"/> false: a sturdy orc survives, the hero's 5-ft step after the attack is refused
        /// (nothing further after a strenuous act that leaves it dying), the 1 hp comes at the turn end and the party is
        /// out, a defeat. True: the orc is at 1 hp and the attack drops it, so the act decides the fight and the combat-end
        /// check deals the 1 hp first (GameManager.EvaluateCombatEnd): both sides are out, the hero rolls its
        /// stabilization (a forced 5 on d%, stable) and the party wins (CORE-038).
        /// </summary>
        private static ScenarioDef DisabledPcActs(bool killsLastFoe)
        {
            ScenarioBuilder b = Rules(killsLastFoe ? "rules/disabled-pc-wins-ui" : "rules/disabled-pc-acts-ui",
                    killsLastFoe
                        ? "A disabled PC that drops the last foe takes its strenuous 1 hp before the fight is decided (PHB p.145; CORE-038)"
                        : "A disabled PC takes one standard action, nothing further, and drops to -1 hp (PHB p.145; batch 12 D5)")
                .Covers("AI-053", "PHB p.145", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 4)), 10, 10, Control.Ui)
                .Npc("orc", "orc_warrior", 11, 10, Control.Idle)
                .Hp("hero", 0)
                .Tweak("hero", StripOffHand)
                .Force(20, 19, null, -1)
                .Force(100, 5, CharacterController.StabilizationCheckContext, -1)
                .Initiative("hero", "orc")
                .Turn("hero", 1,
                    Step.Assert("the disabled hero starts limited to a single action", ctx =>
                        ctx.Get("hero").Actions.SingleActionOnly && !ctx.Get("hero").Actions.HasFullRoundAction),
                    Step.Attack("orc"),
                    Step.FiveFootStep(9, 10))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The disabled hero makes one attack (a win ends the fight inside the step, so the attack event is counted)", v =>
                    v.Attacks("hero", "orc", false, 1).Count == 1
                        ? ExpectResult.Pass("1 attack")
                        : ExpectResult.Fail(v.Attacks("hero", "orc", false, 1).Count + " attack(s)"))
                .Expect("The strenuous attack drops it to -1 hp once it is complete (PHB p.145)", v =>
                    v.Log(@"Hero takes 1 damage for acting while disabled \(0 → -1 HP\)").Count == 1
                        ? ExpectResult.Pass("logged once")
                        : ExpectResult.Fail(v.Log(@"Hero takes 1 damage for acting while disabled").Count + " log line(s)"));
            if (killsLastFoe)
                b.Hp("orc", 1)
                 .Expect("The act decided the fight: both sides out, the hero rolls to stabilize first (CORE-038)", v =>
                    v.Log("Both sides are down at once").Count > 0 ? ExpectResult.Pass("tie line") : ExpectResult.Fail("no tie line"))
                 .Expect("The hero ends stable at -1 hp", v =>
                    {
                        JsonObj hero = v.Final("hero");
                        bool ok = hero != null && hero.Get("hp") is int hp && hp == -1 && hero.Get("st") is HPState st && st == HPState.Stable;
                        return ok ? ExpectResult.Pass("hero -1/Stable") : ExpectResult.Fail("hero " + hero?.Get("hp") + "/" + hero?.Get("st"));
                    })
                 .Expect("The party wins after the roll-out", Expect.Outcome(Outcome.Victory));
            else
                b.Tweak("orc", SturdyDummy)
                 .Expect("No 5-ft step after the strenuous act (PHB p.145)", Expect.StepStatus("hero", 1, "FiveFootStep", 0, "refused", "skipped"))
                 .Expect("The hero did not move", v =>
                    v.Moves("hero").Count == 0 ? ExpectResult.Pass("no move") : ExpectResult.Fail(v.Moves("hero").Count + " move event(s)"))
                 .Expect("The hero ends dying at -1 hp, and the party is out", v =>
                    {
                        JsonObj hero = v.Final("hero");
                        int hp = hero != null && hero.Get("hp") is int h ? h : int.MinValue;
                        return hp == -1 && ScenarioChecks.IsDownSnapshot(hero) ? ExpectResult.Pass("hp -1, down") : ExpectResult.Fail("hp " + hp);
                    })
                 .Expect("The game declares the defeat itself", Expect.Outcome(Outcome.Defeat));
            return b.Expect("The checks pass", Expect.AssertsPass()).Build();
        }

        // ── Pin release (CMB-089, CMB-122) ──────────────────────────────

        /// <summary>The orc's square, which the hero moves into when it grapples (PHB p.156) and both share after the release.</summary>
        private static readonly Vector2Int SharedSquare = new Vector2Int(11, 10);

        private static ScenarioDef PinRelease()
        {
            return Rules("rules/pin-release-ends-grapple", "Releasing a pin ends the grapple for both (owner decision CMB-089; PHB p.156-157)")
                .Covers("CMB-089", "CMB-122", "PHB p.156-157")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6, "Improved Grapple")), 10, 10, Control.Ui)
                .Npc("orc", "orc_grapple_drill", 11, 10, Control.Scripted)
                .Tweak("hero", StripOffHand)
                .Initiative("hero", "orc")
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", -1)
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Grapple, "orc"))
                .Turn("orc", 1, Step.Pass())
                .AiWhenUnscripted("orc")
                .Turn("hero", 2, Step.GrappleAction("Pin"), Step.GrappleAction("ReleasePin"), Step.Move(9, 12))
                .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                .Expect("Round 1: Improved Grapple, no AoO, both grappled", v =>
                {
                    if (v.AoOs(null, "hero", "maneuver").Count > 0) return ExpectResult.Fail("the grapple provoked");
                    TraceEvent m = v.Maneuvers("hero", SpecialAttackType.Grapple).FirstOrDefault();
                    if (m == null || !m.Bool("success")) return ExpectResult.Fail("no successful grapple");
                    JsonObj h = v.Snapshot("hero", 2, "hero"), o = v.Snapshot("orc", 2, "hero");
                    return HasCond(h, "Grappled") && HasCond(o, "Grappled") ? ExpectResult.Pass("both grappled at round 2", m.Seq) : ExpectResult.Fail("not both grappled at round 2", m.Seq);
                })
                .Expect("Round 2: the pin and the release are done", Expect.All(
                    Expect.StepStatus("hero", 2, "GrappleAction(Pin)", 0, "done"),
                    Expect.StepStatus("hero", 2, "GrappleAction(ReleasePin)", 0, "done")))
                .Expect("After the release neither creature is grappled or pinned", v =>
                {
                    TraceEvent release = v.Steps("hero", "GrappleAction(ReleasePin)", 2).FirstOrDefault();
                    if (release == null) return ExpectResult.Fail("no release step");
                    JsonObj h = v.Final("hero"), o = v.Final("orc");
                    foreach (JsonObj s in new[] { h, o })
                        if (HasCond(s, "Grappled") || HasCond(s, "Pinned") || (s != null && s.Get("gr") is bool g && g))
                            return ExpectResult.Fail(s.Get("k") + " still grappled or pinned", release.Seq);
                    return ExpectResult.Pass("grapple ended", release.Seq);
                })
                .Expect("The hero leaves the shared square with a move action after the release and ends at (9,12) (CMB-122; PHB p.148, p.157)", v =>
                {
                    TraceEvent release = v.Steps("hero", "GrappleAction(ReleasePin)", 2).FirstOrDefault();
                    if (release == null) return ExpectResult.Fail("no release step");
                    TraceEvent mv = v.Moves("hero", 2).FirstOrDefault(e => e.Seq > release.Seq);
                    if (mv == null) return ExpectResult.Fail("no move after the release", release.Seq);
                    if (!(mv.Get("from") is Vector2Int start) || start != SharedSquare) return ExpectResult.Fail("the first move starts at " + mv.Get("from") + ", not the shared square " + SharedSquare, mv.Seq);
                    // Read the square at the orc's round-2 turn start: the AI orc may grapple or bull rush the hero later.
                    JsonObj hs = v.Snapshot("hero", 2, "orc");
                    if (ScenarioChecks.IsDownSnapshot(hs)) return ExpectResult.Inconclusive("the hero was dropped by an AoO");
                    Vector2Int? h = Pos(hs);
                    return h == new Vector2Int(9, 12) ? ExpectResult.Pass("move #" + mv.Seq + " from " + start + ", hero at " + h, mv.Seq) : ExpectResult.Fail("hero ends at " + h, mv.Seq);
                })
                .Expect("The Move step is done", Expect.StepStatus("hero", 2, "Move", 0, "done"))
                .Expect("The orc's round-2 turn is an ordinary AI turn, not grappling", v =>
                {
                    TraceEvent t = v.TurnsOf("orc").FirstOrDefault(e => e.Round == 2);
                    if (t == null) return ExpectResult.Inconclusive("no orc turn in round 2");
                    JsonObj o = v.Snapshot("orc", 2, "orc");
                    bool gr = o != null && o.Get("gr") is bool g && g;
                    return t.Str("controller") == "ai" && !gr ? ExpectResult.Pass("ai, free", t.Seq) : ExpectResult.Fail("controller " + t.Str("controller") + ", grappling " + gr, t.Seq);
                })
                .Build();
        }

        private static ScenarioDef PinReleaseFiveFootStep()
        {
            return Rules("rules/pin-release-5ft", "After releasing a pin the releaser can leave the shared square with a 5-foot step (CMB-089)")
                .Covers("CMB-089", "CMB-122", "PHB p.144")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6, "Improved Grapple")), 10, 10, Control.Ui)
                .Npc("orc", "orc_grapple_drill", 11, 10, Control.Scripted)
                .Tweak("hero", StripOffHand)
                .Initiative("hero", "orc")
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", -1)
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Grapple, "orc"))
                .Turn("orc", 0, Step.Pass())
                .Turn("hero", 2, Step.GrappleAction("Pin"), Step.GrappleAction("ReleasePin"), Step.FiveFootStep(10, 10))
                .Expect("The pin, the release and the 5-foot step are done", Expect.All(
                    Expect.StepStatus("hero", 2, "GrappleAction(Pin)", 0, "done"),
                    Expect.StepStatus("hero", 2, "GrappleAction(ReleasePin)", 0, "done"),
                    Expect.StepStatus("hero", 2, "FiveFootStep", 0, "done")))
                .Expect("The two creatures end apart and free", v =>
                {
                    JsonObj h = v.Final("hero"), o = v.Final("orc");
                    if (Pos(h) == Pos(o)) return ExpectResult.Fail("both at " + Pos(h));
                    foreach (JsonObj s in new[] { h, o })
                        if (HasCond(s, "Grappled") || HasCond(s, "Pinned"))
                            return ExpectResult.Fail(s.Get("k") + " still grappled or pinned");
                    return ExpectResult.Pass("hero at " + Pos(h) + ", orc at " + Pos(o));
                })
                .Build();
        }

        /// <summary>
        /// After a pin release both creatures stay in one square (CMB-089). Either one leaves it with ordinary movement
        /// through the shared path-finding and movement executors (CMB-122): a withdraw or a charge by the Ui hero
        /// (released at the start of its round-3 renewal turn, a free action, so the full round is left), or a move,
        /// withdraw or charge by the scripted orc on the NPC path. The creature that stays is not moved: it remains in
        /// the square until it moves itself (PHB p.148 forbids only ending a move there; PHB p.157 moves only an escaper).
        /// </summary>
        private static ScenarioDef PinReleaseLeave(bool heroLeaves, string how)
        {
            string leaver = heroLeaves ? "hero" : "orc";
            string stayer = heroLeaves ? "orc" : "hero";
            string id = "rules/pin-release-" + (heroLeaves ? "ui-" : "npc-") + how;
            int leaveRound = heroLeaves ? 3 : 2;
            string stepLabel = how == "move" ? "Move" : how == "withdraw" ? "Withdraw" : "Charge";
            Step leave = how == "move" ? Step.Move(13, 10)
                : how == "withdraw" ? (heroLeaves ? Step.Withdraw(7, 10) : Step.Withdraw(14, 10))
                : Step.Charge(heroLeaves ? "goblin" : "ally");
            string title = (heroLeaves ? "The Ui releaser" : "The released NPC") + " leaves the square shared after a pin release with a "
                + how + "; the other creature stays (CMB-122; PHB p.148, p.157" + (how == "charge" ? ", p.154" : how == "withdraw" ? ", p.143" : "") + ")";

            ScenarioBuilder b = Rules(id, title)
                .Covers("CMB-122", "CMB-089", "PHB p.148", "PHB p.157", "PC_NPC_PARITY")
                .MaxRounds(leaveRound)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6, "Improved Grapple")), 10, 10, Control.Ui)
                .Npc("orc", "orc_grapple_drill", 11, 10, Control.Scripted)
                .Tweak("hero", StripOffHand)
                // Sturdy since combat basics step 20: the won hold's unarmed strike damage (nonlethal, PHB p.156) and an attack
                // of opportunity as the orc leaves could knock it out before its leaving step is checked.
                .Tweak("orc", SturdyDummy)
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", -1)
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Grapple, "orc"));
            if (how == "charge" && heroLeaves)
                b.Npc("goblin", "goblin", 16, 10, Control.Idle).Initiative("hero", "orc", "goblin");
            else if (how == "charge")
                b.Pc("ally", ActorSource.Stats(() => Fighter("Ally", 6)), 16, 10, Control.Idle).Initiative("hero", "orc", "ally");
            else
                b.Initiative("hero", "orc");

            if (heroLeaves)
            {
                // Round 2 pins; round 3 is the pinner's renewal turn, where the release is free (PHB p.157, CMB-120).
                b.Turn("orc", 0, Step.Pass())
                 .Turn("hero", 2, Step.GrappleAction("Pin"))
                 .Turn("hero", 3, Step.GrappleAction("ReleasePin"), leave);
            }
            else
            {
                b.Turn("orc", 1, Step.Pass())
                 .Turn("hero", 2, Step.GrappleAction("Pin"), Step.GrappleAction("ReleasePin"))
                 .Turn("orc", 2, leave);
            }

            if (how == "withdraw")
                b.Expect("Leaving the shared start square of a withdraw provokes no AoO from the visible " + stayer + " (PHB p.143, GRID-001)", v =>
                {
                    TraceEvent release = v.Steps("hero", "GrappleAction(ReleasePin)").FirstOrDefault();
                    if (release == null) return ExpectResult.Fail("no release step");
                    TraceEvent mv = v.Moves(leaver, leaveRound).FirstOrDefault(e => e.Seq > release.Seq);
                    if (mv == null) return ExpectResult.Fail("no move after the release", release.Seq);
                    List<TraceEvent> early = v.AoOs(stayer, leaver, "movement").Where(e => e.Seq > release.Seq && e.Seq < mv.Seq).ToList();
                    return early.Count == 0
                        ? ExpectResult.Pass("no movement AoO before the first step #" + mv.Seq, mv.Seq)
                        : ExpectResult.Fail(early.Count + " movement AoO(s) before the first step", early.Select(e => e.Seq).Concat(new[] { mv.Seq }).ToArray());
                });

            return b
                .Expect("The release is done", Expect.StepStatus("hero", leaveRound, "GrappleAction(ReleasePin)", 0, "done"))
                .Expect("Both creatures share the square when the " + leaver + "'s turn begins (no forced separation)", v =>
                {
                    JsonObj h = v.Snapshot("hero", leaveRound, leaver), o = v.Snapshot("orc", leaveRound, leaver);
                    if (h == null || o == null) return ExpectResult.Fail("no snapshot at the " + leaver + "'s round-" + leaveRound + " turn start");
                    if (heroLeaves)
                        return Pos(h) == SharedSquare && Pos(o) == SharedSquare && HasCond(o, "Pinned")
                            ? ExpectResult.Pass("both at " + SharedSquare + ", orc pinned until the release") : ExpectResult.Fail("hero at " + Pos(h) + ", orc at " + Pos(o));
                    bool free = !HasCond(h, "Grappled") && !HasCond(o, "Grappled") && !HasCond(o, "Pinned");
                    return Pos(h) == SharedSquare && Pos(o) == SharedSquare && free
                        ? ExpectResult.Pass("both at " + SharedSquare + ", free") : ExpectResult.Fail("hero at " + Pos(h) + ", orc at " + Pos(o) + ", free " + free);
                })
                .Expect("The " + stepLabel + " step is done", Expect.StepStatus(leaver, leaveRound, stepLabel, 0, "done"))
                .Expect("The " + leaver + "'s first move after the release starts in the shared square and leaves it (CMB-122)", v =>
                {
                    TraceEvent release = v.Steps("hero", "GrappleAction(ReleasePin)").FirstOrDefault();
                    if (release == null) return ExpectResult.Fail("no release step");
                    TraceEvent mv = v.Moves(leaver, leaveRound).FirstOrDefault(e => e.Seq > release.Seq);
                    if (mv == null) return ExpectResult.Fail("no move after the release", release.Seq);
                    return mv.Get("from") is Vector2Int start && start == SharedSquare && mv.Get("to") is Vector2Int to && to != SharedSquare
                        ? ExpectResult.Pass(mv.Str("type") + " " + start + " -> " + to, mv.Seq)
                        : ExpectResult.Fail("first move " + mv.Get("from") + " -> " + mv.Get("to"), mv.Seq);
                })
                .Expect("The " + stayer + " stays in the shared square; the " + leaver + " ends elsewhere", v =>
                {
                    JsonObj st = v.Final(stayer), lv = v.Final(leaver);
                    if (ScenarioChecks.IsDownSnapshot(lv)) return ExpectResult.Inconclusive("the " + leaver + " was dropped by an AoO");
                    return Pos(st) == SharedSquare && Pos(lv) != SharedSquare
                        ? ExpectResult.Pass(stayer + " at " + Pos(st) + ", " + leaver + " at " + Pos(lv))
                        : ExpectResult.Fail(stayer + " at " + Pos(st) + ", " + leaver + " at " + Pos(lv));
                })
                .Build();
        }

        /// <summary>
        /// The Ui hero pins and releases the orc, then ends its turn in the shared square. The orc's own AI turn starts in
        /// that square with an enemy at distance 0 (CMB-122's NPC symptom: an AI that advanced spent its move action and
        /// stayed). The hero is in the orc's reach there (PHB p.149, owner ruling CMB-131), so the AI may attack it from
        /// the shared square or leave first (a move provokes from the hero, a 5-foot step does not); either way it acts
        /// against the hero.
        /// </summary>
        private static ScenarioDef PinReleaseAiStayer()
        {
            return Rules("rules/pin-release-ai-stayer", "The AI orc left in the square shared after a pin release acts against the hero on its own turn (CMB-122, CMB-131; PHB p.148, p.149, p.157)")
                .Covers("CMB-122", "CMB-131", "CMB-089", "PHB p.148", "PHB p.149", "PHB p.157", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6, "Improved Grapple")), 10, 10, Control.Ui)
                .Npc("orc", "orc_grapple_drill", 11, 10, Control.Scripted)
                .Tweak("hero", StripOffHand)
                .Initiative("hero", "orc")
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", -1)
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Grapple, "orc"))
                .Turn("orc", 1, Step.Pass())
                .AiWhenUnscripted("orc")
                .Turn("hero", 2, Step.GrappleAction("Pin"), Step.GrappleAction("ReleasePin"), Step.EndTurn())
                .Expect("The pin and the release are done", Expect.All(
                    Expect.StepStatus("hero", 2, "GrappleAction(Pin)", 0, "done"),
                    Expect.StepStatus("hero", 2, "GrappleAction(ReleasePin)", 0, "done")))
                .Expect("The orc's round-2 turn is an AI turn that starts free in the shared square", v =>
                {
                    TraceEvent t = v.TurnsOf("orc").FirstOrDefault(e => e.Round == 2);
                    if (t == null) return ExpectResult.Fail("no orc turn in round 2");
                    JsonObj o = v.Snapshot("orc", 2, "orc"), h = v.Snapshot("hero", 2, "orc");
                    bool free = o != null && !HasCond(o, "Grappled") && !HasCond(o, "Pinned") && !(o.Get("gr") is bool g && g);
                    return t.Str("controller") == "ai" && free && Pos(o) == SharedSquare && Pos(h) == SharedSquare
                        ? ExpectResult.Pass("ai, free, both at " + SharedSquare, t.Seq)
                        : ExpectResult.Fail("controller " + t.Str("controller") + ", free " + free + ", orc at " + Pos(o) + ", hero at " + Pos(h), t.Seq);
                })
                .Expect("The orc attacks the hero or uses a maneuver on it in round 2, from the shared square or after leaving it (CMB-131)", v =>
                {
                    TraceEvent t = v.TurnsOf("orc").FirstOrDefault(e => e.Round == 2);
                    if (t == null) return ExpectResult.Fail("no orc turn in round 2");
                    TraceEvent act = v.Attacks("orc", "hero", aoo: false, round: 2).FirstOrDefault(e => e.Seq > t.Seq)
                        ?? v.Maneuvers("orc").FirstOrDefault(e => e.Round == 2 && e.Seq > t.Seq && e.Str("target") == "hero");
                    if (act != null)
                    {
                        TraceEvent mv = v.Moves("orc", 2).FirstOrDefault(e => e.Seq < act.Seq);
                        return ExpectResult.Pass(act.Ev + " #" + act.Seq + (mv == null ? " from the shared square" : " after " + mv.Str("type") + " " + mv.Get("from") + " -> " + mv.Get("to")), act.Seq);
                    }
                    return ScenarioChecks.IsDownSnapshot(v.Final("orc")) ? ExpectResult.Inconclusive("the orc went down") : ExpectResult.Fail("no attack or maneuver on the hero in round 2", t.Seq);
                })
                .Expect("If the orc leaves the shared square with a move, the hero takes its AoO (CMB-131; PHB p.137); a 5-foot step provokes nothing", v =>
                {
                    TraceEvent mv = v.Moves("orc", 2).FirstOrDefault(e => e.Get("from") is Vector2Int f && f == SharedSquare);
                    if (mv == null) return ExpectResult.Pass("the orc did not leave the shared square");
                    // The move event's type never names a 5-foot step: read it from the orc's round-2 turn-end economy
                    // (ActionEconomy.HasMoved5Ft). A full-round move with no attack or maneuver is a withdraw, whose first
                    // square does not provoke (PHB p.143); a charge is full-round too but attacks, and provokes on leaving.
                    TraceEvent end = v.Of("turn_end").FirstOrDefault(e => e.Round == 2 && e.Str("actor") == "orc" && e.Seq > mv.Seq);
                    JsonObj econ = end != null ? end.Get("econ") as JsonObj : null;
                    if (econ == null) return ExpectResult.Inconclusive("no orc turn end after the move (the orc went down?)");
                    bool fiveFoot = econ.Get("five") is bool five && five;
                    bool fullRound = econ.Get("full") is bool full && full;
                    bool acted = v.Attacks("orc", null, aoo: false, round: 2).Any(e => e.Seq > mv.Seq)
                        || v.Maneuvers("orc").Any(e => e.Round == 2 && e.Seq > mv.Seq);
                    TraceEvent aoo = v.AoOs("hero", "orc", "movement").FirstOrDefault(e => e.Round == 2);
                    if (fiveFoot)
                        return aoo == null ? ExpectResult.Pass("5-foot step, no AoO", mv.Seq) : ExpectResult.Fail("the 5-foot step provoked AoO #" + aoo.Seq, mv.Seq);
                    if (fullRound && !acted)
                        return ExpectResult.Inconclusive("a full-round move without an attack (a withdraw: its first square does not provoke)");
                    return aoo != null && aoo.Seq < mv.Seq ? ExpectResult.Pass(mv.Str("type") + ", AoO #" + aoo.Seq, aoo.Seq) : ExpectResult.Fail("no movement AoO by the hero before " + mv.Str("type") + " #" + mv.Seq, mv.Seq);
                })
                .Build();
        }

        /// <summary>
        /// Owner ruling 2026-10-08 (CMB-131): a creature threatens its own square (PHB p.149, p.137), so after a pin
        /// release the scripted NPC orc that leaves the shared square with a one-square move provokes an AoO from the Ui
        /// hero left in it. Before the ruling that move provoked nothing: the square it ends in is never left, and the
        /// shared square was not threatened. A 5-foot step out of it provokes nothing (PHB p.144).
        /// </summary>
        private static ScenarioDef SharedSquareLeave(bool fiveFoot)
        {
            Step leave = fiveFoot ? Step.FiveFootStep(12, 10) : Step.Move(12, 10);
            string stepLabel = fiveFoot ? "FiveFootStep" : "Move";
            ScenarioBuilder b = Rules(fiveFoot ? "rules/shared-square-5ft-no-aoo" : "rules/shared-square-move-aoo",
                    fiveFoot
                        ? "A 5-foot step out of a square shared after a pin release provokes nothing from the creature left in it (PHB p.144; CMB-131)"
                        : "A one-square move out of a square shared after a pin release provokes from the creature left in it (PHB p.137, p.149; CMB-131)")
                .Covers("CMB-131", "CMB-089", "PHB p.137", "PHB p.149", fiveFoot ? "PHB p.144" : "PHB p.138", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6, "Improved Grapple")), 10, 10, Control.Ui)
                .Npc("orc", "orc_grapple_drill", 11, 10, Control.Scripted)
                .Tweak("hero", StripOffHand)
                // Sturdy since TST-060: the won hold's unarmed strike damage (nonlethal, PHB p.156; combat basics step 20) and a
                // confirmed critical could knock the orc out before the later steps are checked (seed 4 did).
                .Tweak("orc", SturdyDummy)
                .Initiative("hero", "orc")
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", -1)
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Grapple, "orc"))
                .Turn("orc", 1, Step.Pass())
                .Turn("hero", 2, Step.GrappleAction("Pin"), Step.GrappleAction("ReleasePin"), Step.EndTurn())
                .Turn("orc", 2, leave)
                .Expect("The pin and the release are done", Expect.All(
                    Expect.StepStatus("hero", 2, "GrappleAction(Pin)", 0, "done"),
                    Expect.StepStatus("hero", 2, "GrappleAction(ReleasePin)", 0, "done")))
                .Expect("Both creatures share the square, free, when the orc's round-2 turn begins", v =>
                {
                    JsonObj h = v.Snapshot("hero", 2, "orc"), o = v.Snapshot("orc", 2, "orc");
                    if (h == null || o == null) return ExpectResult.Fail("no snapshot at the orc's round-2 turn start");
                    bool free = !HasCond(h, "Grappled") && !HasCond(o, "Grappled") && !HasCond(o, "Pinned");
                    return Pos(h) == SharedSquare && Pos(o) == SharedSquare && free
                        ? ExpectResult.Pass("both at " + SharedSquare + ", free") : ExpectResult.Fail("hero at " + Pos(h) + ", orc at " + Pos(o) + ", free " + free);
                })
                .Expect("The orc's " + stepLabel + " is done and takes it from the shared square to (12,10)", v =>
                {
                    ExpectResult r = Expect.StepStatus("orc", 2, stepLabel, 0, "done")(v);
                    if (!r.IsPass) return r;
                    TraceEvent mv = v.Moves("orc", 2).FirstOrDefault();
                    if (mv == null) return ExpectResult.Fail("no orc move in round 2");
                    return mv.Get("from") is Vector2Int f && f == SharedSquare && mv.Get("to") is Vector2Int t && t == new Vector2Int(12, 10)
                        ? ExpectResult.Pass(mv.Str("type") + " " + f + " -> " + t, mv.Seq) : ExpectResult.Fail("move " + mv.Get("from") + " -> " + mv.Get("to"), mv.Seq);
                });
            if (fiveFoot)
                b.Expect("The 5-foot step provokes no AoO (PHB p.144)", Expect.None("aoo", null));
            else
                b.Expect("Exactly one AoO by the hero, for movement, before the orc leaves the shared square (PHB p.137, p.149; CMB-131)", Expect.All(
                        Expect.Count("aoo", e => e.Str("by") == "hero" && e.Str("target") == "orc" && e.Str("trigger") == "movement", 1, 1),
                        Expect.AoOBefore("hero", "orc", e => e.Ev == "move" && e.Str("actor") == "orc")))
                 .Expect("No other AoO", Expect.Count("aoo", null, 1, 1));
            return b.Build();
        }

        /// <summary>
        /// Coup de grace on a helpless square-mate (PHB p.153; own square in reach, PHB p.149, owner ruling CMB-131). The
        /// orc is paralyzed throughout; the Ui hero grapples it, pins it, releases the pin at the start of round 3 (a free
        /// action) and presses Coup de Grace, clicking its own square. The button (CanUseCoupDeGraceAttackOption, which
        /// the AI also asks), the target highlight and the resolver share CharacterController.IsInCoupDeGraceReach, so the
        /// coup de grace resolves; before, the button stayed hidden (no adjacent helpless foe) and the resolver refused
        /// the target as "not adjacent".
        /// </summary>
        private static ScenarioDef SharedSquareCoupDeGrace()
        {
            return Rules("rules/shared-square-coup-de-grace", "A coup de grace on a helpless creature in the attacker's own square after a pin release resolves (PHB p.149, p.153; CMB-131)")
                .Covers("CMB-131", "CMB-089", "PHB p.149", "PHB p.153", "PC_NPC_PARITY")
                .MaxRounds(3)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6, "Improved Grapple")), 10, 10, Control.Ui)
                .Npc("orc", "orc_grapple_drill", 11, 10, Control.Scripted)
                .StartCondition("orc", CombatConditionType.Paralyzed, -1)
                // A far, idle second orc keeps the fight going when the coup de grace kills the first, so the step is traced.
                .Npc("watcher", "orc_grapple_drill", 18, 18, Control.Idle)
                .Tweak("hero", StripOffHand)
                .Initiative("hero", "orc")
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", -1)
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Grapple, "orc"))
                .Turn("orc", 0, Step.Pass())
                .Turn("hero", 2, Step.GrappleAction("Pin"))
                .Turn("hero", 3, Step.GrappleAction("ReleasePin"), Step.Maneuver(SpecialAttackType.CoupDeGrace, "orc"))
                .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                .Expect("The pin, the release and the coup de grace are done", Expect.All(
                    Expect.StepStatus("hero", 2, "GrappleAction(Pin)", 0, "done"),
                    Expect.StepStatus("hero", 3, "GrappleAction(ReleasePin)", 0, "done"),
                    Expect.StepStatus("hero", 3, "Maneuver(CoupDeGrace", 0, "done")))
                .Expect("The hero coup de graces the paralyzed orc in the shared square after the release, without moving (PHB p.153)", v =>
                {
                    TraceEvent release = v.Steps("hero", "GrappleAction(ReleasePin)", 3).FirstOrDefault();
                    if (release == null) return ExpectResult.Fail("no release step");
                    JsonObj h = v.Snapshot("hero", 3, "hero"), o = v.Snapshot("orc", 3, "hero");
                    if (Pos(h) != SharedSquare || Pos(o) != SharedSquare) return ExpectResult.Fail("hero at " + Pos(h) + ", orc at " + Pos(o) + " at the hero's round-3 turn start");
                    TraceEvent cdg = v.Maneuvers("hero", SpecialAttackType.CoupDeGrace).FirstOrDefault(e => e.Round == 3 && e.Seq > release.Seq && e.Str("target") == "orc");
                    if (cdg == null) return ExpectResult.Fail("no coup de grace by the hero on the orc after the release", release.Seq);
                    TraceEvent mv = v.Moves("hero", 3).FirstOrDefault(e => e.Seq < cdg.Seq);
                    if (mv != null) return ExpectResult.Fail("the hero moved first (#" + mv.Seq + ")", mv.Seq);
                    return cdg.Bool("success") ? ExpectResult.Pass("coup de grace #" + cdg.Seq + " from " + SharedSquare, cdg.Seq) : ExpectResult.Fail("the coup de grace was refused", cdg.Seq);
                })
                .Expect("No coup de grace is refused as not adjacent", Expect.None("log", e => (e.Str("text") ?? "").Contains("is not adjacent")))
                .Build();
        }

        /// <summary>
        /// Owner ruling 2026-10-08 (CMB-131): creatures sharing a square may melee each other (PHB p.149). The Ui hero
        /// pins the orc in round 2 and releases it at the start of its round-3 renewal turn (a free action, so the full
        /// round is left), then attacks it in the shared square through the Attack button (a click on its own square
        /// picks the square-mate); the scripted orc then attacks the hero on the NPC path. Neither moves first.
        /// </summary>
        private static ScenarioDef SharedSquareMelee()
        {
            return Rules("rules/shared-square-melee", "Creatures sharing a square after a pin release melee each other without moving: the Ui hero and the NPC orc (PHB p.149; CMB-131)")
                .Covers("CMB-131", "CMB-089", "PHB p.137", "PHB p.149", "PC_NPC_PARITY")
                .MaxRounds(3)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6, "Improved Grapple")), 10, 10, Control.Ui)
                .Npc("orc", "orc_grapple_drill", 11, 10, Control.Scripted)
                .Tweak("hero", StripOffHand)
                // Sturdy since TST-060: the won hold's unarmed strike damage (nonlethal, PHB p.156; combat basics step 20) and a
                // confirmed critical could knock the orc out before the later steps are checked (seed 4 did).
                .Tweak("orc", SturdyDummy)
                .Initiative("hero", "orc")
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", -1)
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Grapple, "orc"))
                .Turn("orc", 0, Step.Pass())
                .Turn("hero", 2, Step.GrappleAction("Pin"))
                .Turn("hero", 3, Step.GrappleAction("ReleasePin"), Step.Attack("orc"))
                .Turn("orc", 3, Step.Attack("hero"))
                .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                .Expect("The release and the hero's attack are done", Expect.All(
                    Expect.StepStatus("hero", 3, "GrappleAction(ReleasePin)", 0, "done"),
                    Expect.StepStatus("hero", 3, "Attack", 0, "done")))
                .Expect("The hero attacks the orc in the shared square after the release, without moving (PHB p.149)", v =>
                {
                    TraceEvent release = v.Steps("hero", "GrappleAction(ReleasePin)", 3).FirstOrDefault();
                    if (release == null) return ExpectResult.Fail("no release step");
                    TraceEvent atk = v.Attacks("hero", "orc", aoo: false, round: 3).FirstOrDefault(e => e.Seq > release.Seq);
                    if (atk == null) return ExpectResult.Fail("no hero attack on the orc after the release", release.Seq);
                    TraceEvent mv = v.Moves("hero", 3).FirstOrDefault(e => e.Seq < atk.Seq);
                    return mv == null ? ExpectResult.Pass("attack #" + atk.Seq + " from " + SharedSquare, atk.Seq) : ExpectResult.Fail("the hero moved first (#" + mv.Seq + ")", mv.Seq);
                })
                .Expect("The NPC orc attacks the hero in the shared square on its round-3 turn, without moving (PHB p.149)", v =>
                {
                    TraceEvent t = v.TurnsOf("orc").FirstOrDefault(e => e.Round == 3);
                    if (t == null)
                        return ScenarioChecks.IsDownSnapshot(v.Final("orc")) ? ExpectResult.Inconclusive("the orc went down") : ExpectResult.Fail("no orc turn in round 3");
                    JsonObj o = v.Snapshot("orc", 3, "orc"), h = v.Snapshot("hero", 3, "orc");
                    if (Pos(o) != SharedSquare || Pos(h) != SharedSquare) return ExpectResult.Fail("orc at " + Pos(o) + ", hero at " + Pos(h) + " at the orc's turn start", t.Seq);
                    TraceEvent atk = v.Attacks("orc", "hero", aoo: false, round: 3).FirstOrDefault(e => e.Seq > t.Seq);
                    if (atk == null) return ExpectResult.Fail("no orc attack on the hero in round 3", t.Seq);
                    TraceEvent mv = v.Moves("orc", 3).FirstOrDefault(e => e.Seq < atk.Seq);
                    return mv == null ? ExpectResult.Pass("attack #" + atk.Seq + " from " + SharedSquare, atk.Seq) : ExpectResult.Fail("the orc moved first (#" + mv.Seq + ")", mv.Seq);
                })
                .Expect("The orc's Attack step is done", Expect.StepStatus("orc", 3, "Attack", 0, "done"))
                .Build();
        }

        /// <summary>
        /// A grappling creature takes no ordinary movement (PHB p.156). Grapplers share a square and path-finding accepts a
        /// shared start (CMB-122), so the movement budget keeps a frightened grappler in the grapple: it flees by trying to
        /// escape the grapple (FrightenedBehaviorController.Flee, batch 12 step 7), and with every grapple d20 a 20 and
        /// ties to the higher modifier (hero +13, orc +5) the escape fails, so it stays. The harness applies the Frightened
        /// condition (the effect of a failed save against Cause Fear) from the priest after the hero grapples the orc. The
        /// hero is Scripted, because a Ui grappler is asked whether to oppose the escape, a prompt the harness does not
        /// answer.
        /// </summary>
        private static ScenarioDef GrapplerFearedStays()
        {
            return Rules("rules/grappler-feared-stays", "A frightened grappler flees by trying to escape, not by moving out of the grapple (PHB p.156; CMB-122)")
                .Covers("CMB-122", "PHB p.156", "PHB p.310", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6, "Improved Grapple")), 10, 10, Control.Scripted)
                .Pc("priest", ActorSource.Stats(() => Fighter("Priest", 4)), 5, 10, Control.Scripted)
                .Npc("orc", "orc_grapple_drill", 11, 10, Control.Scripted)
                .Tweak("hero", StripOffHand)
                .Initiative("hero", "priest", "orc")
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", -1)
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Grapple, "orc"))
                .Turn("hero", 2, Step.Pass())
                .Script("priest", FrightenOrc)
                .Expect("The orc is frightened and grappling at its round-1 turn", v =>
                {
                    JsonObj o = v.Snapshot("orc", 1, "orc");
                    if (o == null) return ExpectResult.Fail("no orc snapshot at its round-1 turn");
                    bool gr = o.Get("gr") is bool g && g;
                    return HasCond(o, "Frightened") && gr ? ExpectResult.Pass("frightened, grappling") : ExpectResult.Fail("frightened " + HasCond(o, "Frightened") + ", grappling " + gr);
                })
                .Expect("The orc's turns are AI turns (fear compulsions stay with the AI)", v =>
                {
                    List<TraceEvent> turns = v.TurnsOf("orc");
                    if (turns.Count == 0) return ExpectResult.Fail("no orc turn");
                    TraceEvent other = turns.FirstOrDefault(e => e.Str("controller") != "ai");
                    return other == null ? ExpectResult.Pass(turns.Count + " ai turns") : ExpectResult.Fail("controller " + other.Str("controller"), other.Seq);
                })
                .Expect("The frightened orc's grapple choices are escapes (its flight)", v =>
                {
                    var r = new System.Text.RegularExpressions.Regex(@"Orc Grapple Drill chooses grapple action \[(\w+)\]");
                    List<string> choices = v.Of("log").Where(e => r.IsMatch(e.Str("text") ?? "")).Select(e => r.Match(e.Str("text")).Groups[1].Value).ToList();
                    if (choices.Count == 0) return ExpectResult.Fail("no grapple choice by the orc");
                    string bad = choices.FirstOrDefault(c => c != "OpposedGrappleEscape" && c != "EscapeArtist");
                    return bad == null ? ExpectResult.Pass(string.Join(",", choices)) : ExpectResult.Fail("chose " + bad);
                })
                .Expect("Neither grappler moves after the grapple, and both end in the shared square still grappling", v =>
                {
                    TraceEvent grapple = v.Maneuvers("hero", SpecialAttackType.Grapple).FirstOrDefault();
                    if (grapple == null || !grapple.Bool("success")) return ExpectResult.Fail("no successful grapple");
                    TraceEvent mv = v.Moves("orc").FirstOrDefault(e => e.Seq > grapple.Seq) ?? v.Moves("hero").FirstOrDefault(e => e.Seq > grapple.Seq);
                    if (mv != null) return ExpectResult.Fail(mv.Str("actor") + " moved " + mv.Get("from") + " -> " + mv.Get("to") + " (" + mv.Str("type") + ")", mv.Seq);
                    JsonObj o = v.Final("orc"), h = v.Final("hero");
                    bool og = o != null && o.Get("gr") is bool a && a, hg = h != null && h.Get("gr") is bool b && b;
                    return Pos(o) == SharedSquare && Pos(h) == SharedSquare && og && hg
                        ? ExpectResult.Pass("both at " + SharedSquare + ", grappling", grapple.Seq)
                        : ExpectResult.Fail("orc at " + Pos(o) + " grappling " + og + ", hero at " + Pos(h) + " grappling " + hg, grapple.Seq);
                })
                .Build();
        }

        /// <summary>Priest script: frightens the orc once (the harness stand-in for a failed save against Cause Fear).</summary>
        private static System.Collections.IEnumerator FrightenOrc(ScenarioContext ctx, CharacterController priest)
        {
            CharacterController orc = ctx.Get("orc");
            if (orc != null && orc.Stats != null && !orc.Stats.IsDead && orc.IsGrappling() && !orc.HasCondition(CombatConditionType.Frightened))
            {
                ctx.Gm.ApplyCondition(orc, CombatConditionType.Frightened, 3, priest, sourceCategory: "Harness");
                ctx.Note("priest frightens the orc");
            }
            yield break;
        }

        // ── Pin duration (CMB-120) ──────────────────────────────────────

        private static ScenarioDef PinDurationUi()
        {
            return Rules("rules/pin-duration-ui", "A pin lasts 1 round; pinning again on the next turn holds it another round, otherwise it ends and the grapple goes on (PHB p.156, CMB-120)")
                .Covers("CMB-120", "CMB-089", "PHB p.156", "PC_NPC_PARITY")
                .MaxRounds(4)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6, "Improved Grapple")), 10, 10, Control.Ui)
                .Npc("orc", "orc_grapple_drill", 11, 10, Control.Scripted)
                .Tweak("hero", StripOffHand)
                .Initiative("hero", "orc")
                // Every grapple check is a 20 for both sides; ties go to the higher modifier (the hero's +13).
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", -1)
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Grapple, "orc"))
                .Turn("orc", 0, Step.Pass())
                .Turn("hero", 2, Step.GrappleAction("Pin"))
                .Turn("hero", 3, Step.GrappleAction("Pin"))
                // Round 4: no steps, so the hero ends the turn without pinning again.
                .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                .Expect("Round 2 pins, round 3 pins again", Expect.All(
                    Expect.StepStatus("hero", 2, "GrappleAction(Pin)", 0, "done"),
                    Expect.StepStatus("hero", 3, "GrappleAction(Pin)", 0, "done")))
                .Expect("The orc is pinned on its round-2 turn and still pinned when the hero's round-3 turn starts", v =>
                {
                    JsonObj o2 = v.Snapshot("orc", 2, "orc"), o3 = v.Snapshot("orc", 3, "hero");
                    if (!HasCond(o2, "Pinned")) return ExpectResult.Fail("orc not pinned on its round-2 turn");
                    return HasCond(o3, "Pinned") ? ExpectResult.Pass("pinned at both") : ExpectResult.Fail("the pin ended before the hero could pin again");
                })
                .Expect("Pinning again on the next turn holds the orc another round (PHB p.156)", v =>
                {
                    List<TraceEvent> renewed = v.Log("stays pinned for another round").Where(e => e.Round == 3).ToList();
                    if (renewed.Count == 0) return ExpectResult.Fail("no renewal log in round 3");
                    JsonObj o3 = v.Snapshot("orc", 3, "orc");
                    return HasCond(o3, "Pinned") ? ExpectResult.Pass("orc pinned on its round-3 turn", renewed[0].Seq) : ExpectResult.Fail("orc not pinned on its round-3 turn", renewed[0].Seq);
                })
                .Expect("Without a new pin the pin ends at the end of the hero's round-4 turn; the grapple goes on", v =>
                {
                    List<TraceEvent> ended = v.Log("ends after 1 round").Where(e => e.Round == 4).ToList();
                    if (ended.Count == 0) return ExpectResult.Fail("no pin-end log in round 4");
                    JsonObj h4 = v.Snapshot("orc", 4, "hero"), o4 = v.Snapshot("orc", 4, "orc");
                    if (!HasCond(h4, "Pinned")) return ExpectResult.Fail("the pin had already ended when the hero's round-4 turn started", ended[0].Seq);
                    if (o4 == null) return ExpectResult.Inconclusive("no orc turn in round 4");
                    return !HasCond(o4, "Pinned") && HasCond(o4, "Grappled")
                        ? ExpectResult.Pass("orc grappled, not pinned, on its round-4 turn", ended[0].Seq)
                        : ExpectResult.Fail("orc round 4: pinned " + HasCond(o4, "Pinned") + ", grappled " + HasCond(o4, "Grappled"), ended[0].Seq);
                })
                .Build();
        }

        private static ScenarioDef PinDurationAi()
        {
            return Rules("rules/pin-duration-ai", "An AI pinner with a second attack this turn pins again on its next turn before anything else (PHB p.156, CMB-120)")
                .Covers("CMB-120", "PHB p.156", "PC_NPC_PARITY")
                .MaxRounds(5)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6, "Improved Grapple")), 10, 10, Control.Scripted)
                .Npc("dummy", "target_dummy", 11, 10, Control.Scripted)
                .Initiative("hero", "dummy")
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", -1)
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Grapple, "dummy"))
                .Turn("dummy", 0, Step.Pass())
                .AiWhenUnscripted("hero")
                // The AI pins at its own discretion (ChooseNPCGrappleAction), so a seed range is needed.
                .Expect("Each hero turn that starts with the dummy pinned begins with Pin Opponent, which holds the pin", v =>
                {
                    var r = new System.Text.RegularExpressions.Regex(@"Hero chooses grapple action \[(\w+)\]");
                    int checkedRounds = 0;
                    foreach (TraceEvent turn in v.TurnsOf("hero"))
                    {
                        int round = turn.Round;
                        if (!HasCond(v.Snapshot("dummy", round, "hero"), "Pinned"))
                            continue;
                        TraceEvent first = v.Of("log").FirstOrDefault(e => e.Round == round && e.Seq > turn.Seq && r.IsMatch(e.Str("text") ?? ""));
                        if (first == null) return ExpectResult.Fail("no grapple choice in round " + round, turn.Seq);
                        string action = r.Match(first.Str("text")).Groups[1].Value;
                        if (action != "PinOpponent") return ExpectResult.Fail("round " + round + " began with " + action, first.Seq);
                        JsonObj d = v.Snapshot("dummy", round, "dummy");
                        if (d != null && !HasCond(d, "Pinned")) return ExpectResult.Fail("the won renewal of round " + round + " did not hold the pin", first.Seq);
                        checkedRounds++;
                    }
                    return checkedRounds > 0 ? ExpectResult.Pass(checkedRounds + " renewal turn(s)") : ExpectResult.Inconclusive("the AI never started a turn with the dummy pinned");
                })
                .Build();
        }

        private static ScenarioDef PinDurationAiOneAttack()
        {
            return Rules("rules/pin-duration-ai-one-attack", "A lone AI pinner with one attack deals grapple damage on its next turn instead of renewing, so the pin ends (PHB p.156, CMB-120)")
                .Covers("CMB-120", "CMB-075", "PHB p.156", "PC_NPC_PARITY")
                .MaxRounds(8)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 4, "Improved Grapple")), 10, 10, Control.Scripted)
                .Npc("dummy", "target_dummy", 11, 10, Control.Scripted)
                .Initiative("hero", "dummy")
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", -1)
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Grapple, "dummy"))
                .Turn("dummy", 0, Step.Pass())
                .AiWhenUnscripted("hero")
                // BAB +4 gives one attack a round (PHB p.141); no ally and a non-caster target, so renewing would only
                // trade grapple damage for a hold that helps no one (a pinned creature may only try to escape, PHB p.156,
                // decision D4; this dummy is scripted to pass). The AI pins at its own
                // discretion (ChooseNPCGrappleAction), so a seed range is needed.
                .Expect("Each hero turn that starts with the dummy pinned deals grapple damage, and the pin ends", v =>
                {
                    var r = new System.Text.RegularExpressions.Regex(@"Hero chooses grapple action \[(\w+)\]");
                    int checkedRounds = 0;
                    foreach (TraceEvent turn in v.TurnsOf("hero"))
                    {
                        int round = turn.Round;
                        if (!HasCond(v.Snapshot("dummy", round, "hero"), "Pinned"))
                            continue;
                        TraceEvent first = v.Of("log").FirstOrDefault(e => e.Round == round && e.Seq > turn.Seq && r.IsMatch(e.Str("text") ?? ""));
                        if (first == null) return ExpectResult.Fail("no grapple choice in round " + round, turn.Seq);
                        string action = r.Match(first.Str("text")).Groups[1].Value;
                        if (action != "DamageOpponent") return ExpectResult.Fail("round " + round + " began with " + action, first.Seq);
                        if (!v.Log("does not pin").Any(e => e.Round == round)) return ExpectResult.Fail("no pin-lapse log in round " + round, first.Seq);
                        if (!v.Log("attempts to damage").Any(e => e.Round == round)) return ExpectResult.Fail("no grapple damage attempt in round " + round, first.Seq);
                        JsonObj d = v.Snapshot("dummy", round, "dummy");
                        if (d != null && HasCond(d, "Pinned")) return ExpectResult.Fail("the dummy is still pinned on its round-" + round + " turn", first.Seq);
                        checkedRounds++;
                    }
                    return checkedRounds > 0 ? ExpectResult.Pass(checkedRounds + " lapse turn(s)") : ExpectResult.Inconclusive("the AI never started a turn with the dummy pinned");
                })
                .Build();
        }

        // ── NPC maneuver replaces an iterative (CMB-102) ────────────────

        private static ScenarioDef NpcManeuverReplacesIterative()
        {
            const string TouchMod = @"Touch attack: d20 \d+ ([+-]\d+) =";
            return Rules("rules/npc-maneuver-replaces-iterative", "An NPC's trip replaces one attack of its sequence at that attack's BAB (PHB p.141 Table 8-2, p.158)")
                .Covers("CMB-102", "PHB p.141", "PHB p.158")
                .MaxRounds(3)
                .Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 6, "Improved Trip")), 10, 10, Control.Scripted)
                .Npc("dummy", "target_dummy", 11, 10, Control.Scripted)
                .Initiative("fighter", "dummy")
                // A natural 1 always misses the touch attack, so no trip lands and nothing else changes.
                .Force(20, 1, "Trip touch attack", -1)
                .Turn("dummy", 0, Step.Pass())
                .Turn("fighter", 1, Step.Maneuver(SpecialAttackType.Trip, "dummy"), Step.Attack("dummy"), Step.Maneuver(SpecialAttackType.Trip, "dummy"))
                .Turn("fighter", 2, Step.FullAttack("dummy"), Step.Move(10, 13))
                .Turn("fighter", 3, Step.Maneuver(SpecialAttackType.Trip, "dummy"), Step.Maneuver(SpecialAttackType.Trip, "dummy"), Step.Maneuver(SpecialAttackType.Trip, "dummy"))
                .Expect("Round 1: a trip and one attack use both iteratives; a third action is refused", Expect.All(
                    Expect.Count("maneuver", e => e.Round == 1 && e.Str("by") == "fighter", 1, 1),
                    Expect.Count("attack", e => e.Round == 1 && e.Str("attacker") == "fighter" && !e.Bool("aoo"), 1, 1),
                    Expect.StepStatus("fighter", 1, "Maneuver", 1, "refused")))
                .Expect("The attack after the trip is the second iterative (same modifier as the full attack's second)", v =>
                {
                    List<TraceEvent> r1 = v.Attacks("fighter", null, false, 1), r2 = v.Attacks("fighter", null, false, 2);
                    if (r1.Count != 1 || r2.Count != 2) return ExpectResult.Fail("round 1 " + r1.Count + " attacks, round 2 " + r2.Count);
                    return r1[0].Int("mod") == r2[1].Int("mod") && r2[0].Int("mod") - r2[1].Int("mod") == 5
                        ? ExpectResult.Pass("mods " + r1[0].Int("mod") + " vs [" + r2[0].Int("mod") + "," + r2[1].Int("mod") + "]", r1[0].Seq, r2[1].Seq)
                        : ExpectResult.Fail("mods " + r1[0].Int("mod") + " vs [" + r2[0].Int("mod") + "," + r2[1].Int("mod") + "]", r1[0].Seq, r2[1].Seq);
                })
                .Expect("No move after a full attack (PHB p.143)", Expect.StepStatus("fighter", 2, "Move", 0, "refused"))
                .Expect("Round 3: two trips at BAB +6 then +1 (touch modifiers 5 apart); a third is refused", v =>
                {
                    List<KeyValuePair<TraceEvent, int>> mods = v.LogInts(TouchMod, 3);
                    ExpectResult third = Expect.StepStatus("fighter", 3, "Maneuver", 2, "refused")(v);
                    if (!third.IsPass) return third;
                    int trips = v.Maneuvers("fighter", SpecialAttackType.Trip).Count(e => e.Round == 3);
                    // The modifiers come from the combat log line (CharacterController's touch line); a wording change
                    // must not read as a rules failure.
                    if (mods.Count == 0 && trips > 0)
                        return ExpectResult.Fail("touch-attack log line not found (format changed?): " + trips + " trips in round 3 but no line matches " + TouchMod);
                    if (mods.Count != 2) return ExpectResult.Fail(mods.Count + " trip touch attacks in round 3 (" + trips + " trip events)");
                    return mods[0].Value - mods[1].Value == 5
                        ? ExpectResult.Pass("touch mods " + mods[0].Value + ", " + mods[1].Value, mods[0].Key.Seq, mods[1].Key.Seq)
                        : ExpectResult.Fail("touch mods " + mods[0].Value + ", " + mods[1].Value, mods[0].Key.Seq, mods[1].Key.Seq);
                })
                .Build();
        }

        // ── A maneuver replaces any natural attack at that attack's bonus (CMB-102) ──

        /// <summary>
        /// A Human fighter 4 (BAB +4, STR 16) fighting with a primary bite and two secondary claws and no
        /// weapon (strip the kit with <see cref="StripAllWeapons"/>), with Improved Trip so no trip provokes.
        /// </summary>
        private static CharacterStats NaturalBeast(string name, bool multiattack)
        {
            CharacterStats s = multiattack ? Fighter(name, 4, "Improved Trip", "Multiattack") : Fighter(name, 4, "Improved Trip");
            s.NaturalAttacks.Clear();
            s.NaturalAttacks.Add(new NaturalAttackDefinition { Name = "Bite", DamageDice = 6, DamageCount = 1, Count = 1, IsPrimary = true });
            s.NaturalAttacks.Add(new NaturalAttackDefinition { Name = "Claw", DamageDice = 4, DamageCount = 1, Count = 2, IsPrimary = false, BonusDamageSource = DamageBonusSource.StrengthHalf });
            return s;
        }

        /// <summary>Empties both hands and the gauntlet slot, so the creature fights with its natural attacks.</summary>
        internal static void StripAllWeapons(CharacterController c)
        {
            InventoryComponent inv = c.GetComponent<InventoryComponent>();
            if (inv == null || inv.CharacterInventory == null)
                return;
            inv.CharacterInventory.RightHandSlot = null;
            inv.CharacterInventory.LeftHandSlot = null;
            inv.CharacterInventory.HandsSlot = null;
            inv.CharacterInventory.RecalculateStats();
        }

        /// <summary>The trip touch-attack modifier from a 'maneuver' event whose touch attack missed (check minus the d20).</summary>
        private static int TouchMod(TraceEvent trip) => trip.Int("check") - trip.Int("checkRoll");

        private static ScenarioDef ManeuverReplacesNatural(bool multiattack)
        {
            int secondaryPenalty = multiattack ? 2 : 5;
            string id = multiattack ? "rules/maneuver-replaces-natural-multiattack" : "rules/maneuver-replaces-natural";
            string title = multiattack
                ? "With Multiattack, a trip replacing a secondary natural attack rolls at -2 (MM p.304, p.312)"
                : "A trip replaces any natural attack at that attack's bonus: primary full, secondary -5 (MM p.312, PHB p.141)";
            return Rules(id, title)
                .Covers("CMB-102", "PHB p.141", "MM p.312", "MM p.304")
                .MaxRounds(1)
                .Pc("beast", ActorSource.Stats(() => NaturalBeast("Beast", multiattack)), 10, 10, Control.Scripted)
                .Npc("dummy", "target_dummy", 11, 10, Control.Scripted)
                .Tweak("beast", StripAllWeapons)
                .Initiative("beast", "dummy")
                // A natural 1 always misses the touch attack, so no trip lands and nothing else changes.
                .Force(20, 1, "Trip touch attack", -1)
                .Turn("dummy", 0, Step.Pass())
                // BAB +4 is one iterative, yet the trips take the bite and the first claw, the attack the
                // second claw, and a fourth action finds no natural attack left.
                .Turn("beast", 1, Step.Maneuver(SpecialAttackType.Trip, "dummy"), Step.Maneuver(SpecialAttackType.Trip, "dummy"),
                    Step.Attack("dummy"), Step.Maneuver(SpecialAttackType.Trip, "dummy"))
                .Expect("Two trips and one attack are done; the fourth action is refused", Expect.All(
                    Expect.StepStatus("beast", 1, "Maneuver", 0, "done"),
                    Expect.StepStatus("beast", 1, "Maneuver", 1, "done"),
                    Expect.StepStatus("beast", 1, "Attack", 0, "done"),
                    Expect.StepStatus("beast", 1, "Maneuver", 2, "refused")))
                .Expect("The second trip (in place of a secondary claw) rolls " + secondaryPenalty + " lower than the first (in place of the primary bite)", v =>
                {
                    List<TraceEvent> trips = v.Maneuvers("beast", SpecialAttackType.Trip).Where(e => e.Round == 1).ToList();
                    if (trips.Count != 2) return ExpectResult.Fail(trips.Count + " trips");
                    if (trips.Any(t => t.Int("checkRoll") != 1)) return ExpectResult.Fail("a touch attack was not the forced natural 1");
                    int m0 = TouchMod(trips[0]), m1 = TouchMod(trips[1]);
                    return m0 - m1 == secondaryPenalty
                        ? ExpectResult.Pass("touch mods " + m0 + ", " + m1, trips[0].Seq, trips[1].Seq)
                        : ExpectResult.Fail("touch mods " + m0 + ", " + m1, trips[0].Seq, trips[1].Seq);
                })
                // The trace's 'weapon' is recorded inside PerformSingleAttackWithCrit, before FullAttack names the
                // natural attack, so it reads "Unarmed strike"; the claw is told from the bite by its modifier.
                .Expect("The attack is the remaining claw, at the same bonus as the trip that replaced the other claw", v =>
                {
                    List<TraceEvent> attacks = v.Attacks("beast", null, false, 1);
                    TraceEvent clawTrip = v.Maneuvers("beast", SpecialAttackType.Trip).Where(e => e.Round == 1).Skip(1).FirstOrDefault();
                    if (attacks.Count != 1 || clawTrip == null) return ExpectResult.Fail(attacks.Count + " attacks");
                    return attacks[0].Int("mod") == TouchMod(clawTrip)
                        ? ExpectResult.Pass("claw +" + attacks[0].Int("mod"), attacks[0].Seq, clawTrip.Seq)
                        : ExpectResult.Fail("claw mod " + attacks[0].Int("mod") + " vs trip touch mod " + TouchMod(clawTrip), attacks[0].Seq, clawTrip.Seq);
                })
                .Build();
        }

        private static ScenarioDef ManeuverReplacesNaturalUi()
        {
            return Rules("rules/maneuver-replaces-natural-ui", "A PC's Trip button replaces each natural attack in turn at that attack's bonus (MM p.312, PHB p.141)")
                .Covers("CMB-102", "PHB p.141", "MM p.312", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => NaturalBeast("Hero", false)), 10, 10, Control.Ui)
                .Npc("dummy", "target_dummy", 11, 10, Control.Scripted)
                .Tweak("hero", StripAllWeapons)
                .Initiative("hero", "dummy")
                .Force(20, 1, "Trip touch attack", -1)
                .Turn("dummy", 0, Step.Pass())
                .Turn("hero", 1,
                    Step.Maneuver(SpecialAttackType.Trip, "dummy"),
                    Step.Maneuver(SpecialAttackType.Trip, "dummy"),
                    Step.Assert("the bite and the first claw are marked used; the second claw is not", ctx =>
                    {
                        CharacterController hero = ctx.Get("hero");
                        return ctx.Gm.IsNaturalAttackSequenceIndexUsed(hero, 0)
                            && ctx.Gm.IsNaturalAttackSequenceIndexUsed(hero, 1)
                            && !ctx.Gm.IsNaturalAttackSequenceIndexUsed(hero, 2);
                    }),
                    Step.Maneuver(SpecialAttackType.Trip, "dummy"),
                    Step.Maneuver(SpecialAttackType.Trip, "dummy"))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("Three trips are done and the used natural attacks are marked", Expect.All(
                    Expect.StepStatus("hero", 1, "Maneuver", 0, "done"),
                    Expect.StepStatus("hero", 1, "Maneuver", 1, "done"),
                    Expect.StepStatus("hero", 1, "Maneuver", 2, "done"),
                    Expect.AssertsPass()))
                .Expect("A fourth trip finds no natural attack left", Expect.StepStatus("hero", 1, "Maneuver", 3, "refused", "dropped"))
                .Expect("Trips at the bite, claw, claw bonuses: the second 5 lower than the first, the third equal to the second", v =>
                {
                    List<TraceEvent> trips = v.Maneuvers("hero", SpecialAttackType.Trip).Where(e => e.Round == 1).ToList();
                    if (trips.Count != 3) return ExpectResult.Fail(trips.Count + " trips");
                    int m0 = TouchMod(trips[0]), m1 = TouchMod(trips[1]), m2 = TouchMod(trips[2]);
                    return m0 - m1 == 5 && m1 == m2
                        ? ExpectResult.Pass("touch mods " + m0 + ", " + m1 + ", " + m2, trips[0].Seq, trips[2].Seq)
                        : ExpectResult.Fail("touch mods " + m0 + ", " + m1 + ", " + m2, trips[0].Seq, trips[2].Seq);
                })
                .Build();
        }

        // ── Natural weapons: sunder, disarm and grapple (owner rulings 2026-10-08, CMB-102) ──

        /// <summary>
        /// A Human fighter 6 (BAB +6, STR 16) fighting with the given natural attacks and no weapon (strip the kit
        /// with <see cref="StripAllWeapons"/>), with Improved Sunder, Improved Disarm and Improved Grapple, so no
        /// maneuver provokes and each adds +4 (PHB p.95-96).
        /// </summary>
        private static CharacterStats NaturalManeuverBeast(string name, params NaturalAttackDefinition[] naturals)
        {
            CharacterStats s = Fighter(name, 6, "Improved Sunder", "Improved Disarm", "Improved Grapple");
            s.NaturalAttacks.Clear();
            foreach (NaturalAttackDefinition natural in naturals)
                s.NaturalAttacks.Add(natural);
            return s;
        }

        private static NaturalAttackDefinition NaturalPrimary(string name) =>
            new NaturalAttackDefinition { Name = name, DamageDice = 6, DamageCount = 1, Count = 1, IsPrimary = true };

        private static NaturalAttackDefinition NaturalSecondaryPair(string name) =>
            new NaturalAttackDefinition { Name = name, DamageDice = 4, DamageCount = 1, Count = 2, IsPrimary = false, BonusDamageSource = DamageBonusSource.StrengthHalf };

        /// <summary>The attacker's modifier on a maneuver's check (the check minus the d20; for a grapple whose touch attack hit, the grapple check).</summary>
        private static int CheckMod(TraceEvent maneuver) => maneuver.Int("check") - maneuver.Int("checkRoll");

        /// <summary>A <see cref="SturdyDummyWithoutAoO"/> holding only its main-hand weapon (no armor or off-hand item), so a PC sunder opens no item chooser.</summary>
        private static void SturdyArmedDummyWeaponOnly(CharacterController c)
        {
            SturdyDummyWithoutAoO(c);
            InventoryComponent inv = c.GetComponent<InventoryComponent>();
            if (inv == null || inv.CharacterInventory == null)
                return;
            inv.CharacterInventory.LeftHandSlot = null;
            inv.CharacterInventory.ArmorRobeSlot = null;
            inv.CharacterInventory.RecalculateStats();
        }

        /// <summary>
        /// A bite/claw/claw beast (BAB +6, STR +3, the three Improved feats) sunders with its bite, disarms with a claw and
        /// grapples with the other claw, against a Medium orc holding a greataxe. Every check is forced to fail (the grapple's
        /// touch attack to hit), so the modifiers can be read: the bite sunder at +6 +3 +4 = 13 with no handedness modifier;
        /// the claw disarm 5 lower (secondary, MM p.312; a natural weapon is one-handed of the creature's size, so no
        /// handedness or size term between two Medium creatures, PHB p.155); the claw grapple's opposed check at the full
        /// BAB, 13 again (the -5 is on its touch attack only, MM p.312). Owner rulings 2026-10-08 (CMB-102).
        /// </summary>
        private static ScenarioDef NaturalWeaponManeuvers()
        {
            return Rules("rules/natural-weapon-maneuvers", "A natural weapon sunders, disarms and grapples by the owner's rulings (PHB p.155-158, MM p.312)")
                .Covers("CMB-102", "PHB p.155", "PHB p.156", "PHB p.158", "MM p.312")
                .MaxRounds(1)
                .Pc("beast", ActorSource.Stats(() => NaturalManeuverBeast("Beast", NaturalPrimary("Bite"), NaturalSecondaryPair("Claw"))), 10, 10, Control.Scripted)
                .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                .Tweak("beast", StripAllWeapons)
                .Tweak("orc", SturdyDummyWithoutAoO)
                .Initiative("beast", "orc")
                .Force(20, 1, "Sunder attack roll")
                .Force(20, 20, "Sunder defense roll")
                .Force(20, 1, "Disarm attack roll")
                .Force(20, 20, "Disarm defense roll")
                .Force(20, 20, "Touch attack")
                .Force(20, 1, "Grapple check")
                .Force(20, 20, "Grapple check")
                .Turn("orc", 0, Step.Pass())
                .Turn("beast", 1, Step.Maneuver(SpecialAttackType.Sunder, "orc"), Step.Maneuver(SpecialAttackType.Disarm, "orc"),
                    Step.Maneuver(SpecialAttackType.Grapple, "orc"))
                .Expect("Sunder (bite), disarm and grapple (claws) are all done", Expect.All(
                    Expect.StepStatus("beast", 1, "Maneuver", 0, "done"),
                    Expect.StepStatus("beast", 1, "Maneuver", 1, "done"),
                    Expect.StepStatus("beast", 1, "Maneuver", 2, "done")))
                .Expect("A bite may sunder (slashing and bludgeoning, PHB p.158): +6 BAB +3 STR +4 Improved Sunder, no handedness modifier", v =>
                {
                    TraceEvent sunder = v.Maneuvers("beast", SpecialAttackType.Sunder).FirstOrDefault(e => e.Round == 1);
                    if (sunder == null) return ExpectResult.Fail("no sunder by the beast");
                    if (sunder.Int("checkRoll") != 1) return ExpectResult.Fail("the sunder roll was not the forced 1", sunder.Seq);
                    return CheckMod(sunder) == 13
                        ? ExpectResult.Pass("sunder mod 13", sunder.Seq)
                        : ExpectResult.Fail("sunder mod " + CheckMod(sunder), sunder.Seq);
                })
                .Expect("The claw disarm rolls 5 lower than the bite sunder: secondary -5, a natural weapon gets no handedness modifier (PHB p.155)", v =>
                {
                    TraceEvent sunder = v.Maneuvers("beast", SpecialAttackType.Sunder).FirstOrDefault(e => e.Round == 1);
                    TraceEvent disarm = v.Maneuvers("beast", SpecialAttackType.Disarm).FirstOrDefault(e => e.Round == 1);
                    if (sunder == null || disarm == null) return ExpectResult.Fail("sunder " + (sunder != null) + ", disarm " + (disarm != null));
                    if (disarm.Int("checkRoll") != 1) return ExpectResult.Fail("the disarm roll was not the forced 1", disarm.Seq);
                    return CheckMod(sunder) - CheckMod(disarm) == 5
                        ? ExpectResult.Pass("sunder " + CheckMod(sunder) + ", disarm " + CheckMod(disarm), sunder.Seq, disarm.Seq)
                        : ExpectResult.Fail("sunder " + CheckMod(sunder) + ", disarm " + CheckMod(disarm), sunder.Seq, disarm.Seq);
                })
                .Expect("The claw grapple's opposed check uses the full BAB: the same modifier as the bite sunder (MM p.312)", v =>
                {
                    TraceEvent sunder = v.Maneuvers("beast", SpecialAttackType.Sunder).FirstOrDefault(e => e.Round == 1);
                    TraceEvent grapple = v.Maneuvers("beast", SpecialAttackType.Grapple).FirstOrDefault(e => e.Round == 1);
                    if (sunder == null || grapple == null) return ExpectResult.Fail("sunder " + (sunder != null) + ", grapple " + (grapple != null));
                    if (grapple.Int("checkRoll") != 1) return ExpectResult.Fail("the grapple check was not the forced 1 (did the touch attack miss?)", grapple.Seq);
                    return CheckMod(grapple) == CheckMod(sunder)
                        ? ExpectResult.Pass("grapple check mod " + CheckMod(grapple), grapple.Seq, sunder.Seq)
                        : ExpectResult.Fail("grapple check mod " + CheckMod(grapple) + ", sunder mod " + CheckMod(sunder), grapple.Seq, sunder.Seq);
                })
                .Build();
        }

        /// <summary>A beast whose only natural attack is a gore (piercing, MM p.312) cannot sunder; its step attacks instead.</summary>
        private static ScenarioDef NaturalSunderGoreRefused()
        {
            return Rules("rules/natural-sunder-gore-refused", "A gore deals only piercing damage, so it cannot sunder (PHB p.158, MM p.312)")
                .Covers("CMB-102", "PHB p.158", "MM p.312")
                .MaxRounds(1)
                .Pc("beast", ActorSource.Stats(() => NaturalManeuverBeast("Beast", NaturalPrimary("Gore"))), 10, 10, Control.Scripted)
                .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                .Tweak("beast", StripAllWeapons)
                .Tweak("orc", SturdyDummyWithoutAoO)
                .Initiative("beast", "orc")
                .Turn("orc", 0, Step.Pass())
                .Turn("beast", 1, Step.Maneuver(SpecialAttackType.Sunder, "orc"), Step.Attack("orc"))
                .Expect("The sunder is refused and the gore attacks", Expect.All(
                    Expect.StepStatus("beast", 1, "Maneuver", 0, "refused"),
                    Expect.StepStatus("beast", 1, "Attack", 0, "done")))
                .Expect("No sunder is attempted", Expect.None("maneuver", e => e.Str("by") == "beast"))
                .Build();
        }

        /// <summary>
        /// The PC Sunder button of a gore/claw/claw creature gives up the next unused natural attack, as an NPC gives up the one
        /// at its step (PC_NPC_PARITY; CMB-102 open item 8): refused while the gore (piercing only) is next; after the gore
        /// attacks, the sunder gives up the first claw at the claw's bonus, +6 -5 +3 +4 Improved Sunder = 8.
        /// </summary>
        private static ScenarioDef NaturalSunderUi()
        {
            return Rules("rules/natural-sunder-ui", "A PC's Sunder button needs its next natural attack to sunder: not the gore, then a claw (PHB p.158, MM p.312, PC_NPC_PARITY)")
                .Covers("CMB-102", "PHB p.158", "MM p.312", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => NaturalManeuverBeast("Hero", NaturalPrimary("Gore"), NaturalSecondaryPair("Claw"))), 10, 10, Control.Ui)
                .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                .Tweak("hero", StripAllWeapons)
                .Tweak("orc", SturdyArmedDummyWeaponOnly)
                .Initiative("hero", "orc")
                .Force(20, 1, "Sunder attack roll")
                .Force(20, 20, "Sunder defense roll")
                .Turn("orc", 0, Step.Pass())
                .Turn("hero", 1,
                    Step.Maneuver(SpecialAttackType.Sunder, "orc"),
                    Step.NaturalAttack("orc", "Gore"),
                    Step.Maneuver(SpecialAttackType.Sunder, "orc"),
                    Step.Assert("the gore and the first claw are marked used; the second claw is not", ctx =>
                    {
                        CharacterController hero = ctx.Get("hero");
                        return ctx.Gm.IsNaturalAttackSequenceIndexUsed(hero, 0) && ctx.Gm.IsNaturalAttackSequenceIndexUsed(hero, 1)
                            && !ctx.Gm.IsNaturalAttackSequenceIndexUsed(hero, 2);
                    }))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The first sunder is refused (the gore is next), the gore attacks, the second sunder is done with a claw", Expect.All(
                    Expect.StepStatus("hero", 1, "Maneuver", 0, "refused"),
                    Expect.StepStatus("hero", 1, "NaturalAttack", 0, "done"),
                    Expect.StepStatus("hero", 1, "Maneuver", 1, "done"),
                    Expect.AssertsPass()))
                .Expect("The sunder rolls at the claw's bonus: +6 -5 +3 +4 = 8", v =>
                {
                    List<TraceEvent> sunders = v.Maneuvers("hero", SpecialAttackType.Sunder).Where(e => e.Round == 1).ToList();
                    if (sunders.Count != 1) return ExpectResult.Fail(sunders.Count + " sunders by the hero", sunders.Select(e => e.Seq).ToArray());
                    return CheckMod(sunders[0]) == 8
                        ? ExpectResult.Pass("sunder mod 8", sunders[0].Seq)
                        : ExpectResult.Fail("sunder mod " + CheckMod(sunders[0]), sunders[0].Seq);
                })
                .Build();
        }

        /// <summary>
        /// The size and handedness terms of the disarm and sunder opposed rolls (PHB p.155, p.158): a Medium bite/claw/claw
        /// beast (BAB +6, STR +3, the Improved feats) against a Large ogre (BAB +3, STR +5, size -1) holding its greatclub
        /// (two-handed). Every roll is forced to fail. Only the larger combatant gets +4 per size category; the smaller one
        /// takes no penalty. The bite sunder: 6 +3 +4 = 13 with no handedness or size term (a natural weapon, owner ruling
        /// 2026-10-11, CMB-141);
        /// the ogre 3 +5 -1 +4 greatclub +4 larger = 15. The claw disarm: 1 +3 +4 = 8 (a one-handed weapon of its own size,
        /// owner ruling 2026-10-08); the ogre 15 again.
        /// </summary>
        /// <summary>
        /// A <see cref="SturdyDummyWithoutAoO"/> ogre holding its spawned greatclub (two-handed)
        /// and no armor, so the sunder targets the greatclub.
        /// </summary>
        private static void SturdyOgreWithGreatclub(CharacterController c)
        {
            SturdyDummyWithoutAoO(c);
            InventoryComponent inv = c.GetComponent<InventoryComponent>();
            if (inv == null || inv.CharacterInventory == null)
                return;
            inv.CharacterInventory.ArmorRobeSlot = null;
            inv.CharacterInventory.RecalculateStats();
        }

        private static ScenarioDef NaturalManeuversSize()
        {
            return Rules("rules/natural-maneuvers-size", "Disarm and sunder against a larger foe: only the larger side gets +4, each side its own handedness (PHB p.155, p.158)")
                .Covers("CMB-102", "PHB p.155", "PHB p.158", "MM p.312")
                .MaxRounds(1)
                .Pc("beast", ActorSource.Stats(() => NaturalManeuverBeast("Beast", NaturalPrimary("Bite"), NaturalSecondaryPair("Claw"))), 10, 10, Control.Scripted)
                .Npc("ogre", "ogre", 11, 10, Control.Scripted)
                .Tweak("beast", StripAllWeapons)
                .Tweak("ogre", SturdyOgreWithGreatclub)
                .Initiative("beast", "ogre")
                .Force(20, 1, "Sunder attack roll")
                .Force(20, 20, "Sunder defense roll")
                .Force(20, 1, "Disarm attack roll")
                .Force(20, 20, "Disarm defense roll")
                .Turn("ogre", 0, Step.Pass())
                .Turn("beast", 1, Step.Maneuver(SpecialAttackType.Sunder, "ogre"), Step.Maneuver(SpecialAttackType.Disarm, "ogre"))
                .Expect("Sunder (bite) and disarm (claw) are both done", Expect.All(
                    Expect.StepStatus("beast", 1, "Maneuver", 0, "done"),
                    Expect.StepStatus("beast", 1, "Maneuver", 1, "done")))
                .Expect("Sunder: the Medium bite 13 (no size penalty), the Large ogre's greatclub 15 (+4 two-handed, +4 larger)", v =>
                {
                    TraceEvent sunder = v.Maneuvers("beast", SpecialAttackType.Sunder).FirstOrDefault(e => e.Round == 1);
                    if (sunder == null) return ExpectResult.Fail("no sunder by the beast");
                    if (sunder.Int("checkRoll") != 1 || sunder.Int("opposedRoll") != 20) return ExpectResult.Fail("the sunder rolls were not the forced 1 and 20", sunder.Seq);
                    int opposed = sunder.Int("opposed") - sunder.Int("opposedRoll");
                    return CheckMod(sunder) == 13 && opposed == 15
                        ? ExpectResult.Pass("sunder 13 vs 15", sunder.Seq)
                        : ExpectResult.Fail("sunder " + CheckMod(sunder) + " vs " + opposed, sunder.Seq);
                })
                .Expect("Disarm: the Medium claw 8 (no size penalty), the Large ogre's greatclub 15 (+4 two-handed, +4 larger)", v =>
                {
                    TraceEvent disarm = v.Maneuvers("beast", SpecialAttackType.Disarm).FirstOrDefault(e => e.Round == 1);
                    if (disarm == null) return ExpectResult.Fail("no disarm by the beast");
                    if (disarm.Int("checkRoll") != 1 || disarm.Int("opposedRoll") != 20) return ExpectResult.Fail("the disarm rolls were not the forced 1 and 20", disarm.Seq);
                    int opposed = disarm.Int("opposed") - disarm.Int("opposedRoll");
                    return CheckMod(disarm) == 8 && opposed == 15
                        ? ExpectResult.Pass("disarm 8 vs 15", disarm.Seq)
                        : ExpectResult.Fail("disarm " + CheckMod(disarm) + " vs " + opposed, disarm.Seq);
                })
                .Build();
        }

        // ── Haste's extra attack with natural weapons (PHB p.239; owner decision 2026-10-07, CMB-106) ──

        /// <summary>
        /// The bite/claw/claw beast without weapons, hasted as the Haste spell handler leaves it (GameManager_Spells_H):
        /// the extra attack (ApplyHasteEffect) and the +1 attack, +1 dodge AC and +1 Reflex in the Stats fields the
        /// formulas read (PHB p.239). ApplyHasteEffect alone leaves the +1s out (CMB-147).
        /// </summary>
        private static void HastedBeast(CharacterController c)
        {
            StripAllWeapons(c);
            c.Stats.HasteAttackBonus = 1;
            c.Stats.HasteACBonus = 1;
            c.Stats.HasteReflexBonus = 1;
            c.ApplyHasteEffect(10, null);
        }

        /// <summary>A target dummy with 200 more hit points, so four natural attacks never drop it.</summary>
        private static void SturdyDummy(CharacterController c)
        {
            c.Stats.AdjustMaxHP(200);
            c.Stats.CurrentHP += 200;
        }

        /// <summary>A <see cref="SturdyDummy"/> that makes no attacks of opportunity, so a maneuver against it provokes nothing.</summary>
        private static void SturdyDummyWithoutAoO(CharacterController c)
        {
            SturdyDummy(c);
            c.Stats.CanMakeAttacksOfOpportunity = false;
        }

        /// <summary>Round-1 attack modifiers of <paramref name="key"/> read bite, claw, claw, bite: one Haste attack at the bite's bonus.</summary>
        private static ExpectResult BiteClawClawHasteBite(TraceView v, string key)
        {
            List<TraceEvent> attacks = v.Attacks(key, null, false, 1);
            int[] m = attacks.Select(e => e.Int("mod")).ToArray();
            string mods = "mods [" + string.Join(",", m) + "]";
            int[] seqs = attacks.Select(e => e.Seq).ToArray();
            if (m.Length != 4)
                return ExpectResult.Fail(m.Length + " attacks, " + mods, seqs);
            return m[0] - m[1] == 5 && m[1] == m[2] && m[3] == m[0]
                ? ExpectResult.Pass(mods, seqs)
                : ExpectResult.Fail(mods + ", expected bite, claw (-5), claw, bite", seqs);
        }

        private static ScenarioDef HasteNaturalExtra(bool ui)
        {
            string id = ui ? "rules/haste-natural-extra-ui" : "rules/haste-natural-extra";
            string title = ui
                ? "A hasted PC fighting with natural weapons: the iterative Attack path (OnAttackButtonPressed) makes bite, claw, claw and one Haste bite (PHB p.239, CMB-106)"
                : "A hasted creature's natural full attack adds one natural attack at its normal bonus, the AI's pick (PHB p.239, CMB-106)";
            string key = ui ? "hero" : "beast";
            ScenarioBuilder b = Rules(id, title)
                .Covers("CMB-106", "PHB p.239", "MM p.312", ui ? "PC_NPC_PARITY" : "AI")
                .MaxRounds(1)
                .Pc(key, ActorSource.Stats(() => NaturalBeast(ui ? "Hero" : "Beast", false)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("dummy", "target_dummy", 11, 10, Control.Scripted)
                .Tweak(key, HastedBeast)
                .Tweak("dummy", SturdyDummy)
                .Initiative(key, "dummy")
                .Turn("dummy", 0, Step.Pass());

            if (ui)
            {
                // Each Attack click is one natural step (PerformIterativeSequenceAttack): bite, claw, claw, then
                // with every natural attack used the Haste step with the default natural attack (the bite).
                b.Turn(key, 1, Step.Attack("dummy"), Step.AttackAgain("dummy"), Step.AttackAgain("dummy"),
                        Step.AttackAgain("dummy"), Step.AttackAgain("dummy"))
                 .Expect("The hero's turn is a Ui turn", Expect.Controller(key, "ui"))
                 .Expect("Four attack clicks are done; a fifth finds no attack left", Expect.All(
                     Expect.StepStatus(key, 1, "Attack", 0, "done"),
                     Expect.StepStatus(key, 1, "AttackAgain", 0, "done"),
                     Expect.StepStatus(key, 1, "AttackAgain", 1, "done"),
                     Expect.StepStatus(key, 1, "AttackAgain", 2, "done"),
                     Expect.StepStatus(key, 1, "AttackAgain", 3, "refused", "dropped")));
            }
            else
            {
                // The NPC executor's whole sequence: the AI picks the bite for Haste (no riders, highest bonus).
                b.Turn(key, 1, Step.Attack("dummy"))
                 .Expect("The beast's turn is a scripted turn", Expect.Controller(key, "scripted"))
                 .Expect("The attack step is done", Expect.StepStatus(key, 1, "Attack", 0, "done"));
            }

            return b.Expect("Bite, claw, claw, then one Haste attack at the bite's bonus (PHB p.239; MM p.312; CMB-106)",
                    v => BiteClawClawHasteBite(v, key))
                .Build();
        }

        private static ScenarioDef HasteNaturalButtonsUi()
        {
            // The natural-attack buttons a PC with natural attacks actually has (ActionButtonPanel ->
            // OnNaturalAttackButtonPressed -> CombatFlowService.PerformIterativeSequenceAttack, a step of the attack
            // sequence since batch 13 step 17, CMB-200, with the button's pick). After the bite, pressing the
            // bite again makes the Haste bite while both claws are still unused: the attacker picks the weapon and
            // the moment. A third claw press finds nothing left.
            const string key = "hero";
            return Rules("rules/haste-natural-buttons-ui", "A hasted PC picks Haste's extra natural attack with the natural-attack buttons: bite, Haste bite, claw, claw (PHB p.239, CMB-106)")
                .Covers("CMB-106", "PHB p.239", "MM p.312", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc(key, ActorSource.Stats(() => NaturalBeast("Hero", false)), 10, 10, Control.Ui)
                .Npc("dummy", "target_dummy", 11, 10, Control.Scripted)
                .Tweak(key, HastedBeast)
                .Tweak("dummy", SturdyDummy)
                .Initiative(key, "dummy")
                .Turn("dummy", 0, Step.Pass())
                .Turn(key, 1,
                    Step.NaturalAttack("dummy", "Bite"),
                    Step.NaturalAttack("dummy", "Bite"),
                    Step.Assert("the second bite was the Haste attack; both claws are still unused", ctx =>
                    {
                        CharacterController hero = ctx.Get(key);
                        return hero.ProgressiveAttackPool.HasteExtraNaturalAttackUsed
                            && hero.ProgressiveAttackPool.MainHandStepsUsed == 2
                            && !ctx.Gm.IsNaturalAttackSequenceIndexUsed(hero, 1)
                            && !ctx.Gm.IsNaturalAttackSequenceIndexUsed(hero, 2);
                    }),
                    Step.NaturalAttack("dummy", "Claw"),
                    Step.NaturalAttack("dummy", "Claw"),
                    Step.NaturalAttack("dummy", "Claw"))
                .Expect("The hero's turn is a Ui turn", Expect.Controller(key, "ui"))
                .Expect("Four presses are done and the Haste bite came before the claws", Expect.All(
                    Expect.StepStatus(key, 1, "NaturalAttack", 0, "done"),
                    Expect.StepStatus(key, 1, "NaturalAttack", 1, "done"),
                    Expect.StepStatus(key, 1, "NaturalAttack", 2, "done"),
                    Expect.StepStatus(key, 1, "NaturalAttack", 3, "done"),
                    Expect.AssertsPass()))
                .Expect("A fifth press finds no natural attack left", Expect.StepStatus(key, 1, "NaturalAttack", 4, "refused", "dropped"))
                .Expect("Bite, Haste bite at the bite's bonus, then claw, claw 5 lower (PHB p.239; MM p.312)", v =>
                {
                    List<TraceEvent> attacks = v.Attacks(key, null, false, 1);
                    int[] m = attacks.Select(e => e.Int("mod")).ToArray();
                    string mods = "mods [" + string.Join(",", m) + "]";
                    int[] seqs = attacks.Select(e => e.Seq).ToArray();
                    if (m.Length != 4)
                        return ExpectResult.Fail(m.Length + " attacks, " + mods, seqs);
                    return m[0] == m[1] && m[0] - m[2] == 5 && m[2] == m[3]
                        ? ExpectResult.Pass(mods, seqs)
                        : ExpectResult.Fail(mods + ", expected bite, bite, claw (-5), claw", seqs);
                })
                .Build();
        }

        /// <summary>
        /// The PC Full Attack button and the PC pounce let the player pick Haste's extra natural attack (PHB p.239; owner
        /// decision 2026-10-07, CMB-106: the attacker chooses; CMB-124). The hasted bite/claw/claw hero full attacks the
        /// adjacent dummy (Full Attack button; the coroutine's 5-foot step prompts are skipped), or charges it from three
        /// squares away with Pounce (MM p.313: a full attack at the end of a charge, each attack with the charge's +2).
        /// When the sequence reaches the Haste step the chooser opens with one option per natural-attack type; the step
        /// clicks <paramref name="hasteAttack"/>, or Cancel, which keeps the default (the bite: highest bonus).
        /// </summary>
        private static ScenarioDef HasteNaturalChooserUi(bool pounce, string hasteAttack)
        {
            const string key = "hero";
            bool picked = hasteAttack != null;
            string extra = picked ? hasteAttack : "Bite";
            string id = pounce ? "rules/haste-natural-pounce-ui"
                : picked ? "rules/haste-natural-full-attack-ui" : "rules/haste-natural-full-attack-ui-default";
            string title = pounce
                ? "A hasted PC that pounces picks Haste's extra natural attack: bite, claw, claw, Haste claw, each with the charge's +2 (PHB p.239, MM p.313, CMB-124)"
                : picked
                    ? "The PC Full Attack button lets a hasted PC pick Haste's extra natural attack: bite, claw, claw, Haste claw (PHB p.239, CMB-124)"
                    : "Cancelling the Full Attack button's Haste chooser keeps the default natural attack: bite, claw, claw, Haste bite (CMB-124)";
            string stepLabel = pounce ? "Charge" : "FullAttack";

            ScenarioBuilder b = Rules(id, title)
                .Covers("CMB-124", "CMB-106", "PHB p.239", "MM p.312", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc(key, ActorSource.Stats(() =>
                {
                    CharacterStats s = NaturalBeast("Hero", false);
                    s.HasPounce = pounce;
                    return s;
                }), 10, 10, Control.Ui)
                .Npc("dummy", "target_dummy", pounce ? 13 : 11, 10, Control.Scripted)
                .Tweak(key, HastedBeast)
                .Tweak("dummy", SturdyDummy)
                .Initiative(key, "dummy")
                .Turn("dummy", 0, Step.Pass())
                .Turn(key, 1, pounce ? Step.Charge("dummy", hasteAttack: hasteAttack) : Step.FullAttack("dummy", hasteAttack))
                .Expect("The hero's turn is a Ui turn", Expect.Controller(key, "ui"))
                .Expect("The " + stepLabel + " step is done and the Haste chooser was answered " + (picked ? "with the " + hasteAttack.ToLowerInvariant() : "with Cancel"), v =>
                {
                    List<TraceEvent> steps = v.Steps(key, stepLabel, 1);
                    if (steps.Count == 0)
                        return ExpectResult.Fail("no " + stepLabel + " step");
                    TraceEvent st = steps[0];
                    string note = st.Str("note") ?? "";
                    string wanted = picked ? "Haste chooser: " + hasteAttack : "Haste chooser cancelled (default)";
                    return st.Str("status") == "done" && note.Contains(wanted)
                        ? ExpectResult.Pass(st.Str("step") + " done; " + note, st.Seq)
                        : ExpectResult.Fail(st.Str("step") + " " + st.Str("status") + " (" + note + "), expected done with '" + wanted + "'", st.Seq);
                })
                // The bite rolls +8 (BAB 4, STR +3, Haste +1, PHB p.239), a claw +3 (secondary -5, MM p.312); a pounce adds
                // the charge's +2 to every attack (PHB p.154). The trace's weapon field is not yet set when the attack event fires, so the
                // Haste attack's weapon is read from its modifier: the claw's or the bite's.
                .Expect("Bite, claw, claw, then the Haste " + extra.ToLowerInvariant() + " at its normal bonus"
                    + (pounce ? ", each with the charge's +2: +10, +5, +5, +5 (PHB p.154, p.239; MM p.312-313)" : ": +8, +3, +3, " + (picked ? "+3" : "+8") + " (PHB p.239; MM p.312)"),
                    pounce ? Expect.ModSequence(key, 1, 10, 5, 5, 5)
                        : Expect.ModSequence(key, 1, 8, 3, 3, picked ? 3 : 8));

            return b.Build();
        }

        /// <summary>
        /// CMB-044, CMB-173 (batch 12 step 16): a hasted Ui fighter 6 with a longsword presses Full Attack next to a sturdy
        /// dummy. The button's count (GetPlannedFullAttackCount) now comes from the one iterative ladder with Haste's step
        /// (CharacterCombatStats.GetIterativeAttackCount), so the hero makes both iteratives and Haste's extra attack at
        /// the highest bonus (PHB p.239): BAB 6 + STR 3 + Weapon Focus 1 + Haste 1 = +11, then +6, then +11. Before the fix
        /// the button stopped after two attacks. The tweak sets Haste's +1 attack bonus as the Haste spell does.
        /// </summary>
        private static ScenarioDef HasteWeaponFullAttackUi()
        {
            const string key = "hero";
            return Rules("rules/haste-weapon-full-attack-ui",
                    "The PC Full Attack button makes a hasted fighter's extra weapon attack: +11, +6, then Haste's +11 (PHB p.239; CMB-044, CMB-173)")
                .Covers("CMB-044", "CMB-173", "PHB p.239", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc(key, ActorSource.Stats(() =>
                {
                    CharacterStats s = Fighter("Hero", 6, "Weapon Focus");
                    s.WeaponFocusChoice = "Longsword";
                    return s;
                }), 10, 10, Control.Ui)
                .Npc("dummy", "target_dummy", 11, 10, Control.Scripted)
                .Tweak(key, c =>
                {
                    StripOffHand(c);
                    c.Stats.HasteAttackBonus = 1;
                    c.Stats.HasteACBonus = 1;
                    c.Stats.HasteReflexBonus = 1;
                    c.ApplyHasteEffect(10, null);
                })
                .Tweak("dummy", SturdyDummy)
                .Initiative(key, "dummy")
                .Turn("dummy", 0, Step.Pass())
                .Turn(key, 1,
                    Step.Assert("the hasted hero plans three attacks on the Full Attack button (two iteratives and Haste's)", ctx =>
                        ctx.Get(key).GetPlannedFullAttackCount() == 3),
                    Step.FullAttack("dummy"))
                .Expect("The hero's turn is a Ui turn", Expect.Controller(key, "ui"))
                .Expect("The Full Attack step is done and the planned count included the Haste attack", Expect.All(
                    Expect.StepStatus(key, 1, "FullAttack", 0, "done"),
                    Expect.AssertsPass()))
                .Expect("Three attacks: +11, +6, then Haste's at the highest bonus, +11 (PHB p.239)", Expect.ModSequence(key, 1, 11, 6, 11))
                .Build();
        }

        /// <summary>
        /// CMB-018 (batch 12 step 2): a Ui fighter 3 charges a dummy from three squares away and ends opposite an ally
        /// fighter that threatens it, so the charge attack gets the flanking +2 as well as the charge's +2 (PHB p.153,
        /// p.154). Flanking is computed from the square where the charge ends, as NPCExecuteCharge does.
        /// </summary>
        private static ScenarioDef ChargeFlankingUi()
        {
            return Rules("rules/charge-flanking-ui", "A Ui PC's charge that ends opposite an ally gets the flanking +2 on top of the charge's +2 (PHB p.153-154, CMB-018)")
                .Covers("CMB-018", "PHB p.153", "PHB p.154", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 3)), 10, 10, Control.Ui)
                .Pc("ally", ActorSource.Stats(() => Fighter("Ally", 1)), 14, 10, Control.Scripted)
                .Npc("dummy", "target_dummy", 13, 10, Control.Scripted)
                .Tweak("dummy", SturdyDummy)
                .Initiative("dummy", "ally", "hero")
                .Turn("dummy", 0, Step.Pass())
                .Turn("ally", 0, Step.Pass())
                .Turn("hero", 1, Step.Charge("dummy"))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The Charge step is done", Expect.StepStatus("hero", 1, "Charge", 0, "done"))
                .Expect("The charge attack flanks the dummy with the ally: +2 flanking (PHB p.153)", v =>
                {
                    TraceEvent atk = v.Of("attack").FirstOrDefault(e => e.Str("attacker") == "hero" && e.Str("target") == "dummy");
                    if (atk == null)
                        return ExpectResult.Fail("no charge attack");
                    return atk.Bool("flank") && atk.Int("flankBonus") == 2
                        ? ExpectResult.Pass("flank true, flankBonus 2, mod " + atk.Int("mod"), atk.Seq)
                        : ExpectResult.Fail("flank " + atk.Bool("flank") + ", flankBonus " + atk.Int("flankBonus") + ", mod " + atk.Int("mod"), atk.Seq);
                })
                // BAB 3 + Str 3 + charge 2 + flanking 2 = +10 at least (the kit weapon may add its own enhancement).
                .Expect("The charge attack's modifier carries both +2s: at least +10 (BAB 3, Str 3, charge 2, flanking 2)", v =>
                {
                    TraceEvent atk = v.Of("attack").FirstOrDefault(e => e.Str("attacker") == "hero" && e.Str("target") == "dummy");
                    if (atk == null)
                        return ExpectResult.Fail("no charge attack");
                    return atk.Int("mod") >= 10
                        ? ExpectResult.Pass("mod " + atk.Int("mod"), atk.Seq)
                        : ExpectResult.Fail("mod " + atk.Int("mod") + ", expected at least +10", atk.Seq);
                })
                .Build();
        }

        private const string AcidSprayNotePrefix = "cre040 ";

        /// <summary>
        /// CRE-040 (batch 12 steps 2 and 15, D1): a giant bombardier beetle (its HP raised by 200, Scripted to pass its own
        /// turns) sprays acid when two Scripted fighter 3s adjacent to it attack it: a reaction, right after the attack,
        /// costing no action, at most once per round (MM p.285, p.315; PHB p.142). MM p.285: a 10-ft cone, Fortitude DC 13
        /// or 1d4+2 acid, a success negates. Every d4 of the spray's damage is 3 (one roll: 5). Both fighters have
        /// Fortitude +5 (base 3, Con +2; pinned by a fact), so the forced d20s land on the DC's edge: "Failer" rolls 7 (12,
        /// one short of DC 13) and "Passer" 8 (exactly 13), and a wrong DC or save modifier changes the outcome. The cone
        /// (AoESystem.BestDirectedAimAt at the Failer, 2 squares) is pinned to reach no square more than 10 ft from the
        /// beetle. Round 1: the Failer's attack triggers the spray (the Failer loses 5, the Passer 0); a second spray in the
        /// same round (the AI's reaction routine called again) is refused, and the Passer's attack triggers none. Round 2:
        /// the flag is cleared at the beetle's turn start and the Failer's attack triggers the spray again.
        /// </summary>
        private static ScenarioDef BombardierAcidSpray()
        {
            return Rules("rules/bombardier-acid-spray", "A bombardier beetle's acid spray: 10-ft cone, Fortitude DC 13 negates, 1d4+2 acid rolled once, once per round (MM p.285, CRE-040)")
                .Covers("CRE-040", "MM p.285", "SPL-180", "D1")
                .MaxRounds(2)
                .Npc("beetle", "giant_bombardier_beetle", 10, 10, Control.Scripted)
                .Pc("fail", ActorSource.Stats(() => Fighter("Failer", 3)), 11, 10, Control.Scripted)
                .Pc("pass", ActorSource.Stats(() => Fighter("Passer", 3)), 11, 11, Control.Scripted)
                .Tweak("beetle", SturdyDummy)
                .Initiative("beetle", "fail", "pass")
                .Force(20, 7, "Failer Fortitude save vs Acid Spray", -1)
                .Force(20, 8, "Passer Fortitude save vs Acid Spray", -1)
                .Force(4, 3, "Acid Spray damage", -1)
                .Turn("beetle", 1, Step.Pass())
                .Turn("fail", 1,
                    Step.Attack("beetle"),
                    Step.Assert("record round 1 and try a second spray", ctx => { AcidSprayFacts(ctx, 1, trySecond: true); return true; }))
                .Turn("pass", 1, Step.Attack("beetle"))
                .Turn("beetle", 2, Step.Pass())
                .Turn("fail", 2,
                    Step.Attack("beetle"),
                    Step.Assert("record round 2", ctx => { AcidSprayFacts(ctx, 2, trySecond: false); return true; }))
                .Turn("pass", 2, Step.Pass())
                .Expect("Both near fighters save at Fortitude +5 against the spray, so d20 7 fails and d20 8 makes DC 13",
                    Expect.All(AcidSprayFact("fortmod.fail", "5"), AcidSprayFact("fortmod.pass", "5")))
                .Expect("The spray's cone at the Failer covers both fighters and no square beyond 10 ft of the beetle (MM p.285; PHB p.175)",
                    Expect.All(AcidSprayFact("cone.within10ft", "True"), AcidSprayFact("cone.covers", "True True")))
                .Expect("The beetle's definition: 10-ft cone, 1d4+2 acid, Fortitude DC 13, negates, once per round (MM p.285)",
                    AcidSprayFact("def", "Cone 10 1d4+2 Acid Fortitude DC13 negates once"))
                .Expect("One spray in each round, none on the beetle's own turns (MM p.285: when attacked, once per round; the flag clears at the beetle's turn start)",
                    Expect.All(
                        Expect.Count("log", e => e.Round == 1 && (e.Str("text") ?? "").Contains("unleashes Acid Spray"), 1, 1),
                        Expect.Count("log", e => e.Round == 2 && (e.Str("text") ?? "").Contains("unleashes Acid Spray"), 1, 1)))
                .Expect("Round 1: the failed save takes the one 1d4+2 roll (5), the made save negates it (0)",
                    Expect.All(AcidSprayFact("r1.lost.fail", "5"), AcidSprayFact("r1.lost.pass", "0")))
                .Expect("Round 1: a second spray in the same round is refused and the used flag is set (MM p.285: once per round); the Passer's attack triggers none",
                    Expect.All(AcidSprayFact("r1.second", "False"), AcidSprayFact("r1.used", "True"), AcidSprayFact("r1.second.lost.fail", "0")))
                .Expect("Round 2: the second round's spray takes the Failer to 10 down, the Passer still 0",
                    Expect.All(AcidSprayFact("r2.lost.fail", "10"), AcidSprayFact("r2.lost.pass", "0")))
                .Expect("Each spray rolls one d4 and one Fortitude save per fighter through SavingThrowResolver (no 'Fireball' dice)",
                    Expect.All(
                        Expect.Count("dice", e => (e.Str("ctx") ?? "").Contains("Fortitude save vs Acid Spray"), 4, 4),
                        Expect.Count("dice", e => (e.Str("ctx") ?? "").Contains("Acid Spray damage"), 2, 2),
                        Expect.None("dice", e => (e.Str("ctx") ?? "").Contains("Fireball"))))
                .Build();
        }

        /// <summary>Notes the acid spray facts of <paramref name="round"/> for <see cref="BombardierAcidSpray"/>.</summary>
        private static void AcidSprayFacts(ScenarioContext ctx, int round, bool trySecond)
        {
            CharacterController beetle = ctx.Get("beetle");
            CharacterController fail = ctx.Get("fail");
            CharacterController pass = ctx.Get("pass");
            string r = "r" + round + ".";
            if (round == 1)
            {
                BreathWeaponDefinition d = beetle.GetBreathWeaponDefinition();
                ctx.Note(AcidSprayNotePrefix + "def=" + (d == null ? "none"
                    : d.Shape + " " + d.RangeFeet + " " + d.DamageCount + "d" + d.DamageDice + "+" + d.DamageBonus + " " + d.DamageType
                      + " " + d.SaveType + " DC" + d.SaveDC + (d.SaveNegates ? " negates" : " half") + (d.OncePerRound ? " once" : " recharge")));
            }
            ctx.Note(AcidSprayNotePrefix + r + "lost.fail=" + (fail.Stats.TotalMaxHP - fail.Stats.CurrentHP));
            ctx.Note(AcidSprayNotePrefix + r + "lost.pass=" + (pass.Stats.TotalMaxHP - pass.Stats.CurrentHP));
            if (round == 1)
            {
                AreaAim aim = AoESystem.BestDirectedAimAt(beetle, beetle.GridPosition, AoEShape.Cone, 2, fail, ctx.Gm.Grid);
                bool within = aim != null && aim.Cells != null && aim.Cells.Count > 0;
                if (within)
                    foreach (Vector2Int cell in aim.Cells)
                        if (SquareGridUtils.GetDistance(beetle.GridPosition, cell) > 2)
                            within = false;
                ctx.Note(AcidSprayNotePrefix + "cone.within10ft=" + within);
                ctx.Note(AcidSprayNotePrefix + "cone.covers=" + (aim != null && AoESystem.IsCreatureInCells(aim.Cells, fail))
                    + " " + (aim != null && AoESystem.IsCreatureInCells(aim.Cells, pass)));
                SaveContext sc = SaveContext.CreatureAbility("Acid Spray", beetle);
                ctx.Note(AcidSprayNotePrefix + "fortmod.fail=" + SaveRules.Modifier(fail.Stats, SavingThrowType.Fortitude, sc));
                ctx.Note(AcidSprayNotePrefix + "fortmod.pass=" + SaveRules.Modifier(pass.Stats, SavingThrowType.Fortitude, sc));
            }
            if (!trySecond)
                return;

            ctx.Note(AcidSprayNotePrefix + r + "used=" + beetle.AcidSprayUsedThisRound);
            int failHp = fail.Stats.CurrentHP;
            // TST-006: a renamed or re-signed routine notes "missing", which fails the expectation (never a vacuous False).
            System.Reflection.MethodInfo m = typeof(GameManager).GetMethod("TryBombardierAcidSprayReaction",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, null,
                new[] { typeof(CharacterController), typeof(CharacterController) }, null);
            string second = m == null || m.ReturnType != typeof(bool)
                ? "missing"
                : ((bool)m.Invoke(ctx.Gm, new object[] { beetle, fail })).ToString();
            ctx.Note(AcidSprayNotePrefix + r + "second=" + second);
            ctx.Note(AcidSprayNotePrefix + r + "second.lost.fail=" + (failHp - fail.Stats.CurrentHP));
        }

        /// <summary>The last acid spray fact <paramref name="key"/> equals <paramref name="want"/>.</summary>
        private static Func<TraceView, ExpectResult> AcidSprayFact(string key, string want)
            => v =>
            {
                string prefix = AcidSprayNotePrefix + key + "=";
                TraceEvent n = v.Of("note").LastOrDefault(e => (e.Str("text") ?? "").StartsWith(prefix, StringComparison.Ordinal));
                if (n == null)
                    return ExpectResult.Inconclusive("no fact " + key);
                string got = n.Str("text").Substring(prefix.Length);
                return got == want ? ExpectResult.Pass(key + "=" + got, n.Seq) : ExpectResult.Fail(key + "=" + got + ", expected " + want, n.Seq);
            };

        private static ScenarioDef HasteNaturalMoved()
        {
            return Rules("rules/haste-natural-moved", "A hasted natural-weapon creature that moved makes one attack: Haste's extra attack needs a full attack (PHB p.143, p.239)")
                .Covers("CMB-106", "PHB p.143", "PHB p.239")
                .MaxRounds(1)
                .Pc("beast", ActorSource.Stats(() => NaturalBeast("Beast", false)), 10, 11, Control.Scripted)
                .Npc("dummy", "target_dummy", 11, 10, Control.Scripted)
                .Tweak("beast", HastedBeast)
                .Tweak("dummy", SturdyDummy)
                .Initiative("beast", "dummy")
                .Turn("dummy", 0, Step.Pass())
                .Turn("beast", 1, Step.Move(10, 10), Step.Attack("dummy"))
                .Expect("The move and the attack step are done", Expect.All(
                    Expect.StepStatus("beast", 1, "Move", 0, "done"),
                    Expect.StepStatus("beast", 1, "Attack", 0, "done")))
                .Expect("One attack, the bite, after the move", v =>
                {
                    List<TraceEvent> attacks = v.Attacks("beast", null, false, 1);
                    return attacks.Count == 1
                        ? ExpectResult.Pass("1 attack, mod " + attacks[0].Int("mod"), attacks[0].Seq)
                        : ExpectResult.Fail(attacks.Count + " attacks", attacks.Select(e => e.Seq).ToArray());
                })
                .Build();
        }

        // ── Improved Grab size (CMB-126; MM p.310) ─────────────────────

        /// <summary>
        /// Every d20 rolls 19 (a hit that is not a crit threat for a bite or claw) except the grab's own "Grapple check",
        /// which rolls 10; the dice are recorded, so a grab attempt shows as "Grapple check" dice after the trigger hit.
        /// </summary>
        private static ScenarioBuilder ForceGrabDice(ScenarioBuilder b) => b
            .RecordDice()
            .Force(20, 10, "Grapple check", -1)
            .Force(20, 19, null, -1);

        /// <summary>
        /// The "Grapple check" dice rolled after <paramref name="attacker"/>'s first hit on <paramref name="target"/> and
        /// before the next turn starts; null when that attacker never hit that target.
        /// </summary>
        private static List<TraceEvent> GrabChecksAfterHit(TraceView v, string attacker, string target, out TraceEvent hit)
        {
            hit = v.Attacks(attacker, target, false).FirstOrDefault(e => e.Bool("hit"));
            if (hit == null)
                return null;
            int from = hit.Seq;
            TraceEvent nextTurn = v.Of("turn_start").FirstOrDefault(e => e.Seq > from);
            int to = nextTurn != null ? nextTurn.Seq : int.MaxValue;
            return v.Of("dice").Where(e => e.Seq > from && e.Seq < to && e.Str("ctx") == "Grapple check").ToList();
        }

        private static Func<TraceView, ExpectResult> NoGrabAfterHit(string attacker, string target)
        {
            return v =>
            {
                List<TraceEvent> checks = GrabChecksAfterHit(v, attacker, target, out TraceEvent hit);
                if (checks == null) return ExpectResult.Fail(attacker + " never hit " + target + " with the forced 19");
                if (checks.Count > 0) return ExpectResult.Fail(checks.Count + " grapple checks after the hit", checks.Select(e => e.Seq).ToArray());
                return !HasCond(v.Final(target), "Grappled")
                    ? ExpectResult.Pass("hit #" + hit.Seq + ", no grapple check, " + target + " not grappled", hit.Seq)
                    : ExpectResult.Fail(target + " ends grappled", hit.Seq);
            };
        }

        /// <summary>
        /// The size gate's combat log line ("No Improved Grab after the ... hit: ... too large ...") between
        /// <paramref name="attacker"/>'s first hit on <paramref name="target"/> and the next turn: the positive control of a
        /// NoGrabAfterHit check, showing the hit was a matched trigger that reached the gate and was refused for size.
        /// </summary>
        private static Func<TraceView, ExpectResult> RefusedForSizeAfterHit(string attacker, string target)
        {
            return v =>
            {
                TraceEvent hit = v.Attacks(attacker, target, false).FirstOrDefault(e => e.Bool("hit"));
                if (hit == null) return ExpectResult.Fail(attacker + " never hit " + target + " with the forced 19");
                TraceEvent nextTurn = v.Of("turn_start").FirstOrDefault(e => e.Seq > hit.Seq);
                int to = nextTurn != null ? nextTurn.Seq : int.MaxValue;
                TraceEvent line = v.Log("No Improved Grab after the .* hit: .* too large for .*Improved Grab")
                    .FirstOrDefault(e => e.Seq > hit.Seq && e.Seq < to);
                return line != null
                    ? ExpectResult.Pass("hit #" + hit.Seq + ", size refusal logged: " + line.Str("text"), hit.Seq, line.Seq)
                    : ExpectResult.Fail("no size-refusal log line after hit #" + hit.Seq, hit.Seq);
            };
        }

        private static Func<TraceView, ExpectResult> GrabAfterHit(string attacker, string target)
        {
            return v =>
            {
                List<TraceEvent> checks = GrabChecksAfterHit(v, attacker, target, out TraceEvent hit);
                if (checks == null) return ExpectResult.Fail(attacker + " never hit " + target + " with the forced 19");
                return checks.Count == 2
                    ? ExpectResult.Pass("hit #" + hit.Seq + ", then both grapple checks", checks.Select(e => e.Seq).ToArray())
                    : ExpectResult.Fail(checks.Count + " grapple checks after the hit #" + hit.Seq, hit.Seq);
            };
        }

        /// <summary>
        /// Two Medium crocodiles (bite trigger, no size clause in MM p.271) attack on the NPC attack-sequence path: the one
        /// that bites the Medium fighter makes no grab, the one that bites the Small halfling does (MM p.310, CMB-126).
        /// </summary>
        private static ScenarioDef ImprovedGrabSize()
        {
            return ForceGrabDice(Rules("rules/improved-grab-size", "Improved Grab needs a target at least one size smaller: a Medium crocodile grabs a Small halfling, not a Medium fighter (MM p.310, CMB-126)")
                .Covers("CMB-126", "MM p.310", "MM p.271")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => FighterOfRace("Fighter", "Human")), 10, 10, Control.Scripted)
                .Pc("halfling", ActorSource.Stats(() => FighterOfRace("Halfling", "Halfling")), 10, 14, Control.Scripted)
                .Npc("croc", "crocodile", 11, 10, Control.Scripted)
                .Npc("croc2", "crocodile", 11, 14, Control.Scripted)
                .Tweak("fighter", SturdyDummy)
                .Tweak("halfling", SturdyDummy)
                .Initiative("croc", "croc2", "fighter", "halfling"))
                .Turn("croc", 1, Step.Attack("fighter"))
                .Turn("croc2", 1, Step.Attack("halfling"))
                .Turn("fighter", 1, Step.Pass())
                .Turn("halfling", 1, Step.Pass())
                .Expect("Sizes: crocodiles and the fighter Medium, the halfling Small (fixture check)", Expect.All(
                    ActorSize("croc", SizeCategory.Medium), ActorSize("croc2", SizeCategory.Medium),
                    ActorSize("fighter", SizeCategory.Medium), ActorSize("halfling", SizeCategory.Small)))
                .Expect("Both crocodile attacks are done", Expect.All(
                    Expect.StepStatus("croc", 1, "Attack", 0, "done"), Expect.StepStatus("croc2", 1, "Attack", 0, "done")))
                .Expect("The bite on the Medium fighter starts no grab: no grapple check, not grappled (MM p.310)", NoGrabAfterHit("croc", "fighter"))
                .Expect("The bite on the Medium fighter reaches the Improved Grab gate and is refused for size (combat log)", RefusedForSizeAfterHit("croc", "fighter"))
                .Expect("The bite on the Small halfling is followed by the free grab's opposed grapple checks", GrabAfterHit("croc2", "halfling"))
                .Build();
        }

        /// <summary>
        /// The charge paths (NPCExecuteCharge): a Medium crocodile charges the Medium fighter (single charge attack, no
        /// grab) and another the Small halfling (grab); a Large lion pounces (MM p.275) on an enlarged human (Large,
        /// Enlarge Person PHB p.226), whose bite starts no grab because the target is not smaller than the lion; a second
        /// lion pounces on an unenlarged Medium human and grabs, the positive control of the pounce path.
        /// </summary>
        private static ScenarioDef ImprovedGrabSizeCharge()
        {
            return ForceGrabDice(Rules("rules/improved-grab-size-charge", "Improved Grab after a charge or pounce needs a smaller target: crocodiles on Medium and Small, a lion on an enlarged human (MM p.310, CMB-126)")
                .Covers("CMB-126", "MM p.310", "MM p.271", "MM p.275", "PHB p.226")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => FighterOfRace("Fighter", "Human")), 4, 3, Control.Scripted)
                .Pc("halfling", ActorSource.Stats(() => FighterOfRace("Halfling", "Halfling")), 4, 8, Control.Scripted)
                .Pc("giant", ActorSource.Stats(() => FighterOfRace("Giant", "Human")), 4, 13, Control.Scripted)
                .Pc("fighter2", ActorSource.Stats(() => FighterOfRace("Fighter2", "Human")), 4, 17, Control.Scripted)
                .Npc("croc", "crocodile", 9, 3, Control.Scripted)
                .Npc("croc2", "crocodile", 9, 8, Control.Scripted)
                .Npc("lion", "lion", 11, 13, Control.Scripted)
                .Npc("lion2", "lion", 11, 17, Control.Scripted)
                .Tweak("fighter", SturdyDummy)
                .Tweak("halfling", SturdyDummy)
                .Tweak("giant", c => { WithSizeSpell(DND35e.Identifiers.SpellNames.ENLARGE_PERSON)(c); SturdyDummy(c); })
                .Tweak("fighter2", SturdyDummy)
                .Initiative("croc", "croc2", "lion", "lion2", "fighter", "halfling", "giant", "fighter2"))
                .Turn("croc", 1, Step.Charge("fighter"))
                .Turn("croc2", 1, Step.Charge("halfling"))
                .Turn("lion", 1, Step.Charge("giant"))
                .Turn("lion2", 1, Step.Charge("fighter2"))
                .Turn("fighter", 1, Step.Pass())
                .Turn("halfling", 1, Step.Pass())
                .Turn("giant", 1, Step.Pass())
                .Turn("fighter2", 1, Step.Pass())
                .Expect("Sizes: crocodiles Medium, lions Large, fighters Medium, halfling Small, enlarged human Large (fixture check)", Expect.All(
                    ActorSize("croc", SizeCategory.Medium), ActorSize("croc2", SizeCategory.Medium), ActorSize("lion", SizeCategory.Large),
                    ActorSize("lion2", SizeCategory.Large), ActorSize("fighter", SizeCategory.Medium), ActorSize("halfling", SizeCategory.Small),
                    ActorSize("giant", SizeCategory.Large), ActorSize("fighter2", SizeCategory.Medium)))
                .Expect("All four charges are done", Expect.All(
                    Expect.StepStatus("croc", 1, "Charge", 0, "done"), Expect.StepStatus("croc2", 1, "Charge", 0, "done"),
                    Expect.StepStatus("lion", 1, "Charge", 0, "done"), Expect.StepStatus("lion2", 1, "Charge", 0, "done")))
                .Expect("The lion pounces: claw, claw, bite and two rakes at the end of its charge, all hitting (MM p.275; forced 19s)", v =>
                {
                    List<TraceEvent> attacks = v.Attacks("lion", "giant", false, 1);
                    return attacks.Count == 5 && attacks.All(e => e.Bool("hit"))
                        ? ExpectResult.Pass(attacks.Count + " hits, mods " + string.Join(",", attacks.Select(e => e.Int("mod"))), attacks.Select(e => e.Seq).ToArray())
                        : ExpectResult.Fail(attacks.Count + " attacks, hits " + attacks.Count(e => e.Bool("hit")), attacks.Select(e => e.Seq).ToArray());
                })
                .Expect("The charging bite on the Medium fighter starts no grab (MM p.310)", NoGrabAfterHit("croc", "fighter"))
                .Expect("The charging bite on the Small halfling is followed by the free grab's grapple checks", GrabAfterHit("croc2", "halfling"))
                .Expect("The pouncing lion's bite on the Large enlarged human starts no grab (MM p.310: not smaller than the Large lion)", NoGrabAfterHit("lion", "giant"))
                .Expect("The lion's trigger bite on the enlarged human reaches the gate and is refused for size (combat log)", RefusedForSizeAfterHit("lion", "giant"))
                .Expect("Positive control: the second lion's pounce on the unenlarged Medium human is followed by the grab's grapple checks", GrabAfterHit("lion2", "fighter2"))
                .Build();
        }

        /// <summary>
        /// The PC path (the claw button's click, a step of the attack sequence since batch 13 step 17: CombatFlowService
        /// .PerformIterativeSequenceAttack -> GameManager.RunAttackSequence -> OnAttackResolved, origin B, Improved Grab through the UI decider): a Medium hero with
        /// Improved Grab on its claw hits a Medium orc with the claw button. The orc is too large, so no Improved Grab
        /// prompt opens (the harness answers none, so a prompt would stall the turn) and no grapple check is rolled.
        /// </summary>
        private static ScenarioDef ImprovedGrabSizeUi()
        {
            return ForceGrabDice(Rules("rules/improved-grab-size-ui", "A PC's Improved Grab claw on a Medium orc: too large, so no grab prompt and no grapple check (MM p.310, CMB-126)")
                .Covers("CMB-126", "MM p.310", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => NaturalManeuverBeast("Hero", NaturalPrimary("Claw"))), 10, 10, Control.Ui)
                .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                .Tweak("hero", c =>
                {
                    StripAllWeapons(c);
                    c.Stats.HasImprovedGrab = true;
                    c.Stats.ImprovedGrabTriggerAttackName = "Claw";
                })
                .Tweak("orc", SturdyDummyWithoutAoO)
                .Initiative("hero", "orc"))
                .Turn("orc", 0, Step.Pass())
                .Turn("hero", 1, Step.NaturalAttack("orc", "Claw"))
                .Expect("The hero's turn is a Ui turn", Expect.Controller("hero", "ui"))
                .Expect("The claw attack is done", Expect.StepStatus("hero", 1, "NaturalAttack", 0, "done"))
                .Expect("The claw hit on the Medium orc starts no grab: no prompt stall, no grapple check, not grappled (MM p.310)", NoGrabAfterHit("hero", "orc"))
                .Expect("The claw hit reaches the PC path's Improved Grab gate and is refused for size (combat log)", RefusedForSizeAfterHit("hero", "orc"))
                .Build();
        }

        // ── Grapple attacks with natural weapons (CMB-127; PHB p.156, MM p.314) ──────────

        /// <summary>
        /// The lion's grapple turns after round 1, each split into its grapple actions: the attacks made before each
        /// "Lion chooses grapple action [X]" log line (the AI logs the action after resolving it), back to the previous
        /// one or the turn start. Only turns that begin with the lion grappling.
        /// </summary>
        private static List<List<KeyValuePair<string, List<TraceEvent>>>> LionGrappleTurns(TraceView v)
        {
            var header = new System.Text.RegularExpressions.Regex(@"Lion chooses grapple action \[(\w+)\]");
            var turns = new List<List<KeyValuePair<string, List<TraceEvent>>>>();
            foreach (TraceEvent turn in v.TurnsOf("lion"))
            {
                if (turn.Round < 2)
                    continue;
                JsonObj self = v.Snapshot("lion", turn.Round, "lion");
                if (self == null || !(self.Get("gr") is bool g && g))
                    continue;
                TraceEvent next = v.Of("turn_start").FirstOrDefault(e => e.Seq > turn.Seq);
                int end = next != null ? next.Seq : int.MaxValue;
                var actions = new List<KeyValuePair<string, List<TraceEvent>>>();
                int from = turn.Seq;
                foreach (TraceEvent log in v.Of("log").Where(e => e.Seq > turn.Seq && e.Seq < end))
                {
                    System.Text.RegularExpressions.Match m = header.Match(log.Str("text") ?? "");
                    if (!m.Success)
                        continue;
                    int lo = from;
                    List<TraceEvent> attacks = v.Attacks("lion", null, false).Where(a => a.Seq > lo && a.Seq < log.Seq).ToList();
                    actions.Add(new KeyValuePair<string, List<TraceEvent>>(m.Groups[1].Value, attacks));
                    from = log.Seq;
                }
                turns.Add(actions);
            }
            return turns;
        }

        /// <summary>
        /// A Large lion (MM p.274-275: 2 claws +7, bite +2, improved grab with the bite, rake +7; BAB +3, so one iterative
        /// attack) grabs a Medium human on round 1 with its bite (forced 19s; the grab's grapple checks forced to 10, the
        /// lion +12 against +7) and fights the grapple with the AI from round 2. Each of its grapple turns begins grappling,
        /// so it rakes first (2 claws at +7, not subject to the -4 for grappling, MM p.314; the rake makes the turn a full
        /// attack, RAW by reading, CMB-144), then makes its one grapple action on the BAB ladder (PHB p.156;
        /// owner interpretation 2026-10-11, CMB-146): one natural attack, the claw (the AI picks the highest bonus,
        /// NaturalAttackChoice), at its normal bonus -4 for grappling.
        /// </summary>
        private static ScenarioDef GrappleNaturalAttacksAi()
        {
            return ForceGrabDice(Rules("rules/grapple-natural-attacks", "A grappling lion rakes (no -4) and makes one grapple attack a turn on its BAB ladder, a natural attack at its own bonus -4 (PHB p.156, MM p.314, CMB-127, CMB-144, CMB-146)")
                .Covers("CMB-127", "CMB-144", "CMB-146", "PHB p.156", "MM p.314", "MM p.312", "MM p.274", "AI")
                .MaxRounds(3)
                .Pc("hero", ActorSource.Stats(() => FighterOfRace("Hero", "Human")), 10, 10, Control.Scripted)
                .Npc("lion", "lion", 11, 10, Control.Scripted)
                .Tweak("hero", SturdyDummy)
                .Initiative("lion", "hero"))
                .Turn("lion", 1, Step.Attack("hero"))
                .Turn("hero", 0, Step.Pass())
                .AiWhenUnscripted("lion")
                .Expect("Round 1: claw, claw, bite at +7, +7, +2 (MM p.274), then the bite's grab holds the hero", v =>
                {
                    List<TraceEvent> r1 = v.Attacks("lion", "hero", false, 1);
                    int[] m = r1.Select(e => e.Int("mod")).ToArray();
                    if (m.Length != 3 || m[0] != m[1] || m[0] - m[2] != 5)
                        return ExpectResult.Fail("round-1 mods [" + string.Join(",", m) + "]", r1.Select(e => e.Seq).ToArray());
                    JsonObj h2 = v.Snapshot("hero", 2, "lion");
                    return HasCond(h2, "Grappled")
                        ? ExpectResult.Pass("mods [" + string.Join(",", m) + "], hero grappled on the lion's round-2 turn", r1.Select(e => e.Seq).ToArray())
                        : ExpectResult.Fail("the hero is not grappled when the lion's round-2 turn starts");
                })
                .Expect("Round 1, the grab's turn: no rake (MM p.314: it cannot begin a grapple and rake in the same turn)", v =>
                {
                    List<TraceEvent> r1 = v.Attacks("lion", "hero", false, 1);
                    return r1.Count == 3
                        ? ExpectResult.Pass("3 attacks in round 1, no rake", r1.Select(e => e.Seq).ToArray())
                        : ExpectResult.Fail(r1.Count + " attacks in round 1", r1.Select(e => e.Seq).ToArray());
                })
                .Expect("Each grapple turn: the rake first, then exactly one grapple action (BAB +3 gives one iterative step, PHB p.156)", v =>
                {
                    var turns = LionGrappleTurns(v);
                    if (turns.Count == 0) return ExpectResult.Inconclusive("the lion never started a turn grappling");
                    foreach (var t in turns)
                    {
                        int ladder = t.Count(a => a.Key != "Rake");
                        if (t.Count == 0 || t[0].Key != "Rake" || t.Count(a => a.Key == "Rake") != 1 || ladder != 1)
                            return ExpectResult.Fail("actions: " + string.Join(",", t.Select(a => a.Key)));
                    }
                    return ExpectResult.Pass(turns.Count + " turn(s): " + string.Join(" / ", turns.Select(t => string.Join(",", t.Select(a => a.Key)))));
                })
                .Expect("The rake makes 2 attacks and a grapple attack 1 (MM p.314)", v =>
                {
                    var turns = LionGrappleTurns(v);
                    if (turns.Count == 0) return ExpectResult.Inconclusive("the lion never started a turn grappling");
                    foreach (var t in turns)
                    {
                        foreach (var a in t)
                        {
                            int expected = a.Key == "Rake" ? 2 : a.Key == "AttackUnarmed" ? 1 : 0;
                            if (a.Value.Count != expected)
                                return ExpectResult.Fail(a.Key + " made " + a.Value.Count + " attacks, expected " + expected, a.Value.Select(e => e.Seq).ToArray());
                        }
                    }
                    return ExpectResult.Pass("rake 2, grapple attack 1");
                })
                .Expect("The grapple attack is a claw at its round-1 bonus -4 (PHB p.156; MM p.312)", v =>
                {
                    List<TraceEvent> r1 = v.Attacks("lion", "hero", false, 1);
                    if (r1.Count != 3) return ExpectResult.Fail(r1.Count + " round-1 attacks");
                    int claw = r1[0].Int("mod");
                    var mods = LionGrappleTurns(v).SelectMany(t => t).Where(a => a.Key == "AttackUnarmed" && a.Value.Count > 0).Select(a => a.Value[0]).ToList();
                    if (mods.Count == 0) return ExpectResult.Inconclusive("no grapple attack was made");
                    TraceEvent wrong = mods.FirstOrDefault(e => e.Int("mod") != claw - 4);
                    return wrong == null
                        ? ExpectResult.Pass(mods.Count + " grapple claw attack(s) at " + (claw - 4), mods.Select(e => e.Seq).ToArray())
                        : ExpectResult.Fail("grapple attack at " + wrong.Int("mod") + ", expected " + (claw - 4), wrong.Seq);
                })
                .Expect("The rake's claws are not subject to the -4 for attacking in a grapple: each rolls at the claw's round-1 bonus (MM p.314, p.275; CMB-144)", v =>
                {
                    List<TraceEvent> r1 = v.Attacks("lion", "hero", false, 1);
                    if (r1.Count != 3) return ExpectResult.Fail(r1.Count + " round-1 attacks");
                    int claw = r1[0].Int("mod");
                    List<TraceEvent> rakes = LionGrappleTurns(v).SelectMany(t => t).Where(a => a.Key == "Rake").SelectMany(a => a.Value).ToList();
                    if (rakes.Count == 0) return ExpectResult.Inconclusive("no rake was made");
                    TraceEvent wrong = rakes.FirstOrDefault(e => e.Int("mod") != claw);
                    return wrong == null
                        ? ExpectResult.Pass(rakes.Count + " rakes at " + claw, rakes.Select(e => e.Seq).ToArray())
                        : ExpectResult.Fail("rake at " + wrong.Int("mod") + ", claw " + claw, wrong.Seq);
                })
                .Build();
        }

        /// <summary>
        /// A PC fighting with a bite and two claws (Fighter 6: BAB +6, two iteratives; Improved Grapple, so the grapple
        /// provokes nothing) grapples on round 1 in place of its bite, then presses the grapple attack button and picks
        /// natural attacks in the natural-attack menu (CMB-127). Its grapple attacks follow its BAB ladder (PHB p.156;
        /// owner interpretation 2026-10-11, CMB-146): round 1 the grapple took the first step, so one grapple claw attack
        /// is made and the next is refused; round 2 claw and bite, and a third is refused.
        /// </summary>
        private static ScenarioDef GrappleNaturalAttacksUi()
        {
            return Rules("rules/grapple-natural-attacks-ui", "A PC's grapple attack is one natural attack it picks, one per step of its BAB ladder (PHB p.156, CMB-127, CMB-146)")
                .Covers("CMB-127", "CMB-146", "PHB p.156", "MM p.312", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => NaturalManeuverBeast("Hero", NaturalPrimary("Bite"), NaturalSecondaryPair("Claw"))), 10, 10, Control.Ui)
                .Npc("dummy", "target_dummy", 11, 10, Control.Scripted)
                .Tweak("hero", StripAllWeapons)
                .Tweak("dummy", SturdyDummyWithoutAoO)
                .Initiative("hero", "dummy")
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", -1)
                .Turn("dummy", 0, Step.Pass())
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Grapple, "dummy"), Step.GrappleAttack("Claw"), Step.GrappleAttack("Claw"))
                .Turn("hero", 2, Step.GrappleAttack("Claw"), Step.GrappleAttack("Bite"), Step.GrappleAttack("Claw"))
                .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                .Expect("Round 1: the grapple and one grapple claw attack are done; a second is refused (BAB +6: two steps, the grapple took one)", Expect.All(
                    Expect.StepStatus("hero", 1, "Maneuver", 0, "done"),
                    Expect.StepStatus("hero", 1, "GrappleAction(Attack", 0, "done"),
                    Expect.StepStatus("hero", 1, "GrappleAction(Attack", 1, "refused", "dropped")))
                .Expect("Round 1: one attack, at the claw's bonus", v =>
                {
                    List<TraceEvent> r1 = v.Attacks("hero", "dummy", false, 1);
                    int bab = ActorInt(v, "hero", "bab");
                    return r1.Count == 1 && r1[0].Int("mod") == bab - 5 + 3 - 4
                        ? ExpectResult.Pass("mod " + r1[0].Int("mod"), r1.Select(e => e.Seq).ToArray())
                        : ExpectResult.Fail(r1.Count + " attacks, mods [" + string.Join(",", r1.Select(e => e.Int("mod"))) + "]", r1.Select(e => e.Seq).ToArray());
                })
                .Expect("Round 2: two grapple attacks are done; a third is refused (BAB +6 gives two iteratives, PHB p.156)", Expect.All(
                    Expect.StepStatus("hero", 2, "GrappleAction(Attack", 0, "done"),
                    Expect.StepStatus("hero", 2, "GrappleAction(Attack", 1, "done"),
                    Expect.StepStatus("hero", 2, "GrappleAction(Attack", 2, "refused", "dropped")))
                .Expect("Round 2: claw, bite: the bite 5 above the claw (MM p.312), at BAB + STR -4 for grappling (PHB p.156)", v =>
                {
                    List<TraceEvent> r2 = v.Attacks("hero", "dummy", false, 2);
                    int[] m = r2.Select(e => e.Int("mod")).ToArray();
                    int bab = ActorInt(v, "hero", "bab");
                    string mods = "mods [" + string.Join(",", m) + "], BAB " + bab;
                    if (m.Length != 2) return ExpectResult.Fail(m.Length + " attacks, " + mods, r2.Select(e => e.Seq).ToArray());
                    return m[1] - m[0] == 5 && m[1] == bab + 3 - 4
                        ? ExpectResult.Pass(mods, r2.Select(e => e.Seq).ToArray())
                        : ExpectResult.Fail(mods + ", expected claw, bite (+5, = BAB +3 STR -4)", r2.Select(e => e.Seq).ToArray());
                })
                .Build();
        }

        /// <summary>
        /// Grapple checks and grapple natural attacks share the BAB ladder (PHB p.156; CMB-127; owner interpretation
        /// 2026-10-11, CMB-146). A PC fighting with a bite and two claws at BAB +4 (Fighter 4: one iterative; Improved
        /// Grapple) grapples on round 1 in place of its bite. That grapple took its one step, so the Pin button and the
        /// grapple attack button are refused. On round 2 its one step makes one grapple claw attack, and the pin after
        /// it is refused.
        /// </summary>
        private static ScenarioDef GrappleNaturalChecksUi()
        {
            return Rules("rules/grapple-natural-checks-ui", "A natural-weapon PC's grapple checks and grapple attacks share its BAB ladder (PHB p.156, CMB-127, CMB-146)")
                .Covers("CMB-127", "CMB-146", "PHB p.156", "MM p.312", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() =>
                {
                    CharacterStats s = Fighter("Hero", 4, "Improved Grapple");
                    s.NaturalAttacks.Clear();
                    s.NaturalAttacks.Add(NaturalPrimary("Bite"));
                    s.NaturalAttacks.Add(NaturalSecondaryPair("Claw"));
                    return s;
                }), 10, 10, Control.Ui)
                .Npc("dummy", "target_dummy", 11, 10, Control.Scripted)
                .Tweak("hero", StripAllWeapons)
                .Tweak("dummy", SturdyDummyWithoutAoO)
                .Initiative("hero", "dummy")
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", -1)
                .Turn("dummy", 0, Step.Pass())
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Grapple, "dummy"), Step.GrappleAction("Pin"), Step.GrappleAttack("Claw"))
                .Turn("hero", 2, Step.GrappleAttack("Claw"), Step.GrappleAction("Pin"))
                .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                .Expect("Round 1: the grapple is done; the pin and the grapple attack after it are refused (BAB +4 gives one step, PHB p.156)", Expect.All(
                    Expect.StepStatus("hero", 1, "Maneuver", 0, "done"),
                    Expect.StepStatus("hero", 1, "GrappleAction(Pin", 0, "refused", "dropped"),
                    Expect.StepStatus("hero", 1, "GrappleAction(Attack", 0, "refused", "dropped")))
                .Expect("Round 2: one grapple claw attack is done; the pin after it is refused", Expect.All(
                    Expect.StepStatus("hero", 2, "GrappleAction(Attack", 0, "done"),
                    Expect.StepStatus("hero", 2, "GrappleAction(Pin", 0, "refused", "dropped")))
                .Expect("No attack in round 1; in round 2 one attack at the claw's bonus (BAB +4 -5 secondary + STR +3 -4 grappling)", v =>
                {
                    List<TraceEvent> r1 = v.Attacks("hero", "dummy", false, 1);
                    List<TraceEvent> r2 = v.Attacks("hero", "dummy", false, 2);
                    int bab = ActorInt(v, "hero", "bab");
                    int[] m = r2.Select(e => e.Int("mod")).ToArray();
                    string mods = "round 1: " + r1.Count + " attacks; round 2 mods [" + string.Join(",", m) + "], BAB " + bab;
                    return r1.Count == 0 && m.Length == 1 && m[0] == bab - 5 + 3 - 4
                        ? ExpectResult.Pass(mods, r2.Select(e => e.Seq).ToArray())
                        : ExpectResult.Fail(mods + ", expected none, then one claw at BAB -5 +3 -4", r1.Concat(r2).Select(e => e.Seq).ToArray());
                })
                .Build();
        }


        /// <summary>
        /// A Large giant praying mantis (MM p.285: claws, claws, bite; improved grab with a claw; BAB +3, one iterative
        /// attack) attacks a Medium human on round 1; the first claw hits (forced 19s) and its Improved Grab takes hold
        /// (grapple checks forced to 10: the mantis +11 against +7). Grappling, it acts only through grapple actions (PHB
        /// p.156; CMB-149): the rest of its natural sequence is not made (its one step on the BAB ladder is used, CMB-146).
        /// From round 2 its successful Damage grapple checks deal the claw's damage, lethal (MM p.310, CMB-148). The AI
        /// grapples normally: no other foe is in reach, so it does not hold with the claw alone.
        /// </summary>
        private static ScenarioDef ImprovedGrabMidSequence()
        {
            return ForceGrabDice(Rules("rules/improved-grab-mid-sequence", "Improved Grab mid-sequence: the grabber's remaining attacks become grapple actions, and later Damage checks deal the grabbing attack's damage (PHB p.156, MM p.310, CMB-148, CMB-149)")
                .Covers("CMB-148", "CMB-149", "CMB-146", "PHB p.156", "MM p.310", "MM p.285", "AI")
                .MaxRounds(3)
                .Pc("hero", ActorSource.Stats(() => FighterOfRace("Hero", "Human")), 10, 10, Control.Scripted)
                .Npc("mantis", "giant_praying_mantis", 11, 10, Control.Scripted)
                .Tweak("hero", SturdyDummy)
                .Initiative("mantis", "hero"))
                .Turn("mantis", 1, Step.Attack("hero"))
                .Turn("hero", 0, Step.Pass())
                .AiWhenUnscripted("mantis")
                .Expect("Round 1: the first claw hits and its grab holds the hero; no other attack follows (PHB p.156: a grappler acts only through grapple actions)", v =>
                {
                    List<TraceEvent> r1 = v.Attacks("mantis", null, false, 1);
                    JsonObj h2 = v.Snapshot("hero", 2, "mantis");
                    if (!HasCond(h2, "Grappled"))
                        return ExpectResult.Inconclusive("the hero is not grappled when the mantis's round-2 turn starts");
                    return r1.Count == 1 && r1[0].Bool("hit")
                        ? ExpectResult.Pass("one claw, then the grapple", r1.Select(e => e.Seq).ToArray())
                        : ExpectResult.Fail(r1.Count + " attacks in round 1: " + string.Join(",", r1.Select(e => e.Str("weapon"))), r1.Select(e => e.Seq).ToArray());
                })
                .Expect("The mantis grapples normally: it is grappled too (no other foe in reach, so no -20 hold; MM p.310)", v =>
                {
                    JsonObj m2 = v.Snapshot("mantis", 2, "mantis");
                    return m2 == null
                        ? ExpectResult.Inconclusive("no round-2 snapshot of the mantis")
                        : HasCond(m2, "Grappled") ? ExpectResult.Pass("mantis grappled on round 2") : ExpectResult.Fail("the mantis is not grappled on round 2");
                })
                .Expect("A successful grapple Damage check in a later round deals the claw's damage, lethal (MM p.310)", v =>
                {
                    List<TraceEvent> logs = v.Of("log").Where(e => e.Round >= 2 && (e.Str("text") ?? "").Contains("Giant Praying Mantis attempts to damage")).ToList();
                    if (logs.Count == 0) return ExpectResult.Inconclusive("the mantis made no Damage grapple check");
                    TraceEvent wrong = logs.FirstOrDefault(e => !(e.Str("text") ?? "").Contains("Claws's damage"));
                    return wrong == null
                        ? ExpectResult.Pass(logs.Count + " Damage check(s) with the claw's damage", logs.Select(e => e.Seq).ToArray())
                        : ExpectResult.Fail("a Damage check without the claw's damage", wrong.Seq);
                })
                .Build();
        }


        /// <summary>
        /// The PC side of the rake (MM p.314; CMB-144): a PC fighting with a bite, two claws and a rake (Fighter 6: BAB +6, two
        /// iteratives; Improved Grapple) grapples on round 1 in place of its bite; that turn it began free, so the grapple
        /// natural-attack menu offers no rake and it makes one grapple claw attack. On round 2, begun grappling, it picks
        /// Rake in the same menu (two claws at its full bonus, no -4, the turn becomes a full attack), then claw and bite on
        /// its two ladder steps (PHB p.156; CMB-146). The AI takes the same rake through the same resolver (rules/grapple-natural-attacks).
        /// </summary>
        private static ScenarioDef GrappleRakeUi()
        {
            return Rules("rules/grapple-rake-ui", "A PC rakes in a grapple only on a turn begun grappling, without the -4, as part of a full attack (MM p.314, CMB-144)")
                .Covers("CMB-144", "CMB-146", "MM p.314", "PHB p.156", "PC_NPC_PARITY")
                .MaxRounds(3)
                .Pc("hero", ActorSource.Stats(() => NaturalManeuverBeast("Hero", NaturalPrimary("Bite"), NaturalSecondaryPair("Claw"))), 10, 10, Control.Ui)
                .Npc("dummy", "target_dummy", 11, 10, Control.Scripted)
                .Tweak("hero", c =>
                {
                    StripAllWeapons(c);
                    c.Stats.HasRake = true;
                    c.Stats.SetRakeAttack(new NaturalAttackDefinition { Name = "Rake", DamageDice = 4, DamageCount = 1, Count = 2, IsPrimary = true, BonusDamageSource = DamageBonusSource.StrengthHalf });
                })
                .Tweak("dummy", SturdyDummyWithoutAoO)
                .Initiative("hero", "dummy")
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", -1)
                .Turn("dummy", 0, Step.Pass())
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Grapple, "dummy"), Step.GrappleAttack("Claw"))
                .Turn("hero", 2, Step.GrappleAttack("Rake"), Step.GrappleAttack("Claw"), Step.GrappleAttack("Bite"))
                .Turn("hero", 3, Step.GrappleAttack("Claw"), Step.GrappleAttack("Bite"), Step.GrappleAttack("Rake"))
                .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                .Expect("Round 1, the grapple's turn: one grapple claw attack and no rake (MM p.314: it cannot begin a grapple and rake in the same turn)", v =>
                {
                    // The trace names natural and rake attacks "Unarmed strike"; the attacks are told apart by count and modifier.
                    List<TraceEvent> r1 = v.Attacks("hero", "dummy", false, 1);
                    int bab = ActorInt(v, "hero", "bab");
                    return r1.Count == 1 && r1[0].Int("mod") == bab - 5 + 3 - 4
                        ? ExpectResult.Pass("one claw attack at " + r1[0].Int("mod"), r1.Select(e => e.Seq).ToArray())
                        : ExpectResult.Fail(r1.Count + " attacks, mods [" + string.Join(",", r1.Select(e => e.Int("mod"))) + "]", r1.Select(e => e.Seq).ToArray());
                })
                .Expect("Round 2: rake, claw and bite are done (the rake takes no ladder step)", Expect.All(
                    Expect.StepStatus("hero", 2, "GrappleAction(Attack", 0, "done"),
                    Expect.StepStatus("hero", 2, "GrappleAction(Attack", 1, "done"),
                    Expect.StepStatus("hero", 2, "GrappleAction(Attack", 2, "done")))
                .Expect("Round 2: two rake claws at the full bonus (BAB + STR, no -4), then the claw and the bite at their bonus -4", v =>
                {
                    List<TraceEvent> r2 = v.Attacks("hero", "dummy", false, 2);
                    int bab = ActorInt(v, "hero", "bab");
                    // In order: the two rake claws, then the claw and the bite (the trace names them all "Unarmed strike").
                    int[] m = r2.Select(e => e.Int("mod")).ToArray();
                    string seen = "mods [" + string.Join(",", m) + "], BAB " + bab;
                    bool ok = m.Length == 4 && m[0] == bab + 3 && m[1] == bab + 3 && m[2] == bab - 5 + 3 - 4 && m[3] == bab + 3 - 4;
                    return ok ? ExpectResult.Pass(seen, r2.Select(e => e.Seq).ToArray()) : ExpectResult.Fail(seen, r2.Select(e => e.Seq).ToArray());
                })
                .Expect("Round 3: claw and bite spend the two ladder steps, and the rake is still offered and made after them (it takes no step)", Expect.All(
                    Expect.StepStatus("hero", 3, "GrappleAction(Attack", 0, "done"),
                    Expect.StepStatus("hero", 3, "GrappleAction(Attack", 1, "done"),
                    Expect.StepStatus("hero", 3, "GrappleAction(Attack", 2, "done")))
                .Expect("Round 3: claw and bite at their bonus -4, then two rake claws at the full bonus", v =>
                {
                    List<TraceEvent> r3 = v.Attacks("hero", "dummy", false, 3);
                    int bab = ActorInt(v, "hero", "bab");
                    int[] m = r3.Select(e => e.Int("mod")).ToArray();
                    string seen = "mods [" + string.Join(",", m) + "], BAB " + bab;
                    bool ok = m.Length == 4 && m[0] == bab - 5 + 3 - 4 && m[1] == bab + 3 - 4 && m[2] == bab + 3 && m[3] == bab + 3;
                    return ok ? ExpectResult.Pass(seen, r3.Select(e => e.Seq).ToArray()) : ExpectResult.Fail(seen, r3.Select(e => e.Seq).ToArray());
                })
                .Build();
        }


        // ── Improved Grab hold with one body part (MM p.310; CMB-148, CMB-149, CMB-163) ──────────

        /// <summary>A Small goblin that loses grapple checks: STR 1 and BAB +0 (grapple -5 -4 = -9), no AoOs, sturdy.</summary>
        private static void WeakGrappleGoblin(CharacterController c)
        {
            SturdyDummyWithoutAoO(c);
            c.Stats.STR = 1;
            c.Stats.BaseAttackBonusOverride = 0;
        }

        /// <summary>
        /// The PC side of the hold (MM p.310): a Medium PC fighting with a bite and two claws (Fighter 6, Improved Grapple:
        /// grapple +13, so +13 -20 = -7 while holding) has Improved Grab on its claw. On round 1 its claw hits a Small goblin
        /// (grapple -9), the Improved Grab menu opens and it picks the hold: the free check is rolled at -20 and still wins
        /// (grapple dice forced to 10), the goblin is grappled and the hero is not. Its bite then goes to a second goblin,
        /// and its second claw at the held goblin is refused (its remaining attacks go against other opponents), and so is a
        /// trip at it from the Special Attack menu (no attack on the held creature in any form; delegated RAW reading
        /// 2026-10-14, CMB-163). On round 2 its Grapple: Damage button makes the hold's Damage check at -20, which deals the claw's
        /// damage (MM p.310: each successful grapple check in successive rounds), and the Release button lets go.
        /// </summary>
        private static ScenarioDef ImprovedGrabHoldUi()
        {
            return ForceGrabDice(Rules("rules/improved-grab-hold-ui", "A PC's Improved Grab hold with the claw: -20, not grappled, attacks only others, later Damage checks deal the claw's damage, then lets go (MM p.310, CMB-148, CMB-149, CMB-163)")
                .Covers("CMB-148", "CMB-149", "CMB-163", "MM p.310", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => NaturalManeuverBeast("Hero", NaturalPrimary("Bite"), NaturalSecondaryPair("Claw"))), 10, 10, Control.Ui)
                .Npc("held", "goblin", 11, 10, Control.Scripted)
                .Npc("other", "goblin", 11, 11, Control.Scripted)
                .Tweak("hero", c =>
                {
                    StripAllWeapons(c);
                    c.Stats.HasImprovedGrab = true;
                    c.Stats.ImprovedGrabTriggerAttackName = "Claw";
                })
                .Tweak("held", WeakGrappleGoblin)
                .Tweak("other", SturdyDummyWithoutAoO)
                .Initiative("hero", "held", "other"))
                .Turn("held", 0, Step.Pass())
                .Turn("other", 0, Step.Pass())
                .Turn("hero", 1, Step.NaturalAttack("held", "Claw"), Step.AnswerImprovedGrab("hold"),
                    Step.NaturalAttack("other", "Bite"), Step.NaturalAttack("held", "Claw"),
                    Step.Maneuver(SpecialAttackType.Trip, "held"))
                .Turn("hero", 2, Step.GrappleDamage(), Step.GrappleAction("ReleasePin"))
                .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                .Expect("Round 1: the claw hits, the hold is chosen in the Improved Grab menu, and the bite on the other goblin is made", Expect.All(
                    Expect.StepStatus("hero", 1, "NaturalAttack(Claw,held)", 0, "done"),
                    Expect.StepStatus("hero", 1, "AnswerImprovedGrab(hold)", 0, "done"),
                    Expect.StepStatus("hero", 1, "NaturalAttack(Bite,other)", 0, "done")))
                .Expect("The free check is rolled at -20 for the hold (combat log)", v =>
                {
                    TraceEvent line = v.Of("log").FirstOrDefault(e => (e.Str("text") ?? "").Contains("holding with its claw only (-20)"));
                    return line != null ? ExpectResult.Pass(line.Str("text"), line.Seq) : ExpectResult.Fail("no hold attempt at -20 in the log");
                })
                .Expect("The held goblin is grappled and the hero is not (MM p.310: the holder is not considered grappled)", v =>
                {
                    JsonObj h = v.Snapshot("hero", 2, "hero"), g = v.Snapshot("held", 2, "hero");
                    if (h == null || g == null) return ExpectResult.Inconclusive("no round-2 snapshot");
                    bool heroFree = !HasCond(h, "Grappled") && !(h.Get("gr") is bool hg && hg);
                    return heroFree && HasCond(g, "Grappled")
                        ? ExpectResult.Pass("goblin grappled, hero not")
                        : ExpectResult.Fail("hero grappled " + HasCond(h, "Grappled") + ", goblin grappled " + HasCond(g, "Grappled"));
                })
                .Expect("The second claw at the held goblin is refused: the holder's other attacks go against other opponents (CMB-163)", v =>
                {
                    List<TraceEvent> claws = v.Steps("hero", "NaturalAttack(Claw,held)", 1);
                    if (claws.Count < 2) return ExpectResult.Fail(claws.Count + " claw steps at the held goblin");
                    TraceEvent bar = v.Of("log").FirstOrDefault(e => e.Round == 1 && (e.Str("text") ?? "").Contains("other attacks only against other opponents"));
                    return claws[1].Str("status") == "refused" && bar != null
                        ? ExpectResult.Pass("refused with the hold's reason", claws[1].Seq, bar.Seq)
                        : ExpectResult.Fail("second claw " + claws[1].Str("status") + ", bar logged " + (bar != null), claws[1].Seq);
                })
                .Expect("A trip at the held goblin is refused with the hold's reason too, and no trip is resolved (no attack in any form, delegated RAW reading 2026-10-14, CMB-163)", v =>
                {
                    TraceEvent trip = v.Steps("hero", "Maneuver(Trip", 1).FirstOrDefault();
                    if (trip == null) return ExpectResult.Fail("no trip step");
                    List<TraceEvent> claws = v.Steps("hero", "NaturalAttack(Claw,held)", 1);
                    if (claws.Count < 2) return ExpectResult.Fail(claws.Count + " claw steps at the held goblin", trip.Seq);
                    // Step events are emitted after their step ran, so the trip's own bar line lies after the second
                    // claw's step event and before the trip's step event.
                    TraceEvent bar = v.Of("log").FirstOrDefault(e => e.Round == 1 && e.Seq > claws[1].Seq && e.Seq < trip.Seq
                        && (e.Str("text") ?? "").Contains("other attacks only against other opponents"));
                    bool noTrip = !v.Maneuvers("hero", SpecialAttackType.Trip).Any(e => e.Round == 1);
                    return trip.Str("status") == "refused" && bar != null && noTrip
                        ? ExpectResult.Pass("trip refused with the hold's reason", trip.Seq, bar.Seq)
                        : ExpectResult.Fail("trip " + trip.Str("status") + ", bar line for the trip " + (bar != null) + ", trip resolved " + !noTrip, trip.Seq);
                })
                .Expect("Round 2: the hold's Damage check (at -20) is done and deals the claw's damage (MM p.310)", v =>
                {
                    TraceEvent step = v.Steps("hero", "GrappleAction(Damage", 2).FirstOrDefault();
                    if (step == null || step.Str("status") != "done") return ExpectResult.Fail("the Damage step is " + (step != null ? step.Str("status") : "missing"));
                    TraceEvent line = v.Of("log").FirstOrDefault(e => e.Round == 2 && (e.Str("text") ?? "").Contains("Claw's damage"));
                    return line != null ? ExpectResult.Pass("claw damage logged", step.Seq, line.Seq) : ExpectResult.Fail("no claw damage in round 2", step.Seq);
                })
                .Expect("Round 2: the Release button lets go, and the goblin is no longer grappled", v =>
                {
                    TraceEvent step = v.Steps("hero", "GrappleAction(ReleasePin", 2).FirstOrDefault();
                    if (step == null || step.Str("status") != "done") return ExpectResult.Fail("the release step is " + (step != null ? step.Str("status") : "missing"));
                    JsonObj g = v.Final("held");
                    return g != null && !HasCond(g, "Grappled") && !(g.Get("gr") is bool gg && gg)
                        ? ExpectResult.Pass("goblin free", step.Seq)
                        : ExpectResult.Fail("the goblin is still grappled", step.Seq);
                })
                .Build();
        }

        /// <summary>
        /// The AI side of the hold (MM p.310): a Large giant praying mantis (grapple +11; claws trigger Improved Grab)
        /// attacks a weak Small halfling (grapple -9) with a fighter also in its reach. Its default choice holds with the claw
        /// (another foe in reach, and -9 against -9 keeps even odds; AIProfile.DefaultShouldHoldWithImprovedGrab), so it is
        /// not grappled, and its sequence makes no further attack on the halfling. On round 2 it opens its turn with the
        /// hold's Damage check, which deals the claws' damage. A second Improved Grab while holding (refused: one grapple
        /// link per creature, CMB-163) is covered by GrappleDamageRulesTests.TestImprovedGrabOneGrappleLinkPerCreature.
        /// Grapple dice: the grab's check 20 against 1, then the round-2 Damage check 20 against 1; every other d20 19.
        /// </summary>
        private static ScenarioDef ImprovedGrabHoldAi()
        {
            return Rules("rules/improved-grab-hold-ai", "An AI mantis holds a halfling with its claw while a fighter is in reach: not grappled, no second grab, and its later Damage checks deal the claw's damage (MM p.310, CMB-148, CMB-163)")
                .Information(InformationMode.Open) // under fair information nobody sees that the halfling has Strength 1 and no base attack bonus (batch 17 step 20b)
                .Covers("CMB-148", "CMB-149", "CMB-163", "MM p.310", "MM p.285", "AI")
                .MaxRounds(2)
                .Pc("halfling", ActorSource.Stats(() => FighterOfRace("Halfling", "Halfling")), 10, 10, Control.Scripted)
                .Pc("fighter", ActorSource.Stats(() => FighterOfRace("Fighter", "Human")), 10, 11, Control.Scripted)
                .Npc("mantis", "giant_praying_mantis", 11, 10, Control.Scripted)
                .Tweak("halfling", c => { SturdyDummy(c); c.Stats.STR = 1; c.Stats.BaseAttackBonusOverride = 0; })
                .Tweak("fighter", SturdyDummy)
                .Initiative("mantis", "halfling", "fighter")
                .RecordDice()
                .Force(20, 20, "Grapple check", 1)
                .Force(20, 1, "Grapple check", 1)
                .Force(20, 20, "Grapple check", 1)
                .Force(20, 1, "Grapple check", 1)
                .Force(20, 19, null, -1)
                .Turn("mantis", 1, Step.Attack("halfling"))
                .Turn("halfling", 0, Step.Pass())
                .Turn("fighter", 0, Step.Pass())
                .AiWhenUnscripted("mantis")
                .Expect("Round 1: the claw hit on the halfling ends in a hold with the claw (combat log)", v =>
                {
                    TraceEvent line = v.Of("log").FirstOrDefault(e => e.Round == 1 && (e.Str("text") ?? "").Contains("holding with its claws only (-20)"));
                    return line != null ? ExpectResult.Pass(line.Str("text"), line.Seq) : ExpectResult.Fail("no hold attempt in round 1");
                })
                .Expect("The halfling is grappled and the mantis is not on round 2 (MM p.310)", v =>
                {
                    JsonObj m = v.Snapshot("mantis", 2, "mantis"), h = v.Snapshot("halfling", 2, "mantis");
                    if (m == null || h == null) return ExpectResult.Inconclusive("no round-2 snapshot");
                    bool mantisFree = !HasCond(m, "Grappled") && !(m.Get("gr") is bool mg && mg);
                    return mantisFree && HasCond(h, "Grappled")
                        ? ExpectResult.Pass("halfling grappled, mantis not")
                        : ExpectResult.Fail("mantis grappled " + HasCond(m, "Grappled") + ", halfling grappled " + HasCond(h, "Grappled"));
                })
                .Expect("After the hold no other attack in round 1 goes to the held halfling (its remaining attacks go against other opponents; delegated RAW reading 2026-10-14, CMB-163), and the fighter is never grabbed", v =>
                {
                    List<TraceEvent> onHalfling = v.Attacks("mantis", "halfling", false, 1);
                    JsonObj f = v.Snapshot("fighter", 2, "mantis");
                    return onHalfling.Count == 1 && !HasCond(f, "Grappled")
                        ? ExpectResult.Pass("one attack on the halfling, fighter free", onHalfling.Select(e => e.Seq).ToArray())
                        : ExpectResult.Fail(onHalfling.Count + " attacks on the halfling, fighter grappled " + HasCond(f, "Grappled"), onHalfling.Select(e => e.Seq).ToArray());
                })
                .Expect("Round 2: the mantis opens with the hold's Damage check and deals the claws' damage (MM p.310)", v =>
                {
                    TraceEvent header = v.Of("log").FirstOrDefault(e => e.Round == 2 && (e.Str("text") ?? "").Contains("chooses grapple action [DamageOpponent]") && (e.Str("text") ?? "").Contains("Improved Grab hold"));
                    if (header == null) return ExpectResult.Fail("no hold Damage check in round 2");
                    TraceEvent dmg = v.Of("log").FirstOrDefault(e => e.Round == 2 && e.Seq > header.Seq && (e.Str("text") ?? "").Contains("Claws's damage"));
                    return dmg != null ? ExpectResult.Pass("hold damage", header.Seq, dmg.Seq) : ExpectResult.Fail("the Damage check dealt no claw damage", header.Seq);
                })
                .Build();
        }

        /// <summary>
        /// The PC side of the hold damage on a grapple check other than Damage (MM p.310; owner ruling 2026-10-14; delegated
        /// RAW reading 2026-10-14 for nonlethal): a PC fighting with a bite and two claws (grapple +13) with Improved Grab on
        /// its claw grabs a Small goblin (grapple -9) on round 1 and grapples normally. On round 2 its Pin button opens the
        /// hold damage-mode menu; it picks nonlethal, so the pin check takes -4 and the won pin deals the claw's damage as
        /// nonlethal damage (grapple dice forced to 10).
        /// </summary>
        private static ScenarioDef ImprovedGrabHoldDamageModeUi()
        {
            return ForceGrabDice(Rules("rules/improved-grab-hold-damage-mode-ui", "A PC grabber's won pin in a later round deals the claw's damage, made nonlethal at -4 in the hold damage-mode menu (MM p.310, PHB p.146, CMB-148)")
                .Covers("CMB-148", "MM p.310", "PHB p.146", "PHB p.156", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => NaturalManeuverBeast("Hero", NaturalPrimary("Bite"), NaturalSecondaryPair("Claw"))), 10, 10, Control.Ui)
                .Npc("held", "goblin", 11, 10, Control.Scripted)
                .Tweak("hero", c =>
                {
                    StripAllWeapons(c);
                    c.Stats.HasImprovedGrab = true;
                    c.Stats.ImprovedGrabTriggerAttackName = "Claw";
                })
                .Tweak("held", WeakGrappleGoblin)
                .Initiative("hero", "held"))
                .Turn("held", 0, Step.Pass())
                .Turn("hero", 1, Step.NaturalAttack("held", "Claw"), Step.AnswerImprovedGrab("grapple"))
                .Turn("hero", 2, Step.GrappleAction("Pin", "Nonlethal damage"))
                .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                .Expect("Round 1: the claw hits and the grab is conducted normally", Expect.All(
                    Expect.StepStatus("hero", 1, "NaturalAttack(Claw,held)", 0, "done"),
                    Expect.StepStatus("hero", 1, "AnswerImprovedGrab(grapple)", 0, "done")))
                .Expect("Round 2: the Pin step is done through the hold damage-mode menu", Expect.StepStatus("hero", 2, "GrappleAction(Pin", 0, "done"))
                .Expect("Round 2: the pin check takes -4 for nonlethal hold damage, and the won pin deals the claw's damage as nonlethal (MM p.310, PHB p.146)", v =>
                {
                    TraceEvent penalty = v.Of("log").FirstOrDefault(e => e.Round == 2 && (e.Str("text") ?? "").Contains("Nonlethal damage with the Claw (Improved Grab)"));
                    TraceEvent dmg = v.Of("log").FirstOrDefault(e => e.Round == 2 && (e.Str("text") ?? "").Contains("also deals the Claw's damage")
                        && (e.Str("text") ?? "").Contains(" nonlethal ("));
                    if (dmg == null) return ExpectResult.Fail("no nonlethal claw hold damage in round 2");
                    return penalty != null ? ExpectResult.Pass(dmg.Str("text"), penalty.Seq, dmg.Seq) : ExpectResult.Fail("the -4 for nonlethal hold damage is not in the pin check", dmg.Seq);
                })
                .Build();
        }

        // ── Grapple moves and attacks of opportunity (owner interpretation 2026-10-11, CMB-152; PHB p.137, p.156-157) ──

        /// <summary>
        /// A Ui fighter (Improved Grapple) grapples an orc on round 1 (it moves into the orc's square, 11,10); an orc guard
        /// stands next to that square. On round 2 the fighter escapes its own grapple (grapple checks forced) and takes the
        /// free move to (10,10): leaving the guard's threatened square provokes one AoO from the guard, none from the former
        /// grapple partner. With <paramref name="dropped"/>, the fighter is at 2 hp and the guard's AoO (forced 19) drops it:
        /// the move stops and its turn ends (CMB-152), so its EndTurn step is dropped; an ally keeps the fight going.
        /// </summary>
        private static ScenarioDef GrappleEscapeMoveAoO(bool dropped)
        {
            string id = dropped ? "rules/grapple-escape-move-aoo-drop" : "rules/grapple-escape-move-aoo";
            string title = dropped
                ? "An AoO from a third party drops a PC on its escape move: the move stops and its turn ends (CMB-152)"
                : "A PC's escape move provokes from a third party only, not from its former grapple partner (owner interpretation 2026-10-11, CMB-152)";
            ScenarioBuilder b = Rules(id, title)
                .Covers("CMB-152", "PHB p.137", "PHB p.157", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6, "Improved Grapple")), 10, 10, Control.Ui)
                .Pc("ally", ActorSource.Stats(() => Fighter("Ally", 6)), 3, 3, Control.Scripted)
                .Npc("orc", "orc_grapple_drill", 11, 10, Control.Scripted)
                .Npc("guard", "orc_berserker", 12, 10, Control.Scripted)
                .Tweak("hero", c => { StripOffHand(c); c.Stats.CanMakeAttacksOfOpportunity = false; if (dropped) c.Stats.CurrentHP = 2; })
                .Tweak("orc", SturdyDummy)
                .Tweak("guard", SturdyDummy)
                .Initiative("hero", "orc", "guard", "ally")
                .RecordDice()
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", 1)
                .Force(20, 1, "Grapple check", 1)
                .Force(20, 20, "Grapple check", 1)
                .Force(20, 1, "Grapple check", 1);
            if (dropped)
                b = b.Force(20, 19, null, -1);
            b = b
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Grapple, "orc"))
                .Turn("hero", 2, Step.GrappleEscape(10, 10), Step.EndTurn())
                .Turn("orc", 0, Step.Pass())
                .Turn("guard", 0, Step.Pass())
                .Turn("ally", 0, Step.Pass())
                .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                .Expect("Round 1: the grapple holds and the hero shares the orc's square (11,10) next to the guard", v =>
                {
                    JsonObj h = v.Snapshot("hero", 2, "hero");
                    return HasCond(h, "Grappled") && Pos(h) == new Vector2Int(11, 10)
                        ? ExpectResult.Pass("hero grappled at (11,10)")
                        : ExpectResult.Fail("hero at " + Pos(h) + ", grappled " + HasCond(h, "Grappled"));
                })
                .Expect("Round 2: the escape (and its free move) is done", Expect.StepStatus("hero", 2, "GrappleAction(Escape", 0, "done"))
                .Expect("The escape move provokes exactly one AoO, from the guard; none from the former grapple partner (CMB-152)", v =>
                {
                    List<TraceEvent> guard = v.AoOs("guard", "hero", "movement");
                    List<TraceEvent> orc = v.AoOs("orc", "hero", "movement");
                    return guard.Count == 1 && orc.Count == 0
                        ? ExpectResult.Pass("guard 1, orc 0", guard.Select(e => e.Seq).ToArray())
                        : ExpectResult.Fail("guard " + guard.Count + ", orc " + orc.Count, guard.Concat(orc).Select(e => e.Seq).ToArray());
                });
            if (dropped)
            {
                b = b
                    .Expect("The AoO drops the hero: the move stops in the shared square and the turn ends, so the EndTurn step is dropped", v =>
                    {
                        JsonObj h = v.Snapshot("hero", 2, "orc");
                        TraceEvent move = v.Steps("hero", "EndTurn", 2).FirstOrDefault();
                        if (h == null) return ExpectResult.Inconclusive("no snapshot at the orc's round-2 turn");
                        bool down = ScenarioChecks.IsDownSnapshot(h);
                        bool stayed = Pos(h) == new Vector2Int(11, 10);
                        bool moveDropped = move != null && move.Str("status") == "dropped";
                        return down && stayed && moveDropped
                            ? ExpectResult.Pass("hero down at (11,10), EndTurn dropped", move.Seq)
                            : ExpectResult.Fail("down " + down + ", at " + Pos(h) + ", EndTurn " + (move != null ? move.Str("status") : "missing"));
                    });
            }
            else
            {
                b = b.Expect("The hero ends the escape move at (10,10), free of the grapple", v =>
                {
                    JsonObj h = v.Snapshot("hero", 2, "orc");
                    if (h == null) return ExpectResult.Inconclusive("no snapshot at the orc's round-2 turn");
                    if (ScenarioChecks.IsDownSnapshot(h)) return ExpectResult.Inconclusive("the hero was dropped by the AoO");
                    TraceEvent mv = v.Moves("hero", 2).FirstOrDefault(e => e.Get("to") is Vector2Int to && to == new Vector2Int(10, 10));
                    return mv != null && !HasCond(h, "Grappled")
                        ? ExpectResult.Pass("moved to (10,10)", mv.Seq)
                        : ExpectResult.Fail("no escape move to (10,10), or still grappled");
                });
            }
            return b.Build();
        }

        /// <summary>
        /// A Ui fighter (Improved Grapple) grapples an orc on round 1 (shared square 11,10, an orc guard next to it at
        /// 12,10). On round 2 it wins the grapple move check (forced) and drags the orc two squares west to (9,10): leaving
        /// the guard's threatened square provokes one AoO from the guard and none from the dragged orc (owner interpretation
        /// 2026-10-11, CMB-152); the orc is dragged along.
        /// </summary>
        private static ScenarioDef GrappleDragAoOUi()
        {
            return Rules("rules/grapple-drag-aoo-ui", "A PC dragging its grapple partner provokes from a third party only (owner interpretation 2026-10-11, CMB-152)")
                .Covers("CMB-152", "PHB p.137", "PHB p.156", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6, "Improved Grapple")), 10, 10, Control.Ui)
                .Npc("orc", "orc_grapple_drill", 11, 10, Control.Scripted)
                .Npc("guard", "orc_berserker", 12, 10, Control.Scripted)
                .Tweak("hero", c => { StripOffHand(c); c.Stats.CanMakeAttacksOfOpportunity = false; SturdyDummy(c); })
                .Tweak("orc", SturdyDummy)
                .Tweak("guard", SturdyDummy)
                .Initiative("hero", "orc", "guard")
                .RecordDice()
                .Force(20, 20, "Touch attack")
                .Force(20, 20, "Grapple check", 2)
                .Force(20, 1, "Grapple check", -1)
                .Force(20, 20, "(attacker)", 1)
                .Force(20, 1, "(defender)", 1)
                .Turn("hero", 1, Step.Maneuver(SpecialAttackType.Grapple, "orc"))
                .Turn("hero", 2, Step.GrappleMove(9, 10))
                .Turn("orc", 0, Step.Pass())
                .Turn("guard", 0, Step.Pass())
                .Expect("The hero's turns are Ui turns", Expect.Controller("hero", "ui"))
                .Expect("Round 2: the grapple move is done", Expect.StepStatus("hero", 2, "GrappleAction(Move", 0, "done"))
                .Expect("The drag provokes exactly one AoO, from the guard; none from the dragged orc (CMB-152)", v =>
                {
                    List<TraceEvent> guard = v.AoOs("guard", "hero", "movement");
                    List<TraceEvent> orc = v.AoOs("orc", "hero", "movement");
                    return guard.Count == 1 && orc.Count == 0
                        ? ExpectResult.Pass("guard 1, orc 0", guard.Select(e => e.Seq).ToArray())
                        : ExpectResult.Fail("guard " + guard.Count + ", orc " + orc.Count, guard.Concat(orc).Select(e => e.Seq).ToArray());
                })
                .Expect("The hero ends at (9,10) and the orc is dragged along beside it, still grappled", v =>
                {
                    JsonObj h = v.Snapshot("hero", 2, "orc"), o = v.Snapshot("orc", 2, "orc");
                    if (h == null || o == null) return ExpectResult.Inconclusive("no snapshot at the orc's round-2 turn");
                    if (ScenarioChecks.IsDownSnapshot(h)) return ExpectResult.Inconclusive("the hero was dropped by the AoO");
                    Vector2Int? hp = Pos(h), op = Pos(o);
                    bool beside = hp.HasValue && op.HasValue && Mathf.Max(Mathf.Abs(hp.Value.x - op.Value.x), Mathf.Abs(hp.Value.y - op.Value.y)) <= 1;
                    return hp == new Vector2Int(9, 10) && beside && op != new Vector2Int(11, 10) && HasCond(o, "Grappled")
                        ? ExpectResult.Pass("hero at (9,10), orc dragged to " + op)
                        : ExpectResult.Fail("hero at " + hp + ", orc at " + op + ", orc grappled " + HasCond(o, "Grappled"));
                })
                .Build();
        }


        // ── Weapon damage by size (CMB-119; DMG p.28 Tables 2-2 and 2-3) ──────────

        /// <summary>A fighter 4 like <see cref="Fighter"/> but of the given race (a halfling is Small, PHB p.19).</summary>
        private static CharacterStats FighterOfRace(string name, string race)
        {
            var s = new CharacterStats(
                name: name, level: 4, characterClass: "Fighter",
                str: 16, dex: 12, con: 14, wis: 10, intelligence: 10, cha: 10,
                bab: 4, armorBonus: 0, shieldBonus: 0,
                damageDice: 8, damageCount: 1, bonusDamage: 0,
                baseSpeed: 6, atkRange: 1, baseHitDieHP: 32, raceName: race);
            s.BaseAttackBonusOverride = 4;
            return s;
        }

        /// <summary>
        /// Strips the off-hand kit and applies the real Enlarge Person or Reduce Person effect through the target's
        /// StatusEffectManager (the size shift and inventory recalculation of the spell's buff path); a harness
        /// stand-in for the cast itself, which no NPC caster in the catalog prepares.
        /// </summary>
        private static Action<CharacterController> WithSizeSpell(string spellId) => c =>
        {
            StripOffHand(c);
            SpellDatabase.Init();
            SpellData spell = SpellDatabase.GetSpell(spellId);
            if (spell != null && c.StatusEffectManager != null)
                c.StatusEffectManager.AddEffect(spell.Clone(), "ScenarioHarness", 1);
        };

        /// <summary>Every attack by <paramref name="key"/> rolls <paramref name="dice"/>; a hit that is not a crit rolls within those dice.</summary>
        private static Func<TraceView, ExpectResult> RollsDice(string key, string dice)
        {
            return v =>
            {
                List<TraceEvent> attacks = v.Attacks(key, null, false);
                if (attacks.Count == 0) return ExpectResult.Fail("no attack by " + key);
                TraceEvent wrong = attacks.FirstOrDefault(e => e.Str("dice") != dice);
                if (wrong != null) return ExpectResult.Fail(key + " rolled " + wrong.Str("dice") + " with " + wrong.Str("weapon"), wrong.Seq);
                string[] parts = dice.Split('d');
                int count = int.Parse(parts[0]), sides = int.Parse(parts[1]);
                TraceEvent outOfRange = attacks.FirstOrDefault(e => e.Bool("hit") && !e.Bool("confirmed")
                    && (e.Int("baseRoll") < count || e.Int("baseRoll") > count * sides));
                if (outOfRange != null) return ExpectResult.Fail("base roll " + outOfRange.Int("baseRoll") + " outside " + dice, outOfRange.Seq);
                return ExpectResult.Pass(attacks.Count + " attacks with " + attacks[0].Str("weapon") + ", " + dice, attacks.Select(e => e.Seq).ToArray());
            };
        }

        private static Func<TraceView, ExpectResult> ActorSize(string key, SizeCategory size)
        {
            return v =>
            {
                TraceEvent a = v.Of("actor").FirstOrDefault(e => e.Str("key") == key);
                object got = a != null ? a.Get("size") : null;
                return got is SizeCategory s && s == size
                    ? ExpectResult.Pass(key + " is " + size, a.Seq)
                    : ExpectResult.Fail(key + " is " + (got ?? "missing"));
            };
        }

        /// <summary>
        /// Each attacker makes one scripted attack with its weapon; the trace's attack dice must match the DMG tables
        /// for its size: a Medium longsword 1d8, a halfling's 1d6, an enlarged human's 2d6, a reduced human's 1d6, the
        /// Small goblin's morningstar 1d6 and the Large ogre's greatclub 2d8, both for the MM ogre, whose data lists the
        /// greatclub under MainHand (ITM-004), and for ogre_brute, whose data lists it under RightHand (CMB-119). Both
        /// spawn holding it.
        /// </summary>
        private static ScenarioDef WeaponSizeDamage()
        {
            return Rules("rules/weapon-size-damage", "Weapon damage dice follow the wielder's size: DMG Tables 2-2 and 2-3 (p.28), PHB Table 7-5, MM goblin and ogre (CMB-119)")
                .Covers("CMB-119", "DMG p.28", "PHB p.116", "PHB p.226", "PHB p.269", "MM p.133", "MM p.199")
                .MaxRounds(1)
                .Pc("medium", ActorSource.Stats(() => FighterOfRace("Medium", "Human")), 3, 3, Control.Scripted)
                .Pc("halfling", ActorSource.Stats(() => FighterOfRace("Halfling", "Halfling")), 3, 7, Control.Scripted)
                .Pc("enlarged", ActorSource.Stats(() => FighterOfRace("Enlarged", "Human")), 3, 11, Control.Scripted)
                .Pc("reduced", ActorSource.Stats(() => FighterOfRace("Reduced", "Human")), 3, 15, Control.Scripted)
                .Npc("d1", "target_dummy", 4, 3, Control.Idle)
                .Npc("d2", "target_dummy", 4, 7, Control.Idle)
                .Npc("d3", "target_dummy", 5, 11, Control.Idle)
                .Npc("d4", "target_dummy", 4, 15, Control.Idle)
                .Npc("goblin", "goblin", 2, 3, Control.Scripted)
                .Npc("ogre", "ogre", 1, 7, Control.Scripted)
                .Npc("brute", "ogre_brute", 1, 14, Control.Scripted)
                .Tweak("medium", StripOffHand)
                .Tweak("halfling", StripOffHand)
                .Tweak("enlarged", WithSizeSpell(DND35e.Identifiers.SpellNames.ENLARGE_PERSON))
                .Tweak("reduced", WithSizeSpell(DND35e.Identifiers.SpellNames.REDUCE_PERSON))
                .Initiative("medium", "halfling", "enlarged", "reduced", "goblin", "ogre", "brute")
                .Turn("medium", 1, Step.Attack("d1"))
                .Turn("halfling", 1, Step.Attack("d2"))
                .Turn("enlarged", 1, Step.Attack("d3"))
                .Turn("reduced", 1, Step.Attack("d4"))
                .Turn("goblin", 1, Step.Attack("medium"))
                .Turn("ogre", 1, Step.Attack("halfling"))
                .Turn("brute", 1, Step.Attack("reduced"))
                .Expect("Sizes: halfling and reduced human Small, enlarged human Large, goblin Small, ogre Large (PHB p.226, p.269)", Expect.All(
                    ActorSize("medium", SizeCategory.Medium), ActorSize("halfling", SizeCategory.Small),
                    ActorSize("enlarged", SizeCategory.Large), ActorSize("reduced", SizeCategory.Small),
                    ActorSize("goblin", SizeCategory.Small), ActorSize("ogre", SizeCategory.Large),
                    ActorSize("brute", SizeCategory.Large)))
                .Expect("A Medium longsword rolls 1d8 (PHB Table 7-5)", RollsDice("medium", "1d8"))
                .Expect("A halfling's longsword rolls 1d6 (PHB Table 7-5; DMG Table 2-3)", RollsDice("halfling", "1d6"))
                .Expect("An enlarged human's longsword rolls 2d6 (Enlarge Person, PHB p.226; DMG Table 2-2)", RollsDice("enlarged", "2d6"))
                .Expect("A reduced human's longsword rolls 1d6 (Reduce Person, PHB p.269; DMG Table 2-3)", RollsDice("reduced", "1d6"))
                .Expect("The Small goblin's morningstar rolls 1d6 (MM p.133; DMG Table 2-3)", RollsDice("goblin", "1d6"))
                .Expect("The Large ogre's spawned greatclub (a MainHand entry, ITM-004) rolls 2d8 (MM p.199; DMG Table 2-2)", RollsDice("ogre", "2d8"))
                .Expect("The Large ogre_brute's spawned greatclub rolls 2d8 (DMG Table 2-2)", RollsDice("brute", "2d8"))
                .Build();
        }

        // ── Combat log pool (UI-001) ────────────────────────────────────

        /// <summary>Combat log lines the scribe writes on each of its turns (more than the log keeps, so lines are trimmed and reused).</summary>
        private const int LogPoolLinesPerTurn = CombatLogPanel.MaxMessages + 20;

        /// <summary>
        /// Not a rules check: the combat log's line objects stay bounded (UI-001). A scripted scribe writes 520 lines
        /// through CombatUI.ShowCombatLog on each of its two turns and notes, in deterministic terms, what it finds
        /// right after: no new inactive PooledLogMsg root object; the panel has exactly one CombatLogPool holder; the
        /// scrollable log keeps at most 500 lines; the combat-log line objects anywhere in the scene (counted by
        /// FindObjectsByType, so lines left under an old holder or anywhere else count too) number at most
        /// CombatLogPanel.MaxLineObjects (501); and the second turn adds no line object. Before the fix each log call
        /// built a new pool and orphaned its 50 prewarmed lines; a regression that rebuilt the pool under a new holder
        /// would fail the holder, bound and turn-2 checks. The leak sweep (every 30 frames) cannot hide a leak here:
        /// the scribe writes and counts within one frame.
        /// </summary>
        private static ScenarioDef CombatLogPool()
        {
            return Rules("rules/combat-log-pool", "The combat log reuses its pooled lines: no orphans, one pool, bounded object count (UI-001)")
                .Covers("UI-001")
                .Grouping(GroupMode.Off) // counts pooled lines as they apply (grouped AI turns step 9)
                .MaxRounds(2)
                .Pc("scribe", ActorSource.Stats(() => Fighter("Scribe", 1)), 5, 10, Control.Scripted)
                .Npc("dummy", "target_dummy", 15, 10, Control.Idle)
                .Initiative("scribe", "dummy")
                .Script("scribe", WriteLogLines)
                .Expect("The fight is halted as a stalemate when round 3 begins", Expect.Outcome(Outcome.Stalemate))
                .Expect("Both turns note their counts", v => LogPoolNotes(v).Count == 2
                    ? ExpectResult.Pass("2 notes") : ExpectResult.Fail(LogPoolNotes(v).Count + " log-pool notes, expected 2"))
                .Expect("Writing 520 lines leaves no inactive PooledLogMsg object at the scene root (UI-001)", v => LogPoolCheck(v, "roots+0"))
                .Expect("The panel keeps exactly one line pool (one CombatLogPool holder)", v => LogPoolCheck(v, "holders=1"))
                .Expect("The scrollable log keeps at most 500 lines and the scene holds at most 501 combat-log line objects", v => LogPoolCheck(v, "visible<=max", "lines<=max"))
                .Expect("The second turn reuses pooled lines and adds no line object", v =>
                {
                    TraceEvent n = LogPoolNotes(v).FirstOrDefault(e => e.Str("text").StartsWith("log-pool turn 2", StringComparison.Ordinal));
                    if (n == null) return ExpectResult.Fail("no turn-2 note");
                    return n.Str("text").Contains("lines+0") ? ExpectResult.Pass(n.Str("text"), n.Seq) : ExpectResult.Fail(n.Str("text"), n.Seq);
                })
                .Build();
        }

        private static List<TraceEvent> LogPoolNotes(TraceView v)
            => v.Of("note").Where(e => (e.Str("text") ?? "").StartsWith("log-pool turn", StringComparison.Ordinal)).ToList();

        private static ExpectResult LogPoolCheck(TraceView v, params string[] needles)
        {
            List<TraceEvent> notes = LogPoolNotes(v);
            if (notes.Count == 0) return ExpectResult.Fail("no log-pool note");
            foreach (TraceEvent n in notes)
                foreach (string needle in needles)
                    if (!n.Str("text").Contains(needle))
                        return ExpectResult.Fail(n.Str("text"), n.Seq);
            return ExpectResult.Pass(string.Join(" | ", notes.Select(n => n.Str("text"))));
        }

        private static int _logPoolLinesAfterTurn1;

        /// <summary>
        /// Scribe script: writes <see cref="LogPoolLinesPerTurn"/> log lines and notes what it finds. Absolute counts
        /// below the bound depend on what earlier jobs in the Play session logged, so the note holds only deltas,
        /// bounds and the holder count; an out-of-bound count is written out, since a failing run has no hash to keep.
        /// </summary>
        private static System.Collections.IEnumerator WriteLogLines(ScenarioContext ctx, CharacterController scribe)
        {
            CombatUI ui = ctx.Gm != null ? ctx.Gm.CombatUI : null;
            int round = ctx.Gm != null ? ctx.Gm.CurrentRound : 0;
            int turn = round <= 1 ? 1 : 2;
            if (ui == null || ui.CombatLogContent == null)
            {
                ctx.Note("log-pool turn " + turn + ": no CombatUI or log content");
                yield break;
            }

            int rootsBefore = CountLogPoolRoots();
            for (int i = 1; i <= LogPoolLinesPerTurn; i++)
                ui.ShowCombatLog("Scribe log line " + turn + "." + i);

            CombatLogPanel panel = ui.GetComponent<CombatLogPanel>();
            int roots = CountLogPoolRoots() - rootsBefore;
            int visible = ui.CombatLogContent.transform.childCount;
            int holders = -1;
            if (panel != null)
                panel.CountLineObjects(out holders);
            int lines = CountLogLineObjects();
            string note = "log-pool turn " + turn + ": roots" + (roots >= 0 ? "+" : "") + roots
                + (panel != null ? " holders=" + holders : " (no panel)")
                + (visible <= CombatLogPanel.MaxMessages ? " visible<=max" : " visible=" + visible)
                + (lines <= CombatLogPanel.MaxLineObjects ? " lines<=max" : " lines=" + lines);
            if (turn == 1)
                _logPoolLinesAfterTurn1 = lines;
            else
                note += " lines" + (lines - _logPoolLinesAfterTurn1 >= 0 ? "+" : "") + (lines - _logPoolLinesAfterTurn1);
            ctx.Note(note);
        }

        private static int CountLogPoolRoots()
        {
            int n = 0;
            foreach (GameObject go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (go != null && !go.activeSelf && go.name == CombatLogPanel.PooledLineName)
                    n++;
            return n;
        }

        /// <summary>
        /// Every combat-log line object in the loaded scenes, active or not and wherever it is parented: a GameObject
        /// with a Text and a LayoutElement named PooledLogMsg (free) or LogMsg_N (visible), as CombatLogPanel makes them.
        /// </summary>
        private static int CountLogLineObjects()
        {
            int n = 0;
            foreach (UnityEngine.UI.LayoutElement le in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.LayoutElement>(FindObjectsInactive.Include))
            {
                if (le == null) continue;
                string name = le.gameObject.name;
                if ((name == CombatLogPanel.PooledLineName || name.StartsWith("LogMsg_", StringComparison.Ordinal))
                    && le.GetComponent<UnityEngine.UI.Text>() != null)
                    n++;
            }
            return n;
        }

        // ── Enemy pool slot reuse (CRE-046) ─────────────────────────────

        /// <summary>The trait creatures of rules/slot-reuse-traits, in pool-slot order, and the squares both scenarios use.</summary>
        private static readonly string[] SlotReuseTraitIds = { "allip", "hell_hound", "ghast", "gibbering_mouther", "troll" };
        private static readonly Vector2Int[] SlotReuseSquares =
        {
            new Vector2Int(15, 2), new Vector2Int(15, 5), new Vector2Int(15, 8), new Vector2Int(15, 11), new Vector2Int(15, 14)
        };

        /// <summary>The innate traits a controller carries, as names (empty for a creature without any).</summary>
        private static List<string> SlotTraits(CharacterController c)
        {
            var t = new List<string>();
            if (c == null) return t;
            if (c.IsIncorporeal) t.Add("incorporeal");
            if (c.HasAuraAbility) t.Add("aura");
            if (c.HasBreathWeapon) t.Add("breath");
            if (c.BreathModeCount > 1) t.Add("secondary-breath");
            if (c.HasFrightfulPresence) t.Add("frightful-presence");
            if (c.HasEngulf) t.Add("engulf");
            if (c.HasRangedSpecialAttack) t.Add("ranged-special");
            if (c.HasBloodDrain) t.Add("blood-drain");
            if (c.HasTerrainManipulation) t.Add("terrain");
            if (c.HasStenchAura) t.Add("stench");
            if (c.HasRegeneration) t.Add("regeneration");
            return t;
        }

        /// <summary>The traits each creature of <see cref="SlotReuseTraitIds"/> must show (the positive control).</summary>
        private static bool HoldsExpectedTraits(string id, CharacterController c)
        {
            List<string> t = SlotTraits(c);
            switch (id)
            {
                case "allip": return t.Contains("incorporeal") && t.Contains("aura");
                case "hell_hound": return t.Contains("breath");
                case "ghast": return t.Contains("stench");
                case "gibbering_mouther": return t.Contains("aura") && t.Contains("ranged-special") && t.Contains("terrain") && t.Contains("blood-drain") && t.Contains("engulf");
                case "troll": return t.Contains("regeneration");
                default: return false;
            }
        }

        /// <summary>
        /// First of the CRE-046 pair (not a rules check): a fighter against five trait creatures in pool slots 0-4
        /// (allip, hell hound, ghast, gibbering mouther, troll), all AI-run for one round so their abilities run. The
        /// fighter's assert confirms each slot carries its creature's traits, so rules/slot-reuse-plain, which follows
        /// it in the same Play session, starts from slots that held them.
        /// </summary>
        private static ScenarioDef SlotReuseTraits()
        {
            ScenarioBuilder b = Rules("rules/slot-reuse-traits", "Trait creatures fill enemy pool slots 0-4 before rules/slot-reuse-plain (CRE-046)")
                .Covers("CRE-046")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 4)), 3, 8, Control.Scripted);
            for (int i = 0; i < SlotReuseTraitIds.Length; i++)
                b.Npc("t" + i, SlotReuseTraitIds[i], SlotReuseSquares[i].x, SlotReuseSquares[i].y, Control.Ai);
            return b
                .Initiative("fighter")
                .Turn("fighter", 1, Step.Assert("each pool slot carries its trait creature's traits (positive control)", ctx =>
                {
                    bool ok = true;
                    for (int i = 0; i < SlotReuseTraitIds.Length; i++)
                    {
                        CharacterController c = ctx.Get("t" + i);
                        if (!HoldsExpectedTraits(SlotReuseTraitIds[i], c))
                        {
                            ok = false;
                            ctx.Note("slot " + i + " (" + SlotReuseTraitIds[i] + ") traits: " + string.Join(",", SlotTraits(c)));
                        }
                    }
                    return ok;
                }))
                .Expect("Every trait creature spawns with its traits (the control for rules/slot-reuse-plain)", Expect.AssertsPass())
                .Build();
        }

        /// <summary>
        /// Second of the CRE-046 pair: five plain orc warriors in pool slots 0-4, AI-run for one round. Run right after
        /// rules/slot-reuse-traits in one Play session, each orc takes the slot a trait creature held in the previous
        /// encounter. Run alone (or after other jobs), its setup first spawns the trait creatures into those slots
        /// through the same spawn path, with the RNG state saved and restored, so the job starts from the same slots
        /// either way and its trace does not depend on which happened. Before the fix the orc in slot 0 kept the allip's
        /// incorporeality and Babble aura (soak seeds 25-30, docs/TESTING.md 3.5), and the others their breath weapon,
        /// stench, mouther abilities and regeneration.
        /// </summary>
        private static ScenarioDef SlotReusePlain()
        {
            ScenarioBuilder b = Rules("rules/slot-reuse-plain", "Plain orcs in slots that held trait creatures keep none of their traits (CRE-046)")
                .Covers("CRE-046")
                .MaxRounds(1)
                .Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 4)), 3, 8, Control.Scripted);
            for (int i = 0; i < SlotReuseTraitIds.Length; i++)
                b.Npc("orc" + i, "orc_warrior", SlotReuseSquares[i].x, SlotReuseSquares[i].y, Control.Ai);
            return b
                .GenerateActors(StageTraitCreaturesInPool)
                .Initiative("fighter")
                .Turn("fighter", 1, Step.Assert("no orc keeps a trait of its slot's earlier creature", ctx =>
                {
                    bool ok = true;
                    for (int i = 0; i < SlotReuseTraitIds.Length; i++)
                    {
                        List<string> left = SlotTraits(ctx.Get("orc" + i));
                        if (left.Count > 0)
                        {
                            ok = false;
                            ctx.Note("orc" + i + " (slot of " + SlotReuseTraitIds[i] + ") keeps: " + string.Join(",", left));
                        }
                    }
                    return ok;
                }))
                .Expect("No orc warrior keeps incorporeality, an aura, a breath weapon, stench, the mouther's abilities or regeneration (CRE-046)", Expect.AssertsPass())
                .Expect("No orc uses Babble (the allip's aura, MM p.10)", Expect.Count("log", e => (e.Str("text") ?? "").IndexOf("Babble", StringComparison.OrdinalIgnoreCase) >= 0, 0, 0))
                .Build();
        }

        /// <summary>
        /// GenerateActors of rules/slot-reuse-plain: unless pool slots 0-4 already hold the trait creatures (the job ran
        /// right after rules/slot-reuse-traits), spawn them there through GameManager.Harness_SpawnEnemies, the spawn
        /// path the job then reuses. The RNG state is saved and restored around it, and the trace info is the same
        /// either way, so the job's trace does not depend on it. Adds no actors.
        /// </summary>
        private static GeneratedActors StageTraitCreaturesInPool(ScenarioContext ctx)
        {
            GameManager gm = ctx.Gm;
            bool held = gm != null && gm.NPCs != null && gm.NPCs.Count >= SlotReuseTraitIds.Length;
            for (int i = 0; held && i < SlotReuseTraitIds.Length; i++)
            {
                CharacterController c = gm.NPCs[i];
                held = c != null && c.Stats != null && c.Stats.SourceNpcDefinitionId == SlotReuseTraitIds[i]
                    && HoldsExpectedTraits(SlotReuseTraitIds[i], c);
            }

            if (!held && gm != null)
            {
                UnityEngine.Random.State saved = UnityEngine.Random.state;
                try
                {
                    gm.Harness_SpawnEnemies(new List<string>(SlotReuseTraitIds), SlotReuseSquares);
                }
                finally
                {
                    UnityEngine.Random.state = saved;
                }
            }
            Debug.Log("[Scenario] rules/slot-reuse-plain: pool slots 0-4 " + (held ? "held the trait creatures of the previous job" : "were staged with the trait creatures"));

            var gen = new GeneratedActors();
            gen.Info.Set("slots", "0-4").Set("earlier", string.Join(",", SlotReuseTraitIds));
            return gen;
        }

        // ── Combat end (CORE-011, CORE-034, CORE-037, CORE-001) ─────────

        private static TraceEvent FirstCombatOver(TraceView v)
            => v.Of("phase").FirstOrDefault(e => e.Get("to") is GameManager.TurnPhase t && t == GameManager.TurnPhase.CombatOver);

        /// <summary>
        /// The last enemy still in the fight is a target dummy at 0 HP (disabled, so still in: PHB p.145); the other two
        /// are out from the start: a troll dying at -3 HP (it has regeneration, CORE-034) and an orc asleep at full HP
        /// (the Unconscious condition, CORE-037). The fighter's first hit drops the dummy below 0 and the game itself
        /// declares the victory from the attack that dropped it (CORE-011): inside the NPC attack path for an AI-run
        /// party member, through the PC menu check after the Attack button for a Ui hero.
        /// </summary>
        private static ScenarioDef CombatEndVictory(bool ui)
        {
            string key = ui ? "hero" : "fighter";
            ScenarioBuilder b = Rules(ui ? "rules/combat-end-victory-ui" : "rules/combat-end-victory-ai",
                    "The attack that drops the last enemy still in ends the fight; dying, regenerating and sleeping enemies are out (CORE-011, CORE-034, CORE-037)"
                    + (ui ? ", through the PC buttons" : ""))
                .Covers("CORE-011", "CORE-034", "CORE-037", "PHB p.145", "PC_NPC_PARITY")
                .MaxRounds(3)
                .Pc(key, ActorSource.Stats(() => Fighter(ui ? "Hero" : "Fighter", 4)), 10, 10, ui ? Control.Ui : Control.Scripted)
                .Npc("dummy", "target_dummy", 11, 10, Control.Idle)
                .Npc("troll", "troll", 16, 3, Control.Idle)
                .Npc("orc", "orc_warrior", 16, 15, Control.Idle)
                .Hp("dummy", 0)
                .Hp("troll", -3)
                .StartCondition("orc", CombatConditionType.Unconscious, -1)
                .Tweak(key, StripOffHand)
                .Initiative(key, "dummy", "troll", "orc");
            if (ui)
                b.Turn(key, 0, Step.Attack("dummy"), Step.EndTurn());
            else
                b.Turn(key, 0, Step.Attack("dummy"));

            b.Expect("The game declares the victory itself", Expect.Outcome(Outcome.Victory))
             .Expect("The fight goes on while the disabled dummy is at 0 HP (PHB p.145): no end before the fighter's first hit", v =>
                {
                    TraceEvent over = FirstCombatOver(v);
                    TraceEvent hit = v.Of("attack").FirstOrDefault(e => e.Str("attacker") == key && e.Bool("hit"));
                    if (over == null) return ExpectResult.Fail("no CombatOver");
                    if (hit == null) return ExpectResult.Fail("no hit by " + key, over.Seq);
                    return v.Before(hit.Seq, over.Seq)
                        ? ExpectResult.Pass("hit #" + hit.Seq + ", CombatOver #" + over.Seq)
                        : ExpectResult.Fail("CombatOver #" + over.Seq + " before the hit #" + hit.Seq, over.Seq);
                })
             .Expect("The victory is declared from the attack that dropped the dummy, not at a later turn boundary (CORE-011)", v =>
                {
                    TraceEvent over = FirstCombatOver(v);
                    if (over == null) return ExpectResult.Fail("no CombatOver");
                    var by = over.Get("by") as List<string>;
                    string text = by != null ? string.Join(" < ", by) : "";
                    if (text.IndexOf("NextInitiativeTurn", StringComparison.Ordinal) >= 0 || text.IndexOf("SingleNPCTurnFromInitiative", StringComparison.Ordinal) >= 0)
                        return ExpectResult.Fail("declared at the turn boundary: " + text, over.Seq);
                    if (text.IndexOf("EvaluateCombatEnd", StringComparison.Ordinal) < 0)
                        return ExpectResult.Fail("not through EvaluateCombatEnd: " + text, over.Seq);
                    // CallerFrames keeps 3 GameManager frames: HandleCombatVictoryDetected < EvaluateCombatEnd < the caller. Since
                    // batch 12 step 14 the caller is the post-attack hook on both paths (OnAttackResolved, run for the NPC
                    // melee step and the PC Attack button alike), not the end-of-turn safety net (EndActivePCTurn ->
                    // EndAttackSequence) and not the menu after the attack (ShowActionChoices).
                    string expected = "OnAttackResolved";
                    return text.IndexOf(expected, StringComparison.Ordinal) >= 0
                        ? ExpectResult.Pass(text, over.Seq)
                        : ExpectResult.Fail("by " + text + ", expected " + expected, over.Seq);
                })
             .Expect("The victory comes before the attacker's turn ends (no end-turn step or turn_end by it first)", v =>
                {
                    TraceEvent over = FirstCombatOver(v);
                    if (over == null) return ExpectResult.Fail("no CombatOver");
                    TraceEvent endStep = v.Of("step").FirstOrDefault(e => e.Str("actor") == key && e.Str("kind") == "EndTurn");
                    TraceEvent turnEnd = v.Of("turn_end").FirstOrDefault(e => e.Str("actor") == key);
                    if (endStep != null && v.Before(endStep.Seq, over.Seq))
                        return ExpectResult.Fail("end-turn step #" + endStep.Seq + " before CombatOver #" + over.Seq, over.Seq);
                    if (turnEnd != null && v.Before(turnEnd.Seq, over.Seq))
                        return ExpectResult.Fail("turn_end #" + turnEnd.Seq + " before CombatOver #" + over.Seq, over.Seq);
                    return ExpectResult.Pass("CombatOver #" + over.Seq + " inside the turn", over.Seq);
                })
             .Expect("The troll is dying, not dead, and the orc still asleep at positive HP when the fight ends (both count as out)", v =>
                {
                    JsonObj troll = v.Final("troll");
                    JsonObj orc = v.Final("orc");
                    if (troll == null || orc == null) return ExpectResult.Fail("missing final snapshot");
                    bool trollOk = troll.Get("st") is HPState ts && ts != HPState.Dead && troll.Get("hp") is int th && th < 0;
                    bool orcOk = orc.Get("hp") is int oh && oh > 0 && HasCond(orc, "Unconscious");
                    string conds = string.Join(",", (orc.Get("conds") as List<string>) ?? new List<string>());
                    return trollOk && orcOk
                        ? ExpectResult.Pass("troll " + troll.Get("hp") + "/" + troll.Get("st") + ", orc " + orc.Get("hp") + " " + conds)
                        : ExpectResult.Fail("troll " + troll.Get("hp") + "/" + troll.Get("st") + ", orc " + orc.Get("hp") + " conds " + conds);
                });
            if (ui)
                b.Expect("The hero's turns are Ui turns", Expect.Controller(key, "ui"));
            return b.Build();
        }

        /// <summary>
        /// Defeat counts the whole party team (CORE-037): the hero at 1 HP and a Player-team goblin ally at 0 HP
        /// (disabled, still in: PHB p.145), both idle, against a Scripted orc berserker next to the hero and two squares
        /// from the goblin. The orc's turns are typed steps (TST-047, TST-041), so the check does not depend on the AI's
        /// target or maneuver choice: in round 1 it attacks the hero, which drops while the disabled goblin is still in,
        /// so the fight goes on; from round 2 on it takes a 5-foot step to the goblin (no AoO, PHB p.144) and attacks it,
        /// and the defeat comes when the goblin drops, with the defeat screen (CORE-001), whose combat log line the trace
        /// shows. Every d20 of the fight is the orc's attack roll (the idle hero and goblin roll none; a dying creature's
        /// stabilization is a d%), forced to 19, so no attack misses and every seed ends in round 2; the seed still varies
        /// the damage. The goblin stands out of the orc's reach in round 1, so the orc's Cleave (PHB p.92) has no second
        /// target when the hero drops.
        /// </summary>
        private static ScenarioDef CombatEndDefeatAlly()
        {
            return Rules("rules/combat-end-defeat-ally", "Defeat waits until every party-team member is out, a disabled ally included, then opens the defeat screen (CORE-037, CORE-001)")
                .Covers("CORE-037", "CORE-001", "CORE-011", "PHB p.145", "PC_NPC_PARITY")
                .MaxRounds(4)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 1)), 10, 10, Control.Idle)
                .Npc("ally", "goblin", 13, 10, Control.Idle, CharacterTeam.Player)
                .Npc("orc", "orc_berserker", 11, 10, Control.Scripted)
                .Hp("hero", 1)
                .Hp("ally", 0)
                .Initiative("orc", "hero", "ally")
                .Force(20, 19, null, -1)
                .Turn("orc", 1, Step.Attack("hero"))
                .Turn("orc", 0, Step.FiveFootStep(12, 10), Step.Attack("ally"))
                .Expect("The game declares the defeat itself", Expect.Outcome(Outcome.Defeat))
                .Expect("The orc's turns are scripted turns", Expect.Controller("orc", "scripted"))
                .Expect("Round 1: the orc attacks the hero", Expect.StepStatus("orc", 1, "Attack", 0, "done"))
                // The round 2 attack ends the fight inside it, so the trace closes before that step's own event.
                .Expect("The orc hits the hero in round 1 and the goblin in round 2, with no attack of opportunity", v =>
                {
                    List<TraceEvent> attacks = v.Of("attack").ToList();
                    string seen = string.Join(", ", attacks.Select(e => e.Str("attacker") + ">" + e.Str("target") + " r" + e.Round + (e.Bool("hit") ? " hit" : " miss") + (e.Bool("aoo") ? " aoo" : "")));
                    bool ok = attacks.Count == 2
                        && attacks[0].Str("attacker") == "orc" && attacks[0].Str("target") == "hero" && attacks[0].Round == 1 && attacks[0].Bool("hit")
                        && attacks[1].Str("attacker") == "orc" && attacks[1].Str("target") == "ally" && attacks[1].Round == 2 && attacks[1].Bool("hit")
                        && !attacks.Any(e => e.Bool("aoo"));
                    return ok ? ExpectResult.Pass(seen) : ExpectResult.Fail(seen.Length > 0 ? seen : "no attack");
                })
                .Expect("Both party-team members are out when the fight ends", v =>
                {
                    if (v.Outcome != Outcome.Defeat) return ExpectResult.Inconclusive("no defeat");
                    bool hero = ScenarioChecks.IsDownSnapshot(v.Final("hero"));
                    bool ally = ScenarioChecks.IsDownSnapshot(v.Final("ally"));
                    return hero && ally ? ExpectResult.Pass("hero and ally down") : ExpectResult.Fail("hero down " + hero + ", ally down " + ally);
                })
                .Expect("The hero down first does not end the fight: a turn starts with the hero down and the disabled ally still in", v =>
                {
                    if (v.Outcome != Outcome.Defeat) return ExpectResult.Inconclusive("no defeat");
                    foreach (TraceEvent ts in v.Of("turn_start"))
                    {
                        if (!(ts.Get("snap") is List<JsonObj> snaps)) continue;
                        JsonObj hero = snaps.FirstOrDefault(o => o.Get("k") as string == "hero");
                        JsonObj ally = snaps.FirstOrDefault(o => o.Get("k") as string == "ally");
                        if (hero == null || ally == null) continue;
                        if (ScenarioChecks.IsDownSnapshot(hero) && !ScenarioChecks.IsDownSnapshot(ally))
                            return ExpectResult.Pass("turn #" + ts.Seq + " (" + ts.Str("actor") + ") starts with the hero down and the ally in", ts.Seq);
                    }
                    return ExpectResult.Fail("no turn started with the hero down and the ally in");
                })
                .Expect("The defeat screen opened (its combat log line, CORE-001)", v =>
                {
                    if (v.Outcome != Outcome.Defeat) return ExpectResult.Inconclusive("no defeat");
                    return v.Log("DEFEAT! Every hero is dead, dying or unconscious").Count > 0
                        ? ExpectResult.Pass("defeat line logged")
                        : ExpectResult.Fail("no defeat log line");
                })
                .Build();
        }

        /// <summary>The victory rolled this fight's treasure at <paramref name="el"/> (the harness clears the last result between jobs).</summary>
        private static Func<TraceView, ExpectResult> TreasureRolledAt(int el)
        {
            return v =>
            {
                GameManager gm = GameManager.Instance;
                if (gm == null) return ExpectResult.Inconclusive("no GameManager");
                if (gm.LastGeneratedTreasure == null) return ExpectResult.Fail("no treasure was rolled");
                string detail = "EL " + gm.LastGeneratedTreasure.EncounterLevel;
                return gm.LastGeneratedTreasure.EncounterLevel == el ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
            };
        }

        /// <summary>
        /// A petrified creature is considered unconscious (PHB glossary p.311, DMG condition summary p.301), so it is out
        /// of the fight at full HP (owner definition 2026-10-07). A hero and an orc, both idle; one of them starts
        /// petrified (the condition the cockatrice, the basilisk and medusa gazes and Flesh to Stone apply). The game
        /// ends the fight at the first check, before anyone attacks: victory when the orc is the petrified one, defeat
        /// with the defeat screen (CORE-001) when the hero is.
        /// </summary>
        private static ScenarioDef CombatEndPetrified(bool partyPetrified)
        {
            string stone = partyPetrified ? "hero" : "orc";
            ScenarioBuilder b = Rules(partyPetrified ? "rules/combat-end-petrified-defeat" : "rules/combat-end-petrified-victory",
                    "A side turned to stone is out of the fight: petrified counts as unconscious (PHB p.311, DMG p.301; CORE-037)")
                .Covers("CORE-037", "CORE-011", "PHB p.311", "DMG p.301", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 4)), 10, 10, Control.Idle)
                .Npc("orc", "orc_warrior", 14, 10, Control.Idle)
                .StartCondition(stone, CombatConditionType.Petrified, -1)
                .Initiative("hero", "orc")
                .Expect("The game declares the " + (partyPetrified ? "defeat" : "victory") + " itself",
                    Expect.Outcome(partyPetrified ? Outcome.Defeat : Outcome.Victory))
                .Expect("Nobody attacks: the fight ends at the first check", Expect.None("attack", null))
                .Expect("The " + stone + " is petrified, alive and at full HP when the fight ends", v =>
                {
                    JsonObj s = v.Final(stone);
                    if (s == null) return ExpectResult.Fail("no final snapshot");
                    bool ok = HasCond(s, "Petrified") && s.Get("hp") is int hp && hp > 0 && !(s.Get("st") is HPState st && st == HPState.Dead);
                    return ok ? ExpectResult.Pass(stone + " " + s.Get("hp") + "/" + s.Get("st") + " petrified")
                              : ExpectResult.Fail(stone + " " + s.Get("hp") + "/" + s.Get("st") + " conds " + string.Join(",", (s.Get("conds") as List<string>) ?? new List<string>()));
                });
            if (!partyPetrified)
                b.Expect("The petrified orc (CR 1/2) counts for the treasure: one roll at EL 1 (DMG p.49, p.51; ENC-042)", TreasureRolledAt(1));
            if (partyPetrified)
                b.Expect("The defeat screen opened (its combat log line, CORE-001)", v =>
                    v.Log("DEFEAT! Every hero is dead, dying or unconscious").Count > 0
                        ? ExpectResult.Pass("defeat line logged")
                        : ExpectResult.Fail("no defeat log line"));
            return b.Build();
        }

        /// <summary>
        /// Both sides out at once (owner interpretation 2026-10-11, CORE-038): a hero and an orc, both idle, both dying from
        /// the start, so the first combat-end check finds both sides out. The game first rolls the hero's stabilization
        /// checks (PHB p.145: 10% on d% to become stable, else 1 hit point lost; dead at -10), as the fight would play out
        /// with nobody standing, and the party wins if the hero survives. Victory: the hero at -2 rolls a forced 5 and is
        /// stable. Defeat: the hero at -8 fails every roll (a forced 50) and dies at -10, with the defeat screen
        /// (CORE-001).
        /// </summary>
        private static ScenarioDef CombatEndTie(bool heroSurvives)
        {
            int startHp = heroSurvives ? -2 : -8;
            ScenarioBuilder b = Rules(heroSurvives ? "rules/combat-end-tie-victory" : "rules/combat-end-tie-defeat",
                    "Both sides out at once: the dying PCs roll to stabilize first and the party wins if one survives (PHB p.145; CORE-038, owner 2026-10-11)")
                .Covers("CORE-038", "CHR-011", "PHB p.145", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 4)), 10, 10, Control.Idle)
                .Npc("orc", "orc_warrior", 12, 10, Control.Idle)
                .Hp("hero", startHp)
                .Hp("orc", -3)
                .Force(100, heroSurvives ? 5 : 50, CharacterController.StabilizationCheckContext, -1)
                .Initiative("hero", "orc")
                .Expect("The game declares the " + (heroSurvives ? "victory" : "defeat") + " itself",
                    Expect.Outcome(heroSurvives ? Outcome.Victory : Outcome.Defeat))
                .Expect("Nobody attacks: the fight ends at the first check", Expect.None("attack", null))
                .Expect("The game logs that both sides are down and rolls the hero's stabilization on d% (PHB p.145)", v =>
                {
                    bool tie = v.Log("Both sides are down at once").Count > 0;
                    int rolls = v.Log("Hero stabilization check: d%").Count;
                    int expected = heroSurvives ? 1 : 2;
                    return tie && rolls == expected
                        ? ExpectResult.Pass("tie line and " + rolls + " d% roll(s)")
                        : ExpectResult.Fail("tie line " + tie + ", d% rolls " + rolls + " (expected " + expected + ")");
                })
                .Expect(heroSurvives ? "The hero is stable at -2, not dead" : "The hero failed both rolls and is dead at -10", v =>
                {
                    JsonObj hero = v.Final("hero");
                    if (hero == null) return ExpectResult.Fail("no final snapshot");
                    bool ok = heroSurvives
                        ? hero.Get("st") is HPState st && st == HPState.Stable && hero.Get("hp") is int hp && hp == -2
                        : hero.Get("st") is HPState dst && dst == HPState.Dead && hero.Get("hp") is int dhp && dhp == -10;
                    return ok ? ExpectResult.Pass("hero " + hero.Get("hp") + "/" + hero.Get("st"))
                              : ExpectResult.Fail("hero " + hero.Get("hp") + "/" + hero.Get("st"));
                });
            if (!heroSurvives)
                b.Expect("The defeat screen opened (its combat log line, CORE-001)", v =>
                    v.Log("DEFEAT! Every hero is dead, dying or unconscious").Count > 0
                        ? ExpectResult.Pass("defeat line logged")
                        : ExpectResult.Fail("no defeat log line"));
            return b.Build();
        }

        /// <summary>
        /// CHR-004 (DMG p.36-38, Table 2-6): each character's XP is looked up at its own level and the sum divided by the
        /// party size. A 3rd- and a 5th-level fighter (Scripted, the NPC turn path) each drop a foe left at 1 hp (every
        /// d20 forced to 19): a bugbear (CR 2) and an orc warrior (CR 1/2, DMG p.37: half the CR 1 award). The 3rd-level
        /// fighter earns (600 + 150) / 2 = 375 XP and the 5th-level one (500 + 150) / 2 = 325 XP; the old table keyed
        /// by CR minus the party's average level gave both (150 + 50) / 2 = 100.
        /// </summary>
        private static ScenarioDef XPAwardByCharacterLevel()
        {
            return Rules("rules/xp-award-by-level", "Combat XP is looked up at each character's own level and split by party size (DMG p.36-38, Table 2-6; CHR-004)")
                .Covers("CHR-004", "DMG p.37", "DMG p.38")
                .MaxRounds(1)
                .Pc("high", ActorSource.Stats(() => Fighter("High", 5)), 10, 10, Control.Scripted)
                .Pc("low", ActorSource.Stats(() => Fighter("Low", 3)), 10, 12, Control.Scripted)
                .Npc("bugbear", "bugbear", 11, 10, Control.Idle)
                .Npc("orc", "orc_warrior", 11, 12, Control.Idle)
                .Tweak("bugbear", c => c.Stats.CurrentHP = 1)
                .Tweak("orc", c => c.Stats.CurrentHP = 1)
                .Force(20, 19, null, -1)
                .Initiative("high", "low", "bugbear", "orc")
                .Turn("high", 1, Step.Attack("bugbear"), Step.EndTurn())
                .Turn("low", 1, Step.Attack("orc"), Step.EndTurn())
                .Expect("The game declares the victory itself", Expect.Outcome(Outcome.Victory))
                .Expect("Both foes count for the encounter's XP", v =>
                {
                    GameManager gm = GameManager.Instance;
                    if (gm == null) return ExpectResult.Inconclusive("no GameManager");
                    List<CharacterController> defeated = gm.GetDefeatedEnemiesForXP();
                    return defeated.Count == 2
                        ? ExpectResult.Pass("XP list: " + string.Join(", ", defeated.Select(d => d.Stats.CharacterName + " CR " + d.Stats.ChallengeRating)))
                        : ExpectResult.Fail("XP list has " + defeated.Count + " creatures");
                })
                .Expect("Each fighter's award is looked up at its own level: 3rd 375 XP, 5th 325 XP (DMG p.37-38)", v =>
                {
                    GameManager gm = GameManager.Instance;
                    if (gm == null) return ExpectResult.Inconclusive("no GameManager");
                    List<CharacterController> party = gm.GetPartyForXP();
                    ExperienceCalculator.CombatXPResult r = ExperienceCalculator.PreviewXPForCombat(party, gm.GetDefeatedEnemiesForXP());
                    int Award(string name)
                    {
                        CharacterController c = party.FirstOrDefault(p => p.Stats.CharacterName == name);
                        return c != null && r.CharacterXPAward.TryGetValue(c, out int xp) ? xp : -1;
                    }
                    int low = Award("Low"), high = Award("High");
                    string detail = "party " + r.PartySize + ", Low " + low + ", High " + high;
                    return r.PartySize == 2 && low == 375 && high == 325 ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                })
                .Build();
        }

        /// <summary>
        /// DMG p.37: no XP for creatures an enemy summons, since the summoner's CR covers them (CHR-004 review). Through
        /// the game's own summon spawn (GameManager.SpawnSummonedCreature, the path PC and NPC Summon Monster share) the
        /// orc gets a fiendish raven on its side, which is then killed; the fighter (Scripted, the NPC turn path) drops
        /// the orc (left at 1 hp, every d20 forced to 19). The victory snapshot sees both on the hostile side out of the
        /// fight, and only the orc may count for XP.
        /// </summary>
        private static ScenarioDef XPNoEnemySummons()
        {
            return Rules("rules/xp-no-enemy-summons", "A creature an enemy summoned earns no XP (DMG p.37)")
                .Covers("CHR-004", "DMG p.37", "PHB p.287", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 3)), 10, 10, Control.Scripted)
                .Npc("orc", "orc_warrior", 11, 10, Control.Idle)
                .Tweak("orc", c => c.Stats.CurrentHP = 1)
                .Force(20, 19, null, -1)
                .Initiative("hero", "orc")
                .Turn("hero", 1,
                    Step.Assert("The orc's summon joins the hostile side, marked as summoned, and is killed", ctx =>
                    {
                        CharacterStats wizard = new CharacterStats("Scenario Wizard", 1, "Wizard", 10, 10, 10, 10, 10, 10, 0, 0, 0, 6, 1, 0, 6, 1, 8);
                        SummonMonsterOption option = SummonMonsterLists.GetFilteredOptionsForListLevel(1, wizard, false)
                            .FirstOrDefault(o => o.DisplayName == "Raven");
                        if (option == null) { ctx.Note("xp-no-enemy-summons: no Raven option"); return false; }
                        CharacterController summon = ctx.Gm.Harness_SpawnSummonedCreature(ctx.Get("orc"), new Vector2Int(13, 13), option);
                        if (summon == null || summon.Stats == null) { ctx.Note("xp-no-enemy-summons: no summon spawned"); return false; }
                        summon.Stats.CurrentHP = -10;
                        bool ok = summon.Team == CharacterTeam.Enemy && summon.WasSummoned
                            && CombatEndRules.IsActiveCombatant(summon) && CombatEndRules.IsOutOfFight(summon);
                        ctx.Note("xp-no-enemy-summons summon=" + summon.Stats.CharacterName + " team=" + summon.Team
                                 + " wasSummoned=" + summon.WasSummoned + " outOfFight=" + CombatEndRules.IsOutOfFight(summon));
                        return ok;
                    }),
                    Step.Attack("orc"), Step.EndTurn())
                .Expect("The game declares the victory itself", Expect.Outcome(Outcome.Victory))
                .Expect("The summon setup ran", Expect.AssertsPass())
                .Expect("Only the orc counts for XP, not the creature it summoned (DMG p.37)", v =>
                {
                    GameManager gm = GameManager.Instance;
                    if (gm == null) return ExpectResult.Inconclusive("no GameManager");
                    List<CharacterController> defeated = gm.GetDefeatedEnemiesForXP();
                    string detail = "XP list: " + string.Join(", ", defeated.Select(d => d.Stats.CharacterName + (d.WasSummoned ? " (summoned)" : "")));
                    return defeated.Count == 1 && !defeated[0].WasSummoned ? ExpectResult.Pass(detail) : ExpectResult.Fail(detail);
                })
                .Build();
        }

        /// <summary>
        /// A hostile creature charmed by the party counts as out of the hostile side (owner interpretation 2026-10-11,
        /// CORE-038). The Quick Start wizard (Ui, Charm Person prepared in place of Enlarge Person) charms the only orc,
        /// whose Will save is forced to a natural 1 (PHB p.209: a humanoid, Will negates). The game declares the victory
        /// with the orc at full HP and charmed; no one attacks.
        /// </summary>
        private static ScenarioDef CombatEndCharmedVictory()
        {
            return Rules("rules/combat-end-charmed-victory", "A foe charmed by the party is out of the hostile side: charming the last foe wins the fight (PHB p.209; CORE-038, owner 2026-10-11)")
                .Covers("CORE-038", "PHB p.209", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("wizard", ActorSource.QuickStart("Wizard"), 6, 10, Control.Ui)
                .Npc("orc", "orc_warrior", 10, 10, Control.Idle)
                .Tweak("wizard", c =>
                {
                    SpellcastingComponent sc = c.Spellcasting;
                    if (sc == null || sc.SpellSlots == null)
                        return;
                    foreach (SpellSlot slot in sc.SpellSlots)
                        if (slot != null && slot.PreparedSpell != null && slot.PreparedSpell.SpellId == DND35e.Identifiers.SpellNames.ENLARGE_PERSON)
                        {
                            slot.PreparedSpell = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.CHARM_PERSON).Clone();
                            break;
                        }
                })
                .Force(20, 1, SpellCaster.SavingThrowContext)
                .Initiative("wizard", "orc")
                .Turn("wizard", 1, Step.Cast(DND35e.Identifiers.SpellNames.CHARM_PERSON, "orc"), Step.EndTurn())
                .Expect("The wizard casts Charm Person and the orc's Will save fails (the step itself is dropped when the fight ends inside it)", v =>
                    v.Log("casts Charm Person!").Count > 0 && v.Log("is charmed by").Count > 0
                        ? ExpectResult.Pass("cast and charm logged")
                        : ExpectResult.Fail("no Charm Person cast or charm line logged"))
                .Expect("The game declares the victory itself", Expect.Outcome(Outcome.Victory))
                .Expect("Nobody attacks", Expect.None("attack", null))
                .Expect("The charmed orc counts for the encounter's XP: the party overcame it (DMG p.36-37; CORE-038)", v =>
                {
                    GameManager gm = GameManager.Instance;
                    if (gm == null) return ExpectResult.Inconclusive("no GameManager");
                    List<CharacterController> defeated = gm.GetDefeatedEnemiesForXP();
                    bool ok = defeated.Count == 1 && defeated[0] != null && defeated[0].Team == CharacterTeam.Enemy && !defeated[0].IsDead;
                    return ok ? ExpectResult.Pass("XP list: " + defeated[0].Stats.CharacterName)
                              : ExpectResult.Fail("XP list has " + defeated.Count + " creatures");
                })
                .Expect("The charmed orc (CR 1/2) counts for the treasure too: one roll at EL 1 (DMG p.49, p.51; ENC-042)", TreasureRolledAt(1))
                .Expect("The orc ends the fight charmed, alive and at full HP", v =>
                {
                    JsonObj orc = v.Final("orc");
                    if (orc == null) return ExpectResult.Fail("no final snapshot");
                    bool ok = HasCond(orc, "Charmed") && orc.Get("hp") is int hp && hp > 0
                        && !(orc.Get("st") is HPState st && st != HPState.Healthy);
                    return ok ? ExpectResult.Pass("orc " + orc.Get("hp") + "/" + orc.Get("st") + " charmed")
                              : ExpectResult.Fail("orc " + orc.Get("hp") + "/" + orc.Get("st") + " conds " + string.Join(",", (orc.Get("conds") as List<string>) ?? new List<string>()));
                })
                .Build();
        }

        /// <summary>
        /// The same predicate for the party side (delegated RAW reading 2026-10-14, CORE-038; PCs and NPCs follow
        /// identical rules, owner 2026-10-07): a hero charmed by the hostile side is out of the party side. The enchanter
        /// (Scripted, the NPC turn path) casts Charm Person on the only hero, whose Will save is forced to a natural 1
        /// (PHB p.209). The game declares the defeat with the hero at full HP and charmed; no one attacks.
        /// </summary>
        private static ScenarioDef CombatEndCharmedDefeat()
        {
            return Rules("rules/combat-end-charmed-defeat", "A hero charmed by the hostile side is out of the party side: charming the last hero loses the fight (PHB p.209; CORE-038, delegated RAW reading 2026-10-14)")
                .Covers("CORE-038", "PHB p.209", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 4)), 8, 10, Control.Idle)
                .Npc("enchanter", "evil_enchanter_test", 11, 10, Control.Scripted)
                .Force(20, 1, SpellCaster.SavingThrowContext)
                .Initiative("enchanter", "hero")
                .Turn("enchanter", 1, Step.Cast(DND35e.Identifiers.SpellNames.CHARM_PERSON, "hero"), Step.EndTurn())
                .Expect("The enchanter casts Charm Person and the hero's Will save fails", v =>
                    v.Log("is charmed by").Count > 0
                        ? ExpectResult.Pass("charm logged")
                        : ExpectResult.Fail("no charm line logged"))
                .Expect("The game declares the defeat itself", Expect.Outcome(Outcome.Defeat))
                .Expect("Nobody attacks", Expect.None("attack", null))
                .Expect("The defeat screen opened (its combat log line, CORE-001)", v =>
                    v.Log("DEFEAT! Every hero is dead, dying or unconscious").Count > 0
                        ? ExpectResult.Pass("defeat line logged")
                        : ExpectResult.Fail("no defeat log line"))
                .Expect("The hero ends the fight charmed, alive and at full HP", v =>
                {
                    JsonObj hero = v.Final("hero");
                    if (hero == null) return ExpectResult.Fail("no final snapshot");
                    bool ok = HasCond(hero, "Charmed") && hero.Get("hp") is int hp && hp > 0
                        && !(hero.Get("st") is HPState st && st != HPState.Healthy);
                    return ok ? ExpectResult.Pass("hero " + hero.Get("hp") + "/" + hero.Get("st") + " charmed")
                              : ExpectResult.Fail("hero " + hero.Get("hp") + "/" + hero.Get("st") + " conds " + string.Join(",", (hero.Get("conds") as List<string>) ?? new List<string>()));
                })
                .Build();
        }

        /// <summary>
        /// Tie variant (CORE-038): the orc charms the hero and drops in the same moment (the step applies both, as the game
        /// would if the charm landed as the orc fell), so both sides are out at once: the hero is out of the party side
        /// (charmed by the hostile side, delegated RAW reading 2026-10-14) and the other PC is dying. The dying ally rolls
        /// its stabilization checks (PHB p.145; every d% forced to 50, so it dies at -10). The charmed hero is alive, so a
        /// PC survives and the party wins the tie (decided 2-1 on 2026-10-14: a charmed PC is alive and counts as the
        /// surviving PC; the tie rule itself is unchanged).
        /// </summary>
        private static ScenarioDef CombatEndTieCharmedSurvivor()
        {
            return Rules("rules/combat-end-tie-charmed-survivor", "Both sides out at once with the last standing hero charmed: the charmed hero is alive and wins the tie (PHB p.145; CORE-038)")
                .Covers("CORE-038", "PHB p.145", "PHB p.209", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 4)), 10, 10, Control.Scripted)
                .Pc("ally", ActorSource.Stats(() => Fighter("Ally", 4)), 10, 12, Control.Idle)
                .Npc("orc", "orc_warrior", 12, 10, Control.Idle)
                .Hp("ally", -8)
                .Force(100, 50, CharacterController.StabilizationCheckContext, -1)
                .Initiative("hero", "ally", "orc")
                .Turn("hero", 1,
                    Step.Assert("The orc charms the hero and drops at once", ctx =>
                    {
                        CharacterController hero = ctx.Get("hero");
                        CharacterController orc = ctx.Get("orc");
                        var charm = new CharmedConditionData
                        {
                            Caster = orc, CasterName = orc.Stats.CharacterName, RemainingRounds = 10,
                            SourceSpellId = DND35e.Identifiers.SpellNames.CHARM_PERSON, SourceEffectName = "Charm Person"
                        };
                        ctx.Gm.ApplyCondition(hero, CombatConditionType.Charmed, 10, source: orc, data: charm,
                            sourceNameOverride: "Charm Person", sourceCategory: "Spell", sourceId: DND35e.Identifiers.SpellNames.CHARM_PERSON);
                        orc.Stats.CurrentHP = -3;
                        return ctx.Gm.HasCondition(hero, CombatConditionType.Charmed);
                    }),
                    Step.EndTurn())
                .Expect("The charm setup ran", Expect.AssertsPass())
                .Expect("The game declares the victory itself", Expect.Outcome(Outcome.Victory))
                .Expect("The game logs that both sides are down and rolls the dying ally's stabilization on d% (PHB p.145)", v =>
                {
                    bool tie = v.Log("Both sides are down at once").Count > 0;
                    int rolls = v.Log("Ally stabilization check: d%").Count;
                    return tie && rolls == 2
                        ? ExpectResult.Pass("tie line and " + rolls + " d% rolls")
                        : ExpectResult.Fail("tie line " + tie + ", d% rolls " + rolls + " (expected 2)");
                })
                .Expect("The ally died at -10 and the charmed hero is alive", v =>
                {
                    JsonObj hero = v.Final("hero");
                    JsonObj ally = v.Final("ally");
                    if (hero == null || ally == null) return ExpectResult.Fail("no final snapshot");
                    bool ok = ally.Get("st") is HPState ast && ast == HPState.Dead
                        && HasCond(hero, "Charmed") && hero.Get("hp") is int hp && hp > 0;
                    return ok ? ExpectResult.Pass("ally " + ally.Get("hp") + "/" + ally.Get("st") + ", hero " + hero.Get("hp") + " charmed")
                              : ExpectResult.Fail("ally " + ally.Get("hp") + "/" + ally.Get("st") + ", hero " + hero.Get("hp") + "/" + hero.Get("st"));
                })
                .Build();
        }

        /// <summary>
        /// CORE-038 review (2026-10-14), rewritten in gameplay loop step 28 (R13): a hostile Dominate Person, which the game
        /// stores as a Command Undead effect on the PC (`CharacterController.ActiveCommandUndeadEffect`), lasts 1 day per level
        /// (PHB p.224), but once the fight is over nobody commands him: the aftermath cuts the link to the orc, and the spell
        /// runs on. Otherwise the next fight would count the healthy PC out of the party side
        /// (`CombatEndRules.IsControlledByTeam`), whoever stands in the orc's place. The full rest, a stand-in (CORE-015),
        /// still ends the spell itself. The hero's step dominates the hero for the orc, runs the aftermath and then the rest and
        /// drops the orc, all in one step so that no combat-end check runs in between.
        /// </summary>
        private static ScenarioDef CombatEndDominationClearedByRest()
        {
            return Rules("rules/combat-end-domination-cleared-by-rest", "Nobody commands a dominated PC once the fight is over, so the spell cannot hold him out of the party side in the next one (PHB p.224; CORE-038)")
                .Covers("CORE-038", "CORE-015", "PHB p.224", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 4)), 10, 10, Control.Scripted)
                .Npc("orc", "orc_warrior", 12, 10, Control.Idle)
                .Initiative("hero", "orc")
                .Turn("hero", 1,
                    Step.Assert("The orc dominates the hero (party side out), the aftermath cuts the link, the rest ends the spell, then the orc drops", ctx =>
                    {
                        CharacterController hero = ctx.Get("hero");
                        CharacterController orc = ctx.Get("orc");
                        var domination = new CommandUndeadEffectData { IsActive = true, DurationRemainingRounds = 100, CasterLevel = 9 };
                        domination.SetCaster(orc);
                        domination.SetControlledUndead(hero);
                        hero.ApplyCommandUndeadEffect(domination);
                        bool controlledBefore = CombatEndRules.IsControlledByTeam(hero, CharacterTeam.Enemy, null);
                        ctx.Gm.Harness_RunAftermath();
                        bool controlledAfter = CombatEndRules.IsControlledByTeam(hero, CharacterTeam.Enemy, null);
                        bool runsOn = hero.ActiveCommandUndeadEffect == domination && domination.IsActive && domination.DurationRemainingRounds == 100;
                        bool free = ControlWardRules.ActiveController(hero) == null && !CharmRules.RefusesToHarm(hero, orc) && orc.CommandedUndeadList.Count == 0;
                        ctx.Gm.Harness_RestorePartyAfterCombat();
                        bool cleared = hero.ActiveCommandUndeadEffect == null;
                        orc.Stats.CurrentHP = -3;
                        return controlledBefore && !controlledAfter && runsOn && free && cleared;
                    }),
                    Step.EndTurn())
                .Expect("The domination held the hero for the hostile side; after the fight it runs on and nobody commands him", Expect.AssertsPass())
                .Expect("The game declares the victory itself", Expect.Outcome(Outcome.Victory))
                .Build();
        }

        // ── Encounter spawning (ENC-001) ────────────────────────────────

        /// <summary>The five squares the default layout gives the first five creatures without a preset square.</summary>
        private static readonly Vector2Int[] DefaultFormationSquares =
        {
            new Vector2Int(16, 6), new Vector2Int(14, 10), new Vector2Int(16, 14), new Vector2Int(13, 8), new Vector2Int(13, 12)
        };

        /// <summary>Four idle level-8 fighters on the left edge: they hold squares the spawn must avoid and outlast two rounds.</summary>
        private static ScenarioBuilder IdleGuards(ScenarioBuilder b)
            => b.Pc("guard1", ActorSource.Stats(() => Fighter("Guard A", 8)), 3, 7, Control.Idle)
                .Pc("guard2", ActorSource.Stats(() => Fighter("Guard B", 8)), 3, 9, Control.Idle)
                .Pc("guard3", ActorSource.Stats(() => Fighter("Guard C", 8)), 3, 11, Control.Idle)
                .Pc("guard4", ActorSource.Stats(() => Fighter("Guard D", 8)), 3, 13, Control.Idle);

        /// <summary>
        /// Twenty goblins placed by the game's own layout (GameManager.SetupEnemyEncounter through
        /// EncounterSpawnPlacement), as a random or DMG encounter spawns them. Before ENC-001 was fixed the sixth and later
        /// goblins spawned at (15 + i, 10), off the 20x20 grid, and could not move, and the 16th to 20th were dropped
        /// (15 pool slots). Now the pool grows to 20, the first five keep the old five squares, the rest spread out from
        /// the enemy side's middle, and every goblin takes its turns.
        /// </summary>
        private static ScenarioDef LargeEncounterGoblins()
        {
            ScenarioBuilder b = IdleGuards(Rules("rules/large-encounter-goblins",
                    "Twenty goblins all spawn on free squares of the grid and all act (ENC-001)")
                .Covers("ENC-001", "PHB p.149")
                .MaxRounds(2));
            var keys = new List<string>();
            for (int i = 1; i <= 20; i++)
            {
                string key = "g" + i;
                keys.Add(key);
                b.NpcPlacedByGame(key, "goblin");
            }
            AddSpawnExpectations(b, keys);
            b.Expect("The first five goblins take the default layout's five squares", v =>
                {
                    for (int i = 0; i < DefaultFormationSquares.Length; i++)
                    {
                        Vector2Int? p = ActorPos(v, keys[i]);
                        if (p != DefaultFormationSquares[i])
                            return ExpectResult.Fail(keys[i] + " at " + p + ", expected " + DefaultFormationSquares[i]);
                    }
                    return ExpectResult.Pass("g1-g5 on the five default squares");
                });
            return b.Build();
        }

        /// <summary>
        /// Seventeen creatures of three sizes placed by the game's layout: a goblin, a Huge giant constrictor snake (3x3,
        /// PHB p.149 Table 8-4), three Large ogres (2x2), ten goblins, an ogre and a second snake. The snake takes the
        /// second default square (14,10) and covers (14-16, 10-12), so the third ogre's default square (13,12), whose
        /// 2x2 footprint would overlap it, gives way to the nearest square that fits. Every footprint must lie on the
        /// grid on squares no other creature holds, and every creature must act.
        /// </summary>
        private static ScenarioDef LargeEncounterSizes()
        {
            ScenarioBuilder b = IdleGuards(Rules("rules/large-encounter-sizes",
                    "Seventeen Medium, Large and Huge creatures spawn with whole footprints on free squares and all act (ENC-001)")
                .Covers("ENC-001", "PHB p.149")
                .MaxRounds(2));
            var spawn = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("g1", "goblin"),
                new KeyValuePair<string, string>("snake1", "giant_constrictor_snake"),
                new KeyValuePair<string, string>("ogre1", "ogre"),
                new KeyValuePair<string, string>("ogre2", "ogre"),
                new KeyValuePair<string, string>("ogre3", "ogre"),
            };
            for (int i = 2; i <= 11; i++)
                spawn.Add(new KeyValuePair<string, string>("g" + i, "goblin"));
            spawn.Add(new KeyValuePair<string, string>("ogre4", "ogre"));
            spawn.Add(new KeyValuePair<string, string>("snake2", "giant_constrictor_snake"));

            var keys = new List<string>();
            foreach (KeyValuePair<string, string> kv in spawn)
            {
                keys.Add(kv.Key);
                b.NpcPlacedByGame(kv.Key, kv.Value);
            }
            AddSpawnExpectations(b, keys);
            b.Expect("The snake keeps the default square (14,10); the third ogre gives way from (13,12), which its footprint would share with the snake", v =>
                {
                    Vector2Int? snake = ActorPos(v, "snake1");
                    Vector2Int? ogre3 = ActorPos(v, "ogre3");
                    if (snake != new Vector2Int(14, 10))
                        return ExpectResult.Fail("snake1 at " + snake);
                    return ogre3.HasValue && ogre3 != new Vector2Int(13, 12)
                        ? ExpectResult.Pass("snake1 at (14,10), ogre3 at " + ogre3)
                        : ExpectResult.Fail("ogre3 at " + ogre3);
                });
            return b.Build();
        }

        /// <summary>
        /// The checks both large-encounter scenarios share: every creature spawned (its actor event exists), its whole
        /// footprint is on the 20x20 grid, no two actors' footprints share a square, every creature takes an AI turn in
        /// round 1, and every creature acts (moves, attacks, makes a maneuver or casts) within the two rounds.
        /// </summary>
        private static void AddSpawnExpectations(ScenarioBuilder b, List<string> keys)
        {
            b.Expect("All " + keys.Count + " creatures spawn (none dropped)", v =>
                {
                    List<string> missing = keys.Where(k => !v.Of("actor").Any(e => e.Str("key") == k)).ToList();
                    return missing.Count == 0
                        ? ExpectResult.Pass(keys.Count + " actor events")
                        : ExpectResult.Fail("missing " + string.Join(",", missing));
                })
             .Expect("Every footprint lies on the grid, and no two actors share a square", v =>
                {
                    var owner = new Dictionary<Vector2Int, string>();
                    foreach (TraceEvent a in v.Of("actor"))
                    {
                        string key = a.Str("key");
                        if (!(a.Get("pos") is Vector2Int p))
                            return ExpectResult.Fail(key + " has no position", a.Seq);
                        int w = FootprintWidth(a.Get("size"));
                        for (int dx = 0; dx < w; dx++)
                        {
                            for (int dy = 0; dy < w; dy++)
                            {
                                var sq = new Vector2Int(p.x + dx, p.y + dy);
                                if (sq.x < 0 || sq.y < 0 || sq.x >= ScenarioLimits.GridWidth || sq.y >= ScenarioLimits.GridHeight)
                                    return ExpectResult.Fail(key + " at " + p + " (" + w + "x" + w + ") leaves the grid at " + sq, a.Seq);
                                if (owner.TryGetValue(sq, out string other))
                                    return ExpectResult.Fail(key + " at " + p + " shares " + sq + " with " + other, a.Seq);
                                owner[sq] = key;
                            }
                        }
                    }
                    return ExpectResult.Pass(owner.Count + " squares held, no overlap");
                })
             .Expect("Every creature takes an AI turn in round 1", v =>
                {
                    List<string> none = keys.Where(k => !v.Of("turn_start").Any(e => e.Round == 1 && e.Str("actor") == k && e.Str("controller") == "ai")).ToList();
                    return none.Count == 0
                        ? ExpectResult.Pass(keys.Count + " AI turns in round 1")
                        : ExpectResult.Fail("no round-1 AI turn: " + string.Join(",", none));
                })
             .Expect("Every creature acts: it moves, attacks, makes a maneuver or casts within two rounds", v =>
                {
                    List<string> idle = keys.Where(k => !(v.Of("move").Any(e => e.Str("actor") == k)
                            || v.Of("attack").Any(e => e.Str("attacker") == k)
                            || v.Of("maneuver").Any(e => e.Str("by") == k)
                            || v.Of("cast").Any(e => e.Str("by") == k))).ToList();
                    return idle.Count == 0
                        ? ExpectResult.Pass("all " + keys.Count + " acted")
                        : ExpectResult.Fail("never acted: " + string.Join(",", idle));
                });
        }

        // ── Item deflection (ITM-001) ───────────────────────────────────

        /// <summary>
        /// Ring of Protection deflection (ITM-001). DMG p.232: the ring grants a deflection bonus to AC; PHB p.171: two
        /// bonuses of the same type do not stack, only the better one applies, while different types (luck and
        /// resistance) do; PHB p.278 Shield of Faith and Shield Other and PHB p.266 Protection from Evil grant deflection
        /// bonuses too, and the ward and Shield Other a resistance bonus on saves; DMG p.253 Cloak of Resistance; DMG
        /// p.267 Stone of Good Luck (luck bonus on saves). A Stats fighter (no shield) wears a Ring of Protection +2 from
        /// setup; an NE goblin attacks it once a round, so its attack event records the AC the attack path uses.
        /// Round 1: unequipping the ring lowers AC and touch AC by exactly 2; re-equipping and five recalculations keep
        /// it at +2 (before the fix every recalculation added the ring again and unequipping removed nothing); a second
        /// ring (+1) changes nothing. Round 2: with only the +1 ring, Shield of Faith (+2 at caster level 1) gives +2,
        /// not +3; when it ends the ring's +1 is still there and spell deflection is back to 0 (before the fix the
        /// spell's end subtracted its bonus twice and took the ring's with it); it is then cast again. Shield Other (+1)
        /// on top changes nothing (spell deflection 2, not 3), ending Shield of Faith under it leaves +1, and Shield of
        /// Faith is cast once more and Shield Other ended. Round 3: with Shield of Faith +2 and the +1 ring, Protection
        /// from Evil (+2 against the evil goblin) adds 0 AC; its resistance bonus adds +1 over a Cloak of Resistance +1,
        /// and a Stone of Good Luck adds +1 luck to Will without cutting the ward's part; with Shield of Faith ended the
        /// ward adds 1 over the ring. Spells are applied with GameManager.Harness_ApplySpellBuff (the shared effect step
        /// of a landed cast).
        /// </summary>
        private static ScenarioDef RingDeflection()
        {
            int bare = int.MinValue, bareTouch = int.MinValue; // AC and touch AC without deflection, measured in round 1 of each job
            return Rules("rules/ring-deflection", "Ring of Protection deflection counts once and does not stack with other deflection (ITM-001)")
                .Covers("ITM-001", "DMG p.232", "PHB p.171", "PHB p.266", "PHB p.278")
                .MaxRounds(3)
                .Pc("wearer", ActorSource.Stats(() => Fighter("Wearer", 3)), 5, 10, Control.Scripted)
                .Npc("goblin", "goblin", 6, 10, Control.Scripted)
                .Tweak("wearer", c => { StripOffHand(c); EquipProtectionRing(c, EquipSlot.LeftRing, 2); })
                .Initiative("wearer", "goblin")
                .Turn("wearer", 1, Step.Assert("a Ring of Protection +2 adds exactly +2 to AC and touch AC, however often stats are recalculated", ctx =>
                {
                    CharacterController w = ctx.Get("wearer");
                    global::Inventory inv = w.GetComponent<InventoryComponent>().CharacterInventory;
                    CharacterStats s = w.Stats;
                    int withRing = s.ArmorClass, touchWith = s.TouchArmorClass;
                    bool ok = AcCheck(ctx, "unequip the +2 ring", inv.Unequip(EquipSlot.LeftRing) ? 1 : 0, 1);
                    bare = s.ArmorClass;
                    bareTouch = s.TouchArmorClass;
                    ok &= AcCheck(ctx, "AC with the ring minus AC without", withRing - bare, 2);
                    ok &= AcCheck(ctx, "touch AC with the ring minus touch AC without", touchWith - bareTouch, 2);
                    EquipProtectionRing(w, EquipSlot.LeftRing, 2);
                    for (int i = 1; i <= 5; i++)
                    {
                        inv.RecalculateStats();
                        ok &= AcCheck(ctx, "AC after recalculation " + i, s.ArmorClass, bare + 2);
                    }
                    EquipProtectionRing(w, EquipSlot.RightRing, 1);
                    ok &= AcCheck(ctx, "rings +2 and +1: only the higher applies", s.ArmorClass, bare + 2);
                    ok &= AcCheck(ctx, "spell deflection stays 0", s.DeflectionBonus, 0);
                    ctx.Note("ring-deflection r1 expect-ac=" + (bare + 2));
                    return ok;
                }))
                .Turn("wearer", 2, Step.Assert("Shield of Faith and a ring: the higher deflection applies, and the ring survives the spell's end", ctx =>
                {
                    CharacterController w = ctx.Get("wearer");
                    global::Inventory inv = w.GetComponent<InventoryComponent>().CharacterInventory;
                    CharacterStats s = w.Stats;
                    bool ok = AcCheck(ctx, "unequip the +2 ring", inv.Unequip(EquipSlot.LeftRing) ? 1 : 0, 1);
                    ok &= AcCheck(ctx, "the +1 ring alone", s.ArmorClass, bare + 1);
                    ok &= AcCheck(ctx, "Shield of Faith applied", ApplySpell(ctx, w, DND35e.Identifiers.SpellNames.SHIELD_OF_FAITH) ? 1 : 0, 1);
                    ok &= AcCheck(ctx, "Shield of Faith +2 with the +1 ring", s.ArmorClass, bare + 2);
                    ok &= AcCheck(ctx, "touch AC, Shield of Faith +2 with the +1 ring", s.TouchArmorClass, bareTouch + 2);
                    w.StatusEffectManager.RemoveEffectsBySpellId(DND35e.Identifiers.SpellNames.SHIELD_OF_FAITH);
                    ok &= AcCheck(ctx, "Shield of Faith ended: the +1 ring remains", s.ArmorClass, bare + 1);
                    ok &= AcCheck(ctx, "Shield of Faith ended: spell deflection back to 0", s.DeflectionBonus, 0);
                    ok &= AcCheck(ctx, "Shield of Faith applied again", ApplySpell(ctx, w, DND35e.Identifiers.SpellNames.SHIELD_OF_FAITH) ? 1 : 0, 1);
                    ok &= AcCheck(ctx, "Shield of Faith +2 with the +1 ring, again", s.ArmorClass, bare + 2);
                    ok &= AcCheck(ctx, "Shield Other applied", ApplySpell(ctx, w, DND35e.Identifiers.SpellNames.SHIELD_OTHER) ? 1 : 0, 1);
                    ok &= AcCheck(ctx, "Shield of Faith +2 and Shield Other +1: spell deflection", s.DeflectionBonus, 2);
                    ok &= AcCheck(ctx, "Shield of Faith +2, Shield Other +1 and the +1 ring", s.ArmorClass, bare + 2);
                    w.StatusEffectManager.RemoveEffectsBySpellId(DND35e.Identifiers.SpellNames.SHIELD_OF_FAITH);
                    ok &= AcCheck(ctx, "Shield of Faith ended under Shield Other: spell deflection", s.DeflectionBonus, 1);
                    ok &= AcCheck(ctx, "Shield of Faith ended under Shield Other: AC", s.ArmorClass, bare + 1);
                    ok &= AcCheck(ctx, "Shield of Faith applied a third time", ApplySpell(ctx, w, DND35e.Identifiers.SpellNames.SHIELD_OF_FAITH) ? 1 : 0, 1);
                    w.StatusEffectManager.RemoveEffectsBySpellId(DND35e.Identifiers.SpellNames.SHIELD_OTHER);
                    ok &= AcCheck(ctx, "Shield Other ended: spell deflection", s.DeflectionBonus, 2);
                    ok &= AcCheck(ctx, "Shield Other ended: AC", s.ArmorClass, bare + 2);
                    ctx.Note("ring-deflection r2 expect-ac=" + (bare + 2));
                    return ok;
                }))
                .Turn("wearer", 3, Step.Assert("Protection from Evil adds only what other deflection and resistance bonuses do not already give", ctx =>
                {
                    CharacterController w = ctx.Get("wearer");
                    global::Inventory inv = w.GetComponent<InventoryComponent>().CharacterInventory;
                    CharacterStats s = w.Stats;
                    bool ok = AcCheck(ctx, "Shield of Faith +2 with the +1 ring", s.ArmorClass, bare + 2);
                    ok &= AcCheck(ctx, "Protection from Evil applied", ApplySpell(ctx, w, DND35e.Identifiers.SpellNames.PROTECTION_FROM_EVIL) ? 1 : 0, 1);
                    AlignmentProtectionBenefits ward = AlignmentProtectionRules.GetBenefitsAgainst(w, ctx.Get("goblin").Stats.CharacterAlignment);
                    ok &= AcCheck(ctx, "the ward's deflection against the goblin", ward.DeflectionAcBonus, 2);
                    ok &= AcCheck(ctx, "the ward's resistance bonus against the goblin", ward.ResistanceSaveBonus, 2);
                    ok &= AcCheck(ctx, "the ward raises AC over Shield of Faith +2 by", AlignmentProtectionRules.DeflectionAcIncrease(ward, s), 0);
                    int willBare = s.WillSave;
                    ok &= AcCheck(ctx, "the ward raises saves with no item resistance by", AlignmentProtectionRules.ResistanceSaveIncrease(ward, s), 2);
                    inv.DirectEquip(WondrousItemFactory.CreateCloakOfResistance(1), EquipSlot.Back);
                    ok &= AcCheck(ctx, "Cloak of Resistance +1 raises Will by", s.WillSave - willBare, 1);
                    ok &= AcCheck(ctx, "the ward raises saves over the +1 cloak by", AlignmentProtectionRules.ResistanceSaveIncrease(ward, s), 1);
                    inv.DirectEquip(WondrousItemFactory.CreateStoneOfGoodLuck(), EquipSlot.Slotless);
                    ok &= AcCheck(ctx, "cloak +1 and Stone of Good Luck (luck +1) raise Will by", s.WillSave - willBare, 2);
                    ok &= AcCheck(ctx, "the ward raises saves over cloak and luckstone by", AlignmentProtectionRules.ResistanceSaveIncrease(ward, s), 1);
                    w.StatusEffectManager.RemoveEffectsBySpellId(DND35e.Identifiers.SpellNames.SHIELD_OF_FAITH);
                    ok &= AcCheck(ctx, "Shield of Faith ended: the +1 ring remains", s.ArmorClass, bare + 1);
                    ok &= AcCheck(ctx, "the ward raises AC over the +1 ring by", AlignmentProtectionRules.DeflectionAcIncrease(ward, s), 1);
                    ctx.Note("ring-deflection r3 expect-ac=" + (bare + 2));
                    return ok;
                }))
                .Turn("goblin", 0, Step.Attack("wearer"))
                .Expect("Every deflection check holds (DMG p.232, PHB p.171)", Expect.AssertsPass())
                .Expect("Each round the goblin's attack meets the AC the wearer's check expects (ring, Shield of Faith, Protection from Evil)", v =>
                {
                    for (int round = 1; round <= 3; round++)
                    {
                        TraceEvent note = v.Of("note").FirstOrDefault(e => (e.Str("text") ?? "").StartsWith("ring-deflection r" + round + " expect-ac=", StringComparison.Ordinal));
                        if (note == null) return ExpectResult.Fail("no round-" + round + " expectation note");
                        int want = int.Parse(note.Str("text").Substring(note.Str("text").IndexOf('=') + 1));
                        List<TraceEvent> attacks = v.Attacks("goblin", "wearer", false, round);
                        if (attacks.Count == 0) return ExpectResult.Fail("no goblin attack in round " + round, note.Seq);
                        TraceEvent wrong = attacks.FirstOrDefault(e => e.Int("ac") != want);
                        if (wrong != null) return ExpectResult.Fail("round " + round + ": attack against AC " + wrong.Int("ac") + ", expected " + want, wrong.Seq);
                    }
                    return ExpectResult.Pass("3 rounds of attacks against the expected AC");
                })
                .Build();
        }

        /// <summary>Equips a new Ring of Protection +<paramref name="bonus"/> (RingFactory, DMG p.232) in <paramref name="slot"/>.</summary>
        private static void EquipProtectionRing(CharacterController c, EquipSlot slot, int bonus)
        {
            InventoryComponent inv = c.GetComponent<InventoryComponent>();
            if (inv == null || inv.CharacterInventory == null)
                return;
            inv.CharacterInventory.DirectEquip(RingFactory.CreateProtectionRing(bonus), slot);
        }

        /// <summary>Applies a clone of <paramref name="spellId"/> to <paramref name="target"/> as a landed self-cast (Harness_ApplySpellBuff).</summary>
        private static bool ApplySpell(ScenarioContext ctx, CharacterController target, string spellId)
        {
            SpellDatabase.Init();
            SpellData spell = SpellDatabase.GetSpell(spellId);
            if (spell == null || ctx.Gm == null)
                return false;
            ctx.Gm.Harness_ApplySpellBuff(target, target, spell.Clone());
            return target.StatusEffectManager != null && target.StatusEffectManager.HasEffect(spellId);
        }

        /// <summary>True when <paramref name="got"/> equals <paramref name="want"/>; otherwise notes the mismatch.</summary>
        private static bool AcCheck(ScenarioContext ctx, string what, int got, int want, string notePrefix = "ring-deflection")
        {
            if (got == want)
                return true;
            ctx.Note(notePrefix + " mismatch: " + what + ": got " + got + ", expected " + want);
            return false;
        }

        // ── NPC weapon and armor proficiency (CHR-072; DMG p.109, MM p.310) ──

        /// <summary>
        /// A goblin and an orc warrior, each a 1-HD humanoid whose level is a real warrior level (MM p.310), attack a
        /// sturdy dummy once with their weapons through the AI path. A warrior is proficient with all simple and
        /// martial weapons, armor and shields (DMG p.109), so neither attack carries the -4 non-proficiency penalty
        /// or the armor and shield check penalties: the trace modifiers are the MM's, goblin morningstar +2 (BAB +1,
        /// Small +1, MM p.133; leather armor and a light wooden shield) and the orc's +4 (BAB +1, STR +3). The MM orc
        /// (p.203) attacks with a falchion at +4 in studded leather; orc_warrior's greataxe and scale mail are database
        /// gear, a martial weapon with the same +4 at the same STR and BAB. Both spawn with the MM's BAB +1 (a warrior level,
        /// CRE-004, fixed 2026-10-08; before, the orc spawned at +0 and this check allowed for it). The
        /// two stand side by side east of the dummy, so neither flanks it. Before the fix the goblin was at -3 and the
        /// orc at -5 (-4 for the weapon plus the light shield's or scale mail's check penalty).
        /// </summary>
        private static ScenarioDef NpcProficiency()
        {
            return Rules("rules/npc-proficiency", "Warrior-class goblin and orc attack at their MM bonuses, without non-proficiency penalties (DMG p.109, MM p.310, CHR-072)")
                .Covers("CHR-072", "DMG p.109", "MM p.310", "MM p.133", "MM p.203")
                .MaxRounds(1)
                .Pc("dummy", ActorSource.Stats(() => FighterOfRace("Dummy", "Human")), 10, 10, Control.Scripted)
                .Npc("goblin", "goblin", 11, 10, Control.Scripted)
                .Npc("orc", "orc_warrior", 11, 11, Control.Scripted)
                .Tweak("dummy", SturdyDummy)
                .Initiative("goblin", "orc", "dummy")
                .Turn("goblin", 1, Step.Attack("dummy"))
                .Turn("orc", 1, Step.Attack("dummy"))
                .Turn("dummy", 0, Step.Pass())
                .Expect("The goblin's attack step is done", Expect.StepStatus("goblin", 1, "Attack", 0, "done"))
                .Expect("The orc's attack step is done", Expect.StepStatus("orc", 1, "Attack", 0, "done"))
                .Expect("The goblin's morningstar attack is +2 (MM p.133)", v => SingleWeaponAttackMod(v, "goblin", "morningstar", 2, 1))
                .Expect("The orc's greataxe attack is +4 at the MM's BAB (MM p.203 falchion +4; the greataxe is database gear)", v => SingleWeaponAttackMod(v, "orc", "greataxe", 4, 1))
                .Build();
        }

        // ── Spawned alignment and hand-alias gear (CRE-002, ITM-004) ──

        /// <summary>
        /// Spawned NPCs keep their definition's alignment (CRE-002) and the weapons and shields their data lists under the
        /// MainHand, OffHand and Ranged aliases (ITM-004). Round 1: a Stats fighter (the warden, no shield) checks the
        /// spawns and takes Protection from Evil (PHB p.266: +2 deflection to AC against attacks by evil creatures); then
        /// the MM ogre (CE in its data; MM p.199 usually chaotic evil) attacks it with its greatclub, a MainHand entry, and
        /// the elf warrior (CG; MM p.101; RangedKiter AI) shoots it with its longbow, a Ranged entry, while its longsword
        /// is carried. The ogre's attack meets the warden's AC plus the ward's +2, the elf's the plain AC. The fixture
        /// also checks the paladin's longsword and heavy shield (MainHand, OffHand; LG, PHB p.43), the ettin's two
        /// morningstars (MainHand, OffHand; MM p.106), the monk's sling carried in the pack with its hands free (LN,
        /// PHB p.40), and the alignments the templates set: the fiendish wolf neutral evil (the wolf is always neutral,
        /// MM p.283; fiendish creatures always evil, MM p.108) and the wolf skeleton neutral evil (MM p.226). Before the
        /// fix every spawn was Alignment.None, the ogre fought with an unarmed strike and the elf had no weapon.
        /// </summary>
        private static ScenarioDef NpcSpawnAlignmentGear()
        {
            return Rules("rules/npc-spawn-alignment-gear", "Spawned NPCs keep their MM alignment and their MainHand, OffHand and Ranged gear; Protection from Evil sees the evil ogre (CRE-002, ITM-004)")
                .Covers("CRE-002", "ITM-004", "PHB p.266", "MM p.101", "MM p.106", "MM p.108", "MM p.199", "MM p.226", "MM p.283")
                .MaxRounds(1)
                .Pc("warden", ActorSource.Stats(() => Fighter("Warden", 3)), 10, 10, Control.Scripted)
                .Npc("ogre", "ogre", 11, 10, Control.Scripted)
                .Npc("elf", "elf_warrior", 3, 10, Control.Scripted)
                .Npc("paladin", "human_paladin_3", 16, 3, Control.Idle)
                .Npc("ettin", "ettin", 15, 15, Control.Idle)
                .Npc("monk", "human_monk_3", 17, 8, Control.Idle)
                .Npc("fwolf", "fiendish_wolf", 3, 3, Control.Idle)
                .Npc("swolf", "skeleton_wolf", 5, 3, Control.Idle)
                .Tweak("warden", c => { StripOffHand(c); SturdyDummy(c); })
                .Initiative("warden", "ogre", "elf", "paladin", "ettin", "monk", "fwolf", "swolf")
                .Turn("warden", 1, Step.Assert("spawned alignments and hand-alias gear match the NPC data; Protection from Evil is up", ctx =>
                {
                    bool ok = AlignmentIs(ctx, "ogre", Alignment.ChaoticEvil);
                    ok &= AlignmentIs(ctx, "elf", Alignment.ChaoticGood);
                    ok &= AlignmentIs(ctx, "paladin", Alignment.LawfulGood);
                    ok &= AlignmentIs(ctx, "ettin", Alignment.ChaoticEvil);
                    ok &= AlignmentIs(ctx, "monk", Alignment.LawfulNeutral);
                    ok &= AlignmentIs(ctx, "fwolf", Alignment.NeutralEvil);
                    ok &= AlignmentIs(ctx, "swolf", Alignment.NeutralEvil);

                    global::Inventory ogre = InvOf(ctx, "ogre"), elf = InvOf(ctx, "elf"), paladin = InvOf(ctx, "paladin"), ettin = InvOf(ctx, "ettin"), monk = InvOf(ctx, "monk");
                    ok &= SpawnCheck(ctx, "ogre holds its greatclub", IdHas(ogre.RightHandSlot, "greatclub"), IdOf(ogre.RightHandSlot));
                    ok &= SpawnCheck(ctx, "elf holds its longbow", IdHas(elf.RightHandSlot, "longbow"), IdOf(elf.RightHandSlot));
                    ok &= SpawnCheck(ctx, "elf carries its longsword", PackHolds(elf, "longsword"), "not in the pack");
                    ok &= SpawnCheck(ctx, "paladin holds its longsword", IdHas(paladin.RightHandSlot, "longsword"), IdOf(paladin.RightHandSlot));
                    ok &= SpawnCheck(ctx, "paladin holds its shield", paladin.LeftHandSlot != null && paladin.LeftHandSlot.IsShield, IdOf(paladin.LeftHandSlot));
                    ok &= SpawnCheck(ctx, "ettin holds two morningstars", IdHas(ettin.RightHandSlot, "morningstar") && IdHas(ettin.LeftHandSlot, "morningstar"),
                        IdOf(ettin.RightHandSlot) + "/" + IdOf(ettin.LeftHandSlot));
                    ok &= SpawnCheck(ctx, "monk's hands are free and its sling is carried", monk.RightHandSlot == null && monk.LeftHandSlot == null && PackHolds(monk, "sling"),
                        IdOf(monk.RightHandSlot));

                    CharacterController w = ctx.Get("warden");
                    ok &= SpawnCheck(ctx, "Protection from Evil applied", ApplySpell(ctx, w, DND35e.Identifiers.SpellNames.PROTECTION_FROM_EVIL), "not applied");
                    int evilIncrease = AlignmentProtectionRules.DeflectionAcIncrease(AlignmentProtectionRules.GetBenefitsAgainst(w, Alignment.ChaoticEvil), w.Stats);
                    ok &= SpawnCheck(ctx, "the ward adds +2 AC against a chaotic evil attacker", evilIncrease == 2, evilIncrease);
                    ctx.Note("npc-spawn expect-ac-evil=" + (w.Stats.ArmorClass + evilIncrease));
                    ctx.Note("npc-spawn expect-ac-good=" + w.Stats.ArmorClass);
                    return ok;
                }), Step.Pass())
                .Turn("ogre", 1, Step.Attack("warden"))
                .Turn("elf", 1, Step.Attack("warden"))
                .Expect("Every spawn check holds", Expect.AssertsPass())
                .Expect("The ogre attacks with its spawned greatclub against the warden's AC plus the ward's +2 (PHB p.266; MM p.199)",
                    v => SpawnAttackMeetsAc(v, "ogre", "greatclub", false, "npc-spawn expect-ac-evil="))
                .Expect("The elf shoots its spawned longbow against the warden's plain AC (a good attacker; MM p.101)",
                    v => SpawnAttackMeetsAc(v, "elf", "longbow", true, "npc-spawn expect-ac-good="))
                .Build();
        }

        // ── Monster Manual alignment data (CRE-056) ──

        /// <summary>
        /// Every registered NPC definition carries its Monster Manual alignment (CRE-056); before the fix 211 of 389 set
        /// none and spawned unaligned, so smite, Protection from Evil, aligned weapons and the alignment spells ignored
        /// them. Round 1: a Stats fighter (the warden) checks the spawned alignments of entries that had none: the goblin
        /// (usually neutral evil, MM p.133), the gnoll (usually chaotic evil, MM p.130), the wolf (animals always
        /// neutral, MM p.268), a red and a gold dragon wyrmling (always chaotic evil and always lawful good, MM p.75 and
        /// p.84), the lemure (always lawful evil, MM p.57), the lantern archon (always lawful good, MM p.16), a medium
        /// monstrous spider (vermin always neutral, MM p.284), a small fire elemental (usually neutral, MM p.95-100) and
        /// an air mephit (usually neutral, MM p.181). It then takes Protection from Evil (PHB p.266: +2 deflection to AC
        /// against attacks by evil creatures); the goblin attacks it with its morningstar against its AC plus the ward's
        /// +2, with no alignment tweak (ring-deflection used to set the goblin evil by hand), and the neutral wolf bites
        /// against the plain AC.
        /// </summary>
        private static ScenarioDef MonsterAlignmentData()
        {
            return Rules("rules/monster-alignment-data", "Monsters spawn with their Monster Manual alignment; Protection from Evil sees the evil goblin but not the neutral wolf (CRE-056)")
                .Covers("CRE-056", "PHB p.266", "MM p.16", "MM p.57", "MM p.75", "MM p.84", "MM p.95", "MM p.130", "MM p.133", "MM p.181", "MM p.268", "MM p.284")
                .MaxRounds(1)
                .Pc("warden", ActorSource.Stats(() => Fighter("Warden", 3)), 10, 10, Control.Scripted)
                .Npc("goblin", "goblin", 11, 10, Control.Scripted)
                .Npc("wolf", "wolf", 9, 10, Control.Scripted)
                .Npc("gnoll", "gnoll", 3, 3, Control.Idle)
                .Npc("reddragon", "dragon_red_wyrmling", 6, 3, Control.Idle)
                .Npc("golddragon", "dragon_gold_wyrmling", 9, 3, Control.Idle)
                .Npc("lemure", "lemure", 12, 3, Control.Idle)
                .Npc("archon", "lantern_archon", 15, 3, Control.Idle)
                .Npc("spider", "monstrous_spider_medium", 3, 16, Control.Idle)
                .Npc("elemental", "small_fire_elemental", 6, 16, Control.Idle)
                .Npc("mephit", "air_mephit", 9, 16, Control.Idle)
                .Tweak("warden", c => { StripOffHand(c); SturdyDummy(c); })
                .Initiative("warden", "goblin", "wolf", "gnoll", "reddragon", "golddragon", "lemure", "archon", "spider", "elemental", "mephit")
                .Turn("warden", 1, Step.Assert("spawned monsters carry their MM alignment; Protection from Evil is up", ctx =>
                {
                    bool ok = AlignmentIs(ctx, "goblin", Alignment.NeutralEvil);
                    ok &= AlignmentIs(ctx, "gnoll", Alignment.ChaoticEvil);
                    ok &= AlignmentIs(ctx, "wolf", Alignment.TrueNeutral);
                    ok &= AlignmentIs(ctx, "reddragon", Alignment.ChaoticEvil);
                    ok &= AlignmentIs(ctx, "golddragon", Alignment.LawfulGood);
                    ok &= AlignmentIs(ctx, "lemure", Alignment.LawfulEvil);
                    ok &= AlignmentIs(ctx, "archon", Alignment.LawfulGood);
                    ok &= AlignmentIs(ctx, "spider", Alignment.TrueNeutral);
                    ok &= AlignmentIs(ctx, "elemental", Alignment.TrueNeutral);
                    ok &= AlignmentIs(ctx, "mephit", Alignment.TrueNeutral);

                    CharacterController w = ctx.Get("warden");
                    ok &= SpawnCheck(ctx, "Protection from Evil applied", ApplySpell(ctx, w, DND35e.Identifiers.SpellNames.PROTECTION_FROM_EVIL), "not applied");
                    int evilIncrease = AlignmentProtectionRules.DeflectionAcIncrease(AlignmentProtectionRules.GetBenefitsAgainst(w, ctx.Get("goblin").Stats.CharacterAlignment), w.Stats);
                    ok &= SpawnCheck(ctx, "the ward adds +2 AC against the goblin", evilIncrease == 2, evilIncrease);
                    int neutralIncrease = AlignmentProtectionRules.DeflectionAcIncrease(AlignmentProtectionRules.GetBenefitsAgainst(w, ctx.Get("wolf").Stats.CharacterAlignment), w.Stats);
                    ok &= SpawnCheck(ctx, "the ward adds nothing against the wolf", neutralIncrease == 0, neutralIncrease);
                    ctx.Note("monster-alignment expect-ac-evil=" + (w.Stats.ArmorClass + evilIncrease));
                    ctx.Note("monster-alignment expect-ac-neutral=" + w.Stats.ArmorClass);
                    return ok;
                }), Step.Pass())
                .Turn("goblin", 1, Step.Attack("warden"))
                .Turn("wolf", 1, Step.Attack("warden"))
                .Expect("Every spawn check holds", Expect.AssertsPass())
                .Expect("The goblin's morningstar meets the warden's AC plus the ward's +2 (PHB p.266; MM p.133)",
                    v => SpawnAttackMeetsAc(v, "goblin", "morningstar", false, "monster-alignment expect-ac-evil="))
                .Expect("The neutral wolf's bite meets the warden's plain AC (MM p.268)",
                    v => SpawnAttackMeetsAc(v, "wolf", "", false, "monster-alignment expect-ac-neutral="))
                .Build();
        }

        private static global::Inventory InvOf(ScenarioContext ctx, string key) => ctx.Get(key).GetComponent<InventoryComponent>().CharacterInventory;

        private static bool IdHas(ItemData item, string fragment) => item != null && item.Id != null && item.Id.Contains(fragment);

        private static string IdOf(ItemData item) => item != null ? item.Id : "empty";

        private static bool PackHolds(global::Inventory inv, string fragment)
            => inv != null && inv.GeneralSlots != null && inv.GeneralSlots.Any(i => IdHas(i, fragment));

        private static bool AlignmentIs(ScenarioContext ctx, string key, Alignment expected)
        {
            Alignment got = ctx.Get(key).Stats.CharacterAlignment;
            return SpawnCheck(ctx, key + " is " + expected, got == expected, got);
        }

        /// <summary>True when <paramref name="ok"/>; otherwise notes the failed check and what was found.</summary>
        private static bool SpawnCheck(ScenarioContext ctx, string what, bool ok, object got)
        {
            if (!ok)
                ctx.Note("npc-spawn mismatch: " + what + ": got " + got);
            return ok;
        }

        /// <summary>
        /// Passes when <paramref name="key"/>'s round-1 attacks on the warden used <paramref name="weapon"/>, were ranged
        /// or melee as <paramref name="ranged"/> says, and met the AC the note starting with <paramref name="notePrefix"/>
        /// recorded.
        /// </summary>
        private static ExpectResult SpawnAttackMeetsAc(TraceView v, string key, string weapon, bool ranged, string notePrefix)
        {
            TraceEvent note = v.Of("note").FirstOrDefault(e => (e.Str("text") ?? "").StartsWith(notePrefix, StringComparison.Ordinal));
            if (note == null) return ExpectResult.Fail("no expectation note " + notePrefix);
            int want = int.Parse(note.Str("text").Substring(notePrefix.Length));
            List<TraceEvent> attacks = v.Attacks(key, "warden", false, 1);
            int[] seqs = attacks.Select(e => e.Seq).ToArray();
            if (attacks.Count == 0) return ExpectResult.Fail("no round-1 attack by " + key, note.Seq);
            TraceEvent wrongWeapon = attacks.FirstOrDefault(e => (e.Str("weapon") ?? "").IndexOf(weapon, StringComparison.OrdinalIgnoreCase) < 0);
            if (wrongWeapon != null) return ExpectResult.Fail(key + " attacked with " + wrongWeapon.Str("weapon"), wrongWeapon.Seq);
            TraceEvent wrongKind = attacks.FirstOrDefault(e => e.Bool("ranged") != ranged);
            if (wrongKind != null) return ExpectResult.Fail(key + "'s attack ranged=" + wrongKind.Bool("ranged"), wrongKind.Seq);
            TraceEvent wrongAc = attacks.FirstOrDefault(e => e.Int("ac") != want);
            if (wrongAc != null) return ExpectResult.Fail(key + "'s attack against AC " + wrongAc.Int("ac") + ", expected " + want, wrongAc.Seq);
            return ExpectResult.Pass(attacks.Count + " " + weapon + " attack(s) against AC " + want, seqs);
        }

        /// <summary>
        /// Passes when <paramref name="key"/> spawned with the MM's BAB <paramref name="mmBab"/> (CRE-004) and made one
        /// round-1 attack on the dummy with <paramref name="weapon"/> at the MM modifier <paramref name="mmMod"/>.
        /// </summary>
        private static ExpectResult SingleWeaponAttackMod(TraceView v, string key, string weapon, int mmMod, int mmBab)
        {
            int bab = ActorInt(v, key, "bab");
            if (bab == int.MinValue)
                return ExpectResult.Fail("no actor event for " + key);
            if (bab != mmBab)
                return ExpectResult.Fail(key + " spawned with BAB " + bab + ", MM " + mmBab + " (CRE-004)");
            int mod = mmMod;
            List<TraceEvent> attacks = v.Attacks(key, "dummy", false, 1);
            int[] seqs = attacks.Select(e => e.Seq).ToArray();
            if (attacks.Count != 1)
                return ExpectResult.Fail(attacks.Count + " attacks by " + key, seqs);
            string used = attacks[0].Str("weapon") ?? "";
            if (used.IndexOf(weapon, StringComparison.OrdinalIgnoreCase) < 0)
                return ExpectResult.Fail("weapon " + used, seqs);
            int got = attacks[0].Int("mod");
            return got == mod
                ? ExpectResult.Pass(used + ", mod " + got + ", BAB " + bab, seqs)
                : ExpectResult.Fail(used + ", mod " + got + ", expected " + mod + ", BAB " + bab, seqs);
        }

        // ── Class progression: hit points, BAB and Hit Dice (CHR-001, CHR-002, CHR-071) ──

        /// <summary>A Human bard built at 1st level (max d6 + CON 12) and raised by the real level-up path.</summary>
        private static CharacterStats LevelledBard(string name, int finalLevel)
        {
            var s = new CharacterStats(
                name: name, level: 1, characterClass: "Bard",
                str: 10, dex: 12, con: 12, wis: 10, intelligence: 10, cha: 14,
                bab: 0, armorBonus: 0, shieldBonus: 0,
                damageDice: 6, damageCount: 1, bonusDamage: 0,
                baseSpeed: 6, atkRange: 1, baseHitDieHP: 6, raceName: "Human");
            s.PendingLevelUps = finalLevel - 1;
            s.EnsureMulticlassDataInitialized();
            for (int i = 1; i < finalLevel; i++)
                s.ApplyPendingLevelUp("Bard");
            return s;
        }

        /// <summary>The note-recording comparison for the class-progression asserts.</summary>
        private static bool ProgressionCheck(ScenarioContext ctx, string what, int got, int want)
        {
            if (got == want)
                return true;
            ctx.Note("class-progression mismatch: " + what + ": got " + got + ", expected " + want);
            return false;
        }

        /// <summary>
        /// Every character with class levels uses the class definitions and the PHB hit point rule, and its Hit Dice follow
        /// its level-ups. Quick Start bard and ranger (level 3 through the real creation path): HP max die at 1st level and
        /// the MM pooled average after (owner interpretation 2026-10-11, CRE-041), CON once per die (bard 7 + 2d6 7 + 2 = 16,
        /// ranger 9 + 2d8 9 + 2 = 20), BAB +2 and +3 (CHR-001, CHR-002).
        /// Two Human bards built at 1st level and raised to 5 and 4 through ApplyPendingLevelUp: HD 5 and 4, BAB +3,
        /// every new die a d6 with CON +1 and a minimum of 1. A scripted Wizard 3 then casts Daze (4 HD or less) at both:
        /// the HD 5 bard is refused before the slot is spent, the HD 4 bard is a legal target (CHR-071). Templated undead
        /// count their template's HD, not their Level (owlbear skeleton 5; bugbear zombie 6, its template applied once at
        /// spawn, CRE-001). NPC max HP counts CON once (CreatureHitPointChecks).
        /// </summary>
        private static ScenarioDef ClassProgressionHpBabHd()
        {
            return Rules("rules/class-progression", "Class HP, BAB and Hit Dice follow the class tables and every level-up (PHB p.9, p.22-23, p.59, p.309; CHR-001, CHR-002, CHR-071, CRE-041)")
                .Covers("CHR-001", "CHR-002", "CHR-071", "CRE-041", "CRE-001", "PHB p.9", "PHB p.22", "PHB p.23", "PHB p.59", "PHB p.309", "PHB p.217", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("bard", ActorSource.QuickStart("Bard"), 3, 4, Control.Idle)
                .Pc("ranger", ActorSource.QuickStart("Ranger"), 3, 6, Control.Idle)
                .Pc("hero5", ActorSource.Stats(() => LevelledBard("Bard Five", 5)), 12, 10, Control.Scripted)
                .Pc("hero4", ActorSource.Stats(() => LevelledBard("Bard Four", 4)), 12, 12, Control.Scripted)
                .Npc("mage", "neutral_mage_test", 10, 11, Control.Scripted)
                .Npc("skeleton", "skeleton_owlbear", 16, 4, Control.Idle)
                .Npc("zombie", "zombie_bugbear", 16, 16, Control.Idle)
                .Npc("ogre", "ogre", 6, 14, Control.Idle)
                .Npc("ghoul", "ghoul", 3, 16, Control.Idle)
                .Initiative("hero5", "hero4", "mage", "bard", "ranger", "skeleton", "zombie", "ogre", "ghoul")
                .Turn("hero5", 1, Step.Assert("Levelled bards: HD, BAB and hit points follow every level-up; undead count template HD", ctx =>
                {
                    bool ok = true;
                    foreach (var pair in new[] { new KeyValuePair<string, int>("hero5", 5), new KeyValuePair<string, int>("hero4", 4) })
                    {
                        CharacterStats s = ctx.Get(pair.Key).Stats;
                        int level = pair.Value;
                        ok &= ProgressionCheck(ctx, pair.Key + " level", s.Level, level);
                        ok &= ProgressionCheck(ctx, pair.Key + " GetHitDice", s.GetHitDice(), level);
                        ok &= ProgressionCheck(ctx, pair.Key + " TeamUtility.GetHitDice", TeamUtility.GetHitDice(ctx.Get(pair.Key)), level);
                        ok &= ProgressionCheck(ctx, pair.Key + " BAB (bard 3/4, PHB p.27)", s.BaseAttackBonus, level * 3 / 4);
                        ok &= ProgressionCheck(ctx, pair.Key + " level-up records", s.HitPointGainsByClassLevel.Count, level - 1);
                        int gained = 0;
                        foreach (ClassHitPointEntry e in s.HitPointGainsByClassLevel)
                        {
                            ok &= ProgressionCheck(ctx, pair.Key + " level-up hit die", e.HitDie, 6);
                            ok &= ProgressionCheck(ctx, pair.Key + " level-up gain = max(1, die + CON)", e.TotalGain, Mathf.Max(1, e.Roll + 1));
                            ok &= ProgressionCheck(ctx, pair.Key + " die in range", e.Roll >= 1 && e.Roll <= 6 ? 1 : 0, 1);
                            gained += e.TotalGain;
                        }
                        ok &= ProgressionCheck(ctx, pair.Key + " max HP = 7 at 1st level + gains", s.MaxHP, 7 + gained);
                    }
                    ok &= ProgressionCheck(ctx, "owlbear skeleton HD (MM p.226)", TeamUtility.GetHitDice(ctx.Get("skeleton")), 5);
                    ok &= CreatureHitPointChecks(ctx);
                    // Recorded for the CRE-001 expectation below: the spawn must not apply the zombie template again.
                    ctx.Note("class-progression zombie-hd=" + TeamUtility.GetHitDice(ctx.Get("zombie")));
                    return ok;
                }))
                .Turn("hero4", 1, Step.Pass())
                .Turn("mage", 1, Step.Cast(DND35e.Identifiers.SpellNames.DAZE, "hero5"), Step.Cast(DND35e.Identifiers.SpellNames.DAZE, "hero4"))
                .Expect("Every progression check holds", Expect.AssertsPass())
                .Expect("Quick Start bard 3: BAB +2, HP 16 (d6, pooled average after 1st level, CON +1 once per die; PHB p.23, p.27; CRE-041)", v =>
                    ActorIs(v, "bard", 3, 2, 16))
                .Expect("Quick Start ranger 3: BAB +3, HP 20 (d8, pooled average after 1st level, CON +1 once per die; PHB p.23, p.46-47; CRE-041)", v =>
                    ActorIs(v, "ranger", 3, 3, 20))
                .Expect("Daze on the HD 5 bard is refused (4 HD or less, PHB p.217); on the HD 4 bard it is cast", Expect.All(
                    Expect.StepStatus("mage", 1, "Cast", 0, "refused"),
                    Expect.StepStatus("mage", 1, "Cast", 1, "done")))
                .Expect("The bugbear zombie has 6 HD, its 3 racial HD doubled once (MM p.267; CRE-001)", v =>
                {
                    const string prefix = "class-progression zombie-hd=";
                    TraceEvent note = v.Of("note").FirstOrDefault(e => (e.Str("text") ?? "").StartsWith(prefix, StringComparison.Ordinal));
                    if (note == null) return ExpectResult.Inconclusive("no zombie HD note");
                    int hd = int.Parse(note.Str("text").Substring(prefix.Length));
                    return hd == 6 ? ExpectResult.Pass("6 HD", note.Seq) : ExpectResult.Fail(hd + " HD (the template applied again at spawn)", note.Seq);
                })
                .Build();
        }

        /// <summary>
        /// NPC max HP counts CON once (CHR-001) and Toughness once (CRE-041): an MM total is final (ogre 4d8+11 = 29 with
        /// Toughness, MM p.199: MaxHP 26 and TotalMaxHP, which adds feat hit points, 29), an undead without a CON score adds nothing
        /// (ghoul 2d12 = 13, MM p.119; stored as NO_SCORE and alive since CRE-044's fix), an orc warrior given barbarian 2 through CreatureClassEngine
        /// spawns with its definition total, the maximum then an averaged d12 (the orc's Hit Die is exchanged for the class,
        /// MM p.290, CRE-004), without CON again per level, and an ogre given barbarian 1 spawns with its 29 raised to 33 by
        /// the elite array's CON 17 (MM p.294, CRE-058) + an averaged d12 pooled with its 4d8 (6) + CON 3 = 42, not a
        /// maximized die (owner interpretation 2026-10-11, CRE-041).
        /// </summary>
        private static bool CreatureHitPointChecks(ScenarioContext ctx)
        {
            bool ok = ProgressionCheck(ctx, "ogre TotalMaxHP = MM total 29 (Toughness counted once)", ctx.Get("ogre").Stats.TotalMaxHP, 29);
            ok &= ProgressionCheck(ctx, "ogre MaxHP = 29 less Toughness 3", ctx.Get("ogre").Stats.MaxHP, 26);
            ok &= ProgressionCheck(ctx, "ghoul (no CON score) MaxHP = MM total 13", ctx.Get("ghoul").Stats.MaxHP, 13);
            ok &= ProgressionCheck(ctx, "ghoul TotalMaxHP = MM total 13", ctx.Get("ghoul").Stats.TotalMaxHP, 13);

            NPCDefinition template = NPCDatabase.Get("orc_warrior");
            if (template == null)
            {
                ctx.Note("class-progression mismatch: orc_warrior missing");
                return false;
            }
            NPCDefinition def = template.Clone();
            int conMod = ClassProgression.HitPointConstitutionModifier(def.CON);
            CreatureClassEngine.ApplyClassToDefinition(def, ClassRegistry.GetClass("Barbarian"), 2);
            ok &= ProgressionCheck(ctx, "orc barbarian 2 definition HP (the orc's Hit Die exchanged, MM p.290)", def.BaseHitDieHP,
                CreatureClassEngine.CalculateClassHP(12, conMod, 2));

            var go = new GameObject("ClassProgressionScenario_orc_barbarian");
            CharacterController cc = go.AddComponent<CharacterController>();
            try
            {
                ctx.Gm.InitializeNPCFromDefinition(cc, def, new Vector2Int(-60, -60), null, null);
                ok &= ProgressionCheck(ctx, "orc barbarian 2 spawned TotalMaxHP (CON once)", cc.Stats.TotalMaxHP, def.BaseHitDieHP);
                ok &= ProgressionCheck(ctx, "orc barbarian 2 Hit Dice (MM p.290)", cc.Stats.GetHitDice(), 2);
                ok &= ProgressionCheck(ctx, "orc barbarian 2 BAB (PHB p.25)", cc.Stats.BaseAttackBonus, 2);
            }
            finally
            {
                if (ctx.Gm != null && ctx.Gm.Grid != null)
                    ctx.Gm.Grid.ClearCreatureOccupancy(cc);
                UnityEngine.Object.DestroyImmediate(go);
            }

            NPCDefinition ogreTemplate = NPCDatabase.Get("ogre");
            if (ogreTemplate == null)
            {
                ctx.Note("class-progression mismatch: ogre missing");
                return false;
            }
            NPCDefinition ogreBarbarian = ogreTemplate.Clone();
            CreatureClassEngine.ApplyClassToDefinition(ogreBarbarian, ClassRegistry.GetClass("Barbarian"), 1);
            ok &= ProgressionCheck(ctx, "ogre barbarian 1 definition HP: 33 (CON 17, elite array, CRE-058) + averaged d12 6 + CON 3 (CRE-041)", ogreBarbarian.BaseHitDieHP, 42);
            var ogreGo = new GameObject("ClassProgressionScenario_ogre_barbarian");
            CharacterController ogreCc = ogreGo.AddComponent<CharacterController>();
            try
            {
                ctx.Gm.InitializeNPCFromDefinition(ogreCc, ogreBarbarian, new Vector2Int(-61, -61), null, null);
                ok &= ProgressionCheck(ctx, "ogre barbarian 1 spawned TotalMaxHP (Toughness once)", ogreCc.Stats.TotalMaxHP, 42);
                ok &= ProgressionCheck(ctx, "ogre barbarian 1 spawned at full HP", ogreCc.Stats.CurrentHP, 42);
            }
            finally
            {
                if (ctx.Gm != null && ctx.Gm.Grid != null)
                    ctx.Gm.Grid.ClearCreatureOccupancy(ogreCc);
                UnityEngine.Object.DestroyImmediate(ogreGo);
            }
            return ok;
        }

        // ── Creature BAB and base saves: racial HD plus class levels (CRE-004) ──

        /// <summary>
        /// A creature's BAB and base saves are its racial Hit Dice by its type's progressions plus its class levels by the
        /// class tables (MM p.290, PHB p.59, the same CharacterStats sum a PC uses; CRE-004). Database NPCs spawned by the
        /// game: the orc warrior's Hit Die is a warrior level (MM p.310: BAB +1, Fort +2) and it attacks the dummy at the
        /// MM's +4 (MM p.203; greataxe stand-in for the falchion, as in rules/npc-proficiency); the gnoll (2 humanoid HD,
        /// good Fort: BAB +1, Fort +3, MM p.130), bugbear (3 HD, good Ref: BAB +2, Ref +3, MM p.29) and ogre (4 giant HD
        /// behind its Warrior stand-in: BAB +3, Fort +4, MM p.199) use their racial HD; the human paladin 5 uses the
        /// paladin table (BAB +5, Fort +4, PHB p.43). In the dummy's turn, DMG-table-style class levels are applied with
        /// CreatureClassEngine and spawned through InitializeNPCFromDefinition off the grid: a goblin adept 1 replaces the
        /// goblin's Hit Die (MM p.290: BAB +0, Will +2, DMG p.108), a hobgoblin warrior 3 has 3 HD (BAB +3), and an ogre
        /// barbarian 4 with the MM's ability scores matches its MM p.199 stat block (8 HD, BAB +7, Fort +12, Ref +2,
        /// Will +2); a human given rogue 4 has the same BAB and base saves as a PC rogue 4 (PHB p.50). Before the fix
        /// every spawn used the type's progression over all HD: orc BAB +0 and Fort +0, gnoll Fort +0, bugbear Ref +1,
        /// paladin BAB +3 and Fort +1, ogre barbarian 4 BAB +6 and Fort +5.
        /// </summary>
        private static ScenarioDef CreatureProgression()
        {
            return Rules("rules/creature-progression", "Spawned creatures add racial-HD and class BAB and saves (MM p.290, p.310; PHB p.59; CRE-004)")
                .Covers("CRE-004", "MM p.290", "MM p.310", "MM p.199", "MM p.203", "MM p.130", "MM p.29", "MM p.117", "MM p.250", "MM p.63", "PHB p.59", "PHB p.43", "DMG p.108", "DMG p.97", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("dummy", ActorSource.Stats(() => FighterOfRace("Dummy", "Human")), 10, 10, Control.Scripted)
                .Npc("orc", "orc_warrior", 11, 10, Control.Scripted)
                .Npc("gnoll", "gnoll", 16, 4, Control.Idle)
                .Npc("bugbear", "bugbear", 16, 7, Control.Idle)
                .Npc("ogre", "ogre", 4, 15, Control.Idle)
                .Npc("paladin", "human_paladin", 16, 16, Control.Idle)
                .Tweak("dummy", SturdyDummy)
                .Initiative("orc", "dummy", "gnoll", "bugbear", "ogre", "paladin")
                .Turn("orc", 1, Step.Attack("dummy"))
                .Turn("dummy", 1, Step.Assert("Class levels applied to MM creatures give the MM and class-table BAB and saves", CreatureProgressionChecks))
                .Expect("Every class-level check holds", Expect.AssertsPass())
                .Expect("Orc warrior: 1 HD, all warrior: BAB +1, base Fort +2, Ref +0, Will +0 (MM p.203, p.310)", v => ActorProgression(v, "orc", 1, 0, 1, 2, 0, 0))
                .Expect("The orc's greataxe attack is the MM's +4 at BAB +1 (MM p.203)", v => SingleWeaponAttackMod(v, "orc", "greataxe", 4, 1))
                .Expect("Gnoll: 2 racial HD, good Fort: BAB +1, base Fort +3, Ref +0, Will +0 (MM p.130)", v => ActorProgression(v, "gnoll", 2, 2, 1, 3, 0, 0))
                .Expect("Bugbear: 3 racial HD, good Ref: BAB +2, base Fort +1, Ref +3, Will +1 (MM p.29)", v => ActorProgression(v, "bugbear", 3, 3, 2, 1, 3, 1))
                .Expect("Ogre: 4 giant HD: BAB +3, base Fort +4, Ref +1, Will +1 (MM p.199)", v => ActorProgression(v, "ogre", 4, 4, 3, 4, 1, 1))
                .Expect("Human paladin 5: BAB +5, base Fort +4, Ref +1, Will +1 (PHB p.43)", v => ActorProgression(v, "paladin", 5, 0, 5, 4, 1, 1))
                .Build();
        }

        /// <summary>
        /// A template is added to a creature once (MM p.291, p.293; CRE-001). Through the game's encounter spawn
        /// (SetupEnemyEncounter -> BuildEncounterDefinitionForSpawn -> CreatureTemplateRegistry.ApplyTemplatesClone):
        /// the human warrior skeleton has Dex 13 and 1 HD (MM p.226), the bugbear zombie 6 HD, Str 17 and Dex 10
        /// (MM p.267), the factory-built werewolf its database statistics, and the fiendish wolf, whose fiendish
        /// template is a request applied at spawn, the statistics of one application to the base wolf (MM p.108). Two
        /// registry passes, as the dungeon spawner plus the encounter spawn make, change nothing. Before the fix the spawn applied
        /// the factory templates again: skeleton Dex 15, zombie 12 HD, the werewolf's animal stats added twice.
        /// </summary>
        private static ScenarioDef TemplateAppliedOnce()
        {
            return Rules("rules/template-applied-once", "Spawned templated creatures carry each template once (MM p.226, p.267, p.291, p.293; CRE-001)")
                .Covers("CRE-001", "MM p.226", "MM p.267", "MM p.291", "MM p.293", "MM p.108", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("dummy", ActorSource.Stats(() => Fighter("Dummy", 1)), 10, 10, Control.Scripted)
                .Npc("skeleton", "skeleton_human_warrior", 16, 4, Control.Idle)
                .Npc("zombie", "zombie_bugbear", 16, 8, Control.Idle)
                .Npc("werewolf", "werewolf", 16, 12, Control.Idle)
                .Npc("fwolf", "fiendish_wolf", 16, 16, Control.Idle)
                .Initiative("dummy", "skeleton", "zombie", "werewolf", "fwolf")
                .Turn("dummy", 1, Step.Assert("Every spawned templated creature shows one application of its template", ctx =>
                {
                    bool ok = true;
                    CharacterStats skel = ctx.Get("skeleton").Stats;
                    ok &= ProgressionCheck(ctx, "human warrior skeleton Dex (MM p.226)", skel.DEX, 13);
                    ok &= ProgressionCheck(ctx, "human warrior skeleton HD (MM p.226)", skel.GetHitDice(), 1);
                    CharacterStats zombie = ctx.Get("zombie").Stats;
                    ok &= ProgressionCheck(ctx, "bugbear zombie HD (MM p.267)", zombie.GetHitDice(), 6);
                    ok &= ProgressionCheck(ctx, "bugbear zombie Str (MM p.267)", zombie.STR, 17);
                    ok &= ProgressionCheck(ctx, "bugbear zombie Dex (MM p.267)", zombie.DEX, 10);
                    NPCDefinition wereDef = NPCDatabase.Get("werewolf");
                    CharacterStats were = ctx.Get("werewolf").Stats;
                    ok &= ProgressionCheck(ctx, "werewolf Str = factory value", were.STR, wereDef.STR);
                    ok &= ProgressionCheck(ctx, "werewolf Dex = factory value", were.DEX, wereDef.DEX);
                    ok &= ProgressionCheck(ctx, "werewolf HD = factory value", were.GetHitDice(), wereDef.HitDice);
                    // Expected fiendish wolf: the base wolf with the fiendish template applied once (MM p.108), built
                    // independently of the fiendish_wolf entry the spawn uses.
                    NPCDefinition fwolfOnce = NPCDatabase.Get("wolf_pack_hunter").Clone();
                    fwolfOnce.AppliedTemplateIds = new List<string> { "fiendish" };
                    fwolfOnce = CreatureTemplateRegistry.ApplyTemplatesClone(fwolfOnce);
                    CharacterStats fwolf = ctx.Get("fwolf").Stats;
                    ok &= ProgressionCheck(ctx, "fiendish wolf Str = one application to the base wolf", fwolf.STR, fwolfOnce.STR);
                    ok &= ProgressionCheck(ctx, "fiendish wolf Dex = one application to the base wolf", fwolf.DEX, fwolfOnce.DEX);
                    ok &= ProgressionCheck(ctx, "fiendish wolf Cha = one application to the base wolf", fwolf.CHA, fwolfOnce.CHA);
                    // The dungeon path: DungeonEncounterSpawner applies the templates, then the encounter spawn passes
                    // the result through the registry again; the second pass must change nothing (CRE-001).
                    NPCDefinition dungeonPath = CreatureTemplateRegistry.ApplyTemplatesClone(
                        CreatureTemplateRegistry.ApplyTemplatesClone(NPCDatabase.Get("fiendish_wolf")));
                    ok &= ProgressionCheck(ctx, "fiendish wolf Str after two registry passes (dungeon path)", dungeonPath.STR, fwolfOnce.STR);
                    ok &= ProgressionCheck(ctx, "fiendish wolf Cha after two registry passes (dungeon path)", dungeonPath.CHA, fwolfOnce.CHA);
                    NPCDefinition zombieDungeon = CreatureTemplateRegistry.ApplyTemplatesClone(
                        CreatureTemplateRegistry.ApplyTemplatesClone(NPCDatabase.Get("zombie_bugbear")));
                    ok &= ProgressionCheck(ctx, "bugbear zombie HD after two registry passes (dungeon path)", zombieDungeon.HitDice, 6);
                    ctx.Note("template-applied-once skeleton-dex=" + skel.DEX + " zombie-hd=" + zombie.GetHitDice()
                             + " werewolf-str=" + were.STR + " fwolf-cha=" + fwolf.CHA);
                    return ok;
                }))
                .Expect("Every template is applied once at spawn", Expect.AssertsPass())
                .Build();
        }

        /// <summary>
        /// The creature IDs of the Summon Monster lists (PHB p.287) spawn their own Monster Manual creatures (CRE-003).
        /// Before the fix a summon alias registered last replaced badger, riding_dog, owl, raven and giant_bee with
        /// clones of dire_badger, dog, eagle and the Large dire_bat. Through the encounter spawn the five plain entries
        /// match MM p.268, p.272, p.277, p.278 and p.284 (size, HD, hp, Str, Dex, natural armor, first natural attack);
        /// through the game's summon spawn (GameManager.SpawnSummonedCreature, called through the harness partial with the
        /// party fighter as caster) the celestial owl, badger, giant bee and riding dog, the fiendish raven and Summon
        /// Nature's Ally I's plain owl keep their base creature's size, HD and attacks, join the caster's team, carry the
        /// template's alignment and smite, and are despawned again. Template-dependent figures (Str, Con, hp) are left to
        /// CRE-008. PCs and NPCs share this path.
        /// </summary>
        private static ScenarioDef SummonCreatureEntries()
        {
            return Rules("rules/summon-creature-entries", "Summon-list IDs spawn their own MM creatures, not alias clones (MM p.268, p.272, p.277, p.278, p.284; CRE-003)")
                .Covers("CRE-003", "MM p.268", "MM p.272", "MM p.277", "MM p.278", "MM p.284", "PHB p.287", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("dummy", ActorSource.Stats(() => Fighter("Dummy", 1)), 10, 10, Control.Scripted)
                .Npc("badger", "badger", 16, 4, Control.Idle)
                .Npc("ridingdog", "riding_dog", 16, 7, Control.Idle)
                .Npc("owl", "owl", 16, 10, Control.Idle)
                .Npc("raven", "raven", 16, 12, Control.Idle)
                .Npc("bee", "giant_bee", 16, 14, Control.Idle)
                .Initiative("dummy", "badger", "ridingdog", "owl", "raven", "bee")
                .Turn("dummy", 1, Step.Assert("The summon-list IDs spawn their own MM stat blocks, plain and templated", ctx =>
                {
                    bool ok = true;
                    // Encounter spawn of the plain entries.
                    ok &= SummonEntryCheck(ctx, "badger (MM p.268)", ctx.Get("badger").Stats, SizeCategory.Small, 1, 6, 8, 17, 1, "Claw", 2);
                    ok &= SummonEntryCheck(ctx, "riding dog (MM p.272)", ctx.Get("ridingdog").Stats, SizeCategory.Medium, 2, 13, 15, 15, 4, "Bite", 6);
                    ok &= SummonEntryCheck(ctx, "owl (MM p.277)", ctx.Get("owl").Stats, SizeCategory.Tiny, 1, 4, 4, 17, 2, "Talons", 4);
                    ok &= SummonEntryCheck(ctx, "raven (MM p.278)", ctx.Get("raven").Stats, SizeCategory.Tiny, 1, 1, 1, 15, 0, "Claws", 2);
                    ok &= SummonEntryCheck(ctx, "giant bee (MM p.284)", ctx.Get("bee").Stats, SizeCategory.Medium, 3, 13, 11, 14, 2, "Sting", 4);
                    // The summon definition path, with each option's template.
                    ok &= SummonOptionCheck(ctx, 1, false, "Owl", "celestial", SizeCategory.Tiny, 1, "Talons", 4, 17);
                    ok &= SummonOptionCheck(ctx, 1, false, "Badger", "celestial", SizeCategory.Small, 1, "Claw", 2, 17);
                    ok &= SummonOptionCheck(ctx, 1, false, "Raven", "fiendish", SizeCategory.Tiny, 1, "Claws", 2, null);
                    ok &= SummonOptionCheck(ctx, 2, false, "Giant Bee", "celestial", SizeCategory.Medium, 3, "Sting", 4, 14);
                    ok &= SummonOptionCheck(ctx, 2, false, "Riding Dog", "celestial", SizeCategory.Medium, 2, "Bite", 6, 15);
                    ok &= SummonOptionCheck(ctx, 1, true, "Owl", null, SizeCategory.Tiny, 1, "Talons", 4, 17);
                    ctx.Note("summon-creature-entries owl-size=" + ctx.Get("owl").Stats.CurrentSizeCategory
                             + " bee-hd=" + ctx.Get("bee").Stats.GetHitDice() + " badger-hp=" + ctx.Get("badger").Stats.MaxHP);
                    return ok;
                }))
                .Expect("Every summon-list ID spawns its own MM creature", Expect.AssertsPass())
                .Build();
        }

        /// <summary>Checks a spawned creature's size, HD, max hp, Str, Dex (each when given), natural armor and first natural attack.</summary>
        private static bool SummonEntryCheck(ScenarioContext ctx, string what, CharacterStats s, SizeCategory size, int hd,
            int? hp, int? str, int? dex, int? naturalArmor, string attackName, int attackDice)
        {
            var bad = new List<string>();
            if (s.CurrentSizeCategory != size) bad.Add("size " + s.CurrentSizeCategory + " (want " + size + ")");
            if (s.GetHitDice() != hd) bad.Add("HD " + s.GetHitDice() + " (want " + hd + ")");
            if (hp.HasValue && s.MaxHP != hp.Value) bad.Add("hp " + s.MaxHP + " (want " + hp.Value + ")");
            if (str.HasValue && s.STR != str.Value) bad.Add("Str " + s.STR + " (want " + str.Value + ")");
            if (dex.HasValue && s.DEX != dex.Value) bad.Add("Dex " + s.DEX + " (want " + dex.Value + ")");
            if (naturalArmor.HasValue && s.NaturalArmorBonus != naturalArmor.Value) bad.Add("natural armor " + s.NaturalArmorBonus + " (want " + naturalArmor.Value + ")");
            NaturalAttackDefinition first = s.NaturalAttacks != null && s.NaturalAttacks.Count > 0 ? s.NaturalAttacks[0] : null;
            if (first == null || first.Name != attackName || first.DamageDice != attackDice)
                bad.Add("attack " + (first == null ? "none" : first.Name + " 1d" + first.DamageDice) + " (want " + attackName + " 1d" + attackDice + ")");
            if (bad.Count == 0)
                return true;
            ctx.Note("summon-creature-entries mismatch: " + what + ": " + string.Join(", ", bad));
            return false;
        }

        /// <summary>
        /// Spawns a summon option's creature off the grid through the game's own GameManager.SpawnSummonedCreature (harness
        /// wrapper), checks its base creature's figures, team, alignment and template smite, then despawns it.
        /// </summary>
        private static bool SummonOptionCheck(ScenarioContext ctx, int listLevel, bool naturesAlly, string displayName, string templateId,
            SizeCategory size, int hd, string attackName, int attackDice, int? dex)
        {
            string what = (naturesAlly ? "SNA " : "SM ") + listLevel + " " + displayName;
            // A wizard is unrestricted by alignment (PHB p.287), so every option is offered.
            CharacterStats wizard = new CharacterStats("Scenario Wizard", 1, "Wizard", 10, 10, 10, 10, 10, 10, 0, 0, 0, 6, 1, 0, 6, 1, 8);
            SummonMonsterOption option = SummonMonsterLists.GetFilteredOptionsForListLevel(listLevel, wizard, naturesAlly)
                .FirstOrDefault(o => o.DisplayName == displayName);
            if (option == null || option.TemplateId != templateId)
            {
                ctx.Note("summon-creature-entries mismatch: " + what + ": option " + (option == null ? "missing" : "template " + option.TemplateId));
                return false;
            }
            // The game's own summon spawn, with the scenario's party fighter as the caster, off the grid.
            CharacterController caster = ctx.Get("dummy");
            CharacterController cc = ctx.Gm.Harness_SpawnSummonedCreature(caster, new Vector2Int(-60, -60), option);
            if (cc == null || cc.Stats == null)
            {
                ctx.Note("summon-creature-entries mismatch: " + what + ": SpawnSummonedCreature returned no creature");
                return false;
            }
            try
            {
                bool ok = SummonEntryCheck(ctx, what, cc.Stats, size, hd, null, null, dex, null, attackName, attackDice);
                var bad = new List<string>();
                if (cc.Team != caster.Team) bad.Add("team " + cc.Team + " (want the caster's " + caster.Team + ")");
                Alignment al = cc.Stats.CharacterAlignment;
                if (templateId == "celestial" && !AlignmentHelper.IsGood(al)) bad.Add("alignment " + al + " (want good)");
                if (templateId == "fiendish" && !AlignmentHelper.IsEvil(al)) bad.Add("alignment " + al + " (want evil)");
                // The template's smite (MM p.31, p.108) shows it was applied; a plain summon has neither.
                if (cc.Stats.HasTemplateSmiteEvil != (templateId == "celestial")) bad.Add("smite evil " + cc.Stats.HasTemplateSmiteEvil);
                if (cc.Stats.HasTemplateSmiteGood != (templateId == "fiendish")) bad.Add("smite good " + cc.Stats.HasTemplateSmiteGood);
                if (bad.Count > 0)
                {
                    ctx.Note("summon-creature-entries mismatch: " + what + ": " + string.Join(", ", bad));
                    ok = false;
                }
                return ok;
            }
            finally
            {
                ctx.Gm.Harness_DespawnSummon(cc);
            }
        }

        /// <summary>Passes when the traced actor has the Hit Dice, racial Hit Dice, BAB and base saves given.</summary>
        private static ExpectResult ActorProgression(TraceView v, string key, int hd, int racialHd, int bab, int fort, int reflex, int will)
        {
            TraceEvent a = v.Of("actor").FirstOrDefault(e => e.Str("key") == key);
            if (a == null) return ExpectResult.Fail("no actor event for " + key);
            string got = "HD " + a.Int("hd") + " (racial " + a.Int("racialHd") + "), BAB " + a.Int("bab")
                + ", base F/R/W " + a.Int("baseFort") + "/" + a.Int("baseRef") + "/" + a.Int("baseWill");
            return a.Int("hd") == hd && a.Int("racialHd") == racialHd && a.Int("bab") == bab
                   && a.Int("baseFort") == fort && a.Int("baseRef") == reflex && a.Int("baseWill") == will
                ? ExpectResult.Pass(got, a.Seq)
                : ExpectResult.Fail(got + "; expected HD " + hd + " (racial " + racialHd + "), BAB " + bab + ", base F/R/W " + fort + "/" + reflex + "/" + will, a.Seq);
        }

        /// <summary>Spawns <paramref name="def"/> off the grid through the game's spawn and checks HD, BAB and base and total saves.</summary>
        private static bool SpawnedProgressionCheck(ScenarioContext ctx, NPCDefinition def, string what, int hd, int bab,
            int fort, int reflex, int will, int? totalFort = null, int? totalRef = null, int? totalWill = null)
        {
            var go = new GameObject("CreatureProgressionScenario_" + what.Replace(' ', '_'));
            CharacterController cc = go.AddComponent<CharacterController>();
            try
            {
                ctx.Gm.InitializeNPCFromDefinition(cc, def, new Vector2Int(-60, -60), null, null);
                CharacterStats s = cc.Stats;
                bool ok = ProgressionCheck(ctx, what + " HD", s.GetHitDice(), hd);
                ok &= ProgressionCheck(ctx, what + " BAB", s.BaseAttackBonus, bab);
                ok &= ProgressionCheck(ctx, what + " base Fort", s.ClassFortSave, fort);
                ok &= ProgressionCheck(ctx, what + " base Ref", s.ClassRefSave, reflex);
                ok &= ProgressionCheck(ctx, what + " base Will", s.ClassWillSave, will);
                if (totalFort.HasValue)
                {
                    ok &= ProgressionCheck(ctx, what + " Fort", s.FortitudeSave, totalFort.Value);
                    ok &= ProgressionCheck(ctx, what + " Ref", s.ReflexSave, totalRef.Value);
                    ok &= ProgressionCheck(ctx, what + " Will", s.WillSave, totalWill.Value);
                }
                return ok;
            }
            finally
            {
                if (ctx.Gm != null && ctx.Gm.Grid != null)
                    ctx.Gm.Grid.ClearCreatureOccupancy(cc);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        /// <summary>A clone of <paramref name="npcId"/> given <paramref name="levels"/> levels of a class (the DMG-table spawn path).</summary>
        private static NPCDefinition WithClass(ScenarioContext ctx, string npcId, string className, int levels)
        {
            NPCDefinition template = NPCDatabase.Get(npcId);
            if (template == null)
            {
                ctx.Note("class-progression mismatch: " + npcId + " missing");
                return null;
            }
            NPCDefinition def = template.Clone();
            CreatureClassEngine.ApplyClassToDefinition(def, ClassRegistry.GetClass(className), levels);
            return def;
        }

        private static bool CreatureProgressionChecks(ScenarioContext ctx)
        {
            bool ok = true;
            NPCDefinition adept = WithClass(ctx, "goblin", "Adept", 1);
            ok &= adept != null && SpawnedProgressionCheck(ctx, adept, "goblin adept 1", 1, 0, 0, 0, 2, 1, 1, 1);

            NPCDefinition warrior = WithClass(ctx, "hobgoblin_warrior", "Warrior", 3);
            ok &= warrior != null && SpawnedProgressionCheck(ctx, warrior, "hobgoblin warrior 3", 3, 3, 3, 1, 1);

            NPCDefinition barbarian = WithClass(ctx, "ogre", "Barbarian", 4);
            if (barbarian != null)
            {
                // The MM ogre barbarian's ability scores (MM p.199), so its printed saves can be compared.
                barbarian.STR = 26; barbarian.DEX = 11; barbarian.CON = 18; barbarian.INT = 8; barbarian.WIS = 10; barbarian.CHA = 4;
            }
            ok &= barbarian != null && SpawnedProgressionCheck(ctx, barbarian, "ogre barbarian 4", 8, 7, 8, 2, 2, 12, 2, 2);

            NPCDefinition rogue = WithClass(ctx, "human_warrior", "Rogue", 4);
            ok &= rogue != null && SpawnedProgressionCheck(ctx, rogue, "human rogue 4 (PC rogue 4: BAB +3, +1/+4/+1)", 4, 3, 1, 4, 1);

            // The MM ghost and vampire samples are human fighter 5s under the template (MM p.117, p.250); the DMG row
            // "vampire, 5th-level human fighter" (DMG p.97, CR 7) names that sample and adds no levels.
            NPCDefinition vampire = NPCDatabase.Get("vampire");
            NPCDefinition ghost = NPCDatabase.Get("ghost");
            ok &= vampire != null && SpawnedProgressionCheck(ctx, vampire.Clone(), "vampire fighter 5 (MM p.250)", 5, 5, 4, 1, 1);
            ok &= ghost != null && SpawnedProgressionCheck(ctx, ghost.Clone(), "ghost fighter 5 (MM p.117)", 5, 5, 4, 1, 1);
            if (vampire != null)
            {
                NPCDefinition row = vampire.Clone();
                ok &= ProgressionCheck(ctx, "DMG row vampire, 5th-level fighter: levels added",
                    CreatureClassEngine.ApplyEncounterClassLevel(row, ClassRegistry.GetClass("Fighter"), 5), 0);
                ok &= SpawnedProgressionCheck(ctx, row, "DMG row vampire, 5th-level fighter", 5, 5, 4, 1, 1);
            }

            // Dire animals: good Will beside the animal's good Fort and Ref (MM p.63-65). The Lion's Shield's dire lion
            // spawns through this same spawn since CRE-005 (GameManager.SpawnItemSummon; rules/lion-shield-summon).
            NPCDefinition wolf = NPCDatabase.Get("dire_wolf");
            ok &= wolf != null && SpawnedProgressionCheck(ctx, wolf.Clone(), "dire wolf (MM p.65)", 6, 4, 5, 5, 5, 8, 7, 6);
            NPCDefinition lion = NPCDatabase.Get("dire_lion");
            ok &= lion != null && SpawnedProgressionCheck(ctx, lion.Clone(), "dire lion (MM p.63)", 8, 6, 6, 6, 6, 9, 8, 7);

            ok &= ProgressionCheck(ctx, "goblin template still 1 HD", NPCDatabase.Get("goblin").HitDice, 1);
            ok &= ProgressionCheck(ctx, "ogre template still 4 HD", NPCDatabase.Get("ogre").HitDice, 4);
            return ok;
        }

        // ── Spell save DCs (SPL-001) ────────────────────────────────────

        private const string SpellDcNotePrefix = "spell-dc expect ";

        /// <summary>
        /// SPL-001: one save DC rule (SpellSaveDCRules) for every cast path. PHB p.177: DC = 10 + the spell's level for
        /// the casting class + INT for a wizard, CHA for a sorcerer or bard, WIS for a cleric; PHB p.100: Spell Focus +1
        /// for its school. Two real casts, whose combat log prints the DC ("... vs DC N"): the Quick Start wizard (Elara,
        /// INT 17; a Ui actor, so the PC pipeline, with Charm Person prepared in place of Enlarge Person) casts Charm Person
        /// (Sor/Wiz/Brd 1, Enchantment, Will negates, PHB p.209) at a goblin, and neutral_mage_test (Wizard 3, INT 16,
        /// WIS 14) casts Daze (Sor/Wiz/Brd 0, PHB p.217) at the Quick Start cleric through the NPC cast executor. The
        /// Quick Start sorcerer (Kael, CHA 17, WIS 13; given Spell Focus (Enchantment), since character creation never
        /// sets the school, CHR-021, and Charm Person in place of Mage Armor) is Scripted, so he casts Charm Person at
        /// the first goblin through the NPC cast executor too (refused before SPL-123, when SpellcastingComponent.CanCast
        /// read the empty legacy slot view of a spontaneous caster), and his logged save must use DC 15. The Ui driver
        /// casts only from prepared slots, so the Assert step resolves his and the bard's (Lyric, CHA 16, WIS 10) Charm
        /// Person, and the evil_acolyte_test cleric's (Cleric 3, WIS 16, INT 12, CHA 13) Hold Person (Clr 2, Sor/Wiz 3,
        /// Will negates), through SpellCaster.Cast, the resolver the PC and NPC single-target pipelines share. Before SPL-001
        /// SpellCaster.Cast used WIS for every non-wizard: Kael's DC was 13 and Lyric's 11; now 15 (10 + 1 + CHA 3 +
        /// Spell Focus 1) and 14. The Assert step also checks the handler DC helper (GameManager.GetSpellSaveDC, used by
        /// every GameManager spell handler): with the wizard's Hold Person as the pending cast and Heighten to 5th as the
        /// pending metamagic it gives 10 + 5 + INT (PHB p.95), and a spell that is not the pending cast keeps level 3.
        /// </summary>
        private static ScenarioDef SpellSaveDc()
        {
            return Rules("rules/spell-save-dc", "Spell save DCs use the casting class's key ability and Spell Focus on every cast path (PHB p.177, p.100; SPL-001)")
                .Covers("SPL-001", "SPL-123", "PHB p.177", "PHB p.100", "PHB p.209", "PHB p.217", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("sorc", ActorSource.QuickStart("Sorcerer"), 6, 10, Control.Scripted)
                .Pc("bard", ActorSource.QuickStart("Bard"), 6, 12, Control.Idle)
                .Pc("wizard", ActorSource.QuickStart("Wizard"), 5, 11, Control.Ui)
                .Pc("cleric", ActorSource.QuickStart("Cleric"), 4, 13, Control.Idle)
                .Npc("mage", "neutral_mage_test", 9, 11, Control.Scripted)
                .Npc("acolyte", "evil_acolyte_test", 9, 13, Control.Idle)
                .Npc("gob1", "goblin", 8, 10, Control.Idle)
                .Npc("gob2", "goblin", 8, 12, Control.Idle)
                .Tweak("sorc", c =>
                {
                    c.Stats.SpellFocusSchool = "Enchantment";
                    SpontaneousCastingData known = c.Spellcasting != null ? c.Spellcasting.SpontaneousData : null;
                    if (known != null && known.SpellsKnownByLevel[1] != null)
                    {
                        known.SpellsKnownByLevel[1].Remove(DND35e.Identifiers.SpellNames.MAGE_ARMOR);
                        known.LearnSpell(DND35e.Identifiers.SpellNames.CHARM_PERSON, 1);
                    }
                })
                .Tweak("wizard", c =>
                {
                    SpellcastingComponent sc = c.Spellcasting;
                    if (sc == null || sc.SpellSlots == null)
                        return;
                    foreach (SpellSlot slot in sc.SpellSlots)
                        if (slot != null && slot.PreparedSpell != null && slot.PreparedSpell.SpellId == DND35e.Identifiers.SpellNames.ENLARGE_PERSON)
                        {
                            slot.PreparedSpell = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.CHARM_PERSON).Clone();
                            break;
                        }
                })
                .Initiative("sorc", "wizard", "mage", "bard", "cleric", "acolyte", "gob1", "gob2")
                .Turn("sorc", 1,
                    Step.Assert("Each class's DC uses its key ability and level (PHB p.177) and Spell Focus (PHB p.100)", SpellDcChecks),
                    Step.Cast(DND35e.Identifiers.SpellNames.CHARM_PERSON, "gob1"))
                .Turn("wizard", 1, Step.Cast(DND35e.Identifiers.SpellNames.CHARM_PERSON, "gob2"))
                .Turn("mage", 1, Step.Cast(DND35e.Identifiers.SpellNames.DAZE, "cleric"))
                .Expect("Every DC check holds", Expect.AssertsPass())
                .Expect("The PC wizard's Charm Person and the NPC wizard's Daze ran", Expect.All(
                    Expect.StepStatus("wizard", 1, "Cast", 0, "done"),
                    Expect.StepStatus("mage", 1, "Cast", 0, "done")))
                .Expect("The Quick Start sorcerer casts a known spell through the NPC cast executor (SPL-123)", Expect.StepStatus("sorc", 1, "Cast", 0, "done"))
                .Expect("Each logged save rolls against the caster's own DC: 10 + class level + INT for both wizards, + CHA and Spell Focus for the sorcerer (PHB p.177, p.100)", v =>
                {
                    List<TraceEvent> notes = v.Of("note").Where(e => (e.Str("text") ?? "").StartsWith(SpellDcNotePrefix, StringComparison.Ordinal)).ToList();
                    if (notes.Count == 0)
                        return ExpectResult.Inconclusive("no expected DC was recorded");
                    var got = new List<string>();
                    foreach (TraceEvent note in notes)
                    {
                        string body = note.Str("text").Substring(SpellDcNotePrefix.Length);
                        int eq = body.LastIndexOf('=');
                        int bar = body.IndexOf('|');
                        string name = body.Substring(0, bar);
                        string spellName = body.Substring(bar + 1, eq - bar - 1);
                        int expected = int.Parse(body.Substring(eq + 1));
                        var r = new System.Text.RegularExpressions.Regex(System.Text.RegularExpressions.Regex.Escape(name + " casts " + spellName + "!") + @"[\s\S]*?vs DC (\d+)");
                        TraceEvent log = v.Of("log").FirstOrDefault(e => r.IsMatch(e.Str("text") ?? ""));
                        if (log == null)
                            return ExpectResult.Inconclusive("no " + spellName + " save logged for " + name);
                        int dc = int.Parse(r.Match(log.Str("text")).Groups[1].Value);
                        if (dc != expected)
                            return ExpectResult.Fail(name + " DC " + dc + ", expected " + expected, log.Seq, note.Seq);
                        got.Add(name + " " + dc);
                    }
                    return ExpectResult.Pass(string.Join(", ", got));
                })
                .Build();
        }

        // ── Spontaneous casters on the NPC cast executor (SPL-123) ────────

        /// <summary>
        /// SPL-123: a spontaneous caster casts any spell it knows by spending a slot of that level (PHB p.54 sorcerer,
        /// p.28 bard), and a dragon of a spellcasting age casts as a sorcerer (MM p.69). Three Scripted casters take the
        /// NPC cast executor (TryNPCPerformSpellCast, whose availability check is SpellcastingComponent.CanCast): the Quick
        /// Start sorcerer (Kael, Sorcerer 3 in the Quick Start party) casts Magic Missile at a goblin in round 1 and Daze at another in round 2,
        /// the Quick Start bard (Lyric, Bard 3) casts Charm Person at a third, and a juvenile red dragon (sorcerer caster
        /// level 3, GameManager.NPCSetup's innate Sorcerer entry) casts Shield on itself. Before SPL-123 CanCast read the
        /// legacy slot view, empty for a spontaneous caster, so every one of these casts was refused. Each 1st-level cast
        /// must spend exactly one 1st-level slot of SpontaneousData (the Assert steps after the casts), and the dragon must
        /// then have the Shield effect.
        /// </summary>
        private static ScenarioDef NpcCastSpontaneous()
        {
            return Rules("rules/npc-cast-spontaneous", "Sorcerers, bards and spellcasting dragons cast their known spells through the NPC cast executor (PHB p.54, p.28; MM p.69; SPL-123)")
                .Covers("SPL-123", "PHB p.54", "PHB p.28", "MM p.69", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("sorc", ActorSource.QuickStart("Sorcerer"), 5, 10, Control.Scripted)
                .Pc("bard", ActorSource.QuickStart("Bard"), 5, 12, Control.Scripted)
                .Npc("gob1", "goblin", 8, 9, Control.Idle)
                .Npc("gob2", "goblin", 8, 12, Control.Idle)
                .Npc("gob3", "goblin", 8, 14, Control.Idle)
                .Npc("dragon", "dragon_red_juvenile", 14, 11, Control.Scripted)
                .Initiative("sorc", "bard", "dragon", "gob1", "gob2", "gob3")
                .Turn("sorc", 1,
                    Step.Assert("Kael is a spontaneous caster with every 1st-level slot unspent", ctx => SpontaneousSlotsSpent(ctx, "sorc", 0)),
                    Step.Cast(DND35e.Identifiers.SpellNames.MAGIC_MISSILE, "gob1"),
                    Step.Assert("Magic Missile spent one 1st-level slot", ctx => SpontaneousSlotsSpent(ctx, "sorc", 1)))
                .Turn("sorc", 2, Step.Cast(DND35e.Identifiers.SpellNames.DAZE, "gob3"))
                .Turn("bard", 1,
                    Step.Cast(DND35e.Identifiers.SpellNames.CHARM_PERSON, "gob2"),
                    Step.Assert("Charm Person spent one 1st-level bard slot", ctx => SpontaneousSlotsSpent(ctx, "bard", 1)))
                .Turn("dragon", 1,
                    Step.Cast(DND35e.Identifiers.SpellNames.SHIELD, "dragon"),
                    Step.Assert("Shield spent one 1st-level slot and protects the dragon", ctx =>
                    {
                        bool spent = SpontaneousSlotsSpent(ctx, "dragon", 1);
                        GameManager gm = GameManager.Instance;
                        bool shielded = gm != null && gm.HasActiveShieldSpellForAI(ctx.Get("dragon"));
                        ctx.Note("npc-cast-spontaneous dragon Shield active: " + shielded);
                        return spent && shielded;
                    }))
                .Expect("Every cast step ran on the NPC cast executor", Expect.All(
                    Expect.StepStatus("sorc", 1, "Cast", 0, "done"),
                    Expect.StepStatus("sorc", 2, "Cast", 0, "done"),
                    Expect.StepStatus("bard", 1, "Cast", 0, "done"),
                    Expect.StepStatus("dragon", 1, "Cast", 0, "done")))
                .Expect("Each cast spent its slot from the caster's spontaneous slots", Expect.AssertsPass())
                .Build();
        }

        /// <summary>
        /// AI-037 since SPL-123: an AI-run (Control.Ai) red dragon of a spellcasting age (MM p.69) faces the idle Quick
        /// Start party from 8 squares away. Once SPL-123 let the NPC cast executor accept a dragon's known spells, the
        /// dragon turn's cast-first step (AIService.ExecuteDragonTurn) could spend every turn on a cantrip, in place of its
        /// breath weapon or full attack. Since batch 15 step 9 (CRE-016) the young red (caster level 1) knows four cantrips
        /// plus Shield and Magic Missile and the juvenile (caster level 3) more 1st-level spells. Since batch 15 step 14
        /// (AI-037 narrowed) the dragon weighs its best spell, its breath and its melee in expected hit points each turn
        /// (AIService.ChooseBreathOption, traced as a DragonChoice row) in place of the cast-first guard: it casts only a spell
        /// worth more than both others. Each must breathe within <paramref name="rounds"/> rounds, never cast a 0-level spell,
        /// and every turn's choice must agree with its own values (a cast only in a turn that chose Spell). Not a rules test
        /// (this is AI choice), so the expectations read the trace only: the dragon's "cast" events (filtered by its actor
        /// key), the breath weapon's log line and the decision trace's DragonChoice rows.
        /// </summary>
        private static ScenarioDef DragonAiBreathNotCantrip(string id, string npcId, int rounds)
        {
            return Rules(id, "An AI-run spellcasting dragon weighs spell, breath and melee, breathes and never spends its turn on a cantrip (AI-037, SPL-123)")
                .Covers("AI-037", "SPL-123", "MM p.69", "batch 15 step 14")
                .MaxRounds(rounds)
                .Pc("fighter", ActorSource.QuickStart("Fighter"), 4, 8, Control.Idle)
                .Pc("rogue", ActorSource.QuickStart("Rogue"), 4, 10, Control.Idle)
                .Pc("cleric", ActorSource.QuickStart("Cleric"), 4, 12, Control.Idle)
                .Pc("wizard", ActorSource.QuickStart("Wizard"), 4, 14, Control.Idle)
                .Npc("dragon", npcId, 12, 10, Control.Ai)
                .Initiative("dragon", "fighter", "rogue", "cleric", "wizard")
                .Expect("The dragon's turns are AI turns", Expect.Controller("dragon", "ai"))
                .Expect("The dragon casts no 0-level spell (AI-037)", Expect.None("cast", e => e.Str("by") == "dragon" && e.Int("level") == 0))
                .Expect("The dragon breathes within " + rounds + " rounds (AI-037)", v =>
                {
                    List<TraceEvent> breaths = v.Log(@"unleashes a \d+-ft (cone|line) of");
                    int casts = v.Of("cast").Count(e => e.Str("by") == "dragon");
                    if (breaths.Count > 0)
                        return ExpectResult.Pass(breaths.Count + " breath(s), first in round " + breaths[0].Round + "; " + casts + " cast(s)", breaths[0].Seq);
                    if (ScenarioChecks.IsDownSnapshot(v.Final("dragon")))
                        return ExpectResult.Inconclusive("the dragon was dropped");
                    return ExpectResult.Fail("no breath in " + rounds + " rounds; " + casts + " cast(s)");
                })
                .Expect("Each turn's choice agrees with its spell, breath and melee values, and it casts only in a turn that chose Spell (batch 15 step 14)", v =>
                {
                    var rows = global::AiDecisionTrace.Ring.Concat(global::AiDecisionTrace.OpenRecords)
                        .SelectMany(t => t.Decisions.Where(d => d.Site == "DragonChoice").Select(d => (t.Round, d))).ToList();
                    if (rows.Count == 0)
                        return global::AiDecisionTrace.Enabled
                            ? ExpectResult.Fail("no DragonChoice row in the decision trace")
                            : ExpectResult.Inconclusive("the decision trace is off");
                    var values = new System.Text.RegularExpressions.Regex(@"^spell ([\d.]+) .*breath ([\d.]+).*melee ([\d.]+)");
                    var parts = new List<string>();
                    foreach (var (round, d) in rows)
                    {
                        System.Text.RegularExpressions.Match m = values.Match(d.Reason ?? "");
                        if (!m.Success)
                            return ExpectResult.Fail("round " + round + ": unreadable values [" + d.Reason + "]");
                        float Num(int g) => float.Parse(m.Groups[g].Value, System.Globalization.CultureInfo.InvariantCulture);
                        string want = AIService.ChooseBreathOption(Num(1), Num(2), Num(3)).ToString();
                        // The trace rounds to 0.01: a tie after rounding may have gone either way.
                        float top = Math.Max(Num(1), Math.Max(Num(2), Num(3)));
                        bool tie = (Num(1) == top ? 1 : 0) + (Num(2) == top ? 1 : 0) + (Num(3) == top ? 1 : 0) >= 2;
                        if (d.Chosen != want && !tie)
                            return ExpectResult.Fail("round " + round + ": chose " + d.Chosen + ", its values give " + want + " [" + d.Reason + "]");
                        parts.Add("r" + round + " " + d.Chosen + " [" + d.Reason + "]");
                    }
                    foreach (TraceEvent cast in v.Of("cast").Where(e => e.Str("by") == "dragon"))
                        if (!rows.Any(r => r.Round == cast.Round && r.d.Chosen == "Spell"))
                            return ExpectResult.Fail("round " + cast.Round + ": cast " + cast.Str("spell") + " in a turn that did not choose Spell", cast.Seq);
                    return ExpectResult.Pass(string.Join(" | ", parts));
                })
                .Build();
        }

        // ── 0-level spells per day (SPL-138) ─────────────────────────────

        /// <summary>
        /// SPL-138: 0-level spells are spells per day like any other level (PHB p.52 Table 3-16 sorcerer, p.55 Table 3-18
        /// wizard; PHB p.177's example wizard prepares detect magic twice and casts it once). One cast spends one, on
        /// every path: the Quick Start wizard (Ui, the PC pipeline) has Daze in one of its four cantrip slots; the Quick
        /// Start sorcerer (Scripted, the NPC cast executor, spontaneous) has one 0-level spell left today; the
        /// neutral_mage_test (Scripted NPC wizard, Daze prepared in its four cantrip slots) has three of them already
        /// spent. Each casts Daze in round 1, which spends its last Daze, and tries again in round 2, which must be
        /// refused. Before SPL-138 the round-2 casts went off and no 0-level slot was ever spent.
        /// </summary>
        private static ScenarioDef ZeroLevelSpellsPerDay()
        {
            return Rules("rules/zero-level-spells-per-day", "0-level spells are spent like any other spell per day, on the PC and NPC paths (PHB p.52, p.55, p.177; SPL-138)")
                .Covers("SPL-138", "PHB p.52", "PHB p.55", "PHB p.177", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("wizard", ActorSource.QuickStart("Wizard"), 5, 10, Control.Ui)
                .Pc("sorc", ActorSource.QuickStart("Sorcerer"), 5, 12, Control.Scripted)
                .Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 3)), 5, 14, Control.Idle)
                .Npc("gob1", "goblin", 9, 10, Control.Idle)
                .Npc("gob2", "goblin", 9, 12, Control.Idle)
                .Npc("mage", "neutral_mage_test", 10, 15, Control.Scripted)
                .Tweak("wizard", PrepareOneDaze)
                .Tweak("sorc", c =>
                {
                    // One 0-level spell left today.
                    SpellcastingComponent sc = c.Spellcasting;
                    if (sc != null && sc.IsSpontaneousCaster)
                        sc.SpontaneousData.SlotsRemaining[0] = 1;
                })
                .Tweak("mage", c =>
                {
                    // Three of its four prepared Dazes already cast today.
                    SpellcastingComponent sc = c.Spellcasting;
                    if (sc == null || sc.SpellSlots == null)
                        return;
                    int spent = 0;
                    foreach (SpellSlot slot in sc.SpellSlots)
                        if (spent < 3 && slot != null && slot.Level == 0 && slot.PreparedSpell != null && !slot.IsUsed)
                        {
                            slot.IsUsed = true;
                            spent++;
                        }
                    sc.SyncPreparedSpellsFromSlots();
                })
                .Initiative("wizard", "sorc", "mage", "fighter", "gob1", "gob2")
                .Turn("wizard", 1,
                    Step.Assert("The wizard's four cantrip slots are unspent", ctx => ZeroLevelLeft(ctx, "wizard", 4)),
                    Step.Cast(DND35e.Identifiers.SpellNames.DAZE, "gob1"),
                    Step.Assert("Daze on the PC path spent one cantrip slot", ctx => ZeroLevelLeft(ctx, "wizard", 3)))
                .Turn("wizard", 2,
                    Step.Assert("The PC combat menu no longer offers the spent Daze", ctx => DazeOffered(ctx, "wizard") == false),
                    Step.Cast(DND35e.Identifiers.SpellNames.DAZE, "gob1"))
                .Turn("sorc", 1,
                    Step.Assert("The sorcerer has one 0-level spell left", ctx => ZeroLevelLeft(ctx, "sorc", 1)),
                    Step.Cast(DND35e.Identifiers.SpellNames.DAZE, "gob2"),
                    Step.Assert("Daze on the NPC executor spent the sorcerer's last 0-level spell", ctx => ZeroLevelLeft(ctx, "sorc", 0)))
                .Turn("sorc", 2,
                    Step.Assert("No list offers the sorcerer's Daze with its 0-level spells spent", ctx => DazeOffered(ctx, "sorc") == false),
                    Step.Cast(DND35e.Identifiers.SpellNames.DAZE, "gob2"))
                .Turn("mage", 1,
                    Step.Assert("The NPC wizard has one unspent Daze slot", ctx => ZeroLevelLeft(ctx, "mage", 1)),
                    Step.Cast(DND35e.Identifiers.SpellNames.DAZE, "fighter"),
                    Step.Assert("Daze on the NPC executor spent the NPC wizard's last cantrip slot", ctx => ZeroLevelLeft(ctx, "mage", 0)))
                .Turn("mage", 2,
                    Step.Assert("The AI candidate list no longer offers the NPC wizard's spent Daze", ctx => DazeOffered(ctx, "mage") == false),
                    Step.Cast(DND35e.Identifiers.SpellNames.DAZE, "fighter"))
                .Expect("Each caster's round-1 Daze is cast", Expect.All(
                    Expect.StepStatus("wizard", 1, "Cast", 0, "done"),
                    Expect.StepStatus("sorc", 1, "Cast", 0, "done"),
                    Expect.StepStatus("mage", 1, "Cast", 0, "done")))
                .Expect("With its last Daze spent, each caster's round-2 Daze is refused (SPL-138)", Expect.All(
                    Expect.StepStatus("wizard", 2, "Cast", 0, "refused"),
                    Expect.StepStatus("sorc", 2, "Cast", 0, "refused"),
                    Expect.StepStatus("mage", 2, "Cast", 0, "refused")))
                .Expect("Each cast spent one 0-level spell per day", Expect.AssertsPass())
                .Build();
        }

        /// <summary>
        /// SPL-138, AI candidate list (AIService.SelectSpell reads SpellcastingComponent.GetCastablePreparedSpells): an
        /// AI-run neutral_mage_test (Wizard 3 whose only prepared spells are Daze in its four cantrip slots, PHB p.55)
        /// faces the idle Quick Start party (3 HD humanoids, Daze-eligible, PHB p.217) for 6 rounds. It casts Daze
        /// exactly four times, once per prepared slot (one per round in every seed run), and casts nothing after the
        /// fourth, because the candidate list is then empty; before SPL-138 it could cast Daze every round, so the
        /// scenario fails on the old code. AI choice, so the expectation reads only the AI caster's "cast" events (filtered by its actor key).
        /// </summary>
        private static ScenarioDef ZeroLevelSpellsAi()
        {
            return Rules("rules/zero-level-spells-ai", "An AI-run caster's candidate list drops a 0-level spell once its slots are spent (SPL-138)")
                .Covers("SPL-138", "PHB p.55", "AI.md 7.3")
                .MaxRounds(6)
                .Pc("fighter", ActorSource.QuickStart("Fighter"), 4, 8, Control.Idle)
                .Pc("rogue", ActorSource.QuickStart("Rogue"), 4, 10, Control.Idle)
                .Pc("cleric", ActorSource.QuickStart("Cleric"), 4, 12, Control.Idle)
                .Pc("wizard", ActorSource.QuickStart("Wizard"), 4, 14, Control.Idle)
                .Npc("mage", "neutral_mage_test", 9, 11, Control.Ai)
                .Initiative("mage", "fighter", "rogue", "cleric", "wizard")
                .Expect("The mage's turns are AI turns", Expect.Controller("mage", "ai"))
                .Expect("The mage casts Daze exactly four times, once per prepared slot, and nothing after the fourth (SPL-138)", v =>
                {
                    List<TraceEvent> casts = v.Of("cast").Where(e => e.Str("by") == "mage").ToList();
                    List<TraceEvent> dazes = casts.Where(e => e.Str("spell") == DND35e.Identifiers.SpellNames.DAZE).ToList();
                    if (dazes.Count > 4)
                        return ExpectResult.Fail(dazes.Count + " Daze casts from four prepared slots", dazes[4].Seq);
                    if (dazes.Count < 4)
                        return ExpectResult.Fail("only " + dazes.Count + " Daze cast(s) from four prepared slots in 6 rounds", dazes.Select(e => e.Seq).ToArray());
                    TraceEvent after = casts.FirstOrDefault(e => e.Seq > dazes[3].Seq);
                    if (after != null)
                        return ExpectResult.Fail("the mage cast " + after.Str("spell") + " after its last Daze slot was spent", after.Seq);
                    return ExpectResult.Pass("4 Daze casts, the last in round " + dazes[3].Round + "; no cast after it", dazes[3].Seq);
                })
                .Build();
        }

        /// <summary>
        /// SPL-138 review: backing out of a threatened cast at the AoO prompt refunds the spell it spent, for a prepared
        /// and a spontaneous caster alike (the PC pipeline's Cancel answer: the cast never happens). The PC pipeline
        /// spends the spell before the prompt (ConsumePendingSpellSlot, then ResolveSpellcastProvocation), and
        /// RestoreSpellcastResourceSnapshot gives it back: a prepared slot's IsUsed flag for the Quick Start wizard, the
        /// spells-per-day counter for the Quick Start sorcerer (both Ui). Each casts Daze while a goblin threatens it,
        /// cancels and keeps its 0-level count, then casts defensively, which spends one whether or not the
        /// Concentration check succeeds (PHB p.170: a failed defensive casting loses the spell). Before the fix the
        /// sorcerer lost a 0-level spell on Cancel. The goblins act first so they are not flat-footed and threaten
        /// (PHB p.137).
        /// </summary>
        private static ScenarioDef ZeroLevelSpellsAoOCancel()
        {
            return Rules("rules/zero-level-spells-aoo-cancel", "Cancelling a threatened cast at the AoO prompt refunds the 0-level spell for prepared and spontaneous casters (SPL-138)")
                .Covers("SPL-138", "PHB p.52", "PHB p.55", "PHB p.170", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("wizard", ActorSource.QuickStart("Wizard"), 5, 10, Control.Ui)
                .Pc("sorc", ActorSource.QuickStart("Sorcerer"), 5, 13, Control.Ui)
                .Npc("gob1", "goblin", 6, 10, Control.Idle)
                .Npc("gob2", "goblin", 6, 13, Control.Idle)
                .Tweak("wizard", PrepareOneDaze)
                .Tweak("sorc", c =>
                {
                    // Two 0-level spells left today.
                    SpellcastingComponent sc = c.Spellcasting;
                    if (sc != null && sc.IsSpontaneousCaster)
                        sc.SpontaneousData.SlotsRemaining[0] = 2;
                })
                .Initiative("gob1", "gob2", "wizard", "sorc")
                .Turn("wizard", 1,
                    Step.Assert("The wizard's four cantrip slots are unspent", ctx => ZeroLevelLeft(ctx, "wizard", 4)),
                    Step.Cast(DND35e.Identifiers.SpellNames.DAZE, "gob1"),
                    Step.AnswerAoO(AoOAnswer.Cancel),
                    Step.Assert("Cancelling at the AoO prompt refunded the wizard's cantrip slot", ctx => ZeroLevelLeft(ctx, "wizard", 4) && DazeOffered(ctx, "wizard")),
                    Step.Cast(DND35e.Identifiers.SpellNames.DAZE, "gob1"),
                    Step.AnswerAoO(AoOAnswer.Defensive),
                    Step.Assert("Casting defensively spent the wizard's cantrip slot", ctx => ZeroLevelLeft(ctx, "wizard", 3)))
                .Turn("sorc", 1,
                    Step.Assert("The sorcerer has two 0-level spells left", ctx => ZeroLevelLeft(ctx, "sorc", 2)),
                    Step.Cast(DND35e.Identifiers.SpellNames.DAZE, "gob2"),
                    Step.AnswerAoO(AoOAnswer.Cancel),
                    Step.Assert("Cancelling at the AoO prompt refunded the sorcerer's 0-level spell", ctx => ZeroLevelLeft(ctx, "sorc", 2) && DazeOffered(ctx, "sorc")),
                    Step.Cast(DND35e.Identifiers.SpellNames.DAZE, "gob2"),
                    Step.AnswerAoO(AoOAnswer.Defensive),
                    Step.Assert("Casting defensively spent one of the sorcerer's 0-level spells", ctx => ZeroLevelLeft(ctx, "sorc", 1)))
                .Expect("The wizard's and the sorcerer's turns are Ui turns", Expect.All(
                    Expect.Controller("wizard", "ui"),
                    Expect.Controller("sorc", "ui")))
                .Expect("Each caster answered Cancel, then Cast Defensively, at the AoO prompt", Expect.All(
                    Expect.StepStatus("wizard", 1, "AnswerAoO", 0, "done"),
                    Expect.StepStatus("wizard", 1, "AnswerAoO", 1, "done"),
                    Expect.StepStatus("sorc", 1, "AnswerAoO", 0, "done"),
                    Expect.StepStatus("sorc", 1, "AnswerAoO", 1, "done")))
                .Expect("Every check ran", Expect.All(
                    Expect.StepStatus("wizard", 1, "Assert", 2, "done"),
                    Expect.StepStatus("sorc", 1, "Assert", 2, "done")))
                .Expect("Only the defensive cast was resolved: one threatened cast per caster, cast defensively", v =>
                {
                    foreach (string k in new[] { "wizard", "sorc" })
                    {
                        List<TraceEvent> tc = v.Of("threatened_cast").Where(e => e.Str("by") == k).ToList();
                        if (tc.Count != 1)
                            return ExpectResult.Fail(k + " has " + tc.Count + " threatened casts, expected 1", tc.Select(e => e.Seq).ToArray());
                        if (!tc[0].Bool("defensive"))
                            return ExpectResult.Fail(k + "'s threatened cast was not defensive", tc[0].Seq);
                    }
                    return ExpectResult.Pass("one defensive threatened cast each");
                })
                .Expect("A cancelled cast spent nothing and a defensive one spent one 0-level spell, for both casters", Expect.AssertsPass())
                .Build();
        }

        /// <summary>Puts Daze in <paramref name="c"/>'s first cantrip slot only (the Quick Start wizard does not prepare it).</summary>
        private static void PrepareOneDaze(CharacterController c)
        {
            SpellcastingComponent sc = c.Spellcasting;
            if (sc == null || sc.SpellSlots == null)
                return;
            bool placed = false;
            foreach (SpellSlot slot in sc.SpellSlots)
            {
                if (slot == null || slot.Level != 0)
                    continue;
                if (!placed)
                {
                    slot.PreparedSpell = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.DAZE).Clone();
                    placed = true;
                }
                else if (slot.PreparedSpell != null && slot.PreparedSpell.SpellId == DND35e.Identifiers.SpellNames.DAZE)
                {
                    slot.PreparedSpell = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.DETECT_MAGIC).Clone();
                }
            }
            sc.SyncPreparedSpellsFromSlots();
        }

        /// <summary>
        /// Whether any availability path still offers <paramref name="key"/>'s Daze: the PC combat menu's 0-level list
        /// (GetPreparedSpellsByLevel, prepared casters), the PC menu and AI candidate list (GetCastablePreparedSpells),
        /// the NPC executor's check (CanCast) or the character sheet's (CanCastSpell); notes each (SPL-138).
        /// </summary>
        private static bool DazeOffered(ScenarioContext ctx, string key)
        {
            CharacterController c = ctx.Get(key);
            SpellcastingComponent sc = c != null ? c.Spellcasting : null;
            SpellData daze = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.DAZE);
            if (sc == null || daze == null)
                return true;
            bool menu0 = !sc.IsSpontaneousCaster && sc.GetPreparedSpellsByLevel(0).Any(s => s != null && s.SpellId == daze.SpellId);
            bool castable = sc.GetCastablePreparedSpells().Any(s => s != null && s.SpellId == daze.SpellId);
            bool canCast = sc.CanCast(daze);
            bool sheet = sc.CanCastSpell(daze);
            ctx.Note("zero-level " + key + " Daze offered: level-0 menu " + menu0 + ", castable list " + castable + ", CanCast " + canCast + ", CanCastSpell " + sheet);
            return menu0 || castable || canCast || sheet;
        }

        /// <summary>
        /// True when <paramref name="key"/> has <paramref name="expected"/> 0-level spells left today (spontaneous:
        /// SpontaneousData; prepared: unspent 0-level slots); notes the counts (SPL-138).
        /// </summary>
        private static bool ZeroLevelLeft(ScenarioContext ctx, string key, int expected)
        {
            CharacterController c = ctx.Get(key);
            SpellcastingComponent sc = c != null ? c.Spellcasting : null;
            if (sc == null)
            {
                ctx.Note("zero-level " + key + " has no SpellcastingComponent");
                return false;
            }
            int left = sc.IsSpontaneousCaster ? sc.SpontaneousData.GetSlotsRemaining(0) : sc.GetSlotsRemaining(0);
            int max = sc.IsSpontaneousCaster ? sc.SpontaneousData.GetMaxSlots(0) : sc.GetMaxSlots(0);
            ctx.Note("zero-level " + key + " 0-level spells left " + left + "/" + max + ", expected " + expected);
            return left == expected;
        }

        /// <summary>
        /// True when <paramref name="key"/> is a spontaneous caster whose 1st-level slots are its maximum less
        /// <paramref name="spent"/>; notes the counts.
        /// </summary>
        private static bool SpontaneousSlotsSpent(ScenarioContext ctx, string key, int spent)
        {
            CharacterController c = ctx.Get(key);
            SpellcastingComponent sc = c != null ? c.Spellcasting : null;
            if (sc == null || !sc.IsSpontaneousCaster)
            {
                ctx.Note("npc-cast-spontaneous " + key + " is not a spontaneous caster");
                return false;
            }
            int max = sc.SpontaneousData.GetMaxSlots(1);
            int left = sc.SpontaneousData.GetSlotsRemaining(1);
            ctx.Note("npc-cast-spontaneous " + key + " (" + sc.SpontaneousData.CasterClassName + " CL " + sc.SpontaneousData.CasterLevel
                + ") 1st-level slots " + left + "/" + max + ", expected " + (max - spent));
            return max > spent && left == max - spent;
        }

        // ── Save bonuses (CHR-018) ──────────────────────────────────────

        private const string SaveBonusNotePrefix = "save-bonus expect ";

        /// <summary>
        /// Batch 12 step 10 (D13, SPL-018; PHB p.177): a natural 1 on a saving throw always fails and a natural 20 always
        /// succeeds, on every save path. <paramref name="natural"/> 1: every save d20 is forced to 1 and the two targets
        /// get +30 on every save; 20: forced to 20 and -30. The Quick Start wizard (Ui, the PC cast path; Charm Person
        /// prepared in place of Enlarge Person) charms the orc, the enchanter (Scripted, the NPC cast path,
        /// evil_enchanter_test) charms the hero (PHB p.209: humanoid, Will negates), and before its cast the wizard's
        /// Assert step poisons the hero (CharacterController.ApplyPoison, medium spider venom: the hand-rolled poison save
        /// that now goes through SaveRollRules too). With a natural 1 both are charmed and the poison's initial save fails
        /// at +30; with a natural 20 neither is charmed and the poison save succeeds at -30. Before the step every one of
        /// these saves compared the total with the DC only.
        /// </summary>
        private static ScenarioDef SaveNatural(int natural)
        {
            bool one = natural == 1;
            int tweak = one ? 30 : -30;
            string id = one ? "rules/save-natural-one" : "rules/save-natural-twenty";
            string title = one
                ? "A natural 1 on a save always fails, even at +30: PC and NPC casts and a poison save (PHB p.177; D13, SPL-018)"
                : "A natural 20 on a save always succeeds, even at -30: PC and NPC casts and a poison save (PHB p.177; D13, SPL-018)";
            string note = one ? @"\(natural 1\)" : @"\(natural 20\)";
            return Rules(id, title)
                .Covers("SPL-018", "PHB p.177", "PHB p.209", "DMG p.296", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("wizard", ActorSource.QuickStart("Wizard"), 6, 10, Control.Ui)
                .Pc("hero", ActorSource.Stats(() => Fighter("Sure Hero", 4)), 6, 12, Control.Idle)
                .Npc("orc", "orc_warrior", 10, 10, Control.Idle)
                .Npc("enchanter", "evil_enchanter_test", 11, 12, Control.Scripted)
                .Tweak("wizard", PrepareCharmPersonForEnlarge)
                .Tweak("hero", c => c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, tweak, "scenario save tweak"))
                .Tweak("orc", c => c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, tweak, "scenario save tweak"))
                .Force(20, natural, SpellCaster.SavingThrowContext, -1)
                .Force(20, natural, "Poison initial Fort save", 1)
                .Initiative("wizard", "enchanter", "hero", "orc")
                .Turn("wizard", 1,
                    Step.Assert("The hero is exposed to medium spider venom (Fort DC 12, MM p.289; DMG p.296)", ctx =>
                    {
                        ctx.Get("hero").ApplyPoison("medium_spider_poison");
                        return true;
                    }),
                    Step.Cast(DND35e.Identifiers.SpellNames.CHARM_PERSON, "orc"),
                    Step.EndTurn())
                .Turn("enchanter", 1, Step.Cast(DND35e.Identifiers.SpellNames.CHARM_PERSON, "hero"), Step.EndTurn())
                .Expect("Both Charm Person casts ran", v =>
                    v.Log("casts Charm Person").Count >= 2
                        ? ExpectResult.Pass(v.Log("casts Charm Person").Count + " casts logged")
                        : ExpectResult.Fail(v.Log("casts Charm Person").Count + " Charm Person casts logged"))
                .Expect(one ? "The orc (Will +30, PC cast) is charmed by a natural 1 (PHB p.177)" : "The orc (Will -30, PC cast) resists with a natural 20 (PHB p.177)", v =>
                {
                    JsonObj orc = v.Final("orc");
                    if (orc == null) return ExpectResult.Fail("no final snapshot");
                    return HasCond(orc, "Charmed") == one
                        ? ExpectResult.Pass("orc charmed " + one)
                        : ExpectResult.Fail("orc conds " + string.Join(",", (orc.Get("conds") as List<string>) ?? new List<string>()));
                })
                .Expect(one ? "The hero (Will +30, NPC cast) is charmed by a natural 1 (PHB p.177; PC_NPC_PARITY)" : "The hero (Will -30, NPC cast) resists with a natural 20 (PHB p.177; PC_NPC_PARITY)", v =>
                {
                    JsonObj hero = v.Final("hero");
                    if (hero == null) return ExpectResult.Fail("no final snapshot");
                    return HasCond(hero, "Charmed") == one
                        ? ExpectResult.Pass("hero charmed " + one)
                        : ExpectResult.Fail("hero conds " + string.Join(",", (hero.Get("conds") as List<string>) ?? new List<string>()));
                })
                .Expect(one ? "The poison's initial save fails at +30 on a natural 1, and says so" : "The poison's initial save succeeds at -30 on a natural 20, and says so", v =>
                {
                    string want = @"Initial save: d20\(" + natural + @"\) \+ -?\d+ = -?\d+ " + (one ? "FAIL" : "SUCCESS") + " " + note;
                    List<TraceEvent> lines = v.Log(want);
                    return lines.Count == 1
                        ? ExpectResult.Pass(lines[0].Str("text"), lines[0].Seq)
                        : ExpectResult.Fail(lines.Count + " poison save lines match " + want);
                })
                .Expect("The spell saves' log lines name the natural roll that decided them", v =>
                {
                    List<TraceEvent> lines = v.Log(note);
                    return lines.Count >= 3
                        ? ExpectResult.Pass(lines.Count + " lines name it")
                        : ExpectResult.Fail("only " + lines.Count + " log lines match " + note + " (the poison line and the two Charm Person saves expected)");
                })
                .Build();
        }

        /// <summary>The Quick Start wizard prepares Charm Person in its Enlarge Person slot (PHB p.209).</summary>
        private static void PrepareCharmPersonForEnlarge(CharacterController c)
        {
            SpellcastingComponent sc = c.Spellcasting;
            if (sc == null || sc.SpellSlots == null)
                return;
            foreach (SpellSlot slot in sc.SpellSlots)
                if (slot != null && slot.PreparedSpell != null && slot.PreparedSpell.SpellId == DND35e.Identifiers.SpellNames.ENLARGE_PERSON)
                {
                    slot.PreparedSpell = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.CHARM_PERSON).Clone();
                    break;
                }
        }

        /// <summary>
        /// Batch 12 step 10 (AI-006; PHB p.134, MM p.126): a monster's ranged touch attack uses the spell ranged touch
        /// attack's terms (SpellCaster.SpellTouchAttack and TouchAttackAC), so a natural 1 always misses. The gibbering
        /// mouther (AI, its free-action spittle at the start of its turn, AIService.TryExecuteRangedSpecialAttack) has its
        /// base attack bonus raised to +30, and its spittle's d20 is forced to 1: it misses the fighter 15 ft away, whose
        /// touch AC a +30 bonus beats on any other roll. Before the step the roll was d20 + BAB + Dex against 10 + Dex +
        /// size, with no natural 1 or 20, so it hit.
        /// </summary>
        private static ScenarioDef AiRangedTouchNaturalOne()
        {
            return Rules("rules/ai-ranged-touch-natural-one", "A monster's ranged touch attack misses on a natural 1, even at +30 (PHB p.134; MM p.126; AI-006)")
                .Covers("AI-006", "PHB p.134", "PHB p.136", "MM p.126", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Npc("mouther", "gibbering_mouther", 10, 10, Control.Ai)
                .Pc("hero", ActorSource.Stats(() => Fighter("Spat At", 4)), 13, 10, Control.Idle)
                .Tweak("mouther", c => c.Stats.BaseAttackBonusOverride = 30)
                .Force(20, 1, AIService.SpecialRangedTouchContext, 1)
                .Initiative("mouther", "hero")
                .Expect("The mouther spat at the hero, and the natural 1 missed at +30", v =>
                {
                    List<TraceEvent> misses = v.Log("Spittle misses!");
                    return misses.Count == 1
                        ? ExpectResult.Pass(misses[0].Str("text"), misses[0].Seq)
                        : ExpectResult.Fail(misses.Count + " spittle misses logged" + (v.Log("Spittle hits").Count > 0 ? " (it hit)" : ""));
                })
                .Expect("No spittle hit landed", v =>
                    v.Log("Spittle hits").Count == 0 ? ExpectResult.Pass("no hit") : ExpectResult.Fail(v.Log("Spittle hits").Count + " spittle hits"))
                .Build();
        }

        /// <summary>
        /// CHR-018: the one save modifier (CharacterStats.GetSaveTotal and SaveRules) applies every save bonus source on
        /// the real cast path. Four Stats party actors each make a Will save against Daze (Sor/Wiz/Brd 0, Enchantment
        /// (Compulsion), Will negates, PHB p.217) cast by its own neutral_mage_test (Wizard 3) through the NPC cast
        /// executor (SpellCaster.Cast, the resolver the PC and NPC single-target pipelines share): a human paladin 3 with
        /// CHA 16 (Divine Grace +3 on all saves, PHB p.44), a halfling fighter 4 (+1 racial on all saves, PHB p.20), an elf
        /// fighter 4 (+2 racial against enchantment spells or effects, PHB p.16) and a dwarf fighter 4 (+2 racial against
        /// spells, PHB p.15). Before CHR-018 none of these was added. The paladin's Assert step records each expected Will
        /// modifier from its parts (WIS modifier + base save + the one bonus), independently of SaveRules, after checking
        /// that no other save bonus is on the actor; then it exposes the dwarf to Medium Spider Venom through
        /// CharacterController.ApplyPoison, whose initial Fortitude save must carry the dwarf's +2 against poison. The same
        /// step checks the paladin's Aura of Courage (PHB p.44) through the live combatant list: the halfling, 2 squares
        /// (10 ft) from her, has +4 morale against fear (not +4 plus its own +2: morale bonuses do not stack, PHB p.171),
        /// the elf, 4 squares away, has nothing extra, and the paladin, immune to fear, is not frightened by
        /// GameManager.ApplyCondition. The last Expect matches each Daze log ("Target: NAME" ... "Roll: d20 + MOD") and the
        /// poison save line against the notes.
        /// </summary>
        private static ScenarioDef SaveBonuses()
        {
            string[] keys = { "paladin", "halfling", "elf", "dwarf" };
            return Rules("rules/save-bonuses", "Divine Grace, Aura of Courage and racial save bonuses reach the spell, poison and fear saves (PHB p.44, p.15-20; CHR-018)")
                .Covers("CHR-018", "PHB p.44", "PHB p.15", "PHB p.16", "PHB p.20", "PHB p.217", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("paladin", ActorSource.Stats(() => SaveBonusActor("Saving Paladin", "Paladin", 3, "Human", 16)), 5, 8, Control.Scripted)
                .Pc("halfling", ActorSource.Stats(() => SaveBonusActor("Saving Halfling", "Fighter", 4, "Halfling", 10)), 5, 10, Control.Idle)
                .Pc("elf", ActorSource.Stats(() => SaveBonusActor("Saving Elf", "Fighter", 4, "Elf", 10)), 5, 12, Control.Idle)
                .Pc("dwarf", ActorSource.Stats(() => SaveBonusActor("Saving Dwarf", "Fighter", 4, "Dwarf", 10)), 5, 14, Control.Idle)
                .Npc("mage1", "neutral_mage_test", 9, 8, Control.Scripted)
                .Npc("mage2", "neutral_mage_test", 9, 10, Control.Scripted)
                .Npc("mage3", "neutral_mage_test", 9, 12, Control.Scripted)
                .Npc("mage4", "neutral_mage_test", 9, 14, Control.Scripted)
                .Initiative("paladin", "mage1", "mage2", "mage3", "mage4", "halfling", "elf", "dwarf")
                .Turn("paladin", 1, Step.Assert("Each actor's Will modifier is its WIS + base save + its one bonus, the dwarf's poison save carries +2, and the Aura of Courage works", ctx =>
                {
                    var bonus = new Dictionary<string, int> { { "paladin", 3 }, { "halfling", 1 }, { "elf", 2 }, { "dwarf", 2 } };
                    bool ok = true;
                    foreach (string key in keys)
                    {
                        CharacterStats s = ctx.Get(key).Stats;
                        // EffectSaveBonus already includes the equipment luck bonus (luck blade, stone, robe).
                        int others = s.EffectiveResistanceSaveBonus + s.EffectiveCompetenceSaveBonus
                            + s.EffectSaveBonus(SavingThrowType.Will) + s.FeatWillBonus + s.ConditionWillModifier;
                        if (others != 0)
                        {
                            ctx.Note("save-bonus mismatch: " + key + " carries other save bonuses (" + others + ")");
                            ok = false;
                        }
                        ctx.Note(SaveBonusNotePrefix + "Daze|" + s.CharacterName + "=" + (s.WISMod + s.ClassWillSave + bonus[key]));
                    }
                    // Aura of Courage (PHB p.44): +4 morale against fear within 10 ft, the best morale bonus only.
                    CharacterStats halfling = ctx.Get("halfling").Stats;
                    int halflingFear = SaveRules.Modifier(halfling, SavingThrowType.Will, SaveContext.Fear);
                    int halflingWant = halfling.WISMod + halfling.ClassWillSave + 1 + 4;
                    if (halflingFear != halflingWant)
                    {
                        ctx.Note("save-bonus mismatch: halfling 10 ft from the paladin has Will " + halflingFear + " against fear, expected " + halflingWant);
                        ok = false;
                    }
                    CharacterStats elf = ctx.Get("elf").Stats;
                    int elfFear = SaveRules.Modifier(elf, SavingThrowType.Will, SaveContext.Fear);
                    if (elfFear != elf.WISMod + elf.ClassWillSave)
                    {
                        ctx.Note("save-bonus mismatch: elf 20 ft from the paladin has Will " + elfFear + " against fear, expected no bonus");
                        ok = false;
                    }
                    CharacterController paladin = ctx.Get("paladin");
                    GameManager.Instance.ApplyCondition(paladin, CombatConditionType.Frightened, 3, ctx.Get("mage1"));
                    if (GameManager.Instance.HasCondition(paladin, CombatConditionType.Frightened))
                    {
                        ctx.Note("save-bonus mismatch: the paladin 3 was frightened despite Aura of Courage");
                        ok = false;
                    }
                    ctx.Note("save-bonus aura: halfling fear Will " + CharacterStats.FormatMod(halflingFear) + ", elf " + CharacterStats.FormatMod(elfFear) + ", paladin frightened " + GameManager.Instance.HasCondition(paladin, CombatConditionType.Frightened));

                    CharacterController dwarf = ctx.Get("dwarf");
                    ctx.Note(SaveBonusNotePrefix + "Poison|" + dwarf.Stats.CharacterName + "=" + (dwarf.Stats.CONMod + dwarf.Stats.ClassFortSave + 2));
                    dwarf.ApplyPoison("medium_spider_poison");
                    return ok;
                }))
                .Turn("mage1", 1, Step.Cast(DND35e.Identifiers.SpellNames.DAZE, "paladin"))
                .Turn("mage2", 1, Step.Cast(DND35e.Identifiers.SpellNames.DAZE, "halfling"))
                .Turn("mage3", 1, Step.Cast(DND35e.Identifiers.SpellNames.DAZE, "elf"))
                .Turn("mage4", 1, Step.Cast(DND35e.Identifiers.SpellNames.DAZE, "dwarf"))
                .Expect("Every save-bonus check holds", Expect.AssertsPass())
                .Expect("All four Daze casts ran", Expect.All(
                    Expect.StepStatus("mage1", 1, "Cast", 0, "done"),
                    Expect.StepStatus("mage2", 1, "Cast", 0, "done"),
                    Expect.StepStatus("mage3", 1, "Cast", 0, "done"),
                    Expect.StepStatus("mage4", 1, "Cast", 0, "done")))
                .Expect("Each logged save uses the expected modifier: Divine Grace +3, halfling +1, elf +2 against enchantment, dwarf +2 against spells and poison", v =>
                {
                    List<TraceEvent> notes = v.Of("note").Where(e => (e.Str("text") ?? "").StartsWith(SaveBonusNotePrefix, StringComparison.Ordinal)).ToList();
                    if (notes.Count != 5)
                        return ExpectResult.Inconclusive(notes.Count + " expected modifiers recorded, not 5");
                    var poisonSave = new System.Text.RegularExpressions.Regex(@"Initial save: d20\(\d+\) \+ (-?\d+) = ");
                    var got = new List<string>();
                    foreach (TraceEvent note in notes)
                    {
                        string body = note.Str("text").Substring(SaveBonusNotePrefix.Length);
                        int bar = body.IndexOf('|');
                        int eq = body.LastIndexOf('=');
                        string what = body.Substring(0, bar);
                        string name = body.Substring(bar + 1, eq - bar - 1);
                        int expected = int.Parse(body.Substring(eq + 1));
                        System.Text.RegularExpressions.Regex r;
                        TraceEvent log;
                        if (what == "Daze")
                        {
                            r = new System.Text.RegularExpressions.Regex("Target: " + System.Text.RegularExpressions.Regex.Escape(name) + @"[\s\S]*?Roll: \d+ \+ (-?\d+) = ");
                            log = v.Of("log").FirstOrDefault(e => r.IsMatch(e.Str("text") ?? ""));
                        }
                        else
                        {
                            // The exposure and the save are separate log lines: the first save line after the exposure.
                            r = poisonSave;
                            TraceEvent exposure = v.Of("log").FirstOrDefault(e => (e.Str("text") ?? "").Contains(name + " is exposed to Medium Spider Venom"));
                            log = exposure == null ? null : v.Of("log").FirstOrDefault(e => e.Seq >= exposure.Seq && poisonSave.IsMatch(e.Str("text") ?? ""));
                        }
                        if (log == null)
                            return ExpectResult.Inconclusive("no " + what + " save logged for " + name);
                        int mod = int.Parse(r.Match(log.Str("text")).Groups[1].Value);
                        if (mod != expected)
                            return ExpectResult.Fail(name + " " + what + " save modifier " + mod + ", expected " + expected, log.Seq, note.Seq);
                        got.Add(name + " " + what + " " + CharacterStats.FormatMod(mod));
                    }
                    return ExpectResult.Pass(string.Join(", ", got));
                })
                .Build();
        }

        /// <summary>A save-bonus scenario actor: WIS 10, CHA as given, no feats; BAB through BaseAttackBonusOverride.</summary>
        private static CharacterStats SaveBonusActor(string name, string cls, int level, string race, int cha)
        {
            var s = new CharacterStats(
                name: name, level: level, characterClass: cls,
                str: 14, dex: 12, con: 14, wis: 10, intelligence: 10, cha: cha,
                bab: level, armorBonus: 0, shieldBonus: 0,
                damageDice: 8, damageCount: 1, bonusDamage: 0,
                baseSpeed: 6, atkRange: 1, baseHitDieHP: 8 * level, raceName: race);
            s.BaseAttackBonusOverride = level;
            return s;
        }

        /// <summary>
        /// SPL-002 and SPL-003: spell durations on both cast paths. The Quick Start cleric (Cleric 3, a Ui actor, so the PC
        /// pipeline; Silence prepared in its two non-domain 2nd-level slots) casts Silence (PHB p.279; Will negates) at a goblin
        /// in round 1 and again in round 2, while the first is still on: the Silence handler sets the target's flag and a
        /// tracked effect for 1 min./level (PHB p.279; owner ruling 2026-10-11, SPL-003: 30 rounds at CL 3, where the code
        /// used 1 round/level before), and the recast keeps the longer duration (the same spell does not stack) with the
        /// flag still on. The scenario runs until round 32, the first round after the recast's 30 rounds. The goblin gets a
        /// -30 save tweak so its Will save fails on every seed.
        /// evil_acolyte_test (Cleric 3; its prepared slots spawn empty, since its Daze is not a cleric spell, so Guidance is put
        /// into an empty orison slot) casts Guidance (PHB p.238: 1 minute) at the goblin beside it through the NPC cast
        /// executor: a generic tracked effect. Before SPL-002 Guidance set only the legacy rounds field and its effect started
        /// at 0 rounds and ended at the first round tick; before SPL-003 nothing ever ended the Silence flag, and the first
        /// version of the fix let a recast clear the flag it had just set. A scripted fighter's Assert step checks both every
        /// round: Guidance has 10 - (round - 1) rounds left (none from round 11), and Silence is on, flag and tracked effect together, for its
        /// duration from the round-2 recast and off after. The Silence handler (flag and tracked effect) runs on both single-target paths since batch 11 step 6 (the shared registry, SPL-054); this scenario casts it through the Ui path.
        /// </summary>
        private static ScenarioDef SpellDurations()
        {
            var def = Rules("rules/spell-durations", "Spells last their PHB duration on the PC and NPC cast paths, and Silence ends (PHB p.176; SPL-002, SPL-003)")
                .Covers("SPL-002", "SPL-003", "PHB p.176", "PHB p.238", "PHB p.279", "PC_NPC_PARITY")
                .MaxRounds(SpellDurationMaxRounds)
                .WallCap(300f)
                .Pc("cleric", ActorSource.QuickStart("Cleric"), 5, 10, Control.Ui)
                .Pc("fighter", ActorSource.QuickStart("Fighter"), 5, 12, Control.Scripted)
                .Npc("acolyte", "evil_acolyte_test", 12, 10, Control.Scripted)
                .Npc("gob2", "goblin", 13, 10, Control.Idle)
                .Npc("gob", "goblin", 14, 12, Control.Idle)
                .Tweak("cleric", c => PrepareTwice(c, 2, DND35e.Identifiers.SpellNames.SILENCE))
                .Tweak("acolyte", c => ReplacePrepared(c, null, DND35e.Identifiers.SpellNames.GUIDANCE))
                .Tweak("gob", c => c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, -30, "scenario save tweak"))
                .Initiative("cleric", "acolyte", "fighter", "gob2", "gob")
                .Turn("cleric", 1, Step.Cast(DND35e.Identifiers.SpellNames.SILENCE, "gob"))
                .Turn("acolyte", 1, Step.Cast(DND35e.Identifiers.SpellNames.GUIDANCE, "gob2"))
                .Turn("cleric", SpellDurationRecastRound, Step.Cast(DND35e.Identifiers.SpellNames.SILENCE, "gob"));
            for (int round = 1; round <= SpellDurationMaxRounds; round++)
            {
                int r = round;
                def = def.Turn("fighter", r, Step.Assert("Round " + r + ": Guidance and Silence have the rounds their durations give", ctx => SpellDurationCheck(ctx, r)));
            }

            return def
                .Expect("All three casts ran", Expect.All(
                    Expect.StepStatus("cleric", 1, "Cast", 0, "done"),
                    Expect.StepStatus("acolyte", 1, "Cast", 0, "done"),
                    Expect.StepStatus("cleric", SpellDurationRecastRound, "Cast", 0, "done")))
                .Expect("Every round's duration check holds (Guidance 1 minute through the NPC executor, PHB p.238; Silence 1 min./level through the PC pipeline, recast included)", Expect.AssertsPass())
                .Expect("A Silence recast while the first lasts keeps the flag on (SPL-003)", v =>
                {
                    TraceEvent recast = v.Of("note").FirstOrDefault(e => (e.Str("text") ?? "").StartsWith(SpellDurationNotePrefix + "silence recast", StringComparison.Ordinal));
                    return recast != null ? ExpectResult.Pass(recast.Str("text")) : ExpectResult.Fail("no note says the recast Silence is on");
                })
                .Expect("Silence ends 1 min./level (30 rounds at CL 3) after the recast: the flag and the tracked effect both go (SPL-003)", v =>
                {
                    TraceEvent ended = v.Of("note").FirstOrDefault(e => (e.Str("text") ?? "").StartsWith(SpellDurationNotePrefix + "silence ended", StringComparison.Ordinal));
                    return ended != null ? ExpectResult.Pass(ended.Str("text")) : ExpectResult.Fail("no note says Silence ended");
                })
                .Build();
        }

        private const int SpellDurationRecastRound = 2;
        /// <summary>The Quick Start cleric is CL 3, so Silence lasts 30 rounds (1 min./level); the last round checks it ended.</summary>
        private const int SpellDurationMaxRounds = SpellDurationRecastRound + 3 * SpellDurationRules.RoundsPerMinute;
        private const string SpellDurationNotePrefix = "spell-duration ";

        /// <summary>Prepares <paramref name="spellId"/> in the first two non-domain slots of <paramref name="level"/>.</summary>
        private static void PrepareTwice(CharacterController c, int level, string spellId)
        {
            SpellcastingComponent sc = c.Spellcasting;
            if (sc == null || sc.SpellSlots == null)
                return;
            int placed = 0;
            foreach (SpellSlot slot in sc.SpellSlots)
            {
                if (placed >= 2)
                    return;
                if (slot != null && slot.Level == level && !slot.IsDomainSlot)
                {
                    slot.PreparedSpell = SpellDatabase.GetSpell(spellId).Clone();
                    placed++;
                }
            }
        }

        /// <summary>
        /// Puts a clone of <paramref name="newId"/> into the first prepared slot that holds <paramref name="oldId"/> (null: the
        /// first empty slot of the spell's level, else the last regular slot of that level: since batch 15 step 6 an NPC's
        /// slots are filled by preference, so an NPC whose list leaves slots open no longer spawns with empty ones).
        /// </summary>
        private static void ReplacePrepared(CharacterController c, string oldId, string newId)
        {
            SpellcastingComponent sc = c.Spellcasting;
            if (sc == null || sc.SpellSlots == null)
                return;
            int level = SpellDatabase.GetSpell(newId).SpellLevel;
            foreach (SpellSlot slot in sc.SpellSlots)
                if (slot != null && (oldId == null
                        ? slot.PreparedSpell == null && slot.Level == level
                        : slot.PreparedSpell != null && slot.PreparedSpell.SpellId == oldId))
                {
                    slot.PreparedSpell = SpellDatabase.GetSpell(newId).Clone();
                    return;
                }
            if (oldId != null)
                return;
            SpellSlot regular = sc.SpellSlots.LastOrDefault(x => x != null && x.Level == level && !x.IsDomainSlot && !x.IsSpecialistSlot);
            if (regular != null)
                regular.PreparedSpell = SpellDatabase.GetSpell(newId).Clone();
        }

        /// <summary>The fighter's Assert step of <see cref="SpellDurations"/> in round <paramref name="round"/>.</summary>
        private static bool SpellDurationCheck(ScenarioContext ctx, int round)
        {
            bool ok = true;

            // Guidance through the NPC executor: cast in round 1, ticked at the start of every later round.
            StatusEffectManager gob2Effects = ctx.Get("gob2").StatusEffectManager;
            int guidanceLeft = gob2Effects != null && gob2Effects.HasEffect(DND35e.Identifiers.SpellNames.GUIDANCE)
                ? gob2Effects.GetRemainingRounds(DND35e.Identifiers.SpellNames.GUIDANCE) : 0;
            int guidanceExpected = Math.Max(0, SpellDurationRules.RoundsPerMinute - (round - 1));
            ctx.Note(SpellDurationNotePrefix + "round " + round + " guidance " + guidanceLeft + " (expected " + guidanceExpected + ")");
            if (guidanceLeft != guidanceExpected)
                ok = false;

            // Silence through the PC pipeline's handler: cast in round 1, recast in round 2 (the goblin's Will save always fails).
            CharacterController cleric = ctx.Get("cleric");
            CharacterController gob = ctx.Get("gob");
            SpellData silence = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.SILENCE);
            int silenceRounds = SpellCastingHelper.CalculateDuration(silence, SpellDurationRules.CasterLevelFor(cleric, silence));
            // SpellDurationMaxRounds assumes the Quick Start cleric's CL 3 (30 rounds); say so if that changes.
            if (silenceRounds != 3 * SpellDurationRules.RoundsPerMinute)
            {
                ctx.Note(SpellDurationNotePrefix + "silence lasts " + silenceRounds + " rounds, but MaxRounds assumes CL 3 ("
                    + (3 * SpellDurationRules.RoundsPerMinute) + " rounds); update SpellDurationMaxRounds");
                ok = false;
            }
            bool flag = gob.Stats.SilenceActive;
            bool tracked = gob.StatusEffectManager != null && gob.StatusEffectManager.HasEffect(DND35e.Identifiers.SpellNames.SILENCE);
            int trackedLeft = tracked ? gob.StatusEffectManager.GetRemainingRounds(DND35e.Identifiers.SpellNames.SILENCE) : 0;

            int lastCastRound = round >= SpellDurationRecastRound ? SpellDurationRecastRound : 1;
            bool expectedOn = round - lastCastRound < silenceRounds;
            ctx.Note(SpellDurationNotePrefix + "round " + round + " silence flag " + flag + " tracked " + tracked + " rounds left "
                + trackedLeft + " / flag " + gob.Stats.SilenceRoundsRemaining + " (duration " + silenceRounds + ", expected " + (expectedOn ? "on" : "off") + ")");
            if (flag != expectedOn || tracked != expectedOn)
                ok = false;

            if (round == SpellDurationRecastRound)
            {
                bool fresh = flag && tracked && trackedLeft == silenceRounds && gob.Stats.SilenceRoundsRemaining == silenceRounds;
                if (fresh)
                    ctx.Note(SpellDurationNotePrefix + "silence recast in round " + round + ": flag and tracked effect on, " + silenceRounds + " rounds");
                else
                    ok = false;
            }

            if (!expectedOn && !flag && !tracked)
                ctx.Note(SpellDurationNotePrefix + "silence ended by round " + round + ", " + silenceRounds + " rounds after the recast");
            return ok;
        }

        /// <summary>
        /// The Assert step of <see cref="SpellSaveDc"/>: the key ability SpellSaveDCRules picks for each live caster; the
        /// sorcerer's, bard's and acolyte's DCs through SpellCaster.Cast; and a note with each real caster's expected DC
        /// ("name|spell=DC") for the log expectation.
        /// </summary>
        private static bool SpellDcChecks(ScenarioContext ctx)
        {
            SpellData daze = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.DAZE);
            SpellData charm = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.CHARM_PERSON);
            SpellData hold = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.HOLD_PERSON);
            if (daze == null || charm == null || hold == null)
            {
                ctx.Note("spell-dc mismatch: Daze, Charm Person or Hold Person missing");
                return false;
            }

            bool ok = true;
            // Key ability and class spell level: arcane casters with Daze (Sor/Wiz/Brd 0), divine casters with
            // Hold Person at its cleric level (PHB p.177: "the spell level applicable to your class").
            var keyAbility = new[]
            {
                ("sorc", daze, "CHA", "Sorcerer"), ("bard", daze, "CHA", "Bard"), ("wizard", daze, "INT", "Wizard"),
                ("cleric", hold, "WIS", "Cleric"), ("mage", daze, "INT", "Wizard"), ("acolyte", hold, "WIS", "Cleric"),
            };
            foreach (var row in keyAbility)
            {
                SpellSaveDCBreakdown dc = SpellSaveDCRules.Explain(ctx.Get(row.Item1), row.Item2);
                int level = row.Item2.GetSpellLevelFor(row.Item4);
                if (dc.Ability != row.Item3 || dc.SpellLevel != level)
                {
                    ctx.Note("spell-dc mismatch: " + row.Item1 + " " + row.Item2.Name + " key ability " + dc.Ability + " level " + dc.SpellLevel
                        + ", expected " + row.Item3 + " level " + level);
                    ok = false;
                }
            }

            // Through the shared single-target resolver: caster, spell, target, key ability modifier, casting class.
            var resolved = new[]
            {
                ("sorc", charm, "gob1", ctx.Get("sorc").Stats.CHAMod, "Sorcerer"),
                ("bard", charm, "gob2", ctx.Get("bard").Stats.CHAMod, "Bard"),
                ("acolyte", hold, "bard", ctx.Get("acolyte").Stats.WISMod, "Cleric"),
            };
            foreach (var row in resolved)
            {
                CharacterController caster = ctx.Get(row.Item1);
                CharacterController target = ctx.Get(row.Item3);
                CharacterStats s = caster.Stats;
                int focus = FeatManager.GetSpellFocusDCBonus(s, row.Item2.School);
                int expected = 10 + row.Item2.GetSpellLevelFor(row.Item5) + row.Item4 + focus;
                SpellResult result = SpellCaster.Cast(row.Item2.Clone(), s, target.Stats, null, false, false, caster, target);
                int got = result != null && result.RequiredSave ? result.SaveDC : -1;
                ctx.Note("spell-dc " + row.Item1 + " " + s.CharacterName + " " + row.Item2.Name + " DC " + got + " (expected " + expected
                    + "; the pre-SPL-001 WIS formula gives " + (10 + row.Item2.SpellLevel + s.WISMod + focus) + ")");
                if (got != expected)
                    ok = false;
            }

            ok &= HandlerHeightenCheck(ctx, hold);

            // The real casts: notes the log expectation reads. Each caster's key ability modifier (PHB p.177).
            var real = new[]
            {
                ("wizard", charm, ctx.Get("wizard").Stats.INTMod), ("mage", daze, ctx.Get("mage").Stats.INTMod),
                ("sorc", charm, ctx.Get("sorc").Stats.CHAMod),
            };
            foreach (var row in real)
            {
                CharacterStats s = ctx.Get(row.Item1).Stats;
                int expected = 10 + row.Item2.SpellLevel + row.Item3 + FeatManager.GetSpellFocusDCBonus(s, row.Item2.School);
                int rule = SpellSaveDCRules.Compute(ctx.Get(row.Item1), row.Item2);
                if (rule != expected)
                {
                    ctx.Note("spell-dc mismatch: " + row.Item1 + " SpellSaveDCRules " + rule + ", expected " + expected);
                    ok = false;
                }
                ctx.Note(SpellDcNotePrefix + s.CharacterName + "|" + row.Item2.Name + "=" + expected);
            }
            return ok;
        }

        /// <summary>
        /// The handler DC helper (private GameManager.GetSpellSaveDC, called by every GameManager spell handler) adds the
        /// cast's Heighten (PHB p.95) from the metamagic stamped on the cast's spell clone (SpellData.MetamagicDataRef,
        /// SpellCaster.ApplyMetamagicToSpellData; batch 11 step 19, SPL-038), and nothing for an unstamped clone. The helper
        /// is reached by reflection (TST-006).
        /// </summary>
        private static bool HandlerHeightenCheck(ScenarioContext ctx, SpellData hold)
        {
            GameManager gm = GameManager.Instance;
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            System.Reflection.MethodInfo helper = typeof(GameManager).GetMethod("GetSpellSaveDC", flags, null,
                new[] { typeof(CharacterController), typeof(SpellData) }, null);
            if (gm == null || helper == null)
            {
                ctx.Note("spell-dc mismatch: GameManager or GetSpellSaveDC not found");
                return false;
            }

            CharacterController wizard = ctx.Get("wizard");
            CharacterStats s = wizard.Stats;
            int focus = FeatManager.GetSpellFocusDCBonus(s, hold.School);
            SpellData pending = hold.Clone();
            SpellData other = hold.Clone();
            var heighten = new MetamagicData();
            heighten.Toggle(MetamagicFeatId.HeightenSpell);
            heighten.HeightenToLevel = 5;

            // The cast's clone carries its metamagic (SpellCaster.ApplyMetamagicToSpellData stamps MetamagicDataRef; batch 11
            // step 19), which the handler helper reads whether or not the spell is the open PC cast.
            SpellCaster.ApplyMetamagicToSpellData(pending, heighten);
            int heightened = (int)helper.Invoke(gm, new object[] { wizard, pending });
            int plain = (int)helper.Invoke(gm, new object[] { wizard, other });

            int expectedHeightened = 10 + 5 + s.INTMod + focus;
            int expectedPlain = 10 + hold.GetSpellLevelFor("Wizard") + s.INTMod + focus;
            ctx.Note("spell-dc handler helper: pending Hold Person heightened to 5th DC " + heightened + " (expected " + expectedHeightened
                + "), another Hold Person DC " + plain + " (expected " + expectedPlain + ")");
            return heightened == expectedHeightened && plain == expectedPlain;
        }

        // ── Damage mitigation of spells, breath and special attacks (SPL-004) ──

        private const string DamageNotePrefix = "spl004 ";
        private static int _breathHeroHpBefore;
        private static int _breathHero2HpBefore;

        /// <summary>
        /// SPL-004: every spell, breath weapon and special attack deals its damage through
        /// CharacterStats.ApplyIncomingDamage with its type (GameManager.DealDamage), so immunity and resistance apply
        /// (MM p.314) and damage reduction does not reduce energy damage, spells or supernatural abilities (MM p.307);
        /// the shared concentration and death checks follow. On the NPC side a red dragon wyrmling (breath 2d10 fire,
        /// 30-ft cone at Medium size, MM p.69, p.75, a supernatural ability) breathes west, away from the dummies, on two Stats-built fighters through the AI executor
        /// (GameManager.NPCExecuteBreathWeaponForAI) in its scripted turn: the one with fire resistance 10 takes 10 of
        /// 20, the other 20 (the breath dice are forced to 10, both fighters get -30 on saves). Then a scripted fighter's
        /// Assert step runs the PC-side area handlers on target dummies with every die at its maximum (a local roll
        /// filter) and saves made to fail (-30): Fireball (TryResolveScaledAoEDamageSpell, PHB p.231) cast by
        /// arcane_missile_adept (Wizard 5, so 5d6 = 30 fire) on a plain dummy (30), one with fire resistance 10 (20),
        /// one immune to fire (0), one with DR 10/magic (30: a spell ignores DR) and one at 5 HP (killed, and its death
        /// handled); Ice Storm (TryResolveIceStormAoE, PHB p.243: 3d6 bludgeoning + 2d6 cold = 18 + 12) on a dummy immune
        /// to cold (only the 18 bludgeoning) and one with DR 10/magic (30); a gibbering mouther's acid spittle
        /// (AIService.TryExecuteRangedSpecialAttack, MM p.126: 1d4 acid, an extraordinary attack) on a dummy with acid
        /// resistance 2 (2 of 4); Searing Light on that dummy, where SpellCaster.Cast deals nothing and the handler alone deals its damage (SPL-124); a Warm Fire Shield's retribution (FireShieldReactionEffect, PHB p.230: 1d6 + CL 5 =
        /// 11 fire) on the fire-immune dummy (0) and the fire-resistant one (1). Before SPL-004 each of these but the breath
        /// (which had its own first-match resistance code) dealt its full rolled damage. Insect Plague's swarm damage, a
        /// nonmagical swarm attack that damage reduction reduces (MM p.316; owner interpretation 2026-10-11, SPL-004), was
        /// checked here on the dSwarm and dSwarmDr dummies until batch 15 step 18 (SPL-136) made the spell summon real
        /// locust swarms; rules/insect-plague-swarms-persist checks it now. The two dummies are kept for roster stability only (they take part in no check).
        /// </summary>
        private static ScenarioDef SpellDamageMitigation()
        {
            return Rules("rules/spell-damage-mitigation", "Spell, breath and special-attack damage takes immunity and resistance, not DR (MM p.307, p.314; SPL-004)")
                .Covers("SPL-004", "SPL-124", "AI-006", "AI-040", "CMB-013", "MM p.307", "MM p.314", "MM p.316", "PHB p.230", "PHB p.231", "PHB p.243", "PHB p.244", "PHB p.275", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Npc("dragon", "dragon_red_wyrmling", 10, 10, Control.Scripted)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 6)), 9, 10, Control.Idle)
                .Pc("hero2", ActorSource.Stats(() => Fighter("Second", 6)), 8, 10, Control.Scripted)
                .Npc("mage", "arcane_missile_adept", 2, 2, Control.Idle)
                .Npc("mouther", "gibbering_mouther", 15, 7, Control.Idle)
                .Npc("dPlain", "target_dummy", 13, 3, Control.Idle)
                .Npc("dResist", "target_dummy", 14, 3, Control.Idle)
                .Npc("dImmune", "target_dummy", 15, 3, Control.Idle)
                .Npc("dDr", "target_dummy", 16, 3, Control.Idle)
                .Npc("dLow", "target_dummy", 17, 3, Control.Idle)
                .Npc("dCold", "target_dummy", 13, 5, Control.Idle)
                .Npc("dIceDr", "target_dummy", 14, 5, Control.Idle)
                // On the party's side: the spittle is fired at an opponent only (MM p.126; batch 13 step 18).
                .Npc("dAcid", "target_dummy", 15, 5, Control.Idle, CharacterTeam.Player)
                .Npc("dSwarm", "target_dummy", 16, 5, Control.Idle)
                .Npc("dSwarmDr", "target_dummy", 17, 5, Control.Idle)
                .Npc("dEmp", "target_dummy", 13, 9, Control.Idle)
                .Npc("dMax", "target_dummy", 14, 9, Control.Idle)
                .Npc("dBoth", "target_dummy", 15, 9, Control.Idle)
                .Npc("dRes", "target_dummy", 16, 9, Control.Idle)
                .Hp("dLow", 5)
                .Tweak("hero", c => { c.Stats.AddDamageResistance(DamageType.Fire, 10); c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, -30, "scenario save tweak"); })
                .Tweak("hero2", c => c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, -30, "scenario save tweak"))
                .Tweak("dPlain", c => c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, -30, "scenario save tweak"))
                .Tweak("dResist", c => { c.Stats.AddDamageResistance(DamageType.Fire, 10); c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, -30, "scenario save tweak"); })
                .Tweak("dImmune", c => { c.Stats.AddDamageImmunity(DamageType.Fire); c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, -30, "scenario save tweak"); })
                .Tweak("dDr", c => { c.Stats.AddDamageReduction(10, DamageBypassTag.Magic); c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, -30, "scenario save tweak"); })
                .Tweak("dLow", c => c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, -30, "scenario save tweak"))
                .Tweak("dCold", c => { c.Stats.AddDamageImmunity(DamageType.Cold); c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, -30, "scenario save tweak"); })
                .Tweak("dIceDr", c => { c.Stats.AddDamageReduction(10, DamageBypassTag.Magic); c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, -30, "scenario save tweak"); })
                .Tweak("dAcid", c => { c.Stats.AddDamageResistance(DamageType.Acid, 2); c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, -30, "scenario save tweak"); })
                .Tweak("dSwarmDr", c => c.Stats.AddDamageReduction(5, DamageBypassTag.Magic))
                .Tweak("dEmp", c => c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, -30, "scenario save tweak"))
                .Tweak("dMax", c => c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, -30, "scenario save tweak"))
                .Tweak("dBoth", c => c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, -30, "scenario save tweak"))
                .Tweak("dRes", c => c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, -30, "scenario save tweak"))
                .Initiative("dragon", "hero2", "hero", "mage", "mouther", "dPlain", "dResist", "dImmune", "dDr", "dLow", "dCold", "dIceDr", "dAcid", "dSwarm", "dSwarmDr", "dEmp", "dMax", "dBoth", "dRes")
                .Force(10, 10, "Breath weapon damage", -1)
                // The breath saves at 10, so the -30 tweaks fail them: an unforced natural 20 always saves (PHB p.177,
                // SaveRollRules since batch 12 step 10).
                .Force(20, 10, GameManager.BreathWeaponSaveContext, -1)
                .Script("dragon", BreathAtHeroes)
                .Turn("hero2", 1,
                    Step.Assert("The breath weapon's fire takes the fighter's fire resistance (MM p.314)", BreathMitigationCheck),
                    Step.Assert("Spell and special-attack damage takes immunity and resistance and ignores DR (MM p.307)", SpellDamageMitigationChecks),
                    Step.Assert("Empower, Maximize and both reach the custom handlers of Fireball and Searing Light (PHB p.93, p.97; SPL-038, SPL-097)", SpellDamageMetamagicChecks),
                    Step.Assert("A Maximize-stamped clone reaches every converted damage resolver (PHB p.97; SPL-038)", CustomResolverMaximizeChecks))
                .Expect("The dragon breathed", v =>
                {
                    TraceEvent n = v.Of("note").FirstOrDefault(e => (e.Str("text") ?? "") == DamageNotePrefix + "breath");
                    return n != null ? ExpectResult.Pass("breath used", n.Seq) : ExpectResult.Fail("no breath note");
                })
                .Expect("Every damage check holds", Expect.AssertsPass())
                .Build();
        }

        /// <summary>
        /// A d20 for the damage checks' local roll filters: 20 for an attack roll (a spell's touch or ray attack, a
        /// monster's ranged touch attack), so it hits, and 10 for every other d20 (the saves), so a -30 tweak fails it:
        /// a forced 20 would be a natural 20, which always saves (PHB p.177; SaveRollRules, batch 12 step 10).
        /// </summary>
        private static int AttackHitsSaveFailsD20(string diceContext)
            => diceContext == SpellCaster.TouchAttackContext || diceContext == AIService.SpecialRangedTouchContext ? 20 : 10;

        /// <summary>Dragon script: breathes once at the heroes (the AI's breath executor), recording their HP first.</summary>
        private static System.Collections.IEnumerator BreathAtHeroes(ScenarioContext ctx, CharacterController dragon)
        {
            CharacterController hero = ctx.Get("hero");
            CharacterController hero2 = ctx.Get("hero2");
            if (dragon == null || hero == null || hero2 == null || !dragon.HasBreathWeapon || !dragon.IsBreathWeaponReady)
            {
                ctx.Note(DamageNotePrefix + "breath not ready");
                yield break;
            }

            _breathHeroHpBefore = hero.Stats.CurrentHP;
            _breathHero2HpBefore = hero2.Stats.CurrentHP;
            ctx.Note(DamageNotePrefix + "breath");
            yield return ctx.Gm.StartCoroutine(ctx.Gm.NPCExecuteBreathWeaponForAI(dragon, hero));
        }

        /// <summary>The fire-resistant fighter took 20 - 10, the other the full 20 (2d10 forced to 10 each, failed saves).</summary>
        private static bool BreathMitigationCheck(ScenarioContext ctx)
        {
            int heroTaken = _breathHeroHpBefore - ctx.Get("hero").Stats.CurrentHP;
            int hero2Taken = _breathHero2HpBefore - ctx.Get("hero2").Stats.CurrentHP;
            ctx.Note(DamageNotePrefix + "breath: resistant fighter took " + heroTaken + " (expected 10), other fighter " + hero2Taken + " (expected 20)");
            return heroTaken == 10 && hero2Taken == 20;
        }

        /// <summary>The Assert step of <see cref="SpellDamageMitigation"/>: the PC-side area handlers, spittle and Fire Shield.</summary>
        private static bool SpellDamageMitigationChecks(ScenarioContext ctx)
        {
            GameManager gm = ctx.Gm;
            CharacterController mage = ctx.Get("mage");
            Func<int, string, int, int> previous = ScenarioHooks.RollFilter;
            // Every die at its maximum while the checks run, but the saves' d20s at 10: the -30 tweaks no longer fail a
            // natural 20 (PHB p.177; SaveRollRules, batch 12 step 10), so only the attack rolls keep the 20.
            ScenarioHooks.RollFilter = (sides, c, natural) => sides == 20 ? AttackHitsSaveFailsD20(c) : sides;
            bool ok = true;
            try
            {
                const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

                // Fireball: 1d6 per caster level, max 10d6 (PHB p.231).
                SpellData fireball = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.FIREBALL).Clone();
                int fireballRaw = 6 * Mathf.Clamp(SpellCastingHelper.GetEffectiveCasterLevel(mage, fireball), 1, 10);
                var fireballTargets = new[] { "dPlain", "dResist", "dImmune", "dDr", "dLow" };
                Dictionary<string, int> before = HpOf(ctx, fireballTargets);
                object[] args = { mage, fireball, fireballTargets.Select(ctx.Get).ToList(), null, null };
                System.Reflection.MethodInfo scaled = typeof(GameManager).GetMethod("TryResolveScaledAoEDamageSpell", flags);
                bool handled = scaled != null && (bool)scaled.Invoke(gm, args);
                ok &= Taken(ctx, "Fireball", "dPlain", before, fireballRaw);
                ok &= Taken(ctx, "Fireball", "dResist", before, fireballRaw - 10);
                ok &= Taken(ctx, "Fireball", "dImmune", before, 0);
                ok &= Taken(ctx, "Fireball", "dDr", before, fireballRaw);
                CharacterController low = ctx.Get("dLow");
                bool lowDead = low.Stats.IsDead && low.IsDead;
                ctx.Note(DamageNotePrefix + "Fireball handled " + handled + ", rolled " + fireballRaw + "; dLow dead " + lowDead + " (HP " + low.Stats.CurrentHP + ")");
                ok &= handled && lowDead;

                // Ice Storm: 3d6 bludgeoning + 2d6 cold, no save (PHB p.243); each part mitigated by its own type.
                SpellData iceStorm = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.ICE_STORM).Clone();
                var iceTargets = new[] { "dCold", "dIceDr" };
                before = HpOf(ctx, iceTargets);
                args = new object[] { mage, iceStorm, iceTargets.Select(ctx.Get).ToList(), null, null };
                System.Reflection.MethodInfo ice = typeof(GameManager).GetMethod("TryResolveIceStormAoE", flags);
                handled = ice != null && (bool)ice.Invoke(gm, args);
                ctx.Note(DamageNotePrefix + "Ice Storm handled " + handled);
                ok &= handled;
                ok &= Taken(ctx, "Ice Storm", "dCold", before, 18);
                ok &= Taken(ctx, "Ice Storm", "dIceDr", before, 30);

                // Gibbering mouther spittle: ranged touch (forced 20), 1d4 acid (4) vs acid resistance 2.
                AIService ai = gm.GetComponent<AIService>();
                before = HpOf(ctx, "dAcid");
                bool spat = ai != null && ai.TryExecuteRangedSpecialAttack(ctx.Get("mouther"), ctx.Get("dAcid"));
                ctx.Note(DamageNotePrefix + "spittle used " + spat);
                ok &= spat && Taken(ctx, "Spittle", "dAcid", before, 2);

                // Searing Light (PHB p.275): SpellCaster.Cast deals no generic damage (SPL-124), and its handler deals
                // 1d8 per 2 caster levels (max 5d8), halved for a living creature, 1d6 per die for a construct.
                SpellData searing = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.SEARING_LIGHT).Clone();
                CharacterController lit = ctx.Get("dAcid");
                before = HpOf(ctx, "dAcid");
                SpellResult searingResult = SpellCaster.Cast(searing, mage.Stats, lit.Stats, null, false, false, mage, lit);
                ok &= Taken(ctx, "Searing Light generic branch", "dAcid", before, 0);
                int searingDice = Mathf.Clamp(SpellCastingHelper.GetEffectiveCasterLevel(mage, searing) / 2, 1, 5);
                int searingExpected = SpellTargetingService.IsUndead(lit) ? 8 * searingDice
                    : SpellTargetingService.IsConstruct(lit) ? 6 * searingDice
                    : Mathf.Max(1, 8 * searingDice / 2);
                before = HpOf(ctx, "dAcid");
                System.Reflection.MethodInfo searingHandler = typeof(GameManager).GetMethod("TryResolveSearingLightSpellEffect", flags);
                bool searingHandled = searingResult != null && searingResult.Success && searingHandler != null
                    && (bool)searingHandler.Invoke(gm, new object[] { mage, lit, searing, searingResult });
                ctx.Note(DamageNotePrefix + "Searing Light hit " + (searingResult != null && searingResult.Success) + ", handled " + searingHandled
                    + ", DamageDealt " + (searingResult != null ? searingResult.DamageDealt : -1));
                ok &= searingHandled && Taken(ctx, "Searing Light handler", "dAcid", before, searingExpected)
                    && searingResult.DamageDealt == searingExpected;

                // Insect Plague's swarm damage and its DR (MM p.316; owner interpretation 2026-10-11, SPL-004) moved to
                // rules/insect-plague-swarms-persist (batch 15 step 18, SPL-136): the spell now summons real locust swarms
                // that deal it on their own turns. The dSwarm and dSwarmDr dummies are kept for roster stability only: they take
                // part in no check (the scenario's hashes moved anyway, with the removed check).

                // Warm Fire Shield retribution: 1d6 + CL 5 = 11 fire, no save (PHB p.230).
                CharacterController shielded = ctx.Get("hero2");
                CharacterStats s = shielded.Stats;
                bool wasActive = s.FireShieldActive, wasWarm = s.FireShieldIsWarm;
                int oldCl = s.FireShieldCasterLevel;
                s.FireShieldActive = true;
                s.FireShieldIsWarm = true;
                s.FireShieldCasterLevel = 5;
                try
                {
                    var shield = new FireShieldReactionEffect(shielded);
                    before = HpOf(ctx, "dImmune", "dResist");
                    shield.OnMeleeAttackHit(ctx.Get("dImmune"), shielded, null);
                    shield.OnMeleeAttackHit(ctx.Get("dResist"), shielded, null);
                    ok &= Taken(ctx, "Fire Shield", "dImmune", before, 0);
                    ok &= Taken(ctx, "Fire Shield", "dResist", before, 1);
                }
                finally
                {
                    s.FireShieldActive = wasActive;
                    s.FireShieldIsWarm = wasWarm;
                    s.FireShieldCasterLevel = oldCl;
                }
            }
            finally
            {
                ScenarioHooks.RollFilter = previous;
            }
            return ok;
        }

        /// <summary>
        /// Batch 11 step 19 (SPL-038): the Maximize stamped on a cast's spell clone reaches each converted damage resolver,
        /// invoked by reflection on dRes (a 50 HP target dummy, true neutral, saves made to fail with -30, its HP restored
        /// before each call) under a roll filter of every attack d20 at 20, every other d20 at 10 (AttackHitsSaveFailsD20) and every other die at 3: Lightning Bolt
        /// (TryResolveScaledAoEDamageSpell), Cone of Cold, Chain Lightning's primary bolt, Ice Storm, Shout, Sunburst (on a
        /// living creature), Vampiric Touch, Produce Flame and Holy Smite (TryResolveAlignmentBurstAoE, an area handler since
        /// batch 11 step 23, half on a neutral
        /// creature) each deal their spec's maximum (CustomSpellDice) at the caster level of arcane_missile_adept, not the
        /// 3s the filter rolls. One Maximize row per resolver proves the stamp reaches it (a dropped RollFor or the template
        /// passed instead of the clone deals the 3s); CustomSpellDiceTests checks the specs and the dice rule.
        /// </summary>
        private static bool CustomResolverMaximizeChecks(ScenarioContext ctx)
        {
            GameManager gm = ctx.Gm;
            CharacterController mage = ctx.Get("mage");
            CharacterController dummy = ctx.Get("dRes");
            Func<int, string, int, int> previous = ScenarioHooks.RollFilter;
            ScenarioHooks.RollFilter = (sides, c, natural) => sides == 20 ? AttackHitsSaveFailsD20(c) : Math.Min(3, sides);
            bool ok = true;
            try
            {
                const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var maximize = new MetamagicData();
                maximize.Toggle(MetamagicFeatId.MaximizeSpell);

                SpellData Stamped(string id)
                {
                    SpellData clone = SpellDatabase.GetSpell(id).Clone();
                    SpellCaster.ApplyMetamagicToSpellData(clone, maximize);
                    return clone;
                }
                int Cl(string id) => SpellCastingHelper.GetEffectiveCasterLevel(mage, SpellDatabase.GetSpell(id));

                bool Check(string label, string method, string id, int expected, bool area)
                {
                    System.Reflection.MethodInfo handler = typeof(GameManager).GetMethod(method, flags);
                    if (handler == null)
                    {
                        ctx.Note(DamageNotePrefix + "maximize: " + method + " was not found");
                        return false;
                    }
                    dummy.Stats.CurrentHP = dummy.Stats.TotalMaxHP;
                    SpellData spell = Stamped(id);
                    Dictionary<string, int> before = HpOf(ctx, "dRes");
                    object[] args = area
                        ? new object[] { mage, spell, new List<CharacterController> { dummy }, null, null }
                        : new object[] { mage, dummy, spell, new SpellResult { Success = true, Spell = spell } };
                    bool handled = (bool)handler.Invoke(gm, args);
                    if (!handled)
                        ctx.Note(DamageNotePrefix + "maximize: " + method + " did not handle " + id);
                    return handled & Taken(ctx, "Maximized " + label, "dRes", before, expected);
                }

                ok &= Check("Lightning Bolt", "TryResolveScaledAoEDamageSpell", DND35e.Identifiers.SpellNames.LIGHTNING_BOLT,
                    CustomSpellDice.FireballOrLightningBolt(Cl(DND35e.Identifiers.SpellNames.LIGHTNING_BOLT)).Maximum, true);
                ok &= Check("Cone of Cold", "TryResolveConeOfColdSpell", DND35e.Identifiers.SpellNames.CONE_OF_COLD,
                    CustomSpellDice.ConeOfCold(Cl(DND35e.Identifiers.SpellNames.CONE_OF_COLD)).Maximum, true);
                ok &= Check("Chain Lightning", "TryResolveChainLightningSpell", DND35e.Identifiers.SpellNames.CHAIN_LIGHTNING,
                    CustomSpellDice.ChainLightning(Cl(DND35e.Identifiers.SpellNames.CHAIN_LIGHTNING)).Maximum, true);
                ok &= Check("Ice Storm", "TryResolveIceStormAoE", DND35e.Identifiers.SpellNames.ICE_STORM,
                    CustomSpellDice.IceStormBludgeoning().Maximum + CustomSpellDice.IceStormCold().Maximum, true);
                ok &= Check("Shout", "TryResolveShoutAoE", DND35e.Identifiers.SpellNames.SHOUT,
                    CustomSpellDice.Shout().Maximum, true);
                ok &= Check("Sunburst", "TryResolveSunburstSpell", DND35e.Identifiers.SpellNames.SUNBURST,
                    CustomSpellDice.Sunburst(Cl(DND35e.Identifiers.SpellNames.SUNBURST), false).Maximum, true);
                ok &= Check("Vampiric Touch", "TryResolveVampiricTouchSpellEffect", DND35e.Identifiers.SpellNames.VAMPIRIC_TOUCH,
                    CustomSpellDice.VampiricTouch(Cl(DND35e.Identifiers.SpellNames.VAMPIRIC_TOUCH)).Maximum, false);
                ok &= Check("Produce Flame", "TryResolveProduceFlameSpellEffect", DND35e.Identifiers.SpellNames.PRODUCE_FLAME,
                    CustomSpellDice.ProduceFlame(Cl(DND35e.Identifiers.SpellNames.PRODUCE_FLAME)).Maximum, false);
                ok &= Check("Holy Smite", "TryResolveAlignmentBurstAoE", DND35e.Identifiers.SpellNames.HOLY_SMITE,
                    CustomSpellDice.AlignmentBurst(Cl(DND35e.Identifiers.SpellNames.HOLY_SMITE)).Maximum / 2, true);
                dummy.Stats.CurrentHP = dummy.Stats.TotalMaxHP;
            }
            finally
            {
                ScenarioHooks.RollFilter = previous;
            }
            return ok;
        }

        /// <summary>
        /// Batch 11 step 19 (SPL-038, SPL-097): the cast's metamagic, stamped on its spell clone
        /// (SpellCaster.ApplyMetamagicToSpellData), reaches the custom handlers' dice (SpellDiceRules.Roll). Every attack d20
        /// is 20 (the ray hits) and every other d20 10 (AttackHitsSaveFailsD20: a natural 20 would save) and every other die 3. arcane_missile_adept (Wizard 5)
        /// casts Fireball (TryResolveScaledAoEDamageSpell, 5d6 = 15 plain) Empowered on dEmp (15 + 7 = 22, PHB p.93),
        /// Maximized on dMax (30, PHB p.97) and both on dBoth (30 + half of the normal 15 = 37, PHB p.97-98), then Searing
        /// Light (TryResolveSearingLightSpellEffect, 2d8 = 6 halved for a living creature, SPL-177) Empowered on dEmp (9,
        /// halved 4), Maximized on dMax (16, halved 8) and both on dBoth (16 + 3 = 19, halved 9).
        /// </summary>
        private static bool SpellDamageMetamagicChecks(ScenarioContext ctx)
        {
            GameManager gm = ctx.Gm;
            CharacterController mage = ctx.Get("mage");
            Func<int, string, int, int> previous = ScenarioHooks.RollFilter;
            ScenarioHooks.RollFilter = (sides, c, natural) => sides == 20 ? AttackHitsSaveFailsD20(c) : Math.Min(3, sides);
            bool ok = true;
            try
            {
                const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                System.Reflection.MethodInfo scaled = typeof(GameManager).GetMethod("TryResolveScaledAoEDamageSpell", flags);
                System.Reflection.MethodInfo searingHandler = typeof(GameManager).GetMethod("TryResolveSearingLightSpellEffect", flags);
                ok &= scaled != null && searingHandler != null;
                if (!ok)
                {
                    ctx.Note(DamageNotePrefix + "metamagic: a handler was not found");
                    return false;
                }

                // The expected totals at the mage's caster level (5: Fireball 5d6, Searing Light 2d8), every die at 3.
                int fireDice = Mathf.Clamp(SpellCastingHelper.GetEffectiveCasterLevel(mage, SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.FIREBALL)), 1, 10);
                int lightDice = Mathf.Clamp(SpellCastingHelper.GetEffectiveCasterLevel(mage, SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.SEARING_LIGHT)) / 2, 1, 5);
                int fireNormal = 3 * fireDice, lightNormal = 3 * lightDice;
                var rows = new[]
                {
                    (key: "dEmp", feats: new[] { MetamagicFeatId.EmpowerSpell },
                        fireball: fireNormal + fireNormal / 2, searing: Mathf.Max(1, (lightNormal + lightNormal / 2) / 2)),
                    (key: "dMax", feats: new[] { MetamagicFeatId.MaximizeSpell },
                        fireball: 6 * fireDice, searing: Mathf.Max(1, 8 * lightDice / 2)),
                    (key: "dBoth", feats: new[] { MetamagicFeatId.EmpowerSpell, MetamagicFeatId.MaximizeSpell },
                        fireball: 6 * fireDice + fireNormal / 2, searing: Mathf.Max(1, (8 * lightDice + lightNormal / 2) / 2)),
                };
                ctx.Note(DamageNotePrefix + "metamagic: Fireball " + fireDice + "d6, Searing Light " + lightDice + "d8, every die at 3");
                foreach (var row in rows)
                {
                    var metamagic = new MetamagicData();
                    foreach (MetamagicFeatId feat in row.feats)
                        metamagic.Toggle(feat);
                    string label = metamagic.GetDisplayName();

                    SpellData fireball = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.FIREBALL).Clone();
                    SpellCaster.ApplyMetamagicToSpellData(fireball, metamagic);
                    Dictionary<string, int> before = HpOf(ctx, row.key);
                    bool handled = (bool)scaled.Invoke(gm, new object[] { mage, fireball, new List<CharacterController> { ctx.Get(row.key) }, null, null });
                    ok &= handled && Taken(ctx, label + " Fireball", row.key, before, row.fireball);

                    SpellData searing = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.SEARING_LIGHT).Clone();
                    SpellCaster.ApplyMetamagicToSpellData(searing, metamagic);
                    CharacterController lit = ctx.Get(row.key);
                    SpellResult searingResult = SpellCaster.Cast(searing, mage.Stats, lit.Stats, null, false, false, mage, lit);
                    before = HpOf(ctx, row.key);
                    bool searingHandled = searingResult != null && searingResult.Success
                        && (bool)searingHandler.Invoke(gm, new object[] { mage, lit, searing, searingResult });
                    ok &= searingHandled && Taken(ctx, label + " Searing Light", row.key, before, row.searing);
                }
            }
            finally
            {
                ScenarioHooks.RollFilter = previous;
            }
            return ok;
        }

        /// <summary>
        /// SPL-005 (PHB p.215-216, p.244): Cure and Inflict dice scale with caster level (+1/level, capped), and their
        /// energy is inverted on undead, on both cast paths through the shared SpellCaster.Cast. The Quick Start cleric
        /// (Ui, the PC pipeline, Cure Light Wounds prepared in two 1st-level slots; the touch-spell prompt is answered
        /// Cast Now) cures its undead party ally (a Stats fighter made Undead): positive energy deals 1d8 + min(CL, 5),
        /// and the ally does not forgo its Will save although the PC pipeline casts on an ally with a forced failed save:
        /// that first save roll is forced to a natural 20, so the ally takes half. The evil acolyte (Cleric 3, scripted through the
        /// NPC cast executor, Inflict Light Wounds in two 1st-level slots) casts it on its wounded zombie ally (5 HP), which
        /// it cures by 1d8 + 3 with no touch attack and no save, and in round 2 on a living target dummy ally, which takes
        /// 1d8 + 3. Every d8 of a spell is forced to 8, and every later spell save to a natural 1. Before SPL-005 Cure Light
        /// Wounds healed the undead 1d8 + a fixed 3 and Inflict Light Wounds damaged the zombie.
        /// </summary>
        private static ScenarioDef SpellDiceUndead()
        {
            return Rules("rules/spell-dice-undead", "Cure and Inflict scale with caster level and invert on undead on both cast paths (PHB p.215, p.244; SPL-005)")
                .Covers("SPL-005", "PHB p.215", "PHB p.216", "PHB p.244", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("cleric", ActorSource.QuickStart("Cleric"), 5, 10, Control.Ui)
                .Pc("ghoul", ActorSource.Stats(() => Fighter("Undead Ally", 3)), 5, 11, Control.Idle)
                .Npc("acolyte", "evil_acolyte_test", 12, 10, Control.Scripted)
                .Npc("zombie", "zombie_shambler", 13, 10, Control.Idle)
                .Npc("dummy", "target_dummy", 12, 11, Control.Idle)
                .Hp("zombie", 5)
                .Tweak("cleric", c => PrepareTwice(c, 1, DND35e.Identifiers.SpellNames.CURE_LIGHT_WOUNDS))
                .Tweak("ghoul", c => { c.Stats.CreatureType = "Undead"; c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, 30, "scenario save tweak"); })
                .Tweak("acolyte", c => PrepareTwice(c, 1, DND35e.Identifiers.SpellNames.INFLICT_LIGHT_WOUNDS))
                .Tweak("dummy", c => c.Stats.Bonuses.Set("scenario:save-tweak", BonusTarget.AllSaves, BonusType.Untyped, -30, "scenario save tweak"))
                .Initiative("cleric", "acolyte", "ghoul", "zombie", "dummy")
                .Force(8, 8, SpellDiceRules.DamageDieContext, -1)
                .Force(8, 8, SpellDiceRules.HealingDieContext, -1)
                .Force(20, 20, SpellCaster.SavingThrowContext, 1)
                .Force(20, 1, SpellCaster.SavingThrowContext, -1)
                .Turn("cleric", 1,
                    Step.Assert("Record the undead ally's HP", ctx => RecordHp(ctx, "ghoul")),
                    Step.Cast(DND35e.Identifiers.SpellNames.CURE_LIGHT_WOUNDS, "ghoul"),
                    Step.Assert("Cure Light Wounds deals 1d8 + min(CL, 5) to an undead ally, whose Will save halves it (PHB p.215)", ctx =>
                        HpChange(ctx, "ghoul", "cleric", DND35e.Identifiers.SpellNames.CURE_LIGHT_WOUNDS, -1, halved: true)))
                .Turn("acolyte", 1,
                    Step.Assert("Record the zombie's HP", ctx => RecordHp(ctx, "zombie")),
                    Step.Cast(DND35e.Identifiers.SpellNames.INFLICT_LIGHT_WOUNDS, "zombie"),
                    Step.Assert("Inflict Light Wounds cures an undead 1d8 + min(CL, 5) (PHB p.244)", ctx =>
                        HpChange(ctx, "zombie", "acolyte", DND35e.Identifiers.SpellNames.INFLICT_LIGHT_WOUNDS, +1)))
                .Turn("acolyte", 2,
                    Step.Assert("Record the dummy's HP", ctx => RecordHp(ctx, "dummy")),
                    Step.Cast(DND35e.Identifiers.SpellNames.INFLICT_LIGHT_WOUNDS, "dummy"),
                    Step.Assert("Inflict Light Wounds deals 1d8 + min(CL, 5) to a living creature (PHB p.244)", ctx =>
                        HpChange(ctx, "dummy", "acolyte", DND35e.Identifiers.SpellNames.INFLICT_LIGHT_WOUNDS, -1)))
                .Expect("All three casts ran (PC pipeline, then the NPC cast executor twice)", Expect.All(
                    Expect.StepStatus("cleric", 1, "Cast", 0, "done"),
                    Expect.StepStatus("acolyte", 1, "Cast", 0, "done"),
                    Expect.StepStatus("acolyte", 2, "Cast", 0, "done")))
                .Expect("Every cure and inflict check holds", Expect.AssertsPass())
                .Expect("The PC cast's log says positive energy harms the undead", v =>
                {
                    TraceEvent log = v.Of("log").FirstOrDefault(e => (e.Str("text") ?? "").Contains("Positive energy harms the undead"));
                    return log != null ? ExpectResult.Pass("logged", log.Seq) : ExpectResult.Fail("no log line says positive energy harms the undead");
                })
                .Build();
        }

        private const string SpellDiceNotePrefix = "spl005 ";
        private static readonly Dictionary<string, int> _spellDiceHpBefore = new Dictionary<string, int>();

        private static bool RecordHp(ScenarioContext ctx, string key)
        {
            _spellDiceHpBefore[key] = ctx.Get(key).Stats.CurrentHP;
            ctx.Note(SpellDiceNotePrefix + key + " HP before " + _spellDiceHpBefore[key]);
            return true;
        }

        /// <summary>
        /// Checks that <paramref name="key"/> lost (<paramref name="sign"/> -1) or gained (+1, capped at max HP) 8 + min(CL, 5),
        /// halved (rounded down) for a successful Will save when <paramref name="halved"/>, since <see cref="RecordHp"/>, with
        /// every d8 forced to 8 and CL the caster's (SpellDiceRules.CasterLevelFor).
        /// </summary>
        private static bool HpChange(ScenarioContext ctx, string key, string casterKey, string spellId, int sign, bool halved = false)
        {
            CharacterController target = ctx.Get(key);
            CharacterController caster = ctx.Get(casterKey);
            SpellData spell = SpellDatabase.GetSpell(spellId);
            int cl = SpellDiceRules.CasterLevelFor(caster.Stats, spell);
            int amount = 8 + Mathf.Min(cl, 5);
            if (halved)
                amount /= 2;
            int before = _spellDiceHpBefore.TryGetValue(key, out int b) ? b : int.MinValue;
            int expected = sign < 0 ? before - amount : Mathf.Min(target.Stats.TotalMaxHP, before + amount);
            int now = target.Stats.CurrentHP;
            ctx.Note(SpellDiceNotePrefix + spellId + " by " + casterKey + " (CL " + cl + ") on " + key + ": " + before + " -> " + now
                + " (expected " + expected + ")");
            return before != int.MinValue && now == expected;
        }

        // ── ApplySpellBuff dispatch (SPL-037) ──

        /// <summary>
        /// SPL-037: the spell-specific branches that sat below ApplySpellBuff's generic branch now run on both cast paths,
        /// and a Utility spell with a branch reaches the method through SpellEffectRouting.
        /// Round 1: the Quick Start cleric (Ui, PC pipeline) casts Magic Fang (PHB p.250) on the fighter beside it: +1 on
        /// attack and damage once (the dead branch added a second +1 that was never removed). The Quick Start wizard (Ui)
        /// casts Dancing Lights (PHB p.216, a Utility spell) on itself: the branch keeps a tracked effect. evil_acolyte_test
        /// (NPC cast executor) casts Magic Fang on the goblin beside it. The scripted fighter's Assert steps apply, through
        /// the shared effect step (Harness_ApplySpellBuff), Barkskin from the cleric to itself (PHB p.203: +2 enhancement to
        /// natural armor at CL 1-5, stacking with worn armor) and Telekinesis from the wizard to the brute goblin, with the
        /// wizard's d20 forced to 20 and the goblin's to 1 (PHB p.292 combat maneuver: a bull rush with Int in place of
        /// Strength, no save; the caster does not move, so the push is 5 ft straight away from it). gob2 then attacks the
        /// fighter: the trace's AC must include Barkskin. After its cast the wizard raises Globe of Invulnerability (PHB p.236)
        /// through the shared step; in the fighter's later turn the globe blocks a 4th-level spell against the wizard (the
        /// static check stopped at 3rd before SPL-037) and lets a 5th-level one through. Round 2: the cleric casts Heal
        /// (PHB p.239) on the wounded, sickened fighter through the PC pipeline (SpellCaster.Cast, SpellEffectRouting, then
        /// the handler with the cast's result): it cures 10 points per caster level exactly once (the cast itself heals
        /// nothing, HealingResolvedByHandler) and ends sickened. The acolyte casts Dancing Lights on itself through the
        /// NPC executor (the same routing as the PC pipeline).
        /// The acolyte's slots are filled by preference (batch 15 step 6), so Magic Fang and Dancing Lights replace its last
        /// regular level-1 and level-0 spells (ReplacePrepared); the
        /// cleric and wizard get them in their first two slots of those levels, and the cleric gets Heal in its first two
        /// level-0 slots (no class or level check on prepared slots). The fighter has 200 extra hit points, so the heal
        /// is never capped by its maximum.
        /// </summary>
        private static ScenarioDef SpellBuffDispatch()
        {
            return Rules("rules/spell-buff-dispatch", "Spell-specific ApplySpellBuff branches run on the PC and NPC cast paths (SPL-037)")
                .Covers("SPL-037", "SPL-022", "PHB p.203", "PHB p.216", "PHB p.236", "PHB p.239", "PHB p.250", "PHB p.292", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("cleric", ActorSource.QuickStart("Cleric"), 5, 10, Control.Ui)
                .Pc("wizard", ActorSource.QuickStart("Wizard"), 5, 12, Control.Ui)
                .Pc("fighter", ActorSource.Stats(() => Fighter("Fighter", 3)), 6, 10, Control.Scripted)
                .Npc("acolyte", "evil_acolyte_test", 12, 10, Control.Scripted)
                .Npc("goblin", "goblin", 11, 10, Control.Idle)
                .Npc("gob2", "goblin", 7, 10, Control.Scripted)
                .Npc("brute", "goblin", 5, 15, Control.Idle)
                .Tweak("cleric", c =>
                {
                    PrepareTwice(c, 1, DND35e.Identifiers.SpellNames.MAGIC_FANG);
                    PrepareTwice(c, 0, DND35e.Identifiers.SpellNames.HEAL);
                })
                .Tweak("fighter", c => c.Stats.BonusMaxHP += 200)
                .Tweak("wizard", c => PrepareTwice(c, 0, DND35e.Identifiers.SpellNames.DANCING_LIGHTS))
                .Tweak("acolyte", c =>
                {
                    ReplacePrepared(c, null, DND35e.Identifiers.SpellNames.MAGIC_FANG);
                    ReplacePrepared(c, null, DND35e.Identifiers.SpellNames.DANCING_LIGHTS);
                })
                .Initiative("cleric", "wizard", "acolyte", "fighter", "gob2", "goblin", "brute")
                .Force(20, 20, GameManager.TelekinesisBullRushContext, 1)
                .Force(20, 1, "Bull rush defense", 1)
                .Turn("cleric", 1,
                    Step.Assert("Record the fighter's attack and damage bonuses", ctx => RecordBonuses(ctx, "fighter")),
                    Step.Cast(DND35e.Identifiers.SpellNames.MAGIC_FANG, "fighter"),
                    Step.Assert("Magic Fang on the PC path: +1 attack and damage, once (PHB p.250)", ctx => MagicFangOnce(ctx, "fighter")))
                .Turn("cleric", 2,
                    Step.Assert("Wound and sicken the fighter, and record its HP", WoundFighterForHeal),
                    Step.Cast(DND35e.Identifiers.SpellNames.HEAL, "fighter"),
                    Step.Assert("Heal on the PC path cures 10 per caster level once and ends sickened (PHB p.239)", HealedOnce))
                .Turn("wizard", 1,
                    Step.Cast(DND35e.Identifiers.SpellNames.DANCING_LIGHTS, "wizard"),
                    Step.Assert("Dancing Lights on the PC path: a Utility spell reaches its branch (tracked effect)", ctx => HasSpellEffect(ctx, "wizard", DND35e.Identifiers.SpellNames.DANCING_LIGHTS)),
                    Step.Assert("Globe of Invulnerability raised around the wizard (shared effect step)", GlobeOnWizard))
                .Turn("acolyte", 1,
                    Step.Assert("Record the goblin's attack and damage bonuses", ctx => RecordBonuses(ctx, "goblin")),
                    Step.Cast(DND35e.Identifiers.SpellNames.MAGIC_FANG, "goblin"),
                    Step.Assert("Magic Fang on the NPC path: +1 attack and damage, once (PHB p.250)", ctx => MagicFangOnce(ctx, "goblin")))
                .Turn("acolyte", 2,
                    Step.Cast(DND35e.Identifiers.SpellNames.DANCING_LIGHTS, "acolyte"),
                    Step.Assert("Dancing Lights on the NPC path: the same routing reaches the branch", ctx => HasSpellEffect(ctx, "acolyte", DND35e.Identifiers.SpellNames.DANCING_LIGHTS)))
                .Turn("fighter", 1,
                    Step.Assert("Barkskin adds its enhancement bonus to natural armor on top of worn armor (PHB p.203)", BarkskinOnFighter),
                    Step.Assert("Telekinesis bull rushes the brute 5 ft away from the wizard (PHB p.292, p.154)", TelekinesisPush),
                    Step.Assert("The globe blocks a 4th-level spell against the wizard and lets a 5th-level one through (PHB p.236)", GlobeBlocksFourthLevel))
                .Turn("fighter", 2, Step.Pass())
                .Turn("gob2", 1, Step.Attack("fighter"))
                .Turn("gob2", 2, Step.Pass())
                .Expect("The five casts ran (PC pipeline three times, NPC executor twice)", Expect.All(
                    Expect.StepStatus("cleric", 1, "Cast", 0, "done"),
                    Expect.StepStatus("cleric", 2, "Cast", 0, "done"),
                    Expect.StepStatus("wizard", 1, "Cast", 0, "done"),
                    Expect.StepStatus("acolyte", 1, "Cast", 0, "done"),
                    Expect.StepStatus("acolyte", 2, "Cast", 0, "done")))
                .Expect("Every dispatch check holds", Expect.AssertsPass())
                .Expect("gob2's attack meets the fighter's AC with Barkskin", v =>
                {
                    TraceEvent note = v.Of("note").FirstOrDefault(e => (e.Str("text") ?? "").StartsWith(SpellBuffNotePrefix + "barkskin expect-ac=", StringComparison.Ordinal));
                    if (note == null) return ExpectResult.Fail("no Barkskin AC note");
                    int want = int.Parse(note.Str("text").Substring(note.Str("text").IndexOf('=') + 1));
                    List<TraceEvent> attacks = v.Attacks("gob2", "fighter", false, 1);
                    if (attacks.Count == 0) return ExpectResult.Fail("no gob2 attack in round 1", note.Seq);
                    TraceEvent wrong = attacks.FirstOrDefault(e => e.Int("ac") != want);
                    return wrong == null
                        ? ExpectResult.Pass("attack against AC " + want, attacks[0].Seq)
                        : ExpectResult.Fail("attack against AC " + wrong.Int("ac") + ", expected " + want, wrong.Seq);
                })
                .Build();
        }

        private const string SpellBuffNotePrefix = "spl037 ";
        private static readonly Dictionary<string, int[]> _spellBuffBonusesBefore = new Dictionary<string, int[]>();

        private static bool RecordBonuses(ScenarioContext ctx, string key)
        {
            CharacterStats s = ctx.Get(key).Stats;
            _spellBuffBonusesBefore[key] = new[] { s.EffectAttackBonus, s.EffectWeaponDamageBonus };
            ctx.Note(SpellBuffNotePrefix + key + " morale attack " + s.EffectAttackBonus + ", damage " + s.EffectWeaponDamageBonus);
            return true;
        }

        private static bool MagicFangOnce(ScenarioContext ctx, string key)
        {
            CharacterController c = ctx.Get(key);
            if (!_spellBuffBonusesBefore.TryGetValue(key, out int[] before))
                return false;
            bool tracked = c.StatusEffectManager != null && c.StatusEffectManager.HasEffect(DND35e.Identifiers.SpellNames.MAGIC_FANG);
            ctx.Note(SpellBuffNotePrefix + key + " Magic Fang: attack " + before[0] + " -> " + c.Stats.EffectAttackBonus
                + ", damage " + before[1] + " -> " + c.Stats.EffectWeaponDamageBonus + ", tracked " + tracked);
            return tracked && c.Stats.EffectAttackBonus == before[0] + 1 && c.Stats.EffectWeaponDamageBonus == before[1] + 1;
        }

        private static bool HasSpellEffect(ScenarioContext ctx, string key, string spellId)
        {
            CharacterController c = ctx.Get(key);
            bool has = c.StatusEffectManager != null && c.StatusEffectManager.HasEffect(spellId);
            ctx.Note(SpellBuffNotePrefix + key + " has " + spellId + ": " + has);
            return has;
        }

        private static bool BarkskinOnFighter(ScenarioContext ctx)
        {
            CharacterController fighter = ctx.Get("fighter");
            CharacterController cleric = ctx.Get("cleric");
            SpellData barkskin = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.BARKSKIN);
            int before = fighter.Stats.ArmorClass;
            int armorBonus = fighter.Stats.SpellACBonus;
            ctx.Gm.Harness_ApplySpellBuff(cleric, fighter, barkskin.Clone());
            int cl = cleric.Stats.GetDomainBoostedCasterLevel(barkskin);
            int want = before + GameManager.BarkskinNaturalArmorBonus(cl);
            ctx.Note(SpellBuffNotePrefix + "barkskin CL " + cl + ": AC " + before + " -> " + fighter.Stats.ArmorClass + " (worn armor " + fighter.Stats.ArmorBonus + ")");
            ctx.Note(SpellBuffNotePrefix + "barkskin expect-ac=" + want);
            return fighter.Stats.ArmorClass == want && fighter.Stats.SpellACBonus == armorBonus
                && fighter.StatusEffectManager.HasEffect(DND35e.Identifiers.SpellNames.BARKSKIN);
        }

        private static int _healHpBefore = int.MinValue;

        private static bool WoundFighterForHeal(ScenarioContext ctx)
        {
            CharacterController fighter = ctx.Get("fighter");
            fighter.Stats.CurrentHP = 5;
            fighter.ApplyCondition(CombatConditionType.Sickened, 10, "Scenario");
            _healHpBefore = fighter.Stats.CurrentHP;
            ctx.Note(SpellBuffNotePrefix + "heal: fighter HP " + _healHpBefore + " of " + fighter.Stats.TotalMaxHP
                + ", sickened " + fighter.HasCondition(CombatConditionType.Sickened));
            return fighter.HasCondition(CombatConditionType.Sickened);
        }

        private static bool HealedOnce(ScenarioContext ctx)
        {
            CharacterController fighter = ctx.Get("fighter");
            CharacterController cleric = ctx.Get("cleric");
            int cl = SpellCastingHelper.GetEffectiveCasterLevel(cleric, SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.HEAL));
            int want = Mathf.Min(fighter.Stats.TotalMaxHP, _healHpBefore + GameManager.HealAmount(cl));
            bool sickened = fighter.HasCondition(CombatConditionType.Sickened);
            ctx.Note(SpellBuffNotePrefix + "heal CL " + cl + ": HP " + _healHpBefore + " -> " + fighter.Stats.CurrentHP
                + " (expected " + want + "), sickened " + sickened);
            return _healHpBefore != int.MinValue && fighter.Stats.CurrentHP == want && !sickened;
        }

        private static bool GlobeOnWizard(ScenarioContext ctx)
        {
            CharacterController wizard = ctx.Get("wizard");
            ctx.Gm.Harness_ApplySpellBuff(wizard, wizard, SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.GLOBE_OF_INVULNERABILITY).Clone());
            return wizard.StatusEffectManager != null && wizard.StatusEffectManager.HasEffect(DND35e.Identifiers.SpellNames.GLOBE_OF_INVULNERABILITY);
        }

        /// <summary>A later turn, so the globe's squares exist (they are computed in its Start, the frame after it is created).</summary>
        private static bool GlobeBlocksFourthLevel(ScenarioContext ctx)
        {
            CharacterController wizard = ctx.Get("wizard");
            SpellData fourth = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.PHANTASMAL_KILLER);
            SpellData fifth = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.TELEKINESIS);
            bool blocksFourth = LesserGlobeOfInvulnerabilityAreaEffect.DoesAnyGlobeBlockSpell(fourth, wizard);
            bool blocksFifth = LesserGlobeOfInvulnerabilityAreaEffect.DoesAnyGlobeBlockSpell(fifth, wizard);
            ctx.Note(SpellBuffNotePrefix + "globe blocks level " + fourth.SpellLevel + ": " + blocksFourth + ", level " + fifth.SpellLevel + ": " + blocksFifth);
            return fourth.SpellLevel == 4 && blocksFourth && fifth.SpellLevel == 5 && !blocksFifth;
        }

        private static bool TelekinesisPush(ScenarioContext ctx)
        {
            CharacterController wizard = ctx.Get("wizard");
            CharacterController brute = ctx.Get("brute");
            Vector2Int from = brute.GridPosition;
            Vector2Int want = from + BullRushRules.GetPushDirection(wizard, brute);
            var landed = new SpellResult { Success = true, AttackHit = true };
            ctx.Gm.Harness_ApplySpellBuff(wizard, brute, SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.TELEKINESIS).Clone(), landed);
            ctx.Note(SpellBuffNotePrefix + "telekinesis brute " + from + " -> " + brute.GridPosition + " (expected " + want + ")");
            return brute.GridPosition == want && wizard.GridPosition == new Vector2Int(5, 12);
        }

        // ── Weapon damage modifier (CMB-003) ──

        /// <summary>
        /// CMB-003: the weapon damage modifier is built once (CharacterController.BuildWeaponDamageBonus) for every attack
        /// path, so morale and situational terms reach weapon damage on the PC and NPC paths alike. Each round:
        /// "inspired" (a Stats fighter, STR 16, longsword with the off hand empty, so in two hands: 1-1/2 x STR, PHB p.113,
        /// R6, combat basics step 2, CMB-272; NPC attack path) gets Inspire Courage +1 (PHB p.29) and attacks a dummy: +4 STR
        /// +1 morale = +5. "favored" (a Ui fighter with Power Attack, the PC Attack button, the same longsword in two hands)
        /// gets Divine Favor (PHB p.224, +1 at CL 1-5) and Power Attack 2, doubled in two hands (PHB p.98; CHR-127): +4 +4 +1 = +9. The orc warrior (STR 17,
        /// greataxe two-handed: 1-1/2 x +3 = +4, PHB p.134) is Sickened (-2 weapon damage, DMG p.301): +2. The wolf (STR 13,
        /// its one bite at 1-1/2 x +1 = +1, MM p.283) has Magic Fang (+1, PHB p.250): +2. For every hit the trace's dmgMod
        /// must be that total, its terms must name the sources, and the weapon damage must be the dice roll plus dmgMod
        /// (once per roll, so times the multiplier on a critical, CMB-004) and equal the damage dealt (no DR or riders here). Before the fix the morale
        /// and condition terms were never added (Inspire Courage, Divine Favor and Magic Fang dealt nothing extra).
        /// </summary>
        private static ScenarioDef WeaponDamageModifier()
        {
            return Rules("rules/weapon-damage-modifier", "Morale, Power Attack, two-handed Strength, Sickened and Magic Fang reach weapon damage on the PC and NPC paths (PHB p.29, p.98, p.134; DMG p.301; CMB-003)")
                .Covers("CMB-003", "PHB p.29", "PHB p.98", "PHB p.134", "PHB p.224", "PHB p.250", "DMG p.301", "MM p.283", "MM p.312", "PC_NPC_PARITY")
                .MaxRounds(3)
                .Pc("inspired", ActorSource.Stats(() => Fighter("Inspired", 3)), 3, 3, Control.Scripted)
                .Pc("favored", ActorSource.Stats(() => Fighter("Favored", 3, "Power Attack")), 3, 8, Control.Ui)
                .Pc("p1", ActorSource.Stats(() => Fighter("Target1", 3)), 13, 3, Control.Scripted)
                .Pc("p2", ActorSource.Stats(() => Fighter("Target2", 3)), 13, 8, Control.Scripted)
                .Npc("d1", "target_dummy", 4, 3, Control.Idle)
                .Npc("d2", "target_dummy", 4, 8, Control.Idle)
                .Npc("orc", "orc_warrior", 12, 3, Control.Scripted)
                .Npc("wolf", "wolf", 12, 8, Control.Scripted)
                .Tweak("inspired", StripOffHand)
                .Tweak("favored", StripOffHand)
                .Tweak("p1", UnarmoredSturdyDummy)
                .Tweak("p2", UnarmoredSturdyDummy)
                .Tweak("d1", SturdyDummy)
                .Tweak("d2", SturdyDummy)
                .Initiative("inspired", "favored", "orc", "wolf", "p1", "p2", "d1", "d2")
                .Turn("inspired", 0, Step.Assert("Inspire Courage +1 on the inspired fighter with a plain longsword", InspireFighter), Step.Attack("d1"))
                .Turn("favored", 0, Step.Assert("Divine Favor and Power Attack 2 on the favored fighter", FavorFighter), Step.Attack("d2"))
                .Turn("orc", 0, Step.Assert("The orc warrior is sickened and holds its greataxe", SickenOrc), Step.Attack("p1"))
                .Turn("wolf", 0, Step.Assert("Magic Fang on the wolf", FangWolf), Step.Attack("p2"))
                .Turn("p1", 0, Step.Pass())
                .Turn("p2", 0, Step.Pass())
                .Expect("Every setup check holds", Expect.AssertsPass())
                .Expect("NPC path: longsword in two hands 1-1/2 x STR +4 and Inspire Courage +1 = +5 on every hit (PHB p.29, p.113, p.134; CMB-272)",
                    WeaponDamageTerms("inspired", 5, "1.5× STR (two hands):4", "Inspire Courage:1"))
                .Expect("PC Attack button: two hands 1-1/2 x STR +4, Power Attack 2 doubled +4, Divine Favor +1 = +9 on every hit (PHB p.98, p.113, p.224; CHR-127)",
                    WeaponDamageTerms("favored", 9, "1.5× STR (two hands):4", "Power Attack:4", "Divine Favor:1"))
                .Expect("NPC orc: greataxe 1-1/2 x STR +4 and Sickened -2 = +2 on every hit (PHB p.134, DMG p.301)",
                    WeaponDamageTerms("orc", 2, "1.5× STR:4", "Sickened:-2"))
                .Expect("NPC wolf: bite 1-1/2 x STR +1 and Magic Fang +1 = +2 on every hit (MM p.283, PHB p.250)",
                    WeaponDamageTerms("wolf", 2, "1.5× STR:1", "Magic Fang:1"))
                .Build();
        }

        private const string WeaponDamageNotePrefix = "cmb003 ";

        // ── Strength penalty on damage (CMB-161) ──

        /// <summary>
        /// CMB-161 (owner interpretation 2026-10-11): a Strength penalty always applies in full to damage (PHB p.113-114,
        /// p.134); only a bonus is halved for an off-hand or secondary attack or multiplied for a two-handed or sole natural
        /// attack (MM p.312). Every actor has STR 6 (-2) and every d20 rolls a natural 20, so every attack hits (and
        /// confirms; the expectation reads the per-roll modifier). "weak" (a Ui fighter, the PC Attack button) swings a
        /// greatsword two-handed: -2, not 1-1/2 x -2 = -3. The wolf (NPC path, its one bite at 1-1/2 x STR, MM p.283):
        /// -2, not -3. The black bear (NPC path, two primary claws and a secondary bite at 1/2 STR, MM p.269): -2 on every
        /// attack, not -1 on the bite. Before the fix the natural attacks scaled the penalty (-3 on the wolf's bite, -1 on
        /// the bear's bite).
        /// </summary>
        private static ScenarioDef StrengthPenaltyDamage()
        {
            return Rules("rules/strength-penalty-damage", "A Strength penalty applies in full to two-handed, sole natural and secondary natural attacks, PC and NPC (PHB p.113-114; MM p.312; CMB-161)")
                .Covers("CMB-161", "PHB p.113", "PHB p.114", "PHB p.134", "MM p.312", "MM p.283", "MM p.269", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("weak", ActorSource.Stats(() => WeakFighter("Weakling")), 3, 3, Control.Ui)
                .Pc("p1", ActorSource.Stats(() => Fighter("Target1", 3)), 13, 3, Control.Scripted)
                .Pc("p2", ActorSource.Stats(() => Fighter("Target2", 3)), 13, 8, Control.Scripted)
                .Npc("d1", "target_dummy", 4, 3, Control.Idle)
                .Npc("bear", "black_bear", 12, 3, Control.Scripted)
                .Npc("wolf", "wolf", 12, 8, Control.Scripted)
                .Tweak("weak", EquipGreatsword)
                .Tweak("p1", UnarmoredSturdyDummy)
                .Tweak("p2", UnarmoredSturdyDummy)
                .Tweak("d1", SturdyDummy)
                .Tweak("bear", WeakenToStr6)
                .Tweak("wolf", WeakenToStr6)
                .Force(20, 20, null, -1)
                .Initiative("weak", "bear", "wolf", "p1", "p2", "d1")
                .Turn("weak", 1, Step.Assert("The weak fighter has STR 6 and a plain greatsword", ctx => StrengthIs(ctx, "weak", 6) && PlainWeapon(ctx, "weak", "Greatsword")), Step.Attack("d1"))
                .Turn("bear", 1, Step.Assert("The black bear has STR 6", ctx => StrengthIs(ctx, "bear", 6)), Step.Attack("p1"))
                .Turn("wolf", 1, Step.Assert("The wolf has STR 6", ctx => StrengthIs(ctx, "wolf", 6)), Step.Attack("p2"))
                .Turn("p1", 1, Step.Pass())
                .Turn("p2", 1, Step.Pass())
                .Expect("Every setup check holds", Expect.AssertsPass())
                .Expect("PC Attack button: greatsword two-handed at STR 6 adds -2, not -3, listed as plain STR (PHB p.113-114)",
                    WeaponDamageTerms("weak", -2, "STR:-2"))
                .Expect("NPC wolf: its sole bite at STR 6 adds -2, not -3, listed as plain STR (MM p.312; CMB-161)",
                    WeaponDamageTerms("wolf", -2, "STR:-2"))
                .Expect("NPC black bear: claws and the secondary bite at STR 6 all add -2, the bite not -1 (MM p.312; CMB-161)",
                    WeaponDamageTerms("bear", -2, "STR:-2"))
                .Expect("NPC black bear: the full attack hits with both claws (1d4) and the secondary bite (1d6), the bite at -2 (MM p.269; CMB-161)",
                    HitsByDice("bear", -2, ("1d4", 2), ("1d6", 1)))
                .Build();
        }

        /// <summary><see cref="Fighter"/> with STR 6 (-2).</summary>
        private static CharacterStats WeakFighter(string name)
        {
            CharacterStats s = Fighter(name, 3);
            s.STR = 6;
            return s;
        }

        /// <summary>Removes the Fighter kit's off-hand items and wields a plain greatsword in both hands.</summary>
        private static void EquipGreatsword(CharacterController c)
        {
            StripOffHand(c);
            InventoryComponent inv = c.GetComponent<InventoryComponent>();
            if (inv == null || inv.CharacterInventory == null)
                return;
            inv.CharacterInventory.DirectEquip(ItemDatabase.CloneItem(DND35e.Identifiers.ItemID.WeaponGreatsword), EquipSlot.RightHand);
            inv.CharacterInventory.RecalculateStats();
        }

        /// <summary>Sets the creature's Strength to 6 (-2), so every damage roll carries a Strength penalty.</summary>
        private static void WeakenToStr6(CharacterController c) => c.Stats.STR = 6;

        private static bool StrengthIs(ScenarioContext ctx, string key, int str)
        {
            CharacterStats s = ctx.Get(key).Stats;
            ctx.Note(WeaponDamageNotePrefix + key + " STR " + s.STR + " (mod " + s.STRMod + ")");
            return s.STR == str && s.STRMod == -2;
        }

        // ── Critical damage (CMB-004) ───────────────────────────────────

        /// <summary>
        /// CMB-004: a confirmed critical hit rolls the weapon damage, every static modifier included, the multiplier number
        /// of times and adds the rolls (PHB p.134, p.140); sneak attack dice are added once; a creature immune to critical
        /// hits takes normal damage (MM p.317; CMB-064). Every d20 rolls a natural 20, so every attack threatens and
        /// confirms. "favored" (a Ui fighter, the PC Attack button) with Divine Favor and Power Attack 2: longsword
        /// 19-20/x2 held with the off hand empty, so in two hands (R6, combat basics step 2): 1-1/2 x STR +4, Power Attack
        /// doubled +4 and Divine Favor +1 = +9 per roll, so 2d8 + 18. The orc warrior (NPC path): greataxe x3 with 1-1/2 x STR +4, so 3d12 + 12.
        /// The Quick Start rogue (Scripted, NPC path) acts before its dummy, which is still flat-footed (PHB p.137, CMB-028): its weapon damage is
        /// rolled twice with its modifier and its sneak attack dice are added once. "inspired" (Stats fighter, NPC path)
        /// attacks a zombie: the natural 20 is a threat and the confirmation (also a 20) succeeds, but the zombie is not
        /// subject to critical hits, so the damage is 1d8 + 5 once (the longsword in two hands, 1-1/2 x STR +4, and Inspire
        /// Courage +1) and only the weapon's critical-hit effects would apply
        /// (DMG p.222, "Magic Weapons and Critical Hits").
        /// Before the fix a critical multiplied only the dice (2d8 + 6, 3d12 + 4) and the zombie took a critical.
        /// </summary>
        private static ScenarioDef CriticalDamage()
        {
            return Rules("rules/critical-damage", "A critical hit rolls the weapon damage with all its modifiers x times; sneak attack is added once; undead take normal damage (PHB p.134, p.140; MM p.317; CMB-004)")
                .Covers("CMB-004", "CMB-064", "CMB-028", "PHB p.134", "PHB p.137", "PHB p.140", "PHB p.98", "PHB p.224", "MM p.317", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("rogue", ActorSource.QuickStart("Rogue"), 3, 3, Control.Scripted)
                .Pc("favored", ActorSource.Stats(() => Fighter("Favored", 3, "Power Attack")), 3, 8, Control.Ui)
                .Pc("inspired", ActorSource.Stats(() => Fighter("Inspired", 3)), 3, 13, Control.Scripted)
                .Pc("p1", ActorSource.Stats(() => Fighter("Target1", 3)), 13, 8, Control.Scripted)
                .Npc("d3", "target_dummy", 4, 3, Control.Idle)
                .Npc("d1", "target_dummy", 4, 8, Control.Idle)
                .Npc("zombie", "zombie_shambler", 4, 13, Control.Idle)
                .Npc("orc", "orc_warrior", 12, 8, Control.Scripted)
                .Tweak("favored", StripOffHand)
                .Tweak("inspired", StripOffHand)
                .Tweak("p1", UnarmoredSturdyDummy)
                .Tweak("d1", SturdyDummy)
                .Tweak("d3", SturdyDummy)
                .Tweak("zombie", SturdyDummy)
                .Force(20, 20, null, -1)
                .Initiative("rogue", "favored", "inspired", "orc", "p1", "d1", "d3", "zombie")
                .Turn("rogue", 1, Step.Attack("d3"))
                .Turn("favored", 1, Step.Assert("Divine Favor and Power Attack 2 on the favored fighter", FavorFighter), Step.Attack("d1"))
                .Turn("inspired", 1, Step.Assert("Inspire Courage +1 on the inspired fighter with a plain longsword", InspireFighter), Step.Attack("zombie"))
                .Turn("orc", 1, Step.Assert("The orc warrior holds a plain greataxe", ctx => PlainWeapon(ctx, "orc", "Greataxe")), Step.Attack("p1"))
                .Turn("p1", 1, Step.Pass())
                .Expect("Every setup check holds", Expect.AssertsPass())
                .Expect("PC Attack button: longsword in two hands x2, (1d8 + 9) twice = 2d8 + 18 on every hit (PHB p.98, p.113, p.134, p.140)",
                    CriticalHits("favored", "d1", 2, 1, 8, 9, sneak: false))
                .Expect("NPC orc: greataxe x3, (1d12 + 4) three times = 3d12 + 12 on every hit (PHB p.134, p.140)",
                    CriticalHits("orc", "p1", 3, 1, 12, 4, sneak: false))
                .Expect("Rogue against a flat-footed dummy: weapon damage rolled twice with its modifier, sneak attack added once (PHB p.134, p.140)",
                    CriticalHits("rogue", "d3", 2, 0, 0, null, sneak: true))
                .Expect("A zombie is not subject to critical hits: a confirmed threat deals 1d8 + 5 once (MM p.317, DMG p.222; CMB-064)",
                    CritImmuneHits("inspired", "zombie", 1, 8, 5))
                .Build();
        }

        /// <summary>
        /// Every hit by <paramref name="attacker"/> on <paramref name="target"/> is a confirmed critical whose weapon damage
        /// was rolled <paramref name="mult"/> times: dmgRolls = mult, the dice roll within mult x count dice of
        /// <paramref name="sides"/> sides (count 0: not checked), dmgMod = <paramref name="mod"/> (null: the traced one),
        /// weapon damage = max(1, dice roll + dmgMod x mult), and damage dealt = weapon damage, plus the sneak attack
        /// damage once when <paramref name="sneak"/>. Inconclusive when it never hit.
        /// </summary>
        private static Func<TraceView, ExpectResult> CriticalHits(string attacker, string target, int mult, int count, int sides, int? mod, bool sneak)
        {
            return v =>
            {
                List<TraceEvent> hits = v.Attacks(attacker, target).Where(e => e.Bool("hit")).ToList();
                if (hits.Count == 0)
                    return ExpectResult.Inconclusive(attacker + " never hit " + target);
                foreach (TraceEvent h in hits)
                {
                    int dmgMod = h.Int("dmgMod", int.MinValue);
                    int rolls = h.Int("dmgRolls");
                    int baseRoll = h.Int("baseRoll");
                    int weaponDmg = h.Int("weaponDmg");
                    int sneakDmg = h.Int("sneakDmg");
                    int want = Mathf.Max(1, baseRoll + dmgMod * mult);
                    string got = "confirmed " + h.Bool("confirmed") + ", dmgRolls " + rolls + ", dice " + h.Str("dice") + " roll " + baseRoll
                        + ", dmgMod " + dmgMod + " [" + h.Str("dmgTerms") + "], weapon damage " + weaponDmg + ", sneak " + h.Bool("sneak") + " " + sneakDmg
                        + ", dealt " + h.Int("dmg");
                    if (!h.Bool("confirmed") || rolls != mult)
                        return ExpectResult.Fail(got + "; expected a confirmed x" + mult + " critical", h.Seq);
                    if (count > 0 && (h.Str("dice") != count + "d" + sides || baseRoll < count * mult || baseRoll > count * mult * sides))
                        return ExpectResult.Fail(got + "; expected " + (count * mult) + "d" + sides + " in all", h.Seq);
                    if (mod.HasValue && dmgMod != mod.Value)
                        return ExpectResult.Fail(got + "; expected dmgMod " + mod.Value, h.Seq);
                    if (weaponDmg != want)
                        return ExpectResult.Fail(got + "; expected weapon damage " + want + " (the modifier on each of " + mult + " rolls)", h.Seq);
                    if (sneak && (!h.Bool("sneak") || sneakDmg < 1))
                        return ExpectResult.Fail(got + "; expected sneak attack", h.Seq);
                    if (h.Int("dmg") != weaponDmg + (sneak ? sneakDmg : 0))
                        return ExpectResult.Fail(got + "; expected damage dealt " + (weaponDmg + (sneak ? sneakDmg : 0)) + (sneak ? " (sneak attack once)" : string.Empty), h.Seq);
                }
                return ExpectResult.Pass(hits.Count + " critical hit(s), each x" + mult + " with the modifier on every roll", hits.Select(e => e.Seq).ToArray());
            };
        }

        /// <summary>
        /// Every attack by <paramref name="attacker"/> on <paramref name="target"/> (a creature immune to critical hits)
        /// that threatens and is confirmed (every d20 is a 20) is a normal hit: critImmune and critEffects (the weapon's
        /// critical-hit effects only, DMG p.222), not a confirmed critical, dmgRolls 1, dice roll within
        /// <paramref name="count"/>d<paramref name="sides"/>, dmgMod <paramref name="mod"/>, weapon damage = max(1, roll + mod).
        /// </summary>
        private static Func<TraceView, ExpectResult> CritImmuneHits(string attacker, string target, int count, int sides, int mod)
        {
            return v =>
            {
                List<TraceEvent> hits = v.Attacks(attacker, target).Where(e => e.Bool("hit") && e.Bool("threat")).ToList();
                if (hits.Count == 0)
                    return ExpectResult.Inconclusive(attacker + " never threatened " + target);
                foreach (TraceEvent h in hits)
                {
                    int baseRoll = h.Int("baseRoll");
                    int weaponDmg = h.Int("weaponDmg");
                    string got = "threat " + h.Bool("threat") + ", critImmune " + h.Bool("critImmune") + ", critEffects " + h.Bool("critEffects")
                        + ", confirmed " + h.Bool("confirmed") + ", dmgRolls " + h.Int("dmgRolls") + ", roll " + baseRoll + ", dmgMod " + h.Int("dmgMod")
                        + ", weapon damage " + weaponDmg;
                    if (!h.Bool("critImmune") || !h.Bool("critEffects") || h.Bool("confirmed") || h.Int("dmgRolls") != 1)
                        return ExpectResult.Fail(got + "; expected a normal hit (immune to critical hits)", h.Seq);
                    if (h.Str("dice") != count + "d" + sides || baseRoll < count || baseRoll > count * sides || h.Int("dmgMod") != mod)
                        return ExpectResult.Fail(got + "; expected " + count + "d" + sides + " + " + mod, h.Seq);
                    if (weaponDmg != Mathf.Max(1, baseRoll + mod))
                        return ExpectResult.Fail(got + "; expected weapon damage " + Mathf.Max(1, baseRoll + mod), h.Seq);
                }
                return ExpectResult.Pass(hits.Count + " threat(s) on an immune target, normal damage", hits.Select(e => e.Seq).ToArray());
            };
        }

        // ── Flat-footed at the start of a battle (CMB-028) ──────────────

        private const string FlatFootedNotePrefix = "cmb028 ";

        /// <summary>
        /// CMB-028: every combatant is flat-footed until its first turn of the battle (PHB p.137): no Dexterity bonus to AC
        /// and no attacks of opportunity; uncanny dodge keeps the Dexterity bonus (barbarian 2nd level, PHB p.26); Combat
        /// Reflexes allows attacks of opportunity (PHB p.92). Each attacker attacks the same target in round 1, before the
        /// target's first turn, and in round 2, after it: the AC rolled against must rise by the target's +3 Dexterity bonus
        /// (DEX 16, no armor), and not at all for the barbarian. "hero" (a Ui fighter, the PC Attack button) attacks the NPC
        /// orc "orcA"; the NPC orc "orcB" attacks the PC fighter "target"; the NPC orc "orcC" attacks the PC barbarian 2
        /// "barb". The PC "runner" moves away from three NPC orcs in round 1: "guardEarly" has had its turn and takes its AoO,
        /// "guardLate" has not and takes none, "reflex" has not but has Combat Reflexes and takes its AoO. Assert steps check
        /// each target's state (flat-footed, DEX +3, uncanny dodge) right before each attack.
        /// Before the fix nobody was ever flat-footed: the AC was the same in both rounds and "guardLate" took an AoO.
        /// </summary>
        private static ScenarioDef FlatFootedStart()
        {
            return Rules("rules/flat-footed-start", "Everyone is flat-footed until its first turn: no Dexterity bonus to AC, no AoOs; uncanny dodge and Combat Reflexes (PHB p.137; CMB-028)")
                .Covers("CMB-028", "PHB p.137", "PHB p.26", "PHB p.92", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("hero", ActorSource.Stats(() => Fighter("Hero", 3)), 3, 3, Control.Ui)
                .Npc("orcA", "orc_warrior", 4, 3, Control.Scripted)
                .Npc("orcB", "orc_warrior", 4, 7, Control.Scripted)
                .Pc("target", ActorSource.Stats(() => Fighter("Target", 3)), 3, 7, Control.Scripted)
                .Npc("orcC", "orc_warrior", 4, 11, Control.Scripted)
                .Pc("barb", ActorSource.Stats(() => FlatFootedBarbarian("Barbarian")), 3, 11, Control.Scripted)
                .Pc("runner", ActorSource.Stats(() => Fighter("Runner", 3)), 11, 10, Control.Scripted)
                .Npc("guardEarly", "orc_warrior", 12, 10, Control.Scripted)
                .Npc("guardLate", "orc_warrior", 10, 10, Control.Scripted)
                .Npc("reflex", "orc_warrior", 11, 9, Control.Scripted)
                .Tweak("hero", StripOffHand)
                .Tweak("orcA", NimbleUnarmoredTarget)
                .Tweak("target", NimbleUnarmoredTarget)
                .Tweak("barb", NimbleUnarmoredTarget)
                .Tweak("runner", SturdyDummy)
                .Tweak("reflex", c => c.Stats.Feats.Add("Combat Reflexes"))
                .Initiative("hero", "orcB", "orcC", "guardEarly", "runner", "orcA", "target", "barb", "guardLate", "reflex")
                .Turn("hero", 1, Step.Assert("hero is not flat-footed on its turn; orcA is, with DEX +3 and no uncanny dodge",
                        ctx => FlatFootedState(ctx, "hero", false, false, false) && FlatFootedState(ctx, "orcA", true, true, false)),
                    Step.Attack("orcA"))
                .Turn("hero", 2, Step.Assert("orcA is no longer flat-footed", ctx => FlatFootedState(ctx, "orcA", false, true, false)), Step.Attack("orcA"))
                .Turn("orcB", 1, Step.Assert("target is flat-footed, DEX +3", ctx => FlatFootedState(ctx, "target", true, true, false)), Step.Attack("target"))
                .Turn("orcB", 2, Step.Assert("target is no longer flat-footed", ctx => FlatFootedState(ctx, "target", false, true, false)), Step.Attack("target"))
                .Turn("orcC", 1, Step.Assert("barb is flat-footed, DEX +3, with uncanny dodge", ctx => FlatFootedState(ctx, "barb", true, true, true)), Step.Attack("barb"))
                .Turn("orcC", 2, Step.Assert("barb is no longer flat-footed", ctx => FlatFootedState(ctx, "barb", false, true, true)), Step.Attack("barb"))
                .Turn("guardEarly", 0, Step.Pass())
                .Turn("runner", 1, Step.Assert("guardEarly has acted; guardLate and reflex are still flat-footed",
                        ctx => FlatFootedState(ctx, "guardEarly", false, false, false) && FlatFootedState(ctx, "guardLate", true, false, false)
                            && FlatFootedState(ctx, "reflex", true, false, false)),
                    Step.Move(11, 15))
                .Turn("runner", 2, Step.Pass())
                .Turn("orcA", 0, Step.Pass())
                .Turn("target", 0, Step.Pass())
                .Turn("barb", 0, Step.Pass())
                .Turn("guardLate", 0, Step.Pass())
                .Turn("reflex", 0, Step.Pass())
                .Expect("Every setup check holds", Expect.AssertsPass())
                .Expect("PC Attack button against a flat-footed NPC: the round-1 AC lacks the +3 Dexterity bonus (PHB p.137)",
                    FlatFootedAcRise("hero", "orcA", 3))
                .Expect("NPC attack against a flat-footed PC: the round-1 AC lacks the +3 Dexterity bonus (PHB p.137)",
                    FlatFootedAcRise("orcB", "target", 3))
                .Expect("Uncanny dodge: the flat-footed barbarian keeps its Dexterity bonus, the same AC in both rounds (PHB p.26)",
                    FlatFootedAcRise("orcC", "barb", 0))
                .Expect("The runner's move is done", Expect.StepStatus("runner", 1, "Move", 0, "done"))
                .Expect("guardEarly, which has had its turn, takes its AoO (PHB p.137)",
                    Expect.Count("aoo", e => e.Str("by") == "guardEarly" && e.Str("target") == "runner", 1, 1))
                .Expect("guardLate, still flat-footed, takes no AoO (PHB p.137)",
                    Expect.None("aoo", e => e.Str("by") == "guardLate"))
                .Expect("reflex, flat-footed but with Combat Reflexes, takes its AoO (PHB p.92)",
                    Expect.Count("aoo", e => e.Str("by") == "reflex" && e.Str("target") == "runner", 1, 1))
                .Expect("No other AoO", Expect.Count("aoo", null, 2, 2))
                .Expect("Each of the ten combatants stops being flat-footed in round 1, once", FlatFootedEndsInRoundOne(10))
                .Build();
        }

        /// <summary>A Human barbarian 2 (uncanny dodge, PHB p.26): STR 14, DEX 12, CON 14; BAB through BaseAttackBonusOverride.</summary>
        private static CharacterStats FlatFootedBarbarian(string name)
        {
            var s = new CharacterStats(
                name: name, level: 2, characterClass: "Barbarian",
                str: 14, dex: 12, con: 14, wis: 10, intelligence: 10, cha: 10,
                bab: 2, armorBonus: 0, shieldBonus: 0,
                damageDice: 12, damageCount: 1, bonusDamage: 0,
                baseSpeed: 6, atkRange: 1, baseHitDieHP: 24, raceName: "Human");
            s.BaseAttackBonusOverride = 2;
            return s;
        }

        /// <summary>An <see cref="UnarmoredSturdyDummy"/> with DEX 16 (+3 to AC, no armor to cap it).</summary>
        private static void NimbleUnarmoredTarget(CharacterController c)
        {
            UnarmoredSturdyDummy(c);
            c.Stats.BaseDEX = 16;
            c.Stats.DEX = 16;
        }

        /// <summary>
        /// Notes <paramref name="key"/>'s flat-footed state; true when it is flat-footed as expected, its DEX modifier is +3
        /// (when <paramref name="checkDex"/>) and its uncanny dodge is as expected.
        /// </summary>
        private static bool FlatFootedState(ScenarioContext ctx, string key, bool flatFooted, bool checkDex, bool uncannyDodge)
        {
            CharacterController c = ctx.Get(key);
            CharacterStats s = c.Stats;
            bool ff = c.HasCondition(CombatConditionType.FlatFooted);
            ctx.Note(FlatFootedNotePrefix + key + " r" + ctx.Gm.CurrentRound + " flatFooted " + ff + " dexMod " + s.DEXMod
                + " dexToAc " + s.DexToArmorClass + " uncannyDodge " + s.HasUncannyDodge + " ac " + s.ArmorClass);
            return ff == flatFooted && (!checkDex || s.DEXMod == 3) && s.HasUncannyDodge == uncannyDodge;
        }

        /// <summary>
        /// <paramref name="attacker"/>'s round-2 attack on <paramref name="target"/> faced an AC exactly <paramref name="rise"/>
        /// higher than its round-1 attack (the target flat-footed in round 1 only).
        /// </summary>
        private static Func<TraceView, ExpectResult> FlatFootedAcRise(string attacker, string target, int rise)
        {
            return v =>
            {
                List<TraceEvent> r1 = v.Attacks(attacker, target, false, 1);
                List<TraceEvent> r2 = v.Attacks(attacker, target, false, 2);
                if (r1.Count == 0 || r2.Count == 0)
                    return ExpectResult.Inconclusive(attacker + " attacked " + target + " " + r1.Count + " time(s) in round 1 and " + r2.Count + " in round 2");
                int ac1 = r1[0].Int("ac"), ac2 = r2[0].Int("ac");
                string got = "round-1 AC " + ac1 + ", round-2 AC " + ac2;
                return ac2 - ac1 == rise
                    ? ExpectResult.Pass(got, r1[0].Seq, r2[0].Seq)
                    : ExpectResult.Fail(got + "; expected a rise of " + rise, r1[0].Seq, r2[0].Seq);
            };
        }

        /// <summary>Exactly <paramref name="actors"/> actors lose FlatFooted in round 1, each once, and nobody gains it during the fight.</summary>
        private static Func<TraceView, ExpectResult> FlatFootedEndsInRoundOne(int actors)
        {
            return v =>
            {
                List<TraceEvent> ended = v.Conds(null, CombatConditionType.FlatFooted).Where(e => !e.Bool("added")).ToList();
                List<string> keys = ended.Select(e => e.Str("actor")).ToList();
                string got = "ended for [" + string.Join(",", keys) + "] in rounds [" + string.Join(",", ended.Select(e => e.Round)) + "]";
                if (keys.Count != actors || keys.Distinct().Count() != actors || ended.Any(e => e.Round != 1))
                    return ExpectResult.Fail(got + "; expected " + actors + " distinct actors, each once, in round 1", ended.Select(e => e.Seq).ToArray());
                if (v.Conds(null, CombatConditionType.FlatFooted).Any(e => e.Bool("added") && e.Round >= 1))
                    return ExpectResult.Fail(got + "; FlatFooted was applied again during the fight");
                return ExpectResult.Pass(got, ended.Select(e => e.Seq).ToArray());
            };
        }

        // ── Racial traits (CHR-019, CRE-038) ────────────────────────────

        private const string RacialAcNotePrefix = "chr019 ac ";

        /// <summary>
        /// CHR-019 and CRE-038: the combat racial traits on the PC and NPC paths. Two clusters, no flanking for the attacks
        /// whose modifiers are compared. A dwarf PC fighter (Stats, Scripted) attacks a goblin in round 1 and a human warrior
        /// in round 2: the round-1 modifier is exactly 1 higher (+1 against goblinoids, PHB p.15). An ogre (giant type,
        /// MM p.199) and a goblin each attack the dwarf in round 1, after the dwarf has acted: the AC the ogre rolls against
        /// is the dwarf's AC + 4 (dodge against giants), the goblin's is the plain AC. The NPC dwarf_warrior, now a Dwarf
        /// (CRE-038), attacks a half-orc PC in round 1 and a PC stand-in of the giant type (CreatureType "Giant") in round 2:
        /// +1 against the half-orc (orc blood, PHB p.19); the giant stand-in and the half-orc each attack it once it has
        /// acted, and only the giant faces AC + 4. Each attacker notes its target's AC in an Assert step right before the
        /// attack. The dwarf's round-1 Assert also checks the spawned NPC races: dwarf_warrior is a Dwarf with its MM DEX 11
        /// and 20 ft. speed, elf_warrior is immune to sleep, halfling_warrior has +1 on all saves. Targets get +200 HP
        /// (SturdyDummy) so every planned attack happens. Before the fix NPCs had no race, the dodge against giants was
        /// display-only and the half-orc did not count as an orc.
        /// </summary>
        private static ScenarioDef RacialTraits()
        {
            return Rules("rules/racial-traits", "Dwarf +1 attack against goblinoids and half-orcs and +4 dodge against giants, PC and NPC; NPCs of PC races carry their racial traits (PHB p.15-20, CHR-019, CRE-038)")
                .Covers("CHR-019", "CRE-038", "PHB p.15", "PHB p.16", "PHB p.19", "PHB p.20", "MM p.199", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("dwarf", ActorSource.Stats(() => RacialFighter("Dwarf Fighter", "Dwarf", null)), 5, 5, Control.Scripted)
                .Pc("halforc", ActorSource.Stats(() => RacialFighter("Half-Orc Fighter", "Half-Orc", null)), 15, 14, Control.Scripted)
                .Pc("giantpc", ActorSource.Stats(() => RacialFighter("Giant Stand-in", "Human", "Giant")), 14, 15, Control.Scripted)
                .Npc("goblin", "goblin", 6, 5, Control.Scripted)
                .Npc("human", "human_warrior", 5, 4, Control.Idle)
                .Npc("ogre", "ogre", 3, 6, Control.Scripted)
                .Npc("dwarfnpc", "dwarf_warrior", 14, 14, Control.Scripted)
                .Npc("elfnpc", "elf_warrior", 18, 1, Control.Idle)
                .Npc("halfnpc", "halfling_warrior", 18, 3, Control.Idle)
                .Tweak("dwarf", c => { StripOffHand(c); SturdyDummy(c); })
                .Tweak("halforc", c => { StripOffHand(c); SturdyDummy(c); })
                .Tweak("giantpc", c => { StripOffHand(c); SturdyDummy(c); })
                .Tweak("goblin", SturdyDummy)
                .Tweak("human", SturdyDummy)
                .Tweak("dwarfnpc", SturdyDummy)
                .Initiative("dwarf", "dwarfnpc", "goblin", "human", "ogre", "halforc", "giantpc", "elfnpc", "halfnpc")
                .Turn("dwarf", 1, Step.Assert("The spawned NPCs carry their races without changed scores (CRE-038)", CheckSpawnedNpcRaces), Step.Attack("goblin"))
                .Turn("dwarf", 2, Step.Attack("human"))
                .Turn("dwarfnpc", 1, Step.Attack("halforc"))
                .Turn("dwarfnpc", 2, Step.Attack("giantpc"))
                .Turn("goblin", 1, NoteTargetAc("goblin", "dwarf"), Step.Attack("dwarf"))
                .Turn("ogre", 1, NoteTargetAc("ogre", "dwarf"), Step.Attack("dwarf"))
                .Turn("halforc", 1, NoteTargetAc("halforc", "dwarfnpc"), Step.Attack("dwarfnpc"))
                .Turn("giantpc", 1, NoteTargetAc("giantpc", "dwarfnpc"), Step.Attack("dwarfnpc"))
                .Turn("goblin", 0, Step.Pass())
                .Turn("ogre", 0, Step.Pass())
                .Turn("halforc", 0, Step.Pass())
                .Turn("giantpc", 0, Step.Pass())
                .Expect("Every setup check holds", Expect.AssertsPass())
                .Expect("Dwarf PC: +1 attack against the goblin over the human warrior (PHB p.15)", v => RacialAttackDelta(v, "dwarf", "goblin", "human", 1))
                .Expect("NPC dwarf_warrior: +1 attack against the half-orc PC over the giant stand-in (PHB p.15, p.19; CRE-038)", v => RacialAttackDelta(v, "dwarfnpc", "halforc", "giantpc", 1))
                .Expect("The ogre rolls against the dwarf PC's AC + 4, the goblin against its plain AC (PHB p.15)", v => AllPass(
                    RacialAcDelta(v, "ogre", "dwarf", 4), RacialAcDelta(v, "goblin", "dwarf", 0)))
                .Expect("The giant stand-in rolls against the NPC dwarf's AC + 4, the half-orc against its plain AC (CRE-038)", v => AllPass(
                    RacialAcDelta(v, "giantpc", "dwarfnpc", 4), RacialAcDelta(v, "halforc", "dwarfnpc", 0)))
                .Build();
        }

        /// <summary>A racial-trait scenario fighter 4: the <see cref="Fighter"/> scores with <paramref name="race"/>; a creature type when given.</summary>
        private static CharacterStats RacialFighter(string name, string race, string creatureType)
        {
            var s = new CharacterStats(
                name: name, level: 4, characterClass: "Fighter",
                str: 16, dex: 12, con: 14, wis: 10, intelligence: 10, cha: 10,
                bab: 4, armorBonus: 0, shieldBonus: 0,
                damageDice: 8, damageCount: 1, bonusDamage: 0,
                baseSpeed: 6, atkRange: 1, baseHitDieHP: 32, raceName: race);
            s.BaseAttackBonusOverride = 4;
            if (!string.IsNullOrEmpty(creatureType))
                s.CreatureType = creatureType;
            return s;
        }

        private static Step NoteTargetAc(string attacker, string target)
            => Step.Assert("Note " + target + "'s AC before " + attacker + " attacks", ctx =>
            {
                CharacterController t = ctx.Get(target);
                ctx.Note(RacialAcNotePrefix + attacker + " " + target + " " + t.Stats.ArmorClass);
                return true;
            });

        private static bool CheckSpawnedNpcRaces(ScenarioContext ctx)
        {
            bool ok = true;
            CharacterStats dwarf = ctx.Get("dwarfnpc").Stats;
            if (dwarf.Race == null || dwarf.Race.RaceName != "Dwarf" || dwarf.DEX != 11 || dwarf.CON != 14 || dwarf.EffectiveSpeedFeet != 20)
            {
                ctx.Note("racial mismatch: dwarf_warrior race " + (dwarf.Race != null ? dwarf.Race.RaceName : "null") + ", DEX " + dwarf.DEX + ", CON " + dwarf.CON + ", speed " + dwarf.EffectiveSpeedFeet);
                ok = false;
            }
            CharacterController elf = ctx.Get("elfnpc");
            if (!SpellUtilities.IsImmuneToSleepEffects(elf))
            {
                ctx.Note("racial mismatch: elf_warrior is not immune to sleep");
                ok = false;
            }
            CharacterStats halfling = ctx.Get("halfnpc").Stats;
            if (halfling.RacialAllSavesBonus != 1)
            {
                ctx.Note("racial mismatch: halfling_warrior racial save bonus " + halfling.RacialAllSavesBonus);
                ok = false;
            }
            CharacterStats halfOrc = ctx.Get("halforc").Stats;
            if (!RacialTraitRules.IsOfKind(halfOrc, "Orc") || RacialTraitRules.IsOfKind(ctx.Get("giantpc").Stats, "Orc"))
            {
                ctx.Note("racial mismatch: orc kind of the half-orc or the giant stand-in");
                ok = false;
            }
            ctx.Note("racial npcs: dwarf_warrior " + (dwarf.Race != null ? dwarf.Race.RaceName : "null") + " DEX " + dwarf.DEX + " speed " + dwarf.EffectiveSpeedFeet
                + ", elf sleep immune " + SpellUtilities.IsImmuneToSleepEffects(elf) + ", halfling all saves +" + halfling.RacialAllSavesBonus);
            return ok;
        }

        /// <summary>The first round-1 attack of <paramref name="by"/> on <paramref name="kindTarget"/> has a modifier exactly <paramref name="delta"/> above its first round-2 attack on <paramref name="plainTarget"/>.</summary>
        private static ExpectResult RacialAttackDelta(TraceView v, string by, string kindTarget, string plainTarget, int delta)
        {
            List<TraceEvent> a = v.Attacks(by, kindTarget, false, 1);
            List<TraceEvent> b = v.Attacks(by, plainTarget, false, 2);
            if (a.Count == 0 || b.Count == 0)
                return ExpectResult.Inconclusive(by + ": " + a.Count + " round-1 attacks on " + kindTarget + ", " + b.Count + " round-2 attacks on " + plainTarget);
            int got = a[0].Int("mod") - b[0].Int("mod");
            string detail = by + " mod " + CharacterStats.FormatMod(a[0].Int("mod")) + " vs " + kindTarget + ", " + CharacterStats.FormatMod(b[0].Int("mod")) + " vs " + plainTarget;
            return got == delta ? ExpectResult.Pass(detail, a[0].Seq, b[0].Seq) : ExpectResult.Fail(detail + ", expected a difference of " + delta, a[0].Seq, b[0].Seq);
        }

        /// <summary><paramref name="by"/>'s first round-1 attack on <paramref name="target"/> is rolled against the noted AC + <paramref name="delta"/>.</summary>
        private static ExpectResult RacialAcDelta(TraceView v, string by, string target, int delta)
        {
            TraceEvent note = v.Of("note").FirstOrDefault(e => (e.Str("text") ?? "").StartsWith(RacialAcNotePrefix + by + " " + target + " ", StringComparison.Ordinal));
            List<TraceEvent> attacks = v.Attacks(by, target, false, 1);
            if (note == null || attacks.Count == 0)
                return ExpectResult.Inconclusive(by + " -> " + target + ": " + (note == null ? "no AC note" : "no attack"));
            string text = note.Str("text");
            int noted = int.Parse(text.Substring(text.LastIndexOf(' ') + 1));
            int ac = attacks[0].Int("ac");
            string detail = by + " vs " + target + ": AC " + noted + ", rolled against " + ac;
            return ac == noted + delta ? ExpectResult.Pass(detail, note.Seq, attacks[0].Seq) : ExpectResult.Fail(detail + ", expected " + (noted + delta), note.Seq, attacks[0].Seq);
        }

        // ── Bonus stacking by the rules as written (owner directive 2026-10-09) ──

        private const string BonusStackingNotePrefix = "bonus-stacking ";
        private const string StackingCheckPrefix = "bonus-stacking";

        /// <summary>
        /// Gives a Stats-built character its skill list (every skill at 0 ranks, its class skills marked), as a created
        /// PC has (TST-039). Without it every skill is used untrained (CharacterStats.TryGetSkillOrUntrained, CHR-067).
        /// </summary>
        internal static void GiveClassSkills(CharacterController c)
        {
            c.Stats.InitializeSkills(c.Stats.CharacterClass, c.Stats.Level);
        }

        /// <summary>
        /// Bonus stacking, RAW (owner directive 2026-10-09; SPL-026, SPL-024, SPL-025). PHB p.171-172: bonuses of one type
        /// do not stack (luck and morale included; PHB glossary p.310), the same spell never stacks with itself, a weaker
        /// effect applies again when the stronger one ends, untyped penalties from different spells add up. A Stats
        /// fighter (PC slot, Scripted) attacks a sturdy goblin every round and the goblin attacks back. Round 1: no
        /// effects (baseline). Round 2, before the fighter attacks: Bless (+1 morale), Heroism (+2 morale) and Divine
        /// Favor (+1 luck at caster level 1, PHB p.224) through the landed-cast effect step, and Prayer's ally effect (+1
        /// luck, PHB p.264) on the fighter; Prayer's foe effect (-1) and Bane (-1, PHB p.203) on the goblin. The fighter's
        /// effect attack bonus is +3 (morale 2 + luck 1; before: +4, the luck bonuses stacked through the morale pool),
        /// weapon damage +1, Will +3 (Heroism's morale + Prayer's luck), a fear save gains nothing from Bless over
        /// Heroism, Climb +3; the goblin's effect attack modifier is -2. Round 3: Heroism is removed, so Bless's +1 morale
        /// applies again (+2; before, Heroism had replaced Bless outright). The expectations compare the trace's attack
        /// modifiers with round 1: the fighter +3 in round 2 and +2 in round 3, the goblin -2 in rounds 2 and 3.
        /// </summary>
        private static ScenarioDef BonusStackingScenario()
        {
            return Rules("rules/bonus-stacking", "Same-type bonuses do not stack, luck included; a weaker effect resumes; untyped penalties add (PHB p.171-172, owner directive 2026-10-09)")
                .Covers("SPL-026", "SPL-024", "SPL-025", "PHB p.171", "PHB p.172", "PHB p.224", "PHB p.240", "PHB p.264", "PC_NPC_PARITY")
                .MaxRounds(3)
                .Pc("hero", ActorSource.Stats(() => Fighter("Stacking Fighter", 3)), 5, 10, Control.Scripted)
                .Npc("goblin", "goblin", 6, 10, Control.Scripted)
                .Tweak("hero", c => { StripOffHand(c); SturdyDummy(c); GiveClassSkills(c); })
                .Tweak("goblin", SturdyDummy)
                .Initiative("hero", "goblin")
                .Turn("hero", 1, Step.Attack("goblin"))
                .Turn("hero", 2, Step.Assert("Bless, Heroism, Divine Favor and Prayer: the better bonus of each type applies", ApplyStackingBuffs), Step.Attack("goblin"))
                .Turn("hero", 3, Step.Assert("Heroism ended: Bless's morale bonus applies again", ctx =>
                {
                    CharacterController hero = ctx.Get("hero");
                    hero.StatusEffectManager.RemoveEffectsBySpellId(DND35e.Identifiers.SpellNames.HEROISM);
                    bool ok = AcCheck(ctx, "effect attack bonus without Heroism (Bless +1 morale, luck +1)", hero.Stats.EffectAttackBonus, 2, StackingCheckPrefix);
                    ctx.Note(BonusStackingNotePrefix + "r3 hero " + hero.Stats.EffectAttackBonus);
                    return ok;
                }), Step.Attack("goblin"))
                .Turn("goblin", 0, Step.Attack("hero"))
                .Expect("Every stacking check holds", Expect.AssertsPass())
                .Expect("The fighter's attack modifier rises by +3 with the effects (not +4) and by +2 once Heroism ends", v => AllPass(
                    StackingAttackDelta(v, "hero", "goblin", 2, 3), StackingAttackDelta(v, "hero", "goblin", 3, 2)))
                .Expect("The goblin's attack modifier falls by 2 under Prayer's and Bane's untyped penalties", v => AllPass(
                    StackingAttackDelta(v, "goblin", "hero", 2, -2), StackingAttackDelta(v, "goblin", "hero", 3, -2)))
                .Build();
        }

        private static bool ApplyStackingBuffs(ScenarioContext ctx)
        {
            CharacterController hero = ctx.Get("hero");
            CharacterController goblin = ctx.Get("goblin");
            CharacterStats s = hero.Stats;
            int willBefore = s.WillSave;
            int climbBefore = s.GetSkillBonus("Climb");
            bool ok = AcCheck(ctx, "the fighter has a Climb skill entry (InitializeSkills)", s.Skills.ContainsKey("Climb") ? 1 : 0, 1, StackingCheckPrefix);
            ok &= AcCheck(ctx, "no effect attack bonus before the spells", s.EffectAttackBonus, 0, StackingCheckPrefix);
            ok &= AcCheck(ctx, "Bless applied", ApplySpell(ctx, hero, DND35e.Identifiers.SpellNames.BLESS) ? 1 : 0, 1, StackingCheckPrefix);
            ok &= AcCheck(ctx, "Heroism applied", ApplySpell(ctx, hero, DND35e.Identifiers.SpellNames.HEROISM) ? 1 : 0, 1, StackingCheckPrefix);
            ok &= AcCheck(ctx, "Divine Favor applied", ApplySpell(ctx, hero, DND35e.Identifiers.SpellNames.DIVINE_FAVOR) ? 1 : 0, 1, StackingCheckPrefix);
            SpellData prayer = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.PRAYER);
            ok &= AcCheck(ctx, "Prayer's ally effect added",
                hero.StatusEffectManager.AddEffect(GameManager.PrayerEffectSpell(prayer, ally: true), "Scenario", 5, 5) != null ? 1 : 0, 1, StackingCheckPrefix);
            ok &= AcCheck(ctx, "Prayer's foe effect added",
                goblin.StatusEffectManager.AddEffect(GameManager.PrayerEffectSpell(prayer, ally: false), "Scenario", 5, 5) != null ? 1 : 0, 1, StackingCheckPrefix);
            ok &= AcCheck(ctx, "Bane added",
                goblin.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.BANE).Clone(), "Scenario", 3) != null ? 1 : 0, 1, StackingCheckPrefix);

            ok &= AcCheck(ctx, "effect attack bonus (Heroism +2 morale over Bless +1; Divine Favor +1 and Prayer +1 luck count once)", s.EffectAttackBonus, 3, StackingCheckPrefix);
            ok &= AcCheck(ctx, "effect weapon damage bonus (two +1 luck bonuses)", s.EffectWeaponDamageBonus, 1, StackingCheckPrefix);
            ok &= AcCheck(ctx, "Will save rise (Heroism +2 morale, Prayer +1 luck)", s.WillSave - willBefore, 3, StackingCheckPrefix);
            ok &= AcCheck(ctx, "fear save over the plain Will save (Bless's +1 morale against fear is under Heroism's +2)",
                SaveRules.Modifier(s, SavingThrowType.Will, SaveContext.Fear) - s.WillSave, 0, StackingCheckPrefix);
            ok &= AcCheck(ctx, "Climb rise (Heroism +2 morale, Prayer +1 luck)", s.GetSkillBonus("Climb") - climbBefore, 3, StackingCheckPrefix);
            ok &= AcCheck(ctx, "Climb modifier from effects (Heroism +2 morale, Prayer +1 luck)", s.EffectSkillBonus("Climb"), 3, StackingCheckPrefix);
            ok &= AcCheck(ctx, "goblin effect attack modifier (Prayer -1 and Bane -1, untyped, different spells)", goblin.Stats.EffectAttackBonus, -2, StackingCheckPrefix);
            ctx.Note(BonusStackingNotePrefix + "r2 hero " + s.EffectAttackBonus + " goblin " + goblin.Stats.EffectAttackBonus
                + " applied " + s.Bonuses.Describe(BonusTarget.AttackRoll));
            return ok;
        }

        /// <summary>
        /// Prayer through the real cast pipelines (PHB p.264: you and each ally in the 40-ft burst gain a +1 luck bonus on
        /// attack rolls, weapon damage rolls, saves and skill checks; each foe takes a -1 penalty on them; SPL-042,
        /// SPL-054, PC_NPC_PARITY). Two groups far apart (more than 40 ft): the Quick Start cleric (Cleric 3, a Ui actor, so
        /// the PC area pipeline: the self-centered preview, its confirmation, then ApplySpellBuff once per creature) with a
        /// Stats fighter beside it and a goblin 30 ft away; human_cleric (Cleric 5) through the NPC cast executor, with a
        /// goblin beside it and a second Stats fighter 25 ft away. The Quick Start cleric has no 3rd-level slot, so the
        /// scenario prepares a clone of Prayer marked 2nd level in one of its 2nd-level slots (the slot level changes
        /// nothing Prayer does); human_cleric (the DMG p.114 sample cleric's spells since CRE-062) gets Prayer in place of
        /// a spell in one of its two regular 3rd-level slots. The fighter's round-1 Assert checks, after
        /// both casts: each caster and its ally +1 luck on attacks (and the fighter on weapon damage, Will and Climb),
        /// each foe -1 on attacks and Will. Before the fix the PC area path gave every creature in the burst a bonus-less
        /// effect and the NPC path a bonus-less self buff.
        /// </summary>
        private static ScenarioDef PrayerCast()
        {
            return Rules("rules/prayer-cast", "Prayer cast through the PC area pipeline and the NPC executor gives allies +1 luck and foes -1 (PHB p.264; SPL-042)")
                .Covers("SPL-042", "SPL-054", "SPL-026", "PHB p.264", "PHB p.171", "PC_NPC_PARITY")
                .MaxRounds(1)
                .Pc("cleric", ActorSource.QuickStart("Cleric"), 3, 3, Control.Ui)
                .Pc("fighter", ActorSource.Stats(() => Fighter("Prayer Ally", 3)), 4, 3, Control.Scripted)
                .Pc("fighter2", ActorSource.Stats(() => Fighter("Prayer Foe", 3)), 8, 16, Control.Idle)
                .Npc("priest", "human_cleric", 3, 16, Control.Scripted)
                .Npc("gob1", "goblin", 9, 3, Control.Idle)
                .Npc("gob2", "goblin", 4, 16, Control.Idle)
                .Tweak("cleric", c => PreparePrayerInSlot(c, 2))
                .Tweak("priest", c => PreparePrayerInSlot(c, 3))
                .Initiative("cleric", "priest", "fighter", "fighter2", "gob1", "gob2")
                .Turn("cleric", 1, Step.Cast(DND35e.Identifiers.SpellNames.PRAYER, "cleric"))
                .Turn("priest", 1, Step.Cast(DND35e.Identifiers.SpellNames.PRAYER, "priest"))
                .Turn("fighter", 1, Step.Assert("Both Prayers gave allies +1 luck and foes -1", PrayerCastCheck))
                .Expect("Both casts ran", Expect.All(
                    Expect.StepStatus("cleric", 1, "Cast", 0, "done"),
                    Expect.StepStatus("priest", 1, "Cast", 0, "done")))
                .Expect("Each caster and ally gains +1 luck, each foe takes -1 (PHB p.264)", Expect.AssertsPass())
                .Build();
        }

        /// <summary>
        /// Puts a clone of Prayer into the first non-domain prepared slot of <paramref name="slotLevel"/>, marked at that
        /// level. Throws (the job ends SetupFailed) when the actor has no spellcasting or no such slot, so a caster without
        /// spells cannot pass for a failed Prayer (TST-040).
        /// </summary>
        private static void PreparePrayerInSlot(CharacterController c, int slotLevel)
        {
            SpellcastingComponent sc = c.Spellcasting;
            if (sc == null || sc.SpellSlots == null)
                throw new InvalidOperationException(c.Stats.CharacterName + " has no spellcasting to prepare Prayer in");
            foreach (SpellSlot slot in sc.SpellSlots)
            {
                if (slot != null && slot.Level == slotLevel && !slot.IsDomainSlot)
                {
                    SpellData prayer = SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.PRAYER).Clone();
                    prayer.SpellLevel = slotLevel;
                    slot.PreparedSpell = prayer;
                    return;
                }
            }
            throw new InvalidOperationException(c.Stats.CharacterName + " has no regular level-" + slotLevel + " slot for Prayer");
        }

        private static bool PrayerCastCheck(ScenarioContext ctx)
        {
            bool ok = true;
            foreach (string key in new[] { "cleric", "fighter", "priest", "gob2" })
            {
                CharacterStats s = ctx.Get(key).Stats;
                ok &= AcCheck(ctx, key + " effect attack bonus (Prayer +1 luck)", s.EffectAttackBonus, 1, "prayer-cast");
                ok &= AcCheck(ctx, key + " luck bonus on attacks", s.Bonuses.BestOfType(BonusTarget.AttackRoll, BonusType.Luck), 1, "prayer-cast");
            }
            foreach (string key in new[] { "gob1", "fighter2" })
            {
                CharacterStats s = ctx.Get(key).Stats;
                ok &= AcCheck(ctx, key + " effect attack modifier (Prayer -1)", s.EffectAttackBonus, -1, "prayer-cast");
                ok &= AcCheck(ctx, key + " Will modifier from effects (Prayer -1)", s.EffectSaveBonus(SavingThrowType.Will), -1, "prayer-cast");
            }
            CharacterStats f = ctx.Get("fighter").Stats;
            ok &= AcCheck(ctx, "fighter weapon damage (Prayer +1 luck)", f.EffectWeaponDamageBonus, 1, "prayer-cast");
            ok &= AcCheck(ctx, "fighter Will modifier from effects (Prayer +1 luck)", f.EffectSaveBonus(SavingThrowType.Will), 1, "prayer-cast");
            ok &= AcCheck(ctx, "fighter Climb modifier from effects (Prayer +1 luck)", f.EffectSkillBonus("Climb"), 1, "prayer-cast");
            ctx.Note("prayer-cast cleric " + ctx.Get("cleric").Stats.EffectAttackBonus + " fighter " + f.EffectAttackBonus
                + " gob1 " + ctx.Get("gob1").Stats.EffectAttackBonus + " priest " + ctx.Get("priest").Stats.EffectAttackBonus
                + " gob2 " + ctx.Get("gob2").Stats.EffectAttackBonus + " fighter2 " + ctx.Get("fighter2").Stats.EffectAttackBonus);
            return ok;
        }

        /// <summary><paramref name="by"/>'s first attack on <paramref name="target"/> in <paramref name="round"/> has a modifier <paramref name="delta"/> above its round-1 attack.</summary>
        private static ExpectResult StackingAttackDelta(TraceView v, string by, string target, int round, int delta)
        {
            List<TraceEvent> baseline = v.Attacks(by, target, false, 1);
            List<TraceEvent> later = v.Attacks(by, target, false, round);
            if (baseline.Count == 0 || later.Count == 0)
                return ExpectResult.Inconclusive(by + ": " + baseline.Count + " round-1 and " + later.Count + " round-" + round + " attacks on " + target);
            int got = later[0].Int("mod") - baseline[0].Int("mod");
            string detail = by + " round " + round + " mod " + CharacterStats.FormatMod(later[0].Int("mod")) + " vs round 1 " + CharacterStats.FormatMod(baseline[0].Int("mod"));
            return got == delta
                ? ExpectResult.Pass(detail, baseline[0].Seq, later[0].Seq)
                : ExpectResult.Fail(detail + ", expected a difference of " + CharacterStats.FormatMod(delta), baseline[0].Seq, later[0].Seq);
        }

        /// <summary>The first result that is not a pass, else one pass joining the details.</summary>
        private static ExpectResult AllPass(params ExpectResult[] results)
        {
            foreach (ExpectResult r in results)
                if (!r.IsPass)
                    return r;
            return ExpectResult.Pass(string.Join("; ", results.Select(r => r.Detail)));
        }

        // ── Turn-relative durations (CMB-006) ───────────────────────────

        /// <summary>
        /// CMB-006 (PHB p.138: an effect that lasts a number of rounds ends just before the same initiative count it began
        /// on; the monk's 1-round stun there lasts until just before the monk's count in the next round). Initiative
        /// watcher, early orc, applier, late orc. On its round-1 turn the scripted applier stuns both orcs for 1 round (the
        /// harness stand-in for a failed save against a stun) and puts a 1-round Bless on the early orc (its duration set
        /// to 1 round). The early orc, which acted before the stun, is still stunned at its round-2 turn and loses it; the
        /// late orc loses its round-1 turn only; both stuns, still on at the watcher's round-2 turn, are gone when the
        /// applier's round-2 turn starts, and the Bless ends at the same count (CMB-034, SPL-032). Before the fix every
        /// condition and spell effect ticked at the round boundary, so the early orc's stun and the Bless were gone at the
        /// start of round 2 and the stun cost it nothing.
        /// </summary>
        private static ScenarioDef ConditionDurationTurnRelative()
        {
            return Rules("rules/condition-duration-turn-relative", "A 1-round stun and a 1-round spell effect end just before the applier's next initiative count (PHB p.138, CMB-006)")
                .Covers("CMB-006", "CMB-034", "SPL-032", "PHB p.138", "DMG p.301", "PC_NPC_PARITY")
                .MaxRounds(2)
                .Pc("watcher", ActorSource.Stats(() => Fighter("Watcher", 4)), 3, 3, Control.Scripted)
                .Npc("early", "orc_grapple_drill", 16, 3, Control.Idle)
                .Pc("applier", ActorSource.Stats(() => Fighter("Applier", 4)), 3, 16, Control.Scripted)
                .Npc("late", "orc_grapple_drill", 16, 16, Control.Idle)
                .Initiative("watcher", "early", "applier", "late")
                .Script("watcher", NoteEarlyBless)
                .Script("applier", StunOrcsAndBless)
                .Expect("A 1-round stun from a later count holds at the early orc's next turn, which it loses (PHB p.138)", v =>
                {
                    JsonObj o = v.Snapshot("early", 2, "early");
                    if (o == null) return ExpectResult.Fail("no early-orc turn in round 2");
                    if (!HasCond(o, "Stunned")) return ExpectResult.Fail("the early orc was no longer stunned at its round-2 turn");
                    return LostTurn(v, "early", 2) ? ExpectResult.Pass("stunned and skipped in round 2") : ExpectResult.Fail("stunned but its round-2 turn was not skipped");
                })
                .Expect("A creature later in the order loses its round-1 turn only (PHB p.138)", v =>
                {
                    JsonObj o1 = v.Snapshot("late", 1, "late"), o2 = v.Snapshot("late", 2, "late");
                    if (o1 == null || o2 == null) return ExpectResult.Fail("a late-orc turn is missing");
                    if (!HasCond(o1, "Stunned") || !LostTurn(v, "late", 1)) return ExpectResult.Fail("the late orc was not stunned and skipped in round 1");
                    return !HasCond(o2, "Stunned") && !LostTurn(v, "late", 2) ? ExpectResult.Pass("skipped in round 1, free in round 2") : ExpectResult.Fail("the late orc lost its round-2 turn too");
                })
                .Expect("Both stuns are still on at the watcher's round-2 turn and end just before the applier's round-2 count (PHB p.138)", v =>
                {
                    JsonObj we = v.Snapshot("early", 2, "watcher"), wl = v.Snapshot("late", 2, "watcher");
                    JsonObj ae = v.Snapshot("early", 2, "applier"), al = v.Snapshot("late", 2, "applier");
                    if (we == null || ae == null) return ExpectResult.Fail("a round-2 turn of the watcher or the applier is missing");
                    if (!HasCond(we, "Stunned") || !HasCond(wl, "Stunned")) return ExpectResult.Fail("a stun had ended at the round boundary");
                    return !HasCond(ae, "Stunned") && !HasCond(al, "Stunned") ? ExpectResult.Pass("on at the watcher's turn, off at the applier's") : ExpectResult.Fail("a stun outlasted the applier's count");
                })
                .Expect("A 1-round spell effect from the applier's turn ends at the applier's next count, like the conditions (CMB-034, SPL-032)", v =>
                {
                    List<TraceEvent> notes = v.Of("note").ToList();
                    TraceEvent watcher2 = notes.FirstOrDefault(e => e.Round == 2 && (e.Str("text") ?? "").StartsWith(TurnDurationNotePrefix + "watcher", StringComparison.Ordinal));
                    TraceEvent applier2 = notes.FirstOrDefault(e => e.Round == 2 && (e.Str("text") ?? "").StartsWith(TurnDurationNotePrefix + "applier", StringComparison.Ordinal));
                    if (watcher2 == null || applier2 == null) return ExpectResult.Fail("a round-2 Bless note is missing");
                    bool onAtWatcher = watcher2.Str("text").EndsWith("bless True", StringComparison.Ordinal);
                    bool offAtApplier = applier2.Str("text").EndsWith("bless False", StringComparison.Ordinal);
                    return onAtWatcher && offAtApplier
                        ? ExpectResult.Pass("Bless on at the watcher's round-2 turn, off at the applier's", watcher2.Seq, applier2.Seq)
                        : ExpectResult.Fail(watcher2.Str("text") + " / " + applier2.Str("text"), watcher2.Seq, applier2.Seq);
                })
                .Build();
        }

        private const string TurnDurationNotePrefix = "cmb006 ";

        /// <summary>True when <paramref name="key"/>'s turn in <paramref name="round"/> was skipped as stunned.</summary>
        private static bool LostTurn(TraceView v, string key, int round)
        {
            TraceEvent ts = v.TurnsOf(key).FirstOrDefault(e => e.Round == round);
            return ts != null && v.Log("is stunned and cannot act").Any(e => e.Round == round && e.Turn == ts.Turn);
        }

        private static bool EarlyHasBless(ScenarioContext ctx)
        {
            CharacterController early = ctx.Get("early");
            StatusEffectManager mgr = early != null ? early.StatusEffectManager : null;
            return mgr != null && mgr.HasEffect(DND35e.Identifiers.SpellNames.BLESS);
        }

        /// <summary>Watcher script: notes whether the early orc carries the 1-round Bless.</summary>
        private static System.Collections.IEnumerator NoteEarlyBless(ScenarioContext ctx, CharacterController watcher)
        {
            ctx.Note(TurnDurationNotePrefix + "watcher r" + ctx.Gm.CurrentRound + " bless " + EarlyHasBless(ctx));
            yield break;
        }

        /// <summary>
        /// Applier script: in round 1 stuns both orcs for 1 round and puts a 1-round Bless on the early orc (a harness
        /// stand-in for failed saves and a cast); every round notes whether the early orc carries the Bless.
        /// </summary>
        private static System.Collections.IEnumerator StunOrcsAndBless(ScenarioContext ctx, CharacterController applier)
        {
            if (ctx.Gm.CurrentRound == 1)
            {
                CharacterController early = ctx.Get("early"), late = ctx.Get("late");
                ctx.Gm.ApplyCondition(early, CombatConditionType.Stunned, 1, applier, sourceCategory: "Harness");
                ctx.Gm.ApplyCondition(late, CombatConditionType.Stunned, 1, applier, sourceCategory: "Harness");
                StatusEffectManager mgr = early != null ? early.StatusEffectManager : null;
                ActiveSpellEffect bless = mgr != null ? mgr.AddEffect(SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.BLESS).Clone(), applier.Stats.CharacterName, 1, 1) : null;
                ctx.Note("applier stuns both orcs for 1 round and blesses the early orc for 1 round" + (bless == null ? " (no Bless added)" : ""));
            }
            ctx.Note(TurnDurationNotePrefix + "applier r" + ctx.Gm.CurrentRound + " bless " + EarlyHasBless(ctx));
            yield break;
        }

        /// <summary><see cref="SturdyDummy"/> without armor or an off-hand item, so the attacks against it mostly hit.</summary>
        private static void UnarmoredSturdyDummy(CharacterController c)
        {
            SturdyDummy(c);
            InventoryComponent inv = c.GetComponent<InventoryComponent>();
            if (inv == null || inv.CharacterInventory == null)
                return;
            inv.CharacterInventory.LeftHandSlot = null;
            inv.CharacterInventory.HandsSlot = null;
            inv.CharacterInventory.ArmorRobeSlot = null;
            inv.CharacterInventory.RecalculateStats();
        }

        /// <summary>Notes the main weapon of <paramref name="key"/>; true when it is <paramref name="weaponName"/> with no enhancement.</summary>
        private static bool PlainWeapon(ScenarioContext ctx, string key, string weaponName)
        {
            ItemData w = ctx.Get(key).GetEquippedMainWeapon();
            ctx.Note(WeaponDamageNotePrefix + key + " weapon " + (w != null ? w.Name + " enhancement " + w.GetEnhancementDamageBonus() : "none"));
            return w != null && w.Name == weaponName && w.GetEnhancementDamageBonus() == 0 && w.MaterialDamageModifier == 0;
        }

        private static bool InspireFighter(ScenarioContext ctx)
        {
            CharacterController c = ctx.Get("inspired");
            c.Stats.ApplyInspireCourage(1);
            ctx.Note(WeaponDamageNotePrefix + "inspired morale damage " + c.Stats.EffectWeaponDamageBonus);
            return PlainWeapon(ctx, "inspired", "Longsword") && c.Stats.HasInspireCourageBonus && c.Stats.EffectWeaponDamageBonus == 1;
        }

        private static bool FavorFighter(ScenarioContext ctx)
        {
            CharacterController c = ctx.Get("favored");
            if (c.StatusEffectManager == null || !c.StatusEffectManager.HasEffect(DND35e.Identifiers.SpellNames.DIVINE_FAVOR))
                ctx.Gm.Harness_ApplySpellBuff(c, c, SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.DIVINE_FAVOR).Clone());
            c.SetPowerAttack(2);
            ctx.Note(WeaponDamageNotePrefix + "favored morale damage " + c.Stats.EffectWeaponDamageBonus + ", Power Attack " + c.PowerAttackValue);
            return PlainWeapon(ctx, "favored", "Longsword") && c.Stats.EffectWeaponDamageBonus == 1 && c.PowerAttackValue == 2;
        }

        private static bool SickenOrc(ScenarioContext ctx)
        {
            CharacterController c = ctx.Get("orc");
            c.ApplyCondition(CombatConditionType.Sickened, 10, "Scenario");
            ctx.Note(WeaponDamageNotePrefix + "orc STR " + c.Stats.STR + ", condition damage " + c.Stats.ConditionWeaponDamageModifier);
            return PlainWeapon(ctx, "orc", "Greataxe") && c.Stats.STR == 17 && c.Stats.ConditionWeaponDamageModifier == -2;
        }

        private static bool FangWolf(ScenarioContext ctx)
        {
            CharacterController c = ctx.Get("wolf");
            if (c.StatusEffectManager == null || !c.StatusEffectManager.HasEffect(DND35e.Identifiers.SpellNames.MAGIC_FANG))
                ctx.Gm.Harness_ApplySpellBuff(c, c, SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.MAGIC_FANG).Clone());
            ctx.Note(WeaponDamageNotePrefix + "wolf STR " + c.Stats.STR + ", morale damage " + c.Stats.EffectWeaponDamageBonus);
            return c.Stats.STR == 13 && c.Stats.EffectWeaponDamageBonus == 1;
        }

        /// <summary>
        /// Every hit by <paramref name="attacker"/> traces dmgMod <paramref name="wantMod"/> with each term in
        /// <paramref name="wantTerms"/> ("label:value"), weapon damage = max(1, dice roll + dmgMod x dmgRolls) (dmgRolls is
        /// the critical multiplier on a confirmed critical, else 1; CMB-004), and damage dealt = weapon damage.
        /// Inconclusive when it never hit.
        /// </summary>
        /// <summary>
        /// Passes when <paramref name="attacker"/> hit at least the given number of times with each damage dice string (the
        /// trace's "dice", e.g. "1d6" for a black bear's bite), each such hit adding <paramref name="wantMod"/>. Tells the
        /// attacks of one natural sequence apart by their dice, since their trace weapon names do not.
        /// </summary>
        private static Func<TraceView, ExpectResult> HitsByDice(string attacker, int wantMod, params (string dice, int minHits)[] want)
        {
            return v =>
            {
                List<TraceEvent> hits = v.Attacks(attacker).Where(e => e.Bool("hit")).ToList();
                if (hits.Count == 0)
                    return ExpectResult.Inconclusive(attacker + " never hit");
                string seen = string.Join(", ", hits.Select(h => h.Str("dice") + " " + h.Int("dmgMod", int.MinValue)));
                foreach ((string dice, int minHits) in want)
                {
                    List<TraceEvent> withDice = hits.Where(h => h.Str("dice") == dice).ToList();
                    if (withDice.Count < minHits)
                        return ExpectResult.Fail(withDice.Count + " " + dice + " hit(s), expected at least " + minHits + " [" + seen + "]", hits[0].Seq);
                    TraceEvent wrong = withDice.FirstOrDefault(h => h.Int("dmgMod", int.MinValue) != wantMod);
                    if (wrong != null)
                        return ExpectResult.Fail(dice + " hit added " + wrong.Int("dmgMod", int.MinValue) + ", expected " + wantMod + " [" + seen + "]", wrong.Seq);
                }
                return ExpectResult.Pass(hits.Count + " hit(s): " + seen, hits[0].Seq);
            };
        }

        private static Func<TraceView, ExpectResult> WeaponDamageTerms(string attacker, int wantMod, params string[] wantTerms)
        {
            return v =>
            {
                List<TraceEvent> hits = v.Attacks(attacker).Where(e => e.Bool("hit")).ToList();
                if (hits.Count == 0)
                    return ExpectResult.Inconclusive(attacker + " never hit");
                foreach (TraceEvent h in hits)
                {
                    int mod = h.Int("dmgMod", int.MinValue);
                    string terms = h.Str("dmgTerms") ?? string.Empty;
                    List<string> listed = terms.Split(new[] { "; " }, StringSplitOptions.RemoveEmptyEntries).ToList();
                    int weaponDmg = h.Int("weaponDmg");
                    int want = Mathf.Max(1, h.Int("baseRoll") + mod * Mathf.Max(1, h.Int("dmgRolls")));
                    string got = "dmgMod " + mod + " [" + terms + "], roll " + h.Int("baseRoll") + ", weapon damage " + weaponDmg + ", dealt " + h.Int("dmg");
                    if (mod != wantMod)
                        return ExpectResult.Fail(got + "; expected dmgMod " + wantMod, h.Seq);
                    string missing = wantTerms.FirstOrDefault(t => !listed.Contains(t));
                    if (missing != null)
                        return ExpectResult.Fail(got + "; missing term " + missing, h.Seq);
                    if (weaponDmg != want || h.Int("dmg") != weaponDmg)
                        return ExpectResult.Fail(got + "; expected weapon damage and damage dealt " + want, h.Seq);
                }
                return ExpectResult.Pass(hits.Count + " hit(s), each dice + " + wantMod, hits[0].Seq);
            };
        }

        private static Dictionary<string, int> HpOf(ScenarioContext ctx, params string[] keys)
            => keys.ToDictionary(k => k, k => ctx.Get(k).Stats.CurrentHP);

        /// <summary>Notes and checks the HP <paramref name="key"/> lost since <paramref name="before"/>.</summary>
        private static bool Taken(ScenarioContext ctx, string source, string key, Dictionary<string, int> before, int expected)
        {
            int taken = before[key] - ctx.Get(key).Stats.CurrentHP;
            ctx.Note(DamageNotePrefix + source + " " + key + " took " + taken + " (expected " + expected + ")");
            if (taken != expected)
                ctx.Note(DamageNotePrefix + "mismatch: " + source + " " + key);
            return taken == expected;
        }

        /// <summary>Passes when the traced actor has the level, BAB and max HP given.</summary>
        private static ExpectResult ActorIs(TraceView v, string key, int level, int bab, int maxHp)
        {
            TraceEvent a = v.Of("actor").FirstOrDefault(e => e.Str("key") == key);
            if (a == null) return ExpectResult.Fail("no actor event for " + key);
            string got = "level " + a.Int("level") + ", BAB " + a.Int("bab") + ", max HP " + a.Int("maxHp");
            return a.Int("level") == level && a.Int("bab") == bab && a.Int("maxHp") == maxHp
                ? ExpectResult.Pass(got, a.Seq)
                : ExpectResult.Fail(got + "; expected level " + level + ", BAB " + bab + ", max HP " + maxHp, a.Seq);
        }

        private static Vector2Int? ActorPos(TraceView v, string key)
        {
            TraceEvent a = v.Of("actor").FirstOrDefault(e => e.Str("key") == key);
            return a != null && a.Get("pos") is Vector2Int p ? p : (Vector2Int?)null;
        }

        /// <summary>The footprint width in squares of a traced size (PHB p.149 Table 8-4, SizeCategory.GetSpaceWidthSquares).</summary>
        private static int FootprintWidth(object size)
        {
            if (size is SizeCategory sc)
                return Mathf.Max(1, sc.GetSpaceWidthSquares());
            return Enum.TryParse(Convert.ToString(size), out SizeCategory parsed) ? Mathf.Max(1, parsed.GetSpaceWidthSquares()) : 1;
        }
    }
}
#endif
