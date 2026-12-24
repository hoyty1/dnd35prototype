using System.Collections.Generic;
using DND35.AI.Knowledge;

namespace DND35.AI.Valuation
{
    /// <summary>
    /// The one place the AI's valuations read another creature's check modifiers, maneuver numbers, AoO estimates and the
    /// state behind a foe's next-round reach (alive, move, the charge's conditions; AI-089) and a hit's damage after a
    /// creature's damage reduction and resistance (HitAfterMitigation, AI-091), and since batch 15 step 12 the numbers a
    /// spell's value reads (SpellValue: armor class and the AC a buff adds after stacking, hit points lost, hit dice, saves,
    /// spell resistance, energy resistance and immunity, mind-affecting immunity, distance) (batch 14 step 8,
    /// docs/designs/personalities_batch14.md "AI/Valuation"): the true values, straight from the shared rules getters the
    /// maneuver cores roll with, so an estimate never drifts from the roll. It is the [KnowledgeLegacy] choke point until
    /// batch 17 (fair sight) decides what an observer may know of them (a foe's Strength, feats and held items); the
    /// omniscience lint (OmniscienceLintTests) skips this file and holds every other file under AI/Valuation and
    /// AI/Personality to the knowledge facade. Name no member here Stats, GridPosition, HasCondition or Is*: the lint's target
    /// pattern (target*) matches the class name itself, so a call such as TargetNumbers.IsAlive(foe) is flagged in every
    /// caller. Pure reads: no dice, nothing changed.
    /// </summary>
    [KnowledgeLegacy("a target's check modifiers, AoO estimates, the state behind a foe's next-round reach and a creature's damage reduction and resistance are read true until batch 17 gates them by what the observer knows")]
    public static class TargetNumbers
    {
        /// <summary>The whole modifier of <paramref name="self"/>'s maneuver touch attack on <paramref name="target"/> at <paramref name="bab"/> (its racial bonus against the target's kind included).</summary>
        public static int TouchAttackModifier(CharacterController self, CharacterController target, int? bab)
            => self != null ? self.GetManeuverTouchAttackModifierAgainst(target, bab) : 0;

        /// <summary><paramref name="target"/>'s touch AC against <paramref name="self"/>'s maneuver touch attack.</summary>
        public static int TouchArmorClass(CharacterController self, CharacterController target)
            => target != null ? target.GetManeuverTouchArmorClassAgainst(self) : 0;

        /// <summary>
        /// The share of <paramref name="self"/>'s nonspell touch attacks on <paramref name="target"/> (a trip or grapple
        /// touch, the death touch), or of its disarms and sunders that win their opposed rolls, that hit and are not lost
        /// after the hit: 1 minus the miss chance it meets (the target's, a blinded attacker's 50% included, Blind-Fight's
        /// reroll counted; MissChanceRoll.ExpectedMissShare, PHB p.152, p.89), times 1 minus a blinking attacker's own 20%
        /// (TouchAttackRules.MissesByAttackerBlink, PHB p.206; combat basics step 7, batch 17 step 3b).
        /// <paramref name="targetHasAttacked"/>: the target attacks first (a counter-disarm's target), which ends an
        /// invisibility that an attack ends (PHB p.245).
        /// </summary>
        public static float TouchNotConcealedChance(CharacterController self, CharacterController target, bool ranged, bool targetHasAttacked = false)
        {
            if (self == null || target == null || target.Stats == null)
                return 1f;
            int concealment = targetHasAttacked ? target.GetConcealmentMissChanceAfterAttacking(self, ranged) : target.GetConcealmentMissChance(self, ranged);
            float notConcealed = 1f - MissChanceRoll.ExpectedMissShare(self, target, ranged, concealment, target.GetNonConcealmentMissChance(self, ranged));
            return notConcealed * (1f - UnityEngine.Mathf.Clamp01(self.GetBlinkAttackerMissChance() / 100f));
        }

        /// <summary>
        /// <paramref name="target"/>'s current hit points, read true (0 without a creature): the death touch's value needs
        /// the number its 1d6 per cleric level must reach (PHB p.186; batch 14 step 14). The knowledge facade has only the
        /// WoundBand, so batch 17 decides what an observer may know of the exact number (the plan's HpCurrent).
        /// </summary>
        public static int CurrentHitPoints(CharacterController target)
            => target != null && target.Stats != null ? target.Stats.CurrentHP : 0;

