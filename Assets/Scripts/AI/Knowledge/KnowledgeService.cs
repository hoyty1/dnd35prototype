using System;
using System.Collections.Generic;
using UnityEngine;

namespace DND35.AI.Knowledge
{
    /// <summary>What <see cref="ITargetView.Observer"/> knows about <see cref="ITargetView.Subject"/>, one fact at a time.</summary>
    public interface ITargetView
    {
        CharacterController Observer { get; }
        CharacterController Subject { get; }

        /// <summary>A single-valued fact (every key but Subtype and Condition); <see cref="FactValue.Unknown"/> when not known.</summary>
        FactValue Get(FactKey key);

        /// <summary>
        /// True when the fact <paramref name="key"/> is known to have the value <paramref name="value"/>, matched whole and
        /// case-insensitively (a multi-valued key holds it among its values). Never a substring match (AI-078).
        /// </summary>
        bool Has(FactKey key, string value);
    }

    /// <summary>How well an observer places a creature, from the worst to the best (batch 17 step 13; so the kinds compare with &lt; and &gt;).</summary>
    public enum LocationKind
    {
        /// <summary>It does not know of the creature, or knows it as an ally with no idea where it is.</summary>
        None,
        /// <summary>It noticed the creature but has no square for it.</summary>
        Presence,
        /// <summary>A square learned before its last turn.</summary>
        Remembered,
        /// <summary>A square learned since its last turn began.</summary>
        Pinpointed,
        /// <summary>It sees the creature: the true square.</summary>
        Seen
    }

    /// <summary>
    /// Where an observer has a creature (<see cref="IKnowledgeProvider.Where"/>; batch 17 step 13). The square and the
    /// elevation mean something only when <see cref="HasSquare"/>.
    /// </summary>
    public readonly struct Sighting
    {
        public readonly LocationKind Kind;
        /// <summary>The creature's anchor square, as the observer has it.</summary>
        public readonly Vector2Int Square;
        public readonly int ElevationFeet;
        /// <summary>The round the observer learned it (GameManager.CurrentRound); 0 outside a fight and in the surprise round.</summary>
        public readonly int Round;
        /// <summary>What conceals the creature from the observer's eyes, in percent (<see cref="SightLook.Concealment"/>); 0 without an observer.</summary>
        public readonly int Concealment;

        public Sighting(LocationKind kind, Vector2Int square, int elevationFeet, int round, int concealment)
        {
            Kind = kind;
            Square = square;
            ElevationFeet = elevationFeet;
            Round = round;
            Concealment = concealment;
        }

        public bool HasSquare => Kind >= LocationKind.Remembered;

        public static readonly Sighting None = default;

        public override string ToString() => HasSquare ? $"{Kind} {Square} at {ElevationFeet} ft. (round {Round}, {Concealment}%)" : Kind.ToString();
    }

    /// <summary>
    /// What an observer knows of the creatures of the fight. Asking writes nothing, rolls nothing and reads no
    /// IsControllable (docs/designs/fair_sight_batch17.md, "The one knowledge rule" and "Parity rule"). Without an observer
    /// every answer is the truth: that is for rules and tests, never for a creature's choice.
    /// </summary>
    public interface IKnowledgeProvider
    {
        ITargetView GetView(CharacterController observer, CharacterController subject);

        /// <summary>The creatures <paramref name="observer"/> knows to be in the fight, itself included, always in the same order: ties go to the first best. The caller's own list.</summary>
        List<CharacterController> Roster(CharacterController observer);

        /// <summary>Where <paramref name="observer"/> has <paramref name="subject"/>; <see cref="Sighting.None"/> without a subject.</summary>
        Sighting Where(CharacterController observer, CharacterController subject);

        /// <summary>
        /// Of <paramref name="list"/>, the creatures <paramref name="observer"/> sees, itself included, in the same order; never null. It may be
        /// <paramref name="list"/> itself.
        /// </summary>
        List<CharacterController> SeenOf(CharacterController observer, IList<CharacterController> list);

        /// <summary>The numbers <paramref name="observer"/> goes by for <paramref name="subject"/>; never null, also without a subject.</summary>
        SubjectNumbers Numbers(CharacterController observer, CharacterController subject);
    }

