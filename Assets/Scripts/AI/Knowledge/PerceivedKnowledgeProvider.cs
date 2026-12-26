using System;
using System.Collections.Generic;
using DND35.AI.Valuation;
using DND35e.Identifiers;
using UnityEngine;

namespace DND35.AI.Knowledge
{
    /// <summary>
    /// What a creature knows of the others by its own senses and its memory of this fight: fair information (batch 17 step 15b,
    /// docs/designs/fair_sight_batch17.md "What Where answers" and "What each side knows, fact by fact"). It writes nothing, rolls
    /// nothing and reads no IsControllable.
    /// <list type="bullet">
    /// <item>A foe is on the roster while the observer sees it, has a square for it or has noticed it. Its own side is always there, and
    /// its numbers and facts are the true ones (DC10; <see cref="OwnSideNumbers"/>); an ally it does not see has no square.</item>
    /// <item>What it says of a foe never tells that the foe has left its square (R11). A foe that died or left play is not
    /// answered for any more, as in SquareAttackRules.</item>
    /// <item>With <c>trueNumbers</c> the squares are perceived and the facts and numbers of a creature it knows are true: the harness'
    /// <c>info=sight</c>, which tells the two halves apart.</item>
    /// </list>
    /// Chosen by GameSettings.information through <see cref="KnowledgeService.InformationSource"/>.
    /// </summary>
    public sealed class PerceivedKnowledgeProvider : IKnowledgeProvider
    {
        /// <summary>Fair information.</summary>
        public static readonly PerceivedKnowledgeProvider Fair = new PerceivedKnowledgeProvider(trueNumbers: false);
        /// <summary>Perceived squares with true facts and numbers; for the harness.</summary>
        public static readonly PerceivedKnowledgeProvider Sight = new PerceivedKnowledgeProvider(trueNumbers: true);

        private readonly bool _trueNumbers;
        private readonly OmniscientKnowledgeProvider _truth;

        /// <summary><paramref name="roster"/> gives the fight's creatures (null: the scene's), as for <see cref="OmniscientKnowledgeProvider"/>.</summary>
        public PerceivedKnowledgeProvider(bool trueNumbers, Func<List<CharacterController>> roster = null)
        {
            _trueNumbers = trueNumbers;
            _truth = new OmniscientKnowledgeProvider(roster);
        }

        // ── Who and where ──

        /// <summary>The creature itself or one of its allies. A neutral creature is a stranger.</summary>
        internal static bool OwnSide(CharacterController observer, CharacterController subject)
            => observer == subject || TeamUtility.IsAlly(observer, subject);

        public List<CharacterController> Roster(CharacterController observer)
        {
            List<CharacterController> all = _truth.Roster(observer);
            return observer == null ? all : all.FindAll(c => c != null && (OwnSide(observer, c) || Place(observer, c).Kind != LocationKind.None));
        }

        public Sighting Where(CharacterController observer, CharacterController subject)
        {
            if (subject == null || observer == null)
                return _truth.Where(observer, subject);
            int round = GameManager.Instance != null ? GameManager.Instance.CurrentRound : 0;
            if (observer == subject)
                return new Sighting(LocationKind.Seen, subject.GridPosition, subject.ElevationFeet, round, 0);
            SightLook look = SightRules.Look(observer, subject);
            if (look.Sees)
                return new Sighting(LocationKind.Seen, subject.GridPosition, subject.ElevationFeet, round, look.Concealment);
            if (subject.Stats == null || subject.Stats.IsDead || subject.IsRemovedFromPlay)
                return Sighting.None;
            // The trackers place foes only: an unseen ally has no square.
            LastKnownPositionTracker tracker = observer.GetComponent<LastKnownPositionTracker>();
            if (tracker == null)
                return Sighting.None;
            // Learned since its last turn began, by eye as well: the tracker's own pinpoints are those of other senses (and of allies).
            if (tracker.GetLastKnownPosition(subject) is Vector2Int square)
                return new Sighting(tracker.LearnedAt(subject) > tracker.TurnBeganAt ? LocationKind.Pinpointed : LocationKind.Remembered, square,
                    tracker.GetLastKnownElevation(subject) ?? 0, tracker.RoundLearned(subject), 50);
            return tracker.TryGetPresence(subject, out _) ? new Sighting(LocationKind.Presence, default, 0, round, 50) : Sighting.None;
        }

