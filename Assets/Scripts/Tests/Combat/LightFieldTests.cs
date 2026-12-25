using System.Collections.Generic;
using DND35e.Identifiers;
using System.Reflection;
using Tests.Utilities;
using UnityEngine;

namespace Tests.Combat
{
/// <summary>
/// The light of the battlefield (LightField) and what it does to sight and to a creature in the dark (batch 17 step 5; PHB
/// p.164-165, DMG p.302, readings DR1 and DR2), and who bears which light (LightBearers, step 5b; PHB Table 9-7). What
/// darkness does to movement is in MovementLegalityTests, to a gaze in GazeRulesTests, to a path in PathSearchTests.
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
            TestLightTable();
            TestHeldAndDropped();
            TestBullseyeCone();
            TestSpellsThatShine();
            TestCastLevel();
            TestWildShape();
            TestFlamingSphere();
            TestGlow();
            TestSleetPutsOutFlames();
            TestDaylightBeyondItsZone();
            TestDarkvisionSpell();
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
        grimlock.Stats.Senses = new CreatureSenses { Sightless = true, BlindsightFeet = 40 };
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
            Assert(!SightRules.Sees(human, foe) && SightRules.SeesOrStrikesBlind(human, foe), "A creature that the dark blinds may still strike at a foe it cannot see (the player's target list, a stopgap until step 8b)");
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

    // ── Who bears a light (step 5b) ──────────────────────────────────────────────────────────────────────────────

    private static ItemData Item(ItemID id) => ItemDatabase.CloneItem(id);

    private static global::Inventory Gear(CharacterController c) => c.InventoryComp.CharacterInventory;

    private static void Hold(CharacterController c, ItemData item, bool leftHand = true)
    {
        if (leftHand)
            Gear(c).LeftHandSlot = item;
        else
            Gear(c).RightHandSlot = item;
        Gear(c).RecalculateStats();
    }

    private static string Radii(LightEmission light) => light == null ? "none" : light.BrightFeet + "/" + light.ShadowyFeet + (light.IsCone ? " cone" : "") + (light.IsOpenFlame ? " flame" : "");

    /// <summary>PHB Table 9-7 (p.165), and what the copies of an item keep.</summary>
    private static void TestLightTable()
    {
        var table = new[]
        {
            (ItemID.GearCandle, "0/5 flame"), (ItemID.WeaponTorch, "20/40 flame"), (ItemID.GearLampCommon, "15/30 flame"), (ItemID.GearLanternBullseye, "60/120 cone"),
            (ItemID.GearLanternHooded, "30/60"), (ItemID.GearSunrod, "30/60"), (ItemID.GearEverburningTorch, "20/40"),
        };
        foreach ((ItemID id, string want) in table)
        {
            ItemData item = Item(id);
            Expect(item.Name, Radii(item.Light), want);
            Assert(id == ItemID.WeaponTorch || (item.Type == ItemType.Misc && !item.IsWeapon), item.Name + " is no weapon, so no random weapon either");
            Assert(item.CanEquipIn(EquipSlot.LeftHand) && item.CanEquipIn(EquipSlot.RightHand), item.Name + " is carried in a hand");
        }
        Assert(Item(ItemID.WeaponLongsword).Light == null, "A sword gives none");
        Expect("The spells", string.Join(", ", System.Array.ConvertAll(new[] { SpellNames.LIGHT, SpellNames.CONTINUAL_FLAME, SpellNames.DANCING_LIGHTS, SpellNames.FAERIE_FIRE, SpellNames.FIRE_SHIELD, SpellNames.DAYLIGHT },
            id => Radii(LightEmission.OfSpell(id)))), "20/40, 20/40, 20/40, 0/5, 10/20, none");
        Assert(NPCDatabase.Get("lantern_archon").Glow == LightEmission.TorchlikeGlow && NPCDatabase.Get("will_o_wisp").Clone().Glow == LightEmission.TorchlikeGlow && NPCDatabase.Get("goblin_warrior").Glow == null,
            "The lantern archon and the will-o'-wisp glow like a torch (MM p.16, p.256)");
        Expect("A giant fire beetle's glands (MM p.285), a celestial one's too", string.Join(", ", Radii(NPCDatabase.Get("giant_fire_beetle").Glow), Radii(With("celestial", "giant_fire_beetle").Glow)), "10/20, 10/20");
        NPCDefinition With(string template, string id = "goblin_warrior")
        {
            NPCDefinition def = NPCDatabase.Get(id).Clone();
            def.Glow ??= LightEmission.TorchlikeGlow;
            def.AppliedTemplateIds = new List<string> { template };
            return CreatureTemplateRegistry.ApplyTemplatesClone(def);
        }
        Assert(With("fiendish").Glow != null && With("werewolf").Glow != null && With("skeleton").Glow == null && With("zombie").Glow == null,
            "A template keeps a glow, but the undead ones, which take the special qualities (CRE-023)");
        var hoard = new DND35e.Treasure.TreasureResult();
        hoard.MundaneItems.Add(new DND35e.Treasure.MundaneItemResult { Name = "Everburning torch", Value = 110 });
        List<ItemData> found = TreasureItemConverter.ConvertAll(hoard, null).Items;
        Assert(found.Count == 1 && found[0].Light == LightEmission.EverburningTorch && found[0].KindId == ItemIDs.EVERBURNING_TORCH && found[0].CanEquipIn(EquipSlot.LeftHand) && found[0].BasePriceGp == 110,
            "The everburning torch of a hoard shines like one from the store");
    }

