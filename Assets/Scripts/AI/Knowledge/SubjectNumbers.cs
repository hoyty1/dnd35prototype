using System.Collections.Generic;
using DND35.AI.Valuation;
using UnityEngine;

namespace DND35.AI.Knowledge
{
    /// <summary>
    /// The numbers <see cref="Observer"/> goes by when it weighs <see cref="Subject"/>: hit points, armor class, saves,
    /// defenses, maneuver modifiers and what the subject deals as an attacker (batch 17 step 13,
    /// docs/designs/fair_sight_batch17.md "New types"). Given by <see cref="KnowledgeService.Numbers"/>:
    /// <see cref="TrueNumbers"/> under open information, <see cref="EstimatedNumbers"/> for a stranger under fair information and
    /// <see cref="OwnSideNumbers"/> for its own side. AI estimates only: no rule reads these, and asking writes nothing and rolls nothing. Each member is described at its
    /// caller's side, <see cref="TargetNumbers"/>, which most AI code goes through (the attacker's terms:
    /// <see cref="AttackValue"/> and TurnOptionValue, batch 17 step 13b). Never null, but <see cref="Subject"/> may
    /// be: every member then gives the value its description names for "without a creature".
    /// </summary>
    public abstract class SubjectNumbers
    {
        /// <summary>Whose knowledge this is; null for the truth (rules and tests; AI code names its deciding creature).</summary>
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
        public abstract int MaxHitPoints { get; }
        /// <summary>The share of its hit points it has left: above 1 with extra ones, below 0 when it is dying; 1 without a creature.</summary>
        public float HitPointFraction => MaxHitPoints > 0 ? (float)CurrentHitPoints / MaxHitPoints : 1f;
        public abstract bool LiesUnconscious { get; }
        /// <summary>Dead, down, petrified or asleep (CombatEndRules.IsOutOfFight); a missing creature is out.</summary>
        public abstract bool OutOfFight { get; }
        /// <summary>It is turned (GameManager.IsTurnedUndead). A method: the rule rebuilds the condition records, so only the choice to turn asks it.</summary>
        public abstract bool HeldByTurning();
        public abstract int HitDice { get; }
        public abstract int Level { get; }
        public abstract int ArmorClass { get; }
        public abstract int TouchArmorClass { get; }
        public abstract int StrengthModifier { get; }
        public abstract int DexterityModifier { get; }
        /// <summary>The points of Strength, Dexterity, Constitution, Wisdom and Charisma drained from it.</summary>
        public abstract int AbilityDrain { get; }
        public abstract int SpellResistance { get; }
        public abstract bool HasEvasion { get; }
        public abstract bool HasImprovedEvasion { get; }
        public abstract bool ImmuneToMindAffecting { get; }
        /// <summary>Immune to magic sleep (SpellUtilities.IsImmuneToSleepEffects); a missing creature is.</summary>
        public abstract bool ImmuneToSleep { get; }
        public abstract bool FightsAtRangeOnly { get; }
        public abstract bool Suffers(CombatConditionType condition);
        public abstract int SlowAttackPenalty { get; }
        public abstract bool ActsCharmed { get; }

        // What it is (batch 17 step 19).
        /// <summary>Of the creature type <paramref name="creatureType"/> ("Undead"), as it is written in the stat block.</summary>
        public abstract bool OfCreatureType(string creatureType);
        /// <summary>Of the humanoid type, or not known to be of another.</summary>
        public abstract bool Humanoid { get; }
        public abstract bool Spellcaster { get; }
        /// <summary>It has levels in the class <paramref name="className"/> ("Wizard").</summary>
        public abstract bool HasClass(string className);
        /// <summary>A creature that a feint cannot take in: mindless, or without an Intelligence score (PHB p.155).</summary>
        public abstract bool WithoutMind { get; }
        /// <summary>Intelligence 1 or 2.</summary>
        public abstract bool AnimalMind { get; }
        /// <summary>Whether <paramref name="smite"/> would work on it (SmiteRules.IsSmiteFoe).</summary>
        public abstract bool SmittenBy(SmiteSource smite);
        public abstract bool ImmuneToPoison { get; }
        public abstract bool ImmuneToDisease { get; }
        public abstract bool ImmuneToStunningFist { get; }

