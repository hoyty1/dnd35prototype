#if UNITY_EDITOR
using System.Collections.Generic;
using DND35.AI.Valuation;
using DND35e.Identifiers;
using Tests.Utilities;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.AI
{
/// <summary>
/// The AI's worth of the concealment spells (batch 16 step 8b, ConcealmentValue, AreaAimSearch's Zone polarity and Faerie
/// Fire's believed aim): the miss share with Blind-Fight's melee reroll; Faerie Fire's value (a foe's negated concealment
/// for the caster, an ally's against it, 0 when nothing is negated); the darkness value (the foes' lost damage less the
/// caster side's, 0 where darkness already is); Daylight's value (an enemy darkness it suppresses); the polarities; and
/// Faerie Fire aimed only at a square the caster believes an unseen foe is in (LastKnownPositionTracker). Play only.
/// </summary>
public static class ConcealmentValueTests
{
    private static int _passed;
    private static int _failed;

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== CONCEALMENT VALUE TESTS (batch 16 step 8b) ======");

        TestHelpers.EnsureCoreDatabasesInitialized();
        SpellDatabase.Init();

        var made = new List<CharacterController>();
        try
        {
            TestMissShareAndPolarity();
            TestOutlineValue(made);
            TestZoneValue(made);
            TestFaerieFireAimsAtBelief(made);
            TestZoneValueIgnoresUnlocatedFoe(made);
            TestDaylightKeepsOtherConcealment(made);
            TestFaerieFireBelievedHeight(made);
        }
        finally
        {
            foreach (CharacterController c in made)
                if (c != null)
                    Object.DestroyImmediate(c.gameObject);
            AreaAimSearch.ClearCache();
            DarknessAreaEffect.InvalidateVisionCache();
        }

        Debug.Log($"====== Concealment Value Results: {_passed} passed, {_failed} failed ======");
    }

    private static void Assert(bool condition, string testName, string detail = "")
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  [PASS] {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  [FAIL] {testName}" + (string.IsNullOrEmpty(detail) ? "" : " (" + detail + ")"));
        }
    }

    private static CharacterController Make(List<CharacterController> made, string name, CharacterTeam team, int x, int y, int level = 3,
        string cls = "Fighter")
    {
        CharacterController c = TestHelpers.CreateCharacter(name: name, characterClass: cls, level: level);
        c.SetTeam(team);
        TestHelpers.SetGridPosition(c, x, y);
        made.Add(c);
        return c;
    }

    private static void AddEffect(CharacterController c, string spellId)
    {
        StatusEffectManager sem = c.StatusEffectManager;
        if (sem == null)
        {
            sem = c.gameObject.AddComponent<StatusEffectManager>();
            sem.Init(c.Stats);
        }
        sem.AddEffect(SpellDatabase.GetSpell(spellId).Clone(), "Test", 5);
    }

    private static void TestMissShareAndPolarity()
    {
        Assert(Mathf.Approximately(ConcealmentValue.MissShare(20, false), 0.2f) && Mathf.Approximately(ConcealmentValue.MissShare(20, true), 0.04f)
               && Mathf.Approximately(ConcealmentValue.MissShare(50, true), 0.25f),
            "MissShare: 20% is 0.2 of hits; a Blind-Fight reroll squares it (0.04; 50% gives 0.25, PHB p.89)");
        Assert(AreaAimSearch.PolarityOf(SpellDatabase.GetSpell(SpellNames.DARKNESS)) == AreaAimPolarity.Zone
               && AreaAimSearch.PolarityOf(SpellDatabase.GetSpell(SpellNames.DEEPER_DARKNESS)) == AreaAimPolarity.Zone
               && AreaAimSearch.PolarityOf(SpellDatabase.GetSpell(SpellNames.DAYLIGHT)) == AreaAimPolarity.Zone,
            "Darkness, Deeper Darkness and Daylight are valued as zones (were None: never cast)");
        Assert(AreaAimSearch.PolarityOf(SpellDatabase.GetSpell(SpellNames.FAERIE_FIRE)) == AreaAimPolarity.Harmful,
            "Faerie Fire is a harmful area (aimed at foes)");
        Assert(AreaAimSearch.IsWorthwhile(new AreaPlacement { Score = 0.5f }, AreaAimPolarity.Zone)
               && !AreaAimSearch.IsWorthwhile(new AreaPlacement { Score = 0f }, AreaAimPolarity.Zone),
            "A zone is worth casting only above 0");
    }

    private static void TestOutlineValue(List<CharacterController> made)
    {
        SpellData ff = SpellDatabase.GetSpell(SpellNames.FAERIE_FIRE);
        CharacterController druid = Make(made, "Value Druid", CharacterTeam.Enemy, 0, 0, 5, "Druid");
        CharacterController brute = Make(made, "Value Brute", CharacterTeam.Enemy, 5, 0, 5);
        CharacterController hero = Make(made, "Value Hero", CharacterTeam.Player, 6, 0, 5);
        var all = new List<CharacterController> { druid, brute, hero };

        float plain = ConcealmentValue.OutlineValue(ff, druid, new List<CharacterController> { hero }, all, 3, out string plainReason);
        Assert(Mathf.Approximately(plain, 0f), "Faerie Fire on a foe with no concealment is worth 0", "value " + plain + " (" + plainReason + ")");

        AddEffect(hero, SpellNames.BLUR);
        float blurred = ConcealmentValue.OutlineValue(ff, druid, new List<CharacterController> { hero }, all, 3, out string reason);
        float expected = AttackValue.ExpectedRoundDamage(brute, TargetNumbers.ArmorClassOf(null, hero), hero) * 0.2f * 3f;
        Assert(blurred > 0f && Mathf.Abs(blurred - expected) < 0.01f,
            "Faerie Fire on a blurred foe is worth its nearest attacker's expected round damage x 20% x 3 rounds",
            "value " + blurred + ", expected " + expected + " (" + reason + ")");

        AddEffect(brute, SpellNames.DISPLACEMENT);
        float ownSide = ConcealmentValue.OutlineValue(ff, druid, new List<CharacterController> { brute }, all, 3, out _);
        Assert(ownSide < 0f, "Outlining the caster's own displaced ally costs the caster", "value " + ownSide);

        float darknessKept = 0f;
        DarknessAreaEffect zone = null;
        CharacterController lurker = Make(made, "Value Lurker", CharacterTeam.Player, 20, 0, 5);
        CharacterController guard = Make(made, "Value Guard", CharacterTeam.Enemy, 21, 0, 5);
        try
        {
            zone = new GameObject("ConcealmentValueTest_Darkness").AddComponent<DarknessAreaEffect>();
            zone.AffectedCells.Add(lurker.GridPosition);
            AreaEffectManager.Instance.RegisterAreaEffect(zone);
            DarknessAreaEffect.InvalidateVisionCache();
            var near = new List<CharacterController> { druid, lurker, guard };
            darknessKept = ConcealmentValue.OutlineValue(ff, druid, new List<CharacterController> { lurker }, near, 3, out _);
        }
        finally
        {
            if (zone != null)
            {
                AreaEffectManager.Instance.UnregisterAreaEffect(zone);
                Object.DestroyImmediate(zone.gameObject);
            }
            DarknessAreaEffect.InvalidateVisionCache();
        }
        Assert(Mathf.Approximately(darknessKept, 0f), "Faerie Fire on a foe concealed only by magical darkness is worth 0 (the darkness stays)", "value " + darknessKept);
    }

    private static void TestZoneValue(List<CharacterController> made)
    {
        SpellData darkness = SpellDatabase.GetSpell(SpellNames.DARKNESS);
        SpellData daylight = SpellDatabase.GetSpell(SpellNames.DAYLIGHT);
        // A weak caster beside a strong foe: darkness over both costs the foe more than the caster.
        CharacterController adept = Make(made, "Zone Adept", CharacterTeam.Enemy, 40, 0, 1, "Wizard");
        CharacterController knight = Make(made, "Zone Knight", CharacterTeam.Player, 41, 0, 8);
        var all = new List<CharacterController> { adept, knight };
        var cells = new HashSet<Vector2Int> { new Vector2Int(40, 0), new Vector2Int(41, 0) };
        var none = new List<LightAgainstDarkness.Zone>();

        float value = ConcealmentValue.ZoneValue(darkness, adept, all, cells, none, none, 3, out string reason);
        float knightLoss = AttackValue.ExpectedRoundDamage(knight, TargetNumbers.ArmorClassOf(null, adept), adept) * 0.2f;
        float adeptLoss = AttackValue.ExpectedRoundDamage(adept, TargetNumbers.ArmorClassOf(null, knight), knight) * 0.2f;
        Assert(value > 0f && Mathf.Abs(value - (knightLoss - adeptLoss) * 3f) < 0.01f,
            "Darkness over a strong foe and a weak caster is worth the foe's lost damage less the caster's (20% each, 3 rounds)",
            "value " + value + ", expected " + ((knightLoss - adeptLoss) * 3f) + " (" + reason + ")");

        var already = new List<LightAgainstDarkness.Zone> { new LightAgainstDarkness.Zone(new HashSet<Vector2Int>(cells), 2) };
        float again = ConcealmentValue.ZoneValue(darkness, adept, all, cells, already, none, 3, out _);
        Assert(Mathf.Approximately(again, 0f), "Darkness where darkness already is changes nothing (0)", "value " + again);

        // The knight's side darkened: Daylight over the enemy darkness.
        DarknessAreaEffect zone = null;
        try
        {
            zone = new GameObject("ConcealmentValueTest_EnemyDarkness").AddComponent<DarknessAreaEffect>();
            foreach (Vector2Int cell in cells)
                zone.AffectedCells.Add(cell);
            AreaEffectManager.Instance.RegisterAreaEffect(zone);
            DarknessAreaEffect.InvalidateVisionCache();
            var dark = new List<LightAgainstDarkness.Zone>();
            var lit = new List<LightAgainstDarkness.Zone>();
            LightAgainstDarkness.CurrentZones(dark, lit);
            float forKnight = ConcealmentValue.ZoneValue(daylight, knight, all, cells, dark, lit, 3, out string dayReason);
            Assert(forKnight > 0f, "Daylight over a darkness that hides the knight's foe is worth something to the knight's side", "value " + forKnight + " (" + dayReason + ")");
            float forAdept = ConcealmentValue.ZoneValue(daylight, adept, all, cells, dark, lit, 3, out _);
            Assert(forAdept < 0f, "The same Daylight costs the weak caster's side", "value " + forAdept);
        }
        finally
        {
            if (zone != null)
            {
                AreaEffectManager.Instance.UnregisterAreaEffect(zone);
                Object.DestroyImmediate(zone.gameObject);
            }
            DarknessAreaEffect.InvalidateVisionCache();
        }
        float daylightNoDark = ConcealmentValue.ZoneValue(daylight, knight, all, cells, none, none, 3, out _);
        Assert(Mathf.Approximately(daylightNoDark, 0f), "Daylight with no magical darkness in play is worth 0", "value " + daylightNoDark);
    }

    private static void TestFaerieFireAimsAtBelief(List<CharacterController> made)
    {
        AreaAimSearch.ClearCache();
        SpellData ff = SpellDatabase.GetSpell(SpellNames.FAERIE_FIRE);
        CharacterController druid = Make(made, "Aim Druid", CharacterTeam.Enemy, 60, 0, 5, "Druid");
        CharacterController ally = Make(made, "Aim Ally", CharacterTeam.Enemy, 66, 1, 5);
        CharacterController ghost = Make(made, "Aim Invisible", CharacterTeam.Player, 66, 0, 5);
        AddEffect(ghost, SpellNames.INVISIBILITY);
        ghost.ApplyInvisibilityEffect(10, ghost);
        var all = new List<CharacterController> { druid, ally, ghost };

        Assert(!druid.CanVisuallyPerceive(ghost), "Control: the druid cannot see the invisible hero");
        AreaPlacement unknown = AreaAimSearch.FindBest(ff, druid, all, null);
        Assert(unknown == null, "Faerie Fire is not aimed at a foe the caster has never located", unknown != null ? unknown.ToString() : "");

        LastKnownPositionTracker tracker = LastKnownPositionTracker.Ensure(druid);
        tracker.UpdateLastKnownPosition(ghost);
        AreaAimSearch.ClearCache();
        AreaPlacement known = AreaAimSearch.FindBest(ff, druid, all, null);
        Assert(known != null && known.Cells.Contains(new Vector2Int(66, 0)) && known.Score > 0f,
            "Faerie Fire is aimed at the square the caster last knew the invisible foe in, and is worth something there",
            known != null ? known.ToString() : "no aim");
        AreaAimSearch.ClearCache();
    }

    /// <summary>
    /// Batch 16 step 8b review: the zone value reads the squares the caster believes, so an invisible foe it has never
    /// located (here beside the caster, nearer than the foe it sees) changes nothing.
    /// </summary>
    private static void TestZoneValueIgnoresUnlocatedFoe(List<CharacterController> made)
    {
        SpellData darkness = SpellDatabase.GetSpell(SpellNames.DARKNESS);
        CharacterController adept = Make(made, "Unlocated Adept", CharacterTeam.Enemy, 80, 0, 1, "Wizard");
        CharacterController knight = Make(made, "Unlocated Knight", CharacterTeam.Player, 82, 0, 8);
        CharacterController ghost = Make(made, "Unlocated Ghost", CharacterTeam.Player, 79, 0, 8);
        AddEffect(ghost, SpellNames.INVISIBILITY);
        ghost.ApplyInvisibilityEffect(10, ghost);
        var cells = new HashSet<Vector2Int>();
        for (int x = 78; x <= 83; x++)
            cells.Add(new Vector2Int(x, 0));
        var none = new List<LightAgainstDarkness.Zone>();
        Assert(!adept.CanVisuallyPerceive(ghost) && !TargetNumbers.BelievedSquareOf(adept, ghost).HasValue,
            "Control: the adept neither sees nor has located the invisible foe");
        float without = ConcealmentValue.ZoneValue(darkness, adept, new List<CharacterController> { adept, knight }, cells, none, none, 3, out _);
        float with = ConcealmentValue.ZoneValue(darkness, adept, new List<CharacterController> { adept, knight, ghost }, cells, none, none, 3, out string reason);
        Assert(Mathf.Abs(with - without) < 0.001f,
            "An invisible foe the caster never located does not change the Darkness value (no omniscient square)",
            "with " + with + ", without " + without + " (" + reason + ")");
    }

    /// <summary>
    /// Batch 16 step 8b review: a light that suppresses a darkness leaves the attack's other concealment. A blurred knight
    /// in an enemy darkness keeps its Blur's 20% under Daylight, so the Daylight is worth only the knight's own gain.
    /// </summary>
    private static void TestDaylightKeepsOtherConcealment(List<CharacterController> made)
    {
        SpellData daylight = SpellDatabase.GetSpell(SpellNames.DAYLIGHT);
        CharacterController adept = Make(made, "Blur Adept", CharacterTeam.Enemy, 100, 0, 1, "Wizard");
        CharacterController knight = Make(made, "Blur Knight", CharacterTeam.Player, 101, 0, 8);
        AddEffect(knight, SpellNames.BLUR);
        var all = new List<CharacterController> { adept, knight };
        var cells = new HashSet<Vector2Int> { new Vector2Int(100, 0), new Vector2Int(101, 0) };
        DarknessAreaEffect zone = null;
        try
        {
            zone = new GameObject("ConcealmentValueTest_BlurDarkness").AddComponent<DarknessAreaEffect>();
            foreach (Vector2Int cell in cells)
                zone.AffectedCells.Add(cell);
            AreaEffectManager.Instance.RegisterAreaEffect(zone);
            DarknessAreaEffect.InvalidateVisionCache();
            Assert(TargetNumbers.MissChanceAgainst(null, adept, knight, false) == 20
                   && TargetNumbers.MissChanceWithoutMagicalDarknessAgainst(null, adept, knight, false) == 20
                   && TargetNumbers.MissChanceWithoutMagicalDarknessAgainst(null, knight, adept, false) == 0,
                "Without magical darkness the blurred knight keeps 20%, the adept has none");
            var dark = new List<LightAgainstDarkness.Zone>();
            var lit = new List<LightAgainstDarkness.Zone>();
            LightAgainstDarkness.CurrentZones(dark, lit);
            float value = ConcealmentValue.ZoneValue(daylight, knight, all, cells, dark, lit, 3, out string reason);
            float expected = AttackValue.ExpectedRoundDamage(knight, TargetNumbers.ArmorClassOf(null, adept), adept) * 0.2f * 3f;
            Assert(Mathf.Abs(value - expected) < 0.01f,
                "Daylight over a blurred knight's darkness is worth the knight's gain only (the adept still faces the Blur's 20%)",
                "value " + value + ", expected " + expected + " (" + reason + ")");
        }
        finally
        {
            if (zone != null)
            {
                AreaEffectManager.Instance.UnregisterAreaEffect(zone);
                Object.DestroyImmediate(zone.gameObject);
            }
            DarknessAreaEffect.InvalidateVisionCache();
        }
    }

    /// <summary>
    /// Batch 16 step 8b review: the tracker keeps the elevation an unseen foe was last seen at, and the caster believes it
    /// there (TargetNumbers.BelievedElevationOf); a foe it sees is believed at its true height.
    /// </summary>
    private static void TestFaerieFireBelievedHeight(List<CharacterController> made)
    {
        CharacterController druid = Make(made, "Height Druid", CharacterTeam.Enemy, 120, 0, 5, "Druid");
        CharacterController imp = Make(made, "Height Imp", CharacterTeam.Player, 124, 0, 5);
        imp.SetElevation(15, "test");
        LastKnownPositionTracker tracker = LastKnownPositionTracker.Ensure(druid);
        tracker.UpdateLastKnownPosition(imp);
        Assert(TargetNumbers.BelievedElevationOf(druid, imp) == 15 && tracker.GetLastKnownElevation(imp) == 15,
            "A seen flier is believed at its height, and the tracker records it");
        AddEffect(imp, SpellNames.INVISIBILITY);
        imp.ApplyInvisibilityEffect(10, imp);
        imp.SetElevation(0, "test");
        Assert(!druid.CanVisuallyPerceive(imp) && TargetNumbers.BelievedElevationOf(druid, imp) == 15,
            "Once unseen it is believed at the height it was last seen at (15 ft.), not its true one");
        tracker.ForgetTarget(imp);
        Assert(!TargetNumbers.BelievedElevationOf(druid, imp).HasValue, "A forgotten foe has no believed height");
    }
}
}
#endif
