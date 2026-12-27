// ============================================================================
// NoticeRules.cs: noticing a creature one cannot see, by hearing, by Spot, or by being struck
//
// Batch 17 steps 6 and 7 (docs/designs/fair_sight_batch17.md; readings R9, R10, R12, DR6, DR7, DR9, DR21 and DR24 of the plan, recorded in
// docs/systems/RULES_COVERAGE.md 4.1; CMB-182, CMB-341, CMB-427). One rule for PCs and NPCs. What is learned goes to the
// observer's LastKnownPositionTracker; what it sees goes there through SightRecorder, what an ally tells it through CallRules.
// Nobody else writes a sighting.
// ============================================================================
using System.Collections.Generic;
using UnityEngine;

/// <summary>How much a check or a blow told about an unseen creature (DMG p.32, p.295).</summary>
public enum NoticeLevel
{
    None,
    /// <summary>Something is there.</summary>
    Presence,
    /// <summary>And in which direction (the DC beaten by 10; a shot).</summary>
    Direction,
    /// <summary>Its square and height (the DC beaten by 20; a blow within 5 ft.).</summary>
    Square
}

/// <summary>How fast a creature last moved, for the noise it made (PHB p.79, DMG p.295).</summary>
public enum MovePace
{
    /// <summary>Up to half its speed: no penalty.</summary>
    Half,
    Full,
    /// <summary>It ran or charged.</summary>
    Headlong
}

/// <summary>
/// What a creature has done lately that others could notice. Its own LastKnownPositionTracker holds it, so a reused slot and
/// a new encounter start silent. The times are readings of <see cref="NoticeRules"/>' clock, 0 for never.
/// </summary>
public sealed class NoticeableActivity
{
    /// <summary>When it last fought (attacked, breathed, cast at a foe) or spoke (a spell with words, a command word, a song).</summary>
    public long FoughtAt;
    /// <summary>When it last called out to its allies (CallRules): then even an incorporeal creature wishes to be heard.</summary>
    public long CalledAt;
    /// <summary>When it last moved under its own power.</summary>
    public long MovedAt;
    /// <summary>When it last did anything at all: "active" for Spot (DMG p.295).</summary>
    public long ActedAt;
    /// <summary>Its fastest pace since that movement's turn began.</summary>
    public MovePace Pace;
    /// <summary>The one Move Silently result of that turn's movement, for every listener; null until somebody listens.</summary>
    public int? MoveSilently;
    /// <summary>The start of the turn the pace and the result belong to.</summary>
    internal long MovementTurn = -1;

    internal void Clear()
    {
        FoughtAt = CalledAt = MovedAt = ActedAt = 0;
        Pace = MovePace.Half;
        MoveSilently = null;
        MovementTurn = -1;
    }
}

/// <summary>
/// The rules of noticing a foe one does not see (R9, DMG p.295; PHB p.78-79, p.83):
/// <list type="bullet">
/// <item><b>Listen</b>, one roll for each observer and round, at the start of its turn, against every unseen foe, whatever hides
/// it (DR21), that made a sound since its last turn. The DC is 0 for a foe that fought or spoke, else the foe's Move Silently
/// result: to an invisible foe's the DMG adds -4 at full speed and -20 for running or charging, to any other's the PHB -5 and
/// -20 (DR24). +1 for each 10 ft., +5 behind something solid. Who cannot hear rolls nothing, and who cannot be heard
/// (silenced, incorporeal, unconscious, or still and silent) is left out (EncounterAwareness), but for an incorporeal foe that
/// called out to its allies (CallRules): it wished to be heard (MM p.311).</item>
/// <item><b>Spot</b>, one roll, only for foes within 30 ft. that are invisible, or hidden by Shadow Blend (DR14), and that moved or acted since the observer's last turn (R10,
/// DR7) and that it would see if they were not invisible: DC 20, with +2 for the observer against one whose square it
/// remembers.</item>
/// <item>Meeting the DC tells that something is there, beating it by 10 also where from, by 20 its square (DMG p.32, p.295).</item>
/// <item><b>Blindsense, tremorsense and scent</b> tell without a check what they reach (<see cref="OtherSenses.Feel"/>; R17): no die
/// is rolled for a foe whose square they give, unless it is the source of the observer's fear (FlightRules.IsFearAtRest).</item>
/// <item><b>Being struck</b> tells the square of the striker, its direction only when it has more reach than 5 ft. or shot
/// (R12, DR9).</item>
/// </list>
/// </summary>
public static class NoticeRules
{
    /// <summary>The d20 contexts of the turn-start checks (a scenario can force them).</summary>
    public const string ListenDiceContext = "Listen for unseen foes";
    public const string SpotDiceContext = "Spot invisible foes";
    public const string MoveSilentlyDiceContext = "Move Silently past unseeing listeners";

