using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Owns initiative order and turn progression for combat.
/// GameManager delegates turn flow state to this service.
/// </summary>
public class TurnService : MonoBehaviour
{
    [Serializable]
    public class InitiativeEntry
    {
        public CharacterController Character;
        public int Roll;
        public int Modifier;
        public int Total;
        public bool IsPC;
        /// <summary>
        /// The round in which this entry's count was last reached (<see cref="OnInitiativeCountReached"/> is raised once per
        /// entry per round, also when a delayed creature's entry is reached again at its new count; combat basics step 15).
        /// </summary>
        [NonSerialized] public int LastReachedRound = -1;
        /// <summary>
        /// The entry was moved to its new count by a fired delay (<see cref="MoveInInitiative"/>): the turn that starts when it
        /// is next reached is the delayed turn (combat basics step 15, PHB p.160).
        /// </summary>
        [NonSerialized] public bool DelayedTurnNext;
        /// <summary>The round of the turn the creature delayed (with <see cref="DelayedTurnNext"/>): the same round resumes that turn.</summary>
        [NonSerialized] public int DelayedFromRound = -1;
        /// <summary>
        /// The creature delayed in round <see cref="SuspendedTurnRound"/> and that turn has not ended yet (combat basics step
        /// 15 review, R3): set by <see cref="BeginDelay"/>, cleared when its delayed turn resumes in that round (its end then
        /// runs the end-of-turn effects), or when a later round's turn of the creature starts, which first closes the
        /// suspended turn (<see cref="OnSuspendedTurnClosing"/>: the lost delay, the delayed turn taken in the next round).
        /// </summary>
        [NonSerialized] public bool TurnEndPending;
        /// <summary>The round of the suspended turn (with <see cref="TurnEndPending"/>).</summary>
        [NonSerialized] public int SuspendedTurnRound = -1;

        public InitiativeEntry(CharacterController character, bool isPC)
        {
            Character = character;
            IsPC = isPC;
            Modifier = character != null && character.Stats != null ? character.Stats.InitiativeModifier : 0;
            Roll = DiceRoller.D20();
            Total = Roll + Modifier;
        }

        public override string ToString()
        {
            if (Character == null || Character.Stats == null)
                return "<null>";

            string modStr = Modifier >= 0 ? $"+{Modifier}" : Modifier.ToString();
            return $"{Character.Stats.CharacterName}: {Total} (d20={Roll} {modStr})";
        }
    }

    private readonly List<InitiativeEntry> _initiativeOrder = new List<InitiativeEntry>();
    private int _currentInitiativeIndex;
    private int _currentRound;
    private CharacterController _currentCharacter;
    private bool _combatActive;
    // The last initiative count reached (CMB-006): its entry and round, so a count is reported once per round.
    private InitiativeEntry _lastCountReachedEntry;
    private int _lastCountReachedRound = -1;
    // The creature whose turn is running although it left the order during that turn (RemoveFromInitiative; CRE-312).
    private CharacterController _vacatedTurnOwner;

    /// <summary>
    /// A creature that delayed (combat basics step 15, PHB p.160, design choice D2): it took no action on its turn and waits
    /// to act right after <see cref="ActAfter"/>'s turn. Its entry stays at its own count while it waits, so its own count
    /// coming up again first is the "lost" case. ActAfter the delayer itself: wait until its own next count (the delayed
    /// action is then lost). When the creature it waited for leaves the order, the chosen place is kept: the delayer acts
    /// just before <see cref="ActBefore"/>, the creature that followed it, once round <see cref="ActBeforeRound"/> has come,
    /// or, when it was the last of the order, at the end of round <see cref="ActAtRoundEnd"/> (ActAfter is then null;
    /// <see cref="RemoveFromInitiative"/>, step 15 review).
    /// </summary>
    private sealed class PendingDelay
    {
        public CharacterController Creature;
        public CharacterController ActAfter;
        public CharacterController ActBefore;
        public int ActBeforeRound;
        public int ActAtRoundEnd = -1;
        public int Round;
    }

    private readonly List<PendingDelay> _pendingDelays = new List<PendingDelay>();
    // The running turn is a delayed turn (combat basics step 15): CurrentTurnIsDelayed.
    private bool _currentTurnDelayed;

    // The surprise round (combat basics step 22c, CMB-028, R7): round 0 runs while _surpriseRound is set; the creatures in
    // _surprised were unaware at the battle start, have no turn in it and roll initiative only when it ends.
    private bool _surpriseRound;
    private bool _startedWithSurpriseRound;
    private readonly List<CharacterController> _surprised = new List<CharacterController>();
    // What the unaware's later entries need from StartCombat: who they are run by, and the forced order.
    private Func<CharacterController, bool> _surprisedIsPC;
    private IReadOnlyList<CharacterController> _surprisedForcedFirst;

    /// <summary>
    /// The surprise round is running (combat basics step 22c, CMB-028; PHB p.137-138, reading R7): some but not all of the
    /// combatants were aware of their opponents at the battle start. It is round 0 (<see cref="CurrentRound"/>), so round 1
    /// is the first regular round. Only the aware creatures take a turn in it, each limited to a single move or standard
    /// action (CharacterController.RefreshActionLimits); the unaware are not in the order yet (<see cref="Surprised"/>).
    /// </summary>
    public bool IsSurpriseRound => _combatActive && _surpriseRound;

    /// <summary>The current battle opened with a surprise round (set by <see cref="StartCombat"/>; kept until the next one).</summary>
    public bool StartedWithSurpriseRound => _startedWithSurpriseRound;

    /// <summary>
    /// Whether <paramref name="creature"/> is surprised now: the surprise round is running and it was unaware at the battle
    /// start, so it gets no turn in it (PHB p.138, R7). False once round 1 begins.
    /// </summary>
    public bool IsSurprised(CharacterController creature)
        => IsSurpriseRound && !ReferenceEquals(creature, null) && _surprised.Contains(creature);

    /// <summary>
    /// The combatants unaware at the battle start while the surprise round runs, empty otherwise. They have not rolled
    /// initiative and are not in <see cref="InitiativeOrder"/> until it ends (<see cref="RollInitiativeForSurprised"/>;
    /// PHB p.133, DMG p.23), so a reader that wants every combatant of the fight reads both.
    /// </summary>
    public IReadOnlyList<CharacterController> Surprised => _surprised;

    public IReadOnlyList<InitiativeEntry> InitiativeOrder => _initiativeOrder;

    private readonly List<CharacterController> _orderAtLastCombatEnd = new List<CharacterController>();

