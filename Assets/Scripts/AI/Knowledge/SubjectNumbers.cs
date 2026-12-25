using System.Collections.Generic;
using DND35.AI.Valuation;
using UnityEngine;

namespace DND35.AI.Knowledge
{
    /// <summary>
    /// The numbers <see cref="Observer"/> goes by when it weighs <see cref="Subject"/>: hit points, armor class, saves,
    /// defenses, maneuver modifiers and what the subject deals as an attacker (batch 17 step 13,
    /// docs/designs/fair_sight_batch17.md "New types"). Given by <see cref="KnowledgeService.Numbers"/>:
    /// <see cref="TrueNumbers"/> under open information; step 15b adds estimates for a creature that does not know them. AI
    /// estimates only: no rule reads these, and asking writes nothing and rolls nothing. Each member is described at its
    /// caller's side, <see cref="TargetNumbers"/>, which most AI code goes through. Never null, but <see cref="Subject"/> may
    /// be: every member then gives the value its description names for "without a creature".
    /// </summary>
    public abstract class SubjectNumbers
    {
        /// <summary>Whose knowledge this is; null for the truth (rules, tests, and callers that name no observer yet).</summary>
        public CharacterController Observer { get; }
        public CharacterController Subject { get; }

        protected SubjectNumbers(CharacterController observer, CharacterController subject)
        {
            Observer = observer;
            Subject = subject;
        }

        // The subject itself.
        public abstract string Name { get; }
        public abstract bool Alive { get; }
        public abstract int CurrentHitPoints { get; }
        public abstract int HitPointsLost { get; }
        public abstract int HitDice { get; }
        public abstract int ArmorClass { get; }
        public abstract int SpellResistance { get; }
        public abstract bool HasEvasion { get; }
        public abstract bool HasImprovedEvasion { get; }
        public abstract bool ImmuneToMindAffecting { get; }
        public abstract bool FightsAtRangeOnly { get; }
        public abstract bool Suffers(CombatConditionType condition);
        public abstract int SlowAttackPenalty { get; }

        // Its next round.
        public abstract int MoveSquares { get; }
        public abstract bool ChargeConditionsMet { get; }
        public abstract bool SingleActionOnly { get; }

        // It against a spell.
        public abstract int? SaveBonusAgainst(string savingThrowType);
        public abstract int EnergyResistance(DamageType type);
        public abstract bool HarmedBy(SpellData spell);
        public abstract bool HealedBy(SpellData spell);
        public abstract bool SwarmImmuneTo(SpellData spell);
        public abstract string LanguageProblem(SpellData spell, CharacterController caster);
        public abstract bool SuggestedBySide(CharacterController caster);
        public abstract int CharmThreatBonus(CharacterController charmer);
        public abstract float SizeStepHitChange(int sizeShift);
        public abstract int ArmorClassGain(int armor, int shield, int deflection, int naturalEnhancement);

        // It against a gaze or an aura.
        public abstract GazeStance GazeStance { get; }
        public abstract bool MeetsGaze(CharacterController gazer);
        public abstract bool IgnoresGaze(CharacterController gazer);
        /// <summary>The subject is the looker.</summary>
        public abstract int GazeObscuredPercent(CharacterController gazer);
        public abstract bool HeldByAura(CharacterController bearer, AuraAbilityDefinition aura);

        // It under a weapon attack.
        public abstract int MissChanceFrom(CharacterController attacker, bool ranged);
        public abstract int MissChanceIfOutlinedFrom(CharacterController attacker, bool ranged);
        public abstract int MissChanceWithoutMagicalDarknessFrom(CharacterController attacker, bool ranged);
        public abstract float HitAfterMitigation(CharacterController attacker, int count, int sides, int bonus, ItemData weapon,
            bool isRangedAttack, NaturalAttackDefinition natural = null);

        // It under a maneuver of self.
        public abstract int TouchAttackModifierOf(CharacterController self, int? bab);
        public abstract int TouchArmorClassAgainst(CharacterController self);
        public abstract float TouchNotConcealedChance(CharacterController self, bool ranged, bool targetHasAttacked = false);
        public abstract int TripResistModifier { get; }
        public abstract int TripCheckModifier { get; }
        public abstract bool CanCounterTrip(CharacterController self);
        public abstract int GrappleResistModifier { get; }
        public abstract bool GrappleHoldFailsBySize(CharacterController self);
        public abstract bool TryDisarm(CharacterController self, EquipSlot? slot, int? bab,
            out CharacterController.DisarmCheckModifiers modifiers, ItemData attackerWeaponOverride = null);
        public abstract bool TryCounterDisarm(CharacterController self, out CharacterController.DisarmCheckModifiers modifiers);
        public abstract bool TrySunder(CharacterController self, EquipSlot? slot, int? bab,
            out CharacterController.SunderCheckModifiers modifiers, ItemData attackerWeaponOverride = null, int naturalAttackIndex = -1);
        public abstract List<CharacterController> ManeuverProvokers(CharacterController self, SpecialAttackType type,
            List<CharacterController> allCharacters);
        public abstract List<CharacterController> GrappleEntryProvokers(CharacterController self, List<CharacterController> allCharacters);

