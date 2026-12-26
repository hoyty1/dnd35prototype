using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using DND35.AI.Knowledge;
using UnityEngine;

/// <summary>What the player's screen shows of one creature (<see cref="PartyMark"/>).</summary>
public enum PartySight
{
    /// <summary>As it is: the acting character sees it (anybody of the party when none of them acts), or the party controls it.</summary>
    Shown,
    /// <summary>As it is, with a dim ring: another character sees it, the acting one does not.</summary>
    ShownToOthers,
    /// <summary>A bright "?" on the square somebody learned since its last turn began, without seeing it now.</summary>
    SquareFresh,
    /// <summary>A faded "?" on a square learned before that, with the round.</summary>
    SquareOld,
    /// <summary>Noticed, but nobody has a square for it: nothing on the map (NoticeRules wrote the log line).</summary>
    Noticed,
    /// <summary>The party does not know of it.</summary>
    Unknown
}

/// <summary>
/// How a token is drawn for the party, taken when the rules run (<see cref="TokenPicture.Mark"/>). The default is a token drawn as it
/// is, which is every token's under open information. The square, the height and the rounds belong to a "?" alone.
/// </summary>
public readonly struct PartyMark : IEquatable<PartyMark>
{
    public readonly PartySight Sight;
    public readonly Vector2Int Square;
    public readonly int ElevationFeet;
    /// <summary>The round the square was learned in; 0 for the battle start and the surprise round.</summary>
    public readonly int Round;
    /// <summary>How many rounds ago that was.</summary>
    public readonly int RoundsAgo;

    public PartyMark(PartySight sight) : this(sight, default, 0, 0, 0) { }

    public PartyMark(PartySight sight, Vector2Int square, int elevationFeet, int round, int roundsAgo)
    {
        Sight = sight;
        Square = square;
        ElevationFeet = elevationFeet;
        Round = round;
        RoundsAgo = roundsAgo;
    }

    /// <summary>The token itself is drawn.</summary>
    public bool Draws => Sight <= PartySight.ShownToOthers;
    /// <summary>A "?" stands on <see cref="Square"/>.</summary>
    public bool HasSquare => Sight == PartySight.SquareFresh || Sight == PartySight.SquareOld;

    public bool Equals(PartyMark other)
        => Sight == other.Sight && Square == other.Square && ElevationFeet == other.ElevationFeet && Round == other.Round && RoundsAgo == other.RoundsAgo;
    public override bool Equals(object obj) => obj is PartyMark other && Equals(other);
    public override int GetHashCode() => ((int)Sight * 397) ^ Square.GetHashCode() ^ (ElevationFeet * 31) ^ (Round * 7919) ^ RoundsAgo;

    /// <summary>For the presentation trace.</summary>
    public override string ToString()
        => HasSquare ? string.Format(CultureInfo.InvariantCulture, "{0}@{1},{2}^{3}r{4}-{5}", Sight, Square.x, Square.y, ElevationFeet, Round, RoundsAgo) : Sight.ToString();
}

/// <summary>
/// What the player's screen shows of the creatures (batch 17 step 16, docs/designs/fair_sight_batch17.md "The player's screen"):
/// under fair information the union of what the party's characters know, under open information everything. The map
/// (<see cref="TokenView"/>), the status icons, the hover tooltip, the stat panels, the initiative strip and the turn indicator ask it,
/// and so do the highlights, target lists, previews and warnings of the acting character (step 22, "What may be picked").
/// <list type="bullet">
/// <item>It is in force while the knowledge provider in force is a <see cref="PerceivedKnowledgeProvider"/>, and asks that provider
/// for each character, so the player and the AI are told by the same rule. It keeps nothing of the AI's open decision.</item>
/// <item>The party is its living, conscious characters, and any other creature whose turn the player plays: a summoned or charmed creature
/// answers for itself, on its own turn. The party's own side is always drawn, with its numbers (DC5, DC10).</item>
/// <item>Of a stranger it tells the name, the kind, the gear, whether it is wounded, and what shows on it (Q4, R16, DR23): never
/// its armor class, hit points, saves, resistances or abilities.</item>
/// <item>The dead are drawn here, since no knowledge answer has a square for them (DR23): a body somebody can see, or has seen. A foe
/// that dies unseen keeps its "?" and its place on the strip: nothing told the party.</item>
/// </list>
/// Presentation only: no rule and no AI choice reads it, it rolls nothing and writes no rules state. The combat log is
/// <see cref="PartyLog"/>'s, which asks <see cref="IsOwn"/> (step 22b: attack and damage lines; the rest in steps 22c and 22d).
/// </summary>
public static class PartyView
{
    public const string UnseenName = "Unseen creature";
    /// <summary>The bar of a wounded stranger: one length for every wound, since how badly it is hurt does not show (R16).</summary>
    private const float WoundedBar = 0.5f;