    /// <summary>
    /// The AI's knowledge source (batch 13 step 7). An AI choice asks <see cref="Provider"/> about other creatures: a view of
    /// their facts, who is there, where, and their numbers (the last three since batch 17 step 13; the code moves over in
    /// steps 13b to 21). The setting chooses who answers (GameSettings.information, batch 17 step 15b):
    /// <see cref="OmniscientKnowledgeProvider"/> under open information, the default, or
    /// <see cref="PerceivedKnowledgeProvider"/>, what the observer perceives and remembers (docs/systems/AI.md). While a decision is open (<see cref="AiDecision"/>, batch 17 step 15) each
    /// answer is worked out once and kept until it closes.
    /// </summary>
    public static class KnowledgeService
    {
        private static IKnowledgeProvider _override;

        /// <summary>
        /// Reads the setting for <see cref="Provider"/>. AIService.Initialize sets it and Cleanup removes it, as AiBlend.SettingsDifficulty;
        /// without one the information is open (edit mode, a test without a game).
        /// </summary>
        public static Func<InformationMode> InformationSource { get; set; }

        /// <summary>
        /// The provider in force: a test's own, else the setting's. Assigning null, or what the setting gives anyway, leaves it to the
        /// setting again, so a test that puts back what it found pins nothing.
        /// </summary>
        public static IKnowledgeProvider Provider
        {
            get => _override ?? For(InformationSource != null ? InformationSource() : InformationMode.Open);
            set
            {
                _override = null;
                if (!ReferenceEquals(value, Provider))
                    _override = value;
            }
        }

        /// <summary>Whether everybody's place is the true one to every creature, so that <see cref="KnownPlace"/> and <see cref="KnownSpaces"/>, its readers, need not look.</summary>
        internal static bool ShowsTruePlaces => Provider is OmniscientKnowledgeProvider;

        /// <summary>The provider of one kind of information.</summary>
        public static IKnowledgeProvider For(InformationMode mode)
        {
            switch (mode)
            {
                case InformationMode.Fair: return PerceivedKnowledgeProvider.Fair;
                case InformationMode.Sight: return PerceivedKnowledgeProvider.Sight;
                default: return OmniscientKnowledgeProvider.Instance;
            }
        }

        /// <summary>The current provider's view, or null when either creature is missing.</summary>
        public static ITargetView ViewOf(CharacterController observer, CharacterController subject)
        {
            if (TruthProbe.On && observer == null) TruthProbe.AskedByNobody(subject);
            if (subject == null)
                return null;
            KnowledgeFrame frame = AiDecision.Frame;
            return frame != null ? frame.View(observer, subject) : Provider.GetView(observer, subject);
        }

        /// <summary>The creatures <paramref name="observer"/> knows to be in the fight (<see cref="IKnowledgeProvider.Roster"/>): what an AI choice picks from. A rule asks for the fight's creatures instead.</summary>
        public static List<CharacterController> KnownTo(CharacterController observer)
        {
            KnowledgeFrame frame = AiDecision.Frame;
            return frame != null ? frame.Roster(observer) : Provider.Roster(observer);
        }

        /// <summary>
        /// Of <see cref="KnownTo"/>, only the creatures <paramref name="observer"/> sees, in the same order: what an AI
        /// estimate may hand to a reach, flanking or threat function, because those read live positions (the plan's
        /// "geometry rule").
        /// </summary>
        public static List<CharacterController> RulesRoster(CharacterController observer)
        {
            KnowledgeFrame frame = AiDecision.Frame;
            return frame != null ? frame.Seen(observer) : Provider.SeenOf(observer, Provider.Roster(observer));
        }

        /// <summary>
        /// Of <paramref name="list"/>, the creatures <paramref name="observer"/> sees: <see cref="RulesRoster"/> for a method that is handed its
        /// creatures. The list may be <paramref name="list"/> itself, so do not change it.
        /// </summary>
        public static List<CharacterController> SeenOf(CharacterController observer, IList<CharacterController> list) => Provider.SeenOf(observer, list);

        /// <summary>
        /// Where <paramref name="observer"/> has <paramref name="subject"/> (<see cref="IKnowledgeProvider.Where"/>). It
        /// replaces reads of the true position only: a read that respects sight already (SquareAttackRules.NoticedSquareOf and its kin,
        /// SightRules.Look, LastKnownPositionTracker) keeps its own code, or open information would start to find invisible
        /// creatures. TargetNumbers.BelievedSquareOf asks this under fair information, so it is for choices only, never for a rule.
        /// </summary>
        public static Sighting Where(CharacterController observer, CharacterController subject)
        {
            if (TruthProbe.On && observer == null) TruthProbe.AskedByNobody(subject);
            KnowledgeFrame frame = AiDecision.Frame;
            return frame != null ? frame.Where(observer, subject) : Provider.Where(observer, subject);
        }