        /// <summary>
        /// <paramref name="target"/> is a living creature: it has stats and is not dead (CharacterStats.IsDead), read true
        /// (false without a creature). The foe-reach estimate (TurnOptionValue.FoeReach, batch 14 step 13) reads it for the
        /// foe and for the creature it could attack; moved here by AI-089 so the valuation reads no foe past this choke point.
        /// </summary>
        public static bool Alive(CharacterController target)
            => target != null && target.Stats != null && !target.Stats.IsDead;

        // ── A gaze's value (GazeValue, batch 16 step 13) ──

        /// <summary><paramref name="target"/>'s gaze stance (CharacterController.GazeStance; MM p.310), read true; Normal without a creature.</summary>
        public static GazeStance GazeStanceOf(CharacterController target)
            => target != null && target.Stats != null ? target.GazeStance : GazeStance.Normal;

        /// <summary>
        /// Whether <paramref name="target"/> would save against <paramref name="gazer"/>'s gaze now: it looks
        /// (GazeRules.LookingTest: range, sight, line of effect, its eyes open) and is not immune (GazeRules.Immunity), read
        /// true. The averting 50% is the caller's (<see cref="GazeStanceOf"/>).
        /// </summary>
        public static bool MeetsGaze(CharacterController target, CharacterController gazer)
        {
            AuraAbilityDefinition gaze = GazeRules.GazeOf(gazer);
            return gaze != null && target != null && target.Stats != null
                   && GazeRules.LookingTest(target, gazer).Looking && GazeRules.Immunity(target, gazer, gaze) == null;
        }

        /// <summary><paramref name="target"/> would not save against <paramref name="gazer"/>'s gaze: it does not see (blinded, or its eyes shut, included), or it is immune (GazeRules), read true.</summary>
        public static bool IgnoresGaze(CharacterController target, CharacterController gazer)
            => GazeRules.IsSightless(target) || target.GazeStance == GazeStance.Shut || target.HasCondition(CombatConditionType.Blinded) || GazeRules.Immunity(target, gazer, GazeRules.GazeOf(gazer)) != null;

        /// <summary>The percent chance that <paramref name="looker"/> needs no save against <paramref name="gazer"/>'s gaze because of what lies between them or how it is lit: 20 when fog, magical darkness or dim light conceals the gazer (SightRules.ObscuredPercent, the rule's own), 100 when fog, sleet or a Wall of Fire hides it (no line of sight, so no gaze to meet; DR41) or darkness hides either from the other (DMG p.302), read true.</summary>
        public static int GazeObscuredPercent(CharacterController looker, CharacterController gazer)
            => SightRules.HasLineOfSight(looker, gazer) && !SightRules.IsHiddenByDarkness(looker, gazer) && !SightRules.IsHiddenByDarkness(gazer, looker) ? SightRules.ObscuredPercent(looker, gazer, out _) : 100;

        // ── A sonic attack's value (SonicAttackValue, batch 16 step 18) ──

        /// <summary>
        /// The creatures <paramref name="self"/>'s effect <paramref name="mode"/> aimed at <paramref name="aim"/> would call
        /// on to save now (AuraTriggerRules.Subjects: in the area, in scope, not immune), read true.
        /// </summary>
        public static List<CharacterController> SonicAttackSubjects(CharacterController self, AuraAbilityDefinition mode, CharacterController aim,
            IList<CharacterController> all, GameManager gm)
            => AuraTriggerRules.Subjects(self, mode, aim, all, gm);

        // ── A breath's value (BreathValue, batch 16 step 11 review) ──

        /// <summary><paramref name="target"/> has <paramref name="condition"/> (CharacterController.HasCondition), read true; false without stats.</summary>
        public static bool Suffers(CharacterController target, CombatConditionType condition)
            => target != null && target.Stats != null && target.HasCondition(condition);

        /// <summary><paramref name="target"/>'s attack penalty from a slow effect (CharacterStats.SlowAttackPenalty: below 0 while slowed), read true; 0 without stats.</summary>
        public static int SlowAttackPenaltyOf(CharacterController target)
            => target != null && target.Stats != null ? target.Stats.SlowAttackPenalty : 0;