        // Its next round.
        public abstract int MoveSquares { get; }
        /// <summary>One move action's squares now, conditions counted: 0 while it grapples (GameManager.GetCurrentMoveRangeSquares); 0 without a fight.</summary>
        public abstract int CurrentMoveSquares { get; }
        public abstract bool ChargeConditionsMet { get; }
        public abstract bool SingleActionOnly { get; }
        /// <summary>It can strike or shoot this round (KnowledgeFacts.CanAttackThisRound).</summary>
        public abstract bool AbleToAttack { get; }

        // It against a spell.
        public abstract int? SaveBonusAgainst(string savingThrowType);
        public abstract int EnergyResistance(DamageType type);
        /// <summary>
        /// The same by the two lists of its stat block alone: -1 when DamageImmunities names <paramref name="type"/>, else its first
        /// resistance to it. What an aim and a target's score have always read; it misses an immunity that is only a flag (AI-130).
        /// </summary>
        public abstract int ListedResistance(DamageType type);
        /// <summary>The observer knows that it withstood this very spell of the observer's before (R22); under open information nobody counts that.</summary>
        public abstract bool Withstood(SpellData spell);
        public abstract bool HarmedBy(SpellData spell);
        public abstract bool HealedBy(SpellData spell);
        public abstract bool SwarmImmuneTo(SpellData spell);
        public abstract string LanguageProblem(SpellData spell, CharacterController caster);
        public abstract bool SuggestedBySide(CharacterController caster);
        public abstract int CharmThreatBonus(CharacterController charmer);
        public abstract float SizeStepHitChange(int sizeShift);
        public abstract int ArmorClassGain(int armor, int shield, int deflection, int naturalEnhancement);
        /// <summary>How many spell effects are on it (what a Dispel Magic could end).</summary>
        public abstract int SpellEffectCount { get; }
        public abstract bool HasSpellEffect(string spellId);
        /// <summary>It is under <paramref name="spellId"/>, and for longer than this round.</summary>
        public abstract bool KeepsSpellEffect(string spellId);

        // It as a caster (batch 17 step 20). Methods: a counterspell alone asks, and the lists are made anew.
        /// <summary>The spells it could cast now; null when it is no spellcaster or can cast none.</summary>
        public abstract List<SpellData> SpellsToExpect();
        /// <summary>Its caster level, at least 1.</summary>
        public abstract int CasterLevel();
        /// <summary>What <paramref name="spell"/> would be worth to it, in expected hit points (SpellValue).</summary>
        public abstract float WorthOfItsSpell(SpellData spell, List<CharacterController> all);
        /// <summary>The energy damage of its attacks, one entry for each: its breath, its natural attacks and its weapon; average dice.</summary>
        public abstract List<KeyValuePair<DamageType, float>> EnergyAttacks();

        // It against a gaze or an aura.
        public abstract GazeStance GazeStance { get; }
        public abstract bool MeetsGaze(CharacterController gazer);
        public abstract bool IgnoresGaze(CharacterController gazer);
        /// <summary>The subject is the looker.</summary>
        public abstract int GazeObscuredPercent(CharacterController gazer);
        public abstract bool HeldByAura(CharacterController bearer, AuraAbilityDefinition aura);

        /// <summary><paramref name="effect"/> of <paramref name="breather"/>'s breath <paramref name="mode"/> does nothing to it (BreathEffectRules.Immunity).</summary>
        public abstract bool ImmuneToBreathEffect(BreathEffect effect, BreathWeaponDefinition mode, CharacterController breather, bool energyHarmedIt);

        // It under a weapon attack.
        public abstract int MissChanceFrom(CharacterController attacker, bool ranged);
        public abstract int MissChanceIfOutlinedFrom(CharacterController attacker, bool ranged);
        public abstract int MissChanceWithoutMagicalDarknessFrom(CharacterController attacker, bool ranged);
        public abstract float HitAfterMitigation(CharacterController attacker, int count, int sides, int bonus, ItemData weapon,
            bool isRangedAttack, NaturalAttackDefinition natural = null);