        /// <summary>
        /// For the decision trace: adds to <paramref name="lines"/> where <paramref name="observer"/> has each foe it knows, from what, and
        /// what its numbers rest on, unless the line is there already. Nothing under open information, where all of it is the truth.
        /// </summary>
        public static void NoteSources(CharacterController observer, List<string> lines)
        {
            if (!(Provider is PerceivedKnowledgeProvider perceived) || observer == null)
                return;
            foreach (CharacterController foe in KnownTo(observer))
            {
                if (PerceivedKnowledgeProvider.OwnSide(observer, foe))
                    continue;
                string line = (foe.Stats != null ? foe.Stats.CharacterName : foe.name) + ": " + perceived.Explain(observer, foe);
                if (!lines.Contains(line))
                    lines.Add(line);
            }
        }

        /// <summary>
        /// Whether <paramref name="actor"/> may aim an action at <paramref name="target"/> by what it knows (the plan's "Nets", 4): not at a foe it
        /// has neither seen nor noticed. Always true under open information. For the harness' check; no legality test asks it.
        /// </summary>
        public static bool HasCauseToAimAt(CharacterController actor, CharacterController target)
            => actor == null || target == null || ReferenceEquals(Provider, OmniscientKnowledgeProvider.Instance) || !TeamUtility.IsEnemy(actor, target)
               || Where(actor, target).Kind != LocationKind.None;

        /// <summary>The numbers <paramref name="observer"/> goes by for <paramref name="subject"/> (<see cref="IKnowledgeProvider.Numbers"/>).</summary>
        public static SubjectNumbers Numbers(CharacterController observer, CharacterController subject)
        {
            if (TruthProbe.On && observer == null) TruthProbe.AskedByNobody(subject);
            KnowledgeFrame frame = AiDecision.Frame;
            return frame != null ? frame.Numbers(observer, subject) : Provider.Numbers(observer, subject);
        }
    }

    /// <summary>
    /// The truth about every creature, at <see cref="KnowledgeLevel.Confirmed"/>: open information. Everybody is known, seen and in its true square, invisible or not. Facts are
    /// computed when asked, from the subject's live state (stats, hands, armor slot, conditions) and, for the relational
    /// facts of batch 14 step 2 (Distance to ThreatPerRound), the observer's state and the fight's creatures, so a view
    /// never goes stale and asking for one fact costs nothing for the others. A view reads the fight's creatures once
    /// (on its first relational fact) and keeps that list: take a view per decision and never keep one across turns.
    /// </summary>
    public sealed class OmniscientKnowledgeProvider : IKnowledgeProvider
    {
        public static readonly OmniscientKnowledgeProvider Instance = new OmniscientKnowledgeProvider();

        private readonly Func<List<CharacterController>> _roster;

        /// <summary>
        /// The omniscient provider. <paramref name="roster"/> gives the creatures of the fight for the relational facts
        /// (ThreatensAllyInNeed, EngagedByAlly, FoesNear, FlankingNow); null reads the scene's combatants
        /// (GameManager.GetCombatantsForRules), and none without a GameManager. A static suite passes its own creatures.
        /// </summary>
        public OmniscientKnowledgeProvider(Func<List<CharacterController>> roster = null)
        {
            _roster = roster;
        }

        public ITargetView GetView(CharacterController observer, CharacterController subject) => new TruthView(this, observer, subject);

        /// <summary>Everybody in the fight, whoever asks, in the fight's own order (the party, then the others).</summary>
        public List<CharacterController> Roster(CharacterController observer)
        {
            if (_roster != null)
                return _roster() ?? new List<CharacterController>();
            GameManager gm = GameManager.Instance;
            return gm != null ? gm.GetCombatantsForRules() : new List<CharacterController>();
        }