    public const int DirectionMargin = 10, SquareMargin = 20;
    public const int SpotRangeFeet = 30;
    public const int SpotRememberedBonus = 2;
    /// <summary>Behind a solid barrier: a door's modifier (DMG p.295). No other barrier of the game is as thick as a stone wall.</summary>
    public const int BarrierDc = 5;

    // ── The clock and what creatures do ──────────────────────────────────────────────────────────────────────────

    private static long _clock;

    /// <summary>A new reading of the clock, later than every deed noted so far: a turn begins.</summary>
    internal static long NextReading() => ++_clock;

    /// <summary>The reading of the last deed or turn (<see cref="HidingState.CheckedAt"/>).</summary>
    internal static long Reading => _clock;

    private static NoticeableActivity Of(CharacterController c)
    {
        LastKnownPositionTracker tracker = c != null && c.Stats != null ? LastKnownPositionTracker.Ensure(c) : null;
        return tracker != null ? tracker.Activity : null;
    }

    /// <summary>
    /// <paramref name="c"/> attacked, or made as much noise as a fight: a spell with words, a command word, a song (DR6). It is
    /// heard at DC 0 until every listener has had its next turn.
    /// </summary>
    public static void FoughtOrSpoke(CharacterController c)
    {
        NoticeableActivity a = Of(c);
        if (a != null)
            a.FoughtAt = a.ActedAt = ++_clock;
    }

    /// <summary>
    /// <paramref name="c"/> attacked: heard as <see cref="FoughtOrSpoke"/> says, and looked for again if it was hidden (<see cref="HidingRules.AfterAttack"/>;
    /// batch 17 step 10). Called once the attack has read who saw its attacker.
    /// </summary>
    public static void Attacked(CharacterController c)
    {
        FoughtOrSpoke(c);
        HidingRules.AfterAttack(c);
    }

    /// <summary><paramref name="c"/> called out to its allies (CallRules): speech, which an incorporeal creature makes heard too.</summary>
    internal static void CalledOut(CharacterController c)
    {
        FoughtOrSpoke(c);
        NoticeableActivity a = Of(c);
        if (a != null)
            a.CalledAt = a.FoughtAt;
    }

    /// <summary><paramref name="c"/> took a step under its own power. The pace of one turn's movement is its fastest.</summary>
    public static void Moved(CharacterController c, MovePace pace)
    {
        NoticeableActivity a = Of(c);
        if (a == null)
            return;
        long turn = LastKnownPositionTracker.Ensure(c).TurnBeganAt;
        if (a.MovementTurn != turn)
        {
            a.MovementTurn = turn;
            a.Pace = pace;
            a.MoveSilently = null;
        }
        else if (pace > a.Pace)
            a.Pace = pace;
        a.MovedAt = a.ActedAt = ++_clock;
        HidingRules.AfterStep(c);
    }

    /// <summary>Whether <paramref name="c"/> has moved, or done anything, after <paramref name="since"/>, a reading of the clock (tremorsense, DMG p.299).</summary>
    internal static bool HasActedSince(CharacterController c, long since)
    {
        NoticeableActivity a = Of(c);
        return a != null && a.ActedAt > since;
    }

