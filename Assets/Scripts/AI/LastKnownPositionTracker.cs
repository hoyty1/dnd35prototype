using System.Collections.Generic;
using DND35.AI.Knowledge;
using UnityEngine;

/// <summary>
/// What one combatant knows of where its foes are, PC or NPC: the square and height where it last saw or located each, which
/// of them it has pinpointed since its last turn began, and the sounds and blows that told it less than a square. It is the only
/// store of the kind (batch 13 step 7, AI-021), and since batch 17 it has three writers, SightRecorder (what is seen),
/// NoticeRules (what is heard, spotted or felt) and CallRules (what an ally calls out); the AI's choices and the attack read it. The one exception is the AI's own rule
/// of giving up after three misses (GameManager.CountMissAtSquare, AI tuning).
/// Every combatant gets one when its slot is initialised (<see cref="CharacterController.Init"/>, batch 12 step 8, CMB-094); a
/// reused slot keeps the component and clears it (<see cref="CharacterController.ResetForNewCreature"/>), and a continuing party
/// member's is cleared between encounters (GameManager.ResetCombatStateForNextEncounter).
/// <para>
/// A remembered square stays until the creature learns better, and a pinpoint until its next turn begins (DR8, F8 of the plan):
/// neither lapses because the foe has left, for nothing told the creature so. An attack at a foe that is not where it is believed
/// to be goes to the square (AttackAim) and misses as any other does.
/// </para>
/// </summary>
public class LastKnownPositionTracker : MonoBehaviour
{
    private const int MaxConsecutiveLastKnownAutoMisses = 3;

    private readonly Dictionary<CharacterController, Vector2Int> _lastKnownGridPositions = new Dictionary<CharacterController, Vector2Int>();
    /// <summary>The elevation in feet each last-known square was seen or pinpointed at (batch 16 step 8b review: Faerie Fire's believed aim in three dimensions).</summary>
    private readonly Dictionary<CharacterController, int> _lastKnownElevations = new Dictionary<CharacterController, int>();
    /// <summary>
    /// When the last square of each was learned: a reading of NoticeRules' clock, kept when the square is forgotten. A square an
    /// ally tells has the reading of the one who first learned it. What is older than this is no news (CallRules).
    /// </summary>
    private readonly Dictionary<CharacterController, long> _learnedAt = new Dictionary<CharacterController, long>();
    /// <summary>How and in which round each remembered square was learned (batch 17 step 15b): kept with the square. No rule reads it.</summary>
    private readonly Dictionary<CharacterController, (SquareSource how, int round)> _learnedHow = new Dictionary<CharacterController, (SquareSource how, int round)>();
    /// <summary>What each foe looked like when this creature last saw it; kept when its square is forgotten.</summary>
    private readonly Dictionary<CharacterController, SeenLook> _looks = new Dictionary<CharacterController, SeenLook>();
    /// <summary>The places where this creature found somebody not to be, or gave it up, and when: an older report of the same place is no news.</summary>
    private readonly Dictionary<(CharacterController who, Vector2Int square, int feet), long> _foundWrongAt = new Dictionary<(CharacterController who, Vector2Int square, int feet), long>();
    /// <summary>The creatures located by hearing, Spot or a blow since this creature's last turn began: their remembered squares are that fresh.</summary>
    private readonly HashSet<CharacterController> _pinpointedThisRound = new HashSet<CharacterController>();
    /// <summary>What was noticed of a creature without its square: when, from where, and in which direction (null: no idea).</summary>
    private readonly Dictionary<CharacterController, NoticedPresence> _presences = new Dictionary<CharacterController, NoticedPresence>();
    /// <summary>The creatures that a Listen or Spot check of this turn told of: heard or spotted, not only felt or smelled (FlightRules.IsFearAtRest).</summary>
    private readonly HashSet<CharacterController> _heardOrSpottedThisTurn = new HashSet<CharacterController>();
    private readonly Dictionary<CharacterController, int> _consecutiveLastKnownAutoMisses = new Dictionary<CharacterController, int>();