        /// <summary>A Sanctuary on it asks <paramref name="attacker"/> for a save that is still to roll (WardSaveLedger.Predict).</summary>
        public abstract bool WardSaveAwaits(CharacterController attacker);
        public abstract bool HarmedBySwarm(CharacterController swarm);

        // It under a maneuver of self.
        /// <summary>What it adds to its roll against a feint: Sense Motive and its base attack bonus (PHB p.155).</summary>
        public abstract int FeintResistModifier { get; }
        public abstract int TouchAttackModifierOf(CharacterController self, int? bab);
        public abstract int TouchArmorClassAgainst(CharacterController self);
        public abstract float TouchNotConcealedChance(CharacterController self, bool ranged, bool targetHasAttacked = false);
        public abstract int TripResistModifier { get; }
        public abstract int TripCheckModifier { get; }
        public abstract bool CanCounterTrip(CharacterController self);
        public abstract int GrappleResistModifier { get; }
        /// <summary>Its grapple modifier (CharacterController.GetGrappleModifier), as an opponent in a grapple weighs it.</summary>
        public abstract int GrappleModifier { get; }
        /// <summary>It grapples somebody, so that a grapple started on it joins that one (GrappleEntryRules.IsJoin; PHB p.157).</summary>
        public abstract bool InAGrapple { get; }
        public abstract bool HoldsDisarmableItem { get; }
        public abstract bool WearsSunderableItem { get; }
        /// <summary>The enhancement bonus of its <paramref name="item"/>.</summary>
        public abstract int EnhancementOf(ItemData item);
        public abstract bool GrappleHoldFailsBySize(CharacterController self);
        public abstract bool TryDisarm(CharacterController self, EquipSlot? slot, int? bab,
            out CharacterController.DisarmCheckModifiers modifiers, ItemData attackerWeaponOverride = null);
        public abstract bool TryCounterDisarm(CharacterController self, out CharacterController.DisarmCheckModifiers modifiers);
        public abstract bool TrySunder(CharacterController self, EquipSlot? slot, int? bab,
            out CharacterController.SunderCheckModifiers modifiers, ItemData attackerWeaponOverride = null, int naturalAttackIndex = -1);
        public abstract List<CharacterController> ManeuverProvokers(CharacterController self, SpecialAttackType type,
            List<CharacterController> allCharacters);
        public abstract List<CharacterController> GrappleEntryProvokers(CharacterController self, List<CharacterController> allCharacters);

        // It as the attacker (AI-092): what AttackValue's and TurnOptionValue's estimates are made of.
        /// <summary>The weapon in its main hand; null without one.</summary>
        public abstract ItemData MainWeapon { get; }
        public abstract int BaseAttackBonus { get; }
        /// <summary>Its full melee attack estimate (CharacterStats.GetMeleeAttackBonus).</summary>
        public abstract int MeleeAttackBonus { get; }
        /// <summary>Its full ranged attack estimate (CharacterStats.GetRangedAttackBonus).</summary>
        public abstract int RangedAttackBonus { get; }
        /// <summary>Its melee attack modifier against <paramref name="target"/>, with the weapon's own bonuses or Weapon Focus in its primary natural attack.</summary>
        public abstract int MeleeModifierAgainst(CharacterController target);
        /// <summary>The dice and flat bonus of one hit of its main attack (AttackValue.MainHitDice); false without a creature.</summary>
        public abstract bool MainHitDice(out int count, out int sides, out int bonus);
        /// <summary>The natural attacks of its full attack; empty without any.</summary>
        public abstract List<NaturalAttackDefinition> NaturalAttacks { get; }
        /// <summary>The natural attacks it adds beside a manufactured melee weapon (MM p.311-312); empty without any.</summary>
        public abstract List<NaturalAttackDefinition> NaturalAttacksBesideWeapon { get; }
        public abstract NaturalAttackDefinition PrimaryNaturalAttack { get; }
        /// <summary>The attack penalty of <paramref name="natural"/> in a full attack (a secondary attack's, MM p.312).</summary>
        public abstract int NaturalAttackPenalty(NaturalAttackDefinition natural);
        /// <summary>The dice (size-scaled) and flat bonus of one hit with <paramref name="natural"/>.</summary>
        public abstract void NaturalHitDice(NaturalAttackDefinition natural, out int count, out int sides, out int bonus);
        public abstract int MeleeReachSquares { get; }
        /// <summary>How far the ranged weapon in its hand shoots now (maximum range); 0 without one, or when it cannot shoot.</summary>
        public abstract int ShotRangeSquares { get; }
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
    public class TrueNumbers : SubjectNumbers
    {
        public TrueNumbers(CharacterController observer, CharacterController subject) : base(observer, subject)
        {
        }