        /// <summary>
        /// Charm person's +5 on <paramref name="target"/>'s save against <paramref name="charmer"/> (SaveRules.SituationalBonus,
        /// SpellCaster.IsBeingThreatenedBy; PHB p.209), read true; 0 when it does not apply.
        /// </summary>
        public static int CharmThreatBonus(CharacterController target, CharacterController charmer)
            => SpellCaster.IsBeingThreatenedBy(target, charmer) ? 5 : 0;

        /// <summary>
        /// <paramref name="bearer"/>'s <paramref name="aura"/> already holds <paramref name="target"/>, so it makes no new save
        /// (AuraEffectRules.AlreadyHeldBy, the rule's own test; batch 16 step 19), read true.
        /// </summary>
        public static bool HeldByAura(CharacterController target, CharacterController bearer, AuraAbilityDefinition aura)
            => AuraEffectRules.AlreadyHeldBy(target, bearer, aura);

        /// <summary><paramref name="target"/> has Evasion (CharacterStats.HasEvasion; PHB p.50), read true.</summary>
        public static bool HasEvasion(CharacterController target)
            => target != null && target.Stats != null && target.Stats.HasEvasion;

        /// <summary><paramref name="target"/> has Improved Evasion (CharacterStats.HasImprovedEvasion; PHB p.41-42), read true.</summary>
        public static bool HasImprovedEvasion(CharacterController target)
            => target != null && target.Stats != null && target.Stats.HasImprovedEvasion;

        /// <summary><paramref name="target"/>'s anchor square (its true square, as AoESystem.IsCreatureInArea reads it); (0,0) without a creature.</summary>
        public static UnityEngine.Vector2Int SquareOf(CharacterController target)
            => target != null ? target.GridPosition : default(UnityEngine.Vector2Int);

        /// <summary>
        /// The expected damage of one hit of <paramref name="attacker"/> with <paramref name="weapon"/> (null: a natural
        /// attack or the unarmed strike), <paramref name="count"/>d<paramref name="sides"/> + <paramref name="bonus"/>
        /// (AttackValue.MainHitDice, NaturalHitDice), on <paramref name="subject"/> after its immunity, resistance and damage
        /// reduction (AI-091): the attack path's own packet (CharacterController.BuildWeaponHitPacket: the weapon's damage
        /// types, material, magic and alignment, DMG p.291) through the damage pipeline's own rules
        /// (CharacterStats.IsDamageNegatedByImmunity, FlatMitigationAgainst: GetResistanceAgainst, PickDamageReduction; MM
        /// p.307, p.314), the reduction taken off each roll (AttackValue.ExpectedHitAfterReduction). Read true, so batch 17
        /// can gate what an observer knows of the subject's defenses. The raw average (AttackValue.AverageOfDice) without a
        /// subject or when nothing of the subject's applies. With no weapon, <paramref name="natural"/> is the natural attack
        /// whose own damage types the hit deals (NaturalAttackDefinition.GetPhysicalDamageTypes, MM p.312; combat basics step 6,
        /// CMB-140); null for an unarmed strike (bludgeoning).
        /// </summary>
        public static float HitAfterMitigation(CharacterController attacker, CharacterController subject, int count, int sides,
            int bonus, ItemData weapon, bool isRangedAttack, NaturalAttackDefinition natural = null)
        {
            float raw = AttackValue.AverageOfDice(count, sides, bonus);
            if (attacker == null || subject == null || subject.Stats == null || !subject.Stats.HasDamageMitigation)
                return raw;
            DamagePacket packet = attacker.BuildWeaponHitPacket(weapon, isRangedAttack, nonlethal: false,
                rawDamage: UnityEngine.Mathf.RoundToInt(raw), sourceName: "estimate",
                naturalDamageTypes: weapon == null && natural != null ? natural.GetPhysicalDamageTypes() : DamageBypassTag.None);
            if (subject.Stats.IsDamageNegatedByImmunity(packet))
                return 0f;
            int reduction = subject.Stats.FlatMitigationAgainst(packet);
            return reduction <= 0 ? raw : AttackValue.ExpectedHitAfterReduction(count, sides, bonus, reduction);
        }

        /// <summary><paramref name="target"/>'s move in squares this round (CharacterStats.MoveRange: 0 when a condition blocks movement), read true (0 without stats; AI-089).</summary>
        public static int MoveSquares(CharacterController target)
            => target != null && target.Stats != null ? target.Stats.MoveRange : 0;

