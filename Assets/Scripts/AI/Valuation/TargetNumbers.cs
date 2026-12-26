using System.Collections.Generic;
using DND35.AI.Knowledge;

namespace DND35.AI.Valuation
{
    /// <summary>
    /// The one place the AI's valuations ask for another creature's numbers: check modifiers, maneuver numbers, AoO
    /// estimates, the state behind a foe's next-round reach (AI-089), a hit's damage after damage reduction and resistance
    /// (AI-091), and what a spell's value reads (SpellValue: armor class, hit points, hit dice, saves, spell resistance,
    /// immunities). Since batch 17 step 13 a number comes from the knowledge provider (<see cref="KnowledgeService.Numbers"/>,
    /// <see cref="SubjectNumbers"/>) and a square from <see cref="KnowledgeService.Where"/>; the bodies are in
    /// <see cref="TrueNumbers"/>. Where a description below says "read true", that is open information's answer.
    /// The first parameter is the observer, the creature that decides, and the answer is the numbers it goes by (batch 17
    /// step 13b): AI code always names it (the lint holds a null observer to a counted table); null is the truth, for rules
    /// and tests. An attacker's own terms are read the same way by AttackValue and TurnOptionValue (AI-092). The members from
    /// <see cref="BelievedSquareOf"/> to <see cref="BelievedSpaceOf"/> ask <see cref="KnowledgeService.Where"/> under fair information, and under open
    /// information SquareAttackRules.NoticedSquareOf and its kin, which respect sight already (the plan's F8; step 21): for choices only. The
    /// omniscience lint (OmniscienceLintTests) skips this file's number reads. Name no member here Stats, GridPosition,
    /// HasCondition or Is*: the lint's target pattern (target*) matches the class name itself, so a call such as
    /// TargetNumbers.IsAlive(foe) is flagged in every caller. Pure reads: no dice, nothing changed.
    /// </summary>
    public static class TargetNumbers
    {
        /// <summary>The numbers of <paramref name="subject"/> as <paramref name="observer"/> knows them; null: the truth.</summary>
        private static SubjectNumbers Of(CharacterController observer, CharacterController subject) => KnowledgeService.Numbers(observer, subject);

        /// <summary>
        /// The armor class <paramref name="observer"/> goes by for <paramref name="target"/> (the AcEstimate fact); null when it has no
        /// view of it, and then the choice leaves the term out (batch 17 step 15b).
        /// </summary>
        public static int? KnownArmorClass(CharacterController observer, CharacterController target)
        {
            FactValue ac = KnowledgeService.ViewOf(observer, target)?.Get(FactKey.AcEstimate) ?? FactValue.Unknown;
            return ac.IsKnown ? ac.Number : (int?)null;
        }

        /// <summary>The whole modifier of <paramref name="self"/>'s maneuver touch attack on <paramref name="target"/> at <paramref name="bab"/> (its racial bonus against the target's kind included).</summary>
        public static int TouchAttackModifier(CharacterController observer, CharacterController self, CharacterController target, int? bab)
            => Of(observer, target).TouchAttackModifierOf(self, bab);

        /// <summary><paramref name="target"/>'s touch AC against <paramref name="self"/>'s maneuver touch attack.</summary>
        public static int TouchArmorClass(CharacterController observer, CharacterController self, CharacterController target)
            => Of(observer, target).TouchArmorClassAgainst(self);

        /// <summary>
        /// The share of <paramref name="self"/>'s nonspell touch attacks on <paramref name="target"/> (a trip or grapple
        /// touch, the death touch), or of its disarms and sunders that win their opposed rolls, that hit and are not lost
        /// after the hit: 1 minus the miss chance it meets (the target's, a blinded attacker's 50% included, Blind-Fight's
        /// reroll counted; MissChanceRoll.ExpectedMissShare, PHB p.152, p.89), times 1 minus a blinking attacker's own 20%
        /// (TouchAttackRules.MissesByAttackerBlink, PHB p.206; combat basics step 7, batch 17 step 3b).
        /// <paramref name="targetHasAttacked"/>: the target attacks first (a counter-disarm's target), which ends an
        /// invisibility that an attack ends (PHB p.245).
        /// </summary>
        public static float TouchNotConcealedChance(CharacterController observer, CharacterController self, CharacterController target, bool ranged, bool targetHasAttacked = false)
            => Of(observer, target).TouchNotConcealedChance(self, ranged, targetHasAttacked);

        /// <summary>
        /// <paramref name="target"/>'s current hit points, read true (0 without a creature): the death touch's value needs
        /// the number its 1d6 per cleric level must reach (PHB p.186; batch 14 step 14).
        /// </summary>
        public static int CurrentHitPoints(CharacterController observer, CharacterController target)
            => Of(observer, target).CurrentHitPoints;

        /// <summary><paramref name="target"/>'s full hit points (0 without a creature).</summary>
        public static int MaxHitPoints(CharacterController observer, CharacterController target)
            => Of(observer, target).MaxHitPoints;

        /// <summary>The share of its hit points <paramref name="target"/> has left: above 1 with extra ones, below 0 when it is dying; 1 without a creature. For "how badly is it hurt".</summary>
        public static float HitPointFraction(CharacterController observer, CharacterController target)
            => Of(observer, target).HitPointFraction;