    /// <summary>The end of <paramref name="c"/>'s turn: whoever spent an action was active (DR6).</summary>
    public static void AtTurnEnd(CharacterController c)
    {
        if (!DelayRules.HasActedThisTurn(c))
            return;
        NoticeableActivity a = Of(c);
        if (a != null)
            a.ActedAt = ++_clock;
    }

    /// <summary>The pace of a move of <paramref name="spentSquares"/> with a budget of <paramref name="speedSquares"/> (PHB p.79).</summary>
    public static MovePace PaceOf(MoveKind kind, int spentSquares, int speedSquares)
    {
        if (kind == MoveKind.Run || kind == MoveKind.Charge)
            return MovePace.Headlong;
        if (kind == MoveKind.FiveFootStep || kind == MoveKind.Crawl || kind == MoveKind.MinimumMove)
            return MovePace.Half;
        return spentSquares * 2 > speedSquares ? MovePace.Full : MovePace.Half;
    }

    // ── The DCs (pure) ───────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>What the pace does to a Move Silently result: DMG p.295 for an invisible mover, else PHB p.79 (DR24).</summary>
    public static int PaceModifier(MovePace pace, bool invisible)
        => pace == MovePace.Headlong ? -20 : pace == MovePace.Full ? (invisible ? -4 : -5) : 0;

    /// <summary>
    /// The DC to hear a creature <paramref name="feet"/> away: 0 when it fought or spoke, else its Move Silently result with
    /// the pace; null when it did neither. <paramref name="barrier"/>: something solid stands between the two.
    /// </summary>
    public static int? ListenDc(bool foughtOrSpoke, int? moveSilently, MovePace pace, bool invisible, int feet, bool barrier)
    {
        if (!foughtOrSpoke && !moveSilently.HasValue)
            return null;
        int moving = moveSilently.HasValue ? moveSilently.Value + PaceModifier(pace, invisible) : int.MaxValue;
        return (foughtOrSpoke ? Mathf.Min(0, moving) : moving) + EncounterAwareness.DistanceDcModifier(feet) + (barrier ? BarrierDc : 0);
    }

    /// <summary>
    /// The DC to notice an invisible creature with Spot (DMG p.295): 20 when it is active, 30 when it holds still, 40 when it is
    /// immobile, or holds still and is not alive.
    /// </summary>
    public static int SpotDc(bool active, bool immobile, bool unliving)
        => immobile ? 40 : active ? 20 : unliving ? 40 : 30;

    /// <summary>What a check result of <paramref name="total"/> tells against <paramref name="dc"/>.</summary>
    public static NoticeLevel LevelOf(int total, int dc)
        => total < dc ? NoticeLevel.None
            : total >= dc + SquareMargin ? NoticeLevel.Square
            : total >= dc + DirectionMargin ? NoticeLevel.Direction
            : NoticeLevel.Presence;