        /// <summary><see cref="Where"/>, through the open decision's kept answers when this is the provider in force.</summary>
        private Sighting Place(CharacterController observer, CharacterController subject)
            => ReferenceEquals(KnowledgeService.Provider, this) ? KnowledgeService.Where(observer, subject) : Where(observer, subject);

        public List<CharacterController> SeenOf(CharacterController observer, IList<CharacterController> list)
        {
            if (observer == null)
                return _truth.SeenOf(null, list);
            var seen = new List<CharacterController>();
            for (int i = 0; list != null && i < list.Count; i++)
                if (list[i] != null && Place(observer, list[i]).Kind == LocationKind.Seen)
                    seen.Add(list[i]);
            return seen;
        }

        /// <summary>The average Hit Dice of <paramref name="observer"/> and its living allies: what it takes a stranger to be.</summary>
        internal float OwnSideHitDice(CharacterController observer)
        {
            float sum = observer.Stats != null ? observer.Stats.GetHitDice() : 1;
            int count = 1;
            foreach (CharacterController c in _truth.Roster(observer))
                if (c != null && c != observer && c.Stats != null && !c.Stats.IsDead && TeamUtility.IsAlly(observer, c))
                {
                    sum += c.Stats.GetHitDice();
                    count++;
                }
            return sum / count;
        }

        // ── Facts and numbers ──

        public ITargetView GetView(CharacterController observer, CharacterController subject)
            => observer == null || subject == null || subject.Stats == null ? _truth.GetView(observer, subject) : new PerceivedView(this, observer, subject);

        public SubjectNumbers Numbers(CharacterController observer, CharacterController subject)
        {
            if (_trueNumbers || observer == null || subject == null || subject.Stats == null)
                return new TrueNumbers(observer, subject);
            if (OwnSide(observer, subject))
                return new OwnSideNumbers(this, observer, subject);
            bool seen = Place(observer, subject).Kind == LocationKind.Seen;
            return new EstimatedNumbers(this, observer, subject, seen, LookAt(observer, subject, seen));
        }

        /// <summary>What it looks like now, or looked like when <paramref name="observer"/> last saw it; null for a creature it never saw.</summary>
        private static SeenLook LookAt(CharacterController observer, CharacterController subject, bool seen)
        {
            if (seen)
                return SeenLook.Of(subject);
            LastKnownPositionTracker tracker = observer.GetComponent<LastKnownPositionTracker>();
            return tracker != null ? tracker.LookOf(subject) : null;
        }

        internal SubjectNumbers NumbersFor(CharacterController observer, CharacterController subject)
            => ReferenceEquals(KnowledgeService.Provider, this) ? KnowledgeService.Numbers(observer, subject) : Numbers(observer, subject);

        /// <summary>
        /// <paramref name="packet"/>, a hit of <paramref name="attacker"/>, as <paramref name="observer"/> knows it: of a stranger's
        /// weapon only the kind of blow shows, not that it counts as magic, aligned or of a special metal.
        /// </summary>
        internal static DamagePacket AsItShows(CharacterController observer, CharacterController attacker, DamagePacket packet)
        {
            if (!OwnSide(observer, attacker))
                packet.AttackTags &= DamageBypassTag.Bludgeoning | DamageBypassTag.Piercing | DamageBypassTag.Slashing | DamageBypassTag.Ranged;
            return packet;
        }

        /// <summary>
        /// AuraTriggerRules.Subjects as <paramref name="observer"/> knows it: whom the sonic attack <paramref name="mode"/> of
        /// <paramref name="user"/> would call on to save, among the creatures it sees. Of its own side it knows who is immune; of a
        /// stranger what shows, and what earlier uses showed it.
        /// </summary>
        internal List<CharacterController> SonicSubjects(CharacterController observer, CharacterController user, AuraAbilityDefinition mode, CharacterController aim,
            IList<CharacterController> all, GameManager gm)
            => AuraTriggerRules.CreaturesInArea(user, mode, aim, SeenOf(observer, all), gm).FindAll(c => OwnSide(observer, c)
                ? AuraEffectRules.ScopeRefusal(user, c, mode) == null && AuraEffectRules.Immunity(c, user, mode) == null
                : !IsSparedForAllToSee(user, c, mode));