    /// <summary>What the owner itself did that others can notice (NoticeRules).</summary>
    public readonly NoticeableActivity Activity = new NoticeableActivity();

    /// <summary>NoticeRules' clock when the owner's current or last turn began, and the turn before that: a check counts what happened since the latter.</summary>
    internal long TurnBeganAt { get; private set; }
    internal long PreviousTurnBeganAt { get; private set; }

    /// <summary>Whether the free Listen and Spot checks of this turn are made (one of each per round; a delayed turn makes no second).</summary>
    internal bool HasCheckedThisTurn;

    // What happened before this creature came is no news to it.
    private void Awake() => TurnBeganAt = PreviousTurnBeganAt = NoticeRules.NextReading();

    private CharacterController _ownerCache;

    /// <summary>The combatant this tracker belongs to (resolved on first use too, for a tracker added to an inactive object).</summary>
    private CharacterController _owner
    {
        get
        {
            if (_ownerCache == null)
                _ownerCache = GetComponent<CharacterController>();
            return _ownerCache;
        }
    }

    /// <summary>
    /// The tracker of <paramref name="character"/>, added when it has none. Every combatant gets one at slot init
    /// (<see cref="CharacterController.Init"/>); this is the null-safe fallback for a controller built another way.
    /// </summary>
    public static LastKnownPositionTracker Ensure(CharacterController character)
    {
        if (character == null)
            return null;

        LastKnownPositionTracker tracker = character.GetComponent<LastKnownPositionTracker>();
        if (tracker == null)
            tracker = character.gameObject.AddComponent<LastKnownPositionTracker>();
        return tracker;
    }

    /// <summary>True when nothing is tracked: no last-known square, no pinpoint, no presence, no auto-miss count (a fresh or reused slot).</summary>
    public bool IsEmpty => _lastKnownGridPositions.Count == 0 && _pinpointedThisRound.Count == 0 && _presences.Count == 0
        && _heardOrSpottedThisTurn.Count == 0 && _learnedAt.Count == 0 && _foundWrongAt.Count == 0
        && _learnedHow.Count == 0 && _looks.Count == 0
        && _consecutiveLastKnownAutoMisses.Count == 0;

    /// <summary>
    /// The owner's turn begins, a turn it loses included: the pinpoints of the last one are remembered squares from now on, and
    /// the presences noticed before the last one began are too old to go by.
    /// </summary>
    internal void BeginTurn()
    {
        _pinpointedThisRound.Clear();
        _heardOrSpottedThisTurn.Clear();
        PreviousTurnBeganAt = TurnBeganAt;
        TurnBeganAt = NoticeRules.NextReading();
        HasCheckedThisTurn = false;
        if (_presences.Count == 0)
            return;
        foreach (CharacterController c in new List<CharacterController>(_presences.Keys))
            if (_presences[c].Turn != PreviousTurnBeganAt)
                _presences.Remove(c);
    }

    /// <summary>Records where <paramref name="character"/> is: the owner sees it there (SightRecorder).</summary>
    public void UpdateLastKnownPosition(CharacterController character)
    {
        if (_owner == null || character == null || character.Stats == null || character.Stats.IsDead)
            return;

        Remember(character, character.GridPosition, character.ElevationFeet, NoticeRules.NextReading(), SquareSource.Seen, CurrentRound);
        if (!_looks.TryGetValue(character, out SeenLook look))
            _looks.Add(character, look = new SeenLook());
        look.Take(character);
    }

    private static int CurrentRound => GameManager.Instance != null ? GameManager.Instance.CurrentRound : 0;