    // ── The checks at the start of a turn ────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// The free checks of <paramref name="observer"/> at the start of its turn against <paramref name="unseen"/>, the foes it does
    /// not see (PerceptionRules.ProcessTurnStart). No die is rolled, and nothing is logged, when there is nothing to notice; a
    /// failure is no line either, since it would tell that there was something. A creature that delayed has had its checks, but its
    /// other senses work again when it acts.
    /// </summary>
    internal static void AtTurnStart(CharacterController observer, List<CharacterController> unseen, GameManager gameManager)
    {
        LastKnownPositionTracker tracker = LastKnownPositionTracker.Ensure(observer);
        if (tracker == null || unseen == null || unseen.Count == 0)
            return;
        bool rolls = !tracker.HasCheckedThisTurn;
        tracker.HasCheckedThisTurn = true;

        var felt = new List<string>();
        var smelled = new List<string>();
        var heard = new List<string>();
        var spotted = new List<string>();
        int? listen = null, spot = null;
        bool deaf = EncounterAwareness.CannotHear(observer).HasValue || !observer.Stats.CanAttemptSkill("Listen");
        for (int i = 0; i < unseen.Count; i++)
        {
            CharacterController foe = unseen[i];
            // No sense of an undead finds a creature that Hide from Undead hides from it (PHB p.241; D6).
            if (foe == null || foe.Stats == null || foe.Stats.IsDead || WardSaveLedger.IsHiddenFromUndead(observer, foe))
                continue;

            // One that hides, and that it has had no chance to spot yet, meets its free Spot check first (batch 17 step 10).
            if (rolls && HidingRules.OwesCheck(observer, foe))
            {
                if (!spot.HasValue)
                    spot = SkillSettingRules.Roll(observer, "Spot", SpotDiceContext);
                if (HidingRules.LookFinds(observer, foe, spot.Value + (tracker.HasLastKnownPosition(foe) ? SpotRememberedBonus : 0), gameManager))
                    continue;
            }

            // What the other senses tell comes without a check (batch 17 step 7); one that gives the square leaves nothing to roll for.
            NoticeLevel bySense = OtherSenses.Feel(observer, foe, tracker.PreviousTurnBeganAt, moving: false, out FeltBy sense);
            if (!rolls || (bySense == NoticeLevel.Square
                && !FlightRules.ListensForItsFear(observer, foe, gameManager != null ? gameManager : GameManager.Instance)))
            {
                Tell(bySense, sense == FeltBy.Scent ? smelled : felt, foe);
                continue;
            }

            NoticeLevel byEar = NoticeLevel.None;
            int? dc = deaf ? null : ListenDcFor(observer, foe, tracker.PreviousTurnBeganAt);
            if (dc.HasValue)
            {
                if (!listen.HasValue)
                    listen = SkillSettingRules.Roll(observer, "Listen", ListenDiceContext);
                byEar = Judge(observer, foe, "Listen", listen.Value, dc.Value);
            }

            NoticeLevel byEye = NoticeLevel.None;
            if (HasSpotChance(observer, foe, tracker.PreviousTurnBeganAt))
            {
                if (!spot.HasValue)
                    spot = SkillSettingRules.Roll(observer, "Spot", SpotDiceContext);
                byEye = Judge(observer, foe, "Spot", spot.Value + (tracker.HasLastKnownPosition(foe) ? SpotRememberedBonus : 0),
                    SpotDc(active: true, immobile: false, unliving: false));
            }

            bool ear = byEar >= byEye;
            NoticeLevel level = ear ? byEar : byEye;
            if (level != NoticeLevel.None)
                tracker.NoteHeardOrSpotted(foe);
            if (bySense >= level) // a smell's presence, or the square of the source of its fear
                Tell(bySense, sense == FeltBy.Scent ? smelled : felt, foe);
            else
                Tell(level, ear ? heard : spotted, foe);
        }

        if (felt.Count + smelled.Count + heard.Count + spotted.Count == 0)
            return;
        var parts = new List<string>();
        AddPart("feels", felt);
        AddPart("smells", smelled);
        AddPart("hears", heard);
        AddPart("spots", spotted);
        Show(gameManager, felt.Count > 0 ? "🐾" : smelled.Count > 0 ? "👃" : heard.Count > 0 ? "👂" : "👁",
            observer.Stats.CharacterName + " " + string.Join("; it ", parts) + ".", observer);

        void Tell(NoticeLevel level, List<string> into, CharacterController foe)
        {
            if (level == NoticeLevel.None)
                return;
            Learn(tracker, observer, foe, level);
            string what = Describe(observer, foe, level);
            if (!into.Contains(what))
                into.Add(what);
        }

        void AddPart(string verb, List<string> what)
        {
            if (what.Count > 0)
                parts.Add(verb + " " + string.Join(", ", what));
        }
    }