        /// <summary>
        /// Whether anybody can tell that <paramref name="mode"/> does nothing to <paramref name="c"/>: no foe, of the user's own kind, not
        /// alive, or the user is silenced; or an earlier use left it immune for the day, which shows unless a save alone did it
        /// and the effect has no sign (R22: nobody is told who saved in an area).
        /// </summary>
        private static bool IsSparedForAllToSee(CharacterController user, CharacterController c, AuraAbilityDefinition mode)
        {
            if ((!mode.AffectsAllCreatures && !TeamUtility.IsEnemy(user, c)) || (mode.OwnKindImmune && GazeRules.SameKind(user, c))
                || (mode.LivingOnly && !SpellTargetingService.IsLivingCreature(c)) || (mode.IsSonic && AuraEffectRules.IsSilenced(user)))
                return true;
            bool shows = !(AuraEffectRules.ConditionFor(mode.Effect) is CombatConditionType condition) || ConditionVisibility.HasVisibleSign(condition);
            return (mode.ImmuneAfterAnySave || (mode.GrantsImmunityOnSave && shows)) && AIService.HasAuraSaveImmunity(c, user, mode.FullName);
        }

        /// <summary>
        /// For the decision trace: how <paramref name="observer"/> came by <paramref name="subject"/>'s square, and where its numbers
        /// come from ("square heard (round 2); numbers estimated").
        /// </summary>
        internal string Explain(CharacterController observer, CharacterController subject)
        {
            Sighting place = Place(observer, subject);
            string square;
            switch (place.Kind)
            {
                case LocationKind.Seen: square = "square seen"; break;
                case LocationKind.Presence: square = "noticed, no square"; break;
                case LocationKind.None: square = "not known"; break;
                default:
                    LastKnownPositionTracker tracker = observer.GetComponent<LastKnownPositionTracker>();
                    SquareSource how = tracker != null ? tracker.HowLearned(subject) : SquareSource.None;
                    square = (place.Kind == LocationKind.Remembered ? "square remembered, " : "square ")
                        + (how == SquareSource.Told ? "told" : how == SquareSource.Heard ? "heard" : "seen")
                        + " (round " + place.Round.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")";
                    break;
            }
            return square + "; numbers " + (!(NumbersFor(observer, subject) is EstimatedNumbers estimate) ? "true"
                : estimate.ArmorClassFromRolls ? "estimated, armor class within the rolls seen" : "estimated");
        }

        /// <summary>The facts of the plan's table. A fact it does not have is <see cref="FactValue.Unknown"/>.</summary>
        private sealed class PerceivedView : ITargetView
        {
            private readonly PerceivedKnowledgeProvider _provider;
            /// <summary>The truth, with only the creatures the observer sees around: for the facts it may know.</summary>
            private readonly ITargetView _open;
            private readonly bool _ownSide;
            private Sighting? _place;
            private SeenLook _look;
            private bool _lookTaken;

            public CharacterController Observer { get; }
            public CharacterController Subject { get; }

            public PerceivedView(PerceivedKnowledgeProvider provider, CharacterController observer, CharacterController subject)
            {
                _provider = provider;
                Observer = observer;
                Subject = subject;
                _ownSide = OwnSide(observer, subject);
                _open = new OmniscientKnowledgeProvider(() => provider.SeenOf(observer, provider._truth.Roster(observer))).GetView(observer, subject);
            }

            private Sighting Place => _place ??= _provider.Place(Observer, Subject);
            private bool Sees => Place.Kind == LocationKind.Seen;
            private bool Knows => _ownSide || Place.Kind != LocationKind.None;

            private SeenLook Look
            {
                get
                {
                    if (!_lookTaken)
                    {
                        _look = LookAt(Observer, Subject, Sees);
                        _lookTaken = true;
                    }
                    return _look;
                }
            }

