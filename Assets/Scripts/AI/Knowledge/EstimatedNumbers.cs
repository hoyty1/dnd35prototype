using System;
using System.Collections.Generic;
using DND35.AI.Valuation;
using DND35e.Identifiers;
using UnityEngine;

namespace DND35.AI.Knowledge
{
    /// <summary>
    /// The numbers a creature goes by for a stranger under fair information (batch 17 step 15b, docs/designs/fair_sight_batch17.md
    /// "What each side knows" and "Estimates"): what it sees, what it witnessed (CharacterController.Memory) and, for the rest, the
    /// guesses of <see cref="EstimateTable"/>. Given by <see cref="PerceivedKnowledgeProvider"/>. A hidden number of the subject is
    /// never read, not even to shade a guess: two foes that look alike and did alike get the same answers (FairTwinTests).
    /// <list type="bullet">
    /// <item>What shows (size, gear, a visible condition, a stance, what lies between two creatures) is read from the subject while the
    /// observer sees it. Of a foe out of sight it remembers the look (<see cref="SeenLook"/>), and of a foe it never saw nothing: a
    /// Medium creature with an unknown weapon.</item>
    /// <item>A defense, an immunity or a resistance counts once it was seen to work.</item>
    /// <item>Intelligence filters the armor class (DC8): an animal or a mindless creature does not weigh armor, and only a
    /// creature of Intelligence 8 or more holds the guess inside the bounds of the rolls it saw.</item>
    /// </list>
    /// The guesses that cost something are kept: the object lives for one decision (KnowledgeFrame).
    /// </summary>
    public sealed class EstimatedNumbers : SubjectNumbers
    {
        private static readonly SeenLook NeverSeen = new SeenLook();

        private readonly PerceivedKnowledgeProvider _provider;
        private readonly TrueNumbers _truth;
        private readonly SubjectMemory _memory;
        private readonly bool _seen;
        /// <summary>The look it has now, or had when it was last seen; null for a foe that was never seen.</summary>
        private readonly SeenLook _known;
        private readonly SeenLook _look;
        private int? _hitDice;
        private int? _fullHitPoints;
        private int? _armorClass;

        internal EstimatedNumbers(PerceivedKnowledgeProvider provider, CharacterController observer, CharacterController subject, bool seen, SeenLook look)
            : base(observer, subject)
        {
            _provider = provider;
            _truth = new TrueNumbers(observer, subject);
            _memory = observer.Memory.About(subject);
            _seen = seen;
            _known = look;
            _look = look ?? NeverSeen;
        }

        private WornArmor Armor => KnowledgeFacts.WornArmorOf(_look.Body);

        public override bool Humanoid => !KnowledgeFacts.TryCreatureTypeOf(_look.CreatureType, out CreatureTypeId type) || type == CreatureTypeId.Humanoid;

        private CognitionTier Tier => CognitionTiers.Of(Observer.Stats);

        /// <summary>The observer sees the subject, and it shows <paramref name="condition"/> or the observer knows its cause.</summary>
        private bool Shows(CombatConditionType condition) => _seen && ConditionVisibility.Knows(Observer, Subject, condition);

        /// <summary>It tried <paramref name="spell"/> on the subject and saw it fail: from then on it knows what stands in the way (R22).</summary>
        private bool LearnedByFailure(SpellData spell) => spell != null && _memory != null && _memory.TimesOwnSpellFailed(spell.SpellId) > 0;

        // ── The subject itself ──

        public override string Name => _known != null ? _truth.Name : "an unseen creature";

        /// <summary>The truth: the dead are out of the fight, for eyes (SightRules) and for the provider's roster alike, so this tells no more than those.</summary>
        public override bool Alive => _truth.Alive;

        private int FullHitPoints => _fullHitPoints ??= EstimateTable.FullHitPoints(HitDice, _memory != null ? _memory.DamageSeen : 0);

        /// <summary>Whole when it looks unhurt, whatever it was seen to take (healing shows); 0, -1 and -10 when it is visibly disabled, dying or dead.</summary>
        public override int CurrentHitPoints
        {
            get
            {
                if (!Alive)
                    return -10;
                if (_seen)
                    switch (KnowledgeFacts.VisibleStateOf(Subject))
                    {
                        case HPState.Dying: return -1;
                        case HPState.Disabled: return 0;
                    }
                bool hurt = _seen ? KnowledgeFacts.VisibleWoundsOf(Subject) != WoundBand.Unhurt : _memory != null && _memory.DamageSeen > 0;
                if (!hurt)
                    return FullHitPoints;
                return Mathf.Clamp(FullHitPoints - (_memory != null ? _memory.DamageSeen : 0), 1, Mathf.Max(1, FullHitPoints - 1));
            }
        }

        public override int HitPointsLost => Mathf.Max(0, FullHitPoints - CurrentHitPoints);

        public override int MaxHitPoints => FullHitPoints;

        public override bool LiesUnconscious => _seen && _truth.LiesUnconscious;

        public override bool OutOfFight => !Alive || (_seen && _truth.OutOfFight);