    /// <summary>The Listen DC of <paramref name="foe"/> for what it did after <paramref name="since"/>; null when it cannot be heard.</summary>
    private static int? ListenDcFor(CharacterController listener, CharacterController foe, long since)
    {
        NoticeableActivity a = Of(foe);
        bool fought = a.FoughtAt > since, moved = a.MovedAt > since;
        if ((!fought && !moved) || (EncounterAwareness.CannotBeHeard(foe) && !(a.CalledAt > since && EncounterAwareness.IsQuietOnlyByChoice(foe))))
            return null;
        // One result for every listener. The DC of 0 stands without it, so a foe that also fought rolls none.
        if (!fought && !a.MoveSilently.HasValue)
            a.MoveSilently = SkillSettingRules.Roll(foe, "Move Silently", MoveSilentlyDiceContext);
        return ListenDc(fought, fought ? null : a.MoveSilently, a.Pace, SightRules.IsInvisibleTo(listener, foe),
            EncounterAwareness.DistanceFeet(listener, foe), !CreatureLineOfEffect.HasLineOfEffect(listener, foe));
    }

    /// <summary>Whether <paramref name="observer"/> gets a free Spot check against <paramref name="foe"/> (DR7).</summary>
    private static bool HasSpotChance(CharacterController observer, CharacterController foe, long since)
        => Of(foe).ActedAt > since && CouldBeSpotted(observer, foe);

    /// <summary>Whether Spot can tell <paramref name="observer"/> of <paramref name="foe"/> at all: invisible, within 30 ft., with nothing else in the way.</summary>
    private static bool CouldBeSpotted(CharacterController observer, CharacterController foe)
        => EncounterAwareness.DistanceFeet(observer, foe) <= SpotRangeFeet
           && SightRules.IsInvisibleOrBlended(observer, foe)
           && SightRules.WouldSeeIfVisible(observer, foe)
           && observer.Stats.CanAttemptSkill("Spot");

    /// <summary>The level of a check against one foe, a ranger's favored enemy bonus included (PHB p.47).</summary>
    private static NoticeLevel Judge(CharacterController observer, CharacterController foe, string skill, int total, int dc)
    {
        total += RangerRules.FavoredEnemySkillBonus(observer.Stats, foe.Stats, skill);
        NoticeLevel level = LevelOf(total, dc);
        Debug.Log($"[Notice] {observer.Stats.CharacterName} {skill} {total} vs DC {dc} against {foe.Stats.CharacterName}: {level}");
        return level;
    }

    // ── Trying again (batch 17 step 9) ──

    /// <summary>The three ways to try again: the variants of the look-again action.</summary>
    internal const string SpotVariant = "spot", ListenVariant = "listen", SmellVariant = "smell";

    /// <summary>
    /// Why <paramref name="c"/> cannot try again by <paramref name="how"/>, or null: ears or eyes that do not work, no scent. It says nothing of
    /// whether there is anything to notice.
    /// </summary>
    internal static string TryAgainRefusal(CharacterController c, string how)
    {
        switch (how)
        {
            case SpotVariant:
                return SightRules.IsBlindOrInTheDark(c) ? "it cannot see" : c.Stats.CanAttemptSkill("Spot") ? null : "it cannot make a Spot check";
            case ListenVariant:
                return EncounterAwareness.CannotHear(c).HasValue ? "it cannot hear" : c.Stats.CanAttemptSkill("Listen") ? null : "it cannot make a Listen check";
            case SmellVariant:
                return OtherSenses.HasScent(c) ? null : "it has no scent";
            default:
                return "no way of looking named ('" + how + "'): spot, listen or smell";
        }
    }