        /// <summary><paramref name="target"/> lies unconscious (CharacterController.IsUnconscious); of a foe out of sight nobody is told.</summary>
        public static bool LiesUnconscious(CharacterController observer, CharacterController target)
            => Of(observer, target).LiesUnconscious;

        /// <summary><paramref name="target"/> is out of the fight: dead, down, petrified or asleep (CombatEndRules.IsOutOfFight); of a foe out of sight only its death is told.</summary>
        public static bool OutOfFight(CharacterController observer, CharacterController target)
            => Of(observer, target).OutOfFight;

        /// <summary><paramref name="target"/> is turned (GameManager.IsTurnedUndead), read true; one out of sight as it was last seen.</summary>
        public static bool HeldByTurning(CharacterController observer, CharacterController target)
            => Of(observer, target).HeldByTurning();

        /// <summary>
        /// <paramref name="target"/> is a living creature: it has stats and is not dead (CharacterStats.IsDead), read true
        /// (false without a creature). The foe-reach estimate (TurnOptionValue.FoeReach, batch 14 step 13) reads it for the
        /// foe and for the creature it could attack; moved here by AI-089 so the valuation reads no foe past this choke point.
        /// </summary>
        public static bool Alive(CharacterController observer, CharacterController target)
            => Of(observer, target).Alive;

        // ── A gaze's value (GazeValue, batch 16 step 13) ──

        /// <summary><paramref name="target"/>'s gaze stance (CharacterController.GazeStance; MM p.310), read true; Normal without a creature.</summary>
        public static GazeStance GazeStanceOf(CharacterController observer, CharacterController target)
            => Of(observer, target).GazeStance;

        /// <summary>
        /// Whether <paramref name="target"/> would save against <paramref name="gazer"/>'s gaze now: it looks
        /// (GazeRules.LookingTest: range, sight, line of effect, its eyes open) and is not immune (GazeRules.Immunity), read
        /// true. The averting 50% is the caller's (<see cref="GazeStanceOf"/>).
        /// </summary>
        public static bool MeetsGaze(CharacterController observer, CharacterController target, CharacterController gazer)
            => Of(observer, target).MeetsGaze(gazer);

        /// <summary><paramref name="target"/> would not save against <paramref name="gazer"/>'s gaze: it does not see (blinded, or its eyes shut, included), or it is immune (GazeRules), read true.</summary>
        public static bool IgnoresGaze(CharacterController observer, CharacterController target, CharacterController gazer)
            => Of(observer, target).IgnoresGaze(gazer);

        /// <summary>The percent chance that <paramref name="looker"/> needs no save against <paramref name="gazer"/>'s gaze because of what lies between them or how it is lit: 20 when fog, magical darkness or dim light conceals the gazer (SightRules.ObscuredPercent, the rule's own), 100 when fog, sleet or a Wall of Fire hides it (no line of sight, so no gaze to meet; DR41) or darkness hides either from the other (DMG p.302), read true.</summary>
        public static int GazeObscuredPercent(CharacterController observer, CharacterController looker, CharacterController gazer)
            => Of(observer, looker).GazeObscuredPercent(gazer);

        // ── A sonic attack's value (SonicAttackValue, batch 16 step 18) ──

        /// <summary>
        /// The creatures <paramref name="self"/>'s effect <paramref name="mode"/> aimed at <paramref name="aim"/> would call
        /// on to save now (AuraTriggerRules.Subjects: in the area, in scope, not immune), read true.
        /// </summary>
        public static List<CharacterController> SonicAttackSubjects(CharacterController observer, CharacterController self, AuraAbilityDefinition mode, CharacterController aim,
            IList<CharacterController> all, GameManager gm)
            => Of(observer, self).SonicAttackSubjects(mode, aim, all, gm);

        // ── A breath's value (BreathValue, batch 16 step 11 review) ──

        /// <summary><paramref name="target"/> has <paramref name="condition"/> (CharacterController.HasCondition), read true; false without stats.</summary>
        public static bool Suffers(CharacterController observer, CharacterController target, CombatConditionType condition)
            => Of(observer, target).Suffers(condition);

        /// <summary><paramref name="target"/>'s attack penalty from a slow effect (CharacterStats.SlowAttackPenalty: below 0 while slowed), read true; 0 without stats.</summary>
        public static int SlowAttackPenaltyOf(CharacterController observer, CharacterController target)
            => Of(observer, target).SlowAttackPenalty;

        /// <summary>
        /// Charm person's +5 on <paramref name="target"/>'s save against <paramref name="charmer"/> (SaveRules.SituationalBonus,
        /// SpellCaster.IsBeingThreatenedBy; PHB p.209), read true; 0 when it does not apply.
        /// </summary>
        public static int CharmThreatBonus(CharacterController observer, CharacterController target, CharacterController charmer)
            => Of(observer, target).CharmThreatBonus(charmer);

        /// <summary>
        /// <paramref name="bearer"/>'s <paramref name="aura"/> already holds <paramref name="target"/>, so it makes no new save
        /// (AuraEffectRules.AlreadyHeldBy, the rule's own test; batch 16 step 19), read true.
        /// </summary>
        public static bool HeldByAura(CharacterController observer, CharacterController target, CharacterController bearer, AuraAbilityDefinition aura)
            => Of(observer, target).HeldByAura(bearer, aura);

