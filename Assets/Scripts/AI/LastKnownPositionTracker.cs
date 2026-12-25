using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What one combatant knows of where its foes are, PC or NPC: the square and height where it last saw or located each, which
/// of them it has pinpointed since its last turn began, and the sounds and blows that told it less than a square. It is the only
/// store of the kind (batch 13 step 7, AI-021), and since batch 17 step 6 it has two writers, SightRecorder (what is seen) and
/// NoticeRules (what is heard, spotted or felt); the AI's choices and the attack read it. The one exception is the AI's own rule
/// of giving up after three misses (GameManager.HandleConsecutiveLastKnownAutoMiss, AI tuning).
/// Every combatant gets one when its slot is initialised (<see cref="CharacterController.Init"/>, batch 12 step 8, CMB-094); a
/// reused slot keeps the component and clears it (<see cref="CharacterController.ResetForNewCreature"/>), and a continuing party
/// member's is cleared between encounters (GameManager.ResetCombatStateForNextEncounter).
/// <para>
/// A remembered square stays until the creature learns better, and a pinpoint until its next turn begins (DR8, F8 of the plan):
/// neither lapses because the foe has left, for nothing told the creature so. An attack at a foe that is not where it is believed
/// to be misses (CharacterController.TryResolveLastKnownPositionAutoMiss, <see cref="StandsWhereBelieved"/>).
/// </para>
/// </summary>
public class LastKnownPositionTracker : MonoBehaviour
{
    private const int MaxConsecutiveLastKnownAutoMisses = 3;

    private readonly Dictionary<CharacterController, Vector2Int> _lastKnownGridPositions = new Dictionary<CharacterController, Vector2Int>();
    /// <summary>The elevation in feet each last-known square was seen or pinpointed at (batch 16 step 8b review: Faerie Fire's believed aim in three dimensions).</summary>
    private readonly Dictionary<CharacterController, int> _lastKnownElevations = new Dictionary<CharacterController, int>();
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
        && _heardOrSpottedThisTurn.Count == 0 && _consecutiveLastKnownAutoMisses.Count == 0;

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

        _lastKnownGridPositions[character] = character.GridPosition;
        _lastKnownElevations[character] = character.ElevationFeet;
        _consecutiveLastKnownAutoMisses[character] = 0;
        _presences.Remove(character);
    }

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
    /// flier that climbs in its own column has left it). The truth, for resolving an attack; never tell it to the creature.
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
        _presences.Remove(character);
        _lastKnownGridPositions[character] = character.GridPosition;
        _lastKnownElevations[character] = character.ElevationFeet;
        _consecutiveLastKnownAutoMisses[character] = 0;
    }

    /// <summary>
    /// Records that this creature noticed <paramref name="character"/> without locating it, <paramref name="direction"/> away
    /// (null: it cannot tell where from). A remembered square stays.
    /// </summary>
    internal void NotePresence(CharacterController character, Vector2Int? direction)
    {
        if (_owner == null || character == null || character.Stats == null || character.Stats.IsDead)
            return;
        // A vaguer notice in the same turn takes no direction away.
        if (!direction.HasValue && _presences.TryGetValue(character, out NoticedPresence known) && known.Turn == TurnBeganAt && known.Direction.HasValue)
            return;
        _presences[character] = new NoticedPresence(TurnBeganAt, _owner.GridPosition, direction);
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
        _lastKnownGridPositions.Remove(character);
        _lastKnownElevations.Remove(character);
        _pinpointedThisRound.Remove(character);
        _presences.Remove(character);
        _heardOrSpottedThisTurn.Remove(character);
        _consecutiveLastKnownAutoMisses.Remove(character);
    }

    /// <summary>The owner has learned that <paramref name="character"/> is not where it remembers it (SightRecorder; DR8).</summary>
    internal void ForgetSquare(CharacterController character)
    {
        _lastKnownGridPositions.Remove(character);
        _lastKnownElevations.Remove(character);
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
        _heardOrSpottedThisTurn.Clear();
        _consecutiveLastKnownAutoMisses.Clear();
        Activity.Clear();
        TurnBeganAt = PreviousTurnBeganAt = NoticeRules.NextReading();
        HasCheckedThisTurn = false;
    }
}

/// <summary>What a creature noticed of an unseen foe short of its square (NoticeRules).</summary>
internal readonly struct NoticedPresence
{
    /// <summary>The start of the observer's turn it belongs to.</summary>
    public readonly long Turn;
    /// <summary>Where the observer stood.</summary>
    public readonly Vector2Int From;
    /// <summary>One of the eight directions, or zero for straight above or below; null when it could not tell.</summary>
    public readonly Vector2Int? Direction;

    public NoticedPresence(long turn, Vector2Int from, Vector2Int? direction)
    {
        Turn = turn;
        From = from;
        Direction = direction;
    }
}