        /// <summary>
        /// One out of sight is taken to be turned while it was fleeing from a turning when it was last seen, whatever became of that, or
        /// while the observer's own turning holds it (what it did itself it knows, as in <see cref="ConditionVisibility.KnowsSpellOn"/>).
        /// </summary>
        public override bool HeldByTurning()
            => _seen ? _truth.HeldByTurning() : _look.Turned
                || (GameManager.Instance != null && GameManager.Instance.PeekCondition(Subject, CombatConditionType.Turned) is ConditionService.ActiveCondition own && own.Source == Observer);

        public override int HitDice => _hitDice ??= EstimateTable.HitDice(_provider.OwnSideHitDice(Observer), _look.Size);

        /// <summary>A level does not show either.</summary>
        public override int Level => HitDice;

        public override int StrengthModifier => EstimateTable.Strength(_look.Size);

        public override int DexterityModifier => EstimateTable.Dexterity;

        /// <summary>A lost score does not show, and nobody is told how much it took.</summary>
        public override int AbilityDrain => 0;

        public override int ArmorClass
        {
            get
            {
                if (_armorClass.HasValue)
                    return _armorClass.Value;
                bool weighsArmor = Tier > CognitionTier.Animal;
                int ac = EstimateTable.ArmorClass(_look.Size, weighsArmor && Armor != WornArmor.Unarmored ? _look.Body.ArmorBonus : 0,
                    weighsArmor ? ShieldThatShows() : 0, HitDice, Humanoid);
                if (Tier >= CognitionTier.Average && _memory != null)
                {
                    if (_memory.ArmorClassAtLeast.HasValue)
                        ac = Mathf.Max(ac, _memory.ArmorClassAtLeast.Value);
                    if (_memory.ArmorClassAtMost.HasValue)
                        ac = Mathf.Min(ac, _memory.ArmorClassAtMost.Value);
                }
                _armorClass = ac;
                return ac;
            }
        }

        /// <summary>Whether the rolls it saw bound the armor class it goes by (the decision trace says so).</summary>
        internal bool ArmorClassFromRolls => Tier >= CognitionTier.Average && _memory != null
            && (_memory.ArmorClassAtLeast.HasValue || _memory.ArmorClassAtMost.HasValue);

        public override int TouchArmorClass => EstimateTable.TouchArmorClass(_look.Size);

        private int ShieldThatShows()
            => Mathf.Max(KnowledgeFacts.IsShield(_look.LeftHand) ? _look.LeftHand.ShieldBonus : 0, KnowledgeFacts.IsShield(_look.RightHand) ? _look.RightHand.ShieldBonus : 0);

        public override int SpellResistance => _memory?.SpellResistanceAtLeast ?? 0;

        public override bool HasEvasion => _memory != null && (_memory.EvasionSeen || _memory.ImprovedEvasionSeen);

        public override bool HasImprovedEvasion => _memory != null && _memory.ImprovedEvasionSeen;

        /// <summary>
        /// The kinds that have the immunity show (MM p.307-317). Of any other creature it knows once its own spell at it was lost to that;
        /// one failure teaches it for every such spell, as a flame that does nothing does for fire. A save teaches nothing here.
        /// </summary>
        public override bool ImmuneToMindAffecting
            => LooksLike(CreatureTypeId.Undead) || LooksLike(CreatureTypeId.Construct) || LooksLike(CreatureTypeId.Ooze) || LooksLike(CreatureTypeId.Plant)
                || LooksLike(CreatureTypeId.Vermin) || (_memory != null && _memory.MindImmunitySeen && _truth.ImmuneToMindAffecting);

        /// <summary>That an elf cannot be put to sleep by magic (PHB p.15) is a trait of one race, which does not show (batch 17 step 20b's reading).</summary>
        public override bool ImmuneToSleep => ImmuneToMindAffecting;

        public override bool FightsAtRangeOnly => KnowledgeFacts.IsRangedWeapon(_look.MainWeapon) && !HoldsMelee;

        private bool HoldsMelee => KnowledgeFacts.IsMeleeWeapon(_look.RightHand) || KnowledgeFacts.IsMeleeWeapon(_look.LeftHand);

        public override bool Suffers(CombatConditionType condition) => Shows(condition);

        /// <summary>A slowed creature is seen to move and strike slowly (PHB p.280).</summary>
        public override int SlowAttackPenalty => _seen ? _truth.SlowAttackPenalty : 0;

        /// <summary>A charm has no sign: known to whoever cast it or saw it cast. That a ward holds it down shows in what the creature does (PHB p.266).</summary>
        public override bool ActsCharmed => Shows(CombatConditionType.Charmed) && _truth.ActsCharmed;

        // ── What it is ──

        private bool LooksLike(CreatureTypeId kind) => _known != null && KnowledgeFacts.TryCreatureTypeOf(_look.CreatureType, out CreatureTypeId type) && type == kind;

        /// <summary>
        /// Whether <paramref name="memory"/> holds a spell that makes its subject a spellcaster, and is <paramref name="like"/> the one asked
        /// for: not one from a scroll or a wand, nor a power of its kind.
        /// </summary>
        internal static bool SawCast(SubjectMemory memory, Predicate<SpellSeen> like = null)
        {
            for (int i = 0; memory != null && i < memory.SpellsSeen.Count; i++)
                if (IsItsOwn(memory.SpellsSeen[i]) && (like == null || like(memory.SpellsSeen[i])))
                    return true;
            return false;
        }