    /// <summary>For the tests: the characters of the party, and the one that acts. Null: the game's.</summary>
    internal static List<CharacterController> PartyForTests;
    internal static CharacterController ActingForTests;

    /// <summary>The dead whose body somebody of the party has seen. Written when the rules run (<see cref="LookForBodies"/>, <see cref="OnDeath"/>), never by a question.</summary>
    private static readonly HashSet<CharacterController> _bodiesSeen = new HashSet<CharacterController>();

    /// <summary>
    /// Who of the party has learned that a foe is not where it remembers it, when that foe had died unseen by then: what
    /// LastKnownPositionTracker.ForgetSquare is for the living. Written by <see cref="OnLookedAround"/> alone.
    /// </summary>
    private static readonly HashSet<(CharacterController member, CharacterController corpse)> _foundEmpty = new HashSet<(CharacterController member, CharacterController corpse)>();

    private static readonly List<CharacterController> _party = new List<CharacterController>();

    // The marks of the frame that is being drawn (ForFrame).
    private static readonly Dictionary<CharacterController, PartyMark> _frameMarks = new Dictionary<CharacterController, PartyMark>();
    private static int _frame = -1;
    private static CharacterController _frameActing;
    private static PerceivedKnowledgeProvider _frameProvider;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Clear();
        PartyForTests = null;
        ActingForTests = null;
    }

    private static PerceivedKnowledgeProvider Perceived => KnowledgeService.Provider as PerceivedKnowledgeProvider;

    /// <summary>Whether the screen shows only what the party knows.</summary>
    public static bool InForce => Perceived != null;

    // ── The party ──

    private static CharacterController Acting => PartyForTests != null ? ActingForTests : GameManager.Instance != null ? GameManager.Instance.ActivePC : null;

    /// <summary>Whose knowledge the screen shows. The list is shared: read it before the next question.</summary>
    private static List<CharacterController> Party(CharacterController acting)
    {
        _party.Clear();
        List<CharacterController> pcs = PartyForTests ?? (GameManager.Instance != null ? GameManager.Instance.PCs : null);
        for (int i = 0; pcs != null && i < pcs.Count; i++)
            if (pcs[i] != null && pcs[i] != acting && pcs[i].Team == CharacterTeam.Player && Perceives(pcs[i]))
                _party.Add(pcs[i]);
        if (acting != null && Perceives(acting))
            _party.Add(acting);
        return _party;
    }

    /// <summary>Alive and conscious: an unconscious creature is knocked out (DMG p.301), so nobody goes by what it sees or remembers.</summary>
    private static bool Perceives(CharacterController c)
        => c.Stats != null && !c.Stats.IsDead && c.gameObject.activeInHierarchy && !EncounterAwareness.IsUnconscious(c);

    /// <summary>Whether the player knows <paramref name="c"/> as its own: a character or an ally of the party, or the creature it plays now. True for everybody under open information.</summary>
    public static bool IsOwn(CharacterController c)
    {
        if (!InForce || c == null || c.Team == CharacterTeam.Player)
            return true;
        if (c == Acting)
            return true;
        return PartyForTests != null ? PartyForTests.Contains(c) : GameManager.Instance != null && GameManager.Instance.PCs.Contains(c);
    }

    // ── Where ──

    /// <summary>How <paramref name="subject"/> is shown now. A question: it writes nothing.</summary>
    public static PartyMark Of(CharacterController subject)
    {
        PerceivedKnowledgeProvider provider = Perceived;
        if (provider == null || subject == null || IsOwn(subject))
            return default;
        if (subject.Stats == null || !subject.gameObject.activeInHierarchy)
            return new PartyMark(PartySight.Unknown);

        bool dead = subject.Stats.IsDead;
        if (dead && _bodiesSeen.Contains(subject))
            return default;
        CharacterController acting = Acting;
        List<CharacterController> party = Party(acting);
        bool actingLooks = acting != null && party.Contains(acting);
        bool seenByOther = false;
        long newest = 0;
        PartyMark best = new PartyMark(PartySight.Unknown);
        for (int i = party.Count - 1; i >= 0; i--) // the acting character first
        {
            CharacterController member = party[i];
            Sighting place = dead ? OfTheDead(member, subject) : provider.Where(member, subject);
            if (place.Kind == LocationKind.Seen)
            {
                if (!actingLooks || member == acting || dead)
                    return default;
                seenByOther = true;
            }
            else if (place.HasSquare && !seenByOther)
            {
                // The latest word counts, whoever has it.
                long learned = member.GetComponent<LastKnownPositionTracker>().LearnedAt(subject);
                PartySight sight = place.Kind == LocationKind.Pinpointed ? PartySight.SquareFresh : PartySight.SquareOld;
                if (best.HasSquare && (learned < newest || (learned == newest && sight >= best.Sight)))
                    continue;
                newest = learned;
                int round = GameManager.Instance != null ? GameManager.Instance.CurrentRound : 0;
                best = new PartyMark(sight, place.Square, place.ElevationFeet, place.Round, Mathf.Max(0, round - place.Round));
            }
            else if (place.Kind == LocationKind.Presence && !best.HasSquare)
                best = new PartyMark(PartySight.Noticed);
        }
        return seenByOther ? new PartyMark(PartySight.ShownToOthers) : best;
    }

    /// <summary>
    /// <see cref="Of"/> for what is drawn anew every frame (the live tokens and their icons): asked once a frame for each creature.
    /// For LateUpdate alone, when the rules of the frame have run; everybody else asks <see cref="Of"/>.
    /// </summary>
    internal static PartyMark ForFrame(CharacterController subject)
    {
        PerceivedKnowledgeProvider provider = Perceived;
        if (provider == null || subject == null)
            return default;
        CharacterController acting = Acting;
        if (_frame != Time.frameCount || _frameActing != acting || _frameProvider != provider)
        {
            ForgetFrame();
            _frame = Time.frameCount;
            _frameActing = acting;
            _frameProvider = provider;
        }
        if (!_frameMarks.TryGetValue(subject, out PartyMark mark))
            _frameMarks[subject] = mark = Of(subject);
        return mark;
    }

    /// <summary>The next <see cref="ForFrame"/> asks again; for the tests, which draw several times in one frame.</summary>
    internal static void ForgetFrame()
    {
        _frameMarks.Clear();
        _frame = -1;
    }

    /// <summary>
    /// Where <paramref name="member"/> has a dead creature: its body when it sees it, else what it remembers of the living one, until
    /// it learns better as it would of a living one (<see cref="OnLookedAround"/>).
    /// </summary>
    private static Sighting OfTheDead(CharacterController member, CharacterController corpse)
    {
        if (SightRules.SeesBody(member, corpse))
            return new Sighting(LocationKind.Seen, corpse.GridPosition, corpse.ElevationFeet, 0, 0);
        LastKnownPositionTracker tracker = member.GetComponent<LastKnownPositionTracker>();
        if (tracker == null)
            return Sighting.None;
        if (tracker.GetLastKnownPosition(corpse) is Vector2Int square && !_foundEmpty.Contains((member, corpse)))
            return new Sighting(tracker.LearnedAt(corpse) > tracker.TurnBeganAt ? LocationKind.Pinpointed : LocationKind.Remembered, square,
                tracker.GetLastKnownElevation(corpse) ?? 0, tracker.RoundLearned(corpse), 0);
        return tracker.TryGetPresence(corpse, out _) ? new Sighting(LocationKind.Presence, default, 0, 0, 0) : Sighting.None;
    }

    /// <summary>
    /// What the map shows on <paramref name="square"/>: a creature that is drawn there, or one whose "?" stands there (then
    /// <paramref name="mark"/> has the square). Null for nothing to see, whoever is there. Of several the highest living one, then a
    /// "?", then a body: the dead do not keep others off their square.
    /// </summary>
    public static CharacterController At(Vector2Int square, IList<CharacterController> all, out PartyMark mark)
    {
        mark = default;
        CharacterController living = null, unseen = null, body = null;
        PartyMark livingMark = default, unseenMark = default, bodyMark = default;
        for (int i = 0; all != null && i < all.Count; i++)
        {
            CharacterController c = all[i];
            if (c == null || c.Stats == null)
                continue;
            // Only who is there, or is believed to be, is looked for: the pointer asks every frame.
            bool there = c.GetOccupiedSquares().Contains(square);
            if (!there && !IsBelievedAt(c, square))
                continue;
            PartyMark of = Of(c);
            if (of.Draws && there)
            {
                if (c.Stats.IsDead)
                {
                    if (body == null)
                        (body, bodyMark) = (c, of);
                }
                else if (living == null || c.ElevationFeet > living.ElevationFeet)
                    (living, livingMark) = (c, of);
            }
            else if (unseen == null && of.HasSquare && of.Square == square)
                (unseen, unseenMark) = (c, of);
        }
        mark = living != null ? livingMark : unseen != null ? unseenMark : bodyMark;
        return living ?? unseen ?? body;
    }

    private static bool IsBelievedAt(CharacterController c, Vector2Int square)
    {
        List<CharacterController> party = Party(Acting);
        for (int i = 0; i < party.Count; i++)
        {
            LastKnownPositionTracker tracker = party[i].GetComponent<LastKnownPositionTracker>();
            if (tracker != null && tracker.GetLastKnownPosition(c) == square)
                return true;
        }
        return false;
    }

    // ── What may be picked ──

    /// <summary>
    /// Whether <paramref name="chooser"/>, the acting character, may be offered <paramref name="c"/>: in a target list or a highlight, or
    /// named in a warning. Everybody under open information. Under fair information its own side, a creature it sees itself, and a
    /// body that is drawn; not one it only heard or remembers, since asking the rule about that one would tell whether it is still
    /// there. The squares it has such a creature on are offered as squares (SquareAttackRules, SpellAimRules).
    /// For lists alone: what an area, a turning or an attack of opportunity then does to a creature is a rule and never asks this.
    /// </summary>
    public static bool CanPick(CharacterController chooser, CharacterController c)
        => !InForce || c == null || IsOwn(c) || (c.Stats != null && c.Stats.IsDead ? Of(c).Draws : KnownPlace.IsSeen(chooser, c));

    /// <summary>Of <paramref name="list"/> those <paramref name="chooser"/> may be offered (<see cref="CanPick"/>). Under open information that very list, so do not change it.</summary>
    public static List<CharacterController> Picks(CharacterController chooser, List<CharacterController> list)
        => !InForce || list == null ? list : list.FindAll(c => CanPick(chooser, c));

    /// <summary>The name of <paramref name="c"/> in a list, a prompt or an indicator: its own while the map draws it, else <see cref="UnseenName"/>.</summary>
    public static string NameOf(CharacterController c)
        => c == null || c.Stats == null || (InForce && !Of(c).Draws) ? UnseenName : c.Stats.CharacterName;

    /// <summary>A prompt's <paramref name="text"/> that names <paramref name="c"/>, with <see cref="NameOf"/> in the place of its name.</summary>
    internal static string Told(string text, CharacterController c)
    {
        string own = c != null && c.Stats != null ? c.Stats.CharacterName : null;
        return !InForce || string.IsNullOrEmpty(text) || string.IsNullOrEmpty(own) ? text : text.Replace(own, NameOf(c));
    }

    // ── The dead ──

    /// <summary><paramref name="c"/> has just died: whoever of the party sees it fall knows.</summary>
    internal static void OnDeath(CharacterController c)
    {
        if (InForce)
            LookForBody(c);
    }

    /// <summary>The party looks for bodies among <paramref name="all"/>; at each turn, when the strip is written.</summary>
    internal static void LookForBodies(IList<CharacterController> all)
    {
        if (!InForce)
            return;
        _bodiesSeen.RemoveWhere(c => c == null || c.Stats == null || !c.Stats.IsDead);
        _foundEmpty.RemoveWhere(f => f.member == null || f.corpse == null || f.corpse.Stats == null || !f.corpse.Stats.IsDead);
        for (int i = 0; all != null && i < all.Count; i++)
            LookForBody(all[i]);
    }

    private static void LookForBody(CharacterController c)
    {
        if (c == null || c.Stats == null || !c.Stats.IsDead || IsOwn(c) || _bodiesSeen.Contains(c))
            return;
        List<CharacterController> party = Party(Acting);
        for (int i = 0; i < party.Count; i++)
            if (SightRules.SeesBody(party[i], c))
            {
                _bodiesSeen.Add(c);
                return;
            }
    }

    /// <summary>
    /// <paramref name="observer"/> has looked around, at its turn's start or after a step (SightRecorder): it knows the bodies it
    /// saw, and forgets the square of a foe that died unseen when it would have forgotten that of a living one, so that the
    /// "?" does not tell the two apart.
    /// </summary>
    internal static void OnLookedAround(CharacterController observer, IList<CharacterController> all)
    {
        if (!InForce || observer == null || !IsOwn(observer))
            return;
        LastKnownPositionTracker tracker = observer.GetComponent<LastKnownPositionTracker>();
        for (int i = 0; all != null && i < all.Count; i++)
        {
            CharacterController c = all[i];
            if (c == null || c.Stats == null || !c.Stats.IsDead || IsOwn(c) || _bodiesSeen.Contains(c))
                continue;
            LookForBody(c);
            if (tracker != null && tracker.GetLastKnownPosition(c) is Vector2Int square && !tracker.StandsWhereBelieved(c)
                && SightRecorder.FindsNobodyAt(observer, c, CreatureLineOfEffect.Space.At(c, square, tracker.GetLastKnownElevation(c) ?? 0)))
                _foundEmpty.Add((observer, c));
        }
    }

    /// <summary>The fight is over: nothing of it is remembered.</summary>
    internal static void Clear()
    {
        _bodiesSeen.Clear();
        _foundEmpty.Clear();
        ForgetFrame();
    }

    /// <summary>
    /// The button and Ctrl+L: open information becomes fair, and fair open. Whoever is dead by then was seen dying. The caller
    /// refreshes the screen.
    /// </summary>
    internal static void ToggleInformation(IList<CharacterController> all)
    {
        GameSettings settings = GameSettings.Instance;
        if (settings == null)
            return;
        settings.information = settings.information == InformationMode.Open ? InformationMode.Fair : InformationMode.Open;
        Clear();
        for (int i = 0; settings.information != InformationMode.Open && all != null && i < all.Count; i++)
            if (all[i] != null && all[i].Stats != null && all[i].Stats.IsDead)
                _bodiesSeen.Add(all[i]);
    }

    /// <summary>The button's label. "Preview" until step 24: the AI still knows more than it should.</summary>
    public static string ButtonLabel => LabelOf(GameSettings.CurrentInformation);

    internal static string LabelOf(InformationMode mode) => mode == InformationMode.Open ? "Info: Open" : "Info: Fair (preview)";

    // ── What ──

    /// <summary>
    /// Whether the player knows that <paramref name="subject"/> has <paramref name="condition"/>: the party sees the creature, and
    /// somebody of it can tell. Of a creature nobody sees, never.
    /// </summary>
    public static bool Knows(CharacterController subject, CombatConditionType condition)
        => Of(subject).Draws && KnowsOfSeen(subject, condition);

    /// <summary>Whether the player knows that <paramref name="spellId"/> is on <paramref name="subject"/>: the party sees the creature, and somebody of it saw the spell cast there, or cast it.</summary>
    public static bool KnowsSpellOn(CharacterController subject, string spellId)
        => Of(subject).Draws && KnowsSpellOnSeen(subject, spellId);

    /// <summary><see cref="Knows"/> of a creature that the caller has found to be drawn.</summary>
    internal static bool KnowsOfSeen(CharacterController subject, CombatConditionType condition)
        => Any(subject, m => ConditionVisibility.Knows(m, subject, condition));

    /// <summary><see cref="KnowsSpellOn"/> of a creature that the caller has found to be drawn.</summary>
    internal static bool KnowsSpellOnSeen(CharacterController subject, string spellId)
        => Any(subject, m => ConditionVisibility.KnowsSpellOn(m, subject, spellId));

    private static bool Any(CharacterController subject, Func<CharacterController, bool> knows)
    {
        if (subject == null || IsOwn(subject))
            return subject != null;
        List<CharacterController> party = Party(Acting);
        for (int i = 0; i < party.Count; i++)
            if (knows(party[i]))
                return true;
        return false;
    }

    /// <summary>
    /// The name of <paramref name="c"/> on the initiative strip: its own when it is drawn, <see cref="UnseenName"/> when the party
    /// knows of it without seeing it (a foe that died unseen among them), null when it is not listed.
    /// </summary>
    internal static string StripName(CharacterController c)
    {
        if (c == null || c.Stats == null)
            return null;
        if (!InForce)
            return c.Stats.IsDead ? null : c.Stats.CharacterName;
        PartyMark mark = Of(c);
        if (mark.Draws)
            return c.Stats.IsDead ? null : c.Stats.CharacterName;
        return mark.Sight == PartySight.Unknown ? null : UnseenName;
    }

    /// <summary>
    /// The turn indicator when <paramref name="c"/> begins to act; <paramref name="ownName"/> is what its own side reads. Null when
    /// the party does not know of the creature: the indicator stays as it is, since any text of its own would tell that somebody acts.
    /// </summary>
    public static string TurnText(CharacterController c, string ownName)
    {
        if (IsOwn(c))
            return ownName + "'s turn...";
        string name = StripName(c);
        return name == null ? null : name + "'s turn...";
    }

    /// <summary>"Unhurt", "Wounded", or the state a stranger is visibly in (R16, DR23).</summary>
    internal static string StateText(CharacterController c)
    {
        HPState state = KnowledgeFacts.VisibleStateOf(c);
        if (state != HPState.Healthy)
            return state.ToString();
        return KnowledgeFacts.VisibleWoundsOf(c) == WoundBand.Unhurt ? "Unhurt" : "Wounded";
    }

    /// <summary>Most monster entries have no race: DisplayedRace says "Unknown" for them.</summary>
    private static bool HasRace(SeenLook look) => !string.IsNullOrEmpty(look.Race) && look.Race != "Unknown";

    /// <summary>"Elf", "Humanoid [Small]": the kind as it looks, the creature type for one without a race.</summary>
    private static string KindText(CharacterController c)
    {
        SeenLook look = SeenLook.Of(c);
        string kind = HasRace(look) ? look.Race : look.CreatureType ?? string.Empty;
        return look.Size != SizeCategory.Medium ? (kind + " [" + look.Size + "]").Trim() : kind;
    }

    /// <summary>The name of a worn or held item as it looks: that it is enchanted does not show (PHB p.219: that takes a spell).</summary>
    internal static string LookOf(ItemData item)
    {
        if (item == null)
            return null;
        ItemData plain = !string.IsNullOrEmpty(item.KindId) ? ItemDatabase.GetItem(item.KindId) : null;
        string name = plain != null && !string.IsNullOrEmpty(plain.Name) ? plain.Name : item.Name;
        return System.Text.RegularExpressions.Regex.Replace(name ?? string.Empty, @"\s*\+\d+\s*", " ").Trim();
    }

    /// <summary>The hover tooltip of a stranger that is drawn.</summary>
    internal static string TooltipText(CharacterController c)
    {
        SeenLook look = SeenLook.Of(c);
        var sb = new StringBuilder(c.Stats.CharacterName);
        sb.Append('\n').Append(KindText(c));
        if (HasRace(look) && !string.IsNullOrEmpty(look.CreatureType) && !string.Equals(look.CreatureType, look.Race, StringComparison.OrdinalIgnoreCase))
            sb.Append(" (").Append(look.CreatureType).Append(')');
        string held = string.Join(", ", new[] { LookOf(look.RightHand), LookOf(look.LeftHand) }.Where(n => !string.IsNullOrEmpty(n)).Distinct());
        if (held.Length > 0)
            sb.Append("\nWielding: ").Append(held);
        string worn = LookOf(look.Body);
        if (!string.IsNullOrEmpty(worn))
            sb.Append("\nWearing: ").Append(worn);
        string state = StateText(c);
        sb.Append('\n').Append(state);
        string signs = string.Join(", ", KnownEffects(c).Where(n => n != state));
        if (signs.Length > 0)
            sb.Append("\nStatus: ").Append(signs);
        bool flies = AerialMovementRules.HasFlySpeed(c) && AerialMovementRules.IsFlying(c);
        if (ElevationBadge.Shows(c.ElevationFeet, flies))
            sb.Append(flies ? "\nFlying, " : "\nAt ").Append(c.ElevationFeet).Append(" ft.");
        return sb.ToString();
    }

    /// <summary>
    /// The conditions and spells on a stranger that is drawn that the party knows of, by name. The conditions in one fixed order: the order
    /// in which they came would tell when a dying creature became stable.
    /// </summary>
    private static IEnumerable<string> KnownEffects(CharacterController c)
    {
        var names = new List<string>();
        if (c.Stats.ActiveConditions != null)
            // That a dying creature is stable does not show; it is known as dying.
            foreach (CombatConditionType type in c.Stats.ActiveConditions.Where(e => e != null)
                         .Select(e => e.Type == CombatConditionType.Stable ? CombatConditionType.Dying : e.Type).OrderBy(t => (int)t))
            {
                if (!KnowsOfSeen(c, type))
                    continue;
                string name = ConditionRules.GetDefinition(type).DisplayName;
                names.Add(string.IsNullOrEmpty(name) ? type.ToString() : name);
            }
        StatusEffectManager effects = c.StatusEffectManager;
        if (effects != null && effects.ActiveEffects != null)
            foreach (ActiveSpellEffect effect in effects.ActiveEffects)
                if (effect != null && effect.Spell != null && KnowsSpellOnSeen(c, effect.Spell.SpellId))
                    names.Add(effect.Spell.Name);
        return names.Distinct();
    }

    /// <summary>The hover tooltip of a "?".</summary>
    internal static string TooltipText(PartyMark mark)
        => UnseenName + "\n" + (mark.Sight == PartySight.SquareFresh ? "Located here since the last turn" : "Last known here, " + RoundText(mark.Round))
            + (mark.ElevationFeet > 0 ? "\n" + mark.ElevationFeet + " ft. up" : string.Empty);

    internal static string RoundText(int round) => round > 0 ? "round " + round.ToString(CultureInfo.InvariantCulture) : "at the start";

    /// <summary>
    /// Fills the panel row of a stranger with what the party knows; false when the row shows its own numbers (the party's side, or open
    /// information). The row of a creature nobody knows of is not drawn at all.
    /// </summary>
    internal static bool FillPanelRow(PanelRowSnapshot row, CharacterController c)
    {
        if (IsOwn(c))
            return false;
        PartyMark mark = Of(c);
        bool draws = mark.Draws;
        row.Veil = draws ? PanelVeil.None : mark.Sight == PartySight.Unknown ? PanelVeil.All : PanelVeil.Look;
        row.Name = draws ? c.Stats.CharacterName + " (" + KindText(c) + ")" : mark.Sight == PartySight.Unknown ? string.Empty : UnseenName;
        row.Hp = draws ? StateText(c) : string.Empty;
        row.Ac = row.Atk = row.Speed = row.Ability = string.Empty;
        row.Dead = draws && c.Stats.IsDead;
        bool down = draws && KnowledgeFacts.VisibleWoundsOf(c) == WoundBand.Down;
        bool unhurt = draws && KnowledgeFacts.VisibleWoundsOf(c) == WoundBand.Unhurt;
        row.BarFill = !draws || down ? 0f : unhurt ? 1f : WoundedBar;
        row.BarColor = row.BarFill <= 0f ? Color.clear // the bars have no sprite, so Unity draws them full whatever their fill (UI-074)
            : unhurt ? new Color(0.2f, 0.8f, 0.2f, 1f) : new Color(0.8f, 0.8f, 0.2f, 1f);
        return true;
    }
}