    /// <summary>
    /// The move action that looks or listens again for foes <paramref name="observer"/> does not see (R10; PHB p.79, p.83): one roll without a
    /// penalty against each. Listen: the sounds since the start of its last turn, at the DCs of the free check. Spot: an invisible foe within 30 ft.
    /// even when it holds still (DC 30, or 40; <see cref="SpotDc"/>), and any that hides in view, at whatever distance and even at a square it knows (<see cref="HidingRules"/>). A smell needs no roll and tells the direction (MM p.314). For the others, a square it
    /// already pinpointed stays. The die is always rolled and the line always shown, and a failure tells no more than that. Returns whether it noticed anything.
    /// </summary>
    internal static bool TryAgain(CharacterController observer, string how, IList<CharacterController> all, GameManager gameManager)
    {
        LastKnownPositionTracker tracker = LastKnownPositionTracker.Ensure(observer);
        if (tracker == null || all == null)
            return false;
        bool ear = how == ListenVariant, nose = how == SmellVariant;
        int roll = nose ? 0 : SkillSettingRules.Roll(observer, ear ? "Listen" : "Spot", ear ? ListenDiceContext : SpotDiceContext);
        var noticed = new List<string>();
        foreach (CharacterController foe in all)
        {
            if (foe == null || foe == observer || foe.Stats == null || foe.Stats.IsDead || foe.IsRemovedFromPlay || !TeamUtility.IsEnemy(observer, foe)
                || SightRules.Sees(observer, foe) || WardSaveLedger.IsHiddenFromUndead(observer, foe))
                continue;
            // One that hides, or waits, is found or not; it need not have moved, and who knows its square may still not see it (batch 17 step 10).
            if (!nose && !ear && HidingRules.LookFinds(observer, foe, roll + (tracker.HasLastKnownPosition(foe) ? SpotRememberedBonus : 0), gameManager))
            {
                noticed.Add($"{PartyLog.Found(foe, foe.Stats.CharacterName)} at {PlaceText(foe.GridPosition, foe.ElevationFeet)}");
                continue;
            }
            if (tracker.IsPinpointedThisRound(foe))
                continue;
            NoticeLevel level = NoticeLevel.None;
            if (nose)
                level = OtherSenses.Smells(observer, foe) ? NoticeLevel.Direction : NoticeLevel.None;
            else if (ear)
            {
                int? dc = ListenDcFor(observer, foe, tracker.PreviousTurnBeganAt);
                if (dc.HasValue)
                    level = Judge(observer, foe, "Listen", roll, dc.Value);
            }
            else if (CouldBeSpotted(observer, foe))
                level = Judge(observer, foe, "Spot", roll + (tracker.HasLastKnownPosition(foe) ? SpotRememberedBonus : 0),
                    SpotDc(Of(foe).ActedAt > tracker.PreviousTurnBeganAt, foe.IsHelplessLikeConditionState(), !SpellTargetingService.IsLivingCreature(foe)));
            if (level == NoticeLevel.None)
                continue;
            if (!nose)
                tracker.NoteHeardOrSpotted(foe);
            Learn(tracker, observer, foe, level);
            string what = Describe(observer, foe, level);
            if (!noticed.Contains(what))
                noticed.Add(what);
        }
        string verb = nose ? "sniffs the air" : ear ? "listens again" : "looks around again";
        Show(gameManager, nose ? "👃" : ear ? "👂" : "👁", $"{observer.Stats.CharacterName} {verb} and notices {(noticed.Count > 0 ? string.Join(", ", noticed) : "nothing new")}.", observer);
        return noticed.Count > 0;
    }