    /// <summary>
    /// The creatures of the initiative order as it stood when <see cref="EndCombat"/> last ran, in order: the order is
    /// cleared before <see cref="OnCombatEnded"/> is raised, and the combat-end poison secondaries resolve in it (CMB-007).
    /// </summary>
    public IReadOnlyList<CharacterController> OrderAtLastCombatEnd => _orderAtLastCombatEnd;
    public int CurrentInitiativeIndex => _currentInitiativeIndex;
    public int CurrentRound => _currentRound;
    public CharacterController CurrentCharacter => _currentCharacter;

#if UNITY_EDITOR
    /// <summary>For a static test that needs a creature whose turn it is (or was, when the fight ended) without a fight.</summary>
    internal void Harness_SetCurrentCharacter(CharacterController c) => _currentCharacter = c;
#endif

    /// <summary>
    /// The creature whose turn is still running after it left the initiative order during that turn (a summon slain by
    /// an AoO on its own move, by a reaction to its own attack, or in its end-of-turn check; grouped AI turns step 4,
    /// CRE-312), until the advance that ends the turn; null otherwise. <see cref="CurrentCharacter"/> is null meanwhile,
    /// and <see cref="CurrentInitiativeIndex"/> already holds the slot of the creature that acts next.
    /// </summary>
    public CharacterController VacatedTurnOwner => _vacatedTurnOwner;

    /// <summary>
    /// Whether the turn running now is <paramref name="character"/>'s: it is the current creature, or it left the order
    /// during its own turn and the turn has not advanced yet (<see cref="VacatedTurnOwner"/>). Reference checks only, so a
    /// creature destroyed at the end of the frame it left play in gets the same answer in that frame and later.
    /// </summary>
    public bool IsCurrentTurnOf(CharacterController character)
        => !ReferenceEquals(character, null)
           && (ReferenceEquals(_currentCharacter, character) || ReferenceEquals(_vacatedTurnOwner, character));
    public bool IsCombatActive => _combatActive;

    public event Action<CharacterController> OnTurnStarted;
    public event Action<int> OnNewRound;
    /// <summary>
    /// An initiative count was reached, before its creature's turn starts (<see cref="OnTurnStarted"/>), once per
    /// count per round, also when its creature is dead and its turn is skipped. Durations anchored to that creature
    /// tick here (PHB p.138, CMB-006; <see cref="TurnDurations"/>).
    /// </summary>
    public event Action<CharacterController> OnInitiativeCountReached;
    /// <summary>
    /// A creature left the initiative order (<see cref="RemoveFromInitiative"/>): (removed, heir). The durations it
    /// anchored should tick at the heir's count from now on, null meaning the round boundary (CMB-006,
    /// <see cref="TurnDurations.Reanchor"/>). The heir is the neighbouring count that keeps one tick per round: the next
    /// count if the removed one was not reached this round (null when it was the last), the next one if it was reached
    /// earlier this round, and the previous one if it is the current count (null when it was the first, which then
    /// loses one extra round).
    /// </summary>
    public event Action<CharacterController, CharacterController> OnInitiativeCountRemoved;
    public event Action OnCombatEnded;
    /// <summary>
    /// A creature that delayed takes its delayed turn in the round it delayed in (combat basics step 15, R3): the rest of
    /// the turn it began at its own count, so no turn-start event runs again (<see cref="OnTurnStarted"/> is not raised).
    /// A delayed turn taken in the next round starts as a normal turn through <see cref="OnTurnStarted"/>, with
    /// <see cref="CurrentTurnIsDelayed"/> set.
    /// </summary>
    public event Action<CharacterController> OnDelayedTurnResumed;
    /// <summary>
    /// A delaying creature's own count came up before it acted: the delayed action is lost and its regular turn starts
    /// (PHB p.160; raised just before <see cref="OnTurnStarted"/>).
    /// </summary>
    public event Action<CharacterController> OnDelayLost;
    /// <summary>
    /// (creature, round of the suspended turn): a creature that delayed in an earlier round and did not take its delayed
    /// turn in that round now starts a later turn (its own count came first, a lost delay, or its delayed turn is taken in
    /// the next round). The suspended turn ends first, so its end-of-turn effects run here (combat basics step 15 review,
    /// R3, PHB p.160), before that count is reached (<see cref="OnInitiativeCountReached"/>, where the new turn's
    /// concentration and durations start).
    /// </summary>
    public event Action<CharacterController, int> OnSuspendedTurnClosing;

    /// <summary>The running turn is a delayed turn (resumed or taken in the next round; combat basics step 15).</summary>
    public bool CurrentTurnIsDelayed => _currentTurnDelayed;

    /// <summary>Whether <paramref name="creature"/> is delaying now: it delayed and has not taken its delayed turn yet.</summary>
    public bool IsDelaying(CharacterController creature)
        => !ReferenceEquals(creature, null) && _pendingDelays.Exists(d => ReferenceEquals(d.Creature, creature));

    /// <summary>
    /// The creature <paramref name="creature"/> waits to act after while it delays (itself: its own next count), or null
    /// (not delaying, or the creature it named left the order and it now waits for the place before the next one).
    /// </summary>
    public CharacterController GetDelayTarget(CharacterController creature)
    {
        PendingDelay d = _pendingDelays.Find(x => ReferenceEquals(x.Creature, creature));
        return d != null ? d.ActAfter : null;
    }