        /// <summary>
        /// <paramref name="effect"/> of <paramref name="breather"/>'s breath <paramref name="mode"/> would do nothing to <paramref name="target"/>
        /// (BreathEffectRules.Immunity); <paramref name="energyHarmedIt"/>: the breath's energy gets through to it.
        /// </summary>
        public static bool ImmuneToBreathEffect(CharacterController observer, CharacterController target, BreathEffect effect, BreathWeaponDefinition mode,
            CharacterController breather, bool energyHarmedIt)
            => Of(observer, target).ImmuneToBreathEffect(effect, mode, breather, energyHarmedIt);

        /// <summary><paramref name="target"/> has Evasion (CharacterStats.HasEvasion; PHB p.50), read true.</summary>
        public static bool HasEvasion(CharacterController observer, CharacterController target)
            => Of(observer, target).HasEvasion;

        /// <summary><paramref name="target"/> has Improved Evasion (CharacterStats.HasImprovedEvasion; PHB p.41-42), read true.</summary>
        public static bool HasImprovedEvasion(CharacterController observer, CharacterController target)
            => Of(observer, target).HasImprovedEvasion;

        /// <summary>
        /// <paramref name="attacker"/>'s melee attack modifier against <paramref name="target"/> for an estimate: with a melee
        /// weapon in the main hand the shared attack terms (CharacterController.BuildAttackBonus, CMB-043) plus its enhancement
        /// or masterwork bonus, as the roll adds them; else its melee attack estimate (CharacterStats.GetMeleeAttackBonus), with
        /// Weapon Focus in its primary natural attack when it has one. 0 without a creature.
        /// </summary>
        public static int MeleeModifierAgainst(CharacterController observer, CharacterController attacker, CharacterController target)
            => Of(observer, attacker).MeleeModifierAgainst(target);

        /// <summary>
        /// The expected damage of one hit of <paramref name="attacker"/> with <paramref name="weapon"/> (null: a natural
        /// attack or the unarmed strike), <paramref name="count"/>d<paramref name="sides"/> + <paramref name="bonus"/>
        /// (AttackValue.MainHitDice, NaturalHitDice), on <paramref name="subject"/> after its immunity, resistance and damage
        /// reduction (AI-091): the attack path's own packet (CharacterController.BuildWeaponHitPacket: the weapon's damage
        /// types, material, magic and alignment, DMG p.291) through the damage pipeline's own rules
        /// (CharacterStats.IsDamageNegatedByImmunity, FlatMitigationAgainst: GetResistanceAgainst, PickDamageReduction; MM
        /// p.307, p.314), the reduction taken off each roll (AttackValue.ExpectedHitAfterReduction). Read true.
        /// The raw average (AttackValue.AverageOfDice) without a
        /// subject or when nothing of the subject's applies. With no weapon, <paramref name="natural"/> is the natural attack
        /// whose own damage types the hit deals (NaturalAttackDefinition.GetPhysicalDamageTypes, MM p.312; combat basics step 6,
        /// CMB-140); null for an unarmed strike (bludgeoning).
        /// </summary>
        public static float HitAfterMitigation(CharacterController observer, CharacterController attacker, CharacterController subject, int count, int sides,
            int bonus, ItemData weapon, bool isRangedAttack, NaturalAttackDefinition natural = null)
            => Of(observer, subject).HitAfterMitigation(attacker, count, sides, bonus, weapon, isRangedAttack, natural);

        /// <summary><paramref name="target"/>'s move in squares this round (CharacterStats.MoveRange: 0 when a condition blocks movement), read true (0 without stats; AI-089).</summary>
        public static int MoveSquares(CharacterController observer, CharacterController target)
            => Of(observer, target).MoveSquares;

        /// <summary>
        /// The creature-side conditions of <paramref name="target"/>'s charge next round (GameManager.CanCharge's legality
        /// read ahead, PHB p.154; TurnOptionValue.FoeReach.CanChargeNextRound): a melee attack to make (a melee weapon, or
        /// unarmed: CharacterController.HasMeleeWeaponEquipped), standing, not grappling, not fatigued, exhausted or
        /// entangled, not blinded, by the dark either, unless it has blindsight (a charge needs line of sight to its target at the start of the turn, PHB p.155; batch 17
        /// step 3) and not limited to a move action. Read true, in that order (AI-089); the caller checks the move.
        /// </summary>
        public static bool ChargeConditionsMet(CharacterController observer, CharacterController target)
            => Of(observer, target).ChargeConditionsMet;

        /// <summary><paramref name="target"/> may take only a single move or standard action this round (its action economy's SingleActionOnly; AI-089).</summary>
        public static bool SingleActionOnly(CharacterController observer, CharacterController target)
            => Of(observer, target).SingleActionOnly;

        /// <summary><paramref name="target"/> can strike or shoot this round (KnowledgeFacts.CanAttackThisRound).</summary>
        public static bool AbleToAttack(CharacterController observer, CharacterController target)
            => Of(observer, target).AbleToAttack;

        /// <summary><paramref name="target"/>'s modifier to resist a trip: the better of Strength and Dexterity, size, stability (PHB p.158).</summary>
        public static int TripResistModifier(CharacterController observer, CharacterController target)
            => Of(observer, target).TripResistModifier;

        /// <summary><paramref name="target"/>'s Strength-check modifier when it trips (its counter-trip, PHB p.158).</summary>
        public static int TripCheckModifier(CharacterController observer, CharacterController target)
            => Of(observer, target).TripCheckModifier;