    // ── Being struck ─────────────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// <paramref name="striker"/> hit <paramref name="victim"/> (R12, DR9): a victim that does not see it learns its square,
    /// or, when it shot or has more reach than 5 ft., the direction the blow came from. The square is pinpointed until the
    /// victim's next turn begins (DR8) and remembered from then on.
    /// </summary>
    internal static void OnStruck(CharacterController victim, CharacterController striker, bool ranged, GameManager gameManager)
    {
        if (victim == null || striker == null || victim == striker || victim.Stats == null || striker.Stats == null
            || victim.Stats.IsDead || EncounterAwareness.IsUnconscious(victim) || !TeamUtility.IsEnemy(victim, striker))
            return;
        HidingRules.Touched(victim, striker);
        if (SightRules.Sees(victim, striker))
        {
            SightRecorder.Saw(victim, striker);
            return;
        }
        LastKnownPositionTracker tracker = LastKnownPositionTracker.Ensure(victim);
        if (tracker == null)
            return;
        NoticeLevel level = ranged || striker.HasReachOverFiveFeet() ? NoticeLevel.Direction : NoticeLevel.Square;
        // Nothing new: its square is known, or this is the next arrow from the same side.
        bool known = tracker.IsPinpointedThisRound(striker) && tracker.StandsWhereBelieved(striker)
            || level == NoticeLevel.Direction && tracker.TryGetPresence(striker, out NoticedPresence before)
               && before.Turn == tracker.TurnBeganAt && before.Direction == DirectionTo(victim, striker);
        Learn(tracker, victim, striker, level);
        if (!known)
            Show(gameManager, "❗", $"{victim.Stats.CharacterName} is struck by {Describe(victim, striker, level)}.", victim);
    }

    // ── What is learned ──────────────────────────────────────────────────────────────────────────────────────────

    private static void Learn(LastKnownPositionTracker tracker, CharacterController observer, CharacterController foe, NoticeLevel level)
    {
        if (level == NoticeLevel.Square)
            tracker.Pinpoint(foe);
        else
            tracker.NotePresence(foe, level == NoticeLevel.Direction ? DirectionTo(observer, foe) : (Vector2Int?)null, IsBelow(observer, foe));
    }

    /// <summary>What the observer can say of it, without a name: it does not know what it is.</summary>
    private static string Describe(CharacterController observer, CharacterController foe, NoticeLevel level)
    {
        if (level == NoticeLevel.Presence)
            return "something unseen nearby";
        if (level == NoticeLevel.Square)
            return "something unseen at " + PlaceText(foe.GridPosition, foe.ElevationFeet);
        Vector2Int d = DirectionTo(observer, foe);
        if (d == Vector2Int.zero)
            return "something unseen " + (IsBelow(observer, foe) ? "below" : "above");
        return "something unseen to the " + (d.y > 0 ? "north" : d.y < 0 ? "south" : string.Empty) + (d.x > 0 ? "east" : d.x < 0 ? "west" : string.Empty);
    }

    /// <summary>A square and a height as the log names them.</summary>
    internal static string PlaceText(Vector2Int square, int feet)
        => $"({square.x}, {square.y})" + (feet > 0 ? $", {feet} ft. up" : string.Empty);

    private static bool IsBelow(CharacterController observer, CharacterController foe) => foe.ElevationFeet < observer.ElevationFeet;

    /// <summary>The nearest of the eight directions from the middle of the one space to that of the other; zero straight above or below.</summary>
    internal static Vector2Int DirectionTo(CharacterController from, CharacterController to)
    {
        Vector2 way = CreatureLineOfEffect.Space.Of(to).Middle - CreatureLineOfEffect.Space.Of(from).Middle;
        if (way.sqrMagnitude < 0.01f)
            return Vector2Int.zero;
        way.Normalize();
        const float half = 0.3827f; // the sine of 22.5 degrees
        return new Vector2Int(way.x > half ? 1 : way.x < -half ? -1 : 0, way.y > half ? 1 : way.y < -half ? -1 : 0);
    }

    /// <summary>
    /// Shows a line. With <paramref name="observer"/> it tells what that creature found out, and under fair information the player reads it of
    /// the party's own side alone (batch 17 step 22d, UI-072).
    /// </summary>
    internal static void Show(GameManager gameManager, string icon, string line, CharacterController observer = null)
    {
        GameManager gm = gameManager != null ? gameManager : GameManager.Instance;
        if (gm == null)
            return;
        string text = CombatLogHelper.Info(icon, line);
        gm.CombatUI?.ShowCombatLog(observer != null ? PartyLog.Noticed(observer, text) : text);
    }
}