        public override string Name => Subject == null ? "" : Subject.Stats != null ? Subject.Stats.CharacterName : Subject.name;

        public override bool Alive => Subject != null && Subject.Stats != null && !Subject.Stats.IsDead;

        public override int CurrentHitPoints => Subject != null && Subject.Stats != null ? Subject.Stats.CurrentHP : 0;

        public override int HitPointsLost
            => Subject != null && Subject.Stats != null ? System.Math.Max(0, Subject.Stats.TotalMaxHP - Subject.Stats.CurrentHP) : 0;

        public override int MaxHitPoints => Subject != null && Subject.Stats != null ? Subject.Stats.TotalMaxHP : 0;

        public override bool LiesUnconscious => Subject != null && Subject.IsUnconscious;

        public override bool OutOfFight => CombatEndRules.IsOutOfFight(Subject);

        public override bool HeldByTurning() => GameManager.Instance != null && GameManager.Instance.IsTurnedUndead(Subject);

        public override int HitDice => Subject != null && Subject.Stats != null ? Subject.Stats.GetHitDice() : 0;

        public override int Level => Subject != null && Subject.Stats != null ? Subject.Stats.Level : 0;

        public override int ArmorClass => Subject != null && Subject.Stats != null ? Subject.Stats.ArmorClass : 0;

        public override int TouchArmorClass => Subject != null && Subject.Stats != null ? Subject.Stats.TouchArmorClass : 0;

        public override int StrengthModifier => Subject != null && Subject.Stats != null ? Subject.Stats.STRMod : 0;

        public override int DexterityModifier => Subject != null && Subject.Stats != null ? Subject.Stats.DEXMod : 0;

        public override int AbilityDrain => Subject == null || Subject.Stats == null ? 0
            : Subject.Stats.GetAbilityDrain(AbilityType.STR) + Subject.Stats.GetAbilityDrain(AbilityType.DEX) + Subject.Stats.GetAbilityDrain(AbilityType.CON)
              + Subject.Stats.GetAbilityDrain(AbilityType.WIS) + Subject.Stats.GetAbilityDrain(AbilityType.CHA);

        public override int SpellResistance => Subject != null && Subject.Stats != null ? Subject.Stats.SpellResistance : 0;

        public override bool HasEvasion => Subject != null && Subject.Stats != null && Subject.Stats.HasEvasion;

        public override bool HasImprovedEvasion => Subject != null && Subject.Stats != null && Subject.Stats.HasImprovedEvasion;

        public override bool ImmuneToMindAffecting => Subject != null && SpellUtilities.IsImmuneToMindAffecting(Subject);

        public override bool ImmuneToSleep => SpellUtilities.IsImmuneToSleepEffects(Subject);

        public override bool FightsAtRangeOnly => Subject != null && Subject.IsRangedOnlyCombatLoadout();

        public override bool Suffers(CombatConditionType condition)
            => Subject != null && Subject.Stats != null && Subject.HasCondition(condition);

        public override int SlowAttackPenalty => Subject != null && Subject.Stats != null ? Subject.Stats.SlowAttackPenalty : 0;

        public override bool ActsCharmed => CharmRules.HasUnsuppressedCharm(Subject);

        public override bool OfCreatureType(string creatureType)
            => Subject != null && Subject.Stats != null && string.Equals(Subject.Stats.CreatureType, creatureType, System.StringComparison.OrdinalIgnoreCase);

        public override bool Humanoid => TeamUtility.IsHumanoid(Subject);

        public override bool Spellcaster => Subject != null && Subject.Stats != null && Subject.Stats.IsSpellcaster;

        public override bool HasClass(string className) => Subject != null && Subject.Stats != null && Subject.Stats.HasClass(className);