    /// <summary>
    /// Starts a battle: one initiative roll per combatant (PHB p.136), the order sorted, and the first turn started at once.
    /// <paramref name="isAware"/> (null: everyone aware) says who was aware of its opponents at the battle start
    /// (GameManager.BattleStartAwareness, combat basics step 22b): when some but not all of the combatants are aware, a
    /// surprise round runs first as round 0, in which only the aware act (combat basics step 22c, CMB-028; PHB p.137-138,
    /// R7); otherwise round 1 starts at once. Only the aware roll before a surprise round, and that roll serves the regular
    /// rounds too; the unaware roll when it ends (<see cref="RollInitiativeForSurprised"/>; PHB p.133, DMG p.23).
    /// <paramref name="cannotAct"/> (null: everyone can act) names the creatures that cannot act at the battle start (the
    /// unconscious, GameManager.StartCombat): they are unaware and have no surprise-round turn, but they neither start nor
    /// block a surprise round (delegated RAW reading, 2026-12-20: "some but not all of the combatants" counts those who
    /// could act).
    /// </summary>
    public void StartCombat(
        List<CharacterController> pcs,
        List<CharacterController> npcs,
        Func<CharacterController, bool> isPCPredicate,
        IReadOnlyList<CharacterController> forcedFirstCharacters = null,
        Func<CharacterController, bool> isAware = null,
        Func<CharacterController, bool> cannotAct = null)
    {
        _initiativeOrder.Clear();
        _orderAtLastCombatEnd.Clear(); // only ever the order of the fight that just ended (CMB-007)
        _currentInitiativeIndex = 0;
        _currentRound = 0;
        _currentCharacter = null;
        _vacatedTurnOwner = null;
        _combatActive = true;
        ClearDelays();
        ClearSurpriseRound();
        _startedWithSurpriseRound = false;
        ResetCountReached();

        var combatants = new List<CharacterController>();
        if (pcs != null)
            combatants.AddRange(pcs.FindAll(IsEligibleCombatant));
        int pcCount = combatants.Count;
        if (npcs != null)
            combatants.AddRange(npcs.FindAll(IsEligibleCombatant));
        Func<CharacterController, bool> isPc = isPCPredicate ?? (c => combatants.IndexOf(c) < pcCount);

        // Before any roll: a surprise round leaves the unaware out of this first roll (PHB p.133).
        DecideSurpriseRound(combatants, isAware, cannotAct);
        _startedWithSurpriseRound = _surpriseRound;
        if (_surpriseRound)
        {
            _surprisedIsPC = isPc;
            _surprisedForcedFirst = forcedFirstCharacters;
        }

        foreach (CharacterController c in combatants)
        {
            if (_surprised.Contains(c))
                continue;
            InitiativeEntry entry = new InitiativeEntry(c, isPc(c));
            _initiativeOrder.Add(entry);
            Debug.Log($"[TurnService][Initiative] {entry}");
        }

        SortInitiativeOrder();
        ApplyForcedFirstOrdering(forcedFirstCharacters);

        if (_initiativeOrder.Count == 0)
        {
            EndCombat();
            return;
        }

        _currentRound = _surpriseRound ? 0 : 1;
        // Effects created while the round boundary is processed have no initiative count (CMB-006).
        TurnDurations.ClearCurrentAnchor();
        OnNewRound?.Invoke(_currentRound);

        Debug.Log("[TurnService][Initiative] ===== INITIATIVE ORDER =====");
        for (int i = 0; i < _initiativeOrder.Count; i++)
        {
            InitiativeEntry e = _initiativeOrder[i];
            string tag = GetInitiativeRoleLabel(e.Character);
            Debug.Log($"[TurnService][Initiative] #{i + 1}: [{tag}] {e}");
        }
        Debug.Log("[TurnService][Initiative] =============================");

        StartTurnAtCurrentIndex();
    }

    /// <summary>
    /// The surprise round (combat basics step 22c; PHB p.137: when some but not all combatants are aware, it comes before
    /// the regular rounds; none or all aware, none): round 0, so round 1 stays the first regular round and every
    /// round-numbered rule and script keeps its numbers. Sets <see cref="_surpriseRound"/> and fills
    /// <see cref="_surprised"/> with the unaware, or leaves both empty.
    /// </summary>
    private void DecideSurpriseRound(List<CharacterController> combatants, Func<CharacterController, bool> isAware,
        Func<CharacterController, bool> cannotAct)
    {
        if (isAware == null)
            return;
        int aware = 0, unawareAbleToAct = 0;
        foreach (CharacterController c in combatants)
        {
            if (isAware(c))
            {
                aware++;
                continue;
            }
            _surprised.Add(c);
            // An unaware creature that cannot act anyway (unconscious) does not make a surprise round (2026-12-20).
            if (cannotAct == null || !cannotAct(c))
                unawareAbleToAct++;
        }
        if (aware > 0 && unawareAbleToAct > 0)
            _surpriseRound = true;
        else
            _surprised.Clear();
    }

    /// <summary>
    /// The surprise round is over: the living creatures that were unaware at the battle start roll initiative, before the
    /// first regular round (PHB p.133 step 3; DMG p.23), with the modifier they have now, so what the surprise round did to
    /// them counts (deafened, entangled, Dexterity damage). Each joins the order by its total, then its modifier, then a
    /// coin flip, as in <see cref="SortInitiativeOrder"/>; the aware keep their counts, delayed and readied ones included.
    /// </summary>
    private void RollInitiativeForSurprised()
    {
        var rolled = new List<InitiativeEntry>();
        foreach (CharacterController c in _surprised)
        {
            if (GetInitiative(c) != null)
                continue;
            if (!IsEligibleCombatant(c))
            {
                WaitForOwnCountInsteadOf(c);
                continue;
            }
            var entry = new InitiativeEntry(c, _surprisedIsPC != null && _surprisedIsPC(c));
            rolled.Add(entry);
            Debug.Log($"[TurnService][Initiative] After the surprise round: {entry}");
        }

        int from = 0;
        IReadOnlyList<CharacterController> forced = _surprisedForcedFirst;
        if (forced != null)
        {
            // The forced order (test presets and scenarios): each goes right after the creature forced before it.
            foreach (CharacterController c in forced)
            {
                InitiativeEntry entry = rolled.Find(e => ReferenceEquals(e.Character, c));
                if (entry != null)
                {
                    rolled.Remove(entry);
                    _initiativeOrder.Insert(from, entry);
                }
                from = Mathf.Max(from, _initiativeOrder.FindIndex(e => ReferenceEquals(e.Character, c)) + 1);
            }
        }

        foreach (InitiativeEntry entry in rolled)
        {
            int at = from;
            while (at < _initiativeOrder.Count && CompareInitiative(entry, _initiativeOrder[at]) > 0)
                at++;
            _initiativeOrder.Insert(at, entry);
        }
    }

    public void SortInitiativeOrder() => _initiativeOrder.Sort(CompareInitiative);

    /// <summary>Negative when <paramref name="a"/> acts before <paramref name="b"/>: total, then modifier, then a coin flip (PHB p.136).</summary>
    private static int CompareInitiative(InitiativeEntry a, InitiativeEntry b)
    {
        int cmp = b.Total.CompareTo(a.Total);
        if (cmp != 0) return cmp;

        cmp = b.Modifier.CompareTo(a.Modifier);
        if (cmp != 0) return cmp;

        return UnityEngine.Random.Range(0, 2) == 0 ? -1 : 1;
    }

    private void ApplyForcedFirstOrdering(IReadOnlyList<CharacterController> forcedFirstCharacters)
    {
        if (forcedFirstCharacters == null || forcedFirstCharacters.Count == 0 || _initiativeOrder.Count == 0)
            return;

        List<InitiativeEntry> forcedEntries = new List<InitiativeEntry>();

        for (int i = 0; i < forcedFirstCharacters.Count; i++)
        {
            CharacterController forcedCharacter = forcedFirstCharacters[i];
            if (!IsEligibleCombatant(forcedCharacter))
                continue;

            int index = _initiativeOrder.FindIndex(e => e.Character == forcedCharacter);
            if (index < 0)
                continue;

            InitiativeEntry entry = _initiativeOrder[index];
            _initiativeOrder.RemoveAt(index);
            forcedEntries.Add(entry);
        }

        if (forcedEntries.Count == 0)
            return;

        _initiativeOrder.InsertRange(0, forcedEntries);
        _currentInitiativeIndex = 0;

        List<string> forcedNames = new List<string>();
        for (int i = 0; i < forcedEntries.Count; i++)
        {
            string name = forcedEntries[i].Character != null && forcedEntries[i].Character.Stats != null
                ? forcedEntries[i].Character.Stats.CharacterName
                : "<null>";
            forcedNames.Add(name);
        }

        Debug.Log($"[TurnService][Initiative] Forced first order applied: {string.Join(", ", forcedNames)}");
    }