        private static bool IsItsOwn(SpellSeen spell)
            => spell.Source != CastSourceKind.Scroll && spell.Source != CastSourceKind.Wand && spell.Source != CastSourceKind.SpellLike;

        public override bool Spellcaster => SawCast(_memory);

        /// <summary>
        /// The class its spells speak of: a cleric's once one of them healed or is on no wizard's list, else a wizard's. Any other
        /// class has not been seen at work.
        /// </summary>
        public override bool HasClass(string className)
        {
            bool cleric = string.Equals(className, "Cleric", StringComparison.Ordinal);
            if (!cleric && !string.Equals(className, "Wizard", StringComparison.Ordinal))
                return false;
            return cleric ? SawCast(_memory, IsDivine) : Spellcaster && !SawCast(_memory, IsDivine);
        }

        private static bool IsDivine(SpellSeen seen)
            => seen.Healed || (SpellDatabase.GetSpell(seen.SpellId) is SpellData spell && spell.GetSpellLevelFor("Wizard") < 0);

        public override bool OfCreatureType(string creatureType) => _known != null && string.Equals(_look.CreatureType, creatureType, StringComparison.OrdinalIgnoreCase);

        // ── It as a caster ──

        /// <summary>What it cast before it may cast again; whether it has another in store does not show.</summary>
        public override List<SpellData> SpellsToExpect()
        {
            var spells = new List<SpellData>();
            for (int i = 0; _memory != null && i < _memory.SpellsSeen.Count; i++)
                if (IsItsOwn(_memory.SpellsSeen[i]) && SpellDatabase.GetSpell(_memory.SpellsSeen[i].SpellId) is SpellData spell && !spells.Contains(spell))
                    spells.Add(spell);
            return spells.Count > 0 ? spells : null;
        }

        /// <summary>Its Hit Dice, and at least what the highest spell it cast asks of a wizard or a cleric.</summary>
        public override int CasterLevel()
        {
            int level = Mathf.Max(1, HitDice);
            for (int i = 0; _memory != null && i < _memory.SpellsSeen.Count; i++)
                if (IsItsOwn(_memory.SpellsSeen[i]))
                    level = Mathf.Max(level, 2 * _memory.SpellsSeen[i].SpellLevel - 1);
            return level;
        }

        public override float WorthOfItsSpell(SpellData spell, List<CharacterController> all) => SpellValue.WorthToExpect(spell, CasterLevel());

        /// <summary>A weapon of fire, frost or lightning shows it (DMG p.224-225). A breath and a burning bite do not, nor are they learned
        /// when they are used: no memory keeps which energy a creature dealt (AI-131).</summary>
        public override List<KeyValuePair<DamageType, float>> EnergyAttacks()
        {
            var attacks = new List<KeyValuePair<DamageType, float>>();
            TrueNumbers.AddWeaponEnergy(attacks, _look.MainWeapon);
            return attacks;
        }

        /// <summary>The mindless kinds show (the Mindless fact); a mindless creature of another kind does not.</summary>
        public override bool WithoutMind => LooksLike(CreatureTypeId.Ooze) || LooksLike(CreatureTypeId.Vermin) || LooksLike(CreatureTypeId.Construct);

        public override bool AnimalMind => LooksLike(CreatureTypeId.Animal);

        /// <summary>
        /// Alignment does not show (the plan's table), so it goes by the signs: an undead is taken for evil, and so is a creature seen
        /// to cast an evil spell; one seen to cast a good spell is taken for good.
        /// </summary>
        public override bool SmittenBy(SmiteSource smite)
        {
            switch (smite)
            {
                case SmiteSource.PaladinSmiteEvil:
                case SmiteSource.TemplateSmiteEvil:
                    return LooksLike(CreatureTypeId.Undead) || SawCast(_memory, s => HasDescriptor(s, SpellDescriptor.Evil));
                case SmiteSource.TemplateSmiteGood:
                    return SawCast(_memory, s => HasDescriptor(s, SpellDescriptor.Good));
                default:
                    return false;
            }
        }

        private static bool HasDescriptor(SpellSeen seen, SpellDescriptor descriptor)
            => SpellDatabase.GetSpell(seen.SpellId) is SpellData spell && spell.HasDescriptor(descriptor);

        /// <summary>
        /// Of the immunities to poison, disease and a stunning blow it knows those that come with the kind (MM p.307-317). An ooze and an
        /// elemental are listed as immune to disease because CharacterStats.IsImmuneToDisease makes them so, against the MM (CRE-434):
        /// when that is mended they leave <see cref="ImmuneToDisease"/> and stay immune to poison here.
        /// </summary>
        public override bool ImmuneToPoison => ImmuneToDisease || LooksLike(CreatureTypeId.Plant);

        public override bool ImmuneToDisease
            => LooksLike(CreatureTypeId.Undead) || LooksLike(CreatureTypeId.Construct) || LooksLike(CreatureTypeId.Ooze) || LooksLike(CreatureTypeId.Elemental);

        public override bool ImmuneToStunningFist
            => LooksLike(CreatureTypeId.Undead) || LooksLike(CreatureTypeId.Construct) || LooksLike(CreatureTypeId.Ooze) || LooksLike(CreatureTypeId.Plant)
                || LooksLike(CreatureTypeId.Elemental) || LooksIncorporeal;