        public override bool WithoutMind => Subject != null && Subject.Stats != null && (Subject.Stats.IsMindless || Subject.Stats.INT <= 0);

        public override bool AnimalMind => Subject != null && Subject.Stats != null && !WithoutMind && Subject.Stats.INT <= 2;

        public override bool SmittenBy(SmiteSource smite) => Subject != null && SmiteRules.IsSmiteFoe(smite, Subject.Stats);

        public override bool ImmuneToPoison => Subject != null && Subject.Stats != null && Subject.Stats.IsImmuneToPoison();

        public override bool ImmuneToDisease => Subject != null && Subject.Stats != null && Subject.Stats.IsImmuneToDisease();

        public override bool ImmuneToStunningFist => StunningFistRules.IsImmune(Subject, out _);

        public override int MoveSquares => Subject != null && Subject.Stats != null ? Subject.Stats.MoveRange : 0;

        public override int CurrentMoveSquares
            => GameManager.Instance != null ? GameManager.Instance.GetCurrentMoveRangeSquares(Subject) : 0;

        public override bool ChargeConditionsMet
            => Subject != null && Subject.Stats != null && Subject.HasMeleeWeaponEquipped()
               && !Subject.HasCondition(CombatConditionType.Prone) && !Subject.IsGrappling()
               && !Subject.Stats.IsFatiguedOrExhausted && !Subject.HasCondition(CombatConditionType.Entangled)
               && !SightRules.IsBlindOrInTheDark(Subject)
               && (Subject.Actions == null || !Subject.Actions.MoveActionOnly);

        public override bool SingleActionOnly => Subject != null && Subject.Actions != null && Subject.Actions.SingleActionOnly;

        public override bool AbleToAttack => KnowledgeFacts.CanAttackThisRound(Subject);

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

        public override int ListedResistance(DamageType type)
        {
            CharacterStats s = Subject != null ? Subject.Stats : null;
            if (s == null)
                return 0;
            if (s.DamageImmunities != null && s.DamageImmunities.Contains(type))
                return -1;
            DamageResistanceEntry entry = s.DamageResistances?.Find(e => e != null && e.Type == type && e.Amount > 0);
            return entry != null ? entry.Amount : 0;
        }

        public override bool Withstood(SpellData spell) => false;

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
            return MainHitDice(out int count, out int sides, out _) ? StepHitChange(Subject.Stats.CurrentSizeCategory, count, sides, sizeShift) : 0f;
        }