    private static void TestHeldAndDropped()
    {
        CharacterController bearer = Create("Holder", 0), other = Create("Holder2", 20);
        ItemData torch = Item(ItemID.WeaponTorch);
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            Gear(bearer).GeneralSlots[0] = torch;
            Gear(bearer).RecalculateStats();
            Expect("A torch in the pack gives no light", Row(null, 3), "DDD");
            Gear(bearer).GeneralSlots[0] = null;
            Hold(bearer, torch);
            Expect("In the hand it does", Row(null, 9), "BBBBSSSSD");
            Gear(bearer).RecalculateStats();
            Assert(LightField.Sources.Count == 1, "And only once, however often the gear is counted", LightField.Sources.Count.ToString());

            // Dropped the way SquareCell.AddGroundItem does it, before and after the gear is counted.
            Gear(bearer).LeftHandSlot = null;
            LightBearers.Dropped(torch, Here);
            Gear(bearer).RecalculateStats();
            bearer.GridPosition = Here + new Vector2Int(30, 0);
            Expect("Dropped it goes on burning where it lies (DR18)", Row(null, 9), "BBBBSSSSD");
            LightBearers.PickedUp(torch);
            Expect("Picked up it is dark there", Row(null, 3), "DDD");
            Hold(other, torch);
            Assert(LightField.At(other.GridPosition, 0, null) == LightLevel.Bright, "And shines in the next hand");

            Hold(other, null);
            Hold(other, Item(ItemID.GearCandle));
            Expect("A candle: dim light to 5 ft. and none bright, its own square included", string.Join(" ", LightField.At(other.GridPosition, 0, null), LightField.At(other.GridPosition + Vector2Int.right, 0, null),
                LightField.At(other.GridPosition + 2 * Vector2Int.right, 0, null)), "Shadowy Shadowy Dark");
            Hold(other, null);
            Assert(LightField.Sources.Count == 0, "An empty hand gives none");
        });

        SquareGrid grid = GameManager.Instance != null ? GameManager.Instance.Grid : null;
        SquareCell cell = grid != null ? grid.GetCell(new Vector2Int(4, 4)) : null;
        if (cell == null)
            return;
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            cell.AddGroundItem(torch);
            LightLevel lying = LightField.At(new Vector2Int(8, 4), 0, null);
            cell.RemoveGroundItem(torch);
            Assert(lying == LightLevel.Bright && LightField.At(new Vector2Int(8, 4), 0, null) == LightLevel.Dark, "A square's own items shine while they lie there", lying.ToString());
        });
    }

    /// <summary>A bullseye lantern's cone (PHB Table 9-7): the way the bearer last moved or attacked.</summary>
    private static void TestBullseyeCone()
    {
        CharacterController bearer = Create("Lantern", 0), foe = Create("LanternFoe", -5);
        ItemData lantern = Item(ItemID.GearLanternBullseye);
        LightLevel At(int x, int y) => LightField.At(Here + new Vector2Int(x, y), 0, null);
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            Hold(bearer, lantern);
            lantern.LightDirIndex = 2; // east
            Expect("Bright to 60 ft. and dim to 120 ahead", At(12, 0) + " " + At(13, 0) + " " + At(24, 0) + " " + At(25, 0), "Bright Shadowy Shadowy Dark");
            Expect("Nothing behind it and beside it", At(-1, 0) + " " + At(0, 2), "Dark Dark");
            Assert(!SightRules.IsBlindedByDarkness(bearer), "Its bearer is not in the dark");
            LightBearers.TurnsTo(bearer, foe);
            Expect("It turns to the foe its bearer attacks", At(-5, 0) + " " + At(5, 0), "Bright Dark");
            Vector2Int from = bearer.GridPosition;
            bearer.GridPosition = from + new Vector2Int(0, 1);
            LightBearers.Moved(bearer, from);
            Expect("And the way it moves", At(0, 6) + " " + At(-5, 1), "Bright Dark");
            bearer.GridPosition = from;
            LightBearers.Moved(bearer, from + new Vector2Int(0, 1), carried: true);
            Expect("But not when it is pushed, dragged or teleported", At(0, 5) + " " + At(0, -5), "Bright Dark");
            bearer.ExecuteSpecialAttack(SpecialAttackType.Feint, foe);
            Expect("A combat maneuver turns it as an attack does", At(-5, 0) + " " + At(0, 5), "Bright Dark");
            bearer.GridPosition = from + new Vector2Int(0, 1);
            LightBearers.Moved(bearer, from);
            Assert(LightField.At(Here + new Vector2Int(0, 24), 0, new CreatureSenses().WithLowLight()) == LightLevel.Bright, "Twice as far to low-light vision");
        });
    }

    private static ActiveSpellEffect Bewitch(CharacterController c, string spellId) => c.StatusEffectManager.AddEffect(SpellDatabase.GetSpell(spellId).Clone(), "Test", 5);

    private static void TestSpellsThatShine()
    {
        CharacterController bearer = Create("Shiner", 0);
        foreach (string id in new[] { SpellNames.LIGHT, SpellNames.CONTINUAL_FLAME, SpellNames.DANCING_LIGHTS, SpellNames.FAERIE_FIRE, SpellNames.FIRE_SHIELD })
            TestHelpers.InLight(LightLevel.Dark, () =>
            {
                Bewitch(bearer, id);
                string lit = Row(null, 9);
                bearer.StatusEffectManager.RemoveEffectsBySpellId(id);
                Expect(id + " shines while it lasts", lit + " " + Row(null, 9), (id == SpellNames.FAERIE_FIRE ? "SDDDDDDDD" : id == SpellNames.FIRE_SHIELD ? "BBSSDDDDD" : "BBBBSSSSD") + " DDDDDDDDD");
            });
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            Bewitch(bearer, SpellNames.LIGHT);
            TestHelpers.InZone<DarknessAreaEffect>(Here.x - 1, Here.x + 2, Here.y, Here.y, () =>
            {
                Expect("Light in a magical darkness gives none, inside or out (PHB p.248)", Row(null, 5), "SSDDD");
                bearer.GridPosition = Here + new Vector2Int(3, 0);
                Expect("Outside it shines again, and not into the darkness", Row(null, 5), "SSBBB");
                bearer.GridPosition = Here;
                TestHelpers.InZone<DaylightAreaEffect>(Here.x - 1, Here.x + 2, Here.y, Here.y, () =>
                    Expect("Where a Daylight cancels the darkness it shines too", Row(null, 5), "BBBBS"));
            });
            Bewitch(bearer, SpellNames.CONTINUAL_FLAME);
            TestHelpers.InZone<DarknessAreaEffect>(Here.x - 1, Here.x + 2, Here.y, Here.y, () =>
                Expect("A continual flame, of the darkness's level, shines in it (PHB p.216)", Row(null, 5), "BBBBS"));
            bearer.StatusEffectManager.RemoveEffectsBySpellId(SpellNames.LIGHT);
            TestHelpers.InZone<DarknessAreaEffect>(Here.x - 1, Here.x + 2, Here.y, Here.y, () =>
                Expect("One of a lower level does not brighten the darkness, but shines on beyond it: only Light fails in it", Row(null, 5), "SSBBS"), spellLevel: 3);
            bearer.StatusEffectManager.RemoveEffectsBySpellId(SpellNames.CONTINUAL_FLAME);
            foreach (string id in new[] { SpellNames.DANCING_LIGHTS, SpellNames.FIRE_SHIELD })
            {
                Bewitch(bearer, id);
                TestHelpers.InZone<DarknessAreaEffect>(Here.x - 1, Here.x + 1, Here.y, Here.y, () =>
                    Expect(id + " too, a fire being no light spell whatever its level", Row(null, 5), id == SpellNames.FIRE_SHIELD ? "SBSSD" : "SBBBS"));
                bearer.StatusEffectManager.RemoveEffectsBySpellId(id);
            }
            Hold(bearer, Item(ItemID.WeaponTorch));
            TestHelpers.InZone<DarknessAreaEffect>(Here.x - 1, Here.x + 2, Here.y, Here.y, () =>
                Expect("A torch does not brighten it, but burns on beyond it", Row(null, 5), "SSBBS"));
            Hold(bearer, null);
        });
        SpellData light = SpellDatabase.GetSpell(SpellNames.LIGHT), dark = SpellDatabase.GetSpell(SpellNames.DARKVISION);
        Assert((light.Descriptors & SpellDescriptor.Light) != 0 && (SpellDatabase.GetSpell(SpellNames.DANCING_LIGHTS).Descriptors & SpellDescriptor.Light) != 0, "Light and Dancing Lights are [Light] spells");
        Assert(!light.IsPlaceholder && !dark.IsPlaceholder && !PotionFactory.IsEligibleForPotion(light) && PotionFactory.IsEligibleForPotion(dark), "Both spells work; only Darkvision targets a creature, so only it can be a potion");
        Assert(AISpellcastingStrategist.HasNoModelledCombatEffect(light) && AISpellcastingStrategist.HasNoModelledCombatEffect(dark), "The AI casts neither in a fight");
    }

    private static void TestGlow()
    {
        CharacterController archon = Create("Archon", 0), foe = Create("ArchonFoe", 4);
        archon.Stats.Glow = LightEmission.TorchlikeGlow;
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            LightBearers.Sync(archon);
            archon.ApplyInvisibilityEffect(10, archon, isMoving: false);
            Assert(Row(null, 9) == "BBBBSSSSD" && !foe.CanVisuallyPerceive(archon), "A creature that glows lights the room, invisible or not", Row(null, 9));
            archon.Stats.CurrentHP = -20;
            archon.SyncHPStateFromCurrentHP();
            Assert(archon.IsDead && Row(null, 3) == "DDD", "Its glow ends with it", archon.IsDead + " " + Row(null, 3));
            CharacterController beetle = Create("Beetle", 0);
            beetle.Stats.Glow = LightEmission.BeetleGlow;
            LightBearers.Sync(beetle);
            string alive = Row(null, 5);
            beetle.Stats.CurrentHP = -20;
            beetle.SyncHPStateFromCurrentHP();
            Expect("A fire beetle's glands shine on after its death (MM p.285)", alive + " " + beetle.IsDead + " " + Row(null, 5), "BBSSD True BBSSD");
        });
    }

    /// <summary>Continual Flame is Clr 3, Sor/Wiz 2 (PHB p.213): only the cleric's shines in a 3rd-level darkness.</summary>
    private static void TestCastLevel()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null)
            return;
        CharacterController bearer = Create("FlameBearer", 0), cleric = Create("FlameCleric", 20, className: "Cleric"), wizard = Create("FlameWizard", 21, className: "Wizard");
        string Cast(CharacterController caster, CastSource source)
        {
            CastContext ctx = gm.BeginCast(SpellCastRequest.ForUiPrebuilt(caster, SpellDatabase.GetSpell(SpellNames.CONTINUAL_FLAME).Clone(), null, source));
            try { gm.ApplyContinualFlameEffect(caster, bearer, ctx.Request.Spell, null); }
            finally { gm.EndCast(ctx); }
            string row = string.Empty;
            TestHelpers.InZone<DarknessAreaEffect>(Here.x - 1, Here.x + 2, Here.y, Here.y, () => row = Row(null, 5), spellLevel: 3);
            return row;
        }
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            Expect("A wizard's flame, 2nd level, in a 3rd-level darkness", Cast(wizard, new CastSource()), "SSBBS");
            Expect("A cleric's, 3rd level, replaces it and shines there", Cast(cleric, new CastSource()), "BBBBS");
            Expect("The wizard's again changes nothing", Cast(wizard, new CastSource()), "BBBBS");
            bearer.StatusEffectManager.RemoveEffectsBySpellId(SpellNames.CONTINUAL_FLAME);
            Expect("A scroll's counts as the listed 2nd level, a cleric's use too", Cast(cleric, new CastSource { Kind = CastSourceKind.Scroll, ItemCasterLevel = 5 }), "SSBBS");
            bearer.StatusEffectManager.RemoveEffectsBySpellId(SpellNames.CONTINUAL_FLAME);
        });
    }

    /// <summary>What a druid wears melds into the shape with the light spells on it (PHB p.37).</summary>
    private static void TestWildShape()
    {
        CharacterController druid = Create("Druid", 0, className: "Druid");
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            Bewitch(druid, SpellNames.LIGHT);
            Hold(druid, Item(ItemID.WeaponTorch));
            string before = Row(null, 5);
            WildShapeResult shape = WildShapeRules.Assume(druid, "wolf_pack_hunter");
            Expect("A druid's torch and the Light on her gear are dark while she is a wolf " + shape.Refusal, before + " " + Row(null, 5), "BBBBS DDDDD");
            Bewitch(druid, SpellNames.DANCING_LIGHTS);
            Expect("Lights beside her, and a spell cast on the wolf, shine", Row(null, 5), "BBBBS");
            druid.StatusEffectManager.RemoveEffectsBySpellId(SpellNames.DANCING_LIGHTS);
            Bewitch(druid, SpellNames.CONTINUAL_FLAME);
            Expect("Continual Flame cast on the wolf", Row(null, 5), "BBBBS");
            druid.StatusEffectManager.RemoveEffectsBySpellId(SpellNames.CONTINUAL_FLAME);
            WildShapeRules.EndWithoutAction(druid, slain: false);
            Assert(LightField.Sources.Count == 2, "Back in her own form both shine again", LightField.Sources.Count.ToString());
        });
    }

    private static void TestFlamingSphere()
    {
        CharacterController caster = Create("SphereCaster", 20);
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            FlamingSphereEntity sphere = new GameObject("LF_Sphere").AddComponent<FlamingSphereEntity>();
            sphere.Initialize(caster, SpellDatabase.GetSpell(SpellNames.FLAMING_SPHERE), Here, 5, 20);
            string first = Row(null, 9);
            sphere.SetGridPosition(Here + new Vector2Int(5, 0));
            string rolled = Row(null, 9);
            sphere.PutOutLight();
            Expect("A flaming sphere lights what a torch does, where it rolls, until it ends (PHB p.232)", string.Join(" ", first, rolled, Row(null, 9)), "BBBBSSSSD BBBBBBBBB DDDDDDDDD");
            Object.DestroyImmediate(sphere.gameObject);
        });
    }

    /// <summary>Driving sleet puts out torches and small fires (PHB p.280, R6).</summary>
    private static void TestSleetPutsOutFlames()
    {
        CharacterController bearer = Create("Wet", 0);
        foreach ((ItemID id, bool goesOut) in new[] { (ItemID.WeaponTorch, true), (ItemID.GearCandle, true), (ItemID.GearLampCommon, true), (ItemID.GearLanternHooded, false), (ItemID.GearSunrod, false), (ItemID.GearEverburningTorch, false) })
        {
            ItemData item = Item(id);
            TestHelpers.InLight(LightLevel.Dark, () =>
            {
                Hold(bearer, item);
                LightBearers.PutOutFlamesOf(bearer);
                Assert(item.IsFlameOut == goesOut && LightField.Sources.Count == (goesOut ? 0 : 1), item.Name + (goesOut ? " goes out" : " burns on"));
                Gear(bearer).RecalculateStats();
                Assert(LightField.Sources.Count == (goesOut ? 0 : 1), item.Name + ": and stays so");
                LightBearers.StartOfBattle(new[] { bearer });
                Assert(!item.IsFlameOut && LightField.Sources.Count == 1, item.Name + " burns at the start of the next battle");
                Hold(bearer, null);
            });
        }
        ItemData drawn = Item(ItemID.WeaponTorch), dropped = Item(ItemID.WeaponTorch);
        TestHelpers.InLight(LightLevel.Dark, () => TestHelpers.InZone<SleetStormAreaEffect>(Here.x, Here.x + 2, Here.y, Here.y, () =>
        {
            Hold(bearer, drawn);
            LightBearers.Dropped(dropped, Here + new Vector2Int(2, 0));
            Assert(drawn.IsFlameOut && dropped.IsFlameOut && LightField.Sources.Count == 0, "A torch drawn or dropped in the sleet goes out too");
            Hold(bearer, null);
        }));
    }

    private static void TestDaylightBeyondItsZone()
    {
        var owl = new CreatureSenses().WithLowLight();
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            LightField.Add(LightSource.AroundZone(AreaVolume.Sphere(new GridIntersection(Here.x + 1, Here.y), 0, 12)));
            Assert(Row(null, 26) == new string('B', 12) + new string('S', 12) + "DD", "Daylight: bright to 60 ft., dim to 120 (PHB p.216)", Row(null, 26));
            Assert(Row(owl, 50) == new string('B', 24) + new string('S', 24) + "DD", "Twice as far to low-light vision", Row(owl, 50));
            TestHelpers.InZone<DarknessAreaEffect>(Here.x + 14, Here.x + 16, Here.y, Here.y, () =>
                TestHelpers.InZone<DaylightAreaEffect>(Here.x + 1, Here.x + 15, Here.y, Here.y, () =>
                    Expect("Where darkness meets the zone the light of the room holds, and past it the darkness", Row(null, 18).Substring(12), "BDDSSS")));
        });
    }

    private static void TestDarkvisionSpell()
    {
        CharacterController human = Create("DvHuman", 0), subject = Create("DvSubject", 12);
        TestHelpers.InLight(LightLevel.Dark, () =>
        {
            string before = View(human, subject);
            Bewitch(human, SpellNames.DARKVISION);
            string at60 = View(human, subject);
            subject.GridPosition += Vector2Int.right;
            string at65 = View(human, subject);
            human.StatusEffectManager.RemoveEffectsBySpellId(SpellNames.DARKVISION);
            subject.GridPosition = Here + Vector2Int.right;
            Expect("The Darkvision spell shows 60 ft. of the dark while it lasts (PHB p.216)", string.Join(", ", before, at60, at65, View(human, subject)), "unseen 50/50, seen 0/0, unseen 50/50, unseen 50/50");
            human.Stats.Senses = new CreatureSenses { Sightless = true };
            Bewitch(human, SpellNames.DARKVISION);
            Assert(SenseRules.Of(human).DarkvisionFeet == 0, "It gives nothing to a creature without sight");
        });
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