        // It as the attacker.
        public abstract float AoOHitChance(CharacterController victim);
        public abstract float ExpectedAoODamage(CharacterController victim);
        public abstract bool RerollsConcealment(CharacterController target);
        public abstract bool MeetsMagicalDarkness { get; }
        /// <summary>The subject is the creature whose sonic attack it is.</summary>
        public abstract List<CharacterController> SonicAttackSubjects(AuraAbilityDefinition mode, CharacterController aim,
            IList<CharacterController> all, GameManager gm);
    }

    /// <summary>
    /// The true numbers, straight from the shared rules getters the cores roll with, so an estimate never drifts from the
    /// roll (batch 14 step 8; the bodies of <see cref="TargetNumbers"/>, moved here unchanged by batch 17 step 13). Open
    /// information, and every question without an observer. Read live: nothing is kept between two questions.
    /// </summary>
    public sealed class TrueNumbers : SubjectNumbers
    {
        public TrueNumbers(CharacterController observer, CharacterController subject) : base(observer, subject)
        {
        }

        public override string Name => Subject == null ? "" : Subject.Stats != null ? Subject.Stats.CharacterName : Subject.name;

        public override bool Alive => Subject != null && Subject.Stats != null && !Subject.Stats.IsDead;

        public override int CurrentHitPoints => Subject != null && Subject.Stats != null ? Subject.Stats.CurrentHP : 0;

        public override int HitPointsLost
            => Subject != null && Subject.Stats != null ? System.Math.Max(0, Subject.Stats.TotalMaxHP - Subject.Stats.CurrentHP) : 0;

        public override int HitDice => Subject != null && Subject.Stats != null ? Subject.Stats.GetHitDice() : 0;

        public override int ArmorClass => Subject != null && Subject.Stats != null ? Subject.Stats.ArmorClass : 0;

        public override int SpellResistance => Subject != null && Subject.Stats != null ? Subject.Stats.SpellResistance : 0;

        public override bool HasEvasion => Subject != null && Subject.Stats != null && Subject.Stats.HasEvasion;

        public override bool HasImprovedEvasion => Subject != null && Subject.Stats != null && Subject.Stats.HasImprovedEvasion;

        public override bool ImmuneToMindAffecting => Subject != null && SpellUtilities.IsImmuneToMindAffecting(Subject);

        public override bool FightsAtRangeOnly => Subject != null && Subject.IsRangedOnlyCombatLoadout();

        public override bool Suffers(CombatConditionType condition)
            => Subject != null && Subject.Stats != null && Subject.HasCondition(condition);

        public override int SlowAttackPenalty => Subject != null && Subject.Stats != null ? Subject.Stats.SlowAttackPenalty : 0;

        public override int MoveSquares => Subject != null && Subject.Stats != null ? Subject.Stats.MoveRange : 0;

        public override bool ChargeConditionsMet
            => Subject != null && Subject.Stats != null && Subject.HasMeleeWeaponEquipped()
               && !Subject.HasCondition(CombatConditionType.Prone) && !Subject.IsGrappling()
               && !Subject.Stats.IsFatiguedOrExhausted && !Subject.HasCondition(CombatConditionType.Entangled)
               && !SightRules.IsBlindOrInTheDark(Subject)
               && (Subject.Actions == null || !Subject.Actions.MoveActionOnly);

        public override bool SingleActionOnly => Subject != null && Subject.Actions != null && Subject.Actions.SingleActionOnly;

        public override int? SaveBonusAgainst(string savingThrowType)
        {
            if (Subject == null || Subject.Stats == null || string.IsNullOrEmpty(savingThrowType))
                return null;
            if (savingThrowType.IndexOf("Fort", System.StringComparison.OrdinalIgnoreCase) >= 0) return Subject.Stats.FortitudeSave;
            if (savingThrowType.IndexOf("Ref", System.StringComparison.OrdinalIgnoreCase) >= 0) return Subject.Stats.ReflexSave;
            if (savingThrowType.IndexOf("Will", System.StringComparison.OrdinalIgnoreCase) >= 0) return Subject.Stats.WillSave;
            return null;
        }

        public override int EnergyResistance(DamageType type)
        {
            if (Subject == null || Subject.Stats == null)
                return 0;
            var types = new HashSet<DamageType> { type };
            if (Subject.Stats.TryGetTypedImmunity(types, out _))
                return -1;
            return System.Math.Max(0, Subject.Stats.GetResistanceAgainst(types, out _, out _, out _));
        }