        /// <summary>
        /// The creature-side conditions of <paramref name="target"/>'s charge next round (GameManager.CanCharge's legality
        /// read ahead, PHB p.154; TurnOptionValue.FoeReach.CanChargeNextRound): a melee attack to make (a melee weapon, or
        /// unarmed: CharacterController.HasMeleeWeaponEquipped), standing, not grappling, not fatigued, exhausted or
        /// entangled, not blinded, by the dark either (a charge needs line of sight to its target at the start of the turn, PHB p.155; batch 17
        /// step 3) and not limited to a move action. Read true, in that order (AI-089); the caller checks the move.
        /// </summary>
        public static bool ChargeConditionsMet(CharacterController target)
            => target != null && target.Stats != null && target.HasMeleeWeaponEquipped()
               && !target.HasCondition(CombatConditionType.Prone) && !target.IsGrappling()
               && !target.Stats.IsFatiguedOrExhausted && !target.HasCondition(CombatConditionType.Entangled)
               && !target.HasCondition(CombatConditionType.Blinded) && !SightRules.IsBlindedByDarkness(target)
               && (target.Actions == null || !target.Actions.MoveActionOnly);

        /// <summary><paramref name="target"/> may take only a single move or standard action this round (its action economy's SingleActionOnly; AI-089).</summary>
        public static bool SingleActionOnly(CharacterController target)
            => target != null && target.Actions != null && target.Actions.SingleActionOnly;

        /// <summary><paramref name="target"/>'s modifier to resist a trip: the better of Strength and Dexterity, size, stability (PHB p.158).</summary>
        public static int TripResistModifier(CharacterController target)
            => target != null ? target.GetTripOrOverrunDefenderCheckModifier() : 0;

        /// <summary><paramref name="target"/>'s Strength-check modifier when it trips (its counter-trip, PHB p.158).</summary>
        public static int TripCheckModifier(CharacterController target)
            => target != null ? target.GetTripAttackerCheckModifier() : 0;

        /// <summary>May <paramref name="target"/> try to trip <paramref name="self"/> back after a trip by it fails (PHB p.158; CharacterController.CanCounterTrip)?</summary>
        public static bool CanCounterTrip(CharacterController self, CharacterController target)
            => target != null && self != null && target.CanCounterTrip(self, out _);

        /// <summary><paramref name="target"/>'s opposed grapple-check modifier against a grapple started on it (PHB p.156).</summary>
        public static int GrappleResistModifier(CharacterController target)
            => target != null ? target.GetGrappleCheckModifierToResistStart() : 0;

        /// <summary>A hold by <paramref name="self"/> automatically fails: <paramref name="target"/> is two or more sizes larger (PHB p.156).</summary>
        public static bool GrappleHoldFailsBySize(CharacterController self, CharacterController target)
            => self != null && self.GrappleHoldFailsBySize(target);

        /// <summary>The terms of a disarm by <paramref name="self"/> on <paramref name="target"/>'s item in <paramref name="slot"/> (null: the default); false when it holds nothing to disarm.</summary>
        public static bool TryDisarm(CharacterController self, CharacterController target, EquipSlot? slot, int? bab,
            out CharacterController.DisarmCheckModifiers modifiers, ItemData attackerWeaponOverride = null)
        {
            modifiers = default(CharacterController.DisarmCheckModifiers);
            return self != null && self.TryGetDisarmCheckModifiersAgainst(target, slot, bab, out modifiers, attackerWeaponOverride);
        }

        /// <summary>The terms of <paramref name="target"/>'s counter-disarm on <paramref name="self"/> (PHB p.155; ResolveDisarm's counter: its main-hand weapon, full BAB, the default item).</summary>
        public static bool TryCounterDisarm(CharacterController self, CharacterController target, out CharacterController.DisarmCheckModifiers modifiers)
        {
            modifiers = default(CharacterController.DisarmCheckModifiers);
            return target != null && target.TryGetDisarmCheckModifiersAgainst(self, null, null, out modifiers);
        }

        /// <summary>The terms of a sunder by <paramref name="self"/> on <paramref name="target"/>'s item in <paramref name="slot"/> (null: the default), with <paramref name="attackerWeaponOverride"/> or natural attack <paramref name="naturalAttackIndex"/> (0 or more) when given; false when nothing can be sundered.</summary>
        public static bool TrySunder(CharacterController self, CharacterController target, EquipSlot? slot, int? bab,
            out CharacterController.SunderCheckModifiers modifiers, ItemData attackerWeaponOverride = null, int naturalAttackIndex = -1)
        {
            modifiers = default(CharacterController.SunderCheckModifiers);
            return self != null && self.TryGetSunderCheckModifiersAgainst(target, slot, bab, out modifiers, attackerWeaponOverride, naturalAttackIndex);
        }