        private bool LooksIncorporeal => _seen ? Subject.IsIncorporeal : _look.IsOfKind("Incorporeal");

        // ── Its next round ──

        private bool OutOfAction => Shows(CombatConditionType.Paralyzed)
            || Shows(CombatConditionType.Petrified) || Shows(CombatConditionType.Helpless) || Shows(CombatConditionType.Stunned)
            || Shows(CombatConditionType.Asleep) || Shows(CombatConditionType.Cowering) || Shows(CombatConditionType.Fascinated)
            || Shows(CombatConditionType.Dazed) || Shows(CombatConditionType.HideousLaughter) || (_seen && KnowledgeFacts.VisibleStateOf(Subject) >= HPState.Unconscious);

        private bool HeldFast => OutOfAction || Shows(CombatConditionType.Grappled) || Shows(CombatConditionType.Pinned);

        /// <summary>The observer sees that it will not strike this round.</summary>
        internal bool VisiblyCannotAttack => OutOfAction || Shows(CombatConditionType.Nauseated) || Shows(CombatConditionType.Pinned);

        public override int MoveSquares
        {
            get
            {
                if (HeldFast)
                    return 0;
                int squares = EstimateTable.MoveSquares(_look.Size, Armor, Humanoid);
                return SlowAttackPenalty < 0 || Shows(CombatConditionType.Entangled) || Shows(CombatConditionType.Exhausted) || Shows(CombatConditionType.Blinded)
                    ? squares / 2 : squares;
            }
        }

        public override int CurrentMoveSquares => MoveSquares;

        public override bool ChargeConditionsMet
            => (HoldsMelee || _look.MainWeapon == null) && !HeldFast && !Shows(CombatConditionType.Prone) && !Shows(CombatConditionType.Entangled)
               && !Shows(CombatConditionType.Exhausted) && !Shows(CombatConditionType.Fatigued) && !Shows(CombatConditionType.Blinded);

        public override bool SingleActionOnly
            => SlowAttackPenalty < 0 || Shows(CombatConditionType.Staggered) || Shows(CombatConditionType.Nauseated)
               || (_seen && (KnowledgeFacts.VisibleStateOf(Subject) == HPState.Disabled || KnowledgeFacts.VisibleStateOf(Subject) == HPState.Staggered));

        public override bool AbleToAttack => Alive && !VisiblyCannotAttack;

        // ── It against a spell ──

        public override int? SaveBonusAgainst(string savingThrowType)
        {
            if (string.IsNullOrEmpty(savingThrowType))
                return null;
            if (savingThrowType.IndexOf("Fort", StringComparison.OrdinalIgnoreCase) >= 0) return EstimateTable.Save(SaveType.Fortitude, HitDice, Armor);
            if (savingThrowType.IndexOf("Ref", StringComparison.OrdinalIgnoreCase) >= 0) return EstimateTable.Save(SaveType.Reflex, HitDice, Armor);
            if (savingThrowType.IndexOf("Will", StringComparison.OrdinalIgnoreCase) >= 0) return EstimateTable.Save(SaveType.Will, HitDice, Armor);
            return null;
        }

        public override int EnergyResistance(DamageType type)
            => _memory == null ? 0 : _memory.ImmuneTo(type) ? -1 : _memory.ReductionSeenAgainst(type);

        public override int ListedResistance(DamageType type) => EnergyResistance(type);

        public override bool Withstood(SpellData spell) => LearnedByFailure(spell);

        // Of the spells on it, those the observer knows of: a Dispel Magic is not aimed at a ward that nobody noticed.

        public override int SpellEffectCount
        {
            get
            {
                int count = 0;
                List<ActiveSpellEffect> effects = EffectsInView;
                for (int i = 0; effects != null && i < effects.Count; i++)
                    if (effects[i]?.Spell != null && ConditionVisibility.KnowsOfSpellOn(Observer, Subject, effects[i].Spell.SpellId))
                        count++;
                return count;
            }
        }

        public override bool HasSpellEffect(string spellId) => _seen && ConditionVisibility.KnowsOfSpellOn(Observer, Subject, spellId);

        /// <summary>Whoever knows of the spell knows how long such a spell lasts.</summary>
        public override bool KeepsSpellEffect(string spellId) => HasSpellEffect(spellId) && _truth.KeepsSpellEffect(spellId);

        private List<ActiveSpellEffect> EffectsInView => _seen && Subject.StatusEffectManager != null ? Subject.StatusEffectManager.ActiveEffects : null;

        /// <summary>Whether a cure or an inflict spell heals or harms goes by the creature type (PHB p.215), which shows.</summary>
        public override bool HarmedBy(SpellData spell)
            => _known != null ? SpellDiceRules.HarmsType(spell, _look.CreatureType) : spell == null || spell.EffectType == SpellEffectType.Damage;

        public override bool HealedBy(SpellData spell) => _known != null && SpellDiceRules.HealsType(spell, _look.CreatureType);

        public override bool SwarmImmuneTo(SpellData spell) => LearnedByFailure(spell) && _truth.SwarmImmuneTo(spell);

