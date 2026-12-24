using System.Collections.Generic;
using System.Reflection;
using Tests.Utilities;
using UnityEngine;

namespace Tests.Combat
{
/// <summary>
/// The light of the battlefield (LightField) and what it does to sight and to a creature in the dark (batch 17 step 5; PHB
/// p.164-165, DMG p.302, readings DR1 and DR2). What darkness does to movement is in MovementLegalityTests, to a gaze in
/// GazeRulesTests, to a path in PathSearchTests.
/// Play mode only: CharacterController.Init and the zones need Awake (TST-009).
/// </summary>
public static class LightFieldTests
{
    private static int _passed;
    private static int _failed;
    private static readonly List<CharacterController> _created = new List<CharacterController>();
    private static readonly Vector2Int Here = new Vector2Int(-100, -100);

    public static void RunAll()
    {
        _passed = 0;
        _failed = 0;
        Debug.Log("====== LIGHT FIELD TESTS ======");
        TestHelpers.EnsureCoreDatabasesInitialized();
        try
        {
            TestBrightByDefault();
            TestSourcesAndEyes();
            TestBearer();
            TestSpells();
            TestWhoSeesWhom();
            TestDarkvisionEdge();
            TestBigCreatureHalfLit();
            TestCreatureInTheDark();
            TestAttacksInTheDark();
            TestResets();
        }
        finally
        {
            LightField.Clear();
            TestHelpers.DestroyCharacters(_created.ToArray());
            _created.Clear();
        }
        Debug.Log($"====== Light Field Results: {_passed} passed, {_failed} failed ======");
    }

    private static void Assert(bool condition, string testName, string detail = "")
    {
        if (condition)
        {
            _passed++;
            Debug.Log($"  PASS: {testName}");
        }
        else
        {
            _failed++;
            Debug.LogError($"  FAIL: {testName} {detail}");
        }
    }

    private static void Expect(string what, string got, string want) => Assert(got == want, what + ": " + want, "got " + got);

    private static CharacterController Create(string name, int east, string race = "Human", string className = "Fighter")
    {
        CharacterController c = TestHelpers.CreateCharacter("LF_" + name, className, level: 5, dex: 16, gridPosition: Here + new Vector2Int(east, 0));
        c.Stats.Race = RaceDatabase.GetRace(race);
        c.GridPosition = Here + new Vector2Int(east, 0);
        StatusEffectManager effects = c.StatusEffectManager ?? c.gameObject.AddComponent<StatusEffectManager>();
        effects.Init(c.Stats);
        _created.Add(c);
        return c;
    }

    private static LightSource Torch(int east = 0) => new LightSource("Torch", 20, 40).LyingAt(Here + new Vector2Int(east, 0));

    /// <summary>The light 5 ft. to the east of the source and so on, one letter a square.</summary>
    private static string Row(CreatureSenses eyes, int squares, int feet = 0)
    {
        string row = string.Empty;
        for (int x = 1; x <= squares; x++)
            row += LightField.At(Here + new Vector2Int(x, 0), feet, eyes).ToString()[0];
        return row;
    }

    /// <summary>What <paramref name="viewer"/> sees of <paramref name="subject"/>: "seen 0/20" is the concealment against a melee and a ranged attack.</summary>
    private static string View(CharacterController viewer, CharacterController subject)
        => (viewer.CanVisuallyPerceive(subject) ? "seen " : "unseen ") + subject.GetConcealmentMissChance(viewer, false) + "/" + subject.GetConcealmentMissChance(viewer, true);

    private static void TestBrightByDefault()
    {
        CharacterController human = Create("Default", 0);
        LightField.Add(Torch());
        Assert(LightField.Ambient == LightLevel.Bright && !LightField.CanHide && LightField.At(Here, 0, null) == LightLevel.Bright && !SightRules.IsBlindedByDarkness(human),
            "A room is bright unless something says otherwise");
        LightField.Clear();
        Assert(LightField.Sources.Count == 0, "Clear takes the sources");
    }