    private void Remember(CharacterController character, Vector2Int square, int feet, long learnedAt, SquareSource how, int round)
    {
        _learnedHow[character] = (how, round);
        _lastKnownGridPositions[character] = square;
        _lastKnownElevations[character] = feet;
        _learnedAt[character] = learnedAt;
        _consecutiveLastKnownAutoMisses[character] = 0;
        _presences.Remove(character);
    }

    /// <summary>When this creature learned the last square it knew of <paramref name="character"/>, forgotten since or not; 0 for never.</summary>
    internal long LearnedAt(CharacterController character)
        => character != null && _learnedAt.TryGetValue(character, out long when) ? when : 0;

    /// <summary>
    /// Whether the place where <paramref name="ally"/> believes <paramref name="character"/> to be is news to this creature: learned
    /// later than the last square it knew itself, another place than it believes in, and not one that it has found wrong since.
    /// </summary>
    internal bool IsNewsFrom(LastKnownPositionTracker ally, CharacterController character)
    {
        long learned = ally.LearnedAt(character);
        if (learned <= LearnedAt(character) || !ally._lastKnownGridPositions.TryGetValue(character, out Vector2Int square)
            || !ally._lastKnownElevations.TryGetValue(character, out int feet))
            return false;
        if (GetLastKnownPosition(character) == square && GetLastKnownElevation(character) == feet)
            return false;
        return !_foundWrongAt.TryGetValue((character, square, feet), out long wrong) || learned > wrong;
    }

    /// <summary>
    /// An ally tells this creature the square where it believes <paramref name="character"/> to be (CallRules), right or wrong. The
    /// square is as fresh as the ally's knowledge of it: pinpointed when that is younger than this creature's last turn. What this
    /// creature noticed later than that, short of a square, it still knows.
    /// </summary>
    internal void LearnFrom(LastKnownPositionTracker ally, CharacterController character)
    {
        bool noticed = _presences.TryGetValue(character, out NoticedPresence presence);
        Remember(character, ally._lastKnownGridPositions[character], ally._lastKnownElevations[character], ally.LearnedAt(character),
            SquareSource.Told, ally.RoundLearned(character));
        if (noticed && presence.At > LearnedAt(character))
            _presences[character] = presence;
        if (LearnedAt(character) > TurnBeganAt)
            _pinpointedThisRound.Add(character);
        else
            _pinpointedThisRound.Remove(character);
    }

    /// <summary>How this creature came by the square it remembers for <paramref name="character"/>; None without one. For the AI's trace and the player's screen, never for a rule.</summary>
    internal SquareSource HowLearned(CharacterController character)
        => character != null && _learnedHow.TryGetValue(character, out (SquareSource how, int round) l) ? l.how : SquareSource.None;

    /// <summary>The round in which somebody saw or heard <paramref name="character"/> in the square this creature remembers (an ally's round when it was told); 0 without one.</summary>
    internal int RoundLearned(CharacterController character)
        => character != null && _learnedHow.TryGetValue(character, out (SquareSource how, int round) l) ? l.round : 0;

    /// <summary>What <paramref name="character"/> looked like when this creature last saw it, or null when it never did.</summary>
    internal SeenLook LookOf(CharacterController character)
        => character != null && _looks.TryGetValue(character, out SeenLook look) ? look : null;

    public bool HasLastKnownPosition(CharacterController character)
    {
        return character != null && _lastKnownGridPositions.ContainsKey(character);
    }

    public Vector2Int? GetLastKnownPosition(CharacterController character)
    {
        if (character == null)
            return null;

        if (_lastKnownGridPositions.TryGetValue(character, out Vector2Int pos))
            return pos;

        return null;
    }

    /// <summary>
    /// The elevation in feet <paramref name="character"/> had where this creature last saw or pinpointed it (with
    /// <see cref="GetLastKnownPosition"/>); null when it has no last-known square of it.
    /// </summary>
    public int? GetLastKnownElevation(CharacterController character)
    {
        if (character == null)
            return null;
        if (_lastKnownElevations.TryGetValue(character, out int feet))
            return feet;
        return null;
    }