        /// <summary>The chance <paramref name="provoker"/>'s AoO hits <paramref name="victim"/> (ThreatSystem.EstimateAoOHitChance): the provoker's true attack bonus, read here so batch 17 can gate it.</summary>
        public static float AoOHitChance(CharacterController provoker, CharacterController victim)
            => provoker != null && victim != null ? ThreatSystem.EstimateAoOHitChance(provoker, victim) : 0f;

        /// <summary>The expected damage of <paramref name="provoker"/>'s AoO on <paramref name="victim"/> (ThreatSystem.EstimateExpectedAoODamage): the provoker's true attack and damage, read here so batch 17 can gate them.</summary>
        public static float ExpectedAoODamage(CharacterController provoker, CharacterController victim)
            => provoker != null && victim != null ? ThreatSystem.EstimateExpectedAoODamage(provoker, victim) : 0f;

        /// <summary>The creatures that take an AoO when <paramref name="self"/> starts <paramref name="type"/> on <paramref name="target"/> (ThreatSystem.GetManeuverAoOProvokers, the rule the maneuver core resolves).</summary>
        public static List<CharacterController> ManeuverProvokers(CharacterController self, CharacterController target, SpecialAttackType type,
            List<CharacterController> allCharacters)
            => ThreatSystem.GetManeuverAoOProvokers(self, target, type, allCharacters);

        /// <summary>
        /// The creatures that take an AoO when <paramref name="self"/>, having won a grapple hold, moves into
        /// <paramref name="target"/>'s space: the resolver's own list (ThreatSystem.GetGrappleEntryMoveAoOProvokers at the
        /// destination CharacterController.TryPlanGrappleEntry picks; combat basics step 20). Empty when it would not move
        /// (already there, or it cannot move in and would let go).
        /// </summary>
        public static List<CharacterController> GrappleEntryProvokers(CharacterController self, CharacterController target, List<CharacterController> allCharacters)
        {
            if (allCharacters == null || self == null || target == null
                || !self.TryPlanGrappleEntry(target, out UnityEngine.Vector2Int destination, out bool alreadyThere, out _) || alreadyThere)
                return new List<CharacterController>();
            return ThreatSystem.GetGrappleEntryMoveAoOProvokers(self, target, destination, allCharacters);
        }

        // ── A spell's value (SpellValue, batch 15 step 12) ──

        /// <summary><paramref name="target"/>'s name for a trace reason ("" without a creature).</summary>
        public static string NameOf(CharacterController target)
            => target == null ? "" : target.Stats != null ? target.Stats.CharacterName : target.name;

        /// <summary><paramref name="target"/>'s armor class, read true (0 without a creature).</summary>
        public static int ArmorClassOf(CharacterController target)
            => target != null && target.Stats != null ? target.Stats.ArmorClass : 0;

        /// <summary>The hit points <paramref name="target"/> has lost, read true (0 without a creature).</summary>
        public static int HitPointsLost(CharacterController target)
            => target != null && target.Stats != null ? System.Math.Max(0, target.Stats.TotalMaxHP - target.Stats.CurrentHP) : 0;

        /// <summary>Whether <paramref name="spell"/>'s energy harms <paramref name="target"/> (SpellDiceRules.Harms: a cure harms an undead, PHB p.215); true without stats.</summary>
        public static bool HarmedBy(SpellData spell, CharacterController target)
            => target == null || target.Stats == null || SpellDiceRules.Harms(spell, target.Stats);

        /// <summary>
        /// Whether <paramref name="target"/> is a swarm immune to <paramref name="spell"/> (a spell that targets a specific
        /// number of creatures, MM p.316; batch 15 step 13, AI-059), as an onlooker sees it (SwarmRules.LooksImmuneToSpell:
        /// the hive mind from its visible tag, not the swarm's exact hit points); false without stats.
        /// </summary>
        public static bool SwarmImmuneTo(SpellData spell, CharacterController target)
            => target != null && target.Stats != null && SwarmRules.LooksImmuneToSpell(target.Stats, spell);