        /// <summary>
        /// The tests of LanguageDependentRules, each as far as the observer knows it: its own silence, a deafness or a Silence whose
        /// cause it made or saw, and what its own words were seen to fail on. A save teaches nothing here: that foe understood.
        /// That a cause has ended is not hidden (as in ConditionVisibility.KnowsSpellOn).
        /// </summary>
        public override string LanguageProblem(SpellData spell, CharacterController caster)
        {
            if (!LanguageDependentRules.IsLanguageDependent(spell) || Subject == null || Subject.Stats == null || caster == Subject)
                return null;
            bool Failed(string reason) => _memory != null && _memory.OwnWordsFailed(spell.SpellId, reason);
            if (Failed(LanguageDependentRules.ReasonNoLanguage) && !LanguageDependentRules.HasLanguage(Subject.Stats))
                return LanguageDependentRules.ReasonNoLanguage;
            if (spell.SpellLikeTelepathic)
                return null;
            if (Shows(CombatConditionType.Deafened) || (Failed(LanguageDependentRules.ReasonDeafened) && Subject.HasConditionDirect(CombatConditionType.Deafened)))
                return LanguageDependentRules.ReasonDeafened;
            if (Subject.Stats.SilenceActive && (Failed(LanguageDependentRules.ReasonListenerSilenced) || (_seen && ConditionVisibility.KnowsSpellOn(Observer, Subject, SpellNames.SILENCE))))
                return LanguageDependentRules.ReasonListenerSilenced;
            return caster == Observer && Observer.Stats.SilenceActive ? LanguageDependentRules.ReasonSpeakerSilenced : null;
        }

        /// <summary>Its own side's doing, which its side knows of (DC10).</summary>
        public override bool SuggestedBySide(CharacterController caster) => _seen && _truth.SuggestedBySide(caster);

        /// <summary>Whether the charmer's side is fighting it: no secret of the subject.</summary>
        public override int CharmThreatBonus(CharacterController charmer) => _truth.CharmThreatBonus(charmer);

        public override float SizeStepHitChange(int sizeShift)
            => sizeShift != 0 && MainHitDice(out int count, out int sides, out _) ? TrueNumbers.StepHitChange(_look.Size, count, sides, sizeShift) : 0f;

        public override int ArmorClassGain(int armor, int shield, int deflection, int naturalEnhancement)
            => Mathf.Max(0, armor - (Armor != WornArmor.Unarmored ? _look.Body.ArmorBonus : 0)) + Mathf.Max(0, shield - ShieldThatShows())
               + Mathf.Max(0, deflection) + Mathf.Max(0, naturalEnhancement);

        // ── It against a gaze or an aura ──

        public override GazeStance GazeStance => _seen ? _truth.GazeStance : global::GazeStance.Normal;

        /// <summary>It looks (where both stand, its eyes open); that the gaze does nothing to it is known as <see cref="SeemsImmuneTo"/> has it.</summary>
        public override bool MeetsGaze(CharacterController gazer)
            => _seen && GazeRules.GazeOf(gazer) is AuraAbilityDefinition gaze && GazeRules.LookingTest(Subject, gazer, asItShows: true).Looking && !SeemsImmuneTo(gazer, gaze);

        public override bool IgnoresGaze(CharacterController gazer)
            => !_seen || Subject.GazeStance == global::GazeStance.Shut || Shows(CombatConditionType.Blinded) || OtherSenses.LacksSight(Subject)
               || SeemsImmuneTo(gazer, GazeRules.GazeOf(gazer));

        /// <summary>
        /// AuraEffectRules.Immunity and the own-kind test (GazeRules.Immunity) as far as the observer can tell: the kind shows and what comes
        /// with it; the Hit Dice are the guess; a ward counts once its casting was seen; and that an earlier use left it immune for the
        /// day is known to whoever saw it then, unless a save alone did it and the effect has no sign (R22: nobody is told who saved in an area).
        /// </summary>
        internal bool SeemsImmuneTo(CharacterController bearer, AuraAbilityDefinition aura)
        {
            if (aura == null)
                return false;
            if ((aura.OwnKindImmune && GazeRules.SameKind(bearer, Subject)) || (_known != null && AuraEffectRules.KindIsImmune(aura, _look.CreatureType))
                || (aura.IsMindAffecting && ImmuneToMindAffecting) || (aura.HdCap > 0 && HitDice >= aura.HdCap)
                || (aura.Effect == AuraEffectType.Death && HasSpellEffect(SpellNames.DEATH_WARD))
                || (aura.Effect == AuraEffectType.Paralyzed && HasSpellEffect(SpellNames.FREEDOM_OF_MOVEMENT))
                || (aura.IsSonic && (AuraEffectRules.IsSilenced(bearer) || HasSpellEffect(SpellNames.SILENCE)
                    || (aura.IsMindAffecting && Shows(CombatConditionType.Deafened)))))
                return true;
            bool shows = !(AuraEffectRules.ConditionFor(aura.Effect) is CombatConditionType condition) || ConditionVisibility.HasVisibleSign(condition);
            return (aura.ImmuneAfterAnySave || (aura.GrantsImmunityOnSave && shows)) && _memory != null && _memory.SawLeftImmune(bearer, aura.FullName);
        }