    public void StartTurnAtCurrentIndex()
    {
        Debug.Log($"[TurnService][Flow] StartTurnAtCurrentIndex ENTER | combatActive={_combatActive} | initiativeCount={_initiativeOrder.Count} | index={_currentInitiativeIndex} | round={_currentRound}");

        if (!_combatActive)
        {
            Debug.Log("[TurnService][Flow] EARLY RETURN | reason=combat inactive");
            return;
        }

        if (_initiativeOrder.Count == 0 && !_surpriseRound)
        {
            Debug.Log("[TurnService][Flow] No initiative entries remain; ending combat.");
            EndCombat();
            return;
        }

        int attempts = 0;
        // During the surprise round the loop always reaches its end, where the unaware join the order.
        while (attempts < _initiativeOrder.Count || _surpriseRound)
        {
            if (_currentInitiativeIndex >= _initiativeOrder.Count)
            {
                // A delayer whose named creature, the last of the order, left acts at the end of the round (combat basics
                // step 15 review): it now stands last, at the index.
                if (FireDelaysAtRoundEnd())
                    continue; // the pending delays shrank, so the loop stays bounded
                _currentInitiativeIndex = 0;
                // The surprise round ends with its last count: the unaware roll initiative now (PHB p.133), then round 1,
                // the first regular round, begins and they take their first turns in it (PHB p.137, R7).
                if (_surpriseRound)
                {
                    RollInitiativeForSurprised();
                    attempts = 0;
                }
                ClearSurpriseRound();
                if (_initiativeOrder.Count == 0)
                    break; // nobody is left to act
                _currentRound++;
                TurnDurations.ClearCurrentAnchor();
                OnNewRound?.Invoke(_currentRound);
                // A round-boundary removal (an expired summon, synchronous since CRE-312) can empty the order (and so end
                // the fight, RemoveFromInitiative): there is no turn left to start.
                if (!_combatActive || _initiativeOrder.Count == 0)
                    return;
            }

            InitiativeEntry entry = _initiativeOrder[_currentInitiativeIndex];
            // A delayer whose named creature left the order acts just before the creature that followed it (combat basics
            // step 15 review): it now stands at this index.
            if (FireDelaysBefore(entry))
                continue; // the pending delays shrank, so the loop stays bounded
            // The entries after this count, in order: if a tick at this count (a duration, a poison secondary,
            // concentration) takes this count's creature out of play, synchronously since CRE-312, the first of them still
            // in the order is the creature that now comes next, and nobody is skipped.
            List<InitiativeEntry> following = _initiativeOrder.GetRange(_currentInitiativeIndex + 1, _initiativeOrder.Count - _currentInitiativeIndex - 1);
            // A creature that delayed in an earlier round and did not take its delayed turn then starts a later turn here:
            // the suspended turn ends first, before this count is reached (combat basics step 15 review, R3).
            bool resumesHere = entry.DelayedTurnNext && entry.DelayedFromRound == _currentRound;
            if (entry.TurnEndPending && !resumesHere && entry.SuspendedTurnRound < _currentRound)
            {
                entry.TurnEndPending = false;
                if (entry.Character != null)
                    OnSuspendedTurnClosing?.Invoke(entry.Character, entry.SuspendedTurnRound);
                if (!_combatActive || _initiativeOrder.Count == 0)
                    return;
            }
            if (_initiativeOrder.IndexOf(entry) >= 0)
                ReachInitiativeCount(entry);
            // An order emptied at this count ends the fight, except in the surprise round, where the unaware still join it.
            if (!_combatActive || (_initiativeOrder.Count == 0 && !_surpriseRound))
                return;
            int at = _initiativeOrder.IndexOf(entry);
            if (at < 0)
            {
                _currentInitiativeIndex = _initiativeOrder.Count; // none of the following is left: the round wraps
                foreach (InitiativeEntry next in following)
                {
                    int nextAt = _initiativeOrder.IndexOf(next);
                    if (nextAt >= 0)
                    {
                        _currentInitiativeIndex = nextAt;
                        break;
                    }
                }
                continue; // the removal shortened the order, so the loop stays bounded
            }
            _currentInitiativeIndex = at; // an earlier entry removed at this count shifted it

            if (IsEligibleCombatant(entry.Character))
            {
                _currentCharacter = entry.Character;
                _vacatedTurnOwner = null;
                // A delaying creature whose own count comes up before it acted loses the delayed action and takes its
                // regular turn (PHB p.160: it may delay again).
                bool lost = TakePendingDelay(entry.Character) != null;
                bool delayedTurn = entry.DelayedTurnNext;
                bool resumes = delayedTurn && entry.DelayedFromRound == _currentRound;
                entry.DelayedTurnNext = false;
                entry.DelayedFromRound = -1;
                // A resumed turn is the suspended turn itself: its end runs the end-of-turn effects as usual.
                if (resumes)
                    entry.TurnEndPending = false;
                _currentTurnDelayed = delayedTurn;
                if (lost)
                    OnDelayLost?.Invoke(_currentCharacter);
                if (resumes)
                    OnDelayedTurnResumed?.Invoke(_currentCharacter);
                else
                    OnTurnStarted?.Invoke(_currentCharacter);
                return;
            }

            // A creature that cannot act still passes its count: whoever delayed to act after it acts now (combat basics
            // step 15), and a dead delayer's wait ends.
            TakePendingDelay(entry.Character);
            entry.DelayedTurnNext = false;
            entry.TurnEndPending = false; // a dead creature's suspended turn has nothing left to end
            if (FireDelaysAfter(entry.Character))
            {
                _currentInitiativeIndex++;
                continue; // the delayer stands at the next index; the order grew by none (a move), so the loop stays bounded
            }

            _currentInitiativeIndex++;
            attempts++;
        }

        EndCombat();
    }

    /// <summary>
    /// Makes <paramref name="entry"/>'s count the current one for new durations and raises
    /// <see cref="OnInitiativeCountReached"/> the first time this round (CMB-006).
    /// </summary>
    private void ReachInitiativeCount(InitiativeEntry entry)
    {
        if (entry == null)
            return;

        TurnDurations.SetCurrentAnchor(entry.Character);
        // Once per entry per round: a delayed creature's entry reached again at its new count in the round it delayed in
        // ticks nothing twice (combat basics step 15, R3).
        if (entry.LastReachedRound == _currentRound)
        {
            _lastCountReachedEntry = entry;
            _lastCountReachedRound = _currentRound;
            return;
        }

        entry.LastReachedRound = _currentRound;
        _lastCountReachedEntry = entry;
        _lastCountReachedRound = _currentRound;
        if (entry.Character != null)
            OnInitiativeCountReached?.Invoke(entry.Character);
    }