        public override bool HarmedBy(SpellData spell)
            => Subject == null || Subject.Stats == null || SpellDiceRules.Harms(spell, Subject.Stats);

        public override bool HealedBy(SpellData spell)
            => Subject != null && Subject.Stats != null && SpellDiceRules.Heals(spell, Subject.Stats);

        public override bool SwarmImmuneTo(SpellData spell)
            => Subject != null && Subject.Stats != null && SwarmRules.LooksImmuneToSpell(Subject.Stats, spell);

        public override string LanguageProblem(SpellData spell, CharacterController caster)
            => Subject == null ? null : LanguageDependentRules.SpellProblem(spell, caster, Subject);

        public override bool SuggestedBySide(CharacterController caster)
            => Subject != null && caster != null && BardicMusicRules.IsSuggestedBySideOf(Subject, caster);

        public override int CharmThreatBonus(CharacterController charmer)
            => SpellCaster.IsBeingThreatenedBy(Subject, charmer) ? 5 : 0;

        public override float SizeStepHitChange(int sizeShift)
        {
            if (Subject == null || Subject.Stats == null || sizeShift == 0)
                return 0f;
            if (!AttackValue.MainHitDice(Subject, out int count, out int sides, out _))
                return 0f;
            SizeCategory from = Subject.Stats.CurrentSizeCategory;
            SizeCategory to;
            bool stepped = sizeShift > 0 ? from.TryIncrease(out to) : from.TryDecrease(out to);
            if (!stepped || !WeaponDamageScaler.TryScaleDamageDice(count, sides, from, to, out int newCount, out int newSides))
                return 0f;
            return newCount * (newSides + 1) * 0.5f - count * (sides + 1) * 0.5f;
        }