        /// <summary>May <paramref name="target"/> try to trip <paramref name="self"/> back after a trip by it fails (PHB p.158; CharacterController.CanCounterTrip)?</summary>
        public static bool CanCounterTrip(CharacterController observer, CharacterController self, CharacterController target)
            => Of(observer, target).CanCounterTrip(self);

        /// <summary><paramref name="target"/>'s opposed grapple-check modifier against a grapple started on it (PHB p.156).</summary>
        public static int GrappleResistModifier(CharacterController observer, CharacterController target)
            => Of(observer, target).GrappleResistModifier;

        /// <summary><paramref name="target"/>'s own grapple modifier (CharacterController.GetGrappleModifier), for a choice inside a grapple.</summary>
        public static int GrappleModifierOf(CharacterController observer, CharacterController target)
            => Of(observer, target).GrappleModifier;

        /// <summary><paramref name="target"/> grapples somebody, so a grapple started on it joins that one (GrappleEntryRules.IsJoin; PHB p.157).</summary>
        public static bool InAGrapple(CharacterController observer, CharacterController target)
            => Of(observer, target).InAGrapple;

        /// <summary><paramref name="target"/> holds something a disarm can take (CharacterController.HasDisarmableWeaponEquipped).</summary>
        public static bool HoldsDisarmableItem(CharacterController observer, CharacterController target)
            => Of(observer, target).HoldsDisarmableItem;

        /// <summary><paramref name="target"/> holds or wears something a sunder can break (CharacterController.HasSunderableItemEquipped).</summary>
        public static bool WearsSunderableItem(CharacterController observer, CharacterController target)
            => Of(observer, target).WearsSunderableItem;

        /// <summary>The enhancement bonus of <paramref name="target"/>'s <paramref name="item"/>; 0 without an item.</summary>
        public static int EnhancementOf(CharacterController observer, CharacterController target, ItemData item)
            => Of(observer, target).EnhancementOf(item);

        /// <summary>A hold by <paramref name="self"/> automatically fails: <paramref name="target"/> is two or more sizes larger (PHB p.156).</summary>
        public static bool GrappleHoldFailsBySize(CharacterController observer, CharacterController self, CharacterController target)
            => Of(observer, target).GrappleHoldFailsBySize(self);

        /// <summary>The terms of a disarm by <paramref name="self"/> on <paramref name="target"/>'s item in <paramref name="slot"/> (null: the default); false when it holds nothing to disarm.</summary>
        public static bool TryDisarm(CharacterController observer, CharacterController self, CharacterController target, EquipSlot? slot, int? bab,
            out CharacterController.DisarmCheckModifiers modifiers, ItemData attackerWeaponOverride = null)
            => Of(observer, target).TryDisarm(self, slot, bab, out modifiers, attackerWeaponOverride);

        /// <summary>The terms of <paramref name="target"/>'s counter-disarm on <paramref name="self"/> (PHB p.155; ResolveDisarm's counter: its main-hand weapon, full BAB, the default item).</summary>
        public static bool TryCounterDisarm(CharacterController observer, CharacterController self, CharacterController target, out CharacterController.DisarmCheckModifiers modifiers)
            => Of(observer, target).TryCounterDisarm(self, out modifiers);

        /// <summary>The terms of a sunder by <paramref name="self"/> on <paramref name="target"/>'s item in <paramref name="slot"/> (null: the default), with <paramref name="attackerWeaponOverride"/> or natural attack <paramref name="naturalAttackIndex"/> (0 or more) when given; false when nothing can be sundered.</summary>
        public static bool TrySunder(CharacterController observer, CharacterController self, CharacterController target, EquipSlot? slot, int? bab,
            out CharacterController.SunderCheckModifiers modifiers, ItemData attackerWeaponOverride = null, int naturalAttackIndex = -1)
            => Of(observer, target).TrySunder(self, slot, bab, out modifiers, attackerWeaponOverride, naturalAttackIndex);

        /// <summary>The chance <paramref name="provoker"/>'s AoO hits <paramref name="victim"/> (ThreatSystem.EstimateAoOHitChance), read true.</summary>
        public static float AoOHitChance(CharacterController observer, CharacterController provoker, CharacterController victim)
            => Of(observer, provoker).AoOHitChance(victim);

        /// <summary>The expected damage of <paramref name="provoker"/>'s AoO on <paramref name="victim"/> (ThreatSystem.EstimateExpectedAoODamage), read true.</summary>
        public static float ExpectedAoODamage(CharacterController observer, CharacterController provoker, CharacterController victim)
            => Of(observer, provoker).ExpectedAoODamage(victim);

        /// <summary>The creatures that take an AoO when <paramref name="self"/> starts <paramref name="type"/> on <paramref name="target"/> (ThreatSystem.GetManeuverAoOProvokers, the rule the maneuver core resolves).</summary>
        public static List<CharacterController> ManeuverProvokers(CharacterController observer, CharacterController self, CharacterController target, SpecialAttackType type,
            List<CharacterController> allCharacters)
            => Of(observer, target).ManeuverProvokers(self, type, allCharacters);

        /// <summary>
        /// The creatures that take an AoO when <paramref name="self"/>, having won a grapple hold, moves into
        /// <paramref name="target"/>'s space: the resolver's own list (ThreatSystem.GetGrappleEntryMoveAoOProvokers at the
        /// destination CharacterController.TryPlanGrappleEntry picks; combat basics step 20). Empty when it would not move
        /// (already there, or it cannot move in and would let go).
        /// </summary>
        public static List<CharacterController> GrappleEntryProvokers(CharacterController observer, CharacterController self, CharacterController target, List<CharacterController> allCharacters)
            => Of(observer, target).GrappleEntryProvokers(self, allCharacters);