        /// <summary>
        /// Always seen, in the true square and at the true height, this round. The concealment is what the observer's eyes
        /// meet (<see cref="SightRules.Look(CharacterController, CharacterController)"/>), which walks the lines of sight: ask
        /// inside an open decision, which keeps the answer (<see cref="AiDecision"/>).
        /// </summary>
        public Sighting Where(CharacterController observer, CharacterController subject)
        {
            if (subject == null)
                return Sighting.None;
            GameManager gm = GameManager.Instance;
            int concealment = observer != null && observer != subject ? SightRules.Look(observer, subject).Concealment : 0;
            return new Sighting(LocationKind.Seen, subject.GridPosition, subject.ElevationFeet, gm != null ? gm.CurrentRound : 0, concealment);
        }

        /// <summary>Everybody on the list, without a look at anyone.</summary>
        public List<CharacterController> SeenOf(CharacterController observer, IList<CharacterController> list)
            => list as List<CharacterController> ?? (list != null ? new List<CharacterController>(list) : new List<CharacterController>());

        public SubjectNumbers Numbers(CharacterController observer, CharacterController subject) => new TrueNumbers(observer, subject);

        private sealed class TruthView : ITargetView
        {
            private const KnowledgeLevel L = KnowledgeLevel.Confirmed;

            private readonly OmniscientKnowledgeProvider _provider;
            private List<CharacterController> _roster;

            /// <summary>The fight's creatures, read once per view (a view lives for one decision).</summary>
            private List<CharacterController> Roster => _roster ??= _provider.Roster(Observer);

            public CharacterController Observer { get; }
            public CharacterController Subject { get; }

            public TruthView(OmniscientKnowledgeProvider provider, CharacterController observer, CharacterController subject)
            {
                _provider = provider;
                Observer = observer;
                Subject = subject;
            }

            public FactValue Get(FactKey key)
            {
                CharacterController s = Subject;
                if (s == null || s.Stats == null)
                    return FactValue.Unknown;
                CharacterStats st = s.Stats;
                switch (key)
                {
                    case FactKey.Species:
                        return FactValue.Of(L, s.DisplayedRace);
                    case FactKey.CreatureType:
                        return KnowledgeFacts.TryCreatureTypeOf(st, out CreatureTypeId type)
                            ? FactValue.Of(L, (int)type, KnowledgeFacts.CreatureTypeName(type))
                            : FactValue.Unknown;
                    case FactKey.Size:
                    {
                        SizeCategory size = s.GetCurrentSizeCategory();
                        return FactValue.Of(L, (int)size, size.ToString());
                    }
                    case FactKey.ArmorCategory:
                    {
                        WornArmor armor = KnowledgeFacts.WornArmorOf(s);
                        return FactValue.Of(L, (int)armor, armor.ToString());
                    }
                    case FactKey.ShieldCarried:
                        return FactValue.Of(L, KnowledgeFacts.HandsHold(s, KnowledgeFacts.IsShield));
                    case FactKey.WieldsMelee:
                        return FactValue.Of(L, KnowledgeFacts.HandsHold(s, KnowledgeFacts.IsMeleeWeapon));
                    case FactKey.WieldsRanged:
                        return FactValue.Of(L, KnowledgeFacts.HandsHold(s, KnowledgeFacts.IsRangedWeapon));
                    case FactKey.WieldsReach:
                        return FactValue.Of(L, KnowledgeFacts.HandsHold(s, KnowledgeFacts.IsReachWeapon));
                    case FactKey.WoundBand:
                    {
                        WoundBand band = KnowledgeFacts.WoundBandOf(st.CurrentHP, st.TotalMaxHP);
                        return FactValue.Of(L, (int)band, band.ToString());
                    }
                    case FactKey.HpState:
                        return FactValue.Of(L, (int)s.CurrentHPState, s.CurrentHPState.ToString());
                    case FactKey.Caster:
                        return FactValue.Of(L, s.Spellcasting != null || st.IsSpellcaster);
                    case FactKey.Mindless:
                        return FactValue.Of(L, st.IsMindless);
                    // Batch 14 step 2: the facts of the personality considerations.
                    case FactKey.Down:
                        return FactValue.Of(L, s.IsUnconscious);
                    case FactKey.Helpless:
                        return FactValue.Of(L, s.IsHelplessForCoupDeGrace());
                    case FactKey.Fleeing:
                        return FactValue.Of(L, KnowledgeFacts.IsFleeing(s));
                    case FactKey.Healer:
                        return FactValue.Of(L, KnowledgeFacts.IsHealer(s));
                    case FactKey.AcEstimate:
                        return FactValue.OfNumber(L, st.ArmorClass);
                    case FactKey.TouchAcEstimate:
                        return FactValue.OfNumber(L, st.TouchArmorClass);
                    case FactKey.HpCurrent:
                        return FactValue.OfNumber(L, st.CurrentHP);
                    case FactKey.HpMax:
                        return FactValue.OfNumber(L, st.TotalMaxHP);
                    default:
                        return GetRelational(key, s); // Subtype and Condition hold several values: Has
                }
            }