        public override int ArmorClassGain(int armor, int shield, int deflection, int naturalEnhancement)
        {
            if (Subject == null || Subject.Stats == null)
                return System.Math.Max(0, armor) + System.Math.Max(0, shield) + System.Math.Max(0, deflection) + System.Math.Max(0, naturalEnhancement);
            CharacterStats s = Subject.Stats;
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

        public override GazeStance GazeStance
            => Subject != null && Subject.Stats != null ? Subject.GazeStance : global::GazeStance.Normal;

        public override bool MeetsGaze(CharacterController gazer)
        {
            AuraAbilityDefinition gaze = GazeRules.GazeOf(gazer);
            return gaze != null && Subject != null && Subject.Stats != null
                   && GazeRules.LookingTest(Subject, gazer).Looking && GazeRules.Immunity(Subject, gazer, gaze) == null;
        }

        public override bool IgnoresGaze(CharacterController gazer)
            => GazeRules.IsSightless(Subject) || Subject.GazeStance == global::GazeStance.Shut || SightRules.HasNoEyes(Subject)
               || GazeRules.Immunity(Subject, gazer, GazeRules.GazeOf(gazer)) != null;

        public override int GazeObscuredPercent(CharacterController gazer)
            => SightRules.HasLineOfSight(Subject, gazer) && !SightRules.IsHiddenByDarkness(Subject, gazer) && !SightRules.IsHiddenByDarkness(gazer, Subject)
                ? SightRules.ObscuredPercent(Subject, gazer, out _) : 100;

        public override bool HeldByAura(CharacterController bearer, AuraAbilityDefinition aura)
            => AuraEffectRules.AlreadyHeldBy(Subject, bearer, aura);

        public override int MissChanceFrom(CharacterController attacker, bool ranged)
            => Subject != null && Subject.Stats != null ? Subject.GetMissChance(attacker, ranged) : 0;

        public override int MissChanceIfOutlinedFrom(CharacterController attacker, bool ranged)
            => Subject != null && Subject.Stats != null ? Subject.GetMissChanceIfOutlined(attacker, ranged) : 0;

        public override int MissChanceWithoutMagicalDarknessFrom(CharacterController attacker, bool ranged)
            => Subject != null && Subject.Stats != null ? Subject.GetMissChanceWithoutMagicalDarkness(attacker, ranged) : 0;

        public override float HitAfterMitigation(CharacterController attacker, int count, int sides, int bonus, ItemData weapon,
            bool isRangedAttack, NaturalAttackDefinition natural = null)
        {
            float raw = AttackValue.AverageOfDice(count, sides, bonus);
            if (attacker == null || Subject == null || Subject.Stats == null || !Subject.Stats.HasDamageMitigation)
                return raw;
            DamagePacket packet = attacker.BuildWeaponHitPacket(weapon, isRangedAttack, nonlethal: false,
                rawDamage: Mathf.RoundToInt(raw), sourceName: "estimate",
                naturalDamageTypes: weapon == null && natural != null ? natural.GetPhysicalDamageTypes() : DamageBypassTag.None);
            if (Subject.Stats.IsDamageNegatedByImmunity(packet))
                return 0f;
            int reduction = Subject.Stats.FlatMitigationAgainst(packet);
            return reduction <= 0 ? raw : AttackValue.ExpectedHitAfterReduction(count, sides, bonus, reduction);
        }

        public override int TouchAttackModifierOf(CharacterController self, int? bab)
            => self != null ? self.GetManeuverTouchAttackModifierAgainst(Subject, bab) : 0;

        public override int TouchArmorClassAgainst(CharacterController self)
            => Subject != null ? Subject.GetManeuverTouchArmorClassAgainst(self) : 0;

        public override float TouchNotConcealedChance(CharacterController self, bool ranged, bool targetHasAttacked = false)
        {
            if (self == null || Subject == null || Subject.Stats == null)
                return 1f;
            int concealment = targetHasAttacked ? Subject.GetConcealmentMissChanceAfterAttacking(self, ranged) : Subject.GetConcealmentMissChance(self, ranged);
            float notConcealed = 1f - MissChanceRoll.ExpectedMissShare(self, Subject, ranged, concealment, Subject.GetNonConcealmentMissChance(self, ranged));
            return notConcealed * (1f - Mathf.Clamp01(self.GetBlinkAttackerMissChance() / 100f));
        }

        public override int TripResistModifier => Subject != null ? Subject.GetTripOrOverrunDefenderCheckModifier() : 0;

        public override int TripCheckModifier => Subject != null ? Subject.GetTripAttackerCheckModifier() : 0;

        public override bool CanCounterTrip(CharacterController self)
            => Subject != null && self != null && Subject.CanCounterTrip(self, out _);

        public override int GrappleResistModifier => Subject != null ? Subject.GetGrappleCheckModifierToResistStart() : 0;

        public override bool GrappleHoldFailsBySize(CharacterController self) => self != null && self.GrappleHoldFailsBySize(Subject);

        public override bool TryDisarm(CharacterController self, EquipSlot? slot, int? bab,
            out CharacterController.DisarmCheckModifiers modifiers, ItemData attackerWeaponOverride = null)
        {
            modifiers = default(CharacterController.DisarmCheckModifiers);
            return self != null && self.TryGetDisarmCheckModifiersAgainst(Subject, slot, bab, out modifiers, attackerWeaponOverride);
        }

        public override bool TryCounterDisarm(CharacterController self, out CharacterController.DisarmCheckModifiers modifiers)
        {
            modifiers = default(CharacterController.DisarmCheckModifiers);
            return Subject != null && Subject.TryGetDisarmCheckModifiersAgainst(self, null, null, out modifiers);
        }

        public override bool TrySunder(CharacterController self, EquipSlot? slot, int? bab,
            out CharacterController.SunderCheckModifiers modifiers, ItemData attackerWeaponOverride = null, int naturalAttackIndex = -1)
        {
            modifiers = default(CharacterController.SunderCheckModifiers);
            return self != null && self.TryGetSunderCheckModifiersAgainst(Subject, slot, bab, out modifiers, attackerWeaponOverride, naturalAttackIndex);
        }

        public override List<CharacterController> ManeuverProvokers(CharacterController self, SpecialAttackType type,
            List<CharacterController> allCharacters)
            => ThreatSystem.GetManeuverAoOProvokers(self, Subject, type, allCharacters);

        public override List<CharacterController> GrappleEntryProvokers(CharacterController self, List<CharacterController> allCharacters)
        {
            if (allCharacters == null || self == null || Subject == null
                || !self.TryPlanGrappleEntry(Subject, out Vector2Int destination, out bool alreadyThere, out _) || alreadyThere)
                return new List<CharacterController>();
            return ThreatSystem.GetGrappleEntryMoveAoOProvokers(self, Subject, destination, allCharacters);
        }

        public override float AoOHitChance(CharacterController victim)
            => Subject != null && victim != null ? ThreatSystem.EstimateAoOHitChance(Subject, victim) : 0f;

        public override float ExpectedAoODamage(CharacterController victim)
            => Subject != null && victim != null ? ThreatSystem.EstimateExpectedAoODamage(Subject, victim) : 0f;

        public override bool RerollsConcealment(CharacterController target) => BlindFightRules.Helps(Subject, target);

        public override bool MeetsMagicalDarkness => Subject != null && SightRules.MeetsMagicalDarkness(Subject);

        public override List<CharacterController> SonicAttackSubjects(AuraAbilityDefinition mode, CharacterController aim,
            IList<CharacterController> all, GameManager gm)
            => AuraTriggerRules.Subjects(Subject, mode, aim, all, gm);
    }
}