        // ── A spell's value (SpellValue, batch 15 step 12) ──

        /// <summary><paramref name="target"/>'s name for a trace reason ("" without a creature).</summary>
        public static string NameOf(CharacterController observer, CharacterController target)
            => Of(observer, target).Name;

        /// <summary><paramref name="target"/>'s armor class, read true (0 without a creature).</summary>
        public static int ArmorClassOf(CharacterController observer, CharacterController target)
            => Of(observer, target).ArmorClass;

        /// <summary><paramref name="target"/>'s touch armor class, read true (0 without a creature); against a maneuver: <see cref="TouchArmorClass"/>.</summary>
        public static int TouchArmorClassOf(CharacterController observer, CharacterController target)
            => Of(observer, target).TouchArmorClass;

        // ── What a creature is (batch 17 step 19) ──

        /// <summary><paramref name="target"/> has levels in <paramref name="className"/>; a stranger's class is what its spells spoke of, "Wizard" or "Cleric".</summary>
        public static bool KnownAs(CharacterController observer, CharacterController target, string className)
            => Of(observer, target).HasClass(className);

        /// <summary><paramref name="target"/> has a class that casts spells (CharacterStats.IsSpellcaster); a stranger once it was seen to cast one.</summary>
        public static bool Spellcaster(CharacterController observer, CharacterController target)
            => Of(observer, target).Spellcaster;

        /// <summary><paramref name="target"/>'s character level, read true (0 without a creature); a guess at its Hit Dice for a stranger.</summary>
        public static int LevelOf(CharacterController observer, CharacterController target)
            => Of(observer, target).Level;

        /// <summary><paramref name="target"/>'s Strength modifier, read true (0 without a creature).</summary>
        public static int StrengthModifierOf(CharacterController observer, CharacterController target)
            => Of(observer, target).StrengthModifier;

        /// <summary><paramref name="target"/>'s Dexterity modifier, read true (0 without a creature).</summary>
        public static int DexterityModifierOf(CharacterController observer, CharacterController target)
            => Of(observer, target).DexterityModifier;

        /// <summary>The points of ability scores drained from <paramref name="target"/> (Intelligence left out), read true.</summary>
        public static int AbilityDrainOf(CharacterController observer, CharacterController target)
            => Of(observer, target).AbilityDrain;

        /// <summary>A charm that no ward suppresses holds <paramref name="target"/> (CharmRules.HasUnsuppressedCharm), read true.</summary>
        public static bool ActsCharmed(CharacterController observer, CharacterController target)
            => Of(observer, target).ActsCharmed;

        /// <summary><paramref name="target"/> has no mind that a feint could take in (mindless, or no Intelligence score; PHB p.155), read true.</summary>
        public static bool WithoutMind(CharacterController observer, CharacterController target)
            => Of(observer, target).WithoutMind;

        /// <summary><paramref name="target"/>'s Intelligence is 1 or 2, read true.</summary>
        public static bool AnimalMind(CharacterController observer, CharacterController target)
            => Of(observer, target).AnimalMind;

        /// <summary><paramref name="target"/> is of the humanoid type (TeamUtility.IsHumanoid), read true; also one whose type is not known.</summary>
        public static bool Humanoid(CharacterController observer, CharacterController target)
            => Of(observer, target).Humanoid;

        /// <summary>What <paramref name="target"/> adds to its roll against a feint: Sense Motive and its base attack bonus (PHB p.155), read true.</summary>
        public static int FeintResistModifier(CharacterController observer, CharacterController target)
            => Of(observer, target).FeintResistModifier;

        /// <summary><paramref name="smite"/> would work on <paramref name="target"/> (SmiteRules.IsSmiteFoe: its true alignment); a stranger's alignment is told by signs.</summary>
        public static bool SmittenBy(CharacterController observer, CharacterController target, SmiteSource smite)
            => Of(observer, target).SmittenBy(smite);

        /// <summary><paramref name="target"/> is immune to poison (CharacterStats.IsImmuneToPoison), read true.</summary>
        public static bool ImmuneToPoison(CharacterController observer, CharacterController target)
            => Of(observer, target).ImmuneToPoison;

        /// <summary><paramref name="target"/> is immune to disease (CharacterStats.IsImmuneToDisease), read true.</summary>
        public static bool ImmuneToDisease(CharacterController observer, CharacterController target)
            => Of(observer, target).ImmuneToDisease;

        /// <summary><paramref name="target"/> is immune to Stunning Fist (StunningFistRules.IsImmune; PHB p.101), read true.</summary>
        public static bool ImmuneToStunningFist(CharacterController observer, CharacterController target)
            => Of(observer, target).ImmuneToStunningFist;

        /// <summary>The weapon in <paramref name="target"/>'s main hand; null without one.</summary>
        public static ItemData MainWeaponOf(CharacterController observer, CharacterController target)
            => Of(observer, target).MainWeapon;

        /// <summary>A direct attack of <paramref name="attacker"/> on <paramref name="target"/> would meet a Sanctuary whose save it has not rolled yet (WardSaveLedger.Predict; PHB p.274), read true.</summary>
        public static bool WardSaveAwaits(CharacterController observer, CharacterController attacker, CharacterController target)
            => Of(observer, target).WardSaveAwaits(attacker);