        /// <summary>Whether <paramref name="spell"/> heals <paramref name="target"/> (SpellDiceRules.Heals); false without stats.</summary>
        public static bool HealedBy(SpellData spell, CharacterController target)
            => target != null && target.Stats != null && SpellDiceRules.Heals(spell, target.Stats);

        /// <summary>
        /// <paramref name="target"/>'s resistance to <paramref name="type"/> by the damage pipeline's own getters (batch 15
        /// step 12 review): -1 for an immunity (CharacterStats.TryGetTypedImmunity: DamageImmunities and the creature's
        /// Immunities flags, MM p.310), else the higher of its resistance entries and an active Resist Energy
        /// (CharacterStats.GetResistanceAgainst, PHB p.272), 0 without one or without a creature.
        /// </summary>
        public static int EnergyResistance(CharacterController target, DamageType type)
        {
            if (target == null || target.Stats == null)
                return 0;
            var types = new HashSet<DamageType> { type };
            if (target.Stats.TryGetTypedImmunity(types, out _))
                return -1;
            return System.Math.Max(0, target.Stats.GetResistanceAgainst(types, out _, out _, out _));
        }

        /// <summary><paramref name="target"/> is immune to mind-affecting effects (SpellUtilities.IsImmuneToMindAffecting: undead, constructs, mindless creatures and the like), read true; false without a creature.</summary>
        public static bool ImmuneToMindAffecting(CharacterController target)
            => target != null && SpellUtilities.IsImmuneToMindAffecting(target);

        /// <summary>
        /// Why <paramref name="target"/> cannot understand <paramref name="caster"/>'s language-dependent
        /// <paramref name="spell"/> (LanguageDependentRules.SpellProblem: Int 2 or less, deafened, a Silence; PHB p.174;
        /// batch 16 step 8c), read true; null when it can, when the spell is not language-dependent, or without a creature.
        /// </summary>
        public static string LanguageProblem(SpellData spell, CharacterController caster, CharacterController target)
            => target == null ? null : LanguageDependentRules.SpellProblem(spell, caster, target);

        /// <summary>
        /// <paramref name="target"/> already follows a suggestion from <paramref name="caster"/> or one of its allies (any
        /// Suggested condition whose suggester is on the caster's side; BardicMusicRules.IsSuggestedBySideOf), read true;
        /// false without either.
        /// </summary>
        public static bool SuggestedBySide(CharacterController target, CharacterController caster)
            => target != null && caster != null && BardicMusicRules.IsSuggestedBySideOf(target, caster);

        /// <summary>
        /// The change in the average of one hit of <paramref name="target"/>'s main attack's dice when it grows
        /// (<paramref name="sizeShift"/> +1) or shrinks (-1) one size category (DMG p.28, WeaponDamageScaler; the dice from
        /// AttackValue.MainHitDice at its current size, CharacterStats.CurrentSizeCategory); 0 without a creature or a step.
        /// </summary>
        public static float SizeStepHitChange(CharacterController target, int sizeShift)
        {
            if (target == null || target.Stats == null || sizeShift == 0)
                return 0f;
            if (!AttackValue.MainHitDice(target, out int count, out int sides, out _))
                return 0f;
            SizeCategory from = target.Stats.CurrentSizeCategory;
            SizeCategory to;
            bool stepped = sizeShift > 0 ? from.TryIncrease(out to) : from.TryDecrease(out to);
            if (!stepped || !WeaponDamageScaler.TryScaleDamageDice(count, sides, from, to, out int newCount, out int newSides))
                return 0f;
            return newCount * (newSides + 1) * 0.5f - count * (sides + 1) * 0.5f;
        }

        /// <summary><paramref name="target"/>'s hit dice (CharacterStats.GetHitDice, CHR-071), read true (0 without a creature).</summary>
        public static int HitDiceOf(CharacterController target)
            => target != null && target.Stats != null ? target.Stats.GetHitDice() : 0;