    private void ResetCountReached()
    {
        _lastCountReachedEntry = null;
        _lastCountReachedRound = -1;
        TurnDurations.ClearCurrentAnchor();
    }

    public void EndTurn()
    {
        if (!_combatActive)
            return;

        AdvanceToNextTurn();
    }

    public void AdvanceToNextTurn()
    {
        if (!_combatActive)
            return;

        // The creatures that delayed to act after the ending creature act next, right after its count (combat basics step
        // 15, PHB p.160). A creature that has just delayed itself has not acted: those waiting for it keep waiting.
        CharacterController ending = !ReferenceEquals(_vacatedTurnOwner, null) ? _vacatedTurnOwner : _currentCharacter;
        _currentTurnDelayed = false;
        if (ending != null && !IsDelaying(ending))
            FireDelaysAfter(ending);

        // A creature that left the order during its own turn already handed its slot to the next creature (CRE-312).
        if (!ReferenceEquals(_vacatedTurnOwner, null))
            _vacatedTurnOwner = null;
        else
            _currentInitiativeIndex++;
        StartTurnAtCurrentIndex();
    }

    // ── Delay (combat basics step 15, PHB p.160, design choice D2, reading R3) ─────────────────────────────────────────

    /// <summary>
    /// <paramref name="creature"/>, whose turn it is and which has taken no action, delays: it will act right after
    /// <paramref name="actAfter"/>'s turn (this round when that creature comes later, the next round when it already acted;
    /// <paramref name="creature"/> itself: not before its own next count, where the delayed action is lost). In the surprise
    /// round it may name an unaware creature, whose first turn is in round 1 (<see cref="Surprised"/>). Its entry and
    /// roll stay at its own count while it waits. The caller ends the turn without its end-of-turn events (those come at
    /// the end of the delayed turn). False when it is not the creature's turn or <paramref name="actAfter"/> is neither
    /// in the order nor surprised.
    /// </summary>
    public bool BeginDelay(CharacterController creature, CharacterController actAfter)
    {
        if (!_combatActive || creature == null || !ReferenceEquals(_currentCharacter, creature))
            return false;
        if (actAfter == null || (GetInitiative(actAfter) == null && !IsSurprised(actAfter)) || GetInitiative(creature) == null)
            return false;
        TakePendingDelay(creature);
        _pendingDelays.Add(new PendingDelay { Creature = creature, ActAfter = actAfter, Round = _currentRound });
        // Its turn is suspended: the end-of-turn effects come at the end of its delayed turn, or before its next turn starts.
        InitiativeEntry own = GetInitiative(creature);
        own.TurnEndPending = true;
        own.SuspendedTurnRound = _currentRound;
        string name = creature.Stats != null ? creature.Stats.CharacterName : creature.name;
        string after = actAfter.Stats != null ? actAfter.Stats.CharacterName : actAfter.name;
        Debug.Log($"[TurnService][Delay] {name} delays to act after {(ReferenceEquals(actAfter, creature) ? "its own next count" : after)} (round {_currentRound}).");
        return true;
    }

    /// <summary>
    /// Moves <paramref name="combatant"/>'s entry to just after (or before) <paramref name="anchor"/>'s, keeping the entry
    /// and its roll and modifier (no new d20, unlike <see cref="AddToInitiative"/>); its total becomes the anchor's count
    /// (PHB p.160: the new initiative result is the count it acts on). The durations anchored to its old count stay there:
    /// they pass to the neighbouring count, as for a removal (<see cref="OnInitiativeCountRemoved"/>, R3). For Delay (step
    /// 15) and Ready (step 16, which moves the creature before the trigger's creature). Refused (false) for the creature
    /// whose turn is running, a missing entry or the same creature as its anchor.
    /// </summary>
    public bool MoveInInitiative(CharacterController combatant, CharacterController anchor, bool after)
    {
        if (combatant == null || anchor == null || ReferenceEquals(combatant, anchor))
            return false;
        if (ReferenceEquals(combatant, _currentCharacter) || ReferenceEquals(combatant, _vacatedTurnOwner))
            return false;
        return MoveEntry(combatant, anchor, after);
    }

    /// <summary>
    /// <see cref="MoveInInitiative"/> without the running-turn guard: a fired delay moves a creature whose turn is
    /// suspended, which can still be the last turn's creature while a creature that cannot act passes its count.
    /// </summary>
    private bool MoveEntry(CharacterController combatant, CharacterController anchor, bool after)
    {
        if (combatant == null || anchor == null || ReferenceEquals(combatant, anchor))
            return false;
        int index = _initiativeOrder.FindIndex(e => ReferenceEquals(e.Character, combatant));
        if (index < 0 || _initiativeOrder.FindIndex(e => ReferenceEquals(e.Character, anchor)) < 0)
            return false;

        InitiativeEntry moved = _initiativeOrder[index];
        CharacterController durationHeir = GetDurationHeir(index);
        _initiativeOrder.RemoveAt(index);
        if (index < _currentInitiativeIndex)
            _currentInitiativeIndex--;
        OnInitiativeCountRemoved?.Invoke(combatant, durationHeir);

        int anchorIndex = _initiativeOrder.FindIndex(e => ReferenceEquals(e.Character, anchor));
        InitiativeEntry anchorEntry = _initiativeOrder[anchorIndex];
        int insertIdx = after ? anchorIndex + 1 : anchorIndex;
        moved.Total = anchorEntry.Total;
        _initiativeOrder.Insert(insertIdx, moved);
        // As AddToInitiative: during a vacated turn (CRE-312) the index holds the next creature, which has not acted.
        if (insertIdx < _currentInitiativeIndex
            || (insertIdx == _currentInitiativeIndex && ReferenceEquals(_vacatedTurnOwner, null)))
            _currentInitiativeIndex++;

        string name = combatant.Stats != null ? combatant.Stats.CharacterName : combatant.name;
        string anchorName = anchor.Stats != null ? anchor.Stats.CharacterName : anchor.name;
        Debug.Log($"[TurnService][Initiative] Moved {name} {(after ? "after" : "before")} {anchorName}: count {moved.Total} (d20={moved.Roll} kept), position {insertIdx + 1}.");
        return true;
    }