        /// <summary>The attack of the swarm <paramref name="swarm"/> can do something to <paramref name="target"/> (SwarmRules.CanHarm), read true.</summary>
        public static bool HarmedBySwarm(CharacterController observer, CharacterController swarm, CharacterController target)
            => Of(observer, target).HarmedBySwarm(swarm);

        /// <summary>The hit points <paramref name="target"/> has lost, read true (0 without a creature).</summary>
        public static int HitPointsLost(CharacterController observer, CharacterController target)
            => Of(observer, target).HitPointsLost;

        /// <summary>Whether <paramref name="spell"/>'s energy harms <paramref name="target"/> (SpellDiceRules.Harms: a cure harms an undead, PHB p.215); true without stats.</summary>
        public static bool HarmedBy(CharacterController observer, SpellData spell, CharacterController target)
            => Of(observer, target).HarmedBy(spell);

        /// <summary>
        /// Whether <paramref name="target"/> is a swarm immune to <paramref name="spell"/> (a spell that targets a specific
        /// number of creatures, MM p.316; batch 15 step 13, AI-059), as an onlooker sees it (SwarmRules.LooksImmuneToSpell:
        /// the hive mind from its visible tag, not the swarm's exact hit points); false without stats.
        /// </summary>
        public static bool SwarmImmuneTo(CharacterController observer, SpellData spell, CharacterController target)
            => Of(observer, target).SwarmImmuneTo(spell);

        /// <summary>Whether <paramref name="spell"/> heals <paramref name="target"/> (SpellDiceRules.Heals); false without stats.</summary>
        public static bool HealedBy(CharacterController observer, SpellData spell, CharacterController target)
            => Of(observer, target).HealedBy(spell);

        /// <summary>
        /// <paramref name="target"/>'s resistance to <paramref name="type"/> by the damage pipeline's own getters (batch 15
        /// step 12 review): -1 for an immunity (CharacterStats.TryGetTypedImmunity: DamageImmunities and the creature's
        /// Immunities flags, MM p.310), else the higher of its resistance entries and an active Resist Energy
        /// (CharacterStats.GetResistanceAgainst, PHB p.272), 0 without one or without a creature.
        /// </summary>
        public static int EnergyResistance(CharacterController observer, CharacterController target, DamageType type)
            => Of(observer, target).EnergyResistance(type);

        /// <summary>
        /// The same by the stat block's two lists alone (batch 17 step 20): -1 when CharacterStats.DamageImmunities names
        /// <paramref name="type"/>, else the first of its DamageResistances against it, 0 without one or without a creature. The area
        /// aim and a target's score read it; it does not know an immunity that is only a flag, nor Resist Energy (AI-130).
        /// </summary>
        public static int ListedResistance(CharacterController observer, CharacterController target, DamageType type)
            => Of(observer, target).ListedResistance(type);

        /// <summary><paramref name="target"/> withstood <paramref name="observer"/>'s own <paramref name="spell"/> before and the observer was told (R22; PHB p.177). False under open information, where nobody keeps count.</summary>
        public static bool Withstood(CharacterController observer, SpellData spell, CharacterController target)
            => Of(observer, target).Withstood(spell);

        /// <summary><paramref name="target"/> is of the creature type <paramref name="creatureType"/> ("Undead"), as CharacterStats.CreatureType writes it, any case; false without stats.</summary>
        public static bool OfCreatureType(CharacterController observer, CharacterController target, string creatureType)
            => Of(observer, target).OfCreatureType(creatureType);

        /// <summary>How many spell effects are on <paramref name="target"/> (StatusEffectManager.ActiveEffectCount); 0 without a creature.</summary>
        public static int SpellEffectCount(CharacterController observer, CharacterController target)
            => Of(observer, target).SpellEffectCount;

        /// <summary><paramref name="spellId"/> is in force on <paramref name="target"/> (StatusEffectManager.HasEffect).</summary>
        public static bool HasSpellEffect(CharacterController observer, CharacterController target, string spellId)
            => Of(observer, target).HasSpellEffect(spellId);

        /// <summary>The same, and it lasts beyond this round, so that another casting would add nothing.</summary>
        public static bool KeepsSpellEffect(CharacterController observer, CharacterController target, string spellId)
            => Of(observer, target).KeepsSpellEffect(spellId);

        /// <summary><paramref name="target"/> cannot be put to sleep by magic (SpellUtilities.IsImmuneToSleepEffects: the immunity to mind-affecting effects or an elf's), read true; true without a creature.</summary>
        public static bool ImmuneToSleep(CharacterController observer, CharacterController target)
            => Of(observer, target).ImmuneToSleep;

        /// <summary><paramref name="target"/> is immune to mind-affecting effects (SpellUtilities.IsImmuneToMindAffecting: undead, constructs, mindless creatures and the like), read true; false without a creature.</summary>
        public static bool ImmuneToMindAffecting(CharacterController observer, CharacterController target)
            => Of(observer, target).ImmuneToMindAffecting;

        /// <summary>
        /// Why <paramref name="target"/> cannot understand <paramref name="caster"/>'s language-dependent
        /// <paramref name="spell"/> (LanguageDependentRules.SpellProblem: Int 2 or less, deafened, a Silence; PHB p.174;
        /// batch 16 step 8c), read true; null when it can, when the spell is not language-dependent, or without a creature.
        /// </summary>
        public static string LanguageProblem(CharacterController observer, SpellData spell, CharacterController caster, CharacterController target)
            => Of(observer, target).LanguageProblem(spell, caster);