        /// <summary>
        /// The AC a buff's typed bonuses add to <paramref name="target"/> after stacking (PHB p.171: bonuses of one type do
        /// not stack, the higher applies): each of <paramref name="armor"/>, <paramref name="shield"/>,
        /// <paramref name="deflection"/> and <paramref name="naturalEnhancement"/> less the bonus of that type the target
        /// already has (CharacterStats.ArmorClass's own terms: worn armor with Magic Vestment or a spell's armor bonus, the
        /// shield bonus, EffectiveDeflectionBonus, NaturalArmorEnhancementBonus), at least 0. The listed sum without a creature.
        /// </summary>
        public static int ArmorClassGain(CharacterController target, int armor, int shield, int deflection, int naturalEnhancement)
        {
            if (target == null || target.Stats == null)
                return System.Math.Max(0, armor) + System.Math.Max(0, shield) + System.Math.Max(0, deflection) + System.Math.Max(0, naturalEnhancement);
            CharacterStats s = target.Stats;
            int gain = 0;
            if (armor > 0)
                gain += System.Math.Max(0, armor - System.Math.Max(s.ArmorBonus + s.MagicVestmentACBonus, s.SpellACBonus));
            if (shield > 0)
                gain += System.Math.Max(0, shield - s.ShieldBonus);
            if (deflection > 0)
                gain += System.Math.Max(0, deflection - s.EffectiveDeflectionBonus);
            if (naturalEnhancement > 0)
                gain += System.Math.Max(0, naturalEnhancement - s.NaturalArmorEnhancementBonus);
            return gain;
        }

        /// <summary>
        /// <paramref name="target"/>'s save bonus for a spell whose saving throw text is <paramref name="savingThrowType"/>
        /// (Fortitude, Reflex or Will, matched by its first letters); null when the text names none of them or without a creature.
        /// </summary>
        public static int? SaveBonusAgainst(CharacterController target, string savingThrowType)
        {
            if (target == null || target.Stats == null || string.IsNullOrEmpty(savingThrowType))
                return null;
            if (savingThrowType.IndexOf("Fort", System.StringComparison.OrdinalIgnoreCase) >= 0) return target.Stats.FortitudeSave;
            if (savingThrowType.IndexOf("Ref", System.StringComparison.OrdinalIgnoreCase) >= 0) return target.Stats.ReflexSave;
            if (savingThrowType.IndexOf("Will", System.StringComparison.OrdinalIgnoreCase) >= 0) return target.Stats.WillSave;
            return null;
        }

        /// <summary><paramref name="target"/>'s spell resistance, read true (0 without a creature).</summary>
        public static int SpellResistanceOf(CharacterController target)
            => target != null && target.Stats != null ? target.Stats.SpellResistance : 0;

        /// <summary>
        /// The miss chance <paramref name="attacker"/> faces against <paramref name="target"/> (CharacterController.GetMissChance:
        /// its concealment, read true; batch 16 step 8b, ConcealmentValue). 0 without a target.
        /// </summary>
        public static int MissChanceAgainst(CharacterController attacker, CharacterController target, bool ranged)
            => target != null && target.Stats != null ? target.GetMissChance(attacker, ranged) : 0;

        /// <summary>
        /// The miss chance <paramref name="attacker"/> would face against <paramref name="target"/> if a Faerie Fire outline
        /// were on it (CharacterController.GetMissChanceIfOutlined; batch 16 step 8b). 0 without a target.
        /// </summary>
        public static int MissChanceIfOutlinedAgainst(CharacterController attacker, CharacterController target, bool ranged)
            => target != null && target.Stats != null ? target.GetMissChanceIfOutlined(attacker, ranged) : 0;

        /// <summary>
        /// The miss chance <paramref name="attacker"/> would face against <paramref name="target"/> with no magical darkness
        /// in play (CharacterController.GetMissChanceWithoutMagicalDarkness: its other concealment, read true; batch 16 step
        /// 8b review, ConcealmentValue.ZoneValue). 0 without a target.
        /// </summary>
        public static int MissChanceWithoutMagicalDarknessAgainst(CharacterController attacker, CharacterController target, bool ranged)
            => target != null && target.Stats != null ? target.GetMissChanceWithoutMagicalDarkness(attacker, ranged) : 0;

        /// <summary>
        /// The square <paramref name="observer"/> believes <paramref name="target"/> is in (batch 16 step 8b, Faerie Fire's
        /// aim): its true square when the observer can see it (CharacterController.CanVisuallyPerceive) or it is on the
        /// observer's side; else the observer's last-known square of it (LastKnownPositionTracker: where it was last seen or
        /// pinpointed); null when the observer has no idea where it is.
        /// </summary>
        public static UnityEngine.Vector2Int? BelievedSquareOf(CharacterController observer, CharacterController target)
        {
            if (target == null || target.Stats == null)
                return null;
            if (LocatesTruly(observer, target))
                return target.GridPosition;
            LastKnownPositionTracker tracker = observer.GetComponent<LastKnownPositionTracker>();
            return tracker != null ? tracker.GetLastKnownPosition(target) : null;
        }