    /// <summary>
    /// The delayers waiting for the place just before <paramref name="entry"/>'s creature (the creature they named left the
    /// order, <see cref="RemoveFromInitiative"/>; combat basics step 15 review), once their round has come, move to just
    /// before it, in the order they delayed, and their next turn is the delayed turn; the index then holds the first of
    /// them. A delayer that is itself that creature takes its delayed turn at its own place (it named the creature just
    /// before it). A delayer that can no longer act is dropped. True when the index now holds another entry or a delayer
    /// was marked, so the caller looks at the index again.
    /// </summary>
    private bool FireDelaysBefore(InitiativeEntry entry)
    {
        if (entry == null || entry.Character == null || _pendingDelays.Count == 0)
            return false;
        CharacterController anchor = entry.Character;
        InitiativeEntry first = null;
        bool any = false;
        for (int i = 0; i < _pendingDelays.Count; i++)
        {
            PendingDelay d = _pendingDelays[i];
            if (!ReferenceEquals(d.ActBefore, anchor) || _currentRound < d.ActBeforeRound)
                continue;
            _pendingDelays.RemoveAt(i);
            i--;
            any = true;
            InitiativeEntry moved = GetInitiative(d.Creature);
            if (moved == null)
                continue;
            if (!IsEligibleCombatant(d.Creature))
            {
                moved.TurnEndPending = false;
                continue;
            }
            if (!ReferenceEquals(d.Creature, anchor) && !MoveEntry(d.Creature, anchor, after: false))
                continue;
            moved.DelayedTurnNext = true;
            moved.DelayedFromRound = d.Round;
            first ??= moved;
        }
        if (first != null)
        {
            int at = _initiativeOrder.IndexOf(first);
            if (at >= 0)
                _currentInitiativeIndex = at;
        }
        return any;
    }

    /// <summary>
    /// The round's last turn has ended: the delayers waiting for the end of this round (the last creature of the order,
    /// which they named, left it; <see cref="RemoveFromInitiative"/>, combat basics step 15 review) move to the end of the
    /// order, in the order they delayed, and their next turn is the delayed turn; the index then holds the first of them.
    /// A delayer that can no longer act is dropped. True when any pending delay was taken.
    /// </summary>
    private bool FireDelaysAtRoundEnd()
    {
        if (_pendingDelays.Count == 0 || _initiativeOrder.Count == 0)
            return false;
        InitiativeEntry first = null;
        bool any = false;
        for (int i = 0; i < _pendingDelays.Count; i++)
        {
            PendingDelay d = _pendingDelays[i];
            if (d.ActAtRoundEnd < 0 || d.ActAtRoundEnd > _currentRound)
                continue;
            _pendingDelays.RemoveAt(i);
            i--;
            any = true;
            InitiativeEntry moved = GetInitiative(d.Creature);
            if (moved == null)
                continue;
            if (!IsEligibleCombatant(d.Creature))
            {
                moved.TurnEndPending = false;
                continue;
            }
            CharacterController last = _initiativeOrder[_initiativeOrder.Count - 1].Character;
            if (!ReferenceEquals(last, d.Creature) && !MoveEntry(d.Creature, last, after: true))
                continue;
            moved.DelayedTurnNext = true;
            moved.DelayedFromRound = d.Round;
            first ??= moved;
        }
        if (first != null)
        {
            int at = _initiativeOrder.IndexOf(first);
            if (at >= 0)
                _currentInitiativeIndex = at;
        }
        return any;
    }

    /// <summary>
    /// The creatures that delayed to act after <paramref name="anchor"/> move to just after it, in the order they delayed,
    /// and their next turn is the delayed turn. A delayer that can no longer act is dropped. True when any moved.
    /// </summary>
    private bool FireDelaysAfter(CharacterController anchor)
    {
        if (anchor == null || _pendingDelays.Count == 0)
            return false;
        bool any = false;
        CharacterController after = anchor;
        for (int i = 0; i < _pendingDelays.Count; i++)
        {
            PendingDelay d = _pendingDelays[i];
            if (ReferenceEquals(d.Creature, anchor) || ReferenceEquals(d.ActAfter, d.Creature))
                continue;
            if (!ReferenceEquals(d.ActAfter, anchor))
                continue; // waiting for another creature, or for the place before one (FireDelaysBefore)
            _pendingDelays.RemoveAt(i);
            i--;
            InitiativeEntry entry = GetInitiative(d.Creature);
            if (entry == null)
                continue;
            if (!IsEligibleCombatant(d.Creature))
            {
                entry.TurnEndPending = false;
                continue;
            }

            // The anchor left the order during its own turn (a vacated turn, CRE-312): the delayer goes just before the
            // creature that now comes next (at the end of the order when the round wraps).
            bool placed;
            if (GetInitiative(after) != null)
                placed = MoveEntry(d.Creature, after, after: true);
            else if (_currentInitiativeIndex < _initiativeOrder.Count)
            {
                CharacterController next = _initiativeOrder[_currentInitiativeIndex].Character;
                placed = ReferenceEquals(next, d.Creature) || MoveEntry(d.Creature, next, after: false);
            }
            else
            {
                CharacterController last = _initiativeOrder[_initiativeOrder.Count - 1].Character;
                placed = ReferenceEquals(last, d.Creature) || MoveEntry(d.Creature, last, after: true);
            }
            if (!placed)
                continue;
            entry.DelayedTurnNext = true;
            entry.DelayedFromRound = d.Round;
            after = d.Creature;
            any = true;
        }
        return any;
    }

    /// <summary>
    /// The surprised <paramref name="gone"/> left or died before it rolled initiative, so it has no place in the order to
    /// keep: whoever delayed to act after it waits for its own next count instead.
    /// </summary>
    private void WaitForOwnCountInsteadOf(CharacterController gone)
    {
        foreach (PendingDelay d in _pendingDelays)
            if (ReferenceEquals(d.ActAfter, gone))
                d.ActAfter = d.Creature;
    }

    private PendingDelay TakePendingDelay(CharacterController creature)
    {
        int i = _pendingDelays.FindIndex(d => ReferenceEquals(d.Creature, creature));
        if (i < 0)
            return null;
        PendingDelay d = _pendingDelays[i];
        _pendingDelays.RemoveAt(i);
        return d;
    }

    /// <summary>Ends the surprise round's state (its last count passed, the battle ended or the order was reset).</summary>
    private void ClearSurpriseRound()
    {
        _surpriseRound = false;
        _surprised.Clear();
        _surprisedIsPC = null;
        _surprisedForcedFirst = null;
    }

    private void ClearDelays()
    {
        _pendingDelays.Clear();
        _currentTurnDelayed = false;
        foreach (InitiativeEntry e in _initiativeOrder)
        {
            if (e == null)
                continue;
            e.DelayedTurnNext = false;
            e.DelayedFromRound = -1;
            e.TurnEndPending = false;
            e.SuspendedTurnRound = -1;
        }
    }