        /// <summary>
        /// <paramref name="target"/> already follows a suggestion from <paramref name="caster"/> or one of its allies (any
        /// Suggested condition whose suggester is on the caster's side; BardicMusicRules.IsSuggestedBySideOf), read true;
        /// false without either.
        /// </summary>
        public static bool SuggestedBySide(CharacterController observer, CharacterController target, CharacterController caster)
            => Of(observer, target).SuggestedBySide(caster);

        /// <summary>
        /// The change in the average of one hit of <paramref name="target"/>'s main attack's dice when it grows
        /// (<paramref name="sizeShift"/> +1) or shrinks (-1) one size category (DMG p.28, WeaponDamageScaler; the dice from
        /// AttackValue.MainHitDice at its current size, CharacterStats.CurrentSizeCategory); 0 without a creature or a step.
        /// </summary>
        public static float SizeStepHitChange(CharacterController observer, CharacterController target, int sizeShift)
            => Of(observer, target).SizeStepHitChange(sizeShift);

        /// <summary><paramref name="target"/>'s hit dice (CharacterStats.GetHitDice, CHR-071), read true (0 without a creature).</summary>
        public static int HitDiceOf(CharacterController observer, CharacterController target)
            => Of(observer, target).HitDice;

        /// <summary>
        /// The AC a buff's typed bonuses add to <paramref name="target"/> after stacking (PHB p.171: bonuses of one type do
        /// not stack, the higher applies): each of <paramref name="armor"/>, <paramref name="shield"/>,
        /// <paramref name="deflection"/> and <paramref name="naturalEnhancement"/> less the bonus of that type the target
        /// already has (CharacterStats.ArmorClass's own terms: worn armor with Magic Vestment or a spell's armor bonus, the
        /// shield bonus, EffectiveDeflectionBonus, NaturalArmorEnhancementBonus), at least 0. The listed sum without a creature.
        /// </summary>
        public static int ArmorClassGain(CharacterController observer, CharacterController target, int armor, int shield, int deflection, int naturalEnhancement)
            => Of(observer, target).ArmorClassGain(armor, shield, deflection, naturalEnhancement);

        /// <summary>
        /// <paramref name="target"/>'s save bonus for a spell whose saving throw text is <paramref name="savingThrowType"/>
        /// (Fortitude, Reflex or Will, matched by its first letters); null when the text names none of them or without a creature.
        /// </summary>
        public static int? SaveBonusAgainst(CharacterController observer, CharacterController target, string savingThrowType)
            => Of(observer, target).SaveBonusAgainst(savingThrowType);

        // ── A foe as a caster (AiReadyChoice.ChooseCounterspell, batch 17 step 20) ──

        /// <summary>The spells <paramref name="target"/> could cast now (SpellcastingComponent.GetCastablePreparedSpells); null when it is no spellcaster or can cast none.</summary>
        public static List<SpellData> SpellsToExpect(CharacterController observer, CharacterController target)
            => Of(observer, target).SpellsToExpect();

        /// <summary><paramref name="target"/>'s caster level (CharacterStats.GetCasterLevel), at least 1.</summary>
        public static int CasterLevelOf(CharacterController observer, CharacterController target)
            => Of(observer, target).CasterLevel();

        /// <summary>What <paramref name="spell"/> would be worth to its caster <paramref name="target"/>, in expected hit points (SpellValue.Effect among <paramref name="all"/>).</summary>
        public static float WorthOfItsSpell(CharacterController observer, CharacterController target, SpellData spell, List<CharacterController> all)
            => Of(observer, target).WorthOfItsSpell(spell, all);

        /// <summary>The energy damage of <paramref name="target"/>'s attacks (its breath, its natural attacks, the weapon in its hand), average dice; empty without a creature.</summary>
        public static List<KeyValuePair<DamageType, float>> EnergyAttacksOf(CharacterController observer, CharacterController target)
            => Of(observer, target).EnergyAttacks();

        /// <summary><paramref name="target"/>'s spell resistance, read true (0 without a creature).</summary>
        public static int SpellResistanceOf(CharacterController observer, CharacterController target)
            => Of(observer, target).SpellResistance;

        /// <summary>
        /// The miss chance <paramref name="attacker"/> faces against <paramref name="target"/> (CharacterController.GetMissChance:
        /// its concealment, read true; batch 16 step 8b, ConcealmentValue). 0 without a target.
        /// </summary>
        public static int MissChanceAgainst(CharacterController observer, CharacterController attacker, CharacterController target, bool ranged)
            => Of(observer, target).MissChanceFrom(attacker, ranged);

        /// <summary>
        /// The miss chance <paramref name="attacker"/> would face against <paramref name="target"/> if a Faerie Fire outline
        /// were on it (CharacterController.GetMissChanceIfOutlined; batch 16 step 8b). 0 without a target.
        /// </summary>
        public static int MissChanceIfOutlinedAgainst(CharacterController observer, CharacterController attacker, CharacterController target, bool ranged)
            => Of(observer, target).MissChanceIfOutlinedFrom(attacker, ranged);