        /// <summary>
        /// By its kind, by what an earlier spell of the mind taught, by a freedom of movement it was seen to get, and where the entry says so by the energy
        /// that did nothing to it. A breath teaches nothing about its own effect: whoever is not held may have saved (R22).
        /// </summary>
        public override bool ImmuneToBreathEffect(BreathEffect effect, BreathWeaponDefinition mode, CharacterController breather, bool energyHarmedIt)
        {
            if (effect == null || effect.Kind == BreathEffectKind.None || Subject == breather || (_known != null && BreathEffectRules.KindIsImmune(effect, mode, _look.CreatureType)))
                return true;
            switch (effect.Kind)
            {
                case BreathEffectKind.Repel: return ImmuneToMindAffecting;
                case BreathEffectKind.AttackAcPenalty: return effect.SparedWhenEnergyHarmless && !energyHarmedIt;
                case BreathEffectKind.Slowed: return HasSpellEffect(SpellNames.FREEDOM_OF_MOVEMENT);
                case BreathEffectKind.Condition: return effect.Condition == CombatConditionType.Paralyzed && HasSpellEffect(SpellNames.FREEDOM_OF_MOVEMENT);
                default: return false;
            }
        }

        /// <summary>As for ordinary eyes, like every question of what a stranger sees (batch 17 step 20): its darkvision does not show.</summary>
        public override int GazeObscuredPercent(CharacterController gazer)
            => _seen && SightRules.HasLineOfSight(Subject, gazer) && !SightRules.IsHiddenByDarkness(Subject, gazer, ordinaryEyes: true) && !SightRules.IsHiddenByDarkness(gazer, Subject)
                ? SightRules.ObscuredPercent(Subject, gazer, out _, ordinaryEyes: true) : 100;

        public override bool HeldByAura(CharacterController bearer, AuraAbilityDefinition aura) => _seen && AuraEffectRules.HeldByOnRecord(Subject, bearer, aura);

        // ── It under a weapon attack ──

        /// <summary>
        /// What the eyes and hands of an attacker of its own side meet, or those of anybody else, whose senses it does not know; an unseen
        /// foe has total concealment (PHB p.152).
        /// </summary>
        public override int MissChanceFrom(CharacterController attacker, bool ranged) => _seen ? _truth.MissChanceFrom(KnownSenses(attacker), ranged) : 50;

        public override int MissChanceIfOutlinedFrom(CharacterController attacker, bool ranged) => _seen ? _truth.MissChanceIfOutlinedFrom(KnownSenses(attacker), ranged) : 0;

        public override int MissChanceWithoutMagicalDarknessFrom(CharacterController attacker, bool ranged)
            => _seen ? _truth.MissChanceWithoutMagicalDarknessFrom(KnownSenses(attacker), ranged) : 50;

        /// <summary>
        /// Null, for the rules anybody with ordinary eyes, in place of a stranger; also of one that the observer saw put under True Seeing
        /// or See Invisibility: the rules would answer with its darkvision and its blindsight as well, which do not show.
        /// </summary>
        private CharacterController KnownSenses(CharacterController attacker)
            => attacker != null && PerceivedKnowledgeProvider.OwnSide(Observer, attacker) ? attacker : null;

        public override float HitAfterMitigation(CharacterController attacker, int count, int sides, int bonus, ItemData weapon,
            bool isRangedAttack, NaturalAttackDefinition natural = null)
        {
            float raw = AttackValue.AverageOfDice(count, sides, bonus);
            if (attacker == null || _memory == null || !_memory.KnowsADefense)
                return raw;
            DamagePacket packet = PerceivedKnowledgeProvider.AsItShows(Observer, attacker, attacker.BuildWeaponHitPacket(weapon, isRangedAttack, nonlethal: false,
                rawDamage: Mathf.RoundToInt(raw), sourceName: "estimate",
                naturalDamageTypes: weapon == null && natural != null ? natural.GetPhysicalDamageTypes() : DamageBypassTag.None));
            if (_memory.ImmuneToWeapons && !packet.Types.Contains(DamageType.Fire))
                return 0f;
            int byType = 0;
            foreach (DamageType type in packet.Types)
            {
                if (_memory.ImmuneTo(type))
                    return 0f;
                byType = Mathf.Max(byType, _memory.ReductionSeenAgainst(type));
            }
            int reduction = byType + _memory.DamageReductionSeenAgainst(OutcomeRecorder.TagsOf(packet));
            return reduction <= 0 ? raw : AttackValue.ExpectedHitAfterReduction(count, sides, bonus, reduction);
        }

        /// <summary>Once an attack on it was seen to be lost to the Sanctuary that is on it.</summary>
        public override bool WardSaveAwaits(CharacterController attacker)
            => _memory != null && _memory.SawSanctuaryHold(WardSaveLedger.SanctuaryCasting(Subject)) && _truth.WardSaveAwaits(attacker);

        /// <summary>
        /// All but a creature without a body, and one of which the observer learned that such an attack does nothing to it: it lay on it
        /// for nothing or saw weapons fail, or it knows of the ward (PHB p.266). That the reason has ended is not hidden.
        /// </summary>
        public override bool HarmedBySwarm(CharacterController swarm)
            => !LooksIncorporeal && (!((_memory != null && (_memory.SwarmAttackFailed || _memory.ImmuneToWeapons)) || KnowsOfProtection()) || _truth.HarmedBySwarm(swarm));