        /// <summary>What one size step up or down changes in the average of a hit of <paramref name="count"/>d<paramref name="sides"/>.</summary>
        internal static float StepHitChange(SizeCategory from, int count, int sides, int sizeShift)
        {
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

        public override int SpellEffectCount => Subject != null && Subject.StatusEffectManager != null ? Subject.StatusEffectManager.ActiveEffectCount : 0;

        public override bool HasSpellEffect(string spellId)
            => Subject != null && Subject.StatusEffectManager != null && Subject.StatusEffectManager.HasEffect(spellId);

        public override bool KeepsSpellEffect(string spellId)
        {
            if (!HasSpellEffect(spellId))
                return false;
            int remaining = Subject.StatusEffectManager.GetRemainingRounds(spellId);
            return remaining > 1 || remaining == -1;
        }

        public override List<SpellData> SpellsToExpect()
            => Spellcaster && Subject.Spellcasting != null && Subject.Spellcasting.CanCastSpells ? Subject.Spellcasting.GetCastablePreparedSpells() : null;

        public override int CasterLevel() => Subject != null && Subject.Stats != null ? System.Math.Max(1, Subject.Stats.GetCasterLevel()) : 1;

        public override float WorthOfItsSpell(SpellData spell, List<CharacterController> all) => SpellValue.Effect(spell, Subject, null, all, null, out _);

        public override List<KeyValuePair<DamageType, float>> EnergyAttacks()
        {
            var attacks = new List<KeyValuePair<DamageType, float>>();
            if (Subject == null || Subject.Stats == null)
                return attacks;
            BreathWeaponDefinition breath = Subject.GetBreathWeaponDefinition();
            if (breath != null)
                attacks.Add(new KeyValuePair<DamageType, float>(breath.DamageType, AverageOfDice(breath.DamageCount, breath.DamageDice) + breath.DamageBonus));
            foreach (NaturalAttackDefinition natural in Subject.Stats.GetValidNaturalAttacks())
                if (natural != null)
                    attacks.Add(new KeyValuePair<DamageType, float>(natural.BonusElementalDamageType,
                        AverageOfDice(natural.BonusElementalDamageCount, natural.BonusElementalDamageDice) * System.Math.Max(1, natural.Count)));
            AddWeaponEnergy(attacks, Subject.GetEquippedMainWeapon());
            return attacks;
        }

        /// <summary>The energy enchantments of <paramref name="weapon"/>.</summary>
        internal static void AddWeaponEnergy(List<KeyValuePair<DamageType, float>> attacks, ItemData weapon)
        {
            if (weapon == null || !weapon.IsWeapon || weapon.Enchantment == null || weapon.Enchantment.Abilities == null)
                return;
            for (int i = 0; i < weapon.Enchantment.Abilities.Count; i++)
            {
                EnchantmentStats stats = EnchantmentProperties.Get(weapon.Enchantment.Abilities[i]);
                if (stats != null)
                    attacks.Add(new KeyValuePair<DamageType, float>(stats.ExtraDamageType, AverageOfDice(stats.ExtraDamageDice, stats.ExtraDamageDieSides)));
            }
        }

        private static float AverageOfDice(int count, int sides) => count <= 0 || sides <= 0 ? 0f : count * (sides + 1) / 2f;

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

        public override bool ImmuneToBreathEffect(BreathEffect effect, BreathWeaponDefinition mode, CharacterController breather, bool energyHarmedIt)
            => BreathEffectRules.Immunity(effect, mode, breather, Subject, energyHarmedIt) != null;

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
            DamagePacket packet = AsKnown(attacker, attacker.BuildWeaponHitPacket(weapon, isRangedAttack, nonlethal: false,
                rawDamage: Mathf.RoundToInt(raw), sourceName: "estimate",
                naturalDamageTypes: weapon == null && natural != null ? natural.GetPhysicalDamageTypes() : DamageBypassTag.None));
            if (Subject.Stats.IsDamageNegatedByImmunity(packet))
                return 0f;
            int reduction = Subject.Stats.FlatMitigationAgainst(packet);
            return reduction <= 0 ? raw : AttackValue.ExpectedHitAfterReduction(count, sides, bonus, reduction);
        }

        public override bool WardSaveAwaits(CharacterController attacker) => WardSaveLedger.Predict(attacker, Subject).Risk == LegalityRisk.WardSaveUnrolled;

        public override bool HarmedBySwarm(CharacterController swarm) => SwarmRules.CanHarm(swarm, Subject);

        public override int FeintResistModifier
            => Subject != null && Subject.Stats != null ? Subject.Stats.GetSkillBonus("Sense Motive") + Subject.Stats.BaseAttackBonus : 0;

        /// <summary>What the observer knows of a hit of <paramref name="attacker"/>: all of it.</summary>
        protected virtual DamagePacket AsKnown(CharacterController attacker, DamagePacket packet) => packet;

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

        public override int GrappleModifier => Subject != null ? Subject.GetGrappleModifier() : 0;

        public override bool InAGrapple => GrappleEntryRules.IsJoin(Subject);

        public override bool HoldsDisarmableItem => Subject != null && Subject.HasDisarmableWeaponEquipped();

        public override bool WearsSunderableItem => Subject != null && Subject.HasSunderableItemEquipped();

        public override int EnhancementOf(ItemData item) => item != null ? item.EnhancementBonus : 0;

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

        public override ItemData MainWeapon => Subject != null ? Subject.GetEquippedMainWeapon() : null;

        public override int BaseAttackBonus => Subject != null && Subject.Stats != null ? Subject.Stats.BaseAttackBonus : 0;

        public override int MeleeAttackBonus => Subject != null && Subject.Stats != null ? Subject.Stats.GetMeleeAttackBonus() : 0;

        public override int RangedAttackBonus => Subject != null && Subject.Stats != null ? Subject.Stats.GetRangedAttackBonus() : 0;