            /// <summary>The facts about the subject relative to the observer: Unknown without an observer.</summary>
            private FactValue GetRelational(FactKey key, CharacterController s)
            {
                CharacterController o = Observer;
                if (o == null || o.Stats == null)
                    return FactValue.Unknown;
                switch (key)
                {
                    case FactKey.Distance:
                        return FactValue.OfNumber(L, o.GetMinimumDistanceToTarget(s, chebyshev: false));
                    case FactKey.ThreatensObserver:
                        return FactValue.Of(L, s.Team != o.Team && KnowledgeFacts.ThreatensSpaceOf(s, o)); // as ThreatSystem.GetThreateningEnemies
                    case FactKey.ThreatensAllyInNeed:
                        return FactValue.Of(L, s.Team != o.Team && KnowledgeFacts.ThreatensAllyInNeed(o, s, Roster));
                    case FactKey.EngagedByAlly:
                        return FactValue.Of(L, KnowledgeFacts.EngagedByAlly(o, s, Roster));
                    case FactKey.FoesNear:
                        return FactValue.OfNumber(L, KnowledgeFacts.FoesNear(o, s, Roster));
                    case FactKey.FlankingNow:
                        return FactValue.Of(L, CombatUtils.IsAttackerFlanking(o, s, Roster, out _));
                    case FactKey.DamagedObserver:
                    {
                        int damage = o.DamageMemory.DamageFrom(s);
                        return new FactValue(L, damage > 0, damage, damage > 0 ? "true" : "false");
                    }
                    case FactKey.CoverFromObserver:
                    {
                        // A melee observer meets the cover only where it attacks from: a target out of its reach is
                        // reached by moving, and the cover from here says nothing about the square it will attack from.
                        // A thrown weapon out of reach is thrown: a ranged attack that meets soft cover (PHB p.151).
                        ItemData weapon = o.GetEquippedMainWeapon();
                        bool inReach = o.CanMeleeAttackDistance(o.GetMinimumDistanceToTarget(s, chebyshev: true), weapon);
                        bool ranged = weapon != null && weapon.IsWeapon && (weapon.IsRangedWeapon || (!inReach && weapon.CanBeThrown));
                        if (!ranged && !inReach)
                            return FactValue.OfNumber(L, 0);
                        return FactValue.OfNumber(L, CoverRules.AttackArmorClassBonus(o, s, ranged, Roster));
                    }
                    case FactKey.ThreatPerRound:
                        return FactValue.OfAmount(L, KnowledgeFacts.CanAttackThisRound(s)
                            ? DND35.AI.Valuation.AttackValue.ExpectedRoundDamage(s, o.Stats.ArmorClass)
                            : 0f);
                    default:
                        return FactValue.Unknown;
                }
            }

            public bool Has(FactKey key, string value)
            {
                CharacterController s = Subject;
                if (s == null || s.Stats == null || string.IsNullOrWhiteSpace(value))
                    return false;
                string v = value.Trim();
                switch (key)
                {
                    case FactKey.Subtype:
                        return s.Stats.HasCreatureTag(v);
                    case FactKey.Condition:
                    {
                        List<StatusEffect> active = s.GetActiveConditionsDirect();
                        for (int i = 0; i < active.Count; i++)
                            if (active[i] != null && string.Equals(active[i].Type.ToString(), v, StringComparison.OrdinalIgnoreCase))
                                return true;
                        return false;
                    }
                    case FactKey.CreatureType:
                        return CreatureTypeProgressionDatabase.TryParseCreatureType(v, out CreatureTypeId want)
                            && KnowledgeFacts.TryCreatureTypeOf(s.Stats, out CreatureTypeId have) && have == want;
                    default:
                    {
                        FactValue f = Get(key);
                        return f.IsKnown && f.Text != null && string.Equals(f.Text.Trim(), v, StringComparison.OrdinalIgnoreCase);
                    }
                }
            }
        }
    }
}
