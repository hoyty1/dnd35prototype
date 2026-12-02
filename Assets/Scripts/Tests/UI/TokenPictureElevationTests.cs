using System;
using System.Reflection;
using DND35e.Identifiers;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.UI
{
/// <summary>
/// The token's flight and elevation badge (batch 16 step 3, docs/designs/mm_specials_batch16.md design choice DC7; the
/// owner's request of 2026-11-30). Checks:
/// - the badge text: a flier shows the flight marker and its elevation ("FLY 0 ft" at the ground), a creature above the
///   ground that does not fly its elevation alone, a walker nothing; the CombatUI detail text names the fly speed, the
///   maneuverability and the elevation;
/// - TokenPicture and TokenKeyframe capture the elevation and the flight state, and a picture that differs only in them
///   is not the same picture (SameAs) and not a position-only change (DiffersOnlyInPosition);
/// - the round trip: a held view applies a picture's elevation and flight state to its badge (ApplyPicture);
/// - Live mode: the view shows the model's values after LateUpdate, and SetElevation refreshes a live view at once;
/// - Held mode: a held view keeps its badge when the model's height changes, the next boundary records a height-only
///   keyframe (one more beat, none without a change), and the badge shows the new height when that beat applies.
/// Needs Play mode (Awake creates the view). The test objects sit off the grid and are destroyed afterwards; the
/// presentation is cleared at the end of every check.
/// </summary>
public static class TokenPictureElevationTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;

        Debug.Log("========== TOKEN PICTURE ELEVATION TESTS (batch 16 step 3) ==========");

        CombatPresentation.Clear();
        Run(TestBadgeText);
        if (!Application.isPlaying || GameManager.Instance == null)
        {
            Assert(false, "The token checks need Play mode with a scene GameManager (CharacterController.Awake creates the view)");
        }
        else
        {
            Run(TestCaptureAndCompare);
            Run(TestSlowFlierAloftFlies);
            Run(TestApplyPictureRoundTrip);
            Run(TestLiveBadge);
            Run(TestHeldHeightOnlyKeyframe);
        }
        CombatPresentation.Clear();
        CombatPresentation.ResetGroupLog();

        Debug.Log($"========== RESULTS: {_passed} passed, {_failed} failed ==========");
    }

    private static void Assert(bool condition, string testName)
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  [PASS] {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  [FAIL] {testName}");
        }
    }

    private static void Run(Action test)
    {
        try { test(); }
        catch (Exception e)
        {
            _failed++;
            Debug.LogError($"  [FAIL] {test.Method.Name} threw {e.GetType().Name}: {e.Message}\n{e.StackTrace}");
            CombatPresentation.Clear();
        }
    }

    private static readonly MethodInfo ViewLateUpdate =
        typeof(TokenView).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);

    private static void RunLateUpdate(TokenView view)
    {
        if (view != null && ViewLateUpdate != null)
            ViewLateUpdate.Invoke(view, null);
    }

    /// <summary>A fighter 2 off the grid; a flier (60 ft., good) when <paramref name="flySpeedFeet"/> is set.</summary>
    private static CharacterController NewCreature(string name, int flySpeedFeet, Vector2Int at)
    {
        var go = new GameObject(name);
        go.AddComponent<SpriteRenderer>();
        CharacterController cc = go.AddComponent<CharacterController>();
        var stats = new CharacterStats(name, 2, "Fighter", 14, 12, 12, 10, 10, 10, 2, 0, 0, 8, 1, 0, 6, 1, 12);
        cc.Init(stats, at, null, null);
        cc.SetTeam(CharacterTeam.Player);
        if (flySpeedFeet > 0)
        {
            stats.FlySpeedFeet = flySpeedFeet;
            stats.FlyManeuverability = FlyManeuverability.Good;
        }
        return cc;
    }

    private static void DestroyToken(CharacterController cc)
    {
        if (cc == null)
            return;
        TokenView view = cc.View;
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.Grid != null)
            gm.Grid.ClearCreatureOccupancy(cc);
        cc.ReleaseGrappleState("TokenPictureElevationTests cleanup");
        Object.DestroyImmediate(cc.gameObject);
        if (view != null)
            Object.DestroyImmediate(view.gameObject);
    }

    private static string Shown(TokenView view)
        => view != null && view.ElevationBadge != null ? view.ElevationBadge.ShownText : string.Empty;

    // -- Text --

    private static void TestBadgeText()
    {
        Assert(ElevationBadge.TextFor(0, true) == "FLY 0 ft", "DC7: a flier at the ground shows the flight marker and \"0 ft\"");
        Assert(ElevationBadge.TextFor(15, true) == "FLY 15 ft", "DC7: a flier at 15 ft shows \"FLY 15 ft\"");
        Assert(ElevationBadge.TextFor(10, false) == "10 ft", "DC7: a creature above the ground that does not fly shows its elevation alone");
        Assert(ElevationBadge.TextFor(0, false) == string.Empty && !ElevationBadge.Shows(0, false), "DC7: a walker on the ground shows nothing");
        Assert(ElevationBadge.Shows(0, true) && ElevationBadge.Shows(5, false), "DC7: a flier, or a creature off the ground, shows a badge");
        Assert(ElevationBadge.DetailText(null) == string.Empty, "The detail text of no creature is empty");
    }

    // -- Capture --

    private static void TestCaptureAndCompare()
    {
        CharacterController flier = NewCreature("ElevPic_Flier", 60, new Vector2Int(-70, -70));
        CharacterController walker = NewCreature("ElevPic_Walker", 0, new Vector2Int(-72, -70));
        try
        {
            Assert(AerialMovementRules.IsFlying(flier) && !AerialMovementRules.IsFlying(walker), "Control: the flier flies, the walker does not");
            TokenPicture before = TokenPicture.Capture(flier.View);
            Assert(before != null && before.IsFlying && before.ElevationFeet == 0, "TokenPicture.Capture: a flier at the ground (flying, 0 ft)");
            flier.SetElevation(15, "test");
            TokenPicture after = TokenPicture.Capture(flier.View);
            Assert(after != null && after.IsFlying && after.ElevationFeet == 15, "TokenPicture.Capture: the flier at 15 ft");
            Assert(after.Position == before.Position, "Control: the height changed, not the drawn position");
            Assert(!after.SameAs(before), "A picture that differs only in height is not the same picture (a height-only keyframe)");
            Assert(!after.DiffersOnlyInPosition(before), "A height-only change is not a position-only settle");
            TokenPicture again = TokenPicture.Capture(flier.View);
            Assert(again.SameAs(after), "Control: two captures of an unchanged token are the same picture");

            TokenKeyframe kf = TokenKeyframe.Capture(flier.View);
            Assert(kf.ElevationFeet == 15 && kf.IsFlying && kf.Encode().Contains("|el=fly15"), "TokenKeyframe: the trace keyframe names the flight and the height: " + kf.Encode());
            TokenKeyframe walk = TokenKeyframe.Capture(walker.View);
            Assert(!walk.IsFlying && walk.ElevationFeet == 0 && !walk.Encode().Contains("|el="), "TokenKeyframe: a walker on the ground adds nothing to the trace keyframe");
            walker.SetElevation(10, "test");
            TokenPicture lifted = TokenPicture.Capture(walker.View);
            Assert(!lifted.IsFlying && lifted.ElevationFeet == 10 && TokenKeyframe.Capture(walker.View).Encode().Contains("|el=10"),
                "A creature above the ground that does not fly: 10 ft, no flight");

            string detail = ElevationBadge.DetailText(flier);
            Assert(detail == "fly 60 ft. (good), flying, elevation 15 ft", "DC7: the CombatUI detail names the fly speed, the maneuverability and the elevation: " + detail);
            Assert(ElevationBadge.DetailText(walker) == "elevation 10 ft", "DC7: a creature without a fly speed off the ground shows its elevation");
            walker.SetElevation(0, "test");
            Assert(ElevationBadge.DetailText(walker) == string.Empty, "DC7: a walker on the ground adds no detail");

            // The effective fly speed (Haste adds its enhancement to every mode, PHB p.239), with the MM's base after it.
            object haste = new object();
            flier.Stats.Bonuses.Add(haste, BonusTarget.LandSpeedFeet, BonusType.Enhancement, 30, SpellNames.HASTE, "Haste");
            string hasted = ElevationBadge.DetailText(flier);
            flier.Stats.Bonuses.RemoveOwner(haste);
            Assert(hasted == "fly 90 ft. (good; base 60), flying, elevation 15 ft",
                "DC7: the detail shows the effective fly speed and the base when they differ: " + hasted);
        }
        finally
        {
            DestroyToken(flier);
            DestroyToken(walker);
        }
    }

    // -- A flier aloft whose land speed is higher (the janni: land 30 ft., fly 20 ft.) --

    /// <summary>
    /// DR7 as amended 2026-12-02 (batch 16 step 3): the faster-mode choice holds at elevation 0 only; above the ground a
    /// creature that can fly is flying (DMG p.20, MM p.311-312), so its badge shows the flight marker.
    /// </summary>
    private static void TestSlowFlierAloftFlies()
    {
        CharacterController slow = NewCreature("ElevPic_SlowFlier", 20, new Vector2Int(-76, -70));
        try
        {
            Assert(!AerialMovementRules.IsFlying(slow), "DR7: at the ground a creature with land 30 ft. and fly 20 ft. walks (its faster mode)");
            Assert(ElevationBadge.DetailText(slow) == "fly 20 ft. (good), on the ground, elevation 0 ft",
                "DC7: on the ground it is shown on the ground: " + ElevationBadge.DetailText(slow));
            slow.SetElevation(10, "test");
            Assert(AerialMovementRules.IsFlying(slow) && AerialMovementRules.CurrentMode(slow.Stats) == MovementMode.Fly,
                "DR7 amended: above the ground it flies, and moves at its fly speed");
            TokenPicture pic = TokenPicture.Capture(slow.View);
            Assert(pic != null && pic.IsFlying && ElevationBadge.TextFor(pic.ElevationFeet, pic.IsFlying) == "FLY 10 ft",
                "DC7: its token shows the flight marker and 10 ft");
            Assert(ElevationBadge.DetailText(slow) == "fly 20 ft. (good), flying, elevation 10 ft",
                "DC7: its detail says flying: " + ElevationBadge.DetailText(slow));
        }
        finally
        {
            DestroyToken(slow);
        }
    }

    // -- Round trip --

    private static void TestApplyPictureRoundTrip()
    {
        CharacterController flier = NewCreature("ElevPic_Apply", 60, new Vector2Int(-74, -70));
        TokenView view = flier.View;
        try
        {
            flier.SetElevation(20, "test");
            TokenPicture pic = TokenPicture.Capture(view);
            flier.SetElevation(0, "test");
            RunLateUpdate(view);
            Assert(Shown(view) == "FLY 0 ft", "Control: the live view shows the model at the ground: " + Shown(view));
            view.Hold();
            view.ApplyPicture(pic);
            Assert(Shown(view) == "FLY 20 ft", "ApplyPicture: the held view shows the captured picture's flight and height: " + Shown(view));
            RunLateUpdate(view);
            Assert(Shown(view) == "FLY 20 ft", "A held view keeps the applied picture after LateUpdate (it never runs ahead)");
            pic.IsFlying = false;
            pic.ElevationFeet = 0;
            view.ApplyPicture(pic);
            Assert(Shown(view) == string.Empty && view.ElevationBadge != null && !view.ElevationBadge.IsShown,
                "ApplyPicture: a picture of a walker on the ground hides the badge");
            view.ReleaseHold();
            Assert(Shown(view) == "FLY 0 ft", "Released, the view shows its model again at once: " + Shown(view));
        }
        finally
        {
            CombatPresentation.Clear();
            DestroyToken(flier);
        }
    }

    // -- Live --

    private static void TestLiveBadge()
    {
        CharacterController flier = NewCreature("ElevPic_LiveFlier", 60, new Vector2Int(-76, -70));
        CharacterController walker = NewCreature("ElevPic_LiveWalker", 0, new Vector2Int(-78, -70));
        try
        {
            RunLateUpdate(flier.View);
            RunLateUpdate(walker.View);
            Assert(Shown(flier.View) == "FLY 0 ft", "Live: a flier's token shows \"FLY 0 ft\": " + Shown(flier.View));
            Assert(walker.View.ElevationBadge == null, "Live: a walker's token carries no badge at all");
            ElevationBadge badge = flier.View.ElevationBadge;
            Assert(badge != null && badge.transform == flier.View.Body, "The badge sits on the view's Body, not on the model");
            Assert(flier.transform.childCount == 0, "Nothing is parented to the model token");
            flier.SetElevation(10, "test");
            Assert(Shown(flier.View) == "FLY 10 ft", "SetElevation refreshes a live view at once: " + Shown(flier.View));
            walker.SetElevation(5, "test");
            Assert(Shown(walker.View) == "5 ft", "A walker raised off the ground shows its elevation alone: " + Shown(walker.View));
            walker.SetElevation(0, "test");
            Assert(Shown(walker.View) == string.Empty, "Back on the ground the walker's badge hides");
            flier.Stats.FlySpeedFeet = 0;
            flier.Stats.FlyManeuverability = FlyManeuverability.None;
            flier.SetElevation(0, "test");
            RunLateUpdate(flier.View);
            Assert(Shown(flier.View) == string.Empty, "A creature that lost its fly speed on the ground shows nothing");
        }
        finally
        {
            DestroyToken(flier);
            DestroyToken(walker);
        }
    }

    // -- Held --

    private static void TestHeldHeightOnlyKeyframe()
    {
        CharacterController flier = NewCreature("ElevPic_Held", 60, new Vector2Int(-80, -70));
        TokenView view = flier.View;
        try
        {
            RunLateUpdate(view);
            Assert(Shown(view) == "FLY 0 ft", "Control: the live view shows the flier at the ground");
            Assert(CombatPresentation.OpenGroup(), "A group opens");
            Assert(view.IsHeld, "The group holds the view");
            CombatPresentation.Boundary(PresentationBoundary.Wait); // every held view's first keyframe
            int afterFirst = CombatPresentation.PendingBeats;
            CombatPresentation.Boundary(PresentationBoundary.Wait);
            Assert(CombatPresentation.PendingBeats == afterFirst, "A boundary with no change records no keyframe");
            flier.SetElevation(15, "test");
            RunLateUpdate(view);
            Assert(Shown(view) == "FLY 0 ft", "A held view keeps its badge when the model rises (run-ahead state hidden): " + Shown(view));
            CombatPresentation.Boundary(PresentationBoundary.Wait);
            Assert(CombatPresentation.PendingBeats == afterFirst + 1, "A height-only change records one keyframe (" + (CombatPresentation.PendingBeats - afterFirst) + ")");
            Assert(view.LastRecorded != null && view.LastRecorded.ElevationFeet == 15 && view.LastRecorded.IsFlying, "The recorded keyframe holds the new height");
            RunLateUpdate(view);
            Assert(Shown(view) == "FLY 0 ft", "The keyframe is queued, not shown");
            CombatPresentation.CatchUpNow();
            Assert(Shown(view) == "FLY 15 ft", "The keyframe shows the new height when its beat applies: " + Shown(view));
            CombatPresentation.CloseGroup(GroupStop.Control);
            Assert(!view.IsHeld, "The drained close releases the view");
            flier.SetElevation(5, "test");
            Assert(Shown(view) == "FLY 5 ft", "Released, the view follows its model's height again");
        }
        finally
        {
            CombatPresentation.Clear();
            DestroyToken(flier);
        }
    }
}
}