        public override int MeleeModifierAgainst(CharacterController target)
        {
            if (Subject == null || Subject.Stats == null)
                return 0;
            ItemData weapon = Subject.GetEquippedMainWeapon();
            if (weapon != null && weapon.IsWeapon && weapon.WeaponCat == WeaponCategory.Melee)
                return Subject.BuildAttackBonus(target, weapon, false, null, false, 0, Subject.Stats.BaseAttackBonus, CharacterController.IsWeaponTwoHanded(weapon)).Total
                       + weapon.GetEnhancementAttackBonus() + weapon.MasterworkAttackBonus;
            // A natural fighter: plus Weapon Focus with its primary natural attack, as the roll adds it (CHR-008)
            NaturalAttackDefinition natural = weapon == null ? Subject.Stats.GetPrimaryNaturalAttack() : null;
            return Subject.Stats.GetMeleeAttackBonus() + (natural != null ? FeatManager.GetWeaponFocusBonus(Subject.Stats, natural.Name) : 0);
        }

        public override bool MainHitDice(out int count, out int sides, out int bonus)
        {
            count = 0;
            sides = 0;
            bonus = 0;
            if (Subject == null || Subject.Stats == null)
                return false;

            ItemData weapon = Subject.GetEquippedMainWeapon();
            if (weapon != null && weapon.IsWeapon)
            {
                Subject.GetScaledWeaponDamageDice(weapon, out count, out sides);
                if (count <= 0 || sides <= 0)
                {
                    count = 1;
                    sides = 4;
                }
                bonus = weapon.BonusDamage;
                if (weapon.WeaponCat == WeaponCategory.Melee || weapon.IsThrown)
                    bonus += Subject.Stats.STRMod;
                return true;
            }

            NaturalAttackDefinition natural = Subject.Stats.GetPrimaryNaturalAttack();
            if (natural != null)
            {
                NaturalHitDice(natural, out count, out sides, out bonus);
                return true;
            }

            var unarmed = Subject.GetUnarmedDamage();
            count = unarmed.damageCount;
            sides = unarmed.damageDice;
            bonus = unarmed.bonusDamage + Subject.Stats.STRMod;
            return true;
        }

        public override List<NaturalAttackDefinition> NaturalAttacks
            => Subject != null && Subject.Stats != null ? Subject.Stats.GetValidNaturalAttacks() : new List<NaturalAttackDefinition>();

        public override List<NaturalAttackDefinition> NaturalAttacksBesideWeapon
        {
            get
            {
                var beside = new List<NaturalAttackDefinition>();
                if (Subject == null || Subject.Stats == null)
                    return beside;
                List<int> indices = Subject.GetNaturalAttackIndicesBesideWeapon();
                for (int i = 0; i < indices.Count; i++)
                {
                    NaturalAttackDefinition a = Subject.GetNaturalAttackBesideWeapon(indices[i]);
                    if (a != null)
                        beside.Add(a);
                }
                return beside;
            }
        }

        public override NaturalAttackDefinition PrimaryNaturalAttack
            => Subject != null && Subject.Stats != null ? Subject.Stats.GetPrimaryNaturalAttack() : null;

        public override int NaturalAttackPenalty(NaturalAttackDefinition natural)
            => Subject != null && Subject.Stats != null ? Subject.Stats.GetNaturalAttackSequencePenalty(natural) : 0;

        public override void NaturalHitDice(NaturalAttackDefinition natural, out int count, out int sides, out int bonus)
        {
            count = 0;
            sides = 0;
            bonus = 0;
            if (Subject != null && Subject.Stats != null)
                AttackValue.NaturalHitDice(Subject.Stats, natural, out count, out sides, out bonus);
        }

        public override int MeleeReachSquares => Subject != null ? Subject.GetMeleeMaxAttackDistance() : 0;

        public override int ShotRangeSquares
        {
            get
            {
                ItemData weapon = MainWeapon;
                return weapon != null && weapon.WeaponCat == WeaponCategory.Ranged && weapon.RangeIncrement > 0
                       && AiAttackGuard.CheckWeapon(Subject, null).Ok
                    ? RangeCalculator.GetMaxRangeSquares(weapon.RangeIncrement, weapon.IsThrown)
                    : 0;
            }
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