        private bool KnowsOfProtection()
        {
            List<ActiveSpellEffect> effects = EffectsInView;
            return effects != null && effects.Exists(e => e != null && e.Spell != null && AlignmentProtectionRules.WardTypeOf(e) != AlignmentProtectionType.None
                && ConditionVisibility.KnowsSpellOn(Observer, Subject, e.Spell.SpellId));
        }

        // ── It under a maneuver of self ──

        /// <summary>A skill does not show.</summary>
        public override int FeintResistModifier => EstimateTable.BaseAttackBonus(HitDice);

        /// <summary>
        /// The attacker's own modifier; what the target adds to it (its kind, a helpless foe) shows. An unseen attacker counts on its +2 (PHB
        /// p.151) but against a foe that is visibly blind or has no eyes: that this one sees the invisible does not show.
        /// </summary>
        public override int TouchAttackModifierOf(CharacterController self, int? bab)
        {
            if (self == null)
                return 0;
            if (!_seen)
                return self.GetManeuverTouchAttackModifierAgainst(null, bab);
            bool eyeless = Shows(CombatConditionType.Blinded) || OtherSenses.LacksSight(Subject);
            return self.GetManeuverTouchAttackModifierAgainst(Subject, bab, eyeless ? default(UnseenAttacker) : UnseenAttacker.Capture(self, null));
        }

        public override int TouchArmorClassAgainst(CharacterController self) => TouchArmorClass + (Shows(CombatConditionType.Prone) ? CombatCalculationService.ProneACModifier(false) : 0);

        public override float TouchNotConcealedChance(CharacterController self, bool ranged, bool targetHasAttacked = false)
        {
            if (self == null || _seen)
                return _truth.TouchNotConcealedChance(self, ranged, targetHasAttacked);
            return 0.5f * (1f - Mathf.Clamp01(self.GetBlinkAttackerMissChance() / 100f));
        }

        private int StrengthAndSize => EstimateTable.Strength(_look.Size) + _look.Size.GetGrappleModifier();

        public override int TripResistModifier => StrengthAndSize + _look.StabilityBonus;

        public override int TripCheckModifier => StrengthAndSize;

        public override bool CanCounterTrip(CharacterController self) => self != null && !HeldFast;

        public override int GrappleResistModifier => EstimateTable.BaseAttackBonus(HitDice) + StrengthAndSize;

        /// <summary>That it holds on with one limb or its jaws alone, at -20 (MM p.310), shows.</summary>
        public override int GrappleModifier => GrappleResistModifier + (_seen ? Subject.GetImprovedGrabHoldGrappleCheckPenalty() : 0);

        public override bool InAGrapple => _seen && _truth.InAGrapple;

        public override bool HoldsDisarmableItem => _seen && _truth.HoldsDisarmableItem;

        public override bool WearsSunderableItem => _seen && _truth.WearsSunderableItem;

        /// <summary>Magic in a weapon or an armor does not show.</summary>
        public override int EnhancementOf(ItemData item) => 0;

        public override bool GrappleHoldFailsBySize(CharacterController self)
            => self != null && self.Stats != null && (int)_look.Size - (int)self.GetCurrentSizeCategory() >= 2;

        /// <summary>The held item shows; the strength of the hand that holds it is a guess.</summary>
        public override bool TryDisarm(CharacterController self, EquipSlot? slot, int? bab,
            out CharacterController.DisarmCheckModifiers modifiers, ItemData attackerWeaponOverride = null)
        {
            modifiers = default(CharacterController.DisarmCheckModifiers);
            if (!_seen || !_truth.TryDisarm(self, slot, bab, out modifiers, attackerWeaponOverride))
                return false;
            modifiers.DefenderBab = EstimateTable.BaseAttackBonus(HitDice);
            modifiers.DefenderStr = EstimateTable.Strength(_look.Size);
            modifiers.DefenderCondition = 0;
            modifiers.DefenderRacial = 0;
            modifiers.DefenderFlurry = 0;
            return true;
        }

        public override bool TryCounterDisarm(CharacterController self, out CharacterController.DisarmCheckModifiers modifiers)
        {
            modifiers = default(CharacterController.DisarmCheckModifiers);
            if (!_seen || !_truth.TryCounterDisarm(self, out modifiers))
                return false;
            modifiers.AttackerBab = EstimateTable.BaseAttackBonus(HitDice);
            modifiers.AttackerStr = EstimateTable.Strength(_look.Size);
            modifiers.AttackerCondition = 0;
            modifiers.AttackerImprovedDisarm = 0;
            modifiers.AttackerRacial = 0;
            modifiers.AttackerFlurry = 0;
            return true;
        }