        /// <summary>
        /// The miss chance <paramref name="attacker"/> would face against <paramref name="target"/> with no magical darkness
        /// in play (CharacterController.GetMissChanceWithoutMagicalDarkness: its other concealment, read true; batch 16 step
        /// 8b review, ConcealmentValue.ZoneValue). 0 without a target.
        /// </summary>
        public static int MissChanceWithoutMagicalDarknessAgainst(CharacterController observer, CharacterController attacker, CharacterController target, bool ranged)
            => Of(observer, target).MissChanceWithoutMagicalDarknessFrom(attacker, ranged);

        /// <summary>
        /// The square <paramref name="observer"/> believes <paramref name="target"/> is in, for its choices (batch 16 step 8b, Faerie
        /// Fire's aim). Under open information that respects sight already: <see cref="SquareAttackRules.NoticedSquareOf"/>, which knows
        /// every ally's square. Under fair information it is <see cref="KnowledgeService.Where"/>, for allies too, so one out of sight has
        /// none (batch 17 step 21). Null when the observer has no idea where it is. A rule asks NoticedSquareOf, whatever the setting.
        /// </summary>
        public static UnityEngine.Vector2Int? BelievedSquareOf(CharacterController observer, CharacterController target)
        {
            if (target == null || target.Stats == null)
                return null;
            Sighting at = KnownPlace.Of(observer, target); // always "seen" under open information
            return at.Kind == LocationKind.Seen ? SquareAttackRules.NoticedSquareOf(observer, target) : at.HasSquare ? at.Square : (UnityEngine.Vector2Int?)null;
        }

        /// <summary>
        /// Whether <paramref name="observer"/> knows where <paramref name="target"/> truly is by the rules' count: itself, on its side, or seen
        /// (CharacterController.CanVisuallyPerceive), the test SquareAttackRules.NoticedSquareOf uses before the last-known square.
        /// </summary>
        public static bool LocatesTruly(CharacterController observer, CharacterController target)
            => target != null && target.Stats != null
               && (observer == null || observer == target || TeamUtility.IsAlly(observer, target) || observer.CanVisuallyPerceive(target));

        /// <summary>The elevation in feet that goes with <see cref="BelievedSquareOf"/> (batch 16 step 8b review); null when the observer has no idea.</summary>
        public static int? BelievedElevationOf(CharacterController observer, CharacterController target)
        {
            if (target == null || target.Stats == null)
                return null;
            Sighting at = KnownPlace.Of(observer, target);
            return at.Kind == LocationKind.Seen ? SquareAttackRules.NoticedElevationOf(observer, target) : at.HasSquare ? at.ElevationFeet : (int?)null;
        }

        /// <summary>
        /// The squares from <paramref name="observer"/>'s anchor to where it believes <paramref name="target"/> is, heights counted
        /// (batch 17 step 6b: the nearest creature it has noticed); without a square of it to go by the true place under open
        /// information and KnownPlace.NoIdea under fair (step 18). With
        /// <paramref name="from"/> the squares from that creature's anchor instead (a summon that guards its caster).
        /// </summary>
        public static int BelievedDistanceSquares(CharacterController observer, CharacterController target, CharacterController from = null)
        {
            if (from == null)
                from = observer;
            if (!LocatesTruly(observer, target) && SquareAttackRules.NoticedSquareOf(observer, target) is UnityEngine.Vector2Int square)
                return VerticalGeometry.AnchorToCellDistanceSquares(from, square, SquareAttackRules.NoticedElevationOf(observer, target) ?? 0);
            return KnownPlace.Of(observer, target).HasSquare ? VerticalGeometry.AnchorDistanceSquares(from, target) : KnownPlace.NoIdea;
        }

        /// <summary>
        /// The space <paramref name="observer"/> believes <paramref name="target"/> fills, for its choices: <see cref="BelievedSquareOf"/> with
        /// the size it knows; null when the observer has no idea where it is (batch 17 steps 4 and 21). A rule asks
        /// SquareAttackRules.NoticedSpaceOf.
        /// </summary>
        internal static CreatureLineOfEffect.Space? BelievedSpaceOf(CharacterController observer, CharacterController target)
        {
            if (target == null || target.Stats == null)
                return null;
            if (KnownPlace.IsSeen(observer, target))
                return SquareAttackRules.NoticedSpaceOf(observer, target);
            return KnownPlace.TrySpace(observer, target, out CreatureLineOfEffect.Space there) ? there : (CreatureLineOfEffect.Space?)null;
        }

        /// <summary>Whether magical darkness conceals anything from <paramref name="attacker"/> (SightRules.MeetsMagicalDarkness: not from a devil, MM p.51, nor from true seeing), read true.</summary>
        public static bool MeetsMagicalDarkness(CharacterController observer, CharacterController attacker)
            => Of(observer, attacker).MeetsMagicalDarkness;

        /// <summary>
        /// Whether <paramref name="attacker"/>'s Blind-Fight rerolls a concealment miss in melee against <paramref name="target"/>
        /// (BlindFightRules.Helps; PHB p.89), read true.
        /// </summary>
        public static bool RerollsConcealment(CharacterController observer, CharacterController attacker, CharacterController target)
            => Of(observer, attacker).RerollsConcealment(target);

        /// <summary>Whether <paramref name="target"/> holds only ranged weapons (CharacterController.IsRangedOnlyCombatLoadout), read true.</summary>
        public static bool FightsAtRangeOnly(CharacterController observer, CharacterController target)
            => Of(observer, target).FightsAtRangeOnly;
    }
}