        /// <summary>
        /// Whether <paramref name="observer"/> knows where <paramref name="target"/> truly is: itself, on its side, or seen
        /// (CharacterController.CanVisuallyPerceive), the test <see cref="BelievedSquareOf"/> uses before the last-known square.
        /// </summary>
        public static bool LocatesTruly(CharacterController observer, CharacterController target)
            => target != null && target.Stats != null
               && (observer == null || observer == target || TeamUtility.IsAlly(observer, target) || observer.CanVisuallyPerceive(target));

        /// <summary>
        /// The elevation in feet <paramref name="observer"/> believes <paramref name="target"/> has (batch 16 step 8b review,
        /// with <see cref="BelievedSquareOf"/>): its true elevation when <see cref="LocatesTruly"/>, else the one recorded with
        /// the observer's last-known square of it (LastKnownPositionTracker.GetLastKnownElevation); null when it has no idea.
        /// </summary>
        public static int? BelievedElevationOf(CharacterController observer, CharacterController target)
        {
            if (target == null || target.Stats == null)
                return null;
            if (LocatesTruly(observer, target))
                return target.ElevationFeet;
            LastKnownPositionTracker tracker = observer.GetComponent<LastKnownPositionTracker>();
            return tracker != null ? tracker.GetLastKnownElevation(target) : null;
        }

        /// <summary>
        /// The squares from <paramref name="observer"/>'s anchor to where it believes <paramref name="target"/> is, heights counted
        /// (batch 17 step 6b: the nearest creature it has noticed); its true place when it has no square of it to go by. With
        /// <paramref name="from"/> the squares from that creature's anchor instead (a summon that guards its caster).
        /// </summary>
        public static int BelievedDistanceSquares(CharacterController observer, CharacterController target, CharacterController from = null)
        {
            if (from == null)
                from = observer;
            if (!LocatesTruly(observer, target) && BelievedSquareOf(observer, target) is UnityEngine.Vector2Int square)
                return VerticalGeometry.AnchorToCellDistanceSquares(from, square, BelievedElevationOf(observer, target) ?? 0);
            return VerticalGeometry.AnchorDistanceSquares(from, target);
        }

        /// <summary>
        /// The space <paramref name="observer"/> believes <paramref name="target"/> fills: its size at the believed square
        /// (<see cref="BelievedSquareOf"/>) and elevation; null when the observer has no idea where it is (batch 17 step 4).
        /// </summary>
        internal static CreatureLineOfEffect.Space? BelievedSpaceOf(CharacterController observer, CharacterController target)
        {
            UnityEngine.Vector2Int? square = BelievedSquareOf(observer, target);
            if (!square.HasValue)
                return null;
            return CreatureLineOfEffect.Space.At(target, square.Value, BelievedElevationOf(observer, target) ?? 0);
        }

        /// <summary>Whether magical darkness conceals anything from <paramref name="attacker"/> (SightRules.MeetsMagicalDarkness: not from a devil, MM p.51), read true.</summary>
        public static bool MeetsMagicalDarkness(CharacterController attacker) => attacker != null && SightRules.MeetsMagicalDarkness(attacker);

        /// <summary>
        /// Whether <paramref name="attacker"/>'s Blind-Fight rerolls a concealment miss in melee against <paramref name="target"/>
        /// (BlindFightRules.Helps; PHB p.89), read true.
        /// </summary>
        public static bool RerollsConcealment(CharacterController attacker, CharacterController target)
            => BlindFightRules.Helps(attacker, target);

        /// <summary>Whether <paramref name="target"/> holds only ranged weapons (CharacterController.IsRangedOnlyCombatLoadout), read true.</summary>
        public static bool FightsAtRangeOnly(CharacterController target)
            => target != null && target.IsRangedOnlyCombatLoadout();

        /// <summary>The squares between <paramref name="from"/> and <paramref name="target"/> (SquareGridUtils.GetDistance); int.MaxValue without both.</summary>
        public static int SquaresApart(CharacterController from, CharacterController target)
            => from != null && target != null ? SquareGridUtils.GetDistance(from.GridPosition, target.GridPosition) : int.MaxValue;
    }
}