    public void EndCombat()
    {
        Debug.Log($"[TurnService][Flow] EndCombat ENTER | combatActive={_combatActive} | initiativeCount={_initiativeOrder.Count} | currentRound={_currentRound}");
        _combatActive = false;
        _currentCharacter = null;
        _vacatedTurnOwner = null;
        ClearDelays();
        ClearSurpriseRound();
        _orderAtLastCombatEnd.Clear();
        foreach (InitiativeEntry entry in _initiativeOrder)
            if (entry != null && entry.Character != null)
                _orderAtLastCombatEnd.Add(entry.Character);
        _initiativeOrder.Clear();
        _currentInitiativeIndex = 0;
        ResetCountReached();
        Debug.Log("[TurnService][Flow] EndCombat invoking OnCombatEnded event.");
        OnCombatEnded?.Invoke();
        Debug.Log("[TurnService][Flow] EndCombat EXIT");
    }

    /// <summary>
    /// Force-clear initiative/combat state without emitting OnCombatEnded.
    /// Used by encounter-loop reset paths after loot/rest to avoid stale turn state.
    /// </summary>
    public void ForceResetWithoutCallbacks(string context)
    {
        string safeContext = string.IsNullOrWhiteSpace(context) ? "unspecified" : context;
        Debug.Log($"[TurnService][Flow] ForceResetWithoutCallbacks | context={safeContext} | active={_combatActive} | initiativeCount={_initiativeOrder.Count} | round={_currentRound}");

        _combatActive = false;
        _currentCharacter = null;
        _vacatedTurnOwner = null;
        ClearDelays();
        ClearSurpriseRound();
        _startedWithSurpriseRound = false;
        _initiativeOrder.Clear();
        _orderAtLastCombatEnd.Clear(); // a reset fight leaves no order for the combat-end poison secondaries (CMB-007)
        _currentInitiativeIndex = 0;
        _currentRound = 0;
        ResetCountReached();
    }

    public void AddToInitiative(CharacterController combatant, bool isPC, CharacterController insertAfter = null)
    {
        if (combatant == null || combatant.Stats == null)
            return;

        InitiativeEntry entry = new InitiativeEntry(combatant, isPC);
        int insertIdx = ResolveInsertIndex(entry, insertAfter);

        _initiativeOrder.Insert(insertIdx, entry);
        // During a vacated turn (CRE-312) the index already holds the next creature, which has not acted: one inserted at
        // that index comes before it and acts next, so the index stays.
        if (insertIdx < _currentInitiativeIndex
            || (insertIdx == _currentInitiativeIndex && ReferenceEquals(_vacatedTurnOwner, null)))
            _currentInitiativeIndex++;

        Debug.Log($"[TurnService][Initiative] Added {combatant.Stats.CharacterName} at position {insertIdx + 1}: {entry.Total}");
    }

    public bool RemoveFromInitiative(CharacterController combatant)
    {
        if (combatant == null)
            return false;

        int index = _initiativeOrder.FindIndex(e => e.Character == combatant);
        if (index < 0)
        {
            // It may leave before it ever rolled initiative.
            if (!_surprised.Remove(combatant))
                return false;
            WaitForOwnCountInsteadOf(combatant);
            return true;
        }

        CharacterController durationHeir = GetDurationHeir(index);
        // The creature whose turn it is leaves during that turn (a summon slain by an AoO on its own move, by a reaction
        // to its own attack, or dying in its end-of-turn check; grouped AI turns step 4, CRE-312): the next creature now
        // fills its slot, so the index stays on it (on Count at the last slot, so the round wraps) and the turn is marked
        // vacated (VacatedTurnOwner): the AdvanceToNextTurn that ends the turn starts that creature without stepping past
        // it. Further removals in the same turn keep the rules below, which hold because the index now points at a
        // creature that has not acted yet (a removal of that one lets the next slide in). A removal at the round boundary
        // (TickSummonDurations, index already 0 and the turn's creature another) is neither case.
        bool vacated = !ReferenceEquals(_vacatedTurnOwner, null);
        bool removingCurrentTurn = !vacated && index == _currentInitiativeIndex && ReferenceEquals(_currentCharacter, combatant);
        // The round of the leaving creature's next turn end: this round when its turn runs now or its count has not come
        // yet, else the next round (combat basics step 15 review: the place a delayer chose after it).
        InitiativeEntry leaving = _initiativeOrder[index];
        bool turnNowOrLater = ReferenceEquals(_currentCharacter, combatant) || ReferenceEquals(_vacatedTurnOwner, combatant)
                              || leaving.LastReachedRound != _currentRound;
        int leavingRound = turnNowOrLater ? _currentRound : _currentRound + 1;
        _initiativeOrder.RemoveAt(index);
        // A delayer that leaves stops waiting. Those that waited for it keep the place they chose (PHB p.160: the delayer
        // picks the count it acts on): they act just before the creature that followed it, in the round the leaver would
        // have acted in, or at the end of that round when it was the last (combat basics step 15 review, reading (3)).
        TakePendingDelay(combatant);
        if (_initiativeOrder.Count > 0)
        {
            // The last of the order leaves: its place is the end of its round.
            bool wasLast = index >= _initiativeOrder.Count;
            CharacterController successor = wasLast ? null : _initiativeOrder[index].Character;
            foreach (PendingDelay d in _pendingDelays)
            {
                bool waitedAfter = ReferenceEquals(d.ActAfter, combatant);
                bool waitedBefore = ReferenceEquals(d.ActBefore, combatant);
                if (!waitedAfter && !waitedBefore)
                    continue;
                int round = waitedAfter ? leavingRound : d.ActBeforeRound;
                d.ActAfter = null;
                d.ActBefore = successor;
                d.ActBeforeRound = wasLast ? 0 : round;
                d.ActAtRoundEnd = wasLast ? round : -1;
            }
        }
        OnInitiativeCountRemoved?.Invoke(combatant, durationHeir);

        if (removingCurrentTurn)
            _vacatedTurnOwner = combatant;
        else if (index < _currentInitiativeIndex)
            _currentInitiativeIndex = Mathf.Max(0, _currentInitiativeIndex - 1);
        else if (!vacated && _currentInitiativeIndex >= _initiativeOrder.Count)
            _currentInitiativeIndex = 0;

        if (_currentCharacter == combatant)
            _currentCharacter = null;

        // In the surprise round the unaware are still to join the order, at its end.
        if (_initiativeOrder.Count == 0 && _combatActive && !_surpriseRound)
            EndCombat();

        return true;
    }

    /// <summary>
    /// The creature whose count takes over the durations anchored to the entry at <paramref name="index"/> when it
    /// leaves the order (CMB-006; see <see cref="OnInitiativeCountRemoved"/>).
    /// </summary>
    private CharacterController GetDurationHeir(int index)
    {
        InitiativeEntry removed = _initiativeOrder[index];
        bool isCurrentCount = index == _currentInitiativeIndex
            && ReferenceEquals(removed, _lastCountReachedEntry) && _lastCountReachedRound == _currentRound;

        if (isCurrentCount)
            return index > 0 ? _initiativeOrder[index - 1].Character : null;

        // Reached earlier this round (the next count was reached too) or not yet reached (nor is the next count): the
        // next count ticks once more before the removed count would have come up again.
        return index + 1 < _initiativeOrder.Count ? _initiativeOrder[index + 1].Character : null;
    }