            /// <summary>What it sees now is apparent; what it remembers of the look can be out of date.</summary>
            private KnowledgeLevel ByLook => Sees ? KnowledgeLevel.Apparent : KnowledgeLevel.Inferred;

            private CognitionTier Tier => CognitionTiers.Of(Observer.Stats);

            private static bool DependsOnPlace(FactKey key)
            {
                switch (key)
                {
                    case FactKey.Distance:
                    case FactKey.ThreatensObserver:
                    case FactKey.ThreatensAllyInNeed:
                    case FactKey.EngagedByAlly:
                    case FactKey.FoesNear:
                    case FactKey.FlankingNow:
                    case FactKey.CoverFromObserver:
                        return true;
                    default:
                        return false;
                }
            }

            public FactValue Get(FactKey key)
            {
                if (!Knows)
                    return FactValue.Unknown;
                if (DependsOnPlace(key))
                    return Sees ? _open.Get(key) : key == FactKey.Distance ? BelievedDistance() : FactValue.Unknown;
                if (key == FactKey.DamagedObserver)
                    return _open.Get(key);
                if (key == FactKey.ThreatPerRound)
                    return !Sees ? FactValue.Unknown : _ownSide || _provider._trueNumbers ? _open.Get(key) : ThreatGuess();
                return _ownSide || _provider._trueNumbers ? _open.Get(key) : GetOfFoe(key);
            }

            private FactValue GetOfFoe(FactKey key)
            {
                switch (key)
                {
                    // Its look.
                    case FactKey.Species:
                        return Look == null ? FactValue.Unknown : FactValue.Of(ByLook, Look.Race);
                    case FactKey.CreatureType:
                        return Look != null && KnowledgeFacts.TryCreatureTypeOf(Look.CreatureType, out CreatureTypeId type)
                            ? FactValue.Of(ByLook, (int)type, KnowledgeFacts.CreatureTypeName(type)) : FactValue.Unknown;
                    case FactKey.Size:
                        return Look == null ? FactValue.Unknown : FactValue.Of(ByLook, (int)Look.Size, Look.Size.ToString());
                    case FactKey.ArmorCategory:
                    {
                        if (Look == null || Tier <= CognitionTier.Animal)
                            return FactValue.Unknown;
                        WornArmor armor = KnowledgeFacts.WornArmorOf(Look.Body);
                        return FactValue.Of(ByLook, (int)armor, armor.ToString());
                    }
                    case FactKey.ShieldCarried:
                        return Tier <= CognitionTier.Animal ? FactValue.Unknown : Holds(KnowledgeFacts.IsShield);
                    case FactKey.WieldsMelee:
                        return Holds(KnowledgeFacts.IsMeleeWeapon);
                    case FactKey.WieldsRanged:
                        return Holds(KnowledgeFacts.IsRangedWeapon);
                    case FactKey.WieldsReach:
                        return Holds(KnowledgeFacts.IsReachWeapon);
                    // The mindless kinds (MM p.307, p.313, p.317) show; a mindless undead or animal does not.
                    case FactKey.Mindless:
                        return Look != null && KnowledgeFacts.TryCreatureTypeOf(Look.CreatureType, out CreatureTypeId kind)
                               && (kind == CreatureTypeId.Ooze || kind == CreatureTypeId.Vermin || kind == CreatureTypeId.Construct)
                            ? FactValue.Of(KnowledgeLevel.Inferred, true) : FactValue.Unknown;

                    // Its state, while it is seen.
                    case FactKey.WoundBand:
                    {
                        WoundBand band = KnowledgeFacts.VisibleWoundsOf(Subject);
                        return Sees ? FactValue.Of(KnowledgeLevel.Apparent, (int)band, band.ToString()) : FactValue.Unknown;
                    }
                    case FactKey.HpState:
                    {
                        HPState state = KnowledgeFacts.VisibleStateOf(Subject);
                        return Sees ? FactValue.Of(KnowledgeLevel.Apparent, (int)state, state.ToString()) : FactValue.Unknown;
                    }
                    case FactKey.Down:
                    case FactKey.Helpless:
                    case FactKey.Fleeing:
                        return Sees ? FactValue.Of(KnowledgeLevel.Apparent, _open.Get(key).Flag) : FactValue.Unknown;

                    // What it was seen to do.
                    case FactKey.Caster:
                        return SawCast(healing: false) ? FactValue.Of(KnowledgeLevel.Inferred, true) : FactValue.Unknown;
                    case FactKey.Healer:
                        return SawCast(healing: true) ? FactValue.Of(KnowledgeLevel.Inferred, true) : FactValue.Unknown;

                    // Guesses.
                    case FactKey.AcEstimate:
                        return Guess(n => n.ArmorClass);
                    case FactKey.TouchAcEstimate:
                        return Guess(n => n.TouchArmorClass);
                    case FactKey.HpCurrent:
                        return Guess(n => n.CurrentHitPoints);
                    case FactKey.HpMax:
                        return Guess(n => n.MaxHitPoints);
                    default:
                        return FactValue.Unknown; // Subtype and Condition hold several values: Has
                }
            }