    /// <summary>
    /// Whether this creature located <paramref name="character"/> since its last turn began. It says nothing of whether the foe
    /// is still there (<see cref="StandsWhereBelieved"/>), which this creature does not know.
    /// </summary>
    public bool IsPinpointedThisRound(CharacterController character)
        => character != null && _pinpointedThisRound.Contains(character);

    /// <summary>
    /// Whether <paramref name="character"/> really stands in the square, and at the height, this creature remembers (DMG p.295: a
    /// flier that climbs in its own column has left it). The truth; never tell it to the creature.
    /// </summary>
    internal bool StandsWhereBelieved(CharacterController character)
        => character != null
           && _lastKnownGridPositions.TryGetValue(character, out Vector2Int square) && square == character.GridPosition
           && _lastKnownElevations.TryGetValue(character, out int feet) && feet == character.ElevationFeet;

    /// <summary>
    /// Records that this creature has located <paramref name="character"/> in its current square without seeing it (NoticeRules):
    /// a remembered square from now on, pinpointed until this creature's next turn begins.
    /// </summary>
    public void Pinpoint(CharacterController character)
    {
        if (character == null || character.Stats == null || character.Stats.IsDead)
            return;

        _pinpointedThisRound.Add(character);
        Remember(character, character.GridPosition, character.ElevationFeet, NoticeRules.NextReading(), SquareSource.Heard, CurrentRound);
    }

    /// <summary>
    /// Records that this creature noticed <paramref name="character"/> without locating it, <paramref name="direction"/> away
    /// (null: it cannot tell where from; zero: straight up, or down when <paramref name="below"/>). A remembered square stays.
    /// </summary>
    internal void NotePresence(CharacterController character, Vector2Int? direction, bool below = false)
    {
        if (_owner == null || character == null || character.Stats == null || character.Stats.IsDead)
            return;
        // A vaguer notice in the same turn takes no direction away.
        if (!direction.HasValue && _presences.TryGetValue(character, out NoticedPresence known) && known.Turn == TurnBeganAt && known.Direction.HasValue)
            return;
        _presences[character] = new NoticedPresence(TurnBeganAt, NoticeRules.NextReading(), _owner.GridPosition, direction, below);
    }

    /// <summary>A Listen or Spot check of the owner's turn told it of <paramref name="character"/>, however little (NoticeRules).</summary>
    internal void NoteHeardOrSpotted(CharacterController character) => _heardOrSpottedThisTurn.Add(character);

    /// <summary>
    /// Whether the owner heard or spotted <paramref name="character"/> at the start of its current or last turn. What it only felt,
    /// smelled or was struck by does not count.
    /// </summary>
    internal bool HasHeardOrSpotted(CharacterController character)
        => character != null && _heardOrSpottedThisTurn.Contains(character);

    /// <summary>What this creature noticed of <paramref name="character"/> short of its square, since its last turn or in it.</summary>
    internal bool TryGetPresence(CharacterController character, out NoticedPresence presence)
    {
        presence = default;
        return character != null && _presences.TryGetValue(character, out presence);
    }

    public int RegisterLastKnownAutoMiss(CharacterController character)
    {
        if (character == null)
            return 0;

        int current = 0;
        _consecutiveLastKnownAutoMisses.TryGetValue(character, out current);
        current++;
        _consecutiveLastKnownAutoMisses[character] = current;

        return current;
    }

    public int GetConsecutiveLastKnownAutoMisses(CharacterController character)
    {
        if (character == null)
            return 0;

        return _consecutiveLastKnownAutoMisses.TryGetValue(character, out int misses) ? misses : 0;
    }

    public bool ShouldForgetTargetAfterAutoMisses(CharacterController character)
    {
        return GetConsecutiveLastKnownAutoMisses(character) >= MaxConsecutiveLastKnownAutoMisses;
    }