    public InitiativeEntry GetInitiative(CharacterController character)
    {
        if (character == null)
            return null;

        return _initiativeOrder.Find(e => e.Character == character);
    }

    public CharacterController GetNextCharacter()
    {
        if (_initiativeOrder.Count == 0)
            return null;

        // After a vacated turn (CRE-312) the index already holds the creature that acts next.
        int index = ReferenceEquals(_vacatedTurnOwner, null) ? _currentInitiativeIndex + 1 : _currentInitiativeIndex;
        if (index >= _initiativeOrder.Count)
            index = 0;

        int attempts = 0;
        while (attempts < _initiativeOrder.Count)
        {
            InitiativeEntry entry = _initiativeOrder[index];
            if (IsEligibleCombatant(entry.Character))
                return entry.Character;

            index++;
            if (index >= _initiativeOrder.Count)
                index = 0;
            attempts++;
        }

        return null;
    }

    public bool IsCharactersTurn(CharacterController character)
    {
        return character != null && character == _currentCharacter;
    }

    public bool HasInitiativeEntries()
    {
        bool hasEntries = _initiativeOrder.Count > 0;
        Debug.Log($"[TurnService][Flow] HasInitiativeEntries -> {hasEntries} (count={_initiativeOrder.Count})");
        return hasEntries;
    }

    public string GetInitiativeOrderString()
    {
        if (_initiativeOrder.Count == 0)
            return "No combatants";

        List<string> parts = new List<string>();
        for (int i = 0; i < _initiativeOrder.Count; i++)
        {
            InitiativeEntry e = _initiativeOrder[i];
            string name = e.Character != null && e.Character.Stats != null ? e.Character.Stats.CharacterName : "<null>";
            string tag = GetInitiativeIcon(e.Character);
            parts.Add($"{tag}{name}({e.Total})");
        }

        return string.Join(" → ", parts);
    }

    private const string UnseenColorHex = "#BBBBBB";

    /// <summary>The strip as the player reads it: under fair information it names whom the party sees (PartyView.StripName).</summary>
    public string GetInitiativeDisplayString()
    {
        if (_initiativeOrder.Count == 0)
            return string.Empty;

        List<string> parts = new List<string>();
        for (int i = 0; i < _initiativeOrder.Count; i++)
        {
            InitiativeEntry e = _initiativeOrder[i];
            string known = PartyView.StripName(e.Character); // null: dead, or the party does not know of it
            if (known == null)
                continue;

            bool named = known != PartyView.UnseenName;
            string color = named ? GetInitiativeColorHex(e.Character) : UnseenColorHex;
            string name = named ? GetInitiativeIcon(e.Character) + known : known;
            if (named && IsDelaying(e.Character))
                name += " (delaying)"; // combat basics step 15
            // No marker while the turn's creature has left the order (CRE-312): the index already holds the next one.
            if (i == _currentInitiativeIndex && ReferenceEquals(_vacatedTurnOwner, null))
                parts.Add($"<color=#FFDD44><b>▶{name}</b></color>");
            else
                parts.Add($"<color={color}>{name}</color>");
        }

        string strip = (IsSurpriseRound ? "SURPRISE ROUND | Init: " : "Init: ") + string.Join(" → ", parts);
        // The unaware have no initiative count yet (combat basics step 22c): they are listed apart.
        List<string> surprised = _surprised.FindAll(c => PartyView.StripName(c) != null)
            .ConvertAll(c => PartyView.StripName(c) is string known && known != PartyView.UnseenName
                ? $"<color={GetInitiativeColorHex(c)}>{GetInitiativeIcon(c)}{known}</color>"
                : $"<color={UnseenColorHex}>{PartyView.UnseenName}</color>");
        return surprised.Count == 0 ? strip : strip + " | Surprised: " + string.Join(", ", surprised);
    }

    private static string GetInitiativeRoleLabel(CharacterController character)
    {
        if (character == null)
            return "Unknown";

        if (character.Team == CharacterTeam.Player)
            return character.IsControllable ? "Player-Controlled Ally" : "AI Ally";

        if (character.Team == CharacterTeam.Enemy)
            return character.IsControllable ? "Player-Controlled Enemy" : "Enemy AI";

        return character.IsControllable ? "Player-Controlled Neutral" : "Neutral";
    }

    private static string GetInitiativeIcon(CharacterController character)
    {
        if (character == null)
            return "•";

        if (character.Team == CharacterTeam.Player)
            return character.IsControllable ? "🟦" : "🟩";

        if (character.Team == CharacterTeam.Enemy)
            return character.IsControllable ? "🟧" : "🟥";

        return "⬜";
    }

    private static string GetInitiativeColorHex(CharacterController character)
    {
        if (character == null)
            return "#CCCCCC";

        if (character.Team == CharacterTeam.Player)
            return character.IsControllable ? "#66B3FF" : "#77EE99";

        if (character.Team == CharacterTeam.Enemy)
            return character.IsControllable ? "#FFB366" : "#FF6666";

        return "#CCCCCC";
    }

    private static bool IsEligibleCombatant(CharacterController combatant)
    {
        return combatant != null && combatant.Stats != null && !combatant.Stats.IsDead;
    }

    private int ResolveInsertIndex(InitiativeEntry entry, CharacterController insertAfter)
    {
        int insertIdx = -1;

        if (insertAfter != null)
        {
            int anchorIdx = _initiativeOrder.FindIndex(e => e.Character == insertAfter);
            if (anchorIdx >= 0)
            {
                InitiativeEntry anchor = _initiativeOrder[anchorIdx];
                entry.Roll = anchor.Roll;
                entry.Modifier = anchor.Modifier;
                entry.Total = anchor.Total;

                insertIdx = anchorIdx + 1;
                while (insertIdx < _initiativeOrder.Count)
                {
                    InitiativeEntry e = _initiativeOrder[insertIdx];
                    if (e.Total != entry.Total || e.Character == insertAfter)
                        break;

                    insertIdx++;
                }
            }
        }

        if (insertIdx >= 0)
            return insertIdx;

        insertIdx = 0;
        while (insertIdx < _initiativeOrder.Count)
        {
            InitiativeEntry current = _initiativeOrder[insertIdx];
            if (entry.Total > current.Total)
                break;
            if (entry.Total == current.Total && entry.Modifier > current.Modifier)
                break;
            insertIdx++;
        }

        return insertIdx;
    }
}
