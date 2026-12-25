// ============================================================================
// SightRecorder.cs: where creatures saw each other last
//
// Batch 17 step 6 (docs/designs/fair_sight_batch17.md; readings DR8 and R12 of the plan). The writer of what is seen in the
// creatures' LastKnownPositionTrackers; what is heard or felt is NoticeRules', what an ally tells CallRules'. The AI's choices
// and the attack only read.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Keeps every creature's last sight of its foes up to date, for PCs and NPCs alike, as things happen rather than when an AI
/// asks: at the battle start, at the start of a turn, at each step anyone takes and each change of height, just before
/// somebody vanishes and as soon as its invisibility ends; and at the end of every turn, for whatever else came into view in
/// it (a light, a purge, fog that lifted). So what a creature remembers is the square and the height where it last saw the other.
/// <para>
/// A remembered square stays until the observer learns better (DR8): it notices the foe elsewhere, it would see the foe there
/// and does not, or it stands there itself. That the foe has left is never told. A foe that blindsense, tremorsense or a smell
/// within 5 ft. gives away is pinpointed as it moves, and as the observer does (batch 17 step 7; OtherSenses).
/// </para>
/// Rolls nothing and logs nothing. While nothing on the field can hide anybody (<see cref="SightRules.IsClearField"/>) no sight
/// is worked out: everybody sees everybody.
/// </summary>
internal static class SightRecorder
{
    /// <summary>
    /// The first look at the battle start: the creatures stand where they were placed, who hides is known (HidingRules.StartOfBattle), and
    /// nobody has made a sound yet (EncounterAwareness has its own checks).
    /// </summary>
    public static void StartOfBattle(IList<CharacterController> all)
    {
        if (all == null)
            return;
        for (int i = 0; i < all.Count; i++)
            if (all[i] != null)
                LastKnownPositionTracker.Ensure(all[i]).Activity.Clear();
        EverybodyLooks(all);
    }

    /// <summary>Notes where everybody sees the foes; nobody forgets anything. Also the end of every turn.</summary>
    public static void EverybodyLooks(IList<CharacterController> all)
    {
        if (all == null)
            return;
        HidingRules.DropLostPlaces(all);
        bool clear = SightRules.IsClearField(all);
        for (int i = 0; i < all.Count; i++)
            for (int j = 0; j < all.Count; j++)
                if (IsFoe(all[i], all[j]) && (clear || SightRules.Sees(all[i], all[j])))
                    Write(all[i], all[j]);
    }

    /// <summary>
    /// The look around of <paramref name="observer"/> at the start of its turn. The foes it does not see are added to
    /// <paramref name="unseen"/>.
    /// </summary>
    public static void AtTurnStart(CharacterController observer, IList<CharacterController> all, List<CharacterController> unseen)
    {
        LookAround(observer, all, SightRules.IsClearField(all), unseen);
        PartyView.OnLookedAround(observer, all);
    }