    private static void TestSourcesAndEyes()
    {
        var elf = new CreatureSenses().WithLowLight();
        var dragon = new CreatureSenses { LowLightBright = 2, LowLightShadowy = 4 };
        var owl = new CreatureSenses { LowLightBright = 2, LowLightShadowy = 5 };
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            Expect("A torch to a human: bright to 20 ft., dim to 40", Row(null, 10), "BBBBSSSSDD");
            Expect("To low-light vision twice as far (PHB p.165)", Row(elf, 18), "BBBBBBBBSSSSSSSSDD");
            Assert(Row(dragon, 33) == new string('B', 8) + new string('S', 24) + "D", "To a dragon twice and four times (MM p.69)", Row(dragon, 33));
            Assert(Row(owl, 41) == new string('B', 8) + new string('S', 32) + "D", "To a giant owl five times in dim light (MM p.205)", Row(owl, 41));
            Expect("Darkvision is no light", Row(new CreatureSenses { DarkvisionFeet = 60 }, 10), "BBBBSSSSDD");
            Expect("20 ft. up the light reaches less far (the 5-10-5 count over the height)", Row(null, 8, 20), "BSSSSSDD");
        }, Torch());
        TestHelpers.InLight(LightLevel.Shadowy, () =>
        {
            Expect("A dim room with a torch in it", Row(null, 10), "BBBBSSSSSS");
            Expect("Is bright to low-light vision (DMG p.296)", Row(elf, 10), "BBBBBBBBBB");
        }, Torch());
        TestHelpers.InLight(LightLevel.Dark, () => Expect("Two sources: the better light of each square", Row(null, 12), "BBBBSSSSBBBB"),
            Torch(), new LightSource("Lamp", 10, 10).LyingAt(Here + new Vector2Int(11, 0)));
    }

    private static void TestBearer()
    {
        CharacterController bearer = Create("Bearer", 0), foe = Create("BearerFoe", 6);
        var torch = new LightSource("Torch", 20, 40).BorneBy(bearer);
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            Expect("A light goes along with its bearer", Row(null, 9), "BBBBSSSSD");
            bearer.GridPosition = Here + new Vector2Int(2, 0);
            Expect("Also after it moved", Row(null, 11), "BBBBBBSSSSD");
            bearer.ApplyInvisibilityEffect(10, bearer, isMoving: false);
            Assert(Row(null, 7) == "BBBBBBS" && !foe.CanVisuallyPerceive(bearer) && bearer.CanVisuallyPerceive(foe), "An invisible bearer's light shines, the bearer stays unseen (PHB p.245)", Row(null, 7) + " " + View(foe, bearer));
            torch.LyingAt(Here);
            Expect("Laid down, it shines from its square", Row(null, 9), "BBBBSSSSD");
            torch.BorneBy(bearer);
            bearer.MarkRemovedFromPlay();
            Expect("A bearer out of play takes its light away", Row(null, 3), "DDD");
            torch.BorneBy(foe);
            foe.ResetForNewCreature();
            Assert(LightField.Sources.Count == 0, "A slot's next creature does not bear the old one's light (CRE-046)");
        }, torch);
    }

    /// <summary>Darkness and Daylight in a dark room (PHB p.216-217; LightAgainstDarkness).</summary>
    private static void TestSpells()
    {
        void Zones(int x0, int x1, bool dark, bool light, System.Action body)
        {
            System.Action inner = light ? () => TestHelpers.InZone<DaylightAreaEffect>(Here.x + x0, Here.x + x1, Here.y, Here.y, body) : body;
            if (dark)
                TestHelpers.InZone<DarknessAreaEffect>(Here.x + x0, Here.x + x1, Here.y, Here.y, inner);
            else
                inner();
        }
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            Zones(3, 6, true, false, () => Expect("A Darkness is dim, over a torch and in the dark", Row(null, 10), "BBSSSSSSDD"));
            Zones(7, 10, true, false, () => Expect("Dim also where nothing burns", Row(null, 11), "BBBBSSSSSSD"));
            Zones(7, 10, false, true, () => Expect("A Daylight is bright", Row(null, 11), "BBBBSSBBBBD"));
            Zones(3, 10, true, true, () => Expect("Where they meet, the light that was there (PHB p.216)", Row(null, 11), "BBBBSSSSDDD"));
        }, Torch());
        TestHelpers.InLight(LightLevel.Dark, () =>
            Zones(1, 6, true, false, () => Expect("A light spell of the darkness's level shines in it, a lower one does not", Row(null, 8), "BBSSSSDD")),
            new LightSource("Second level", 10, 10, spellLevel: 2).LyingAt(Here), new LightSource("First level", 40, 40, spellLevel: 1).LyingAt(Here + new Vector2Int(-2, 0)));
        LightSpellsInDarkness(Zones);

        CharacterController human = Create("SpellHuman", 0), dwarf = Create("SpellDwarf", 0, "Dwarf"), subject = Create("SpellSubject", 3);
        TestHelpers.InLight(LightLevel.Dark, () => Zones(-1, 6, true, false, () =>
        {
            Expect("Magical darkness in a dark room: a human sees by its dim light, at 20%", View(human, subject), "seen 20/20");
            Expect("A dwarf too, darkvision or not", View(dwarf, subject), "seen 20/20");
            Assert(!SightRules.IsBlindedByDarkness(human), "Nobody is blinded in it (R5)");
        }));
    }

    /// <summary>
    /// A Darkness (2nd level) around a viewer and a subject 30 ft. apart, with a light beside the subject: one test decides the
    /// square's light and whether the darkness conceals what stands in it (PHB p.216), in a dark room and in a bright one.
    /// </summary>
    private static void LightSpellsInDarkness(System.Action<int, int, bool, bool, System.Action> zones)
    {
        CharacterController human = Create("LitHuman", 0), elf = Create("LitElf", 0, "Elf"), subject = Create("LitSubject", 6);
        Vector2Int beside = Here + new Vector2Int(7, 0);
        void In(LightLevel room, LightSource light, System.Action body) => TestHelpers.InLight(room, () => zones(6, 8, true, false, body), light);
        foreach (LightLevel room in new[] { LightLevel.Dark, LightLevel.Bright })
        {
            string where = " (" + room.ToString().ToLowerInvariant() + " room)";
            In(room, new LightSource("Second level", 5, 5, spellLevel: 2).LyingAt(beside), () =>
                Expect("A light spell of the darkness's level lifts its concealment" + where, View(human, subject), "seen 0/0"));
            In(room, new LightSource("First level", 5, 5, spellLevel: 1).LyingAt(beside), () =>
                Expect("A lower one does not" + where, View(human, subject), "seen 20/20"));
            In(room, new LightSource("Second level", 5, 5, spellLevel: 2).LyingAt(beside + new Vector2Int(1, 0)), () =>
                Expect("10 ft. off its 5 ft. reach an elf's eyes, not a human's" + where, View(human, subject) + ", " + View(elf, subject), "seen 20/20, seen 0/0"));
            In(room, new LightSource("Second level", 5, 5, spellLevel: 2).LyingAt(beside), () =>
            {
                string ground = View(human, subject);
                subject.SetElevation(10, "test");
                Expect("On the ground beside it lit, 10 ft. up still in the darkness and out of its reach" + where, ground + ", " + View(human, subject), "seen 0/0, seen 20/20");
                subject.SetElevation(0, "test");
            });
            CharacterController bearer = Create("LitBearer" + room, 7);
            In(room, new LightSource("Second level", 5, 5, spellLevel: 2).BorneBy(bearer), () =>
            {
                string near = View(human, subject);
                bearer.GridPosition = Here + new Vector2Int(20, 0);
                Expect("It goes with its bearer" + where, near + ", " + View(human, subject), "seen 0/0, seen 20/20");
            });
        }
        // As if no darkness were in play (the AI's value of a Daylight, ConcealmentValue): the room's own light is left.
        string Without(LightLevel room, LightSource light = null)
        {
            string got = null;
            TestHelpers.InLight(room, () => zones(6, 8, true, false, () => got = subject.GetMissChanceWithoutMagicalDarkness(human) + "/" + subject.GetMissChanceWithoutMagicalDarkness(human, true)),
                light != null ? new[] { light } : new LightSource[0]);
            return got;
        }
        Expect("Without the darkness: a dark, a dim and a bright room", string.Join(", ", Without(LightLevel.Dark), Without(LightLevel.Shadowy), Without(LightLevel.Bright)), "50/50, 20/20, 0/0");
        Expect("And a torch that the darkness put out", Without(LightLevel.Dark, new LightSource("Torch", 20, 40).LyingAt(beside)), "0/0");
    }

    /// <summary>Viewer by subject in a dark and in a dim room, 15 ft. apart: the light on the subject decides (DR1).</summary>
    private static void TestWhoSeesWhom()
    {
        CharacterController human = Create("Human", 0), elf = Create("Elf", 0, "Elf"), dwarf = Create("Dwarf", 0, "Dwarf"), grimlock = Create("Grimlock", 0), devil = Create("Devil", 0),
            subject = Create("Subject", 3);
        grimlock.Stats.Senses = new CreatureSenses { Sightless = true };
        devil.Stats.Senses = new CreatureSenses { SeesInMagicalDarkness = true };
        string Views() => string.Join(", ", new[] { human, elf, dwarf, grimlock, devil }.ConvertAllViews(v => View(v, subject)));
        const string plain = "seen 0/0", dim = "seen 20/20", dark = "unseen 50/50";

        Expect("Bright room", Views(), string.Join(", ", plain, plain, plain, plain, plain));
        TestHelpers.InLight(LightLevel.Shadowy, () =>
        {
            Expect("Dim room: 20% for a human alone", Views(), string.Join(", ", dim, plain, plain, plain, plain));
            SightLook look = SightRules.Look(human, subject);
            Assert(look.Sees && look.Concealment == 20 && look.Cause == SightCause.Shadowy && look.Why == "dim light", "Its cause", look.Cause + " " + look.Why);
            Expect("The log's words", subject.DescribeConcealment(human, false), "Target is in dim light (20% miss chance)");
        });
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            Expect("Dark room: hidden from whoever lacks darkvision", Views(), string.Join(", ", dark, dark, plain, plain, plain));
            SightLook look = SightRules.Look(human, subject);
            Assert(!look.Sees && look.Concealment == 50 && look.Cause == SightCause.Dark && look.Why == "Darkness", "Its cause", look.Cause + " " + look.Why);
            Expect("The log's words", subject.DescribeConcealment(human, false), "Target is in the dark (50% miss chance)");
            Assert(SightRules.IsHiddenByDarkness(human, subject) && !SightRules.IsHiddenByDarkness(dwarf, subject) && !SightRules.IsHiddenByDarkness(human, human), "IsHiddenByDarkness agrees");
            Assert(SightRules.HasLineOfSight(human, subject), "The dark is no fog: the line of sight stays");

            subject.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.FAERIE_FIRE).Clone(), "Test", 5);
            Assert(!subject.IsOutlinedByFaerieFire || View(human, subject) == plain, "Faerie Fire's outline shows it (PHB p.229)", View(human, subject));
            Assert(subject.IsOutlinedByFaerieFire, "Fixture: the outline is on");
            subject.StatusEffectManager.RemoveEffectsBySpellId(DND35e.Identifiers.SpellNames.FAERIE_FIRE);
        });
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            Expect("A lit subject is seen from the dark (DMG p.22, p.67)", View(human, subject), plain);
            Expect("And does not see whoever stands there", View(subject, human), dark);
        }, new LightSource("Ember", 5, 5).LyingAt(Here + new Vector2Int(3, 0)));
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            Expect("A subject in a torch's dim light is concealed from a human", View(human, subject), dim);
            Expect("Not from an elf, whose bright light reaches as far", View(elf, subject), plain);
        }, new LightSource("Lamp", 10, 20).LyingAt(Here + new Vector2Int(6, 0)));
        human.ApplyCondition(CombatConditionType.Blinded, 5, "Test");
        TestHelpers.InLight(LightLevel.Dark, () => Assert(SightRules.Look(human, subject).Cause == SightCause.Blinded && SightRules.Look(human, subject).Concealment == 50, "A blinded viewer is blinded first"));
    }

    private static void TestDarkvisionEdge()
    {
        CharacterController dwarf = Create("EdgeDwarf", 0, "Dwarf"), subject = Create("EdgeSubject", 12);
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            string at60 = View(dwarf, subject);
            subject.GridPosition = Here + new Vector2Int(13, 0);
            Expect("Darkvision 60 ft.: seen at 60, not at 65", at60 + ", " + View(dwarf, subject), "seen 0/0, unseen 50/50");
            subject.GridPosition = Here + new Vector2Int(8, 8);
            string diagonal = View(dwarf, subject);
            subject.GridPosition = Here + new Vector2Int(9, 9);
            Expect("Diagonals count 1-2-1: 8 are 60 ft., 9 are 65", diagonal + ", " + View(dwarf, subject), "seen 0/0, unseen 50/50");
            subject.GridPosition = Here + new Vector2Int(12, 0);
            subject.SetElevation(20, "test");
            Assert(!dwarf.CanVisuallyPerceive(subject), "A height counts too");
            subject.SetElevation(0, "test");
        });
        TestHelpers.InLight(LightLevel.Shadowy, () =>
        {
            subject.GridPosition = Here + new Vector2Int(13, 0);
            Expect("Beyond it, dim light is dim for a dwarf too", View(dwarf, subject), "seen 20/20");
        });
    }

    private static void TestBigCreatureHalfLit()
    {
        CharacterController archer = Create("HalfArcher", 0), ogre = Create("HalfOgre", 3);
        ogre.Stats.CurrentSizeCategory = SizeCategory.Large; // (3,0)-(4,1)
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            Expect("From 15 ft. a creature half in the light is seen, with 20%", View(archer, ogre), "seen 20/20");
            archer.GridPosition = Here + new Vector2Int(2, 0);
            Expect("Beside it a melee attacker has no trouble (PHB p.152)", View(archer, ogre), "seen 0/20");
            Assert(!SightRules.IsBlindedByDarkness(ogre), "Half in the light it is not blinded");
        }, new LightSource("Ember", 5, 5).LyingAt(Here + new Vector2Int(2, 0)));
        TestHelpers.InLight(LightLevel.Dark, () => Assert(SightRules.IsBlindedByDarkness(ogre) && View(archer, ogre) == "unseen 50/50", "Wholly in the dark it is hidden, and blind itself"));
    }

    private static readonly MethodInfo SneakDexGate = typeof(CharacterController).GetMethod("IsTargetDeniedDexForSneakAttack", BindingFlags.Instance | BindingFlags.NonPublic);

    /// <summary>What follows a creature that the dark blinds (DR2; DMG p.302): its AC, its skills, reading.</summary>
    private static void TestCreatureInTheDark()
    {
        CharacterController human = Create("InDark", 0), dwarf = Create("InDarkDwarf", 0, "Dwarf"), barbarian = Create("InDarkBarbarian", 0, className: "Barbarian"), blinded = Create("InDarkBlinded", 0);
        blinded.ApplyCondition(CombatConditionType.Blinded, 10, "Test");
        string Numbers(CharacterController c) => c.Stats.ArmorClass + " AC, Hide " + c.Stats.GetConditionSkillModifier("Hide") + ", Climb " + c.Stats.GetConditionSkillModifier("Climb") + ", Search " + c.Stats.GetConditionSkillModifier("Search") + ", Listen " + c.Stats.GetConditionSkillModifier("Listen");
        string litHuman = Numbers(human), litDwarf = Numbers(dwarf), litBlinded = Numbers(blinded);
        int dex = human.Stats.DexToArmorClass, ac = human.Stats.ArmorClass;
        Assert(dex > 0, "Fixture: a Dexterity bonus to lose", dex.ToString());
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            Expect("No Dexterity bonus, -2 AC and -4 on Search and on Strength and Dexterity skills", Numbers(human), (ac - dex - 2) + " AC, Hide -4, Climb -4, Search -4, Listen 0");
            Expect("The numbers of the Blinded condition", Numbers(human), litBlinded);
            Expect("A blinded creature has them once", Numbers(blinded), litBlinded);
            Expect("A dwarf keeps its own", Numbers(dwarf), litDwarf);
            Assert(barbarian.Stats.HasUncannyDodge && barbarian.Stats.DeniedDexToAcByCondition, "Uncanny dodge does not help a creature that cannot see, as when blinded");
            object[] args = { human, true, false, UnseenAttacker.Capture(dwarf, human), null };
            Assert((bool)SneakDexGate.Invoke(dwarf, args) && ((string)args[4]).Contains("by the dark"), "Its lost Dexterity bonus opens it to a sneak attack", (string)args[4]);
            Assert(ScrollValidator.Validate(human, new ItemData()).FailureReason == "This is not a scroll.", "Fixture: the scroll test runs");
            ItemData scroll = AnyScroll();
            Assert(scroll != null && ScrollValidator.Validate(human, scroll).FailureReason.Contains("too dark") && !(ScrollValidator.Validate(dwarf, scroll).FailureReason ?? "").Contains("dark"),
                "No reading of scrolls in the dark (DMG p.302), but with darkvision", scroll != null ? ScrollValidator.Validate(human, scroll).FailureReason : "no scroll");
        });
        Expect("In the light again as before", Numbers(human), litHuman);
        TestHelpers.InLight(LightLevel.Shadowy, () => Expect("Dim light takes nothing", Numbers(human), litHuman));
        TestHelpers.InLight(LightLevel.Dark, () => Expect("Nor the dark on a lit square", Numbers(human), litHuman), new LightSource("Candle", 0, 5).LyingAt(Here));
    }

    private static ItemData AnyScroll()
    {
        foreach (ItemData item in ItemDatabase.AllItems)
            if (item != null && item.IsScroll)
                return item; // only read
        return null;
    }

    /// <summary>The pair's part of being blinded (DMG p.302, DR2) in attacks.</summary>
    private static void TestAttacksInTheDark()
    {
        CharacterController human = Create("AtkHuman", 0), foe = Create("AtkFoe", 1, "Dwarf"), lit = Create("AtkLit", 6);
        UnseenAttacker before = UnseenAttacker.Capture(foe, human);
        Assert(!before.DeniesTargetDex(false), "Lit: a foe in plain view");
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            Assert(!SightRules.Sees(human, foe) && SightRules.SeesOrStrikesBlind(human, foe), "A creature that the dark blinds may still strike at a foe it cannot see (a stopgap until step 8)");
            Assert(!SightRules.SeesOrStrikesBlind(lit, foe), "One in the light does not aim at what the dark hides, no more than at a foe in fog");
            Assert(SightRules.SeesOrStrikesBlind(human, lit), "From the dark a lit foe is an ordinary target");
            UnseenAttacker u = UnseenAttacker.Capture(foe, human);
            Assert(u.DeniesTargetDex(false) && u.AttackBonus(false) == 0, "The foe strikes from the dark: no Dexterity bonus against it, and no +2 for being invisible", u.AttackBonus(false).ToString());
            Assert(UnseenAttacker.Capture(human, lit).DeniesTargetDex(true), "A lit creature loses it against an archer in the dark");
            Assert(!PrecisionRules.FavoredEnemyDamageCounts(human, foe) && PrecisionRules.FavoredEnemyDamageCounts(human, lit) && PrecisionRules.FavoredEnemyDamageCounts(foe, human), "Favored enemy damage follows the pair");
            Assert(foe.HasTotalConcealment(human) && !human.HasTotalConcealment(foe), "Total concealment one way: the human threatens no attack of opportunity");
        }, new LightSource("Ember", 5, 5).LyingAt(Here + new Vector2Int(6, 0)));
        foe.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(DND35e.Identifiers.SpellNames.BLINK).Clone(), "Test", 10);
        human.ApplySeeInvisibilityEffect(10, human);
        int litBlink = foe.GetBlinkMissChanceAgainst(human);
        TestHelpers.InLight(LightLevel.Dark, () => Assert(litBlink == 20 && foe.GetBlinkMissChanceAgainst(human) == 50, "See Invisibility gives nothing against what the dark hides", litBlink + ", " + foe.GetBlinkMissChanceAgainst(human)));
    }

    private static void TestResets()
    {
        LightField.Ambient = LightLevel.Dark;
        LightField.Add(Torch());
        int tinted = 0;
        SquareGrid grid = GameManager.Instance != null ? GameManager.Instance.Grid : null;
        SpriteRenderer tint = null;
        if (grid != null)
            foreach (SquareCell cell in grid.Cells.Values)
                foreach (SpriteRenderer r in cell.GetComponentsInChildren<SpriteRenderer>())
                    if (r.gameObject.name == "LightTint" && r.enabled)
                    {
                        tinted++;
                        tint = r;
                    }
        Assert(grid == null || tinted == grid.Cells.Count, "Every dark square of the map is tinted", tinted.ToString());
        LightField.Clear();
        Assert(LightField.Ambient == LightLevel.Bright && LightField.Sources.Count == 0 && (tint == null || !tint.enabled), "Clear: bright again, no source and no tint");
    }

    private static List<string> ConvertAllViews(this CharacterController[] viewers, System.Func<CharacterController, string> view)
    {
        var views = new List<string>();
        foreach (CharacterController v in viewers)
            views.Add(view(v));
        return views;
    }
}
}