            private FactValue Holds(Func<ItemData, bool> test)
                => Look == null ? FactValue.Unknown : FactValue.Of(ByLook, test(Look.RightHand) || test(Look.LeftHand));

            /// <summary>A scroll or a wand makes no spellcaster, nor does a power of its kind; any of them can heal.</summary>
            private bool SawCast(bool healing)
            {
                SubjectMemory memory = Observer.Memory.About(Subject);
                if (!healing)
                    return EstimatedNumbers.SawCast(memory);
                for (int i = 0; memory != null && i < memory.SpellsSeen.Count; i++)
                    if (memory.SpellsSeen[i].Healed)
                        return true;
                return false;
            }

            private FactValue Guess(Func<EstimatedNumbers, int> number)
                => _provider.NumbersFor(Observer, Subject) is EstimatedNumbers n ? FactValue.OfNumber(KnowledgeLevel.Inferred, number(n)) : FactValue.Unknown;

            private FactValue ThreatGuess()
            {
                if (!(_provider.NumbersFor(Observer, Subject) is EstimatedNumbers n) || Observer.Stats == null)
                    return FactValue.Unknown;
                return FactValue.OfAmount(KnowledgeLevel.Inferred, n.VisiblyCannotAttack ? 0f
                    : AttackValue.ExpectedRoundDamage(Subject, Observer.Stats.ArmorClass, observer: Observer));
            }

            /// <summary>From where the observer stands to the square it has for the subject, with the size it saw.</summary>
            private FactValue BelievedDistance()
            {
                if (!Place.HasSquare)
                    return FactValue.Unknown;
                SizeCategory size = Look != null ? Look.Size : SizeCategory.Medium;
                var there = new CreatureLineOfEffect.Space(Place.Square, size.GetSpaceWidthSquares(), Place.ElevationFeet, VerticalGeometry.SpaceHeightFeet(size));
                return FactValue.OfNumber(KnowledgeLevel.Inferred, CreatureLineOfEffect.Space.Of(Observer).DistanceSquaresTo(there));
            }

            public bool Has(FactKey key, string value)
            {
                if (!Knows || string.IsNullOrWhiteSpace(value))
                    return false;
                if (_ownSide || _provider._trueNumbers)
                    return DependsOnPlace(key) || key == FactKey.ThreatPerRound ? Matches(Get(key), value) : _open.Has(key, value);
                switch (key)
                {
                    case FactKey.Subtype:
                        return Look != null && Look.IsOfKind(value);
                    case FactKey.Condition:
                        return Sees && ConditionVisibility.Knows(Observer, Subject, value.Trim());
                    case FactKey.CreatureType:
                        return KnowledgeFacts.TryCreatureTypeOf(value.Trim(), out CreatureTypeId want) && Get(key) is FactValue have && have.IsKnown && have.Number == (int)want;
                    default:
                        return Matches(Get(key), value);
                }
            }