    /// <summary>
    /// Forget a target's stale concealment tracking state.
    ///
    /// IMPORTANT: This is not a blacklist.
    /// If the target is seen again, SightRecorder records it at once and reset their consecutive auto-miss counter.
    /// </summary>
    public void ForgetTarget(CharacterController character)
    {
        if (character == null)
            return;

        // Remove stale tracking data only.
        LoseTrackOf(character);
        _learnedAt.Remove(character);
        _looks.Remove(character);
        if (_foundWrongAt.Count == 0)
            return;
        foreach ((CharacterController who, Vector2Int square, int feet) place in new List<(CharacterController who, Vector2Int square, int feet)>(_foundWrongAt.Keys))
            if (place.who == character)
                _foundWrongAt.Remove(place);
    }

    /// <summary>
    /// The owner gives <paramref name="character"/> up after its misses (GameManager.CountMissAtSquare). It
    /// forgets everything but the place and when it gave up: an ally that remembers the same old square does not send it back.
    /// </summary>
    internal void LoseTrackOf(CharacterController character)
    {
        ForgetSquare(character);
        _presences.Remove(character);
        _heardOrSpottedThisTurn.Remove(character);
    }

    /// <summary>The owner has learned that <paramref name="character"/> is not where it remembers it (SightRecorder; DR8).</summary>
    internal void ForgetSquare(CharacterController character)
    {
        if (_lastKnownGridPositions.TryGetValue(character, out Vector2Int square) && _lastKnownElevations.TryGetValue(character, out int feet))
            _foundWrongAt[(character, square, feet)] = NoticeRules.NextReading();
        _lastKnownGridPositions.Remove(character);
        _lastKnownElevations.Remove(character);
        _learnedHow.Remove(character);
        _pinpointedThisRound.Remove(character);
        _consecutiveLastKnownAutoMisses.Remove(character);
    }

    /// <summary>Forgets everything, and what the owner itself did (a new encounter, or a new creature in the slot).</summary>
    public void ClearAllPositions()
    {
        _lastKnownGridPositions.Clear();
        _lastKnownElevations.Clear();
        _pinpointedThisRound.Clear();
        _presences.Clear();
        _learnedAt.Clear();
        _learnedHow.Clear();
        _looks.Clear();
        _foundWrongAt.Clear();
        _heardOrSpottedThisTurn.Clear();
        _consecutiveLastKnownAutoMisses.Clear();
        Activity.Clear();
        TurnBeganAt = PreviousTurnBeganAt = NoticeRules.NextReading();
        HasCheckedThisTurn = false;
    }
}

/// <summary>How a creature came by the square it has for a foe (batch 17 step 15b). For the AI's trace, never for a rule.</summary>
public enum SquareSource
{
    None,
    /// <summary>It saw the foe there.</summary>
    Seen,
    /// <summary>It heard, spotted, felt or smelled the foe there, or its own blow landed.</summary>
    Heard,
    /// <summary>An ally called the square out.</summary>
    Told
}

/// <summary>What a creature noticed of an unseen foe short of its square (NoticeRules).</summary>
internal readonly struct NoticedPresence
{
    /// <summary>The start of the observer's turn it belongs to.</summary>
    public readonly long Turn;
    /// <summary>When it was noticed (NoticeRules' clock).</summary>
    public readonly long At;
    /// <summary>Where the observer stood.</summary>
    public readonly Vector2Int From;
    /// <summary>One of the eight directions, or zero for straight above or below; null when it could not tell.</summary>
    public readonly Vector2Int? Direction;
    /// <summary>With a zero <see cref="Direction"/>: below the observer, not above it.</summary>
    public readonly bool Below;

    public NoticedPresence(long turn, long at, Vector2Int from, Vector2Int? direction, bool below)
    {
        Turn = turn;
        At = at;
        From = from;
        Direction = direction;
        Below = below;
    }
}