    /// <summary>
    /// <paramref name="mover"/> stands somewhere else now, or at another height: the foes that see it know, and it sees what
    /// there is to see from there. Outside a fight nothing is noted.
    /// </summary>
    public static void OnMoved(CharacterController mover)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.TurnOrder == null || !gm.TurnOrder.IsCombatActive)
            return;
        OnMoved(mover, gm.GetAllCharactersForAI());
    }

    internal static void OnMoved(CharacterController mover, IList<CharacterController> all)
    {
        if (all == null || mover == null || mover.Stats == null || mover.Stats.IsDead || !mover.gameObject.activeInHierarchy)
            return;
        HidingRules.DropLostPlaces(all);
        bool clear = SightRules.IsClearField(all);
        NoteWhoSees(mover, all, clear, moving: true);
        // On a clear field every move was seen, so what the mover knows of the others is right already.
        if (!clear)
            LookAround(mover, all, false, null);
        PartyView.OnLookedAround(mover, all); // presentation: the dead are not in play here (batch 17 step 16)
    }

    /// <summary><paramref name="creature"/> is about to vanish: whoever sees it now knows where that was (PHB p.152, DMG p.295).</summary>
    public static void BeforeHiding(CharacterController creature)
    {
        GameManager gm = GameManager.Instance;
        if (gm != null)
            NoteWhoSees(creature, gm.GetAllCharactersForAI(), clear: false);
    }

    /// <summary><paramref name="creature"/>'s invisibility has just ended: whoever sees it now knows where it stands.</summary>
    public static void OnRevealed(CharacterController creature) => BeforeHiding(creature);

    /// <summary><paramref name="observer"/> was struck by <paramref name="striker"/>, which it sees (NoticeRules.OnStruck).</summary>
    internal static void Saw(CharacterController observer, CharacterController striker) => Write(observer, striker);

    internal static void NoteWhoSees(CharacterController creature, IList<CharacterController> all, bool clear, bool moving = false)
    {
        for (int i = 0; all != null && i < all.Count; i++)
        {
            if (!IsFoe(all[i], creature))
                continue;
            if (clear || SightRules.Sees(all[i], creature))
                Write(all[i], creature);
            else if (moving)
                Feels(all[i], creature, moving: true);
        }
    }

    /// <summary>Pinpoints a foe that <paramref name="observer"/> does not see when another sense tells its square.</summary>
    private static bool Feels(CharacterController observer, CharacterController foe, bool moving)
    {
        LastKnownPositionTracker tracker = observer.GetComponent<LastKnownPositionTracker>();
        if (OtherSenses.Feel(observer, foe, tracker != null ? tracker.PreviousTurnBeganAt : 0, moving, out _) != NoticeLevel.Square)
            return false;
        LastKnownPositionTracker.Ensure(observer).Pinpoint(foe);
        return true;
    }

    private static void LookAround(CharacterController observer, IList<CharacterController> all, bool clear, List<CharacterController> unseen)
    {
        for (int i = 0; i < all.Count; i++)
        {
            CharacterController foe = all[i];
            if (!IsFoe(observer, foe))
                continue;
            if (clear || SightRules.Sees(observer, foe))
            {
                Write(observer, foe);
                continue;
            }
            if (!Feels(observer, foe, moving: false))
                LearnBetter(observer, foe);
            unseen?.Add(foe);
        }
    }

    /// <summary>
    /// Forgets the square <paramref name="observer"/> remembers for <paramref name="foe"/>, which is not there, when it stands
    /// in it itself or would see or feel the foe in it (DR8).
    /// </summary>
    private static void LearnBetter(CharacterController observer, CharacterController foe)
    {
        LastKnownPositionTracker tracker = observer.GetComponent<LastKnownPositionTracker>();
        Vector2Int? square = tracker != null ? tracker.GetLastKnownPosition(foe) : null;
        if (!square.HasValue || tracker.StandsWhereBelieved(foe))
            return;
        if (FindsNobodyAt(observer, foe, CreatureLineOfEffect.Space.At(foe, square.Value, tracker.GetLastKnownElevation(foe) ?? 0)))
            tracker.ForgetSquare(foe);
    }

    /// <summary>
    /// Whether <paramref name="observer"/> can tell that <paramref name="foe"/>, which is not there, is not <paramref name="there"/>:
    /// it stands in it itself, or would see or feel the foe in it. The same for a foe that has died (PartyView). A question.
    /// </summary>
    internal static bool FindsNobodyAt(CharacterController observer, CharacterController foe, CreatureLineOfEffect.Space there)
    {
        CreatureLineOfEffect.Space own = CreatureLineOfEffect.Space.Of(observer);
        bool standsThere = own.Overlaps(there)
            && VerticalGeometry.VerticalGapSquares(own.BottomFeet, own.HeightFeet, there.BottomFeet, there.HeightFeet) == 0;
        return standsThere || SightRules.WouldSeeAt(observer, foe, there) || OtherSenses.WouldFeelAt(observer, foe, there);
    }

    private static bool IsFoe(CharacterController observer, CharacterController other)
        => observer != null && other != null && observer != other && observer.Stats != null && other.Stats != null
           && !observer.Stats.IsDead && !other.Stats.IsDead && TeamUtility.IsEnemy(observer, other);

    private static void Write(CharacterController observer, CharacterController foe)
    {
        LastKnownPositionTracker tracker = LastKnownPositionTracker.Ensure(observer);
        if (tracker != null)
            tracker.UpdateLastKnownPosition(foe);
    }
}