            private static bool Matches(FactValue fact, string value)
                => fact.IsKnown && fact.Text != null && string.Equals(fact.Text.Trim(), value.Trim(), StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// The numbers of the observer itself and of its allies under fair information (DC10): the true ones, but where a question
    /// takes in a stranger as well, that stranger is what the observer knows of it.
    /// </summary>
    public sealed class OwnSideNumbers : TrueNumbers
    {
        private readonly PerceivedKnowledgeProvider _provider;

        internal OwnSideNumbers(PerceivedKnowledgeProvider provider, CharacterController observer, CharacterController subject) : base(observer, subject)
        {
            _provider = provider;
        }

        private bool IsStranger(CharacterController c) => c != null && c.Stats != null && !PerceivedKnowledgeProvider.OwnSide(Observer, c);

        protected override DamagePacket AsKnown(CharacterController attacker, DamagePacket packet) => PerceivedKnowledgeProvider.AsItShows(Observer, attacker, packet);

        public override float AoOHitChance(CharacterController victim)
            => IsStranger(victim) ? AttackValue.HitChance(MeleeAttackBonus, _provider.NumbersFor(Observer, victim).ArmorClass) : base.AoOHitChance(victim);

        public override float ExpectedAoODamage(CharacterController victim)
            => !IsStranger(victim) ? base.ExpectedAoODamage(victim)
                : MainHitDice(out int count, out int sides, out int bonus) ? AoOHitChance(victim) * AttackValue.AverageOfDice(count, sides, bonus) : 0f;

        /// <summary>Against a stranger out of sight, nothing that its place or its kind adds.</summary>
        public override int MeleeModifierAgainst(CharacterController target)
            => base.MeleeModifierAgainst(IsStranger(target) && !KnownPlace.IsSeen(Observer, target) ? null : target);

        // The cover of its own side against a stranger (batch 17 step 20). What the stranger's senses are is not known: it is taken to have
        // ordinary eyes (GetMissChance without an attacker), unless it is seen to be blind (PHB p.152).

        public override int MissChanceFrom(CharacterController attacker, bool ranged)
            => IsStranger(attacker) ? Against(attacker, base.MissChanceFrom(null, ranged)) : base.MissChanceFrom(attacker, ranged);

        public override int MissChanceIfOutlinedFrom(CharacterController attacker, bool ranged)
            => IsStranger(attacker) ? Against(attacker, base.MissChanceIfOutlinedFrom(null, ranged)) : base.MissChanceIfOutlinedFrom(attacker, ranged);

        public override int MissChanceWithoutMagicalDarknessFrom(CharacterController attacker, bool ranged)
            => IsStranger(attacker) ? Against(attacker, base.MissChanceWithoutMagicalDarknessFrom(null, ranged)) : base.MissChanceWithoutMagicalDarknessFrom(attacker, ranged);

        /// <summary>A touch or a disarm by the stranger; that it blinks shows, a feat for blind fighting does not.</summary>
        public override float TouchNotConcealedChance(CharacterController self, bool ranged, bool targetHasAttacked = false)
        {
            if (!IsStranger(self) || Subject == null || Subject.Stats == null)
                return base.TouchNotConcealedChance(self, ranged, targetHasAttacked);
            int concealment = targetHasAttacked ? Subject.GetConcealmentMissChanceAfterAttacking(null, ranged) : Subject.GetConcealmentMissChance(null, ranged);
            float miss = MissChanceRoll.ExpectedMissShare(null, Subject, ranged, Against(self, concealment), Subject.GetNonConcealmentMissChance(null, ranged));
            return (1f - miss) * (_provider.NumbersFor(Observer, self).HasSpellEffect(SpellNames.BLINK) ? 1f - Mathf.Clamp01(self.GetBlinkAttackerMissChance() / 100f) : 1f);
        }

        private int Against(CharacterController stranger, int missChance)
            => _provider.NumbersFor(Observer, stranger).Suffers(CombatConditionType.Blinded)
                ? Mathf.Max(missChance, CombatCalculationService.TotalConcealmentMissChance) : missChance;

        public override bool HeldByAura(CharacterController bearer, AuraAbilityDefinition aura) => AuraEffectRules.HeldByOnRecord(Subject, bearer, aura);

        public override List<CharacterController> SonicAttackSubjects(AuraAbilityDefinition mode, CharacterController aim, IList<CharacterController> all, GameManager gm)
            => _provider.SonicSubjects(Observer, Subject, mode, aim, all, gm);
    }
}
