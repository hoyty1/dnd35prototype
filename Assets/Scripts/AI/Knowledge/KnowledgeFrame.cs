using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace DND35.AI.Knowledge
{
    /// <summary>
    /// The provider's answers that one decision has had so far (batch 17 step 15, docs/designs/fair_sight_batch17.md): who is
    /// there, where, the views with their facts, and the numbers. <see cref="AiDecision"/> opens and empties it, and
    /// <see cref="KnowledgeService"/> asks through it while a decision is open, so a list of options asks each question
    /// once. An answer is true only while nothing on the board changes, as a MoveSearch's: see <see cref="AiDecision.StopKeeping"/>.
    /// <para>A view's <see cref="ITargetView.Has"/> is passed on (it is cheap and takes any text), and the numbers are kept as the
    /// provider's object, whose members answer for themselves: live under open information.</para>
    /// </summary>
    internal sealed class KnowledgeFrame
    {
        private readonly struct Pair : IEquatable<Pair>
        {
            public readonly CharacterController Observer, Subject;
            public Pair(CharacterController observer, CharacterController subject) { Observer = observer; Subject = subject; }
            public bool Equals(Pair other) => ReferenceEquals(Observer, other.Observer) && ReferenceEquals(Subject, other.Subject);
            public override bool Equals(object obj) => obj is Pair p && Equals(p);
            public override int GetHashCode() => RuntimeHelpers.GetHashCode(Observer) * 397 ^ RuntimeHelpers.GetHashCode(Subject);
        }

        private IKnowledgeProvider _provider;
        private readonly Dictionary<Pair, List<CharacterController>> _rosters = new Dictionary<Pair, List<CharacterController>>();
        private readonly Dictionary<Pair, List<CharacterController>> _seen = new Dictionary<Pair, List<CharacterController>>();
        private readonly Dictionary<Pair, Sighting> _where = new Dictionary<Pair, Sighting>();
        private readonly Dictionary<Pair, SubjectNumbers> _numbers = new Dictionary<Pair, SubjectNumbers>();
        private readonly Dictionary<Pair, string> _numbersAtFirst = new Dictionary<Pair, string>();
        private readonly Dictionary<Pair, FrameView> _views = new Dictionary<Pair, FrameView>();
        private int _serial = 1;

        /// <summary>True while the frame check asks anew: those questions go past the frame.</summary>
        public bool Suspended { get; private set; }

        /// <summary>Forgets every answer. A view handed out before asks the provider from now on.</summary>
        public void Clear()
        {
            _serial++;
            _provider = null;
            _rosters.Clear();
            _seen.Clear();
            _where.Clear();
            _numbers.Clear();
            _numbersAtFirst.Clear();
            _views.Clear();
        }

        /// <summary>The provider in force; another one than before (a test's, a changed setting) starts the frame anew.</summary>
        private IKnowledgeProvider Provider
        {
            get
            {
                IKnowledgeProvider now = KnowledgeService.Provider;
                if (!ReferenceEquals(_provider, now))
                {
                    if (_provider != null)
                        Clear();
                    _provider = now;
                }
                return now;
            }
        }

        /// <summary>The caller's own list, as the provider's.</summary>
        public List<CharacterController> Roster(CharacterController observer)
            => new List<CharacterController>(KeptRoster(observer));

        private List<CharacterController> KeptRoster(CharacterController observer)
        {
            IKnowledgeProvider provider = Provider;
            var key = new Pair(observer, null);
            if (_rosters.TryGetValue(key, out List<CharacterController> kept))
            {
                if (FrameCheck.On)
                    CompareRoster(key, kept, atEnd: false);
                return kept;
            }
            return _rosters[key] = provider.Roster(observer);
        }

        /// <summary>The creatures of <see cref="Roster"/> that <paramref name="observer"/> sees; the caller's own list.</summary>
        public List<CharacterController> Seen(CharacterController observer)
        {
            List<CharacterController> known = KeptRoster(observer);
            var key = new Pair(observer, null);
            if (!_seen.TryGetValue(key, out List<CharacterController> kept))
            {
                kept = new List<CharacterController>(known.Count);
                for (int i = 0; i < known.Count; i++)
                    if (Where(observer, known[i]).Kind == LocationKind.Seen)
                        kept.Add(known[i]);
                _seen[key] = kept;
            }
            return new List<CharacterController>(kept);
        }

        public Sighting Where(CharacterController observer, CharacterController subject)
        {
            IKnowledgeProvider provider = Provider;
            var key = new Pair(observer, subject);
            if (_where.TryGetValue(key, out Sighting kept))
            {
                if (FrameCheck.On)
                    CompareWhere(key, kept, atEnd: false);
                return kept;
            }
            return _where[key] = provider.Where(observer, subject);
        }

        public SubjectNumbers Numbers(CharacterController observer, CharacterController subject)
        {
            IKnowledgeProvider provider = Provider;
            var key = new Pair(observer, subject);
            if (_numbers.TryGetValue(key, out SubjectNumbers kept))
                return kept;
            SubjectNumbers numbers = provider.Numbers(observer, subject);
            _numbers[key] = numbers;
            if (FrameCheck.On)
                NoteNumbers(key, numbers);
            return numbers;
        }

        public ITargetView View(CharacterController observer, CharacterController subject)
        {
            IKnowledgeProvider provider = Provider;
            var key = new Pair(observer, subject);
            if (_views.TryGetValue(key, out FrameView kept))
                return kept;
            ITargetView view = provider.GetView(observer, subject);
            return view == null ? null : _views[key] = new FrameView(this, _serial, key, view);
        }

        /// <summary>A view that keeps each fact it was asked for while its decision is open, and only passes on afterwards.</summary>
        private sealed class FrameView : ITargetView
        {
            private readonly KnowledgeFrame _frame;
            private readonly int _serial;
            private readonly ITargetView _view;
            public readonly Pair Key;
            public readonly List<KeyValuePair<FactKey, FactValue>> Facts = new List<KeyValuePair<FactKey, FactValue>>(4);

            public FrameView(KnowledgeFrame frame, int serial, Pair key, ITargetView view)
            {
                _frame = frame;
                _serial = serial;
                Key = key;
                _view = view;
            }

            public CharacterController Observer => _view.Observer;
            public CharacterController Subject => _view.Subject;

            public FactValue Get(FactKey key)
            {
                if (_serial != _frame._serial || !ReferenceEquals(AiDecision.Frame, _frame))
                    return _view.Get(key);
                for (int i = 0; i < Facts.Count; i++)
                {
                    if (Facts[i].Key != key)
                        continue;
                    if (FrameCheck.On)
                        _frame.CompareFact(this, Facts[i], atEnd: false);
                    return Facts[i].Value;
                }
                FactValue value = _view.Get(key);
                Facts.Add(new KeyValuePair<FactKey, FactValue>(key, value));
                return value;
            }

            public bool Has(FactKey key, string value) => _view.Has(key, value);
        }

        // ── The frame check (the plan's "Nets", 5): only while FrameCheck.On ──

        /// <summary>Asks every kept question again and reports the answers that are not the same any more.</summary>
        public void CheckAll()
        {
            if (_provider == null)
                return;
            IKnowledgeProvider provider = _provider;
            foreach (KeyValuePair<Pair, List<CharacterController>> kv in _rosters)
                CompareRoster(kv.Key, kv.Value, atEnd: true);
            foreach (KeyValuePair<Pair, Sighting> kv in _where)
                CompareWhere(kv.Key, kv.Value, atEnd: true);
            foreach (KeyValuePair<Pair, FrameView> kv in _views)
                foreach (KeyValuePair<FactKey, FactValue> fact in kv.Value.Facts)
                    CompareFact(kv.Value, fact, atEnd: true);
            foreach (KeyValuePair<Pair, string> kv in _numbersAtFirst)
            {
                // The kept object's own members and a new one's, against what the numbers were when they were first asked for.
                SubjectNumbers kept = _numbers[kv.Key];
                CompareText(kv.Key, "Numbers", kv.Value, () => FrameCheck.Describe(kept), atEnd: true);
                CompareText(kv.Key, "Numbers", kv.Value, () => FrameCheck.Describe(provider.Numbers(kv.Key.Observer, kv.Key.Subject)), atEnd: true);
            }
        }

        // Apart from the members above, so that those make no closure while the check is off.
        private void NoteNumbers(Pair key, SubjectNumbers numbers) => Anew(() => _numbersAtFirst[key] = FrameCheck.Describe(numbers));

        private void CompareRoster(Pair key, List<CharacterController> kept, bool atEnd)
        {
            IKnowledgeProvider provider = _provider;
            Compare(key, "Roster", kept, () => provider.Roster(key.Observer), atEnd);
        }

        private void CompareWhere(Pair key, Sighting kept, bool atEnd)
        {
            IKnowledgeProvider provider = _provider;
            Compare(key, "Where", kept, () => provider.Where(key.Observer, key.Subject), atEnd);
        }

        private void CompareFact(FrameView view, KeyValuePair<FactKey, FactValue> fact, bool atEnd)
        {
            IKnowledgeProvider provider = _provider;
            Compare(view.Key, "Fact " + fact.Key, fact.Value, () => provider.GetView(view.Key.Observer, view.Key.Subject).Get(fact.Key), atEnd);
        }

        private void Compare<T>(Pair key, string question, T kept, Func<T> again, bool atEnd)
            => CompareText(key, question, FrameCheck.Text(kept), () => FrameCheck.Text(again()), atEnd);

        private void CompareText(Pair key, string question, string kept, Func<string> again, bool atEnd)
        {
            string now = null;
            Anew(() => now = again());
            FrameCheck.Compared(question, key.Observer, key.Subject, kept, now, atEnd);
        }

        /// <summary>Runs <paramref name="ask"/> past the frame and unseen by the truth probe.</summary>
        private void Anew(Action ask)
        {
            bool muted = TruthProbe.Muted;
            Suspended = true;
            TruthProbe.Muted = true;
            try
            {
                ask();
            }
            finally
            {
                Suspended = false;
                TruthProbe.Muted = muted;
            }
        }
    }

    /// <summary>
    /// The frame check (batch 17 step 15; the plan's "Nets", 5), on with the harness option <c>probe=on</c>: a decision's kept
    /// answers are asked for again whenever one is used and at the decision's end, and compared. A difference means that the
    /// decision changed the game while it ran: it must call <see cref="AiDecision.StopKeeping"/> before that point. Written to
    /// frame-check.tsv; it rolls nothing and logs nothing, so a run with it has the same hashes.
    /// </summary>
    public static class FrameCheck
    {
        /// <summary>One kept answer that was no longer true.</summary>
        public sealed class Stale
        {
            /// <summary>File and method that opened the decision.</summary>
            public string Decision;
            public string Question;
            /// <summary>Found when the decision ended; else when the answer was used again.</summary>
            public bool AtEnd;
            public string Observer, Subject, Kept, Now;
            public long Times;
        }

        public const string FileName = "frame-check.tsv";

        private static readonly Dictionary<string, Stale> _stale = new Dictionary<string, Stale>();

        public static bool On { get; private set; }
        /// <summary>Decisions that ended with the check on.</summary>
        public static long Decisions { get; private set; }
        /// <summary>Answers asked for again and compared.</summary>
        public static long Answers { get; private set; }
        /// <summary>Decisions in which an action began, so that they kept nothing from there on.</summary>
        public static long Stopped { get; private set; }

        public static List<Stale> Found()
        {
            var list = new List<Stale>(_stale.Values);
            list.Sort((a, b) => a.Times != b.Times ? b.Times.CompareTo(a.Times) : string.CompareOrdinal(a.Decision + a.Question, b.Decision + b.Question));
            return list;
        }

        /// <summary>Clears the record and starts checking.</summary>
        public static void Start()
        {
            _stale.Clear();
            Decisions = Answers = Stopped = 0;
            On = true;
        }

        /// <summary>Stops checking; the record stays until the next <see cref="Start"/>.</summary>
        public static void Stop() => On = false;

        internal static void NoteDecision(bool stopped)
        {
            if (stopped)
                Stopped++;
            else
                Decisions++;
        }

        internal static void Compared(string question, CharacterController observer, CharacterController subject, string kept, string now, bool atEnd)
        {
            Answers++;
            if (string.Equals(kept, now, StringComparison.Ordinal))
                return;
            string decision = AiDecision.OutermostOpener;
            string key = decision + "|" + question + "|" + atEnd;
            if (!_stale.TryGetValue(key, out Stale s))
                _stale[key] = s = new Stale { Decision = decision, Question = question, AtEnd = atEnd, Observer = Text(observer), Subject = Text(subject), Kept = kept, Now = now };
            s.Times++;
        }

        private static PropertyInfo[] _members;

        /// <summary>Every member of <paramref name="numbers"/> that takes no argument, as text.</summary>
        internal static string Describe(SubjectNumbers numbers)
        {
            if (numbers == null)
                return "null";
            _members ??= Array.FindAll(typeof(SubjectNumbers).GetProperties(BindingFlags.Instance | BindingFlags.Public),
                p => p.GetIndexParameters().Length == 0 && p.PropertyType != typeof(CharacterController));
            var sb = new StringBuilder();
            foreach (PropertyInfo p in _members)
                sb.Append(p.Name).Append('=').Append(Text(p.GetValue(numbers))).Append(' ');
            return sb.ToString();
        }

        /// <summary>An answer as text that is equal for equal answers.</summary>
        internal static string Text(object value)
        {
            switch (value)
            {
                case null: return "null";
                case FactValue f:
                    return f.Level + ":" + f.Flag + ":" + f.Number.ToString(CultureInfo.InvariantCulture) + ":" + f.Amount.ToString("R", CultureInfo.InvariantCulture) + ":" + f.Text;
                case Sighting s:
                    return s.Kind + " " + s.Square + " " + s.ElevationFeet + " ft. round " + s.Round + " " + s.Concealment + "%";
                case string text: return text;
                case UnityEngine.Object o: return ReferenceEquals(o, null) || o == null ? "gone" : o.name + "#" + RuntimeHelpers.GetHashCode(o);
                case System.Collections.IEnumerable many:
                {
                    var sb = new StringBuilder("[");
                    foreach (object one in many)
                        sb.Append(Text(one)).Append(',');
                    return sb.Append(']').ToString();
                }
                case IFormattable number: return number.ToString(null, CultureInfo.InvariantCulture);
                default: return value.ToString();
            }
        }

        /// <summary>The report: one line for each decision and question with a stale answer, the most frequent first.</summary>
        public static string Tsv()
        {
            var sb = new StringBuilder();
            sb.Append("#decision\tquestion\tatEnd\ttimes\tobserver\tsubject\tkept\tnow\n");
            foreach (Stale s in Found())
                sb.Append(s.Decision).Append('\t').Append(s.Question).Append('\t').Append(s.AtEnd ? '1' : '0').Append('\t')
                  .Append(s.Times.ToString(CultureInfo.InvariantCulture)).Append('\t').Append(s.Observer).Append('\t').Append(s.Subject).Append('\t')
                  .Append(s.Kept).Append('\t').Append(s.Now).Append('\n');
            return sb.ToString();
        }
    }
}