        public override bool TrySunder(CharacterController self, EquipSlot? slot, int? bab,
            out CharacterController.SunderCheckModifiers modifiers, ItemData attackerWeaponOverride = null, int naturalAttackIndex = -1)
        {
            modifiers = default(CharacterController.SunderCheckModifiers);
            if (!_seen || !_truth.TrySunder(self, slot, bab, out modifiers, attackerWeaponOverride, naturalAttackIndex))
                return false;
            modifiers.DefenderBab = EstimateTable.BaseAttackBonus(HitDice);
            modifiers.DefenderStr = EstimateTable.Strength(_look.Size);
            modifiers.DefenderCondition = 0;
            modifiers.DefenderRacial = 0;
            modifiers.DefenderFlurry = 0;
            return true;
        }

        /// <summary>Of the creatures asked about, only those the observer sees: a threat it does not know of is not counted (the plan's geometry rule).</summary>
        public override List<CharacterController> ManeuverProvokers(CharacterController self, SpecialAttackType type, List<CharacterController> allCharacters)
            => _seen ? _truth.ManeuverProvokers(self, type, _provider.SeenOf(Observer, allCharacters)) : new List<CharacterController>();

        public override List<CharacterController> GrappleEntryProvokers(CharacterController self, List<CharacterController> allCharacters)
            => _seen ? _truth.GrappleEntryProvokers(self, _provider.SeenOf(Observer, allCharacters)) : new List<CharacterController>();

        // ── It as the attacker ──

        public override ItemData MainWeapon => _look.MainWeapon;

        public override int BaseAttackBonus => EstimateTable.BaseAttackBonus(HitDice);

        public override int MeleeAttackBonus => EstimateTable.AttackBonus(HitDice, _look.Size);

        public override int RangedAttackBonus => MeleeAttackBonus;

        public override int MeleeModifierAgainst(CharacterController target) => MeleeAttackBonus;

        /// <summary>The dice of the weapon in its hand at its size, else of its first natural attack, else of a fist; no bonus shows.</summary>
        public override bool MainHitDice(out int count, out int sides, out int bonus)
        {
            count = 1;
            sides = EstimateTable.UnseenWeaponSides;
            bonus = 0;
            if (_known == null)
                return true;
            ItemData weapon = _look.MainWeapon;
            if (weapon != null && weapon.IsWeapon)
            {
                weapon.GetScaledDamageDice(_look.Size, out count, out sides);
                if (count <= 0 || sides <= 0)
                {
                    count = 1;
                    sides = 4;
                }
                return true;
            }
            NaturalAttackDefinition natural = PrimaryNaturalAttack;
            if (natural != null)
                NaturalHitDice(natural, out count, out sides, out bonus);
            else if (!WeaponDamageScaler.TryScaleDamageDice(1, 3, SizeCategory.Medium, _look.Size, out count, out sides))
            {
                count = 1;
                sides = 3;
            }
            return true;
        }

        /// <summary>Claws, jaws and tails are part of the shape it showed.</summary>
        public override List<NaturalAttackDefinition> NaturalAttacks => _look.NaturalAttacks;

        public override List<NaturalAttackDefinition> NaturalAttacksBesideWeapon
            => _seen ? _truth.NaturalAttacksBesideWeapon : new List<NaturalAttackDefinition>();

        public override NaturalAttackDefinition PrimaryNaturalAttack => _look.PrimaryNaturalAttack;

        public override int NaturalAttackPenalty(NaturalAttackDefinition natural) => natural == null || natural.IsPrimary ? 0 : EstimateTable.SecondaryAttackPenalty;

        public override void NaturalHitDice(NaturalAttackDefinition natural, out int count, out int sides, out int bonus)
        {
            _look.NaturalHitDice(natural, out count, out sides);
            bonus = 0;
        }

        /// <summary>Its limbs and the weapon in its hand show how far it reaches.</summary>
        public override int MeleeReachSquares => CharacterController.MeleeReachSquares(_look.NaturalReachSquares, _look.MainWeapon);

        public override int ShotRangeSquares
        {
            get
            {
                ItemData weapon = _look.MainWeapon;
                return weapon != null && weapon.WeaponCat == WeaponCategory.Ranged && weapon.RangeIncrement > 0
                    ? RangeCalculator.GetMaxRangeSquares(weapon.RangeIncrement, weapon.IsThrown) : 0;
            }
        }

        public override float AoOHitChance(CharacterController victim)
            => victim != null && victim.Stats != null ? AttackValue.HitChance(MeleeAttackBonus, _provider.Numbers(Observer, victim).ArmorClass) : 0f;

        public override float ExpectedAoODamage(CharacterController victim)
            => victim != null && MainHitDice(out int count, out int sides, out int bonus) ? AoOHitChance(victim) * AttackValue.AverageOfDice(count, sides, bonus) : 0f;

        /// <summary>A feat does not show.</summary>
        public override bool RerollsConcealment(CharacterController target) => false;

        /// <summary>All but a devil, whose kind it is to see in it (MM p.51), and one known to be under True Seeing.</summary>
        public override bool MeetsMagicalDarkness
            => _seen && !SenseRules.Of(Subject).SeesInMagicalDarkness && !ConditionVisibility.KnowsOfSpellOn(Observer, Subject, SpellNames.TRUE_SEEING);

        public override List<CharacterController> SonicAttackSubjects(AuraAbilityDefinition mode, CharacterController aim, IList<CharacterController> all, GameManager gm)
            => _seen ? _provider.SonicSubjects(Observer, Subject, mode, aim, all, gm) : new List<CharacterController>();
    }
}
